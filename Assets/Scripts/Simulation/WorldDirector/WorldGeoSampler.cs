using System;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Simulation.Overland;

namespace EmberCrpg.Simulation.WorldDirector
{
    public readonly struct GeoSample
    {
        public GeoSample(double elevationMeters, bool isWater, double sandBlend01, double waterSurfaceMeters)
        {
            ElevationMeters = elevationMeters;
            IsWater = isWater;
            SandBlend01 = sandBlend01;
            WaterSurfaceMeters = waterSurfaceMeters;
        }

        public double ElevationMeters { get; }
        public bool IsWater { get; }
        public double SandBlend01 { get; }

        /// <summary>Local water level (sea, or the lake surface when standing in a lake tile), relative metres.</summary>
        public double WaterSurfaceMeters { get; }
    }

    /// <summary>
    /// Continuous world-space geography function: (x,z metres) → elevation / water / beach. With a planet
    /// sidecar (OverlandMapPlanetStore) it samples the SAME icosphere the map renders — true coastlines and
    /// LAKES at ~28km feature scale — falling back to bicubic over the 128x64 WorldGeography raster for
    /// legacy worlds. Elevation is RELATIVE to the home settlement's ground (origin = 0) so the player rig /
    /// building y≈0 contract holds; the local water surface is exposed per sample. Engine-free, deterministic.
    /// This is the ground of one tile of the map. <see cref="WorldGround"/> joins those of all tiles into one land.
    /// </summary>
    public sealed class WorldGeoSampler
    {
        internal const double HeightScaleMeters = 600d;  // full 0..1 geography elevation range, in metres
        private const double DetailAmpMeters = 12d;     // local rolling-hill noise on top of the coarse field
        private const double FlatRadiusMeters = 60d;    // settlement pad stays exactly at home ground level
        private const double FlattenRampMeters = 220d;
        // 10/10 R1 root cause: 4m of beach band painted ~40% pale sand across every
        // flattened settlement pad (~2.5m above sea) — the mint ring in every town shot.
        // 1.5m keeps sand where a beach actually is: the last stride before the water.
        private const double BeachBandMeters = 1.5d;
        private const double ShoreStartMeters = 300d;   // local shore begins past the pad flatten (60+220)
        private const double ShoreRampMeters = 260d;    // full waterline by ~560m — inside the streamed bubble
        private const double ShoreDepthMeters = 8d;     // a real seabed below the local waterline
        private const double OwnGroundMeters = 1500d, OpenLandMeters = 3000d; // what a town shapes round itself ends between the two
        private const double BorderMeters = 2000d;      // towards the next tile the hills run out, so that both agree on the line

        private readonly OverlandMapGeographySnapshot _geo;
        private readonly OverlandMap _map;
        private readonly PlanetSurfaceSampler _surface; // null on the legacy non-planet path
        private readonly int _homeX;
        private readonly int _homeY;
        private readonly double _homeElev;
        private readonly uint _seed;
        private readonly bool _suppressHighLocalWater;
        private readonly bool _hasShore;
        private readonly double _shoreDirX;
        private readonly double _shoreDirZ;
        private readonly double _shoreWaterY;
        private readonly bool _settled;
        private readonly double _flat;
        // A harbour looks out over its water: the strand begins where its houses end.
        private readonly bool _atTheWater;
        private double ShoreStart => _atTheWater ? _flat + 24d : Math.Max(ShoreStartMeters, _flat + FlattenRampMeters + 20d);
        private double ShoreRamp => _atTheWater && _shoreWaterY > -20d ? 110d : ShoreRampMeters;
        private readonly double _shift; // of the land round a place, so that it meets the ground the place stands on
        private readonly double _east, _north;

        /// <summary>Height zero of the samples, in metres over the zero of the map.</summary>
        public double HomeMeters => _homeElev * HeightScaleMeters;

        /// <summary>True when the home settlement realizes a local shoreline (planet water within ~3 tiles).</summary>
        public bool HasLocalShore => _hasShore;

        /// <summary>Which of eight ways out leads to that shore, from the east by way of the north.</summary>
        public int ShoreSide
        {
            get
            {
                int best = 0;
                double most = double.NegativeInfinity;
                for (int side = 0; side < 8; side++)
                {
                    var (east, north) = GrownTown.Side(side);
                    double along = east * _shoreDirX + north * _shoreDirZ;
                    if (along > most) (most, best) = (along, side);
                }
                return best;
            }
        }

        /// <summary>Sea surface height relative to the home settlement ground (usually negative inland).</summary>
        public double SeaLevelMeters { get; }

        public static bool TryCreate(OverlandMap map, GridPosition homeTile, uint seed, out WorldGeoSampler sampler)
        {
            sampler = null;
            if (map == null || !OverlandMapGeographyStore.TryGet(map, out var geo)) return false;
            OverlandMapPlanetStore.TryGet(map, out var planet); // optional rich source
            sampler = new WorldGeoSampler(map, geo, planet == null ? null : new PlanetSurfaceSampler(planet), homeTile, seed, settled: true);
            return true;
        }

        /// <param name="settled">A place stands in the middle: the ground is level there and it has its own waterfront.</param>
        /// <param name="middleEast">Metres from the middle of the tile to the middle of the place.</param>
        internal WorldGeoSampler(OverlandMap map, OverlandMapGeographySnapshot geo, PlanetSurfaceSampler surface, GridPosition home, uint seed, bool settled, double middleEast = 0d, double middleNorth = 0d)
        {
            _east = middleEast;
            _north = middleNorth;
            _settled = settled;
            _map = map;
            _geo = geo;
            _surface = surface;
            _homeX = home.X;
            // A town of the newer rules knows how far its houses reach. All of them stand on level ground.
            var facts = settled && map.TryGetTile(home.X, home.Y, out var under) && under.SettlementIds.Count > 0 ? map.FactsOf(under.SettlementIds[0]) : null;
            _flat = Math.Max(FlatRadiusMeters, facts?.Reach ?? 0d);
            _atTheWater = facts != null && facts.Water != 0;
            _homeY = home.Y;
            _seed = seed == 0u ? 1u : seed;

            if (_surface != null)
            {
                LandAt(home.X + 0.5d, home.Y + 0.5d, 0d, out double land, out _);
                _homeElev = land;
                double homeWater = 0d;
                if (settled)
                {
                    SurfaceAt(home.X + 0.5d, home.Y + 0.5d, out _homeElev, out homeWater);
                    _shift = _homeElev - land;
                }
                else
                {
                    SeaLevelMeters = (_surface.SeaLevel - _homeElev) * HeightScaleMeters;
                    return;
                }
                // A settlement is built ABOVE its waterline: lakeside/low-coastal home cells can blend to a
                // ground level at or below the local water, which would spawn the town pad UNDER its own
                // water plane. Raise the reference so the pad keeps ~2.5m of freeboard — the waterline then
                // sits just below town level, exactly how a real port reads.
                double freeboard = 2.5d / HeightScaleMeters;
                double lift = (homeWater + freeboard) - _homeElev;
                // Hoist the pad only for GENUINE waterside towns: an IDW blend near a mountain lake can claim
                // a water level hundreds of metres above the actual ground, and hoisting the whole town to
                // that phantom line sank the real sea ~400m underground (water sheets at local y=-262 in the
                // self-playtest log). A riparian lift is a few metres at most.
                if (lift > 0d && lift <= 12d / HeightScaleMeters)
                {
                    _homeElev = homeWater + freeboard; // genuine waterside town: lift the pad a hair above
                }
                else if (lift > 12d / HeightScaleMeters)
                {
                    // PHANTOM water: the blend claims a lake level far above the actual ground. Hoisting to
                    // it sank the sea ~400m underground; NOT hoisting floods the plaza. Suppress local water
                    // above sea instead — the town stays playable, the phantom lake reads as a dry basin.
                    _suppressHighLocalWater = true;
                    double seaFloor = _surface.SeaLevel + freeboard;
                    if (_homeElev < seaFloor) _homeElev = seaFloor; // the pad still keeps freeboard over TRUE sea
                    Diagnostics.EmberLog.For("GeoSampler").Warn(
                        $"phantom home water +{lift * HeightScaleMeters:0}m above ground — suppressing local water above sea level");
                }
                SeaLevelMeters = (_surface.SeaLevel - _homeElev) * HeightScaleMeters;

                // Port/lakeside settlements realize their OWN shore (Daggerfall: the location includes its
                // waterfront). When the planet says water is within ~3 tiles, remember the bearing so
                // Sample() can ramp the terrain down to a real walkable waterline past the town pad.
                double homeLat = (Math.PI / 2d) - (((home.Y + 0.5d) / map.Height) * Math.PI);
                double homeLon = (((home.X + 0.5d) / map.Width) * 2d * Math.PI) - Math.PI;
                if (_surface.TryFindShore(homeLat, homeLon, out double east, out double north, out double shoreWater)
                    && (shoreWater - _homeElev) * HeightScaleMeters > -60d)
                {
                    // The vertical reachability gate: a plateau town 400m above the sea has "water nearby" on
                    // the sphere but no walkable shore — claiming one carved a crater to the heightmap floor
                    // and spawned water sheets underground (local y=-262 in the self-playtest log).
                    _hasShore = true;
                    _shoreDirX = east;  // +X = east
                    _shoreDirZ = north; // +Z = north (WorldSpaceProjection: tileY shrinks northward)
                    _shoreWaterY = (shoreWater - _homeElev) * HeightScaleMeters;

                    // R2 RECONCILIATION (the pale-field endgame): when the SHORE waterline sits
                    // ABOVE the pad (+10.9m in the live log), the sampler painted seabed the
                    // presentation's no-basin cap (8m) refused to flood — pale sand, no sea, on
                    // every frame. A port is built ABOVE its waterline: hoist the pad over the
                    // SHORE water too (same freeboard contract as the home-cell hoist), so shore
                    // water renders below town level like every real harbour.
                    double shoreFreeboard = 2.5d / HeightScaleMeters;
                    if (shoreWater + shoreFreeboard > _homeElev)
                    {
                        _homeElev = shoreWater + shoreFreeboard;
                        SeaLevelMeters = (_surface.SeaLevel - _homeElev) * HeightScaleMeters;
                        _shoreWaterY = (shoreWater - _homeElev) * HeightScaleMeters; // now ~-2.5m
                        Diagnostics.EmberLog.For("GeoSampler").Warn(
                            $"pad hoisted above SHORE waterline (shore was above home) — shore now {_shoreWaterY:0.0}m rel.");
                    }
                }
            }
            else
            {
                _homeElev = Bicubic(home.X + 0.5d, home.Y + 0.5d);
                SeaLevelMeters = (ComputeSeaReference(geo) - _homeElev) * HeightScaleMeters;
            }
        }

        public GeoSample Sample(double worldXMeters, double worldZMeters)
        {
            double tx = WorldSpaceProjection.TileFracX(_homeX, worldXMeters + _east);
            double ty = WorldSpaceProjection.TileFracY(_homeY, worldZMeters + _north);

            double dist = Math.Sqrt((worldXMeters * worldXMeters) + (worldZMeters * worldZMeters));
            double own = _settled ? 1d - SmoothStep(Clamp01((dist - OwnGroundMeters) / (OpenLandMeters - OwnGroundMeters))) : 0d;
            double meters, waterY;
            if (_surface != null)
            {
                LandAt(tx, ty, own, out double elev, out double water);
                elev += _shift * own;
                meters = (elev - _homeElev) * HeightScaleMeters;
                waterY = (water - _homeElev) * HeightScaleMeters;
            }
            else
            {
                meters = (Bicubic(tx, ty) - _homeElev) * HeightScaleMeters;
                waterY = SeaLevelMeters;
            }

            // Detail noise fades on the settlement pad and damps near the water line so beaches stay
            // readable; the whole field then blends to home ground (0) inside the pad.
            double settleBlend = _settled ? SmoothRamp(dist) : 1d;
            double border = (WorldSpaceProjection.MetersPerTile / 2d) - Math.Max(Math.Abs(worldXMeters + _east), Math.Abs(worldZMeters + _north));
            double coastDamp = Math.Max(0.25d, Clamp01(Math.Abs(meters - (_surface != null ? SeaLevelMeters : waterY)) / 10d)); // the sea's, a lake's begins at a line
            meters += DetailNoise(worldXMeters, worldZMeters) * DetailAmpMeters * settleBlend * coastDamp * SmoothStep(Clamp01(border / BorderMeters));
            meters *= settleBlend;

            // Local shore realization: past the town pad, in the direction of the nearest planet water tile,
            // the ground ramps down to a seabed below the local waterline — real walkable water in sight of
            // the plaza. The global map truth is untouched; this only fires when the planet says water is near.
            if (_hasShore)
            {
                double along = (worldXMeters * _shoreDirX) + (worldZMeters * _shoreDirZ);
                double w = Clamp01((along - ShoreStart) / ShoreRamp);
                w = w * w * (3d - (2d * w)) * own;
                if (w > 0d)
                {
                    meters = Lerp(meters, _shoreWaterY - ShoreDepthMeters, w);
                    if (_shoreWaterY > waterY) waterY = _shoreWaterY;
                }
            }

            if (_suppressHighLocalWater && waterY > SeaLevelMeters)
                waterY = SeaLevelMeters; // phantom-water world: only true sea level counts locally

            // R2 FIX (tile-general phantom clamp): the home-cell-only suppression missed IDW
            // blends that claim a lake a FEW tiles out (+10.9m above home in the live log) —
            // presentation skipped the sheet (no basin), the sampler still painted SEABED
            // sand under it: the pale field. A hoisted pad guarantees no basin wall inside
            // the local realization, so ANY water claim above home+4m is a blend artifact —
            // collapse it to true sea level and the zone reads as dry grassland.
            // ...EXCEPT the sanctioned shore-water lift: coastal towns get deliberately
            // reachable water (walkable-shore contract, test-pinned). The clamp only kills
            // claims ABOVE both the +4m sanity line and the designed shore level.
            if (waterY > System.Math.Max(4d, double.IsNaN(_shoreWaterY) ? double.NegativeInfinity : _shoreWaterY))
                waterY = SeaLevelMeters;

            return On(meters, waterY);
        }

        /// <summary>What stands or lies at that height over that water.</summary>
        internal static GeoSample On(double meters, double waterY)
        {
            double aboveWater = meters - waterY;
            // R2 ROOT CAUSE (unified theory of the pale field): 'below water => sand=1' painted
            // 100% pale sand across ENTIRE below-sea-level inland basins whose water planes the
            // no-water-above-home guard culls — the mint wash six render-side acquittals could
            // not touch, because it was ALBEDO all along. A beach is the +/-band AROUND the
            // waterline; deep-below-sea dry land is just land.
// Test-pinned semantics: below the waterline is SEABED and seabed reads as sand.
            // (The R2 pale-field is NOT a sand bug — see roadmap: the sampler calls the town
            // surroundings SEA, but no water plane renders there. The missing SEA is the bug.)
            double sand = aboveWater <= 0d ? 1d : Clamp01(1d - (aboveWater / BeachBandMeters));
            return new GeoSample(meters, aboveWater < 0d, sand, waterY);
        }

        /// <summary>Dominant biome for the overland tile under the given world position (water → Coast).</summary>
        public BiomeKind BiomeAt(double worldXMeters, double worldZMeters)
        {
            int tx = (int)Math.Floor(WorldSpaceProjection.TileFracX(_homeX, worldXMeters));
            int ty = (int)Math.Floor(WorldSpaceProjection.TileFracY(_homeY, worldZMeters));
            if (!_geo.IsLand(tx, ty)) return BiomeKind.Coast;
            return _map.TryGetTile(WrapX(tx), ClampY(ty), out var tile) ? tile.Biome : BiomeKind.Plains;
        }

        // Tile-fraction → equirect lat/lon, IDENTICAL to the atlas/projection convention (row 0 = north,
        // lon -π at x=0), then the planet surface blend. One projection, one truth.
        private void SurfaceAt(double tileFracX, double tileFracY, out double elevation, out double waterLevel)
        {
            var (lat, lon) = OnTheGlobe(tileFracX, tileFracY);
            _surface.Sample(lat, lon, out elevation, out waterLevel);
        }

        private void LandAt(double tileFracX, double tileFracY, double rivers, out double elevation, out double waterLevel)
        {
            var (lat, lon) = OnTheGlobe(tileFracX, tileFracY);
            _surface.SampleLand(lat, lon, rivers, out elevation, out waterLevel);
        }

        private (double Lat, double Lon) OnTheGlobe(double tileFracX, double tileFracY)
            => ((Math.PI / 2d) - ((tileFracY / _map.Height) * Math.PI), ((tileFracX / _map.Width) * 2d * Math.PI) - Math.PI);

        // Sea reference for LEGACY worlds is data-driven (midpoint between the highest water tile and the
        // lowest land tile); planet worlds use the planet's own SeaLevelThreshold instead.
        private static double ComputeSeaReference(OverlandMapGeographySnapshot geo)
        {
            double maxWater = double.NegativeInfinity, minLand = double.PositiveInfinity;
            for (int y = 0; y < geo.Height; y++)
            {
                for (int x = 0; x < geo.Width; x++)
                {
                    double e = geo.Elevation(x, y);
                    if (geo.IsLand(x, y)) { if (e < minLand) minLand = e; }
                    else if (e > maxWater) maxWater = e;
                }
            }

            if (double.IsNegativeInfinity(maxWater)) return minLand - 0.02d; // all-land world: sea below everything
            if (double.IsPositiveInfinity(minLand)) return maxWater + 0.02d;
            return (maxWater + minLand) * 0.5d;
        }

        // Catmull-Rom bicubic over the geography grid; samples live at tile centres, snapshot wraps X / clamps Y.
        private double Bicubic(double tileFracX, double tileFracY)
        {
            double u = tileFracX - 0.5d, v = tileFracY - 0.5d;
            int x0 = (int)Math.Floor(u), y0 = (int)Math.Floor(v);
            double fx = u - x0, fy = v - y0;

            double r0 = Row(x0, y0 - 1, fx);
            double r1 = Row(x0, y0, fx);
            double r2 = Row(x0, y0 + 1, fx);
            double r3 = Row(x0, y0 + 2, fx);
            return CatmullRom(r0, r1, r2, r3, fy);
        }

        private double Row(int x0, int y, double fx)
            => CatmullRom(_geo.Elevation(x0 - 1, y), _geo.Elevation(x0, y), _geo.Elevation(x0 + 1, y), _geo.Elevation(x0 + 2, y), fx);

        private double DetailNoise(double x, double z)
            => (ValueNoise(x / 190d, z / 190d, _seed) * 0.7d) + (ValueNoise(x / 47d, z / 47d, _seed ^ 0x9E37u) * 0.3d);

        private static double ValueNoise(double x, double z, uint seed)
        {
            int xi = (int)Math.Floor(x), zi = (int)Math.Floor(z);
            double fx = SmoothStep(x - xi), fz = SmoothStep(z - zi);
            double a = Hash01(xi, zi, seed), b = Hash01(xi + 1, zi, seed);
            double c = Hash01(xi, zi + 1, seed), d = Hash01(xi + 1, zi + 1, seed);
            return (Lerp(Lerp(a, b, fx), Lerp(c, d, fx), fz) * 2d) - 1d;
        }

        private static double Hash01(int x, int z, uint seed)
        {
            unchecked
            {
                uint h = seed;
                h ^= (uint)x * 0x9E3779B1u; h = (h ^ (h >> 15)) * 0x85EBCA6Bu;
                h ^= (uint)z * 0xC2B2AE35u; h = (h ^ (h >> 13)) * 0x27D4EB2Fu;
                h ^= h >> 16;
                return h / 4294967296d;
            }
        }

        private double SmoothRamp(double dist)
        {
            double t = Clamp01((dist - _flat) / FlattenRampMeters);
            return t * t * (3d - (2d * t));
        }

        private static double CatmullRom(double p0, double p1, double p2, double p3, double t)
            => p1 + (0.5d * t * (p2 - p0 + (t * ((2d * p0) - (5d * p1) + (4d * p2) - p3 + (t * ((3d * (p1 - p2)) + p3 - p0))))));

        private static double SmoothStep(double t) => t * t * (3d - (2d * t));
        private static double Lerp(double a, double b, double t) => a + ((b - a) * t);
        private static double Clamp01(double v) => v < 0d ? 0d : (v > 1d ? 1d : v);

        private int WrapX(int x)
        {
            int w = _map.Width;
            int r = x % w;
            return r < 0 ? r + w : r;
        }

        private int ClampY(int y) => y < 0 ? 0 : (y >= _map.Height ? _map.Height - 1 : y);
    }
}
