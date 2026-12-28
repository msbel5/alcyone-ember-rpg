using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;

namespace EmberCrpg.Simulation.World
{
    /// <summary>The numbers of those who live in the delves. They are given to nobody else, so a number names its delve and its room,
    /// and the last one of a delve is its Warden.</summary>
    public static class DelveDwellers
    {
        // Far above the numbers worldgen hands out, and below those of the watch.
        private const ulong First = 9_000_000UL, PastTheLast = 9_500_000UL, PerDelve = 16UL;
        public const int WardenSlot = 15;

        public static NpcId At(ulong delve, int slot) => new NpcId(First + delve * PerDelve + (ulong)slot);

        /// <summary>Nobody of that number is in the world any more, neither the body nor the name.</summary>
        public static void TakeAway(WorldState world, NpcId dweller)
        {
            world.Actors.Remove(Living.Residents.BodyOf(dweller));
            world.NpcSeeds.RemoveAll(seed => seed != null && seed.Id.Equals(dweller));
        }

        public static bool IsWarden(NpcId person) => person.Value >= First && person.Value < PastTheLast && (person.Value - First) % PerDelve == WardenSlot;
    }
}
