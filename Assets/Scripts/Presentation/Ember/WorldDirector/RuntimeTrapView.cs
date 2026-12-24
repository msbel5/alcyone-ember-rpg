using EmberCrpg.Presentation.Ember.Adapters;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// F20: a crushing plate along one wall of a delve corridor. The other side is clear floor, a
    /// written warning comes before the plate is in reach, and only feet on the plate set it off.
    /// It fires once per delve and stays down, on later visits and after loading too.
    /// </summary>
    public sealed class RuntimeTrapView : MonoBehaviour
    {
        /// <summary>Corridor width the plate leaves free: the player capsule (0.7m) plus room to steer.</summary>
        public const float ClearLaneMeters = 1.2f;
        private const float WarnMeters = 4.5f;
        private Transform _player;
        private bool _warned;
        private float _nextPoll;

        /// <summary>Half a plate in local units plus a toe's width.</summary>
        public static bool Covers(Transform plate, Vector3 feet)
        {
            var local = plate.InverseTransformPoint(feet);
            return Mathf.Abs(local.x) <= 0.55f && Mathf.Abs(local.z) <= 0.55f;
        }

        private void Update()
        {
            if (_player == null)
            {
                if (Time.time < _nextPoll) return;
                _nextPoll = Time.time + 0.25f;
                var rig = GameObject.Find("PlayerRig");
                _player = rig != null ? rig.transform : null;
                return;
            }
            if (!(EmberDomainAdapterLocator.Current is DomainSimulationAdapter adapter)) return;
            if (!adapter.DelveTrapArmed) { Sink(); return; }
            if (Covers(transform, _player.position))
            {
                if (!adapter.TrySpringDelveTrap()) return;
                Sink();
                RuntimeAudioDirector.PlayDoorCreak(transform.position); // the mechanism's groan
                Debug.Log("[Trap] crushing plate fired.");
                return;
            }
            var delta = _player.position - transform.position;
            delta.y = 0f;
            if (_warned || delta.sqrMagnitude > WarnMeters * WarnMeters) return;
            _warned = true;
            adapter.LogCombat("A red pressure plate ahead. Keep to the bare stones beside it.");
        }

        private void Sink()
        {
            transform.localPosition += Vector3.down * 0.12f; // the plate gives way underfoot
            enabled = false;
        }
    }
}
