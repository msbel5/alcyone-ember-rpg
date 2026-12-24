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

        private readonly List<InteractionEvent> _events = new List<InteractionEvent>();
        private readonly HashSet<string> _dialogueSeen = new HashSet<string>();
        private readonly List<TransactionRecord> _transactions = new List<TransactionRecord>();
        private HashSet<string> _kinds; // of the events above, null after a change

        public ActorMemory(ActorId actorId)
        {
            ActorId = actorId;
        }

        public ActorId ActorId { get; }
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
            _kinds = null;
        }

        /// <summary>Whether any event of this type is remembered. Everyone is asked every game minute, so the answer
        /// is kept until the events change.</summary>
        public bool Remembers(string eventType)
        {
            if (_kinds == null)
            {
                _kinds = new HashSet<string>();
                foreach (var known in _events) _kinds.Add(known.EventType ?? string.Empty);
            }
            return _kinds.Contains(eventType);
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
