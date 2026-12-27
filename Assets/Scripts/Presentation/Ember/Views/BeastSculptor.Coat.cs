using System.Linq;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.Views
{
    /// <summary>
    /// The coat that is laid over a body: its colours without any light on them. The same number is the same coat, on the body
    /// and on the drawn figure. A swatch of painted fur can be worked into it, and horn, hoof, eye and skin stay as they are.
    /// </summary>
    public static partial class BeastSculptor
    {
        public const int Size = 512; // dots along each side of a coat
        private const float Swatch = 0.45f; // metres of the animal that one swatch of fur covers

        // Back, belly and patches, and how much of the animal the patches take.
        private static readonly (Color Back, Color Belly, Color Patch, float Share)[] Dyes =
        {
            (Rgb(0x7A5538), Rgb(0xC9AE88), Rgb(0x2A1D14), 0.36f), (Rgb(0x35302D), Rgb(0x6B635B), Rgb(0xE6DED0), 0.4f), (Rgb(0xDDD6C8), Rgb(0xF2ECDF), Rgb(0x7D5535), 0.42f),
            (Rgb(0x8F8A80), Rgb(0xC9C4B8), Rgb(0x3A3632), 0.34f), (Rgb(0xA8693A), Rgb(0xE0C39A), Rgb(0xF0E6D6), 0.3f), (Rgb(0xCFC3AC), Rgb(0xEDE5D4), Rgb(0xCFC3AC), 0f),
        };

        private static Color Dye(int which, Vector3 spot, Vector3 normal, int coat)
        {
            var dye = Dyes[coat % Dyes.Length];
            var own = new Vector3(coat % 97 * 1.7f, coat % 89 * 2.3f, coat % 83 * 3.1f); // where in the noise its patches lie
            float patch = Noise(spot.x * 3.1f + own.x, spot.y * 3.1f + own.y, spot.z * 3.1f + own.z) * 0.72f + Noise(spot.x * 9f + own.y, spot.y * 9f + own.z, spot.z * 9f + own.x) * 0.28f;
            var colour = which == 2 ? dye.Patch : which == 1 ? dye.Belly : Color.Lerp(dye.Back, dye.Belly, Mathf.Clamp01(-normal.y * 1.4f));
            return dye.Share <= 0f ? colour : Color.Lerp(colour, dye.Patch, Mathf.SmoothStep(0f, 1f, (patch - (0.72f - dye.Share * 0.6f)) / 0.05f + 0.5f));
        }

        /// <param name="fur">A square of painted fur as <see cref="Comb"/> leaves it, or null.</param>
        public static Color32[] CoatOf(string kind, Body body, int coat, Color[] fur = null)
        {
            var beast = Beasts[kind];
            var skin = Of(beast, "BNLS");
            var dots = new Color32[Size * Size];
            var veil = beast.Veil ? Enumerable.Repeat((byte)225, dots.Length).ToArray() : null;
            for (int i = 0; i < body.Triangles.Length; i += 3)
            {
                int a = body.Triangles[i], b = body.Triangles[i + 1], c = body.Triangles[i + 2];
                Vector2 p = body.Flat[a] * Size, q = body.Flat[b] * Size, r = body.Flat[c] * Size;
                float area = (q.x - p.x) * (r.y - p.y) - (r.x - p.x) * (q.y - p.y);
                if (Mathf.Abs(area) < 1e-6f) continue;
                // Half a dot further than the face: what the edge of it takes in must be there too.
                int left = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(p.x, Mathf.Min(q.x, r.x)) - 1f)), right = Mathf.Min(Size - 1, Mathf.CeilToInt(Mathf.Max(p.x, Mathf.Max(q.x, r.x)) + 1f));
                int low = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(p.y, Mathf.Min(q.y, r.y)) - 1f)), high = Mathf.Min(Size - 1, Mathf.CeilToInt(Mathf.Max(p.y, Mathf.Max(q.y, r.y)) + 1f));
                for (int y = low; y <= high; y++)
                    for (int x = left; x <= right; x++)
                    {
                        if (dots[y * Size + x].a == 255) continue;
                        float dx = x + 0.5f - p.x, dy = y + 0.5f - p.y;
                        float v = (dx * (r.y - p.y) - (r.x - p.x) * dy) / area, w = ((q.x - p.x) * dy - dx * (q.y - p.y)) / area, u = 1f - v - w;
                        bool inside = u >= 0f && v >= 0f && w >= 0f;
                        if (!inside && (dots[y * Size + x].a > 0 || Mathf.Min(u, Mathf.Min(v, w)) < -1.2f * Mathf.Max(1f, 1f / Mathf.Sqrt(Mathf.Abs(area))))) continue;
                        var spot = In(body.Points[a] * u + body.Points[b] * v + body.Points[c] * w);
                        var normal = In(body.Normals[a] * u + body.Normals[b] * v + body.Normals[c] * w).normalized;
                        int stuff = body.Stuff[u >= v && u >= w ? a : v >= w ? b : c];
                        var colour = stuff < 0 ? Skin(beast, skin, spot, normal, coat) : Paint(beast, stuff, spot, normal, coat);
                        if (stuff < 0 && fur != null) colour *= Sample(fur, spot, normal);
                        if (veil != null) veil[y * Size + x] = (byte)Mathf.Lerp(50f, 225f, spot.y / 0.75f);
                        dots[y * Size + x] = new Color(Mathf.Clamp01(colour.r), Mathf.Clamp01(colour.g), Mathf.Clamp01(colour.b), inside ? 1f : 0.5f);
                    }
            }
            Spread(dots);
            if (veil != null) for (int i = 0; i < dots.Length; i++) dots[i].a = veil[i];
            return dots;
        }

        // The limbs that are melted together there share the colour of the spot, so a dark back grows out of a light flank.
        private static Color Skin(Beast beast, Limb[] limbs, Vector3 spot, Vector3 normal, int coat)
        {
            const float Soft = 0.09f; // of a melt
            var far = new float[limbs.Length];
            float best = float.MaxValue, all = 0f;
            for (int i = 0; i < limbs.Length; i++) best = Mathf.Min(best, far[i] = Off(limbs[i], spot));
            var sum = Color.clear;
            var plain = Paint(beast, 0, spot, normal, coat);
            for (int i = 0; i < limbs.Length; i++)
            {
                float share = Mathf.Exp((best - far[i]) / (beast.Melt * Soft));
                if (share < 0.01f) continue;
                sum += (limbs[i].Colour > 0 ? Paint(beast, limbs[i].Colour, spot, normal, coat) : plain) * share;
                all += share;
            }
            return sum / all;
        }

        // The colour goes on beyond the edge of each piece, so that no seam shows from further away. What is far from all is fur.
        private static void Spread(Color32[] dots)
        {
            Vector3 all = default;
            int count = 0;
            foreach (var dot in dots) if (dot.a > 0) (all, count) = (all + new Vector3(dot.r, dot.g, dot.b), count + 1);
            all /= Mathf.Max(1, count);
            var rest = new Color32((byte)all.x, (byte)all.y, (byte)all.z, 255);
            for (int round = 0; round < 3; round++)
            {
                var before = (Color32[])dots.Clone();
                for (int i = 0; i < dots.Length; i++)
                {
                    if (before[i].a > 0) continue;
                    int x = i % Size;
                    foreach (int next in new[] { x > 0 ? i - 1 : -1, x < Size - 1 ? i + 1 : -1, i - Size, i + Size })
                        if (next >= 0 && next < dots.Length && before[next].a > 0) dots[i] = before[next];
                }
            }
            for (int i = 0; i < dots.Length; i++)
                if (dots[i].a == 0) dots[i] = rest;
                else dots[i].a = 255;
        }

        // Laid on from the side, from above and from before, whichever the spot looks to. Turned over at each edge, so it never tears.
        private static Color Sample(Color[] fur, Vector3 spot, Vector3 normal)
        {
            int size = (int)Mathf.Sqrt(fur.Length);
            Color At(float x, float y)
            {
                int u = (int)(Mathf.PingPong(x / Swatch + 40f, 1f) * (size - 1)), v = (int)(Mathf.PingPong(y / Swatch + 40f, 1f) * (size - 1));
                return fur[v * size + u];
            }
            float side = normal.z * normal.z, top = normal.y * normal.y, front = normal.x * normal.x;
            (side, top, front) = (side * side, top * top, front * front);
            return (At(spot.x, spot.y) * side + At(spot.x, spot.z) * top + At(spot.z, spot.y) * front) / (side + top + front);
        }

        /// <summary>Makes a painted picture of fur into something that colours a coat: without its light and shade, and one on
        /// average. Null when the picture is not fur all over, but shows something.</summary>
        public static Color[] Comb(Color32[] picture, int size)
        {
            const int Tiles = 8;
            var mean = Color.clear;
            var tiles = new float[Tiles * Tiles];
            for (int i = 0; i < picture.Length; i++)
            {
                Color dot = picture[i];
                mean += dot;
                tiles[i / size * Tiles / size * Tiles + i % size * Tiles / size] += dot.grayscale;
            }
            mean /= picture.Length;
            int each = picture.Length / tiles.Length;
            float grey = mean.grayscale, off = 0f;
            for (int i = 0; i < tiles.Length; i++) off = Mathf.Max(off, Mathf.Abs(tiles[i] /= each * Mathf.Max(0.02f, grey)) is var share ? Mathf.Abs(share - 1f) : 0f);
            if (grey < 0.06f || grey > 0.94f || off > 0.55f) return null; // black, white, or an animal before a background
            var hairs = new float[picture.Length];
            float rough = 0f;
            for (int i = 0; i < picture.Length; i++)
            {
                // The light of the picture round this dot, from the tiles it lies between.
                float x = Mathf.Clamp((i % size + 0.5f) * Tiles / size - 0.5f, 0f, Tiles - 1f), y = Mathf.Clamp((i / size + 0.5f) * Tiles / size - 0.5f, 0f, Tiles - 1f);
                int l = Mathf.Min((int)x, Tiles - 2), b = Mathf.Min((int)y, Tiles - 2);
                float light = Mathf.Lerp(Mathf.Lerp(tiles[b * Tiles + l], tiles[b * Tiles + l + 1], x - l), Mathf.Lerp(tiles[(b + 1) * Tiles + l], tiles[(b + 1) * Tiles + l + 1], x - l), y - b);
                hairs[i] = Mathf.Clamp(((Color)picture[i]).grayscale / Mathf.Max(0.02f, grey * light), 0.45f, 1.6f) - 1f;
                rough += hairs[i] * hairs[i];
            }
            // However hard the painter drew its strands, on a back they are hair and not the stripes of a tiger.
            const float Soft = 0.11f, Tint = 0.12f;
            float ease = Mathf.Min(1f, Soft / Mathf.Max(0.001f, Mathf.Sqrt(rough / picture.Length)));
            var tint = new Color(Mathf.Lerp(1f, mean.r / grey, Tint), Mathf.Lerp(1f, mean.g / grey, Tint), Mathf.Lerp(1f, mean.b / grey, Tint), 1f);
            var fur = new Color[picture.Length];
            for (int i = 0; i < picture.Length; i++)
            {
                float hair = 1f + hairs[i] * ease;
                fur[i] = new Color(hair * tint.r, hair * tint.g, hair * tint.b, 1f);
            }
            return fur;
        }
    }
}
