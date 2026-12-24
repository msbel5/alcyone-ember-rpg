using EmberCrpg.Domain.World;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.Camera;
using EmberCrpg.Simulation.Interaction;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>Puts the body where the rules say it sits: down on the bench, and up again with the first step.</summary>
    internal static class RuntimeSeat
    {
        public static void Follow(DomainSimulationAdapter game, DeedCommand wish)
        {
            var body = Object.FindFirstObjectByType<EmberFirstPersonController>();
            if (body == null) return;
            if (wish.Verb == Deed.Rise) body.StandUp();
            else if (TownThings.TryFind(game.Town, wish.Target, out var seat))
                body.SitDown(new Vector3(seat.X, body.transform.position.y, seat.Z), () => game.Do(new DeedCommand(Deed.Rise, wish.Target)));
        }
    }
}
