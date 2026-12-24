using System.Text.RegularExpressions;
using EmberCrpg.Domain.Worldgen;

namespace EmberCrpg.Simulation.AiDm
{
    /// <summary>
    /// The small likings of a person: what they eat, whether they read, how an evening passes. They follow from who it is,
    /// so the same person says the same at the next meeting and after every load, and nobody has to write them down. None
    /// of it names a relative, a house or a duty the world does not have.
    /// </summary>
    public static class Likings
    {
        private static readonly string[] Dishes = { "stew", "bread", "cheese", "fish", "porridge", "apples", "eggs", "soup", "honey", "meat", "ale", "wine", "cider" };
        private static readonly string[] Reasons = { "it fills one for a whole day", "it needs no company", "it tastes the same in every season", "one can eat it standing", "it reminds me that the day is over" };
        private static readonly string[] Evenings = { "sit by the wall and count the lights going out", "sharpen what the day has dulled", "listen to whoever talks longest", "walk to the well and back, twice", "play at stones, and lose" };

        /// <summary>What this person says to an everyday question, or null when it was none.</summary>
        public static string About(NpcSeedRecord who, string question)
        {
            if (who == null || string.IsNullOrWhiteSpace(question)) return null;
            if (Asks(question, @"\b(?:books?|letters?|reads?|reading|write)\b")) return Reading(who.Role);
            if (Asks(question, @"\b(?:mill|miller|millstone)\b")) return "I know of no mill here. What is ground is ground by hand.";
            if (Asks(question, @"\b(?:evenings?|free time|for fun|pastime|sing|songs?|music|dance|games?)\b")) return $"When the work is done I {Evenings[Pick(who, 3, Evenings.Length)]}.";
            string best = Dishes[Pick(who, 1, Dishes.Length)], reason = Reasons[Pick(who, 2, Reasons.Length)];
            foreach (var dish in Dishes)
                if (Asks(question, $@"\b{dish.TrimEnd('s')}s?\b"))
                    return dish == best ? $"{Upper(dish)}? More than anything else on a table. I find {reason}."
                        : Pick(who, dish[0], 2) == 0 ? $"I would not send {dish} back. But give me {best}, {reason}." : $"I leave {dish} to others. Give me {best}, {reason}.";
            return Asks(question, @"\b(?:eat|food|dish|meal|supper|dinner|breakfast|hungry|cook)\b") ? $"{Upper(best)}, whenever I can get it. I find {reason}." : null;
        }

        private static string Reading(NpcRole role)
        {
            switch (role)
            {
                case NpcRole.Sage:
                case NpcRole.Scholar: return "Old lists, mostly. Who owed grain to whom. People lie less when they count.";
                case NpcRole.Priest: return "The same few pages, and they have not worn out yet.";
                case NpcRole.Merchant: return "My own ledger. It is not a happy book.";
                case NpcRole.Innkeeper: return "Only the slate with what people owe me.";
                case NpcRole.Blacksmith: return "I read iron. It tells me when it is ready, and that is enough.";
                case NpcRole.Guard:
                case NpcRole.Knight: return "Names on the watch roll. I am slow at it.";
                default: return "I never learned. I can read the weather well enough.";
            }
        }

        private static bool Asks(string question, string words) => Regex.IsMatch(question, words, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static string Upper(string word) => char.ToUpperInvariant(word[0]) + word.Substring(1);

        private static int Pick(NpcSeedRecord who, int salt, int choices)
        {
            ulong mixed = unchecked((who.Id.Value * 2654435761UL ^ (ulong)who.BirthYear * 40503UL) + (ulong)salt * 11400714819323198485UL);
            return (int)((mixed ^ mixed >> 29) % (ulong)choices);
        }
    }
}
