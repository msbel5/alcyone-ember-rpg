using System;
using System.Collections.Generic;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.WorldDirector;

namespace EmberCrpg.Simulation.Interaction
{
    /// <summary>A door, a chest, a bench: its lasting address and where it is, in metres from the middle of the town.</summary>
    public readonly struct TownThing
    {
        public TownThing(FixtureId id, int house, float x, float z, float top = 0f)
        {
            Id = id;
            House = house;
            X = x;
            Z = z;
            Top = top;
        }

        public FixtureId Id { get; }
        /// <summary>The house it belongs to, by its number in the plan, or -1 for what stands in the open.</summary>
        public int House { get; }
        public float X { get; }
        public float Z { get; }
        /// <summary>How high over the floor something lies that is put on it. 0 where nothing can be put.</summary>
        public float Top { get; }
    }

    /// <summary>Everything in a town one can lay hands on, read from the plan the town is built from.</summary>
    public static class TownThings
    {
        /// <summary>The benches stand that far from the middle of the long table, and one sits on them this far apart.</summary>
        public const float BenchZ = 1.05f, SeatStep = 0.9f;
        public const float WellX = 4.6f, WellZ = 3.8f;
        public const float TableTop = 0.77f, LongTableTop = 0.83f;
        private const int FrontDoor = HouseShape.Front, GuestBed = 0xFFF;

        public static float ReachOf(FixtureKind kind)
        {
            switch (kind)
            {
                case FixtureKind.Door: return 2.2f;
                case FixtureKind.Well: return 2.4f;
                case FixtureKind.Bed: return 2.2f;
                default: return 2f;
            }
        }

        /// <summary>What belongs to one house.</summary>
        public static IEnumerable<TownThing> OfHouse(TownScene town, int house)
        {
            var place = town.Plan.Buildings[house];
            if (town.Plan.UseOf(house) == HouseUse.Ruin) yield break;
            FixtureId Id(FixtureKind kind, int number) => new FixtureId(town.Town.Value, place.Address, kind, number);
            foreach (var wall in HouseShape.Walls(place))
                if (wall.Gap == WallGap.Entrance || wall.Gap == WallGap.Window)
                    yield return new TownThing(Id(wall.Gap == WallGap.Window ? FixtureKind.Window : FixtureKind.Door, wall.Number), house,
                        place.OriginX + wall.GapX, place.OriginZ + wall.GapZ);
            foreach (var piece in town.Plan.Things(house))
                if (piece.Thing != HouseThing.Stair) yield return new TownThing(Id(KindOf(piece.Thing), piece.Number), house, place.OriginX + piece.X, place.OriginZ + piece.Z,
                    piece.Thing == HouseThing.Table ? TableTop : 0f);
            if (town.Plan.HasCounter(house))
                foreach (var shelf in ShopShelves.Of(place))
                {
                    var (x, z) = HouseShape.Place(place, shelf.Depth, shelf.Side);
                    yield return new TownThing(Id(FixtureKind.Shelf, shelf.Number), house, place.OriginX + x, place.OriginZ + z);
                }
            // An inn always has a bed for a guest, also when its plan shows only mats. One asks for it in the taproom. Where it has an
            // upper floor its beds are there to be seen.
            if (town.Plan.UseOf(house) == HouseUse.Inn && town.Plan.UpperOf(house) < 0) yield return new TownThing(Id(FixtureKind.Bed, GuestBed), house, place.OriginX, place.OriginZ);
        }

        public static bool IsGuestBed(TownThing thing) => thing.Id.Kind == FixtureKind.Bed && thing.Id.Number == GuestBed;

        public static FixtureKind KindOf(HouseThing piece)
            => piece == HouseThing.Bed ? FixtureKind.Bed : piece == HouseThing.Table ? FixtureKind.Table : FixtureKind.Chest;

        /// <summary>The long table with its benches, and the well.</summary>
        public static IEnumerable<TownThing> OfSquare(TownScene town)
        {
            if (town.Plan.Kind == Domain.Overland.SettlementKind.Dungeon) yield break;
            TownThing At(FixtureKind kind, float x, float z, float top = 0f)
                => new TownThing(new FixtureId(town.Town.Value, FixtureId.NoHouse, kind, HousePiece.NumberAt(x, z)), -1, x, z, top);
            for (int hand = -1; hand <= 1; hand += 2)
                for (int seat = -1; seat <= 1; seat++) yield return At(FixtureKind.Seat, seat * SeatStep, hand * BenchZ);
            yield return At(FixtureKind.Table, 0f, 0f, LongTableTop);
            var (wellX, wellZ) = town.Plan.OnTheSquare(WellX, WellZ, SquareThing.Well);
            yield return At(FixtureKind.Well, wellX, wellZ);
        }

        public static FixtureId DoorOf(TownScene town, int house)
            => new FixtureId(town.Town.Value, town.Plan.Buildings[house].Address, FixtureKind.Door, FrontDoor);

        /// <summary>False when this town has no such thing, so also for everything of another town.</summary>
        public static bool TryFind(TownScene town, FixtureId id, out TownThing thing)
        {
            thing = default;
            if (id.IsEmpty || id.Town != town.Town.Value) return false;
            int house = town.HouseOf(id);
            if (house < 0 && id.House != FixtureId.NoHouse) return false;
            foreach (var known in house < 0 ? OfSquare(town) : OfHouse(town, house))
                if (known.Id.Equals(id))
                {
                    thing = known;
                    return true;
                }
            return false;
        }

        /// <summary>What is within reach of this body, the nearest first.</summary>
        public static List<TownThing> Near(DeedScene at)
        {
            var near = new List<TownThing>();
            void Look(IEnumerable<TownThing> things)
            {
                foreach (var thing in things) if (at.Reaches(thing)) near.Add(thing);
            }
            Look(OfSquare(at.Town));
            for (int i = 0; i < at.Town.Plan.Buildings.Count; i++)
            {
                var place = at.Town.Plan.Buildings[i];
                float reach = Math.Max(place.SizeX, place.SizeZ) * TownPlan.WingReach + 3f;
                if (Math.Abs(place.OriginX - at.X) < reach && Math.Abs(place.OriginZ - at.Z) < reach) Look(OfHouse(at.Town, i));
            }
            float Far(TownThing thing) => (thing.X - at.X) * (thing.X - at.X) + (thing.Z - at.Z) * (thing.Z - at.Z);
            near.Sort((a, b) => Far(a).CompareTo(Far(b)) is int nearer && nearer != 0 ? nearer : a.Id.Value.CompareTo(b.Id.Value));
            return near;
        }

        /// <summary>Puts the doors of the town into the cells one looks along. One does not look through a shut one.</summary>
        public static void HangDoors(TownScene town, BlockedCellSet cells)
        {
            for (int i = 0; i < town.Plan.Buildings.Count; i++)
            {
                var place = town.Plan.Buildings[i];
                if (town.Plan.UseOf(i) == HouseUse.Ruin || place.Floor != 0) continue;
                HouseShape.Measure(place, 0f, 0f, out _, out _, out float halfDepth, out _);
                var (x, z) = HouseShape.Place(place, halfDepth, 0f);
                var middle = town.CellAt(place.OriginX + x, place.OriginZ + z);
                for (int step = -1; step <= 1; step++) // the doorway is one or two cells wide, or its wall lies between two rows of them
                    for (int side = -1; side <= 1; side++)
                    {
                        var cell = middle.Translate(step, side);
                        HouseShape.Measure(place, cell.X - town.Centre.X - place.OriginX, cell.Y - town.Centre.Y - place.OriginZ, out float depth, out float aside, out _, out _);
                        if (Math.Abs(depth - halfDepth) <= 0.5f && Math.Abs(aside) <= TownPlan.DoorWidth / 2f && !cells.Contains(cell)) cells.Hang(DoorOf(town, i), cell);
                    }
            }
        }
    }
}
