using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Combat;
using EmberCrpg.Simulation.World;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.World
{
    /// <summary>FRP-16 DELVE-01: what is drawn, what is walked and what is locked come from one plan.</summary>
    public sealed class DelveGroundTests
    {
        private static readonly GridPosition Centre = new GridPosition(20000, 60000);

        // Every turn of the delve, a real world's range of seeds, and the ends of the range.
        private static IEnumerable<uint> Seeds()
        {
            for (uint i = 0; i < 360; i++) yield return i;
            for (uint i = 1; i <= 240; i++) yield return unchecked(i * 2654435761u);
            yield return uint.MaxValue;
        }

        private static BlockedCellSet Walls(DelveGround ground, bool sealOpen, bool shortAdventure)
        {
            var walls = new BlockedCellSet();
            ground.BlockWalls(Centre, walls, sealOpen, shortAdventure);
            return walls;
        }

        // A chest, a ladder and a pedestal are solid. One uses them from the floor beside them.
        private static bool CanBeUsed(HashSet<GridPosition> reachable, DelveGround ground, (float X, float Z) thing, float reach)
        {
            var spot = ground.ToTown(thing);
            return reachable.Any(cell => Math.Pow(cell.X - Centre.X - spot.X, 2) + Math.Pow(cell.Y - Centre.Y - spot.Z, 2) < reach * reach);
        }

        private static HashSet<GridPosition> Reachable(BlockedCellSet walls)
        {
            var seen = new HashSet<GridPosition> { Centre };
            var open = new Queue<GridPosition>(seen);
            while (open.Count > 0 && seen.Count < 5000)
            {
                var from = open.Dequeue();
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        var to = from.Translate(dx, dy);
                        if (walls.Contains(to) || seen.Contains(to)) continue;
                        if (dx != 0 && dy != 0 && walls.Contains(new GridPosition(to.X, from.Y))
                            && walls.Contains(new GridPosition(from.X, to.Y))) continue; // no squeezing past a corner
                        seen.Add(to);
                        open.Enqueue(to);
                    }
            }
            return seen;
        }

        [Test]
        public void TheChestTheKeyAndTheDwellersAreInReachAndTheWardenOnlyBehindTheSeal_OverManySeeds([Values] bool shortAdventure)
        {
            foreach (uint seed in Seeds())
            {
                var ground = DelveGround.For(seed);
                var chest = ground.Chest(shortAdventure);
                var shut = Reachable(Walls(ground, sealOpen: false, shortAdventure));
                Assert.That(shut.Count, Is.LessThan(MovementService.RouteNodeBudget), $"{seed}: a hole in the wall leads outside");
                Assert.That(CanBeUsed(shut, ground, chest, 2.4f), Is.EqualTo(shortAdventure), $"{seed}: chest");
                Assert.That(CanBeUsed(shut, ground, ground.Key, 1.6f), Is.True, $"{seed}: key");
                Assert.That(CanBeUsed(shut, ground, ground.Ladder, 1.8f), Is.True, $"{seed}: way out");
                foreach (var spot in ground.Dwellers())
                    Assert.That(shut, Has.Member(ground.Cell(Centre, spot)), $"{seed}: dweller");
                var warden = ground.Cell(Centre, ground.Warden);
                Assert.That(shut, Has.No.Member(warden), $"{seed}: a way round the seal");

                var open = Reachable(Walls(ground, sealOpen: true, shortAdventure));
                Assert.That(open.Count, Is.LessThan(MovementService.RouteNodeBudget).And.GreaterThan(shut.Count), $"{seed}");
                Assert.That(open, Has.Member(warden), $"{seed}: the seal opens the last room");
                Assert.That(CanBeUsed(open, ground, chest, 2.4f), Is.True, $"{seed}: chest once the seal is open");
                foreach (var room in ground.Layout.Rooms)
                    Assert.That(open.Contains(ground.Cell(Centre, ground.Middle(room))), Is.EqualTo(shortAdventure || room != ground.Last), $"{seed}: room {room.Id}, and the pillar in the last one");
            }
        }

        /// <summary>FRP-48: a cover in the last room of the large world, with a way past it on either side, and a room that knows its own cells.</summary>
        [Test]
        public void ThePillar_HidesWhoIsBehindIt_AndLeavesTwoWays()
        {
            var world = new WorldFactory().Create(roomSeed: 7);
            foreach (uint seed in Seeds())
            {
                var ground = DelveGround.For(seed);
                world.Blocked.Clear();
                ground.BlockWalls(Centre, world.Blocked, sealOpen: true, chestInFirstRoom: false);
                var open = Reachable(world.Blocked);
                var middle = ground.Middle(ground.Last);
                float wide = ground.Last.Width / 2f - 1.3f, deep = ground.Last.Height / 2f - 1.3f;
                foreach (var (x, z) in new[] { (wide, deep), (-wide, deep), (wide, -deep), (-wide, -deep) })
                    Assert.That(open, Has.Member(ground.Cell(Centre, (middle.X + x, middle.Z + z))), $"{seed}: a corner nobody comes to");
                var stone = ground.Cell(Centre, middle);
                Assert.That(Sight.Clear(world.NavView, stone.Translate(-2, 0), stone.Translate(2, 0)), Is.False, $"{seed}: seen through the pillar");
                Assert.That(FoeLeap.TryLine(world.NavView, stone.Translate(0, -2), stone.Translate(0, 2), _ => false, out _), Is.False, $"{seed}: a rush through the pillar");
                bool Rush((float X, float Z) from, (float X, float Z) to) => FoeLeap.TryLine(world.NavView, ground.Cell(Centre, (middle.X + from.X, middle.Z + from.Z)), ground.Cell(Centre, (middle.X + to.X, middle.Z + to.Z)), _ => false, out _);
                int lanes = new[] { Rush((wide, -2.2f), (wide, 2.2f)), Rush((-wide, -2.2f), (-wide, 2.2f)), Rush((-2.2f, deep), (2.2f, deep)), Rush((-2.2f, -deep), (2.2f, -deep)) }.Count(free => free);
                Assert.That(lanes, Is.GreaterThanOrEqualTo(2), $"{seed}: beside it there is room for a rush");
                Assert.That(ground.IsInLast(Centre, ground.Cell(Centre, ground.Warden)), Is.True, $"{seed}");
                foreach (var passage in ground.Passages) Assert.That(ground.IsInLast(Centre, ground.Cell(Centre, (passage.X, passage.Z))), Is.False, $"{seed}: corridor {passage.Id}");
            }
        }

        [Test]
        public void EveryCorridorTouchesBothOfItsWalls_AndNothingStandsInADoorway()
        {
            foreach (uint seed in Seeds())
            {
                var ground = DelveGround.For(seed);
                for (int i = 0; i < ground.Passages.Count; i++)
                {
                    var passage = ground.Passages[i];
                    var door = ground.Layout.Doors[i];
                    foreach (int id in new[] { door.FromRoomId, door.ToRoomId })
                    {
                        var room = ground.Layout.FindRoom(id);
                        var middle = ground.Middle(room);
                        float along = passage.Deeper ? passage.Z - middle.Z : passage.X - middle.X;
                        float half = (passage.Deeper ? room.Height : room.Width) / 2f;
                        Assert.That(Math.Abs(along) - passage.Span / 2f, Is.EqualTo(half).Within(0.001f), $"{seed}: corridor {passage.Id}");
                    }
                }

                Assert.That(ground.Passages.Count(passage => passage.Sealed), Is.EqualTo(1), $"{seed}");
                Assert.That(ground.Trapped.Sealed, Is.False, $"{seed}");
                var things = new[] { ground.Chest(true), ground.Chest(false), ground.Warden, ground.Key, ground.Ladder };
                foreach (var passage in ground.Passages)
                    foreach (var thing in things)
                    {
                        float along = Math.Abs(passage.Deeper ? thing.Z - passage.Z : thing.X - passage.X);
                        float across = Math.Abs(passage.Deeper ? thing.X - passage.X : thing.Z - passage.Z);
                        Assert.That(along > passage.Span / 2f + 1.5f || across > 1.7f, Is.True, $"{seed}: corridor {passage.Id} is obstructed");
                    }
            }
        }

        [Test]
        public void ACreatureInAnotherRoomFindsTheWayAndSeesOnlyThroughDoors()
        {
            var world = new WorldFactory().Create(roomSeed: 7);
            int i = 0;
            foreach (uint seed in Seeds().Where((_, n) => n % 12 == 0))
            {
                i++;
                var ground = DelveGround.For(seed);
                world.Blocked.Clear();
                ground.BlockWalls(Centre, world.Blocked, sealOpen: false, chestInFirstRoom: i % 2 == 0);
                foreach (var spot in ground.Dwellers())
                {
                    var here = ground.Cell(Centre, spot);
                    Assert.That(Sight.Clear(world.NavView, here, ground.Cell(Centre, ground.Warden)), Is.False, $"{seed}: seen through the seal");
                    int steps = 0;
                    while (!here.Equals(Centre) && steps++ < 300)
                    {
                        var step = MovementService.RouteToward(here, Centre, world.NavView);
                        Assert.That(step.Moved, Is.True, $"{seed}: stuck at {here.X - Centre.X},{here.Y - Centre.Y}");
                        Assert.That(world.Blocked.Contains(step.Position), Is.False, $"{seed}: walked into a wall");
                        here = step.Position;
                    }
                    Assert.That(here, Is.EqualTo(Centre), $"{seed}");
                }
            }
        }
    }
}
