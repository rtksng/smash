using DominoSmash.Levels;
using UnityEngine;

namespace DominoSmash.Gameplay
{
    /// <summary>Current aim (degrees, relative to the cannon's base yaw) clamped to the level's cannon limits.</summary>
    public sealed class AimState
    {
        private CannonDefinition _cannon;

        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public float Power { get; private set; } = 1f;
        public int Version { get; private set; }

        public void Reset(CannonDefinition cannon)
        {
            _cannon = cannon;
            Yaw = Mathf.Clamp(cannon.startYaw, cannon.minYaw, cannon.maxYaw);
            Pitch = Mathf.Clamp(cannon.startPitch, cannon.minPitch, cannon.maxPitch);
            Power = 1f;
            Version++;
        }

        public void Set(float yaw, float pitch, float power)
        {
            if (_cannon == null) return;
            float newYaw = Mathf.Clamp(yaw, _cannon.minYaw, _cannon.maxYaw);
            float newPitch = Mathf.Clamp(pitch, _cannon.minPitch, _cannon.maxPitch);
            float newPower = _cannon.allowPower ? Mathf.Clamp(power, _cannon.minPower, 1f) : 1f;
            if (Mathf.Approximately(newYaw, Yaw) && Mathf.Approximately(newPitch, Pitch) && Mathf.Approximately(newPower, Power)) return;
            Yaw = newYaw;
            Pitch = newPitch;
            Power = newPower;
            Version++;
        }

        public void Nudge(float deltaYaw, float deltaPitch)
        {
            Set(Yaw + deltaYaw, Pitch + deltaPitch, Power);
        }

        public void SetPower(float power)
        {
            Set(Yaw, Pitch, power);
        }

        /// <summary>World-space launch direction for the given cannon.</summary>
        public static Vector3 Direction(CannonDefinition cannon, float yaw, float pitch)
        {
            return Quaternion.Euler(-pitch, cannon.baseYaw + yaw, 0f) * Vector3.forward;
        }

        // Solve at the moving muzzle, using the fixed step's semi-implicit gravity drop.
        // Bisection on the ascending (low-angle) branch avoids a second, high lob.
        public static bool TryAim(LevelDefinition level, ProjectileDef ball, Vector3 point, out float yaw, out float pitch)
        {
            CannonDefinition c = level.cannon;
            Vector3 d = point - c.position - Vector3.up * CannonRig.PivotHeight;
            yaw = Mathf.DeltaAngle(c.baseYaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
            pitch = 0;
            float distance = new Vector2(d.x, d.z).magnitude;
            if (distance <= CannonRig.BarrelLength || yaw < c.minYaw || yaw > c.maxYaw) return false;
            float lo = c.minPitch, hi = Mathf.Min(50f, c.maxPitch);
            float speed = c.speed * ball.SpeedScale;
            float Height(float degrees)
            {
                float a = degrees * Mathf.Deg2Rad;
                float t = (distance / Mathf.Cos(a) - CannonRig.BarrelLength) / speed;
                return distance * Mathf.Tan(a) + level.gravity * 0.5f * t * (t + Physics.PhysicsSetup.FixedDeltaTime);
            }
            if (Height(lo) > d.y || Height(hi) < d.y) return false;
            for (int i = 0; i < 20; i++)
            {
                pitch = (lo + hi) * 0.5f;
                if (Height(pitch) < d.y) lo = pitch;
                else hi = pitch;
            }
            return true;
        }

        public Vector3 Direction()
        {
            return _cannon == null ? Vector3.forward : Direction(_cannon, Yaw, Pitch);
        }
    }
}
