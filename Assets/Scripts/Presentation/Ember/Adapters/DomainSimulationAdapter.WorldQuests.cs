using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Quest;
using EmberCrpg.Simulation.Quest;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    public sealed partial class DomainSimulationAdapter
    {
        // F2/quest variety: two WORLD quests join the forge errand, completing the fetch/kill/visit trio.
        // Ids live in a reserved high band well clear of QuestCatalog's authored ids.
        private static readonly QuestId OutlawBountyQuestId = new QuestId(9001UL);
        private static readonly QuestId ShrinePilgrimageQuestId = new QuestId(9002UL);

        // F22: the stores live on the WORLD ROOT now (WorldState.WorldQuestStates / WorldContracts)
        // so WorldSaveMapper carries them — the adapter-local dictionary died here. Keyed by raw
        // QuestId.Value because the kernel QuestStore stays catalog-only (the F2 lesson).
        private System.Collections.Generic.Dictionary<ulong, QuestState> WorldQuestStates
            => _world?.WorldQuestStates;

        /// <summary>Seeded at hydration: a KILL bounty (fell any outlaw) and a VISIT pilgrimage (reach a
        /// Shrine). Idempotent — a RESTORED world keeps its saved states.</summary>
        private void SeedWorldQuests()
        {
            if (_world == null || WorldQuestStates == null) return;
            if (!WorldQuestStates.ContainsKey(OutlawBountyQuestId.Value))
                WorldQuestStates[OutlawBountyQuestId.Value] = new QuestState(1, _world.Time);
            if (!WorldQuestStates.ContainsKey(ShrinePilgrimageQuestId.Value))
                WorldQuestStates[ShrinePilgrimageQuestId.Value] = new QuestState(1, _world.Time);
            UnityEngine.Debug.Log("[Quest] world quests seeded: outlaw bounty (kill) + shrine pilgrimage (visit).");
        }

        /// <summary>Everything that was ever agreed for pay, as it stands now.</summary>
        public System.Collections.Generic.IReadOnlyList<WorldQuestRecord> ReadPaidWork()
        {
            PaidWork.Look(_world);
            return _world.WorldContracts;
        }

        /// <summary>For the journal: who wants what done, where they are and what they pay, or how it ended.</summary>
        public string WorkInWords(WorldQuestRecord work)
        {
            string whose = $"{work.GiverName} in {(_world.Overland != null && _world.Overland.TryGetSettlement(work.GiverSettlementId, out var town) ? town.Name : "town")}";
            return work.State == WorkState.Done ? $"Done. {whose} paid {work.RewardGold} gold."
                : work.State != WorkState.Open ? work.Ended + " Nobody holds it against you, and nobody pays for it."
                : work.Proven ? $"It is done. Tell {whose}, and {work.RewardGold} gold are yours."
                : $"For {whose}. “{PaidWork.Terms(work)}”";
        }

        // Work can end while nobody speaks of it: the day goes by, or somebody else was faster.
        private void TellOfEndedWork()
        {
            var over = _world.WorldContracts.Find(work => !work.Told && work.State is WorkState.Late or WorkState.CalledOff);
            if (over == null) return;
            over.Told = true;
            LogCombat($"{over.Title}: {over.Ended}");
            UnityEngine.Debug.Log($"[Work] action=end id={over.Id.Value} kind={over.Template} result={over.State} tick={_world.Time.TotalMinutes}");
        }

        /// <summary>One-shot completion: marks the task, closes the quest, pays the reward into the purse.</summary>
        private void CompleteWorldQuest(QuestId id, int goldReward, string label)
        {
            if (_world == null || WorldQuestStates == null
                || !WorldQuestStates.TryGetValue(id.Value, out var state) || state == null || state.IsComplete) return;
            state.MarkTaskTriggered(0);
            state.SetCompleted(success: true);
            _world.PlayerGold += goldReward;
            GrantXp(60, "quest"); // F17: finished work teaches more than the kill itself
            _world.PlayerReputation += 1; // F23: finished work builds a name
            UnityEngine.Debug.Log($"[Rep] +1 (world quest) → {_world.PlayerReputation}.");
            _lastCombatLine = $"{label}: +{goldReward} gold.";
            UnityEngine.Debug.Log($"[Quest] {label} — quest complete, +{goldReward} gold (purse {_world.PlayerGold}).");
        }
    }
}
