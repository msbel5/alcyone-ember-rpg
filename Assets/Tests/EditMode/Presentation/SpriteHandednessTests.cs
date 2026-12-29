#if UNITY_INCLUDE_TESTS
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Presentation.Ember.WorldDirector;
using NUnit.Framework;
using UnityEngine;

namespace EmberCrpg.Tests.EditMode.Presentation
{
    public sealed class SpriteHandednessTests
    {
        [TestCase(0f)]
        [TestCase(73f)]
        [TestCase(180f)]
        public void TurningAroundAPerson_KeepsTheSourceRightOnScreenRight(float yaw)
        {
            var camera = Camera.main;
            bool created = camera == null;
            if (created) camera = new GameObject("Test eye") { tag = "MainCamera" }.AddComponent<Camera>();
            var root = new GameObject("Test person");
            try
            {
                var forward = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
                root.transform.position = camera.transform.position + forward * 3f - Vector3.up;
                var board = new GameObject("Billboard");
                board.transform.SetParent(root.transform, false);
                var picture = board.AddComponent<SpriteRenderer>();
                var facing = board.AddComponent<CameraFacingBillboard>();
                var turn = typeof(CameraFacingBillboard).GetMethod("LateUpdate",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                turn.Invoke(facing, null);
                Assert.That(Vector3.Dot(board.transform.forward, -forward), Is.GreaterThan(.999f), "ordinary billboard");

                RuntimeFigureBody.On(root, picture, "art_guard_watchman", 1.8f, false);
                turn.Invoke(facing, null);
                var right = Vector3.Cross(Vector3.up, forward);
                Assert.That(Vector3.Dot(board.transform.right, right), Is.GreaterThan(.999f), "staff side");
                Assert.That(picture.flipX, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(root);
                if (created) Object.DestroyImmediate(camera.gameObject);
            }
        }
    }
}
#endif
