using EmberCrpg.Simulation.WorldDirector;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>The board over the door of a house that is there for everybody, and what is served inside.</summary>
    internal static class RuntimeHouseSigns
    {
        private static (string Word, Color Colour)? SignOf(HouseUse use)
        {
            switch (use)
            {
                case HouseUse.Inn: return ("TAVERN", new Color(1.0f, 0.72f, 0.25f));
                case HouseUse.Temple: return ("TEMPLE", new Color(0.92f, 0.94f, 1.0f));
                case HouseUse.Shop: return ("FORGE & SHOP", new Color(0.35f, 0.85f, 0.40f));
                case HouseUse.Market: return ("MARKET", new Color(0.95f, 0.55f, 0.30f));
                case HouseUse.Granary: return ("GRANARY", new Color(0.93f, 0.84f, 0.45f));
                case HouseUse.Watch: return ("WATCH", new Color(0.55f, 0.70f, 0.95f));
                case HouseUse.Study: return ("STUDY", new Color(0.75f, 0.62f, 0.95f));
                case HouseUse.Harbour: return ("HARBOUR STORE", new Color(0.45f, 0.80f, 0.85f));
                default: return null;
            }
        }

        public static void Hang(GameObject building, TownPlan plan, int house)
        {
            var use = plan.UseOf(house);
            if (!(SignOf(use) is { } sign)) return;
            var entrance = RuntimeBuildingBuilder.Entrance(plan.Buildings[house], out var outward) - new Vector3(plan.Buildings[house].OriginX, 0f, plan.Buildings[house].OriginZ);
            var facing = Quaternion.LookRotation(outward);
            var over = building.transform.TransformPoint(entrance);
            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "HouseSign";
            Object.Destroy(board.GetComponent<Collider>());
            board.transform.SetParent(building.transform, worldPositionStays: false);
            board.transform.rotation = facing;
            board.transform.position = over + outward * 0.24f + Vector3.up * (HouseShape.DoorHeight / 2f + 1.7f);
            board.transform.localScale = new Vector3(2.4f, 0.48f, 0.12f);
            board.GetComponent<MeshRenderer>().sharedMaterial = RuntimeMaterialPalette.Solid(new Color(0.24f, 0.14f, 0.09f));
            var label = new GameObject("DoorSign").AddComponent<TMPro.TextMeshPro>(); // a TextMesh is drawn over every wall in front of it
            label.transform.SetParent(building.transform, false);
            label.transform.SetPositionAndRotation(board.transform.position + outward * 0.075f, Quaternion.LookRotation(-outward));
            label.rectTransform.sizeDelta = new Vector2(2.3f, 0.48f);
            label.fontSize = 3.2f; // tenths of a metre
            label.enableAutoSizing = true;
            label.fontSizeMin = 1.6f;
            label.fontSizeMax = 3.2f;
            label.alignment = TMPro.TextAlignmentOptions.Center;
            label.color = sign.Colour;
            label.text = sign.Word;
            var glow = new GameObject("SignGlow").AddComponent<Light>(); // away from the board, or it burns a white spot into the word
            glow.transform.SetParent(building.transform, false);
            glow.transform.position = board.transform.position + outward * 1.1f + Vector3.up * 0.7f;
            glow.type = LightType.Point;
            glow.color = sign.Colour;
            glow.range = 7f;
            glow.intensity = 1.1f; // the wall behind it is a metre away and white in some towns
            glow.shadows = LightShadows.None;

            if (use == HouseUse.Inn) building.AddComponent<RuntimeTavernView>().House = house;
            else if (use == HouseUse.Temple) building.AddComponent<RuntimeTempleView>().House = house;
            else if (use == HouseUse.Shop || use == HouseUse.Market || use == HouseUse.Study) building.AddComponent<RuntimeShopCounterView>().House = house;
        }
    }
}
