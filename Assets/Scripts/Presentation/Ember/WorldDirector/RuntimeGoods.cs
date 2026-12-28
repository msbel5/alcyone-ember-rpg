using System.Collections.Generic;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// The goods of a town as small things one can look at, as large as they are. Each is put together from boxes and
    /// turned pieces by the lines below, so nothing here comes from anywhere else and a new kind is one more line.
    /// </summary>
    public static class RuntimeGoods
    {
        private const int Sides = 10;

        /// <summary>A box, or a turned piece when Rim is given: height and radius from the foot up.</summary>
        private readonly struct Part
        {
            public Part(Vector3 at, Vector3 size, Color32 colour, params float[] rim)
            {
                At = at;
                Size = size;
                Colour = colour;
                Rim = rim;
            }

            public readonly Vector3 At, Size;
            public readonly Color32 Colour;
            public readonly float[] Rim;
        }

        private static Color32 C(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        private static Part Box(float x, float y, float z, float w, float h, float d, int rgb) => new Part(new Vector3(x, y + h / 2f, z), new Vector3(w, h, d), C(rgb));
        private static Part Turned(float x, float y, float z, int rgb, params float[] rim) => new Part(new Vector3(x, y, z), Vector3.one, C(rgb), rim);
        private static Part Sack(int rgb) => Turned(0f, 0f, 0f, rgb, 0f, 0.075f, 0.05f, 0.095f, 0.13f, 0.085f, 0.17f, 0.04f, 0.2f, 0.055f);
        private static Part Bottle(int rgb) => Turned(0f, 0f, 0f, rgb, 0f, 0.045f, 0.13f, 0.045f, 0.17f, 0.018f, 0.23f, 0.016f, 0.235f, 0.02f);
        private static Part Vial(int rgb) => Turned(0f, 0f, 0f, rgb, 0f, 0.03f, 0.07f, 0.03f, 0.09f, 0.012f, 0.115f, 0.014f);

        private static readonly Dictionary<string, Part[]> Kinds = new Dictionary<string, Part[]>
        {
            ["held_cup"] = new[] { Turned(0,0,0,0x946543,0,.032f,.08f,.043f,.095f,.044f), Box(.05f,.025f,0,.024f,.05f,.015f,0xC69C61) },
            ["held_hammer"] = new[] { Box(0,-.07f,0,.025f,.28f,.025f,0x774529), Box(0,.17f,0,.057f,.06f,.16f,0x555B62) },
            ["meal_stool"] = new[] { Turned(0,0,0,0x634027,0,.14f,.04f,.14f,.07f,.046f,.39f,.046f,.4f,.15f,.45f,.15f) },
            ["wheat_flour"] = new[] { Sack(0xE6DCC2) },
            ["wheat"] = new[] { Sack(0xC9A65A) },
            ["salt"] = new[] { Turned(0f, 0f, 0f, 0x8A6B4A, 0f, 0.07f, 0.06f, 0.08f, 0.09f, 0.08f), Turned(0f, 0.085f, 0f, 0xF4F4F0, 0f, 0.072f, 0.035f, 0.02f) },
            ["rye_bread"] = new[] { Turned(0f, 0f, 0f, 0x8A5A2C, 0f, 0.09f, 0.04f, 0.105f, 0.08f, 0.07f, 0.095f, 0.02f), Box(0f, 0.088f, 0f, 0.012f, 0.012f, 0.13f, 0xD9B27C), Box(0f, 0.088f, 0f, 0.13f, 0.012f, 0.012f, 0xD9B27C) },
            ["bread"] = new[] { Turned(0f, 0f, 0f, 0xB57A3C, 0f, 0.08f, 0.05f, 0.09f, 0.085f, 0.05f, 0.095f, 0.01f) },
            ["aged_cheese"] = new[] { Turned(0f, 0f, 0f, 0xD9A93A, 0f, 0.1f, 0.075f, 0.1f, 0.08f, 0.085f), Box(0.045f, 0f, 0.045f, 0.09f, 0.083f, 0.012f, 0xF0D58A) },
            ["dried_meat"] = new[] { Box(-0.04f, 0f, 0f, 0.05f, 0.02f, 0.18f, 0x6E2B1E), Box(0.03f, 0f, 0.01f, 0.05f, 0.022f, 0.17f, 0x7C3424), Box(0f, 0.021f, 0f, 0.05f, 0.02f, 0.18f, 0x5E2418), Box(0f, 0.02f, 0f, 0.15f, 0.028f, 0.012f, 0xB59B6A) },
            ["ale"] = new[] { Turned(0f, 0f, 0f, 0x7A5230, 0f, 0.06f, 0.06f, 0.075f, 0.12f, 0.075f, 0.18f, 0.06f), Turned(0f, 0.03f, 0f, 0x3A3A3E, 0f, 0.072f, 0.015f, 0.074f), Turned(0f, 0.135f, 0f, 0x3A3A3E, 0f, 0.074f, 0.015f, 0.071f) },
            ["red_wine"] = new[] { Bottle(0x4A1420), Turned(0f, 0.235f, 0f, 0xA9855A, 0f, 0.013f, 0.02f, 0.013f) },
            ["healing_herb"] = new[] { Box(0f, 0f, 0f, 0.03f, 0.02f, 0.17f, 0x4E7A34), Box(0.03f, 0f, 0.02f, 0.05f, 0.015f, 0.08f, 0x6FA045), Box(-0.035f, 0f, 0.04f, 0.05f, 0.015f, 0.07f, 0x5C8E3C), Box(0f, 0.016f, -0.05f, 0.06f, 0.012f, 0.02f, 0xC9B07A) },
            ["mandrake_root"] = new[] { Turned(0f, 0f, 0f, 0x9A7650, 0f, 0.02f, 0.05f, 0.045f, 0.11f, 0.04f, 0.14f, 0.015f), Box(0f, 0.14f, 0f, 0.1f, 0.012f, 0.03f, 0x4E7A34), Box(0f, 0.14f, 0f, 0.03f, 0.014f, 0.1f, 0x5C8E3C) },
            ["rope"] = new[] { Turned(0f, 0f, 0f, 0xB89B62, 0f, 0.1f, 0.02f, 0.11f, 0.04f, 0.1f), Turned(0f, 0.04f, 0f, 0xA98C56, 0f, 0.095f, 0.02f, 0.105f, 0.04f, 0.09f), Turned(0f, 0.079f, 0f, 0x2A2118, 0f, 0.05f, 0.002f, 0.05f) },
            ["lantern_hooded"] = new[]
            {
                Turned(0f, 0f, 0f, 0x3E3E44, 0f, 0.055f, 0.02f, 0.055f, 0.035f, 0.04f), Turned(0f, 0.035f, 0f, 0xE6DCC2, 0f, 0.013f, 0.05f, 0.012f, 0.055f, 0.004f), // a candle in an open frame
                Turned(0f, 0.145f, 0f, 0x3E3E44, 0f, 0.05f, 0.015f, 0.055f, 0.045f, 0.022f, 0.055f, 0.012f),
                Box(-0.047f, 0.03f, 0f, 0.008f, 0.12f, 0.012f, 0x55555C), Box(0.047f, 0.03f, 0f, 0.008f, 0.12f, 0.012f, 0x55555C), Box(0f, 0.03f, 0.047f, 0.012f, 0.12f, 0.008f, 0x55555C), Box(0f, 0.03f, -0.047f, 0.012f, 0.12f, 0.008f, 0x55555C),
                Box(-0.035f, 0.19f, 0f, 0.007f, 0.065f, 0.007f, 0x55555C), Box(0.035f, 0.19f, 0f, 0.007f, 0.065f, 0.007f, 0x55555C), Box(0f, 0.25f, 0f, 0.077f, 0.008f, 0.012f, 0x55555C),
            },
            ["lantern_oil"] = new[] { Turned(0f, 0f, 0f, 0x7C5A34, 0f, 0.05f, 0.04f, 0.075f, 0.1f, 0.07f, 0.14f, 0.03f, 0.17f, 0.035f), Box(0.075f, 0.07f, 0f, 0.02f, 0.06f, 0.02f, 0x6A4A28) },
            ["candle"] = new[] { Turned(-0.03f, 0f, 0f, 0xEFE3C0, 0f, 0.016f, 0.15f, 0.015f, 0.155f, 0.004f), Turned(0.015f, 0f, 0.02f, 0xEADBB0, 0f, 0.016f, 0.12f, 0.015f, 0.125f, 0.004f), Turned(0.02f, 0f, -0.03f, 0xF3EACB, 0f, 0.016f, 0.17f, 0.015f, 0.175f, 0.004f) },
            ["parchment"] = new[] { Box(0f, 0f, 0f, 0.05f, 0.04f, 0.2f, 0xE3D3A6), Box(0.045f, 0f, 0.01f, 0.04f, 0.035f, 0.19f, 0xD9C795), Box(0.022f, 0.036f, 0f, 0.045f, 0.035f, 0.2f, 0xEADCB4), Box(0.02f, 0.03f, 0f, 0.055f, 0.045f, 0.018f, 0x8C2B22) },
            ["iron_ingot"] = new[] { Box(0f, 0f, 0f, 0.07f, 0.035f, 0.19f, 0x6C7078), Box(0f, 0.035f, 0f, 0.055f, 0.012f, 0.17f, 0x838892) },
            ["iron_ore"] = new[] { Box(-0.03f, 0f, 0f, 0.09f, 0.07f, 0.08f, 0x5A4238), Box(0.04f, 0f, 0.03f, 0.07f, 0.05f, 0.07f, 0x7A4A34) },
            ["coal"] = new[] { Box(-0.03f, 0f, 0f, 0.08f, 0.06f, 0.08f, 0x1E1E22), Box(0.04f, 0f, 0.03f, 0.06f, 0.045f, 0.06f, 0x2A2A2F) },
            ["fuel"] = new[] { Box(-0.035f, 0f, 0f, 0.05f, 0.05f, 0.2f, 0x6B4A2C), Box(0.03f, 0f, 0f, 0.05f, 0.045f, 0.19f, 0x7C5632), Box(0f, 0.045f, 0f, 0.05f, 0.045f, 0.2f, 0x5E3F24) },
            ["leather_strips"] = new[] { Box(-0.03f, 0f, 0f, 0.03f, 0.012f, 0.2f, 0x7A4C2A), Box(0.01f, 0f, 0f, 0.03f, 0.014f, 0.2f, 0x8C5A34), Box(0.05f, 0f, 0f, 0.03f, 0.012f, 0.19f, 0x6C4224), Box(0.01f, 0.012f, 0f, 0.13f, 0.012f, 0.03f, 0x5A361C) },
            ["whetstone"] = new[] { Box(0f, 0f, 0f, 0.06f, 0.03f, 0.18f, 0x8E9298) },
            ["linen"] = new[] { Box(0f, 0f, 0f, 0.19f, 0.03f, 0.15f, 0xE8E2D2), Box(0f, 0.03f, 0f, 0.185f, 0.03f, 0.145f, 0xD9D2BE), Box(0f, 0.06f, 0f, 0.18f, 0.03f, 0.14f, 0xEFEAE0) },
            ["torn_cloth"] = new[] { Box(0f, 0f, 0f, 0.18f, 0.014f, 0.12f, 0x8C7F6C), Box(0.03f, 0.013f, 0.03f, 0.1f, 0.012f, 0.1f, 0x6E6456) },
            ["glass_vial"] = new[] { Vial(0xBFD8DC), Turned(0f, 0.115f, 0f, 0xA9855A, 0f, 0.01f, 0.015f, 0.01f) },
            ["moonstone_dust"] = new[] { Vial(0xCFE4F2), Turned(0f, 0.004f, 0f, 0xF2FAFF, 0f, 0.031f, 0.045f, 0.031f) },
            ["arcane_crystal"] = new[] { Turned(0f, 0f, 0f, 0x7A5BD6, 0f, 0.02f, 0.07f, 0.04f, 0.17f, 0.002f), Turned(0.045f, 0f, 0.01f, 0x9A7FE8, 0f, 0.015f, 0.04f, 0.025f, 0.1f, 0.002f) },
            ["torch"] = new[] { Turned(0f, 0f, 0f, 0x6B4A2C, 0f, 0.014f, 0.24f, 0.018f), Turned(0f, 0.22f, 0f, 0x3A2A1E, 0f, 0.028f, 0.06f, 0.034f, 0.08f, 0.02f) },
            ["sewing_kit"] = new[] { Box(0f, 0f, 0f, 0.14f, 0.04f, 0.1f, 0x7C3A3A), Box(0f, 0.04f, 0f, 0.015f, 0.005f, 0.09f, 0xC9CCD2), Turned(0.045f, 0.04f, 0.02f, 0xE0D6BE, 0f, 0.018f, 0.03f, 0.018f) },
            ["honey"] = new[] { Turned(0f, 0f, 0f, 0xD08A1E, 0f, 0.05f, 0.05f, 0.06f, 0.09f, 0.05f), Turned(0f, 0.09f, 0f, 0xE8DCC0, 0f, 0.055f, 0.015f, 0.052f) },
            ["lockpick_set"] = new[] { Box(0f, 0f, 0f, 0.12f, 0.012f, 0.08f, 0x4A3524), Box(-0.03f, 0.012f, 0f, 0.006f, 0.005f, 0.07f, 0xA9ADB5), Box(0f, 0.012f, 0f, 0.006f, 0.005f, 0.07f, 0xA9ADB5), Box(0.03f, 0.012f, 0f, 0.006f, 0.005f, 0.07f, 0xA9ADB5) },
            ["house_key"] = new[] { Box(0f, 0f, 0f, 0.012f, 0.01f, 0.1f, 0x9A8A5A), Box(0f, 0f, -0.06f, 0.04f, 0.01f, 0.03f, 0x9A8A5A), Box(0.015f, 0f, 0.04f, 0.022f, 0.01f, 0.012f, 0x9A8A5A) },
            ["sword"] = new[] { Box(0f, 0f, 0.1f, 0.04f, 0.01f, 0.62f, 0xA9B0BA), Box(0f, 0f, -0.23f, 0.18f, 0.025f, 0.03f, 0x7A6A3A), Box(0f, 0f, -0.31f, 0.028f, 0.024f, 0.14f, 0x4A3020) },
        };

        private static readonly Part[] Bundle = { Box(0f, 0f, 0f, 0.2f, 0.14f, 0.16f, 0x9E855C), Box(0f, 0f, 0f, 0.206f, 0.146f, 0.025f, 0x4D3620), Box(0f, 0f, 0f, 0.025f, 0.146f, 0.166f, 0x4D3620) };

        /// <summary>True for a kind with a shape of its own. Anything else is a bundle.</summary>
        public static bool HasShape(string templateId) => Kinds.ContainsKey(KeyOf(templateId));

        private static string KeyOf(string templateId) => templateId.StartsWith("house_key") ? "house_key" : templateId.Contains("sword") || templateId.Contains("blade") ? "sword" : templateId;

        private static readonly Dictionary<string, Mesh> Made = new Dictionary<string, Mesh>();
        private static readonly List<Color32> Colours = new List<Color32>();
        private static Material _paint;
        private static System.Func<int, Vector2> _spotOf;

        private static Material Paint()
        {
            if (_paint != null) return _paint;
            Made.Clear();
            Colours.Clear();
            foreach (var parts in Kinds.Values) foreach (var part in parts) if (!Colours.Contains(part.Colour)) Colours.Add(part.Colour);
            foreach (var part in Bundle) if (!Colours.Contains(part.Colour)) Colours.Add(part.Colour);
            return _paint = RuntimeMaterialPalette.Painted(Colours, out _spotOf);
        }

        /// <summary>One object with one mesh. It can be aimed at and stops nobody.</summary>
        public static GameObject Build(Transform parent, string templateId)
        {
            string key = KeyOf(templateId ?? string.Empty);
            var paint = Paint();
            if (!Made.TryGetValue(key, out var mesh) || mesh == null) Made[key] = mesh = Join(Kinds.TryGetValue(key, out var parts) ? parts : Bundle, key);
            var thing = new GameObject("Goods " + key);
            thing.transform.SetParent(parent, worldPositionStays: false);
            thing.AddComponent<MeshFilter>().sharedMesh = mesh;
            thing.AddComponent<MeshRenderer>().sharedMaterial = paint;
            var body = thing.AddComponent<BoxCollider>();
            body.center = mesh.bounds.center;
            body.size = Vector3.Max(mesh.bounds.size, Vector3.one * 0.08f);
            body.isTrigger = true;
            return thing;
        }

        private static Mesh Join(Part[] parts, string name)
        {
            var corners = new List<Vector3>();
            var normals = new List<Vector3>();
            var spots = new List<Vector2>();
            var triangles = new List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 colour) // seen from outside, clockwise
            {
                const float near = 1000f; // the tip of a candle is so small that its direction would be taken for none
                var normal = Vector3.Cross((b - a) * near, (c - a) * near).normalized;
                if (normal == Vector3.zero) normal = Vector3.Cross((c - a) * near, (d - a) * near).normalized;
                int first = corners.Count;
                corners.AddRange(new[] { a, b, c, d });
                for (int i = 0; i < 4; i++)
                {
                    normals.Add(normal);
                    spots.Add(_spotOf(Colours.IndexOf(colour)));
                }
                triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }
            foreach (var part in parts)
                if (part.Rim.Length == 0)
                    foreach (var face in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.forward, Vector3.back })
                    {
                        var up = Mathf.Abs(face.y) > 0.5f ? Vector3.forward : Vector3.up;
                        var right = Vector3.Cross(face, up);
                        Vector3 At(float r, float u) => part.At + Vector3.Scale(face * 0.5f + right * r + up * u, part.Size);
                        Quad(At(-0.5f, -0.5f), At(-0.5f, 0.5f), At(0.5f, 0.5f), At(0.5f, -0.5f), part.Colour);
                    }
                else
                    for (int side = 0; side < Sides; side++)
                    {
                        Vector3 Rim(int ring, int turn)
                        {
                            float angle = turn * Mathf.PI * 2f / Sides;
                            return part.At + new Vector3(Mathf.Cos(angle) * part.Rim[ring * 2 + 1], part.Rim[ring * 2], Mathf.Sin(angle) * part.Rim[ring * 2 + 1]);
                        }
                        int top = part.Rim.Length / 2 - 1;
                        for (int ring = 0; ring < top; ring++) Quad(Rim(ring, side), Rim(ring + 1, side), Rim(ring + 1, side + 1), Rim(ring, side + 1), part.Colour);
                        var middle = part.At + Vector3.up * part.Rim[top * 2];
                        Quad(Rim(top, side), middle, middle, Rim(top, side + 1), part.Colour);
                    }
            var mesh = new Mesh { name = "Goods " + name, hideFlags = HideFlags.DontSave };
            mesh.SetVertices(corners);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, spots);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
