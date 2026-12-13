using UnityEngine;

namespace DominoSmash.Core
{
    public static class UnityObjectUtil
    {
        /// <summary>Destroys in play mode, destroys immediately in edit mode (edit-mode tests and editor tools).</summary>
        public static void SafeDestroy(Object target)
        {
            if (target == null) return;
            if (Application.isPlaying)
            {
                Object.Destroy(target);
            }
            else
            {
                Object.DestroyImmediate(target);
            }
        }

        public static T GetOrAdd<T>(this GameObject go) where T : Component
        {
            T component = go.GetComponent<T>();
            return component != null ? component : go.AddComponent<T>();
        }
    }
}
