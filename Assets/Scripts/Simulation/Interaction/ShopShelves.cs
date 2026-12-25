using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.WorldDirector;

namespace EmberCrpg.Simulation.Interaction
{
    /// <summary>Shelves on one wall, in metres from the middle of the house. Boards run across the depth of the house.</summary>
    public readonly struct ShopShelf
    {
        public ShopShelf(int number, float depth, float side, float width, float lowest, int boards, int inward)
        {
            Number = number;
            Depth = depth;
            Side = side;
            Width = width;
            Lowest = lowest;
            Boards = boards;
            Inward = inward;
        }

        /// <summary>Even numbers belong to the first trader of the house, odd ones to the second.</summary>
        public int Number { get; }
        public float Depth { get; }
        public float Side { get; }
        public float Width { get; }
        public float Lowest { get; }
        public int Boards { get; }
        /// <summary>Along the depth, away from the wall it hangs on: 1 or -1.</summary>
        public int Inward { get; }
        public int PerBoard => Math.Max(1, (int)(Width / ShopShelves.Step));
        public int Slots => PerBoard * Boards;
    }

    /// <summary>
    /// Where the wares of a trader stand to be seen. The shelves show the real stock: one piece for each kind, and none for
    /// a kind that is sold out. They hang on the walls, over the heads of the furniture, so nobody has to walk round them.
    /// </summary>
    public static class ShopShelves
    {
        public const float Step = 0.24f, BoardStep = 0.38f, Deep = 0.26f;
        private const float Off = TownPlan.WallThickness / 2f + Deep / 2f;

        public static List<ShopShelf> Of(BuildingPlacement house)
        {
            HouseShape.Measure(house, 0f, 0f, out _, out _, out float halfDepth, out float halfSide);
            var shelves = new List<ShopShelf>();
            float corner = halfSide - TownPlan.WallThickness / 2f - 0.05f;
            void Hang(int number, float depth, float from, float lowest, int boards, int inward)
            {
                if (corner - from < Step) return;
                shelves.Add(new ShopShelf(number, depth, (from + corner) / 2f * (number % 2 == 0 ? -1 : 1), corner - from, lowest, boards, inward));
            }
            for (int hand = 0; hand < 2; hand++)
            {
                Hang(hand, halfDepth - Off, TownPlan.DoorWidth / 2f + 0.12f, 0.6f, 4, -1);
                // The back wall has a window in its middle, and what stands there is lower than a table. With a back room it is out of sight.
                if (!house.HasBackRoom) Hang(hand + 2, -halfDepth + Off, HouseShape.WindowWidth / 2f + 0.1f, 1.05f, 3, 1);
            }
            return shelves;
        }

        /// <summary>Those who sell in this house, the one with the most to sell first.</summary>
        public static List<ActorRecord> TradersOf(WorldState world, TownScene town, int house) => Household.Of(world, town, house)
            .Select(person => (person, Rank: HouseServices.RankOf(town.Plan.UseOf(house), Residents.SeedOf(world, person.Id).Role))).Where(row => row.Rank != int.MaxValue)
            .OrderBy(row => row.Rank).ThenBy(row => row.person.Id.Value).Select(row => row.person).Take(2).ToList();

        /// <summary>The counter whose wares lie on this shelf, or null while its trader has not opened one.</summary>
        public static Shop CounterOf(WorldState world, TownScene town, TownThing shelf)
        {
            var traders = TradersOf(world, town, shelf.House);
            int which = shelf.Id.Number % 2;
            return which < traders.Count ? ShopRules.Find(world, town.Town.Value, traders[which].Id) : null;
        }

        /// <summary>What stands where: the kinds of the stock in a fixed order over all shelves of that trader. A kind without a
        /// slot is still in the book, only not in sight.</summary>
        public static IEnumerable<(ShopShelf Shelf, int Slot, InventoryItem Item)> Laid(Shop shop, IReadOnlyList<ShopShelf> shelves, int which)
        {
            var own = shelves.Where(shelf => shelf.Number % 2 == which).ToList();
            int next = 0, on = 0;
            foreach (var item in shop.Stock.Items.OrderBy(item => item.TemplateId, StringComparer.Ordinal).ThenBy(item => item.Id.Value))
            {
                while (on < own.Count && next >= own[on].Slots) (on, next) = (on + 1, 0);
                if (on == own.Count) yield break;
                yield return (own[on], next++, item);
            }
        }
    }

    /// <summary>Taking something from a shelf. Buying it is a matter of the counter.</summary>
    internal static class ShelfRules
    {
        public static DeedVerdict Judge(DeedScene at, TownThing shelf, DeedCommand wish)
        {
            var shop = ShopShelves.CounterOf(at.World, at.Town, shelf);
            if (wish.Verb == Deed.Look) return DeedVerdict.Fine;
            if (wish.Verb != Deed.Take) return DeedVerdict.Refuse("unknown", "A shelf is not for that.");
            var heap = shop?.Stock.FindById(wish.Item);
            if (heap == null) return DeedVerdict.Refuse("gone", "That is not there any more.");
            if (wish.Quantity < 1 || wish.Quantity > heap.Quantity) return DeedVerdict.Refuse("quantity", $"There are {heap.Quantity} of them.");
            if (at.World.PlayerInventory?.HasRoomFor(heap.Part(heap.Id, wish.Quantity, shop.Keeper)) != true) return DeedVerdict.Refuse("full", "Your pack has no room for that.");
            return DeedVerdict.Warn("It is for sale. Taking it without paying is theft.");
        }

        public static DeedResult Do(DeedScene at, TownThing shelf, DeedCommand wish)
        {
            var shop = ShopShelves.CounterOf(at.World, at.Town, shelf);
            if (wish.Verb == Deed.Look) return new DeedResult(true, "ok", shop == null || shop.Stock.Items.Count == 0 ? "The shelves are empty." : "The wares of the house.");
            var heap = shop.Stock.FindById(wish.Item);
            var piece = Goods.Piece(at.World, heap, wish.Quantity, shop.Keeper, at.World.PlayerInventory);
            shop.Stock.TryRemove(wish.Item, wish.Quantity);
            at.World.PlayerInventory.TryAdd(piece);
            var state = DeedRules.Change(at, shelf);
            state.Keeper = shop.Keeper; // the one it belonged to finds out
            state.Missing = piece.DisplayName;
            var owner = at.World.Actors.TryGet(shop.Keeper, out var keeper) ? keeper : null;
            return new DeedResult(true, "ok", $"You take {Goods.Amount(piece, wish.Quantity)}.", LooseItemRules.Steal(at, at.Town.KeyOf(shelf.House), owner, piece, wish.Quantity));
        }
    }
}
