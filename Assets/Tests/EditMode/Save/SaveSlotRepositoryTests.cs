using System;
using System.IO;
using System.Linq;
using EmberCrpg.Data.Save;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.Save
{
    public sealed class SaveSlotRepositoryTests
    {
        private string _root;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "ember-slotrepo-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_root))
                Directory.Delete(_root, true);
        }

        [Test]
        public void SaveTyped_RoundtripsPayloadAndMetadata()
        {
            var repo = new FileSaveRepository(_root);
            var slot = SaveSlotId.Manual(2);
            var payload = PayloadJson("Scene_A", 7, 128);
            var meta = new SaveSlotMetadata
            {
                metadataVersion = 1,
                envelopeVersion = 3,
                schemaVersion = 7,
                slotKind = "Manual",
                slotIndex = 2,
                label = "Before Boss",
                sceneName = "Scene_A",
                playtimeMinutes = 128,
                savedAtUtcIso = "2026-05-31T20:38:00Z",
                thumbnailPath = string.Empty
            };

            repo.Save(slot, payload, meta);

            Assert.That(repo.SlotExists(slot), Is.True);
            Assert.That(repo.TryLoadPayload(slot, _ => true, out var loadedPayload), Is.True);
            Assert.That(loadedPayload, Is.EqualTo(payload));
            Assert.That(repo.TryLoadMetadata(slot, out var loadedMeta), Is.True);
            Assert.That(loadedMeta.slotKind, Is.EqualTo("Manual"));
            Assert.That(loadedMeta.slotIndex, Is.EqualTo(2));
            Assert.That(loadedMeta.label, Is.EqualTo("Before Boss"));
            Assert.That(loadedMeta.sceneName, Is.EqualTo("Scene_A"));
            Assert.That(loadedMeta.playtimeMinutes, Is.EqualTo(128));
            Assert.That(loadedMeta.schemaVersion, Is.EqualTo(7));
            Assert.That(loadedMeta.envelopeVersion, Is.EqualTo(3));
        }

        // FRP-39, ITEM-03: a newer version may put a game in order. The file as the older one left it stays, until the slot itself is deleted.
        [TestCase(true)]
        [TestCase(false)]
        public void ANewerVersion_KeepsTheLastFileOfTheOlderOne(bool withSidecar)
        {
            var repo = new FileSaveRepository(_root);
            void Write(string scene, int schema)
            {
                var meta = Meta(scene, "Auto");
                meta.schemaVersion = schema;
                repo.Save(SaveSlotId.Auto, PayloadJson(scene, schema, 20), meta);
            }
            string kept = repo.SlotPath(SaveSlotId.Auto) + ".v5";
            Write("first", 5);
            Write("second", 5);
            Assert.That(File.Exists(kept), Is.False);
            if (!withSidecar) File.Delete(repo.MetadataPath(SaveSlotId.Auto));
            Write("third", 6);
            Write("fourth", 6);
            Assert.That(File.ReadAllText(kept), Is.EqualTo(PayloadJson("second", 5, 20)));
            Assert.That(repo.TryLoadPayload(SaveSlotId.Auto, _ => true, out var now) ? now : null, Is.EqualTo(PayloadJson("fourth", 6, 20)));
            Assert.That(repo.ListAll(4).Count, Is.EqualTo(1), "the list shows one game");
            repo.Delete(SaveSlotId.Auto);
            Assert.That(Directory.GetFiles(Path.GetDirectoryName(kept)), Is.Empty);
        }

        /// <summary>FRP-46, SAFE-01: what a player keeps beside a slot under a name that looks like it is theirs.</summary>
        [TestCase(SaveSlotKind.Quick)]
        [TestCase(SaveSlotKind.Auto)]
        [TestCase(SaveSlotKind.Manual)]
        [TestCase(SaveSlotKind.Legacy)]
        public void Delete_TakesTheSlotsOwnFiles_AndNothingThatOnlyLooksLikeThem(SaveSlotKind kind)
        {
            var repo = new FileSaveRepository(_root);
            var slot = new SaveSlotId(kind);
            string file = repo.SlotPath(slot);
            repo.Save(SaveSlotId.Manual(7), PayloadJson("another", 6, 1), Meta("another", "another"));
            foreach (string theirs in new[] { ".bak", ".keep", ".v5.personal", ".v0", ".v05", ".v+5", ".v", ".v5.1", ".v5x", ".corrupt.notes", ".corrupt.1", ".corrupt.02", ".tmp.old", "2.bak" })
                File.WriteAllText(file + theirs, "the player's own " + theirs);
            Directory.CreateDirectory(file + ".v7");
            File.WriteAllText(Path.Combine(file + ".v7", "inside"), "a folder of theirs");
            var before = Files();

            Assert.That(repo.Delete(slot), Is.False, "there is no game in it");
            Assert.That(Files(), Is.EqualTo(before), "so there is nothing to take away");

            repo.Save(slot, PayloadJson("mine", 6, 1), Meta("mine", "mine"));
            string[] own = { ".v5", ".v5.2", ".corrupt", ".corrupt.2", ".corrupt.10", ".tmp" };
            foreach (string mine in own) File.WriteAllText(file + mine, mine);
            Assert.That(repo.Delete(slot), Is.True);
            Assert.That(Files(), Is.EqualTo(before), "the slot is gone with its own copies, and the rest is as it was");

            foreach (string mine in own) File.WriteAllText(file + mine, "put here since");
            before = Files();
            Assert.That(repo.Delete(slot), Is.False);
            Assert.That(Files(), Is.EqualTo(before), "an empty slot owns nothing");
        }

        /// <summary>FRP-46, SAFE-02: the file says itself which version wrote it. The sidecar is written after it and may be missing or old.</summary>
        [TestCase("old")]
        [TestCase("broken")]
        [TestCase("missing")]
        [TestCase("never written")]
        public void TheLastFileOfAnOlderVersion_Stays_WhateverTheSidecarSays(string sidecar)
        {
            var repo = new FileSaveRepository(_root);
            string note = repo.MetadataPath(SaveSlotId.Auto), kept = repo.SlotPath(SaveSlotId.Auto) + ".v5", five = PayloadJson("five", 5, 20);
            Write(repo, five, 5);
            string old = File.ReadAllText(note);
            if (sidecar == "never written") Directory.CreateDirectory(note + ".tmp"); // so from now on nobody can write one
            foreach (string scene in new[] { "six", "six again", "six once more" })
            {
                Write(repo, PayloadJson(scene, 6, 21), 6);
                if (sidecar == "old") File.WriteAllText(note, old);
                if (sidecar == "broken") File.WriteAllText(note, "{");
                if (sidecar == "missing") File.Delete(note);
            }
            Assert.That(File.ReadAllText(kept), Is.EqualTo(five));
            Assert.That(Files().Keys.Count(name => name.StartsWith("auto.json")), Is.EqualTo(2), "two files of one version leave no copy");
            Assert.That(new FileSaveRepository(_root).TryLoadPayload(SaveSlotId.Auto, _ => true, out var now) ? now : null, Is.EqualTo(PayloadJson("six once more", 6, 21)));
        }

        [Test]
        public void WhatIsReplaced_StaysBeside_WhenItIsOfAnotherVersion_OrNobodyCanTell()
        {
            var repo = new FileSaveRepository(_root);
            string file = repo.SlotPath(SaveSlotId.Auto);
            Write(repo, PayloadJson("five", 5, 1), 5);
            Write(repo, PayloadJson("six", 6, 1), 6);
            File.WriteAllText(file, PayloadJson("another five", 5, 2)); // put back by hand, under a sidecar that says six
            Write(repo, PayloadJson("six", 6, 2), 6);
            File.WriteAllText(file, "half a file");
            Write(repo, PayloadJson("six", 6, 3), 6);
            Assert.That(new[] { ".v5", ".v5.2", ".corrupt" }.Select(end => File.ReadAllText(file + end)),
                Is.EqualTo(new[] { PayloadJson("five", 5, 1), PayloadJson("another five", 5, 2), "half a file" }));
        }

        /// <summary>FRP-46, SAFE-03: wherever it breaks off, the last good game and its copies are still there and nobody says "saved".</summary>
        [TestCase("no room to write")]
        [TestCase("it cannot be read back")]
        [TestCase("somebody holds the file")]
        public void AWriteThatBreaksOff_LeavesWhatWasThere(string what)
        {
            var repo = new FileSaveRepository(_root);
            string file = repo.SlotPath(SaveSlotId.Auto);
            Write(repo, PayloadJson("four", 4, 1), 4);
            Write(repo, PayloadJson("five", 5, 1), 5);
            var before = Files();
            if (what == "no room to write") Directory.CreateDirectory(file + ".tmp");
            using (what == "somebody holds the file" ? new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read) : null)
                Assert.That(() => Write(repo, PayloadJson("six", 6, 1), 6, what == "it cannot be read back" ? _ => false : (Func<string, bool>)null), Throws.InstanceOf<SystemException>());
            var after = Files();
            after.Remove("auto.json.tmp"); // what could not be put in place yet
            Assert.That(after, Is.EqualTo(before));
        }

        private System.Collections.Generic.SortedDictionary<string, string> Files()
            => new System.Collections.Generic.SortedDictionary<string, string>(Directory.GetFiles(Path.Combine(_root, "saves"), "*", SearchOption.AllDirectories)
                .ToDictionary(path => path.Substring(Path.Combine(_root, "saves").Length + 1), File.ReadAllText), StringComparer.Ordinal);

        private static void Write(FileSaveRepository repo, string payload, int schema, Func<string, bool> isGood = null)
        {
            var meta = Meta("somewhere", "Auto");
            meta.schemaVersion = schema;
            repo.Save(SaveSlotId.Auto, payload, meta, isGood);
        }

        [Test]
        public void ListAll_DeterministicOrder_QuickAutoManualAscending()
        {
            var repo = new FileSaveRepository(_root);
            repo.Save(SaveSlotId.Manual(2), PayloadJson("M2", 1, 20), Meta("M2", "Manual 3"));
            repo.Save(SaveSlotId.Quick, PayloadJson("Q", 1, 10), Meta("Q", "Quick"));
            repo.Save(SaveSlotId.Auto, PayloadJson("A", 1, 11), Meta("A", "Auto"));
            repo.Save(SaveSlotId.Manual(0), PayloadJson("M0", 1, 12), Meta("M0", "Manual 1"));

            var all = repo.ListAll(4);

            Assert.That(all.Count, Is.EqualTo(4));
            Assert.That(all.Select(x => x.slotKind).ToArray(), Is.EqualTo(new[] { "Quick", "Auto", "Manual", "Manual" }));
            Assert.That(all.Select(x => x.slotIndex).ToArray(), Is.EqualTo(new[] { 0, 0, 0, 2 }));
            Assert.That(all.Select(x => x.sceneName).ToArray(), Is.EqualTo(new[] { "Q", "A", "M0", "M2" }));
        }

        [Test]
        public void Delete_RemovesPayloadSidecarAndCorruptSiblings()
        {
            var repo = new FileSaveRepository(_root);
            var slot = SaveSlotId.Manual(1);
            repo.Save(slot, PayloadJson("DeleteMe", 4, 99), Meta("DeleteMe", "DeleteMe"));

            File.WriteAllText(repo.SlotPath(slot) + ".corrupt", "x");
            File.WriteAllText(repo.SlotPath(slot) + ".corrupt.2", "y");

            Assert.That(repo.Delete(slot), Is.True);
            Assert.That(repo.SlotExists(slot), Is.False);
            Assert.That(File.Exists(repo.MetadataPath(slot)), Is.False);
            Assert.That(File.Exists(repo.SlotPath(slot) + ".corrupt"), Is.False);
            Assert.That(File.Exists(repo.SlotPath(slot) + ".corrupt.2"), Is.False);
            Assert.That(repo.Delete(slot), Is.False);
        }

        [Test]
        public void ListAll_CorruptSidecar_ReconstructsFromPayload()
        {
            var repo = new FileSaveRepository(_root);
            var slot = SaveSlotId.Manual(0);
            repo.Save(slot, PayloadJson("Forge", 5, 3456), Meta("WrongScene", "Old Label"));

            File.WriteAllText(repo.MetadataPath(slot), "{");
            Assert.That(repo.TryLoadMetadata(slot, out _), Is.False, "sidecar should be rejected as corrupt");

            var all = repo.ListAll(1);
            Assert.That(all.Count, Is.EqualTo(1));
            Assert.That(all[0].slotKind, Is.EqualTo("Manual"));
            Assert.That(all[0].slotIndex, Is.EqualTo(0));
            Assert.That(all[0].sceneName, Is.EqualTo("Forge"));
            Assert.That(all[0].playtimeMinutes, Is.EqualTo(3456));
            Assert.That(all[0].schemaVersion, Is.EqualTo(5));
            Assert.That(all[0].savedAtUtcIso, Is.EqualTo(string.Empty));
        }

        private static SaveSlotMetadata Meta(string sceneName, string label)
        {
            return new SaveSlotMetadata
            {
                metadataVersion = 1,
                envelopeVersion = 1,
                schemaVersion = 1,
                slotKind = "Manual",
                slotIndex = 0,
                label = label,
                sceneName = sceneName,
                playtimeMinutes = 1,
                savedAtUtcIso = "2026-05-31T20:38:00Z",
                thumbnailPath = string.Empty
            };
        }

        private static string PayloadJson(string sceneName, int schemaVersion, long totalMinutes)
        {
            var domain = "{\"schemaVersion\":" + schemaVersion + ",\"totalMinutes\":" + totalMinutes + "}";
            var escapedDomain = domain.Replace("\\", "\\\\").Replace("\"", "\\\"");
            return "{\"sceneName\":\"" + sceneName + "\",\"domainStateJson\":\"" + escapedDomain + "\"}";
        }
    }
}
