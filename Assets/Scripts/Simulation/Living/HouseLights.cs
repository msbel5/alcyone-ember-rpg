using System.Collections.Generic;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.WorldDirector;

namespace EmberCrpg.Simulation.Living
{
    /// <summary>A light burns where somebody is up. The last one to lie down puts it out.</summary>
    public static class HouseLights
    {
        /// <summary>The houses of this town with a light in them, by their number in the plan.</summary>
        public static HashSet<int> Lit(WorldState world, TownPlan plan, GridPosition centre, Domain.Worldgen.SettlementId town = default)
        {
            var lit = new HashSet<int>();
            if (world?.Actors == null || plan == null) return lit;
            float reach = plan.Layout.GroundRadius;
            foreach (var person in world.Actors.Records)
            {
                if (person == null || !person.IsAlive || person.Role == ActorRole.Player || person.Role == ActorRole.Enemy
                    || person.ActionState.CurrentAction == ActorActionType.Sleep) continue;
                int x = person.Position.X - centre.X, z = person.Position.Y - centre.Y;
                if (System.Math.Abs(x) > reach || System.Math.Abs(z) > reach) continue;
                int house = plan.HouseAt(x, z, person.Position.Floor);
                if (house >= 0) lit.Add(house);
            }
            if (!town.IsEmpty)
                foreach (var family in TownFolk.Of(world, plan, town).Values)
                    if (!world.Actors.Contains(Residents.BodyOf(family.Grown[0].Id)) && TownFolk.LampBurns(plan, family, world.Time)) lit.Add(family.House);
            return lit;
        }
    }
}
