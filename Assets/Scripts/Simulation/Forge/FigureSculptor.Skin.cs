using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace EmberCrpg.Simulation.Forge
{
    /// <summary>From how solid the room is to a closed skin of triangles.</summary>
    public static partial class FigureSculptor
    {
        // How far every spot of the room is from the skin, less than nought inside. First the model is asked about every second one, then about
        // whatever lies round those that are solid or nearly so. All the rest is air.
        private static float[] Gaps(Work work, IFigureShape shape)
        {
            var gap = new float[Fine * Fine * Fine];
            Array.Fill(gap, Far);
            void Ask(List<int> which)
            {
                var solid = shape.Ask(which.Select(i => Spot(i / (Fine * Fine), i / Fine % Fine, i % Fine)).ToList()).Solid;
                for (int i = 0; i < which.Count; i++) gap[which[i]] = Math.Clamp(Skin - solid[i], -Far, Far);
            }
            var rough = new List<int>();
            for (int x = 1; x < Fine - 1; x += 2) for (int y = 1; y < Fine - 1; y += 2) for (int z = 1; z < Fine - 1; z += 2) rough.Add((x * Fine + y) * Fine + z);
            Ask(rough);
            var near = new HashSet<int>();
            foreach (int i in rough)
            {
                if (gap[i] > 2f) continue;
                int x = i / (Fine * Fine), y = i / Fine % Fine, z = i % Fine;
                for (int dx = Math.Max(1, x - 2); dx <= Math.Min(Fine - 2, x + 2); dx++)
                    for (int dy = Math.Max(1, y - 2); dy <= Math.Min(Fine - 2, y + 2); dy++)
                        for (int dz = Math.Max(1, z - 2); dz <= Math.Min(Fine - 2, z + 2); dz++)
                            if (dx % 2 == 0 || dy % 2 == 0 || dz % 2 == 0) near.Add((dx * Fine + dy) * Fine + dz);
            }
            Ask(near.ToList());

            // Crumbs in the air belong to nobody.
            var (piece, cells) = Pieces(gap.Select(far => far < 0f).ToArray());
            int most = cells.Count == 0 ? 0 : cells.Max();
            for (int i = 0; i < gap.Length; i++) if (piece[i] >= 0 && cells[piece[i]] < most * 0.03f) gap[i] = 0.5f;
            work.Inside = gap.Select(far => far < 0f).ToArray();
            return gap;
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
            var at = new Dictionary<int, int>();
            int[] steps = { Fine * Fine, Fine, 1 };
            for (int x = 0; x < Fine - 1; x++) for (int y = 0; y < Fine - 1; y++) for (int z = 0; z < Fine - 1; z++)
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
            for (int here = 0; here < gap.Length - Fine * Fine; here++) // what is solid keeps away from the end of the room, so there is a cell on every side
                for (int axis = 0; axis < 3; axis++)
                {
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
