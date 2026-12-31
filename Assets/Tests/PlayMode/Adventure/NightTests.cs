using System.Collections;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Interaction;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Interaction;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.Quest;
using EmberCrpg.Simulation.WorldDirector;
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
            Assert.That((LanternRules.Burns(World), InTheHand?.Burns, InTheHand?.GetComponentInChildren<Light>().isActiveAndEnabled), Is.EqualTo((true, (bool?)true, (bool?)true)));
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

        /// <summary>The owner's finding of 26 December: the guard's lamp hung in the air beside his knee. The numbers are where the fist
        /// is in each source picture, in parts of its height: to the viewer's right and up from the foot.</summary>
        [UnityTest]
        public IEnumerator TheLamp_HangsFromTheFist_WhicheverGuardHasTheWatch([Values("art_guard_watchman", "art_knight")] string look)
        {
            RuntimeWatchLantern watch = null;
            for (uint seed = 7; watch?.Look != look; seed++)
            {
                Assert.That(seed, Is.LessThan(40u), "a town whose watch looks like " + look);
                yield return NewAdventure(seed);
                Game.WaitFor((21 - World.Time.Hour) * 60);
                yield return Frames(45);
                var keeper = Keeper;
                watch = keeper == null ? null : ActorView.Of(keeper.Id.Value)?.GetComponent<RuntimeWatchLantern>();
            }
            var figure = watch.transform;
            yield return WalkTo(Beside(figure.position, 2.6f), 0.4f);
            yield return LookAt(figure.position + Vector3.up * 1.1f);
            PlayerRoutes.Picture("night-lamp-" + look);
            yield return Frames(3);
            var picture = figure.Find("Billboard").GetComponent<SpriteRenderer>();
            var frame = picture.bounds;
            var ring = figure.Find("WatchLantern").position + Vector3.up * 0.26f;
            if (figure.GetComponent<RuntimeFigureBody>() is { IsShown: true }) // it holds the lamp in its own hand, wherever it looks
            {
                var skin = figure.GetComponentInChildren<SkinnedMeshRenderer>();
                var now = new Mesh();
                skin.BakeMesh(now, useScale: true);
                float near = now.vertices.Min(spot => Vector3.Distance(skin.transform.TransformPoint(spot), ring));
                Object.Destroy(now);
                Note($"the ring is {near * 100f:0.0} cm from the skin, {(ring.y - frame.min.y) / frame.size.y:0.00} up");
                Assert.That(near, Is.LessThan(0.1f), "corners of the skin lie three centimetres apart, and a fist is as thick");
                yield break;
            }
            if (picture.sprite.name.StartsWith("npc_local_")) // painted anew, with the arms at the sides
            {
                Assert.That((ring.y - frame.min.y) / frame.size.y, Is.EqualTo(0.45f).Within(0.03f), "up");
                yield break;
            }
            var right = Vector3.Cross((Rig.position - figure.position).normalized, Vector3.up).normalized;
            Assert.That((ring.y - frame.min.y) / frame.size.y, Is.EqualTo(look == "art_knight" ? 0.455f : 0.84f).Within(0.03f), "up");
            Assert.That(Vector3.Dot(ring - figure.position, right) / frame.size.y, Is.EqualTo(look == "art_knight" ? 0.157f : 0.168f).Within(0.04f), "aside");
        }

        private static float Bright(Component figure) => figure.GetComponentInChildren<RuntimeFigureLight>().Shade.grayscale;

        /// <summary>NIGHT-01: the lamp of a house hangs on something, the night is outside its windows, and a person or an animal is as
        /// dark as the place they stand in, until somebody comes with a light. Nobody turns into thin air for it.</summary>
        [UnityTest]
        public IEnumerator TheNight_LiesOnEverybody_AndLiftsWithALight()
        {
            yield return HomeByTheOath();
            Game.WaitFor((12 - World.Time.Hour + 24) % 24 * 60);
            yield return Frames(60);
            var animal = Object.FindObjectsByType<RuntimeAnimal>(FindObjectsSortMode.None).Where(beast => beast.Kind != "rat" && Plan.HouseAt(beast.transform.position.x, beast.transform.position.z) < 0)
                .OrderBy(beast => Apart(beast.transform.position, Rig.position)).First();
            Assert.That(Bright(animal), Is.GreaterThan(0.85f), "noon");

            Game.WaitFor(11 * 60);
            yield return Frames(90);
            var keeper = ActorView.Shown.First(view => view.HasDomainActorId && view.DomainActorId.Equals(Keeper.Id));
            Assert.That(keeper.GetComponentInChildren<RuntimeLantern>()?.Burns, Is.True, "who has the watch has a light");
            Assert.That(Bright(keeper), Is.GreaterThan(0.45f));
            yield return WalkTo(Beside(animal.transform.position, 3f), 0.4f);
            yield return Frames(60);
            float dark = Bright(animal);
            PlayerRoutes.Picture("night-animal-dark");
            yield return Tap(Keys.lKey);
            yield return Frames(60);
            float lit = Bright(animal);
            PlayerRoutes.Picture("night-animal-lit");
            Note($"an animal {animal.Kind}, {Apart(animal.transform.position, Rig.position):0.0} m away: {dark:0.00} in the dark, {lit:0.00} by the lantern");
            Assert.That(lit, Is.GreaterThan(dark + 0.15f));
            yield return Tap(Keys.lKey);
            yield return Frames(60);
            Assert.That(Bright(animal), Is.LessThan(lit - 0.1f), "and it is dark again");
            Assert.That(Object.FindObjectsByType<RuntimeFigureLight>(FindObjectsSortMode.None).Where(figure => figure.Shade != Color.clear).All(figure => figure.Shade.a == 1f), Is.True);

            // In the inn, whose keeper is up late. Nine in the evening of the next day.
            Game.WaitFor((21 - World.Time.Hour + 24) % 24 * 60);
            var inn = Plan.Buildings[Plan.Tavern];
            var middle = new Vector3(inn.OriginX, 0f, inn.OriginZ);
            yield return Frames(60);
            var lamp = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(light => light.name == "HearthLight" && light.transform.position.y < HouseStair.Storey).OrderBy(light => Apart(light.transform.position, middle)).First();
            var parts = lamp.GetComponentsInChildren<MeshRenderer>(true);
            float top = parts.Max(part => part.bounds.max.y), foot = parts.Min(part => part.bounds.min.y);
            float roof = Physics.Raycast(lamp.transform.position, Vector3.up, out var over, 6f) ? over.point.y : -1f;
            Assert.That(top, Is.EqualTo(roof).Within(0.05f), "it hangs from the ceiling");
            Assert.That(foot, Is.GreaterThan(1.95f), "over everybody's head");
            var pane = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(part => part.name == "WindowPane" && part.bounds.center.y < HouseStair.Storey).OrderBy(part => Apart(part.bounds.center, middle)).First();
            yield return Frames(30);
            Assert.That(pane.sharedMaterial, Is.EqualTo(RuntimeMaterialPalette.Glass(lit: true)), "it glows into the street");
            yield return WalkTo(Plan.Room(Plan.Tavern).Select(Spot).Where(spot => Touching(spot + Vector3.up * 0.1f) == "nothing").OrderBy(spot => Apart(spot, middle)).First(), 0.5f);
            yield return Frames(60);
            Assert.That(pane.sharedMaterial, Is.EqualTo(RuntimeMaterialPalette.Glass(lit: false)), "from inside one sees the night");
            yield return Face(pane.bounds.center);
            yield return Frames(10);
            PlayerRoutes.Picture("night-inn");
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
            var elbow = Rig.GetComponentInChildren<UnityEngine.Camera>().WorldToViewportPoint(InTheHand.transform.root.GetComponentsInChildren<Transform>().First(part => part.name == "Wrist").TransformPoint(0f, 0f, -0.7f));
            Assert.That(elbow.x < 0f || elbow.y < 0f, Is.True, $"the arm comes in from outside the picture, and does not end in it at {elbow}");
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
