using System.Collections.Generic;
using DominoSmash.Core;
using DominoSmash.Levels;
using UnityEngine;

namespace DominoSmash.Physics
{
    /// <summary>Heavy bob on a rigid rod. A latched pendulum is held at its start angle until released.</summary>
    public sealed class Pendulum : Mechanism
    {
        public Rigidbody Bob;
        public Vector3 Pivot;
        public Transform Rod;
        public bool Latched;

        protected override void OnStarted(SimulationContext context)
        {
            if (Latched && Bob != null && Bob.isKinematic)
            {
                Bob.isKinematic = false;
                Bob.WakeUp();
            }

            base.OnStarted(context);
        }

        private void LateUpdate()
        {
            if (Rod == null || Bob == null) return;
            if (!Bob.gameObject.activeInHierarchy)
            {
                Rod.gameObject.SetActive(false);
                return;
            }

            Geometry.Span(Rod, Pivot, Bob.transform.position);
        }
    }

    /// <summary>
    /// Gear on a hinge. A gear with a driver is kinematic and follows the driver's accumulated angle through
    /// the tooth ratio (counter-rotating), which is exact, cheap and perfectly stable.
    /// </summary>
    public sealed class GearMechanism : Mechanism
    {
        public Rigidbody Body;
        public HingeJoint Joint;
        public Vector3 AxisWorld;
        public GearMechanism Driver;
        public float Ratio = 1f;
        public float MotorSpeed;
        public float MotorForce = 600f;
        public Quaternion SpawnRotation;

        [System.NonSerialized] public float Angle;

        protected override void Tick(SimulationContext context, float deltaTime)
        {
            if (Body == null) return;
            if (Driver != null)
            {
                Angle = -Driver.Angle * Ratio;
                Body.MoveRotation(Quaternion.AngleAxis(Angle, AxisWorld) * SpawnRotation);
                if (Smash != null && !Smash.Activated && Mathf.Abs(Angle) > 12f) context.Activate(Smash);
                return;
            }

            if (!Body.isKinematic && Body.gameObject.activeInHierarchy)
            {
                Angle += Vector3.Dot(Body.angularVelocity, AxisWorld) * Mathf.Rad2Deg * deltaTime;
            }
        }

        protected override void OnStarted(SimulationContext context)
        {
            if (Joint != null && Mathf.Abs(MotorSpeed) > 0.01f && Driver == null)
            {
                Joint.useMotor = true;
                Joint.motor = new JointMotor { targetVelocity = MotorSpeed, force = MotorForce, freeSpin = false };
                Body.WakeUp();
            }

            base.OnStarted(context);
        }
    }

    /// <summary>Bounce pad: anything landing on it is launched along the pad's up axis.</summary>
    public sealed class SpringPad : Mechanism
    {
        /// <summary>The pad's collider. It never moves or scales: physics may only change inside a simulation step.</summary>
        public Transform Pad;

        /// <summary>The pad's mesh, a collider-free child of <see cref="Pad"/>. Only this wobbles after a launch.</summary>
        public Transform PadVisual;
        public Vector3 Up = Vector3.up;
        public float LaunchSpeed = 14f;
        public Vector3 QueryCenter;
        public Vector3 QueryHalfExtents;
        public Quaternion QueryRotation = Quaternion.identity;

        /// <summary>
        /// Contacts slower than this do not launch: a body the level places on the pad waits for a signal instead of
        /// being fired on the first physics step.
        /// </summary>
        public float MinLandingSpeed = 1.2f;

        private readonly List<Rigidbody> _bodies = new List<Rigidbody>(8);
        private Vector3 _padRestScale = Vector3.one;
        private float _squash;
        private bool _reported;

        public override void Setup(SimulationContext context, LevelObjectDefinition definition, SmashBody primary, TriggerMode defaultMode)
        {
            base.Setup(context, definition, primary, defaultMode);
            if (PadVisual != null) _padRestScale = PadVisual.localScale;
        }

        public void HandleContact(Collision collision)
        {
            Rigidbody rb = collision.rigidbody;
            if (rb == null || rb.isKinematic || Context == null || Pad == null) return;
            // Only launch things that touch the pad from above, not objects brushing its side.
            if (Vector3.Dot(rb.worldCenterOfMass - Pad.position, Up) < 0.05f) return;
            if (collision.relativeVelocity.sqrMagnitude < MinLandingSpeed * MinLandingSpeed) return;
            Launch(rb);
        }

        public override void OnSignal(SimulationContext context, string action)
        {
            if (action == "stop" || action == "deactivate") return;
            int count = context.PhysicsScene.OverlapBox(QueryCenter, QueryHalfExtents, context.OverlapBuffer, QueryRotation,
                PhysicsSetup.DynamicMask, QueryTriggerInteraction.Ignore);
            PhysicsQuery.SortDeterministic(context.OverlapBuffer, count);
            PhysicsQuery.DistinctBodies(context.OverlapBuffer, count, _bodies);
            for (int i = 0; i < _bodies.Count; i++) Launch(_bodies[i]);
            if (_bodies.Count == 0) Report();
        }

        private void Launch(Rigidbody rb)
        {
            Vector3 v = rb.linearVelocity;
            float along = Vector3.Dot(v, Up);
            Vector3 lateral = (v - Up * along) * 0.85f;
            rb.WakeUp();
            rb.linearVelocity = lateral + Up * LaunchSpeed;
            _squash = 1f;
            Report();
        }

        private void Report()
        {
            if (_reported || Context == null) return;
            _reported = true;
            Context.ReportMechanism(Smash, "spring", ObjectId);
        }

        private void Update()
        {
            if (PadVisual == null) return;
            if (_squash > 0f)
            {
                _squash = Mathf.Max(0f, _squash - Time.deltaTime * 3.5f);
                float wobble = Mathf.Sin((1f - _squash) * Mathf.PI * 3f) * _squash;
                PadVisual.localScale = new Vector3(_padRestScale.x * (1f - wobble * 0.08f), _padRestScale.y * (1f + wobble * 0.35f),
                    _padRestScale.z * (1f - wobble * 0.08f));
            }
        }
    }

    /// <summary>Forwards collisions from a static collider to its owning mechanism.</summary>
    public sealed class ContactRelay : MonoBehaviour
    {
        public SpringPad Spring;
        public PressurePlate Plate;

        private void OnCollisionEnter(Collision collision)
        {
            if (Spring != null) Spring.HandleContact(collision);
            if (Plate != null) Plate.HandleContact(collision);
        }
    }

    /// <summary>Belt that drags resting objects toward its speed once running.</summary>
    public sealed class Conveyor : Mechanism
    {
        public Vector3 Direction = Vector3.right;
        public float Speed = 3f;
        public float Grip = 10f;
        public Vector3 QueryCenter;
        public Vector3 QueryHalfExtents;
        public Quaternion QueryRotation = Quaternion.identity;
        public Renderer BeltRenderer;

        private readonly List<Rigidbody> _bodies = new List<Rigidbody>(16);
        private MaterialPropertyBlock _block;
        private float _scroll;
        private static readonly int BaseMapSt = Shader.PropertyToID("_BaseMap_ST");

        protected override void Tick(SimulationContext context, float deltaTime)
        {
            if (!Running) return;
            int count = context.PhysicsScene.OverlapBox(QueryCenter, QueryHalfExtents, context.OverlapBuffer, QueryRotation,
                PhysicsSetup.DynamicMask, QueryTriggerInteraction.Ignore);
            PhysicsQuery.SortDeterministic(context.OverlapBuffer, count);
            PhysicsQuery.DistinctBodies(context.OverlapBuffer, count, _bodies);
            for (int i = 0; i < _bodies.Count; i++)
            {
                Rigidbody rb = _bodies[i];
                float along = Vector3.Dot(rb.linearVelocity, Direction);
                float accel = Mathf.Clamp((Speed - along) * Grip, -30f, 30f);
                rb.AddForce(Direction * accel, ForceMode.Acceleration);
            }
        }

        private void Update()
        {
            if (!Running || BeltRenderer == null) return;
            _scroll = Mathf.Repeat(_scroll + Time.deltaTime * Speed * 0.5f, 1f);
            _block ??= new MaterialPropertyBlock();
            BeltRenderer.GetPropertyBlock(_block);
            _block.SetVector(BaseMapSt, new Vector4(1f, 1f, -_scroll, 0f));
            BeltRenderer.SetPropertyBlock(_block);
        }
    }

    /// <summary>Kinematic platform or ram that travels between two points once started.</summary>
    public sealed class Mover : Mechanism
    {
        public Rigidbody Body;
        public Vector3 Start;
        public Vector3 End;
        public float Speed = 2f;
        public bool PingPong;
        public float Delay;

        private float _progress;
        private float _direction = 1f;
        private float _delayLeft;
        private bool _finished;

        protected override void OnStarted(SimulationContext context)
        {
            _delayLeft = Delay;
            base.OnStarted(context);
        }

        protected override void Tick(SimulationContext context, float deltaTime)
        {
            if (!Running || _finished || Body == null) return;
            if (_delayLeft > 0f)
            {
                _delayLeft -= deltaTime;
                return;
            }

            float length = Mathf.Max(0.01f, Vector3.Distance(Start, End));
            _progress += _direction * Speed * deltaTime / length;
            if (_progress >= 1f)
            {
                _progress = 1f;
                if (PingPong)
                {
                    _direction = -1f;
                }
                else
                {
                    _finished = true;
                }
            }
            else if (_progress <= 0f)
            {
                _progress = 0f;
                _direction = 1f;
            }

            float eased = _progress * _progress * (3f - 2f * _progress);
            Body.MovePosition(Vector3.Lerp(Start, End, eased));
        }
    }

    /// <summary>Fires its links once when something heavy enough lands on it.</summary>
    public sealed class PressurePlate : Mechanism
    {
        /// <summary>
        /// The cap's mesh, a collider-free child of the cap. Only the mesh sinks when the plate is pressed: the cap's
        /// collider never moves, because physics may only change inside a simulation step.
        /// </summary>
        public Transform CapVisual;
        public float MinMass = 0.4f;

        /// <summary>How far the cap's mesh sinks when pressed, in the cap's local space.</summary>
        public Vector3 PressedOffset = new Vector3(0f, -0.08f, 0f);

        private bool _pressed;
        private float _press;
        private Vector3 _capRest;

        public override void Setup(SimulationContext context, LevelObjectDefinition definition, SmashBody primary, TriggerMode defaultMode)
        {
            base.Setup(context, definition, primary, defaultMode);
            if (CapVisual != null) _capRest = CapVisual.localPosition;
        }

        public void HandleContact(Collision collision)
        {
            if (_pressed || Context == null) return;
            Rigidbody rb = collision.rigidbody;
            if (rb == null || rb.mass < MinMass) return;
            Press();
        }

        public override void OnSignal(SimulationContext context, string action)
        {
            if (action == "activate") Press();
        }

        private void Press()
        {
            if (_pressed) return;
            _pressed = true;
            Running = true;
            Context.ReportMechanism(Smash, "plate", ObjectId);
        }

        private void Update()
        {
            if (CapVisual == null) return;
            float target = _pressed ? 1f : 0f;
            _press = Mathf.MoveTowards(_press, target, Time.deltaTime * 6f);
            CapVisual.localPosition = _capRest + PressedOffset * Ease.OutCubic(_press);
        }
    }

    /// <summary>Pulls ferrous bodies (including an iron cannonball) toward its poles while switched on.</summary>
    public sealed class Magnet : Mechanism, IForceField
    {
        public Vector3 Center;
        public float Radius = 5f;
        public float Strength = 28f;

        private readonly List<Rigidbody> _bodies = new List<Rigidbody>(16);

        public bool ActiveAtFire => Mode != TriggerMode.OnSignal;

        public Vector3 AccelerationAt(Vector3 position, bool ferrous)
        {
            if (!ferrous) return Vector3.zero;
            Vector3 d = Center - position;
            float distance = d.magnitude;
            if (distance > Radius || distance < 0.05f) return Vector3.zero;
            float falloff = 1f - distance / Radius;
            return d / distance * (Strength * falloff * falloff);
        }

        protected override void Tick(SimulationContext context, float deltaTime)
        {
            if (!Running) return;
            int count = context.PhysicsScene.OverlapSphere(Center, Radius, context.OverlapBuffer, PhysicsSetup.DynamicMask, QueryTriggerInteraction.Ignore);
            PhysicsQuery.SortDeterministic(context.OverlapBuffer, count);
            PhysicsQuery.DistinctBodies(context.OverlapBuffer, count, _bodies);
            for (int i = 0; i < _bodies.Count; i++)
            {
                Rigidbody rb = _bodies[i];
                SmashBody body = rb.GetComponent<SmashBody>();
                if (body == null || body.Material == null || !body.Material.Ferrous) continue;
                rb.AddForce(AccelerationAt(rb.worldCenterOfMass, true), ForceMode.Acceleration);
            }
        }
    }

    /// <summary>
    /// Fictional "pop crate": a confetti-packed crate that bursts when struck, signalled or caught in another
    /// burst, pushing nearby objects outward. Non-violent by design (no fire, no shrapnel damage to characters).
    /// </summary>
    public sealed class PopCrate : Mechanism, IBreakHandler, IIgnitable
    {
        public float Radius = 3.2f;
        public float Force = 16f;
        public float FuseSeconds = 0.4f;

        [System.NonSerialized] public float FuseLeft = -1f;
        private bool _reported;

        public bool Lit => FuseLeft >= 0f;

        public void Ignite(float fuseSeconds)
        {
            if (Smash == null || Smash.Broken || Smash.Removed || Context == null) return;
            if (FuseLeft >= 0f && FuseLeft <= fuseSeconds) return;
            FuseLeft = Mathf.Max(0.01f, fuseSeconds);
            Running = true;
            if (!_reported)
            {
                _reported = true;
                Context.ReportMechanism(Smash, "popcrate-fuse");
            }
        }

        public override void OnSignal(SimulationContext context, string action)
        {
            if (action == "stop" || action == "deactivate") return;
            Ignite(FuseSeconds);
        }

        protected override void OnStarted(SimulationContext context)
        {
            Ignite(FuseSeconds);
        }

        protected override void Tick(SimulationContext context, float deltaTime)
        {
            if (FuseLeft < 0f || Smash == null || Smash.Broken || Smash.Removed) return;
            FuseLeft -= deltaTime;
            if (FuseLeft <= 0f)
            {
                FuseLeft = -1f;
                context.QueueBreak(Smash, Smash.transform.position, Vector3.up, 99f, false);
            }
        }

        public void OnBreaking(SimulationContext context, SmashBody body)
        {
            FuseLeft = -1f;
            context.Explode(body.transform.position, Radius, Force, body);
            context.Signal(ObjectId);
        }
    }

    /// <summary>Region with its own gravity (lifts, sideways wind tunnels, low-gravity pockets).</summary>
    public sealed class GravityZone : Mechanism, IForceField
    {
        public Vector3 Center;
        public Vector3 HalfExtents;
        public Quaternion Rotation = Quaternion.identity;
        public Vector3 ZoneGravity = new Vector3(0f, 8f, 0f);

        private readonly List<Rigidbody> _bodies = new List<Rigidbody>(16);

        public bool ActiveAtFire => Mode != TriggerMode.OnSignal;

        public bool Contains(Vector3 position)
        {
            Vector3 local = Quaternion.Inverse(Rotation) * (position - Center);
            return Mathf.Abs(local.x) <= HalfExtents.x && Mathf.Abs(local.y) <= HalfExtents.y && Mathf.Abs(local.z) <= HalfExtents.z;
        }

        public Vector3 AccelerationAt(Vector3 position, bool ferrous)
        {
            return Contains(position) ? ZoneGravity - UnityEngine.Physics.gravity : Vector3.zero;
        }

        protected override void Tick(SimulationContext context, float deltaTime)
        {
            if (!Running) return;
            int count = context.PhysicsScene.OverlapBox(Center, HalfExtents, context.OverlapBuffer, Rotation, PhysicsSetup.DynamicMask,
                QueryTriggerInteraction.Ignore);
            PhysicsQuery.SortDeterministic(context.OverlapBuffer, count);
            PhysicsQuery.DistinctBodies(context.OverlapBuffer, count, _bodies);
            Vector3 extra = ZoneGravity - UnityEngine.Physics.gravity;
            for (int i = 0; i < _bodies.Count; i++)
            {
                Rigidbody rb = _bodies[i];
                if (!rb.useGravity || !Contains(rb.worldCenterOfMass)) continue;
                rb.AddForce(extra, ForceMode.Acceleration);
            }
        }
    }

    /// <summary>
    /// Rope from a fixed anchor to a body, modelled as a distance limit (slack allowed, no stretch).
    /// The cannonball cuts it when its swept path crosses the rope; links can cut it too.
    /// </summary>
    public sealed class RopeMechanism : Mechanism
    {
        public Vector3 Anchor;
        public Rigidbody Attached;
        public Vector3 LocalAttach;
        public ConfigurableJoint Joint;
        public Transform Visual;
        public float CutRadius = 0.12f;

        private bool _cut;
        private bool _hasPrevious;
        private Vector3 _previousProjectile;

        public bool IsCut => _cut;

        public Vector3 AttachPoint => Attached != null ? Attached.transform.TransformPoint(LocalAttach) : Anchor;

        protected override void Tick(SimulationContext context, float deltaTime)
        {
            if (_cut) return;
            if (Attached == null || !Attached.gameObject.activeInHierarchy)
            {
                Cut(false);
                return;
            }

            if (Joint == null)
            {
                // The joint exceeded its break force and was removed by PhysX.
                Cut(true);
                return;
            }

            SmashBody projectile = context.Projectile;
            if (projectile == null || projectile.Body == null || projectile.Removed)
            {
                _hasPrevious = false;
                return;
            }

            Vector3 current = projectile.Body.position;
            if (_hasPrevious)
            {
                float reach = CutRadius + projectile.SizeMetric * 0.5f;
                if (Geometry.SegmentSegmentDistanceSq(_previousProjectile, current, Anchor, AttachPoint) <= reach * reach) Cut(true);
            }

            _previousProjectile = current;
            _hasPrevious = true;
        }

        public override void OnSignal(SimulationContext context, string action)
        {
            if (action == "stop" || action == "deactivate") return;
            Cut(true);
        }

        public void Cut(bool report)
        {
            if (_cut) return;
            _cut = true;
            if (Joint != null)
            {
                // Free the constraint now and keep the component until the level is torn down. Destroying it would
                // take effect at the end of the frame: in the game that is a few steps later, in a validator replay
                // (which runs inside one frame) never. Removing even a free joint changes the order PhysX solves
                // constraints in, so the two would drift apart.
                Joint.xMotion = ConfigurableJointMotion.Free;
                Joint.yMotion = ConfigurableJointMotion.Free;
                Joint.zMotion = ConfigurableJointMotion.Free;
                Joint = null;
            }

            if (Attached != null && !Attached.isKinematic) Attached.WakeUp();
            if (report && Context != null) Context.ReportMechanism(Smash, "rope", ObjectId);
        }

        private void LateUpdate()
        {
            if (Visual == null) return;
            if (_cut)
            {
                if (Visual.gameObject.activeSelf) Visual.gameObject.SetActive(false);
                return;
            }

            Geometry.Span(Visual, Anchor, AttachPoint);
        }
    }

    /// <summary>Plank bridge held together by breakable joints.</summary>
    public sealed class Bridge : Mechanism
    {
        public readonly List<SmashBody> Planks = new List<SmashBody>();
        private bool _reported;

        public void OnLinkBroken()
        {
            if (_reported || Context == null) return;
            _reported = true;
            Running = true;
            Context.ReportMechanism(Smash, "bridge", ObjectId);
        }

        public override void OnSignal(SimulationContext context, string action)
        {
            if (action == "stop" || action == "deactivate") return;
            // A signal collapses the bridge: release every joint.
            for (int i = 0; i < Planks.Count; i++)
            {
                if (Planks[i] == null) continue;
                Joint[] joints = Planks[i].GetComponents<Joint>();
                for (int j = 0; j < joints.Length; j++)
                {
                    joints[j].breakForce = 0.001f;
                    joints[j].breakTorque = 0.001f;
                }

                if (Planks[i].Body != null) Planks[i].Body.WakeUp();
            }

            OnLinkBroken();
        }
    }

    public sealed class BridgeLink : MonoBehaviour
    {
        public Bridge Owner;

        private void OnJointBreak(float breakForce)
        {
            if (Owner != null) Owner.OnLinkBroken();
        }
    }

    /// <summary>Looks up built mechanisms by level object id (gear drivers, ropes).</summary>
    public sealed class MechanismIndex
    {
        private readonly Dictionary<string, Mechanism> _byId = new Dictionary<string, Mechanism>();

        public void Add(Mechanism mechanism)
        {
            if (mechanism != null && mechanism.Definition != null) _byId[mechanism.Definition.id] = mechanism;
        }

        public T Find<T>(string id) where T : Mechanism
        {
            if (string.IsNullOrEmpty(id)) return null;
            return _byId.TryGetValue(id, out Mechanism m) ? m as T : null;
        }
    }
}
