using UnityEngine;

namespace DominoSmash.Physics
{
    public enum BodyRole
    {
        Scenery,
        Target,
        Protected,
        Projectile,
        Debris,
        Mechanism,
        Environment
    }

    /// <summary>Called once per fixed physics step, before PhysX integrates (custom forces, motors, couplings).</summary>
    public interface ISimTickable
    {
        void SimTick(SimulationContext context, float deltaTime);
    }

    /// <summary>Receives activation signals routed through level links (pressure plates, timers...).</summary>
    public interface ISignalReceiver
    {
        void OnSignal(SimulationContext context, string action);
    }

    /// <summary>Notified just before a body breaks (e.g. pop crates release their burst).</summary>
    public interface IBreakHandler
    {
        void OnBreaking(SimulationContext context, SmashBody body);
    }

    /// <summary>A body that reacts to a nearby burst by lighting a short fuse instead of breaking instantly.</summary>
    public interface IIgnitable
    {
        void Ignite(float fuseSeconds);
    }

    public struct ImpactEvent
    {
        public Vector3 Point;
        public Vector3 Normal;
        public float Speed;
        public float Impulse;
        public ImpactSound Sound;
        public float Size;
        public SmashBody Body;
        public SmashBody Other;
        public bool ByProjectile;
    }

    public struct BreakEvent
    {
        public SmashBody Body;
        public Vector3 Point;
        public Vector3 Direction;
        public float Strength;
        public MaterialDef Material;
        public int Pieces;
        public BodyRole Role;
        public bool ByProjectile;
    }

    public struct ExplosionEvent
    {
        public Vector3 Position;
        public float Radius;
        public float Force;
    }

    public struct MechanismEvent
    {
        public SmashBody Body;
        public string Kind;
        public Vector3 Position;
    }

    public struct ActivitySample
    {
        public int AwakeBodies;
        public int MovingBodies;
        public float KineticEnergy;
    }
}
