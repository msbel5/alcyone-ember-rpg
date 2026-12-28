using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EmberCrpg.Presentation.Ember.UI.Options;
using EmberCrpg.Simulation.Diagnostics;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.Audio
{
    public enum EarState { Quiet, Listening, Working, Release }

    /// <summary>Where the sound comes from. The tests have one that needs no microphone.</summary>
    public interface IEar
    {
        /// <summary>Null, or why it cannot listen.</summary>
        string Open(string device, int seconds);
        /// <summary>False once the device is gone or gives nothing.</summary>
        bool Alive { get; }
        /// <summary>Everything since it was opened, one channel at <see cref="SpeechRecognizer.Rate"/>, and it is shut.</summary>
        float[] Close();
    }

    /// <summary>
    /// The microphone, for whoever has switched it on. It listens while a key or a button is held and at no other time. What it
    /// hears stays in memory until the words are out of it and is wiped then. The words go into the line the player is
    /// writing. Sending them is a deed of its own, so nothing that was misheard ever happens by itself.
    /// </summary>
    public sealed class VoiceInput : MonoBehaviour
    {
        public const int Longest = 12;
        private const float Shortest = 0.35f, Silence = 0.006f, WhileListening = 0.08f;
        private static readonly EmberLogger Log = EmberLog.For("ear");

        public static Func<IEar> NewEar = () => new Microphone_();
        public static Func<bool> HasFocus = () => Application.isFocused;
        /// <summary>Words that are likely here, asked for each time.</summary>
        public static Func<string> Hint = () => string.Empty;

        private static VoiceInput _self;

        /// <summary>The player has switched the microphone on and there is something to understand it with.</summary>
        public static bool IsOffered => RuntimePlayerSettings.Microphone && SpeechRecognizer.Available;
        public static EarState State => _self == null ? EarState.Quiet : _self._state;
        public static float Seconds => State == EarState.Listening ? Time.unscaledTime - _self._since : 0f;
        /// <summary>What went wrong last, in words for the player, or null.</summary>
        public static string Problem { get; private set; }
        internal static void DraftFull() => Problem = "The words do not fit. Shorten the draft and try again.";

        private EarState _state;
        private IEar _ear;
        private float _since, _volume;
        private Action<string> _heard;
        private CancellationTokenSource _stop;
        private Task<string> _work;

        /// <summary>Begins to listen. Only ever called while somebody holds a key or a button down.</summary>
        public static bool Begin(Action<string> heard)
        {
            Problem = !RuntimePlayerSettings.Microphone ? "The microphone is switched off. Audio & Display has the switch."
                : !SpeechRecognizer.Available ? "There is nothing here to understand speech with. You can write instead." : null;
            if (Problem != null || State != EarState.Quiet || heard == null || !HasFocus()) return false;
            if (_self == null) _self = new GameObject("VoiceInput").AddComponent<VoiceInput>(); // it ends with the scene
            var ear = NewEar();
            Problem = ear.Open(RuntimePlayerSettings.MicrophoneDevice, Longest);
            if (Problem != null) return false;
            SpeechDirector.GiveWay(true);
            (_self._ear, _self._heard, _self._since, _self._state) = (ear, heard, Time.unscaledTime, EarState.Listening);
            _self._volume = AudioListener.volume;
            AudioListener.volume = _self._volume * WhileListening;
            Log.Info("listening");
            return true;
        }

        /// <summary>The key was let go: what was said is made into words.</summary>
        public static void End()
        {
            if (State != EarState.Listening && State != EarState.Release) return;
            if (!HasFocus()) { Cancel("It stopped listening when you left the window."); return; }
            if (State == EarState.Listening) _self.Understand();
            else if (_self._work == null) _self.Rest();
            else _self._state = EarState.Working;
            SpeechDirector.GiveWay(false);
        }

        /// <summary>Forgets what was heard. For a second thought, another page, another window and a device that is gone.</summary>
        public static void Cancel(string because = null)
        {
            if (_self == null || _self._state == EarState.Quiet) return;
            if (_self._state == EarState.Listening) Wipe(_self.Shut());
            if (_self._state != EarState.Working) SpeechDirector.GiveWay(false, discard: true);
            _self._stop?.Cancel();
            _self.Rest();
            Problem = because;
            Log.Info("cancelled");
        }

        private float[] Shut()
        {
            var sound = _ear.Close();
            _ear = null;
            AudioListener.volume = _volume;
            return sound;
        }

        private static void Wipe(float[] sound)
        {
            if (sound != null) Array.Clear(sound, 0, sound.Length);
        }

        private void Rest()
        {
            _state = EarState.Quiet;
            _heard = null;
            _work = null;
            _stop?.Dispose();
            _stop = null;
        }

        private void Understand()
        {
            var sound = Shut();
            float loudest = sound.Length == 0 ? 0f : sound.Max(Mathf.Abs);
            if (sound.Length < Shortest * SpeechRecognizer.Rate || loudest < Silence)
            {
                Problem = sound.Length < Shortest * SpeechRecognizer.Rate ? "Hold it down while you speak." : "Nothing was to be heard. Is the microphone muted?";
                Wipe(sound);
                Rest();
                Log.Info("nothing heard");
                return;
            }
            _state = EarState.Working;
            _stop = new CancellationTokenSource();
            _since = Time.unscaledTime;
            var stop = _stop.Token;
            string hint = Hint?.Invoke();
            _work = Task.Run(async () =>
            {
                try { return await SpeechRecognizer.Transcribe(sound, hint, stop).ConfigureAwait(false); }
                finally { Wipe(sound); }
            }); // the finally must wipe the samples even if cancelled before the task starts
        }

        private void Update()
        {
            if (_state != EarState.Quiet && (!HasFocus() || !RuntimePlayerSettings.Microphone))
            {
                Cancel("It stopped listening when you left the window or switched the microphone off.");
                return;
            }
            if (_state == EarState.Listening)
            {
                if (Seconds >= Longest)
                {
                    // Stop the device now. Neither playback nor a draft may resume until physical release.
                    Understand();
                    _state = EarState.Release;
                }
                else if (!_ear.Alive) Cancel("The microphone is gone.");
            }
            if (_state != EarState.Working || _work == null || !_work.IsCompleted) return;
            string words = _work.Status == TaskStatus.RanToCompletion ? _work.Result : null;
            if (_work.IsFaulted) Log.Warn("failed: " + _work.Exception.GetBaseException().GetType().Name);
            Log.Info($"done in={(Time.unscaledTime - _since) * 1000f:0} ms words={(words == null ? "failed" : words.Length == 0 ? "none" : "some")} model={SpeechRecognizer.Model}"); // never what was said
            Problem = words == null ? "That could not be made into words. You can write instead." : words.Length == 0 ? "No words were in it." : null;
            var heard = _heard;
            Rest();
            if (!string.IsNullOrEmpty(words)) heard?.Invoke(words);
        }

        private void OnDestroy()
        {
            if (_state != EarState.Quiet && _self == this) Cancel();
            if (_self == this) _self = null;
        }

        // The one Unity gives.
        private sealed class Microphone_ : IEar
        {
            private AudioClip _clip;
            private string _device;
            private float _opened;

            public string Open(string device, int seconds)
            {
                if (Microphone.devices.Length == 0) return "No microphone is connected.";
                _device = Microphone.devices.Contains(device) ? device : null; // the one Windows prefers
                _clip = Microphone.Start(_device, false, seconds + 1, SpeechRecognizer.Rate);
                _opened = Time.unscaledTime;
                return _clip == null ? "The microphone does not answer. Windows may keep it from the game: Settings, Privacy, Microphone." : null;
            }

            public bool Alive => Microphone.IsRecording(_device) && (Time.unscaledTime - _opened < 1.5f || Microphone.GetPosition(_device) > 0);

            public float[] Close()
            {
                int length = Microphone.GetPosition(_device);
                Microphone.End(_device);
                var all = new float[Mathf.Max(0, length) * _clip.channels];
                if (all.Length > 0) _clip.GetData(all, 0);
                _clip.SetData(new float[_clip.samples * _clip.channels], 0);
                int channels = _clip.channels, rate = _clip.frequency;
                Destroy(_clip);
                if (channels == 1 && rate == SpeechRecognizer.Rate) return all;
                var one = new float[(int)((long)(all.Length / channels) * SpeechRecognizer.Rate / rate)];
                for (int i = 0; i < one.Length; i++) one[i] = all[Mathf.Min(all.Length - 1, (int)((long)i * rate / SpeechRecognizer.Rate) * channels)];
                Wipe(all);
                return one;
            }
        }
    }
}
