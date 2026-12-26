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
    /// temple, merchant and smith in the workshop, everybody else two to a house. A home is the cell beside one's own
    /// bed or mat, so nobody shares either.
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
            int watch = 0, field = 0, others = 0;
            IReadOnlyList<Berth> BedsOf(int house) => plan.Berths(plan.UpperOf(house) is var upper && upper >= 0 ? upper : house); // over their work, up the stair
            bool HasBed(int house, int most) => beds[house] < Math.Min(most, BedsOf(house).Count);
            int NextHome()
            {
                for (int most = PerHouse; most <= PerHouse * 3; most += PerHouse)
                    foreach (int house in homes)
                        if (HasBed(house, most)) return house;
                return homes[0]; // shortcut: more people than beds, they lie on the bare floor; build more houses when a town grows that big.
            }
            foreach (var person in people)
            {
                bool outcast = person.Role == NpcRole.Outlaw || person.Role == NpcRole.Bandit;
                int work = WorkplaceOf(plan, person.Role, beds);
                bool staff = work >= 0 && work < beds.Length && HasBed(work, PerHouse);
                int house = staff ? work : NextHome();
                var room = rooms[house] ?? (rooms[house] = plan.Room(house));

                GridPosition home, day;
                if (outcast) home = plan.OpenGround(Around(others, 32), 1); // nobody shares a roof with them
                else home = beds[house] < BedsOf(house).Count ? BedsOf(house)[beds[house]].Beside : room[beds[house] % room.Count];

                bool outside = person.Role == NpcRole.Guard || person.Role == NpcRole.Knight || person.Role == NpcRole.Farmer; // they live over their work and do it out of doors
                if (staff && !outside) day = room[beds[house] % room.Count];
                else if (person.Role == NpcRole.Guard || person.Role == NpcRole.Knight) day = Post(plan, watch++);
                else if (person.Role == NpcRole.Farmer) day = plan.Free(plan.FieldCorner.Translate(1 + 3 * (field++ % TownPlan.FieldSide), -2));
                else if (others++ % 3 == 2 && !outcast) day = plan.Doorstep(house);
                else day = plan.Free(Around(others, 5 + others % 7));

                if (!outcast) beds[house]++;
                places[person.Id.Value] = (centre.Plus(home), centre.Plus(day));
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
            var beds = SpareBeds(world, town, 1);
            bed = beds.Count > 0 ? beds[0] : default;
            return beds.Count > 0;
        }

        /// <summary>The same for several who come together, each in what the one before left free. May be fewer than asked for.</summary>
        public static List<GridPosition> SpareBeds(WorldState world, SettlementId town, int people)
        {
            var beds = new List<GridPosition>();
            if (world?.Overland == null || !world.Overland.TryGetSettlement(town, out _)
                || !NeedConsumptionSystem.TryGetSiteCentre(world, Residents.SiteOf(town), out var centre)) return beds;
            var plan = TownPlan.Of(world.Overland, town);
            var taken = new HashSet<GridPosition>();
            foreach (var actor in world.Actors.Records)
                if (actor != null && actor.IsAlive) taken.Add(actor.Home);
            var families = TownFolk.Of(world, plan, town); // their house is full, also while nobody sees them
            var homes = plan.Homes().FindAll(house => !families.ContainsKey(house));
            for (GridPosition bed = default; beds.Count < people && SpareBed(plan, centre, taken, homes, ref bed); taken.Add(bed)) beds.Add(bed);
            return beds;
        }

        private static bool SpareBed(TownPlan plan, GridPosition centre, HashSet<GridPosition> taken, IEnumerable<int> houses, ref GridPosition bed)
        {
            int fewest = int.MaxValue;
            foreach (int house in houses)
            {
                int sleepers = 0;
                GridPosition? free = null;
                foreach (var berth in plan.Berths(house))
                {
                    var home = centre.Plus(berth.Beside);
                    if (taken.Contains(home)) sleepers++; else free ??= home;
                }
                if (!free.HasValue || sleepers >= fewest) continue;
                fewest = sleepers;
                bed = free.Value;
                if (sleepers == 0) break;
            }
            return fewest != int.MaxValue;
        }

        /// <summary>Older saves gave people a cell of a house and no bed. Whoever has none of their own gets one, under the
        /// same roof if it has one to spare, and whoever slept then lies in it now.</summary>
        public static void GiveEverybodyABed(WorldState world, TownPlan plan, SettlementId town)
        {
            if (plan == null || plan.Buildings.Count == 0 || !NeedConsumptionSystem.TryGetSiteCentre(world, Residents.SiteOf(town), out var centre)) return;
            var taken = new HashSet<GridPosition>();
            var without = new List<ActorRecord>();
            foreach (var person in world.NpcSeeds)
            {
                if (person == null || !person.Home.Equals(town) || person.Role == NpcRole.Outlaw || person.Role == NpcRole.Bandit || World.WagonDrivers.IsDriver(person.Id)
                    || !world.Actors.TryGet(Residents.BodyOf(person.Id), out var actor) || !actor.IsAlive) continue;
                var day = actor.DayAnchor.Translate(-centre.X, -centre.Y);
                if (plan.IsWall(day.X, day.Y)) // a wall takes a little more room than it did
                {
                    var free = plan.Free(day);
                    actor.Rehome(actor.Home, centre.Translate(free.X, free.Y));
                }
                if (plan.BerthBeside(actor.Home.Translate(-centre.X, -centre.Y)) == null || !taken.Add(actor.Home)) without.Add(actor);
            }
            foreach (var actor in without)
            {
                var old = actor.Home;
                int house = plan.HouseAt(old.X - centre.X, old.Y - centre.Y, old.Floor);
                if (!(house >= 0 && SpareBed(plan, centre, taken, new[] { house }, ref old)) && !SpareBed(plan, centre, taken, plan.Homes(), ref old)) continue;
                taken.Add(old);
                actor.Rehome(old, actor.DayAnchor);
                if (actor.ActionState.CurrentAction != ActorActionType.Sleep) continue;
                actor.MoveTo(old);
                if (world.Reservations == null || !world.Reservations.TryGetByActor(actor.Id.Value, out var row)) continue;
                row.ItemTag = Actions.SleepOperations.BedKey(old);
                world.Reservations.RebuildIndexes();
            }
        }

        /// <summary>Nobody asks the watch, a lord or an outlaw to till a field, and an inn needs its keeper.</summary>
        public static bool HasTimeForATrade(NpcRole role)
            => role != NpcRole.Innkeeper && role != NpcRole.Priest && role != NpcRole.Healer && role != NpcRole.Merchant && role != NpcRole.Blacksmith && role != NpcRole.Guard && role != NpcRole.Knight && role != NpcRole.Noble
                && role != NpcRole.Outlaw && role != NpcRole.Bandit;

        // The house of their trade, by its number, or -1. Of two merchants the second has the market house to himself.
        private static int WorkplaceOf(TownPlan plan, NpcRole role, int[] beds)
        {
            switch (role)
            {
                case NpcRole.Innkeeper: return plan.Tavern;
                case NpcRole.Priest:
                case NpcRole.Healer: return plan.Temple;
                case NpcRole.Merchant:
                    int shop = plan.Shop, market = plan.First(HouseUse.Market);
                    return market >= 0 && (shop < 0 || beds[shop] > 0) && beds[market] == 0 ? market : shop;
                case NpcRole.Blacksmith: return plan.Shop;
                case NpcRole.Guard:
                case NpcRole.Knight: return plan.First(HouseUse.Watch);
                case NpcRole.Sage:
                case NpcRole.Scholar:
                case NpcRole.Mage: return plan.First(HouseUse.Study);
                case NpcRole.Farmer: return plan.First(HouseUse.Farm);
                default: return -1;
            }
        }

        // The golden angle spreads any number of people evenly round the square.
        private static GridPosition Around(int index, int distance)
            => new GridPosition((int)Math.Round(Math.Cos(index * 2.4) * distance), (int)Math.Round(Math.Sin(index * 2.4) * distance));
    }
}
