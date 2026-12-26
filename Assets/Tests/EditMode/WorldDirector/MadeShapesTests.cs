#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.WorldDirector;
using NUnit.Framework;
using UnityEngine;

namespace EmberCrpg.Tests.EditMode.WorldDirector
{
    /// <summary>FRP-43 MESH-01 and MESH-02 for the one way that needs no model, no card and nobody else's rights: a shape put together
    /// from measures. Any other maker of shapes has to pass the same gate before its file is used.</summary>
    public sealed class MadeShapesTests
    {
        private static readonly string[] Goods = { "lantern_hooded", "ale", "red_wine", "rye_bread", "aged_cheese", "salt", "lantern_oil", "candle", "parchment", "iron_ingot", "rope", "torch", "arcane_crystal", "sword", "house_key" };

        /// <summary>What a file has to be, whoever made it: whole numbers of triangles, finite, facing outward, with a place on a
        /// picture for each corner, standing on its foot, as large as the thing and within its budget. Null, or what is wrong.</summary>
        private static string Refusal(IReadOnlyList<Mesh> meshes, int budget, float tallest, float widest)
        {
            int triangles = 0;
            float low = float.MaxValue, high = float.MinValue, wide = 0f;
            foreach (var mesh in meshes)
            {
                Vector3[] corners = mesh.vertices, normals = mesh.normals;
                var order = mesh.triangles;
                if (order.Length == 0 || order.Length % 3 != 0 || order.Any(index => index < 0 || index >= corners.Length)) return "its triangles name corners that are not there";
                if (corners.Any(corner => float.IsNaN(corner.sqrMagnitude) || float.IsInfinity(corner.sqrMagnitude))) return "a corner is nowhere";
                if (normals.Length != corners.Length || mesh.uv.Length != corners.Length) return "it has no normals or no place on a picture";
                int inward = 0;
                for (int i = 0; i < order.Length; i += 3)
                {
                    var face = Vector3.Cross(corners[order[i + 1]] - corners[order[i]], corners[order[i + 2]] - corners[order[i]]);
                    if (face.sqrMagnitude > 1e-12f && Vector3.Dot(face, normals[order[i]]) <= 0f) inward++;
                }
                if (inward > 0) return inward + " triangles look the wrong way";
                triangles += order.Length / 3;
                foreach (var corner in corners) (low, high, wide) = (Mathf.Min(low, corner.y), Mathf.Max(high, corner.y), Mathf.Max(wide, new Vector2(corner.x, corner.z).magnitude));
            }
            return triangles > budget ? $"{triangles} triangles" : low > 0.05f || low < -0.5f ? $"its foot is at {low:0.00} m" : high > tallest || wide > widest ? $"it is {high:0.0} m high and reaches {wide:0.0} m" : null;
        }

        private static (float Milliseconds, List<Mesh> Meshes, int Triangles) Made(Func<Transform, GameObject> maker, Transform root)
        {
            var clock = Stopwatch.StartNew();
            var made = maker(root);
            clock.Stop();
            var meshes = made.GetComponentsInChildren<MeshFilter>().Select(part => part.sharedMesh).ToList();
            return ((float)clock.Elapsed.TotalMilliseconds, meshes, meshes.Sum(mesh => mesh.triangles.Length / 3));
        }

        // Three that nobody had in mind when the pieces were written.
        private static GameObject Unseen(Transform root, string kind)
        {
            var thing = new GameObject(kind);
            thing.transform.SetParent(root, false);
            var batch = new RuntimeBoxBatch();
            Material wood = RuntimeMaterialPalette.Solid(new Color(0.5f, 0.36f, 0.2f)), iron = RuntimeMaterialPalette.Solid(new Color(0.2f, 0.2f, 0.22f));
            if (kind == "crate")
            {
                for (int side = 0; side < 4; side++)
                    for (int plank = 0; plank < 5; plank++)
                        batch.Add("Plank", side < 2 ? new Vector3(0f, 0.08f + plank * 0.16f, side == 0 ? 0.4f : -0.4f) : new Vector3(side == 2 ? 0.4f : -0.4f, 0.08f + plank * 0.16f, 0f), side < 2 ? new Vector3(0.8f, 0.15f, 0.03f) : new Vector3(0.03f, 0.15f, 0.8f), wood);
                batch.Add("Lid", new Vector3(0f, 0.82f, 0f), new Vector3(0.88f, 0.04f, 0.88f), wood);
                foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) batch.Add("Corner", new Vector3(x * 0.42f, 0.4f, z * 0.42f), new Vector3(0.07f, 0.8f, 0.07f), iron);
            }
            else if (kind == "barrel")
            {
                batch.AddRound("Barrel", Vector3.zero, wood, 14, true, (0.3f, 0f), (0.38f, 0.3f), (0.4f, 0.5f), (0.38f, 0.7f), (0.3f, 1f), (0.26f, 1f), (0.26f, 0.96f), (0f, 0.96f));
                foreach (float y in new[] { 0.2f, 0.75f }) batch.AddRound("Hoop", Vector3.up * y, iron, 14, false, (0.37f, 0f), (0.4f, 0.02f), (0.4f, 0.06f), (0.37f, 0.08f));
            }
            else
            {
                foreach (int hand in new[] { -1, 1 }) batch.AddBeam("Rail", new Vector3(hand * 0.25f, 0f, 0f), new Vector3(hand * 0.2f, 3f, 0.6f), 0.08f, 0.06f, wood);
                for (int rung = 1; rung < 10; rung++) batch.AddBeam("Rung", new Vector3(-0.24f, rung * 0.3f, rung * 0.06f), new Vector3(0.24f, rung * 0.3f, rung * 0.06f), 0.05f, 0.05f, wood);
            }
            batch.Build(thing.transform);
            return thing;
        }

        [Test]
        public void EverythingMadeFromMeasures_PassesTheGate()
        {
            var root = new GameObject("made").transform;
            try
            {
                var rows = new List<string>();
                int passed = 0, all = 0;
                void Try(string name, Func<Transform, GameObject> maker, int budget, float tallest, float widest)
                {
                    var (milliseconds, meshes, triangles) = Made(maker, root);
                    string refusal = Refusal(meshes, budget, tallest, widest);
                    all++;
                    if (refusal == null) passed++;
                    rows.Add($"{name}; {triangles}; {meshes.Sum(mesh => mesh.vertexCount)}; {milliseconds:0.00}; {refusal ?? "passes"}");
                }
                foreach (string item in Goods) Try(item, parent => RuntimeGoods.Build(parent, item), 600, 1.2f, 0.8f);
                foreach (var kind in Enum.GetValues(typeof(Landmark)).Cast<Landmark>().Where(kind => kind != Landmark.None))
                    foreach (int cut in new[] { 0, 1 }) Try(kind + " " + cut, parent => RuntimeLandmarks.Build(parent, kind, cut, BiomeKind.Plains, Vector3.zero, 0), 1500, 9f, 3.2f);
                foreach (string kind in new[] { "crate", "barrel", "ladder" }) Try(kind + " (unseen)", parent => Unseen(parent, kind), 1500, 4f, 1.5f);
                TestContext.WriteLine($"{passed} of {all} usable as they come\nthing; triangles; corners; milliseconds; gate\n" + string.Join("\n", rows));
                Assert.That(passed, Is.EqualTo(all), string.Join("\n", rows.Where(row => !row.EndsWith("passes"))));
            }
            finally { UnityEngine.Object.DestroyImmediate(root.gameObject); }
        }

        [Test]
        public void AFileThatIsNoThing_IsTurnedAway()
        {
            Mesh Box(Action<Mesh> spoil)
            {
                var mesh = new Mesh { vertices = new[] { Vector3.zero, Vector3.up, Vector3.right }, normals = new[] { Vector3.back, Vector3.back, Vector3.back }, uv = new Vector2[3], triangles = new[] { 0, 1, 2 } };
                spoil(mesh);
                return mesh;
            }
            string Of(Action<Mesh> spoil, int budget = 10) => Refusal(new[] { Box(spoil) }, budget, 3f, 3f);
            Assert.That(Of(_ => { }), Is.Null);
            Assert.That(Of(mesh => mesh.triangles = new[] { 0, 2, 1 }), Does.Contain("wrong way"));
            Assert.That(Of(mesh => mesh.uv = null), Does.Contain("no place on a picture"));
            Assert.That(Of(mesh => mesh.vertices = new[] { Vector3.zero, new Vector3(0f, float.NaN, 0f), Vector3.right }), Does.Contain("nowhere"));
            Assert.That(Of(mesh => mesh.vertices = new[] { Vector3.up * 2f, Vector3.up * 3f, new Vector3(1f, 2f, 0f) }), Does.Contain("foot"));
            Assert.That(Of(mesh => { }, budget: 0), Does.Contain("triangles"));
        }
    }
}
#endif
