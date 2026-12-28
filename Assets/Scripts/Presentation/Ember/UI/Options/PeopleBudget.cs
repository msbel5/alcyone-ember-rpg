using UnityEngine;
using EmberCrpg.Simulation.Diagnostics;

namespace EmberCrpg.Presentation.Ember.UI.Options
{
    /// <summary>Measure actual rendered crowds. No inference, network request or artificial load in the game loop.</summary>
    internal static class PeopleBudget
    {
        private const int SampleCount = 180, ReferenceCount = 40;
        private static readonly float[] Times = new float[SampleCount];
        private static readonly string Key = $"ember_crowd_2_{Application.version}_{SystemInfo.graphicsDeviceVendorID}_{SystemInfo.graphicsDeviceID}_{SystemInfo.graphicsMemorySize}";
        private static readonly bool Supported = SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null &&
            SystemInfo.graphicsShaderLevel >= 35 && SystemInfo.graphicsMemorySize >= 1024 && SystemInfo.systemMemorySize >= 4096;
        private static int _frame = -1, _people, _samples;
        private static int _measured = PlayerPrefs.GetInt(Key, 0);
        private static bool _pressure;
        private static float _warm;
        public static bool Ready => Supported && !_pressure && _measured >= 0;
        public static string Reason => !Supported ? "device" : _pressure ? "memory" : _measured < 0 ? "frame time" : "3D";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Listen()
        {
            Application.lowMemory -= LowMemory;
            Application.lowMemory += LowMemory;
        }

        private static void LowMemory()
        {
            _pressure = true;
            EmberLog.For("Figures").Info("automatic light mode · memory warning");
        }

        public static void Retry()
        {
            _measured = _samples = _people = 0;
            _warm = 0;
            _pressure = false;
            PlayerPrefs.DeleteKey(Key);
        }

        // Count once per frame even with several cameras. Never misdiagnose a user-imposed 30 Hz cap.
        public static void Seen()
        {
            if (_measured != 0 || !Ready || RuntimePlayerSettings.People != RuntimePlayerSettings.HumanDetail.Auto) return;
            if (_frame == Time.frameCount) { _people++; return; }
            bool crowd = _people >= ReferenceCount && _frame + 1 == Time.frameCount;
            _frame = Time.frameCount;
            _people = 1;
            if (!crowd || !Application.isFocused || Time.timeScale == 0 ||
                Application.targetFrameRate is > 0 and <= 30) return;
            _warm += Time.unscaledDeltaTime;
            if (_warm < 10f) return;
            Times[_samples++] = Time.unscaledDeltaTime * 1000;
            if (_samples < SampleCount) return;
            System.Array.Sort(Times);
            float p95 = Times[170];
            _measured = p95 <= 33.3f ? 1 : -1;
            PlayerPrefs.SetInt(Key, _measured);
            EmberLog.For("Figures").Info($"40+ visible, p95={p95:F1}ms, automatic={Reason}");
        }
    }
}
