#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.World;
using EmberCrpg.Simulation.WorldDirector;
using EmberCrpg.Tests.EditMode.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace EmberCrpg.Tests.EditMode.WorldDirector
{
    /// <summary>FRP-32 HOUSE-01: every house of a world as it is built, against the plan and with the body the player has.</summary>
    public sealed class HouseShapeTests
    {
        private const float Shoulders = 0.35f, Crown = 1.85f, OntoASill = 0.38f; // the last is what a foot is lifted there, and the skin of the body

        /// <summary>Three large worlds and two short adventures. The last seed is the one of the owner's video.</summary>
        private static readonly object[] Worlds =
        {
            new object[] { 7u, false }, new object[] { 11u, false }, new object[] { 2453608692u, false },
            new object[] { 7u, true }, new object[] { 2453608692u, true },
        };

        private static List<TownPlan> Plans(uint seed, bool shortAdventure)
        {
            WorldState world;
            if (shortAdventure) AdventureStage.Begin(out world, seed: seed);
            else
            {
                world = new WorldFactory().Create(roomSeed: 7);
                new DomainSimulationAdapter(world).SeedWorld("grim", "survival", "crossroads", seed);
            }
            return world.Overland.Settlements.Select(place => TownPlan.At(world.Overland, place.TilePosition)).Where(plan => plan.Buildings.Count > 0).ToList();
        }

        /// <summary>What a standing body of that width would touch on its way, the floor it stands on left out.</summary>
        private static List<string> InTheWay(Vector3 from, Vector3 to, float radius, float crown = Crown)
        {
            Vector3 feet = Vector3.up * (HouseShape.FloorTop + radius + 0.01f), head = Vector3.up * (crown - radius);
            var way = to - from;
            var touched = Physics.OverlapCapsule(from + feet, from + head, radius).Select(c => c.name);
            if (way.sqrMagnitude > 0f)
                touched = touched.Concat(Physics.CapsuleCastAll(from + feet, from + head, radius, way.normalized, way.magnitude).Select(hit => hit.collider.name));
            return touched.Where(name => name != "DoorPanel").Distinct().ToList(); // a shut door is opened, a wall is not
        }

        [TestCaseSource(nameof(Worlds))]
        public void WhatIsBuilt_IsWhatThePlanSays(uint seed, bool shortAdventure)
        {
            int houses = 0, uppers = 0, side = 0, back = 0, windows = 0, cells = 0, routes = 0, sideBeds = 0;
            var wrong = new List<string>();
            var planes = new Dictionary<string, int>();
            foreach (var plan in Plans(seed, shortAdventure))
            {
                var walls = new BlockedCellSet();
                plan.BlockWalls(default, walls);
                if (walls.Stairs.Count > 0) walls.Ways = new WayFields(walls, default, (int)plan.Layout.GroundRadius + 14);
                var town = new WorldState { Blocked = walls };
                for (int i = 0; i < plan.Buildings.Count; i++)
                {
                    var house = plan.Buildings[i];
                    if (house.Floor != 0) continue; // it is built and looked over with the house under it
                    houses++;
                    var land = new GameObject("Land");
                    RuntimeBuildingBuilder.Build(land.transform, plan, i);
                    int upper = plan.UpperOf(i);
                    if (upper >= 0) RuntimeBuildingBuilder.Build(land.transform, plan, upper);
                    Physics.SyncTransforms();
                    void Say(string what) => wrong.Add($"{plan.Kind}, house {i} at {house.OriginX:0.0}, {house.OriginZ:0.0}: {what}");

                    // The body of the player through every doorway, there and back.
                    foreach (var wall in HouseShape.Walls(house))
                    {
                        if (wall.Gap == WallGap.Window) windows++;
                        if (wall.Gap != WallGap.SideRoom && wall.Gap != WallGap.BackRoom && wall.Gap != WallGap.Entrance) continue;
                        if (wall.Gap == WallGap.SideRoom) side++;
                        if (wall.Gap == WallGap.BackRoom) back++;
                        var gap = new Vector3(house.OriginX + wall.GapX, 0f, house.OriginZ + wall.GapZ);
                        var through = new Vector3(wall.OutX, 0f, wall.OutZ) * 0.5f;
                        const float crown = HouseShape.FloorTop + Crown + OntoASill;
                        var things = InTheWay(gap - through, gap + through, Shoulders, crown).Concat(InTheWay(gap + through, gap - through, Shoulders, crown)).Distinct().ToList();
                        if (things.Count > 0) Say($"the {wall.Gap} is barred by {string.Join(", ", things)}");
                    }

                    // Where the plan lets somebody stand there is room for a body, and a way from the street leads there.
                    int reach = Mathf.CeilToInt(Mathf.Max(house.SizeX, house.SizeZ) * TownPlan.WingReach) + 1;
                    var step = plan.Doorstep(i);
                    bool reached = false, sideRoom = false;
                    for (int x = Mathf.RoundToInt(house.OriginX) - reach; x <= house.OriginX + reach; x++)
                        for (int z = Mathf.RoundToInt(house.OriginZ) - reach; z <= house.OriginZ + reach; z++)
                        {
                            float inX = x - house.OriginX, inZ = z - house.OriginZ;
                            if (plan.IsWall(x, z) || !HouseShape.IsInside(house, inX, inZ, -0.2f)) continue;
                            cells++;
                            // Shoulders clear of every wall. A hip may brush a bed, people step aside from one.
                            var spot = new Vector3(x, 0f, z);
                            var things = InTheWay(spot, spot, 0.24f).Where(name => name.StartsWith("W")).Concat(InTheWay(spot, spot, 0.12f)).Distinct().ToList();
                            if (things.Count > 0) Say($"the plan is open at {x}, {z}, where {string.Join(", ", things)} stands");
                            foreach (var (stepX, stepZ) in new[] { (1, 0), (0, 1), (1, 1), (1, -1) }) // the way back is the same way
                            {
                                if (plan.IsWall(x + stepX, z + stepZ) || stepX * stepZ != 0 && plan.IsWall(x + stepX, z) && plan.IsWall(x, z + stepZ)) continue;
                                var next = new Vector3(x + stepX, 0f, z + stepZ);
                                var corner = MovementService.CornerBetween(new GridPosition(x, z), new GridPosition(x + stepX, z + stepZ), town);
                                var turn = corner.HasValue ? new Vector3(corner.Value.X, 0f, corner.Value.Y) : next;
                                if (InTheWay(spot, turn, 0.1f).Concat(InTheWay(turn, next, 0.1f)).Contains("Wall")) Say($"the step from {x}, {z} by {stepX}, {stepZ} leads through a wall");
                            }
                            bool aside = HouseShape.IsInSideRoom(house, inX, inZ, 0.1f);
                            if (aside && sideRoom || !aside && reached) continue;
                            if (aside) sideRoom = true; else reached = true;
                            routes++;
                            if (MovementService.RouteToward(step, new GridPosition(x, z), town).Outcome == MovementStepOutcome.NoRoute) Say($"no way from the street to {x}, {z}");
                        }
                    if (house.WingSide != 0 && !sideRoom) Say("nobody can stand in the side room");
                    if (upper >= 0)
                        foreach (var cell in plan.Room(upper))
                        {
                            uppers++;
                            var spot = new Vector3(cell.X, HouseStair.Storey, cell.Y);
                            var things = InTheWay(spot, spot, 0.24f).Where(name => name.StartsWith("W")).Concat(InTheWay(spot, spot, 0.12f)).Distinct().ToList();
                            if (things.Count > 0) Say($"upstairs the plan is open at {cell}, where {string.Join(", ", things)} stands");
                            if (!Physics.Raycast(spot + Vector3.up, Vector3.down, out var boards, 1.2f) || Mathf.Abs(boards.point.y - HouseStair.Storey - HouseShape.FloorTop) > 0.01f) Say($"upstairs there is no floor at {cell}");
                            if (MovementService.RouteToward(step, cell, town).Outcome == MovementStepOutcome.NoRoute) Say($"no way from the street up to {cell}");
                        }
                    foreach (var berth in plan.Berths(i))
                        if (HouseShape.IsInSideRoom(house, berth.X - house.OriginX, berth.Z - house.OriginZ, 0f))
                        {
                            sideBeds++;
                            if (MovementService.RouteToward(step, berth.Beside, town).Outcome == MovementStepOutcome.NoRoute) Say("no way to the bed in the side room");
                        }

                    foreach (var part in land.GetComponentsInChildren<MeshFilter>())
                        if (!LooksOutward(part.sharedMesh)) Say(part.name + " is drawn inside out");
                    var above = land.GetComponentsInChildren<Renderer>();
                    foreach (var crown in above.Where(r => r.name is "BellPost" or "Lantern"))
                        if (crown.bounds.min.y > above.Where(r => r.name is "Roof" or "RoofSlope").Max(r => r.bounds.max.y) + 0.01f) Say(crown.name + " hangs in the air");
                    foreach (var pair in SurfacesInOnePlane(land, house)) planes[pair] = planes.TryGetValue(pair, out int n) ? n + 1 : 1;
                    Object.DestroyImmediate(land);
                }
            }
            TestContext.WriteLine($"seed {seed}, {(shortAdventure ? "short adventure" : "large world")}: {houses} houses, {side} side rooms ({sideBeds} with a bed), {back} back rooms, "
                + $"{windows} windows, {cells} cells, {uppers} upstairs, and {routes} ways tried, {wrong.Count} contradictions, {planes.Count} kinds of shared planes");
            Assert.That(side, Is.GreaterThan(0));
            Assert.That(wrong, Is.Empty, string.Join("\n", wrong.Take(12)));
            Assert.That(planes, Is.Empty, "surfaces that flicker: " + string.Join("; ", planes.Select(p => $"{p.Key} ({p.Value})")));
        }

        /// <summary>One sees the near side of a thing. Drawn inside out it shows its far side, lit from the wrong direction.</summary>
        [Test]
        public void WhatStandsOnAShelf_IsSeenFromOutside()
        {
            var shelf = new GameObject("Shelf");
            foreach (string item in new[] { "wheat", "rye_bread", "whetstone", "torch", "healing_draught", "salt", "iron_sword", "something nobody has drawn" })
                Assert.That(LooksOutward(RuntimeGoods.Build(shelf.transform, item).GetComponent<MeshFilter>().sharedMesh), Is.True, item);
            Object.DestroyImmediate(shelf);
        }

        // A closed body seen from outside holds room. Goods stand on theirs and have no underside, so it is counted from there.
        private static bool LooksOutward(Mesh mesh)
        {
            var corners = mesh.vertices;
            var normals = mesh.normals;
            var sides = mesh.triangles;
            var foot = new Vector3(mesh.bounds.center.x, mesh.bounds.min.y, mesh.bounds.center.z);
            float room = 0f;
            for (int i = 0; i < sides.Length; i += 3)
            {
                Vector3 a = corners[sides[i]] - foot, b = corners[sides[i + 1]] - foot, c = corners[sides[i + 2]] - foot;
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), normals[sides[i]]) < 0f) return false; // the light would fall on the other side
                room += Vector3.Dot(a, Vector3.Cross(b, c));
            }
            return room > 0f;
        }

        // The street is level at zero. Upper sides count, they are what one looks down on.
        private static IEnumerable<string> SurfacesInOnePlane(GameObject land, BuildingPlacement house)
        {
            var boxes = new List<(string Name, Bounds Box)> { ("the ground", new Bounds(new Vector3(house.OriginX, -0.5f, house.OriginZ), new Vector3(30f, 1f, 30f))) };
            foreach (var part in land.GetComponentsInChildren<MeshFilter>())
            {
                if (part.name.EndsWith("Slope")) continue; // no side of it is level
                var corners = part.sharedMesh.vertices; // twenty-four to a box
                for (int first = 0; first < corners.Length; first += 24)
                {
                    var box = new Bounds(part.transform.TransformPoint(corners[first]), Vector3.zero);
                    for (int i = 1; i < 24; i++) box.Encapsulate(part.transform.TransformPoint(corners[first + i]));
                    boxes.Add((part.name, box));
                }
            }
            for (int i = 0; i < boxes.Count; i++)
                for (int j = i + 1; j < boxes.Count; j++)
                {
                    var (a, b) = (boxes[i].Box, boxes[j].Box);
                    if (Mathf.Abs(a.max.y - b.max.y) > 0.004f) continue;
                    float across = Mathf.Min(a.max.x, b.max.x) - Mathf.Max(a.min.x, b.min.x), along = Mathf.Min(a.max.z, b.max.z) - Mathf.Max(a.min.z, b.min.z);
                    if (across > 0.005f && along > 0.005f) yield return string.Join(" and ", new[] { boxes[i].Name, boxes[j].Name }.OrderBy(n => n));
                }
        }
    }
}
#endif
