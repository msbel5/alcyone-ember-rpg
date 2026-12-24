using System;
using EmberCrpg.Domain.Actors;

namespace EmberCrpg.Domain.CharacterCreation
{
    /// <summary>Choices at birth. Current stats, damage and progression continue to live on the actor.</summary>
    public sealed class PlayerCreationProfile
    {
        public string ClassId { get; }
        public string BirthsignId { get; }
        public string AlignmentId { get; }
        public string BackgroundId { get; }
        public string[] SkillIds { get; }
        public string[] AttributeRolls { get; }
        public string[] AnswerChoiceIds { get; }
        public uint WorldSeed { get; }
        public uint PortraitSeed { get; }
        public string PortraitJson { get; }
        public byte[] PortraitPng { get; }
        public int PersonalitySeed { get; }
        public string PersonalHistory { get; }
        public string MissingRelation { get; }

        public PlayerCreationProfile(string classId, string birthsignId, string alignmentId, string backgroundId,
            string[] skillIds, string[] attributeRolls, string[] answers, uint worldSeed, uint portraitSeed,
            string portraitJson, byte[] portraitPng)
        {
            ClassId = classId ?? string.Empty;
            BirthsignId = birthsignId ?? string.Empty;
            AlignmentId = alignmentId ?? string.Empty;
            BackgroundId = backgroundId ?? string.Empty;
            SkillIds = Copy(skillIds);
            AttributeRolls = Copy(attributeRolls);
            AnswerChoiceIds = Copy(answers);
            WorldSeed = worldSeed;
            PortraitSeed = portraitSeed;
            PortraitJson = portraitJson ?? string.Empty;
            PortraitPng = portraitPng == null ? Array.Empty<byte>() : (byte[])portraitPng.Clone();

            // Two bits per answer, in question order. Keep the world seed independent so the
            // same town can have different ties to two characters whose class is identical.
            int seed = 0;
            for (int i = 0; i < Math.Min(10, AnswerChoiceIds.Length); i++)
                seed = seed * 4 + (AnswerChoiceIds[i] switch { "a" => 1, "b" => 2, "c" => 3, _ => 0 });
            PersonalitySeed = seed;
            MissingRelation = Answer("winter_hunger", "old friend", "sibling", "partner in crime");
            PersonalHistory = BuildHistory();
        }

        public PlayerCreationProfile WithPortraitPng(byte[] png)
            => new PlayerCreationProfile(ClassId, BirthsignId, AlignmentId, BackgroundId,
                SkillIds, AttributeRolls, AnswerChoiceIds, WorldSeed, PortraitSeed, PortraitJson, png);

        private static string[] Copy(string[] values) => values == null ? Array.Empty<string>() : (string[])values.Clone();

        private string Answer(string questionId, string a, string b, string c)
        {
            var questions = CharacterCreationCatalog.Questions;
            for (int i = 0; i < questions.Count && i < AnswerChoiceIds.Length; i++)
                if (questions[i].Id == questionId)
                    return AnswerChoiceIds[i] switch { "a" => a, "b" => b, "c" => c, _ => a };
            return a;
        }

        private string BuildHistory()
        {
            if (AnswerChoiceIds.Length < CharacterCreationCatalog.Questions.Count) return string.Empty;
            var past = Answer("winter_hunger", "kept the winter ration books", "hunted together in the winter wilds",
                "stole winter grain from the hoarders");
            var fear = Answer("haunted_road", "the dead on the road", "failing those under your protection",
                "people who profit from panic");
            var desire = Answer("ancient_map", "a path written in the stars", "the truth behind a disputed map",
                "a fortune selling forbidden maps");
            var values = Answer("border_dispute", "a sworn accord", "an independent path", "standing up to bullies");
            return $"You and your {MissingRelation} {past}. You fear {fear}, seek {desire} and value {values}.";
        }

        public int RollFor(string attribute) => ReadRoll(AttributeRolls, attribute);

        private static int ReadRoll(string[] rolls, string key)
        {
            if (rolls == null) return 0;
            foreach (var row in rolls)
            {
                if (row != null && row.StartsWith(key + "=", StringComparison.OrdinalIgnoreCase)
                    && int.TryParse(row.Substring(key.Length + 1), out var value) && value >= 3 && value <= 18)
                    return value;
            }
            return 0;
        }

        // Class scores use a 1–100 scale. Centre 4d6 drop lowest at 12 (mean 12.24)
        // and apply two points per pip. Legacy characters without rolls retain class scores.
        public static EmberStatBlock StartingStats(CharacterClass klass, Birthsign sign, string[] rolls)
        {
            int Score(EmberAttribute attribute)
            {
                int roll = ReadRoll(rolls, attribute.ToString());
                int value = klass.PrimaryStats.Get(attribute) + (roll == 0 ? 0 : 2 * (roll - 12));
                return Math.Max(EmberStatBlock.MinValue, Math.Min(EmberStatBlock.MaxValue, value));
            }
            var scores = new EmberStatBlock(Score(EmberAttribute.Mig), Score(EmberAttribute.Agi), Score(EmberAttribute.End),
                Score(EmberAttribute.Mnd), Score(EmberAttribute.Ins), Score(EmberAttribute.Pre));
            return sign == null ? scores : sign.ApplyTo(scores);
        }
    }
}
