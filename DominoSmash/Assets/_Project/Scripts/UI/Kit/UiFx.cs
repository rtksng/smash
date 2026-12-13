using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace DominoSmash.UI
{
    /// <summary>
    /// Pooled 2D particles over the UI: sparkle bursts, confetti and rewards that fly into a counter. Each particle is
    /// a fixed-size element moved with transforms only (no layout work); the pool caps how many exist at once.
    /// </summary>
    public sealed class UiFx
    {
        private const int MaxParticles = 96;

        private struct Particle
        {
            public VisualElement Element;
            public Vector2 Position;
            public Vector2 Velocity;
            public float Rotation;
            public float Spin;
            public float Age;
            public float Life;
            public float Gravity;
            public float Drag;
            public float StartScale;
            public float EndScale;
            public bool Fade;
            // Fly-to particles follow a quadratic curve instead of physics.
            public bool Flying;
            public Vector2 From;
            public Vector2 Control;
            public VisualElement Target;
            public Action Arrived;
        }

        private readonly VisualElement _layer;
        private readonly Stack<VisualElement> _pool = new Stack<VisualElement>();
        private readonly List<Particle> _live = new List<Particle>(MaxParticles);
        private uint _seed = 2463534242u;

        public UiFx(VisualElement layer)
        {
            _layer = layer;
        }

        public int LiveCount => _live.Count;

        private float Rand()
        {
            _seed ^= _seed << 13;
            _seed ^= _seed >> 17;
            _seed ^= _seed << 5;
            return (_seed & 0xFFFFFF) / 16777216f;
        }

        private VisualElement Rent(string sprite, float size, Color tint)
        {
            VisualElement e = _pool.Count > 0 ? _pool.Pop() : CreateElement();
            Texture2D tex = Skin.Texture(sprite);
            e.style.backgroundImage = tex != null ? new StyleBackground(tex) : new StyleBackground(StyleKeyword.None);
            e.style.unityBackgroundImageTintColor = tint;
            e.style.width = size;
            e.style.height = size;
            e.style.marginLeft = -size * 0.5f;
            e.style.marginTop = -size * 0.5f;
            e.style.opacity = 1f;
            e.style.display = DisplayStyle.Flex;
            if (e.parent == null) _layer.Add(e);
            return e;
        }

        private static VisualElement CreateElement()
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            e.AddToClassList("ds-fx");
            return e;
        }

        private void Return(VisualElement e)
        {
            e.style.display = DisplayStyle.None;
            _pool.Push(e);
        }

        /// <summary>Radial burst at a panel position.</summary>
        public void Burst(Vector2 at, int count, string sprite, Color[] colors, float speed = 900f, float life = 0.7f, float size = 40f,
            float gravity = 1400f, float spreadDegrees = 360f, float directionDegrees = -90f)
        {
            if (Motion.Reduced) count = Mathf.Min(count, 6);
            for (int i = 0; i < count && _live.Count < MaxParticles; i++)
            {
                float angle = (directionDegrees + (Rand() - 0.5f) * spreadDegrees) * Mathf.Deg2Rad;
                float s = speed * (0.45f + 0.55f * Rand());
                Color c = colors != null && colors.Length > 0 ? colors[i % colors.Length] : Color.white;
                float sz = size * (0.6f + 0.6f * Rand());
                var p = new Particle
                {
                    Element = Rent(sprite, sz, c),
                    Position = at,
                    Velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * s,
                    Rotation = Rand() * 360f,
                    Spin = (Rand() - 0.5f) * 720f,
                    Life = life * (0.7f + 0.5f * Rand()),
                    Gravity = gravity,
                    Drag = 2.2f,
                    StartScale = 1f,
                    EndScale = 0.2f,
                    Fade = true
                };
                Place(ref p, 1f, 1f);
                _live.Add(p);
            }
        }

        /// <summary>Confetti shower from the top of a rectangle.</summary>
        public void Confetti(Rect area, int count)
        {
            if (Motion.Reduced) return;
            Color[] colors = { Palette.Hex("#FF5A7A"), Palette.Hex("#FFC83D"), Palette.Hex("#4CD7FF"), Palette.Hex("#7CE05A"), Palette.Hex("#B07CFF") };
            for (int i = 0; i < count && _live.Count < MaxParticles; i++)
            {
                var at = new Vector2(area.xMin + Rand() * area.width, area.yMin - 40f - Rand() * 160f);
                var p = new Particle
                {
                    Element = Rent("fx_confetti", 26f + Rand() * 16f, colors[i % colors.Length]),
                    Position = at,
                    Velocity = new Vector2((Rand() - 0.5f) * 500f, 200f + Rand() * 500f),
                    Rotation = Rand() * 360f,
                    Spin = (Rand() - 0.5f) * 900f,
                    Life = 1.8f + Rand() * 1.2f,
                    Gravity = 900f,
                    Drag = 1.4f,
                    StartScale = 1f,
                    EndScale = 1f,
                    Fade = true
                };
                Place(ref p, 1f, 1f);
                _live.Add(p);
            }
        }

        /// <summary>
        /// Sends <paramref name="count"/> copies of a sprite from a panel position to a target element along curved
        /// paths; <paramref name="onEach"/> runs as each one lands (bump a counter, play a coin sound).
        /// </summary>
        public void FlyTo(string sprite, Vector2 from, VisualElement target, int count, float size, Action onEach, float stagger = 0.07f)
        {
            if (target == null) return;
            for (int i = 0; i < count && _live.Count < MaxParticles; i++)
            {
                Vector2 jitter = new Vector2((Rand() - 0.5f) * 160f, (Rand() - 0.5f) * 120f);
                var p = new Particle
                {
                    Element = Rent(sprite, size, Color.white),
                    From = from + jitter,
                    Position = from + jitter,
                    Control = from + jitter + new Vector2((Rand() - 0.5f) * 500f, -260f - Rand() * 240f),
                    Target = target,
                    Flying = true,
                    Age = -stagger * i,
                    Life = 0.62f + Rand() * 0.12f,
                    StartScale = 1.15f,
                    EndScale = 0.7f,
                    Arrived = onEach
                };
                p.Element.style.opacity = 0f;
                Place(ref p, 1f, 0f);
                _live.Add(p);
            }
        }

        public void Tick(float deltaTime)
        {
            for (int i = _live.Count - 1; i >= 0; i--)
            {
                Particle p = _live[i];
                p.Age += deltaTime;
                if (p.Age < 0f)
                {
                    _live[i] = p;
                    continue;
                }

                float t = Mathf.Clamp01(p.Age / p.Life);
                if (p.Flying)
                {
                    Vector2 end = UiKit.Center(p.Target);
                    float k = Motion.Evaluate(Ease.InOutCubic, t);
                    float u = 1f - k;
                    p.Position = u * u * p.From + 2f * u * k * p.Control + k * k * end;
                    Place(ref p, Mathf.Lerp(p.StartScale, p.EndScale, k), t < 0.08f ? t / 0.08f : 1f);
                }
                else
                {
                    p.Velocity.y += p.Gravity * deltaTime;
                    p.Velocity *= Mathf.Max(0f, 1f - p.Drag * deltaTime);
                    p.Position += p.Velocity * deltaTime;
                    p.Rotation += p.Spin * deltaTime;
                    float alpha = p.Fade ? 1f - Mathf.Clamp01((t - 0.55f) / 0.45f) : 1f;
                    Place(ref p, Mathf.Lerp(p.StartScale, p.EndScale, t), alpha);
                }

                if (t >= 1f)
                {
                    Action arrived = p.Arrived;
                    Return(p.Element);
                    _live.RemoveAt(i);
                    arrived?.Invoke();
                    continue;
                }

                _live[i] = p;
            }
        }

        private static void Place(ref Particle p, float scale, float alpha)
        {
            VisualElement e = p.Element;
            e.style.translate = new Translate(p.Position.x, p.Position.y);
            e.style.scale = new Scale(new Vector3(scale, scale, 1f));
            e.style.rotate = new Rotate(new Angle(p.Rotation, AngleUnit.Degree));
            e.style.opacity = alpha;
        }

        public void Clear()
        {
            for (int i = 0; i < _live.Count; i++) Return(_live[i].Element);
            _live.Clear();
        }
    }
}
