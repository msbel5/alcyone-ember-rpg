using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Simulation.WorldDirector;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// The leaf in a doorway. It stands as the world says, and besides it lets through whoever's way leads through this
    /// very door and falls shut behind them. Shut, it stops the player. While it moves or stands open it is in nobody's way.
    /// It makes no sound: no effect with cleared rights is there yet.
    /// </summary>
    public sealed class RuntimeDoorView : RuntimeHingeView
    {
        private const float FarthestSeen = 60f;
        private Transform _player;
        private Collider[] _leaf;

        private Vector3 _outward;

        /// <summary>The way out through it, and the middle of the gap it hangs in.</summary>
        public Vector3 Outward => _outward;
        public Vector3 Doorway => transform.position + Vector3.Cross(Vector3.up, _outward) * (TownPlan.DoorWidth / 2f);

        private void Awake() => _outward = transform.forward; // it is hung shut

        protected override bool ShouldStandOpen()
        {
            if (base.ShouldStandOpen()) return true;
            if (_player == null) _player = GameObject.Find("PlayerRig")?.transform;
            if (_player == null || (_player.position - transform.position).sqrMagnitude > FarthestSeen * FarthestSeen) return false;
            var aside = Vector3.Cross(Vector3.up, _outward);
            var doorway = Doorway;
            var body = _player.position - doorway;
            if (!IsShut && Mathf.Abs(Vector3.Dot(body, _outward)) < 0.5f && Mathf.Abs(Vector3.Dot(body, aside)) < TownPlan.DoorWidth / 2f) return true; // it waits until they are through
            foreach (var resident in ActorView.Shown)
                if (resident.PassesThrough(doorway, _outward)) return true;
            return false;
        }

        protected override void Moved(float share)
        {
            _leaf ??= GetComponentsInChildren<Collider>();
            foreach (var part in _leaf) part.isTrigger = share > 0f; // one can still aim at it
        }
    }
}
