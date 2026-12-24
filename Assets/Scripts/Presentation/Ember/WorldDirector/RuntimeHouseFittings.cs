using System.Collections.Generic;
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
        public static void AddDoor(Transform root, HouseWall wall)
        {
            const float width = TownPlan.DoorWidth, floor = HouseShape.FloorTop, high = HouseShape.DoorHeight - HouseShape.FloorTop - 0.01f;
            var outward = new Vector3(wall.OutX, 0f, wall.OutZ);
            var facing = Quaternion.LookRotation(outward);
            var hinge = new GameObject("DoorHinge");
            hinge.transform.SetParent(root, worldPositionStays: false);
            hinge.transform.localPosition = new Vector3(wall.X, floor + high / 2f, wall.Z) + facing * Vector3.left * (width / 2f);
            hinge.transform.localRotation = facing;
            hinge.AddComponent<RuntimeDoorView>();

            var leaf = new RuntimeBoxBatch();
            var plank = RuntimeMaterialPalette.Solid(new Color(0.33f, 0.22f, 0.11f));
            var iron = RuntimeMaterialPalette.Solid(new Color(0.15f, 0.15f, 0.16f));
            leaf.Add("DoorPanel", new Vector3(width / 2f, 0f, 0f), new Vector3(width - 0.06f, high, 0.07f), plank, solid: false);
            for (int side = -1; side <= 1; side += 2)
            {
                leaf.Add("DoorBand", new Vector3(width / 2f, high * 0.28f * side, 0f), new Vector3(width - 0.14f, 0.09f, 0.095f), iron, solid: false);
                leaf.Add("DoorHandle", new Vector3(width - 0.18f, -0.08f, 0.075f * side), new Vector3(0.05f, 0.16f, 0.06f), iron, solid: false);
            }
            leaf.Build(hinge.transform);
        }

        /// <summary>A frame round the gap and a pane in it: one looks through, and does not get through.</summary>
        public static void AddWindow(Transform root, HouseWall wall)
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

            var pane = new RuntimeBoxBatch();
            pane.Add(PaneName, Vector3.zero, new Vector3(width - bar * 2f, height - bar * 2f, 0.02f), RuntimeMaterialPalette.Glass(lit: true)); // like the fire
            pane.Build(window.transform);
        }

        /// <summary>The light of the house with its lamp. RuntimeHouseLights puts it out.</summary>
        public static void AddHearth(Transform root, BuildingPlacement house)
        {
            var go = new GameObject(HearthName);
            go.transform.SetParent(root, worldPositionStays: false);
            go.transform.localPosition = new Vector3(0f, house.Height * 0.55f, 0f);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.78f, 0.55f);
            light.intensity = 1.3f;
            light.range = Mathf.Max(house.SizeX, house.SizeZ) * 1.2f;
            light.shadows = LightShadows.None; // many small rooms: keep them cheap
            var lamp = new RuntimeBoxBatch();
            lamp.Add("Lamp", new Vector3(0f, 0.16f, 0f), new Vector3(0.16f, 0.2f, 0.16f), RuntimeMaterialPalette.Glow(new Color(1f, 0.82f, 0.48f)), solid: false);
            lamp.Build(go.transform);
        }

        // People walk round these, so the plan decides where they stand.
        public static void Furnish(Transform root, IReadOnlyList<HousePiece> things)
        {
            var wood = RuntimeMaterialPalette.Solid(new Color(0.55f, 0.40f, 0.24f));   // lighter: readable in hearth-lit murk
            var dark = RuntimeMaterialPalette.Solid(new Color(0.36f, 0.26f, 0.15f));
            var blanket = RuntimeMaterialPalette.Solid(new Color(0.55f, 0.20f, 0.18f));
            foreach (var piece in things)
            {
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
                        thing.Add("CrateLid", new Vector3(0f, 0.69f, 0f), new Vector3(piece.SizeX, 0.06f, piece.SizeZ), dark);
                        break;
                }
                var stand = new GameObject(piece.Thing.ToString());
                stand.transform.SetParent(root, worldPositionStays: false);
                stand.transform.localPosition = new Vector3(piece.X, 0f, piece.Z);
                thing.Build(stand.transform);
            }
        }
    }
}
