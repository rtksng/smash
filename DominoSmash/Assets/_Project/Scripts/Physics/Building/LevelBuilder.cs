using System;
using System.Collections.Generic;
using DominoSmash.Core;
using DominoSmash.Levels;
using UnityEngine;

namespace DominoSmash.Physics
{
    public sealed class BuildOptions
    {
        public IVisualProvider Visuals = NullVisualProvider.Instance;
        public MeshCache Meshes;
        public DebrisSystem Debris;
        public ulong Seed = 1;

        /// <summary>Put every body to sleep after building so structures stay perfectly still until disturbed.</summary>
        public bool SleepBodies = true;

        /// <summary>Lower tessellation for low-end devices.</summary>
        public bool HighDetail = true;

        /// <summary>Scene to build into (an isolated physics scene for validation). Default: the active scene.</summary>
        public UnityEngine.SceneManagement.Scene Scene;
    }

    /// <summary>The live, simulated instance of a level definition.</summary>
    public sealed class BuiltLevel : IDisposable
    {
        public LevelDefinition Level;
        public GameObject Root;
        public SimulationContext Context;
        public readonly List<Mechanism> Mechanisms = new List<Mechanism>();
        public readonly List<IForceField> ForceFields = new List<IForceField>();
        public readonly List<string> Warnings = new List<string>();
        public Bounds ContentBounds;
        public Bounds TargetBounds;
        public int DynamicBodyCount;
        public int ColliderCount;

        public void Dispose()
        {
            Context?.Dispose();
            Context = null;
            if (Root != null)
            {
                // Deactivate first: Destroy is deferred to the end of the frame, but an inactive hierarchy leaves
                // the physics scene immediately (the solver rebuilds levels many times per frame).
                Root.SetActive(false);
                UnityObjectUtil.SafeDestroy(Root);
            }

            Root = null;
        }
    }

    /// <summary>
    /// Turns a <see cref="LevelDefinition"/> into GameObjects: procedural meshes, colliders, rigidbodies,
    /// pre-fractured debris data, joints and mechanisms. Identical input always produces an identical scene
    /// (creation order, masses and fracture patterns are all deterministic).
    /// </summary>
    public static partial class LevelBuilder
    {
        private static readonly Color[] ToyPalette =
        {
            ColorUtil.FromHex("#FF6B5E"), ColorUtil.FromHex("#FFC23D"), ColorUtil.FromHex("#2EC4B6"), ColorUtil.FromHex("#4D8DFF"),
            ColorUtil.FromHex("#A77BFF"), ColorUtil.FromHex("#6ED38A"), ColorUtil.FromHex("#FF9142"), ColorUtil.FromHex("#F25C9A")
        };

        internal static readonly Color MetalDark = ColorUtil.FromHex("#4A5568");
        internal static readonly Color MetalLight = ColorUtil.FromHex("#B8C4D6");
        internal static readonly Color Brass = ColorUtil.FromHex("#E2B04A");
        internal static readonly Color RopeColor = ColorUtil.FromHex("#C89B62");
        internal static readonly Color PopColor = ColorUtil.FromHex("#FF4F9A");
        internal static readonly Color PopStripe = ColorUtil.FromHex("#FFE14D");
        internal static readonly Color PlateColor = ColorUtil.FromHex("#FFCF3F");
        internal static readonly Color MagnetRed = ColorUtil.FromHex("#E8434F");
        internal static readonly Color BeltColor = ColorUtil.FromHex("#3B4252");
        internal static readonly Color FieldColor = new Color(0.45f, 0.9f, 1f, 0.22f);

        private sealed class BuildState
        {
            public LevelDefinition Level;
            public BuiltLevel Result;
            public BuildOptions Options;
            public Transform Root;
            public SimulationContext Context;
            public readonly Dictionary<string, SmashBody> Bodies = new Dictionary<string, SmashBody>();
            public readonly MechanismIndex Mechanisms = new MechanismIndex();
            public MeshCache Meshes => Options.Meshes;
            public IVisualProvider Visuals => Options.Visuals ?? NullVisualProvider.Instance;
            public int Segments => Options.HighDetail ? 2 : 1;
        }

        public static BuiltLevel Build(LevelDefinition level, Transform parent, BuildOptions options)
        {
            if (level == null) throw new ArgumentNullException(nameof(level));
            if (options == null || options.Meshes == null) throw new ArgumentException("BuildOptions.Meshes is required", nameof(options));
            Layers.Resolve();

            var rootGo = new GameObject("Level " + level.id);
            if (parent != null)
            {
                rootGo.transform.SetParent(parent, false);
            }
            else if (options.Scene.IsValid() && options.Scene.isLoaded)
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(rootGo, options.Scene);
            }
            var context = new SimulationContext(level, rootGo.transform, options.Meshes, options.Debris, options.Seed);
            var result = new BuiltLevel { Level = level, Root = rootGo, Context = context };
            var state = new BuildState { Level = level, Result = result, Options = options, Root = rootGo.transform, Context = context };

            BuildArena(state);

            // Ropes attach to other bodies and gear followers need their driver, so they are built last.
            var deferred = new List<LevelObjectDefinition>();
            for (int i = 0; i < level.objects.Count; i++)
            {
                LevelObjectDefinition def = level.objects[i];
                if (def.type == LevelObjectTypes.Rope || (def.type == LevelObjectTypes.Gear && !string.IsNullOrEmpty(def.GetText("driver", null))))
                {
                    deferred.Add(def);
                    continue;
                }

                BuildObjectSafe(state, def);
            }

            for (int i = 0; i < deferred.Count; i++) BuildObjectSafe(state, deferred[i]);

            ValidateLinks(state);
            UnityEngine.Physics.SyncTransforms();
            ComputeBounds(state);
            if (options.SleepBodies) context.SleepAll();
            return result;
        }

        private static void BuildObjectSafe(BuildState s, LevelObjectDefinition def)
        {
            try
            {
                BuildObject(s, def);
            }
            catch (Exception e)
            {
                string message = "Failed to build '" + def.id + "' (" + def.type + "): " + e.Message;
                s.Result.Warnings.Add(message);
                Log.Error("LevelBuilder", message + "\n" + e.StackTrace);
            }
        }

        private static void BuildObject(BuildState s, LevelObjectDefinition def)
        {
            switch (def.type)
            {
                case LevelObjectTypes.Block:
                case LevelObjectTypes.Domino:
                case LevelObjectTypes.Plank:
                    BuildBox(s, def, def.type);
                    break;
                case LevelObjectTypes.Pillar:
                    BuildPillar(s, def);
                    break;
                case LevelObjectTypes.Ball:
                    BuildBall(s, def);
                    break;
                case LevelObjectTypes.Ramp:
                    BuildRamp(s, def);
                    break;
                case LevelObjectTypes.Jar:
                    BuildJar(s, def);
                    break;
                case LevelObjectTypes.Target:
                    BuildTarget(s, def);
                    break;
                case LevelObjectTypes.Protected:
                    BuildVase(s, def);
                    break;
                case LevelObjectTypes.Weight:
                    BuildWeight(s, def);
                    break;
                case LevelObjectTypes.PopCrate:
                    BuildPopCrate(s, def);
                    break;
                case LevelObjectTypes.Pendulum:
                    BuildPendulum(s, def);
                    break;
                case LevelObjectTypes.Seesaw:
                    BuildSeesaw(s, def);
                    break;
                case LevelObjectTypes.Gear:
                    BuildGear(s, def);
                    break;
                case LevelObjectTypes.Spring:
                    BuildSpring(s, def);
                    break;
                case LevelObjectTypes.Conveyor:
                    BuildConveyor(s, def);
                    break;
                case LevelObjectTypes.Mover:
                    BuildMover(s, def);
                    break;
                case LevelObjectTypes.Plate:
                    BuildPlate(s, def);
                    break;
                case LevelObjectTypes.Magnet:
                    BuildMagnet(s, def);
                    break;
                case LevelObjectTypes.GravityZone:
                    BuildGravityZone(s, def);
                    break;
                case LevelObjectTypes.Rope:
                    BuildRope(s, def);
                    break;
                case LevelObjectTypes.Bridge:
                    BuildBridge(s, def);
                    break;
                default:
                    s.Result.Warnings.Add("Unknown object type '" + def.type + "' for '" + def.id + "'");
                    break;
            }
        }

        // ------------------------------------------------------------------ arena

        private static void BuildArena(BuildState s)
        {
            ArenaDefinition arena = s.Level.arena;
            if (arena.style == "none") return;
            Color top = s.Visuals.GetThemeColor(s.Level.theme, ThemeSlots.ArenaTop);
            Vector3 size = arena.size;
            var center = new Vector3(arena.center.x, arena.center.y - size.y * 0.5f, arena.center.z);
            GameObject floor = NewObject(s, "Arena", center, Quaternion.identity, Layers.Environment);
            Mesh mesh = s.Meshes.GetOrCreate(MeshCache.Key("arena", size, s.Level.theme, 0),
                mb => ShapeFactory.RoundedBox(mb, size, Mathf.Min(0.35f, size.y * 0.45f), 3, top, 0.25f));
            MeshRenderer renderer = AddVisual(floor, mesh, s.Visuals.GetSpecialMaterial(SpecialMaterials.Arena));
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var box = floor.AddComponent<BoxCollider>();
            box.size = size;
            box.sharedMaterial = MaterialCatalog.Get(MaterialIds.Wood).PhysicsMaterial;
            s.Result.ColliderCount++;

            if (arena.cannonDeck)
            {
                Vector3 cannon = s.Level.cannon.position;
                var deckSize = new Vector3(3.2f, 0.8f, 3.2f);
                var deckCenter = new Vector3(cannon.x, cannon.y - deckSize.y * 0.5f, cannon.z);
                bool onArena = Mathf.Abs(cannon.x - arena.center.x) < size.x * 0.5f && Mathf.Abs(cannon.z - arena.center.z) < size.z * 0.5f;
                if (!onArena)
                {
                    GameObject deck = NewObject(s, "CannonDeck", deckCenter, Quaternion.identity, Layers.Environment);
                    Mesh deckMesh = s.Meshes.GetOrCreate(MeshCache.Key("deck", deckSize, s.Level.theme, 0),
                        mb => ShapeFactory.RoundedBox(mb, deckSize, 0.3f, 3, ColorUtil.Multiply(top, 0.92f), 0.25f));
                    AddVisual(deck, deckMesh, s.Visuals.GetSpecialMaterial(SpecialMaterials.Arena)).shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
        }

        // ------------------------------------------------------------------ shared helpers

        public static Color PropColor(MaterialDef material, int variant)
        {
            Color color;
            if (variant <= 0)
            {
                color = material.BaseColor;
            }
            else if (material.Id == MaterialIds.Wood || material.Id == MaterialIds.Rubber || material.Id == MaterialIds.Ceramic || material.Id == MaterialIds.Concrete)
            {
                color = ToyPalette[(variant - 1) % ToyPalette.Length];
            }
            else
            {
                color = ColorUtil.Variant(material.BaseColor, variant);
            }

            if (material.Transparent) color.a = material.Id == MaterialIds.Ice ? 0.72f : 0.5f;
            return color;
        }

        private static GameObject NewObject(BuildState s, string name, Vector3 position, Quaternion rotation, int layer, Transform parent = null)
        {
            var go = new GameObject(name);
            go.layer = layer;
            Transform t = go.transform;
            t.SetParent(parent != null ? parent : s.Root, false);
            t.SetPositionAndRotation(position, rotation);
            return go;
        }

        private static MeshRenderer AddVisual(GameObject go, Mesh mesh, Material material)
        {
            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;
            return renderer;
        }

        private static Rigidbody AddRigidbody(GameObject go, float mass, bool kinematic)
        {
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = Mathf.Clamp(mass, 0.05f, 400f);
            rb.isKinematic = kinematic;
            rb.useGravity = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
            rb.maxDepenetrationVelocity = 2.5f;
            rb.linearDamping = 0.02f;
            rb.angularDamping = 0.1f;
            return rb;
        }

        private static float MassFor(MaterialDef material, float volume, LevelObjectDefinition def)
        {
            if (def.HasParam("mass")) return Mathf.Max(0.05f, def.GetFloat("mass", 1f));
            // Clamp the range: PhysX stacks become jittery with extreme mass ratios between touching bodies.
            return Mathf.Clamp(material.Density * volume * def.GetFloat("massScale", 1f), 0.25f, 90f);
        }

        private static BodyRole RoleFor(LevelObjectDefinition def, BodyRole fallback)
        {
            switch (def.EffectiveRole)
            {
                case ObjectRoles.Target: return BodyRole.Target;
                case ObjectRoles.Protected: return BodyRole.Protected;
                default: return fallback;
            }
        }

        private static SmashBody AddSmash(BuildState s, GameObject go, LevelObjectDefinition def, string objectId, MaterialDef material, Rigidbody rb,
            MeshRenderer renderer, BodyRole role, float volume, bool register = true, bool? chainLink = null)
        {
            var smash = go.AddComponent<SmashBody>();
            smash.ObjectId = objectId;
            smash.Kind = def.type;
            smash.Role = role;
            smash.Material = material;
            float friction = def.GetFloat("friction", -1);
            if (friction >= 0)
            {
                foreach (var surface in go.GetComponents<Collider>())
                {
                    var custom = surface.material;
                    custom.dynamicFriction = custom.staticFriction = Mathf.Clamp01(friction);
                }
            }
            smash.Body = rb;
            smash.Renderer = renderer;
            smash.IsChainLink = chainLink ?? def.chainLink;
            smash.Volume = volume;
            smash.SizeMetric = Mathf.Pow(Mathf.Max(volume, 1e-4f), 1f / 3f);
            smash.StaticMass = Mathf.Max(1f, material.Density * volume);
            float strength = Mathf.Max(0.05f, def.GetFloat("strength", 1f));
            smash.Breakable = material.Breakable && def.GetFloat("unbreakable", 0f) < 0.5f;
            smash.BreakDeltaV = material.BreakDeltaV * strength;
            smash.Toughness = material.Toughness * strength;
            bool dynamic = rb != null && !rb.isKinematic;
            smash.CountsForDestruction = (role == BodyRole.Scenery && dynamic) || role == BodyRole.Target;
            if (register)
            {
                s.Context.Register(smash);
                if (!s.Bodies.ContainsKey(objectId)) s.Bodies.Add(objectId, smash);
                if (dynamic) s.Result.DynamicBodyCount++;
            }

            s.Result.ColliderCount += go.GetComponents<Collider>().Length;
            return smash;
        }

        private static void AttachFracture(BuildState s, SmashBody smash, string key, Func<ConvexPolyhedron> solid, MaterialDef material, Color outer, int pieceHint = 0)
        {
            if (!smash.Breakable) return;
            int pieces = pieceHint > 0
                ? pieceHint
                : Mathf.RoundToInt(Mathf.Lerp(material.MinPieces, material.MaxPieces, Mathf.Clamp01(smash.Volume / 0.9f)));
            pieces = Mathf.Clamp(pieces, 2, 14);
            Color inner = material.InnerColor;
            if (material.Transparent) inner.a = outer.a;
            List<FracturePiece> set = s.Meshes.GetFracture(key + "|p" + pieces, solid, material.Fracture, pieces, DeterministicRandom.HashString(key), outer, inner, material.UvScale);
            smash.FracturePieces = set;
            float total = 0f;
            for (int i = 0; i < set.Count; i++) total += set[i].Volume;
            smash.FractureVolume = total;
        }

        private static void ValidateLinks(BuildState s)
        {
            List<LinkDefinition> links = s.Level.links;
            for (int i = 0; i < links.Count; i++)
            {
                LinkDefinition link = links[i];
                if (s.Level.FindObject(link.from) == null) s.Result.Warnings.Add("Link source '" + link.from + "' does not exist");
                if (s.Level.FindObject(link.to) == null) s.Result.Warnings.Add("Link target '" + link.to + "' does not exist");
            }
        }

        private static void ComputeBounds(BuildState s)
        {
            bool hasContent = false;
            bool hasTarget = false;
            var content = new Bounds();
            var targets = new Bounds();
            List<SmashBody> bodies = s.Context.Bodies;
            for (int i = 0; i < bodies.Count; i++)
            {
                SmashBody body = bodies[i];
                Collider c = body.GetComponent<Collider>();
                Bounds b = c != null ? c.bounds : new Bounds(body.transform.position, Vector3.one * body.SizeMetric);
                if (c != null && !c.enabled) b = new Bounds(body.transform.position, Vector3.one * body.SizeMetric);
                if (!hasContent)
                {
                    content = b;
                    hasContent = true;
                }
                else
                {
                    content.Encapsulate(b);
                }

                if (body.Role == BodyRole.Target)
                {
                    if (!hasTarget)
                    {
                        targets = b;
                        hasTarget = true;
                    }
                    else
                    {
                        targets.Encapsulate(b);
                    }
                }
            }

            if (!hasContent) content = new Bounds(s.Level.arena.center + Vector3.up, new Vector3(4f, 2f, 4f));
            s.Result.ContentBounds = content;
            s.Result.TargetBounds = hasTarget ? targets : content;
        }
    }
}
