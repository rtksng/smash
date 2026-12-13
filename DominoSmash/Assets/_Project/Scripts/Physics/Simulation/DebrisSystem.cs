using System.Collections.Generic;
using DominoSmash.Core;
using UnityEngine;

namespace DominoSmash.Physics
{
    /// <summary>Pooled physics fragment.</summary>
    public sealed class DebrisPiece : MonoBehaviour
    {
        public MeshFilter Filter;
        public MeshRenderer Renderer;
        public MeshCollider Collider;
        public Rigidbody Body;
        public SmashBody Smash;
        [System.NonSerialized] public float SpawnTime;
        [System.NonSerialized] public float Lifetime;
        [System.NonSerialized] public float FadeStart = -1f;
        [System.NonSerialized] public float Volume;
    }

    /// <summary>
    /// Owns every active fragment. Enforces a per-device budget (oldest/smallest fragments fade first),
    /// removes fragments that fall out of the world and fades small ones after their lifetime.
    /// </summary>
    public sealed class DebrisSystem
    {
        private const float FadeDuration = 0.35f;
        private readonly ComponentPool<DebrisPiece> _pool;
        private readonly List<DebrisPiece> _active = new List<DebrisPiece>(256);
        private readonly Transform _root;

        public DebrisSystem(Transform root, int budget)
        {
            _root = root;
            Budget = Mathf.Max(16, budget);
            _pool = new ComponentPool<DebrisPiece>(CreatePiece, OnGet, OnRelease, 600);
        }

        public int Budget { get; set; }
        public int ActiveCount => _active.Count;
        public IReadOnlyList<DebrisPiece> Active => _active;

        public void Prewarm(int count)
        {
            _pool.Prewarm(count);
        }

        public DebrisPiece Spawn(SimulationContext context, Mesh mesh, Material material, MaterialDef def, Vector3 position, Quaternion rotation,
            float mass, float volume, Vector3 velocity, Vector3 angularVelocity, float lifetime)
        {
            DebrisPiece piece = _pool.Get();
            Transform t = piece.transform;
            t.SetPositionAndRotation(position, rotation);
            t.localScale = Vector3.one;
            piece.Filter.sharedMesh = mesh;
            piece.Renderer.sharedMaterial = material;
            piece.Collider.sharedMesh = mesh;
            piece.Collider.sharedMaterial = def.PhysicsMaterial;
            piece.Collider.enabled = true;
            piece.SpawnTime = context.Time;
            piece.Lifetime = lifetime;
            piece.FadeStart = -1f;
            piece.Volume = volume;
            piece.Smash.Material = def;
            piece.Smash.Context = context;
            piece.Smash.ResetState();
            piece.Smash.SizeMetric = Mathf.Pow(Mathf.Max(volume, 1e-4f), 1f / 3f);
            // Activate before touching the rigidbody: an inactive body is not in the physics scene,
            // so velocities written to it would be dropped.
            piece.gameObject.SetActive(true);
            piece.Body.isKinematic = false;
            piece.Body.position = position;
            piece.Body.rotation = rotation;
            piece.Body.mass = Mathf.Max(0.04f, mass);
            piece.Body.linearVelocity = velocity;
            piece.Body.angularVelocity = angularVelocity;
            context.RegisterCollider(piece.Collider, piece.Smash);
            _active.Add(piece);
            return piece;
        }

        public void Tick(SimulationContext context, float killY)
        {
            float now = context.Time;
            int overBudget = _active.Count - Budget;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                DebrisPiece piece = _active[i];
                if (piece.FadeStart < 0f)
                {
                    bool expired = now - piece.SpawnTime > piece.Lifetime;
                    bool fell = piece.transform.position.y < killY;
                    if (fell)
                    {
                        Release(context, i);
                        continue;
                    }

                    if (expired || (overBudget > 0 && i < overBudget + 8))
                    {
                        BeginFade(piece, now);
                    }
                }
                else
                {
                    float t = (now - piece.FadeStart) / FadeDuration;
                    if (t >= 1f)
                    {
                        Release(context, i);
                        continue;
                    }

                    piece.transform.localScale = Vector3.one * (1f - Ease.InOutCubic(t));
                }
            }
        }

        private static void BeginFade(DebrisPiece piece, float now)
        {
            piece.FadeStart = now;
            piece.Collider.enabled = false;
            piece.Body.isKinematic = true;
        }

        private void Release(SimulationContext context, int index)
        {
            DebrisPiece piece = _active[index];
            _active.RemoveAt(index);
            context.UnregisterCollider(piece.Collider);
            _pool.Release(piece);
        }

        public void ReleaseAll(SimulationContext context)
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                DebrisPiece piece = _active[i];
                context?.UnregisterCollider(piece.Collider);
                _pool.Release(piece);
            }

            _active.Clear();
        }

        public bool AnyMoving(float linearThreshold, float angularThreshold)
        {
            float l2 = linearThreshold * linearThreshold;
            float a2 = angularThreshold * angularThreshold;
            for (int i = 0; i < _active.Count; i++)
            {
                DebrisPiece piece = _active[i];
                if (piece.FadeStart >= 0f || piece.Body.isKinematic || piece.Body.IsSleeping()) continue;
                if (piece.Body.linearVelocity.sqrMagnitude > l2 || piece.Body.angularVelocity.sqrMagnitude > a2) return true;
            }

            return false;
        }

        private DebrisPiece CreatePiece()
        {
            var go = new GameObject("Debris");
            go.SetActive(false);
            go.transform.SetParent(_root, false);
            go.layer = Layers.Debris;
            var piece = go.AddComponent<DebrisPiece>();
            piece.Filter = go.AddComponent<MeshFilter>();
            piece.Renderer = go.AddComponent<MeshRenderer>();
            piece.Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            piece.Collider = go.AddComponent<MeshCollider>();
            piece.Collider.convex = true;
            piece.Body = go.AddComponent<Rigidbody>();
            piece.Body.interpolation = RigidbodyInterpolation.Interpolate;
            piece.Body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            piece.Body.maxDepenetrationVelocity = 3f;
            piece.Body.linearDamping = 0.05f;
            piece.Body.angularDamping = 0.2f;
            piece.Smash = go.AddComponent<SmashBody>();
            piece.Smash.Role = BodyRole.Debris;
            piece.Smash.Kind = "debris";
            piece.Smash.Body = piece.Body;
            piece.Smash.Renderer = piece.Renderer;
            return piece;
        }

        private static void OnGet(DebrisPiece piece)
        {
        }

        private static void OnRelease(DebrisPiece piece)
        {
            piece.gameObject.SetActive(false);
            piece.Smash.Context = null;
        }
    }
}
