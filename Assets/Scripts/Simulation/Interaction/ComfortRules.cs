using System;
using System.Collections.Generic;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.WorldDirector;

namespace EmberCrpg.Simulation.Interaction
{
    /// <summary>Benches, beds and the well: what a town offers to somebody who is tired or thirsty.</summary>
    public static class ComfortRules
    {
        private const int MinutesForOneStamina = 2, MostStamina = 30, DrinkStamina = 8, DrinkEvery = 60;
        private const float ElbowRoom = 0.6f, CleanWater = 4f;

        public static IReadOnlyList<Deed> Deeds(DeedScene at, TownThing thing)
            => new[] { thing.Id.Kind == FixtureKind.Well ? Deed.Drink : thing.Id.Kind == FixtureKind.Bed ? Deed.Sleep : IsSeated(at, thing) ? Deed.Rise : Deed.Sit };

        /// <summary>Sitting is over with the scene it was in.</summary>
        public static void StandUp(WorldState world)
        {
            for (int i = world.Fixtures.Rows.Count - 1; i >= 0; i--)
                if (world.Fixtures.Rows[i].Id.Kind == FixtureKind.Seat) world.Fixtures.Forget(world.Fixtures.Rows[i].Id);
        }

        private static bool IsSeated(DeedScene at, TownThing seat) => at.StateOf(seat) is { Open: true } state && state.ChangedBy.Equals(at.Actor.Id);

        public static DeedVerdict Judge(DeedScene at, TownThing thing, DeedCommand wish)
        {
            if (wish.Verb == Deed.Look) return DeedVerdict.Fine;
            if (thing.Id.Kind == FixtureKind.Well && wish.Verb == Deed.Drink)
            {
                var last = at.StateOf(thing);
                if (IsFouled(at, thing)) return DeedVerdict.Refuse("fouled", "Something dead lies by the well. You would rather go thirsty.");
                return last != null && last.ChangedBy.Equals(at.Actor.Id) && at.World.Time.TotalMinutes - last.ChangedAt < DrinkEvery ? DeedVerdict.Refuse("not_thirsty", "You are not thirsty.") : DeedVerdict.Fine;
            }
            if (thing.Id.Kind == FixtureKind.Seat && wish.Verb == Deed.Sit)
            {
                if (IsSeated(at, thing)) return DeedVerdict.Refuse("seated", "You are sitting on it.");
                return IsTaken(at, thing) ? DeedVerdict.Refuse("occupied", "Somebody sits there.") : DeedVerdict.Fine;
            }
            if (thing.Id.Kind == FixtureKind.Seat && wish.Verb == Deed.Rise) return IsSeated(at, thing) ? DeedVerdict.Fine : DeedVerdict.Refuse("standing", "You are on your feet.");
            if (thing.Id.Kind == FixtureKind.Bed && wish.Verb == Deed.Sleep) return JudgeBed(at, thing);
            return DeedVerdict.Refuse("unknown", "It is not for that.");
        }

        // The inn gives a bed for coin. All other beds belong to somebody.
        private static DeedVerdict JudgeBed(DeedScene at, TownThing bed)
        {
            if (at.Town.Plan.UseOf(at.Town.Plan.GroundOf(bed.House)) != HouseUse.Inn)
                return DeedVerdict.Refuse("not_yours", Household.KeeperOf(at.World, at.Town, bed.House) == null ? "The straw is wet and full of mice. The inn has a dry bed." : "That is somebody's bed. The inn has one for a guest.");
            foreach (var person in at.World.Actors.Records)
                if (!TownThings.IsGuestBed(bed) && person.IsAlive && person.ActionState.CurrentAction == ActorActionType.Sleep && at.Town.HouseOf(person.Position) == bed.House && IsAt(at, person, bed, 1.7f))
                    return DeedVerdict.Refuse("occupied", "Somebody lies in it.");
            return DeedVerdict.Warn($"A bed for eight hours costs {Living.HouseServices.BedPrice} gold.");
        }

        private static bool IsTaken(DeedScene at, TownThing seat)
        {
            if (at.StateOf(seat) is { Open: true }) return true;
            foreach (var person in at.World.Actors.Records)
                if (person.IsAlive && person.Role != ActorRole.Player && IsAt(at, person, seat, ElbowRoom)) return true;
            return false;
        }

        private static bool IsFouled(DeedScene at, TownThing well)
        {
            foreach (var person in at.World.Actors.Records)
                if (!person.IsAlive && IsAt(at, person, well, CleanWater)) return true;
            return false;
        }

        private static bool IsAt(DeedScene at, ActorRecord person, TownThing thing, float near)
        {
            float x = person.Position.X - at.Town.Centre.X - thing.X, z = person.Position.Y - at.Town.Centre.Y - thing.Z;
            return x * x + z * z < near * near;
        }

        public static DeedResult Do(DeedScene at, TownThing thing, DeedCommand wish)
        {
            switch (wish.Verb)
            {
                case Deed.Look: return new DeedResult(true, "ok", thing.Id.Kind == FixtureKind.Well ? "The well of the town. The water smells clean." : thing.Id.Kind == FixtureKind.Bed ? "A bed." : "A bench by the long table.");
                case Deed.Sit:
                    DeedRules.Change(at, thing).Open = true;
                    return new DeedResult(true, "ok", "You sit down.");
                case Deed.Rise:
                    long sat = at.World.Time.TotalMinutes - at.StateOf(thing).ChangedAt;
                    at.World.Fixtures.Forget(thing.Id);
                    int rested = PackConsumable.Refresh(at.Actor, (int)Math.Min(MostStamina, sat / MinutesForOneStamina));
                    return new DeedResult(true, "ok", rested > 0 ? $"You get up. +{rested} stamina." : "You get up.");
                case Deed.Drink:
                    DeedRules.Change(at, thing);
                    int refreshed = PackConsumable.Refresh(at.Actor, DrinkStamina, drink: true);
                    return new DeedResult(true, "ok", refreshed > 0 ? $"The water is cold and good. +{refreshed} stamina." : "The water is cold and good.");
                default: return new DeedResult(true, "ok", "You lie down."); // the night itself is sold by the inn, see DomainSimulationAdapter.Services
            }
        }
    }
}
