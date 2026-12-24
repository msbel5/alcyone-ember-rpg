using UnityEngine;
using static EmberCrpg.Presentation.Ember.UI.Options.OptionsWidgets;

namespace EmberCrpg.Presentation.Ember.UI.Options
{
    /// <summary>Gameplay help and waiting times. Only settings that change something in the running game belong here.</summary>
    [UnityEngine.Scripting.Preserve]
    public sealed class SettingsSection : IOptionsSection
    {
        public string Title => "Settings";
        public int Order => 10;

        public void Build(Transform mount)
        {
            Toggle(mount, "Quest guidance", -24f, RuntimePlayerSettings.QuestGuidance,
                v => { RuntimePlayerSettings.QuestGuidance = v; RuntimePlayerSettings.Save(); });
            Label(mount, "The line that says what to do next.", new Vector2(480f, -24f), 640f, EmberPalette.ParchmentDim, 15f);
            Toggle(mount, "Quest compass", -68f, RuntimePlayerSettings.QuestCompass,
                v => { RuntimePlayerSettings.QuestCompass = v; RuntimePlayerSettings.Save(); });
            Label(mount, "Direction and distance to the current goal.", new Vector2(480f, -68f), 640f, EmberPalette.ParchmentDim, 15f);
            Slider(mount, "Portrait wait (seconds)", -130f, 5f, 300f, RuntimePlayerSettings.PortraitTimeoutSeconds, "0",
                v => { RuntimePlayerSettings.PortraitTimeoutSeconds = v; RuntimePlayerSettings.Save(); });
            Label(mount, "How long character creation waits for a drawn portrait before it uses the stock one.",
                new Vector2(24f, -166f), 1000f, EmberPalette.ParchmentDim, 15f);
            Toggle(mount, "Dungeon Master moods", -222f, RuntimePlayerSettings.Atmosphere,
                v => { RuntimePlayerSettings.Atmosphere = v; RuntimePlayerSettings.Save(); });
            Label(mount, "One extra line of mood at turning points. What happened is always told.",
                new Vector2(480f, -222f), 640f, EmberPalette.ParchmentDim, 15f);
        }
    }
}
