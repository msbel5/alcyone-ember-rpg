using System;
using System.Collections.Generic;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.WorldDirector;

namespace EmberCrpg.Simulation.Living
{
    /// <summary>
    /// Who sleeps and who works where. People live behind real doors: the innkeeper at the inn, the clergy in the
    /// temple, merchant and smith in the workshop, everybody else two to a house.
    /// </summary>
    public static class TownHousing
    {
        private const int PerHouse = 2;

        // Corners of the watch's round: a quarter turn apart, so two guards never share one.
        private static readonly (int X, int Z)[] Posts = { (9, 7), (-9, -7), (-7, 9), (7, -9), (11, 2), (-11, -2), (-2, 11), (2, -11) };

        /// <summary>Bed and daytime place by the id of the generated person, for everybody of one town at once.</summary>
        public static void Settle(TownPlan plan, GridPosition centre, IEnumerable<NpcSeedRecord> people,
            IDictionary<ulong, (GridPosition Home, GridPosition Day)> places)
        {
            if (plan == null || plan.Buildings.Count == 0) return;
            var rooms = new List<GridPosition>[plan.Buildings.Count];
            var beds = new int[plan.Buildings.Count];
            var homes = plan.Homes();
            int housed = 0, watch = 0, field = 0, others = 0;
            foreach (var person in people)
            {
                bool outcast = person.Role == NpcRole.Outlaw || person.Role == NpcRole.Bandit;
                int work = WorkplaceOf(person.Role);
                bool staff = work >= 0 && work < beds.Length && beds[work] < PerHouse;
                int house = staff ? work : homes[housed / PerHouse % homes.Count];
                if (!staff && !outcast) housed++;
                var room = rooms[house] ?? (rooms[house] = plan.Room(house));

                GridPosition home, day;
                if (outcast) home = plan.OpenGround(Around(others, 32), 1); // nobody shares a roof with them
                else home = room[room.Count - 1 - beds[house] % room.Count];

                if (staff) day = room[beds[house] % room.Count];
                else if (person.Role == NpcRole.Guard || person.Role == NpcRole.Knight) day = Post(plan, watch++);
                else if (person.Role == NpcRole.Farmer) day = plan.Free(plan.FieldCorner.Translate(1 + 3 * (field++ % TownPlan.FieldSide), -2));
                else if (others++ % 3 == 2 && !outcast) day = plan.Doorstep(house);
                else day = plan.Free(Around(others, 5 + others % 7));

                if (!outcast) beds[house]++;
                places[person.Id.Value] = (centre.Translate(home.X, home.Y), centre.Translate(day.X, day.Y));
            }
        }

        public static GridPosition Post(TownPlan plan, int index)
        {
            var post = Posts[index % Posts.Length];
            return plan.Free(new GridPosition(post.X, post.Z));
        }

        /// <summary>A bed for somebody who comes to live there later: the emptiest house, nearest the square first.</summary>
        public static bool SpareBed(WorldState world, SettlementId town, out GridPosition bed)
        {
            bed = default;
            if (world?.Overland == null || !world.Overland.TryGetSettlement(town, out var place)
                || !NeedConsumptionSystem.TryGetSiteCentre(world, Residents.SiteOf(town), out var centre)) return false;
            var plan = TownPlan.At(world.Overland, place.TilePosition);
            var taken = new HashSet<GridPosition>();
            foreach (var actor in world.Actors.Records)
                if (actor != null && actor.IsAlive) taken.Add(actor.Home);
            int fewest = int.MaxValue;
            foreach (int house in plan.Homes())
            {
                int sleepers = 0;
                GridPosition? free = null;
                foreach (var cell in plan.Room(house)) // ends at the wall, where the beds stand
                {
                    var home = centre.Translate(cell.X, cell.Y);
                    if (taken.Contains(home)) sleepers++; else free = home;
                }
                if (!free.HasValue || sleepers >= fewest) continue;
                fewest = sleepers;
                bed = free.Value;
            }
            return fewest != int.MaxValue;
        }

        /// <summary>Nobody asks the watch, a lord or an outlaw to till a field, and an inn needs its keeper.</summary>
        public static bool HasTimeForATrade(NpcRole role)
            => WorkplaceOf(role) < 0 && role != NpcRole.Guard && role != NpcRole.Knight && role != NpcRole.Noble
                && role != NpcRole.Outlaw && role != NpcRole.Bandit;

        private static int WorkplaceOf(NpcRole role)
        {
            switch (role)
            {
                case NpcRole.Innkeeper: return TownPlan.Tavern;
                case NpcRole.Priest:
                case NpcRole.Healer: return TownPlan.Temple;
                case NpcRole.Merchant:
                case NpcRole.Blacksmith: return TownPlan.Shop;
                default: return -1;
            }
        }

        // The golden angle spreads any number of people evenly round the square.
        private static GridPosition Around(int index, int distance)
            => new GridPosition((int)Math.Round(Math.Cos(index * 2.4) * distance), (int)Math.Round(Math.Sin(index * 2.4) * distance));
    }
}
