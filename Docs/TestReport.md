# Test report

All results below come from automated runs in Unity 6000.7.0f1 on a Windows 11 x64 laptop (Intel Core i5-11300H): a batch-mode editor
driven by the Unity CLI, on 2026-12-13. **No test ran on a phone.** See [What is not tested](#what-is-not-tested).

The EditMode run reports 175 tests: these 174 plus a stub test that the Addressables package ships.

## Summary

| Suite | Tests | Result | Notes |
|---|---|---|---|
| EditMode (`Tests/EditMode`) | 174 | **All passed** | Save system, economy, progression, rewards, daily/endless, ad pacing, serializer, level rules, RNG, event bus, meta wiring, shipped content, Boot scene, level editor |
| PlayMode smoke (`Category=Smoke`) | 1 | **Passed** | Boots the real game scene, plays level 1 with its recorded shot and wins |
| PlayMode content (`Category=Content`) | 3 | **All passed** | Every shipped level stands still, and its recorded shot wins and replays bit-identically. The real game session plays every recorded shot, after other levels, to a win in exactly the validator's final state ([details](#recorded-shots-in-the-real-game)) |
| Content validation (`Category=ContentValidation`, explicit) | 351 candidates | 217 passed, 134 rejected | The validator 1.4 run that produced the 136 shipped levels |

## EditMode suites

| Fixture | Tests | Covers |
|---|---|---|
| SaveSystemTests | 17 | Round trip; atomic file writes with a backup; tampered, truncated or unreadable primary → backup or fresh start; checksum and foreign-format rejection; newer-version rejection; v1 → current migration (once); sanitising hand-edited values; reset leaves no backup; storage failure reported |
| EconomyTests | 20 | Earning and spending, the balance never goes negative, max-balance cap, booster stacks capped at 99, starter pack only once, events |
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
| 17 | Requirements sweep | Every level shows the whole aim arc (`previewFraction` 1.0), so the *Long Sight* booster (40 coins) changed nothing while the arc was switched on | The standard arc shows the first 60% of the flight; Long Sight shows all of it, also when the arc is switched off |
| 18 | Requirements sweep | World 3's description promised seesaws, which no level uses | Now reads "Pendulums, pressure plates and gears" |
| 19 | Requirements sweep | The project setup script set the iOS minimum to 15.0 while the project uses 16.0, so re-running setup would have lowered it | The script sets 16.0 |
| 20 | PlayMode content (scene-history test) | The game played every attempt in Unity's default physics scene, which carried history from earlier levels, so 7 of 272 stored shots lost after earlier play | Every attempt runs in its own physics scene with a fresh debris pool, stepped exactly as the validator steps it. The test now drives the real `LevelSession` and compares final states |
| 21 | Review while fixing #20 | The game removed a ball that fell below the kill plane during the attempt, which the validator never does, so an attempt could be decided earlier than in validation | The ball stays in the simulation until the attempt is decided |
| 22 | Review while fixing #20 | Physics kept stepping while the player aimed, a different number of steps each time, and the game's pre-step logic read interpolated poses | The level holds still from the validator's 0.5 s pre-fire point until the shot, and each step starts from the simulated poses |
| 23 | PlayMode content (game-session test) | Pressure plates read the cap's rest position in `Awake`, which runs before the builder sets the cap. On the first frame the cap, mesh and collider, jumped to the level's origin, so nothing landing on a plate could press it. Pressing also moved the collider between physics steps. All 40 plate levels played differently from validation. This was in the game before #20 | The cap's mesh is a child without a collider, and only the mesh sinks. The rest pose is read after setup |
| 24 | Review while fixing #23 | The spring pad's wobble after a launch scaled the pad's collider between physics steps, which the validator never does | The pad's mesh is a child without a collider, and only the mesh wobbles |
| 25 | PlayMode content (game-session test) | Cutting a rope destroyed its freed joint at the end of the frame: in the game a few steps after the cut, in a validator replay (which runs inside one frame) never. Removing the joint changes the order in which PhysX solves constraints, so the motion drifted. 9 of the 15 rope levels ended in a different state from validation | The freed joint stays until the level is torn down |
| 26 | PlayMode content (game-session test) | The game shared one mesh cache across levels. Keys round sizes to the millimetre, so a level could get fracture pieces that an earlier level had made for a slightly different block. In w5-g37, four blocks broke into other pieces than in validation | Each level is built from its own mesh cache, as in a validator replay. Restarts reuse it |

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

All three builds were made on 2026-12-13 by `BuildScripts`, in a batch-mode editor on the Windows PC. **None has
been installed or run on a device.**

| Build | Result | What was checked |
|---|---|---|
| Android APK, `Builds/Android/DominoSmash-0.1.0-1.apk` | Built, 39.3 MB | `aapt`: package `com.dominosmash.game`, version 0.1.0 (code 1), minimum API 26, target API 36, ARM64 only, and the permissions listed in [DeviceCompatibility.md](DeviceCompatibility.md#builds-produced). `apksigner`: the signature verifies; the signer is the Android debug certificate. |
| Android App Bundle, `Builds/Android/DominoSmash-0.1.0-1.aab` | Built, 38.8 MB | `bundletool validate` passes and the manifest matches the APK's. It is debug-signed, so Google Play would refuse it. |
| iOS Xcode project, `Builds/iOS/Xcode/` | Exported, 1,230 MB | Deployment target 16.0, ARM64, iPhone and iPad, bundle ID `com.dominosmash.game`, automatic signing with no team set, the haptics plugin, and Unity's privacy manifests. **Not compiled:** that needs a Mac with Xcode. |

The first two Android attempts failed in Gradle with `java.io.IOException: Unable to establish loopback connection`.
Java 17 creates its internal pipe sockets as files in the temp folder, and the environment these builds ran in
blocked them there. With the build's `TEMP` and `TMP` pointed at a project folder, both builds succeeded
([Deployment.md](Deployment.md#builds)). Gradle downloaded the Android Gradle plugin 9.1.1 and its libraries for
the first successful build.

## Running the tests

```powershell
unity command test run --project-path D:\smash\DominoSmash -- --mode editmode
unity command test run --project-path D:\smash\DominoSmash -- --mode playmode --filter Smoke --filter-type Category --async-tests true
unity command test run --project-path D:\smash\DominoSmash -- --mode playmode --filter Content --filter-type Category --async-tests true
```

Or use **Window › General › Test Runner** in the editor. Category filters take one category per run. The
ContentValidation category is `[Explicit]`: it re-validates the queue written by
**Domino Smash › Content › 1. Write Candidates**.

## What is not tested

- **Devices.** No Android phone, iPhone or tablet: no frame rate, memory, battery, thermal, touch, haptics,
  lifecycle or interruption testing. The device matrix is in [DeviceCompatibility.md](DeviceCompatibility.md).
- **ARM64 physics.** Solutions were validated on x86-64. PhysX does not promise identical results on ARM.
- **UI.** No automated UI tests. Screens were checked only through the smoke boot and desktop play, with no
  per-screen visual inspection at multiple resolutions.
- **Store, ads and analytics SDKs.** These are simulated, so there are no purchase-interruption, receipt or
  ad-network tests.
- **Players.** No playtests; difficulty and fun are unmeasured.
