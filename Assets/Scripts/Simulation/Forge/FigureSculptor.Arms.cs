using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace EmberCrpg.Simulation.Forge
{
    /// <summary>
    /// The arms that hang at the sides. The model sees them grown together with the coat. On every level of the room what is too narrow to
    /// be trunk is a lobe of it, and lobes that lie under each other from the armpit down are an arm. It is set free there. A hand in a
    /// pocket or on a book ends in the trunk, a staff ends on the ground, and a wide sleeve is no lobe: those arms belong to the trunk.
    /// </summary>
    public static partial class FigureSculptor
    {
        // In parts of how high the shoulders are.
        private const float Armpit = 0.925f, ElbowUp = 0.77f, LowestHand = 0.39f, HighestHand = 0.7f;
        private const float ElbowAt = 0.43f, PalmAt = 0.88f; // on the way from the shoulder to the finger tips
        private const int Speck = (Fine - 1) * (Fine - 1) / 5000; // spots of a level. What is smaller is no arm
        private const float TooNarrow = 0.6f; // of the widest circle that fits into the trunk there
        private static readonly int[] Beside = { 1, -1, Fine, -Fine };

        private sealed class Arm
        {
            public bool[] Has; // which spots of the room are part of it
            public Vector3 Shoulder, Elbow, Hand; // in the room of the model
        }

        // One level of the room: what is solid there, and which lobe each spot belongs to, less than nought for the trunk and for air.
        private sealed class Level
        {
            public bool[] Solid;
            public int[] Lobe;
            public List<(int Area, float Aside, float Neck)> Lobes = new List<(int, float, float)>(); // how thick it is where it hangs on, in parts of its own thickness
        }

        /// <param name="side">Less than nought for the left of the picture.</param>
        /// <returns>Null for an arm that belongs to the trunk.</returns>
        private static Arm FreeArm(Work work, float[] gap, Level[] levels, int side)
        {
            // Down from the armpit, each time to the lobe under the last one.
            var way = new List<(int Level, int Lobe)>();
            for (int at = 0, missed = 0; at < levels.Length && missed < 4; at++)
            {
                int lobe = way.Count == 0 ? Outermost(levels[at], side) : Under(levels[way[way.Count - 1].Level], way[way.Count - 1].Lobe, levels[at]);
                if (lobe >= 0) way.Add((at, lobe));
                missed = lobe >= 0 || way.Count == 0 ? 0 : missed + 1;
            }
            float Up(int level) => Armpit - level / (work.Shoulders * (work.HighRow - work.LowRow));
            (int Area, float Aside, float Neck) Of((int Level, int Lobe) on) => levels[on.Level].Lobes[on.Lobe];
            int all = way.Count, hand = way.FindLastIndex(on => Of(on).Area >= Speck);
            if (hand < 0 || Up(way[0].Level) < ElbowUp + 0.05f) return null;
            // What goes on below the hand is a staff. It stays with the hand, and not with the boot it stands beside.
            if (Up(way[all - 1].Level) < LowestHand)
            {
                var thin = way.Where(on => Up(on.Level) < HighestHand && Of(on).Area < 4 * Speck).ToList();
                if (thin.Count > 0.7f * way.Count(on => Up(on.Level) < HighestHand)) Take(work, levels, thin, work.Staff ??= new bool[gap.Length]);
                return null;
            }
            if (Up(way[hand].Level) > HighestHand) return null;
            way.RemoveRange(hand + 1, all - 1 - hand);
            var (last, end) = way[hand];
            // A hand hangs in the air. One in a pocket stands on the coat, and one on the hip is nearer to the middle than its elbow.
            int stands = 0;
            for (int i = 0; i < levels[last].Lobe.Length; i++) if (levels[last].Lobe[i] == end && levels[last + 1].Solid[i]) stands++;
            var below = way.Where(on => Up(on.Level) < ElbowUp + 0.07f).Select(on => Of(on).Neck).ToList();
            float palm = way.Skip(way.Count - 5).Average(on => Of(on).Aside * side), elbow = way.Where(on => Up(on.Level) > ElbowUp - 0.03f && Up(on.Level) < ElbowUp + 0.03f).Select(on => Of(on).Aside * side).DefaultIfEmpty(9f).Average();
            if (stands > 0.5f * levels[last].Lobes[end].Area || palm < elbow - 0.02f || below.Count == 0 || below.Count(neck => neck < 1f) < 0.6f * below.Count) return null;

            var arm = new Arm { Has = new bool[gap.Length] };
            var line = Take(work, levels, way, arm.Has);
            // Under the armpit a sleeve may still be one with the coat. It is set free from where it is round.
            int free = way.FindIndex(on => Of(on).Neck < 1f);
            SetFree(arm.Has, gap, TopLevel(work) - way[free].Level);

            // Where it turns: under the shoulder, and as far down as the bones of an arm are long.
            arm.Shoulder = new Vector3(line[0].X, line[0].Y - side * 0.012f, Spot(0f, 0f, work.LowRow + work.Shoulders * (work.HighRow - work.LowRow)).Z);
            line.Insert(0, arm.Shoulder);
            (arm.Elbow, arm.Hand) = (Along(line, ElbowAt), Along(line, PalmAt));
            return arm;
        }

        // Marks all spots of those lobes. Returns the middle of each.
        private static List<Vector3> Take(Work work, Level[] levels, List<(int Level, int Lobe)> way, bool[] has)
        {
            var line = new List<Vector3>();
            int top = TopLevel(work);
            foreach (var (level, lobe) in way)
            {
                var sum = Vector3.Zero;
                int count = 0;
                for (int i = 0; i < levels[level].Lobe.Length; i++)
                    if (levels[level].Lobe[i] == lobe) (has[i * Fine + top - level], sum, count) = (true, sum + Spot(i / Fine, i % Fine, top - level), count + 1);
                line.Add(sum / count);
            }
            return line;
        }

        // Takes the outermost spots away where it touches the rest, or both would share a corner of the skin and pull at it.
        private static void SetFree(bool[] has, float[] gap, int top)
        {
            for (int i = 0; i < gap.Length; i++)
            {
                if (!has[i] || i % Fine > top) continue;
                for (int k = 0; k < 27; k++)
                {
                    int up = k % 3 - 1, near = i + ((k / 9 - 1) * Fine + k / 3 % 3 - 1) * Fine + up;
                    if (gap[near] >= 0f || has[near] || up > 0 && i % Fine > top - 3) continue; // there it hangs on
                    (gap[i], has[i]) = (0.7f, false);
                    break;
                }
            }
        }

        private static Vector3 Along(List<Vector3> line, float share)
        {
            float length = 0f;
            for (int i = 1; i < line.Count; i++) length += Vector3.Distance(line[i], line[i - 1]);
            length *= share;
            for (int i = 1; i < line.Count; i++)
            {
                float step = Vector3.Distance(line[i], line[i - 1]);
                if (length <= step) return Vector3.Lerp(line[i - 1], line[i], length / Math.Max(step, 1e-6f));
                length -= step;
            }
            return line[line.Count - 1];
        }

        private static int Outermost(Level level, int side)
        {
            int best = -1;
            for (int i = 0; i < level.Lobes.Count; i++)
                if (level.Lobes[i].Area >= Speck && level.Lobes[i].Aside * side > 0.06f && (best < 0 || level.Lobes[i].Aside * side > level.Lobes[best].Aside * side)) best = i;
            return best;
        }

        // The lobe that shares the most spots with the one above it.
        private static int Under(Level above, int lobe, Level level)
        {
            var shared = new int[level.Lobes.Count];
            for (int i = 0; i < level.Lobe.Length; i++) if (level.Lobe[i] >= 0 && above.Lobe[i] == lobe) shared[level.Lobe[i]]++;
            int best = Array.IndexOf(shared, shared.DefaultIfEmpty(0).Max());
            return best < 0 || shared[best] * 3 < Math.Min(above.Lobes[lobe].Area, level.Lobes[best].Area) ? -1 : best;
        }

        private static int TopLevel(Work work) => work.LowRow + (int)MathF.Round(Armpit * work.Shoulders * (work.HighRow - work.LowRow));

        /// <summary>All levels from the armpit down to the ground.</summary>
        private static Level[] Levels(Work work, float[] gap)
        {
            int top = TopLevel(work);
            return Enumerable.Range(0, top - work.LowRow + 1).Select(level => LevelOf(work, gap, top - level)).ToArray();
        }

        private static Level LevelOf(Work work, float[] gap, int z)
        {
            var level = new Level { Solid = new bool[Fine * Fine], Lobe = new int[Fine * Fine] };
            for (int i = 0; i < level.Solid.Length; i++) level.Solid[i] = gap[i * Fine + z] < 0f;
            var inside = Distance(level.Solid);
            float narrow = inside.Max() * TooNarrow;
            var around = Distance(inside.Select(far => far <= narrow).ToArray()); // to the core of the trunk
            Array.Fill(level.Lobe, -1);
            var next = new Stack<int>();
            for (int start = 0; start < level.Solid.Length; start++)
            {
                bool Is(int i) => level.Solid[i] && around[i] > narrow + 0.5f;
                if (!Is(start) || level.Lobe[start] >= 0) continue;
                int number = level.Lobes.Count, area = 0;
                float aside = 0f, thick = 0f, neck = 0f;
                level.Lobe[start] = number;
                next.Push(start);
                while (next.Count > 0)
                {
                    int here = next.Pop();
                    (area, aside, thick) = (area + 1, aside + here % Fine - work.MiddleRow, Math.Max(thick, inside[here]));
                    foreach (int step in Beside)
                    {
                        int there = here + step;
                        if (!level.Solid[there] || level.Lobe[there] == number) continue;
                        if (!Is(there)) neck = Math.Max(neck, inside[there]);
                        else if (level.Lobe[there] < 0)
                        {
                            level.Lobe[there] = number;
                            next.Push(there);
                        }
                    }
                }
                level.Lobes.Add((area, aside / area / (work.HighRow - work.LowRow), neck / thick));
            }
            return level;
        }

        // How far each spot of a level is from the next one that is not in it, in spots.
        private static float[] Distance(bool[] within)
        {
            const float Slant = 1.41421f;
            var far = within.Select(is_ => is_ ? 1e6f : 0f).ToArray();
            for (int pass = 0; pass < 2; pass++)
                for (int k = Fine + 1; k < far.Length - Fine - 1; k++)
                {
                    int i = pass == 0 ? k : far.Length - 1 - k, back = pass == 0 ? -1 : 1;
                    if (far[i] == 0f) continue;
                    far[i] = Math.Min(far[i], Math.Min(Math.Min(far[i + back], far[i + back * Fine]) + 1f, Math.Min(far[i + back * (Fine + 1)], far[i + back * (Fine - 1)]) + Slant));
                }
            return far;
        }
    }
}
