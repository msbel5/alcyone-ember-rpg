using System;
using System.Collections.Generic;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;

namespace EmberCrpg.Domain.World
{
    /// <summary>
    /// The numbers of all things in a world. Two things never share one, wherever they lie: a hand that reaches for the second
    /// candle must not find the first. Games from before counted by pack and counter only, so in one of them two heaps can
    /// have the same number. The first keeps it, in the order below, and every other gets a new one, once.
    /// </summary>
    public static class ItemNumbers
    {
        // What is worn and wielded is known by its number, so the pack comes first.
        private static IEnumerable<InventoryState> Bags(WorldState world)
        {
            yield return world.PlayerInventory;
            yield return world.MerchantInventory;
            foreach (var shop in world.Shops) yield return shop.Stock;
            foreach (var thing in world.Fixtures.Rows) yield return thing.Contents;
        }

        public static ulong Highest(WorldState world)
        {
            ulong top = 0UL;
            foreach (var bag in Bags(world))
                if (bag != null) foreach (var item in bag.Items) top = Math.Max(top, item.Id.Value);
            foreach (var loose in world.LooseItems) top = Math.Max(top, loose.Item.Id.Value);
            foreach (var pickup in world.Pickups) top = Math.Max(top, pickup.Item.Id.Value);
            foreach (var record in world.Items.Records) top = Math.Max(top, record.Id.Value);
            return top;
        }

        /// <summary>Gives every thing a number of its own. Nothing is moved, joined or lost. Returns how many got a new one.</summary>
        public static int Settle(WorldState world)
        {
            if (world.LastItemId != 0UL) world.LastItemId = Math.Max(world.LastItemId, Highest(world));
            var taken = new HashSet<ulong> { 0UL };
            int changed = 0;
            ItemId Own(InventoryItem item)
            {
                if (taken.Add(item.Id.Value)) return item.Id;
                changed++;
                return world.MintItem();
            }
            foreach (var bag in Bags(world)) bag?.Renumber(Own);
            foreach (var loose in world.LooseItems)
                if (Own(loose.Item) is var number && !number.Equals(loose.Item.Id)) loose.Item = loose.Item.Part(number, loose.Item.Quantity, loose.Item.Owner);
            return changed;
        }
    }
}
