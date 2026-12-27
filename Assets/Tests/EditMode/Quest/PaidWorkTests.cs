#if UNITY_EDITOR
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Quest;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Quest;
using NUnit.Framework;
using static EmberCrpg.Tests.EditMode.Presentation.AdventureStage;

namespace EmberCrpg.Tests.EditMode.Quest
{
    /// <summary>"Do you have work for me?", the way it is asked on the page. The owner asked twice, was paid for a hunt that was
    /// over before it began, and could go on like that for ever (27 December).</summary>
    public sealed class PaidWorkTests
    {
        private const string Work = "Do you have work for me?";

        private static System.Collections.Generic.List<ActorRecord> Givers(DomainSimulationAdapter adapter, WorldState world, ulong place = 0UL)
            => world.NpcSeeds.Where(seed => seed.Home.Value == (place == 0UL ? adapter.CurrentSettlementKey : place) && WorldQuestGenerator.GivesWork(seed.Role))
                .Select(seed => world.Actors.Get(Residents.BodyOf(seed.Id))).Where(body => body.IsAlive).ToList();

        private static string Ask(DomainSimulationAdapter adapter, ActorRecord whom)
        {
            var talk = adapter.GetDialogSource(whom.Id);
            talk.SelectTopic(Option(talk, Work));
            string line = talk.GetCurrentLine();
            adapter.EndConversation();
            return line;
        }

        [Test]
        public void AnEmptyDelve_GivesNoHunt_AndAskingIsNoWork()
        {
            var adapter = Begin(out var world);
            ulong home = adapter.CurrentSettlementKey;
            EnterTheDelve(adapter, world);
            var dead = world.Actors.Records.Where(a => a.Role == ActorRole.Enemy).ToList();
            Assert.That(dead.Count, Is.GreaterThan(1));
            foreach (var foe in dead) Hurt(foe, 0);
            Travel(adapter, world, home);
            world.PlayerInventory.TryRemoveStackable("bread", 99);
            world.PlayerInventory.TryRemoveStackable("ale", 99);

            int gold = world.PlayerGold;
            for (int day = 0; day < 6; day++)
            {
                foreach (var giver in Givers(adapter, world))
                    for (int again = 0; again < 3; again++) TestContext.WriteLine($"day {day}, {giver.Name}: {Ask(adapter, giver)}");
                world.Time = world.Time.AddMinutes(GameTime.MinutesPerDay);
            }
            Assert.That(world.WorldContracts.Count, Is.GreaterThan(0), "there is work");
            Assert.That(world.WorldContracts.Where(work => work.Template == WorldQuestTemplate.Kill).Select(work => work.TargetNpcName), Is.Empty, "nobody is left to hunt");
            Assert.That(world.WorldContracts.Select(work => work.Template).Distinct(), Is.EqualTo(new[] { WorldQuestTemplate.Fetch }), "nor anybody in the delve to bring ale to");
            Assert.That(world.WorldContracts.Any(work => work.Completed), Is.False, "nothing was done");
            Assert.That(world.PlayerGold, Is.EqualTo(gold));
        }

        [Test]
        public void AHunt_IsPaidOnce_AndTheSamePersonHasNoMoreThatDay()
        {
            var adapter = Begin(out var world);
            ulong home = adapter.CurrentSettlementKey;
            EnterTheDelve(adapter, world);
            Travel(adapter, world, home);
            var hunt = adapter.AcceptGeneratedQuest(3UL, WorldQuestTemplate.Kill);
            Assert.That(hunt, Is.Not.Null, "they are alive, and a day away");
            var givers = Givers(adapter, world);
            Assert.That(Ask(adapter, givers[0]), Does.Contain("still draws breath"));
            Hurt(world.Actors.Get(Residents.BodyOf(hunt.TargetNpcId)), 0);

            int gold = world.PlayerGold;
            Assert.That(Ask(adapter, givers[0]), Does.Contain("Contract complete").And.Contain(hunt.Title));
            Assert.That(world.PlayerGold, Is.EqualTo(gold + hunt.RewardGold));
            Assert.That(Ask(adapter, givers[0]), Does.StartWith("There is work.").Or.StartWith("Nothing today"));
            Assert.That(world.WorldContracts.Count(work => !work.Completed && work.TargetNpcId.Equals(hunt.TargetNpcId) && work.Template == WorldQuestTemplate.Kill), Is.Zero, "not the same one again");
            Assert.That(world.PlayerGold, Is.EqualTo(gold + hunt.RewardGold), "paid once");
        }

        [Test]
        public void BreadCarriedBackAndForth_IsNoMint()
        {
            var adapter = Begin(out var world);
            var giver = Givers(adapter, world)[0];
            int paid = 0, asked = 0;
            for (; asked < 40; asked++)
            {
                int gold = world.PlayerGold;
                foreach (string cargo in new[] { "ale", "bread" })
                    if (!world.PlayerInventory.Contains(cargo)) world.PlayerInventory.TryAdd(new EmberCrpg.Domain.Inventory.InventoryItem(world.MintItem(), cargo, cargo, 1));
                Ask(adapter, giver);
                if (world.PlayerGold > gold) paid++;
            }
            Assert.That(paid, Is.LessThanOrEqualTo(1), "one piece of work a day from one person");
        }

        [Test]
        public void WhatIsOfferedInALargeWorld_CanBeDoneInTime()
        {
            var adapter = EmberStoryTests.Large(out var world);
            var minutes = adapter.MinutesToPlaces();
            int today = (int)(world.Time.TotalMinutes / GameTime.MinutesPerDay) + 1;
            foreach (int week in new[] { 3, 5, 7, 10, 14 })
                TestContext.WriteLine($"{minutes.Values.Count(way => EmberCrpg.Simulation.Overland.RoadNetwork.DaysOf(way) <= week)} places within {week} days");
            var seen = new System.Collections.Generic.HashSet<WorldQuestTemplate>();
            for (ulong seed = 1; seed <= 60; seed++)
            {
                var work = adapter.AcceptGeneratedQuest(seed);
                Assert.That(work, Is.Not.Null);
                seen.Add(work.Template);
                int way = work.TargetSettlementId.Value == adapter.CurrentSettlementKey ? 0 : EmberCrpg.Simulation.Overland.RoadNetwork.DaysOf(minutes[work.TargetSettlementId.Value]);
                Assert.That(today + way * (work.Template == WorldQuestTemplate.Kill ? 2 : 1), Is.LessThan(work.DeadlineDay), $"{work.Title}: {way} days to {work.TargetSettlementName}, by day {work.DeadlineDay}");
                if (work.Template != WorldQuestTemplate.Kill) Assert.That(Givers(adapter, world, work.TargetSettlementId.Value), Is.Not.Empty, work.Title + ": nobody there who could pay");
                if (work.Template == WorldQuestTemplate.Kill) Assert.That(world.Actors.Get(Residents.BodyOf(work.TargetNpcId)).IsAlive, Is.True, work.Title);
            }
            TestContext.WriteLine(string.Join(", ", seen));
        }
    }
}
#endif
