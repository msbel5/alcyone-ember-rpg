using System;
using System.Collections.Generic;
using EmberCrpg.Simulation.Worldgen.Planet;

namespace EmberCrpg.Simulation.WorldDirector
{
    /// <summary>
    /// Continuous surface sampler over the planet icosphere: latitude-band-accelerated nearest-tile lookup
    /// (same recipe as PlanetImageSampler) + inverse-distance blend over the tile and its neighbours, so
    /// elevation and water vary smoothly between ~28km planet tiles. This is what gives the 3D terrain TRUE
    /// coastlines and lakes from the same planet data the map renders, instead of the flattened 128x64
    /// raster. Engine-free and deterministic.
    /// </summary>
    internal sealed class PlanetSurfaceSampler
    {
        private readonly PlanetField _field;
        private readonly List<int>[] _bands;
        private readonly double _bandSize;
        private readonly double _reach; // how far a tile of the planet shapes the land round it

        public PlanetSurfaceSampler(PlanetField field)
        {
            _field = field ?? throw new ArgumentNullException(nameof(field));
            int bandCount = Math.Max(8, (int)Math.Round(Math.Sqrt(field.Grid.Count)));
            _bandSize = Math.PI / bandCount;
            _bands = new List<int>[bandCount];
            for (int i = 0; i < bandCount; i++) _bands[i] = new List<int>();
            for (int t = 0; t < field.Grid.Count; t++)
            {
                var p = field.Grid.TileAt(t).Position;
                _bands[BandOf(Math.Asin(Clamp1(p.Y)))].Add(t);
            }
            _reach = double.MaxValue;
            for (int t = 0; t < field.Grid.Count; t++)
                foreach (int next in field.Grid.TileAt(t).Neighbors) _reach = Math.Min(_reach, Math.Sqrt(Away(next, field.Grid.TileAt(t).Position.X, field.Grid.TileAt(t).Position.Y, field.Grid.TileAt(t).Position.Z)));
        }

        private double Away(int tile, double x, double y, double z)
        {
            var p = _field.Grid.TileAt(tile).Position;
            return ((p.X - x) * (p.X - x)) + ((p.Y - y) * (p.Y - y)) + ((p.Z - z) * (p.Z - z));
        }

        /// <summary>
        /// The land one can walk on, without a seam. A tile shapes it only as far as the nearest other tile lies, and by
        /// there its weight has run out. (The blend below changes its members where the nearest tile changes, which leaves
        /// a cliff of up to 80 m on that line. A place still takes the height of its own ground from it, as ever.)
        /// A lake fills the middle of its tile, below everything round it, so its shore is where the bed comes up.
        /// </summary>
        /// <param name="rivers">How much of a river's bed is cut here, 0 for none.
        /// shortcut: a river fills its whole tile of the planet, 28 km, so it is only drawn near towns. Give it a course
        /// of its own before it is drawn in open land.</param>
        public void SampleLand(double lat, double lon, double rivers, out double elevation, out double waterLevel)
        {
            double cosLat = Math.Cos(lat);
            double x = cosLat * Math.Cos(lon), y = Math.Sin(lat), z = cosLat * Math.Sin(lon);
            int nearest = NearestTile(x, y, z, lat);
            var data = _field.TileAt(nearest);
            double first = Away(nearest, x, y, z), second = double.MaxValue, lowest = data.Elevation;
            double weights = 0d, sum = 0d;
            Weigh(first, data.Elevation);
            foreach (int next in _field.Grid.TileAt(nearest).Neighbors)
            {
                double away = Away(next, x, y, z), height = _field.TileAt(next).Elevation;
                second = Math.Min(second, away);
                lowest = Math.Min(lowest, height);
                Weigh(away, height);
            }
            elevation = weights > 0d ? sum / weights : data.Elevation;
            waterLevel = SeaLevel;
            double inside = Smooth((Math.Sqrt(second) - Math.Sqrt(first)) / (0.45d * _reach)); // 0 on the line to the next tile
            if (data.IsLake)
            {
                double level = lowest - (1d / 600d);
                waterLevel = Math.Max(waterLevel, level);
                elevation += (Math.Min(elevation, level - (6d / 600d)) - elevation) * inside;
            }
            else if (data.IsRiver && rivers > 0d)
            {
                waterLevel = Math.Max(waterLevel, data.Elevation);
                elevation += (Math.Min(elevation, waterLevel - (3d / 600d)) - elevation) * inside * rivers; // 3 m below the waterline
            }

            void Weigh(double away, double height)
            {
                double left = 1d - (away / (_reach * _reach));
                if (left <= 0d) return;
                double w = left * left / (away + 1e-12d);
                weights += w;
                sum += w * height;
            }
        }

        private static double Smooth(double t)
        {
            t = t < 0d ? 0d : t > 1d ? 1d : t;
            return t * t * (3d - (2d * t));
        }

        /// <summary>The planet's own sea level (normalized elevation units) — the single water truth.</summary>
        public double SeaLevel => _field.Parameters.SeaLevelThreshold;

        /// <summary>
        /// Blended surface at lat/lon: ground elevation plus the LOCAL water level (sea everywhere; raised to
        /// the lake surface when the nearest tile is a lake). All values in planet-normalized elevation units.
        /// </summary>
        public void Sample(double lat, double lon, out double elevation, out double waterLevel)
        {
            double cosLat = Math.Cos(lat);
            double x = cosLat * Math.Cos(lon), y = Math.Sin(lat), z = cosLat * Math.Sin(lon);

            int nearest = NearestTile(x, y, z, lat);
            var centerTile = _field.Grid.TileAt(nearest);

            double wSum = 0d, eSum = 0d, lakeLevel = double.NaN;
            BlendTile(nearest, x, y, z, ref wSum, ref eSum, ref lakeLevel);
            var neighbors = centerTile.Neighbors;
            for (int i = 0; i < neighbors.Count; i++)
                BlendTile(neighbors[i], x, y, z, ref wSum, ref eSum, ref lakeLevel);

            elevation = wSum > 0d ? eSum / wSum : _field.TileAt(nearest).Elevation;
            waterLevel = SeaLevel;
            var nearestData = _field.TileAt(nearest);
            if (nearestData.IsLake && !double.IsNaN(lakeLevel))
                waterLevel = Math.Max(waterLevel, lakeLevel);
            // Rivers v2 — a CHANNEL, not a flooded plain: the river tile's surface is the water level, and
            // the ground under it is pressed a couple of metres BELOW that line, so the water sheet reads as
            // a river bed cut into the terrain with dry banks where neighbouring land tiles take over the
            // blend. (True meander carving from per-tile Flow vectors stays future work.)
            if (nearestData.IsRiver)
            {
                waterLevel = Math.Max(waterLevel, nearestData.Elevation);
                double channelBed = waterLevel - (3.0d / 600.0d); // ~3m below the waterline in planet units
                if (elevation > channelBed)
                    elevation = channelBed;
            }
        }

        private void BlendTile(int tileId, double x, double y, double z, ref double wSum, ref double eSum, ref double lakeLevel)
        {
            var p = _field.Grid.TileAt(tileId).Position;
            double dx = p.X - x, dy = p.Y - y, dz = p.Z - z;
            double w = 1d / (((dx * dx) + (dy * dy) + (dz * dz)) + 1e-12d);
            var data = _field.TileAt(tileId);
            wSum += w;
            eSum += w * data.Elevation;
            if (data.IsLake)
                lakeLevel = double.IsNaN(lakeLevel) ? data.Elevation : Math.Max(lakeLevel, data.Elevation);
        }

        private int _lastNearest = -1;

        // Greedy walk over the icosphere adjacency graph: from the previous result (terrain rasters scan
        // coherently, so it is usually 0-2 hops away) climb to the neighbour with the highest dot product
        // until no neighbour improves. On a convex sphere this converges to the TRUE nearest tile, so the
        // result is deterministic and independent of the start point; the band index only seeds cold starts.
        private int NearestTile(double x, double y, double z, double lat)
        {
            int current = _lastNearest >= 0 ? _lastNearest : BandSeed(lat);
            double currentDot = Dot(current, x, y, z);
            while (true)
            {
                var neighbors = _field.Grid.TileAt(current).Neighbors;
                int best = current;
                double bestDot = currentDot;
                for (int i = 0; i < neighbors.Count; i++)
                {
                    double d = Dot(neighbors[i], x, y, z);
                    if (d > bestDot) { bestDot = d; best = neighbors[i]; }
                }
                if (best == current) break;
                current = best;
                currentDot = bestDot;
            }
            _lastNearest = current;
            return current;
        }

        /// <summary>
        /// Finds the nearest WATER tile (ocean !IsLand, or lake) within 3 rings of the tile under lat/lon and
        /// returns the unit bearing toward it (local east/north) plus its water level — what a port or
        /// lakeside settlement needs to realize its OWN shore locally (the Daggerfall location-includes-shore
        /// pattern). False when the location is genuinely inland.
        /// </summary>
        public bool TryFindShore(double lat, double lon, out double bearingEast, out double bearingNorth, out double waterLevel)
        {
            bearingEast = 0d;
            bearingNorth = 0d;
            waterLevel = SeaLevel;
            double cosLat = Math.Cos(lat);
            double x = cosLat * Math.Cos(lon), y = Math.Sin(lat), z = cosLat * Math.Sin(lon);
            int home = NearestTile(x, y, z, lat);

            var visited = new HashSet<int> { home };
            var frontier = new List<int> { home };
            int bestWater = -1;
            double bestDot = double.NegativeInfinity;
            for (int ring = 0; ring < 3; ring++)
            {
                var next = new List<int>();
                for (int f = 0; f < frontier.Count; f++)
                {
                    var nbs = _field.Grid.TileAt(frontier[f]).Neighbors;
                    for (int i = 0; i < nbs.Count; i++)
                    {
                        int t = nbs[i];
                        if (!visited.Add(t)) continue;
                        next.Add(t);
                        var data = _field.TileAt(t);
                        if (data.IsLand && !data.IsLake) continue;
                        double d = Dot(t, x, y, z);
                        if (d > bestDot) { bestDot = d; bestWater = t; }
                    }
                }
                if (bestWater >= 0) break; // the closest ring with water wins
                frontier = next;
            }

            if (bestWater < 0) return false;

            var p = _field.Grid.TileAt(bestWater).Position;
            double wLat = Math.Asin(Clamp1(p.Y));
            double wLon = Math.Atan2(p.Z, p.X);
            double dLon = wLon - lon;
            if (dLon > Math.PI) dLon -= 2d * Math.PI;
            if (dLon < -Math.PI) dLon += 2d * Math.PI;
            double east = dLon * cosLat, north = wLat - lat;
            double len = Math.Sqrt((east * east) + (north * north));
            if (len < 1e-12d) return false;
            bearingEast = east / len;
            bearingNorth = north / len;

            var waterData = _field.TileAt(bestWater);
            waterLevel = waterData.IsLake ? Math.Max(SeaLevel, waterData.Elevation) : SeaLevel;
            return true;
        }

        private double Dot(int tileId, double x, double y, double z)
        {
            var p = _field.Grid.TileAt(tileId).Position;
            return (p.X * x) + (p.Y * y) + (p.Z * z);
        }

        private int BandSeed(double lat)
        {
            var band = _bands[BandOf(lat)];
            return band.Count > 0 ? band[0] : 0;
        }

        private int BandOf(double lat)
        {
            int band = (int)(((Math.PI / 2d) - lat) / _bandSize);
            return band < 0 ? 0 : (band >= _bands.Length ? _bands.Length - 1 : band);
        }

        private static double Clamp1(double v) => v < -1d ? -1d : (v > 1d ? 1d : v);
    }
}
