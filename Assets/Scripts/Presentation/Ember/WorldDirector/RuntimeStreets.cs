using EmberCrpg.Domain.Overland;
using EmberCrpg.Simulation.WorldDirector;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// What a grown town has between its houses: the wall with its gates, and the one thing on the square no neighbour has.
    /// Its streets and its square are painted into the land like the roads that lead there, see WorldGround.
    /// </summary>
    internal static class RuntimeStreets
    {
        public static void Build(Transform root, TownPlan plan)
        {
            var grown = plan.Layout.Grown;
            for (int i = 0; i < grown.Wall.Count; i++) Wall(root, grown, grown.Wall[i]);
            var mark = grown.Mark;
            var (x, z) = plan.OnTheSquare(TownPlan.LandmarkX, TownPlan.LandmarkZ, SquareThing.Landmark);
            if (mark.Landmark != Landmark.None) RuntimeLandmarks.Build(root, mark.Landmark, mark.Cut, plan.Tile.Biome, new Vector3(x, 0f, z), plan.TurnOf(SquareThing.Landmark));
        }

        private static void Wall(Transform root, GrownTown grown, Lane piece)
        {
            var (midX, midZ) = piece.At(piece.Length / 2f);
            var part = new GameObject("TownWall").transform;
            part.SetParent(root, worldPositionStays: false);
            part.localPosition = new Vector3(midX, 0f, midZ);
            part.localRotation = Quaternion.LookRotation(new Vector3(-piece.WayZ, 0f, piece.WayX)); // its x runs along the wall
            var batch = new RuntimeBoxBatch();
            float length = piece.Length;
            if (grown.WallOfStone)
            {
                var stone = RuntimeMaterialPalette.House(RuntimeMaterialPalette.WallTextureId(1), RuntimeMaterialPalette.WallColor(1), 1f / 2.4f);
                batch.Add("TownWall", new Vector3(0f, 2.1f, 0f), new Vector3(length + 0.4f, 4.4f, 1.1f), stone);
                for (float at = -length / 2f + 0.6f; at < length / 2f; at += 1.9f) batch.Add("Merlon", new Vector3(at, 4.65f, 0f), new Vector3(0.9f, 0.7f, 1.1f), stone, solid: false);
            }
            else
            {
                var wood = RuntimeMaterialPalette.Solid(new Color(0.33f, 0.24f, 0.15f));
                var dark = RuntimeMaterialPalette.Solid(new Color(0.24f, 0.17f, 0.10f));
                batch.Add("Palisade", new Vector3(0f, 1.2f, 0f), new Vector3(length + 0.2f, 2.8f, 0.22f), dark);
                int stakes = Mathf.CeilToInt(length / 0.42f);
                for (int i = 0; i <= stakes; i++)
                    batch.Add("Stake", new Vector3((i / (float)stakes - 0.5f) * length, 1.35f + i * 7 % 5 * 0.07f, 0f), new Vector3(0.34f, 3.3f, 0.34f), i % 3 == 0 ? dark : wood, solid: false);
            }
            batch.Build(part);
            foreach (float end in new[] { 0f, length })
            {
                var (x, z) = piece.At(end);
                bool goesOn = grown.Wall.Exists(other => !other.Equals(piece) && (Apart(other.At(0f), x, z) < 1.6f || Apart(other.At(other.Length), x, z) < 1.6f));
                if (!goesOn) GatePost(root, new Vector3(x, 0f, z), part.localRotation, grown.WallOfStone);
            }
        }

        private static float Apart((float X, float Z) spot, float x, float z) => new Vector2(spot.X - x, spot.Z - z).magnitude;

        private static void GatePost(Transform root, Vector3 at, Quaternion turn, bool stone)
        {
            var post = new GameObject("GatePost").transform;
            post.SetParent(root, worldPositionStays: false);
            post.SetLocalPositionAndRotation(at, turn);
            var batch = new RuntimeBoxBatch();
            var body = stone ? RuntimeMaterialPalette.House(RuntimeMaterialPalette.WallTextureId(1), RuntimeMaterialPalette.WallColor(1), 1f / 2.4f) : RuntimeMaterialPalette.Solid(new Color(0.30f, 0.21f, 0.13f));
            float wide = stone ? 1.8f : 0.6f, high = stone ? 6f : 4.4f;
            batch.Add("GatePost", new Vector3(0f, high / 2f, 0f), new Vector3(wide, high, wide), body);
            if (stone) batch.AddRoof("GateSlope", new Vector3(0f, high, 0f), 2.4f, 2.4f, 1.5f, 1.2f, true, RuntimeMaterialPalette.House(RuntimeMaterialPalette.RoofTextureId(1), RuntimeMaterialPalette.RoofColor(1), 1f / 3.2f));
            else batch.Add("GateFlame", new Vector3(0f, high + 0.2f, 0f), new Vector3(0.24f, 0.36f, 0.24f), RuntimeMaterialPalette.Glow(new Color(1f, 0.62f, 0.22f)), solid: false);
            batch.Build(post);
        }
    }
}
