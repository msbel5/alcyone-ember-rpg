namespace EmberCrpg.Presentation.Ember.UI.InGame.Screens
{
    public static class IgJournalData
    {
        public static JournalChapterData[] Chapters = System.Array.Empty<JournalChapterData>();
        public static int CurrentChapter = 0;
        public static string EmptyTitle = "Journal";
        public static string EmptyBody = "No active quests — the world has asked nothing of you yet.";
        public static string EmptyDetail = string.Empty;
    }

    public sealed record JournalChapterData(int ChapterIndex, string Title, JournalEntryData[] Entries);
    public sealed record JournalEntryData(
        string EntryId,
        string Title,
        string DateLabel,
        string Body,
        string CategoryLabel,
        string StatusLabel,
        EmberCrpg.Presentation.Ember.UI.JournalEntryStatus Status)
    {
        public EmberCrpg.Domain.Forge.AssetGenerationRequest Picture { get; init; }
    }
}
