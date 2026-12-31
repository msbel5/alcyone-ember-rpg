using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace EmberCrpg.Simulation.Forge
{
    /// <summary>
    /// The colours of the cloth. What looks to the painter has the picture itself. What turns away takes, softly and more and more, what the
    /// model sees there: that is blurred and often too dark or too pale, so it is corrected by as much as it is wrong at the nearest place the
    /// picture shows. The folds of the picture are worked into it. The same spot has the same colour on whatever piece it lies, so no seam shows.
    /// </summary>
    public static partial class FigureSculptor
    {
        private const int Depths = 512; // dots along each side of the picture for which it is known what lies in front
        private const int Rough = 4; // dots of the cloth for each one of its undercoat
        private static readonly Vector3 Grey = new Vector3(0.299f, 0.587f, 0.114f);

        /// <returns>Red, green and blue, row by row from below.</returns>
        private static byte[] Paint(Work work, IFigureShape shape, List<Vector2> flat, int[] faces, int[] piece)
        {
            var picture = Picture(work);
            var undercoat = Undercoat(work, shape, flat, faces, piece, Lack(work, shape, picture));
            var folds = Folds(work, picture);
            var cloth = new byte[Wide * High * 3];
            var known = new bool[Wide * High];
            var inside = new float[Wide * High];
            for (int face = 0; face < faces.Length; face += 3)
            {
                int a = faces[face], b = faces[face + 1], c = faces[face + 2], one = work.Corners[a], two = work.Corners[b], three = work.Corners[c];
                bool arm = work.IsArm[one] || work.IsArm[two] || work.IsArm[three];
                Cover(flat[a], flat[b], flat[c], Wide, High, 0.5f, (dot, share) =>
                {
                    float least = Math.Min(share.X, Math.Min(share.Y, share.Z));
                    if (known[dot] && least <= inside[dot]) return; // it lies on the next face, and this one only reaches over its edge
                    (known[dot], inside[dot]) = (true, least);
                    share = Vector3.Clamp(share, Vector3.Zero, Vector3.One);
                    share /= share.X + share.Y + share.Z;
                    var seen = work.Seen[one] * share.X + work.Seen[two] * share.Y + work.Seen[three] * share.Z;
                    float depth = work.At[one].X * share.X + work.At[two].X * share.Y + work.At[three].X * share.Z, facing = work.Facing[one] * share.X + work.Facing[two] * share.Y + work.Facing[three] * share.Z;
                    float up = work.Upright[one].Z * share.X + work.Upright[two].Z * share.Y + work.Upright[three].Z * share.Z;
                    var colour = Between(undercoat, Wide / Rough, High / Rough, new Vector2(dot % Wide + 0.5f, dot / Wide + 0.5f) / Rough);
                    // Up to the neck, or there would be a second face on the back of the head.
                    colour += new Vector3(folds[At(work, seen)] * Soft(work.Neck, work.Shoulders, up) * Math.Clamp((Vector3.Dot(colour, Grey) + 25f) / 120f, 0.25f, 1f));
                    float shown = FromPicture(work, seen, depth, facing, up, arm);
                    if (shown > 0f) colour = Vector3.Lerp(colour, InFace(work, seen) ? Between(work.Face, FigureFace.Side, FigureFace.Side, (seen - work.FaceLow) / work.FaceSide * FigureFace.Side) : Between(picture, work.Side, work.Side, seen * work.Side), shown);
                    for (int k = 0; k < 3; k++) cloth[dot * 3 + k] = (byte)Math.Clamp((k == 0 ? colour.X : k == 1 ? colour.Y : colour.Z) + 0.5f, 0f, 255f);
                });
            }
            // What was painted and the model did not see, a cord or the lower end of a staff, may still be mended. Its colours are kept.
            Vector2 from = work.Low * work.Side, large = (work.High - work.Low) * work.Side;
            float painted = PaintedScale(large);
            for (int y = 0; y < High; y++) for (int x = 0; x < Math.Min(Half, (int)(large.X * painted) + 2 * Seam); x++)
            {
                int dot = y * Wide + x;
                var at = from + (new Vector2(x + 0.5f, y + 0.5f) - new Vector2(Seam)) / painted;
                if (known[dot] || work.Dots[At(work, at / work.Side) * 4 + 3] <= 100) continue;
                var colour = Between(picture, work.Side, work.Side, at);
                (known[dot], cloth[dot * 3], cloth[dot * 3 + 1], cloth[dot * 3 + 2]) = (true, (byte)colour.X, (byte)colour.Y, (byte)colour.Z);
            }
            FillGaps(cloth, known, Wide, High);
            return cloth;
        }

        /// <summary>How much of its colour a spot has from the picture. A cheek is painted straight and not smeared round to the ear, and the
        /// coat beside an arm does not take the colour of the hand, or it would keep that when the arm swings away.</summary>
        private static float FromPicture(Work work, Vector2 seen, float depth, float facing, float up, bool arm)
        {
            float head = Soft(work.Shoulders, work.Neck, up), looks = Soft(0.14f + 0.12f * head, 0.42f + 0.16f * head, facing);
            int dot = Math.Clamp((int)(seen.Y * Depths), 0, Depths - 1) * Depths + Math.Clamp((int)(seen.X * Depths), 0, Depths - 1);
            if (looks <= 0f || !arm && work.ArmThere[dot]) return 0f;
            return looks * Soft(0.035f, 0.012f, work.Nearest[dot] - depth) * Soft(0.3f, 0.7f, work.Dots[At(work, seen) * 4 + 3] / 255f);
        }

        // How far to the front the nearest skin is at each dot of the picture, and where that is an arm.
        private static void NearestSkin(Work work)
        {
            const int Beside = 3; // dots by which the painter and the model may differ about where an arm ends
            var nearest = work.Nearest = new float[Depths * Depths];
            var arm = new bool[nearest.Length];
            Array.Fill(nearest, -9f);
            for (int i = 0; i < work.Faces.Count; i += 3)
            {
                int a = work.Faces[i], b = work.Faces[i + 1], c = work.Faces[i + 2];
                bool its = work.IsArm[a] && work.IsArm[b] && work.IsArm[c];
                Cover(work.Seen[a] * Depths, work.Seen[b] * Depths, work.Seen[c] * Depths, Depths, Depths, 0f, (dot, share) =>
                {
                    float at = work.At[a].X * share.X + work.At[b].X * share.Y + work.At[c].X * share.Z;
                    if (at > nearest[dot]) (nearest[dot], arm[dot]) = (at, its);
                });
            }
            work.ArmThere = new bool[arm.Length];
            for (int i = 0; i < arm.Length; i++)
            {
                if (!arm[i]) continue;
                for (int y = Math.Max(0, i / Depths - Beside); y <= Math.Min(Depths - 1, i / Depths + Beside); y++) for (int x = Math.Max(0, i % Depths - Beside); x <= Math.Min(Depths - 1, i % Depths + Beside); x++) work.ArmThere[y * Depths + x] = true;
            }
        }

        // The colours of the picture, run out over its edge, so that nothing of the paper shows.
        private static Vector3[] Picture(Work work)
        {
            var paint = new Vector3[work.Side * work.Side];
            for (int i = 0; i < paint.Length; i++) paint[i] = new Vector3(work.Dots[i * 4], work.Dots[i * 4 + 1], work.Dots[i * 4 + 2]);
            var known = new bool[paint.Length];
            for (int i = 0; i < known.Length; i++) known[i] = IsWithin(work, i % work.Side, i / work.Side);
            Spread(paint, known, work.Side, 14);
            if (work.Face == null) return paint;
            // The large head has the same outline.
            const int Large = FigureFace.Side;
            var there = new bool[work.Face.Length];
            for (int i = 0; i < there.Length; i++)
            {
                var at = (work.FaceLow + new Vector2(i % Large + 0.5f, i / Large + 0.5f) / Large * work.FaceSide) * work.Side;
                there[i] = IsWithin(work, (int)at.X, (int)at.Y);
            }
            Spread(work.Face, there, Large, 44);
            return paint;
        }

        // Whether a dot of the picture has nothing of the paper in it. Where the figure ends it is a mixture of both, for a dot or two.
        private static bool IsWithin(Work work, int x, int y)
        {
            const int Edge = 2;
            if (x < Edge || y < Edge || x >= work.Side - Edge || y >= work.Side - Edge) return false;
            int i = y * work.Side + x;
            return Math.Min(Math.Min(work.Dots[(i - Edge) * 4 + 3], work.Dots[(i + Edge) * 4 + 3]), Math.Min(work.Dots[(i - Edge * work.Side) * 4 + 3], work.Dots[(i + Edge * work.Side) * 4 + 3])) > 200 && work.Dots[i * 4 + 3] > 230;
        }

        private static Vector3 Between(Vector3[] dots, int wide, int high, Vector2 at)
        {
            float x = Math.Clamp(at.X - 0.5f, 0f, wide - 1.001f), y = Math.Clamp(at.Y - 0.5f, 0f, high - 1.001f);
            int left = (int)x, low = (int)y, i = low * wide + left;
            return Vector3.Lerp(Vector3.Lerp(dots[i], dots[i + 1], x - left), Vector3.Lerp(dots[i + wide], dots[i + wide + 1], x - left), y - low);
        }

        // What is darker or lighter in the picture than round about: folds, seams and hair.
        private static float[] Folds(Work work, Vector3[] paint)
        {
            int wide = work.Side, reach = Math.Max(1, (int)(wide * 0.012f));
            var solid = new float[paint.Length];
            var grey = new float[paint.Length];
            for (int i = 0; i < paint.Length; i++) if (work.Dots[i * 4 + 3] > 200) (solid[i], grey[i]) = (1f, Vector3.Dot(paint[i], Grey));
            float[] calm = Blur(Blur(grey, wide, reach), wide, reach), share = Blur(Blur(solid, wide, reach), wide, reach);
            return grey.Select((dot, i) => solid[i] > 0f ? Math.Clamp(dot - calm[i] / Math.Max(share[i], 0.001f), -26f, 26f) * 0.6f : 0f).ToArray();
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

        // Every dot a face lies on, and those over its edge that are not further from it than that, with the share each of its corners has there.
        private static void Cover(Vector2 a, Vector2 b, Vector2 c, int wide, int high, float over, Action<int, Vector3> dot)
        {
            Vector2 low = Vector2.Min(a, Vector2.Min(b, c)) - new Vector2(over), top = Vector2.Max(a, Vector2.Max(b, c)) + new Vector2(over);
            float all = (b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y), size = MathF.Abs(all);
            if (size < 1e-6f) return;
            // One dot aside is so much of a share, for each corner by how long the edge opposite to it is.
            var least = -over / size * new Vector3(Vector2.Distance(b, c), Vector2.Distance(c, a), Vector2.Distance(a, b));
            for (int y = Math.Max(0, (int)low.Y); y <= Math.Min(high - 1, (int)top.Y); y++)
                for (int x = Math.Max(0, (int)low.X); x <= Math.Min(wide - 1, (int)top.X); x++)
                {
                    float px = x + 0.5f - a.X, py = y + 0.5f - a.Y, two = (px * (c.Y - a.Y) - (c.X - a.X) * py) / all, three = ((b.X - a.X) * py - px * (b.Y - a.Y)) / all, one = 1f - two - three;
                    if (one >= least.X && two >= least.Y && three >= least.Z) dot(y * wide + x, new Vector3(one, two, three));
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

        // Where no piece lies the cloth takes the colours round about, the further away the more of them. From afar all of it runs together, and
        // must not become dark there.
        private static void FillGaps(byte[] cloth, bool[] known, int wide, int high)
        {
            if (wide <= 1 || high <= 1) return;
            int half = wide / 2, low = high / 2;
            var small = new byte[half * low * 3];
            var there = new bool[half * low];
            for (int y = 0; y < low; y++) for (int x = 0; x < half; x++)
            {
                int count = 0, red = 0, green = 0, blue = 0;
                for (int k = 0; k < 4; k++)
                {
                    int i = (y * 2 + (k >> 1)) * wide + x * 2 + (k & 1);
                    if (known[i]) (count, red, green, blue) = (count + 1, red + cloth[i * 3], green + cloth[i * 3 + 1], blue + cloth[i * 3 + 2]);
                }
                if (count == 0) continue;
                int to = y * half + x;
                there[to] = true;
                (small[to * 3], small[to * 3 + 1], small[to * 3 + 2]) = ((byte)(red / count), (byte)(green / count), (byte)(blue / count));
            }
            FillGaps(small, there, half, low);
            for (int i = 0; i < known.Length; i++)
            {
                if (known[i]) continue;
                int from = Math.Min(i / wide / 2, low - 1) * half + Math.Min(i % wide / 2, half - 1);
                (cloth[i * 3], cloth[i * 3 + 1], cloth[i * 3 + 2]) = (small[from * 3], small[from * 3 + 1], small[from * 3 + 2]);
            }
        }
    }
}
