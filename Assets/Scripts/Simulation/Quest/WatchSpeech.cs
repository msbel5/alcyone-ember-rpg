using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace EmberCrpg.Simulation.Quest
{
    /// <summary>What somebody wants who speaks of their night of watch or of the lantern.</summary>
    public enum WatchWish { None, Here, Walk, Stand, Back, AskHow, AskPrice, AskPaid, Pay, RefuseToPay, WhereLantern, AskLantern, TakeLantern, Light, PutOut, PutAway, Lantern }

    /// <summary>
    /// Reads one typed sentence about the watch or the lantern. It says what is meant and nothing about what is so: whether there
    /// is a debt, a lantern or a flame is up to the rules. A question asks, a "not" refuses, and neither does anything.
    /// </summary>
    public static class WatchSpeech
    {
        private const string Myself = @"^(?:(?:i(?:'ll|'m| will| shall| am| want to| would like to| have to| need to)?|please|let me|now|then|and|so|just|quickly|carefully|going to|about to|go and|try to) )*";
        private const string Lamp = @"\b(?:lanterns?|lamp)\b", Duty = @"\b(?:watch|nights?|debts?|round|shift|oath|owed?|owing)\b";
        private static readonly string[] Numbers = { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten" };

        /// <param name="nights">How many nights were named. 0 for all of them, -1 when none were.</param>
        public static WatchWish Read(string input, out int nights)
        {
            nights = -1;
            string text = Regex.Replace((input ?? string.Empty).Replace('’', '\'').ToLowerInvariant(), @"\s+", " ").Trim();
            bool asks = StorySpeech.Asks(text), not = StorySpeech.Denies(text);
            if (Is(text, Lamp) && !Is(text, @"\b(?:oil|shop|sell|sells|selling|buy|price|saw|seen|heard|broken|found|lost)\b")) return OfTheLantern(text, asks, not);
            if (Is(text, @"\b(?:past|sneak|bluff|bribe|fine|bounty|wanted|teach|swear|sworn)\b")) return WatchWish.None;

            bool duty = Is(text, Duty);
            if (!asks && not) return Is(text, @"\bpay\b") ? WatchWish.RefuseToPay : WatchWish.None;
            if (asks && Is(text, @"\b(?:did|have|has|am|is|was)\b.*\b(?:pay|paid|settled|quit)\b") && !Is(text, @"\b(?:how|what)\b")) return WatchWish.AskPaid;
            if (!duty) return WatchWish.None;
            if (asks) return Is(text, @"\b(?:pay|price|costs?|gold|coins?|buy|how much)\b") ? WatchWish.AskPrice : WatchWish.AskHow;
            if (Is(text, @"\b(?:pay|paying|settle|buy)\b|\bhere (?:is|are)\b.*\b(?:gold|coins?|money)\b"))
            {
                nights = NightsIn(text);
                return WatchWish.Pay;
            }
            if (Is(text, @"\b(?:hand|give|bring|brought|take)\b.*\bback\b|\b(?:watch|round|shift)\b.*\b(?:done|finished|over|complete)\b|\b(?:done|finished|completed)\b.*\b(?:watch|round|shift)\b")) return WatchWish.Back;
            if (Is(text, @"\b(?:until|till) (?:the )?(?:dawn|morning)\b|\b(?:all|whole) night\b|\bstand\b")) return WatchWish.Stand;
            if (Is(text, @"\b(?:walk|patrol|make|do)\b.*\b(?:round|watch|rounds)\b")) return WatchWish.Walk;
            return Is(text, @"\b(?:here|ready|come|came|take|start|begin|keep|serve|report(?:ing)?)\b") ? WatchWish.Here : WatchWish.None;
        }

        private static WatchWish OfTheLantern(string text, bool asks, bool not)
        {
            if (Is(text, @"\bwhere\b|\bwho has\b|\bdo i (?:have|own|carry)\b|\bhave i (?:got )?(?:a|the|my)\b")) return WatchWish.WhereLantern;
            bool use = Is(text, @"^(?:the |my |a )?(?:lantern|lamp)$|\b(?:use|light|lighting|lit|burn|burns|burning|kindle)\b"); // else it is only spoken of
            if (not) return use ? WatchWish.Lantern : WatchWish.None;
            if (Is(text, @"\b(?:give|hand|pass|bring|fetch)\b|\b(?:may|can|could) i (?:have|get|take)\b|\bi (?:want|need|would like|came for|come for)\b|\byou (?:have|promised)\b|\b(?:my|the) lantern,? please\b")) return WatchWish.AskLantern;
            if (asks) return use ? WatchWish.Lantern : WatchWish.None;
            string said = Regex.Replace(text, Myself, string.Empty);
            if (Is(said, @"^(?:put|turn|blow|switch|snuff|douse|extinguish|quench)\b") && Is(said, @"\b(?:out|off|snuff|douse|extinguish|quench)\b")) return WatchWish.PutOut;
            if (Is(said, @"^(?:light|lighting|lit|ignite|kindle|burn)\b|^(?:turn|switch|put) (?:it |the |my )?(?:lantern |lamp )?on\b")) return WatchWish.Light;
            if (Is(said, @"^(?:put|pack|stow)\b.*\b(?:away|pack|back|bag)\b|^(?:stow|unequip)\b")) return WatchWish.PutAway;
            if (Is(said, @"^(?:take|taking|grab|get|pick|hold|carry|equip|raise|lift|draw)\b")) return WatchWish.TakeLantern;
            return use ? WatchWish.Lantern : WatchWish.None; // setting it down is a deed like any other
        }

        private static int NightsIn(string text)
        {
            var digits = Regex.Match(text, @"\b\d{1,3}\b(?!\s*gold)");
            if (digits.Success) return int.Parse(digits.Value, CultureInfo.InvariantCulture);
            for (int i = 1; i < Numbers.Length; i++) if (Is(text, $@"\b{Numbers[i]}\b")) return i;
            return Is(text, @"\b(?:all|every|everything|both|rest|whole|debt|remaining)\b") ? 0 : Is(text, @"\b(?:a|the|my|this|that|tonight)\b.*\bnight\b") ? 1 : -1;
        }

        private static bool Is(string text, string pattern) => Regex.IsMatch(text, pattern, RegexOptions.CultureInvariant);
    }
}
