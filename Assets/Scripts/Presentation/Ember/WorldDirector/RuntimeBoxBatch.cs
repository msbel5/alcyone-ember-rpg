using System.Collections.Generic;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// Many boxes drawn as one mesh for each material, so a town of houses costs a few pictures' worth of work each.
    /// Pictures run on in metres over all of them: a narrow piece beside a door shows as much of the stone as it is
    /// wide. Every solid box keeps a collider of its own, because people step aside from the piece they meet.
    /// </summary>
    public sealed class RuntimeBoxBatch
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
            var part = PartOf(name, material);
            if (solid) part.Solid.Add(new Bounds(at, size));
            foreach (var face in Faces)
            {
                // Looked at from outside: right and up along the face.
                var up = Mathf.Abs(face.y) > 0.5f ? Vector3.forward : Vector3.up;
                var right = Vector3.Cross(face, up);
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

        /// <summary>A roof of four sides that meet in a ridge. One draws in its ends for a hip, by half the width for a point.</summary>
        public void AddRoof(string name, Vector3 at, float sizeX, float sizeZ, float rise, float drawnIn, bool alongX, Material material)
        {
            var part = PartOf(name, material);
            float halfX = sizeX / 2f, halfZ = sizeZ / 2f, ridge = (alongX ? halfX : halfZ) - drawnIn;
            Vector3 a = at + new Vector3(-halfX, 0f, -halfZ), b = at + new Vector3(halfX, 0f, -halfZ), c = at + new Vector3(halfX, 0f, halfZ), d = at + new Vector3(-halfX, 0f, halfZ);
            Vector3 low = at + new Vector3(alongX ? -ridge : 0f, rise, alongX ? 0f : -ridge), high = at + new Vector3(alongX ? ridge : 0f, rise, alongX ? 0f : ridge);
            var inside = at + Vector3.up * (rise * 0.3f);
            if (alongX)
            {
                Face(part, inside, d, c, high, low);
                Face(part, inside, b, a, low, high);
                Face(part, inside, a, d, low);
                Face(part, inside, c, b, high);
            }
            else
            {
                Face(part, inside, b, c, high, low);
                Face(part, inside, d, a, low, high);
                Face(part, inside, a, b, low);
                Face(part, inside, c, d, high);
            }
            Face(part, inside, a, b, c, d); // one may look up at it from below
            part.Solid.Add(new Bounds(at + Vector3.up * (rise * 0.25f), new Vector3(sizeX * 0.7f, rise * 0.5f, sizeZ * 0.7f)));
        }

        /// <summary>Something turned on a wheel: a column, a bowl, a bell. The steps say how far from the middle it is and how high,
        /// up its outside and down into it.</summary>
        public void AddRound(string name, Vector3 at, Material material, int sides, bool solid, params (float Out, float Up)[] steps)
        {
            var part = PartOf(name, material);
            float widest = 0f, low = float.MaxValue, high = float.MinValue;
            foreach (var step in steps) (widest, low, high) = (Mathf.Max(widest, step.Out), Mathf.Min(low, step.Up), Mathf.Max(high, step.Up));
            for (int k = 1; k < steps.Length; k++)
                for (int i = 0; i < sides; i++)
                {
                    var (one, other) = (steps[k - 1], steps[k]);
                    Vector3 Spot((float Out, float Up) step, int side) => at + new Vector3(Mathf.Cos(side * 2f * Mathf.PI / sides) * step.Out, step.Up, Mathf.Sin(side * 2f * Mathf.PI / sides) * step.Out);
                    float half = (i + 0.5f) * 2f * Mathf.PI / sides, rise = other.Up - one.Up, draw = one.Out - other.Out;
                    var corners = one.Out <= 0f ? new[] { Spot(one, i), Spot(other, i), Spot(other, i + 1) } : other.Out <= 0f ? new[] { Spot(one, i), Spot(one, i + 1), Spot(other, i) }
                        : new[] { Spot(one, i), Spot(one, i + 1), Spot(other, i + 1), Spot(other, i) };
                    var middle = (corners[0] + corners[1] + corners[2]) / 3f;
                    Face(part, middle - new Vector3(Mathf.Cos(half) * rise, draw, Mathf.Sin(half) * rise), corners);
                }
            if (solid) part.Solid.Add(new Bounds(at + Vector3.up * ((low + high) / 2f), new Vector3(widest * 1.8f, high - low, widest * 1.8f)));
        }

        /// <summary>A square beam from one spot to another, so thick at its beginning and so thin at its end.</summary>
        public void AddBeam(string name, Vector3 from, Vector3 to, float thick, float thin, Material material, bool solid = false)
        {
            var part = PartOf(name, material);
            var along = (to - from).normalized;
            var right = Vector3.Cross(Mathf.Abs(along.y) > 0.9f ? Vector3.forward : Vector3.up, along).normalized;
            var up = Vector3.Cross(along, right);
            Vector3 Corner(Vector3 at, float size, int i) => at + (right * ((i & 3) is 0 or 3 ? -1f : 1f) + up * ((i & 3) < 2 ? -1f : 1f)) * (size / 2f);
            var middle = (from + to) / 2f;
            for (int i = 0; i < 4; i++) Face(part, middle, Corner(from, thick, i), Corner(from, thick, i + 1), Corner(to, thin, i + 1), Corner(to, thin, i));
            Face(part, middle, Corner(from, thick, 0), Corner(from, thick, 1), Corner(from, thick, 2), Corner(from, thick, 3));
            Face(part, middle, Corner(to, thin, 0), Corner(to, thin, 1), Corner(to, thin, 2), Corner(to, thin, 3));
            if (!solid) return;
            var body = new Bounds(from, Vector3.one * (thick * 0.7f));
            body.Encapsulate(new Bounds(to, Vector3.one * (thin * 0.7f)));
            part.Solid.Add(body);
        }

        private Part PartOf(string name, Material material)
        {
            var part = _parts.Find(p => p.Name == name && p.Material == material);
            if (part == null) _parts.Add(part = new Part { Name = name, Material = material });
            return part;
        }

        // It looks away from the inside, whichever way round its corners were given.
        private static void Face(Part part, Vector3 inside, params Vector3[] corners)
        {
            var normal = Vector3.Cross(corners[1] - corners[0], corners[2] - corners[0]).normalized;
            if (Vector3.Dot(normal, corners[0] - inside) < 0f)
            {
                System.Array.Reverse(corners);
                normal = -normal;
            }
            var right = Mathf.Abs(normal.y) > 0.99f ? Vector3.right : Vector3.Cross(Vector3.up, normal).normalized;
            var up = Vector3.Cross(normal, right);
            int first = part.Corners.Count;
            foreach (var corner in corners)
            {
                part.Corners.Add(corner);
                part.Normals.Add(normal);
                part.Metres.Add(new Vector2(Vector3.Dot(corner, right), Vector3.Dot(corner, up)));
            }
            for (int i = 2; i < corners.Length; i++) part.Triangles.AddRange(new[] { first, first + i - 1, first + i });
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
