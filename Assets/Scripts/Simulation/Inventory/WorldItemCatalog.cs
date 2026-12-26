using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;

// Design note:
// WorldItemCatalog centralizes the tiny deterministic item set used by the vertical slice.
// Inputs: none beyond fixed ids/templates chosen for Sprint 1 and Sprint 2 interactions.
// Outputs: reusable item factories for pickups, merchant stock, and trade costs.
// Bible reference: ARCHITECTURE.md inventory kernel, PRD Sprint 1 FR-05, Sprint 2 FR-03.
namespace EmberCrpg.Simulation.Inventory
{
    /// <summary>Static item factories for the slice inventory and merchant loop.</summary>
    public static class WorldItemCatalog
    {
        public const string EmberShardTemplateId = "ember_shard";
        public const string GateWritTemplateId = "gate_writ";
        public const string AshTrainingBladeTemplateId = "ash_training_blade";

        // A world is made with one of each under these numbers. Whatever comes later takes one from WorldState.MintItem.
        public static InventoryItem CreateEmberShard(ItemId id = default)
        {
            return new InventoryItem(id.IsEmpty ? new ItemId(1001) : id, EmberShardTemplateId, "Ember Shard", 1);
        }

        public static InventoryItem CreateGateWrit(ItemId id = default)
        {
            return new InventoryItem(id.IsEmpty ? new ItemId(2001) : id, GateWritTemplateId, "Gate Writ", 1);
        }

        public static InventoryItem CreateAshTrainingBlade()
        {
            return new InventoryItem(new ItemId(3001), AshTrainingBladeTemplateId, "Ash Training Blade", 1, EquipmentSlot.Weapon, 5, 2);
        }

        public const string WornIronSwordTemplateId = "worn_iron_sword";

        /// <summary>F16: the dungeon chest's tier-up reward — one tier above the starting blade.</summary>
        public static InventoryItem CreateWornIronSword(ItemId id)
        {
            return new InventoryItem(id, WornIronSwordTemplateId, "Worn Iron Sword", 1, EquipmentSlot.Weapon, 8, 5);
        }

        public const string ForgedIronSwordTemplateId = "forged_iron_sword";

        /// <summary>W31 smith commission: two ingots + coin become a blade one tier above the
        /// chest sword.</summary>
        public static InventoryItem CreateForgedIronSword(ItemId id)
        {
            return new InventoryItem(id, ForgedIronSwordTemplateId, "Forged Iron Sword", 1, EquipmentSlot.Weapon, 10, 7);
        }

        public const string LanternTemplateId = "lantern_hooded";

        public static InventoryItem CreateLantern(ItemId id) => new InventoryItem(id, LanternTemplateId, "Hooded Lantern", 1, EquipmentSlot.OffHand, 0, 0);

        /// <summary>Goods as they come onto a counter. A lantern is for the hand and never lies on a heap.</summary>
        public static InventoryItem Goods(ItemId id, string templateId, string name, int quantity)
            => templateId == LanternTemplateId ? CreateLantern(id) : new InventoryItem(id, templateId, name, quantity);

        public const string TarnishedKeyTemplateId = "tarnished_delve_key";

        /// <summary>F20: the delve key — found in a middle room, CONSUMED by the boss door's lock.
        /// One in the pack at a time.</summary>
        public static InventoryItem CreateTarnishedKey(ItemId id)
        {
            return new InventoryItem(id, TarnishedKeyTemplateId, "Tarnished Key", 1);
        }
    }
}
