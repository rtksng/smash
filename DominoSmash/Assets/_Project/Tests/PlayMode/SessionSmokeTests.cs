using System;
using System.Collections;
using System.IO;
using DominoSmash.App;
using DominoSmash.Gameplay;
using DominoSmash.Levels;
using DominoSmash.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DominoSmash.Tests
{
    /// <summary>
    /// End-to-end smoke test of the real game: boots the Boot scene (AppRoot, services, content loading, UI), plays
    /// the first campaign level with its recorded solution through the same entry points the HUD uses, then checks the
    /// result screen, the saved progress, the next-level flow and the way back to the home screen.
    /// Save, analytics and diagnostics files go to a temporary folder, never to the developer's own save.
    /// </summary>
    public sealed class SessionSmokeTests
    {
        private string _dataRoot;

        [SetUp]
        public void SetUp()
        {
            _dataRoot = Path.Combine(Path.GetTempPath(), "DominoSmashTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dataRoot);
            AppRoot.DataRootOverride = _dataRoot;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            // Close the game this test booted before its data folder goes, and so that later tests do not run inside it.
            yield return TestIsolation.CloseGame();
            AppRoot.DataRootOverride = null;
            TestIsolation.DeleteFolder(_dataRoot);
        }

        [UnityTest]
        [Category("Smoke")]
        [Timeout(300000)]
        public IEnumerator Boot_PlaysFirstLevelWithRecordedSolution_AndWins()
        {
            SceneManager.LoadScene("Boot", LoadSceneMode.Single);
            AppRoot app = null;
            float deadline = Time.realtimeSinceStartup + 90f;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (app == null) app = UnityEngine.Object.FindAnyObjectByType<AppRoot>();
                if (app != null && app.IsBooted) break;
                yield return null;
            }

            Assert.IsNotNull(app, "The Boot scene has no AppRoot");
            Assert.IsTrue(app.IsBooted, "AppRoot did not finish booting within 90 s (content loading or UI failed; see the log)");
            Assert.IsNotNull(app.Catalog, "No level catalog was loaded");
            Assert.Greater(app.Catalog.TotalLevels, 0, "The level catalog is empty");

            if (app.Meta.NeedsConsent) app.Meta.SetConsent(false, false, false);
            string firstId = app.Catalog.OrderedLevelIds()[0];
            Assert.IsTrue(app.Meta.Progression.IsUnlocked(firstId), "The first level must be unlocked on a fresh save");

            app.PlayCampaignLevel(firstId);
            // A fresh level waits behind the level-start card (goals and boosters) until PLAY is pressed.
            Assert.IsTrue(app.Play.AwaitingStart, "A fresh campaign level should wait for PLAY on the level-start card");
            Assert.IsInstanceOf<LevelStartModal>(app.Ui.Router.TopModal, "The level-start card is not showing");
            app.ConfirmLevelStart();
            Assert.IsFalse(app.Play.AwaitingStart);
            Assert.IsNull(app.Ui.Router.TopModal, "PLAY did not close the level-start card");
            LevelSession session = app.Session;
            deadline = Time.realtimeSinceStartup + 30f;
            while (session.State != SessionState.Aiming && Time.realtimeSinceStartup < deadline)
            {
                if (session.State == SessionState.Intro) session.SkipIntro();
                yield return null;
            }

            Assert.AreEqual(SessionState.Aiming, session.State, "The session never reached the aiming state");
            Assert.AreEqual(firstId, session.Level.id);
            Assert.IsInstanceOf<HudScreen>(app.Ui.Router.Current, "The HUD is not showing during play");

            SolutionDefinition solution = session.Level.solution;
            Assert.IsTrue(solution != null && solution.hasSolution, "The shipped level has no recorded solution");
            session.Aim.Set(solution.yaw, solution.pitch, solution.power);
            app.Fire();
            Assert.AreEqual(1, session.ShotsUsed, "Fire() through the app flow did not fire the cannon");

            deadline = Time.realtimeSinceStartup + session.Level.objectives.maxSimulationTime + 20f;
            while (session.State != SessionState.Victory && session.State != SessionState.Failure && Time.realtimeSinceStartup < deadline) yield return null;

            Assert.AreEqual(SessionState.Victory, session.State, "The recorded solution did not win in the real game: " + session.LastResult);
            Assert.GreaterOrEqual(session.LastResult.Stars, 1);

            // The result screen follows the celebration.
            deadline = Time.realtimeSinceStartup + 10f;
            while (!(app.Ui.Router.Current is VictoryScreen) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsInstanceOf<VictoryScreen>(app.Ui.Router.Current, "The victory screen was not shown");

            Assert.GreaterOrEqual(app.Meta.Progression.StarsFor(firstId), 1, "Stars were not recorded");
            string secondId = app.Catalog.NextLevelId(firstId);
            Assert.IsFalse(string.IsNullOrEmpty(secondId), "The catalog has no second level");
            Assert.IsTrue(app.Meta.Progression.IsUnlocked(secondId), "Winning did not unlock the next level");

            app.Meta.SaveSystem.Flush();
            string saveFolder = Path.Combine(_dataRoot, "save");
            Assert.IsTrue(Directory.Exists(saveFolder) && Directory.GetFiles(saveFolder).Length > 0, "No save file was written to " + saveFolder);

            app.NextLevel();
            deadline = Time.realtimeSinceStartup + 30f;
            while ((session.Level == null || session.Level.id != secondId || !session.IsPlaying && session.State != SessionState.Intro) &&
                   Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.AreEqual(secondId, session.Level.id, "Next Level did not load the following level");

            app.ExitToHome();
            yield return null;
            yield return null;
            Assert.IsInstanceOf<HomeScreen>(app.Ui.Router.Current, "Exit did not return to the home screen");
        }
    }
}
