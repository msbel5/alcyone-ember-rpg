using EmberCrpg.Domain.Actors;

namespace EmberCrpg.Presentation.Ember.UI
{
    /// <summary>Read-model for optional navigation help; it reports real world targets, never starts quests.</summary>
    public readonly struct QuestGuidanceRow
    {
        public QuestGuidanceRow(bool hasTarget, string title, string line, string targetName, int distanceTiles, string direction, string unit = "m", ulong place = 0UL, string step = null)
        {
            HasTarget = hasTarget;
            Title = title ?? string.Empty;
            Line = line ?? string.Empty;
            TargetName = targetName ?? string.Empty;
            DistanceTiles = distanceTiles;
            Direction = direction ?? string.Empty;
            Unit = string.IsNullOrEmpty(unit) ? "m" : unit;
            Place = place;
            Step = step ?? string.Empty;
        }

        /// <summary>The settlement one has to travel to, 0 when the target is where the player is.</summary>
        public ulong Place { get; }
        /// <summary>What is to be done there, in three words. Empty where the target says it.</summary>
        public string Step { get; }

        /// <summary>"m" when the target shares the player's settlement (local metres); "tiles" when it lies elsewhere. Then
        /// the number is days on the road, the same the map shows.</summary>
        public string Unit { get; }

        public bool HasTarget { get; }
        public string Title { get; }
        public string Line { get; }
        public string TargetName { get; }
        public int DistanceTiles { get; }
        public string Direction { get; }

        public static QuestGuidanceRow None => new QuestGuidanceRow(false, string.Empty, string.Empty, string.Empty, 0, string.Empty);
    }

    public interface IQuestGuidanceSource
    {
        /// <summary>The main story: what comes next and where. It is there whatever else the player has taken on.</summary>
        QuestGuidanceRow ReadQuestGuidance();

        /// <summary>Beside it: a smith's errand in the large world, the delve in the short adventure.</summary>
        QuestGuidanceRow ReadSideGuidance();
    }

    public interface IQuestGuidanceTracker
    {
        void UpdateQuestGuidancePlayerLocalPosition(GridPosition localPosition);
    }
}
