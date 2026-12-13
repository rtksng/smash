using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace DominoSmash.UI
{
    public enum Ease
    {
        Linear,
        OutQuad,
        InQuad,
        InOutQuad,
        OutCubic,
        InCubic,
        InOutCubic,
        OutBack,
        InBack,
        OutSine,
        InOutSine,
        /// <summary>Up and back down: 0 -> 1 -> 0 (for bumps and flashes).</summary>
        Hump
    }

    /// <summary>
    /// Small tween engine for UI Toolkit elements, ticked with unscaled time by the router. Tweens are structs in a
    /// list, so starting one allocates nothing unless a completion callback is passed. Every tween can be
    /// interrupted (<see cref="Kill"/>), and with Reduce Motion decorative movement is skipped or shortened.
    /// </summary>
    public static class Motion
    {
        private struct Tween
        {
            public int Id;
            public VisualElement Target;
            public float From;
            public float To;
            public float Duration;
            public float Elapsed;
            public Ease Ease;
            public Action<VisualElement, float> Apply;
            public Action Done;
            public int Loops; // -1 forever
            public bool PingPong;
            public bool Alive;
        }

        private static readonly List<Tween> Active = new List<Tween>(128);
        private static int _nextId = 1;

        /// <summary>Set from the player's Reduce Motion setting.</summary>
        public static bool Reduced;

        public static readonly Action<VisualElement, float> SetScale = (e, v) => e.style.scale = new Scale(new Vector3(v, v, 1f));
        public static readonly Action<VisualElement, float> SetOpacity = (e, v) => e.style.opacity = v;
        public static readonly Action<VisualElement, float> SetRotate = (e, v) => e.style.rotate = new Rotate(new Angle(v, AngleUnit.Degree));
        public static readonly Action<VisualElement, float> SetY = (e, v) => e.style.translate = new Translate(CurrentX(e), v);
        public static readonly Action<VisualElement, float> SetX = (e, v) => e.style.translate = new Translate(v, CurrentY(e));

        public static int ActiveCount => Active.Count;

        public static float Evaluate(Ease ease, float t)
        {
            t = Mathf.Clamp01(t);
            switch (ease)
            {
                case Ease.OutQuad: return 1f - (1f - t) * (1f - t);
                case Ease.InQuad: return t * t;
                case Ease.InOutQuad: return t < 0.5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) * 0.5f;
                case Ease.OutCubic: return 1f - Mathf.Pow(1f - t, 3f);
                case Ease.InCubic: return t * t * t;
                case Ease.InOutCubic: return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
                case Ease.OutBack:
                {
                    const float c1 = 1.70158f;
                    const float c3 = c1 + 1f;
                    float u = t - 1f;
                    return 1f + c3 * u * u * u + c1 * u * u;
                }
                case Ease.InBack:
                {
                    const float c1 = 1.70158f;
                    const float c3 = c1 + 1f;
                    return c3 * t * t * t - c1 * t * t;
                }
                case Ease.OutSine: return Mathf.Sin(t * Mathf.PI * 0.5f);
                case Ease.InOutSine: return -(Mathf.Cos(Mathf.PI * t) - 1f) * 0.5f;
                case Ease.Hump: return Mathf.Sin(t * Mathf.PI);
                default: return t;
            }
        }

        /// <summary>
        /// Animates a value from <paramref name="from"/> to <paramref name="to"/>. The start value is applied at once,
        /// so a delayed tween never flashes its end state.
        /// </summary>
        public static int Play(VisualElement target, float from, float to, float duration, Ease ease, Action<VisualElement, float> apply,
            float delay = 0f, Action done = null, int loops = 0, bool pingPong = false)
        {
            if (target == null || apply == null) return 0;
            apply(target, from);
            if (duration <= 0f && delay <= 0f)
            {
                apply(target, ease == Ease.Hump ? from : to);
                done?.Invoke();
                return 0;
            }

            var tween = new Tween
            {
                Id = _nextId++,
                Target = target,
                From = from,
                To = to,
                Duration = Mathf.Max(0.0001f, duration),
                Elapsed = -Mathf.Max(0f, delay),
                Ease = ease,
                Apply = apply,
                Done = done,
                Loops = loops,
                PingPong = pingPong,
                Alive = true
            };
            Active.Add(tween);
            return tween.Id;
        }

        /// <summary>Stops every tween on the element (optionally snapping each to its end value).</summary>
        public static void Kill(VisualElement target, bool complete = false)
        {
            for (int i = 0; i < Active.Count; i++)
            {
                Tween t = Active[i];
                if (!t.Alive || t.Target != target) continue;
                if (complete) t.Apply(t.Target, t.Ease == Ease.Hump ? t.From : t.To);
                t.Alive = false;
                Active[i] = t;
            }
        }

        public static void KillId(int id)
        {
            for (int i = 0; i < Active.Count; i++)
            {
                if (Active[i].Id != id) continue;
                Tween t = Active[i];
                t.Alive = false;
                Active[i] = t;
                return;
            }
        }

        public static void Tick(float deltaTime)
        {
            int count = Active.Count;
            for (int i = 0; i < count; i++)
            {
                Tween t = Active[i];
                if (!t.Alive) continue;
                t.Elapsed += deltaTime;
                if (t.Elapsed < 0f)
                {
                    Active[i] = t;
                    continue;
                }

                float p = t.Elapsed / t.Duration;
                bool finished = p >= 1f;
                float k = Evaluate(t.Ease, finished ? 1f : p);
                if (t.PingPong && (t.Loops != 0) && ((int)(t.Elapsed / t.Duration) % 2 == 1)) k = 1f - Evaluate(t.Ease, p - Mathf.Floor(p));
                t.Apply(t.Target, t.From + (t.To - t.From) * k);
                if (finished)
                {
                    if (t.Loops != 0)
                    {
                        if (t.Loops > 0) t.Loops--;
                        if (!t.PingPong) t.Elapsed -= t.Duration;
                        else if (t.Elapsed >= t.Duration * 2f) t.Elapsed -= t.Duration * 2f;
                    }
                    else
                    {
                        t.Alive = false;
                        Active[i] = t;
                        t.Done?.Invoke();
                        continue;
                    }
                }

                Active[i] = t;
            }

            // Compact (the list may have grown while callbacks ran).
            int write = 0;
            for (int read = 0; read < Active.Count; read++)
            {
                if (!Active[read].Alive) continue;
                if (write != read) Active[write] = Active[read];
                write++;
            }

            if (write < Active.Count) Active.RemoveRange(write, Active.Count - write);
        }

        public static void Clear()
        {
            Active.Clear();
        }

        /// <summary>Inline translate X (what this engine last wrote), 0 when unset.</summary>
        public static float CurrentX(VisualElement e)
        {
            StyleTranslate st = e.style.translate;
            return st.keyword == StyleKeyword.Undefined ? st.value.x.value : 0f;
        }

        public static float CurrentY(VisualElement e)
        {
            StyleTranslate st = e.style.translate;
            return st.keyword == StyleKeyword.Undefined ? st.value.y.value : 0f;
        }

        /// <summary>Inline uniform scale, 1 when unset.</summary>
        public static float CurrentScale(VisualElement e)
        {
            StyleScale st = e.style.scale;
            return st.keyword == StyleKeyword.Undefined ? st.value.value.x : 1f;
        }

        /// <summary>Inline opacity, 1 when unset.</summary>
        public static float CurrentOpacity(VisualElement e)
        {
            StyleFloat st = e.style.opacity;
            return st.keyword == StyleKeyword.Undefined ? st.value : 1f;
        }

        // ------------------------------------------------------------------ ready-made movements

        public static void FadeIn(VisualElement e, float duration = 0.2f, float delay = 0f)
        {
            Kill(e);
            Play(e, 0f, 1f, Reduced ? Mathf.Min(duration, 0.12f) : duration, Ease.OutQuad, SetOpacity, delay);
        }

        public static void FadeOut(VisualElement e, float duration = 0.16f, Action done = null)
        {
            Kill(e);
            Play(e, CurrentOpacity(e), 0f, duration, Ease.InQuad, SetOpacity, 0f, done);
        }

        /// <summary>Scale-and-fade entrance with one overshoot (cards, modals, rewards).</summary>
        public static void Pop(VisualElement e, float fromScale = 0.6f, float duration = 0.32f, float delay = 0f, Action done = null)
        {
            Kill(e);
            if (Reduced)
            {
                SetScale(e, 1f);
                Play(e, 0f, 1f, 0.12f, Ease.OutQuad, SetOpacity, delay, done);
                return;
            }

            Play(e, fromScale, 1f, duration, Ease.OutBack, SetScale, delay, done);
            Play(e, 0f, 1f, duration * 0.5f, Ease.OutQuad, SetOpacity, delay);
        }

        /// <summary>Quick grow-and-settle to draw the eye to a value that changed.</summary>
        public static void Bump(VisualElement e, float amount = 0.18f, float duration = 0.28f)
        {
            if (Reduced) return;
            Kill(e);
            Play(e, 0f, 1f, duration, Ease.Hump, (el, v) => SetScale(el, 1f + amount * v));
        }

        public static void SlideIn(VisualElement e, Vector2 offset, float duration = 0.28f, float delay = 0f)
        {
            Kill(e);
            if (Reduced)
            {
                e.style.translate = new Translate(0f, 0f);
                FadeIn(e, 0.12f, delay);
                return;
            }

            e.style.translate = new Translate(offset.x, offset.y);
            Play(e, 1f, 0f, duration, Ease.OutCubic, (el, v) => el.style.translate = new Translate(offset.x * v, offset.y * v), delay);
            Play(e, 0f, 1f, duration * 0.6f, Ease.OutQuad, SetOpacity, delay);
        }

        public static void Shake(VisualElement e, float amplitude = 14f, float duration = 0.4f)
        {
            if (Reduced) return;
            Kill(e);
            Play(e, 0f, 1f, duration, Ease.Linear, (el, v) =>
            {
                float decay = 1f - v;
                el.style.translate = new Translate(Mathf.Sin(v * Mathf.PI * 7f) * amplitude * decay, 0f);
            });
        }

        /// <summary>Endless gentle scale pulse for the main call to action.</summary>
        public static void Breathe(VisualElement e, float amount = 0.035f, float period = 1.6f)
        {
            if (Reduced) return;
            Play(e, 0f, 1f, period, Ease.Linear, (el, v) => SetScale(el, 1f + amount * (0.5f - 0.5f * Mathf.Cos(v * Mathf.PI * 2f))), 0f, null, -1);
        }

        /// <summary>Endless vertical bob (current level tile, coach hand).</summary>
        public static void Bob(VisualElement e, float pixels = 8f, float period = 1.4f)
        {
            if (Reduced) return;
            Play(e, 0f, 1f, period, Ease.Linear, (el, v) => el.style.translate = new Translate(0f, -pixels * (0.5f - 0.5f * Mathf.Cos(v * Mathf.PI * 2f))), 0f, null, -1);
        }

        /// <summary>Endless rotation (victory light rays).</summary>
        public static void Spin(VisualElement e, float degreesPerSecond = 12f)
        {
            if (Reduced) return;
            Play(e, 0f, 360f, 360f / Mathf.Max(1f, Mathf.Abs(degreesPerSecond)), Ease.Linear, SetRotate, 0f, null, -1);
        }

        /// <summary>Counts a label up from one number to another ("+120").</summary>
        public static void CountUp(Label label, int from, int to, float duration, string prefix = "", Action done = null, float delay = 0f)
        {
            Kill(label);
            if (Reduced || to == from)
            {
                label.text = prefix + to;
                done?.Invoke();
                return;
            }

            int last = int.MinValue;
            Play(label, from, to, duration, Ease.OutQuad, (el, v) =>
            {
                int n = Mathf.RoundToInt(v);
                if (n == last) return;
                last = n;
                ((Label)el).text = prefix + n;
            }, delay, done);
        }
    }
}
