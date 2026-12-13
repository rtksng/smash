using DominoSmash.Levels;
using UnityEngine;

namespace DominoSmash.Physics
{
    public static partial class LevelBuilder
    {
        private static Vector3 SafeSize(Vector3 size)
        {
            return new Vector3(Mathf.Max(0.05f, size.x), Mathf.Max(0.05f, size.y), Mathf.Max(0.05f, size.z));
        }

        private static MeshCollider AddConvexCollider(GameObject go, Mesh mesh, MaterialDef material)
        {
            var collider = go.AddComponent<MeshCollider>();
            collider.convex = true;
            collider.sharedMesh = mesh;
            collider.sharedMaterial = material.PhysicsMaterial;
            return collider;
        }

        /// <summary>Builds a shape whose base sits at y = 0 and re-centres it on its bounding box.</summary>
        private static void CenteredLathe(MeshBuilder target, System.Action<MeshBuilder> buildFromBase, float height)
        {
            var temp = new MeshBuilder();
            buildFromBase(temp);
            target.Append(temp, Matrix4x4.Translate(new Vector3(0f, -height * 0.5f, 0f)));
        }

        /// <summary>Blocks, dominoes and planks: rounded boxes with box colliders.</summary>
        private static void BuildBox(BuildState s, LevelObjectDefinition def, string kind)
        {
            MaterialDef mat = MaterialCatalog.Get(def.material);
            Vector3 size = SafeSize(def.size);
            Color color = PropColor(mat, def.colorVariant);
            float radius = Mathf.Min(0.07f, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.16f);
            string key = MeshCache.Key(kind, size, mat.Id, def.colorVariant);
            int segments = s.Segments;
            Mesh mesh = s.Meshes.GetOrCreate(key, mb => ShapeFactory.RoundedBox(mb, size, radius, segments, color, mat.UvScale));
            GameObject go = NewObject(s, def.id, def.position, def.RotationQuaternion, Layers.Structure);
            MeshRenderer renderer = AddVisual(go, mesh, s.Visuals.GetPropMaterial(mat));
            var box = go.AddComponent<BoxCollider>();
            box.size = size;
            box.sharedMaterial = mat.PhysicsMaterial;
            float volume = size.x * size.y * size.z;
            Rigidbody rb = def.isStatic ? null : AddRigidbody(go, MassFor(mat, volume, def), false);
            SmashBody smash = AddSmash(s, go, def, def.id, mat, rb, renderer, RoleFor(def, BodyRole.Scenery), volume);
            AttachFracture(s, smash, key, () => ConvexPolyhedron.ChamferBox(size * 0.5f, radius * 0.7f), mat, color);
        }

        private static void BuildPillar(BuildState s, LevelObjectDefinition def)
        {
            MaterialDef mat = MaterialCatalog.Get(def.material);
            Vector3 size = SafeSize(def.size);
            float r = Mathf.Min(size.x, size.z) * 0.5f;
            float h = size.y;
            Color color = PropColor(mat, def.colorVariant);
            string key = MeshCache.Key("pillar", size, mat.Id, def.colorVariant);
            Mesh mesh = s.Meshes.GetOrCreate(key, mb => ShapeFactory.RoundedCylinder(mb, r, h, Mathf.Min(0.06f, r * 0.25f), 18, color, mat.UvScale));
            Mesh hull = s.Meshes.GetOrCreateConvex(MeshCache.Key("pillar-hull", size, "-", 0),
                mb => ConvexPolyhedron.Prism(12, r, h * 0.5f).AppendTo(mb, Vector3.zero, Color.white, Color.white, 1f));
            GameObject go = NewObject(s, def.id, def.position, def.RotationQuaternion, Layers.Structure);
            MeshRenderer renderer = AddVisual(go, mesh, s.Visuals.GetPropMaterial(mat));
            AddConvexCollider(go, hull, mat);
            float volume = Mathf.PI * r * r * h;
            Rigidbody rb = def.isStatic ? null : AddRigidbody(go, MassFor(mat, volume, def), false);
            SmashBody smash = AddSmash(s, go, def, def.id, mat, rb, renderer, RoleFor(def, BodyRole.Scenery), volume);
            AttachFracture(s, smash, key, () => ConvexPolyhedron.Prism(10, r * 0.98f, h * 0.5f), mat, color);
        }

        private static void BuildBall(BuildState s, LevelObjectDefinition def)
        {
            MaterialDef mat = MaterialCatalog.Get(def.material);
            float r = Mathf.Max(0.08f, def.size.x * 0.5f);
            Color color = PropColor(mat, def.colorVariant);
            string key = MeshCache.Key("ball", Vector3.one * r, mat.Id, def.colorVariant);
            Mesh mesh = s.Meshes.GetOrCreate(key, mb => ShapeFactory.Sphere(mb, r, 12, 20, color, mat.UvScale));
            GameObject go = NewObject(s, def.id, def.position, def.RotationQuaternion, Layers.Structure);
            MeshRenderer renderer = AddVisual(go, mesh, s.Visuals.GetPropMaterial(mat));
            var sphere = go.AddComponent<SphereCollider>();
            sphere.radius = r;
            sphere.sharedMaterial = mat.PhysicsMaterial;
            float volume = 4f / 3f * Mathf.PI * r * r * r;
            Rigidbody rb = def.isStatic ? null : AddRigidbody(go, MassFor(mat, volume, def), false);
            // PhysX has no rolling resistance; angular damping stops balls from rolling forever.
            if (rb != null) rb.angularDamping = 0.6f;
            SmashBody smash = AddSmash(s, go, def, def.id, mat, rb, renderer, RoleFor(def, BodyRole.Scenery), volume);
            AttachFracture(s, smash, key, () => ConvexPolyhedron.Gem(8, r * 0.95f, r * 0.7f, r * 0.25f, r * 0.7f), mat, color);
        }

        private static void BuildRamp(BuildState s, LevelObjectDefinition def)
        {
            MaterialDef mat = MaterialCatalog.Get(def.material);
            Vector3 size = SafeSize(def.size);
            Color color = PropColor(mat, def.colorVariant);
            string key = MeshCache.Key("ramp", size, mat.Id, def.colorVariant);
            Mesh mesh = s.Meshes.GetOrCreateConvex(key, mb => ConvexPolyhedron.Wedge(size).AppendTo(mb, Vector3.zero, color, color, mat.UvScale));
            bool dynamic = def.GetFloat("dynamic", 0f) > 0.5f;
            GameObject go = NewObject(s, def.id, def.position, def.RotationQuaternion, dynamic ? Layers.Structure : Layers.Environment);
            MeshRenderer renderer = AddVisual(go, mesh, s.Visuals.GetPropMaterial(mat));
            AddConvexCollider(go, mesh, mat);
            float volume = size.x * size.y * size.z * 0.5f;
            Rigidbody rb = dynamic ? AddRigidbody(go, MassFor(mat, volume, def), false) : null;
            SmashBody smash = AddSmash(s, go, def, def.id, mat, rb, renderer, RoleFor(def, dynamic ? BodyRole.Scenery : BodyRole.Environment), volume);
            // Ramps are level geometry: they only break when the designer explicitly asks for it.
            smash.Breakable = smash.Breakable && def.GetFloat("breakable", 0f) > 0.5f;
            AttachFracture(s, smash, key, () => ConvexPolyhedron.Wedge(size), mat, color);
        }

        private static void BuildJar(BuildState s, LevelObjectDefinition def)
        {
            MaterialDef mat = MaterialCatalog.Get(def.material);
            Vector3 size = SafeSize(def.size);
            float r = Mathf.Min(size.x, size.z) * 0.5f;
            float h = size.y;
            Color color = PropColor(mat, def.colorVariant);
            Color lid = def.colorVariant > 0 ? PropColor(MaterialCatalog.Get(MaterialIds.Rubber), def.colorVariant) : MetalLight;
            string key = MeshCache.Key("jar", size, mat.Id, def.colorVariant);
            Mesh mesh = s.Meshes.GetOrCreate(key, mb => CenteredLathe(mb, tmp => ShapeFactory.Jar(tmp, r, h, color, lid, mat.UvScale), h));
            Mesh hull = s.Meshes.GetOrCreateConvex(MeshCache.Key("jar-hull", size, "-", 0),
                mb => ConvexPolyhedron.Prism(10, r, h * 0.5f).AppendTo(mb, Vector3.zero, Color.white, Color.white, 1f));
            GameObject go = NewObject(s, def.id, def.position, def.RotationQuaternion, Layers.Structure);
            MeshRenderer renderer = AddVisual(go, mesh, s.Visuals.GetPropMaterial(mat));
            AddConvexCollider(go, hull, mat);
            float volume = Mathf.PI * r * r * h * 0.6f;
            Rigidbody rb = def.isStatic ? null : AddRigidbody(go, MassFor(mat, volume, def), false);
            SmashBody smash = AddSmash(s, go, def, def.id, mat, rb, renderer, RoleFor(def, BodyRole.Scenery), volume);
            AttachFracture(s, smash, key, () => ConvexPolyhedron.Prism(10, r * 0.96f, h * 0.5f), mat, color);
        }

        /// <summary>Targets: faceted crystal shards with a flat base.</summary>
        private static void BuildTarget(BuildState s, LevelObjectDefinition def)
        {
            MaterialDef mat = MaterialCatalog.Get(def.material);
            Vector3 size = SafeSize(def.size);
            float r = Mathf.Min(size.x, size.z) * 0.5f;
            float h = size.y;
            Color color = PropColor(mat, def.colorVariant);
            string key = MeshCache.Key("target", size, mat.Id, def.colorVariant);
            ConvexPolyhedron solid = ConvexPolyhedron.CrystalPoint(6, r, h * 0.62f, h * 0.38f);
            Mesh mesh = s.Meshes.GetOrCreateConvex(key, mb => solid.AppendTo(mb, Vector3.zero, color, color, mat.UvScale));
            GameObject go = NewObject(s, def.id, def.position, def.RotationQuaternion, Layers.Structure);
            MeshRenderer renderer = AddVisual(go, mesh, s.Visuals.GetPropMaterial(mat));
            AddConvexCollider(go, mesh, mat);
            float volume = solid.Volume();
            Rigidbody rb = def.isStatic ? null : AddRigidbody(go, MassFor(mat, volume, def), false);
            SmashBody smash = AddSmash(s, go, def, def.id, mat, rb, renderer, RoleFor(def, BodyRole.Target), volume);
            AttachFracture(s, smash, key, () => ConvexPolyhedron.CrystalPoint(6, r, h * 0.62f, h * 0.38f), mat, color);
        }

        /// <summary>Protected objects: porcelain vases that must survive the chain reaction.</summary>
        private static void BuildVase(BuildState s, LevelObjectDefinition def)
        {
            MaterialDef mat = MaterialCatalog.Get(def.material);
            Vector3 size = SafeSize(def.size);
            float r = Mathf.Min(size.x, size.z) * 0.5f;
            float h = size.y;
            Color color = PropColor(mat, def.colorVariant);
            Color band = ColorUtil.FromHex(def.colorVariant % 2 == 0 ? "#3D6FD8" : "#2BA58F");
            string key = MeshCache.Key("vase", size, mat.Id, def.colorVariant);
            Mesh mesh = s.Meshes.GetOrCreate(key, mb => CenteredLathe(mb, tmp => ShapeFactory.Vase(tmp, r, h, color, band, mat.UvScale), h));
            Mesh hull = s.Meshes.GetOrCreateConvex(MeshCache.Key("vase-hull", size, "-", 0),
                mb => CenteredLathe(mb, tmp => ShapeFactory.Lathe(tmp, ShapeFactory.VaseHullProfile(r, h), 10, Color.white, 1f), h));
            GameObject go = NewObject(s, def.id, def.position, def.RotationQuaternion, Layers.Structure);
            MeshRenderer renderer = AddVisual(go, mesh, s.Visuals.GetPropMaterial(mat));
            AddConvexCollider(go, hull, mat);
            float volume = Mathf.PI * r * r * h * 0.55f;
            Rigidbody rb = def.isStatic ? null : AddRigidbody(go, MassFor(mat, volume, def), false);
            SmashBody smash = AddSmash(s, go, def, def.id, mat, rb, renderer, RoleFor(def, BodyRole.Protected), volume);
            AttachFracture(s, smash, key, () => ConvexPolyhedron.Prism(10, r * 0.8f, h * 0.5f), mat, color);
        }

        private static void BuildWeight(BuildState s, LevelObjectDefinition def)
        {
            MaterialDef mat = MaterialCatalog.Get(def.material);
            Vector3 size = SafeSize(def.size);
            Color color = def.colorVariant > 0 ? PropColor(mat, def.colorVariant) : MetalDark;
            float bodyHeight = size.y * 0.74f;
            var bodySize = new Vector3(size.x, bodyHeight, size.z);
            var bodyCenter = new Vector3(0f, -size.y * 0.5f + bodyHeight * 0.5f, 0f);
            float handleHeight = size.y - bodyHeight;
            var handleSize = new Vector3(size.x * 0.5f, handleHeight, Mathf.Min(size.z, 0.22f));
            var handleCenter = new Vector3(0f, size.y * 0.5f - handleHeight * 0.5f, 0f);
            string key = MeshCache.Key("weight", size, mat.Id, def.colorVariant);
            Mesh mesh = s.Meshes.GetOrCreate(key, mb =>
            {
                var part = new MeshBuilder();
                ShapeFactory.RoundedBox(part, bodySize, Mathf.Min(0.12f, bodySize.y * 0.25f), 2, color, mat.UvScale);
                mb.Append(part, Matrix4x4.Translate(bodyCenter));
                part.Clear();
                ShapeFactory.RoundedBox(part, handleSize, Mathf.Min(0.06f, handleSize.z * 0.4f), 2, ColorUtil.Multiply(color, 1.2f), mat.UvScale);
                mb.Append(part, Matrix4x4.Translate(handleCenter));
            });
            GameObject go = NewObject(s, def.id, def.position, def.RotationQuaternion, Layers.Structure);
            MeshRenderer renderer = AddVisual(go, mesh, s.Visuals.GetPropMaterial(mat));
            var box = go.AddComponent<BoxCollider>();
            box.center = bodyCenter;
            box.size = bodySize;
            box.sharedMaterial = mat.PhysicsMaterial;
            var handle = go.AddComponent<BoxCollider>();
            handle.center = handleCenter;
            handle.size = handleSize;
            handle.sharedMaterial = mat.PhysicsMaterial;
            float volume = bodySize.x * bodySize.y * bodySize.z;
            Rigidbody rb = def.isStatic ? null : AddRigidbody(go, MassFor(mat, volume, def), false);
            SmashBody smash = AddSmash(s, go, def, def.id, mat, rb, renderer, RoleFor(def, BodyRole.Scenery), volume);
            AttachFracture(s, smash, key, () => ConvexPolyhedron.ChamferBox(bodySize * 0.5f, 0.05f), mat, color);
        }

        private static void BuildPopCrate(BuildState s, LevelObjectDefinition def)
        {
            MaterialDef mat = MaterialCatalog.Get(MaterialIds.Wood);
            Vector3 size = SafeSize(def.size);
            float radius = Mathf.Min(0.08f, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.15f);
            string key = MeshCache.Key("popcrate", size, "pop", def.colorVariant);
            Mesh mesh = s.Meshes.GetOrCreate(key, mb =>
            {
                ShapeFactory.RoundedBox(mb, size, radius, 2, PopColor, mat.UvScale);
                var band = new MeshBuilder();
                ShapeFactory.RoundedBox(band, new Vector3(size.x * 1.03f, size.y * 0.24f, size.z * 1.03f), radius * 0.5f, 1, PopStripe, mat.UvScale);
                mb.Append(band, Matrix4x4.identity);
            });
            GameObject go = NewObject(s, def.id, def.position, def.RotationQuaternion, Layers.Structure);
            MeshRenderer renderer = AddVisual(go, mesh, s.Visuals.GetPropMaterial(mat));
            var box = go.AddComponent<BoxCollider>();
            box.size = size;
            box.sharedMaterial = mat.PhysicsMaterial;
            float volume = size.x * size.y * size.z;
            Rigidbody rb = def.isStatic ? null : AddRigidbody(go, MassFor(mat, volume, def) * 0.8f, false);
            SmashBody smash = AddSmash(s, go, def, def.id, mat, rb, renderer, RoleFor(def, BodyRole.Scenery), volume);
            smash.Breakable = true;
            smash.BreakDeltaV = def.GetFloat("trigger", 5.5f);
            smash.Toughness = smash.BreakDeltaV * 1.4f;
            AttachFracture(s, smash, key, () => ConvexPolyhedron.ChamferBox(size * 0.5f, radius * 0.7f), mat, PopColor, 6);

            var crate = go.AddComponent<PopCrate>();
            crate.Radius = def.GetFloat("radius", 3.2f);
            crate.Force = def.GetFloat("force", 16f);
            crate.FuseSeconds = def.GetFloat("fuse", 0.4f);
            smash.BreakHandler = crate;
            crate.Setup(s.Context, def, smash, TriggerMode.OnSignal);
            Register(s, crate);
        }

        private static void Register(BuildState s, Mechanism mechanism)
        {
            s.Result.Mechanisms.Add(mechanism);
            s.Mechanisms.Add(mechanism);
            if (mechanism is IForceField field) s.Result.ForceFields.Add(field);
        }
    }
}
