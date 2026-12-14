using System.Collections;
using System.Collections.Generic;
using System.IO;
using DominoSmash.Gameplay;
using DominoSmash.Levels;
using DominoSmash.Physics;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DominoSmash.Tests
{
    /// <summary>
    /// Regression tests over every shipped level (read from Assets/_Project/Content/Levels): each must stand still
    /// without a shot, its recorded solution must win and replay bit-identically in fresh physics scenes, and the
    /// real game session must play that solution to the same result after other levels.
    /// Runs in the editor only (it reads the source content folder).
    /// </summary>
    public sealed class ShippedLevelTests
    {
        private GameObject _host;
        private MeshCache _meshes;

        private static List<LevelDefinition> LoadShippedLevels()
        {
            var levels = new List<LevelDefinition>();
#if UNITY_EDITOR
            string folder = Path.Combine(Application.dataPath, "_Project", "Content", "Levels");
            string catalogPath = Path.Combine(folder, "catalog.json");
            Assert.IsTrue(File.Exists(catalogPath), "No shipped catalog at " + catalogPath + " (run Domino Smash > Content > Merge Validated Levels)");
            LevelCatalog catalog = LevelSerializer.ParseCatalog(File.ReadAllText(catalogPath));
            foreach (string id in catalog.OrderedLevelIds())
            {
                string path = Path.Combine(folder, id + ".json");
                Assert.IsTrue(File.Exists(path), "Catalog lists " + id + " but " + path + " is missing");
                Assert.IsTrue(LevelSerializer.TryParse(File.ReadAllText(path), out LevelDefinition level, out string error), id + ": " + error);
                levels.Add(level);
            }
#else
            Assert.Ignore("Shipped-level tests read the source content folder and only run in the editor.");
#endif
            return levels;
        }

        [OneTimeSetUp]
        public void ConfigurePhysics()
        {
            Layers.Resolve();
            PhysicsSetup.ConfigureLayerMatrix();
        }

        [UnitySetUp]
        public IEnumerator StartOutsideTheGame()
        {
            // These tests drive game time frame by frame: they must not run inside, or at the frame cap of, a game an
            // earlier test in the run booted.
            yield return TestIsolation.CloseGame();
        }

        [UnityTest]
        [Category("Content")]
        [Timeout(900000)]
        public IEnumerator ShippedLevels_StandStillWithoutAShot()
        {
            List<LevelDefinition> levels = LoadShippedLevels();
            var failures = new List<string>();
            float seconds = new ValidationSettings().StabilitySeconds;
            foreach (LevelDefinition level in levels)
            {
                // Cold (fresh physics scene) exactly as the validator does it, so the verdicts match its records.
                StabilityReport report = LevelValidator.ColdStability(level, seconds);
                if (!report.Stable)
                {
                    failures.Add(level.id + ": moved " + report.MaxDisplacement.ToString("0.000") + " m / " + report.MaxRotation.ToString("0.0") + "° (" +
                                 report.WorstObject + "), breaks " + report.BreaksWithoutShot + ", targets lost " + report.TargetsLostWithoutShot);
                }

                yield return null;
            }

            Assert.IsEmpty(failures, "Unstable levels:\n" + string.Join("\n", failures));
        }

        [UnityTest]
        [Category("Content")]
        [Timeout(900000)]
        public IEnumerator ShippedLevels_RecordedSolutionsWinAndReplayBitIdentically()
        {
            List<LevelDefinition> levels = LoadShippedLevels();
            var failures = new List<string>();
            using (var template = new LevelSolver())
            {
                foreach (LevelDefinition level in levels)
                {
                    if (level.solution == null || !level.solution.hasSolution)
                    {
                        failures.Add(level.id + ": no recorded solution");
                        continue;
                    }

                    if (!LevelValidator.IsCurrent(level)) failures.Add(level.id + ": validation record is stale (content changed or validator version differs)");
                    var shot = new ShotSpec(level.solution.yaw, level.solution.pitch, level.solution.power);
                    ShotOutcome first = LevelValidator.ColdReplay(template, level, shot);
                    ShotOutcome second = LevelValidator.ColdReplay(template, level, shot);
                    if (!first.Result.Victory) failures.Add(level.id + ": recorded solution loses (" + first.Result + ")");
                    if (first.StateHash != second.StateHash) failures.Add(level.id + ": replays differ (" + first.StateHash.ToString("x16") + " vs " + second.StateHash.ToString("x16") + ")");
                    yield return null;
                }
            }

            Assert.IsEmpty(failures, "Solution replay failures:\n" + string.Join("\n", failures));
        }

        /// <summary>
        /// Plays every recorded solution through the real game session (<see cref="LevelSession"/> and its
        /// <see cref="SimulationDriver"/>), one level after another in one long session: campaign order, then
        /// reverse order, as a player would after other levels. Each attempt must win and must end in exactly the
        /// state the validator's cold replay reaches (equal state hashes), which shows that a game attempt
        /// reproduces the validated simulation whatever ran before it. Frames run between physics steps, so per-frame
        /// code (mechanism animation, body interpolation) runs as it does in the game. Each pass uses another fixed
        /// frame rate: 30 fps (two physics steps per frame) in campaign order and 120 fps (a step every other frame)
        /// in reverse, so the result must not depend on the device's frame rate either.
        /// </summary>
        [UnityTest]
        [Category("Content")]
        [Timeout(1800000)]
        public IEnumerator ShippedLevels_RecordedSolutionsWinInTheGameAfterOtherLevels()
        {
            List<LevelDefinition> levels = LoadShippedLevels();
            var failures = new List<string>();
            var expected = new Dictionary<string, ulong>();
            using (var template = new LevelSolver())
            {
                foreach (LevelDefinition level in levels)
                {
                    if (level.solution == null || !level.solution.hasSolution) continue;
                    var shot = new ShotSpec(level.solution.yaw, level.solution.pitch, level.solution.power);
                    expected[level.id] = LevelValidator.ColdReplay(template, level, shot).StateHash;
                    yield return null;
                }
            }

            _meshes = new MeshCache();
            _host = new GameObject("Game session under test");
            LevelSession session = _host.AddComponent<LevelSession>();
            session.Initialize(new GameplayDependencies { Meshes = _meshes, Decorations = false });
            session.AimLocked = false;
            bool resolved = false;
            ulong resolvedHash = 0;
            session.StateChanged += state =>
            {
                if (state != SessionState.Victory && state != SessionState.Failure) return;
                // The moment the session decides the attempt is the moment the solver hashes its final state.
                resolved = true;
                resolvedHash = LevelSolver.HashState(session.Context);
            };

            Time.timeScale = 1f;
            int attempts = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                // Game time advances by exactly one frame of the chosen rate per rendered frame, however fast the
                // editor runs.
                Time.captureDeltaTime = pass == 0 ? 1f / 30f : 1f / 120f;
                for (int i = 0; i < levels.Count; i++)
                {
                    LevelDefinition level = levels[pass == 0 ? i : levels.Count - 1 - i];
                    if (!expected.TryGetValue(level.id, out ulong expectedHash)) continue;
                    string label = level.id + (pass == 0 ? " (campaign order, 30 fps)" : " (reverse order, 120 fps)");
                    session.Load(level, new SessionOptions { PlayIntro = false, ShowTrajectory = false, HighDetail = true, Seed = 1 });
                    // A frame of "aiming": the level must stay frozen until the shot.
                    yield return null;
                    AimExactly(session.Aim, level.cannon, level.solution);
                    resolved = false;
                    if (!session.PlayRecording())
                    {
                        failures.Add(label + ": the cannon did not fire (state " + session.State + ")");
                        continue;
                    }

                    attempts++;
                    float deadline = Time.realtimeSinceStartup + 120f;
                    while (!resolved && Time.realtimeSinceStartup < deadline) yield return null;
                    if (!resolved)
                    {
                        failures.Add(label + ": the attempt did not finish within 120 s");
                        continue;
                    }

                    if (!session.LastResult.Victory) failures.Add(label + ": the recorded solution loses in the game (" + session.LastResult + ")");
                    if (resolvedHash != expectedHash)
                    {
                        failures.Add(label + ": the final state differs from the validator's replay (" + resolvedHash.ToString("x16") + " vs " +
                                     expectedHash.ToString("x16") + ")");
                    }
                }
            }

            Assert.AreEqual(expected.Count * 2, attempts, "Not every level was played twice");
            Assert.IsEmpty(failures, "Recorded solutions that do not play out in the game as validated:\n" + string.Join("\n", failures));
        }

        /// <summary>
        /// Sets the recorded aim exactly. <see cref="AimState.Set"/> ignores a change within float rounding of the
        /// current aim, so move well away first; the validator fires exactly these numbers.
        /// </summary>
        private static void AimExactly(AimState aim, CannonDefinition cannon, SolutionDefinition solution)
        {
            float awayYaw = solution.yaw > (cannon.minYaw + cannon.maxYaw) * 0.5f ? cannon.minYaw : cannon.maxYaw;
            float awayPitch = solution.pitch > (cannon.minPitch + cannon.maxPitch) * 0.5f ? cannon.minPitch : cannon.maxPitch;
            aim.Set(awayYaw, awayPitch, solution.power);
            aim.Set(solution.yaw, solution.pitch, solution.power);
        }

        [TearDown]
        public void CleanUp()
        {
            Time.captureDeltaTime = 0f;
            Time.timeScale = 1f;
            if (_host != null)
            {
                LevelSession session = _host.GetComponent<LevelSession>();
                if (session != null) session.Unload();
                UnityEngine.Object.Destroy(_host);
                _host = null;
            }

            _meshes?.Dispose();
            _meshes = null;
        }
    }
}
