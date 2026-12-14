> **Historical baseline.** See [Gameplay overhaul](GameplayOverhaul.md) for the current controls, levels, build status and test results.

# Feature matrix

This page traces the brief section by section to what this repository contains. It then compares the game with
the quality benchmark, using only that game's public store listing.

The traceability rows come from a read-only sweep of the code and content on 2026-12-13. Later changes are noted
where they matter. The premium UI and gameplay overhaul (branch `feature/premium-ui-gameplay-overhaul`) updated the
rows for §8, §11, §15, §16 and §18. "Not built" means there is no implementation; "Stand-in" means an interface with a local
simulation in place of a real SDK.

Legend: **Done** · **Partial** · **Stand-in** · **Not built** · **Unverified** (needs devices or players).

## Summary

| § | Area | Status | Main gaps |
|---|---|---|---|
| 3 | Technology stack | Done, with stand-ins | Analytics, crash reporting, IAP and ads are stand-ins; `git lfs install` not run |
| 4–5 | Core concept and loop | Done | Feel unverified with players |
| 6 | Chain-reaction system | Mostly done | Seesaws, ceramic jars and suspended platforms exist in code but appear in no level; magnets only attract |
| 7 | Physics engine | Done | Each attempt runs in its own physics scene and reproduces the validated simulation on this PC; ARM64 unverified |
| 8 | Cannon and projectiles | Partial | 2 of 7 projectile types in play (standard, heavy); no power drag; the hint reveals the solution |
| 9 | Destruction and game feel | Done in code | No replay or highlight camera; feel unverified |
| 10 | Graphics and art direction | Partial | Procedural primitives, no art pass; soft shadows off on mobile; "Test store" labels |
| 11 | Camera | Done | Snaps on level load. The aim view is laid out around the HUD |
| 12 | Levels and progression | Partial | World themes differ from the brief; worlds 7–8 mostly easy; most levels generated |
| 13 | Level editor and pipeline | Done, with gaps | No grid snapping or palette drag; parameters edited as raw values; validation records simulation cost but does not gate on it |
| 14 | Game modes | Partial | Classic, Daily and Endless built; Perfect Reaction only as a daily modifier; Precision folded into Classic; no Expert; Endless is not "relaxed" |
| 15 | UI and screens | Mostly done | No cosmetic inventory, separate onboarding flow or support link; reviewed on desktop screenshots only |
| 16 | Audio and haptics | Mostly done | No aiming or rolling sounds; haptic strength not user-adjustable |
| 17 | Performance | **Unverified** | No device measurements; see [PerformanceReport.md](PerformanceReport.md) |
| 18 | Android and iOS | Partial | Debug-signed Android builds; iOS exported only (no Mac) |
| 19 | Progression and rewards | Partial | No cosmetics |
| 20 | Monetisation | Stand-in | Simulated store and ads; no receipt validation |
| 21 | Offline and persistence | Done | No cloud save (optional in the brief) |
| 22 | Analytics | Partial | Local sink only; no tutorial, session-length, abandonment or retention events |
| 23 | Architecture | Done | Some modules are folders inside a shared assembly rather than separate modules |
| 24 | Security and privacy | Done for an offline game | No purchase verification (no real purchases yet) |
| 25 | Testing | Partial | Automated suites only, all passing; no device or extended-session tests ([TestReport.md](TestReport.md)) |
| 27 | Deliverables | Partial | See [Deliverables](#27-deliverables) |
| 29 | Acceptance criteria | **Not met** | Device builds and device performance are unverified; see [Acceptance criteria](#29-acceptance-criteria) |

## Traceability by section

### §3 Technology stack

| Item | Status | Notes |
|---|---|---|
| Unity, C#, URP, PhysX | Done | Unity 6000.7.0f1 (the installed editor), URP 17.7, built-in PhysX |
| Addressables | Done for levels | Level catalog and level files load through Addressables; other assets are direct references |
| UI Toolkit | Done | All screens |
| Versioned save system | Done | Schema version, migration, checksum, atomic writes, backup and quarantine |
| Analytics, crash reporting | Stand-in | Consent-aware services with local sinks |
| IAP, ads | Stand-in | `SimulatedStoreService`, `SimulatedAdsService` |
| Git LFS | Partial | Rules in `.gitattributes`; `git lfs install` is a per-machine step ([Deployment.md](Deployment.md)) |

### §6 Chain-reaction system

**Done:**
- Objects: wooden blocks, glass, stone bricks, concrete, crystals (targets), ice, dominoes, boulders, pendulums,
  gears, hanging weights, springs, moving platforms, pressure plates, magnets, ramps, conveyors, breakable ropes,
  collapsing bridges, pop crates (fictional explosives).
- Behaviours: delayed reactions (crate fuses), elastic collisions, energy transfer, structural collapse,
  material-specific weaknesses, interconnected structures (links and chain links), protected targets,
  timing-based mechanisms.

**Partial:**

| Item | Notes |
|---|---|
| Ceramic pots | The `jar` type exists but no level uses it |
| Metal beams | Metal blocks only (world 7); no beam shape |
| Seesaws | Built in code but in no level, and missing from the editor's Add menu |
| Suspended platforms | Ropes hang weights only; two levels have rope bridges |
| Magnets | Attraction only; repulsion is unused |
| Gravity changes | Upward lift zones only; every level uses the same gravity |
| Moving targets | Only two levels move targets (on conveyors) |
| Configurable physical properties | Per-object mass and strength; material constants live in code (`MaterialCatalog`) |
| Teaching mechanics progressively | One mechanic family per world. World 3's description promised seesaws; corrected to "Pendulums, pressure plates and gears". |

### §7 Physics engine

**Done:**
- Rigidbody motion, collisions, momentum and angular momentum, torque, friction, mass distribution, gravity,
  rebounds, rolling, sliding, structural instability.
- Joint breakage, impact forces, cascading destruction, material responses, pre-fractured meshes (deterministic
  slicing), pooled debris, no canned animations.
- Safeguards: tunnelling prevention (CCD on fast bodies), a kill plane, the stability gate in validation, and
  velocity and depenetration limits.
- Tuning: settling detection, solver iterations, selective CCD, interpolation, layers, sleeping, a fixed timestep
  with rendering decoupled.
- No reliance on bit-exact determinism: aim tolerance plus scene-history replays.

**Per-attempt physics scenes:** every attempt runs in its own physics scene with a fresh debris pool, stepped
exactly as the validator steps it. On this PC the real game session plays every stored shot to the validator's
final state, also after other levels ([TestReport.md](TestReport.md#recorded-shots-in-the-real-game)).

**Unverified:** behaviour on ARM64 devices.

### §8 Cannon and projectiles

**Done:**
- Aiming: drag anywhere to aim; lifting the finger fires once the aim has held still; a cancel circle where the drag
  began; a FIRE-button option.
- Aim guide: every player sees the full arc to the first contact, with an impact marker. The arc includes force
  fields. *Long Sight* was retired, and owners got 40 coins for each one.
- Measured accuracy: `TrajectoryAccuracyTests` fires real shots ([TestReport.md](TestReport.md)).
- Feedback: recoil, muzzle flash, camera impulse, trails, material-specific impacts.
- Projectiles: standard and heavy balls. The standard ball solves every level, and no projectile is sold.

**Partial or not built:**

| Item | Status | Notes |
|---|---|---|
| Drag-to-power | Partial | A power slider exists, but every level fixes the power |
| Aim assist that doesn't reveal the solution | Partial | The hint points the cannon near the recorded solution |
| Magnetic ball | Partial | The standard ball is ferrous; there is no dedicated magnetic ball |
| Bouncy ball | Partial | Defined, but used in no level |
| Penetrating, shockwave, precision balls | Not built | |
| Projectile pooling | Not built | One projectile object per shot (one shot per attempt) |

### §9 Destruction and game feel

**Done:** material-specific debris, dust, impact flashes, subtle screen shake (toggle), haptics, slow motion on
the final target (toggle), final-target emphasis, reward animations, button feedback.

**Partial:**
- Sound layering: priorities and chain chimes, but no layered music.
- Cinematic highlights: live framing only, with no replay.

**Unverified:** "visually convincing" destruction and particle quality need human review on devices.

### §10 Graphics and art direction

**Done:**
- Rounded procedural props, one consistent prop shader, ambient lighting per theme.
- Fog, bloom and vignette; distinct mechanism materials.
- Only the game's scene is in the build.

**Partial:**
- Models are procedural primitives, not modelled assets.
- Soft shadows are off in the mobile URP asset.
- There are no reflection probes; a rim term stands in for reflections.
- Store and ad stand-ins are labelled "Test store" or "Simulated ad".
- Unity template files remain in `Assets` but are not built.

**Unverified:** subjective criteria (attractive colours, clean composition, commercial look) need an art review.

### §11 Camera

**Done:** overview, transition to aim, projectile tracking, chain-reaction framing, impact impulses, auto
framing, victory move, reduced-motion option.

**Partial:** the camera snaps on level load.

**Unverified:** whether it ever obstructs the view or causes discomfort needs playtesting.

### §12 Levels and progression

| Item | Status | Notes |
|---|---|---|
| Eight worlds | Partial | Eight worlds of this game's own ([GDD.md §8](GDD.md#8-worlds)). The brief's *Chaos City* and *Master of Destruction* have no equivalent. |
| 30 polished levels | Partial | 31 handcrafted levels ship; "polished" is not playtested |
| ≥ 100 validated levels | Done | 136 levels (31 handcrafted, 105 generated), all with current validation records |
| Architecture for 1,000+ levels | Done | Addressables label plus catalog; levels are data |
| Gradual difficulty | Partial | Sorted within each world; worlds 7–8 are mostly rated easy |
| Daily puzzles | Done | Daily pool from the validated catalog |
| Configurable objectives | Done | Every level uses the default objective set |
| No uncontrolled generation | Partial | Generated levels are seeded and filtered by the validator, but have had no human review |
| Every level fully tested | Partial | Physics-validated; readability and satisfaction untested |

### §13 Level editor and content pipeline

**Done:** placement and rotation, cannon and camera setup, target and protected roles, objectives, difficulty
metadata, simulation preview (Play Mode), automatic stability checks, solution recording, validation, JSON export
and import, a data-driven format, and batch replay that rejects impossible and unstable levels.

**Partial:**
- Placement: the Add menu plus the Scene move tool instead of drag-and-drop; 0.1 m snapping on add; "Snap onto
  floor"; no grid.
- Material, rigidbody and joint settings are edited as raw parameters.
- *Duplicate* copies objects, not whole levels.
- Simulation cost (peak step, awake bodies) is recorded and reported, but nothing is rejected for it.

### §14 Game modes

| Mode | Status | Notes |
|---|---|---|
| Classic | Done | The primary mode (the campaign) |
| Perfect Reaction | Partial | Only the daily *Perfect Chain* modifier |
| Precision | Partial | Clearing targets while protecting valuables is part of every Classic level; no separate mode |
| Endless Destruction | Partial | Endless runs exist, but with normal objectives; a run ends at the first failure (one rewarded revive) |
| Daily Challenge | Done | |
| Expert | Not built | |

### §15 UI and screens

**Done:**
- Screens, all redesigned in one design system ([DesignSystem.md](DesignSystem.md)):
  - splash, privacy consent, home, world map and level select;
  - the gameplay HUD with the level-start card and the level-info sheet;
  - pause, victory, failure and endless summary;
  - shop, settings, achievements, credits, daily gifts, confirm and simulated ad.
- HUD: the goal chips and the objective line stay on screen during play. The info (?) button pauses and explains
  the level.
- Behaviour:
  - touch areas of at least 120 units (about 44 pt), checked by an automated layout test at four screen shapes;
  - transitions, button animations, safe areas and icons.

**Partial or not built:**

| Item | Status | Notes |
|---|---|---|
| Loading screen | Partial | Content loads behind the splash at start-up; nothing loads between levels |
| Onboarding | Partial | HUD coach marks teach aiming, firing, cancelling and protecting; level hints in World 1; no separate flow |
| Daily challenge screen | Partial | Starts from a Home button; there is no dedicated screen |
| Booster selection | Done | Picked on the level-start card; also in the HUD |
| Rewards screen | Partial | Daily-reward modal and achievements screen |
| Cosmetic inventory | Not built | |
| Privacy and support | Partial | Privacy choices in Settings; no support contact or privacy-policy link |
| Restore purchases | Stand-in | |
| Premium typography | Done | Lilita One and Fredoka (OFL); display text outlined and shadowed |
| Accessible contrast | Partial | High-contrast mode covers the aim arc and hints |

**Unverified:** spacing, hierarchy, a minimal HUD and one-handed use were reviewed only on desktop screenshots at
four window shapes. They need a design review on devices.

### §16 Audio and haptics

**Done:** firing, wood, glass, stone and metal impacts, chain progression, victory and failure, rewards,
buttons, pooled voices, collision thresholds, pitch variation, priorities, overload prevention, independent
volume controls.

**Partial or not built:**
- No aiming sound: a whoosh clip exists but is never played.
- No rolling sound.
- Generic wood impacts for dominoes.
- Mechanism sounds only for springs, plates, ropes and bridges.
- No dedicated sound for the final destruction (a chime plays).
- Haptics are on or off only; the brief asks for adjustable intensity.

### §17 Performance

The techniques and their status are in [PerformanceReport.md](PerformanceReport.md#techniques-from-the-brief).
Every runtime target is **Unverified**: there are no device measurements.

### §18 Android and iOS

**Done in configuration:** ARM64, App Bundle, Vulkan + OpenGL ES 3 and Metal, portrait, cutouts and safe areas,
Android lifecycle and back button, iPhone + iPad, interruptions (save on pause).

**Partial or not built:**

| Item | Status | Notes |
|---|---|---|
| Release signing | Partial | Environment-variable keystore support; builds here use the debug key |
| Google Play Billing, App Store IAP | Stand-in | |
| Apple privacy | Partial | Consent screen and settings; check the exported Xcode project's privacy manifest before submission ([Deployment.md](Deployment.md)) |
| Xcode archive, TestFlight | Not built | Needs a Mac and signing credentials |
| iOS minimum version | Fixed | The setup script now sets 16.0, matching the project |
| 90/120 Hz | Not built | 30 or 60 FPS only |
| Tablets | Unverified | The layout test and the screen tour check a 4:3 tablet shape on desktop; untested on a real tablet |
| Device behaviour | Unverified | [DeviceCompatibility.md](DeviceCompatibility.md) |

### §19 Progression and rewards

**Done:** world unlocks, completion, coins, boosters, achievements, daily challenges, a daily reward track that
never resets on a missed day, rewards for skill rather than spending.

**Not built:** cannon skins, projectile skins, unlockable environment themes.

**Unverified:** economy balance.

### §20 Monetisation

**Done in rules:**
- Ad placement: no ads during gameplay; no interstitial after a failure or before level 8, and at most one
  every third level with a 180 s cooldown; rewarded ads capped at 12 a day.
- Store behaviour: no duplicate fulfilment, failed and cancelled purchases handled, remove-ads.
- Design: no deceptive buttons or fake scarcity, nothing mandatory to buy.

**Stand-in:** rewarded and interstitial ads, the store, restore purchases and prices (shown as test prices).

**Not built:**
- Cosmetic purchases, premium content and receipt validation.
- A runtime switch to disable ads or IAP (`SimulatedAdsService` and `SimulatedStoreService` are swapped in code).

### §21 Offline and persistence

**Done:** full offline play; saves current and completed levels, coins, unlocked worlds, boosters,
achievements, settings, tutorial progress and entitlements; versioned schema, atomic writes, backup and recovery,
migration, corruption detection; no account needed.

**Not built:** cosmetic save data (no cosmetics) and cloud sync (optional in the brief).

### §22 Analytics

**Done:** level start, complete and fail with attempt counts, boosters, ads, economy and purchases; no personal
data; consent.

**Partial or not built:**
- Purchase conversion: only successful purchases are recorded.
- Crash reporting: a local crash log only.
- Not built: tutorial completion, session duration (`playSeconds` is never written), abandonment, retention,
  device performance.
- Stand-in: the sink is a local file.

### §23 Architecture

**Done:** separate assemblies for Core, Levels, Physics, Gameplay, Meta, UI, App, Editor and Tests; an event bus;
constructor injection from a composition root (`AppRoot`); explicit session state machine; error handling and
structured logging; no backend.

**Partial:**
- Cannon, camera, audio and the other gameplay modules are folders inside the Gameplay assembly.
- Economy and progression live together in Meta.
- Some configuration is constants in code (the material catalog, the economy).

See [Architecture.md](Architecture.md).

### §24 Security and privacy

**Done:**
- Economy safeguards: balance caps, clock-tamper guards, checksummed saves treated as untrusted.
- Input validation of level files.
- No network traffic.
- Consent management.
- No secrets in the project: signing comes from environment variables.

**Not built:** purchase verification, which is needed once real IAP is connected.

### §25 Testing

See [TestReport.md](TestReport.md).
- **Done:**
  - automated EditMode suites;
  - PlayMode tests for boot and every shipped level;
  - a 351-candidate physics validation.
- **Not done:**
  - device tests, extended sessions and interruption tests on phones;
  - UI tests;
  - playtests.

### §27 Deliverables

| Deliverable | Status |
|---|---|
| Complete Unity project, all source code | Done (`DominoSmash/`) |
| Original or licensed 3D assets, materials and shaders | Done: procedural meshes, generated materials, three custom shaders ([AssetLicences.md](AssetLicences.md)) |
| Animation assets | Partial: motion is procedural (camera, cannon, UI tweens); there are no animation clips |
| Sound effects | Done: synthesised offline |
| Gameplay, application UI | Done |
| At least 100 validated levels | Done: 136 |
| Custom level editor | Done |
| Android APK, Android App Bundle | Done: 42.2 MB APK and 41.8 MB AAB, both debug-signed and not yet installed on a device ([TestReport.md](TestReport.md#builds)) |
| iOS Xcode project | Done: exported on Windows; not compiled, which needs a Mac |
| iOS archive | Not done: no Mac or signing credentials |
| Automated tests | Done |
| Performance benchmark report | Partial: budgets and desktop measurements only |
| Device compatibility report | Partial: configuration only; no device tested |
| GDD, architecture, asset licences, deployment, known limitations | Done |

### §29 Acceptance criteria

| Criterion | Status |
|---|---|
| The core game is genuinely playable | Met on desktop (Play Mode); unverified on devices |
| One-shot mechanic functional and satisfying | Functional; "satisfying" is unverified with players |
| Chain reactions driven by actual physics | Met |
| Visual quality commercially competitive | Not verified, and unlikely without an art pass |
| All production levels have validated solutions | Met. The real game session plays every stored shot to the validator's exact final state, also after other levels ([TestReport.md](TestReport.md#recorded-shots-in-the-real-game)) |
| Android and iOS builds function correctly | **Not verified**: no build has run on a device |
| Target-device performance measured and documented | **Not met** |
| Progress saved reliably | Met in automated tests |
| Offline gameplay works | Met |
| Core interactions contain no placeholders | Partial: store and ad stand-ins are labelled as simulated |
| No known critical or release-blocking bugs | Not met for release: real store, ads and signing are missing |
| All assets original or appropriately licensed | Met |
| Architecture supports future expansion | Met |

## Comparison with the benchmark

*Royal Smash! – Physics Puzzle* served only as a quality reference. This comparison uses only facts from its public
Google Play listing. No code, art, audio, branding, layouts or level designs were taken from it.

| Aspect | Benchmark (public listing) | Domino Smash (this build) |
|---|---|---|
| Core action | Aim a cannon by angle and power, then fire | Drag to aim by direction and elevation, then fire one shot; levels use a fixed power |
| What breaks | Jars and stones | Crystal targets, breakable wood, glass, stone, ice and concrete; protected vases must survive |
| Chain reactions | Yes | Yes: dominoes, mechanisms, ropes, magnets and pop crates, all physics-driven |
| Progression | Clear a stage to unlock the next | Linear unlocks across 8 worlds; stars, coins and achievements |
| Monetisation | Contains ads and in-app purchases | Ad pacing and store flows built against stand-ins; nothing live |
| Reception | 4.5★ from about 587K reviews, 10M+ downloads | Unreleased; no players yet |
