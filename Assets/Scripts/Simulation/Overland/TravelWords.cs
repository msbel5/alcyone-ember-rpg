using System.Text.RegularExpressions;

namespace EmberCrpg.Simulation.Overland
{
    /// <summary>Reads "I travel back to town", "let's go to Skithyathu" or "I leave this place" as the wish to be somewhere else. It
    /// only says where to, in the words of whoever said it. Whether there is such a place is for others to know.</summary>
    public static class TravelWords
    {
        private const string Myself = @"^(?:(?:i(?:'ll| will| shall|'d like to| would like to)?|we(?:'ll| will)?|let (?:me|us)|let's|please|now|then|just|want to|wanna|need to|have to|try to) )*";
        private const string Journeys = @"(?:travel|journey|set (?:out|off))\b", Goes = @"(?:go|walk|ride|head|return|march|leave|depart|get out|take me|bring me)\b";
        private static readonly Regex Doubts = new Regex(@"\?|\b(?:not|never|don'?t|won'?t|can'?t|cannot|if|with (?:me|us|you))\b", RegexOptions.CultureInvariant);

        /// <param name="where">What was said of the place, without the small words before it. Empty for "I travel".</param>
        /// <param name="surely">The word means a journey and nothing else. "I go to the bench" does not.</param>
        public static bool TryRead(string input, out string where, out bool surely)
        {
            where = string.Empty;
            string text = Regex.Replace((input ?? string.Empty).Replace('’', '\'').ToLowerInvariant(), @"\s+", " ").Trim().TrimEnd('.', '!');
            var verb = Regex.Match(text, Myself + "(?:(" + Journeys + ")|" + Goes + ")");
            surely = verb.Groups[1].Success;
            if (!verb.Success || Doubts.IsMatch(text)) return false;
            where = Regex.Replace(text.Substring(verb.Length).Trim(), @"^(?:(?:back|home(?= )|out|off|on|straight|again|to|for|toward|towards|into|the|my|our|this|from)\b ?)+(?=\S)", string.Empty).Trim();
            return true;
        }
    }
}
