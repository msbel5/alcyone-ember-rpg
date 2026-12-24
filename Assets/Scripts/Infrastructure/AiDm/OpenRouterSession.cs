using System;
using System.Diagnostics;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using EmberCrpg.Domain.AiDm;
using EmberCrpg.Domain.Forge;
using EmberCrpg.Simulation.AiDm;
#if UNITY_5_3_OR_NEWER
using Newtonsoft.Json;
#else
using System.Text.Json;
#endif

namespace EmberCrpg.Infrastructure.AiDm
{
    /// <summary>One explicitly authorized play session. Never persist this object or its key.</summary>
    public sealed class OpenRouterSession : ILlmRouter, IAssetForge, IDisposable
    {
        public const string TextModel = "openai/gpt-4.1-mini";
        public const string PortraitModel = "black-forest-labs/flux.2-klein-4b";
        /// <summary>The status while nothing is wrong.</summary>
        public const string Ready = "Connected";

        /// <summary>The most one text request may send, and the most it may ask back.</summary>
        public const int MaxPromptCharacters = 6000;
        public const int MaxAnswerTokens = 512;

        private const string Api = "https://openrouter.ai/api/v1/";
        private readonly HttpClient _http;
        private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
        private readonly object _gate = new object();
        private string _key;
        private int _texts;
        private int _portraits;
        private volatile bool _verified;
        private volatile string _status = "Disconnected";

        public bool TextEnabled { get; }
        public bool ImagesEnabled { get; }
        public bool Connected => _verified;
        public int TextsRemaining => Volatile.Read(ref _texts);
        public int PortraitsRemaining => Volatile.Read(ref _portraits);
        public string Status => _status;
        public decimal CreditLimit { get; private set; }

        public OpenRouterSession(string key, bool consent, int texts, int portraits, HttpMessageHandler handler = null)
        {
            if (!consent) throw new ArgumentException("Consent required.");
            if (string.IsNullOrWhiteSpace(key) || !key.StartsWith("sk-or-", StringComparison.Ordinal)
                || key.Length > 256 || key.IndexOfAny(new[] { ' ', '\n', '\r', '\t' }) >= 0)
                throw new ArgumentException("Enter an OpenRouter API key.");
            if (texts < 0 || portraits < 0 || (texts == 0 && portraits == 0))
                throw new ArgumentException("Choose a remote channel and set a request limit.");
            _key = key;
            _texts = texts;
            _portraits = portraits;
            TextEnabled = texts > 0;
            ImagesEnabled = portraits > 0;
            _http = new HttpClient(handler ?? new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
            {
                MaxResponseContentBufferSize = 12 * 1024 * 1024
            };
        }

        public async Task<bool> ConnectAsync(CancellationToken cancel)
        {
            var reply = await SendAsync<KeyResponse>("key", null, null, 10, cancel).ConfigureAwait(false);
            var data = reply?.data;
            if (data == null) return false;
            // A provider credit cap can overshoot on the final in-flight call.
            // Bound the number of paid attempts independently, including failed or timed-out ones.
            if (!(data.limit > 0) || !(data.limit_remaining > 0) || !data.include_byok_in_limit)
            {
                _status = "Set a funded credit limit and include BYOK usage on this key.";
                return false;
            }
            lock (_gate)
            {
                if (_key == null || cancel.IsCancellationRequested) return false;
                CreditLimit = data.limit.Value;
                _verified = true;
                _status = Ready;
                return true;
            }
        }

        private bool Reserve(ref int remaining)
        {
            lock (_gate)
            {
                if (!_verified || remaining <= 0)
                {
                    if (_verified) _status = "The request limit you set for this session is used up.";
                    return false;
                }
                remaining--;
                return true;
            }
        }

        // ILlmRouter callers run this compatibility entry point on worker threads.
        public LlmResponse Complete(LlmRequest request, out string chosen)
        {
            chosen = "openrouter";
            return CompleteAsync(request, CancellationToken.None).GetAwaiter().GetResult();
        }

        public async Task<LlmResponse> CompleteAsync(LlmRequest request, CancellationToken cancel)
        {
            var empty = new LlmResponse(string.Empty, null, 0);
            if (request == null || cancel.IsCancellationRequested) return empty;
            string context = string.Join("\n", request.RecentTurns);
            if ((request.SystemPrompt?.Length ?? 0) + context.Length > MaxPromptCharacters)
            {
                Say("The question was longer than this game may send.");
                return empty;
            }
            if (!Reserve(ref _texts)) return empty;
            var reply = await SendAsync<ChatResponse>("chat/completions", TextModel, new
            {
                model = TextModel,
                messages = new[]
                {
                    new { role = "system", content = request.SystemPrompt },
                    new { role = "user", content = context.Length == 0 ? "Respond in character." : context }
                },
                max_tokens = Math.Min(MaxAnswerTokens, request.MaxTokens)
            }, 20, cancel).ConfigureAwait(false);

            if (!_verified || cancel.IsCancellationRequested || reply == null) return empty;
            string text = reply.choices == null || reply.choices.Length == 0 ? null : reply.choices[0]?.message?.content;
            if (string.IsNullOrWhiteSpace(text)) Say("OpenRouter sent an answer without text.");
            // The remote narrator can only supply prose, never executable tool calls.
            return new LlmResponse(text, null, Math.Max(0, reply.usage?.total_tokens ?? 0));
        }

        public bool IsAvailable() => Connected && PortraitsRemaining > 0;

        public async Task<AssetGenerationResult> GenerateAsync(AssetGenerationRequest request, CancellationToken cancel)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            var id = request.RequestId;
            // Only what the player looks at. Never spend on automatic splash/menu top-ups or billboard refinements.
            if (!request.IsAwaited)
                return AssetGenerationResult.Failed(id, "remote_portraits_only");
            if (cancel.IsCancellationRequested || !Reserve(ref _portraits))
                return AssetGenerationResult.Failed(id, "remote_unavailable");

            var clock = Stopwatch.StartNew();
            var reply = await SendAsync<ImageResponse>("images", PortraitModel, new
            {
                model = PortraitModel,
                prompt = request.Prompt,
                aspect_ratio = request.Width == request.Height ? "1:1" : request.Width < request.Height ? "3:4" : "4:3",
                output_format = "png",
                response_format = "b64_json"
            }, Math.Min(60, request.TimeoutSeconds), cancel).ConfigureAwait(false);
            if (!_verified || cancel.IsCancellationRequested || reply == null)
                return AssetGenerationResult.Failed(id, "remote_unavailable");
            var encoded = reply.data == null || reply.data.Length == 0 ? null : reply.data[0]?.b64_json;
            if (!string.IsNullOrWhiteSpace(encoded))
            {
                try
                {
                    var bytes = Convert.FromBase64String(encoded);
                    if (bytes.Length >= 24 && bytes[0] == 137 && bytes[1] == 80 && bytes[2] == 78 && bytes[3] == 71
                        && bytes[4] == 13 && bytes[5] == 10 && bytes[6] == 26 && bytes[7] == 10
                        && ValidDimension(bytes, 16) && ValidDimension(bytes, 20))
                        return new AssetGenerationResult(id, bytes, "image/png", clock.ElapsedMilliseconds, true, "", source: "OpenRouter " + PortraitModel);
                }
                catch (FormatException) { }
            }
            Say("OpenRouter sent no usable picture.");
            return AssetGenerationResult.Failed(id, "invalid_remote_png");
        }

        private static bool ValidDimension(byte[] bytes, int offset)
        {
            int value = bytes[offset + 2] * 256 + bytes[offset + 3];
            return bytes[offset] == 0 && bytes[offset + 1] == 0 && value > 0 && value <= 4096;
        }

        private void Say(string status)
        {
            lock (_gate)
                if (_key != null) _status = status;
        }

        // Never the provider's own words: they may repeat a prompt or a header.
        private static string Explain(int code, string model)
        {
            switch (code)
            {
                case 401: return "OpenRouter does not accept this key.";
                case 402: return "The credit behind this key is used up.";
                case 403: return "OpenRouter refused what was sent.";
                case 408:
                case 504: return "The model behind OpenRouter did not answer in time. OpenRouter may still bill the request.";
                case 429: return "Too many requests for this key right now. Wait a little before you ask again.";
                case 400:
                case 404: return model == null ? "OpenRouter did not understand the request."
                    : "OpenRouter does not offer " + model + " for this request. No other model was asked.";
                default: return code >= 500 ? "OpenRouter has a problem of its own. Try again later." : "OpenRouter refused the request.";
            }
        }

        private async Task<T> SendAsync<T>(string path, string model, object payload, int seconds, CancellationToken cancel) where T : class
        {
            CancellationTokenSource bound = null;
            try
            {
                using (var message = new HttpRequestMessage(payload == null ? HttpMethod.Get : HttpMethod.Post, Api + path))
                {
                    lock (_gate)
                    {
                        if (_key == null) return null;
                        bound = CancellationTokenSource.CreateLinkedTokenSource(cancel, _lifetime.Token);
                        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _key);
                    }
                    bound.CancelAfter(TimeSpan.FromSeconds(seconds));
                    if (payload != null)
                    {
#if UNITY_5_3_OR_NEWER
                        string json = JsonConvert.SerializeObject(payload);
#else
                        string json = JsonSerializer.Serialize(payload);
#endif
                        message.Content = new StringContent(json, Encoding.UTF8, "application/json");
                    }
                    using (var response = await _http.SendAsync(message, bound.Token).ConfigureAwait(false))
                    {
                        if (!response.IsSuccessStatusCode)
                        {
                            int code = (int)response.StatusCode;
                            if (code == 401 || code == 402) _verified = false; // nothing else is sent with a dead key
                            Say(Explain(code, model) + " (HTTP " + code + ")");
                            return null;
                        }
                        var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
#if UNITY_5_3_OR_NEWER
                        var parsed = JsonConvert.DeserializeObject<T>(body);
#else
                        var parsed = JsonSerializer.Deserialize<T>(body);
#endif
                        Say(Ready);
                        return parsed;
                    }
                }
            }
            catch (Exception e)
            {
                // Provider errors and exception text may contain submitted prompts or headers.
                Say(cancel.IsCancellationRequested ? "The request was called off. OpenRouter may still bill it."
                    : bound != null && bound.IsCancellationRequested ? "No answer in " + seconds + " seconds. OpenRouter may still bill the request."
                    : e is HttpRequestException ? "OpenRouter could not be reached. Check the connection."
                    : "OpenRouter sent an answer this game cannot read.");
                return null;
            }
            finally
            {
                bound?.Dispose();
            }
        }

        public void Dispose()
        {
            lock (_gate)
            {
                if (_key == null) return;
                _key = null;
                _verified = false;
                _status = "Disconnected";
            }
            _lifetime.Cancel();
            _http.Dispose();
            _lifetime.Dispose();
        }

        private sealed class KeyResponse { public KeyData data { get; set; } }
        private sealed class KeyData
        {
            public decimal? limit { get; set; }
            public decimal? limit_remaining { get; set; }
            public bool include_byok_in_limit { get; set; }
        }
        private sealed class ChatResponse
        {
            public Choice[] choices { get; set; }
            public Usage usage { get; set; }
        }
        private sealed class Choice { public Message message { get; set; } }
        private sealed class Message { public string content { get; set; } }
        private sealed class Usage { public int total_tokens { get; set; } }
        private sealed class ImageResponse { public Image[] data { get; set; } }
        private sealed class Image { public string b64_json { get; set; } }
    }
}
