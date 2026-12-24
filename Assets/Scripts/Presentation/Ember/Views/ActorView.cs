using UnityEngine;
using EmberCrpg.Domain.Core;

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

        [Header("Animation")]
        [SerializeField] private float _walkCycleFrequency = 0.4f;
        [SerializeField] private float _idleFloatFrequency = 1.5f;
        [SerializeField] private float _idleFloatAmplitude = 0.05f;
        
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
        private float _walkTimer;
        private Vector3 _lastPosition;

        // Cosmetic idle wander (presentation-only; never written back to the sim — see the note at Update's
        // shake block). Generated NPCs were all hydrated onto one settlement tile and the per-tick position
        // sync re-stacked them into a static clump. When enabled, the view strolls within a small radius
        // around its sim anchor so NPCs spread out and look alive; when the sim actually moves the actor
        // (a job target), the anchor moves and the NPC follows, still milling. Cap-bounded by the spawner.
        private bool _wander;
        private float _wanderRadius;
        private float _wanderSpeed = 0.6f;
        private Vector3 _wanderCurrent;
        private Vector3 _wanderGoal;
        private float _wanderRepathTimer;

        // Overworld walkers (set by EmberGeneratedActorSpawner): when >0 the billboard GLIDES toward its sim
        // position at this real m/s instead of the exponential chase, so the per-tick 1-tile colony schedule
        // reads as continuous walking. Combat billboards leave it 0 and keep the snappy chase.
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

        private void OnEnable() => Shown.Add(this);
        private void OnDisable() => Shown.Remove(this);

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

        public void SetTarget(ActorViewState state)
        {
            _target = state;
            _hasTarget = true;
            if (gameObject.activeSelf != state.Visible) gameObject.SetActive(state.Visible);
            if (_withPlayer != state.WithPlayer) SetWithPlayer(state.WithPlayer);
            if (!_activityLabelProbed)
            {
                _activityLabel = GetComponent<NpcActivityLabelView>(); // optional - civilians only
                _poseIcon = GetComponent<NpcPoseIconView>();           // optional - civilians only
                _curfew = GetComponent<EmberCrpg.Presentation.Ember.WorldDirector.NightCurfewView>();
                _activityLabelProbed = true;
            }
            if (state.Fallen) GetComponent<ActorCombatFeedbackView>()?.Fall();
            _activityLabel?.SetActivity(state.Activity);
            _poseIcon?.SetActionKind(state.ActionKind); // W32 DOC5: MUG reads the action, not the clock
            _curfew?.SetSleeping(state.Sleeping);
        }

        private NpcActivityLabelView _activityLabel;
        private NpcPoseIconView _poseIcon;
        private EmberCrpg.Presentation.Ember.WorldDirector.NightCurfewView _curfew;
        private bool _activityLabelProbed;

        /// <summary>
        /// Turn on cosmetic idle wander for a generated NPC billboard (called by EmberGeneratedActorSpawner).
        /// Uses UnityEngine.Random for the stroll only — purely visual, never feeds Domain/Simulation or the
        /// save (docs/DETERMINISM.md), exactly like the billboard jitter below. Starts at a random in-radius
        /// offset so a settlement's NPCs are spread the instant they spawn rather than overlapping.
        /// </summary>
        public void EnableWander(float radius)
        {
            _wander = true;
            _wanderRadius = Mathf.Max(0.5f, radius);
            Vector2 start = Random.insideUnitCircle * _wanderRadius;
            _wanderCurrent = new Vector3(start.x, 0f, start.y);
            PickWanderGoal();
        }

        private void PickWanderGoal()
        {
            Vector2 g = Random.insideUnitCircle * _wanderRadius;
            _wanderGoal = new Vector3(g.x, 0f, g.y);
            _wanderRepathTimer = 2f + (Random.value * 4f);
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

            // 1. Interpolation (toward the sim position, plus the cosmetic wander offset when enabled)
            Vector3 targetPos = _target.WorldPosition;
            if (_wander)
            {
                _wanderRepathTimer -= Time.deltaTime;
                if (_target.Sleeping) _wanderGoal = Vector3.zero; // in the bed, not round it
                else if (_wanderRepathTimer <= 0f) PickWanderGoal();
                if (!_target.Fallen) _wanderCurrent = Vector3.MoveTowards(_wanderCurrent, _wanderGoal, _wanderSpeed * Time.deltaTime);
                targetPos += _wanderCurrent;
            }
            var t = Mathf.Clamp01(_interpolationSpeed * Time.deltaTime);
            if (_groundSpeed > 0f && (transform.position - targetPos).sqrMagnitude <= (_withPlayer ? 100f : 25f))
                // Mid-walk: glide at a constant ground speed so the per-tick 1-tile sim steps look continuous
                // instead of stride-then-pause.
                transform.position = Vector3.MoveTowards(transform.position, targetPos, _groundSpeed * Time.deltaTime);
            else if (_groundSpeed > 0f)
                // INVARIANT FIX ('drifted 21m off its sim projection'): beyond 5 m means
                // spawn/teleport/time-skip - the old Lerp here GLIDED across town for seconds
                // and the reform #1 check rightly flagged the gap. Teleports snap.
                transform.position = targetPos;
            else
                transform.position = Vector3.Lerp(transform.position, targetPos, t);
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
                // Walk cycle: 2-frame ping-pong via flipX
                _walkTimer += Time.deltaTime;
                if (_walkTimer > _walkCycleFrequency)
                {
                    _walkTimer = 0f;
                    // B24 (VARIANT B, step 1a): BillboardWalkAnimView is now the SINGLE flipX author.
                    // Retired the ActorView flip — two independent step counters were strobing the mirror
                    // frame (0.4 s here vs 0.28 s over there). _walkCycleFrequency is retained only as a
                    // no-op timer gate above so the numerics of the retained bob/lean stay identical.
                }
                // Stride: a fast vertical bob + a small lean make the flat painting WALK
                // instead of glide — the cheapest animation a billboard can buy ("billboard
                // yürüme animasyonu" backlog item; sprite sheets are the future upgrade path).
                float strideBob = Mathf.Abs(Mathf.Sin(Time.time * 9f)) * 0.07f;
                _billboard.localPosition = _billboardBaseLocalPos + new Vector3(0f, strideBob, 0f);
                _billboard.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 9f) * 2.5f);
            }
            else
            {
                // Idle float
                float floatOffset = Mathf.Sin(Time.time * _idleFloatFrequency) * _idleFloatAmplitude;
                _billboard.localPosition = _billboardBaseLocalPos + new Vector3(0f, floatOffset, 0f);
                _billboard.localRotation = Quaternion.identity; // no lean at rest
                _walkTimer = 0f;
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
        /// <summary>PLAYTEST FIX ("kimse eve gidip uyumuyor"): true only when the actor has
        /// ARRIVED at its home cell at night - the lying pose waits for the commute to end.</summary>
        public readonly bool Sleeping;
        /// <summary>W32 DOC5: stable CurrentAction kind ("MoveToFood"...), null when the actor
        /// carries no action (schedule-word fallback). Views may branch on this; they may NOT
        /// re-derive it from hour/position (that is the §2.9 disease).</summary>
        public readonly string ActionKind;
        /// <summary>True while this person travels in the player's company.</summary>
        public readonly bool WithPlayer;
        public readonly bool Fallen;
        public ActorViewState(Vector3 worldPosition, Quaternion worldRotation, bool visible, string activity = null, bool sleeping = false, string actionKind = null, bool withPlayer = false, bool fallen = false)
        {
            Fallen = fallen;
            WithPlayer = withPlayer;
            WorldPosition = worldPosition;
            WorldRotation = worldRotation;
            Visible = visible;
            Activity = activity;
            Sleeping = sleeping;
            ActionKind = actionKind;
        }
    }
}
