using System.Collections;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>FRP-48, the last delve alone: the copper is read by the test, everything from the ladder on is done with keys and mouse.
    /// The whole way from the menu is in LargeStoryTests.</summary>
    public sealed class LastWatchRoutes : Swordplay
    {
        private static bool HasKey => World.PlayerInventory.Items.Any(i => i.TemplateId == WorldItemCatalog.TarnishedKeyTemplateId);

        private IEnumerator InTheLastDelve(string classId, Tally way)
        {
            yield return NewAdventure(7u, "crossroads", classId, shortAdventure: false);
            for (ulong delve = 1001UL; World.MainQuest.Act == 1; delve++) World.MainQuest.TryFindInscription(delve, out _);
            Game.ProofConsultSage();
            Assert.That(World.MainQuest.Act, Is.EqualTo(3));
            string name = World.Overland.Settlements.First(s => s.Id.Value == World.MainQuest.FinalDelveId).Name;
            Assert.That(Game.TryTravelToSettlement(name, out var road), Is.True, road);
            EmberCrpg.Presentation.Ember.Bootstrap.EmberWorldContinuity.Carry(Game);
            var before = Rig;
            UnityEngine.SceneManagement.SceneManager.LoadScene(EmberCrpg.Presentation.Ember.EmberScenes.GeneratedWorld);
            yield return Until(() => Rig != null && Rig != before, "the last delve", 3000);
            yield return TheWorldStands();
            yield return Until(() => Free, "the way in");
            yield return Brave(Beside(RuntimeDungeonLayoutInfo.KeyWorld, 1.3f), 0.3f, way);
            yield return Until(() => HasKey, "the key");
            yield return Brave(Beside(RuntimeDungeonLayoutInfo.BossDoorWorld, 1.9f), 0.3f, way);
            yield return Frames(20);
            Assert.That(Game.DelveDoorOpen, Is.False, "it opens for nobody who merely comes near");
        }

        private IEnumerator LookAtTheSeal()
        {
            yield return LookAt(RuntimeDungeonLayoutInfo.BossDoorWorld + Vector3.up * 1.3f);
            Assert.That(EmberCrpg.Presentation.Ember.Interaction.EmberPlayerInteractRaycaster.Prompt, Is.EqualTo("Look at the sealed door"), Everything);
            yield return Tap(Keys.eKey);
            yield return Until(() => Shows("Unlock the sealed door with a key"), "the page of the door");
            Assert.That(Shows("Long straight tracks run through the dust") && Shows("None leads past this door"), Is.True, Everything);
        }

        [UnityTest]
        public IEnumerator ByTheBlade([Values("warrior", "mage")] string classId)
        {
            var way = new Tally();
            yield return InTheLastDelve(classId, way);
            if (Hero.Vitals.Health.Current < Hero.Vitals.Health.Max || Hero.Vitals.Mana.Current < 20) yield return Sleep();
            yield return LookAtTheSeal();
            PlayerRoutes.Picture("seal-page");
            Assert.That(Shows("The last line is scratched out."), Is.True, "why the other way is shut");
            yield return Click("Unlock the sealed door with a key");
            yield return Until(() => Shows("DO IT"), "the question");
            yield return Click("LEAVE IT");
            Assert.That((Game.DelveDoorOpen, HasKey), Is.EqualTo((false, true)), "a second thought costs nothing");
            yield return Click("Unlock the sealed door with a key");
            yield return Click("DO IT");
            yield return Until(() => Game.DelveDoorOpen && Free, "the seal to open");
            var duel = new Tally();
            int crouches = WorldCombatFeedbackFeed.CrouchStamp, gold = World.PlayerGold;
            var watch = Watch();
            yield return FaceTheLast(duel);
            Note($"{classId}, before the seal {way}; the last Warden: {duel}, {WorldCombatFeedbackFeed.CrouchStamp - crouches} leaps, {watch.High - watch.Low:0.00} m high. Health {Hero.Vitals.Health.Current}/{Hero.Vitals.Health.Max}");
            Assert.That(WorldCombatFeedbackFeed.CrouchStamp - crouches, Is.GreaterThanOrEqualTo(1), "it leapt");
            yield return Until(() => Shows("THE WARDEN FALLS"), "the last page");
            PlayerRoutes.Picture("warden-falls");
            Assert.That(Shows("You never learned what the last line of the copper said."), Is.True, Everything);
            yield return Click("CONTINUE");
            Assert.That(World.PlayerGold, Is.GreaterThan(gold));
        }

        [UnityTest]
        public IEnumerator ByWhatOneLeavesInTheStone()
        {
            var way = new Tally();
            yield return InTheLastDelve("diplomat", way);
            World.MainQuest.HeardWitness = true; // told by a reader in LargeStoryTests
            World.MainQuest.Reason = "Somebody told you of it, because you had walked side by side.";
            yield return Recover(way);
            yield return LookAtTheSeal();
            int most = Hero.Vitals.Health.Max, price = most / 5;
            yield return Click("Leave a part of your life in its stone");
            yield return Until(() => Shows("DO IT"), "the price");
            PlayerRoutes.Picture("price");
            Assert.That(Shows($"You leave {price} of your {most} health in the stone."), Is.True, Everything);
            yield return Click("LEAVE IT");
            Assert.That((Hero.Vitals.Health.Max, World.MainQuest.Act), Is.EqualTo((most, 3)));
            yield return Click("Leave a part of your life in its stone");
            yield return Click("DO IT");
            yield return Until(() => Shows("THE WARDEN RESTS"), "the last page");
            PlayerRoutes.Picture("warden-rests");
            Assert.That((Hero.Vitals.Health.Max, World.MainQuest.Act, Game.DelveDoorOpen), Is.EqualTo((most - price, 4, true)));
            yield return Click("CONTINUE");
            yield return Until(() => Free, "the page to close");
            yield return Frames(120);
            Assert.That(ActorView.Shown.Any(v => v.gameObject.activeInHierarchy && v.name.Contains("Warden of")), Is.False, "nobody is behind it");
            yield return WalkTo(Beside(RuntimeDungeonLayoutInfo.ChestWorld, 2.1f), 0.4f);
            PlayerRoutes.Picture("behind-the-seal");
        }

        // How high it really flies, from the figure one sees.
        private sealed class Height { public float Low = float.MaxValue, High = float.MinValue; }
        private Height Watch()
        {
            var seen = new Height();
            IEnumerator Look()
            {
                while (Game != null && World.MainQuest.Act == 3)
                {
                    var view = ActorView.Shown.FirstOrDefault(v => v.name.Contains("Warden of"));
                    if (view != null) (seen.Low, seen.High) = (Mathf.Min(seen.Low, view.transform.position.y), Mathf.Max(seen.High, view.transform.position.y));
                    if (WorldCombatFeedbackFeed.Crouch.Id != 0UL && _shots < 6 && Time.frameCount % 20 == 0) PlayerRoutes.Picture("leap-" + _shots++);
                    yield return null;
                }
            }
            Rig.GetComponent<MonoBehaviour>().StartCoroutine(Look());
            return seen;
        }
        private int _shots;
    }
}
