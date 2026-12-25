namespace EmberCrpg.Simulation.WorldDirector
{
    /// <summary>What a house carries on its walls. All but the first are of the grown towns.</summary>
    public enum HouseRoof { OfOld, Flat, Gable, Hip, Battlement, Open }

    /// <summary>
    /// How a house of a grown town turns and what its climate gave it. An older house reads all of this from the spot it
    /// stands on, see BuildingPlacement.
    /// </summary>
    public readonly struct HouseStyle
    {
        /// <param name="door">The side of its door: 0 to the east, 1 north, 2 west, 3 south.</param>
        /// <param name="wing">The end of the side axis a side room stands on, 1 or -1, or 0 for none.</param>
        /// <param name="roofing">Which roof picture it wears, by the same numbers as its walls.</param>
        public HouseStyle(int door, int wing, HouseRoof roof, int roofing)
        {
            Door = door & 3;
            Wing = wing;
            Roof = roof;
            Roofing = roofing;
        }

        public int Door { get; }
        public int Wing { get; }
        public HouseRoof Roof { get; }
        public int Roofing { get; }
        public int DoorX => Door == 0 ? 1 : Door == 2 ? -1 : 0;
        public int DoorZ => Door == 1 ? 1 : Door == 3 ? -1 : 0;
    }
}
