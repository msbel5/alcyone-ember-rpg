using System;
using System.Collections.Generic;
using System.Net;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using EmberCrpg.Domain.AiDm;
using EmberCrpg.Domain.Forge;
using EmberCrpg.Infrastructure.AiDm;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.Net
{
    public sealed class OpenRouterSessionTests
    {
        private const string TestKey = "sk-or-test-stub";
        private const string Funded = "{\"data\":{\"limit\":2.50,\"limit_remaining\":1.25,\"include_byok_in_limit\":true}}";

        private sealed class Stub : HttpMessageHandler
        {
            public string KeyReply = Funded;
            public readonly List<string> Requests = new List<string>();
            public string LastBody;
            public bool Reject;
            public bool Authorized = true;
            public bool BadImage;
            public Func<CancellationToken, Task<HttpResponseMessage>> Instead; // for every paid request

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
            {
                Authorized &= request.Headers.Authorization?.Parameter == TestKey;
                lock (Requests) Requests.Add(request.RequestUri.AbsoluteUri);
                if (Instead != null && !request.RequestUri.AbsolutePath.EndsWith("/key")) return await Instead(cancel);
                LastBody = request.Content == null ? "" : await request.Content.ReadAsStringAsync();
                if (Reject) return new HttpResponseMessage(HttpStatusCode.TooManyRequests)
                {
                    Content = new StringContent(TestKey)
                };
                var path = request.RequestUri.AbsolutePath;
                var png = BadImage ? "not-an-image" :
                    "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jRZkAAAAASUVORK5CYII=";
                var json = path.EndsWith("/key") ? KeyReply
                    : path.EndsWith("/images") ? "{\"data\":[{\"b64_json\":\"" + png + "\"}]}"
                    : "{\"choices\":[{\"message\":{\"content\":\"Welcome home.\"}}],\"usage\":{\"total_tokens\":24}}";
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) };
            }
        }

        private static LlmRequest Talk() =>
            new LlmRequest("npc", "private-conversation", null, 180, 17, "Respond in character.", new[] { "A promise" });

        private static AssetGenerationRequest Portrait(string id = "portrait_57", int seconds = 60) =>
            new AssetGenerationRequest(id, AssetSubjectKind.Npc, default, default,
                "grim", "hash", 512, 512, 42, "a scribe", "", seconds);

        private static async Task<OpenRouterSession> Open(Stub stub, int texts = 5, int portraits = 5)
        {
            var session = new OpenRouterSession(TestKey, true, texts, portraits, stub);
            Assert.That(await session.ConnectAsync(default), Is.True);
            return session;
        }

        private static Task<HttpResponseMessage> Reply(int code, string body) =>
            Task.FromResult(new HttpResponseMessage((HttpStatusCode)code) { Content = new StringContent(body) });

        // FRP-22 NET-01
        [TestCase(0, 0)]
        [TestCase(2, 0)]
        [TestCase(0, 2)]
        [TestCase(2, 2)]
        public async Task OnlyTheChosenChannelsSendAnything(int texts, int portraits)
        {
            var stub = new Stub();
            if (texts + portraits == 0)
            {
                Assert.Throws<ArgumentException>(() => new OpenRouterSession(TestKey, true, 0, 0, stub));
                Assert.That(stub.Requests, Is.Empty);
                return;
            }
            using var session = await Open(stub, texts, portraits);
            bool spoke = (await session.CompleteAsync(Talk(), default)).Text.Length > 0;
            bool drew = (await session.GenerateAsync(Portrait(), default)).Success;
            Assert.That((spoke, drew), Is.EqualTo((texts > 0, portraits > 0)));
            Assert.That((session.TextEnabled, session.ImagesEnabled), Is.EqualTo((spoke, drew)));
            Assert.That(stub.Requests.Count, Is.EqualTo(1 + (spoke ? 1 : 0) + (drew ? 1 : 0)));
        }

        [Test]
        public async Task EveryKindOfTroubleHasItsOwnWords_AndIsNeverTriedTwice()
        {
            var said = new Dictionary<string, string>();
            async Task Trouble(string name, Func<CancellationToken, Task<HttpResponseMessage>> what, bool keyIsDead = false)
            {
                var stub = new Stub { Instead = what };
                using var session = await Open(stub);
                Assert.That((await session.CompleteAsync(Talk(), default)).Text, Is.Null.Or.Empty, name);
                said[name] = session.Status;
                Assert.That(session.Status, Does.Not.Contain(TestKey).And.Not.Contain("prompt").And.Not.EqualTo(OpenRouterSession.Ready), name);
                Assert.That(stub.Requests.Count, Is.EqualTo(2), name + " costs one attempt");
                Assert.That(session.Connected, Is.Not.EqualTo(keyIsDead), name);
                stub.Instead = null;
                await session.CompleteAsync(Talk(), default);
                Assert.That(stub.Requests.Count, Is.EqualTo(keyIsDead ? 2 : 3), name + ": the next question");
                Assert.That(session.Status, Is.EqualTo(keyIsDead ? said[name] : OpenRouterSession.Ready), name);
            }
            string leak = "{\"error\":{\"message\":\"" + TestKey + " sent this prompt\"}}";
            await Trouble("bad key", _ => Reply(401, leak), keyIsDead: true);
            await Trouble("no credit", _ => Reply(402, leak), keyIsDead: true);
            await Trouble("refused", _ => Reply(403, leak));
            await Trouble("model gone", _ => Reply(404, leak));
            await Trouble("too many", _ => Reply(429, leak));
            await Trouble("their fault", _ => Reply(503, leak));
            await Trouble("their time-out", _ => Reply(504, leak));
            await Trouble("network cut", _ => throw new HttpRequestException(TestKey + " prompt"));
            await Trouble("not JSON", _ => Reply(200, "<html>" + TestKey));
            await Trouble("no text", _ => Reply(200, leak));
            Assert.That(said.Values.Distinct().Count(), Is.EqualTo(said.Count), string.Join("\n", said.Values));
            Assert.That(said["model gone"], Does.Contain(OpenRouterSession.TextModel).And.Contain("No other model"));
            foreach (var pair in said) TestContext.WriteLine(pair.Key + ": " + pair.Value);
        }

        [Test]
        public async Task ABadKeyOrAnUnprovenLimit_OpensNothing()
        {
            foreach (var reply in new[]
            {
                "{\"data\":{\"limit\":5,\"limit_remaining\":0,\"include_byok_in_limit\":true}}",
                "{\"data\":{\"limit\":5,\"limit_remaining\":5,\"include_byok_in_limit\":false}}",
                "{\"data\":{\"limit\":null,\"limit_remaining\":null,\"include_byok_in_limit\":true}}",
                "{}", "not json",
            })
            {
                var stub = new Stub { KeyReply = reply };
                using var session = new OpenRouterSession(TestKey, true, 1, 1, stub);
                Assert.That(await session.ConnectAsync(default), Is.False, reply);
                await session.CompleteAsync(Talk(), default);
                await session.GenerateAsync(Portrait(), default);
                Assert.That(stub.Requests.Count, Is.EqualTo(1), reply);
            }
            var rejecting = new Stub { Reject = true };
            using var refused = new OpenRouterSession(TestKey, true, 1, 1, rejecting);
            Assert.That(await refused.ConnectAsync(default), Is.False);
            Assert.That(refused.Status, Does.Contain("429").And.Not.Contain(TestKey));
        }

        [Test]
        public async Task ATimeOutAndACalledOffRequest_AreToldApart_AndNeitherIsRepeated()
        {
            var stub = new Stub { Instead = async cancel => { await Task.Delay(Timeout.Infinite, cancel); return null; } };
            using var session = await Open(stub);
            Assert.That((await session.GenerateAsync(Portrait(seconds: 1), default)).Success, Is.False);
            Assert.That(session.Status, Does.Contain("1 seconds").And.Contain("bill"));
            using var gone = new CancellationTokenSource();
            var asked = session.CompleteAsync(Talk(), gone.Token);
            gone.Cancel();
            Assert.That((await asked).Text, Is.Empty);
            Assert.That(session.Status, Does.Contain("called off"));
            Assert.That(stub.Requests.Count, Is.EqualTo(3));
        }

        [Test]
        public async Task TheLastRequestIsSentOnce_WhenTwoAskAtTheSameMoment()
        {
            for (int round = 0; round < 25; round++)
            {
                var stub = new Stub();
                using var session = await Open(stub, 1, 1);
                using var together = new Barrier(4);
                Task<T> At<T>(Func<Task<T>> ask) => Task.Run(() => { together.SignalAndWait(); return ask(); });
                await Task.WhenAll(At(() => session.CompleteAsync(Talk(), default)), At(() => session.CompleteAsync(Talk(), default)),
                    At(() => session.GenerateAsync(Portrait("portrait_1"), default)), At(() => session.GenerateAsync(Portrait("portrait_2"), default)));
                Assert.That(stub.Requests.Count(sent => sent.EndsWith("/chat/completions")), Is.EqualTo(1));
                Assert.That(stub.Requests.Count(sent => sent.EndsWith("/images")), Is.EqualTo(1));
                Assert.That((session.TextsRemaining, session.PortraitsRemaining), Is.EqualTo((0, 0)));
            }
        }

        [Test]
        public async Task AnAnswerThatArrivesAfterDisconnecting_IsDropped_AndTheKeyIsForgotten()
        {
            var late = new TaskCompletionSource<HttpResponseMessage>();
            var stub = new Stub { Instead = _ => late.Task }; // does not listen to the cancel
            var session = await Open(stub);
            var asked = session.CompleteAsync(Talk(), default);
            session.Dispose();
            late.SetResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"choices\":[{\"message\":{\"content\":\"Too late.\"}}]}") });
            Assert.That((await asked).Text, Is.Empty);
            Assert.That(session.Status, Is.EqualTo("Disconnected"));
            var kept = typeof(OpenRouterSession).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
                .Where(field => field.FieldType == typeof(string)).Select(field => (string)field.GetValue(session) ?? "");
            Assert.That(kept, Has.None.Contains("sk-or-"));
            await session.CompleteAsync(Talk(), default);
            await session.GenerateAsync(Portrait(), default);
            Assert.That(stub.Requests.Count, Is.EqualTo(2), "NET-03: nothing is sent after disconnecting");
        }

        [Test]
        public async Task APromptLongerThanWasAgreed_IsNotSentAndNotCounted()
        {
            var stub = new Stub();
            using var session = await Open(stub);
            var request = new LlmRequest("npc", "talk", null, 9999, 17, new string('x', OpenRouterSession.MaxPromptCharacters), new[] { "one more" });
            Assert.That((await session.CompleteAsync(request, default)).Text, Is.Empty);
            Assert.That((stub.Requests.Count, session.TextsRemaining), Is.EqualTo((1, 5)));
            await session.CompleteAsync(new LlmRequest("npc", "talk", null, 9999, 17, "x", new[] { "y" }), default);
            Assert.That(stub.LastBody, Does.Contain("\"max_tokens\":" + OpenRouterSession.MaxAnswerTokens));
        }

        [Test]
        public async Task ConsentAndCreditLimitAreRequiredBeforePaidRequests()
        {
            var stub = new Stub { KeyReply = "{\"data\":{\"limit\":null,\"limit_remaining\":0}}" };
            Assert.Throws<ArgumentException>(() => new OpenRouterSession(TestKey, false, 1, 1, stub));
            using var session = new OpenRouterSession(TestKey, true, 1, 1, stub);
            Assert.That((await session.CompleteAsync(Talk(), default)).Text, Is.Empty);
            Assert.That(stub.Requests.Count, Is.Zero);
            Assert.That(await session.ConnectAsync(default), Is.False);
            Assert.That((await session.GenerateAsync(Portrait(), default)).Success, Is.False);
            Assert.That(stub.Requests.Count, Is.EqualTo(1));
        }

        [Test]
        public async Task AuthorizedChannelsHaveSeparateLimitsAndNoIdleGeneration()
        {
            var stub = new Stub();
            using var session = new OpenRouterSession(TestKey, true, 1, 1, stub);
            Assert.That(await session.ConnectAsync(default), Is.True);
            Assert.That(session.CreditLimit, Is.EqualTo(2.50m));
            var answer = await session.CompleteAsync(Talk(), default);
            Assert.That(answer.Text, Is.EqualTo("Welcome home."));
            Assert.That(answer.TokensUsed, Is.EqualTo(24));
            Assert.That(stub.LastBody, Does.Contain("A promise"));
            Assert.That(stub.LastBody, Does.Not.Contain("private-conversation"));
            Assert.That(stub.LastBody, Does.Not.Contain(TestKey));
            Assert.That((await session.CompleteAsync(Talk(), default)).Text, Is.Empty);
            Assert.That((await session.GenerateAsync(Portrait("splash_background"), default)).Success, Is.False);
            var portrait = await session.GenerateAsync(Portrait(), default);
            Assert.That(portrait.Success, Is.True);
            Assert.That(stub.LastBody, Does.Contain("a scribe"));
            Assert.That(session.IsAvailable(), Is.False);
            Assert.That(stub.Authorized, Is.True);
            Assert.That(stub.Requests, Is.EqualTo(new[] {
                "https://openrouter.ai/api/v1/key", "https://openrouter.ai/api/v1/chat/completions",
                "https://openrouter.ai/api/v1/images" }));
        }

        [Test]
        public async Task NoRequestsAfterFailureBudgetOrDisconnect()
        {
            var stub = new Stub();
            using var session = new OpenRouterSession(TestKey, true, 1, 0, stub);
            Assert.That(await session.ConnectAsync(default), Is.True);
            stub.Reject = true;
            Assert.That((await session.CompleteAsync(Talk(), default)).Text, Is.Empty);
            Assert.That(session.Status, Does.Not.Contain(TestKey));
            Assert.That(session.TextsRemaining, Is.Zero);
            Assert.That((await session.GenerateAsync(Portrait(), default)).Success, Is.False);
            session.Dispose();
            Assert.That((await session.CompleteAsync(Talk(), default)).Text, Is.Empty);
            Assert.That(stub.Requests.Count, Is.EqualTo(2));
        }

        [Test]
        public async Task ImageOnlyRejectsMalformedDataAndNeverDispatchesText()
        {
            var stub = new Stub { BadImage = true };
            using var session = new OpenRouterSession(TestKey, true, 0, 1, stub);
            Assert.That(await session.ConnectAsync(default), Is.True);
            Assert.That((await session.CompleteAsync(Talk(), default)).Text, Is.Empty);
            Assert.That((await session.GenerateAsync(Portrait("cc_portrait_1"), default)).Success, Is.False);
            Assert.That(stub.Requests.Count, Is.EqualTo(2));
        }
    }
}
