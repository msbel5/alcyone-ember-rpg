using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Magic;
using EmberCrpg.Domain.World;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Magic;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    /// <summary>
    /// The player's spells. The rules decide who can be reached, what it costs and what it does. Here they meet the
    /// live body, the person under the crosshair and the words the player reads. A refusal and a fizzle cost nothing.
    /// </summary>
    public sealed partial class DomainSimulationAdapter
    {
        private static readonly SpellTargetValidator SpellTargets = new SpellTargetValidator();
        private static readonly SpellExecutionService Spells = new SpellExecutionService(
            new SpellCastingService(), SpellTargets, new SpellEffectResolutionService(), new SpellCastRollService());
        private static readonly ShieldBuffService TimedSpells = new ShieldBuffService();

        private readonly List<SpellStatus> _spellStatus = new List<SpellStatus>();

        /// <summary>The known spells in the order of their keys.</summary>
        public IReadOnlyList<SpellStatus> ReadSpells()
        {
            _spellStatus.Clear();
            foreach (var id in _world.PlayerKnownSpellIds) _spellStatus.Add(SpellBar.Status(_world, id));
            return _spellStatus;
        }

        /// <summary>Whether what this spell left behind still works.</summary>
        public bool SpellWorks(string spellId) => _world?.PlayerShieldBuffs?.IsActive(spellId) == true;

        /// <summary>How many casts in a hundred succeed.</summary>
        public int SpellChance(SpellDefinition spell)
            => new SpellSuccessChanceService().Calculate(_world.Actors?.FirstByRole(ActorRole.Player), spell).ChancePercent;

        /// <summary>Whether the gesture may begin. If not, the player reads why and when.</summary>
        public bool SpellIsReady(int slot)
        {
            var player = _world.Actors?.FirstByRole(ActorRole.Player);
            if (player == null || !player.IsAlive) return false;
            if (slot < 0 || slot >= _world.PlayerKnownSpellIds.Count) return Refuse("There is no spell on that key.");
            var status = SpellBar.Status(_world, _world.PlayerKnownSpellIds[slot]);
            if (status.Spell == null) return Refuse("You have forgotten how that spell goes.");
            if (status.ReadyIn > 0)
                return Refuse($"{status.Spell.DisplayName} is ready again in {status.ReadyIn} minute{(status.ReadyIn == 1 ? "" : "s")}.");
            return status.Affordable
                || Refuse($"{status.Spell.DisplayName} needs {status.Spell.ManaCost} mana. You have {player.Vitals.Mana.Current}.");
        }

        /// <summary>For the combat screen and the old action bar: they show one opponent, and that one is the target.</summary>
        public bool TryCastSpell(int spellSlotIndex) => TryCastSpell(spellSlotIndex, _worldEncounterId);

        /// <summary>Authored scenes name their people instead of numbering them.</summary>
        public ActorId ActorNamed(string name)
            => _world.Actors.Records.FirstOrDefault(actor => string.Equals(actor.Name, name, StringComparison.Ordinal))?.Id ?? default;

        /// <summary>
        /// Casts at the one under the crosshair. Nobody else is ever chosen: a spell that harms is refused without
        /// one. A touch that heals goes to the friend in front of the player, or to the player when there is none.
        /// </summary>
        public bool TryCastSpell(int slot, ActorId aimed)
        {
            if (!SpellIsReady(slot)) return false;
            var player = _world.Actors.FirstByRole(ActorRole.Player);
            var spell = WorldSpellCatalog.Find(_world.PlayerKnownSpellIds[slot]);
            bool harms = SpellBar.Harms(spell);
            if (!_world.Actors.TryGet(aimed, out var target) || !target.IsAlive) target = null;
            if (harms && target == null) return Refuse($"{spell.DisplayName} needs a target. Aim at someone within {spell.RangeInTiles} m.");
            if (!harms && (target == null || target.Role == ActorRole.Enemy || spell.TargetKind != SpellTargetKind.Touch)) target = player;
            bool onSelf = target.Id.Equals(player.Id);

            var at = PlayerCombatPosition(player);
            var reach = SpellTargets.Validate(spell, player, target, at, _world.NavView);
            if (!reach.Success)
                return Refuse(reach.Error == SpellTargetValidationError.NoClearView
                    ? $"Something stands between you and {target.Name}." : $"{target.Name} is out of reach for {spell.DisplayName}.");
            if (spell.Effects.All(effect => effect.Kind == SpellEffectCode.RestoreHealth) && target.Vitals.Health.Current >= target.Vitals.Health.Max)
                return Refuse(onSelf ? "You are not hurt." : $"{target.Name} is not hurt.");
            if (harms && Spares(target, "Cast it again to hurt them anyway.")) return false;
            if (harms) RaiseAHand(target);

            var cast = Spells.TryExecuteWithRoll(player, spell.TemplateId, _world.PlayerKnownSpellIds, target,
                BlowRng(0x5EE1CA57u), _world.PlayerSpellCooldowns, at, _world.NavView);
            if (cast.Error == SpellExecutionError.CastFizzled)
            {
                WorldCombatFeedbackFeed.RaiseMyBlow(Blow.Fizzled);
                return Refuse($"{spell.DisplayName} slips from your hands. It works {cast.RollThreshold} times in 100, and a failure costs no mana.");
            }
            if (!cast.Success) return Refuse(cast.Message);

            int lasts = TimedSpells.Record(spell, _world.PlayerShieldBuffs);
            _world.Events?.Append(new WorldEvent(_world.Time, WorldEventKind.SpellResolved, player.Id,
                ResolveCombatSiteId(player, target), $"slice_spell_cast id:{spell.TemplateId} mana:{cast.ManaSpent}"));
            if (spell.TemplateId == WorldSpellCatalog.RecallGateTemplateId) RuntimeSpellFxMirror.RecallRequested = true;
            if (harms)
            {
                WorldCombatFeedbackFeed.RaiseHit(target.Id.Value, HitMaterialFor(target));
                WorldCombatFeedbackFeed.RaiseMyBlow(Blow.Hit, cast.TotalDamage, target.Id.Value);
                if (target.IsAlive) DrawInto(target);
            }
            LogCombat(CastLine(spell, cast, target, onSelf, lasts));
            if (cast.TotalHealing > 0) EmberCrpg.Simulation.Quest.PaidWork.Tended(_world, target.Id);
            if (!harms) return true;
            if (!target.IsAlive) FoeFell(target);
            JudgeBlow(target); // after the blow, because a dead victim tells nobody
            return true;
        }

        private bool Refuse(string why)
        {
            LogCombat(why);
            return false;
        }

        private static string CastLine(SpellDefinition spell, SpellExecutionResult cast, ActorRecord target, bool onSelf, int lasts)
        {
            if (cast.TotalDamage > 0) return $"{spell.DisplayName} strikes {target.Name} for {cast.TotalDamage}.";
            if (cast.TotalHealing > 0) return $"{spell.DisplayName} gives {(onSelf ? "you" : target.Name)} back {cast.TotalHealing} health.";
            if (spell.TemplateId == WorldSpellCatalog.RecallGateTemplateId) return "The gate folds the road. You stand where you arrived.";
            string gain = cast.TotalRestoredFatigue > 0 ? $" You feel {cast.TotalRestoredFatigue} fatigue lighter." : "";
            return $"{spell.DisplayName}: {EmberCrpg.Presentation.Ember.UI.InGame.SpellText.Lasting(spell)} for {lasts} minutes.{gain}";
        }
    }
}
