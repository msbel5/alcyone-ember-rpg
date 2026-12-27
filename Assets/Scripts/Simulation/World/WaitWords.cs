using System;
using System.Globalization;
using System.Text.RegularExpressions;
using EmberCrpg.Domain.Core;

namespace EmberCrpg.Simulation.World
{
    /// <summary>Reads "wait three days", "I wait until dusk" or "wait for 6 hours" as minutes from now. A question or a "do not
    /// wait" is none of these. The clock is moved by the same steps as with the key.</summary>
    public static class WaitWords
    {
        public const int MostMinutes = 7 * GameTime.MinutesPerDay;
        private const string Myself = @"^(?:(?:i(?:'ll| will| shall)?|we(?:'ll| will)?|let (?:me|us)|let's|please|now|then|just|yes,?|ok(?:ay)?,?) )*(?:would like to |want to )?wait(?:ing)?\b";
        private static readonly string[] Numbers = { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve" };

        /// <summary>"I rest", "I sleep until dawn" or "we make camp", without a bed or a bench in it. How long is asked on its page.</summary>
        public static bool IsRest(string input)
        {
            string text = Regex.Replace((input ?? string.Empty).Replace('’', '\'').ToLowerInvariant(), @"\s+", " ").Trim().TrimEnd('.', '!');
            return Regex.IsMatch(text, @"^(?:(?:i(?:'ll| will| shall|'d like to| would like to| am going to)?|we(?:'ll| will)?|let (?:me|us)|let's|please|now|then|just|want to|need to|have to|try to|go(?: and)?) )*"
                + @"(?:rest|sleep|nap|camp|lie down|go to (?:sleep|bed)|(?:take|have) a (?:rest|nap|break)|get some (?:rest|sleep)|(?:make|set up|pitch) (?:a |the |my |our )?camp|spend the night)"
                + @"(?: (?:here|now|a while|a bit|a little|awhile|tonight|for a (?:while|bit|moment)|for the night|(?:until|till) (?:the )?(?:dawn|morning|sunrise|tomorrow)))*$");
        }

        /// <param name="words">The time as it is said back: "three days", "until dusk".</param>
        public static bool TryRead(string input, GameTime now, out int minutes, out string words)
        {
            minutes = 0;
            words = null;
            string text = Regex.Replace((input ?? string.Empty).Replace('’', '\'').ToLowerInvariant(), @"\s+", " ").Trim().TrimEnd('.', '!');
            if (text.Contains("?") || Regex.IsMatch(text, @"\b(?:not|never|don'?t|won'?t|cannot|can'?t|if|for (?:me|him|her|them|you|us)|on me)\b") || !Regex.IsMatch(text, Myself)) return false;
            string rest = Regex.Replace(text, Myself, string.Empty).Trim();
            rest = Regex.Replace(rest, @"^(?:here|there)\b ?", string.Empty);

            var until = Regex.Match(rest, @"^(?:until|till|for)(?: the)? (?:(dawn|sunrise|daybreak|morning)|(noon|midday)|(dusk|sunset|evening|nightfall|watch)(?: begins| starts)?|(midnight)|(tomorrow)|(?:it is )?(\d{1,2})(?::(\d\d))?(?: o'clock)? ?(am|pm)?)$");
            if (until.Success)
            {
                int hour = until.Groups[1].Success || until.Groups[5].Success ? 6 : until.Groups[2].Success ? 12 : until.Groups[3].Success ? 18 : until.Groups[4].Success ? 0
                    : int.Parse(until.Groups[6].Value, CultureInfo.InvariantCulture);
                if (until.Groups[8].Success) hour = hour % 12 + (until.Groups[8].Value == "pm" ? 12 : 0);
                int minute = until.Groups[7].Success ? int.Parse(until.Groups[7].Value, CultureInfo.InvariantCulture) : 0;
                if (hour > 24 || minute > 59) return false;
                int at = hour % 24 * 60 + minute, is_ = now.Hour * 60 + now.Minute;
                minutes = (at - is_ + GameTime.MinutesPerDay) % GameTime.MinutesPerDay;
                if (minutes == 0 || until.Groups[5].Success && at > is_) minutes += GameTime.MinutesPerDay;
                if (until.Groups[5].Success) words = "until tomorrow morning";
                else words = "until " + (until.Groups[6].Success ? $"{hour % 24:00}:{minute:00}" : until.Groups[3].Success ? "dusk" : until.Groups[4].Success ? "midnight" : until.Groups[2].Success ? "noon" : "dawn");
                return true;
            }

            var span = Regex.Match(rest, @"^(?:for )?(?:another |the next )?(?:(\d{1,4})|([a-z]+)(?: more)?) ?(minutes?|hours?|days?|nights?|weeks?)$");
            if (!span.Success)
            {
                if (rest.Length > 0 && !Regex.IsMatch(rest, @"^(?:for )?(?:a (?:while|bit|moment)|some time)$")) return false;
                minutes = 60;
                words = "an hour";
                return true;
            }
            int count = span.Groups[1].Success ? int.Parse(span.Groups[1].Value, CultureInfo.InvariantCulture)
                : span.Groups[2].Value == "a" || span.Groups[2].Value == "an" ? 1 : Array.IndexOf(Numbers, span.Groups[2].Value);
            if (count < 1) return false;
            string unit = span.Groups[3].Value.TrimEnd('s');
            long all = (long)count * (unit == "minute" ? 1 : unit == "hour" ? 60 : unit == "week" ? 7 * GameTime.MinutesPerDay : GameTime.MinutesPerDay);
            minutes = (int)Math.Min(all, int.MaxValue);
            words = (count == 1 ? unit == "hour" ? "an" : "one" : count < Numbers.Length ? Numbers[count] : count.ToString(CultureInfo.InvariantCulture)) + " " + unit + (count == 1 ? string.Empty : "s");
            return true;
        }
    }
}
