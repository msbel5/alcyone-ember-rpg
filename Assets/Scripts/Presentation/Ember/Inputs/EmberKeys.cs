using System;
using System.Collections.Generic;
using EmberCrpg.Domain.Configuration;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EmberCrpg.Presentation.Ember.Inputs
{
    /// <summary>
    /// The one list of keys the player can change. Gameplay reads it through <see cref="EmberInput.Pressed"/>,
    /// the on-screen hints through <see cref="Name"/>, and the Keybinds tab edits it with <see cref="TryRebind"/>.
    /// Ids of the screen rows are the in-game screen ids.
    /// </summary>
    public static class EmberKeys
    {
        public sealed class Row
        {
            public readonly string Id;
            public readonly string Label;
            internal readonly Func<InputRuntimeOptions, string> Read;
            internal readonly Action<InputRuntimeOptions, string> Write;

            internal Row(string id, string label, Func<InputRuntimeOptions, string> read, Action<InputRuntimeOptions, string> write)
            {
                Id = id;
                Label = label;
                Read = read;
                Write = write;
            }
        }

        public static readonly IReadOnlyList<Row> All = new[]
        {
            new Row("forward", "Move forward", o => o.MoveUpPath, (o, p) => o.MoveUpPath = p),
            new Row("back", "Move back", o => o.MoveDownPath, (o, p) => o.MoveDownPath = p),
            new Row("left", "Move left", o => o.MoveLeftPath, (o, p) => o.MoveLeftPath = p),
            new Row("right", "Move right", o => o.MoveRightPath, (o, p) => o.MoveRightPath = p),
            new Row("sprint", "Sprint", o => o.SprintPath, (o, p) => o.SprintPath = p),
            new Row("jump", "Jump", o => o.JumpPath, (o, p) => o.JumpPath = p),
            new Row("interact", "Talk / use / open", o => o.InteractPath, (o, p) => o.InteractPath = p),
            new Row("ways", "Other ways to do it", o => o.WaysPath, (o, p) => o.WaysPath = p),
            new Row("attack", "Attack", o => o.MeleeSwingPath, (o, p) => o.MeleeSwingPath = p),
            new Row("save", "Quick save", o => o.SaveQuickPath, (o, p) => o.SaveQuickPath = p),
            new Row("load", "Quick load", o => o.LoadQuickPath, (o, p) => o.LoadQuickPath = p),
            new Row("cursor", "Free the cursor", o => o.ToggleCursorPath, (o, p) => o.ToggleCursorPath = p),
            new Row("character", "Character sheet", o => o.CharacterPath, (o, p) => o.CharacterPath = p),
            new Row("inventory", "Inventory", o => o.InventoryPath, (o, p) => o.InventoryPath = p),
            new Row("worldmap", "World map and travel", o => o.WorldMapPath, (o, p) => o.WorldMapPath = p),
            new Row("journal", "Journal", o => o.JournalPath, (o, p) => o.JournalPath = p),
            new Row("colony", "Settlement", o => o.ColonyPath, (o, p) => o.ColonyPath = p),
            new Row("consul", "Ask the DM", o => o.OraclePath, (o, p) => o.OraclePath = p),
            new Row("crafting", "Crafting", o => o.CraftingPath, (o, p) => o.CraftingPath = p),
            new Row("screens", "All screens", o => o.ScreensPath, (o, p) => o.ScreensPath = p),
            new Row("wait", "Wait one hour", o => o.WaitPath, (o, p) => o.WaitPath = p),
            new Row("rest", "Sleep until dawn", o => o.RestPath, (o, p) => o.RestPath = p),
            new Row("lantern", "Light or put out the lantern", o => o.LanternPath, (o, p) => o.LanternPath = p),
            new Row("say", "Say something aloud", o => o.SayPath, (o, p) => o.SayPath = p),
            new Row("speak", "Hold to speak (microphone)", o => o.SpeakPath, (o, p) => o.SpeakPath = p),
        };

        // Esc and Enter close and confirm, digits cast, arrows also move: a rebind must not take them.
        private static readonly HashSet<string> Reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "escape", "enter", "numpadEnter", "upArrow", "downArrow", "leftArrow", "rightArrow",
            "0", "1", "2", "3", "4", "5", "6", "7", "8", "9",
        };

        private const string KeyboardPrefix = "<Keyboard>/";

        /// <summary>The key as this keyboard labels it, for example "E" or "Left Shift".</summary>
        public static string Name(string id) => NameOfPath(Find(id).Read(EmberRuntimeOptionsProvider.Current.Input));

        public static bool TryRebind(string id, string path, out string reason)
        {
            var row = Find(id);
            if (path == null || !path.StartsWith(KeyboardPrefix, StringComparison.OrdinalIgnoreCase)
                || path.Length == KeyboardPrefix.Length)
            {
                reason = "Only keyboard keys can be assigned.";
                return false;
            }
            if (Reserved.Contains(path.Substring(KeyboardPrefix.Length)))
            {
                reason = NameOfPath(path) + " is reserved.";
                return false;
            }
            var input = EmberRuntimeOptionsProvider.Current.Input;
            foreach (var other in All)
                if (other != row && string.Equals(other.Read(input), path, StringComparison.OrdinalIgnoreCase))
                {
                    reason = NameOfPath(path) + " is already used for: " + other.Label + ".";
                    return false;
                }

            Apply(options => row.Write(options, path));
            PlayerPrefs.SetString(PrefKey(row), path);
            PlayerPrefs.Save();
            reason = row.Label + " is now " + NameOfPath(path) + ".";
            return true;
        }

        public static void ResetToDefaults()
        {
            var defaults = new InputRuntimeOptions();
            Apply(options => { foreach (var row in All) row.Write(options, row.Read(defaults)); });
            foreach (var row in All) PlayerPrefs.DeleteKey(PrefKey(row));
            PlayerPrefs.Save();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void LoadSaved() => Apply(options =>
        {
            foreach (var row in All)
            {
                var path = PlayerPrefs.GetString(PrefKey(row), string.Empty);
                if (path.StartsWith(KeyboardPrefix, StringComparison.OrdinalIgnoreCase)) row.Write(options, path);
            }
        });

        internal static string PrefKey(Row row) => "ember_key_" + row.Id;

        private static Row Find(string id)
        {
            foreach (var row in All) if (row.Id == id) return row;
            throw new ArgumentException("Unknown key id: " + id, nameof(id));
        }

        private static string NameOfPath(string path) => InputControlPath.ToHumanReadableString(
            path, InputControlPath.HumanReadableStringOptions.OmitDevice, Keyboard.current);

        private static void Apply(Action<InputRuntimeOptions> write)
        {
            var next = EmberRuntimeOptionsProvider.Current.Clone();
            write(next.Input);
            EmberRuntimeOptionsProvider.Set(next);
            EmberInput.Reload();
        }
    }
}
