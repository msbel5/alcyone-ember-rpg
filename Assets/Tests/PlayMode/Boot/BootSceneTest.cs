using System.Text.RegularExpressions;
using System.Threading.Tasks;
using EmberCrpg.Domain.Forge;
using EmberCrpg.Presentation.Ember.Boot;
using EmberCrpg.Tests.PlayMode.Support;
using EmberCrpg.Ui.Foundation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EmberCrpg.Tests.PlayMode.Boot
{
    public sealed class BootSceneTest
    {
        [Test]
        public async Task BootFlow_ContinuesAfterGenerationFailureAndRequestsMainMenu()
        {
            UiSurfaceLocator.Clear();
            var surface = new TestUiSurface();
            UiSurfaceLocator.Register(surface);
            var result = await BootBootstrap.RunForTestsAsync(new TestAssetForge(failRequestId: "logo_full"));
            Assert.That(result.Started, Is.GreaterThanOrEqualTo(3));
            Assert.That(result.Succeeded, Is.GreaterThanOrEqualTo(2));
            Assert.That(result.Failed, Is.GreaterThanOrEqualTo(1));
            Assert.That(result.RequestedScene, Is.EqualTo("MainMenu"));
            foreach (string part in new[] { "scan", "start", "error" }) LogAssert.Expect(LogType.Log, new Regex(@"^\[Loading\] \w+ \[" + part + @"\]")); // for whoever looks for a fault
            Assert.That(surface.LastPanel.LogText, Does.Contain("1 failed").And.Not.Contain("[scan]"), "and the page says it in one line");
            UiSurfaceLocator.Clear();
        }
    }
}
