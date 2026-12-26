using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Interaction;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Overland;
using EmberCrpg.Simulation.Rng;
using EmberCrpg.Simulation.Worldgen;
using EmberCrpg.Simulation.WorldDirector;

namespace EmberCrpg.Simulation.World
{
    /// <summary>
    /// Whoever drives a wagon. It is one person for as long as the wagon runs, of the town its line was opened from, and they
    /// step into the world when the party first meets them. From then on they are where their wagon is, with a counter of
    /// their own that no town supplies.
    /// </summary>
    public static class WagonDrivers
    {
        /// <summary>The key of a counter that stands in no town.</summary>
        public const ulong Road = 0UL;
        private const ulong Marker = 1UL << 45; // beyond the families of the towns
        /// <summary>Where the wagon stands on the square, and its driver beside it. Metres from the middle.</summary>
        public const float CartX = -4.2f, CartZ = 4.2f;

        private static readonly ConditionalWeakTable<OverlandMap, Dictionary<ulong, int[]>> Roads = new ConditionalWeakTable<OverlandMap, Dictionary<ulong, int[]>>();

        private const ulong Driver = 1_000_000UL; // each new driver of a line has a number so much higher

        /// <summary>The line a wagon was built for, whoever drives it.</summary>
        public static ulong LineOf(CaravanId wagon) => wagon.Value % Driver;
        public static CaravanId After(CaravanId lost) => new CaravanId(lost.Value + Driver);

        public static ActorId BodyOf(CaravanId wagon) => Residents.BodyOf(new NpcId(Marker | wagon.Value));
        public static bool IsDriver(NpcId id) => (id.Value & Marker) != 0UL;
        public static bool IsDriver(ActorId id) => Residents.IsGenerated(id) && IsDriver(Residents.PersonOf(id));
        public static CaravanInstance WagonOf(WorldState world, ActorId driver) => IsDriver(driver) ? world.Caravans.Find(wagon => wagon != null && BodyOf(wagon.Id).Equals(driver)) : null;

        /// <summary>A wagon that is on this tile of its road today or on the next one, or null.</summary>
        public static CaravanInstance Near(WorldState world, int x, int y)
            => world.Caravans.Where(wagon => wagon != null && wagon.State.Equals(CaravanState.EnRoute) && TileOf(world, wagon) is { } tile
                && Math.Abs(WorldSpot.Wrap(tile.X - x + 1, world.Overland.Width) - 1) <= 1 && Math.Abs(tile.Y - y) <= 1).OrderBy(wagon => wagon.Id.Value).FirstOrDefault();

        // Null for a line that crosses water: nobody on land meets that one.
        private static GridPosition? TileOf(WorldState world, CaravanInstance wagon)
        {
            if (world.Overland == null || world.FindTradeRoute(wagon.RouteId) is not { } line) return null;
            var tiles = RoadOf(world, line);
            if (tiles.Length == 0) return null;
            int at = tiles[Math.Min(tiles.Length - 1, wagon.StepsSinceDeparture * tiles.Length / Math.Max(1, line.CadenceDays))];
            return new GridPosition(at % world.Overland.Width, at / world.Overland.Width);
        }

        private static int[] RoadOf(WorldState world, TradeRouteDef line)
        {
            var known = Roads.GetOrCreateValue(world.Overland);
            lock (known)
            {
                if (known.TryGetValue(line.Id.Value, out var tiles)) return tiles;
                if (!Residents.TryTownOf(line.OriginSiteId, out var from) || !Residents.TryTownOf(line.DestinationSiteId, out var to) || !world.Overland.TryGetSettlement(from, out var start)) return Array.Empty<int>();
                var way = RoadNetwork.Of(world.Overland).Plan(new WorldSpot(start.TilePosition.X, start.TilePosition.Y), to, 0L, byLand: true);
                return known[line.Id.Value] = way.Found ? way.Legs.Select(leg => leg.Y * world.Overland.Width + leg.X).ToArray() : Array.Empty<int>();
            }
        }

        /// <summary>The driver of this wagon, in the flesh. The load is on the wagon from here on, taken out of the store of the
        /// town it left.</summary>
        public static ActorRecord Meet(WorldState world, CaravanInstance wagon)
        {
            var line = world.FindTradeRoute(wagon.RouteId);
            if (wagon.PayloadRemaining == 0) wagon.Load(TownTrade.TakeLoad(world, line));
            var id = BodyOf(wagon.Id);
            if (world.Actors.TryGet(id, out var known)) return known;
            var opened = world.FindTradeRoute(new TradeRouteId(LineOf(wagon.Id))) ?? line; // whichever way the wagon rolls now
            Residents.TryTownOf(opened.OriginSiteId, out var home);
            var facts = world.Overland.FactsOf(home);
            var dice = new XorShiftRng(unchecked((uint)wagon.Id.Value * 2654435761u ^ (world.WorldProfile?.Seed ?? 0u)) | 1u);
            var person = new NpcSeedRecord(new NpcId(Marker | wagon.Id.Value), home, new FactionId(facts?.Lord > 0UL ? facts.Lord : 1UL),
                SyllableNameForge.Forge(dice, 2) + " " + SyllableNameForge.Forge(dice, 2), (facts?.Now ?? 1000) - 24 - dice.NextInt(34), NpcRole.Merchant);
            var square = BesideTheCart(world, home);
            world.NpcSeeds.Add(person);
            var driver = ResidentBodies.Of(person, square, square, hands: false);
            world.Actors.Add(driver);
            return driver;
        }

        private static GridPosition BesideTheCart(WorldState world, SettlementId town)
        {
            if (!NeedConsumptionSystem.TryGetSiteCentre(world, Residents.SiteOf(town), out var centre)) return default;
            var plan = TownPlan.Of(world.Overland, town);
            var (x, z) = plan.OnTheSquare(CartX + 2.4f, CartZ + 1.4f, SquareThing.Cart);
            var free = plan.Free(new GridPosition((int)Math.Round(x), (int)Math.Round(z)));
            return centre.Translate(free.X, free.Y);
        }

        /// <summary>The wagons have moved for today, and those who drive them with them. Whoever stood talking has gone on.</summary>
        public static void Follow(WorldState world)
        {
            if (world.Overland == null) return;
            foreach (var wagon in world.Caravans)
            {
                if (wagon == null || !world.Actors.TryGet(BodyOf(wagon.Id), out var driver) || !driver.IsAlive) continue;
                Residents.TryTownOf(wagon.CurrentSiteId, out var town);
                if (Wayfarers.Find(world, driver.Id) is { } row && row.Wagon != 0UL && row.Town == town.Value && !town.IsEmpty) continue; // still resting
                var tile = town.IsEmpty ? TileOf(world, wagon) : null;
                Wayfarers.Stand(world, driver, !town.IsEmpty ? BesideTheCart(world, town)
                    : new WorldSpot(tile?.X ?? 0, tile?.Y ?? 0, WorldSpot.TileMetres / 4d, WorldSpot.TileMetres / 4d).Cell, town.Value).Wagon = wagon.Id.Value;
            }
        }

        /// <summary>Killed or put to flight: the wagon stays on the road, with its load and the wares of its driver, and never
        /// comes to where it was going.</summary>
        public static void Lose(WorldState world, ActorRecord driver)
        {
            if (WagonOf(world, driver.Id) is not { } wagon) return;
            var line = world.FindTradeRoute(wagon.RouteId);
            var wares = ShopRules.Find(world, Road, driver.Id);
            if (wares == null) world.Shops.Add(wares = new Shop(Road, driver.Id, null, 0));
            if (wagon.PayloadRemaining > 0) wares.Stock.TryAdd(new InventoryItem(world.MintItem(), line.ItemTag, SettlementTradeService.NameFor(world, line.ItemTag), wagon.PayloadRemaining));
            world.Caravans.Remove(wagon);
            world.LostLines.Add(new LostLine { Wagon = wagon.Id.Value, Day = world.Time.TotalMinutes / GameTime.MinutesPerDay });
            JourneyRules.Note(world, $"wagon_lost id:{wagon.Id.Value} item:{line.ItemTag} load:{wagon.PayloadRemaining}");
        }

        /// <summary>Everything on a wagon that nobody guards any more, as far as the pack holds it. It stays the property of
        /// whoever drove it. What does not fit can be fetched later, and nothing is there twice.</summary>
        public static string Loot(WorldState world, ActorId driver)
        {
            var wares = ShopRules.Find(world, Road, driver);
            if (wares == null || wares.Gold == 0 && wares.Stock.Items.Count == 0) return "There is nothing left on the wagon.";
            int gold = wares.Gold, pieces = 0;
            world.PlayerGold += gold;
            wares.Gold = 0;
            foreach (var heap in wares.Stock.Items.ToList())
            {
                int quantity = heap.Quantity;
                while (quantity > 0 && !world.PlayerInventory.HasRoomFor(heap.Part(heap.Id, quantity, driver))) quantity--;
                if (quantity == 0) continue;
                var piece = Goods.Piece(world, heap, quantity, driver);
                wares.Stock.TryRemove(heap.Id, quantity);
                world.PlayerInventory.TryAdd(piece);
                pieces += quantity;
            }
            JourneyRules.Note(world, $"wagon_looted gold:{gold} pieces:{pieces}");
            return $"You take {(gold > 0 ? gold + " gold and " : string.Empty)}{pieces} pieces from the wagon." + (wares.Stock.Items.Count > 0 ? " Your pack holds no more." : string.Empty);
        }
    }
}
