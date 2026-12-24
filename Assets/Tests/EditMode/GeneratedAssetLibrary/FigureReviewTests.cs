#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EmberCrpg.Data.GeneratedAssets;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Sprites;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.GeneratedAssets
{
    /// <summary>FRP-32 FIG-01: nobody wears a picture that was found faulty, and everybody else keeps theirs.</summary>
    public sealed class FigureReviewTests
    {
        private static readonly string[] Roles = Enum.GetNames(typeof(NpcRole)).Select(role => "npc_" + role.ToLowerInvariant())
            .Concat(new[] { "monster_bandit", "monster_skeleton", "monster_wolf", "monster_spider", "monster_ghost" }).ToArray();

        [Test]
        public void NoRejectedFigureIsSeen_AndASoundOneIsKept()
        {
            var pool = GeneratedAssetRuntimeDatabase.Current;
            Assert.That(pool, Is.Not.Null);
            var seen = new SortedDictionary<string, SortedSet<string>>();
            int changed = 0, kept = 0;
            foreach (string role in Roles)
                for (int seed = 1; seed < 4000; seed += 7)
                {
                    bool was = pool.TryResolve(new GeneratedAssetQuery { kind = GeneratedAssetKind.CharacterBillboard, role = role.StartsWith("npc_") ? role.Substring(4) : role, seed = seed, requireHumanApproved = false, excludeForbidden = true }, out var before);
                    bool found = GeneratedNpcBillboardResolver.TryResolveRecord(pool, role, seed, out var now);
                    if (!found) continue;
                    string picture = FigureReview.PictureOf(now);
                    Assert.That(FigureReview.IsRejected(picture), Is.False, $"{role} {seed} wears {picture}");
                    GeneratedNpcBillboardResolver.TryResolveRecord(pool, role, seed, out var again);
                    Assert.That(FigureReview.PictureOf(again), Is.EqualTo(picture), "the same person looks the same tomorrow");
                    if (was && !FigureReview.IsRejected(FigureReview.PictureOf(before)))
                    {
                        kept++;
                        Assert.That(picture, Is.EqualTo(FigureReview.PictureOf(before)), $"{role} {seed} had nothing wrong with it");
                    }
                    else changed++;
                    if (!seen.TryGetValue(role, out var set)) seen.Add(role, set = new SortedSet<string>());
                    set.Add(picture);
                }
            foreach (var row in seen) TestContext.WriteLine($"{row.Key}: {string.Join(", ", row.Value)}");
            TestContext.WriteLine($"{kept} keep their figure, {changed} get another; without any: {string.Join(", ", Roles.Where(r => !seen.ContainsKey(r)))}");
            Assert.That(kept, Is.GreaterThan(changed), "most of the pool is sound");
            Assert.That(seen.Where(row => row.Key.StartsWith("npc_") && row.Value.Count < 2).Select(row => row.Key), Is.Empty, "a trade with one face");
            Assert.That(seen.ContainsKey("monster_wolf"), Is.False, "no man stands in for a wolf");
        }

        [Test]
        public void EveryRejectedFigure_IsStillInThePool_WithItsReason()
        {
            var pictures = new HashSet<string>(GeneratedAssetRuntimeDatabase.Current.Records.Select(FigureReview.PictureOf).Where(name => name != null), StringComparer.OrdinalIgnoreCase);
            foreach (var row in FigureReview.Rejected)
            {
                Assert.That(pictures, Does.Contain(row.Key), "a name nobody knows rejects nothing");
                Assert.That(row.Value, Is.Not.Empty);
                Assert.That(File.Exists($"Assets/StreamingAssets/Generated/Core/{row.Key}.png"), Is.True, row.Key);
            }
        }
    }
}
#endif
