namespace EmberCrpg.Domain.World
{
    /// <summary>What the player already changed in one delve. Keyed by settlement id and saved with
    /// the world, so a sold sword or a used key never comes back on a second visit.</summary>
    public sealed class DelveSiteState
    {
        public DelveSiteState(ulong settlementId)
        {
            SettlementId = settlementId;
        }

        public ulong SettlementId { get; }
        public bool SwordTaken;
        public bool KeyTaken;
        public bool DoorOpen;
        public bool TrapSprung;
    }
}
