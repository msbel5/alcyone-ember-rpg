using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Magic;
using EmberCrpg.Simulation.Magic;

namespace EmberCrpg.Presentation.Ember.UI.InGame
{
    /// <summary>What a spell does, how far it reaches and how long it lasts, in the player's words. The quick bar,
    /// the spellbook and the line after a cast say the same.</summary>
    public static class SpellText
    {
        public static string Effect(SpellDefinition spell)
        {
            if (spell?.Effects == null || spell.Effects.Count == 0) return "No effect";
            string all = string.Join(", ", spell.Effects.Select(Words));
            return char.ToUpperInvariant(all[0]) + all.Substring(1);
        }

        /// <summary>Only what stays for a while.</summary>
        public static string Lasting(SpellDefinition spell)
            => string.Join(", ", spell.Effects.Where(effect => !effect.IsInstantaneous).Select(Words));

        // One tile is one metre and one tick is one game minute.
        public static string Range(SpellDefinition spell)
        {
            if (spell.TargetKind == SpellTargetKind.CasterSelf) return "Yourself";
            if (spell.TargetKind == SpellTargetKind.Touch) return "Touch";
            return spell.RangeInTiles > 0 ? spell.RangeInTiles + " m" : "One target";
        }

        /// <summary>Who it is for, said in full where there is room.</summary>
        public static string Target(SpellDefinition spell)
        {
            if (spell.TargetKind == SpellTargetKind.CasterSelf) return "Yourself";
            if (spell.TargetKind == SpellTargetKind.Touch) return "The friend in front of you, or yourself";
            return "Whoever you aim at, up to " + spell.RangeInTiles + " m";
        }

        public static string Duration(SpellDefinition spell)
        {
            int ticks = spell.Effects == null || spell.Effects.Count == 0 ? 0 : spell.Effects.Max(effect => effect.DurationTicks);
            return ticks > 0 ? ticks + " minutes" : "Instant";
        }

        /// <summary>The second line of a quick bar slot: what it still does, when it is ready, or what it costs.</summary>
        public static string Slot(SpellStatus status)
        {
            if (status.Spell == null) return "";
            if (status.WorksFor > 0) return status.WorksFor + " min left";
            if (status.ReadyIn > 0) return "in " + status.ReadyIn + " min";
            return Range(status.Spell) + " · " + status.Spell.ManaCost + " MP";
        }

        /// <summary>The same three facts in full.</summary>
        public static string Now(SpellStatus status)
        {
            var words = new List<string>();
            if (status.WorksFor > 0) words.Add("Works for " + status.WorksFor + " more minutes");
            if (status.ReadyIn > 0) words.Add("Ready in " + status.ReadyIn + " minutes");
            if (!status.Affordable) words.Add("Not enough mana");
            return words.Count == 0 ? "Ready" : string.Join(". ", words);
        }

        private static string Words(SpellEffectSpec effect)
        {
            if (effect.Kind == SpellEffectCode.DirectDamage) return effect.Magnitude + " damage";
            if (effect.Kind == SpellEffectCode.RestoreHealth) return "restores " + effect.Magnitude + " health";
            if (effect.Kind == SpellEffectCode.RestoreFatigue) return "restores " + effect.Magnitude + " fatigue";
            if (effect.Kind == SpellEffectCode.RestoreMana) return "restores " + effect.Magnitude + " mana";
            if (effect.Kind == SpellEffectCode.ShieldBuff) return "takes the next " + effect.Magnitude + " damage";
            if (effect.Kind == SpellEffectCode.DirectMana) return "drains " + effect.Magnitude + " mana";
            if (effect.Kind == SpellEffectCode.DirectFatigue) return "drains " + effect.Magnitude + " fatigue";
            switch (effect.Kind.Code)
            {
                case "light": return "lights the way";
                case "haste": return "faster steps";
                case "recall": return "back to where you arrived";
                default: return effect.Kind.Code.Replace('_', ' ');
            }
        }
    }
}
