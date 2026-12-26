using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.World;
using EmberCrpg.Simulation.WorldDirector;

namespace EmberCrpg.Simulation.Living
{
    /// <summary>
    /// What the families of the towns eat. Once a day it comes in from their fields and with the wagons of their town, and once
    /// a day it is eaten, whether anybody sees them or not: nobody who has a body eats it a second time. Where it has run out
    /// they go hungry, take what the store of the town can spare, and in the end a family nails up its door and moves to a town
    /// that has a house and bread for it.
    /// </summary>
    public static class FamilyStores
    {
        private const int StoreDays = 90, BeginDays = 45, OwnFields = 80, LeaveAfter = 5, EnoughForGuests = 20;
        private const int TownKeeps = 40, SacksADay = 12, DaysInASack = 4; // of the store in the middle of the town, from which the others eat
        private static readonly int[] Yield = { 75, 150, 170, 35 }; // of what the fields must bring in, from spring to winter

        public static Larder Of(WorldState world, ulong town) => world.Larders.Find(larder => larder.Town == town);

        /// <summary>Everybody in the houses of its families, with those who came later and without those who left.</summary>
        public static int Mouths(WorldState world, TownFacts facts)
        {
            int people = Math.Max(0, facts.People - facts.Named);
            foreach (var move in world.FamilyMoves)
                if (move.From == facts.Town.Value) people -= move.People;
                else if (move.To == facts.Town.Value) people += move.People;
            return Math.Max(0, people);
        }

        /// <summary>Whether this person of a family finds nothing at home and has to eat what the town has.</summary>
        public static bool IsBare(WorldState world, ActorId person)
            => world.Larders.Count > 0 && Residents.SeedOf(world, person) is { } seed && Of(world, seed.Home.Value) is { Food: 0, HungryDays: > 0 };

        public static void Day(WorldState world, GameTime now)
        {
            if (world.TownFacts.Count == 0) return;
            long day = now.TotalMinutes / GameTime.MinutesPerDay;
            int season = (int)(day % GameTime.DaysPerYear * 4 / GameTime.DaysPerYear);
            var lines = Lines(world);
            foreach (var facts in world.TownFacts)
            {
                int mouths = Mouths(world, facts);
                var larder = Of(world, facts.Town.Value);
                if (mouths == 0 && larder == null) continue;
                if (larder == null)
                {
                    int begins = mouths * BeginDays * Math.Max(20, Math.Min(150, facts.Provision)) / 100;
                    world.Larders.Add(larder = new Larder { Town = facts.Town.Value, Began = begins, Food = begins, Day = day - 1 });
                }
                if (larder.Day >= day) continue;
                larder.Day = day;

                lines.TryGetValue(facts.Town.Value, out var line);
                int grown = Math.Max(0, Math.Min(mouths * StoreDays - larder.Food, mouths * (line.All == 0 ? 100 : OwnFields) * Yield[season] / 10000));
                int bought = line.All == 0 ? 0 : mouths * (100 - OwnFields) * line.Run / (100 * line.All);
                if (larder.Food + grown + bought < mouths * 3 && world.FindStockpile(Residents.SiteOf(facts.Town)) is { } pile)
                    bought += DaysInASack * pile.Remove("wheat", Math.Min(SacksADay, Math.Max(0, pile.Get("wheat") - TownKeeps)));
                larder.Grown += grown;
                larder.Bought += bought;
                larder.Food += grown + bought;
                int eaten = Math.Min(larder.Food, mouths);
                larder.Eaten += eaten;
                larder.Food -= eaten;
                int spoiled = larder.Food / 1000;
                larder.Spoiled += spoiled;
                larder.Food -= spoiled;
                larder.HungryDays = eaten < mouths ? larder.HungryDays + 1 : 0;
                if (larder.HungryDays > 0 && larder.HungryDays % LeaveAfter == 0) SetOut(world, facts, day, now);
            }
        }

        // For each town: how many lines it was founded with, and on how many of them a wagon runs.
        private static Dictionary<ulong, (int All, int Run)> Lines(WorldState world)
        {
            var driven = new HashSet<ulong>(world.Caravans.Where(wagon => wagon != null).Select(wagon => wagon.RouteId.Value & ~1UL));
            var lines = new Dictionary<ulong, (int All, int Run)>();
            foreach (var route in world.TradeRoutes)
            {
                if (route == null || route.Id.Value < TownTrade.FirstLine || !Residents.TryTownOf(route.OriginSiteId, out var town)) continue;
                lines.TryGetValue(town.Value, out var known);
                lines[town.Value] = (known.All + 1, known.Run + (driven.Contains(route.Id.Value & ~1UL) ? 1 : 0));
            }
            return lines;
        }

        // One family that has not just come, and none the party has among it: whoever is seen in the street does not vanish from it.
        private static void SetOut(WorldState world, TownFacts from, long day, GameTime now)
        {
            if (world.Overland == null || !world.Overland.TryGetSettlement(from.Town, out var here)) return;
            var plan = TownPlan.Of(world.Overland, from.Town);
            var families = TownFolk.Of(world, plan, from.Town).Values.Where(family => family.Grown.All(person => !world.Actors.Contains(Residents.BodyOf(person.Id)))
                && !world.FamilyMoves.Any(move => move.To == from.Town.Value && move.ToHouse == plan.Buildings[family.House].Address)).ToList();
            if (families.Count == 0) return;
            var family = families[(int)((day * 7 + (long)from.Town.Value) % families.Count)];
            foreach (var (facts, _) in world.TownFacts.Where(facts => !facts.Town.Equals(from.Town) && world.Overland.TryGetSettlement(facts.Town, out var _))
                .Select(facts => (facts, Far: Far(world.Overland, here, facts.Town))).OrderBy(row => row.Far).ThenBy(row => row.facts.Town.Value).Take(12))
            {
                int mouths = Mouths(world, facts);
                if (mouths == 0 || Of(world, facts.Town.Value) is not { } larder || larder.Food < (mouths + family.Size) * EnoughForGuests) continue;
                var there = TownPlan.Of(world.Overland, facts.Town);
                int house = FreeHouse(there);
                if (house < 0 || TownFolk.IsAwake(world, facts.Town)) continue;
                var move = new FamilyMove { From = from.Town.Value, FromHouse = plan.Buildings[family.House].Address, To = facts.Town.Value, ToHouse = there.Buildings[house].Address, People = family.Size, Day = day };
                world.FamilyMoves.Add(move);
                MoveIn(world, move);
                world.Events?.Append(new WorldEvent(now, WorldEventKind.ChronicleEvent, default, Residents.SiteOf(from.Town), $"{Left}{family.Name}|{NameOf(world, facts.Town)}"));
                world.Events?.Append(new WorldEvent(now, WorldEventKind.ChronicleEvent, default, Residents.SiteOf(facts.Town), $"{Came}{family.Name}|{here.Name}"));
                return;
            }
        }

        public const string Left = "family_left:", Came = "family_came:";

        /// <summary>What people say about it, or null when it is about something else.</summary>
        public static string Told(string reason)
        {
            bool left = reason.StartsWith(Left, StringComparison.Ordinal);
            if (!left && !reason.StartsWith(Came, StringComparison.Ordinal)) return null;
            var words = reason.Substring(Left.Length).Split('|');
            return left ? $"The {words[0]} family had nothing left to eat. They nailed up their door and went to {words[1]}." : $"A family has come from {words[1]}, the {words[0]}s. They live in the house that stood empty.";
        }

        private static string NameOf(WorldState world, SettlementId town) => world.Overland.TryGetSettlement(town, out var place) ? place.Name : "another town";

        private static int Far(OverlandMap map, OverlandSettlement from, SettlementId to)
        {
            if (!map.TryGetSettlement(to, out var there)) return int.MaxValue;
            int across = Math.Abs(from.TilePosition.X - there.TilePosition.X);
            return Math.Max(Math.Min(across, map.Width - across), Math.Abs(from.TilePosition.Y - there.TilePosition.Y));
        }

        private static int FreeHouse(TownPlan plan)
        {
            for (int i = 0; i < plan.Buildings.Count; i++) if (plan.UseOf(i) == HouseUse.Empty && plan.FoundedAs(i) == HouseUse.Empty && plan.Berths(i).Count > 0) return i;
            return -1;
        }

        /// <summary>The houses of everybody who has moved, as they are used now. For a world that was just loaded.</summary>
        public static void MoveIn(WorldState world)
        {
            foreach (var move in world.FamilyMoves) MoveIn(world, move);
        }

        private static void MoveIn(WorldState world, FamilyMove move)
        {
            void Use(ulong town, int address, HouseUse use)
            {
                var plan = TownPlan.Of(world.Overland, new SettlementId(town));
                for (int i = 0; plan != null && i < plan.Buildings.Count; i++) if (plan.Buildings[i].Address == address) plan.UseNowAs(i, use);
            }
            Use(move.From, move.FromHouse, HouseUse.Empty);
            Use(move.To, move.ToHouse, HouseUse.Home);
        }
    }
}
