using UnityEngine;

namespace EmberCrpg.Presentation.Ember.Views
{
    /// <summary>A narrow standing space round a civilian, also inside a room. ActorView asks for the step aside.</summary>
    public static class GeneratedNpcAccessibilityGuard
    {
        private const float FarthestStep = 0.5f; // people walk free cells, a longer step would lead through a wall
        private static readonly Collider[] Nearby = new Collider[24];
        private static readonly Vector3 Torso = new Vector3(0f, 0.95f, 0f);
        private static readonly Vector3 Extents = new Vector3(0.44f, 0.72f, 0.44f);

        /// <summary>Nothing and nobody is in the way of somebody who stands there.</summary>
        public static bool IsFree(ActorView self, Vector3 feet) => ClearOf(self, feet, everybody: true) == feet;

        /// <summary>How far somebody on that spot stands aside for furniture, a post or the player.</summary>
        public static Vector3 StepAside(ActorView self, Vector3 feet)
        {
            var step = ClearOf(self, feet, everybody: false) - feet;
            return step.sqrMagnitude > FarthestStep * FarthestStep ? Vector3.zero : step;
        }

        private static Vector3 ClearOf(ActorView self, Vector3 feet, bool everybody)
        {
            // Avoid the actual solid footprints, not whole houses. A house-wide
            // exclusion used to eject even the innkeeper from the tavern.
            var pos = feet;
            int count = Physics.OverlapBoxNonAlloc(feet + Torso, Extents, Nearby, Quaternion.identity,
                Physics.AllLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var other = Nearby[i];
                Nearby[i] = null;
                if (other is TerrainCollider || BillboardGroundingView.IsWalkingSurface(other.name)) continue; // the next steps of a stair are no wall
                // Of two people one gives way, or both would for ever.
                var person = other.GetComponentInParent<ActorView>();
                if (person == self || !everybody && person != null && person.GetInstanceID() > self.GetInstanceID()) continue;
                pos = KeepClear(pos, other.bounds);
            }
            return pos;
        }

        public static Vector3 KeepClear(Vector3 feet, Bounds solid)
        {
            var delta = feet + Torso - solid.center;
            var separation = Extents + solid.extents;
            var x = separation.x - Mathf.Abs(delta.x);
            var z = separation.z - Mathf.Abs(delta.z);
            if (x <= 0f || z <= 0f || Mathf.Abs(delta.y) >= separation.y) return feet;
            if (x < z) feet.x += Mathf.Sign(delta.x) * x;
            else feet.z += Mathf.Sign(delta.z) * z;
            return feet;
        }
    }
}
