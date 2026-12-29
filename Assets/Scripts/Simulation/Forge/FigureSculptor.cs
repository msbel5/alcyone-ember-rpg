using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace EmberCrpg.Simulation.Forge
{
    /// <summary>What a model makes of a picture: how solid the room behind it is at every spot, and what colour it has there.</summary>
    public interface IFigureShape
    {
        /// <param name="spots">X to whoever looks at the picture, Y to the right of it and Z up, from the middle of the room.</param>
        /// <returns>The logarithm of how solid each is, and its colour from nought to one.</returns>
        (float[] Solid, Vector3[] Colours) Ask(IReadOnlyList<Vector3> spots);
    }

    /// <summary>
    /// Makes a figure in the round out of its picture. A model says how solid the room behind the picture is, and the rest is
    /// arithmetic: the skin runs where that crosses one value, the picture lies on all of it that can be seen from the front, and
    /// sides and back take the colours the model gives them and the folds of the front. What stands on the ground are the legs.
    /// </summary>
    public static partial class FigureSculptor
    {
        /// <summary>Dots along each side of the picture the model is shown.</summary>
        public const int Shown = 512;
        private const int Fine = 127; // spots along each side of the room
        // Half of the room, from how far away the picture was painted, and the tangent of half of what one sees from there.
        private const float Room = 0.87f, Eye = 1.9f, View = 0.36397f;
        private const float Skin = 3.2189f, Fills = 0.85f, Far = 6f;

        private sealed class Work
        {
            public byte[] Dots; // the figure in the middle of a square: red, green, blue, solid, from below
            public int Side;
            public Vector2 Low, High; // what of the square it takes up, from nought to one
            public bool[] Inside;
            public List<Vector3> At = new List<Vector3>(); // the corners in the room of the model
            public List<int> Faces = new List<int>();
            public Vector2[] Seen; // where each corner lies in the picture
            public Vector3[] Upright, Normals; // one high and straight, still in the directions of the model
            public float[] Facing; // how far it looks to where the picture was painted from, one is straight
            public bool[] Painted; // the picture shows it
            public List<int> Corners; // of the body: which corner of the net each of them is
            public float Tall, Ground, Leans, Ahead, Aside, Turned;

            public Vector3 Stand(Vector3 at) => new Vector3((at.X - Ahead - Leans * (at.Z - Ground)) / Tall, (at.Y - Aside) / Tall, (at.Z - Ground) / Tall);

            /// <summary>From the directions of the model to those of the body: to its right, up, to its front.</summary>
            public Vector3 Out(Vector3 way) => new Vector3(-way.Y * MathF.Cos(Turned) + way.X * MathF.Sin(Turned), way.Z, way.X * MathF.Cos(Turned) + way.Y * MathF.Sin(Turned));
        }

        /// <param name="dots">Red, green, blue and how solid, row by row from below.</param>
        /// <param name="turned">How many degrees the figure is painted turned to the right of the picture.</param>
        /// <param name="model">Is shown the picture, all red, then all green, then all blue, from above and from nought to one.</param>
        public static Sculpture Sculpt(byte[] dots, int width, int height, float turned, Func<float[], IFigureShape> model)
        {
            var work = InASquare(dots, width, height);
            work.Turned = turned * MathF.PI / 180f;
            var shape = model(ForTheModel(work));
            var gap = Gaps(work, shape);
            Net(gap, work.At, work.Faces);
            if (work.Faces.Count == 0) throw new InvalidOperationException("The model sees nothing in this picture.");
            Smooth(work.At, work.Faces, 3);
            StandUp(work);
            LayPictureOn(work);
            var body = new Sculpture();
            Dress(work, shape, body);
            GiveBones(work, body);
            MendHeldItems(work, body);
            return body;
        }

        private static Work InASquare(byte[] dots, int width, int height)
        {
            int left = width, right = -1, low = height, high = -1;
            for (int i = 0; i < width * height; i++)
                if (dots[i * 4 + 3] > 127) (left, right, low, high) = (Math.Min(left, i % width), Math.Max(right, i % width), Math.Min(low, i / width), Math.Max(high, i / width));
            if (right < 0) throw new InvalidOperationException("There is nobody in this picture.");
            int wide = right - left + 1, tall = high - low + 1, side = (int)MathF.Round(Math.Max(wide, tall) / Fills), x0 = (side - wide) / 2, y0 = (side - tall) / 2;
            var square = new byte[side * side * 4];
            for (int y = 0; y < tall; y++) Array.Copy(dots, ((low + y) * width + left) * 4, square, ((y0 + y) * side + x0) * 4, wide * 4);
            return new Work { Dots = square, Side = side, Low = new Vector2(x0, y0) / side, High = new Vector2(x0 + wide, y0 + tall) / side };
        }

        // On grey paper, as the model learned to look at things.
        private static float[] ForTheModel(Work work)
        {
            var seen = new float[3 * Shown * Shown];
            float step = work.Side / (float)Shown;
            for (int y = 0; y < Shown; y++)
                for (int x = 0; x < Shown; x++)
                {
                    var sum = Vector3.Zero;
                    int count = 0;
                    for (int v = (int)(y * step); v < Math.Max((int)(y * step) + 1, (int)((y + 1) * step)); v++)
                        for (int u = (int)(x * step); u < Math.Max((int)(x * step) + 1, (int)((x + 1) * step)); u++, count++)
                        {
                            int i = ((work.Side - 1 - v) * work.Side + u) * 4;
                            sum += Vector3.Lerp(new Vector3(0.5f), new Vector3(work.Dots[i], work.Dots[i + 1], work.Dots[i + 2]) / 255f, work.Dots[i + 3] / 255f);
                        }
                    sum /= count;
                    int to = y * Shown + x;
                    (seen[to], seen[to + Shown * Shown], seen[to + 2 * Shown * Shown]) = (sum.X, sum.Y, sum.Z);
                }
            return seen;
        }

        private static Vector3 Spot(float x, float y, float z) => new Vector3(x, y, z) * (2f * Room / (Fine - 1)) - new Vector3(Room);

        private static Vector2 InPicture(Vector3 at) => new Vector2(0.5f) + new Vector2(at.Y, at.Z) / ((Eye - at.X) * View * 2f);

        // The model makes some of them smaller than others. A figure is as high as its picture, and as wide unless the model lost a sword or a
        // feather on one side. Of all the ways to lay the picture on, the one is taken that has the most of the body on the figure. Then each corner is shown there or it is hidden.
        private static void LayPictureOn(Work work)
        {
            var raw = work.At.Select(InPicture).ToArray();
            Vector2 low = raw.Aggregate(Vector2.Min), high = raw.Aggregate(Vector2.Max), more = (work.High - work.Low) / (high - low);
            Vector2[] Laid(float wide, float from, float to) => raw.Select(at => new Vector2(to + (at.X - from) * wide, work.Low.Y + (at.Y - low.Y) * more.Y)).ToArray();
            work.Seen = new[] { Laid(more.X, low.X, work.Low.X), Laid(more.Y, 0.5f, 0.5f), Laid(more.Y, low.X, work.Low.X), Laid(more.Y, high.X, work.High.X) }
                .OrderByDescending(way => way.Count(at => Solid(work, at) > 127)).First();

            // Perspective from the model camera stretches the eyes over the nose and brow.
            // Register the painted face in the upright frame, retaining the original head volume.
            float height = work.High.Y - work.Low.Y;
            float centre = Middle(work.Upright.Select((at, i) => (at, i))
                .Where(v => v.at.Z > .86f && MathF.Abs(v.at.Y) < .13f)
                .Select(v => work.Seen[v.i].X - v.at.Y * height));
            for (int i = 0; i < work.At.Count; i++)
            {
                var at = work.Upright[i];
                float blend = Soft(.79f, .86f, at.Z) * Soft(.16f, .10f, MathF.Abs(at.Y));
                var level = new Vector2(centre, work.Low.Y) + new Vector2(at.Y, at.Z) * height;
                work.Seen[i] = Vector2.Lerp(work.Seen[i], level, blend);
            }

            const int Rough = 320;
            var front = new float[Rough * Rough];
            Array.Fill(front, -9f);
            int Cell(Vector2 seen) => Math.Clamp((int)(seen.Y * Rough), 1, Rough - 2) * Rough + Math.Clamp((int)(seen.X * Rough), 1, Rough - 2);
            for (int i = 0; i < work.At.Count; i++)
                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++)
                {
                    int cell = Cell(work.Seen[i]) + dy * Rough + dx;
                    front[cell] = Math.Max(front[cell], work.At[i].X);
                }
            var normals = NormalsOf(work.At, work.Faces);
            work.Facing = work.At.Select((at, i) =>
                work.Upright[i].Z > .84f ? work.Normals[i].X : Vector3.Dot(normals[i], Vector3.Normalize(new Vector3(Eye, 0f, 0f) - at))).ToArray();
            work.Painted = work.At.Select((at, i) => work.Facing[i] > 0.13f && at.X > front[Cell(work.Seen[i])] - 0.07f && Solid(work, work.Seen[i]) > 127).ToArray();
        }

        private static byte Solid(Work work, Vector2 seen) => work.Dots[At(work, seen) * 4 + 3];

        private static int At(Work work, Vector2 seen) => Math.Clamp((int)(seen.Y * work.Side), 0, work.Side - 1) * work.Side + Math.Clamp((int)(seen.X * work.Side), 0, work.Side - 1);

        // The model lets some lean to the front. Its head belongs over its feet.
        private static void StandUp(Work work)
        {
            work.Ground = work.At.Min(at => at.Z);
            work.Tall = work.At.Max(at => at.Z) - work.Ground;
            var cells = new List<Vector3>();
            for (int i = 0; i < work.Inside.Length; i++) if (work.Inside[i]) cells.Add(Spot(i / (Fine * Fine), i / Fine % Fine, i % Fine));
            float Up(Vector3 at) => (at.Z - work.Ground) / work.Tall;
            float above = Middle(cells.Where(at => Up(at) > 0.8f).Select(at => at.Y));
            var feet = cells.Where(at => Up(at) < 0.12f).ToList();
            var head = cells.Where(at => Up(at) > 0.86f && MathF.Abs(at.Y - above) < 0.12f * work.Tall).ToList();
            work.Ahead = Middle(feet.Select(at => at.X));
            work.Aside = Middle(cells.Where(at => Up(at) > 0.3f && Up(at) < 0.7f).Select(at => at.Y));
            if (head.Count > 0) work.Leans = Math.Clamp((Middle(head.Select(at => at.X)) - work.Ahead) / Math.Max(0.1f, Middle(head.Select(at => at.Z)) - Middle(feet.Select(at => at.Z))), -0.4f, 0.4f);
            work.Upright = work.At.Select(work.Stand).ToArray();
            work.Normals = NormalsOf(work.Upright, work.Faces);
        }

        private static float Middle(IEnumerable<float> of)
        {
            var row = of.OrderBy(one => one).ToList();
            return row.Count == 0 ? 0f : row[row.Count / 2];
        }

        private static float Soft(float from, float to, float at)
        {
            at = Math.Clamp((at - from) / (to - from), 0f, 1f);
            return at * at * (3f - 2f * at);
        }
    }
}
