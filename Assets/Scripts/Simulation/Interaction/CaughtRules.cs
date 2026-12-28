using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Living;

namespace EmberCrpg.Simulation.Interaction
{
    /// <summary>
    /// Nobody has to see it done. Whoever finds a stranger in the house that was broken into knows who did it, also hours later,
    /// and so does whoever was got up by the noise and sees somebody stand by what was broken. They go by what is there to be seen:
    /// the trace, the noise and the one who stands beside it.
    /// </summary>
    public static class CaughtRules
    {
        private const int FreshMinutes = 15, BesideIt = 3;

        /// <summary>Once a minute, while the player is there. Seen or fined when that is news to somebody, otherwise no crime.</summary>
        public static CrimeOutcome FindOut(DeedScene at)
        {
            var world = at.World;
            var traces = world.Fixtures.Rows.Where(row => row.Trace != null && row.Id.Town == at.Town.Town.Value && row.Trace.By.Equals(at.Actor.Id) && world.Time.TotalMinutes - row.Trace.At < GameTime.MinutesPerDay).ToList();
            if (traces.Count == 0 || world.NpcMemory == null) return CrimeOutcome.NoCrime;
            ulong intruded = at.House < 0 || Household.Welcomes(world, at.Town, at.House, at.Actor) ? 0UL : at.Town.KeyOf(at.Town.Plan.GroundOf(at.House));
            var worst = CrimeOutcome.NoCrime;
            foreach (var row in traces)
            {
                bool inside = intruded != 0UL && row.Id.HouseKey == intruded && row.Trace.Matter.StartsWith("breakin/", System.StringComparison.Ordinal);
                if (!inside && (world.Time.TotalMinutes - row.Trace.At >= FreshMinutes || !TownThings.TryFind(at.Town, row.Id, out var thing) || at.Cell.On(0).ChebyshevDistanceTo(at.Town.CellAt(thing.X, thing.Z)) > BesideIt)) continue;
                var gaps = inside ? null : TownThings.Near(at).Where(near => near.Id.Kind == FixtureKind.Window && at.StateOf(near)?.Damage == FixtureDamage.Broken)
                    .Select(window => WindowRules.Behind(at, window)).ToList();
                bool Sees(ActorRecord person) => (at.Present == null || at.Present(person))
                    && (PlayerCrimeRules.Sees(world, person, at.Cell) || gaps != null && gaps.Exists(gap => PlayerCrimeRules.Sees(world, person, gap)))
                    && (inside || world.NpcMemory.TryGet(person.Id, out var ears) && ears.Events.Any(noise => noise.EventType == PropertyCrimeRules.Heard
                        && noise.ItemTemplateId == PropertyCrimeRules.HeardOf(row.Trace.Matter)));
                var outcome = PropertyCrimeRules.Witnessed(world, at.Actor.Id, Sees, at.Cell, row.Trace.Deed, row.Trace.Matter, row.Trace.Fine, world.Time, face: inside);
                if (outcome >= CrimeOutcome.Seen && outcome > worst) worst = outcome;
            }
            return worst;
        }
    }
}
