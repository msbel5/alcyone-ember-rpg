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

        /// <summary>A part of this heap as it comes into other hands: all of it keeps its number, a part gets one of its own.
        /// Only for a move that is certain, for a number is spent.</summary>
        public static InventoryItem Piece(WorldState world, InventoryItem heap, int quantity, ActorId owner)
            => heap.Part(quantity == heap.Quantity ? heap.Id : world.MintItem(), quantity, owner);

        public static string Amount(InventoryItem item, int quantity)
            => quantity == 1 ? "the " + item.DisplayName.ToLowerInvariant() : quantity + " " + item.DisplayName.ToLowerInvariant();
    }
}
