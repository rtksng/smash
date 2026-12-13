using DominoSmash.Core;
using DominoSmash.Levels;
using DominoSmash.Physics;
using UnityEngine;

namespace DominoSmash.Gameplay
{
    public enum CameraMode
    {
        Overview,
        Aim,
        Action,
        Victory,
        Failure
    }

    /// <summary>
    /// Portrait-first camera: frames the level from behind the cannon, drifts toward the action during the chain
    /// reaction, then orbits for the victory moment. Uses unscaled time so it stays smooth in slow motion.
    /// Screen shake uses a trauma model and is disabled by the reduced-motion setting.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraDirector : MonoBehaviour
    {
        public Camera Camera;
        public bool ReducedMotion;
        public float ShakeScale = 1f;

        private BuiltLevel _built;
        private AimState _aim;
        private CameraMode _mode = CameraMode.Overview;
        private Vector3 _position;
        private Vector3 _lookAt;
        private float _fov = 60f;
        private float _modeTime;
        private float _trauma;
        private float _noiseTime;
        private Bounds _actionBounds;
        private bool _hasActionBounds;
        private bool _snapNext = true;

        public CameraMode Mode => _mode;

        private void Awake()
        {
            if (Camera == null) Camera = GetComponent<Camera>();
        }

        public void Bind(BuiltLevel built, AimState aim)
        {
            _built = built;
            _aim = aim;
            _hasActionBounds = false;
            _snapNext = true;
        }

        public void SetMode(CameraMode mode, bool snap = false)
        {
            if (_mode == mode && !snap) return;
            _mode = mode;
            _modeTime = 0f;
            if (snap) _snapNext = true;
            if (mode != CameraMode.Action) _hasActionBounds = false;
        }

        public void AddTrauma(float amount)
        {
            if (ReducedMotion) return;
            _trauma = Mathf.Clamp01(_trauma + amount * ShakeScale);
        }

        private void LateUpdate()
        {
            if (_built == null || _built.Level == null || Camera == null) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _modeTime += dt;
            ComputeDesired(dt, out Vector3 desiredPosition, out Vector3 desiredLook, out float desiredFov);
            if (_snapNext)
            {
                _position = desiredPosition;
                _lookAt = desiredLook;
                _fov = desiredFov;
                _snapNext = false;
            }
            else
            {
                float sharpness = _mode == CameraMode.Action ? 2.6f : _mode == CameraMode.Aim ? 4.5f : 2.2f;
                _position = Damp.Exp(_position, desiredPosition, sharpness, dt);
                _lookAt = Damp.Exp(_lookAt, desiredLook, sharpness * 1.3f, dt);
                _fov = Damp.Exp(_fov, desiredFov, 3f, dt);
            }

            Vector3 shakeOffset = Vector3.zero;
            float roll = 0f;
            if (_trauma > 0f)
            {
                _noiseTime += dt * 28f;
                float shake = _trauma * _trauma;
                shakeOffset = new Vector3(Mathf.PerlinNoise(_noiseTime, 0.1f) - 0.5f, Mathf.PerlinNoise(0.3f, _noiseTime) - 0.5f, 0f) * (0.7f * shake);
                roll = (Mathf.PerlinNoise(_noiseTime, 7.7f) - 0.5f) * 4f * shake;
                _trauma = Mathf.Max(0f, _trauma - dt * 1.8f);
            }

            Transform t = transform;
            Quaternion look = Quaternion.LookRotation((_lookAt - _position).normalized, Vector3.up);
            t.SetPositionAndRotation(_position + look * shakeOffset, look * Quaternion.Euler(0f, 0f, roll));
            Camera.fieldOfView = _fov;
        }

        private void ComputeDesired(float dt, out Vector3 position, out Vector3 lookAt, out float fov)
        {
            LevelDefinition level = _built.Level;
            CameraDefinition cam = level.camera;
            fov = PortraitFov(cam.fieldOfView, Camera.aspect);
            Vector3 cannon = level.cannon.position + Vector3.up * CannonRig.PivotHeight;
            Bounds content = _built.ContentBounds;
            content.Encapsulate(cannon);
            Bounds targets = _built.TargetBounds;
            Vector3 focus = cam.autoFrame ? Vector3.Lerp(content.center, targets.center, 0.35f) : cam.focus;
            float flatYaw = YawTowards(cannon, targets.center);
            float pitch = cam.pitch;

            switch (_mode)
            {
                case CameraMode.Overview:
                {
                    float yaw = flatYaw + Mathf.Sin(_modeTime * 0.6f) * (ReducedMotion ? 0f : 4f);
                    Frame(content, yaw, pitch + 8f, fov, cam.distanceScale * 1.05f, out position, out lookAt);
                    break;
                }
                case CameraMode.Aim:
                {
                    float follow = _aim != null ? _aim.Yaw * 0.25f : 0f;
                    Bounds framed = targets;
                    framed.Encapsulate(Vector3.Lerp(cannon, targets.center, 0.35f));
                    framed.Encapsulate(content.center);
                    Frame(framed, flatYaw + follow, pitch, fov, cam.distanceScale, out position, out lookAt);
                    // Keep the cannon in the lower part of the screen: the camera sits behind it.
                    Vector3 behind = cannon - Quaternion.Euler(0f, flatYaw + follow, 0f) * Vector3.forward * 4.5f + Vector3.up * 3.2f;
                    position = Vector3.Lerp(position, behind, 0.35f);
                    lookAt = Vector3.Lerp(lookAt, focus, 0.4f);
                    break;
                }
                case CameraMode.Action:
                {
                    UpdateActionBounds(targets);
                    Bounds framed = _hasActionBounds ? _actionBounds : targets;
                    framed.Encapsulate(targets.center);
                    float yaw = flatYaw + (ReducedMotion ? 0f : Mathf.Sin(_modeTime * 0.35f) * 6f);
                    Frame(framed, yaw, pitch + 4f, fov, cam.distanceScale * 0.95f, out position, out lookAt);
                    break;
                }
                case CameraMode.Victory:
                {
                    float orbit = ReducedMotion ? 0f : _modeTime * 14f;
                    Frame(targets.size.sqrMagnitude > 0.01f ? Union(targets, content.center) : content, flatYaw + 18f + orbit, pitch + 10f, fov,
                        cam.distanceScale * 0.9f, out position, out lookAt);
                    break;
                }
                default:
                {
                    Frame(content, flatYaw, pitch + 6f, fov, cam.distanceScale, out position, out lookAt);
                    break;
                }
            }
        }

        private void UpdateActionBounds(Bounds targets)
        {
            SimulationContext context = _built.Context;
            if (context == null) return;
            bool any = false;
            var bounds = new Bounds();
            for (int i = 0; i < context.Bodies.Count; i++)
            {
                SmashBody body = context.Bodies[i];
                if (body.Removed || body.Body == null || body.Body.isKinematic || body.Body.IsSleeping()) continue;
                if (body.Body.linearVelocity.sqrMagnitude < 0.5f) continue;
                Vector3 p = body.transform.position;
                if (p.y < context.KillY + 2f) continue;
                if (!any)
                {
                    bounds = new Bounds(p, Vector3.one);
                    any = true;
                }
                else
                {
                    bounds.Encapsulate(p);
                }
            }

            SmashBody projectile = context.Projectile;
            if (projectile != null && !projectile.Removed && projectile.gameObject.activeInHierarchy && projectile.transform.position.y > context.KillY + 2f)
            {
                if (!any)
                {
                    bounds = new Bounds(projectile.transform.position, Vector3.one);
                    any = true;
                }
                else
                {
                    bounds.Encapsulate(projectile.transform.position);
                }
            }

            if (!any) return;
            bounds.Encapsulate(targets);
            if (!_hasActionBounds)
            {
                _actionBounds = bounds;
                _hasActionBounds = true;
            }
            else
            {
                // Grow instantly, shrink slowly: the frame never jitters inward while debris flies.
                Vector3 min = Vector3.Min(bounds.min, Vector3.Lerp(_actionBounds.min, bounds.min, 0.02f));
                Vector3 max = Vector3.Max(bounds.max, Vector3.Lerp(_actionBounds.max, bounds.max, 0.02f));
                _actionBounds.SetMinMax(min, max);
            }
        }

        private static Bounds Union(Bounds a, Vector3 point)
        {
            a.Encapsulate(point);
            return a;
        }

        private static float YawTowards(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            d.y = 0f;
            return d.sqrMagnitude < 1e-4f ? 0f : Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }

        /// <summary>Vertical FOV that keeps a usable horizontal view on tall phones.</summary>
        public static float PortraitFov(float baseFov, float aspect)
        {
            if (aspect >= 1f) return baseFov;
            float horizontal = 44f * Mathf.Deg2Rad;
            float vertical = 2f * Mathf.Atan(Mathf.Tan(horizontal * 0.5f) / Mathf.Max(0.3f, aspect)) * Mathf.Rad2Deg;
            return Mathf.Clamp(vertical, baseFov, 72f);
        }

        /// <summary>Camera position that fits <paramref name="bounds"/> from the given yaw/pitch.</summary>
        public void Frame(Bounds bounds, float yaw, float pitch, float fov, float distanceScale, out Vector3 position, out Vector3 lookAt)
        {
            float radius = Mathf.Max(1.5f, bounds.extents.magnitude);
            float aspect = Mathf.Max(0.3f, Camera.aspect);
            float halfV = fov * 0.5f * Mathf.Deg2Rad;
            float halfH = Mathf.Atan(Mathf.Tan(halfV) * aspect);
            float half = Mathf.Min(halfV, halfH);
            float distance = radius / Mathf.Sin(half) * 0.92f * distanceScale;
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            lookAt = bounds.center;
            position = lookAt - rotation * Vector3.forward * distance;
            position.y = Mathf.Max(position.y, 1.2f);
        }
    }
}
