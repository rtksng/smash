# Production plan and status

The brief defines six phases and says not to advance while critical issues remain in the current phase. This
page records, task by task, what was done in this repository, what is partial and what is open.

**Open** items mostly need things this environment did not have: physical phones, a Mac, store and SDK accounts,
and human playtesters or artists.

Legend: **Done**, **Partial** (built but incomplete or unverified), **Open** (not done).

## Phase 1 — Research and foundation

| Task | Status | Evidence / notes |
|---|---|---|
| Analyse the reference game | Partial | Its public Google Play listing (description, screenshots, store badges) was reviewed. The gameplay video was not analysed frame by frame, and no code, art, audio or level designs were used ([AssetLicences.md](AssetLicences.md)). |
| Game design document | Done | [GDD.md](GDD.md) |
| Technical architecture | Done | [Architecture.md](Architecture.md): 7 runtime assemblies, editor tooling, tests |
| Original art direction | Partial | Procedural style with a palette per world, written down in code (`ThemeDresser`, `VisualLibrary`). No art bible or concept art. |
| Configure the Unity project | Done | Unity 6000.7, URP mobile and PC assets, Input System, Addressables, IL2CPP ARM64, portrait; `.gitignore` and `.gitattributes` with LFS rules |
| Performance budgets | Partial | Budgets are built into the code: fixed 60 Hz physics, solver iterations, debris cap, audio voices, quality tiers. None is validated on a device ([PerformanceReport.md](PerformanceReport.md)). |

## Phase 2 — Vertical slice

| Task | Status | Evidence / notes |
|---|---|---|
| Cannon, aiming, real physics, domino chain, material destruction | Done | World 1 levels; `CannonRig`, `AimInput`, `LevelBuilder`, `Fracturer` |
| Lighting, camera movement, sound, haptics | Done in code | Haptics compiled for both platforms but not felt on a device |
| Victory, failure, instant restart | Done | `LevelSession`, `Outcome.cs`; restart rebuilds in place |
| Validate gameplay feel before expanding | Partial | Validated by automated play-throughs and desktop play only. No human playtest on a phone. |

## Phase 3 — Core game

| Task | Status | Evidence / notes |
|---|---|---|
| Complete gameplay system | Done | Campaign, objectives, stars, boosters, hints |
| 30 polished levels | Partial | All 31 handcrafted teaching levels ship and pass the validator. "Polished" has had no player testing. |
| Progression and persistence | Done | `Progression`, `SaveSystem` (versioned, checksummed, atomic, backup, quarantine, migrations); covered by EditMode tests |
| Essential UI | Done | 17 screens and dialogs in UI Toolkit ([GDD.md §14](GDD.md#14-screens-and-flow)) |
| Validate physical-device performance | **Open** | No devices were available |

## Phase 4 — Production content

| Task | Status | Evidence / notes |
|---|---|---|
| At least 100 validated levels | Done | 136 levels: 31 handcrafted and 105 generated ([level-validation-report.md](level-validation-report.md)). Every level passed the physics validator: stability, solvability, aim tolerance, deterministic replay and short scene histories. The real game session plays every stored shot to the validator's exact final state ([TestReport.md](TestReport.md#recorded-shots-in-the-real-game)). |
| Additional worlds and mechanics | Done | 8 worlds and 22 object types. The themes differ from the brief's list ([GDD.md §8](GDD.md#8-worlds)). |
| Optional game modes | Partial | Daily Challenge and Endless are built. Perfect Reaction exists only as a daily modifier; Precision and Expert are not separate modes. |
| Level editor | Done | **Domino Smash › Level Editor**: edit, preview, validate, play and replay the solution; covered by EditMode tests |
| Production-quality assets | Partial | All assets are original and procedural. There is no professional art or audio pass, and the UI uses the default font. |

## Phase 5 — Commercial systems

| Task | Status | Evidence / notes |
|---|---|---|
| Analytics | Partial | The event pipeline, consent handling and a local file sink are in place. No provider is connected. |
| Optional advertisements | Partial | Pacing rules are implemented and tested; `SimulatedAdsService` stands in for a mediation SDK |
| In-app purchases | Partial | Catalogue, one-time fulfilment and restore flow are in place; `SimulatedStoreService` stands in for Unity IAP, Play Billing and StoreKit. No receipt validation. |
| Privacy controls | Done | First-run consent screen and Settings › Privacy, with separate analytics, crash-report and personalised-ads choices; withdrawing consent purges local data |
| Validate economy and monetisation | Partial | Unit-tested rules (pacing, caps, clock tampering, de-duplication). Not validated with players. |

## Phase 6 — Release engineering

| Task | Status | Evidence / notes |
|---|---|---|
| Optimise performance | Partial | Pooling, sleeping, debris cap, SRP Batcher, adaptive quality. Nothing profiled on a device. |
| Regression testing | Partial | All automated suites pass ([TestReport.md](TestReport.md)); nothing has run on a device |
| Android release builds | Done, debug-signed | 39.3 MB APK and 38.8 MB AAB from `BuildScripts`, checked with aapt, apksigner and bundletool ([TestReport.md](TestReport.md#builds)). A store build needs the upload keystore. |
| iOS release builds | Partial | Xcode project exported from Windows (1,230 MB); compiling, signing and archiving need a Mac |
| Store assets | **Open** | No icon set, screenshots, feature graphic or store listing text |
| Deployment procedures | Done | [Deployment.md](Deployment.md) |

## What blocks a store release

1. Device testing and profiling: performance, thermal behaviour, haptics, and ARM64 physics replays of every
   shipped solution.
2. Real SDKs behind the existing interfaces: an ads mediation SDK, Play Billing and StoreKit (via Unity IAP), an
   analytics provider and crash reporting. Each needs the publisher's accounts and data-safety declarations.
3. Art, audio and font pass, store assets, and localisation if more markets are targeted.
4. Human playtesting of the campaign, including a design review of the generated levels.
5. iOS: build, sign and archive on a Mac, then distribute through TestFlight.
