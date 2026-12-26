#if UNITY_INCLUDE_TESTS
using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Configuration;
using EmberCrpg.Presentation.Ember.Inputs;
using EmberCrpg.Presentation.Ember.UI.Options;
using NUnit.Framework;
using UnityEngine;

namespace EmberCrpg.Tests.EditMode.Ui
{
    // B25/B30 pin: the keybind list must not lie about what the keys do. It used to be a second,
    // hand-written copy of InGameUiController.HandleScreenInput and the two drifted ("Tab → Inventory").
    // Both now read EmberKeys, so these tests pin the default keys, the rebinding rules and the hints.
    public sealed class KeybindsSectionTruthTests
    {
        private readonly Dictionary<string, string> _ownKeys = new Dictionary<string, string>();

        [SetUp]
        public void SetUp()
        {
            // The editor's own rebinds live in PlayerPrefs: keep them aside.
            _ownKeys.Clear();
            foreach (var row in EmberKeys.All)
                _ownKeys[row.Id] = PlayerPrefs.GetString("ember_key_" + row.Id, null);
            EmberKeys.ResetToDefaults();
        }

        [TearDown]
        public void TearDown()
        {
            EmberKeys.ResetToDefaults();
            foreach (var pair in _ownKeys)
                if (!string.IsNullOrEmpty(pair.Value)) PlayerPrefs.SetString("ember_key_" + pair.Key, pair.Value);
            PlayerPrefs.Save();
            EmberRuntimeOptionsProvider.ResetToDefaults();
        }

        private static (string key, string action)[] LoadBindings()
            => KeybindsSection.Fixed.Concat(EmberKeys.All.Select(row => (EmberKeys.Name(row.Id), row.Label))).ToArray();

        [Test]
        public void Bindings_CoverEveryScreenHotkeyInHandleScreenInputSwitch()
        {
            var required = new[] { "Tab", "I", "M", "J", "K", "C", "R", "B", "T", "H", "Esc" };
            var keys = LoadBindings().Select(r => r.key).ToArray();

            foreach (var req in required)
            {
                Assert.That(keys.Any(k => KeyContains(k, req)),
                    $"KeybindsSection is missing a row whose key mentions '{req}' — HandleScreenInput handles it, the cheatsheet must too.");
            }
        }

        [Test]
        public void Bindings_DoNotClaimTabOpensInventory()
        {
            // The exact false label the pre-fix cheatsheet carried. Guard against regression.
            foreach (var (key, action) in LoadBindings())
            {
                var keyMentionsTab = KeyContains(key, "Tab");
                var actionMentionsInventory = (action ?? string.Empty).IndexOf("inventory", StringComparison.OrdinalIgnoreCase) >= 0;
                Assert.That(keyMentionsTab && actionMentionsInventory, Is.False,
                    "Tab does NOT open Inventory in-game — HandleScreenInput routes Tab to the browser and I to inventory.");
            }
        }

        [Test]
        public void Bindings_HaveNoBlankKeyOrAction()
        {
            foreach (var (key, action) in LoadBindings())
            {
                Assert.That(string.IsNullOrWhiteSpace(key), Is.False, "Bindings row has a blank key.");
                Assert.That(string.IsNullOrWhiteSpace(action), Is.False, $"Bindings row for '{key}' has a blank action.");
            }
        }

        [Test]
        public void Rebind_ChangesTheNameAndSurvivesARestart()
        {
            Assert.That(EmberKeys.TryRebind("journal", "<Keyboard>/u", out var message), Is.True, message);
            Assert.That(EmberKeys.Name("journal"), Is.EqualTo("U"));

            EmberRuntimeOptionsProvider.ResetToDefaults(); // what a fresh start of the game sees
            Assert.That(EmberKeys.Name("journal"), Is.EqualTo("J"));
            EmberKeys.LoadSaved();
            Assert.That(EmberKeys.Name("journal"), Is.EqualTo("U"));
        }

        [TestCase("<Keyboard>/m", "World map")] // already the map key
        [TestCase("<Keyboard>/escape", "reserved")]
        [TestCase("<Keyboard>/3", "reserved")]
        [TestCase("<Mouse>/leftButton", "keyboard")]
        public void Rebind_RefusesTakenReservedAndForeignKeys(string path, string reason)
        {
            Assert.That(EmberKeys.TryRebind("journal", path, out var message), Is.False);
            Assert.That(message, Does.Contain(reason));
            Assert.That(EmberKeys.Name("journal"), Is.EqualTo("J"));
        }

        // Case-insensitive whole-token contains — "K" must match "K" but not "Left click".
        private static bool KeyContains(string keyLabel, string token)
        {
            if (string.IsNullOrEmpty(keyLabel) || string.IsNullOrEmpty(token)) return false;
            var parts = keyLabel.Split(new[] { ' ', '/', '+', ',', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var p in parts)
            {
                if (string.Equals(p, token, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }
    }
}
#endif
