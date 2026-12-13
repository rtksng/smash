using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace DominoSmash.UI
{
    /// <summary>Smooth vertical gradients as tiny cached textures (UI Toolkit has no gradient fills).</summary>
    public static class Gradients
    {
        private const int Rows = 256;
        private static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();

        public static Texture2D Vertical(Color top, Color bottom)
        {
            string key = ColorUtility.ToHtmlStringRGBA(top) + ColorUtility.ToHtmlStringRGBA(bottom);
            if (Cache.TryGetValue(key, out Texture2D tex) && tex != null) return tex;
            tex = new Texture2D(2, Rows, TextureFormat.RGBA32, false)
            {
                name = "ds-gradient-" + key,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            var pixels = new Color32[2 * Rows];
            for (int y = 0; y < Rows; y++)
            {
                // Texture row 0 is the bottom of the element.
                Color32 c = Color.Lerp(bottom, top, y / (Rows - 1f));
                pixels[y * 2] = c;
                pixels[y * 2 + 1] = c;
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            Cache[key] = tex;
            return tex;
        }
    }

    /// <summary>Shared building blocks for screens: backgrounds, headers, scroll areas and cards.</summary>
    public static class Layout
    {
        public static readonly Color MenuTop = Palette.Hex("#6B53E0");
        public static readonly Color MenuBottom = Palette.Hex("#271B63");

        /// <summary>
        /// Full-bleed background: gradient, the tiled playroom pattern and a soft vignette. Blocks input to anything
        /// behind it.
        /// </summary>
        /// <summary>
        /// Full-screen backdrop, always behind the rest of <paramref name="parent"/> (a screen builds its content into
        /// its safe area before or after this). It takes the taps that miss the content, so none reach the game world.
        /// </summary>
        public static VisualElement Background(VisualElement parent, Color top, Color bottom, float pattern = 0.07f, bool vignette = true)
        {
            var bg = UiKit.El("bg", parent, true);
            bg.SendToBack();
            bg.style.backgroundImage = Gradients.Vertical(top, bottom);
            if (pattern > 0f)
            {
                var tile = UiKit.El("bg__pattern", bg);
                tile.style.backgroundImage = Skin.Texture("pattern_playroom");
                tile.style.backgroundRepeat = new BackgroundRepeat(Repeat.Repeat, Repeat.Repeat);
                Vector2 size = Skin.Size("pattern_playroom");
                tile.style.backgroundSize = new BackgroundSize(size.x, size.y);
                tile.style.opacity = pattern;
            }

            if (vignette)
            {
                var v = UiKit.El("bg__vignette", bg);
                Skin.Paint(v, "bg_vignette");
            }

            return bg;
        }

        public static VisualElement MenuBackground(VisualElement parent)
        {
            return Background(parent, MenuTop, MenuBottom);
        }

        public static VisualElement WorldBackground(VisualElement parent, int world)
        {
            Color c = Palette.World(world);
            return Background(parent, Color.Lerp(c, Color.white, 0.12f), Palette.WorldDeep(world));
        }

        /// <summary>Dark-to-clear band at the top or bottom of the screen so HUD text reads over any 3D scene.</summary>
        public static VisualElement Shade(VisualElement parent, bool top, float height, float opacity = 0.55f)
        {
            var band = UiKit.El(top ? "shade shade--top" : "shade shade--bottom", parent);
            band.style.height = height;
            Skin.Paint(band, top ? "bg_fade_top" : "bg_fade_bottom", new Color(0.07f, 0.05f, 0.17f, opacity));
            return band;
        }

        /// <summary>Back button, centred display title and a right-hand slot (currency, actions).</summary>
        public static VisualElement Header(VisualElement parent, string title, Action onBack, out Label titleLabel)
        {
            var bar = UiKit.El("ds-header", parent);
            var left = UiKit.El("ds-header__side", bar);
            if (onBack != null)
            {
                DsButton back = UiKit.Round(IconKind.Back, onBack, Tone.Blue, left);
                back.TapSound = "back";
            }

            titleLabel = UiKit.Text(title, "ds-header__title t-display", bar);
            var right = UiKit.El("ds-header__side ds-header__side--right", bar);
            return right;
        }

        public static ScrollView Scroll(VisualElement parent, string classes = null)
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical)
            {
                verticalScrollerVisibility = ScrollerVisibility.Hidden,
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                touchScrollBehavior = ScrollView.TouchScrollBehavior.Elastic
            };
            scroll.AddToClassList("ds-scroll");
            UiKit.AddClasses(scroll, classes);
            parent.Add(scroll);
            return scroll;
        }

        /// <summary>Centred column that keeps content readable on wide screens (tablets).</summary>
        public static VisualElement Column(VisualElement parent, string classes = null)
        {
            var col = UiKit.El("ds-column", parent);
            UiKit.AddClasses(col, classes);
            return col;
        }

        public static Slab Card(VisualElement parent, string classes = null, Color? tint = null)
        {
            var card = new Slab("card_ivory", "ds-card" + (classes != null ? " " + classes : ""));
            if (tint.HasValue) card.SetSprite("card_ivory", tint);
            parent?.Add(card);
            return card;
        }

        /// <summary>
        /// A modal's frame: a paper panel with its title ribbon across the top edge and, with <paramref name="onClose"/>,
        /// a close button on its top-right corner. Ribbon and close button are laid over the panel (UI Toolkit draws
        /// children in order), so neither the panel nor anything later put into it covers them. Returns the panel.
        /// </summary>
        public static Slab ModalPanel(VisualElement modal, Ribbon ribbon, Action onClose = null)
        {
            modal.AddToClassList("ds-modal--framed");
            Slab panel = Paper(modal, "ds-modal__panel");
            var ribbonRow = UiKit.El("ds-modal__ribbon-row", modal);
            ribbon.AddToClassList("ds-modal__ribbon");
            ribbonRow.Add(ribbon);
            if (onClose != null)
            {
                DsButton close = UiKit.Round(IconKind.Close, onClose, Tone.Red, modal, BtnSize.S);
                close.AddToClassList("ds-modal__close");
                close.TapSound = "back";
            }
            return panel;
        }

        public static Slab Paper(VisualElement parent, string classes = null)
        {
            var paper = new Slab("panel_paper", "ds-paper" + (classes != null ? " " + classes : ""));
            parent?.Add(paper);
            return paper;
        }

        public static Slab NightPlate(VisualElement parent, string classes = null)
        {
            var plate = new Slab("panel_night", "ds-night" + (classes != null ? " " + classes : ""));
            parent?.Add(plate);
            return plate;
        }

        /// <summary>Inset well (paper colour) for grouped rows inside a panel.</summary>
        public static Slab Well(VisualElement parent, string classes = null)
        {
            var well = new Slab("well_paper", "ds-well" + (classes != null ? " " + classes : ""));
            parent?.Add(well);
            return well;
        }

        /// <summary>A title over a bold section label, used inside paper panels.</summary>
        public static Label Section(VisualElement parent, string title)
        {
            return UiKit.Text(title, "ds-section t-heading", parent);
        }
    }

    /// <summary>Tutorial pointer: an animated hand plus a speech plate, positioned in panel coordinates.</summary>
    public sealed class CoachMark : VisualElement
    {
        private readonly IconView _hand;
        private readonly Label _text;
        private readonly VisualElement _bubble;
        private int _loop;

        public CoachMark()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("coach");
            _bubble = UiKit.El("coach__bubble", this);
            _bubble.Add(new SkinLayer("panel_night"));
            _text = UiKit.Text("", "coach__text", _bubble);
            _hand = new IconView("hand_pointer");
            _hand.AddToClassList("coach__hand");
            Add(_hand);
            style.display = DisplayStyle.None;
        }

        public bool Showing => style.display == DisplayStyle.Flex;

        /// <summary>Shows the message; <paramref name="gesture"/> 0 = none, 1 = drag sideways, 2 = tap.</summary>
        public void Show(string text, int gesture)
        {
            _text.text = text;
            style.display = DisplayStyle.Flex;
            Motion.Pop(_bubble, 0.7f, 0.3f);
            Motion.Kill(_hand);
            _loop++;
            UiKit.SetVisible(_hand, gesture != 0);
            if (gesture == 1) Drag(_loop);
            else if (gesture == 2) Tap();
        }

        public void Hide()
        {
            if (!Showing) return;
            _loop++;
            Motion.Kill(_hand);
            Motion.FadeOut(_bubble, 0.16f, () => style.display = DisplayStyle.None);
        }

        private void Drag(int loop)
        {
            if (loop != _loop) return;
            if (Motion.Reduced)
            {
                _hand.style.translate = new Translate(0f, 0f);
                return;
            }

            Motion.Play(_hand, -150f, 150f, 1.1f, Ease.InOutSine, Motion.SetX, 0.2f, () =>
                Motion.Play(_hand, 150f, -150f, 1.1f, Ease.InOutSine, Motion.SetX, 0.1f, () => Drag(loop)));
        }

        private void Tap()
        {
            _hand.style.translate = new Translate(0f, 0f);
            Motion.Play(_hand, 0f, 1f, 0.9f, Ease.Hump, (e, v) => Motion.SetScale(e, 1f - 0.16f * v), 0f, null, -1);
        }
    }
}
