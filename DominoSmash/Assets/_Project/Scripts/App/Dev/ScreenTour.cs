#if UNITY_EDITOR || DEVELOPMENT_BUILD || DS_SCREEN_TOUR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using DominoSmash.Gameplay;
using DominoSmash.Levels;
using DominoSmash.Meta;
using DominoSmash.UI;
using UnityEngine;

namespace DominoSmash.App
{
    /// <summary>
    /// Walks through every screen and modal of the game through the same app-flow calls the buttons use, stopping at
    /// each one for a caller-supplied step (a screenshot, a layout check). Shared by <see cref="ScreenTour"/> and the
    /// layout tests. Screens that only some UI versions have are found by name, so the walk works on older UIs too.
    /// </summary>
    public sealed class ScreenWalk
    {
        private readonly AppRoot _app;
        private readonly Func<string, float, IEnumerator> _atScreen;
        private readonly Action<string> _problem;

        /// <param name="atScreen">Called at each screen with its name and how long to let it settle first.</param>
        /// <param name="problem">Called when the walk cannot reach a screen.</param>
        public ScreenWalk(AppRoot app, Func<string, float, IEnumerator> atScreen, Action<string> problem)
        {
            _app = app;
            _atScreen = atScreen;
            _problem = problem;
        }

        private UiRouter Router => _app.Ui.Router;

        private IEnumerator At(string name, float settle = 1.2f)
        {
            return _atScreen(name, settle);
        }

        public IEnumerator Run()
        {
            if (!(Router.Current is ConsentScreen) && !(Router.Current is HomeScreen))
            {
                Router.CloseAllModals();
                _app.ExitToHome();
            }

            // A first run starts with the privacy choices, then home with the daily gift.
            yield return WaitFor(() => Router.Current is ConsentScreen || Router.Current is HomeScreen, 20f, "first screen");
            if (Router.Current is ConsentScreen)
            {
                yield return At("Consent");
                _app.SetConsent(false, false, false);
                ConsentScreen consent = Router.Get<ConsentScreen>();
                Action done = consent.Completed;
                consent.Completed = null;
                done?.Invoke();
            }

            yield return WaitFor(() => Router.Current is HomeScreen, 10f, "home");
            yield return Wait(0.6f);
            if (Router.TopModal is DailyRewardModal)
            {
                yield return At("DailyReward");
                Router.CloseAllModals();
            }

            yield return At("Home");

            Router.Show<WorldMapScreen>();
            yield return At("WorldMap");
            Router.Get<LevelSelectScreen>().World = 1;
            Router.Show<LevelSelectScreen>();
            yield return At("LevelSelect");
            Router.Show<SettingsScreen>();
            yield return At("Settings");
            Router.Show<ShopScreen>();
            yield return At("Shop");
            Router.Show<AchievementsScreen>();
            yield return At("Achievements");
            Router.Show<CreditsScreen>();
            yield return At("Credits");

            Router.Show<HomeScreen>();
            yield return Wait(0.8f);
            Router.Get<ConfirmModal>().Ask("Quit game?", "Your progress is saved.", "Quit", () => { });
            yield return At("Confirm");
            Router.CloseAllModals();
            Router.Get<SimulatedAdModal>().Present(AdFormat.Rewarded, "screen_tour", ok => { });
            yield return At("SimulatedAd", 1.0f);
            Router.CloseAllModals();

            yield return Gameplay();
            yield return Endless();

            Router.Show<SplashScreen>();
            Router.Get<SplashScreen>().SetProgress(0.62f, "Loading levels...");
            yield return At("Splash", 1.6f);
        }

        private IEnumerator Gameplay()
        {
            string first = _app.Catalog.OrderedLevelIds()[0];
            _app.PlayCampaignLevel(first);
            yield return BeginLevel("LevelStart");
            LevelSession session = _app.Session;
            SolutionDefinition solution = session.Level.solution;
            if (solution != null && solution.hasSolution) session.Aim.Set(solution.yaw, solution.pitch, solution.power);
            session.RefreshPreview();
            yield return At("Hud", 1.4f);

            if (ShowByName("LevelInfoModal"))
            {
                _app.SetPaused(true);
                yield return At("LevelInfo");
                Router.CloseAllModals();
                _app.SetPaused(false);
            }

            _app.SetPaused(true);
            Router.Show<PauseModal>();
            yield return At("Pause");
            Router.CloseAllModals();
            _app.SetPaused(false);
            yield return Wait(0.4f);

            _app.Fire();
            yield return At("HudReaction", 1.1f);
            yield return WaitFor(() => Router.Current is VictoryScreen || Router.Current is FailureScreen, 60f, "result of the recorded solution");
            yield return At(Router.Current is VictoryScreen ? "Victory" : "Failure-unexpected", 3.2f);

            for (int attempt = 0; attempt < 4; attempt++)
            {
                _app.RetryLevel();
                yield return BeginLevel(null);
                yield return MissAll(attempt);
                yield return WaitFor(() => Router.Current is VictoryScreen || Router.Current is FailureScreen, 60f, "result of a missed shot");
                if (Router.Current is FailureScreen) break;
            }

            if (Router.Current is FailureScreen) yield return At("Failure", 1.6f);
            else _problem("No missed shot found for the failure screen");
        }

        private IEnumerator Endless()
        {
            _app.StartEndless();
            yield return Wait(0.6f);
            Router.CloseAllModals();
            yield return ReachAiming();
            yield return MissAll(0);
            yield return WaitFor(() => Router.Current is FailureScreen || Router.Current is VictoryScreen, 60f, "endless result");
            if (Router.Current is FailureScreen)
            {
                yield return At("Failure-Endless", 1.6f);
                _app.EndEndless();
                yield return WaitFor(() => Router.Current is EndlessSummaryScreen, 10f, "endless summary");
                yield return At("EndlessSummary", 2.2f);
            }
            else
            {
                _problem("The endless shot did not miss; no endless summary captured");
            }
        }

        /// <summary>Aims well away from the level so the shot misses (different corners on each try).</summary>
        private IEnumerator MissAll(int attempt)
        {
            LevelSession session = _app.Session;
            float end = Time.realtimeSinceStartup + 25f;
            while (session.IsPlaying && session.ShotsUsed < session.ShotsAvailable && Time.realtimeSinceStartup < end)
            {
                if (session.CanLaunch)
                {
                    AimAway(session, attempt);
                    _app.Fire();
                }
                yield return null;
            }
        }

        private static void AimAway(LevelSession session, int attempt)
        {
            CannonDefinition c = session.Level.cannon;
            float yaw = attempt % 2 == 0 ? c.maxYaw : c.minYaw;
            float pitch = attempt < 2 ? c.maxPitch : c.minPitch;
            session.Aim.Set(yaw, pitch, session.Aim.Power);
            session.RefreshPreview();
        }

        /// <summary>Gets a freshly started level to aiming, passing the level-start card where the UI has one.</summary>
        internal IEnumerator BeginLevel(string cardShot)
        {
            yield return Wait(0.6f);
            if (Router.TopModal != null && Router.TopModal.GetType().Name == "LevelStartModal")
            {
                if (cardShot != null) yield return At(cardShot);
                MethodInfo confirm = typeof(AppRoot).GetMethod("ConfirmLevelStart", BindingFlags.Public | BindingFlags.Instance);
                confirm?.Invoke(_app, null);
            }

            yield return ReachAiming();
        }

        private IEnumerator ReachAiming()
        {
            float deadline = Time.realtimeSinceStartup + 30f;
            while (_app.Session.State != SessionState.Aiming && Time.realtimeSinceStartup < deadline)
            {
                if (_app.Session.State == SessionState.Intro) _app.Session.SkipIntro();
                yield return null;
            }

            if (_app.Session.State != SessionState.Aiming) _problem("Aiming was not reached (state " + _app.Session.State + ")");
            yield return Wait(0.5f);
        }

        private bool ShowByName(string typeName)
        {
            Type type = typeof(UiScreen).Assembly.GetType("DominoSmash.UI." + typeName);
            if (type == null) return false;
            MethodInfo show = typeof(UiRouter).GetMethod("Show")?.MakeGenericMethod(type);
            show?.Invoke(Router, null);
            return show != null;
        }

        public static IEnumerator Wait(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        private IEnumerator WaitFor(Func<bool> condition, float timeout, string what)
        {
            float deadline = Time.realtimeSinceStartup + timeout;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            if (!condition()) _problem("Timed out waiting for " + what + " (showing " + (Router.Current != null ? Router.Current.GetType().Name : "none") + ")");
        }
    }

    /// <summary>
    /// Development builds, and builds made with -screenTour (BuildScripts), only: visits every screen of the game on a
    /// fresh, throwaway save, saves a screenshot of each, then quits. Used for before/after comparisons and for
    /// checking layouts at several window shapes:
    /// <code>DominoSmash.exe -screen-width 540 -screen-height 960 -screen-fullscreen 0 -ds-screen-tour D:\shots\phone</code>
    /// Optional: <c>-ds-safe-area left,top,right,bottom</c> (screen pixels cut off by a notch or home indicator);
    /// <c>-ds-tour-aim</c> adds the aim view of the first, middle and last level of every world (camera checks).
    /// Where the UI has a layout audit, every screenshot is also checked and problems are listed in tour.txt.
    /// </summary>
    public sealed class ScreenTour : MonoBehaviour
    {
        private const string TourArg = "-ds-screen-tour";
        private const string SafeArg = "-ds-safe-area";
        private const string AimArg = "-ds-tour-aim";

        private static string _outputDir;
        private readonly StringBuilder _log = new StringBuilder();
        private AppRoot _app;
        private int _index;
        private int _problems;
        private int _layoutIssues;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BeforeBoot()
        {
            _outputDir = ArgValue(TourArg);
            if (string.IsNullOrEmpty(_outputDir)) return;
            _outputDir = Path.GetFullPath(_outputDir);
            Directory.CreateDirectory(_outputDir);
            // A fresh save in a folder of the tour's own: first-run screens appear, the player's data is never touched.
            string data = Path.Combine(_outputDir, "tour-data");
            if (Directory.Exists(data)) Directory.Delete(data, true);
            Directory.CreateDirectory(data);
            AppRoot.DataRootOverride = data;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AfterBoot()
        {
            if (string.IsNullOrEmpty(_outputDir)) return;
            var go = new GameObject("ScreenTour");
            DontDestroyOnLoad(go);
            go.AddComponent<ScreenTour>();
        }

        private static string ArgValue(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            }

            return null;
        }

        private IEnumerator Start()
        {
            // Keep touring when the window loses focus (someone clicks elsewhere), and stay silent.
            Application.runInBackground = true;
            AudioListener.volume = 0f;
            Log("Window " + Screen.width + "x" + Screen.height + ", safe area " + Screen.safeArea);
            ApplySafeAreaOverride();
            float deadline = Time.realtimeSinceStartup + 120f;
            while ((_app == null || !_app.IsBooted) && Time.realtimeSinceStartup < deadline)
            {
                if (_app == null) _app = FindAnyObjectByType<AppRoot>();
                yield return null;
            }

            if (_app == null || !_app.IsBooted)
            {
                Problem("The game did not boot within 120 s");
                Finish();
                yield break;
            }

            var walk = new ScreenWalk(_app, Shot, Problem);
            yield return walk.Run();
            if (Array.IndexOf(Environment.GetCommandLineArgs(), AimArg) >= 0) yield return AimGallery(walk);
            Finish();
        }

        /// <summary>The aim view of the first, middle and last level of every world, aimed along the recorded solution.</summary>
        private IEnumerator AimGallery(ScreenWalk walk)
        {
            List<string> order = _app.Catalog.OrderedLevelIds();
            var picks = new List<string>();
            foreach (WorldEntry world in _app.Catalog.worlds)
            {
                int n = world.levels.Count;
                if (n == 0) continue;
                foreach (int i in new[] { 0, n / 2, n - 1 })
                {
                    if (!picks.Contains(world.levels[i])) picks.Add(world.levels[i]);
                }
            }

            foreach (string id in picks)
            {
                // A throwaway save: finishing the level before it unlocks this one.
                int index = order.IndexOf(id);
                if (index > 0) _app.Meta.Data.GetOrAddLevel(order[index - 1]).completed = true;
                Router.CloseAllModals();
                _app.ExitToHome();
                yield return ScreenWalk.Wait(0.5f);
                _app.PlayCampaignLevel(id);
                yield return walk.BeginLevel(null);
                LevelSession session = _app.Session;
                if (session == null || session.Level.id != id)
                {
                    Problem("Level " + id + " did not start");
                    continue;
                }

                SolutionDefinition solution = session.Level.solution;
                if (solution != null && solution.hasSolution) session.Aim.Set(solution.yaw, solution.pitch, solution.power);
                session.RefreshPreview();
                yield return Shot("Aim-" + id, 1.3f);
            }
        }

        private void ApplySafeAreaOverride()
        {
            string value = ArgValue(SafeArg);
            if (string.IsNullOrEmpty(value)) return;
            string[] parts = value.Split(',');
            if (parts.Length != 4) return;
            float l = float.Parse(parts[0]), t = float.Parse(parts[1]), r = float.Parse(parts[2]), b = float.Parse(parts[3]);
            var safe = new Rect(l, b, Screen.width - l - r, Screen.height - t - b);
            FieldInfo field = typeof(UiController).GetField("SafeAreaOverride", BindingFlags.Public | BindingFlags.Static);
            if (field == null)
            {
                Log("This UI version has no safe-area override; " + SafeArg + " ignored");
                return;
            }

            field.SetValue(null, (Rect?)safe);
            Log("Simulated safe area " + safe);
        }

        private UiRouter Router => _app.Ui.Router;

        private IEnumerator Shot(string name, float settle)
        {
            yield return ScreenWalk.Wait(settle);
            yield return new WaitForEndOfFrame();
            Texture2D image = ScreenCapture.CaptureScreenshotAsTexture();
            _index++;
            string file = _index.ToString("00") + "-" + name + ".png";
            File.WriteAllBytes(Path.Combine(_outputDir, file), image.EncodeToPNG());
            Destroy(image);
            string screen = Router.Current != null ? Router.Current.GetType().Name : "none";
            string modal = Router.TopModal != null ? " + " + Router.TopModal.GetType().Name : "";
            Log(file + "  (" + screen + modal + ")");
            AuditLayout(name);
        }

        /// <summary>Runs the UI's layout audit where this UI version has one (found by name, so older UIs still build).</summary>
        private void AuditLayout(string shot)
        {
            Type audit = typeof(UiScreen).Assembly.GetType("DominoSmash.UI.LayoutAudit");
            MethodInfo check = audit?.GetMethod("Check", BindingFlags.Public | BindingFlags.Static);
            if (check == null) return;
            if (!(check.Invoke(null, new object[] { Router }) is List<string> issues)) return;
            foreach (string issue in issues)
            {
                _layoutIssues++;
                Log("LAYOUT " + shot + ": " + issue);
            }
        }

        private void Log(string line)
        {
            _log.AppendLine(line);
            Debug.Log("[ScreenTour] " + line);
        }

        private void Problem(string line)
        {
            _problems++;
            Log("PROBLEM: " + line);
        }

        private void Finish()
        {
            Log(_index + " screenshots, " + _problems + " problem(s), " + _layoutIssues + " layout issue(s)");
            File.WriteAllText(Path.Combine(_outputDir, "tour.txt"), _log.ToString());
            Application.Quit(_problems == 0 ? 0 : 1);
        }
    }
}
#endif
