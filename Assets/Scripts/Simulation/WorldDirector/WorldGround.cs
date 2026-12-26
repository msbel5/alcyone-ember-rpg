using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Overland;
using BiomeKind = EmberCrpg.Domain.Overland.BiomeKind;

namespace EmberCrpg.Simulation.WorldDirector
{
    /// <summary>What lies on one spot of the world. Heights are metres over the zero of the map.</summary>
    public readonly struct GroundSample
    {
        public GroundSample(double height, double waterHeight, double sand, double track)
        {
            Height = height;
            WaterHeight = waterHeight;
            Sand = sand;
            Track = track;
        }

        public double Height { get; }
        public double WaterHeight { get; }
        public double Sand { get; }
        /// <summary>1 on a road, 0 beside it.</summary>
        public double Track { get; }
        public bool IsWater => Height < WaterHeight;
    }

    /// <summary>
    /// The land of the whole world as one surface, spot by spot of the map. Every tile has its own ground, the same from
    /// wherever one looks at it, so a hill seen from a camp is the hill seen from the next town. The roads run over it:
    /// level across, dry, from the last house of one place to the first of the next.
    /// </summary>
    public sealed class WorldGround
    {
        /// <summary>The side of a chunk of land. A border between two tiles is one between two chunks.</summary>
        public const double ChunkMetres = 250d;

        private const double TrackMetres = 2.4d, VergeMetres = 28d;  // half the width of a road, and where its slope ends
        private const double DamMetres = 40d, BankMetres = 300d;     // where a road crosses water the land is raised round it
        private const double OverWater = 1.2d;
        private const double LastHouse = 70d;

        private readonly OverlandMap _map;
        private readonly OverlandMapGeographySnapshot _geography;
        private readonly PlanetSurfaceSampler _surface;
        private readonly RoadNetwork _roads;
        private readonly Func<SettlementId, GridPosition?> _middleOf;
        private readonly ConcurrentDictionary<int, Tile> _tiles = new ConcurrentDictionary<int, Tile>(); // a chunk of land is made beside the game

        private sealed class Tile
        {
            public WorldGeoSampler Land;
            public bool Settled;
            public double LastHouse;
            public IReadOnlyList<Lane> Lanes; // the streets of a grown town, trodden into the ground
            public double East, North; // the middle of its settlement, a few metres off its own
            public readonly List<(double East, double North)> Roads = new List<(double, double)>();
        }

        /// <param name="middleOf">The cell in the middle of a settlement.</param>
        /// <returns>Null for a map without a geography.</returns>
        public static WorldGround Of(OverlandMap map, Func<SettlementId, GridPosition?> middleOf)
            => map != null && OverlandMapGeographyStore.TryGet(map, out var geography) ? new WorldGround(map, geography, middleOf) : null;

        private WorldGround(OverlandMap map, OverlandMapGeographySnapshot geography, Func<SettlementId, GridPosition?> middleOf)
        {
            _map = map;
            _geography = geography;
            _middleOf = middleOf;
            _surface = OverlandMapPlanetStore.TryGet(map, out var planet) && planet != null ? new PlanetSurfaceSampler(planet) : null;
            _roads = RoadNetwork.Of(map);
        }

        /// <summary>Round this spot the land is dry, whatever the coarse map says: a party camps there.</summary>
        public WorldSpot? Camp { get; set; }

        public OverlandMap Map => _map;

        public GroundSample At(WorldSpot spot)
        {
            var tile = TileOf(spot);
            var land = Land(tile, spot.East, spot.North);
            double height = land.ElevationMeters, water = land.WaterSurfaceMeters;

            double aside = double.MaxValue, atEast = 0d, atNorth = 0d;
            foreach (var (east, north) in tile.Roads)
            {
                double along = Math.Max(0d, spot.East * east + spot.North * north), e = east * along, n = north * along;
                double metres = Math.Sqrt((spot.East - e) * (spot.East - e) + (spot.North - n) * (spot.North - n));
                if (metres < aside) (aside, atEast, atNorth) = (metres, e, n);
            }
            double track = 0d;
            if (aside < BankMetres)
            {
                double open = tile.Settled ? Smooth((Off(tile, spot.East, spot.North) - tile.LastHouse) / 15d) : 1d; // between the houses there is no road
                height = Raised(height, water, open * (1d - Smooth((aside - DamMetres) / (BankMetres - DamMetres))));
                if (aside < VergeMetres)
                {
                    var under = Land(tile, atEast, atNorth);
                    double level = Math.Max(under.ElevationMeters, under.WaterSurfaceMeters + OverWater);
                    height += (level - height) * open * (1d - Smooth((aside - TrackMetres) / (VergeMetres - TrackMetres)));
                    track = open * (1d - Smooth((aside - TrackMetres) / 1.4d));
                }
            }
            if (tile.Lanes != null && Off(tile, spot.East, spot.North) is var off && off < tile.LastHouse + 20d) track = Math.Max(track, Trodden(tile, spot, off));
            if (Camp is { } camp && camp.MetresTo(spot, _map) is var away && away < BankMetres)
                height = Raised(height, water, 1d - Smooth((away - DamMetres) / (BankMetres - DamMetres)));
            var on = WorldGeoSampler.On(height, water);
            return new GroundSample(height, water, on.SandBlend01, track);
        }

        private static double Trodden(Tile tile, WorldSpot spot, double off)
        {
            double track = 0.85d * (1d - Smooth((off - 7d) / 3d)); // the square
            float x = (float)(spot.East - tile.East), z = (float)(spot.North - tile.North);
            foreach (var lane in tile.Lanes) track = Math.Max(track, 0.9d * (1d - Smooth((lane.MetresTo(x, z) - lane.HalfWidth + 0.5d) / 1.6d)));
            return track;
        }

        /// <summary>Metres to the nearest road, seen from inside the same tile.</summary>
        public double MetresToRoad(WorldSpot spot)
        {
            double aside = double.MaxValue;
            foreach (var (east, north) in TileOf(spot).Roads)
            {
                double along = Math.Max(0d, spot.East * east + spot.North * north);
                aside = Math.Min(aside, Math.Sqrt(Math.Pow(spot.East - east * along, 2) + Math.Pow(spot.North - north * along, 2)));
            }
            return aside;
        }

        /// <summary>Metres to the middle of the settlement in the same tile, or infinity.</summary>
        public double MetresToTown(WorldSpot spot)
        {
            var tile = TileOf(spot);
            return tile.Settled ? Off(tile, spot.East, spot.North) : double.PositiveInfinity;
        }

        /// <summary>Between the houses of a town or just outside them, where no wood begins.</summary>
        public bool IsAtTown(WorldSpot spot)
        {
            var tile = TileOf(spot);
            return tile.Settled && Off(tile, spot.East, spot.North) < Math.Max(70d, tile.LastHouse + 8d);
        }

        public BiomeKind BiomeAt(WorldSpot spot) => !_geography.IsLand(spot.X, spot.Y) ? BiomeKind.Coast
            : _map.TryGetTile(spot.X, spot.Y, out var tile) ? tile.Biome : BiomeKind.Plains;

        private static double Off(Tile tile, double east, double north)
            => Math.Sqrt((east - tile.East) * (east - tile.East) + (north - tile.North) * (north - tile.North));

        private static double Raised(double height, double water, double how)
            => height < water + OverWater ? height + (water + OverWater - height) * how : height;

        // The ground of a tile speaks of metres from the middle of its settlement and over that settlement's own ground.
        private static GeoSample Land(Tile tile, double east, double north)
        {
            var sample = tile.Land.Sample(east - tile.East, north - tile.North);
            double zero = tile.Land.HomeMeters;
            return new GeoSample(sample.ElevationMeters + zero, sample.IsWater, sample.SandBlend01, sample.WaterSurfaceMeters + zero);
        }

        // Looked up first, because the way to make a tile is an object of its own and this is asked for every single spot.
        private Tile TileOf(WorldSpot spot) => _tiles.TryGetValue(spot.Y * _map.Width + spot.X, out var tile) ? tile : Laid(spot.X, spot.Y);

        private Tile Laid(int x, int y) => _tiles.GetOrAdd(y * _map.Width + x, _ => Lay(x, y));

        private Tile Lay(int x, int y)
        {
            var region = _map.TileAt(x, y);
            var tile = new Tile { Settled = region.SettlementIds.Count > 0, LastHouse = LastHouse };
            if (tile.Settled && _map.FactsOf(region.SettlementIds[0]) is { } facts)
            {
                tile.LastHouse = Math.Max(40d, facts.Reach);
                tile.Lanes = TownPlan.Of(_map, region.SettlementIds[0])?.Layout.Grown?.Lanes;
            }
            if (tile.Settled && _middleOf?.Invoke(region.SettlementIds[0]) is { } middle)
            {
                var spot = WorldSpot.At(middle);
                (tile.East, tile.North) = (spot.East, spot.North);
            }
            tile.Land = new WorldGeoSampler(_map, _geography, _surface, new GridPosition(x, y), region.PropVariationSeed, tile.Settled, tile.East, tile.North);
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0 || y + dy < 0 || y + dy >= _map.Height || !_roads.HasRoad(x, y, WorldSpot.Wrap(x + dx, _map.Width), y + dy)) continue;
                    double length = Math.Sqrt(dx * dx + dy * dy);
                    tile.Roads.Add((dx / length, -dy / length));
                }
            return tile;
        }

        private static double Smooth(double t)
        {
            t = t < 0d ? 0d : t > 1d ? 1d : t;
            return t * t * (3d - 2d * t);
        }
    }
}
