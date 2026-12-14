> **Historical baseline.** See [Gameplay overhaul](GameplayOverhaul.md) for the current controls, levels, build status and test results.

# Known limitations

What is not done, not verified, or only partly done. Nothing below is described elsewhere as complete.

## Not measured on devices

* **No physical-device measurements exist.** Every timing in these documents (physics step, validation time,
  build time) was measured on a Windows laptop. The 60 FPS target, memory use, battery drain, thermal behaviour
  and load times on phones are **unverified**. [PerformanceReport.md](PerformanceReport.md) lists the budgets in
  the code, the desktop physics measurements and how to measure on devices.
* The adaptive quality system (`QualityManager`) starts from a device-capability guess. It steps down when the
  measured frame rate stays under target. Its thresholds have not been tuned on real hardware.
* Haptics have only been compiled. The Android path (`VibrationEffect`) and the iOS plugin (`DSHaptics.mm`) have
  not been felt on a device.
* No build has been installed on a phone. Touch input, safe areas, notches, the back button and app
  backgrounding have only been exercised in the editor and in a Windows build. Layouts were checked at four
  simulated shapes, one with a simulated notch, by the layout test and the screen tour. No real notch, touch screen
  or tablet was used.

## Physics outcomes and fairness

The brief warns that PhysX is not bit-for-bit deterministic across platforms. It asks for outcomes that stay
"reasonably consistent". This is what the build does and does not guarantee:

* **Validation is reproducible.** Each level is validated in fresh physics scenes, so its verdict does not depend
  on which levels were validated before it. The recorded shot must replay bit-identically in two fresh scenes.
  It must also keep winning in four more fresh scenes that each first host a decoy attempt (scene history).
* **Game attempts replay the validated simulation, on this PC.** Every attempt (first play, restart or next
  level) is built into a new physics scene with a new debris pool, from a mesh cache that holds only that level's
  meshes. It runs the validator's 0.5 s of untouched steps and then holds still until the shot, so aiming time
  changes nothing. From the shot on, the game uses the validator's step and settle rules. A test plays all 136
  stored shots through the real game session twice: in campaign order at 30 fps, then in reverse at 120 fps. Every
  attempt ends in exactly the validator's final state ([TestReport.md](TestReport.md#recorded-shots-in-the-real-game)).

  That test also found four places where the game's physics differed from the validator's in every session, not
  only after earlier play: pressure plates, spring pads, cut ropes and a mesh cache shared between levels. All four
  were in the game before this change, and all four are fixed (defects 23–26 in the test report). With them, 35 of
  the 136 stored shots lost in the game.

  Players do not fire the stored aim, so robustness still matters:
  - the recorded aim's 8 neighbouring aims on a 0.2° grid all win (tolerance ±0.25° or more);
  - the recorded shot wins after four short scene histories, each one decoy attempt. The game no longer carries
    history between attempts, so this check now only shows that a shot does not need a perfectly clean simulation.
* **Each attempt creates its own debris pieces.** As in the validator, each attempt has a fresh debris pool, so
  fragments are created as things break instead of being reused from earlier attempts. Each attempt also runs 30
  hidden physics steps when it is built. Each new level builds its meshes and fracture pieces again, while restarts
  reuse them. None of these costs has been measured on a phone.
* **x86-64 only.** All validation ran on x86-64 Windows. PhysX does not promise identical floating-point results
  on ARM64 phones. The tolerance margin is expected to absorb small differences, but this has **not** been
  verified on ARM. Running the shipped-level tests in an Android development build would settle it.
* A hint (a rewarded ad, or free after three failed attempts in a row) sets the aim within 35% of the recorded
  shot's tolerance. Every attempt starts from the validated state, so in practice a hint solves the level. There is
  no partial hint.

## Content

* All 31 handcrafted levels ship. Each world is filled to 17 levels with **procedurally generated** levels from
  per-world templates: 105 of them, 136 levels in all. Every shipped level passed the validator, but the generated levels have had no human
  design pass, and some feel alike. Their difficulty labels come from a heuristic (tolerance, share of winning
  nearby aims, object count), not from playtests.
* Aim-tolerance figures are estimates that depend on scene history too. w5-03 *Swing Shift* measured ±0.18° (too
  precise) in validators 1.2 and 1.3, which mapped it after other levels in one long-lived scene. In a fresh scene
  (1.4) it measured ±0.30° and passed. Levels near the ±0.25° minimum are the ones most worth a human check.
* Nobody has playtested the game. Star thresholds, hint texts and coin rewards are first drafts.
* The solver searches a finite set of aims. Levels it cannot solve are rejected, so some solvable designs were
  discarded.
* **Projectiles:** levels use only the standard iron ball. The heavy ball comes through the Heavy Ball booster and
  a daily modifier. A bouncy ball is defined in code but used nowhere. The brief's magnetic, penetrating, shockwave
  and precision balls are not built.

## Features not built or partial

Compared with the brief (see [FeatureMatrix.md](FeatureMatrix.md) for the full list):

* **Game modes:** Classic (the campaign), Daily Challenge and Endless are built. *Perfect Reaction* exists only
  as the daily *Perfect Chain* modifier. *Precision*, which means clearing targets while protecting valuables, is
  part of every campaign level rather than a separate mode. *Expert* is not built. The brief itself asks for the
  extra modes only after the core gameplay is validated.
* **Cosmetics** (cannon skins, projectile trails, themes for sale) are not built.
* **Screens:** there is no loading screen (content loads behind the splash) and no separate onboarding flow.
  World 1's levels and the HUD's coach marks teach the controls one idea at a time.
* **Worlds** use eight themes of this game's own; they differ from the list in the brief
  ([GDD.md](GDD.md#8-worlds)).
* **Analytics** covers level start, completion, failure, hints, boosters, economy, ads and successful purchases.
  It has no events for tutorial completion, session length, abandonment or device performance. There is no
  retention reporting either, because no provider is connected.
* **Save errors** are only logged. When a write fails, or a save is recovered from the backup or restarted fresh,
  the player is not told.
* **Localisation:** English only, with no localisation system. Store prices would be localised by the stores.

## Third-party services (stand-ins)

The game runs fully offline against interfaces with local stand-ins. None of these is connected:

| Area | Current state |
|---|---|
| Analytics | `AnalyticsService` with consent, validation and a local queue; no Firebase or GameAnalytics adapter |
| Crash reporting | Local capped crash log with consent; no Crashlytics or Sentry adapter |
| In-app purchases | `SimulatedStoreService`: purchases are granted locally, without payment, and prices are labelled "(test)". Every build made here contains it, the AAB included. A store build must define `DS_RELEASE_STORE`, which makes it refuse purchases ([Deployment.md](Deployment.md#release-checklist)). The Unity IAP package is installed, but no adapter uses it yet, and there is no receipt validation. |
| Ads | `SimulatedAdsService` with a clearly labelled placeholder ad; no mediation SDK |
| Cloud save | Not implemented. Saves are local, atomic, versioned and checksummed. |

Each needs the publisher's own accounts, SDK keys and store products; see [Deployment.md](Deployment.md).

## Platforms

* **iOS has not been compiled.** The build script exports the Xcode project; compiling, signing, archiving and
  running it need a Mac with Xcode, which was not available.
* The Android builds are signed with the debug key unless the signing environment variables are set
  ([Deployment.md](Deployment.md)). The debug-signed AAB cannot be uploaded to Google Play.
* `BuildScripts.Windows` makes a Windows build for QA (a portrait window). Windows builds with the screen tour
  were used for the before and after screenshots; they are not release builds.

## Presentation

* The UI's look (fonts, art, motion) was judged only on desktop screenshots, by the developer. No artist, player or
  device review has happened.
* All art and audio are original and generated by code (the UI art by `Tools/ui-art`), so they are consistent
  and licence-free. They are not a professional art and audio pass.
* There are no store assets: no icon set, screenshots, feature graphic or listing text.

## Tooling and project

* The level editor is an IMGUI editor window. Its preview, editing, undo and validation hand-off are covered by
  EditMode tests. Its interactive parts (Scene-view dragging, menus) have had no hands-on usability pass.
* Packages that the code does not use:
  - `com.unity.analytics` and `com.unity.purchasing`, kept for a future provider and Unity IAP. The IAP package
    still affects the Android build. It adds Google Play Billing 9.0.0, with the `BILLING` and
    `ACCESS_NETWORK_STATE` permissions and Google's `datatransport` logging library, and Unity's Insights module,
    which contains advertising-ID and app-set-ID helpers. The game never initialises any of them, and there is no
    `AD_ID` permission. Google Play's review and data-safety form still see the libraries, so remove the package or
    connect the real store before submission.
  - template leftovers: 2D Sprite, 2D Tilemap, AI Navigation, Multiplayer Center and XR Legacy Input Helpers.

  Remove the ones that will not be used, which shrinks the build.
* Template files remain in `Assets`: `Scenes/SampleScene.unity`, `Readme.asset`, `TutorialInfo/` and
  `InputSystem_Actions.inputactions`. The last is registered as the project-wide input actions, but the game code
  does not use it. Only the Boot scene is built.
* Git LFS rules are in `.gitattributes`, and `git lfs install` must be run once per machine.
