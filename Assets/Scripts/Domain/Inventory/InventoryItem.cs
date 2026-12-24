using System;
using EmberCrpg.Domain.Core;

// Design note:
// InventoryItem is the smallest serializable item instance needed by inventory, pickups, and gear.
// Inputs: stable item id, template id, display name, quantity, optional equipment slot, and bonuses.
// Outputs: immutable pure-Domain item records with item identity clear enough for equipment references.
// Bible reference: ARCHITECTURE.md Part 2, PRD FR-05, Sprint 4 Phase 4 equipment roadmap.
namespace EmberCrpg.Domain.Inventory
{
    /// <summary>Minimal item instance used by the slice inventory kernel.</summary>
    public sealed class InventoryItem
    {
        public InventoryItem(ItemId id, string templateId, string displayName, int quantity)
            : this(id, templateId, displayName, quantity, EquipmentSlot.None, 0, 0)
        {
        }

        public InventoryItem(
            ItemId id,
            string templateId,
            string displayName,
            int quantity,
            EquipmentSlot equipmentSlot,
            int accuracyBonus,
            int damageBonus,
            ActorId owner = default)
        {
            if (string.IsNullOrWhiteSpace(templateId))
                throw new ArgumentException("Template id is required.", nameof(templateId));
            if (string.IsNullOrWhiteSpace(displayName))
                throw new ArgumentException("Display name is required.", nameof(displayName));
            if (quantity <= 0)
                throw new ArgumentOutOfRangeException(nameof(quantity), quantity, "Inventory quantities must stay positive.");
            if (equipmentSlot != EquipmentSlot.None && quantity != 1)
                throw new ArgumentOutOfRangeException(nameof(quantity), quantity, "Equipment items must be single item instances.");
            if (equipmentSlot == EquipmentSlot.None && (accuracyBonus != 0 || damageBonus != 0))
                throw new ArgumentException("Only equipment items can carry combat bonuses.", nameof(equipmentSlot));

            Id = id;
            TemplateId = templateId;
            DisplayName = displayName;
            Quantity = quantity;
            EquipmentSlot = equipmentSlot;
            AccuracyBonus = accuracyBonus;
            DamageBonus = damageBonus;
            Owner = owner;
        }

        public ItemId Id { get; }
        public string TemplateId { get; }
        public string DisplayName { get; }
        public int Quantity { get; private set; }
        public EquipmentSlot EquipmentSlot { get; }
        public int AccuracyBonus { get; }
        public int DamageBonus { get; }
        /// <summary>Whose it is by right, when that is not whoever carries it: it was taken without leave. Empty for all else.</summary>
        public ActorId Owner { get; }
        public bool IsEquipment => EquipmentSlot != EquipmentSlot.None;

        public void AddQuantity(int amount)
        {
            // Codex audit (second pass A-P2): unchecked int addition could wrap
            // negative when (Quantity + amount) crossed Int32.MaxValue. Promote
            // to long, clamp to Int32.MaxValue. Negative/zero amounts are no-ops
            // (matches prior Math.Max(0, amount) behavior).
            if (amount <= 0) return;
            var next = (long)Quantity + amount;
            Quantity = next > int.MaxValue ? int.MaxValue : (int)next;
        }

        public void RemoveQuantity(int amount)
        {
            Quantity = Math.Max(0, Quantity - Math.Max(0, amount));
        }

        public InventoryItem Clone()
        {
            return new InventoryItem(Id, TemplateId, DisplayName, Quantity, EquipmentSlot, AccuracyBonus, DamageBonus, Owner);
        }

        /// <summary>So many of these under another number or in other hands. The rest is the business of the caller.</summary>
        public InventoryItem Part(ItemId id, int quantity, ActorId owner)
            => new InventoryItem(id, TemplateId, DisplayName, quantity, EquipmentSlot, AccuracyBonus, DamageBonus, owner);

        /// <summary>One heap: the same thing, and the same person's.</summary>
        public bool StacksWith(InventoryItem other)
            => !IsEquipment && !other.IsEquipment && TemplateId == other.TemplateId && Owner.Equals(other.Owner);
    }
}
