using System;
using System.Collections.Generic;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;

// Design note:
// ActorStore is Phase 1's first Core Store. It replaces the named slice fields
// (Player, Talker, Merchant, Guard, Enemy on WorldState) with a single
// dictionary keyed by ActorId. Pure Domain: no Unity references, no I/O,
// deterministic enumeration in insertion order.
// Roadmap reference: docs/ROADMAP.md Phase 1 (Core Store reset).
namespace EmberCrpg.Domain.World
{
    /// <summary>
    /// People in the order they came: a view on the store's own list. Every minute walks through all of them several times,
    /// and as a struct it spares each of those steps an interface call.
    /// </summary>
    public readonly struct ActorList : IReadOnlyList<ActorRecord>
    {
        private readonly List<ActorRecord> _people;
        internal ActorList(List<ActorRecord> people) => _people = people;

        public int Count => _people.Count;
        public ActorRecord this[int index] => _people[index];
        public List<ActorRecord>.Enumerator GetEnumerator() => _people.GetEnumerator();
        IEnumerator<ActorRecord> IEnumerable<ActorRecord>.GetEnumerator() => _people.GetEnumerator();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => _people.GetEnumerator();
    }

    /// <summary>
    /// Dictionary-backed registry over <see cref="ActorRecord"/> keyed by
    /// <see cref="ActorId"/>. Default ids are rejected; insertion order is
    /// preserved for deterministic enumeration.
    /// </summary>
    public sealed class ActorStore
    {
        private readonly Dictionary<ActorId, ActorRecord> _byId = new Dictionary<ActorId, ActorRecord>();
        // Everybody in the order they came, once all together and once by what they are. Every minute of the world walks
        // through these lists, so they hold the people themselves and not their ids.
        private readonly List<ActorRecord> _order = new List<ActorRecord>();
        private readonly Dictionary<ActorRole, List<ActorRecord>> _byRole = new Dictionary<ActorRole, List<ActorRecord>>();
        private static readonly List<ActorRecord> Nobody = new List<ActorRecord>();

        // Who has to be looked at this minute, by their place in the order: those without an errand in one row, those with
        // one in the other. Whoever stands where they belong with nothing to do is in neither until something stirs them.
        // Derived, never saved.
        private bool[] _idle = new bool[64], _busy = new bool[64];
        private long _hour = -1;

        // How often the errands of all have gone on by a minute, and how far down the order they have gone on by the next.
        private long _minutes;
        private int _reached = -1;
        internal long MinutesOf(ActorRecord record) => record.Place <= _reached ? _minutes + 1 : _minutes;

        /// <summary>What so many minutes of undisturbed sleep make of a sleeper. The one who runs the errands says it.</summary>
        public Func<ActorActionState, ActorNeeds, ActorMood, int, (ActorActionState, ActorNeeds, ActorMood)> Night { get; set; }

        /// <summary>The next one after that place in the order who has no errand and is awake to one, or null.</summary>
        public ActorRecord NextIdle(ref int place) => Next(_idle, ref place);

        /// <summary>The next one after that place in the order whose errand goes on by this minute, or null when it has for all.</summary>
        public ActorRecord NextBusy(ref int place)
        {
            var next = Next(_busy, ref place);
            next?.EndTheNight(); // before this minute counts for them: what it brings is theirs to do
            if (next == null) _minutes++;
            _reached = next == null ? -1 : place;
            return next;
        }

        private ActorRecord Next(bool[] row, ref int place)
        {
            int count = _order.Count;
            for (place++; place < count; place++) if (row[place]) return _order[place];
            return null;
        }

        /// <summary>Everybody is looked at again in a new hour.</summary>
        public void EnterHour(long hour)
        {
            if (hour == _hour) return;
            _hour = hour;
            WakeAll();
        }

        public void WakeAll()
        {
            foreach (var record in _order) Attend(record, true);
        }

        internal void Attend(ActorRecord record, bool awake)
        {
            bool idle = record.CurrentAction == ActorActionType.None;
            _idle[record.Place] = awake && idle;
            _busy[record.Place] = awake && !idle;
        }

        private void PutInOrder(int from)
        {
            if (_order.Count > _idle.Length)
            {
                Array.Resize(ref _idle, _order.Count * 2);
                Array.Resize(ref _busy, _order.Count * 2);
            }
            for (int i = from; i < _order.Count; i++)
            {
                _order[i].EndTheNight(); // written down by the place and the clock it was slept under
                _order[i].Keeper = this;
                _order[i].Place = i;
                Attend(_order[i], true);
            }
        }

        /// <summary>Number of actor records currently held.</summary>
        public int Count => _byId.Count;

        /// <summary>
        /// Adds a record. Throws when the id is the empty sentinel, when the
        /// record is null, or when an id is already registered.
        /// </summary>
        public void Add(ActorRecord record)
        {
            if (record == null)
                throw new ArgumentNullException(nameof(record));
            if (record.Id.IsEmpty)
                throw new ArgumentException("ActorId.Empty cannot be stored.", nameof(record));
            if (_byId.ContainsKey(record.Id))
                throw new InvalidOperationException($"ActorStore already contains {record.Id}.");

            _byId.Add(record.Id, record);
            _order.Add(record);
            PutInOrder(_order.Count - 1);
            if (!_byRole.TryGetValue(record.Role, out var peers)) _byRole.Add(record.Role, peers = new List<ActorRecord>());
            peers.Add(record);
        }

        /// <summary>Returns the record for the given id, or throws if missing.</summary>
        public ActorRecord Get(ActorId id)
        {
            if (id.IsEmpty)
                throw new ArgumentException("ActorId.Empty cannot be queried.", nameof(id));
            if (!_byId.TryGetValue(id, out var record))
                throw new KeyNotFoundException($"ActorStore has no record for {id}.");
            return record;
        }

        /// <summary>
        /// Tries to fetch the record for the given id. Returns false (and a
        /// null record) when the id is empty or not registered.
        /// </summary>
        public bool TryGet(ActorId id, out ActorRecord record)
        {
            if (id.IsEmpty)
            {
                record = null;
                return false;
            }
            return _byId.TryGetValue(id, out record);
        }

        /// <summary>True when the id is registered (false for the empty sentinel).</summary>
        public bool Contains(ActorId id)
        {
            return !id.IsEmpty && _byId.ContainsKey(id);
        }

        /// <summary>
        /// Removes the record for the given id. Returns false when the id is
        /// empty or not registered.
        /// </summary>
        public bool Remove(ActorId id)
        {
            if (id.IsEmpty)
                return false;
            if (!_byId.TryGetValue(id, out var record))
                return false;
            _byId.Remove(id);
            _order.Remove(record);
            record.EndTheNight();
            record.Keeper = null;
            PutInOrder(record.Place);
            _byRole[record.Role].Remove(record);
            return true;
        }

        /// <summary>Drops every record.</summary>
        public void Clear()
        {
            foreach (var record in _order)
            {
                record.EndTheNight();
                record.Keeper = null;
            }
            _byId.Clear();
            _order.Clear();
            _byRole.Clear();
        }

        /// <summary>
        /// Records in deterministic insertion order. Stable across enumeration
        /// because the underlying list mirrors Add/Remove operations.
        /// </summary>
        public ActorList Records => new ActorList(_order);

        // Role-view shims: lay the rail for migrating WorldState's
        // Player/Talker/Merchant/Guard/Enemy fields onto ActorStore. Concrete
        // consumer arrives in the next Phase 1 PR (WorldState reads these
        // shims and then marks its named fields [Obsolete]). Per
        // docs/agent-rules-v2.md rule 4 (world-store promotion), no new
        // hard-coded slice fields may be added; these lookups are the
        // replacement path.

        /// <summary>
        /// Records carrying the requested role, in deterministic insertion
        /// order. Returns an empty sequence when no record matches; never
        /// allocates a list eagerly. Iterates over <see cref="Records"/> so
        /// the canonical insertion-order walk has a single source of truth.
        /// </summary>
        public ActorList RecordsByRole(ActorRole role)
            => new ActorList(_byRole.TryGetValue(role, out var peers) ? peers : Nobody);

        /// <summary>
        /// First record carrying the requested role in insertion order.
        /// Throws <see cref="KeyNotFoundException"/> when no record matches;
        /// mirrors the strictness of <see cref="Get"/>.
        /// </summary>
        public ActorRecord FirstByRole(ActorRole role)
        {
            foreach (var record in RecordsByRole(role))
                return record;
            throw new KeyNotFoundException($"ActorStore has no record with role {role}.");
        }

        /// <summary>
        /// Tries to fetch the first record carrying the requested role in
        /// insertion order. Returns false (and a null record) when no record
        /// matches.
        /// </summary>
        public bool TryFirstByRole(ActorRole role, out ActorRecord record)
        {
            foreach (var candidate in RecordsByRole(role))
            {
                record = candidate;
                return true;
            }
            record = null;
            return false;
        }
    }
}
