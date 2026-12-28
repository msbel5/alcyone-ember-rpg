using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Narrative;

// Design note:
// ActorMemory is Ember's deterministic per-NPC persistent memory module.
// Inputs: mechanical interaction events, dialogue topic ids, and transaction records.
// Outputs: bounded saveable memory facts for rules/DM queries; it never generates flavor text.
// Bible reference: ARCHITECTURE.md ActorMemory serialized per NPC.
namespace EmberCrpg.Domain.Memory
{
    /// <summary>Persistent mechanical memory attached to one NPC actor.</summary>
    public sealed class ActorMemory
    {
        public const int MaxEvents = 64;
        /// <summary>Remembering one of these sends a witness to the watch.</summary>
        public const string WitnessedAttack = "witnessed_attack", PlayerCrime = "player_crime";
        /// <summary>A noise somebody heard and did not see made. It gets a sleeper out of bed.</summary>
        public const string HeardNoise = "heard_noise";
        /// <summary>What somebody did in the first moment, and where the danger was.</summary>
        public const string Startled = "startled";

        private readonly List<InteractionEvent> _events = new List<InteractionEvent>();
        private readonly HashSet<string> _dialogueSeen = new HashSet<string>();
        private readonly List<TransactionRecord> _transactions = new List<TransactionRecord>();
        private HashSet<string> _kinds; // of the events above, null after a change
        private string _lastKind; // the question asked last, and its answer
        private bool _lastKindFound;
        private bool _untoldKnown, _hasUntold;
        private InteractionEvent _untold;

        public ActorMemory(ActorId actorId)
        {
            ActorId = actorId;
        }

        public ActorId ActorId { get; }
        internal NpcMemoryStore Store;
        public IReadOnlyList<InteractionEvent> Events => _events;
        public IReadOnlyCollection<string> DialogueSeen => _dialogueSeen;
        public IReadOnlyList<TransactionRecord> Transactions => _transactions;

        public void RecordEvent(InteractionEvent interactionEvent)
        {
            if (_events.Count == MaxEvents)
            {
                // Small talk is forgotten first, so a long chat never erases that they met or what happened.
                int talk = _events.FindIndex(e => e.EventType == "npc_said" || e.EventType == "player_asked");
                _events.RemoveAt(talk < 0 ? 0 : talk);
            }
            _events.Add(interactionEvent);
            if (interactionEvent.EventType == HeardNoise) HeardAt = Math.Max(HeardAt, interactionEvent.Timestamp.TotalMinutes);
            if (Store != null && (interactionEvent.EventType == WitnessedAttack || interactionEvent.EventType == PlayerCrime
                || interactionEvent.EventType == HeardNoise || interactionEvent.EventType == Startled)) Store.NewWitnesses.Add(ActorId);
            _kinds = null;
            _untoldKnown = false;
        }

        /// <summary>The minute of the last noise, or a long time ago.</summary>
        public long HeardAt { get; private set; } = long.MinValue / 2;

        /// <summary>Whether any event of this type is remembered. Everyone is asked every game minute, so the answer
        /// is kept until the events change.</summary>
        public bool Remembers(string eventType)
        {
            if (_kinds == null)
            {
                _kinds = new HashSet<string>();
                foreach (var known in _events) _kinds.Add(known.EventType ?? string.Empty);
                _lastKind = null;
            }
            if (!ReferenceEquals(_lastKind, eventType)) (_lastKind, _lastKindFound) = (eventType, _kinds.Contains(eventType));
            return _lastKindFound;
        }

        /// <summary>The first attack this person saw and has not yet told the watch about. Like the question above it is
        /// asked every minute and answered anew only after the events have changed.</summary>
        public bool TryGetUnreportedAttack(out InteractionEvent attack)
        {
            if (!_untoldKnown)
            {
                _untoldKnown = true;
                int found = Remembers(WitnessedAttack) ? _events.FindIndex(seen => seen.EventType == WitnessedAttack && !seen.ActorSeen.IsEmpty
                    && !_events.Exists(told => (told.EventType == "reported_attack" || told.EventType == "report_closed") && told.ActorSeen.Equals(seen.ActorSeen))) : -1;
                _hasUntold = found >= 0;
                _untold = _hasUntold ? _events[found] : default;
            }
            attack = _untold;
            return _hasUntold;
        }

        public void MarkDialogueSeen(string topicId)
        {
            if (!string.IsNullOrEmpty(topicId))
                _dialogueSeen.Add(topicId);
        }

        public bool HasDialogueSeen(string topicId)
        {
            return !string.IsNullOrEmpty(topicId) && _dialogueSeen.Contains(topicId);
        }

        /// <summary>Whether this was asked since its answer last changed. A save from before answers were told apart
        /// holds only the name of the topic, which counts until it is asked again.</summary>
        public bool WasAsked(AskAboutTopic topic) => _dialogueSeen.Contains(topic.Mark)
            || (_dialogueSeen.Contains(topic.Id) && !_dialogueSeen.Any(seen => seen.StartsWith(topic.Marks, StringComparison.Ordinal)));

        public int CountEvents(string eventType)
        {
            return _events.Count(candidate => candidate.EventType == eventType);
        }

        public void RecordTransaction(TransactionRecord transaction)
        {
            _transactions.Add(transaction);
        }

        public void ReplaceEvents(IEnumerable<InteractionEvent> events)
        {
            _events.Clear();
            _kinds = null;
            _untoldKnown = false;
            if (events == null)
                return;

            foreach (var interactionEvent in events)
                RecordEvent(interactionEvent);
        }

        public void ReplaceDialogueSeen(IEnumerable<string> topicIds)
        {
            _dialogueSeen.Clear();
            if (topicIds == null)
                return;

            foreach (var topicId in topicIds)
                MarkDialogueSeen(topicId);
        }

        public void ReplaceTransactions(IEnumerable<TransactionRecord> transactions)
        {
            _transactions.Clear();
            if (transactions == null)
                return;

            foreach (var transaction in transactions)
                RecordTransaction(transaction);
        }
    }
}
