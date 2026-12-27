using System;
using System.Collections.Generic;

namespace EmberCrpg.Simulation.WorldDirector
{
    /// <summary>What a wall leaves open in its middle.</summary>
    public enum WallGap { None, Entrance, SideRoom, BackRoom, Window }

    /// <summary>One straight wall of a house with at most one gap, in metres from the middle of the house.</summary>
    public readonly struct HouseWall
    {
        public HouseWall(int number, float x, float z, int outX, int outZ, float length, float height, WallGap gap, float gapAt = 0f)
        {
            GapAt = gapAt;
            Number = number;
            X = x;
            Z = z;
            OutX = outX;
            OutZ = outZ;
            Length = length;
            Height = height;
            Gap = gap;
        }

        /// <summary>Which wall of its house this is. The door or the window in it goes by this number in a save.</summary>
        public int Number { get; }
        public float X { get; }
        public float Z { get; }

        /// <summary>The way out through it: one of these is 1 or -1, the other 0.</summary>
        public int OutX { get; }
        public int OutZ { get; }
        public float Length { get; }
        public float Height { get; }
        public WallGap Gap { get; }
        /// <summary>The middle of the gap, metres along the wall from its own middle.</summary>
        public float GapAt { get; }
        public float GapX => X + (AlongX ? GapAt : 0f);
        public float GapZ => Z + (AlongX ? 0f : GapAt);

        public bool AlongX => OutZ != 0;
        public float GapWidth => Gap == WallGap.None ? 0f : Gap == WallGap.Window ? HouseShape.WindowWidth
            : Gap == WallGap.BackRoom ? TownPlan.InnerDoorWidth : TownPlan.DoorWidth;
        public float GapBottom => Gap == WallGap.Window ? HouseShape.WindowSill : 0f;
        public float GapTop => Gap == WallGap.None ? 0f : Gap == WallGap.Window ? HouseShape.WindowTop
            : HouseShape.DoorHeight;
    }

    /// <summary>
    /// The walls of a house and the gaps in them. What is built, what is walked and what is looked through is read
    /// here, so a window can never hang in a doorway. Depth grows from the middle of the house toward its door,
    /// side runs across it.
    /// </summary>
    public static class HouseShape
    {
        /// <summary>Over a body of 1.85 there is room for the step it takes on the sill, or its head stops it there.</summary>
        public const float DoorHeight = 2.35f;
        public const float WindowWidth = 1.2f, WindowSill = 1f, WindowTop = 2.1f;
        /// <summary>Upper side of the boards one stands on, over the level ground of the town.</summary>
        public const float FloorTop = 0.06f;

        public const int Front = 0, Back = 1, Right = 2, Left = 3, Inner = 4, SideEnd = 5, SideNear = 6, SideFar = 7;

        public static List<HouseWall> Walls(BuildingPlacement house)
        {
            const float thick = TownPlan.WallThickness;
            Measure(house, 0f, 0f, out _, out _, out float halfDepth, out float halfSide);
            var walls = new List<HouseWall>();

            // The walls in front and at the back close the corners, the others stand between them.
            Add(Front, halfDepth, 0f, 1, 0, halfSide * 2f + thick, house.Height, house.Floor == 0 ? WallGap.Entrance : WallGap.Window);
            Add(Back, -halfDepth, 0f, -1, 0, halfSide * 2f + thick, house.Height, WallGap.Window);
            float aside = SideDoorDepth(house) * (house.DoorX + house.DoorZ);
            Add(Right, 0f, halfSide, 0, 1, halfDepth * 2f - thick, house.Height, house.WingSide > 0 ? WallGap.SideRoom : house.Stair > 0 ? WallGap.None : WallGap.Window, house.WingSide > 0 ? aside : 0f);
            Add(Left, 0f, -halfSide, 0, -1, halfDepth * 2f - thick, house.Height, house.WingSide < 0 ? WallGap.SideRoom : house.Stair < 0 ? WallGap.None : WallGap.Window, house.WingSide < 0 ? aside : 0f);
            if (house.HasBackRoom)
                Add(Inner, -halfDepth * 2f * TownPlan.BackRoomDepth, 0f, -1, 0, halfSide * 2f - thick, house.Height, WallGap.BackRoom);
            if (house.WingSide == 0) return walls;

            float far = halfSide * 2f * TownPlan.WingReach, span = halfDepth * TownPlan.WingSpan, height = SideRoomHeight(house);
            Add(SideEnd, 0f, far * house.WingSide, 0, house.WingSide, span * 2f + thick, height, WallGap.Window);
            Add(SideNear, span, (halfSide + far) / 2f * house.WingSide, 1, 0, far - halfSide - thick, height, WallGap.None);
            Add(SideFar, -span, (halfSide + far) / 2f * house.WingSide, -1, 0, far - halfSide - thick, height, WallGap.None);
            return walls;

            void Add(int number, float depth, float side, int outDepth, int outSide, float length, float high, WallGap gap, float gapAt = 0f)
            {
                var (x, z) = Place(house, depth, side);
                var (outX, outZ) = Place(house, outDepth, outSide);
                walls.Add(new HouseWall(number, x, z, (int)outX, (int)outZ, length, high, gap, gapAt));
            }
        }

        /// <summary>How far from the middle of the wall, toward the street, the way into the side room lies. With a back room
        /// behind it, one has to get past the wall of that.</summary>
        public static float SideDoorDepth(BuildingPlacement house) => house.HasBackRoom ? 0.25f : 0f;

        /// <summary>Lower than the house it leans on, but never lower than its doorway.</summary>
        public static float SideRoomHeight(BuildingPlacement house) => Math.Max(house.Height * 0.62f, DoorHeight + 0.1f);

        /// <summary>Within the four walls round the middle, that far from the middle of each.</summary>
        public static bool IsInMainRoom(BuildingPlacement house, float x, float z, float clear)
        {
            Measure(house, x, z, out float depth, out float side, out float halfDepth, out float halfSide);
            return Math.Abs(depth) < halfDepth - clear && Math.Abs(side) < halfSide - clear;
        }

        /// <summary>In the side room, that far from the middle of each wall round it.</summary>
        public static bool IsInSideRoom(BuildingPlacement house, float x, float z, float clear)
        {
            Measure(house, x, z, out float depth, out float side, out float halfDepth, out float halfSide);
            float along = side * house.WingSide;
            return house.WingSide != 0 && along >= halfSide + clear && along < halfSide * 2f * TownPlan.WingReach - clear
                && Math.Abs(depth) < halfDepth * TownPlan.WingSpan - clear;
        }

        public static bool IsInside(BuildingPlacement house, float x, float z, float clear)
            => IsInMainRoom(house, x, z, clear) || IsInSideRoom(house, x, z, clear);

        /// <summary>True when no wall lies between two spots, in metres from the middle of the house. One reaches through a
        /// doorway, whether its door is open or not, and never through a window.</summary>
        public static bool IsOpenBetween(BuildingPlacement house, float fromX, float fromZ, float toX, float toZ)
        {
            foreach (var wall in Walls(house))
            {
                float from = wall.AlongX ? fromZ - wall.Z : fromX - wall.X, to = wall.AlongX ? toZ - wall.Z : toX - wall.X;
                if (from * to >= 0f) continue; // both on the same side
                float share = from / (from - to);
                float along = wall.AlongX ? fromX + (toX - fromX) * share - wall.X : fromZ + (toZ - fromZ) * share - wall.Z;
                if (Math.Abs(along) > wall.Length / 2f) continue; // round its end
                if (wall.Gap == WallGap.None || wall.Gap == WallGap.Window || Math.Abs(along - wall.GapAt) > wall.GapWidth / 2f) return false;
            }
            return true;
        }

        /// <summary>Where a spot lies in the house, and how far its walls are from its middle.</summary>
        public static void Measure(BuildingPlacement house, float x, float z,
            out float depth, out float side, out float halfDepth, out float halfSide)
        {
            bool alongX = house.DoorX != 0;
            depth = alongX ? x * house.DoorX : z * house.DoorZ;
            side = alongX ? z : x;
            halfDepth = (alongX ? house.SizeX : house.SizeZ) / 2f;
            halfSide = (alongX ? house.SizeZ : house.SizeX) / 2f;
        }

        /// <summary>The other way round: from depth and side to metres in the town.</summary>
        public static (float X, float Z) Place(BuildingPlacement house, float depth, float side)
            => house.DoorX != 0 ? (depth * house.DoorX, side) : (side, depth * house.DoorZ);
    }
}
