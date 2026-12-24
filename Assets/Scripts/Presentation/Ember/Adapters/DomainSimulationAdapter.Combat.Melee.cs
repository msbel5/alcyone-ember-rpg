using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.AiDm;
using EmberCrpg.Domain.CharacterCreation;
using EmberCrpg.Domain.Combat;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Narrative;
using EmberCrpg.Domain.Process;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Forge;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Presentation.Ember.Views;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    public sealed partial class DomainSimulationAdapter
    {
        /// <summary>F16: the player's equipped main-hand weapon, or null for bare hands. Reads the
        /// persisted PlayerEquipment slot and resolves the item instance from the backpack.</summary>
        private EmberCrpg.Domain.Inventory.InventoryItem EquippedWeapon()
        {
            var equipment = _world?.PlayerEquipment;
            var inventory = _world?.PlayerInventory;
            if (equipment == null || inventory == null) return null;
            var itemId = equipment.GetEquippedItemId(EmberCrpg.Domain.Inventory.EquipmentSlot.Weapon);
            return itemId.IsEmpty ? null : inventory.FindById(itemId);
        }

        // "Attack nearest" resolver: closest non-player actor to the player within maxRange tiles (Chebyshev
        // distance), deterministic tie-break by ascending actor id so the choice is reproducible. Null if none.
        private ActorRecord NearestStrikeTarget(int maxRange)
        {
            var player = _world.Actors?.FirstByRole(ActorRole.Player);
            if (player == null) return null;
            // F14: range from the LIVE body (tracker-fed) — in a delve the parked actor sits at the
            // plaza while the rig fights in the chamber; "attack nearest" must measure from the rig.
            var from = PlayerCombatPosition(player);
            ActorRecord best = null;
            int bestDist = int.MaxValue;
            ulong bestId = ulong.MaxValue;
            foreach (var a in _world.Actors.Records)
            {
                if (a == null || a.Role == ActorRole.Player) continue;
                // F23: auto-target only ever picks ENEMIES — a mashed attack key must never commit
                // an accidental crime. Assault stays possible, but only by an AIMED (named) swing.
                if (a.Role != ActorRole.Enemy || !a.IsAlive) continue;
                int d = a.Position.ChebyshevDistanceTo(from);
                if (d > maxRange || !Sight.Clear(_world.NavView, from, a.Position)) continue;
                if (d < bestDist || (d == bestDist && a.Id.Value < bestId)) { best = a; bestDist = d; bestId = a.Id.Value; }
            }
            return best;
        }

        /// <summary>A blow by name, for the proofs and the old action bar. The sword in the player's hand goes
        /// through <see cref="StrikeAimed"/>. An empty name takes the nearest enemy in reach, never anyone else.</summary>
        public bool TryMeleeStrike(string targetActorName, int rawDamage)
        {
            if (rawDamage <= 0) { LogCombat("Strike whiffs."); return false; }
            var target = string.IsNullOrEmpty(targetActorName)
                ? NearestStrikeTarget(SwordReachCells)
                : _world.Actors.Records.FirstOrDefault(a => string.Equals(a.Name, targetActorName, System.StringComparison.Ordinal));
            if (target == null)
            {
                LogCombat(string.IsNullOrEmpty(targetActorName) ? "No enemy within reach." : $"No target: {targetActorName}");
                return false;
            }
            return Strike(_world.Actors.FirstByRole(ActorRole.Player) ?? target, target, rawDamage);
        }
    }
}
