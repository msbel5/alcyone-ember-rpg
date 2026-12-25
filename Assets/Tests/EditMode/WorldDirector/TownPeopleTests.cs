#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.World;
using EmberCrpg.Simulation.WorldDirector;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.WorldDirector
{
    /// <summary>FRP-35: who lives in the houses, what they remember, and what the past left in the world one plays in.</summary>
    public sealed class TownPeopleTests
    {
        private static DomainSimulationAdapter Begin(out WorldState world, uint seed = 11u)
        {
            world = new WorldFactory().Create(roomSeed: 7);
            var adapter = new DomainSimulationAdapter(world);
            adapter.SeedWorld("grim", "survival", "crossroads", seed);
            adapter.AdvanceTick(0);
            return adapter;
        }

        private static DomainSimulationAdapter Reload(DomainSimulationAdapter adapter, out WorldState world)
        {
            world = new WorldFactory().Create(roomSeed: 7);
            var later = new DomainSimulationAdapter(world);
            later.RestoreStateJson(adapter.ExportStateJson());
            later.AdvanceTick(adapter.TickIndex);
            return later;
        }

        private static SettlementId Biggest(WorldState world, SettlementKind kind = SettlementKind.City) => world.Overland.Settlements.Where(place => place.Kind == kind)
            .OrderByDescending(place => world.Overland.FactsOf(place.Id).Homes).First().Id;

        private static void GoTo(DomainSimulationAdapter adapter, SettlementId town)
        {
            adapter.LeaveOnFoot();
            adapter.EnterOnFoot(town);
            adapter.StandAt(-3f, -2f);
        }

        // One line for everything a town is, as far as it follows from the world.
        private static string Known(WorldState world, SettlementId town)
        {
            var plan = TownPlan.Of(world.Overland, town);
            var families = TownFolk.Of(world, plan, town);
            return string.Join("|", Enumerable.Range(0, plan.Buildings.Count).Select(house => $"{plan.Buildings[house].Address}:{plan.UseOf(house)}:"
                + (families.TryGetValue(house, out var family) ? string.Join(",", family.Grown.Select(person => person.Id.Value + person.Name + person.Role + person.BirthYear)) + "+" + family.Children : "")));
        }

        [Test]
        public void EverybodyCounted_HasOneHouse_AndTheTownAddsUp()
        {
            Begin(out var world);
            foreach (var place in world.Overland.Settlements.Where(place => place.Kind != SettlementKind.Dungeon))
            {
                var facts = world.Overland.FactsOf(place.Id);
                var plan = TownPlan.Of(world.Overland, place.Id);
                var families = TownFolk.Of(world, plan, place.Id);
                Assert.That(families.Values.Sum(family => family.Size) + facts.Named, Is.EqualTo(facts.People), place.Name);
                Assert.That(families.Keys.Select(house => plan.UseOf(house)), Is.All.EqualTo(HouseUse.Home), place.Name);
                var ids = families.Values.SelectMany(family => family.Grown).Select(person => person.Id.Value).ToList();
                Assert.That(ids.Distinct().Count(), Is.EqualTo(ids.Count), place.Name);
                foreach (var family in families.Values) Assert.That(family.Grown.Count, Is.LessThanOrEqualTo(plan.Berths(family.House).Count), place.Name + " has a bed for each of them");
                if (facts.People > 60) Assert.That(families.Count, Is.GreaterThanOrEqualTo((facts.People - facts.Named) / 8), place.Name);
            }
        }

        // CITY-03
        [Test]
        public void TheSameWorld_HasTheSamePeople_WhereverOneComesFrom()
        {
            Begin(out var first);
            var here = Begin(out var second);
            var towns = first.Overland.Settlements.Where(place => place.Kind != SettlementKind.Dungeon).Select(place => place.Id).Take(12).ToList();
            foreach (var town in Enumerable.Reverse(towns)) GoTo(here, town); // the other way round, and with other streets awake
            foreach (var town in towns)
            {
                Assert.That(Known(second, town), Is.EqualTo(Known(first, town)));
                Assert.That(LocalPast.Of(second, town).Count, Is.EqualTo(LocalPast.Of(first, town).Count));
            }
        }

        // CITY-05
        [Test]
        public void AStreetWakes_AndNobodyIsMadeTwice_NorRisesFromTheDead()
        {
            var adapter = Begin(out var world);
            var town = Biggest(world);
            GoTo(adapter, town);
            var plan = TownPlan.Of(world.Overland, town);
            var middle = adapter.BillboardOriginCell();
            var family = TownFolk.Of(world, plan, town).Values.Where(one => one.Grown.Count >= 2).OrderByDescending(one => plan.Buildings[one.House].OriginX).First();
            var person = Residents.BodyOf(family.Grown[0].Id);
            Assert.That(world.Actors.Contains(person), Is.False, "nobody has been in their street yet");
            var house = plan.Buildings[family.House];
            adapter.StandAt(house.OriginX, house.OriginZ);
            Assert.That(world.Actors.TryGet(person, out var body), Is.True);
            Assert.That(plan.HouseAt(body.Home.X - middle.X, body.Home.Y - middle.Y), Is.EqualTo(family.House));
            Assert.That(body.Name, Does.EndWith(family.Name));
            int about = world.Actors.Records.Count();
            adapter.StandAt(house.OriginX + 9f, house.OriginZ);
            adapter.StandAt(house.OriginX, house.OriginZ);
            Assert.That(world.Actors.Records.Count(), Is.GreaterThanOrEqualTo(about));
            Assert.That(world.NpcSeeds.Select(seed => seed.Id.Value).Distinct().Count(), Is.EqualTo(world.NpcSeeds.Count));

            // One of the two dies, the other has met the player. A third is nobody the player knows.
            var other = Residents.BodyOf(family.Grown[1].Id);
            body.ApplyVitals(body.Vitals.WithHealth(new VitalStat(0, body.Vitals.Health.Max)));
            world.NpcMemory.GetOrCreate(other).MarkDialogueSeen("met_player");
            var stranger = world.NpcSeeds.First(seed => TownFolk.IsFolk(seed.Id) && !seed.Id.Equals(family.Grown[0].Id) && !seed.Id.Equals(family.Grown[1].Id));
            GoTo(adapter, Biggest(world, SettlementKind.Village));
            Assert.That(world.Actors.TryGet(person, out var dead) && !dead.IsAlive, Is.True);
            Assert.That(world.Actors.Contains(other), Is.True);
            Assert.That(world.Actors.Contains(Residents.BodyOf(stranger.Id)), Is.False, "back to being a number of their town");

            adapter = Reload(adapter, out world);
            GoTo(adapter, town);
            adapter.StandAt(house.OriginX, house.OriginZ);
            Assert.That(world.Actors.TryGet(person, out dead) && !dead.IsAlive, Is.True, "the dead stay dead");
            Assert.That(world.Actors.Records.Count(actor => actor.Id.Equals(other)), Is.EqualTo(1));
            Assert.That(TownFolk.Of(world, TownPlan.Of(world.Overland, town), town)[family.House].Grown.Select(one => one.Name), Is.EqualTo(family.Grown.Select(one => one.Name)));
        }

        [Test]
        public void FamiliesLiveTheirDay_WithoutTheTableOfTheTown()
        {
            var adapter = Begin(out var world);
            var town = Biggest(world, SettlementKind.Village);
            GoTo(adapter, town);
            var folk = world.NpcSeeds.Where(seed => TownFolk.IsFolk(seed.Id)).Select(seed => world.Actors.Get(Residents.BodyOf(seed.Id))).ToList();
            Assert.That(folk.Count, Is.GreaterThan(8));
            int tick = adapter.TickIndex, asleep = 0, moved = 0;
            var stood = folk.ToDictionary(actor => actor.Id, actor => actor.Position);
            for (int hour = 0; hour < 26; hour++)
            {
                adapter.AdvanceTick(tick += 60);
                foreach (var actor in folk)
                {
                    Assert.That(actor.Needs.Hunger.Value, Is.LessThan(100), actor.Name + " starves beside a full pot");
                    if (actor.ActionState.CurrentAction == ActorActionType.Sleep) asleep++;
                    if (!stood[actor.Id].Equals(actor.Position)) moved++;
                    stood[actor.Id] = actor.Position;
                }
            }
            Assert.That(asleep, Is.GreaterThan(folk.Count * 3), "they sleep at night");
            Assert.That(moved, Is.GreaterThan(folk.Count), "and go out and come home");
        }

        // CITY-04: the same place on the same ground, and two different pasts.
        [Test]
        public void TwoPasts_LeaveTwoTowns()
        {
            var peace = Begin(out var quiet);
            var land = quiet.Overland;
            var town = land.Settlements.First(place => place.Kind == SettlementKind.Town && land.FactsOf(place.Id).Ties > 1 && !land.FactsOf(place.Id).IsLate).Id;
            var facts = land.FactsOf(town);
            land.TryGetSettlement(town, out var here);
            var region = land.TileAt(here.TilePosition.X, here.TilePosition.Y).RegionId;
            var generated = peace.GeneratedWorld;
            int now = facts.Now;
            FactionId loser = generated.Factions[3].Id, victor = generated.Factions[4].Id;
            var war = new List<WorldHistoryEvent>(generated.History.Where(past => past.Year < now - 60 && past.Kind != WorldHistoryKind.TradeRouteOpened))
            {
                new WorldHistoryEvent(now - 21, WorldHistoryKind.BattleFought, "x", "x", region, null, town, null, victor, loser),
                new WorldHistoryEvent(now - 21, WorldHistoryKind.SiteSacked, "x", "x", region, null, town, null, victor, loser),
                new WorldHistoryEvent(now - 20, WorldHistoryKind.CivilizationDestroyed, "x", "x", region, null, town, null, loser, victor),
                new WorldHistoryEvent(now - 19, WorldHistoryKind.Famine, "x", "x", region),
                new WorldHistoryEvent(now - 18, WorldHistoryKind.Famine, "x", "x", region),
                new WorldHistoryEvent(now - 17, WorldHistoryKind.MigrationWave, "x", "x", generated.Regions.First(other => !other.Id.Equals(region)).Id, region),
            };
            var burnt = new EmberCrpg.Simulation.Worldgen.GeneratedWorld(generated.Seed, generated.Regions, generated.Settlements, generated.Factions, generated.FactionRelations, generated.Npcs, war, generated.NotableFigures, generated.Geography)
                { PlanetData = generated.PlanetData, LastYear = generated.LastYear };
            var map = GrownTownTests.Map(burnt);
            var after = map.FactsOf(town);

            Assert.That(after.Provision, Is.LessThan(facts.Provision), "less in the larder");
            Assert.That(after.EmptyHomes, Is.GreaterThan(facts.EmptyHomes), "houses whose people left");
            Assert.That(after.Ties, Is.Zero);
            TownPlan before = TownPlan.Of(land, town), ruined = TownPlan.Of(map, town);
            int Ruins(TownPlan plan) => Enumerable.Range(0, plan.Buildings.Count).Count(house => plan.UseOf(house) == HouseUse.Ruin);
            Assert.That(Ruins(before), Is.Zero, "a sack of long ago has been built over");
            Assert.That(Ruins(ruined), Is.GreaterThan(0));

            var told = new WorldFactory().Create(roomSeed: 7);
            told.Overland = map;
            told.TownFacts = map.Facts.ToList();
            told.Chronicle = war;
            told.Factions = quiet.Factions;
            told.Sites = quiet.Sites;
            told.Stockpiles = quiet.Stockpiles;
            var teller = quiet.NpcSeeds.Where(seed => seed.Home.Equals(town) && seed.BirthYear < now - 30).OrderBy(seed => seed.Id.Value).First();
            string hard = LocalPast.Tell(told, town, teller), easy = LocalPast.Tell(quiet, town, teller);
            Assert.That(hard, Does.Contain("sacked").And.Contain("21 years ago"), hard);
            Assert.That(easy, Is.Not.EqualTo(hard));
            TestContext.WriteLine("peace: " + easy + "\nwar: " + hard);

            told.TradeRoutes.Clear();
            told.Caravans.Clear();
            TownTrade.Open(told);
            var site = Residents.SiteOf(town);
            Assert.That(quiet.TradeRoutes.Any(line => line.OriginSiteId.Equals(site) || line.DestinationSiteId.Equals(site)), Is.True, "wagons run in the one");
            Assert.That(told.TradeRoutes.Any(line => line.OriginSiteId.Equals(site) || line.DestinationSiteId.Equals(site)), Is.False, "and in the other nobody sends any");
        }

        [Test]
        public void NothingOfThePast_LiesAhead_AndNoFallenPowerRules()
        {
            var adapter = Begin(out var world, 7u);
            Assert.That(world.Events.Events.Where(row => row.Tick.TotalMinutes > world.Time.TotalMinutes), Is.Empty);
            Assert.That(world.Chronicle.Max(past => past.Year), Is.LessThanOrEqualTo(world.TownFacts[0].Now));
            Assert.That(world.Chronicle.Count(past => past.PrimarySettlement.HasValue), Is.GreaterThan(100), "the events know their place");
            var fallen = world.Factions.Records.Where(power => power.HasTag(DomainSimulationAdapter.FallenTag)).Select(power => power.Id.Value).ToList();
            Assert.That(fallen, Is.Not.Empty);
            Assert.That(world.TownFacts.Select(facts => facts.Lord), Has.None.Matches<ulong>(lord => fallen.Contains(lord)));
            foreach (var tag in new[] { RuntimeHistorySystem.LawTag, RuntimeHistorySystem.CraftTag, RuntimeHistorySystem.TradeTag })
                Assert.That(world.Factions.Records.Single(power => power.HasTag(tag)).HasTag(DomainSimulationAdapter.FallenTag), Is.False, tag);
            Assert.That(world.TownFacts.Where(facts => facts.IsLate).Select(facts => facts.Lord), Is.All.EqualTo(0UL));
            var late = world.TownFacts.First(facts => facts.IsLate).Town;
            Assert.That(LocalPast.Tell(world, late, world.NpcSeeds.First(seed => seed.Home.Equals(late))), Does.StartWith("There is no past here"));
        }

        [Test]
        public void AWagon_GoesThereAndBack_AndFillsTheCounters()
        {
            var adapter = Begin(out var world);
            Assert.That(world.Caravans.Count, Is.GreaterThan(10));
            var arrivals = new Dictionary<ulong, HashSet<ulong>>();
            for (int day = 1; day <= 40; day++)
            {
                adapter.AdvanceTick(day * 1440);
                foreach (var wagon in world.Caravans.Where(wagon => wagon.State.Equals(CaravanState.Arrived)))
                {
                    if (!arrivals.TryGetValue(wagon.Id.Value, out var sites)) arrivals[wagon.Id.Value] = sites = new HashSet<ulong>();
                    sites.Add(wagon.CurrentSiteId.Value);
                }
            }
            TestContext.WriteLine(string.Join("\n", world.Caravans.Take(8).Select(wagon => { var line = world.FindTradeRoute(wagon.RouteId); return $"{wagon.Id} {wagon.State} step {wagon.StepsSinceDeparture} of {line.CadenceDays} {line.ItemTag} from {line.OriginSiteId} has {world.FindStockpile(line.OriginSiteId)?.Get(line.ItemTag)}"; })));
            TestContext.WriteLine(string.Join("\n", world.Events.Events.Where(row => row.Kind == WorldEventKind.CaravanArrived || row.Kind == WorldEventKind.CaravanStalled).Take(12).Select(row => row.Tick + " " + row.Reason)));
            Assert.That(arrivals.Count(row => row.Value.Count == 2), Is.GreaterThan(world.Caravans.Count / 3), "both ends have seen it");
        }

        // CITY-02
        [Test]
        public void TwoPlacesOfOneTile_AreTwoPlaces()
        {
            var adapter = Begin(out var world);
            var old = GrownTownTests.Map(adapter.GeneratedWorld, OverlandMap.OldRules);
            var pair = old.Settlements.GroupBy(place => place.TilePosition).First(group => group.Count() > 1).Select(place => place.Id).ToList();
            foreach (var order in new[] { pair, Enumerable.Reverse(pair).ToList() })
                foreach (var town in order)
                {
                    GoTo(adapter, town);
                    Assert.That(adapter.CurrentSettlementKey, Is.EqualTo(town.Value));
                    Assert.That(adapter.Town.Plan, Is.SameAs(TownPlan.Of(world.Overland, town)));
                    adapter = Reload(adapter, out world);
                    Assert.That(adapter.CurrentSettlementKey, Is.EqualTo(town.Value), "and after a load");
                }
            world.Overland.TryGetSettlement(pair[0], out var one);
            world.Overland.TryGetSettlement(pair[1], out var other);
            Assert.That(one.TilePosition, Is.Not.EqualTo(other.TilePosition));
            Assert.That(System.Math.Max(System.Math.Abs(one.TilePosition.X - other.TilePosition.X), System.Math.Abs(one.TilePosition.Y - other.TilePosition.Y)), Is.LessThanOrEqualTo(3), "and still neighbours");
        }

        [Test]
        public void AnOldSave_KeepsItsStreets_AndGetsNoFamilies()
        {
            var adapter = Begin(out var world);
            world.TownFacts.Clear(); // what a save of the older rules looks like
            adapter = Reload(adapter, out world);
            Assert.That(world.Overland.Rules, Is.EqualTo(OverlandMap.OldRules));
            Assert.That(adapter.Town.Plan.Layout.Grown, Is.Null);
            Assert.That(TownFolk.Of(world, adapter.Town.Plan, adapter.Town.Town), Is.Empty);
            string json = adapter.ExportStateJson();
            adapter = Reload(adapter, out var again);
            Assert.That(again.Overland.Rules, Is.EqualTo(OverlandMap.OldRules));
            Assert.That(adapter.Town.Plan.Buildings.Select(house => house.Address), Is.EqualTo(TownPlan.Of(again.Overland, adapter.Town.Town).Buildings.Select(house => house.Address)));
        }
    }
}
#endif
