namespace EmberCrpg.Domain.World
{
    /// <summary>What the families of one town have to eat in their houses, counted in days of food for one person, and where it
    /// came from and went since somebody began to count.</summary>
    public sealed class Larder
    {
        public ulong Town;
        public int Began, Grown, Bought, Eaten, Spoiled, Food;
        /// <summary>Days in a row on which somebody went without.</summary>
        public int HungryDays;
        /// <summary>The last day that was counted. No day is counted twice, also not after a load.</summary>
        public long Day;

        public bool AddsUp => Began + Grown + Bought - Eaten - Spoiled == Food;
    }

    /// <summary>A family that left its town and lives in another now. Houses go by their address, see BuildingPlacement.Address.</summary>
    public sealed class FamilyMove
    {
        public ulong From, To;
        public int FromHouse, ToHouse, People;
        public long Day;
    }

    /// <summary>A trade line on which nobody drives, since its wagon was lost.</summary>
    public sealed class LostLine
    {
        /// <summary>The number of the wagon that was lost. The next one of that line gets a number and a driver of its own.</summary>
        public ulong Wagon;
        public long Day;
    }
}
