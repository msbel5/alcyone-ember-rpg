using EmberCrpg.Presentation.Ember.WorldDirector;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.Views
{
    /// <summary>
    /// F10 hit feel, read from <see cref="WorldCombatFeedbackFeed"/>: a struck actor flashes red and flinches, a
    /// missed one sways aside, one that draws back for a blow leans away and warms, one that strikes lunges, and
    /// a felled one lies flat and greys out (a corpse, not a vanish).
    /// </summary>
    // B24 (VARIANT B, step 2a): pin this AFTER ActorView (default order 0). ActorView writes the base
    // billboard pose (stride, idle, shake) first each frame; this view then adds its own offset on top, so
    // no new component / spawner wiring is needed.
    [DefaultExecutionOrder(50)]
    public sealed class ActorCombatFeedbackView : MonoBehaviour
    {
        private const float SwaySeconds = 0.25f;
        private static readonly Color Struck = new Color(1f, 0.25f, 0.2f);
        private static readonly Color AboutToStrike = new Color(1f, 0.62f, 0.3f);

        private ulong _actorId;
        private SpriteRenderer _sprite;
        private Behaviour _billboardFacing; // CameraFacingBillboard — disabled once the corpse lies down
        private ActorView _actorView;
        private int _hitSeen, _felledSeen, _strikeSeen, _blowSeen, _crouchSeen, _leapSeen;
        private float _flashUntil, _lungeUntil, _swayUntil;
        private float _drawnBack; // 0 at rest, 1 with the arm all the way back
        private bool _fallen;
        private Color _baseColor = Color.white;

        public void Bind(ulong actorId, SpriteRenderer sprite, Behaviour billboardFacing)
        {
            _actorId = actorId;
            _sprite = sprite;
            _billboardFacing = billboardFacing;
            _actorView = GetComponent<ActorView>();
            if (_sprite != null) _baseColor = _sprite.color;
            _hitSeen = WorldCombatFeedbackFeed.HitStamp;
            _felledSeen = WorldCombatFeedbackFeed.FelledStamp;
            _strikeSeen = WorldCombatFeedbackFeed.EnemyStrikeStamp;
            _blowSeen = WorldCombatFeedbackFeed.MyBlowStamp;
            _crouchSeen = WorldCombatFeedbackFeed.CrouchStamp;
            _leapSeen = WorldCombatFeedbackFeed.LeapStamp;
        }

        /// <summary>How far it is with its bite, its web or its touch.</summary>
        public BeastAttackPose AttackPose { get; private set; }
        private LineRenderer _silk;

        /// <summary>It gathers itself for a leap.</summary>
        internal bool Crouches => WorldCombatFeedbackFeed.WindupId == _actorId && WorldCombatFeedbackFeed.Crouch.Id == _actorId;

        // Metres from the middle of the place, as everybody's cell is counted.
        private Vector3 Spot((float X, float Z) at) => transform.parent == null ? new Vector3(at.X, 0f, at.Z) : transform.parent.TransformPoint(new Vector3(at.X, 0f, at.Z));

        // Unscaled time for what is over in a moment: a screen that pauses the game must not freeze a flash.
        private void Update()
        {
            if (_fallen) return;
            float now = Time.unscaledTime;
            if (WorldCombatFeedbackFeed.HitStamp != _hitSeen)
            {
                _hitSeen = WorldCombatFeedbackFeed.HitStamp;
                if (WorldCombatFeedbackFeed.HitTargetId == _actorId)
                {
                    _flashUntil = now + 0.15f;
                    if (_actorView != null) _actorView.Flinch();
                    // F33: the landed strike throws SPARKS from the struck billboard.
                    RuntimeHitSparks.Burst(transform.position + Vector3.up * 1.1f);
                }
            }
            if (WorldCombatFeedbackFeed.FelledStamp != _felledSeen)
            {
                _felledSeen = WorldCombatFeedbackFeed.FelledStamp;
                if (WorldCombatFeedbackFeed.FelledTargetId == _actorId)
                {
                    Fall();
                    return;
                }
            }
            if (WorldCombatFeedbackFeed.EnemyStrikeStamp != _strikeSeen)
            {
                _strikeSeen = WorldCombatFeedbackFeed.EnemyStrikeStamp;
                if (WorldCombatFeedbackFeed.EnemyStrikeId == _actorId) _lungeUntil = now + 0.2f;
            }
            if (WorldCombatFeedbackFeed.CrouchStamp != _crouchSeen)
            {
                _crouchSeen = WorldCombatFeedbackFeed.CrouchStamp;
                var (id, from, to, seconds) = WorldCombatFeedbackFeed.Crouch;
                if (id == _actorId) RuntimeFoeMark.Show(Spot(from), Spot(to), transform.position.y, seconds);
            }
            if (WorldCombatFeedbackFeed.LeapStamp != _leapSeen)
            {
                _leapSeen = WorldCombatFeedbackFeed.LeapStamp;
                if (WorldCombatFeedbackFeed.Leap.Id == _actorId && _actorView != null) _actorView.Leap(Spot(WorldCombatFeedbackFeed.Leap.To), WorldCombatFeedbackFeed.Leap.Seconds);
            }
            if (WorldCombatFeedbackFeed.MyBlowStamp != _blowSeen)
            {
                _blowSeen = WorldCombatFeedbackFeed.MyBlowStamp;
                if (WorldCombatFeedbackFeed.MyBlow == Blow.Miss && WorldCombatFeedbackFeed.MyBlowTargetId == _actorId)
                    _swayUntil = now + SwaySeconds;
            }
            _drawnBack = Mathf.MoveTowards(_drawnBack, WorldCombatFeedbackFeed.WindupId == _actorId ? 1f : 0f, Time.deltaTime * 5f);

            bool preparing = WorldCombatFeedbackFeed.WindupId == _actorId;
            AttackPose = preparing
                ? new BeastAttackPose(WorldCombatFeedbackFeed.Attack, WorldCombatFeedbackFeed.AttackProgress)
                : default;
            if (preparing && AttackPose.Move == Simulation.Combat.FoeMove.Web)
            {
                if (_silk == null)
                {
                    var strand = new GameObject("Silk");
                    strand.transform.SetParent(transform, false);
                    _silk = strand.AddComponent<LineRenderer>();
                    _silk.sharedMaterial = WorldDirector.RuntimeMaterialPalette.Solid(new Color(.84f, .93f, .96f));
                    _silk.positionCount = 2;
                    _silk.startWidth = .035f;
                    _silk.endWidth = .012f;
                }
                var start = transform.position + Vector3.up * .32f;
                _silk.enabled = true;
                _silk.SetPosition(0, start);
                var tip = Vector3.Lerp(start, Spot(WorldCombatFeedbackFeed.AttackTo) + Vector3.up * .55f, AttackPose.Cast);
                if (Physics.Linecast(start, tip, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                    !hit.transform.IsChildOf(transform)) tip = hit.point;
                _silk.SetPosition(1, tip);
            }
            else if (_silk != null) _silk.enabled = false;
            if (_sprite == null) return;
            _sprite.color = now < _flashUntil ? Struck : Color.Lerp(_baseColor, AboutToStrike, _drawnBack);

            // Only the child board moves (the sync owns the root), and only on top of what ActorView wrote
            // this frame. A sleeper's pose belongs to the sleep.
            float toward = now < _lungeUntil ? 0.35f : AttackPose.Stretch * .3f - .25f * _drawnBack;
            float aside = now < _swayUntil ? 0.3f * Mathf.Sin((_swayUntil - now) / SwaySeconds * Mathf.PI) : 0f;
            var cam = UnityEngine.Camera.main; // fully-qualified: Ember.Camera namespace shadows the type
            if ((toward == 0f && aside == 0f) || cam == null || (_actorView != null && _actorView.ExternalPoseOverride)) return;
            var board = _sprite.transform;
            var toCam = cam.transform.position - board.parent.position;
            toCam.y = 0f;
            if (toCam.sqrMagnitude < 0.01f) return;
            toCam.Normalize();
            var offset = board.parent.InverseTransformDirection(toCam * toward + Vector3.Cross(Vector3.up, toCam) * aside);
            board.localPosition += new Vector3(offset.x, 0f, offset.z);
        }

        /// <summary>Lies down for good. A blow of the player's shows at once, every other death with the next
        /// snapshot of the world.</summary>
        public void Fall()
        {
            if (_fallen) return;
            _fallen = true;
            var view = GetComponent<ActorView>();
            if (view != null) view.ExternalPoseOverride = true; // the corpse owns its transform now
            if (_billboardFacing != null) _billboardFacing.enabled = false;
            foreach (var body in GetComponents<Collider>()) body.enabled = false; // one steps over the fallen
            var board = _sprite != null ? _sprite.transform : transform;
            foreach (Transform sign in transform)
                if (sign != board) sign.gameObject.SetActive(false);
            board.localRotation = Quaternion.Euler(90f, 0f, 0f); // face-up on the floor
            board.localPosition = new Vector3(board.localPosition.x, 0.15f, board.localPosition.z);
            if (_sprite != null) _sprite.color = new Color(0.55f, 0.50f, 0.50f);
        }
    }
}
