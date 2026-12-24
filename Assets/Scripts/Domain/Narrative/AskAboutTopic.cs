using System;
using EmberCrpg.Domain.Core;

// Design note:
// AskAboutTopic stores one deterministic talk topic and reply used by Sprint 1's dialogue shell.
// Inputs: stable topic id, player-facing label, and grounded answer text.
// Outputs: pure topic records for tests, UI, and save/load.
// Bible reference: ARCHITECTURE.md DM query surface, PRD FR-04/FR-07.
namespace EmberCrpg.Domain.Narrative
{
    /// <summary>What an option of a talk is: a word about their own life, something the game knows, today's news, or a deed.</summary>
    public enum TopicKind { Talk, Fact, News, Deed }

    /// <summary>Deterministic Ask About topic for the talker NPC.</summary>
    public sealed class AskAboutTopic
    {
        public AskAboutTopic(string id, string label, string answer, TopicKind kind = TopicKind.Talk)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("Topic id is required.", nameof(id));
            if (string.IsNullOrWhiteSpace(label))
                throw new ArgumentException("Topic label is required.", nameof(label));
            if (string.IsNullOrWhiteSpace(answer))
                throw new ArgumentException("Topic answer is required.", nameof(answer));

            Id = id;
            Label = label;
            Answer = answer;
            Kind = kind;
        }

        public string Id { get; }
        public string Label { get; }
        public string Answer { get; }
        public TopicKind Kind { get; }

        /// <summary>What a person remembers once this was asked. Another answer is another mark: the question stands out again.</summary>
        public string Mark => Marks + Fnv1a.Fold64(Fnv1a.OffsetBasis64, Answer).ToString("x");
        internal string Marks => "asked/" + Id + "/";
    }
}
