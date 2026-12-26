using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.WorldDirector;
using EmberCrpg.Simulation.World;
using EmberCrpg.Simulation.Worldgen;

namespace EmberCrpg.Simulation.Overland
{
    /// <summary>
    /// Reads the end of a world's history once and writes down what it means for each settlement. It goes by the ids in the
    /// events and never by their words. The people of a region are divided between the houses of its places and the farms
    /// between them, so nobody is counted twice.
    /// </summary>
    public static class TownFactsBuilder
    {
        /// <summary>People of one house, and how long a famine and a wave of newcomers can still be seen.</summary>
        public const int PerHome = 5, HungerYears = 40, NewcomerYears = 25;

        public static List<TownFacts> Of(GeneratedWorld world, OverlandMap map)
        {
            var records = world.Settlements.ToDictionary(record => record.Id);
            int now = world.LastYear;
            var hunger = ByRegion(world.History, WorldHistoryKind.Famine, now - HungerYears, arriving: true);
            var arrivals = ByRegion(world.History, WorldHistoryKind.MigrationWave, now - NewcomerYears, arriving: true);
            var departures = ByRegion(world.History, WorldHistoryKind.MigrationWave, now - NewcomerYears, arriving: false);
            var sacks = world.History.Where(past => past.Kind == WorldHistoryKind.SiteSacked && past.PrimarySettlement.HasValue)
                .GroupBy(past => past.PrimarySettlement.Value).ToDictionary(group => group.Key, group => group.Select(past => past.Year).ToList());
            var ties = new Dictionary<SettlementId, int>();
            foreach (var (from, to) in TownTrade.Ties(world.History, (a, b) => map.TryGetSettlement(a, out _) && map.TryGetSettlement(b, out _)))
                foreach (var end in new[] { from, to }) ties[end] = ties.TryGetValue(end, out int before) ? before + 1 : 1;
            var people = world.Npcs.GroupBy(person => person.Home).ToDictionary(group => group.Key, group => group.ToList());
            var roads = RoadNetwork.Of(map);
            OverlandMapGeographyStore.TryGet(map, out var land);

            var all = new List<TownFacts>(map.Settlements.Count);
            foreach (var place in map.Settlements)
            {
                if (!records.TryGetValue(place.Id, out var record)) continue; // a ruin: nobody lives there
                people.TryGetValue(place.Id, out var folk);
                var facts = new TownFacts { Town = place.Id, Now = now, IsLate = world.Outcome != null && world.Outcome.Late.Contains(place.Id), Named = folk?.Count ?? 0 };
                if (world.Outcome != null && world.Outcome.Founded.TryGetValue(place.Id, out int year)) facts.Founded = year;
                if (sacks.TryGetValue(place.Id, out var years)) (facts.Sacked, facts.Sacks) = (years.Max(), years.Count);
                if (world.Outcome != null && world.Outcome.LordOf.TryGetValue(place.Id, out var lord)) facts.Lord = lord.Value;
                // The number of the record is this place's share of its whole region. Most of them live on the land.
                facts.People = world.IsShortAdventure || place.Kind == SettlementKind.Dungeon ? facts.Named : Math.Max(facts.Named, PeopleOf(place.Kind, record));
                facts.Countryfolk = world.IsShortAdventure ? 0 : Math.Max(0, record.Population - facts.People);
                int lived = (facts.Named + 1) / 2 + (facts.People - facts.Named + PerHome - 1) / PerHome;
                Count(hunger, record.Region, out int bad);
                Count(arrivals, record.Region, out int came);
                Count(departures, record.Region, out int left);
                int emptied = Math.Min(20, bad * 4) + Math.Min(15, left) + (facts.IsFresh(facts.Sacked, TownFacts.RuinYears) ? 15 : 0);
                facts.EmptyHomes = lived * Math.Min(35, emptied) / 100; // those who left are not among the people, their houses still stand
                // A village of one is what a dying region left of a village.
                if (!world.IsShortAdventure && place.Kind != SettlementKind.Dungeon) facts.EmptyHomes = Math.Max(facts.EmptyHomes, Math.Min(12, SpanOf(place.Kind).Least / PerHome - lived));
                facts.Homes = lived + facts.EmptyHomes;
                facts.NewHomes = lived * Math.Min(25, came * 2) / 100;
                facts.Ties = ties.TryGetValue(place.Id, out int partners) ? partners : 0;
                facts.Provision = Math.Max(30, 100 - Math.Min(50, bad * 15) - (facts.IsFresh(facts.Sacked, TownFacts.RuinYears) ? 25 : 0) + Math.Min(50, facts.Ties * 6));
                facts.Trades = folk == null ? 0 : TradesOf(folk);
                if (world.IsShortAdventure && place.Kind != SettlementKind.Dungeon) facts.Trades |= 1 << (int)HouseUse.Inn | 1 << (int)HouseUse.Temple | 1 << (int)HouseUse.Shop;
                bool atTheWater = false;
                for (int side = 0; side < 8; side++)
                {
                    var (dx, dy) = Sides[side];
                    int x = ((place.TilePosition.X + dx) % map.Width + map.Width) % map.Width, y = place.TilePosition.Y + dy;
                    if (y < 0 || y >= map.Height) continue;
                    if (roads != null && roads.HasRoad(place.TilePosition.X, place.TilePosition.Y, x, y)) facts.Roads |= 1 << side;
                    atTheWater |= land != null && !land.IsLand(x, y);
                }
                if (atTheWater && WorldGeoSampler.TryCreate(map, place.TilePosition, 1u, out var ground) && ground.HasLocalShore) facts.Water = 1 << ground.ShoreSide;
                if (land != null) Climate(map, land, place.TilePosition, facts);
                all.Add(facts);
            }
            return all;
        }

        // What the sky and the neighbourhood give one to build with.
        private static void Climate(OverlandMap map, OverlandMapGeographySnapshot land, Domain.Actors.GridPosition at, TownFacts facts)
        {
            facts.Warmth = (int)Math.Round(land.Temperature(at.X, at.Y) * 100d);
            facts.Wet = (int)Math.Round(land.Moisture(at.X, at.Y) * 100d);
            for (int dy = -2; dy <= 2; dy++)
                for (int dx = -2; dx <= 2; dx++)
                {
                    int x = ((at.X + dx) % map.Width + map.Width) % map.Width, y = at.Y + dy;
                    if (dx == 0 && dy == 0 || y < 0 || y >= map.Height || !land.IsLand(x, y)) continue;
                    var biome = map.TileAt(x, y).Biome;
                    if (biome == Domain.Overland.BiomeKind.Mountain) facts.Hills++;
                    if (biome == Domain.Overland.BiomeKind.Forest || biome == Domain.Overland.BiomeKind.Swamp) facts.Woods++;
                }
        }

        // East, then by way of the north. Rows of the map count to the south.
        private static readonly (int X, int Y)[] Sides = { (1, 0), (1, -1), (0, -1), (-1, -1), (-1, 0), (-1, 1), (0, 1), (1, 1) };

        /// <summary>How many live within a place of that kind. A region that feeds more people has fuller places, the rest live on the land.</summary>
        private static int PeopleOf(SettlementKind kind, SettlementRecord record)
        {
            var (least, most) = SpanOf(kind);
            return Math.Min(record.Population, (int)(least + (most - least) * Math.Min(1d, record.Population / 70000d)));
        }

        private static (int Least, int Most) SpanOf(SettlementKind kind) => kind == SettlementKind.City ? (620, 900) : kind == SettlementKind.Town ? (170, 640)
            : kind == SettlementKind.Village ? (45, 230) : kind == SettlementKind.Hamlet ? (16, 60) : (8, 22);

        /// <summary>The bits of TownFacts.Trades, by HouseUse.</summary>
        public static int TradesOf(IReadOnlyList<NpcSeedRecord> people)
        {
            int trades = 0, merchants = 0;
            foreach (var person in people)
                switch (person.Role)
                {
                    case NpcRole.Innkeeper: trades |= 1 << (int)HouseUse.Inn; break;
                    case NpcRole.Priest:
                    case NpcRole.Healer: trades |= 1 << (int)HouseUse.Temple; break;
                    case NpcRole.Blacksmith: trades |= 1 << (int)HouseUse.Shop; break;
                    case NpcRole.Merchant: trades |= 1 << (int)(merchants++ == 0 ? HouseUse.Shop : HouseUse.Market); break;
                    case NpcRole.Guard:
                    case NpcRole.Knight: trades |= 1 << (int)HouseUse.Watch; break;
                    case NpcRole.Sage:
                    case NpcRole.Scholar:
                    case NpcRole.Mage: trades |= 1 << (int)HouseUse.Study; break;
                    case NpcRole.Farmer: trades |= 1 << (int)HouseUse.Farm; break;
                }
            return trades;
        }

        // Arrivals are told of the region they came to, the one they left stands second.
        private static Dictionary<RegionId, int> ByRegion(IReadOnlyList<WorldHistoryEvent> history, WorldHistoryKind kind, int since, bool arriving)
        {
            var count = new Dictionary<RegionId, int>();
            foreach (var past in history)
            {
                if (past.Kind != kind || past.Year < since) continue;
                var region = arriving ? past.PrimaryRegion : past.SecondaryRegion;
                if (region.HasValue) count[region.Value] = count.TryGetValue(region.Value, out int before) ? before + 1 : 1;
            }
            return count;
        }

        private static void Count(Dictionary<RegionId, int> regions, RegionId region, out int count) => regions.TryGetValue(region, out count);
    }
}
