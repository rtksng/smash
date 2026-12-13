using System.Collections.Generic;
using DominoSmash.Physics;
using UnityEngine;

namespace DominoSmash.Gameplay
{
    /// <summary>
    /// Predicts the cannonball's flight with the same discrete integrator PhysX uses (semi-implicit Euler at the
    /// fixed step) plus any force fields that are on at the moment of firing, and sweeps the ball's sphere
    /// along each step to find the first thing it would touch.
    /// </summary>
    public sealed class TrajectoryPredictor
    {
        public readonly List<Vector3> Points = new List<Vector3>(256);
        public bool HasHit;
        public Vector3 HitPoint;
        public Vector3 HitNormal;
        public Vector3 HitCenter;
        public Collider HitCollider;
        public float FlightTime;

        public void Predict(PhysicsScene scene, Vector3 origin, Vector3 velocity, float radius, bool ferrous, IReadOnlyList<IForceField> fields,
            float maxTime, float maxLength, int mask)
        {
            Points.Clear();
            HasHit = false;
            HitCollider = null;
            FlightTime = 0f;
            float dt = PhysicsSetup.FixedDeltaTime;
            Vector3 gravity = UnityEngine.Physics.gravity;
            Vector3 position = origin;
            Vector3 v = velocity;
            float length = 0f;
            Points.Add(position);
            int steps = Mathf.CeilToInt(maxTime / dt);
            for (int i = 0; i < steps; i++)
            {
                Vector3 acceleration = gravity;
                if (fields != null)
                {
                    for (int f = 0; f < fields.Count; f++)
                    {
                        if (fields[f].ActiveAtFire) acceleration += fields[f].AccelerationAt(position, ferrous);
                    }
                }

                v += acceleration * dt;
                Vector3 step = v * dt;
                float distance = step.magnitude;
                if (distance < 1e-6f) break;
                Vector3 direction = step / distance;
                // The ball's full radius: the marker must show where the real ball first touches, also when it only
                // clips an edge on the way past.
                if (scene.SphereCast(position, radius, direction, out RaycastHit hit, distance, mask, QueryTriggerInteraction.Ignore))
                {
                    HasHit = true;
                    HitPoint = hit.point;
                    HitNormal = hit.normal;
                    HitCollider = hit.collider;
                    HitCenter = position + direction * hit.distance;
                    Points.Add(HitCenter);
                    FlightTime += dt * (hit.distance / distance);
                    return;
                }

                position += step;
                length += distance;
                FlightTime += dt;
                Points.Add(position);
                if (length >= maxLength) return;
            }
        }

        /// <summary>Trims the prediction to the first <paramref name="fraction"/> of its length (aim-assist levels).</summary>
        public void Trim(float fraction, List<Vector3> output)
        {
            output.Clear();
            if (Points.Count == 0) return;
            if (fraction >= 0.999f)
            {
                output.AddRange(Points);
                return;
            }

            float total = 0f;
            for (int i = 1; i < Points.Count; i++) total += Vector3.Distance(Points[i - 1], Points[i]);
            float budget = total * Mathf.Clamp01(fraction);
            output.Add(Points[0]);
            float run = 0f;
            for (int i = 1; i < Points.Count; i++)
            {
                float segment = Vector3.Distance(Points[i - 1], Points[i]);
                if (run + segment >= budget)
                {
                    float t = segment > 1e-6f ? (budget - run) / segment : 0f;
                    output.Add(Vector3.Lerp(Points[i - 1], Points[i], t));
                    return;
                }

                run += segment;
                output.Add(Points[i]);
            }
        }
    }
}
