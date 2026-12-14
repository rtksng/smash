using System;
using System.Collections.Generic;
using DominoSmash.Core;
using DominoSmash.Levels;
using UnityEngine;

namespace DominoSmash.Physics
{
    /// <summary>
    /// Everything that happens inside one attempt of one level: registered bodies, mechanisms, damage,
    /// fracture, signal routing, kill plane and activity measurement.
    ///
    /// The step order is fixed and identical in the game and in the headless validator:
    ///   PreStep (tickables, signals)  →  PhysX step  →  collision callbacks  →  PostStep (breaks, kill plane, activation)
    /// </summary>
    public sealed class SimulationContext : IDisposable
    {
        private struct PendingSignal
        {
            public float Time;
            public string Target;
            public string Action;
        }

        private readonly Dictionary<Collider, SmashBody> _colliderLookup = new Dictionary<Collider, SmashBody>(512);
        private readonly Dictionary<string, SmashBody> _byId = new Dictionary<string, SmashBody>();
        private readonly Dictionary<string, ISignalReceiver> _receivers = new Dictionary<string, ISignalReceiver>();
        private readonly List<ISimTickable> _tickables = new List<ISimTickable>();
        private readonly List<SmashBody> _pendingBreaks = new List<SmashBody>(32);
        private readonly List<PendingSignal> _pendingSignals = new List<PendingSignal>();
        private readonly HashSet<string> _signalled = new HashSet<string>();
        private readonly Collider[] _overlap = new Collider[128];

        public readonly List<SmashBody> Bodies = new List<SmashBody>(256);
        public readonly DeterministicRandom Random;

        public SimulationContext(LevelDefinition level, Transform root, MeshCache meshes, DebrisSystem debris, ulong seed)
        {
            Level = level;
            Root = root;
            Meshes = meshes;
            Debris = debris;
            Random = new DeterministicRandom(seed);
            KillY = level.arena.killY;
            DamageGrace = 0.3f;
            PhysicsScene = root != null ? root.gameObject.scene.GetPhysicsScene() : UnityEngine.Physics.defaultPhysicsScene;
        }

        /// <summary>
        /// The physics scene this level lives in: a scene of its own, created for each game attempt and for each
        /// validator replay alike.
        /// </summary>
        public PhysicsScene PhysicsScene { get; }

        public LevelDefinition Level { get; }
        public Transform Root { get; }
        public MeshCache Meshes { get; }
        public DebrisSystem Debris { get; }
        public float KillY { get; }
        public float Time { get; private set; }
        public int Step { get; private set; }
        public bool Fired { get; private set; }
        public float LastClearTime { get; private set; }
        public float FirstFireTime { get; private set; }
        public bool HasPendingSignals => _pendingSignals.Count > 0 || _pendingBreaks.Count > 0;
        public float FireTime { get; private set; }
        public float TimeSinceFire => Fired ? Time - FireTime : 0f;
        public float LastEventTime { get; private set; }
        public float DamageGrace { get; set; }
        public SmashBody Projectile { get; set; }
        public Collider[] OverlapBuffer => _overlap;

        public int TargetsTotal { get; private set; }
        public int TargetsCleared { get; private set; }
        public int ProtectedTotal { get; private set; }
        public int ProtectedLost { get; private set; }
        public int ChainLinksTotal { get; private set; }
        public int ChainLinksActivated { get; private set; }
        public int BreakCount { get; private set; }
        public int MechanismEvents { get; private set; }

        public event Action<ImpactEvent> Impacted;
        public event Action<SmashBody, Vector3, float> Sliding;
        public bool HasSlideListener => Sliding != null;
        public void Slide(SmashBody body, Vector3 p, float speed) => Sliding?.Invoke(body, p, speed);
        public event Action<BreakEvent> Broken;
        public event Action<SmashBody> Activated;
        public event Action<SmashBody> TargetCleared;
        public event Action<SmashBody> ProtectedLostEvent;
        public event Action<ExplosionEvent> Exploded;
        public event Action<MechanismEvent> MechanismTriggered;
        public event Action Fire;

        // ---------------------------------------------------------------- registration

        public void Register(SmashBody body)
        {
            body.Context = this;
            body.SpawnPosition = body.transform.position;
            body.SpawnRotation = body.transform.rotation;
            body.ResetState();
            Bodies.Add(body);
            if (!string.IsNullOrEmpty(body.ObjectId)) _byId[body.ObjectId] = body;
            switch (body.Role)
            {
                case BodyRole.Target:
                    TargetsTotal++;
                    break;
                case BodyRole.Protected:
                    ProtectedTotal++;
                    break;
            }

            if (body.IsChainLink) ChainLinksTotal++;
            Collider[] colliders = body.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                if (!colliders[i].isTrigger) _colliderLookup[colliders[i]] = body;
            }
        }

        public void RegisterCollider(Collider collider, SmashBody body)
        {
            if (collider != null) _colliderLookup[collider] = body;
        }

        public void UnregisterCollider(Collider collider)
        {
            if (collider != null) _colliderLookup.Remove(collider);
        }

        public void RegisterTickable(ISimTickable tickable)
        {
            if (tickable != null && !_tickables.Contains(tickable)) _tickables.Add(tickable);
        }

        public void RegisterReceiver(string objectId, ISignalReceiver receiver)
        {
            if (!string.IsNullOrEmpty(objectId) && receiver != null) _receivers[objectId] = receiver;
        }

        public SmashBody Lookup(Collider collider)
        {
            if (collider == null) return null;
            return _colliderLookup.TryGetValue(collider, out SmashBody body) ? body : null;
        }

        public SmashBody FindById(string objectId)
        {
            if (objectId == null) return null;
            return _byId.TryGetValue(objectId, out SmashBody body) ? body : null;
        }

        // ---------------------------------------------------------------- lifecycle

        /// <summary>Puts every dynamic body to sleep so structures stay perfectly still until disturbed.</summary>
        public void SleepAll()
        {
            for (int i = 0; i < Bodies.Count; i++)
            {
                Rigidbody rb = Bodies[i].Body;
                if (rb != null && !rb.isKinematic) rb.Sleep();
            }
        }

        public void WakeAll()
        {
            for (int i = 0; i < Bodies.Count; i++)
            {
                Rigidbody rb = Bodies[i].Body;
                if (rb != null && !rb.isKinematic) rb.WakeUp();
            }
        }

        private readonly List<SmashBody> _previousBalls = new List<SmashBody>();
        public void RetireProjectile()
        {
            if (Projectile != null) _previousBalls.Add(Projectile);
            Projectile = null;
        }

        public void MarkFired()
        {
            if (Fired)
            {
                // A further shot (second-shot booster): restart the attempt clock, keep mechanisms running.
                FireTime = Time;
                LastEventTime = Time;
                return;
            }

            FirstFireTime = Time;
            Fired = true;
            FireTime = Time;
            LastEventTime = Time;
            Fire?.Invoke();
        }

        public void NoteEvent()
        {
            LastEventTime = Time;
        }

        public void PreStep(float deltaTime)
        {
            Time += deltaTime;
            Step++;

            for (int i = 0; i < _previousBalls.Count; i++)
            {
                var ball = _previousBalls[i];
                if (ball.Removed) continue;
                if (ball.Body.position.y < KillY)
                {
                    ball.Removed = true;
                    ball.gameObject.SetActive(false);
                }
                else ball.LastVelocity = ball.Body.linearVelocity;
            }
            if (Projectile != null && Projectile.Body != null) Projectile.LastVelocity = Projectile.Body.linearVelocity;

            if (_pendingSignals.Count > 0)
            {
                for (int i = 0; i < _pendingSignals.Count; i++)
                {
                    PendingSignal signal = _pendingSignals[i];
                    if (signal.Time > Time) continue;
                    _pendingSignals.RemoveAt(i);
                    i--;
                    Deliver(signal.Target, signal.Action);
                }
            }

            for (int i = 0; i < _tickables.Count; i++) _tickables[i].SimTick(this, deltaTime);
        }

        public void PostStep(float deltaTime)
        {
            if (_pendingBreaks.Count > 0)
            {
                // Breaking may queue further breaks (explosions); process in arrival order.
                for (int i = 0; i < _pendingBreaks.Count; i++) ExecuteBreak(_pendingBreaks[i]);
                _pendingBreaks.Clear();
            }

            for (int i = 0; i < Bodies.Count; i++)
            {
                SmashBody body = Bodies[i];
                if (body.Removed) continue;
                Transform t = body.transform;
                Vector3 position = t.position;
                if (position.y < KillY)
                {
                    Remove(body, true);
                    continue;
                }

                if (!body.Activated && body.Body != null && !body.Body.isKinematic && (Step & 1) == 0)
                {
                    bool moved = (position - body.SpawnPosition).sqrMagnitude > 0.0625f;
                    bool tilted = Quaternion.Angle(t.rotation, body.SpawnRotation) > 12f;
                    if (moved || tilted) Activate(body);
                }

                // A toppled piece remains a live rigidbody and can knock down its neighbours.
                if (Fired && Level.objectives.toppleBlocks && body.Role == BodyRole.Target && !body.Cleared)
                {
                    Vector3 up = body.SpawnRotation * Vector3.up;
                    if (position.y < body.SpawnPosition.y - 0.55f || Vector3.Dot(t.up, up) < 0.62f)
                        ClearTarget(body);
                }
            }

            Debris?.Tick(this, KillY);
        }

        // ---------------------------------------------------------------- collisions & damage

        public void HandleCollision(SmashBody body, Collision collision)
        {
            float impulse = collision.impulse.magnitude;
            float speed = collision.relativeVelocity.magnitude;
            SmashBody other = Lookup(collision.collider);
            bool byProjectile = other != null && other.Role == BodyRole.Projectile;
            Vector3 point;
            Vector3 normal;
            if (collision.contactCount > 0)
            {
                ContactPoint contact = collision.GetContact(0);
                point = contact.point;
                normal = contact.normal;
            }
            else
            {
                point = body.transform.position;
                normal = Vector3.up;
            }

            if (speed > 0.9f && Time - body.LastImpactEventTime > 0.07f && body.Role != BodyRole.Environment)
            {
                body.LastImpactEventTime = Time;
                if (speed > 2.5f) LastEventTime = Time;
                Impacted?.Invoke(new ImpactEvent
                {
                    Point = point,
                    Normal = normal,
                    Speed = speed,
                    Impulse = impulse,
                    Sound = body.Material != null ? body.Material.Sound : ImpactSound.None,
                    Size = body.SizeMetric,
                    Body = body,
                    Other = other,
                    ByProjectile = byProjectile
                });
            }

            if (!body.Breakable || body.Broken || body.PendingBreak || body.Removed || Time < DamageGrace) return;

            float deltaV = impulse / Mathf.Max(0.05f, body.Mass);
            if (deltaV < body.BreakDeltaV * 0.45f) return;
            body.Damage += deltaV - body.BreakDeltaV * 0.45f;
            if (deltaV >= body.BreakDeltaV || body.Damage >= body.Toughness)
            {
                Vector3 direction = collision.relativeVelocity.sqrMagnitude > 1e-4f ? -collision.relativeVelocity.normalized : -normal;
                body.Striker = byProjectile ? other : null;
                QueueBreak(body, point, direction, deltaV, byProjectile);
            }
        }

        public void QueueBreak(SmashBody body, Vector3 point, Vector3 direction, float strength, bool byProjectile)
        {
            if (body.Broken || body.PendingBreak || body.Removed) return;
            body.PendingBreak = true;
            body.PendingPoint = point;
            body.PendingDirection = direction;
            body.PendingStrength = strength;
            body.PendingByProjectile = byProjectile;
            _pendingBreaks.Add(body);
        }

        private void ExecuteBreak(SmashBody body)
        {
            if (body.Broken || body.Removed) return;
            body.PendingBreak = false;
            body.Broken = true;
            BreakCount++;
            LastEventTime = Time;
            body.BreakHandler?.OnBreaking(this, body);

            Rigidbody rb = body.Body;
            Vector3 velocity = rb != null && !rb.isKinematic ? rb.linearVelocity : Vector3.zero;
            Vector3 angular = rb != null && !rb.isKinematic ? rb.angularVelocity : Vector3.zero;
            Vector3 com = rb != null ? rb.worldCenterOfMass : body.transform.position;
            Transform t = body.transform;
            int pieces = 0;

            if (body.FracturePieces != null && Debris != null)
            {
                float totalVolume = Mathf.Max(1e-4f, body.FractureVolume);
                float burst = Mathf.Clamp(body.PendingStrength * 0.18f, 0.6f, 5f);
                Material material = body.Renderer != null ? body.Renderer.sharedMaterial : null;
                for (int i = 0; i < body.FracturePieces.Count; i++)
                {
                    FracturePiece piece = body.FracturePieces[i];
                    Vector3 position = t.TransformPoint(piece.LocalCenter);
                    Vector3 away = position - body.PendingPoint;
                    away = away.sqrMagnitude > 1e-4f ? away.normalized : Random.OnUnitSphere();
                    Vector3 pieceVelocity = velocity + Vector3.Cross(angular, position - com)
                                            + away * burst * Random.Range(0.45f, 1f)
                                            + body.PendingDirection * burst * 0.35f;
                    if (pieceVelocity.sqrMagnitude > 900f) pieceVelocity = pieceVelocity.normalized * 30f;
                    Vector3 spin = angular + Random.OnUnitSphere() * Random.Range(1f, 6f);
                    float mass = body.Mass * piece.Volume / totalVolume;
                    float lifetime = piece.Volume / totalVolume < 0.12f || piece.Volume < 0.02f ? Random.Range(2.2f, 3.6f) : 9999f;
                    Debris.Spawn(this, piece.Mesh, material, body.Material, position, t.rotation, mass, piece.Volume, pieceVelocity, spin, lifetime);
                    pieces++;
                }
            }

            if (body.PendingByProjectile && body.Striker != null && body.Striker.Body != null && body.Material != null)
            {
                // Smashing through fragile material should cost the ball little speed.
                Rigidbody ball = body.Striker.Body;
                ball.linearVelocity = Vector3.Lerp(ball.linearVelocity, body.Striker.LastVelocity, body.Material.PassThrough);
            }

            Broken?.Invoke(new BreakEvent
            {
                Body = body,
                Point = body.PendingPoint,
                Direction = body.PendingDirection,
                Strength = body.PendingStrength,
                Material = body.Material,
                Pieces = pieces,
                Role = body.Role,
                ByProjectile = body.PendingByProjectile
            });

            Activate(body);
            Remove(body, false);
        }

        /// <summary>Takes a body out of the simulation; targets count as cleared, protected objects as lost.</summary>
        private void ClearTarget(SmashBody body)
        {
            if (body.Cleared) return;
            LastClearTime = Time;
            body.Cleared = true;
            LastEventTime = Time;
            TargetsCleared++;
            TargetCleared?.Invoke(body);
        }

        public void Remove(SmashBody body, bool fellOut)
        {
            if (body.Removed) return;
            body.Removed = true;
            LastEventTime = Time;
            if (body.Role == BodyRole.Target)
            {
                ClearTarget(body);
            }
            else if (body.Role == BodyRole.Protected)
            {
                ProtectedLost++;
                ProtectedLostEvent?.Invoke(body);
            }

            if (fellOut) Activate(body);
            body.gameObject.SetActive(false);
        }

        /// <summary>
        /// Marks a body as part of the chain reaction (moved, toppled, broken, pressed, cut or exploded).
        /// Activation is also the single trigger for level links: every link whose source is this body fires.
        /// </summary>
        public void Activate(SmashBody body)
        {
            if (body == null || body.Activated) return;
            body.Activated = true;
            body.ActivatedAt = Time;
            LastEventTime = Time;
            if (body.IsChainLink) ChainLinksActivated++;
            Activated?.Invoke(body);
            Signal(body.ObjectId);
        }

        public void ReportMechanism(SmashBody body, string kind, string sourceId = null)
        {
            MechanismEvents++;
            LastEventTime = Time;
            Activate(body);
            if (sourceId != null) Signal(sourceId);
            MechanismTriggered?.Invoke(new MechanismEvent { Body = body, Kind = kind, Position = body != null ? body.transform.position : Vector3.zero });
        }

        // ---------------------------------------------------------------- signals

        /// <summary>Fires every link whose source is <paramref name="sourceId"/> (once per source per attempt).</summary>
        public void Signal(string sourceId)
        {
            if (string.IsNullOrEmpty(sourceId) || !_signalled.Add(sourceId)) return;
            List<LinkDefinition> links = Level.links;
            for (int i = 0; i < links.Count; i++)
            {
                LinkDefinition link = links[i];
                if (link.from != sourceId) continue;
                if (link.delay <= 0f)
                {
                    Deliver(link.to, link.action);
                }
                else
                {
                    _pendingSignals.Add(new PendingSignal { Time = Time + link.delay, Target = link.to, Action = link.action });
                }
            }
        }

        private void Deliver(string target, string action)
        {
            if (_receivers.TryGetValue(target, out ISignalReceiver receiver))
            {
                LastEventTime = Time;
                receiver.OnSignal(this, action);
            }
        }

        // ---------------------------------------------------------------- explosions

        public void Explode(Vector3 position, float radius, float force, SmashBody source)
        {
            LastEventTime = Time;
            int count = PhysicsScene.OverlapSphere(position, radius, _overlap, ~0, QueryTriggerInteraction.Ignore);
            PhysicsQuery.SortDeterministic(_overlap, count);
            for (int i = 0; i < count; i++)
            {
                Collider collider = _overlap[i];
                Rigidbody rb = collider.attachedRigidbody;
                SmashBody body = Lookup(collider);
                if (body == source) continue;
                Vector3 closest = collider.ClosestPoint(position);
                float distance = Vector3.Distance(closest, position);
                float falloff = 1f - Mathf.Clamp01(distance / radius);
                if (rb != null && !rb.isKinematic)
                {
                    rb.WakeUp();
                    rb.AddExplosionForce(force, position, radius, 0.6f, ForceMode.Impulse);
                }

                if (body != null && !body.Broken && body.BreakHandler is IIgnitable ignitable && falloff > 0.2f)
                {
                    // Neighbouring pop crates cascade with a short visible delay instead of all at once.
                    ignitable.Ignite(0.12f + 0.18f * (1f - falloff));
                    continue;
                }

                if (body != null && body.Breakable && !body.Broken && falloff > 0.35f)
                {
                    float strength = falloff * force / Mathf.Max(0.3f, body.Mass);
                    if (strength >= body.BreakDeltaV * 0.8f)
                    {
                        Vector3 dir = (body.transform.position - position).normalized;
                        QueueBreak(body, closest, dir, strength, false);
                    }
                }
            }

            Exploded?.Invoke(new ExplosionEvent { Position = position, Radius = radius, Force = force });
        }

        // ---------------------------------------------------------------- measurement

        /// <summary>True while anything that can still change the outcome is moving.</summary>
        public bool IsActive(float linearThreshold = 0.14f, float angularThreshold = 0.4f)
        {
            float l2 = linearThreshold * linearThreshold;
            float a2 = angularThreshold * angularThreshold;
            for (int i = 0; i < Bodies.Count; i++)
            {
                SmashBody body = Bodies[i];
                Rigidbody rb = body.Body;
                if (body.Removed || rb == null || rb.isKinematic || rb.IsSleeping()) continue;
                if (body.ActivatedAt >= 0f && Time - body.ActivatedAt > body.ActivityTimeout) continue;
                if (rb.linearVelocity.sqrMagnitude > l2 || rb.angularVelocity.sqrMagnitude > a2) return true;
            }

            if (Projectile != null && !Projectile.Removed && Projectile.Body != null && Projectile.Body.position.y > KillY && !Projectile.Body.IsSleeping()
                && Projectile.Body.linearVelocity.sqrMagnitude > l2)
            {
                return true;
            }

            foreach (var ball in _previousBalls)
                if (!ball.Removed && !ball.Body.IsSleeping() && ball.Body.linearVelocity.sqrMagnitude > l2) return true;
            return Debris != null && Debris.AnyMoving(linearThreshold * 1.6f, angularThreshold * 2f);
        }

        public ActivitySample Sample()
        {
            var sample = new ActivitySample();
            for (int i = 0; i < Bodies.Count; i++)
            {
                Rigidbody rb = Bodies[i].Body;
                if (Bodies[i].Removed || rb == null || rb.isKinematic) continue;
                if (!rb.IsSleeping()) sample.AwakeBodies++;
                float v2 = rb.linearVelocity.sqrMagnitude;
                if (v2 > 0.02f) sample.MovingBodies++;
                sample.KineticEnergy += 0.5f * rb.mass * v2;
            }

            if (Debris != null) sample.AwakeBodies += Debris.ActiveCount;
            return sample;
        }

        /// <summary>Fraction of destructible scenery that was broken, toppled, displaced or knocked off.</summary>
        public float ComputeDestruction()
        {
            int total = 0;
            int destroyed = 0;
            for (int i = 0; i < Bodies.Count; i++)
            {
                SmashBody body = Bodies[i];
                if (!body.CountsForDestruction) continue;
                total++;
                if (body.Broken || body.Removed)
                {
                    destroyed++;
                    continue;
                }

                Transform t = body.transform;
                bool displaced = (t.position - body.SpawnPosition).sqrMagnitude > 0.36f;
                bool toppled = Quaternion.Angle(t.rotation, body.SpawnRotation) > 40f;
                if (displaced || toppled) destroyed++;
            }

            return total > 0 ? destroyed / (float)total : 1f;
        }

        public void Dispose()
        {
            Debris?.ReleaseAll(this);
            _colliderLookup.Clear();
            _byId.Clear();
            _receivers.Clear();
            _tickables.Clear();
            _pendingBreaks.Clear();
            _pendingSignals.Clear();
            Bodies.Clear();
            Sliding = null;
            Impacted = null;
            Broken = null;
            Activated = null;
            TargetCleared = null;
            ProtectedLostEvent = null;
            Exploded = null;
            MechanismTriggered = null;
            Fire = null;
        }
    }
}
