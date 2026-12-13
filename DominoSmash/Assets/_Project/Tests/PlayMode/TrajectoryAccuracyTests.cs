using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using DominoSmash.App;
using DominoSmash.Gameplay;
using DominoSmash.Levels;
using DominoSmash.Physics;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DominoSmash.Tests
{
    /// <summary>
    /// The aim arc must tell the truth. In the real game (Boot scene, real session, real physics stepping), for every
    /// eighth shipped level and three aims each (the recorded solution and two nearby aims), the cannonball must follow
    /// the arc on screen step for step, and first touch what the arc's marker shows, where it shows it, on the step it
    /// predicts.
    /// Where the ball really first touches is measured independently of the predictor: after every physics step the
    /// test sweeps the real ball (its own collider radius and collision layers) along the move its real position and
    /// velocity give for the next step, against the scene as it stands then. The physics engine's own contact reports
    /// confirm what was touched and when; their contact point is only listed, because for a glancing hit it is not the
    /// point of touch (it is generated up to a contact offset early and projected onto the surface).
    /// A shot whose first contact is with scenery that moved after the shot (a swinging or sliding part) is reported
    /// but not failed: the arc is drawn against the level as it stands when the cannon fires.
    /// Every shot is written to the test output as a table row.
    /// </summary>
    public sealed class TrajectoryAccuracyTests
    {
        /// <summary>Largest allowed distance between the predicted and the real ball centre on any free-flight step.</summary>
        private const float PathTolerance = 0.01f;

        /// <summary>Largest allowed distance between the marker's contact point and where the real ball first touches.</summary>
        private const float TouchTolerance = 0.03f;

        private const int LevelStride = 8;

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
        [Category("Trajectory")]
        [Timeout(900000)]
        public IEnumerator AimArc_MatchesTheBallsFlightAndFirstImpact()
        {
            List<LevelDefinition> levels = LoadSampleLevels();
            SceneManager.LoadScene("Boot", LoadSceneMode.Single);
            AppRoot app = null;
            float deadline = Time.realtimeSinceStartup + 90f;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (app == null) app = UnityEngine.Object.FindAnyObjectByType<AppRoot>();
                if (app != null && app.IsBooted) break;
                yield return null;
            }

            Assert.IsTrue(app != null && app.IsBooted, "The game did not boot");
            if (app.Meta.NeedsConsent) app.Meta.SetConsent(false, false, false);
            Time.timeScale = 3f;

            var random = new System.Random(20261213);
            var table = new StringBuilder();
            table.AppendLine("level | aim | yaw | pitch | power | steps (arc/touch/engine) | max path error (mm) | first touch | touch error (mm) | engine contact point (mm) | verdict");
            var failures = new List<string>();
            int impactsChecked = 0, moved = 0, shots = 0;
            float worstPath = 0f, worstTouch = 0f, worstEngine = 0f;

            foreach (LevelDefinition level in levels)
            {
                app.PlayCustomLevel(level, false);
                for (int aim = 0; aim < 3; aim++)
                {
                    LevelSession session = app.Session;
                    if (aim > 0) session.Restart();
                    deadline = Time.realtimeSinceStartup + 30f;
                    while (session.State != SessionState.Aiming && Time.realtimeSinceStartup < deadline)
                    {
                        if (session.State == SessionState.Intro) session.SkipIntro();
                        yield return null;
                    }

                    Assert.AreEqual(SessionState.Aiming, session.State, level.id + ": aiming was not reached");
                    (float yaw, float pitch, float power) = PickAim(level, aim, random);
                    session.Aim.Set(yaw, pitch, power);
                    session.RefreshPreview();

                    var shot = new Shot(level.id, session);
                    yield return shot.Fly(session);
                    shots++;
                    string verdict = shot.Judge(out bool failed, out bool sceneryMoved);
                    if (shot.ImpactChecked) impactsChecked++;
                    if (sceneryMoved) moved++;
                    worstPath = Mathf.Max(worstPath, shot.MaxPathError);
                    if (shot.ImpactChecked && !sceneryMoved)
                    {
                        if (shot.HasTouch) worstTouch = Mathf.Max(worstTouch, shot.TouchError);
                        worstEngine = Mathf.Max(worstEngine, shot.EngineError);
                    }

                    table.AppendLine(string.Join(" | ", level.id, aim == 0 ? "solution" : "nearby " + aim, F(yaw, "0.00"), F(pitch, "0.00"), F(power, "0.000"),
                        shot.PredictedSteps + "/" + (shot.HasTouch ? shot.TouchStep.ToString() : "-") + "/" + (shot.ContactStep > 0 ? shot.ContactStep.ToString() : "-"),
                        F(shot.MaxPathError * 1000f, "0.0"), shot.TouchName,
                        shot.ImpactChecked && shot.HasTouch ? F(shot.TouchError * 1000f, "0") : "-",
                        shot.ImpactChecked ? F(shot.EngineError * 1000f, "0") : "-", verdict));
                    if (failed) failures.Add(level.id + " aim " + aim + ": " + verdict);
                }
            }

            string summary = shots + " shots on " + levels.Count + " levels; " + impactsChecked + " first impacts checked; worst path error " +
                             F(worstPath * 1000f, "0.0") + " mm; worst touch error " + F(worstTouch * 1000f, "0") + " mm (limit " +
                             F(TouchTolerance * 1000f, "0") + "); engine contact points up to " + F(worstEngine * 1000f, "0") + " mm from the marker; " +
                             moved + " shot(s) met moving scenery first";
            TestContext.WriteLine(summary);
            TestContext.WriteLine(table.ToString());
            Debug.Log("[Trajectory] " + summary + "\n" + table);
            Assert.IsEmpty(failures, "The aim arc disagreed with the real flight:\n" + string.Join("\n", failures));
            Assert.GreaterOrEqual(impactsChecked, levels.Count, "Too few shots hit anything to judge the impact marker");
        }

        private static string F(float value, string format)
        {
            return value.ToString(format, CultureInfo.InvariantCulture);
        }

        /// <summary>The recorded solution, then two aims a few degrees away from it (seeded, so every run is the same).</summary>
        private static (float, float, float) PickAim(LevelDefinition level, int index, System.Random random)
        {
            SolutionDefinition solution = level.solution;
            CannonDefinition cannon = level.cannon;
            float yaw = solution.yaw, pitch = solution.pitch, power = solution.power;
            if (index == 0) return (yaw, pitch, power);
            float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);
            float sign = index == 1 ? 1f : -1f;
            yaw = Mathf.Clamp(yaw + sign * Range(1.5f, 4f), cannon.minYaw, cannon.maxYaw);
            pitch = Mathf.Clamp(pitch + Range(-3f, 3f), cannon.minPitch, cannon.maxPitch);
            power = Mathf.Clamp(power * Range(0.88f, 1.05f), 0.3f, 1f);
            return (yaw, pitch, power);
        }

        private static List<LevelDefinition> LoadSampleLevels()
        {
            var levels = new List<LevelDefinition>();
#if UNITY_EDITOR
            string folder = Path.Combine(Application.dataPath, "_Project", "Content", "Levels");
            LevelCatalog catalog = LevelSerializer.ParseCatalog(File.ReadAllText(Path.Combine(folder, "catalog.json")));
            IReadOnlyList<string> ids = catalog.OrderedLevelIds();
            for (int i = 0; i < ids.Count; i += LevelStride)
            {
                string path = Path.Combine(folder, ids[i] + ".json");
                Assert.IsTrue(LevelSerializer.TryParse(File.ReadAllText(path), out LevelDefinition level, out string error), ids[i] + ": " + error);
                Assert.IsTrue(level.solution != null && level.solution.hasSolution, ids[i] + " has no recorded solution");
                levels.Add(level);
            }
#else
            Assert.Ignore("The trajectory test reads the source content folder and only runs in the editor.");
#endif
            return levels;
        }

        /// <summary>One shot: what the arc predicted, and what the ball then did, step by step.</summary>
        private sealed class Shot
        {
            private readonly string _level;
            private readonly List<Vector3> _predicted;
            private readonly bool _predictedHit;
            private readonly Vector3 _predictedPoint;
            private readonly Collider _predictedCollider;
            private readonly List<Vector3> _actual = new List<Vector3>(256);
            private readonly Dictionary<Collider, Vector3> _sceneryAtFire = new Dictionary<Collider, Vector3>();
            private ContactProbe _probe;
            private Rigidbody _ball;
            private float _radius;
            private int _mask;
            private Collider _touchCollider;
            private Vector3 _touchPoint;

            public int PredictedSteps => _predicted.Count - 1;
            public int ContactStep => _probe != null && _probe.HasContact ? _probe.Step : 0;
            public float MaxPathError { get; private set; }
            public bool ImpactChecked { get; private set; }

            /// <summary>The real ball's sweep found where it first touches something.</summary>
            public bool HasTouch { get; private set; }

            /// <summary>The step during which the real ball first touches (1 = the first step after firing).</summary>
            public int TouchStep { get; private set; }

            /// <summary>Distance from the marker's contact point to where the real ball first touched.</summary>
            public float TouchError { get; private set; }

            /// <summary>Distance from the marker's contact point to the nearest contact point the engine reported.</summary>
            public float EngineError { get; private set; }

            public string TouchName => HasTouch ? Name(_touchCollider) : "-";

            public Shot(string level, LevelSession session)
            {
                _level = level;
                TrajectoryPredictor prediction = session.Prediction;
                _predicted = new List<Vector3>(prediction.Points);
                _predictedHit = prediction.HasHit;
                _predictedPoint = prediction.HitPoint;
                _predictedCollider = prediction.HitCollider;
                foreach (Collider c in session.Built.Root.GetComponentsInChildren<Collider>()) _sceneryAtFire[c] = c.bounds.center;
            }

            public IEnumerator Fly(LevelSession session)
            {
                var driver = session.GetComponent<SimulationDriver>();
                Assert.IsNotNull(driver, "The session has no simulation driver");
                Assert.IsTrue(session.Fire(), _level + ": the cannon did not fire");
                SmashBody projectile = session.Context.Projectile;
                Assert.IsNotNull(projectile, _level + ": no cannonball after firing");
                _ball = projectile.GetComponent<Rigidbody>();
                var sphere = projectile.GetComponent<SphereCollider>();
                Assert.IsNotNull(sphere, _level + ": the cannonball has no sphere collider");
                Vector3 scale = sphere.transform.lossyScale;
                _radius = sphere.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
                _mask = CollisionMask(projectile.gameObject.layer);
                _probe = projectile.gameObject.AddComponent<ContactProbe>();
                PhysicsScene scene = session.Context.PhysicsScene;

                // The first step: the launch velocity, under gravity (a force field adds well under a millimetre here).
                Vector3 velocity = _ball.linearVelocity;
                Sweep(scene, 0, _ball.position, velocity, UnityEngine.Physics.gravity, PhysicsSetup.FixedDeltaTime);
                void OnStepped(float dt)
                {
                    if (_ball == null) return;
                    _probe.Steps++;
                    _actual.Add(_ball.position);
                    Vector3 previous = velocity;
                    velocity = _ball.linearVelocity;
                    // The next step repeats this step's acceleration (gravity and any force field, measured, not assumed).
                    if (!HasTouch && !_probe.HasContact && dt > 0f) Sweep(scene, _probe.Steps, _ball.position, velocity, (velocity - previous) / dt, dt);
                }

                driver.Stepped += OnStepped;
                int stopAfter = PredictedSteps + 4;
                float deadline = Time.realtimeSinceStartup + 20f;
                while (_probe.Steps < stopAfter && Time.realtimeSinceStartup < deadline && !(_probe.HasContact && _probe.Steps > _probe.Step))
                {
                    yield return null;
                }

                driver.Stepped -= OnStepped;
            }

            /// <summary>Sweeps the real ball along the move it makes in the step after <paramref name="step"/>.</summary>
            private void Sweep(PhysicsScene scene, int step, Vector3 position, Vector3 velocity, Vector3 acceleration, float dt)
            {
                Vector3 move = (velocity + acceleration * dt) * dt;
                float length = move.magnitude;
                if (length < 1e-6f) return;
                // A little past the step, so a touch right at its end is not left to the next sweep.
                if (!scene.SphereCast(position, _radius, move / length, out RaycastHit hit, length * 1.05f + 0.005f, _mask, QueryTriggerInteraction.Ignore))
                {
                    return;
                }

                HasTouch = true;
                TouchStep = step + 1;
                _touchCollider = hit.collider;
                _touchPoint = hit.point;
            }

            private static int CollisionMask(int layer)
            {
                int mask = 0;
                for (int i = 0; i < 32; i++)
                {
                    if (!UnityEngine.Physics.GetIgnoreLayerCollision(layer, i)) mask |= 1 << i;
                }

                return mask;
            }

            public string Judge(out bool failed, out bool sceneryMoved)
            {
                failed = false;
                sceneryMoved = false;
                // Free flight: every step before the first touch must sit on the predicted path.
                int lastFree = PredictedSteps - 1;
                if (ContactStep > 0) lastFree = Mathf.Min(lastFree, ContactStep - 1);
                if (HasTouch) lastFree = Mathf.Min(lastFree, TouchStep - 1);
                lastFree = Mathf.Min(lastFree, _actual.Count);
                for (int k = 1; k <= lastFree; k++) MaxPathError = Mathf.Max(MaxPathError, Vector3.Distance(_actual[k - 1], _predicted[k]));
                if (MaxPathError > PathTolerance)
                {
                    failed = true;
                    return "path off by " + F(MaxPathError * 1000f, "0.0") + " mm";
                }

                if (!_predictedHit)
                {
                    // The arc ends after 4 s or 120 m; contact after that is outside what it shows.
                    if (!_probe.HasContact || ContactStep > PredictedSteps) return "ok (clear shot)";
                    sceneryMoved = AnyMoved(_probe.Colliders);
                    failed = !sceneryMoved;
                    return (sceneryMoved ? "moving scenery: " : "unpredicted contact with ") + Names(_probe.Colliders) + " on step " + ContactStep;
                }

                if (!_probe.HasContact)
                {
                    sceneryMoved = Moved(_predictedCollider);
                    failed = !sceneryMoved;
                    return (sceneryMoved ? "moving scenery: " : "") + "no contact by step " + _probe.Steps + " (predicted " + Name(_predictedCollider) + " on step " + PredictedSteps + ")";
                }

                ImpactChecked = true;
                EngineError = float.MaxValue;
                bool reported = false;
                for (int i = 0; i < _probe.Colliders.Count; i++)
                {
                    EngineError = Mathf.Min(EngineError, Vector3.Distance(_probe.Points[i], _predictedPoint));
                    if (SameThing(_probe.Colliders[i], _predictedCollider)) reported = true;
                }

                TouchError = HasTouch ? Vector3.Distance(_touchPoint, _predictedPoint) : float.MaxValue;
                bool touchedSame = HasTouch && SameThing(_touchCollider, _predictedCollider);
                bool onTime = Mathf.Abs(ContactStep - PredictedSteps) <= 1 && (!HasTouch || Mathf.Abs(TouchStep - PredictedSteps) <= 1);
                if (touchedSame && reported && onTime && TouchError <= TouchTolerance) return "ok";

                sceneryMoved = Moved(_predictedCollider) || (HasTouch && Moved(_touchCollider)) || AnyMoved(_probe.Colliders);
                failed = !sceneryMoved;
                string what = !HasTouch ? "the engine reported " + Names(_probe.Colliders) + " on step " + ContactStep + " but the real ball's sweep touched nothing"
                    : !touchedSame ? "the ball first touched " + Name(_touchCollider) + ", the marker showed " + Name(_predictedCollider)
                    : !reported ? "the engine reported " + Names(_probe.Colliders) + ", not " + Name(_predictedCollider)
                    : !onTime ? "first touch on step " + TouchStep + " (engine " + ContactStep + "), the arc said " + PredictedSteps
                    : "the ball touched " + F(TouchError * 1000f, "0") + " mm from the marker";
                return (sceneryMoved ? "moving scenery: " : "") + what;
            }

            private bool Moved(Collider collider)
            {
                return collider != null && _sceneryAtFire.TryGetValue(collider, out Vector3 atFire) && Vector3.Distance(atFire, collider.bounds.center) > 0.01f;
            }

            private bool AnyMoved(List<Collider> colliders)
            {
                foreach (Collider c in colliders)
                {
                    if (Moved(c)) return true;
                }

                return false;
            }

            private static bool SameThing(Collider a, Collider b)
            {
                if (a == b) return true;
                if (a == null || b == null) return false;
                if (a.attachedRigidbody != null && a.attachedRigidbody == b.attachedRigidbody) return true;
                var bodyA = a.GetComponentInParent<SmashBody>();
                return bodyA != null && bodyA == b.GetComponentInParent<SmashBody>();
            }

            private static string Name(Collider collider)
            {
                return collider != null ? collider.name : "nothing";
            }

            private static string Names(List<Collider> colliders)
            {
                var names = new List<string>();
                foreach (Collider c in colliders)
                {
                    string n = Name(c);
                    if (!names.Contains(n)) names.Add(n);
                }

                return string.Join(" + ", names);
            }
        }
    }
}
