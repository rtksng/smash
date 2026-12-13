using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace DominoSmash.UI
{
    /// <summary>
    /// Checks the layout of what is on screen, the way a player meets it: every tappable control sits inside the safe
    /// area (clear of notches and home indicators), takes taps across a full touch area, and does not cover another
    /// tappable; text fits its box. Only the top layer is checked (an open modal covers the screen beneath it).
    /// Touch areas are checked by tapping: the panel is asked what it picks at the corners and edge midpoints of the
    /// area a finger needs (at least <see cref="MinTouch"/> on each side, centred on the control), and every answer
    /// must be the control (and the control must accept a press ending there), or the row that operates it. A
    /// control inside a scroll view that is not fully in view is checked by its touch area's size instead.
    /// Used by the layout tests and the screen tour; run it once enter animations have settled.
    /// </summary>
    public static class LayoutAudit
    {
        /// <summary>Smallest tap target side in layout units (1080-wide reference): about 44 pt on a phone (design system).</summary>
        public const float MinTouch = TouchArea.Min;

        private const float Slack = 1.5f;

        /// <summary>How far inside the touch area's edge the test taps land.</summary>
        private const float ProbeInset = 3f;

        public static List<string> Check(UiRouter router)
        {
            var issues = new List<string>();
            UiScreen top = router.TopModal ?? router.Current;
            if (top == null || top.Root?.panel == null) return issues;

            Rect panel = top.Root.panel.visualTree.worldBound;
            Vector4 inset = router.SafeInsets;
            Rect safe = Rect.MinMaxRect(panel.xMin + inset.x, panel.yMin + inset.y, panel.xMax - inset.z, panel.yMax - inset.w);
            string screen = top.GetType().Name;

            var tappables = new List<VisualElement>();
            var scrolled = new HashSet<VisualElement>();
            Collect(top.Root, tappables, scrolled, issues, screen, safe, null);
            foreach (VisualElement t in tappables) CheckTouch(top.Root.panel, panel, t, scrolled.Contains(t), issues, screen);
            for (int i = 0; i < tappables.Count; i++)
            {
                for (int j = i + 1; j < tappables.Count; j++)
                {
                    VisualElement a = tappables[i], b = tappables[j];
                    if (a.Contains(b) || b.Contains(a)) continue;
                    Rect ra = a.worldBound, rb = b.worldBound;
                    float overlap = Mathf.Max(0f, Mathf.Min(ra.xMax, rb.xMax) - Mathf.Max(ra.xMin, rb.xMin)) *
                                    Mathf.Max(0f, Mathf.Min(ra.yMax, rb.yMax) - Mathf.Max(ra.yMin, rb.yMin));
                    float smaller = Mathf.Min(ra.width * ra.height, rb.width * rb.height);
                    if (smaller > 1f && overlap / smaller > 0.15f) issues.Add(screen + ": " + Describe(a) + " overlaps " + Describe(b));
                }
            }

            return issues;
        }

        private static void Collect(VisualElement e, List<VisualElement> tappables, HashSet<VisualElement> scrolled, List<string> issues, string screen, Rect safe,
            ScrollView scroll)
        {
            if (!Shown(e)) return;
            if (e is ScrollView sv) scroll = sv;
            bool inScroll = scroll != null;
            Rect r = e.worldBound;
            if (IsTappable(e))
            {
                tappables.Add(e);
                if (inScroll && !Inside(Need(e), scroll.contentViewport.worldBound)) scrolled.Add(e);
                if (!inScroll && !Inside(r, safe)) issues.Add(screen + ": " + Describe(e) + " reaches outside the safe area " + Describe(safe));
            }

            if (e is Label label && !string.IsNullOrEmpty(label.text) && r.width > 0f)
            {
                if (!inScroll && !Inside(r, safe)) issues.Add(screen + ": text \"" + Short(label.text) + "\" reaches outside the safe area");
                Rect box = label.contentRect;
                if (label.resolvedStyle.whiteSpace == WhiteSpace.NoWrap)
                {
                    Vector2 size = label.MeasureTextSize(label.text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined);
                    if (size.x > box.width + 2f) issues.Add(screen + ": text \"" + Short(label.text) + "\" is cut off (" + Mathf.RoundToInt(size.x) + " > " + Mathf.RoundToInt(box.width) + ")");
                }
                else
                {
                    // One unit of slack: a label laid out to fit its text exactly can re-measure a hair wider at
                    // fractional scales and wrap in the measurement only.
                    Vector2 size = label.MeasureTextSize(label.text, box.width + 1f, VisualElement.MeasureMode.Exactly, 0f, VisualElement.MeasureMode.Undefined);
                    if (size.y > box.height + 2f) issues.Add(screen + ": text \"" + Short(label.text) + "\" does not fit its box (" + Mathf.RoundToInt(size.y) + " > " + Mathf.RoundToInt(box.height) + ")");
                }
            }

            for (int i = 0; i < e.hierarchy.childCount; i++) Collect(e.hierarchy[i], tappables, scrolled, issues, screen, safe, scroll);
        }

        /// <summary>The area a finger needs: at least <see cref="MinTouch"/> on each side, centred on the control.</summary>
        private static Rect Need(VisualElement e)
        {
            Rect r = e.worldBound;
            float w = Mathf.Max(r.width, MinTouch), h = Mathf.Max(r.height, MinTouch);
            return new Rect(r.center.x - w * 0.5f, r.center.y - h * 0.5f, w, h);
        }

        private static void CheckTouch(IPanel panel, Rect screenRect, VisualElement control, bool outOfView, List<string> issues, string screen)
        {
            // A slider is dragged along its length; its knob is not a tap target.
            if (control is DsSlider) return;
            VisualElement row = OperatingRow(control);
            if (outOfView)
            {
                // Scrolled partly out of view: judge the touch area by its size.
                Rect area = row != null ? row.worldBound : control is DsButton || control is DsToggle ? World(control, TouchArea.Local(control)) : control.worldBound;
                if (area.width < MinTouch - Slack || area.height < MinTouch - Slack) issues.Add(screen + ": " + Describe(control) + " has a small touch area " + Describe(area));
                return;
            }

            // A finger cannot reach past the screen's edge: only the part of the area on screen is tapped.
            Rect full = Need(control);
            Rect need = Rect.MinMaxRect(Mathf.Max(full.xMin, screenRect.xMin), Mathf.Max(full.yMin, screenRect.yMin),
                Mathf.Min(full.xMax, screenRect.xMax), Mathf.Min(full.yMax, screenRect.yMax));
            if (need.width < ProbeInset * 2f || need.height < ProbeInset * 2f)
            {
                issues.Add(screen + ": " + Describe(control) + " is off screen");
                return;
            }

            float x0 = need.xMin + ProbeInset, x1 = need.center.x, x2 = need.xMax - ProbeInset;
            float y0 = need.yMin + ProbeInset, y1 = need.center.y, y2 = need.yMax - ProbeInset;
            Vector2[] probes =
            {
                new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x2, y0), new Vector2(x2, y1),
                new Vector2(x2, y2), new Vector2(x1, y2), new Vector2(x0, y2), new Vector2(x0, y1)
            };
            foreach (Vector2 p in probes)
            {
                VisualElement hit = panel.Pick(p);
                if (Takes(control, row, hit, p)) continue;
                issues.Add(screen + ": " + Describe(control) + " misses taps at (" + Mathf.RoundToInt(p.x) + "," + Mathf.RoundToInt(p.y) + ")" +
                           (hit != null ? ", where " + Describe(hit) + " takes them" : ""));
                return;
            }
        }

        private static bool Takes(VisualElement control, VisualElement row, VisualElement hit, Vector2 worldPoint)
        {
            if (hit == null) return false;
            // The press must also end inside the control for a click to count.
            if (hit == control || control.Contains(hit)) return control.ContainsPoint(control.WorldToLocal(worldPoint));
            return row != null && (hit == row || row.Contains(hit));
        }

        /// <summary>The row whose whole area operates this control (<see cref="TouchArea.Row"/>), if any.</summary>
        private static VisualElement OperatingRow(VisualElement control)
        {
            for (VisualElement a = control.parent; a != null; a = a.parent)
            {
                if (a.ClassListContains(TouchArea.RowClass)) return a;
            }

            return null;
        }

        private static Rect World(VisualElement e, Rect local)
        {
            Vector2 min = e.LocalToWorld(local.min), max = e.LocalToWorld(local.max);
            return Rect.MinMaxRect(Mathf.Min(min.x, max.x), Mathf.Min(min.y, max.y), Mathf.Max(min.x, max.x), Mathf.Max(min.y, max.y));
        }

        private static bool IsTappable(VisualElement e)
        {
            return e is Button || e is DsToggle || e is DsSlider || e.ClassListContains(UiKit.PressableClass);
        }

        private static bool Shown(VisualElement e)
        {
            IResolvedStyle s = e.resolvedStyle;
            return s.display != DisplayStyle.None && s.visibility == Visibility.Visible && s.opacity > 0.05f;
        }

        private static bool Inside(Rect r, Rect safe)
        {
            return r.xMin >= safe.xMin - Slack && r.yMin >= safe.yMin - Slack && r.xMax <= safe.xMax + Slack && r.yMax <= safe.yMax + Slack;
        }

        private static string Describe(VisualElement e)
        {
            string name = !string.IsNullOrEmpty(e.name) ? "#" + e.name : e.GetType().Name;
            foreach (string c in e.GetClasses())
            {
                name += "." + c;
                break;
            }

            string text = e is TextElement t && !string.IsNullOrEmpty(t.text) ? " \"" + Short(t.text) + "\"" : FirstText(e);
            return name + text + " " + Describe(e.worldBound);
        }

        private static string FirstText(VisualElement e)
        {
            var labels = e.Query<Label>().ToList();
            foreach (Label l in labels)
            {
                if (!string.IsNullOrEmpty(l.text)) return " \"" + Short(l.text) + "\"";
            }

            return "";
        }

        private static string Describe(Rect r)
        {
            return "[" + Mathf.RoundToInt(r.xMin) + "," + Mathf.RoundToInt(r.yMin) + " " + Mathf.RoundToInt(r.width) + "x" + Mathf.RoundToInt(r.height) + "]";
        }

        private static string Short(string text)
        {
            text = text.Replace("\n", " ");
            return text.Length > 28 ? text.Substring(0, 27) + "…" : text;
        }
    }
}
