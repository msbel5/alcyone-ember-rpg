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
        public void StreetMatchesEveryPairAtConstantDensityWithoutPerFrameGarbage()
        {
            double first = 0;
            foreach (int size in new[] { 40, 100, 400 })
            {
                var street = new CrowdFrame();
                var wide = new CrowdFrame();
                var places = new Vector3[size];
                var strides = new Vector3[size];
                for (int i = size - 1; i >= 0; i--)
                {
                    // The same density in a longer street, including negative coordinates and an upper floor.
                    places[i] = new Vector3(i % 8 - 4, i % 17 == 0 ? 3 : 0, i / 8 - 2);
                    strides[i] = At(0, (i % 2 == 0 ? .5f : -.5f));
                    street.Add((ulong)i, i, places[i], strides[i]);
                    wide.Add((ulong)i, i, places[i], strides[i]);
                }
                // An unreachable runner on another floor deliberately selects the exhaustive fallback.
                wide.Add(999, 999, Vector3.up * 100, At(30, 0));
                int count = 0;
                for (int i = 0; i < size; i++)
                {
                    var offset = At(.3f, 0);
                    Assert.AreEqual(wide.Apart(i, places[i].y, places[i], offset, strides[i]),
                        street.Apart(i, places[i].y, places[i], offset, strides[i]));
                    count += street.Candidates;
                }
                double perPerson = count / (double)size;
                if (size == 40) first = perPerson;
                Assert.LessOrEqual(perPerson, first * 2);
                var timer = System.Diagnostics.Stopwatch.StartNew();
                long before = System.GC.GetAllocatedBytesForCurrentThread();
                for (int trial = 0; trial < 10; trial++)
                {
                    street.Clear();
                    for (int i = 0; i < size; i++) street.Add((ulong)i, i, places[i], strides[i]);
                    for (int i = 0; i < size; i++) street.Apart(i, places[i].y, places[i], Vector3.zero, strides[i]);
                }
                long allocated = System.GC.GetAllocatedBytesForCurrentThread() - before;
                timer.Stop();
                TestContext.WriteLine($"crowd={size} candidates={count} perPerson={perPerson:F2} bytes={allocated} ms={timer.Elapsed.TotalMilliseconds / 10:F3}");
                Assert.AreEqual(0, allocated);
            }
        }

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
