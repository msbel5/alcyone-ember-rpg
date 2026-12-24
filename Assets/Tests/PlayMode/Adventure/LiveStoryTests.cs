using System.Collections;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.UI.InGame;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Quest;
using EmberCrpg.Simulation.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>
    /// FIGHT-02, DELVE-03 and both endings, played from the first morning to the last page with keys and mouse. Nobody
    /// is moved, hurt or given anything by the test.
    /// </summary>
    public sealed class LiveStoryTests : Swordplay
    {
        private static ActorId Who(NpcRole role)
        {
            var here = new SettlementId(Game.CurrentSettlementKey);
            return Residents.BodyOf(World.NpcSeeds.First(n => n.Role == role && n.Home.Equals(here)).Id);
        }

        private static string Shape() => $"health {Hero.Vitals.Health.Current}/{Hero.Vitals.Health.Max}, mana {Hero.Vitals.Mana.Current}/{Hero.Vitals.Mana.Max}, "
            + $"level {World.PlayerLevel}, {World.PlayerXp} XP, {World.PlayerGold} gold, day {World.Time.TotalMinutes / 1440 + 1}";

        // The witness, the chest, the key past its keepers, and the sage's reading.
        private IEnumerator FromTheFirstMorningToTheSage(string classId, Tally road)
        {
            yield return NewAdventure(7u, "crossroads", classId);
            ulong home = Game.CurrentSettlementKey, delve = World.MainQuest.FinalDelveId;
            yield return Ask(Who(new MissingStory(World).WitnessRole), "Who went missing with the last caravan?");
            Assert.That(World.MainQuest.HeardWitness, Is.True);
            yield return TravelTo(delve);

            yield return Brave(Beside(RuntimeDungeonLayoutInfo.ChestWorld, 2.1f), 0.3f, road);
            yield return Tap(Keys.eKey);
            yield return Until(() => Shows("TAKE ALL"), "the chest");
            yield return Click("TAKE ALL");
            yield return Tap(Keys.escapeKey);
            yield return Until(() => Free, "the chest to close");
            yield return Tap(Keys.iKey);
            yield return Until(() => Shows("MAIN HAND"), "the bag");
            yield return Click(Texts("Worn Iron Sword").OrderBy(t => t.text.Length).First()); // its card, not the line that told of it
            Assert.That(Shows("UNEQUIP"), Is.True, "the better blade is in the hand: " + Everything);
            yield return Tap(Keys.escapeKey);
            yield return Until(() => Free, "the bag to close");

            yield return Brave(Beside(RuntimeDungeonLayoutInfo.KeyWorld, 1.3f), 0.3f, road);
            yield return Until(() => World.PlayerInventory.Items.Any(i => i.TemplateId == WorldItemCatalog.TarnishedKeyTemplateId), "the key");
            yield return TravelTo(home);
            yield return WaitForDaylight();
            yield return Ask(Who(NpcRole.Sage), "Will you read this copper inscription?");
            Assert.That(World.MainQuest.Act, Is.EqualTo(3));
        }

        private IEnumerator TheLastPage(string title)
        {
            yield return Until(() => Shows(title), "the closing page");
            string page = Everything;
            yield return Click("CONTINUE");
            yield return Until(() => Free, "the story to let go");
            Note("last page: " + page);
        }

        [UnityTest]
        public IEnumerator ByTheBlade([Values("warrior", "wanderer")] string classId)
        {
            var road = new Tally();
            yield return FromTheFirstMorningToTheSage(classId, road);
            ulong home = Game.CurrentSettlementKey;
            Note($"{classId}, before the Warden: {road}. {Shape()}");
            yield return TravelTo(World.MainQuest.FinalDelveId);

            var way = new Tally();
            yield return Brave(Beside(RuntimeDungeonLayoutInfo.BossDoorWorld, 3.6f), 0.3f, way);
            if (Hero.Vitals.Health.Current < Hero.Vitals.Health.Max || Hero.Vitals.Mana.Current < 20) yield return Sleep(); // before the seal opens
            Note($"{classId}, at the seal: {way}. {Shape()}");
            int gold = World.PlayerGold, spoils = 25 + (World.PlayerXp == 0 && World.PlayerLevel == 1 ? 50 : 0); // and the bounty, if nobody fell before
            var ground = DelveGround.For(Plan.Seed);
            var middle = ground.ToTown(ground.Middle(ground.Last));
            var duel = new Tally();
            yield return WalkTo(Beside(RuntimeDungeonLayoutInfo.BossDoorWorld, 1.8f), 0.3f, () => Threat() != null); // the key turns by itself
            yield return Until(() => Game.DelveDoorOpen, "the seal to open");
            yield return Brave(new Vector3(middle.X, 0f, middle.Z), 1f, duel);
            Note($"{classId}, the Warden: {duel}. {Shape()}");
            Assert.That(World.MainQuest.Act, Is.EqualTo(4));
            Assert.That(World.MainQuest.KeptPact, Is.False);
            Assert.That(duel.Fallen, Is.EqualTo(1));
            Assert.That(duel.Seconds, Is.InRange(30f, 180f));
            Assert.That(World.PlayerGold - gold, Is.EqualTo(spoils));

            yield return TravelTo(home);
            yield return TheLastPage("HOME AGAIN");
            Assert.That(World.MainQuest.ReturnedHome, Is.True);
            Assert.That(World.PlayerGold - gold, Is.EqualTo(spoils + Homecoming.Reward));
            Assert.That(World.MainQuest.NightsOwed, Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator ByTheOath()
        {
            var road = new Tally();
            yield return FromTheFirstMorningToTheSage("diplomat", road);
            ulong home = Game.CurrentSettlementKey;
            yield return Ask(Who(NpcRole.Sage), "I will take the night watch. Teach me the oath.");
            yield return TravelTo(World.MainQuest.FinalDelveId);
            int gold = World.PlayerGold, xp = World.PlayerXp, level = World.PlayerLevel;
            var way = new Tally();
            yield return Brave(Beside(RuntimeDungeonLayoutInfo.BossDoorWorld, 1.8f), 0.3f, way);
            yield return Until(() => Game.DelveDoorOpen, "the seal to hear the oath");
            yield return Frames(90);
            Assert.That(World.MainQuest.KeptPact && World.MainQuest.Act == 4, Is.True);
            Assert.That(ActorView.Shown.Any(v => v.name.Contains("Warden of")), Is.False);
            if (way.Fallen == 0) Assert.That((World.PlayerGold, World.PlayerXp, World.PlayerLevel), Is.EqualTo((gold, xp, level)), "an oath is no kill");

            yield return TravelTo(home);
            yield return TheLastPage("HOME AGAIN");
            Assert.That((World.MainQuest.ReturnedHome, World.MainQuest.NightsOwed), Is.EqualTo((true, Homecoming.Nights)));
            Note($"diplomat, by the oath: {road}; then {way}. {Shape()}");
        }
    }
}
