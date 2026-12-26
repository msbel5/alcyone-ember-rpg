using System.Collections;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.World;
using EmberCrpg.Presentation.Ember.Interaction;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Interaction;
using EmberCrpg.Simulation.WorldDirector;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>FRP-32 HOUSE-04 and FRP-33 in the real scene: a door is opened by whoever uses it, not by whoever passes.</summary>
    public sealed class DoorTests : SceneDriver
    {
        private static RuntimeDoorView DoorOf(int house)
        {
            var at = RuntimeBuildingBuilder.Entrance(Plan.Buildings[house], out _);
            return Object.FindObjectsByType<RuntimeDoorView>(FindObjectsSortMode.None).OrderBy(door => Apart(door.transform.position, at)).First();
        }

        private static FixtureState Record(int house) => World.Fixtures.Find(TownThings.DoorOf(Game.Town, house));

        [UnityTest]
        public IEnumerator ComingNear_OpensNoDoor()
        {
            yield return NewAdventure();
            var plan = Plan;
            int house = plan.Homes()[0];
            var door = DoorOf(house);
            var shut = door.transform.localRotation;
            var entrance = RuntimeBuildingBuilder.Entrance(plan.Buildings[house], out var outward);
            float widest = 0f;
            yield return WalkTo(entrance + outward * 1.3f, 0.3f, () =>
            {
                widest = Mathf.Max(widest, Quaternion.Angle(shut, door.transform.localRotation));
                return false;
            });
            yield return Face(entrance);
            for (int i = 0; i < 60; i++)
            {
                widest = Mathf.Max(widest, Quaternion.Angle(shut, door.transform.localRotation));
                yield return null;
            }
            Assert.That(widest, Is.LessThan(1f), "nobody touched it");
        }

        /// <summary>FRP-44 VOICE-01: what is heard of one door, looked up in every picture.</summary>
        private sealed class DoorEar : MonoBehaviour
        {
            public Vector3 Doorway;
            public readonly List<DoorSound> Heard = new List<DoorSound>();
            private int _count = RuntimeAudioDirector.LastDoor.Count;

            public static DoorEar At(RuntimeDoorView door)
            {
                var ear = door.gameObject.AddComponent<DoorEar>();
                ear.Doorway = door.Doorway;
                return ear;
            }

            private void LateUpdate()
            {
                var last = RuntimeAudioDirector.LastDoor;
                if (last.Count == _count) return;
                _count = last.Count;
                if (Apart(last.At, Doorway) < 0.3f) Heard.Add(last.Sound);
            }
        }

        [UnityTest]
        public IEnumerator TheTavernDoor_OpensAndShutsWithTheKey_AndStaysAsItWasLeft()
        {
            yield return NewAdventure();
            var plan = Plan;
            var door = DoorOf(Plan.Tavern);
            var entrance = RuntimeBuildingBuilder.Entrance(plan.Buildings[Plan.Tavern], out var outward);
            yield return WalkTo(entrance + outward * 1.3f, 0.3f);
            yield return Face(entrance);
            yield return Frames(6);
            Assert.That(EmberPlayerInteractRaycaster.Prompt, Is.EqualTo("Open the tavern door"));
            Assert.That(Ahead(-outward, 1.6f), Does.StartWith("DoorPanel"), "shut, it stops the player");

            var ear = DoorEar.At(door);
            Press(Keys.eKey); // and it is held down
            yield return Until(() => door.IsOpen, "the door");
            for (int i = 0; i < 45; i++)
            {
                Assert.That(door.IsOpen, Is.True, "a held key does not swing it to and fro");
                yield return null;
            }
            Release(Keys.eKey);
            Assert.That(Record(Plan.Tavern).Open, Is.True);
            Assert.That(ear.Heard, Is.EqualTo(new[] { DoorSound.Open }), "it is heard once, from where it hangs");
            Assert.That(Ahead(-outward, 1.6f), Is.EqualTo("nothing"), "open, it is in nobody's way");
            PlayerRoutes.Picture("door-open");
            yield return Frames(3);

            yield return WalkTo(Spot(plan.Room(Plan.Tavern)[0]), 0.5f);
            yield return Frames(20);
            Assert.That(door.IsOpen, Is.True, "left open behind the player");
            yield return Tap(Keys.f5Key);
            yield return Until(() => Shows("Saved"), "the save");

            yield return WalkTo(entrance - outward * 1.3f, 0.3f);
            yield return Face(door.transform.position + door.transform.right * 0.8f);
            yield return Frames(6);
            Assert.That(EmberPlayerInteractRaycaster.Prompt, Is.EqualTo("Shut the tavern door"));
            yield return Tap(Keys.eKey);
            yield return Until(() => door.IsShut, "the door to shut");
            Assert.That(Touching(), Is.EqualTo("nothing"), "and nobody is caught in it");
            yield return Frames(20);
            Assert.That(ear.Heard, Is.EqualTo(new[] { DoorSound.Open, DoorSound.Close }));

            var before = Rig;
            yield return Tap(Keys.f9Key);
            yield return Until(() => Rig != null && Rig != before, "the load");
            yield return TheWorldStands();
            yield return Frames(20);
            Assert.That(Record(Plan.Tavern).Open && DoorOf(Plan.Tavern).IsOpen, Is.True, "as it stood when the game was saved");
        }

        /// <summary>Somebody whose way leads through a door opens it and shuts it. Somebody who walks past does not.</summary>
        [UnityTest]
        public IEnumerator AResident_UsesTheDoor_OnlyOnTheWayThroughIt()
        {
            yield return NewAdventure();
            var plan = Plan;
            var door = DoorOf(Plan.Tavern);
            var entrance = RuntimeBuildingBuilder.Entrance(plan.Buildings[Plan.Tavern], out var outward);
            var aside = new Vector3(outward.z, 0f, -outward.x);
            yield return WalkTo(Spot(plan.Free(new GridPosition(Mathf.RoundToInt((entrance + outward * 7f).x), Mathf.RoundToInt((entrance + outward * 7f).z)))), 0.5f);
            yield return Face(entrance);
            var view = ActorView.Shown.Where(v => v.HasDomainActorId && World.Actors.Get(v.DomainActorId) is { Role: ActorRole.Talker } who && who.Position.Floor == 0 && who.Home.Floor == 0)
                .OrderBy(v => Apart(v.transform.position, entrance)).First();
            var person = World.Actors.Get(view.DomainActorId);
            GridPosition Cell(Vector3 spot) => Game.Town.CellAt(spot.x, spot.z);

            IEnumerator Go(Vector3 from, Vector3 to, System.Action<bool> open)
            {
                person.MoveTo(Cell(from));
                view.gameObject.SetActive(false); // the figure is there at once
                view.gameObject.SetActive(true);
                yield return Until(() => Apart(view.transform.position, from) < 1.2f, "the figure at its start", 1200);
                yield return Until(() => door.IsShut, "the door to be shut before", 120);
                person.MoveTo(Cell(to));
                bool opened = false;
                yield return Until(() =>
                {
                    opened |= !door.IsShut;
                    return Apart(view.transform.position, to) < 1f;
                }, "the figure at its end", 1200);
                open(opened);
            }

            bool used = false;
            yield return Go(entrance + outward * 1.4f + aside * 5f, entrance + outward * 1.4f - aside * 5f, open => used = open);
            Assert.That(used, Is.False, "they only walked past");
            yield return Go(entrance + outward * 3f, entrance - outward * 2f, open => used = open);
            Assert.That(used, Is.True, "they went in");
            yield return Until(() => door.IsShut, "the door to fall shut behind them", 200);
            Assert.That(Record(Plan.Tavern)?.Open ?? false, Is.False);
        }

        [UnityTest]
        public IEnumerator AStrangersDoor_IsKnockedOn_AndThePageNamesTheOtherWays()
        {
            yield return NewAdventure();
            var plan = Plan;
            int house = plan.Homes().First(i => Household.Of(World, Game.Town, i).Count > 0);
            foreach (var person in Household.Of(World, Game.Town, house)) person.MoveTo(Game.Town.Centre.Translate(9, 9));
            var entrance = RuntimeBuildingBuilder.Entrance(plan.Buildings[house], out var outward);
            yield return WalkTo(entrance + outward * 1.3f, 0.3f);
            yield return Face(entrance);
            yield return Frames(6);
            Assert.That(EmberPlayerInteractRaycaster.Prompt, Is.EqualTo("Knock on a stranger's door"));
            var ear = DoorEar.At(DoorOf(house));
            yield return Tap(Keys.eKey);
            yield return Frames(4);
            Assert.That(Shows("Nobody answers."), Is.True, Everything);
            Assert.That(ear.Heard, Is.EqualTo(new[] { DoorSound.Knock }), "a knock is a knock and no creaking");
            Assert.That(DoorOf(house).IsShut, Is.True);

            yield return Tap(Keys.vKey);
            yield return Until(() => Shows("Force a stranger's door"), "the other ways");
            Assert.That(Shows("% chance") && Shows("You have nothing to pick a lock with."), Is.True, Everything);
            PlayerRoutes.Picture("door-other-ways");
            yield return Frames(3);
            yield return Click("Force a stranger's door");
            yield return Frames(2);
            Assert.That(Shows("is a crime if anybody sees you") && Shows("DO IT"), Is.True, "it is said before it is done");
            Assert.That(Record(house)?.Damage ?? FixtureDamage.None, Is.EqualTo(FixtureDamage.None));
            yield return Click("LEAVE IT");
            Assert.That(Shows("DO IT"), Is.False);
            yield return Click("Force a stranger's door");
            yield return Frames(2);
            yield return Click("DO IT");
            yield return Frames(4);
            Assert.That(Shows("d100"), Is.True, Everything);
            yield return Tap(Keys.escapeKey);
            yield return Frames(30);
            Assert.That(DoorOf(house).IsOpen, Is.EqualTo(Record(house)?.Open == true), "the leaf shows what the dice decided");
            Assert.That(ear.Heard, Is.EqualTo(new[] { DoorSound.Knock, Record(house)?.Damage is null or FixtureDamage.None ? DoorSound.Hold : DoorSound.Break }), "and so does what is heard");
        }
    }
}
