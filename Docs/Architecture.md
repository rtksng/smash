> **Historical baseline.** See [Gameplay overhaul](GameplayOverhaul.md) for the current controls, levels, build status and test results.

# Domino Smash: technical architecture

For engineers joining the project. This describes the code in `DominoSmash/Assets/_Project` as it stood on
2026-12-13 (Unity 6000.7.0f1). Paths are relative to `Assets/_Project` unless they start with `Assets/`,
`ProjectSettings/`, `Library/` or `Docs/`. Only what the code shows is stated: there are no performance figures, and
nothing here has been verified on a phone.

Related: [Deployment.md](Deployment.md) (builds, signing, release), [KnownLimitations.md](KnownLimitations.md)
(stand-ins and unverified areas), [AssetLicences.md](AssetLicences.md),
[level-validation-report.md](level-validation-report.md) (per-level results) and [TestReport.md](TestReport.md).

## 1. Assembly layering

Seven runtime assemblies, all named `DominoSmash.*`, live under `Scripts/`; references come from the `.asmdef` files.

| Assembly | References | Contents |
|---|---|---|
| `Core` | none | event bus, logging, deterministic RNG, component pool, smoothing |
| `Levels` | Core | level and catalog model, JSON serializer, structural checks, repository |
| `Physics` | Core, Levels | level builder, simulation context, mechanisms, fracture, materials, layers |
| `Gameplay` | Core, Levels, Physics, Unity.InputSystem | session, aiming, cannon, camera, feedback, visuals, solver, validator |
| `Meta` | Core, Levels | save, economy, progression, rewards, challenges, monetization, analytics, diagnostics |
| `UI` | Core, Levels, Physics, Gameplay, Meta, Unity.InputSystem | UI Toolkit controller, router, screens |
| `App` | the six above, Unity.InputSystem, Addressables, ResourceManager, UnityEngine.UI, URP Core and Universal | composition root, content loading, quality |
| `Editor` (editor only) | all seven, Addressables runtime and editor, ResourceManager, URP, InputSystem, test runner | setup, asset generation, content pipeline, level editor, builds |
| `Tests.EditMode` (editor only) | Core, Levels, Physics, Gameplay, Meta, App, Editor | edit-mode tests |
| `Tests.PlayMode` | Core, Levels, Physics, Gameplay, Meta, UI, App | play-mode tests, validation runner |

Both test assemblies reference NUnit and require `UNITY_INCLUDE_TESTS`. Dotted arrows are editor and test references.

```mermaid
graph TD
  App --> UI & Gameplay & Meta & Physics & Levels & Core
  UI --> Gameplay & Meta & Physics & Levels & Core
  Gameplay --> Physics & Levels & Core
  Physics --> Levels & Core
  Meta --> Levels & Core
  Levels --> Core
  Editor -.-> App & UI & Gameplay & Meta & Physics & Levels & Core
  EditTests[Tests.EditMode] -.-> Editor & App & Gameplay & Meta & Physics & Levels & Core
  PlayTests[Tests.PlayMode] -.-> App & UI & Gameplay & Meta & Physics & Levels & Core
```

**Layering rule: references only point down.** `Core` depends only on the engine, and `Levels` is plain data;
`Physics` and `Meta` are independent siblings above them. Physics receives render materials only through
`IVisualProvider` (`Scripts/Physics/Building/IVisualProvider.cs`), so the headless solver and the tests build levels
with `NullVisualProvider`. `Gameplay` knows Physics but not Meta, UI or App. `UI` reads Gameplay and Meta state and
drives the game through `IAppFlow` (declared in `Scripts/UI/UiController.cs`), which `AppRoot` implements; it never
references App. Only `App` references every runtime assembly, Addressables and URP.

## 2. Composition root and services

**AppRoot.** `Scenes/Boot.unity`, the only scene in the build, holds one GameObject, `App`, with `AppRoot` (a partial
class with `[DefaultExecutionOrder(-1000)]`). AppRoot creates every service with `new` or `AddComponent` and passes
dependencies through constructors and `Initialize` calls; there is no container, reflection or global lookup.

| File | Responsibility |
|---|---|
| `Scripts/App/AppRoot.cs` | lifecycle, world and UI construction, quality changes |
| `Scripts/App/AppRoot.Flow.cs` | campaign, daily, endless and custom play; boosters, hints, results, backdrop, music |
| `Scripts/App/AppRoot.Services.cs` | settings, consent, shop, store and ads, UI sounds, progress reset |
| `Scripts/App/AppRoot.Dev.cs` | `DataRootOverride` for tests; custom-level play and solution replay from the Level Editor |
| `Scripts/App/AppConfig.cs` | `Data/AppConfig.asset`: visual and audio libraries, PanelSettings, stylesheet, `CatalogAddress = "level-catalog"`, `LevelLabel = "levels"` |

1. **Awake** sets a 60 fps target with vSync off and calls `Layers.Resolve()` and `PhysicsSetup.Apply(-15)`. It
   creates the `EventBus`, a `CrashReporter` (`<data>/diagnostics`), a `SaveSystem` over `FileSaveStorage`
   (`<data>/save`, loaded at once) and an `AnalyticsService` with a `LocalFileAnalyticsSink` (`<data>/analytics`).
   `<data>` is `Application.persistentDataPath` unless a test sets `AppRoot.DataRootOverride`.
2. **Start** is a coroutine that stops if AppConfig or its PanelSettings is missing. `BuildWorld()` creates the camera
   and `CameraDirector`, light, post-processing volume, `TimeController`, `AudioService`,
   `VfxService`, `ThemeDresser`, `TrajectoryView`, haptics and `LevelSession`. `BuildUi()` adds an EventSystem with
   `InputSystemUIInputModule` (if none exists), a `UIDocument` and `UiController`, and shows the splash.
   `LevelContentLoader` then loads the content; if it fails, the splash shows an error and boot stops. Next come
   `MetaGame`, crash-report consent, `CreateMonetization()`, `QualityManager`, settings, bus subscriptions and
   `IsBooted`. Finally the next level loads as a menu backdrop with aiming locked, the splash stays at least 0.8 s,
   music starts, the editor dev launch is tried, and Consent or Home is shown.
3. **Update** ticks the debounced save, `QualityManager`, and the result and replay timers. Pause and quit flush the
   save and analytics and mark a clean exit; `OnDestroy` disposes subscriptions, `CrashReporter` and `MeshCache`.
4. **Dev launch.** The Level Editor's Play and Replay solution buttons write
   `Library/DominoSmash/editor/dev-launch.json`, which `AppRoot.Dev.cs` plays in `custom` mode (nothing is recorded).

**Core services:**

| Type | Path | Notes |
|---|---|---|
| `EventBus`, `SubscriptionBag` | `Scripts/Core/EventBus.cs` | struct-only events; `Subscribe<T>` returns `IDisposable`; publishing iterates a snapshot; a throwing handler is logged and the others still run |
| `Log` | `Scripts/Core/Log.cs` | `[category] message`, minimum level Info; `Verbose` compiles out unless `DS_VERBOSE_LOGS` is defined; `MessageLogged` feeds crash breadcrumbs |
| `DeterministicRandom` | `Scripts/Core/DeterministicRandom.cs` | xorshift64* plus FNV-1a 64-bit `HashString`; used by the simulation, daily challenge, endless runs, level generator and content hashes |
| `ComponentPool<T>` | `Scripts/Core/ComponentPool.cs` | used only by `DebrisSystem` |
| `Damp`, `Ease`, springs | `Scripts/Core/Smoothing.cs` | `Damp.Exp` (camera, cannon) and `Ease` (machines, debris) are used; the spring types are not |
| `ServiceRegistry`, `StateMachine<T>` | `Scripts/Core/` | not used anywhere |

**Events:**

| Bus event | Published by | Subscribed by |
|---|---|---|
| `SessionStateChanged`, `TargetProgressEvent`, `ProtectedHitEvent` | `LevelSession` | `HudScreen` |
| `ShotFiredEvent`, `AttemptFinishedEvent` | `LevelSession` | `AppRoot.Flow` (boosters, results) |
| `CoinsChanged`, `InventoryChanged` | `WalletService`, `InventoryService` | menu coin label, HUD boosters |
| `AchievementUnlocked`, `PurchaseGranted` | `AchievementService`, `PurchaseProcessor` | `UiController` toasts |
| `LevelProgressChanged`, `DailyRewardClaimed` | `ProgressionService`, `DailyRewards` | nothing |

Physics events bypass the bus: `SimulationContext` raises C# events (`Impacted`, `Broken`, `TargetCleared`,
`ProtectedLostEvent`, `Exploded`, `MechanismTriggered`) for `FeedbackRouter` and `LevelSession`. Its `Activated` and
`Fire` events have no subscribers.

**State machines.** `StateMachine<T>` is unused; each state machine is a hand-written enum or set of flags.

| Owner | States |
|---|---|
| `LevelSession` (`SessionState`) | Idle → Intro (optional) → Aiming → Flight → Reaction (on projectile hit, or after 0.9 s) → Victory or Failure; back to Aiming while a shot remains, unless a protected object broke |
| `CameraDirector` (`CameraMode`) | Overview, Aim, Action, Victory, Failure |
| `UiRouter` | current screen plus a modal stack |
| `AppRoot` | `PlayContext` (mode, level, attempt, fail streak, modifier) and the backdrop, result-pending and replay-pending flags |
| `QualityManager` (`QualityTier`) | Low, Medium, High |
| `Mechanism` | `Running`, started according to `TriggerMode` (OnFire, OnSignal or Always) |

## 3. Level data model and loading

`LevelDefinition` (`Scripts/Levels/LevelDefinition.cs`) and the catalog are JsonUtility-compatible classes: public
fields, lists and nested `[Serializable]` types.

| Section | Contents |
|---|---|
| header | `schemaVersion` (current 1), id, name, world, index, mode, difficulty, theme, hint, teaches, gravity (default −15) |
| `cannon` | position (0, 0, −13), yaw ±22°, pitch −4° to 32°, start aim, speed 26, `allowPower`/`minPower`, projectile, `previewFraction` |
| `camera`, `arena` | arena style (pedestal, tabletop, island or none), `killY` −8 |
| `objectives` | clearAllTargets, protectAll, requireAllMechanisms, minDestruction, twoStarDestruction 0.45, maxSimulationTime 22 s, settleSeconds 1.1 |
| `objects` | id, type (22 `LevelObjectTypes`), material (10 `MaterialIds`), pose, size, role (auto, scenery, target, protected), chain-link flag, colour variant, static flag, string `parameters` read with `GetFloat`/`GetText` |
| `links` | from, to, action (activate, deactivate, toggle), delay |
| `solution`, `validation` | recorded shot, tolerance and `recordedBy`; validation flags, aim-map statistics, `validatorVersion`, `contentHash` |

`LevelModes` lists classic, perfect, precision, endless, daily and expert. Only `endless` has an effect (an endless
level may have no targets). The modes a player picks are `PlayModes`, in the UI assembly (section 8).

- **Serializer** (`Scripts/Levels/LevelSerializer.cs`): `TryParse`, `Parse`, `ToJson` and `Clone` (a deep copy via
  JSON). `Migrate` rejects a newer `schemaVersion`, raises older ones to 1 and fills null sections; there are no
  version-specific steps yet, and `ParseCatalog` has no version check. `LevelValidation.Validate` (same file) checks
  structure only: unique ids, at least one target, links, known types and materials, sizes, kill height, gravity
  between −60 and −1, and cannon settings.
- **Catalog and repository**: `LevelCatalog` (`Scripts/Levels/LevelCatalog.cs`) holds `contentVersion`, the `worlds`
  (number, id, name, tagline, theme, mechanic, level ids) and the `dailyPool`. `JsonLevelRepository`
  (`Scripts/Levels/LevelRepository.cs`), the only `ILevelRepository`, parses lazily and returns a fresh `Clone` from
  every `Load`.
- **Loading** (`Scripts/App/LevelContentLoader.cs`): the catalog `TextAsset` at `AppConfig.CatalogAddress`, then every
  `TextAsset` labelled `AppConfig.LevelLabel` (asset name = level id). `Finish` drops catalog ids without content and
  filters the daily pool. In the editor only, if Addressables fails, it reads `Assets/_Project/Content/Levels`.
- **Shipped content**: the merge (section 6.3) writes `Content/Levels/catalog.json` and one `<id>.json` per level into
  the Addressables group "Levels" (local build and load paths; no remote catalog). It fills up to 17 slots in each of
  8 worlds; the daily pool is every level except the first five of world 1. All shipped levels use mode `classic`.

## 4. Physics layer

| Setting | Value | Source |
|---|---|---|
| fixed step; maximum delta | 1/60 s; 4 steps | `PhysicsSetup` (`Scripts/Physics/Simulation/PhysicsSetup.cs`) |
| solver iterations | 8 position, 2 velocity | `PhysicsSetup` |
| sleep, bounce, max depenetration, contact offset | 0.008, 1.4, 3, 0.01; queries ignore triggers | `PhysicsSetup` |
| gravity | per level: `PhysicsSetup.Apply(level.gravity)` runs on every build | `LevelSession`, `LevelSolver` |
| solver type; enhanced determinism | TGS; on | `ProjectSettings/DynamicsManager.asset` |
| simulation mode; auto sync transforms | FixedUpdate (the default scene, which holds no level); off | `DynamicsManager.asset` |
| live debris pieces | 160 (`DebrisBudget`) | `PhysicsSetup` |

`Editor/Setup/ProjectSetup.cs` writes the project settings, and `PhysicsSetup.Apply` reapplies the runtime ones.
`Layers` (`Scripts/Physics/Layers.cs`) resolves Structure (8), Debris (9), Projectile (10), Environment (11) and Sensor
(12) by name, falling back to Default with a warning. `AimMask` is Structure, Environment and Default; Sensor collides
only with Projectile and Debris. `PhysicsQuery.SortDeterministic` and `DistinctBodies` order overlap results, so
explosions and fields do not depend on the order PhysX returns them in.

**Step order**, the same in the game and the solver:

1. `SimulationContext.PreStep` delivers delayed link signals, then ticks every `ISimTickable` (the mechanisms).
2. The PhysX step runs; contacts reach `SimulationContext.HandleCollision` through `SmashBody.OnCollisionEnter`.
3. `PostStep` runs queued breaks, removes bodies below `killY`, checks activation and ticks `DebrisSystem`.

Both call `PreStep`, `PhysicsScene.Simulate(1/60)` and `PostStep` on the level's own physics scene. In the game,
`SimulationDriver` (`Scripts/Gameplay/Session/SimulationDriver.cs`) does it once per `FixedUpdate`, after
`PhysicsScene.ResetInterpolationPoses`, and only once the shot is fired. It calls `PhysicsScene.InterpolateBodies` every
frame, so motion stays smooth although Unity does not simulate the scene itself. Nothing outside a step may change
physics: per-frame code (`Update`, `LateUpdate`) never runs during a solver replay, and a transform changed between
steps reaches PhysX at a moment that depends on frame timing.

**Building.** `LevelBuilder` (`Scripts/Physics/Building/LevelBuilder.cs`, `.Props.cs`, `.Mechanisms.cs`) turns a
definition into a `BuiltLevel` (root, context, mechanisms, force fields, warnings, target bounds). `BuildOptions`
carries the `MeshCache`, `DebrisSystem`, seed, scene, `IVisualProvider` and `HighDetail` (rounded-box tessellation
only). A switch over the object type calls one builder per type. Ropes and gear followers are built last because they
attach to other objects, and an object that fails to build becomes a warning. Mass is density × volume ×
`massScale`, clamped to 0.25–90, unless the `mass` parameter is set.

**Bodies and damage.** `SmashBody` (`Scripts/Physics/Simulation/SmashBody.cs`) holds per-object state.
`SimulationContext` (`Scripts/Physics/Simulation/SimulationContext.cs`) owns the body registry, collider lookup,
tickables, signal receivers, a seeded `DeterministicRandom` and the counters, and applies these rules:

| Rule | Behaviour |
|---|---|
| Damage | No damage in the first 0.3 s (`DamageGrace`). Impacts below 45% of `BreakDeltaV` are ignored; above that, the excess accumulates. A body breaks on one impact at or above `BreakDeltaV`, or when accumulated damage reaches its toughness. |
| Breaks | queued until PostStep; debris velocities come from the seeded RNG |
| Impact events (presentation) | speed above 0.9; at most one per body every 70 ms |
| Activation | moving more than 0.25 m or tilting more than 12° (checked every second step) activates a body once and signals its outgoing links |
| Explosions | `Explode` sorts its overlap results, applies impulses and ignites nearby `IIgnitable` crates |
| Destruction | `ComputeDestruction` is the share of counted bodies broken, removed, moved more than 0.6 m or tilted more than 40° |

**Mechanisms.** `Mechanism` (`Scripts/Physics/Mechanisms/Mechanism.cs`) is a MonoBehaviour implementing
`ISimTickable` and `ISignalReceiver`. `Setup` registers it and reads the `mode` parameter: `fire` starts it when the
cannon fires, `signal` waits for a link, and `always` starts it at once. `OnSignal` handles activate, deactivate (or
stop) and toggle. The builder's `Register` adds it to `BuiltLevel.Mechanisms` and the `MechanismIndex`, and to
`ForceFields` if it is an `IForceField`.

| Interface | Declared in | Called by |
|---|---|---|
| `ISimTickable`, `ISignalReceiver` | `Simulation/SimEvents.cs` | `PreStep`; delayed link delivery |
| `IBreakHandler` | `Simulation/SimEvents.cs` | `ExecuteBreak`, through `SmashBody.BreakHandler` (set by the builder) |
| `IIgnitable` | `Simulation/SimEvents.cs` | `Explode`, through the body's break handler |
| `IForceField` | `Simulation/PhysicsSetup.cs` | `TrajectoryPredictor`, for the aim arc and the solver; the mechanism applies its force itself |

`Machines.cs` holds Pendulum, GearMechanism, SpringPad, ContactRelay, Conveyor, Mover, PressurePlate, the force fields
Magnet and GravityZone, PopCrate (break handler, ignitable), RopeMechanism (cut when the projectile's swept path
crosses it, or by a link), Bridge, BridgeLink and `MechanismIndex`. Their per-frame animation only moves objects
without colliders: the plate cap's and spring pad's meshes are children of their colliders, and the belt texture,
rope and pendulum rod have no colliders. A cut rope keeps its freed joint until the level is torn down.

**Fracture, debris, meshes and materials.**

- `Fracturer` (`Scripts/Physics/Meshes/Fracturer.cs`) pre-fractures a `ConvexPolyhedron` with seeded recursive plane
  cuts (Splinter, Shatter or Chunk). `MeshCache` holds render meshes, convex meshes pre-baked with `Physics.BakeMesh`,
  and fracture sets; `ShapeFactory` and `MeshBuilder` build the geometry. Keys round sizes to the millimetre, so
  the first object to ask decides a shared mesh's exact shape. The game therefore builds each level from a cache of
  its own, as each solver replay does.
- `DebrisSystem` (`Scripts/Physics/Simulation/DebrisSystem.cs`) pools up to 600 pieces. Each solver and each game
  attempt has its own pool. A piece fades over 0.35 s when
  its lifetime ends, or oldest first while more than `DebrisBudget` are live; pieces below `killY` are released.
- `MaterialCatalog` (`Scripts/Physics/MaterialCatalog.cs`) defines ten materials in code: density, friction,
  bounciness, `BreakDeltaV`, toughness, fracture style, projectile pass-through, ferrous and transparent flags, and an
  `ImpactSound` (porcelain uses the ceramic sound, concrete the stone sound).

## 5. Gameplay

**Session.** `LevelSession` (`Scripts/Gameplay/Session/LevelSession.cs`) rebuilds the level from its definition for
every attempt, runs the session state machine, spawns projectiles and publishes the bus events. Each attempt gets a
new scene `DS-Attempt-<n>` created with `LocalPhysicsMode.Physics3D` and a new `DebrisSystem`. The previous attempt's
scene is hidden at once and unloaded. The level is built there as the solver builds it, from a `MeshCache` that the
session keeps for the current level (restarts reuse it; a new level or a `HighDetail` change starts a new one). The
30 pre-fire steps (`PhysicsSetup.PreFireSteps`, the solver's 0.5 s) run at once, and the level then holds still until
the shot. A ball below `killY` stays in the simulation until the attempt is decided, as in the solver. The cannon,
projectile and theme decorations use the app's shared `MeshCache`; none of them has a mesh collider. `SessionOptions` sets
intro, arc, detail, seed, projectile override and `RequireAllChainLinks`. `ApplyHint` aims at the recorded solution
plus a random offset of up to 35% of max(0.3°, recorded tolerance).

**Outcome** (`Scripts/Gameplay/Session/Outcome.cs`, shared with the solver):

- `SettleMonitor` ends an attempt when nothing has moved for `settleSeconds` (0.6 s once every target is down), after
  4 s without a simulation event, or at `maxSimulationTime`, but never in the first 0.6 s after firing.
- `OutcomeEvaluator` requires cleared targets and no protected loss (each when the level asks for it), destruction ≥
  `minDestruction`, and every chain link activated if `requireAllMechanisms` is set. Stars: 1 for a win, 2 at
  `twoStarDestruction`, 3 when the chain is also complete (with no chain links: destruction ≥ min(0.95, twoStar +
  0.3)).
- `RequireAllChainLinks`, set by the PerfectChain daily, turns a win with an incomplete chain into a failure.

**Flow rules** (`AppRoot.Flow`). Boosters (Heavy Ball: `heavy` projectile; Second Shot: an
extra shot; Long Sight was retired in save v3, when the full aim path became standard) can be armed only while aiming before the first shot, never in Daily, and are consumed when the first
shot fires. Hints are not offered in Endless; they are free after three consecutive fails and otherwise cost a
rewarded ad. Daily modifiers: HeavyBall overrides the projectile, NoArc hides the arc, PerfectChain sets
`RequireAllChainLinks`.

**Aiming** (`Scripts/Gameplay/Aiming/`). `AimState` clamps yaw, pitch and power to the cannon limits. `AimInput` reads
relative drags from `Pointer.current` and reads the keyboard and gamepad directly; no input actions asset is used.
`TrajectoryPredictor` integrates like PhysX (semi-implicit Euler at the fixed step), adds `IForceField` forces and
sphere-casts each segment against `AimMask` with the ball's full radius, so the arc ends where the ball first
touches anything. `TrajectoryView` draws the arc as camera-facing dots, rebuilt into one dynamic mesh after the
camera moves each frame, and the impact marker. The marker turns green and pulses faster when a release would fire;
the arc dims while the finger is in the cancel circle. `TrajectoryAccuracyTests` (section 10) checks the arc and the
marker against real shots.

**Cannon, projectiles and camera.** Projectile types are `standard`, `heavy` and `bouncy`
(`Scripts/Gameplay/Projectiles/`). `CannonRig` is visual only; its static `MuzzlePosition` and `LaunchVelocity` serve
the session and the solver. `ProjectileFactory.Spawn` creates a new GameObject per shot (no pooling). `CameraDirector`
(`Scripts/Gameplay/CameraRig/CameraDirector.cs`) has the modes Overview, Aim, Action, Victory and Failure; it frames
the level bounds, widens the field of view on portrait screens, and adds trauma shake unless reduced motion is on.
Aim mode (`AimFraming`) is laid out around the HUD. The cannon's pivot always appears low and centred, at 21% of the
screen height, from a fixed distance. The camera's height is solved, by bisection, so the targets land mid-screen.
The camera backs away while the targets would cross the sides or reach the goal chips.

**Feedback** (`Scripts/Gameplay/Feedback/`):

| Component | Behaviour |
|---|---|
| `AudioService` | 20 voices; when all are busy, the voice with the lowest priority-minus-age score is stolen. Each `ImpactSound` allows bursts of 3 per 60 ms. Music crossfades between two sources; ducking only lowers its pitch to 0.97. |
| `AudioLibrary` | generated clips: impacts, shatter, mechanisms, UI, jingles, music |
| `Haptics.cs` | `IHaptics` with `NullHaptics`, `AndroidHaptics` (JNI) and `IosHaptics` (`Assets/Plugins/iOS/DSHaptics.mm`), chosen at compile time by `HapticsFactory`; 50 ms throttle except for success and failure |
| `VfxService` | one ParticleSystem per `VfxKind`; emission scaled by the quality tier |
| `TimeController` | sets `Time.timeScale` for pause and slow motion; never changes the fixed step |
| `FeedbackRouter` | maps `SimulationContext` events to audio, VFX, haptics and camera shake; presentation only |

**Visuals and quality.** `VisualLibrary` (`Scripts/Gameplay/Visuals/VisualLibrary.cs`) is the `IVisualProvider`
asset: prop materials per material (with opaque and transparent fallbacks), special materials and theme palettes (an
unknown theme gets the first). `ThemeDresser` builds the sky dome, lighting, fog, islands and clouds from the palette.
`QualityManager` (`Scripts/App/QualityManager.cs`) lives in App because it edits a runtime copy of the URP asset.
`DetectTier` picks the starting tier from device memory and shader level (desktop: High). Per tier, AppRoot also
switches shadows, post-processing and HDR, and turns decorations off on Low.

| Per tier | High | Medium | Low |
|---|---|---|---|
| render scale | 1 | 0.85 | 0.7 |
| MSAA | 4× | 2× | off |
| shadow distance | 45 | 32 | 20 |
| VFX density | 1 | 0.8 | 0.5 |

Adaptive mode measures 2.5 s windows during play. After two windows in a row below 80% of the target frame rate it
steps down one tier, then waits 4 s. It never steps up.

## 6. Offline level validation

### 6.1 LevelSolver (`Scripts/Gameplay/Solver/LevelSolver.cs`)

Each solver owns a scene `DS-Solver-<guid>` created with `LocalPhysicsMode.Physics3D`, plus its own `MeshCache` and
`DebrisSystem`. It steps the scene manually, builds levels with `NullVisualProvider` and `HighDetail = false`, and
unloads the scene on `Dispose`.

- `Simulate(level, shot, seed = 1)` rebuilds the level, waits 0.5 s, fires with the `CannonRig` launch maths, steps
  until `SettleMonitor` ends, and returns the `OutcomeEvaluator` result, a state hash and step statistics.
- `CheckStability` wakes every body and runs without a shot. Stable means nothing moved 0.05 m or rotated 3°, nothing
  broke and no target was lost.
- `Solve` tries the previous solution, then arcs aimed at each target (a ballistic estimate refined by bisection
  against `TrajectoryPredictor`), then a fan of shots, then refinement around the best. It never varies power.

### 6.2 LevelValidator (`Scripts/Gameplay/Solver/LevelValidator.cs`)

`Version` is `"1.4"`; the file changed several times on 2026-12-13, so check it before relying on details.
`ValidationSettings` defaults are `StabilitySeconds` 4, `MapStep` 0.2°, `MapHalfCells` 3 (7×7), `MinTolerance`
0.25°, `HistoryReplays` 4 and `ReplayCandidates` 6. The runner can override them from
`Library/DominoSmash/validation/settings.json`.

1. **Structure.** Any `LevelValidation` problem stops validation.
2. **Stability.** `ColdStability` runs the 4 s test in a new solver (a fresh physics scene); failure stops.
3. **Solve** with the solver passed in. The content runner, which the level editor's Validate also uses, creates a
   new solver for each level, so a verdict does not depend on the levels validated before it. If no shot wins,
   validation stops.
4. **Aim map.** A 7×7 grid around the best shot, skipping aims outside the cannon limits and ending runs early on
   protected loss. A winning cell's tolerance is its distance to the nearest losing cell (the edge counts as losing
   one cell out) minus half a cell. Validation stops if the best tolerance is under 0.25°.
5. **Replays**, most central aim first, rounded to the stored 0.001° at power 1. Two cold replays in new solvers must
   win with identical state hashes; then four history replays must win, each in a new solver that first hosts one
   decoy shot at a fixed aim offset. If an aim fails, the next aims are tried, up to six, while their own tolerance
   is at least 0.25°.
6. **Record.** The first passing aim goes into `solution` with its own tolerance; `validation` gets the flags,
   aim-map counts, settle time, body and step statistics, `validatorVersion` and `contentHash`.

`ContentHash` is FNV-1a over the JSON of {gravity, cannon, arena, objectives, objects, links}. `IsCurrent(level)`
requires `validated`, `hasSolution`, the current `Version` and a matching hash. Code is not hashed: after a physics
change, only a `Version` bump invalidates records. At runtime the game uses the recorded solution for hints, and the
smoke test plays it.

### 6.3 Content pipeline (`Editor/Levels/`, working folder `Library/DominoSmash/validation`)

```mermaid
flowchart LR
  A["HandcraftedLevels + LevelGenerator"] -->|"1. Write Candidates"| B["candidates/, queue.txt"]
  E["Level Editor: Validate"] --> B
  B -->|"2. Validate Queue (Play Mode test)"| C["validated/, reports/, progress.txt"]
  C -->|"3. Merge"| D["Content/Levels, catalog.json, Addressables, level-validation-report.md"]
```

1. **Write Candidates** (`ContentPipeline.AllCandidates`) takes the 31 handcrafted levels (`HandcraftedLevels.cs`,
   written with the `LevelKit` DSL) plus, by default, 20 generated levels per world from the seeded
   `LevelGenerator.cs`. All are written; a candidate with a current validated copy of the same hash keeps that
   solution and is not queued.
2. **Validate Queue.** `ValidationLauncher` runs the explicit test `ContentValidationRunner.ValidateQueue`
   (`Tests/PlayMode/`) in Play Mode through `TestRunnerApi`. One shared `LevelSolver` validates each entry; the runner
   writes the validated JSON (or deletes a stale one) and a report, and appends a line to `progress.txt`.
3. **Merge** keeps the levels that `IsCurrent` accepts. Handcrafted levels keep their slot order; the rest are sorted
   by a difficulty heuristic and spread over the free slots (17 per world). It rewrites `world`, `index`, `theme` and,
   for generated levels, `difficulty` (all outside the hash). It then writes the catalog and daily pool, deletes
   unused level files, registers the Addressables entries and writes
   [level-validation-report.md](level-validation-report.md).

The Level Editor's Validate button writes a one-entry `queue.txt` for the open level and starts the same runner.

## 7. Meta systems (`Scripts/Meta/`)

`MetaGame` (`MetaGame.cs`) is a facade with no Unity objects, so tests drive it with `MemorySaveStorage` and
`ManualClock`. AppRoot creates it after content loads. It holds the progression, wallet, inventory, daily-reward,
achievement and challenge services, `AdPolicy`, `PurchaseProcessor` and the analytics service passed in. It grants
the starter pack to a fresh save and reports `NeedsConsent` until the first-run prompt is answered for
`ConsentPolicyVersion` 1.

**Save system** (`SaveSystem.cs`, `SaveData.cs`):

| Concern | Implementation |
|---|---|
| Format and version | JSON envelope `{format "DSMASH-SAVE", version, checksum, payload}`; `SaveSchema.Current = 3`; a newer save is refused |
| Checksum | salted SHA-256 of the payload; detects corruption and casual edits, not tampering |
| Atomic write | `FileSaveStorage.WriteAtomic` writes `<slot>.json.tmp` with write-through and flush, then `File.Replace` (falling back to delete and move) |
| Backup and quarantine | Before each write, the current primary is copied to `save_backup` if it decodes. An unreadable primary is copied to `save_unreadable` before it is replaced. |
| Load order | primary, then backup (and re-save), then a fresh save; `LoadedFrom` records which |
| Migration | ordered `ISaveMigration` steps; `MigrationV1ToV2` moves root coins and booster counts into wallet and inventory, maps the old sound and vibration flags and resets consent; `MigrationV2ToV3` refunds retired Long Sight boosters at 40 coins each and queues a one-time notice (`SaveData.notices`, shown on the home screen, at most 8 kept) |
| Sanitizing | Fills null sections and clamps volumes, quality tier, frame rate (30 or 60), sensitivity, coins, stars, destruction, stacks and the daily track. Trims the transaction log to 500 entries. |
| Timing and reset | `MarkDirty` plus `Tick` writes after 0.75 s; `Flush` on pause and quit; purchases and consent save immediately. `ResetAll` deletes all three slots and saves fresh. |

**Economy, progression, rewards and challenges:**

| System | Rules |
|---|---|
| Wallet and inventory (`Economy.cs`) | Coins are capped at 9,999,999 and booster stacks at 99. The starter pack is granted once. Coin prices: Heavy Ball 60, Second Shot 80. Long Sight is retired: `BoosterIds.LongSight` remains only so old saves can be refunded. |
| Products (`ProductCatalog`) | Remove Ads, two coin packs and a booster bundle; `FallbackPrice` feeds the simulated store |
| Purchases (`PurchaseProcessor`) | grants once per transaction id, and non-consumables only once; restore re-adds owned non-consumables |
| Progression (`Progression.cs`) | Linear unlock. A first clear pays 20 coins, each new star 10, and a replay win 3. Best destruction and time are kept; side modes only update statistics. |
| Daily rewards (`Rewards.cs`) | a 7-step track, one claim per UTC day; a missed day pauses the track, and a clock moved backwards never grants extra claims |
| Achievements | `AchievementService`: 11 achievements, each claimed separately after it unlocks |
| Daily challenge (`Challenges.cs`) | `DeterministicRandom(HashString("daily/" + day))` picks the level from the daily pool and a modifier (None, HeavyBall, NoArc, PerfectChain). The day's first win pays 50 + 10 × (stars − 1) coins and extends the streak. |
| Endless (`Challenges.cs`) | `EndlessRun` sorts the pool (built from the daily pool) by difficulty and picks from a window that reaches the hardest levels at depth 25. No level repeats until the pool is used up; one revive is allowed. |

**Ads, analytics and diagnostics.**

- `AdPolicy` (`Monetization.cs`): interstitials only after a win, never before 8 completed levels, at least 3 levels
  and 180 s apart, and never once Remove Ads is owned. Rewarded ads are capped at 12 per UTC day, and a clock moved
  backwards blocks ads. AppRoot asks the policy before every show and records each show.
- `AnalyticsService` (`Analytics.cs`) records nothing without consent, accepts lowercase snake-case names up to 40
  characters with at most 12 parameters, and purges its sinks when consent is withdrawn. Events: `level_start`,
  `level_complete`/`level_fail`, `booster_used`, `economy`, `ad_shown`, plus `purchase` and `hint_used` from AppRoot.
  `LocalFileAnalyticsSink` appends JSON lines to `<data>/analytics/analytics.jsonl`, flushes every 20 events and on
  pause, and rotates the file at 512 KB.
- `CrashReporter` (`Diagnostics.cs`) captures exceptions and asserts. It keeps the first report per fingerprint (type
  plus the top three stack lines), at most 20 per session, in `crashes.log` with up to 24 breadcrumbs. Reports reach
  `ICrashSink`s only with consent, and a `session.lock` file detects unclean exits.

**Platform services:**

| Interface | Implementations | Wired in |
|---|---|---|
| `IAdsService` (`Monetization.cs`) | `SimulatedAdsService` (the UI shows `SimulatedAdModal`) | `AppRoot.CreateMonetization` |
| `IStoreService` (`Monetization.cs`) | `SimulatedStoreService`: instant fake transactions; refuses purchases when `DS_RELEASE_STORE` is defined | `AppRoot.CreateMonetization` |
| `IAnalyticsSink` (`Analytics.cs`) | `LocalFileAnalyticsSink`; `DebugAnalyticsSink` (never registered) | `AppRoot.Awake` |
| `ICrashSink` (`Diagnostics.cs`) | none | none |
| `IHaptics` | Null, Android, iOS | `HapticsFactory` |
| `ISaveStorage`, `IClock` | `FileSaveStorage`, `SystemClock`; tests use `MemorySaveStorage` and `ManualClock` | `AppRoot`, `MetaGame` |

Ads and the store are simulated, and analytics and crash data stay on the device. See
[KnownLimitations.md](KnownLimitations.md) and [Deployment.md](Deployment.md) for what must be connected.

## 8. UI

UI Toolkit without UXML: each screen builds its visual tree in C#. The visual language is in
[DesignSystem.md](DesignSystem.md).

The UI stays on UI Toolkit, without uGUI or TextMeshPro, because it reaches the design system's look on its own:
- SDF text with outlines and drop shadows;
- 9-sliced, tinted art;
- per-element transforms for motion;
- a pooled UI particle layer.

The art and fonts are original or open-licence ([AssetLicences.md](AssetLicences.md)). Both sit on one panel, so
there is no second UI system to keep in step.

- **Panel.** `UI/PanelSettings.asset` scales with the screen from a 1080×1920 reference, in match mode Expand. Its
  theme, `UI/DominoSmashTheme.tss`, only imports Unity's default runtime theme. All project styles are in
  `UI/DominoSmash.uss`, which `AppConfig.Style` references.
- **Fonts.** Every text style names its font: `UI/Fonts/LilitaOne-SDF`, `Fredoka-SemiBold-SDF` or
  `Fredoka-Bold-SDF`. `Editor/Setup/UiAssets.cs` builds these dynamic SDF assets, fills them with the game's
  characters, and keeps them filled in builds.
- **Art.** UI art is individual PNGs in `Resources/UI/Art`, made by `Tools/ui-art`. `Skin` loads each one once;
  `SkinTable` lists their 9-slice borders.

`UiController` (`Scripts/UI/UiController.cs`) does the following:
- registers the 19 screens and modals and the stylesheet;
- applies `Screen.safeArea`, again whenever it or the resolution changes;
- maps Escape to `Router.HandleBack`;
- shows toasts for achievements and purchases;
- toggles the `high-contrast` and `large-text` classes from settings.

The same file declares `PlayModes` (campaign, daily, endless, custom), `PlayContext` and `IAppFlow`.

`UiFoundation.cs` holds the `UiScreen` base and `UiRouter` (registry, `Show<T>`, modal stack, wipes, toasts).
- A screen's `Root` is full-bleed and its `Safe` child is inset by the safe area.
- Whatever `Build` adds to `Root` (backgrounds, shades, scrims, glows) is kept behind `Safe`; only an `Overlay` goes
  above it.
- Screens act through `IAppFlow` and keep their bus subscriptions in a `SubscriptionBag`.

| Kit file (`Scripts/UI/Kit/`) | Contents |
|---|---|
| `Theme.cs` | `Palette`, `Tone` and `Tones` (the slab colour sets), `IconKind` and `Icons` |
| `Skin.cs`, `SkinTable.cs` | Art loading, 9-slicing and tinting; `SkinLayer` |
| `Controls.cs` | `UiKit` builders; the controls `DsButton`, `DsToggle`, `DsSlider`, `Segmented`, `Slab`, `Ribbon`, `Badge`, `CurrencyPill`, `StarsView`, `ProgressBar` and `IconView`; `TouchArea`, which grows small controls to a 120-unit touch area and lets a whole settings row operate its switch |
| `Layout.cs` | Backgrounds, shades, headers, scroll views, cards, the modal frame (`ModalPanel`), `CoachMark` |
| `Motion.cs` | Tweens with easing (pop, slide, fade, shake, breathe, count-up); honours Reduce Motion |
| `UiFx.cs` | Pooled UI particles (bursts, confetti, coins flying to a counter), at most 96 live |
| `LayoutAudit.cs` | The layout check used by the layout test and the screen tour (section 10) |

| File (`Scripts/UI/Screens/`) | Screens |
|---|---|
| `MenuScreens.cs` | SplashScreen, ConsentScreen, HomeScreen, WorldMapScreen, LevelSelectScreen |
| `GameScreens.cs` | HudScreen, LevelStartModal, LevelInfoModal |
| `ResultScreens.cs` | PauseModal, VictoryScreen, FailureScreen, EndlessSummaryScreen |
| `MetaScreens.cs` | SettingsScreen, ShopScreen, AchievementsScreen, CreditsScreen, DailyRewardModal, ConfirmModal, SimulatedAdModal |

`App/Dev/ScreenTour.cs` is compiled into development builds and into builds made with `-screenTour` only. It walks
every screen on a throwaway save, saves a screenshot of each and runs the layout audit on it; `-ds-tour-aim` adds the
aim view of three levels per world.

## 9. Editor tooling and build (`Editor/`)

| Menu (Domino Smash ▸ …) | Code | Does |
|---|---|---|
| Setup ▸ 1. Configure Project Settings | `Setup/ProjectSetup.cs` | layers, physics, TGS, enhanced determinism, timestep; portrait, IL2CPP, ARM64, Android min SDK 26, iOS 16.0 |
| Setup ▸ 2. Generate Assets | `Setup/AssetGenerator.cs` | procedural textures, materials on the `DSProp`, `DSUnlit` and `DSSky` shaders, VisualLibrary with 8 palettes, synthesized audio (`SoundSynth.cs`), PanelSettings, AppConfig, Boot scene |
| Content ▸ 1, 2, 3 | `Levels/ContentPipeline.cs`, `Levels/ValidationLauncher.cs` | section 6.3 |
| Level Editor | `Levels/LevelEditorWindow.cs` | IMGUI window with a live `LevelBuilder` preview; Save, Save as candidate, Validate, Play, Replay solution |
| Build ▸ … | `Build/BuildScripts.cs` | Android APK and AAB, iOS Xcode project, Windows QA build, Addressables content only |

`AssetGenerator.BootSceneProblem()` checks that Boot is the enabled build scene and that its AppRoot has a complete
AppConfig; the build and `BootSceneTests` both call it. `BuildScripts` runs, in order: the Boot scene check; the
content gate `CheckContent` (every catalog level must pass `IsCurrent`, unless `-allowStaleContent` is given); the
build-target switch; the `DS_BUILD_NUMBER` version code; platform settings, with signing read from environment
variables; a clean Addressables build; the player build; and `<output>-build-report.txt`. Failures throw `BuildFailedException`.
Commands and variables are in [Deployment.md](Deployment.md).

## 10. Tests

Counts are test methods / test cases; each `[TestCase]` row counts as one case.

| Edit-mode fixture (`Tests/EditMode`) | Count | Covers |
|---|---|---|
| `AdPacingTests` | 12 / 12 | interstitial thresholds, cooldown, loss rule, Remove Ads, rewarded cap, clock rollback |
| `BootSceneTests` | 1 / 1 | `BootSceneProblem()` returns null |
| `DailyChallengeTests` | 10 / 10 | daily choice and pool, payouts, streaks; `EndlessRun` determinism and no repeats |
| `DeterministicRandomTests` | 13 / 22 | sequences, ranges, FNV-1a reference values |
| `EconomyTests` | 20 / 21 | wallet, inventory, coin purchases, purchase idempotency, the retired Long Sight is neither sold nor given |
| `EventBusTests` | 13 / 13 | ordering, re-entrancy, throwing handlers, `SubscriptionBag` |
| `LevelEditorWindowTests` | 3 / 3 | preview of every shipped level, undo, cleanup (through reflection) |
| `LevelSerializerTests` | 10 / 14 | round trips, clone, malformed JSON, newer schema, catalog lookups |
| `LevelValidationTests` | 15 / 19 | structural checks only, not the physics validator |
| `MetaGameTests` | 7 / 7 | starter pack, consent, campaign and side results, endless records |
| `ProgressionTests` | 15 / 17 | unlocks, stars, coins, worlds, totals, records |
| `RewardsTests` | 10 / 10 | daily track and clock rules, achievements |
| `SaveSystemTests` | 17 / 19 | round trip, backup, recovery, checksum, v1→v2 and v2→v3 migrations (Long Sight refunded once), sanitizing, write failure, reset |
| `ShippedContentTests` `[Category("ShippedContent")]` | 9 / 9 | on-disk catalog and levels: parsing, ids, daily pool, structure, complete and current records |
| **Total** (shared builders live in `TestData.cs`) | 155 / 177 | |

| Play-mode test (`Tests/PlayMode`) | Attributes | Covers |
|---|---|---|
| `SessionSmokeTests` (1) | `[Category("Smoke")]`, `[Timeout(300000)]` | Boots `Boot` with a temporary data folder and plays level 1 with its recorded solution. Checks the victory screen, stars, unlock, save file, next level and Home. |
| `ShippedLevelTests` (3) | `[Category("Content")]`, `[Timeout(900000)]` (the game-session test 1800000) | Every shipped level stands still. Recorded solutions are current, win and replay bit-identically from a cold start. The real `LevelSession` plays each one, after other levels in campaign and reverse order, to a win in the validator's exact final state. Editor only. |
| `TrajectoryAccuracyTests` (1) | `[Category("Trajectory")]` | Fires real shots in 17 shipped levels (every 8th in campaign order, so every world is covered): the recorded solution and two nearby aims each. The aim arc must follow the real ball within 1 cm. The impact marker must be within 3 cm of where the real ball first touches, measured by sweeping the ball along its recorded flight. That touch must be on the predicted object, in the predicted physics step (±1), and the engine must report the contact there. Prints a per-shot table. |
| `LayoutTests` (1) | `[Category("Layout")]` | Walks every screen and modal (the screen tour's walk) at four simulated shapes: 16:9 and 20:9 phones, a notched phone with a simulated safe area, and a 4:3 tablet. `LayoutAudit` checks each one. Tappable controls must be inside the safe area. Each must take taps across its whole touch area, at least 120 units: the audit asks the panel what it picks at eight points around the area. Text must fit its box. Controls must not overlap. |
| `ContentValidationRunner.ValidateQueue` | `[Explicit]`, `[Category("ContentValidation")]`, `[Timeout(int.MaxValue)]` | a pipeline step, not a regression test |

PlayMode tests that boot the game close it again in their teardown (`TestIsolation.CloseGame`), so a later test does
not run under the game's frame-rate cap.

`AnalyticsService`, `CrashReporter`, the simulated store and ads, `QualityManager` and the physics classes have no
tests of their own; physics is exercised through the smoke, shipped-level, trajectory and level-editor tests. Results
are in [TestReport.md](TestReport.md).

## 11. How to extend

**New object type.**
1. Add the id to `LevelObjectTypes` and its `All` list, which structural validation and the editor's type popup read.
2. Add a `case` to the switch in `LevelBuilder.cs` and a builder in `.Props.cs` or `.Mechanisms.cs`. Like the existing
   builders, take meshes from `MeshCache`/`ShapeFactory`, use a box collider or a pre-baked convex hull, call
   `AddSmash` (plus `AttachFracture` if it breaks), and take materials only from `IVisualProvider`.
3. Read options with `GetFloat`/`GetText`. Add a `LevelKit` helper and an entry in `LevelEditorWindow.ShowAddMenu`.

**New mechanism.**
1. Subclass `Mechanism`, override `Tick`, `OnStarted` or `OnSignal`, build it in `LevelBuilder.Mechanisms.cs` and call
   `Register`.
2. Implement `IForceField` if the aim arc and solver must see its force, or `IBreakHandler` (assigned to
   `SmashBody.BreakHandler`) for break behaviour.
3. Change state only in the step callbacks, use `Context.Random` rather than `UnityEngine.Random`, and sort overlap
   results with `PhysicsQuery`.

**New material.**
1. Add the id to `MaterialIds.All` and a `MaterialDef` to `MaterialCatalog`.
2. Reuse an `ImpactSound`, or add one with an `AudioLibrary` array, a `ForImpact` case, a `SoundSynth.Impact` variant
   and its generation step.
3. Add a `Looks` entry in `AssetGenerator` and rerun Setup ▸ 2.

**New world.**
1. Add a `WorldInfo` to `ContentPipeline.Worlds`, a palette to `AssetGenerator.Themes()` and the theme to
   `LevelEditorWindow.Themes`.
2. Optionally add a case to `LevelGenerator.Pick`; without one, the world uses only the shared templates.
3. Add handcrafted levels and update `ShippedContentTests.ExpectedWorlds`, then rerun Setup ▸ 2 and Content 1–3.

**New level.** Either add a `LevelKit` method to `HandcraftedLevels` (its `index` is its slot) and run Content 1–3,
or use the Level Editor: Save as candidate, Validate, then Merge. Merge treats ids not in `HandcraftedLevels` as
generated and may drop them. If a code change alters physics outcomes, bump `LevelValidator.Version` and revalidate.

**Platform service (for example, a real ads SDK).**
1. Implement `IAdsService` in an adapter in App, or in a new assembly that App references, so Meta stays free of the
   SDK. Map SDK callbacks to `AdResult` and return `IsSimulated = false`.
2. Construct it in `AppRoot.CreateMonetization` and start the SDK only after consent (the interface has no init or
   consent hook beyond `SetPersonalized`). Pacing stays in `AdPolicy`.
3. A store adapter implements `IStoreService` and grants only through `PurchaseProcessor.Grant`; release builds must
   define `DS_RELEASE_STORE`. Analytics and crash backends are added with `AddSink` in `AppRoot.Awake`.

## 12. Known architectural gaps

Service stand-ins and unmeasured areas are in [KnownLimitations.md](KnownLimitations.md). These are gaps in the code.

**Content and validation**

- **Content hash.** It includes cosmetic fields (`previewFraction`, start aim, colour variant) and ignores code, so
  records go stale only when someone bumps `LevelValidator.Version` (it went from 1.2 to 1.4 on 2026-12-13, after
  which all 136 shipped levels were revalidated and merged). The `contentHash` comment in `LevelDefinition.cs`
  describes a different scope.
- **Report text.** The merge report's description of the checks is hard-coded in `ContentPipeline`, so it must be
  edited by hand whenever the validator changes.
- **Editor levels.** Merge treats editor-made levels as generated, and the editor's Validate overwrites the shared
  `queue.txt` and `progress.txt`.
- **Statistics and power.** `report.simulations` omits the cold stability run and relies on a static counter
  (`_coldReplays`). The solver never varies power: every recorded shot uses power 1 and no shipped level enables it.

**Gameplay model**

- `OutcomeEvaluator` reports `TargetsRemaining` when the destruction or chain objective is what failed.
- `LevelModes` other than endless have no effect, though the Level Editor offers them; their names overlap with
  `PlayModes` in UI.
- Level migration has no version-specific steps, and the catalog has no version check.
- `AudioService` ignores the new sound's priority when stealing a voice; music ducking changes only pitch.

**Duplicated constants.** The Addressables address and label (`AppConfig`, `ContentPipeline`); the validation folder
(`ContentPipeline`, `ContentValidationRunner`); the content folder (`ContentPipeline`, `LevelContentLoader`,
`BuildScripts`, two tests); the world and theme lists (`ContentPipeline`, `AssetGenerator`, `LevelEditorWindow`,
tests).

**Unused code.** `ServiceRegistry` (its comment names a nonexistent `GameApp`); `StateMachine<T>`; the spring helpers in
`Core/Smoothing.cs` (spring pads are a separate, used mechanism); `DebrisSystem.Prewarm`; `ProjectileFactory.TrailMaterial` and `VisualLibrary.Trail` (never connected);
`SessionOptions.ExtraShots`; `FailReason.Abandoned`; `LevelSession.StateChanged` (used only by a test); the context events `Activated` and
`Fire`; `DebugAnalyticsSink`; the Whoosh clip; the save fields `language`, `playSeconds` and `boostersShown`; and the
catalog `contentVersion`, which nothing reads at runtime.

**Stale comments and setup.** `ComponentPool` claims VFX, audio and projectile pooling. `LevelSolver` mentions an
endless generator and `ILevelRepository` other implementations; neither exists. `DebrisSystem` promises a per-device
budget, but the budget is a constant. The `Layers` warning names a menu that does not exist. `ConfigureLayerMatrix`
runs twice at startup, and the only Sensor-layer object (the gravity zone) has no collider.

**Platform and build**

- **Simulated store.** No build defines `DS_RELEASE_STORE`: neither the project settings nor `BuildScripts` set it.
  Every build therefore ships the simulated store, which grants purchases. Deployment.md's release checklist now
  requires the define for store builds.
- **Store interface.** `IStoreService` has no channel for deferred or re-delivered purchases and no confirm step.
- **Build settings.** `BuildScripts` restores the Android keystore settings, but not the iOS team and
  automatic-signing settings, the desktop window settings or the build number. Deployment.md says so.
- **Save errors.** Save write failures and backup or fresh recoveries are only logged; the player is never told.
- **Packages and leftovers.** `com.unity.purchasing` is installed (with `Assets/Resources/BillingMode.json`) but no
  assembly references it. Template leftovers remain: `Assets/Scenes/SampleScene.unity`, `Assets/Readme.asset`,
  `Assets/TutorialInfo`, and `Assets/InputSystem_Actions.inputactions` (registered as project-wide actions, unused
  by game code). The folders `Scripts/Gameplay/Modes`, `UI/Uss` and `UI/Uxml` are empty.
