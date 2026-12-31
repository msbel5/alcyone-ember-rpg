using System;

namespace EmberCrpg.Simulation.Forge
{
    /// <summary>
    /// A picture the way a graphics card keeps it: four by four dots in eight bytes, two colours and the way between them (BC1, or DXT1),
    /// with all its smaller copies. It takes a sixth of the room, and the game has nothing left to do with it but hand it over.
    /// </summary>
    public static class BlockPicture
    {
        /// <summary>The bytes of a picture of that size with all its smaller copies.</summary>
        public static int Length(int wide, int high)
        {
            int bytes = 0;
            for (; ; (wide, high) = (Math.Max(1, wide / 2), Math.Max(1, high / 2)))
            {
                bytes += (wide + 3) / 4 * ((high + 3) / 4) * 8;
                if (wide == 1 && high == 1) return bytes;
            }
        }

        /// <param name="rgb">Red, green and blue, row by row. The blocks come in the same order.</param>
        public static byte[] Pack(byte[] rgb, int wide, int high)
        {
            var packed = new byte[Length(wide, high)];
            for (int to = 0; ;)
            {
                for (int y = 0; y < high; y += 4) for (int x = 0; x < wide; x += 4, to += 8) Block(rgb, wide, high, x, y, packed, to);
                if (wide == 1 && high == 1) return packed;
                (rgb, wide, high) = (Half(rgb, wide, high), Math.Max(1, wide / 2), Math.Max(1, high / 2));
            }
        }

        private static byte[] Half(byte[] rgb, int wide, int high)
        {
            int half = Math.Max(1, wide / 2), low = Math.Max(1, high / 2);
            var small = new byte[half * low * 3];
            for (int y = 0; y < low; y++) for (int x = 0; x < half; x++)
            {
                int left = Math.Min(x * 2, wide - 1), right = Math.Min(x * 2 + 1, wide - 1), one = Math.Min(y * 2, high - 1) * wide, other = Math.Min(y * 2 + 1, high - 1) * wide;
                for (int c = 0; c < 3; c++) small[(y * half + x) * 3 + c] = (byte)((rgb[(one + left) * 3 + c] + rgb[(one + right) * 3 + c] + rgb[(other + left) * 3 + c] + rgb[(other + right) * 3 + c] + 2) / 4);
            }
            return small;
        }

        private static void Block(byte[] rgb, int wide, int high, int x, int y, byte[] into, int to)
        {
            // The ends of the way are the corners of the box round all sixteen colours, a little drawn in.
            int r0 = 255, g0 = 255, b0 = 255, r1 = 0, g1 = 0, b1 = 0, sr = 0, sg = 0, sb = 0;
            for (int k = 0; k < 16; k++)
            {
                int i = At(k);
                (r0, g0, b0) = (Math.Min(r0, rgb[i]), Math.Min(g0, rgb[i + 1]), Math.Min(b0, rgb[i + 2]));
                (r1, g1, b1) = (Math.Max(r1, rgb[i]), Math.Max(g1, rgb[i + 1]), Math.Max(b1, rgb[i + 2]));
                (sr, sg, sb) = (sr + rgb[i], sg + rgb[i + 1], sb + rgb[i + 2]);
            }
            // Which of the four corners: where red or blue falls while green rises, the way goes from the one side to the other.
            int withRed = 0, withBlue = 0;
            for (int k = 0; k < 16; k++)
            {
                int i = At(k), g = rgb[i + 1] * 16 - sg;
                (withRed, withBlue) = (withRed + (rgb[i] * 16 - sr) * g / 64, withBlue + (rgb[i + 2] * 16 - sb) * g / 64);
            }
            if (withRed < 0) (r0, r1) = (r1, r0);
            if (withBlue < 0) (b0, b1) = (b1, b0);
            int dr = (r1 - r0) / 16, dg = (g1 - g0) / 16, db = (b1 - b0) / 16;
            int from = Small(r1 - dr, g1 - dg, b1 - db), end = Small(r0 + dr, g0 + dg, b0 + db);
            if (from < end) (from, end) = (end, from); // the larger one first says that there are four colours and no holes
            uint which = 0;
            if (from != end)
            {
                Large(from, out r1, out g1, out b1);
                Large(end, out r0, out g0, out b0);
                int wr = r1 - r0, wg = g1 - g0, wb = b1 - b0, all = wr * wr + wg * wg + wb * wb;
                for (int k = 0; k < 16; k++)
                {
                    int i = At(k), on = 6 * ((rgb[i] - r0) * wr + (rgb[i + 1] - g0) * wg + (rgb[i + 2] - b0) * wb);
                    which |= (on < all ? 1u : on < 3 * all ? 3u : on < 5 * all ? 2u : 0u) << (2 * k);
                }
            }
            (into[to], into[to + 1], into[to + 2], into[to + 3]) = ((byte)from, (byte)(from >> 8), (byte)end, (byte)(end >> 8));
            (into[to + 4], into[to + 5], into[to + 6], into[to + 7]) = ((byte)which, (byte)(which >> 8), (byte)(which >> 16), (byte)(which >> 24));

            int At(int k) => (Math.Min(y + k / 4, high - 1) * wide + Math.Min(x + k % 4, wide - 1)) * 3;
        }

        private static int Small(int r, int g, int b) => (r * 31 + 127) / 255 << 11 | (g * 63 + 127) / 255 << 5 | (b * 31 + 127) / 255;

        private static void Large(int small, out int r, out int g, out int b) => (r, g, b) = ((small >> 11) * 255 / 31, (small >> 5 & 63) * 255 / 63, (small & 31) * 255 / 31);

        /// <summary>The colour of one dot of the picture itself, for whoever has only the blocks.</summary>
        public static (byte R, byte G, byte B) At(byte[] packed, int wide, int x, int y)
        {
            int block = (y / 4 * ((wide + 3) / 4) + x / 4) * 8, from = packed[block] | packed[block + 1] << 8, end = packed[block + 2] | packed[block + 3] << 8;
            int k = y % 4 * 4 + x % 4, which = packed[block + 4 + k / 4] >> (k % 4 * 2) & 3;
            Large(from, out int r1, out int g1, out int b1);
            Large(end, out int r0, out int g0, out int b0);
            int share = which == 0 ? 3 : which == 1 ? 0 : which == 2 ? 2 : 1; // thirds of the way to the first
            return ((byte)((r1 * share + r0 * (3 - share)) / 3), (byte)((g1 * share + g0 * (3 - share)) / 3), (byte)((b1 * share + b0 * (3 - share)) / 3));
        }
    }
}
