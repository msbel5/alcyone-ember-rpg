using EmberCrpg.Domain.World;
using EmberCrpg.Presentation.Ember.Adapters;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>A part on a hinge: a window or the lid of a chest. It turns to where the world says it stands, and keeps no
    /// state of its own.</summary>
    public class RuntimeHingeView : MonoBehaviour
    {
        private const float SwingSeconds = RuntimeAudioSynth.DoorSwing, Pause = 0.08f;

        protected FixtureId Id { get; private set; }
        private Quaternion _shut, _open;
        private float _t; // 0 shut, 1 open
        private float _next;
        private bool _wantsOpen;

        public bool IsShut => _t <= 0f;
        public bool IsOpen => _t >= 1f;

        public void Hang(FixtureId id, Vector3 axis, float angle)
        {
            Id = id;
            _shut = transform.localRotation;
            _open = _shut * Quaternion.AngleAxis(angle, axis);
            _wantsOpen = ShouldStandOpen(); // it stood like this before anybody came to look
            Turn(_wantsOpen ? 1f : 0f);
        }

        protected FixtureState State => (EmberDomainAdapterLocator.Current as DomainSimulationAdapter)?.World?.Fixtures?.Find(Id);

        protected virtual bool ShouldStandOpen() => State?.Open == true;

        /// <summary>Called when it sets out to open or to shut, and not for how it stood when it was hung.</summary>
        protected virtual void Begins(bool opening) { }

        /// <summary>Called whenever it has moved, and once when it is hung.</summary>
        protected virtual void Moved(float share) { }

        private void Update()
        {
            if (Time.time >= _next)
            {
                _next = Time.time + Pause;
                bool wants = ShouldStandOpen();
                if (wants != _wantsOpen) Begins(wants);
                _wantsOpen = wants;
            }
            float goal = _wantsOpen ? 1f : 0f;
            if (!Mathf.Approximately(_t, goal)) Turn(Mathf.MoveTowards(_t, goal, Time.deltaTime / SwingSeconds));
        }

        private void Turn(float share)
        {
            _t = share;
            transform.localRotation = Quaternion.Slerp(_shut, _open, share);
            Moved(share);
        }
    }

    /// <summary>The pane of a window. Broken, it is gone, and shards lie under it.</summary>
    public sealed class RuntimeWindowView : RuntimeHingeView
    {
        private GameObject _shards;
        private bool _broken;

        internal void HasShards(GameObject shards)
        {
            _shards = shards;
            Show();
        }

        protected override bool ShouldStandOpen()
        {
            Show();
            return base.ShouldStandOpen();
        }

        private void Show()
        {
            bool broken = State?.Damage == FixtureDamage.Broken;
            if (_shards == null || broken == _broken && _shards.activeSelf == broken) return;
            _broken = broken;
            _shards.SetActive(broken);
            foreach (Transform pane in transform) pane.gameObject.SetActive(!broken);
        }
    }
}
