using System.Collections.Generic;
using UnityEngine;

namespace DominoSmash.Physics
{
    /// <summary>
    /// Procedural, smooth-shaded meshes for intact props. Rounded silhouettes catch highlights and read well
    /// on small screens; colours are stored per vertex so one material can serve many prop variants.
    /// </summary>
    public static class ShapeFactory
    {
        /// <summary>Box with rounded edges (radius <paramref name="radius"/>) built from a remapped cube grid.</summary>
        public static void RoundedBox(MeshBuilder mb, Vector3 size, float radius, int segments, Color color, float uvScale, bool verticalShade = true)
        {
            Vector3 e = size * 0.5f;
            float r = Mathf.Clamp(radius, 0.001f, Mathf.Min(e.x, Mathf.Min(e.y, e.z)) * 0.95f);
            segments = Mathf.Clamp(segments, 1, 6);
            float[] xs = AxisCoords(e.x, r, segments);
            float[] ys = AxisCoords(e.y, r, segments);
            float[] zs = AxisCoords(e.z, r, segments);
            Vector3 inner = e - new Vector3(r, r, r);

            // +X / -X faces: grid over (z, y)
            Face(mb, zs, ys, (u, v) => new Vector3(e.x, v, u), inner, r, e, color, uvScale, verticalShade);
            Face(mb, ys, zs, (u, v) => new Vector3(-e.x, u, v), inner, r, e, color, uvScale, verticalShade);
            // +Y / -Y faces: grid over (x, z)
            Face(mb, xs, zs, (u, v) => new Vector3(u, e.y, v), inner, r, e, color, uvScale, verticalShade);
            Face(mb, zs, xs, (u, v) => new Vector3(v, -e.y, u), inner, r, e, color, uvScale, verticalShade);
            // +Z / -Z faces: grid over (x, y)
            Face(mb, ys, xs, (u, v) => new Vector3(v, u, e.z), inner, r, e, color, uvScale, verticalShade);
            Face(mb, xs, ys, (u, v) => new Vector3(u, v, -e.z), inner, r, e, color, uvScale, verticalShade);
        }

        private static float[] AxisCoords(float halfExtent, float radius, int segments)
        {
            var coords = new float[(segments + 1) * 2];
            for (int k = 0; k <= segments; k++)
            {
                float theta = k / (float)segments * Mathf.PI * 0.5f;
                float offset = radius * (1f - Mathf.Cos(theta));
                coords[k] = -halfExtent + offset;
                coords[coords.Length - 1 - k] = halfExtent - offset;
            }

            return coords;
        }

        private delegate Vector3 GridToCube(float u, float v);

        private static void Face(MeshBuilder mb, float[] us, float[] vs, GridToCube toCube, Vector3 inner, float r, Vector3 e, Color color, float uvScale, bool verticalShade)
        {
            int start = mb.VertexCount;
            int width = us.Length;
            for (int j = 0; j < vs.Length; j++)
            {
                for (int i = 0; i < us.Length; i++)
                {
                    Vector3 q = toCube(us[i], vs[j]);
                    Vector3 clamped = new Vector3(
                        Mathf.Clamp(q.x, -inner.x, inner.x),
                        Mathf.Clamp(q.y, -inner.y, inner.y),
                        Mathf.Clamp(q.z, -inner.z, inner.z));
                    Vector3 d = q - clamped;
                    Vector3 n = d.sqrMagnitude > 1e-12f ? d.normalized : Vector3.up;
                    Vector3 p = clamped + n * r;
                    Color c = color;
                    if (verticalShade)
                    {
                        float t = Mathf.InverseLerp(-e.y, e.y, p.y);
                        float shade = Mathf.Lerp(0.86f, 1.04f, t);
                        c = new Color(color.r * shade, color.g * shade, color.b * shade, color.a);
                    }

                    mb.AddVertex(p, n, ConvexPolyhedron.ProjectUv(p, n, uvScale), c);
                }
            }

            for (int j = 0; j + 1 < vs.Length; j++)
            {
                for (int i = 0; i + 1 < width; i++)
                {
                    int a = start + j * width + i;
                    int b = a + 1;
                    int c = a + width + 1;
                    int d = a + width;
                    Vector3 outward = mb.Normals[a] + mb.Normals[b] + mb.Normals[c] + mb.Normals[d];
                    mb.AddQuadFacing(a, b, c, d, outward);
                }
            }
        }

        /// <summary>
        /// Surface of revolution around +Y. <paramref name="profile"/> holds (radius, height) pairs from bottom to top.
        /// Profile corners sharper than <paramref name="creaseAngle"/> get split normals.
        /// </summary>
        public static void Lathe(MeshBuilder mb, IList<Vector2> profile, int radialSegments, Color color, float uvScale, float creaseAngle = 50f, Color? topColor = null)
        {
            int count = profile.Count;
            if (count < 2) return;
            var segNormals = new Vector2[count - 1];
            for (int k = 0; k < count - 1; k++)
            {
                Vector2 t = profile[k + 1] - profile[k];
                Vector2 n = new Vector2(t.y, -t.x);
                segNormals[k] = n.sqrMagnitude > 1e-12f ? n.normalized : Vector2.right;
            }

            // Expand profile into rings; creases duplicate the ring with two different normals.
            var ringPoints = new List<Vector2>();
            var ringNormals = new List<Vector2>();
            var ringBreak = new List<bool>();
            float cosCrease = Mathf.Cos(creaseAngle * Mathf.Deg2Rad);
            for (int k = 0; k < count; k++)
            {
                if (k == 0)
                {
                    ringPoints.Add(profile[k]);
                    ringNormals.Add(segNormals[0]);
                    ringBreak.Add(false);
                }
                else if (k == count - 1)
                {
                    ringPoints.Add(profile[k]);
                    ringNormals.Add(segNormals[count - 2]);
                    ringBreak.Add(false);
                }
                else
                {
                    Vector2 a = segNormals[k - 1];
                    Vector2 b = segNormals[k];
                    if (Vector2.Dot(a, b) < cosCrease)
                    {
                        ringPoints.Add(profile[k]);
                        ringNormals.Add(a);
                        ringBreak.Add(false);
                        ringPoints.Add(profile[k]);
                        ringNormals.Add(b);
                        ringBreak.Add(true);
                    }
                    else
                    {
                        ringPoints.Add(profile[k]);
                        ringNormals.Add((a + b).normalized);
                        ringBreak.Add(false);
                    }
                }
            }

            float minY = profile[0].y;
            float maxY = profile[count - 1].y;
            for (int k = 0; k < count; k++)
            {
                minY = Mathf.Min(minY, profile[k].y);
                maxY = Mathf.Max(maxY, profile[k].y);
            }

            int start = mb.VertexCount;
            int stride = radialSegments + 1;
            for (int k = 0; k < ringPoints.Count; k++)
            {
                Vector2 p = ringPoints[k];
                Vector2 n2 = ringNormals[k];
                float t = Mathf.InverseLerp(minY, maxY, p.y);
                Color c = topColor.HasValue ? Color.Lerp(color, topColor.Value, t) : color;
                float shade = Mathf.Lerp(0.88f, 1.03f, t);
                c = new Color(c.r * shade, c.g * shade, c.b * shade, c.a);
                for (int j = 0; j <= radialSegments; j++)
                {
                    float angle = j / (float)radialSegments * Mathf.PI * 2f;
                    float cos = Mathf.Cos(angle);
                    float sin = Mathf.Sin(angle);
                    var position = new Vector3(p.x * cos, p.y, p.x * sin);
                    var normal = new Vector3(n2.x * cos, n2.y, n2.x * sin);
                    var uv = new Vector2(j / (float)radialSegments * Mathf.Max(p.x, 0.05f) * Mathf.PI * 2f, p.y) * uvScale;
                    mb.AddVertex(position, normal, uv, c);
                }
            }

            for (int k = 0; k + 1 < ringPoints.Count; k++)
            {
                if (ringBreak[k + 1] && ringPoints[k] == ringPoints[k + 1]) continue;
                for (int j = 0; j < radialSegments; j++)
                {
                    int a = start + k * stride + j;
                    int b = a + 1;
                    int c = a + stride + 1;
                    int d = a + stride;
                    Vector3 outward = mb.Normals[a] + mb.Normals[b] + mb.Normals[c] + mb.Normals[d];
                    if ((mb.Vertices[a] - mb.Vertices[d]).sqrMagnitude < 1e-12f && (mb.Vertices[b] - mb.Vertices[c]).sqrMagnitude < 1e-12f) continue;
                    mb.AddQuadFacing(a, b, c, d, outward);
                }
            }
        }

        public static void Sphere(MeshBuilder mb, float radius, int rings, int segments, Color color, float uvScale)
        {
            rings = Mathf.Max(3, rings);
            var profile = new List<Vector2>(rings + 1);
            for (int k = 0; k <= rings; k++)
            {
                float phi = k / (float)rings * Mathf.PI;
                profile.Add(new Vector2(Mathf.Sin(phi) * radius, -Mathf.Cos(phi) * radius));
            }

            Lathe(mb, profile, segments, color, uvScale, 89f);
        }

        /// <summary>Cylinder along Y with rounded rims.</summary>
        public static void RoundedCylinder(MeshBuilder mb, float radius, float height, float bevel, int radialSegments, Color color, float uvScale, Color? topColor = null)
        {
            float h = height * 0.5f;
            float b = Mathf.Clamp(bevel, 0.001f, Mathf.Min(radius, h) * 0.9f);
            var profile = new List<Vector2> { new Vector2(0f, -h), new Vector2(radius - b, -h) };
            for (int k = 1; k <= 3; k++)
            {
                float a = k / 3f * Mathf.PI * 0.5f;
                profile.Add(new Vector2(radius - b + Mathf.Sin(a) * b, -h + b - Mathf.Cos(a) * b));
            }

            profile.Add(new Vector2(radius, h - b));
            for (int k = 1; k <= 3; k++)
            {
                float a = k / 3f * Mathf.PI * 0.5f;
                profile.Add(new Vector2(radius - b + Mathf.Cos(a) * b, h - b + Mathf.Sin(a) * b));
            }

            profile.Add(new Vector2(0f, h));
            Lathe(mb, profile, radialSegments, color, uvScale, 60f, topColor);
        }

        /// <summary>Porcelain vase silhouette (radius, height) as a lathe profile from the base (y = 0) upward.</summary>
        public static List<Vector2> VaseProfile(float radius, float height)
        {
            float R = radius;
            float H = height;
            return new List<Vector2>
            {
                new Vector2(0f, 0f),
                new Vector2(0.52f * R, 0f),
                new Vector2(0.56f * R, 0.05f * H),
                new Vector2(0.62f * R, 0.1f * H),
                new Vector2(0.86f * R, 0.25f * H),
                new Vector2(0.99f * R, 0.42f * H),
                new Vector2(0.95f * R, 0.56f * H),
                new Vector2(0.76f * R, 0.7f * H),
                new Vector2(0.48f * R, 0.82f * H),
                new Vector2(0.42f * R, 0.9f * H),
                new Vector2(0.5f * R, 0.97f * H),
                new Vector2(0.56f * R, H),
                new Vector2(0.42f * R, H),
                new Vector2(0.34f * R, 0.95f * H),
                new Vector2(0f, 0.93f * H)
            };
        }

        /// <summary>Coarse outline of the vase for a convex collision hull (no lip undercut).</summary>
        public static List<Vector2> VaseHullProfile(float radius, float height)
        {
            float R = radius;
            float H = height;
            return new List<Vector2>
            {
                new Vector2(0f, 0f),
                new Vector2(0.56f * R, 0f),
                new Vector2(0.86f * R, 0.25f * H),
                new Vector2(0.99f * R, 0.42f * H),
                new Vector2(0.95f * R, 0.56f * H),
                new Vector2(0.56f * R, H),
                new Vector2(0f, H)
            };
        }

        /// <summary>Porcelain vase, base at y = 0, total height <paramref name="height"/>, with painted bands.</summary>
        public static void Vase(MeshBuilder mb, float radius, float height, Color color, Color bandColor, float uvScale)
        {
            int start = mb.VertexCount;
            Lathe(mb, VaseProfile(radius, height), 24, color, uvScale, 55f);
            // Paint decorative bands via vertex colours.
            for (int i = start; i < mb.VertexCount; i++)
            {
                float y = mb.Vertices[i].y / height;
                bool band = (y > 0.3f && y < 0.36f) || (y > 0.5f && y < 0.6f) || (y > 0.84f && y < 0.89f);
                if (band) mb.Colors[i] = bandColor;
            }
        }

        /// <summary>Glass storage jar with a screw lid; base at y = 0.</summary>
        public static List<Vector2> JarProfile(float radius, float height)
        {
            float R = radius;
            float H = height;
            return new List<Vector2>
            {
                new Vector2(0f, 0f),
                new Vector2(0.86f * R, 0f),
                new Vector2(0.96f * R, 0.04f * H),
                new Vector2(R, 0.12f * H),
                new Vector2(R, 0.7f * H),
                new Vector2(0.94f * R, 0.78f * H),
                new Vector2(0.8f * R, 0.82f * H),
                new Vector2(0.8f * R, 0.84f * H)
            };
        }

        public static List<Vector2> JarLidProfile(float radius, float height)
        {
            float R = radius;
            float H = height;
            return new List<Vector2>
            {
                new Vector2(0f, 0.84f * H),
                new Vector2(0.86f * R, 0.84f * H),
                new Vector2(0.86f * R, 0.96f * H),
                new Vector2(0.8f * R, H),
                new Vector2(0f, H)
            };
        }

        public static void Jar(MeshBuilder mb, float radius, float height, Color glass, Color lid, float uvScale)
        {
            Lathe(mb, JarProfile(radius, height), 20, glass, uvScale, 50f);
            Lathe(mb, JarLidProfile(radius, height), 20, lid, uvScale, 50f);
        }

        /// <summary>Terracotta pot with a rim; base at y = 0.</summary>
        public static void Pot(MeshBuilder mb, float radius, float height, Color color, float uvScale)
        {
            float R = radius;
            float H = height;
            var profile = new List<Vector2>
            {
                new Vector2(0f, 0f),
                new Vector2(0.62f * R, 0f),
                new Vector2(0.7f * R, 0.04f * H),
                new Vector2(0.9f * R, 0.55f * H),
                new Vector2(0.92f * R, 0.78f * H),
                new Vector2(R, 0.8f * H),
                new Vector2(R, H),
                new Vector2(0.86f * R, H),
                new Vector2(0.84f * R, 0.92f * H),
                new Vector2(0f, 0.9f * H)
            };
            Lathe(mb, profile, 22, color, uvScale, 50f);
        }

        /// <summary>Spur gear in the XY plane (axis = local Z).</summary>
        public static void Gear(MeshBuilder mb, float outerRadius, float rootRadius, int teeth, float thickness, Color color, Color hubColor, float uvScale)
        {
            teeth = Mathf.Clamp(teeth, 4, 48);
            var outline = new List<Vector2>(teeth * 4);
            float step = Mathf.PI * 2f / teeth;
            for (int t = 0; t < teeth; t++)
            {
                float a0 = t * step;
                outline.Add(Polar(rootRadius, a0));
                outline.Add(Polar(outerRadius, a0 + step * 0.18f));
                outline.Add(Polar(outerRadius, a0 + step * 0.45f));
                outline.Add(Polar(rootRadius, a0 + step * 0.63f));
            }

            float hz = thickness * 0.5f;
            // Caps (outline is star-shaped about the centre, so a fan is valid).
            for (int side = -1; side <= 1; side += 2)
            {
                var normal = new Vector3(0f, 0f, side);
                int center = mb.AddVertex(new Vector3(0f, 0f, side * hz), normal, new Vector2(0.5f, 0.5f), hubColor);
                int first = mb.VertexCount;
                for (int i = 0; i < outline.Count; i++)
                {
                    Vector2 p = outline[i];
                    float shade = Mathf.Lerp(1f, 0.9f, p.magnitude / outerRadius);
                    mb.AddVertex(new Vector3(p.x, p.y, side * hz), normal, p * uvScale, ColorUtil.Multiply(color, shade));
                }

                for (int i = 0; i < outline.Count; i++)
                {
                    int a = first + i;
                    int b = first + (i + 1) % outline.Count;
                    mb.AddTriangleFacing(center, a, b, normal);
                }
            }

            // Side walls with flat normals per outline segment.
            for (int i = 0; i < outline.Count; i++)
            {
                Vector2 p0 = outline[i];
                Vector2 p1 = outline[(i + 1) % outline.Count];
                Vector2 edge = p1 - p0;
                Vector3 normal = new Vector3(edge.y, -edge.x, 0f).normalized;
                Vector2 mid = (p0 + p1) * 0.5f;
                if (Vector2.Dot(new Vector2(normal.x, normal.y), mid) < 0f) normal = -normal;
                Color side = ColorUtil.Multiply(color, 0.82f);
                int a = mb.AddVertex(new Vector3(p0.x, p0.y, -hz), normal, new Vector2(i * 0.1f, 0f), side);
                int b = mb.AddVertex(new Vector3(p1.x, p1.y, -hz), normal, new Vector2(i * 0.1f + 0.1f, 0f), side);
                int c = mb.AddVertex(new Vector3(p1.x, p1.y, hz), normal, new Vector2(i * 0.1f + 0.1f, 1f), side);
                int d = mb.AddVertex(new Vector3(p0.x, p0.y, hz), normal, new Vector2(i * 0.1f, 1f), side);
                mb.AddQuadFacing(a, b, c, d, normal);
            }
        }

        /// <summary>Coil spring along +Y from 0 to <paramref name="height"/>.</summary>
        public static void Helix(MeshBuilder mb, float coilRadius, float wireRadius, float turns, float height, Color color)
        {
            int steps = Mathf.Max(12, Mathf.RoundToInt(turns * 24f));
            const int sides = 6;
            int start = mb.VertexCount;
            for (int s = 0; s <= steps; s++)
            {
                float t = s / (float)steps;
                float angle = t * turns * Mathf.PI * 2f;
                var center = new Vector3(Mathf.Cos(angle) * coilRadius, t * height, Mathf.Sin(angle) * coilRadius);
                var tangent = new Vector3(-Mathf.Sin(angle) * coilRadius * turns * Mathf.PI * 2f, height, Mathf.Cos(angle) * coilRadius * turns * Mathf.PI * 2f).normalized;
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 binormal = Vector3.Cross(tangent, radial).normalized;
                for (int k = 0; k <= sides; k++)
                {
                    float a = k / (float)sides * Mathf.PI * 2f;
                    Vector3 n = radial * Mathf.Cos(a) + binormal * Mathf.Sin(a);
                    mb.AddVertex(center + n * wireRadius, n, new Vector2(k / (float)sides, t), color);
                }
            }

            int stride = sides + 1;
            for (int s = 0; s < steps; s++)
            {
                for (int k = 0; k < sides; k++)
                {
                    int a = start + s * stride + k;
                    int b = a + 1;
                    int c = a + stride + 1;
                    int d = a + stride;
                    Vector3 outward = mb.Normals[a] + mb.Normals[b] + mb.Normals[c] + mb.Normals[d];
                    mb.AddQuadFacing(a, b, c, d, outward);
                }
            }
        }

        public static void Polyhedron(MeshBuilder mb, ConvexPolyhedron solid, Color color, float uvScale)
        {
            solid.AppendTo(mb, Vector3.zero, color, color, uvScale);
        }

        private static Vector2 Polar(float radius, float angle)
        {
            return new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);
        }
    }
}
