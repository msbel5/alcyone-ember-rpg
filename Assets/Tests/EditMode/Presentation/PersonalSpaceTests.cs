#if UNITY_EDITOR
using EmberCrpg.Presentation.Ember.Views;
using NUnit.Framework;
using UnityEngine;

namespace EmberCrpg.Tests.EditMode.Presentation
{
    /// <summary>The owner saw one farmer stand inside another (27 December). What two bodies make of each other, without a scene.</summary>
    public sealed class PersonalSpaceTests
    {
        private static Vector3 At(float x, float z) => new Vector3(x, 0f, z);

        [Test]
        public void HeadOn_BothKeepRight_AndWhoeverPassesClear_KeepsTheirWay()
        {
            var mine = PersonalSpace.Step(At(0f, -1.5f), At(0f, 1.4f), At(0f, -1.4f), 1, 2); // I walk north, somebody comes from there
            var theirs = PersonalSpace.Step(At(0f, 1.5f), At(0f, -1.4f), At(0f, 1.4f), 2, 1);
            Assert.That(mine.x, Is.EqualTo(PersonalSpace.Shoulders).Within(0.001f), "east is to the right of whoever goes north");
            Assert.That(theirs.x, Is.EqualTo(-PersonalSpace.Shoulders).Within(0.001f));
            Assert.That(PersonalSpace.Step(At(1f, -1.5f), At(0f, 1.4f), At(0f, -1.4f), 1, 2), Is.EqualTo(Vector3.zero), "a metre to the side");
            Assert.That(PersonalSpace.Step(At(0f, 1.5f), At(0f, 1.4f), At(0f, -1.4f), 1, 2), Is.EqualTo(Vector3.zero), "behind each other already");
            Assert.That(PersonalSpace.Step(At(0f, -9f), At(0f, 1.4f), At(0f, -1.4f), 1, 2), Is.EqualTo(Vector3.zero), "far away still");
        }

        [Test]
        public void OnOneSpot_TheyGoOppositeWays_AndBesideEachOther_OnlyAsFarAsItTakes()
        {
            Assert.That(PersonalSpace.Step(Vector3.zero, Vector3.zero, Vector3.zero, 3, 8) + PersonalSpace.Step(Vector3.zero, Vector3.zero, Vector3.zero, 8, 3), Is.EqualTo(Vector3.zero));
            var together = PersonalSpace.Step(Vector3.zero, At(0f, 1.4f), At(0f, 1.4f), 3, 8);
            Assert.That((together.x, together.z), Is.EqualTo((PersonalSpace.Shoulders, 0f)), "two who walk together walk side by side");
            var close = PersonalSpace.Step(At(0.5f, 0f), Vector3.zero, Vector3.zero, 1, 2);
            Assert.That(close.x, Is.EqualTo(PersonalSpace.Shoulders - 0.5f).Within(0.001f));
        }
    }
}
#endif
