using System;
using EmberCrpg.Domain.Actors;

namespace EmberCrpg.Simulation.WorldDirector
{
    /// <summary>
    /// The stair of a house with two floors. It begins one step inside, beside the door, and climbs along the side wall to the
    /// back. What is built, what is walked and how high somebody stands on it is read here. As in HouseShape: metres from the
    /// middle of the house, depth grows toward the door.
    /// </summary>
    public readonly struct HouseStair
    {
        /// <summary>From one floor to the next, and how high the walls of the upper one are.</summary>
        public const float Storey = 2.9f, Upstairs = 2.5f;
        /// <summary>The boards of the upper floor hang that far below it: the ceiling one sees from the taproom.</summary>
        public const float Boards = 0.14f;
        /// <summary>The opening over it begins that far before its lowest step, or one would meet the boards with one's head.</summary>
        public const float Headroom = 0.5f;
        /// <summary>A house needs that much depth, or the stair would run into its inner wall.</summary>
        public const float Depth = 7.4f;
        /// <summary>Cells it lies on, a metre each, and steps on every one of them.</summary>
        public const int Cells = 3, StepsPerCell = 4;

        private readonly BuildingPlacement _house;

        public HouseStair(BuildingPlacement house)
        {
            _house = house;
            Hand = house.Stair;
            HouseShape.Measure(house, 0f, 0f, out _, out _, out float halfDepth, out float halfSide);
            // People walk on whole cells, so it lies where the last of them before the wall do.
            bool alongX = house.DoorX != 0;
            Foot = Last(alongX ? house.OriginX : house.OriginZ, house.DoorX + house.DoorZ, halfDepth) - 0.5f;
            Side = Last(alongX ? house.OriginZ : house.OriginX, Hand, halfSide) * Hand;
            Wall = (halfSide - TownPlan.WallThickness / 2f) * Hand;
        }

        // From the middle of the house to the outermost cell on that side one can stand on.
        private static float Last(float middle, int hand, float half)
            => (float)(hand > 0 ? Math.Ceiling(middle + half - TownPlan.HalfCell) - 1d - middle : middle - (Math.Floor(middle - half + TownPlan.HalfCell) + 1d));

        /// <summary>The side of the house it lies at, 1 or -1.</summary>
        public int Hand { get; }
        /// <summary>The middle of the way up it, its open edge, and the wall at the other.</summary>
        public float Side { get; }
        public float Edge => Side - 0.5f * Hand;
        public float Wall { get; }
        /// <summary>The depth at which its lowest step begins, and at which one is up.</summary>
        public float Foot { get; }
        public float Head => Foot - Cells;

        /// <summary>The cell before it for 0, one of its own up to three, and for four the first one of the upper floor. Aside counts
        /// from there into the room.</summary>
        public GridPosition Cell(int number, int floor, int aside = 0)
        {
            var (x, z) = HouseShape.Place(_house, Foot + 0.5f - number, Side - aside * Hand);
            return new GridPosition((int)Math.Round(_house.OriginX + x), (int)Math.Round(_house.OriginZ + z), floor);
        }

        /// <summary>On its steps, seen from above.</summary>
        public bool IsOn(float x, float z)
        {
            HouseShape.Measure(_house, x, z, out float depth, out float side, out _, out _);
            return depth <= Foot && depth >= Head && side * Hand >= Edge * Hand;
        }

        /// <summary>Upstairs, where the railing runs round the opening.</summary>
        public bool IsRailing(float x, float z)
        {
            HouseShape.Measure(_house, x, z, out float depth, out float side, out _, out _);
            float off = (Side - side) * Hand;
            return off > 0.5f && off < 1.5f && depth < Foot && depth > Head || off <= 1.5f && depth >= Foot;
        }

        /// <summary>How high over the lower floor somebody stands who is upstairs or on the way there.</summary>
        public float HeightAt(float x, float z)
        {
            if (!IsOn(x, z)) return Storey;
            HouseShape.Measure(_house, x, z, out float depth, out _, out _, out _);
            return Storey * Math.Max(0f, Math.Min(1f, (Foot - depth) / Cells));
        }

        /// <summary>It as a piece of furniture on the lower floor: nobody walks there.</summary>
        public HousePiece Below
        {
            get
            {
                var (x, z) = HouseShape.Place(_house, Foot - Cells / 2f, Side);
                return _house.DoorX != 0 ? new HousePiece(HouseThing.Stair, x, z, Cells, 0.9f) : new HousePiece(HouseThing.Stair, x, z, 0.9f, Cells);
            }
        }
    }
}
