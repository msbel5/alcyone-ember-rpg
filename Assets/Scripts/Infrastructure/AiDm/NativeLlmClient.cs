// EMB-019/ARCH-05: this non-deterministic LLM provider lives in the EmberCrpg.Infrastructure
// assembly AND namespace (EmberCrpg.Infrastructure.AiDm), so the deterministic, headless Simulation
// core can never reference HTTP/native inference at compile time and the namespace matches the
// assembly that actually owns the type.
using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using EmberCrpg.Domain.AiDm;
using EmberCrpg.Simulation.Diagnostics;
using EmberCrpg.Simulation.Forge;
#if USE_LLAMASHARP
using LLama;
using LLama.Common;
#endif

namespace EmberCrpg.Infrastructure.AiDm
{
    /// <summary>
    /// The local text model: one copy of a GGUF file, loaded by the first request and used by one request at
    /// a time. It never downloads anything. Without a usable file, or after a failure, the answer is empty and
    /// the caller keeps what the game itself knows.
    /// </summary>
    public sealed class NativeLlmClient : IDisposable
    {
        public const string DefaultModelFileName = ModelPacks.Text;

        private readonly string _modelPath;
        private readonly LocalQwenClient _fallback;
        // Loading, answering and freeing take turns, so the memory never goes away under a running answer.
        private readonly SemaphoreSlim _turn = new SemaphoreSlim(1, 1);
        private volatile CancellationTokenSource _stop = new CancellationTokenSource();
        private volatile bool _suspended;

        private int _answers;
        private double _lastSeconds;
        private string _failure;

        private const uint NativeContextTokens = 2048;
        private const uint NativeBatchTokens = 512;
        private const int MaxNativePromptChars = 6000;
        private const int MaxNativeGenerationTokens = 192;

#if USE_LLAMASHARP
        private LLamaWeights _weights;
        private StatelessExecutor _executor;
        private bool Loaded => _weights != null;
#else
        private bool Loaded => false;
#endif

        public NativeLlmClient(string modelDirectory, LocalQwenClient fallback = null)
            : this(fallback, Path.Combine(modelDirectory ?? throw new ArgumentNullException(nameof(modelDirectory)), DefaultModelFileName))
        {
        }

        /// <summary>Uses exactly this .gguf file.</summary>
        public static NativeLlmClient FromModelFile(string modelFilePath, LocalQwenClient fallback = null)
        {
            if (string.IsNullOrEmpty(modelFilePath)) throw new ArgumentNullException(nameof(modelFilePath));
            return new NativeLlmClient(fallback, modelFilePath);
        }

        private NativeLlmClient(LocalQwenClient fallback, string modelPath)
        {
            _modelPath = modelPath;
            _fallback = fallback;
        }

        public string ModelPath => _modelPath;

        // LEFT-005: a Git-LFS pointer stub (~130 bytes, begins "version https://git-lfs…") or a
        // truncated download would pass a bare File.Exists check and make the game believe a real
        // local Qwen is present (then fail hard inside llama.cpp). A genuine GGUF is many hundred MB
        // and starts with the ASCII magic "GGUF". Gate availability on size + magic so pointer/corrupt
        // files are treated as missing and the labelled fallback engages instead of a false "real LLM".
        public const long MinUsableModelBytes = 1_000_000;

        public static bool IsUsableModelFile(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return false;
                if (new FileInfo(path).Length < MinUsableModelBytes) return false;
                var magic = new byte[4];
                using (var fs = File.OpenRead(path))
                {
                    if (fs.Read(magic, 0, 4) < 4) return false;
                }
                return magic[0] == (byte)'G' && magic[1] == (byte)'G' && magic[2] == (byte)'U' && magic[3] == (byte)'F';
            }
            catch (Exception)
            {
                return false;
            }
        }

        public bool IsAvailable => Loaded || IsUsableModelFile(_modelPath);

        /// <summary>What is really known about this model, and why or how fast.</summary>
        public (ModelStage Stage, string Detail) Status()
        {
            if (!IsAvailable) return (ModelStage.NotInstalled, string.Empty);
            if (_failure != null) return (ModelStage.Failed, _failure);
            if (_answers > 0) return (ModelStage.Working, _lastSeconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s");
            return (Loaded ? ModelStage.Started : ModelStage.Installed, string.Empty);
        }

        /// <summary>
        /// The text channel went elsewhere: ends the running answer and gives the memory back on a worker, as soon
        /// as that answer has really stopped. Until <see cref="Resume"/> every answer is empty.
        /// </summary>
        public void Suspend()
        {
            if (_suspended) return;
            _suspended = true;
            _stop.Cancel();
            Task.Run(FreeWhenIdle);
        }

        public void Resume()
        {
            if (!_suspended) return;
            _stop = new CancellationTokenSource();
            _suspended = false;
        }

        // The runtime LLM proof (docs/proofs) showed llama.cpp's AntiPrompt stops generation only AFTER
        // emitting the "User:" turn-marker, so a trailing "User:"/"<|im…"/"Memory:" can leak into the raw
        // response. The adapter's SanitizeNpcLine already cuts this on the gameplay dialog path; do it at
        // the source too so NO consumer of Complete() can surface a turn-marker. Markers are colon/tag
        // anchored to avoid clipping ordinary prose that merely contains the word.
        private static readonly string[] TurnMarkers =
            { "User:", "Assistant:", "System:", "Memory:", "<|im", "\nUser", "\nMemory" };

        public static string StripTrailingTurnMarkers(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return raw;
            int cut = raw.Length;
            foreach (var m in TurnMarkers)
            {
                int idx = raw.IndexOf(m, StringComparison.OrdinalIgnoreCase);
                if (idx >= 0 && idx < cut) cut = idx;
            }
            return raw.Substring(0, cut).TrimEnd(' ', '\t', '\r', '\n');
        }

        public LlmResponse Complete(LlmRequest request, Action<string> onPartial = null)
        {
            return CompleteAsync(request, CancellationToken.None, onPartial).GetAwaiter().GetResult();
        }

        /// <summary>
        /// M3a streaming: the ACCUMULATED text goes to onPartial after every decoded token, on a WORKER thread.
        /// Loading and answering both run on a worker, whoever calls.
        /// </summary>
        public Task<LlmResponse> CompleteAsync(LlmRequest request, CancellationToken cancellationToken, Action<string> onPartial = null)
        {
            return Task.Run(async () =>
            {
#if USE_LLAMASHARP
                if (_suspended) return EmptyResponse();
                if (IsAvailable)
                {
                    try
                    {
                        return new LlmResponse(await AnswerAsync(request, cancellationToken, onPartial).ConfigureAwait(false), null, 0);
                    }
                    catch (OperationCanceledException)
                    {
                        return EmptyResponse(); // nobody waits for it any more
                    }
                    catch (Exception e)
                    {
                        _failure = e.GetType().Name;
                        EmberLog.For("TextModel").Warn("no answer: " + _failure);
                    }
                }
#endif
                return _fallback == null ? EmptyResponse()
                    : await _fallback.CompleteAsync(request, cancellationToken).ConfigureAwait(false);
            });
        }

#if USE_LLAMASHARP
        private async Task<string> AnswerAsync(LlmRequest request, CancellationToken cancel, Action<string> onPartial)
        {
            var clock = Stopwatch.StartNew();
            var stop = _stop.Token;
            using (var bound = CancellationTokenSource.CreateLinkedTokenSource(cancel, stop))
            {
                await _turn.WaitAsync(bound.Token).ConfigureAwait(false);
                try
                {
                    double loaded = 0, firstWord = 0;
                    if (!Loaded)
                    {
                        double before = clock.Elapsed.TotalSeconds;
                        Load();
                        loaded = clock.Elapsed.TotalSeconds - before;
                        bound.Token.ThrowIfCancellationRequested();
                    }

                    // DET-04: a stalled answer cannot hold the turn forever.
                    bound.CancelAfter(TimeSpan.FromSeconds(60));
                    // LLamaSharp 0.27 API: InferenceParams.Seed removed (now lives
                    // on the SamplingPipeline), and InteractiveExecutor.Infer()
                    // renamed to InferAsync() returning IAsyncEnumerable<string>.
                    var inferenceParams = new InferenceParams()
                    {
                        MaxTokens = Math.Min(request.MaxTokens, MaxNativeGenerationTokens),
                        AntiPrompts = new[] { "User:", "Memory" },
                        OverflowStrategy = ContextOverflowStrategy.TruncateAndReprefill,
                        ContextTruncationPercentage = 0.5f,
                        SamplingPipeline = new LLama.Sampling.DefaultSamplingPipeline
                        {
                            Seed = (uint)request.Seed,
                            Temperature = 0.7f
                        }
                    };

                    string text = "";
                    int pieces = 0;
                    var answer = _executor.InferAsync(BuildPrompt(request), inferenceParams, bound.Token).GetAsyncEnumerator(bound.Token);
                    try
                    {
                        while (await answer.MoveNextAsync().AsTask().ConfigureAwait(false))
                        {
                            if (pieces++ == 0) firstWord = clock.Elapsed.TotalSeconds;
                            text += answer.Current;
                            onPartial?.Invoke(text); // M3a: worker thread - receiver must marshal
                        }
                    }
                    finally
                    {
                        await answer.DisposeAsync().AsTask().ConfigureAwait(false);
                    }
                    bound.Token.ThrowIfCancellationRequested(); // the library ends quietly on a cancel: half a line is no answer

                    text = StripTrailingTurnMarkers(text);
                    if (string.IsNullOrWhiteSpace(text)) return string.Empty; // silence does not count as an answer
                    _failure = null;
                    _answers++;
                    _lastSeconds = clock.Elapsed.TotalSeconds;
                    EmberLog.For("TextModel").Info(FormattableString.Invariant(
                        $"local {request.SystemPromptId}: first word {firstWord:0.0} s, {pieces} pieces in {_lastSeconds:0.0} s, loaded in {loaded:0.0} s, memory {ProcessMemory.MegaBytes()} MB"));
                    return text;
                }
                catch (OperationCanceledException) when (bound.IsCancellationRequested
                    && !cancel.IsCancellationRequested && !stop.IsCancellationRequested)
                {
                    throw new TimeoutException(); // nobody called it off, the minute ran out
                }
                finally
                {
                    _turn.Release();
                    FreeWhenIdle();
                }
            }
        }

        private void Load()
        {
            var parameters = new ModelParams(_modelPath)
            {
                ContextSize = NativeContextTokens,
                BatchSize = NativeBatchTokens,
                UBatchSize = NativeBatchTokens,
                GpuLayerCount = -1
            };
            _weights = LLamaWeights.LoadFromFile(parameters);
            _executor = new StatelessExecutor(_weights, parameters);
        }
#endif

        // Called by whoever suspends and by whoever ends an answer, so the last of the two frees the memory.
        private void FreeWhenIdle()
        {
            if (!_suspended || !_turn.Wait(0)) return;
            try
            {
                if (_suspended) Free();
            }
            finally
            {
                _turn.Release();
            }
        }

        private void Free()
        {
#if USE_LLAMASHARP
            _executor?.Context?.Dispose();
            _executor = null;
            _weights?.Dispose();
            _weights = null;
#endif
        }

        private string BuildPrompt(LlmRequest request)
        {
            var sb = new System.Text.StringBuilder();
            if (!string.IsNullOrEmpty(request.SystemPrompt))
                sb.Append("<|im_start|>system\n").Append(ClampSegment(request.SystemPrompt, 2400)).Append("<|im_end|>\n");

            var turns = request.RecentTurns;
            int start = turns == null ? 0 : Math.Max(0, turns.Count - 4);
            for (int i = start; turns != null && i < turns.Count; i++)
            {
                sb.Append("<|im_start|>user\n").Append(ClampSegment(turns[i], 900)).Append("<|im_end|>\n");
            }
            
            sb.Append("<|im_start|>assistant\n");
            return ClampPrompt(sb.ToString());
        }

        /// <summary>Ends the running answer and waits for it. Memory still in use after that is left to the closing process.</summary>
        public void Dispose()
        {
            Suspend();
            if (!_turn.Wait(TimeSpan.FromSeconds(5))) return;
            Free();
            _turn.Release();
        }

        private static LlmResponse EmptyResponse()
        {
            return new LlmResponse(string.Empty, null, 0);
        }

        private static string ClampSegment(string value, int maxChars)
        {
            if (string.IsNullOrEmpty(value) || value.Length <= maxChars) return value ?? string.Empty;
            return value.Substring(value.Length - maxChars);
        }

        private static string ClampPrompt(string prompt)
        {
            if (string.IsNullOrEmpty(prompt) || prompt.Length <= MaxNativePromptChars) return prompt ?? string.Empty;
            var suffix = prompt.Substring(prompt.Length - MaxNativePromptChars);
            var turnStart = suffix.IndexOf("<|im_start|>", StringComparison.Ordinal);
            return turnStart >= 0 ? suffix.Substring(turnStart) : suffix;
        }
    }
}
