using System;
using System.Collections.Generic;
using System.IO;
using DominoSmash.App;
using DominoSmash.Gameplay;
using DominoSmash.Levels;
using DominoSmash.Physics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace DominoSmash.EditorTools
{
    /// <summary>
    /// Generates every asset the game references, procedurally: textures, materials, themes, synthesized audio,
    /// UI panel settings, the app config and the Boot scene. Re-running regenerates them in place.
    /// </summary>
    public static class AssetGenerator
    {
        public const string Root = "Assets/_Project";
        public const string TexturesDir = Root + "/Art/Textures";
        public const string MaterialsDir = Root + "/Art/Materials";
        public const string ShadersDir = Root + "/Art/Shaders";
        public const string AudioDir = Root + "/Audio";
        public const string DataDir = Root + "/Data";
        public const string UiDir = Root + "/UI";
        public const string ScenesDir = Root + "/Scenes";
        public const string BootScene = ScenesDir + "/Boot.unity";
        public const string ConfigPath = DataDir + "/AppConfig.asset";

        [MenuItem("Domino Smash/Setup/2. Generate Assets", priority = 2)]
        public static void GenerateAll()
        {
            try
            {
                AssetDatabase.StartAssetEditing();
                foreach (string dir in new[] { TexturesDir, MaterialsDir, AudioDir, DataDir, UiDir, ScenesDir }) Directory.CreateDirectory(dir);
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            AssetDatabase.Refresh();
            VisualLibrary visuals = GenerateVisuals();
            AudioLibrary audio = GenerateAudio();
            PanelSettings panel = GeneratePanelSettings();
            UiAssets.BuildFonts();
            var style = AssetDatabase.LoadAssetAtPath<StyleSheet>(UiDir + "/DominoSmash.uss");
            AppConfig config = LoadOrCreate<AppConfig>(ConfigPath);
            config.Visuals = visuals;
            config.Audio = audio;
            config.Panel = panel;
            config.Style = style;
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            CreateBootScene(config);
            Debug.Log("[Setup] Assets generated.");
        }

        // ------------------------------------------------------------------ visuals

        private sealed class Look
        {
            public string Texture = "soft";
            public float Detail = 0.15f;
            public float Smoothness = 0.45f;
            public float Specular = 0.35f;
            public float Rim = 0.22f;
            public float Wrap = 0.35f;
            public float Emission;
            public float Alpha = 1f;
        }

        private static readonly Dictionary<string, Look> Looks = new Dictionary<string, Look>
        {
            { MaterialIds.Wood, new Look { Texture = "wood", Detail = 0.45f, Smoothness = 0.32f, Specular = 0.22f, Rim = 0.18f } },
            { MaterialIds.Glass, new Look { Smoothness = 0.92f, Specular = 1.1f, Rim = 0.6f, Alpha = 0.55f, Wrap = 0.5f } },
            { MaterialIds.Ceramic, new Look { Detail = 0.12f, Smoothness = 0.72f, Specular = 0.6f, Rim = 0.25f } },
            { MaterialIds.Porcelain, new Look { Detail = 0.08f, Smoothness = 0.86f, Specular = 0.85f, Rim = 0.3f } },
            { MaterialIds.Stone, new Look { Texture = "stone", Detail = 0.5f, Smoothness = 0.18f, Specular = 0.1f, Rim = 0.12f } },
            { MaterialIds.Concrete, new Look { Texture = "concrete", Detail = 0.5f, Smoothness = 0.12f, Specular = 0.08f, Rim = 0.1f } },
            { MaterialIds.Metal, new Look { Texture = "metal", Detail = 0.35f, Smoothness = 0.78f, Specular = 0.9f, Rim = 0.3f, Wrap = 0.2f } },
            { MaterialIds.Crystal, new Look { Detail = 0.05f, Smoothness = 0.95f, Specular = 1.3f, Rim = 0.7f, Emission = 0.22f, Wrap = 0.5f } },
            { MaterialIds.Ice, new Look { Smoothness = 0.86f, Specular = 0.9f, Rim = 0.55f, Alpha = 0.7f, Wrap = 0.5f } },
            { MaterialIds.Rubber, new Look { Detail = 0.1f, Smoothness = 0.35f, Specular = 0.25f, Rim = 0.2f } }
        };

        public static VisualLibrary GenerateVisuals()
        {
            var textures = new Dictionary<string, Texture2D>
            {
                { "wood", ProceduralTextures.Create(TexturesDir + "/detail_wood.png", ProceduralTextures.Wood) },
                { "stone", ProceduralTextures.Create(TexturesDir + "/detail_stone.png", ProceduralTextures.Stone) },
                { "concrete", ProceduralTextures.Create(TexturesDir + "/detail_concrete.png", ProceduralTextures.Concrete) },
                { "metal", ProceduralTextures.Create(TexturesDir + "/detail_metal.png", ProceduralTextures.Metal) },
                { "soft", ProceduralTextures.Create(TexturesDir + "/detail_soft.png", ProceduralTextures.Soft) },
                { "belt", ProceduralTextures.Create(TexturesDir + "/belt.png", ProceduralTextures.Belt) }
            };

            Shader prop = RequireShader("DominoSmash/Prop");
            Shader unlit = RequireShader("DominoSmash/Unlit");
            Shader sky = RequireShader("DominoSmash/Sky");

            VisualLibrary library = LoadOrCreate<VisualLibrary>(DataDir + "/VisualLibrary.asset");
            library.PropOpaque = PropMaterial("Prop_Opaque", prop, textures["soft"], new Look(), false);
            library.PropTransparent = PropMaterial("Prop_Transparent", prop, textures["soft"], new Look { Smoothness = 0.9f, Specular = 1f, Rim = 0.5f, Alpha = 0.6f }, true);
            library.PropMaterials = new List<MaterialEntry>();
            foreach (MaterialDef def in MaterialCatalog.All)
            {
                Look look = Looks.TryGetValue(def.Id, out Look l) ? l : new Look();
                Material m = PropMaterial("Prop_" + def.Id, prop, textures[look.Texture], look, def.Transparent);
                library.PropMaterials.Add(new MaterialEntry { Id = def.Id, Material = m });
            }

            library.Arena = PropMaterial("Arena", prop, textures["soft"], new Look { Detail = 0.25f, Smoothness = 0.25f, Specular = 0.12f, Rim = 0.1f, Wrap = 0.45f }, false);
            library.Mechanism = PropMaterial("Mechanism", prop, textures["metal"], new Look { Detail = 0.2f, Smoothness = 0.62f, Specular = 0.6f, Rim = 0.22f }, false);
            library.Rope = PropMaterial("Rope", prop, textures["wood"], new Look { Detail = 0.3f, Smoothness = 0.15f, Specular = 0.05f, Rim = 0.1f }, false);
            library.Belt = PropMaterial("Belt", prop, textures["belt"], new Look { Detail = 1f, Smoothness = 0.3f, Specular = 0.15f, Rim = 0.1f }, false);
            library.Belt.SetTextureScale("_BaseMap", new Vector2(1f, 1f));

            library.Field = UnlitMaterial("Field", unlit, new Color(0.45f, 0.8f, 1f, 0.22f), BlendMode.One, BlendMode.One, false, 1.2f, true);
            library.Glow = UnlitMaterial("Glow", unlit, new Color(1.6f, 1.5f, 1.3f, 1f), BlendMode.One, BlendMode.Zero, true, 0f, true);
            library.Trail = UnlitMaterial("Trail", unlit, Color.white, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, false, 0f, false);
            library.Particle = UnlitMaterial("Particle", unlit, Color.white, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, false, 0f, false);
            library.AimLine = UnlitMaterial("AimLine", unlit, Color.white, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, false, 0f, false);
            library.AimMarker = UnlitMaterial("AimMarker", unlit, new Color(1f, 0.86f, 0.32f, 0.95f), BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, false, 0f, false);
            library.Sky = SaveMaterial("Sky", new Material(sky) { renderQueue = (int)RenderQueue.Background });
            library.Themes = Themes();
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            return library;
        }

        private static Material PropMaterial(string name, Shader shader, Texture2D detail, Look look, bool transparent)
        {
            var m = new Material(shader);
            m.SetTexture("_BaseMap", detail);
            m.SetColor("_BaseColor", new Color(1f, 1f, 1f, transparent ? look.Alpha : 1f));
            m.SetFloat("_DetailStrength", look.Detail);
            m.SetFloat("_Smoothness", look.Smoothness);
            m.SetFloat("_Specular", look.Specular);
            m.SetFloat("_Rim", look.Rim);
            m.SetFloat("_Wrap", look.Wrap);
            m.SetFloat("_Emission", look.Emission);
            m.SetFloat("_Surface", transparent ? 1f : 0f);
            m.SetFloat("_SrcBlend", (float)(transparent ? BlendMode.SrcAlpha : BlendMode.One));
            m.SetFloat("_DstBlend", (float)(transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            m.SetFloat("_ZWrite", transparent ? 0f : 1f);
            m.SetFloat("_Cull", (float)CullMode.Back);
            m.SetOverrideTag("RenderType", transparent ? "Transparent" : "Opaque");
            m.renderQueue = transparent ? (int)RenderQueue.Transparent : (int)RenderQueue.Geometry;
            m.enableInstancing = true;
            return SaveMaterial(name, m);
        }

        private static Material UnlitMaterial(string name, Shader shader, Color color, BlendMode src, BlendMode dst, bool zwrite, float fresnel, bool fog)
        {
            var m = new Material(shader);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_SrcBlend", (float)src);
            m.SetFloat("_DstBlend", (float)dst);
            m.SetFloat("_ZWrite", zwrite ? 1f : 0f);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
            m.SetFloat("_Fresnel", fresnel);
            m.SetFloat("_UseFog", fog ? 1f : 0f);
            if (fog) m.EnableKeyword("DS_FOG");
            else m.DisableKeyword("DS_FOG");
            bool opaque = dst == BlendMode.Zero;
            m.SetOverrideTag("RenderType", opaque ? "Opaque" : "Transparent");
            m.renderQueue = opaque ? (int)RenderQueue.Geometry : (int)RenderQueue.Transparent;
            m.enableInstancing = true;
            return SaveMaterial(name, m);
        }

        private static Material SaveMaterial(string name, Material material)
        {
            string path = MaterialsDir + "/" + name + ".mat";
            material.name = name;
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                existing.shader = material.shader;
                existing.CopyPropertiesFromMaterial(material);
                existing.renderQueue = material.renderQueue;
                existing.shaderKeywords = material.shaderKeywords;
                existing.SetOverrideTag("RenderType", material.GetTag("RenderType", false));
                existing.enableInstancing = material.enableInstancing;
                UnityEngine.Object.DestroyImmediate(material);
                EditorUtility.SetDirty(existing);
                return existing;
            }

            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Shader RequireShader(string name)
        {
            Shader shader = Shader.Find(name);
            if (shader == null) throw new InvalidOperationException("Shader '" + name + "' not found. Is " + ShadersDir + " imported without errors?");
            return shader;
        }

        public static List<ThemePalette> Themes()
        {
            return new List<ThemePalette>
            {
                Theme("workshop", "Toy Workshop", "#8EC5FF", "#FFE8CC", "#F7C8A0", "#E8C89A", "#B07A52", "#FF6B5B", "#9A9AB0", "#FFF4E0", 1.15f, new Vector3(48f, -35f, 0f), "#FFE8D6"),
                Theme("glacier", "Frost Peaks", "#6FB6FF", "#E6F6FF", "#CFE8F7", "#EAF6FF", "#9CC8E6", "#5BC0EB", "#A6B8D0", "#F2F8FF", 1.2f, new Vector3(55f, -20f, 0f), "#DDEFFC"),
                Theme("garden", "Clockwork Garden", "#7FD1C7", "#F2FFE6", "#C9E8B0", "#8FCB6B", "#6B8E4E", "#1FB5A8", "#93A894", "#FFF6DC", 1.1f, new Vector3(50f, -40f, 0f), "#E8F7D8"),
                Theme("canyon", "Sunset Canyon", "#FF9A76", "#FFD6A5", "#E8A27C", "#E3A36B", "#B36A45", "#FF9F45", "#B08A80", "#FFD9B0", 1.25f, new Vector3(28f, -60f, 0f), "#FFD3B0"),
                Theme("harbor", "Rope Harbor", "#5DA9E9", "#E3F2FD", "#A8D8EA", "#C9A37A", "#7A5A3E", "#3D6FD8", "#8FA3B8", "#FFF8EC", 1.1f, new Vector3(45f, -30f, 0f), "#D9ECF7"),
                Theme("factory", "Spring Factory", "#A0A7C0", "#F0E6D8", "#C7C2B8", "#B8BCC6", "#6F7685", "#FFC93C", "#9095A5", "#FFF1D6", 1.15f, new Vector3(52f, -25f, 0f), "#E6E0D6"),
                Theme("lab", "Magnet Lab", "#7B6CF6", "#E9E4FF", "#C6BEF5", "#E6E9F2", "#8E95B5", "#A78BFA", "#9C98C0", "#F4F2FF", 1.1f, new Vector3(50f, -45f, 0f), "#E4E0FA"),
                Theme("festival", "Pop Festival", "#FF7EB3", "#FFE3F1", "#FFC1DA", "#FFD7A8", "#E58A6B", "#FF4F9A", "#B49AB0", "#FFF0F5", 1.15f, new Vector3(46f, -38f, 0f), "#FFE0EE")
            };
        }

        private static ThemePalette Theme(string id, string name, string skyTop, string horizon, string skyBottom, string arenaTop, string arenaSide, string accent,
            string ambient, string light, float intensity, Vector3 lightEuler, string fog)
        {
            return new ThemePalette
            {
                Id = id,
                DisplayName = name,
                SkyTop = Hex(skyTop),
                SkyHorizon = Hex(horizon),
                SkyBottom = Hex(skyBottom),
                ArenaTop = Hex(arenaTop),
                ArenaSide = Hex(arenaSide),
                Accent = Hex(accent),
                Ambient = Hex(ambient),
                LightColor = Hex(light),
                LightIntensity = intensity,
                LightEuler = lightEuler,
                Fog = Hex(fog),
                FogStart = 45f,
                FogEnd = 120f,
                Decor = Color.white
            };
        }

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
        }

        // ------------------------------------------------------------------ audio

        public static AudioLibrary GenerateAudio()
        {
            AudioLibrary library = LoadOrCreate<AudioLibrary>(DataDir + "/AudioLibrary.asset");
            library.Wood = Impacts("wood");
            library.Glass = Impacts("glass");
            library.Ceramic = Impacts("ceramic");
            library.Stone = Impacts("stone");
            library.Metal = Impacts("metal");
            library.Crystal = Impacts("crystal");
            library.Ice = Impacts("ice");
            library.Rubber = Impacts("rubber");
            library.Shatter = new[] { Sfx("shatter_1", SoundSynth.Shatter(1)), Sfx("shatter_2", SoundSynth.Shatter(2)), Sfx("shatter_3", SoundSynth.Shatter(3)) };
            library.Cannon = Sfx("cannon", SoundSynth.Cannon());
            library.Whoosh = Sfx("whoosh", SoundSynth.Whoosh());
            library.Pop = Sfx("pop", SoundSynth.Pop());
            library.Spring = Sfx("spring", SoundSynth.Spring());
            library.Plate = Sfx("plate", SoundSynth.Plate());
            library.RopeSnap = Sfx("rope_snap", SoundSynth.RopeSnap());
            library.Creak = Sfx("creak", SoundSynth.Creak());
            library.Chime = Sfx("chime", SoundSynth.Bell(SoundSynth.Note(84), 1.2f));
            library.Star = Sfx("star", SoundSynth.Arpeggio(new[] { 88, 91, 96 }, 0.06f, 8f, 0.6f));
            library.Victory = Sfx("victory", SoundSynth.Victory());
            library.Failure = Sfx("failure", SoundSynth.Failure());
            library.Tap = Sfx("ui_tap", SoundSynth.Blip(1250f, 0.06f, 90f));
            library.Back = Sfx("ui_back", SoundSynth.Blip(820f, 0.07f, 70f));
            library.Coin = Sfx("coin", SoundSynth.Coin());
            library.Unlock = Sfx("unlock", SoundSynth.Arpeggio(new[] { 84, 88, 91, 96 }, 0.05f, 6f, 0.7f, 0.15f));
            library.Music = new[]
            {
                Music("music_menu", SoundSynth.MusicLoop(101, 96, 60, new[] { new[] { 0, 4, 7 }, new[] { -3, 0, 4 }, new[] { -7, -3, 0 }, new[] { -5, -1, 2 } })),
                Music("music_world_a", SoundSynth.MusicLoop(202, 108, 65, new[] { new[] { 0, 4, 7 }, new[] { -5, -1, 2 }, new[] { -3, 0, 4 }, new[] { -7, -3, 0 } })),
                Music("music_world_b", SoundSynth.MusicLoop(303, 112, 67, new[] { new[] { 0, 4, 7 }, new[] { -3, 0, 4 }, new[] { -7, -3, 0 }, new[] { -5, -1, 2 } }))
            };
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            return library;
        }

        private static AudioClip[] Impacts(string material)
        {
            var clips = new AudioClip[3];
            for (int i = 0; i < 3; i++) clips[i] = Sfx("impact_" + material + "_" + (i + 1), SoundSynth.Impact(material, i));
            return clips;
        }

        private static AudioClip Sfx(string name, float[] data)
        {
            return SoundSynth.Write(AudioDir + "/Sfx/" + name + ".wav", data, false);
        }

        private static AudioClip Music(string name, float[] data)
        {
            return SoundSynth.Write(AudioDir + "/Music/" + name + ".wav", data, true);
        }

        // ------------------------------------------------------------------ UI

        public static PanelSettings GeneratePanelSettings()
        {
            string themePath = UiDir + "/DominoSmashTheme.tss";
            if (!File.Exists(themePath))
            {
                File.WriteAllText(themePath, "@import url(\"unity-theme://default\");\n");
                AssetDatabase.ImportAsset(themePath);
            }

            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(themePath);
            PanelSettings panel = LoadOrCreate<PanelSettings>(UiDir + "/PanelSettings.asset");
            panel.themeStyleSheet = theme;
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1080, 1920);
            // Expand: the layout always has at least 1080 x 1920 units; taller phones get more height, tablets more width.
            panel.screenMatchMode = PanelScreenMatchMode.Expand;
            panel.sortingOrder = 0;
            panel.clearColor = false;
            EditorUtility.SetDirty(panel);
            AssetDatabase.SaveAssets();
            return panel;
        }

        // ------------------------------------------------------------------ scene

        public static void CreateBootScene(AppConfig config)
        {
            string configPath = config != null ? AssetDatabase.GetAssetPath(config) : null;
            if (string.IsNullOrEmpty(configPath)) configPath = ConfigPath;
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Opening a scene in Single mode unloads assets that only managed code still references, which turns
            // the config passed in into a dead reference (the scene was once saved with a null AppConfig that
            // way). Reload it by path so the scene stores the persistent asset.
            config = AssetDatabase.LoadAssetAtPath<AppConfig>(configPath);
            if (config == null || config.Panel == null)
            {
                throw new InvalidOperationException("AppConfig at " + configPath + " is missing or incomplete; run Domino Smash > Setup > Generate Assets.");
            }

            var app = new GameObject("App");
            var root = app.AddComponent<AppRoot>();
            var so = new SerializedObject(root);
            so.FindProperty("_config").objectReferenceValue = config;
            so.ApplyModifiedPropertiesWithoutUndo();
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;

            string lightingPath = DataDir + "/BootLighting.lighting";
            var lighting = AssetDatabase.LoadAssetAtPath<LightingSettings>(lightingPath);
            if (lighting == null)
            {
                lighting = new LightingSettings { name = "BootLighting", bakedGI = false, realtimeGI = false };
                AssetDatabase.CreateAsset(lighting, lightingPath);
            }

            Lightmapping.lightingSettings = lighting;
            EditorSceneManager.SaveScene(scene, BootScene);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(BootScene, true) };
            AssetDatabase.SaveAssets();
            string problem = BootSceneProblem();
            if (problem != null) throw new InvalidOperationException(problem);
        }

        /// <summary>
        /// Null when the Boot scene exists, is enabled in the build settings and its AppRoot references a complete
        /// AppConfig; otherwise a description of what is wrong. Used by the build gate and the EditMode tests.
        /// </summary>
        public static string BootSceneProblem()
        {
            if (!File.Exists(BootScene)) return "Missing " + BootScene;
            bool inBuild = false;
            foreach (EditorBuildSettingsScene entry in EditorBuildSettings.scenes)
            {
                if (entry.enabled && entry.path == BootScene) inBuild = true;
            }

            if (!inBuild) return BootScene + " is not enabled in the build settings";
            Scene scene = SceneManager.GetSceneByPath(BootScene);
            bool opened = false;
            if (!scene.IsValid() || !scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(BootScene, OpenSceneMode.Additive);
                opened = true;
            }

            try
            {
                foreach (GameObject go in scene.GetRootGameObjects())
                {
                    var root = go.GetComponentInChildren<AppRoot>(true);
                    if (root == null) continue;
                    AppConfig config = root.Config;
                    if (config == null) return BootScene + ": AppRoot has no AppConfig";
                    if (config.Panel == null || config.Visuals == null || config.Audio == null) return ConfigPath + " is incomplete (panel, visuals or audio missing)";
                    return null;
                }

                return BootScene + " has no AppRoot";
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }

        // ------------------------------------------------------------------ helpers

        public static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }
    }
}
