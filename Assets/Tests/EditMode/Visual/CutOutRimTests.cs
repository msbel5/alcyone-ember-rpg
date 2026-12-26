#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EmberCrpg.Presentation.Ember.Sprites;
using NUnit.Framework;
using UnityEngine;

namespace EmberCrpg.Tests.EditMode.Visual
{
    /// <summary>The owner's finding of 26 December: at night a figure had a white line round it.</summary>
    public sealed class CutOutRimTests
    {
        private static int Grey(Color32 dot) => (dot.r * 299 + dot.g * 587 + dot.b * 114) / 1000;

        [Test]
        public void ADarkFigureLosesTheWhiteOfItsPaper_AndAWhiteOneStaysWhite()
        {
            const int Side = 48;
            Color32 dark = new Color32(30, 40, 90, 255), light = new Color32(225, 220, 210, 255);
            foreach (var cloth in new[] { dark, light })
            {
                var dots = Enumerable.Range(0, Side * Side).Select(i =>
                {
                    float far = Vector2.Distance(new Vector2(i % Side, i / Side), new Vector2(23.5f, 23.5f));
                    return far < 14f ? cloth : far < 15.5f ? new Color32(240, 240, 235, 255) : far < 16.5f ? new Color32(250, 250, 250, 90) : new Color32(255, 255, 255, 0);
                }).ToArray();
                var solid = dots.Select(dot => dot.a).ToArray();
                CutOutRim.Clean(dots, Side, Side);
                Assert.That(dots.Select(dot => dot.a), Is.EqualTo(solid), "how solid a dot is does not change");
                Assert.That(dots.Where(dot => dot.a > 0).Max(Grey) - Grey(cloth), Is.LessThanOrEqualTo(20), "no dot of the figure is lighter than its cloth");
                Assert.That(dots[23 * Side + 40], Is.EqualTo(new Color32(cloth.r, cloth.g, cloth.b, 0)).Or.EqualTo(new Color32(cloth.r, cloth.g, cloth.b, 90)).Using<Color32>((a, b) => Mathf.Abs(Grey(a) - Grey(b)) < 25 ? 0 : 1), "and what is clear beside it no longer shines through");
            }
        }

        /// <summary>Between the arm and the coat of the blue guard a scrap of paper was left. It goes, and nothing else.</summary>
        [Test]
        public void TheScrapUnderTheGuardsArm_IsCutOut()
        {
            var picture = new Texture2D(2, 2);
            picture.LoadImage(File.ReadAllBytes(Path.Combine(Application.streamingAssetsPath, "Generated/Core/art_guard_watchman.png")));
            var dots = picture.GetPixels32();
            var before = (Color32[])dots.Clone();
            CutOutRim.Finish("art_guard_watchman", dots, picture.width, picture.height);
            var gone = Enumerable.Range(0, dots.Length).Where(i => dots[i].a != before[i].a).Select(i => (X: i % picture.width, Down: picture.height - 1 - i / picture.width)).ToList();
            Assert.That(gone.Count, Is.InRange(120, 320));
            Assert.That(gone.All(dot => dot.X is > 58 and < 76 && dot.Down is > 230 and < 264), Is.True, "all of it in one place");
            CutOutRim.Finish("art_knight", dots, picture.width, picture.height);
            Assert.That(dots.Count(dot => dot.a == 0) - before.Count(dot => dot.a == 0), Is.EqualTo(gone.Count));
            Object.DestroyImmediate(picture);
        }

        /// <summary>Every figure that walks the streets, as it comes from the library and as it is worn.</summary>
        [Test]
        public void NoFigureOfTheStreet_HasALineRoundIt()
        {
            var worst = new List<string>();
            foreach (string path in Directory.GetFiles(Path.Combine(Application.streamingAssetsPath, "Generated/Core"), "*.png").Where(path => Path.GetFileName(path).StartsWith("npc_") || Path.GetFileName(path).StartsWith("art_")))
            {
                var picture = new Texture2D(2, 2);
                picture.LoadImage(File.ReadAllBytes(path));
                var dots = picture.GetPixels32();
                float before = Outline(dots, picture.width, picture.height);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                CutOutRim.Clean(dots, picture.width, picture.height);
                long took = watch.ElapsedMilliseconds;
                float after = Outline(dots, picture.width, picture.height);
                TestContext.WriteLine($"{Path.GetFileNameWithoutExtension(path)} {picture.width}x{picture.height}: {before:0.0} -> {after:0.0} of 100 rim dots stand out, {took} ms");
                if (after > 10f && !path.EndsWith("npc_priest.png")) worst.Add($"{Path.GetFileName(path)} {after:0.0}"); // the light on that hood is painted
                Object.DestroyImmediate(picture);
            }
            Assert.That(worst, Is.Empty);
        }

        // Of the dots at the edge, how many in a hundred are plainly lighter than both what lies four dots farther in and the night.
        private static float Outline(Color32[] dots, int width, int height)
        {
            int edge = 0, bright = 0;
            for (int y = 6; y < height - 6; y++)
                for (int x = 6; x < width - 6; x++)
                {
                    int i = y * width + x;
                    if (dots[i].a < 128) continue;
                    foreach (int step in new[] { 1, -1, width, -width })
                    {
                        if (dots[i + step].a >= 128 || dots[i - step * 4].a < 250) continue; // the way in is the way away from what is clear
                        edge++;
                        if (Mathf.Max(Grey(dots[i]), Grey(dots[i + step])) - Grey(dots[i - step * 4]) > 45) bright++;
                        break;
                    }
                }
            return edge == 0 ? 0f : bright * 100f / edge;
        }
    }
}
#endif
