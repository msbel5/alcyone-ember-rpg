#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.World;
using EmberCrpg.Simulation.WorldDirector;
using NUnit.Framework;
using static EmberCrpg.Tests.EditMode.Presentation.AdventureStage;

namespace EmberCrpg.Tests.EditMode.Living
{
    /// <summary>FRP-41, LIFE4-01: what the families of the towns eat adds up, a hungry family moves, and nothing of it happens twice.</summary>
    public sealed class FamilyStoresTests
    {
        // One day of the towns, as the clock of the game runs it.
        private static void Pass(WorldState world, long from, long to)
        {
            var wagons = new CaravanSystem();
            for (long day = from; day <= to; day++)
            {
                world.Time = new GameTime(day * GameTime.MinutesPerDay);
                wagons.Tick(world.Caravans, world.FindTradeRoute, world.FindStockpile, world.Time, world.Events);
                TownTrade.Day(world, world.Time);
                FamilyStores.Day(world, world.Time);
            }
        }

        private static string Account(WorldState world) => string.Join("\n", world.Larders.Select(row => $"{row.Town} {row.Began} {row.Grown} {row.Bought} {row.Eaten} {row.Spoiled} {row.Food} {row.HungryDays} {row.Day}"))
            + "\n" + string.Join("\n", world.FamilyMoves.Select(row => $"{row.From}/{row.FromHouse} {row.To}/{row.ToHouse} {row.People} {row.Day}"))
            + "\n" + string.Join("\n", world.Caravans.Select(wagon => $"{wagon.Id} {wagon.RouteId} {wagon.CurrentSiteId} {wagon.PayloadRemaining} {wagon.StepsSinceDeparture} {wagon.State}"))
            + "\n" + string.Join("\n", world.Stockpiles.Select(pile => $"{pile.SiteId} {pile.Get("wheat")} {pile.Get("fuel")}"));

        [Test]
        public void EveryStoreAddsUp_ForNinetyDays_AndAHungryFamilyMovesAway([Values(703503887u, 1309757276u)] uint seed)
        {
            var adapter = Quest.EmberStoryTests.Large(out var world, seed);
            int All(WorldState now) => now.TownFacts.Sum(facts => FamilyStores.Mouths(now, facts));
            int people = All(world);
            // Three towns have had a bad year, and no wagon comes to them any more.
            var poor = world.TownFacts.Where(facts => FamilyStores.Mouths(world, facts) >= 30 && !facts.Town.Value.Equals(adapter.CurrentSettlementKey) && world.TradeRoutes.Any(line => line.OriginSiteId.Equals(Residents.SiteOf(facts.Town)))).Take(3).ToList();
            Assert.That(poor.Count, Is.EqualTo(3));
            foreach (var facts in poor)
            {
                facts.Provision = 20;
                var lines = world.TradeRoutes.Where(line => line.OriginSiteId.Equals(Residents.SiteOf(facts.Town))).Select(line => line.Id.Value & ~1UL).ToHashSet();
                world.Caravans.RemoveAll(wagon => lines.Contains(wagon.RouteId.Value & ~1UL));
            }
            long day = world.Time.TotalMinutes / GameTime.MinutesPerDay + 1;
            Pass(world, day, day + 29);
            var saved = Reload(adapter, out var later);
            Assert.That(saved, Is.Not.Null);
            foreach (var facts in later.TownFacts.Where(row => poor.Any(known => known.Town.Equals(row.Town)))) Assert.That(facts.Provision, Is.EqualTo(20));
            Pass(world, day + 30, day + 89);
            Pass(later, day + 30, day + 89);
            Assert.That(Account(later), Is.EqualTo(Account(world)), "a load in between changes nothing");
            string stands = Account(world);
            FamilyStores.Day(world, world.Time);
            Assert.That(Account(world), Is.EqualTo(stands), "no day is counted twice");

            Assert.That(world.Larders.Where(row => !row.AddsUp || row.Food < 0), Is.Empty);
            Assert.That(All(world), Is.EqualTo(people), "whoever left one town is in another");
            int bare = world.Larders.Count(row => row.Food < 2 * FamilyStores.Mouths(world, world.TownFacts.First(facts => facts.Town.Value == row.Town)));
            TestContext.WriteLine($"seed {seed}: {people} people in {world.Larders.Count} towns. Began with {world.Larders.Sum(row => row.Began)}, grown {world.Larders.Sum(row => row.Grown)}, bought {world.Larders.Sum(row => row.Bought)}, "
                + $"eaten {world.Larders.Sum(row => row.Eaten)}, spoiled {world.Larders.Sum(row => row.Spoiled)}, left {world.Larders.Sum(row => row.Food)}. {bare} towns are bare, {world.FamilyMoves.Count} families moved.");
            foreach (var facts in poor)
            {
                var row = FamilyStores.Of(world, facts.Town.Value);
                TestContext.WriteLine($"  {NameOf(world, facts.Town.Value)}: began {row.Began}, grown {row.Grown}, bought {row.Bought}, eaten {row.Eaten}, spoiled {row.Spoiled}, left {row.Food}, hungry for {row.HungryDays} days, {FamilyStores.Mouths(world, facts)} of {facts.People - facts.Named} people left");
            }
            Assert.That(bare, Is.GreaterThanOrEqualTo(3).And.LessThan(world.Larders.Count / 2 + 1), "want reaches the poor and not everybody");
            Assert.That(world.FamilyMoves, Is.Not.Empty);

            foreach (var move in world.FamilyMoves)
            {
                TownPlan from = TownPlan.Of(world.Overland, new SettlementId(move.From)), to = TownPlan.Of(world.Overland, new SettlementId(move.To));
                int left = House(from, move.FromHouse), taken = House(to, move.ToHouse);
                Assert.That((from.UseOf(left), to.UseOf(taken)), Is.EqualTo((HouseUse.Empty, HouseUse.Home)), "one house is nailed up and another opened");
                Assert.That(TownFolk.Of(world, from, new SettlementId(move.From)).ContainsKey(left), Is.False);
                var family = TownFolk.Of(world, to, new SettlementId(move.To))[taken];
                Assert.That((family.Size, family.Grown.All(person => person.Home.Value == move.To)), Is.EqualTo((move.People, true)));
                Assert.That(to.Berths(taken).Count, Is.GreaterThan(0), "they have a bed there");
            }
            Assert.That(world.FamilyMoves.Select(move => (move.To, move.ToHouse)), Is.Unique, "no two families in one house");
            Assert.That(world.Events.Events.Select(RumorMillSystem.Distill).Any(told => told != null && told.Contains("nailed up their door")), Is.True, "and people speak of it");
        }

        private static int House(TownPlan plan, int address) => Enumerable.Range(0, plan.Buildings.Count).First(i => plan.Buildings[i].Address == address);

        // Whoever has nothing at home eats what the town has, and whoever has something does not eat twice.
        [Test]
        public void AFamilyWithoutBread_GoesToTheStoreOfTheTown([Values(false, true)] bool bare)
        {
            var adapter = Quest.EmberStoryTests.Large(out var world);
            foreach (var spot in new[] { (0f, 6f), (20f, 6f), (-20f, 6f), (0f, 26f), (0f, -20f) }) Walk(adapter, spot);
            var folk = world.Actors.Records.Where(actor => TownFolk.IsFolk(actor.Id) && actor.IsAlive).ToList();
            Assert.That(folk, Is.Not.Empty);
            ulong town = adapter.CurrentSettlementKey;
            adapter.WaitFor(60 * 24);
            var larder = FamilyStores.Of(world, town);
            Assert.That(larder.AddsUp && larder.Food > 0, Is.True);
            var pile = world.FindStockpile(Residents.SiteOf(new SettlementId(town)));
            foreach (var other in world.Actors.Records.Where(actor => !TownFolk.IsFolk(actor.Id))) other.ApplyNeeds(other.Needs.WithHunger(new NeedValue(0)));
            foreach (var person in folk) person.ApplyNeeds(person.Needs.WithHunger(new NeedValue(80)));
            pile.Add("wheat", 50);
            if (bare) (larder.Food, larder.HungryDays) = (0, 1);
            int stock = pile.Get("wheat"), left = larder.Food;
            var went = new HashSet<ActorId>();
            for (int minute = 0; minute < 120; minute++)
            {
                adapter.AdvanceTick(adapter.TickIndex + 1);
                foreach (var person in folk.Where(person => person.ActionState.CurrentIntent == ActorIntent.Eat)) went.Add(person.Id);
            }
            Assert.That(went.Count > 0, Is.EqualTo(bare));
            if (bare) Assert.That(pile.Get("wheat"), Is.LessThan(stock)); // else the bakers alone use of it
            Assert.That(larder.Food, Is.EqualTo(left), "their own store is counted once a day and not with each bite");
            Assert.That(folk.Any(person => person.Needs.Hunger.Value < 55), Is.True, "somebody has eaten either way");
        }
    }
}
#endif
