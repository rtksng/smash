using System;
using DominoSmash.Physics;
using UnityEngine;

namespace DominoSmash.Gameplay
{
    /// <summary>
    /// Steps the current attempt's physics scene with exactly the sequence the headless solver uses:
    /// PreStep → PhysicsScene.Simulate (collision callbacks arrive during it) → PostStep.
    ///
    /// Every attempt lives in its own physics scene (see <see cref="LevelSession"/>), which Unity does not simulate
    /// by itself. This driver advances it by one fixed step per FixedUpdate and interpolates its bodies every frame so
    /// motion stays smooth on screen.
    ///
    /// Until the shot the level is frozen: the session runs the validator's pre-fire steps when it builds an attempt,
    /// and nothing is stepped again until the cannon fires. The shot therefore always starts from the state the
    /// validator simulated, however long the player aims.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class SimulationDriver : MonoBehaviour
    {
        public SimulationContext Context { get; private set; }

        /// <summary>Invoked after every step (including pre-fire steps) with the step's delta.</summary>
        public event Action<float> Stepped;

        public void Bind(SimulationContext context)
        {
            Context = context;
        }

        /// <summary>Advances the bound attempt by one fixed step.</summary>
        public void Step()
        {
            SimulationContext context = Context;
            if (context == null) return;
            PhysicsScene scene = context.PhysicsScene;
            if (!scene.IsValid()) return;
            const float dt = PhysicsSetup.FixedDeltaTime;
            // Interpolated bodies show in-between poses on screen. Put their simulated poses back first, so the step
            // reads, and hands to PhysX, exactly what the solver would.
            scene.ResetInterpolationPoses();
            context.PreStep(dt);
            scene.Simulate(dt);
            context.PostStep(dt);
            Stepped?.Invoke(dt);
        }

        private void FixedUpdate()
        {
            if (Context != null && Context.Fired) Step();
        }

        private void Update()
        {
            if (Context == null) return;
            PhysicsScene scene = Context.PhysicsScene;
            if (scene.IsValid()) scene.InterpolateBodies();
        }
    }
}
