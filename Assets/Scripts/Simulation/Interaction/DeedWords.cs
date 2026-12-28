using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using EmberCrpg.Domain.World;

namespace EmberCrpg.Simulation.Interaction
{
    /// <summary>What somebody says they do, before anything is known about the room they are in.</summary>
    public readonly struct DeedWish
    {
        public DeedWish(Deed verb, FixtureKind thing, string words, int quantity, bool agreed)
        {
            Verb = verb;
            Thing = thing;
            Words = words;
            Quantity = quantity;
            Agreed = agreed;
        }

        public Deed Verb { get; }
        /// <summary>None for something small that lies about or is carried.</summary>
        public FixtureKind Thing { get; }
        /// <summary>The sentence in small letters. What is taken, whose it is and where are looked up in it.</summary>
        public string Words { get; }
        /// <summary>How many, 0 for all of them.</summary>
        public int Quantity { get; }
        /// <summary>They said "anyway" after they were told what may come of it.</summary>
        public bool Agreed { get; }
    }

    /// <summary>
    /// Reads one typed sentence as one deed. Only a plain statement about oneself counts: a question, a "not", an "if",
    /// a memory or the words of somebody else are talk. The answer is a wish and no more, the rules decide the rest.
    /// </summary>
    public static class DeedWords
    {
        private const string Door = @"\b(?:door|doorway)\b", Window = @"\b(?:windows?|shutters?|panes?|glass|casement)\b", Chest = @"\b(?:chest|crate|trunk|coffer|strongbox)\b",
            Seat = @"\b(?:bench|seat|chair|stool)\b", Bed = @"\b(?:bed|cot|mattress)\b", Well = @"\b(?:from|at|of|by) the (?:\w+ )?well\b", Table = @"\b(?:table|counter)\b",
            Seal = @"\b(?:seal|sealed door|sealed stone)\b", Crop = @"\b(?:wheat|grain|corn|crops?|fields?|sheaf|sheaves|stalks?)\b";

        // In this order: "take a seat" is no theft, and "break down the door" breaks no window.
        private static readonly (string Verb, Deed Deed, FixtureKind Thing, string Needs)[] Rows =
        {
            (@"(?:leave|give|lay|offer|put)\b.*\b(?:part of my (?:own )?life|some of my (?:own )?life|my (?:own )?life(?: force)?)\b", Deed.Give, FixtureKind.Seal, null),
            (@"(?:unlock|open)\b", Deed.Unlock, FixtureKind.Seal, Seal),
            (@"(?:use|try|turn|put)\b.*\bkey\b.*\b(?:on|in|to|into)\b", Deed.Unlock, FixtureKind.Seal, Seal),
            (@"(?:look|examine|inspect|check|study|listen)\b", Deed.Look, FixtureKind.Seal, Seal),
            (@"(?:pet|stroke|pat|scratch|caress|cuddle)\b", Deed.Pet, FixtureKind.Animal, @"\b(?:cat|kitty|kitten|goat|deer|rat|animal|beast)\b"),
            (@"(?:lead|bring|take|lure|fetch|drive|guide)\b", Deed.Lead, FixtureKind.Animal, @"\b(?:goat|animal|beast)\b"),
            (@"(?:reap|harvest|mow|scythe|cut|gather|bring in)\b", Deed.Reap, FixtureKind.Crop, Crop),
            (@"(?:(?:reap|harvest)|(?:help|bring|gather)\b.*\bharvest)$", Deed.Reap, FixtureKind.Crop, null),
            (@"(?:pick(?! up)|pluck|pull up|tear out)\b", Deed.Take, FixtureKind.Crop, Crop),
            (@"(?:look|examine|inspect|check|study)\b", Deed.Look, FixtureKind.Crop, Crop),
            (@"(?:ask|beg)\b.*\b(?:come in|let me in|enter|go in|come inside)\b", Deed.AskIn, FixtureKind.Door, null),
            (@"(?:knock|rap|tap|bang|pound|hammer)\b(?!.*\bdown\b)", Deed.Knock, FixtureKind.Door, Door),
            (@"(?:knock)(?: once| twice| again| softly| loudly)?$", Deed.Knock, FixtureKind.Door, null),
            (@"(?:unlock)\b", Deed.Unlock, FixtureKind.Chest, Chest),
            (@"(?:unlock)\b", Deed.Unlock, FixtureKind.Door, Door),
            (@"(?:use|try|turn|put)\b.*\bkey\b.*\b(?:on|in|to|into)\b", Deed.Unlock, FixtureKind.Chest, Chest),
            (@"(?:use|try|turn|put)\b.*\bkey\b.*\b(?:on|in|to|into)\b", Deed.Unlock, FixtureKind.Door, Door),
            (@"(?:pick|jimmy|work)\b.*\block\b", Deed.Pick, FixtureKind.Chest, Chest),
            (@"(?:pick|jimmy|work)\b.*\block\b", Deed.Pick, FixtureKind.Door, null),
            (@"(?:smash|break|shatter|crack)\b", Deed.Break, FixtureKind.Window, Window),
            (@"(?:throw|hurl|toss)\b.*\b(?:at|through|into)\b", Deed.Break, FixtureKind.Window, Window),
            (@"(?:force|break|kick|smash|bash|ram|burst|pry|batter)\b", Deed.Force, FixtureKind.Door, Door),
            (@"(?:force|break|kick|smash|bash|pry)\b", Deed.Force, FixtureKind.Chest, Chest),
            (@"(?:look|peer|peek|gaze|glance|spy)\b.*\b(?:through|in|into|at|inside|behind)\b", Deed.Look, FixtureKind.Window, Window),
            (@"(?:search|rummage|rifle|look|go|open|lift|check)\b", Deed.Open, FixtureKind.Chest, Chest),
            (@"(?:open|(?:push|pull)\b.*\bopen)\b", Deed.Open, FixtureKind.Door, Door),
            (@"(?:open|(?:push|pull)\b.*\bopen)\b", Deed.Open, FixtureKind.Window, Window),
            (@"(?:shut|close)\b", Deed.Shut, FixtureKind.Door, Door),
            (@"(?:shut|close)\b", Deed.Shut, FixtureKind.Window, Window),
            (@"(?:shut|close)\b", Deed.Shut, FixtureKind.Chest, Chest),
            (@"(?:sit|rest|settle|take a (?:seat|rest))\b", Deed.Sit, FixtureKind.Seat, Seat),
            (@"(?:sit down|take a seat)$", Deed.Sit, FixtureKind.Seat, null),
            (@"(?:stand up|get up|rise)\b(?: from (?:the|my) (?:bench|seat|chair))?$", Deed.Rise, FixtureKind.Seat, null),
            (@"(?:sleep|lie down|lay down|rest|go to sleep|climb|get|go|crawl)\b", Deed.Sleep, FixtureKind.Bed, Bed),
            (@"(?:drink|have a (?:drink|sip)|take a (?:drink|sip)|quench my thirst)\b", Deed.Drink, FixtureKind.Well, Well),
            (@"(?:put|place|store|stow|stash|lay|set|hide|return)\b.*\b(?:in|into|inside|back)\b", Deed.Put, FixtureKind.Chest, Chest),
            (@"(?:put|place|lay|set|leave)\b.*\b(?:on|onto|upon)\b", Deed.Put, FixtureKind.Table, Table),
            (@"(?:drop|discard|let go of)\b", Deed.Drop, FixtureKind.None, null),
            (@"(?:put|set|lay|leave|place)\b.*\b(?:down|(?:on|to) the (?:floor|ground))\b", Deed.Drop, FixtureKind.None, null),
            (@"(?:take|grab|pocket|steal|pick up|snatch|swipe|pinch|collect)\b", Deed.Take, FixtureKind.None, null),
        };

        private const string Doubt = @"[?“”""]|\b(?:if|not|never|don'?t|won'?t|didn'?t|cannot|would|might|may|can|could|should|must|instead|unless|without|later|tomorrow|yesterday|when|once i|until|maybe|perhaps|wish|told|said|says)\b";
        private const string Myself = @"^(?:i(?:'ll| will| shall)? |/act |then |now )?(?:then |now |just |quietly |carefully |slowly |try to |attempt to |go and )*";
        private static readonly string[] Numbers = { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten" };

        public static bool TryParse(string input, out DeedWish wish)
        {
            wish = default;
            string text = Regex.Replace((input ?? string.Empty).Replace('’', '\'').ToLowerInvariant(), @"\s+", " ").Trim().TrimEnd('.', '!');
            if (text.Length == 0 || Regex.IsMatch(text, Doubt)) return false;
            string said = Regex.Replace(text, Myself, string.Empty);
            bool agreed = said.EndsWith(" " + Anyway, StringComparison.Ordinal);
            if (agreed) said = said.Substring(0, said.Length - Anyway.Length - 1);
            foreach (var row in Rows)
            {
                if (!Regex.IsMatch(said, "^" + row.Verb) || row.Needs != null && !Regex.IsMatch(said, row.Needs)) continue;
                wish = new DeedWish(row.Deed, row.Thing, said, QuantityIn(said), agreed);
                return true;
            }
            return false;
        }

        /// <summary>The word that turns a warning into a yes.</summary>
        public const string Anyway = "anyway";

        /// <summary>Two different deeds in one sentence. The first is offered, and what comes after is asked anew.</summary>
        public static bool IsCompound(string input, out DeedWish first)
        {
            first = default;
            var deeds = new List<DeedWish>();
            foreach (var part in Regex.Split(input ?? string.Empty, @"[,;.]|\b(?:and then|and|then|while|before|after|so)\b", RegexOptions.IgnoreCase))
                if (TryParse(part, out var wish)) deeds.Add(wish);
            if (deeds.Count > 0) first = deeds[0];
            return deeds.Select(deed => deed.Verb).Distinct().Count() > 1;
        }

        private static int QuantityIn(string said)
        {
            if (Regex.IsMatch(said, @"\b(?:all|every|everything)\b")) return 0;
            var digits = Regex.Match(said, @"\b\d{1,4}\b");
            if (digits.Success) return int.Parse(digits.Value, System.Globalization.CultureInfo.InvariantCulture);
            if (Regex.IsMatch(said, @"\b(?:a couple|a pair)\b")) return 2;
            for (int i = 2; i < Numbers.Length; i++) if (Regex.IsMatch(said, $@"\b{Numbers[i]}\b")) return i;
            return 1;
        }

        // What people call the goods of a town. The last word of a thing's own name always counts.
        private static readonly (string Word, string Name)[] OtherNames =
        {
            ("loaf", "bread"), ("loaves", "bread"), ("cloth", "linen"), ("beer", "ale"), ("lockpicks?", "lockpick"), ("picks", "lockpick"), ("oil", "oil"), ("meat", "meat"), ("needle", "sewing"),
        };

        /// <summary>Whether this sentence speaks of a thing with this name: "a piece of bread" means Rye Bread.</summary>
        public static bool Mentions(string said, string name)
        {
            foreach (var word in name.ToLowerInvariant().Split(' '))
                if (word.Length > 2 && Regex.IsMatch(said, $@"\b{Regex.Escape(word)}(?:s|es)?\b")) return true;
            foreach (var other in OtherNames)
                if (name.IndexOf(other.Name, StringComparison.OrdinalIgnoreCase) >= 0 && Regex.IsMatch(said, $@"\b{other.Word}\b")) return true;
            return false;
        }
    }
}
