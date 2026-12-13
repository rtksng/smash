using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace DominoSmash.UI
{
    /// <summary>
    /// Base for full-screen views and modals. <see cref="Root"/> is full-bleed (backgrounds go there);
    /// <see cref="Safe"/> is inset by the device safe area (all interactive content goes there). Whatever
    /// <see cref="Build"/> adds to <see cref="Root"/> (backgrounds, shades, scrims, glows) stays behind the content,
    /// so it is drawn under it and never takes its taps; only an <see cref="Overlay"/> goes above. Content is built
    /// once and refreshed in <see cref="OnShow"/>. Screens animate in and out; a hidden screen ignores input.
    /// </summary>
    public abstract class UiScreen
    {
        private readonly List<VisualElement> _overlays = new List<VisualElement>();
        private int _visibilityToken;

        public VisualElement Root { get; private set; }
        public VisualElement Safe { get; private set; }
        public UiRouter Router { get; private set; }
        public bool IsModal { get; protected set; }
        public bool IsVisible { get; private set; }
        protected IAppFlow App => Router.App;

        /// <summary>Modal panel that pops in and out. Full screens may leave it null.</summary>
        protected VisualElement Body { get; set; }

        /// <summary>Dimmed backdrop of a modal (tapping it does nothing unless <see cref="OnScrimTap"/> is overridden).</summary>
        protected VisualElement Scrim { get; private set; }

        internal void Attach(UiRouter router, VisualElement layer)
        {
            Router = router;
            Root = new VisualElement { name = GetType().Name, pickingMode = PickingMode.Ignore };
            Root.AddToClassList("screen");
            Root.style.display = DisplayStyle.None;
            if (IsModal)
            {
                Root.AddToClassList("screen--modal");
                Scrim = UiKit.El("scrim", Root, true);
                Scrim.RegisterCallback<ClickEvent>(_ => OnScrimTap());
            }

            Safe = UiKit.El("screen__safe", Root);
            layer.Add(Root);
            Build();
            Safe.BringToFront();
            foreach (VisualElement overlay in _overlays) overlay.BringToFront();
            router.ApplySafe(this);
        }

        protected abstract void Build();

        /// <summary>A full-bleed element drawn above the content (an aiming ring, say). It must not take input.</summary>
        protected VisualElement Overlay(string classes)
        {
            VisualElement e = UiKit.El(classes, Root);
            _overlays.Add(e);
            return e;
        }

        protected virtual void OnShow()
        {
        }

        protected virtual void OnHide()
        {
        }

        /// <summary>Entrance choreography after <see cref="OnShow"/> (default: fade, or a pop for modals).</summary>
        protected virtual void Enter()
        {
            if (IsModal)
            {
                Motion.FadeIn(Scrim, 0.2f);
                if (Body != null) Motion.Pop(Body, 0.82f, 0.34f);
                return;
            }

            Motion.FadeIn(Root, 0.22f);
        }

        protected virtual void OnScrimTap()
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
            bool wasShown = IsVisible;
            // Re-showing a visible screen re-runs OnShow; balance it so subscriptions are never stacked.
            if (wasShown) OnHide();
            IsVisible = true;
            _visibilityToken++;
            Root.SetEnabled(true);
            Root.style.display = DisplayStyle.Flex;
            Root.BringToFront();
            OnShow();
            if (wasShown) return;
            Motion.Kill(Root);
            Root.style.opacity = 1f;
            Enter();
        }

        internal void Hide()
        {
            if (!IsVisible) return;
            IsVisible = false;
            Root.SetEnabled(false);
            OnHide();
            int token = ++_visibilityToken;
            Action done = () =>
            {
                if (token == _visibilityToken && !IsVisible) Root.style.display = DisplayStyle.None;
            };
            if (IsModal)
            {
                if (Body != null)
                {
                    Motion.Kill(Body);
                    Motion.Play(Body, Motion.CurrentScale(Body), 0.9f, 0.14f, Ease.InQuad, Motion.SetScale);
                    Motion.Play(Body, Motion.CurrentOpacity(Body), 0f, 0.14f, Ease.InQuad, Motion.SetOpacity);
                }

                Motion.FadeOut(Scrim, 0.18f, done);
                return;
            }

            Motion.FadeOut(Root, 0.18f, done);
        }

        /// <summary>Slides elements up into place one after another (headers, cards, buttons).</summary>
        protected static void Cascade(float startDelay, float step, params VisualElement[] elements)
        {
            for (int i = 0; i < elements.Length; i++)
            {
                if (elements[i] == null) continue;
                Motion.SlideIn(elements[i], new Vector2(0f, 60f), 0.32f, startDelay + step * i);
            }
        }
    }

    /// <summary>
    /// One full screen at a time, a stack of modals, a toast lane, a particle layer and a domino wipe for big scene
    /// changes. Ticks the tween engine and particles with unscaled time.
    /// </summary>
    public sealed class UiRouter
    {
        private const int WipeColumns = 5;

        private readonly Dictionary<Type, UiScreen> _screens = new Dictionary<Type, UiScreen>();
        private readonly List<UiScreen> _ordered = new List<UiScreen>();
        private readonly List<UiScreen> _modals = new List<UiScreen>();
        private readonly VisualElement _root;
        private readonly VisualElement _screenLayer;
        private readonly VisualElement _modalLayer;
        private readonly VisualElement _toastLane;
        private readonly VisualElement _toast;
        private readonly IconView _toastIcon;
        private readonly Label _toastText;
        private readonly Queue<KeyValuePair<IconKind, string>> _toastQueue = new Queue<KeyValuePair<IconKind, string>>();
        private readonly VisualElement _wipeLayer;
        private readonly VisualElement[] _wipe = new VisualElement[WipeColumns];
        private float _toastTimer;
        private bool _toastShowing;
        private Vector4 _safe;
        private int _wipeStage; // 0 idle, 1 covering, 2 covered (run midpoint), 3 waiting a frame, 4 revealing
        private int _wipeFrames;
        private Action _wipeMidpoint;
        private int _wipeArrived;

        public IAppFlow App { get; }
        public UiScreen Current { get; private set; }
        public UiFx Fx { get; }
        public event Action<UiScreen> ScreenChanged;

        public UiRouter(IAppFlow app, VisualElement root)
        {
            App = app;
            _root = root;
            _screenLayer = UiKit.El("ds-layer", root);
            _modalLayer = UiKit.El("ds-layer", root);
            var fxLayer = UiKit.El("ds-layer ds-layer--fx", root);
            Fx = new UiFx(fxLayer);
            _toastLane = UiKit.El("ds-layer ds-toast-lane", root);
            _toast = UiKit.El("ds-toast", _toastLane);
            _toast.Add(new SkinLayer("plate_night_pill"));
            _toastIcon = new IconView("icon_trophy");
            _toastIcon.AddToClassList("ds-toast__icon");
            _toast.Add(_toastIcon);
            _toastText = UiKit.Text("", "ds-toast__text", _toast);
            _toast.style.display = DisplayStyle.None;
            _wipeLayer = UiKit.El("ds-layer ds-wipe", root);
            BuildWipe();
        }

        public T Register<T>(T screen) where T : UiScreen
        {
            _screens[typeof(T)] = screen;
            _ordered.Add(screen);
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
                _modals.Remove(screen);
                _modals.Add(screen);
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
        public bool IsWiping => _wipeStage != 0;

        public bool HandleBack()
        {
            if (_wipeStage != 0) return true;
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

        // ------------------------------------------------------------------ safe area

        /// <summary>Safe-area insets in panel pixels (left, top, right, bottom).</summary>
        public void SetSafeInsets(float left, float top, float right, float bottom)
        {
            _safe = new Vector4(left, top, right, bottom);
            for (int i = 0; i < _ordered.Count; i++) ApplySafe(_ordered[i]);
            _toastLane.style.paddingTop = top;
        }

        public Vector4 SafeInsets => _safe;

        internal void ApplySafe(UiScreen screen)
        {
            if (screen.Safe == null) return;
            screen.Safe.style.paddingLeft = _safe.x;
            screen.Safe.style.paddingTop = _safe.y;
            screen.Safe.style.paddingRight = _safe.z;
            screen.Safe.style.paddingBottom = _safe.w;
        }

        // ------------------------------------------------------------------ wipe

        /// <summary>
        /// Covers the screen with falling domino slabs, runs <paramref name="midpoint"/> while covered (loading a
        /// level hitches there, unseen), then reveals. With Reduce Motion it is a quick fade.
        /// </summary>
        public void Wipe(Action midpoint)
        {
            if (_wipeStage != 0)
            {
                // Already covering or covered: chain the new work onto the current wipe.
                Action previous = _wipeMidpoint;
                _wipeMidpoint = () =>
                {
                    previous?.Invoke();
                    midpoint?.Invoke();
                };
                if (_wipeStage >= 3) midpoint?.Invoke();
                return;
            }

            _wipeMidpoint = midpoint;
            _wipeStage = 1;
            _wipeArrived = 0;
            _wipeLayer.style.display = DisplayStyle.Flex;
            _wipeLayer.BringToFront();
            float height = Mathf.Max(800f, _root.resolvedStyle.height);
            for (int i = 0; i < WipeColumns; i++)
            {
                VisualElement col = _wipe[i];
                Motion.Kill(col);
                col.style.opacity = 1f;
                if (Motion.Reduced)
                {
                    col.style.translate = new Translate(0f, 0f);
                    Motion.Play(col, 0f, 1f, 0.16f, Ease.OutQuad, Motion.SetOpacity, 0f, OnWipeArrived);
                    continue;
                }

                float delay = 0.035f * (i % 2 == 0 ? i : WipeColumns - i);
                Motion.Play(col, -height * 1.1f, 0f, 0.3f, Ease.OutCubic, Motion.SetY, delay, OnWipeArrived);
            }

            App.PlaySfx("whoosh");
        }

        private void OnWipeArrived()
        {
            _wipeArrived++;
            if (_wipeArrived >= WipeColumns && _wipeStage == 1)
            {
                _wipeStage = 2;
                _wipeFrames = 0;
            }
        }

        private void TickWipe()
        {
            switch (_wipeStage)
            {
                case 2:
                    // Let one frame render fully covered before doing heavy work.
                    if (++_wipeFrames < 2) return;
                    _wipeStage = 3;
                    _wipeFrames = 0;
                    Action midpoint = _wipeMidpoint;
                    _wipeMidpoint = null;
                    midpoint?.Invoke();
                    break;
                case 3:
                    if (++_wipeFrames < 2) return;
                    _wipeStage = 4;
                    _wipeArrived = 0;
                    float height = Mathf.Max(800f, _root.resolvedStyle.height);
                    for (int i = 0; i < WipeColumns; i++)
                    {
                        VisualElement col = _wipe[i];
                        if (Motion.Reduced)
                        {
                            Motion.Play(col, 1f, 0f, 0.2f, Ease.InQuad, Motion.SetOpacity, 0f, OnRevealed);
                            continue;
                        }

                        float delay = 0.04f * i;
                        Motion.Play(col, 0f, height * 1.1f, 0.34f, Ease.InCubic, Motion.SetY, delay, OnRevealed);
                    }

                    break;
            }
        }

        private void OnRevealed()
        {
            _wipeArrived++;
            if (_wipeArrived < WipeColumns) return;
            _wipeStage = 0;
            _wipeLayer.style.display = DisplayStyle.None;
        }

        private void BuildWipe()
        {
            _wipeLayer.pickingMode = PickingMode.Position;
            _wipeLayer.style.display = DisplayStyle.None;
            // Each column is a domino standing on its end: two halves with pips.
            int[,] pips = { { 2, 5 }, { 6, 1 }, { 3, 4 }, { 5, 2 }, { 1, 6 } };
            for (int i = 0; i < WipeColumns; i++)
            {
                var col = UiKit.El("ds-wipe__col", _wipeLayer);
                col.style.left = Length.Percent(100f / WipeColumns * i);
                col.style.width = Length.Percent(100f / WipeColumns);
                col.usageHints = UsageHints.DynamicTransform;
                var face = UiKit.El("ds-wipe__face", col);
                AddPips(UiKit.El("ds-wipe__half", face), pips[i, 0]);
                UiKit.El("ds-wipe__bar", face);
                AddPips(UiKit.El("ds-wipe__half", face), pips[i, 1]);
                _wipe[i] = col;
            }
        }

        private static void AddPips(VisualElement half, int count)
        {
            // 3 x 3 grid positions, standard domino layouts.
            bool[] on = new bool[9];
            switch (count)
            {
                case 1: on[4] = true; break;
                case 2: on[0] = on[8] = true; break;
                case 3: on[0] = on[4] = on[8] = true; break;
                case 4: on[0] = on[2] = on[6] = on[8] = true; break;
                case 5: on[0] = on[2] = on[4] = on[6] = on[8] = true; break;
                default: on[0] = on[2] = on[3] = on[5] = on[6] = on[8] = true; break;
            }

            for (int row = 0; row < 3; row++)
            {
                var r = UiKit.El("ds-wipe__row", half);
                for (int c = 0; c < 3; c++)
                {
                    var cell = UiKit.El("ds-wipe__cell", r);
                    if (on[row * 3 + c]) UiKit.El("ds-wipe__pip", cell);
                }
            }
        }

        // ------------------------------------------------------------------ tick

        public void Tick(float deltaTime)
        {
            Motion.Tick(deltaTime);
            Fx.Tick(deltaTime);
            TickWipe();
            Current?.Tick(deltaTime);
            for (int i = 0; i < _modals.Count; i++) _modals[i].Tick(deltaTime);
            TickToast(deltaTime);
        }

        private void TickToast(float deltaTime)
        {
            if (_toastShowing)
            {
                _toastTimer -= deltaTime;
                if (_toastTimer > 0f) return;
                _toastShowing = false;
                _toastTimer = 0.35f;
                Motion.Kill(_toast);
                Motion.Play(_toast, Motion.CurrentY(_toast), -240f, 0.26f, Ease.InBack, Motion.SetY);
                Motion.Play(_toast, 1f, 0f, 0.26f, Ease.InQuad, Motion.SetOpacity, 0f, () => _toast.style.display = DisplayStyle.None);
                return;
            }

            if (_toastTimer > 0f)
            {
                _toastTimer -= deltaTime;
                return;
            }

            if (_toastQueue.Count == 0) return;
            KeyValuePair<IconKind, string> next = _toastQueue.Dequeue();
            _toastIcon.Set(Icons.Colored(next.Key));
            _toastText.text = next.Value;
            _toast.style.display = DisplayStyle.Flex;
            _toastLane.BringToFront();
            _wipeLayer.BringToFront();
            Motion.Kill(_toast);
            Motion.Play(_toast, -240f, 0f, 0.38f, Ease.OutBack, Motion.SetY);
            Motion.Play(_toast, 0f, 1f, 0.16f, Ease.OutQuad, Motion.SetOpacity);
            _toastShowing = true;
            _toastTimer = 2.2f + Mathf.Min(1.6f, next.Value.Length * 0.02f);
        }
    }
}
