using System.Collections.Generic;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;

namespace EmberCrpg.Domain.World
{
    public enum FixtureDamage { None = 0, LockBroken = 1, Broken = 2 }

    /// <summary>
    /// How a thing stands since somebody touched it. What nobody has touched has no record: then the hour and the
    /// people of the house decide (see Household), and a town costs a save nothing.
    /// </summary>
    public sealed class FixtureState
    {
        /// <summary>So many different things fit into a chest.</summary>
        public const int Room = 12;

        public FixtureState(FixtureId id) => Id = id;

        public FixtureId Id { get; }
        /// <summary>The one of the house who looks after it. Empty where nobody lives.</summary>
        public ActorId Keeper;
        public bool Open;
        /// <summary>Null while the household locks it by its own habits.</summary>
        public bool? Locked;
        public FixtureDamage Damage;
        /// <summary>How often it was mended. A new lock is a new situation: it may be tried again.</summary>
        public int Mended;
        /// <summary>The minute it last changed, and who did it.</summary>
        public long ChangedAt;
        public ActorId ChangedBy;
        /// <summary>The minute of the last knock on it, or 0.</summary>
        public long KnockedAt;
        /// <summary>What lies in a chest. Null until somebody first looks into it, then it is filled once and for good.</summary>
        public InventoryState Contents;
        /// <summary>What was taken from here without leave and nobody of the house has missed yet, or null.</summary>
        public string Missing;
        /// <summary>The crime that left it broken, for whoever finds it. Null for every other change.</summary>
        public CrimeTrace Trace;
    }

    /// <summary>Leave to go into a house, given by one of the people who live there.</summary>
    public sealed class HousePermit
    {
        /// <summary>See FixtureId.HouseKey.</summary>
        public ulong House;
        public ActorId Guest;
        public ActorId GivenBy;
        public long UntilMinutes;
        /// <summary>So many things to eat the guest may still help themselves to.</summary>
        public int Gifts;
    }

    /// <summary>Something that lies on a floor, a table or the ground. It is in this one place and in nobody's pack.</summary>
    public sealed class LooseItem
    {
        public InventoryItem Item;
        public ulong Town;
        /// <summary>Metres from the middle of the town, and over the floor there.</summary>
        public float X, Y, Z;
    }

    /// <summary>The touched things of all towns, in the order in which they were first touched.</summary>
    public sealed class FixtureStore
    {
        private readonly List<FixtureState> _rows = new List<FixtureState>();
        private readonly Dictionary<ulong, FixtureState> _byId = new Dictionary<ulong, FixtureState>();

        public IReadOnlyList<FixtureState> Rows => _rows;

        /// <summary>The record of this thing, or null while nobody has touched it.</summary>
        public FixtureState Find(FixtureId id) => _byId.TryGetValue(id.Value, out var state) ? state : null;

        public FixtureState Touch(FixtureId id)
        {
            var state = Find(id);
            if (state == null) Add(state = new FixtureState(id));
            return state;
        }

        public void Add(FixtureState state)
        {
            if (state == null || state.Id.IsEmpty || _byId.ContainsKey(state.Id.Value)) return;
            _rows.Add(state);
            _byId.Add(state.Id.Value, state);
        }

        /// <summary>It is again as if nobody had been there.</summary>
        public void Forget(FixtureId id)
        {
            if (_byId.Remove(id.Value)) _rows.RemoveAll(state => state.Id.Equals(id));
        }
    }
}
