using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Process;
using EmberCrpg.Domain.Worldgen;

namespace EmberCrpg.Simulation.Living
{
    /// <summary>What somebody of a trade can do and take. Every resident gets their body here, whoever puts them into the world.</summary>
    public static class ResidentBodies
    {
        public static ActorRole RoleOf(NpcRole role)
        {
            switch (role)
            {
                case NpcRole.Merchant: return ActorRole.Merchant;
                case NpcRole.Guard: return ActorRole.Guard;
                case NpcRole.Outlaw: return ActorRole.Enemy;
                default: return ActorRole.Talker;
            }
        }

        public static EmberStatBlock StatsOf(NpcRole role)
        {
            switch (role)
            {
                case NpcRole.Guard: return new EmberStatBlock(55, 45, 55, 30, 35, 35);
                case NpcRole.Merchant: return new EmberStatBlock(35, 40, 35, 45, 45, 60);
                case NpcRole.Scholar: return new EmberStatBlock(25, 35, 35, 70, 60, 45);
                case NpcRole.Outlaw: return new EmberStatBlock(45, 60, 40, 35, 55, 40);
                default: return new EmberStatBlock(35, 35, 40, 35, 40, 45);
            }
        }

        public static ActorVitals VitalsOf(NpcRole role)
        {
            var stats = StatsOf(role);
            return new ActorVitals(
                new VitalStat(20 + stats.End / 2, 20 + stats.End / 2),
                new VitalStat(20 + stats.Mig / 2, 20 + stats.Mig / 2),
                new VitalStat(10 + stats.Mnd / 2, 10 + stats.Mnd / 2));
        }

        /// <param name="hands">False for somebody who works for their own family and takes no jobs of the town.</param>
        /// <param name="at">Where they are now, at home when null.</param>
        public static ActorRecord Of(NpcSeedRecord person, GridPosition home, GridPosition day, bool hands = true, GridPosition? at = null)
        {
            var actor = new ActorRecord(
                Residents.BodyOf(person.Id),
                person.Name,
                RoleOf(person.Role),
                StatsOf(person.Role),
                VitalsOf(person.Role),
                at ?? home,
                // v0.3 rebalance for the 50-base hit curve: vs the fresh player (acc 18 / dodge 12)
                // an outlaw is hit ~48% (50+18-20) and lands ~68% (50+30-12) — dangerous, not a wall.
                // The old 55/55 pinned the player to the hit floor ("nadiren vuruyorum").
                accuracy: person.Role == NpcRole.Guard ? 45 : person.Role == NpcRole.Outlaw ? 30 : 35,
                dodge: person.Role == NpcRole.Outlaw ? 20 : 30,
                armor: person.Role == NpcRole.Guard ? 12 : 4,
                baseDamage: person.Role == NpcRole.Outlaw ? 10 : 4,
                topicIds: new[] { "rumors", "work", "trade" },
                home: home,
                dayAnchor: day);
            var job = hands ? NpcRoleJobMapper.ToJobKind(person.Role) : null;
            if (job.HasValue) actor.ApplyJobPreferences(new[] { new ActorJobPreference(job.Value, JobPriority.Active(1)) });
            return actor;
        }
    }
}
