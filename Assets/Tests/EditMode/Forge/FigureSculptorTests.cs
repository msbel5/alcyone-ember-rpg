using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using EmberCrpg.Simulation.Forge;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.Forge
{
    /// <summary>A body in the round out of one picture. What the model would see is put together here out of a few round limbs, so that everybody knows what has to come out.</summary>
    public sealed partial class FigureSculptorTests
    {
        private static readonly Vector3 Skin = new Vector3(0.8f, 0.6f, 0.5f), Blue = new Vector3(0.2f, 0.3f, 0.8f), Brown = new Vector3(0.5f, 0.35f, 0.2f), Green = new Vector3(0.2f, 0.6f, 0.2f);

        // X to whoever looks at the picture, Y to the right of it, Z up.
        private sealed class Limbs : List<(Vector3 A, Vector3 B, float Ra, float Rb, Vector3 Colour)>, IFigureShape
        {
            public void Add(Vector3 a, Vector3 b, float ra, float rb, Vector3 colour) => Add((a, b, ra, rb, colour));

            public Limbs Turned(float degrees)
            {
                Vector3 Turn(Vector3 at) => Vector3.Transform(at, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, degrees * MathF.PI / 180f));
                var turned = new Limbs();
                foreach (var (a, b, ra, rb, colour) in this) turned.Add(Turn(a), Turn(b), ra, rb, colour);
                return turned;
            }

            public (float[] Solid, Vector3[] Colours) Ask(IReadOnlyList<Vector3> spots)
            {
                var near = spots.Select(spot => this.Select(limb =>
                {
                    float along = Math.Clamp(Vector3.Dot(spot - limb.A, limb.B - limb.A) / Math.Max(1e-6f, (limb.B - limb.A).LengthSquared()), 0f, 1f);
                    return (Off: Vector3.Distance(spot, Vector3.Lerp(limb.A, limb.B, along)) - (limb.Ra + (limb.Rb - limb.Ra) * along), limb.Colour);
                }).OrderBy(limb => limb.Off).First()).ToList();
                return (near.Select(limb => 3.2189f - limb.Off * 60f).ToArray(), near.Select(limb => limb.Colour).ToArray());
            }

            /// <summary>As somebody would paint them who stands before them, with a sword the model will not see.</summary>
            public (byte[] Dots, int Wide, int High) Painted(bool sword = false)
            {
                const int Wide = 400;
                var dots = new byte[Wide * Wide * 4];
                void Dab(Vector3 at, float radius, Vector3 colour)
                {
                    float scale = Wide / ((1.9f - at.X) * 0.36397f * 2f), x = Wide / 2f + at.Y * scale, y = Wide / 2f + at.Z * scale, r = radius * scale;
                    for (int v = Math.Max(0, (int)(y - r)); v <= Math.Min(Wide - 1, y + r); v++)
                        for (int u = Math.Max(0, (int)(x - r)); u <= Math.Min(Wide - 1, x + r); u++)
                        {
                            if ((u - x) * (u - x) + (v - y) * (v - y) > r * r) continue;
                            int i = (v * Wide + u) * 4;
                            (dots[i], dots[i + 1], dots[i + 2], dots[i + 3]) = ((byte)(colour.X * 255f), (byte)(colour.Y * 255f), (byte)(colour.Z * 255f), 255);
                        }
                }
                if (sword) for (int i = 0; i <= 200; i++) Dab(new Vector3(0f, -0.1f - i * 0.0019f, 0.02f), 0.01f, Green);
                foreach (var (a, b, ra, rb, colour) in this.OrderBy(limb => Math.Max(limb.A.X, limb.B.X)))
                    for (int i = 0; i <= 200; i++) Dab(Vector3.Lerp(a, b, i / 200f), ra + (rb - ra) * (i / 200f), colour);
                return (dots, Wide, Wide);
            }
        }

        private static Limbs Man() => new Limbs
        {
            { new Vector3(0f, 0f, 0.5f), new Vector3(0f, 0f, 0.5f), 0.09f, 0.09f, Skin },
            { new Vector3(0f, 0f, 0.36f), new Vector3(0f, 0f, 0.02f), 0.12f, 0.12f, Blue },
            { new Vector3(0f, 0.07f, 0f), new Vector3(0f, 0.09f, -0.56f), 0.07f, 0.045f, Brown }, { new Vector3(0f, 0.09f, -0.56f), new Vector3(0.1f, 0.09f, -0.57f), 0.04f, 0.035f, Brown },
            { new Vector3(0f, -0.07f, 0f), new Vector3(0f, -0.09f, -0.56f), 0.07f, 0.045f, Brown }, { new Vector3(0f, -0.09f, -0.56f), new Vector3(0.1f, -0.09f, -0.57f), 0.04f, 0.035f, Brown },
        };

        // It stands on the ground beside him, and only his hand holds it.
        private static Limbs ManWithAStaff()
        {
            var man = Man();
            man.Add(new Vector3(0f, 0.1f, 0.34f), new Vector3(0f, 0.32f, 0.3f), 0.05f, 0.04f, Blue);
            man.Add(new Vector3(0f, 0.32f, 0.5f), new Vector3(0f, 0.32f, -0.59f), 0.022f, 0.022f, Green);
            return man;
        }

        private static Sculpture Made(Limbs limbs, float turned = 0f, bool sword = false)
        {
            var (dots, wide, high) = limbs.Painted(sword);
            return FigureSculptor.Sculpt(dots, wide, high, turned, picture =>
            {
                Assert.That(picture.Length, Is.EqualTo(3 * FigureSculptor.Shown * FigureSculptor.Shown));
                Assert.That(picture[0], Is.EqualTo(0.5f).Within(0.01f), "grey paper");
                return limbs;
            });
        }

        private static Vector3 ColourOf(Sculpture body, int corner)
        {
            int x = Math.Min(Sculpture.Wide - 1, (int)(body.Flat[corner].X * Sculpture.Wide)), y = Math.Min(Sculpture.High - 1, (int)(body.Flat[corner].Y * Sculpture.High));
            var (r, g, b) = BlockPicture.At(body.Cloth, Sculpture.Wide, x, y);
            return new Vector3(r, g, b) / 255f;
        }

        private static float ShareOf(Sculpture body, int corner, Func<int, bool> bone)
        {
            Vector4 bones = body.Bones[corner], shares = body.Shares[corner];
            return (bone((int)bones.X) ? shares.X : 0f) + (bone((int)bones.Y) ? shares.Y : 0f) + (bone((int)bones.Z) ? shares.Z : 0f) + (bone((int)bones.W) ? shares.W : 0f);
        }

        [Test]
        public void APicture_BecomesAClosedBody_ThatStandsOnTheGround()
        {
            var body = Made(Man());
            Assert.That(body.Points.Min(at => at.Y), Is.EqualTo(0f).Within(0.002f));
            Assert.That(body.Points.Max(at => at.Y), Is.EqualTo(1f).Within(0.002f));
            Assert.That(body.Points.Average(at => at.X), Is.EqualTo(0f).Within(0.03f));

            // Every edge has a face on either side, also where two pieces of the cloth meet, and every face looks out.
            var same = new Dictionary<Vector3, int>();
            int One(int corner) => same.TryGetValue(body.Points[corner], out int first) ? first : same[body.Points[corner]] = corner;
            var edges = new Dictionary<(int, int), int>();
            int outward = 0;
            for (int i = 0; i < body.Faces.Length; i += 3)
            {
                int a = body.Faces[i], b = body.Faces[i + 1], c = body.Faces[i + 2];
                foreach (var (from, to) in new[] { (One(a), One(b)), (One(b), One(c)), (One(c), One(a)) }) edges[(from, to)] = edges.TryGetValue((from, to), out int count) ? count + 1 : 1;
                if (Vector3.Dot(Vector3.Cross(body.Points[b] - body.Points[a], body.Points[c] - body.Points[a]), body.Normals[a]) >= 0f) outward++;
            }
            Assert.That(edges.Count(edge => !edges.TryGetValue((edge.Key.Item2, edge.Key.Item1), out int back) || back != edge.Value), Is.Zero);
            Assert.That(outward, Is.GreaterThan(body.Faces.Length / 3 * 0.99f), "as the engine turns its faces");
            Assert.That(body.Points.Where((at, i) => at.Y < 0.06f && body.Normals[i].Z > 0.7f).Average(at => at.Z), Is.GreaterThan(0.05f), "its toes point to the front");
        }

        [Test]
        public void ThePicture_LiesOnTheFront_AndSidesAndBackHaveTheColoursTheModelSaw()
        {
            foreach (bool sword in new[] { false, true }) // one half of the picture is a sword the model did not see
            {
                var body = Made(Man(), sword: sword);
                void Has(float from, float to, Vector3 colour, string what)
                {
                    foreach (var (side, from1) in new (string, Func<Vector3, bool>)[] { ("front", way => way.Z > 0.6f), ("back", way => way.Z < -0.6f), ("left", way => way.X < -0.8f), ("right", way => way.X > 0.8f) })
                    {
                        var corners = Enumerable.Range(0, body.Points.Length).Where(i => body.Points[i].Y > from && body.Points[i].Y < to && MathF.Abs(body.Points[i].X) < 0.12f && from1(body.Normals[i])).ToList();
                        Assert.That(corners.Count, Is.GreaterThan(5), $"{what} {side}");
                        Assert.That(corners.Average(i => Vector3.Distance(ColourOf(body, i), colour)), Is.LessThan(0.16f), $"{what} {side} sword {sword}");
                    }
                }
                Has(0.95f, 0.99f, Skin, "head");
                Has(0.62f, 0.76f, Blue, "coat");
                Has(0.15f, 0.35f, Brown, "legs");
            }
        }

        [Test]
        public void WhatStandsOnTheGround_AreTwoLegs_AndAStaffIsNone()
        {
            var body = Made(ManWithAStaff());
            Assert.That(body.Strides);
            Assert.That(body.Soles[0].X, Is.InRange(-0.12f, -0.04f), "left");
            Assert.That(body.Soles[1].X, Is.InRange(0.04f, 0.12f), "right");
            for (int i = 0; i < body.Points.Length; i++)
            {
                var at = body.Points[i];
                float all = body.Shares[i].X + body.Shares[i].Y + body.Shares[i].Z + body.Shares[i].W;
                Assert.That(all, Is.EqualTo(1f).Within(0.001f));
                if (at.X < -0.2f) Assert.That(ShareOf(body, i, bone => bone >= Sculpture.FirstLeg && bone < Sculpture.Chest), Is.Zero.Within(0.001f), $"the staff at {at}");
                else if (at.Y < 0.12f) Assert.That(ShareOf(body, i, bone => bone == (at.X < 0f ? Sculpture.FirstLeg + 1 : Sculpture.FirstLeg + 3)), Is.GreaterThan(0.98f), $"the shin at {at}");
                else if (at.Y > 0.6f && at.Y < 0.75f) Assert.That(ShareOf(body, i, bone => bone == Sculpture.Trunk || bone == Sculpture.Chest), Is.EqualTo(1f).Within(0.001f));
                else if (at.Y > 0.93f) Assert.That(ShareOf(body, i, bone => bone == Sculpture.Head), Is.EqualTo(1f).Within(0.001f));
            }
        }

        [TestCase(1, false)]
        [TestCase(-1, false)]
        [TestCase(-1, true)]
        public void ThinStaff_ContinuesBelowTheModelGrip_OnThePaintedSide(int side, bool partialShaft)
        {
            var model = Man();
            var grip = new Vector3(0f, side * .32f, .30f);
            model.Add(new Vector3(0f, side * .1f, .34f), grip, .05f, .04f, Blue);
            var original = new Limbs();
            original.AddRange(model);
            original.Add(grip, new Vector3(0f, grip.Y, -.54f), .006f, .006f, Green);
            if (partialShaft) model.Add(grip, new Vector3(0f, grip.Y, -.34f), .014f, .012f, Green);
            var (dots, width, height) = original.Painted();
            var body = FigureSculptor.Sculpt(dots, width, height, 0, _ => model);
            using var file = new MemoryStream();
            body.Write(file);
            file.Position = 0;
            body = Sculpture.Read(file);
            var shaft = Enumerable.Range(0, body.Points.Length)
                .Where(i => body.Points[i].X * side < -.21f && body.Points[i].Y < .66f).ToArray();
            Assert.That(shaft.Length, Is.GreaterThan(100));
            var ink = Enumerable.Range(0, width * height).Where(i => dots[4 * i + 3] > 127).ToArray();
            float tip = (float)(ink.Where(i => dots[4 * i + 1] > dots[4 * i] * 2).Min() / width - ink.Min() / width)
                / (ink.Max() / width - ink.Min() / width + 1);
            Assert.That(shaft.Min(i => body.Points[i].Y), Is.EqualTo(tip).Within(.01f));
            for (int i = 2; i < 13; i++)
                Assert.That(shaft.Any(j => MathF.Abs(body.Points[j].Y - i * .05f) < .025f), $"missing shaft at {i}");
            Assert.That(shaft.All(i => ShareOf(body, i, b => b >= Sculpture.FirstLeg && b < Sculpture.FirstArm) == 0f));
            Assert.That(shaft.Average(i => Vector3.Distance(ColourOf(body, i), Green)), Is.LessThan(.15f));
            Assert.That(shaft.Max(i => body.Points[i].Z) - shaft.Min(i => body.Points[i].Z), Is.GreaterThan(.004f));
        }

        [Test]
        public void Eyes_KeepTheirRowAcrossTheBrowAndTheBridgeOfTheNose()
        {
            var model = Man();
            model.Add(new Vector3(.07f, 0f, .5f), new Vector3(.14f, 0f, .5f), .02f, .015f, Skin);
            var body = Made(model);
            var offsets = Enumerable.Range(0, body.Points.Length)
                .Where(i => body.Points[i].Y > .88f && body.Points[i].Y < .96f &&
                    body.Normals[i].Z > .45f && body.Flat[i].X < .5f)
                .Select(i => (body.Flat[i].Y * Sculpture.High - 5f) / (Sculpture.High - 10f) - body.Points[i].Y).ToArray();
            Assert.That(offsets.Length, Is.GreaterThan(15));
            Assert.That(offsets.Max() - offsets.Min(), Is.LessThan(.002f));
        }

        [Test]
        public void ABody_HasFewFaces_AndNoTwoOfThemShareADotOfItsCloth()
        {
            var body = Made(ManWithArms(0.02f));
            Assert.That(body.Faces.Length / 3, Is.InRange(4000, 9600));
            var on = new int[Sculpture.Wide * Sculpture.High];
            int twice = 0, all = 0;
            for (int face = 0; face < body.Faces.Length; face += 3)
            {
                Vector2 At(int k) => body.Flat[body.Faces[face + k]] * new Vector2(Sculpture.Wide, Sculpture.High);
                Vector2 a = At(0), b = At(1), c = At(2);
                float size = (b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y);
                if (MathF.Abs(size) < 1e-4f) continue;
                for (int y = (int)Math.Min(a.Y, Math.Min(b.Y, c.Y)); y <= (int)Math.Max(a.Y, Math.Max(b.Y, c.Y)); y++) for (int x = (int)Math.Min(a.X, Math.Min(b.X, c.X)); x <= (int)Math.Max(a.X, Math.Max(b.X, c.X)); x++)
                {
                    float px = x + 0.5f - a.X, py = y + 0.5f - a.Y, two = (px * (c.Y - a.Y) - (c.X - a.X) * py) / size, three = ((b.X - a.X) * py - px * (b.Y - a.Y)) / size;
                    if (two <= 0.02f || three <= 0.02f || two + three >= 0.98f) continue;
                    all++;
                    if (on[y * Sculpture.Wide + x]++ > 0) twice++;
                }
            }
            Assert.That(all, Is.GreaterThan(150000));
            Assert.That(twice, Is.LessThan(all * 0.01f), "of all dots, where a fold lies over itself");
        }

        [Test]
        public void AHeadPaintedLarger_LiesOnTheBodyAsLargeAsItIs()
        {
            var model = Man();
            var (dots, wide, high) = model.Painted();
            var face = new byte[FigureFace.Side * FigureFace.Side * 4];
            // Fine stripes, five for each dot of the picture. On the small one there would be nothing left of them.
            for (int i = 0; i < face.Length; i += 4) (face[i], face[i + 1], face[i + 2], face[i + 3]) = i / 4 % FigureFace.Side / 8 % 2 == 0 ? ((byte)250, (byte)60, (byte)60, (byte)255) : ((byte)40, (byte)40, (byte)220, (byte)255);
            var body = FigureSculptor.Sculpt(dots, wide, high, 0f, _ => model, face);
            var head = Enumerable.Range(0, body.Points.Length).Where(i => body.Points[i].Y > 0.88f && body.Points[i].Y < 0.96f && body.Normals[i].Z > 0.8f).ToList();
            Assert.That(head.Count, Is.GreaterThan(10));
            Assert.That(head.All(i => body.Flat[i].X > 0.5f), "it has its own place on the cloth");
            // From one side of the head to the other all of the stripes are there.
            Vector2 from = body.Flat[head.OrderBy(i => body.Flat[i].X).First()], to = body.Flat[head.OrderBy(i => body.Flat[i].X).Last()];
            int changes = 0, y = (int)((from.Y + to.Y) / 2f * Sculpture.High);
            bool? was = null;
            for (int x = (int)(from.X * Sculpture.Wide); x < (int)(to.X * Sculpture.Wide); x++)
            {
                bool red = BlockPicture.At(body.Cloth, Sculpture.Wide, x, y).R > 145;
                if (was != null && was != red) changes++;
                was = red;
            }
            Assert.That(changes, Is.GreaterThan((to.X - from.X) * Sculpture.Wide / 8f - 3f));
        }

        [Test]
        public void ARobe_HasNoKnees()
        {
            var body = Made(new Limbs { { new Vector3(0f, 0f, 0.5f), new Vector3(0f, 0f, 0.5f), 0.09f, 0.09f, Skin }, { new Vector3(0f, 0f, 0.4f), new Vector3(0f, 0f, -0.42f), 0.09f, 0.2f, Green } });
            Assert.That(body.Strides, Is.False);
            Assert.That(Enumerable.Range(0, body.Points.Length).Max(i => ShareOf(body, i, bone => bone >= Sculpture.FirstLeg && bone < Sculpture.Chest && (bone - Sculpture.FirstLeg) % 2 == 1)), Is.Zero);
            Assert.That(body.Soles[1].X - body.Soles[0].X, Is.InRange(0.08f, 0.3f));
        }

        [Test]
        public void WhoWasPaintedFromTheSide_LooksStraightAhead()
        {
            // Turned that way the figure looks to the right of the picture.
            var body = Made(Man().Turned(40f), turned: 40f);
            Assert.That(body.Strides);
            Assert.That(body.Soles[1].X - body.Soles[0].X, Is.InRange(0.1f, 0.2f));
            Assert.That(MathF.Abs(body.Soles[1].Z - body.Soles[0].Z), Is.LessThan(0.03f), "neither foot before the other");
            var toes = body.Points.Where(at => at.Y < 0.05f).ToList();
            Assert.That(toes.Max(at => at.Z), Is.GreaterThan(-toes.Min(at => at.Z) + 0.03f));
        }

        [Test]
        public void ABody_IsTheSameWhenItIsReadAgain_AndHalfOfOneIsRefused()
        {
            var body = Made(Man());
            using var file = new MemoryStream();
            body.Write(file);
            file.Position = 0;
            var again = Sculpture.Read(file);
            Assert.That(again.Points, Is.EqualTo(body.Points));
            Assert.That(again.Normals, Is.EqualTo(body.Normals));
            Assert.That(again.Flat, Is.EqualTo(body.Flat));
            Assert.That(again.Bones, Is.EqualTo(body.Bones));
            Assert.That(again.Shares, Is.EqualTo(body.Shares));
            Assert.That(again.Faces, Is.EqualTo(body.Faces));
            Assert.That(again.Joints, Is.EqualTo(body.Joints));
            Assert.That(again.Soles, Is.EqualTo(body.Soles));
            Assert.That(again.Strides, Is.EqualTo(body.Strides));
            Assert.That(again.Hands, Is.EqualTo(body.Hands));
            Assert.That(again.Swings, Is.EqualTo(body.Swings));
            Assert.That(again.Cloth, Is.EqualTo(body.Cloth));
            Assert.That(() => Sculpture.Read(new MemoryStream(file.ToArray().Take((int)file.Length / 2).ToArray())), Throws.InstanceOf<IOException>().Or.InstanceOf<InvalidDataException>());
        }

        [Test]
        public void APictureWithoutAnybody_IsRefused()
            => Assert.That(() => FigureSculptor.Sculpt(new byte[64 * 64 * 4], 64, 64, 0f, _ => Man()), Throws.InvalidOperationException);
    }
}
