using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using EmberCrpg.Presentation.Ember.Forge;
using EmberCrpg.Simulation.Forge;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace EmberCrpg.Tests.PlayMode.Models
{
    /// <summary>FRP-21: installing a model, with a folder on this disk in the place of the network.</summary>
    public sealed class ModelInstallerTests
    {
        private string _shop, _home;
        private ModelBootstrap _installer;

        [SetUp]
        public void SetUp()
        {
            string root = Path.Combine(Path.GetTempPath(), "ember-models-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_shop = Path.Combine(root, "shop"));
            _home = Path.Combine(root, "home"); // the first install makes it
            _installer = new GameObject("Installer").AddComponent<ModelBootstrap>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_installer.gameObject);
            Directory.Delete(Path.GetDirectoryName(_shop), true);
        }

        private ModelEntry Offer(string path, int bytes, string hash = null)
        {
            var content = Enumerable.Range(0, bytes).Select(i => (byte)(i * 31 + path.Length)).ToArray();
            string file = Path.Combine(_shop, path.Replace('/', '_'));
            File.WriteAllBytes(file, content);
            using var sha = SHA256.Create();
            return new ModelEntry(path, path, bytes, hash ?? BitConverter.ToString(sha.ComputeHash(content)).Replace("-", "").ToLowerInvariant(), new Uri(file).AbsoluteUri);
        }

        private IEnumerator Install(bool expected, params ModelEntry[] files)
        {
            var work = _installer.Install("a pack", files, _home);
            Assert.That(_installer.Busy, Is.True);
            yield return Finished(work, expected);
        }

        private IEnumerator Finished(Task<bool> work, bool expected)
        {
            for (float since = Time.realtimeSinceStartup; !work.IsCompleted;)
            {
                Assert.That(Time.realtimeSinceStartup - since, Is.LessThan(30f), _installer.Message);
                yield return null;
            }
            Assert.That(work.Result, Is.EqualTo(expected), _installer.Message);
            Assert.That((_installer.Busy, _installer.Pack), Is.EqualTo((false, "")));
            Assert.That(_installer.IsChecked("a pack"), Is.EqualTo(expected));
        }

        private List<string> AtHome => Directory.Exists(_home)
            ? Directory.GetFiles(_home, "*", SearchOption.AllDirectories).Select(f => f.Substring(_home.Length + 1).Replace('\\', '/')).OrderBy(f => f).ToList()
            : new List<string>();

        [UnityTest]
        public IEnumerator EveryFileArrivesWhole_AndASecondTimeNothingIsFetched()
        {
            var files = new[] { Offer("unet/model.onnx", 3000000), Offer("vocab.json", 40) };
            yield return Install(true, files);
            Assert.That(_installer.Message, Is.EqualTo("Installed and checked."));
            Assert.That(AtHome, Is.EqualTo(new[] { "unet/model.onnx", "vocab.json" }));
            foreach (var file in files)
                Assert.That(File.ReadAllBytes(Path.Combine(_home, file.Path)), Is.EqualTo(File.ReadAllBytes(new Uri(file.Url).LocalPath)));

            foreach (var file in Directory.GetFiles(_shop)) File.Delete(file);
            yield return Install(true, files);

            // One byte is enough to notice, and it is said which file.
            var bytes = File.ReadAllBytes(Path.Combine(_home, "vocab.json"));
            bytes[7] ^= 1;
            File.WriteAllBytes(Path.Combine(_home, "vocab.json"), bytes);
            yield return Finished(_installer.Check("a pack", files, _home), false);
            Assert.That(_installer.Message, Is.EqualTo("Damaged or missing: vocab.json"));
        }

        [UnityTest]
        public IEnumerator ADifferentFile_IsThrownAway_AndTheWholeOnesStay()
        {
            yield return Install(false, Offer("good.bin", 5000), Offer("bad.bin", 5000, new string('0', 64)));
            Assert.That(_installer.Message, Is.EqualTo("bad.bin arrived different from the expected file and was thrown away."));
            Assert.That(AtHome, Is.EqualTo(new[] { "good.bin" }));

            var gone = Offer("gone.bin", 5000);
            File.Delete(new Uri(gone.Url).LocalPath);
            yield return Install(false, gone);
            Assert.That(_installer.Message, Does.StartWith("The download stopped: "));
            Assert.That(AtHome, Is.EqualTo(new[] { "good.bin" }));
        }

        [UnityTest]
        public IEnumerator Cancelling_LeavesNoHalfAFile()
        {
            const long size = 400L << 20;
            using (var file = File.Create(Path.Combine(_shop, "large.bin"))) file.SetLength(size);
            var large = new ModelEntry("large", "large.bin", size, new string('0', 64), new Uri(Path.Combine(_shop, "large.bin")).AbsoluteUri);
            string part = Path.Combine(_home, "large.bin.part");
            var work = _installer.Install("a pack", new[] { large }, _home);
            for (float since = Time.realtimeSinceStartup; !File.Exists(part) || !_installer.Message.StartsWith("Downloading");)
            {
                Assert.That(work.IsCompleted || Time.realtimeSinceStartup - since > 30f, Is.False, _installer.Message);
                yield return null;
            }
            Assert.That(_installer.Install("another", new[] { large }, _home).Result, Is.False, "one at a time");
            _installer.Cancel();
            yield return Finished(work, false);
            Assert.That(_installer.Message, Is.EqualTo("Cancelled."));
            Assert.That(AtHome, Is.Empty);
        }

        [UnityTest]
        public IEnumerator WhatIsNotOffered_OrDoesNotFit_IsSaidBeforeAnythingIsFetched()
        {
            yield return Install(false, new ModelEntry("m", "m.bin", 10, new string('0', 64), ""));
            Assert.That(_installer.Message, Is.EqualTo("This model is not offered for download. Copy it from the full game."));
            yield return Install(false, new ModelEntry("m", "m.bin", ModelBootstrap.FreeBytes(_shop), new string('0', 64), new Uri(Path.Combine(_shop, "m.bin")).AbsoluteUri));
            Assert.That(_installer.Message, Does.StartWith("Not enough room on the disk: ").And.EndWith(" free."));
            Assert.That(AtHome, Is.Empty);
        }
    }
}
