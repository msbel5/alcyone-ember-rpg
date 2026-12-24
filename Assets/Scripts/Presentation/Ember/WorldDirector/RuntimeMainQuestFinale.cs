namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>F31: the adapter raises the flag when the story is over. The in-game UI answers with the closing
    /// page. Static channel (the field-mirror family), so it survives the scene reload of a journey.</summary>
    public static class RuntimeMainQuestMirror
    {
        public static bool FinaleRequested;
    }
}
