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
                bool atHome = keeper.Position.ChebyshevDistanceTo(keeper.Home) <= AtHomeCells;
                if (!atHome) continue;
                bool isUp = keeper.ActionState.CurrentAction != ActorActionType.Sleep;

                if (state.Damage != FixtureDamage.None && now.TotalMinutes - state.ChangedAt >= MendDays * GameTime.MinutesPerDay)
                {
                    state.Damage = FixtureDamage.None;
                    state.Mended++;
                    Leave(state, now, keeper);
                }
                // Whoever goes to bed locks up first. A chest is closed by whoever finds it open.
                bool night = SleepOperations.IsNightHour(now.Hour);
                if ((night || state.Id.Kind == FixtureKind.Chest && isUp) && (state.Open || state.Locked == false) && !IsWithGuest(world, state, now)) Leave(state, now, keeper);
                if (state.Missing != null && isUp)
                {
                    PropertyCrimeRules.Miss(world, keeper, state.Id.HouseKey, state.Missing.ToLowerInvariant(), now);
                    state.Missing = null;
                }
                if (!state.Open && state.Locked == null && state.Damage == FixtureDamage.None && state.Mended == 0 && state.Contents == null
                    && now.TotalMinutes - state.KnockedAt > Household.AnswerMinutes) world.Fixtures.Forget(state.Id);
            }
        }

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
