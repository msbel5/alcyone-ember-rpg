using UnityEngine;

namespace EmberCrpg.Presentation.Ember.Views
{
    /// <summary>
    /// Keep a narrow standing space clear around a civilian, including inside
    /// accessible rooms. This adjusts the display pose only.
    /// </summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(-30)]
    public sealed class GeneratedNpcAccessibilityGuard : MonoBehaviour
    {
        private static readonly Collider[] Nearby = new Collider[24];
        private static readonly Vector3 Torso = new Vector3(0f, 0.95f, 0f);
        private static readonly Vector3 Extents = new Vector3(0.44f, 0.72f, 0.44f);

        private void LateUpdate()
        {
            var pos = transform.position;
            // Avoid the actual solid footprints, not whole houses. A house-wide
            // exclusion used to eject even the innkeeper from the tavern.
            int count = Physics.OverlapBoxNonAlloc(pos + Torso, Extents, Nearby, Quaternion.identity,
                Physics.AllLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var other = Nearby[i];
                Nearby[i] = null;
                if (other.transform == transform || other is TerrainCollider) continue;
                pos = KeepClear(pos, other.bounds);
            }
            if (pos != transform.position) transform.position = pos;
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
