using EmberCrpg.Presentation.Ember.Adapters;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// F20: the Tarnished Key on its pedestal in a middle room. Walking up to it (≤1.6m) takes it,
    /// no extra keypress. The pedestal empties only once the pack really holds the key, and it
    /// stays empty on later visits.
    /// </summary>
    public sealed class RuntimeKeyView : MonoBehaviour
    {
        private const float PickupMeters = 1.6f;
        private const float RearmMeters = 3f;
        private Transform _player;
        private bool _refused;
        private float _nextPoll;

        private void Update()
        {
            if (Time.time < _nextPoll) return;
            _nextPoll = Time.time + 0.1f;
            if (_player == null)
            {
                var rig = GameObject.Find("PlayerRig");
                _player = rig != null ? rig.transform : null;
            }
            if (_player == null || !(EmberDomainAdapterLocator.Current is DomainSimulationAdapter adapter)) return;
            if (!adapter.DelveKeyWaits) { Empty(); return; }
            var delta = _player.position - transform.position;
            delta.y = 0f;
            if (delta.sqrMagnitude > RearmMeters * RearmMeters) _refused = false;
            if (_refused || delta.sqrMagnitude > PickupMeters * PickupMeters) return;

            if (!adapter.TryPickUpDelveKey(out _)) { _refused = true; return; } // said once, retried on the next approach
            Empty();
            RuntimeAudioDirector.PlayUiClick();
        }

        private void Empty()
        {
            var glint = transform.Find("KeyGlint");
            if (glint != null) glint.gameObject.SetActive(false);
            enabled = false;
        }
    }
}
