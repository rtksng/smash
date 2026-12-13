using UnityEngine;

namespace DominoSmash.Gameplay
{
    public enum VfxKind
    {
        Dust,
        Shards,
        Sparkle,
        Confetti,
        Smoke,
        Flash,
        Ring
    }

    /// <summary>
    /// Procedural particle effects. One world-space particle system per effect kind; bursts are emitted with
    /// explicit parameters, so there is no per-effect instantiation or pooling cost. Particle counts scale
    /// with the quality tier.
    /// </summary>
    public sealed class VfxService : MonoBehaviour
    {
        private ParticleSystem[] _systems;
        private float _density = 1f;
        private readonly System.Random _random = new System.Random(1234);

        public bool Initialized => _systems != null;

        /// <summary>0..1 particle density (quality tier and reduced-motion setting).</summary>
        public float Density
        {
            get => _density;
            set => _density = Mathf.Clamp(value, 0.1f, 1.5f);
        }

        public void Initialize(Material particleTemplate)
        {
            int count = System.Enum.GetValues(typeof(VfxKind)).Length;
            _systems = new ParticleSystem[count];
            for (int i = 0; i < count; i++) _systems[i] = CreateSystem((VfxKind)i, particleTemplate);
        }

        private ParticleSystem CreateSystem(VfxKind kind, Material template)
        {
            var go = new GameObject("VFX " + kind);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.startSpeed = 0f;
            main.maxParticles = kind == VfxKind.Confetti ? 500 : kind == VfxKind.Flash || kind == VfxKind.Ring ? 24 : 320;
            main.gravityModifier = kind switch
            {
                VfxKind.Shards => 1.1f,
                VfxKind.Confetti => 0.28f,
                VfxKind.Dust => -0.02f,
                VfxKind.Smoke => -0.05f,
                VfxKind.Sparkle => -0.1f,
                _ => 0f
            };
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = false;

            ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            float fadeIn = kind == VfxKind.Confetti || kind == VfxKind.Shards ? 0f : 0.08f;
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(fadeIn > 0f ? 0f : 1f, 0f), new GradientAlphaKey(1f, Mathf.Max(0.01f, fadeIn)), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;

            ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = kind switch
            {
                VfxKind.Dust => new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.5f, 1f, 1.4f)),
                VfxKind.Smoke => new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.8f)),
                VfxKind.Ring => new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.2f, 1f, 1.6f)),
                VfxKind.Flash => new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.2f)),
                _ => new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.6f))
            };

            if (kind == VfxKind.Dust || kind == VfxKind.Smoke || kind == VfxKind.Confetti || kind == VfxKind.Sparkle)
            {
                ParticleSystem.LimitVelocityOverLifetimeModule limit = ps.limitVelocityOverLifetime;
                limit.enabled = true;
                limit.drag = kind == VfxKind.Confetti ? 1.2f : 2.6f;
                limit.multiplyDragByParticleSize = false;
            }

            if (kind == VfxKind.Confetti || kind == VfxKind.Shards)
            {
                ParticleSystem.RotationOverLifetimeModule rotation = ps.rotationOverLifetime;
                rotation.enabled = true;
                rotation.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            }

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sortingFudge = kind == VfxKind.Flash ? -10f : 0f;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (template != null)
            {
                var material = new Material(template) { name = "VFX " + kind, mainTexture = ParticleTextures.For(kind) };
                renderer.sharedMaterial = material;
            }

            ps.Play();
            return ps;
        }

        private float Rand(float min, float max)
        {
            return min + (float)_random.NextDouble() * (max - min);
        }

        private Vector3 RandomDirection()
        {
            float z = Rand(-1f, 1f);
            float a = Rand(0f, Mathf.PI * 2f);
            float r = Mathf.Sqrt(1f - z * z);
            return new Vector3(r * Mathf.Cos(a), z, r * Mathf.Sin(a));
        }

        private int Scaled(int count)
        {
            return Mathf.Max(1, Mathf.RoundToInt(count * _density));
        }

        private void Emit(VfxKind kind, Vector3 position, Vector3 velocity, Color color, float size, float lifetime, float rotation = 0f)
        {
            if (_systems == null) return;
            var p = new ParticleSystem.EmitParams
            {
                position = position,
                velocity = velocity,
                startColor = color,
                startSize = size,
                startLifetime = lifetime,
                rotation = rotation,
                applyShapeToPosition = false
            };
            _systems[(int)kind].Emit(p, 1);
        }

        public void Dust(Vector3 position, Color color, float scale, int count = 8)
        {
            color.a = 0.75f;
            Color tinted = Color.Lerp(color, new Color(0.95f, 0.93f, 0.9f, 0.75f), 0.45f);
            for (int i = 0, n = Scaled(count); i < n; i++)
            {
                Vector3 d = RandomDirection();
                d.y = Mathf.Abs(d.y) * 0.6f + 0.15f;
                Emit(VfxKind.Dust, position + d * 0.15f * scale, d * Rand(0.8f, 2.6f) * scale, tinted, Rand(0.35f, 0.75f) * scale, Rand(0.5f, 0.9f), Rand(0f, 360f));
            }
        }

        public void Shards(Vector3 position, Vector3 direction, Color color, float scale, int count = 14)
        {
            color.a = 1f;
            for (int i = 0, n = Scaled(count); i < n; i++)
            {
                Vector3 d = (RandomDirection() + direction * 0.6f + Vector3.up * 0.5f).normalized;
                Color c = Color.Lerp(color, Color.white, Rand(0f, 0.6f));
                Emit(VfxKind.Shards, position, d * Rand(2.5f, 7f) * scale, c, Rand(0.07f, 0.18f) * scale, Rand(0.5f, 1.1f), Rand(0f, 360f));
            }
        }

        public void Sparkle(Vector3 position, Color color, float scale, int count = 18)
        {
            for (int i = 0, n = Scaled(count); i < n; i++)
            {
                Vector3 d = RandomDirection();
                d.y = Mathf.Abs(d.y) + 0.2f;
                Color c = Color.Lerp(color, Color.white, Rand(0.2f, 0.7f));
                Emit(VfxKind.Sparkle, position + d * 0.2f, d * Rand(1.5f, 4.5f) * scale, c, Rand(0.18f, 0.38f) * scale, Rand(0.6f, 1.2f), Rand(0f, 360f));
            }

            Emit(VfxKind.Flash, position, Vector3.zero, new Color(color.r, color.g, color.b, 0.9f), 2.2f * scale, 0.28f);
            Emit(VfxKind.Ring, position, Vector3.zero, new Color(1f, 1f, 1f, 0.85f), 2.8f * scale, 0.45f);
        }

        public void Confetti(Vector3 position, float scale, int count = 40, float upward = 6f)
        {
            Color[] palette = ConfettiPalette;
            for (int i = 0, n = Scaled(count); i < n; i++)
            {
                Vector3 d = RandomDirection();
                d.y = Mathf.Abs(d.y) * 1.2f + 0.3f;
                Color c = palette[_random.Next(palette.Length)];
                Emit(VfxKind.Confetti, position + d * 0.2f, d.normalized * Rand(upward * 0.5f, upward) * scale, c, Rand(0.12f, 0.24f) * scale, Rand(1.6f, 2.8f), Rand(0f, 360f));
            }
        }

        public void Pop(Vector3 position, float radius)
        {
            Confetti(position, 1f, 60, 9f);
            Emit(VfxKind.Flash, position, Vector3.zero, new Color(1f, 0.95f, 0.7f, 0.95f), radius * 1.4f, 0.22f);
            Emit(VfxKind.Ring, position, Vector3.zero, new Color(1f, 0.85f, 0.95f, 0.9f), radius * 2.2f, 0.5f);
            Dust(position, new Color(1f, 0.8f, 0.9f), 1.6f, 12);
        }

        public void Muzzle(Vector3 position, Vector3 direction)
        {
            Emit(VfxKind.Flash, position, direction * 2f, new Color(1f, 0.92f, 0.65f, 1f), 1.6f, 0.12f);
            for (int i = 0, n = Scaled(10); i < n; i++)
            {
                Vector3 d = (direction + RandomDirection() * 0.45f).normalized;
                Emit(VfxKind.Smoke, position + d * 0.2f, d * Rand(1.5f, 4.5f), new Color(0.92f, 0.92f, 0.95f, 0.7f), Rand(0.4f, 0.8f), Rand(0.6f, 1.1f), Rand(0f, 360f));
            }
        }

        public void Celebrate(Vector3 position, float spread)
        {
            for (int k = 0; k < 3; k++)
            {
                Vector3 offset = new Vector3(Rand(-spread, spread), Rand(0f, spread * 0.3f), Rand(-spread * 0.5f, spread * 0.5f));
                Confetti(position + offset, 1.2f, 50, 8f);
            }
        }

        public void Clear()
        {
            if (_systems == null) return;
            for (int i = 0; i < _systems.Length; i++) _systems[i].Clear(true);
        }

        private static readonly Color[] ConfettiPalette =
        {
            new Color(1f, 0.42f, 0.37f), new Color(1f, 0.76f, 0.24f), new Color(0.18f, 0.77f, 0.71f), new Color(0.3f, 0.55f, 1f),
            new Color(0.65f, 0.48f, 1f), new Color(0.43f, 0.83f, 0.54f), new Color(0.95f, 0.36f, 0.6f)
        };
    }

    /// <summary>Particle sprites generated at startup (no texture assets needed).</summary>
    public static class ParticleTextures
    {
        private static Texture2D _soft;
        private static Texture2D _star;
        private static Texture2D _ring;
        private static Texture2D _square;

        public static Texture2D For(VfxKind kind)
        {
            switch (kind)
            {
                case VfxKind.Sparkle: return Star;
                case VfxKind.Ring: return Ring;
                case VfxKind.Confetti:
                case VfxKind.Shards:
                    return Square;
                default: return Soft;
            }
        }

        public static Texture2D Soft => _soft != null ? _soft : _soft = Generate("ds_soft", 64, (x, y) => Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y)), 1.6f));

        public static Texture2D Square => _square != null
            ? _square
            : _square = Generate("ds_square", 32, (x, y) => Mathf.Clamp01((1f - Mathf.Max(Mathf.Abs(x), Mathf.Abs(y))) * 6f));

        public static Texture2D Ring => _ring != null
            ? _ring
            : _ring = Generate("ds_ring", 128, (x, y) =>
            {
                float r = Mathf.Sqrt(x * x + y * y);
                return Mathf.Clamp01(1f - Mathf.Abs(r - 0.82f) * 9f);
            });

        public static Texture2D Star => _star != null
            ? _star
            : _star = Generate("ds_star", 64, (x, y) =>
            {
                float r = Mathf.Sqrt(x * x + y * y);
                float cross = Mathf.Clamp01(1f - Mathf.Min(Mathf.Abs(x), Mathf.Abs(y)) * 9f) * Mathf.Clamp01(1f - r);
                float core = Mathf.Pow(Mathf.Clamp01(1f - r * 2.2f), 1.5f);
                return Mathf.Clamp01(cross + core);
            });

        private static Texture2D Generate(string name, int size, System.Func<float, float, float> alpha)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size * 2f - 1f;
                    byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha(u, v)) * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }
    }
}
