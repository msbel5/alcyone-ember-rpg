using System.Collections.Generic;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.UI.InGame
{
    /// <summary>
    /// The last few things that happened, as the player reads them: a hit, a refusal, "Saved.". Each line leaves
    /// by itself after a few seconds and never takes the place of the quest line.
    /// </summary>
    public static class HudNotice
    {
        private const int MaxLines = 3;
        private const float Seconds = 6f;
        private static readonly List<(string Text, float Until)> Lines = new List<(string, float)>();

        public static void Show(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            Lines.RemoveAll(line => line.Text == text);
            Lines.Add((text, Time.unscaledTime + Seconds));
            if (Lines.Count > MaxLines) Lines.RemoveAt(0);
        }

        /// <summary>What a page has just told in full needs no second telling below it.</summary>
        public static void Clear() => Lines.Clear();

        public static string Read()
        {
            Lines.RemoveAll(line => Time.unscaledTime > line.Until);
            return Lines.Count == 0 ? string.Empty : string.Join("\n", Lines.ConvertAll(line => line.Text));
        }
    }
}
