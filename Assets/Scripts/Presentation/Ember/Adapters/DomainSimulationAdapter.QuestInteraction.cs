using System.Collections.Generic;
using EmberCrpg.Domain.Narrative;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Quest;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    public sealed partial class DomainSimulationAdapter
    {
        private readonly QuestInteractionService _questInteractions = new QuestInteractionService();

        private IReadOnlyList<AskAboutTopic> AddQuestInteractionTopics(
            EmberCrpg.Domain.Core.ActorId actorId,
            NpcSeedRecord npc,
            IReadOnlyList<AskAboutTopic> baseTopics)
        {
            var questTopics = _questInteractions.BuildTopics(_world, actorId, npc);
            // W31 ('ikinci questi alamadim'): the F21 contract machine existed but ONLY the proof
            // driver ever called it - work-giving NPCs now offer it as a real topic.
            bool givesContracts = npc != null && WorldQuestGenerator.GivesWork(npc.Role);
            if (questTopics.Count == 0 && !givesContracts)
                return baseTopics;

            var merged = new List<AskAboutTopic>(questTopics.Count + 1 + (baseTopics?.Count ?? 0));
            merged.AddRange(questTopics);
            if (givesContracts)
                merged.Add(new AskAboutTopic(ContractWorkTopicId, "work for pay",
                    (npc?.Name ?? "They") + $" may have a contract for reliable hands on day {_world.Time.TotalMinutes / EmberCrpg.Domain.Core.GameTime.MinutesPerDay + 1}.", TopicKind.Deed));
            if (baseTopics != null)
                merged.AddRange(baseTopics);
            return merged;
        }

        private bool TryHandleQuestInteractionTopic(string topicId)
        {
            if (string.IsNullOrEmpty(topicId) || _conversation == null)
                return false;

            var npc = ResolveActiveQuestNpc();
            if (string.Equals(topicId, ContractWorkTopicId, System.StringComparison.Ordinal))
            {
                _currentDialogLine = HandleContractWork(npc);
                _isDialogThinking = false;
                return true;
            }
            if (!_questInteractions.TrySelectTopic(_world, _activeDialogActorId, npc, topicId, out var line))
                return false;

            _currentDialogLine = line;
            _isDialogThinking = false;
            return true;
        }

        private const string ContractWorkTopicId = "contract_work";

        // W31: turn in whatever can conclude HERE; otherwise report the exact blocking step
        // (the refusal lines name it); otherwise mint fresh work. Seed derives only from
        // deterministic world state - replays and saves stay bit-identical.
        private string HandleContractWork(NpcSeedRecord npc)
        {
            var contracts = ReadGeneratedQuests();
            if (contracts != null)
            {
                string blocked = null;
                foreach (var contract in contracts)
                {
                    if (contract == null || contract.Completed || contract.Failed) continue;
                    var outcome = TryTurnInGeneratedQuest(contract.Id);
                    if (contract.Completed) return outcome;
                    blocked = blocked ?? outcome; // honest path: "you are not there", "still draws breath"...
                }
                if (blocked != null) return blocked;
            }
            // One piece of paid work a day from each of them, or bread carried back and forth would be a mint.
            var memory = (_world.NpcMemory ??= new EmberCrpg.Domain.Memory.NpcMemoryStore()).GetOrCreate(_activeDialogActorId);
            string today = "gave_work/" + CurrentWorldDay();
            if (memory.HasDialogueSeen(today)) return "That was all I had for today. Ask me again tomorrow.";
            ulong seed = (ulong)_world.Time.TotalMinutes * 1000003UL
                + (npc?.Id.Value ?? 0UL) * 8191UL
                + (ulong)(contracts?.Count ?? 0);
            var minted = AcceptGeneratedQuest(seed);
            if (minted == null) return "Nothing today. Ask again when the roads change.";
            memory.MarkDialogueSeen(today);
            return $"There is work. {minted.Title}. {minted.RewardGold} gold, by day {minted.DeadlineDay}. I wrote it down for you.";
        }

        private NpcSeedRecord ResolveActiveQuestNpc()
            => _conversation == null ? null : SeedOf(_conversation.NpcId)
                ?? (Speaker != null ? ResolveNpcForActor(Speaker) : null);
    }
}
