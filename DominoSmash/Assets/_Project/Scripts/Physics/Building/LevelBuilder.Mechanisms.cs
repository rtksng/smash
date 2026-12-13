using DominoSmash.Levels;
using UnityEngine;

namespace DominoSmash.Physics
{
    public static partial class LevelBuilder
    {
        private static Mesh RodMesh(BuildState s, Color color)
        {
            return s.Meshes.GetOrCreate("rod|" + ColorUtility.ToHtmlStringRGB(color), mb => ShapeFactory.RoundedCylinder(mb, 0.05f, 1f, 0.01f, 8, color, 1f));
        }

        private static Material MechanismMaterial(BuildState s)
        {
            return s.Visuals.GetSpecialMaterial(SpecialMaterials.Mechanism) ?? s.Visuals.GetPropMaterial(MaterialCatalog.Get(MaterialIds.Metal));
        }

        /// <summary>
        /// Pendulum. <c>position</c> is the pivot; size.x is the bob diameter.
        /// Params: length (m), angle (deg, latched start angle), latched (0/1), mode (signal|fire).
        /// </summary>
        private static void BuildPendulum(BuildState s, LevelObjectDefinition def)
        {
            MaterialDef mat = MaterialCatalog.Get(def.material);
            Quaternion rot = def.RotationQuaternion;
            Vector3 pivot = def.position;
            float length = Mathf.Max(0.5f, def.GetFloat("length", 3f));
            float angle = def.GetFloat("angle", 0f);
            float radius = Mathf.Max(0.15f, def.size.x * 0.5f);
            bool latched = def.GetFloat("latched", Mathf.Abs(angle) > 0.01f ? 1f : 0f) > 0.5f;
            Vector3 axis = rot * Vector3.right;
            Vector3 hang = rot * (Quaternion.AngleAxis(angle, Vector3.right) * Vector3.down);
            Vector3 bobPosition = pivot + hang * length;

            GameObject anchor = NewObject(s, def.id + ":anchor", pivot, rot, Layers.Environment);
            AddVisual(anchor, s.Meshes.GetOrCreate("anchor", mb => ShapeFactory.RoundedBox(mb, new Vector3(0.55f, 0.3f, 0.55f), 0.1f, 2, MetalDark, 0.5f)),
                MechanismMaterial(s));

            Color color = PropColor(mat, def.colorVariant);
            string key = MeshCache.Key("bob", Vector3.one * radius, mat.Id, def.colorVariant);
            GameObject bob = NewObject(s, def.id, bobPosition, rot, Layers.Structure);
            MeshRenderer renderer = AddVisual(bob, s.Meshes.GetOrCreate(key, mb => ShapeFactory.Sphere(mb, radius, 12, 20, color, mat.UvScale)), s.Visuals.GetPropMaterial(mat));
            var sphere = bob.AddComponent<SphereCollider>();
            sphere.radius = radius;
            sphere.sharedMaterial = mat.PhysicsMaterial;
            float volume = 4f / 3f * Mathf.PI * radius * radius * radius;
            Rigidbody rb = AddRigidbody(bob, MassFor(mat, volume, def), latched);
            rb.angularDamping = 0.02f;
            rb.linearDamping = 0.004f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            var joint = bob.AddComponent<HingeJoint>();
            joint.autoConfigureConnectedAnchor = false;
            joint.anchor = bob.transform.InverseTransformPoint(pivot);
            joint.connectedAnchor = pivot;
            joint.axis = bob.transform.InverseTransformDirection(axis);
            joint.enableCollision = false;

            SmashBody smash = AddSmash(s, bob, def, def.id, mat, rb, renderer, RoleFor(def, BodyRole.Mechanism), volume);
            smash.Breakable = false;
            smash.ActivityTimeout = def.GetFloat("activityTimeout", 3f);

            GameObject rod = NewObject(s, def.id + ":rod", pivot, Quaternion.identity, Layers.Environment);
            AddVisual(rod, RodMesh(s, MetalLight), MechanismMaterial(s)).shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Geometry.Span(rod.transform, pivot, bobPosition);

            var pendulum = bob.AddComponent<Pendulum>();
            pendulum.Bob = rb;
            pendulum.Pivot = pivot;
            pendulum.Rod = rod.transform;
            pendulum.Latched = latched;
            pendulum.Setup(s.Context, def, smash, TriggerMode.OnSignal);
            Register(s, pendulum);
        }

        /// <summary>Seesaw: plank (size) hinged at its bottom centre on a fulcrum reaching down to the arena. Param: limit (deg).</summary>
        private static void BuildSeesaw(BuildState s, LevelObjectDefinition def)
        {
            MaterialDef mat = MaterialCatalog.Get(def.material);
            Vector3 size = SafeSize(def.size);
            Quaternion rot = def.RotationQuaternion;
            Color color = PropColor(mat, def.colorVariant);
            float radius = Mathf.Min(0.06f, size.y * 0.3f);
            string key = MeshCache.Key("plank", size, mat.Id, def.colorVariant);
            Mesh mesh = s.Meshes.GetOrCreate(key, mb => ShapeFactory.RoundedBox(mb, size, radius, 2, color, mat.UvScale));
            GameObject plank = NewObject(s, def.id, def.position, rot, Layers.Structure);
            MeshRenderer renderer = AddVisual(plank, mesh, s.Visuals.GetPropMaterial(mat));
            var box = plank.AddComponent<BoxCollider>();
            box.size = size;
            box.sharedMaterial = mat.PhysicsMaterial;
            float volume = size.x * size.y * size.z;
            Rigidbody rb = AddRigidbody(plank, MassFor(mat, volume, def), false);
            rb.angularDamping = 0.3f;

            Vector3 up = rot * Vector3.up;
            Vector3 pivot = def.position - up * (size.y * 0.5f);
            var joint = plank.AddComponent<HingeJoint>();
            joint.autoConfigureConnectedAnchor = false;
            joint.anchor = new Vector3(0f, -size.y * 0.5f, 0f);
            joint.connectedAnchor = pivot;
            joint.axis = Vector3.right;
            joint.useLimits = true;
            float limit = Mathf.Clamp(def.GetFloat("limit", 22f), 2f, 80f);
            joint.limits = new JointLimits { min = -limit, max = limit, bounciness = 0f };

            SmashBody smash = AddSmash(s, plank, def, def.id, mat, rb, renderer, RoleFor(def, BodyRole.Mechanism), volume);
            smash.Breakable = smash.Breakable && def.GetFloat("breakable", 0f) > 0.5f;
            smash.ActivityTimeout = 3f;

            // Fulcrum: a static triangular prism under the pivot down to the arena top (y = 0).
            float fulcrumHeight = Mathf.Max(0.2f, pivot.y - 0.01f);
            float halfWidth = Mathf.Clamp(fulcrumHeight * 0.45f, 0.25f, 0.9f);
            float depth = size.x * 0.6f;
            var fulcrumSize = new Vector3(depth, fulcrumHeight, halfWidth * 2f);
            ConvexPolyhedron prism = TriangularPrism(depth, fulcrumHeight, halfWidth);
            Mesh fulcrumMesh = s.Meshes.GetOrCreateConvex(MeshCache.Key("fulcrum", fulcrumSize, "metal", 0),
                mb => prism.AppendTo(mb, Vector3.zero, MetalDark, MetalDark, 0.5f));
            Quaternion yaw = Quaternion.Euler(0f, rot.eulerAngles.y, 0f);
            GameObject fulcrum = NewObject(s, def.id + ":fulcrum", new Vector3(pivot.x, pivot.y - 0.01f - fulcrumHeight * 0.5f, pivot.z), yaw, Layers.Environment);
            AddVisual(fulcrum, fulcrumMesh, MechanismMaterial(s));
            AddConvexCollider(fulcrum, fulcrumMesh, MaterialCatalog.Get(MaterialIds.Metal));
            s.Result.ColliderCount++;
        }

        /// <summary>Prism with a triangular cross-section in the YZ plane, apex up, extruded along X; centred on its bounds.</summary>
        private static ConvexPolyhedron TriangularPrism(float depth, float height, float halfWidth)
        {
            var poly = new ConvexPolyhedron();
            float hx = depth * 0.5f;
            float y0 = -height * 0.5f;
            float y1 = height * 0.5f;
            var a0 = new Vector3(-hx, y0, -halfWidth);
            var b0 = new Vector3(-hx, y0, halfWidth);
            var c0 = new Vector3(-hx, y1, 0f);
            var a1 = new Vector3(hx, y0, -halfWidth);
            var b1 = new Vector3(hx, y0, halfWidth);
            var c1 = new Vector3(hx, y1, 0f);
            poly.AddFace(Vector3.left, new[] { a0, b0, c0 });
            poly.AddFace(Vector3.right, new[] { a1, c1, b1 });
            poly.AddFace(Vector3.down, new[] { a0, a1, b1, b0 });
            poly.AddFace(new Vector3(0f, halfWidth, -height).normalized * -1f, new[] { a0, c0, c1, a1 });
            poly.AddFace(new Vector3(0f, halfWidth, height).normalized, new[] { b0, b1, c1, c0 });
            poly.FixNormals();
            return poly;
        }

        /// <summary>
        /// Gear. size.x = diameter, size.z = thickness; the axle is local Z. Params: teeth, arm (paddle length),
        /// motor (deg/s when started), driver (text: id of the driving gear), mass.
        /// </summary>
        private static void BuildGear(BuildState s, LevelObjectDefinition def)
        {
            MaterialDef mat = MaterialCatalog.Get(def.material);
            Quaternion rot = def.RotationQuaternion;
            float outer = Mathf.Max(0.2f, def.size.x * 0.5f);
            float thickness = Mathf.Max(0.08f, def.size.z);
            int teeth = Mathf.Clamp(Mathf.RoundToInt(def.GetFloat("teeth", 12f)), 6, 40);
            float arm = def.GetFloat("arm", 0f);
            Color color = def.colorVariant > 0 ? PropColor(MaterialCatalog.Get(MaterialIds.Wood), def.colorVariant) : Brass;
            string key = MeshCache.Key("gear", new Vector3(outer, arm, thickness), mat.Id, def.colorVariant * 100 + teeth);
            Mesh mesh = s.Meshes.GetOrCreate(key, mb =>
            {
                ShapeFactory.Gear(mb, outer, outer * 0.82f, teeth, thickness, color, MetalDark, mat.UvScale);
                if (arm > 0.01f)
                {
                    var paddle = new MeshBuilder();
                    var paddleSize = new Vector3(0.3f, arm, thickness * 0.9f);
                    ShapeFactory.RoundedBox(paddle, paddleSize, 0.06f, 2, ColorUtil.Multiply(color, 0.85f), mat.UvScale);
                    mb.Append(paddle, Matrix4x4.Translate(new Vector3(0f, outer * 0.7f + arm * 0.5f, 0f)));
                }
            });
            Mesh hull = s.Meshes.GetOrCreateConvex(MeshCache.Key("gear-hull", new Vector3(outer, 0f, thickness), "-", 0), mb =>
            {
                var temp = new MeshBuilder();
                ConvexPolyhedron.Prism(14, outer * 0.96f, thickness * 0.5f).AppendTo(temp, Vector3.zero, Color.white, Color.white, 1f);
                mb.Append(temp, Matrix4x4.Rotate(Quaternion.Euler(90f, 0f, 0f)));
            });

            GearMechanism driver = s.Mechanisms.Find<GearMechanism>(def.GetText("driver", null));
            bool follower = driver != null;
            GameObject go = NewObject(s, def.id, def.position, rot, Layers.Structure);
            MeshRenderer renderer = AddVisual(go, mesh, MechanismMaterial(s));
            AddConvexCollider(go, hull, mat);
            if (arm > 0.01f)
            {
                var paddleCollider = go.AddComponent<BoxCollider>();
                paddleCollider.center = new Vector3(0f, outer * 0.7f + arm * 0.5f, 0f);
                paddleCollider.size = new Vector3(0.3f, arm, thickness * 0.9f);
                paddleCollider.sharedMaterial = mat.PhysicsMaterial;
            }

            Rigidbody rb = AddRigidbody(go, def.GetFloat("mass", 3f), follower);
            rb.angularDamping = def.GetFloat("damping", 0.35f);
            rb.maxAngularVelocity = 30f;
            HingeJoint joint = null;
            if (!follower)
            {
                joint = go.AddComponent<HingeJoint>();
                joint.autoConfigureConnectedAnchor = false;
                joint.anchor = Vector3.zero;
                joint.connectedAnchor = def.position;
                joint.axis = Vector3.forward;
            }

            float volume = Mathf.PI * outer * outer * thickness;
            SmashBody smash = AddSmash(s, go, def, def.id, mat, rb, renderer, RoleFor(def, BodyRole.Mechanism), volume);
            smash.Breakable = false;
            smash.ActivityTimeout = 3f;

            var gear = go.AddComponent<GearMechanism>();
            gear.Body = rb;
            gear.Joint = joint;
            gear.AxisWorld = rot * Vector3.forward;
            gear.SpawnRotation = rot;
            gear.Driver = driver;
            if (follower)
            {
                int driverTeeth = Mathf.Clamp(Mathf.RoundToInt(driver.Definition.GetFloat("teeth", 12f)), 6, 40);
                gear.Ratio = driverTeeth / (float)teeth;
            }

            gear.MotorSpeed = def.GetFloat("motor", 0f);
            gear.MotorForce = def.GetFloat("motorForce", 600f);
            gear.Setup(s.Context, def, smash, TriggerMode.OnSignal);
            Register(s, gear);
        }

        /// <summary>Spring pad. size = footprint (x, z) and total height (y). Param: launch (m/s).</summary>
        private static void BuildSpring(BuildState s, LevelObjectDefinition def)
        {
            Vector3 size = SafeSize(def.size);
            Quaternion rot = def.RotationQuaternion;
            Vector3 up = rot * Vector3.up;
            MaterialDef metal = MaterialCatalog.Get(MaterialIds.Metal);
            MaterialDef rubber = MaterialCatalog.Get(MaterialIds.Rubber);
            float baseHeight = size.y * 0.25f;
            float padHeight = Mathf.Max(0.08f, size.y * 0.18f);
            Vector3 bottom = def.position - up * (size.y * 0.5f);

            var baseSize = new Vector3(size.x, baseHeight, size.z);
            GameObject baseGo = NewObject(s, def.id + ":base", bottom + up * (baseHeight * 0.5f), rot, Layers.Environment);
            AddVisual(baseGo, s.Meshes.GetOrCreate(MeshCache.Key("spring-base", baseSize, "metal", 0),
                mb => ShapeFactory.RoundedBox(mb, baseSize, Mathf.Min(0.08f, baseHeight * 0.4f), 2, MetalDark, 0.5f)), MechanismMaterial(s));
            var baseBox = baseGo.AddComponent<BoxCollider>();
            baseBox.size = baseSize;
            baseBox.sharedMaterial = metal.PhysicsMaterial;

            float coilHeight = size.y - baseHeight - padHeight;
            GameObject coil = NewObject(s, def.id + ":coil", bottom + up * baseHeight, rot, Layers.Environment);
            float coilRadius = Mathf.Min(size.x, size.z) * 0.3f;
            AddVisual(coil, s.Meshes.GetOrCreate(MeshCache.Key("coil", new Vector3(coilRadius, coilHeight, 0f), "metal", 0),
                mb => ShapeFactory.Helix(mb, coilRadius, 0.05f, 4.5f, coilHeight, MetalLight)), MechanismMaterial(s));

            var padSize = new Vector3(size.x * 0.92f, padHeight, size.z * 0.92f);
            Color padColor = def.colorVariant > 0 ? PropColor(rubber, def.colorVariant) : ColorUtil.FromHex("#2EC4B6");
            GameObject pad = NewObject(s, def.id, def.position + up * (size.y * 0.5f - padHeight * 0.5f), rot, Layers.Environment);
            // The mesh sits on a collider-free child: the pad wobbles after a launch, and the collider must not.
            GameObject padVisual = NewObject(s, def.id + ":pad", pad.transform.position, rot, Layers.Environment, pad.transform);
            MeshRenderer renderer = AddVisual(padVisual, s.Meshes.GetOrCreate(MeshCache.Key("spring-pad", padSize, "rubber", def.colorVariant),
                mb => ShapeFactory.RoundedBox(mb, padSize, Mathf.Min(0.07f, padHeight * 0.45f), 2, padColor, 0.5f)), s.Visuals.GetPropMaterial(rubber));
            var padBox = pad.AddComponent<BoxCollider>();
            padBox.size = padSize;
            padBox.sharedMaterial = rubber.PhysicsMaterial;

            SmashBody smash = AddSmash(s, pad, def, def.id, rubber, null, renderer, RoleFor(def, BodyRole.Mechanism), padSize.x * padSize.y * padSize.z);
            smash.Breakable = false;
            s.Result.ColliderCount++;

            var spring = pad.AddComponent<SpringPad>();
            spring.Pad = pad.transform;
            spring.PadVisual = padVisual.transform;
            spring.Up = up;
            spring.LaunchSpeed = def.GetFloat("launch", 14f);
            spring.QueryRotation = rot;
            spring.QueryCenter = pad.transform.position + up * (padHeight * 0.5f + 0.25f);
            spring.QueryHalfExtents = new Vector3(padSize.x * 0.5f, 0.25f, padSize.z * 0.5f);
            pad.AddComponent<ContactRelay>().Spring = spring;
            spring.Setup(s.Context, def, smash, TriggerMode.OnSignal);
            Register(s, spring);
        }

        /// <summary>Conveyor belt. Params: speed (m/s, along local +X; negative reverses), mode (fire|signal|always).</summary>
        private static void BuildConveyor(BuildState s, LevelObjectDefinition def)
        {
            Vector3 size = SafeSize(def.size);
            Quaternion rot = def.RotationQuaternion;
            MaterialDef rubber = MaterialCatalog.Get(MaterialIds.Rubber);
            GameObject go = NewObject(s, def.id, def.position, rot, Layers.Environment);
            Mesh mesh = s.Meshes.GetOrCreate(MeshCache.Key("conveyor", size, "belt", 0), mb =>
            {
                ShapeFactory.RoundedBox(mb, size, Mathf.Min(size.y * 0.48f, 0.3f), 3, BeltColor, 1f);
                var roller = new MeshBuilder();
                float rr = size.y * 0.55f;
                ShapeFactory.RoundedCylinder(roller, rr, size.z * 1.04f, 0.03f, 14, MetalLight, 1f);
                Quaternion lay = Quaternion.Euler(90f, 0f, 0f);
                mb.Append(roller, Matrix4x4.TRS(new Vector3(-size.x * 0.5f + rr * 0.9f, 0f, 0f), lay, Vector3.one));
                mb.Append(roller, Matrix4x4.TRS(new Vector3(size.x * 0.5f - rr * 0.9f, 0f, 0f), lay, Vector3.one));
            });
            MeshRenderer renderer = AddVisual(go, mesh, s.Visuals.GetSpecialMaterial(SpecialMaterials.Belt) ?? MechanismMaterial(s));
            var box = go.AddComponent<BoxCollider>();
            box.size = size;
            // Low friction: the conveyor drives objects with a speed-matching force, so surface friction only resists it.
            box.sharedMaterial = MaterialCatalog.Get(MaterialIds.Metal).PhysicsMaterial;
            SmashBody smash = AddSmash(s, go, def, def.id, rubber, null, renderer, RoleFor(def, BodyRole.Mechanism), size.x * size.y * size.z);
            smash.Breakable = false;

            var conveyor = go.AddComponent<Conveyor>();
            float speed = def.GetFloat("speed", 3f);
            conveyor.Direction = rot * Vector3.right * Mathf.Sign(speed == 0f ? 1f : speed);
            conveyor.Speed = Mathf.Abs(speed);
            conveyor.QueryRotation = rot;
            conveyor.QueryCenter = def.position + rot * Vector3.up * (size.y * 0.5f + 0.2f);
            conveyor.QueryHalfExtents = new Vector3(size.x * 0.5f, 0.22f, size.z * 0.5f);
            conveyor.BeltRenderer = renderer;
            conveyor.Setup(s.Context, def, smash, TriggerMode.OnFire);
            Register(s, conveyor);
        }

        /// <summary>Kinematic mover. Params: tx, ty, tz (travel, world metres), speed, pingpong, delay, mode.</summary>
        private static void BuildMover(BuildState s, LevelObjectDefinition def)
        {
            MaterialDef mat = MaterialCatalog.Get(def.material);
            Vector3 size = SafeSize(def.size);
            Quaternion rot = def.RotationQuaternion;
            Color color = PropColor(mat, def.colorVariant);
            string key = MeshCache.Key("mover", size, mat.Id, def.colorVariant);
            Mesh mesh = s.Meshes.GetOrCreate(key, mb => ShapeFactory.RoundedBox(mb, size, Mathf.Min(0.1f, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.2f), 2, color, mat.UvScale));
            GameObject go = NewObject(s, def.id, def.position, rot, Layers.Structure);
            MeshRenderer renderer = AddVisual(go, mesh, s.Visuals.GetPropMaterial(mat));
            var box = go.AddComponent<BoxCollider>();
            box.size = size;
            box.sharedMaterial = mat.PhysicsMaterial;
            Rigidbody rb = AddRigidbody(go, 50f, true);
            float volume = size.x * size.y * size.z;
            SmashBody smash = AddSmash(s, go, def, def.id, mat, rb, renderer, RoleFor(def, BodyRole.Mechanism), volume);
            smash.Breakable = false;

            var mover = go.AddComponent<Mover>();
            mover.Body = rb;
            mover.Start = def.position;
            mover.End = def.position + new Vector3(def.GetFloat("tx", 0f), def.GetFloat("ty", 0f), def.GetFloat("tz", 0f));
            mover.Speed = Mathf.Max(0.05f, def.GetFloat("speed", 2f));
            mover.PingPong = def.GetFloat("pingpong", 0f) > 0.5f;
            mover.Delay = def.GetFloat("delay", 0f);
            mover.Setup(s.Context, def, smash, TriggerMode.OnFire);
            Register(s, mover);
        }

        /// <summary>Pressure plate. size = footprint and height. Param: minMass.</summary>
        private static void BuildPlate(BuildState s, LevelObjectDefinition def)
        {
            Vector3 size = SafeSize(def.size);
            Quaternion rot = def.RotationQuaternion;
            Vector3 up = rot * Vector3.up;
            MaterialDef metal = MaterialCatalog.Get(MaterialIds.Metal);
            float frameHeight = size.y * 0.55f;
            var frameSize = new Vector3(size.x, frameHeight, size.z);
            Vector3 bottom = def.position - up * (size.y * 0.5f);
            GameObject frame = NewObject(s, def.id + ":frame", bottom + up * (frameHeight * 0.5f), rot, Layers.Environment);
            AddVisual(frame, s.Meshes.GetOrCreate(MeshCache.Key("plate-frame", frameSize, "metal", 0),
                mb => ShapeFactory.RoundedBox(mb, frameSize, Mathf.Min(0.06f, frameHeight * 0.4f), 2, MetalDark, 0.5f)), MechanismMaterial(s));
            var frameBox = frame.AddComponent<BoxCollider>();
            frameBox.size = frameSize;
            frameBox.sharedMaterial = metal.PhysicsMaterial;

            float capHeight = size.y - frameHeight;
            var capSize = new Vector3(size.x * 0.82f, capHeight, size.z * 0.82f);
            Color capColor = def.colorVariant > 0 ? PropColor(MaterialCatalog.Get(MaterialIds.Rubber), def.colorVariant) : PlateColor;
            GameObject cap = NewObject(s, def.id, bottom + up * (frameHeight + capHeight * 0.5f), rot, Layers.Environment);
            // The mesh sits on a collider-free child: the cap sinks when pressed, and the collider must not move.
            GameObject capVisual = NewObject(s, def.id + ":cap", cap.transform.position, rot, Layers.Environment, cap.transform);
            MeshRenderer renderer = AddVisual(capVisual, s.Meshes.GetOrCreate(MeshCache.Key("plate-cap", capSize, "plate", def.colorVariant),
                mb => ShapeFactory.RoundedBox(mb, capSize, Mathf.Min(0.05f, capHeight * 0.45f), 2, capColor, 0.5f)), MechanismMaterial(s));
            var capBox = cap.AddComponent<BoxCollider>();
            capBox.size = capSize;
            capBox.sharedMaterial = metal.PhysicsMaterial;
            SmashBody smash = AddSmash(s, cap, def, def.id, metal, null, renderer, RoleFor(def, BodyRole.Mechanism), capSize.x * capSize.y * capSize.z);
            smash.Breakable = false;
            s.Result.ColliderCount++;

            var plate = cap.AddComponent<PressurePlate>();
            plate.CapVisual = capVisual.transform;
            plate.MinMass = def.GetFloat("minMass", 0.4f);
            plate.PressedOffset = Vector3.down * (capHeight * 0.6f);
            cap.AddComponent<ContactRelay>().Plate = plate;
            plate.Setup(s.Context, def, smash, TriggerMode.OnSignal);
            Register(s, plate);
        }

        /// <summary>Horseshoe magnet; the field is centred on <c>position</c>. Params: radius, strength, mode.</summary>
        private static void BuildMagnet(BuildState s, LevelObjectDefinition def)
        {
            Vector3 size = SafeSize(def.size);
            Quaternion rot = def.RotationQuaternion;
            MaterialDef metal = MaterialCatalog.Get(MaterialIds.Metal);
            GameObject go = NewObject(s, def.id, def.position, rot, Layers.Environment);
            float prong = size.x * 0.28f;
            var prongSize = new Vector3(prong, size.y * 0.75f, size.z);
            var baseSize = new Vector3(size.x, size.y * 0.3f, size.z);
            var leftCenter = new Vector3(-size.x * 0.5f + prong * 0.5f, size.y * 0.5f - prongSize.y * 0.5f, 0f);
            var rightCenter = new Vector3(size.x * 0.5f - prong * 0.5f, size.y * 0.5f - prongSize.y * 0.5f, 0f);
            var baseCenter = new Vector3(0f, -size.y * 0.5f + baseSize.y * 0.5f, 0f);
            Mesh mesh = s.Meshes.GetOrCreate(MeshCache.Key("magnet", size, "metal", 0), mb =>
            {
                var part = new MeshBuilder();
                ShapeFactory.RoundedBox(part, prongSize, 0.07f, 2, MagnetRed, 0.5f);
                mb.Append(part, Matrix4x4.Translate(leftCenter));
                mb.Append(part, Matrix4x4.Translate(rightCenter));
                part.Clear();
                ShapeFactory.RoundedBox(part, baseSize, 0.08f, 2, MagnetRed, 0.5f);
                mb.Append(part, Matrix4x4.Translate(baseCenter));
                part.Clear();
                var tip = new Vector3(prong * 1.02f, prongSize.y * 0.22f, size.z * 1.02f);
                ShapeFactory.RoundedBox(part, tip, 0.05f, 1, MetalLight, 0.5f);
                mb.Append(part, Matrix4x4.Translate(leftCenter + Vector3.up * (prongSize.y * 0.5f - tip.y * 0.5f)));
                mb.Append(part, Matrix4x4.Translate(rightCenter + Vector3.up * (prongSize.y * 0.5f - tip.y * 0.5f)));
            });
            MeshRenderer renderer = AddVisual(go, mesh, MechanismMaterial(s));
            AddBox(go, leftCenter, prongSize, metal);
            AddBox(go, rightCenter, prongSize, metal);
            AddBox(go, baseCenter, baseSize, metal);
            SmashBody smash = AddSmash(s, go, def, def.id, metal, null, renderer, RoleFor(def, BodyRole.Mechanism), size.x * size.y * size.z * 0.5f);
            smash.Breakable = false;

            var magnet = go.AddComponent<Magnet>();
            magnet.Center = def.position + rot * Vector3.up * (size.y * 0.5f);
            magnet.Radius = def.GetFloat("radius", 5f);
            magnet.Strength = def.GetFloat("strength", 28f);
            magnet.Setup(s.Context, def, smash, TriggerMode.OnFire);
            Register(s, magnet);
        }

        private static void AddBox(GameObject go, Vector3 center, Vector3 size, MaterialDef material)
        {
            var box = go.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
            box.sharedMaterial = material.PhysicsMaterial;
        }

        /// <summary>Gravity zone (no collider). Params: gx, gy, gz (zone gravity), mode.</summary>
        private static void BuildGravityZone(BuildState s, LevelObjectDefinition def)
        {
            Vector3 size = SafeSize(def.size);
            Quaternion rot = def.RotationQuaternion;
            GameObject go = NewObject(s, def.id, def.position, rot, Layers.Sensor);
            Mesh mesh = s.Meshes.GetOrCreate(MeshCache.Key("field", size, "field", 0), mb => ShapeFactory.RoundedBox(mb, size, 0.2f, 2, FieldColor, 0.25f, false));
            MeshRenderer renderer = AddVisual(go, mesh, s.Visuals.GetSpecialMaterial(SpecialMaterials.Field));
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var zone = go.AddComponent<GravityZone>();
            zone.Center = def.position;
            zone.HalfExtents = size * 0.5f;
            zone.Rotation = rot;
            zone.ZoneGravity = new Vector3(def.GetFloat("gx", 0f), def.GetFloat("gy", 8f), def.GetFloat("gz", 0f));
            var smash = go.AddComponent<SmashBody>();
            smash.ObjectId = def.id;
            smash.Kind = def.type;
            smash.Role = BodyRole.Mechanism;
            smash.Material = MaterialCatalog.Get(MaterialIds.Metal);
            smash.IsChainLink = def.chainLink;
            s.Context.Register(smash);
            zone.Setup(s.Context, def, smash, TriggerMode.Always);
            Register(s, zone);
        }

        /// <summary>
        /// Rope from <c>position</c> (anchor) to the body named by text param "body". Params: slack (m),
        /// breakForce (N; 0 = unbreakable). The rope attaches to the top centre of the body.
        /// </summary>
        private static void BuildRope(BuildState s, LevelObjectDefinition def)
        {
            string bodyId = def.GetText("body", null);
            if (bodyId == null || !s.Bodies.TryGetValue(bodyId, out SmashBody target) || target.Body == null)
            {
                s.Result.Warnings.Add("Rope '" + def.id + "' needs a dynamic body (param 'body'); got '" + bodyId + "'");
                return;
            }

            LevelObjectDefinition targetDef = s.Level.FindObject(bodyId);
            float halfHeight = targetDef != null ? targetDef.size.y * 0.5f : 0.25f;
            if (targetDef != null && targetDef.type == LevelObjectTypes.Ball) halfHeight = targetDef.size.x * 0.5f;
            var localAttach = new Vector3(0f, halfHeight, 0f);
            Vector3 anchor = def.position;
            Vector3 attach = target.transform.TransformPoint(localAttach);
            float length = Vector3.Distance(anchor, attach) + Mathf.Max(0f, def.GetFloat("slack", 0f));

            GameObject anchorGo = NewObject(s, def.id, anchor, Quaternion.identity, Layers.Environment);
            AddVisual(anchorGo, s.Meshes.GetOrCreate("rope-anchor", mb => ShapeFactory.Sphere(mb, 0.16f, 6, 10, MetalDark, 1f)), MechanismMaterial(s));

            var joint = target.Body.gameObject.AddComponent<ConfigurableJoint>();
            joint.autoConfigureConnectedAnchor = false;
            joint.anchor = localAttach;
            joint.connectedAnchor = anchor;
            joint.xMotion = ConfigurableJointMotion.Limited;
            joint.yMotion = ConfigurableJointMotion.Limited;
            joint.zMotion = ConfigurableJointMotion.Limited;
            joint.angularXMotion = ConfigurableJointMotion.Free;
            joint.angularYMotion = ConfigurableJointMotion.Free;
            joint.angularZMotion = ConfigurableJointMotion.Free;
            joint.linearLimit = new SoftJointLimit { limit = length, bounciness = 0f, contactDistance = 0.02f };
            joint.enableCollision = true;
            float breakForce = def.GetFloat("breakForce", 0f);
            if (breakForce > 0f) joint.breakForce = breakForce;

            var smash = anchorGo.AddComponent<SmashBody>();
            smash.ObjectId = def.id;
            smash.Kind = def.type;
            smash.Role = BodyRole.Mechanism;
            smash.Material = MaterialCatalog.Get(MaterialIds.Metal);
            smash.IsChainLink = def.chainLink;
            s.Context.Register(smash);

            GameObject visual = NewObject(s, def.id + ":rope", anchor, Quaternion.identity, Layers.Environment);
            AddVisual(visual, RodMesh(s, RopeColor), s.Visuals.GetSpecialMaterial(SpecialMaterials.Rope) ?? MechanismMaterial(s))
                .shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Geometry.Span(visual.transform, anchor, attach, 0.7f);

            var rope = anchorGo.AddComponent<RopeMechanism>();
            rope.Anchor = anchor;
            rope.Attached = target.Body;
            rope.LocalAttach = localAttach;
            rope.Joint = joint;
            rope.Visual = visual.transform;
            rope.Setup(s.Context, def, smash, TriggerMode.OnSignal);
            Register(s, rope);
        }

        /// <summary>
        /// Plank bridge spanning local X between two posts. size = (span, plank thickness, width).
        /// Params: planks, breakForce, breakTorque.
        /// </summary>
        private static void BuildBridge(BuildState s, LevelObjectDefinition def)
        {
            MaterialDef mat = MaterialCatalog.Get(def.material);
            Vector3 size = SafeSize(def.size);
            Quaternion rot = def.RotationQuaternion;
            Vector3 right = rot * Vector3.right;
            int count = Mathf.Clamp(Mathf.RoundToInt(def.GetFloat("planks", 6f)), 2, 16);
            const float gap = 0.03f;
            float plankLength = (size.x - gap * (count - 1)) / count;
            var plankSize = new Vector3(plankLength, size.y, size.z);
            float breakForce = def.GetFloat("breakForce", 900f);
            float breakTorque = def.GetFloat("breakTorque", 500f);
            Color color = PropColor(mat, def.colorVariant);
            string key = MeshCache.Key("bridge-plank", plankSize, mat.Id, def.colorVariant);
            Mesh mesh = s.Meshes.GetOrCreate(key, mb => ShapeFactory.RoundedBox(mb, plankSize, Mathf.Min(0.05f, size.y * 0.3f), 2, color, mat.UvScale));

            var bridgeGo = NewObject(s, def.id + ":bridge", def.position, rot, Layers.Environment);
            var bridge = bridgeGo.AddComponent<Bridge>();
            Vector3 start = def.position - right * (size.x * 0.5f) + right * (plankLength * 0.5f);
            Rigidbody previous = null;
            SmashBody middle = null;
            for (int i = 0; i < count; i++)
            {
                Vector3 position = start + right * (i * (plankLength + gap));
                GameObject plank = NewObject(s, def.id + "#" + i, position, rot, Layers.Structure);
                MeshRenderer renderer = AddVisual(plank, mesh, s.Visuals.GetPropMaterial(mat));
                var box = plank.AddComponent<BoxCollider>();
                box.size = plankSize;
                box.sharedMaterial = mat.PhysicsMaterial;
                float volume = plankSize.x * plankSize.y * plankSize.z;
                Rigidbody rb = AddRigidbody(plank, MassFor(mat, volume, def), false);
                bool isMiddle = i == count / 2;
                SmashBody smash = AddSmash(s, plank, def, def.id + "#" + i, mat, rb, renderer, BodyRole.Scenery, volume, true, isMiddle && def.chainLink);
                AttachFracture(s, smash, key, () => ConvexPolyhedron.ChamferBox(plankSize * 0.5f, 0.03f), mat, color);
                if (isMiddle) middle = smash;

                if (previous == null)
                {
                    AddFixed(plank, null, breakForce, breakTorque);
                }
                else
                {
                    AddFixed(plank, previous, breakForce, breakTorque);
                }

                if (i == count - 1) AddFixed(plank, null, breakForce, breakTorque);
                plank.AddComponent<BridgeLink>().Owner = bridge;
                bridge.Planks.Add(smash);
                previous = rb;
            }

            // End posts from the arena up to the deck.
            float deckBottom = def.position.y - size.y * 0.5f;
            if (deckBottom > 0.3f && def.GetFloat("posts", 1f) > 0.5f)
            {
                var postSize = new Vector3(0.35f, deckBottom, size.z);
                Mesh postMesh = s.Meshes.GetOrCreate(MeshCache.Key("bridge-post", postSize, "metal", 0),
                    mb => ShapeFactory.RoundedBox(mb, postSize, 0.08f, 2, MetalDark, 0.5f));
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 top = def.position + right * (side * (size.x * 0.5f + postSize.x * 0.5f));
                    GameObject post = NewObject(s, def.id + ":post" + side, new Vector3(top.x, deckBottom * 0.5f, top.z), rot, Layers.Environment);
                    AddVisual(post, postMesh, MechanismMaterial(s));
                    AddBox(post, Vector3.zero, postSize, MaterialCatalog.Get(MaterialIds.Metal));
                }
            }

            bridge.Setup(s.Context, def, middle, TriggerMode.OnSignal);
            Register(s, bridge);
        }

        private static void AddFixed(GameObject go, Rigidbody connected, float breakForce, float breakTorque)
        {
            var joint = go.AddComponent<FixedJoint>();
            joint.connectedBody = connected;
            joint.breakForce = breakForce;
            joint.breakTorque = breakTorque;
            joint.enableCollision = false;
        }
    }
}
