using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.Interaction;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// F16: the delve chest, used with the interact key.
    /// Opening the sheet does not grant loot. Taking it checks reach again and leaves any
    /// sword that could not fit in the backpack available on the next interaction.
    /// </summary>
    public sealed class RuntimeChestView : InteractProp
    {
        private const float ReachMeters = 2.4f;
        private Transform _lid;
        private bool _opened;

        public void Bind(Transform lid) => _lid = lid;

        public override string Prompt => "Open the chest";

        public override void Use() => ScreenRequestSignal.Request("loot");

        public override bool InReach(Vector3 player)
            => !_opened && isActiveAndEnabled && Vector3.Distance(player, transform.position) <= ReachMeters;

        private bool PlayerInReach
        {
            get
            {
                var rig = GameObject.Find("PlayerRig");
                return rig != null && InReach(rig.transform.position);
            }
        }

        public static RuntimeChestView Nearby()
        {
            foreach (var chest in FindObjectsByType<RuntimeChestView>(FindObjectsSortMode.None))
                if (chest.PlayerInReach) return chest;
            return null;
        }

        public (bool Sword, bool Inscription) Contents()
        {
            if (!PlayerInReach || !(EmberDomainAdapterLocator.Current is DomainSimulationAdapter adapter))
                return default;
            return adapter.ReadDelveChest();
        }

        public string TakeAll()
        {
            var before = Contents();
            if ((!before.Sword && !before.Inscription) ||
                !(EmberDomainAdapterLocator.Current is DomainSimulationAdapter adapter))
                return "There is nothing in reach.";
            var result = adapter.LootDungeonChest();
            var after = Contents();
            if (!after.Sword && !after.Inscription)
            {
                _opened = true;
                if (_lid != null) _lid.localRotation = Quaternion.Euler(-62f, 0f, 0f);
                RuntimeAudioDirector.PlayDoorCreak(transform.position);
            }
            if (before.Inscription && !after.Inscription)
                result = adapter.LatestStory + (before.Sword ? " " + result : "");
            Debug.Log("[Chest] " + result);
            return result;
        }

        /// <summary>Proof hook: open programmatically (the driver can't press E).</summary>
        public string ProofOpen()
        {
            _opened = true;
            if (_lid != null) _lid.localRotation = Quaternion.Euler(-62f, 0f, 0f);
            return EmberDomainAdapterLocator.Current is DomainSimulationAdapter adapter
                ? adapter.LootDungeonChest()
                : "no adapter";
        }
    }
}
