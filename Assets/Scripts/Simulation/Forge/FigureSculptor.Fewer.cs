using System;
using System.Collections.Generic;
using System.Numerics;

namespace EmberCrpg.Simulation.Forge
{
    /// <summary>
    /// Fewer faces for the same shape. Two neighbouring corners become one where that moves the skin the least, measured by how far the new
    /// corner lies from all the planes that met there (Garland and Heckbert). Whole rounds of collapses that do not touch each other are
    /// done at once, so there is nothing to keep in order meanwhile.
    /// </summary>
    public static partial class FigureSculptor
    {
        private struct Planes // the sum of the squared distances to some planes, by area
        {
            private double _xx, _xy, _xz, _xd, _yy, _yz, _yd, _zz, _zd, _dd;

            public static Planes Of(Vector3 a, Vector3 b, Vector3 c)
            {
                var way = Vector3.Cross(b - a, c - a);
                float area = way.Length();
                if (area < 1e-14f) return default;
                way /= area;
                double x = way.X, y = way.Y, z = way.Z, d = -Vector3.Dot(way, a);
                return new Planes { _xx = area * x * x, _xy = area * x * y, _xz = area * x * z, _xd = area * x * d, _yy = area * y * y, _yz = area * y * z, _yd = area * y * d, _zz = area * z * z, _zd = area * z * d, _dd = area * d * d };
            }

            public static Planes operator +(Planes a, Planes b) => new Planes
            {
                _xx = a._xx + b._xx, _xy = a._xy + b._xy, _xz = a._xz + b._xz, _xd = a._xd + b._xd, _yy = a._yy + b._yy, _yz = a._yz + b._yz, _yd = a._yd + b._yd, _zz = a._zz + b._zz, _zd = a._zd + b._zd, _dd = a._dd + b._dd,
            };

            public double Off(Vector3 at)
            {
                double x = at.X, y = at.Y, z = at.Z;
                return _xx * x * x + _yy * y * y + _zz * z * z + 2.0 * (_xy * x * y + _xz * x * z + _yz * y * z + _xd * x + _yd * y + _zd * z) + _dd;
            }

            /// <summary>The spot that is nearest to all of them, or false where they leave it open.</summary>
            public bool Nearest(out Vector3 at)
            {
                double a = _yy * _zz - _yz * _yz, b = _xz * _yz - _xy * _zz, c = _xy * _yz - _xz * _yy, all = _xx * a + _xy * b + _xz * c, size = _xx + _yy + _zz;
                at = default;
                if (Math.Abs(all) < 1e-4 * size * size * size) return false;
                double e = _xx * _zz - _xz * _xz, f = _xy * _xz - _xx * _yz, g = _xx * _yy - _xy * _xy;
                at = new Vector3((float)(-(a * _xd + b * _yd + c * _zd) / all), (float)(-(b * _xd + e * _yd + f * _zd) / all), (float)(-(c * _xd + f * _yd + g * _zd) / all));
                return true;
            }
        }

        /// <param name="matters">How much a corner matters where it is. More of them stay where that is more than one.</param>
        private static void Thin(List<Vector3> corners, List<int> faces, int most, Func<Vector3, float> matters)
        {
            var planes = new Planes[corners.Count];
            for (int i = 0; i < faces.Count; i += 3)
            {
                var plane = Planes.Of(corners[faces[i]], corners[faces[i + 1]], corners[faces[i + 2]]);
                for (int k = 0; k < 3; k++) planes[faces[i + k]] += plane;
            }
            var weight = new float[corners.Count];
            for (int i = 0; i < weight.Length; i++) weight[i] = matters(corners[i]);
            for (int round = 0; round < 60 && faces.Count > most * 3; round++)
            {
                var (first, of) = FacesOfEachCorner(corners.Count, faces);
                var edges = new List<(int A, int B)>();
                for (int i = 0; i < faces.Count; i++)
                {
                    int a = faces[i], b = faces[i % 3 == 2 ? i - 2 : i + 1];
                    if (a < b) edges.Add((a, b)); // the skin is closed, so the other face has it the other way round
                }
                var price = new double[edges.Count];
                var spot = new Vector3[edges.Count];
                var order = new int[edges.Count];
                for (int i = 0; i < order.Length; i++)
                {
                    var (a, b) = edges[i];
                    var both = planes[a] + planes[b];
                    Vector3 one = corners[a], other = corners[b], middle = (one + other) / 2f, best = middle;
                    if (!both.Nearest(out var near) || Vector3.DistanceSquared(near, middle) > Vector3.DistanceSquared(one, other)) near = middle;
                    foreach (var way in new[] { near, one, other }) if (both.Off(way) < both.Off(best)) best = way;
                    // Long edges cost a little even where all is flat, or thin slivers remain.
                    (price[i], spot[i], order[i]) = ((Math.Max(0.0, both.Off(best)) + 1e-9 * Vector3.DistanceSquared(one, other)) * Math.Max(weight[a], weight[b]), best, i);
                }
                Array.Sort(price, order);

                var busy = new bool[corners.Count];
                var seen = new int[corners.Count];
                var gone = new bool[faces.Count / 3];
                int left = faces.Count / 3;
                // Not the dear half of them: something cheaper may be there in the next round.
                for (int i = 0; i < order.Length * 0.35f && left > most; i++)
                {
                    var (a, b) = edges[order[i]];
                    if (busy[a] || busy[b] || !MayJoin(corners, faces, first, of, a, b, spot[order[i]], busy, seen, i + 1)) continue;
                    for (int side = 0; side < 2; side++)
                    {
                        int corner = side == 0 ? a : b;
                        for (int k = first[corner]; k < first[corner + 1]; k++)
                            for (int v = 0; v < 3; v++) busy[faces[of[k] * 3 + v]] = true;
                    }
                    for (int k = first[b]; k < first[b + 1]; k++)
                    {
                        int face = of[k] * 3;
                        bool with = faces[face] == a || faces[face + 1] == a || faces[face + 2] == a;
                        if (with) (gone[of[k]], left) = (true, left - 1);
                        else for (int v = 0; v < 3; v++) if (faces[face + v] == b) faces[face + v] = a;
                    }
                    (corners[a], planes[a], weight[a]) = (spot[order[i]], planes[a] + planes[b], Math.Max(weight[a], weight[b]));
                }
                int kept = 0;
                for (int face = 0; face < gone.Length; face++)
                {
                    if (gone[face]) continue;
                    for (int v = 0; v < 3; v++) faces[kept + v] = faces[face * 3 + v];
                    kept += 3;
                }
                if (kept == faces.Count) break;
                faces.RemoveRange(kept, faces.Count - kept);
            }
            Compact(corners, faces);
        }

        private static (int[] First, int[] Of) FacesOfEachCorner(int corners, List<int> faces)
        {
            var first = new int[corners + 1];
            foreach (int corner in faces) first[corner + 1]++;
            for (int i = 0; i < corners; i++) first[i + 1] += first[i];
            var next = (int[])first.Clone();
            var of = new int[faces.Count];
            for (int i = 0; i < faces.Count; i++) of[next[faces[i]]++] = i / 3;
            return (first, of);
        }

        // Only where the skin is not pinched by it, which is where they have exactly two neighbours in common, and where no other face would turn over.
        private static bool MayJoin(List<Vector3> corners, List<int> faces, int[] first, int[] of, int a, int b, Vector3 to, bool[] busy, int[] seen, int stamp)
        {
            int common = 0;
            for (int side = 0; side < 2; side++)
            {
                int here = side == 0 ? a : b, there = side == 0 ? b : a;
                for (int k = first[here]; k < first[here + 1]; k++)
                {
                    int face = of[k] * 3, x = faces[face], y = faces[face + 1], z = faces[face + 2];
                    if (busy[x] || busy[y] || busy[z]) return false;
                    for (int v = 0; v < 3; v++)
                    {
                        int near = faces[face + v];
                        if (near == a || near == b) continue;
                        if (side == 0) seen[near] = stamp;
                        else if (seen[near] == stamp) (common, seen[near]) = (common + 1, -1);
                    }
                    if (x == there || y == there || z == there) continue;
                    Vector3 p = corners[x], q = corners[y], r = corners[z], before = Vector3.Cross(q - p, r - p);
                    if (x == here) p = to;
                    else if (y == here) q = to;
                    else r = to;
                    var after = Vector3.Cross(q - p, r - p);
                    if (Vector3.Dot(before, after) < 0.25f * before.Length() * after.Length()) return false;
                }
            }
            return common == 2;
        }

        private static void Compact(List<Vector3> corners, List<int> faces)
        {
            var now = new int[corners.Count];
            Array.Fill(now, -1);
            var kept = new List<Vector3>();
            for (int i = 0; i < faces.Count; i++)
            {
                if (now[faces[i]] < 0)
                {
                    now[faces[i]] = kept.Count;
                    kept.Add(corners[faces[i]]);
                }
                faces[i] = now[faces[i]];
            }
            corners.Clear();
            corners.AddRange(kept);
        }
    }
}
