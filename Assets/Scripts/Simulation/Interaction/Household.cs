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

        /// <summary>Everybody alive whose bed stands there, in the order of their ids. The first one speaks for the house.</summary>
        public static List<ActorRecord> Of(WorldState world, TownScene town, int house)
        {
            var people = new List<ActorRecord>();
            foreach (var seed in world.NpcSeeds)
                if (seed != null && seed.Home.Equals(town.Town) && world.Actors.TryGet(Residents.BodyOf(seed.Id), out var person)
                    && person.IsAlive && town.HouseOf(person.Home) == house) people.Add(person);
            people.Sort((a, b) => a.Id.Value.CompareTo(b.Id.Value));
            return people;
        }

        public static ActorRecord KeeperOf(WorldState world, TownScene town, int house) => house < 0 ? null : Of(world, town, house).FirstOrDefault();

        /// <summary>One of them who is in and up, or null. Then somebody may still be asleep there.</summary>
        public static ActorRecord Awake(WorldState world, TownScene town, int house, out bool asleep)
        {
            var home = Of(world, town, house).FindAll(person => town.HouseOf(person.Position) == house);
            var up = home.Find(person => person.ActionState.CurrentAction != ActorActionType.Sleep);
            asleep = up == null && home.Count > 0;
            return up;
        }

        /// <summary>Tavern, temple and shop are there for everybody.</summary>
        public static bool IsPublic(int house) => house >= 0 && house < TownPlan.Services;

        /// <summary>By its record, and where nobody has touched it by the habits of the house: the inn never locks up, temple
        /// and shop do in the evening, people do at night and when all of them are out. An empty house stands open.</summary>
        public static bool IsLocked(WorldState world, TownScene town, int house, FixtureState door)
        {
            if (door != null && (door.Open || door.Damage != FixtureDamage.None)) return false;
            if (door?.Locked != null) return door.Locked.Value;
            if (house == TownPlan.Tavern) return false;
            int hour = world.Time.Hour;
            if (IsPublic(house)) return hour < ShopOpens || hour >= ShopCloses;
            var people = Of(world, town, house);
            return people.Count > 0 && (SleepOperations.IsNightHour(hour) || !people.Exists(person => town.HouseOf(person.Position) == house));
        }

        public static HousePermit PermitOf(WorldState world, ulong house, ActorId guest)
            => world.HousePermits.Find(permit => permit.House == house && permit.Guest.Equals(guest) && permit.UntilMinutes > world.Time.TotalMinutes);

        /// <summary>Nobody minds if this person walks in: one of the house, a guest of an open house, somebody who was asked
        /// in, or anybody where nobody lives.</summary>
        public static bool Welcomes(WorldState world, TownScene town, int house, ActorRecord visitor)
        {
            if (house < 0 || PermitOf(world, town.KeyOf(house), visitor.Id) != null || town.HouseOf(visitor.Home) == house && visitor.Role != ActorRole.Player) return true;
            if (IsPublic(house)) return house == TownPlan.Tavern || world.Time.Hour >= ShopOpens && world.Time.Hour < ShopCloses;
            return Of(world, town, house).Count == 0;
        }

        public static bool KnowsVisitor(WorldState world, ActorId resident)
            => world.NpcMemory != null && world.NpcMemory.TryGet(resident, out var memory) && memory.HasDialogueSeen("met_player");

        /// <summary>What a house is called by somebody who knows this much of it: "the tavern", "Mira's house".</summary>
        public static string NameOf(WorldState world, TownScene town, int house)
        {
            switch (house)
            {
                case TownPlan.Tavern: return "the tavern";
                case TownPlan.Temple: return "the temple";
                case TownPlan.Shop: return "the shop";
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
