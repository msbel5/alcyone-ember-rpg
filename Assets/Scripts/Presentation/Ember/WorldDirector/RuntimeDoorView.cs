using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// A proximity-activated door swings into the room
    /// when somebody comes within reach and swings shut when they leave. Only the player's own use of it creaks.
    /// </summary>
    public sealed class RuntimeDoorView : MonoBehaviour
    {
        private const float OpenAngle = 90f;
        private const float SwingSeconds = 0.38f;
        private const float OpenRange = 3.7f;
        private const float CloseRange = 4.5f;
        private const float ResidentRange = 1.6f; // from the middle of the doorway

        private Transform _player;
        private float _nextPoll;
        private bool _open;
        private float _t; // 0 closed .. 1 open
        private Quaternion _closedRot;

        private void Awake() => _closedRot = transform.localRotation;

        private bool ResidentPasses()
        {
            var shut = transform.parent != null ? transform.parent.rotation * _closedRot : _closedRot;
            var doorway = transform.position + shut * Vector3.right * (EmberCrpg.Simulation.WorldDirector.TownPlan.DoorWidth / 2f);
            foreach (var resident in EmberCrpg.Presentation.Ember.Views.ActorView.Shown)
            {
                var gap = resident.transform.position - doorway;
                if (gap.x * gap.x + gap.z * gap.z < ResidentRange * ResidentRange) return true;
            }
            return false;
        }

        private void Update()
        {
            if (Time.time >= _nextPoll)
            {
                _nextPoll = Time.time + 0.08f;
                if (_player == null)
                {
                    var rig = GameObject.Find("PlayerRig");
                    _player = rig != null ? rig.transform : null;
                }
                if (_player != null)
                {
                    float d = Vector3.Distance(_player.position, transform.position);
                    bool byPlayer = _open ? d < CloseRange : d < OpenRange;
                    bool want = byPlayer || (d < 60f && ResidentPasses()); // nobody sees a door from farther away
                    if (want != _open)
                    {
                        _open = want;
                        // F11 ("kapı sesi tiz zil gibiydi" root fix): the v1 latch literally played the
                        // 1320Hz UI click. Doors now creak — EKS stick-slip clip, door-origin dedup.
                        if (d < 12f) RuntimeAudioDirector.PlayDoorCreak(transform.position);
                    }
                }
            }

            float target = _open ? 1f : 0f;
            if (!Mathf.Approximately(_t, target))
            {
                _t = Mathf.MoveTowards(_t, target, Time.deltaTime / SwingSeconds);
                transform.localRotation = _closedRot * Quaternion.Euler(0f, OpenAngle * _t, 0f);
            }
        }
    }
}
