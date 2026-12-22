using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using EmberCrpg.Domain.AiDm;
using EmberCrpg.Infrastructure.AiDm;
using NUnit.Framework;

// LEFT-005 regression: NativeLlmClient.IsAvailable used to be `_isInitialised || File.Exists(_modelPath)`,
// so a Git-LFS pointer stub (~130 bytes, "version https://git-lfs…") or a truncated download made the game
// believe a real local Qwen was present, then fail hard inside llama.cpp. IsUsableModelFile now gates on a
// real GGUF magic header + a size floor. These tests pin "pointer rejected, real GGUF accepted".
namespace EmberCrpg.Tests.EditMode.AiDm
{
    public sealed class NativeLlmModelReadinessTests
    {
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "ember-llm-readiness-" + TestContext.CurrentContext.Test.ID);
            Directory.CreateDirectory(_dir);
        }

        [TearDown]
        public void TearDown()
        {
            try { if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true); } catch { /* best-effort */ }
        }

        private string WriteFile(string name, byte[] bytes)
        {
            var path = Path.Combine(_dir, name);
            File.WriteAllBytes(path, bytes);
            return path;
        }

        private static byte[] GgufBytes(long totalLength)
        {
            var bytes = new byte[totalLength];
            bytes[0] = (byte)'G';
            bytes[1] = (byte)'G';
            bytes[2] = (byte)'U';
            bytes[3] = (byte)'F';
            return bytes;
        }

        [Test]
        public void RealGgufHeaderAboveFloor_IsUsable()
        {
            var path = WriteFile("model.gguf", GgufBytes(NativeLlmClient.MinUsableModelBytes + 16));
            Assert.That(NativeLlmClient.IsUsableModelFile(path), Is.True);
        }

        [Test]
        public void LfsPointerStub_IsRejected()
        {
            // What a Git-LFS pointer actually looks like on disk in a source-only checkout.
            var pointer = Encoding.ASCII.GetBytes(
                "version https://git-lfs.github.com/spec/v1\n" +
                "oid sha256:0000000000000000000000000000000000000000000000000000000000000000\n" +
                "size 986000000\n");
            var path = WriteFile("model.gguf", pointer);
            Assert.That(NativeLlmClient.IsUsableModelFile(path), Is.False);
        }

        [Test]
        public void TruncatedGgufUnderFloor_IsRejected()
        {
            // Correct magic but far below any real model size (interrupted download).
            var path = WriteFile("model.gguf", GgufBytes(2048));
            Assert.That(NativeLlmClient.IsUsableModelFile(path), Is.False);
        }

        [Test]
        public void WrongMagicAboveFloor_IsRejected()
        {
            var bytes = new byte[NativeLlmClient.MinUsableModelBytes + 16];
            bytes[0] = (byte)'P'; bytes[1] = (byte)'K'; // a ZIP, not a GGUF
            var path = WriteFile("model.bin", bytes);
            Assert.That(NativeLlmClient.IsUsableModelFile(path), Is.False);
        }

        [Test]
        public void MissingFile_IsRejected()
        {
            Assert.That(NativeLlmClient.IsUsableModelFile(Path.Combine(_dir, "does-not-exist.gguf")), Is.False);
        }

        [Test]
        public void NullOrEmptyPath_IsRejected()
        {
            Assert.That(NativeLlmClient.IsUsableModelFile(null), Is.False);
            Assert.That(NativeLlmClient.IsUsableModelFile(string.Empty), Is.False);
        }

#if !USE_LLAMASHARP
        // B13: a valid model file used to report "available" in builds without the llama.cpp runtime, and
        // every completion then came back empty.
        [Test]
        public void WithoutRuntime_UsableModelFile_IsNotAvailable()
        {
            var path = WriteFile("model.gguf", GgufBytes(NativeLlmClient.MinUsableModelBytes + 16));
            using (var client = NativeLlmClient.FromModelFile(path, fallback: null))
                Assert.That(client.IsAvailable, Is.False);
        }

        [Test]
        public void WithoutRuntime_Complete_AnswersThroughTheFallback()
        {
            var fallback = new LocalQwenClient(
                new LlmClientConfig(LlmProviderKind.LocalQwen, "http://localhost/test", string.Empty, true),
                new HttpClient(new StubHandler()));
            var request = new LlmRequest("p", "c", new List<ToolDescriptor>(), 16, 1UL);
            using (var client = NativeLlmClient.FromModelFile(Path.Combine(_dir, "none.gguf"), fallback))
                Assert.That(client.Complete(request).Text, Is.EqualTo("the smith nods"));
        }

        private sealed class StubHandler : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
                Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"response\":\"the smith nods\"}"),
                });
        }
#endif

        // Defense-in-depth for the "User:" leak the runtime LLM proof surfaced.
        [Test]
        public void StripTrailingTurnMarkers_CutsTheProofLeak()
        {
            // The exact raw response from the 2026-05-31 headless LLM proof.
            const string leaked = "The tavern buzzes with whispers of the impending raid, tales of a powerful beast that roams the dark woods.\nUser:";
            Assert.That(NativeLlmClient.StripTrailingTurnMarkers(leaked),
                Is.EqualTo("The tavern buzzes with whispers of the impending raid, tales of a powerful beast that roams the dark woods."));
        }

        [Test]
        public void StripTrailingTurnMarkers_CutsAssistantSystemMemoryAndImTags()
        {
            Assert.That(NativeLlmClient.StripTrailingTurnMarkers("Hello there.Assistant: more"), Is.EqualTo("Hello there."));
            Assert.That(NativeLlmClient.StripTrailingTurnMarkers("Hi.\nMemory: stuff"), Is.EqualTo("Hi."));
            Assert.That(NativeLlmClient.StripTrailingTurnMarkers("Greetings<|im_end|>"), Is.EqualTo("Greetings"));
        }

        [Test]
        public void StripTrailingTurnMarkers_LeavesCleanProseUntouched()
        {
            const string clean = "A quiet ember glows in the hearth, and the smith remembers old debts.";
            Assert.That(NativeLlmClient.StripTrailingTurnMarkers(clean), Is.EqualTo(clean));
            Assert.That(NativeLlmClient.StripTrailingTurnMarkers(null), Is.Null);
            Assert.That(NativeLlmClient.StripTrailingTurnMarkers(string.Empty), Is.EqualTo(string.Empty));
        }
    }
}
