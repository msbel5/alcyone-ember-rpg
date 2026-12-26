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

        private const string Learn = "I will take the night watch. Teach me the oath.", Word = "I swear it. One night of watch", NotYet = "Not yet. I will think about it.";

        private static bool HasKey => World.PlayerInventory.Items.Any(i => i.TemplateId == WorldItemCatalog.TarnishedKeyTemplateId);

        // The witness, the chest, the key past its keepers for whoever wants it, and the sage's reading.
        private IEnumerator FromTheFirstMorningToTheSage(string classId, Tally road, bool withKey = true)
        {
            yield return NewAdventure(7u, "crossroads", classId);
            ulong home = Game.CurrentSettlementKey, delve = World.MainQuest.FinalDelveId;
            yield return Ask(Who(new MissingStory(World).WitnessRole), "Who went missing with the last caravan?");
            Assert.That(World.MainQuest.HeardWitness, Is.True);
            yield return TravelTo(delve);

            yield return Brave(Beside(RuntimeDungeonLayoutInfo.ChestWorld, 2.1f), 0.3f, road);
            yield return Face(RuntimeDungeonLayoutInfo.ChestWorld); // the key means what one looks at
            yield return Frames(4);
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

            if (withKey)
            {
                yield return Brave(Beside(RuntimeDungeonLayoutInfo.KeyWorld, 1.3f), 0.3f, road);
                yield return Until(() => HasKey, "the key");
            }
            yield return TravelTo(home);
            yield return WaitForDaylight();
            yield return Ask(Who(NpcRole.Sage), "Will you read this copper inscription?");
            Assert.That(World.MainQuest.Act, Is.EqualTo(3));
        }

        // Asked, refused, asked again and given, with the mouse or in the player's own words.
        private IEnumerator GiveTheWord(bool typed)
        {
            IEnumerator Say(string words)
            {
                yield return Write(words);
                if (Real) yield return Tap(Keys.enterKey);
                else yield return Click("ASK");
                yield return Frames(5);
                Assert.That(Shows(words), Is.True, "what was typed stands on the page");
            }
            IEnumerator Want(string words, string option)
            {
                yield return typed ? Say(words) : Click(option);
                yield return Frames(5);
            }
            var before = (World.MainQuest.Act, World.PlayerGold, World.PlayerXp, World.MainQuest.Story.Count);
            if (typed)
            {
                yield return TalkTo(Who(NpcRole.Merchant));
                yield return Say("teach me the oath");
                Assert.That(Shows("I never learned those words."), Is.True, Everything);
                yield return Tap(Keys.escapeKey);
                yield return Until(() => Free, "the talk to end");
            }
            yield return TalkTo(Who(NpcRole.Sage));
            yield return Want("tell me about oath", "What does the oath ask of me?");
            Assert.That(Shows("one night of watch for every life that comes back"), Is.True, Everything);
            Assert.That(Shows(Word), Is.False);
            yield return Want("teach me the oath", Learn);
            Assert.That(Shows(Word), Is.True, Everything);
            yield return Want("i do not want to swear", NotYet);
            Assert.That(Shows(Word), Is.False);
            yield return Want("teach me the oath", Learn);
            Assert.That((World.MainQuest.Act, World.PlayerGold, World.PlayerXp, World.MainQuest.Story.Count), Is.EqualTo(before));
            Assert.That(World.MainQuest.OfferedPact, Is.False, "nobody has given a word yet");
            yield return Want("i swear it", Word);
            Assert.That((World.MainQuest.OfferedPact, World.MainQuest.KeptPact), Is.EqualTo((true, false)));
            Assert.That(Shows("You gave your word."), Is.True, Everything);
            yield return Tap(Keys.escapeKey);
            yield return Until(() => Free, "the talk to end");
        }

        private IEnumerator TheLastPage(string title, string fate)
        {
            yield return Until(() => Shows(title), "the closing page");
            string page = Everything;
            Assert.That(page, Does.Contain(fate).And.Not.Contain("Nobody had to die"), "the fate of the Warden, and nothing nobody has seen");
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

            // FIELD-05: what was won is won once, also after a load at the Warden's feet.
            yield return Until(() => Threat() == null, "the end of the fight");
            yield return Tap(Keys.f5Key);
            yield return Frames(10);
            var fallen = Rig;
            yield return Tap(Keys.f9Key);
            yield return Until(() => Rig != fallen && Rig != null, "the load");
            yield return TheWorldStands();
            Assert.That((World.MainQuest.Act, World.PlayerGold - gold), Is.EqualTo((4, spoils)));

            yield return TravelTo(home);
            yield return TheLastPage("HOME AGAIN", "is dead");
            Assert.That(World.MainQuest.ReturnedHome, Is.True);
            Assert.That(World.PlayerGold - gold, Is.EqualTo(spoils + Homecoming.Reward));
            Assert.That(World.MainQuest.NightsOwed, Is.EqualTo(0));
            Assert.That(Game.ConsultFate("What happened last?"), Does.Contain("is dead").And.Contain($"{Homecoming.Reward} gold"), "the Dungeon Master tells the same end");
        }

        [UnityTest]
        public IEnumerator ByTheOath([Values("picked", "typed", "picked with the key")] string how)
        {
            var road = new Tally();
            bool withKey = how.EndsWith("key");
            yield return FromTheFirstMorningToTheSage("diplomat", road, withKey);
            ulong home = Game.CurrentSettlementKey;
            yield return GiveTheWord(typed: how == "typed");
            yield return TravelTo(World.MainQuest.FinalDelveId);
            Assert.That((Game.DelveDoorOpen, World.MainQuest.KeptPact, HasKey), Is.EqualTo((false, false, withKey)));
            int gold = World.PlayerGold, xp = World.PlayerXp, level = World.PlayerLevel;
            var way = new Tally();
            yield return Brave(Beside(RuntimeDungeonLayoutInfo.BossDoorWorld, 1.8f), 0.3f, way);
            yield return Until(() => Game.DelveDoorOpen, "the seal to hear the oath");
            yield return Frames(90);
            Assert.That(World.MainQuest.KeptPact && World.MainQuest.Act == 4, Is.True);
            Assert.That(HasKey, Is.EqualTo(withKey), "an oath turns no key");
            Assert.That(ActorView.Shown.Any(v => v.name.Contains("Warden of")), Is.False);
            if (way.Fallen == 0) Assert.That((World.PlayerGold, World.PlayerXp, World.PlayerLevel), Is.EqualTo((gold, xp, level)), "an oath is no kill");

            yield return TravelTo(home);
            yield return TheLastPage("HOME AGAIN", "laid down its watch");
            Assert.That((World.MainQuest.ReturnedHome, World.MainQuest.NightsOwed), Is.EqualTo((true, Homecoming.Nights)));
            Note($"diplomat, by the oath, {how}: {road}; then {way}. {Shape()}");
            if (how != "typed") yield break;

            // WATCH-05: the lantern of the last page is in the hand, the nights are paid in words, and the main menu brings all of it back.
            Assert.That(World.PlayerInventory.Items.Count(LanternRules.IsLantern), Is.EqualTo(1), "the lantern one was handed is a thing");
            yield return Tap(Keys.lKey);
            yield return Frames(5);
            Assert.That((LanternRules.Burns(World), Rig.GetComponentInChildren<RuntimeLantern>()?.Burns), Is.EqualTo((true, (bool?)true)));
            PlayerRoutes.Picture("oath-lantern");
            yield return WaitForDaylight();
            int purse = World.PlayerGold;
            yield return TalkTo(NightWatch.KeeperOf(World, new SettlementId(home), NightWatch.NextNight(World)).Id);
            yield return Write("pay for 3 night watch");
            yield return Click("ASK");
            yield return Until(() => Shows("for three nights."), "the price of three nights");
            Assert.That(World.PlayerGold, Is.EqualTo(purse), "naming it is not paying it");
            yield return Click("for three nights.");
            yield return Until(() => World.MainQuest.NightsOwed == 0, "the gold to change hands");
            int paid = World.MainQuest.WatchGold;
            Assert.That((World.PlayerGold, World.MainQuest.NightsPaid), Is.EqualTo((purse - paid, 3)));
            yield return Tap(Keys.escapeKey);
            yield return Until(() => Free, "the talk to end");
            yield return Tap(Keys.f5Key);
            yield return Until(() => Shows("Saved"), "the save");
            yield return Tap(Keys.escapeKey);
            yield return Click("Main Menu");
            yield return Until(() => UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "MainMenu" && Shows("Resume"), "the main menu", 1800);
            yield return Click("Resume");
            yield return Until(() => UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "MainMenu", "the way back", 1800);
            yield return TheWorldStands();
            yield return Frames(30);
            Assert.That((World.MainQuest.NightsOwed, World.MainQuest.NightsPaid, World.MainQuest.WatchGold, World.PlayerGold), Is.EqualTo((0, 3, paid, purse - paid)));
            Assert.That((World.PlayerInventory.Items.Count(LanternRules.IsLantern), LanternRules.Burns(World), Rig.GetComponentInChildren<RuntimeLantern>()?.Burns), Is.EqualTo((1, true, (bool?)true)), "one lantern, and it still burns in the hand");
            Note($"three nights paid with {paid} gold, and the main menu brought it back. {Shape()}");
        }
    }
}
