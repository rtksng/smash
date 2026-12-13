using System.Collections.Generic;
using DominoSmash.Physics;
using UnityEngine;
using UnityEngine.Rendering;

namespace DominoSmash.Gameplay
{
    /// <summary>
    /// The aim arc, drawn as a row of round dots that flow from the cannon to the impact marker, and the marker itself.
    /// Each dot faces the camera, so it stays round however steeply the arc runs away from the viewer, and keeps its
    /// size in the world, so the row shrinks into the distance like the rest of the table. Built procedurally: one
    /// dynamic mesh for all the dots (a single draw call) and one for the marker.
    /// </summary>
    public sealed class TrajectoryView : MonoBehaviour
    {
        /// <summary>Dot diameter in metres; larger in high-contrast mode.</summary>
        private const float DotSize = 0.28f;
        private const float HighContrastDotSize = 0.36f;

        /// <summary>Smallest distance between dot centres along the arc, in dot diameters.</summary>
        private const float MinSpacing = 2.4f;

        /// <summary>
        /// Smallest gap on screen between neighbouring dots, in dot diameters. An arc running away from a low camera is
        /// foreshortened, so the dots there are spread further apart along the arc to keep them from merging.
        /// </summary>
        private const float MinScreenSpacing = 1.3f;

        /// <summary>Most dots drawn; a longer arc shows its first part.</summary>
        private const int MaxDots = 160;

        /// <summary>How fast the dots flow toward the target, in metres a second (faster once letting go would fire).</summary>
        private const float FlowSpeed = 0.9f;
        private const float ReadyFlowSpeed = 1.7f;

        /// <summary>
        /// HDR gain on the dots' colour. The camera's Neutral tonemapper shows plain white (1.0) as light grey, about 208
        /// of 255; with the gain the dots show at about 240 on the tier that renders in HDR. Where the colour buffer is
        /// not HDR the gain clamps back to plain white, so the dots look as they would without it.
        /// </summary>
        private const float Glow = 2.2f;

        /// <summary>
        /// The impact marker's colours, in HDR for the same reason: on screen a warm gold (about 244, 218, 91) and the
        /// "go" green (about 135, 239, 123) of the HUD's "Let go to fire!". Plain colours came out pale khaki and mint.
        /// </summary>
        private static readonly Color MarkerColor = new Color(2.6f, 1.25f, 0.1f, 0.95f);
        private static readonly Color ReadyColor = new Color(0.25f, 2.2f, 0.2f, 1f);

        /// <summary>The high-contrast arc's colour (times <see cref="Glow"/>): a saturated yellow on screen.</summary>
        private static readonly Color HighContrastColor = new Color(1f, 0.72f, 0.02f, 1f);

        private Transform _dotsTransform;
        private MeshRenderer _dotsRenderer;
        private Mesh _dotsMesh;
        private Transform _marker;
        private Material _dotMaterial;
        private Material _markerMaterial;
        private readonly List<Vector3> _trimmed = new List<Vector3>(256);
        private readonly List<float> _lengths = new List<float>(256);
        private readonly List<Vector3> _vertices = new List<Vector3>(MaxDots * 4);
        private readonly List<Vector3> _normals = new List<Vector3>(MaxDots * 4);
        private readonly List<Color32> _colors = new List<Color32>(MaxDots * 4);
        private readonly List<Vector2> _uvs = new List<Vector2>(MaxDots * 4);
        private readonly List<int> _triangles = new List<int>(MaxDots * 6);
        private readonly List<Vector3> _dotCentres = new List<Vector3>(MaxDots);
        private readonly List<Color32> _dotColors = new List<Color32>(MaxDots);
        private float _flow;
        private float _pulse;
        private bool _visible;
        private bool _ready;
        private bool _cancelling;
        private float _readyBlend;
        private float _dimBlend;
        private float _dotSize = DotSize;
        private Color _start = Color.white;
        private Color _end = Color.white;
        private static Texture2D _dot;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        /// <summary>Accessibility: bright yellow, larger dots that stand out on every theme.</summary>
        public bool HighContrast;

        /// <summary>The camera the dots face; the main camera when not set.</summary>
        public Camera ViewCamera;

        public void Initialize(Material lineTemplate, Material markerTemplate, MeshCache meshes)
        {
            var dotsGo = new GameObject("AimDots");
            dotsGo.transform.SetParent(transform, false);
            _dotsTransform = dotsGo.transform;
            _dotsMesh = new Mesh { name = "AimDots" };
            _dotsMesh.MarkDynamic();
            dotsGo.AddComponent<MeshFilter>().sharedMesh = _dotsMesh;
            _dotsRenderer = dotsGo.AddComponent<MeshRenderer>();
            _dotsRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _dotsRenderer.receiveShadows = false;
            _dotsRenderer.lightProbeUsage = LightProbeUsage.Off;
            _dotsRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            if (lineTemplate != null)
            {
                _dotMaterial = new Material(lineTemplate) { name = "AimDots (instance)", mainTexture = Dot };
                SetTint(_dotMaterial, new Color(Glow, Glow, Glow, 1f));
                _dotsRenderer.sharedMaterial = _dotMaterial;
            }

            var markerGo = new GameObject("AimMarker");
            markerGo.transform.SetParent(transform, false);
            _marker = markerGo.transform;
            markerGo.AddComponent<MeshFilter>().sharedMesh = meshes.GetOrCreate("aim-marker", BuildMarker);
            var renderer = markerGo.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (markerTemplate != null)
            {
                _markerMaterial = new Material(markerTemplate) { name = "AimMarker (instance)" };
                SetTint(_markerMaterial, MarkerColor);
                renderer.sharedMaterial = _markerMaterial;
            }

            SetVisible(false);
        }

        private static void SetTint(Material material, Color color)
        {
            if (material.HasProperty(BaseColorId)) material.SetColor(BaseColorId, color);
            else if (material.HasProperty(ColorId)) material.SetColor(ColorId, color);
        }

        /// <summary>
        /// A bright ring and centre dot, each on a wider dark shadow. The shadow keeps the marker readable on light
        /// and same-coloured surfaces (a gold ring alone disappeared on a yellow block). The tint multiplies the
        /// vertex colour, so the shadow stays dark in every state; it is built first, so the bright parts lie on top.
        /// </summary>
        private static void BuildMarker(MeshBuilder mb)
        {
            var shade = new Color32(0, 0, 0, 125);
            var white = new Color32(255, 255, 255, 255);
            AddRing(mb, 0.25f, 0.5f, shade);
            AddDisc(mb, 0.155f, shade);
            AddRing(mb, 0.31f, 0.44f, white);
            AddDisc(mb, 0.1f, white);
        }

        private static void AddRing(MeshBuilder mb, float inner, float outer, Color32 color)
        {
            const int segments = 32;
            int start = mb.VertexCount;
            for (int i = 0; i <= segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                mb.AddVertex(dir * inner, Vector3.up, new Vector2(i / (float)segments, 0f), color);
                mb.AddVertex(dir * outer, Vector3.up, new Vector2(i / (float)segments, 1f), color);
            }

            for (int i = 0; i < segments; i++)
            {
                int a = start + i * 2;
                mb.AddQuadFacing(a, a + 1, a + 3, a + 2, Vector3.up);
            }
        }

        private static void AddDisc(MeshBuilder mb, float radius, Color32 color)
        {
            const int segments = 16;
            int center = mb.AddVertex(Vector3.zero, Vector3.up, new Vector2(0.5f, 0.5f), color);
            int ring = mb.VertexCount;
            for (int i = 0; i <= segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                mb.AddVertex(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius, Vector3.up, Vector2.zero, color);
            }

            for (int i = 0; i < segments; i++) mb.AddTriangleFacing(center, ring + i, ring + i + 1, Vector3.up);
        }

        /// <summary>
        /// One round dot: a white core in a dark ink rim, so the arc reads on light and dark ground alike. The arc's
        /// colour tints the core only (the shader multiplies), so the rim stays dark.
        /// </summary>
        private static Texture2D Dot
        {
            get
            {
                if (_dot != null) return _dot;
                const int size = 64;
                // A slight negative mip bias keeps far, small dots white instead of averaging the rim into grey.
                _dot = new Texture2D(size, size, TextureFormat.RGBA32, true)
                {
                    name = "ds_aim_dot", wrapMode = TextureWrapMode.Clamp, mipMapBias = -0.5f
                };
                var pixels = new Color32[size * size];
                var ink = new Color32(43, 31, 79, 255);
                var white = new Color32(255, 255, 255, 255);
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x + 0.5f) / (size * 0.5f) - 1f;
                        float dy = (y + 0.5f) / (size * 0.5f) - 1f;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        Color32 c = Color32.Lerp(ink, white, Mathf.Clamp01((0.76f - d) * 14f));
                        c.a = (byte)Mathf.RoundToInt(Mathf.Clamp01((0.94f - d) * 12f) * 255f);
                        pixels[y * size + x] = c;
                    }
                }

                _dot.SetPixels32(pixels);
                _dot.Apply(true, true);
                return _dot;
            }
        }

        public void SetVisible(bool visible)
        {
            _visible = visible;
            if (_dotsRenderer != null) _dotsRenderer.enabled = visible;
            if (!visible && _marker != null) _marker.gameObject.SetActive(false);
        }

        /// <summary>
        /// Release-to-fire feedback in the world: while lifting the finger would fire, the impact marker turns green,
        /// beats faster and the dots flow faster; while it would cancel, the arc fades back.
        /// </summary>
        public void SetAimState(bool ready, bool cancelling)
        {
            _ready = ready;
            _cancelling = cancelling;
        }

        public void Show(TrajectoryPredictor prediction, float fraction, Color color, bool showMarker)
        {
            if (_dotsMesh == null) return;
            prediction.Trim(fraction, _trimmed);
            _lengths.Clear();
            float length = 0f;
            for (int i = 0; i < _trimmed.Count; i++)
            {
                if (i > 0) length += Vector3.Distance(_trimmed[i - 1], _trimmed[i]);
                _lengths.Add(length);
            }

            if (HighContrast) color = HighContrastColor;
            _dotSize = HighContrast ? HighContrastDotSize : DotSize;
            _start = color;
            _end = new Color(color.r, color.g, color.b, color.a * (fraction >= 0.999f ? 0.85f : 0.1f));
            _dotsRenderer.enabled = _visible;
            bool marker = showMarker && prediction.HasHit && fraction >= 0.999f;
            _marker.gameObject.SetActive(_visible && marker);
            if (marker)
            {
                _marker.position = prediction.HitPoint + prediction.HitNormal * 0.03f;
                _marker.rotation = Quaternion.FromToRotation(Vector3.up, prediction.HitNormal);
            }
        }

        private void Update()
        {
            if (!_visible) return;
            float dt = Time.unscaledDeltaTime;
            _flow += dt * Mathf.Lerp(FlowSpeed, ReadyFlowSpeed, _readyBlend);
            if (_flow > 1000f) _flow -= 1000f;
            float ready = Mathf.MoveTowards(_readyBlend, _ready ? 1f : 0f, dt * 8f);
            float dim = Mathf.MoveTowards(_dimBlend, _cancelling ? 1f : 0f, dt * 10f);
            bool colorsChanged = !Mathf.Approximately(ready, _readyBlend) || !Mathf.Approximately(dim, _dimBlend);
            _readyBlend = ready;
            _dimBlend = dim;
            if (_marker != null && _marker.gameObject.activeSelf)
            {
                _pulse += dt * Mathf.Lerp(5f, 9f, _readyBlend);
                float s = 1f + Mathf.Sin(_pulse) * Mathf.Lerp(0.08f, 0.14f, _readyBlend) + 0.15f * _readyBlend;
                _marker.localScale = new Vector3(s, 1f, s);
                if (colorsChanged && _markerMaterial != null)
                {
                    Color c = Color.Lerp(MarkerColor, ReadyColor, _readyBlend);
                    c.a *= 1f - 0.6f * _dimBlend;
                    SetTint(_markerMaterial, c);
                }
            }
        }

        /// <summary>Lays the dots along the arc after the camera has moved, facing it.</summary>
        private void LateUpdate()
        {
            if (!_visible || _dotsMesh == null) return;
            _vertices.Clear();
            _normals.Clear();
            _colors.Clear();
            _uvs.Clear();
            _triangles.Clear();
            _dotCentres.Clear();
            _dotColors.Clear();

            int count = _trimmed.Count;
            float total = count > 1 ? _lengths[count - 1] : 0f;
            Camera view = ViewCamera != null ? ViewCamera : Camera.main;
            if (total > 0.01f && view != null)
            {
                Transform eye = view.transform;
                // How much a level arc running away from this camera is foreshortened: the sine of the camera's pitch.
                float foreshortening = Mathf.Max(0.2f, Mathf.Abs(eye.forward.y));
                float spacing = _dotSize * Mathf.Max(MinSpacing, MinScreenSpacing / foreshortening);
                float fadeLength = spacing * 0.6f;
                float keep = 1f - 0.65f * _dimBlend;
                int segment = 1;
                for (float s = Mathf.Repeat(_flow, spacing); s < total && _dotCentres.Count < MaxDots; s += spacing)
                {
                    while (segment < count - 1 && _lengths[segment] < s) segment++;
                    float a = _lengths[segment - 1];
                    float b = _lengths[segment];
                    float t = b > a ? Mathf.Clamp01((s - a) / (b - a)) : 0f;
                    _dotCentres.Add(Vector3.Lerp(_trimmed[segment - 1], _trimmed[segment], t));
                    // Dots fade in as they leave the muzzle and out as they reach the end, so the flow never pops.
                    Color c = Color.Lerp(_start, _end, s / total);
                    c.a *= keep * Mathf.Clamp01(s / fadeLength) * Mathf.Clamp01((total - s) / fadeLength);
                    _dotColors.Add(c);
                }

                Matrix4x4 toLocal = _dotsTransform.worldToLocalMatrix;
                float half = _dotSize * 0.5f;
                Vector3 right = toLocal.MultiplyVector(eye.right) * half;
                Vector3 up = toLocal.MultiplyVector(eye.up) * half;
                Vector3 normal = toLocal.MultiplyVector(-eye.forward).normalized;
                // Farthest first: where dots overlap on screen, the nearer one is drawn on top.
                for (int i = _dotCentres.Count - 1; i >= 0; i--)
                {
                    Vector3 p = toLocal.MultiplyPoint3x4(_dotCentres[i]);
                    int v = _vertices.Count;
                    _vertices.Add(p - right - up);
                    _vertices.Add(p - right + up);
                    _vertices.Add(p + right + up);
                    _vertices.Add(p + right - up);
                    _uvs.Add(new Vector2(0f, 0f));
                    _uvs.Add(new Vector2(0f, 1f));
                    _uvs.Add(new Vector2(1f, 1f));
                    _uvs.Add(new Vector2(1f, 0f));
                    for (int k = 0; k < 4; k++)
                    {
                        _normals.Add(normal);
                        _colors.Add(_dotColors[i]);
                    }

                    _triangles.Add(v);
                    _triangles.Add(v + 1);
                    _triangles.Add(v + 2);
                    _triangles.Add(v);
                    _triangles.Add(v + 2);
                    _triangles.Add(v + 3);
                }
            }

            _dotsMesh.Clear();
            _dotsMesh.SetVertices(_vertices);
            _dotsMesh.SetNormals(_normals);
            _dotsMesh.SetColors(_colors);
            _dotsMesh.SetUVs(0, _uvs);
            _dotsMesh.SetTriangles(_triangles, 0, true);
        }
    }
}
