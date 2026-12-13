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

        public Vector3 Direction()
        {
            return _cannon == null ? Vector3.forward : Direction(_cannon, Yaw, Pitch);
        }
    }
}
