using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.Quest;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Overland;
using EmberCrpg.Simulation.World;

namespace EmberCrpg.Simulation.Quest
{
    /// <summary>
    /// Work for pay. Asking for it changes nothing, and an offer is worked out anew when it is agreed to. Then its gold leaves the
    /// till of whoever gives it and is laid aside: it goes to the player when the work is done, or back into that till. A piece of
    /// work ends once, and what the world no longer shows is never taken for done.
    /// </summary>
    public static class PaidWork
    {
        /// <summary>No errand is farther than this. The main story has no such bound.</summary>
        public const int FarthestDays = 7;
        private const int Labour = 12, DayOnTheRoad = 4, Slack = 3, SavingsOfOthers = 40, ExperienceForIt = 60;
        private const ulong FirstId = 9100UL;
        private static readonly int[] DangerPay = { 0, 6, 14, 24 };
        private const string GaveToday = "gave_work/";

        /// <summary>Goods and fares at cost, the labour, the days on the road as they were planned, and the danger. Whoever takes longer earns no more.</summary>
        public static int Price(int goods, int fares, int days, int danger) => checked(goods + fares + Labour + DayOnTheRoad * days + DangerPay[danger]);

        /// <summary>There are no guilds: people give work, those who have some coin.</summary>
        public static bool GivesWork(NpcRole role) => role is NpcRole.Merchant or NpcRole.Noble or NpcRole.Priest or NpcRole.Scholar
            or NpcRole.Innkeeper or NpcRole.Blacksmith or NpcRole.Healer;

        public static int Today(WorldState world) => (int)(world.Time.TotalMinutes / GameTime.MinutesPerDay) + 1;

        /// <summary>What is agreed with this person and not over yet, or null.</summary>
        public static WorldQuestRecord With(WorldState world, NpcId giver) => world.WorldContracts.Find(work => work.State == WorkState.Open && work.GiverNpcId.Equals(giver));

        /// <summary>What this person would pay for now, or null and the reason in their words.</summary>
        public static WorldQuestRecord Offer(WorldState world, NpcSeedRecord giver, out string refusal)
        {
            refusal = "Nothing today. Ask again when the roads change.";
            if (giver == null || !IsAlive(world, giver.Id)) return null;
            if (With(world, giver.Id) != null) { refusal = "One thing after the other. You have not done the last one yet."; return null; }
            // One piece of work a day from each of them, whatever became of it.
            if (world.NpcMemory.TryGet(Residents.BodyOf(giver.Id), out var memory) && memory.HasDialogueSeen(GaveToday + Today(world)))
            {
                refusal = "That was all I had for today. Ask me again tomorrow.";
                return null;
            }
            var work = Hunt(world, giver);
            if (work == null) return null;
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
            if ((work.Template, work.TargetNpcId, work.RewardGold, work.DeadlineDay) != (offered.Template, offered.TargetNpcId, offered.RewardGold, offered.DeadlineDay))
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
                : with == null || !with.Id.Equals(work.GiverNpcId) ? $"That is between you and {work.GiverName}."
                : !work.Proven ? $"{work.TargetNpcName} still draws breath. " + Terms(work) : null;
            if (line != null) return false;
            work.State = WorkState.Done;
            world.PlayerGold += work.RewardGold;
            world.PlayerXp += ExperienceForIt;
            world.PlayerReputation += 1; // finished work builds a name
            line = $"So it is done. Here are your {work.RewardGold} gold, and my thanks.";
            return true;
        }

        /// <summary>The party has felled somebody.</summary>
        public static void Felled(WorldState world, NpcId who)
        {
            foreach (var work in world.WorldContracts)
                if (work.State == WorkState.Open && work.Template == WorldQuestTemplate.Kill && work.TargetNpcId.Equals(who)) work.Proven = true;
        }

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
                if (!IsAlive(world, work.GiverNpcId)) End(world, work, WorkState.CalledOff, $"{work.GiverName} is dead, and nobody else knows of your agreement.");
                else if (work.Proven) continue; // it was done in time, and the thanks can wait
                else if (work.Template == WorldQuestTemplate.Kill && !IsAlive(world, work.TargetNpcId))
                    End(world, work, WorkState.CalledOff, world.Actors.Contains(Residents.BodyOf(work.TargetNpcId))
                        ? $"{work.TargetNpcName} is dead, and it was not your doing." : $"Nobody can say what became of {work.TargetNpcName}.");
                else if (Today(world) > work.DeadlineDay) End(world, work, WorkState.Late, $"Day {work.DeadlineDay} went by, and it was not done.");
            }
        }

        private static void End(WorldState world, WorldQuestRecord work, WorkState state, string why)
        {
            (work.State, work.Ended) = (state, why);
            if (Residents.SeedOf(world, Residents.BodyOf(work.GiverNpcId)) is { } giver) Till(world, giver).Gold += work.RewardGold;
        }

        // ----- what there is to do

        // One of the nearest that somebody could reach within a week. Who that is changes with the day and with who is asked.
        private static WorldQuestRecord Hunt(WorldState world, NpcSeedRecord giver)
        {
            var near = Near(world, giver.Home);
            var marks = world.NpcSeeds.Where(seed => seed != null && seed.Role == NpcRole.Outlaw && !DelveDwellers.IsWarden(seed.Id) && near.ContainsKey(seed.Home.Value) && IsAlive(world, seed.Id)
                && !world.WorldContracts.Exists(work => work.State == WorkState.Open && work.TargetNpcId.Equals(seed.Id)))
                .OrderBy(seed => near[seed.Home.Value]).ThenBy(seed => seed.Id.Value).Take(3).ToList();
            if (marks.Count == 0) return null;
            var mark = marks[(int)(((ulong)Today(world) * 31UL + giver.Id.Value) % (ulong)marks.Count)];
            var body = world.Actors.Get(Residents.BodyOf(mark.Id));
            var work = new WorldQuestRecord
            {
                Template = WorldQuestTemplate.Kill, TargetNpcId = mark.Id, TargetNpcName = mark.Name, Title = "Hunt " + mark.Name,
                Danger = body.Vitals.Health.Max <= 20 ? 1 : body.Vitals.Health.Max <= 45 ? 2 : 3,
            };
            return SetTheWay(world, work, giver.Home, mark.Home) ? work : null;
        }

        /// <summary>Towns within a week of this one, with the minutes it takes. This one is there with none.</summary>
        private static Dictionary<ulong, int> Near(WorldState world, SettlementId from)
        {
            var near = new Dictionary<ulong, int> { [from.Value] = 0 };
            if (world.Overland == null || !world.Overland.TryGetSettlement(from, out var here)) return near;
            foreach (var row in RoadNetwork.Of(world.Overland).Reach(SpotOf(here), world.Time.TotalMinutes))
                if (RoadNetwork.DaysOf(row.Value) <= FarthestDays) near[row.Key] = row.Value;
            near[from.Value] = 0;
            return near;
        }

        // The way there and back, with what the ships take. False when there is none, or it is too far.
        private static bool SetTheWay(WorldState world, WorldQuestRecord work, SettlementId from, SettlementId to)
        {
            work.TargetSettlementId = to;
            if (world.Overland == null || !world.Overland.TryGetSettlement(to, out var there)) return from.Equals(to);
            work.TargetSettlementName = there.Name;
            if (from.Equals(to)) return true;
            var roads = RoadNetwork.Of(world.Overland);
            world.Overland.TryGetSettlement(from, out var here);
            int party = JourneyRules.PartyOf(world);
            var out_ = roads.Plan(SpotOf(here), to, world.Time.TotalMinutes, party);
            if (!out_.Found || out_.Days > FarthestDays) return false;
            var back = roads.Plan(SpotOf(there), from, world.Time.TotalMinutes + out_.Minutes, party);
            if (!back.Found) return false;
            (work.Days, work.Fares) = (out_.Days + back.Days, out_.Fare + back.Fare);
            return true;
        }

        private static WorldSpot SpotOf(OverlandSettlement place) => new WorldSpot(place.TilePosition.X, place.TilePosition.Y);
        private static bool IsAlive(WorldState world, NpcId person) => world.Actors.TryGet(Residents.BodyOf(person), out var body) && body.IsAlive;

        // ----- in words

        /// <summary>What is asked, until when, and what the price is made of.</summary>
        public static string Terms(WorldQuestRecord work)
        {
            var parts = new List<string> { $"{Labour} for your trouble" };
            if (work.Days > 0) parts.Add($"{DayOnTheRoad * work.Days} for {Days(work.Days)} on the road");
            if (work.Fares > 0) parts.Add($"{work.Fares} for the ship");
            if (work.Danger > 0) parts.Add($"{DangerPay[work.Danger]} because it is {(work.Danger == 1 ? "not without danger" : work.Danger == 2 ? "dangerous" : "very dangerous")}");
            string price = parts.Count == 1 ? $"{work.RewardGold} gold" : $"{work.RewardGold} gold: {string.Join(", ", parts.Take(parts.Count - 1))} and {parts[parts.Count - 1]}";
            return $"{Task(work)} Do it by day {work.DeadlineDay}, come back to me, and you have {price}.";
        }

        // A beast is called after its lair, and a person is not.
        private static string Task(WorldQuestRecord work) => (work.TargetNpcName.EndsWith(work.TargetSettlementName, StringComparison.Ordinal) ? $"The {work.TargetNpcName} is a danger to everybody who comes near"
            : $"{work.TargetNpcName} is a danger to everybody in {work.TargetSettlementName}") + ". Put an end to it.";

        private static string Days(int days) => days == 1 ? "a day" : days + " days";

        /// <summary>The player's yes, with all that it means.</summary>
        public static string Yes(WorldQuestRecord work) => $"I will hunt {work.TargetNpcName} for {work.RewardGold} gold.";

        /// <summary>What the player says when they come back.</summary>
        public static string Report(WorldQuestRecord work) => work.Proven ? $"It is done. {work.TargetNpcName} is dead." : "What was it that you wanted done?";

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
