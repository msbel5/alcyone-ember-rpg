using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace EmberCrpg.Simulation.Forge
{
    /// <summary>
    /// What a body wears, cut into pieces and laid out flat. All that can be seen from the front is one piece, as it was painted. The rest
    /// falls into pieces that look the same way and hang together, each looked at straight. No two of them lie over each other, so what is
    /// behind an arm has its own colours when the arm swings away.
    /// </summary>
    public static partial class FigureSculptor
    {
        private const int Wide = Sculpture.Wide, High = Sculpture.High, Half = Wide / 2, Seam = 5;
        private const int Front = 0, FaceAlone = 1, FewFaces = 10;
        // To whoever looks at the picture, away from them, to the right, to the left, up and down, in the directions of the model.
        private static readonly Vector3[] Ways = { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ };

        private static void Dress(Work work, IFigureShape shape, Sculpture body)
        {
            var way = WayOfEachFace(work);
            var piece = PieceOfEachFace(work, way, out var ways);
            Vector2 from = work.Low * work.Side, large = (work.High - work.Low) * work.Side;
            float painted = PaintedScale(large);
            // Where a corner is in its piece, in parts of the figure's height.
            Vector2 In(int on, int corner)
            {
                var at = work.Upright[corner];
                switch (ways[on])
                {
                    case 0: return new Vector2(at.Y, at.Z);
                    case 1: return new Vector2(-at.Y, at.Z);
                    case 2: return new Vector2(-at.X, at.Z);
                    case 3: return new Vector2(at.X, at.Z);
                    case 4: return new Vector2(at.Y, at.X);
                    default: return new Vector2(at.Y, -at.X);
                }
            }
            var boxes = new (Vector2 Low, Vector2 High)[ways.Count];
            for (int i = 0; i < boxes.Length; i++) boxes[i] = (new Vector2(9f), new Vector2(-9f));
            for (int i = 0; i < work.Faces.Count; i++)
            {
                int on = piece[i / 3];
                if (on == Front || on == FaceAlone) continue;
                var at = In(on, work.Faces[i]);
                boxes[on] = (Vector2.Min(boxes[on].Low, at), Vector2.Max(boxes[on].High, at));
            }
            var place = Pack(boxes, work.Face != null, out float scale);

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
                    flat.Add(key.Item1 == Front ? new Vector2(Seam) + (work.Seen[key.Item2] * work.Side - from) * painted
                        : key.Item1 == FaceAlone ? new Vector2(Half + Seam, Seam) + (work.Seen[key.Item2] - work.FaceLow) / work.FaceSide * FigureFace.Side
                        : place[key.Item1] + (In(key.Item1, key.Item2) - boxes[key.Item1].Low) * scale);
                }
                body.Faces[i - i % 3 + (3 - i % 3) % 3] = index; // seen in a mirror, so the other way round
            }
            work.Corners = corners;
            body.Points = corners.Select(corner => work.Out(work.Upright[corner])).ToArray();
            body.Normals = corners.Select(corner => work.Out(work.Normals[corner])).ToArray();
            body.Flat = flat.Select(spot => spot / new Vector2(Wide, High)).ToArray();
            body.Cloth = BlockPicture.Pack(Paint(work, shape, flat, body.Faces, piece), Wide, High);
        }

        // Dots of the cloth for each dot of the picture.
        private static float PaintedScale(Vector2 large) => Math.Min((High - 2f * Seam) / large.Y, (Half - 2f * Seam) / large.X);

        /// <summary>The corner of the body that lies at one spot of its picture.</summary>
        /// <param name="spot">In dots, from the lower left end of the figure.</param>
        public static int CornerAt(Sculpture body, Vector2 spot, float wide, float high)
        {
            var on = (new Vector2(Seam) + spot * PaintedScale(new Vector2(wide, high))) / new Vector2(Wide, High);
            return Enumerable.Range(0, body.Flat.Length).Where(i => body.Flat[i].X < 0.5f).OrderBy(i => ((body.Flat[i] - on) * new Vector2(Wide, High)).LengthSquared()).First();
        }

        // The way each face looks: nought where the picture shows it, less than that on the head that was painted larger, or one more than its place in the list of ways.
        private static int[] WayOfEachFace(Work work)
        {
            var way = new int[work.Faces.Count / 3];
            for (int face = 0; face < way.Length; face++)
            {
                int a = work.Faces[face * 3], b = work.Faces[face * 3 + 1], c = work.Faces[face * 3 + 2];
                if (work.Painted[a] + work.Painted[b] + work.Painted[c] > 0.75f)
                {
                    if (InFace(work, work.Seen[a]) && InFace(work, work.Seen[b]) && InFace(work, work.Seen[c])) way[face] = -1;
                    continue;
                }
                var looks = Vector3.Cross(work.Upright[b] - work.Upright[a], work.Upright[c] - work.Upright[a]);
                looks *= new Vector3(1f, 1f, 0.8f); // rather from the side than from above
                way[face] = 1 + Enumerable.Range(0, Ways.Length).OrderByDescending(i => Vector3.Dot(looks, Ways[i])).First();
            }
            return way;
        }

        private static bool InFace(Work work, Vector2 seen)
        {
            var at = (seen - work.FaceLow) / Math.Max(work.FaceSide, 1e-6f);
            return work.Face != null && at.X > 0f && at.Y > 0f && at.X < 1f && at.Y < 1f;
        }

        // Faces that look the same way and hang together are one piece. A scrap goes to the piece it shares the most edges with.
        private static int[] PieceOfEachFace(Work work, int[] way, out List<int> ways)
        {
            var beside = Neighbours(work.Faces);
            var piece = new int[way.Length];
            for (int round = 0; ; round++)
            {
                Array.Fill(piece, -1);
                ways = new List<int> { 0, 0 };
                var next = new Stack<int>();
                bool scraps = false;
                for (int start = 0; start < way.Length; start++)
                {
                    if (piece[start] >= 0) continue;
                    if (way[start] <= 0)
                    {
                        piece[start] = way[start] == 0 ? Front : FaceAlone;
                        continue;
                    }
                    var some = new List<int>();
                    piece[start] = ways.Count;
                    next.Push(start);
                    while (next.Count > 0)
                    {
                        int here = next.Pop();
                        some.Add(here);
                        for (int k = 0; k < 3; k++)
                        {
                            int there = beside[here * 3 + k];
                            if (there < 0 || piece[there] >= 0 || way[there] != way[start]) continue;
                            piece[there] = ways.Count;
                            next.Push(there);
                        }
                    }
                    ways.Add(way[start] - 1);
                    if (some.Count >= FewFaces || round >= 4) continue;
                    var around = some.SelectMany(face => Enumerable.Range(0, 3).Select(k => beside[face * 3 + k])).Where(face => face >= 0 && way[face] > 0 && way[face] != way[start]).GroupBy(face => way[face]).OrderByDescending(group => group.Count()).FirstOrDefault();
                    if (around == null) continue;
                    foreach (int face in some) way[face] = around.Key;
                    scraps = true;
                }
                if (!scraps) return piece;
            }
        }

        // The face across each of the three edges of every face.
        private static int[] Neighbours(List<int> faces)
        {
            var across = new Dictionary<(int, int), int>(faces.Count);
            for (int i = 0; i < faces.Count; i++) across[(faces[i], faces[i % 3 == 2 ? i - 2 : i + 1])] = i / 3;
            return faces.Select((corner, i) => across.TryGetValue((faces[i % 3 == 2 ? i - 2 : i + 1], corner), out int face) ? face : -1).ToArray();
        }

        // The pieces lie in rows on the right half of the cloth, the tallest first, as large as they all fit. The head has its place at the beginning.
        private static Vector2[] Pack((Vector2 Low, Vector2 High)[] boxes, bool face, out float scale)
        {
            var place = new Vector2[boxes.Length];
            var order = Enumerable.Range(1, boxes.Length - 1).Where(i => boxes[i].High.X >= boxes[i].Low.X).OrderByDescending(i => boxes[i].High.Y - boxes[i].Low.Y).ToList();
            for (scale = High - 2f * Seam; ; scale *= 0.97f)
            {
                float x = Half + Seam + (face ? FigureFace.Side + 2f * Seam : 0f), y = Seam, row = face ? FigureFace.Side : 0f;
                bool fits = true;
                foreach (int i in order)
                {
                    var size = (boxes[i].High - boxes[i].Low) * scale;
                    if (x + size.X + Seam > Wide) (x, y, row) = (Half + Seam, y + row + 2f * Seam, 0f);
                    place[i] = new Vector2(x, y);
                    x += size.X + 2f * Seam;
                    row = Math.Max(row, size.Y);
                    fits &= x <= Wide + Seam && y + size.Y + Seam <= High;
                }
                if (fits) return place;
            }
        }
    }
}
