#if UNITY_EDITOR
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.Save;
using EmberCrpg.Simulation.World;
using NUnit.Framework;
using static EmberCrpg.Tests.EditMode.Presentation.AdventureStage;

namespace EmberCrpg.Tests.EditMode.Living
{
    /// <summary>FRP-15 MAP-02, MAP-03 and FRP-26: a day on the road of the large world, what it costs hour by hour
    /// and where a load of the arrival opens.</summary>
    public sealed class LargeWorldPaceTests
    {
        [Test]
        public void ADayOnTheRoad_ComesInStepsTheWindowSurvives_AndALoadOpensWhereItLed()
        {
            var world = new WorldFactory().Create(roomSeed: 7);
            var adapter = new DomainSimulationAdapter(world);
            adapter.SeedWorld("grim", "survival", "crossroads", 7u);
            adapter.AdvanceTick(0);
            adapter.AdvanceTick(60); // the first hour also compiles the code
            Assert.That(world.Overland.TryGetSettlement(new SettlementId(adapter.CurrentSettlementKey), out var from), Is.True);
            var to = world.Overland.Settlements.Where(s => s.Kind != SettlementKind.Dungeon && !s.Id.Equals(from.Id))
                .OrderBy(s => OverlandMap.ChebyshevDistance(from.TilePosition, s.TilePosition)).First();
            Assert.That(adapter.TryBeginTravel(to.Id.Value, out _, out var road), Is.True, road);

            var steps = new List<double>();
            for (bool on = true; on;)
            {
                var watch = Stopwatch.StartNew();
                on = adapter.AdvanceTravelStep() || adapter.PassBy();
                steps.Add(watch.Elapsed.TotalMilliseconds);
            }
            adapter.ArriveAtDestination();

            TestContext.WriteLine($"{world.Actors.Records.Count()} people, {world.Overland.Settlements.Count} places. "
                + $"{steps.Count / 144d:0.0} days {steps.Sum() / 1000:0.0} s, one step {steps.Average():0} ms, the slowest {steps.Max():0} ms.");
            Assert.That(steps.Max(), Is.LessThan(250d), "one step of the road may not freeze the window");
            Assert.That(Reload(adapter, out _).CurrentSettlementKey, Is.EqualTo(to.Id.Value), "a load opens where the road led");

            var save = Stopwatch.StartNew();
            string json = adapter.ExportStateJson();
            double wrote = save.Elapsed.TotalMilliseconds;
            Assert.That(new JsonSliceSaveService().LoadFromJson(json), Is.Not.Null);
            TestContext.WriteLine($"A save of {json.Length / 1024} KB takes {wrote:0} ms to write and {save.Elapsed.TotalMilliseconds - wrote:0} ms to prove readable.");
        }
    }
}
#endif
