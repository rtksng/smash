using System;
using System.Collections.Generic;
using UnityEngine;

namespace DominoSmash.Physics
{
    /// <summary>
    /// Runtime physics configuration shared by the game and the validator. Project-level settings that have
    /// no runtime API (TGS solver, enhanced determinism) are written by the editor project setup.
    /// </summary>
    public static class PhysicsSetup
    {
        public const float FixedDeltaTime = 1f / 60f;
        public const int SolverIterations = 8;
        public const int SolverVelocityIterations = 2;

        /// <summary>
        /// Fragment budget. Part of the simulation rules (it decides when fragments fade), so it is identical on
        /// every device and in the validator; only rendering scales with the quality tier.
        /// </summary>
        public const int DebrisBudget = 160;

        /// <summary>
        /// Seconds an untouched level runs before the shot is fired, in the validator and in the game alike (the
        /// game runs these steps when it builds an attempt, then holds the level still until the player fires).
        /// </summary>
        public const float PreFireSeconds = 0.5f;

        /// <summary>Number of fixed steps in <see cref="PreFireSeconds"/>, rounded the way the solver rounds it.</summary>
        public static int PreFireSteps => Mathf.RoundToInt(PreFireSeconds / FixedDeltaTime);

        public static void Apply(float gravityY)
        {
            Layers.Resolve();
            UnityEngine.Physics.gravity = new Vector3(0f, gravityY, 0f);
            UnityEngine.Physics.defaultSolverIterations = SolverIterations;
            UnityEngine.Physics.defaultSolverVelocityIterations = SolverVelocityIterations;
            UnityEngine.Physics.sleepThreshold = 0.008f;
            UnityEngine.Physics.bounceThreshold = 1.4f;
            UnityEngine.Physics.defaultMaxDepenetrationVelocity = 3f;
            UnityEngine.Physics.defaultContactOffset = 0.01f;
            UnityEngine.Physics.queriesHitTriggers = false;
            Time.fixedDeltaTime = FixedDeltaTime;
            // Never run more than four physics steps in one frame: on a slow device the game slows down
            // gracefully instead of spiralling into ever longer frames.
            Time.maximumDeltaTime = FixedDeltaTime * 4f;
            ConfigureLayerMatrix();
        }

        public static void ConfigureLayerMatrix()
        {
            int sensor = Layers.Sensor;
            if (sensor == 0) return;
            for (int layer = 0; layer < 32; layer++)
            {
                bool collides = layer == Layers.Projectile || layer == Layers.Debris;
                UnityEngine.Physics.IgnoreLayerCollision(sensor, layer, !collides);
            }
        }

        public static int DynamicMask => (1 << Layers.Structure) | (1 << Layers.Debris) | (1 << Layers.Projectile);
    }

    public static class PhysicsQuery
    {
        private sealed class ColliderOrder : IComparer<Collider>
        {
            public static readonly ColliderOrder Instance = new ColliderOrder();

            public int Compare(Collider a, Collider b)
            {
                if (ReferenceEquals(a, b)) return 0;
                if (a == null) return 1;
                if (b == null) return -1;
                Vector3 pa = a.transform.position;
                Vector3 pb = b.transform.position;
                int c = pa.x.CompareTo(pb.x);
                if (c != 0) return c;
                c = pa.y.CompareTo(pb.y);
                if (c != 0) return c;
                c = pa.z.CompareTo(pb.z);
                if (c != 0) return c;
                return string.CompareOrdinal(a.name, b.name);
            }
        }

        /// <summary>Overlap query results are not guaranteed to be ordered; sort them so every consumer is deterministic.</summary>
        public static void SortDeterministic(Collider[] buffer, int count)
        {
            if (count > 1) Array.Sort(buffer, 0, count, ColliderOrder.Instance);
        }

        /// <summary>
        /// Collects each distinct non-kinematic rigidbody among the first <paramref name="count"/> colliders.
        /// </summary>
        public static void DistinctBodies(Collider[] buffer, int count, List<Rigidbody> result)
        {
            result.Clear();
            for (int i = 0; i < count; i++)
            {
                Rigidbody rb = buffer[i].attachedRigidbody;
                if (rb == null || rb.isKinematic || result.Contains(rb)) continue;
                result.Add(rb);
            }
        }
    }

    /// <summary>Something that accelerates bodies inside a region; also queried by the trajectory preview.</summary>
    public interface IForceField
    {
        /// <summary>True when the field is already on at the moment the shot is fired.</summary>
        bool ActiveAtFire { get; }

        Vector3 AccelerationAt(Vector3 position, bool ferrous);
    }
}
