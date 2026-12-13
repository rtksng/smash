using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace DominoSmash.EditorTools
{
    /// <summary>Generates the small tileable detail textures used by the prop materials (no external art).</summary>
    public static class ProceduralTextures
    {
        public const int Size = 256;

        public static Texture2D Create(string path, Func<float, float, float> value, bool linear = false)
        {
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false, linear);
            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    byte v = (byte)Mathf.Clamp(Mathf.RoundToInt(value((float)x / Size, (float)y / Size) * 255f), 0, 255);
                    pixels[y * Size + x] = new Color32(v, v, v, 255);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = Size;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ------------------------------------------------------------------ patterns (all tile seamlessly)

        public static float Wood(float u, float v)
        {
            float warp = Fbm(u, v, 4, 3, 11) * 0.35f;
            float rings = Mathf.Sin((v * 9f + warp * 6f) * Mathf.PI * 2f) * 0.5f + 0.5f;
            float fibres = Fbm(u * 1f, v * 1f, 64, 2, 17);
            return Mathf.Lerp(0.78f, 1f, rings * 0.65f + fibres * 0.35f);
        }

        public static float Stone(float u, float v)
        {
            float n = Fbm(u, v, 6, 5, 23);
            float pits = Mathf.SmoothStep(0.62f, 0.75f, ValueNoise(u, v, 24, 31));
            return Mathf.Clamp01(Mathf.Lerp(0.72f, 1f, n) - pits * 0.12f);
        }

        public static float Concrete(float u, float v)
        {
            float n = Fbm(u, v, 16, 3, 41) * 0.5f + 0.5f;
            float speck = ValueNoise(u, v, 96, 43) > 0.86f ? 0.82f : 1f;
            return Mathf.Lerp(0.82f, 1f, n) * speck;
        }

        public static float Metal(float u, float v)
        {
            float streak = Fbm(u, v, 2, 2, 53) * 0.3f + ValueNoise(u * 1f, v, 160, 59) * 0.7f;
            return Mathf.Lerp(0.84f, 1f, streak);
        }

        public static float Soft(float u, float v)
        {
            return Mathf.Lerp(0.9f, 1f, Fbm(u, v, 8, 3, 61));
        }

        public static float Belt(float u, float v)
        {
            float stripe = Mathf.Repeat(u * 8f, 1f) < 0.18f ? 0.45f : 1f;
            return stripe * Mathf.Lerp(0.9f, 1f, ValueNoise(u, v, 32, 67));
        }

        public static float Fbm(float u, float v, int baseCells, int octaves, int seed)
        {
            float sum = 0f;
            float amplitude = 0.5f;
            float total = 0f;
            int cells = baseCells;
            for (int i = 0; i < octaves; i++)
            {
                sum += ValueNoise(u, v, cells, seed + i * 7) * amplitude;
                total += amplitude;
                amplitude *= 0.5f;
                cells *= 2;
            }

            return sum / total;
        }

        /// <summary>Periodic value noise: lattice coordinates wrap at <paramref name="cells"/>.</summary>
        public static float ValueNoise(float u, float v, int cells, int seed)
        {
            float x = u * cells;
            float y = v * cells;
            int x0 = Mathf.FloorToInt(x);
            int y0 = Mathf.FloorToInt(y);
            float fx = x - x0;
            float fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Hash(x0, y0, cells, seed);
            float b = Hash(x0 + 1, y0, cells, seed);
            float c = Hash(x0, y0 + 1, cells, seed);
            float d = Hash(x0 + 1, y0 + 1, cells, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        private static float Hash(int x, int y, int period, int seed)
        {
            x = ((x % period) + period) % period;
            y = ((y % period) + period) % period;
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 982451653);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }
    }
}
