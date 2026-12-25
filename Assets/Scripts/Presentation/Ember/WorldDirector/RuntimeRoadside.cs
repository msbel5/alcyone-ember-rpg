using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.Interaction;
using EmberCrpg.Presentation.Ember.UI.InGame;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>What stands beside a road because of the people there: the fire of whoever stops travellers, and the wagon of
    /// whoever drives one. It follows the world's data, so a load finds it where it was.</summary>
    [DisallowMultipleComponent]
    public sealed class RuntimeRoadside : MonoBehaviour
    {
        private readonly Dictionary<ActorId, GameObject> _wagons = new Dictionary<ActorId, GameObject>();
        private GameObject _fire;
        private float _nextLook;

        private void Update()
        {
            if (Time.time < _nextLook || !(EmberDomainAdapterLocator.Current is DomainSimulationAdapter adapter)) return;
            _nextLook = Time.time + 0.5f;
            var fire = adapter.RoadsideFire;
            if (_fire == null && fire is { } at) // behind the one who stands there, and aside, or nobody would see it
            {
                var (east, north) = adapter.PlayerSpot.To(WorldSpot.At(at), adapter.Overland);
                var behind = Quaternion.Euler(0f, 50f, 0f) * new Vector3((float)east, 0f, (float)north).normalized * 2.4f;
                _fire = RuntimeCampView.Kindle(RuntimeCampView.Stand(transform, adapter, "RoadsideFire", WorldSpot.At(at).Moved(behind.x, behind.z, adapter.Overland)));
            }
            else if (_fire != null && fire == null && adapter.World.OpenLand == null) Destroy(_fire);

            var here = adapter.RoadsideWagons.ToList();
            foreach (var gone in _wagons.Keys.Where(driver => here.All(wagon => !wagon.Driver.Equals(driver))).ToList())
            {
                Destroy(_wagons[gone]);
                _wagons.Remove(gone);
            }
            foreach (var (cell, driver) in here)
                if (!_wagons.ContainsKey(driver)) _wagons[driver] = Wagon(adapter, cell, driver);
        }

        private GameObject Wagon(DomainSimulationAdapter adapter, GridPosition cell, ActorId driver)
        {
            var root = RuntimeCampView.Stand(transform, adapter, "Wagon", WorldSpot.At(cell));
            if (adapter.WayAhead(out float bearing)) root.rotation = Quaternion.Euler(0f, bearing, 0f);
            var cart = RuntimeCaravanBuilder.Build(root, Vector3.zero, 1); // it stands along the road
            Destroy(cart.GetComponent<CaravanCartView>()); // that one asks who is in town
            root.gameObject.AddComponent<RuntimeWagon>().Driver = driver;
            Debug.Log($"[OpenLand] a wagon stands at {WorldSpot.At(cell)}.");
            return root.gameObject;
        }
    }

    /// <summary>A wagon on the road. While somebody drives it one talks to them. Afterwards the key takes what is on it.</summary>
    public sealed class RuntimeWagon : InteractProp
    {
        private const float Reach = 3.4f;
        internal ActorId Driver;

        private static DomainSimulationAdapter Game => EmberDomainAdapterLocator.Current as DomainSimulationAdapter;

        public override string Prompt => "Take what is on the wagon";

        public override bool InReach(Vector3 player)
        {
            var gap = transform.position - player;
            gap.y = 0f;
            return gap.magnitude <= Reach && Game?.IsLeftAlone(Driver) == true;
        }

        public override void Use() => HudNotice.Show(Game.LootWagon(Driver));
    }
}
