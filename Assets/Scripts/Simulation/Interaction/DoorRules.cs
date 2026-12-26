using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.WorldDirector;

namespace EmberCrpg.Simulation.Interaction
{
    /// <summary>The front door of a house: knocking, asking to come in, and the ways in without being asked.</summary>
    internal static class DoorRules
    {
        private const string KeyTag = "house_key/";
        private const int ForcedDoorIsHeard = 14, PickIsHeard = 2, GuestMinutes = 180;

        /// <summary>The key to a house is an item of its own, and it opens the door and the chests of that house.</summary>
        public static string KeyTo(ulong house) => KeyTag + house;

        public static bool HasKey(DeedScene at, int house) => at.World.PlayerInventory?.Contains(KeyTo(at.Town.KeyOf(house))) == true;

        public static bool HasSomeKey(DeedScene at) => at.World.PlayerInventory?.Items.Any(item => item.TemplateId.StartsWith(KeyTag)) == true;

        /// <summary>What locks are picked with, or null.</summary>
        public static InventoryItem PicksOf(DeedScene at)
            => at.World.PlayerInventory?.Items.FirstOrDefault(item => item.TemplateId == "lockpick_set" || item.TemplateId == "lockpick" || item.TemplateId == "thieves_tools");

        public static IReadOnlyList<Deed> Deeds(DeedScene at, TownThing door)
        {
            var state = at.StateOf(door);
            if (state?.Open == true) return new[] { Deed.Shut };
            bool locked = Household.IsLocked(at.World, at.Town, door.House, state);
            if (at.House == door.House) return new[] { Deed.Open };
            if (Household.Welcomes(at.World, at.Town, door.House, at.Actor) && !locked) return new[] { Deed.Open, Deed.Knock };
            var first = !at.Town.Plan.IsPublic(door.House) && Answers(at, door, state) != null ? Deed.AskIn : Deed.Knock;
            var ways = new List<Deed> { first, first == Deed.Knock ? Deed.AskIn : Deed.Knock };
            ways.AddRange(locked ? new[] { Deed.Unlock, Deed.Pick, Deed.Force } : new[] { Deed.Open });
            return ways;
        }

        // Whoever came to the door after the last knock and still stands behind it.
        private static Domain.Actors.ActorRecord Answers(DeedScene at, TownThing door, FixtureState state)
            => state != null && state.KnockedAt > 0 && at.World.Time.TotalMinutes - state.KnockedAt <= Household.AnswerMinutes
                ? Household.Awake(at.World, at.Town, door.House, out _) : null;

        public static DeedVerdict Judge(DeedScene at, TownThing door, DeedCommand wish)
        {
            var state = at.StateOf(door);
            bool open = state?.Open == true, inside = at.House == door.House;
            bool locked = Household.IsLocked(at.World, at.Town, door.House, state);
            string whose = Household.NameOf(at.World, at.Town, door.House);
            switch (wish.Verb)
            {
                case Deed.Look: return DeedVerdict.Fine;
                case Deed.Shut:
                    if (!open) return DeedVerdict.Refuse("shut", "It is shut.");
                    return InTheWay(at, door) ? DeedVerdict.Refuse("in_the_way", "Step out of the doorway first.") : DeedVerdict.Fine;
                case Deed.Open:
                    if (open) return DeedVerdict.Refuse("open", "It is open.");
                    if (locked && !inside) return DeedVerdict.Refuse("locked", "It is locked.");
                    return DeedVerdict.Fine; // from inside one draws the bolt
                case Deed.Knock:
                    if (open) return DeedVerdict.Refuse("open", "It stands open.");
                    return inside ? DeedVerdict.Refuse("inside", "You are inside.") : DeedVerdict.Fine;
                case Deed.AskIn: return JudgeAskIn(at, door, state);
            }
            if (open) return DeedVerdict.Refuse("open", "It is open.");
            if (!locked) return DeedVerdict.Refuse("unlocked", "It is not locked.");
            string warning = Household.Welcomes(at.World, at.Town, door.House, at.Actor) || Household.KeeperOf(at.World, at.Town, door.House) == null ? null
                : $"Nobody let you into {whose}. Going in like this is a crime if anybody sees you.";
            switch (wish.Verb)
            {
                case Deed.Unlock:
                    if (HasKey(at, door.House)) return warning == null ? DeedVerdict.Fine : DeedVerdict.Warn(warning);
                    return HasSomeKey(at) ? DeedVerdict.Refuse("wrong_key", "None of your keys fits this lock.") : DeedVerdict.Refuse("no_key", "You have no key.");
                case Deed.Pick:
                    if (PicksOf(at) == null) return DeedVerdict.Refuse("no_tool", "You have nothing to pick a lock with.");
                    return DeedVerdict.Dice(DeedRules.Odds(at, "sleight_of_hand", "AGI", at.Actor.Stats.Agi), warning);
                case Deed.Force:
                    return DeedVerdict.Dice(DeedRules.Odds(at, "athletics", "MIG", at.Actor.Stats.Mig), warning == null ? null : warning + " It will be loud.");
                default: return DeedVerdict.Refuse("unknown", "A door is not for that.");
            }
        }

        private static DeedVerdict JudgeAskIn(DeedScene at, TownThing door, FixtureState state)
        {
            if (at.Town.Plan.IsPublic(door.House))
                return Household.IsLocked(at.World, at.Town, door.House, state) ? DeedVerdict.Refuse("closed", "They open again in the morning.") : DeedVerdict.Refuse("public", "Everybody may go in there.");
            if (Household.PermitOf(at.World, at.Town.KeyOf(door.House), at.Actor.Id) != null) return DeedVerdict.Refuse("allowed", "You may go in.");
            var host = Answers(at, door, state);
            if (host == null) return DeedVerdict.Refuse("nobody", "Nobody has come to the door. Knock first.");
            if (PlayerCrimeRules.Holds(at.World, host.Id)) return DeedVerdict.Refuse("grudge", $"{host.Name} knows what you did and keeps the door shut.");
            if (at.World.PlayerBountyGold > 0) return DeedVerdict.Refuse("wanted", "They will not let in somebody the watch is looking for.");
            if (at.World.Time.Hour >= Household.ShopCloses || at.World.Time.Hour < Household.ShopOpens) return DeedVerdict.Refuse("late", "“It is late. Come back in the morning.”");
            if (Household.KnowsVisitor(at.World, host.Id)) return DeedVerdict.Fine; // no dice where somebody would say yes anyway
            int standing = System.Math.Max(-15, System.Math.Min(15, at.World.PlayerReputation * 3));
            return DeedVerdict.Dice(DeedRules.Odds(at, "persuasion", "PRE", at.Actor.Stats.Pre, standing));
        }

        // The leaf swings into the room, and nobody shuts it on themselves or on somebody else.
        private static bool InTheWay(DeedScene at, TownThing door)
        {
            var house = at.Town.Plan.Buildings[door.House];
            bool Blocks(float x, float z)
            {
                HouseShape.Measure(house, x - house.OriginX, z - house.OriginZ, out float depth, out float side, out float halfDepth, out _);
                return System.Math.Abs(side) < TownPlan.DoorWidth / 2f && System.Math.Abs(depth - halfDepth) < 0.45f;
            }
            return Blocks(at.X, at.Z);
        }

        public static DeedResult Do(DeedScene at, TownThing door, DeedCommand wish, bool success)
        {
            string whose = Household.NameOf(at.World, at.Town, door.House);
            bool welcome = Household.Welcomes(at.World, at.Town, door.House, at.Actor);
            switch (wish.Verb)
            {
                case Deed.Look:
                    return new DeedResult(true, "ok", $"The door of {whose}. " + (at.StateOf(door)?.Damage == FixtureDamage.LockBroken ? "Its lock is broken."
                        : at.StateOf(door)?.Open == true ? "It stands open." : "It is shut."));
                case Deed.Shut:
                    DeedRules.Change(at, door).Open = false;
                    if (at.World.MainQuest?.Round is { } round && round.Door == door.Id.Value) round.ShutIt = true;
                    return new DeedResult(true, "ok", "You shut the door.");
                case Deed.Open:
                {
                    var state = DeedRules.Change(at, door);
                    if (Household.IsLocked(at.World, at.Town, door.House, state)) state.Locked = false;
                    state.Open = true;
                    return new DeedResult(true, "ok", "You open the door.");
                }
                case Deed.Knock: return Knock(at, door, whose);
                case Deed.AskIn: return AskIn(at, door, success);
                case Deed.Unlock:
                    DeedRules.Change(at, door).Locked = false;
                    return new DeedResult(true, "ok", "The key turns.", welcome ? CrimeOutcome.NoCrime
                        : DeedRules.Commit(at, door, PropertyCrime.BreakIn, $"let themselves into {whose}", PropertyCrimeRules.BreakInFine));
                case Deed.Pick:
                {
                    if (success) DeedRules.Change(at, door).Locked = false;
                    return new DeedResult(true, "ok", success ? "The lock gives way with a click." : "The lock holds.", welcome ? CrimeOutcome.NoCrime
                        : DeedRules.Commit(at, door, PropertyCrime.BreakIn, $"pick the lock of {whose}", PropertyCrimeRules.BreakInFine, $"metal scratching at the door of {whose}", PickIsHeard));
                }
                default:
                {
                    if (success)
                    {
                        var state = DeedRules.Change(at, door);
                        state.Open = true;
                        state.Damage = FixtureDamage.LockBroken;
                    }
                    return new DeedResult(true, "ok", success ? "The lock breaks out of the wood and the door flies open." : "The door shakes and holds.", welcome ? CrimeOutcome.NoCrime
                        : DeedRules.Commit(at, door, PropertyCrime.BreakIn, $"break into {whose}", PropertyCrimeRules.BreakInFine, $"somebody breaking the door of {whose}", ForcedDoorIsHeard));
                }
            }
        }

        private static DeedResult Knock(DeedScene at, TownThing door, string whose)
        {
            var host = Household.Awake(at.World, at.Town, door.House, out bool asleep);
            if (host == null && !(asleep && at.Town.Plan.UseOf(door.House) == HouseUse.Inn))
                return new DeedResult(true, "no_answer", asleep ? "You knock. Nothing stirs inside." : "You knock. Nobody answers.");
            var state = at.World.Fixtures.Touch(door.Id); // a knock changes nothing about the door itself
            state.KnockedAt = at.World.Time.TotalMinutes;
            if (host == null) return new DeedResult(true, "answered", "You knock. “It is open, come in out of the dark,” somebody calls.");
            string name = Household.KnowsVisitor(at.World, host.Id) ? host.Name : "somebody";
            if (!at.Town.Plan.IsPublic(door.House)) return new DeedResult(true, "answered", $"You knock. Steps, then the voice of {name}: “Who is it?”");
            return new DeedResult(true, "answered", Household.IsLocked(at.World, at.Town, door.House, state) ? $"You knock. “We are closed,” {name} calls. “Come back at six.”" : $"You knock. “It is open,” {name} calls.");
        }

        private static DeedResult AskIn(DeedScene at, TownThing door, bool success)
        {
            var host = Household.Awake(at.World, at.Town, door.House, out _);
            if (!success) return new DeedResult(true, "refused", "“I do not know you. Good day.” The steps go away.");
            var now = at.World.Time;
            long evening = now.TotalMinutes + (Household.ShopCloses - now.Hour) * GameTime.MinutesPerHour - now.Minute;
            bool friend = Household.KnowsVisitor(at.World, host.Id);
            at.World.HousePermits.RemoveAll(old => old.UntilMinutes <= now.TotalMinutes);
            at.World.HousePermits.Add(new HousePermit
            {
                House = at.Town.KeyOf(door.House), Guest = at.Actor.Id, GivenBy = host.Id,
                UntilMinutes = System.Math.Min(now.TotalMinutes + GuestMinutes, evening), Gifts = friend ? 1 : 0,
            });
            var state = DeedRules.Change(at, door);
            state.Locked = false;
            state.Open = true;
            return new DeedResult(true, "ok", friend ? $"{host.Name} opens. “Come in, and help yourself to something to eat.”" : "The door opens. “Come in, then. Touch nothing.”");
        }
    }
}
