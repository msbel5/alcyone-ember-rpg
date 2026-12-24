using UnityEngine;

namespace EmberCrpg.Presentation.Ember.Views
{
    /// <summary>
    /// F10 eye-proof finding: the id-keyed sync projects actors onto the y=0 plane, so billboards sank
    /// into rising terrain and under the (hillside-floated) dungeon floor — the chamber haunters were
    /// invisible. This snaps the view to whatever it stands on (terrain, built floor) AFTER the sync,
    /// presentation-only, throttled to 4Hz + first frame.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BillboardGroundingView : MonoBehaviour
    {
        private float _nextProbe;
        private float _groundY;
        private bool _hasGround;

        private void LateUpdate()
        {
            if (Time.time >= _nextProbe)
            {
                _nextProbe = Time.time + 0.25f;
                var origin = new Vector3(transform.position.x, transform.position.y + 60f, transform.position.z);
                // Pick only actual walking surfaces. Well posts, signs, actors and
                // furniture used to lift the billboard several metres into the air.
                var hits = Physics.RaycastAll(origin, Vector3.down, 160f);
                float best = float.MinValue;
                for (int i = 0; i < hits.Length; i++)
                {
                    var t = hits[i].transform;
                    if (t == null || t.IsChildOf(transform)) continue;
                    if (!(hits[i].collider is TerrainCollider) && !IsWalkingSurface(t.name)) continue;
                    if (hits[i].point.y > best) best = hits[i].point.y;
                }
                if (best > float.MinValue)
                {
                    _groundY = best;
                    _hasGround = true;
                }
            }

            if (_hasGround && Mathf.Abs(transform.position.y - _groundY) > 0.05f)
                transform.position = new Vector3(transform.position.x, _groundY, transform.position.z);
        }

        public static bool IsWalkingSurface(string objectName) =>
            objectName.EndsWith("Floor", System.StringComparison.Ordinal)
            || objectName.StartsWith("Doorstep", System.StringComparison.Ordinal)
            || objectName == "GeneratedGround";
    }
}
