using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Simulation.WorldDirector;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// The leaf in a doorway. It stands as the world says, and besides it lets through whoever's way leads through this
    /// very door and falls shut behind them. Shut, it stops the player. While it moves or stands open it is in nobody's way.
    /// It is heard when it opens and when it falls shut.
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

        private const float ByOthers = 0.3f, Quiet = 2.5f, Earshot = 14f;
        private static float _othersAt;

        // Once for each time. What the player does to a door is loud. People who go in and out all day are heard only from near by,
        // and not one after the other.
        protected override void Begins(bool opening)
        {
            var state = State;
            bool touched = state != null && state.Open == opening && EmberDomainAdapterLocator.Current is DomainSimulationAdapter game && game.World.Time.TotalMinutes - state.ChangedAt <= 1L;
            if (touched && opening && state.Damage != EmberCrpg.Domain.World.FixtureDamage.None) return; // it was heard breaking
            float loud = 0.8f;
            if (!touched)
            {
                if (Time.time < _othersAt + Quiet && Time.time >= _othersAt || _player == null || (_player.position - transform.position).sqrMagnitude > Earshot * Earshot) return;
                _othersAt = Time.time;
                loud = ByOthers;
            }
            RuntimeAudioDirector.PlayDoor(opening ? DoorSound.Open : DoorSound.Close, Doorway, loud);
        }

        protected override void Moved(float share)
        {
            _leaf ??= GetComponentsInChildren<Collider>();
            foreach (var part in _leaf) part.isTrigger = share > 0f; // one can still aim at it
        }
    }
}
