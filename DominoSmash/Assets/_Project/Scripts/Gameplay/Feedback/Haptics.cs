using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace DominoSmash.Gameplay
{
    public enum HapticKind
    {
        Selection,
        Light,
        Medium,
        Heavy,
        Success,
        Failure
    }

    public interface IHaptics
    {
        bool Enabled { get; set; }
        void Play(HapticKind kind);
    }

    public static class HapticsFactory
    {
        public static IHaptics Create()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return new AndroidHaptics();
#elif UNITY_IOS && !UNITY_EDITOR
            return new IosHaptics();
#else
            return new NullHaptics();
#endif
        }
    }

    public sealed class NullHaptics : IHaptics
    {
        public bool Enabled { get; set; } = true;
        public int PlayCount { get; private set; }
        public HapticKind LastKind { get; private set; }

        public void Play(HapticKind kind)
        {
            if (!Enabled) return;
            PlayCount++;
            LastKind = kind;
        }
    }

    /// <summary>Base with throttling: at most one pulse per 50 ms so collapses don't buzz continuously.</summary>
    public abstract class ThrottledHaptics : IHaptics
    {
        private float _last = -1f;
        public bool Enabled { get; set; } = true;

        public void Play(HapticKind kind)
        {
            if (!Enabled) return;
            float now = Time.unscaledTime;
            if (kind != HapticKind.Success && kind != HapticKind.Failure && now - _last < 0.05f) return;
            _last = now;
            try
            {
                Emit(kind);
            }
            catch (System.Exception e)
            {
                Enabled = false;
                Debug.LogWarning("[Haptics] disabled after error: " + e.Message);
            }
        }

        protected abstract void Emit(HapticKind kind);
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    /// <summary>Android: predefined VibrationEffects on API 29+, amplitude one-shots on API 26+, legacy vibrate below.</summary>
    public sealed class AndroidHaptics : ThrottledHaptics
    {
        private readonly AndroidJavaObject _vibrator;
        private readonly AndroidJavaClass _effectClass;
        private readonly int _sdk;
        private readonly bool _hasAmplitude;

        public AndroidHaptics()
        {
            EnsurePermission();
            using (var version = new AndroidJavaClass("android.os.Build$VERSION")) _sdk = version.GetStatic<int>("SDK_INT");
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            {
                _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
            }

            if (_sdk >= 26) _effectClass = new AndroidJavaClass("android.os.VibrationEffect");
            _hasAmplitude = _vibrator != null && _sdk >= 26 && _vibrator.Call<bool>("hasAmplitudeControl");
            if (_vibrator == null || !_vibrator.Call<bool>("hasVibrator")) Enabled = false;
        }

        protected override void Emit(HapticKind kind)
        {
            if (_vibrator == null) return;
            if (_sdk >= 29)
            {
                // EFFECT_CLICK = 0, EFFECT_DOUBLE_CLICK = 1, EFFECT_TICK = 2, EFFECT_HEAVY_CLICK = 5
                int id = kind switch
                {
                    HapticKind.Selection => 2,
                    HapticKind.Light => 2,
                    HapticKind.Medium => 0,
                    HapticKind.Heavy => 5,
                    HapticKind.Success => 1,
                    _ => 5
                };
                using (AndroidJavaObject effect = _effectClass.CallStatic<AndroidJavaObject>("createPredefined", id)) _vibrator.Call("vibrate", effect);
                return;
            }

            long ms = kind switch
            {
                HapticKind.Selection => 8L,
                HapticKind.Light => 12L,
                HapticKind.Medium => 22L,
                HapticKind.Heavy => 40L,
                HapticKind.Success => 30L,
                _ => 60L
            };
            if (_sdk >= 26)
            {
                int amplitude = _hasAmplitude ? (kind == HapticKind.Heavy || kind == HapticKind.Failure ? 255 : kind == HapticKind.Medium ? 170 : 90) : -1;
                using (AndroidJavaObject effect = _effectClass.CallStatic<AndroidJavaObject>("createOneShot", ms, amplitude)) _vibrator.Call("vibrate", effect);
            }
            else
            {
                _vibrator.Call("vibrate", ms);
            }
        }

        // Referencing Handheld.Vibrate makes Unity add the VIBRATE permission to the Android manifest. It is called
        // from the constructor (the condition is never true) so managed code stripping cannot remove the reference.
        internal static void EnsurePermission()
        {
            if (Time.frameCount < 0) Handheld.Vibrate();
        }
    }
#endif

#if UNITY_IOS && !UNITY_EDITOR
    /// <summary>iOS: UIKit feedback generators through Plugins/iOS/DSHaptics.mm.</summary>
    public sealed class IosHaptics : ThrottledHaptics
    {
        [DllImport("__Internal")] private static extern void DSHaptics_Impact(int style);
        [DllImport("__Internal")] private static extern void DSHaptics_Notify(int type);
        [DllImport("__Internal")] private static extern void DSHaptics_Selection();

        protected override void Emit(HapticKind kind)
        {
            switch (kind)
            {
                case HapticKind.Selection: DSHaptics_Selection(); break;
                case HapticKind.Light: DSHaptics_Impact(0); break;
                case HapticKind.Medium: DSHaptics_Impact(1); break;
                case HapticKind.Heavy: DSHaptics_Impact(2); break;
                case HapticKind.Success: DSHaptics_Notify(0); break;
                default: DSHaptics_Notify(2); break;
            }
        }
    }
#endif
}
