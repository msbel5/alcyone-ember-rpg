using System.Collections.Generic;
using EmberCrpg.Simulation.WorldDirector;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// The rooms of one house in the scene, the side room included. It does not affect deterministic simulation placement.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BuildingAccessibilityVolume : MonoBehaviour
    {
        private static readonly List<BuildingAccessibilityVolume> Standing = new List<BuildingAccessibilityVolume>();

        /// <summary>Every house of the place the player is in.</summary>
        public static IReadOnlyList<BuildingAccessibilityVolume> All => Standing;

        private void OnEnable() => Standing.Add(this);
        private void OnDisable() => Standing.Remove(this);

        private BuildingPlacement _house;
        private float _halfX;
        private float _halfZ;
        private float _margin;

        public void Configure(BuildingPlacement house, float margin)
        {
            _house = house;
            _halfX = Mathf.Max(0.1f, house.SizeX * 0.5f);
            _halfZ = Mathf.Max(0.1f, house.SizeZ * 0.5f);
            _margin = Mathf.Max(0.1f, margin);
        }

        /// <summary>Within the walls: at least that far from the middle of each. Zero counts somebody in the doorway as well.</summary>
        public bool Contains(Vector3 worldPosition, float clear = 0f)
        {
            var local = transform.InverseTransformPoint(worldPosition);
            return HouseShape.IsInside(_house, local.x, local.z, clear);
        }

        public bool TryPushOutside(Vector3 worldPosition, out Vector3 adjusted)
        {
            adjusted = worldPosition;
            var local = transform.InverseTransformPoint(worldPosition);
            float limitX = _halfX + _margin;
            float limitZ = _halfZ + _margin;
            if (Mathf.Abs(local.x) > limitX || Mathf.Abs(local.z) > limitZ)
                return false;

            float right = limitX - local.x;
            float left = local.x + limitX;
            float forward = limitZ - local.z;
            float back = local.z + limitZ;
            float best = Mathf.Min(Mathf.Min(left, right), Mathf.Min(back, forward));

            if (best == left) local.x = -limitX;
            else if (best == right) local.x = limitX;
            else if (best == back) local.z = -limitZ;
            else local.z = limitZ;

            adjusted = transform.TransformPoint(local);
            return true;
        }
    }
}
