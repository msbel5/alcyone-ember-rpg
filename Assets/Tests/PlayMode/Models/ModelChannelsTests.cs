using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using EmberCrpg.Infrastructure.AiDm;
using EmberCrpg.Presentation.Ember.Forge;
using EmberCrpg.Presentation.Ember.UI.Options;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace EmberCrpg.Tests.PlayMode.Models
{
    /// <summary>FRP-21 LOCAL-02 and FRP-22 NET-01/03 on the options pages: who answers is chosen for each channel, seen on
    /// the page, and nothing leaves this computer before the player agrees. A stub stands in the place of the service.</summary>
    public sealed class ModelChannelsTests
    {
        private sealed class Stub : HttpMessageHandler
        {
            public readonly List<string> Asked = new List<string>();

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
            {
                lock (Asked) Asked.Add(request.RequestUri.AbsolutePath);
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                { Content = new StringContent("{\"data\":{\"limit\":2.50,\"limit_remaining\":1.25,\"include_byok_in_limit\":true}}") });
            }
        }

        private ForgeBootstrap _models;
        private OptionsScreen _options;

        [UnitySetUp]
        public IEnumerator Open()
        {
            foreach (var old in Object.FindObjectsByType<ForgeBootstrap>(FindObjectsSortMode.None)) Object.DestroyImmediate(old.gameObject);
            _models = new GameObject("ForgeBootstrap").AddComponent<ForgeBootstrap>();
            _options = OptionsScreen.Show();
            yield return null;
        }

        [TearDown]
        public void Close()
        {
            Object.DestroyImmediate(_options.GetComponentInParent<Canvas>().gameObject);
            Object.DestroyImmediate(_models.gameObject);
        }

        private IEnumerator Page(string title)
        {
            Assert.That(_options.ProofShowSection(title), Is.True);
            yield return new WaitForSecondsRealtime(0.6f); // the pages look again twice a second
        }

        private List<TextMeshProUGUI> Labels => _options.GetComponentsInChildren<TextMeshProUGUI>().ToList();
        private string Everything => string.Join(" | ", Labels.Select(l => l.text));
        private bool Shows(string part) => Labels.Any(l => l.text.Contains(part));
        private void Press(string caption) => Labels.First(l => l.text.StartsWith(caption)).GetComponentInParent<UnityEngine.UI.Button>().onClick.Invoke();

        [UnityTest]
        public IEnumerator LocalModels_SayWhatIsThere_HowLarge_AndUnderWhichLicence()
        {
            yield return Page("Local models");
            Assert.That(Shows("Nothing is downloaded before you press Install."), Is.True, Everything);
            Assert.That(Shows("Text: ") && Shows("Pictures: ") && Shows("Last line: "), Is.True, Everything);
            foreach (var licence in new[] { "apache-2.0", "sai-nc-community", "creativeml-openrail-m", "mit" })
                Assert.That(Shows("Licence: " + licence), Is.True, Everything);
            Assert.That(Labels.Count(l => l.text == "Check the files" || l.text == "Install" || l.text == "Not offered for download"), Is.EqualTo(4), Everything);
        }

        [UnityTest]
        public IEnumerator WithoutAKeyOrAChannel_NothingIsAsked_AndThePageSaysWhy()
        {
            yield return Page("AI providers");
            Assert.That(Shows("Both channels are local. Nothing is sent."), Is.True, Everything);
            Press("I agree to share");
            Assert.That(Shows("Enter an OpenRouter API key."), Is.True, Everything);
            Press("Text   Local");
            Assert.That(Shows("Text   OpenRouter x 5") && Shows("At most 5 text requests") && Shows("Pictures   Local"), Is.True, Everything);
            Press("I agree to share");
            Assert.That(Shows("Enter an OpenRouter API key."), Is.True, Everything);
            Assert.That(_models.Online, Is.Null);
        }

        [UnityTest]
        public IEnumerator EachChannelIsSwitchedAlone_AndDisconnectingEndsBoth()
        {
            foreach (var (texts, pictures) in new[] { (3, 0), (0, 3), (3, 3) })
            {
                var stub = new Stub();
                var session = new OpenRouterSession("sk-or-test-stub", true, texts, pictures, stub);
                var connect = session.ConnectAsync(default);
                while (!connect.IsCompleted) yield return null;
                Assert.That(connect.Result, Is.True, session.Status);
                _models.SelectSession(session);
                Assert.That(ReferenceEquals(ForgeLocator.LlmRouter, session), Is.EqualTo(texts > 0));
                Assert.That(ReferenceEquals(ForgeLocator.AssetForge, session), Is.EqualTo(pictures > 0));
                Assert.That(ForgeLocator.NativeLlm == null, Is.EqualTo(texts > 0), "the local text model rests while somebody else answers");
                yield return Page("Local models");
                Assert.That(Shows("Text: OpenRouter, " + OpenRouterSession.TextModel + ", Connected"), Is.EqualTo(texts > 0), Everything);
                Assert.That(Shows("Pictures: OpenRouter, " + OpenRouterSession.PortraitModel + ", Connected"), Is.EqualTo(pictures > 0), Everything);
                yield return Page("AI providers");
                Assert.That(Shows($"this session: {texts} texts and {pictures} pictures left"), Is.True, Everything);
                Assert.That(Everything, Does.Not.Contain("sk-or"));

                Press("Disconnect and return to local");
                Assert.That((_models.Online, session.Connected), Is.EqualTo(((OpenRouterSession)null, false)));
                Assert.That(ReferenceEquals(ForgeLocator.LlmRouter, session) || ReferenceEquals(ForgeLocator.AssetForge, session), Is.False);
                Assert.That(ForgeLocator.NativeLlm, Is.Not.Null);
                Assert.That(Shows("Both channels are local. Nothing is sent."), Is.True, Everything);
                Assert.That(stub.Asked, Is.EqualTo(new[] { "/api/v1/key" }), "only the key's own limit was looked up");
            }
        }
    }
}
