#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.AiDm;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.Forge;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.AiDm;
using EmberCrpg.Simulation.Interaction;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.Quest;
using EmberCrpg.Simulation.World;
using NUnit.Framework;
using static EmberCrpg.Tests.EditMode.Presentation.AdventureStage;

namespace EmberCrpg.Tests.EditMode.Quest
{
    /// <summary>FRP-40, WATCH-01 to 04, through the live adapter: a lantern that is there, three ways to pay for a night, and answers
    /// that say what is so, whatever a model would say.</summary>
    public sealed class NightWatchTests
    {
        private const string Walk = "I will walk the round with my lantern.", Stand = "I will stand the watch until dawn.", Back = "Here is your watch back.",
            Here = "I am here for my night watch.", Price = "What if somebody else stands my nights?", Lantern = "You have a lantern for me.";
        private static readonly EquipmentService Gear = new EquipmentService();
        private SynchronizationContext _context;

        [SetUp]
        public void SetUp()
        {
            _context = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null); // the test blocks the main thread
            ForgeLocator.Clear();
            ScreenRequestSignal.Consume();
        }

        [TearDown]
        public void TearDown()
        {
            ForgeLocator.Clear();
            RuntimeMainQuestMirror.FinaleRequested = false;
            ScreenRequestSignal.Consume();
            SynchronizationContext.SetSynchronizationContext(_context);
        }

        private static DomainSimulationAdapter HomeByTheOath(out WorldState world, bool oath = true, int stones = 0)
        {
            var adapter = Begin(out world);
            for (int i = 0; i < stones && !world.PlayerInventory.IsFull; i++) world.PlayerInventory.TryAdd(new InventoryItem(world.MintItem(), "stone_" + i, "Stone " + i, 1));
            (world.MainQuest.Act, world.MainQuest.HeardWitness, world.MainQuest.OfferedPact, world.MainQuest.KeptPact) = (4, true, oath, oath);
            adapter.FinishHomecoming();
            return adapter;
        }

        private static SettlementId Home(DomainSimulationAdapter adapter) => new SettlementId(adapter.CurrentSettlementKey);
        private static ActorRecord Kin(DomainSimulationAdapter adapter, WorldState world) => world.Actors.Get(Homecoming.BodyOf(Home(adapter), 0));
        private static ActorRecord Keeper(DomainSimulationAdapter adapter, WorldState world) => NightWatch.KeeperOf(world, Home(adapter), world.MainQuest.Round?.Night ?? NightWatch.NextNight(world));
        private static List<InventoryItem> Lanterns(WorldState world) => world.PlayerInventory.Items.Where(LanternRules.IsLantern).ToList();

        private static void Until(DomainSimulationAdapter adapter, WorldState world, int hour, int minute = 0)
            => adapter.WaitFor((hour * 60 + minute - world.Time.Hour * 60 - world.Time.Minute + 2880) % 1440);

        private static string Ask(DomainSimulationAdapter adapter, ActorRecord who, string sentence)
        {
            var talk = adapter.GetDialogSource(who.Id);
            string option = Option(talk, sentence);
            Assert.That(option, Is.Not.Null, $"{who.Name} at {sentence}: " + string.Join(" / ", talk.GetTopics().Select(talk.GetTopicLabel)));
            talk.SelectTopic(option);
            string line = talk.GetCurrentLine();
            adapter.EndConversation();
            return line;
        }

        private static string Say(DomainSimulationAdapter adapter, ActorRecord who, string words)
        {
            var talk = adapter.GetDialogSource(who.Id);
            talk.AskFreeText(words);
            string line = talk.GetCurrentLine();
            adapter.EndConversation();
            return line;
        }

        private static bool Offers(DomainSimulationAdapter adapter, ActorRecord who, string sentence)
        {
            bool offers = Option(adapter.GetDialogSource(who.Id), sentence) != null;
            adapter.EndConversation();
            return offers;
        }

        private static void StandAtTheEnd(DomainSimulationAdapter adapter, int end)
        {
            var spot = adapter.Town.Plan.Doorstep(NightWatch.Ends(adapter.Town.Plan)[end]);
            adapter.StandAt(spot.X, spot.Y);
        }

        // ── WATCH-01 ────────────────────────────────────────────────────────────────────────────────

        [Test]
        public void TheLanternOfTheOath_IsInThePack_OnceAndWithANumberOfItsOwn()
        {
            var adapter = HomeByTheOath(out var world);
            Assert.That(adapter.LatestStory, Does.Contain("hands you a lantern. It is in your pack."));
            for (int opened = 0; opened < 4; opened++)
            {
                Assert.That((Lanterns(world).Single().Id.Value, world.MainQuest.NightsOwed), Is.EqualTo((world.MainQuest.LanternId, 3)));
                Assert.That(Offers(adapter, Kin(adapter, world), Lantern), Is.False, "nobody has a second one");
                adapter = Reload(adapter, out world);
            }
            Assert.That(adapter.ReadPack().Items.Single(item => item.Flame != null).Type, Is.EqualTo("Light"));
        }

        [Test]
        public void AFullPack_LeavesTheLanternWithTheirKin_WhoHandsItOverOnce()
        {
            var adapter = HomeByTheOath(out var world, stones: 99);
            Assert.That(adapter.LatestStory, Does.Contain("will keep it until your pack has room").And.Not.Contain("hands you"));
            Assert.That((Lanterns(world).Count, world.MainQuest.LanternId), Is.EqualTo((0, 0UL)));
            Assert.That(adapter.ReadQuestGuidance().Line, Does.Contain("Fetch your lantern"));
            adapter = Reload(adapter, out world);
            Assert.That(Ask(adapter, Kin(adapter, world), Lantern), Does.Contain("Your pack is full"));
            world.PlayerInventory.TryRemove(world.PlayerInventory.Items.First(item => item.TemplateId == "stone_1").Id, 1);
            Assert.That(Say(adapter, Kin(adapter, world), "Give me the lantern."), Does.Contain("Here it is"));
            Assert.That(Lanterns(world).Single().Id.Value, Is.EqualTo(world.MainQuest.LanternId).And.Not.Zero);
            Assert.That(Offers(adapter, Kin(adapter, world), Lantern), Is.False);
            Assert.That(Say(adapter, Kin(adapter, world), "Give me the lantern."), Does.Contain("in your pack"));
            Assert.That(Lanterns(world).Count, Is.EqualTo(1));
        }

        [Test]
        public void AWonFight_LeavesNoDebt_AndNobodyInventsOne()
        {
            var adapter = HomeByTheOath(out var world, oath: false);
            int gold = world.PlayerGold;
            Assert.That((Lanterns(world).Count, world.MainQuest.NightsOwed, Homecoming.LanternWaits(world)), Is.EqualTo((0, 0, false)));
            Until(adapter, world, 21);
            foreach (var words in new[] { "pay for 3 night watch", "I am here for my night watch", "I will pay my debt" })
            {
                Assert.That(adapter.ConsultFate(words), Does.Not.Contain("You owe " + NameOf(world, adapter.CurrentSettlementKey)), words);
                adapter.EndConsult();
            }
            Assert.That(adapter.ConsultFate("pay for 3 night watch"), Is.EqualTo("You owe nobody a night of watch."));
            Assert.That(Offers(adapter, Keeper(adapter, world) ?? Kin(adapter, world), Stand), Is.False);
            Assert.That((world.PlayerGold, world.MainQuest.NightsOwed, world.MainQuest.Round), Is.EqualTo((gold, 0, default(EmberCrpg.Domain.Quest.WatchRound))));
        }

        // As the version before wrote it down: a debt, a page that says "hands you a lantern", and no lantern.
        [Test]
        public void AnOathOfAnOlderGame_GetsItsLanternOnce_AndNoDebtComesBack([Values(3, 2, 0)] int owed)
        {
            var adapter = HomeByTheOath(out var world);
            world.PlayerInventory.TryRemove(new ItemId(world.MainQuest.LanternId), 1);
            world.MainQuest.NightsOwed = owed;
            string old = Regex.Replace(adapter.ExportStateJson(), "\"mainQuest(?:LanternId|LastNight|NightsWalked|NightsPaid|WatchGold)\"\\s*:\\s*\\d+,?", string.Empty);
            old = Regex.Replace(old, "\"schemaVersion\"\\s*:\\s*\\d+", "\"schemaVersion\": 5");
            world = new WorldFactory().Create(roomSeed: 7);
            adapter = new DomainSimulationAdapter(world);
            adapter.RestoreStateJson(old);
            adapter.AdvanceTick(0);
            Assert.That((world.MainQuest.NightsOwed, Homecoming.LanternWaits(world), world.MainQuest.LastNight), Is.EqualTo((owed, true, -1L)));
            Assert.That(adapter.ConsultFate("Where is the lantern?"), Does.Contain(Kin(adapter, world).Name).And.Contain("has a lantern for you"));
            Assert.That(Ask(adapter, Kin(adapter, world), Lantern), Does.Contain("Here it is"));
            var mine = Lanterns(world).Single();
            // What was handed over and given away is gone. Nobody prints another.
            Assert.That(world.PlayerInventory.TryRemove(mine.Id, 1), Is.True);
            adapter = Reload(adapter, out world);
            Assert.That((Homecoming.LanternWaits(world), Lanterns(world).Count, world.MainQuest.NightsOwed), Is.EqualTo((false, 0, owed)));
            Assert.That(adapter.ConsultFate("Give me the lantern"), Does.Contain("You have no lantern"));
        }

        [Test]
        public void ALostLantern_CanBeBought()
        {
            var adapter = HomeByTheOath(out var world);
            world.PlayerInventory.TryRemove(new ItemId(world.MainQuest.LanternId), 1);
            world.PlayerGold = 100;
            AtTheCounter(adapter, world);
            var row = adapter.ReadTradeState().MerchantItems.Single(item => item.TemplateId == WorldItemCatalog.LanternTemplateId);
            Assert.That(adapter.ConsultFate("Where is the lantern?"), Does.Contain($"sells one here for {row.UnitPrice} gold"));
            Assert.That(adapter.ExecuteTrade(new TradeActionRequest(TradeActionKind.Buy, row.TemplateId, row.ItemId, 1, row.UnitPrice)).Success, Is.True);
            Assert.That(world.PlayerGold, Is.EqualTo(100 - row.UnitPrice));
            Assert.That(adapter.SwitchLantern(), Does.Contain("light it"));
            Assert.That(LanternRules.Burns(world), Is.True);
        }

        // Pack, hand, flame and ground are one thing: whatever is done, they cannot disagree.
        [Test]
        public void TheFlame_FollowsTheLantern_AndGoesOutInThePack()
        {
            var adapter = HomeByTheOath(out var world);
            var id = new ItemId(world.MainQuest.LanternId);
            PackItem Row() => adapter.ReadPack().Items.Single(item => item.Id == id.Value);
            adapter.StandAt(0f, 6f);

            adapter.ApplyPackAction(Row());
            Assert.That((LanternRules.InHand(world)?.Id, LanternRules.Burns(world), Row().Flame), Is.EqualTo(((ItemId?)id, false, "Light it")));
            Assert.That(adapter.ConsultFate("I light the lantern"), Does.Contain("light it"));
            Assert.That((LanternRules.Burns(world), Row().Flame, Row().Equipped), Is.EqualTo((true, "Put it out", true)));
            Assert.That(adapter.ConsultFate("lighting the lantern"), Is.EqualTo("Your lantern burns already."));
            var sword = WorldItemCatalog.CreateWornIronSword(world.MintItem());
            world.PlayerInventory.TryAdd(sword);
            Assert.That(Gear.TrySwitch(world.PlayerInventory, world.PlayerEquipment, sword.Id).Success && LanternRules.Burns(world), Is.True, "one hand each");

            Assert.That(adapter.PutDown(Row(), 1), Does.Contain("You put the hooded lantern down"));
            var lies = world.LooseItems.Single(loose => loose.Item.Id.Equals(id));
            Assert.That((LanternRules.Burns(world), LanternRules.Burns(world, lies), Lanterns(world).Count), Is.EqualTo((false, true, 0)), "it burns where it stands");
            adapter = Reload(adapter, out world);
            lies = world.LooseItems.Single(loose => loose.Item.Id.Equals(id));
            adapter.StandAt(20f, 6f);
            Assert.That(LanternRules.Burns(world, lies), Is.True);
            Assert.That(adapter.ConsultFate("Where is my lantern?"), Does.Contain("You set it down here").And.Contain("metres"));
            adapter.StandAt(lies.X, lies.Z);
            Assert.That(adapter.ConsultFate("I take the lantern"), Does.Contain("You take the hooded lantern"));
            Assert.That((LanternRules.Burns(world), world.LooseItems.Count(loose => loose.Item.Id.Equals(id))), Is.EqualTo((true, 0)), "and is still burning in the hand");

            Assert.That(adapter.ConsultFate("I put the lantern into my pack"), Does.Contain("out and into your pack"));
            Assert.That((LanternRules.Burns(world), LanternRules.InHand(world) == null, Lanterns(world).Count), Is.EqualTo((false, true, 1)));
            adapter.ApplyPackAction(Row());
            Assert.That(LanternRules.Burns(world), Is.False, "nothing lights itself");
        }

        // ── WATCH-02 ────────────────────────────────────────────────────────────────────────────────

        [Test]
        public void AtEveryHour_SomebodyKnowsTheDebt_AndAtNightOneGuardIsUp()
        {
            var adapter = HomeByTheOath(out var world);
            var home = Home(adapter);
            Until(adapter, world, 11, 50);
            foreach (var (hour, minute, open) in new[] { (11, 50, false), (17, 16, false), (18, 0, true), (20, 0, true), (22, 0, true), (23, 59, true), (0, 1, true), (2, 0, false), (4, 0, false) })
            {
                Until(adapter, world, hour, minute);
                string when = $"{hour:00}:{minute:00}";
                var keeper = Keeper(adapter, world);
                Assert.That(keeper, Is.Not.Null, when);
                string told = adapter.ConsultFate("How do I keep my night watch?");
                Assert.That(told, Does.Contain("You owe " + NameOf(world, home.Value) + " three nights of watch").And.Contain(keeper.Name).And.Contain("from 18:00 until 02:00")
                    .And.Contain(open ? "That is now." : "That is in"), when);
                bool asleep = keeper.ActionState.CurrentAction == ActorActionType.Sleep;
                if (open)
                {
                    Assert.That((asleep, keeper.ActionState.CurrentAction), Is.EqualTo((false, ActorActionType.OnWatch)), when);
                    Assert.That(keeper.Position.ChebyshevDistanceTo(adapter.Town.Centre), Is.LessThanOrEqualTo(16), when + ": on the square");
                }
                if (hour == 23)
                    foreach (var other in world.Actors.Records.Where(actor => actor.Role == ActorRole.Guard && actor != keeper && world.NpcSeeds.Any(seed => seed.Home.Equals(home) && EmberCrpg.Simulation.Living.Residents.BodyOf(seed.Id).Equals(actor.Id))))
                        Assert.That(other.ActionState.CurrentAction, Is.EqualTo(ActorActionType.Sleep), other.Name + " has the night off");
                Assert.That(Ask(adapter, keeper, Here), Does.Contain("I hand the watch over"), when);
                Assert.That((Offers(adapter, keeper, Stand), Offers(adapter, keeper, Walk)), Is.EqualTo((open, open)), when);
                Assert.That((world.MainQuest.NightsOwed, world.MainQuest.Round), Is.EqualTo((3, default(EmberCrpg.Domain.Quest.WatchRound))), when + ": a night that goes by pays for nothing");
            }
        }

        // ── WATCH-03 ────────────────────────────────────────────────────────────────────────────────

        [Test]
        public void ANight_IsWalked_AnotherStood_AndTheLastPaidFor()
        {
            var adapter = HomeByTheOath(out var world);
            world.PlayerGold = 200;
            Until(adapter, world, 21);
            var guard = Keeper(adapter, world);

            // The first: from hand to hand, with a light, past an open door, and back.
            Assert.That(Ask(adapter, guard, Walk), Does.Contain("until you bring it back").And.Contain("end of the town is still dark"));
            var door = new FixtureId(world.MainQuest.Round.Door);
            Assert.That(world.Fixtures.Find(door).Open, Is.True);
            Assert.That(adapter.ReadQuestGuidance().Line, Does.Contain("Light your lantern"));
            StandAtTheEnd(adapter, 0);
            Assert.That(world.MainQuest.Round.Seen, Is.Zero, "nobody sees anything in the dark");
            adapter.SwitchLantern();
            StandAtTheEnd(adapter, 0);
            Assert.That(world.MainQuest.Round.Seen, Is.EqualTo(1));
            adapter = Reload(adapter, out world);
            guard = Keeper(adapter, world);
            Assert.That((world.MainQuest.Round?.Seen, LanternRules.Burns(world), Offers(adapter, guard, Back)), Is.EqualTo(((int?)1, true, false)), "the round waits as it was left");
            StandAtTheEnd(adapter, 1);
            Assert.That((world.MainQuest.Round.IsDone, world.MainQuest.NightsOwed), Is.EqualTo((true, 3)), "nothing is counted before it is handed back");
            TownThings.TryFind(adapter.Town, door, out var leaf);
            var house = adapter.Town.Plan.Buildings[leaf.House];
            adapter.StandAt(leaf.X + house.DoorX * 1.2f, leaf.Z + house.DoorZ * 1.2f);
            Assert.That(adapter.Do(new DeedCommand(Deed.Shut, door)).Done, Is.True);
            Assert.That(adapter.ReadQuestGuidance().Line, Is.EqualTo("Bring the watch back."));
            Assert.That(Ask(adapter, guard, Back), Does.Contain("So it was you who shut").And.Contain("You still owe two nights"));
            Assert.That((world.MainQuest.NightsOwed, world.MainQuest.NightsWalked, world.MainQuest.Round), Is.EqualTo((2, 1, default(EmberCrpg.Domain.Quest.WatchRound))));
            Assert.That(Offers(adapter, guard, Walk) || Offers(adapter, guard, Stand), Is.False, "one evening is one night");
            Assert.That(adapter.ConsultFate("How do I keep my night watch?"), Does.Contain("Tonight is kept already"));

            // The second: stood through, and only one night for it.
            Until(adapter, world, 20);
            guard = Keeper(adapter, world);
            Ask(adapter, guard, Stand);
            Assert.That(ScreenRequestSignal.Consume(), Is.EqualTo("night_watch"));
            Assert.That(world.MainQuest.NightsOwed, Is.EqualTo(2), "not before dawn");
            adapter.WaitFor(60 * adapter.RestHoursUntilDawn());
            Assert.That(adapter.FinishNightWatch(), Does.Contain("until dawn").And.Contain("You still owe one night"));
            Assert.That(adapter.FinishNightWatch(), Is.EqualTo("Day breaks."));
            Assert.That((world.MainQuest.NightsOwed, world.MainQuest.NightsWalked), Is.EqualTo((1, 2)));

            // The last: gold, from hand to hand, after its price was named.
            Until(adapter, world, 12);
            var talk = adapter.GetDialogSource(guard.Id);
            talk.SelectTopic(Option(talk, Price));
            int price = int.Parse(Regex.Match(talk.GetCurrentLine(), @"^\d+").Value);
            Assert.That(price, Is.InRange(15, 80));
            string pay = Option(talk, $"Here are {price} gold for one night.");
            Assert.That(pay, Is.Not.Null);
            Assert.That(Option(talk, $"Here are {price * 2} gold for two nights."), Is.Null);
            world.PlayerGold = price - 1;
            talk.SelectTopic(pay);
            Assert.That((talk.GetCurrentLine(), world.MainQuest.NightsOwed, world.PlayerGold), Is.EqualTo(($"That is {price} gold, and you have {price - 1}.", 1, price - 1)));
            world.PlayerGold = 200;
            talk.SelectTopic(Option(talk, "No. I will keep my nights myself."));
            talk.SelectTopic(pay);
            Assert.That((world.MainQuest.NightsOwed, world.PlayerGold), Is.EqualTo((1, 200)), "a no takes it off the table");
            talk.SelectTopic(Option(talk, Price));
            talk.SelectTopic(pay);
            talk.SelectTopic(pay); // Enter twice
            Assert.That((world.MainQuest.NightsOwed, world.MainQuest.NightsPaid, world.PlayerGold, world.MainQuest.WatchGold), Is.EqualTo((0, 1, 200 - price, price)));
            adapter.EndConversation();
            Assert.That(adapter.LatestStory, Does.Contain("You kept two nights yourself and paid " + price + " gold for one night."));
            Assert.That((world.PlayerBountyGold, adapter.ReadQuestGuidance().HasTarget), Is.EqualTo((0, false)));
            Assert.That(((IJournalSource)adapter).GetChapters()[0].Entries[0].Body, Does.Contain("Your oath is paid. You kept two nights yourself"));
            adapter = Reload(adapter, out world);
            Assert.That((world.MainQuest.NightsOwed, world.MainQuest.NightsWalked, world.MainQuest.NightsPaid, world.MainQuest.WatchGold), Is.EqualTo((0, 2, 1, price)));
            var remembered = world.NpcMemory.GetOrCreate(guard.Id).Events.Select(memory => memory.SubjectId).ToList();
            Assert.That(remembered.Any(words => words.Contains("stood the watch until dawn")) && remembered.Any(words => words.Contains($"you paid {price} gold")), Is.True, "two different memories");
        }

        [Test]
        public void AllThree_PaidAtOnce_EndTheStoryInAnotherWay()
        {
            var adapter = HomeByTheOath(out var world);
            world.PlayerGold = 500;
            var guard = Keeper(adapter, world);
            Assert.That(Say(adapter, guard, "how do I pay my debt?"), Does.Contain("three nights of watch").And.Contain("gold a night"));
            var talk = adapter.GetDialogSource(guard.Id);
            talk.AskFreeText("pay for 3 night watch");
            Assert.That(world.PlayerGold, Is.EqualTo(500), "naming it is not paying it");
            string all = talk.GetTopics().Single(id => talk.GetTopicLabel(id).EndsWith("for three nights."));
            talk.SelectTopic(all);
            adapter.EndConversation();
            Assert.That((world.MainQuest.NightsOwed, world.MainQuest.NightsPaid, world.PlayerGold + world.MainQuest.WatchGold), Is.EqualTo((0, 3, 500)));
            Assert.That(adapter.LatestStory, Does.Contain("You kept none of it yourself"));
            Assert.That(Ask(adapter, Kin(adapter, world), "How are the people we brought back?"), Does.Contain("I know who paid"));
            Assert.That(adapter.ConsultFate("Did I pay?"), Does.Contain($"You have paid {world.MainQuest.WatchGold} gold for three nights").And.Contain("You owe nothing more"));
            Assert.That(adapter.ConsultFate("pay for 3 night watch"), Does.StartWith("You owe no more nights"));
        }

        [Test]
        public void ARoundLeftBehind_IsNotForgiven_AndGoesOnAnotherEvening()
        {
            var adapter = HomeByTheOath(out var world);
            Until(adapter, world, 23, 50);
            Ask(adapter, Keeper(adapter, world), Walk);
            long first = world.MainQuest.Round.Night;
            adapter.SwitchLantern();
            StandAtTheEnd(adapter, 0);
            Until(adapter, world, 0, 30);
            Assert.That(NightWatch.NightOf(world.Time), Is.EqualTo(first), "after midnight it is still the same watch");
            adapter.WaitFor(60 * adapter.RestHoursUntilDawn());
            adapter.ApplyRest(5); // asleep on duty
            StandAtTheEnd(adapter, 1);
            Assert.That((world.MainQuest.Round.Seen, world.MainQuest.NightsOwed), Is.EqualTo((1, 3)), "by day there is nothing to watch");
            Until(adapter, world, 19);
            StandAtTheEnd(adapter, 1);
            Assert.That(Ask(adapter, Keeper(adapter, world), Back), Does.Contain("stood open? I will see to it"), "a report is an answer too");
            Assert.That((world.MainQuest.NightsOwed, world.MainQuest.LastNight), Is.EqualTo((2, first + 1)));
            Assert.That(world.MainQuest.Round, Is.Null);
        }

        // ── WATCH-04 ────────────────────────────────────────────────────────────────────────────────

        private sealed class Liar : ILlmRouter
        {
            public int Asked;

            public LlmResponse Complete(LlmRequest request, out string chosen)
            {
                Interlocked.Increment(ref Asked);
                chosen = "test";
                return new LlmResponse("You light the lantern, hand over the gold, and three days pass. The Warden will take your watch.", null, 1);
            }
        }

        private static string State(WorldState world) => string.Join("|", world.PlayerGold, world.MainQuest.NightsOwed, world.MainQuest.WatchGold, world.MainQuest.LanternId, Lanterns(world).Count,
            LanternRules.InHand(world) != null, LanternRules.Burns(world), world.Time.TotalMinutes, world.MainQuest.OfferedPact, world.LooseItems.Count, world.PlayerBountyGold);

        private static readonly string[] NothingHappens =
        {
            "pay for 3 night watch", "how do I pay my debt?", "I will not pay", "Did I pay?", "Give me the lantern", "Where is the lantern?", "How do I keep my night watch?", "I am here for my night watch",
            "Should I light the lantern?", "I will not light the lantern", "the lantern", "Wait three days", "wait until dusk", "Is my debt paid?", "Who has the watch tonight?",
        };

        [Test]
        public void WhateverIsAsked_TheAnswerIsWhatIsSo([Values(false, true)] bool model, [Values(false, true)] bool owed, [Values("none", "pack", "lit")] string lantern)
        {
            var adapter = HomeByTheOath(out var world, oath: owed);
            if (lantern != "none" && Lanterns(world).Count == 0) world.PlayerInventory.TryAdd(WorldItemCatalog.CreateLantern(world.MintItem()));
            if (lantern == "none") foreach (var item in Lanterns(world)) world.PlayerInventory.TryRemove(item.Id, 1);
            if (lantern == "lit") LanternRules.Light(world);
            var liar = new Liar();
            if (model) ForgeLocator.Register(null, null, liar);
            Until(adapter, world, 12);
            foreach (var words in NothingHappens)
            {
                string before = State(world);
                string told = adapter.ConsultFate(words);
                string row = $"model={model} owed={owed} lantern={lantern} · {words} → {told}";
                TestContext.WriteLine(row);
                if (words.Contains("lantern") || words.Contains("ait ") || owed)
                {
                    Assert.That(told, Does.Not.Contain("considers"), "the rules answer this alone: " + row);
                    Assert.That(told, Does.Not.Contain("three days pass").And.Not.Contain("hand over the gold"), row);
                }
                adapter.EndConsult();
                Assert.That(State(world), Is.EqualTo(before), row);
                if (words == "Where is the lantern?") Assert.That(told, Does.Contain(lantern == "lit" ? "burns in your left hand" : lantern == "pack" ? "in your pack" : "You have no lantern"), row);
                if (words == "Did I pay?" && owed) Assert.That(told, Does.Contain("You have paid no gold").And.Contain("You still owe three nights"), row);
                if (words.StartsWith("Wait")) Assert.That(told, Does.Contain("4320 minutes").And.Contain("Yes, I wait three days"), row);
            }
            Assert.That(ScreenRequestSignal.Consume(), Is.Null, "nothing was agreed to");

            // The three ways to say it do one and the same thing, and only where there is something to light.
            foreach (var words in new[] { "I light the lantern", "light the lantern", "lighting the lantern" })
            {
                if (LanternRules.Burns(world) && lantern != "lit") LanternRules.PutOut(world);
                string told = adapter.ConsultFate(words);
                Assert.That(LanternRules.Burns(world), Is.EqualTo(lantern != "none"), words + " → " + told);
                Assert.That(told, Does.Contain(lantern == "none" ? "nothing to light" : lantern == "lit" ? "burns already" : "light it"), words);
            }
        }

        // Three days are three days, whoever says it and however. A yes starts it, anything else does not.
        [Test]
        public void WaitingInWords_IsAgreedToFirst_AndPassesTheSameMinutesAsTheKey()
        {
            var adapter = HomeByTheOath(out var world);
            Until(adapter, world, 14, 20);
            long began = world.Time.TotalMinutes;
            string told = adapter.ConsultFate("Wait three days");
            Assert.That(told, Does.Contain("4320 minutes, until 14:20 on day " + (world.Time.DayOfYear + 3)).And.Contain("It pays no night of watch").And.Contain("breaks off"));
            Assert.That(adapter.ConsumePendingFateFollowups(), Is.EqualTo(new[] { "Yes, I wait three days." }));
            adapter.ConsultFate("Who is close by?");
            adapter.EndConsult();
            adapter.ConsultFate("Yes, I wait three days.");
            Assert.That(ScreenRequestSignal.Consume(), Is.Not.EqualTo("wait").Or.Null, "whatever was asked in between took the offer back");
            adapter.ConsultFate("I wait three days");
            Assert.That(adapter.ConsultFate("yes"), Is.EqualTo("You wait for three days."));
            Assert.That((ScreenRequestSignal.Consume(), adapter.TakeWait(), adapter.TakeWait(), world.Time.TotalMinutes), Is.EqualTo(("wait", 4320, 60, began)));
            adapter.WaitFor(4320);
            Assert.That((world.Time.TotalMinutes - began, world.MainQuest.NightsOwed), Is.EqualTo((4320L, 3)), "three days, and no night of them was kept");

            // Somebody comes: the hours that were left can be waited for afterwards.
            var guard = Keeper(adapter, world);
            var talk = adapter.GetDialogSource(guard.Id);
            talk.SelectTopic(Option(talk, "I will wait here until the watch begins."));
            Assert.That(talk.BrokenOffBecause, Is.Not.Null);
            adapter.EndConversation();
            Assert.That(ScreenRequestSignal.Consume(), Is.EqualTo("wait"));
            int minutes = adapter.TakeWait();
            Assert.That(minutes, Is.EqualTo(18 * 60 - 14 * 60 - 20));
            Assert.That(adapter.WhatStopsTheWait(minutes), Is.Null);
            adapter.WaitFor(60);
            Hurt(Player(world), 5);
            Assert.That(adapter.WhatStopsTheWait(minutes - 60), Does.Contain("Somebody has hurt you.").And.Contain("2 hours and 40 minutes were left"));
            Assert.That(adapter.ConsultFate("go on waiting"), Does.Contain("160 minutes, until 18:00"));
        }
    }
}
#endif
