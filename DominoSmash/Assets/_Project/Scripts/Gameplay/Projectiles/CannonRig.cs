using System.Collections.Generic;
using DominoSmash.Core;
using DominoSmash.Levels;
using DominoSmash.Physics;
using UnityEngine;

namespace DominoSmash.Gameplay
{
    /// <summary>
    /// The launcher: a chunky teal-and-brass mortar on a wooden turntable, generated procedurally.
    /// Launch geometry (muzzle position, direction) is analytic so the game, preview and solver agree exactly;
    /// the visual merely follows it.
    /// </summary>
    public sealed class CannonRig : MonoBehaviour
    {
        public const float PivotHeight = 0.95f;
        public const float BarrelLength = 1.6f;

        private static readonly Color Teal = ColorUtil.FromHex("#1FA39A");
        private static readonly Color Brass = ColorUtil.FromHex("#E2B04A");
        private static readonly Color Wood = ColorUtil.FromHex("#C98B55");
        private static readonly Color Dark = ColorUtil.FromHex("#2F3A4A");

        public Transform YawPivot;
        public Transform PitchPivot;
        public Transform Barrel;

        private CannonDefinition _definition;
        private float _targetYaw;
        private float _targetPitch;
        private float _yaw;
        private float _pitch;
        private float _recoil;
        private float _recoilVelocity;
        private float _idle;

        public static Vector3 MuzzlePosition(CannonDefinition cannon, float yaw, float pitch)
        {
            Vector3 pivot = cannon.position + Vector3.up * PivotHeight;
            return pivot + AimState.Direction(cannon, yaw, pitch) * BarrelLength;
        }

        public static Vector3 LaunchVelocity(CannonDefinition cannon, ProjectileDef projectile, float yaw, float pitch, float power)
        {
            return AimState.Direction(cannon, yaw, pitch) * (cannon.speed * Mathf.Clamp01(power) * projectile.SpeedScale);
        }

        public static CannonRig Create(Transform parent, CannonDefinition definition, MeshCache meshes, Material material)
        {
            var root = new GameObject("Cannon");
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(definition.position, Quaternion.Euler(0f, definition.baseYaw, 0f));
            var rig = root.AddComponent<CannonRig>();

            var turntable = new GameObject("Turntable");
            turntable.transform.SetParent(root.transform, false);
            turntable.transform.localPosition = new Vector3(0f, 0.18f, 0f);
            AddMesh(turntable, meshes.GetOrCreate("cannon-base", mb =>
            {
                ShapeFactory.RoundedCylinder(mb, 1.05f, 0.36f, 0.1f, 28, Wood, 0.5f, ColorUtil.Multiply(Wood, 1.12f));
                var ring = new MeshBuilder();
                ShapeFactory.RoundedCylinder(ring, 1.1f, 0.12f, 0.05f, 28, Brass, 0.5f);
                mb.Append(ring, Matrix4x4.Translate(new Vector3(0f, -0.1f, 0f)));
            }), material);

            var yawPivot = new GameObject("YawPivot");
            yawPivot.transform.SetParent(root.transform, false);
            rig.YawPivot = yawPivot.transform;
            AddMesh(yawPivot, meshes.GetOrCreate("cannon-carriage", mb =>
            {
                var cheek = new MeshBuilder();
                ShapeFactory.RoundedBox(cheek, new Vector3(0.22f, 0.9f, 0.9f), 0.08f, 2, Teal, 0.5f);
                mb.Append(cheek, Matrix4x4.Translate(new Vector3(-0.52f, 0.78f, 0f)));
                mb.Append(cheek, Matrix4x4.Translate(new Vector3(0.52f, 0.78f, 0f)));
                var plate = new MeshBuilder();
                ShapeFactory.RoundedBox(plate, new Vector3(1.3f, 0.16f, 1.1f), 0.06f, 2, ColorUtil.Multiply(Teal, 0.8f), 0.5f);
                mb.Append(plate, Matrix4x4.Translate(new Vector3(0f, 0.42f, 0f)));
                var hub = new MeshBuilder();
                ShapeFactory.RoundedCylinder(hub, 0.2f, 0.12f, 0.03f, 16, Brass, 0.5f);
                Quaternion side = Quaternion.Euler(0f, 0f, 90f);
                mb.Append(hub, Matrix4x4.TRS(new Vector3(-0.66f, PivotHeight, 0f), side, Vector3.one));
                mb.Append(hub, Matrix4x4.TRS(new Vector3(0.66f, PivotHeight, 0f), side, Vector3.one));
            }), material);

            var pitchPivot = new GameObject("PitchPivot");
            pitchPivot.transform.SetParent(yawPivot.transform, false);
            pitchPivot.transform.localPosition = new Vector3(0f, PivotHeight, 0f);
            rig.PitchPivot = pitchPivot.transform;

            var barrel = new GameObject("Barrel");
            barrel.transform.SetParent(pitchPivot.transform, false);
            rig.Barrel = barrel.transform;
            AddMesh(barrel, meshes.GetOrCreate("cannon-barrel", mb =>
            {
                // Each colour band starts and ends on a pair of rings 1 cm apart, so its edges stay crisp instead of
                // fading across a whole face of the barrel.
                var profile = new List<Vector2>
                {
                    new Vector2(0f, -0.5f), new Vector2(0.3f, -0.5f), new Vector2(0.42f, -0.38f),
                    new Vector2(0.4371f, -0.14f), new Vector2(0.4379f, -0.13f), new Vector2(0.44f, -0.1f),
                    new Vector2(0.4296f, 0.03f), new Vector2(0.4288f, 0.04f),
                    new Vector2(0.4f, 0.4f), new Vector2(0.34f, 1.35f),
                    new Vector2(0.382f, 1.42f), new Vector2(0.388f, 1.43f), new Vector2(0.4f, 1.45f), new Vector2(0.4f, BarrelLength),
                    new Vector2(0.28f, BarrelLength), new Vector2(0.26f, BarrelLength - 0.12f), new Vector2(0f, BarrelLength - 0.12f)
                };
                var body = new MeshBuilder();
                ShapeFactory.Lathe(body, profile, 28, Teal, 0.5f, 40f);
                for (int i = 0; i < body.VertexCount; i++)
                {
                    float y = body.Vertices[i].y;
                    if ((y > 1.425f && y <= BarrelLength) || (y > -0.135f && y < 0.035f)) body.Colors[i] = Brass;
                    if (y > BarrelLength - 0.13f && body.Vertices[i].x * body.Vertices[i].x + body.Vertices[i].z * body.Vertices[i].z < 0.08f) body.Colors[i] = Dark;
                }

                mb.Append(body, Matrix4x4.Rotate(Quaternion.Euler(90f, 0f, 0f)));
            }), material);

            rig._definition = definition;
            rig.SnapTo(definition.startYaw, definition.startPitch);
            return rig;
        }

        private static void AddMesh(GameObject go, Mesh mesh, Material material)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }

        public void SnapTo(float yaw, float pitch)
        {
            _recoil = _recoilVelocity = 0f;
            _targetYaw = _yaw = yaw;
            _targetPitch = _pitch = pitch;
            Apply();
        }

        public void SetAim(float yaw, float pitch)
        {
            _targetYaw = yaw;
            _targetPitch = pitch;
        }

        public void PlayRecoil(float strength = 1f)
        {
            _recoilVelocity = -6f * strength;
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.04f);
            _yaw = Damp.Exp(_yaw, _targetYaw, 22f, dt);
            _pitch = Damp.Exp(_pitch, _targetPitch, 22f, dt);
            // Spring back from recoil.
            float accel = -260f * _recoil - 22f * _recoilVelocity;
            _recoilVelocity += accel * dt;
            _recoil = Mathf.Clamp(_recoil + _recoilVelocity * dt, -0.45f, 0.1f);
            _idle += dt;
            Apply();
        }

        private void Apply()
        {
            if (YawPivot != null) YawPivot.localRotation = Quaternion.Euler(0f, _yaw, 0f);
            if (PitchPivot != null) PitchPivot.localRotation = Quaternion.Euler(-_pitch, 0f, 0f);
            if (Barrel != null)
            {
                float breathe = Mathf.Sin(_idle * 2.2f) * 0.004f;
                Barrel.localPosition = new Vector3(0f, 0f, _recoil);
                Barrel.localScale = new Vector3(1f + breathe, 1f + breathe, 1f);
            }
        }
    }
}
