#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Simulation.Interaction;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.World;
using NUnit.Framework;
using static EmberCrpg.Tests.EditMode.Presentation.AdventureStage;

namespace EmberCrpg.Tests.EditMode.Living
{
    /// <summary>FRP-34B, LIFE3-01 and LIFE3-02 as far as the world goes. What the scene shows of it is asked in ThingsTests.</summary>
    public sealed class TownAnimalsTests
    {
        private static ulong RatOf(WorldEvent happened) => ulong.Parse(happened.Reason.Substring(happened.Reason.LastIndexOf(':') + 1));

        [Test]
        public void TwoDaysAtTheStore_EveryLossHasItsRat_AndAnEmptyStoreLosesNothing()
        {
            var adapter = Begin(out var world);
            var site = Residents.SiteOf(new SettlementId(adapter.CurrentSettlementKey));
            var store = world.Stockpiles.First(pile => pile.SiteId.Equals(site));
            int stolen = 0, caught = 0;
            for (int hour = 0; hour < 48; hour++)
            {
                var rats = world.Critters.Where(animal => animal.SiteId.Equals(site) && animal.Kind == "rat").Select(animal => animal.Id).ToList();
                for (ulong id = 900_000_000UL + site.Value * 64UL; rats.Count < AmbientLifeSystem.MaxRatsPerSite; id++)
                    if (!rats.Contains(id)) rats.Add(id); // the hour begins with two of them, and one may be caught before it is over
                long since = world.Time.TotalMinutes;
                adapter.AdvanceTick(adapter.TickIndex + 60);
                Assert.That(world.Critters.Where(animal => animal.SiteId.Equals(site) && !world.NavView.IsWalkable(animal.Cell)).Select(animal => $"{animal.Kind} at {animal.Cell}"), Is.Empty, "none of them begins the hour on a table or in a wall");
                foreach (var happened in world.Events.Events.Where(e => e.Tick.TotalMinutes > since && e.SiteId.Equals(site)).ToList())
                {
                    if (happened.Kind != WorldEventKind.VerminTheft && happened.Kind != WorldEventKind.CritterCaught) continue;
                    Assert.That(rats, Does.Contain(RatOf(happened)), happened.Reason);
                    if (happened.Kind == WorldEventKind.VerminTheft) stolen++;
                    else
                    {
                        caught++;
                        Assert.That(world.Critters.Any(animal => animal.Id == RatOf(happened)), Is.False, "the cat has had it");
                    }
                }
                var trace = AnimalRules.TraceOf(world, site);
                Assert.That(trace, Is.SameAs(world.Events.Events.LastOrDefault(e => e.Kind == WorldEventKind.VerminTheft && e.SiteId.Equals(site) && world.Time.TotalMinutes - e.Tick.TotalMinutes <= 1440)));
                Assert.That(store.Entries.All(item => item.Value >= 0), Is.True);
            }
            TestContext.WriteLine($"{stolen} thefts and {caught} rats caught in two days");
            Assert.That(stolen, Is.InRange(2, 12), "rats get at the store past table and benches, and it is a loss one can live with");
            Assert.That(caught, Is.InRange(1, 6), "a cat that has had a rat leaves the next one time");

            foreach (string item in store.Entries.Select(item => item.Key).ToList()) store.Remove(item, store.Get(item));
            int before = world.Events.Events.Count(e => e.Kind == WorldEventKind.VerminTheft && e.SiteId.Equals(site));
            for (int hour = 0; hour < 24; hour++) new AmbientLifeSystem().Tick(world, world.Time);
            Assert.That(world.Events.Events.Count(e => e.Kind == WorldEventKind.VerminTheft && e.SiteId.Equals(site)), Is.EqualTo(before));
            Assert.That(store.Entries.All(item => item.Value == 0), Is.True, "nothing is owed");
        }

        // Rats come and go. The others are somebody one can meet again.
        private static List<string> Kept(WorldState world, ulong town) => world.Critters.Where(animal => animal.SiteId.Equals(Residents.SiteOf(new SettlementId(town))) && animal.Kind != "rat")
            .OrderBy(animal => animal.Id).Select(animal => $"{animal.Kind} {animal.Id} trust {animal.Trust} shy {animal.ShyUntil}").ToList();

        [Test]
        public void WhoeverComesBack_OrLoads_MeetsTheSameAnimals()
        {
            var world = new WorldFactory().Create(roomSeed: 7);
            var adapter = new DomainSimulationAdapter(world);
            adapter.SeedWorld("grim", "survival", "crossroads", 7u);
            adapter.AdvanceTick(0);
            var goatherds = world.NpcSeeds.Where(seed => seed.Role == NpcRole.Farmer).Select(seed => seed.Home.Value).Distinct().Take(2).ToList();
            void Enter(ulong town) => typeof(DomainSimulationAdapter).GetMethod("EnterSettlement", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(adapter, new object[] { new SettlementId(town) });

            Enter(goatherds[0]);
            adapter.AdvanceTick(adapter.TickIndex + 60);
            var cat = world.Critters.First(animal => animal.Kind == "cat" && animal.SiteId.Equals(Residents.SiteOf(new SettlementId(goatherds[0]))));
            (cat.Trust, cat.ShyUntil) = (2, world.Time.TotalMinutes + 90);
            var here = Kept(world, goatherds[0]);
            Assert.That(here.Count(animal => animal.StartsWith("goat") || animal.StartsWith("deer")), Is.GreaterThan(0), string.Join(", ", here));

            Enter(goatherds[1]);
            adapter.AdvanceTick(adapter.TickIndex + 60);
            var there = Kept(world, goatherds[1]);
            Assert.That(there.Intersect(here), Is.Empty);
            Enter(goatherds[0]);
            Assert.That(Kept(world, goatherds[0]), Is.EqualTo(here), "nobody is put there twice");
            adapter = Reload(adapter, out world);
            Assert.That(Kept(world, goatherds[0]).Concat(Kept(world, goatherds[1])), Is.EqualTo(here.Concat(there)), "after a cold load");
            Assert.That(world.Critters.Select(animal => animal.Id), Is.Unique);
        }
    }
}
#endif
