using EmberCrpg.Simulation.Worldgen;
using EmberCrpg.Simulation.Worldgen.Planet;

namespace EmberCrpg.Presentation.Ember.Worldgen
{
    /// <summary>
    /// Singleton access point to the ACTIVE generated planet/world (PRD_planetary_worldgen §5 — the World
    /// Director + managers ask "what world are we in" here instead of regenerating). The spherical planet +
    /// its mapped <see cref="GeneratedWorld"/> are deterministic but a few seconds to build, so we generate
    /// ONCE per seed (during the char-creation reveal, or lazily in SeedWorld) and cache the result; SeedWorld,
    /// the overland map, and save/load all read the same instance. Keyed by seed, style and genre so a different New Game
    /// transparently regenerates.
    /// </summary>
    public sealed class PlanetWorldContext
    {
        private static readonly PlanetWorldContext _instance = new PlanetWorldContext();

        private PlanetWorldContext() { }

        public static PlanetWorldContext Instance => _instance;

        public uint? Seed { get; private set; }
        public PlanetField Field { get; private set; }
        public GeneratedWorld World { get; private set; }

        private WorldgenParameters _parameters;

        /// <summary>True when this exact seed, style and genre is already built and cached.</summary>
        public bool Has(uint seed, WorldgenParameters parameters) => Seed == seed && World != null
            && _parameters?.Style == parameters?.Style && _parameters?.Genre == parameters?.Genre;

        public void Set(uint seed, WorldgenParameters parameters, PlanetField field, GeneratedWorld world)
        {
            Seed = seed;
            _parameters = parameters;
            Field = field;
            World = world;
        }

        public void Clear()
        {
            Seed = null;
            Field = null;
            World = null;
        }
    }
}
