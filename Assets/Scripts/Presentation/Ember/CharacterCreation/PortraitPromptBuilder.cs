using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Generation;
using EmberCrpg.Simulation.CharacterCreation;

namespace EmberCrpg.Presentation.Ember.CharacterCreation
{
    /// <summary>The player's look as a sentence a painter understands.</summary>
    public static class PortraitPromptBuilder
    {
        public static string Build(NpcPromptJson json)
        {
            return PlayerLikeness.Being(json?.ArchetypeId)
                + " with " + Words(json?.DistinctiveFeatures, "a plain face")
                + ", wearing " + Words(new[] { json?.ClothingStyle }, "worn travelling clothes")
                + ", " + Words(new[] { json?.Accessory }, "a plain pendant")
                + ", " + Words(json?.MoodKeywords?.Take(1), "stoic") + " expression";
        }

        private static string Words(IEnumerable<string> values, string otherwise)
        {
            var kept = (values ?? Enumerable.Empty<string>()).Where(value => !string.IsNullOrWhiteSpace(value))
                .Select(value => string.Join(" ", value.Replace('_', ' ').Split((char[])null, System.StringSplitOptions.RemoveEmptyEntries)));
            string text = string.Join(", ", kept);
            return text.Length == 0 ? otherwise : text;
        }
    }
}
