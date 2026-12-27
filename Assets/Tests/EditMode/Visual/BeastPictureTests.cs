#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Presentation.Ember.Views;
using NUnit.Framework;
using UnityEngine;

namespace EmberCrpg.Tests.EditMode.Visual
{
    /// <summary>FRP-42 ALPHA-01: an animal is solid inside its outline, softened only along it, and nothing is round it.</summary>
    public sealed class BeastPictureTests
    {
        // How many dots of each kind could be seen before, in all sixteen pictures. No thin tail or ear may be lost.
        private static readonly Dictionary<string, int> Before = new Dictionary<string, int> { ["rat"] = 26156, ["cat"] = 77963, ["goat"] = 131677, ["deer"] = 133056, ["wolf"] = 146019, ["spider"] = 0 };

        [Test]
        public void AnAnimalIsSolid_FromEverySide([Values("rat", "cat", "goat", "deer", "wolf", "spider")] string kind)
        {
            int visible = 0, solid = 0, edge = 0;
            for (int side = 0; side < BeastSculptor.Sides; side++)
                for (int pose = 0; pose < BeastSculptor.Poses; pose++)
                {
                    var dots = BeastSculptor.Look(kind, side, pose, out int width, out int height);
                    byte Alpha(int x, int y) => x < 0 || y < 0 || x >= width || y >= height ? (byte)0 : dots[y * width + x].a;
                    bool NearNothing(int x, int y)
                    {
                        for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) if (Alpha(x + dx, y + dy) == 0) return true;
                        return false;
                    }
                    int holes = 0;
                    for (int y = 0; y < height; y++)
                        for (int x = 0; x < width; x++)
                        {
                            if (Alpha(x, y) == 0) continue;
                            visible++;
                            if (Alpha(x, y) == 255) solid++;
                            else if (NearNothing(x, y)) edge++;
                            else holes++;
                        }
                    Assert.That(holes, Is.Zero, $"{kind} from side {side}, step {pose}: dots inside the body through which one sees");
                    Assert.That(Enumerable.Range(0, height).All(y => Alpha(0, y) == 0 && Alpha(width - 1, y) == 0) && Enumerable.Range(0, width).All(x => Alpha(x, height - 1) == 0 && (kind != "spider" || Alpha(x, 0) == 0)), Is.True, $"{kind} from side {side} is cut off");
                    var empty = dots.First(dot => dot.a == 0);
                    Assert.That(empty.r + empty.g + empty.b, Is.GreaterThan(60), "what is mixed in along the edge is fur and not black");
                }
            TestContext.WriteLine($"{kind}: {visible} dots seen (before {Before[kind]}), {solid} solid, {edge} along the edge");
            Assert.That(visible, Is.GreaterThan(Before[kind] * 0.98f));
            Assert.That(solid, Is.GreaterThan(visible * 0.85f));
        }
    }
}
#endif
