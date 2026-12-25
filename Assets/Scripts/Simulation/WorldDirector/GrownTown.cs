using System.Collections.Generic;
using EmberCrpg.Domain.Overland;

namespace EmberCrpg.Simulation.WorldDirector
{
    /// <summary>The way a town has grown. Its ground, its climate and the ways that lead there decide it.</summary>
    public enum TownShape { Row, Web, Grid, Branches, Shore, Terraces, Courts, Ring }

    /// <summary>What stands on the square beside the table, the well, the banner and the cart.</summary>
    public enum Landmark { None, Tree, Cross, Obelisk, Brazier, Anchor, Trough }

    /// <summary>What is known of the plan of a grown town besides its houses.</summary>
    public sealed class GrownTown
    {
        public TownShape Shape;
        public TownFacts Facts;
        /// <summary>For each house, in the order of the plan: what it is for, and the lane it stands on.</summary>
        public List<HouseUse> Uses = new List<HouseUse>();
        public List<int> LaneOf = new List<int>();
        public HashSet<int> Newcomers = new HashSet<int>();
        public List<Lane> Lanes = new List<Lane>();
        /// <summary>Quarter turns by which the things on the square stand otherwise than in an older town.</summary>
        public int SquareTurn;
        public Landmark Landmark;
        public (float X, float Z) Field;
        /// <summary>The pieces of the wall round it with its gates left out. An open town has none.</summary>
        public List<Lane> Wall = new List<Lane>();
        public bool WallOfStone;
        /// <summary>Why a plot was not built on, with how often. A town short of houses says so instead of trying for ever.</summary>
        public SortedDictionary<string, int> Refused = new SortedDictionary<string, int>(System.StringComparer.Ordinal);

        public const float GateHalf = 3.2f, WallHalf = 0.6f;

        /// <summary>Eight ways out, from the east by way of the north, without a sine that another machine might round otherwise.</summary>
        public static (float X, float Z) Side(int side) => Sides[side & 7];
        private const float Slant = 0.70710678f;
        private static readonly (float, float)[] Sides = { (1f, 0f), (Slant, Slant), (0f, 1f), (-Slant, Slant), (-1f, 0f), (-Slant, -Slant), (0f, -1f), (Slant, -Slant) };

        /// <summary>Whether that spot lies in the wall round the town. Its gates are where the roads go through.</summary>
        public bool IsInWall(float x, float z)
        {
            foreach (var piece in Wall) if (piece.MetresTo(x, z) <= WallHalf + 0.4f) return true;
            return false;
        }

        /// <summary>The sides its roads leave by, one bit each.</summary>
        public int Gates;

        public static int LowestSide(int bits)
        {
            for (int side = 0; side < 8; side++) if ((bits >> side & 1) != 0) return side;
            return -1;
        }
    }
}
