using System;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.WorldDirector;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// Builds one house of a plan: the walls with the gaps <see cref="HouseShape"/> leaves in them, floors, roofs and
    /// the silhouette that sets it off from its neighbours. Doors, windows and furniture are the business of
    /// <see cref="RuntimeHouseFittings"/>.
    /// </summary>
    public static class RuntimeBuildingBuilder
    {
        private const float Thick = TownPlan.WallThickness;
        private const float PictureMetres = 2.4f; // of wall that one wall picture covers
        private const float StepHeight = 0.25f; // a foot gets up 0.3

        /// <param name="groundAt">Height of the land under a spot of the town, seen from the middle of the house. Level when null.</param>
        /// <param name="town">Whose town it is, so that doors and chests know their address. 0 in a scene without a world.</param>
        public static GameObject Build(Transform parent, TownPlan plan, int index, Func<float, float, float> groundAt = null, ulong town = 0UL)
        {
            var root = Shell(parent, plan, index, groundAt);
            Fit(root.transform, plan, index, town);
            return root;
        }

        /// <summary>Walls, floors and roof: what one sees of it from the street.</summary>
        public static GameObject Shell(Transform parent, TownPlan plan, int index, Func<float, float, float> groundAt)
        {
            var house = plan.Buildings[index];
            var root = new GameObject("Building");
            root.transform.SetParent(parent, worldPositionStays: false);
            root.transform.localPosition = new Vector3(house.OriginX, house.Floor * HouseStair.Storey, house.OriginZ);
            root.AddComponent<BuildingAccessibilityVolume>().Configure(house, margin: 0.9f);

            var wall = house.Style != null ? RuntimeWallPictures.Of(house.MaterialIndex) : RuntimeMaterialPalette.House(RuntimeMaterialPalette.WallTextureId(house.MaterialIndex),
                RuntimeMaterialPalette.WallColor(house.MaterialIndex), 1f / PictureMetres);
            var batch = new RuntimeBoxBatch();
            foreach (var piece in HouseShape.Walls(house)) AddWall(batch, piece, wall);
            AddFloors(batch, house, groundAt, wall);
            if (house.Style == null) AddRoofs(batch, house, wall);
            else RuntimeRoofs.Add(batch, house, plan.UseOf(plan.GroundOf(index)), wall);
            batch.Build(root.transform);
            return root;
        }

        /// <summary>Door, windows, light and everything in its rooms. Of a ruin nothing is left of that.</summary>
        public static void Fit(Transform root, TownPlan plan, int index, ulong town)
        {
            var house = plan.Buildings[index];
            if (plan.UseOf(index) == HouseUse.Ruin) return;
            var walls = HouseShape.Walls(house);
            RuntimeHouseFittings.Furnish(root, plan.Things(index), town, house);
            if (house.Floor == 0) RuntimeHouseFittings.AddDoor(root, walls[HouseShape.Front], new FixtureId(town, house.Address, FixtureKind.Door, HouseShape.Front));
            foreach (var piece in walls)
                if (piece.Gap == WallGap.Window) RuntimeHouseFittings.AddWindow(root, piece, new FixtureId(town, house.Address, FixtureKind.Window, piece.Number));
            RuntimeHouseFittings.AddHearth(root, house);
            if (plan.HasCounter(index)) RuntimeShelves.Hang(root, house, index);
        }

        // Full height beside the gap, and what is under a window and over any gap.
        private static void AddWall(RuntimeBoxBatch batch, HouseWall wall, Material stone)
        {
            if (wall.Gap == WallGap.None)
            {
                Piece(0f, wall.Length, 0f, wall.Height);
                return;
            }
            float end = wall.Length / 2f, from = wall.GapAt - wall.GapWidth / 2f, to = wall.GapAt + wall.GapWidth / 2f;
            Piece((from - end) / 2f, from + end, 0f, wall.Height);
            Piece((to + end) / 2f, end - to, 0f, wall.Height);
            if (wall.GapBottom > 0f) Piece(wall.GapAt, wall.GapWidth, 0f, wall.GapBottom);
            if (wall.Height > wall.GapTop) Piece(wall.GapAt, wall.GapWidth, wall.GapTop, wall.Height);

            void Piece(float along, float length, float bottom, float top) => batch.Add("Wall",
                new Vector3(wall.X + (wall.AlongX ? along : 0f), (bottom + top) / 2f, wall.Z + (wall.AlongX ? 0f : along)),
                wall.AlongX ? new Vector3(length, top - bottom, Thick) : new Vector3(Thick, top - bottom, length), stone);
        }

        private static void AddFloors(RuntimeBoxBatch batch, BuildingPlacement house, Func<float, float, float> groundAt, Material stone)
        {
            HouseShape.Measure(house, 0f, 0f, out _, out _, out float halfDepth, out float halfSide);
            var boards = RuntimeMaterialPalette.Solid(new Color(0.42f, 0.31f, 0.19f));
            if (house.Floor != 0)
            {
                RuntimeStairs.AddUpperFloor(batch, house, boards);
                return;
            }
            if (house.Stair != 0) RuntimeStairs.AddSteps(batch, house);
            var sill = RuntimeMaterialPalette.Solid(new Color(0.31f, 0.27f, 0.22f));
            const float half = Thick / 2f, floor = HouseShape.FloorTop, sillTop = HouseShape.FloorTop - 0.015f;
            Slab("Floor", boards, -halfDepth + half, halfDepth - half, -halfSide + half, halfSide - half, 0f, floor);
            // Lower than the boards and higher than the street, so no two of the three ever lie in one plane.
            Slab("DoorstepSill", sill, halfDepth - half, halfDepth + half + 0.04f, -TownPlan.DoorWidth / 2f, TownPlan.DoorWidth / 2f, -0.05f, sillTop);
            if (house.WingSide != 0)
            {
                float far = halfSide * 2f * TownPlan.WingReach, span = halfDepth * TownPlan.WingSpan;
                Slab("SideFloor", boards, -span + half, span - half, (halfSide + half) * house.WingSide, (far - half) * house.WingSide, 0f, floor);
                float middle = HouseShape.SideDoorDepth(house);
                Slab("DoorstepInside", sill, middle - TownPlan.DoorWidth / 2f, middle + TownPlan.DoorWidth / 2f, (halfSide - half) * house.WingSide, (halfSide + half) * house.WingSide, 0f, sillTop);
            }

            // Where the street lies lower than the house, steps lead down to it.
            float drop = 0f;
            for (int step = 0; step < 8; step++)
            {
                float begin = halfDepth + half + 0.04f + step * 0.32f;
                var (x, z) = HouseShape.Place(house, begin + 0.16f, 0f);
                float street = groundAt == null ? 0f : groundAt(x, z);
                drop -= StepHeight;
                if (street > drop + StepHeight - 0.02f) break; // the last step already lies that low
                Slab("Doorstep" + step, sill, begin, begin + 0.32f, -TownPlan.DoorWidth / 2f, TownPlan.DoorWidth / 2f, street - 0.3f, Mathf.Max(drop, street + 0.03f));
            }

            void Slab(string name, Material material, float depthFrom, float depthTo, float sideFrom, float sideTo, float bottom, float top)
            {
                var (x, z) = HouseShape.Place(house, (depthFrom + depthTo) / 2f, (sideFrom + sideTo) / 2f);
                var (sizeX, sizeZ) = HouseShape.Place(house, depthTo - depthFrom, sideTo - sideFrom);
                batch.Add(name, new Vector3(x, (bottom + top) / 2f, z), new Vector3(Mathf.Abs(sizeX), top - bottom, Mathf.Abs(sizeZ)), material);
            }
        }

        private static void AddRoofs(RuntimeBoxBatch batch, BuildingPlacement house, Material stone)
        {
            string picture = RuntimeMaterialPalette.RoofTextureId(house.MaterialIndex);
            var tiles = RuntimeMaterialPalette.House(picture, new Color(0.55f, 0.48f, 0.40f), 1f / 3.2f);
            var ridge = RuntimeMaterialPalette.House(picture, new Color(0.50f, 0.44f, 0.37f), 1f / 3.2f);
            batch.Add("Roof", new Vector3(0f, house.Height + 0.06f, 0f), new Vector3(house.SizeX + 0.5f, 0.12f, house.SizeZ + 0.5f), tiles);
            batch.Add("RoofRidge", new Vector3(0f, house.Height + 0.42f, 0f), new Vector3(house.SizeX * 0.55f, 0.6f, house.SizeZ * 0.55f), ridge);

            uint roll = unchecked(((uint)(int)(house.OriginX * 8f) * 73856093u) ^ ((uint)(int)(house.OriginZ * 8f) * 19349663u)) | 1u;
            if ((roll & 3u) != 0u) // three houses of four
                batch.Add("Chimney", new Vector3(house.SizeX * 0.28f * (((roll >> 3) & 1u) == 0u ? 1f : -1f), house.Height + 0.95f, house.SizeZ * 0.18f),
                    new Vector3(0.45f, 1.3f, 0.45f), RuntimeMaterialPalette.Solid(new Color(0.34f, 0.30f, 0.28f)));

            uint look = house.Variation % 100u;
            if (house.WingSide != 0) AddSideRoof(batch, house, tiles);
            else if (look < 30u)
            {
                batch.Add("UpperStorey", new Vector3(0f, house.Height + 0.9f, 0f), new Vector3(house.SizeX * 0.78f, 1.8f, house.SizeZ * 0.78f), stone);
                batch.Add("UpperRoof", new Vector3(0f, house.Height + 1.86f, 0f), new Vector3(house.SizeX * 0.86f, 0.12f, house.SizeZ * 0.86f), tiles);
            }
            else if (look < 75u) AddAwning(batch, house);
        }

        private static void AddSideRoof(RuntimeBoxBatch batch, BuildingPlacement house, Material tiles)
        {
            HouseShape.Measure(house, 0f, 0f, out _, out _, out float halfDepth, out float halfSide);
            float near = halfSide + Thick / 2f, far = halfSide * 2f * TownPlan.WingReach + 0.28f; // it ends at the house and does not reach into it
            float width = halfDepth * TownPlan.WingSpan * 2f + 0.56f;
            var (x, z) = HouseShape.Place(house, 0f, (near + far) / 2f * house.WingSide);
            var size = house.DoorX != 0 ? new Vector3(width, 0.12f, far - near) : new Vector3(far - near, 0.12f, width);
            batch.Add("SideRoof", new Vector3(x, HouseShape.SideRoomHeight(house) + 0.06f, z), size, tiles);
        }

        private static void AddAwning(RuntimeBoxBatch batch, BuildingPlacement house)
        {
            var wood = RuntimeMaterialPalette.Solid(new Color(0.36f, 0.26f, 0.15f));
            var at = Entrance(house, out var outward) - new Vector3(house.OriginX, 0f, house.OriginZ);
            var lateral = new Vector3(outward.z, 0f, -outward.x);
            var across = new Vector3(Mathf.Abs(lateral.x), 0f, Mathf.Abs(lateral.z));
            var along = new Vector3(Mathf.Abs(outward.x), 0f, Mathf.Abs(outward.z));
            batch.Add("Awning", at + outward * 0.62f + new Vector3(0f, HouseShape.DoorHeight + 0.18f, 0f), across * 2.2f + along * 1.0f + new Vector3(0f, 0.08f, 0f), wood);
            for (int side = -1; side <= 1; side += 2)
                batch.Add("AwningPost", at + outward * 1.0f + lateral * (side * 0.98f) + new Vector3(0f, (HouseShape.DoorHeight + 0.14f) / 2f, 0f),
                    new Vector3(0.10f, HouseShape.DoorHeight + 0.14f, 0.10f), wood);
        }

        /// <summary>The middle of the doorway in the town, and the way out of it.</summary>
        public static Vector3 Entrance(BuildingPlacement house, out Vector3 outward)
        {
            outward = new Vector3(house.DoorX, 0f, house.DoorZ);
            return new Vector3(house.OriginX, 0f, house.OriginZ) + outward * (house.DoorX != 0 ? house.SizeX : house.SizeZ) * 0.5f;
        }
    }
}
