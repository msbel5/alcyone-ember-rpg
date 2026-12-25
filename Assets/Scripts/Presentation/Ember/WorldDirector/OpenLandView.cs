using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Simulation.WorldDirector;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// The player on foot between two places. The eye reaches 500 m, so what one leaves behind is taken away beyond that
    /// and what one comes to is put up beyond that: nothing appears or vanishes in sight, and there is never more than one
    /// place. Far from the middle the whole scene is moved back under the body, and nobody sees that either.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class OpenLandView : MonoBehaviour
    {
        private const float Arrives = 490f, Leaves = 550f, FarOut = 2000f; // from its last house
        private const float LookSeconds = 0.5f, FeelSeconds = 0.1f;
        private const double Deep = 2d; // farther out one does not wade, and no sea is crossed on foot

        private GameObject _place;
        private GameObject _mouth; // of a delve one has come to on foot
        private bool _betweenTheHouses;
        private Transform _player;
        private float _nextLook, _nextFeel;
        private Vector3? _shore; // where the feet last had ground

        /// <param name="place">The place the party is in, or null.</param>
        public void Begin(GameObject place)
        {
            _place = place;
            _betweenTheHouses = place != null;
            gameObject.AddComponent<RuntimeCampView>();
            gameObject.AddComponent<RuntimeRoadside>();
        }

        private void Update()
        {
            if (Time.time < _nextFeel || !(EmberDomainAdapterLocator.Current is DomainSimulationAdapter adapter) || adapter.Ground == null) return;
            _nextFeel = Time.time + FeelSeconds;
            if (_player == null)
            {
                var rig = GameObject.Find("PlayerRig");
                if (rig == null) return;
                _player = rig.transform;
            }
            Wade(adapter);
            if (Time.time < _nextLook) return;
            _nextLook = Time.time + LookSeconds;
            float off = new Vector2(_player.position.x, _player.position.z).magnitude;
            if (adapter.World.OpenLand == null)
            {
                float reach = adapter.ReachOf(new EmberCrpg.Domain.Worldgen.SettlementId(adapter.CurrentSettlementKey));
                if (off > Leaves + reach) Leave(adapter);
                else if (off < reach && !_betweenTheHouses)
                {
                    _betweenTheHouses = true;
                    adapter.ComeBetweenTheHouses();
                }
                return;
            }
            var near = adapter.PlaceNear(Arrives);
            if (!near.IsEmpty) ComeTo(adapter, near);
            else if (off > FarOut) MoveUnder(adapter, WorldSpot.At(adapter.BillboardOriginCell()).Moved(Mathf.Round(_player.position.x), Mathf.Round(_player.position.z), adapter.Overland));
        }

        // Between two places the sea turns one back. At the shore of a town one may dive, as ever.
        private void Wade(DomainSimulationAdapter adapter)
        {
            var under = adapter.Ground.At(WorldSpot.At(adapter.BillboardOriginCell()).Moved(_player.position.x, _player.position.z, adapter.Overland));
            if (under.WaterHeight - under.Height <= Deep) _shore = _player.position;
            else if (_shore is { } shore && adapter.World.OpenLand != null)
            {
                PutBody(shore + Vector3.up * 0.1f);
                EmberCrpg.Presentation.Ember.UI.InGame.HudNotice.Show("The water is too deep. It takes a ship to go on here.");
            }
        }

        private void PutBody(Vector3 at)
        {
            var body = _player.GetComponent<CharacterController>();
            if (body != null) body.enabled = false;
            _player.position = at;
            Physics.SyncTransforms();
            if (body != null) body.enabled = true;
        }

        private void Leave(DomainSimulationAdapter adapter)
        {
            Debug.Log($"[OpenLand] {adapter.PlaceInWords} lies behind, {adapter.PlayerSpot}.");
            adapter.LeaveOnFoot();
            if (_place != null) Destroy(_place);
            _place = null;
        }

        private void ComeTo(DomainSimulationAdapter adapter, EmberCrpg.Domain.Worldgen.SettlementId id)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var middle = adapter.MiddleOf(id);
            var plan = TownPlan.Of(adapter.Overland, id);
            if (plan.Kind == SettlementKind.Dungeon)
            {
                // Its rooms lie underground and are built when one climbs down.
                if (_mouth == null) _mouth = RuntimeDelveMouth.Build(transform, adapter, id);
                return;
            }
            MoveUnder(adapter, middle);
            adapter.EnterOnFoot(id);
            _place = WorldSceneDirector.BuildPlace(transform, plan, adapter);
            _betweenTheHouses = false;
            Debug.Log($"[OpenLand] {adapter.PlaceInWords} lies ahead, put up in {clock.ElapsedMilliseconds} ms.");
        }

        // The same spot of the world is under the body before and after, and everything keeps its distance to it.
        private void MoveUnder(DomainSimulationAdapter adapter, WorldSpot middle)
        {
            var before = WorldSpot.At(adapter.BillboardOriginCell());
            var (east, north) = before.To(middle, adapter.Overland);
            var by = new Vector3(-(float)east, (float)(adapter.Ground.At(before).Height - adapter.Ground.At(middle).Height), -(float)north);
            adapter.MoveMiddle(middle.Cell);
            transform.position += by;
            if (_shore != null) _shore += by;
            foreach (var view in ActorView.Shown) view.MoveWith(by);
            PutBody(_player.position + by);
            RuntimePlayerSpawn.Record(RuntimePlayerSpawn.Position + by);
            Debug.Log($"[OpenLand] the middle of the scene is now {middle}, moved by {by}.");
        }
    }
}
