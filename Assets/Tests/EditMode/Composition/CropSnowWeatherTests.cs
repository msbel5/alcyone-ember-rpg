using System.Collections.Generic;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.Process;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Composition;
using NUnit.Framework;
using BiomeKind = EmberCrpg.Domain.Overland.BiomeKind;

namespace EmberCrpg.Tests.EditMode.Composition
{
    /// <summary>
    /// B27: the wheat the live game grows must stand still on a day it snows at ITS settlement. Uses the
    /// parameterless composer (the one the game builds) and a two-town map: mountain and plains.
    /// </summary>
    public sealed class CropSnowWeatherTests
    {
        private static readonly SiteId MountainSite = new SiteId(SettlementSites.SiteIdOffset + 1);
        private static readonly SiteId PlainsSite = new SiteId(SettlementSites.SiteIdOffset + 2);

        [Test]
        public void DefaultWheat_SpringSnowInTheMountains_FreezesOnlyTheMountainField()
        {
            var day = FirstDay(1, 90, d => IsSnow(d, BiomeKind.Mountain) && !IsSnow(d, BiomeKind.Plains));
            var world = WorldBeforeDay(day);

            RunIntoNextDay(world);

            Assert.That(StageOf(world, 1), Is.EqualTo("seed"), $"it snows in the mountains on day {day}");
            Assert.That(StageOf(world, 2), Is.EqualTo("sprout"), $"it does not snow on the plains on day {day}");
        }

        [Test]
        public void DefaultWheat_ClearSpringDay_GrowsInBothTowns()
        {
            var day = FirstDay(2, 90, d => !IsSnow(d, BiomeKind.Mountain) && !IsSnow(d, BiomeKind.Plains));
            var world = WorldBeforeDay(day);

            RunIntoNextDay(world);

            Assert.That(StageOf(world, 1), Is.EqualTo("sprout"));
            Assert.That(StageOf(world, 2), Is.EqualTo("sprout"));
        }

        [Test]
        public void DefaultWheat_WinterDayWithoutSnow_GrowsOnThePlains()
        {
            var day = FirstDay(271, 360, d => !IsSnow(d, BiomeKind.Plains));
            var world = WorldBeforeDay(day);

            RunIntoNextDay(world);

            Assert.That(StageOf(world, 1), Is.EqualTo("seed"), "mountains are under snow all winter");
            Assert.That(StageOf(world, 2), Is.EqualTo("sprout"));
        }

        [Test]
        public void SettlementSites_UnknownSiteOrMissingMap_HasNoBiome()
        {
            Assert.That(SettlementSites.TryGetBiome(null, MountainSite, out _), Is.False);
            Assert.That(SettlementSites.TryGetBiome(TwoTownMap(), new SiteId(5), out _), Is.False);
            Assert.That(SettlementSites.TryGetBiome(TwoTownMap(), MountainSite, out var biome), Is.True);
            Assert.That(biome, Is.EqualTo(BiomeKind.Mountain));
        }

        private static bool IsSnow(int day, BiomeKind biome) => DailyWeather.Pick(day, biome) == DailyWeatherKind.Snow;

        private static int FirstDay(int from, int to, System.Predicate<int> match)
        {
            for (int day = from; day <= to; day++)
                if (day > 1 && match(day)) return day;
            Assert.Fail("no matching day in the season");
            return 0;
        }

        // The daily systems of day N run on the midnight that opens it, so start one hour before.
        private static WorldState WorldBeforeDay(int day)
        {
            var world = new WorldState();
            world.EnsureInvariants();
            world.Time = new GameTime((day - 1L) * GameTime.MinutesPerDay - 60);
            world.Overland = TwoTownMap();
            AddWheat(world, 1, MountainSite);
            AddWheat(world, 2, PlainsSite);
            return world;
        }

        private static void RunIntoNextDay(WorldState world)
        {
            var composer = new WorldTickComposer();
            composer.RebuildAccumulatorsFrom(world.Time);
            var target = world.Time.TotalMinutes + 60;
            for (int tick = 0; world.Time.TotalMinutes < target; tick++)
            {
                Assert.That(tick, Is.LessThan(10_000), "the clock must reach midnight");
                composer.Advance(world, tick);
            }
        }

        private static void AddWheat(WorldState world, ulong id, SiteId site)
        {
            world.Plants.Add(new WorldComponentId(id), new PlantComponent(
                new WorldComponentId(id), site, new GridPosition((int)id, 0), "wheat", new PlantStageId("seed"), 0));
        }

        private static string StageOf(WorldState world, ulong id) =>
            world.Plants.Get(new WorldComponentId(id)).StageId.Value;

        private static OverlandMap TwoTownMap()
        {
            var region = new RegionId(1);
            var mountain = new SettlementId(1);
            var plains = new SettlementId(2);
            return new OverlandMap(2, 1,
                new List<RegionTile>
                {
                    new RegionTile(0, 0, region, BiomeKind.Mountain, new[] { mountain }, 1u),
                    new RegionTile(1, 0, region, BiomeKind.Plains, new[] { plains }, 2u),
                },
                new List<OverlandSettlement>
                {
                    new OverlandSettlement(mountain, SettlementKind.Town, new GridPosition(0, 0), "High Town", "town"),
                    new OverlandSettlement(plains, SettlementKind.Town, new GridPosition(1, 0), "Low Town", "town"),
                });
        }
    }
}
