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
        /// <summary>Viewport height (from the bottom) of the cannon's pivot while aiming: low and centred, above the HUD's bottom bar.</summary>
        public const float AimCannonHeight = 0.21f;

        /// <summary>Viewport height the targets' centre is brought to while aiming, as far as the allowed camera heights reach.</summary>
        private const float AimTargetsHeight = 0.55f;

        /// <summary>Camera-to-cannon distance while aiming (times the level's zoom): the cannon reads clearly and leaves the field open.</summary>
        private const float AimCannonDistance = 8.8f;

        /// <summary>Range of the camera's elevation above the cannon while aiming, in degrees.</summary>
        private const float AimMinElevation = 16f;
        private const float AimMaxElevation = 50f;

        /// <summary>Targets stay this far (fraction of the width) inside the sides, and below this viewport height (the goals).</summary>
        private const float AimSideMargin = 0.07f;
        private const float AimTop = 0.8f;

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
                    Bounds structure = _built.ContentBounds;
                    fov = Mathf.Clamp(46f / Mathf.Max(Camera.aspect * 2f, 0.7f), 39f, 59f);
                    AimFraming(cannon, structure, YawTowards(cannon, structure.center), fov, cam.distanceScale, out position, out lookAt);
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

        /// <summary>
        /// Aim view, laid out around the HUD: the camera stands behind and above the cannon, whose pivot always lands
        /// low and centred on screen (<see cref="AimCannonHeight"/>, clear of the bottom bar) at a fixed size; the
        /// camera's height is solved so the targets sit in the open middle of the screen. It backs away while the
        /// targets would spread past the sides or reach up into the goals at the top.
        /// </summary>
        private void AimFraming(Vector3 cannon, Bounds targets, float yaw, float fov, float distanceScale, out Vector3 position, out Vector3 lookAt)
        {
            float tanV = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            float tanH = tanV * Mathf.Max(0.3f, Camera.aspect);
            // How far below the optical axis the cannon and the targets' centre appear, in degrees.
            float cannonBelow = Mathf.Atan((0.5f - AimCannonHeight) * 2f * tanV) * Mathf.Rad2Deg;
            float targetsBelow = Mathf.Atan((0.5f - AimTargetsHeight) * 2f * tanV) * Mathf.Rad2Deg;
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            Vector3 toTargets = targets.center - cannon;
            float ahead = Mathf.Max(0.5f, Vector3.Dot(toTargets, turn * Vector3.forward));
            float rise = toTargets.y;

            float distance = AimCannonDistance * Mathf.Max(0.5f, distanceScale);
            float elevation = AimElevation(distance, ahead, rise, cannonBelow - targetsBelow);
            for (int attempt = 0; attempt < 6; attempt++)
            {
                AimPose(cannon, turn, distance, elevation, cannonBelow, out position, out Quaternion rotation);
                if (AimFits(targets, position, rotation, tanV, tanH)) break;
                distance *= 1.18f;
                elevation = AimElevation(distance, ahead, rise, cannonBelow - targetsBelow);
            }

            AimPose(cannon, turn, distance, elevation, cannonBelow, out position, out Quaternion look);
            lookAt = position + look * Vector3.forward * Mathf.Max(1f, Vector3.Distance(position, targets.center));
        }

        /// <summary>
        /// The camera's elevation above the cannon (degrees) that puts the targets <paramref name="separation"/>
        /// degrees above the cannon on screen, within the allowed range.
        /// </summary>
        private static float AimElevation(float distance, float ahead, float rise, float separation)
        {
            float lo = AimMinElevation, hi = AimMaxElevation;
            if (Separation(lo, distance, ahead, rise) >= separation) return lo;
            if (Separation(hi, distance, ahead, rise) <= separation) return hi;
            for (int i = 0; i < 24; i++)
            {
                float mid = (lo + hi) * 0.5f;
                if (Separation(mid, distance, ahead, rise) < separation) lo = mid;
                else hi = mid;
            }

            return (lo + hi) * 0.5f;
        }

        /// <summary>Angle on screen between the cannon and the targets' centre, seen from the given elevation.</summary>
        private static float Separation(float elevation, float distance, float ahead, float rise)
        {
            float e = elevation * Mathf.Deg2Rad;
            float targetsDown = Mathf.Atan2(distance * Mathf.Sin(e) - rise, distance * Mathf.Cos(e) + ahead) * Mathf.Rad2Deg;
            return elevation - targetsDown;
        }

        private static void AimPose(Vector3 cannon, Quaternion turn, float distance, float elevation, float cannonBelow, out Vector3 position,
            out Quaternion rotation)
        {
            float e = elevation * Mathf.Deg2Rad;
            position = cannon + turn * new Vector3(0f, Mathf.Sin(e), -Mathf.Cos(e)) * distance;
            rotation = turn * Quaternion.Euler(elevation - cannonBelow, 0f, 0f);
        }

        /// <summary>Whether every corner of the targets' bounds is in front of the camera, inside the sides and below the goals.</summary>
        private static bool AimFits(Bounds targets, Vector3 position, Quaternion rotation, float tanV, float tanH)
        {
            Quaternion inverse = Quaternion.Inverse(rotation);
            Vector3 c = targets.center, e = targets.extents;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3(c.x + ((i & 1) == 0 ? -e.x : e.x), c.y + ((i & 2) == 0 ? -e.y : e.y), c.z + ((i & 4) == 0 ? -e.z : e.z));
                Vector3 local = inverse * (corner - position);
                if (local.z < 0.5f) return false;
                float x = 0.5f + 0.5f * local.x / (local.z * tanH);
                float y = 0.5f + 0.5f * local.y / (local.z * tanV);
                if (x < AimSideMargin || x > 1f - AimSideMargin || y > AimTop) return false;
            }

            return true;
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
