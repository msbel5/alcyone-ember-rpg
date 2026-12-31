using System;

namespace EmberCrpg.Simulation.Forge
{
    /// <summary>
    /// How well a painted figure can be made into a body that walks, by its outline alone: both halves alike, on two feet, with air between the
    /// arms and the coat, and with no train or staff beside it. Of a few paintings of the same person the best one is kept.
    /// </summary>
    public static class FigurePose
    {
        /// <param name="rgba">Row by row from above, the figure cut out.</param>
        public static float Score(byte[] rgba, int width, int height)
        {
            int left = width, right = -1, top = height, low = -1;
            for (int i = 0; i < width * height; i++)
                if (rgba[i * 4 + 3] > 127) (left, right, top, low) = (Math.Min(left, i % width), Math.Max(right, i % width), Math.Min(top, i / width), Math.Max(low, i / width));
            if (right < 0) return -9f;
            float tall = low - top + 1;
            int feet = 0, feetRows = 0, sideRows = 0, airLeft = 0, airRight = 0, thin = 0, thinRows = 0;
            // Whoever looks at us with the arms down is the same on both sides of the middle of the chest.
            long sum = 0, count = 0;
            for (int y = top + (int)(0.2f * tall); y < top + (int)(0.45f * tall); y++) for (int x = left; x <= right; x++) if (rgba[(y * width + x) * 4 + 3] > 127) (sum, count) = (sum + x, count + 1);
            int axis = (int)(2 * sum / Math.Max(1, count)), alike = 0, all = 0;
            for (int y = top; y <= low; y++)
            {
                float up = (low - y) / tall; // from the soles
                int runs = 0, widest = 0, widestAt = 0, first = 0, last = 0, slim = 0;
                for (int x = left; x <= right; x++)
                {
                    if (rgba[(y * width + x) * 4 + 3] <= 127) continue;
                    int from = x;
                    for (; x <= right && rgba[(y * width + x) * 4 + 3] > 127; x++, all++)
                        if (axis - x >= left && axis - x <= right && rgba[(y * width + axis - x) * 4 + 3] > 127) alike++;
                    int wide = x - from, middle = from + wide / 2;
                    if (wide < tall * 0.006f) continue; // a hair
                    if (++runs == 1) first = middle;
                    last = middle;
                    if (wide > widest) (widest, widestAt) = (wide, middle);
                    if (wide < tall * 0.035f) slim++;
                }
                if (up > 0.015f && up < 0.07f) (feet, feetRows) = (feet + (runs == 2 ? 1 : 0), feetRows + 1);
                if (up > 0.45f && up < 0.72f)
                {
                    sideRows++;
                    if (first < widestAt) airLeft++;
                    if (last > widestAt) airRight++;
                }
                if (up > 0.1f && up < 0.36f) (thin, thinRows) = (thin + (slim > 0 ? 1 : 0), thinRows + 1);
            }
            float Share(int some, int of, float enough) => Math.Min(1f, some / (of * enough + 0.001f));
            return 2f * alike / Math.Max(1, all) + 0.25f * Share(airLeft, sideRows, 0.25f) + 0.25f * Share(airRight, sideRows, 0.25f) + 0.4f * Share(feet, feetRows, 0.6f)
                - 4f * Math.Max(0f, (right - left) / tall - 0.44f) - 0.4f * Share(thin, thinRows, 0.5f);
        }
    }
}
