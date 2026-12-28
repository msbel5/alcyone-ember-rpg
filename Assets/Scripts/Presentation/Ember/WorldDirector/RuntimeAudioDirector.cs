using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// F3/audio v1 (ship blocker): a fully PROCEDURAL minimum sound set — no asset files, every clip is
    /// synthesized at attach time (deterministic, seeded). Footsteps follow real CharacterController motion,
    /// a wind ambience loops underneath, an encounter sting rides the world-encounter signal, and the UI
    /// clicks. Honest scope: combat per-swing sounds and music are v2.
    /// </summary>
    public static class RuntimeAudioForge
    {
        public static AudioClip Wind, Sting, Click, DoorCreak, Hit, Rain, Swing, Inn;
        public static AudioClip[][] Doors; // by DoorSound, two of each
        // The foe's side of a fight: it draws back, the player is hurt, steel stops the blow, a ward does.
        public static AudioClip Windup, Hurt, Block, Ward, Fizzle;
        // F30 SES v3: biome ambience layers (day birds / night crickets) + two new grounds.
        public static AudioClip BirdLoop, CricketLoop;
        public static AudioClip[] FootstepSnow, FootstepGravel;
        // F11 footsteps v2: 4 pre-rendered VARIANTS per surface (each coloured by its own random
        // dip-cascade — the Crackdown 2 recipe); the director rotates them + the pool adds pitch jitter.
        public static AudioClip[] FootstepDirt, FootstepStone;
        // F29 BESTIARY: hit-impact variants by struck MATERIAL — the same modal-bank synth with the
        // modes re-pitched and re-damped per body (bone clicks, hide thuds, chitin snaps, wisps ring).
        private static System.Collections.Generic.Dictionary<string, AudioClip> _hitVariants;

        public static AudioClip HitVariant(string material)
        {
            if (_hitVariants != null && material != null && _hitVariants.TryGetValue(material, out var clip))
                return clip;
            return Hit;
        }

        public static void EnsureForged()
        {
            if (FootstepDirt != null) return;
            FootstepDirt = new AudioClip[4];
            FootstepStone = new AudioClip[4];
            FootstepSnow = new AudioClip[4];
            FootstepGravel = new AudioClip[4];
            for (uint k = 0; k < 4; k++)
            {
                FootstepDirt[k] = ForgeMetered("footstep_dirt_" + k, RuntimeAudioSynth.RenderFootstepDirt(0xD117u + k * 7919u));
                FootstepStone[k] = ForgeMetered("footstep_stone_" + k, RuntimeAudioSynth.RenderFootstepStone(0x5709u + k * 7919u));
                // F30: two new grounds — snow crunch (powder, no ring) and gravel rattle.
                FootstepSnow[k] = ForgeMetered("footstep_snow_" + k, RuntimeAudioSynth.RenderFootstepSnow(0x5A0Bu + k * 7919u));
                FootstepGravel[k] = ForgeMetered("footstep_gravel_" + k, RuntimeAudioSynth.RenderFootstepGravel(0x96A5u + k * 7919u));
            }
            BirdLoop = ForgeMetered("biome_birds", RuntimeAudioSynth.RenderBirdChirps(0xB19Du));
            CricketLoop = ForgeMetered("biome_crickets", RuntimeAudioSynth.RenderCrickets(0xC91Cu));
            Inn = ForgeMetered("inn", RuntimeAudioSynth.RenderInn(0x1AA7u));
            Doors = new AudioClip[System.Enum.GetValues(typeof(DoorSound)).Length][];
            for (int kind = 0; kind < Doors.Length; kind++)
            {
                Doors[kind] = new AudioClip[2];
                for (uint k = 0; k < 2; k++) Doors[kind][k] = ForgeMetered("door_" + ((DoorSound)kind).ToString().ToLowerInvariant() + "_" + k, RuntimeAudioSynth.RenderDoor((DoorSound)kind, 0xD0012u + (uint)kind * 7919u + k * 104729u));
            }
            DoorCreak = ForgeMetered("door_creak", RuntimeAudioSynth.RenderDoorCreak(0xC4EA7u));
            Hit = ForgeMetered("hit_impact", RuntimeAudioSynth.RenderHitImpact(0x1417u));
            Swing = ForgeMetered("swing_whoosh", RuntimeAudioSynth.RenderSwingWhoosh(0x51117u));
            var drawnBack = RuntimeAudioSynth.RenderSwingWhoosh(0x51118u);
            System.Array.Reverse(drawnBack); // it swells instead of dying away
            Windup = ForgeMetered("windup", drawnBack);
            Hurt = ForgeMetered("hurt", RuntimeAudioSynth.RenderHitImpact(0x141Cu, pitch: 0.65f, decayScale: 1.3f, thumpAmount: 1.3f));
            Block = ForgeMetered("block", RuntimeAudioSynth.RenderHitImpact(0x141Du, pitch: 3.4f, decayScale: 1.6f, thumpAmount: 0.3f));
            Ward = ForgeMetered("ward", RuntimeAudioSynth.RenderHitImpact(0x141Eu, pitch: 5f, decayScale: 3f, thumpAmount: 0f));
            Fizzle = ForgeMetered("fizzle", RuntimeAudioSynth.RenderFootstepSnow(0x5A0Cu)); // a handful of sparks going out
            _hitVariants = new System.Collections.Generic.Dictionary<string, AudioClip>
            {
                ["flesh"] = Hit,
                ["bone"] = ForgeMetered("hit_bone", RuntimeAudioSynth.RenderHitImpact(0x1418u, pitch: 1.9f, decayScale: 0.55f, thumpAmount: 0.5f)),
                ["hide"] = ForgeMetered("hit_hide", RuntimeAudioSynth.RenderHitImpact(0x1419u, pitch: 0.8f, decayScale: 0.9f, thumpAmount: 1.1f)),
                ["chitin"] = ForgeMetered("hit_chitin", RuntimeAudioSynth.RenderHitImpact(0x141Au, pitch: 2.6f, decayScale: 0.35f, thumpAmount: 0.4f)),
                ["wail"] = ForgeMetered("hit_wail", RuntimeAudioSynth.RenderHitImpact(0x141Bu, pitch: 0.6f, decayScale: 2.2f, thumpAmount: 0.15f)),
            };
            Wind = Synth("forge_wind", 3.0f, (t, rng) => (rng() * 2f - 1f) * 0.16f, smooth: 24);
            Rain = ForgeMetered("rain_loop", RenderRain(0xA17EBu)); // F25: hiss bed + droplet ticks
            Sting = Synth("forge_sting", 0.45f, (t, rng) =>
                Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(660f, 110f, t) * t) * Mathf.Pow(1f - t, 2f) * 0.6f, smooth: 0);
            Click = Synth("forge_click", 0.05f, (t, rng) =>
                Mathf.Sin(2f * Mathf.PI * 1320f * t) * Mathf.Pow(1f - t, 4f) * 0.5f, smooth: 0);
            Debug.Log("[Audio] forged v2 foley set (8 footsteps, creak, hit) + wind/sting/click.");
        }

        // F25: PhISM-flavoured rain — a lowpassed noise bed (the body of the shower) under sparse
        // bright droplet ticks (short decaying sine pops). A 4s loop; the metric log is the DoD proof.
        private static float[] RenderRain(uint seed)
        {
            int count = (int)(RuntimeAudioSynth.Rate * 4f);
            var data = new float[count];
            uint s = seed == 0 ? 1u : seed;
            float Next() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s & 0xFFFFFF) / (float)0x1000000; }

            for (int i = 0; i < count; i++)
                data[i] = (Next() * 2f - 1f) * 0.22f;
            for (int pass = 0; pass < 6; pass++) // soften the noise into a shower bed
                for (int i = 1; i < count; i++)
                    data[i] = (data[i] + data[i - 1]) * 0.5f;

            for (int drop = 0; drop < 260; drop++)
            {
                int at = (int)(Next() * (count - 300));
                float freq = 2000f + Next() * 1400f;
                float amp = (0.10f + Next() * 0.16f) * 0.45f;
                for (int j = 0; j < 240; j++)
                {
                    float tt = j / 240f;
                    data[at + j] += Mathf.Sin(2f * Mathf.PI * freq * (j / (float)RuntimeAudioSynth.Rate))
                                    * amp * Mathf.Pow(1f - tt, 3f);
                }
            }
            return data;
        }

        // F11-DoD: PNG proofs are silent — the honest audible evidence is numeric. Every forged clip
        // logs duration + RMS + a zero-crossing centroid so "thud not bell" is assertable from the log.
        private static AudioClip ForgeMetered(string name, float[] data)
        {
            Debug.Log($"[AudioForge] {name}: len={data.Length / (float)RuntimeAudioSynth.Rate:0.00}s " +
                      $"rms={RuntimeAudioSynth.Rms(data):0.000} centroid={RuntimeAudioSynth.CentroidHz(data):0}Hz");
            return RuntimeAudioSynth.ToClip(name, data);
        }

        private static AudioClip Synth(string name, float seconds, System.Func<float, System.Func<float>, float> wave, int smooth)
        {
            const int rate = 22050;
            int count = Mathf.CeilToInt(seconds * rate);
            var data = new float[count];
            uint state = 2463534242u; // fixed seed: same clip every run (determinism contract)
            System.Func<float> rng = () =>
            {
                state ^= state << 13; state ^= state >> 17; state ^= state << 5;
                return (state & 0xFFFFFF) / (float)0x1000000;
            };
            for (int i = 0; i < count; i++)
                data[i] = wave(i / (float)count, rng);
            for (int pass = 0; pass < smooth; pass++) // cheap lowpass: noise → soft thud / wind
                for (int i = 1; i < count; i++)
                    data[i] = (data[i] + data[i - 1]) * 0.5f;
            var clip = AudioClip.Create(name, count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }

    /// <summary>Player-rig audio behaviour: motion-driven footsteps + looping ambience + encounter sting.
    /// SFX v2 (DOOM s_sound recipe): a fixed CHANNEL POOL with priority eviction, same-origin dedup and
    /// distance attenuation replaces the single one-shot source.</summary>
    public sealed class RuntimeAudioDirector : MonoBehaviour
    {
        private CharacterController _controller;
        private static RuntimeAudioDirector s_current;
        private AudioSource _ambience, _inn;
        private Vector3 _lastPos;
        private float _stepClock;
        private int _stepVariant;
        // From now on: the stamps outlive the scene, and a new rig must not play the last fight again.
        private int _hitStampSeen = WorldCombatFeedbackFeed.HitStamp;
        private int _windupSeen = WorldCombatFeedbackFeed.WindupStamp;
        private int _myBlowSeen = WorldCombatFeedbackFeed.MyBlowStamp;
        private int _foeBlowSeen = WorldCombatFeedbackFeed.FoeBlowStamp;

        // DOOM channel pool: 8 channels, each remembers its origin id + priority.
        private readonly AudioSource[] _channels = new AudioSource[8];
        private readonly int[] _channelOrigin = new int[8];
        private readonly int[] _channelPriority = new int[8];
        private AudioSource _oneShot; // legacy alias = channel 0 (sting/click callers)

        /// <summary>Play a clip on the pool: same-origin replaces, else free slot, else evict lower priority.
        /// Louder when near, and from the side where it happens.</summary>
        public void PlayAt(int originId, AudioClip clip, float volume, int priority, Vector3 worldPos)
        {
            // F32: the user's SFX volume rides every one-shot.
            volume *= EmberCrpg.Presentation.Ember.UI.Options.RuntimePlayerSettings.SfxVolume;
            // distance attenuation (DOOM close/clip distances scaled to our town: full <8m, silent >64m)
            float d = Vector3.Distance(transform.position, worldPos);
            if (d > 64f) return;
            float atten = d < 8f ? 1f : 1f - ((d - 8f) / 56f);

            int slot = -1;
            for (int i = 0; i < _channels.Length; i++)
                if (_channelOrigin[i] == originId && _channels[i].isPlaying) { slot = i; break; } // origin dedup
            if (slot < 0)
                for (int i = 0; i < _channels.Length; i++)
                    if (!_channels[i].isPlaying) { slot = i; break; } // free channel
            if (slot < 0)
            {
                int lowest = 0;
                for (int i = 1; i < _channels.Length; i++)
                    if (_channelPriority[i] < _channelPriority[lowest]) lowest = i;
                if (_channelPriority[lowest] >= priority) return; // everything louder matters more
                slot = lowest; // priority eviction
            }

            _channels[slot].Stop();
            _channelOrigin[slot] = originId;
            _channelPriority[slot] = priority;
            _channels[slot].pitch = 0.94f + ((originId * 2654435761u) % 13u) / 100f; // DOOM pitch variation
            var aside = worldPos - transform.position;
            aside.y = 0f;
            _channels[slot].panStereo = aside.sqrMagnitude < 0.25f ? 0f : 0.8f * Vector3.Dot(transform.right, aside.normalized);
            _channels[slot].PlayOneShot(clip, volume * atten);
        }

        private Vector3 PlaceOf(ulong actorId)
        {
            var figure = EmberCrpg.Presentation.Ember.Views.ActorView.Of(actorId);
            return figure != null ? figure.position : transform.position;
        }

        /// <summary>A foe takes a step. One hears it before one sees it, and from which side.</summary>
        public static void PlayFoeStep(Vector3 feet, int foe)
        {
            if (s_current == null) return;
            float near = 1f - Vector3.Distance(s_current.transform.position, feet) / 16f;
            if (near <= 0f) return;
            var pool = s_current.StepsOn(s_current._groundKind);
            s_current.PlayAt(2000 + foe % 1000, pool[++s_current._stepVariant % pool.Length], 0.9f * near, priority: 1, feet);
        }

        private AudioClip[] StepsOn(string ground) => ground == "gravel" ? RuntimeAudioForge.FootstepGravel
            : ground == "stone" ? RuntimeAudioForge.FootstepStone
            : ground == "snow" ? RuntimeAudioForge.FootstepSnow
            : RuntimeAudioForge.FootstepDirt;

        public static void Attach(GameObject playerRig)
        {
            if (playerRig == null || playerRig.GetComponent<RuntimeAudioDirector>() != null) return;
            RuntimeAudioForge.EnsureForged();
            playerRig.AddComponent<RuntimeAudioDirector>();
            // F28: signature-spell consumer rides the same rig (lantern orb + recall snap).
            if (playerRig.GetComponent<RuntimeSpellFxView>() == null)
                playerRig.AddComponent<RuntimeSpellFxView>();
            if (playerRig.GetComponent<RuntimeLanternView>() == null)
                playerRig.AddComponent<RuntimeLanternView>();
            if (playerRig.GetComponent<RuntimeOwnShadow>() == null)
                playerRig.AddComponent<RuntimeOwnShadow>();
            // F33: the post-FX rig (bloom + vignette + context grade).
            if (playerRig.GetComponent<RuntimePostFxView>() == null)
                playerRig.AddComponent<RuntimePostFxView>();
            // F34: the 5-minute autosave cadence.
            if (playerRig.GetComponent<RuntimeAutosaveView>() == null)
                playerRig.AddComponent<RuntimeAutosaveView>();
        }

        // Built floors are named slabs ("Floor", "CorrFloor", "ChamberFloor"); raw terrain is a Terrain
        // collider. 1.5m is enough to see the ground from the rig's capsule centre.
        private bool IsOnBuiltFloor()
        {
            if (Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down, out var hitInfo, 1.8f))
                return hitInfo.collider != null && hitInfo.collider.name.Contains("Floor");
            return false;
        }

        // F30: FOUR grounds — the delve's slabs ("CorrFloor"/"ChamberFloor"/"RoomFloor") rattle as
        // GRAVEL, other built floors ring the stone bank, open terrain crunches as SNOW while the
        // sky says so, and everything else stays dirt. Logged once per change.
        private string _groundKind = "dirt";
        private string GroundKind()
        {
            string kind = "dirt";
            if (Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down, out var hitInfo, 1.8f)
                && hitInfo.collider != null && hitInfo.collider.name.Contains("Floor"))
            {
                var n = hitInfo.collider.name;
                kind = (n.StartsWith("Corr") || n.StartsWith("Chamber") || n.StartsWith("Room"))
                    ? "gravel" : "stone";
            }
            else if (RuntimeWeatherMirror.Kind == "snow")
            {
                kind = "snow";
            }
            if (kind != _groundKind)
            {
                _groundKind = kind;
                Debug.Log($"[Audio] footsteps surface={kind}");
            }
            return kind;
        }

        /// <summary>F11 door v2 ("kapı sesi tiz zil gibiydi" root fix): doors creak — the EKS stick-slip
        /// clip on the channel pool with the door as origin (dedup: a re-trigger replaces, never stacks).
        /// The old wiring literally played the 1320Hz UI click.</summary>
        public static void PlayDoorCreak(Vector3 doorWorldPos)
        {
            if (s_current == null) return;
            int origin = 100 + (Mathf.RoundToInt(doorWorldPos.x) * 73856093 ^ Mathf.RoundToInt(doorWorldPos.z) * 19349663) % 1000;
            s_current.PlayAt(origin, RuntimeAudioForge.DoorCreak, 0.8f, priority: 2, doorWorldPos);
        }

        /// <summary>The door of a house. Whatever happens to it next takes the place of what is still sounding, so one door is never
        /// heard twice at once.</summary>
        public static void PlayDoor(DoorSound sound, Vector3 doorWorldPos, float volume = 0.8f)
        {
            if (s_current == null || volume <= 0f) return;
            int origin = 5000 + ((Mathf.RoundToInt(doorWorldPos.x * 2f) * 73856093 ^ Mathf.RoundToInt(doorWorldPos.z * 2f) * 19349663) & 0xFFF);
            var clips = RuntimeAudioForge.Doors[(int)sound];
            LastDoor = (sound, doorWorldPos, ++_doorsPlayed);
            s_current.PlayAt(origin, clips[_doorsPlayed % clips.Length], volume, priority: 2, doorWorldPos);
        }

        private static int _doorsPlayed;
        /// <summary>What was heard of a door last, and how many sounds of doors that makes.</summary>
        public static (DoorSound Sound, Vector3 At, int Count) LastDoor { get; private set; }

        private AudioSource _rain;

        /// <summary>F25: the rain hiss loop — on while it rains, off otherwise (lazy looping source).</summary>
        public static void SetRainLoop(bool on)
        {
            var self = s_current;
            if (self == null) return;
            if (self._rain == null)
            {
                self._rain = self.gameObject.AddComponent<AudioSource>();
                self._rain.loop = true;
                self._rain.playOnAwake = false;
                self._rain.clip = RuntimeAudioForge.Rain;
            }
            if (on && !self._rain.isPlaying) { self._rain.Play(); Debug.Log("[Weather] rain loop ON."); }
            else if (!on && self._rain.isPlaying) { self._rain.Stop(); Debug.Log("[Weather] rain loop OFF."); }
        }

        /// <summary>Buyer feel: the swing cuts air even on a MISS.</summary>
        public static void PlaySwing(Vector3 atWorldPos) => PlayOwn(RuntimeAudioForge.Swing, atWorldPos);

        /// <summary>A spell swells while the hands gather it and rings when it leaves them. A fizzle comes with the blow feed.</summary>
        public static void PlaySpellGathers(Vector3 atWorldPos) => PlayOwn(RuntimeAudioForge.Windup, atWorldPos);
        public static void PlaySpellLeaves(Vector3 atWorldPos) => PlayOwn(RuntimeAudioForge.Ward, atWorldPos);

        private static void PlayOwn(AudioClip clip, Vector3 atWorldPos)
        {
            if (s_current != null) s_current.PlayAt(31, clip, 0.5f, priority: 3, atWorldPos);
        }

        public static void PlayUiClick()
        {
            if (s_current == null) return;
            s_current._oneShot.panStereo = 0f;
            s_current._oneShot.PlayOneShot(RuntimeAudioForge.Click, 0.7f * EmberCrpg.Presentation.Ember.UI.Options.RuntimePlayerSettings.SfxVolume);
        }

        private void Awake()
        {
            s_current = this;
            _controller = GetComponent<CharacterController>();
            for (int i = 0; i < _channels.Length; i++)
            {
                _channels[i] = gameObject.AddComponent<AudioSource>();
                _channels[i].playOnAwake = false;
                _channelPriority[i] = int.MinValue;
            }
            _oneShot = _channels[0];
            Debug.Log("[Audio] SFX channel pool ready (8 channels, priority eviction + origin dedup + distance attenuation).");
            _ambience = gameObject.AddComponent<AudioSource>();
            _ambience.clip = RuntimeAudioForge.Wind;
            _ambience.loop = true;
            _ambience.Play();
            // F30: the biome layer rides OVER the wind — birds by day, crickets by night,
            // silent under a roof (built floor = interior/delve).
            _biome = gameObject.AddComponent<AudioSource>();
            _biome.loop = true;
            // The hearth of the inn: the way there can be found by ear.
            if (RuntimeInteriorInfo.TavernWorld != Vector3.zero)
            {
                _inn = new GameObject("InnSound").AddComponent<AudioSource>();
                _inn.transform.position = RuntimeInteriorInfo.TavernWorld + Vector3.up;
                _inn.clip = RuntimeAudioForge.Inn;
                _inn.loop = true;
                _inn.spatialBlend = 1f;
                _inn.dopplerLevel = 0f;
                _inn.rolloffMode = AudioRolloffMode.Linear;
                _inn.minDistance = 3f;
                _inn.maxDistance = 24f;
                _inn.Play();
            }
            _lastPos = transform.position;
            Debug.Log("[Audio] rig attached — ambience playing, footsteps armed.");
        }

        private AudioSource _biome;
        private string _biomeLayer = "none";
        private float _nextBiomePoll, _shelter;
        private bool _underRoof;

        // F30: pick the biome layer from the world clock + the roof over your head.
        private void TickBiomeLayer()
        {
            float level = EmberCrpg.Presentation.Ember.UI.Options.RuntimePlayerSettings.AmbienceVolume;
            if (Time.unscaledTime >= _nextBiomePoll)
            {
                _nextBiomePoll = Time.unscaledTime + 0.25f;
                _underRoof = IsOnBuiltFloor();
            }
            // Under a roof the weather is something one hears through the walls.
            _shelter = Mathf.MoveTowards(_shelter, _underRoof ? 1f : 0f, Time.unscaledDeltaTime * 2f);
            _ambience.volume = 0.35f * level * Mathf.Lerp(1f, 0.3f, _shelter);
            _biome.volume = 0.12f * level * (1f - _shelter);
            if (_rain != null) _rain.volume = 0.55f * level * Mathf.Lerp(1f, 0.4f, _shelter);
            if (_inn != null) _inn.volume = 0.7f * level;
            int hour = RuntimeFieldMirror.HourOfDay;
            string layer = _shelter >= 1f ? "none" : hour >= 20 || hour < 6 ? "crickets" : "birds";
            if (layer == _biomeLayer) return;
            _biomeLayer = layer;
            if (layer == "none")
            {
                _biome.Stop();
            }
            else
            {
                _biome.clip = layer == "birds" ? RuntimeAudioForge.BirdLoop : RuntimeAudioForge.CricketLoop;
                _biome.Play();
            }
            Debug.Log($"[Audio] biome layer={layer} (hour={hour}).");
        }

        private void Update()
        {
            TickBiomeLayer(); // F30: birds by day, crickets by night, silence under a roof

            // Footsteps from REAL horizontal motion (grounded), not key state.
            var pos = transform.position;
            var delta = pos - _lastPos;
            delta.y = 0f;
            _lastPos = pos;
            bool grounded = _controller == null || _controller.isGrounded;
            if (grounded && delta.magnitude / Mathf.Max(Time.deltaTime, 0.0001f) > 1.2f)
            {
                _stepClock += Time.deltaTime;
                if (_stepClock >= 0.45f)
                {
                    _stepClock = 0f;
                    // F11 surface pick → F30 four grounds: the ray names the slab (delve = gravel,
                    // interior = stone) and the sky names the powder (snow weather) — else dirt.
                    var pool = StepsOn(GroundKind());
                    _stepVariant = (_stepVariant + 1) % pool.Length;
                    PlayAt(originId: 1, pool[_stepVariant], 0.8f, priority: 1, transform.position);
                }
            }

            ulong enemy = EmberCrpg.Presentation.Ember.Adapters.WorldEncounterStingFeed.Consume();
            if (enemy != 0UL)
                PlayAt(originId: 2, RuntimeAudioForge.Sting, 0.9f, priority: 5, PlaceOf(enemy));

            // F10/F11 hit feel: the modal thud is the red flash's audible twin (stamp feed, see
            // WorldCombatFeedbackFeed — strikes resolve while the combat modal pauses timeScale).
            if (WorldCombatFeedbackFeed.HitStamp != _hitStampSeen)
            {
                _hitStampSeen = WorldCombatFeedbackFeed.HitStamp;
                // F29: the thud matches the BODY — bone clicks, hide thuds, chitin snaps, wisps ring.
                var material = WorldCombatFeedbackFeed.HitMaterial;
                Debug.Log($"[Audio] hit variant={material}");
                PlayAt(originId: 5, RuntimeAudioForge.HitVariant(material), 0.85f, priority: 4, PlaceOf(WorldCombatFeedbackFeed.HitTargetId));
            }
            if (WorldCombatFeedbackFeed.MyBlowStamp != _myBlowSeen)
            {
                _myBlowSeen = WorldCombatFeedbackFeed.MyBlowStamp;
                // A miss needs nothing more: the whoosh of the swing is its sound.
                if (WorldCombatFeedbackFeed.MyBlow == Blow.Blocked)
                    PlayAt(originId: 5, RuntimeAudioForge.Block, 0.7f, priority: 4, PlaceOf(WorldCombatFeedbackFeed.MyBlowTargetId));
                else if (WorldCombatFeedbackFeed.MyBlow == Blow.Fizzled)
                    PlayAt(originId: 31, RuntimeAudioForge.Fizzle, 0.7f, priority: 4, transform.position);
            }
            if (WorldCombatFeedbackFeed.WindupStamp != _windupSeen)
            {
                _windupSeen = WorldCombatFeedbackFeed.WindupStamp;
                var cue = WorldCombatFeedbackFeed.Attack switch
                {
                    Simulation.Combat.FoeMove.Web => RuntimeAudioForge.Swing,
                    Simulation.Combat.FoeMove.Touch => RuntimeAudioForge.Ward,
                    Simulation.Combat.FoeMove.Bite => RuntimeAudioForge.Hurt,
                    _ => RuntimeAudioForge.Windup
                };
                PlayAt(originId: 3, cue, 0.7f, priority: 4, PlaceOf(WorldCombatFeedbackFeed.WindupId));
            }
            if (WorldCombatFeedbackFeed.FoeBlowStamp != _foeBlowSeen)
            {
                _foeBlowSeen = WorldCombatFeedbackFeed.FoeBlowStamp;
                var blow = WorldCombatFeedbackFeed.FoeBlow;
                PlayAt(originId: 4, blow == Blow.Hit ? RuntimeAudioForge.Hurt : blow == Blow.Blocked ? RuntimeAudioForge.Block
                    : blow == Blow.Warded ? RuntimeAudioForge.Ward : RuntimeAudioForge.Swing, 0.85f, priority: 5, PlaceOf(WorldCombatFeedbackFeed.EnemyStrikeId));
            }
        }
    }
}
