using System;
using System.Linq;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Overland;
using EmberCrpg.Simulation.Worldgen;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.Worldgen
{
    public sealed class ShortAdventureWorldTests
    {
        [TestCase(0u)]
        [TestCase(42u)]
        [TestCase(uint.MaxValue)]
        public void EveryGenreStartsWithAStaffedTownAndOneAdjacentDelve(uint seed)
        {
            foreach (WorldStyle style in Enum.GetValues(typeof(WorldStyle)))
            foreach (WorldGenre genre in Enum.GetValues(typeof(WorldGenre)))
            {
                var parameters = WorldgenParameters.ForShortAdventure(style, genre);
                var world = WorldgenService.Generate(seed, parameters);
                var map = OverlandWorldgen.Generate(world, OverlandParameters.Default);
                Assert.That(map.Settlements.Count, Is.EqualTo(2));
                var town = map.Settlements[0];
                var dungeon = map.Settlements[1];
                Assert.That(town.Kind, Is.EqualTo(SettlementKind.Town));
                Assert.That(dungeon.Kind, Is.EqualTo(SettlementKind.Dungeon));
                Assert.That(OverlandMap.ChebyshevDistance(town.TilePosition, dungeon.TilePosition), Is.EqualTo(1));
                Assert.That(world.Npcs.Count, Is.InRange(12, 20));
                Assert.That(world.Npcs.All(n => n.Home.Equals(town.Id)), Is.True);
                Assert.That(world.Npcs.Select(n => n.Name).Distinct().Count(), Is.EqualTo(world.Npcs.Count));
                foreach (var role in new[] { NpcRole.Sage, NpcRole.Innkeeper, NpcRole.Guard })
                    Assert.That(world.Npcs.Count(n => n.Role == role), Is.EqualTo(1));
                Assert.That(world.History.Last().Detail, Does.Contain(dungeon.Name));
            }
        }

        [TestCase(0u)]
        [TestCase(42u)]
        [TestCase(uint.MaxValue)]
        public void RebuildUsesTheSameResidentsSitesAndChronicle(uint seed)
        {
            var parameters = WorldgenParameters.ForShortAdventure(WorldStyle.AncientMythology, WorldGenre.PoliticalIntrigue);
            var world = WorldgenService.Generate(seed, parameters);
            var restored = WorldgenService.Generate(world.Seed, parameters);
            Assert.That(restored.Npcs.Select(n => n.Name), Is.EqualTo(world.Npcs.Select(n => n.Name)));
            Assert.That(restored.History.Select(h => h.Detail), Is.EqualTo(world.History.Select(h => h.Detail)));
            Assert.That(restored.Settlements.Select(s => (s.Id, s.Name, s.TileX, s.TileY)),
                Is.EqualTo(world.Settlements.Select(s => (s.Id, s.Name, s.TileX, s.TileY))));
        }
    }
}
