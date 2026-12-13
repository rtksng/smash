using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;

namespace DominoSmash.EditorTools
{
    /// <summary>
    /// The UI's font assets and art import rules.
    /// Fonts: SDF font assets (outlines and shadows stay sharp at any size) built from the open-licence TTFs in
    /// UI/Fonts. Each is dynamic, so a character outside the pre-rendered set still appears, and the pre-rendered set
    /// (every character the game's text uses) is stored in the asset, so builds start with it.
    /// Art: the generated sprites in Resources/UI/Art are imported uncompressed in the editor and as ASTC 4x4 on
    /// phones, without mipmaps and clamped, so 9-slice edges stay crisp.
    /// </summary>
    public static class UiAssets
    {
        public const string FontsDir = AssetGenerator.UiDir + "/Fonts";
        public const string ArtDir = AssetGenerator.Root + "/Resources/UI/Art";

        private const int SamplingPointSize = 90;
        private const int AtlasPadding = 10;
        private const int AtlasSize = 1024;

        /// <summary>Printable ASCII plus the typographic marks the game's text and level content use.</summary>
        public static readonly string Characters = BuildCharacterSet();

        private static readonly (string Font, string Asset)[] Fonts =
        {
            ("LilitaOne-Regular.ttf", "LilitaOne-SDF.asset"),
            ("Fredoka-SemiBold.ttf", "Fredoka-SemiBold-SDF.asset"),
            ("Fredoka-Bold.ttf", "Fredoka-Bold-SDF.asset")
        };

        private static string BuildCharacterSet()
        {
            var set = new System.Text.StringBuilder();
            for (char c = ' '; c <= '~'; c++) set.Append(c);
            set.Append("©·•…–—‘’“”°±×");
            return set.ToString();
        }

        [MenuItem("Domino Smash/Setup/3. Build UI Fonts", priority = 3)]
        public static void BuildFonts()
        {
            foreach ((string fontFile, string assetFile) in Fonts)
            {
                string fontPath = FontsDir + "/" + fontFile;
                var font = AssetDatabase.LoadAssetAtPath<Font>(fontPath);
                if (font == null)
                {
                    Debug.LogError("[Setup] Missing font " + fontPath);
                    continue;
                }

                BuildFont(font, FontsDir + "/" + assetFile);
            }

            AssetDatabase.SaveAssets();
            // The style sheet resolves its font references when it is imported.
            AssetDatabase.ImportAsset(AssetGenerator.UiDir + "/DominoSmash.uss", ImportAssetOptions.ForceUpdate);
        }

        /// <summary>
        /// Builds the font asset in a scratch folder, then copies it over the existing file, so the asset keeps its
        /// GUID and everything that points at it keeps working.
        /// </summary>
        public static FontAsset BuildFont(Font font, string assetPath)
        {
            string name = Path.GetFileNameWithoutExtension(assetPath);
            const string scratchName = "FontsBuild";
            string scratchDir = AssetGenerator.UiDir + "/" + scratchName;
            string scratchPath = scratchDir + "/" + Path.GetFileName(assetPath);
            AssetDatabase.DeleteAsset(scratchDir);
            AssetDatabase.CreateFolder(AssetGenerator.UiDir, scratchName);
            try
            {
                FontAsset asset = FontAsset.CreateFontAsset(font, SamplingPointSize, AtlasPadding, GlyphRenderMode.SDFAA,
                    AtlasSize, AtlasSize, AtlasPopulationMode.Dynamic, true);
                if (asset == null)
                {
                    Debug.LogError("[Setup] Could not create a font asset from " + font.name);
                    return null;
                }

                asset.name = name;
                asset.dynamicDataPersistence = DynamicDataPersistence.Persistent;
                KeepGlyphsInBuilds(asset);
                AssetDatabase.CreateAsset(asset, scratchPath);
                Persist(asset);
                if (!asset.TryAddCharacters(Characters, out string missing)) Debug.Log("[Setup] " + name + " has no glyph for: " + Describe(missing));
                Persist(asset);
                EditorUtility.SetDirty(asset);
                AssetDatabase.SaveAssets();
                Debug.Log("[Setup] " + assetPath + ": " + Characters.Length + " characters requested, " + asset.atlasTextureCount + " atlas(es)");

                if (File.Exists(assetPath)) File.Copy(scratchPath, assetPath, true);
                else AssetDatabase.MoveAsset(scratchPath, assetPath);
            }
            finally
            {
                AssetDatabase.DeleteAsset(scratchDir);
            }

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<FontAsset>(assetPath);
        }

        /// <summary>
        /// Ships the pre-rendered glyphs, so the first screen does not rasterise its text on the device. Characters
        /// outside the set are still added at run time from the font file. (The setting has no public API.)
        /// </summary>
        private static void KeepGlyphsInBuilds(FontAsset asset)
        {
            var serialized = new SerializedObject(asset);
            SerializedProperty clear = serialized.FindProperty("m_ClearDynamicDataOnBuild");
            if (clear == null)
            {
                Debug.LogWarning("[Setup] " + asset.name + ": no m_ClearDynamicDataOnBuild field; glyphs will be rendered at run time");
                return;
            }

            clear.boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Atlas textures and the material live inside the font asset file.</summary>
        private static void Persist(FontAsset asset)
        {
            Texture2D[] atlases = asset.atlasTextures;
            for (int i = 0; i < atlases.Length; i++)
            {
                Texture2D atlas = atlases[i];
                if (atlas == null) continue;
                atlas.name = asset.name + " Atlas" + (i == 0 ? "" : " " + i);
                if (!AssetDatabase.Contains(atlas)) AssetDatabase.AddObjectToAsset(atlas, asset);
                EditorUtility.SetDirty(atlas);
            }

            Material material = asset.material;
            if (material != null)
            {
                material.name = asset.name + " Material";
                if (!AssetDatabase.Contains(material)) AssetDatabase.AddObjectToAsset(material, asset);
                EditorUtility.SetDirty(material);
            }
        }

        private static string Describe(string missing)
        {
            var parts = new List<string>();
            foreach (char c in missing) parts.Add("U+" + ((int)c).ToString("X4"));
            return string.Join(" ", parts);
        }
    }

    /// <summary>Import rules for the generated UI art (see <see cref="UiAssets"/>).</summary>
    public sealed class UiArtImporter : AssetPostprocessor
    {
        private const int MaxSize = 2048;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(UiAssets.ArtDir + "/")) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.isReadable = false;
            importer.maxTextureSize = MaxSize;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            foreach (string platform in new[] { "Android", "iPhone" })
            {
                TextureImporterPlatformSettings settings = importer.GetPlatformTextureSettings(platform);
                settings.overridden = true;
                settings.maxTextureSize = MaxSize;
                settings.format = TextureImporterFormat.ASTC_4x4;
                settings.compressionQuality = (int)TextureCompressionQuality.Best;
                importer.SetPlatformTextureSettings(settings);
            }
        }
    }
}
