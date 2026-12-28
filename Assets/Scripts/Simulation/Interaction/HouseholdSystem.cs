using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Living.Actions;

namespace EmberCrpg.Simulation.Interaction
{
    /// <summary>
    /// What the people of a house do about it, once an hour: shut and lock up for the night, close what was left open,
    /// find out that something is gone, and mend what is broken. Only touched things have a record, so a world in which
    /// nobody has touched anything costs nothing here.
    /// </summary>
    public static class HouseholdSystem
    {
        public const int MendDays = 3;
        private const int AtHomeCells = 6;

        public static void Tick(WorldState world, GameTime now)
        {
            if (world?.Fixtures == null || world.Fixtures.Rows.Count == 0) return;
            world.HousePermits.RemoveAll(permit => permit.UntilMinutes <= now.TotalMinutes);
            foreach (var state in world.Fixtures.Rows.ToList())
            {
                if (state.Keeper.IsEmpty || !world.Actors.TryGet(state.Keeper, out var keeper) || !keeper.IsAlive) continue;
                bool atHome = keeper.Position.On(0).ChebyshevDistanceTo(keeper.Home.On(0)) <= AtHomeCells; // on either floor
                if (!atHome) continue;
                bool isUp = keeper.ActionState.CurrentAction != ActorActionType.Sleep;

                if (state.Damage != FixtureDamage.None && now.TotalMinutes - state.ChangedAt >= MendDays * GameTime.MinutesPerDay && Mends(world, state, now))
                {
                    state.Damage = FixtureDamage.None;
                    state.Mended++;
                    Leave(state, now, keeper);
                }
                // Whoever goes to bed locks up first. A chest is closed by whoever finds it open.
                bool night = SleepOperations.IsNightHour(now.Hour);
                if ((night || state.Id.Kind == FixtureKind.Chest && isUp) && (state.Open || state.Locked == false) && !IsWithGuest(world, state, now)) Leave(state, now, keeper);
                if (state.Trace != null && state.Trace.FoundAt == 0L && isUp) PropertyCrimeRules.FindTrace(world, keeper, state, now);
                if (state.Trace is { FoundAt: > 0L } old && state.Damage == FixtureDamage.None && now.TotalMinutes - old.At >= GameTime.MinutesPerDay) state.Trace = null; // mended and a day old, it tells nobody anything
                if (state.Missing != null && isUp)
                {
                    PropertyCrimeRules.Miss(world, keeper, state.Id.HouseKey, state.Missing.ToLowerInvariant(), now);
                    state.Missing = null;
                }
                if (!state.Open && state.Locked == null && state.Damage == FixtureDamage.None && state.Mended == 0 && state.Contents == null && state.Trace == null
                    && now.TotalMinutes - state.KnockedAt > Household.AnswerMinutes) world.Fixtures.Forget(state.Id);
            }
        }

        // Wood from the store of the town, and iron as well for a lock. Whoever has learned it does it in three days, and a house
        // that has to do it alone takes twice as long. Without the wood it stays as it is.
        private static bool Mends(WorldState world, FixtureState state, GameTime now)
        {
            var town = new Domain.Worldgen.SettlementId(state.Id.Town);
            if (world.FindStockpile(Residents.SiteOf(town)) is not { } pile) return false;
            bool lockToo = state.Damage == FixtureDamage.LockBroken;
            string iron = pile.Get("iron_ingot") > 0 ? "iron_ingot" : "iron_ore";
            if (pile.Get(Timber) < 1 || lockToo && pile.Get(iron) < 1) return false;
            bool craft = world.NpcSeeds.Any(seed => seed != null && seed.Home.Equals(town) && (seed.Role == Domain.Worldgen.NpcRole.Artisan || seed.Role == Domain.Worldgen.NpcRole.Blacksmith)
                && world.Actors.TryGet(Residents.BodyOf(seed.Id), out var hand) && hand.IsAlive);
            if (!craft && now.TotalMinutes - state.ChangedAt < 2 * MendDays * GameTime.MinutesPerDay) return false;
            pile.Remove(Timber, 1);
            if (lockToo) pile.Remove(iron, 1);
            return true;
        }

        private const string Timber = "fuel";

        // As the house itself keeps it.
        private static void Leave(FixtureState state, GameTime now, ActorRecord keeper)
        {
            state.Open = false;
            state.Locked = null;
            state.ChangedAt = now.TotalMinutes;
            state.ChangedBy = keeper.Id;
        }

        private static bool IsWithGuest(WorldState world, FixtureState state, GameTime now)
            => world.HousePermits.Exists(permit => permit.House == state.Id.HouseKey && permit.UntilMinutes > now.TotalMinutes);
    }
}
