using System.Collections.Generic;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Simulation.WorldDirector;
using UnityEngine;
using UnityEngine.Rendering;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// Plants the trees of one tile of land as <see cref="Woods"/> knows them. All of them are one mesh, and each trunk is one
    /// body: nobody walks through it, and nobody is held up by a branch. Solid geometry, because the build strips the shader
    /// that would cut leaves out of a picture.
    /// </summary>
    public static class RuntimeVegetation
    {
        private static Material[] _materials; // the trunk and two greens

        // A stylized pine: its trunk, then three shrinking tiers, each turned against the last. Middle and size in metres.
        private static readonly (float Y, float Wide, float High, float Turn)[] Tiers = { (1.3f, Woods.TrunkHalf * 2f, 2.6f, 0f), (2.9f, 2.6f, 1.5f, 45f), (3.9f, 1.9f, 1.3f, 0f), (4.8f, 1.1f, 1.2f, 45f) };

        public static int Plant(Transform tile, Terrain terrain, IReadOnlyList<Woods.Tree> trees, WorldSpot corner)
        {
            if (terrain == null || trees == null || trees.Count == 0) return 0;
            if (_materials == null || _materials[0] == null)
                _materials = new[] { RuntimeMaterialPalette.Solid(new Color(0.30f, 0.21f, 0.12f)), RuntimeMaterialPalette.Solid(new Color(0.13f, 0.36f, 0.14f)), RuntimeMaterialPalette.Solid(new Color(0.18f, 0.44f, 0.16f)) };
            var root = new GameObject("Vegetation");
            root.transform.SetParent(tile, worldPositionStays: false);

            var corners = new List<Vector3>(trees.Count * 80);
            var normals = new List<Vector3>(trees.Count * 80);
            var faces = new[] { new List<int>(), new List<int>(), new List<int>() };
            foreach (var tree in trees)
            {
                var foot = new Vector3((float)(tree.Spot.East - corner.East), 0f, (float)(tree.Spot.North - corner.North));
                foot.y = terrain.SampleHeight(tile.position + foot);
                float yaw = tree.Seed % 360u, tall = Mathf.Max(1f, tree.Scale); // a young one is thin and not low: one walks under its branches
                for (int i = 0; i < Tiers.Length; i++)
                {
                    var (y, wide, high, turn) = Tiers[i];
                    Box(corners, normals, faces[i == 0 ? 0 : 1 + (int)((tree.Seed >> 14) & 1)], foot + Vector3.up * y * tall, new Vector3(wide * tree.Scale, high * tall, wide * tree.Scale) / 2f, Quaternion.Euler(0f, yaw + turn, 0f));
                }
                // Branches live in the same batch and never change the navigable trunk.
                for (int limb = 0; limb < 3; limb++)
                {
                    var direction = Quaternion.Euler(0f, yaw + limb * 120f, 0f);
                    var fork = foot + Vector3.up * (2.45f * tall + limb * .15f) + direction * Vector3.right * .34f;
                    Box(corners, normals, faces[0], fork, new Vector3(.5f, .07f, .07f),
                        direction * Quaternion.Euler(0, 0, 35));
                }
                var trunk = root.AddComponent<CapsuleCollider>();
                trunk.radius = tree.TrunkRadius;
                trunk.height = 2.6f * tall + 1f; // it goes on under the ground, so that nobody slips over its foot
                trunk.center = foot + Vector3.up * (trunk.height / 2f - 1f);
            }
            var mesh = new Mesh { name = "Trees", hideFlags = HideFlags.DontSave, indexFormat = corners.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16, subMeshCount = 3 };
            mesh.SetVertices(corners);
            mesh.SetNormals(normals);
            for (int i = 0; i < 3; i++) mesh.SetTriangles(faces[i], i);
            mesh.RecalculateBounds();
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            root.AddComponent<MeshRenderer>().sharedMaterials = _materials;
            root.AddComponent<MeshLitter>().Mine = mesh;
            return trees.Count;
        }

        /// <summary>A mesh made for one tile goes when the tile does.</summary>
        private sealed class MeshLitter : MonoBehaviour
        {
            public Mesh Mine;
            private void OnDestroy() => Destroy(Mine);
        }

        private static readonly Vector3[] Sides = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };

        private static void Box(List<Vector3> corners, List<Vector3> normals, List<int> triangles, Vector3 middle, Vector3 half, Quaternion turn)
        {
            foreach (var face in Sides)
            {
                var up = Mathf.Abs(face.y) > 0.5f ? Vector3.forward : Vector3.up;
                var right = Vector3.Cross(face, up);
                int first = corners.Count;
                foreach (var (r, u) in new[] { (-1f, -1f), (-1f, 1f), (1f, 1f), (1f, -1f) })
                {
                    corners.Add(middle + turn * Vector3.Scale(face + right * r + up * u, half));
                    normals.Add(turn * face);
                }
                triangles.Add(first); triangles.Add(first + 1); triangles.Add(first + 2);
                triangles.Add(first); triangles.Add(first + 2); triangles.Add(first + 3);
            }
        }
    }
}
