namespace EmberCrpg.Presentation.Ember.UI
{
    /// <summary>
    /// Cross-scene handoff for the world-gen wizard's player input.
    /// EmberWorldHost.Awake consumes <see cref="Pending"/> once and clears it.
    /// Codex ninth-pass A-P1 fix: previously the SeedWorld call ran against
    /// the menu's transient adapter and was lost on LoadScene.
    ///
    /// Codex ninth-pass G-P2: extracted from EmberWorldGenUI.cs into its own
    /// file so the EditMode/fallback harness can compile and exercise the
    /// handoff contract without needing UnityEngine on the test path.
    /// </summary>
    public sealed class EmberWorldGenIntent
    {
        public static EmberWorldGenIntent Pending { get; set; }
        public static bool ShortAdventureSelected { get; set; }
        public bool IsShortAdventure { get; set; }
        public string[] OpeningHistory { get; set; }

        // Session-durable copy of the player's approved portrait PNG. Stamped at the worldgen-launch
        // handoff and intentionally NOT cleared when Pending is consumed/nulled by the host after
        // seeding, so the in-game Character screen can still resolve the portrait long afterwards.
        public static byte[] PlayerPortraitPng { get; set; }

        public string Mood { get; }
        public string Calling { get; }
        public string Start { get; }
        public string PlayerName { get; }
        public string CharacterClassId { get; }
        public string BirthsignId { get; }
        public string AlignmentId { get; }
        public string BackgroundId { get; }
        public string[] SkillIds { get; }
        public string[] AttributeRolls { get; }
        public uint WorldSeed { get; }
        public uint PortraitSeed { get; }
        public string[] AnswerChoiceIds { get; }
        public string PortraitJson { get; }

        // The approved portrait image (real forge face if it landed during creation, else the
        // deterministic creation swatch), carried into gameplay so the Character screen can show the
        // real likeness instead of the "C" glyph fallback. Settable because it is stamped just after
        // construction at the worldgen-launch handoff (raw PNG bytes; no parse/manifest needed).
        public byte[] PortraitPng { get; set; }

        public EmberWorldGenIntent(string mood, string calling, string start)
            : this(mood, calling, start, string.Empty, string.Empty, string.Empty, null)
        {
        }

        public EmberWorldGenIntent(
            string mood,
            string calling,
            string start,
            string playerName,
            string characterClassId,
            string birthsignId,
            string[] answerChoiceIds)
            : this(mood, calling, start, playerName, characterClassId, birthsignId, answerChoiceIds, string.Empty)
        {
        }

        public EmberWorldGenIntent(
            string mood,
            string calling,
            string start,
            string playerName,
            string characterClassId,
            string birthsignId,
            string[] answerChoiceIds,
            string portraitJson)
            : this(
                mood,
                calling,
                start,
                playerName,
                characterClassId,
                birthsignId,
                string.Empty,
                string.Empty,
                null,
                null,
                0u,
                0u,
                answerChoiceIds,
                portraitJson)
        {
        }

        public EmberWorldGenIntent(
            string mood,
            string calling,
            string start,
            string playerName,
            string characterClassId,
            string birthsignId,
            string alignmentId,
            string backgroundId,
            string[] skillIds,
            string[] attributeRolls,
            uint worldSeed,
            uint portraitSeed,
            string[] answerChoiceIds,
            string portraitJson)
        {
            Mood = mood ?? string.Empty;
            Calling = calling ?? string.Empty;
            Start = start ?? string.Empty;
            PlayerName = playerName ?? string.Empty;
            CharacterClassId = characterClassId ?? string.Empty;
            BirthsignId = birthsignId ?? string.Empty;
            AlignmentId = alignmentId ?? string.Empty;
            BackgroundId = backgroundId ?? string.Empty;
            SkillIds = skillIds ?? new string[0];
            AttributeRolls = attributeRolls ?? new string[0];
            WorldSeed = worldSeed;
            PortraitSeed = portraitSeed;
            AnswerChoiceIds = answerChoiceIds ?? new string[0];
            PortraitJson = portraitJson ?? string.Empty;
        }

        public bool IsEmpty =>
            string.IsNullOrEmpty(Mood)
            && string.IsNullOrEmpty(Calling)
            && string.IsNullOrEmpty(Start)
            && string.IsNullOrEmpty(PlayerName)
            && string.IsNullOrEmpty(CharacterClassId)
            && string.IsNullOrEmpty(BirthsignId)
            && string.IsNullOrEmpty(AlignmentId)
            && string.IsNullOrEmpty(BackgroundId)
            && string.IsNullOrEmpty(PortraitJson)
            && SkillIds.Length == 0
            && AttributeRolls.Length == 0
            && WorldSeed == 0u
            && PortraitSeed == 0u
            && AnswerChoiceIds.Length == 0;

        public EmberWorldGenIntent WithCharacter(string playerName, string characterClassId, string birthsignId, string[] answerChoiceIds)
        {
            return new EmberWorldGenIntent(
                Mood,
                Calling,
                Start,
                playerName,
                characterClassId,
                birthsignId,
                AlignmentId,
                BackgroundId,
                SkillIds,
                AttributeRolls,
                WorldSeed,
                PortraitSeed,
                answerChoiceIds,
                PortraitJson) { IsShortAdventure = IsShortAdventure, PortraitPng = PortraitPng, OpeningHistory = OpeningHistory };
        }

        public EmberWorldGenIntent WithPortraitJson(string portraitJson)
        {
            return new EmberWorldGenIntent(
                Mood,
                Calling,
                Start,
                PlayerName,
                CharacterClassId,
                BirthsignId,
                AlignmentId,
                BackgroundId,
                SkillIds,
                AttributeRolls,
                WorldSeed,
                PortraitSeed,
                AnswerChoiceIds,
                portraitJson) { IsShortAdventure = IsShortAdventure, PortraitPng = PortraitPng, OpeningHistory = OpeningHistory };
        }
    }
}
