using System.Collections.Generic;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Interaction;
using EmberCrpg.Simulation.WorldDirector;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>What is put into the walls and rooms of a house: its door, its windows, a fire and the furniture.</summary>
    internal static class RuntimeHouseFittings
    {
        internal const string HearthName = "HearthLight", PaneName = "WindowPane";

        private static readonly Color Timber = new Color(0.24f, 0.17f, 0.10f);

        // The leaf hangs at the edge of the gap and swings into the room.
        public static void AddDoor(Transform root, HouseWall wall, FixtureId id)
        {
            const float width = TownPlan.DoorWidth, floor = HouseShape.FloorTop, high = HouseShape.DoorHeight - HouseShape.FloorTop - 0.01f;
            var outward = new Vector3(wall.OutX, 0f, wall.OutZ);
            var facing = Quaternion.LookRotation(outward);
            var hinge = new GameObject("DoorHinge");
            hinge.transform.SetParent(root, worldPositionStays: false);
            hinge.transform.localPosition = new Vector3(wall.X, floor + high / 2f, wall.Z) + facing * Vector3.left * (width / 2f);
            hinge.transform.localRotation = facing;

            var leaf = new RuntimeBoxBatch();
            var plank = RuntimeMaterialPalette.Solid(new Color(0.33f, 0.22f, 0.11f));
            var iron = RuntimeMaterialPalette.Solid(new Color(0.15f, 0.15f, 0.16f));
            leaf.Add("DoorPanel", new Vector3(width / 2f, 0f, 0f), new Vector3(width - 0.06f, high, 0.07f), plank);
            for (int side = -1; side <= 1; side += 2)
            {
                leaf.Add("DoorBand", new Vector3(width / 2f, high * 0.28f * side, 0f), new Vector3(width - 0.14f, 0.09f, 0.095f), iron, solid: false);
                leaf.Add("DoorHandle", new Vector3(width - 0.18f, -0.08f, 0.075f * side), new Vector3(0.05f, 0.16f, 0.06f), iron, solid: false);
            }
            leaf.Build(hinge.transform);
            hinge.AddComponent<RuntimeDoorView>().Hang(id, Vector3.up, 90f);
            RuntimeThing.Attach(hinge, id);
        }

        /// <summary>A frame round the gap and a pane in it: one looks through, and does not get through.</summary>
        public static void AddWindow(Transform root, HouseWall wall, FixtureId id)
        {
            const float bar = 0.1f, deep = TownPlan.WallThickness + 0.06f;
            var window = new GameObject("Window");
            window.transform.SetParent(root, worldPositionStays: false);
            window.transform.localPosition = new Vector3(wall.X, (wall.GapBottom + wall.GapTop) / 2f, wall.Z);
            window.transform.localRotation = Quaternion.LookRotation(new Vector3(wall.OutX, 0f, wall.OutZ));
            float width = wall.GapWidth, height = wall.GapTop - wall.GapBottom;
            var frame = new RuntimeBoxBatch();
            var timber = RuntimeMaterialPalette.Solid(Timber);
            for (int side = -1; side <= 1; side += 2)
            {
                frame.Add("WindowFrame", new Vector3(side * (width - bar) / 2f, 0f, 0f), new Vector3(bar, height - 0.01f, deep), timber);
                frame.Add("WindowFrame", new Vector3(0f, side * (height - bar) / 2f, 0f), new Vector3(width - bar * 2f, bar, deep - 0.01f), timber);
            }
            frame.Add("WindowFrame", Vector3.zero, new Vector3(0.05f, height - bar, 0.05f), timber, solid: false);
            frame.Build(window.transform);

            // The pane hangs at its side and opens into the room.
            var sash = new GameObject("WindowSash");
            sash.transform.SetParent(window.transform, worldPositionStays: false);
            sash.transform.localPosition = new Vector3(bar - width / 2f, 0f, 0f);
            var pane = new RuntimeBoxBatch();
            pane.Add(PaneName, new Vector3(width / 2f - bar, 0f, 0f), new Vector3(width - bar * 2f, height - bar * 2f, 0.02f), RuntimeMaterialPalette.Glass(lit: true)); // like the fire
            pane.Build(sash.transform);
            var shards = new GameObject("WindowShards");
            shards.transform.SetParent(window.transform, worldPositionStays: false);
            var glass = new RuntimeBoxBatch();
            for (int i = 0; i < 5; i++)
                glass.Add("Shard", new Vector3(width * (0.2f * i - 0.4f), HouseShape.FloorTop + 0.012f - (wall.GapBottom + wall.GapTop) / 2f, -0.35f - 0.13f * (i * 2 % 5)),
                    new Vector3(0.1f + 0.03f * (i % 3), 0.012f, 0.14f - 0.03f * (i % 2)), RuntimeMaterialPalette.Glass(lit: false), solid: false);
            glass.Build(shards.transform);
            var view = sash.AddComponent<RuntimeWindowView>();
            view.Hang(id, Vector3.up, 75f);
            view.HasShards(shards);
            RuntimeThing.Attach(window, id);
        }

        /// <summary>What door and windows look like from so far off that nobody can lay a hand on them.</summary>
        public static void PaintFront(Transform root, BuildingPlacement house, HouseUse use)
        {
            if (use == HouseUse.Ruin) return;
            var batch = new RuntimeBoxBatch();
            var plank = RuntimeMaterialPalette.Solid(new Color(0.33f, 0.22f, 0.11f));
            foreach (var wall in HouseShape.Walls(house))
            {
                float high = wall.GapTop - wall.GapBottom;
                if (wall.Gap == WallGap.Entrance)
                    batch.Add("DoorPanel", new Vector3(wall.GapX, high / 2f, wall.GapZ), new Vector3(wall.AlongX ? wall.GapWidth : 0.08f, high, wall.AlongX ? 0.08f : wall.GapWidth), plank);
                else if (wall.Gap == WallGap.Window)
                    batch.Add(PaneName, new Vector3(wall.GapX, wall.GapBottom + high / 2f, wall.GapZ), new Vector3(wall.AlongX ? wall.GapWidth : 0.04f, high, wall.AlongX ? 0.04f : wall.GapWidth), RuntimeMaterialPalette.Glass(lit: true), solid: false);
            }
            batch.Build(root);
        }

        /// <summary>The light of the house with its lamp. RuntimeHouseLights puts it out.</summary>
        public static void AddHearth(Transform root, BuildingPlacement house)
        {
            // It hangs on a chain from the ceiling, over everybody's head.
            float ceiling = house.Stair != 0 && house.Floor == 0 ? house.Height - HouseStair.Boards : house.Height;
            float high = Mathf.Max(2.2f, Mathf.Min(ceiling - 0.5f, ceiling * 0.7f));
            var go = new GameObject(HearthName);
            go.transform.SetParent(root, worldPositionStays: false);
            go.transform.localPosition = new Vector3(0f, high, 0f);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.78f, 0.55f);
            light.intensity = 2.2f;
            light.range = Mathf.Max(house.SizeX, house.SizeZ) * 1.2f;
            light.shadows = LightShadows.None; // many small rooms: keep them cheap
            var lamp = new RuntimeBoxBatch();
            lamp.Add("Lamp", Vector3.zero, new Vector3(0.13f, 0.17f, 0.13f), RuntimeMaterialPalette.Glow(new Color(1f, 0.82f, 0.48f)), solid: false);
            lamp.Build(go.transform);
            // What is left when the flame goes out: the first child is the flame alone.
            var iron = RuntimeMaterialPalette.Solid(new Color(0.17f, 0.16f, 0.16f));
            var frame = new RuntimeBoxBatch();
            float chain = ceiling - high - 0.14f; // it ends inside the hook
            frame.Add("LampChain", new Vector3(0f, 0.12f + chain / 2f, 0f), new Vector3(0.022f, chain, 0.022f), iron, solid: false);
            frame.Add("LampHook", new Vector3(0f, ceiling - high - 0.02f, 0f), new Vector3(0.14f, 0.04f, 0.14f), iron, solid: false);
            for (int end = -1; end <= 1; end += 2) frame.Add("LampFrame", new Vector3(0f, 0.105f * end, 0f), new Vector3(0.19f, 0.03f, 0.19f), iron, solid: false);
            for (int corner = 0; corner < 4; corner++) frame.Add("LampFrame", new Vector3((corner & 1) == 0 ? -0.08f : 0.08f, 0f, corner < 2 ? -0.08f : 0.08f), new Vector3(0.018f, 0.2f, 0.018f), iron, solid: false);
            frame.Build(go.transform);
        }

        // People walk round these, so the plan decides where they stand.
        public static void Furnish(Transform root, IReadOnlyList<HousePiece> things, ulong town, BuildingPlacement house)
        {
            var wood = RuntimeMaterialPalette.Solid(new Color(0.55f, 0.40f, 0.24f));   // lighter: readable in hearth-lit murk
            var dark = RuntimeMaterialPalette.Solid(new Color(0.36f, 0.26f, 0.15f));
            var blanket = RuntimeMaterialPalette.Solid(new Color(0.55f, 0.20f, 0.18f));
            foreach (var piece in things)
            {
                if (piece.Thing == HouseThing.Stair) continue; // belongs to the walls
                var thing = new RuntimeBoxBatch();
                switch (piece.Thing)
                {
                    case HouseThing.Bed:
                        var foot = piece.SizeX > piece.SizeZ ? new Vector3(0.25f, 0f, 0f) : new Vector3(0f, 0f, 0.25f); // the blanket leaves the pillow bare
                        thing.Add("BedFrame", new Vector3(0f, 0.18f, 0f), new Vector3(piece.SizeX, 0.36f, piece.SizeZ), dark);
                        thing.Add("BedBlanket", foot + new Vector3(0f, 0.42f, 0f),
                            new Vector3(piece.SizeX - 0.07f - foot.x * 2.1f, 0.14f, piece.SizeZ - 0.07f - foot.z * 2.1f), blanket);
                        break;
                    case HouseThing.Table:
                        thing.Add("TableTop", new Vector3(0f, 0.72f, 0f), new Vector3(piece.SizeX, 0.10f, piece.SizeZ), wood);
                        thing.Add("TableLeg", new Vector3(0f, 0.34f, 0f), new Vector3(0.16f, 0.68f, 0.16f), dark);
                        break;
                    default:
                        thing.Add("Crate", new Vector3(0f, 0.33f, 0f), new Vector3(piece.SizeX - 0.06f, 0.66f, piece.SizeZ - 0.06f), wood);
                        break;
                }
                var stand = new GameObject(piece.Thing.ToString());
                stand.transform.SetParent(root, worldPositionStays: false);
                stand.transform.localPosition = new Vector3(piece.X, 0f, piece.Z);
                thing.Build(stand.transform);
                var id = new FixtureId(town, house.Address, TownThings.KindOf(piece.Thing), piece.Number);
                if (piece.Thing == HouseThing.Crate) AddLid(stand.transform, piece, id, dark);
                RuntimeThing.Attach(stand, id);
            }
        }

        // It hangs at the side away from the middle of the room, so whoever opens it looks in.
        private static void AddLid(Transform chest, HousePiece piece, FixtureId id, Material wood)
        {
            var toRoom = Mathf.Abs(piece.X) > Mathf.Abs(piece.Z) ? new Vector3(-Mathf.Sign(piece.X), 0f, 0f) : new Vector3(0f, 0f, -Mathf.Sign(piece.Z));
            var hinge = new GameObject("LidHinge");
            hinge.transform.SetParent(chest, worldPositionStays: false);
            hinge.transform.localPosition = new Vector3(0f, 0.66f, 0f) - toRoom * (piece.SizeX / 2f);
            hinge.transform.localRotation = Quaternion.LookRotation(toRoom);
            var lid = new RuntimeBoxBatch();
            lid.Add("CrateLid", new Vector3(0f, 0.03f, piece.SizeX / 2f), new Vector3(piece.SizeZ, 0.06f, piece.SizeX), wood);
            lid.Build(hinge.transform);
            hinge.AddComponent<RuntimeHingeView>().Hang(id, Vector3.right, -72f);
        }
    }
}
