#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using EmberCrpg.Data.Save;
using EmberCrpg.Presentation.Ember;
using EmberCrpg.Presentation.Ember.Save;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Presentation.Ember.Worldgen;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Worldgen;
using EmberCrpg.Ui.Foundation;
using NUnit.Framework;
using UnityEngine;

namespace EmberCrpg.Tests.EditMode.Save
{
    /// <summary>FRP-02 step 4, FRP-04 step 1 and FRP-20 step 2: resume, menu and world-cache rules.</summary>
    public sealed class SliceASaveFlowTests
    {
        private string _root;
        private FileSaveRepository _repo;
        private string _prefsSave;
        private int _prefsSlot;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "ember-slice-a-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
            EmberSaveService.AuditSaveRootOverride = _root;
            _repo = new FileSaveRepository(_root);
            _prefsSave = PlayerPrefs.GetString(EmberSaveService.AuditSaveKey, null);
            _prefsSlot = PlayerPrefs.GetInt(EmberSaveService.AuditLastSlotKey, 0);
            PlayerPrefs.DeleteKey(EmberSaveService.AuditSaveKey);
            PlayerPrefs.DeleteKey(EmberSaveService.AuditLastSlotKey);
        }

        [TearDown]
        public void TearDown()
        {
            EmberSaveService.AuditSaveRootOverride = null;
            if (!string.IsNullOrEmpty(_prefsSave)) PlayerPrefs.SetString(EmberSaveService.AuditSaveKey, _prefsSave);
            PlayerPrefs.SetInt(EmberSaveService.AuditLastSlotKey, _prefsSlot);
            Directory.Delete(_root, true);
        }

        [Test]
        public void Resume_UsesTheNewestSaveRatherThanAlwaysQuick()
        {
            Write(SaveSlotId.Quick, "2026-07-28T12:50:43Z", 1);
            Write(SaveSlotId.Manual(2), "2026-07-28T13:00:00Z", 2);
            Write(SaveSlotId.Auto, "2026-07-29T13:04:58Z", 3);

            Assert.That(EmberSaveService.TryResolveLatestSave(out var data), Is.True);
            Assert.That(data.tickIndex, Is.EqualTo(3));
        }

        [TestCase("{\"schemaVersion\":9999}")]
        [TestCase("{\"schemaVersion\":1,\"act")]
        public void Resume_SkipsAnUnreadableWorldAndKeepsItsFile(string brokenWorld)
        {
            Write(SaveSlotId.Auto, "2026-07-28T10:00:00Z", 7);
            Write(SaveSlotId.Quick, "2026-07-29T10:00:00Z", 8, brokenWorld);

            Assert.That(EmberSaveService.TryResolveLatestSave(out var data), Is.True);
            Assert.That(data.tickIndex, Is.EqualTo(7));
            Assert.That(File.Exists(_repo.SlotPath(SaveSlotId.Quick)), Is.True);
        }

        [Test]
        public void ASaveFromANewerBuild_StaysWhereItIs()
        {
            Write(SaveSlotId.Auto, "2026-07-28T10:00:00Z", 7);
            Write(SaveSlotId.Quick, "2026-07-29T10:00:00Z", 8);
            var path = _repo.SlotPath(SaveSlotId.Quick);
            var newer = File.ReadAllText(path).Replace("\"envelopeVersion\":1", "\"envelopeVersion\":99");
            File.WriteAllText(path, newer);

            Assert.That(EmberSaveService.TryResolveLatestSave(out var data), Is.True);
            Assert.That(data.tickIndex, Is.EqualTo(7), "the newest one this build can open");
            Assert.That(EmberSaveService.TryResolveSlot(SaveSlotId.Quick, out _), Is.False);
            Assert.That(File.ReadAllText(path), Is.EqualTo(newer), "neither moved nor rewritten");
        }

        [Test]
        public void ASaveThatCannotBeReadBack_LeavesTheOldOne()
        {
            Write(SaveSlotId.Quick, "2026-07-28T10:00:00Z", 7);
            var path = _repo.SlotPath(SaveSlotId.Quick);
            var old = File.ReadAllText(path);
            Assert.Throws<IOException>(() => _repo.Save(SaveSlotId.Quick, "{\"half\":", null, raw => raw.EndsWith("}")));
            Assert.That(File.ReadAllText(path), Is.EqualTo(old));
            Assert.That(File.Exists(path + ".tmp"), Is.False);
        }

        [Test]
        public void SaveFromUi_WithoutAPlayerDoesNotClaimSuccess()
        {
            var go = new GameObject("SaveServiceWithoutRig");
            try
            {
                UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
                Assert.That(go.AddComponent<EmberSaveService>().SaveFromUi(SaveSlotId.Quick).Success, Is.False);
            }
            finally
            {
                UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void Menu_WithoutAReadableSaveExplainsInsteadOfStartingANewGame(bool loadButton, bool corrupt)
        {
            if (corrupt)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_repo.SlotPath(SaveSlotId.Quick)));
                File.WriteAllText(_repo.SlotPath(SaveSlotId.Quick), "{");
            }
            var go = new GameObject("Menu");
            try
            {
                var menu = go.AddComponent<EmberMainMenuUI>();
                var panel = new RecordingPanel();
                Set(menu, "_titlePanel", panel);
                Set(menu, "_starting", true); // keeps the old fallback from loading a scene during the test
                EmberWorldGenIntent.ShortAdventureSelected = false;

                if (loadButton) menu.LoadGame(); else menu.Continue();

                Assert.That(panel.Status, Does.Contain(corrupt ? "could not be read" : "No saved game"));
                Assert.That(panel.Status, Does.Not.Contain("starting"));
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void WorldCache_DoesNotReturnAnotherStyleForTheSameSeed()
        {
            PlanetWorldContext.Instance.Clear();
            try
            {
                var first = PlanetWorldService.GetOrGenerate(42u, WorldgenParameters.For(WorldStyle.LowFantasy, WorldGenre.Survival));
                Assert.That(PlanetWorldService.GetOrGenerate(42u, WorldgenParameters.For(WorldStyle.LowFantasy, WorldGenre.Survival)), Is.SameAs(first));
                var otherStyle = OtherStyle();
                Assert.That(PlanetWorldService.GetOrGenerate(42u, WorldgenParameters.For(otherStyle, WorldGenre.Survival)), Is.Not.SameAs(first));
            }
            finally { PlanetWorldContext.Instance.Clear(); }
        }

        private static WorldStyle OtherStyle()
        {
            foreach (WorldStyle style in Enum.GetValues(typeof(WorldStyle)))
                if (style != WorldStyle.LowFantasy) return style;
            throw new InvalidOperationException("only one style");
        }

        private void Write(SaveSlotId slot, string savedAt, int tick, string world = "")
        {
            _repo.Save(slot, SaveEnvelopeCodec.Encode(new SaveData
            {
                sceneName = EmberScenes.GeneratedWorld, tickIndex = tick, domainStateJson = world,
            }), new SaveSlotMetadata { metadataVersion = 1, savedAtUtcIso = savedAt, sceneName = EmberScenes.GeneratedWorld });
        }

        private static void Set(object target, string field, object value)
            => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        private sealed class RecordingPanel : IUiPanel
        {
            public string Status = string.Empty;
            public string Id => "TitleMenu";
            public void SetText(string slot, string text) { if (slot == "status") Status = text; }
            public void SetProgress(string slot, float normalized) { }
            public void LogLine(string slot, UiLogSeverity severity, string line) { }
            public void SetThumbnail(string slot, Texture2D texture) { }
            public void SetThumbnailGrid(string slot, System.Collections.Generic.IReadOnlyList<Texture2D> textures) { }
            public void SetVisible(string slot, bool visible) { }
            public void SetButtonHandler(string slot, Action onClick) { }
            public void Dispose() { }
        }
    }
}
#endif
