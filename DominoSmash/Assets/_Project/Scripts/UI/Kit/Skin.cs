using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace DominoSmash.UI
{
    /// <summary>One generated UI sprite: texture size, 9-slice borders and body insets, all in texture pixels.</summary>
    public readonly struct SkinEntry
    {
        public readonly string Name;
        public readonly int Width;
        public readonly int Height;
        public readonly int SliceLeft;
        public readonly int SliceRight;
        public readonly int SliceTop;
        public readonly int SliceBottom;
        /// <summary>Distance from the texture edge to the visible body (face plus lip), excluding the drop shadow.</summary>
        public readonly float BodyLeft;
        public readonly float BodyTop;
        public readonly float BodyRight;
        public readonly float BodyBottom;

        public SkinEntry(string name, int width, int height, int sliceLeft, int sliceRight, int sliceTop, int sliceBottom,
            float bodyLeft, float bodyTop, float bodyRight, float bodyBottom)
        {
            Name = name;
            Width = width;
            Height = height;
            SliceLeft = sliceLeft;
            SliceRight = sliceRight;
            SliceTop = sliceTop;
            SliceBottom = sliceBottom;
            BodyLeft = bodyLeft;
            BodyTop = bodyTop;
            BodyRight = bodyRight;
            BodyBottom = bodyBottom;
        }

        public bool Sliced => SliceLeft > 0 || SliceRight > 0 || SliceTop > 0 || SliceBottom > 0;

        /// <summary>Size in reference UI pixels.</summary>
        public Vector2 Size => new Vector2(Width / SkinTable.Scale, Height / SkinTable.Scale);

        /// <summary>Visible body size in reference UI pixels.</summary>
        public Vector2 BodySize => new Vector2((Width - BodyLeft - BodyRight) / SkinTable.Scale, (Height - BodyTop - BodyBottom) / SkinTable.Scale);
    }

    /// <summary>
    /// Loads the generated sprites (Resources/UI/Art) and paints them as element backgrounds with the right 9-slice
    /// borders. Textures are loaded once and cached; nothing here allocates after the first use of a sprite.
    /// </summary>
    public static class Skin
    {
        private const string ResourceFolder = "UI/Art/";
        private static Dictionary<string, SkinEntry> _entries;
        private static readonly Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>();
        private static readonly HashSet<string> Missing = new HashSet<string>();

        private static Dictionary<string, SkinEntry> Entries
        {
            get
            {
                if (_entries != null) return _entries;
                _entries = new Dictionary<string, SkinEntry>(SkinTable.Entries.Length);
                for (int i = 0; i < SkinTable.Entries.Length; i++) _entries[SkinTable.Entries[i].Name] = SkinTable.Entries[i];
                return _entries;
            }
        }

        public static bool TryGet(string sprite, out SkinEntry entry)
        {
            if (sprite != null && Entries.TryGetValue(sprite, out entry)) return true;
            entry = default;
            return false;
        }

        public static Texture2D Texture(string sprite)
        {
            if (string.IsNullOrEmpty(sprite)) return null;
            if (Textures.TryGetValue(sprite, out Texture2D tex)) return tex;
            tex = Resources.Load<Texture2D>(ResourceFolder + sprite);
            if (tex == null && Missing.Add(sprite)) Debug.LogWarning("[UI] Missing sprite: " + sprite);
            Textures[sprite] = tex;
            return tex;
        }

        /// <summary>Paints <paramref name="sprite"/> over the whole element (9-sliced when the sprite has borders).</summary>
        public static void Paint(VisualElement element, string sprite, Color? tint = null)
        {
            Texture2D tex = Texture(sprite);
            element.style.backgroundImage = tex != null ? new StyleBackground(tex) : new StyleBackground(StyleKeyword.None);
            element.style.unityBackgroundImageTintColor = tint ?? Color.white;
            if (TryGet(sprite, out SkinEntry e) && e.Sliced)
            {
                element.style.unitySliceLeft = e.SliceLeft;
                element.style.unitySliceRight = e.SliceRight;
                element.style.unitySliceTop = e.SliceTop;
                element.style.unitySliceBottom = e.SliceBottom;
                element.style.unitySliceScale = 1f / SkinTable.Scale;
            }
            else
            {
                element.style.unitySliceLeft = 0;
                element.style.unitySliceRight = 0;
                element.style.unitySliceTop = 0;
                element.style.unitySliceBottom = 0;
            }
        }

        /// <summary>
        /// Paints <paramref name="sprite"/> on an absolutely positioned layer that overhangs its parent by the sprite's
        /// shadow margin, so the parent's box matches the visible body of the slab. Sliced sprites overhang by a fixed
        /// amount; whole sprites (round buttons, tiles) scale with the parent, so their overhang is a percentage.
        /// </summary>
        public static void PaintLayer(VisualElement layer, string sprite, Color? tint = null)
        {
            Paint(layer, sprite, tint);
            layer.style.position = Position.Absolute;
            if (!TryGet(sprite, out SkinEntry e))
            {
                layer.style.left = 0f;
                layer.style.top = 0f;
                layer.style.right = 0f;
                layer.style.bottom = 0f;
                return;
            }

            if (e.Sliced)
            {
                layer.style.left = -e.BodyLeft / SkinTable.Scale;
                layer.style.top = -e.BodyTop / SkinTable.Scale;
                layer.style.right = -e.BodyRight / SkinTable.Scale;
                layer.style.bottom = -e.BodyBottom / SkinTable.Scale;
                return;
            }

            float bodyW = Mathf.Max(1f, e.Width - e.BodyLeft - e.BodyRight);
            float bodyH = Mathf.Max(1f, e.Height - e.BodyTop - e.BodyBottom);
            layer.style.left = Length.Percent(-e.BodyLeft / bodyW * 100f);
            layer.style.right = Length.Percent(-e.BodyRight / bodyW * 100f);
            layer.style.top = Length.Percent(-e.BodyTop / bodyH * 100f);
            layer.style.bottom = Length.Percent(-e.BodyBottom / bodyH * 100f);
        }

        /// <summary>Natural size of a sprite in reference UI pixels (for icons and fixed-size art).</summary>
        public static Vector2 Size(string sprite)
        {
            return TryGet(sprite, out SkinEntry e) ? e.Size : new Vector2(64f, 64f);
        }

        public static Vector2 BodySize(string sprite)
        {
            return TryGet(sprite, out SkinEntry e) ? e.BodySize : Size(sprite);
        }
    }

    /// <summary>
    /// Background layer of a slab component: overhangs its parent by the sprite's shadow and ignores input. When the
    /// element is smaller than the sprite's 9-slice corners, the corners are scaled down so they never overlap.
    /// </summary>
    public sealed class SkinLayer : VisualElement
    {
        private Color? _tint;
        private Rect _rect;
        private float _sliceScale = -1f;

        public string Sprite { get; private set; }

        public SkinLayer(string sprite, Color? tint = null)
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("ds-skin");
            RegisterCallback<GeometryChangedEvent>(e =>
            {
                _rect = e.newRect;
                FitSlices();
            });
            Set(sprite, tint);
        }

        public void Set(string sprite, Color? tint = null)
        {
            if (Sprite == sprite && Nullable.Equals(_tint, tint)) return;
            Sprite = sprite;
            _tint = tint;
            Skin.PaintLayer(this, sprite, tint);
            _sliceScale = -1f;
            FitSlices();
        }

        private void FitSlices()
        {
            if (!Skin.TryGet(Sprite, out SkinEntry e) || !e.Sliced || _rect.width <= 0f) return;
            float k = 1f;
            float sx = (e.SliceLeft + e.SliceRight) / SkinTable.Scale;
            float sy = (e.SliceTop + e.SliceBottom) / SkinTable.Scale;
            if (sx > 0.01f && _rect.width < sx) k = Mathf.Min(k, _rect.width / sx);
            if (sy > 0.01f && _rect.height < sy) k = Mathf.Min(k, _rect.height / sy);
            float scale = k / SkinTable.Scale;
            if (Mathf.Abs(scale - _sliceScale) < 0.0001f) return;
            _sliceScale = scale;
            style.unitySliceScale = scale;
        }
    }
}
