using System;
using System.Collections.Generic;
using System.Diagnostics;
using DominoSmash.Core;
using DominoSmash.Levels;
using DominoSmash.Physics;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DominoSmash.Gameplay
{
    public struct ShotSpec
    {
        public float Yaw;
        public float Pitch;
        public float Power;
        public string Projectile;

        public ShotSpec(float yaw, float pitch, float power = 1f, string projectile = null)
        {
            Yaw = yaw;
            Pitch = pitch;
            Power = power;
            Projectile = projectile;
        }

        public override string ToString()
        {
            return "yaw " + Yaw.ToString("0.00") + " pitch " + Pitch.ToString("0.00") + " power " + Power.ToString("0.00");
        }
    }

    public struct ShotOutcome
    {
        public ShotSpec Shot;
        public AttemptResult Result;
        public int Steps;
        public float PeakStepMs;
        public float MeanStepMs;
        public int PeakAwakeBodies;
        public int BodyCount;
        public ulong StateHash;

        public float Score => Result.Victory ? 10f * Result.Stars + Result.Destruction : Result.TargetsCleared / Mathf.Max(1f, Result.TargetsTotal) - Result.ProtectedLost;
    }

    public struct StabilityReport
    {
        public bool Stable;
        public float MaxDisplacement;
        public float MaxRotation;
        public string WorstObject;
        public int BreaksWithoutShot;
        public int TargetsLostWithoutShot;
    }

    /// <summary>
    /// Headless simulator used by the level validator, the editor tools, tests and the endless-mode generator.
    /// Each run builds the level into an isolated physics scene and steps it with exactly the game's rules.
    /// Must run in Play Mode (collision callbacks are not delivered in Edit Mode).
    /// </summary>
    public sealed class LevelSolver : IDisposable
    {
        private const float Dt = PhysicsSetup.FixedDeltaTime;
        private readonly Scene _scene;
        private readonly PhysicsScene _physics;
        private readonly MeshCache _meshes = new MeshCache();
        private readonly GameObject _debrisRoot;
        private readonly DebrisSystem _debris;
        private readonly TrajectoryPredictor _predictor = new TrajectoryPredictor();
        private readonly Stopwatch _stopwatch = new Stopwatch();

        public LevelSolver(int debrisBudget = PhysicsSetup.DebrisBudget)
        {
            _scene = SceneManager.CreateScene("DS-Solver-" + Guid.NewGuid().ToString("N").Substring(0, 8), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            _physics = _scene.GetPhysicsScene();
            _debrisRoot = new GameObject("SolverDebris");
            SceneManager.MoveGameObjectToScene(_debrisRoot, _scene);
            _debris = new DebrisSystem(_debrisRoot.transform, debrisBudget);
        }

        /// <summary>Seconds the cannon waits before firing (past the damage grace period). The game waits the same.</summary>
        public float PreFireSeconds = PhysicsSetup.PreFireSeconds;

        /// <summary>
        /// Stop a simulation as soon as a protected object is lost (the attempt can no longer win). Used for
        /// aim-tolerance maps, where only win/lose matters; leave off when the full outcome is needed.
        /// </summary>
        public bool AbortOnProtectedLoss;

        /// <summary>Number of simulations run by this solver (for reports and budgets).</summary>
        public int SimulationCount { get; private set; }

        public BuiltLevel Build(LevelDefinition level, ulong seed)
        {
            PhysicsSetup.Apply(level.gravity);
            var options = new BuildOptions
            {
                Meshes = _meshes, Debris = _debris, Seed = seed, Scene = _scene, Visuals = NullVisualProvider.Instance, HighDetail = false
            };
            return LevelBuilder.Build(level, null, options);
        }

        public void Step(SimulationContext context)
        {
            context.PreStep(Dt);
            _physics.Simulate(Dt);
            context.PostStep(Dt);
        }

        public ShotOutcome Simulate(LevelDefinition level, ShotSpec shot, ulong seed = 1)
        {
            using (BuiltLevel built = Build(level, seed))
            {
                SimulationContext context = built.Context;
                int pre = Mathf.RoundToInt(PreFireSeconds / Dt);
                for (int i = 0; i < pre; i++) Step(context);
                Fire(built, shot);
                var monitor = new SettleMonitor(level.objectives);
                var outcome = new ShotOutcome { Shot = shot, BodyCount = context.Bodies.Count };
                double totalMs = 0;
                SimulationCount++;
                var sequence = level.solution.shots;
                int next = 1;
                int maxSteps = Mathf.CeilToInt(level.objectives.maxSimulationTime / Dt) +
                    (sequence.Count == 0 ? 0 : sequence[sequence.Count - 1].step);
                while (!monitor.Done || next < sequence.Count)
                {
                    if (outcome.Steps >= maxSteps) break;
                    if (next < sequence.Count && outcome.Steps == sequence[next].step)
                    {
                        RecordedShot follow = sequence[next++];
                        if (context.ProtectedLost > 0 || context.TargetsCleared == context.TargetsTotal) break;
                        context.RetireProjectile();
                        Fire(built, new ShotSpec(follow.yaw, follow.pitch, follow.power));
                        monitor.Reset();
                    }
                    if (AbortOnProtectedLoss && context.ProtectedLost > 0) break;
                    _stopwatch.Restart();
                    Step(context);
                    _stopwatch.Stop();
                    float ms = (float)_stopwatch.Elapsed.TotalMilliseconds;
                    totalMs += ms;
                    outcome.Steps++;
                    if (ms > outcome.PeakStepMs) outcome.PeakStepMs = ms;
                    if ((outcome.Steps & 7) == 0)
                    {
                        int awake = context.Sample().AwakeBodies;
                        if (awake > outcome.PeakAwakeBodies) outcome.PeakAwakeBodies = awake;
                    }

                    monitor.Step(context, Dt);
                }

                outcome.MeanStepMs = outcome.Steps > 0 ? (float)(totalMs / outcome.Steps) : 0f;
                outcome.Result = OutcomeEvaluator.Evaluate(context, level.objectives, monitor.TimedOut || !monitor.Done);
                if (!monitor.Done) outcome.Result.Victory = false;
                outcome.StateHash = HashState(context);
                CleanupProjectile(context);
                return outcome;
            }
        }

        private void Fire(BuiltLevel built, ShotSpec shot)
        {
            CannonDefinition cannon = built.Level.cannon;
            ProjectileDef projectile = ProjectileCatalog.Get(shot.Projectile ?? cannon.projectile);
            Vector3 muzzle = CannonRig.MuzzlePosition(cannon, shot.Yaw, shot.Pitch);
            Vector3 velocity = CannonRig.LaunchVelocity(cannon, projectile, shot.Yaw, shot.Pitch, cannon.allowPower ? shot.Power : 1f);
            ProjectileFactory.Spawn(built.Context, projectile, muzzle, velocity, built.Root.transform, _meshes, null, false);
            built.Context.MarkFired();
        }

        private static void CleanupProjectile(SimulationContext context)
        {
            if (context.Projectile != null) ProjectileFactory.Despawn(context, context.Projectile);
        }

        /// <summary>Order-dependent hash of every body's final pose: equal hashes mean bit-identical replays.</summary>
        public static ulong HashState(SimulationContext context)
        {
            ulong hash = 1469598103934665603UL;
            for (int i = 0; i < context.Bodies.Count; i++)
            {
                SmashBody body = context.Bodies[i];
                Vector3 p = body.transform.position;
                Quaternion q = body.transform.rotation;
                hash = Mix(hash, body.Removed ? 1u : 0u);
                hash = Mix(hash, (uint)BitConverter.SingleToInt32Bits(p.x));
                hash = Mix(hash, (uint)BitConverter.SingleToInt32Bits(p.y));
                hash = Mix(hash, (uint)BitConverter.SingleToInt32Bits(p.z));
                hash = Mix(hash, (uint)BitConverter.SingleToInt32Bits(q.x));
                hash = Mix(hash, (uint)BitConverter.SingleToInt32Bits(q.w));
            }

            return hash;
        }

        private static ulong Mix(ulong hash, uint value)
        {
            for (int b = 0; b < 4; b++)
            {
                hash ^= (value >> (b * 8)) & 0xFF;
                hash *= 1099511628211UL;
            }

            return hash;
        }

        /// <summary>Wakes every body and lets the level run without a shot: nothing may move, break or fall.</summary>
        public StabilityReport CheckStability(LevelDefinition level, float seconds = 4f)
        {
            using (BuiltLevel built = Build(level, 1))
            {
                SimulationContext context = built.Context;
                context.WakeAll();
                int steps = Mathf.RoundToInt(seconds / Dt);
                for (int i = 0; i < steps; i++) Step(context);
                var report = new StabilityReport { Stable = true };
                for (int i = 0; i < context.Bodies.Count; i++)
                {
                    SmashBody body = context.Bodies[i];
                    if (body.Body == null || body.Body.isKinematic) continue;
                    float displacement = body.Removed ? 99f : Vector3.Distance(body.transform.position, body.SpawnPosition);
                    float rotation = body.Removed ? 180f : Quaternion.Angle(body.transform.rotation, body.SpawnRotation);
                    if (displacement > report.MaxDisplacement || rotation > report.MaxRotation)
                    {
                        if (displacement > report.MaxDisplacement) report.MaxDisplacement = displacement;
                        if (rotation > report.MaxRotation) report.MaxRotation = rotation;
                        report.WorstObject = body.ObjectId;
                    }
                }

                report.BreaksWithoutShot = context.BreakCount;
                report.TargetsLostWithoutShot = context.TargetsCleared + context.ProtectedLost;
                report.Stable = report.MaxDisplacement < 0.05f && report.MaxRotation < 3f && report.BreaksWithoutShot == 0 && report.TargetsLostWithoutShot == 0;
                return report;
            }
        }

        /// <summary>
        /// Searches for a winning shot. Candidates aim the predicted trajectory at every target, chain link and
        /// trigger (low and high arcs), then the best candidates are refined with small offsets.
        /// </summary>
        public bool Solve(LevelDefinition level, out ShotOutcome best, int refinePasses = 2, Action<ShotOutcome> onSample = null)
        {
            best = default;
            bool found = false;
            var aimed = new List<ShotSpec>();
            var fan = new List<ShotSpec>();
            using (BuiltLevel built = Build(level, 1))
            {
                CollectAimPoints(built, aimed, fan);
            }

            if (level.solution != null && level.solution.hasSolution)
            {
                aimed.Insert(0, new ShotSpec(level.solution.yaw, level.solution.pitch, level.solution.power));
            }

            var results = new List<ShotOutcome>(aimed.Count + fan.Count);
            // Aimed shots first; the blind fan only runs when no aimed shot wins.
            for (int phase = 0; phase < 2; phase++)
            {
                List<ShotSpec> candidates = phase == 0 ? aimed : fan;
                if (phase == 1 && found && best.Result.Victory) break;
                for (int i = 0; i < candidates.Count; i++)
                {
                    ShotOutcome outcome = Simulate(level, candidates[i]);
                    onSample?.Invoke(outcome);
                    results.Add(outcome);
                    if (!found || outcome.Score > best.Score)
                    {
                        best = outcome;
                        found = true;
                    }

                    if (best.Result.Victory && best.Result.Stars >= 3) break;
                }

                if (best.Result.Victory && best.Result.Stars >= 3) break;
            }

            // Local refinement around the best few shots.
            results.Sort((a, b) => b.Score.CompareTo(a.Score));
            float step = 1.2f;
            for (int pass = 0; pass < refinePasses && !(best.Result.Victory && best.Result.Stars >= 3); pass++)
            {
                int seeds = Mathf.Min(3, results.Count);
                for (int s = 0; s < seeds; s++)
                {
                    ShotSpec center = results[s].Shot;
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        for (int dp = -1; dp <= 1; dp++)
                        {
                            if (dy == 0 && dp == 0) continue;
                            var shot = new ShotSpec(center.Yaw + dy * step, center.Pitch + dp * step, center.Power, center.Projectile);
                            if (!InLimits(level.cannon, shot)) continue;
                            ShotOutcome outcome = Simulate(level, shot);
                            onSample?.Invoke(outcome);
                            results.Add(outcome);
                            if (outcome.Score > best.Score) best = outcome;
                        }
                    }
                }

                results.Sort((a, b) => b.Score.CompareTo(a.Score));
                step *= 0.5f;
            }

            return found && best.Result.Victory;
        }

        /// <summary>Fraction of shots within ±<paramref name="tolerance"/> degrees of <paramref name="shot"/> that still win.</summary>
        public float Robustness(LevelDefinition level, ShotSpec shot, float tolerance, int rings, out int wins, out int samples)
        {
            wins = 0;
            samples = 0;
            for (int r = 1; r <= rings; r++)
            {
                float radius = tolerance * r / rings;
                for (int k = 0; k < 8; k++)
                {
                    float angle = k * Mathf.PI * 0.25f;
                    var sample = new ShotSpec(shot.Yaw + Mathf.Cos(angle) * radius, shot.Pitch + Mathf.Sin(angle) * radius, shot.Power, shot.Projectile);
                    if (!InLimits(level.cannon, sample)) continue;
                    samples++;
                    if (Simulate(level, sample).Result.Victory) wins++;
                }
            }

            return samples > 0 ? wins / (float)samples : 0f;
        }

        public static bool InLimits(CannonDefinition cannon, ShotSpec shot)
        {
            return shot.Yaw >= cannon.minYaw && shot.Yaw <= cannon.maxYaw && shot.Pitch >= cannon.minPitch && shot.Pitch <= cannon.maxPitch;
        }

        private void CollectAimPoints(BuiltLevel built, List<ShotSpec> output, List<ShotSpec> fan)
        {
            var points = new List<Vector3>();
            SimulationContext context = built.Context;
            for (int i = 0; i < context.Bodies.Count; i++)
            {
                SmashBody body = context.Bodies[i];
                bool interesting = body.Role == BodyRole.Target || body.IsChainLink || body.Role == BodyRole.Mechanism ||
                                   (body.Role == BodyRole.Scenery && body.IsDynamic);
                if (!interesting) continue;
                points.Add(body.transform.position);
                if (body.Role == BodyRole.Target || body.IsChainLink) points.Add(body.transform.position + Vector3.up * body.SizeMetric * 0.4f);
            }

            // Ropes are cut by the ball's path: aim along the rope itself, not at the weight it holds.
            for (int i = 0; i < built.Mechanisms.Count; i++)
            {
                if (!(built.Mechanisms[i] is RopeMechanism rope)) continue;
                points.Add(Vector3.Lerp(rope.AttachPoint, rope.Anchor, 0.35f));
                points.Add(Vector3.Lerp(rope.AttachPoint, rope.Anchor, 0.65f));
            }

            CannonDefinition cannon = built.Level.cannon;
            ProjectileDef projectile = ProjectileCatalog.Get(cannon.projectile);
            for (int i = 0; i < points.Count; i++)
            {
                if (AimAt(built, cannon, projectile, points[i], false, out ShotSpec low)) AddUnique(output, low);
                if (AimAt(built, cannon, projectile, points[i], true, out ShotSpec high)) AddUnique(output, high);
            }

            // A coarse fan as a fallback for levels whose solution is a bank shot or a mechanism trigger.
            for (float yaw = cannon.minYaw; yaw <= cannon.maxYaw + 0.01f; yaw += Mathf.Max(2f, (cannon.maxYaw - cannon.minYaw) / 8f))
            {
                for (float pitch = cannon.minPitch; pitch <= cannon.maxPitch + 0.01f; pitch += Mathf.Max(2f, (cannon.maxPitch - cannon.minPitch) / 5f))
                {
                    AddUnique(fan, new ShotSpec(yaw, pitch));
                }
            }
        }

        private static void AddUnique(List<ShotSpec> list, ShotSpec shot)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (Mathf.Abs(list[i].Yaw - shot.Yaw) < 0.35f && Mathf.Abs(list[i].Pitch - shot.Pitch) < 0.35f) return;
            }

            list.Add(shot);
        }

        /// <summary>Finds yaw/pitch whose predicted path passes closest to <paramref name="point"/>.</summary>
        public bool AimAt(BuiltLevel built, CannonDefinition cannon, ProjectileDef projectile, Vector3 point, bool highArc, out ShotSpec shot)
        {
            Vector3 pivot = cannon.position + Vector3.up * CannonRig.PivotHeight;
            Vector3 flat = point - pivot;
            flat.y = 0f;
            float yawWorld = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
            float yaw = Mathf.DeltaAngle(cannon.baseYaw, yawWorld);
            shot = default;
            if (yaw < cannon.minYaw - 0.01f || yaw > cannon.maxYaw + 0.01f) return false;

            // Ballistic estimate, then refine the pitch with the real predictor (bisection on height at the target's range).
            float speed = cannon.speed * projectile.SpeedScale;
            float g = -UnityEngine.Physics.gravity.y;
            float x = flat.magnitude;
            float y = point.y - pivot.y;
            float v2 = speed * speed;
            float disc = v2 * v2 - g * (g * x * x + 2f * y * v2);
            if (disc < 0f) return false;
            float root = Mathf.Sqrt(disc);
            float angle = Mathf.Atan((v2 + (highArc ? root : -root)) / (g * x)) * Mathf.Rad2Deg;
            if (angle < cannon.minPitch || angle > cannon.maxPitch) return false;

            // Bracket around the analytic estimate (bisection over the whole range would cross arc regimes).
            float lo = Mathf.Max(cannon.minPitch, angle - 5f);
            float hi = Mathf.Min(cannon.maxPitch, angle + 5f);
            float pitch = angle;
            for (int iteration = 0; iteration < 14; iteration++)
            {
                float error = HeightErrorAtRange(built, cannon, projectile, yaw, pitch, point);
                if (float.IsNaN(error)) break;
                // Low arc: more pitch → higher; high arc (past 45°-ish) more pitch → lower at the same range.
                bool raise = highArc ? error > 0f : error < 0f;
                if (raise)
                {
                    lo = pitch;
                }
                else
                {
                    hi = pitch;
                }

                pitch = (lo + hi) * 0.5f;
                if (Mathf.Abs(error) < 0.03f) break;
            }

            shot = new ShotSpec(yaw, Mathf.Clamp(pitch, cannon.minPitch, cannon.maxPitch));
            return true;
        }

        private float HeightErrorAtRange(BuiltLevel built, CannonDefinition cannon, ProjectileDef projectile, float yaw, float pitch, Vector3 point)
        {
            Vector3 muzzle = CannonRig.MuzzlePosition(cannon, yaw, pitch);
            Vector3 velocity = CannonRig.LaunchVelocity(cannon, projectile, yaw, pitch, 1f);
            _predictor.Predict(_physics, muzzle, velocity, projectile.Radius, projectile.Ferrous, built.ForceFields, 6f, 200f, 0);
            Vector3 flatTarget = new Vector3(point.x, 0f, point.z);
            Vector3 flatMuzzle = new Vector3(muzzle.x, 0f, muzzle.z);
            float range = Vector3.Distance(flatTarget, flatMuzzle);
            List<Vector3> pts = _predictor.Points;
            for (int i = 1; i < pts.Count; i++)
            {
                float r0 = Vector3.Distance(new Vector3(pts[i - 1].x, 0f, pts[i - 1].z), flatMuzzle);
                float r1 = Vector3.Distance(new Vector3(pts[i].x, 0f, pts[i].z), flatMuzzle);
                if (r1 >= range && r0 <= range)
                {
                    float t = r1 - r0 > 1e-5f ? (range - r0) / (r1 - r0) : 0f;
                    float h = Mathf.Lerp(pts[i - 1].y, pts[i].y, t);
                    return h - point.y;
                }
            }

            return float.NaN;
        }

        public void Dispose()
        {
            _debris.ReleaseAll(null);
            _meshes.Dispose();
            if (_scene.IsValid() && _scene.isLoaded) SceneManager.UnloadSceneAsync(_scene);
        }
    }
}
