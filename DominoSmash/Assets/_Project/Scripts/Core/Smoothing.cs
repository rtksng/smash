using UnityEngine;

namespace DominoSmash.Core
{
    /// <summary>Frame-rate independent smoothing helpers used by the camera, UI and cannon.</summary>
    public static class Damp
    {
        public static float Exp(float current, float target, float sharpness, float deltaTime)
        {
            return Mathf.Lerp(current, target, 1f - Mathf.Exp(-sharpness * deltaTime));
        }

        public static Vector3 Exp(Vector3 current, Vector3 target, float sharpness, float deltaTime)
        {
            return Vector3.Lerp(current, target, 1f - Mathf.Exp(-sharpness * deltaTime));
        }

        public static Quaternion Exp(Quaternion current, Quaternion target, float sharpness, float deltaTime)
        {
            return Quaternion.Slerp(current, target, 1f - Mathf.Exp(-sharpness * deltaTime));
        }

        public static float ExpAngle(float current, float target, float sharpness, float deltaTime)
        {
            return Mathf.LerpAngle(current, target, 1f - Mathf.Exp(-sharpness * deltaTime));
        }
    }

    /// <summary>Critically damped spring (no overshoot) — good for camera framing.</summary>
    public struct SpringFloat
    {
        public float Value;
        public float Velocity;

        public SpringFloat(float value)
        {
            Value = value;
            Velocity = 0f;
        }

        public float Step(float target, float omega, float deltaTime)
        {
            float x = omega * deltaTime;
            float exp = 1f / (1f + x + 0.48f * x * x + 0.235f * x * x * x);
            float change = Value - target;
            float temp = (Velocity + omega * change) * deltaTime;
            Velocity = (Velocity - omega * temp) * exp;
            Value = target + (change + temp) * exp;
            return Value;
        }
    }

    public struct SpringVector3
    {
        public Vector3 Value;
        public Vector3 Velocity;

        public SpringVector3(Vector3 value)
        {
            Value = value;
            Velocity = Vector3.zero;
        }

        public Vector3 Step(Vector3 target, float omega, float deltaTime)
        {
            float x = omega * deltaTime;
            float exp = 1f / (1f + x + 0.48f * x * x + 0.235f * x * x * x);
            Vector3 change = Value - target;
            Vector3 temp = (Velocity + omega * change) * deltaTime;
            Velocity = (Velocity - omega * temp) * exp;
            Value = target + (change + temp) * exp;
            return Value;
        }
    }

    /// <summary>Underdamped spring used for "juicy" UI and cannon recoil (allowed to overshoot).</summary>
    public struct BouncySpring
    {
        public float Value;
        public float Velocity;

        public float Step(float target, float stiffness, float damping, float deltaTime)
        {
            // Semi-implicit Euler, sub-stepped for stability at low frame rates.
            int steps = Mathf.Clamp(Mathf.CeilToInt(deltaTime / 0.008f), 1, 8);
            float dt = deltaTime / steps;
            for (int i = 0; i < steps; i++)
            {
                float force = (target - Value) * stiffness - Velocity * damping;
                Velocity += force * dt;
                Value += Velocity * dt;
            }

            return Value;
        }
    }

    public static class Ease
    {
        public static float OutCubic(float t)
        {
            t = Mathf.Clamp01(t) - 1f;
            return t * t * t + 1f;
        }

        public static float InOutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
        }

        public static float OutBack(float t, float overshoot = 1.70158f)
        {
            t = Mathf.Clamp01(t) - 1f;
            return t * t * ((overshoot + 1f) * t + overshoot) + 1f;
        }

        public static float OutElastic(float t)
        {
            t = Mathf.Clamp01(t);
            if (t <= 0f || t >= 1f) return t;
            const float c4 = 2f * Mathf.PI / 3f;
            return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * c4) + 1f;
        }
    }
}
