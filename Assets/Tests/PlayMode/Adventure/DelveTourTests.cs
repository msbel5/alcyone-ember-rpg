using System.Collections;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Interaction;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>
    /// FRP-16 DELVE-01 and DELVE-02: three delves walked on foot, twice each, with the seal shut and then open. Their
    /// dwellers are gone, because this is about the ground; the fights are in <see cref="LiveFightTests"/>.
    /// </summary>
    public sealed class DelveTourTests : SceneDriver
    {
        [UnityTest]
        public IEnumerator ADelve_CanBeWalkedFromTheLadderToTheLastRoom([Values(7u, 42u, 20260u)] uint seed)
        {
            yield return NewAdventure(seed);
            ulong home = Game.CurrentSettlementKey, delve = World.MainQuest.FinalDelveId;
            float since = Time.time;
            yield return TravelTo(delve);
            EmptyIt();
            Assert.That(Touching(), Is.EqualTo("nothing"));
            var ground = DelveGround.For(Plan.Seed);
            Vector3 At((float X, float Z) spot) { var town = ground.ToTown(spot); return new Vector3(town.X, 0f, town.Z); }

            // The chest: what the key opens is what is taken.
            yield return Near(RuntimeDungeonLayoutInfo.ChestWorld, 2.1f);
            yield return Face(RuntimeDungeonLayoutInfo.ChestWorld); // what lies behind one is not offered
            yield return Until(() => EmberPlayerInteractRaycaster.Prompt == "Open the chest", "the chest's prompt");
            yield return Tap(Keys.eKey);
            yield return Until(() => Shows("Worn Iron Sword") && Shows("copper"), "the chest's contents");
            yield return Click("TAKE ALL");
            Assert.That(Shows("The chest is empty."), Is.True, Everything);
            Assert.That(Swords(), Is.EqualTo(1));
            Assert.That(World.MainQuest.Act, Is.EqualTo(2));
            yield return Tap(Keys.escapeKey);
            yield return Until(() => Free, "the chest to close");

            // The plate: the bare stones beside it are safe, the plate is not, and it fires once.
            var corridor = GameObject.Find("C" + ground.Trapped.Id).transform;
            float lane = RuntimeTrapView.ClearLaneMeters / 2f - DelveGround.DoorGap / 2f;
            Vector3 Beside(float along) => corridor.TransformPoint(lane, 0f, along);
            bool nearSideFirst = Apart(Rig.position, Beside(-2f)) < Apart(Rig.position, Beside(2f));
            float near = nearSideFirst ? -2.2f : 2.2f;
            yield return Within(corridor.TransformPoint(0.4f, 0f, near * 3f));
            yield return LookAt(corridor.TransformPoint(0f, 1.9f, 0f)); // the frame of the doorway, where two ends of stone flickered
            PlayerRoutes.Picture($"delve-doorway-{seed}");
            yield return Within(corridor.TransformPoint(0f, 0f, near));
            int health = Hero.Vitals.Health.Current;
            yield return Follow(new[] { Beside(near), Beside(0f), Beside(-near) }, 0.25f);
            Assert.That(Hero.Vitals.Health.Current, Is.EqualTo(health), "the lane beside the plate is safe");
            yield return Follow(new[] { corridor.TransformPoint(0f, 0f, -near), corridor.TransformPoint(0f, 0f, near) }, 0.3f);
            int bruised = Hero.Vitals.Health.Current;
            Assert.That(bruised, Is.LessThan(health), "the plate hurts");
            yield return Follow(new[] { corridor.TransformPoint(0f, 0f, -near), corridor.TransformPoint(0f, 0f, near) }, 0.3f);
            Assert.That(Hero.Vitals.Health.Current, Is.EqualTo(bruised), "once");

            // The key, and the shut seal.
            yield return Near(RuntimeDungeonLayoutInfo.KeyWorld, 1.3f);
            yield return Until(() => Keys_() == 1, "the key");
            var last = At(ground.Middle(ground.Last));
            var door = RuntimeDungeonLayoutInfo.BossDoorWorld;
            yield return Near(door, 1.6f);
            yield return Push(last, 90);
            Assert.That(Apart(Rig.position, last), Is.GreaterThan(Apart(door, last)), "nobody walks through the seal");
            Assert.That(Game.DelveDoorOpen, Is.False);
            Assert.That(Keys_(), Is.EqualTo(1), "a shut seal keeps no key");

            // Up the ladder, home, and to the one who reads old letters.
            yield return Near(RuntimeDungeonLayoutInfo.StartRoomWorld, 0.8f);
            yield return Near(At(ground.Ladder), 1.5f);
            yield return Face(At(ground.Ladder));
            yield return Until(() => EmberPlayerInteractRaycaster.Prompt == "Climb out", "the ladder's prompt");
            yield return Tap(Keys.eKey);
            yield return Until(() => Shows("World Map"), "the map");
            yield return TravelTo(home);
            var sage = World.NpcSeeds.First(n => n.Role == NpcRole.Sage && n.Home.Value == home);
            var talk = Game.GetDialogSource(Residents.BodyOf(sage.Id));
            talk.SelectTopic(talk.GetTopics().First(t => t.Contains("copper")));
            Game.EndConversation();
            Assert.That(World.MainQuest.Act, Is.EqualTo(3));

            // Back down: nothing grew back, the key fits, and the last room is as solid as the first.
            yield return TravelTo(delve);
            EmptyIt();
            Assert.That(Swords(), Is.EqualTo(1));
            yield return Near(RuntimeDungeonLayoutInfo.ChestWorld, 2.1f);
            yield return Face(RuntimeDungeonLayoutInfo.ChestWorld); // what lies behind one is not offered
            yield return Tap(Keys.eKey);
            yield return Until(() => Shows("The chest is empty."), "an empty chest");
            yield return Tap(Keys.escapeKey);
            yield return Until(() => Free, "the chest to close");
            yield return Near(RuntimeDungeonLayoutInfo.BossDoorWorld, 1.8f);
            yield return Until(() => Game.DelveDoorOpen, "the seal to open");
            Assert.That(Keys_(), Is.EqualTo(0), "the lock keeps the key");
            EmptyIt(); // the Warden waits behind it
            yield return Frames(60);
            yield return Within(last);
            Assert.That(Apart(Rig.position, last), Is.LessThan(1f));
            yield return Near(RuntimeDungeonLayoutInfo.StartRoomWorld, 0.8f);
            Note($"seed {seed}: {ground.Layout.Rooms.Count} rooms, {RuntimeDungeonLayoutInfo.ArchetypeName}, chest, plate ({health - bruised} health), key, "
                + $"seal, ladder, town and back in {Time.time - since:0} s of play.");
        }

        private static int Swords() => World.PlayerInventory.Items.Count(i => i.TemplateId == WorldItemCatalog.WornIronSwordTemplateId);

        private static int Keys_() => World.PlayerInventory.Items.Where(i => i.TemplateId == WorldItemCatalog.TarnishedKeyTemplateId).Sum(i => i.Quantity);

        private static void EmptyIt()
        {
            foreach (var actor in World.Actors.Records.Where(a => a.Role == ActorRole.Enemy).ToList())
                actor.ApplyVitals(actor.Vitals.WithHealth(new VitalStat(0, actor.Vitals.Health.Max)));
        }

        private IEnumerator Within(Vector3 spot) => WalkTo(spot, 0.4f);

        private IEnumerator Push(Vector3 toward, int frames)
        {
            yield return Face(toward);
            Press(Keys.wKey);
            yield return Frames(frames);
            Release(Keys.wKey);
            yield return Frames(5);
        }
    }
}
