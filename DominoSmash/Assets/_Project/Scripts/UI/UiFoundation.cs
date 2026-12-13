using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace DominoSmash.UI
{
    public static class Palette
    {
        public static readonly Color Ink = Hex("#2B2D42");
        public static readonly Color Cream = Hex("#FFF6E9");
        public static readonly Color Coral = Hex("#FF6B5B");
        public static readonly Color Sunflower = Hex("#FFC93C");
        public static readonly Color Teal = Hex("#1FB5A8");
        public static readonly Color Sky = Hex("#5BC0EB");
        public static readonly Color Lilac = Hex("#A78BFA");
        public static readonly Color Mint = Hex("#7DDBA3");
        public static readonly Color Tangerine = Hex("#FF9F45");
        public static readonly Color Pink = Hex("#FF4F9A");
        public static readonly Color Gold = Hex("#FFC93C");
        public static readonly Color StarOff = new Color(0.17f, 0.18f, 0.26f, 0.22f);

        public static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
        }

        /// <summary>Card colours for worlds 1..8.</summary>
        public static Color World(int number)
        {
            switch ((number - 1) % 8)
            {
                case 0: return Coral;
                case 1: return Sky;
                case 2: return Mint;
                case 3: return Tangerine;
                case 4: return Teal;
                case 5: return Lilac;
                case 6: return Hex("#5A7BE0");
                default: return Pink;
            }
        }
    }

    public static class UiKit
    {
        public static VisualElement El(string classes = null, VisualElement parent = null)
        {
            var e = new VisualElement();
            AddClasses(e, classes);
            parent?.Add(e);
            return e;
        }

        public static Label Text(string text, string classes = null, VisualElement parent = null)
        {
            var l = new Label(text);
            AddClasses(l, classes);
            parent?.Add(l);
            return l;
        }

        public static Button Btn(string text, Action onClick, string classes = "btn", VisualElement parent = null, IconKind icon = IconKind.None)
        {
            var b = new Button(onClick) { text = "" };
            AddClasses(b, classes);
            if (icon != IconKind.None)
            {
                var i = new IconElement(icon, classes != null && classes.Contains("btn--primary") || classes != null && classes.Contains("btn--accent") || classes != null && classes.Contains("btn--sky") || classes != null && classes.Contains("btn--lilac") ? Color.white : Palette.Ink);
                i.AddToClassList("icon");
                if (!string.IsNullOrEmpty(text)) i.style.marginRight = 16;
                b.Add(i);
            }

            if (!string.IsNullOrEmpty(text))
            {
                var l = new Label(text) { pickingMode = PickingMode.Ignore };
                b.Add(l);
            }

            parent?.Add(b);
            return b;
        }

        public static Button IconBtn(IconKind icon, Action onClick, string classes = "btn btn--ghost btn--round", VisualElement parent = null, Color? tint = null)
        {
            var b = new Button(onClick) { text = "" };
            AddClasses(b, classes);
            var i = new IconElement(icon, tint ?? Palette.Ink);
            i.AddToClassList("icon");
            b.Add(i);
            parent?.Add(b);
            return b;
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

        public static VisualElement Pill(IconKind icon, Color iconColor, out Label value, string classes = "pill", VisualElement parent = null)
        {
            var pill = El(classes, parent);
            var i = new IconElement(icon, iconColor);
            i.AddToClassList("icon");
            i.style.marginRight = 12;
            pill.Add(i);
            value = Text("0", null, pill);
            return pill;
        }
    }

    public enum IconKind
    {
        None,
        Star,
        Coin,
        Crystal,
        Vase,
        Pause,
        Play,
        Restart,
        Home,
        Gear,
        Lock,
        Bag,
        Trophy,
        Gift,
        Infinity,
        Ball,
        Eye,
        TwoBalls,
        Close,
        Check,
        Back,
        Map,
        Bolt,
        Calendar,
        Lightbulb,
        Shield
    }

    /// <summary>Vector icons drawn with Painter2D — resolution independent, no texture assets.</summary>
    public sealed class IconElement : VisualElement
    {
        private IconKind _kind;
        private Color _color;
        private Color _accent;

        public IconElement(IconKind kind, Color color, Color? accent = null)
        {
            _kind = kind;
            _color = color;
            _accent = accent ?? new Color(1f, 1f, 1f, 0.85f);
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        public IconKind Kind
        {
            get => _kind;
            set
            {
                _kind = value;
                MarkDirtyRepaint();
            }
        }

        public Color Color
        {
            get => _color;
            set
            {
                _color = value;
                MarkDirtyRepaint();
            }
        }

        private void Draw(MeshGenerationContext ctx)
        {
            Rect r = contentRect;
            if (r.width < 2f || r.height < 2f) return;
            Painter2D p = ctx.painter2D;
            float s = Mathf.Min(r.width, r.height);
            Vector2 c = r.center;
            p.fillColor = _color;
            p.strokeColor = _color;
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;
            p.lineWidth = s * 0.11f;
            switch (_kind)
            {
                case IconKind.Star:
                    Star(p, c, s * 0.5f, s * 0.22f, 5);
                    break;
                case IconKind.Coin:
                    Circle(p, c, s * 0.46f, _color);
                    Circle(p, c, s * 0.33f, Color.Lerp(_color, Color.white, 0.35f));
                    p.fillColor = _color;
                    Star(p, c, s * 0.2f, s * 0.09f, 5);
                    break;
                case IconKind.Crystal:
                    Poly(p, new[] { new Vector2(c.x, r.y + s * 0.04f), new Vector2(c.x + s * 0.34f, c.y - s * 0.08f), new Vector2(c.x, r.y + s * 0.98f), new Vector2(c.x - s * 0.34f, c.y - s * 0.08f) });
                    p.fillColor = _accent;
                    Poly(p, new[] { new Vector2(c.x, r.y + s * 0.12f), new Vector2(c.x + s * 0.12f, c.y - s * 0.08f), new Vector2(c.x, c.y + s * 0.2f) });
                    break;
                case IconKind.Vase:
                    VaseShape(p, c, s);
                    break;
                case IconKind.Pause:
                    RoundRect(p, new Rect(c.x - s * 0.3f, c.y - s * 0.34f, s * 0.2f, s * 0.68f), s * 0.06f);
                    RoundRect(p, new Rect(c.x + s * 0.1f, c.y - s * 0.34f, s * 0.2f, s * 0.68f), s * 0.06f);
                    break;
                case IconKind.Play:
                    Poly(p, new[] { new Vector2(c.x - s * 0.24f, c.y - s * 0.36f), new Vector2(c.x + s * 0.36f, c.y), new Vector2(c.x - s * 0.24f, c.y + s * 0.36f) });
                    break;
                case IconKind.Restart:
                    p.BeginPath();
                    p.Arc(c, s * 0.32f, Angle.Degrees(-60f), Angle.Degrees(230f));
                    p.Stroke();
                    Vector2 tip = c + Dir(-60f) * s * 0.32f;
                    Poly(p, new[] { tip + new Vector2(-s * 0.2f, -s * 0.06f), tip + new Vector2(s * 0.08f, s * 0.2f), tip + new Vector2(s * 0.1f, -s * 0.18f) });
                    break;
                case IconKind.Home:
                    Poly(p, new[] { new Vector2(c.x, r.y + s * 0.08f), new Vector2(c.x + s * 0.44f, c.y - s * 0.02f), new Vector2(c.x - s * 0.44f, c.y - s * 0.02f) });
                    RoundRect(p, new Rect(c.x - s * 0.3f, c.y - s * 0.06f, s * 0.6f, s * 0.42f), s * 0.05f);
                    p.fillColor = _accent;
                    RoundRect(p, new Rect(c.x - s * 0.08f, c.y + s * 0.12f, s * 0.16f, s * 0.24f), s * 0.03f);
                    break;
                case IconKind.Gear:
                    GearShape(p, c, s);
                    break;
                case IconKind.Lock:
                    p.BeginPath();
                    p.Arc(new Vector2(c.x, c.y - s * 0.08f), s * 0.2f, Angle.Degrees(180f), Angle.Degrees(360f));
                    p.Stroke();
                    p.BeginPath();
                    p.MoveTo(new Vector2(c.x - s * 0.2f, c.y - s * 0.08f));
                    p.LineTo(new Vector2(c.x - s * 0.2f, c.y + s * 0.02f));
                    p.MoveTo(new Vector2(c.x + s * 0.2f, c.y - s * 0.08f));
                    p.LineTo(new Vector2(c.x + s * 0.2f, c.y + s * 0.02f));
                    p.Stroke();
                    RoundRect(p, new Rect(c.x - s * 0.32f, c.y, s * 0.64f, s * 0.44f), s * 0.08f);
                    break;
                case IconKind.Bag:
                    RoundRect(p, new Rect(c.x - s * 0.36f, c.y - s * 0.16f, s * 0.72f, s * 0.56f), s * 0.1f);
                    p.lineWidth = s * 0.08f;
                    p.BeginPath();
                    p.Arc(new Vector2(c.x, c.y - s * 0.16f), s * 0.18f, Angle.Degrees(180f), Angle.Degrees(360f));
                    p.Stroke();
                    break;
                case IconKind.Trophy:
                    p.BeginPath();
                    p.MoveTo(new Vector2(c.x - s * 0.3f, r.y + s * 0.1f));
                    p.LineTo(new Vector2(c.x + s * 0.3f, r.y + s * 0.1f));
                    p.LineTo(new Vector2(c.x + s * 0.24f, c.y + s * 0.06f));
                    p.LineTo(new Vector2(c.x - s * 0.24f, c.y + s * 0.06f));
                    p.ClosePath();
                    p.Fill();
                    RoundRect(p, new Rect(c.x - s * 0.06f, c.y + s * 0.04f, s * 0.12f, s * 0.2f), 0f);
                    RoundRect(p, new Rect(c.x - s * 0.24f, c.y + s * 0.24f, s * 0.48f, s * 0.12f), s * 0.04f);
                    p.lineWidth = s * 0.07f;
                    p.BeginPath();
                    p.Arc(new Vector2(c.x - s * 0.3f, c.y - s * 0.16f), s * 0.12f, Angle.Degrees(90f), Angle.Degrees(270f));
                    p.Stroke();
                    p.BeginPath();
                    p.Arc(new Vector2(c.x + s * 0.3f, c.y - s * 0.16f), s * 0.12f, Angle.Degrees(-90f), Angle.Degrees(90f));
                    p.Stroke();
                    break;
                case IconKind.Gift:
                    RoundRect(p, new Rect(c.x - s * 0.36f, c.y - s * 0.1f, s * 0.72f, s * 0.48f), s * 0.06f);
                    RoundRect(p, new Rect(c.x - s * 0.42f, c.y - s * 0.26f, s * 0.84f, s * 0.18f), s * 0.05f);
                    p.fillColor = _accent;
                    RoundRect(p, new Rect(c.x - s * 0.06f, c.y - s * 0.26f, s * 0.12f, s * 0.64f), 0f);
                    p.strokeColor = _color;
                    p.lineWidth = s * 0.07f;
                    p.BeginPath();
                    p.Arc(new Vector2(c.x - s * 0.12f, c.y - s * 0.32f), s * 0.1f, Angle.Degrees(0f), Angle.Degrees(330f));
                    p.Stroke();
                    p.BeginPath();
                    p.Arc(new Vector2(c.x + s * 0.12f, c.y - s * 0.32f), s * 0.1f, Angle.Degrees(-150f), Angle.Degrees(180f));
                    p.Stroke();
                    break;
                case IconKind.Infinity:
                    p.lineWidth = s * 0.1f;
                    p.BeginPath();
                    p.Arc(new Vector2(c.x - s * 0.2f, c.y), s * 0.17f, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.Stroke();
                    p.BeginPath();
                    p.Arc(new Vector2(c.x + s * 0.2f, c.y), s * 0.17f, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.Stroke();
                    break;
                case IconKind.Ball:
                    Circle(p, c, s * 0.4f, _color);
                    Circle(p, c + new Vector2(-s * 0.13f, -s * 0.13f), s * 0.1f, _accent);
                    break;
                case IconKind.TwoBalls:
                    Circle(p, c + new Vector2(-s * 0.16f, s * 0.08f), s * 0.26f, _color);
                    Circle(p, c + new Vector2(s * 0.2f, -s * 0.12f), s * 0.22f, Color.Lerp(_color, Color.white, 0.25f));
                    break;
                case IconKind.Eye:
                    p.BeginPath();
                    p.MoveTo(new Vector2(c.x - s * 0.46f, c.y));
                    p.BezierCurveTo(new Vector2(c.x - s * 0.2f, c.y - s * 0.4f), new Vector2(c.x + s * 0.2f, c.y - s * 0.4f), new Vector2(c.x + s * 0.46f, c.y));
                    p.BezierCurveTo(new Vector2(c.x + s * 0.2f, c.y + s * 0.4f), new Vector2(c.x - s * 0.2f, c.y + s * 0.4f), new Vector2(c.x - s * 0.46f, c.y));
                    p.ClosePath();
                    p.Fill();
                    Circle(p, c, s * 0.15f, _accent);
                    break;
                case IconKind.Close:
                    p.lineWidth = s * 0.14f;
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(-s * 0.28f, -s * 0.28f));
                    p.LineTo(c + new Vector2(s * 0.28f, s * 0.28f));
                    p.MoveTo(c + new Vector2(s * 0.28f, -s * 0.28f));
                    p.LineTo(c + new Vector2(-s * 0.28f, s * 0.28f));
                    p.Stroke();
                    break;
                case IconKind.Check:
                    p.lineWidth = s * 0.14f;
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(-s * 0.32f, 0f));
                    p.LineTo(c + new Vector2(-s * 0.08f, s * 0.24f));
                    p.LineTo(c + new Vector2(s * 0.34f, -s * 0.26f));
                    p.Stroke();
                    break;
                case IconKind.Back:
                    p.lineWidth = s * 0.14f;
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(s * 0.12f, -s * 0.3f));
                    p.LineTo(c + new Vector2(-s * 0.18f, 0f));
                    p.LineTo(c + new Vector2(s * 0.12f, s * 0.3f));
                    p.Stroke();
                    break;
                case IconKind.Map:
                    Poly(p, new[] { c + new Vector2(-s * 0.44f, -s * 0.3f), c + new Vector2(-s * 0.14f, -s * 0.4f), c + new Vector2(-s * 0.14f, s * 0.32f), c + new Vector2(-s * 0.44f, s * 0.42f) });
                    Poly(p, new[] { c + new Vector2(-s * 0.1f, -s * 0.4f), c + new Vector2(s * 0.12f, -s * 0.3f), c + new Vector2(s * 0.12f, s * 0.42f), c + new Vector2(-s * 0.1f, s * 0.32f) });
                    Poly(p, new[] { c + new Vector2(s * 0.16f, -s * 0.3f), c + new Vector2(s * 0.44f, -s * 0.4f), c + new Vector2(s * 0.44f, s * 0.32f), c + new Vector2(s * 0.16f, s * 0.42f) });
                    break;
                case IconKind.Bolt:
                    Poly(p, new[] { c + new Vector2(s * 0.08f, -s * 0.46f), c + new Vector2(-s * 0.28f, s * 0.06f), c + new Vector2(-s * 0.02f, s * 0.06f), c + new Vector2(-s * 0.1f, s * 0.46f), c + new Vector2(s * 0.28f, -s * 0.08f), c + new Vector2(s * 0.02f, -s * 0.08f) });
                    break;
                case IconKind.Calendar:
                    RoundRect(p, new Rect(c.x - s * 0.38f, c.y - s * 0.3f, s * 0.76f, s * 0.68f), s * 0.08f);
                    p.fillColor = _accent;
                    RoundRect(p, new Rect(c.x - s * 0.3f, c.y - s * 0.08f, s * 0.6f, s * 0.38f), s * 0.04f);
                    p.fillColor = _color;
                    RoundRect(p, new Rect(c.x - s * 0.24f, c.y - s * 0.42f, s * 0.1f, s * 0.2f), s * 0.04f);
                    RoundRect(p, new Rect(c.x + s * 0.14f, c.y - s * 0.42f, s * 0.1f, s * 0.2f), s * 0.04f);
                    break;
                case IconKind.Lightbulb:
                    Circle(p, c + new Vector2(0f, -s * 0.1f), s * 0.3f, _color);
                    RoundRect(p, new Rect(c.x - s * 0.14f, c.y + s * 0.14f, s * 0.28f, s * 0.24f), s * 0.05f);
                    break;
                case IconKind.Shield:
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(0f, -s * 0.44f));
                    p.LineTo(c + new Vector2(s * 0.36f, -s * 0.3f));
                    p.BezierCurveTo(c + new Vector2(s * 0.36f, s * 0.1f), c + new Vector2(s * 0.2f, s * 0.32f), c + new Vector2(0f, s * 0.46f));
                    p.BezierCurveTo(c + new Vector2(-s * 0.2f, s * 0.32f), c + new Vector2(-s * 0.36f, s * 0.1f), c + new Vector2(-s * 0.36f, -s * 0.3f));
                    p.ClosePath();
                    p.Fill();
                    break;
            }
        }

        private static Vector2 Dir(float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        }

        private static void Circle(Painter2D p, Vector2 c, float radius, Color color)
        {
            p.fillColor = color;
            p.BeginPath();
            p.Arc(c, radius, Angle.Degrees(0f), Angle.Degrees(360f));
            p.ClosePath();
            p.Fill();
        }

        private static void Poly(Painter2D p, Vector2[] points)
        {
            p.BeginPath();
            p.MoveTo(points[0]);
            for (int i = 1; i < points.Length; i++) p.LineTo(points[i]);
            p.ClosePath();
            p.Fill();
        }

        private static void RoundRect(Painter2D p, Rect r, float radius)
        {
            radius = Mathf.Min(radius, Mathf.Min(r.width, r.height) * 0.5f);
            p.BeginPath();
            if (radius <= 0.01f)
            {
                p.MoveTo(new Vector2(r.xMin, r.yMin));
                p.LineTo(new Vector2(r.xMax, r.yMin));
                p.LineTo(new Vector2(r.xMax, r.yMax));
                p.LineTo(new Vector2(r.xMin, r.yMax));
            }
            else
            {
                p.MoveTo(new Vector2(r.xMin + radius, r.yMin));
                p.ArcTo(new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), radius);
                p.ArcTo(new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax), radius);
                p.ArcTo(new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMin), radius);
                p.ArcTo(new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), radius);
            }

            p.ClosePath();
            p.Fill();
        }

        public static void Star(Painter2D p, Vector2 c, float outer, float inner, int points)
        {
            p.BeginPath();
            for (int i = 0; i < points * 2; i++)
            {
                float radius = i % 2 == 0 ? outer : inner;
                float a = (-90f + i * 180f / points) * Mathf.Deg2Rad;
                var v = new Vector2(c.x + Mathf.Cos(a) * radius, c.y + Mathf.Sin(a) * radius + outer * 0.06f);
                if (i == 0) p.MoveTo(v);
                else p.LineTo(v);
            }

            p.ClosePath();
            p.Fill();
        }

        private void VaseShape(Painter2D p, Vector2 c, float s)
        {
            p.BeginPath();
            p.MoveTo(c + new Vector2(-s * 0.12f, -s * 0.44f));
            p.LineTo(c + new Vector2(s * 0.12f, -s * 0.44f));
            p.BezierCurveTo(c + new Vector2(s * 0.1f, -s * 0.24f), c + new Vector2(s * 0.42f, -s * 0.16f), c + new Vector2(s * 0.36f, s * 0.16f));
            p.BezierCurveTo(c + new Vector2(s * 0.32f, s * 0.36f), c + new Vector2(s * 0.2f, s * 0.44f), c + new Vector2(s * 0.14f, s * 0.46f));
            p.LineTo(c + new Vector2(-s * 0.14f, s * 0.46f));
            p.BezierCurveTo(c + new Vector2(-s * 0.2f, s * 0.44f), c + new Vector2(-s * 0.32f, s * 0.36f), c + new Vector2(-s * 0.36f, s * 0.16f));
            p.BezierCurveTo(c + new Vector2(-s * 0.42f, -s * 0.16f), c + new Vector2(-s * 0.1f, -s * 0.24f), c + new Vector2(-s * 0.12f, -s * 0.44f));
            p.ClosePath();
            p.Fill();
            p.fillColor = _accent;
            RoundRect(p, new Rect(c.x - s * 0.33f, c.y + s * 0.02f, s * 0.66f, s * 0.08f), s * 0.03f);
        }

        private void GearShape(Painter2D p, Vector2 c, float s)
        {
            const int teeth = 8;
            float outer = s * 0.46f;
            float inner = s * 0.34f;
            p.BeginPath();
            for (int i = 0; i < teeth * 4; i++)
            {
                float a = i / (float)(teeth * 4) * Mathf.PI * 2f;
                float radius = (i % 4 == 1 || i % 4 == 2) ? outer : inner;
                var v = new Vector2(c.x + Mathf.Cos(a) * radius, c.y + Mathf.Sin(a) * radius);
                if (i == 0) p.MoveTo(v);
                else p.LineTo(v);
            }

            p.ClosePath();
            p.Fill();
            Circle(p, c, s * 0.14f, _accent);
        }
    }

    /// <summary>Row of three stars that pop in one by one.</summary>
    public sealed class StarsView : VisualElement
    {
        private readonly IconElement[] _stars = new IconElement[3];

        public StarsView(bool big)
        {
            AddToClassList("row");
            style.justifyContent = Justify.Center;
            style.alignItems = Align.FlexEnd;
            pickingMode = PickingMode.Ignore;
            for (int i = 0; i < 3; i++)
            {
                var star = new IconElement(IconKind.Star, Palette.StarOff);
                if (big)
                {
                    star.AddToClassList("star");
                    if (i == 1) star.AddToClassList("star--mid");
                }
                else
                {
                    star.AddToClassList("icon");
                    star.AddToClassList("icon--small");
                }

                _stars[i] = star;
                Add(star);
            }
        }

        public void SetImmediate(int count)
        {
            for (int i = 0; i < 3; i++)
            {
                _stars[i].Color = i < count ? Palette.Gold : Palette.StarOff;
                _stars[i].AddToClassList("star--shown");
            }
        }

        public void Reveal(int count, Action<int> onStar = null)
        {
            for (int i = 0; i < 3; i++)
            {
                _stars[i].RemoveFromClassList("star--shown");
                _stars[i].Color = Palette.StarOff;
            }

            for (int i = 0; i < 3; i++)
            {
                int index = i;
                schedule.Execute(() =>
                {
                    bool earned = index < count;
                    _stars[index].Color = earned ? Palette.Gold : Palette.StarOff;
                    _stars[index].AddToClassList("star--shown");
                    if (earned) onStar?.Invoke(index);
                }).StartingIn(250 + 330 * index);
            }
        }
    }

    public sealed class ProgressBarElement : VisualElement
    {
        private readonly VisualElement _fill;

        public ProgressBarElement(Color color)
        {
            AddToClassList("progress");
            _fill = new VisualElement();
            _fill.AddToClassList("progress__fill");
            _fill.style.backgroundColor = color;
            Add(_fill);
        }

        public void SetValue(float value01)
        {
            _fill.style.width = Length.Percent(Mathf.Clamp01(value01) * 100f);
        }
    }

    /// <summary>Base for full-screen views and modals. Content is built once and refreshed on show.</summary>
    public abstract class UiScreen
    {
        public VisualElement Root { get; private set; }
        public UiRouter Router { get; private set; }
        public bool IsModal { get; protected set; }
        public bool IsVisible { get; private set; }
        protected IAppFlow App => Router.App;

        internal void Attach(UiRouter router, VisualElement layer)
        {
            Router = router;
            Root = new VisualElement();
            Root.AddToClassList("screen");
            Root.AddToClassList("screen--hidden");
            Root.style.display = DisplayStyle.None;
            if (IsModal) Root.AddToClassList("screen--backdrop");
            layer.Add(Root);
            Build(Root);
        }

        protected abstract void Build(VisualElement root);

        protected virtual void OnShow()
        {
        }

        protected virtual void OnHide()
        {
        }

        /// <summary>Android back / Escape. Return true when handled.</summary>
        public virtual bool OnBack()
        {
            return false;
        }

        public virtual void Tick(float deltaTime)
        {
        }

        internal void Show()
        {
            // Re-showing a visible screen re-runs OnShow; balance it so subscriptions are never stacked.
            if (IsVisible) OnHide();
            IsVisible = true;
            Root.style.display = DisplayStyle.Flex;
            Root.BringToFront();
            OnShow();
            Root.schedule.Execute(() => Root.RemoveFromClassList("screen--hidden")).StartingIn(16);
        }

        internal void Hide()
        {
            if (!IsVisible) return;
            IsVisible = false;
            Root.AddToClassList("screen--hidden");
            OnHide();
            Root.schedule.Execute(() =>
            {
                if (!IsVisible) Root.style.display = DisplayStyle.None;
            }).StartingIn(260);
        }
    }

    /// <summary>One full-screen screen at a time plus a stack of modals and a toast lane.</summary>
    public sealed class UiRouter
    {
        private readonly Dictionary<Type, UiScreen> _screens = new Dictionary<Type, UiScreen>();
        private readonly List<UiScreen> _modals = new List<UiScreen>();
        private readonly VisualElement _screenLayer;
        private readonly VisualElement _modalLayer;
        private readonly VisualElement _toast;
        private readonly Label _toastText;
        private readonly IconElement _toastIcon;
        private readonly Queue<KeyValuePair<IconKind, string>> _toastQueue = new Queue<KeyValuePair<IconKind, string>>();
        private float _toastTimer;
        private bool _toastShowing;

        public IAppFlow App { get; }
        public UiScreen Current { get; private set; }
        public VisualElement SafeRoot { get; }
        public event Action<UiScreen> ScreenChanged;

        public UiRouter(IAppFlow app, VisualElement safeRoot)
        {
            App = app;
            SafeRoot = safeRoot;
            _screenLayer = UiKit.El("ds-layer", safeRoot);
            _screenLayer.pickingMode = PickingMode.Ignore;
            _modalLayer = UiKit.El("ds-layer", safeRoot);
            _modalLayer.pickingMode = PickingMode.Ignore;
            _toast = UiKit.El("toast", safeRoot);
            _toast.pickingMode = PickingMode.Ignore;
            _toastIcon = new IconElement(IconKind.Trophy, Palette.Gold);
            _toastIcon.AddToClassList("icon");
            _toastIcon.style.marginRight = 18;
            _toast.Add(_toastIcon);
            _toastText = UiKit.Text("", "small light", _toast);
            _toastText.style.flexShrink = 1;
        }

        public T Register<T>(T screen) where T : UiScreen
        {
            _screens[typeof(T)] = screen;
            screen.Attach(this, screen.IsModal ? _modalLayer : _screenLayer);
            return screen;
        }

        public T Get<T>() where T : UiScreen
        {
            return _screens.TryGetValue(typeof(T), out UiScreen s) ? (T)s : null;
        }

        public T Show<T>() where T : UiScreen
        {
            T screen = Get<T>();
            if (screen == null) return null;
            if (screen.IsModal)
            {
                if (!_modals.Contains(screen)) _modals.Add(screen);
                screen.Show();
                return screen;
            }

            CloseAllModals();
            if (Current != null && Current != screen) Current.Hide();
            Current = screen;
            screen.Show();
            ScreenChanged?.Invoke(screen);
            return screen;
        }

        public void Close(UiScreen modal)
        {
            if (modal == null) return;
            _modals.Remove(modal);
            modal.Hide();
        }

        public void CloseAllModals()
        {
            for (int i = _modals.Count - 1; i >= 0; i--) _modals[i].Hide();
            _modals.Clear();
        }

        public bool AnyModal => _modals.Count > 0;
        public UiScreen TopModal => _modals.Count > 0 ? _modals[_modals.Count - 1] : null;

        public bool HandleBack()
        {
            UiScreen top = TopModal;
            if (top != null)
            {
                if (!top.OnBack()) Close(top);
                return true;
            }

            return Current != null && Current.OnBack();
        }

        public void Toast(IconKind icon, string text)
        {
            _toastQueue.Enqueue(new KeyValuePair<IconKind, string>(icon, text));
        }

        public void Tick(float deltaTime)
        {
            Current?.Tick(deltaTime);
            for (int i = 0; i < _modals.Count; i++) _modals[i].Tick(deltaTime);
            if (_toastShowing)
            {
                _toastTimer -= deltaTime;
                if (_toastTimer <= 0f)
                {
                    _toastShowing = false;
                    _toast.RemoveFromClassList("toast--shown");
                    _toastTimer = 0.4f;
                }
            }
            else if (_toastTimer > 0f)
            {
                _toastTimer -= deltaTime;
            }
            else if (_toastQueue.Count > 0)
            {
                KeyValuePair<IconKind, string> next = _toastQueue.Dequeue();
                _toastIcon.Kind = next.Key;
                _toastText.text = next.Value;
                _toast.AddToClassList("toast--shown");
                _toast.BringToFront();
                _toastShowing = true;
                _toastTimer = 2.6f;
            }
        }
    }
}
