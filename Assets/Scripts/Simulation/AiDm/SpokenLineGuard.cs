using System.Text.RegularExpressions;

namespace EmberCrpg.Simulation.AiDm
{
    /// <summary>
    /// What a model may say in somebody's name. The rules give the answer and the model only lends a voice, so a line
    /// that swears, pays, promises or ends something, that names a distance or a direction, or that brings a name or a
    /// number nobody told it, is dropped and never remembered.
    /// </summary>
    public static class SpokenLineGuard
    {
        private const RegexOptions Loose = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

        // Words given, debts, prizes and the steps of the story belong to the rules.
        private static readonly Regex Binding = new Regex(
            @"\b(?:oaths?|swear(?:s|ing)?|swore|sworn|vow(?:s|ed)?|pledge[ds]?|promise[ds]?)\b|\b(?:my|your|his|her|their) word\b" +
            @"|\byou(?:'ve| have| had|'d)?(?: already| once| just)? (?:agreed|accepted|owed?|paid|won|earned|completed|finished|defeated|killed|slain|slew|found|freed|saved|rescued)\b" +
            @"|\b(?:i|we)(?:'ll| will| shall) (?:give|grant|pay|reward|lend|open|join|follow|come|go|teach|take|lead|sell|forge|help|send|meet)\b" +
            @"|\b(?:quests?|missions?|rewards?|bount(?:y|ies)|gold|coins?|warden|seal|copper|inscription|caravan|missing|vanish(?:ed)?|captives?|prophecy)\b", Loose);

        private static readonly Regex Measure = new Regex(
            @"\b(?:north|south|east|west)(?:east|west)?(?:ern|wards?)?\b" +
            @"|\b(?:an?|one|two|three|four|five|six|seven|eight|nine|ten|dozen|few|several|many|hundreds?|thousands?)(?: of)? (?:hours?|days?|weeks?|months?|years?|miles?|leagues?|nights?)\b", Loose);

        // The machine and not the person: it speaks of the talk itself, or of its duty to help.
        private static readonly Regex Machine = new Regex(
            @"\bas an? (?:ai|assistant|language model)\b|\blanguage model\b|\b(?:current|this|our|previous) (?:context|conversation|prompt|response|message)\b|\blast thing you said\b|\b(?:plan|give|provide|formulate) (?:an? )?(?:response|answer)\b" +
            @"|\bwaiting for you to (?:ask|say|speak|respond)\b|\bi apologi[sz]e\b|\b(?:how|what) (?:can|may|could) i (?:assist|help|do for)\b|\bassist (?:you|with)\b|\bi (?:am|'m) (?:unable|not able|here) to\b|\b(?:the )?(?:player|user|npc)\b", Loose);

        private static readonly Regex Label = new Regex(@"^[\p{L} ]{2,30}:\s", RegexOptions.CultureInvariant); // it speaks for somebody else

        /// <param name="told">Everything the model was told. What stands there may be said again.</param>
        /// <param name="question">The player's own words. A name in them may be repeated, a number may not.</param>
        public static bool Holds(string line, string told, string question)
        {
            if (string.IsNullOrWhiteSpace(line) || Label.IsMatch(line) || Binding.IsMatch(line) || Machine.IsMatch(line)) return false;
            foreach (Match measure in Measure.Matches(line))
                if ((told ?? string.Empty).IndexOf(measure.Value, System.StringComparison.OrdinalIgnoreCase) < 0) return false;
            return new DmKnowledge().Add(string.Empty, told).Supports(line, question);
        }

        /// <summary>A model that runs out of things to say repeats itself. Each sentence of an answer is kept once.</summary>
        public static string WithoutEcho(string line)
        {
            if (string.IsNullOrEmpty(line)) return string.Empty;
            var said = new System.Collections.Generic.HashSet<string>();
            var kept = new System.Collections.Generic.List<string>();
            foreach (var sentence in Regex.Split(line, @"(?<=[.!?…][”""']?)\s+"))
            {
                string words = Regex.Replace(sentence.ToLowerInvariant(), @"[^\p{L}\p{N}]+", " ").Trim();
                if (words.Length == 0 || said.Add(words)) kept.Add(sentence);
            }
            return string.Join(" ", kept);
        }

        /// <summary>A model that may say only so much stops in the middle of a sentence. What it finished before that is enough.</summary>
        public static string Finished(string line)
        {
            var whole = Regex.Match(line ?? string.Empty, @"^.*[.!?…][”""']?(?=\s|$)", RegexOptions.Singleline);
            return whole.Success ? whole.Value : line ?? string.Empty;
        }

        /// <summary>Whether an old line of a talk claims what only the rules can know. It is not told to a model again.</summary>
        public static bool Binds(string line) => Binding.IsMatch(line ?? string.Empty);
    }
}
