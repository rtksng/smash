using System.Collections;
using System.Collections.Generic;
using System.IO;
using DominoSmash.Core;
using DominoSmash.Gameplay;
using DominoSmash.Levels;
using DominoSmash.Meta;
using DominoSmash.Physics;
using DominoSmash.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace DominoSmash.App
{
    /// <summary>
    /// Composition root: the only place that creates services and wires them together. Everything else receives its
    /// dependencies explicitly (constructors, Initialize methods or <see cref="GameplayDependencies"/>).
    /// Boot: diagnostics → save → content (Addressables) → meta-game → monetization stand-ins → world → menus.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed partial class AppRoot : MonoBehaviour, IAppFlow
    {
        [SerializeField] private AppConfig _config;

        private EventBus _bus;
        private CrashReporter _crash;
        private SaveSystem _save;
        private AnalyticsService _analytics;
        private MetaGame _meta;
        private JsonLevelRepository _levels;
        private IAdsService _ads;
        private IStoreService _store;
        private readonly QualityManager _quality = new QualityManager();
        private readonly PlayContext _play = new PlayContext();
        private readonly SubscriptionBag _subscriptions = new SubscriptionBag();

        private Camera _camera;
        private CameraDirector _cameraDirector;
        private UniversalAdditionalCameraData _cameraData;
        private Light _sun;
        private Volume _postVolume;
        private LevelSession _session;
        private AudioService _audio;
        private VfxService _vfx;
        private TimeController _time;
        private IHaptics _haptics;
        private MeshCache _meshes;
        private TrajectoryView _trajectory;
        private ThemeDresser _dresser;
        private GameplayDependencies _deps;
        private UiController _ui;
        private bool _booted;

        public AppConfig Config => _config;
        public MetaGame Meta => _meta;
        public LevelCatalog Catalog => _levels != null ? _levels.Catalog : null;
        public ILevelRepository Levels => _levels;
        public LevelSession Session => _session;
        public IStoreService Store => _store;
        public IAdsService Ads => _ads;
        public PlayContext Play => _play;
        public EventBus Bus => _bus;
        public QualityManager Quality => _quality;
        public UiController Ui => _ui;
        public bool IsBooted => _booted;

        public string VersionLabel
        {
            get
            {
                string label = "v" + Application.version;
                if (_config != null && !string.IsNullOrEmpty(_config.VersionSuffix)) label += " " + _config.VersionSuffix;
                if (_store != null && _store.IsSimulated) label += " · test store";
                return label;
            }
        }

        private void Awake()
        {
#if SMASH_PREVIEW
            if (!Application.isBatchMode && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-movie") < 0)
            {
                int height = Mathf.Clamp(Screen.currentResolution.height - 120, 560, 1080);
                Screen.SetResolution(height * 9 / 16, height, FullScreenMode.Windowed);
            }
            else
            {
                Application.runInBackground = true;
                DataRootOverride = Path.Combine(Application.dataPath, "../QA");
            }
#endif
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
            Layers.Resolve();
            PhysicsSetup.Apply(-15f);
            PhysicsSetup.ConfigureLayerMatrix();

            _bus = new EventBus();
            _crash = new CrashReporter(Path.Combine(DataRoot, "diagnostics"));
            if (_crash.PreviousSessionEndedUncleanly) _crash.Breadcrumb("previous session ended without a clean shutdown");
            _save = new SaveSystem(new FileSaveStorage(Path.Combine(DataRoot, "save")));
            _save.WriteFailed += error => Log.Error("Save", error);
            _save.Load();
            _analytics = new AnalyticsService();
            _analytics.AddSink(new LocalFileAnalyticsSink(Path.Combine(DataRoot, "analytics")));
        }

        private IEnumerator Start()
        {
            if (_config == null || _config.Panel == null)
            {
                Log.Error("App", "AppRoot has no AppConfig (or PanelSettings). Run Domino Smash > Setup > Generate Assets.");
                yield break;
            }

            BuildWorld();
            BuildUi();
            var splash = _ui.Router.Show<DominoSmash.UI.SplashScreen>();
            splash.SetProgress(0.05f, "Loading levels…");
            float shownAt = Time.unscaledTime;
            yield return null;

            var loader = new LevelContentLoader();
            IEnumerator loading = loader.Load(_config.CatalogAddress, _config.LevelLabel);
            while (loading.MoveNext())
            {
                splash.SetProgress(0.05f + 0.8f * loader.Progress, null);
                yield return loading.Current;
            }

            if (loader.Error != null)
            {
                Log.Error("Content", loader.Error);
                splash.SetProgress(0f, "Could not load the levels.\nPlease reinstall or update the game.");
                yield break;
            }

            _levels = loader.Repository;
            splash.SetProgress(0.9f, "Preparing…");
            yield return null;

            _meta = new MetaGame(_save, _levels.Catalog, _bus, SystemClock.Instance, _analytics);
            _crash.SetConsent(_meta.Data.consent.answered && _meta.Data.consent.crashReports);
            CreateMonetization();
            _quality.Initialize();
            _quality.Changed += OnQualityChanged;
            ApplySettings();
            SubscribeEvents();
            _booted = true;

            ShowBackdrop();
            splash.SetProgress(1f, "");
            float wait = 0.8f - (Time.unscaledTime - shownAt);
            if (wait > 0f) yield return new WaitForSecondsRealtime(wait);

            PlayMusic(0);
#if SMASH_PREVIEW
            if (Application.isBatchMode || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-movie") >= 0)
            {
                yield return PreviewRun();
                yield break;
            }
#endif
            if (TryDevLaunch()) yield break;
            if (_meta.NeedsConsent)
            {
                _ui.Router.Get<ConsentScreen>().Completed = GoHome;
                _ui.Router.Show<ConsentScreen>();
            }
            else
            {
                GoHome();
            }
        }

        private void BuildWorld()
        {
            VisualLibrary visuals = _config.Visuals;
            _meshes = new MeshCache();

            var cameraGo = new GameObject("Main Camera") { tag = "MainCamera" };
            cameraGo.transform.SetParent(transform, false);
            _camera = cameraGo.AddComponent<Camera>();
            _camera.nearClipPlane = 0.1f;
            _camera.farClipPlane = 900f;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Palette.Cream;
            _camera.allowMSAA = true;
            _cameraData = _camera.GetUniversalAdditionalCameraData();
            cameraGo.AddComponent<AudioListener>();
            _cameraDirector = cameraGo.AddComponent<CameraDirector>();
            _cameraDirector.Camera = _camera;

            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(transform, false);
            _sun = sunGo.AddComponent<Light>();
            _sun.type = LightType.Directional;
            _sun.shadows = LightShadows.Soft;
            _sun.shadowStrength = 0.7f;
            _sun.shadowBias = 0.04f;
            _sun.shadowNormalBias = 0.3f;
            RenderSettings.sun = _sun;

            _postVolume = CreatePostProcessing();

            // Levels are not built here: every attempt gets its own physics scene (see LevelSession).
            var world = new GameObject("World").transform;
            world.SetParent(transform, false);

            var services = new GameObject("Services");
            services.transform.SetParent(transform, false);
            _time = services.AddComponent<TimeController>();
            _audio = services.AddComponent<AudioService>();
            _audio.Initialize(_config.Audio);
            _vfx = new GameObject("VFX").AddComponent<VfxService>();
            _vfx.transform.SetParent(world, false);
            _vfx.Initialize(visuals != null ? visuals.Particle : null);
            _dresser = new GameObject("Theme").AddComponent<ThemeDresser>();
            _dresser.transform.SetParent(world, false);
            _trajectory = new GameObject("Trajectory").AddComponent<TrajectoryView>();
            _trajectory.transform.SetParent(world, false);
            _trajectory.Initialize(visuals != null ? visuals.AimLine : null, visuals != null ? visuals.AimMarker : null, _meshes);
            _trajectory.ViewCamera = _camera;
            ProjectileFactory.TrailMaterial = visuals != null ? visuals.Trail : null;
            _haptics = HapticsFactory.Create();

            _session = new GameObject("Session").AddComponent<LevelSession>();
            _session.transform.SetParent(transform, false);
            _deps = new GameplayDependencies
            {
                Bus = _bus,
                Visuals = visuals,
                Meshes = _meshes,
                Camera = _cameraDirector,
                Trajectory = _trajectory,
                Vfx = _vfx,
                Audio = _audio,
                Haptics = _haptics,
                Time = _time,
                Dresser = _dresser,
                Sun = _sun,
                IsOverUi = position => _ui != null && _ui.IsPointerOverUi(position),
                Decorations = true
            };
            _session.Initialize(_deps);
        }

        private Volume CreatePostProcessing()
        {
            var go = new GameObject("Post Processing");
            go.transform.SetParent(transform, false);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 0f;
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "Runtime Post Profile";
            var tonemapping = profile.Add<Tonemapping>();
            tonemapping.mode.Override(TonemappingMode.Neutral);
            var bloom = profile.Add<Bloom>();
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.4f);
            bloom.scatter.Override(0.62f);
            var color = profile.Add<ColorAdjustments>();
            color.saturation.Override(10f);
            color.contrast.Override(5f);
            var vignette = profile.Add<Vignette>();
            vignette.intensity.Override(0.16f);
            vignette.smoothness.Override(0.5f);
            volume.sharedProfile = profile;
            return volume;
        }

        private void BuildUi()
        {
            if (EventSystem.current == null)
            {
                var eventSystem = new GameObject("EventSystem");
                eventSystem.transform.SetParent(transform, false);
                eventSystem.AddComponent<EventSystem>();
                eventSystem.AddComponent<InputSystemUIInputModule>();
            }

            var uiGo = new GameObject("UI");
            uiGo.transform.SetParent(transform, false);
            uiGo.SetActive(false);
            var document = uiGo.AddComponent<UIDocument>();
            document.panelSettings = _config.Panel;
            _ui = uiGo.AddComponent<UiController>();
            uiGo.SetActive(true);
            _ui.Initialize(this, _config.Panel, _config.Style);
        }

        private void OnQualityChanged(QualityTier tier)
        {
            if (_sun != null) _sun.shadows = tier == QualityTier.High ? LightShadows.Soft : tier == QualityTier.Medium ? LightShadows.Hard : LightShadows.None;
            if (_cameraData != null) _cameraData.renderPostProcessing = tier != QualityTier.Low;
            if (_camera != null) _camera.allowHDR = tier == QualityTier.High;
            if (_postVolume != null) _postVolume.enabled = tier != QualityTier.Low;
            if (_deps != null) _deps.Decorations = tier != QualityTier.Low;
            ApplyVfxDensity();
        }

        private void ApplyVfxDensity()
        {
            if (_vfx == null) return;
            bool reduced = _meta != null && _meta.Data.settings.reducedMotion;
            _vfx.Density = QualityManager.VfxDensity(_quality.Tier) * (reduced ? 0.6f : 1f);
        }

        private void Update()
        {
            if (!_booted) return;
            float dt = Time.unscaledDeltaTime;
            _save.Tick();
            _quality.Tick(dt, _session.IsPlaying && !_time.IsPaused && !_ui.Router.AnyModal);
            TickResult(dt);
            TickReplay();
        }

        private void OnApplicationPause(bool paused)
        {
            if (!_booted) return;
            if (paused)
            {
                FlushAll();
                _crash.MarkCleanExit();
                if (_session.IsPlaying && !_time.IsPaused && !_ui.Router.AnyModal)
                {
                    SetPaused(true);
                    _ui.Router.Show<PauseModal>();
                }
            }
            else
            {
                _crash.MarkSessionActive();
            }
        }

        private void OnApplicationQuit()
        {
            if (_booted) FlushAll();
            _crash?.MarkCleanExit();
        }

        private void FlushAll()
        {
            _meta?.SaveSystem.Flush();
            _analytics?.Flush();
        }

        private void OnDestroy()
        {
            _subscriptions.Dispose();
            if (_quality != null) _quality.Changed -= OnQualityChanged;
            _crash?.Dispose();
            _meshes?.Dispose();
            if (Time.timeScale != 1f) Time.timeScale = 1f;
        }
    }
}
