using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Presentation.Ember.Forge;
using EmberCrpg.Presentation.Ember.Runtime;
using EmberCrpg.Presentation.Ember.UI.Options;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Living;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>FRP-42: animals one cannot see through, and a goat in the round that turns, walks, stops and climbs.</summary>
    public sealed class GoatTests : SceneDriver
    {
        private bool _before;

        [SetUp]
        public void Remember() => _before = RuntimePlayerSettings.AnimalsInTheRound;

        [TearDown]
        public void PutBack() => RuntimePlayerSettings.AnimalsInTheRound = _before;

        private sealed class Goat
        {
            public GameObject Root;
            public SpriteRenderer Figure;
            public BeastTurn Turn;
            public RuntimeBeastBody Body;
        }

        // An animal for the camera alone. What the animals of the town do is not at issue here.
        private static Goat Put(string kind, Vector3 spot, int coat, bool foe = false)
        {
            var goat = new Goat { Root = new GameObject("Shown " + kind) };
            goat.Root.transform.position = spot;
            var picture = new GameObject("Picture");
            picture.transform.SetParent(goat.Root.transform, worldPositionStays: false);
            goat.Figure = picture.AddComponent<SpriteRenderer>();
            RuntimeFigureLight.On(goat.Figure, goat.Root.transform);
            picture.AddComponent<CameraFacingBillboard>();
            goat.Turn = BeastTurn.Attach(picture, kind, Vector3.right);
            RuntimeBeastBody.On(goat.Root, goat.Figure, goat.Turn, kind, coat, foe: foe);
            if (foe) goat.Root.AddComponent<ActorCombatFeedbackView>().Bind(987654321UL, goat.Figure, picture.GetComponent<CameraFacingBillboard>());
            goat.Body = goat.Root.GetComponent<RuntimeBeastBody>();
            return goat;
        }

        private static Vector3 Floor(Vector3 at) => Physics.Raycast(at + Vector3.up * 3f, Vector3.down, out var hit, 8f, ~(1 << 2), QueryTriggerInteraction.Ignore) ? hit.point : at;

        /// <summary>GOAT-01, 02 and 05.</summary>
        [UnityTest]
        public IEnumerator AGoatInTheRound_IsSeenFromEverySide_AndItsFeetStayWhereTheyStand()
        {
            yield return NewAdventure();
            var eye = UnityEngine.Camera.main.transform;
            var middle = Floor(Rig.position + Rig.forward * 3.2f);
            RuntimePlayerSettings.AnimalsInTheRound = false;
            var goat = Put("goat", middle, 6);
            yield return Until(() => goat.Figure.sprite != null, "the figure");
            yield return Frames(30);
            Assert.That((goat.Body.IsShown, goat.Figure.enabled, goat.Turn.Coat), Is.EqualTo((false, true, 0)), "who does not ask for it sees what was always there");
            PlayerRoutes.Picture("goat-0-figure");
            RuntimePlayerSettings.AnimalsInTheRound = true;
            float asked = Time.realtimeSinceStartup;
            yield return Until(() => goat.Body.IsShown, "the body", 1200);
            Note($"the goat has {goat.Body.Faces} faces and stood there {(Time.realtimeSinceStartup - asked) * 1000f:0} ms after it was asked for");
            Assert.That(goat.Figure.enabled, Is.False);

            for (int side = 0; side < 8; side++)
            {
                goat.Turn.LookTo(Quaternion.Euler(0f, side * 45f, 0f) * Vector3.forward);
                yield return Frames(4);
                PlayerRoutes.Picture($"goat-1-side-{side}");
                yield return Frames(4);
            }

            // It walks, runs, turns back and stops. A foot that stands does not slide.
            var across = eye.right;
            across.y = 0f;
            across.Normalize();
            float walked = 0f, slid = 0f, highest = 0f;
            var before = new Vector3[4];
            IEnumerator Go(Vector3 way, float speed, float metres, string name)
            {
                int taken = 0;
                float step = 0f;
                for (float gone = 0f; gone < metres; gone += step)
                {
                    step = speed * Time.deltaTime;
                    goat.Root.transform.position = Floor(goat.Root.transform.position + way * step);
                    yield return null; // its feet were set at the end of the last picture, for the spot it stood on then
                    bool turned = Vector3.Angle(goat.Turn.Heading, way) < 3f && gone > 0.4f;
                    for (int leg = 0; leg < 4; leg++)
                    {
                        var hoof = goat.Body.HoofAt(leg);
                        float up = hoof.y - goat.Root.transform.position.y;
                        highest = Mathf.Max(highest, up);
                        var moved = hoof - before[leg];
                        moved.y = 0f;
                        if (turned && up < 0.004f && moved.magnitude < 0.2f) slid += moved.magnitude;
                        before[leg] = hoof;
                    }
                    if (turned) walked += step;
                    if (name != null && gone > taken * metres / 6f) PlayerRoutes.Picture($"goat-2-{name}-{taken++}");
                }
            }
            goat.Root.transform.position = Floor(middle - across * 1.6f);
            yield return Go(across, 0.8f, 3.2f, "walks");
            yield return Go(-across, 2.1f, 3.2f, "runs-back");
            Note($"it went {walked:0.0} m, its standing feet slid {slid / 4f:0.00} m each, and a foot was lifted {highest * 100f:0} cm at most");
            Assert.That(slid / 4f, Is.LessThan(walked * 0.06f));
            Assert.That(highest, Is.InRange(0.03f, 0.16f));
            yield return new WaitForSeconds(0.6f);
            for (int leg = 0; leg < 4; leg++) Assert.That(goat.Body.HoofAt(leg).y - goat.Root.transform.position.y, Is.InRange(-0.02f, 0.012f), "all four feet on the ground when it stands");
            PlayerRoutes.Picture("goat-3-stands");

            // On a slope its back goes with the ground.
            var ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ramp.transform.position = middle + across * 0.2f + Vector3.up * 0.1f;
            ramp.transform.rotation = Quaternion.LookRotation(across) * Quaternion.Euler(-16f, 0f, 0f);
            ramp.transform.localScale = new Vector3(1.6f, 0.1f, 3.4f);
            ramp.GetComponent<Renderer>().sharedMaterial = goat.Root.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterial; // the one of a primitive is not in the game
            yield return Frames(3);
            goat.Root.transform.position = Floor(middle - across * 1f);
            yield return Go(across, 0.8f, 1.6f, "climbs");
            var back = goat.Root.transform.Find("Body");
            Assert.That(Vector3.Angle(back.up, Vector3.up), Is.InRange(9f, 23f), "it climbs with its back along the slope");
            Object.Destroy(ramp);

            // From afar the figure stands for it, in the same coat, and the switch takes it back at once. It was one animal all the time.
            goat.Root.transform.position = Floor(eye.position + eye.forward * 24f);
            yield return Until(() => !goat.Body.IsShown, "the figure to stand for it", 300);
            Assert.That((goat.Figure.enabled, goat.Turn.Coat), Is.EqualTo((true, 6)));
            goat.Root.transform.position = middle;
            yield return Until(() => goat.Body.IsShown, "the body again", 300);
            RuntimePlayerSettings.AnimalsInTheRound = false;
            yield return Frames(3);
            Assert.That((goat.Body.IsShown, goat.Figure.enabled, goat.Turn.Coat), Is.EqualTo((false, true, 0)));
            Object.Destroy(goat.Root);
        }

        /// <summary>The owner's findings of the evening of 27 December: no animal is a card when one comes near, and neither is a wolf, a
        /// spider or a ghost, alive or dead.</summary>
        [UnityTest]
        public IEnumerator EveryKind_IsABody_ThatWalks_AndAFoeLiesThereWhenItIsDead([Values("rat", "cat", "deer", "wolf", "spider", "ghost")] string kind)
        {
            yield return NewAdventure();
            RuntimePlayerSettings.AnimalsInTheRound = true;
            bool foe = kind == "wolf" || kind == "spider" || kind == "ghost";
            float tall = BeastSculptor.TallOf(kind);
            var eye = UnityEngine.Camera.main.transform;
            var middle = Floor(Rig.position + Rig.forward * (kind == "rat" ? 0.9f : kind == "cat" ? 1.6f : 2.8f));
            yield return LookAt(middle + Vector3.up * tall * 0.4f);
            var one = Put(kind, middle, kind == "cat" ? 4 : 0, foe);
            yield return Until(() => one.Body.IsShown, "the body", 1200);
            Assert.That(one.Figure.enabled, Is.False);
            for (int side = 0; side < 4; side++)
            {
                one.Turn.LookTo(Quaternion.Euler(0f, 30f + side * 90f, 0f) * Vector3.forward);
                yield return Frames(3);
                PlayerRoutes.Picture($"{kind}-side-{side}");
                yield return Frames(3);
            }
            var across = Vector3.ProjectOnPlane(eye.right, Vector3.up).normalized;
            float walked = 0f, slid = 0f, highest = 0f, wide = kind == "rat" ? 0.5f : 1.3f;
            int legs = kind == "ghost" ? 0 : kind == "spider" ? 8 : 4;
            var before = new Vector3[8];
            one.Root.transform.position = Floor(middle - across * wide);
            for (float gone = 0f, step = 0f; gone < wide * 2f; gone += step)
            {
                step = (kind == "rat" ? 0.12f : 0.9f) * Time.deltaTime;
                one.Root.transform.position = Floor(one.Root.transform.position + across * step);
                yield return null;
                if (gone > wide * 0.9f && gone - step <= wide * 0.9f) PlayerRoutes.Picture($"{kind}-walks");
                bool turned = Vector3.Angle(one.Turn.Heading, across) < 3f && gone > wide * 0.4f;
                for (int leg = 0; leg < legs; leg++)
                {
                    var foot = one.Body.HoofAt(leg);
                    float up = foot.y - one.Root.transform.position.y;
                    highest = Mathf.Max(highest, up / tall);
                    var moved = Vector3.ProjectOnPlane(foot - before[leg], Vector3.up).magnitude;
                    if (turned && up < tall * 0.004f && moved < 0.2f) slid += moved / legs;
                    before[leg] = foot;
                }
                if (turned) walked += step;
            }
            Note($"{kind}: {one.Body.Faces} faces, went {walked:0.00} m, a standing foot slid {slid:0.000} m, lifted {highest * 100f:0}% of its height");
            if (legs > 0) Assert.That(slid, Is.LessThan(walked * 0.12f));
            if (foe)
            {
                one.Root.transform.position = middle;
                yield return new WaitForSeconds(2f); // it was set back, and takes that for a long leap
                Assert.That(Vector3.Angle(one.Turn.Heading, Vector3.ProjectOnPlane(eye.position - middle, Vector3.up)), Is.LessThan(8f), "it keeps its eyes on whoever it fights");
                PlayerRoutes.Picture($"{kind}-looks-back");
                yield return Frames(3);
                one.Root.GetComponent<ActorCombatFeedbackView>().Fall();
                yield return Frames(3);
                Assert.That(one.Body.Lies, Is.False, "it falls, it does not lie there at once");
                yield return Until(() => one.Body.Lies, "it to lie there", 200);
                yield return Frames(3);
                var lies = new Mesh();
                one.Root.GetComponentInChildren<SkinnedMeshRenderer>().BakeMesh(lies, useScale: true);
                var spots = lies.vertices.Select(spot => one.Root.GetComponentInChildren<SkinnedMeshRenderer>().transform.TransformPoint(spot).y - middle.y).ToList();
                Note($"dead, it lies between {spots.Min():0.00} and {spots.Max():0.00} m over the ground");
                Assert.That(one.Body.IsShown && !one.Figure.enabled, Is.True, "a body, and no picture on the floor");
                Assert.That(spots.Min(), Is.InRange(-0.12f, 0.1f));
                Assert.That(spots.Max(), Is.LessThan(kind == "spider" ? 0.8f : 0.55f));
                PlayerRoutes.Picture($"{kind}-dead");
                yield return Frames(3);
            }
            Object.Destroy(one.Root);
        }

        /// <summary>ALPHA-01: against black and against white an animal looks the same, except along its edge.</summary>
        [UnityTest]
        public IEnumerator NobodySeesThroughAnAnimal([Values("rat", "cat", "goat", "deer", "wolf")] string kind)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("there is no graphics card here");
            yield return NewAdventure();
            RuntimePlayerSettings.AnimalsInTheRound = false;
            var far = new Vector3(0f, 400f, 0f); // up in the air, with nothing round it
            var shown = Put(kind, far, 1);
            var camera = new GameObject("Eye").AddComponent<UnityEngine.Camera>();
            camera.CopyFrom(UnityEngine.Camera.main);
            camera.tag = "Untagged";
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.enabled = false;
            var screen = new RenderTexture(512, 512, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 1 };
            camera.targetTexture = screen;
            camera.fieldOfView = 40f;
            var picture = new Texture2D(512, 512, TextureFormat.RGBA32, false);
            float high = kind == "rat" ? 0.16f : kind == "cat" ? 0.5f : 1.3f;
            yield return Until(() => shown.Figure.sprite != null, "the figure", 600);
            foreach (float away in new[] { 2f, 6f, 14f })
                foreach (float light in new[] { 1f, 0.12f })
                {
                    camera.transform.position = far + new Vector3(0f, high * 0.6f, -away * Mathf.Max(0.35f, high));
                    camera.transform.LookAt(far + Vector3.up * high * 0.5f);
                    yield return Frames(20);
                    var block = new MaterialPropertyBlock();
                    block.SetTexture("_MainTex", shown.Figure.sprite.texture);
                    block.SetColor("_Color", new Color(light, light, light, 1f));
                    Color32[] Against(Color wall)
                    {
                        shown.Figure.transform.rotation = camera.transform.rotation;
                        shown.Figure.SetPropertyBlock(block);
                        camera.backgroundColor = wall;
                        camera.Render();
                        RenderTexture.active = screen;
                        picture.ReadPixels(new Rect(0, 0, 512, 512), 0, 0);
                        RenderTexture.active = null;
                        return picture.GetPixels32();
                    }
                    var black = Against(Color.black);
                    var white = Against(Color.white);
                    // The rim of a picture is as soft as its own dots are large. From near by one of them covers several of the screen.
                    float metre = 512f / (2f * Mathf.Tan(20f * Mathf.Deg2Rad) * away * Mathf.Max(0.35f, high));
                    int rim = 2 + Mathf.CeilToInt(1.5f * metre / shown.Figure.sprite.pixelsPerUnit);
                    int Through(int x, int y) => x < 0 || y < 0 || x > 511 || y > 511 ? 255 : white[y * 512 + x].g - black[y * 512 + x].g;
                    int body = 0, holes = 0;
                    for (int y = 0; y < 512; y++)
                        for (int x = 0; x < 512; x++)
                        {
                            if (Through(x, y) > 200) continue;
                            body++;
                            bool inside = true;
                            for (int dy = -rim; dy <= rim && inside; dy++) for (int dx = -rim; dx <= rim && inside; dx++) inside = Through(x + dx, y + dy) < 128;
                            if (inside && Through(x, y) > 3) holes++;
                        }
                    Note($"{kind} from {away * Mathf.Max(0.35f, high):0.0} m in light {light}: {body} dots, {holes} one can see through, the rim is {rim} wide");
                    Assert.That(body, Is.GreaterThan(60));
                    Assert.That(holes, Is.LessThanOrEqualTo(body / 400));
                }
            Object.Destroy(shown.Root);
            Object.Destroy(camera.gameObject);
        }

        /// <summary>Two pictures that were begun for animals nobody sees any more must not keep every other kind from being drawn.</summary>
        [UnityTest]
        public IEnumerator WhatWasBegunForSomebodyWhoIsGone_KeepsNobodyWaiting()
        {
            yield return NewAdventure();
            RuntimePlayerSettings.AnimalsInTheRound = false;
            var far = new Vector3(0f, 400f, 0f);
            var gone = new[] { Put("cat", far, 5), Put("rat", far, 5) }; // in coats nobody else wears
            yield return Frames(2);
            foreach (var one in gone) Object.Destroy(one.Root);
            var wolf = Put("wolf", far, 2);
            yield return Until(() => wolf.Figure.sprite != null, "the wolf", 600);
            Object.Destroy(wolf.Root);
        }

        /// <summary>GOAT-04: a herd that walks before the eye, as figures and as bodies in turn, three times, as fast as the computer goes.</summary>
        [UnityTest]
        [UnityPlatform(exclude = new[] { RuntimePlatform.WindowsEditor })]
        public IEnumerator AHerd_CostsLittle([Values(1, 10, 30)] int count)
        {
            yield return NewAdventure();
            (int sync, int limit) = (QualitySettings.vSyncCount, Application.targetFrameRate);
            (QualitySettings.vSyncCount, Application.targetFrameRate) = (0, -1);
            Vector3 ahead = Rig.forward, right = Rig.right;
            var spots = Enumerable.Range(0, count).Select(i => Floor(Rig.position + ahead * (3f + i / 6 * 1.4f) + right * ((i % 6 - 2.5f) * 1.1f))).ToList();
            var herd = spots.Select((spot, i) => Put("goat", spot, i)).ToList();
            var gain = new List<float>();
            for (int round = 0; round < 3; round++)
            {
                float figures = 0f;
                foreach (bool bodies in new[] { false, true })
                {
                    RuntimePlayerSettings.AnimalsInTheRound = bodies;
                    yield return Until(() => herd.All(goat => bodies ? goat.Body.IsShown : goat.Figure.enabled && goat.Figure.sprite != null), "the herd", 3000);
                    var times = new List<float>();
                    float last = Time.realtimeSinceStartup;
                    for (int frame = -60; frame < 600; frame++)
                    {
                        for (int i = 0; i < count; i++) herd[i].Root.transform.position = spots[i] + right * (Mathf.PingPong(Time.time * 0.8f + i, 1.6f) - 0.8f);
                        yield return null;
                        if (frame >= 0) times.Add((Time.realtimeSinceStartup - last) * 1000f);
                        last = Time.realtimeSinceStartup;
                    }
                    times.Sort();
                    float p95 = times[(int)(times.Count * 0.95f)];
                    Note($"{count} goats {(bodies ? "in the round" : "as figures")}, turn {round + 1}: half within {times[times.Count / 2]:0.00} ms, 95 of 100 within {p95:0.00} ms, {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576} MB");
                    if (bodies) gain.Add(p95 - figures); else figures = p95;
                    if (round == 0) PlayerRoutes.Picture($"herd-{count}-{(bodies ? "round" : "figures")}");
                }
            }
            RuntimePlayerSettings.AnimalsInTheRound = false;
            (QualitySettings.vSyncCount, Application.targetFrameRate) = (sync, limit);
            foreach (var goat in herd) Object.Destroy(goat.Root);
            gain.Sort();
            Assert.That(gain[1], Is.LessThan(3f), "in the round it may cost three milliseconds more, not more than that");
        }

        /// <summary>GOAT-03 with the picture model of this computer. In a second start of the game nothing is painted again.</summary>
        [UnityTest]
        public IEnumerator ACoat_PaintedByTheModel_IsPaintedOnce()
        {
            ForgeRuntimeHelpers.EnsureForgeBootstrap();
            yield return Until(() => ForgeLocator.AssetForge != null, "the owner of the models");
            if (!ForgeLocator.AssetForge.IsAvailable()) Assert.Ignore("no picture model here");
            yield return NewAdventure();
            string kept = Path.Combine(Application.persistentDataPath, "forge-cache");
            int Kept() => Directory.Exists(kept) ? Directory.GetFiles(kept, "*.png").Length : 0;
            int before = Kept();
            RuntimePlayerSettings.AnimalsInTheRound = true;
            var herd = new[] { 1, 2, 2, 4 }.Select((coat, i) => Put("goat", Floor(Rig.position + Rig.forward * 3f + Rig.right * ((i - 1.5f) * 1.1f)), coat)).ToList();
            yield return Until(() => herd.All(goat => goat.Body.IsShown), "their bodies", 3000);
            Texture Cloth(Goat goat) => goat.Root.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterial.mainTexture;
            var plain = herd.Select(Cloth).ToList();
            PlayerRoutes.Picture("pelt-plain");
            yield return Frames(3);
            yield return Tap(Keys.iKey); // it paints while the game rests
            float since = Time.realtimeSinceStartup;
            while (herd.Select(Cloth).Zip(plain, (now, then) => now != then).Any(changed => !changed) && Time.realtimeSinceStartup - since < 400f) yield return null;
            Note($"three coats {(Kept() == before ? "from the disk" : "painted")} after {Time.realtimeSinceStartup - since:0.0} s by {ForgeLocator.PictureSource}, {before} files before and {Kept()} after");
            yield return Tap(Keys.escapeKey);
            yield return Frames(20);
            PlayerRoutes.Picture("pelt-painted");
            yield return Frames(3);
            Assert.That(herd.Select(Cloth).Zip(plain, (now, then) => now != then), Has.All.True, "each wears what was painted");
            Assert.That(Cloth(herd[1]), Is.SameAs(Cloth(herd[2])), "two with the same coat share it");
            Assert.That(Kept() - before, Is.EqualTo(3).Or.EqualTo(0), "three pictures for four goats, and in a second start none");
            RuntimePlayerSettings.AnimalsInTheRound = false;
            foreach (var goat in herd) Object.Destroy(goat.Root);
        }

        /// <summary>GOAT-05: the animals of a town are the same ones, whichever way they are shown.</summary>
        [UnityTest]
        public IEnumerator TheAnimalsOfTheWorld_AreTheSame_FigureOrBody()
        {
            yield return NewAdventure();
            string All() => string.Join(";", World.Critters.Select(animal => $"{animal.Id} {animal.Kind} {animal.SiteId}"));
            string before = All();
            var site = Residents.SiteOf(Game.Town.Town);
            var goat = World.Critters.FirstOrDefault(animal => animal.Kind == "goat");
            Assert.That(goat, Is.Not.Null, "a goat somewhere in this world");
            int Shown() => Object.FindObjectsByType<RuntimeAnimal>(FindObjectsSortMode.None).Length;
            int bodies = Shown();
            RuntimePlayerSettings.AnimalsInTheRound = true;
            yield return new WaitForSeconds(1f);
            Assert.That((All(), Shown()), Is.EqualTo((before, bodies)));
            RuntimePlayerSettings.AnimalsInTheRound = false;
            yield return new WaitForSeconds(0.5f);
            Assert.That((All(), Shown()), Is.EqualTo((before, bodies)));
            Assert.That(RuntimeAnimal.CoatOf(5u, 9ul), Is.EqualTo(RuntimeAnimal.CoatOf(5u, 9ul)).And.GreaterThan(0));
        }
    }
}
