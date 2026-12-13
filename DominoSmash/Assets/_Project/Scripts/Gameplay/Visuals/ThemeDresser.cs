using DominoSmash.Core;
using DominoSmash.Physics;
using UnityEngine;
using UnityEngine.Rendering;

namespace DominoSmash.Gameplay
{
    /// <summary>
    /// Per-world atmosphere: gradient sky dome, lighting, fog and a few distant procedural decorations
    /// (floating islands and clouds). Everything is generated from the theme palette; no imported art.
    /// </summary>
    public sealed class ThemeDresser : MonoBehaviour
    {
        private GameObject _decor;
        private Transform _clouds;
        private string _themeId;
        private float _drift;

        public void Apply(ThemePalette palette, VisualLibrary library, MeshCache meshes, Light sun, Bounds arena, bool decorations)
        {
            if (palette == null) return;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Color.Lerp(palette.Ambient, palette.SkyTop, 0.35f);
            RenderSettings.ambientEquatorColor = Color.Lerp(palette.Ambient, palette.SkyHorizon, 0.4f);
            RenderSettings.ambientGroundColor = Color.Lerp(palette.Ambient, palette.ArenaSide, 0.5f) * 0.8f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = palette.Fog;
            RenderSettings.fogStartDistance = palette.FogStart;
            RenderSettings.fogEndDistance = palette.FogEnd;
            if (sun != null)
            {
                sun.color = palette.LightColor;
                sun.intensity = palette.LightIntensity;
                sun.transform.rotation = Quaternion.Euler(palette.LightEuler);
            }

            if (_themeId == palette.Id && _decor != null) return;
            _themeId = palette.Id;
            if (_decor != null) UnityObjectUtil.SafeDestroy(_decor);
            _decor = new GameObject("Decor " + palette.Id);
            _decor.transform.SetParent(transform, false);

            // Sky dome (inside-facing sphere with vertex-colour gradient).
            var sky = new GameObject("Sky");
            sky.transform.SetParent(_decor.transform, false);
            sky.AddComponent<MeshFilter>().sharedMesh = meshes.GetOrCreate("sky|" + palette.Id, mb => BuildSky(mb, palette));
            var skyRenderer = sky.AddComponent<MeshRenderer>();
            skyRenderer.sharedMaterial = library != null ? library.Sky : null;
            skyRenderer.shadowCastingMode = ShadowCastingMode.Off;
            skyRenderer.receiveShadows = false;

            if (!decorations || library == null) return;
            Material decorMaterial = library.Mechanism != null ? library.Mechanism : library.PropOpaque;
            var random = new DeterministicRandom(DeterministicRandom.HashString(palette.Id));
            Vector3 center = arena.center;

            // Floating islands below and around the play area.
            for (int i = 0; i < 6; i++)
            {
                float angle = (i / 6f) * Mathf.PI * 2f + random.Range(-0.3f, 0.3f);
                float distance = random.Range(26f, 44f);
                var position = new Vector3(center.x + Mathf.Cos(angle) * distance, random.Range(-14f, -4f), center.z + 12f + Mathf.Sin(angle) * distance * 0.6f);
                float scale = random.Range(2.5f, 6f);
                Color top = Color.Lerp(palette.ArenaTop, palette.Decor, 0.35f);
                CreateDecor("Island" + i, position, Quaternion.Euler(0f, random.Range(0f, 360f), 0f), Vector3.one * scale,
                    meshes.GetOrCreate("island|" + palette.Id + "|" + (i % 3), mb => BuildIsland(mb, top, palette.ArenaSide, i % 3)), decorMaterial);
            }

            // Soft clouds.
            var clouds = new GameObject("Clouds");
            clouds.transform.SetParent(_decor.transform, false);
            _clouds = clouds.transform;
            Mesh cloudMesh = meshes.GetOrCreate("cloud", BuildCloud);
            for (int i = 0; i < 9; i++)
            {
                var position = new Vector3(center.x + random.Range(-55f, 55f), random.Range(10f, 26f), center.z + random.Range(30f, 80f));
                float scale = random.Range(3f, 7f);
                GameObject cloud = CreateDecor("Cloud" + i, position, Quaternion.Euler(0f, random.Range(-20f, 20f), 0f), new Vector3(scale * 1.6f, scale * 0.6f, scale), cloudMesh, decorMaterial);
                cloud.transform.SetParent(_clouds, true);
            }
        }

        private GameObject CreateDecor(string name, Vector3 position, Quaternion rotation, Vector3 scale, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_decor.transform, false);
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        private void Update()
        {
            if (_clouds == null) return;
            _drift += Time.unscaledDeltaTime;
            _clouds.localPosition = new Vector3(Mathf.Sin(_drift * 0.03f) * 6f, 0f, 0f);
        }

        private static void BuildSky(MeshBuilder mb, ThemePalette palette)
        {
            const float radius = 400f;
            const int rings = 16;
            const int segments = 32;
            int start = mb.VertexCount;
            for (int r = 0; r <= rings; r++)
            {
                float phi = r / (float)rings * Mathf.PI;
                float y = Mathf.Cos(phi);
                float ringRadius = Mathf.Sin(phi);
                Color color = y >= 0f
                    ? Color.Lerp(palette.SkyHorizon, palette.SkyTop, Mathf.Pow(y, 0.6f))
                    : Color.Lerp(palette.SkyHorizon, palette.SkyBottom, Mathf.Pow(-y, 0.5f));
                for (int s = 0; s <= segments; s++)
                {
                    float theta = s / (float)segments * Mathf.PI * 2f;
                    var p = new Vector3(Mathf.Cos(theta) * ringRadius, y, Mathf.Sin(theta) * ringRadius);
                    mb.AddVertex(p * radius, -p, new Vector2(s / (float)segments, r / (float)rings), color);
                }
            }

            int stride = segments + 1;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int a = start + r * stride + s;
                    // Inward-facing.
                    mb.AddQuadFacing(a, a + 1, a + stride + 1, a + stride, -(mb.Vertices[a] + mb.Vertices[a + stride + 1]));
                }
            }
        }

        private static void BuildIsland(MeshBuilder mb, Color top, Color side, int variant)
        {
            var profile = new System.Collections.Generic.List<Vector2>
            {
                new Vector2(0f, -1.6f - variant * 0.3f), new Vector2(0.35f, -1.2f), new Vector2(0.75f, -0.45f),
                new Vector2(1f, -0.1f), new Vector2(1f, 0f), new Vector2(0.92f, 0.08f), new Vector2(0f, 0.1f)
            };
            ShapeFactory.Lathe(mb, profile, 9 + variant * 2, side, 0.5f, 35f, top);
        }

        private static void BuildCloud(MeshBuilder mb)
        {
            var white = new Color(1f, 1f, 1f, 1f);
            var part = new MeshBuilder();
            Vector3[] offsets = { new Vector3(0f, 0f, 0f), new Vector3(0.55f, -0.1f, 0.1f), new Vector3(-0.55f, -0.12f, -0.05f), new Vector3(0.2f, 0.25f, 0f) };
            float[] radii = { 0.6f, 0.45f, 0.42f, 0.4f };
            for (int i = 0; i < offsets.Length; i++)
            {
                part.Clear();
                ShapeFactory.Sphere(part, radii[i], 6, 10, white, 1f);
                mb.Append(part, Matrix4x4.Translate(offsets[i]));
            }
        }
    }
}
