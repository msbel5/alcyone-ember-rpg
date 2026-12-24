using System;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Combat;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Rng;

namespace EmberCrpg.Simulation.Combat
{
    /// <summary>
    /// Orchestrates a single combat action: stamina check -> hit roll -> damage
    /// roll -> emit CombatResolved. Phase 7 Atom 7.
    /// </summary>
    public sealed class CombatActionResolver
    {
        private readonly CombatHitRollService _hit;
        private readonly CombatDamageService _damage;

        public CombatActionResolver(CombatHitRollService hit, CombatDamageService damage)
        {
            _hit = hit ?? throw new ArgumentNullException(nameof(hit));
            _damage = damage ?? throw new ArgumentNullException(nameof(damage));
        }

        public CombatActionOutcome Resolve(
            CombatActionDef action,
            ActorRecord attacker,
            ActorRecord defender,
            int damageBandWidth,
            IDeterministicRng rng,
            GameTime now,
            SiteId siteId,
            WorldEventLog events,
            // F16 EQUIPMENT: gear modifies the dice without mutating the immutable ActorRecord stats —
            // the caller passes the equipped weapon's bonuses (0 = bare hands, the old behaviour).
            int attackerAccuracyBonus = 0,
            int attackerDamageBonus = 0,
            // F28 WARD: defender-side mitigation seam — the caller injects absorption (e.g. the
            // player's shield-buff bag) so the resolver stays ignorant of buff storage (DIP).
            // Receives the rolled damage, returns what actually lands. Null = old behaviour.
            Func<int, int> defenderMitigation = null,
            // A raised guard, on the scale of dodge. Zero = no guard.
            int defenderGuard = 0,
            // Set for a blow somebody watches: it finds a part of the body, and the part scales the damage.
            BodyPartHierarchy bodyParts = null)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));
            if (attacker == null) throw new ArgumentNullException(nameof(attacker));
            if (defender == null) throw new ArgumentNullException(nameof(defender));
            if (events == null) throw new ArgumentNullException(nameof(events));
            if (siteId.IsEmpty) throw new ArgumentException("SiteId must be non-empty.", nameof(siteId));

            if (attacker.Vitals.Fatigue.Current < action.StaminaCost)
            {
                events.Append(new WorldEvent(
                    now,
                    WorldEventKind.CombatResolved,
                    attacker.Id,
                    siteId,
                    $"combat_resolved action:{action.Id} attacker:{attacker.Id} defender:{defender.Id} rejected:insufficient_stamina"));
                return new CombatActionOutcome(false, 0);
            }

            if (action.StaminaCost > 0)
                attacker.ApplyVitals(attacker.Vitals.WithFatigue(attacker.Vitals.Fatigue.Damage(action.StaminaCost)));

            var hit = _hit.Roll(attacker.Accuracy + attackerAccuracyBonus, defender.Dodge, defenderGuard, rng, out var blocked);
            var damage = hit
                ? _damage.Roll(attacker.BaseDamage + attackerDamageBonus, damageBandWidth, defender.Armor, rng)
                : 0;
            BodyPart? part = null;
            if (hit && bodyParts != null)
            {
                part = bodyParts.Select(rng);
                damage = (damage * bodyParts.GetNode(part.Value).DamageMultiplierPercent + 50) / 100;
            }
            // Mitigation runs AFTER the dice and BEFORE health: the event and the outcome both
            // report the damage that actually landed, so logs and HUD stay truthful.
            if (damage > 0 && defenderMitigation != null)
                damage = Math.Max(0, defenderMitigation(damage));
            if (damage > 0)
                defender.ApplyVitals(defender.Vitals.WithHealth(defender.Vitals.Health.Damage(damage)));

            events.Append(new WorldEvent(
                now,
                WorldEventKind.CombatResolved,
                attacker.Id,
                siteId,
                $"combat_resolved action:{action.Id} attacker:{attacker.Id} defender:{defender.Id} hit:{hit} damage:{damage}" + (part == null ? "" : $" part:{part}")));

            return new CombatActionOutcome(hit, damage, blocked, part);
        }
    }

    public readonly struct CombatActionOutcome
    {
        public CombatActionOutcome(bool hit, int damage, bool blocked = false, BodyPart? part = null)
        {
            Hit = hit;
            Damage = damage;
            Blocked = blocked;
            Part = part;
        }

        public bool Hit { get; }
        public int Damage { get; }
        /// <summary>It would have landed without the raised guard.</summary>
        public bool Blocked { get; }
        public BodyPart? Part { get; }
    }
}
