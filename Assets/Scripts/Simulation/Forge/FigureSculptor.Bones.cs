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
        private const float FromTheMiddle = 0.055f, Ankle = 0.04f, Knee = 0.52f;

        private static void GiveBones(Work work, Sculpture body)
        {
            float hipAt = work.Hip, neckAt = work.Neck, chestAt = work.Shoulders * 0.78f;
            // Whatever is solid from the hip down, piece by piece.
            var under = new bool[work.Inside.Length];
            var stands = new Dictionary<int, Vector3>();
            for (int i = 0; i < under.Length; i++)
            {
                if (!work.Inside[i]) continue;
                var at = work.Stand(Spot(i / (Fine * Fine), i / Fine % Fine, i % Fine));
                if (at.Z >= hipAt + 0.05f) continue;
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
            var hip = new[] { Middle(legs.Values.Where(at => at.Y > hipAt - 0.02f).Select(at => at.X)), Middle(legs.Values.Where(at => at.Y > hipAt - 0.02f).Select(at => at.Z)) };
            var middle = (new Vector3(hip[0], 0f, hip[1]) + (left + right) / 2f) / 2f;
            body.Soles = new[] { new Vector3(left.X, 0f, left.Z), new Vector3(right.X, 0f, right.Z) };
            var hips = new[] { new Vector3(middle.X - FromTheMiddle, hipAt, middle.Z), new Vector3(middle.X + FromTheMiddle, hipAt, middle.Z) };
            var ankles = body.Soles.Select(sole => sole + new Vector3(0f, Ankle, 0f)).ToArray();
            float DepthAt(float up) => Middle(DepthsAt(work, up));
            var joints = new List<Vector3> { new Vector3(0f, hipAt, 0f), new Vector3(0f, neckAt, DepthAt(neckAt)), hips[0], Vector3.Lerp(hips[0], ankles[0], Knee), hips[1], Vector3.Lerp(hips[1], ankles[1], Knee) };
            body.Hands = new Vector3[2];
            for (int side = 0; side < 2; side++)
            {
                var arm = work.Arms[side];
                float aside = side == 0 ? -1f : 1f;
                joints.Add(arm != null ? work.Out(work.Stand(arm.Shoulder)) : new Vector3(0.12f * aside, work.Shoulders, 0f));
                joints.Add(arm != null ? work.Out(work.Stand(arm.Elbow)) : new Vector3(0.14f * aside, work.Shoulders * ElbowUp, 0f));
                body.Hands[side] = arm != null ? work.Out(work.Stand(arm.Hand)) : new Vector3(0.15f * aside, work.Shoulders * 0.58f, 0.03f);
            }
            joints.Add(new Vector3(0f, chestAt, DepthAt(chestAt)));
            body.Joints = joints.ToArray();
            body.Swings = work.Arms.Select(arm => arm != null).ToArray();

            var skin = work.Upright.Select(work.Out).ToArray();
            var isLeg = work.At.Select(corner => IsLeg(corner, legs) && IsOn(work, corner, work.Staff) == 0f).ToArray();
            // Which arm and which leg a corner is on. Softened from corner to corner, so that what turns goes over into what stays, and only where the two hang together.
            var arms = Soften(work.At.Select(corner => new Vector3(IsOn(work, corner, work.Arms[0]?.Has), IsOn(work, corner, work.Arms[1]?.Has), 0f)).ToArray(), work.Faces, 14);
            var sides = Soften(skin.Select(spot => new Vector3(Off(spot, hips[0], ankles[0]).Off < Off(spot, hips[1], ankles[1]).Off ? 0f : 1f, 0f, 0f)).ToArray(), work.Faces, body.Strides ? 24 : 40);

            int count = body.Points.Length;
            (body.Bones, body.Shares) = (new Vector4[count], new Vector4[count]);
            var share = new float[body.Joints.Length];
            for (int i = 0; i < count; i++)
            {
                int corner = work.Corners[i];
                var spot = skin[corner];
                Array.Clear(share, 0, share.Length);
                float rest = 1f;
                for (int side = 0; side < 2; side++)
                {
                    float on = side == 0 ? arms[corner].X : arms[corner].Y;
                    if (on < 0.004f) continue;
                    Vector3 shoulder = body.Joints[Sculpture.FirstArm + side * 2], elbow = body.Joints[Sculpture.FirstArm + side * 2 + 1];
                    float lower = Soft(-0.035f, 0.035f, Vector3.Dot(spot - elbow, Vector3.Normalize(Vector3.Normalize(elbow - shoulder) + Vector3.Normalize(body.Hands[side] - elbow))));
                    share[Sculpture.FirstArm + side * 2] = on * (1f - lower);
                    share[Sculpture.FirstArm + side * 2 + 1] = on * lower;
                    rest -= on;
                }
                float down = isLeg[corner] ? Soft(hipAt + 0.03f, hipAt - 0.11f, spot.Y) : 0f;
                if (down > 0f)
                {
                    float other = sides[corner].X;
                    for (int leg = 0; leg < 2; leg++)
                    {
                        float on = rest * down * (leg == 0 ? 1f - other : other), bent = body.Strides ? Soft(0.44f, 0.6f, Off(spot, hips[leg], ankles[leg]).Along) : 0f;
                        share[Sculpture.FirstLeg + leg * 2] += on * (1f - bent);
                        share[Sculpture.FirstLeg + leg * 2 + 1] += on * bent;
                    }
                }
                float chest = Soft(chestAt - 0.07f, chestAt + 0.12f, spot.Y), head = Soft(neckAt - 0.025f, neckAt + 0.025f, spot.Y) * Soft(0.21f, 0.16f, MathF.Abs(spot.X)); // a raised hand is not part of it
                rest *= 1f - down;
                share[Sculpture.Trunk] += rest * (1f - chest);
                share[Sculpture.Chest] += rest * chest * (1f - head);
                share[Sculpture.Head] += rest * chest * head;
                (body.Bones[i], body.Shares[i]) = Heaviest(share);
            }
            if (body.Strides) ShortenFeet(body);
        }

        // A painter who looks down a little shows the boots from above, and the model takes that for boots as long as an arm. From the shin to
        // the toes nobody has more than an eighth of their height.
        private static void ShortenFeet(Sculpture body)
        {
            const float Longest = 0.115f, Heel = 0.02f;
            for (int leg = 0; leg < 2; leg++)
            {
                int shin = Sculpture.FirstLeg + leg * 2 + 1;
                var its = Enumerable.Range(0, body.Points.Length).Where(i => body.Points[i].Y < 0.16f && body.Bones[i].X == shin && body.Shares[i].X > 0.6f).ToList();
                var foot = its.Where(i => body.Points[i].Y < 0.05f).ToList();
                if (foot.Count < 4) continue;
                // The shin stands over its foot. What hangs behind it at that height is a cloak.
                float left = foot.Min(i => body.Points[i].X), right = foot.Max(i => body.Points[i].X), heel = foot.Min(i => body.Points[i].Z), tip = foot.Max(i => body.Points[i].Z);
                var above = its.Where(i => body.Points[i] is var at && at.Y > 0.1f && at.X > left && at.X < right && at.Z > heel && at.Z < tip).ToList();
                if (above.Count < 4) continue;
                float x = Middle(above.Select(i => body.Points[i].X)), z = Middle(above.Select(i => body.Points[i].Z));
                var way = new Vector3(foot.Average(i => body.Points[i].X) - x, 0f, foot.Average(i => body.Points[i].Z) - z);
                if (way.Length() < 0.01f) continue;
                way = Vector3.Normalize(way);
                float Ahead(int i) => (body.Points[i].X - x) * way.X + (body.Points[i].Z - z) * way.Z;
                float toes = foot.Max(Ahead);
                if (toes <= Longest) continue;
                foreach (int i in its)
                {
                    float ahead = Ahead(i);
                    if (ahead > Heel) body.Points[i] -= way * ((ahead - Heel) * (1f - (Longest - Heel) / (toes - Heel)) * Soft(0.13f, 0.07f, body.Points[i].Y));
                }
            }
        }

        // The four that carry the most, and together they carry all of it.
        private static (Vector4 Bones, Vector4 Shares) Heaviest(float[] share)
        {
            var most = Enumerable.Range(0, share.Length).OrderByDescending(bone => share[bone]).Take(4).ToArray();
            var shares = new Vector4(share[most[0]], share[most[1]], share[most[2]], share[most[3]]);
            return (new Vector4(most[0], most[1], most[2], most[3]), shares / Vector4.Dot(shares, Vector4.One));
        }

        private static Vector3[] Soften(Vector3[] shares, List<int> faces, int rounds)
        {
            for (int round = 0; round < rounds; round++)
            {
                var around = Around(shares, faces);
                for (int i = 0; i < shares.Length; i++) shares[i] = Vector3.Lerp(shares[i], around[i], 0.6f);
            }
            return shares;
        }

        // Whether the solid spots round a corner of the skin are part of it.
        private static float IsOn(Work work, Vector3 corner, bool[] has)
        {
            if (has == null) return 0f;
            var at = (corner + new Vector3(Room)) * ((Fine - 1) / (2f * Room));
            int x = (int)at.X, y = (int)at.Y, z = (int)at.Z, on = 0, off = 0;
            for (int k = 0; k < 8; k++)
            {
                int i = ((x + (k & 1)) * Fine + y + (k >> 1 & 1)) * Fine + z + (k >> 2);
                if (has[i]) on++;
                else if (work.Inside[i]) off++;
            }
            return on > off ? 1f : 0f;
        }

        // How far to the front the spots over the feet are at that height.
        private static IEnumerable<float> DepthsAt(Work work, float up)
        {
            for (int i = 0; i < work.Inside.Length; i++)
            {
                if (!work.Inside[i]) continue;
                var at = work.Out(work.Stand(Spot(i / (Fine * Fine), i / Fine % Fine, i % Fine)));
                if (MathF.Abs(at.Y - up) < 0.012f && MathF.Abs(at.X) < 0.06f) yield return at.Z;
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
