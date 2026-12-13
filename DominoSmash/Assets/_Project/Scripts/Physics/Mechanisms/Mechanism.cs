using System;
using DominoSmash.Levels;
using UnityEngine;

namespace DominoSmash.Physics
{
    /// <summary>When a powered mechanism starts working.</summary>
    public enum TriggerMode
    {
        /// <summary>Starts the moment the shot is fired, so outcomes never depend on how long the player aimed.</summary>
        OnFire,

        /// <summary>Waits for a level link (a pressure plate, a broken object, a cut rope...).</summary>
        OnSignal,

        /// <summary>Always on (only for fields that cannot move resting objects).</summary>
        Always
    }

    /// <summary>
    /// Base class for interactive level machinery. Simulation logic runs only in <see cref="SimTick"/> and
    /// signal/collision handlers, which execute identically in the game and in the headless validator.
    /// Purely cosmetic animation belongs in Update/LateUpdate, and it may only move or scale objects without
    /// colliders: Update never runs during a validator replay, and a collider moved between steps reaches PhysX at
    /// a moment that depends on frame timing.
    /// </summary>
    public abstract class Mechanism : MonoBehaviour, ISimTickable, ISignalReceiver
    {
        [NonSerialized] public SimulationContext Context;
        [NonSerialized] public LevelObjectDefinition Definition;
        [NonSerialized] public SmashBody Smash;
        [NonSerialized] public TriggerMode Mode;
        [NonSerialized] public bool Running;

        public string ObjectId => Definition != null ? Definition.id : name;

        public virtual void Setup(SimulationContext context, LevelObjectDefinition definition, SmashBody primary, TriggerMode defaultMode)
        {
            Context = context;
            Definition = definition;
            Smash = primary;
            Mode = ParseMode(definition.GetText("mode", null), defaultMode);
            context.RegisterTickable(this);
            context.RegisterReceiver(definition.id, this);
            if (Mode == TriggerMode.Always) Running = true;
        }

        public void SimTick(SimulationContext context, float deltaTime)
        {
            if (!Running && Mode == TriggerMode.OnFire && context.Fired)
            {
                Running = true;
                OnStarted(context);
            }

            Tick(context, deltaTime);
        }

        protected virtual void Tick(SimulationContext context, float deltaTime)
        {
        }

        public virtual void OnSignal(SimulationContext context, string action)
        {
            if (action == "deactivate" || action == "stop")
            {
                Running = false;
                return;
            }

            if (action == "toggle" && Running)
            {
                Running = false;
                return;
            }

            if (!Running)
            {
                Running = true;
                OnStarted(context);
            }
        }

        /// <summary>Called once when the mechanism switches on.</summary>
        protected virtual void OnStarted(SimulationContext context)
        {
            context.ReportMechanism(Smash, Definition != null ? Definition.type : "mechanism", ObjectId);
        }

        public static TriggerMode ParseMode(string text, TriggerMode fallback)
        {
            switch (text)
            {
                case "fire": return TriggerMode.OnFire;
                case "signal": return TriggerMode.OnSignal;
                case "always": return TriggerMode.Always;
                default: return fallback;
            }
        }
    }
}
