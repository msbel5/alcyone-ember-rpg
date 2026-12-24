using UnityEngine;

namespace EmberCrpg.Presentation.Ember.Audio
{
    /// <summary>
    /// W31 ('kendi aralarinda konustuklarinda da tts olmali'): nearby NPC exchanges get a SPATIAL
    /// voice. Its own host + AudioSource - never the dialog queue, so conversations and ambient
    /// mutters cannot flush each other. Piper-only by design (SAPI shares one COM queue with
    /// dialog); budget 1 concurrent voice + cooldown keeps the town murmuring, not shouting.
    /// </summary>
    public static class AmbientVoiceDirector
    {
        private static AmbientVoiceHost s_host;
        private static float s_nextOfferTime;

        // The player's own talk, the narrator and a fight come first.
        internal static bool MustBeQuiet => EmberCrpg.Presentation.Ember.UI.InGame.InGameUiController.AnyScreenOpen
            || WorldDirector.RuntimeBattleMirror.Active || SpeechPlaybackHost.Speaking;

        public static void Offer(ulong actorId, ulong voiceKey, bool? woman, string line)
        {
            if (!Application.isPlaying || string.IsNullOrWhiteSpace(line)) return;
            if (UI.Options.RuntimePlayerSettings.WindowsVoice || UI.Options.RuntimePlayerSettings.VoiceVolume <= 0f
                || !PiperSpeechSynth.Available) return;
            if (Time.unscaledTime < s_nextOfferTime || MustBeQuiet) return;
            Ensure();
            if (s_host.Busy) return;

            var anchor = Views.ActorView.Of(actorId);
            var listener = UnityEngine.Camera.main;
            if (anchor == null || listener == null) return;
            if (Vector3.Distance(listener.transform.position, anchor.position) > 18f) return; // out of earshot

            var (voice, pitch) = PiperSpeechSynth.CastFor(voiceKey, woman);
            if (!PiperSpeechSynth.TrySpeak(line, voice, out var wavPath)) return;
            s_host.Play(wavPath, pitch, anchor);
            s_nextOfferTime = Time.unscaledTime + 30f;
        }

        private static void Ensure()
        {
            if (s_host != null) return;
            s_host = new GameObject("AmbientVoiceHost").AddComponent<AmbientVoiceHost>(); // ends with the scene, like its speaker
        }
    }

    public sealed class AmbientVoiceHost : MonoBehaviour
    {
        private AudioSource _source;
        private Transform _anchor;
        private string _pendingWav;
        private float _pendingPitch;

        public bool Busy => _pendingWav != null || (_source != null && _source.isPlaying);

        public void Play(string wavPath, float pitch, Transform anchor)
        {
            EnsureSource();
            _pendingWav = wavPath;
            _pendingPitch = pitch;
            _anchor = anchor;
        }

        private void EnsureSource()
        {
            if (_source != null) return;
            _source = gameObject.AddComponent<AudioSource>();
            _source.spatialBlend = 1f;
            _source.rolloffMode = AudioRolloffMode.Linear;
            _source.minDistance = 2f;
            _source.maxDistance = 18f;
            _source.dopplerLevel = 0f;
        }

        private void Update()
        {
            if (AmbientVoiceDirector.MustBeQuiet)
            {
                _pendingWav = null;
                if (_source != null) _source.Stop();
                return;
            }
            if (_anchor != null) transform.position = _anchor.position;
            // A mutter across the street, not a stage line.
            if (_source != null) _source.volume = 0.75f * UI.Options.RuntimePlayerSettings.VoiceVolume;
            if (_pendingWav == null || _source == null || _source.isPlaying) return;
            var clip = SpeechPlaybackHost.TryLoadFinishedWavPublic(_pendingWav);
            if (clip == null) return; // piper still writing
            _pendingWav = null;
            _source.pitch = _pendingPitch;
            if (_source.clip != null) Destroy(_source.clip);
            _source.clip = clip;
            _source.Play();
        }
    }
}
