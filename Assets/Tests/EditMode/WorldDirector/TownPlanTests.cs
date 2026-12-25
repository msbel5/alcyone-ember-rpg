using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.WorldDirector;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.WorldDirector
{
    /// <summary>FRP-05 TOWN-01: what is drawn, what is walked and where people live come from one plan.</summary>
    public sealed class TownPlanTests
    {
        private static readonly GridPosition Square = new GridPosition(-3, -2);

        private static TownPlan Plan(SettlementKind kind, uint seed)
        {
            var region = new RegionId(1UL);
            var town = new SettlementId(1UL);
            var tile = new RegionTile(0, 0, region, EmberCrpg.Domain.Overland.BiomeKind.Plains, new[] { town }, seed);
            var place = new OverlandSettlement(town, kind, new GridPosition(0, 0), "Testburg", "test");
            return TownPlan.At(new OverlandMap(1, 1, new[] { tile }, new[] { place }), new GridPosition(0, 0));
        }

        private static HashSet<GridPosition> ReachableFromTheSquare(TownPlan plan)
        {
            var walls = new BlockedCellSet();
            plan.BlockWalls(new GridPosition(0, 0), walls);
            return ReachableFrom(Square, walls);
        }

        private static HashSet<GridPosition> ReachableFrom(GridPosition start, BlockedCellSet walls, int enough = int.MaxValue)
        {
            const int half = 90, size = half * 2 + 1;
            var known = new sbyte[size, size]; // each cell is looked up once
            bool Solid(int x, int y)
            {
                if (known[x, y] == 0) known[x, y] = walls.Contains(new GridPosition(x - half, y - half)) ? (sbyte)1 : (sbyte)-1;
                return known[x, y] > 0;
            }
            var been = new bool[size, size];
            been[start.X + half, start.Y + half] = true;
            var seen = new HashSet<GridPosition>();
            var queue = new Queue<(int X, int Y)>();
            queue.Enqueue((start.X + half, start.Y + half));
            while (queue.Count > 0 && seen.Count < enough)
            {
                var from = queue.Dequeue();
                seen.Add(new GridPosition(from.X - half, from.Y - half));
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        int x = from.X + dx, y = from.Y + dy;
                        if (x < 0 || y < 0 || x >= size || y >= size || been[x, y] || Solid(x, y)) continue;
                        if (dx != 0 && dy != 0 && Solid(x, from.Y) && Solid(from.X, y)) continue; // no squeezing past a corner
                        been[x, y] = true;
                        queue.Enqueue((x, y));
                    }
            }
            return seen;
        }

        [Test]
        public void EveryRoomIsReachedThroughItsDoorAndOnlyThroughIt()
        {
            foreach (var kind in new[] { SettlementKind.City, SettlementKind.Town, SettlementKind.Village, SettlementKind.Hamlet, SettlementKind.Inn })
                for (uint seed = 1; seed <= 60; seed++)
                {
                    var plan = Plan(kind, seed * 7919u);
                    var walls = new BlockedCellSet();
                    plan.BlockWalls(new GridPosition(0, 0), walls);
                    var reachable = ReachableFrom(Square, walls);
                    for (int i = 0; i < plan.Buildings.Count; i++)
                    {
                        var house = plan.Buildings[i];
                        var room = plan.Room(i);
                        Assert.That(room.Count, Is.GreaterThanOrEqualTo(4), $"{kind} {seed} house {i} has a floor");
                        Assert.That(room.All(reachable.Contains), Is.True, $"{kind} {seed} house {i} at {house.OriginX},{house.OriginZ}");
                        for (int side = -1; side <= 1; side++)
                        {
                            var sill = new GridPosition((int)System.Math.Round(house.OriginX + house.DoorX * house.SizeX / 2f + house.DoorZ * side),
                                (int)System.Math.Round(house.OriginZ + house.DoorZ * house.SizeZ / 2f + house.DoorX * side));
                            float aside = house.DoorX != 0 ? sill.Y - house.OriginZ : sill.X - house.OriginX;
                            Assert.That(plan.IsWall(sill.X, sill.Y), Is.EqualTo(System.Math.Abs(aside) > 0.5f), $"{kind} {seed} house {i}: a body meets the door post");
                        }

                        // Shut the door and nobody gets in: the walls have no other gap.
                        var inside = ReachableFrom(room[0], ShutDoor(walls, house), enough: 60);
                        Assert.That(inside.Count, Is.LessThan(60), $"{kind} {seed} house {i} has a hole in the wall");
                    }
                }
        }

        [Test]
        public void WhatIsAskedAndWhatIsBlocked_AreTheSameCells()
        {
            foreach (var kind in new[] { SettlementKind.City, SettlementKind.Town, SettlementKind.Village, SettlementKind.Hamlet, SettlementKind.Inn })
                for (uint seed = 1; seed <= 3; seed++)
                {
                    var plan = Plan(kind, seed * 7919u);
                    var walls = new BlockedCellSet();
                    plan.BlockWalls(new GridPosition(0, 0), walls);
                    for (int x = -60; x <= 60; x++)
                        for (int z = -60; z <= 60; z++)
                            if (plan.IsWall(x, z) != walls.Contains(new GridPosition(x, z))) Assert.Fail($"{kind} {seed}: {x},{z}");
                }
        }

        // Only the cells round this one house matter to somebody who is locked in.
        private static BlockedCellSet ShutDoor(BlockedCellSet walls, BuildingPlacement house)
        {
            var shut = new BlockedCellSet();
            int midX = (int)System.Math.Round(house.OriginX), midZ = (int)System.Math.Round(house.OriginZ);
            for (int x = midX - 12; x <= midX + 12; x++)
                for (int z = midZ - 12; z <= midZ + 12; z++)
                    if (walls.Contains(new GridPosition(x, z))) shut.Add(new GridPosition(x, z));
            for (int side = -1; side <= 1; side++)
                for (int along = -1; along <= 1; along++)
                    shut.Add(new GridPosition(
                        (int)System.Math.Round(house.OriginX + house.DoorX * (house.SizeX / 2f + along) + house.DoorZ * side),
                        (int)System.Math.Round(house.OriginZ + house.DoorZ * (house.SizeZ / 2f + along) + house.DoorX * side)));
            return shut;
        }

        [Test]
        public void EverybodySleepsIndoorsAndStandsWhereOneCanStand()
        {
            var roles = new[] { NpcRole.Blacksmith, NpcRole.Sage, NpcRole.Innkeeper, NpcRole.Guard, NpcRole.Merchant, NpcRole.Farmer, NpcRole.Healer,
                NpcRole.Bard, NpcRole.Rogue, NpcRole.Farmer, NpcRole.Beggar, NpcRole.Artisan, NpcRole.Priest, NpcRole.Farmer, NpcRole.Scholar, NpcRole.Merchant };
            foreach (var kind in new[] { SettlementKind.City, SettlementKind.Town, SettlementKind.Village })
                for (uint seed = 1; seed <= 40; seed++)
                {
                    var plan = Plan(kind, seed * 104729u);
                    var reachable = ReachableFromTheSquare(plan);
                    var people = roles.Select((role, i) => new NpcSeedRecord(new NpcId((ulong)i + 1UL), new SettlementId(1UL), new FactionId(1UL), "Someone", 970, role)).ToList();
                    var places = new Dictionary<ulong, (GridPosition Home, GridPosition Day)>();
                    TownHousing.Settle(plan, new GridPosition(0, 0), people, places);

                    int RoomOf(GridPosition cell) => plan.HouseAt(cell.X, cell.Y); // a bed may stand in the back room
                    foreach (var person in people)
                    {
                        Assert.That(RoomOf(places[person.Id.Value].Home), Is.GreaterThanOrEqualTo(0), $"{kind} {seed}: the {person.Role} has a bed");
                        Assert.That(reachable.Contains(places[person.Id.Value].Day), Is.True, $"{kind} {seed}: the {person.Role} can get to work");
                    }
                    Assert.That(places.Values.Select(p => p.Home).Distinct().Count(), Is.EqualTo(people.Count), $"{kind} {seed}: one bed each");
                    Assert.That(places.Values.All(p => plan.BerthBeside(p.Home) != null), Is.True, $"{kind} {seed}: somebody lies on the bare floor");
                    if (plan.Buildings.Count <= 3) continue;
                    var inn = places[people.First(p => p.Role == NpcRole.Innkeeper).Id.Value];
                    Assert.That(RoomOf(inn.Home), Is.EqualTo(plan.Tavern));
                    Assert.That(RoomOf(inn.Day), Is.EqualTo(plan.Tavern));
                    Assert.That(RoomOf(places[people.First(p => p.Role == NpcRole.Blacksmith).Id.Value].Day), Is.EqualTo(plan.Shop));
                    Assert.That(RoomOf(places[people.First(p => p.Role == NpcRole.Farmer).Id.Value].Day), Is.EqualTo(-1), "a farmer's day is outdoors");
                }
        }

        [Test]
        public void EveryBerth_LiesOnFreeFloorWithinTheWalls_AndIsReachedFromItsOwnCell()
        {
            int houses = 0, beds = 0, least = int.MaxValue;
            foreach (var kind in new[] { SettlementKind.City, SettlementKind.Town, SettlementKind.Village, SettlementKind.Hamlet, SettlementKind.Inn })
                for (uint seed = 1; seed <= 40; seed++)
                {
                    var plan = Plan(kind, seed * 104729u);
                    var reachable = ReachableFromTheSquare(plan);
                    for (int i = 0; i < plan.Buildings.Count; i++)
                    {
                        var house = plan.Buildings[i];
                        var berths = plan.Berths(i);
                        string where = $"{kind} {seed}, house {i} of {house.SizeX:0.0} by {house.SizeZ:0.0}";
                        houses++;
                        least = System.Math.Min(least, berths.Count);
                        Assert.That(berths.Select(b => b.Beside).Distinct().Count(), Is.EqualTo(berths.Count), where);
                        foreach (var berth in berths)
                        {
                            float halfX = (berth.AlongX ? Berth.Length : Berth.Width) / 2f, halfZ = (berth.AlongX ? Berth.Width : Berth.Length) / 2f;
                            float x = berth.X - house.OriginX, z = berth.Z - house.OriginZ;
                            foreach (int hand in new[] { -1, 1 })
                                foreach (int end in new[] { -1, 1 })
                                    Assert.That(HouseShape.IsInside(house, x + hand * halfX, z + end * halfZ, TownPlan.WallThickness / 2f - 0.001f), Is.True, where + ": a bed in the wall");
                            Assert.That(reachable.Contains(berth.Beside), Is.True, where + ": nobody gets there");
                            Assert.That(plan.BerthBeside(berth.Beside), Is.SameAs(berth), where);
                            Assert.That(plan.HouseAt(berth.Beside.X, berth.Beside.Y), Is.EqualTo(i), where);
                            if (berth.IsBed) beds++;
                            else foreach (var piece in plan.Things(i))
                                Assert.That(System.Math.Abs(x - piece.X) >= halfX + piece.SizeX / 2f || System.Math.Abs(z - piece.Z) >= halfZ + piece.SizeZ / 2f, Is.True, where + ": a mat under the " + piece.Thing);
                            foreach (var other in berths)
                            {
                                if (other == berth) continue;
                                float otherX = (other.AlongX ? Berth.Length : Berth.Width) / 2f, otherZ = (other.AlongX ? Berth.Width : Berth.Length) / 2f;
                                Assert.That(System.Math.Abs(berth.X - other.X) >= halfX + otherX || System.Math.Abs(berth.Z - other.Z) >= halfZ + otherZ, Is.True, where + ": two in one bed");
                            }
                        }
                    }
                }
            TestContext.WriteLine($"{houses} houses, {beds} beds, the smallest house has {least} places");
            Assert.That(least, Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void TheFieldLiesOnFreeLevelGroundInReachOfTheSquare()
        {
            foreach (var kind in new[] { SettlementKind.City, SettlementKind.Town, SettlementKind.Village, SettlementKind.Hamlet })
                for (uint seed = 1; seed <= 60; seed++)
                {
                    var plan = Plan(kind, seed * 15485863u);
                    var reachable = ReachableFromTheSquare(plan);
                    for (int row = 0; row < TownPlan.FieldSide; row++)
                        for (int column = 0; column < TownPlan.FieldSide; column++)
                        {
                            var plot = plan.FieldCorner.Translate(column * TownPlan.PlotStep, row * TownPlan.PlotStep);
                            Assert.That(System.Math.Max(System.Math.Abs(plot.X), System.Math.Abs(plot.Y)), Is.InRange(8, 48), $"{kind} {seed}");
                            Assert.That(reachable.Contains(plot) && plan.Free(plot).Equals(plot), Is.True, $"{kind} {seed}: plot {plot.X},{plot.Y} is built over");
                        }
                }
        }

        [Test]
        public void PeopleEatRoundTheTable_AndWorkBesideTheAnvil()
        {
            foreach (var kind in new[] { SettlementKind.City, SettlementKind.Town, SettlementKind.Village, SettlementKind.Hamlet, SettlementKind.Inn })
                for (uint seed = 1; seed <= 60; seed++)
                {
                    var plan = Plan(kind, seed * 7919u);
                    var walls = new BlockedCellSet();
                    plan.BlockWalls(new GridPosition(0, 0), walls);
                    var reachable = ReachableFrom(Square, walls);
                    for (int x = -1; x <= 1; x++)
                        for (int z = -1; z <= 1; z++)
                            Assert.That(plan.IsWall(x, z) && walls.Contains(new GridPosition(x, z)), Is.True, "nobody walks across the table");
                    for (int seat = 0; seat < CommunalSeat.SeatCount; seat++)
                        Assert.That(reachable.Contains(CommunalSeat.For(new GridPosition(0, 0), seat)), Is.True, $"{kind} {seed}: seat {seat}");
                    Assert.That(plan.IsWall(plan.Bench.X, plan.Bench.Y) && walls.Contains(plan.Bench), Is.True, $"{kind} {seed}: the anvil");
                    Assert.That(reachable.Any(cell => cell.ChebyshevDistanceTo(plan.Bench) == 1), Is.True, $"{kind} {seed}: a place to work at");
                }
        }

        [Test]
        public void FurnitureStandsAtTheBackWall_AndNoPieceInAnother()
        {
            int pieces = 0, houses = 0, beds = 0;
            for (uint seed = 1; seed <= 60; seed++)
                foreach (var house in Plan(SettlementKind.Town, seed * 7919u).Buildings)
                {
                    houses++;
                    var furniture = TownPlan.Furniture(house);
                    pieces += furniture.Count;
                    beds += furniture.Count(piece => piece.Thing == HouseThing.Bed);
                    foreach (var piece in furniture)
                    {
                        Assert.That(System.Math.Abs(piece.X) + piece.SizeX / 2f, Is.LessThan(house.SizeX / 2f - 0.12f));
                        Assert.That(System.Math.Abs(piece.Z) + piece.SizeZ / 2f, Is.LessThan(house.SizeZ / 2f - 0.12f));
                        Assert.That(piece.X * house.DoorX + piece.Z * house.DoorZ, Is.LessThan(0f), "not in the doorway");
                        foreach (var other in furniture)
                            Assert.That(piece.Equals(other) || System.Math.Abs(piece.X - other.X) >= (piece.SizeX + other.SizeX) / 2f
                                || System.Math.Abs(piece.Z - other.Z) >= (piece.SizeZ + other.SizeZ) / 2f, Is.True, "one crate inside another");
                    }
                }
            TestContext.WriteLine($"{houses} houses, {pieces} pieces, {beds} beds");
            Assert.That(pieces, Is.GreaterThan(houses), "houses are furnished");
            Assert.That(beds, Is.GreaterThan(houses / 5));
        }

#if UNITY_EDITOR // written down on Mono, on which the game runs. The floats of .NET round otherwise.
        /// <summary>Saves know a bed by its cell. The number was written down from the version before side rooms were open.</summary>
        [Test]
        public void BedsKeepTheirCells_FromOneVersionToTheNext()
        {
            uint sum = 2166136261u;
            int beds = 0;
            foreach (var kind in new[] { SettlementKind.City, SettlementKind.Town, SettlementKind.Village, SettlementKind.Hamlet, SettlementKind.Inn })
                for (uint seed = 1; seed <= 6; seed++)
                {
                    var plan = Plan(kind, seed * 104729u);
                    for (int i = 0; i < plan.Buildings.Count; i++)
                        foreach (var berth in plan.Berths(i))
                        {
                            var house = plan.Buildings[i];
                            if (HouseShape.IsInSideRoom(house, berth.X - house.OriginX, berth.Z - house.OriginZ, 0f)) continue;
                            beds++;
                            foreach (int number in new[] { berth.Beside.X, berth.Beside.Y, berth.IsBed ? 1 : 0, berth.AlongX ? 1 : 0 }) sum = unchecked((sum ^ (uint)number) * 16777619u);
                        }
                }
            TestContext.WriteLine($"{beds} beds and mats, sum {sum}");
            Assert.That((beds, sum), Is.EqualTo((2395, 1172249226u)));
        }
#endif

        [Test]
        public void ADelveHasNoHouses() => Assert.That(Plan(SettlementKind.Dungeon, 5u).Buildings, Is.Empty);
    }
}
