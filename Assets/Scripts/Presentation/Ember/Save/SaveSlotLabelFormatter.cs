using EmberCrpg.Data.Save;

namespace EmberCrpg.Presentation.Ember.Save
{
    public static class SaveSlotLabelFormatter
    {
        public static string Title(SaveSlotId slot)
        {
            switch (slot.Kind)
            {
                case SaveSlotKind.Quick: return "Quick";
                case SaveSlotKind.Auto: return "Auto";
                case SaveSlotKind.Manual: return "Manual " + (slot.Index + 1);
                case SaveSlotKind.Legacy: return "From an older version";
                default: return "Slot";
            }
        }

        /// <summary>Who, where and when in the game, then when it was saved on this computer's clock.</summary>
        public static string Detail(SaveSlotId slot, SaveSlotMetadata metadata)
        {
            if (metadata == null) return "Empty";
            var parts = new System.Collections.Generic.List<string>();
            // Older saves carry the slot's own name as their label, which the title already says.
            if (!string.IsNullOrWhiteSpace(metadata.label) && metadata.label != Title(slot)
                && metadata.label != "Quicksave" && metadata.label != "Autosave" && !metadata.label.StartsWith("Slot ", System.StringComparison.Ordinal))
                parts.Add(metadata.label);
            long minutes = System.Math.Max(0L, metadata.playtimeMinutes);
            parts.Add($"Day {minutes / 1440 + 1}, {minutes / 60 % 24:00}:{minutes % 60:00}");
            if (System.DateTime.TryParse(metadata.savedAtUtcIso, System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var saved))
                parts.Add("saved " + saved.ToLocalTime().ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture));
            return string.Join(" · ", parts);
        }

        public static string Describe(SaveSlotId slot, SaveSlotMetadata metadata)
        {
            if (metadata == null) return Title(slot) + " | Empty";

            var label = string.IsNullOrWhiteSpace(metadata.label) ? "Saved" : metadata.label;
            var scene = string.IsNullOrWhiteSpace(metadata.sceneName) ? "Unknown" : metadata.sceneName;
            var minutes = metadata.playtimeMinutes < 0 ? 0 : metadata.playtimeMinutes;
            return Title(slot) + " | " + label + " | " + scene + " | " + minutes + "m";
        }
    }
}
