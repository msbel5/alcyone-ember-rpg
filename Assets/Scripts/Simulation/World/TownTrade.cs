using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Living;

namespace EmberCrpg.Simulation.World
{
    /// <summary>
    /// The caravans of a grown world. History tells which towns came to trade with each other; a line runs where both still
    /// stand and their powers are not at war. A wagon carries what the one place has and the other sends for, waits a few
    /// days and goes back with the other's goods.
    /// </summary>
    public static class TownTrade
    {
        internal const ulong FirstLine = 1000UL; // the authored route of the slice scene is number one
        private const int NextDriverAfter = 20, TimberForAWagon = 4;
        private const int LinesPerTown = 2, Load = 8, Rest = 3, Full = 120, Yield = 10, Bread = 24, Farthest = 14;

        /// <summary>Pairs of towns with a line between them, the youngest ties first. The same pair is named once.</summary>
        public static List<(SettlementId From, SettlementId To)> Ties(IEnumerable<WorldHistoryEvent> past, Func<SettlementId, SettlementId, bool> isOpen)
        {
            var seen = new HashSet<(ulong, ulong)>();
            var ties = new List<(SettlementId, SettlementId)>();
            foreach (var row in past.Where(row => row.Kind == WorldHistoryKind.TradeRouteOpened && row.PrimarySettlement.HasValue && row.SecondarySettlement.HasValue)
                .OrderByDescending(row => row.Year).ThenBy(row => row.PrimarySettlement.Value.Value).ThenBy(row => row.SecondarySettlement.Value.Value))
            {
                SettlementId a = row.PrimarySettlement.Value, b = row.SecondarySettlement.Value;
                if (a.Equals(b) || !seen.Add((Math.Min(a.Value, b.Value), Math.Max(a.Value, b.Value))) || !isOpen(a, b)) continue;
                ties.Add((a, b));
            }
            return ties;
        }

        /// <summary>What the land round a town yields beyond bread.</summary>
        public static string GoodsOf(TownFacts facts) => facts.Water != 0 ? "salt" : facts.Hills >= 3 ? "iron_ore" : facts.Woods >= 4 ? "fuel" : facts.IsHotAndDry ? "linen" : "wheat";

        /// <summary>The lines of a new world, with their first wagons somewhere on the way.</summary>
        public static void Open(WorldState world)
        {
            if (world.TownFacts.Count == 0 || world.Overland == null) return;
            var lines = new Dictionary<ulong, int>();
            int Has(SettlementId town) => lines.TryGetValue(town.Value, out int count) ? count : 0;
            ulong number = FirstLine;
            // The nearest partners first: nobody drives past three markets to the fourth.
            foreach (var (from, to, days) in Ties(world.Chronicle, (a, b) => IsOpen(world, a, b)).Select(tie => (tie.From, tie.To, Days: DaysBetween(world, tie.From, tie.To))).OrderBy(row => row.Days))
            {
                if (days > Farthest || Has(from) >= LinesPerTown || Has(to) >= LinesPerTown) continue;
                lines[from.Value] = Has(from) + 1;
                lines[to.Value] = Has(to) + 1;
                Line(world, number, from, to, days);
                Line(world, number + 1UL, to, from, days);
                world.Caravans.Add(new CaravanInstance(new CaravanId(number), new TradeRouteId(number), default, 0, (int)(number / 2UL % (ulong)days), CaravanState.EnRoute));
                number += 2UL;
            }
        }

        // shortcut: a tile a day as the crow flies, ask RoadNetwork when somebody is to meet the wagon at its very milestone
        private static int DaysBetween(WorldState world, SettlementId from, SettlementId to)
        {
            if (!world.Overland.TryGetSettlement(from, out var here) || !world.Overland.TryGetSettlement(to, out var there)) return int.MaxValue;
            int across = Math.Abs(here.TilePosition.X - there.TilePosition.X);
            return Math.Max(2, Math.Max(Math.Min(across, world.Overland.Width - across), Math.Abs(here.TilePosition.Y - there.TilePosition.Y)));
        }

        private static void Line(WorldState world, ulong number, SettlementId from, SettlementId to, int days)
            => world.TradeRoutes.Add(new TradeRouteDef(new TradeRouteId(number), Residents.SiteOf(from), Residents.SiteOf(to), GoodsOf(world.Overland.FactsOf(from)), Load, days));

        private static bool IsOpen(WorldState world, SettlementId a, SettlementId b)
        {
            TownFacts one = world.Overland.FactsOf(a), other = world.Overland.FactsOf(b);
            if (one == null || other == null || one.People == 0 || other.People == 0) return false; // a delve sells nothing
            return one.Lord == 0UL || other.Lord == 0UL || one.Lord == other.Lord || world.Factions == null
                || world.Factions.GetReputation(new FactionId(one.Lord), new FactionId(other.Lord)).Value > -60;
        }

        /// <summary>Once a day: the land brings in what it yields, and whoever has rested sets out for home.</summary>
        public static void Day(WorldState world, GameTime now)
        {
            if (world.TownFacts.Count == 0) return;
            long day = now.TotalMinutes / GameTime.MinutesPerDay;
            for (int i = 0; i < world.Caravans.Count; i++)
            {
                var wagon = world.Caravans[i];
                if (wagon == null || wagon.Id.Value < FirstLine) continue;
                // CaravanSystem would send an unloaded wagon out again from where it began. This one stands in the town it came to
                // until it has rested, and then it is in no town until it has arrived.
                if (wagon.State.Equals(CaravanState.Idle) && wagon.StepsSinceDeparture > 0)
                    world.Caravans[i] = new CaravanInstance(wagon.Id, new TradeRouteId(wagon.RouteId.Value ^ 1UL), wagon.CurrentSiteId, 0, 0, CaravanState.Arrived);
                else if (wagon.State.Equals(CaravanState.Arrived))
                {
                    if ((day + (long)wagon.Id.Value / 2L) % Rest != 0L) continue;
                    world.Caravans[i] = new CaravanInstance(wagon.Id, wagon.RouteId, default, TakeLoad(world, world.FindTradeRoute(wagon.RouteId)), 0, CaravanState.Idle);
                    if (Inventory.ShopRules.Find(world, WagonDrivers.Road, WagonDrivers.BodyOf(wagon.Id)) is { } wares) Inventory.ShopRules.Refill(world, wares, now);
                }
                else if (world.FindTradeRoute(wagon.RouteId) is { } line && world.FindStockpile(line.OriginSiteId) is { } pile && pile.Get(line.ItemTag) < Full)
                    pile.Add(line.ItemTag, line.ItemTag == "wheat" ? Bread : Yield); // the town eats of its bread too
            }
            TakeUpLostLines(world, now, day);
            WagonDrivers.Follow(world);
        }

        // Somebody else of the town the line was opened from builds a wagon and drives. It begins empty: what was on the lost one is lost.
        private static void TakeUpLostLines(WorldState world, GameTime now, long day)
        {
            for (int i = world.LostLines.Count - 1; i >= 0; i--)
            {
                var lost = world.LostLines[i];
                ulong line = WagonDrivers.LineOf(new CaravanId(lost.Wagon));
                if (day - lost.Day < NextDriverAfter || world.FindTradeRoute(new TradeRouteId(line)) is not { } route || world.FindStockpile(route.OriginSiteId) is not { } pile || pile.Get("fuel") < TimberForAWagon) continue;
                pile.Remove("fuel", TimberForAWagon);
                world.LostLines.RemoveAt(i);
                world.Caravans.Add(new CaravanInstance(WagonDrivers.After(new CaravanId(lost.Wagon)), route.Id, route.OriginSiteId, 0, 0, CaravanState.Arrived));
                world.Events?.Append(new WorldEvent(now, WorldEventKind.ChronicleEvent, default, route.OriginSiteId, $"line_taken_up:{line}"));
            }
        }

        /// <summary>What a wagon carries leaves the store of the town when the wagon does, as far as it is there.</summary>
        public static int TakeLoad(WorldState world, TradeRouteDef line)
        {
            var pile = line == null ? null : world.FindStockpile(line.OriginSiteId);
            return pile == null ? 0 : pile.Remove(line.ItemTag, line.QuantityPerCaravan);
        }
    }
}
