using System;
using System.Collections.Generic;
using DominoSmash.Core;
using DominoSmash.Levels;
using UnityEngine;

namespace DominoSmash.EditorTools.Content
{
    /// <summary>
    /// Seeded procedural level generator. Each world mixes shared layouts (domino lines, tower rows, skewers,
    /// pyramids) with templates for its own mechanic. Output is only a candidate: the Play Mode validator decides
    /// whether it ships (stable, solvable, fair aim tolerance, deterministic replay).
    /// </summary>
    public static class LevelGenerator
    {
        private const float MinX = -6.2f;
        private const float MaxX = 6.2f;
        private const float MinZ = -4.6f;
        private const float MaxZ = 5.4f;

        private delegate bool Template(Gen g);

        public static LevelDefinition Generate(int world, int seed)
        {
            // A template may reject its own random layout (out of bounds, no room); retry with derived seeds.
            for (int attempt = 0; attempt < 24; attempt++)
            {
                var rng = new DeterministicRandom(DeterministicRandom.HashString("ds-gen/" + world + "/" + seed + "/" + attempt));
                ContentPipeline.WorldInfo info = ContentPipeline.Worlds[Mathf.Clamp(world, 1, ContentPipeline.Worlds.Length) - 1];
                var k = new LevelKit("w" + world + "-g" + seed.ToString("00"), NameFor(world, seed), world, 100 + seed, info.Theme, 3);
                k.Cannon().Objectives(twoStar: rng.Range(0.32f, 0.5f));
                var g = new Gen(k, rng, world);
                Template template = Pick(world, rng);
                if (!template(g)) continue;
                g.Decorate(rng.Range(1, 3));
                g.PlaceVases(rng.Range(1, 3) + (world >= 4 ? 1 : 0));
                k.Level.hint = HintFor(template);
                k.Level.teaches = info.Mechanic;
                return k.Done();
            }

            throw new InvalidOperationException("Generator could not build world " + world + " seed " + seed);
        }

        private static Template Pick(int world, DeterministicRandom rng)
        {
            Template[] common = { DominoLine, TowerRow, Skewer, Pyramid };
            Template[] own;
            switch (world)
            {
                case 2: own = new Template[] { IceLane, GlassBox, LedgeDrop }; break;
                case 3: own = new Template[] { PlatePendulum, WreckingBall, PlateGear }; break;
                case 4: own = new Template[] { Roller, BridgeSpan, Monoliths }; break;
                case 5: own = new Template[] { RopeDrop, RopeDrop, AnchorSwing }; break;
                case 6: own = new Template[] { PlateConveyor, PlateSpring, PlatePiston }; break;
                case 7: own = new Template[] { ZeroG, Polarity, ZeroG }; break;
                case 8: own = new Template[] { PopCluster, PopChain, DominoPop }; break;
                default: own = null; break;
            }

            if (own == null || rng.Chance(0.3f)) return common[rng.Range(0, common.Length)];
            return own[rng.Range(0, own.Length)];
        }

        // ================================================================== placement context

        private sealed class Gen
        {
            public readonly LevelKit K;
            public readonly DeterministicRandom R;
            public readonly int World;
            private readonly List<Vector3> _occupied = new List<Vector3>(); // x, z, radius
            private readonly List<Vector4> _corridors = new List<Vector4>(); // a.xz, b.xz
            private readonly List<Vector2> _focus = new List<Vector2>();

            public Gen(LevelKit k, DeterministicRandom r, int world)
            {
                K = k;
                R = r;
                World = world;
            }

            public int Color => 1 + R.Range(0, 8);

            public void Occupy(float x, float z, float radius)
            {
                _occupied.Add(new Vector3(x, z, radius));
            }

            public void Focus(float x, float z)
            {
                _focus.Add(new Vector2(x, z));
            }

            public static bool InBounds(float x, float z, float margin = 0.4f)
            {
                return x > MinX + margin && x < MaxX - margin && z > MinZ + margin && z < MaxZ - margin;
            }

            /// <summary>The ball's flight line from the cannon through <paramref name="through"/>, extended past it.</summary>
            public void ShotCorridor(Vector2 through, float extend = 7f)
            {
                var cannon = new Vector2(0f, -11.4f);
                Vector2 d = (through - cannon).normalized;
                _corridors.Add(new Vector4(cannon.x, cannon.y, through.x + d.x * extend, through.y + d.y * extend));
            }

            /// <summary>
            /// The level's trigger: usually an upright button facing the cannon (any hit presses it), sometimes a floor
            /// plate the ball has to land on. Registers the ball's flight corridor to it.
            /// </summary>
            public LevelObjectDefinition Trigger(float x, float baseY, float z, float size)
            {
                LevelObjectDefinition plate;
                if (R.Chance(0.75f))
                {
                    plate = K.Button(x, baseY + R.Range(0.8f, 1.3f), z, Mathf.Clamp(size, 1.0f, 1.3f));
                    ShotCorridor(new Vector2(x, z), 0.6f);
                }
                else
                {
                    plate = K.Plate(x, baseY, z, size);
                    ShotCorridor(new Vector2(x, z), 3f);
                }

                return plate;
            }

            public void Path(Vector2 a, Vector2 b)
            {
                _corridors.Add(new Vector4(a.x, a.y, b.x, b.y));
            }

            public bool Free(float x, float z, float radius, float corridorClearance)
            {
                if (!InBounds(x, z, radius)) return false;
                for (int i = 0; i < _occupied.Count; i++)
                {
                    Vector3 o = _occupied[i];
                    float dx = o.x - x;
                    float dz = o.y - z;
                    float min = o.z + radius + 0.25f;
                    if (dx * dx + dz * dz < min * min) return false;
                }

                var p = new Vector2(x, z);
                for (int i = 0; i < _corridors.Count; i++)
                {
                    Vector4 c = _corridors[i];
                    if (DistanceToSegment(p, new Vector2(c.x, c.y), new Vector2(c.z, c.w)) < corridorClearance + radius) return false;
                }

                return true;
            }

            public void PlaceVases(int count)
            {
                int placed = 0;
                for (int attempt = 0; attempt < 80 && placed < count; attempt++)
                {
                    float x = R.Range(-5.4f, 5.4f);
                    float z = R.Range(-3f, 4.8f);
                    if (!Free(x, z, 0.4f, 1.5f)) continue;
                    K.Vase(x, 0f, z, 1f, placed % 2);
                    Occupy(x, z, 0.4f);
                    placed++;
                }
            }

            /// <summary>Small block stacks near the action (off every flight line) for destruction stars.</summary>
            public void Decorate(int count)
            {
                if (_focus.Count == 0) return;
                int placed = 0;
                for (int attempt = 0; attempt < 60 && placed < count; attempt++)
                {
                    Vector2 f = _focus[R.Range(0, _focus.Count)];
                    float angle = R.Range(0f, Mathf.PI * 2f);
                    float distance = R.Range(1.3f, 2.6f);
                    float x = f.x + Mathf.Cos(angle) * distance;
                    float z = f.y + Mathf.Sin(angle) * distance;
                    if (!Free(x, z, 0.5f, 0.9f)) continue;
                    K.Stack(x, z, R.Range(1, 4), R.Range(0.5f, 0.7f), MaterialIds.Wood, Color, 0f, R.Range(0f, 40f));
                    Occupy(x, z, 0.5f);
                    placed++;
                }
            }

            public string Prop
            {
                get
                {
                    switch (World)
                    {
                        case 2: return R.Chance(0.5f) ? MaterialIds.Glass : MaterialIds.Wood;
                        case 4: return R.Chance(0.4f) ? MaterialIds.Stone : MaterialIds.Wood;
                        case 6: return R.Chance(0.4f) ? MaterialIds.Concrete : MaterialIds.Wood;
                        case 8: return R.Chance(0.4f) ? MaterialIds.Ceramic : MaterialIds.Wood;
                        default: return MaterialIds.Wood;
                    }
                }
            }
        }

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector2.Distance(p, a + ab * t);
        }

        private static Vector2 Dir(float headingDegrees)
        {
            float r = headingDegrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(r), Mathf.Cos(r));
        }

        private static Vector2 Perp(Vector2 d)
        {
            return new Vector2(d.y, -d.x);
        }

        // ================================================================== shared templates

        /// <summary>Straight or curving domino line ending at one or two targets.</summary>
        private static bool DominoLine(Gen g)
        {
            DeterministicRandom r = g.R;
            int n = r.Range(5, 10);
            float spacing = r.Range(0.82f, 0.94f);
            float heading = r.Range(-28f, 28f);
            float turn = r.Chance(0.45f) ? r.Range(30f, 70f) * (r.Chance(0.5f) ? 1f : -1f) : 0f;
            var start = new Vector2(r.Range(-3f, 3f), r.Range(-3.4f, -1.4f));
            var points = new List<Vector2> { start };
            var yaws = new List<float> { heading };
            float step = n > 1 ? turn / (n - 1) : 0f;
            for (int i = 1; i < n; i++)
            {
                Vector2 next = points[i - 1] + Dir(heading + step * (i - 0.5f)) * spacing;
                points.Add(next);
                yaws.Add(heading + step * i);
            }

            float endHeading = heading + turn;
            Vector2 tip = points[n - 1] + Dir(endHeading) * 1.0f;
            foreach (Vector2 p in points)
            {
                if (!Gen.InBounds(p.x, p.y, 0.6f)) return false;
            }

            if (!Gen.InBounds(tip.x, tip.y, 0.8f)) return false;
            string material = g.World == 4 && r.Chance(0.3f) ? MaterialIds.Stone : MaterialIds.Wood;
            int color = g.Color;
            for (int i = 0; i < n; i++)
            {
                LevelObjectDefinition d = g.K.Domino(points[i].x, 0f, points[i].y, yaws[i], material, 1 + (color + i) % 8);
                d.chainLink = true;
                g.Occupy(points[i].x, points[i].y, 0.45f);
                if (i > 0) g.Path(points[i - 1], points[i]);
            }

            bool pair = r.Chance(0.5f);
            if (pair)
            {
                Vector2 side = Perp(Dir(endHeading)) * 0.36f;
                g.K.Target(tip.x + side.x, 0f, tip.y + side.y, 0.85f);
                g.K.Target(tip.x - side.x, 0f, tip.y - side.y, 0.85f);
            }
            else
            {
                g.K.Target(tip.x, 0f, tip.y);
            }

            g.Occupy(tip.x, tip.y, 0.7f);
            g.Path(points[n - 1], tip + Dir(endHeading) * 0.8f);
            g.ShotCorridor(start);
            g.Focus(tip.x, tip.y);
            return true;
        }

        /// <summary>Two or three towers in a line that topple into each other, each carrying a target.</summary>
        private static bool TowerRow(Gen g)
        {
            DeterministicRandom r = g.R;
            int count = r.Range(2, 4);
            float heading = r.Range(-15f, 15f);
            float gap = r.Range(1.6f, 2.1f);
            var start = new Vector2(r.Range(-2.5f, 2.5f), r.Range(-2.6f, -0.8f));
            Vector2 dir = Dir(heading);
            Vector2 last = start;
            for (int i = 0; i < count; i++)
            {
                Vector2 p = start + dir * (gap * i);
                if (!Gen.InBounds(p.x, p.y, 1.2f)) return false;
                int floors = r.Range(1, 3);
                float top = g.K.Tower(p.x, p.y, floors, r.Range(1.3f, 1.7f), 0.6f, r.Range(0.9f, 1.2f), g.Prop, g.Color, 0f, heading);
                g.K.Target(p.x, top, p.y, 0.85f);
                g.Occupy(p.x, p.y, 1.0f);
                if (i > 0) g.Path(last, p);
                last = p;
            }

            Vector2 tip = last + dir * r.Range(1.6f, 2.2f);
            if (Gen.InBounds(tip.x, tip.y, 0.6f) && r.Chance(0.6f))
            {
                g.K.Target(tip.x, 0f, tip.y);
                g.Occupy(tip.x, tip.y, 0.5f);
                g.Path(last, tip);
            }

            g.ShotCorridor(start);
            g.Focus(last.x, last.y);
            return true;
        }

        /// <summary>Targets on pedestals whose heights follow one ballistic arc: a single shot passes through all.</summary>
        private static bool Skewer(Gen g)
        {
            DeterministicRandom r = g.R;
            float yaw = r.Range(-12f, 12f);
            float pitch = r.Range(4.5f, 9f);
            int count = r.Range(2, 5);
            float z0 = r.Range(-2.5f, -0.5f);
            float span = r.Range(3.5f, 5.5f);
            Vector2 first = Vector2.zero;
            for (int i = 0; i < count; i++)
            {
                float z = z0 + span * i / Mathf.Max(1, count - 1);
                Vector3 p = BallAt(yaw, pitch, z);
                if (!Gen.InBounds(p.x, z, 0.6f)) return false;
                float pedestal = p.y - 0.45f;
                if (pedestal < -0.1f) return false;
                if (pedestal > 0.12f)
                {
                    LevelObjectDefinition stand = g.K.Pedestal(p.x, z, pedestal, 0.6f);
                    g.K.Target(p.x, LevelKit.Top(stand), z);
                }
                else
                {
                    g.K.Target(p.x, 0f, z);
                }

                g.Occupy(p.x, z, 0.5f);
                if (i == 0) first = new Vector2(p.x, z);
            }

            g.ShotCorridor(first, 9f);
            g.Focus(first.x, first.y + span * 0.5f);
            return true;
        }

        /// <summary>Block pyramid with targets on and inside it.</summary>
        private static bool Pyramid(Gen g)
        {
            DeterministicRandom r = g.R;
            int rows = r.Range(3, 5);
            float size = r.Range(0.6f, 0.75f);
            float x0 = r.Range(-2.5f, 2.5f);
            float z0 = r.Range(-0.5f, 2.5f);
            float yaw = r.Range(-20f, 20f);
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            int targetRow = r.Range(1, rows);
            int targetSlot = 0;
            string material = g.Prop;
            for (int row = 0; row < rows; row++)
            {
                int blocks = rows - row;
                float y = row * (size + LevelKit.Gap);
                for (int b = 0; b < blocks; b++)
                {
                    float offset = (b - (blocks - 1) * 0.5f) * (size + 0.01f);
                    Vector3 p = q * new Vector3(offset, 0f, 0f);
                    bool target = row == targetRow && b == targetSlot;
                    if (target)
                    {
                        g.K.Target(x0 + p.x, y, z0 + p.z, size / 0.9f * 0.95f);
                    }
                    else
                    {
                        g.K.Block(x0 + p.x, y, z0 + p.z, Vector3.one * size, material, yaw, 1 + (row * 3 + b) % 8);
                    }
                }
            }

            g.K.Target(x0, rows * (size + LevelKit.Gap), z0, 0.9f);
            g.Occupy(x0, z0, rows * size * 0.5f + 0.4f);
            g.ShotCorridor(new Vector2(x0, z0));
            g.Focus(x0, z0);
            return true;
        }

        /// <summary>Centre of the cannonball at depth z for a standard cannon (matches CannonRig's launch).</summary>
        private static Vector3 BallAt(float yaw, float pitch, float z)
        {
            float yr = yaw * Mathf.Deg2Rad;
            float pr = pitch * Mathf.Deg2Rad;
            var dir = new Vector3(Mathf.Sin(yr) * Mathf.Cos(pr), Mathf.Sin(pr), Mathf.Cos(yr) * Mathf.Cos(pr));
            Vector3 muzzle = new Vector3(0f, 0.95f, -13f) + dir * 1.6f;
            Vector3 v = dir * 26f;
            float t = (z - muzzle.z) / v.z;
            return muzzle + v * t + new Vector3(0f, -7.5f * t * t, 0f);
        }

        // ================================================================== world 2 — Frost Peaks

        private static bool IceLane(Gen g)
        {
            DeterministicRandom r = g.R;
            float x = r.Range(-3f, 3f);
            float length = r.Range(5.5f, 8f);
            float z0 = r.Range(-3.5f, -2f);
            float width = r.Range(1.6f, 2.2f);
            float zc = z0 + length * 0.5f;
            if (z0 + length > MaxZ - 0.3f) return false;
            g.K.StaticBlock(x, 0f, zc, new Vector3(width, 0.2f, length), MaterialIds.Ice);
            float puck = r.Range(0.7f, 1.0f);
            g.K.Block(x, 0.2f, z0 + 0.6f + puck * 0.5f, Vector3.one * puck, MaterialIds.Ice).chainLink = true;
            float zt = z0 + length - 0.55f;
            if (r.Chance(0.5f))
            {
                g.K.Target(x - 0.35f, 0.2f, zt, 0.85f);
                g.K.Target(x + 0.35f, 0.2f, zt, 0.85f);
            }
            else
            {
                g.K.Target(x, 0.2f, zt);
            }

            g.Occupy(x, zc, Mathf.Max(width, length) * 0.5f);
            g.ShotCorridor(new Vector2(x, z0 + 1f));
            g.Focus(x, zt);
            return true;
        }

        private static bool GlassBox(Gen g)
        {
            DeterministicRandom r = g.R;
            float x = r.Range(-2.5f, 2.5f);
            float z = r.Range(0.5f, 3f);
            float w = r.Range(1.8f, 2.6f);
            float d = r.Range(1.6f, 2.4f);
            float h = r.Range(1.3f, 1.8f);
            const float t = 0.12f;
            g.K.Block(x, 0f, z - d * 0.5f, new Vector3(w, h, t), MaterialIds.Glass);
            g.K.Block(x, 0f, z + d * 0.5f, new Vector3(w, h, t), MaterialIds.Glass);
            g.K.Block(x - w * 0.5f + t * 0.5f, 0f, z, new Vector3(t, h, d - t), MaterialIds.Glass);
            g.K.Block(x + w * 0.5f - t * 0.5f, 0f, z, new Vector3(t, h, d - t), MaterialIds.Glass);
            float spread = d * 0.25f;
            g.K.Target(x, 0f, z - spread, 0.85f);
            g.K.Target(x, 0f, z + spread, 0.85f);
            if (r.Chance(0.4f)) g.K.Plank(x, h, z, new Vector3(w + 0.1f, 0.1f, d + 0.1f), MaterialIds.Glass);
            g.Occupy(x, z, Mathf.Max(w, d) * 0.6f);
            g.ShotCorridor(new Vector2(x, z));
            g.Focus(x, z);
            return true;
        }

        private static bool LedgeDrop(Gen g)
        {
            DeterministicRandom r = g.R;
            float x = r.Range(-2.5f, 2.5f);
            float z = r.Range(0f, 2f);
            float h = r.Range(2.0f, 2.8f);
            float w = r.Range(2.6f, 3.4f);
            g.K.StaticBlock(x, 0f, z, new Vector3(w, h, 0.8f), MaterialIds.Stone);
            float slab = w - r.Range(0.4f, 0.8f);
            g.K.Block(x, h, z, new Vector3(slab, 0.3f, 0.6f), r.Chance(0.5f) ? MaterialIds.Ice : MaterialIds.Stone).chainLink = true;
            int targets = r.Range(1, 3);
            for (int i = 0; i < targets; i++)
            {
                float tx = targets == 1 ? x : x + (i - 0.5f) * slab * 0.55f;
                g.K.Target(tx, 0f, z + 1.45f);
            }

            g.Occupy(x, z + 0.6f, w * 0.6f);
            g.ShotCorridor(new Vector2(x, z));
            g.Focus(x, z + 1.4f);
            return true;
        }

        // ================================================================== world 3 — Clockwork Garden

        private static bool PlatePendulum(Gen g)
        {
            DeterministicRandom r = g.R;
            float side = r.Chance(0.5f) ? 1f : -1f;
            float zp = r.Range(2.9f, 4.2f);
            float pivotX = r.Range(-1.2f, 1.2f);
            float length = r.Range(3.0f, 3.6f);
            float pivotY = length + 0.7f;
            LevelObjectDefinition plate = g.Trigger(r.Range(-2.5f, 2.5f), 0f, r.Range(-2.6f, -0.8f), r.Range(1.1f, 1.4f));
            g.Occupy(plate.position.x, plate.position.z, 0.9f);
            g.K.StaticBlock(0f, 0f, zp - 1.1f, new Vector3(r.Range(4.6f, 5.6f), 2.6f, 0.4f), MaterialIds.Stone);
            LevelObjectDefinition pend = g.K.Pendulum(new Vector3(pivotX, pivotY, zp), length, r.Range(65f, 80f), r.Range(0.8f, 1.0f), MaterialIds.Metal, side > 0 ? 90f : -90f);
            pend.chainLink = true;
            int targets = r.Range(1, 4);
            for (int i = 0; i < targets; i++)
            {
                float tx = pivotX + side * (-0.4f + i * 0.75f);
                g.K.Target(tx, 0f, zp);
            }

            g.K.Link(plate.id, pend.id);
            g.Occupy(0f, zp, 3.2f);
            g.Focus(plate.position.x, plate.position.z);
            return true;
        }

        private static bool WreckingBall(Gen g)
        {
            DeterministicRandom r = g.R;
            float x = r.Range(-2.5f, 2.5f);
            float z = r.Range(-1f, 0.6f);
            float length = r.Range(3.0f, 3.4f);
            float pivotY = length + 1.1f;
            g.K.Pendulum(new Vector3(x, pivotY, z), length, 0f, 1.0f, MaterialIds.Metal, 0f, false).chainLink = true;
            float shelfZ = z + r.Range(2.4f, 2.8f);
            float shelfH = r.Range(0.8f, 1.1f);
            LevelObjectDefinition shelf = g.K.StaticBlock(x, 0f, shelfZ, new Vector3(2.6f, shelfH, 1.0f), MaterialIds.Stone);
            g.K.Target(x - 0.4f, LevelKit.Top(shelf), shelfZ - 0.25f);
            g.K.Target(x + 0.4f, LevelKit.Top(shelf), shelfZ - 0.25f);
            g.Occupy(x, z + 1.2f, 1.9f);
            g.ShotCorridor(new Vector2(x, z));
            g.Focus(x, shelfZ);
            return true;
        }

        private static bool PlateGear(Gen g)
        {
            DeterministicRandom r = g.R;
            float zg = r.Range(2.4f, 3.6f);
            float xg = r.Range(-1.5f, 1.5f);
            LevelObjectDefinition plate = g.Trigger(r.Range(-2.5f, 2.5f), 0f, r.Range(-2.4f, -0.8f), 1.3f);
            g.Occupy(plate.position.x, plate.position.z, 0.9f);
            g.K.StaticBlock(xg, 0f, zg - 0.8f, new Vector3(5.2f, 2.6f, 0.4f), MaterialIds.Stone);
            LevelObjectDefinition gear = g.K.Gear(new Vector3(xg, 2.2f, zg), 1.2f, 0.3f, 12, 1.5f, r.Range(160f, 260f) * (r.Chance(0.5f) ? 1f : -1f));
            gear.rotation = new Vector3(0f, 0f, 180f);
            gear.chainLink = true;
            foreach (float s in new[] { -1f, 1f })
            {
                if (r.Chance(0.25f)) continue;
                LevelObjectDefinition stand = g.K.Pedestal(xg + s * 1.6f, zg, 0.4f, 0.6f);
                g.K.Target(xg + s * 1.6f, LevelKit.Top(stand), zg);
            }

            if (g.K.Level.CountRole(ObjectRoles.Target) == 0)
            {
                LevelObjectDefinition stand = g.K.Pedestal(xg + 1.6f, zg, 0.4f, 0.6f);
                g.K.Target(xg + 1.6f, LevelKit.Top(stand), zg);
            }

            g.K.Link(plate.id, gear.id);
            g.Occupy(xg, zg, 2.8f);
            g.Focus(plate.position.x, plate.position.z);
            return true;
        }

        // ================================================================== world 4 — Sunset Canyon

        private static bool Roller(Gen g)
        {
            DeterministicRandom r = g.R;
            float x = r.Range(-2.5f, 2.5f);
            float h = r.Range(1.2f, 1.8f);
            float length = r.Range(3.2f, 4.4f);
            float width = r.Range(2.4f, 3.4f);
            float zTop = r.Range(-3.2f, -2.2f);
            g.K.StaticBlock(x, 0f, zTop - 0.6f, new Vector3(width, h, 1.2f), MaterialIds.Stone);
            g.K.Ramp(x, 0f, zTop + length * 0.5f, new Vector3(width, h, length), 180f, MaterialIds.Stone);
            bool log = r.Chance(0.5f);
            if (log)
            {
                float logLength = width - 0.4f;
                g.K.Add(LevelObjectTypes.Pillar, MaterialIds.Wood, new Vector3(x, h + 0.35f + 0.002f, zTop - 0.45f), new Vector3(0.7f, logLength, 0.7f),
                    new Vector3(0f, 0f, 90f), prefix: "log").chainLink = true;
            }
            else
            {
                g.K.Ball(x, h, zTop - 0.6f, r.Range(0.8f, 1.1f), MaterialIds.Stone).chainLink = true;
            }

            float zBottom = zTop + length;
            int targets = r.Range(2, 4);
            for (int i = 0; i < targets; i++)
            {
                float tx = x + (i - (targets - 1) * 0.5f) * (log ? 0.9f : 0.6f);
                float tz = zBottom + r.Range(1.0f, 2.2f);
                if (!Gen.InBounds(tx, tz, 0.5f)) return false;
                g.K.Target(tx, 0f, tz);
            }

            g.Occupy(x, zTop + length * 0.5f, Mathf.Max(width, length) * 0.6f);
            g.Occupy(x, zBottom + 1.6f, 1.2f);
            g.Path(new Vector2(x, zTop), new Vector2(x, zBottom + 3f));
            g.ShotCorridor(new Vector2(x, zTop - 0.6f));
            g.Focus(x, zBottom + 1.5f);
            return true;
        }

        private static bool BridgeSpan(Gen g)
        {
            DeterministicRandom r = g.R;
            float x = r.Range(-1.5f, 1.5f);
            float z = r.Range(0.5f, 3f);
            float span = r.Range(3.4f, 5f);
            float deck = r.Range(1.4f, 2.3f);
            int planks = r.Range(5, 9);
            g.K.Bridge(x, deck, z, span, 1.2f, planks, r.Range(700f, 1100f)).chainLink = true;
            int targets = r.Range(2, 4);
            for (int i = 0; i < targets; i++)
            {
                float tx = x + (i - (targets - 1) * 0.5f) * (span * 0.8f / targets);
                g.K.Target(tx, deck, z, 0.85f);
            }

            g.Occupy(x, z, span * 0.55f);
            g.ShotCorridor(new Vector2(x, z));
            g.Focus(x, z);
            return true;
        }

        private static bool Monoliths(Gen g)
        {
            DeterministicRandom r = g.R;
            int count = r.Range(3, 6);
            float spacing = r.Range(1.3f, 1.6f);
            float heading = r.Range(-12f, 12f);
            var start = new Vector2(r.Range(-2.5f, 2.5f), r.Range(-3.2f, -2f));
            Vector2 dir = Dir(heading);
            Vector2 last = start;
            for (int i = 0; i < count; i++)
            {
                Vector2 p = start + dir * (spacing * i);
                if (!Gen.InBounds(p.x, p.y, 0.8f)) return false;
                g.K.Block(p.x, 0f, p.y, new Vector3(0.9f, 2.4f, 0.4f), MaterialIds.Stone, heading).chainLink = true;
                g.Occupy(p.x, p.y, 0.6f);
                if (i > 0) g.Path(last, p);
                last = p;
            }

            Vector2 tip = last + dir * r.Range(1.1f, 1.5f);
            if (!Gen.InBounds(tip.x, tip.y, 0.6f)) return false;
            Vector2 side = Perp(dir) * 0.3f;
            g.K.Target(tip.x + side.x, 0f, tip.y + side.y, 0.85f);
            g.K.Target(tip.x - side.x, 0f, tip.y - side.y, 0.85f);
            g.Occupy(tip.x, tip.y, 0.6f);
            g.Path(last, tip + dir);
            g.ShotCorridor(start);
            g.Focus(tip.x, tip.y);
            return true;
        }

        // ================================================================== world 5 — Rope Harbor

        private static bool RopeDrop(Gen g)
        {
            DeterministicRandom r = g.R;
            int count = r.Range(1, 4);
            float yaw = r.Range(-10f, 10f);
            float z0 = r.Range(-0.5f, 1f);
            float gap = r.Range(2.2f, 2.8f);
            float beamY = 5.4f;
            float weightBase = r.Range(2.4f, 2.8f);
            var anchors = new List<Vector2>();
            for (int i = 0; i < count; i++)
            {
                float z = z0 + gap * i;
                Vector3 p = BallAt(yaw, 6f, z);
                var at = new Vector2(p.x, z);
                if (!Gen.InBounds(at.x, at.y, 1f)) return false;
                anchors.Add(at);
            }

            Vector2 first = anchors[0];
            Vector2 lastA = anchors[anchors.Count - 1];
            Vector2 mid = (first + lastA) * 0.5f;
            float beamLength = Vector2.Distance(first, lastA) + 1.2f;
            Vector2 axis = (lastA - first).sqrMagnitude > 1e-4f ? (lastA - first).normalized : new Vector2(0f, 1f);
            float beamYaw = Mathf.Atan2(axis.x, axis.y) * Mathf.Rad2Deg;
            Vector2 postA = mid - axis * (beamLength * 0.5f);
            Vector2 postB = mid + axis * (beamLength * 0.5f);
            Vector2 offset = Perp(axis) * 1.3f;
            // Posts stand beside the line so the ball's corridor stays open; the beam crosses above.
            foreach (Vector2 post in new[] { postA + offset, postB + offset })
            {
                g.K.StaticBlock(post.x, 0f, post.y, new Vector3(0.3f, beamY, 0.3f), MaterialIds.Wood);
            }

            g.K.StaticBlock(mid.x + offset.x * 0.5f, beamY, mid.y + offset.y * 0.5f, new Vector3(1.6f, 0.3f, beamLength + 0.3f), MaterialIds.Wood, beamYaw);
            g.K.StaticBlock(mid.x, beamY, mid.y, new Vector3(0.3f, 0.3f, beamLength), MaterialIds.Wood, beamYaw);
            for (int i = 0; i < anchors.Count; i++)
            {
                Vector2 a = anchors[i];
                LevelObjectDefinition weight = g.K.Weight(a.x, weightBase, a.y, Vector3.one * r.Range(0.7f, 0.9f));
                g.K.Rope(new Vector3(a.x, beamY - 0.05f, a.y), weight.id).chainLink = true;
                Vector2 wall = a - Dir(yaw) * 0.75f;
                g.K.StaticBlock(wall.x, 0f, wall.y, new Vector3(1.6f, 1.1f, 0.3f), MaterialIds.Stone, yaw);
                g.K.Target(a.x, 0f, a.y);
                g.Occupy(a.x, a.y, 1f);
            }

            g.Occupy(postA.x + offset.x, postA.y + offset.y, 0.4f);
            g.Occupy(postB.x + offset.x, postB.y + offset.y, 0.4f);
            g.ShotCorridor(first, 8f);
            g.Focus(mid.x, mid.y);
            return true;
        }

        private static bool AnchorSwing(Gen g)
        {
            DeterministicRandom r = g.R;
            float x = r.Range(-2f, 2f);
            float z = r.Range(-0.5f, 1f);
            float beamY = r.Range(5.6f, 6.0f);
            float rope = r.Range(2.6f, 3.2f);
            Vector3 size = new Vector3(1.0f, 0.9f, 0.7f);
            float weightBase = beamY - 0.05f - rope - size.y;
            g.K.StaticBlock(x - 1.4f, 0f, z, new Vector3(0.3f, beamY, 0.3f), MaterialIds.Wood);
            g.K.StaticBlock(x + 1.4f, 0f, z, new Vector3(0.3f, beamY, 0.3f), MaterialIds.Wood);
            g.K.StaticBlock(x, beamY, z, new Vector3(3.1f, 0.3f, 0.3f), MaterialIds.Wood);
            LevelObjectDefinition weight = g.K.Weight(x, weightBase, z, size);
            g.K.Rope(new Vector3(x, beamY - 0.05f, z), weight.id).chainLink = true;
            float shelfZ = z + r.Range(2.0f, 2.4f);
            float shelfTop = weightBase + r.Range(0.2f, 0.5f);
            LevelObjectDefinition shelf = g.K.StaticBlock(x, 0f, shelfZ, new Vector3(2.4f, shelfTop, 0.8f), MaterialIds.Stone);
            g.K.Target(x - 0.5f, LevelKit.Top(shelf), shelfZ);
            g.K.Target(x + 0.5f, LevelKit.Top(shelf), shelfZ);
            g.Occupy(x, z + 1.1f, 2.2f);
            g.ShotCorridor(new Vector2(x, z));
            g.Focus(x, shelfZ);
            return true;
        }

        // ================================================================== world 6 — Spring Factory

        private static bool PlateConveyor(Gen g)
        {
            DeterministicRandom r = g.R;
            float z = r.Range(2.2f, 3.6f);
            float h = r.Range(1.2f, 2f);
            float length = r.Range(3.4f, 4.6f);
            float dir = r.Chance(0.5f) ? 1f : -1f;
            float x = r.Range(-1.5f, 1.5f);
            LevelObjectDefinition plate = g.Trigger(r.Range(-2.5f, 2.5f), 0f, r.Range(-2.4f, -0.8f), 1.3f);
            g.Occupy(plate.position.x, plate.position.z, 0.9f);
            g.K.StaticBlock(x, 0f, z - 0.85f, new Vector3(length + 1.4f, h + 1.3f, 0.4f), MaterialIds.Concrete);
            g.K.StaticBlock(x, 0f, z, new Vector3(length, h, 1.2f), MaterialIds.Concrete);
            LevelObjectDefinition belt = g.K.Conveyor(x, h, z, length, 1.2f, r.Range(2.5f, 3.5f) * dir, 0f, "signal");
            belt.chainLink = true;
            int targets = r.Range(2, 4);
            for (int i = 0; i < targets; i++)
            {
                g.K.Target(x + (i - (targets - 1) * 0.5f) * 0.95f, h + 0.35f, z);
            }

            g.K.Link(plate.id, belt.id);
            g.Occupy(x, z, length * 0.6f + 0.8f);
            g.Focus(plate.position.x, plate.position.z);
            return true;
        }

        private static bool PlateSpring(Gen g)
        {
            DeterministicRandom r = g.R;
            float x = r.Range(-2f, 2f);
            float zs = r.Range(-0.6f, 0.8f);
            float tiltDeg = r.Range(10f, 18f);
            float launch = r.Range(8.5f, 11f);
            LevelObjectDefinition plate = g.Trigger(x + r.Range(-1.2f, 1.2f), 0f, zs - r.Range(1.8f, 2.6f), 1.3f);
            g.Occupy(plate.position.x, plate.position.z, 0.9f);
            LevelObjectDefinition spring = g.K.Spring(x, 0f, zs, 1.3f, 0.6f, launch, tiltDeg);
            spring.chainLink = true;
            float tilt = tiltDeg * Mathf.Deg2Rad;
            var up = new Vector3(0f, Mathf.Cos(tilt), Mathf.Sin(tilt));
            Vector3 padTop = new Vector3(x, 0.3f, zs) + up * 0.3f;
            Vector3 cargo = padTop + up * 0.302f;
            g.K.Add(LevelObjectTypes.Block, MaterialIds.Rubber, cargo, Vector3.one * 0.6f, new Vector3(tiltDeg, 0f, 0f), prefix: "b").colorVariant = g.Color;
            float vy = launch * up.y;
            float vz = launch * up.z;
            float flight = (vy + Mathf.Sqrt(vy * vy + 30f * (cargo.y - 0.45f))) / 15f;
            float land = cargo.z + vz * flight;
            if (!Gen.InBounds(x, land, 0.6f) || land < zs + 1.6f + 0.5f) return false;
            g.K.StaticBlock(x, 0f, zs + 1.4f, new Vector3(3.4f, 2f, 0.4f), MaterialIds.Concrete);
            g.K.Target(x - 0.35f, 0f, land, 0.85f);
            g.K.Target(x + 0.35f, 0f, land, 0.85f);
            g.K.Link(plate.id, spring.id);
            g.Occupy(x, zs + 1f, 2f);
            g.Occupy(x, land, 0.8f);
            g.Focus(plate.position.x, plate.position.z);
            return true;
        }

        private static bool PlatePiston(Gen g)
        {
            DeterministicRandom r = g.R;
            float z = r.Range(2.6f, 3.8f);
            float dir = r.Chance(0.5f) ? 1f : -1f;
            int n = r.Range(3, 6);
            float spacing = r.Range(0.85f, 0.95f);
            float x0 = -dir * (spacing * (n - 1) * 0.5f + 0.4f);
            LevelObjectDefinition plate = g.Trigger(r.Range(-2.5f, 2.5f), 0f, r.Range(-2.4f, -0.8f), 1.3f);
            g.Occupy(plate.position.x, plate.position.z, 0.9f);
            g.K.StaticBlock(0f, 0f, z - 1.4f, new Vector3(7f, 2.6f, 0.4f), MaterialIds.Concrete);
            LevelObjectDefinition ram = g.K.Mover(x0 - dir * 1.0f, 0f, z, new Vector3(0.6f, 1f, 1f), new Vector3(dir * 1.4f, 0f, 0f), 3f);
            ram.chainLink = true;
            var a = new Vector2(x0, z);
            var b = new Vector2(x0 + dir * spacing * (n - 1), z);
            g.K.DominoRow(a, b, n, 0f, MaterialIds.Wood, g.Color, 1f, true);
            float tx = b.x + dir * 0.95f;
            if (!Gen.InBounds(tx, z, 0.5f)) return false;
            g.K.Target(tx, 0f, z);
            g.K.Link(plate.id, ram.id);
            g.Occupy(0f, z, 3.8f);
            g.Focus(plate.position.x, plate.position.z);
            return true;
        }

        // ================================================================== world 7 — Magnet Lab

        private static bool ZeroG(Gen g)
        {
            DeterministicRandom r = g.R;
            float x = r.Range(-2f, 2f);
            float z = r.Range(1.6f, 3.2f);
            float w = r.Range(2.8f, 3.6f);
            float ceiling = r.Range(2.6f, 3.2f);
            LevelObjectDefinition plate = g.Trigger(r.Range(-2.5f, 2.5f), 0f, r.Range(-2.4f, -0.8f), 1.3f);
            g.Occupy(plate.position.x, plate.position.z, 0.9f);
            g.K.StaticBlock(x, 0f, z - 1.3f, new Vector3(w + 0.4f, 1.4f, 0.4f), MaterialIds.Concrete);
            g.K.StaticBlock(x, ceiling, z, new Vector3(w + 0.4f, 0.3f, 2f), MaterialIds.Concrete);
            LevelObjectDefinition field = g.K.GravityZone(new Vector3(x, ceiling * 0.5f, z), new Vector3(w, ceiling, 1.8f), new Vector3(0f, r.Range(8f, 12f), 0f), "signal");
            field.chainLink = true;
            int targets = r.Range(2, 4);
            for (int i = 0; i < targets; i++) g.K.Target(x + (i - (targets - 1) * 0.5f) * (w / (targets + 0.5f)), 0f, z);
            g.K.Link(plate.id, field.id);
            g.Occupy(x, z, w * 0.6f + 0.4f);
            g.Focus(plate.position.x, plate.position.z);
            return true;
        }

        private static bool Polarity(Gen g)
        {
            DeterministicRandom r = g.R;
            float x = r.Range(-1.5f, 1.5f);
            float zm = r.Range(4f, 4.8f);
            LevelObjectDefinition plate = g.Trigger(r.Range(-2.5f, 2.5f), 0f, r.Range(-2.4f, -0.9f), 1.3f);
            g.Occupy(plate.position.x, plate.position.z, 0.9f);
            g.K.StaticBlock(x, 0f, 0.7f, new Vector3(4.6f, 1.3f, 0.3f), MaterialIds.Concrete);
            LevelObjectDefinition magnet = g.K.Magnet(new Vector3(x, 0.5f, zm), 5f, r.Range(110f, 140f), 0f, "signal");
            magnet.chainLink = true;
            foreach (float s in new[] { -1f, 1f })
            {
                float bx = x + s * r.Range(1.2f, 1.7f);
                float bz = r.Range(1.4f, 1.9f);
                g.K.Block(bx, 0f, bz, Vector3.one * 0.6f, MaterialIds.Metal);
                Vector2 toMagnet = new Vector2(x - bx, zm - bz);
                Vector2 t = new Vector2(bx, bz) + toMagnet * 0.5f;
                g.K.Target(t.x, 0f, t.y);
            }

            g.K.Link(plate.id, magnet.id);
            g.Occupy(x, 3f, 2.6f);
            g.Focus(plate.position.x, plate.position.z);
            return true;
        }

        // ================================================================== world 8 — Pop Festival

        private static bool PopCluster(Gen g)
        {
            DeterministicRandom r = g.R;
            float x = r.Range(-2.5f, 2.5f);
            float z = r.Range(0.5f, 3f);
            g.K.PopCrate(x, 0f, z).chainLink = true;
            int targets = r.Range(3, 7);
            float start = r.Range(0f, 360f);
            for (int i = 0; i < targets; i++)
            {
                float angle = (start + i * 360f / targets) * Mathf.Deg2Rad;
                float d = r.Range(1.2f, 2.1f);
                float tx = x + Mathf.Sin(angle) * d;
                float tz = z + Mathf.Cos(angle) * d;
                if (!Gen.InBounds(tx, tz, 0.5f)) continue;
                g.K.Target(tx, 0f, tz, 0.85f);
            }

            if (g.K.Level.CountRole(ObjectRoles.Target) < 2) return false;
            g.Occupy(x, z, 4.2f);
            g.ShotCorridor(new Vector2(x, z));
            g.Focus(x, z);
            return true;
        }

        private static bool PopChain(Gen g)
        {
            DeterministicRandom r = g.R;
            int count = r.Range(2, 5);
            var p = new Vector2(r.Range(-3f, 3f), r.Range(-2.5f, -0.8f));
            float heading = r.Range(-40f, 40f);
            var crates = new List<Vector2>();
            for (int i = 0; i < count; i++)
            {
                if (!Gen.InBounds(p.x, p.y, 0.8f)) return false;
                crates.Add(p);
                heading += r.Range(-45f, 45f);
                heading = Mathf.Clamp(heading, -60f, 60f);
                p += Dir(heading) * r.Range(1.9f, 2.4f);
            }

            foreach (Vector2 c in crates)
            {
                g.K.PopCrate(c.x, 0f, c.y).chainLink = true;
                g.Occupy(c.x, c.y, 3.8f);
            }

            for (int i = 1; i < crates.Count; i++)
            {
                Vector2 c = crates[i];
                int around = r.Range(1, 3);
                for (int j = 0; j < around; j++)
                {
                    float angle = r.Range(0f, Mathf.PI * 2f);
                    float tx = c.x + Mathf.Sin(angle) * 1.3f;
                    float tz = c.y + Mathf.Cos(angle) * 1.3f;
                    if (Gen.InBounds(tx, tz, 0.5f)) g.K.Target(tx, 0f, tz, 0.85f);
                }
            }

            if (g.K.Level.CountRole(ObjectRoles.Target) == 0) return false;
            g.ShotCorridor(crates[0]);
            g.Focus(crates[crates.Count - 1].x, crates[crates.Count - 1].y);
            return true;
        }

        private static bool DominoPop(Gen g)
        {
            DeterministicRandom r = g.R;
            int n = r.Range(4, 8);
            float heading = r.Range(-20f, 20f);
            var start = new Vector2(r.Range(-2.5f, 2.5f), r.Range(-3.2f, -1.8f));
            Vector2 dir = Dir(heading);
            Vector2 end = start + dir * (0.88f * (n - 1));
            Vector2 crate = end + dir * 1.05f;
            if (!Gen.InBounds(crate.x, crate.y, 1.6f)) return false;
            g.K.DominoRow(start, end, n, 0f, MaterialIds.Wood, g.Color, 1f, true);
            LevelObjectDefinition pop = g.K.PopCrate(crate.x, 0f, crate.y, 0.8f, 3.2f, 16f, 0.3f);
            pop.chainLink = true;
            pop.Set("trigger", 2.5f);
            int targets = r.Range(2, 5);
            for (int i = 0; i < targets; i++)
            {
                float angle = (heading - 90f + i * 180f / Mathf.Max(1, targets - 1)) * Mathf.Deg2Rad;
                var t = new Vector2(crate.x + Mathf.Sin(angle) * 1.4f, crate.y + Mathf.Cos(angle) * 1.4f);
                if (Gen.InBounds(t.x, t.y, 0.5f)) g.K.Target(t.x, 0f, t.y, 0.85f);
            }

            if (g.K.Level.CountRole(ObjectRoles.Target) == 0) return false;
            g.Occupy(crate.x, crate.y, 4.2f);
            g.Path(start, end);
            g.ShotCorridor(start);
            g.Focus(crate.x, crate.y);
            return true;
        }

        // ================================================================== names and hints

        private static readonly string[][] Adjectives =
        {
            new[] { "Wobbly", "Busy", "Tidy", "Rickety", "Cosy", "Clever", "Tiny", "Lucky", "Tippy", "Snappy", "Plucky", "Sunny" },
            new[] { "Frosty", "Glassy", "Chilly", "Crisp", "Polar", "Gleaming", "Brittle", "Silent", "Snowy", "Shiny", "Icy", "Pale" },
            new[] { "Ticking", "Swinging", "Blooming", "Leafy", "Winding", "Mossy", "Humming", "Dewy", "Clicking", "Mellow", "Breezy", "Sprouting" },
            new[] { "Dusty", "Rolling", "Golden", "Rocky", "Windy", "Amber", "Crumbly", "Sunlit", "Craggy", "Sandy", "Rusty", "Warm" },
            new[] { "Salty", "Swaying", "Knotted", "Misty", "Choppy", "Anchored", "Tidal", "Breezy", "Briny", "Coiled", "Drifting", "Foggy" },
            new[] { "Springy", "Clanking", "Buzzing", "Steamy", "Pressed", "Whirring", "Busy", "Bouncy", "Geared", "Rattling", "Shiny", "Puffing" },
            new[] { "Magnetic", "Floating", "Charged", "Humming", "Polar", "Weightless", "Glowing", "Curious", "Buzzing", "Orbital", "Static", "Quantum" },
            new[] { "Popping", "Dazzling", "Merry", "Sparkly", "Bubbly", "Jolly", "Loud", "Festive", "Fizzy", "Bright", "Bursting", "Zany" }
        };

        private static readonly string[][] Nouns =
        {
            new[] { "Workbench", "Toybox", "Shelf", "Line-up", "Clatter", "Corner", "Parade", "Playroom", "Tumble", "Gadget", "Rumble", "Gallery" },
            new[] { "Glacier", "Ridge", "Icefall", "Window", "Crevasse", "Summit", "Drift", "Lantern", "Pass", "Mirror", "Slope", "Hollow" },
            new[] { "Arbor", "Hedge", "Sundial", "Trellis", "Gazebo", "Orchard", "Pergola", "Meadow", "Fountain", "Greenhouse", "Lawn", "Maze" },
            new[] { "Mesa", "Gulch", "Canyon", "Ridge", "Outcrop", "Ravine", "Bluff", "Arch", "Overlook", "Trail", "Ledge", "Butte" },
            new[] { "Pier", "Dock", "Wharf", "Mooring", "Crane", "Lighthouse", "Jetty", "Harbour", "Rigging", "Pulley", "Cargo", "Quay" },
            new[] { "Press", "Piston", "Boiler", "Line", "Assembly", "Workshop", "Spring", "Gauge", "Valve", "Lever", "Belt", "Foundry" },
            new[] { "Coil", "Chamber", "Field", "Reactor", "Lab", "Prototype", "Pole", "Vault", "Orbit", "Signal", "Circuit", "Pulse" },
            new[] { "Parade", "Finale", "Carnival", "Fanfare", "Confetti", "Fireworks", "Bandstand", "Party", "Encore", "Jubilee", "Spectacle", "Show" }
        };

        private static string NameFor(int world, int seed)
        {
            string[] adjectives = Adjectives[Mathf.Clamp(world, 1, 8) - 1];
            string[] nouns = Nouns[Mathf.Clamp(world, 1, 8) - 1];
            // A fixed walk through the adjective×noun grid: unique for the first 144 seeds of a world.
            int a = (seed * 5) % adjectives.Length;
            int n = (seed * 7 + seed / adjectives.Length) % nouns.Length;
            return adjectives[a] + " " + nouns[n];
        }

        private static string HintFor(Template template)
        {
            string name = template.Method.Name;
            switch (name)
            {
                case nameof(DominoLine): return "Tip the first domino toward the crystals.";
                case nameof(TowerRow): return "Topple the first tower into the next.";
                case nameof(Skewer): return "One arc can pass through every crystal.";
                case nameof(Pyramid): return "Knock out the base and let the top fall.";
                case nameof(IceLane): return "Slide the ice block down its lane.";
                case nameof(GlassBox): return "Glass barely slows the ball down.";
                case nameof(LedgeDrop): return "Push the slab off the top of the wall.";
                case nameof(PlatePendulum): return "The plate releases the pendulum.";
                case nameof(WreckingBall): return "Hit the hanging ball and let it swing.";
                case nameof(PlateGear): return "The plate starts the gear's motor.";
                case nameof(Roller): return "Roll it down the slope.";
                case nameof(BridgeSpan): return "Break the bridge and everything falls.";
                case nameof(Monoliths): return "Stone slabs make heavy dominoes.";
                case nameof(RopeDrop): return "Fly through every rope in one arc.";
                case nameof(AnchorSwing): return "Swing the weight into the shelf.";
                case nameof(PlateConveyor): return "Start the belt with the plate.";
                case nameof(PlateSpring): return "The plate fires the spring.";
                case nameof(PlatePiston): return "The plate drives the piston.";
                case nameof(ZeroG): return "Switch the gravity field on.";
                case nameof(Polarity): return "The magnet pulls the iron blocks.";
                case nameof(PopCluster): return "One pop clears the whole cluster.";
                case nameof(PopChain): return "Light the first crate; the rest follow.";
                case nameof(DominoPop): return "The dominoes knock the pop crate.";
                default: return "";
            }
        }
    }
}
