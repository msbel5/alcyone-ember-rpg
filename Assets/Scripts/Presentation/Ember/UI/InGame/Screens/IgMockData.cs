namespace EmberCrpg.Presentation.Ember.UI.InGame.Screens
{
    public static class IgMockData
    {
        public static readonly PlayerData DefaultPlayer = new(
            "Cinder Vey",
            "Scholar",
            4,
            3420,
            5000,
            38,
            50,
            55,
            80,
            72,
            100,
            240,
            "The Ember",
            "Neutral Good",
            new[]
            {
                new StatData("MIG", 10),
                new StatData("AGI", 14),
                new StatData("END", 11),
                new StatData("MND", 18),
                new StatData("INS", 16),
                new StatData("PRE", 13),
            },
            new[] { "investigation", "arcana", "perception", "insight", "history" });

        // Live character: InGameUiController.RefreshLivePlayer overwrites this with the real created character's
        // name / six attributes / vitals when a screen opens; falls back to DefaultPlayer when there is no bound
        // world (proof + EditMode contexts).
        public static PlayerData Player = DefaultPlayer;
    }

    public sealed record PlayerData(
        string Name,
        string ClassName,
        int Level,
        int Xp,
        int XpNext,
        int Hp,
        int HpMax,
        int Fatigue,
        int FatigueMax,
        int Mana,
        int ManaMax,
        int Gold,
        string Birthsign,
        string Alignment,
        StatData[] Stats,
        string[] Skills,
        int Accuracy = 0, int Dodge = 0, int Armor = 0, int BaseDamage = 0);

    public sealed record StatData(string Abbr, int Value, int Roll = 0);
}
