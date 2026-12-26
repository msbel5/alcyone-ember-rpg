using UnityEngine;

namespace EmberCrpg.Presentation.Ember.Views
{
    /// <summary>The height a figure stands at: that of the walking surface under it, terrain or a built floor.
    /// ActorView asks and is the only one that moves the figure.</summary>
    public static class BillboardGroundingView
    {
        private static readonly RaycastHit[] Hits = new RaycastHit[32];

        public static bool TryFindFloor(Transform self, Vector3 at, out float height)
        {
            // Pick only actual walking surfaces. Well posts, signs, actors and
            // furniture used to lift the billboard several metres into the air.
            // In a house of two floors it is the one these feet are on, or the next step.
            const float step = 0.7f;
            height = float.MinValue;
            float highest = float.MinValue;
            int count = Physics.RaycastNonAlloc(at + Vector3.up * 60f, Vector3.down, Hits, 160f, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = Hits[i];
                if (hit.transform.IsChildOf(self) || !(hit.collider is TerrainCollider) && !IsWalkingSurface(hit.transform.name)) continue;
                highest = Mathf.Max(highest, hit.point.y);
                if (hit.point.y <= at.y + step) height = Mathf.Max(height, hit.point.y);
            }
            if (height == float.MinValue) height = highest; // the land rises here
            return height > float.MinValue;
        }

        public static bool IsWalkingSurface(string objectName) =>
            objectName.EndsWith("Floor", System.StringComparison.Ordinal)
            || objectName.StartsWith("Doorstep", System.StringComparison.Ordinal)
            || objectName == "GeneratedGround";
    }
}
