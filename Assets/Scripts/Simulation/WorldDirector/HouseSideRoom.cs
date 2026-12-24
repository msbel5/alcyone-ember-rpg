using System;
using System.Collections.Generic;

namespace EmberCrpg.Simulation.WorldDirector
{
    /// <summary>
    /// What the room beside a house is for: a bed where one can be reached, else a store. Which cells of it one can
    /// stand on belongs here too. The way in from the main room stays free.
    /// </summary>
    public static class HouseSideRoom
    {
        /// <summary>A small room: people stand nearer to its walls than in the main one.</summary>
        public const float Clear = 0.4f;

        private const float BedLength = 1.8f, BedWidth = 0.95f, Crate = 0.72f, Gap = 0.05f;
        private const float Body = 0.75f; // that much floor lets a body in and round again

        /// <param name="store">The workshop keeps its goods there, even where a bed would fit.</param>
        public static List<HousePiece> Things(BuildingPlacement house, bool store)
        {
            var things = new List<HousePiece>();
            if (house.WingSide == 0) return things;
            HouseShape.Measure(house, 0f, 0f, out _, out _, out float halfDepth, out float halfSide);
            const float half = TownPlan.WallThickness / 2f;
            float end = halfSide * 2f * TownPlan.WingReach - half - Gap, near = halfSide + half; // from the far wall to the doorway
            float wide = halfDepth * TownPlan.WingSpan * 2f - TownPlan.WallThickness;

            if (!store && wide >= BedLength + Gap * 2f && end - BedWidth - near >= Body)
            {
                things.Add(Piece(HouseThing.Bed, 0f, end - BedWidth / 2f, BedLength, BedWidth));
                if (FreeAhead(house, things) > 0) return things;
                things.Clear();
            }
            // A crate in the corner that leaves more of the way in free, and one in the other if both can stand there.
            HousePiece InCorner(int hand) => Piece(HouseThing.Crate, hand * (wide / 2f - Gap - Crate / 2f), end - Crate / 2f, Crate, Crate);
            int right = FreeAhead(house, new List<HousePiece> { InCorner(1) }), left = FreeAhead(house, new List<HousePiece> { InCorner(-1) });
            if (Math.Max(left, right) == 0) return things;
            things.Add(InCorner(right >= left ? 1 : -1));
            if (wide < Crate * 2f + Body + Gap * 2f) return things;
            things.Add(InCorner(right >= left ? -1 : 1));
            if (FreeAhead(house, things) < Math.Max(left, right)) things.RemoveAt(1);
            return things;

            HousePiece Piece(HouseThing thing, float depth, float along, float acrossDepth, float acrossSide)
            {
                var (x, z) = HouseShape.Place(house, depth, along * house.WingSide);
                return house.DoorX != 0 ? new HousePiece(thing, x, z, acrossDepth, acrossSide) : new HousePiece(thing, x, z, acrossSide, acrossDepth);
            }
        }

        /// <summary>Floor of the side room one can stand on, or the way through the wall into it.</summary>
        public static bool IsFloor(BuildingPlacement house, float x, float z)
        {
            if (house.WingSide == 0) return false;
            HouseShape.Measure(house, x, z, out float depth, out float side, out _, out float halfSide);
            float along = side * house.WingSide;
            if (along <= halfSide + TownPlan.HalfCell) return along >= halfSide - TownPlan.HalfCell && IsAhead(house, depth);
            return HouseShape.IsInSideRoom(house, x, z, Clear);
        }

        /// <summary>The lane across the main room to that doorway. A bed may stand near it, but one gets past.</summary>
        public static bool IsWayIn(BuildingPlacement house, float x, float z)
        {
            if (house.WingSide == 0) return false;
            HouseShape.Measure(house, x, z, out float depth, out float side, out _, out float halfSide);
            float along = side * house.WingSide;
            return along >= 0f && along <= halfSide + TownPlan.HalfCell && IsAhead(house, depth);
        }

        private static bool IsAhead(BuildingPlacement house, float depth) => Math.Abs(depth - HouseShape.SideDoorDepth(house)) <= TownPlan.HalfCell;

        // Cells of the room straight ahead of its doorway. Whoever goes in there, or lies down, needs one to stand on.
        private static int FreeAhead(BuildingPlacement house, List<HousePiece> things)
        {
            var (toX, toZ) = HouseShape.Place(house, 0f, house.WingSide * Math.Max(house.SizeX, house.SizeZ) * 0.78f);
            int middleX = (int)Math.Round(house.OriginX + toX), middleZ = (int)Math.Round(house.OriginZ + toZ), free = 0;
            for (int cellX = middleX - 3; cellX <= middleX + 3; cellX++)
                for (int cellZ = middleZ - 3; cellZ <= middleZ + 3; cellZ++)
                {
                    float x = cellX - house.OriginX, z = cellZ - house.OriginZ;
                    HouseShape.Measure(house, x, z, out float depth, out _, out _, out _);
                    if (IsAhead(house, depth) && HouseShape.IsInSideRoom(house, x, z, Clear) && !things.Exists(thing => TownPlan.IsUnder(thing, x, z))) free++;
                }
            return free;
        }
    }
}
