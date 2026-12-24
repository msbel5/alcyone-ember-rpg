using System;
using EmberCrpg.Domain.Actors;

namespace EmberCrpg.Domain.Overland
{
    /// <summary>
    /// A spot of the world: a tile of the map and the metres from its middle, east and north. This is the one place
    /// where the map, the grid of the simulation and walkable land are turned into each other. The grid counts every
    /// metre, 40,000 to a tile. Inside a tile it grows to the north like the land does, while the rows of the map are
    /// counted from the north. The map is round from west to east and ends in the north and in the south.
    /// </summary>
    public readonly struct WorldSpot : IEquatable<WorldSpot>
    {
        public const int TileMetres = 40000;
        private const int Half = TileMetres / 2;

        public WorldSpot(int x, int y, double east = 0d, double north = 0d)
        {
            X = x;
            Y = y;
            East = east;
            North = north;
        }

        public int X { get; }
        public int Y { get; }
        public double East { get; }
        public double North { get; }
        public GridPosition Tile => new GridPosition(X, Y);

        /// <summary>The cell of the simulation's grid in which this spot lies.</summary>
        public GridPosition Cell => new GridPosition(X * TileMetres + Half + (int)Math.Round(East), Y * TileMetres + Half + (int)Math.Round(North));

        public static WorldSpot At(GridPosition cell)
        {
            int x = Floor(cell.X), y = Floor(cell.Y);
            return new WorldSpot(x, y, cell.X - x * TileMetres - Half, cell.Y - y * TileMetres - Half);
        }

        /// <summary>The spot that many metres further, in the next tile when the border lies between.</summary>
        public WorldSpot Moved(double east, double north, OverlandMap map)
        {
            double e = East + east + Half, n = North + north + Half;
            int right = (int)Math.Floor(e / TileMetres), up = (int)Math.Floor(n / TileMetres);
            int x = Wrap(X + right, map.Width), y = Y - up;
            e -= right * (double)TileMetres;
            n -= up * (double)TileMetres;
            if (y < 0) { y = 0; n = TileMetres - 1; }
            if (y >= map.Height) { y = map.Height - 1; n = 0; }
            return new WorldSpot(x, y, e - Half, n - Half);
        }

        /// <summary>Metres from here to there, the shorter way round.</summary>
        public (double East, double North) To(WorldSpot other, OverlandMap map)
        {
            int tiles = Wrap(other.X - X + map.Width / 2, map.Width) - map.Width / 2;
            return (tiles * (double)TileMetres + other.East - East, (Y - other.Y) * (double)TileMetres + other.North - North);
        }

        public double MetresTo(WorldSpot other, OverlandMap map)
        {
            var (east, north) = To(other, map);
            return Math.Sqrt(east * east + north * north);
        }

        public static int Wrap(int x, int width) => ((x % width) + width) % width;

        private static int Floor(int metres) => (int)Math.Floor(metres / (double)TileMetres);

        public bool Equals(WorldSpot other) => X == other.X && Y == other.Y && East.Equals(other.East) && North.Equals(other.North);
        public override bool Equals(object obj) => obj is WorldSpot other && Equals(other);
        public override int GetHashCode() => Cell.GetHashCode();
        public override string ToString() => FormattableString.Invariant($"tile {X},{Y} {East:0} m east {North:0} m north");
    }
}
