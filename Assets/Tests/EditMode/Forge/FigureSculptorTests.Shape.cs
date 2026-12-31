using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using EmberCrpg.Simulation.Forge;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.Forge
{
    /// <summary>What a body can do with its limbs, and what is put right about its shape.</summary>
    public sealed partial class FigureSculptorTests
    {
        // Two arms at his sides, so near to the coat that the model sees no air between them above the hand.
        private static Limbs ManWithArms(float apart, float handAhead = 0f, float handAside = 0f)
        {
            var man = Man();
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 shoulder = new Vector3(0f, side * 0.13f, 0.34f), elbow = new Vector3(0f, side * (0.17f + apart), 0.12f), hand = new Vector3(handAhead, side * (0.17f + apart + handAside), -0.1f);
                man.Add(shoulder, elbow, 0.045f, 0.035f, Green);
                man.Add(elbow, hand, 0.035f, 0.03f, Skin);
            }
            return man;
        }

        // Where every corner is when the bones are turned as given, in degrees round the axis from side to side. The way the game does it.
        private static Vector3[] Posed(Sculpture body, params (int Bone, float Degrees)[] turned)
        {
            var world = new (Quaternion Way, Vector3 At)[body.Joints.Length];
            foreach (int bone in new[] { Sculpture.Trunk, Sculpture.Chest }.Concat(Enumerable.Range(1, Sculpture.Chest - 1)))
            {
                bool lower = bone >= Sculpture.FirstLeg && bone < Sculpture.Chest && (bone - Sculpture.FirstLeg) % 2 == 1;
                int above = bone == Sculpture.Trunk ? -1 : lower ? bone - 1 : bone == Sculpture.Head || bone >= Sculpture.FirstArm && bone < Sculpture.Chest ? Sculpture.Chest : Sculpture.Trunk;
                var own = Quaternion.CreateFromAxisAngle(Vector3.UnitX, turned.Where(row => row.Bone == bone).Sum(row => row.Degrees) * MathF.PI / 180f);
                world[bone] = above < 0 ? (own, body.Joints[bone]) : (world[above].Way * own, world[above].At + Vector3.Transform(body.Joints[bone] - body.Joints[above], world[above].Way));
            }
            return body.Points.Select((point, i) =>
            {
                var sum = Vector3.Zero;
                foreach (var (bone, share) in new[] { (body.Bones[i].X, body.Shares[i].X), (body.Bones[i].Y, body.Shares[i].Y), (body.Bones[i].Z, body.Shares[i].Z), (body.Bones[i].W, body.Shares[i].W) })
                    if (share > 0f) sum += share * (world[(int)bone].At + Vector3.Transform(point - body.Joints[(int)bone], world[(int)bone].Way));
                return sum;
            }).ToArray();
        }

        // By how much the worst of all edges that are longer than a finger is thick has grown.
        private static float Torn(Sculpture body, Vector3[] posed)
        {
            float worst = 0f;
            for (int i = 0; i < body.Faces.Length; i++)
            {
                int a = body.Faces[i], b = body.Faces[i % 3 == 2 ? i - 2 : i + 1];
                float before = Vector3.Distance(body.Points[a], body.Points[b]);
                if (before > 0.008f) worst = Math.Max(worst, Vector3.Distance(posed[a], posed[b]) / before);
            }
            return worst;
        }

        [Test]
        public void ArmsAtTheSides_SwingWithoutTearingTheCoat([Values(0f, 0.03f)] float apart)
        {
            var body = Made(ManWithArms(apart));
            Assert.That(body.Swings, Is.EqualTo(new[] { true, true }));
            Assert.That(body.Hands[0].X, Is.LessThan(-0.1f), "the left one");
            Assert.That(body.Hands[1].X, Is.GreaterThan(0.1f));
            for (int side = 0; side < 2; side++)
            {
                int shoulder = Sculpture.FirstArm + 2 * side;
                Assert.That(body.Joints[shoulder].Y, Is.GreaterThan(body.Joints[shoulder + 1].Y + 0.1f));
                Assert.That(body.Joints[shoulder + 1].Y, Is.GreaterThan(body.Hands[side].Y + 0.1f));
                var hand = Enumerable.Range(0, body.Points.Length).Where(i => Vector3.Distance(body.Points[i], body.Hands[side]) < 0.05f && MathF.Abs(body.Points[i].X) >= MathF.Abs(body.Hands[side].X)).ToList();
                Assert.That(hand, Is.Not.Empty);
                Assert.That(hand.All(i => ShareOf(body, i, bone => bone == shoulder + 1) > 0.98f), "a hand goes with its arm and with nothing else");
            }
            // As far as a step takes them, and a blow with a hammer.
            foreach (float swing in new[] { -24f, 24f }) Assert.That(Torn(body, Posed(body, (Sculpture.FirstArm, swing), (Sculpture.FirstArm + 1, -20f), (Sculpture.FirstArm + 2, -swing), (Sculpture.FirstArm + 3, -20f))), Is.LessThan(2.2f), $"swing {swing}");
            Assert.That(Torn(body, Posed(body, (Sculpture.FirstArm + 2, -58f), (Sculpture.FirstArm + 3, -72f))), Is.LessThan(4f), "where the shoulder folds");
            if (apart <= 0f) return; // there the model itself does not know where the sleeve ends
            // The coat behind the arm is a coat, whatever was painted before it.
            var behind = Enumerable.Range(0, body.Points.Length).Where(i => MathF.Abs(body.Points[i].X) < 0.115f && body.Points[i].Y > 0.54f && body.Points[i].Y < 0.62f && MathF.Abs(body.Normals[i].X) > 0.8f).ToList();
            Assert.That(behind.Count, Is.GreaterThan(5));
            var mean = behind.Aggregate(Vector3.Zero, (sum, i) => sum + ColourOf(body, i)) / behind.Count;
            Assert.That(behind.Average(i => Vector3.Distance(ColourOf(body, i), Blue)), Is.LessThan(0.2f), $"on the whole {mean}");
        }

        [Test]
        public void AHandInThePocket_OrOnTheBelly_StaysThere()
        {
            foreach (var man in new[] { ManWithArms(0f, 0.1f, -0.15f), ManWithArms(0f, 0.02f, -0.12f) })
            {
                var body = Made(man);
                Assert.That(body.Swings, Is.EqualTo(new[] { false, false }));
                Assert.That(Enumerable.Range(0, body.Points.Length).Max(i => ShareOf(body, i, bone => bone >= Sculpture.FirstArm && bone < Sculpture.Chest)), Is.Zero);
            }
        }

        // How far to the front the middle of the body is at that height.
        private static float Ahead(Sculpture body, float up)
        {
            var row = body.Points.Where(at => MathF.Abs(at.Y - up) < 0.02f && MathF.Abs(at.X) < 0.05f).Select(at => at.Z).ToList();
            return (row.Min() + row.Max()) / 2f;
        }

        [Test]
        public void ACrookedBack_IsMadeStraight_AndTheHeadStaysOverTheFeet()
        {
            var man = Man();
            man[1] = (new Vector3(-0.07f, 0f, 0.34f), new Vector3(0f, 0f, 0.02f), 0.12f, 0.12f, Blue);
            var body = Made(man);
            foreach (float up in new[] { 0.6f, 0.7f, 0.78f }) Assert.That(Ahead(body, up), Is.GreaterThan(Ahead(body, 0.93f) - 0.025f), $"at {up}");
            Assert.That(Ahead(body, 0.93f), Is.EqualTo(Ahead(body, 0.3f)).Within(0.03f));
        }

        [Test]
        public void BootsAsLongAsAnArm_AreMadeShorter_AndACloakBehindThemIsNoShin([Values] bool cloak)
        {
            var man = Man();
            foreach (int leg in new[] { 3, 5 }) man[leg] = (man[leg].A, man[leg].B + new Vector3(0.16f, 0f, 0f), 0.04f, 0.035f, Brown);
            if (cloak) man.Add(new Vector3(-0.1f, 0f, 0.3f), new Vector3(-0.3f, 0f, -0.42f), 0.05f, 0.09f, Green);
            var body = Made(man);
            Assert.That(body.Strides);
            foreach (int side in new[] { -1, 1 })
            {
                List<Vector3> Of(float from, float to) => body.Points.Where(at => at.X * side > 0.03f && at.Y > from && at.Y < to && at.Z > -0.12f).ToList();
                List<Vector3> shin = Of(0.09f, 0.14f), foot = Of(0f, 0.05f);
                float middle = (shin.Min(at => at.Z) + shin.Max(at => at.Z)) / 2f;
                Assert.That(foot.Max(at => at.Z) - middle, Is.InRange(0.08f, 0.13f), "toes");
                Assert.That(foot.Min(at => at.Z), Is.EqualTo(shin.Min(at => at.Z)).Within(0.025f), "the heel is under the shin");
            }
        }
    }
}
