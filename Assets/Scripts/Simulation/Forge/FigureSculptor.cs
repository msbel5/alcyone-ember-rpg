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
        private const int Fine = 191; // spots along each side of the room
        // Half of the room, from how far away the picture was painted, and the tangent of half of what one sees from there.
        private const float Room = 0.87f, Eye = 1.9f, View = 0.36397f;
        private const int Faces = 9000;
        private const float Skin = 3.2189f, Fills = 0.85f, Far = 6f;

        private sealed class Work
        {
            public byte[] Dots; // the figure in the middle of a square: red, green, blue, solid, from below
            public int Side;
            public Vector2 Low, High; // what of the square it takes up, from nought to one
            public Vector3[] Face; // the head once more, larger, from below. Null without one
            public Vector2 FaceLow; // where that is in the square, and how large, from nought to one
            public float FaceSide;
            public bool[] Inside;
            public List<Vector3> At = new List<Vector3>(); // the corners in the room of the model
            public List<int> Faces = new List<int>();
            public Vector2[] Seen; // where each corner lies in the picture
            public Vector3[] Upright, Normals; // one high and straight, still in the directions of the model
            public float[] Facing; // how far it looks to where the picture was painted from, one is straight
            public float[] Painted; // how much of it the picture shows
            public float[] Nearest; // how far to the front the skin is at each dot of the picture
            public bool[] IsArm; // for each corner, whether it is on an arm that hangs free
            public bool[] ArmThere; // for each dot of the picture, whether it shows such an arm, or one is right beside it
            public List<int> Corners; // of the body: which corner of the net each of them is
            public float Tall, Ground, Leans, Ahead, Aside, Turned;
            public int LowRow, HighRow, MiddleRow; // of the room: the soles, the top of the hat, and the middle from left to right
            public float Shoulders; // how high they are, in parts of the whole figure. Under a tall hat that is less than usual
            public float Neck => Shoulders + 0.055f;
            public float Hip => Shoulders * 0.62f;
            public Arm[] Arms = new Arm[2]; // its left one, its right one. Null where it belongs to the trunk
            public bool[] Staff; // the spots of what stands on the ground beside the feet, if there is anything

            public float[] Bent; // how far the back is bent out of the straight line, at each hundredth of the height

            public Vector3 Stand(Vector3 at)
            {
                float up = (at.Z - Ground) / Tall, on = Math.Clamp(up * 100f, 0f, 99.99f);
                float bent = Bent == null ? 0f : Bent[(int)on] + (Bent[(int)on + 1] - Bent[(int)on]) * (on - (int)on);
                return new Vector3((at.X - Ahead - Leans * (at.Z - Ground)) / Tall - bent, (at.Y - Aside) / Tall, up);
            }

            /// <summary>From the directions of the model to those of the body: to its right, up, to its front.</summary>
            public Vector3 Out(Vector3 way) => new Vector3(-way.Y * MathF.Cos(Turned) + way.X * MathF.Sin(Turned), way.Z, way.X * MathF.Cos(Turned) + way.Y * MathF.Sin(Turned));
        }

        /// <param name="dots">Red, green, blue and how solid, row by row from below.</param>
        /// <param name="turned">How many degrees the figure is painted turned to the right of the picture.</param>
        /// <param name="face">Its head as <see cref="FigureFace"/> painted it over, row by row from below. Null without one.</param>
        /// <param name="model">Is shown the picture, all red, then all green, then all blue, from above and from nought to one.</param>
        public static Sculpture Sculpt(byte[] dots, int width, int height, float turned, Func<float[], IFigureShape> model, byte[] face = null)
        {
            var work = InASquare(dots, width, height, face);
            work.Turned = turned * MathF.PI / 180f;
            var shape = model(ForTheModel(work));
            var gap = Gaps(work, shape);
            Survey(work, gap);
            Calm(gap, work.LowRow + (int)((work.Neck - 0.02f) * (work.HighRow - work.LowRow)), work.HighRow + 3, 0.85f);
            var levels = Levels(work, gap);
            (work.Arms[0], work.Arms[1]) = (FreeArm(work, gap, levels, 1), FreeArm(work, gap, levels, -1)); // whoever looks at us has the left one on the right
            if (work.Staff != null) SetFree(work.Staff, gap, work.LowRow + (int)(LowestHand * work.Shoulders * (work.HighRow - work.LowRow)));
            DropCrumbs(gap, 0.002f);
            work.Inside = gap.Select(far => far < 0f).ToArray();
            Net(gap, work.At, work.Faces);
            if (work.Faces.Count == 0) throw new InvalidOperationException("The model sees nothing in this picture.");
            Smooth(work.At, work.Faces, 8);
            float brow = work.At.Max(at => at.Z) - 0.17f;
            Thin(work.At, work.Faces, Faces, at => at.Z > brow ? 4f : 1f);
            StandUp(work);
            LayPictureOn(work);
            var body = new Sculpture();
            Dress(work, shape, body);
            GiveBones(work, body);
            MendHeldItems(work, body);
            return body;
        }

        private static Work InASquare(byte[] dots, int width, int height, byte[] face)
        {
            int left = width, right = -1, low = height, high = -1;
            for (int i = 0; i < width * height; i++)
                if (dots[i * 4 + 3] > 127) (left, right, low, high) = (Math.Min(left, i % width), Math.Max(right, i % width), Math.Min(low, i / width), Math.Max(high, i / width));
            if (right < 0) throw new InvalidOperationException("There is nobody in this picture.");
            int wide = right - left + 1, tall = high - low + 1, side = (int)MathF.Round(Math.Max(wide, tall) / Fills), x0 = (side - wide) / 2, y0 = (side - tall) / 2;
            var square = new byte[side * side * 4];
            for (int y = 0; y < tall; y++) Array.Copy(dots, ((low + y) * width + left) * 4, square, ((y0 + y) * side + x0) * 4, wide * 4);
            var work = new Work { Dots = square, Side = side, Low = new Vector2(x0, y0) / side, High = new Vector2(x0 + wide, y0 + tall) / side };
            if (face == null) return work;
            var at = FigureFace.Find(dots, width, height, below: true);
            work.Face = new Vector3[FigureFace.Side * FigureFace.Side];
            for (int i = 0; i < work.Face.Length; i++) work.Face[i] = new Vector3(face[i * 4], face[i * 4 + 1], face[i * 4 + 2]);
            (work.FaceLow, work.FaceSide) = (new Vector2(at.X - left + x0, height - at.Y - at.Side - low + y0) / side, at.Side / (float)side);
            return work;
        }

        /// <summary>The picture as the model is shown it. So it may look at several of them before the first body is made.</summary>
        public static float[] ForTheModel(byte[] dots, int width, int height) => ForTheModel(InASquare(dots, width, height, null));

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

        private static void Survey(Work work, float[] gap)
        {
            (work.LowRow, work.HighRow) = (Fine, 0);
            for (int i = 0; i < gap.Length; i++) if (gap[i] < 0f) (work.LowRow, work.HighRow) = (Math.Min(work.LowRow, i % Fine), Math.Max(work.HighRow, i % Fine));
            int tall = work.HighRow - work.LowRow;
            int Row(float up) => work.LowRow + (int)(up * tall);
            work.MiddleRow = (int)Middle(Enumerable.Range(0, gap.Length).Where(i => gap[i] < 0f && i % Fine > Row(0.5f) && i % Fine < Row(0.72f)).Select(i => (float)(i / Fine % Fine)));
            // As far as it is solid to both sides of the middle, from the head down: where that becomes wide are the shoulders.
            var wide = new int[Fine];
            for (int z = Row(0.55f); z <= Row(0.93f); z++)
            {
                bool Any(int y) => Enumerable.Range(1, Fine - 2).Any(x => gap[(x * Fine + y) * Fine + z] < 0f);
                for (int way = -1; way <= 1; way += 2) for (int y = work.MiddleRow; y > 0 && y < Fine - 1 && Any(y); y += way) wide[z]++;
            }
            int most = wide.Take(Row(0.8f)).Max(), shoulders = Row(0.93f);
            while (shoulders > Row(0.68f) && wide[shoulders] < 0.72f * most) shoulders--;
            work.Shoulders = Math.Clamp((shoulders - work.LowRow) / (float)tall, 0.7f, 0.85f);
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
                .Where(v => v.at.Z > work.Neck && MathF.Abs(v.at.Y) < .13f)
                .Select(v => work.Seen[v.i].X - v.at.Y * height));
            for (int i = 0; i < work.At.Count; i++)
            {
                var at = work.Upright[i];
                float blend = Soft(work.Neck - .1f, work.Neck - .04f, at.Z) * Soft(.16f, .10f, MathF.Abs(at.Y));
                var level = new Vector2(centre, work.Low.Y) + new Vector2(at.Y, at.Z) * height;
                work.Seen[i] = Vector2.Lerp(work.Seen[i], level, blend);
            }

            var normals = NormalsOf(work.At, work.Faces);
            work.Facing = work.At.Select((at, i) =>
                work.Upright[i].Z > work.Neck - .02f ? work.Normals[i].X : Vector3.Dot(normals[i], Vector3.Normalize(new Vector3(Eye, 0f, 0f) - at))).ToArray();
            work.IsArm = work.At.Select(corner => IsOn(work, corner, work.Arms[0]?.Has) + IsOn(work, corner, work.Arms[1]?.Has) > 0f).ToArray();
            NearestSkin(work);
            work.Painted = work.At.Select((at, i) => FromPicture(work, work.Seen[i], at.X, work.Facing[i], work.Upright[i].Z, work.IsArm[i])).ToArray();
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
            Straighten(work, cells);
            work.Upright = work.At.Select(work.Stand).ToArray();
            work.Normals = NormalsOf(work.Upright, work.Faces);
        }

        // It gives nearly all of them a crooked back, with the shoulders a hand's breadth behind the head. Each level goes forward by most of what
        // it lies behind the line from the feet to the head. A cloak lies behind as well, so it is never more than a little.
        private static void Straighten(Work work, List<Vector3> cells)
        {
            const float Most = 0.045f, Share = 0.8f;
            const int Reach = 7;
            var rows = new List<float>[101];
            foreach (var cell in cells)
            {
                var at = work.Stand(cell);
                if (MathF.Abs(at.Y) < 0.05f) (rows[Math.Clamp((int)MathF.Round(at.Z * 100f), 0, 100)] ??= new List<float>()).Add(at.X);
            }
            var middle = rows.Select(row =>
            {
                if (row == null || row.Count < 6) return 0f;
                row.Sort();
                return Math.Clamp((row[row.Count / 20] + row[row.Count - 1 - row.Count / 20]) / 2f, -Most, Most);
            }).ToArray();
            work.Bent = Enumerable.Range(0, 101).Select(i =>
            {
                float sum = 0f;
                for (int k = -Reach; k <= Reach; k++) sum += middle[Math.Clamp(i + k, 0, 100)];
                float up = i / 100f;
                return sum / (2 * Reach + 1) * Share * Soft(0.28f, 0.48f, up) * Soft(work.Neck + 0.05f, work.Neck - 0.03f, up);
            }).ToArray();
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
