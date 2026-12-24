using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using EmberCrpg.Domain.AiDm;
using EmberCrpg.Infrastructure.AiDm; // ARCH-05: LLM provider impls
using EmberCrpg.Presentation.Ember.Forge; // BUG-3: reach the already-wired native Qwen
using EmberCrpg.Simulation.AiDm;

namespace EmberCrpg.Presentation.Ember.CharacterCreation
{
    public static class DefaultNpcPortraitJsonProvider
    {
        private const string SystemPrompt =
            "You look at a person and name one small thing about them that a painter would notice, such as: a thin silver earring. " +
            "Answer with that thing alone, in two to five plain words. Nothing about age, hair, clothes or mood.";

        /// <summary>One small visible detail for this person, or nothing when no text model answers in time.</summary>
        public static async Task<string> RequestAsync(uint seed, string look, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return string.Empty;
            if (ForgeLocator.LlmRouter is OpenRouterSession cloud)
                return await InTurnAsync(() => cloud.CompleteAsync(BuildRequest(seed, look), cancellationToken), cancellationToken)
                    .ConfigureAwait(false);
            // BUG-3 root cause: this used to spin up a fresh LocalQwenClient pointed at the OLLAMA HTTP
            // endpoint, which is NOT running in the default offline build — so every portrait request
            // failed and fell back to "invalid_json", leaving the deterministic placeholder forever.
            // Prefer the SAME wired native Qwen the rest of the game uses (greetings / topics / fate),
            // exposed via ForgeLocator.NativeLlm. Only fall back to the env/Ollama dev path if it's absent.
            var wired = ForgeLocator.NativeLlm;
            if (wired != null && wired.IsAvailable)
                return await InTurnAsync(() => wired.CompleteAsync(BuildRequest(seed, look), cancellationToken), cancellationToken)
                    .ConfigureAwait(false);

            // A configured runtime must stay local when the optional model pack is missing.
            if (ForgeLocator.LlmRouter != null) return string.Empty;
            // Dev fallback: an env-pointed native GGUF or explicitly supplied endpoint.
            var endpoint = Environment.GetEnvironmentVariable("EMBER_LOCAL_LLM_ENDPOINT");
            if (string.IsNullOrWhiteSpace(endpoint) &&
                string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("EMBER_NATIVE_LLM_MODEL")))
                return string.Empty;

            using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) })
            {
                var local = new LocalQwenClient(
                    new LlmClientConfig(LlmProviderKind.LocalQwen, endpoint, string.Empty, true),
                    http);

                var modelPath = Environment.GetEnvironmentVariable("EMBER_NATIVE_LLM_MODEL");
                NativeLlmClient native = null;
                try
                {
                    LlmResponse response;
                    if (!string.IsNullOrWhiteSpace(modelPath))
                    {
                        native = NativeLlmClient.FromModelFile(modelPath, local);
                        response = await native.CompleteAsync(BuildRequest(seed, look), cancellationToken).ConfigureAwait(false);
                    }
                    else
                    {
                        response = await local.CompleteAsync(BuildRequest(seed, look), cancellationToken).ConfigureAwait(false);
                    }
                    return FirstLine(response?.Text);
                }
                catch (OperationCanceledException)
                {
                    return string.Empty;
                }
                catch
                {
                    return string.Empty;
                }
                finally
                {
                    native?.Dispose();
                }
            }
        }

        // The player is waiting for this one, and the model answers one request at a time.
        private static Task<string> InTurnAsync(Func<Task<LlmResponse>> ask, CancellationToken cancel) => Task.Run(() =>
        {
            try
            {
                return FirstLine(ForgeLocator.TextTurns.Run(TextTurn.Player, () => !cancel.IsCancellationRequested,
                    () => ask().GetAwaiter().GetResult())?.Text);
            }
            catch (Exception)
            {
                return string.Empty;
            }
        });

        private static LlmRequest BuildRequest(uint seed, string look) =>
            new LlmRequest(
                "portrait_detail",
                "character_creation_portrait",
                Array.Empty<ToolDescriptor>(),
                24,
                seed,
                SystemPrompt,
                new[] { "The person: " + look + "." });

        private static string FirstLine(string raw) => (raw ?? string.Empty).Trim().Split('\n')[0].Trim();
    }
}
