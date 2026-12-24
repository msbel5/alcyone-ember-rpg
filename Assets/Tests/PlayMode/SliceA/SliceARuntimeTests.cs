using System.Collections;
using System.IO;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.CharacterCreation;
using EmberCrpg.Presentation.Ember.Save;
using EmberCrpg.Presentation.Ember.UI.InGame;
using EmberCrpg.Tests.PlayMode.Support;
using EmberCrpg.Ui.Foundation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EmberCrpg.Tests.PlayMode.SliceA
{
    public sealed class SliceARuntimeTests
    {
        [TearDown]
        public void TearDown()
        {
            UiSurfaceLocator.Clear();
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
        }

        // FRP-03 / W1: stepping back from the birthsign must land on a usable question.
        [Test]
        public void BackFromBirthsign_ReturnsToAnAnswerableQuestion()
        {
            UiSurfaceLocator.Clear();
            UiSurfaceLocator.Register(new TestUiSurface());
            var controller = CharacterCreationController.CreateForTests(42u, "{ invalid json }");
            controller.SetCommanderIdentity("Cinder Vey", "42", "tactician");
            controller.Continue();
            controller.SetWorldMood("grim");
            controller.SetPlayerCalling("survival");
            controller.SetFateBegins("crossroads");
            for (int i = 0; i < 10; i++) controller.SelectAnswerByIndex(0);
            Assert.That(controller.CurrentStep, Is.EqualTo(CharacterCreationController.CreationStep.Birthsign));

            controller.Back();
            Assert.That(controller.CurrentStep, Is.EqualTo(CharacterCreationController.CreationStep.PersonalityQuestions));
            controller.SelectAnswerByIndex(1);
            Assert.That(controller.CurrentStep, Is.EqualTo(CharacterCreationController.CreationStep.Birthsign));
        }

        // FRP-02 step 6 / BOOT-03: the opening page owns input until it is dismissed.
        [UnityTest]
        public IEnumerator OpeningStory_IsModalUntilDismissed()
        {
            var go = new GameObject("InGameUi");
            DomainSimulationAdapter.OpeningHook = "A letter with your name on it.";
            DomainSimulationAdapter.JustCreatedWorld = true;
            go.AddComponent<InGameUiController>();
            yield return null;
            yield return null;
            Assert.That(InGameUiController.ActiveOpeningDismiss, Is.Not.Null);
            Assert.That(InGameUiController.AnyScreenOpen, Is.True, "movement and attacks must wait behind the opening");

            InGameUiController.ActiveOpeningDismiss();
            yield return null;
            Assert.That(InGameUiController.AnyScreenOpen, Is.False);
            Object.Destroy(go);
            yield return null;
        }

        // FRP-20 step 5: the arrival save comes from the destination scene and leaves Quick alone.
        [UnityTest]
        public IEnumerator ArrivalAutosave_StoresTheDestinationPositionInTheAutoSlot()
        {
            var root = Path.Combine(Path.GetTempPath(), "ember-arrival-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var mirror = PlayerPrefs.GetString(EmberSaveService.AuditSaveKey, null);
            EmberSaveService.AuditSaveRootOverride = root;
            foreach (var old in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (old != null && old.name == "PlayerRig") Object.DestroyImmediate(old.gameObject); // left by scene tests
            var rig = new GameObject("PlayerRig");
            rig.transform.position = new Vector3(7f, 0f, 9f);
            var service = new GameObject("SaveService");
            try
            {
                EmberSaveService.RequestArrivalAutosave();
                service.AddComponent<EmberSaveService>();
                yield return null;
                var file = Path.Combine(root, "saves", "auto.json");
                Assert.That(EmberSaveService.AnySaveExists(), Is.True); // waits for the file, which is written beside the game
                Assert.That(File.Exists(file), Is.True);
                Assert.That(SaveEnvelopeCodec.TryDecode(File.ReadAllText(file), out var data, out _), Is.True);
                Assert.That(data.playerPosition, Is.EqualTo(new Vector3(7f, 0f, 9f)));
                Assert.That(File.Exists(Path.Combine(root, "saves", "quick.json")), Is.False);
            }
            finally
            {
                EmberSaveService.AuditSaveRootOverride = null;
                if (string.IsNullOrEmpty(mirror)) PlayerPrefs.DeleteKey(EmberSaveService.AuditSaveKey);
                else PlayerPrefs.SetString(EmberSaveService.AuditSaveKey, mirror);
                Object.Destroy(rig);
                Object.Destroy(service);
                Directory.Delete(root, true);
            }
        }
    }
}
