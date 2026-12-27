using System;
using System.Collections.Generic;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Quest;
using EmberCrpg.Domain.World;

namespace EmberCrpg.Data.Save
{
    public static partial class WorldSaveMapper
    {
        private static WatchRoundSaveData ToRoundData(WatchRound round)
            => round == null ? null : new WatchRoundSaveData { night = round.Night, seen = round.Seen, door = round.Door, shutIt = round.ShutIt };

        private static WatchRound ToRound(WatchRoundSaveData data)
            => data == null || data.door == 0UL ? null : new WatchRound { Night = data.night, Seen = data.seen & 3, Door = data.door, ShutIt = data.shutIt };

        private static QuestStateSaveData[] ToQuestStoreData(QuestStore store)
        {
            if (store == null)
                return Array.Empty<QuestStateSaveData>();

            var rows = new List<QuestStateSaveData>();
            foreach (var entry in store.Active)
            {
                if (entry.Value == null)
                    continue;

                rows.Add(new QuestStateSaveData
                {
                    questId = (long)entry.Key.Value,
                    giver = entry.Value.Giver,
                    startTickMinutes = entry.Value.StartTick.TotalMinutes,
                    isComplete = entry.Value.IsComplete,
                    isSuccess = entry.Value.IsSuccess,
                    triggeredTasks = (bool[])entry.Value.TriggeredTasks.Clone(),
                });
            }

            return rows.ToArray();
        }

        private static QuestStore ToQuestStore(QuestStateSaveData[] data)
        {
            var store = new QuestStore();
            foreach (var row in data ?? Array.Empty<QuestStateSaveData>())
            {
                if (row == null || row.questId <= 0)
                    continue;

                var state = new QuestState(row.triggeredTasks?.Length ?? 0, new GameTime(row.startTickMinutes));
                foreach (var index in TriggeredIndexes(row.triggeredTasks))
                    state.MarkTaskTriggered(index);
                if (row.isComplete)
                    state.SetCompleted(row.isSuccess);

                state.Giver = row.giver;
                store.Add(new QuestId((ulong)row.questId), state);
            }

            return store;
        }

        // F22: the fixed world-quest pair's states — same DTO as the kernel store, keyed raw.
        private static QuestStateSaveData[] ToWorldQuestStatesData(Dictionary<ulong, QuestState> states)
        {
            if (states == null || states.Count == 0)
                return Array.Empty<QuestStateSaveData>();
            var rows = new List<QuestStateSaveData>();
            foreach (var entry in states)
            {
                if (entry.Value == null) continue;
                rows.Add(new QuestStateSaveData
                {
                    questId = (long)entry.Key,
                    startTickMinutes = entry.Value.StartTick.TotalMinutes,
                    isComplete = entry.Value.IsComplete,
                    isSuccess = entry.Value.IsSuccess,
                    triggeredTasks = (bool[])entry.Value.TriggeredTasks.Clone(),
                });
            }
            return rows.ToArray();
        }

        private static Dictionary<ulong, QuestState> ToWorldQuestStates(QuestStateSaveData[] data)
        {
            var states = new Dictionary<ulong, QuestState>();
            foreach (var row in data ?? Array.Empty<QuestStateSaveData>())
            {
                if (row == null || row.questId <= 0) continue;
                var state = new QuestState(row.triggeredTasks?.Length ?? 0, new GameTime(row.startTickMinutes));
                foreach (var index in TriggeredIndexes(row.triggeredTasks))
                    state.MarkTaskTriggered(index);
                if (row.isComplete)
                    state.SetCompleted(row.isSuccess);
                states[(ulong)row.questId] = state;
            }
            return states;
        }

        // Paid work: straight field mapping, both directions.
        private static WorldContractSaveData[] ToWorldContractsData(List<WorldQuestRecord> contracts)
        {
            if (contracts == null || contracts.Count == 0)
                return Array.Empty<WorldContractSaveData>();
            var rows = new List<WorldContractSaveData>();
            foreach (var q in contracts)
            {
                if (q == null) continue;
                rows.Add(new WorldContractSaveData
                {
                    id = (long)q.Id.Value,
                    template = (int)q.Template,
                    title = q.Title,
                    giverNpcId = (long)q.GiverNpcId.Value,
                    giverName = q.GiverName,
                    giverSettlementId = (long)q.GiverSettlementId.Value,
                    targetSettlementId = (long)q.TargetSettlementId.Value,
                    targetSettlementName = q.TargetSettlementName,
                    targetNpcId = (long)q.TargetNpcId.Value,
                    targetNpcName = q.TargetNpcName,
                    quantity = q.Quantity, animalId = (long)q.AnimalId, hint = q.Hint,
                    goods = q.Goods, fares = q.Fares, days = q.Days, danger = q.Danger,
                    rewardGold = q.RewardGold,
                    deadlineDay = q.DeadlineDay,
                    state = (int)q.State,
                    proven = q.Proven,
                    begun = q.Begun,
                    ended = q.Ended,
                    told = q.Told,
                });
            }
            return rows.ToArray();
        }

        private static List<WorldQuestRecord> ToWorldContracts(WorldContractSaveData[] data)
        {
            var contracts = new List<WorldQuestRecord>();
            foreach (var row in data ?? Array.Empty<WorldContractSaveData>())
            {
                // Before version 7 errands were thought up at random and written down for people who knew nothing of them.
                if (row == null || row.id <= 0 || row.giverSettlementId == 0) continue;
                contracts.Add(new WorldQuestRecord
                {
                    Id = new QuestId((ulong)row.id),
                    Template = (WorldQuestTemplate)row.template,
                    Title = row.title ?? string.Empty,
                    GiverNpcId = new EmberCrpg.Domain.Worldgen.NpcId((ulong)row.giverNpcId),
                    GiverName = row.giverName ?? string.Empty,
                    GiverSettlementId = new EmberCrpg.Domain.Worldgen.SettlementId((ulong)row.giverSettlementId),
                    TargetSettlementId = new EmberCrpg.Domain.Worldgen.SettlementId((ulong)row.targetSettlementId),
                    TargetSettlementName = row.targetSettlementName ?? string.Empty,
                    TargetNpcId = new EmberCrpg.Domain.Worldgen.NpcId((ulong)row.targetNpcId),
                    TargetNpcName = row.targetNpcName ?? string.Empty,
                    Quantity = row.quantity, AnimalId = (ulong)row.animalId, Hint = row.hint ?? string.Empty,
                    Goods = row.goods, Fares = row.fares, Days = row.days, Danger = row.danger,
                    RewardGold = row.rewardGold,
                    DeadlineDay = row.deadlineDay,
                    State = (WorkState)row.state,
                    Proven = row.proven,
                    Begun = row.begun,
                    Ended = row.ended ?? string.Empty,
                    Told = row.told,
                });
            }
            return contracts;
        }

        private static IEnumerable<int> TriggeredIndexes(bool[] flags)
        {
            for (var i = 0; i < (flags?.Length ?? 0); i++)
            {
                if (flags[i])
                    yield return i;
            }
        }
    }
}
