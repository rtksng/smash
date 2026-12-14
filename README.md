# Domino Smash

*Tap. Topple. Repeat.*

A portrait Unity 6000.7.0f1 physics puzzle game. Tap a visible block to turn and fire. Each level has a ball
budget. A blocked tap costs nothing. The question mark reopens the objective, and the round arrow restarts
the board. Precision dragging, keyboard and the optional FIRE confirmation remain available.

**Windows playtest, December 13, 2026.** The opening 20 stages teach toppling, supports, mixed materials,
dominoes and linked structures. The next 116 keep the earlier crystal objectives, guarded vases and machines.
The campaign keeps all 136 save IDs in the original order. The first 20 IDs now point to different puzzles.
Existing stars and unlocks carry forward. Replaying an earlier level is optional.

Read [gameplay and validation](Docs/GameplayOverhaul.md) and the [per-level results](Docs/level-validation-report.md)
for the current branch. Earlier screenshots and platform build records describe a previous version.
**Android test build, December 14, 2026.** The ARM64 APK includes the current 136 levels and uses the
Android debug key. The older AAB and Xcode export predate this update. Physical phone testing, iOS signing
and human playtesting are outstanding.
Store and advertising services remain simulated.

## Repository layout

| Path | Contents |
|---|---|
| `DominoSmash/` | The Unity project (open this folder in Unity 6000.7). |
| `DominoSmash/Assets/_Project/Scripts` | Game code in 7 assemblies: Core, Levels, Physics, Gameplay, Meta, UI, App. |
| `DominoSmash/Assets/_Project/Editor` | Editor tools: level editor, level generator, content pipeline, asset generator, build scripts. |
| `DominoSmash/Assets/_Project/Content/Levels` | Shipped levels (`catalog.json` plus one JSON file per level), loaded through Addressables. |
| `DominoSmash/Assets/_Project/Tests` | EditMode and PlayMode tests. |
| `Docs/` | Design, architecture, validation, test, performance, deployment and licence documents. |
| `Builds/` | Build output (git-ignored). |

## Getting started

1. Install **Unity 6000.7.0f1** with the Android Build Support (SDK, NDK, OpenJDK) and iOS Build Support modules.
2. Install Git LFS and run `git lfs install` once per machine. Binary asset types are routed through LFS by
   `.gitattributes`.
3. Open the `DominoSmash/` folder in Unity Hub. The generated assets and the Boot scene are part of the project. If they
   are missing, run **Domino Smash › Setup › 2. Generate Assets**.
4. Open `Assets/_Project/Scenes/Boot.unity` and press Play. The game window is portrait; use a phone-shaped Game
   view such as 1080 × 1920.

For Android, open the editor installation that includes Android Build Support. If two installations have the
same Unity version, Hub may select one without Android support. On Windows, launch the correct Unity.exe
with the project and target specified. For example, from this repository in PowerShell, adjust the editor path as needed.

```powershell
& 'D:\Unity\6000.7.0f1\Editor\Unity.exe' -projectPath (Resolve-Path .\DominoSmash).Path -buildTarget Android
```

Choose **Domino Smash > Build > Android APK (sideload)**. Check the build report in `Builds/Android/` for
a successful result and the new timestamp before installing. To run the game in the editor, open the Boot
scene as described above if the Hierarchy shows Untitled.

Controls in the editor: click a block to fire. Drag for precision, pause briefly and release. Keyboard and gamepad also work.

## Everyday workflows

| Task | How |
|---|---|
| Edit or create a level | **Domino Smash › Level Editor**. It has an add-object menu, Scene-view handles, undo, Validate, Play and Replay solution. |
| Re-validate content | Validate an edited level from the Level Editor in Play Mode. The content menu now uses the on-disk campaign as its source and preserves catalog order. |
| Run the tests | **Window › General › Test Runner**, or use the command line (see [Docs/TestReport.md](Docs/TestReport.md)). |
| Build | **Domino Smash › Build › …** or batch mode (see [Docs/Deployment.md](Docs/Deployment.md)). |

A build refuses to run if any shipped level lacks a current validation record, or if the Boot scene is not wired
to its configuration.

## Documentation

| Document | What it covers |
|---|---|
| [GDD](Docs/GDD.md) | Game design as built: rules, objects, worlds, modes, economy, monetisation and game feel. |
| [Architecture](Docs/Architecture.md) | Assemblies, services, physics and simulation, level pipeline, meta systems, extension recipes. |
| [Design system](Docs/DesignSystem.md) | The visual and interaction language: colour, type, components, HUD layout, aiming, motion and feedback. |
| [Screenshots](Docs/Screenshots/README.md) | Before and after comparisons of every screen, overviews at four screen shapes, and an aim gallery. |
| [Feature matrix](Docs/FeatureMatrix.md) | Every requirement of the brief with its status and where it lives in the code. |
| [Production plan](Docs/ProductionPlan.md) | The six phases and what is done, partial or open in each. |
| [Level validation report](Docs/level-validation-report.md) | Every shipped level with its tolerance, win map, difficulty and timing. |
| [Test report](Docs/TestReport.md) | Automated test results and what they do not cover. |
| [Performance report](Docs/PerformanceReport.md) | Budgets and what has been measured (desktop only; no device data yet). |
| [Device compatibility](Docs/DeviceCompatibility.md) | Platform configuration and the device test matrix (not yet executed). |
| [Deployment](Docs/Deployment.md) | Builds, signing, store setup and the release checklist. |
| [Asset licences](Docs/AssetLicences.md) | Provenance of every asset and package licence. |
| [Known limitations](Docs/KnownLimitations.md) | What is missing, simulated or unverified. |
