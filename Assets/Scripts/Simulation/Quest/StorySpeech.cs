using System.Text.RegularExpressions;

namespace EmberCrpg.Simulation.Quest
{
    /// <summary>What somebody wants who speaks of the story in their own words.</summary>
    public enum StoryWish { None, Caravan, Copper, Watch, AskOath, LearnOath, Swear, Refuse, AskPrice, AskPlace }

    /// <summary>
    /// Reads one typed sentence. The word "oath" alone decides nothing: a question stays a question, "I was told to
    /// swear" is no promise and a "not" is a refusal. What a wish then does is up to the quest's own rules.
    /// </summary>
    public static class StorySpeech
    {
        private const string Asking = @"\?|\bif\b|^(?:please |and |so |but |then )*(?:who|whom|whose|what|when|where|why|which|how|is|are|am|was|were|do|does|did|has|have|can|could|will|would|may|might|must|shall|should|tell|explain|describe)\b";
        private const string Not = @"\b(?:not|never|no|nothing|refuse|rather|cannot|can'?t|won'?t|don'?t|didn'?t|wouldn'?t|cancel|forget)\b";
        private const string Swearing = @"\b(?:oaths?|swear(?:ing)?|swore|sworn|vows?|night ?watch)\b";
        private const string Learning = @"\b(?:teach|give) me\b|\bhow\b.*\b(?:swear|take|give|say|make|speak)\b"
            + @"|\b(?:want|wish|ready|like|let me|i will|i'll|i shall|can i|could i|may i)\b(?: \w+){0,3} (?:swear|take|keep|give|learn|say)\b";
        private const string Yes = @"^(?:(?:yes|aye|very well|so be it|all right|okay|ok)\b[ ,.!]*)*";
        public const string OathReply = "I swear it. One night of watch for every life that comes back.";

        // Only a complete reply can bind the player. "I accept the trade" starts like consent.
        private const string Giving = Yes + @"(?:(?:i )?(?:do |hereby |now |solemnly )*(?:swear|vow|accept|confirm)"
            + @"(?: it| (?:the |this )?(?:oath|vow)| to (?:keep|take) the night watch)?"
            + @"|i (?:will |do |now )*(?:give|take) (?:you |the town )?(?:my word|the oath)"
            + @"|i do|yes|aye|so be it)[ .!]*$";
        // Copper pans, a lost ring and the next trade caravan are no part of the story.
        private const string Wares = @"\b(?:pans?|pots?|kettles?|coins?|ore|ingots?|wire|rings?|goods|wares|sells?|selling|buy|trades?|trading|prices?|cheap)\b";
        private const string People = @"\b(?:who|people|folk|they|them|those|travell?ers?|family|kin|brother|sister|mother|father|son|daughter|cousin|husband|wife|friends?|captives?|prisoners?|any(?:one|body)|some(?:one|body)|others?|names?|last ones?)\b|\bthe missing\b(?: ones)?(?=[ ]*(?:[?.!,]|$))";
        private const string Price = @"\b(?:owe|costs?|price)\b|\bhow (?:long|many nights)\b";
        private const string Leaving = @"^(?:back|later|leave|stop|wait|nevermind)\b";

        /// <param name="reader">Whether they speak to somebody who can read the copper. Only there is a price the oath's.</param>
        /// <param name="offered">Whether the oath and its price are on the table right now.</param>
        public static StoryWish Read(string text, bool reader, bool offered)
        {
            text = Regex.Replace((text ?? string.Empty).Replace('’', '\''), @"\s+", " ").Trim();
            if (offered && string.Equals(text, OathReply, System.StringComparison.OrdinalIgnoreCase)) return StoryWish.Swear;
            bool asks = Is(text, Asking), not = Is(text, Not), oath = Is(text, Swearing);
            if (!asks && !not && offered && Is(text, Giving)) return StoryWish.Swear;
            if (!asks && offered && (not || Is(text, Leaving))) return StoryWish.Refuse;
            if (!asks && !not && Is(text, @"\b(?:here|ready|come|came|take)\b.*\b(?:my|the) (?:night ?)?(?:watch|lantern)\b") && !Is(text, @"\b(?:oath|teach)\b")) return StoryWish.Watch;
            if (asks && !not && (reader || oath) && Is(text, Price) && Is(text, @"\?|^(?:and |so |but )*(?:what|how)\b")) return StoryWish.AskPrice;
            if (asks && !not && (oath || offered) && Is(text, @"\b(?:where|which way|how far)\b")) return StoryWish.AskPlace;
            if (oath) return not && !asks ? StoryWish.Refuse : Is(text, Learning) || Is(text, Giving) ? StoryWish.LearnOath : StoryWish.AskOath;
            if (not) return StoryWish.None;
            if (Is(text, @"\binscription\b") || Is(text, @"\bcopper\b") && !Is(text, Wares)) return StoryWish.Copper;
            return Is(text, @"\bcaravan\b") && !Is(text, Wares) || Is(text, @"\b(?:missing|vanished|disappeared)\b") && Is(text, People) ? StoryWish.Caravan : StoryWish.None;
        }

        /// <summary>Whether it is a question, whatever stands at its end.</summary>
        internal static bool Asks(string text) => Is(text, Asking);
        internal static bool Denies(string text) => Is(text, Not);

        private static bool Is(string text, string pattern)
            => Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }
}
