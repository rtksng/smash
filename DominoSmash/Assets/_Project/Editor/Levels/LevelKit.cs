using System.Collections.Generic;
using DominoSmash.Levels;
using UnityEngine;

namespace DominoSmash.EditorTools.Content
{
    /// <summary>
    /// Small authoring DSL for levels. Coordinates: the arena top is y = 0, the cannon sits at z = -13 and fires
    /// toward +z. Helpers take the height of the surface an object rests on ("baseY") and compute its centre, so
    /// stacked structures start exactly in contact (no initial interpenetration, no drop).
    /// </summary>
    public sealed class LevelKit
    {
        public const float Gap = 0.002f;
        public static readonly Vector3 DominoSize = new Vector3(0.7f, 1.4f, 0.24f);
        public static readonly Vector3 TargetSize = new Vector3(0.6f, 0.9f, 0.6f);
        public static readonly Vector3 VaseSize = new Vector3(0.62f, 1.05f, 0.62f);

        public readonly LevelDefinition Level;
        private readonly Dictionary<string, int> _counters = new Dictionary<string, int>();

        public LevelKit(string id, string name, int world, int index, string theme, int difficulty)
        {
            Level = new LevelDefinition
            {
                id = id,
                name = name,
                world = world,
                index = index,
                theme = theme,
                difficulty = Mathf.Clamp(difficulty, 1, 5),
                mode = LevelModes.Classic
            };
        }

        // ------------------------------------------------------------------ level settings

        public LevelKit Teaches(string text)
        {
            Level.teaches = text;
            return this;
        }

        public LevelKit Hint(string text)
        {
            Level.hint = text;
            return this;
        }

        public LevelKit Mode(string mode)
        {
            Level.mode = mode;
            return this;
        }

        public LevelKit Cannon(float x = 0f, float z = -13f, float yawRange = 22f, float minPitch = -4f, float maxPitch = 32f, float speed = 26f,
            string projectile = "standard", float preview = 1f, float baseYaw = 0f, float startPitch = 6f, float y = 0f)
        {
            CannonDefinition c = Level.cannon;
            c.position = new Vector3(x, y, z);
            c.baseYaw = baseYaw;
            c.minYaw = -yawRange;
            c.maxYaw = yawRange;
            c.minPitch = minPitch;
            c.maxPitch = maxPitch;
            c.speed = speed;
            c.projectile = projectile;
            c.previewFraction = Mathf.Clamp01(preview);
            c.startPitch = Mathf.Clamp(startPitch, minPitch, maxPitch);
            c.startYaw = 0f;
            return this;
        }

        public LevelKit Arena(float sizeX = 16f, float sizeZ = 12f, string style = "tabletop", float centerZ = 0f, float thickness = 1f)
        {
            Level.arena.style = style;
            Level.arena.size = new Vector3(sizeX, thickness, sizeZ);
            Level.arena.center = new Vector3(0f, 0f, centerZ);
            return this;
        }

        public LevelKit Objectives(float twoStar = 0.45f, float maxTime = 22f, bool requireMechanisms = false, float minDestruction = 0f, bool protectAll = true)
        {
            ObjectiveDefinition o = Level.objectives;
            o.twoStarDestruction = twoStar;
            o.maxSimulationTime = maxTime;
            o.requireAllMechanisms = requireMechanisms;
            o.minDestruction = minDestruction;
            o.protectAll = protectAll;
            return this;
        }

        public LevelKit Camera(float pitch = 20f, float distanceScale = 1f, float fov = 50f)
        {
            Level.camera.pitch = pitch;
            Level.camera.distanceScale = distanceScale;
            Level.camera.fieldOfView = fov;
            return this;
        }

        public LevelKit Link(string from, string to, string action = "activate", float delay = 0f)
        {
            Level.links.Add(new LinkDefinition { from = from, to = to, action = action, delay = delay });
            return this;
        }

        public LevelDefinition Done()
        {
            return Level;
        }

        // ------------------------------------------------------------------ raw objects

        public string NextId(string prefix)
        {
            _counters.TryGetValue(prefix, out int n);
            n++;
            _counters[prefix] = n;
            return prefix + n;
        }

        public LevelObjectDefinition Add(string type, string material, Vector3 center, Vector3 size, Vector3 euler = default, string id = null, string prefix = null)
        {
            var o = new LevelObjectDefinition
            {
                id = id ?? NextId(prefix ?? type.Substring(0, 1)),
                type = type,
                material = material,
                position = Round(center),
                rotation = euler,
                size = size
            };
            Level.objects.Add(o);
            return o;
        }

        private static Vector3 Round(Vector3 v)
        {
            return new Vector3(Mathf.Round(v.x * 1000f) / 1000f, Mathf.Round(v.y * 1000f) / 1000f, Mathf.Round(v.z * 1000f) / 1000f);
        }

        public static float Top(LevelObjectDefinition o)
        {
            return o.position.y + o.size.y * 0.5f;
        }

        // ------------------------------------------------------------------ props

        /// <summary>Box resting on a surface at <paramref name="baseY"/>.</summary>
        public LevelObjectDefinition Block(float x, float baseY, float z, Vector3 size, string material = MaterialIds.Wood, float yaw = 0f, int color = 0)
        {
            LevelObjectDefinition o = Add(LevelObjectTypes.Block, material, new Vector3(x, baseY + size.y * 0.5f + Gap, z), size, new Vector3(0f, yaw, 0f), prefix: "b");
            o.colorVariant = color;
            return o;
        }

        public LevelObjectDefinition StaticBlock(float x, float baseY, float z, Vector3 size, string material = MaterialIds.Stone, float yaw = 0f)
        {
            LevelObjectDefinition o = Add(LevelObjectTypes.Block, material, new Vector3(x, baseY + size.y * 0.5f, z), size, new Vector3(0f, yaw, 0f), prefix: "s");
            o.isStatic = true;
            o.Set("unbreakable", 1f);
            return o;
        }

        public LevelObjectDefinition Plank(float x, float baseY, float z, Vector3 size, string material = MaterialIds.Wood, float yaw = 0f, int color = 0)
        {
            LevelObjectDefinition o = Add(LevelObjectTypes.Plank, material, new Vector3(x, baseY + size.y * 0.5f + Gap, z), size, new Vector3(0f, yaw, 0f), prefix: "p");
            o.colorVariant = color;
            return o;
        }

        /// <summary>Domino standing on <paramref name="baseY"/>; yaw 0 means it falls along ±z.</summary>
        public LevelObjectDefinition Domino(float x, float baseY, float z, float yaw = 0f, string material = MaterialIds.Wood, int color = 0, float scale = 1f)
        {
            Vector3 size = DominoSize * scale;
            LevelObjectDefinition o = Add(LevelObjectTypes.Domino, material, new Vector3(x, baseY + size.y * 0.5f + Gap, z), size, new Vector3(0f, yaw, 0f), prefix: "d");
            o.colorVariant = color;
            return o;
        }

        /// <summary>Straight domino row from a to b (inclusive), every domino facing along the row.</summary>
        public List<LevelObjectDefinition> DominoRow(Vector2 a, Vector2 b, int count, float baseY = 0f, string material = MaterialIds.Wood, int color = 1,
            float scale = 1f, bool chainLinks = false)
        {
            var list = new List<LevelObjectDefinition>(count);
            Vector2 d = b - a;
            float yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
            for (int i = 0; i < count; i++)
            {
                float t = count == 1 ? 0f : i / (float)(count - 1);
                Vector2 p = Vector2.Lerp(a, b, t);
                LevelObjectDefinition o = Domino(p.x, baseY, p.y, yaw, material, color == 0 ? 0 : 1 + (color - 1 + i) % 8, scale);
                o.chainLink = chainLinks;
                list.Add(o);
            }

            return list;
        }

        /// <summary>Domino arc around <paramref name="center"/> from angle a0 to a1 (degrees, 0 = +z, clockwise toward +x).</summary>
        public List<LevelObjectDefinition> DominoArc(Vector2 center, float radius, float a0, float a1, int count, float baseY = 0f, string material = MaterialIds.Wood,
            int color = 1, bool chainLinks = false)
        {
            var list = new List<LevelObjectDefinition>(count);
            for (int i = 0; i < count; i++)
            {
                float t = count == 1 ? 0f : i / (float)(count - 1);
                float angle = Mathf.Lerp(a0, a1, t) * Mathf.Deg2Rad;
                var p = new Vector2(center.x + Mathf.Sin(angle) * radius, center.y + Mathf.Cos(angle) * radius);
                // Tangent direction of travel.
                float sign = a1 >= a0 ? 1f : -1f;
                float yaw = (Mathf.Lerp(a0, a1, t) + 90f * sign);
                LevelObjectDefinition o = Domino(p.x, baseY, p.y, yaw, material, color == 0 ? 0 : 1 + (color - 1 + i) % 8);
                o.chainLink = chainLinks;
                list.Add(o);
            }

            return list;
        }

        public LevelObjectDefinition Target(float x, float baseY, float z, float scale = 1f, string material = MaterialIds.Crystal, int color = 0)
        {
            Vector3 size = TargetSize * scale;
            LevelObjectDefinition o = Add(LevelObjectTypes.Target, material, new Vector3(x, baseY + size.y * 0.5f + Gap, z), size, prefix: "t");
            o.colorVariant = color;
            return o;
        }

        public LevelObjectDefinition Vase(float x, float baseY, float z, float scale = 1f, int color = 0)
        {
            Vector3 size = VaseSize * scale;
            LevelObjectDefinition o = Add(LevelObjectTypes.Protected, MaterialIds.Porcelain, new Vector3(x, baseY + size.y * 0.5f + Gap, z), size, prefix: "v");
            o.colorVariant = color;
            return o;
        }

        /// <summary>Static, unbreakable stone column (a stand for targets and props).</summary>
        public LevelObjectDefinition Pedestal(float x, float z, float height, float width = 0.9f, string material = MaterialIds.Stone, float baseY = 0f)
        {
            LevelObjectDefinition o = Add(LevelObjectTypes.Pillar, material, new Vector3(x, baseY + height * 0.5f, z), new Vector3(width, height, width), prefix: "s");
            o.isStatic = true;
            o.Set("unbreakable", 1f);
            return o;
        }

        public LevelObjectDefinition Pillar(float x, float baseY, float z, float height, float width = 0.5f, string material = MaterialIds.Stone, int color = 0)
        {
            LevelObjectDefinition o = Add(LevelObjectTypes.Pillar, material, new Vector3(x, baseY + height * 0.5f + Gap, z), new Vector3(width, height, width), prefix: "c");
            o.colorVariant = color;
            return o;
        }

        public LevelObjectDefinition Ball(float x, float baseY, float z, float diameter, string material = MaterialIds.Rubber, int color = 0)
        {
            LevelObjectDefinition o = Add(LevelObjectTypes.Ball, material, new Vector3(x, baseY + diameter * 0.5f + Gap, z), Vector3.one * diameter, prefix: "o");
            o.colorVariant = color;
            return o;
        }

        public LevelObjectDefinition Jar(float x, float baseY, float z, float scale = 1f, string material = MaterialIds.Ceramic, int color = 0)
        {
            var size = new Vector3(0.6f, 0.8f, 0.6f) * scale;
            LevelObjectDefinition o = Add(LevelObjectTypes.Jar, material, new Vector3(x, baseY + size.y * 0.5f + Gap, z), size, prefix: "j");
            o.colorVariant = color;
            return o;
        }

        public LevelObjectDefinition Weight(float x, float baseY, float z, Vector3 size, string material = MaterialIds.Metal)
        {
            return Add(LevelObjectTypes.Weight, material, new Vector3(x, baseY + size.y * 0.5f + Gap, z), size, prefix: "w");
        }

        /// <summary>Wedge rising toward +z (rotate with yaw). Static unless <paramref name="dynamic"/>.</summary>
        public LevelObjectDefinition Ramp(float x, float baseY, float z, Vector3 size, float yaw = 0f, string material = MaterialIds.Wood, bool dynamic = false)
        {
            LevelObjectDefinition o = Add(LevelObjectTypes.Ramp, material, new Vector3(x, baseY + size.y * 0.5f, z), size, new Vector3(0f, yaw, 0f), prefix: "r");
            if (dynamic) o.Set("dynamic", 1f);
            else o.isStatic = true;
            return o;
        }

        /// <summary>Two-storey frame: pillars carrying a plank, repeated. Returns the height of the top surface.</summary>
        public float Tower(float x, float z, int floors, float width = 1.6f, float depth = 0.6f, float pillarHeight = 1.1f, string material = MaterialIds.Wood,
            int color = 3, float baseY = 0f, float yaw = 0f)
        {
            float y = baseY;
            float plankThickness = 0.2f;
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            for (int f = 0; f < floors; f++)
            {
                Vector3 left = q * new Vector3(-width * 0.5f + 0.18f, 0f, 0f);
                Vector3 right = q * new Vector3(width * 0.5f - 0.18f, 0f, 0f);
                var post = new Vector3(0.28f, pillarHeight, depth * 0.8f);
                Block(x + left.x, y, z + left.z, post, material, yaw, color);
                Block(x + right.x, y, z + right.z, post, material, yaw, color);
                y += pillarHeight + Gap;
                Plank(x, y, z, new Vector3(width, plankThickness, depth), material, yaw, color + 1);
                y += plankThickness + Gap;
            }

            return y;
        }

        /// <summary>Simple stack of cubes; returns the top height.</summary>
        public float Stack(float x, float z, int count, float size = 0.8f, string material = MaterialIds.Wood, int color = 2, float baseY = 0f, float yaw = 0f)
        {
            float y = baseY;
            for (int i = 0; i < count; i++)
            {
                Block(x, y, z, Vector3.one * size, material, yaw, color == 0 ? 0 : 1 + (color - 1 + i) % 8);
                y += size + Gap;
            }

            return y;
        }

        // ------------------------------------------------------------------ mechanisms

        /// <summary>Pendulum hanging from <paramref name="pivot"/>; positive angle raises the bob toward -z (it swings toward +z).</summary>
        public LevelObjectDefinition Pendulum(Vector3 pivot, float length, float angle, float bobDiameter = 0.9f, string material = MaterialIds.Metal, float yaw = 0f,
            bool latched = true)
        {
            LevelObjectDefinition o = Add(LevelObjectTypes.Pendulum, material, pivot, Vector3.one * bobDiameter, new Vector3(0f, yaw, 0f), prefix: "pend");
            o.Set("length", length).Set("angle", angle).Set("latched", latched ? 1f : 0f);
            return o;
        }

        public LevelObjectDefinition Spring(float x, float baseY, float z, float footprint = 1.4f, float height = 0.6f, float launch = 14f, float tiltX = 0f, float yaw = 0f)
        {
            var size = new Vector3(footprint, height, footprint);
            LevelObjectDefinition o = Add(LevelObjectTypes.Spring, MaterialIds.Metal, new Vector3(x, baseY + height * 0.5f, z), size, new Vector3(tiltX, yaw, 0f), prefix: "spr");
            o.isStatic = true;
            o.Set("launch", launch);
            return o;
        }

        public LevelObjectDefinition Plate(float x, float baseY, float z, float footprint = 1.2f, float minMass = 0.4f)
        {
            var size = new Vector3(footprint, 0.25f, footprint);
            LevelObjectDefinition o = Add(LevelObjectTypes.Plate, MaterialIds.Metal, new Vector3(x, baseY + size.y * 0.5f, z), size, prefix: "plate");
            o.isStatic = true;
            o.Set("minMass", minMass);
            return o;
        }

        /// <summary>
        /// Pressure plate stood upright on a static post with its face toward the cannon (-z): any hit presses it.
        /// Much easier to trigger reliably than a floor plate, which the ball has to land on.
        /// </summary>
        public LevelObjectDefinition Button(float x, float centerY, float z, float size = 1.1f, float minMass = 0.4f)
        {
            const float depth = 0.25f;
            StaticBlock(x, 0f, z + depth * 0.5f + 0.15f, new Vector3(size * 0.55f, centerY + size * 0.5f, 0.3f), MaterialIds.Concrete);
            LevelObjectDefinition o = Add(LevelObjectTypes.Plate, MaterialIds.Metal, new Vector3(x, centerY, z), new Vector3(size, depth, size),
                new Vector3(-90f, 0f, 0f), prefix: "plate");
            o.isStatic = true;
            o.Set("minMass", minMass);
            return o;
        }

        /// <summary>Belt along local +x at <paramref name="yaw"/>; mode fire (default), signal or always.</summary>
        public LevelObjectDefinition Conveyor(float x, float baseY, float z, float length, float width = 1.2f, float speed = 3f, float yaw = 0f, string mode = "fire")
        {
            var size = new Vector3(length, 0.35f, width);
            LevelObjectDefinition o = Add(LevelObjectTypes.Conveyor, MaterialIds.Rubber, new Vector3(x, baseY + size.y * 0.5f, z), size, new Vector3(0f, yaw, 0f), prefix: "conv");
            o.isStatic = true;
            o.Set("speed", speed);
            o.SetText("mode", mode);
            return o;
        }

        public LevelObjectDefinition Mover(float x, float baseY, float z, Vector3 size, Vector3 travel, float speed = 2f, string mode = "signal", float delay = 0f,
            string material = MaterialIds.Metal)
        {
            LevelObjectDefinition o = Add(LevelObjectTypes.Mover, material, new Vector3(x, baseY + size.y * 0.5f + Gap, z), size, prefix: "mov");
            o.Set("tx", travel.x).Set("ty", travel.y).Set("tz", travel.z).Set("speed", speed).Set("delay", delay);
            o.SetText("mode", mode);
            return o;
        }

        public LevelObjectDefinition Magnet(Vector3 center, float radius = 5f, float strength = 28f, float yaw = 0f, string mode = "fire")
        {
            LevelObjectDefinition o = Add(LevelObjectTypes.Magnet, MaterialIds.Metal, center, new Vector3(1f, 1f, 1f), new Vector3(0f, yaw, 0f), prefix: "mag");
            o.isStatic = true;
            o.Set("radius", radius).Set("strength", strength);
            o.SetText("mode", mode);
            return o;
        }

        public LevelObjectDefinition GravityZone(Vector3 center, Vector3 size, Vector3 gravity, string mode = "always")
        {
            LevelObjectDefinition o = Add(LevelObjectTypes.GravityZone, MaterialIds.Glass, center, size, prefix: "grav");
            o.isStatic = true;
            o.Set("gx", gravity.x).Set("gy", gravity.y).Set("gz", gravity.z);
            o.SetText("mode", mode);
            return o;
        }

        public LevelObjectDefinition Rope(Vector3 anchor, string bodyId, float slack = 0f, float breakForce = 0f)
        {
            LevelObjectDefinition o = Add(LevelObjectTypes.Rope, MaterialIds.Wood, anchor, new Vector3(0.1f, 0.1f, 0.1f), prefix: "rope");
            o.isStatic = true;
            o.SetText("body", bodyId);
            o.Set("slack", slack).Set("breakForce", breakForce);
            return o;
        }

        /// <summary>Plank bridge centred at (x, deckY, z) spanning local x.</summary>
        public LevelObjectDefinition Bridge(float x, float deckY, float z, float span, float width = 1.4f, int planks = 6, float breakForce = 900f, float breakTorque = 500f,
            float yaw = 0f, string material = MaterialIds.Wood)
        {
            var size = new Vector3(span, 0.18f, width);
            LevelObjectDefinition o = Add(LevelObjectTypes.Bridge, material, new Vector3(x, deckY - 0.09f, z), size, new Vector3(0f, yaw, 0f), prefix: "br");
            o.Set("planks", planks).Set("breakForce", breakForce).Set("breakTorque", breakTorque);
            return o;
        }

        public LevelObjectDefinition PopCrate(float x, float baseY, float z, float size = 0.8f, float radius = 3.2f, float force = 16f, float fuse = 0.4f)
        {
            var s = Vector3.one * size;
            LevelObjectDefinition o = Add(LevelObjectTypes.PopCrate, MaterialIds.Wood, new Vector3(x, baseY + size * 0.5f + Gap, z), s, prefix: "pop");
            o.Set("radius", radius).Set("force", force).Set("fuse", fuse);
            return o;
        }

        /// <summary>Gear (axle along local z after yaw). Param motor in deg/s; starts on a signal.</summary>
        public LevelObjectDefinition Gear(Vector3 center, float diameter, float thickness = 0.3f, int teeth = 12, float arm = 0f, float motor = 0f, float yaw = 0f,
            string driver = null)
        {
            LevelObjectDefinition o = Add(LevelObjectTypes.Gear, MaterialIds.Metal, center, new Vector3(diameter, diameter, thickness), new Vector3(0f, yaw, 0f), prefix: "gear");
            o.Set("teeth", teeth).Set("arm", arm).Set("motor", motor);
            if (!string.IsNullOrEmpty(driver)) o.SetText("driver", driver);
            return o;
        }
    }
}
