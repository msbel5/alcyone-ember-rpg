using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace EmberCrpg.Simulation.Forge
{
    /// <summary>
    /// What a body wears. On the left half of its cloth is its picture, as it was painted. On the right are its back and, below that,
    /// its two sides: they were never painted, so they take the colours the model sees there, and the folds the picture has in front of them.
    /// </summary>
    public static partial class FigureSculptor
    {
        private const int Size = Sculpture.Size, Half = Size / 2, Seam = 6;
        private const int Front = 0, Back = 1, Left = 2, Right = 3; // as whoever looks at the picture has them
        private static readonly Vector3 Grey = new Vector3(0.299f, 0.587f, 0.114f);

        private static void Dress(Work work, IFigureShape shape, Sculpture body)
        {
            var piece = PieceOfEachFace(work);
            Vector3 low = work.Upright.Aggregate(Vector3.Min), high = work.Upright.Aggregate(Vector3.Max);
            Vector2 from = work.Low * work.Side, large = (work.High - work.Low) * work.Side;
            float painted = Math.Min((Size - 2f * Seam) / large.Y, (Half - 2f * Seam) / large.X); // dots of the cloth for each of the picture
            float back = Math.Min(Half - 2f * Seam, (Half - 2f * Seam) / (high.Y - low.Y)), side = Math.Min(Half - 2f * Seam, (Half / 2f - 2f * Seam) / (high.X - low.X));
            Vector2 Lies(int on, int corner)
            {
                var at = work.Upright[corner];
                if (on == Front) return new Vector2(Seam) + (work.Seen[corner] * work.Side - from) * painted;
                if (on == Back) return new Vector2(Half + Seam + (high.Y - at.Y) * back, Size - Seam - (1f - at.Z) * back);
                float down = Half - Seam - (1f - at.Z) * side;
                return on == Right ? new Vector2(Half + Seam + (high.X - at.X) * side, down) : new Vector2(Half * 1.5f + Seam + (at.X - low.X) * side, down);
            }

            // A corner is there once for each piece of the cloth it belongs to.
            var known = new Dictionary<(int, int), int>();
            var corners = new List<int>();
            var flat = new List<Vector2>();
            body.Faces = new int[work.Faces.Count];
            for (int i = 0; i < work.Faces.Count; i++)
            {
                var key = (piece[i / 3], work.Faces[i]);
                if (!known.TryGetValue(key, out int index))
                {
                    known.Add(key, index = corners.Count);
                    corners.Add(key.Item2);
                    flat.Add(Lies(key.Item1, key.Item2));
                }
                body.Faces[i - i % 3 + (3 - i % 3) % 3] = index; // seen in a mirror, so the other way round
            }
            work.Corners = corners;
            body.Points = corners.Select(corner => work.Out(work.Upright[corner])).ToArray();
            body.Normals = corners.Select(corner => work.Out(work.Normals[corner])).ToArray();
            body.Flat = flat.Select(spot => spot / Size).ToArray();

            var cloth = new Vector3[Size * Size];
            var paint = Paint(work);
            for (int y = 0; y < Size; y++) for (int x = 0; x < Half; x++) cloth[y * Size + x] = Between(paint, work.Side, (new Vector2(x + 0.5f, y + 0.5f) - new Vector2(Seam)) / painted + from);
            var dyed = Dye(work, shape, piece, flat, body.Faces, cloth, paint);
            Spread(cloth, dyed, Size, 6);
            body.Cloth = new byte[Size * Size * 3];
            for (int i = 0; i < cloth.Length; i++)
                (body.Cloth[i * 3], body.Cloth[i * 3 + 1], body.Cloth[i * 3 + 2]) = ((byte)Math.Clamp(cloth[i].X, 0f, 255f), (byte)Math.Clamp(cloth[i].Y, 0f, 255f), (byte)Math.Clamp(cloth[i].Z, 0f, 255f));
        }

        /// <summary>The corner of the body that lies at one spot of its picture.</summary>
        /// <param name="spot">In dots, from the lower left end of the figure.</param>
        public static int CornerAt(Sculpture body, Vector2 spot, float wide, float high)
        {
            var on = (new Vector2(Seam) + spot * Math.Min((Size - 2f * Seam) / high, (Half - 2f * Seam) / wide)) / Size;
            return Enumerable.Range(0, body.Flat.Length).Where(i => body.Flat[i].X < 0.5f).OrderBy(i => Vector2.DistanceSquared(body.Flat[i], on)).First();
        }

        private static int[] PieceOfEachFace(Work work)
        {
            var piece = new int[work.Faces.Count / 3];
            for (int face = 0; face < piece.Length; face++)
            {
                int a = work.Faces[face * 3], b = work.Faces[face * 3 + 1], c = work.Faces[face * 3 + 2];
                if (work.Painted[a] && work.Painted[b] && work.Painted[c]) continue;
                var way = Vector3.Cross(work.Upright[b] - work.Upright[a], work.Upright[c] - work.Upright[a]);
                way /= way.Length() + 1e-12f;
                // Keep outlines continuous around eyes and hands. One occluded corner
                // must not replace an otherwise visible triangle with the side texture.
                if (way.X > .08f && work.Upright[a].Z > .36f &&
                    (work.Painted[a] ? 1 : 0) + (work.Painted[b] ? 1 : 0) + (work.Painted[c] ? 1 : 0) >= 2 &&
                    Solid(work, (work.Seen[a] + work.Seen[b] + work.Seen[c]) / 3f) > 127) continue;
                piece[face] = MathF.Abs(way.Y) <= Math.Max(-way.X, 0.15f) * 1.1f ? Back : way.Y > 0f ? Right : Left;
            }
            return piece;
        }

        // The colours of the picture, run out over its edge, so that nothing of the paper shows.
        private static Vector3[] Paint(Work work)
        {
            var paint = new Vector3[work.Side * work.Side];
            var known = new bool[paint.Length];
            for (int i = 0; i < paint.Length; i++) (paint[i], known[i]) = (new Vector3(work.Dots[i * 4], work.Dots[i * 4 + 1], work.Dots[i * 4 + 2]), work.Dots[i * 4 + 3] > 200);
            Spread(paint, known, work.Side, 10);
            return paint;
        }

        private static Vector3 Between(Vector3[] dots, int wide, Vector2 at)
        {
            float x = Math.Clamp(at.X - 0.5f, 0f, wide - 1.001f), y = Math.Clamp(at.Y - 0.5f, 0f, wide - 1.001f);
            int left = (int)x, low = (int)y, i = low * wide + left;
            return Vector3.Lerp(Vector3.Lerp(dots[i], dots[i + 1], x - left), Vector3.Lerp(dots[i + wide], dots[i + wide + 1], x - left), y - low);
        }

        // Colours back and sides. Returns which dots of the cloth have a colour now.
        private static bool[] Dye(Work work, IFigureShape shape, int[] piece, List<Vector2> flat, int[] faces, Vector3[] cloth, Vector3[] paint)
        {
            // The model knows its colours only every few centimetres. Calmed over the neighbours, and as bright as the painter had them.
            var colours = shape.Ask(work.At).Colours;
            Vector3 painter = new Vector3(0.02f), seen = new Vector3(0.02f);
            for (int i = 0; i < colours.Length; i++) if (work.Painted[i]) (painter, seen) = (painter + paint[At(work, work.Seen[i])] / 255f, seen + colours[i]);
            var gain = Vector3.Clamp(painter / seen, new Vector3(0.6f), new Vector3(1.6f));
            for (int round = 0; round < 3; round++)
            {
                var around = Around(colours, work.Faces);
                colours = colours.Select((colour, i) => Vector3.Lerp(colour, around[i], 0.86f)).ToArray();
            }
            var folds = Folds(work, paint);

            var dyed = new bool[cloth.Length];
            for (int i = 0; i < dyed.Length; i++) dyed[i] = i % Size < Half;
            var near = new float[cloth.Length];
            Array.Fill(near, -9f);
            for (int face = 0; face < piece.Length; face++)
            {
                if (piece[face] == Front) continue;
                int one = work.Corners[faces[face * 3]], two = work.Corners[faces[face * 3 + 1]], three = work.Corners[faces[face * 3 + 2]];
                T Mix<T>(Func<int, T> of, Func<T, T, T, T> together) => together(of(one), of(two), of(three));
                float Outward(int corner) => piece[face] == Back ? -work.Upright[corner].X : piece[face] == Right ? work.Upright[corner].Y : -work.Upright[corner].Y;
                Cover(flat[faces[face * 3]], flat[faces[face * 3 + 1]], flat[faces[face * 3 + 2]], (dot, share) =>
                {
                    float Of(Func<int, float> what) => Mix(what, (a, b, c) => a * share.X + b * share.Y + c * share.Z);
                    float outward = Of(Outward);
                    if (outward <= near[dot]) return; // something lies over it
                    near[dot] = outward;
                    dyed[dot] = true;
                    int there = At(work, Mix(i => work.Seen[i], (a, b, c) => a * share.X + b * share.Y + c * share.Z));
                    var colour = Mix(i => colours[i] * gain * 255f, (a, b, c) => a * share.X + b * share.Y + c * share.Z);
                    // Up to the neck, or there would be a second face on the back of the head.
                    colour += new Vector3(folds[there] * (1f - Soft(0.76f, 0.82f, Of(i => work.Upright[i].Z))) * Math.Clamp((Vector3.Dot(colour, Grey) + 25f) / 120f, 0.25f, 1f));
                    float own = work.Dots[there * 4 + 3] > 200 ? Soft(0f, 0.18f, Of(i => work.Facing[i])) * Math.Clamp(Of(i => work.Painted[i] ? 1f : 0f), 0f, 1f) : 0f;
                    cloth[dot] = Vector3.Lerp(colour, paint[there], own);
                });
            }
            return dyed;
        }

        // What is darker or lighter in the picture than round about: folds, seams and hair.
        private static float[] Folds(Work work, Vector3[] paint)
        {
            int wide = work.Side, reach = Math.Max(1, (int)(wide * 0.012f));
            var solid = new float[paint.Length];
            var grey = new float[paint.Length];
            for (int i = 0; i < paint.Length; i++) if (work.Dots[i * 4 + 3] > 200) (solid[i], grey[i]) = (1f, Vector3.Dot(paint[i], Grey));
            float[] calm = Blur(Blur(grey, wide, reach), wide, reach), share = Blur(Blur(solid, wide, reach), wide, reach);
            return grey.Select((dot, i) => solid[i] > 0f ? Math.Clamp(dot - calm[i] / Math.Max(share[i], 0.001f), -26f, 26f) * 0.75f : 0f).ToArray();
        }

        private static float[] Blur(float[] dots, int wide, int reach)
        {
            foreach (int step in new[] { 1, wide })
            {
                var into = new float[dots.Length];
                int rows = step == 1 ? wide : 1;
                for (int row = 0; row < wide; row++)
                {
                    int start = row * rows;
                    float sum = 0f;
                    for (int i = -reach; i < wide + reach; i++)
                    {
                        if (i + reach < wide) sum += dots[start + (i + reach) * step];
                        if (i - reach - 1 >= 0) sum -= dots[start + (i - reach - 1) * step];
                        if (i >= 0 && i < wide) into[start + i * step] = sum / (2 * reach + 1);
                    }
                }
                dots = into;
            }
            return dots;
        }

        // Every dot of the cloth a face lies on, a hair over its edge as well, and what share each of its corners has there.
        private static void Cover(Vector2 a, Vector2 b, Vector2 c, Action<int, Vector3> dot)
        {
            Vector2 low = Vector2.Min(a, Vector2.Min(b, c)), high = Vector2.Max(a, Vector2.Max(b, c));
            float all = (b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y);
            if (MathF.Abs(all) < 1e-6f) return;
            for (int y = Math.Max(0, (int)(low.Y - 0.5f)); y <= Math.Min(Size - 1, (int)(high.Y + 0.5f)); y++)
                for (int x = Math.Max(0, (int)(low.X - 0.5f)); x <= Math.Min(Size - 1, (int)(high.X + 0.5f)); x++)
                {
                    float px = x + 0.5f - a.X, py = y + 0.5f - a.Y, two = (px * (c.Y - a.Y) - (c.X - a.X) * py) / all, three = ((b.X - a.X) * py - px * (b.Y - a.Y)) / all;
                    if (two > -0.35f && three > -0.35f && two + three < 1.35f) dot(y * Size + x, new Vector3(1f - two - three, two, three));
                }
        }

        // The colour at the edge runs on over what has none yet.
        private static void Spread(Vector3[] dots, bool[] known, int wide, int rounds)
        {
            for (int round = 0; round < rounds; round++)
            {
                var more = new List<(int, Vector3)>();
                for (int i = wide; i < dots.Length - wide; i++)
                {
                    if (known[i]) continue;
                    var sum = Vector3.Zero;
                    int count = 0;
                    if (known[i - 1]) (sum, count) = (sum + dots[i - 1], count + 1);
                    if (known[i + 1]) (sum, count) = (sum + dots[i + 1], count + 1);
                    if (known[i - wide]) (sum, count) = (sum + dots[i - wide], count + 1);
                    if (known[i + wide]) (sum, count) = (sum + dots[i + wide], count + 1);
                    if (count > 0) more.Add((i, sum / count));
                }
                foreach (var (i, colour) in more) (dots[i], known[i]) = (colour, true);
            }
        }
    }
}
