using System;
using DominoSmash.Core;
using DominoSmash.Gameplay;
using DominoSmash.Levels;
using DominoSmash.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace DominoSmash.UI
{
    public static class PlayModes
    {
        public const string Campaign = "campaign";
        public const string Daily = "daily";
        public const string Endless = "endless";

        /// <summary>A level played outside the campaign (level editor, QA): nothing is recorded.</summary>
        public const string Custom = "custom";
    }

    /// <summary>What is being played right now (owned by the app, read by the UI).</summary>
    public sealed class PlayContext
    {
        public string Mode = PlayModes.Campaign;
        public string LevelId;
        public LevelDefinition Level;
        public int WorldNumber;
        public int IndexInWorld;
        public int Attempt;
        public int FailStreak;
        public ChallengeModifier Modifier;
        public EndlessRun Endless;
        public AttemptResult LastResult;
        public LevelReward LastReward;
        public int LastBonusCoins;
        public int LastEndlessGain;
        public bool HintUsed;
        /// <summary>Overrides the failure reason text (e.g. a challenge rule that was not met).</summary>
        public string FailNote;
        public string WorldName = "";
        /// <summary>The level is built and held behind the level-start card until the player taps Play.</summary>
        public bool AwaitingStart;

        public string Title
        {
            get
            {
                if (Mode == PlayModes.Daily) return "Daily Challenge";
                if (Mode == PlayModes.Endless) return "Depth " + ((Endless?.Depth ?? 0) + 1);
                if (Mode == PlayModes.Custom) return Level != null ? Level.name : "Test level";
                return "Level " + WorldNumber + "-" + IndexInWorld;
            }
        }
    }

    /// <summary>Everything the UI can ask the app to do. Implemented by the composition root.</summary>
    public interface IAppFlow
    {
        MetaGame Meta { get; }
        LevelCatalog Catalog { get; }
        ILevelRepository Levels { get; }
        LevelSession Session { get; }
        IStoreService Store { get; }
        IAdsService Ads { get; }
        PlayContext Play { get; }
        EventBus Bus { get; }
        string VersionLabel { get; }

        void PlayCampaignLevel(string levelId);
        void PlayDailyChallenge();
        void StartEndless();
        void ContinueEndless();
        void ReviveEndless();
        void EndEndless();
        void RetryLevel();
        void NextLevel();
        void SetPaused(bool paused);
        void ExitToHome();
        void Fire();

        /// <summary>Releases a level held behind the level-start card (boosters chosen there stay armed).</summary>
        void ConfirmLevelStart();

        bool ToggleBooster(string boosterId);
        bool IsBoosterArmed(string boosterId);
        bool CanUseHint { get; }
        void UseHint();
        void ApplySettings();
        void SetConsent(bool analytics, bool crashReports, bool personalizedAds);
        bool BuyBoosterWithCoins(string boosterId);
        void BuyProduct(string productId, Action<PurchaseResult> done);
        void RestorePurchases(Action<bool> done);
        void WatchRewardedAd(string placement, Action<bool> done);
        void ResetProgress();
        void PlaySfx(string id);
    }

    /// <summary>Hosts the UI Toolkit document, applies the safe area and routes the platform back button.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class UiController : MonoBehaviour
    {
        private UIDocument _document;
        private Rect _lastSafeArea;
        private Vector2Int _lastScreen;
        private readonly SubscriptionBag _subscriptions = new SubscriptionBag();

        public UiRouter Router { get; private set; }
        public IAppFlow App { get; private set; }
        public VisualElement Root => _document != null ? _document.rootVisualElement : null;

        public void Initialize(IAppFlow app, PanelSettings panelSettings, StyleSheet styleSheet)
        {
            App = app;
            _document = GetComponent<UIDocument>();
            _document.panelSettings = panelSettings;
            VisualElement root = _document.rootVisualElement;
            root.Clear();
            if (styleSheet != null) root.styleSheets.Add(styleSheet);
            root.AddToClassList("ds-root");
            root.pickingMode = PickingMode.Ignore;
            UiKit.Feedback = id => app.PlaySfx(id);
            Motion.Clear();
            Router = new UiRouter(app, root);
            Router.Register(new SplashScreen());
            Router.Register(new ConsentScreen());
            Router.Register(new HomeScreen());
            Router.Register(new WorldMapScreen());
            Router.Register(new LevelSelectScreen());
            Router.Register(new HudScreen());
            Router.Register(new VictoryScreen());
            Router.Register(new FailureScreen());
            Router.Register(new SettingsScreen());
            Router.Register(new ShopScreen());
            Router.Register(new AchievementsScreen());
            Router.Register(new CreditsScreen());
            Router.Register(new EndlessSummaryScreen());
            Router.Register(new PauseModal());
            Router.Register(new LevelStartModal());
            Router.Register(new LevelInfoModal());
            Router.Register(new DailyRewardModal());
            Router.Register(new ConfirmModal());
            Router.Register(new SimulatedAdModal());
            ApplyAccessibilityClasses();
            ApplySafeArea();
            root.RegisterCallback<GeometryChangedEvent>(_ => ApplySafeArea());

            _subscriptions.Add(app.Bus.Subscribe<AchievementUnlocked>(e => Router.Toast(IconKind.Trophy, "Achievement unlocked: " + e.Title)));
            _subscriptions.Add(app.Bus.Subscribe<PurchaseGranted>(e =>
            {
                ProductDef def = ProductCatalog.Get(e.ProductId);
                Router.Toast(IconKind.Bag, (def != null ? def.Title : e.ProductId) + " added. Thank you!");
            }));
        }

        public void ApplyAccessibilityClasses()
        {
            if (Root == null || App?.Meta == null) return;
            GameSettings s = App.Meta.Data.settings;
            Root.EnableInClassList("high-contrast", s.highContrastAim);
            Root.EnableInClassList("large-text", s.largeText);
            Motion.Reduced = s.reducedMotion;
        }

        /// <summary>True when a screen position (Input System: origin bottom-left) is over interactive UI.</summary>
        public bool IsPointerOverUi(Vector2 screenPosition)
        {
            if (_document == null || _document.rootVisualElement?.panel == null) return false;
            if (Router != null && Router.IsWiping) return true;
            IPanel panel = _document.rootVisualElement.panel;
            Vector2 panelPosition = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screenPosition.x, Screen.height - screenPosition.y));
            VisualElement picked = panel.Pick(panelPosition);
            return picked != null && picked.pickingMode == PickingMode.Position && picked != _document.rootVisualElement;
        }

        /// <summary>Converts an Input System screen position (origin bottom-left) to panel coordinates.</summary>
        public Vector2 ScreenToPanel(Vector2 screenPosition)
        {
            IPanel panel = _document != null ? _document.rootVisualElement?.panel : null;
            return panel == null ? screenPosition : RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screenPosition.x, Screen.height - screenPosition.y));
        }

        /// <summary>
        /// Testing only: a safe area in screen pixels used instead of the device's (null: the device's own), so desktop
        /// screenshot runs and tests can show notch and home-indicator layouts.
        /// </summary>
        public static Rect? SafeAreaOverride;

        private void ApplySafeArea()
        {
            if (Router == null || _document.rootVisualElement.panel == null) return;
            Rect safe = SafeAreaOverride ?? Screen.safeArea;
            _lastSafeArea = safe;
            _lastScreen = new Vector2Int(Screen.width, Screen.height);
            IPanel panel = _document.rootVisualElement.panel;
            Vector2 topLeft = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(safe.xMin, Screen.height - safe.yMax));
            Vector2 bottomRight = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(safe.xMax, Screen.height - safe.yMin));
            Vector2 full = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(Screen.width, Screen.height));
            Router.SetSafeInsets(Mathf.Max(0f, topLeft.x), Mathf.Max(0f, topLeft.y), Mathf.Max(0f, full.x - bottomRight.x), Mathf.Max(0f, full.y - bottomRight.y));
        }

        private void Update()
        {
            if (Router == null) return;
            Rect safe = SafeAreaOverride ?? Screen.safeArea;
            if (safe != _lastSafeArea || Screen.width != _lastScreen.x || Screen.height != _lastScreen.y) ApplySafeArea();
            Router.Tick(Time.unscaledDeltaTime);
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Router.HandleBack();
        }

        private void OnDestroy()
        {
            _subscriptions.Dispose();
        }
    }
}
