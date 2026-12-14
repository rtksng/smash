using DominoSmash.Levels;
using DominoSmash.Physics;
using UnityEngine;

namespace DominoSmash.Gameplay
{
    public enum FailReason
    {
        None,
        TargetsRemaining,
        ProtectedBroken,
        Abandoned,
        /// <summary>All targets fell, but a rule required every chain link to trigger.</summary>
        ChainIncomplete
    }

    public struct AttemptResult
    {
        public bool Victory;
        public int Stars;
        public float Destruction;
        public int TargetsCleared;
        public int TargetsTotal;
        public int ProtectedLost;
        public int ProtectedTotal;
        public int ChainLinksActivated;
        public int ChainLinksTotal;
        public float Duration;
        public int Breaks;
        public FailReason Reason;
        public bool TimedOut;

        public override string ToString()
        {
            return (Victory ? "WIN " + Stars + "*" : "FAIL " + Reason) + " targets " + TargetsCleared + "/" + TargetsTotal + " protected lost " +
                   ProtectedLost + " destruction " + Mathf.RoundToInt(Destruction * 100f) + "% chain " + ChainLinksActivated + "/" + ChainLinksTotal +
                   " t=" + Duration.ToString("0.00");
        }
    }

    /// <summary>
    /// Decides when an attempt is over. Shared verbatim by the game and the solver so "solvable" in the
    /// validator means solvable in the game.
    /// </summary>
    public sealed class SettleMonitor
    {
        private float _quietTime;
        private readonly ObjectiveDefinition _objectives;

        public SettleMonitor(ObjectiveDefinition objectives)
        {
            _objectives = objectives;
        }

        public bool Done { get; private set; }
        public bool TimedOut { get; private set; }

        public void Reset()
        {
            _quietTime = 0f;
            Done = false;
            TimedOut = false;
        }

        /// <summary>Call once per fixed step after the shot was fired.</summary>
        public bool Step(SimulationContext context, float deltaTime)
        {
            if (Done) return true;
            float sinceFire = context.TimeSinceFire;
            if (context.HasPendingSignals) return false;
            bool overdue = sinceFire >= _objectives.maxSimulationTime;

            // Give the ball a moment to leave the barrel before anything can count as "settled".
            if (sinceFire < 0.6f) return false;

            bool won = context.TargetsTotal > 0 && context.TargetsCleared >= context.TargetsTotal;
            // In pure knock-down stages nothing can undo the last clear.
            if (won && _objectives.toppleBlocks && context.ProtectedTotal == 0 &&
                !_objectives.requireAllMechanisms && context.ChainLinksActivated == context.ChainLinksTotal &&
                _objectives.minDestruction <= 0 && context.Time - context.LastClearTime >= 0.86f)
                return Done = true;
            float required = won ? Mathf.Min(0.6f, _objectives.settleSeconds) : _objectives.settleSeconds;
            if (context.IsActive())
            {
                _quietTime = 0f;
            }
            else
            {
                _quietTime += deltaTime;
            }

            // Nothing has happened for a long time even though something still drifts (e.g. a rolling ball).
            bool stale = context.Time - context.LastEventTime > 4f && sinceFire > 3f;
            if (_quietTime >= required || ((stale || overdue) && !context.IsActive(0.36f, 0.8f)))
            {
                TimedOut = overdue;
                Done = true;
            }
            return Done;
        }
    }

    public static class OutcomeEvaluator
    {
        public static AttemptResult Evaluate(SimulationContext context, ObjectiveDefinition objectives, bool timedOut)
        {
            var result = new AttemptResult
            {
                TargetsCleared = context.TargetsCleared,
                TargetsTotal = context.TargetsTotal,
                ProtectedLost = context.ProtectedLost,
                ProtectedTotal = context.ProtectedTotal,
                ChainLinksActivated = context.ChainLinksActivated,
                ChainLinksTotal = context.ChainLinksTotal,
                Destruction = context.ComputeDestruction(),
                Duration = context.Time - context.FirstFireTime,
                Breaks = context.BreakCount,
                TimedOut = timedOut
            };

            bool targetsOk = !objectives.clearAllTargets || (result.TargetsTotal > 0 && result.TargetsCleared >= result.TargetsTotal);
            bool protectedOk = !objectives.protectAll || result.ProtectedLost == 0;
            bool destructionOk = result.Destruction >= objectives.minDestruction;
            bool mechanismsOk = !objectives.requireAllMechanisms || result.ChainLinksActivated >= result.ChainLinksTotal;
            result.Victory = targetsOk && protectedOk && destructionOk && mechanismsOk;
            if (!result.Victory)
            {
                result.Reason = !protectedOk ? FailReason.ProtectedBroken : FailReason.TargetsRemaining;
                result.Stars = 0;
                return result;
            }

            result.Stars = 1;
            if (result.Destruction >= objectives.twoStarDestruction) result.Stars = 2;
            bool chainComplete = result.ChainLinksTotal > 0
                ? result.ChainLinksActivated >= result.ChainLinksTotal
                : result.Destruction >= Mathf.Min(0.95f, objectives.twoStarDestruction + 0.3f);
            if (result.Stars == 2 && chainComplete) result.Stars = 3;
            return result;
        }
    }
}
