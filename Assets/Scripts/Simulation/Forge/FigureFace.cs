using System;
using System.Threading;
using System.Threading.Tasks;
using EmberCrpg.Domain.Forge;

namespace EmberCrpg.Simulation.Forge
{
    /// <summary>
    /// The head of a painted figure. It is some fifty dots wide, and that is not enough for a pair of eyes. So it is cut out, painted over in
    /// the size the model paints best, and laid back: over the picture itself, and as large as it is onto the body that is made of it.
    /// </summary>
    public static class FigureFace
    {
        /// <summary>Dots along each side of the large one.</summary>
        public const int Side = 512;
        /// <summary>How much of it is painted anew, from nought to one. With more it becomes somebody else.</summary>
        public const float Anew = 0.45f;
        public const int Steps = 3;
        private const float Part = 0.21f; // of the figure's height, from a little above the hat to below the beard

        /// <summary>Has the head of a finished figure painted over, and takes the paper out of its edge. A painter that cannot do that leaves the head as it is.</summary>
        /// <returns>The figure, and its head in the large size as a PNG or null.</returns>
        public static async Task<(AssetGenerationResult Figure, byte[] Face)> Finish(IAssetForge painter, AssetGenerationRequest request, AssetGenerationResult figure, CancellationToken end)
        {
            var frame = OnnxPngDecoder.Decode(figure.ImageBytes);
            var at = Find(frame.Rgba, frame.Width, frame.Height);
            byte[] face = null;
            if (at.Side > 0 && figure.Source.StartsWith("SDXL", StringComparison.Ordinal))
            {
                var before = Cut(frame.Rgba, frame.Width, frame.Height, at);
                var made = await painter.GenerateAsync(new AssetGenerationRequest(request.RequestId + "_face", request.Subject, request.Style, request.Genre, request.MoodKeyword, request.PromptHash,
                    Side, Side, request.Seed, request.Prompt, string.Empty, steps: Steps, over: before, anew: Anew), end).ConfigureAwait(false);
                if (made.Success && !made.IsPlaceholder)
                {
                    face = Match(OnnxPngDecoder.Decode(made.ImageBytes).Rgba, before);
                    Lay(face, frame.Rgba, frame.Width, frame.Height, at);
                    face = OnnxPngEncoder.EncodeRgba(Side, Side, face);
                }
            }
            CleanEdge(frame.Rgba, frame.Width, frame.Height);
            return (new AssetGenerationResult(request.RequestId, OnnxPngEncoder.EncodeRgba(frame.Width, frame.Height, frame.Rgba), figure.MimeType, figure.GenerationTimeMs, true, string.Empty, source: figure.Source), face);
        }

        /// <summary>A square round the head, in dots of the picture from its upper left end. Its side is nought where nobody is.</summary>
        /// <param name="below">Whether the rows of the picture begin below.</param>
        public static (int X, int Y, int Side) Find(byte[] rgba, int width, int height, bool below = false)
        {
            bool Solid(int x, int y) => rgba[((below ? height - 1 - y : y) * width + x) * 4 + 3] > 127;
            int top = height, low = -1;
            for (int y = 0; y < height; y++) for (int x = 0; x < width; x++) if (Solid(x, y)) (top, low) = (Math.Min(top, y), y);
            if (low < 0) return default;
            int tall = low - top + 1, side = (int)(tall * Part);
            long sum = 0, count = 0;
            for (int y = top; y < top + side * 0.6f; y++) for (int x = 0; x < width; x++) if (Solid(x, y)) (sum, count) = (sum + x, count + 1);
            return ((int)(sum / Math.Max(1, count)) - side / 2, top - (int)(tall * 0.015f), side);
        }

        /// <summary>That square, enlarged. All of it is solid.</summary>
        public static byte[] Cut(byte[] rgba, int width, int height, (int X, int Y, int Side) at)
        {
            var large = new byte[Side * Side * 4];
            for (int y = 0; y < Side; y++) for (int x = 0; x < Side; x++)
            {
                float u = Math.Clamp(at.X + (x + 0.5f) * at.Side / Side - 0.5f, 0f, width - 1.001f), v = Math.Clamp(at.Y + (y + 0.5f) * at.Side / Side - 0.5f, 0f, height - 1.001f);
                int left = (int)u, up = (int)v, to = (y * Side + x) * 4;
                float across = u - left, down = v - up;
                for (int c = 0; c < 3; c++)
                {
                    float Of(int dx, int dy) => rgba[((up + dy) * width + left + dx) * 4 + c];
                    large[to + c] = (byte)((Of(0, 0) * (1f - across) + Of(1, 0) * across) * (1f - down) + (Of(0, 1) * (1f - across) + Of(1, 1) * across) * down + 0.5f);
                }
                large[to + 3] = 255;
            }
            return large;
        }

        /// <summary>Gives what was painted over the light and the colours it had, or the neck would end at a line, and lets it run out into the old one at its edge.</summary>
        public static byte[] Match(byte[] painted, byte[] before)
        {
            var result = (byte[])before.Clone();
            const float Tone = 0.7f, Edge = Side * 0.14f;
            for (int c = 0; c < 3; c++)
            {
                float[] now = Calm(painted, c), then = Calm(before, c);
                for (int y = 0; y < Side; y++) for (int x = 0; x < Side; x++)
                {
                    int i = y * Side + x;
                    // Above the hat there is nothing it would have to agree with.
                    float inside = Math.Clamp(Math.Min(Math.Min(x, Side - 1 - x), Side - 1 - y) / Edge, 0f, 1f), share = inside * inside * (3f - 2f * inside);
                    float dot = painted[i * 4 + c] + (then[i] - now[i]) * Tone;
                    result[i * 4 + c] = (byte)Math.Clamp(before[i * 4 + c] + (dot - before[i * 4 + c]) * share + 0.5f, 0f, 255f);
                }
            }
            return result;
        }

        /// <summary>Lays the large one back over the picture it was cut from.</summary>
        public static void Lay(byte[] large, byte[] rgba, int width, int height, (int X, int Y, int Side) at)
        {
            float step = Side / (float)at.Side;
            for (int y = Math.Max(0, at.Y); y < Math.Min(height, at.Y + at.Side); y++) for (int x = Math.Max(0, at.X); x < Math.Min(width, at.X + at.Side); x++)
                for (int c = 0; c < 3; c++)
                {
                    int sum = 0, count = 0;
                    for (int v = (int)((y - at.Y) * step); v < (int)((y - at.Y + 1) * step); v++) for (int u = (int)((x - at.X) * step); u < (int)((x - at.X + 1) * step); u++) (sum, count) = (sum + large[(v * Side + u) * 4 + c], count + 1);
                    if (count > 0) rgba[(y * width + x) * 4 + c] = (byte)(sum / count);
                }
        }

        /// <summary>The edge of a cut-out figure is mixed with the paper it was painted on, and shows as a pale line before a dark wall. It takes the
        /// colours from a little further inside.</summary>
        public static void CleanEdge(byte[] rgba, int width, int height)
        {
            const int Edge = 2, Reach = 5;
            bool Whole(int x, int y) => x >= 0 && y >= 0 && x < width && y < height && rgba[(y * width + x) * 4 + 3] > 230;
            var known = new bool[width * height];
            for (int i = 0; i < known.Length; i++)
            {
                int x = i % width, y = i / width;
                known[i] = Whole(x, y) && Whole(x - Edge, y) && Whole(x + Edge, y) && Whole(x, y - Edge) && Whole(x, y + Edge);
            }
            for (int round = 0; round < Reach; round++)
            {
                var before = (bool[])known.Clone();
                for (int y = 1; y < height - 1; y++) for (int x = 1; x < width - 1; x++)
                {
                    int i = y * width + x, count = 0, red = 0, green = 0, blue = 0;
                    if (before[i]) continue;
                    for (int k = 0; k < 4; k++)
                    {
                        int near = k == 0 ? i - 1 : k == 1 ? i + 1 : k == 2 ? i - width : i + width;
                        if (before[near]) (count, red, green, blue) = (count + 1, red + rgba[near * 4], green + rgba[near * 4 + 1], blue + rgba[near * 4 + 2]);
                    }
                    if (count == 0) continue;
                    known[i] = true;
                    (rgba[i * 4], rgba[i * 4 + 1], rgba[i * 4 + 2]) = ((byte)(red / count), (byte)(green / count), (byte)(blue / count));
                }
            }
        }

        // One colour of it, blurred over a sixth of its side, twice.
        private static float[] Calm(byte[] rgba, int c)
        {
            const int Reach = Side / 12;
            var dots = new float[Side * Side];
            for (int i = 0; i < dots.Length; i++) dots[i] = rgba[i * 4 + c];
            for (int pass = 0; pass < 4; pass++)
            {
                int step = pass % 2 == 0 ? 1 : Side, row = pass % 2 == 0 ? Side : 1;
                var into = new float[dots.Length];
                for (int line = 0; line < Side; line++)
                {
                    float sum = 0f;
                    int count = 0;
                    for (int i = -Reach; i < Side; i++)
                    {
                        if (i + Reach < Side) (sum, count) = (sum + dots[line * row + (i + Reach) * step], count + 1);
                        if (i - Reach - 1 >= 0) (sum, count) = (sum - dots[line * row + (i - Reach - 1) * step], count - 1);
                        if (i >= 0) into[line * row + i * step] = sum / count;
                    }
                }
                dots = into;
            }
            return dots;
        }
    }
}
