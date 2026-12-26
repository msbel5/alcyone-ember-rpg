using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Rng;
using EmberCrpg.Simulation.Worldgen;
using EmberCrpg.Simulation.WorldDirector;

namespace EmberCrpg.Simulation.Living
{
    /// <summary>One household of a grown town. Its children are counted and spoken of, they have no body yet.</summary>
    public sealed class Family
    {
        public int House;
        public string Name;
        public int Children;
        /// <summary>They came with the last wave of settlers.</summary>
        public bool IsNew;
        public List<NpcSeedRecord> Grown = new List<NpcSeedRecord>();
        public int Size => Grown.Count + Children;
    }

    /// <summary>
    /// The families of a grown town. Everybody who is counted there has a house, a name and a trade from the beginning, and
    /// the same ones whenever somebody asks: all of it follows from the address. They become persons of the world when the
    /// party comes into their street. Whom the player has met stays one, the others are forgotten when the party has left.
    /// </summary>
    public static class TownFolk
    {
        /// <summary>Metres from the party within which a family is up and about.</summary>
        public const int Street = 30;
        private const ulong Marker = 1UL << 44;
        private const ulong LastGenerated = 1_000_000UL; // ids above it were given to somebody while the game ran

        private sealed class Census
        {
            public Dictionary<int, Family> Founding, Now;
            public int Moves = -1;
        }

        private static readonly ConditionalWeakTable<TownPlan, Census> Known = new ConditionalWeakTable<TownPlan, Census>();
        private static readonly Dictionary<int, Family> Nobody = new Dictionary<int, Family>();

        public static bool IsFolk(NpcId id) => id.Value >= Marker && id.Value < Marker << 1;
        public static bool IsFolk(ActorId id) => Residents.IsGenerated(id) && IsFolk(Residents.PersonOf(id));

        /// <summary>The families of this town by the number of their house. The named people of the town have houses of their own.</summary>
        public static IReadOnlyDictionary<int, Family> Of(WorldState world, TownPlan plan, SettlementId town)
        {
            if (plan?.Layout.Grown == null || world?.NpcSeeds == null || plan.Kind == SettlementKind.Dungeon) return Nobody;
            var census = Counted(world, plan, town);
            if (census.Moves == world.FamilyMoves.Count) return census.Now;
            var now = new Dictionary<int, Family>(census.Founding);
            foreach (var move in world.FamilyMoves)
            {
                if (move.From == town.Value) now.Remove(HouseAt(plan, move.FromHouse));
                if (move.To != town.Value || HouseAt(plan, move.ToHouse) is var house && house < 0) continue;
                var origin = TownPlan.Of(world.Overland, new SettlementId(move.From));
                if (origin == null || !Counted(world, origin, new SettlementId(move.From)).Founding.TryGetValue(HouseAt(origin, move.FromHouse), out var family)) continue;
                now[house] = new Family { House = house, Name = family.Name, Children = family.Children, IsNew = true,
                    Grown = family.Grown.Select(person => new NpcSeedRecord(person.Id, town, person.Faction, person.Name, person.BirthYear, person.Role)).ToList() };
            }
            census.Now = now;
            census.Moves = world.FamilyMoves.Count;
            return now;
        }

        private static Census Counted(WorldState world, TownPlan plan, SettlementId town) => Known.GetValue(plan, _ => new Census { Founding = MoveIn(world, plan, town) });

        private static int HouseAt(TownPlan plan, int address)
        {
            for (int i = 0; i < plan.Buildings.Count; i++) if (plan.Buildings[i].Address == address) return i;
            return -1;
        }

        /// <summary>Whether the party is or was among them: somebody of its families is a person now.</summary>
        public static bool IsAwake(WorldState world, SettlementId town) => world.NpcSeeds.Any(seed => seed != null && seed.Home.Equals(town) && IsFolk(seed.Id));

        private static Dictionary<int, Family> MoveIn(WorldState world, TownPlan plan, SettlementId town)
        {
            var facts = plan.Layout.Grown.Facts;
            var named = world.NpcSeeds.Where(seed => seed != null && seed.Home.Equals(town) && seed.Id.Value < LastGenerated).ToList();
            var places = new Dictionary<ulong, (GridPosition Home, GridPosition Day)>();
            TownHousing.Settle(plan, default, named, places);
            var taken = new HashSet<int>(places.Values.Select(place => plan.HouseAt(place.Home.X, place.Home.Y, place.Home.Floor)));
            var homes = plan.Homes().Where(house => plan.FoundedAs(house) == HouseUse.Home && !taken.Contains(house)).OrderBy(house => plan.Buildings[house].Address).ToList();
            var families = new Dictionary<int, Family>();
            int people = facts.People - facts.Named;
            if (homes.Count == 0 || people <= 0) return families;
            var sizes = homes.Select((_, i) => people / homes.Count + (i < people % homes.Count ? 1 : 0)).ToArray();
            var power = facts.Lord != 0UL ? new FactionId(facts.Lord) : named.Count > 0 ? named[0].Faction : new FactionId(1UL);
            for (int i = 0; i < homes.Count; i++)
            {
                uint address = (uint)plan.Buildings[homes[i]].Address;
                var dice = new XorShiftRng(unchecked(address * 2654435761u ^ plan.Seed) | 1u);
                int give = dice.NextInt(3); // no two houses in a row are equally full, and the town still adds up
                if (i + 1 < homes.Count && i % 2 == 0 && sizes[i] - give >= 1 && sizes[i + 1] + give <= 8) (sizes[i], sizes[i + 1]) = (sizes[i] - give, sizes[i + 1] + give);
                if (sizes[i] > 0) families[homes[i]] = Household(plan, town, power, homes[i], address, sizes[i], dice);
            }
            return families;
        }

        private static Family Household(TownPlan plan, SettlementId town, FactionId power, int house, uint address, int size, XorShiftRng dice)
        {
            var grown = plan.Layout.Grown;
            var family = new Family { House = house, Name = SyllableNameForge.Forge(dice, 2), IsNew = grown.Newcomers.Contains(house) };
            int adults = Math.Min(plan.Berths(house).Count, size <= 1 ? 1 : size <= 3 ? 2 : 2 + (dice.NextInt(100) < 20 + size * 8 ? 1 : 0)), age = 22 + dice.NextInt(30);
            for (int member = 0; member < adults; member++)
            {
                int years = member < 2 ? age + dice.NextInt(6) : age > 38 ? age - 20 : age + 24; // a grown child, or a parent of theirs
                family.Grown.Add(new NpcSeedRecord(new NpcId(Marker | town.Value << 28 | (ulong)address << 4 | (uint)member), town, power,
                    SyllableNameForge.Forge(dice, 2) + " " + family.Name, grown.Facts.Now - years, TradeOf(plan, family.IsNew, dice)));
            }
            family.Children = size - adults;
            return family;
        }

        // Nobody here offers what the named people of the town live by.
        private static NpcRole TradeOf(TownPlan plan, bool isNew, XorShiftRng dice)
        {
            int roll = dice.NextInt(100), farmers = plan.Kind == SettlementKind.City ? 14 : plan.Kind == SettlementKind.Town ? 30 : 70;
            return roll < farmers ? NpcRole.Farmer : roll < 92 - (isNew ? 12 : 0) ? NpcRole.Artisan : roll < 97 ? NpcRole.Beggar : roll < 99 ? NpcRole.Bard : NpcRole.Rogue;
        }

        /// <summary>The families of the street step into the world. Whoever was there before, alive or dead, stays as they are.</summary>
        /// <returns>How many did.</returns>
        public static int Wake(WorldState world, TownPlan plan, SettlementId town, GridPosition centre, GridPosition at)
        {
            int woken = 0;
            foreach (var family in Of(world, plan, town).Values)
            {
                var house = plan.Buildings[family.House];
                if (Math.Abs(centre.X + house.OriginX - at.X) > Street || Math.Abs(centre.Y + house.OriginZ - at.Y) > Street
                    || world.Actors.Contains(Residents.BodyOf(family.Grown[0].Id))) continue;
                var beds = plan.Berths(family.House);
                for (int i = 0; i < family.Grown.Count; i++)
                {
                    var person = family.Grown[i];
                    if (world.Actors.Contains(Residents.BodyOf(person.Id))) continue;
                    var bed = i < beds.Count ? beds[i].Beside : plan.Room(family.House)[i % plan.Room(family.House).Count];
                    var day = DayPlace(plan, family, i, person);
                    var home = centre.Translate(bed.X, bed.Y);
                    var out_ = centre.Translate(day.X, day.Y);
                    world.NpcSeeds.Add(person);
                    world.Actors.Add(ResidentBodies.Of(person, home, out_, hands: false, at: ScheduleSystem.IsWorkHour(world.Time) ? out_ : home));
                    woken++;
                }
            }
            return woken;
        }

        // By day a part of them is about the house, a part in the streets and on the square, and the farmers are out by the fields.
        private static GridPosition DayPlace(TownPlan plan, Family family, int member, NpcSeedRecord person)
        {
            var dice = new XorShiftRng(unchecked((uint)(person.Id.Value ^ person.Id.Value >> 13) * 2654435761u) | 1u);
            var lanes = plan.Layout.Grown.Lanes;
            int roll = dice.NextInt(100);
            if (member >= 2 || roll < 22) return plan.Doorstep(family.House);
            if (roll < 45) return plan.Room(family.House)[0];
            if (person.Role == NpcRole.Farmer && roll < 80)
            {
                var field = plan.FieldCorner;
                int along = dice.NextInt(TownPlan.FieldSide * TownPlan.PlotStep + 4) - 2, side = dice.NextInt(4);
                const int far = (TownPlan.FieldSide - 1) * TownPlan.PlotStep + 2;
                return plan.Free(side == 0 ? field.Translate(along, -2) : side == 1 ? field.Translate(along, far) : side == 2 ? field.Translate(-2, along) : field.Translate(far, along));
            }
            var lane = lanes[roll < 75 ? plan.Layout.Grown.LaneOf[family.House] : dice.NextInt(lanes.Count)];
            var (x, z) = lane.At(Math.Min(lane.Length, dice.NextInt(1 + (int)Math.Min(lane.Length, plan.Layout.GroundRadius))));
            return plan.Free(new GridPosition((int)Math.Round(x), (int)Math.Round(z)));
        }

        /// <summary>They eat what they have at home, three times a day and when they are hungry. FamilyStores has counted it for
        /// the whole town that day, so nothing is taken away here. Where it has run out there is no supper.</summary>
        public static void Supper(WorldState world, GameTime now)
        {
            foreach (var actor in world.Actors.Records)
                if (actor != null && actor.IsAlive && actor.Needs.Hunger.Value >= NeedConsumptionSystem.HungerEatThreshold && IsFolk(actor.Id) && !FamilyStores.IsBare(world, actor.Id)
                    && actor.ActionState.CurrentAction != ActorActionType.Sleep) Actions.FoodOperations.Feed(actor);
        }

        /// <summary>Those of other towns whom the player never met go back to being a number of their town.</summary>
        public static int Forget(WorldState world, SettlementId here)
        {
            var gone = world.NpcSeeds.Where(seed => seed != null && IsFolk(seed.Id) && !seed.Home.Equals(here) && !IsRemembered(world, Residents.BodyOf(seed.Id))).ToList();
            foreach (var person in gone)
            {
                var id = Residents.BodyOf(person.Id);
                if (world.Reservations != null && world.Reservations.TryGetByActor(id.Value, out var row)) world.Reservations.Release(row.Id);
                world.NpcMemory.Forget(id);
                world.Actors.Remove(id);
            }
            if (gone.Count > 0)
            {
                var ids = new HashSet<ulong>(gone.Select(person => person.Id.Value));
                world.NpcSeeds.RemoveAll(seed => seed != null && ids.Contains(seed.Id.Value));
            }
            return gone.Count;
        }

        // Met, wronged, hurt, travelling along, or hunted: such a person is never drawn anew.
        private static bool IsRemembered(WorldState world, ActorId id)
        {
            if (!world.Actors.TryGet(id, out var body)) return false;
            if (!body.IsAlive || body.Vitals.Health.Current < body.Vitals.Health.Max || CompanionService.IsCompanion(world, id)) return true;
            var player = world.Actors.TryFirstByRole(ActorRole.Player, out var one) && one != null ? one.Id : default;
            if (world.NpcMemory.TryGet(id, out var memory) && (memory.DialogueSeen.Count > 0 || memory.Transactions.Count > 0
                || memory.Remembers(Domain.Memory.ActorMemory.PlayerCrime) || memory.Events.Any(seen => seen.ActorSeen.Equals(player)))) return true;
            return world.HousePermits.Exists(permit => permit.GivenBy.Equals(id)) || world.Fixtures.Rows.Any(row => row.Keeper.Equals(id) || row.ChangedBy.Equals(id))
                || world.GuardPursuits.Any(row => row.TargetId == id.Value) || world.HuntTargets.Any(row => row.TargetId == id.Value);
        }

        /// <summary>Not everybody shuts the door behind them in the same minute.</summary>
        public static bool SetsOut(ActorId id, GameTime now) => now.TotalMinutes % 60L >= (long)(id.Value * 37UL % 53UL);

        /// <summary>Families too far off to be persons light their lamps by the clock, each at its own minute.</summary>
        public static bool LampBurns(TownPlan plan, Family family, GameTime now)
        {
            int minute = (int)(now.TotalMinutes % GameTime.MinutesPerDay), own = plan.Buildings[family.House].Address * 7 % 70;
            return minute >= 17 * 60 + 20 + own && minute < 21 * 60 + 40 + own || minute >= 5 * 60 + own / 2 && minute < 7 * 60;
        }
    }
}
