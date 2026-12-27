#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.Forge;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.World;
using EmberCrpg.Simulation.WorldDirector;
using EmberCrpg.Tests.EditMode.Quest;
using NUnit.Framework;
using static EmberCrpg.Tests.EditMode.Presentation.AdventureStage;

namespace EmberCrpg.Tests.EditMode.Save
{
    /// <summary>FRP-20 SAVE-01 and SAVE-03: a load loses nothing, and whoever opens the save, hot or cold, lives the same days.</summary>
    public sealed class SameFutureTests
    {
        [SetUp]
        public void SetUp()
        {
            ForgeLocator.Clear();
            ScreenRequestSignal.Consume();
        }

        [TearDown]
        public void TearDown()
        {
            PlayerPortraitHandoff.Restore(null);
            RuntimeMainQuestMirror.FinaleRequested = false;
            ScreenRequestSignal.Consume();
        }

        [Test]
        public void EveryPartOfTheAdventure_HasOneFuture()
        {
            var adapter = Check(Begin(out var world), "first morning");

            adapter = StoryJourneyTests.ReadTheCopper(adapter, out world);
            adapter = Check(adapter, "the copper is read");

            StoryJourneyTests.FellTheWarden(adapter, world);
            adapter = Check(adapter, "the Warden is dead");
        }

        [Test]
        public void AFightAFriendAndACrime_HaveOneFuture()
        {
            var adapter = Begin(out var world);
            var friend = Resident(adapter, world, NpcRole.Guard);
            Walk(adapter, (0f, 0f));
            friend.MoveTo(Body(adapter, world).Translate(1, 0));
            Assert.That(CompanionService.TryRecruit(world, friend.Id, Body(adapter, world), out var why), Is.True, why);
            var baker = Resident(adapter, world, NpcRole.Bard);
            baker.MoveTo(Body(adapter, world).Translate(0, 1));
            for (int i = 0; i < 12 && world.PlayerBountyGold == 0; i++) adapter.StrikeAimed(baker.Id, 10);
            adapter = Check(adapter, "wanted in town, with a friend");

            EnterTheDelve(adapter, world);
            var foe = Dweller(adapter, world);
            foe.MoveTo(Body(adapter, world).Translate(1, 0));
            Hurt(Player(world), 20);
            for (int i = 0; i < 3; i++) adapter.StrikeAimed(foe.Id, 10);
            adapter.TryCastSpell(0);
            Check(adapter, "in the middle of a fight");
        }

        [Test]
        public void ALargeWorld_HasOneFuture_AndAnOlderSaveOfIt_KeepsWhatWasEarned()
        {
            var world = new WorldFactory().Create(roomSeed: 7);
            var adapter = new DomainSimulationAdapter(world);
            adapter.SeedWorld("grim", "survival", "crossroads", 7u);
            adapter.AdvanceTick(0);
            adapter = Check(adapter, "large world", 180);

            // The same world as the committed version 2 wrote it: one delve looted, the watch's door opened at home.
            ulong looted = world.Overland.Settlements.First(s => s.Kind == EmberCrpg.Domain.Overland.SettlementKind.Dungeon).Id.Value;
            world.MainQuest.ClaimedDelveIds.Add(looted);
            world.MainQuest.Act = 2;
            world.GuardDoorAccessGranted = true;
            world.PlayerGold = 777;
            string old = Regex.Replace(adapter.ExportStateJson(), "\"schemaVersion\": \\d+", "\"schemaVersion\": 2");
            foreach (var field in new[] { "delveSites", "isShortAdventure", "mainQuestHeardWitness", "mainQuestKeptPact", "mainQuestNightsOwed",
                "mainQuestOfferedPact", "mainQuestReason", "mainQuestReturnedHome", "mainQuestStory", "mainQuestUnlockedDoor", "mainQuestWatchPassages", "playerProfile" })
            {
                // A row of the top level: from its name to the next name at the same depth.
                string without = Regex.Replace(old, "(?ms)^    \"" + field + "\":.*?(?=^    \"|^})", "");
                Assert.That(without.Length, Is.LessThan(old.Length), field);
                old = without;
            }
            var laterWorld = new WorldFactory().Create(roomSeed: 7);
            var later = new DomainSimulationAdapter(laterWorld);
            later.RestoreStateJson(old);
            later.AdvanceTick(0);
            Assert.That(laterWorld.IsShortAdventure, Is.False, "a save without the flag is a large world");
            Assert.That((laterWorld.PlayerGold, laterWorld.MainQuest.Act, laterWorld.Overland.Settlements.Count),
                Is.EqualTo((777, 2, world.Overland.Settlements.Count)));
            Assert.That(laterWorld.DelveSites.Single(d => d.SettlementId == looted).SwordTaken, Is.True, "the looted chest stays empty");
            Assert.That(laterWorld.GuardDoorAccessGranted, Is.False);
            Assert.That(laterWorld.MainQuest.WatchPassages, Is.EqualTo(new[] { later.CurrentSettlementKey }), "the watch keeps its word at home only");
            Pass(later, 60);
            Assert.That(later.ExportStateJson(), Does.Contain("\"schemaVersion\": 6"));
        }

        /// <summary>FRP-46, SAFE-04: two games of one seed and one character, whose maps are not alike. Neither leaves anything to the other.</summary>
        [TestCase("other rules for its map")]
        [TestCase("a delve somewhere else")]
        [TestCase("a family that has moved since")]
        public void AGameOpenedOverAnother_IsTheSame_AsOpenedByItself(string differsIn)
        {
            var adapter = EmberStoryTests.Large(out var world);
            string one = adapter.ExportStateJson(), other;
            if (differsIn == "a family that has moved since")
            {
                var town = world.Overland.Settlements.First(place => place.Id.Value == adapter.CurrentSettlementKey);
                var plan = TownPlan.Of(world.Overland, town.Id);
                int home = plan.Homes().First();
                var there = world.Overland.Settlements.First(place => !place.Id.Equals(town.Id) && world.Overland.FactsOf(place.Id) != null);
                world.FamilyMoves.Add(new FamilyMove { From = town.Id.Value, FromHouse = plan.Buildings[home].Address, To = there.Id.Value, ToHouse = TownPlan.Of(world.Overland, there.Id).Buildings[0].Address, People = 2 });
                FamilyStores.MoveIn(world);
                other = adapter.ExportStateJson();
            }
            else other = differsIn == "other rules for its map" ? Regex.Replace(one, "\"overlandRules\": 3", "\"overlandRules\": 2")
                : Regex.Replace(one, "(\"mainQuestDelves\": \\[\\s*\\{.*?\"[xX]\": )(\\d+)", row => row.Groups[1].Value + (int.Parse(row.Groups[2].Value) + 1), RegexOptions.Singleline);
            Assert.That(other, Is.Not.EqualTo(one));

            string Look(DomainSimulationAdapter game, WorldState of) => of.Overland.Rules + " " + string.Join(" ", of.Overland.Settlements.Select(place => $"{place.Id.Value}@{place.TilePosition.X},{place.TilePosition.Y}"))
                + " " + string.Join(" ", Enumerable.Range(0, PlanOf(game, of).Buildings.Count).Select(house => PlanOf(game, of).UseOf(house)));
            (string Look, string Save) Cold(string save)
            {
                var fresh = new WorldFactory().Create(roomSeed: 7);
                var opened = new DomainSimulationAdapter(fresh);
                opened.RestoreStateJson(save);
                return (Look(opened, fresh), opened.ExportStateJson());
            }
            Assert.That(Cold(other).Look, Is.Not.EqualTo(Cold(one).Look), "the two are different places");
            var watch = System.Diagnostics.Stopwatch.StartNew();
            foreach (string save in new[] { one, other, one, other })
            {
                var alone = Cold(save);
                adapter.RestoreStateJson(save);
                Assert.That(Look(adapter, world), Is.EqualTo(alone.Look));
                AssertSame(alone.Save, adapter.ExportStateJson(), "opened over the other");
            }
            TestContext.WriteLine($"eight openings in {watch.ElapsedMilliseconds} ms");
        }

        // An autosave is written while the game goes on, so what was taken down may share nothing with the living world.
        [Test]
        public void WhatWasTakenDown_StaysAsItWas_WhileTheWorldLivesOn()
        {
            var world = new WorldFactory().Create(roomSeed: 7);
            var adapter = new DomainSimulationAdapter(world);
            adapter.SeedWorld("grim", "survival", "crossroads", 7u);
            Pass(adapter, 300);
            string now = adapter.ExportStateJson();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var later = adapter.CaptureState();
            double took = watch.Elapsed.TotalMilliseconds;
            Pass(adapter, 2 * 1440);
            Assert.That(adapter.ExportStateJson(), Is.Not.EqualTo(now));
            AssertSame(now, later(), "two days later");
            TestContext.WriteLine($"{now.Length / 1024} KB taken down in {took:0} ms");
        }

        // Lossless at once; the same after a night and a day; and the same again when the night is slept off with a save in it.
        private static DomainSimulationAdapter Check(DomainSimulationAdapter adapter, string when, int minutes = 26 * 60)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            string save = adapter.ExportStateJson();
            var cold = Reload(adapter, out _);
            AssertSame(save, cold.ExportStateJson(), when + ", opened cold");
            adapter.RestoreStateJson(save);
            adapter.AdvanceTick(adapter.TickIndex);
            AssertSame(save, adapter.ExportStateJson(), when + ", opened hot");

            Pass(adapter, minutes);
            Pass(cold, minutes / 2);
            cold = Reload(cold, out _);
            Pass(cold, minutes - minutes / 2);
            string hotDay = adapter.ExportStateJson();
            AssertSame(hotDay, cold.ExportStateJson(), when + ", " + minutes + " minutes later");
            adapter.RestoreStateJson(save);
            adapter.AdvanceTick(adapter.TickIndex);
            TestContext.WriteLine($"{when}: {save.Length / 1024} KB, {minutes} minutes lived twice in {watch.Elapsed.TotalSeconds:0.0} s");
            return adapter;
        }

        private static void Pass(DomainSimulationAdapter adapter, int minutes)
        {
            for (int i = 0; i < minutes; i++) adapter.AdvanceTick(adapter.TickIndex + 1);
        }

        private static void AssertSame(string expected, string actual, string when)
        {
            if (string.Equals(expected, actual, StringComparison.Ordinal)) return;
            string[] a = expected.Split('\n'), b = actual.Split('\n');
            var rows = new List<string> { when + ": " + a.Length + " rows against " + b.Length };
            string part = "";
            for (int i = 0; i < Math.Min(a.Length, b.Length) && rows.Count < 14; i++)
            {
                if (a[i].StartsWith("    \"")) part = a[i].Trim();
                if (a[i] != b[i]) rows.Add($"{part} row {i}: {a[i].Trim()} | {b[i].Trim()}");
            }
            Assert.Fail(string.Join("\n", rows));
        }
    }
}
#endif
