using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace DominoSmash.UI
{
    public enum BtnSize
    {
        S,
        M,
        L,
        XL
    }

    /// <summary>Element factories and the shared tap feedback hook.</summary>
    public static class UiKit
    {
        /// <summary>Marks elements made tappable with <see cref="Pressable"/> (layout checks find them by it).</summary>
        public const string PressableClass = "ds-pressable";

        /// <summary>Plays a UI sound and the matching light haptic. Set by the UI controller.</summary>
        public static Action<string> Feedback = _ => { };

        public static VisualElement El(string classes = null, VisualElement parent = null, bool blocksInput = false)
        {
            var e = new VisualElement { pickingMode = blocksInput ? PickingMode.Position : PickingMode.Ignore };
            AddClasses(e, classes);
            parent?.Add(e);
            return e;
        }

        public static Label Text(string text, string classes = null, VisualElement parent = null)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            AddClasses(l, classes);
            parent?.Add(l);
            return l;
        }

        public static DsButton Btn(string text, Action onClick, Tone tone, VisualElement parent = null, BtnSize size = BtnSize.M, IconKind icon = IconKind.None)
        {
            var b = new DsButton(text, onClick, tone, size, icon == IconKind.None ? null : Icons.Glyph(icon));
            parent?.Add(b);
            return b;
        }

        public static DsButton Round(IconKind glyph, Action onClick, Tone tone, VisualElement parent = null, BtnSize size = BtnSize.M)
        {
            var b = new DsButton(null, onClick, tone, size, Icons.Glyph(glyph), true);
            parent?.Add(b);
            return b;
        }

        public static IconView Icon(string sprite, float size, VisualElement parent = null, Color? tint = null)
        {
            var i = new IconView(sprite, size, tint);
            parent?.Add(i);
            return i;
        }

        public static void AddClasses(VisualElement e, string classes)
        {
            if (string.IsNullOrEmpty(classes)) return;
            foreach (string c in classes.Split(' '))
            {
                if (c.Length > 0) e.AddToClassList(c);
            }
        }

        public static void SetVisible(VisualElement e, bool visible)
        {
            if (e != null) e.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public static bool IsVisible(VisualElement e)
        {
            return e != null && e.resolvedStyle.display != DisplayStyle.None;
        }

        /// <summary>Sets white display text's outline to match the surface under it.</summary>
        public static void Outline(Label label, Color outline)
        {
            label.style.unityTextOutlineColor = outline;
        }

        /// <summary>
        /// Makes any element behave like a button: press squash, release overshoot, tap sound, click. Scrolling a
        /// list that contains it cancels the press (the scroll view captures the pointer).
        /// </summary>
        public static void Pressable(VisualElement e, Action onClick, string sound = "tap")
        {
            e.pickingMode = PickingMode.Position;
            e.AddToClassList(PressableClass);
            e.AddManipulator(new Clickable(() =>
            {
                if (sound != null) Feedback(sound);
                onClick?.Invoke();
            }));
            e.RegisterCallback<PointerDownEvent>(_ =>
            {
                Motion.Kill(e);
                Motion.Play(e, Motion.CurrentScale(e), 0.97f, 0.08f, Ease.OutCubic, Motion.SetScale);
            }, TrickleDown.TrickleDown);
            e.RegisterCallback<PointerUpEvent>(_ => Unpress(e), TrickleDown.TrickleDown);
            e.RegisterCallback<PointerLeaveEvent>(_ => Unpress(e));
            e.RegisterCallback<PointerCaptureOutEvent>(_ => Unpress(e));
        }

        private static void Unpress(VisualElement e)
        {
            float now = Motion.CurrentScale(e);
            if (now > 0.999f) return;
            Motion.Kill(e);
            Motion.Play(e, now, 1f, 0.22f, Ease.OutBack, Motion.SetScale);
        }

        /// <summary>Centre of an element in panel coordinates.</summary>
        public static Vector2 Center(VisualElement e)
        {
            Rect r = e.worldBound;
            return r.center;
        }
    }

    /// <summary>A sprite shown whole and centred (icons, glyphs, emblems, baked titles).</summary>
    public sealed class IconView : VisualElement
    {
        public string Sprite { get; private set; }

        public IconView(string sprite, float size = 0f, Color? tint = null)
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("ds-icon");
            Set(sprite, tint);
            if (size > 0f) SetSize(size);
        }

        public void Set(string sprite, Color? tint = null)
        {
            Sprite = sprite;
            Texture2D tex = Skin.Texture(sprite);
            style.backgroundImage = tex != null ? new StyleBackground(tex) : new StyleBackground(StyleKeyword.None);
            style.unityBackgroundImageTintColor = tint ?? Color.white;
        }

        public void SetTint(Color tint)
        {
            style.unityBackgroundImageTintColor = tint;
        }

        public void SetSize(float size)
        {
            style.width = size;
            style.height = size;
        }

        /// <summary>Sizes the element to the sprite's natural aspect at the given height.</summary>
        public void FitHeight(float height)
        {
            Vector2 s = Skin.Size(Sprite);
            style.height = height;
            style.width = s.y > 0f ? height * s.x / s.y : height;
        }
    }

    /// <summary>
    /// The toy-plastic button: a glossy slab with a darker lip that the face sinks into when pressed. Plays the tap
    /// sound and haptic on click, pops back with one overshoot, and switches to gray when not interactable.
    /// </summary>
    /// <summary>
    /// Touch areas: a control that looks smaller than <see cref="Min"/> on a side still takes taps across at least that
    /// much, centred on it (design system: about 44 pt on a phone). An invisible pad child lets picking reach the
    /// grown area (an element is only picked inside the bounds of itself and its children), and the control's
    /// <c>ContainsPoint</c> uses the grown area, so a press that starts or ends on the pad still counts.
    /// <see cref="Row"/> makes a whole settings row operate the switch in it.
    /// </summary>
    public static class TouchArea
    {
        /// <summary>Smallest touch area side in layout units (1080-wide reference).</summary>
        public const float Min = 120f;

        public const string PadClass = "ds-touch-pad";

        /// <summary>Marks a row whose whole area operates the control inside it.</summary>
        public const string RowClass = "ds-touch-row";

        public static void Grow(VisualElement control)
        {
            var pad = new VisualElement { pickingMode = PickingMode.Position };
            pad.AddToClassList(PadClass);
            pad.style.position = Position.Absolute;
            control.hierarchy.Insert(0, pad);
            control.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                Rect area = Local(control);
                Rect own = Own(control);
                pad.style.left = area.xMin - own.xMin;
                pad.style.top = area.yMin - own.yMin;
                pad.style.right = own.xMax - area.xMax;
                pad.style.bottom = own.yMax - area.yMax;
            });
        }

        /// <summary>The touch area in the control's local space.</summary>
        public static Rect Local(VisualElement control)
        {
            Rect r = Own(control);
            if (float.IsNaN(r.width) || float.IsNaN(r.height)) return r;
            float dx = Mathf.Max(0f, (Min - r.width) * 0.5f);
            float dy = Mathf.Max(0f, (Min - r.height) * 0.5f);
            return new Rect(r.xMin - dx, r.yMin - dy, r.width + dx * 2f, r.height + dy * 2f);
        }

        /// <summary>The control's own box in its local space (what <c>ContainsPoint</c> tests by default).</summary>
        private static Rect Own(VisualElement control)
        {
            return new Rect(Vector2.zero, control.layout.size);
        }

        /// <summary>Makes the whole row operate <paramref name="toggle"/>; the row must be at least <see cref="Min"/> tall (USS).</summary>
        public static void Row(VisualElement row, DsToggle toggle)
        {
            row.pickingMode = PickingMode.Position;
            row.AddToClassList(RowClass);
            row.AddManipulator(new Clickable(evt =>
            {
                // A tap on the switch itself is the switch's own.
                if (evt.target is VisualElement v && (v == toggle || toggle.Contains(v))) return;
                toggle.Flip();
            }));
        }
    }

    public class DsButton : Button
    {
        /// <summary>Lip depth and press travel in reference pixels (from the sprite generator: 11% of a 132 px face).</summary>
        public const float Lip = 14.5f;
        public const float Sink = 9.4f;

        private readonly SkinLayer _skin;
        private readonly VisualElement _content;
        private readonly bool _round;
        private IconView _icon;
        private Label _label;
        private Label _sub;
        private VisualElement _textCol;
        private Badge _badge;
        private Tone _tone;
        private bool _pressed;
        private bool _interactable = true;

        /// <summary>Sound played on click (null for buttons whose action plays its own).</summary>
        public string TapSound = "tap";

        public VisualElement Content => _content;
        public Label Label => _label;
        public IconView IconElement => _icon;

        public DsButton(string text, Action onClick, Tone tone = Tone.Green, BtnSize size = BtnSize.M, string iconSprite = null, bool round = false)
        {
            RemoveFromClassList(ussClassName);
            AddToClassList("ds-btn");
            AddToClassList("ds-btn--" + size.ToString().ToLowerInvariant());
            _round = round;
            if (round) AddToClassList("ds-btn--round");
            _tone = tone;
            _skin = new SkinLayer(SpriteName(false));
            Add(_skin);
            _content = new VisualElement { pickingMode = PickingMode.Ignore };
            _content.AddToClassList("ds-btn__content");
            Add(_content);
            if (!string.IsNullOrEmpty(iconSprite)) SetIcon(iconSprite);
            if (!string.IsNullOrEmpty(text)) SetText(text);
            ApplyTone();
            TouchArea.Grow(this);
            clicked += () =>
            {
                if (!_interactable) return;
                if (TapSound != null) UiKit.Feedback(TapSound);
                onClick?.Invoke();
            };
            RegisterCallback<PointerDownEvent>(_ => SetPressed(true), TrickleDown.TrickleDown);
            RegisterCallback<PointerUpEvent>(_ => SetPressed(false), TrickleDown.TrickleDown);
            RegisterCallback<PointerLeaveEvent>(_ => SetPressed(false));
            RegisterCallback<PointerCancelEvent>(_ => SetPressed(false));
            RegisterCallback<PointerCaptureOutEvent>(_ => SetPressed(false));
        }

        public override bool ContainsPoint(Vector2 localPoint)
        {
            return TouchArea.Local(this).Contains(localPoint);
        }

        public Tone Tone
        {
            get => _tone;
            set
            {
                if (_tone == value) return;
                _tone = value;
                ApplyTone();
            }
        }

        public bool Interactable
        {
            get => _interactable;
            set
            {
                if (_interactable == value) return;
                _interactable = value;
                EnableInClassList("ds-btn--off", !value);
                ApplyTone();
            }
        }

        public void SetText(string text)
        {
            if (_label == null)
            {
                _label = new Label { pickingMode = PickingMode.Ignore };
                _label.AddToClassList("ds-btn__label");
                TextHost().Add(_label);
            }

            _label.text = text;
            UiKit.SetVisible(_label, !string.IsNullOrEmpty(text));
            ApplyTone();
        }

        /// <summary>Second, smaller line under the label (e.g. "Level 12" under PLAY).</summary>
        public void SetSubText(string text)
        {
            if (_sub == null)
            {
                _sub = new Label { pickingMode = PickingMode.Ignore };
                _sub.AddToClassList("ds-btn__sub");
                TextHost().Add(_sub);
            }

            _sub.text = text;
            UiKit.SetVisible(_sub, !string.IsNullOrEmpty(text));
        }

        private VisualElement TextHost()
        {
            if (_textCol != null) return _textCol;
            _textCol = new VisualElement { pickingMode = PickingMode.Ignore };
            _textCol.AddToClassList("ds-btn__text");
            _content.Add(_textCol);
            return _textCol;
        }

        public void SetIcon(string sprite)
        {
            if (_icon == null)
            {
                _icon = new IconView(sprite);
                _icon.AddToClassList("ds-btn__icon");
                _content.Insert(0, _icon);
            }
            else
            {
                _icon.Set(sprite);
            }

            ApplyTone();
        }

        /// <summary>Corner badge: a count or "!" on a red dot, a green check (<paramref name="check"/>), or none (null).</summary>
        public void SetBadge(string text, bool check = false)
        {
            if (_badge == null)
            {
                if (text == null && !check) return;
                _badge = new Badge();
                _badge.AddToClassList("ds-btn__badge");
                Add(_badge);
            }

            _badge.SetCheck(check);
            _badge.SetText(check ? null : text);
            UiKit.SetVisible(_badge, check || text != null);
        }

        private string SpriteName(bool pressed)
        {
            Tone tone = _interactable ? _tone : Tone.Gray;
            if (tone == Tone.Night) tone = Tone.Purple;
            return (_round ? "round_" : "btn_") + Tones.Key(tone) + (pressed ? "_pressed" : "");
        }

        private void ApplyTone()
        {
            _skin.Set(SpriteName(_pressed));
            Tone tone = _interactable ? _tone : Tone.Gray;
            bool light = tone == Tone.Ivory || tone == Tone.Gray;
            EnableInClassList("ds-btn--light", light);
            if (_label != null)
            {
                _label.style.color = Tones.Ink(tone);
                _label.style.unityTextOutlineColor = Tones.Outline(tone);
            }

            if (_sub != null) _sub.style.unityTextOutlineColor = Tones.Outline(tone);
            if (_icon != null && _icon.Sprite != null && _icon.Sprite.StartsWith("glyph_", StringComparison.Ordinal)) _icon.SetTint(light ? Palette.Ink : Color.white);
        }

        private void SetPressed(bool down)
        {
            if (down && !_interactable) return;
            if (_pressed == down) return;
            _pressed = down;
            _skin.Set(SpriteName(down));
            _content.style.translate = new Translate(0f, down ? Sink : 0f);
            float now = Motion.CurrentScale(this);
            Motion.Kill(this);
            if (down) Motion.Play(this, now, 0.97f, 0.07f, Ease.OutCubic, Motion.SetScale);
            else Motion.Play(this, now, 1f, 0.18f, Ease.OutBack, Motion.SetScale);
        }
    }

    /// <summary>A slab panel (paper modal, night plate, ivory card): sprite layer plus a padded content area.</summary>
    public class Slab : VisualElement
    {
        private readonly SkinLayer _skin;

        public Slab(string sprite, string classes = null, Color? tint = null)
        {
            pickingMode = PickingMode.Position;
            AddToClassList("ds-slab");
            UiKit.AddClasses(this, classes);
            _skin = new SkinLayer(sprite, tint);
            Add(_skin);
        }

        public void SetSprite(string sprite, Color? tint = null)
        {
            _skin.Set(sprite, tint);
        }
    }

    /// <summary>Banner with folded tails and a display title (modal headers, result screens).</summary>
    public sealed class Ribbon : VisualElement
    {
        private readonly SkinLayer _skin;
        private readonly Label _label;

        public Ribbon(string text, Tone tone)
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("ds-ribbon");
            _skin = new SkinLayer(Sprite(tone));
            Add(_skin);
            _label = UiKit.Text(text, "ds-ribbon__label t-display", this);
            SetTone(tone);
        }

        public string Text
        {
            get => _label.text;
            set => _label.text = value;
        }

        public void SetTone(Tone tone)
        {
            _skin.Set(Sprite(tone));
            _label.style.unityTextOutlineColor = Tones.Outline(tone);
        }

        private static string Sprite(Tone tone)
        {
            switch (tone)
            {
                case Tone.Red: return "ribbon_red";
                case Tone.Blue: return "ribbon_blue";
                case Tone.Purple: return "ribbon_purple";
                case Tone.Gold: return "ribbon_gold";
                default: return "ribbon_green";
            }
        }
    }

    /// <summary>Red notification dot with an optional count.</summary>
    public sealed class Badge : VisualElement
    {
        private readonly Label _label;
        private bool _check;

        public Badge()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("ds-badge");
            Skin.Paint(this, "badge_dot");
            _label = UiKit.Text("", "ds-badge__label", this);
        }

        public void SetCheck(bool check)
        {
            if (_check == check) return;
            _check = check;
            Skin.Paint(this, check ? "badge_check" : "badge_dot");
            EnableInClassList("ds-badge--check", check);
            if (check) Motion.Pop(this, 0.4f, 0.3f);
        }

        public void SetText(string text)
        {
            _label.text = text ?? "";
            UiKit.SetVisible(_label, !string.IsNullOrEmpty(text));
        }
    }

    /// <summary>Night pill with an overlapping icon and an animated count (coins, stars).</summary>
    public sealed class CurrencyPill : VisualElement
    {
        private readonly Label _value;
        private readonly IconView _icon;
        private int _shown;
        private bool _initialized;

        public VisualElement IconAnchor => _icon;

        public CurrencyPill(string iconSprite, Action onPlus = null)
        {
            pickingMode = PickingMode.Position;
            AddToClassList("ds-pill");
            Add(new SkinLayer("plate_night_pill"));
            _value = UiKit.Text("0", "ds-pill__value t-num", this);
            _icon = new IconView(iconSprite);
            _icon.AddToClassList("ds-pill__icon");
            Add(_icon);
            if (onPlus != null)
            {
                AddToClassList("ds-pill--plus");
                var plus = new DsButton(null, onPlus, Tone.Green, BtnSize.S, "glyph_plus", true);
                plus.AddToClassList("ds-pill__plus");
                Add(plus);
            }
        }

        public void SetValue(int value, bool animate = false)
        {
            if (!_initialized || !animate || Motion.Reduced)
            {
                _initialized = true;
                _shown = value;
                Motion.Kill(_value);
                _value.text = value.ToString();
                return;
            }

            if (value == _shown) return;
            int from = _shown;
            _shown = value;
            Motion.CountUp(_value, from, value, Mathf.Clamp(Mathf.Abs(value - from) * 0.01f, 0.35f, 0.9f));
            Motion.Bump(_icon, 0.22f, 0.24f);
        }

        /// <summary>Nudge when a flying coin lands.</summary>
        public void Pulse()
        {
            Motion.Bump(_icon, 0.2f, 0.2f);
        }
    }

    /// <summary>Three stars; earned ones pop in one by one with a sparkle.</summary>
    public sealed class StarsView : VisualElement
    {
        private readonly IconView[] _filled = new IconView[3];
        private readonly VisualElement[] _slots = new VisualElement[3];

        public StarsView(bool big)
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("ds-stars");
            AddToClassList(big ? "ds-stars--big" : "ds-stars--small");
            for (int i = 0; i < 3; i++)
            {
                var slot = UiKit.El("ds-stars__slot", this);
                if (big && i == 1) slot.AddToClassList("ds-stars__slot--mid");
                var empty = new IconView(big ? "icon_star_big_empty" : "icon_star_empty");
                empty.AddToClassList("ds-stars__img");
                slot.Add(empty);
                var star = new IconView(big ? "icon_star_big" : "icon_star");
                star.AddToClassList("ds-stars__img");
                star.style.opacity = 0f;
                slot.Add(star);
                _filled[i] = star;
                _slots[i] = slot;
            }
        }

        public VisualElement Slot(int index)
        {
            return _slots[Mathf.Clamp(index, 0, 2)];
        }

        public void SetImmediate(int count)
        {
            for (int i = 0; i < 3; i++)
            {
                Motion.Kill(_filled[i]);
                _filled[i].style.opacity = i < count ? 1f : 0f;
                _filled[i].style.scale = new Scale(Vector3.one);
                _filled[i].style.rotate = new Rotate(0f);
            }
        }

        public void Reveal(int count, Action<int> onStar, float startDelay = 0.25f, float spacing = 0.32f)
        {
            SetImmediate(0);
            for (int i = 0; i < count && i < 3; i++)
            {
                int index = i;
                IconView star = _filled[i];
                float delay = startDelay + spacing * i;
                if (Motion.Reduced)
                {
                    Motion.Play(star, 0f, 1f, 0.12f, Ease.OutQuad, Motion.SetOpacity, delay, () => onStar?.Invoke(index));
                    continue;
                }

                Motion.Play(star, 1.9f, 1f, 0.36f, Ease.OutBack, Motion.SetScale, delay, () => onStar?.Invoke(index));
                Motion.Play(star, 0f, 1f, 0.12f, Ease.OutQuad, Motion.SetOpacity, delay);
                Motion.Play(star, -40f, 0f, 0.36f, Ease.OutBack, Motion.SetRotate, delay);
            }
        }
    }

    /// <summary>Inset track with a glossy fill that grows smoothly.</summary>
    public sealed class ProgressBar : VisualElement
    {
        private readonly VisualElement _fill;
        private float _value;

        public ProgressBar(Tone fill = Tone.Gold)
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("ds-progress");
            Skin.Paint(this, "track");
            _fill = UiKit.El("ds-progress__fill", this);
            Skin.Paint(_fill, fill == Tone.Green ? "fill_green" : fill == Tone.Blue ? "fill_blue" : "fill_gold");
            _fill.style.display = DisplayStyle.None;
        }

        public float Value => _value;

        public void SetValue(float value01, bool animate = false, float delay = 0f)
        {
            float from = _value;
            _value = Mathf.Clamp01(value01);
            Motion.Kill(_fill);
            if (!animate || Motion.Reduced)
            {
                Apply(_value);
                return;
            }

            Motion.Play(_fill, from, _value, 0.6f, Ease.OutCubic, (e, v) => Apply(v), delay);
        }

        private void Apply(float v)
        {
            _fill.style.display = v > 0.001f ? DisplayStyle.Flex : DisplayStyle.None;
            // The fill's rounded caps need about a bar-height of width; below that show the minimum cap.
            _fill.style.width = Length.Percent(Mathf.Max(v * 100f, 0f));
        }
    }

    /// <summary>On/off switch: pill track, sliding knob, green when on.</summary>
    public sealed class DsToggle : VisualElement
    {
        /// <summary>Knob travel in reference pixels (track 136 wide, knob 68 wide, 2 px inset each side).</summary>
        private const float KnobTravel = 64f;

        private readonly VisualElement _on;
        private readonly VisualElement _knob;
        private bool _value;

        public event Action<bool> Changed;

        public DsToggle()
        {
            pickingMode = PickingMode.Position;
            AddToClassList("ds-toggle");
            Skin.Paint(this, "track");
            _on = UiKit.El("ds-toggle__on", this);
            Skin.Paint(_on, "fill_green");
            _knob = UiKit.El("ds-toggle__knob", this);
            _knob.Add(new SkinLayer("round_ivory"));
            this.AddManipulator(new Clickable(Flip));
            TouchArea.Grow(this);
            Apply(false);
        }

        /// <summary>Switches the value as a tap does: animated, with feedback, raising <see cref="Changed"/>.</summary>
        public void Flip()
        {
            SetValue(!_value, true);
            UiKit.Feedback("toggle");
            Changed?.Invoke(_value);
        }

        public override bool ContainsPoint(Vector2 localPoint)
        {
            return TouchArea.Local(this).Contains(localPoint);
        }

        public bool Value
        {
            get => _value;
            set => SetValue(value, false);
        }

        public void SetValue(bool value, bool animate)
        {
            _value = value;
            Apply(animate);
        }

        private void Apply(bool animate)
        {
            float x = _value ? KnobTravel : 0f;
            float opacity = _value ? 1f : 0f;
            Motion.Kill(_knob);
            Motion.Kill(_on);
            if (!animate || Motion.Reduced)
            {
                _knob.style.translate = new Translate(x, 0f);
                _on.style.opacity = opacity;
                return;
            }

            float fromX = Motion.CurrentX(_knob);
            Motion.Play(_knob, fromX, x, 0.16f, Ease.OutBack, Motion.SetX);
            Motion.Play(_on, Motion.CurrentOpacity(_on), opacity, 0.14f, Ease.OutQuad, Motion.SetOpacity);
        }
    }

    /// <summary>Value slider with a gold fill and an ivory knob; drag anywhere on it. Horizontal or vertical.</summary>
    public sealed class DsSlider : VisualElement
    {
        /// <summary>Knob size along the slider (the track is inset by half of it at each end).</summary>
        private const float KnobWidth = 64f;
        private const float KnobHeight = 71f;

        private readonly VisualElement _track;
        private readonly VisualElement _fill;
        private readonly VisualElement _knob;
        private readonly bool _vertical;
        private float _min;
        private float _max;
        private float _value;
        private int _pointer = -1;

        public event Action<float> Changed;

        public DsSlider(float min, float max, bool vertical = false)
        {
            _min = min;
            _max = max;
            _vertical = vertical;
            pickingMode = PickingMode.Position;
            AddToClassList("ds-slider");
            if (vertical) AddToClassList("ds-slider--vertical");
            _track = UiKit.El("ds-slider__track", this);
            Skin.Paint(_track, "track");
            _fill = UiKit.El("ds-slider__fill", _track);
            Skin.Paint(_fill, "fill_gold");
            _knob = UiKit.El("ds-slider__knob", this);
            _knob.Add(new SkinLayer("round_ivory"));
            RegisterCallback<PointerDownEvent>(OnDown);
            RegisterCallback<PointerMoveEvent>(OnMove);
            RegisterCallback<PointerUpEvent>(OnUp);
            RegisterCallback<PointerCaptureOutEvent>(_ => _pointer = -1);
            RegisterCallback<GeometryChangedEvent>(_ => Apply());
        }

        public float Value
        {
            get => _value;
            set
            {
                _value = Mathf.Clamp(value, _min, _max);
                Apply();
            }
        }

        public void SetRange(float min, float max)
        {
            _min = min;
            _max = Mathf.Max(min + 0.0001f, max);
            Value = _value;
        }

        private void OnDown(PointerDownEvent e)
        {
            _pointer = e.pointerId;
            this.CapturePointer(e.pointerId);
            SetFromLocal(e.localPosition);
            e.StopPropagation();
        }

        private void OnMove(PointerMoveEvent e)
        {
            if (e.pointerId != _pointer) return;
            SetFromLocal(e.localPosition);
        }

        private void OnUp(PointerUpEvent e)
        {
            if (e.pointerId != _pointer) return;
            _pointer = -1;
            this.ReleasePointer(e.pointerId);
            UiKit.Feedback("toggle");
        }

        private void SetFromLocal(Vector2 local)
        {
            float t;
            if (_vertical)
            {
                float length = Mathf.Max(1f, resolvedStyle.height - KnobHeight);
                t = 1f - Mathf.Clamp01((local.y - KnobHeight * 0.5f) / length);
            }
            else
            {
                float length = Mathf.Max(1f, resolvedStyle.width - KnobWidth);
                t = Mathf.Clamp01((local.x - KnobWidth * 0.5f) / length);
            }

            float v = Mathf.Lerp(_min, _max, t);
            if (Mathf.Approximately(v, _value)) return;
            _value = v;
            Apply();
            Changed?.Invoke(_value);
        }

        private void Apply()
        {
            float t = Mathf.InverseLerp(_min, _max, _value);
            if (_vertical)
            {
                float length = Mathf.Max(0f, resolvedStyle.height - KnobHeight);
                _knob.style.top = (1f - t) * length;
                _fill.style.height = Length.Percent(t * 100f);
            }
            else
            {
                float length = Mathf.Max(0f, resolvedStyle.width - KnobWidth);
                _knob.style.left = t * length;
                _fill.style.width = Length.Percent(t * 100f);
            }

            _fill.style.display = t > 0.02f ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }

    /// <summary>Row of mutually exclusive options (quality, frame rate, fire control).</summary>
    public sealed class Segmented : VisualElement
    {
        private readonly DsButton[] _buttons;
        private int _index;

        public event Action<int> Changed;

        public Segmented(params string[] options)
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("ds-segmented");
            _buttons = new DsButton[options.Length];
            for (int i = 0; i < options.Length; i++)
            {
                int index = i;
                var b = new DsButton(options[i], () =>
                {
                    Index = index;
                    Changed?.Invoke(index);
                }, Tone.Ivory, BtnSize.S);
                b.TapSound = "toggle";
                b.AddToClassList("ds-segmented__item");
                _buttons[i] = b;
                Add(b);
            }

            Index = 0;
        }

        public int Index
        {
            get => _index;
            set
            {
                _index = Mathf.Clamp(value, 0, _buttons.Length - 1);
                for (int i = 0; i < _buttons.Length; i++) _buttons[i].Tone = i == _index ? Tone.Blue : Tone.Ivory;
            }
        }
    }
}
