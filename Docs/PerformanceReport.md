> **Historical baseline.** See [Gameplay overhaul](GameplayOverhaul.md) for the current controls, levels, build status and test results.

# Performance report

> **No figure in this report was measured on a phone or tablet.** The brief's targets (a stable 60 FPS on
> mid-range and high-end devices, a 30 FPS fallback, no leaks, no excessive battery use or thermal throttling) are
> **not demonstrated**. This report covers three things:
> - the budgets built into the code;
> - physics cost per level, measured on a desktop PC, which shows where the load is;
> - the size of the builds.
>
> Measuring on devices is the first item in [What blocks a store release](ProductionPlan.md#what-blocks-a-store-release).
> Device coverage is in [DeviceCompatibility.md](DeviceCompatibility.md).

## Targets from the brief

| Target | Status |
|---|---|
| Stable 60 FPS on defined target devices | Not measured. 60 FPS is the default target (`Application.targetFrameRate`). |
| Stable 30 FPS fallback for constrained hardware | Settings › Graphics › Frame rate offers "30 FPS (battery saver)" or "60 FPS"; not measured |
| Higher refresh rates where validated | Not implemented: the frame-rate choice is 30 or 60 only |
| Minimal gameplay stuttering | Not measured. Physics is capped at four steps per frame (`Time.maximumDeltaTime`), so a slow device slows the game instead of spiralling into longer frames. |
| Fast level restarts | Restart builds the level into a new, empty physics scene, with no scene file to load and no loading screen, reuses the level's meshes and runs 30 hidden physics steps. Restart time is not measured. |
| No progressive memory leaks | Not measured; there were no 30-minute or extended-session tests |
| No excessive battery use, no major thermal throttling | Not measured |
| No unnecessary network requests | The game has no networking code. Unity Services (analytics, crash and performance reporting) are switched off in the project settings, and no cloud project is linked. The analytics events go to a local file only. The installed Unity IAP package adds Google Play Billing and Google's logging library to the Android build, but the game never starts them. No traffic was measured on a device. |

## Techniques from the brief

| Technique | Status in this build |
|---|---|
| Object pooling | Debris fragments (`DebrisSystem` with `ComponentPool`) and audio voices. Effects are emitted from shared particle systems with per-burst parameters, so nothing is instantiated per effect. |
| GPU instancing | Enabled on the generated prop materials |
| SRP Batcher | On in both URP assets |
| Efficient mesh rendering | Meshes are generated once per shape, size and material, and shared through `MeshCache`. The aim arc's dots are one dynamic mesh, one draw call, rebuilt each frame while aiming (at most 160 quads) |
| Texture atlasing | Not done. The 3D scene uses 12 small procedural detail textures. The interface uses 139 separate images and three font atlases (1024 × 1024 SDF, one per font, pre-filled with every character the game uses). Draw calls per screen were not measured. |
| Texture compression | 3D detail textures: the platform default format. Interface images: ASTC 4×4 on Android and iOS, no mipmaps, at most 2048 px. Together they are 12.2 megapixels, about 12 MB of texture memory once all are loaded (ASTC 4×4 stores one byte per pixel) |
| Level-of-detail systems | None. Props have one mesh each; the Low tier uses one bevel segment on box-shaped props instead of two. |
| Frustum and occlusion culling | Unity's frustum culling only; no occlusion culling (levels are built at runtime) |
| Adaptive particle budgets | Particle density 0.5× on the Low tier, 0.8× on Medium and 1× on High |
| Efficient collision geometry | Box, sphere and capsule colliders, plus convex hulls for round shapes |
| Physics sleeping | Every body starts asleep; sleep threshold 0.008 |
| Limited active rigidbodies, pooled debris | At most 160 debris fragments; above that the oldest and smallest fade first |
| Asynchronous loading, Addressables | Level content (catalog and level files) loads through Addressables at start-up |
| Memory-efficient audio | Mono. Music is Vorbis, compressed in memory and loaded in the background; effects are ADPCM. |
| Shader optimisation, reduced overdraw | Three small custom URP shaders replace URP Lit: props use wrapped diffuse, normalised Blinn-Phong specular, rim light, main-light shadows and fog, with opaque and transparent props sharing one shader so the SRP Batcher can batch them; plus unlit effects and a sky. No overdraw work. |
| Minimal garbage collection during gameplay | Not measured. Pools avoid most per-frame allocations, but no profiler capture confirms it. |

## Budgets in code

**Physics** (identical on every device and quality tier; `PhysicsSetup`):

| Setting | Value |
|---|---|
| Fixed timestep | 1/60 s; slow motion changes `Time.timeScale` only, never the step |
| Solver | TGS, 8 position / 2 velocity iterations, enhanced determinism |
| Sleep threshold, contact offset | 0.008, 0.01 m |
| Max physics steps per frame | 4 |
| Debris budget | 160 active fragments |

**Rendering tiers** (`QualityManager`; works on a runtime copy of the URP asset):

| Tier | Render scale | MSAA | Shadow distance | Effects density | Bevel segments on box props |
|---|---|---|---|---|---|
| High | 1.0 | 4× | 45 m | 1.0× | 2 |
| Medium | 0.85 | 2× | 32 m | 0.8× | 2 |
| Low | 0.7 | Off | 20 m | 0.5× | 1 |

The starting tier comes from the platform and memory:
- Desktop: High.
- iPhone: High from 3.5 GB of RAM, otherwise Medium.
- Android: Low below 3 GB or below shader level 4.5, Medium below 6 GB, otherwise High.

During play, the game drops one tier after two consecutive 2.5-second windows below 80% of the target frame rate,
and never steps back up within a session. Players can also choose the tier in Settings › Graphics › Quality
(Auto, Low, Medium, High). These thresholds are heuristics that have not been tuned on devices.

## Physics cost of the shipped levels (desktop)

The validator measured all 136 shipped levels on the development PC: an Intel Core i5-11300H laptop with 15.7 GB of
RAM, running Windows 11 and the batch-mode editor. The editor uses Mono scripting, not the IL2CPP player. A *step* is
one 1/60 s tick: the game's own simulation logic (mechanisms, damage, fracture, debris) plus the PhysX step.
**These are not device measurements**, and a phone's CPU is slower.

| Metric | Min | Median | 95th pct | Max |
|---|---|---|---|---|
| Bodies in the level | 5 | 10 | 17 | 25 |
| Peak awake rigidbodies, debris included | 3 | 18 | 40 | 48 |
| Mean step in the last validation run (ms) | 0.09 | 0.15 | 0.24 | 0.34 |
| Slowest single step across all validation runs (ms) | 0.85 | 1.53 | 4.00 | 13.66 |
| Chain reaction, from firing to the result (s) | 4.1 | 5.8 | 7.7 | 22.0 |
| Aim tolerance (°) | 0.30 | 0.50 | 0.70 | 0.70 |
| Winning aims in the 7×7 aim map | 17 | 46 | 49 | 49 |
| Drift during the 4 s stability check (cm; the limit is 5) | 0.20 | 0.36 | 4.05 | 4.86 |

* Each level's slowest step is taken across its 60–120 validation simulations, so it includes one-off pauses such as
  garbage collection. The slowest were w1-05 (13.7 ms), w8-01 (6.8 ms), w8-g07 (5.8 ms), w2-g26 (5.6 ms) and
  w1-01 (5.4 ms).
* At 60 FPS a frame has 16.7 ms in total. On this PC the mean step uses at most 0.34 ms of it. Whether a phone keeps
  the slowest steps inside a frame is unmeasured, and so is the cost of rendering. The device procedure below
  covers both.
* At most 48 bodies were awake at once, well under the debris budget of 160.
* The longest chain reactions, about 22 s, are World 3 pendulum levels.
* Validation took 1.8–15.9 s per level (median 4.0 s), and 9.6 minutes for the whole shipped set.

## Build sizes

Sizes in MB of 1,048,576 bytes.

| Build | Size |
|---|---|
| Android APK | 42.2 MB |
| Android App Bundle | 41.8 MB. bundletool estimates a 40.7 MB download from Google Play for an ARM64 phone. |
| iOS Xcode project | 1,248 MB on disk: 964 MB of IL2CPP C++ source, 248 MB of prebuilt Unity frameworks and 33.8 MB of game data. The App Store size is unknown until the project is built on a Mac. |

What makes up the APK:

| Part | In the APK | Uncompressed |
|---|---|---|
| `libil2cpp.so`: the game's and the packages' C# compiled to native ARM64 code | 17.3 MB | 65.2 MB |
| `libunity.so`: the engine | 10.9 MB | 25.0 MB |
| `assets/bin/Data`: scenes, meshes, textures (including the interface art and fonts), audio, shaders | 9.5 MB | 36.6 MB |
| `classes.dex`: Java code (Unity's activity, AndroidX, Play Billing) | 3.0 MB | 8.4 MB |
| Levels (the Addressables bundle and catalog) | 0.1 MB | 0.1 MB |

Most of the size is engine and compiled code, not content. The redesigned interface added 2.8 MB to the APK (its
art and fonts; 14.9 MB once unpacked). Managed code stripping is set to *Low* and engine code
stripping is on. Removing the unused packages listed in [KnownLimitations.md](KnownLimitations.md#tooling-and-project)
and raising the stripping level would shrink it; neither was tried.

## How to measure on devices

1. Make a development build with **Autoconnect Profiler** on. Use the same IL2CPP / ARM64 settings as release.
2. On each device in the [device matrix](DeviceCompatibility.md), play the first two worlds for 30 minutes with
   the Unity Profiler attached. Record:
   - frame time (median, 95th and 99th percentile, and frames over 16.7 ms);
   - managed and native memory at the start and the end;
   - physics time per frame during the heaviest levels listed above.
3. Repeat at 30 FPS and in the Low tier. Watch the device's thermal state (Android `PowerManager` thermal status,
   iOS `ProcessInfo.thermalState`) and battery drain over the session.
4. Check that an adaptive downgrade happens only on devices that need it. Tune `QualityManager`'s thresholds from
   the data.
5. Use Android GPU Inspector or Xcode Instruments where GPU time is the limit.
