using UnityEngine;

namespace EmberCrpg.Presentation.Ember.Views
{
    /// <summary>The steps of a foe are heard while it moves. Its gait is drawn by ActorView, which leaves the picture the way
    /// round it was painted: whatever somebody carries stays in the same hand.</summary>
    public sealed class FoeFootstepsView : MonoBehaviour
    {
        private const float StepSeconds = 0.28f;

        private Vector3 _last;
        private float _next;

        private void Start() => _last = transform.position;

        private void Update()
        {
            var way = transform.position - _last;
            way.y = 0f;
            _last = transform.position;
            if (way.sqrMagnitude <= 0.000004f || Time.time < _next) return; // two millimetres a picture are no step
            _next = Time.time + StepSeconds;
            WorldDirector.RuntimeAudioDirector.PlayFoeStep(transform.position, GetInstanceID() & 0xFFFF);
        }
    }
}
