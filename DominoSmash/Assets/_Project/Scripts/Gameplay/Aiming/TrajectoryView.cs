using System.Collections.Generic;
using DominoSmash.Physics;
using UnityEngine;

namespace DominoSmash.Gameplay
{
    /// <summary>Dotted aim arc plus an impact marker, generated procedurally.</summary>
    public sealed class TrajectoryView : MonoBehaviour
    {
        private LineRenderer _line;
        private Transform _marker;
        private Material _lineMaterial;
        private Material _markerMaterial;
        private readonly List<Vector3> _trimmed = new List<Vector3>(256);
        private float _scroll;
        private float _pulse;
        private bool _visible;
        private static Texture2D _dots;

        /// <summary>Accessibility: a bright yellow, wider arc that stands out on every theme.</summary>
        public bool HighContrast;

        public void Initialize(Material lineTemplate, Material markerTemplate, MeshCache meshes)
        {
            _line = gameObject.AddComponent<LineRenderer>();
            _line.useWorldSpace = true;
            _line.textureMode = LineTextureMode.Tile;
            _line.widthMultiplier = 0.16f;
            _line.numCapVertices = 4;
            _line.alignment = LineAlignment.View;
            _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _line.receiveShadows = false;
            _line.positionCount = 0;
            if (lineTemplate != null)
            {
                _lineMaterial = new Material(lineTemplate) { name = "AimLine (instance)", mainTexture = Dots };
                _line.sharedMaterial = _lineMaterial;
            }

            var markerGo = new GameObject("AimMarker");
            markerGo.transform.SetParent(transform, false);
            _marker = markerGo.transform;
            markerGo.AddComponent<MeshFilter>().sharedMesh = meshes.GetOrCreate("aim-marker", BuildMarker);
            var renderer = markerGo.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (markerTemplate != null)
            {
                _markerMaterial = new Material(markerTemplate) { name = "AimMarker (instance)" };
                renderer.sharedMaterial = _markerMaterial;
            }

            SetVisible(false);
        }

        private static void BuildMarker(MeshBuilder mb)
        {
            const int segments = 32;
            const float inner = 0.32f;
            const float outer = 0.42f;
            var white = new Color32(255, 255, 255, 255);
            int start = mb.VertexCount;
            for (int i = 0; i <= segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                mb.AddVertex(dir * inner, Vector3.up, new Vector2(i / (float)segments, 0f), white);
                mb.AddVertex(dir * outer, Vector3.up, new Vector2(i / (float)segments, 1f), white);
            }

            for (int i = 0; i < segments; i++)
            {
                int a = start + i * 2;
                mb.AddQuadFacing(a, a + 1, a + 3, a + 2, Vector3.up);
            }

            // Centre dot.
            int center = mb.AddVertex(Vector3.zero, Vector3.up, new Vector2(0.5f, 0.5f), white);
            int ring = mb.VertexCount;
            for (int i = 0; i <= 16; i++)
            {
                float a = i / 16f * Mathf.PI * 2f;
                mb.AddVertex(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.1f, Vector3.up, Vector2.zero, white);
            }

            for (int i = 0; i < 16; i++) mb.AddTriangleFacing(center, ring + i, ring + i + 1, Vector3.up);
        }

        private static Texture2D Dots
        {
            get
            {
                if (_dots != null) return _dots;
                const int w = 64;
                const int h = 32;
                _dots = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "ds_dots", wrapMode = TextureWrapMode.Repeat };
                var pixels = new Color32[w * h];
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        float dx = (x + 0.5f - w * 0.25f) / (h * 0.5f);
                        float dy = (y + 0.5f - h * 0.5f) / (h * 0.5f);
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01((0.78f - d) * 8f) * 255f);
                        pixels[y * w + x] = new Color32(255, 255, 255, a);
                    }
                }

                _dots.SetPixels32(pixels);
                _dots.Apply(true, true);
                return _dots;
            }
        }

        public void SetVisible(bool visible)
        {
            _visible = visible;
            if (_line != null) _line.enabled = visible;
            if (_marker != null) _marker.gameObject.SetActive(visible && _marker.gameObject.activeSelf);
            if (!visible && _marker != null) _marker.gameObject.SetActive(false);
        }

        public void Show(TrajectoryPredictor prediction, float fraction, Color color, bool showMarker)
        {
            if (_line == null) return;
            prediction.Trim(fraction, _trimmed);
            _line.positionCount = _trimmed.Count;
            for (int i = 0; i < _trimmed.Count; i++) _line.SetPosition(i, _trimmed[i]);
            if (HighContrast) color = new Color(1f, 0.86f, 0.1f, 1f);
            _line.widthMultiplier = HighContrast ? 0.24f : 0.16f;
            _line.startColor = color;
            _line.endColor = new Color(color.r, color.g, color.b, color.a * (fraction >= 0.999f ? 0.85f : 0.1f));
            _line.enabled = _visible;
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
            _scroll -= Time.unscaledDeltaTime * 1.6f;
            if (_lineMaterial != null) _lineMaterial.mainTextureOffset = new Vector2(_scroll, 0f);
            if (_marker != null && _marker.gameObject.activeSelf)
            {
                _pulse += Time.unscaledDeltaTime;
                float s = 1f + Mathf.Sin(_pulse * 5f) * 0.08f;
                _marker.localScale = new Vector3(s, 1f, s);
            }
        }
    }
}
