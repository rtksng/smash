using UnityEngine;

namespace DominoSmash.Core
{
    /// <summary>
    /// Seeded xorshift64* generator. Anything that influences the physics outcome (debris velocities,
    /// fracture patterns) must use this instead of UnityEngine.Random so the game, the level validator
    /// and recorded solutions all see the same simulation for the same input.
    /// </summary>
    public sealed class DeterministicRandom
    {
        private ulong _state;

        public DeterministicRandom(ulong seed)
        {
            Reset(seed);
        }

        public void Reset(ulong seed)
        {
            _state = seed * 6364136223846793005UL + 1442695040888963407UL;
            if (_state == 0) _state = 0x9E3779B97F4A7C15UL;
            // Warm up so close seeds diverge quickly.
            for (int i = 0; i < 4; i++) NextUInt();
        }

        public uint NextUInt()
        {
            _state ^= _state >> 12;
            _state ^= _state << 25;
            _state ^= _state >> 27;
            return (uint)((_state * 2685821657736338717UL) >> 32);
        }

        /// <summary>Uniform float in [0, 1).</summary>
        public float NextFloat()
        {
            return (NextUInt() >> 8) * (1f / 16777216f);
        }

        public float Range(float min, float max)
        {
            return min + (max - min) * NextFloat();
        }

        /// <summary>Uniform int in [min, maxExclusive).</summary>
        public int Range(int min, int maxExclusive)
        {
            if (maxExclusive <= min) return min;
            return min + (int)(NextUInt() % (uint)(maxExclusive - min));
        }

        public bool Chance(float probability)
        {
            return NextFloat() < probability;
        }

        public Vector3 OnUnitSphere()
        {
            // Marsaglia (1972)
            while (true)
            {
                float x = Range(-1f, 1f);
                float y = Range(-1f, 1f);
                float s = x * x + y * y;
                if (s >= 1f || s < 1e-6f) continue;
                float f = 2f * Mathf.Sqrt(1f - s);
                return new Vector3(x * f, y * f, 1f - 2f * s);
            }
        }

        public Vector3 InsideUnitSphere()
        {
            return OnUnitSphere() * Mathf.Pow(NextFloat(), 1f / 3f);
        }

        public static ulong HashString(string text)
        {
            // FNV-1a 64-bit: stable across platforms and runtimes (string.GetHashCode is not).
            ulong hash = 14695981039346656037UL;
            if (text == null) return hash;
            for (int i = 0; i < text.Length; i++)
            {
                hash ^= text[i];
                hash *= 1099511628211UL;
            }

            return hash;
        }
    }
}
