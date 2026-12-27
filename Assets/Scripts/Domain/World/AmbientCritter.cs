namespace EmberCrpg.Domain.World
{
    /// <summary>
    /// P1 ambient life (the DF lesson: cheap agents, REAL consequences). A critter is not an
    /// ActorRecord - no needs, no memory, no schedule - just a kind, a cell and a site. Rats
    /// steal from the REAL stockpile (the shortage/price chain reacts by itself); cats hunt
    /// rats. Nothing here is choreography: every effect lands in shared world state.
    /// </summary>
    public sealed class AmbientCritter
    {
        public ulong Id;
        public EmberCrpg.Domain.Core.SiteId SiteId;
        public EmberCrpg.Domain.Actors.GridPosition Cell;
        /// <summary>"rat", "cat", "goat" or "deer".</summary>
        public string Kind;
        /// <summary>The middle of its pasture or cover. Rats and cats have none, they follow the food.</summary>
        public EmberCrpg.Domain.Actors.GridPosition Home;
        /// <summary>What it thinks of the player: 0 for a stranger, 3 and more for somebody it knows.</summary>
        public int Trust;
        /// <summary>The minute until which it stays away from the player.</summary>
        public long ShyUntil;
        /// <summary>Where a goat goes that leaves its pasture, or where somebody left it.</summary>
        public EmberCrpg.Domain.Actors.GridPosition Far;
        /// <summary>The minute in which it left, 0 while it is where it belongs.</summary>
        public long StrayedAt;
        /// <summary>It walks behind the player.</summary>
        public bool Led;
        /// <summary>The minute until which it keeps to itself: a cat sleeps off its rat, a rat sits in its hole with what it took.</summary>
        public long RestsUntil;
    }
}
