using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.Bootstrap;
using EmberCrpg.Presentation.Ember.Forge;
using EmberCrpg.Presentation.Ember.Inputs;
using EmberCrpg.Presentation.Ember.Interaction;
using EmberCrpg.Presentation.Ember.Save;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Presentation.Ember.UI.InGame;
using EmberCrpg.Presentation.Ember.UI.Options;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Interaction;
using EmberCrpg.Simulation.WorldDirector;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>
    /// Plays the real game scene with a virtual keyboard and mouse: turns, walks, presses keys and clicks what is
    /// drawn under the pointer. It writes saves to a folder of its own and is silent. The game runs at thirty frames
    /// for each of its own seconds, as fast as the machine draws them. In a Windows player with a window the same hands
    /// press the real keys and move the real mouse, in real time (see <see cref="PlayerRoutes"/>).
    /// </summary>
    public abstract class SceneDriver : InputTestFixture
    {
        private const string World3D = "GeneratedWorld";
        private static readonly string[] Places = { World3D, "MainMenu", "CharacterCreation" };
        private const float DegreesPerPixel = 0.2f;

        /// <summary>The hands are the real keyboard and mouse. With --ember-play-virtual a window can also be played without them.</summary>
        internal static readonly bool Real = !Application.isEditor && !Application.isBatchMode
            && !Environment.GetCommandLineArgs().Contains("--ember-play-virtual");

        /// <summary>How much of the way to a target the mouse makes in one frame. Windows hands a move over some frames later, so less there.</summary>
        protected static readonly float Eagerness = Real ? 0.25f : 0.4f; // after Real: they are set in this order

        private string _saveMirror;
        private float _sensitivity, _voice, _volume;
        private bool _invert;
        private int _frameRate;
        private readonly HashSet<ButtonControl> _down = new HashSet<ButtonControl>();
        private KeyboardState _board;

        protected Keyboard Keys { get; private set; }
        protected Mouse Pointer { get; private set; }
        protected string Saves { get; private set; }

        protected static DomainSimulationAdapter Game => EmberDomainAdapterLocator.Current as DomainSimulationAdapter;
        protected static WorldState World => Game.World;
        protected static ActorRecord Hero => World.Actors.FirstByRole(ActorRole.Player);
        protected static Transform Rig => GameObject.Find("PlayerRig")?.transform;
        protected static float Yaw => Rig.eulerAngles.y;

        private readonly List<InputDevice> _aside = new List<InputDevice>();

        // The main menu starts the models, also the one a player opens with. Every route begins without them, the first as well.
        private static void StopTheModels()
        {
            foreach (var models in Object.FindObjectsByType<ForgeBootstrap>(FindObjectsSortMode.None)) Object.DestroyImmediate(models.gameObject);
        }

        public override void Setup()
        {
            StopTheModels();
            if (Real)
            {
                Keys = Keyboard.current;
                Pointer = Mouse.current;
            }
            else
            {
                if (Application.isEditor) base.Setup();
                else
                {
                    InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                    // Whoever works at this computer meanwhile moves the real mouse, and that would pull the pointer off every button.
                    foreach (var device in InputSystem.devices.Where(device => device.enabled && (device is Mouse || device is Keyboard)).ToList())
                    {
                        InputSystem.DisableDevice(device);
                        _aside.Add(device);
                    }
                }
                // The input system throws away everything dated between the moments the Editor left edit mode and entered
                // play mode, counted from the start of the Editor. These devices live long after that.
                if (Application.isEditor) currentTime = 1e6;
                Keys = InputSystem.AddDevice<Keyboard>();
                Pointer = InputSystem.AddDevice<Mouse>();
                EmberInput.ResetForTests();
                EmberInput.EnableForTests();
            }
            _down.Clear();
            _board = default;

            Saves = Path.Combine(Path.GetTempPath(), "ember-scene-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Saves);
            _saveMirror = PlayerPrefs.GetString(EmberSaveService.AuditSaveKey, null);
            EmberSaveService.AuditSaveRootOverride = Saves;

            _sensitivity = RuntimePlayerSettings.MouseSensitivity;
            _invert = RuntimePlayerSettings.InvertLook;
            _voice = RuntimePlayerSettings.VoiceVolume;
            _volume = AudioListener.volume;
            RuntimePlayerSettings.MouseSensitivity = 1f;
            RuntimePlayerSettings.InvertLook = false;
            RuntimePlayerSettings.VoiceVolume = 0f;
            AudioListener.volume = 0f;
            _frameRate = Application.targetFrameRate;
            if (!Real && !Environment.GetCommandLineArgs().Contains("--ember-play-fps")) Application.targetFrameRate = -1;
            FrameTime = 1f / 30f;
        }

        public override void TearDown()
        {
            // Also a menu a route ended in: a page that is still open takes the next route's keys for its own.
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (Places.Contains(SceneManager.GetSceneAt(i).name))
                    foreach (var root in SceneManager.GetSceneAt(i).GetRootGameObjects()) Object.DestroyImmediate(root);
            StopTheModels();
            EmberWorldContinuity.Clear();
            EmberWorldGenIntent.Pending = null;
            EmberWorldGenIntent.PlayerPortraitPng = null;
            EmberSaveService.AuditSaveRootOverride = null;
            if (string.IsNullOrEmpty(_saveMirror)) PlayerPrefs.DeleteKey(EmberSaveService.AuditSaveKey);
            else PlayerPrefs.SetString(EmberSaveService.AuditSaveKey, _saveMirror);
            if (Directory.Exists(Saves)) Directory.Delete(Saves, true);
            RuntimePlayerSettings.MouseSensitivity = _sensitivity;
            RuntimePlayerSettings.InvertLook = _invert;
            RuntimePlayerSettings.VoiceVolume = _voice;
            AudioListener.volume = _volume;
            FrameTime = 0f;
            Application.targetFrameRate = _frameRate;
            Time.timeScale = 1f;
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            if (Real) return;
            EmberInput.ResetForTests();
            if (Application.isEditor)
            {
                base.TearDown();
                return;
            }
            InputSystem.RemoveDevice(Keys);
            InputSystem.RemoveDevice(Pointer);
            foreach (var device in _aside) InputSystem.EnableDevice(device);
            _aside.Clear();
        }

        // The fixture's own Set asks Unity's test runner what kind of test this is, and a player has none.
        private static void Send<T>(InputControl<T> control, T value) where T : struct
        {
            using (DeltaStateEvent.From(control, out var change))
            {
                control.WriteValueIntoEvent(value, change);
                InputSystem.QueueEvent(change);
            }
        }

        protected static float FrameTime { set { if (!Real) Time.captureDeltaTime = value; } }

        /// <summary>What a run is worth remembering for, next to its result.</summary>
        protected static void Note(string line)
        {
            if (Application.isEditor) TestContext.WriteLine(line);
            else PlayerRoutes.Note(line);
        }

        // ── the menu ─────────────────────────────────────────────────────────────

        protected static bool InTheMenu => SceneManager.GetActiveScene().name == "MainMenu";

        protected static IEnumerator ToTheMenu()
        {
            if (Application.isEditor) Assume.That(System.Environment.GetCommandLineArgs(), Has.Member("--ember-forge-off").And.Member("--ember-text-off"), "this scene would open the real models");
            SceneManager.LoadScene("MainMenu");
            yield return Until(() => InTheMenu && Shows("Resume"), "the main menu");
            PlayerRoutes.Picture("menu");
        }

        // The wizard's own buttons. An older panel still lies under it. A card has its words in labels.
        protected static Button Choice(string part, int which = 0) => Screen2D.Q("CharCreationRedesign").Query<Button>().ToList()
            .Where(b => Drawn(b) && b.enabledInHierarchy && b.Query<TextElement>().ToList().Any(t => t.text != null && t.text.IndexOf(part, System.StringComparison.OrdinalIgnoreCase) >= 0))
            .ElementAtOrDefault(which);

        // ── the world ────────────────────────────────────────────────────────────

        protected IEnumerator NewAdventure(uint seed = 7u, string start = "crossroads", string classId = "warrior", bool shortAdventure = true)
        {
            EmberWorldGenIntent.Pending = new EmberWorldGenIntent("grim", "survival", start, "Cinder Vey", classId, "the_kiln",
                "neutral_good", "court", new[] { "athletics", "deception", "history" },
                new[] { "MIG=15", "AGI=11", "END=13", "MND=6", "INS=16", "PRE=8" }, seed, 82,
                new[] { "a", "b", "c", "a", "a", "b", "b", "b", "a", "b" }, "{}") { IsShortAdventure = shortAdventure };
            SceneManager.LoadScene(World3D);
            yield return null;
            yield return TheWorldStands();
            yield return Until(() => InGameUiController.ActiveOpeningDismiss != null, "the opening page");
            yield return Tap(Keys.enterKey); // what the BEGIN button does
            yield return Until(() => !InGameUiController.AnyScreenOpen, "the opening page to close");
            yield return Frames(3);
        }

        protected IEnumerator TheWorldStands()
        {
            yield return Until(() => Game != null && Rig != null && Object.FindFirstObjectByType<InGameUiController>() != null, "the world");
            yield return Frames(2);
        }

        protected static TownPlan Plan => TownPlan.At(World.Overland,
            World.Overland.Settlements.First(s => s.Id.Value == Game.CurrentSettlementKey).TilePosition);

        /// <summary>Where a cell of the plan is in the scene.</summary>
        protected static Vector3 Spot(GridPosition planCell) => new Vector3(planCell.X, 0f, planCell.Y);

        protected static float Apart(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        // ── the hand ─────────────────────────────────────────────────────────────

        protected static IEnumerator Frames(int count)
        {
            if (Real) yield return new WaitForSecondsRealtime(count / 30f);
            else for (int i = 0; i < count; i++) yield return null;
        }

        protected static IEnumerator Until(Func<bool> done, string what, int frames = 900)
        {
            float since = Time.realtimeSinceStartup; // some pages count the seconds on the wall, and a frame here is over in a few milliseconds
            for (int i = 0; (Real ? Time.realtimeSinceStartup - since < frames / 30f : i < frames) || Time.realtimeSinceStartup - since < 10f; i++)
            {
                if (done()) yield break;
                yield return null;
            }
            Assert.Fail($"waited in vain for {what}. On screen: {Everything}");
        }

        /// <summary>Puts a key or a mouse button down and leaves it there. The fixture's own Press sends a key with
        /// its neighbours as they were a frame ago, so of two keys in one frame only the last would arrive.</summary>
        protected new void Press(ButtonControl button) => Hold(button, true);

        protected new void Release(ButtonControl button) => Hold(button, false);

        protected void Hold(ButtonControl button, bool down)
        {
            if (down ? !_down.Add(button) : !_down.Remove(button)) return;
            if (Real) WindowsHands.Press(button, down);
            else if (button is KeyControl key)
            {
                _board.Set(key.keyCode, down);
                InputSystem.QueueStateEvent(Keys, _board);
            }
            else Send(button, down ? 1f : 0f);
        }

        protected void LetGo()
        {
            foreach (var button in _down.ToList()) Release(button);
        }

        protected IEnumerator Tap(ButtonControl key)
        {
            Press(key);
            yield return null;
            for (int i = 0; Real && i < 30 && !key.isPressed; i++) yield return null; // Windows hands it over a frame or two later
            Assert.That(key.isPressed, key.name + " reached the keyboard");
            Release(key);
            yield return null;
            for (int i = 0; Real && i < 30 && key.isPressed; i++) yield return null;
        }

        /// <summary>Moves the mouse by that many pixels, all in one frame.</summary>
        protected void Nudge(float right, float up = 0f)
        {
            if (Real) WindowsHands.Move(right, up);
            else Send(Pointer.delta, new Vector2(right, up));
        }

        protected void Steer(Vector3 spot)
        {
            var to = spot - Rig.position;
            float off = Mathf.DeltaAngle(Yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
            Nudge(Mathf.Clamp(off * Eagerness / DegreesPerPixel, -250f, 250f));
            Walk(Mathf.Abs(off) < 50f);
        }

        protected IEnumerator Face(Vector3 spot)
        {
            Walk(false);
            for (int i = 0; i < 90; i++)
            {
                var to = spot - Rig.position;
                float off = Mathf.DeltaAngle(Yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
                if (Mathf.Abs(off) < 1f) yield break;
                Nudge(off * Eagerness / DegreesPerPixel);
                yield return null;
            }
        }

        /// <summary>Until the crosshair is on it: turned and tilted as a hand with a mouse does it.</summary>
        protected IEnumerator LookAt(Vector3 spot)
        {
            yield return Face(spot);
            var eye = Rig.GetComponentInChildren<UnityEngine.Camera>().transform;
            for (int i = 0; i < 90; i++)
            {
                var to = spot - eye.position;
                float off = Mathf.DeltaAngle(eye.eulerAngles.y, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg), now = Mathf.DeltaAngle(0f, eye.eulerAngles.x);
                float tilt = now + Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
                if (Mathf.Abs(off) < 0.6f && Mathf.Abs(tilt) < 0.6f) break;
                Nudge(Mathf.Clamp(off * 2f, -120f, 120f), Mathf.Clamp(tilt * 2f, -120f, 120f));
                yield return null;
            }
            yield return Frames(6);
        }

        private void Walk(bool on) => Hold(Keys.wKey, on);

        /// <summary>Holds W and steers with the mouse, along the way the town's own people would take.</summary>
        protected IEnumerator WalkTo(Vector3 goal, float near = 0.6f, Func<bool> stop = null) => Follow(Route(goal), near, stop, () => Route(goal));

        protected IEnumerator Follow(IReadOnlyList<Vector3> path, float near = 0.6f, Func<bool> stop = null, Func<IReadOnlyList<Vector3>> anew = null)
        {
            const float seconds = 90f;
            float left = seconds, stuck = 0f;
            var last = Rig.position;
            for (int i = 0; i < path.Count; i++)
            {
                bool end = i == path.Count - 1;
                while (Apart(Rig.position, path[i]) > (end ? near : 0.45f))
                {
                    if (stop != null && stop())
                    {
                        Walk(false);
                        yield break;
                    }
                    if (ShutDoorOnTheWay(path, i, out bool brushes) is { } door)
                    {
                        if (brushes) break; // the next step only cuts the corner of a doorway: one walks past
                        yield return OpenDoor(door, $" on the way from {Rig.position} to {path[path.Count - 1]}");
                        left = seconds;
                    }
                    Steer(path[i]);
                    yield return null;
                    left -= Real ? Time.unscaledDeltaTime : Time.captureDeltaTime; // also runs while an open page stops the clock
                    stuck = Apart(Rig.position, last) > 0.02f ? 0f : stuck + Time.deltaTime;
                    last = Rig.position;
                    if (stuck > 1.5f) // somebody stands in the way
                    {
                        stuck = 0f;
                        yield return Sidestep();
                        if (anew != null) // the step may have led through a door
                        {
                            path = anew();
                            i = -1;
                            break;
                        }
                    }
                    if (left <= 0f)
                    {
                        Walk(false);
                        Assert.Fail($"never reached {path[path.Count - 1]}: stuck at {Rig.position} before {path[i]}, touching {Touching()}, "
                            + $"ahead {Ahead(path[i] - Rig.position)}, on the way {string.Join(" ", path.Skip(Mathf.Max(0, i - 4)))}. Prompt '{EmberPlayerInteractRaycaster.Prompt}'. On screen: {Everything}");
                    }
                }
            }
            Walk(false);
            yield return Frames(8); // to come to a stand
        }

        // One that the next steps lead through, not one they lead past.
        private static RuntimeDoorView ShutDoorOnTheWay(IReadOnlyList<Vector3> path, int next, out bool brushes)
        {
            brushes = false;
            var way = path[next] - Rig.position;
            way.y = 0f;
            if (way.sqrMagnitude < 0.01f || !Physics.CapsuleCast(Rig.position + Vector3.up * 0.4f, Rig.position + Vector3.up * 1.5f, 0.3f, way.normalized, out var hit, 0.7f, ~(1 << 2), QueryTriggerInteraction.Ignore)) return null;
            var door = hit.collider.GetComponentInParent<RuntimeDoorView>();
            if (door == null) return null;
            Vector3 outward = door.Outward, doorway = door.Doorway;
            float Side(Vector3 spot) => Vector3.Dot(spot - doorway, outward);
            bool Within(Vector3 spot) => new Vector2(spot.x - doorway.x, spot.z - doorway.z).magnitude < 1.2f;
            float here = Side(Rig.position);
            bool through = false; // the way crosses the threshold, and then goes on into the house
            for (int i = next; i < Mathf.Min(next + 5, path.Count); i++)
            {
                var from = i == next ? Rig.position : path[i - 1];
                float before = Side(from), after = Side(path[i]);
                if (before * after < 0f) through = after * here < 0f && Within(Vector3.Lerp(from, path[i], before / (before - after)));
                if (through && Mathf.Abs(after) > 0.6f) return door;
            }
            brushes = Side(path[next]) * here <= 0f && next < path.Count - 1;
            return brushes ? door : null;
        }

        /// <summary>The people of this house have asked the player in and left the door on the latch. For routes that are about
        /// its rooms and not about its people.</summary>
        protected static void AskedInto(int house)
        {
            var id = TownThings.DoorOf(Game.Town, house);
            var state = World.Fixtures.Touch(id);
            state.Locked = false;
            state.Keeper = Household.KeeperOf(World, Game.Town, house)?.Id ?? default;
            World.HousePermits.Add(new HousePermit { House = id.HouseKey, Guest = Hero.Id, GivenBy = state.Keeper, UntilMinutes = World.Time.TotalMinutes + 24 * 60 });
        }

        /// <summary>What anybody does before a shut door: look at it and press the key it names. A stranger's door is knocked on
        /// first, and asking to come in is one roll.</summary>
        protected IEnumerator OpenDoor(RuntimeDoorView door, string where = "")
        {
            Walk(false);
            string seen = null;
            for (int i = 0; i < 6 && door.IsShut; i++)
            {
                yield return Face(door.Doorway);
                yield return Frames(5);
                seen = EmberPlayerInteractRaycaster.Prompt + EmberPlayerInteractRaycaster.Hint;
                yield return Tap(Keys.eKey);
                yield return Frames(5);
                if (Shows("DO IT")) yield return Click("DO IT");
                if (!Free) yield return Tap(Keys.escapeKey);
                yield return Frames(5);
            }
            yield return Until(() => door.IsOpen, $"the door at {door.Doorway}{where} to open; the key said '{seen}', and then {Everything}", 60);
        }

        private IEnumerator Sidestep()
        {
            Press(Keys.dKey);
            yield return Frames(12);
            Release(Keys.dKey);
            yield return null;
        }

        private static List<Vector3> Route(Vector3 goal)
        {
            var origin = Game.BillboardOriginCell();
            GridPosition Cell(Vector3 p) => origin.Translate(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z));
            var way = new List<Vector3>();
            var at = Cell(Rig.position);
            // Whoever was pushed against a wall begins on their own side of it.
            if (!((IWorldNavigability)World).IsWalkable(at) && Game.Town is { } town)
            {
                int side = town.Plan.HouseAt(Rig.position.x, Rig.position.z);
                var beside = Enumerable.Range(0, 9).Select(i => at.Translate(i % 3 - 1, i / 3 - 1)).Where(cell => ((IWorldNavigability)World).IsWalkable(cell) && town.HouseOf(cell) == side)
                    .OrderBy(cell => Apart(new Vector3(cell.X - origin.X, 0f, cell.Y - origin.Y), Rig.position)).ToList();
                if (beside.Count > 0) way.Add(new Vector3((at = beside[0]).X - origin.X, 0f, at.Y - origin.Y));
            }
            var to = Cell(goal);
            int radius = ((IWorldNavigability)World).IsWalkable(to) ? 0 : 1; // beside a thing nobody can enter
            for (int i = 0; i < 400; i++)
            {
                var step = MovementService.RouteToward(at, to, World, radius);
                if (step.Outcome == MovementStepOutcome.NoRoute) Assert.Fail($"no way from {at} to {to}");
                if (!step.Moved) break;
                if (MovementService.CornerBetween(at, step.Position, World) is { } corner) way.Add(new Vector3(corner.X - origin.X, 0f, corner.Y - origin.Y)); // as everybody goes round a post
                at = step.Position;
                way.Add(new Vector3(at.X - origin.X, 0f, at.Y - origin.Y));
            }
            if (radius == 0 && way.Count > 0 && at.Equals(to)) way.RemoveAt(way.Count - 1); // the last cell is the goal itself
            way.Add(goal);
            return way;
        }

        /// <summary>The nearest place to stand within reach of a thing that may itself be solid.</summary>
        protected static Vector3 Beside(Vector3 thing, float reach)
        {
            var origin = Game.BillboardOriginCell();
            var around = Enumerable.Range(-3, 7).SelectMany(x => Enumerable.Range(-3, 7).Select(z => new Vector3(Mathf.Round(thing.x) + x, 0f, Mathf.Round(thing.z) + z)))
                .Where(s => Apart(s, thing) < reach && ((IWorldNavigability)World).IsWalkable(origin.Translate((int)s.x, (int)s.z)) && Touching(s + Vector3.up * (Rig.position.y + 0.05f)) == "nothing"
                    && Reached(s))
                .OrderBy(s => Apart(s, Rig.position)).ToList();
            Assert.That(around, Is.Not.Empty, $"nowhere to stand within {reach} m of {thing}");
            return around[0];
        }

        // The bare ground behind the walls of a delve is walkable too, but there is no way to it.
        private static bool Reached(Vector3 spot)
        {
            var origin = Game.BillboardOriginCell();
            GridPosition Cell(Vector3 p) => origin.Translate(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z));
            return MovementService.RouteToward(Cell(Rig.position), Cell(spot), World, 0).Outcome != MovementStepOutcome.NoRoute;
        }

        protected IEnumerator Near(Vector3 thing, float reach) => WalkTo(Beside(thing, reach), 0.3f);

        /// <summary>What the body would walk into on its next steps.</summary>
        protected static string Ahead(Vector3 way, float metres = 1f)
        {
            way.y = 0f;
            return Physics.CapsuleCast(Rig.position + Vector3.up * 0.4f, Rig.position + Vector3.up * 1.5f, 0.33f, way.normalized, out var hit, metres,
                ~(1 << 2), QueryTriggerInteraction.Ignore) ? $"{hit.collider.name} at {hit.point}" : "nothing";
        }

        protected static string Touching() => Touching(Rig.position);

        /// <summary>What a body standing there would be inside of.</summary>
        protected static string Touching(Vector3 feet, float slack = 0.03f)
        {
            var hits = Physics.OverlapCapsule(feet + Vector3.up * (0.35f + slack), feet + Vector3.up * 1.5f, 0.35f - slack,
                ~(1 << 2), QueryTriggerInteraction.Ignore).Where(h => (h.excludeLayers & (1 << 2)) == 0).ToList(); // the living let one pass
            return hits.Count == 0 ? "nothing" : string.Join(", ", hits.Select(h => h.name));
        }

        // ── the screens ──────────────────────────────────────────────────────────

        protected static VisualElement Screen2D
        {
            get
            {
                var game = Object.FindFirstObjectByType<InGameUiController>();
                return (game != null ? game.GetComponent<UIDocument>() : Object.FindFirstObjectByType<UIDocument>()).rootVisualElement; // or the main menu
            }
        }

        protected static bool Drawn(VisualElement element)
        {
            for (var e = element; e != null; e = e.parent)
                if (e.resolvedStyle.display == DisplayStyle.None || e.resolvedStyle.visibility == Visibility.Hidden || e.resolvedStyle.opacity < 0.05f)
                    return false;
            return element.worldBound.width > 1f && element.worldBound.height > 1f;
        }

        protected static List<TextElement> Texts(string part) => Screen2D.Query<TextElement>().ToList()
            .Where(t => t.text != null && t.text.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0 && Drawn(t)).ToList();

        protected static bool Shows(string part) => Texts(part).Count > 0;

        protected static bool Free => !InGameUiController.AnyScreenOpen;

        /// <summary>The page on top, or null while none covers the street.</summary>
        protected static VisualElement Page()
        {
            var stage = Screen2D.Q("InGameStage");
            return stage.Children().LastOrDefault(e => Drawn(e) && e.worldBound.height > stage.worldBound.height - 4f
                && (e.pickingMode == PickingMode.Position || e.Q("IgModalOverlay") != null));
        }

        /// <summary>Opens the map, picks the place in its list and takes the road.</summary>
        protected IEnumerator TravelTo(ulong place)
        {
            string name = World.Overland.Settlements.First(s => s.Id.Value == place).Name;
            if (!Shows("World Map"))
            {
                yield return Tap(Keys.mKey);
                yield return Until(() => Shows("World Map"), "the map");
            }
            yield return Click(name);
            var before = Rig; // a day on the road can be over before the button is up again
            yield return Click("TRAVEL ·");
            yield return Until(() => Rig != before && Game != null && Game.CurrentSettlementKey == place, "the arrival in " + name, 3000);
            yield return TheWorldStands();
            yield return Until(() => Free || InGameUiController.ActiveOpeningDismiss != null, "the road to end"); // the story may close here
        }

        /// <summary>Walks up to somebody and presses the interact key once.</summary>
        protected IEnumerator TalkTo(ActorId who)
        {
            for (int attempt = 0; attempt < 12; attempt++)
            {
                var view = ActorView.Shown.FirstOrDefault(v => v.HasDomainActorId && v.DomainActorId.Equals(who));
                Assert.That(view, Is.Not.Null, World.Actors.Get(who).Name + " is not to be seen");
                var at = view.transform.position;
                bool walled = Physics.Linecast(Rig.position + Vector3.up * 1.5f, at + Vector3.up, out var between, ~(1 << 2), QueryTriggerInteraction.Ignore)
                    && between.collider.GetComponentInParent<ActorView>() == null; // near, but on the other side of a wall
                if (Apart(at, Rig.position) > 2.2f || walled)
                {
                    yield return WalkTo(at, walled ? 0.9f : 1.8f);
                    continue; // they may have gone on meanwhile
                }
                yield return Face(at);
                yield return Frames(4); // the prompt follows a moment later
                if (!EmberPlayerInteractRaycaster.Prompt.EndsWith(World.Actors.Get(who).Name))
                {
                    // Nobody speaks across the threshold of their house. Otherwise something else is in front of them, and
                    // where a step aside does not help one walks up close.
                    yield return EmberPlayerInteractRaycaster.Prompt.Length == 0 || attempt % 3 == 2 ? WalkTo(at, 0.9f) : Sidestep();
                    continue;
                }
                yield return Tap(Keys.eKey);
                yield return Frames(3);
                if (Shows("FAREWELL") || Shows("CLOSE")) yield break;
            }
            var there = ActorView.Shown.FirstOrDefault(v => v.HasDomainActorId && v.DomainActorId.Equals(who));
            Assert.Fail($"{World.Actors.Get(who).Name} never answered at {there?.transform.position}. The player stands at {Rig.position}, ahead {Ahead(Rig.forward, 3f)}. "
                + $"Prompt: '{EmberPlayerInteractRaycaster.Prompt}'. On screen: {Everything}");
        }

        protected static string Everything => string.Join(" | ", Screen2D.Query<TextElement>().ToList()
            .Where(t => !string.IsNullOrWhiteSpace(t.text) && Drawn(t)).Select(t => t.text));

        /// <summary>Clicks the button with that text where it is drawn. Fails when something else lies on top of it.</summary>
        protected IEnumerator Click(string text)
        {
            var target = Texts(text).OrderBy(t => t.text.Length).Select(Clickable).FirstOrDefault(e => e != null);
            Assert.That(target, Is.Not.Null, $"no button says '{text}'. On screen: {Everything}");
            yield return Click(target);
        }

        protected IEnumerator Click(VisualElement target)
        {
            yield return ScrollTo(target);
            var at = target.worldBound.center;
            var hit = target.panel.Pick(at);
            bool through = target.pickingMode == PickingMode.Ignore && hit != null && hit.Contains(target); // a plain label lets the click through to its card
            Assert.That(hit != null && (hit == target || target.Contains(hit) || through), Is.True, $"'{Name(target)}' at {at} is covered by '{Name(hit)}'");
            yield return HandTo(at);
            yield return Tap(Pointer.leftButton);
            yield return Frames(1);
        }

        /// <summary>Puts words into the field of the page. Real hands write them letter by letter.</summary>
        protected IEnumerator Write(string words)
        {
            var field = Page().Q<TextField>();
            if (!Real) field.value = words;
            else
            {
                yield return Click(field);
                foreach (char letter in words)
                {
                    WindowsHands.Type(letter);
                    yield return null;
                }
                yield return Until(() => field.value == words, "the words in the field");
            }
        }

        /// <summary>Puts the free cursor on a spot of the screen, counted from its upper left corner.</summary>
        protected void PointAt(Vector2 at)
        {
            if (!Real) Send(Pointer.position, new Vector2(at.x, Screen.height - at.y));
            else if (UnityEngine.Cursor.lockState != CursorLockMode.Locked) WindowsHands.PointAt(at);
        }

        // What lies below the edge of a page is brought up with the wheel.
        private IEnumerator ScrollTo(VisualElement target)
        {
            var page = target.GetFirstAncestorOfType<ScrollView>();
            if (page == null) yield break;
            for (int i = 0; i < 60; i++)
            {
                var window = page.contentViewport.worldBound;
                float off = target.worldBound.center.y - window.center.y;
                if (Mathf.Abs(off) < window.height / 2f - 2f) yield break;
                yield return HandTo(window.center);
                Wheel(off > 0f ? -1 : 1);
                yield return null;
                yield return null;
            }
            Assert.Fail($"'{Name(target)}' cannot be scrolled into view: it is at {target.worldBound} and the window at {page.contentViewport.worldBound}, {page.scrollOffset.y} of {page.verticalScroller.highValue} down");
        }

        /// <summary>One notch of the wheel for one.</summary>
        protected void Wheel(int notches)
        {
            if (Real) WindowsHands.Scroll(notches);
            else Send(Pointer.scroll, new Vector2(0f, notches));
        }

        // A hand needs a moment between arriving and pressing. On a fast screen the next picture is seven milliseconds later.
        private IEnumerator HandTo(Vector2 at)
        {
            PointAt(at);
            if (Real) yield return new WaitForSecondsRealtime(0.06f);
            else yield return null;
        }

        private static string Name(VisualElement e) => e == null ? "nothing" : (e as TextElement)?.text ?? e.name + " " + e.GetType().Name;

        private static VisualElement Clickable(VisualElement e)
        {
            for (; e != null; e = e.parent)
                if (e is Button button && button.enabledInHierarchy) return button;
            return null;
        }
    }
}
