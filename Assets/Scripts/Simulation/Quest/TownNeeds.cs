using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.Quest;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Overland;
using EmberCrpg.Simulation.World;

namespace EmberCrpg.Simulation.Quest
{
    /// <summary>
    /// What the people of a town need somebody else for. Nothing here is thought up: the store is short by count, the wound is in the
    /// body of whoever has it, the goat stands somewhere, and the outlaw is alive. Each need belongs to one person, who gives the work.
    /// </summary>
    public static class TownNeeds
    {
        /// <summary>No errand is farther than this. The main story has no such bound.</summary>
        public const int FarthestDays = 7;
        private const int MostGrain = 24, UsualPriceOfGrain = 2;

        /// <summary>What this person would have done for them now, without its price. Null when they need nothing that anybody could do.</summary>
        public static WorldQuestRecord Of(WorldState world, NpcSeedRecord who, out string trouble)
        {
            trouble = null;
            return Wound(world, who) ?? Stray(world, who) ?? Store(world, who, ref trouble) ?? (PaidWork.GivesWork(who.Role) ? Hunt(world, who) : null);
        }

        /// <summary>Who in this town needs a hand, as a neighbour tells it who has nothing to do themselves. Null when nobody does.</summary>
        public static string Rumour(WorldState world, NpcSeedRecord teller)
        {
            foreach (var other in world.NpcSeeds)
            {
                if (other == null || !other.Home.Equals(teller.Home) || other.Id.Equals(teller.Id) || !IsAlive(world, other.Id) || PaidWork.With(world, other.Id) != null) continue;
                string what = IsHurt(world, other.Id) ? "is hurt, and nobody has seen to it" : MissedBy(world, other) != null ? "is missing a goat" : IsShortOfGrain(world, other) ? "cannot fill the store of the town" : null;
                if (what != null) return $"I have nothing for you. But {other.Name} {what}. Ask there.";
            }
            return null;
        }

        /// <summary>Whether this person has a need of their own, looked at quickly. Whether anybody could help is another question.</summary>
        public static bool IsInNeed(WorldState world, NpcSeedRecord who) => IsHurt(world, who.Id) || MissedBy(world, who) != null || IsShortOfGrain(world, who);

        public static bool IsAlive(WorldState world, NpcId person) => world.Actors.TryGet(Residents.BodyOf(person), out var body) && body.IsAlive;

        // ----- a wound

        /// <summary>Below two thirds of their health, and no foe.</summary>
        public static bool IsHurt(WorldState world, NpcId person) => world.Actors.TryGet(Residents.BodyOf(person), out var body) && body.IsAlive && body.Role != ActorRole.Enemy
            && body.Vitals.Health.Current * 3 < body.Vitals.Health.Max * 2;

        private static WorldQuestRecord Wound(WorldState world, NpcSeedRecord who) => !IsHurt(world, who.Id) ? null : Here(world, who, new WorldQuestRecord
            { Template = WorldQuestTemplate.Care, TargetNpcId = who.Id, TargetNpcName = who.Name, Title = "See to " + who.Name });

        // ----- a goat

        private static AmbientCritter MissedBy(WorldState world, NpcSeedRecord who)
            => who.Role != NpcRole.Farmer ? null : world.Critters.Find(goat => Strays.IsMissed(goat, world.Time) && !goat.Led && Strays.OwnerOf(world, goat)?.Id.Equals(who.Id) == true
                && !world.WorldContracts.Exists(work => work.State == WorkState.Open && work.AnimalId == goat.Id));

        private static WorldQuestRecord Stray(WorldState world, NpcSeedRecord who) => MissedBy(world, who) is not { } goat ? null : Here(world, who, new WorldQuestRecord
            { Template = WorldQuestTemplate.Stray, AnimalId = goat.Id, Hint = Strays.Whereabouts(goat), Title = "Bring home a goat of " + who.Name });

        private static WorldQuestRecord Here(WorldState world, NpcSeedRecord who, WorldQuestRecord work) => SetTheWay(world, work, who.Home, who.Home) ? work : null;

        // ----- the store of the town

        private static bool IsShortOfGrain(WorldState world, NpcSeedRecord who) => TownStore.KeeperOf(world, who.Home)?.Id.Equals(who.Id) == true && TownStore.Lacks(world, who.Home) > 0;

        // Enough for a good sack. Whoever has it with them is not sent anywhere. Else the nearest town that can spare it is named.
        private static WorldQuestRecord Store(WorldState world, NpcSeedRecord who, ref string trouble)
        {
            if (!IsShortOfGrain(world, who)) return null;
            int lacks = Math.Min(MostGrain, TownStore.Lacks(world, who.Home));
            var work = new WorldQuestRecord { Template = WorldQuestTemplate.Stores, Quantity = lacks, Title = $"Bring {lacks} measures of wheat to {who.Name}",
                // At cost: what the market of this town asks, and that is never less than where there is plenty.
                Goods = lacks * Math.Min(UsualPriceOfGrain * 2, Math.Max(UsualPriceOfGrain, world.Prices?.GetPrice(Residents.SiteOf(who.Home), TownStore.Grain) ?? 0)) };
            if (GrainOfTheParty(world) >= lacks) return Here(world, who, work);
            foreach (var place in Near(world, who.Home).OrderBy(row => row.Value).ThenBy(row => row.Key).Select(row => new SettlementId(row.Key)))
                if (!place.Equals(who.Home) && TownStore.Spares(world, place) >= lacks && SetTheWay(world, work, who.Home, place)) return work;
            trouble = "We have bread for a day or two and no more, and nobody within a week of here has any to spare.";
            return null;
        }

        /// <summary>Measures of grain in the pack that are the player's own.</summary>
        public static int GrainOfTheParty(WorldState world) => world.PlayerInventory.Items.Where(IsOwnGrain).Sum(item => item.Quantity);

        private static bool IsOwnGrain(Domain.Inventory.InventoryItem item) => item.TemplateId == TownStore.Grain && item.Owner.IsEmpty;

        /// <summary>From the pack into the store, all of it or nothing.</summary>
        public static bool HandOver(WorldState world, SettlementId town, int measures)
        {
            if (GrainOfTheParty(world) < measures) return false;
            int left = measures;
            foreach (var sack in world.PlayerInventory.Items.Where(IsOwnGrain).ToList())
            {
                int part = Math.Min(left, sack.Quantity);
                if (part > 0) world.PlayerInventory.TryRemove(sack.Id, part);
                left -= part;
            }
            var pile = Living.Actions.FarmOperations.FindOrCreatePile(world, Residents.SiteOf(town));
            pile.Add(TownStore.Grain, measures);
            return true;
        }

        // ----- somebody who is a danger

        // One of the nearest that somebody could reach within a week. Who that is changes with the day and with who is asked.
        private static WorldQuestRecord Hunt(WorldState world, NpcSeedRecord giver)
        {
            var near = Near(world, giver.Home);
            var marks = world.NpcSeeds.Where(seed => seed != null && seed.Role == NpcRole.Outlaw && !DelveDwellers.IsWarden(seed.Id) && near.ContainsKey(seed.Home.Value) && IsAlive(world, seed.Id)
                && !world.WorldContracts.Exists(work => work.State == WorkState.Open && work.Template == WorldQuestTemplate.Kill && work.TargetNpcId.Equals(seed.Id)))
                .OrderBy(seed => near[seed.Home.Value]).ThenBy(seed => seed.Id.Value).Take(3).ToList();
            if (marks.Count == 0) return null;
            var mark = marks[(int)(((ulong)PaidWork.Today(world) * 31UL + giver.Id.Value) % (ulong)marks.Count)];
            int health = world.Actors.Get(Residents.BodyOf(mark.Id)).Vitals.Health.Max;
            var work = new WorldQuestRecord { Template = WorldQuestTemplate.Kill, TargetNpcId = mark.Id, TargetNpcName = mark.Name, Title = "Hunt " + mark.Name, Danger = health <= 20 ? 1 : health <= 45 ? 2 : 3 };
            return SetTheWay(world, work, giver.Home, mark.Home) ? work : null;
        }

        // ----- the way

        // Towns within a week of this one, with the minutes it takes.
        private static Dictionary<ulong, int> Near(WorldState world, SettlementId from)
        {
            var near = new Dictionary<ulong, int>();
            if (world.Overland != null && world.Overland.TryGetSettlement(from, out var here))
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
            var going = roads.Plan(SpotOf(here), to, world.Time.TotalMinutes, party);
            if (!going.Found || going.Days > FarthestDays) return false;
            var back = roads.Plan(SpotOf(there), from, world.Time.TotalMinutes + going.Minutes, party);
            if (!back.Found) return false;
            (work.Days, work.Fares) = (going.Days + back.Days, going.Fare + back.Fare);
            return true;
        }

        private static WorldSpot SpotOf(OverlandSettlement place) => new WorldSpot(place.TilePosition.X, place.TilePosition.Y);
    }
}
