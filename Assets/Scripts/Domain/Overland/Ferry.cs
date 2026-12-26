namespace EmberCrpg.Domain.Overland
{
    /// <summary>
    /// A boat between two shores that sails only because the main story leads across: the tile one boards on and the one
    /// near the place it is there for. It is kept with the game, so it is the same boat after every load. Whoever crosses
    /// pays for both ways at once, for on the far shore nobody lives from whom one could earn the way back.
    /// </summary>
    public sealed class Ferry
    {
        public int FromX, FromY, ToX, ToY;
    }
}
