# Domino Smash gameplay playtest

December 13, 2026 · Unity 6000.7.0f1 · Windows x64

## What to play

Extract the full Windows preview and launch **DominoSmash.exe**. Play through the first five stages, then try Glass Feet (11), Ripple (16), Aftershock (18) and Twin Viaducts (20). These are good places to judge weight, cascading impacts and whether the player understands a multi-shot goal. No one has rated the feel or difficulty yet.

Tap or click a block. The barrel turns for about 130 ms and the ball leaves the muzzle. A short arc shows the predicted first contact. A second tap during wind-up, a blocked path, a paused game and a tap on a control cost no balls. For fine adjustments, drag outside the controls, steady your aim and release. Optional FIRE confirmation is in Settings. Opening the question mark pauses the level. Campaign play skips the old pre-level card. Daily challenges still show their modifier.

| Stages | Starting design | Current coverage |
|---|---|---|
| 1–20 Easy | Learn to topple blocks, find supports and trigger chains | 20 newly authored layouts. The recording for 12 uses more than one ball. |
| 21–45 Medium | Ice, guarded crystals, pendulums and switches | Migrated levels. Extra balls allow recovery. |
| 46–75 Hard | Bridges, ramps, rope releases, falling weights and guarded objects | Migrated levels. Existing precision aiming remains available. |
| 76–136 Extreme | Moving parts, magnetic and gravity zones, pop crates and compound mechanisms | Migrated levels. The difficulty label is provisional. |

The earlier game expected a single precision shot at crystals. The public [Royal Smash listing](https://play.google.com/store/apps/details?id=com.cyphergames.royalsmash) emphasizes a readable cannon, immediate contact and chain reactions. This pass focuses on the input delay, sight lines, physical contact, and intelligible reasons for winning or losing. The reference's audio and internal physics were not measured. All shapes, materials and sounds come from this project. No reference-game assets were imported.

## Rules and simulation

- Each attempt builds a local 3D physics scene. The 60 Hz step, 30 preflight steps, rigidbody interpolation, continuous ball collision detection and per-attempt debris budget remain shared by the player and solver. Aiming uses a camera ray to the first surface. The discrete gravity solve includes the offset from the pivot to the muzzle. A sphere sweep checks the path including active force fields, then checks it again before launch. Fast-moving objects can still intercept or dodge a shot.
- A required toppling block clears once when its centre drops more than 0.55 scene units, its local up axis tilts about 52 degrees from spawn, it fractures or it crosses the kill plane. Cleared intact blocks retain collisions. Crystal stages retain their break or kill-plane rule. A broken or lost protected object fails its protection objective.
- The default reload is 0.65 simulation seconds. Subsequent shots keep earlier balls in the scene. The final shot waits for the quiet interval and pending signals. Active motion can extend the wait past the nominal simulation budget. The offline solver rejects an over-budget replay. Unprotected toppling levels can celebrate after the last irreversible clear while the rest of the cascade plays out.
- Impact voices use body material, speed, impulse, mass, size and screen position. The second body contributes its own impact, with board resonance, slide cues, varied pitch, and a throttled layer for heavy cascades. The mix uses existing original synthesized samples. The preview video mixes logged sound events with their source clips and recorded gain, pitch and pan. It omits background music. It is not a recording of system audio.
- The 60-to-30 fps fallback activates after sustained slow windows on the lowest automatic graphics tier. A lower tier keeps the fixed physics tick unchanged. Projectiles still allocate an object per shot. Prior balls are retained for physical interactions, with no cross-attempt ball pool.
- Local analytics add attempt shot counts, restarts and abandonment. No player telemetry was collected. The editor score combines precision, sensitivity, layout, targets, material variety, timed mechanisms, protection, chains and shot budget. Its weights are editable in ContentPipeline. The bands are design targets and have no human completion-rate calibration.

## Content and save compatibility

The catalog keeps all 136 IDs and original unlock order. Schema 2 adds ball limits, cooldowns, campaign numbering, toppling and optional shot sequences. A schema 1 import receives a world-based allowance. Earlier single-shot records still work. The existing player save format is unchanged. Existing stars, owned products, transaction IDs and coins remain attached to the same profile. The first 20 IDs now refer to the new boards, so historical best times and stars are for their previous layouts.

Use **Domino Smash → Level Editor**. Set the allowance, reload, objective, object roles and mass or friction overrides. Play the level without boosters, then use **Capture winning attempt** on the Validation tab while the win is still loaded. A recording stores the target where available, yaw, pitch, power and physics step. Validate before merging. The hash covers physics, allowance, timing and solution. Curated catalogs merge validated edits by ID. Add a new ID explicitly to the catalog when extending it.

## Evidence and limits

[Per-level validation](level-validation-report.md) lists the measured results. The preview uses the existing Windows Mono player, newly compiled project assemblies and unpacked level JSON. The normal Unity project continues to load Addressables. Windows preview compilation defines SMASH_PREVIEW. The QA harness and loose JSON path are excluded from normal mobile builds.

- On December 14, the desktop Unity editor with Android Build Support connected to its licensing client and rebuilt Addressables and the ARM64 APK. The earlier batch run had exited with code 199. The APK build reported zero errors and two warnings. The Unity Test Runner was not run during this retry.
- The APK passed signature and alignment checks. The signing certificate matches the preceding test APK. Its packaged catalog and 136 level JSON files matched the project files byte for byte. The Android debug key is for testing. The AAB and Xcode export still predate the gameplay changes. Phone installation, ARM replays, touch, haptics, battery, thermals and frame rates remain unverified.
- There are 116 retained crystal stages, including 94 previously generated layouts. These have winning standard-shot replays. Tap-only play and smooth difficulty across those stages remain to be established. Expanding to 100 handcrafted stages depends on testing the opening set with players.
- The underlying runtime attempted Unity service requests during offline tests. Gameplay succeeded with those requests unavailable. Test automation uses an isolated data directory. Purchases and ads remain simulations.

## Further checks

Use a fresh profile and an existing profile on ARM64 Android and iOS. Test interruption during wind-up, repeat the stored sequences, review obstruction feedback, and measure the frame-time distribution during heavy collapses over an extended session. Watch first-time players attempt the opening stages without coaching. Record first-attempt wins, taps, retries, early exits and whether they voluntarily continue.

Technical references include [Unity fixed-step scene simulation](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/PhysicsScene.Simulate.html), [Android game system tracing](https://developer.android.com/games/optimize) and [Apple game development](https://developer.apple.com/games/).
