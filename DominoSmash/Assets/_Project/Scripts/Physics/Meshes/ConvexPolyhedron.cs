using System;
using System.Collections.Generic;
using UnityEngine;

namespace DominoSmash.Physics
{
    /// <summary>
    /// Convex solid stored as planar convex polygon faces. Supports exact plane splitting, which is the
    /// basis for pre-fractured debris: slicing a convex solid by a plane always yields two convex solids,
    /// so every fragment can use a cheap convex collider.
    /// </summary>
    public sealed class ConvexPolyhedron
    {
        public struct Face
        {
            public Vector3[] Points;
            public Vector3 Normal;
            /// <summary>True for faces created by a fracture cut (rendered with the material's inner colour).</summary>
            public bool Interior;
        }

        private const float Epsilon = 1e-5f;
        public readonly List<Face> Faces = new List<Face>();

        public static ConvexPolyhedron Box(Vector3 halfExtents)
        {
            return ChamferBox(halfExtents, 0f);
        }

        /// <summary>Box with flat 45° chamfers on every edge and corner (still convex).</summary>
        public static ConvexPolyhedron ChamferBox(Vector3 e, float chamfer)
        {
            var poly = new ConvexPolyhedron();
            float c = Mathf.Clamp(chamfer, 0f, Mathf.Min(e.x, Mathf.Min(e.y, e.z)) * 0.45f);
            Vector3 i = e - new Vector3(c, c, c);
            if (c <= 0f)
            {
                poly.AddFace(new Vector3(1, 0, 0), new[] { V(e.x, -e.y, -e.z), V(e.x, e.y, -e.z), V(e.x, e.y, e.z), V(e.x, -e.y, e.z) });
                poly.AddFace(new Vector3(-1, 0, 0), new[] { V(-e.x, -e.y, -e.z), V(-e.x, -e.y, e.z), V(-e.x, e.y, e.z), V(-e.x, e.y, -e.z) });
                poly.AddFace(new Vector3(0, 1, 0), new[] { V(-e.x, e.y, -e.z), V(-e.x, e.y, e.z), V(e.x, e.y, e.z), V(e.x, e.y, -e.z) });
                poly.AddFace(new Vector3(0, -1, 0), new[] { V(-e.x, -e.y, -e.z), V(e.x, -e.y, -e.z), V(e.x, -e.y, e.z), V(-e.x, -e.y, e.z) });
                poly.AddFace(new Vector3(0, 0, 1), new[] { V(-e.x, -e.y, e.z), V(e.x, -e.y, e.z), V(e.x, e.y, e.z), V(-e.x, e.y, e.z) });
                poly.AddFace(new Vector3(0, 0, -1), new[] { V(-e.x, -e.y, -e.z), V(-e.x, e.y, -e.z), V(e.x, e.y, -e.z), V(e.x, -e.y, -e.z) });
                return poly;
            }

            // Six main faces.
            poly.AddFace(new Vector3(1, 0, 0), new[] { V(e.x, -i.y, -i.z), V(e.x, i.y, -i.z), V(e.x, i.y, i.z), V(e.x, -i.y, i.z) });
            poly.AddFace(new Vector3(-1, 0, 0), new[] { V(-e.x, -i.y, -i.z), V(-e.x, -i.y, i.z), V(-e.x, i.y, i.z), V(-e.x, i.y, -i.z) });
            poly.AddFace(new Vector3(0, 1, 0), new[] { V(-i.x, e.y, -i.z), V(-i.x, e.y, i.z), V(i.x, e.y, i.z), V(i.x, e.y, -i.z) });
            poly.AddFace(new Vector3(0, -1, 0), new[] { V(-i.x, -e.y, -i.z), V(i.x, -e.y, -i.z), V(i.x, -e.y, i.z), V(-i.x, -e.y, i.z) });
            poly.AddFace(new Vector3(0, 0, 1), new[] { V(-i.x, -i.y, e.z), V(i.x, -i.y, e.z), V(i.x, i.y, e.z), V(-i.x, i.y, e.z) });
            poly.AddFace(new Vector3(0, 0, -1), new[] { V(-i.x, -i.y, -e.z), V(-i.x, i.y, -e.z), V(i.x, i.y, -e.z), V(i.x, -i.y, -e.z) });

            // Twelve edge chamfers.
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    // Edges parallel to Z.
                    poly.AddFace(new Vector3(sx, sy, 0).normalized, new[]
                    {
                        V(sx * e.x, sy * i.y, -i.z), V(sx * e.x, sy * i.y, i.z), V(sx * i.x, sy * e.y, i.z), V(sx * i.x, sy * e.y, -i.z)
                    });
                }

                for (int sz = -1; sz <= 1; sz += 2)
                {
                    // Edges parallel to Y.
                    poly.AddFace(new Vector3(sx, 0, sz).normalized, new[]
                    {
                        V(sx * e.x, -i.y, sz * i.z), V(sx * e.x, i.y, sz * i.z), V(sx * i.x, i.y, sz * e.z), V(sx * i.x, -i.y, sz * e.z)
                    });
                }
            }

            for (int sy = -1; sy <= 1; sy += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    // Edges parallel to X.
                    poly.AddFace(new Vector3(0, sy, sz).normalized, new[]
                    {
                        V(-i.x, sy * e.y, sz * i.z), V(i.x, sy * e.y, sz * i.z), V(i.x, sy * i.y, sz * e.z), V(-i.x, sy * i.y, sz * e.z)
                    });
                }
            }

            // Eight corner triangles.
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        poly.AddFace(new Vector3(sx, sy, sz).normalized, new[]
                        {
                            V(sx * e.x, sy * i.y, sz * i.z), V(sx * i.x, sy * e.y, sz * i.z), V(sx * i.x, sy * i.y, sz * e.z)
                        });
                    }
                }
            }

            return poly;
        }

        /// <summary>Regular n-sided prism along Y (approximates cylinders, jars and vases for fracture).</summary>
        public static ConvexPolyhedron Prism(int sides, float radius, float halfHeight)
        {
            sides = Mathf.Clamp(sides, 3, 32);
            var poly = new ConvexPolyhedron();
            var top = new Vector3[sides];
            var bottom = new Vector3[sides];
            for (int s = 0; s < sides; s++)
            {
                float a = s * Mathf.PI * 2f / sides;
                var p = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                top[s] = p + Vector3.up * halfHeight;
                bottom[s] = p - Vector3.up * halfHeight;
            }

            poly.AddFace(Vector3.up, top);
            poly.AddFace(Vector3.down, bottom);
            for (int s = 0; s < sides; s++)
            {
                int n = (s + 1) % sides;
                Vector3 mid = (top[s] + top[n]) * 0.5f;
                poly.AddFace(new Vector3(mid.x, 0f, mid.z).normalized, new[] { bottom[s], bottom[n], top[n], top[s] });
            }

            return poly;
        }

        /// <summary>Faceted gem: pointed top and bottom around a hexagonal girdle.</summary>
        public static ConvexPolyhedron Gem(int sides, float radius, float crownHeight, float girdleHalfHeight, float pavilionHeight)
        {
            sides = Mathf.Clamp(sides, 3, 16);
            var poly = new ConvexPolyhedron();
            var upper = new Vector3[sides];
            var lower = new Vector3[sides];
            var apex = new Vector3(0f, girdleHalfHeight + crownHeight, 0f);
            var tip = new Vector3(0f, -girdleHalfHeight - pavilionHeight, 0f);
            for (int s = 0; s < sides; s++)
            {
                float a = (s + 0.5f) * Mathf.PI * 2f / sides;
                var p = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                upper[s] = p + Vector3.up * girdleHalfHeight;
                lower[s] = p - Vector3.up * girdleHalfHeight;
            }

            for (int s = 0; s < sides; s++)
            {
                int n = (s + 1) % sides;
                poly.AddFaceAuto(new[] { upper[s], upper[n], apex });
                poly.AddFaceAuto(new[] { lower[s], tip, lower[n] });
                if (girdleHalfHeight > 0.0001f) poly.AddFaceAuto(new[] { lower[s], lower[n], upper[n], upper[s] });
            }

            return poly;
        }

        /// <summary>
        /// Crystal shard with a flat base (so it stands stably), a slightly tapered faceted body and a pointed crown.
        /// Origin is at the centre of the bounding box.
        /// </summary>
        public static ConvexPolyhedron CrystalPoint(int sides, float radius, float bodyHeight, float crownHeight)
        {
            sides = Mathf.Clamp(sides, 3, 16);
            var poly = new ConvexPolyhedron();
            float total = bodyHeight + crownHeight;
            float y0 = -total * 0.5f;
            float y1 = y0 + bodyHeight;
            var apex = new Vector3(0f, total * 0.5f, 0f);
            var bottom = new Vector3[sides];
            var top = new Vector3[sides];
            for (int s = 0; s < sides; s++)
            {
                float a = (s + 0.5f) * Mathf.PI * 2f / sides;
                var p = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                bottom[s] = new Vector3(p.x, y0, p.z);
                top[s] = new Vector3(p.x * 0.84f, y1, p.z * 0.84f);
            }

            poly.AddFace(Vector3.down, bottom);
            for (int s = 0; s < sides; s++)
            {
                int n = (s + 1) % sides;
                poly.AddFaceAuto(new[] { bottom[s], bottom[n], top[n], top[s] });
                poly.AddFaceAuto(new[] { top[s], top[n], apex });
            }

            return poly;
        }

        /// <summary>Triangular prism ramp: rises along +Z from height 0 to full height, width along X.</summary>
        public static ConvexPolyhedron Wedge(Vector3 size)
        {
            float hx = size.x * 0.5f;
            float hz = size.z * 0.5f;
            float h = size.y;
            var poly = new ConvexPolyhedron();
            // Local origin is at the centre of the bounding box.
            float y0 = -h * 0.5f;
            float y1 = h * 0.5f;
            Vector3 a0 = V(-hx, y0, -hz), b0 = V(hx, y0, -hz), c0 = V(-hx, y0, hz), d0 = V(hx, y0, hz);
            Vector3 c1 = V(-hx, y1, hz), d1 = V(hx, y1, hz);
            poly.AddFaceAuto(new[] { a0, b0, d0, c0 });
            poly.AddFaceAuto(new[] { c0, d0, d1, c1 });
            poly.AddFaceAuto(new[] { a0, c1, d1, b0 });
            poly.AddFaceAuto(new[] { a0, c0, c1 });
            poly.AddFaceAuto(new[] { b0, d1, d0 });
            return poly;
        }

        public void AddFace(Vector3 normal, Vector3[] points, bool interior = false)
        {
            Faces.Add(new Face { Points = points, Normal = normal.normalized, Interior = interior });
        }

        /// <summary>Adds a face whose outward normal is derived from the winding, then corrected to point away from the solid's centre at finalisation.</summary>
        private void AddFaceAuto(Vector3[] points)
        {
            Vector3 n = Vector3.Cross(points[1] - points[0], points[2] - points[0]).normalized;
            Faces.Add(new Face { Points = points, Normal = n, Interior = false });
            FixNormals();
        }

        public void FixNormals()
        {
            Vector3 center = VertexCentroid();
            for (int f = 0; f < Faces.Count; f++)
            {
                Face face = Faces[f];
                Vector3 fc = PolygonCenter(face.Points);
                if (Vector3.Dot(face.Normal, fc - center) < 0f)
                {
                    face.Normal = -face.Normal;
                    Faces[f] = face;
                }
            }
        }

        public Vector3 VertexCentroid()
        {
            Vector3 sum = Vector3.zero;
            int count = 0;
            for (int f = 0; f < Faces.Count; f++)
            {
                Vector3[] pts = Faces[f].Points;
                for (int p = 0; p < pts.Length; p++)
                {
                    sum += pts[p];
                    count++;
                }
            }

            return count > 0 ? sum / count : Vector3.zero;
        }

        public float Volume()
        {
            Volume(out float volume, out _);
            return volume;
        }

        public Vector3 Centroid()
        {
            Volume(out _, out Vector3 centroid);
            return centroid;
        }

        public void Volume(out float volume, out Vector3 centroid)
        {
            Vector3 origin = VertexCentroid();
            volume = 0f;
            Vector3 weighted = Vector3.zero;
            for (int f = 0; f < Faces.Count; f++)
            {
                Vector3[] pts = Faces[f].Points;
                for (int t = 1; t + 1 < pts.Length; t++)
                {
                    Vector3 a = pts[0] - origin;
                    Vector3 b = pts[t] - origin;
                    Vector3 c = pts[t + 1] - origin;
                    float v = Mathf.Abs(Vector3.Dot(a, Vector3.Cross(b, c))) / 6f;
                    volume += v;
                    // Tetrahedron centroid = (origin + p0 + pt + pt1) / 4.
                    weighted += v * (origin + (a + b + c) * 0.25f);
                }
            }

            centroid = volume > 1e-9f ? weighted / volume : origin;
        }

        public Bounds GetBounds()
        {
            bool first = true;
            var bounds = new Bounds();
            for (int f = 0; f < Faces.Count; f++)
            {
                Vector3[] pts = Faces[f].Points;
                for (int p = 0; p < pts.Length; p++)
                {
                    if (first)
                    {
                        bounds = new Bounds(pts[p], Vector3.zero);
                        first = false;
                    }
                    else
                    {
                        bounds.Encapsulate(pts[p]);
                    }
                }
            }

            return bounds;
        }

        /// <summary>
        /// Splits the solid by <paramref name="plane"/>. Returns false when the plane misses the solid
        /// or one side would be degenerate.
        /// </summary>
        public bool Split(Plane plane, out ConvexPolyhedron front, out ConvexPolyhedron back)
        {
            front = new ConvexPolyhedron();
            back = new ConvexPolyhedron();
            var capPoints = new List<Vector3>();
            var frontPoly = new List<Vector3>(8);
            var backPoly = new List<Vector3>(8);

            for (int f = 0; f < Faces.Count; f++)
            {
                Face face = Faces[f];
                Vector3[] pts = face.Points;
                frontPoly.Clear();
                backPoly.Clear();
                for (int i = 0; i < pts.Length; i++)
                {
                    Vector3 a = pts[i];
                    Vector3 b = pts[(i + 1) % pts.Length];
                    float da = Snap(plane.GetDistanceToPoint(a));
                    float db = Snap(plane.GetDistanceToPoint(b));
                    if (da >= 0f) frontPoly.Add(a);
                    if (da <= 0f) backPoly.Add(a);
                    if (da == 0f) capPoints.Add(a);
                    if ((da > 0f && db < 0f) || (da < 0f && db > 0f))
                    {
                        float t = da / (da - db);
                        Vector3 x = a + (b - a) * t;
                        frontPoly.Add(x);
                        backPoly.Add(x);
                        capPoints.Add(x);
                    }
                }

                AddIfValid(front, frontPoly, face.Normal, face.Interior);
                AddIfValid(back, backPoly, face.Normal, face.Interior);
            }

            List<Vector3> cap = BuildCap(capPoints, plane.normal);
            if (cap == null || front.Faces.Count < 3 || back.Faces.Count < 3) return false;

            front.Faces.Add(new Face { Points = cap.ToArray(), Normal = -plane.normal, Interior = true });
            cap.Reverse();
            back.Faces.Add(new Face { Points = cap.ToArray(), Normal = plane.normal, Interior = true });
            return front.Faces.Count >= 4 && back.Faces.Count >= 4;
        }

        private static float Snap(float distance)
        {
            return Mathf.Abs(distance) < Epsilon ? 0f : distance;
        }

        private static void AddIfValid(ConvexPolyhedron target, List<Vector3> polygon, Vector3 normal, bool interior)
        {
            List<Vector3> cleaned = Dedupe(polygon);
            if (cleaned.Count < 3) return;
            if (PolygonArea(cleaned) < 1e-7f) return;
            target.Faces.Add(new Face { Points = cleaned.ToArray(), Normal = normal, Interior = interior });
        }

        private static List<Vector3> Dedupe(List<Vector3> polygon)
        {
            var result = new List<Vector3>(polygon.Count);
            for (int i = 0; i < polygon.Count; i++)
            {
                Vector3 p = polygon[i];
                bool duplicate = false;
                for (int j = 0; j < result.Count; j++)
                {
                    if ((result[j] - p).sqrMagnitude < 1e-9f)
                    {
                        duplicate = true;
                        break;
                    }
                }

                if (!duplicate) result.Add(p);
            }

            return result;
        }

        private static List<Vector3> BuildCap(List<Vector3> points, Vector3 normal)
        {
            List<Vector3> unique = Dedupe(points);
            if (unique.Count < 3) return null;
            Vector3 center = Vector3.zero;
            for (int i = 0; i < unique.Count; i++) center += unique[i];
            center /= unique.Count;
            Vector3 u = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 v = Vector3.Cross(normal, u);
            unique.Sort((a, b) =>
            {
                Vector3 da = a - center;
                Vector3 db = b - center;
                float aa = Mathf.Atan2(Vector3.Dot(da, v), Vector3.Dot(da, u));
                float ab = Mathf.Atan2(Vector3.Dot(db, v), Vector3.Dot(db, u));
                return aa.CompareTo(ab);
            });
            if (PolygonArea(unique) < 1e-7f) return null;
            return unique;
        }

        private static float PolygonArea(List<Vector3> polygon)
        {
            Vector3 sum = Vector3.zero;
            for (int i = 1; i + 1 < polygon.Count; i++)
            {
                sum += Vector3.Cross(polygon[i] - polygon[0], polygon[i + 1] - polygon[0]);
            }

            return sum.magnitude * 0.5f;
        }

        public static Vector3 PolygonCenter(Vector3[] points)
        {
            Vector3 sum = Vector3.zero;
            for (int i = 0; i < points.Length; i++) sum += points[i];
            return sum / Mathf.Max(1, points.Length);
        }

        /// <summary>
        /// Builds a flat-shaded render mesh with vertices relative to <paramref name="pivot"/>.
        /// Faces are optionally shrunk toward the pivot so freshly spawned fragments do not interpenetrate.
        /// </summary>
        public void AppendTo(MeshBuilder builder, Vector3 pivot, Color outer, Color inner, float uvScale, float shrink = 1f)
        {
            Vector3 solidCenter = VertexCentroid();
            for (int f = 0; f < Faces.Count; f++)
            {
                Face face = Faces[f];
                Vector3 normal = face.Normal;
                Vector3 faceCenter = PolygonCenter(face.Points);
                if (Vector3.Dot(normal, faceCenter - solidCenter) < 0f) normal = -normal;
                Color32 color = face.Interior ? (Color32)inner : (Color32)outer;
                int start = builder.VertexCount;
                for (int p = 0; p < face.Points.Length; p++)
                {
                    Vector3 local = (face.Points[p] - pivot) * shrink;
                    builder.AddVertex(local, normal, ProjectUv(face.Points[p], normal, uvScale), color);
                }

                for (int t = 1; t + 1 < face.Points.Length; t++)
                {
                    builder.AddTriangleFacing(start, start + t, start + t + 1, normal);
                }
            }
        }

        public static Vector2 ProjectUv(Vector3 p, Vector3 normal, float scale)
        {
            float ax = Mathf.Abs(normal.x);
            float ay = Mathf.Abs(normal.y);
            float az = Mathf.Abs(normal.z);
            if (ax >= ay && ax >= az) return new Vector2(p.z, p.y) * scale;
            if (ay >= ax && ay >= az) return new Vector2(p.x, p.z) * scale;
            return new Vector2(p.x, p.y) * scale;
        }

        public int TriangleCount()
        {
            int count = 0;
            for (int f = 0; f < Faces.Count; f++) count += Faces[f].Points.Length - 2;
            return count;
        }

        private static Vector3 V(float x, float y, float z)
        {
            return new Vector3(x, y, z);
        }
    }
}
