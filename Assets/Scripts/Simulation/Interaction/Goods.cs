using System;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.World;

namespace EmberCrpg.Simulation.Interaction
{
    /// <summary>Things that change their place. A piece is always in exactly one, and keeps its number unless it joins a heap
    /// or is split off one.</summary>
    internal static class Goods
    {
        /// <summary>Whose a thing is once this person has it. One's own carries no mark in one's own pack.</summary>
        public static ActorId InHands(InventoryItem item, ActorId holder) => item.Owner.Equals(holder) ? default : item.Owner;

        /// <summary>Whose it is when this person puts it somewhere.</summary>
        public static ActorId Outside(InventoryItem item, ActorId holder) => item.Owner.IsEmpty ? holder : item.Owner;

        /// <summary>A part of this heap as it would come into other hands. Nothing has moved yet.</summary>
        public static InventoryItem Piece(WorldState world, InventoryItem heap, int quantity, ActorId owner, InventoryState into = null)
            => heap.Part(quantity == heap.Quantity && into?.FindById(heap.Id) == null ? heap.Id : FreshId(world), quantity, owner);

        /// <summary>A number nothing in the world has.</summary>
        public static ItemId FreshId(WorldState world)
        {
            ulong top = InventoryState.NextItemIdAcross(world.PlayerInventory, world.MerchantInventory).Value;
            foreach (var fixture in world.Fixtures.Rows)
                if (fixture.Contents != null) top = Math.Max(top, fixture.Contents.NextItemId().Value);
            foreach (var shop in world.Shops) top = Math.Max(top, shop.Stock.NextItemId().Value);
            foreach (var loose in world.LooseItems) top = Math.Max(top, loose.Item.Id.Value + 1UL);
            return new ItemId(top);
        }

        public static string Amount(InventoryItem item, int quantity)
            => quantity == 1 ? "the " + item.DisplayName.ToLowerInvariant() : quantity + " " + item.DisplayName.ToLowerInvariant();
    }
}
