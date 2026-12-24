using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Narrative;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Quest;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    public sealed partial class DomainSimulationAdapter
    {
        /// <summary>Ask the model to say it in this person's voice. <paramref name="knowledge"/> is what they
        /// really know about it; without it they are told to admit that they do not know.</summary>
        private void GenerateAnswer(string topicId, string spoken, string knowledge, string askAgain, bool claim = false)
        {
            int asked = NextAskCount(ActiveMemoKey + "|" + topicId);
            var npc = _conversation == null || _conversation.NpcId.IsEmpty ? null : SeedOf(_conversation.NpcId);
            string ground = !string.IsNullOrWhiteSpace(knowledge) ? " You know this: " + knowledge
                : claim ? " They are telling you something. React to it. You cannot confirm it."
                : " You know nothing certain about this, so say so.";
            _ = SpeakAsync("npc_topic_answer", 180,
                Fnv1a.Fold64(1469598103934665603UL, topicId) + (ulong)asked * 0x9E3779B97F4A7C15UL,
                _activeDialogActor, npc, ground + RepeatAskSuffix(asked) + FollowupsInstruction, spoken, askAgain);
        }

        /// <summary>A menu line as the player would say it, or null when the id already is a sentence.</summary>
        public string GetTopicLabel(string id)
        {
            if (id == PayFineTopic) return $"Here is your fine: {_world.PlayerBountyGold} gold.";
            if (id == RefuseFineTopic) return "I will not pay.";
            if (id == ContractWorkTopicId) return "Do you have work for me?";
            if (id == QuestInteractionService.SmithCommissionTopicId) return "Will you forge a blade for me?";
            var label = _conversation?.FindTopic(id)?.Label;
            switch (label)
            {
                case null:
                case "": return null;
                case "forge work": return "Do you need a hand at the forge?";
                case "deliver the ingot": return "Here is the ingot you asked for.";
                case "the iron job": return "What was the iron job again?";
                default:
                    label = label.Replace("their ", "your ");
                    return "What can you tell me about " + char.ToLowerInvariant(label[0]) + label.Substring(1) + "?";
            }
        }

        // The authored room's rumours name people and a door that a generated town does not have.
        private IReadOnlyList<AskAboutTopic> TownTopics()
        {
            if (_world.WorldProfile == null) return _world.Topics;
            var topics = new List<AskAboutTopic>();
            if (_world.IsShortAdventure && !_world.MainQuest.ReturnedHome)
                topics.Add(new AskAboutTopic("missing_three", "the missing three",
                    $"{LostName}, {Missing.First.Name} and {Missing.Second.Name} went below with the last caravan. Nobody has seen them since."));
            var delve = NearestDungeonRow();
            if (delve.HasTarget && delve.DistanceTiles > 0)
                topics.Add(new AskAboutTopic("old_tunnels", "the old tunnels",
                    $"People stay away from {delve.TargetName}. It lies {DaysAway(delve)} of here."));
            return topics;
        }

        private static string DaysAway(EmberCrpg.Presentation.Ember.UI.QuestGuidanceRow row) => DaysAway(row.DistanceTiles, row.Direction);

        private static string DaysAway(int days, string direction) => (days == 1 ? "one day" : days + " days") + " " + direction;
    }
}
