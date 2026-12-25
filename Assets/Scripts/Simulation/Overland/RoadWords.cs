using System.Linq;
using System.Text.RegularExpressions;
using EmberCrpg.Simulation.AiDm;

namespace EmberCrpg.Simulation.Overland
{
    /// <summary>Reads a typed sentence as one of the answers that are open just now. A question, a "not" or an "if" is talk,
    /// and what is not on offer is not read into it.</summary>
    public static class RoadWords
    {
        private static readonly (string Choice, string Verb, string Needs)[] Rows =
        {
            ("share", @"(?:share|give|offer|hand)\b", @"\b(?:food|meal|bread|rations?|provisions?|eat)\b"),
            ("pay", @"(?:pay|hand over|give|offer)\b", @"\b(?:toll|gold|coins?|money|you)\b"),
            ("captain", @"(?:ask|beg|have|get)\b", @"\bcaptain\b"),
            ("sit", @"(?:sit|wait)\b", @"\b(?:down|with|together|you)\b"),
            ("talk", @"(?:bluff|lie|talk|persuade|convince|deceive|trick|fool|joke)\b", null),
            (RoadEvents.Fight, @"(?:draw|attack|fight|strike|charge)\b", null),
            (RoadEvents.Pass, @"(?:go round|go around|walk round|walk around|go on|move on|leave|walk away|ride on|wave|nod)\b", null),
        };

        /// <returns>The id of the answer, or null.</returns>
        public static string Read(string input, RoadScene scene)
        {
            var text = (input ?? string.Empty).Trim().ToLowerInvariant();
            if (scene == null || text.Length == 0 || text.Contains("?") || Regex.IsMatch(text, @"\b(?:if|not|never|don['’]?t|won['’]?t|would|might|could|should|unless)\b")) return null;
            bool Open(string choice) => scene.Choices.Any(offered => offered.Id == choice);
            if (PlayerActionRules.Parse(text) == PlayerAttempt.FirstAid && !PlayerActionRules.TreatSelf(text)) return Open("dress") ? "dress" : null;
            var words = Regex.Replace(text, @"^(?:i |/act |we )?(?:try to |attempt to |will )?", "");
            foreach (var (choice, verb, needs) in Rows)
                if (Open(choice) && Regex.IsMatch(words, "^" + verb) && (needs == null || Regex.IsMatch(words, needs))) return choice;
            return null;
        }
    }
}
