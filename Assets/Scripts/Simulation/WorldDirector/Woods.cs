using System;
using System.Collections.Generic;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Overland;

namespace EmberCrpg.Simulation.WorldDirector
{
    /// <summary>
    /// The trees of the open land, one at the most in every ten metres and the same from wherever one comes to it. The scene
    /// plants them and whoever walks there goes round them: both ask here, so a trunk is where it is seen. Towns, roads, steep
    /// slopes and wet ground stay free, and only the trunk is in anybody's way.
    /// </summary>
    public static class Woods
    {
        public readonly struct Tree
        {
            public Tree(WorldSpot spot, float scale, uint seed)
            {
                Spot = spot;
                Scale = scale;
                Seed = seed;
            }

            public WorldSpot Spot { get; }
            /// <summary>0.8 to 1.7.</summary>
            public float Scale { get; }
            public uint Seed { get; }
            public float TrunkRadius => TrunkHalf * 1.2f * Scale;
        }

        /// <summary>Half the side of the trunk of a tree of size 1, in metres.</summary>
        public const float TrunkHalf = 0.16f;
        private const int CellMetres = 10, Half = WorldSpot.TileMetres / 2;
        private const float GrassChance = 0.19f, DirtChance = 0.04f;
        private const double OffTheRoad = 6d, OverWater = 0.5d, Steepest = 1.19d; // 50 degrees

        /// <summary>The tree of the ten metres in which this spot lies.</summary>
        public static bool TryTree(WorldGround ground, WorldSpot within, out Tree tree)
        {
            tree = default;
            var middle = Middle(within);
            uint h = Hash(middle.Cell.X, middle.Cell.Y);
            if (!MayGrow(h, 2.2f)) return false; // nothing grows there in any land
            var biome = ground.BiomeAt(middle);
            if (biome == BiomeKind.Desert || biome == BiomeKind.Ash || !MayGrow(h, biome == BiomeKind.Forest ? 2.2f : 1f)) return false;
            var spot = Stands(middle, h);
            if (ground.IsAtTown(middle) || ground.MetresToRoad(spot) < OffTheRoad) return false;
            var on = ground.At(spot);
            if (on.Height < on.WaterHeight + OverWater) return false;
            double east = ground.At(spot.Moved(2d, 0d, ground.Map)).Height - on.Height, north = ground.At(spot.Moved(0d, 2d, ground.Map)).Height - on.Height;
            if (east * east + north * north > Steepest * Steepest * 4d) return false;
            tree = new Tree(spot, 0.8f + ((h >> 8) & 0x3F) / 63f * 0.9f, h);
            return true;
        }

        /// <summary>Every tree of a square of land. Its corner lies on a multiple of ten metres.</summary>
        public static List<Tree> In(WorldGround ground, WorldSpot corner, double side)
        {
            var trees = new List<Tree>();
            for (double north = CellMetres / 2d; north < side; north += CellMetres)
                for (double east = CellMetres / 2d; east < side; east += CellMetres)
                    if (TryTree(ground, corner.Moved(east, north, ground.Map), out var tree)) trees.Add(tree);
            return trees;
        }

        /// <summary>Whether a trunk stands in this cell of the grid on which people walk.</summary>
        public static bool IsTrunk(WorldGround ground, GridPosition cell)
        {
            var spot = WorldSpot.At(cell);
            // A tree may stand on the very edge of its ten metres, and that edge is the first cell of the next.
            int west = (spot.East + Half) % CellMetres == 0d ? 1 : 0, south = (spot.North + Half) % CellMetres == 0d ? 1 : 0;
            for (int dx = 0; dx <= west; dx++)
                for (int dy = 0; dy <= south; dy++)
                {
                    var from = dx + dy == 0 ? spot : spot.Moved(-dx, -dy, ground.Map);
                    var middle = Middle(from);
                    uint h = Hash(middle.Cell.X, middle.Cell.Y);
                    // The dice first: nine cells in ten are answered without a look at the land.
                    if (MayGrow(h, 2.2f) && Stands(middle, h).Cell.Equals(cell) && TryTree(ground, from, out _)) return true;
                }
            return false;
        }

        private static WorldSpot Middle(WorldSpot within) => new WorldSpot(within.X, within.Y,
            Math.Floor((within.East + Half) / CellMetres) * CellMetres + CellMetres / 2d - Half, Math.Floor((within.North + Half) / CellMetres) * CellMetres + CellMetres / 2d - Half);

        private static WorldSpot Stands(WorldSpot middle, uint h) => new WorldSpot(middle.X, middle.Y,
            middle.East + (((h >> 17) & 0x7F) / 127d - 0.5d) * CellMetres, middle.North + (((h >> 24) & 0x7F) / 127d - 0.5d) * CellMetres);

        private static bool MayGrow(uint h, float more) => (h & 0xFFFF) / 65536f <= (((h >> 16) & 1) == 1 ? DirtChance : GrassChance) * more;

        private static uint Hash(int east, int north)
        {
            unchecked
            {
                uint h = ((uint)east * 374761393u) ^ ((uint)north * 668265263u);
                h = (h ^ (h >> 15)) * 2654435761u;
                return h ^ (h >> 13);
            }
        }
    }
}
