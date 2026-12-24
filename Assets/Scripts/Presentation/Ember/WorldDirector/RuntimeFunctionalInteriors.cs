using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.Interaction;
using EmberCrpg.Simulation.WorldDirector;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>F26: the realize step records where the functional interiors stand — proof anchors
    /// and the innkeeper pin read these (one writer: WorldSceneDirector).</summary>
    public static class RuntimeInteriorInfo
    {
        public static Vector3 TavernWorld { get; private set; }
        public static Vector3 TempleWorld { get; private set; }
        public static Vector3 ShopWorld { get; private set; }

        public static void Record(Vector3 tavern, Vector3 temple, Vector3 shop)
        {
            TavernWorld = tavern;
            TempleWorld = temple;
            ShopWorld = shop;
        }
    }

    /// <summary>F26: one-shot screen request from world props to the UI controller (the same
    /// one-flag-one-consumer shape as WorldEncounterSignal).</summary>
    public static class ScreenRequestSignal
    {
        private static string s_pending;
        public static void Request(string screen) => s_pending = screen;
        public static string Consume() { var p = s_pending; s_pending = null; return p; }
    }

    /// <summary>F26: a service offered inside one building, to somebody who has come in and not to one in its doorway.</summary>
    public abstract class RuntimeServiceRoom : InteractProp
    {
        /// <summary>Which of the three houses for everybody this is.</summary>
        protected abstract int House { get; }

        protected static DomainSimulationAdapter Game => EmberDomainAdapterLocator.Current as DomainSimulationAdapter;

        public override bool CanBeAimedAt => false; // the hearth, altar and counter have no body of their own

        public override string Obstacle
        {
            get
            {
                string refusal = null;
                return Game == null || Game.HostOf(House, out refusal) != null ? null : refusal;
            }
        }

        public override bool InReach(Vector3 player)
        {
            var delta = player - transform.position;
            delta.y = 0f;
            return delta.sqrMagnitude <= 2.6f * 2.6f && (!TryGetComponent<BuildingAccessibilityVolume>(out var room)
                || room.Contains(player, EmberCrpg.Simulation.Living.HouseServices.Indoors));
        }
    }

    /// <summary>F26 TAVERN: sleep 8 hours for 5 gold — vitals refill, the world clock walks forward hour-by-hour.</summary>
    public sealed class RuntimeTavernView : RuntimeServiceRoom
    {
        protected override int House => TownPlan.Tavern;
        public override string Prompt => "Sleep eight hours for 5 gold";

        public override void Use()
        {
            Game?.LogCombat(Game.TrySleepAtTavern());
            RuntimeAudioDirector.PlayUiClick();
        }
    }

    /// <summary>F26 TEMPLE: the clergy mend your wounds for 8 gold (health only).</summary>
    public sealed class RuntimeTempleView : RuntimeServiceRoom
    {
        protected override int House => TownPlan.Temple;
        public override string Prompt => "Have your wounds mended for 8 gold";

        public override void Use()
        {
            Game?.LogCombat(Game.TryTempleHeal());
            RuntimeAudioDirector.PlayUiClick();
        }
    }

    /// <summary>The furnace and anvil the town's smith works at. The player may use them too.</summary>
    public sealed class RuntimeForgeView : InteractProp
    {
        public override string Prompt => "Work at the forge";

        public override bool InReach(Vector3 player)
        {
            var delta = player - transform.position;
            delta.y = 0f;
            return delta.sqrMagnitude <= 2.2f * 2.2f;
        }

        public override void Use() => ScreenRequestSignal.Request("crafting");

        /// <summary>Fits into the one cell the plan keeps free for it. The fire faces the middle of the room.</summary>
        public static void Build(Transform root, Vector3 at, Vector3 roomMiddle)
        {
            var forge = new GameObject("Forge");
            forge.transform.SetParent(root, worldPositionStays: false);
            forge.transform.localPosition = at;
            var inward = roomMiddle - at;
            forge.transform.localRotation = Mathf.Abs(inward.x) > Mathf.Abs(inward.z)
                ? Quaternion.LookRotation(new Vector3(Mathf.Sign(inward.x), 0f, 0f))
                : Quaternion.LookRotation(new Vector3(0f, 0f, inward.z < 0f ? -1f : 1f));
            var stone = RuntimeMaterialPalette.Solid(new Color(0.30f, 0.29f, 0.28f));
            var iron = RuntimeMaterialPalette.Solid(new Color(0.16f, 0.17f, 0.19f));
            Part("Furnace", new Vector3(0f, 0.6f, -0.28f), new Vector3(0.95f, 1.2f, 0.42f), stone);
            Part("FurnaceMouth", new Vector3(0f, 0.55f, -0.06f), new Vector3(0.42f, 0.36f, 0.04f),
                RuntimeMaterialPalette.Solid(new Color(1f, 0.45f, 0.12f)));
            Part("AnvilStump", new Vector3(0f, 0.24f, 0.26f), new Vector3(0.36f, 0.48f, 0.34f),
                RuntimeMaterialPalette.Solid(new Color(0.36f, 0.26f, 0.15f)));
            Part("Anvil", new Vector3(0f, 0.57f, 0.26f), new Vector3(0.66f, 0.18f, 0.24f), iron);
            var fire = new GameObject("ForgeFire").AddComponent<Light>();
            fire.transform.SetParent(forge.transform, worldPositionStays: false);
            fire.transform.localPosition = new Vector3(0f, 0.7f, 0.1f);
            fire.type = LightType.Point;
            fire.color = new Color(1f, 0.55f, 0.22f);
            fire.range = 4f;
            fire.intensity = 1.6f;
            fire.shadows = LightShadows.None;
            forge.AddComponent<RuntimeForgeView>();

            void Part(string name, Vector3 position, Vector3 size, Material material)
            {
                var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
                part.name = name;
                part.transform.SetParent(forge.transform, worldPositionStays: false);
                part.transform.localPosition = position;
                part.transform.localScale = size;
                part.GetComponent<MeshRenderer>().sharedMaterial = material;
            }
        }
    }

    /// <summary>The way out of a delve. The road starts above, so it opens the map.</summary>
    public sealed class RuntimeLadderView : InteractProp
    {
        public override string Prompt => "Climb out";

        public override bool InReach(Vector3 player)
        {
            var delta = player - transform.position;
            delta.y = 0f;
            return delta.sqrMagnitude <= 1.8f * 1.8f;
        }

        public override void Use() => ScreenRequestSignal.Request("worldmap");
    }

    /// <summary>F26 SHOP: the counter opens the trade screen (signal to the controller).</summary>
    public sealed class RuntimeShopCounterView : RuntimeServiceRoom
    {
        protected override int House => TownPlan.Shop;
        public override string Prompt => "Look at the wares";

        public override void Use()
        {
            if (Game == null) return;
            if (Game.TryStepUpToTheCounter(out var refusal)) ScreenRequestSignal.Request("trade");
            else Game.LogCombat(refusal);
        }
    }
}
