using System;

// Design note:
// GridPosition is Sprint 1's deterministic room-space coordinate.
// Inputs: integer x/y coordinates and discrete movement deltas.
// Outputs: immutable grid positions plus distance helpers.
// Bible reference: ARCHITECTURE.md implementation order movement, PRD FR-01/FR-03.
namespace EmberCrpg.Domain.Actors
{
    /// <summary>Immutable integer grid coordinate inside the vertical-slice room.</summary>
    public readonly struct GridPosition : IEquatable<GridPosition>
    {
        /// <summary>Two cells of one house over each other are at least that far apart: nobody reaches, sees or strikes through a
        /// ceiling. Whoever is upstairs is still in the town.</summary>
        public const int FloorsApart = 24;

        public GridPosition(int x, int y, int floor = 0)
        {
            X = x;
            Y = y;
            Floor = floor;
        }

        public int X { get; }
        public int Y { get; }
        /// <summary>0 on the ground, 1 up the stair of a house.</summary>
        public int Floor { get; }

        public GridPosition Translate(int deltaX, int deltaY)
        {
            return new GridPosition(X + deltaX, Y + deltaY, Floor);
        }

        /// <summary>So far from here, and on the floor the other one names.</summary>
        public GridPosition Plus(GridPosition offset) => new GridPosition(X + offset.X, Y + offset.Y, offset.Floor);

        /// <summary>The same spot on that floor.</summary>
        public GridPosition On(int floor) => new GridPosition(X, Y, floor);

        public int ManhattanDistanceTo(GridPosition other)
        {
            return Math.Abs(X - other.X) + Math.Abs(Y - other.Y) + (Floor == other.Floor ? 0 : FloorsApart);
        }

        // Canonical 8-way (Chebyshev / chessboard) distance — the ONE home for grid stepping cost.
        public int ChebyshevDistanceTo(GridPosition other)
        {
            var dx = Math.Abs((long)X - other.X);
            var dy = Math.Abs((long)Y - other.Y);
            var distance = Math.Max(Math.Max(dx, dy), Floor == other.Floor ? 0 : FloorsApart);
            // Preserve the existing int API without wrapping opposite int boundaries into
            // a false one-cell arrival. Values beyond the representable contract fail safe
            // as "maximally far".
            return distance > int.MaxValue ? int.MaxValue : (int)distance;
        }

        public bool Equals(GridPosition other)
        {
            return X == other.X && Y == other.Y && Floor == other.Floor;
        }

        public override bool Equals(object obj)
        {
            return obj is GridPosition other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(X, Y) + Floor;
        }

        public override string ToString()
        {
            return Floor == 0 ? $"({X},{Y})" : $"({X},{Y} up {Floor})";
        }
    }
}
