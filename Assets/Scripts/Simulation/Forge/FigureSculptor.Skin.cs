using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace EmberCrpg.Simulation.Forge
{
    /// <summary>From how solid the room is to a closed skin of triangles.</summary>
    public static partial class FigureSculptor
    {
        // How far every spot of the room is from the skin, less than nought inside. Asking the model is what takes the time. So it is asked about
        // every fourth spot, then about every second one where something may be near, and at last about those between that the skin runs through.
        private static float[] Gaps(Work work, IFigureShape shape)
        {
            const int Last = Fine - 3; // counted from the first spot that is not the end of the room
            const float Near = 5.5f, Deep = -1.5f, Air = 2f;
            var gap = new float[Fine * Fine * Fine];
            Array.Fill(gap, Far);
            int At(int x, int y, int z) => ((x + 1) * Fine + y + 1) * Fine + z + 1;
            void Ask(List<int> which)
            {
                var solid = shape.Ask(which.Select(i => Spot(i / (Fine * Fine), i / Fine % Fine, i % Fine)).ToList()).Solid;
                for (int i = 0; i < which.Count; i++) gap[which[i]] = Math.Clamp(Skin - solid[i], -Far, Far);
            }
            var some = new List<int>();
            for (int x = 0; x <= Last; x += 4) for (int y = 0; y <= Last; y += 4) for (int z = 0; z <= Last; z += 4) some.Add(At(x, y, z));
            Ask(some);
            for (int step = 4; step > 1; step /= 2)
            {
                some.Clear();
                int half = step / 2;
                for (int x = 0; x < Last; x += step) for (int y = 0; y < Last; y += step) for (int z = 0; z < Last; z += step)
                {
                    float least = Far, top = -Far;
                    for (int k = 0; k < 8; k++)
                    {
                        float corner = gap[At(x + (k & 1) * step, y + (k >> 1 & 1) * step, z + (k >> 2) * step)];
                        (least, top) = (Math.Min(least, corner), Math.Max(top, corner));
                    }
                    if (least > (step == 4 ? Near : Air)) continue;
                    // The new spots of this cell: in its middle, on its sides and on its edges. Each may belong to several cells and is asked about once.
                    for (int k = 1; k < 27; k++)
                    {
                        int dx = k % 3, dy = k / 3 % 3, dz = k / 9;
                        if (dx != 1 && dy != 1 && dz != 1) continue;
                        int i = At(x + dx * half, y + dy * half, z + dz * half);
                        if (gap[i] != Far) continue;
                        if (step == 2 && top < Deep) gap[i] = top;
                        else
                        {
                            gap[i] = Far - 0.001f;
                            some.Add(i);
                        }
                    }
                }
                Ask(some);
            }

            DropCrumbs(gap, 0.03f);
            return gap;
        }

        // Crumbs in the air belong to nobody.
        private static void DropCrumbs(float[] gap, float share)
        {
            var (piece, cells) = Pieces(gap.Select(far => far < 0f).ToArray());
            int most = cells.Count == 0 ? 0 : cells.Max();
            for (int i = 0; i < gap.Length; i++) if (piece[i] >= 0 && cells[piece[i]] < most * share) gap[i] = 0.5f;
        }

        // The model puts thin flakes and thorns on faces, where the painter drew eyes. What is thinner than a spot or two goes, and a brim stays.
        private static void Calm(float[] gap, int from, int to, float reach)
        {
            var share = Enumerable.Range(-3, 7).Select(k => MathF.Exp(-k * k / (2f * reach * reach))).ToArray();
            float all = share.Sum();
            var (low, high) = BoxOf(gap);
            (low[2], high[2]) = (Math.Max(low[2], from), Math.Min(high[2], to));
            // With as many spots more on every side as one looks to.
            int wide = high[0] - low[0] + 7, deep = high[1] - low[1] + 7, tall = high[2] - low[2] + 7;
            int There(int x, int y, int z) => ((Math.Clamp(low[0] + x - 3, 0, Fine - 1)) * Fine + Math.Clamp(low[1] + y - 3, 0, Fine - 1)) * Fine + Math.Clamp(low[2] + z - 3, 0, Fine - 1);
            var now = new float[wide * deep * tall];
            for (int x = 0; x < wide; x++) for (int y = 0; y < deep; y++) for (int z = 0; z < tall; z++) now[(x * deep + y) * tall + z] = Math.Clamp(gap[There(x, y, z)], -2f, 2f);
            foreach (int step in new[] { deep * tall, tall, 1 })
            {
                var next = (float[])now.Clone();
                for (int x = 3; x < wide - 3; x++) for (int y = 3; y < deep - 3; y++) for (int z = 3; z < tall - 3; z++)
                {
                    int i = (x * deep + y) * tall + z;
                    float sum = 0f;
                    for (int k = -3; k <= 3; k++) sum += now[i + k * step] * share[k + 3];
                    next[i] = sum / all;
                }
                now = next;
            }
            for (int x = 3; x < wide - 3; x++) for (int y = 3; y < deep - 3; y++) for (int z = 3; z < tall - 3; z++) gap[There(x, y, z)] = now[(x * deep + y) * tall + z];
        }

        // The box round all that is solid, two spots larger on every side: along the depth, from left to right and up.
        private static (int[] Low, int[] High) BoxOf(float[] gap)
        {
            int[] low = { Fine, Fine, Fine }, high = { 0, 0, 0 };
            for (int i = 0; i < gap.Length; i++)
            {
                if (gap[i] >= 0f) continue;
                int x = i / (Fine * Fine), y = i / Fine % Fine, z = i % Fine;
                (low[0], low[1], low[2]) = (Math.Min(low[0], x), Math.Min(low[1], y), Math.Min(low[2], z));
                (high[0], high[1], high[2]) = (Math.Max(high[0], x), Math.Max(high[1], y), Math.Max(high[2], z));
            }
            for (int axis = 0; axis < 3; axis++) (low[axis], high[axis]) = (Math.Max(1, low[axis] - 2), Math.Min(Fine - 2, high[axis] + 2));
            return (low, high);
        }

        // Which piece every solid spot belongs to, less than nought for air, and how many spots each piece has. Nothing solid touches the end of the room.
        private static (int[] Piece, List<int> Spots) Pieces(bool[] solid)
        {
            var piece = new int[solid.Length];
            Array.Fill(piece, -1);
            var spots = new List<int>();
            var next = new Stack<int>();
            int[] steps = { 1, -1, Fine, -Fine, Fine * Fine, -Fine * Fine };
            for (int start = 0; start < solid.Length; start++)
            {
                if (!solid[start] || piece[start] >= 0) continue;
                int count = 0;
                piece[start] = spots.Count;
                next.Push(start);
                while (next.Count > 0)
                {
                    int here = next.Pop();
                    count++;
                    foreach (int step in steps)
                    {
                        int there = here + step;
                        if (!solid[there] || piece[there] >= 0) continue;
                        piece[there] = spots.Count;
                        next.Push(there);
                    }
                }
                spots.Add(count);
            }
            return (piece, spots);
        }

        // One corner in each cell the skin runs through, and two faces between the four cells round every edge it cuts. So it is closed.
        private static void Net(float[] gap, List<Vector3> corners, List<int> faces)
        {
            var (low, high) = BoxOf(gap);
            var at = new Dictionary<int, int>();
            int[] steps = { Fine * Fine, Fine, 1 };
            for (int x = low[0]; x < high[0]; x++) for (int y = low[1]; y < high[1]; y++) for (int z = low[2]; z < high[2]; z++)
            {
                int cell = (x * Fine + y) * Fine + z, cuts = 0;
                var sum = Vector3.Zero;
                for (int axis = 0; axis < 3; axis++)
                    for (int corner = 0; corner < 4; corner++)
                    {
                        int from = cell + (corner & 1) * steps[(axis + 1) % 3] + (corner >> 1) * steps[(axis + 2) % 3];
                        float one = gap[from], other = gap[from + steps[axis]];
                        if (one < 0f == other < 0f) continue;
                        var spot = new float[3];
                        (spot[axis], spot[(axis + 1) % 3], spot[(axis + 2) % 3]) = (one / (one - other), corner & 1, corner >> 1);
                        sum += new Vector3(spot[0], spot[1], spot[2]);
                        cuts++;
                    }
                if (cuts == 0) continue;
                at[cell] = corners.Count;
                sum /= cuts;
                corners.Add(Spot(x + sum.X, y + sum.Y, z + sum.Z));
            }
            for (int x = low[0]; x < high[0]; x++) for (int y = low[1]; y < high[1]; y++) for (int z = low[2]; z < high[2]; z++) // what is solid keeps away from the end of the room, so there is a cell on every side
                for (int axis = 0; axis < 3; axis++)
                {
                    int here = (x * Fine + y) * Fine + z;
                    bool inside = gap[here] < 0f;
                    if (inside == gap[here + steps[axis]] < 0f) continue;
                    int one = steps[(axis + 1) % 3], other = steps[(axis + 2) % 3];
                    int a = at[here], b = at[here - one], c = at[here - one - other], d = at[here - other];
                    if (!inside) (b, d) = (d, b); // it looks the other way
                    faces.AddRange(new[] { a, b, c, a, c, d });
                }
        }

        // Takes the steps out of it. Every second round pushes back what the one before has pulled in.
        private static void Smooth(List<Vector3> corners, List<int> faces, int rounds)
        {
            for (int round = 0; round < rounds * 2; round++)
            {
                var middle = Around(corners, faces);
                for (int i = 0; i < corners.Count; i++) corners[i] += (middle[i] - corners[i]) * (round % 2 == 0 ? 0.5f : -0.53f);
            }
        }

        // The mean of what the neighbours of each corner have.
        private static Vector3[] Around(IReadOnlyList<Vector3> of, List<int> faces)
        {
            var sum = new Vector3[of.Count];
            var count = new int[of.Count];
            for (int i = 0; i < faces.Count; i++)
            {
                int one = faces[i], other = faces[i % 3 == 2 ? i - 2 : i + 1];
                (sum[one], sum[other]) = (sum[one] + of[other], sum[other] + of[one]);
                count[one]++;
                count[other]++;
            }
            for (int i = 0; i < sum.Length; i++) sum[i] = count[i] == 0 ? of[i] : sum[i] / count[i];
            return sum;
        }

        private static Vector3[] NormalsOf(IReadOnlyList<Vector3> corners, List<int> faces)
        {
            var normals = new Vector3[corners.Count];
            for (int i = 0; i < faces.Count; i += 3)
            {
                var way = Vector3.Cross(corners[faces[i + 1]] - corners[faces[i]], corners[faces[i + 2]] - corners[faces[i]]);
                for (int k = 0; k < 3; k++) normals[faces[i + k]] += way;
            }
            for (int i = 0; i < normals.Length; i++) normals[i] /= normals[i].Length() + 1e-12f;
            return normals;
        }
    }
}
