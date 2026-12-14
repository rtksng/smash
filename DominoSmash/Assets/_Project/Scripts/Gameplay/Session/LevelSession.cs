using System;
using DominoSmash.Core;
using DominoSmash.Levels;
using DominoSmash.Physics;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DominoSmash.Gameplay
{
    public enum SessionState
    {
        Idle,
        Intro,
        Aiming,
        Flight,
        Reaction,
        Victory,
        Failure
    }

    public struct SessionStateChanged
    {
        public SessionState Previous;
        public SessionState Current;
    }

    public struct ShotFiredEvent
    {
        public int ShotIndex;
        public int ShotsAvailable;
    }

    public struct TargetProgressEvent
    {
        public int Cleared;
        public int Total;
        public Vector3 WorldPosition;
    }

    public struct ProtectedHitEvent
    {
        public Vector3 WorldPosition;
    }

    public struct AttemptFinishedEvent
    {
        public LevelDefinition Level;
        public AttemptResult Result;
        public int Attempt;
        public int ShotsUsed;
    }

    public sealed class SessionOptions
    {
        public bool PlayIntro = true;
        public string ProjectileOverride;
        public int ExtraShots;
        /// <summary>Accessibility/booster multiplier on the level's aim-preview length.</summary>
        public float PreviewMultiplier = 1f;
        public bool ShowTrajectory = true;
        public ulong Seed = 1;
        public bool HighDetail = true;
        /// <summary>A win only counts when every chain link triggered (daily "Perfect Chain" rule).</summary>
        public bool RequireAllChainLinks;
    }

    public sealed class GameplayDependencies
    {
        public EventBus Bus;
        public VisualLibrary Visuals;
        public MeshCache Meshes;
        public CameraDirector Camera;
        public TrajectoryView Trajectory;
        public VfxService Vfx;
        public AudioService Audio;
        public IHaptics Haptics;
        public TimeController Time;
        public ThemeDresser Dresser;
        public Light Sun;
        public Func<Vector2, bool> IsOverUi;
        public bool Decorations = true;
    }

    /// <summary>
    /// One level being played: builds it, handles aiming and firing, watches the chain reaction and decides the
    /// outcome with the same <see cref="SettleMonitor"/>/<see cref="OutcomeEvaluator"/> the validator uses.
    ///
    /// Every attempt (first play, restart, next level) is built into a new physics scene with a new debris pool and
    /// simulated exactly as the validator simulates a cold replay: <see cref="PhysicsSetup.PreFireSteps"/> untouched
    /// steps, then the shot, then the same step and settle rules. PhysX results depend on a scene's history, so a
    /// fresh scene is what makes a validated shot play out in the game as it did in validation.
    /// </summary>
    public sealed class LevelSession : MonoBehaviour
    {
        private GameplayDependencies _deps;
        private SimulationDriver _driver;
        private FeedbackRouter _feedback;
        private readonly TrajectoryPredictor _predictor = new TrajectoryPredictor();

        /// <summary>The aim arc on screen: the predicted flight from the muzzle to the first impact (read-only use).</summary>
        public TrajectoryPredictor Prediction => _predictor;
        private SettleMonitor _monitor;
        private SessionOptions _options = new SessionOptions();
        private CannonRig _cannon;
        private int _aimVersionShown = -1;
        private float _stateTime;
        private bool _projectileHit;
        private float _windup;
        private Collider _selection;
        private int _nextShot;
        private bool _replaying;
        public bool Turning => _windup > 0;
        public event Action<string> TargetRejected;
        public readonly System.Collections.Generic.List<RecordedShot> Recording = new System.Collections.Generic.List<RecordedShot>();
        public int ShotStep => Context == null ? 0 : Mathf.Max(0, Context.Step - PhysicsSetup.PreFireSteps);
        public bool CanLaunch => Built != null && !AimLocked && !Turning && ShotsUsed < ShotsAvailable &&
            !(_deps.Time != null && _deps.Time.IsPaused) && State == SessionState.Aiming &&
            (!Level.objectives.protectAll || Context.ProtectedLost == 0) &&
            (!Level.objectives.clearAllTargets || Context.TargetsCleared < Context.TargetsTotal ||
                Level.objectives.minDestruction > 0 || Level.objectives.requireAllMechanisms || _options.RequireAllChainLinks) &&
            (!Context.Fired || Context.TimeSinceFire + 0.0001f >= Level.shotCooldown);
        private Scene _attemptScene;
        private AsyncOperation _pendingUnload;
        private DebrisSystem _debris;
        private MeshCache _levelMeshes;
        private LevelDefinition _levelMeshesLevel;
        private bool _levelMeshesHighDetail;
        private bool _quitting;
        private static int _attemptScenes;

        public LevelDefinition Level { get; private set; }
        public BuiltLevel Built { get; private set; }
        public SimulationContext Context => Built?.Context;
        public SessionState State { get; private set; } = SessionState.Idle;
        public AimState Aim { get; } = new AimState();
        public AimInput Input { get; } = new AimInput();
        private bool _aimWasReady;
        private bool _aimWasCancelling;
        private float _lastReadyTick = -10f;
        public int Attempt { get; private set; }
        public int ShotsUsed { get; private set; }
        public int ShotsAvailable { get; private set; } = 1;
        public AttemptResult LastResult { get; private set; }
        public SessionOptions Options => _options;
        public bool AimLocked { get; set; }
        /// <summary>Keeps the session in the intro (overview) state, e.g. as a live backdrop behind menus.</summary>
        public bool HoldIntro { get; set; }
        public bool IsPlaying => State == SessionState.Aiming || State == SessionState.Flight || State == SessionState.Reaction;

        public event Action<SessionState> StateChanged;

        public void Initialize(GameplayDependencies dependencies)
        {
            _deps = dependencies;
            _driver = gameObject.GetOrAdd<SimulationDriver>();
            _driver.Stepped += OnStepped;
            _feedback = new FeedbackRouter(dependencies.Vfx, dependencies.Audio, dependencies.Haptics, dependencies.Camera, dependencies.Time);
            Application.quitting += OnApplicationQuitting;
        }

        private void OnApplicationQuitting()
        {
            _quitting = true;
        }

        public void Load(LevelDefinition level, SessionOptions options)
        {
            Level = level;
            _options = options ?? new SessionOptions();
            Attempt = 0;
            BuildAttempt(_options.PlayIntro);
        }

        /// <summary>Instant restart with new options (boosters reset), keeping the current aim.</summary>
        public void Restart(SessionOptions options)
        {
            if (options != null) _options = options;
            Restart();
        }

        /// <summary>Instant restart: rebuild from the definition and go straight to aiming (aim is kept).</summary>
        public void Restart()
        {
            if (Level == null) return;
            float yaw = Aim.Yaw;
            float pitch = Aim.Pitch;
            float power = Aim.Power;
            BuildAttempt(false);
            Aim.Set(yaw, pitch, power);
            _cannon?.SnapTo(Aim.Yaw, Aim.Pitch);
        }

        private void BuildAttempt(bool intro)
        {
            Teardown();
            Attempt++;
            PhysicsSetup.Apply(Level.gravity);
            _deps.Time?.ResetTime();
            _deps.Vfx?.Clear();

            // A new physics scene and debris pool for every attempt, built the way the validator builds a cold replay.
            _attemptScene = SceneManager.CreateScene("DS-Attempt-" + (++_attemptScenes), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var debrisRoot = new GameObject("Debris");
            SceneManager.MoveGameObjectToScene(debrisRoot, _attemptScene);
            _debris = new DebrisSystem(debrisRoot.transform, PhysicsSetup.DebrisBudget);
            UseLevelMeshes();
            var options = new BuildOptions
            {
                Visuals = _deps.Visuals != null ? _deps.Visuals : (IVisualProvider)NullVisualProvider.Instance,
                Meshes = _levelMeshes,
                Debris = _debris,
                Seed = _options.Seed,
                HighDetail = _options.HighDetail,
                Scene = _attemptScene
            };
            Built = LevelBuilder.Build(Level, null, options);
            for (int i = 0; i < Built.Warnings.Count; i++) Log.Warn("Level", Level.id + ": " + Built.Warnings[i]);

            Material cannonMaterial = _deps.Visuals != null ? _deps.Visuals.GetPropMaterial(MaterialCatalog.Get(MaterialIds.Wood)) : null;
            _cannon = CannonRig.Create(Built.Root.transform, Level.cannon, _deps.Meshes, cannonMaterial);
            Aim.Reset(Level.cannon);
            _cannon.SnapTo(Aim.Yaw, Aim.Pitch);
            _aimVersionShown = -1;
            ShotsUsed = 0;
            Input.Cancel();
            _windup = 0;
            _selection = null;
            Recording.Clear();
            _replaying = false;
            ShotsAvailable = Mathf.Max(1, Level.ballLimit) + Mathf.Max(0, _options.ExtraShots);
            _monitor = new SettleMonitor(Level.objectives);
            _projectileHit = false;

            SimulationContext context = Built.Context;
            context.TargetCleared += OnTargetCleared;
            context.ProtectedLostEvent += OnProtectedLost;
            context.Impacted += OnImpact;
            _driver.Bind(context);
            _feedback.Bind(context, _deps.Camera != null ? _deps.Camera.Camera : null);

            // The validator lets the untouched level run for PreFireSeconds before it fires. Run the same steps now
            // (nothing moves: bodies are built asleep and machines start with the shot); the driver then holds the
            // level still until the player fires, so the shot starts from exactly the validated state.
            for (int i = 0; i < PhysicsSetup.PreFireSteps; i++) _driver.Step();

            if (_deps.Dresser != null && _deps.Visuals != null)
            {
                var arena = new Bounds(Level.arena.center, Level.arena.size);
                _deps.Dresser.Apply(_deps.Visuals.GetTheme(Level.theme), _deps.Visuals, _deps.Meshes, _deps.Sun, arena, _deps.Decorations);
            }

            if (_deps.Camera != null)
            {
                _deps.Camera.Bind(Built, Aim);
                _deps.Camera.SetMode(intro ? CameraMode.Overview : CameraMode.Aim, true);
            }

            SetState(intro ? SessionState.Intro : SessionState.Aiming);
        }

        private void Teardown()
        {
            _feedback?.Unbind();
            _driver?.Bind(null);
            _deps?.Trajectory?.SetVisible(false);
            if (Built != null)
            {
                SimulationContext context = Built.Context;
                if (context != null)
                {
                    context.TargetCleared -= OnTargetCleared;
                    context.ProtectedLostEvent -= OnProtectedLost;
                    context.Impacted -= OnImpact;
                }

                Built.Dispose();
                Built = null;
            }

            _cannon = null;
            _debris = null;

            // The debris pool and everything else left in the attempt's scene go with it. The unload completes a
            // frame or more later, so hide what is left (debris) now.
            Scene scene = _attemptScene;
            _attemptScene = default;
            if (scene.IsValid() && scene.isLoaded)
            {
                GameObject[] roots = scene.GetRootGameObjects();
                for (int i = 0; i < roots.Length; i++) roots[i].SetActive(false);
                if (!_quitting) _pendingUnload = SceneManager.UnloadSceneAsync(scene);
            }
        }

        /// <summary>
        /// Level geometry, collider hulls and fracture sets come from a cache that only ever holds this level's meshes,
        /// as in a validator replay. The cache gives one mesh to every object whose key matches (sizes equal to the
        /// millimetre), so whichever object asked first decides its exact shape: a cache shared with the levels played
        /// before would hand this level their slightly different fracture pieces. Restarts keep the cache, so they
        /// build nothing new.
        /// </summary>
        private void UseLevelMeshes()
        {
            if (_levelMeshes != null && ReferenceEquals(_levelMeshesLevel, Level) && _levelMeshesHighDetail == _options.HighDetail) return;
            ReleaseLevelMeshes();
            _levelMeshes = new MeshCache();
            _levelMeshesLevel = Level;
            _levelMeshesHighDetail = _options.HighDetail;
        }

        private void ReleaseLevelMeshes()
        {
            MeshCache meshes = _levelMeshes;
            _levelMeshes = null;
            _levelMeshesLevel = null;
            if (meshes == null) return;
            // The last attempt's objects use these meshes until their scene has unloaded.
            AsyncOperation unload = _pendingUnload;
            if (unload != null && !unload.isDone) unload.completed += _ => meshes.Dispose();
            else meshes.Dispose();
        }

        public void Unload()
        {
            Teardown();
            ReleaseLevelMeshes();
            Level = null;
            SetState(SessionState.Idle);
        }

        private void OnDestroy()
        {
            Application.quitting -= OnApplicationQuitting;
            if (_driver != null) _driver.Stepped -= OnStepped;
            Teardown();
            ReleaseLevelMeshes();
        }

        private void SetState(SessionState next)
        {
            if (State == next) return;
            SessionState previous = State;
            State = next;
            _stateTime = 0f;
            if (_deps?.Trajectory != null) _deps.Trajectory.SetVisible(false);
            StateChanged?.Invoke(next);
            _deps?.Bus?.Publish(new SessionStateChanged { Previous = previous, Current = next });
        }

        public void SkipIntro()
        {
            if (State != SessionState.Intro) return;
            _deps.Camera?.SetMode(CameraMode.Aim);
            SetState(SessionState.Aiming);
        }

        private void Update()
        {
            if (Built == null) return;
            float dt = Time.unscaledDeltaTime;
            _stateTime += dt;
            switch (State)
            {
                case SessionState.Intro:
                    if (!HoldIntro && (_stateTime > 0.52f || (UnityEngine.InputSystem.Pointer.current != null && UnityEngine.InputSystem.Pointer.current.press.wasPressedThisFrame)))
                    {
                        SkipIntro();
                    }

                    break;
                case SessionState.Aiming:
                    UpdateAiming(dt);
                    break;
                case SessionState.Flight:
                    if (_projectileHit || _stateTime > 0.9f) SetState(SessionState.Reaction);
                    break;
            }
        }

        private void UpdateAiming(float dt)
        {
            if (!_replaying && !AimLocked && !(_deps.Time != null && _deps.Time.IsPaused))
            {
                if (Turning)
                {
                    _windup -= Time.deltaTime;
                    if (_windup <= 0)
                    {
                        if (_selection != null && _selection.enabled && _selection.gameObject.activeInHierarchy &&
                            HasPath(_selection)) Fire();
                        else Reject("Target moved");
                        _selection = null;
                    }
                    return;
                }
                if (Input.Update(Aim, _deps.IsOverUi, dt) && _options.ShowTrajectory)
                    _deps.Trajectory?.SetVisible(true);
                if (Input.TapRequested)
                {
                    Tap(Input.DragStart);
                    return;
                }
                AimFeedback(Input.ReadyToFire, Input.InCancelZone);
                if (AimInput.FirePressedThisFrame() || Input.FireRequested) Fire();
            }
            else
            {
                Input.Cancel();
                _windup = 0;
                _selection = null;
                AimFeedback(false, false);
            }

            _cannon?.SetAim(Aim.Yaw, Aim.Pitch);
            if (_aimVersionShown != Aim.Version) RefreshPreview();
        }

        /// <summary>
        /// Release-to-fire feedback: the arc's marker shows when lifting the finger would fire or cancel, with a
        /// light tick when the aim settles and a bump on entering the cancel circle.
        /// </summary>
        private void AimFeedback(bool ready, bool cancelling)
        {
            if (ready == _aimWasReady && cancelling == _aimWasCancelling) return;
            _deps.Trajectory?.SetAimState(ready, cancelling);
            float now = Time.unscaledTime;
            if (ready && !_aimWasReady && now - _lastReadyTick > 0.35f)
            {
                _lastReadyTick = now;
                _deps.Haptics?.Play(HapticKind.Selection);
            }

            if (cancelling && !_aimWasCancelling) _deps.Haptics?.Play(HapticKind.Light);
            _aimWasReady = ready;
            _aimWasCancelling = cancelling;
        }

        /// <summary>Recomputes the aim arc (only when the aim actually changed).</summary>
        public void RefreshPreview()
        {
            _aimVersionShown = Aim.Version;
            if (_deps.Trajectory == null || Built == null) return;
            ProjectileDef projectile = CurrentProjectile();
            Vector3 muzzle = CannonRig.MuzzlePosition(Level.cannon, Aim.Yaw, Aim.Pitch);
            Vector3 velocity = CannonRig.LaunchVelocity(Level.cannon, projectile, Aim.Yaw, Aim.Pitch, Aim.Power);
            _predictor.Predict(Context.PhysicsScene, muzzle, velocity, projectile.Radius, projectile.Ferrous, Built.ForceFields, 4f, 120f, Layers.AimMask);
            const float fraction = 1f;
            _deps.Trajectory.Show(_predictor, fraction, new Color(1f, 1f, 1f, 0.95f), true);
        }

        /// <summary>Grants (or removes, with a negative count) extra shots for the current attempt.</summary>
        public void AddShots(int count)
        {
            ShotsAvailable = Mathf.Max(ShotsUsed, ShotsAvailable + count);
        }

        public ProjectileDef CurrentProjectile()
        {
            return ProjectileCatalog.Get(_options.ProjectileOverride ?? Level.cannon.projectile);
        }

        private bool Reject(string message)
        {
            TargetRejected?.Invoke(message);
            _deps.Haptics?.Play(HapticKind.Selection);
            return false;
        }

        public bool Tap(Vector2 screen)
        {
            if (!CanLaunch || (_deps.IsOverUi?.Invoke(screen) ?? false) || _deps.Camera == null) return false;
            Ray ray = _deps.Camera.Camera.ScreenPointToRay(screen);
            if (!Context.PhysicsScene.Raycast(ray.origin, ray.direction, out RaycastHit hit, 150f, Layers.AimMask, QueryTriggerInteraction.Ignore))
                return Reject("Tap a block");
            SmashBody body = Context.Lookup(hit.collider);
            if (body == null || body.Removed || body.Role == BodyRole.Environment) return Reject("Tap a block");
            // Magnetise small targets. Long beams still accept precise edge hits.
            Vector3 center = hit.collider.bounds.center;
            Vector3 point = hit.collider.bounds.size.sqrMagnitude < 12f ? center : Vector3.Lerp(hit.point, center, 0.24f);
            if (!AimState.TryAim(Level, CurrentProjectile(), point, out float yaw, out float pitch))
                return Reject("Out of reach");
            Aim.Set(yaw, pitch, 1f);
            _cannon.SetAim(yaw, pitch);
            _deps.Trajectory?.SetVisible(_options.ShowTrajectory);
            RefreshPreview();
            if (!HasPath(hit.collider)) return Reject("Path blocked");
            if (Input.FireWith == FireControl.Button) return true;
            _selection = hit.collider;
            _windup = 0.13f;
            _feedback.OnTurn(point);
            return true;
        }

        private bool HasPath(Collider selected)
        {
            ProjectileDef ball = CurrentProjectile();
            Vector3 origin = CannonRig.MuzzlePosition(Level.cannon, Aim.Yaw, Aim.Pitch);
            _predictor.Predict(Context.PhysicsScene, origin, CannonRig.LaunchVelocity(Level.cannon, ball, Aim.Yaw, Aim.Pitch, Aim.Power),
                ball.Radius, ball.Ferrous, Built.ForceFields, 4, 120, Layers.AimMask | (1 << Layers.Debris));
            return _predictor.HasHit && (_predictor.HitCollider == selected ||
                Context.Lookup(_predictor.HitCollider) == Context.Lookup(selected));
        }

        public bool PlayRecording()
        {
            if (!CanLaunch || !Level.solution.hasSolution || ShotsUsed != 0) return false;
            var s = Level.solution;
            Aim.Set(s.yaw, s.pitch, s.power);
            _replaying = true;
            _nextShot = 1;
            return Fire();
        }

        public bool Fire()
        {
            if (!CanLaunch) return false;
            _cannon.SnapTo(Aim.Yaw, Aim.Pitch);
            Recording.Add(new RecordedShot { step = ShotStep, yaw = Aim.Yaw, pitch = Aim.Pitch, power = Aim.Power,
                target = _selection != null ? Context.Lookup(_selection)?.ObjectId : "" });
            SimulationContext context = Context;
            if (context.Projectile != null)
            {
                // Prior balls still transfer momentum and trigger mechanisms.
                context.RetireProjectile();
            }

            ProjectileDef projectile = CurrentProjectile();
            Vector3 muzzle = CannonRig.MuzzlePosition(Level.cannon, Aim.Yaw, Aim.Pitch);
            Vector3 velocity = CannonRig.LaunchVelocity(Level.cannon, projectile, Aim.Yaw, Aim.Pitch, Aim.Power);
            Material material = _deps.Visuals != null ? _deps.Visuals.GetPropMaterial(projectile.MaterialDef) : null;
            ProjectileFactory.Spawn(context, projectile, muzzle, velocity, Built.Root.transform, _deps.Meshes, material, true);
            context.MarkFired();
            ShotsUsed++;
            _projectileHit = false;
            _monitor.Reset();
            Input.Cancel();
            _cannon?.PlayRecoil(projectile.Mass / 3.2f);
            _feedback.OnFired(muzzle, velocity.normalized);
            _deps.Camera?.SetMode(CameraMode.Aim);
            SetState(SessionState.Flight);
            _deps.Bus?.Publish(new ShotFiredEvent { ShotIndex = ShotsUsed, ShotsAvailable = ShotsAvailable });
            return true;
        }

        private void OnStepped(float deltaTime)
        {
            SimulationContext context = Context;
            if (context == null || !context.Fired) return;
            if (State == SessionState.Flight || State == SessionState.Reaction || State == SessionState.Aiming)
            {
                // Keep watching pending signals and late clears even while the next shot is available.
                if (State == SessionState.Aiming && context.TargetsCleared == context.TargetsTotal && !CanLaunch && !Turning)
                    SetState(SessionState.Reaction);
                if (_monitor.Step(context, deltaTime))
                {
                    if (State != SessionState.Aiming || context.TargetsCleared == context.TargetsTotal || context.ProtectedLost > 0)
                        Resolve();
                }
                else if (State != SessionState.Aiming && ShotsUsed < ShotsAvailable && context.ProtectedLost == 0 &&
                    context.TargetsCleared < context.TargetsTotal && context.TimeSinceFire + 0.0001f >= Level.shotCooldown)
                {
                    _aimVersionShown = -1;
                    SetState(SessionState.Aiming);
                }
                // Follow-up inputs are recorded on the physics clock, independent of render cadence.
                if (_replaying && _nextShot < Level.solution.shots.Count && CanLaunch)
                {
                    RecordedShot shot = Level.solution.shots[_nextShot];
                    if (ShotStep >= shot.step)
                    {
                        Aim.Set(shot.yaw, shot.pitch, shot.power);
                        if (Fire()) _nextShot++;
                    }
                }
                return;
            }

            // Once the attempt is decided, or while aiming a second shot, a ball that fell out of the world goes.
            SmashBody projectile = context.Projectile;
            if (projectile != null && projectile.transform.position.y < context.KillY) ProjectileFactory.Despawn(context, projectile);
        }

        private void Resolve()
        {
            AttemptResult result = OutcomeEvaluator.Evaluate(Context, Level.objectives, _monitor.TimedOut);
            if (result.Victory && _options.RequireAllChainLinks && result.ChainLinksTotal > 0 && result.ChainLinksActivated < result.ChainLinksTotal)
            {
                result.Victory = false;
                result.Stars = 0;
                result.Reason = FailReason.ChainIncomplete;
            }

            if (!result.Victory && ShotsUsed < ShotsAvailable && result.Reason != FailReason.ProtectedBroken)
            {
                // A late collapse can still win while the player considers the next shot.
                if (State == SessionState.Aiming) return;
                _deps.Camera?.SetMode(CameraMode.Aim);
                _aimVersionShown = -1;
                SetState(SessionState.Aiming);
                return;
            }

            _windup = 0;
            LastResult = result;
            bool win = result.Victory;
            _deps.Camera?.SetMode(win ? CameraMode.Victory : CameraMode.Failure);
            if (win)
            {
                Bounds b = Built.TargetBounds;
                _deps.Vfx?.Celebrate(b.center + Vector3.up * 2f, Mathf.Max(2f, b.extents.x));
                if (_deps.Audio != null && _deps.Audio.Library != null) _deps.Audio.Play(_deps.Audio.Library.Victory, 0.9f, 1f, 0f, 1f);
                _deps.Haptics?.Play(HapticKind.Success);
            }
            else
            {
                if (_deps.Audio != null && _deps.Audio.Library != null) _deps.Audio.Play(_deps.Audio.Library.Failure, 0.8f, 1f, 0f, 1f);
                _deps.Haptics?.Play(HapticKind.Failure);
            }

            SetState(win ? SessionState.Victory : SessionState.Failure);
            _deps.Bus?.Publish(new AttemptFinishedEvent { Level = Level, Result = result, Attempt = Attempt, ShotsUsed = ShotsUsed });
        }

        /// <summary>Accessibility/booster hint: turns the cannon close to the recorded solution.</summary>
        public bool ApplyHint(float accuracy = 0.4f)
        {
            if (State != SessionState.Aiming || Level.solution == null || !Level.solution.hasSolution) return false;
            _deps.Trajectory?.SetVisible(_options.ShowTrajectory);
            if (ShotsUsed < Level.solution.shots.Count)
            {
                var shot = Level.solution.shots[ShotsUsed];
                Aim.Set(shot.yaw, shot.pitch, shot.power);
                return true;
            }
            float tolerance = Mathf.Max(0.3f, Level.solution.toleranceDegrees);
            var random = new DeterministicRandom((ulong)(Attempt * 7919 + 13));
            float yaw = Level.solution.yaw + random.Range(-1f, 1f) * tolerance * accuracy;
            float pitch = Level.solution.pitch + random.Range(-1f, 1f) * tolerance * accuracy;
            Aim.Set(yaw, pitch, Level.solution.power);
            return true;
        }

        private void OnTargetCleared(SmashBody body)
        {
            _deps.Bus?.Publish(new TargetProgressEvent { Cleared = Context.TargetsCleared, Total = Context.TargetsTotal, WorldPosition = body.transform.position });
        }

        private void OnProtectedLost(SmashBody body)
        {
            _deps.Bus?.Publish(new ProtectedHitEvent { WorldPosition = body.transform.position });
        }

        private void OnImpact(ImpactEvent e)
        {
            if (e.ByProjectile || (e.Body != null && e.Body.Role == BodyRole.Projectile)) _projectileHit = true;
        }
    }
}
