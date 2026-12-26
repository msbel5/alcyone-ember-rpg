using EmberCrpg.Domain.Actors;
using EmberCrpg.Presentation.Ember.Adapters;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.UI
{
    /// <summary>
    /// Presentation bridge: feeds the quest compass with the live FPS rig position without mutating the
    /// deterministic domain player actor. The adapter re-bases this local tile through its billboard origin.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class QuestGuidancePlayerTracker : MonoBehaviour
    {
        private void Start() => Push();

        // Every frame, not only on a new tile: a load or a journey moves the origin under a body that stands still.
        private void Update() => Push();

        private void Push()
        {
            if (!(EmberDomainAdapterLocator.Current is IQuestGuidanceTracker tracker))
                return;

            var p = transform.position;
            if (tracker is DomainSimulationAdapter adapter) adapter.StandAt(p.x, p.z, p.y);
            else tracker.UpdateQuestGuidancePlayerLocalPosition(new GridPosition(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z)));
        }
    }
}
