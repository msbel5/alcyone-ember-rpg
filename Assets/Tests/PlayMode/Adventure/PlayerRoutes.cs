using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using EmberCrpg.Presentation.Ember.Forge;
using EmberCrpg.Presentation.Ember.UI.InGame;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Diagnostics;
using EmberCrpg.Simulation.Forge;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>
    /// Plays the scene tests in a Windows player that was built with them (-emberWithTests), and measures its frames:
    /// --ember-play "LiveStoryTests.ByTheOath;JourneyTests.*" --ember-play-out folder [--ember-play-fps 30] [--ember-play-pictures].
    /// With a window it uses the real keyboard and mouse, in batch mode or with --ember-play-virtual virtual ones: those play
    /// as fast as the computer can, and in real time (for the models) with --ember-play-fps 30.
    /// </summary>
    public sealed class PlayerRoutes : MonoBehaviour
    {
        private static string s_folder;

        private static readonly FieldInfo Pictures = typeof(ForgeBootstrap).GetField("_pictures", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly FieldInfo Drawing = typeof(LocalPictureForge).GetField("_drawing", BindingFlags.NonPublic | BindingFlags.Instance);

        private readonly Dictionary<string, List<float>> _frames = new Dictionary<string, List<float>>();
        private bool _pictures, _pageWasOpen;
        private int _shots;
        private float _shotDue = -1f;
        private Vector3 _stood;
        private ForgeBootstrap _models;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Begin()
        {
            s_folder = Argument("--ember-play-out");
            if (Argument("--ember-play") != null && s_folder != null) DontDestroyOnLoad(new GameObject("PlayerRoutes", typeof(PlayerRoutes)));
        }

        private static string Argument(string name)
        {
            var all = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(all, name);
            return at < 0 ? null : at + 1 < all.Length ? all[at + 1] : string.Empty;
        }

        public static void Note(string line)
        {
            File.AppendAllText(Path.Combine(s_folder, "routes.txt"), line + "\n");
            Debug.Log("[Route] " + line);
        }

        /// <summary>For the eye. Nothing where nothing is drawn.</summary>
        public static void Picture(string name)
        {
            if (s_folder != null && !Application.isBatchMode)
                ScreenCapture.CaptureScreenshot(Path.Combine(s_folder, $"{Screen.width}x{Screen.height}-{name.Replace(' ', '-').Replace("'", "")}.png"));
        }

        private static string s_film;
        private int _filmed;

        /// <summary>Ten pictures for a second of play into a folder of that name, until null.</summary>
        public static void Film(string name)
        {
            s_film = s_folder == null || Application.isBatchMode || name == null ? null : Path.Combine(s_folder, name);
            if (s_film != null) Directory.CreateDirectory(s_film);
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(s_folder);
            _pictures = Argument("--ember-play-pictures") != null && !Application.isBatchMode;
            if (Argument("--ember-play-fps") is { } rate)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = int.Parse(rate, CultureInfo.InvariantCulture);
            }
            while (SceneManager.GetActiveScene().name != "MainMenu") yield return null;
            yield return new WaitForSecondsRealtime(2f);
            for (int i = 0; SceneDriver.Real && !Application.isFocused; i++)
            {
                if (i == 10) Note("the game never came to the front");
                if (i == 10) Application.Quit(2);
                WindowsHands.ComeBack();
                yield return new WaitForSecondsRealtime(1f);
            }
            Note($"{Application.productName}, {Screen.width}x{Screen.height}, {SystemInfo.graphicsDeviceName}, {QualitySettings.names[QualitySettings.GetQualityLevel()]}, vsync {QualitySettings.vSyncCount}, frame limit {Application.targetFrameRate}, W is key {UnityEngine.InputSystem.Keyboard.current?.wKey.scanCode}");

            int failed = 0;
            foreach (string wanted in Argument("--ember-play").Split(';'))
            {
                var routes = All().Where(r => wanted.EndsWith("*") ? r.Name.StartsWith(wanted.TrimEnd('*')) : r.Name == wanted).ToList();
                if (routes.Count == 0) Note("NO SUCH ROUTE " + wanted);
                if (routes.Count == 0) failed++;
                foreach (var (name, type, method, with) in routes)
                {
                    Note("BEGIN " + name);
                    _frames.Clear();
                    float since = Time.realtimeSinceStartup, played = Time.time;
                    Exception why = null;
                    var test = (SceneDriver)Activator.CreateInstance(type);
                    test.Setup();
                    yield return Walk((IEnumerator)method.Invoke(test, with), e => why = e);
                    if (why != null) Picture(name + "-failed");
                    yield return null;
                    WindowsHands.LetGo();
                    test.TearDown();
                    Note($"{(why == null ? "PASS" : "FAIL")} {name} in {Time.realtimeSinceStartup - since:0} s, {Time.time - played:0} s of play" + (why == null ? "" : ": " + why.Message.Trim() + "\n" + why.StackTrace));
                    Tell();
                    if (why != null) failed++;
                    if (why is WindowsHands.Stopped) goto end;
                }
            }
            end:
            Note(failed == 0 ? "ALL PASSED" : failed + " FAILED");
            Application.Quit(failed);
        }

        // The tests are written for Unity's runner, which steps into every coroutine they hand back.
        private static IEnumerator Walk(IEnumerator route, Action<Exception> ended)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(route);
            while (stack.Count > 0)
            {
                object step;
                try
                {
                    if (!stack.Peek().MoveNext())
                    {
                        stack.Pop();
                        continue;
                    }
                    step = stack.Peek().Current;
                }
                catch (Exception e)
                {
                    ended(e);
                    yield break;
                }
                if (step is IEnumerator inner) stack.Push(inner);
                else yield return step;
            }
        }

        private static IEnumerable<(string Name, Type Class, MethodInfo Method, object[] With)> All() =>
            from type in typeof(SceneDriver).Assembly.GetTypes()
            where type.IsSubclassOf(typeof(SceneDriver)) && !type.IsAbstract
            from method in type.GetMethods()
            where method.GetCustomAttribute<UnityTestAttribute>() != null
            from with in Choices(method)
            select (type.Name + "." + method.Name + (with.Length == 0 ? "" : "(" + string.Join(",", with.Select(value => Convert.ToString(value, CultureInfo.InvariantCulture))) + ")"), type, method, with);

        private static IEnumerable<object[]> Choices(MethodInfo method)
        {
            IEnumerable<object[]> all = new[] { new object[0] };
            foreach (var parameter in method.GetParameters())
                all = from with in all
                      from value in parameter.GetCustomAttributesData().Single().ConstructorArguments
                          .SelectMany(a => a.Value is ReadOnlyCollection<CustomAttributeTypedArgument> many ? many.Select(m => m.Value) : new[] { a.Value })
                      select with.Append(value).ToArray();
            return all;
        }

        private float _seen;

        private void Update()
        {
            if (s_film != null && Time.frameCount % 3 == 0) ScreenCapture.CaptureScreenshot(Path.Combine(s_film, $"{++_filmed:00000}.png"));
            var rig = GameObject.Find("PlayerRig");
            bool page = rig != null && InGameUiController.AnyScreenOpen;
            string what = rig == null ? "loading and menu" : page ? "a page" : RuntimeBattleMirror.Active ? "fight"
                : (rig.transform.position - _stood).sqrMagnitude > 1e-6f ? "walk" : "stand";
            if (rig != null) _stood = rig.transform.position;
            if (_models == null) _models = FindFirstObjectByType<ForgeBootstrap>();
            if (ForgeLocator.TextTurns.PlayerWaits || (_models != null && (bool)Drawing.GetValue(Pictures.GetValue(_models)))) what += ", a model at work";

            float ms = (Time.realtimeSinceStartup - _seen) * 1000f; // by the clock, a covered window has a time of its own
            _seen = Time.realtimeSinceStartup;
            if (!_frames.TryGetValue(what, out var list)) _frames[what] = list = new List<float>();
            list.Add(ms);
            if (ms > 250f && rig != null) Note($"  slow frame: {ms:0} ms, {what}, {SceneManager.GetActiveScene().name}, {Time.timeSinceLevelLoad:0.0} s after the scene was loaded");

            if (!_pictures) return;
            if (page != _pageWasOpen) _shotDue = Time.realtimeSinceStartup + 0.5f;
            _pageWasOpen = page;
            if (_shotDue < 0f || Time.realtimeSinceStartup < _shotDue) return;
            _shotDue = -1f;
            Picture($"{++_shots:000}-{(page ? "page" : "street")}");
        }

        private void Tell()
        {
            foreach (var (what, times) in _frames.OrderBy(f => f.Key).Select(f => (f.Key, f.Value)))
            {
                times.Sort();
                Note($"  {what}: {times.Count} frames, half within {times[times.Count / 2]:0.0} ms, 95 of 100 within {times[(int)(times.Count * 0.95f)]:0.0} ms, slowest {times[times.Count - 1]:0} ms");
            }
            Note($"  memory {ProcessMemory.MegaBytes()} MB, text by {ForgeLocator.TextSource}, pictures by {ForgeLocator.PictureSource}");
        }
    }
}
