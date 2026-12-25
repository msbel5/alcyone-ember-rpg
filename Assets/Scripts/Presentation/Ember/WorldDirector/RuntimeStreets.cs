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
            Landmark(root, plan);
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

        private static void Landmark(Transform root, TownPlan plan)
        {
            var kind = plan.Layout.Grown.Landmark;
            if (kind == Simulation.WorldDirector.Landmark.None) return;
            var (x, z) = plan.OnTheSquare(TownPlan.LandmarkX, TownPlan.LandmarkZ);
            var stand = new GameObject("Landmark").transform;
            stand.SetParent(root, worldPositionStays: false);
            stand.localPosition = new Vector3(x, 0f, z);
            var batch = new RuntimeBoxBatch();
            var stone = RuntimeMaterialPalette.Solid(new Color(0.50f, 0.49f, 0.46f));
            var wood = RuntimeMaterialPalette.Solid(new Color(0.30f, 0.21f, 0.13f));
            var iron = RuntimeMaterialPalette.Solid(new Color(0.17f, 0.17f, 0.19f));
            void Box(string name, float atX, float atY, float atZ, float sizeX, float sizeY, float sizeZ, Material of, bool solid = true)
                => batch.Add(name, new Vector3(atX, atY, atZ), new Vector3(sizeX, sizeY, sizeZ), of, solid);
            switch (kind)
            {
                case Simulation.WorldDirector.Landmark.Tree:
                    var leaves = RuntimeMaterialPalette.Solid(plan.Tile.Biome == BiomeKind.Forest ? new Color(0.20f, 0.33f, 0.16f) : new Color(0.30f, 0.40f, 0.17f));
                    Box("Trunk", 0f, 1.6f, 0f, 0.7f, 3.2f, 0.7f, wood);
                    Box("Leaves", 0f, 4.2f, 0f, 4.2f, 2.2f, 4.2f, leaves, false);
                    Box("Leaves", 0.3f, 5.6f, -0.2f, 3f, 1.4f, 3f, leaves, false);
                    Box("Leaves", -0.9f, 3.6f, 0.8f, 2.6f, 1.6f, 2.8f, leaves, false);
                    Box("RoundBench", 0f, 0.42f, 0f, 1.9f, 0.1f, 1.9f, wood);
                    break;
                case Simulation.WorldDirector.Landmark.Cross:
                    Box("Steps", 0f, 0.15f, 0f, 2f, 0.3f, 2f, stone);
                    Box("Steps", 0f, 0.42f, 0f, 1.3f, 0.26f, 1.3f, stone);
                    Box("Shaft", 0f, 2.1f, 0f, 0.36f, 3.2f, 0.36f, stone);
                    Box("Arms", 0f, 3.1f, 0f, 1.5f, 0.32f, 0.34f, stone, false);
                    break;
                case Simulation.WorldDirector.Landmark.Obelisk:
                    Box("Foot", 0f, 0.3f, 0f, 1.6f, 0.6f, 1.6f, stone);
                    Box("Needle", 0f, 2.6f, 0f, 0.8f, 4f, 0.8f, RuntimeMaterialPalette.Solid(new Color(0.66f, 0.54f, 0.38f)));
                    batch.AddRoof("PointSlope", new Vector3(0f, 4.6f, 0f), 0.8f, 0.8f, 0.8f, 0.4f, true, RuntimeMaterialPalette.Solid(new Color(0.72f, 0.58f, 0.24f)));
                    break;
                case Simulation.WorldDirector.Landmark.Brazier:
                    Box("Foot", 0f, 0.35f, 0f, 1.1f, 0.7f, 1.1f, stone);
                    Box("Bowl", 0f, 0.95f, 0f, 1.3f, 0.5f, 1.3f, iron);
                    Box("Flame", 0f, 1.5f, 0f, 0.6f, 0.8f, 0.6f, RuntimeMaterialPalette.Glow(new Color(1f, 0.56f, 0.18f)), false);
                    var fire = stand.gameObject.AddComponent<Light>();
                    fire.type = LightType.Point;
                    fire.color = new Color(1f, 0.6f, 0.3f);
                    fire.range = 12f;
                    fire.intensity = 2.2f;
                    fire.shadows = LightShadows.None;
                    break;
                case Simulation.WorldDirector.Landmark.Anchor:
                    Box("Foot", 0f, 0.25f, 0f, 1.7f, 0.5f, 1.2f, stone);
                    Box("AnchorShank", 0f, 1.7f, 0f, 0.24f, 2.6f, 0.24f, iron);
                    Box("AnchorStock", 0f, 2.6f, 0f, 1.5f, 0.2f, 0.2f, wood, false);
                    Box("AnchorArms", 0f, 0.7f, 0f, 1.7f, 0.26f, 0.26f, iron, false);
                    foreach (int hand in new[] { -1, 1 }) Box("AnchorFluke", hand * 0.85f, 0.95f, 0f, 0.26f, 0.6f, 0.3f, iron, false);
                    break;
                case Simulation.WorldDirector.Landmark.Trough:
                    Box("Trough", 0f, 0.35f, 0f, 2.2f, 0.7f, 0.9f, stone);
                    Box("TroughWater", 0f, 0.69f, 0f, 1.9f, 0.05f, 0.62f, RuntimeMaterialPalette.Water(), false);
                    foreach (int hand in new[] { -1, 1 }) Box("TetherPost", hand * 1.1f, 0.7f, 0.75f, 0.14f, 1.4f, 0.14f, wood);
                    Box("TetherBar", 0f, 1.2f, 0.75f, 2.3f, 0.1f, 0.1f, wood, false);
                    break;
            }
            batch.Build(stand);
        }
    }
}
