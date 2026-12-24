#if UNITY_EDITOR
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.WorldDirector;
using NUnit.Framework;
using UnityEngine;

namespace EmberCrpg.Tests.EditMode.Presentation
{
    public sealed class TownPlacementTests
    {
        [TestCase(12, 3, 10, 3)]
        [TestCase(-12, 3, -10, 3)]
        [TestCase(3, 12, 3, 9)]
        [TestCase(3, -12, 3, -9)]
        public void ArrivalFacesTheDoorFromTheStreet(int x, int z, int doorX, int doorZ)
        {
            var placement = new BuildingPlacement(x, z, 4f, 6f, 4f, 0);
            var door = RuntimeBuildingBuilder.Entrance(placement, out var outward);
            Assert.AreEqual(new Vector3(doorX, 0f, doorZ), door);
            Assert.Less((door + outward * 2.2f).magnitude, door.magnitude);
        }

        [Test]
        public void StandingSpaceClearsTheWellWithoutClimbingIt()
        {
            var well = new Bounds(new Vector3(4.6f, 0.45f, 3.8f), new Vector3(1.4f, 0.9f, 1.4f));
            var feet = new Vector3(4.7f, 0f, 3.8f);
            var adjusted = GeneratedNpcAccessibilityGuard.KeepClear(feet, well);
            Assert.AreEqual(0f, adjusted.y);
            Assert.GreaterOrEqual(adjusted.x, well.max.x + 0.4f);
            Assert.AreEqual(adjusted, GeneratedNpcAccessibilityGuard.KeepClear(adjusted, well));
        }

        [Test]
        public void InnkeeperCanStandInsideABuilding()
        {
            var feet = new Vector3(0, 0.06f, 0);
            var floor = new Bounds(Vector3.zero, new Vector3(4, 0.12f, 4));
            Assert.AreEqual(feet, GeneratedNpcAccessibilityGuard.KeepClear(feet, floor));
            Assert.IsTrue(BillboardGroundingView.IsWalkingSurface("Floor"));
            Assert.IsTrue(BillboardGroundingView.IsWalkingSurface("R2Floor"));
            Assert.IsFalse(BillboardGroundingView.IsWalkingSurface("WellRing"));
            Assert.IsFalse(BillboardGroundingView.IsWalkingSurface("PlayerRig"));
            Assert.IsFalse(BillboardGroundingView.IsWalkingSurface("UpperStorey"));
        }
    }
}
#endif
