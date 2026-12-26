using System;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.WorldDirector;

namespace EmberCrpg.Simulation.Interaction
{
    /// <summary>A town as somebody finds it who does something there. Spots are metres from its middle. The people of the
    /// world stand on cells, which are the same metres on the one grid all towns share.</summary>
    public sealed class TownScene
    {
        public TownScene(TownPlan plan, SettlementId town, GridPosition centre)
        {
            Plan = plan ?? throw new ArgumentNullException(nameof(plan));
            Town = town;
            Centre = centre;
        }

        public TownPlan Plan { get; }
        public SettlementId Town { get; }
        public GridPosition Centre { get; }

        public GridPosition CellAt(float x, float z, int floor = 0) => Centre.Plus(new GridPosition((int)Math.Round(x), (int)Math.Round(z), floor));

        /// <summary>The house whose walls are round this person, or -1.</summary>
        public int HouseOf(GridPosition cell) => Plan.HouseAt(cell.X - Centre.X, cell.Y - Centre.Y, cell.Floor);

        /// <summary>The house a thing belongs to, by its number in the plan, or -1.</summary>
        public int HouseOf(FixtureId thing)
        {
            for (int i = 0; thing.House != FixtureId.NoHouse && i < Plan.Buildings.Count; i++)
                if (Plan.Buildings[i].Address == thing.House) return i;
            return -1;
        }

        /// <summary>Town and house in one number. See FixtureId.HouseKey.</summary>
        public ulong KeyOf(int house) => new FixtureId(Town.Value, Plan.Buildings[house].Address, FixtureKind.None, 0).HouseKey;
    }

    /// <summary>Somebody in a town who wants to do something, and where exactly the body stands.</summary>
    public sealed class DeedScene
    {
        /// <param name="present">Who is really there. The grid is shared, and a companion may be somewhere else.</param>
        /// <param name="floor">0 on the ground, 1 upstairs. See TownPlan.FloorAt.</param>
        public DeedScene(WorldState world, TownScene town, ActorRecord actor, float x, float z, Func<ActorRecord, bool> present = null, int floor = 0)
        {
            Floor = floor;
            World = world;
            Town = town;
            Actor = actor;
            X = x;
            Z = z;
            Present = present;
        }

        public WorldState World { get; }
        public TownScene Town { get; }
        public ActorRecord Actor { get; }
        public float X { get; }
        public float Z { get; }
        public int Floor { get; }
        public Func<ActorRecord, bool> Present { get; }

        public GridPosition Cell => Town.CellAt(X, Z, Floor);
        /// <summary>The house one stands in, or -1. Whoever stands in the plane of the wall is in the doorway and counts as outside.
        /// Upstairs is a house of its own, so nothing up there is in reach of whoever stands below.</summary>
        public int House => Town.Plan.HouseAt(X, Z, Floor);
        public FixtureState StateOf(TownThing thing) => World.Fixtures.Find(thing.Id);

        /// <summary>Close enough to lay a hand on it, and no wall between.</summary>
        public bool Reaches(TownThing thing)
        {
            float far = (float)Math.Sqrt((thing.X - X) * (thing.X - X) + (thing.Z - Z) * (thing.Z - Z));
            if (far > TownThings.ReachOf(thing.Id.Kind)) return false;
            int house = House;
            if (thing.Id.Kind == FixtureKind.Door || thing.Id.Kind == FixtureKind.Window) return house == thing.House || house < 0 && Town.Plan.Buildings[thing.House].Floor == 0;
            return house == thing.House && (house < 0 || HasOpenWayTo(thing.X, thing.Z, house));
        }

        internal bool HasOpenWayTo(float x, float z, int house)
        {
            var place = Town.Plan.Buildings[house];
            return HouseShape.IsOpenBetween(place, X - place.OriginX, Z - place.OriginZ, x - place.OriginX, z - place.OriginZ);
        }
    }
}
