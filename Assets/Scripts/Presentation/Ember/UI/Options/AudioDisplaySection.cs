using EmberCrpg.Presentation.Ember.Forge;
using TMPro;
using UnityEngine;
using static EmberCrpg.Presentation.Ember.UI.Options.OptionsWidgets;

namespace EmberCrpg.Presentation.Ember.UI.Options
{
    /// <summary>
    /// F32: AUDIO &amp; DISPLAY - one level each for music, ambience, effects and speech, mouse feel,
    /// text size and resolution. Everything applies at once and is kept by RuntimePlayerSettings.
    /// </summary>
    [UnityEngine.Scripting.Preserve]
    public sealed class AudioDisplaySection : IOptionsSection
    {
        private static readonly float[] TextScales = { 1f, 1.15f, 1.3f };

        public string Title => "Audio & Display";
        public int Order => 20;

        private int _resolutionIndex = -1;

        public void Build(Transform mount)
        {
            Slider(mount, "Music volume", -24f, 0f, 1f, RuntimePlayerSettings.MusicVolume, "0.00",
                v => { RuntimePlayerSettings.MusicVolume = v; RuntimePlayerSettings.Save(); });
            Slider(mount, "Ambience volume", -68f, 0f, 1f, RuntimePlayerSettings.AmbienceVolume, "0.00",
                v => { RuntimePlayerSettings.AmbienceVolume = v; RuntimePlayerSettings.Save(); });
            Slider(mount, "Effects volume", -112f, 0f, 1f, RuntimePlayerSettings.SfxVolume, "0.00",
                v => { RuntimePlayerSettings.SfxVolume = v; RuntimePlayerSettings.Save(); });
            Slider(mount, "Speech volume", -156f, 0f, 1f, RuntimePlayerSettings.VoiceVolume, "0.00",
                v => { RuntimePlayerSettings.VoiceVolume = v; RuntimePlayerSettings.Save(); });
            Slider(mount, "Mouse sensitivity", -218f, 0.2f, 3f, RuntimePlayerSettings.MouseSensitivity, "0.00",
                v => { RuntimePlayerSettings.MouseSensitivity = v; RuntimePlayerSettings.Save(); });
            Toggle(mount, "Invert vertical look", -262f, RuntimePlayerSettings.InvertLook,
                v => { RuntimePlayerSettings.InvertLook = v; RuntimePlayerSettings.Save(); });

            Label(mount, "Text size", new Vector2(24f, -324f), 300f, EmberPalette.Parchment);
            TextMeshProUGUI size = null;
            size = Button(mount, TextScaleText(), new Vector2(340f, -324f), 120f, () =>
            {
                int index = System.Array.FindIndex(TextScales, s => s > RuntimePlayerSettings.TextScale + 0.01f);
                RuntimePlayerSettings.TextScale = TextScales[Mathf.Max(0, index)];
                RuntimePlayerSettings.Save();
                size.text = TextScaleText();
            });

            var resolution = Label(mount, CurrentResolutionText(), new Vector2(24f, -368f), 440f, EmberPalette.Parchment);
            Button(mount, "NEXT", new Vector2(480f, -368f), 100f, () =>
            {
                var all = Screen.resolutions;
                if (all == null || all.Length == 0) return;
                _resolutionIndex = (_resolutionIndex + 1) % all.Length;
                resolution.text = $"Resolution: {all[_resolutionIndex].width}x{all[_resolutionIndex].height} (not applied)";
            });
            Button(mount, "APPLY", new Vector2(596f, -368f), 100f, () =>
            {
                var all = Screen.resolutions;
                if (all == null || _resolutionIndex < 0 || _resolutionIndex >= all.Length) return;
                var pick = all[_resolutionIndex];
                Screen.SetResolution(pick.width, pick.height, Screen.fullScreenMode);
                resolution.text = $"Resolution: {pick.width}x{pick.height}"; // Screen.width changes next frame
            });

            Label(mount, "Voices", new Vector2(24f, -412f), 300f, EmberPalette.Parchment);
            TextMeshProUGUI voices = null;
            voices = Button(mount, VoicesText(), new Vector2(340f, -412f), 420f, () =>
            {
                if (!Audio.PiperSpeechSynth.Available) return;
                RuntimePlayerSettings.WindowsVoice = !RuntimePlayerSettings.WindowsVoice;
                RuntimePlayerSettings.Save();
                voices.text = VoicesText();
            });
            Toggle(mount, "Animals in the round", -456f, RuntimePlayerSettings.AnimalsInTheRound,
                v => { RuntimePlayerSettings.AnimalsInTheRound = v; RuntimePlayerSettings.Save(); });
            string PeopleText() => RuntimePlayerSettings.People switch
            {
                RuntimePlayerSettings.HumanDetail.Auto => RuntimePlayerSettings.CanDrawPeople ? (FigureForge.HasModel ? "People · Auto (local Forge)" : "People · Auto (sprites/cache)") : $"People · Light ({PeopleBudget.Reason})",
                RuntimePlayerSettings.HumanDetail.Sculpted => FigureForge.HasModel ? "People · 3D + local Forge" : "People · Sprites/cache",
                _ => "People · Lightweight"
            };
            TextMeshProUGUI people = null;
            people = Button(mount, PeopleText(), new Vector2(340f, -500f), 420f, () =>
            {
                RuntimePlayerSettings.People = (RuntimePlayerSettings.HumanDetail)(((int)RuntimePlayerSettings.People + 2) % 3);
                if (RuntimePlayerSettings.People == RuntimePlayerSettings.HumanDetail.Auto && !PeopleBudget.Ready)
                    PeopleBudget.Retry();
                RuntimePlayerSettings.Save();
                people.text = PeopleText();
            });

            // Nothing is asked of the system before the player asks for it: the list of devices is read when the button is pressed.
            Toggle(mount, Audio.SpeechRecognizer.Available ? $"Microphone, only while {Inputs.EmberKeys.Name("speak")} is held" : "Microphone (nothing here understands speech)", -544f, RuntimePlayerSettings.Microphone,
                v => { RuntimePlayerSettings.Microphone = v; RuntimePlayerSettings.Save(); });
            Label(mount, "Which one", new Vector2(24f, -588f), 300f, EmberPalette.Parchment);
            TextMeshProUGUI device = null;
            device = Button(mount, DeviceText(), new Vector2(340f, -588f), 420f, () =>
            {
                var all = Microphone.devices;
                int next = System.Array.IndexOf(all, RuntimePlayerSettings.MicrophoneDevice) + 1;
                RuntimePlayerSettings.MicrophoneDevice = next < all.Length ? all[next] : string.Empty;
                RuntimePlayerSettings.Save();
                device.text = all.Length == 0 ? "No microphone is connected" : DeviceText();
            });
        }

        private static string DeviceText() => string.IsNullOrEmpty(RuntimePlayerSettings.MicrophoneDevice) ? "The one Windows prefers" : RuntimePlayerSettings.MicrophoneDevice;

        private static string VoicesText() => !Audio.PiperSpeechSynth.Available ? "Windows (the game's own are not installed)"
            : RuntimePlayerSettings.WindowsVoice ? "The voices of Windows" : "The game's own voices";

        private static string TextScaleText() => Mathf.RoundToInt(RuntimePlayerSettings.TextScale * 100f) + "%";

        private static string CurrentResolutionText()
            => $"Resolution: {Screen.width}x{Screen.height} ({Screen.fullScreenMode})";
    }
}
