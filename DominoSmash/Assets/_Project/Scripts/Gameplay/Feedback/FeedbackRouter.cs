using DominoSmash.Physics;
using UnityEngine;

namespace DominoSmash.Gameplay
{
    /// <summary>
    /// Turns simulation events into game feel: particles, sound, haptics, screen shake and slow motion.
    /// Purely presentational — it never touches simulation state, so it is absent in the headless solver.
    /// </summary>
    public sealed class FeedbackRouter
    {
        private readonly VfxService _vfx;
        private readonly AudioService _audio;
        private readonly IHaptics _haptics;
        private readonly CameraDirector _camera;
        private readonly TimeController _time;
        private SimulationContext _context;
        private Camera _view;
        private float _lastHeavyHaptic;

        public FeedbackRouter(VfxService vfx, AudioService audio, IHaptics haptics, CameraDirector camera, TimeController time)
        {
            _vfx = vfx;
            _audio = audio;
            _haptics = haptics;
            _camera = camera;
            _time = time;
        }

        public void Bind(SimulationContext context, Camera view)
        {
            Unbind();
            _context = context;
            _view = view;
            context.Impacted += OnImpact;
            if (_audio != null) context.Sliding += OnSlide;
            context.Broken += OnBroken;
            context.TargetCleared += OnTargetCleared;
            context.ProtectedLostEvent += OnProtectedLost;
            context.Exploded += OnExploded;
            context.MechanismTriggered += OnMechanism;
        }

        public void Unbind()
        {
            if (_context == null) return;
            _context.Impacted -= OnImpact;
            _context.Sliding -= OnSlide;
            _context.Broken -= OnBroken;
            _context.TargetCleared -= OnTargetCleared;
            _context.ProtectedLostEvent -= OnProtectedLost;
            _context.Exploded -= OnExploded;
            _context.MechanismTriggered -= OnMechanism;
            _context = null;
        }

        private float Pan(Vector3 world)
        {
            if (_view == null) return 0f;
            Vector3 viewport = _view.WorldToViewportPoint(world);
            return Mathf.Clamp((viewport.x - 0.5f) * 1.4f, -0.8f, 0.8f);
        }

        public void OnTurn(Vector3 position)
        {
            if (_audio?.Library != null) _audio.Play(_audio.Library.Plate, 0.24f, 1.35f, Pan(position), 0.6f);
        }

        public void OnFired(Vector3 muzzle, Vector3 direction)
        {
            _vfx?.Muzzle(muzzle, direction);
            if (_audio != null && _audio.Library != null) _audio.Play(_audio.Library.Cannon, 0.95f, Random.Range(0.96f, 1.04f), Pan(muzzle), 1f);
            if (_audio?.Library != null) _audio.Play(_audio.Library.Whoosh, 0.36f, 0.93f, Pan(muzzle + direction * 7f), 0.7f);
            _haptics?.Play(HapticKind.Medium);
            _camera?.AddTrauma(0.22f);
        }

        private float _lastSlide;
        private void OnSlide(SmashBody body, Vector3 p, float speed)
        {
            if (_audio?.Library == null || Time.unscaledTime - _lastSlide < 0.20f) return;
            _lastSlide = Time.unscaledTime;
            float weight = Mathf.Clamp01(body.Mass / 18f);
            float volume = Mathf.Lerp(0.07f, 0.23f, Mathf.Clamp01(speed / 6f));
            var clip = body.Material?.Sound == ImpactSound.Ice ? _audio.Library.Whoosh : _audio.Library.Creak;
            _audio.Play(clip, volume, 1.15f - weight * 0.48f, Pan(p), 0.22f);
        }

        private void OnImpact(ImpactEvent e)
        {
            _audio?.PlayContact(e, Pan(e.Point));
            if (e.Sound == ImpactSound.Metal && e.Speed > 5f) _vfx?.Sparkle(e.Point, new Color(1f, 0.79f, 0.38f), 0.35f);
            if (e.Speed > 3.5f && e.Body != null && e.Body.Material != null && e.Body.Role != BodyRole.Debris)
            {
                _vfx?.Dust(e.Point, e.Body.Material.BaseColor, Mathf.Clamp(e.Size, 0.4f, 1.4f), e.Speed > 8f ? 10 : 5);
            }

            if (e.ByProjectile && e.Speed > 6f)
            {
                _camera?.AddTrauma(Mathf.Clamp01(e.Speed / 40f));
                if (Time.unscaledTime - _lastHeavyHaptic > 0.12f)
                {
                    _lastHeavyHaptic = Time.unscaledTime;
                    _haptics?.Play(e.Speed > 14f ? HapticKind.Heavy : HapticKind.Light);
                }
            }
        }

        private void OnBroken(BreakEvent e)
        {
            MaterialDef material = e.Material;
            if (material == null) return;
            float scale = Mathf.Clamp(e.Body != null ? e.Body.SizeMetric : 1f, 0.4f, 1.6f);
            switch (material.Fracture)
            {
                case FractureStyle.Shatter:
                    _vfx?.Shards(e.Point, e.Direction, material.BaseColor, scale, 16);
                    _audio?.PlayShatter(e.Strength, Pan(e.Point));
                    break;
                case FractureStyle.Splinter:
                    _vfx?.Shards(e.Point, e.Direction, material.InnerColor, scale, 8);
                    _vfx?.Dust(e.Point, material.BaseColor, scale, 6);
                    _audio?.PlayImpact(material.Sound, 12f, scale * 2f, Pan(e.Point));
                    break;
                default:
                    _vfx?.Dust(e.Point, material.BaseColor, scale * 1.3f, 12);
                    _audio?.PlayImpact(material.Sound, 14f, scale * 2.5f, Pan(e.Point));
                    break;
            }

            _camera?.AddTrauma(0.06f * scale);
        }

        private void OnTargetCleared(SmashBody body)
        {
            Vector3 p = body.transform.position;
            Color color = body.Material != null ? body.Material.BaseColor : Color.magenta;
            _vfx?.Sparkle(p, color, 1f);
            if (_audio != null && _audio.Library != null)
            {
                float pitch = 1f + 0.08f * Mathf.Clamp(_context != null ? _context.TargetsCleared - 1 : 0, 0, 6);
                _audio.Play(_audio.Library.Chime, 0.9f, pitch, Pan(p), 0.95f);
            }

            _haptics?.Play(HapticKind.Medium);
            if (_context != null && _context.TargetsTotal >= 3 && _context.TargetsCleared >= _context.TargetsTotal && _context.TargetsTotal > 0)
            {
                // The final target: the signature slow-motion moment.
                _time?.TriggerSlowMotion(0.48f, 0.42f);
                _camera?.AddTrauma(0.3f);
            }
        }

        private void OnProtectedLost(SmashBody body)
        {
            Vector3 p = body.transform.position;
            _vfx?.Dust(p, new Color(0.95f, 0.4f, 0.4f), 1.2f, 10);
            if (_audio != null && _audio.Library != null) _audio.Play(_audio.Library.Failure, 0.6f, 1.1f, Pan(p), 0.9f);
            _haptics?.Play(HapticKind.Failure);
            _time?.TriggerSlowMotion(0.35f, 0.45f);
        }

        private void OnExploded(ExplosionEvent e)
        {
            _vfx?.Pop(e.Position, e.Radius);
            if (_audio != null && _audio.Library != null) _audio.Play(_audio.Library.Pop, 1f, Random.Range(0.92f, 1.08f), Pan(e.Position), 1f);
            _haptics?.Play(HapticKind.Heavy);
            _camera?.AddTrauma(0.45f);
            _time?.TriggerSlowMotion(0.5f, 0.22f, 0.6f);
        }

        private void OnMechanism(MechanismEvent e)
        {
            if (_audio == null || _audio.Library == null) return;
            AudioClip clip = e.Kind switch
            {
                "spring" => _audio.Library.Spring,
                "plate" => _audio.Library.Plate,
                "rope" => _audio.Library.RopeSnap,
                "bridge" => _audio.Library.Creak,
                _ => null
            };
            if (clip != null) _audio.Play(clip, 0.85f, 1f, Pan(e.Position), 0.8f);
            if (e.Kind == "rope") _vfx?.Dust(e.Position, new Color(0.8f, 0.65f, 0.45f), 0.5f, 5);
            _haptics?.Play(HapticKind.Light);
        }
    }
}
