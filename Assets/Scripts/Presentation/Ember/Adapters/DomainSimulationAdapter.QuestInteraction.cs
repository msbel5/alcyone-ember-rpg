using System.Collections.Generic;
using EmberCrpg.Domain.Narrative;
using EmberCrpg.Domain.Quest;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Interaction;
using EmberCrpg.Simulation.Inventory;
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
            var merged = new List<AskAboutTopic>(_questInteractions.BuildTopics(_world, actorId, npc));
            if (npc != null) AddWorkTopics(merged, npc);
            if (baseTopics != null)
                merged.AddRange(baseTopics);
            return merged;
        }

        private WorldQuestRecord _workOffer; // on the table in this talk, and not agreed to

        private void AddWorkTopics(List<AskAboutTopic> topics, NpcSeedRecord npc)
        {
            if (Speaker is { } hurt && hurt.Vitals.Health.Current < hurt.Vitals.Health.Max && PackConsumable.MedicineOf(_world) is { } medicine)
                topics.Add(new AskAboutTopic(MedicineTopic, $"Take this {medicine.DisplayName.ToLowerInvariant()}. It will do you good.", medicine.DisplayName, TopicKind.Deed));
            if (Speaker is { } owner)
            {
                var goods = Amends.GoodsOf(_world, owner);
                if (goods.Count > 0) topics.Add(new AskAboutTopic(GiveBackTopic, "This is yours. I took it.", string.Join(", ", goods.ConvertAll(item => item.DisplayName)), TopicKind.Deed));
                var broken = Amends.DamageTo(_world, owner);
                if (broken.Count > 0) topics.Add(new AskAboutTopic(RepairTopic, $"I broke your {string.Join(" and your ", System.Linq.Enumerable.Distinct(broken.ConvertAll(row => row.Id.Kind.ToString().ToLowerInvariant())))}. Here are {Amends.PriceOf(broken)} gold for it.", "What it costs to mend.", TopicKind.Deed));
            }
            if (PaidWork.With(_world, npc.Id) is { } agreed)
            {
                topics.Add(new AskAboutTopic(ReportWorkTopic, PaidWork.Report(_world, agreed), agreed.Title, TopicKind.Deed));
                topics.Add(new AskAboutTopic(GiveUpWorkTopic, "I cannot do what I promised you.", agreed.Title, TopicKind.Deed));
                return;
            }
            if (_workOffer != null) topics.Add(new AskAboutTopic(TakeWorkTopic, PaidWork.Yes(_workOffer), _workOffer.Title, TopicKind.Deed));
            else if (PaidWork.GivesWork(npc.Role) || TownNeeds.IsInNeed(_world, npc)) topics.Add(new AskAboutTopic(ContractWorkTopicId, "Do you have work for me?", $"{npc.Name} may have work on day {PaidWork.Today(_world)}.", TopicKind.Deed));
        }

        private bool TryHandleQuestInteractionTopic(string topicId)
        {
            if (string.IsNullOrEmpty(topicId) || _conversation == null)
                return false;

            var npc = ResolveActiveQuestNpc();
            if (TalkOfWork(topicId, npc) is { } answer)
            {
                _currentDialogLine = answer;
                _isDialogThinking = false;
                return true;
            }
            if (!_questInteractions.TrySelectTopic(_world, _activeDialogActorId, npc, topicId, out var line))
                return false;

            _currentDialogLine = line;
            _isDialogThinking = false;
            return true;
        }

        private const string ContractWorkTopicId = "contract_work", TakeWorkTopic = "work_take", ReportWorkTopic = "work_report", GiveUpWorkTopic = "work_give_up", MedicineTopic = "give_medicine", GiveBackTopic = "amends_goods", RepairTopic = "amends_repair";

        // Null when it is about something else. To ask is not to agree, and to agree is not to be paid.
        private string TalkOfWork(string topicId, NpcSeedRecord npc)
        {
            string line = null;
            bool done = false;
            var work = npc == null ? null : PaidWork.With(_world, npc.Id);
            switch (topicId)
            {
                case ContractWorkTopicId:
                    _workOffer = work = PaidWork.Offer(_world, npc, out line);
                    if (work != null) line = PaidWork.Terms(work);
                    break;
                case TakeWorkTopic when _workOffer != null:
                    done = PaidWork.Agree(_world, npc, _workOffer, out line);
                    _workOffer = done ? null : PaidWork.Offer(_world, npc, out _);
                    work = PaidWork.With(_world, npc.Id);
                    break;
                case ReportWorkTopic when work != null:
                    done = PaidWork.Conclude(_world, work, npc, out line);
                    break;
                case GiveUpWorkTopic when work != null:
                    line = PaidWork.GiveUp(_world, work);
                    break;
                case GiveBackTopic when Speaker != null:
                    line = Amends.GiveBack(_world, Speaker);
                    done = true;
                    break;
                case RepairTopic when Speaker != null:
                    int purse = _world.PlayerGold;
                    line = Amends.PayForRepair(_world, Speaker);
                    done = _world.PlayerGold < purse;
                    break;
                case MedicineTopic when Speaker != null:
                    int given = PackConsumable.Give(_world, Speaker);
                    done = given > 0;
                    line = done ? $"That does me good. ({Speaker.Name} recovers {given} health.)" : "You have nothing that would help me.";
                    if (done) PaidWork.Tended(_world, Speaker.Id);
                    break;
                default:
                    return null;
            }
            UnityEngine.Debug.Log($"[Work] action={topicId} actor={npc?.Id.Value} id={work?.Id.Value} kind={work?.Template} gold={work?.RewardGold} result={(done ? "done" : "told")} tick={_world.Time.TotalMinutes}");
            return line;
        }

        private NpcSeedRecord ResolveActiveQuestNpc()
            => _conversation == null ? null : SeedOf(_conversation.NpcId)
                ?? (Speaker != null ? ResolveNpcForActor(Speaker) : null);
    }
}
