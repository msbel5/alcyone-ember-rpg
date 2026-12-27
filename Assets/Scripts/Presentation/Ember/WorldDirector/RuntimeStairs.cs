using EmberCrpg.Simulation.WorldDirector;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>The way up in a house of two floors: the steps in the lower room, and upstairs the floor with its opening and the
    /// railing round it. HouseStair says where all of it lies.</summary>
    internal static class RuntimeStairs
    {
        private const float Half = TownPlan.WallThickness / 2f, Ceiling = HouseStair.Boards, Rail = 0.95f;

        public static void AddSteps(RuntimeBoxBatch batch, BuildingPlacement house)
        {
            var stair = new HouseStair(house);
            var side = RuntimeMaterialPalette.Solid(new Color(0.33f, 0.23f, 0.13f));
            var board = RuntimeMaterialPalette.Solid(new Color(0.47f, 0.35f, 0.21f));
            const int steps = HouseStair.Cells * HouseStair.StepsPerCell;
            const float deep = 1f / HouseStair.StepsPerCell, rise = HouseStair.Storey / steps;
            for (int i = 0; i < steps; i++)
            {
                float from = stair.Foot - (i + 1) * deep, top = HouseShape.FloorTop + (i + 1) * rise;
                // Closed down to the floor, and the board one treads on a finger over it.
                Box(batch, house, "StairSide", side, from, from + deep, stair.Edge, stair.Wall, HouseShape.FloorTop - 0.02f, top - 0.04f);
                Box(batch, house, "StairFloor", board, from, from + deep + 0.03f, stair.Edge, stair.Wall, top - 0.04f, top);
            }
        }

        /// <summary>The boards of the upper floor, which are the ceiling of the lower one, up to the edge of the opening.</summary>
        public static void AddUpperFloor(RuntimeBoxBatch batch, BuildingPlacement house, Material boards)
        {
            HouseShape.Measure(house, 0f, 0f, out _, out _, out float halfDepth, out float halfSide);
            var stair = new HouseStair(house);
            float back = -halfDepth + Half, front = halfDepth - Half, near = -stair.Hand * (halfSide - Half), open = stair.Foot + HouseStair.Headroom;
            Box(batch, house, "Floor", boards, back, stair.Head, near, stair.Wall, -Ceiling, HouseShape.FloorTop);
            Box(batch, house, "Floor", boards, stair.Head, open, near, stair.Edge, -Ceiling, HouseShape.FloorTop);
            Box(batch, house, "Floor", boards, open, front, near, stair.Wall, -Ceiling, HouseShape.FloorTop);

            var wood = RuntimeMaterialPalette.Solid(new Color(0.36f, 0.26f, 0.15f));
            const float thick = 0.07f;
            float edge = stair.Edge - thick / 2f * stair.Hand, end = open + thick / 2f; // on the boards, not over the opening
            foreach (float high in new[] { 0.5f, Rail })
            {
                Box(batch, house, "Railing", wood, stair.Head + thick, open, edge - thick / 2f, edge + thick / 2f, high - 0.04f, high + 0.03f);
                Box(batch, house, "Railing", wood, end - thick / 2f, end + thick / 2f, stair.Edge + thick * stair.Hand, stair.Wall, high - 0.045f, high + 0.025f);
            }
            for (int i = 0; i <= HouseStair.Cells; i++) // the last one stands in the corner
            {
                float post = i == 0 ? stair.Head + 0.05f : i == HouseStair.Cells ? end : stair.Head + i;
                Box(batch, house, "RailPost", wood, post - 0.05f, post + 0.05f, edge - 0.05f, edge + 0.05f, HouseShape.FloorTop - 0.01f, Rail + 0.08f);
            }
        }

        // Between two depths, two sides and two heights, in whichever order they are named.
        private static void Box(RuntimeBoxBatch batch, BuildingPlacement house, string name, Material material, float depthFrom, float depthTo, float sideFrom, float sideTo, float bottom, float top)
        {
            var (x, z) = HouseShape.Place(house, (depthFrom + depthTo) / 2f, (sideFrom + sideTo) / 2f);
            var (sizeX, sizeZ) = HouseShape.Place(house, depthTo - depthFrom, sideTo - sideFrom);
            batch.Add(name, new Vector3(x, (bottom + top) / 2f, z), new Vector3(Mathf.Abs(sizeX), top - bottom, Mathf.Abs(sizeZ)), material);
        }
    }
}
