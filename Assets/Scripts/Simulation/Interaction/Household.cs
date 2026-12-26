using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Living.Actions;
using EmberCrpg.Simulation.WorldDirector;

namespace EmberCrpg.Simulation.Interaction
{
    /// <summary>The people of a house: who they are, who is in, when they lock up and whom they let in.</summary>
    public static class Household
    {
        public const int ShopOpens = 6, ShopCloses = 20;
        /// <summary>After a knock somebody waits this many minutes behind the door.</summary>
        public const int AnswerMinutes = 10;

        // An upper floor belongs to the people of the house under it.
        private static bool IsIn(TownScene town, GridPosition cell, int house) => town.HouseOf(cell) is var at && at >= 0 && town.Plan.GroundOf(at) == town.Plan.GroundOf(house);

        /// <summary>Everybody alive whose bed stands there, in the order of their ids. The first one speaks for the house.</summary>
        public static List<ActorRecord> Of(WorldState world, TownScene town, int house)
        {
            var people = new List<ActorRecord>();
            if (house < 0) return people;
            foreach (var seed in world.NpcSeeds)
                if (seed != null && seed.Home.Equals(town.Town) && world.Actors.TryGet(Residents.BodyOf(seed.Id), out var person)
                    && person.IsAlive && IsIn(town, person.Home, house)) people.Add(person);
            people.Sort((a, b) => a.Id.Value.CompareTo(b.Id.Value));
            return people;
        }

        public static ActorRecord KeeperOf(WorldState world, TownScene town, int house) => house < 0 ? null : Of(world, town, house).FirstOrDefault();

        /// <summary>One of them who is in and up, or null. Then somebody may still be asleep there.</summary>
        public static ActorRecord Awake(WorldState world, TownScene town, int house, out bool asleep)
        {
            var home = Of(world, town, house).FindAll(person => IsIn(town, person.Position, house));
            var up = home.Find(person => person.ActionState.CurrentAction != ActorActionType.Sleep);
            asleep = up == null && home.Count > 0;
            return up;
        }

        /// <summary>By its record, and where nobody has touched it by the habits of the house: the inn never locks up, temple
        /// and shop do in the evening, people do at night and when all of them are out. An empty house stands open.</summary>
        public static bool IsLocked(WorldState world, TownScene town, int house, FixtureState door)
        {
            if (door != null && (door.Open || door.Damage != FixtureDamage.None)) return false;
            if (door?.Locked != null) return door.Locked.Value;
            if (town.Plan.UseOf(house) == HouseUse.Inn) return false;
            int hour = world.Time.Hour;
            if (town.Plan.IsPublic(house)) return hour < ShopOpens || hour >= ShopCloses;
            var people = Of(world, town, house);
            return people.Count > 0 && (SleepOperations.IsNightHour(hour) || !people.Exists(person => IsIn(town, person.Position, house)));
        }

        public static HousePermit PermitOf(WorldState world, ulong house, ActorId guest)
            => world.HousePermits.Find(permit => permit.House == house && permit.Guest.Equals(guest) && permit.UntilMinutes > world.Time.TotalMinutes);

        /// <summary>Nobody minds if this person walks in: one of the house, a guest of an open house, somebody who was asked
        /// in, or anybody where nobody lives.</summary>
        public static bool Welcomes(WorldState world, TownScene town, int house, ActorRecord visitor)
        {
            house = house < 0 ? house : town.Plan.GroundOf(house); // who may go in may go up
            if (house < 0 || PermitOf(world, town.KeyOf(house), visitor.Id) != null || IsIn(town, visitor.Home, house) && visitor.Role != ActorRole.Player) return true;
            if (town.Plan.IsPublic(house)) return town.Plan.UseOf(house) == HouseUse.Inn || world.Time.Hour >= ShopOpens && world.Time.Hour < ShopCloses;
            return Of(world, town, house).Count == 0;
        }

        public static bool KnowsVisitor(WorldState world, ActorId resident)
            => world.NpcMemory != null && world.NpcMemory.TryGet(resident, out var memory) && memory.HasDialogueSeen("met_player");

        /// <summary>What a house is called by somebody who knows this much of it: "the tavern", "Mira's house".</summary>
        public static string NameOf(WorldState world, TownScene town, int house)
        {
            switch (house < 0 ? HouseUse.Home : town.Plan.UseOf(town.Plan.GroundOf(house)))
            {
                case HouseUse.Inn: return "the tavern";
                case HouseUse.Temple: return "the temple";
                case HouseUse.Shop: return "the shop";
                case HouseUse.Market: return "the market house";
                case HouseUse.Granary: return "the granary";
                case HouseUse.Watch: return "the watch house";
                case HouseUse.Study: return "the study";
                case HouseUse.Harbour: return "the harbour store";
                case HouseUse.Ruin: return "the ruin";
            }
            var known = Of(world, town, house).Find(person => KnowsVisitor(world, person.Id));
            return known == null ? "a stranger's house" : known.Name + "'s house";
        }

        /// <summary>"the tavern door", "Mira's chest", "a stranger's window".</summary>
        public static string NameOf(WorldState world, TownScene town, int house, string thing)
        {
            string home = house < 0 ? null : NameOf(world, town, house);
            return home == null ? "the " + thing : home.EndsWith("'s house", StringComparison.Ordinal) ? home.Substring(0, home.Length - "house".Length) + thing : home + " " + thing;
        }
    }
}
