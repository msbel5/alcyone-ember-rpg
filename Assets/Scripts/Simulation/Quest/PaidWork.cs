using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Memory;
using EmberCrpg.Domain.Quest;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.Living;

namespace EmberCrpg.Simulation.Quest
{
    /// <summary>
    /// Work for pay. Asking for it changes nothing, and an offer is worked out anew when it is agreed to. Then its gold leaves the
    /// till of whoever gives it and is laid aside: it goes to the player when the work is done, or back into that till. A piece of
    /// work ends once, and what the world no longer shows is never taken for done. What there is to do is in <see cref="TownNeeds"/>.
    /// </summary>
    public static class PaidWork
    {
        private const int Labour = 12, DayOnTheRoad = 4, Slack = 3, SavingsOfOthers = 40, ExperienceForIt = 60;
        private const ulong FirstId = 9100UL;
        private static readonly int[] DangerPay = { 0, 6, 14, 24 };
        private const string GaveToday = "gave_work/";
        /// <summary>What somebody keeps in mind of whoever did something for them. The words follow "you".</summary>
        public const string Memory = "work_done";

        /// <summary>Goods and fares at cost, the labour, the days on the road as they were planned, and the danger. Whoever takes longer earns no more.</summary>
        public static int Price(int goods, int fares, int days, int danger) => checked(goods + fares + Labour + DayOnTheRoad * days + DangerPay[danger]);

        /// <summary>There are no guilds: those who have some coin send others. Whoever is in need themselves can be asked too.</summary>
        public static bool GivesWork(NpcRole role) => role is NpcRole.Merchant or NpcRole.Noble or NpcRole.Priest or NpcRole.Scholar
            or NpcRole.Innkeeper or NpcRole.Blacksmith or NpcRole.Healer;

        public static int Today(WorldState world) => (int)(world.Time.TotalMinutes / GameTime.MinutesPerDay) + 1;

        /// <summary>What is agreed with this person and not over yet, or null.</summary>
        public static WorldQuestRecord With(WorldState world, NpcId giver) => world.WorldContracts.Find(work => work.State == WorkState.Open && work.GiverNpcId.Equals(giver));

        /// <summary>What this person would pay for now, or null and the reason in their words.</summary>
        public static WorldQuestRecord Offer(WorldState world, NpcSeedRecord giver, out string refusal)
        {
            refusal = "Nothing today. Ask again when the roads change.";
            if (giver == null || !TownNeeds.IsAlive(world, giver.Id)) return null;
            if (With(world, giver.Id) != null) { refusal = "One thing after the other. You have not done the last one yet."; return null; }
            // One piece of work a day from each of them, whatever became of it.
            if (world.NpcMemory.TryGet(Residents.BodyOf(giver.Id), out var memory) && memory.HasDialogueSeen(GaveToday + Today(world)))
            {
                refusal = "That was all I had for today. Ask me again tomorrow.";
                return null;
            }
            var work = TownNeeds.Of(world, giver, out string trouble);
            if (work == null)
            {
                refusal = trouble ?? TownNeeds.Rumour(world, giver) ?? refusal;
                return null;
            }
            (work.GiverNpcId, work.GiverName, work.GiverSettlementId) = (giver.Id, giver.Name, giver.Home);
            work.RewardGold = Price(work.Goods, work.Fares, work.Days, work.Danger);
            work.DeadlineDay = Today(world) + work.Days + Slack;
            if (InTheTill(world, giver) >= work.RewardGold) return work;
            refusal = "There would be something, but I have no coin to pay for it before the next wagon comes.";
            return null;
        }

        /// <summary>The player says yes to what was offered. If the world has moved on since, nothing is agreed and the new terms are told.</summary>
        public static bool Agree(WorldState world, NpcSeedRecord giver, WorldQuestRecord offered, out string line)
        {
            var work = Offer(world, giver, out line);
            if (work == null) return false;
            if ((work.Template, work.TargetNpcId, work.AnimalId, work.Quantity, work.RewardGold, work.DeadlineDay)
                != (offered.Template, offered.TargetNpcId, offered.AnimalId, offered.Quantity, offered.RewardGold, offered.DeadlineDay))
            {
                line = "It is not what it was when we spoke. " + Terms(work);
                return false;
            }
            Till(world, giver).Gold -= work.RewardGold;
            work.Id = new QuestId(world.WorldContracts.Aggregate(FirstId - 1UL, (last, known) => Math.Max(last, known.Id.Value)) + 1UL);
            world.WorldContracts.Add(work);
            world.NpcMemory.GetOrCreate(Residents.BodyOf(giver.Id)).MarkDialogueSeen(GaveToday + Today(world));
            line = $"Then it is agreed. I have laid {work.RewardGold} gold aside. Come back to me before day {work.DeadlineDay} is over.";
            return true;
        }

        /// <summary>Back with whoever gave the work. When it is done they pay, once. Otherwise they say what is missing.</summary>
        public static bool Conclude(WorldState world, WorldQuestRecord work, NpcSeedRecord with, out string line)
        {
            Look(world);
            line = work.State == WorkState.Done ? "That is paid already." : work.State != WorkState.Open ? work.Ended
                : with == null || !with.Id.Equals(work.GiverNpcId) ? $"That is between you and {work.GiverName}." : null;
            if (line != null) return false;
            if (work.Template == WorldQuestTemplate.Stores && !work.Proven) work.Proven = TownNeeds.HandOver(world, work.GiverSettlementId, work.Quantity);
            if (!work.Proven)
            {
                line = Missing(world, work) + " " + Terms(work);
                return false;
            }
            work.State = WorkState.Done;
            world.PlayerGold += work.RewardGold;
            world.PlayerXp += ExperienceForIt;
            world.PlayerReputation += 1; // finished work builds a name
            var body = world.Actors.Get(Residents.BodyOf(with.Id));
            world.NpcMemory.GetOrCreate(body.Id).RecordEvent(new InteractionEvent(world.Time, Memory, CompanionService.FindPlayer(world)?.Id ?? default, WhatWasDone(work), work.Template.ToString(), work.RewardGold, body.Position));
            line = $"So it is done. Here are your {work.RewardGold} gold, and my thanks.";
            return true;
        }

        // ----- what the party does

        /// <summary>It has felled somebody.</summary>
        public static void Felled(WorldState world, NpcId who)
        {
            foreach (var work in Open(world, WorldQuestTemplate.Kill)) if (work.TargetNpcId.Equals(who)) work.Proven = true;
        }

        /// <summary>It has given somebody health back, by whatever means.</summary>
        public static void Tended(WorldState world, ActorId body)
        {
            foreach (var work in Open(world, WorldQuestTemplate.Care)) if (Residents.BodyOf(work.TargetNpcId).Equals(body)) work.Begun = true;
            Look(world);
        }

        /// <summary>It has led a goat back to its pasture.</summary>
        /// <param name="tell">Says it to the player.</param>
        public static void BroughtHome(WorldState world, ulong animal, Action<string> tell)
        {
            var work = Open(world, WorldQuestTemplate.Stray).Find(row => row.AnimalId == animal);
            if (work != null) work.Proven = true;
            tell(work == null ? "The goat is back on its pasture." : $"The goat is back on its pasture. Tell {work.GiverName}.");
        }

        private static List<WorldQuestRecord> Open(WorldState world, WorldQuestTemplate kind) => world.WorldContracts.FindAll(work => work.State == WorkState.Open && work.Template == kind);

        /// <summary>The player takes back their word. Nobody holds it against them.</summary>
        public static string GiveUp(WorldState world, WorldQuestRecord work)
        {
            if (work.State == WorkState.Open) End(world, work, WorkState.CalledOff, "You gave it back.");
            work.Told = true;
            return "Then somebody else will see to it. No harm done.";
        }

        /// <summary>What has become of open work, whether anybody opens a page or not: once an hour, and before anybody speaks of it.</summary>
        public static void Look(WorldState world)
        {
            foreach (var work in world.WorldContracts)
            {
                if (work.State != WorkState.Open) continue;
                if (work.Template == WorldQuestTemplate.Care && work.Begun && TownNeeds.IsAlive(world, work.TargetNpcId) && !TownNeeds.IsHurt(world, work.TargetNpcId)) work.Proven = true;
                if (!TownNeeds.IsAlive(world, work.GiverNpcId)) End(world, work, WorkState.CalledOff, $"{work.GiverName} is dead, and nobody else knows of your agreement.");
                else if (work.Proven) continue; // it was done in time, and the thanks can wait
                else if (IsGone(world, work) is { } why) End(world, work, WorkState.CalledOff, why);
                else if (Today(world) > work.DeadlineDay) End(world, work, WorkState.Late, $"Day {work.DeadlineDay} went by, and it was not done.");
            }
        }

        // Why nobody needs it any more, or null while somebody does. Grain that was sent for is taken however full the store is by then.
        private static string IsGone(WorldState world, WorldQuestRecord work)
        {
            switch (work.Template)
            {
                case WorldQuestTemplate.Kill when !TownNeeds.IsAlive(world, work.TargetNpcId):
                    return world.Actors.Contains(Residents.BodyOf(work.TargetNpcId)) ? $"{work.TargetNpcName} is dead, and it was not your doing." : $"Nobody can say what became of {work.TargetNpcName}.";
                case WorldQuestTemplate.Care when !TownNeeds.IsHurt(world, work.TargetNpcId): return $"{work.TargetNpcName} got well without you.";
                case WorldQuestTemplate.Stray when !world.Critters.Exists(goat => goat.Id == work.AnimalId && goat.StrayedAt != 0L): return "The goat found home by itself.";
                default: return null;
            }
        }

        private static void End(WorldState world, WorldQuestRecord work, WorkState state, string why)
        {
            (work.State, work.Ended) = (state, why);
            if (Residents.SeedOf(world, Residents.BodyOf(work.GiverNpcId)) is { } giver) Till(world, giver).Gold += work.RewardGold;
        }

        // ----- in words

        /// <summary>What is asked, until when, and what the price is made of.</summary>
        public static string Terms(WorldQuestRecord work)
        {
            var parts = new List<string> { $"{Labour} for your trouble" };
            if (work.Goods > 0) parts.Insert(0, $"{work.Goods} for the grain");
            if (work.Days > 0) parts.Add($"{DayOnTheRoad * work.Days} for {(work.Days == 1 ? "a day" : work.Days + " days")} on the road");
            if (work.Fares > 0) parts.Add($"{work.Fares} for the ship");
            if (work.Danger > 0) parts.Add($"{DangerPay[work.Danger]} because it is {(work.Danger == 1 ? "not without danger" : work.Danger == 2 ? "dangerous" : "very dangerous")}");
            string price = parts.Count == 1 ? $"{work.RewardGold} gold" : $"{work.RewardGold} gold: {string.Join(", ", parts.Take(parts.Count - 1))} and {parts[parts.Count - 1]}";
            return $"{Task(work)} Do it by day {work.DeadlineDay}, come back to me, and you have {price}.";
        }

        private static string Task(WorldQuestRecord work)
        {
            switch (work.Template)
            {
                case WorldQuestTemplate.Stores:
                    return $"The store of the town is nearly empty. Bring me {work.Quantity} measures of wheat. "
                        + (work.Days == 0 ? "You have that much with you." : $"In {work.TargetSettlementName} they have some to spare, and the merchants there sell it.");
                case WorldQuestTemplate.Care: return "Something tore my side open, and it does not close. Dress it, or bring me something that heals.";
                case WorldQuestTemplate.Stray: return $"One of my goats did not come home. Somebody saw it {work.Hint}. Bring it back to me.";
                default: // a beast is called after its lair, and a person is not
                    return (work.TargetNpcName.EndsWith(work.TargetSettlementName, StringComparison.Ordinal) ? $"The {work.TargetNpcName} is a danger to everybody who comes near"
                        : $"{work.TargetNpcName} is a danger to everybody in {work.TargetSettlementName}") + ". Put an end to it.";
            }
        }

        /// <summary>The player's yes, with all that it means.</summary>
        public static string Yes(WorldQuestRecord work)
        {
            switch (work.Template)
            {
                case WorldQuestTemplate.Stores: return $"I will bring you {work.Quantity} measures of wheat for {work.RewardGold} gold.";
                case WorldQuestTemplate.Care: return $"I will see to your wound for {work.RewardGold} gold.";
                case WorldQuestTemplate.Stray: return $"I will bring your goat home for {work.RewardGold} gold.";
                default: return $"I will hunt {work.TargetNpcName} for {work.RewardGold} gold.";
            }
        }

        /// <summary>Whether there is nothing left but to tell it.</summary>
        public static bool IsReady(WorldState world, WorldQuestRecord work) => work.Proven || work.Template == WorldQuestTemplate.Stores && TownNeeds.GrainOfTheParty(world) >= work.Quantity;

        /// <summary>What the player says when they come back.</summary>
        public static string Report(WorldState world, WorldQuestRecord work)
        {
            if (!IsReady(world, work)) return "What was it that you wanted done?";
            switch (work.Template)
            {
                case WorldQuestTemplate.Stores: return $"Here are your {work.Quantity} measures of wheat.";
                case WorldQuestTemplate.Care: return "Your wound is closed. Take care of it.";
                case WorldQuestTemplate.Stray: return "Your goat is home again.";
                default: return $"It is done. {work.TargetNpcName} is dead.";
            }
        }

        private static string Missing(WorldState world, WorldQuestRecord work)
        {
            switch (work.Template)
            {
                case WorldQuestTemplate.Stores: return $"You have {TownNeeds.GrainOfTheParty(world)} measures that are your own.";
                case WorldQuestTemplate.Care: return "It still hurts with every breath.";
                case WorldQuestTemplate.Stray: return "It is still out there.";
                default: return $"{work.TargetNpcName} still draws breath.";
            }
        }

        private static string WhatWasDone(WorldQuestRecord work)
        {
            switch (work.Template)
            {
                case WorldQuestTemplate.Stores: return "brought us grain when the store was empty";
                case WorldQuestTemplate.Care: return "saw to my wound";
                case WorldQuestTemplate.Stray: return "brought my goat home";
                default: return "put an end to " + work.TargetNpcName;
            }
        }

        // ----- the till

        // Who sells nothing has savings instead of a till, and a counter without wares holds them.
        private static int InTheTill(WorldState world, NpcSeedRecord person) => ShopRules.Find(world, person.Home.Value, Residents.BodyOf(person.Id))?.Gold ?? Savings(person.Role);

        private static Shop Till(WorldState world, NpcSeedRecord person)
        {
            var body = Residents.BodyOf(person.Id);
            var till = ShopRules.Find(world, person.Home.Value, body);
            if (till == null) world.Shops.Add(till = new Shop(person.Home.Value, body, null, Savings(person.Role)) { UsualGold = Savings(person.Role) });
            return till;
        }

        private static int Savings(NpcRole role) => role == NpcRole.Noble ? 300 : SavingsOfOthers;
    }
}
