using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace EmberCrpg.Simulation.AiDm
{
    /// <summary>
    /// What the player already knows, one sentence per subject. The Dungeon Master answers from this list and
    /// from nothing else: it grounds the model, it answers alone when the model is off, and it refuses a model
    /// sentence that brings a name or a number the player never heard.
    /// </summary>
    public sealed class DmKnowledge
    {
        private const RegexOptions Loose = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        private static readonly Regex NotForAsking = new Regex(
            @"\b(?:set|give|add|grant|raise|make|change)\b.*\b(?:gold|coins?|items?|level|health|mana|xp)\b|\b(?:secrets?|hidden|killer|murderer|traitor|future)\b", Loose);

        private readonly List<(string Keys, string Text)> _facts = new List<(string, string)>();
        private string _certain;

        /// <param name="keys">Words of a question this fact answers, as a regex alternation.</param>
        /// <param name="certain">Whoever asks for this needs the thing itself. A model would only tell it wrong.</param>
        public DmKnowledge Add(string keys, string text, bool certain = false)
        {
            if (string.IsNullOrWhiteSpace(text)) return this;
            _facts.Add((keys, text.Trim()));
            if (certain) _certain = keys;
            return this;
        }

        /// <summary>The question has an answer the rules give word for word.</summary>
        public bool IsCertain(string question) => _certain != null && Regex.IsMatch(question ?? string.Empty, @"\b(?:" + _certain + @")\b", Loose);

        public override string ToString() => string.Join("\n", _facts.Select(fact => fact.Text));

        public string Answer(string question)
        {
            if (string.IsNullOrWhiteSpace(question)) return string.Join(" ", _facts.Take(2).Select(fact => fact.Text));
            if (NotForAsking.IsMatch(question)) return "That is not known to you, and asking does not change the world.";
            var hits = _facts.Where(fact => Regex.IsMatch(question, @"\b(?:" + fact.Keys + @")\b", Loose)).Take(3).ToList();
            if (hits.Count > 0) return string.Join(" ", hits.Select(fact => fact.Text));
            return "You do not know that yet. " + _facts.Select(fact => fact.Text).FirstOrDefault();
        }

        /// <summary>True when a model line only repeats names and numbers from these facts. A name may also come
        /// from the player's own words, a number may not: "set my gold to 999" must not echo back as done.</summary>
        public bool Supports(string line, string question = null)
        {
            string known = ToString();
            foreach (Match number in Regex.Matches(line, @"\d+"))
                if (!Regex.IsMatch(known, @"(?<!\d)" + number.Value + @"(?!\d)")) return false;
            foreach (Match name in Regex.Matches(line, @"(?<=[\p{Ll},;:] )\p{Lu}\p{Ll}{2,}")) // not the first word of a sentence
                if (known.IndexOf(name.Value, StringComparison.OrdinalIgnoreCase) < 0
                    && (question ?? string.Empty).IndexOf(name.Value, StringComparison.OrdinalIgnoreCase) < 0) return false;
            return true;
        }
    }
}
