using System;
using System.Collections.Generic;
using EmberCrpg.Presentation.Ember.Inputs;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;
using static EmberCrpg.Presentation.Ember.UI.Options.OptionsWidgets;

namespace EmberCrpg.Presentation.Ember.UI.Options
{
    /// <summary>
    /// F32: KEYBINDS - every key the game reads. The rows of <see cref="EmberKeys"/> can be changed here;
    /// the fixed ones are listed so the player never has to guess.
    /// </summary>
    [UnityEngine.Scripting.Preserve]
    public sealed class KeybindsSection : IOptionsSection
    {
        public static readonly IReadOnlyList<(string key, string action)> Fixed = new[]
        {
            ("Arrows", "Move"),
            ("Mouse", "Look"),
            ("Left click", "Attack"),
            ("Hold right click", "Guard"),
            ("1 - 9", "Cast the spell in that slot"),
            ("Enter", "Confirm"),
            ("Esc", "Close one screen, or open the pause menu"),
        };

        private const string Help = "Click a key to change it.";
        private const int RowsPerColumn = 14;

        public string Title => "Keybinds";
        public int Order => 30;

        private readonly Dictionary<string, TextMeshProUGUI> _captions = new Dictionary<string, TextMeshProUGUI>();
        private TextMeshProUGUI _status;
        private IDisposable _capture;

        public void Build(Transform mount)
        {
            _capture?.Dispose();
            _captions.Clear();
            _status = Label(mount, Help, new Vector2(24f, -16f), 800f, EmberPalette.ParchmentDim, 16f);
            Button(mount, "RESET KEYS", new Vector2(960f, -16f), 180f, () =>
            {
                _capture?.Dispose();
                EmberKeys.ResetToDefaults();
                _status.text = "All keys are back to their defaults.";
                RefreshKeys();
            });

            int index = 0;
            foreach (var (key, action) in Fixed)
            {
                Label(mount, action, At(index, 0f), 340f, EmberPalette.Parchment, 16f);
                Label(mount, key, At(index++, 372f), 150f, EmberPalette.ParchmentDim, 16f);
            }
            foreach (var row in EmberKeys.All)
            {
                Label(mount, row.Label, At(index, 0f), 340f, EmberPalette.Parchment, 16f);
                TextMeshProUGUI caption = null;
                caption = Button(mount, EmberKeys.Name(row.Id), At(index++, 350f), 170f, () => Capture(row, caption));
                _captions[row.Id] = caption;
            }
        }

        private static Vector2 At(int index, float x)
            => new Vector2(24f + 570f * (index / RowsPerColumn) + x, -62f - 40f * (index % RowsPerColumn));

        private void Capture(EmberKeys.Row row, TextMeshProUGUI caption)
        {
            _capture?.Dispose();
            RefreshKeys();
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null); // Space or Enter must not click this button again
            caption.text = "...";
            _status.text = "Press a key for: " + row.Label + ". Esc cancels.";
            _capture = InputSystem.onAnyButtonPress.CallOnce(control =>
            {
                OptionsScreen.KeyCaptureFrame = Time.frameCount;
                if (_status == null) return; // the tab was closed while it waited
                if (control.device is Keyboard && control.name != "escape")
                {
                    EmberKeys.TryRebind(row.Id, "<Keyboard>/" + control.name, out var message);
                    _status.text = message;
                }
                else _status.text = Help;
                RefreshKeys();
            });
        }

        private void RefreshKeys()
        {
            foreach (var pair in _captions)
                if (pair.Value != null) pair.Value.text = EmberKeys.Name(pair.Key);
        }
    }
}
