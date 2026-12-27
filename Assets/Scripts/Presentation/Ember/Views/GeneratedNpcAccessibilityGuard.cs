using UnityEngine;

namespace EmberCrpg.Presentation.Ember.Views
{
    /// <summary>The space a body takes up where it stands, also inside a room. It is the same rule for townspeople, companions, foes
    /// and animals: ActorView and RuntimeAnimal ask for the step aside. Among themselves people keep apart by PersonalSpace.</summary>
    public static class GeneratedNpcAccessibilityGuard
    {
        private static readonly Collider[] Nearby = new Collider[24];
        private static readonly Bounds Person = new Bounds(new Vector3(0f, 0.95f, 0f), new Vector3(0.88f, 1.44f, 0.88f)); // over the feet

        /// <summary>Nothing and nobody is in the way of somebody who stands there.</summary>
        /// <param name="size">How big an animal is. Without it, a person.</param>
        public static bool IsFree(Component self, Vector3 feet, Bounds? size = null) => ClearOf(self, feet, size ?? Person, everybody: true) == feet;

        /// <summary>How far somebody on that spot stands aside for furniture, a post or the player.</summary>
        /// <param name="apart">And for other people, as far as there is room for it.</param>
        public static Vector3 StepAside(Component self, Vector3 feet, Bounds? size = null, Vector3 apart = default)
        {
            var step = ClearOf(self, feet + apart, size ?? Person, everybody: false) - feet;
            if (step.sqrMagnitude <= PersonalSpace.Farthest * PersonalSpace.Farthest + 0.001f) return step; // people walk free cells, a longer one would lead through a wall
            return apart == default ? Vector3.zero : StepAside(self, feet, size);
        }

        private static Vector3 ClearOf(Component self, Vector3 feet, Bounds size, bool everybody)
        {
            // Avoid the actual solid footprints, not whole houses. A house-wide
            // exclusion used to eject even the innkeeper from the tavern.
            var pos = feet;
            int count = Physics.OverlapBoxNonAlloc(feet + size.center, size.extents, Nearby, Quaternion.identity,
                Physics.AllLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var other = Nearby[i];
                Nearby[i] = null;
                if (other is TerrainCollider || BillboardGroundingView.IsWalkingSurface(other.name)) continue; // the next steps of a stair are no wall
                if (other.transform.IsChildOf(self.transform) || !everybody && self is ActorView && other.GetComponentInParent<ActorView>() != null) continue;
                pos = KeepClear(pos, other.bounds, size);
            }
            return pos;
        }

        public static Vector3 KeepClear(Vector3 feet, Bounds solid, Bounds? size = null)
        {
            var own = size ?? Person;
            var delta = feet + own.center - solid.center;
            var separation = own.extents + solid.extents;
            var x = separation.x - Mathf.Abs(delta.x);
            var z = separation.z - Mathf.Abs(delta.z);
            if (x <= 0f || z <= 0f || Mathf.Abs(delta.y) >= separation.y) return feet;
            if (x < z) feet.x += Mathf.Sign(delta.x) * x;
            else feet.z += Mathf.Sign(delta.z) * z;
            return feet;
        }
    }
}
