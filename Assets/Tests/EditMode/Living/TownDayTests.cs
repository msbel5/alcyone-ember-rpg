#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Actors.Actions;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Simulation.World;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.Living
{
    /// <summary>FRP-07 LIFE-01..03 in the world the player really starts in.</summary>
    public sealed class TownDayTests
    {
        private sealed class Day { public int Meals, Shifts, Steps, SleepMinutes, RestedBy; }

        internal static DomainSimulationAdapter ShortAdventure(out WorldState world)
        {
            world = new WorldFactory().Create(roomSeed: 7);
            world.IsShortAdventure = true;
            var adapter = new DomainSimulationAdapter(world);
            adapter.SeedWorld("grim", "survival", "crossroads", 7u);
            return adapter;
        }

        internal static List<ActorRecord> Residents(DomainSimulationAdapter adapter, WorldState world)
        {
            var here = new SettlementId(adapter.CurrentSettlementKey);
            return world.NpcSeeds.Where(s => s.Home.Equals(here) && s.Role != NpcRole.Outlaw)
                .Select(s => world.Actors.Records.FirstOrDefault(a => a.Name == s.Name)).Where(a => a != null).ToList();
        }

        private static int Food(WorldState world) => world.Stockpiles.Sum(p => p.Entries.Sum(e => e.Value));

        private static Dictionary<ulong, Day> Watch(DomainSimulationAdapter adapter, WorldState world, List<ActorRecord> people, int minutes)
        {
            var days = people.ToDictionary(p => p.Id.Value, _ => new Day());
            for (int minute = 0; minute < minutes; minute++)
            {
                var before = people.ToDictionary(p => p.Id.Value, p => (p.Position, Hunger: p.Needs.Hunger.Value, Fatigue: p.Needs.Fatigue.Value, p.ActionState));
                long seen = world.Events.TotalAppended;
                adapter.AdvanceTick(adapter.TickIndex + 1);
                foreach (var person in people)
                {
                    var was = before[person.Id.Value];
                    var day = days[person.Id.Value];
                    int step = person.Position.On(0).ChebyshevDistanceTo(was.Position.On(0)); // also up a stair
                    Assert.That(step, Is.LessThanOrEqualTo(1), $"{person.Name} walks, never jumps");
                    day.Steps += step;
                    if (person.ActionState.CurrentAction == ActorActionType.Sleep && was.ActionState.CurrentAction == ActorActionType.Sleep)
                    {
                        Assert.That(person.Position, Is.EqualTo(person.Home), $"{person.Name} sleeps at home");
                        day.RestedBy += was.Fatigue - person.Needs.Fatigue.Value; // net of the pressure every hour adds
                        day.SleepMinutes++;
                    }
                }
                world.Events.TryIndexForSeq(seen, out int start);
                for (int i = start; i < world.Events.Events.Count; i++)
                {
                    var evt = world.Events.Events[i];
                    if (!days.TryGetValue(evt.ActorId.Value, out var day)) continue;
                    var person = people.First(p => p.Id.Equals(evt.ActorId));
                    if (evt.Reason != null && evt.Reason.StartsWith("meal_eaten"))
                    {
                        Assert.That(person.Needs.Hunger.Value, Is.LessThan(before[person.Id.Value].Hunger), "the meal fed the one who ate it");
                        day.Meals++;
                    }
                    else if (evt.Kind == WorldEventKind.RecipeCompleted || evt.Kind == WorldEventKind.JobCompleted || evt.Kind == WorldEventKind.PlantHarvested)
                        day.Shifts++;
                }
                Assert.That(world.Stockpiles.All(p => p.Entries.All(e => e.Value >= 0)), Is.True, "no stock below zero");
                Assert.That(world.Reservations.Rows.GroupBy(r => r.ActorId).All(g => g.Count() == 1), Is.True, "one claim each");
            }
            return days;
        }

        [Test]
        public void OneDay_SomeoneEatsWorksWalksAndSleeps()
        {
            var adapter = ShortAdventure(out var world);
            var people = Residents(adapter, world);
            Assert.That(people.Count, Is.GreaterThan(3));
            var days = Watch(adapter, world, people, 1440);
            foreach (var person in people)
            {
                var day = days[person.Id.Value];
                TestContext.WriteLine($"{person.Name}: {day.Meals} meals, {day.Shifts} pieces of work, {day.Steps} steps, " +
                    $"{day.SleepMinutes} minutes asleep (fatigue -{day.RestedBy}), hunger {person.Needs.Hunger.Value}, fatigue {person.Needs.Fatigue.Value}");
            }
            Assert.That(days.Values.Any(d => d.Meals > 0 && d.Shifts > 0 && d.Steps > 0 && d.SleepMinutes > 60 && d.RestedBy > 0), Is.True,
                "one and the same person has the whole day");
        }

        [Test]
        public void ThreeDaysAway_TheTownLivesOn_AndTheDeadStayDead()
        {
            var adapter = ShortAdventure(out var world);
            var people = Residents(adapter, world);
            var town = world.Overland.Settlements.First(s => s.Id.Value == adapter.CurrentSettlementKey).Name;
            var delve = world.Overland.Settlements.First(s => s.Id.Value == world.MainQuest.FinalDelveId).Name;
            var fallen = people.Last();
            fallen.ApplyVitals(fallen.Vitals.WithHealth(fallen.Vitals.Health.Damage(9999)));
            people.Remove(fallen);
            int living = world.Actors.Records.Count(a => a.IsAlive && a.Role != ActorRole.Player && a.Role != ActorRole.Enemy);

            long now = world.Time.TotalMinutes;
            Assert.That(adapter.TryBeginTravelToSettlement("Nowhere", out int days, out var road), Is.False);
            Assert.That(road, Is.EqualTo("That place is not on your map."));
            Assert.That(adapter.TryBeginTravelToSettlement(town, out days, out road), Is.False);
            Assert.That((road, world.Time.TotalMinutes), Is.EqualTo(("You are already in " + town + ".", now)));
            Assert.That(adapter.TryBeginTravelToSettlement(delve, out days, out road), Is.True, road);
            Assert.That(days, Is.EqualTo(1));
            var away = Watch(adapter, world, people, 1440);
            adapter.ArriveAtDestination();
            foreach (var pair in Watch(adapter, world, people, 1440)) away[pair.Key].Meals += pair.Value.Meals;
            Assert.That(adapter.TryBeginTravelToSettlement(town, out days, out road), Is.True, road);
            foreach (var pair in Watch(adapter, world, people, 1440)) away[pair.Key].Meals += pair.Value.Meals;
            adapter.ArriveAtDestination();

            foreach (var person in people.Where(p => p.IsAlive))
                TestContext.WriteLine($"{person.Name}: {away[person.Id.Value].Meals} meals in three days, {away[person.Id.Value].Steps} steps on the first");
            Assert.That(people.Where(p => p.IsAlive).All(p => away[p.Id.Value].Meals >= 3), Is.True, "the town ate while nobody watched");
            Assert.That(away.Values.Count(d => d.Steps > 0), Is.GreaterThan(people.Count / 2), "and moved");
            Assert.That(fallen.IsAlive, Is.False);
            Assert.That(world.Actors.Records.Count(a => a.Name == fallen.Name), Is.EqualTo(1), "nobody stands up again under the same name");
            Assert.That(world.Actors.Records.Count(a => a.IsAlive && a.Role != ActorRole.Player && a.Role != ActorRole.Enemy),
                Is.LessThanOrEqualTo(living), "nobody appears out of nowhere");
            Assert.That(adapter.GetSpawnableActors().Any(a => a.Id == fallen.Id.Value), Is.False);
        }

        [Test]
        public void ATalkHoldsThemThere_AndDangerClosesIt()
        {
            var adapter = ShortAdventure(out var world);
            var people = Residents(adapter, world);
            ActorRecord busy = null;
            for (int i = 0; i < 600 && busy == null; i++)
            {
                adapter.AdvanceTick(adapter.TickIndex + 1);
                busy = people.FirstOrDefault(p => p.ActionState.CurrentAction == ActorActionType.PerformWork
                    || p.ActionState.CurrentAction == ActorActionType.MoveToWorksite || p.ActionState.CurrentAction == ActorActionType.MoveToFood);
            }
            Assert.That(busy, Is.Not.Null, "somebody is up to something by six in the evening");

            var talk = adapter.GetDialogSource(busy.Id);
            var held = (busy.Position, busy.ActionState);
            for (int i = 0; i < 90; i++) adapter.AdvanceTick(adapter.TickIndex + 1);
            Assert.That((busy.Position, busy.ActionState), Is.EqualTo(held), "they wait for you");
            Assert.That(talk.BrokenOffBecause, Is.Null);
            adapter.EndConversation();
            for (int i = 0; i < 30; i++) adapter.AdvanceTick(adapter.TickIndex + 1);
            Assert.That((busy.Position, busy.ActionState), Is.Not.EqualTo(held), "and go on with their day");

            talk = adapter.GetDialogSource(busy.Id);
            busy.ApplyVitals(busy.Vitals.WithHealth(busy.Vitals.Health.Damage(9999)));
            adapter.AdvanceTick(adapter.TickIndex + 1);
            Assert.That(talk.BrokenOffBecause, Is.EqualTo(busy.Name + " is dead."));
            adapter.EndConversation();
            Assert.That(talk.BrokenOffBecause, Is.Null);
        }
    }
}
#endif
