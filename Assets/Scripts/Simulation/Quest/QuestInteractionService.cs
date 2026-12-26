using System;
using System.Collections.Generic;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Data.Quests;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.Narrative;
using EmberCrpg.Domain.Process;
using EmberCrpg.Domain.Quest;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Inventory;

namespace EmberCrpg.Simulation.Quest
{
    /// <summary>Deterministic interaction commands for quests that require explicit NPC handoff.</summary>
    public sealed class QuestInteractionService
    {
        public const string ForgeIronIngotTopicId = "forge_work";
        private const string IronOre = "iron_ore";
        private const string Fuel = "fuel";
        private const string IronIngot = "iron_ingot";

        public const string SmithCommissionTopicId = "smith_commission";
        public const int IngotsForSword = 2;
        public const int CommissionGold = 15;

        public IReadOnlyList<AskAboutTopic> BuildTopics(WorldState world, ActorId actorId, NpcSeedRecord npc)
        {
            if (!IsForgeQuestGiver(world, actorId, npc) || GiverOf(world) is var giver && !giver.IsEmpty && !giver.Equals(actorId))
                return Array.Empty<AskAboutTopic>(); // another smith's order is no business of theirs

            var state = TryGetForgeState(world);
            if (state != null && state.IsComplete)
                // W31 ('craft bile edemedim'): the smith no longer goes silent after the errand -
                // the commission is the ingot's consumer and the forge's standing offer.
                return new[]
                {
                    new AskAboutTopic(SmithCommissionTopicId, "forge a blade",
                        $"{npc?.Name ?? "The smith"} will work {IngotsForSword} ingots into a blade for {CommissionGold} gold.", TopicKind.Deed)
                };

            return new[]
            {
                new AskAboutTopic(ForgeIronIngotTopicId, BuildLabel(state), BuildPreview(state, npc), TopicKind.Deed)
            };
        }

        public bool TrySelectTopic(
            WorldState world,
            ActorId actorId,
            NpcSeedRecord npc,
            string topicId,
            out string line)
        {
            line = string.Empty;
            if (string.Equals(topicId, SmithCommissionTopicId, StringComparison.Ordinal))
                return TryHandleSmithCommission(world, actorId, npc, out line);
            if (!string.Equals(topicId, ForgeIronIngotTopicId, StringComparison.Ordinal))
                return false;
            if (world == null || !IsForgeQuestGiver(world, actorId, npc))
                return false;

            world.EnsureInvariants();
            var state = TryGetForgeState(world);
            if (state == null)
                return TryStartForgeQuest(world, actorId, npc, out line);

            if (state.IsComplete)
            {
                line = $"{npc.Name} nods toward the cooled ingot. \"That work is done. The town remembers.\"";
                return true;
            }

            if (!state.IsTaskTriggered(0))
            {
                line = $"{npc.Name} taps the workbench. \"Ore and fuel first. Bring me one forged iron ingot.\"";
                return true;
            }

            if (!world.PlayerInventory.TryRemoveStackable(IronIngot, 1))
            {
                line = $"{npc.Name} checks your pack. \"The ingot is the proof. Come back with one in hand.\"";
                return true;
            }

            state.SetCompleted(success: true);
            world.PlayerGold += 10; // W31: the handshake finally PAYS - delivery was reward-less
            AppendQuestEvent(world, WorldEventKind.QuestCompleted, actorId, "quest_completed:Forge an Iron Ingot:success");
            line = $"{npc.Name} weighs the ingot, then wraps it in oiled cloth. \"Good. You can shape iron, and maybe more.\"";
            return true;
        }

        /// <summary>The smith who waits for the ingot. Nobody before the errand is taken and after it is done, in older games, and
        /// when that smith has died: then any smith will do.</summary>
        public static ActorId GiverOf(WorldState world)
        {
            var state = TryGetForgeState(world);
            return state != null && !state.IsComplete && state.Giver != 0UL && world.Actors.TryGet(new ActorId(state.Giver), out var smith) && smith.IsAlive ? smith.Id : default;
        }

        public static bool IsForgeQuestGiver(WorldState world, ActorId actorId, NpcSeedRecord npc)
        {
            if (npc != null && (npc.Role == NpcRole.Blacksmith || npc.Role == NpcRole.Artisan))
                return true;
            if (world?.Actors == null || actorId.IsEmpty || !world.Actors.TryGet(actorId, out var actor))
                return false;

            foreach (var preference in actor.JobPreferences)
            {
                if (preference.Kind == JobKind.Smith)
                    return true;
            }

            return false;
        }

        // W31 ('iron ingot aldim craft edemedim'): command-driven from dialog only - no
        // per-tick system touches it, so determinism is untouched. Refunds on failure: the
        // commission never half-happens.
        private static bool TryHandleSmithCommission(WorldState world, ActorId actorId, NpcSeedRecord npc, out string line)
        {
            line = string.Empty;
            if (world == null || !IsForgeQuestGiver(world, actorId, npc))
                return false;
            world.EnsureInvariants();
            var name = npc?.Name ?? "The smith";
            var inventory = world.PlayerInventory ?? (world.PlayerInventory = new InventoryState(10));
            int held = CountStackable(inventory, IronIngot);
            if (held < IngotsForSword)
            {
                line = $"{name} holds up two fingers. \"Two ingots make a blade. You carry {held}.\"";
                return true;
            }
            if (world.PlayerGold < CommissionGold)
            {
                line = $"{name} names the price. \"{CommissionGold} gold for the labor. Iron is not skill.\"";
                return true;
            }
            if (!inventory.TryRemoveStackable(IronIngot, IngotsForSword))
            {
                line = $"{name} frowns at your pack. \"Bring the ingots loose and sorted.\"";
                return true;
            }
            world.PlayerGold -= CommissionGold;
            var sword = WorldItemCatalog.CreateForgedIronSword(NextItemId(inventory));
            if (!inventory.TryAdd(sword))
            {
                world.PlayerGold += CommissionGold;
                EnsureInventoryContains(inventory, IronIngot, "Iron Ingot", IngotsForSword);
                line = $"{name} shrugs. \"No room for a blade, no blade. Clear your pack.\"";
                return true;
            }
            AppendQuestEvent(world, WorldEventKind.RecipeCompleted, actorId, "smith_commission:forged_iron_sword");
            line = $"{name} quenches the blade and offers the grip. \"Forged iron. Treat it better than your pack.\"";
            return true;
        }

        private static int CountStackable(InventoryState inventory, string templateId)
        {
            int count = 0;
            foreach (var item in inventory.Items)
                if (item != null && string.Equals(item.TemplateId, templateId, StringComparison.Ordinal))
                    count += item.Quantity;
            return count;
        }

        // Floor 4001 spaces quest-commission ids past ordinary pickup/crafted mints; delegates
        // the scan to InventoryState.NextItemId — ONE arithmetic home for the scan itself.
        private const ulong CommissionIdFloor = 4001UL;
        private static ItemId NextItemId(InventoryState inventory)
        {
            ulong next = inventory.NextItemId().Value;
            return new ItemId(next < CommissionIdFloor ? CommissionIdFloor : next);
        }

        private static bool TryStartForgeQuest(WorldState world, ActorId actorId, NpcSeedRecord npc, out string line)
        {
            var inventory = world.PlayerInventory ?? (world.PlayerInventory = new InventoryState(10));
            if (!CanAddMissingStacks(inventory, IronOre, Fuel))
            {
                line = $"{npc.Name} studies your pack. \"Make room first. I will not hand ore into a full bag.\"";
                return true;
            }

            EnsureInventoryContains(inventory, IronOre, "Iron Ore", 2);
            EnsureInventoryContains(inventory, Fuel, "Fuel", 1);

            var quest = QuestCatalog.ForgeIronIngot();
            world.Quests.Add(quest.Id, new QuestState(quest.Tasks.Count, world.Time) { Giver = actorId.Value });
            AppendQuestEvent(world, WorldEventKind.QuestStarted, actorId, "quest_started:Forge an Iron Ingot");

            line = $"{npc.Name} gives you ore and fuel. \"Use the furnace. Return with one iron ingot, not excuses.\"";
            return true;
        }

        private static QuestState TryGetForgeState(WorldState world)
        {
            if (world?.Quests == null)
                return null;
            return world.Quests.TryGet(QuestCatalog.ForgeIronIngotId, out var state) ? state : null;
        }

        private static string BuildLabel(QuestState state)
        {
            if (state == null)
                return "forge work";
            return state.IsTaskTriggered(0) ? "deliver the ingot" : "the iron job";
        }

        private static string BuildPreview(QuestState state, NpcSeedRecord npc)
        {
            if (state == null)
                return $"{npc.Name} has a small forge job for steady hands.";
            return state.IsTaskTriggered(0)
                ? $"{npc.Name} is waiting for the forged ingot."
                : $"{npc.Name} expects one iron ingot from the ore and fuel already given.";
        }

        private static bool CanAddMissingStacks(InventoryState inventory, params string[] templateIds)
        {
            var missing = 0;
            foreach (var templateId in templateIds)
            {
                if (!inventory.Contains(templateId))
                    missing++;
            }

            return inventory.Items.Count + missing <= inventory.Capacity;
        }

        private static void EnsureInventoryContains(
            InventoryState inventory,
            string templateId,
            string displayName,
            int requiredQuantity)
        {
            var existingQuantity = 0;
            foreach (var item in inventory.Items)
            {
                if (!item.IsEquipment && string.Equals(item.TemplateId, templateId, StringComparison.Ordinal))
                    existingQuantity += item.Quantity;
            }

            if (existingQuantity < requiredQuantity)
                inventory.TryAdd(new InventoryItem(inventory.NextItemId(), templateId, displayName, requiredQuantity - existingQuantity));
        }

        private static void AppendQuestEvent(WorldState world, WorldEventKind kind, ActorId actorId, string reason)
        {
            var subject = actorId;
            if (subject.IsEmpty && world.Actors.TryFirstByRole(EmberCrpg.Domain.Actors.ActorRole.Player, out var player))
                subject = player.Id;
            if (subject.IsEmpty)
                return;

            world.Events.Append(new WorldEvent(world.Time, kind, subject, default, reason));
        }
    }
}
