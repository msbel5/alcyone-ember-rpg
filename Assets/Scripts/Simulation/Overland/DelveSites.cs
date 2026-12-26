using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Rng;
using EmberCrpg.Simulation.Worldgen;
using BiomeKind = EmberCrpg.Domain.Overland.BiomeKind;

namespace EmberCrpg.Simulation.Overland
{
    /// <summary>
    /// The three ruins of a large world. History leaves none behind, and to empty a hamlet for one would take its people
    /// away. So they stand on land that belongs to nobody, on the same shore as the first town: one can walk to each of
    /// them and back, whatever ships sail and whatever is in the purse. Only from an islet without room for them the story
    /// leads over the water. The answer follows from the world and the town alone.
    /// </summary>
    public static class DelveSites
    {
        public const int Pieces = 3;

        // Days from the first town, for the first, the second and the last of them.
        private static readonly (int From, int To)[] Reach = { (2, 5), (5, 9), (9, 15) };

        /// <returns>The ruins in the order in which the story leads to them, and the boat it takes where no ship calls.</returns>
        public static (List<OverlandSettlement> Delves, List<Ferry> Ferries) Choose(GeneratedWorld world, OverlandParameters parameters, SettlementId start, WorldStyle style)
        {
            var map = OverlandWorldgen.Lay(world, parameters, OverlandMap.GrownTowns, Array.Empty<OverlandSettlement>());
            var ferries = new List<Ferry>();
            if (!map.TryGetSettlement(start, out var town)) return (new List<OverlandSettlement>(), ferries);
            var from = new WorldSpot(town.TilePosition.X, town.TilePosition.Y);

            var delves = Pick(map, world, RoadNetwork.Of(map).MinutesToTiles(from, byLand: true), style);
            if (delves.Count == Pieces) return (delves, ferries);
            if (RoadNetwork.Of(map).Reach(from, 0) is var near && near.Count * 2 < map.Settlements.Count && Mainland(map, town, near) is { } shore && RoadNetwork.Of(map).ShortestFerry(from, shore) is { } boat)
            {
                ferries.Add(boat);
                map.Launch(ferries);
            }
            return (Pick(map, world, RoadNetwork.Of(map).MinutesToTiles(from, byLand: false), style), ferries);
        }

        // The nearest place out of reach from which one comes to most of the others.
        private static SettlementId? Mainland(OverlandMap map, OverlandSettlement town, IReadOnlyDictionary<ulong, int> near)
        {
            foreach (var place in map.Settlements.Where(place => !near.ContainsKey(place.Id.Value)).OrderBy(place => place.TilePosition.ChebyshevDistanceTo(town.TilePosition)).ThenBy(place => place.Id.Value))
                if (RoadNetwork.Of(map).Reach(new WorldSpot(place.TilePosition.X, place.TilePosition.Y), 0).Count * 2 >= map.Settlements.Count) return place.Id;
            return null;
        }

        private static List<OverlandSettlement> Pick(OverlandMap map, GeneratedWorld world, int[] minutes, WorldStyle style)
        {
            var delves = new List<OverlandSettlement>();
            var free = Enumerable.Range(0, minutes.Length)
                .Where(at => minutes[at] > 0 && map.Tiles[at].SettlementIds.Count == 0 && map.Tiles[at].Biome != BiomeKind.Mountain).ToList();
            var names = new HashSet<string>(world.Settlements.Select(place => place.Name));
            var dice = new XorShiftRng(world.Seed ^ 0xDE17E5u);
            ulong last = world.Settlements.Max(place => place.Id.Value);
            GridPosition At(int at) => new GridPosition(at % map.Width, at / map.Width);
            for (int i = 0; i < Pieces; i++)
            {
                int least = Reach[i].From * RoadNetwork.DayMinutes, most = Reach[i].To * RoadNetwork.DayMinutes;
                int Off(int at) => minutes[at] < least ? least - minutes[at] : Math.Max(0, minutes[at] - most); // an islet has no far end
                int spot = free.OrderBy(Off).ThenBy(at => Mix(world.Seed, at))
                    .Where(at => delves.All(other => other.TilePosition.ChebyshevDistanceTo(At(at)) > 1) && !PlanetAtlas.IsUnderFreshWater(map, at % map.Width, at / map.Width))
                    .DefaultIfEmpty(-1).First();
                if (spot < 0) break;
                free.Remove(spot);
                delves.Add(new OverlandSettlement(new SettlementId(last + 1UL + (ulong)i), SettlementKind.Dungeon, At(spot),
                    SyllableNameForge.ForgeUnique(dice, names) + " " + WordFor(style, i), "dungeon"));
            }
            return delves;
        }

        /// <summary>What people of such a world call a ruin.</summary>
        public static string WordFor(WorldStyle style, int which = 0) => (style switch
        {
            WorldStyle.DarkFantasyGrim => new[] { "Ossuary", "Barrow", "Plague Vault" },
            WorldStyle.HighFantasy => new[] { "Star Vault", "Moon Stair", "Silver Halls" },
            WorldStyle.AncientMythology => new[] { "Oracle's Tomb", "Labyrinth", "Titan's Cellar" },
            WorldStyle.SteampunkRevolution => new[] { "Deep Foundry", "Sunken Shaft", "Boiler Works" },
            _ => new[] { "Sunken Keep", "Old Mine", "Barrow" },
        })[which];

        private static uint Mix(uint seed, int at)
        {
            unchecked
            {
                uint h = seed ^ ((uint)at * 2654435761u);
                h = (h ^ (h >> 15)) * 2246822519u;
                return h ^ (h >> 13);
            }
        }
    }
}
