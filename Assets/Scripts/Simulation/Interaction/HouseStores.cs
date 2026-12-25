using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.Rng;
using EmberCrpg.Simulation.WorldDirector;

namespace EmberCrpg.Simulation.Interaction
{
    /// <summary>What a chest holds when somebody looks into it for the first time. The same chest of the same town always
    /// holds the same, and it is filled only that once: afterwards its record says what is left.</summary>
    internal static class HouseStores
    {
        private static readonly (string Id, string Name, int Most)[] Home =
        {
            ("rye_bread", "Rye Bread", 3), ("aged_cheese", "Aged Cheese", 1), ("dried_meat", "Dried Meat", 2), ("candle", "Candle", 3), ("salt", "Salt", 1),
            ("linen", "Linen", 2), ("sewing_kit", "Sewing Kit", 1), ("rope", "Rope", 1), ("whetstone", "Whetstone", 1), ("torch", "Torch", 2),
        };
        private static readonly (string Id, string Name, int Most)[] Tavern = { ("rye_bread", "Rye Bread", 4), ("aged_cheese", "Aged Cheese", 2), ("ale", "Ale", 4), ("salt", "Salt", 2), ("candle", "Candle", 4) };
        private static readonly (string Id, string Name, int Most)[] Temple = { ("candle", "Candle", 6), ("linen", "Linen", 3), ("healing_herb", "Healing Herb", 2), ("honey", "Honey", 1) };
        private static readonly (string Id, string Name, int Most)[] Shop = { ("rope", "Rope", 2), ("lantern_oil", "Lantern Oil", 2), ("whetstone", "Whetstone", 2), ("torch", "Torch", 4), ("leather_strips", "Leather Strips", 3), ("lockpick_set", "Lockpick Set", 1) };

        private static readonly (string Id, string Name, int Most)[] Granary = { ("wheat", "Wheat", 8), ("wheat_flour", "Wheat Flour", 6), ("salt", "Salt", 2), ("rope", "Rope", 1) };
        private static readonly (string Id, string Name, int Most)[] Watch = { ("torch", "Torch", 6), ("rope", "Rope", 2), ("whetstone", "Whetstone", 2), ("dried_meat", "Dried Meat", 3), ("lantern_oil", "Lantern Oil", 2) };
        private static readonly (string Id, string Name, int Most)[] Study = { ("parchment", "Parchment", 5), ("candle", "Candle", 4), ("glass_vial", "Glass Vial", 2), ("healing_herb", "Healing Herb", 1) };
        private static readonly (string Id, string Name, int Most)[] Harbour = { ("rope", "Rope", 4), ("salt", "Salt", 5), ("linen", "Linen", 4), ("lantern_oil", "Lantern Oil", 3), ("ale", "Ale", 6) };

        private static (string Id, string Name, int Most)[] GoodsOf(HouseUse use)
        {
            switch (use)
            {
                case HouseUse.Inn: return Tavern;
                case HouseUse.Temple: return Temple;
                case HouseUse.Shop:
                case HouseUse.Market: return Shop;
                case HouseUse.Granary:
                case HouseUse.Farm: return Granary;
                case HouseUse.Watch: return Watch;
                case HouseUse.Study: return Study;
                case HouseUse.Harbour: return Harbour;
                default: return Home;
            }
        }

        /// <summary>Whether a sentence speaks of any goods a town has at all.</summary>
        public static bool KnowsOf(string said)
        {
            foreach (var goods in new[] { Home, Tavern, Temple, Shop, Granary, Watch, Study, Harbour })
                foreach (var row in goods) if (DeedWords.Mentions(said, row.Name)) return true;
            return false;
        }

        public static InventoryState Fill(DeedScene at, TownThing chest, ActorRecord keeper)
        {
            var store = new InventoryState(FixtureState.Room);
            var dice = new XorShiftRng(Fnv1a.Fold32(at.Town.Plan.Seed, chest.Id.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            var goods = GoodsOf(at.Town.Plan.UseOf(chest.House));
            ulong next = Goods.FreshId(at.World).Value;
            var owner = keeper?.Id ?? default;
            int kinds = keeper == null ? dice.NextInt(2) : 2 + dice.NextInt(3); // not much is left where nobody lives
            for (int i = 0; i < kinds; i++)
            {
                var (id, name, most) = goods[dice.NextInt(goods.Length)];
                if (!store.Contains(id)) store.TryAdd(new InventoryItem(new ItemId(next++), id, name, 1 + dice.NextInt(most), EquipmentSlot.None, 0, 0, owner));
            }
            if (keeper != null && !at.Town.Plan.IsPublic(chest.House) && dice.NextInt(3) == 0)
                store.TryAdd(new InventoryItem(new ItemId(next), DoorRules.KeyTo(at.Town.KeyOf(chest.House)), "House Key", 1, EquipmentSlot.None, 0, 0, owner));
            return store;
        }
    }
}
