using System;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// What the walls of grown towns are made of, drawn by code: boards, stone, clay, slate and plaster between beams. The
    /// painted pictures all show the same masonry, so a town in the woods looked like one in the hills.
    /// </summary>
    internal static class RuntimeWallPictures
    {
        public const int Frame = 4; // plaster between beams, after the four of BuildingPlacement.MaterialIndex
        private const int Side = 128;
        private const float Metres = 2.4f; // that one picture covers

        private static readonly Material[] Made = new Material[5];

        public static Material Of(int index)
        {
            index = Mathf.Clamp(index, 0, Made.Length - 1);
            if (Made[index] != null) return Made[index];
            if (index == 1) return Made[index] = RuntimeMaterialPalette.House(RuntimeMaterialPalette.WallTextureId(1), RuntimeMaterialPalette.WallColor(1), 1f / Metres);
            var picture = new Texture2D(Side, Side, TextureFormat.RGBA32, mipChain: true) { name = "Wall" + index, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, anisoLevel = 4 };
            var pixels = new Color[Side * Side];
            for (int y = 0; y < Side; y++)
                for (int x = 0; x < Side; x++) pixels[y * Side + x] = index == 0 ? Boards(x, y) : index == 2 ? Clay(x, y) : index == 3 ? Slate(x, y) : Beams(x, y);
            picture.SetPixels(pixels);
            picture.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            var wall = RuntimeMaterialPalette.Opaque(Color.white);
            if (wall.HasProperty("_BaseMap")) wall.SetTexture("_BaseMap", picture);
            wall.mainTexture = picture;
            wall.mainTextureScale = Vector2.one / Metres;
            wall.name = picture.name;
            return Made[index] = wall;
        }

        // Boards lie across, each a little other than the next.
        private static Color Boards(int x, int y)
        {
            int board = y / 16, joint = (board * 53 + 17) % Side;
            float tone = 0.86f + Grain(board, 3) * 0.24f + Grain(x / 9 + board * 31, y) * 0.10f;
            if (y % 16 == 0 || y % 16 == 1) tone *= 0.42f;
            if (Mathf.Abs(x - joint) < 1) tone *= 0.55f;
            return Shade(new Color(0.47f, 0.33f, 0.20f), tone);
        }

        private static Color Clay(int x, int y)
        {
            float tone = 0.93f + (Soft(x, y, 16) - 0.5f) * 0.20f + (Grain(x, y) - 0.5f) * 0.05f;
            if (Soft(x + 40, y + 9, 32) > 0.80f) tone *= 0.88f; // where it has flaked
            return Shade(new Color(0.80f, 0.64f, 0.45f), tone);
        }

        // Flat stones laid dry.
        private static Color Slate(int x, int y)
        {
            int row = y / 10, from = (row * 37) % 29, stone = (x + from) / 29;
            float tone = 0.72f + Grain(stone + row * 7, row) * 0.5f + (Grain(x, y) - 0.5f) * 0.08f;
            if (y % 10 == 0 || (x + from) % 29 == 0) tone *= 0.40f;
            return Shade(new Color(0.36f, 0.38f, 0.43f), tone);
        }

        private static Color Beams(int x, int y)
        {
            int half = Side / 2, inX = x % half, thick = 5;
            bool upright = inX < thick || inX >= half - thick, across = y < thick * 2 || Mathf.Abs(y - half) < thick, brace = x < half && Mathf.Abs(inX - (y % half)) < 5 && y > half;
            if (upright || across || brace) return Shade(new Color(0.27f, 0.18f, 0.11f), 0.85f + Grain(x / 5, y / 7) * 0.25f);
            return Shade(new Color(0.83f, 0.78f, 0.66f), 0.94f + (Soft(x, y, 16) - 0.5f) * 0.14f);
        }

        private static Color Shade(Color of, float tone) => new Color(of.r * tone, of.g * tone, of.b * tone, 1f);

        private static float Grain(int x, int y)
        {
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)y * 668265263u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 1023u) / 1023f;
            }
        }

        // The same, drawn soft over patches that meet again at the edge of the picture.
        private static float Soft(int x, int y, int patch)
        {
            int cells = Side / patch;
            int cellX = x / patch % cells, cellY = y / patch % cells;
            float inX = Mathf.SmoothStep(0f, 1f, x % patch / (float)patch), inY = Mathf.SmoothStep(0f, 1f, y % patch / (float)patch);
            float At(int cx, int cy) => Grain(cx % cells + 7, cy % cells + 91);
            return Mathf.Lerp(Mathf.Lerp(At(cellX, cellY), At(cellX + 1, cellY), inX), Mathf.Lerp(At(cellX, cellY + 1), At(cellX + 1, cellY + 1), inX), inY);
        }
    }
}
