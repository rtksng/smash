> **Historical baseline.** See [Gameplay overhaul](GameplayOverhaul.md) for the current controls, levels, build status and test results.

# Test report

All results below come from automated runs in Unity 6000.7.0f1 on a Windows 11 x64 laptop (Intel Core i5-11300H): a batch-mode editor
driven by the Unity CLI, on 2026-12-13. **No test ran on a phone.** See [What is not tested](#what-is-not-tested).

The EditMode run reports 178 tests: these 177 plus a stub test that the Addressables package ships. The results are
from the branch `feature/premium-ui-gameplay-overhaul`, with the redesigned interface, aiming and camera.

## Summary

| Suite | Tests | Result | Notes |
|---|---|---|---|
| EditMode (`Tests/EditMode`) | 177 | **All passed** | Save system (including the Long Sight refund), economy, progression, rewards, daily/endless, ad pacing, serializer, level rules, RNG, event bus, meta wiring, shipped content, Boot scene, level editor |
| PlayMode smoke (`Category=Smoke`) | 1 | **Passed** | Boots the real game scene, plays level 1 with its recorded shot and wins |
| PlayMode content (`Category=Content`) | 3 | **All passed** | Every shipped level stands still, and its recorded shot wins and replays bit-identically. The real game session plays every recorded shot, after other levels, to a win in exactly the validator's final state ([details](#recorded-shots-in-the-real-game)) |
| PlayMode trajectory (`Category=Trajectory`) | 1 | **Passed** | 51 shots on 17 levels in the real game: the aim arc matched the ball's flight to within 0.5 mm on every step, and the marker showed the ball's first touch with 0 mm error for all 46 shots that hit something ([details](#aim-arc-accuracy)) |
| PlayMode layout (`Category=Layout`) | 1 | **Passed** | 78 screen states on 4 screen shapes: every control inside the safe area, takes taps across a full touch area and covers no other control; all text fits ([details](#layout)) |
| Content validation (`Category=ContentValidation`, explicit) | 351 candidates | 217 passed, 134 rejected | The validator 1.4 run that produced the 136 shipped levels |

## EditMode suites

| Fixture | Tests | Covers |
|---|---|---|
| SaveSystemTests | 19 | Round trip; atomic file writes with a backup; tampered, truncated or unreadable primary → backup or fresh start; checksum and foreign-format rejection; newer-version rejection; v1 → current migration (once); retired Long Sights refunded at 40 coins each, exactly once, and a save without any is left alone; sanitising hand-edited values; reset leaves no backup; storage failure reported |
| EconomyTests | 21 | Earning and spending, the balance never goes negative, max-balance cap, booster stacks capped at 99, starter pack only once, events, the retired Long Sight is neither sold nor given |
| ProgressionTests | 17 | Unlock order and world unlocks, star upgrades paid once, first-clear bonus, losses change nothing, records, side modes leave the campaign alone, totals, whole campaign reachable with one star per level |
| LevelSerializerTests | 14 | Level and catalog JSON round trips, deep clone, malformed and empty input, minimal JSON defaults, newer schema rejected |
| LevelValidationTests | 19 | Structural rules: ids and names, unknown types and materials, sizes, gravity range, kill height, links and delays, cannon settings, targets required (except Endless) |
| DeterministicRandomTests | 22 | Reference sequences, ranges, FNV-1a hashes |
| EventBusTests | 13 | Delivery and ordering, type isolation, (un)subscribing during publish, idempotent disposal, throwing handlers logged and isolated |
| AdPacingTests | 12 | First interstitial after 8 levels then every 3, 180 s cooldown, none after a failure, remove-ads, rewarded cap of 12 per UTC day, clock tampering |
| DailyChallengeTests | 10 | Same day → same challenge, pool rules, pays once a day, streaks, endless pool without repeats |
| RewardsTests | 10 | 7-day track walks and wraps, one claim per UTC day, missed days pause instead of reset, clock tampering, achievements unlock and pay once |
| MetaGameTests | 7 | Campaign and side-mode results (coins, unlocks, ad-pacing counts), starter pack once, consent persisted, endless records |
| ShippedContentTests | 9 | Catalog: 8 worlds, unique ids, every file parses, structurally valid, validated with a current record and a recorded solution, daily pool ⊂ catalog |
| BootSceneTests | 1 | The Boot scene is in the build and its AppRoot references a complete AppConfig |
| LevelEditorWindowTests | 3 | Every shipped level previews with a Scene-view handle per object; edits undo; closing removes the preview |

## Defects found by testing and fixed

| # | Found by | Defect | Fix |
|---|---|---|---|
| 1 | Failing EditMode test `SaveSystemTests.ResetAll_LeavesNoBackupOfThePreviousProgress` | *Reset progress* deleted the backup and then saved, which copied the pre-reset save back into the backup slot, so the erased progress could come back | Reset deletes the primary, backup and quarantine slots before saving |
| 2 | Failing EditMode test `AdPacingTests.RewardedCap_IsNotResetByMovingTheClockBackwards` | Setting the clock back a day reset the 12-per-day rewarded-ad cap | Only a later day starts a new count |
| 3 | Code review by the test-writing agent | A save from a newer game version counted as unreadable and was overwritten by the next save, so installing an older build wiped progress | An unreadable or newer-version primary is copied to a quarantine slot first |
| 4 | Code review by the test-writing agent | Moving the clock to an earlier, uncompleted day paid the daily challenge again | Completions dated before the last one are refused |
| 5 | Code review by the test-writing agent | The save sanitiser clamped booster counts to 999, but the inventory cap is 99 | Uses `InventoryService.MaxStack` |
| 6 | Code review by the test-writing agent | At the coin cap, lifetime earnings and the change event counted coins that were never added | Both use the amount actually added |
| 7 | Code review by the test-writing agent | `LevelSerializer.TryParse` returned false for a newer schema but still handed back a level | Returns no level on failure |
| 8 | PlayMode smoke | The Boot scene had been saved with no AppConfig, so the game could not start | Boot scene generation reloads the config after opening the new scene and verifies the saved scene; builds refuse a mis-wired Boot scene; new BootSceneTests |
| 9 | Investigation of #8 | The `AudioLibrary` ScriptableObject lived in `AudioService.cs`; Unity needs a matching file name, so the asset had lost its script | Moved to `AudioLibrary.cs` and re-linked the asset (no clips regenerated) |
| 10 | PlayMode content | Stability verdicts depended on what the validator had simulated before. For example, w1-g14 drifted 1.6 cm in the validator's long-lived scene and 4.9 cm in a fresh one, and three levels failed the content test's own run. | The stability check runs in a fresh physics scene (validator 1.2) |
| 11 | PlayMode content | The validator verified the unrounded shot but stored it rounded to 0.001°. One level's stored shot (w2-g34) lost in a fresh scene although the validator's replay of the unrounded shot had won. | The validator rounds first and verifies exactly the stored shot (1.3) |
| 12 | New PlayMode test | 6 of 135 recorded solutions lost when other levels had run in the same physics scene first, as they do in the game | Four scene-history replays (each in a fresh scene after a decoy attempt) that the recorded shot must win (1.3) |
| 13 | Review of 1.3 results | A level's verdict depended on the levels validated before it in the batch, so the level editor's single-level run could disagree. When the most central aim failed a replay, the level was dropped even if other aims passed; this removed World 1's second tutorial level. | Each level gets a fresh solver. Up to six of the most central aims are tried, and each must meet the tolerance minimum and win every replay (1.4). All 351 candidates revalidated. |
| 14 | New EditMode test | Bridges had no Scene-view handle in the level editor | The editor maps the bridge container |
| 15 | Review | The `Handheld.Vibrate` reference that makes Unity add Android's VIBRATE permission sat in an uncalled method that stripping could remove | Called from the haptics constructor (never vibrates) |
| 16 | Review | The iOS haptics plugin relied on implicit import settings | Explicitly iOS-only |
| 17 | Requirements sweep | Every level shows the whole aim arc (`previewFraction` 1.0), so the *Long Sight* booster (40 coins) changed nothing while the arc was switched on | The standard arc shows the first 60% of the flight; Long Sight shows all of it, also when the arc is switched off. *Superseded by the overhaul: every player now sees the whole path to the first impact, and Long Sight was retired and refunded.* |
| 18 | Requirements sweep | World 3's description promised seesaws, which no level uses | Now reads "Pendulums, pressure plates and gears" |
| 19 | Requirements sweep | The project setup script set the iOS minimum to 15.0 while the project uses 16.0, so re-running setup would have lowered it | The script sets 16.0 |
| 20 | PlayMode content (scene-history test) | The game played every attempt in Unity's default physics scene, which carried history from earlier levels, so 7 of 272 stored shots lost after earlier play | Every attempt runs in its own physics scene with a fresh debris pool, stepped exactly as the validator steps it. The test now drives the real `LevelSession` and compares final states |
| 21 | Review while fixing #20 | The game removed a ball that fell below the kill plane during the attempt, which the validator never does, so an attempt could be decided earlier than in validation | The ball stays in the simulation until the attempt is decided |
| 22 | Review while fixing #20 | Physics kept stepping while the player aimed, a different number of steps each time, and the game's pre-step logic read interpolated poses | The level holds still from the validator's 0.5 s pre-fire point until the shot, and each step starts from the simulated poses |
| 23 | PlayMode content (game-session test) | Pressure plates read the cap's rest position in `Awake`, which runs before the builder sets the cap. On the first frame the cap, mesh and collider, jumped to the level's origin, so nothing landing on a plate could press it. Pressing also moved the collider between physics steps. All 40 plate levels played differently from validation. This was in the game before #20 | The cap's mesh is a child without a collider, and only the mesh sinks. The rest pose is read after setup |
| 24 | Review while fixing #23 | The spring pad's wobble after a launch scaled the pad's collider between physics steps, which the validator never does | The pad's mesh is a child without a collider, and only the mesh wobbles |
| 25 | PlayMode content (game-session test) | Cutting a rope destroyed its freed joint at the end of the frame: in the game a few steps after the cut, in a validator replay (which runs inside one frame) never. Removing the joint changes the order in which PhysX solves constraints, so the motion drifted. 9 of the 15 rope levels ended in a different state from validation | The freed joint stays until the level is torn down |
| 26 | PlayMode content (game-session test) | The game shared one mesh cache across levels. Keys round sizes to the millimetre, so a level could get fracture pieces that an earlier level had made for a slightly different block. In w5-g37, four blocks broke into other pieces than in validation | Each level is built from its own mesh cache, as in a validator replay. Restarts reuse it |
| 27 | Before-screenshots (screen tour of a Windows build) | The old interface drew **no text at all** in a built player: no font was included in the build, so every label and button caption was blank. It only showed text in the editor. The Android and iOS builds made before the overhaul were never run, so this went unseen; they would have had the same problem | The new stylesheet names a font for every text style, and those font assets are in the build, pre-filled with every character the game uses |
| 28 | Screen tour's layout audit, first run on the redesign | 188 controls across the four screen shapes were smaller than the 120-unit (about 44 pt) minimum touch area: round icon buttons, small text buttons and toggles | Buttons and toggles take taps across at least 120 × 120 units around them without looking any larger, and a setting's whole row flips its toggle |
| 29 | Screen tour | Some screens came out blank or washed out, and their buttons ignored taps: backdrops added while a screen was built were drawn over its content and took the taps. This came from the redesign itself and never reached a commit | A screen's content layer is brought to the front once the screen is built, full-screen overlays are drawn above it, and backgrounds always go to the back |
| 30 | Layout audit | On the Daily Gifts modal the Day 4 card covered part of the close button's touch area, and modal title ribbons were partly hidden by their own panel | One shared modal frame draws the ribbon and the close button after the panel, so both are on top |
| 31 | Trajectory accuracy test | The arc swept a ball 2% narrower than the real one, so where the real ball only clipped an edge on the way past (w5-g33, w7-g13), the marker showed a later contact | The arc sweeps the ball's full radius |
| 32 | Content test timeout | The smoke test left the game running and capped at 60 fps, so the next test in the same run was throttled and passed its 30-minute limit | Tests that boot the game shut it down and lift the frame cap afterwards, and the content tests start outside any running game |
| 33 | Windows build for the screenshots | A batch build started on another platform switched targets inside the run; the scripts were not recompiled for the new target, and the Addressables build failed with "Unable to build with the current configuration" | Batch builds no longer switch: they stop and say to start Unity with `-buildTarget` |
| 34 | Screenshot review (notched phone) | The aim lesson's coach mark ("Drag anywhere to aim…") showed through the gap between the level-start card and the goals on tall phones, and stuck out above the level-info sheet when that opened mid-aim | Coach marks step aside while any card covers the HUD, and a lesson in progress comes back when the card closes |
| 35 | Screenshot review (aim gallery) | The camera's Neutral tonemapper showed the white aim dots as light grey (about 208 of 255) and the gold impact marker as pale khaki; on a yellow block the marker all but disappeared | The dots and the marker are tinted in HDR, so they show white and gold where the camera renders in HDR, and the marker's ring and centre dot sit on a dark shadow |

## Aim arc accuracy

`AimArc_MatchesTheBallsFlightAndFirstImpact` boots the real game and plays every eighth shipped level (17 levels).
On each it fires three shots: the recorded solution and two seeded aims a few degrees away. For each shot it
compares the arc the player sees with what the cannonball then does, step by step:

* **Path.** On every free-flight step the real ball's centre must be within 10 mm of the arc. Worst error: 0.5 mm.
* **First touch.** After every physics step the test sweeps the real ball, with its own collider and collision
  layers, along the move its real position and velocity give for the next step, against the scene as it stands
  then. That finds where the ball really first touches something, without using the predictor. The marker must be
  within 30 mm of that point, and both that touch and the engine's first contact report must come within one step
  of the arc's prediction. All 46 shots that hit something touched exactly where the marker showed (0 mm). The
  other 5 flew clear, and the arc showed no marker for them.
* **Engine contacts.** The physics engine's own contact reports confirm what was touched and when. Their contact
  points are only listed (up to 154 mm from the marker), because for a glancing hit the engine generates the
  contact up to a contact offset early and projects it onto the surface, so it is not the point of touch.
* **Moving scenery.** A shot whose first contact is with scenery that moved after the shot (a swinging or sliding
  part) would be reported but not failed, because the arc is drawn against the level as it stands at the shot.
  None of the 51 shots did.

Every shot is written to the test output as a table row (level, aim, steps, errors, verdict).

## Layout

`EveryScreen_FitsPhonesAndTablets` walks every screen and modal, the same walk as the screen tour, on four shapes:
phone 16:9 (1080 × 1920), phone 20:9 (1080 × 2400), notched phone 19.5:9 (1179 × 2556, 177 units of notch and 102
of home indicator) and tablet 4:3 (1536 × 2048). The panel renders into a texture of each shape, so the result does
not depend on the editor window. On each of the 78 screen states, the layout audit checks the top layer:

* every tappable control is inside the safe area;
* it takes taps across its whole touch area, at least 120 × 120 units centred on it. The audit asks the panel what
  it picks at the area's corners and edge midpoints, and each answer must be the control, accepting a press that
  ends there, or the row that operates it. A control in a scroll view that is not fully in view is checked by size;
* no tappable control covers another;
* every text fits its box.

The screen tour runs the same audit in a built Windows player at four window shapes. Its last run, on commit
`2cb0678`, reported no problems on 108 screenshots: 21 screen states per shape and the aim view of 24 levels
([before and after comparisons](Screenshots/README.md)).

## Content validation

Validator 1.4 checked all 351 candidates (31 handcrafted, 320 generated) on 2026-12-13 between 13:50 and 14:12. It
ran 23,457 simulations, which took 21.5 minutes of validation time. Each candidate stops at its first failed check.

| Verdict | Candidates |
|---|---|
| Passed | 217: all 31 handcrafted and 186 of 320 generated |
| Moves or breaks without a shot | 47 |
| Too precise: the best aim tolerance is under ±0.25° | 72 |
| No winning shot found | 11 |
| Lost a scene-history replay | 3 (w4-g10, w4-g32, w8-g39) |
| The stored shot lost a cold replay | 1 (w6-g36) |

* **Fallback aims.** For eight passing levels, the most central winning aim failed a replay, so a less central aim
  that passed every check was stored. These include the handcrafted w1-02 and w1-05. Earlier runs dropped both:
  validator 1.2 rejected w1-05 and validator 1.3 rejected w1-02.
* **w5-03 *Swing Shift*** measured ±0.18° and was rejected as too precise by validators 1.2 and 1.3. Those versions
  mapped each level in a physics scene that had already simulated the levels before it. With a fresh scene (1.4)
  it measured ±0.30° and passed.
* **Merge.** All 31 handcrafted levels ship. Each world is filled to 17 levels with generated levels, picked evenly
  across a difficulty score: aim tolerance 45%, losing aims on the map 40%, level size 15%. That makes 136 levels.
  All but World 1's first five tutorial levels (131) also feed the daily and endless pools.
* **Report.** The per-level results are in [level-validation-report.md](level-validation-report.md).

### Recorded shots in the real game

`ShippedLevels_RecordedSolutionsWinInTheGameAfterOtherLevels` drives the real game session (`LevelSession` and its
`SimulationDriver`, without UI or effects) through every shipped level in one long session. It goes in campaign
order, then in reverse, so each level runs after two different histories. Each attempt fires the recorded shot and
must win. Its final state must also hash equal to the validator's cold replay of the same shot. Frames run between
physics steps, so per-frame code (mechanism animation, body interpolation) runs as in the game. The campaign pass
runs at a fixed 30 fps (two physics steps per frame) and the reverse pass at a fixed 120 fps (a step every other
frame), so the result must not depend on the frame rate either.

**Result: all 272 attempts won, and every final state matched the validator's.** The test passed in all three runs
with the final game code: once with free-running frames, then twice at the fixed frame rates (the last run took 212 s).

It took two rounds to get there:

1. **The old test played the shots in one long-lived solver scene,** as the game used to play every attempt in the
   default physics scene. There, **7 of 272 plays lost**: w6-g11 and w6-g39 in campaign order; w6-g20, w5-g37,
   w4-g21, w3-g26 and w1-g39 in reverse. The fix (defects 20–22): each attempt is built into a new scene created
   with `LocalPhysicsMode.Physics3D` and gets a new debris pool, exactly as the validator builds a cold replay. It
   runs the validator's 30 pre-fire steps when it is built and then holds still until the shot. From the shot on,
   each step is `PreStep`, `PhysicsScene.Simulate`, `PostStep`, with the validator's settle rules.
2. **The new test then played the shots through the real session** (at that time with free-running frames, about
   one physics step per frame). 50 levels ended in a different state from validation, the same 50 in both orders,
   and 35 of them lost. History no longer mattered; game-only behaviour did:

   | Cause (defect) | Levels |
   |---|---|
   | Pressure plate cap jumped to the level origin; its collider moved between steps (23) | All 40 plate levels |
   | A cut rope's joint was destroyed a few steps later in the game, never in validation (25) | 9 of the 15 rope levels without plates |
   | Mesh cache shared between levels handed out another level's fracture pieces (26) | w5-g37 |

   Every spring level also has a plate, so the spring pad fix (24) is not tied to a measured failure. A step-by-step
   trace of the game against the validator found each cause: the first step at which the hash or the debris
   differed pointed at it.

This shows the game reproduces the validated simulation on this PC (x86-64). It says nothing about ARM64 phones.

## Builds

All three builds were made on 2026-12-13 from commit `2cb0678` by `BuildScripts`, in a batch-mode editor on the
Windows PC. **None has been installed or run on a device.** The builds made before the overhaul contained no font,
so they would have shown no text at all (defect 27); all three font assets are in these.

| Build | Result | What was checked |
|---|---|---|
| Android APK, `Builds/Android/DominoSmash-0.1.0-1.apk` | Built, 42.2 MB | `aapt`: package `com.dominosmash.game`, version 0.1.0 (code 1), minimum API 26, target API 36, ARM64 only, and the permissions listed in [DeviceCompatibility.md](DeviceCompatibility.md#builds-produced). `apksigner`: the signature verifies; the signer is the Android debug certificate. The game data contains the three font assets (`LilitaOne-SDF`, `Fredoka-SemiBold-SDF`, `Fredoka-Bold-SDF`); the APK built before the overhaul had none. |
| Android App Bundle, `Builds/Android/DominoSmash-0.1.0-1.aab` | Built, 41.8 MB | `bundletool validate` passes and the manifest matches the APK's. It is debug-signed, so Google Play would refuse it. |
| iOS Xcode project, `Builds/iOS/Xcode/` | Exported, 1,248 MB | Deployment target 16.0, ARM64, iPhone and iPad, bundle ID `com.dominosmash.game`, automatic signing with no team set, the haptics plugin, and Unity's privacy manifests. **Not compiled:** that needs a Mac with Xcode. |

The first two Android attempts failed in Gradle with `java.io.IOException: Unable to establish loopback connection`.
Java 17 creates its internal pipe sockets as files in the temp folder, and the environment these builds ran in
blocked them there. With the build's `TEMP` and `TMP` pointed at a project folder, both builds succeeded
([Deployment.md](Deployment.md#builds)). Gradle downloaded the Android Gradle plugin 9.1.1 and its libraries for
the first successful build.

## Running the tests

The results above came from the Unity editor in batch mode:

```powershell
& "D:\Unity\6000.7.0f1\Editor\Unity.exe" -batchmode -projectPath D:\smash\DominoSmash -runTests -testPlatform EditMode -testResults editmode.xml -logFile editmode.log
```

```powershell
& "D:\Unity\6000.7.0f1\Editor\Unity.exe" -batchmode -projectPath D:\smash\DominoSmash -runTests -testPlatform PlayMode -testCategory "^Smoke$;^Content$;^Trajectory$;^Layout$" -testResults playmode.xml -logFile playmode.log
```

Or use **Window › General › Test Runner** in the editor. Unity reads each category as a pattern, so anchor it:
`Content` alone also selects `ContentValidation`. That category is `[Explicit]`: it re-validates the queue written
by **Domino Smash › Content › 1. Write Candidates** and takes about 20 minutes.

## What is not tested

- **Devices.** No Android phone, iPhone or tablet: no frame rate, memory, battery, thermal, touch, haptics,
  lifecycle or interruption testing. The device matrix is in [DeviceCompatibility.md](DeviceCompatibility.md).
- **ARM64 physics.** Solutions were validated on x86-64. PhysX does not promise identical results on ARM.
- **UI on devices.** The layout test and the screen tour check every screen at four shapes, and every screen was
  inspected in screenshots of a Windows build. Nothing was checked on a touch screen, at a phone's real pixel
  density, or by a player: legibility, tap comfort and the feel of the aim gesture are unmeasured.
- **Frame rate.** No measurement on any phone or tablet, so the 60 FPS target is not shown to be met.
- **Store, ads and analytics SDKs.** These are simulated, so there are no purchase-interruption, receipt or
  ad-network tests.
- **Players.** No playtests; difficulty and fun are unmeasured.
