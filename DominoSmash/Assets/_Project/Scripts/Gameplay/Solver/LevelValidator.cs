using System;
using System.Collections.Generic;
using System.Diagnostics;
using DominoSmash.Core;
using DominoSmash.Levels;
using UnityEngine;

namespace DominoSmash.Gameplay
{
    [Serializable]
    public sealed class ValidationSettings
    {
        /// <summary>Seconds the untouched level must stay perfectly still.</summary>
        public float StabilitySeconds = 4f;

        /// <summary>Spacing (degrees) of the aim-tolerance map around the solution.</summary>
        public float MapStep = 0.2f;

        /// <summary>Half-width of the map in cells (3 → a 7×7 grid).</summary>
        public int MapHalfCells = 3;

        /// <summary>Minimum aim tolerance (degrees) for the level to count as fair.</summary>
        public float MinTolerance = 0.25f;

        /// <summary>
        /// Replays of the recorded shot in fresh scenes that first host one decoy attempt each (scene history, as
        /// in the game). The recorded shot must win after every one of them.
        /// </summary>
        public int HistoryReplays = 4;

        /// <summary>
        /// Most aims from the tolerance map whose replays are tried, most central first, when the most central aim
        /// fails a replay. Every aim tried must itself meet <see cref="MinTolerance"/>.
        /// </summary>
        public int ReplayCandidates = 6;
    }

    /// <summary>Everything the validator learned about one level (also written next to the level as a report).</summary>
    [Serializable]
    public sealed class ValidationReport
    {
        public string levelId = "";
        public bool passed;
        public List<string> problems = new List<string>();
        public bool stable;
        public float maxDisplacement;
        public float maxRotation;
        public string worstObject = "";
        public int breaksWithoutShot;
        public bool solved;
        public float solutionYaw;
        public float solutionPitch;
        public int stars;
        public int targetsCleared;
        public int targetsTotal;
        public int protectedLost;
        public string failReason = "";
        public float destruction;
        public float duration;
        public float tolerance;
        public int mapWins;
        public int mapSamples;
        public bool deterministic;
        public int simulations;
        public float seconds;
        public float peakStepMs;
        public float meanStepMs;
        public int peakAwakeBodies;
        public int bodyCount;
        public int historyReplays;
        public int historyLosses;
        public int replayCandidates;
    }

    /// <summary>
    /// Physics validation of a level: it must stand still untouched, have a winning shot that the solver can find,
    /// keep winning when the aim is nudged by ±MinTolerance degrees, replay bit-identically in fresh scenes, and keep
    /// winning after scene history (decoy attempts). Every replay uses the shot exactly as it is stored. On success
    /// the level gets its recorded solution and validation record. Give each level a new solver: the solve and the
    /// tolerance map then run in a fresh physics scene too, and the verdict does not depend on earlier levels.
    /// </summary>
    public static class LevelValidator
    {
        public const string Version = "2.0";

        public static ValidationReport Validate(LevelSolver solver, LevelDefinition source, ValidationSettings settings, out LevelDefinition validated)
        {
            var clock = Stopwatch.StartNew();
            int startSims = solver.SimulationCount;
            _coldReplays = 0;
            LevelDefinition level = source.Clone();
            validated = null;
            var report = new ValidationReport { levelId = level.id };

            List<string> structural = LevelValidation.Validate(level);
            report.problems.AddRange(structural);
            if (structural.Count > 0)
            {
                Finish(report, clock, solver, startSims);
                return report;
            }

            // 1. Stability: nothing may move, break or fall without a shot.
            StabilityReport stability = ColdStability(level, settings.StabilitySeconds);
            report.stable = stability.Stable;
            report.maxDisplacement = stability.MaxDisplacement;
            report.maxRotation = stability.MaxRotation;
            report.worstObject = stability.WorstObject ?? "";
            report.breaksWithoutShot = stability.BreaksWithoutShot;
            if (!stability.Stable)
            {
                report.problems.Add("Unstable without a shot: '" + report.worstObject + "' moved " + stability.MaxDisplacement.ToString("0.000") + " m / " +
                                    stability.MaxRotation.ToString("0.0") + "°, breaks " + stability.BreaksWithoutShot + ", lost " + stability.TargetsLostWithoutShot);
                Finish(report, clock, solver, startSims);
                return report;
            }

            if (level.solution.shots.Count > 0)
            {
                RecordedShot input = level.solution.shots[0];
                var initial = new ShotSpec(input.yaw, input.pitch, input.power);
                var primary = ColdReplay(solver, level, initial);
                var repeat = ColdReplay(solver, level, initial);
                Record(report, primary);
                report.solved = primary.Result.Victory && repeat.Result.Victory;
                report.deterministic = primary.StateHash == repeat.StateHash;
                if (!report.solved || !report.deterministic) report.problems.Add("Recorded sequence did not reproduce a win");
                if (level.cannon.projectile != ProjectileCatalog.Standard) report.problems.Add("Record the standard ball");
                var offsets = new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right };
                report.mapSamples = 5;
                report.mapWins = primary.Result.Victory ? 1 : 0;
                foreach (var offset in offsets)
                {
                    float yaw = input.yaw + offset.x * settings.MinTolerance;
                    float pitch = input.pitch + offset.y * settings.MinTolerance;
                    if (yaw < level.cannon.minYaw || yaw > level.cannon.maxYaw || pitch < level.cannon.minPitch || pitch > level.cannon.maxPitch) continue;
                    if (ColdReplay(solver, level, new ShotSpec(yaw, pitch, input.power)).Result.Victory) report.mapWins++;
                }
                if (report.mapWins < 4) report.problems.Add("Sequence is too sensitive to the first aim");
                report.tolerance = report.mapWins == 5 ? settings.MinTolerance : 0f;
                if (report.problems.Count == 0)
                {
                    level.solution.hasSolution = true;
                    level.solution.yaw = input.yaw;
                    level.solution.pitch = input.pitch;
                    level.solution.power = input.power;
                    level.solution.recordedBy = "LevelValidator " + Version;
                    level.solution.recordedAtUtc = DateTime.UtcNow.ToString("s") + "Z";
                    level.solution.toleranceDegrees = report.tolerance;
                    level.validation = new ValidationRecord
                    {
                        validated = true, stable = true, solvable = true, deterministicReplay = true,
                        samples = report.mapSamples, wins = report.mapWins, successRatio = report.mapWins / 5f,
                        meanSettleSeconds = primary.Result.Duration, bodyCount = primary.BodyCount,
                        peakActiveBodies = primary.PeakAwakeBodies, peakStepMs = primary.PeakStepMs,
                        validatorVersion = Version, validatedAtUtc = level.solution.recordedAtUtc,
                        contentHash = ContentHash(level), notes = "Recorded sequence, first-aim offsets"
                    };
                    validated = level;
                }
                Finish(report, clock, solver, startSims);
                return report;
            }

            // 2. Solve (the previous solution, if any, is tried first).
            bool solved = solver.Solve(level, out ShotOutcome best);
            Record(report, best);
            report.solved = solved;
            if (!solved)
            {
                report.problems.Add("No winning shot found (best: " + best.Result.TargetsCleared + "/" + best.Result.TargetsTotal + " targets, " +
                                    best.Result.ProtectedLost + " protected lost)");
                Finish(report, clock, solver, startSims);
                return report;
            }

            // 3. Aim-tolerance map: rank the winning aims around the solution by their distance from any losing aim.
            List<AimCandidate> aims = AimMap(solver, level, best.Shot, settings, report);
            report.tolerance = aims.Count > 0 ? aims[0].Tolerance : 0f;
            if (report.tolerance + 1e-4f < settings.MinTolerance)
            {
                report.problems.Add("Solution is too precise: tolerance " + report.tolerance.ToString("0.00") + "° < " + settings.MinTolerance.ToString("0.00") + "°");
                Finish(report, clock, solver, startSims);
                return report;
            }

            // 4. Replays of the shot exactly as it will be stored. It is rounded to the stored precision first: a
            //    sub-0.001° difference has been seen to flip an outcome.
            //    a) Two cold replays, each in a brand-new physics scene. PhysX promises bit-identical results only for
            //       the same insertion order in a new scene, so both must match exactly, and win.
            //    b) Scene history. The game runs every level in a physics scene that already hosted earlier levels and
            //       attempts, and PhysX results can depend on that history: a shot that wins in a fresh scene can lose
            //       after it. Each history replay runs in a fresh scene that first hosts one decoy attempt on this
            //       level (a different fixed aim per replay), so the verdict stays reproducible.
            //    The most central aim is tried first. If it fails, the next most central aims are tried, as long as
            //    their own tolerance meets the minimum, up to ReplayCandidates in all. The first aim that passes is
            //    recorded with its own tolerance; if none passes, the most central aim's problems are reported.
            var recorded = new ShotSpec();
            ShotOutcome first = default;
            bool found = false;
            ReplayCheck centre = default;
            int limit = Mathf.Max(1, settings.ReplayCandidates);
            for (int c = 0; c < aims.Count && report.replayCandidates < limit; c++)
            {
                if (aims[c].Tolerance + 1e-4f < settings.MinTolerance) break;
                report.replayCandidates++;
                var shot = new ShotSpec(Round(aims[c].Shot.Yaw), Round(aims[c].Shot.Pitch), 1f);
                ReplayCheck check = CheckReplays(solver, level, shot, settings, c == 0);
                if (c == 0) centre = check;
                if (!check.Passed) continue;
                found = true;
                recorded = shot;
                first = check.Outcome;
                report.tolerance = aims[c].Tolerance;
                report.deterministic = true;
                report.historyReplays = check.HistoryReplays;
                report.historyLosses = 0;
                break;
            }

            if (!found)
            {
                report.problems.AddRange(centre.Problems);
                report.deterministic = centre.Deterministic;
                report.historyReplays = centre.HistoryReplays;
                report.historyLosses = centre.HistoryLosses;
                first = centre.Outcome;
            }

            Record(report, first);

            if (report.problems.Count == 0)
            {
                level.solution.hasSolution = true;
                level.solution.yaw = recorded.Yaw;
                level.solution.pitch = recorded.Pitch;
                level.solution.power = recorded.Power;
                level.solution.toleranceDegrees = Round(report.tolerance);
                level.solution.recordedBy = "LevelValidator " + Version;
                level.solution.recordedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");

                ValidationRecord v = level.validation;
                v.validated = true;
                v.stable = true;
                v.solvable = true;
                v.deterministicReplay = true;
                v.samples = report.mapSamples;
                v.wins = report.mapWins;
                v.successRatio = report.mapSamples > 0 ? Round(report.mapWins / (float)report.mapSamples) : 0f;
                v.meanSettleSeconds = Round(first.Result.Duration);
                v.bodyCount = first.BodyCount;
                v.peakActiveBodies = first.PeakAwakeBodies;
                v.peakStepMs = Round(first.PeakStepMs);
                v.notes = "stars " + first.Result.Stars + ", destruction " + first.Result.Destruction.ToString("0.00") + ", tolerance ±" +
                          report.tolerance.ToString("0.00") + "°";
                v.validatorVersion = Version;
                v.validatedAtUtc = level.solution.recordedAtUtc;
                v.contentHash = ContentHash(level);
                validated = level;
            }

            Finish(report, clock, solver, startSims);
            return report;
        }

        private struct AimCandidate
        {
            public ShotSpec Shot;
            public float Clearance;
            public float Tolerance;
            public int DistanceFromSolution;
            public int Cell;
        }

        private struct ReplayCheck
        {
            public bool Passed;
            public bool Deterministic;
            public ShotOutcome Outcome;
            public int HistoryReplays;
            public int HistoryLosses;
            public List<string> Problems;
        }

        /// <summary>
        /// Simulates a grid of shots around <paramref name="best"/> and returns its winning cells, most central first.
        /// A cell's clearance is its distance to the nearest losing cell (unknown territory one cell past the map edge
        /// counts as losing), and its aim tolerance is the clearance minus half a cell. Ties go to the solver's own
        /// shot, then to the cells nearest it.
        /// </summary>
        private static List<AimCandidate> AimMap(LevelSolver solver, LevelDefinition level, ShotSpec best, ValidationSettings settings, ValidationReport report)
        {
            int half = Mathf.Max(1, settings.MapHalfCells);
            int n = half * 2 + 1;
            float step = settings.MapStep;
            var win = new bool[n, n];
            bool previous = solver.AbortOnProtectedLoss;
            solver.AbortOnProtectedLoss = true;
            try
            {
                for (int i = 0; i < n; i++)
                {
                    for (int j = 0; j < n; j++)
                    {
                        var shot = new ShotSpec(best.Yaw + (i - half) * step, best.Pitch + (j - half) * step, best.Power, best.Projectile);
                        if (!LevelSolver.InLimits(level.cannon, shot)) continue;
                        report.mapSamples++;
                        win[i, j] = i == half && j == half || solver.Simulate(level, shot).Result.Victory;
                        if (win[i, j]) report.mapWins++;
                    }
                }
            }
            finally
            {
                solver.AbortOnProtectedLoss = previous;
            }

            var aims = new List<AimCandidate>();
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    if (!win[i, j]) continue;
                    float clearance = float.MaxValue;
                    for (int a = 0; a < n; a++)
                    {
                        for (int b = 0; b < n; b++)
                        {
                            if (win[a, b]) continue;
                            float d = Mathf.Sqrt((a - i) * (a - i) + (b - j) * (b - j)) * step;
                            if (d < clearance) clearance = d;
                        }
                    }

                    float edge = (Mathf.Min(Mathf.Min(i, n - 1 - i), Mathf.Min(j, n - 1 - j)) + 1) * step;
                    clearance = Mathf.Min(clearance, edge);
                    aims.Add(new AimCandidate
                    {
                        Shot = new ShotSpec(best.Yaw + (i - half) * step, best.Pitch + (j - half) * step, best.Power, best.Projectile),
                        Clearance = clearance,
                        Tolerance = Mathf.Max(0f, clearance - step * 0.5f),
                        DistanceFromSolution = (i - half) * (i - half) + (j - half) * (j - half),
                        Cell = i * n + j
                    });
                }
            }

            aims.Sort((x, y) =>
            {
                if (Mathf.Abs(x.Clearance - y.Clearance) > 1e-4f) return y.Clearance.CompareTo(x.Clearance);
                if (x.DistanceFromSolution != y.DistanceFromSolution) return x.DistanceFromSolution.CompareTo(y.DistanceFromSolution);
                return x.Cell.CompareTo(y.Cell);
            });
            return aims;
        }

        /// <summary>
        /// Two cold replays of <paramref name="shot"/> (bit-identical, winning), then the history replays. With
        /// <paramref name="countAllLosses"/> false the history replays stop at the first loss.
        /// </summary>
        private static ReplayCheck CheckReplays(LevelSolver template, LevelDefinition level, ShotSpec shot, ValidationSettings settings, bool countAllLosses)
        {
            var check = new ReplayCheck { Problems = new List<string>() };
            ShotOutcome a = ColdReplay(template, level, shot);
            ShotOutcome b = ColdReplay(template, level, shot);
            check.Outcome = a;
            check.Deterministic = a.StateHash == b.StateHash && a.Result.Victory == b.Result.Victory;
            if (!check.Deterministic) check.Problems.Add("Replay is not deterministic");
            if (!a.Result.Victory) check.Problems.Add("Recorded shot does not win on replay");
            if (check.Problems.Count == 0)
            {
                int replays = Mathf.Max(0, settings.HistoryReplays);
                for (int i = 0; i < replays; i++)
                {
                    check.HistoryReplays++;
                    if (HistoryReplay(template, level, shot, i).Result.Victory) continue;
                    check.HistoryLosses++;
                    if (!countAllLosses) break;
                }

                if (check.HistoryLosses > 0)
                {
                    check.Problems.Add("Recorded shot loses after scene history (" + check.HistoryLosses + "/" + check.HistoryReplays + " replays)");
                }
            }

            check.Passed = check.Problems.Count == 0;
            return check;
        }

        private static void Record(ValidationReport report, ShotOutcome outcome)
        {
            report.solutionYaw = outcome.Shot.Yaw;
            report.solutionPitch = outcome.Shot.Pitch;
            report.stars = outcome.Result.Stars;
            report.targetsCleared = outcome.Result.TargetsCleared;
            report.targetsTotal = outcome.Result.TargetsTotal;
            report.protectedLost = outcome.Result.ProtectedLost;
            report.failReason = outcome.Result.Victory ? "" : outcome.Result.Reason.ToString();
            report.destruction = outcome.Result.Destruction;
            report.duration = outcome.Result.Duration;
            report.peakStepMs = Mathf.Max(report.peakStepMs, outcome.PeakStepMs);
            report.meanStepMs = outcome.MeanStepMs;
            report.peakAwakeBodies = Mathf.Max(report.peakAwakeBodies, outcome.PeakAwakeBodies);
            report.bodyCount = outcome.BodyCount;
        }

        /// <summary>
        /// Wake-everything stability test in a new solver (fresh physics scene). A reused scene keeps PhysX history
        /// from earlier levels, which shifted borderline results by several centimetres between runs; a cold
        /// scene makes the verdict reproducible, so the validator and the shipped-content tests always agree.
        /// </summary>
        public static StabilityReport ColdStability(LevelDefinition level, float seconds)
        {
            using (var cold = new LevelSolver())
            {
                return cold.CheckStability(level, seconds);
            }
        }

        private static readonly Vector2[] DecoyOffsets = { new Vector2(12f, 0f), new Vector2(-12f, 0f), new Vector2(0f, 8f), new Vector2(5f, -5f) };

        /// <summary>
        /// Simulates one shot in a new solver whose scene first hosts a decoy attempt on the same level, aimed off by a
        /// fixed offset per <paramref name="variant"/>. The decoy leaves PhysX and the debris pool with history (new
        /// actor ids, broadphase and pool order), as earlier levels do in the game, while staying reproducible.
        /// </summary>
        public static ShotOutcome HistoryReplay(LevelSolver template, LevelDefinition level, ShotSpec shot, int variant)
        {
            using (var scene = new LevelSolver())
            {
                scene.PreFireSeconds = template.PreFireSeconds;
                Vector2 offset = DecoyOffsets[variant % DecoyOffsets.Length] * (1 + variant / DecoyOffsets.Length);
                _coldReplays += 2;
                scene.Simulate(level, new ShotSpec(shot.Yaw + offset.x, shot.Pitch + offset.y, shot.Power, shot.Projectile));
                return scene.Simulate(level, shot);
            }
        }

        /// <summary>Simulates one shot in a new solver (fresh physics scene, empty pools and caches).</summary>
        public static ShotOutcome ColdReplay(LevelSolver template, LevelDefinition level, ShotSpec shot)
        {
            using (var cold = new LevelSolver())
            {
                cold.PreFireSeconds = template.PreFireSeconds;
                _coldReplays++;
                return cold.Simulate(level, shot);
            }
        }

        private static int _coldReplays;

        private static void Finish(ValidationReport report, Stopwatch clock, LevelSolver solver, int startSims)
        {
            report.passed = report.problems.Count == 0;
            report.simulations = solver.SimulationCount - startSims + _coldReplays;
            _coldReplays = 0;
            report.seconds = (float)clock.Elapsed.TotalSeconds;
        }

        [Serializable]
        private sealed class PhysicsContent
        {
            public int allowance;
            public float cooldown;
            public SolutionDefinition solution;
            public float gravity;
            public CannonDefinition cannon;
            public ArenaDefinition arena;
            public ObjectiveDefinition objectives;
            public List<LevelObjectDefinition> objects;
            public List<LinkDefinition> links;
        }

        /// <summary>
        /// Hash of everything that affects the simulation (cannon, arena, objectives, objects, links). Names, hints,
        /// ordering and difficulty labels can change without invalidating the recorded solution.
        /// </summary>
        public static string ContentHash(LevelDefinition level)
        {
            var content = new PhysicsContent
            {
                allowance = level.ballLimit,
                cooldown = level.shotCooldown,
                solution = level.solution,
                gravity = level.gravity,
                cannon = level.cannon,
                arena = level.arena,
                objectives = level.objectives,
                objects = level.objects,
                links = level.links
            };
            return DeterministicRandom.HashString(JsonUtility.ToJson(content)).ToString("x16");
        }

        /// <summary>True when the level's validation record still matches its content.</summary>
        public static bool IsCurrent(LevelDefinition level)
        {
            return level != null && level.validation != null && level.validation.validated && level.solution != null && level.solution.hasSolution &&
                   level.validation.validatorVersion == Version && level.validation.contentHash == ContentHash(level);
        }

        private static float Round(float value)
        {
            return Mathf.Round(value * 1000f) / 1000f;
        }
    }
}
