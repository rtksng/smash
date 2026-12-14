using System.Collections.Generic;
using UnityEngine;

namespace DominoSmash.Physics
{
    /// <summary>
    /// Gameplay identity of a physical object: role, material, damage state and fracture data.
    /// Collision callbacks are forwarded to the owning <see cref="SimulationContext"/>, which owns all rules.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SmashBody : MonoBehaviour
    {
        public string ObjectId;
        public string Kind;
        public BodyRole Role;
        public MaterialDef Material;
        public Rigidbody Body;
        public MeshRenderer Renderer;
        public bool IsChainLink;
        public bool CountsForDestruction;
        public bool Breakable;
        public float BreakDeltaV;
        public float Toughness;
        /// <summary>Mass used for damage maths when the body has no rigidbody (static props).</summary>
        public float StaticMass = 5f;
        public float SizeMetric = 1f;
        public float Volume = 1f;
        /// <summary>Seconds after activation during which an oscillating mechanism still counts as "active".</summary>
        public float ActivityTimeout = float.PositiveInfinity;
        public List<FracturePiece> FracturePieces;
        public float FractureVolume;
        public Vector3 SpawnPosition;
        public Quaternion SpawnRotation;

        [System.NonSerialized] public SimulationContext Context;
        [System.NonSerialized] public bool Activated;
        [System.NonSerialized] public float ActivatedAt = -1f;
        [System.NonSerialized] public bool Broken;
        [System.NonSerialized] public bool Removed;
        [System.NonSerialized] public bool Cleared;
        [System.NonSerialized] public float Damage;
        [System.NonSerialized] public float LastImpactEventTime = -10f;
        [System.NonSerialized] public Vector3 LastVelocity;
        [System.NonSerialized] public bool PendingBreak;
        [System.NonSerialized] public Vector3 PendingPoint;
        [System.NonSerialized] public Vector3 PendingDirection;
        [System.NonSerialized] public float PendingStrength;
        [System.NonSerialized] public bool PendingByProjectile;
        [System.NonSerialized] public SmashBody Striker;
        [System.NonSerialized] public IBreakHandler BreakHandler;

        public bool IsDynamic => Body != null && !Body.isKinematic;

        public float Mass => Body != null ? Body.mass : StaticMass;

        public void ResetState()
        {
            Activated = false;
            ActivatedAt = -1f;
            Broken = false;
            Removed = false;
            Cleared = false;
            Damage = 0f;
            LastImpactEventTime = -10f;
            PendingBreak = false;
            Striker = null;
            PendingByProjectile = false;
            LastVelocity = Vector3.zero;
        }

        private float _nextScrape;
        private void OnCollisionStay(Collision collision)
        {
            if (Context == null || Removed || !IsDynamic || Role == BodyRole.Debris ||
                Context.Time < _nextScrape || !Context.HasSlideListener || collision.contactCount == 0) return;
            Vector3 velocity = collision.relativeVelocity;
            if (velocity.sqrMagnitude < 1.44f) return;
            var point = collision.GetContact(0);
            if (point.normal.y < 0.55f) return;
            float speed = Vector3.ProjectOnPlane(velocity, point.normal).magnitude;
            if (speed < 1.2f) return;
            _nextScrape = Context.Time + 0.29f;
            Context.Slide(this, point.point, speed);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (Context != null && !Removed) Context.HandleCollision(this, collision);
        }
    }
}
