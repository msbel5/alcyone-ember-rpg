using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.Memory;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Living;

namespace EmberCrpg.Simulation.Inventory
{
    /// <summary>
    /// Whose wares and whose coin a trade is about. Every trader has a counter of their own from the first time somebody
    /// trades with them. After that only trades, thefts and deliveries change it, never a scene that is built anew.
    /// </summary>
    public static class ShopRules
    {
        /// <summary>The counter of this person, wherever it stands, or null.</summary>
        public static Shop OfKeeper(WorldState world, ActorId keeper) => world.Shops.Find(shop => shop.Keeper.Equals(keeper));

        public static Shop Find(WorldState world, ulong town, ActorId keeper) => world.Shops.Find(shop => shop.Town == town && shop.Keeper.Equals(keeper));

        /// <summary>The counter of this trader. The first time it is opened with what somebody of that trade carries.</summary>
        public static Shop Of(WorldState world, ulong town, ActorRecord keeper, IReadOnlyList<TradeSeedItem> goods)
        {
            MoveTheOldTill(world);
            var shop = Find(world, town, keeper.Id);
            if (shop == null)
            {
                shop = town == World.WagonDrivers.Road ? null : world.Shops.Find(left => left.Town == town && !(world.Actors.TryGet(left.Keeper, out var last) && last.IsAlive));
                if (shop != null) shop.Keeper = keeper.Id;
                else world.Shops.Add(shop = new Shop(town, keeper.Id, null, 0));
            }
            if (goods != null && (shop.Usual.Count == 0 || Lacks(shop, goods))) Open(world, shop, Residents.SeedOf(world, keeper.Id)?.Role ?? NpcRole.Merchant, goods);
            return shop;
        }

        /// <summary>Older games had one shelf and one purse for the whole world. They go to one trader once: the last one the
        /// player traded with, else the first merchant there is. Without either they stay where they are.</summary>
        public static void MoveTheOldTill(WorldState world)
        {
            if (world.MerchantInventory == null || world.MerchantInventory.Items.Count == 0 && world.MerchantGold == 0) return;
            var heir = Heir(world);
            if (heir == null) return;
            ulong town = heir.Home.Value;
            var keeper = Residents.BodyOf(heir.Id);
            var shop = Find(world, town, keeper);
            if (shop == null) world.Shops.Add(shop = new Shop(town, keeper, null, 0));
            foreach (var item in world.MerchantInventory.Items) shop.Stock.TryAdd(item);
            shop.Gold += world.MerchantGold;
            shop.UsualGold = Math.Max(shop.UsualGold, shop.Gold);
            // A shelf that was filled before has had its first supply, and orders again what is on it.
            if (world.MerchantStoreSeeded) shop.Usual.AddRange(shop.Stock.Items.Where(item => !item.IsEquipment).Select(item => new ShopOrder(item.TemplateId, item.DisplayName, item.Quantity)));
            world.MerchantInventory = new InventoryState(Shop.Shelves);
            world.MerchantGold = 0;
        }

        private static NpcSeedRecord Heir(WorldState world)
        {
            NpcSeedRecord last = null, first = null;
            long when = long.MinValue;
            foreach (var seed in world.NpcSeeds)
            {
                if (seed == null || !world.Actors.TryGet(Residents.BodyOf(seed.Id), out var body) || !body.IsAlive) continue;
                if (seed.Role == NpcRole.Merchant && (first == null || seed.Id.Value < first.Id.Value)) first = seed;
                if (world.NpcMemory == null || !world.NpcMemory.TryGet(body.Id, out var memory) || !memory.Remembers(ActorMemoryEventTypes.TradedWith)) continue;
                long traded = memory.Events.Last(e => e.EventType == ActorMemoryEventTypes.TradedWith).Timestamp.TotalMinutes;
                if (traded > when) (last, when) = (seed, traded);
            }
            return last ?? first;
        }

        // A counter of an older game has never had a lantern. The merchant gets one like everybody who opens now.
        private static bool Lacks(Shop shop, IReadOnlyList<TradeSeedItem> goods)
            => shop.Usual.Exists(row => row.TemplateId == "lantern_oil") && !shop.Usual.Exists(row => row.TemplateId == WorldItemCatalog.LanternTemplateId)
                && goods.Any(row => row.TemplateId == WorldItemCatalog.LanternTemplateId);

        private static void Open(WorldState world, Shop shop, NpcRole trade, IReadOnlyList<TradeSeedItem> goods)
        {
            bool first = shop.Usual.Count == 0;
            uint dice = unchecked((uint)(shop.Keeper.Value * 2654435761UL >> 7));
            foreach (var row in goods)
            {
                if (row.Quantity <= 0 || !Carries(trade, row)) continue;
                dice = unchecked(dice * 1664525u + 1013904223u);
                if (!first && row.TemplateId != WorldItemCatalog.LanternTemplateId) continue;
                int most = trade == NpcRole.Merchant ? row.Quantity : (row.Quantity + 1) / 2;
                int quantity = Math.Max(1, most * (60 + (int)(dice >> 16) % 41) / 100);
                shop.Usual.Add(new ShopOrder(row.TemplateId, row.DisplayName, quantity));
                if (!shop.Stock.Contains(row.TemplateId)) shop.Stock.TryAdd(WorldItemCatalog.Goods(world.MintItem(), row.TemplateId, row.DisplayName, quantity));
            }
            if (!first) return;
            int purse = trade == NpcRole.Merchant ? 400 : trade == NpcRole.Blacksmith ? 250 : trade == NpcRole.Innkeeper ? 200 : 60;
            shop.UsualGold = Math.Max(shop.UsualGold, purse + (int)(dice >> 8) % (purse / 4));
            if (shop.Gold == 0) shop.Gold = shop.UsualGold;
            shop.SuppliedAt = world.Time.TotalMinutes;
            Tell(world, world.Time, shop, "first_supply", shop.Stock.Items.Sum(item => item.Quantity));
        }

        // A merchant brings in everything. The others sell what their own work is about.
        private static bool Carries(NpcRole trade, TradeSeedItem row)
        {
            bool Is(params string[] kinds) => Array.IndexOf(kinds, row.Category) >= 0;
            switch (trade)
            {
                case NpcRole.Merchant: return true;
                case NpcRole.Blacksmith: return Is("weapon_component", "armor_component", "ore") || row.TemplateId == "whetstone" || row.TemplateId == "lantern_oil" || row.TemplateId == WorldItemCatalog.LanternTemplateId;
                case NpcRole.Innkeeper: return Is("food", "drink") || row.TemplateId == "candle";
                case NpcRole.Priest:
                case NpcRole.Healer: return Is("herb") || row.TemplateId == "candle" || row.TemplateId == "linen";
                case NpcRole.Sage:
                case NpcRole.Scholar: return row.TemplateId == "parchment" || row.TemplateId == "candle" || row.TemplateId == "glass_vial";
                default: return row.TemplateId == "rye_bread" || row.TemplateId == "aged_cheese" || row.TemplateId == "wheat_flour";
            }
        }

        /// <summary>A caravan has come: every counter of that town gets half of what it lacks, and half of the coin.</summary>
        public static void Deliver(WorldState world, SiteId site, GameTime now)
        {
            if (!Residents.TryTownOf(site, out var town)) return;
            foreach (var shop in world.Shops)
            {
                if (shop.Town == town.Value) Refill(world, shop, now);
            }
        }

        /// <summary>Half of what is missing on this counter, and half of the coin.</summary>
        public static void Refill(WorldState world, Shop shop, GameTime now)
        {
            if (shop.Gold < shop.UsualGold) shop.Gold += (shop.UsualGold - shop.Gold + 1) / 2;
            if (shop.Usual.Count == 0) return; // savings, and no counter
            int brought = 0;
            foreach (var row in shop.Usual)
            {
                int lacks = row.Quantity - shop.Stock.Items.Where(item => item.TemplateId == row.TemplateId && item.Owner.IsEmpty).Sum(item => item.Quantity);
                int part = (lacks + 1) / 2;
                if (part > 0 && shop.Stock.TryAdd(WorldItemCatalog.Goods(world.MintItem(), row.TemplateId, row.Name, part))) brought += part;
            }
            shop.SuppliedAt = now.TotalMinutes;
            if (brought > 0) Tell(world, now, shop, "caravan", brought);
        }

        private static void Tell(WorldState world, GameTime now, Shop shop, string source, int units)
            => world.Events?.Append(new WorldEvent(now, WorldEventKind.ShopSupplied, shop.Keeper, Residents.SiteOf(new SettlementId(shop.Town)), $"shop_supplied source:{source} units:{units} gold:{shop.Gold}"));
    }
}
