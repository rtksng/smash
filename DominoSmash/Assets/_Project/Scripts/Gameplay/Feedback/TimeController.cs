using UnityEngine;

namespace DominoSmash.Gameplay
{
    /// <summary>
    /// Owns Time.timeScale: pause and slow motion never fight each other. The fixed physics step is never
    /// changed, so slow motion cannot alter simulation results (it only spaces the same steps further apart).
    /// </summary>
    public sealed class TimeController : MonoBehaviour
    {
        private float _slowScale = 1f;
        private float _slowUntil;
        private float _cooldownUntil;
        private float _current = 1f;
        private bool _paused;

        public bool SlowMotionEnabled = true;
        public bool IsPaused => _paused;
        public bool IsSlow => _current < 0.98f;

        public void SetPaused(bool paused)
        {
            _paused = paused;
            Time.timeScale = paused ? 0f : _current;
        }

        /// <summary>Eases into <paramref name="scale"/> and holds it for <paramref name="hold"/> real seconds.</summary>
        public bool TriggerSlowMotion(float scale, float hold, float cooldown = 1.2f)
        {
            if (!SlowMotionEnabled || _paused) return false;
            float now = Time.unscaledTime;
            if (now < _cooldownUntil && scale >= _slowScale) return false;
            _slowScale = Mathf.Clamp(scale, 0.1f, 1f);
            _slowUntil = now + hold;
            _cooldownUntil = _slowUntil + cooldown;
            return true;
        }

        public void ResetTime()
        {
            _slowScale = 1f;
            _slowUntil = 0f;
            _current = 1f;
            if (!_paused) Time.timeScale = 1f;
        }

        private void Update()
        {
            if (_paused) return;
            float now = Time.unscaledTime;
            float target = now < _slowUntil ? _slowScale : 1f;
            // Fast in, gentle out.
            float sharpness = target < _current ? 18f : 4.5f;
            _current = Mathf.Lerp(_current, target, 1f - Mathf.Exp(-sharpness * Time.unscaledDeltaTime));
            if (Mathf.Abs(_current - 1f) < 0.01f && target >= 1f) _current = 1f;
            Time.timeScale = _current;
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
        }
    }
}
