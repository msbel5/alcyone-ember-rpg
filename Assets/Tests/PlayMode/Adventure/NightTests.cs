using System.Collections;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Interaction;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Interaction;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.Quest;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>FRP-40, WATCH-03 and 05, with the keys and the pages of the game: the lantern in the hand, waiting for the evening at
    /// the table, and three nights that are walked, stood and paid for.</summary>
    public sealed class NightTests : SceneDriver
    {
        private static ActorRecord Keeper => NightWatch.KeeperOf(World, new SettlementId(Game.CurrentSettlementKey), World.MainQuest.Round?.Night ?? NightWatch.NextNight(World));
        private static RuntimeLantern InTheHand => Rig.GetComponentInChildren<RuntimeLantern>(true);

        /// <summary>As the story leaves somebody who gave their word below: at home, with a debt.</summary>
        private IEnumerator HomeByTheOath()
        {
            yield return NewAdventure();
            (World.MainQuest.Act, World.MainQuest.HeardWitness, World.MainQuest.OfferedPact, World.MainQuest.KeptPact) = (4, true, true, true);
            Game.FinishHomecoming();
            yield return Until(() => Shows("HOME AGAIN"), "the closing page");
            Assert.That(Shows("hands you a lantern. It is in your pack."), Is.True, Everything);
            yield return Click("CONTINUE");
            yield return Until(() => Free, "the story to let go");
        }

        private IEnumerator Say(string words, string button)
        {
            yield return Write(words);
            if (Real) yield return Tap(Keys.enterKey);
            else yield return Click(button);
            yield return Frames(5);
        }

        [UnityTest]
        public IEnumerator ThreeNights_AreWalked_Stood_AndPaidFor()
        {
            yield return HomeByTheOath();
            World.PlayerGold = 200;

            yield return Tap(Keys.lKey);
            yield return Frames(3);
            Assert.That((LanternRules.Burns(World), InTheHand?.Burns, InTheHand?.GetComponent<Light>().isActiveAndEnabled), Is.EqualTo((true, (bool?)true, (bool?)true)));
            yield return Tap(Keys.lKey);
            yield return Frames(3);
            Assert.That((LanternRules.Burns(World), InTheHand?.Burns), Is.EqualTo((false, (bool?)false)), "still in the hand, and dark");
            yield return Tap(Keys.iKey);
            yield return Until(() => Shows("LEFT HAND"), "the lantern on the page of the pack");
            yield return Click("Hooded Lantern");
            yield return Click("Light it");
            yield return Until(() => Shows("Put it out"), "the page to say that it burns");
            PlayerRoutes.Picture("night-pack");
            yield return Tap(Keys.escapeKey);
            yield return Until(() => Free, "the pack to close");

            // The evening is waited for at the table: told first, agreed to, and then the hours go by outside.
            long began = World.Time.TotalMinutes;
            yield return Tap(Keys.rKey);
            yield return Say("wait until dusk", "SEND");
            yield return Until(() => Shows("until 18:00"), "what waiting means");
            Assert.That(World.Time.TotalMinutes - began, Is.LessThan(3));
            yield return Say("Yes, I wait until dusk.", "SEND");
            yield return Until(() => Free && World.Time.Hour == 18, "the evening", 3000);
            yield return Until(() => Free, "the time to run as usual");

            // The round, on foot and with the light.
            Game.WaitFor((21 - World.Time.Hour) * 60);
            yield return Frames(30);
            var guard = Keeper;
            yield return TalkTo(guard.Id);
            PlayerRoutes.Picture("night-guard");
            yield return Click("I will walk the round with my lantern.");
            yield return Until(() => World.MainQuest.Round != null, "the watch to change hands");
            yield return Tap(Keys.escapeKey);
            yield return Until(() => Free, "the talk to end");
            foreach (int house in NightWatch.Ends(Game.Town.Plan))
            {
                int seen = World.MainQuest.Round.Seen;
                yield return WalkTo(Spot(Game.Town.Plan.Doorstep(house)));
                yield return Until(() => World.MainQuest.Round.Seen != seen, $"the light to reach the end of the town. {Game.ReadQuestGuidance().Line}");
                PlayerRoutes.Picture("night-end-" + house);
                if (TownThings.DoorOf(Game.Town, house).Value != World.MainQuest.Round.Door) continue;
                var door = Object.FindObjectsByType<RuntimeDoorView>(FindObjectsSortMode.None).OrderBy(view => Apart(view.Doorway, Rig.position)).First();
                Assert.That(door.IsOpen, Is.True, "somebody forgot to shut it");
                yield return WalkTo(Beside(door.Doorway, 1.8f), 0.3f);
                yield return Face(door.Doorway);
                yield return Frames(5);
                Assert.That(EmberPlayerInteractRaycaster.Prompt, Does.StartWith("Shut"));
                yield return Tap(Keys.eKey);
                yield return Until(() => door.IsShut, "the door to shut");
            }
            Assert.That((World.MainQuest.Round.IsDone, World.MainQuest.Round.ShutIt, World.MainQuest.NightsOwed), Is.EqualTo((true, true, 3)));
            Note($"the round took {World.Time.TotalMinutes - began - (21 * 60 - began % 1440)} minutes of the evening");
            yield return TalkTo(guard.Id);
            yield return Click("Here is your watch back.");
            yield return Until(() => Shows("So it was you who shut"), "the guard's word");
            Assert.That((World.MainQuest.NightsOwed, World.MainQuest.NightsWalked), Is.EqualTo((2, 1)));
            yield return Tap(Keys.escapeKey);
            yield return Until(() => Free, "the talk to end");

            // The next evening, until dawn.
            Game.WaitFor(24 * 60);
            yield return Frames(30);
            yield return TalkTo(Keeper.Id);
            yield return Click("I will stand the watch until dawn.");
            yield return Until(() => World.MainQuest.NightsOwed == 1, "the dawn", 3000);
            Assert.That(World.Time.Hour, Is.EqualTo(6));
            yield return Until(() => Free, "the morning", 3000);

            // And gold for the last, by day.
            Game.WaitFor(4 * 60);
            yield return Frames(30);
            int gold = World.PlayerGold;
            yield return TalkTo(Keeper.Id);
            yield return Click("What if somebody else stands my nights?");
            yield return Until(() => Shows("for one night."), "the price");
            PlayerRoutes.Picture("night-price");
            yield return Click("for one night.");
            yield return Until(() => World.MainQuest.NightsOwed == 0, "the gold to change hands");
            Assert.That((World.PlayerGold + World.MainQuest.WatchGold, World.MainQuest.NightsPaid, World.PlayerBountyGold), Is.EqualTo((gold, 1, 0)));
            yield return Tap(Keys.escapeKey);
            yield return Until(() => Free, "the talk to end");
            Assert.That(Game.LatestStory, Does.Contain("You kept two nights yourself"));
        }

        // Set down it burns on the ground, and the light is where the lantern is.
        [UnityTest]
        public IEnumerator TheLight_StaysWithTheLantern()
        {
            yield return HomeByTheOath();
            Game.WaitFor((22 - World.Time.Hour + 24) % 24 * 60);
            yield return Frames(20);
            yield return Tap(Keys.lKey);
            yield return Frames(5);
            PlayerRoutes.Picture("night-lit");
            yield return Tap(Keys.lKey);
            yield return Frames(5);
            PlayerRoutes.Picture("night-dark");
            yield return Tap(Keys.lKey);
            yield return Tap(Keys.iKey);
            yield return Until(() => Shows("LEFT HAND"), "the lantern on the page of the pack");
            yield return Click("Hooded Lantern");
            yield return Click("Put down");
            yield return Tap(Keys.escapeKey);
            yield return Until(() => Free, "the pack to close");
            yield return Frames(30);
            Assert.That(InTheHand, Is.Null, "the hand is empty");
            var lies = Object.FindFirstObjectByType<RuntimeLooseItem>();
            Assert.That(lies?.GetComponentInChildren<RuntimeLantern>()?.Burns, Is.True, "and the light is on the ground");
            PlayerRoutes.Picture("night-ground");
            yield return LookAt(lies.transform.position + Vector3.up * 0.1f);
            Assert.That(EmberPlayerInteractRaycaster.Prompt, Does.Contain("lantern"));
            yield return Tap(Keys.eKey);
            yield return Until(() => LanternRules.Burns(World) && InTheHand != null && InTheHand.Burns, "the lantern back in the hand, still burning");
        }
    }
}
