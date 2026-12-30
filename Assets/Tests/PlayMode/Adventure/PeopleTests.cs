using System.Collections;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Presentation.Ember.Forge;
using EmberCrpg.Presentation.Ember.Runtime;
using EmberCrpg.Presentation.Ember.Sprites;
using EmberCrpg.Presentation.Ember.UI.Options;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Forge;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>People in the round, whom the model of this computer makes out of their own pictures. Where it is not installed the pictures stay, and that is all there is to see.</summary>
    public sealed class PeopleTests : SceneDriver
    {
        private RuntimePlayerSettings.HumanDetail _before;

        [SetUp]
        public void Remember() => _before = RuntimePlayerSettings.People;

        [TearDown]
        public void PutBack() => RuntimePlayerSettings.People = _before;

        private sealed class Person
        {
            public GameObject Root;
            public SpriteRenderer Picture;
            public RuntimeFigureBody Body;
        }

        // Somebody for the camera alone, put together as those who live in the town are.
        private static Person Put(string figure, Vector3 spot, bool needsPainting = false)
        {
            var one = new Person { Root = new GameObject("Shown " + figure) };
            one.Root.transform.position = spot;
            var board = new GameObject("Billboard");
            board.transform.SetParent(one.Root.transform, worldPositionStays: false);
            one.Picture = board.AddComponent<SpriteRenderer>();
            one.Picture.sprite = GeneratedCoreSpriteLoader.TryLoadRelativeSprite("Assets/Generated/Core/" + figure + ".png");
            Assert.That(one.Picture.sprite, Is.Not.Null, figure);
            float tall = FigureLooks.HeightOf(figure, 1);
            board.transform.localPosition = Vector3.up * (tall / 2f);
            board.transform.localScale = Vector3.one * (tall / one.Picture.sprite.bounds.size.y);
            RuntimeFigureLight.On(one.Picture, one.Root.transform);
            board.AddComponent<CameraFacingBillboard>();
            RuntimeFigureBody.On(one.Root, one.Picture, figure, tall, foe: false, needsPainting: needsPainting);
            one.Body = one.Root.GetComponent<RuntimeFigureBody>();
            return one;
        }

        private static Vector3 Floor(Vector3 at) => Physics.Raycast(at + Vector3.up * 3f, Vector3.down, out var hit, 8f, ~(1 << 2), QueryTriggerInteraction.Ignore) ? hit.point : at;

        private static IEnumerator Soon(System.Func<bool> done, string what, float seconds)
        {
            for (float asked = Time.realtimeSinceStartup; !done(); )
            {
                Assert.That(Time.realtimeSinceStartup - asked, Is.LessThan(seconds), what);
                yield return null;
            }
        }

        private static readonly string[] Subjects = { "art_merchant_pedlar", "art_blacksmith", "art_guard_watchman", "art_scholar_reader", "npc_artisan" };
        private static bool LocalPaintings => System.Environment.GetCommandLineArgs().Contains("--ember-play-local-paintings");

        // Commission one figure at a time in the menu. The in-town route can then use
        // the same five sources without competing for VRAM or blocking world playback.
        [UnityTest]
        public IEnumerator LocalForge_PaintAndSculptFive()
        {
            if (!LocalPaintings) Assert.Ignore("Explicit GPU test with a local painting pack.");
            foreach (var art in Subjects)
                yield return Auto_SpriteUntilItsOwnLocalBodyArrives(art);
        }

        // No town or other paintings compete for the model. Run once cold and again from disk.
        [UnityTest]
        public IEnumerator Auto_SpriteUntilItsOwnLocalBodyArrives([Values("art_merchant_pedlar", "art_blacksmith")] string art)
        {
            if (!InTheMenu) yield return ToTheMenu();
            // SceneDriver removes the previous models between routes, even if the menu was already open.
            ForgeRuntimeHelpers.EnsureForgeBootstrap();
            yield return Until(() => ForgeLocator.AssetForge != null, "local model bootstrap");
            yield return Frames(3);
            NeedsTheModel();
            var eye = UnityEngine.Camera.main;
            var created = eye == null;
            if (created)
            {
                eye = new GameObject("Figure test eye").AddComponent<UnityEngine.Camera>();
                eye.tag = "MainCamera";
            }
            var before = RuntimePlayerSettings.People;
            bool sketch = LocalPaintings || art == "art_blacksmith";
            var one = Put(art, eye.transform.position + eye.transform.forward * 3f, sketch);
            try
            {
                RuntimePlayerSettings.People = RuntimePlayerSettings.HumanDetail.Auto;
                Assert.That(RuntimePlayerSettings.PeopleInTheRound, Is.True);
                var original = one.Picture.sprite;
                int pending = 0;
                float since = Time.realtimeSinceStartup;
                while (!one.Body.IsShown)
                {
                    Assert.That(one.Picture.enabled && one.Picture.sprite != null, Is.True, "sprite disappeared while waiting");
                    Assert.That(Time.realtimeSinceStartup - since, Is.LessThan(300f), FigureForge.State);
                    pending++;
                    yield return null;
                }
                Assert.That(one.Body.FromForge && !one.Picture.enabled, Is.True);
                Assert.That(one.Body.Faces, Is.GreaterThan(0));
                var source = one.Picture.sprite;
                if (sketch)
                {
                    Assert.That(source.name, Is.EqualTo("npc_local_" + art));
                    var pixels = source.texture.GetPixels32();
                    Assert.That(pixels.Any(pixel => pixel.a < 10), Is.True, "the background was not removed");
                    Assert.That(pixels.Any(pixel => pixel.a > 160), Is.True, "the figure is missing");
                }
                else Assert.That(source, Is.SameAs(original));
                Note($"Auto {art}, source {source.name}, {pending} waiting frames, {one.Body.Faces} faces");
                RuntimePlayerSettings.People = RuntimePlayerSettings.HumanDetail.Light;
                yield return Frames(3);
                Assert.That(one.Picture.enabled && !one.Body.IsShown, Is.True);
                Assert.That(one.Picture.sprite, Is.SameAs(source));
                RuntimePlayerSettings.People = RuntimePlayerSettings.HumanDetail.Auto;
                yield return Frames(3);
                Assert.That(one.Body.FromForge && !one.Picture.enabled, Is.True);
            }
            finally
            {
                RuntimePlayerSettings.People = before;
                Object.Destroy(one.Root);
                if (created && eye != null) Object.Destroy(eye.gameObject);
            }
        }

        // Visual QA only. Both columns are live frames of the same renderer in the same town.
        private static IEnumerator Pair(RuntimeFigureBody body, SpriteRenderer picture, string label)
        {
            var source = picture.sprite;
            var eye = UnityEngine.Camera.main;
            var sprite = RuntimePlayerSettings.HumanDetail.Light;
            var auto = RuntimePlayerSettings.HumanDetail.Auto;
            const int width = 384;
            int height = Mathf.Min(Screen.height, 740);
            var result = new Texture2D(width * 2, height, TextureFormat.RGB24, false);
            try
            {
                for (int side = 0; side < 2; side++)
                {
                    RuntimePlayerSettings.People = side == 0 ? sprite : auto;
                    yield return Frames(5);
                    Assert.That(body.FromForge, Is.EqualTo(side == 1));
                    Assert.That(picture.enabled, Is.EqualTo(side == 0));
                    Assert.That(picture.sprite, Is.SameAs(source));
                    yield return new WaitForEndOfFrame();
                    Vector3 middle = eye.WorldToScreenPoint(body.transform.position + Vector3.up * .93f);
                    Assert.That(middle.z, Is.GreaterThan(0));
                    int x = Mathf.Clamp(Mathf.RoundToInt(middle.x) - width / 2, 0, Screen.width - width);
                    int y = Mathf.Clamp(Mathf.RoundToInt(middle.y) - height / 2, 0, Screen.height - height);
                    result.ReadPixels(new Rect(x, y, width, height), width * side, 0, false);
                }
                result.Apply(false);
                // A minimized player can return an all-black framebuffer even on a passing route.
                var pixels = result.GetPixels32();
                for (int side = 0; side < 2; side++)
                {
                    int lit = 0, changed = 0;
                    for (int y = 0; y < height; y += 8)
                        for (int x = 0; x < width; x += 8)
                        {
                            int i = 2 * width * y + x + side * width;
                            var c = pixels[i];
                            if (c.r + c.g + c.b > 60) lit++;
                            if (!c.Equals(pixels[side * width])) changed++;
                        }
                    Assert.That(Mathf.Min(lit, changed), Is.GreaterThan(100), label + " empty framebuffer");
                }
                string folder = System.Environment.GetCommandLineArgs().SkipWhile(a => a != "--ember-play-out").Skip(1).First();
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, label + ".png"), result.EncodeToPNG());
                Note($"Comparison {label} from {source.name}, {body.Faces} triangles, id {body.GetInstanceID()}");
            }
            finally
            {
                Object.Destroy(result);
                RuntimePlayerSettings.People = auto;
            }
        }

        [UnityTest]
        public IEnumerator LocalForge_InTownVisualCheck()
        {
            if (Application.isEditor || Application.isBatchMode) Assert.Ignore("Needs the windowed test player.");
            RuntimePlayerSettings.People = RuntimePlayerSettings.HumanDetail.Light;
            yield return NewAdventure();
            ForgeRuntimeHelpers.EnsureForgeBootstrap();
            yield return Until(() => ForgeLocator.AssetForge != null, "Forge");
            NeedsTheModel();
            var eye = UnityEngine.Camera.main.transform;
            Vector3 at = Floor(Rig.position + Rig.forward * 2.2f);
            yield return LookAt(at + Vector3.up * .93f);
            foreach (string art in Subjects)
            {
                var one = Put(art, at, LocalPaintings || art == "art_blacksmith");
                try
                {
                    RuntimePlayerSettings.People = RuntimePlayerSettings.HumanDetail.Auto;
                    yield return Soon(() => one.Body.FromForge, "the local figure " + art, 250f);
                    yield return Frames(32);
                    var renderer = one.Root.GetComponentInChildren<SkinnedMeshRenderer>();
                    Assert.That(renderer.sharedMaterial.shader.name, Is.EqualTo("Ember/PaintedFigure"), "missing or unsupported player shader");
                    var detail = renderer.sharedMesh.colors32;
                    Assert.That(detail.Any(pixel => pixel.r == 255) && detail.Any(pixel => pixel.r == 0),
                        Is.True, "the face and the rest of the figure must use different filtering");
                    if (LocalPaintings) Assert.That(one.Picture.sprite.name, Is.EqualTo("npc_local_" + art));
                    yield return Pair(one.Body, one.Picture, art);
                    if (art == "art_merchant_pedlar")
                    {
                        PlayerRoutes.Picture("merchant-front");
                        yield return Frames(4);
                        for (int i = 0; i < 30; i++)
                        {
                            one.Root.transform.position = Floor(at + eye.right * (i * .042f) + Rig.forward * .45f);
                            yield return null;
                            if (i == 18) PlayerRoutes.Picture("merchant-walking");
                        }
                    }
                }
                finally { Object.Destroy(one.Root); }
                yield return Frames(3);
            }

            // Also check a resident made by the production spawner, with no test substitution.
            var resident = ActorView.Shown.Where(v => v != null && v.TryGetComponent<RuntimeFigureBody>(out var b) && b.FromForge)
                .OrderBy(v => Apart(v.transform.position, Rig.position)).First();
            yield return WalkTo(resident.transform.position, 2.25f);
            // Meet their eyes first so that they have time to turn in response to the player.
            yield return LookAt(resident.transform.position + Vector3.up * 1.55f);
            yield return Frames(45);
            yield return LookAt(resident.transform.position + Vector3.up * .93f);
            Note("resident facing dot " + Vector3.Dot(resident.GetComponent<RuntimeFigureBody>().Heading,
                (Rig.position - resident.transform.position).normalized));
            yield return Pair(resident.GetComponent<RuntimeFigureBody>(), resident.GetComponentsInChildren<SpriteRenderer>(true).First(r => r.name == "Billboard"), "town-resident");
            PlayerRoutes.Picture("resident-world");
            yield return Frames(5);
        }

        [UnityTest]
        public IEnumerator ReadyBodies_KeepIdentityAcrossDistancesAndSwitchBackToLight()
        {
            yield return NewAdventure();
            NeedsTheModel();
            if (!RuntimePlayerSettings.CanDrawPeople) Assert.Ignore("Requires a drawing device.");
            var eye = UnityEngine.Camera.main.transform;
            RuntimePlayerSettings.People = RuntimePlayerSettings.HumanDetail.Auto;
            foreach (string art in new[] { "art_guard_watchman", "art_innkeeper_hostess", "art_merchant_pedlar" })
            {
                var one = Put(art, eye.position + eye.forward * 2);
                try
                {
                    var source = one.Picture.sprite;
                    yield return Soon(() => one.Body.FromForge, "Auto should sculpt " + art, 180f);
                    bool near = false;
                    foreach (int distance in new[] { 2, 8, 21, 24, 27, 24, 21, 8, 2 })
                    {
                        one.Root.transform.position = eye.position + eye.forward * distance - Vector3.up * 1.45f;
                        yield return Frames(3);
                        near = distance < (near ? 26 : 22);
                        Assert.That(one.Body.FromForge && !one.Picture.enabled, Is.True, art);
                        Assert.That(one.Picture.sprite, Is.SameAs(source));
                        Assert.That(one.Body.Detailed, Is.EqualTo(near), art + " at " + distance);
                        if (distance == 2)
                        {
                            PlayerRoutes.Picture(art + "-forged");
                            yield return Frames(2); // capture before switching to the light setting
                        }
                    }
                    RuntimePlayerSettings.People = RuntimePlayerSettings.HumanDetail.Light;
                    yield return Frames(3);
                    Assert.That(one.Picture.enabled && !one.Body.IsShown, Is.True);
                    RuntimePlayerSettings.People = RuntimePlayerSettings.HumanDetail.Auto;
                    yield return Frames(3);
                    Assert.That(one.Body.IsShown && !one.Picture.enabled, Is.True);
                }
                finally { Object.Destroy(one.Root); }
            }
        }

        private static void NeedsTheModel()
        {
            if (!FigureForge.HasModel || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("the model for bodies in the round is not here");
        }

        [UnityTest]
        public IEnumerator WithoutTheirModel_TheSourceSpriteStays()
        {
            yield return NewAdventure();
            if (FigureForge.HasModel) Assert.Ignore("it is here");
            RuntimePlayerSettings.PeopleInTheRound = true;
            var one = Put("art_scholar_clerk", Floor(Rig.position + Rig.forward * 3f));
            try
            {
                var source = one.Picture.sprite;
                yield return Frames(30);
                Assert.That((one.Body.IsShown, one.Picture.enabled, one.Body.FromForge), Is.EqualTo((false, true, false)));
                Assert.That(one.Picture.sprite, Is.SameAs(source));
                Assert.That(one.Root.transform.Find("Body"), Is.Null);
            }
            finally { Object.Destroy(one.Root); }
        }

        [UnityTest]
        public IEnumerator AFigure_GetsABodyOutOfItsPicture_ThatWalksAndLies([Values("art_guard_watchman", "art_scholar_reader", "art_blacksmith")] string figure)
        {
            yield return NewAdventure();
            NeedsTheModel();
            var eye = UnityEngine.Camera.main.transform;
            var middle = Floor(Rig.position + Rig.forward * 3.4f);
            RuntimePlayerSettings.PeopleInTheRound = false;
            var one = Put(figure, middle);
            yield return Frames(20);
            Assert.That((one.Body.IsShown, one.Picture.enabled), Is.EqualTo((false, true)), "who does not ask for it sees what was always there");
            PlayerRoutes.Picture(figure + "-0-picture");
            RuntimePlayerSettings.PeopleInTheRound = true;
            float asked = Time.realtimeSinceStartup;
            yield return Soon(() => one.Body.FromForge, "the forged body", 90f);
            Note($"{figure} has {one.Body.Faces} faces and stood there {Time.realtimeSinceStartup - asked:0.0} s after it was asked for");
            Assert.That(one.Picture.enabled, Is.False);

            // Across the view first: a foot that stands does not slide. Then once round in a ring, so that one sees every side of it.
            Vector3 right = eye.right, ahead = Vector3.Cross(eye.right, Vector3.up);
            float walked = 0f, slid = 0f, highest = 0f, lowest = 0f;
            var before = new Vector3[2];
            for (float gone = 0f, step = 0f; gone < 4f; gone += step)
            {
                step = 1.3f * Time.deltaTime;
                one.Root.transform.position = Floor(middle + right * (gone - 2f));
                yield return null; // its feet were set at the end of the last picture, for the spot it stood on then
                for (int leg = 0; leg < 2; leg++)
                {
                    var foot = one.Body.FootAt(leg);
                    float up = foot.y - one.Root.transform.position.y;
                    (highest, lowest) = (Mathf.Max(highest, up), Mathf.Min(lowest, up));
                    var moved = foot - before[leg];
                    moved.y = 0f;
                    if (gone > 0.8f && up < 0.012f && moved.magnitude < 0.3f) slid += moved.magnitude;
                    before[leg] = foot;
                }
                if (gone > 0.8f) walked += step;
            }
            Note($"{figure} went {walked:0.0} m, its standing feet slid {slid / 2f:0.00} m each, a foot was lifted {highest * 100f:0} cm at most and was {-lowest * 100f:0.0} cm in the ground");
            Assert.That(one.Body.Strides, Is.EqualTo(figure != "art_scholar_reader"), "under her robe one sees no legs");
            if (one.Body.Strides) Assert.That(slid / 2f, Is.LessThan(walked * 0.08f));
            Assert.That(lowest, Is.GreaterThan(-0.03f));
            int taken = 0;
            for (float turn = 0f; turn < Mathf.PI * 2f; turn += 1.2f * Time.deltaTime / 1.1f)
            {
                one.Root.transform.position = Floor(middle + right * (Mathf.Sin(turn) * 1.1f) + ahead * (1.1f - Mathf.Cos(turn) * 1.1f));
                yield return null;
                if (turn > taken * Mathf.PI / 4f) PlayerRoutes.Picture($"{figure}-1-round-{taken++}");
            }

            one.Root.transform.position = middle;
            yield return new WaitForSeconds(1.2f);
            for (int leg = 0; leg < 2; leg++) Assert.That(one.Body.FootAt(leg).y - middle.y, Is.InRange(-0.02f, 0.02f), "both feet on the ground when it stands");
            PlayerRoutes.Picture(figure + "-2-stands");
            one.Picture.color = Color.red;
            yield return Frames(2);
            PlayerRoutes.Picture(figure + "-3-struck");
            one.Picture.color = Color.white;
            var board = one.Picture.transform;
            board.GetComponent<CameraFacingBillboard>().enabled = false;
            (board.localRotation, board.localPosition) = (Quaternion.Euler(90f, 0f, 0f), new Vector3(0f, 0.15f, 0f));
            yield return Frames(3);
            Assert.That(Mathf.Abs(one.Root.transform.Find("Body").up.y), Is.LessThan(0.01f), "it lies where its picture lies");
            PlayerRoutes.Picture(figure + "-4-lies");

            // From afar the picture stands for it, and the switch takes the body back at once.
            one.Root.transform.position = Floor(eye.position + eye.forward * 30f);
            yield return Until(() => one.Body.IsShown && !one.Body.Detailed && !one.Picture.enabled, "the distant 3D body", 300);
            one.Root.transform.position = middle;
            yield return Until(() => one.Body.FromForge, "the body again", 300);
            RuntimePlayerSettings.PeopleInTheRound = false;
            yield return Frames(3);
            Assert.That((one.Body.IsShown, one.Picture.enabled), Is.EqualTo((false, true)));
            Object.Destroy(one.Root);
        }

        /// <summary>Everybody who has a picture in a row, for the eye, and how long it takes to make them all.</summary>
        [UnityTest]
        public IEnumerator EverybodyWhoIsPainted_CanBeSeenFromAllSides()
        {
            yield return NewAdventure();
            NeedsTheModel();
            RuntimePlayerSettings.PeopleInTheRound = true;
            var names = new[]
            {
                "art_bard", "art_beggar_fixed", "art_blacksmith", "art_farmer_field", "art_farmer_hand", "art_guard_watchman", "art_healer_bonesetter", "art_healer_herbwife", "art_innkeeper", "art_innkeeper_cook", "art_innkeeper_hostess",
                "art_knight", "art_merchant_broker", "art_merchant_pedlar", "art_noble_elder", "art_noble_lady", "art_priest_abbess", "art_sage", "art_scholar_clerk", "art_scholar_reader", "art_spy", "art_witch",
            };
            Vector3 ahead = Rig.forward, right = Rig.right;
            float asked = Time.realtimeSinceStartup;
            var all = names.Select((name, i) => Put(name, Floor(Rig.position + ahead * (4f + i / 8 * 1.6f) + right * ((i % 8 - 3.5f) * 1.15f)))).ToList();
            yield return Soon(() => all.All(one => one.Body.IsShown), "all of them", 240f);
            Note($"{all.Count} bodies stood there {Time.realtimeSinceStartup - asked:0.0} s after they were asked for");
            for (int side = 0; side < 4; side++)
            {
                for (int frame = 0; frame < 25; frame++)
                {
                    foreach (var one in all) one.Root.transform.position += Quaternion.Euler(0f, side * 90f, 0f) * -ahead * 0.012f;
                    yield return null;
                }
                PlayerRoutes.Picture("everybody-" + side);
            }
            foreach (var one in all) Object.Destroy(one.Root);
        }

        /// <summary>The town as it lives, by day, with pictures and with bodies, and what that costs.</summary>
        [UnityTest]
        [UnityPlatform(exclude = new[] { RuntimePlatform.WindowsEditor })]
        public IEnumerator TheTown_IsFullOfThem()
        {
            yield return NewAdventure();
            NeedsTheModel();
            (int sync, int limit) = (QualitySettings.vSyncCount, Application.targetFrameRate);
            (QualitySettings.vSyncCount, Application.targetFrameRate) = (0, -1);
            RuntimePlayerSettings.PeopleInTheRound = true;
            RuntimeFigureBody[] Near() => Object.FindObjectsByType<RuntimeFigureBody>(FindObjectsSortMode.None).Where(one => Vector3.Distance(one.transform.position, Rig.position) < 20f).ToArray();
            yield return Until(() => Near().Length > 0, "somebody", 900);
            yield return Soon(() => Near().All(one => one.IsShown), "a town of bodies", 240f);
            for (int round = 0; round < 3; round++)
                foreach (bool bodies in new[] { false, true })
                {
                    RuntimePlayerSettings.PeopleInTheRound = bodies;
                    yield return Frames(60);
                    var times = new List<float>();
                    for (int frame = 0; frame < 400; frame++)
                    {
                        float last = Time.realtimeSinceStartup;
                        yield return null;
                        times.Add((Time.realtimeSinceStartup - last) * 1000f);
                    }
                    times.Sort();
                    Note($"{Near().Length} people near by {(bodies ? "in the round" : "as pictures")}, turn {round + 1}: half within {times[200]:0.00} ms, 95 of 100 within {times[380]:0.00} ms");
                    if (round == 0) PlayerRoutes.Picture(bodies ? "town-round" : "town-pictures");
                }
            for (int i = 0; i < 8; i++)
            {
                yield return Face(Rig.position + Quaternion.Euler(0f, 45f, 0f) * Rig.forward * 4f);
                yield return Frames(30);
                PlayerRoutes.Picture("town-" + i);
            }
            (QualitySettings.vSyncCount, Application.targetFrameRate) = (sync, limit);
        }
    }
}
