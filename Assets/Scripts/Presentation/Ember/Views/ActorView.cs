using System.Collections.Generic;
using UnityEngine;
using EmberCrpg.Domain.Core;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Simulation.WorldDirector;

namespace EmberCrpg.Presentation.Ember.Views
{
    /// <summary>
    /// Drives one actor's transform from an injected snapshot source. The view never
    /// reads the simulation directly: the host pushes a <see cref="ActorViewState"/>
    /// each tick. Visual interpolation between two snapshots stays inside the view
    /// so the simulation can advance at its own deterministic rate.
    /// </summary>
    // SOUL-04 (position sync — DONE): EmberWorldHost.PushWorldViews() pushes a fresh ActorViewState
    // into every ActorView each tick. With an authored DomainActorId (preferred) or DomainActorKey
    // (legacy name), the host reads the matching record from WorldState.Actors by STABLE id and
    // projects its GridPosition to world space, so SOUL-03 (ScheduleSystem) movement is now visible on
    // existing billboards. SetTarget below interpolates toward that position. No name uniqueness is
    // required when an id is authored.
    //
    // SOUL-04 (spawn-from-worldgen — IMPLEMENTED, build-safe; sprite polish still wants a visual pass):
    // scenes still author only a FIXED cast of ~5 ActorViews, so the generated population was invisible.
    // EmberGeneratedActorSpawner (ensured by EmberWorldHost) now instantiates one billboard ActorView per
    // nearby WorldState.Actors record that has no authored view, stamps its stable id via
    // BindDomainActorId, and positions it by the SAME GridPosition->world projection the adapter uses;
    // EmberWorldHost re-scans its ActorView set afterwards so the existing id-keyed PushWorldViews sync
    // drives SOUL-03 (ScheduleSystem) movement on the spawned views too. The spawn is CAPPED to the
    // nearest N (<=12) so a 750-NPC world never floods the scene. The construction (root + "Billboard"
    // child + SpriteRenderer + CameraFacingBillboard + ActorView, mirroring EmberWorldspaceBuilder.
    // SpawnActor) is build-safe and uses generated-core NPC sprites with a neutral generated placeholder.
    [DisallowMultipleComponent]
    public sealed class ActorView : MonoBehaviour
    {
        [SerializeField] private string _domainActorKey;
        // SOUL-04: optional STABLE actor id this billboard tracks. Serialized as a string so legacy
        // scenes can leave it blank (the host then keys position-sync by DomainActorKey/name). When set,
        // the host reads WorldState.Actors by id, so movement stays correct even if two actors share a
        // name. Text-backed because ActorId is a ulong struct the inspector cannot serialize directly.
        [SerializeField] private string _domainActorId;
        [SerializeField] private float _interpolationSpeed = 8f;
        [SerializeField] private Transform _billboard;

        public string DomainActorKey =>
            string.IsNullOrEmpty(_domainActorKey) ? gameObject.name : _domainActorKey;

        /// <summary>SOUL-04: true when this view carries a usable stable actor id (non-blank, parses to a non-zero ulong).</summary>
        public bool HasDomainActorId => TryGetDomainActorId(out _);

        /// <summary>SOUL-04: the stable <see cref="ActorId"/> this view tracks, or <see cref="ActorId"/>.Empty when none is authored.</summary>
        public ActorId DomainActorId => TryGetDomainActorId(out var id) ? id : default;

        private bool TryGetDomainActorId(out ActorId id)
        {
            id = default;
            if (string.IsNullOrWhiteSpace(_domainActorId)) return false;
            if (!ulong.TryParse(_domainActorId.Trim(), out var value) || value == 0UL) return false;
            id = new ActorId(value);
            return true;
        }

        /// <summary>
        /// SOUL-04 (spawn-from-worldgen): stamp the stable actor id onto a billboard built at
        /// RUNTIME (the spawner can't use the Editor's SerializedObject path the scene builder uses).
        /// Authored scenes still serialize <c>_domainActorId</c> in the asset; this is only for views
        /// instantiated live by <see cref="EmberGeneratedActorSpawner"/>. Stored as the same text form
        /// the inspector uses so the id read path (TryGetDomainActorId) is identical for both origins.
        /// Ignores the empty sentinel so a bad id never silently shadows the name-keyed fallback.
        /// </summary>
        public void BindDomainActorId(ActorId id)
        {
            _domainActorId = id.IsEmpty ? string.Empty : id.Value.ToString();
        }

        private ActorViewState _target;
        private bool _hasTarget;
        private float _shakeRemaining;
        private Vector3 _billboardBaseLocalPos;
        private Vector3 _lastPosition;

        // Cosmetic idle wander (presentation-only; never written back to the sim — see the note at Update's
        // shake block): somebody who has arrived strolls a step aside and back now and then.
        private bool _wander;
        private float _wanderRadius;
        private const float StrollSpeed = 0.6f;
        private float _nextStroll;

        // A figure goes where its person went: the cells the simulation walked, one after the other, through doors
        // and round corners. This class alone writes the position of the root, once a frame.
        private readonly List<Vector3> _way = new List<Vector3>();
        private IWorldViewReadModel _land;
        private Vector3 _feet; // on the way, on the ground plane, or as high over it as the stair and the upper floor are
        private Vector3 _aside, _asideGoal; // elbow room next to a table, a well, the player or somebody else
        /// <summary>Metres a second along its way.</summary>
        internal Vector3 Pace { get; private set; }
        private Vector3 _lookedRoundAt;
        private float _nextLookRound, _floor, _floorGoal;
        private const float LeapHeight = 0.7f;
        private float _hurry = 1f; // times their own pace, up a stair as well as along the street

        // Overworld walkers (set by EmberGeneratedActorSpawner): when >0 the figure walks the way of its person at
        // this real m/s. Figures of authored scenes leave it 0 and chase their spot in a straight line.
        private float _groundSpeed;

        private void Awake()
        {
            if (_billboard == null)
                _billboard = transform.Find("Billboard");
            
            if (_billboard != null)
            {
                _billboardBaseLocalPos = _billboard.localPosition;
            }
            _lastPosition = transform.position;
        }

        /// <summary>Everybody who is on the scene right now.</summary>
        public static readonly System.Collections.Generic.List<ActorView> Shown = new System.Collections.Generic.List<ActorView>();
        /// <summary>The figure of this person, or null while nobody could see them.</summary>
        public static Transform Of(ulong actorId)
        {
            foreach (var view in Shown)
                if (view.HasDomainActorId && view.DomainActorId.Value == actorId) return view.transform;
            return null;
        }

        private void OnEnable() { Shown.Add(this); PersonalSpace.Invalidate(); }
        private void OnDisable() { Shown.Remove(this); PersonalSpace.Invalidate(); }

        /// <summary>Whether this figure stands in that doorway, or its next steps lead through it. Going by does not count.</summary>
        public bool PassesThrough(Vector3 doorway, Vector3 outward)
        {
            const float within = 1.8f, wide = TownPlan.DoorWidth / 2f;
            var aside = Vector3.Cross(Vector3.up, outward);
            float Depth(Vector3 spot) => Vector3.Dot(spot - doorway, outward);
            float Aside(Vector3 spot) => Mathf.Abs(Vector3.Dot(spot - doorway, aside));
            var at = _feet;
            float left = within;
            if (Mathf.Abs(Depth(at)) < 0.3f) return Aside(at) < wide;
            bool through = false;
            float side = Depth(at);
            foreach (var next in _way)
            {
                float before = Depth(at), after = Depth(next);
                if (before * after <= 0f && Aside(Vector3.Lerp(at, next, before / (before - after))) < wide) through = !through;
                // A way along the front of the house may brush the threshold. Going in means standing clear of it on the other side.
                if (through && after * side < 0f && Mathf.Abs(after) > 0.6f) return true;
                left -= Vector3.Distance(at, next);
                if (left <= -within) return false;
                at = next;
            }
            return false;
        }

        /// <summary>While true, an external pose (sleep/death) owns the billboard transform.</summary>
        public bool ExternalPoseOverride;

        private bool _withPlayer;
        private float _townSpeed;
        private bool _townWander;

        // A companion runs to keep up and does not stroll.
        private void SetWithPlayer(bool withPlayer)
        {
            _withPlayer = withPlayer;
            if (withPlayer) { _townSpeed = _groundSpeed; _townWander = _wander; }
            _groundSpeed = withPlayer ? 7.5f : _townSpeed;
            _wander = !withPlayer && _townWander;
        }

        /// <summary>The person this view stood for is no longer in the world. A view that never had one stays.</summary>
        public void Leave()
        {
            if (_hasTarget && gameObject.activeSelf) gameObject.SetActive(false);
        }

        /// <summary>The figure stands where its person is and has nowhere to go.</summary>
        public bool HasArrived => _hasTarget && _way.Count == 0;

        /// <summary>The bed or mat its person sleeps in, or null.</summary>
        public Berth Bed => _target.Bed;
        internal string ActionKind => _target.ActionKind;
        public bool HasFallen => _target.Fallen;

        /// <param name="land">Knows the way between two cells. Null in a scene without a plan.</param>
        /// <param name="hoursWentBy">Time was skipped: everybody already is where they went meanwhile.</param>
        public void SetTarget(ActorViewState state, IWorldViewReadModel land = null, bool hoursWentBy = false)
        {
            _land = land;
            if (state.Fallen != _target.Fallen || state.Bed != _target.Bed || hoursWentBy) PersonalSpace.Invalidate();
            if (!_hasTarget || state.WorldPosition != _target.WorldPosition || state.Bed != _target.Bed) SetOut(state.WorldPosition, hoursWentBy);
            if (state.Fallen) _way.Clear();
            _target = state;
            _hasTarget = true;
            if (gameObject.activeSelf != state.Visible) gameObject.SetActive(state.Visible);
            if (_withPlayer != state.WithPlayer) SetWithPlayer(state.WithPlayer);
            if (!_activityLabelProbed)
            {
                _activityLabel = GetComponent<NpcActivityLabelView>(); // optional - civilians only
                _poseIcon = GetComponent<NpcPoseIconView>();           // optional - civilians only
                _activityLabelProbed = true;
            }
            if (state.Fallen) GetComponent<ActorCombatFeedbackView>()?.Fall();
            _activityLabel?.SetActivity(state.Activity);
            _poseIcon?.SetActionKind(state.ActionKind); // W32 DOC5: MUG reads the action, not the clock
        }

        /// <summary>The scene was moved under everybody. The figure keeps its place among the others.</summary>
        public void MoveWith(Vector3 by)
        {
            PersonalSpace.Invalidate();
            var flat = new Vector3(by.x, 0f, by.z); // spots lie on the ground plane, only the floor has a height
            _feet += flat;
            _lookedRoundAt += flat;
            _lastPosition += by;
            _floor += by.y;
            _floorGoal += by.y;
            for (int i = 0; i < _way.Count; i++) _way[i] += flat;
            _target = new ActorViewState(_target.WorldPosition + flat, _target.WorldRotation, _target.Visible, _target.Activity, _target.Bed, _target.ActionKind, _target.WithPlayer, _target.Fallen);
            transform.position += by;
        }

        // From, to, seconds left and in all. While it flies the figure walks nowhere.
        private (Vector3 From, Vector3 To, float Left, float Whole) _leap;

        /// <summary>How far through the air, from nought to one, or less than nought on the ground.</summary>
        internal float Flight => _leap.Left > 0f ? 1f - _leap.Left / _leap.Whole : -1f;

        /// <summary>In one arc to a spot on the ground plane. The rules have looked at the way and put its person there when it lands.</summary>
        public void Leap(Vector3 to, float seconds)
        {
            _way.Clear();
            _leap = (_feet, new Vector3(to.x, _feet.y, to.z), seconds, seconds);
        }

        private void SetOut(Vector3 goal, bool hoursWentBy)
        {
            if (_leap.Left > 0f || (_leap.Whole > 0f && (_feet - goal).sqrMagnitude < 0.04f)) // it is there already, or will be
            {
                if (_leap.Left <= 0f) _leap = default;
                return;
            }
            var cells = !_hasTarget || hoursWentBy ? null : _land?.WayBetween(_target.WorldPosition, goal);
            if (cells == null)
            {
                _way.Clear();
                _feet = goal;
                _nextLookRound = 0f;
                _aside = Vector3.zero;
                _floor = float.NaN;
                return;
            }
            if (_way.Count > 0 && (_way[_way.Count - 1] - _target.WorldPosition).sqrMagnitude > 0.01f) _way.RemoveAt(_way.Count - 1); // off to a stroll
            if (_way.Count == 0 && (_feet - _target.WorldPosition).sqrMagnitude > 0.01f) _way.Add(_target.WorldPosition); // back from one
            _way.AddRange(cells);
        }

        private NpcActivityLabelView _activityLabel;
        private NpcPoseIconView _poseIcon;
        private bool _activityLabelProbed;

        /// <summary>
        /// Turn on cosmetic idle wander for a generated NPC billboard (called by EmberGeneratedActorSpawner).
        /// Uses UnityEngine.Random for the stroll only — purely visual, never feeds Domain/Simulation or the
        /// save (docs/DETERMINISM.md), exactly like the billboard jitter below.
        /// </summary>
        public void EnableWander(float radius)
        {
            _wander = true;
            _wanderRadius = Mathf.Max(0.5f, radius);
        }

        // A step to a spot that is free as well, in the cell or in the next one.
        private void Stroll()
        {
            if (!_wander || _way.Count > 0 || Time.time < _nextStroll || _target.Bed != null || _target.Fallen) return;
            _nextStroll = Time.time + 2f + Random.value * 4f;
            var to = Random.insideUnitCircle * _wanderRadius;
            var spot = _target.WorldPosition + new Vector3(to.x, 0f, to.y);
            if (_land?.WayBetween(_target.WorldPosition, spot) is { Count: < 2 }
                && GeneratedNpcAccessibilityGuard.IsFree(this, new Vector3(spot.x, _floor, spot.z))) _way.Add(spot);
        }

        private void Walk()
        {
            float rest = 0f;
            for (int i = 0; i < _way.Count; i++) rest += Vector3.Distance(i == 0 ? _feet : _way[i - 1], _way[i]);
            bool strolling = _way.Count == 1 && rest <= _wanderRadius * 2f && _way[0] != _target.WorldPosition;
            _hurry = Mathf.Max(1f, rest / 1.5f); // who has fallen behind
            float left = Time.deltaTime * (strolling ? StrollSpeed : _groundSpeed * _hurry);
            while (_way.Count > 0)
            {
                float gap = Vector3.Distance(_feet, _way[0]);
                _feet = Vector3.MoveTowards(_feet, _way[0], left);
                if (gap > left) return;
                left -= gap;
                _way.RemoveAt(0);
            }
        }

        // Elbow room and the floor are looked up when the figure has moved, and now and then for what moves round it.
        private Vector3 Stand()
        {
            if (Time.time >= _nextLookRound || (_feet - _lookedRoundAt).sqrMagnitude > 0.04f)
            {
                _nextLookRound = Time.time + 0.25f;
                _lookedRoundAt = _feet;
                var at = new Vector3(_feet.x, float.IsNaN(_floor) ? _feet.y : _floor, _feet.z);
                _asideGoal = _target.Bed != null || _target.Fallen ? Vector3.zero : GeneratedNpcAccessibilityGuard.StepAside(this, at, apart: PersonalSpace.Apart(this, at, _aside, Pace));
                if (BillboardGroundingView.TryFindFloor(transform, new Vector3(_feet.x, float.IsNaN(_floor) ? _feet.y : Mathf.Max(_floor, _feet.y), _feet.z), out float floor)) _floorGoal = floor;
            }
            _aside = Vector3.MoveTowards(_aside, _asideGoal, Time.deltaTime);
            _floor = float.IsNaN(_floor) ? _floorGoal : Mathf.MoveTowards(_floor, _floorGoal, Time.deltaTime * 1.5f * _hurry);
            return new Vector3(_feet.x + _aside.x, _floor, _feet.z + _aside.z);
        }

        /// <summary>Make this billboard walk toward its sim position at a steady ground speed (m/s) — used for
        /// generated NPCs so the per-tick colony schedule reads as smooth walking, not a stride-then-pause.</summary>
        public void SetGroundSpeed(float metersPerSecond)
        {
            _groundSpeed = Mathf.Max(0f, metersPerSecond);
        }

        /// <summary>Struck: the board shakes for a moment. The colour belongs to ActorCombatFeedbackView.</summary>
        public void Flinch() => _shakeRemaining = 0.2f;

        private void Update()
        {
            if (!_hasTarget) return;

            var t = Mathf.Clamp01(_interpolationSpeed * Time.deltaTime);
            if (_groundSpeed > 0f)
            {
                var before = _feet;
                if (_leap.Left > 0f)
                {
                    _leap.Left -= Time.deltaTime;
                    _feet = Vector3.Lerp(_leap.From, _leap.To, Mathf.Clamp01(1f - _leap.Left / _leap.Whole));
                }
                else
                {
                    Stroll();
                    Walk();
                }
                Pace = Time.deltaTime > 0f ? (_feet - before) / Time.deltaTime : Vector3.zero;
                transform.position = Stand() + Vector3.up * (Flight > 0f ? LeapHeight * 4f * Flight * (1f - Flight) : 0f);
            }
            else transform.position = Vector3.Lerp(transform.position, _target.WorldPosition, t);
            transform.rotation = Quaternion.Slerp(transform.rotation, _target.WorldRotation, t);
            
            if (_billboard == null) return;

            // 2. Animation Logic
            float speed = Time.deltaTime > 0 ? (transform.position - _lastPosition).magnitude / Time.deltaTime : 0f;
            _lastPosition = transform.position;

            if (ExternalPoseOverride)
            {
                // An external pose (night sleep, death) owns the billboard transform this frame -
                // the bob/lean writers below would stand a sleeper back up (LIVE-caught: the
                // curfew's lying pose was overwritten every frame and nobody ever lay down).
            }
            else if (speed > 0.05f)
            {
                // The picture is never mirrored: a sphere, a sword or a staff would change hands at every step.
                // Stride: a fast vertical bob + a small lean make the flat painting WALK
                // instead of glide — the cheapest animation a billboard can buy ("billboard
                // yürüme animasyonu" backlog item; sprite sheets are the future upgrade path).
                float strideBob = Mathf.Abs(Mathf.Sin(Time.time * 9f)) * 0.07f;
                _billboard.localPosition = _billboardBaseLocalPos + new Vector3(0f, strideBob, 0f);
                _billboard.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 9f) * 2.5f);
            }
            else
            {
                _billboard.localPosition = _billboardBaseLocalPos; // both feet on the floor
                _billboard.localRotation = Quaternion.identity; // no lean at rest
            }

            // 3. Combat Effects
            // Not for a corpse: it must not jitter after Fall has laid it down.
            if (!ExternalPoseOverride && _shakeRemaining > 0)
            {
                _shakeRemaining -= Time.deltaTime;
                float shake = 0.05f;
                // EMB-040: UnityEngine.Random is presentation-only here (cosmetic billboard jitter).
                // It never feeds Domain/Simulation or the save — keep it that way (docs/DETERMINISM.md).
                _billboard.localPosition += new Vector3(Random.Range(-shake, shake), Random.Range(-shake, shake), 0f);
            }
        }
    }

    /// <summary>Per-tick visual snapshot, sourced from a domain ActorRecord adapter.</summary>
    public readonly struct ActorViewState
    {
        public readonly Vector3 WorldPosition;
        public readonly Quaternion WorldRotation;
        public readonly bool Visible;
        /// <summary>PLAYTEST FIX ("ne yaptigi anlasilmiyor"): one readable verb per actor.</summary>
        public readonly string Activity;
        /// <summary>Where this person lies, or null while they are up. The figure lies down once it has come there.</summary>
        public readonly Berth Bed;
        public bool Sleeping => Bed != null;
        /// <summary>W32 DOC5: stable CurrentAction kind ("MoveToFood"...), null when the actor
        /// carries no action (schedule-word fallback). Views may branch on this; they may NOT
        /// re-derive it from hour/position (that is the §2.9 disease).</summary>
        public readonly string ActionKind;
        /// <summary>True while this person travels in the player's company.</summary>
        public readonly bool WithPlayer;
        public readonly bool Fallen;
        public ActorViewState(Vector3 worldPosition, Quaternion worldRotation, bool visible, string activity = null, Berth bed = null, string actionKind = null, bool withPlayer = false, bool fallen = false)
        {
            Fallen = fallen;
            WithPlayer = withPlayer;
            WorldPosition = worldPosition;
            WorldRotation = worldRotation;
            Visible = visible;
            Activity = activity;
            Bed = bed;
            ActionKind = actionKind;
        }
    }
}
