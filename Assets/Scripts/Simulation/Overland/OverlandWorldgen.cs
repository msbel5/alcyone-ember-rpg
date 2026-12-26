using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Rng;
using EmberCrpg.Simulation.Worldgen;
// Domain.Worldgen also declares a (climate) BiomeKind; the overland map uses the PRD 8-biome set.
using BiomeKind = EmberCrpg.Domain.Overland.BiomeKind;

namespace EmberCrpg.Simulation.Overland
{
    /// <summary>Pure deterministic entry point that adds a traversable overland grid on top of GeneratedWorld ids.</summary>
    public static partial class OverlandWorldgen
    {
        private const uint FallbackSeed = 42u;

        [System.Obsolete("B28: test-only. Production uses Generate(GeneratedWorld, parameters); this flat-seed overload builds a DIFFERENT map for the same seed (planet pipeline vs default). Live callers migrated 2026-07-25.", false)]
        public static OverlandMap Generate(uint seed, OverlandParameters parameters)
        {
            if (parameters == null)
                throw new ArgumentNullException(nameof(parameters));

            uint normalizedSeed = seed == 0u ? FallbackSeed : seed;
            var world = WorldgenService.Generate(normalizedSeed, WorldgenParameters.Default);
            return Generate(world, parameters);
        }

        /// <param name="rules">See OverlandMap.Rules. By the newer ones no two settlements share a tile, and each has its facts.</param>
        /// <param name="delves">The ruins of this world as <see cref="DelveSites"/> chose them. Null in a short adventure, and in a
        /// game from before, whose delves are small places that were turned into them.</param>
        public static OverlandMap Generate(GeneratedWorld world, OverlandParameters parameters, int rules = OverlandMap.OldRules, IReadOnlyList<OverlandSettlement> delves = null)
        {
            var map = Lay(world, parameters, rules, delves);
            if (rules >= OverlandMap.GrownTowns) map.Remember(TownFactsBuilder.Of(world, map));
            return map;
        }

        /// <summary>The map alone, without a look at how its towns are built.</summary>
        public static OverlandMap Lay(GeneratedWorld world, OverlandParameters parameters, int rules, IReadOnlyList<OverlandSettlement> delves)
        {
            if (world == null)
                throw new ArgumentNullException(nameof(world));
            if (parameters == null)
                throw new ArgumentNullException(nameof(parameters));

            uint normalizedSeed = world.Seed == 0u ? FallbackSeed : world.Seed;
            var geography = world.Geography ?? WorldGeographyProvider.Generate(normalizedSeed, world.Regions.Count, world.Regions);
            EnsureMatchingParameters(geography, parameters);

            var regionIds = geography.CopyRegionIds();
            var biomes = geography.CopyOverlandBiomes();
            var settlements = ProjectSettlements(world.Settlements, geography, world.IsShortAdventure, ownDelves: delves != null);
            if (rules >= OverlandMap.GrownTowns)
                settlements = OnTilesOfTheirOwn(settlements, geography, (x, y) => rules >= OverlandMap.DryTowns && PlanetAtlas.IsFreshWater(world.PlanetData, geography.Width, geography.Height, x, y));
            if (delves != null) settlements = new List<OverlandSettlement>(settlements.Concat(delves));
            var tileSeeds = RollTileSeeds(normalizedSeed, geography.TileCount);
            var tiles = BuildTiles(geography.Width, geography.Height, regionIds, biomes, tileSeeds, settlements);
            var map = new OverlandMap(geography.Width, geography.Height, tiles, settlements).DrawnBy(rules);
            OverlandMapGeographyStore.Register(map, geography);
            OverlandMapRoadStore.Register(map, world.History);
            OverlandMapPlanetStore.Register(map, PlanetAtlas.DryUnderTowns(world.PlanetData, map)); // rich planet sidecar (no-op on the legacy path)
            return map;
        }

        private static void EnsureMatchingParameters(WorldGeography geography, OverlandParameters parameters)
        {
            if (parameters.Width != geography.Width || parameters.Height != geography.Height)
            {
                throw new ArgumentException(
                    "Overland parameters must match the GeneratedWorld geography dimensions for direct world projection.",
                    nameof(parameters));
            }
        }

        private static RegionTile[] BuildTiles(
            int width,
            int height,
            RegionId[] regionIds,
            BiomeKind[] biomes,
            uint[] tileSeeds,
            IReadOnlyList<OverlandSettlement> settlements)
        {
            var settlementIdsByTile = new List<SettlementId>[width * height];
            for (int i = 0; i < settlementIdsByTile.Length; i++)
                settlementIdsByTile[i] = new List<SettlementId>();

            for (int i = 0; i < settlements.Count; i++)
            {
                var settlement = settlements[i];
                int tileIndex = ToIndex(settlement.TilePosition.X, settlement.TilePosition.Y, width);
                settlementIdsByTile[tileIndex].Add(settlement.Id);
            }

            var tiles = new RegionTile[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int index = ToIndex(x, y, width);
                    tiles[index] = new RegionTile(
                        x,
                        y,
                        regionIds[index],
                        biomes[index],
                        settlementIdsByTile[index],
                        tileSeeds[index],
                        DetermineClimate(biomes[index]));
                }
            }

            return tiles;
        }

        private static uint[] RollTileSeeds(uint seed, int count)
        {
            var rng = new XorShiftRng(seed ^ 0xA511E9B3u);
            var result = new uint[count];
            for (int i = 0; i < count; i++)
                result[i] = (uint)rng.NextInt(int.MaxValue);
            return result;
        }

        private static ClimateKind DetermineClimate(BiomeKind biome)
        {
            switch (biome)
            {
                case BiomeKind.Coast: return ClimateKind.Maritime;
                case BiomeKind.Swamp: return ClimateKind.Wetland;
                case BiomeKind.Mountain: return ClimateKind.Highland;
                case BiomeKind.Desert: return ClimateKind.Arid;
                case BiomeKind.Tundra: return ClimateKind.Polar;
                case BiomeKind.Ash: return ClimateKind.Ashen;
                default: return ClimateKind.Temperate;
            }
        }

        private static int ToIndex(int x, int y, int width)
        {
            return (y * width) + x;
        }
    }
}
