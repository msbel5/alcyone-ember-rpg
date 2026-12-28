using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.World;

namespace EmberCrpg.Simulation.Living
{
    /// <summary>How somebody takes a stranger. It follows from who they are and never changes, and the language model is told the same.</summary>
    public static class Temper
    {
        /// <summary>0 distrusts strangers and protects the neighbours, 1 values loyalty, 2 thinks of their livelihood first.</summary>
        public static int Of(WorldState world, ActorRecord person) => (int)((person.Id.Value ^ unchecked((uint)(world.PlayerProfile?.PersonalitySeed ?? 0))) % 3UL);

        /// <summary>Stands up to somebody they do not know, also when that one carries a blade.</summary>
        public static bool StandsUp(WorldState world, ActorRecord person)
            => person.Role == ActorRole.Guard || Residents.SeedOf(world, person.Id)?.Role is Domain.Worldgen.NpcRole.Blacksmith or Domain.Worldgen.NpcRole.Knight || Of(world, person) == 0;
    }
}
