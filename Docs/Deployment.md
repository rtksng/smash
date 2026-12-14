> **Historical baseline.** See [Gameplay overhaul](GameplayOverhaul.md) for the current controls, levels, build status and test results.

# Deployment

How to produce store and QA builds of Domino Smash, and what still has to be connected before a public release.

## Requirements

| Item | Version used here | Notes |
|---|---|---|
| Unity | 6000.7.0f1 (Unity 6) | with Android Build Support (bundled OpenJDK, SDK and NDK) and iOS Build Support |
| Render pipeline | URP | mobile renderer asset, adaptive quality tiers (see [PerformanceReport.md](PerformanceReport.md)) |
| Packages | Input System, Addressables, Test Framework | resolved from `DominoSmash/Packages/manifest.json` |
| iOS | macOS with Xcode | the Xcode project is generated on any OS, but compiling, signing and uploading need a Mac |
| Git | Git LFS | run `git lfs install` once per machine; binary types are listed in `.gitattributes` |

The editor menus are under **Domino Smash**:

| Menu | What it does |
|---|---|
| Setup ▸ 1. Configure Project Settings | layers, collision matrix, TGS solver, enhanced determinism, timestep, mobile player settings |
| Setup ▸ 2. Generate Assets | regenerates every procedural asset (materials, textures, synthesized audio, UI settings, Boot scene) |
| Content ▸ 1. Write Candidates | regenerates handcrafted and generated level candidates and queues the ones whose physics changed |
| Content ▸ 2. Validate Queue (Play Mode) | runs the physics validator on the queue (also available headless, see below) |
| Content ▸ 3. Merge Validated Levels | copies validated levels into `Assets/_Project/Content/Levels`, builds the catalog and the Addressables group, writes `Docs/level-validation-report.md` |
| Level Editor | edit, validate, play and replay a single level |
| Build ▸ … | the store and QA builds below |

## Content gate

Every build first checks that each level in the catalog carries a validation record for its exact content
(`LevelValidator.IsCurrent`: content hash and validator version). A level that was edited after validation, or
validated by an older validator, stops the build with a list of the stale levels. Re-validate and merge, or pass
`-allowStaleContent` for a throw-away test build.

Content workflow:

1. **Domino Smash ▸ Content ▸ 1. Write Candidates** (or edit a level in the Level Editor and *Save as candidate*).
2. Validate the queue in Play Mode. Headless, against an editor that already has the project open:
   ```
   unity command test run --project-path <path>/DominoSmash -- --mode playmode --filter ContentValidation --filter-type Category --include-explicit true
   ```
   Progress is written to `Library/DominoSmash/validation/progress.txt`, reports to `…/validation/reports/<id>.json`.
3. **Domino Smash ▸ Content ▸ 3. Merge Validated Levels**.

## Builds

Outputs go to `Builds/` next to the Unity project (ignored by git). Each build also writes
`<output>-build-report.txt` with the result, size, duration, warnings and errors.

| Build | Menu | Command-line method | Output |
|---|---|---|---|
| Android APK (sideload, QA) | Build ▸ Android APK | `DominoSmash.EditorTools.Build.BuildScripts.AndroidApk` | `Builds/Android/DominoSmash-<version>-<code>.apk` |
| Android App Bundle (Google Play) | Build ▸ Android App Bundle | `…BuildScripts.AndroidAab` | `Builds/Android/DominoSmash-<version>-<code>.aab` |
| iOS Xcode project | Build ▸ iOS Xcode Project | `…BuildScripts.IosXcode` | `Builds/iOS/Xcode/` |
| Windows (desktop QA) | Build ▸ Windows | `…BuildScripts.Windows` | `Builds/Windows/DominoSmash.exe` (540×960 resizable window) |
| Addressables only | Build ▸ Addressables Content Only | `…BuildScripts.ContentOnly` | `Library/com.unity.addressables/…` |

Every player build: checks content → switches the target if needed → applies the build number → configures
signing → builds Addressables content → builds the player → writes the report. A failure exits with a
non-zero code in batch mode.

Batch-mode example (the project must not be open in another editor):

```
Unity.exe -batchmode -quit -projectPath <path>/DominoSmash -buildTarget Android ^
  -executeMethod DominoSmash.EditorTools.Build.BuildScripts.AndroidAab -logFile Builds/android.log
```

Optional switches: `-development` (development build, profiler connection), `-allowStaleContent`.

The first Android build on a machine downloads the Android Gradle plugin and the AndroidX, Play Billing and
Kotlin libraries from Google's Maven repository and Maven Central into `%USERPROFILE%\.gradle`. The Billing library
comes from the installed Unity IAP package. Later builds use the cache.

**If Gradle fails with `java.io.IOException: Unable to establish loopback connection`:** Java 17 creates its
internal pipe sockets as files in the temp folder, and some locked-down environments block them there. This happened
in the environment that made the builds for this work. Start Unity with `TEMP` and `TMP` pointing at any writable
folder:

```
set TEMP=D:\smash\Logs\jtmp
set TMP=D:\smash\Logs\jtmp
```

Setting `JAVA_TOOL_OPTIONS=-Djdk.net.unixdomain.tmpdir=…` fixed Gradle when run directly, but not when Unity started
it.

## Versioning

* Marketing version: `PlayerSettings.bundleVersion` (Project Settings ▸ Player).
* Build number: set `DS_BUILD_NUMBER` (positive integer) for the build; it becomes the Android `versionCode` or
  the iOS build number. Without it the value in Player Settings is used. CI should pass a monotonically increasing
  number.

## Signing (secrets stay out of the repository)

Nothing secret is stored in the project. Signing data is read from environment variables during a build. The Android
keystore settings are put back afterwards. Three values stay in Player Settings (`ProjectSettings/ProjectSettings.asset`)
after a build: the iOS team ID with automatic signing, and a `DS_BUILD_NUMBER`. None of them is secret, but review
that file's diff before committing.

| Variable | Used for |
|---|---|
| `DS_ANDROID_KEYSTORE` | absolute path to the upload keystore (`.keystore`/`.jks`, kept outside the repo) |
| `DS_ANDROID_KEYSTORE_PASS` | keystore password |
| `DS_ANDROID_KEY_ALIAS` | key alias |
| `DS_ANDROID_KEY_PASS` | key password |
| `DS_IOS_TEAM_ID` | Apple Developer Team ID; enables automatic signing in the generated Xcode project |
| `DS_BUILD_NUMBER` | build number (see above) |

Without `DS_ANDROID_KEYSTORE` the build is signed with the Android **debug** key: fine for sideloading and QA,
rejected by Google Play. Use Play App Signing and keep the upload key in a secret store (CI secret, password
manager), never in git. `.gitignore` excludes keystores, provisioning profiles, `.p8`/`.p12` keys, `.env` files
and Firebase config files.

## iOS

1. On a Mac with Xcode: build **iOS Xcode Project** (or copy `Builds/iOS/Xcode` from another machine).
2. Open `Unity-iPhone.xcodeproj`, pick the team (or set `DS_IOS_TEAM_ID` before building), archive and upload
   through Xcode Organizer or `xcodebuild`/`altool`.
3. Haptics use a small native plugin (`Assets/Plugins/iOS/DSHaptics.mm`, UIKit feedback generators); no extra
   frameworks are needed beyond UIKit.

## Services that must be connected before release

The game is built against interfaces, with local stand-ins, so it runs fully offline without any third-party SDK.
Before a store release, each boundary needs a real adapter and the account that goes with it:

| Boundary | Stand-in shipped now | What to connect | Notes |
|---|---|---|---|
| `IAnalyticsSink` | local event queue (nothing leaves the device) | Firebase Analytics, GameAnalytics or similar | consent-gated in `AnalyticsService`; no personal data in events |
| `ICrashSink` | capped local crash log | Firebase Crashlytics or Sentry | consent-gated in `CrashReporter` |
| `IStoreService` (IAP) | simulated store (purchases granted locally, labelled) | Unity IAP with Google Play Billing / App Store products | product IDs in `Economy.cs`; prices always come from the store; add server-side receipt validation for consumables |
| `IAdsService` | `SimulatedAdsService` (clearly labelled placeholder ad) | LevelPlay, AppLovin MAX or AdMob mediation | pacing rules live in the game, not in the SDK |
| Privacy | in-game consent screen | the platform's consent requirements (Google UMP / iOS ATT if ads are personalised) | personalised ads are off unless the player opts in |
| Remote config | none | optional | balance values are local constants |

Secrets for these services (API keys in `google-services.json`, ad unit IDs, etc.) belong in CI secrets or
untracked config files and must never be committed; server credentials must never be embedded in the game.

## Release checklist

1. All levels validated and merged; `Docs/level-validation-report.md` reviewed.
2. EditMode and PlayMode tests pass (`Docs/TestReport.md`).
3. Profile a **development** build on the low-, mid- and high-end reference devices and record the numbers in
   [PerformanceReport.md](PerformanceReport.md). Do not ship on editor timings.
4. Real store, ads, analytics and crash adapters connected and tested with test accounts (sandbox purchases,
   test ad units).
   Until the real store is connected, every build uses `SimulatedStoreService`, which grants purchases without
   payment. A store build must define `DS_RELEASE_STORE` (Player Settings › Scripting Define Symbols) so the
   simulated store refuses purchases. The build scripts do not set it.
5. Store listing, privacy policy and data-safety declarations match `AnalyticsService` and the consent screen.
6. Release build signed with the upload key from the secret store; build number bumped.
