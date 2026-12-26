#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Worldgen;
using EmberCrpg.Simulation.Overland;
using EmberCrpg.Simulation.WorldDirector;
using EmberCrpg.Simulation.Worldgen;
using NUnit.Framework;
using BiomeKind = EmberCrpg.Domain.Overland.BiomeKind;

namespace EmberCrpg.Tests.EditMode.WorldDirector
{
    /// <summary>FRP-35: a town is laid out from its people, its roads, its ground and its past.</summary>
    public sealed class GrownTownTests
    {
        private static readonly SettlementId Town = new SettlementId(1UL);

        internal static GeneratedWorld World(uint seed) => PlanetWorldService.GetOrGenerate(seed, WorldgenParameters.For(WorldStyle.DarkFantasyGrim, WorldGenre.Survival));

        internal static OverlandMap Map(GeneratedWorld world, int rules = OverlandMap.GrownTowns)
            => OverlandWorldgen.Generate(world, new OverlandParameters(world.Geography.Width, world.Geography.Height), rules);

        private static TownFacts Facts(int homes, int roads = 0b00010001, int water = 0) => new TownFacts
        {
            Town = Town, People = homes * 5, Homes = homes, Roads = roads, Water = water, Named = 0,
            Trades = 1 << (int)HouseUse.Inn | 1 << (int)HouseUse.Temple | 1 << (int)HouseUse.Shop | 1 << (int)HouseUse.Farm | 1 << (int)HouseUse.Watch,
        };

        private static TownPlan Plan(TownFacts facts, BiomeKind biome = BiomeKind.Plains, SettlementKind kind = SettlementKind.Town, uint seed = 5u)
        {
            var tile = new RegionTile(0, 0, new RegionId(1UL), biome, new[] { Town }, seed);
            var map = new OverlandMap(1, 1, new[] { tile }, new[] { new OverlandSettlement(Town, kind, new GridPosition(0, 0), "Testburg", "test") });
            if (facts != null) map.Remember(new[] { facts });
            if (facts != null && seed % 2u == 0u) map.DrawnBy(OverlandMap.DryTowns); // of every three towns one has upper floors
            return TownPlan.Of(map, Town);
        }

        // What one could stub a toe on, as one walks from the square to every bed.
        private static void EverythingIsReached(TownPlan plan, string what)
        {
            var walls = new BlockedCellSet();
            plan.BlockWalls(default, walls);
            var ways = new WayFields(walls, default, (int)plan.Layout.GroundRadius + 14);
            var square = plan.Free(new GridPosition(-3, -2));
            void Reached(GridPosition from, string part)
                => Assert.That(ways.TryStep(from, square, 0, out var step) && step.Outcome != MovementStepOutcome.NoRoute, Is.True, $"{what}: no way from {part} at {from}");
            for (int house = 0; house < plan.Buildings.Count; house++)
            {
                Assert.That(plan.Room(house), Is.Not.Empty, $"{what}: house {house} has no floor");
                foreach (var cell in plan.Room(house)) Reached(cell, $"the room of {plan.UseOf(house)} {house}");
                foreach (var berth in plan.Berths(house)) Reached(berth.Beside, $"a bed of {plan.UseOf(house)} {house}");
                Reached(plan.Doorstep(house), $"the doorstep of {house}");
            }
            for (int plot = 0; plot < TownPlan.FieldSide * TownPlan.FieldSide; plot++)
                Reached(plan.FieldCorner.Translate(plot % TownPlan.FieldSide * TownPlan.PlotStep, plot / TownPlan.FieldSide * TownPlan.PlotStep), "the field");
        }

        [Test]
        public void WhoeverIsPressedIntoACorner_ComesOutOfIt()
        {
            var walls = new BlockedCellSet();
            foreach (var cell in new[] { new GridPosition(0, 0), new GridPosition(1, 0), new GridPosition(0, 1), new GridPosition(-1, 0), new GridPosition(0, -1) }) walls.Add(cell);
            var ways = new WayFields(walls, default, 12);
            Assert.That(ways.TryStep(new GridPosition(0, 0), new GridPosition(8, 8), 0, out var step), Is.True);
            Assert.That((step.Outcome, step.Position), Is.EqualTo((MovementStepOutcome.Moved, new GridPosition(1, 1))), "a step that stays where it is would hold them there for ever");
        }

        [Test]
        public void EveryShape_HoldsEveryFamily_AndEveryRoomIsReached(
            [Values(3, 12, 45, 110, 180)] int homes,
            [Values(BiomeKind.Plains, BiomeKind.Desert, BiomeKind.Mountain, BiomeKind.Swamp)] BiomeKind biome,
            [Values(0, 0b00000001, 0b00100010, 0b01010010)] int roads,
            [Values(false, true)] bool shore)
        {
            for (uint seed = 1; seed <= 3; seed++)
            {
                var facts = Facts(homes, roads, shore ? 0b00001000 : 0);
                facts.Sacked = -10;
                facts.EmptyHomes = homes / 6;
                facts.NewHomes = homes / 9;
                var plan = Plan(facts, biome, homes >= 110 ? SettlementKind.City : SettlementKind.Town, seed);
                string what = $"{plan.Layout.Grown.Shape}, {homes} homes, {biome}, roads {roads}, seed {seed}";
                int built = Enumerable.Range(0, plan.Buildings.Count).Count(i => plan.UseOf(i) == HouseUse.Home || plan.UseOf(i) == HouseUse.Empty || plan.UseOf(i) == HouseUse.Ruin);
                Assert.That(built, Is.EqualTo(homes), what + ": " + string.Join(", ", plan.Layout.Grown.Refused.Select(row => row.Key + " " + row.Value)));
                Assert.That(plan.Buildings.Select(house => house.Address).Distinct().Count(), Is.EqualTo(plan.Buildings.Count), what);
                Assert.That(plan.Layout.GroundRadius, Is.LessThan(facts.Reach + 10f), what);
                foreach (var use in new[] { HouseUse.Inn, HouseUse.Temple, HouseUse.Shop }) Assert.That(plan.First(use), Is.GreaterThanOrEqualTo(0), what + " has no " + use);
                EverythingIsReached(plan, what);
            }
        }

        [Test]
        public void TheSameFacts_GiveTheSameTown_AndAnotherRoadOrClimateAnother()
        {
            string Drawn(TownPlan plan) => string.Join(";", plan.Buildings.Select((house, i) => $"{plan.UseOf(i)}@{house.Address}:{house.DoorX},{house.DoorZ},{house.WingSide},{house.MaterialIndex},{house.Style.Value.Roof}"));
            string first = Drawn(Plan(Facts(40)));
            Assert.That(Drawn(Plan(Facts(40))), Is.EqualTo(first));
            Assert.That(Drawn(Plan(Facts(40, roads: 0b00000101))), Is.Not.EqualTo(first), "another road");
            Assert.That(Drawn(Plan(Facts(40), BiomeKind.Desert)), Is.Not.EqualTo(first), "another climate");
            Assert.That(Drawn(Plan(Facts(40, water: 0b00010000))), Is.Not.EqualTo(first), "a shore");
            Assert.That(Plan(Facts(40), BiomeKind.Desert).Buildings.Count(house => house.Style.Value.Roof == HouseRoof.Flat), Is.GreaterThan(20));
            Assert.That(Plan(Facts(40), BiomeKind.Mountain).Buildings.Count(house => house.Style.Value.Roof == HouseRoof.Flat), Is.Zero);
        }

        [Test]
        public void AHouseStandsForATrade_OnlyWhereSomebodyHasIt()
        {
            var facts = Facts(30);
            facts.Trades = 1 << (int)HouseUse.Farm;
            var plan = Plan(facts, kind: SettlementKind.Village);
            foreach (var use in new[] { HouseUse.Inn, HouseUse.Temple, HouseUse.Shop, HouseUse.Market, HouseUse.Watch, HouseUse.Study }) Assert.That(plan.First(use), Is.EqualTo(-1), use.ToString());
            Assert.That(plan.First(HouseUse.Farm), Is.GreaterThanOrEqualTo(0));
            Assert.That(plan.First(HouseUse.Granary), Is.GreaterThanOrEqualTo(0));
            Assert.That(plan.Homes(), Has.Count.EqualTo(31), "and the farm is a home too");
        }

        [Test]
        public void AWorldOfTheOlderRules_KeepsItsPlans()
        {
            var world = World(11u);
            var old = Map(world, OverlandMap.OldRules);
            Assert.That(old.Rules, Is.EqualTo(OverlandMap.OldRules));
            foreach (var place in old.Settlements)
            {
                var plan = TownPlan.Of(old, place.Id);
                Assert.That(plan.Layout.Grown, Is.Null);
                var before = SettlementLayoutStrategyFactory.For(place.Kind).Plan(new SettlementContext(string.Empty, place.Kind, plan.Tile.Biome, plan.Seed));
                if (place.Kind != SettlementKind.Dungeon) Assert.That(plan.Buildings.Select(house => house.Address), Is.EqualTo(before.Buildings.Select(house => house.Address)), place.Name);
            }
        }

        // CITY-01 and the ground of CITY-02.
        [TestCase(7u)]
        [TestCase(11u)]
        [TestCase(2453608692u)]
        public void TheTownsOfAWorld_AddUp(uint seed)
        {
            var world = World(seed);
            var map = Map(world);
            Assert.That(map.Settlements.Select(place => place.TilePosition).Distinct().Count(), Is.EqualTo(map.Settlements.Count), "no two places share a tile");
            Assert.That(map.Settlements.Select(place => place.Id), Is.EqualTo(Map(world, OverlandMap.OldRules).Settlements.Select(place => place.Id)), "and nobody got lost over that");
            var text = new StringBuilder();
            text.AppendLine($"# Tohum {seed}: {map.Settlements.Count} yerleşim, bölge toplamı {world.TotalPopulation} kişi");
            text.AppendLine();
            text.AppendLine("| Yer | Tür | Düzen | İklim | Bölge payı | İçinde | Adı olan | Kırda | Ev | Boş | Yeni | Yıkık | Yatak | Hizmet | Yol | Su | Kuruluş | Yağma |");
            text.AppendLine("|---|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|---:|---:|---:|---:|");
            long counted = 0;
            var shapes = new Dictionary<TownShape, int>();
            foreach (var place in map.Settlements)
            {
                var facts = map.FactsOf(place.Id);
                var record = world.Settlements.First(row => row.Id.Equals(place.Id));
                Assert.That(facts.People + facts.Countryfolk, Is.EqualTo(System.Math.Max(record.Population, facts.Named)), place.Name + " counts everybody once");
                counted += facts.People + facts.Countryfolk;
                var plan = TownPlan.Of(map, place.Id);
                if (place.Kind == SettlementKind.Dungeon) continue;
                var grown = plan.Layout.Grown;
                shapes[grown.Shape] = (shapes.TryGetValue(grown.Shape, out int so) ? so : 0) + 1;
                var uses = Enumerable.Range(0, plan.Buildings.Count).Select(plan.UseOf).ToList();
                int homes = uses.Count(use => use == HouseUse.Home || use == HouseUse.Empty || use == HouseUse.Ruin), beds = Enumerable.Range(0, uses.Count).Where(i => plan.UseOf(i) != HouseUse.Empty && plan.UseOf(i) != HouseUse.Ruin).Sum(i => plan.Berths(i).Count);
                string what = $"{place.Name} ({place.Kind}, {grown.Shape})";
                Assert.That(homes, Is.EqualTo(facts.Homes), what + ": " + string.Join(", ", grown.Refused.Select(row => row.Key + " " + row.Value)));
                Assert.That(beds, Is.GreaterThanOrEqualTo(facts.People * 3 / 4), what + ": beds for " + facts.People);
                Assert.That(grown.Refused.Keys.Where(why => why.StartsWith("no ")), Is.Empty, what);
                EverythingIsReached(plan, what);
                string Year(int year) => year == TownFacts.Never ? "" : year.ToString();
                text.AppendLine($"| {place.Name} | {place.Kind} | {grown.Shape} | {plan.Tile.Biome} | {record.Population} | {facts.People} | {facts.Named} | {facts.Countryfolk} | {homes} | {uses.Count(use => use == HouseUse.Empty)} | {grown.Newcomers.Count} | {uses.Count(use => use == HouseUse.Ruin)} | {beds} | "
                    + $"{string.Join(" ", uses.Where(use => use != HouseUse.Home && use != HouseUse.Empty && use != HouseUse.Ruin))} | {Enumerable.Range(0, 8).Count(side => (facts.Roads >> side & 1) != 0)} | {(facts.Water != 0 ? "var" : "")} | {Year(facts.Founded)}{(facts.IsLate ? " (geç)" : "")} | {Year(facts.Sacked)} |");
            }
            text.AppendLine();
            text.AppendLine($"Toplam {counted}. Düzenler: {string.Join(", ", shapes.OrderBy(row => row.Key).Select(row => row.Key + " " + row.Value))}.");
            Directory.CreateDirectory("Reports/living-frp/E/03");
            File.WriteAllText($"Reports/living-frp/E/03/yerlesim-{seed}.md", text.ToString());
            Assert.That(counted, Is.EqualTo(world.TotalPopulation).Within(world.Npcs.Count));
        }
    }
}
#endif
