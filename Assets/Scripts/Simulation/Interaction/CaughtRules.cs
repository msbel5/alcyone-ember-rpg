using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Living;

namespace EmberCrpg.Simulation.Interaction
{
    /// <summary>
    /// Nobody has to see it done. Whoever finds a stranger in the house that was broken into knows who did it, also hours later,
    /// and so does whoever was got up by the noise and sees somebody stand by what was broken.
    /// </summary>
    public static class CaughtRules
    {
        private const int FreshMinutes = 15, BesideIt = 3;

        /// <summary>Once a minute, while the player is there. Seen or fined when that is news to somebody, otherwise no crime.</summary>
        public static CrimeOutcome FindOut(DeedScene at)
        {
            var world = at.World;
            if (world.NpcMemory == null || !world.NpcMemory.TryGet(at.Actor.Id, out var own) || !own.Remembers(PropertyCrimeRules.Did)) return CrimeOutcome.NoCrime;
            string intruder = at.House < 0 || Household.Welcomes(world, at.Town, at.House, at.Actor) ? null : "breakin/" + at.Town.KeyOf(at.Town.Plan.GroundOf(at.House)) + "/";
            var worst = CrimeOutcome.NoCrime;
            foreach (var did in own.Events.Where(known => known.EventType == PropertyCrimeRules.Did).ToList())
            {
                long ago = world.Time.TotalMinutes - did.Timestamp.TotalMinutes;
                bool inside = intruder != null && ago < GameTime.MinutesPerDay && did.ItemTemplateId.StartsWith(intruder, System.StringComparison.Ordinal);
                if (!inside && (ago >= FreshMinutes || at.Cell.ChebyshevDistanceTo(did.Location) > BesideIt)) continue;
                var gaps = inside ? null : TownThings.Near(at).Where(thing => thing.Id.Kind == FixtureKind.Window && at.StateOf(thing)?.Damage == FixtureDamage.Broken)
                    .Select(window => WindowRules.Behind(at, window)).ToList();
                bool Sees(ActorRecord person) => (at.Present == null || at.Present(person))
                    && (PlayerCrimeRules.Sees(world, person, at.Cell) || gaps != null && gaps.Exists(gap => PlayerCrimeRules.Sees(world, person, gap)))
                    && (inside || world.NpcMemory.TryGet(person.Id, out var ears) && ears.Events.Any(noise => noise.EventType == PropertyCrimeRules.Heard
                        && noise.ItemTemplateId == PropertyCrimeRules.HeardOf(did.ItemTemplateId)));
                var outcome = PropertyCrimeRules.Witnessed(world, at.Actor.Id, Sees, at.Cell, did.SubjectId, did.ItemTemplateId, did.Amount, world.Time, face: inside);
                if (outcome >= CrimeOutcome.Seen && outcome > worst) worst = outcome;
            }
            return worst;
        }
    }
}
