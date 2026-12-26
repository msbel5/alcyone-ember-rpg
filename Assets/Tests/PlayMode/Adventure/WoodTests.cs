using System.Collections;
using System.Linq;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.WorldDirector;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>FRP-41, LAND-02, in the scene: nobody walks through the trunk of a tree, everybody walks under its branches, and it is
    /// one tree also after the land was put away and laid out again.</summary>
    public sealed class WoodTests : JourneyHands
    {
        private static Vector3 InScene(WorldSpot spot)
        {
            var (east, north) = WorldSpot.At(Game.BillboardOriginCell()).To(spot, World.Overland);
            return new Vector3((float)east, 0f, (float)north);
        }

        private static CapsuleCollider[] TrunksAt(Vector3 spot) => Object.FindObjectsByType<CapsuleCollider>(FindObjectsSortMode.None)
            .Where(body => body.name == "Vegetation" && Apart(body.transform.TransformPoint(body.center), spot) < 0.5f).ToArray();

        private static void PutBody(Vector3 spot)
        {
            var body = Rig.GetComponent<CharacterController>();
            body.enabled = false;
            Physics.SyncTransforms();
            float ground = Physics.Raycast(spot + Vector3.up * 200f, Vector3.down, out var hit, 500f, ~(1 << 2), QueryTriggerInteraction.Ignore) ? hit.point.y : 0f;
            Rig.position = new Vector3(spot.x, ground + 0.1f, spot.z);
            Physics.SyncTransforms();
            body.enabled = true;
        }

        [UnityTest]
        public IEnumerator ATrunk_StopsTheBody_FromEverySide_AndStandsThereOnce()
        {
            yield return NewAdventure();
            var map = World.Overland;
            // A stretch of land without a town that has trees of every size on it.
            var ground = Game.Ground;
            var home = map.Settlements.First(place => place.Id.Value == Game.CurrentSettlementKey).TilePosition;
            WorldSpot middle = default;
            Woods.Tree[] chosen = null;
            for (int reach = 1; chosen == null && reach < 12; reach++)
                foreach (var (dx, dy) in new[] { (reach, 0), (-reach, 0), (0, reach), (0, -reach) })
                {
                    int x = WorldSpot.Wrap(home.X + dx, map.Width), y = home.Y + dy;
                    if (y < 0 || y >= map.Height || map.TileAt(x, y).SettlementIds.Count > 0) continue;
                    middle = new WorldSpot(x, y, 125d, 5125d);
                    if (ground.BiomeAt(middle) == BiomeKind.Coast) continue;
                    var trees = Woods.In(ground, new WorldSpot(x, y, 0d, 5000d), 250d).Where(tree => ground.MetresToRoad(tree.Spot) > 12d).ToList();
                    var alone = trees.Where(tree => trees.Count(other => Mathf.Abs((float)(other.Spot.East - tree.Spot.East)) < 6f && Mathf.Abs((float)(other.Spot.North - tree.Spot.North)) < 6f) == 1).OrderBy(tree => tree.Scale).ToList();
                    if (alone.Count < 5) continue;
                    chosen = new[] { alone.First(), alone[alone.Count / 2], alone.Last() };
                    break;
                }
            Assert.That(chosen, Is.Not.Null, "a wood somewhere near");
            yield return SetDownAt(middle);

            foreach (var tree in chosen)
            {
                var trunk = InScene(tree.Spot);
                Assert.That(TrunksAt(trunk).Length, Is.EqualTo(1), "one tree, one trunk");
                Assert.That(TrunksAt(trunk)[0].radius, Is.EqualTo(tree.TrunkRadius).Within(0.01f));
                foreach (bool runs in new[] { false, true })
                    for (int side = 0; side < 4; side++)
                    {
                        var from = Quaternion.Euler(0f, side * 90f, 0f) * Vector3.forward;
                        PutBody(trunk + from * 2.2f);
                        yield return Frames(10);
                        yield return Face(trunk);
                        if (runs) Press(Keys.leftShiftKey);
                        Press(Keys.wKey);
                        float nearest = float.MaxValue;
                        for (int i = 0; i < 45; i++)
                        {
                            yield return null;
                            nearest = Mathf.Min(nearest, Apart(Rig.position, trunk));
                        }
                        LetGo();
                        yield return Frames(3);
                        Assert.That(nearest, Is.InRange(tree.TrunkRadius + 0.25f, 1.3f), $"trunk of {tree.TrunkRadius * 2f:0.00} m, side {side}, {(runs ? "running" : "walking")}: up to it, never into it, and no branch before it");
                    }
                Note($"a trunk of {tree.TrunkRadius * 2f:0.00} m stops the body from four sides");
            }

            // Two kilometres off the land is another. Back again, the same tree stands there once.
            var last = chosen[1];
            int bodies = Object.FindObjectsByType<CapsuleCollider>(FindObjectsSortMode.None).Count(body => body.name == "Vegetation");
            PutBody(InScene(last.Spot) + Vector3.forward * 1500f);
            yield return Frames(240);
            Assert.That(TrunksAt(InScene(last.Spot)), Is.Empty, "put away");
            PutBody(InScene(last.Spot) + Vector3.forward * 3f);
            yield return Until(() => TrunksAt(InScene(last.Spot)).Length > 0, "the land to come back", 1800);
            yield return Frames(120);
            Assert.That(TrunksAt(InScene(last.Spot)).Length, Is.EqualTo(1));
            Note($"{bodies} trunks round the player");

            // Whoever stood in a tree in an older game is beside it after the first step.
            PutBody(InScene(last.Spot));
            yield return Frames(5);
            Press(Keys.wKey);
            yield return Frames(20);
            LetGo();
            Assert.That(Apart(Rig.position, InScene(last.Spot)), Is.GreaterThan(last.TrunkRadius + 0.25f));
        }
    }
}
