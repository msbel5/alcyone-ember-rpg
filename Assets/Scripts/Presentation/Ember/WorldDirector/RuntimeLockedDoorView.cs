using EmberCrpg.Presentation.Ember.Adapters;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// F20: the boss room's locked door — a slab across the connector. Approach with the Tarnished
    /// Key in your pack (≤2.6m) and the lock CONSUMES it: the slab grinds upward and the way to the
    /// Warden is open. Approach without it and the HUD tells you (once per approach) what's missing.
    /// The last seal of the large world waits for a choice: it is a thing with a page, and nobody opens it by coming near.
    /// </summary>
    public sealed class RuntimeLockedDoorView : MonoBehaviour
    {
        private const float ReachMeters = 2.6f;
        private const float RearmMeters = 4.2f;
        private Transform _player;
        private bool _open;
        private bool _lockedLineSaid;
        private float _nextPoll;
        private float _openProgress;
        private RuntimeThing _choice;

        private void Update()
        {
            if (_open)
            {
                // Grind upward over ~1.2s, then stop ticking.
                if (_openProgress < 1f)
                {
                    _openProgress = Mathf.Min(1f, _openProgress + Time.deltaTime / 1.2f);
                    transform.localPosition += Vector3.up * (2.6f * Time.deltaTime / 1.2f);
                    if (_openProgress >= 1f) enabled = false;
                }
                return;
            }

            if (Time.time >= _nextPoll)
            {
                _nextPoll = Time.time + 0.3f;
                if (_player == null)
                {
                    var rig = GameObject.Find("PlayerRig");
                    _player = rig != null ? rig.transform : null;
                }
            }
            if (_player == null || !(EmberDomainAdapterLocator.Current is DomainSimulationAdapter adapter)) return;
            if (adapter.SealWaits)
            {
                if (_choice == null) _choice = RuntimeThing.Attach(gameObject, EmberCrpg.Simulation.Interaction.SealRules.IdOf(adapter.CurrentSettlementKey));
            }
            else if (_choice != null) // it was made here and now
            {
                Destroy(_choice);
                _choice = null;
                Opens();
                return;
            }
            if (adapter.DelveDoorOpen)
            {
                transform.localPosition += Vector3.up * 2.6f; // opened on an earlier visit
                enabled = false;
                return;
            }
            var delta = _player.position - transform.position;
            delta.y = 0f;
            float sqr = delta.sqrMagnitude;
            if (sqr > RearmMeters * RearmMeters)
            {
                _lockedLineSaid = false; // walked away — the locked line may speak again
                return;
            }
            if (sqr > ReachMeters * ReachMeters) return;

            if (!adapter.SealWaits && adapter.TryOpenDelveDoor()) Opens();
            else if (!_lockedLineSaid)
            {
                _lockedLineSaid = true;
                adapter.ReadDelveSeal();
                Debug.Log("[Door] shut.");
            }
        }

        private void Opens()
        {
            _open = true;
            FindFirstObjectByType<EmberCrpg.Presentation.Ember.Views.EmberGeneratedActorSpawner>()?.SpawnMissingNearbyActors(); // behind the stone, before it lifts
            RuntimeAudioDirector.PlayDoorCreak(transform.position);
        }
    }
}
