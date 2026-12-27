#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Presentation.Ember.Views;
using NUnit.Framework;
using UnityEngine;

namespace EmberCrpg.Tests.EditMode.Visual
{
    /// <summary>FRP-42 GOAT-01 and 03: the goat in the round is a sound body of triangles, and each coat lies where it belongs. Since 27
    /// December so is every other animal, and the wolf, the spider and the ghost of a delve.</summary>
    public sealed class BeastBodyTests
    {
        private static readonly BeastSculptor.Body Goat = BeastSculptor.BodyOf("goat");

        [TestCase("goat", 8000, 40f, 200f, 1.2f, 1.36f)]
        [TestCase("rat", 8000, 0.3f, 3f, 0.08f, 0.12f)]
        [TestCase("cat", 8000, 3f, 20f, 0.4f, 0.48f)]
        [TestCase("deer", 10000, 80f, 400f, 1.85f, 2f)]
        [TestCase("wolf", 10000, 50f, 250f, 1.08f, 1.2f)]
        [TestCase("spider", 15000, 15f, 90f, 0.6f, 0.72f)]
        [TestCase("ghost", 10000, 100f, 500f, 1.85f, 2f)]
        public void TheBody_IsClosed_LooksOutward_AndStaysWithinItsBudget(string kind, int budget, float leastLitres, float mostLitres, float low, float high)
        {
            var body = kind == "goat" ? Goat : BeastSculptor.BodyOf(kind);
            int faces = body.Triangles.Length / 3;
            Assert.That(body.Points.Concat(body.Normals).All(spot => !float.IsNaN(spot.x + spot.y + spot.z) && !float.IsInfinity(spot.x + spot.y + spot.z)), Is.True);
            Assert.That(body.Triangles.All(index => index >= 0 && index < body.Points.Length), Is.True);
            // One spot of the skin is there once for each piece of the coat it lies on. Here it counts once.
            var spots = new Dictionary<Vector3Int, int>();
            int Spot(int index)
            {
                var key = Vector3Int.RoundToInt(body.Points[index] * 100000f);
                if (!spots.TryGetValue(key, out int spot)) spots.Add(key, spot = spots.Count);
                return spot;
            }
            var edges = new Dictionary<(int, int), int>();
            float volume = 0f, smallest = float.MaxValue;
            int inward = 0;
            for (int i = 0; i < body.Triangles.Length; i += 3)
            {
                int a = body.Triangles[i], b = body.Triangles[i + 1], c = body.Triangles[i + 2];
                var across = Vector3.Cross(body.Points[b] - body.Points[a], body.Points[c] - body.Points[a]);
                smallest = Mathf.Min(smallest, across.magnitude / 2f);
                volume += Vector3.Dot(body.Points[a], across) / 6f;
                if (Vector3.Dot(across, body.Normals[a] + body.Normals[b] + body.Normals[c]) <= 0f) inward++;
                foreach (var (from, to) in new[] { (Spot(a), Spot(b)), (Spot(b), Spot(c)), (Spot(c), Spot(a)) })
                {
                    var edge = from < to ? (from, to) : (to, from);
                    edges.TryGetValue(edge, out int sum);
                    edges[edge] = sum + (from < to ? 1 : -1);
                }
            }
            var box = new Bounds(body.Points[0], Vector3.zero);
            foreach (var spot in body.Points) box.Encapsulate(spot);
            TestContext.WriteLine($"{kind}: {faces} faces, {body.Triangles.Length} indices, {body.Points.Length} points, {spots.Count} places, volume {volume * 1000f:0.0} litres, smallest face {smallest * 1e6f:0.00} mm², {box.min} to {box.max}");
            Assert.That(edges.Count(edge => edge.Value != 0), Is.Zero, "edges at which the skin is open");
            Assert.That(inward, Is.LessThanOrEqualTo(kind == "goat" ? 0 : faces / 1000), "faces that are seen from within: none, but for a fold between two limbs");
            Assert.That(smallest, Is.GreaterThan(1e-12f));
            Assert.That(volume * 1000f, Is.InRange(leastLitres, mostLitres));
            Assert.That(faces, Is.LessThanOrEqualTo(budget));
            Assert.That(box.min.y, kind == "ghost" ? Is.InRange(0.02f, 0.12f) : Is.InRange(-0.01f, 0.01f), "it stands on the ground, and a ghost over it");
            Assert.That(box.max.y, Is.InRange(low, high));
            Assert.That(BeastSculptor.TallOf(kind), Is.EqualTo(box.max.y).Within(box.max.y * 0.06f), "as tall as it is said to be");
            Assert.That(body.Weights.All(weight => Mathf.Abs(weight.weight0 + weight.weight1 + weight.weight2 + weight.weight3 - 1f) < 0.001f), Is.True);
            Assert.That(body.Joints.Length, Is.EqualTo(BeastSculptor.FirstLeg + body.Soles.Length * 2));
            Assert.That(body.Weights.Max(weight => Mathf.Max(weight.boneIndex0, Mathf.Max(weight.boneIndex1, weight.boneIndex2))), Is.LessThan(body.Joints.Length));
        }

        [Test]
        public void EachBone_CarriesWhatBelongsToIt()
        {
            var body = Goat;
            Assert.That(body.Weights.All(weight => Mathf.Abs(weight.weight0 + weight.weight1 + weight.weight2 + weight.weight3 - 1f) < 0.001f), Is.True);
            for (int leg = 0; leg < 4; leg++)
            {
                int knee = BeastSculptor.FirstLeg + leg * 2 + 1;
                var hoof = Enumerable.Range(0, body.Points.Length).Where(i => (body.Points[i] - body.Soles[leg]).magnitude < 0.12f).ToList();
                Assert.That(hoof.Count, Is.GreaterThan(20));
                Assert.That(hoof.Min(i => On(body.Weights[i], knee)), Is.GreaterThan(0.98f), "a hoof moves with its own leg alone");
            }
            var horns = Enumerable.Range(0, body.Points.Length).Where(i => body.Points[i].y > 1.15f).ToList();
            Assert.That(horns.Min(i => On(body.Weights[i], BeastSculptor.Neck)), Is.GreaterThan(0.98f));
        }

        private static float On(BoneWeight weight, int bone)
            => (weight.boneIndex0 == bone ? weight.weight0 : 0f) + (weight.boneIndex1 == bone ? weight.weight1 : 0f) + (weight.boneIndex2 == bone ? weight.weight2 : 0f) + (weight.boneIndex3 == bone ? weight.weight3 : 0f);

        [Test]
        public void NoTwoPlacesOfTheBody_ShareASpotOfTheCoat([Values("goat", "rat", "cat", "deer", "wolf", "spider", "ghost")] string kind)
        {
            var body = BeastSculptor.BodyOf(kind);
            float hand = 0.06f * BeastSculptor.TallOf(kind) / BeastSculptor.TallOf("goat");
            Assert.That(body.Flat.All(flat => flat.x >= 0f && flat.x <= 1f && flat.y >= 0f && flat.y <= 1f), Is.True);
            const int Size = BeastSculptor.Size;
            var owner = new Vector3[Size * Size];
            var taken = new bool[Size * Size];
            int used = 0, twice = 0;
            for (int i = 0; i < body.Triangles.Length; i += 3)
            {
                int a = body.Triangles[i], b = body.Triangles[i + 1], c = body.Triangles[i + 2];
                Vector2 p = body.Flat[a] * Size, q = body.Flat[b] * Size, r = body.Flat[c] * Size;
                float area = (q.x - p.x) * (r.y - p.y) - (r.x - p.x) * (q.y - p.y);
                if (Mathf.Abs(area) < 1e-6f) continue;
                for (int y = (int)Mathf.Min(p.y, Mathf.Min(q.y, r.y)); y <= Mathf.Max(p.y, Mathf.Max(q.y, r.y)); y++)
                    for (int x = (int)Mathf.Min(p.x, Mathf.Min(q.x, r.x)); x <= Mathf.Max(p.x, Mathf.Max(q.x, r.x)); x++)
                    {
                        float dx = x + 0.5f - p.x, dy = y + 0.5f - p.y, v = (dx * (r.y - p.y) - (r.x - p.x) * dy) / area, w = ((q.x - p.x) * dy - dx * (q.y - p.y)) / area, u = 1f - v - w;
                        if (u < 0f || v < 0f || w < 0f) continue;
                        var spot = body.Points[a] * u + body.Points[b] * v + body.Points[c] * w;
                        int at = y * Size + x;
                        if (taken[at] && (owner[at] - spot).magnitude > hand) twice++; // a hand's breadth apart is another place
                        if (!taken[at]) used++;
                        (taken[at], owner[at]) = (true, spot);
                    }
            }
            TestContext.WriteLine($"{kind}: {used * 100f / taken.Length:0}% of the coat is used, {twice} dots lie on two places");
            Assert.That(twice, Is.LessThan(used / 500));
            Assert.That(used, Is.GreaterThan(taken.Length / 4));
        }

        [Test]
        public void OneSeesThroughAGhost_AndThroughNobodyElse()
        {
            foreach (string kind in new[] { "wolf", "spider", "cat" }) Assert.That(BeastSculptor.CoatOf(kind, BeastSculptor.BodyOf(kind), 0).All(dot => dot.a == 255), Is.True, kind);
            var veil = BeastSculptor.CoatOf("ghost", BeastSculptor.BodyOf("ghost"), 0);
            Assert.That((veil.Min(dot => dot.a), veil.Max(dot => dot.a)), Is.EqualTo(((byte)50, (byte)225)).Or.Matches<(byte Least, byte Most)>(seen => seen.Least < 90 && seen.Most == 225), "the hem more than the hood");
        }

        [Test]
        public void TheSameCoatIsTheSame_AndFurColoursOnlyFur()
        {
            var body = Goat;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var brown = BeastSculptor.CoatOf("goat", body, 6);
            long took = watch.ElapsedMilliseconds;
            Assert.That(BeastSculptor.CoatOf("goat", body, 6), Is.EqualTo(brown));
            Assert.That(brown.All(dot => dot.a == 255), Is.True);
            foreach (int other in new[] { 7, 8 }) Assert.That(Different(brown, BeastSculptor.CoatOf("goat", body, other)), Is.GreaterThan(0.3f), "another goat, another coat");
            Assert.That(Different(brown, BeastSculptor.CoatOf("goat", body, 12)), Is.GreaterThan(0.05f), "the same dye lies differently on another goat");

            // Hair, as a painter would send it, and two pictures that are none.
            const int Side = 64;
            Color32[] Paint(System.Func<int, int, float> grey) => Enumerable.Range(0, Side * Side).Select(i => { byte g = (byte)(Mathf.Clamp01(grey(i % Side, i / Side)) * 255f); return new Color32(g, (byte)(g * 0.8f), (byte)(g * 0.6f), 255); }).ToArray();
            var hair = BeastSculptor.Comb(Paint((x, y) => 0.4f + 0.2f * Mathf.Sin(x * 1.9f + y * 0.3f) + 0.2f * y / Side), Side);
            Assert.That(hair, Is.Not.Null);
            Assert.That(hair.Average(dot => dot.grayscale), Is.InRange(0.85f, 1.15f), "it changes the hairs and not how light the coat is");
            float lower = hair.Take(Side * 16).Average(dot => dot.grayscale), upper = hair.Skip(Side * 48).Average(dot => dot.grayscale);
            Assert.That(upper / lower, Is.InRange(0.9f, 1.1f), "the light of the picture is not painted onto the animal");
            Assert.That(BeastSculptor.Comb(Paint((x, y) => (x - 32) * (x - 32) + (y - 32) * (y - 32) < 300 ? 0.3f : 0.95f), Side), Is.Null, "a goat before a white wall is no fur");
            Assert.That(BeastSculptor.Comb(Paint((x, y) => 0f), Side), Is.Null, "and neither is a black picture");

            var furred = BeastSculptor.CoatOf("goat", body, 6, hair);
            Assert.That(Different(brown, furred), Is.GreaterThan(0.05f));
            int changed = 0;
            for (int i = 0; i < body.Points.Length; i++)
            {
                if (body.Stuff[i] < 2) continue; // horn, hoof, eye and the skin of the ears
                int at = Mathf.Clamp((int)(body.Flat[i].y * BeastSculptor.Size), 0, BeastSculptor.Size - 1) * BeastSculptor.Size + Mathf.Clamp((int)(body.Flat[i].x * BeastSculptor.Size), 0, BeastSculptor.Size - 1);
                if (Mathf.Abs(brown[at].r - furred[at].r) > 8 && body.Points[i].y > 0.2f) changed++;
            }
            Assert.That(changed, Is.Zero, "horns, eyes and ears stay as they are");
            TestContext.WriteLine($"one coat took {took} ms");
        }

        private static float Different(Color32[] one, Color32[] other) => Enumerable.Range(0, one.Length).Count(i => Mathf.Abs(one[i].r - other[i].r) + Mathf.Abs(one[i].g - other[i].g) + Mathf.Abs(one[i].b - other[i].b) > 24) / (float)one.Length;
    }
}
#endif
