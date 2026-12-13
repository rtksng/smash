using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DominoSmash.Physics
{
    /// <summary>
    /// Accumulates vertex data for procedural meshes. Unity treats triangle (a, b, c) as front-facing
    /// on the side that cross(b - a, c - a) points to; <see cref="AddTriangleFacing"/> enforces that.
    /// </summary>
    public sealed class MeshBuilder
    {
        public readonly List<Vector3> Vertices = new List<Vector3>(256);
        public readonly List<Vector3> Normals = new List<Vector3>(256);
        public readonly List<Vector2> UVs = new List<Vector2>(256);
        public readonly List<Color32> Colors = new List<Color32>(256);
        public readonly List<int> Triangles = new List<int>(512);

        public int VertexCount => Vertices.Count;

        public void Clear()
        {
            Vertices.Clear();
            Normals.Clear();
            UVs.Clear();
            Colors.Clear();
            Triangles.Clear();
        }

        public int AddVertex(Vector3 position, Vector3 normal, Vector2 uv, Color32 color)
        {
            Vertices.Add(position);
            Normals.Add(normal);
            UVs.Add(uv);
            Colors.Add(color);
            return Vertices.Count - 1;
        }

        public void AddTriangle(int a, int b, int c)
        {
            Triangles.Add(a);
            Triangles.Add(b);
            Triangles.Add(c);
        }

        /// <summary>Adds the triangle, flipping it if needed so it faces <paramref name="outward"/>.</summary>
        public void AddTriangleFacing(int a, int b, int c, Vector3 outward)
        {
            Vector3 pa = Vertices[a];
            Vector3 cross = Vector3.Cross(Vertices[b] - pa, Vertices[c] - pa);
            if (Vector3.Dot(cross, outward) >= 0f)
            {
                AddTriangle(a, b, c);
            }
            else
            {
                AddTriangle(a, c, b);
            }
        }

        public void AddQuadFacing(int a, int b, int c, int d, Vector3 outward)
        {
            AddTriangleFacing(a, b, c, outward);
            AddTriangleFacing(a, c, d, outward);
        }

        public void Append(MeshBuilder other, Matrix4x4 transform)
        {
            int offset = Vertices.Count;
            Matrix4x4 normalMatrix = transform.inverse.transpose;
            for (int i = 0; i < other.Vertices.Count; i++)
            {
                Vertices.Add(transform.MultiplyPoint3x4(other.Vertices[i]));
                Normals.Add(normalMatrix.MultiplyVector(other.Normals[i]).normalized);
                UVs.Add(other.UVs[i]);
                Colors.Add(other.Colors[i]);
            }

            for (int i = 0; i < other.Triangles.Count; i++) Triangles.Add(other.Triangles[i] + offset);
        }

        public Mesh ToMesh(string name, bool keepReadable = true)
        {
            var mesh = new Mesh { name = name };
            if (Vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(Vertices);
            mesh.SetNormals(Normals);
            mesh.SetUVs(0, UVs);
            mesh.SetColors(Colors);
            mesh.SetTriangles(Triangles, 0, true);
            mesh.RecalculateBounds();
            if (!keepReadable) mesh.UploadMeshData(true);
            return mesh;
        }
    }

    public static class ColorUtil
    {
        public static Color32 ToColor32(Color c)
        {
            return (Color32)c;
        }

        public static Color Multiply(Color a, float f)
        {
            return new Color(a.r * f, a.g * f, a.b * f, a.a);
        }

        public static Color FromHex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
        }

        /// <summary>Hue/brightness jitter for natural variation between otherwise identical props.</summary>
        public static Color Variant(Color baseColor, int variant, float hueJitter = 0.025f, float valueJitter = 0.07f)
        {
            if (variant == 0) return baseColor;
            Color.RGBToHSV(baseColor, out float h, out float s, out float v);
            float t = Mathf.Sin(variant * 12.9898f) * 43758.5453f;
            t -= Mathf.Floor(t);
            float u = Mathf.Sin(variant * 78.233f) * 12345.6789f;
            u -= Mathf.Floor(u);
            h = Mathf.Repeat(h + (t - 0.5f) * 2f * hueJitter, 1f);
            v = Mathf.Clamp01(v * (1f + (u - 0.5f) * 2f * valueJitter));
            Color result = Color.HSVToRGB(h, s, v);
            result.a = baseColor.a;
            return result;
        }
    }
}
