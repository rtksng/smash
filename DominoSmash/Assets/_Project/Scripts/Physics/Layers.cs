using DominoSmash.Core;
using UnityEngine;

namespace DominoSmash.Physics
{
    /// <summary>
    /// Physics layers. Names are created by the project setup tool; indices are resolved once at startup so
    /// a renamed layer degrades to Default with a warning instead of silently breaking collision filtering.
    /// </summary>
    public static class Layers
    {
        public const string StructureName = "Structure";
        public const string DebrisName = "Debris";
        public const string ProjectileName = "Projectile";
        public const string EnvironmentName = "Environment";
        public const string SensorName = "Sensor";

        public static int Structure { get; private set; }
        public static int Debris { get; private set; }
        public static int Projectile { get; private set; }
        public static int Environment { get; private set; }
        public static int Sensor { get; private set; }

        /// <summary>Everything a trajectory preview should stop at.</summary>
        public static int AimMask { get; private set; }

        private static bool _resolved;

        /// <summary>Forces the next <see cref="Resolve"/> to look the layers up again (editor setup).</summary>
        public static void ResetCache()
        {
            _resolved = false;
        }

        public static void Resolve()
        {
            if (_resolved) return;
            Structure = Find(StructureName);
            Debris = Find(DebrisName);
            Projectile = Find(ProjectileName);
            Environment = Find(EnvironmentName);
            Sensor = Find(SensorName);
            AimMask = (1 << Structure) | (1 << Environment) | (1 << 0);
            _resolved = true;
        }

        private static int Find(string name)
        {
            int layer = LayerMask.NameToLayer(name);
            if (layer < 0)
            {
                Log.Warn("Layers", "Physics layer '" + name + "' is missing; run DominoSmash > Project Setup. Using Default.");
                return 0;
            }

            return layer;
        }

        public static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            Transform t = go.transform;
            for (int i = 0; i < t.childCount; i++) SetLayerRecursive(t.GetChild(i).gameObject, layer);
        }
    }
}
