using EmberCrpg.Domain.Configuration;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.UI.Options
{
    /// <summary>
    /// F32: app-level player settings - PlayerPrefs-backed (NOT world-save: volumes and mouse
    /// feel belong to the machine, not the save). Consumers read the statics live every frame
    /// or poll; the options screen writes + saves.
    /// </summary>
    public static class RuntimePlayerSettings
    {
        private const string MusicKey = "ember_music_vol";
        private const string AmbienceKey = "ember_ambience_vol";
        private const string SfxKey = "ember_sfx_vol";
        private const string VoiceKey = "ember_voice_vol";
        private const string WindowsVoiceKey = "ember_windows_voice";
        private const string SensitivityKey = "ember_mouse_sens";
        private const string InvertKey = "ember_mouse_invert";
        private const string TextScaleKey = "ember_text_scale";
        private const string GuidanceKey = "ember_quest_guidance";
        private const string CompassKey = "ember_quest_compass";
        private const string AtmosphereKey = "ember_dm_atmosphere";
        private const string PortraitKey = "ember_portrait_timeout";
        private const string RoundKey = "ember_animals_round", PeopleKey = "ember_people_round";
        private const string MicrophoneKey = "ember_microphone", MicrophoneDeviceKey = "ember_microphone_device";

        public static float MusicVolume = PlayerPrefs.GetFloat(MusicKey, 1f);
        public static float SfxVolume = PlayerPrefs.GetFloat(SfxKey, 1f);
        // Wind, birds and rain used to ride the effects level; a player who lowered it keeps that level.
        public static float AmbienceVolume = PlayerPrefs.GetFloat(AmbienceKey, SfxVolume);
        public static float VoiceVolume = PlayerPrefs.GetFloat(VoiceKey, 1f);
        /// <summary>The player prefers the voices of Windows to the ones that come with the game.</summary>
        public static bool WindowsVoice = PlayerPrefs.GetInt(WindowsVoiceKey, 0) != 0;
        /// <summary>Multiplier over the controller's authored sensitivity (0.2-3.0).</summary>
        public static float MouseSensitivity = PlayerPrefs.GetFloat(SensitivityKey, 1f);
        public static bool InvertLook = PlayerPrefs.GetInt(InvertKey, 0) != 0;
        /// <summary>Size factor of every in-game text (1.0-1.3).</summary>
        public static float TextScale = Mathf.Clamp(PlayerPrefs.GetFloat(TextScaleKey, 1f), 1f, 1.3f);
        public static bool QuestGuidance = PlayerPrefs.GetInt(GuidanceKey, 1) != 0;
        public static bool QuestCompass = PlayerPrefs.GetInt(CompassKey, 1) != 0;
        public static bool Atmosphere = PlayerPrefs.GetInt(AtmosphereKey, 1) != 0;
        /// <summary>Off until the player switches it on. Even then it listens only while a key or a button is held.</summary>
        public static bool Microphone = PlayerPrefs.GetInt(MicrophoneKey, 0) != 0;
        /// <summary>Its name, or empty for the one Windows prefers.</summary>
        public static string MicrophoneDevice = PlayerPrefs.GetString(MicrophoneDeviceKey, string.Empty);
        public static float PortraitTimeoutSeconds = PlayerPrefs.GetFloat(PortraitKey, 120f);
        /// <summary>FRP-42: goats with a body in the round instead of a drawn figure.</summary>
        public static bool AnimalsInTheRound = PlayerPrefs.GetInt(RoundKey, 1) != 0;
        // Existing explicit 0/1 preferences keep their meaning. Automatic never requires an inference device.
        public enum HumanDetail { Light, Sculpted, Auto }
        public static HumanDetail People = (HumanDetail)Mathf.Clamp(PlayerPrefs.GetInt(PeopleKey, 2), 0, 2);
        public static bool CanDrawPeople => SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null
            && SystemInfo.graphicsShaderLevel >= 35 && SystemInfo.graphicsMemorySize >= 1024 && SystemInfo.systemMemorySize >= 4096;
        public static bool PeopleInTheRound
        {
            get => People == HumanDetail.Sculpted || People == HumanDetail.Auto && CanDrawPeople;
            set => People = value ? HumanDetail.Sculpted : HumanDetail.Light;
        }

        public static void Save()
        {
            PlayerPrefs.SetFloat(MusicKey, MusicVolume);
            PlayerPrefs.SetFloat(AmbienceKey, AmbienceVolume);
            PlayerPrefs.SetFloat(SfxKey, SfxVolume);
            PlayerPrefs.SetFloat(VoiceKey, VoiceVolume);
            PlayerPrefs.SetInt(WindowsVoiceKey, WindowsVoice ? 1 : 0);
            PlayerPrefs.SetFloat(SensitivityKey, MouseSensitivity);
            PlayerPrefs.SetInt(InvertKey, InvertLook ? 1 : 0);
            PlayerPrefs.SetFloat(TextScaleKey, TextScale);
            PlayerPrefs.SetInt(GuidanceKey, QuestGuidance ? 1 : 0);
            PlayerPrefs.SetInt(CompassKey, QuestCompass ? 1 : 0);
            PlayerPrefs.SetInt(AtmosphereKey, Atmosphere ? 1 : 0);
            PlayerPrefs.SetFloat(PortraitKey, PortraitTimeoutSeconds);
            PlayerPrefs.SetInt(RoundKey, AnimalsInTheRound ? 1 : 0);
            PlayerPrefs.SetInt(PeopleKey, (int)People);
            PlayerPrefs.SetInt(MicrophoneKey, Microphone ? 1 : 0);
            PlayerPrefs.SetString(MicrophoneDeviceKey, MicrophoneDevice ?? string.Empty);
            PlayerPrefs.Save();
            ApplyToOptions();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ApplyToOptions()
        {
            var next = EmberRuntimeOptionsProvider.Current.Clone();
            next.WorldHost.ShowQuestGuidance = QuestGuidance;
            next.WorldHost.ShowQuestCompass = QuestCompass;
            next.WorldHost.ShowAtmosphere = Atmosphere;
            next.CharacterCreation.PortraitForgeTimeoutSeconds = PortraitTimeoutSeconds;
            EmberRuntimeOptionsProvider.Set(next);
        }
    }
}
