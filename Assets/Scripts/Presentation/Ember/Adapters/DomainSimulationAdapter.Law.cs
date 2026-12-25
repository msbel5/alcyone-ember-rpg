using EmberCrpg.Domain.Actors;
using EmberCrpg.Simulation.Living;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    /// <summary>Crime and the watch, as the player meets them. The rules are in PlayerCrimeRules.</summary>
    public sealed partial class DomainSimulationAdapter
    {
        private const string PayFineTopic = "pay_fine";
        private const string RefuseFineTopic = "refuse_fine";

        /// <summary>A guard on duty who has a reason to stop the player. One who travels with them looks away.</summary>
        private bool WantsFine(ActorRecord actor) => _world.PlayerBountyGold > 0 && actor != null && actor.IsAlive
            && actor.Role == ActorRole.Guard && !CompanionService.IsCompanion(_world, actor.Id);

        private void JudgeBlow(ActorRecord victim)
        {
            var player = _world.Actors.FirstByRole(ActorRole.Player);
            if (player == null) return;
            var outcome = PlayerCrimeRules.Commit(_world, victim, PlayerCombatPosition(player), _world.Time, IsInThisPlace);
            if (outcome == CrimeOutcome.Fined || outcome == CrimeOutcome.Seen)
                EnsureWatchOfficers(); // not every settlement rolls Guard seeds, and a witness needs someone to tell
            if (outcome == CrimeOutcome.Fined)
            {
                LogCombat($"CRIME! You struck at {victim.Name}. The watch wants {_world.PlayerBountyGold} gold from you.");
                UnityEngine.Debug.Log($"[Crime] civilian assaulted: bounty={_world.PlayerBountyGold}g rep={_world.PlayerReputation}.");
            }
            else if (outcome == CrimeOutcome.Seen)
                LogCombat(_world.OpenLand != null && victim.IsAlive ? $"{victim.Name} got away and knows your face. The watch at home will hear of it."
                    : $"Someone saw what you did to {victim.Name}. The watch may hear of it.");
            else if (outcome == CrimeOutcome.Unseen)
                LogCombat($"Nobody saw what you did to {victim.Name}.");
        }

        private string DemandLine()
        {
            string accusation = PlayerCrimeRules.Accusation(_world, _activeDialogActorId);
            return $"Stop there. {(accusation == null ? "" : accusation + " ")}You owe {_world.PlayerBountyGold} gold. Pay it now, or draw.";
        }

        private bool TryHandleLawTopic(string topicId)
        {
            if (topicId != PayFineTopic && topicId != RefuseFineTopic) return false;
            var guard = Speaker;
            if (!WantsFine(guard)) _currentDialogLine = "That matter is closed.";
            else if (topicId == RefuseFineTopic)
            {
                // Time stands still for the fight while the talk is open. It starts when the player closes it.
                _currentDialogLine = "Then draw. The coin still settles it, if you come to your senses.";
                TryBeginWorldEncounter(guard, SeedOf(guard.Id));
            }
            else if (PlayerCrimeRules.TryPayFine(_world, guard, _world.Time, out _currentDialogLine)
                && WorldEncounterEnemy()?.Role == ActorRole.Guard)
                EndEncounter();
            return true;
        }
    }
}
