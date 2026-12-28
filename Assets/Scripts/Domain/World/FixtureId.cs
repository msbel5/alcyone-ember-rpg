using System;

namespace EmberCrpg.Domain.World
{
    /// <summary>What somebody can lay hands on in a place without carrying it away.</summary>
    public enum FixtureKind { None = 0, Door = 1, Window = 2, Chest = 3, Seat = 4, Bed = 5, Well = 6, Table = 7, Shelf = 8, Animal = 9, Crop = 10, Seal = 11 }

    /// <summary>
    /// The lasting address of a door, a chest or a bench: the town, the house by the ground it stands on, the kind and
    /// its number there. It names the same thing in every save and from whichever side one comes, because nothing in it
    /// counts the order in which things were built.
    /// </summary>
    public readonly struct FixtureId : IEquatable<FixtureId>
    {
        /// <summary>For what stands in the open and belongs to no house.</summary>
        public const int NoHouse = 0xFFFFFF;

        public FixtureId(ulong value) => Value = value;

        /// <param name="house">See BuildingPlacement.Address, or <see cref="NoHouse"/>.</param>
        public FixtureId(ulong town, int house, FixtureKind kind, int number)
            => Value = (town << 40) | ((ulong)(uint)(house & 0xFFFFFF) << 16) | ((ulong)kind << 12) | (uint)(number & 0xFFF);

        public ulong Value { get; }
        public ulong Town => Value >> 40;
        public int House => (int)((Value >> 16) & 0xFFFFFF);
        public FixtureKind Kind => (FixtureKind)((Value >> 12) & 0xF);
        public int Number => (int)(Value & 0xFFF);
        public bool IsEmpty => Value == 0UL;

        /// <summary>Town and house in one number, the same for everything in that house.</summary>
        public ulong HouseKey => Value >> 16;

        public bool Equals(FixtureId other) => Value == other.Value;
        public override bool Equals(object obj) => obj is FixtureId other && Equals(other);
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => $"{Kind}:{Town}/{House}/{Number}";
    }
}
