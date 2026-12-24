using System.Collections.Generic;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// Many boxes drawn as one mesh for each material, so a town of houses costs a few pictures' worth of work each.
    /// Pictures run on in metres over all of them: a narrow piece beside a door shows as much of the stone as it is
    /// wide. Every solid box keeps a collider of its own, because people step aside from the piece they meet.
    /// </summary>
    internal sealed class RuntimeBoxBatch
    {
        private sealed class Part
        {
            public string Name;
            public Material Material;
            public readonly List<Vector3> Corners = new List<Vector3>(), Normals = new List<Vector3>();
            public readonly List<Vector2> Metres = new List<Vector2>();
            public readonly List<int> Triangles = new List<int>();
            public readonly List<Bounds> Solid = new List<Bounds>();
        }

        private static readonly Vector3[] Faces = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        private readonly List<Part> _parts = new List<Part>();

        /// <summary>Boxes of one name and material become one object. The name says what a foot or a blade meets.</summary>
        public void Add(string name, Vector3 at, Vector3 size, Material material, bool solid = true)
        {
            var part = _parts.Find(p => p.Name == name && p.Material == material);
            if (part == null) _parts.Add(part = new Part { Name = name, Material = material });
            if (solid) part.Solid.Add(new Bounds(at, size));
            foreach (var face in Faces)
            {
                // Looked at from outside: right and up along the face.
                var up = Mathf.Abs(face.y) > 0.5f ? Vector3.forward : Vector3.up;
                var right = Vector3.Cross(up, face);
                int first = part.Corners.Count;
                for (int corner = 0; corner < 4; corner++)
                {
                    float r = corner == 1 || corner == 2 ? 0.5f : -0.5f, u = corner >= 2 ? 0.5f : -0.5f;
                    var spot = at + Vector3.Scale(face * 0.5f + right * r + up * u, size);
                    part.Corners.Add(spot);
                    part.Normals.Add(face);
                    part.Metres.Add(new Vector2(Vector3.Dot(spot, right), Vector3.Dot(spot, up)));
                }
                part.Triangles.AddRange(new[] { first, first + 2, first + 1, first, first + 3, first + 2 });
            }
        }

        /// <summary>Puts everything added so far under the parent, each kind as one object.</summary>
        public List<GameObject> Build(Transform parent)
        {
            var built = new List<GameObject>();
            foreach (var part in _parts)
            {
                var piece = new GameObject(part.Name);
                piece.transform.SetParent(parent, worldPositionStays: false);
                var mesh = new Mesh { name = part.Name };
                mesh.SetVertices(part.Corners);
                mesh.SetNormals(part.Normals);
                mesh.SetUVs(0, part.Metres);
                mesh.SetTriangles(part.Triangles, 0);
                piece.AddComponent<MeshFilter>().sharedMesh = mesh;
                piece.AddComponent<MeshRenderer>().sharedMaterial = part.Material;
                piece.AddComponent<OwnMesh>();
                foreach (var solid in part.Solid)
                {
                    var body = piece.AddComponent<BoxCollider>();
                    body.center = solid.center;
                    body.size = solid.size;
                }
                built.Add(piece);
            }
            _parts.Clear();
            return built;
        }

        /// <summary>A mesh made at run time outlives its object unless somebody takes it along.</summary>
        [DisallowMultipleComponent]
        private sealed class OwnMesh : MonoBehaviour
        {
            private void OnDestroy()
            {
                var mesh = GetComponent<MeshFilter>().sharedMesh;
                if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
            }
        }
    }
}
