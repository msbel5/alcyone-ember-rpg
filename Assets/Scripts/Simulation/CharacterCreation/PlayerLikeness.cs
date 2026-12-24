using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.CharacterCreation;
using EmberCrpg.Domain.Generation;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Forge;

namespace EmberCrpg.Simulation.CharacterCreation
{
    /// <summary>
    /// How the player's own character looks. The class dresses them, the birthsign hangs around their neck, the
    /// alignment shows in the face and two answers have left a mark. The portrait seed decides the rest, so a new
    /// roll changes the face and nothing the player chose.
    /// </summary>
    public static class PlayerLikeness
    {
        private static readonly string[] Ages = { "a young face", "a middle-aged face", "an old lined face" };
        private static readonly string[] Hair =
        {
            "cropped black hair", "short copper hair", "long blond hair", "a brown braid",
            "neat dark hair", "long grey hair", "a shaved head", "curly chestnut hair",
        };

        public static NpcPromptJson Describe(string classId, string birthsignId, string alignmentId,
            IReadOnlyList<string> answers, WorldStyle style, uint portraitSeed)
        {
            uint face = unchecked(portraitSeed * 2654435761u);
            var (clothes, hue) = Clothes(classId);
            return new NpcPromptJson(
                (face >> 8 & 1u) == 0 ? "humanoid_female" : "humanoid_male",
                hue,
                Array.FindIndex(CharacterCreationCatalog.Birthsigns.ToArray(), sign => sign.Id == birthsignId) is var place && place >= 0 ? place * 30 : 28,
                new[] { Bearing(alignmentId) },
                new[] { Ages[(face >> 12) % 3], Hair[(face >> 16) % 8], Winter(answers), Road(answers) },
                clothes,
                Keepsake(birthsignId),
                PictureWords.Age(style));
        }

        /// <summary>A text model may add one small visible thing. What the player decided stays as it is.</summary>
        public static NpcPromptJson WithDetail(NpcPromptJson own, string detail)
        {
            detail = (detail ?? string.Empty).Trim().Trim('.', '"', '\'').ToLowerInvariant();
            if (detail.Length < 4 || detail.Length > 40 || detail.Split(' ').Length > 6 || own.DistinctiveFeatures.Contains(detail)
                || !detail.All(letter => letter == ' ' || letter == '-' || letter >= 'a' && letter <= 'z')) return own;
            return new NpcPromptJson(own.ArchetypeId, own.PrimaryHueDegrees, own.SecondaryHueDegrees, own.MoodKeywords,
                own.DistinctiveFeatures.Take(4).Append(detail), own.ClothingStyle, own.Accessory, own.WorldStyleAnchor);
        }

        /// <summary>The same person in a few words, for a picture in which they are not alone.</summary>
        public static string InShort(string portraitJson)
        {
            if (!NpcPromptJsonValidator.TryValidate(portraitJson, GenericNpcBaseManifest.CreateDefault(), out var look, out _))
                return "a hooded traveller"; // a save from before the portraits
            string hair = look.DistinctiveFeatures.FirstOrDefault(feature => Hair.Contains(feature));
            return Being(look.ArchetypeId) + (hair == null ? string.Empty : " with " + hair) + " in " + look.ClothingStyle;
        }

        /// <summary>Null for a save from before the portraits.</summary>
        public static bool? IsWoman(string portraitJson)
            => NpcPromptJsonValidator.TryValidate(portraitJson, GenericNpcBaseManifest.CreateDefault(), out var look, out _)
                ? look.ArchetypeId == "humanoid_female" : (bool?)null;

        public static string Being(string archetype)
            => archetype == "humanoid_female" ? "a woman" : archetype == "humanoid_male" ? "a man" : "a traveller";

        private static (string Clothes, int Hue) Clothes(string classId) => classId switch
        {
            "warrior" => ("a mail shirt under a red surcoat", 0),
            "mage" => ("a chalk-marked dark blue robe", 225),
            "rogue" => ("a hooded cloak over dark leather", 130),
            "scholar" => ("a grey coat with a book strap", 55),
            "diplomat" => ("a dark cloak with a silver clasp", 320),
            _ => ("a weathered green travel cloak", 100),
        };

        private static string Keepsake(string birthsignId) => birthsignId switch
        {
            "the_anvil" => "an iron anvil pendant",
            "the_hammer" => "a small iron hammer pendant",
            "the_kiln" => "a fired clay kiln pendant",
            "the_ash" => "a glass vial of ash",
            "the_forgefire" => "a copper flame brooch",
            "the_spark" => "a flint and steel pendant",
            "the_wisp" => "a silver wisp charm",
            "the_beacon" => "a brass lantern pin",
            "the_pyre" => "a charred wooden amulet",
            "the_cinder" => "a black cinder pendant",
            "the_smoke" => "a smoked glass pendant",
            _ => "a red glass pendant",
        };

        private static string Bearing(string alignmentId) => alignmentId switch
        {
            "lawful_good" => "stern but kind",
            "neutral_good" => "kind",
            "chaotic_good" => "bold and warm",
            "lawful_neutral" => "stern",
            "chaotic_neutral" => "reckless",
            "lawful_evil" => "cold and proud",
            "neutral_evil" => "cold",
            "chaotic_evil" => "cruel",
            _ => "calm",
        };

        private static string Winter(IReadOnlyList<string> answers) => Answer(answers, "winter_hunger") switch
        {
            "b" => "a frost-scarred cheek",      // hunted beyond the safe road
            "c" => "a knife scar on the chin",   // took from the hoarders at night
            _ => "hollow cheeks",                // kept the ration books and ate no more than anybody
        };

        private static string Road(IReadOnlyList<string> answers) => Answer(answers, "haunted_road") switch
        {
            "b" => "a broken nose",              // stood in front of the caravan
            "c" => "narrowed eyes",              // looked for whoever profits
            _ => "a chalk mark on the brow",     // trusts in charms
        };

        private static string Answer(IReadOnlyList<string> answers, string question)
        {
            for (int i = 0; answers != null && i < answers.Count && i < CharacterCreationCatalog.Questions.Count; i++)
                if (CharacterCreationCatalog.Questions[i].Id == question) return answers[i];
            return "a";
        }
    }
}
