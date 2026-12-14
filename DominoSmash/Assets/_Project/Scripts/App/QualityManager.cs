using System;
using DominoSmash.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DominoSmash.App
{
    public enum QualityTier
    {
        Low = 0,
        Medium = 1,
        High = 2
    }

    /// <summary>
    /// Picks a starting rendering tier from device capabilities, then steps down when measured frame rate stays below
    /// target during gameplay. It never steps back up within a session (a capped frame rate hides headroom, so
    /// stepping up would oscillate). Works on a runtime copy of the URP asset so project assets are never modified.
    /// Only rendering and cosmetic density change with the tier: the physics simulation, including the debris
    /// budget, is identical on every device.
    /// The detection thresholds are heuristics that have not yet been tuned on physical devices.
    /// </summary>
    public sealed class QualityManager
    {
        private const float WindowSeconds = 2.5f;
        private const float SlowFraction = 0.8f;
        private const int SlowWindowsToDowngrade = 2;

        private UniversalRenderPipelineAsset _asset;
        private float _windowTime;
        private int _windowFrames;
        private int _slowWindows;
        private float _cooldown;
        private int _targetFps = 60;
        private bool _initialized;

        public QualityTier Tier { get; private set; } = QualityTier.High;
        public QualityTier Detected { get; private set; } = QualityTier.High;
        public bool Adaptive { get; private set; } = true;
        public int Downgrades { get; private set; }
        public float LastWindowFps { get; private set; }
        public int TargetFps => _targetFps;

        public event Action<QualityTier> Changed;

        public void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            Detected = DetectTier();
            try
            {
                var source = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                if (source != null)
                {
                    _asset = UnityEngine.Object.Instantiate(source);
                    _asset.name = source.name + " (runtime)";
                    QualitySettings.renderPipeline = _asset;
                }
                else
                {
                    Log.Warn("Quality", "No URP asset is active; render-scale and MSAA tiers are disabled.");
                }
            }
            catch (Exception e)
            {
                Log.Warn("Quality", "Could not create a runtime URP asset: " + e.Message);
                _asset = null;
            }
        }

        /// <summary>Applies the player's choice: -1 = automatic (adaptive), 0..2 = fixed tier.</summary>
        public void SetPreference(int forcedTier, int targetFps)
        {
            _targetFps = targetFps >= 60 ? 60 : 30;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = _targetFps;
            Adaptive = forcedTier < 0;
            QualityTier tier;
            if (Adaptive)
            {
                // Keep a downgrade made earlier this session when an unrelated setting is re-applied.
                tier = Downgrades > 0 ? (QualityTier)Math.Min((int)Tier, (int)Detected) : Detected;
            }
            else
            {
                tier = (QualityTier)Mathf.Clamp(forcedTier, 0, 2);
            }

            ResetWindow();
            Apply(tier, true);
        }

        /// <summary>Feeds one frame. Only frames spent in active gameplay should be measured.</summary>
        public void Tick(float unscaledDeltaTime, bool measuring)
        {
            if (!Adaptive || (Tier == QualityTier.Low && _targetFps == 30)) return;
            // Hitches over half a second are loads or OS interruptions, not rendering cost.
            if (!measuring || unscaledDeltaTime <= 0f || unscaledDeltaTime > 0.5f) return;
            if (_cooldown > 0f)
            {
                _cooldown -= unscaledDeltaTime;
                return;
            }

            _windowTime += unscaledDeltaTime;
            _windowFrames++;
            if (_windowTime < WindowSeconds) return;
            float fps = _windowFrames / _windowTime;
            LastWindowFps = fps;
            ResetWindow();
            _slowWindows = fps < _targetFps * SlowFraction ? _slowWindows + 1 : 0;
            if (_slowWindows < SlowWindowsToDowngrade) return;
            _slowWindows = 0;
            Downgrades++;
            _cooldown = 4f;
            if (Tier == QualityTier.Low)
            {
                _targetFps = 30;
                Application.targetFrameRate = 30;
                return;
            }
            Log.Info("Quality", "Measured " + fps.ToString("F1") + " fps against a " + _targetFps + " fps target; lowering quality from " + Tier + ".");
            Apply((QualityTier)((int)Tier - 1), false);
        }

        public static QualityTier DetectTier()
        {
            if (!Application.isMobilePlatform) return QualityTier.High;
            int memory = SystemInfo.systemMemorySize;
            if (Application.platform == RuntimePlatform.IPhonePlayer) return memory >= 3500 ? QualityTier.High : QualityTier.Medium;
            if (SystemInfo.graphicsShaderLevel < 45 || memory < 3000) return QualityTier.Low;
            if (memory < 6000) return QualityTier.Medium;
            return QualityTier.High;
        }

        /// <summary>Particle density multiplier for the tier.</summary>
        public static float VfxDensity(QualityTier tier)
        {
            switch (tier)
            {
                case QualityTier.Low: return 0.5f;
                case QualityTier.Medium: return 0.8f;
                default: return 1f;
            }
        }

        private void ResetWindow()
        {
            _windowTime = 0f;
            _windowFrames = 0;
        }

        private void Apply(QualityTier tier, bool force)
        {
            if (!force && tier == Tier) return;
            Tier = tier;
            if (_asset != null)
            {
                _asset.renderScale = tier == QualityTier.High ? 1f : tier == QualityTier.Medium ? 0.85f : 0.7f;
                _asset.msaaSampleCount = tier == QualityTier.High ? 4 : tier == QualityTier.Medium ? 2 : 1;
                _asset.shadowDistance = tier == QualityTier.High ? 45f : tier == QualityTier.Medium ? 32f : 20f;
            }

            Changed?.Invoke(tier);
        }
    }
}
