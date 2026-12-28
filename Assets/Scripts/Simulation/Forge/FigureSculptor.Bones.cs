using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace EmberCrpg.Simulation.Forge
{
    /// <summary>
    /// Where a body bends. Whatever is solid from the hip down and hangs together with the feet is a leg, and a staff that stands beside
    /// them is not. Where no gap can be found between two feet it is a robe, and that has no knees.
    /// </summary>
    public static partial class FigureSculptor
    {
        private const float Hip = 0.5f, FromTheMiddle = 0.055f, Ankle = 0.04f, Knee = 0.52f, Neck = 0.86f;

        /// <summary>Shoulder, elbow and grasp point, in the same space for both the painted and the fitted mesh.</summary>
        public static Vector3 ArmJoint(int side, int joint)
            => new Vector3((side == 0 ? -1f : 1f) * (0.12f + 0.013f * joint), 0.795f - 0.165f * joint, 0f);

        // A staff beside the body must not start swinging. Look for a sleeve all the way from the shoulder to the wrist.
        private static bool HasSleeve(Vector3[] points, int side)
        {
            int strips = 0;
            foreach (var at in points)
            {
                float x = side == 0 ? -at.X : at.X;
                if (x < 0.126f || x > 0.185f || MathF.Abs(at.Z) > 0.085f || at.Y < 0.5f || at.Y >= 0.75f) continue;
                strips |= 1 << (int)((at.Y - 0.5f) * 20f);
                if (strips == 31) return true;
            }
            return false;
        }

        private static void GiveBones(Work work, Sculpture body)
        {
            // Whatever is solid from the hip down, piece by piece.
            var under = new bool[work.Inside.Length];
            var stands = new Dictionary<int, Vector3>();
            for (int i = 0; i < under.Length; i++)
            {
                if (!work.Inside[i]) continue;
                var at = work.Stand(Spot(i / (Fine * Fine), i / Fine % Fine, i % Fine));
                if (at.Z >= Hip + 0.05f) continue;
                under[i] = true;
                stands.Add(i, work.Out(at));
            }
            var (piece, spots) = Pieces(under);
            var legs = stands.Where(row => spots[piece[row.Key]] > spots.Max() * 0.3f).ToDictionary(row => row.Key, row => row.Value);
            var ground = legs.Values.Where(at => at.Y < 0.07f).ToList();

            float gap = Part(ground, out var left, out var right);
            body.Strides = gap > 1.6f * 2f * Room / (Fine - 1) / work.Tall;
            if (!body.Strides)
            {
                float low = ground.Min(at => at.X), high = ground.Max(at => at.X), quarter = (high - low) / 4f, ahead = Middle(ground.Select(at => at.Z));
                (left, right) = (new Vector3(low + quarter, 0f, ahead), new Vector3(high - quarter, 0f, ahead));
            }
            var hip = new[] { Middle(legs.Values.Where(at => at.Y > Hip - 0.02f).Select(at => at.X)), Middle(legs.Values.Where(at => at.Y > Hip - 0.02f).Select(at => at.Z)) };
            var middle = (new Vector3(hip[0], 0f, hip[1]) + (left + right) / 2f) / 2f;
            body.Soles = new[] { new Vector3(left.X, 0f, left.Z), new Vector3(right.X, 0f, right.Z) };
            var hips = new[] { new Vector3(middle.X - FromTheMiddle, Hip, middle.Z), new Vector3(middle.X + FromTheMiddle, Hip, middle.Z) };
            var ankles = body.Soles.Select(sole => sole + new Vector3(0f, Ankle, 0f)).ToArray();
            body.Joints = new[]
            {
                new Vector3(0f, Hip, 0f), new Vector3(0f, Neck, 0f), hips[0], Vector3.Lerp(hips[0], ankles[0], Knee),
                hips[1], Vector3.Lerp(hips[1], ankles[1], Knee), ArmJoint(0, 0), ArmJoint(0, 1), ArmJoint(1, 0), ArmJoint(1, 1),
            };
            bool leftSleeve = HasSleeve(body.Points, 0), rightSleeve = HasSleeve(body.Points, 1);

            int count = body.Points.Length;
            (body.Bones, body.Shares) = (new Vector4[count], new Vector4[count]);
            for (int i = 0; i < count; i++)
            {
                var at = body.Points[i];
                if ((at.X < 0 ? leftSleeve : rightSleeve) && at.Y >= 0.41f && at.Y < 0.84f)
                {
                    float x = MathF.Abs(at.X);
                    float sleeve = Soft(0.099f, 0.125f, x) * Soft(0.41f, 0.447f, at.Y) * Soft(0.84f, 0.78f, at.Y);
                    if (sleeve > 0f && x < 0.205f && MathF.Abs(at.Z) < 0.115f)
                    {
                        int arm = Sculpture.FirstArm + (at.X < 0f ? 0 : 2);
                        float lower = Soft(0.66f, 0.60f, at.Y);
                        body.Bones[i] = new Vector4(arm, arm + 1, Sculpture.Trunk, 0f);
                        body.Shares[i] = new Vector4(sleeve * (1f - lower), sleeve * lower, 1f - sleeve, 0f);
                        continue;
                    }
                }
                if (at.Y > Hip + 0.05f || !IsLeg(work.At[work.Corners[i]], legs))
                {
                    float head = Soft(Neck - 0.025f, Neck + 0.025f, at.Y);
                    (body.Bones[i], body.Shares[i]) = (new Vector4(Sculpture.Trunk, Sculpture.Head, 0f, 0f), new Vector4(1f - head, head, 0f, 0f));
                    continue;
                }
                var (one, along) = Off(at, hips[0], ankles[0]);
                var (other, further) = Off(at, hips[1], ankles[1]);
                float rightly = 1f / (1f + MathF.Exp(Math.Clamp((other - one) / (body.Strides ? 0.012f : 0.05f), -30f, 30f))), down = Soft(0f, 1f, (Hip + 0.03f - at.Y) / 0.14f);
                int leg = Sculpture.FirstLeg + (rightly > 0.5f ? 2 : 0), across = Sculpture.FirstLeg + (rightly > 0.5f ? 0 : 2);
                float most = Math.Max(rightly, 1f - rightly), bent = body.Strides ? Soft(0.44f, 0.6f, rightly > 0.5f ? further : along) : 0f;
                body.Bones[i] = new Vector4(Sculpture.Trunk, leg, leg + 1, across);
                body.Shares[i] = new Vector4(1f - down, down * most * (1f - bent), down * most * bent, down * (1f - most));
            }
        }

        // The two feet, and how far they are apart. Who was painted from the side has one of them behind the other.
        private static float Part(List<Vector3> ground, out Vector3 left, out Vector3 right)
        {
            float widest = float.MinValue;
            (left, right) = (Vector3.Zero, Vector3.Zero);
            for (int degrees = -60; degrees <= 60; degrees += 15)
            {
                var way = new Vector3(MathF.Cos(degrees * MathF.PI / 180f), 0f, MathF.Sin(degrees * MathF.PI / 180f));
                var row = ground.OrderBy(at => Vector3.Dot(at, way)).ToList();
                // The widest gap with a fair part of them on either side. Who takes a step stands on the toes of one foot.
                for (int i = row.Count / 8; i < row.Count - row.Count / 8; i++)
                {
                    float gap = i == 0 ? 0f : Vector3.Dot(row[i] - row[i - 1], way);
                    if (gap <= widest) continue;
                    widest = gap;
                    Vector3 one = Centre(row.Take(i)), other = Centre(row.Skip(i));
                    (left, right) = one.X < other.X ? (one, other) : (other, one);
                }
            }
            return widest;
        }

        private static Vector3 Centre(IEnumerable<Vector3> of)
        {
            var row = of.ToList();
            return new Vector3(Middle(row.Select(at => at.X)), 0f, Middle(row.Select(at => at.Z)));
        }

        private static bool IsLeg(Vector3 corner, Dictionary<int, Vector3> legs)
        {
            var at = (corner + new Vector3(Room)) * ((Fine - 1) / (2f * Room));
            int x = (int)MathF.Round(at.X), y = (int)MathF.Round(at.Y), z = (int)MathF.Round(at.Z);
            for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) for (int dz = -1; dz <= 1; dz++)
                if (legs.ContainsKey(((x + dx) * Fine + y + dy) * Fine + z + dz)) return true;
            return false;
        }

        // How far a spot is from a leg, and how far down along it.
        private static (float Off, float Along) Off(Vector3 at, Vector3 hip, Vector3 ankle)
        {
            float along = Math.Clamp(Vector3.Dot(at - hip, ankle - hip) / (ankle - hip).LengthSquared(), 0f, 1f);
            return (Vector3.Distance(at, Vector3.Lerp(hip, ankle, along)), along);
        }
    }
}
