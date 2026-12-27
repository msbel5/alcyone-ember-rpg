#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Quest;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Quest;
using EmberCrpg.Simulation.World;
using NUnit.Framework;
using static EmberCrpg.Tests.EditMode.Presentation.AdventureStage;

namespace EmberCrpg.Tests.EditMode.Quest
{
    /// <summary>FRP-47: "Do you have work for me?", the way it is asked on the page. The owner was paid for a hunt that was over before it
    /// began (27 December), and Codex suspected that whoever is not in the world counts as dead, and that the work is written down for
    /// somebody else than the one who was asked (28 December). Both were so.</summary>
    public sealed class PaidWorkTests
    {
        internal const string Work = "Do you have work for me?", Back = "I cannot do what I promised you.";

        internal static List<ActorRecord> Givers(DomainSimulationAdapter adapter, WorldState world)
            => world.NpcSeeds.Where(seed => seed.Home.Value == adapter.CurrentSettlementKey && PaidWork.GivesWork(seed.Role))
                .Select(seed => world.Actors.Get(Residents.BodyOf(seed.Id))).Where(body => body.IsAlive).ToList();

        /// <summary>Says these things to somebody, one after the other, and gives back their last answer. What is not on the page fails.</summary>
        internal static string Say(DomainSimulationAdapter adapter, ActorRecord whom, params string[] words)
        {
            var talk = adapter.GetDialogSource(whom.Id);
            foreach (string said in words)
            {
                var option = Option(talk, said);
                Assert.That(option, Is.Not.Null, $"nobody can say “{said}” here. On the page: {string.Join(" | ", talk.GetTopics().Select(talk.GetTopicLabel))}");
                talk.SelectTopic(option);
            }
            string line = talk.GetCurrentLine();
            adapter.EndConversation();
            return line;
        }

        /// <summary>Asks for work and says yes to it.</summary>
        internal static WorldQuestRecord TakeWork(DomainSimulationAdapter adapter, WorldState world, ActorRecord from)
        {
            var offer = PaidWork.Offer(world, Residents.SeedOf(world, from.Id), out string why);
            Assert.That(offer, Is.Not.Null, from.Name + ": " + why);
            string line = Say(adapter, from, Work, PaidWork.Yes(offer));
            Assert.That(line, Does.StartWith("Then it is agreed."));
            return PaidWork.With(world, Residents.SeedOf(world, from.Id).Id);
        }

        // The town with an ossuary full of beasts a day away, which the party has seen and left.
        private static DomainSimulationAdapter BesideADelve(out WorldState world)
        {
            var adapter = Begin(out world);
            ulong home = adapter.CurrentSettlementKey;
            EnterTheDelve(adapter, world);
            Travel(adapter, world, home);
            return adapter;
        }

        private static ActorRecord Mark(WorldState world, WorldQuestRecord hunt) => world.Actors.Get(Residents.BodyOf(hunt.TargetNpcId));
        private static (int Gold, int Xp, int Name) Earned(WorldState world) => (world.PlayerGold, world.PlayerXp, world.PlayerReputation);

        /// <summary>JOB-02. To ask is free, for everybody and as often as one likes. Whoever is asked is the one who gives and pays.</summary>
        [Test]
        public void ToAskIsNotToAgree_AndWhoIsAskedIsWhoGives()
        {
            var adapter = BesideADelve(out var world);
            foreach (var giver in Givers(adapter, world))
            {
                string before = adapter.ExportStateJson();
                var offer = PaidWork.Offer(world, Residents.SeedOf(world, giver.Id), out string why);
                Assert.That(adapter.ExportStateJson(), Is.EqualTo(before), "to think of work changes nothing");
                string told = Say(adapter, giver, Work);
                Assert.That(Say(adapter, giver, Work), Is.EqualTo(told), "asked again it is the same");
                Assert.That(world.WorldContracts, Is.Empty);
                TestContext.WriteLine($"{giver.Name}: {told}");
                if (offer == null) { Assert.That(told, Is.EqualTo(why)); continue; }
                Assert.That(told, Is.EqualTo(PaidWork.Terms(offer)));
                Assert.That((offer.GiverName, offer.GiverSettlementId.Value), Is.EqualTo((giver.Name, adapter.CurrentSettlementKey)));
            }
            var smith = Givers(adapter, world).First();
            int gold = world.PlayerGold, till = world.Shops.Single(shop => shop.Keeper.Equals(smith.Id)).Gold;
            var work = TakeWork(adapter, world, smith);
            Assert.That((work.GiverName, world.PlayerGold, world.Shops.Single(shop => shop.Keeper.Equals(smith.Id)).Gold), Is.EqualTo((smith.Name, gold, till - work.RewardGold)), "the gold is laid aside");
            Assert.That(adapter.WorkInWords(work), Does.Contain(smith.Name).And.Contain(work.RewardGold + " gold"), "the journal names the same person");
            foreach (var other in Givers(adapter, world).Skip(1))
            {
                Assert.That(PaidWork.Conclude(world, work, Residents.SeedOf(world, other.Id), out string line), Is.False);
                Assert.That(line, Does.Contain(smith.Name));
            }
            // Given back it costs nothing, and there is no other try that day.
            Assert.That(Say(adapter, smith, Back), Does.Contain("No harm done"));
            Assert.That((world.PlayerGold, world.Shops.Single(shop => shop.Keeper.Equals(smith.Id)).Gold, work.State), Is.EqualTo((gold, till, WorkState.CalledOff)));
            Assert.That(Say(adapter, smith, Work), Does.Contain("Ask me again tomorrow"));
        }

        /// <summary>JOB-01. Only what the party did after it was agreed is paid, and once.</summary>
        [Test]
        public void AHunt_IsPaidOnce_ForWhatThePartyDid()
        {
            var adapter = BesideADelve(out var world);
            var giver = Givers(adapter, world)[0];
            var hunt = TakeWork(adapter, world, giver);
            Assert.That(Say(adapter, giver, "What was it that you wanted done?"), Does.Contain("still draws breath"));
            var mark = Mark(world, hunt);
            Hurt(mark, 0);
            PaidWork.Felled(world, hunt.TargetNpcId);
            world.Actors.Remove(mark.Id); // and carried away: what was done stays done
            world.Time = world.Time.AddMinutes(20 * GameTime.MinutesPerDay);
            adapter = Reload(adapter, out world);
            hunt = world.WorldContracts.Single();
            giver = world.Actors.Get(giver.Id);

            var before = Earned(world);
            Assert.That(Say(adapter, giver, $"It is done. {hunt.TargetNpcName} is dead."), Does.Contain(hunt.RewardGold + " gold"));
            Assert.That(Earned(world), Is.EqualTo((before.Gold + hunt.RewardGold, before.Xp + 60, before.Name + 1)));
            Assert.That(PaidWork.Conclude(world, hunt, Residents.SeedOf(world, giver.Id), out string again), Is.False);
            Assert.That(again, Does.Contain("paid already"));
            Assert.That(Earned(world), Is.EqualTo((before.Gold + hunt.RewardGold, before.Xp + 60, before.Name + 1)));
        }

        [TestCase("killed by somebody else")]
        [TestCase("not in the world any more")]
        [TestCase("gone and put there anew")]
        [TestCase("the giver is dead")]
        [TestCase("too late")]
        public void WhatThePartyDidNotDo_IsNotPaid_AndNobodyHoldsItAgainstThem(string what)
        {
            var adapter = BesideADelve(out var world);
            var giver = Givers(adapter, world)[0];
            var purse = world.Shops.Single(shop => shop.Keeper.Equals(giver.Id));
            int till = purse.Gold;
            var hunt = TakeWork(adapter, world, giver);
            var mark = Mark(world, hunt);
            var before = Earned(world);
            if (what == "killed by somebody else") Hurt(mark, 0);
            if (what == "the giver is dead") Hurt(giver, 0);
            if (what == "too late") world.Time = world.Time.AddMinutes((hunt.DeadlineDay + 1) * GameTime.MinutesPerDay);
            if (what is "not in the world any more" or "gone and put there anew") world.Actors.Remove(mark.Id);
            PaidWork.Look(world);
            if (what == "gone and put there anew") world.Actors.Add(mark);
            Assert.That(hunt.State, Is.EqualTo(what == "too late" ? WorkState.Late : WorkState.CalledOff));
            Assert.That(purse.Gold, Is.EqualTo(till), "the gold goes back");
            TestContext.WriteLine(adapter.WorkInWords(hunt));
            if (what != "the giver is dead") Assert.That(Say(adapter, giver, Work), Is.Not.Null, "and nothing is in the way of the next piece of work");

            // Whatever happens to that one later, this agreement is over.
            if (mark.IsAlive) Hurt(mark, 0);
            PaidWork.Felled(world, hunt.TargetNpcId);
            Assert.That(PaidWork.Conclude(world, hunt, Residents.SeedOf(world, giver.Id), out _), Is.False);
            Assert.That(Earned(world), Is.EqualTo(before));
            adapter = Reload(adapter, out world);
            Assert.That(world.WorldContracts.Single(row => row.Id.Equals(hunt.Id)).Ended, Is.EqualTo(hunt.Ended));
        }

        /// <summary>JOB-01, both suspicions at once: a hunt for one who lives beside the Warden, whose raising took everybody there away.</summary>
        [Test]
        public void TheWardenRisesAlone_AndWhoLivesBesideIt_IsStillHunted()
        {
            var adapter = EmberStoryTests.Large(out var world);
            ulong last = world.MainQuest.FinalDelveId;
            Travel(adapter, world, last);
            var ground = DelveGround.For(PlanOf(adapter, world).Seed);
            UnityEngine.Vector3 Spot((float X, float Z) spot) => new UnityEngine.Vector3(ground.ToTown(spot).X, 0f, ground.ToTown(spot).Z);
            adapter.EnsureDungeonDwellers(ground.Dwellers().Select(Spot).ToList(), Spot(ground.Warden));
            var warden = world.Actors.Get(Residents.BodyOf(DelveDwellers.At(last, DelveDwellers.WardenSlot)));
            var others = world.NpcSeeds.Where(seed => seed.Home.Value == last && !DelveDwellers.IsWarden(seed.Id)).Select(seed => world.Actors.Get(Residents.BodyOf(seed.Id))).ToList();
            Assert.That(others.Count, Is.GreaterThan(1));
            Hurt(warden, 0);
            Hurt(others[0], 0);
            Hurt(others[1], 3);
            for (ulong piece = 1; piece <= 3; piece++) world.MainQuest.ClaimedDelveIds.Add(piece);
            world.MainQuest.Act = 2;
            Assert.That(adapter.ProofConsultSage(), Does.Contain("It has risen again."));
            Assert.That(world.Actors.Contains(warden.Id), Is.False, "whoever goes in finds it as it was the first time");
            Assert.That(others.All(other => world.Actors.TryGet(other.Id, out var still) && still == other), Is.True, "nobody else is taken away");
            Assert.That((others[0].IsAlive, others[1].Vitals.Health.Current), Is.EqualTo((false, 3)), "the dead stay dead and the wounded wounded, so nothing is won twice");
            adapter.EnsureDungeonDwellers(ground.Dwellers().Select(Spot).ToList(), Spot(ground.Warden));
            Assert.That(world.Actors.Get(warden.Id).IsAlive, Is.True);
        }

        [Test]
        public void AnEmptyDelve_GivesNoHunt_AndNobodyIsSentForTheWarden()
        {
            var adapter = BesideADelve(out var world);
            foreach (var foe in world.Actors.Records.Where(a => a.Role == ActorRole.Enemy).ToList()) Hurt(foe, 0);
            for (int day = 0; day < 6; day++)
            {
                foreach (var giver in Givers(adapter, world)) Assert.That(Say(adapter, giver, Work), Does.StartWith("Nothing today").Or.Contain("is missing a goat. Ask there."), "a goat may well get lost in six days, but there is nobody to hunt");
                world.Time = world.Time.AddMinutes(GameTime.MinutesPerDay);
            }
            Assert.That(world.WorldContracts, Is.Empty);

            var seed = new NpcSeedRecord(DelveDwellers.At(world.MainQuest.FinalDelveId, DelveDwellers.WardenSlot), new SettlementId(world.MainQuest.FinalDelveId), world.NpcSeeds[0].Faction, "Warden of the stones", 980, NpcRole.Outlaw);
            world.NpcSeeds.Add(seed);
            world.Actors.Add(new ActorRecord(Residents.BodyOf(seed.Id), seed.Name, ActorRole.Enemy, ResidentBodies.StatsOf(NpcRole.Outlaw), ResidentBodies.VitalsOf(NpcRole.Outlaw), new GridPosition(1, 1), 40, 30, 3, 4));
            foreach (var giver in Givers(adapter, world)) Assert.That(Say(adapter, giver, Work), Does.StartWith("Nothing today").Or.Contain("is missing a goat. Ask there."), "that is a story of its own");
        }

        /// <summary>JOB-04. The same work is worth more the farther and the more dangerous it is, and what it costs comes back.</summary>
        [Test]
        public void ThePrice_PaysForTheWay_TheDanger_AndTheShip()
        {
            foreach (int days in new[] { 0, 1, 7, 14 })
                for (int danger = 0; danger < 4; danger++)
                {
                    int price = PaidWork.Price(0, 0, days, danger);
                    TestContext.WriteLine($"{days} days, danger {danger}: {price} gold");
                    if (days > 0) Assert.That(price, Is.GreaterThan(PaidWork.Price(0, 0, days - 1, danger)));
                    if (danger > 0) Assert.That(price, Is.GreaterThan(PaidWork.Price(0, 0, days, danger - 1)));
                    Assert.That(PaidWork.Price(30, 14, days, danger), Is.EqualTo(price + 44), "goods and fares are no profit");
                }
            Assert.That((PaidWork.Price(0, 0, 0, 0), PaidWork.Price(0, 0, 7, 3)), Is.EqualTo((12, 64)));
        }

        [Test]
        public void InALargeWorld_AHuntCanBeDoneInTime_AndIsPaidWhatItIsWorth()
        {
            foreach (uint world_ in new[] { EmberStoryTests.OwnersWorld, 7u, 99u })
            {
                var adapter = EmberStoryTests.Large(out var world, world_);
                var minutes = adapter.MinutesToPlaces();
                int seen = 0;
                foreach (var giver in Givers(adapter, world))
                {
                    var work = PaidWork.Offer(world, Residents.SeedOf(world, giver.Id), out string why);
                    if (work == null) { TestContext.WriteLine($"{world_}: {giver.Name}: {why}"); continue; }
                    seen++;
                    int way = work.TargetSettlementId.Value == adapter.CurrentSettlementKey ? 0 : EmberCrpg.Simulation.Overland.RoadNetwork.DaysOf(minutes[work.TargetSettlementId.Value]);
                    Assert.That(way, Is.LessThanOrEqualTo(TownNeeds.FarthestDays), work.Title);
                    Assert.That(PaidWork.Today(world) + 2 * way, Is.LessThan(work.DeadlineDay), work.Title);
                    Assert.That(work.RewardGold, Is.EqualTo(PaidWork.Price(work.Goods, work.Fares, work.Days, work.Danger)));
                    Assert.That(Mark(world, work).IsAlive, Is.True, work.Title);
                    TestContext.WriteLine($"{world_}: {giver.Name}: {PaidWork.Terms(work)}");
                }
                TestContext.WriteLine($"{world_}: {seen} of {Givers(adapter, world).Count} have work");
            }
        }

        [Test]
        public void ATillThatIsEmpty_PromisesNothing()
        {
            var adapter = BesideADelve(out var world);
            var giver = Givers(adapter, world)[0];
            var till = world.Shops.Single(shop => shop.Keeper.Equals(giver.Id));
            var offer = PaidWork.Offer(world, Residents.SeedOf(world, giver.Id), out _);
            till.Gold = offer.RewardGold - 1;
            Assert.That(Say(adapter, giver, Work), Does.Contain("no coin to pay for it"));
            till.Gold = offer.RewardGold;
            TakeWork(adapter, world, giver);
            Assert.That(till.Gold, Is.Zero);
        }

        /// <summary>The page, the keyboard and the microphone say the same: words that are a choice of the page are that choice.</summary>
        [Test]
        public void TypedWords_AgreeToTheSameTerms()
        {
            var adapter = BesideADelve(out var world);
            var giver = Givers(adapter, world)[0];
            var talk = adapter.GetDialogSource(giver.Id);
            talk.AskFreeText("do you have work for me");
            var offer = PaidWork.Offer(world, Residents.SeedOf(world, giver.Id), out _);
            Assert.That(talk.GetCurrentLine(), Is.EqualTo(PaidWork.Terms(offer)));
            talk.AskFreeText("How is the weather?");
            Assert.That(world.WorldContracts, Is.Empty, "other words agree to nothing");
            talk.AskFreeText(PaidWork.Yes(offer).ToLowerInvariant());
            Assert.That(talk.GetCurrentLine(), Does.StartWith("Then it is agreed."));
            Assert.That(world.WorldContracts.Single().GiverName, Is.EqualTo(giver.Name));
            adapter.EndConversation();
        }
    }
}
#endif
