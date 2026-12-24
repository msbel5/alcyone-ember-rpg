using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Magic;
using EmberCrpg.Domain.World;

namespace EmberCrpg.Simulation.Magic
{
    /// <summary>How a known spell stands right now. Times are game minutes.</summary>
    public readonly struct SpellStatus
    {
        public SpellStatus(SpellDefinition spell, int readyIn, int worksFor, bool affordable)
        {
            Spell = spell;
            ReadyIn = readyIn;
            WorksFor = worksFor;
            Affordable = affordable;
        }

        /// <summary>Null for an id the catalog does not have.</summary>
        public SpellDefinition Spell { get; }
        public int ReadyIn { get; }
        public int WorksFor { get; }
        public bool Affordable { get; }
        public bool CanCast => Spell != null && ReadyIn == 0 && Affordable;
    }

    /// <summary>The first places of the known-spell list are the quick bar, in order. The list is saved in that order.</summary>
    public static class SpellBar
    {
        public const int Slots = 5;

        /// <summary>Puts a known spell on a bar slot. The spell that was there takes the other one's place.</summary>
        public static bool TryAssign(List<string> known, string spellId, int slot)
        {
            int from = known == null ? -1 : known.IndexOf(spellId);
            if (from < 0 || slot < 0 || slot >= Slots || slot >= known.Count) return false;
            (known[from], known[slot]) = (known[slot], known[from]);
            return true;
        }

        /// <summary>The spellbook, the quick bar and the world view all ask here, so they cannot disagree.</summary>
        public static SpellStatus Status(WorldState world, string spellId)
        {
            var spell = WorldSpellCatalog.Find(spellId);
            var player = world?.Actors?.FirstByRole(ActorRole.Player);
            return spell == null || player == null ? default : new SpellStatus(
                spell,
                world.PlayerSpellCooldowns.GetRemainingTicks(spellId),
                world.PlayerShieldBuffs.GetRemainingTicks(spellId),
                player.Vitals.Mana.Current >= spell.ManaCost);
        }

        /// <summary>A spell that harms needs somebody to aim at. The others serve the caster or a friend.</summary>
        public static bool Harms(SpellDefinition spell) => spell?.Effects != null && spell.Effects.Any(effect =>
            effect.Kind == SpellEffectCode.DirectDamage || effect.Kind == SpellEffectCode.DirectMana || effect.Kind == SpellEffectCode.DirectFatigue);
    }
}
