using System.Linq;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.World;

namespace EmberCrpg.Simulation.Inventory
{
    /// <summary>
    /// The lantern somebody carries. It burns in the hand, or where it was set down burning, and nowhere else. One number says
    /// which one burns, so the pack, the hand, the light and whoever looks at the player cannot disagree.
    /// </summary>
    public static class LanternRules // shortcut: one lantern burns at a time, put the flame on the item when a second one has to
    {
        public static bool IsLantern(InventoryItem item) => item != null && item.TemplateId == WorldItemCatalog.LanternTemplateId;

        public static InventoryItem InHand(WorldState world)
            => world?.PlayerInventory?.FindById(world.PlayerEquipment?.GetEquippedItemId(EquipmentSlot.OffHand) ?? default);

        /// <summary>The one in the hand, else one in the pack, else null.</summary>
        public static InventoryItem Carried(WorldState world) => InHand(world) ?? world?.PlayerInventory?.Items.FirstOrDefault(IsLantern);

        /// <summary>Whether the player walks with a light.</summary>
        public static bool Burns(WorldState world) => InHand(world) is { } held && held.Id.Value == world.LitItemId;

        public static bool Burns(WorldState world, LooseItem loose) => loose.Item.Id.Value == world.LitItemId;

        /// <summary>Into the left hand as it comes out of the pack: not burning.</summary>
        public static string Hold(WorldState world, ItemId id)
        {
            if (world.LitItemId == id.Value) world.LitItemId = 0UL;
            world.PlayerEquipment.Equip(EquipmentSlot.OffHand, id);
            return "You take the lantern in your left hand. It is not lit.";
        }

        public static string Light(WorldState world)
        {
            var lantern = Carried(world);
            if (lantern == null) return "You have no lantern.";
            if (Burns(world)) return "Your lantern burns already.";
            world.PlayerEquipment.Equip(EquipmentSlot.OffHand, lantern.Id);
            world.LitItemId = lantern.Id.Value;
            return "You hold the lantern in your left hand and light it.";
        }

        public static string PutOut(WorldState world)
        {
            if (!Burns(world)) return Carried(world) == null ? "You have no lantern." : "Your lantern is not burning.";
            world.LitItemId = 0UL;
            return "You put the lantern out.";
        }

        public static string PutAway(WorldState world)
        {
            if (InHand(world) == null) return "You hold no lantern.";
            bool burned = Burns(world);
            if (burned) world.LitItemId = 0UL;
            world.PlayerEquipment.Unequip(EquipmentSlot.OffHand);
            return burned ? "You put the lantern out and into your pack." : "You put the lantern into your pack.";
        }
    }
}
