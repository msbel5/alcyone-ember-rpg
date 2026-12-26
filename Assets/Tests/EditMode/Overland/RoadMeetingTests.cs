#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.Memory;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Simulation.AiDm;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Overland;
using EmberCrpg.Simulation.World;
using NUnit.Framework;
using static EmberCrpg.Tests.EditMode.Presentation.AdventureStage;

namespace EmberCrpg.Tests.EditMode.Overland
{
    /// <summary>FRP-36B, MEET-01 to MEET-05: whoever waits beside a road is a person one can walk up to, and the page, a word and
    /// a typed sentence are one rule. They are not at home meanwhile, and what was done to them comes home with them.</summary>
    public sealed class RoadMeetingTests
    {
        private const int Day = 1440;
        private static readonly string[] People = { RoadEvents.Rider, RoadEvents.Fire, RoadEvents.Trader };

        /// <summary>On the road, with that waiting for an answer.</summary>
        internal static DomainSimulationAdapter At(string kind, out WorldState world)
        {
            var made = new WorldFactory().Create(roomSeed: 7);
            var adapter = new DomainSimulationAdapter(made);
            adapter.SeedWorld("grim", "survival", "crossroads", 7u);
            adapter.AdvanceTick(0);
            world = made;
            world.PlayerGold = 2000;
            world.PlayerInventory.TryAdd(new InventoryItem(world.MintItem(), "rye_bread", "Rye Bread", 9));
            var known = Residents.BodyOf(made.NpcSeeds.First(seed => seed.Role == NpcRole.Sage).Id);
            world.NpcMemory.GetOrCreate(known).RecordEvent(new InteractionEvent(world.Time, "met_player", Player(world).Id, "somebody", string.Empty, 0, default));
            string road;
            if (kind == RoadEvents.Trader)
            {
                // Out of the town a wagon has just left, along with it.
                var wagon = made.Caravans.First(row => row.State.Equals(CaravanState.EnRoute) && HasALongRoad(made, row));
                var line = world.FindTradeRoute(wagon.RouteId);
                Residents.TryTownOf(line.OriginSiteId, out var from);
                Residents.TryTownOf(line.DestinationSiteId, out var to);
                made.Caravans[made.Caravans.IndexOf(wagon)] = new CaravanInstance(wagon.Id, wagon.RouteId, default, 0, 0, CaravanState.EnRoute);
                Enter(adapter, from);
                Assert.That(adapter.TryBeginTravel(to.Value, out _, out road, byLand: true), Is.True, road);
            }
            else if (kind == RoadEvents.Face) ToAHarbour(adapter, made);
            else Assert.That(adapter.TryBeginTravel(adapter.MinutesToPlaces(byLand: true).OrderBy(way => Math.Abs(way.Value - 9 * Day)).First().Key, out _, out road, byLand: true), Is.True, road);
            var outlaw = world.Actors.RecordsByRole(ActorRole.Enemy).First(a => a.IsAlive && !a.Home.Equals(a.DayAnchor) && Residents.SeedOf(made, a.Id)?.Role == NpcRole.Outlaw);
            outlaw.MoveTo(world.Journey.Spot(world.Overland).Moved(9000d, 4000d, world.Overland).Cell);
            (world.Journey.Coming, world.Journey.ComingAt, world.Journey.ComingWho) = (kind, world.Journey.Minutes + 65, 0UL);
            while (adapter.AdvanceTravelStep()) { }
            Assert.That((world.Journey.Status, world.Journey.Waiting), Is.EqualTo((JourneyStatus.Event, kind)));
            return adapter;
        }

        private static bool HasALongRoad(WorldState world, CaravanInstance wagon)
        {
            var line = world.FindTradeRoute(wagon.RouteId);
            if (!Residents.TryTownOf(line.OriginSiteId, out var from) || !Residents.TryTownOf(line.DestinationSiteId, out var to) || !world.Overland.TryGetSettlement(from, out var start)) return false;
            var plan = RoadNetwork.Of(world.Overland).Plan(new WorldSpot(start.TilePosition.X, start.TilePosition.Y), to, 0L, byLand: true);
            return plan.Found && plan.Legs.Count > 2 && plan.Legs[0].Kind == WayKind.Road;
        }

        private static void Enter(DomainSimulationAdapter adapter, SettlementId town)
            => typeof(DomainSimulationAdapter).GetMethod("EnterSettlement", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(adapter, new object[] { town });

        private static void ToAHarbour(DomainSimulationAdapter adapter, WorldState world)
        {
            var net = RoadNetwork.Of(world.Overland);
            foreach (var place in world.Overland.Settlements.OrderBy(place => place.Id.Value))
            {
                var spot = new WorldSpot(place.TilePosition.X, place.TilePosition.Y);
                foreach (ulong to in net.Reach(spot, world.Time.TotalMinutes).Keys.OrderBy(id => id))
                {
                    var plan = net.Plan(spot, new SettlementId(to), world.Time.TotalMinutes);
                    if (!plan.Found || plan.Legs.Count < 2 || plan.Legs[0].Fare == 0 || plan.Legs[0].Wait < 900) continue;
                    Enter(adapter, place.Id);
                    Assert.That(adapter.TryBeginTravel(to, out _, out var road), Is.True, road);
                    return;
                }
            }
            Assert.Fail("no harbour in this world");
        }

        private static void Pass(DomainSimulationAdapter adapter, long minutes)
        {
            for (; minutes > 0; minutes -= 60) adapter.AdvanceTick(adapter.TickIndex + (int)Math.Min(60, minutes));
        }

        private static ActorRecord Whoever(DomainSimulationAdapter adapter, WorldState world) => world.Actors.Get(adapter.ReadRoad().Person);

        private static void Say(DomainSimulationAdapter adapter, ActorRecord who, string choice)
        {
            Assert.That(adapter.GetDialogSource(who.Id), Is.Not.Null, "one can talk to " + who.Name);
            Assert.That(adapter.GetTopics(), Does.Contain("road_" + choice));
            adapter.SelectTopic("road_" + choice);
        }

        // ----- MEET-01

        [Test]
        public void TheOneBesideTheRoad_StandsThere_InTheFlesh([Values(RoadEvents.Rider, RoadEvents.Fire, RoadEvents.Trader)] string kind, [Values] bool load)
        {
            var adapter = At(kind, out var world);
            long clock = world.Time.TotalMinutes;
            int people = world.Actors.Records.Count;
            var who = Whoever(adapter, world);
            Assert.That(adapter.AnswerRoad(RoadEvents.Meet, out bool fight), Is.Not.Null);
            Assert.That((fight, world.Journey.Status, world.Time.TotalMinutes), Is.EqualTo((false, JourneyStatus.Halted, clock)), "to stop costs nothing");
            if (load) adapter = Reload(adapter, out world);
            who = world.Actors.Get(who.Id);
            Assert.That(world.Actors.Records.Count, Is.EqualTo(people), "nobody is there twice");
            Assert.That(adapter.GetSpawnableActors().Select(a => a.Id), Is.EqualTo(new[] { who.Id.Value }), "one sees them and nobody else");
            Assert.That(adapter.WaitsAt.Value.magnitude, Is.InRange(5f, 20f), "a few steps ahead");
            Assert.That(adapter.WouldFight(who.Id), Is.False, "one can talk to them");
            var ground = adapter.Ground;
            var party = world.Journey.Spot(world.Overland);
            var (east, north) = party.To(WorldSpot.At(who.Position), world.Overland);
            var last = ground.At(party);
            for (int step = 1; step <= 12; step++)
            {
                var under = ground.At(party.Moved(east * step / 12d, north * step / 12d, world.Overland));
                Assert.That(under.IsWater, Is.False, "the way to them is dry");
                Assert.That(Math.Abs(under.Height - last.Height), Is.LessThan(1d), "and can be walked");
                last = under;
            }
            // They wait as long as the party does, and nobody finds them at home meanwhile.
            var spot = who.Position;
            Pass(adapter, 200);
            Assert.That(who.Position, Is.EqualTo(spot));
            Assert.That(who.ActionState.CurrentAction, Is.EqualTo(ActorActionType.None));
            Assert.That(adapter.GetDialogSource(who.Id), Is.Not.Null);
            Assert.That(adapter.GetCurrentLine(), Is.EqualTo(adapter.ReadRoad().Says), "they say why they are here, and no model makes it up");
        }

        [Test]
        public void AWound_IsDressedOnce_WhicheverWayOneSaysIt()
        {
            (string Said, int Health, int Reputation, long Minutes, string Row) Go(Func<DomainSimulationAdapter, WorldState, ActorRecord, string> dress)
            {
                var adapter = At(RoadEvents.Rider, out var world);
                var who = Whoever(adapter, world);
                int hurt = who.Vitals.Health.Current, name = world.PlayerReputation;
                Assert.That(hurt, Is.LessThanOrEqualTo(who.Vitals.Health.Max / 2), "the wound is one of the body");
                long before = world.Time.TotalMinutes;
                string said = dress(adapter, world, who);
                long took = world.Time.TotalMinutes - before + world.Journey.Delay;
                int after = who.Vitals.Health.Current, gained = world.PlayerReputation - name;
                // Whatever is said now, the same wound is not treated again.
                if (world.Journey.Status != JourneyStatus.Halted) adapter.HaltJourney();
                Stand(adapter, who.Position.Translate(1, 0));
                adapter.GetDialogSource(who.Id);
                Assert.That(adapter.GetTopics(), Has.None.StartsWith("road_"));
                adapter.SelectTopic("road_dress");
                adapter.AskFreeText("I bandage your wound");
                Assert.That(adapter.GetCurrentLine(), Does.Contain("already tried"));
                Assert.That((who.Vitals.Health.Current, world.PlayerReputation - name), Is.EqualTo((after, gained)));
                Assert.That(world.Journey.Events.Count, Is.EqualTo(1));
                return (said, after - hurt, gained, took, world.Journey.Events[0]);
            }
            var page = Go((adapter, world, who) => adapter.AnswerRoad("dress", out _));
            var spoken = Go((adapter, world, who) => { adapter.AnswerRoad(RoadEvents.Meet, out _); Say(adapter, who, "dress"); return adapter.GetCurrentLine(); });
            var typed = Go((adapter, world, who) => { adapter.AnswerRoad(RoadEvents.Meet, out _); adapter.GetDialogSource(who.Id); adapter.AskFreeText("I bandage your wound"); return adapter.GetCurrentLine(); });
            TestContext.WriteLine(page.ToString());
            Assert.That(page.Minutes, Is.EqualTo(60L), "an hour");
            Assert.That(page.Health > 0, Is.EqualTo(page.Reputation == 1));
            Assert.That(spoken, Is.EqualTo(page));
            Assert.That(typed, Is.EqualTo(page));
        }

        [Test]
        public void EveryWord_IsTheAnswerOfThePage([Values] bool load)
        {
            foreach (var (kind, choice) in new[] { (RoadEvents.Rider, "share"), (RoadEvents.Rider, "pass"), (RoadEvents.Fire, "pay"), (RoadEvents.Fire, "talk"), (RoadEvents.Fire, "fight"), (RoadEvents.Fire, "pass"),
                (RoadEvents.Trader, "news"), (RoadEvents.Trader, "pass"), (RoadEvents.Face, "sit"), (RoadEvents.Face, "captain"), (RoadEvents.Face, "pass") })
            {
                var adapter = At(kind, out var world);
                int gold = world.PlayerGold, name = world.PlayerReputation, meals = JourneyRules.Meals(world);
                string page = adapter.AnswerRoad(choice, out bool fight);
                var expected = (page, world.Journey.Events.Single(), world.PlayerGold - gold, world.PlayerReputation - name, JourneyRules.Meals(world) - meals);
                adapter = At(kind, out world);
                var who = Whoever(adapter, world);
                adapter.AnswerRoad(RoadEvents.Meet, out _);
                if (load) (adapter, who) = (Reload(adapter, out world), world.Actors.Get(who.Id));
                Say(adapter, who, choice);
                Assert.That((adapter.GetCurrentLine(), world.Journey.Events.Single(), world.PlayerGold - gold, world.PlayerReputation - name, JourneyRules.Meals(world) - meals), Is.EqualTo(expected), kind + " " + choice);
                Assert.That(world.Journey.Status, Is.EqualTo(JourneyStatus.Halted), "the party stays until it goes on");
                adapter.EndConversation();
                Assert.That(adapter.IsPursued(out _), Is.EqualTo(fight), kind + " " + choice);
                if (!fight) Assert.That(adapter.TryResumeJourney(out var road), Is.True, road);
            }
        }

        [TestCase(RoadEvents.Rider, "I share my bread with you", "share")]
        [TestCase(RoadEvents.Rider, "I move on", "pass")]
        [TestCase(RoadEvents.Rider, "Would you like some bread?", null)]
        [TestCase(RoadEvents.Fire, "I pay the toll", "pay")]
        [TestCase(RoadEvents.Fire, "I bluff", "talk")]
        [TestCase(RoadEvents.Fire, "Draw!", "fight")]
        [TestCase(RoadEvents.Fire, "I do not pay you a single coin", null)]
        [TestCase(RoadEvents.Fire, "We go round you", "pass")]
        [TestCase(RoadEvents.Face, "I ask you to speak to the captain", "captain")]
        public void ATypedSentence_IsReadAsOneOfTheAnswers(string kind, string sentence, string choice)
        {
            var adapter = At(kind, out _);
            Assert.That(RoadWords.Read(sentence, adapter.ReadRoad()), Is.EqualTo(choice));
        }

        [Test]
        public void WaterHasNobodyToTalkTo()
        {
            var adapter = At(RoadEvents.Water, out var world);
            Assert.That(adapter.ReadRoad().Choices.Select(choice => choice.Id), Has.None.EqualTo(RoadEvents.Meet));
            Assert.That((adapter.ReadRoad().Person.IsEmpty, world.Wayfarers.Count), Is.EqualTo((true, 0)));
        }

        // ----- the one in the harbour

        [Test]
        public void AFaceInTheHarbour_IsThere_AndNotAtHome()
        {
            var adapter = At(RoadEvents.Face, out var world);
            var who = Whoever(adapter, world);
            var home = Residents.SeedOf(world, who.Id).Home;
            adapter.AnswerRoad(RoadEvents.Meet, out _);
            Assert.That(world.OpenLand, Is.Null, "one stands in the harbour town");
            Assert.That(adapter.WaitsAt.Value.magnitude, Is.LessThan(20f));
            Assert.That(adapter.GetSpawnableActors().Count(a => a.Id == who.Id.Value), Is.EqualTo(1));
            ulong harbour = adapter.CurrentSettlementKey;
            Assert.That(home.Value, Is.Not.EqualTo(harbour));
            long sails = world.Journey.SailsAt;
            Say(adapter, who, "sit");
            adapter.EndConversation();
            Pass(adapter, 120);
            Assert.That(adapter.GetSpawnableActors().Any(a => a.Id == who.Id.Value), Is.False, "they have gone on after a while");
            Assert.That(Wayfarers.IsAway(world, who.Id), Is.True, "and are not home yet");
            Assert.That(adapter.TryResumeJourney(out var road), Is.True, road);
            Assert.That((world.Journey.SailsAt, world.Time.TotalMinutes + world.Journey.Now.Wait - world.Journey.Minutes), Is.EqualTo((sails, sails)), "the ship waits for no talk");
        }

        // ----- MEET-02

        [Test]
        public void ATraderOnTheRoad_SellsWhatIsOnTheWagon_AndIsTheSameInTheNextTown()
        {
            var adapter = At(RoadEvents.Trader, out var world);
            var who = Whoever(adapter, world);
            adapter.AnswerRoad(RoadEvents.Meet, out _);
            Assert.That(adapter.GetDialogSource(who.Id), Is.Not.Null);
            Assert.That(adapter.TraderId, Is.EqualTo(who.Id.Value));
            Assert.That(adapter.CanTradeWith(who.Id, out _), Is.False, "not from over there");
            Stand(adapter, who.Position.Translate(1, 1));
            adapter.ChooseTrader(adapter.TraderId);
            var made = world;
            int Stores() => made.Stockpiles.Sum(pile => pile.Entries.Sum(row => row.Value));
            int stores = Stores(), counters = world.Shops.Count, purse = world.PlayerGold;
            var offer = adapter.ReadTradeState();
            Assert.That(offer.MerchantItems.Count, Is.GreaterThan(3));
            var cheap = offer.MerchantItems.Where(row => row.UnitPrice > 0).OrderBy(row => row.UnitPrice).First();
            var bought = adapter.ExecuteTrade(new TradeActionRequest(TradeActionKind.Buy, cheap.TemplateId, cheap.ItemId, 1, cheap.UnitPrice));
            Assert.That(bought.Success, Is.True, bought.Message);
            var wares = world.Shops.Single(shop => shop.Keeper.Equals(who.Id));
            Assert.That((wares.Town, world.Shops.Count), Is.EqualTo((WagonDrivers.Road, counters + 1)));
            Assert.That(world.PlayerGold, Is.EqualTo(purse - cheap.UnitPrice));
            var bread = adapter.ReadTradeState().PlayerItems.First(row => row.TemplateId == "rye_bread");
            int till = wares.Gold;
            var sold = adapter.ExecuteTrade(new TradeActionRequest(TradeActionKind.Sell, "rye_bread", bread.ItemId, 1, bread.UnitPrice));
            Assert.That(sold.Success, Is.True, sold.Message);
            Assert.That((world.PlayerGold, wares.Gold), Is.EqualTo((purse - cheap.UnitPrice + bread.UnitPrice, till - bread.UnitPrice)));
            Assert.That(Stores(), Is.EqualTo(stores), "no store of any town has anything to do with it");
            string before = adapter.ExportStateJson();
            world.PlayerGold = 0;
            Assert.That(adapter.ExecuteTrade(new TradeActionRequest(TradeActionKind.Buy, cheap.TemplateId, 0UL, 1, cheap.UnitPrice)).Success, Is.False);
            world.PlayerGold = purse - cheap.UnitPrice + bread.UnitPrice;
            Assert.That(adapter.ExportStateJson(), Is.EqualTo(before), "a refusal changes nothing");
            Assert.That(world.Journey.Events.Single(), Does.Contain("|traded|"));

            adapter = Reload(adapter, out world);
            made = world;
            wares = world.Shops.Single(shop => shop.Keeper.Equals(who.Id));
            var kept = wares.Stock.Items.Select(item => (item.TemplateId, item.Quantity)).ToList();
            // The road to where the wagon goes, and the days until it has come there.
            var wagon = WagonDrivers.WagonOf(world, who.Id);
            Residents.TryTownOf(world.FindTradeRoute(wagon.RouteId).DestinationSiteId, out var goal);
            Assert.That(wagon.PayloadRemaining, Is.GreaterThan(0), "the load is on the wagon");
            for (int i = 0; i < 40 && !WagonDrivers.WagonOf(world, who.Id).State.Equals(CaravanState.Arrived); i++) Pass(adapter, Day);
            Assert.That(WagonDrivers.WagonOf(world, who.Id).CurrentSiteId, Is.EqualTo(Residents.SiteOf(goal)));
            Enter(adapter, goal);
            who = world.Actors.Get(who.Id);
            Assert.That(adapter.GetSpawnableActors().Count(a => a.Id == who.Id.Value), Is.EqualTo(1), "the same person stands beside the wagon in the town");
            Assert.That(world.Actors.Records.Count(a => a.Name == who.Name), Is.EqualTo(1));
            Assert.That(adapter.GetDialogSource(who.Id), Is.Not.Null);
            Assert.That(adapter.TraderId, Is.EqualTo(who.Id.Value));
            Assert.That(world.NpcMemory.GetOrCreate(who.Id).Remembers(ActorMemoryEventTypes.TradedWith), Is.True);
            Assert.That(world.Shops.Single(shop => shop.Keeper.Equals(who.Id)).Stock.Items.Select(item => (item.TemplateId, item.Quantity)), Is.EqualTo(kept), "with the wares that were left");
        }

        /// <summary>Wagons are met where they are: on the roads their lines run along, without anybody putting them there.</summary>
        [Test]
        public void OnLongRoads_OneMeetsWagons()
        {
            int journeys = 0, met = 0;
            var kinds = new Dictionary<string, int>();
            foreach (uint seed in new[] { 7u, 11u })
            {
                var world = new WorldFactory().Create(roomSeed: 7);
                var adapter = new DomainSimulationAdapter(world);
                adapter.SeedWorld("grim", "survival", "crossroads", seed);
                adapter.AdvanceTick(0);
                world.PlayerGold = 9000;
                for (int trip = 0; trip < 3; trip++)
                {
                    var ways = adapter.MinutesToPlaces(byLand: true).Where(way => way.Value > 8 * Day && way.Value < 22 * Day).OrderBy(way => way.Key).ToList();
                    if (ways.Count == 0 || !adapter.TryBeginTravel(ways[trip * 7 % ways.Count].Key, out _, out _, byLand: true)) break;
                    journeys++;
                    var journey = world.Journey;
                    while (adapter.AdvanceTravelStep() || adapter.PassBy()) { }
                    foreach (var row in journey.Events)
                    {
                        string kind = row.Split('|')[1];
                        kinds[kind] = kinds.TryGetValue(kind, out int count) ? count + 1 : 1;
                        if (kind == RoadEvents.Trader) met++;
                    }
                    adapter.ArriveAtDestination();
                }
            }
            TestContext.WriteLine($"{journeys} journeys: " + string.Join(", ", kinds.Select(row => $"{row.Key} {row.Value}")));
            Assert.That(met, Is.GreaterThan(0));
        }

        // ----- MEET-03

        [Test]
        public void WhoeverIsStruckOnTheRoad_TellsItWhenTheyAreHome_AndNotBefore([Values] bool load)
        {
            var adapter = At(RoadEvents.Rider, out var world);
            var who = Whoever(adapter, world);
            adapter.AnswerRoad(RoadEvents.Meet, out _);
            var victim = who.Id;
            Strike(adapter, who, kill: false);
            Assert.That(who.IsAlive, Is.True);
            Assert.That(world.Journey.Events.Single(), Does.Contain("rider|fight"), "nobody is thanked after that");
            Assert.That(world.PlayerBountyGold, Is.Zero, "no watch hears a cry out here");
            Assert.That(PlayerCrimeRules.TryPending(world, victim, out _), Is.True, "but it is not forgotten");
            var row = Wayfarers.Find(world, victim);
            var spot = who.Position;
            for (float now = 1f; now < 20f; now += 0.5f) adapter.TickHostileAi(now);
            Assert.That(who.Position.ChebyshevDistanceTo(Player(world).Position), Is.GreaterThan(spot.ChebyshevDistanceTo(Player(world).Position) + 10), "they run");
            Assert.That(adapter.TryResumeJourney(out var road), Is.True, road);
            if (load) adapter = Reload(adapter, out world);
            long home = Wayfarers.Find(world, victim).HomeAt, minutes = home - world.Time.TotalMinutes;
            Assert.That(minutes, Is.GreaterThan(Day), "it is a long way");
            var town = Residents.SiteOf(Residents.SeedOf(world, victim).Home);
            Pass(adapter, minutes - 1);
            Assert.That((world.PlayerBountyGold, world.Rumors.Any(rumor => rumor.Text.Contains("watch") && rumor.SiteId.Equals(town))), Is.EqualTo((0, false)), "a minute before, nobody knows");
            Pass(adapter, 120);
            Assert.That(world.PlayerBountyGold, Is.EqualTo(PlayerCrimeRules.AssaultFine), "two hours later the watch does");
            Assert.That(world.Rumors.Where(rumor => rumor.Text.Contains("ran to the watch")).Select(rumor => rumor.SiteId), Is.EqualTo(new[] { town }), "and that town talks of it, and no other");
            Pass(adapter, Day);
            Assert.That(world.PlayerBountyGold, Is.EqualTo(PlayerCrimeRules.AssaultFine), "once");
        }

        /// <summary>“They will hear of this”, says whoever was bound up. They do, once that person is home, and nowhere before.</summary>
        [Test]
        public void WhoeverWasHelpedOnTheRoad_TellsItAtHome()
        {
            var adapter = At(RoadEvents.Rider, out var world);
            world.IsShortAdventure = true; // people tell each other news in the adventure only
            var who = Whoever(adapter, world);
            // A hand that holds: the dice hang on the world's number and nothing else.
            for (int number = 1; number < 40; number++)
            {
                world.RoomSeed = number;
                if (new Simulation.Rng.XorShiftRng(unchecked((uint)number ^ ((uint)who.Id.Value * 2654435761u) ^ ((uint)PlayerAttempt.FirstAid * 2246822519u) ^ ((uint)who.Wounds * 3266489917u))).RollPercent() < 20) break;
            }
            Assert.That(adapter.AnswerRoad("dress", out _), Does.Contain("The bleeding stops."));
            var victim = who.Id;
            bool Heard() => world.NpcMemory.Memories.Any(memory => !memory.ActorId.Equals(victim) && memory.Events.Any(e => e.EventType == "heard_news" && e.SubjectId.Contains("tended my wounds")));
            // The party walks the same road to the same town.
            while (adapter.AdvanceTravelStep() || adapter.PassBy()) Assert.That(Heard(), Is.False, "still on the road");
            adapter.ArriveAtDestination();
            Assert.That(adapter.CurrentSettlementKey, Is.EqualTo(Residents.SeedOf(world, victim).Home.Value));
            if (Wayfarers.Find(world, victim) is { } row) Pass(adapter, Math.Max(0, row.HomeAt - world.Time.TotalMinutes) + 1);
            Assert.That(Wayfarers.IsAway(world, victim), Is.False);
            Pass(adapter, Day);
            Assert.That(Heard(), Is.True, "a day at home, and the neighbours know");
            Assert.That(world.NpcMemory.Memories.Where(memory => !memory.ActorId.Equals(victim)).Select(memory => NpcExchangeService.RecentNews(world, memory.ActorId)).Any(news => news != null && news.Contains("tended my wounds")), Is.True, "and say so when they are asked for news");
        }

        /// <summary>In a harbour there are ears. The cry is heard at once, as in any town.</summary>
        [Test]
        public void InTheHarbour_TheWatchHearsItAtOnce()
        {
            var adapter = At(RoadEvents.Face, out var world);
            var who = Whoever(adapter, world);
            adapter.AnswerRoad(RoadEvents.Meet, out _);
            Strike(adapter, who, kill: false);
            Assert.That(world.PlayerBountyGold, Is.EqualTo(PlayerCrimeRules.AssaultFine));
            Assert.That(world.Journey.Events.Single().Split('|')[2], Is.EqualTo("fight"));
        }

        [Test]
        public void TheDeadTellNothing_AndAFoeIsNoVictim()
        {
            var adapter = At(RoadEvents.Rider, out var world);
            var who = Whoever(adapter, world);
            adapter.AnswerRoad(RoadEvents.Meet, out _);
            Strike(adapter, who, kill: true);
            Assert.That(who.IsAlive, Is.False);
            var fell = who.Position;
            Assert.That(adapter.TryResumeJourney(out var road), Is.True, road);
            Pass(adapter, 20 * Day);
            Assert.That((world.PlayerBountyGold, who.Position, Wayfarers.IsAway(world, who.Id)), Is.EqualTo((0, fell, false)));

            adapter = At(RoadEvents.Fire, out world);
            var foe = Whoever(adapter, world);
            adapter.AnswerRoad(RoadEvents.Meet, out _);
            for (float now = 1f; now < 20f; now += 0.5f) adapter.TickHostileAi(now);
            Assert.That(adapter.IsPursued(out _), Is.False, "who asks for a toll waits for the answer");
            Assert.That(adapter.MakeCamp(out var said), Is.False);
            Assert.That(said, Does.Contain("waiting for an answer"));
            Strike(adapter, foe, kill: false);
            Assert.That(adapter.IsPursued(out _), Is.True, "steel is an answer");
            Assert.That((world.PlayerBountyGold, world.Journey.Events.Single().Split('|')[2]), Is.EqualTo((0, "fight")));
            Assert.That(adapter.TryResumeJourney(out _), Is.False, "nobody walks on in the middle of a fight");
        }

        [Test]
        public void AfterTheToll_ThereIsPeace_AndNoSecondOne()
        {
            var adapter = At(RoadEvents.Fire, out var world);
            var foe = Whoever(adapter, world);
            adapter.AnswerRoad(RoadEvents.Meet, out _);
            int purse = world.PlayerGold;
            Say(adapter, foe, "pay");
            adapter.EndConversation();
            Assert.That(purse - world.PlayerGold, Is.EqualTo(15));
            for (float now = 1f; now < 20f; now += 0.5f) adapter.TickHostileAi(now);
            Assert.That(adapter.IsPursued(out _), Is.False);
            adapter.GetDialogSource(foe.Id);
            Assert.That(adapter.GetTopics(), Is.Empty, "there is nothing more to settle");
            adapter.EndConversation();
            Assert.That(adapter.MakeCamp(out var said), Is.True, said);
            Pass(adapter, 90);
            Assert.That(adapter.GetSpawnableActors(), Is.Empty, "and he has gone");
            Pass(adapter, 40 * Day);
            Assert.That(Wayfarers.IsAway(world, foe.Id), Is.False);
            Assert.That(foe.Position.ChebyshevDistanceTo(world.OpenLand.Value), Is.GreaterThan(1000), "back where he lives");
        }

        [Test]
        public void ADriverStruckDown_LeavesTheWagon_AndItIsLootedOnce([Values] bool kill)
        {
            var adapter = At(RoadEvents.Trader, out var world);
            var who = Whoever(adapter, world);
            adapter.AnswerRoad(RoadEvents.Meet, out _);
            Assert.That(adapter.RoadsideWagons.Single().Driver, Is.EqualTo(who.Id));
            Assert.That(adapter.LootWagon(who.Id), Does.Contain("watching"), "not under the eyes of the driver");
            var wagon = WagonDrivers.WagonOf(world, who.Id);
            int load = wagon.PayloadRemaining;
            string freight = world.FindTradeRoute(wagon.RouteId).ItemTag;
            Strike(adapter, who, kill);
            Assert.That(who.IsAlive, Is.EqualTo(!kill));
            Assert.That(world.Caravans, Has.None.SameAs(wagon), "it never comes to where it was going");
            var wares = world.Shops.Single(shop => shop.Keeper.Equals(who.Id));
            Assert.That(wares.Stock.Items.Where(item => item.TemplateId == freight).Sum(item => item.Quantity), Is.GreaterThanOrEqualTo(load));
            adapter = Reload(adapter, out world);
            wares = world.Shops.Single(shop => shop.Keeper.Equals(who.Id));
            int gold = wares.Gold, purse = world.PlayerGold, all = wares.Stock.Items.Sum(item => item.Quantity) + world.PlayerInventory.Items.Sum(item => item.Quantity);
            Assert.That(gold, Is.GreaterThan(0));
            Assert.That(adapter.RoadsideWagons.Single().Driver, Is.EqualTo(who.Id));
            string said = adapter.LootWagon(who.Id);
            TestContext.WriteLine(said);
            Assert.That((world.PlayerGold - purse, wares.Gold), Is.EqualTo((gold, 0)));
            Assert.That(wares.Stock.Items.Sum(item => item.Quantity) + world.PlayerInventory.Items.Sum(item => item.Quantity), Is.EqualTo(all), "nothing is there twice");
            Assert.That(world.PlayerInventory.Items.Any(item => item.Owner.Equals(who.Id)), Is.True, "and it stays theirs");
            adapter.LootWagon(who.Id);
            Assert.That(world.PlayerGold - purse, Is.EqualTo(gold), "once");
            // LIFE4-01: the line stands still, and then somebody else of that town builds a wagon and drives it.
            Assert.That(world.LostLines.Single().Wagon, Is.EqualTo(wagon.Id.Value));
            var opened = world.FindTradeRoute(new TradeRouteId(WagonDrivers.LineOf(wagon.Id)));
            var pile = world.FindStockpile(opened.OriginSiteId);
            for (int day = 0; day < 25; day++)
            {
                pile.Remove("fuel", pile.Get("fuel"));
                Pass(adapter, Day);
            }
            Assert.That(world.Caravans.Count(other => WagonDrivers.LineOf(other.Id) == opened.Id.Value), Is.Zero, "nobody drives it without a wagon, and there is no wood for one");
            pile.Add("fuel", 6);
            Pass(adapter, 35 * Day);
            var next = world.Caravans.Single(other => WagonDrivers.LineOf(other.Id) == opened.Id.Value);
            Assert.That((next.Id.Equals(wagon.Id), world.LostLines.Count), Is.EqualTo((false, 0)));
            var heir = WagonDrivers.Meet(world, next);
            Assert.That((heir.Id.Equals(who.Id), heir.Name == who.Name, heir.IsAlive), Is.EqualTo((false, false, true)), "another person, with a name of their own");
            Assert.That(world.Shops.Where(shop => shop.Keeper.Equals(who.Id)).Sum(shop => shop.Gold + shop.Stock.Items.Count), Is.Zero, "and nothing of the lost wagon is there again");
            Assert.That(world.PlayerBountyGold > 0, Is.EqualTo(!kill), "a driver who got away has told the watch of the town");
        }

        private static void Stand(DomainSimulationAdapter adapter, GridPosition cell)
        {
            var middle = adapter.BillboardOriginCell();
            adapter.StandAt(cell.X - middle.X, cell.Y - middle.Y);
        }

        // The first blow is refused with a warning, as everywhere.
        private static void Strike(DomainSimulationAdapter adapter, ActorRecord who, bool kill)
        {
            int health = who.Vitals.Health.Current;
            for (int blow = 0; blow < 400 && (kill ? who.IsAlive : who.Vitals.Health.Current == health); blow++)
            {
                Stand(adapter, who.Position.Translate(1, 0));
                adapter.StrikeAimed(who.Id, kill ? 60 : 2);
            }
        }

        // ----- MEET-05

        [Test]
        public void StoppingAndGoingOn_BringsTheSameMatter_WithoutNewDice([ValueSource(nameof(People))] string kind)
        {
            string Row(bool stop)
            {
                var adapter = At(kind, out var world);
                var who = adapter.ReadRoad().Person;
                if (stop)
                    for (int again = 0; again < 3; again++)
                    {
                        adapter.AnswerRoad(RoadEvents.Meet, out _);
                        string open = adapter.ReadRoad().Text;
                        if (again == 1) adapter = Reload(adapter, out world);
                        Assert.That(adapter.TryResumeJourney(out var road), Is.True, road);
                        Assert.That((world.Journey.Status, adapter.ReadRoad().Text, adapter.ReadRoad().Person), Is.EqualTo((JourneyStatus.Event, open, who)), "the same page again");
                    }
                Assert.That(adapter.PassBy(), Is.True);
                return world.Journey.Events.Single() + " " + world.Journey.MinutesLeft + " " + world.PlayerGold;
            }
            Assert.That(Row(true), Is.EqualTo(Row(false)));
        }

        [Test]
        public void ANightBesideTheRider_AndTheMatterIsStillOpen()
        {
            var adapter = At(RoadEvents.Rider, out var world);
            var who = Whoever(adapter, world);
            adapter.AnswerRoad(RoadEvents.Meet, out _);
            Assert.That(adapter.MakeCamp(out var said), Is.True, said);
            adapter.WaitHours(adapter.RestHoursUntilDawn());
            adapter.BreakCamp();
            Assert.That(adapter.GetSpawnableActors().Any(a => a.Id == who.Id.Value), Is.True);
            Assert.That(adapter.TryResumeJourney(out var road), Is.True, road);
            Assert.That((world.Journey.Status, adapter.ReadRoad().Person), Is.EqualTo((JourneyStatus.Event, who.Id)));
            Assert.That(adapter.AnswerRoad("share", out _), Is.Not.Null);
            // The wagon does not wait a night for anybody.
            adapter = At(RoadEvents.Trader, out world);
            who = Whoever(adapter, world);
            adapter.AnswerRoad(RoadEvents.Meet, out _);
            Pass(adapter, Day);
            Assert.That(adapter.GetSpawnableActors(), Is.Empty);
            Assert.That(adapter.TryResumeJourney(out road), Is.True, road);
            Assert.That((world.Journey.Status, world.Journey.Events.Single().Split('|')[2]), Is.EqualTo((JourneyStatus.Underway, "gone")));
        }

        [Test]
        public void WhoeverJoinsTheParty_IsNoLongerOneOfTheRoad()
        {
            var adapter = At(RoadEvents.Rider, out var world);
            var who = Whoever(adapter, world);
            adapter.AnswerRoad(RoadEvents.Meet, out _);
            Stand(adapter, who.Position);
            Assert.That(CompanionService.TryRecruit(world, who.Id, who.Position, out var why), Is.True, why);
            Assert.That((Wayfarers.IsAway(world, who.Id), world.Journey.Waiting, world.Journey.Events.Single().Split('|')[2]), Is.EqualTo((false, (string)null, "joined")));
            adapter = At(RoadEvents.Trader, out world);
            who = Whoever(adapter, world);
            Assert.That(CompanionService.TryRecruit(world, who.Id, who.Position, out why), Is.False);
            Assert.That(why, Does.Contain("wagon"));
        }

        /// <summary>A save from before anybody stood there: it stopped at the page and does not know who it is about.</summary>
        [Test]
        public void AnOlderSave_StoppedAtThePage_GoesOn([ValueSource(nameof(People))] string kind)
        {
            if (kind == RoadEvents.Trader) Assert.Ignore("there were no wagons to meet");
            var adapter = At(kind, out _);
            string json = Regex.Replace(adapter.ExportStateJson(), "\"wayfarers\":\\s*\\[[^\\]]*\\]", "\"wayfarers\":[]");
            json = Regex.Replace(json, "\"waitingWho\":\\s*\\d+", "\"waitingWho\":0");
            var world = new WorldFactory().Create(roomSeed: 7);
            var later = new DomainSimulationAdapter(world);
            later.RestoreStateJson(json);
            later.AdvanceTick(adapter.TickIndex);
            Assert.That(world.Wayfarers, Is.Empty);
            Assert.That(later.ReadRoad().Person.IsEmpty, Is.False);
            Assert.That(later.AnswerRoad(RoadEvents.Meet, out _), Is.Not.Null);
            Assert.That(later.WaitsAt.Value.magnitude, Is.InRange(5f, 20f));
            Assert.That(later.GetSpawnableActors().Select(a => a.Id), Is.EqualTo(new[] { later.ReadRoad().Person.Value }));
        }
    }
}
#endif
