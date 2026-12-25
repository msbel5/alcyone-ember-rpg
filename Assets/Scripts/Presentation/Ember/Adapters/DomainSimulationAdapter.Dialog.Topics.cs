using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Narrative;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Quest;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    public sealed partial class DomainSimulationAdapter
    {
        private const string NewsTopic = "news", OfferTopic = "offer", MissingTopic = "missing_three", TunnelsTopic = "old_tunnels", WitnessTopic = "caravan_witness", PastTopic = "old_days";
        private const string AsBefore = "As I told you. ";
        private bool _topicsStale;
        private int _topicsTick;
        private string _offer; // the sentence the rules suggested last

        // What this person can be asked, here and now: made anew from who they are, where both stand, the quest and what
        // was said. Nothing is used up. What was asked stays and turns grey, and what does not belong here is not there.
        private IReadOnlyList<AskAboutTopic> TopicsNow()
        {
            if (!_conversation.IsActive) return _world.Topics ?? new List<AskAboutTopic>();
            if (!_topicsStale && _topicsTick == _tick) return _conversation.Topics;
            _topicsStale = false;
            _topicsTick = _tick;
            var topics = new List<AskAboutTopic>();
            if (WantsFine(Speaker))
            {
                topics.Add(new AskAboutTopic(PayFineTopic, $"Here is your fine: {_world.PlayerBountyGold} gold.", "The fine.", TopicKind.Deed));
                topics.Add(new AskAboutTopic(RefuseFineTopic, "I will not pay.", "A fight.", TopicKind.Deed));
            }
            else if (_oathOffered && OathIsOpen) AddTheWord(topics);
            else if (Speaker?.Role == ActorRole.Enemy) AddRoadTopics(topics);
            else
            {
                AddRoadTopics(topics);
                AddStoryTopics(topics);
                if (_offer != null) topics.Add(new AskAboutTopic(OfferTopic, _offer.TrimEnd('.') + ".", _offer, TopicKind.Deed));
                topics.Add(new AskAboutTopic(NewsTopic, "Any news?", LocalNews() ?? "Quiet lately. Suspiciously quiet.", TopicKind.News));
                var npc = SeedOf(_conversation.NpcId);
                topics.AddRange(npc == null ? TownTopics() : AddQuestInteractionTopics(_conversation.ActorId, npc,
                    NpcTopicCatalog.For(npc.Role, npc.Faction.Value, TownTopics(), sharedCount: 4)));
                AddCompanionTopic(topics);
            }
            _conversation = new ConversationState(_conversation.ActorId, _conversation.NpcId, _conversation.ActorName, _conversation.Portrait, topics);
            return topics;
        }

        private AskAboutTopic Topic(string id) => TopicsNow().FirstOrDefault(topic => topic.Id == id);

        /// <summary>Whether the player already has the answer this person would give now.</summary>
        public bool WasAsked(string topicId) => Topic(topicId) is { } topic && Asked(topic);

        private bool Asked(AskAboutTopic topic) => _world.NpcMemory != null
            && _world.NpcMemory.TryGet(_activeDialogActorId, out var memory) && memory.WasAsked(topic);

        private void MarkAsked(AskAboutTopic topic)
        {
            if (topic == null || Speaker == null) return;
            _world.NpcMemory.GetOrCreate(_activeDialogActorId).MarkDialogueSeen(topic.Mark);
            _topicsStale = true; // an answer may open another question
        }

        /// <summary>Ask the model for words of this person's own. <paramref name="knowledge"/> is what they really know
        /// about it: that is already on the page and the model may only add to it. Without it they are told to admit
        /// that they do not know.</summary>
        private void GenerateAnswer(string topicId, string spoken, string knowledge, bool claim = false)
        {
            int asked = NextAskCount(ActiveMemoKey + "|" + topicId);
            var npc = SeedOf(_conversation.NpcId);
            string ground = !string.IsNullOrWhiteSpace(knowledge)
                    ? " You have just told them: “" + knowledge + "” Add one short sentence about how you feel about that. No new facts, names, numbers or promises."
                : claim ? " They are telling you something. React to it. You cannot confirm it."
                : " You know nothing certain about this, so say so.";
            _ = SpeakAsync("npc_topic_answer", string.IsNullOrWhiteSpace(knowledge) ? 90 : 60,
                Fnv1a.Fold64(1469598103934665603UL, topicId) + (ulong)asked * 0x9E3779B97F4A7C15UL,
                _activeDialogActor, npc, ground + RepeatAskSuffix(asked), spoken, knowledge);
        }

        /// <summary>An option as the player would say it, or null when nobody offers it any more.</summary>
        public string GetTopicLabel(string id) => Topic(id) is { } topic ? Sentence(topic) : null;

        private static bool IsSentence(string label) => label.EndsWith("?") || label.EndsWith(".");

        private static string Sentence(AskAboutTopic topic)
        {
            if (IsSentence(topic.Label)) return topic.Label;
            if (topic.Id == ContractWorkTopicId) return "Do you have work for me?";
            if (topic.Id == QuestInteractionService.SmithCommissionTopicId) return "Will you forge a blade for me?";
            switch (topic.Label)
            {
                case "forge work": return "Do you need a hand at the forge?";
                case "deliver the ingot": return "Here is the ingot you asked for.";
                case "the iron job": return "What was the iron job again?";
                default:
                    string label = topic.Label.Replace("their ", "your ");
                    return "What can you tell me about " + char.ToLowerInvariant(label[0]) + label.Substring(1) + "?";
            }
        }

        // The authored room's rumours name people and a door that a generated town does not have.
        private IReadOnlyList<AskAboutTopic> TownTopics()
        {
            if (_world.WorldProfile == null) return _world.Topics ?? new List<AskAboutTopic>();
            var topics = new List<AskAboutTopic>();
            if (_world.IsShortAdventure && !_world.MainQuest.ReturnedHome)
            {
                var missing = new AskAboutTopic(MissingTopic, "the missing three",
                    $"{LostName}, {Missing.First.Name} and {Missing.Second.Name} went below with the last caravan. Nobody has seen them since.", TopicKind.Fact);
                topics.Add(missing);
                // One thing leads to the next: who saw them go, who can read what they left, what the watch costs.
                var witness = _world.MainQuest.HeardWitness ? null : StoryContact(Missing.WitnessRole);
                if (witness != null && !ActorIdOf(witness.Id).Equals(_activeDialogActorId) && Asked(missing))
                    topics.Add(new AskAboutTopic(WitnessTopic, "Who can tell me more about that caravan?", $"{witness.Name}, our {Missing.WitnessTitle}. Ask there.", TopicKind.Fact));
            }
            // They know the past of the place they come from, wherever one asks them.
            var teller = SeedOf(_conversation.NpcId);
            if (teller != null && EmberCrpg.Simulation.Living.LocalPast.Tell(_world, teller.Home, teller) is { } past)
                topics.Add(new AskAboutTopic(PastTopic, teller.Home.Equals(CurrentSettlementOrStart) || !_world.Overland.TryGetSettlement(teller.Home, out var origin) ? "What happened here in the old days?"
                    : $"What happened in {origin.Name} in the old days?", past, TopicKind.Fact));
            var delve = NearestDungeonRow();
            if (delve.HasTarget && delve.DistanceTiles > 0)
                topics.Add(new AskAboutTopic(TunnelsTopic, "the old tunnels",
                    $"People stay away from {delve.TargetName}. It lies {DaysAway(delve)} of here.", TopicKind.Fact));
            return topics;
        }

        private static string DaysAway(EmberCrpg.Presentation.Ember.UI.QuestGuidanceRow row) => DaysAway(row.DistanceTiles, row.Direction);

        private static string DaysAway(int days, string direction) => (days == 1 ? "one day" : days + " days") + " " + direction;
    }
}
