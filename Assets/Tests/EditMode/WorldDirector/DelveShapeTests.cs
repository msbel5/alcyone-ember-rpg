#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.World;
using NUnit.Framework;
using UnityEngine;

namespace EmberCrpg.Tests.EditMode.WorldDirector
{
    /// <summary>A delve as it is built. Two faces in one plane flicker, and one sees it best over a doorway.</summary>
    public sealed class DelveShapeTests
    {
        [Test]
        public void NoTwoFacesOneCanSee_LieInOnePlane([Values(7u, 42u, 20260u, 966686113u, 2453608692u)] uint seed)
        {
            var land = new GameObject("Land");
            var ground = DelveGround.For(seed);
            var root = RuntimeDungeonBuilder.Build(land.transform, ground, shortAdventure: true).transform;
            var boxes = new List<(string Name, Bounds Box)>();
            foreach (var part in root.GetComponentsInChildren<MeshFilter>())
            {
                if (part.transform.parent.name is "WayOut" or "DungeonChest") continue; // these stand askew or are a thing of their own
                var corners = part.sharedMesh.vertices.Select(corner => root.InverseTransformPoint(part.transform.TransformPoint(corner))).ToList();
                var box = new Bounds(corners[0], Vector3.zero);
                foreach (var corner in corners) box.Encapsulate(corner);
                boxes.Add((part.name, box));
            }
            Object.DestroyImmediate(land);

            var wrong = new List<string>();
            for (int i = 0; i < boxes.Count; i++)
                for (int j = i + 1; j < boxes.Count; j++)
                    for (int side = 0; side < 6; side++)
                    {
                        int axis = side / 2, u = (axis + 1) % 3, v = (axis + 2) % 3;
                        float way = side % 2 == 0 ? 1f : -1f;
                        var (a, b) = (boxes[i].Box, boxes[j].Box);
                        float at = a.center[axis] + way * a.extents[axis];
                        if (Mathf.Abs(at - b.center[axis] - way * b.extents[axis]) > 0.004f) continue;
                        float fromU = Mathf.Max(a.min[u], b.min[u]), toU = Mathf.Min(a.max[u], b.max[u]), fromV = Mathf.Max(a.min[v], b.min[v]), toV = Mathf.Min(a.max[v], b.max[v]);
                        if (toU - fromU < 0.01f || toV - fromV < 0.01f) continue;
                        for (int k = 0; k < 49; k++)
                        {
                            var spot = Vector3.zero;
                            spot[axis] = at + way * 0.01f;
                            spot[u] = Mathf.Lerp(fromU, toU, (k % 7 + 0.5f) / 7f);
                            spot[v] = Mathf.Lerp(fromV, toV, (k / 7 + 0.5f) / 7f);
                            if (!IsInTheOpen(ground, spot) || boxes.Any(box => box.Box.Contains(spot))) continue;
                            wrong.Add($"{boxes[i].Name} and {boxes[j].Name} at {spot}");
                            break;
                        }
                    }
            TestContext.WriteLine($"seed {seed}: {ground.Layout.Rooms.Count} rooms, {boxes.Count} boxes, {wrong.Count} shared planes");
            Assert.That(wrong, Is.Empty, string.Join("\n", wrong.Take(12)));
        }

        // Where the eye of the player can be.
        private static bool IsInTheOpen(DelveGround ground, Vector3 spot)
        {
            if (spot.y < 0f || spot.y > 3.2f) return false;
            foreach (var room in ground.Layout.Rooms)
            {
                var (x, z) = ground.Middle(room);
                if (Mathf.Abs(spot.x - x) < room.Width / 2f && Mathf.Abs(spot.z - z) < room.Height / 2f) return true;
            }
            foreach (var passage in ground.Passages)
            {
                float along = passage.Deeper ? spot.z - passage.Z : spot.x - passage.X, across = passage.Deeper ? spot.x - passage.X : spot.z - passage.Z;
                if (Mathf.Abs(across) < DelveGround.DoorGap / 2f && Mathf.Abs(along) < passage.Span / 2f + 0.3f) return true;
            }
            return false;
        }
    }
}
#endif
