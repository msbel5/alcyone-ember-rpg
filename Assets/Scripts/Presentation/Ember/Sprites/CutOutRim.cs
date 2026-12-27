using System.Collections.Generic;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.Sprites
{
    /// <summary>
    /// A figure that was cut out of its paper keeps a hair of the paper round its edge, and the clear dots beside it are as light
    /// as the paper was. By day nobody sees that. At night it is a white line round a dark figure. Here the rim takes the colour
    /// that lies just inside of it, and the clear dots take the colour of the rim. A white sleeve or a blade, light all through,
    /// stays as it is, and so does how solid each dot is.
    /// </summary>
    public static class CutOutRim
    {
        private const int Rings = 2, Beyond = 3, Lighter = 20;
        private const byte Inside = 255;

        // Paper that was left between an arm and a coat: a dot in it, counted from the upper left corner of the picture.
        private static readonly Dictionary<string, Vector2Int> Left = new Dictionary<string, Vector2Int> { ["art_guard_watchman"] = new Vector2Int(66, 250) };

        /// <summary>Cuts out what the scissors missed in this figure. Nothing for one of which none is known.</summary>
        public static void Finish(string figure, Color32[] dots, int width, int height)
        {
            if (!Left.TryGetValue(figure, out var spot)) return;
            var paper = dots[(height - 1 - spot.y) * width + spot.x];
            var next = new Stack<int>(new[] { (height - 1 - spot.y) * width + spot.x });
            while (next.Count > 0)
            {
                int i = next.Pop();
                if (dots[i].a == 0 || Mathf.Max(Mathf.Abs(dots[i].r - paper.r), Mathf.Abs(dots[i].g - paper.g), Mathf.Abs(dots[i].b - paper.b)) > 60) continue;
                dots[i].a = 0;
                foreach (int step in new[] { -1, 1, -width, width }) next.Push(i + step);
            }
        }

        /// <summary>The part of the paper the figure takes up.</summary>
        public static RectInt Extent(Color32[] dots, int width, int height)
        {
            int left = width, right = -1, low = height, high = -1;
            for (int i = 0; i < dots.Length; i++)
            {
                if (dots[i].a < 128) continue;
                int x = i % width, y = i / width;
                (left, right, low, high) = (Mathf.Min(left, x), Mathf.Max(right, x), Mathf.Min(low, y), Mathf.Max(high, y));
            }
            return right < 0 ? new RectInt(0, 0, width, height) : new RectInt(left, low, right - left + 1, high - low + 1);
        }

        public static void Clean(Color32[] dots, int width, int height)
        {
            var ring = new byte[dots.Length]; // 0 for clear, else how many dots from the edge
            var edge = new List<int>();
            for (int y = 0; y < height; y++)
                for (int x = 0, i = y * width; x < width; x++, i++)
                {
                    if (dots[i].a < 128) continue;
                    ring[i] = Inside;
                    if (x == 0 || y == 0 || x == width - 1 || y == height - 1 || dots[i - 1].a < 128 || dots[i + 1].a < 128 || dots[i - width].a < 128 || dots[i + width].a < 128) edge.Add(i);
                }
            var round = new[] { -1, 1, -width, width, -width - 1, -width + 1, width - 1, width + 1 };
            var rings = new List<List<int>> { edge };
            foreach (int i in edge) ring[i] = 1;
            for (byte r = 2; r <= Rings; r++) rings.Add(Next(rings[r - 2], ring, Inside, r, round));

            for (int r = Rings; r >= 1; r--) // from the inside out, so that each ring has a clean one to look at
                foreach (int i in rings[r - 1])
                    if (Mean(dots, ring, i, r, round) is { } inner && Grey(dots[i]) - Grey(inner) > Lighter) dots[i] = new Color32(inner.r, inner.g, inner.b, dots[i].a);

            var seen = new bool[dots.Length];
            for (int r = 0; r < Beyond; r++)
            {
                var clear = new List<int>();
                foreach (int i in edge)
                    foreach (int step in round)
                    {
                        int beside = i + step;
                        if (beside < 0 || beside >= dots.Length || ring[beside] != 0 || seen[beside]) continue;
                        seen[beside] = true;
                        dots[beside] = new Color32(dots[i].r, dots[i].g, dots[i].b, dots[beside].a);
                        clear.Add(beside);
                    }
                edge = clear;
            }
        }

        private static List<int> Next(List<int> from, byte[] ring, byte of, byte to, int[] round)
        {
            var next = new List<int>();
            foreach (int i in from)
                for (int side = 0; side < 4; side++)
                {
                    int beside = i + round[side];
                    if (beside < 0 || beside >= ring.Length || ring[beside] != of) continue;
                    ring[beside] = to;
                    next.Add(beside);
                }
            return next;
        }

        // Of the dots beside this one that lie farther in. None where the figure is as thin as its rim.
        private static Color32? Mean(Color32[] dots, byte[] ring, int at, int farther, int[] round)
        {
            int r = 0, g = 0, b = 0, count = 0;
            foreach (int step in round)
            {
                int beside = at + step;
                if (beside < 0 || beside >= dots.Length || ring[beside] <= farther) continue;
                (r, g, b, count) = (r + dots[beside].r, g + dots[beside].g, b + dots[beside].b, count + 1);
            }
            return count == 0 ? (Color32?)null : new Color32((byte)(r / count), (byte)(g / count), (byte)(b / count), 255);
        }

        private static int Grey(Color32 dot) => (dot.r * 299 + dot.g * 587 + dot.b * 114) / 1000;
    }
}
