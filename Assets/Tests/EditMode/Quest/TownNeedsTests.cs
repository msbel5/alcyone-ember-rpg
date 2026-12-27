#if UNITY_EDITOR
using System;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.Quest;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Simulation.AiDm;
using EmberCrpg.Simulation.Interaction;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Quest;
using NUnit.Framework;
using static EmberCrpg.Tests.EditMode.Presentation.AdventureStage;
using static EmberCrpg.Tests.EditMode.Quest.PaidWorkTests;

namespace EmberCrpg.Tests.EditMode.Quest
{
    /// <summary>FRP-47B: work comes from what a town lacks. The store is counted, the wound is in a body and the goat stands somewhere,
    /// and when it is done the world has changed and there is no such work any more.</summary>
    public sealed class TownNeedsTests
    {
        private static NpcSeedRecord Seed(WorldState world, ActorRecord body) => Residents.SeedOf(world, body.Id);
        private static ActorRecord Body(WorldState world, NpcSeedRecord seed) => world.Actors.Get(Residents.BodyOf(seed.Id));
        private static SettlementId Here(DomainSimulationAdapter adapter) => new SettlementId(adapter.CurrentSettlementKey);
        private static EmberCrpg.Domain.Process.StockpileComponent StoreOf(WorldState world, SettlementId town) => world.FindStockpile(Residents.SiteOf(town));

        private static void Give(WorldState world, string kind, int quantity, ActorId owner = default)
            => Assert.That(world.PlayerInventory.TryAdd(new InventoryItem(world.MintItem(), kind, char.ToUpperInvariant(kind[0]) + kind.Substring(1).Replace("_", " "), quantity, EquipmentSlot.None, 0, 0, owner)), Is.True);

        private static int Has(WorldState world, string kind) => world.PlayerInventory.Items.Where(item => item.TemplateId == kind).Sum(item => item.Quantity);

        private static void Empty(WorldState world, SettlementId town, int left)
        {
            var store = StoreOf(world, town);
            store.Remove(TownStore.Grain, store.Get(TownStore.Grain));
            store.Add(TownStore.Grain, left);
        }

        private static void Morrow(DomainSimulationAdapter adapter, int days = 1)
        {
            for (int minute = 0; minute < days * GameTime.MinutesPerDay; minute++) adapter.AdvanceTick(adapter.TickIndex + 1);
        }

        /// <summary>JOB-03 and JOB-04, from the empty store to the market of another town and back, with a save on the way.</summary>
        [Test]
        public void AnEmptyStore_IsFilledFromAnotherTown_AndThenThereIsNoSuchWork()
        {
            var adapter = EmberStoryTests.Large(out var world, 7u);
            var home = Here(adapter);
            Assert.That(TownStore.Lacks(world, home), Is.Zero, "nothing is short, so nobody is sent for grain");
            var keeper = Body(world, TownStore.KeeperOf(world, home));
            Assert.That(PaidWork.Offer(world, Seed(world, keeper), out _)?.Template, Is.Not.EqualTo(WorldQuestTemplate.Stores));

            Empty(world, home, TownStore.Keeps(world, home) - 20);
            string told = Say(adapter, keeper, Work);
            TestContext.WriteLine($"{keeper.Name}, {Seed(world, keeper).Role}: {told}");
            var work = TakeWork(adapter, world, keeper);
            Assert.That((work.Template, work.Quantity), Is.EqualTo((WorldQuestTemplate.Stores, 20)));
            foreach (string part in new[] { "20 measures", work.TargetSettlementName, work.RewardGold + " gold", "day " + work.DeadlineDay, "on the road" }) Assert.That(told, Does.Contain(part));
            Assert.That(world.NpcSeeds.Where(other => other.Home.Equals(home) && TownNeeds.IsAlive(world, other.Id))
                .Count(other => TownNeeds.Of(world, other, out _)?.Template == WorldQuestTemplate.Stores), Is.EqualTo(1), "one need, one person who has it");
            Assert.That(adapter.ReadSideGuidance().Line, Does.Contain(work.TargetSettlementName));

            adapter = Reload(adapter, out world);
            int purse = world.PlayerGold = 200;
            Travel(adapter, world, work.TargetSettlementId.Value);
            var there = Here(adapter);
            Assert.That(TownStore.Spares(world, there), Is.GreaterThanOrEqualTo(20), "what the keeper said is so");
            int stood = StoreOf(world, there).Get(TownStore.Grain);
            AtTheCounter(adapter, world);
            var bought = adapter.ExecuteTrade(new TradeActionRequest(TradeActionKind.Buy, TownStore.Grain, quantity: 20));
            Assert.That(bought.Success, Is.True, bought.Message);
            Assert.That(StoreOf(world, there).Get(TownStore.Grain), Is.EqualTo(stood - 20), "it is taken from their store");
            int cost = purse - world.PlayerGold;
            Assert.That(adapter.ReadSideGuidance().Line, Does.StartWith("Tell " + work.GiverName), "now back with it");
            adapter = Reload(adapter, out world);
            Travel(adapter, world, home.Value);
            work = world.WorldContracts.Single();
            Assert.That(work.State, Is.EqualTo(WorkState.Open), work.Ended);

            keeper = world.Actors.Get(keeper.Id);
            int before = StoreOf(world, home).Get(TownStore.Grain), fares = purse - cost - world.PlayerGold;
            Assert.That(Say(adapter, keeper, "Here are your 20 measures of wheat."), Does.Contain(work.RewardGold + " gold"));
            Assert.That(StoreOf(world, home).Get(TownStore.Grain), Is.EqualTo(before + 20));
            Assert.That(TownNeeds.GrainOfTheParty(world), Is.Zero);
            int earned = world.PlayerGold - purse;
            TestContext.WriteLine($"grain {cost}, fares {fares}, paid {work.RewardGold}, earned {earned} in {work.Days} days");
            Assert.That(earned, Is.GreaterThanOrEqualTo(PaidWork.Price(0, 0, work.Days, 0)), "goods and fares are covered, the rest is for the work");

            var later = Reload(adapter, out var again);
            Assert.That((again.PlayerGold, StoreOf(again, home).Get(TownStore.Grain), again.WorldContracts.Single().State), Is.EqualTo((world.PlayerGold, before + 20, WorkState.Done)), "a load pays nothing twice");
            Empty(again, home, TownStore.Keeps(again, home) + 60);
            Morrow(later);
            Assert.That(PaidWork.Offer(again, Seed(again, again.Actors.Get(keeper.Id)), out _)?.Template, Is.Not.EqualTo(WorldQuestTemplate.Stores), "the store is full, so nobody is sent");
            Assert.That(NpcLocalVoice.Recall(again, keeper.Id), Does.Contain("you brought us grain when the store was empty"));
        }

        [Test]
        public void ATownSellsNoBreadItNeeds_AndGrainThatBelongsToSomebodyElse_IsNotTaken()
        {
            var adapter = EmberStoryTests.Large(out var world, 7u);
            var home = Here(adapter);
            var site = Residents.SiteOf(home);
            int keeps = TownStore.Keeps(world, home);
            Empty(world, home, keeps + 7);
            Assert.That(SettlementTradeService.TownStock(world, site, TownStore.Grain), Is.EqualTo(7));
            Empty(world, home, keeps - 30);
            Assert.That(SettlementTradeService.TownStock(world, site, TownStore.Grain), Is.Zero, "so nobody buys it here and carries it back for a reward");

            var keeper = Body(world, TownStore.KeeperOf(world, home));
            Give(world, TownStore.Grain, 40, owner: Givers(adapter, world).First(other => other != keeper).Id);
            Assert.That(PaidWork.Offer(world, Seed(world, keeper), out _)?.Days, Is.Not.EqualTo(0), "stolen grain does not count");
            Give(world, TownStore.Grain, 15);
            Give(world, TownStore.Grain, 15);
            var offer = PaidWork.Offer(world, Seed(world, keeper), out _);
            Assert.That((offer.Template, offer.Quantity, offer.Days, offer.Fares), Is.EqualTo((WorldQuestTemplate.Stores, 24, 0, 0)), "whoever has it with them is not paid for a journey");
            TestContext.WriteLine(PaidWork.Terms(offer));
            int gold = world.PlayerGold;
            var work = TakeWork(adapter, world, keeper);
            Say(adapter, keeper, "Here are your 24 measures of wheat.");
            Assert.That((TownNeeds.GrainOfTheParty(world), StoreOf(world, home).Get(TownStore.Grain), world.PlayerGold), Is.EqualTo((6, keeps - 6, gold + work.RewardGold)));
        }

        [Test]
        public void WhereNobodyHasAnyToSpare_NobodyIsSentForNothing()
        {
            var adapter = EmberStoryTests.Large(out var world, 7u);
            var home = Here(adapter);
            foreach (var facts in world.TownFacts)
            {
                if (StoreOf(world, facts.Town) == null) continue;
                Empty(world, facts.Town, 3);
                facts.Provision = 30;
            }
            var keeper = Body(world, TownStore.KeeperOf(world, home));
            Assert.That(TownNeeds.Of(world, Seed(world, keeper), out string trouble)?.Template, Is.Not.EqualTo(WorldQuestTemplate.Stores));
            Assert.That(trouble, Does.Contain("nobody within a week of here has any to spare"));
            foreach (var outlaw in world.NpcSeeds.Where(seed => seed.Role == NpcRole.Outlaw)) Hurt(Body(world, outlaw), 0);
            Assert.That(Say(adapter, keeper, Work), Is.EqualTo(trouble), "and with nothing else to do that is what the keeper says");
        }

        /// <summary>How often a town of a large world is really short, and who would know. For the record, and so that it is not never.</summary>
        [Test]
        public void SomeTownsLiveFromHandToMouth()
        {
            foreach (uint seed in new[] { EmberStoryTests.OwnersWorld, 7u, 99u })
            {
                EmberStoryTests.Large(out var world, seed);
                var towns = world.TownFacts.Where(facts => TownStore.Eaters(world, facts.Town) > 0).ToList();
                int poor = towns.Count(facts => TownWorkplaces.GrainAt(world, facts.Town) < TownStore.Keeps(world, facts.Town)), spares = towns.Count(facts => TownStore.Spares(world, facts.Town) >= 24);
                TestContext.WriteLine($"{seed}: {towns.Count} towns, {poor} short of grain on the first day, {spares} with some to spare, provisions {string.Join(" ", towns.GroupBy(facts => facts.Provision / 10 * 10).OrderBy(row => row.Key).Select(row => row.Key + ":" + row.Count()))}");
                Assert.That(spares, Is.GreaterThan(towns.Count / 4));
            }
        }

        // ----- somebody who is hurt

        private static ActorRecord Wounded(DomainSimulationAdapter adapter, WorldState world, int leave)
        {
            var hurt = Resident(adapter, world, NpcRole.Bard);
            hurt.MoveTo(EmberCrpg.Tests.EditMode.Presentation.AdventureStage.Body(adapter, world).Translate(1, 0));
            Hurt(hurt, leave);
            return hurt;
        }

        [TestCase("with a herb")]
        [TestCase("with a spell")]
        [TestCase("with a dressing")]
        [TestCase("by sleep alone")]
        [TestCase("with a little help, and then by sleep")]
        public void AWound_IsPaidFor_WhenThePartyHelpedToCloseIt(string how)
        {
            var adapter = Begin(out var world);
            Walk(adapter, (0f, 0f));
            var hurt = Wounded(adapter, world, 1);
            int most = hurt.Vitals.Health.Max, enough = (most * 2 + 2) / 3;
            Assert.That(Say(adapter, Givers(adapter, world).First(), Work), Does.Contain(hurt.Name + " is hurt"), "the neighbours know");
            Hurt(hurt, how == "with a little help, and then by sleep" ? enough - 9 : enough - 3);
            string told = Say(adapter, hurt, Work);
            TestContext.WriteLine(told);
            Assert.That(told, Does.Contain("tore my side open"));
            var work = TakeWork(adapter, world, hurt);
            Assert.That(Say(adapter, hurt, "What was it that you wanted done?"), Does.Contain("still hurts"));

            if (how is "with a herb" or "with a little help, and then by sleep")
            {
                Give(world, "healing_herb", 1);
                string thanks = Say(adapter, hurt, "Take this healing herb. It will do you good.");
                Assert.That(thanks, Does.Contain("recovers 8 health"));
                Assert.That(world.PlayerInventory.Contains("healing_herb"), Is.False);
            }
            if (how == "with a spell")
            {
                int slot = Enumerable.Range(0, world.PlayerKnownSpellIds.Count).First(i => EmberCrpg.Simulation.Magic.WorldSpellCatalog.Find(world.PlayerKnownSpellIds[i]).DisplayName == "Mending Touch");
                for (int tries = 0; tries < 12 && hurt.Vitals.Health.Current < enough; tries++)
                {
                    hurt.MoveTo(EmberCrpg.Tests.EditMode.Presentation.AdventureStage.Body(adapter, world).Translate(1, 0));
                    TestContext.WriteLine($"{adapter.TryCastSpell(slot, hurt.Id)}: {hurt.Vitals.Health.Current}/{most}, {Player(world).Vitals.Mana.Current} mana");
                    adapter.AdvanceTick(adapter.TickIndex + 30);
                }
            }
            if (how == "with a dressing")
            {
                // One try for one wound, whatever becomes of it. Whoever fails has other ways, and no second throw.
                string said = PlayerActionRules.Resolve(world, PlayerAttempt.FirstAid, hurt, hurt.Position, false, false, out bool held);
                TestContext.WriteLine(said);
                Assert.That(PlayerActionRules.Resolve(world, PlayerAttempt.FirstAid, hurt, hurt.Position, false, false), Does.Contain("already tried").Or.Contain("no wounds"));
                if (!held) { Assert.That((work.Proven, work.State), Is.EqualTo((false, WorkState.Open))); return; }
            }
            if (how.Contains("sleep")) for (int night = 0; night < 4 && TownNeeds.IsHurt(world, Seed(world, hurt).Id); night++) Morrow(adapter);
            PaidWork.Look(world);
            Assert.That(TownNeeds.IsHurt(world, Seed(world, hurt).Id), Is.False);
            int gold = world.PlayerGold;
            if (how == "by sleep alone")
            {
                Assert.That((work.State, work.Ended), Is.EqualTo((WorkState.CalledOff, hurt.Name + " got well without you.")));
                return;
            }
            Assert.That(Say(adapter, hurt, "Your wound is closed. Take care of it."), Does.Contain(work.RewardGold + " gold"));
            Assert.That(world.PlayerGold, Is.EqualTo(gold + work.RewardGold));
            Assert.That(NpcLocalVoice.Recall(world, hurt.Id), Does.Contain("you saw to my wound"));
            Assert.That(TownNeeds.IsInNeed(world, Seed(world, hurt)), Is.False);
        }

        // ----- a goat that did not come home

        private static AmbientCritter GoatOf(DomainSimulationAdapter adapter, WorldState world) => world.Critters.First(animal => animal.Kind == "goat" && animal.SiteId.Equals(Residents.SiteOf(Here(adapter))));

        private static void StandBeside(DomainSimulationAdapter adapter, AmbientCritter goat)
        {
            var middle = adapter.BillboardOriginCell();
            adapter.StandAt(goat.Cell.X - middle.X + 1, goat.Cell.Y - middle.Y);
        }

        private static DeedCommand On(DomainSimulationAdapter adapter, AmbientCritter goat, Deed verb, bool agreed = false) => new DeedCommand(verb, AnimalRules.IdOf(adapter.Town, goat), agreed: agreed);

        // The way back in steps of one metre, as a body walks it.
        private static void WalkHome(DomainSimulationAdapter adapter, WorldState world, AmbientCritter goat, Func<bool> until)
        {
            var middle = adapter.BillboardOriginCell();
            var at = EmberCrpg.Tests.EditMode.Presentation.AdventureStage.Body(adapter, world);
            for (int step = 0; step < 400 && !until(); step++)
            {
                var next = MovementService.RouteToward(at, goat.Home, world.NavView, 0);
                if (!next.Moved) break;
                at = next.Position;
                adapter.StandAt(at.X - middle.X, at.Y - middle.Y);
            }
        }

        [Test]
        public void AGoat_IsMissedAtDusk_LedHome_AndRememberedTheNextDay()
        {
            var adapter = Begin(out var world);
            var goat = GoatOf(adapter, world);
            var farmer = Body(world, Strays.OwnerOf(world, goat));
            var free = adapter.Town.Plan.Free(new GridPosition(4, 4));
            Walk(adapter, (free.X, free.Y));
            Assert.That(Option(adapter.GetDialogSource(farmer.Id), Work), Is.Null, "a farmer with all goats at home has no work to give");
            adapter.EndConversation();
            world.Time = new GameTime(15 * 60);
            Assert.That(Strays.Leave(goat, world.Time), Is.True);
            Assert.That(PaidWork.Offer(world, Seed(world, farmer), out _), Is.Null, "nobody has counted them yet");
            Assert.That(adapter.Do(On(adapter, goat, Deed.Lead)).Text, Is.EqualTo("Get closer first."));
            world.Time = new GameTime(18 * 60);
            Assert.That(Say(adapter, Givers(adapter, world).First(), Work), Does.Contain(farmer.Name + " is missing a goat"));
            TestContext.WriteLine(Say(adapter, farmer, Work));
            var work = TakeWork(adapter, world, farmer);
            Assert.That((work.Template, work.RewardGold, adapter.ReadSideGuidance().Line), Is.EqualTo((WorldQuestTemplate.Stray, 12, $"Somebody saw the goat {Strays.Whereabouts(goat)}. Lead it back to the pasture. Day {work.DeadlineDay} at the latest.")));
            Assert.That(Say(adapter, farmer, "What was it that you wanted done?"), Does.Contain("still out there"));

            adapter = Reload(adapter, out world);
            goat = world.Critters.First(animal => animal.Id == goat.Id);
            Assert.That((goat.StrayedAt, goat.Cell.Equals(goat.Far)), Is.EqualTo((15L * 60L, true)));
            StandBeside(adapter, goat);
            Assert.That(adapter.Do(On(adapter, goat, Deed.Lead)).Reason, Is.EqualTo("strange"), "it does not know the player");
            Give(world, "rye_bread", 2);
            var warned = adapter.Do(On(adapter, goat, Deed.Lead));
            Assert.That((warned.Reason, warned.Text.Contains("rye bread"), Has(world, "rye_bread")), Is.EqualTo(("consent", true, 2)));
            Assert.That(adapter.Do(On(adapter, goat, Deed.Lead, agreed: true)).Done, Is.True);
            Assert.That((goat.Led, Has(world, "rye_bread")), Is.EqualTo((true, 1)));

            int most = 0;
            WalkHome(adapter, world, goat, () => { most = Math.Max(most, goat.StrayedAt == 0L ? 0 : goat.Cell.ChebyshevDistanceTo(EmberCrpg.Tests.EditMode.Presentation.AdventureStage.Body(adapter, world))); return goat.StrayedAt == 0L; });
            Assert.That((goat.StrayedAt, goat.Led, most <= 4), Is.EqualTo((0L, false, true)), $"it came along and is home, never farther than {most} behind");
            work = world.WorldContracts.Single();
            Assert.That(work.Proven, Is.True);
            int gold = world.PlayerGold;
            farmer = world.Actors.Get(farmer.Id);
            Say(adapter, farmer, "Your goat is home again.");
            Assert.That(world.PlayerGold, Is.EqualTo(gold + 12));
            Morrow(adapter);
            Assert.That(NpcLocalVoice.Recall(world, farmer.Id), Does.StartWith("Yesterday you brought my goat home"));
        }

        [Test]
        public void AGoatThatIsLeftBehind_StaysThere_AndOneThatFindsHomeByItself_IsNobodysWork()
        {
            var adapter = Begin(out var world);
            var goat = GoatOf(adapter, world);
            world.Time = new GameTime(15 * 60);
            Strays.Leave(goat, world.Time);
            world.Time = new GameTime(18 * 60);
            var farmer = Body(world, Strays.OwnerOf(world, goat));
            var work = TakeWork(adapter, world, farmer);
            StandBeside(adapter, goat);
            Give(world, "rye_bread", 1);
            adapter.Do(On(adapter, goat, Deed.Lead, agreed: true));
            Assert.That(goat.Led, Is.True);
            var stood = goat.Cell;
            TestContext.WriteLine($"the goat stood {goat.Cell.X - adapter.BillboardOriginCell().X},{goat.Cell.Y - adapter.BillboardOriginCell().Y} from the middle");
            var away = adapter.Town.Plan.Free(new GridPosition(Math.Sign(adapter.BillboardOriginCell().X - goat.Cell.X) * 6, Math.Sign(adapter.BillboardOriginCell().Y - goat.Cell.Y) * 6));
            Walk(adapter, (away.X, away.Y)); // at once, as a journey or a gate does it
            Assert.That((goat.Led, goat.Cell, goat.StrayedAt != 0L), Is.EqualTo((false, stood, true)), "it waits where it was left");

            Morrow(adapter, 6);
            Assert.That(goat.StrayedAt, Is.Zero);
            Assert.That((work.State, work.Told), Is.EqualTo((work.State == WorkState.Late ? WorkState.Late : WorkState.CalledOff, true)));
            TestContext.WriteLine(adapter.WorkInWords(work));
        }

        /// <summary>It happens by itself, not every day, and the same whether anybody waits or sleeps through it.</summary>
        [Test]
        public void NowAndThen_AGoatStrays()
        {
            int days = 0, strays = 0;
            foreach (uint seed in new[] { 7u, 42u, 99u })
            {
                var adapter = Begin(out var world, seed: seed);
                var goats = world.Critters.Where(animal => animal.Kind == "goat").ToList();
                foreach (var goat in goats) Assert.That(goat.Far, Is.Not.EqualTo(default(GridPosition)), "it has somewhere to go");
                for (int day = 0; day < 24; day++)
                {
                    int away = goats.Count(goat => goat.StrayedAt != 0L);
                    Morrow(adapter);
                    strays += Math.Max(0, goats.Count(goat => goat.StrayedAt != 0L) - away);
                    days += goats.Count;
                }
                TestContext.WriteLine($"{seed}: {goats.Count} goats, far {string.Join(" ", goats.Select(goat => goat.Far.ChebyshevDistanceTo(goat.Home)))}, so far {strays} strays in {days} goat days");
            }
            Assert.That(strays, Is.InRange(days / 30, days / 4));
        }
    }
}
#endif
