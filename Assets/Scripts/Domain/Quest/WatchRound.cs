namespace EmberCrpg.Domain.Quest
{
    /// <summary>A night of watch that was taken over and not yet given back. It waits as long as the player does.</summary>
    public sealed class WatchRound
    {
        /// <summary>The day whose evening it belongs to, also after midnight.</summary>
        public long Night;
        /// <summary>One bit for each end of the town the light has been at.</summary>
        public int Seen;
        /// <summary>The door that stands open that night, as the number of the fixture, and whether the player shut it.</summary>
        public ulong Door;
        public bool ShutIt;

        public bool IsDone => Seen == 3;
    }
}
