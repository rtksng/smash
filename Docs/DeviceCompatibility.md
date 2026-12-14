> **Historical baseline.** See [Gameplay overhaul](GameplayOverhaul.md) for the current controls, levels, build status and test results.

# Device compatibility report

> **No physical device has been tested.** This report records the platform configuration the builds use, what the
> code does for each compatibility concern, and the device matrix the brief requires, so it can be executed.
> Nothing below is a result from a device.

## Platform configuration

| Setting | Android | iOS |
|---|---|---|
| Minimum OS | Android 8.0 (API 26) | iOS 16.0 |
| Target SDK | automatic: the highest installed platform (see [Builds produced](#builds-produced)) | Xcode default |
| CPU and scripting | ARM64 only, IL2CPP | ARM64, IL2CPP |
| Graphics API | Vulkan, with OpenGL ES 3 as fallback | Metal |
| Orientation | Portrait only (upside-down, landscape off) | Portrait only |
| Form factors | Phones and tablets; resizeable activity on, native aspect ratio | iPhone and iPad (`targetDevice` = both); requires full screen |
| Display cutouts | Renders into the cutout area; the UI is inset by `Screen.safeArea` (`UI/UiController.cs`) | The same safe-area inset covers the notch, Dynamic Island and home indicator |
| Status bar | Hidden (full screen) | Hidden |
| Frame rate | 60 by default, 30 in Settings | Same |
| Haptics | `Vibrator`/`VibrationEffect` through JNI (predefined effects on API 29+, amplitude one-shots on 26+) | UIKit feedback generators (`Plugins/iOS/DSHaptics.mm`) |
| Signing | Debug key unless `DS_ANDROID_*` variables are set ([Deployment.md](Deployment.md)) | Team from `DS_IOS_TEAM_ID`, or chosen in Xcode |
| Permissions | `INTERNET` (added by Unity; the game makes no network calls) and `VIBRATE` (haptics). The unused Unity IAP package's Play Billing library adds `com.android.vending.BILLING` and `ACCESS_NETWORK_STATE`, and AndroidX adds its private `DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION`. There is no `AD_ID` permission. | No usage-description strings; no tracking prompt |

## Compatibility behaviour in code

| Concern | What the game does | Where |
|---|---|---|
| Screen sizes and densities | UI Toolkit panel scaled to the screen from a 1080 × 1920 reference in Expand mode: the layout always has at least 1080 × 1920 units, so taller phones get more height and tablets more width. Safe-area padding is re-applied whenever the safe area changes. Every control takes taps across at least 120 × 120 units (about 44 pt). A Larger text setting. Checked at four simulated shapes by the layout test, not on devices | `UI/UiController.cs`, `UI/PanelSettings.asset`, `UI/Kit/Controls.cs` |
| 60/90/120 Hz displays | Caps at 60 FPS (or 30). There is no 90/120 FPS option: higher rates were not validated, and the fixed 60 Hz physics step would gain nothing. | `App/QualityManager.cs` |
| Low-end hardware | Starts at a quality tier guessed from device capabilities, then steps down when the measured frame rate stays under target. Physics is identical on every tier. | `App/QualityManager.cs` |
| Android back | Closes the top dialog first. In play it opens the pause dialog; on result screens it returns home; on the home screen it asks "Quit game?" first. | `UI/UiController.cs` → `Router.HandleBack` (`UI/UiFoundation.cs`), `OnBack` overrides in `UI/Screens` |
| Backgrounding, calls, locking | `OnApplicationPause`: flushes the save and analytics queue, marks a clean exit for crash detection, and pauses an attempt in progress under the pause dialog | `App/AppRoot.cs` |
| Termination | Saves are atomic (temp file, then replace) with a backup slot. An unreadable primary save is quarantined and the backup restored. | `Meta/SaveSystem.cs` |
| Offline | Everything is local: levels ship in the build through Addressables, and there are no network calls | `App/LevelContentLoader.cs` |
| Low storage | A failed save write is reported (`WriteFailed`) and the previous good save is kept | `Meta/SaveSystem.cs` |

## Device matrix (not executed)

The brief requires the classes below. None has been tested. Each row lists what to check when hardware is
available.

| Class | Example devices | What to verify | Status |
|---|---|---|---|
| Low-end Android | 3–4 GB RAM, Mali-G52 class, Android 10–12 | Auto tier picks Low; 30 FPS floor holds in large collapses; no thermal throttling in 30 min | Not tested |
| Mid-range Android | Snapdragon 7-series or Dimensity 7000 class | Stable 60 FPS at Medium/High; haptics feel | Not tested |
| High-end Android | Snapdragon 8 Gen 2+ (120 Hz) | 60 FPS cap on a 120 Hz panel; frame pacing | Not tested |
| Android tablet | 10–11" tablet | Portrait layout, safe area, touch targets | Not tested |
| Older iPhone | iPhone XS/11 (iOS 16) | Metal, 60 FPS at Medium, memory | Not tested; needs a Mac to build |
| Recent iPhone | iPhone 15/16 (Dynamic Island, 120 Hz ProMotion) | Safe area around the Dynamic Island; 60 FPS cap | Not tested; needs a Mac to build |
| iPad | iPad (10th gen) or iPad Air | Portrait layout on 4:3 | Not tested; needs a Mac to build |
| Interruptions | any | Incoming call, lock and unlock, app switch mid-chain-reaction; progress intact | Not tested |
| Purchases | any, with store sandbox accounts | Interrupted, cancelled, failed, restored purchases | Not possible yet: the store is simulated |
| Poor network / offline | any | Airplane mode from first launch | Not tested on device (the game makes no network calls) |
| Physics on ARM64 | one Android and one iOS device | Replay every shipped solution on device (see [KnownLimitations.md](KnownLimitations.md)) | Not tested |

## Builds produced

Built on 2026-12-13 from commit `2cb0678` (branch `feature/premium-ui-gameplay-overhaul`); how they were checked
is in [TestReport.md](TestReport.md#builds).

| | Android APK | Android App Bundle | iOS |
|---|---|---|---|
| Output | `Builds/Android/DominoSmash-0.1.0-1.apk` | `Builds/Android/DominoSmash-0.1.0-1.aab` | `Builds/iOS/Xcode/` (an Xcode project) |
| App ID | `com.dominosmash.game` | `com.dominosmash.game` | `com.dominosmash.game` |
| Version | 0.1.0, version code 1 | 0.1.0, version code 1 | 0.1.0, build 0; set `DS_BUILD_NUMBER` before uploading |
| OS levels | Minimum API 26, target and compile API 36 | Same as the APK | Minimum iOS 16.0 |
| CPU | arm64-v8a only | arm64-v8a only | arm64 |
| Signing | Android debug certificate (APK Signature Scheme v2) | Debug key, which Google Play refuses | Automatic signing, no team set |
| Size | 42.2 MB | 41.8 MB; about 40.7 MB to download | 1,248 MB of project files |
| Run on a device | No | No | No. Not compiled: that needs a Mac. |

Both Android builds request these permissions: `INTERNET`, `VIBRATE`, `com.android.vending.BILLING`,
`ACCESS_NETWORK_STATE` and `com.dominosmash.game.DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION`. The
[platform configuration](#platform-configuration) table says where each comes from.
