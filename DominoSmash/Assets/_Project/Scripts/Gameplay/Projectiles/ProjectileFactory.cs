using DominoSmash.Core;
using DominoSmash.Physics;
using UnityEngine;

namespace DominoSmash.Gameplay
{
    /// <summary>Spawns cannonballs into a simulation. Shared by the game and the headless solver.</summary>
    public static class ProjectileFactory
    {
        public static SmashBody Spawn(SimulationContext context, ProjectileDef def, Vector3 position, Vector3 velocity, Transform parent,
            MeshCache meshes, Material material, bool withTrail)
        {
            var go = new GameObject("Projectile");
            go.layer = Layers.Projectile;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.identity);

            Mesh mesh = meshes.GetOrCreate("projectile|" + def.Id, mb => ShapeFactory.Sphere(mb, def.Radius, 12, 20, def.Color, 1f));
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;

            var sphere = go.AddComponent<SphereCollider>();
            sphere.radius = def.Radius;
            MaterialDef mat = def.MaterialDef;
            sphere.sharedMaterial = mat.PhysicsMaterial;

            var rb = go.AddComponent<Rigidbody>();
            rb.mass = def.Mass;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.linearDamping = 0f;
            rb.angularDamping = 0.25f;
            rb.maxDepenetrationVelocity = 6f;
            rb.maxAngularVelocity = 40f;
            rb.linearVelocity = velocity;
            // Spin is picked up at contact. Keep the pre-impact trajectory common to the solver and player.

            var smash = go.AddComponent<SmashBody>();
            smash.ObjectId = "projectile";
            smash.Kind = "projectile";
            smash.Role = BodyRole.Projectile;
            smash.Material = mat;
            smash.Body = rb;
            smash.Renderer = renderer;
            smash.SizeMetric = def.Radius * 2f;
            smash.Breakable = false;
            smash.Context = context;
            smash.ResetState();
            smash.LastVelocity = velocity;
            context.RegisterCollider(sphere, smash);
            context.Projectile = smash;

            if (withTrail && TrailMaterial != null)
            {
                var trail = go.AddComponent<TrailRenderer>();
                trail.time = 0.16f;
                trail.minVertexDistance = 0.12f;
                trail.widthMultiplier = def.Radius * 0.85f;
                trail.widthCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);
                trail.startColor = def.TrailColor;
                trail.endColor = new Color(def.TrailColor.r, def.TrailColor.g, def.TrailColor.b, 0f);
                trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                trail.receiveShadows = false;
                trail.numCapVertices = 2;
                Material trailMaterial = TrailMaterial;
                if (trailMaterial != null) trail.sharedMaterial = trailMaterial;
            }

            return smash;
        }

        /// <summary>Set by the presentation layer (unlit additive/alpha material).</summary>
        public static Material TrailMaterial { get; set; }

        public static void Despawn(SimulationContext context, SmashBody projectile)
        {
            if (projectile == null) return;
            Collider collider = projectile.GetComponent<Collider>();
            context?.UnregisterCollider(collider);
            if (context != null && context.Projectile == projectile) context.Projectile = null;
            projectile.gameObject.SetActive(false);
            UnityObjectUtil.SafeDestroy(projectile.gameObject);
        }
    }
}
