using System.Collections.Generic;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;

namespace EmberCrpg.Domain.World
{
    /// <summary>What a counter usually holds of one kind. A delivery fills up toward it.</summary>
    public readonly struct ShopOrder
    {
        public ShopOrder(string templateId, string name, int quantity)
        {
            TemplateId = templateId ?? string.Empty;
            Name = name ?? string.Empty;
            Quantity = quantity;
        }

        public string TemplateId { get; }
        public string Name { get; }
        public int Quantity { get; }
    }

    /// <summary>The counter of one trader in one town: their own wares and their own till. Two traders of one town have
    /// two of them, and so has one trader with a counter in two towns.</summary>
    public sealed class Shop
    {
        public const int Shelves = 32;

        public Shop(ulong town, ActorId keeper, InventoryState stock, int gold)
        {
            Town = town;
            Keeper = keeper;
            Stock = stock ?? new InventoryState(Shelves);
            Gold = gold;
        }

        /// <summary>The settlement it stands in.</summary>
        public ulong Town { get; }
        /// <summary>Whoever stands behind it. A counter whose keeper died goes to the next one.</summary>
        public ActorId Keeper { get; set; }
        public InventoryState Stock { get; }
        public int Gold { get; set; }
        /// <summary>What it was opened with, and what it orders again. Empty until it has had its first supply.</summary>
        public List<ShopOrder> Usual { get; } = new List<ShopOrder>();
        public int UsualGold { get; set; }
        /// <summary>The minute of the last delivery.</summary>
        public long SuppliedAt { get; set; }
    }
}
