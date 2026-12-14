> **Historical baseline.** See [Gameplay overhaul](GameplayOverhaul.md) for the current controls, levels, build status and test results.

# Domino Smash — Game Design Document

*One Shot. Total Chaos.*

This document describes the game **as it is built** in this repository. Anything that the brief asks for but the
build does not contain is labelled **Not built** or **Partial**. [FeatureMatrix.md](FeatureMatrix.md) is the
requirement-by-requirement checklist.

| | |
|---|---|
| Genre | One-shot physics chain-reaction puzzle |
| Platforms | Android and iOS from one Unity 6 project, plus a Windows build for desktop QA |
| Orientation | Portrait |
| Session shape | Attempts of 15–45 s, instant restart, offline |
| Engine | Unity 6000.7 · URP · PhysX (TGS solver, fixed 60 Hz step) · UI Toolkit · Addressables |
| Content | 8 worlds; the shipped levels, with their validation data, are listed in [level-validation-report.md](level-validation-report.md) |

## 1. Pillars

1. **One shot.** Every attempt is one cannonball. The puzzle is finding the shot that starts the right chain reaction.
2. **Real physics, never canned.** Every collapse, roll, swing, slide and shatter is simulated. Nothing that decides
   the outcome is animated by hand.
3. **Readable chaos.** Destruction is big but legible. Effects, slow motion and camera moves support understanding.
4. **Fair puzzles.** Every shipped level has a recorded winning shot that is robust to small aim errors and replays
   identically. Levels that are unstable, unsolvable or too precise are rejected automatically.
5. **Respectful monetisation.** No ads during play, no paywalled progress, no fake scarcity.

## 2. Core loop

```mermaid
flowchart LR
  A[Enter level: overview shot] --> B[Inspect structure]
  B --> C[Drag to aim: yaw and pitch]
  C --> D[Fire the one ball]
  D --> E[Chain reaction plays out]
  E --> F{Judged when everything settles or the attempt times out}
  F -- win --> G[Stars, coins, next level]
  F -- fail --> H[Instant restart, hint after 3 fails]
  H --> C
  G --> A
```

The brief's eleven loop steps map one to one. "Adjust angle and power" is angle only: power is fixed per level
by its cannon definition, which keeps the puzzle about *where* to hit. Restarting rebuilds the level in place,
with no loading screen.

## 3. Rules

- **Objectives** (per level, data-driven: `LevelDefinition.objectives`):
  - `clearAllTargets`: every crystal target must be destroyed or knocked off the table.
  - `protectAll`: no protected object (porcelain vase) may break or fall.
  - `minDestruction`: a minimum share of destructible mass must be destroyed (usually 0).
  - `requireAllMechanisms`: every chain link must fire (used by the *Perfect Chain* daily modifier).
- **Kill plane.** The arena is a 16 × 12 tabletop with no rim. A body that falls below y = −8 is removed: a target
  counts as cleared, and a protected object as lost.
- **Judgement.** The attempt ends when the scene has been quiet for `settleSeconds` (1.1 s by default, 0.6 s once
  the level is already won) or when `maxSimulationTime` runs out. The game and the offline validator use the same
  `SettleMonitor` and `OutcomeEvaluator`, so a level is judged the same way in both. Failure reasons are
  *protected object broken* or *targets remaining*.
- **Stars.** 1 star for any win. 2 stars when destruction reaches the level's two-star threshold. 3 stars when, in
  addition, every chain link fired; levels without chain links use a destruction threshold instead. Implemented in
  `Scripts/Gameplay/Session/Outcome.cs`.

## 4. Controls

- **Relative-drag aiming.** Dragging anywhere outside the UI turns the cannon: horizontal drag sets yaw, vertical
  drag sets pitch. Slow drags are scaled down for fine adjustment. The finger never covers the cannon or the
  target. Keyboard and gamepad also work, for desktop QA and accessibility.
- **Release to fire.** Lifting the finger fires, but only once the aim has held still for 0.12 s (within 0.3°) after
  a drag of at least 3.5% of the screen height. The shot uses the aim from 0.05 s before lift-off, so the wobble of
  lifting a finger never moves it. A tap, a short drag or a flick never fires; lifting while the aim is still moving
  shows "Hold still a moment, then let go". While letting go would fire, the impact marker turns green and beats
  faster, and the guide's dots flow faster.
- **Cancel.** Dragging back into the circle where the drag started (radius 4.5% of the screen height, marked with
  a ✕) and letting go cancels the shot. A one-time lesson shows this to every player.
- **Fire with the button instead.** Settings › Controls › *Fire with* switches to a FIRE button, for players who
  prefer to aim in several strokes.
- **Aim guide.** The guide shows the ball's whole predicted flight to its first contact, with an impact marker there,
  for every player (the *Long Sight* booster that used to unlock this was retired; see §7). The prediction uses the
  same gravity, force fields and 1/60 s steps as the physics, and a PlayMode test checks it against real shots. It
  can be turned off in Settings, and a high-contrast option draws larger dots in bright yellow.
- **Aim sensitivity** and **invert aim** are in Settings.
- **Hint.** It sets the aim inside the recorded solution's tolerance window, within 35% of it, so firing straight
  away usually wins. It is free after 3 failed attempts on a level; before that it costs one rewarded video. This
  is deliberate, opt-in solution help, separate from the always-on aim arc.

## 5. Physics and materials

The physics budget is fixed and is the same on every device:
- Fixed 1/60 s step with interpolated rendering.
- TGS solver, 8 position and 2 velocity iterations.
- Enhanced determinism on.
- Bodies start asleep.
- At most 160 pooled debris pieces.

Slow motion only spaces the same fixed steps further apart, so it can never change an outcome.

| Material | Density | Friction (static / dynamic) | Breaks | Fracture style | Notes |
|---|---|---|---|---|---|
| Wood | 5 | 0.62 / 0.52 | yes (ΔV 9.5) | splinter | default structural material |
| Glass | 6 | 0.36 / 0.30 | yes (ΔV 3.4) | shatter | fragile panes |
| Ceramic | 5.5 | 0.55 / 0.48 | yes (ΔV 4.2) | shatter | pots and jars |
| Porcelain | 5.5 | 0.50 / 0.42 | yes (ΔV 3.6) | shatter | protected vases |
| Stone | 13 | 0.80 / 0.68 | yes (ΔV 14) | chunk | heavy, hard to break |
| Concrete | 11 | 0.85 / 0.72 | yes (ΔV 12) | chunk | walls and pedestals |
| Metal | 22 | 0.45 / 0.35 | no | — | ferrous, so magnets pull it; strongest impacts |
| Crystal | 4 | 0.50 / 0.42 | yes (ΔV 3) | shatter | the targets |
| Ice | 5 | 0.04 / 0.02 | yes (ΔV 6.5) | shatter | friction combine = minimum, so it slides |
| Rubber | 4 | 0.95 / 0.85 | no | — | restitution 0.86, bounce combine = maximum |

Fracture splits a body into convex pieces (`Physics/Meshes/Fracturer.cs`); the pieces come from a pooled debris
system. A body breaks when one impact exceeds its material's ΔV, or when damage passes its toughness. Damage
accumulates from every impact above 45% of ΔV.

## 6. Object library

All objects are level data (`type` + `material` + `role`), built at runtime from procedural meshes.

| Group | Object types (level `type`) |
|---|---|
| Destruction and structure | `block`, `domino`, `plank`, `pillar`, `jar`, `ramp`, `bridge` (collapsible), `weight` |
| Goals | `target` (crystal), `protected` (porcelain vase) |
| Rolling | `ball` (boulders and balls of any material) |
| Mechanisms | `pendulum`, `seesaw`, `gear`, `spring`, `conveyor`, `mover` (moving platform or ram), `plate` (pressure plate or button), `magnet` (attract or repel), `popcrate` (fictional "pop" puzzle crate: a confetti burst impulse, no explosives), `gravity` (gravity-change zone), `rope` (breakable, holds a suspended platform or weight) |

Mechanisms can be **linked**: a plate or button sends a signal that starts a conveyor, mover or magnet, which gives
delayed and timing-based chain reactions. Links count as *chain links* for the 3-star rule.

## 7. Projectiles and boosters

| Projectile | Use |
|---|---|
| Iron Ball (standard, 0.32 m, 3.2 kg, ferrous) | Every shipped level is solvable with it and uses it. |
| Heavy Ball (0.42 m, 7.5 kg, 90% speed) | *Heavy Ball* booster and daily modifier. |
| Bouncy Ball (rubber) | Defined in `ProjectileCatalog` but not used by any shipped level. |

| Booster | Effect | Coin price |
|---|---|---|
| Heavy Ball | A bigger, heavier ball for this attempt | 60 |
| Second Shot | One more ball before the level is judged | 80 |

Boosters are optional. No level needs one.

**Long Sight (retired in save version 3).** It showed the full flight path and impact marker for one attempt. That
guide is now always on, so the booster is gone: saves that still hold some are refunded 40 coins each (its last shop
price) on first load, with a one-time notice; the daily track and the starter bundle give coins in its place.

**Not built:** the brief's magnetic, penetrating, shockwave and precision balls.

## 8. Worlds

Each world teaches one family of mechanics. It opens with handcrafted teaching levels and continues with
generated levels that passed the same validation. Levels unlock in order: a level opens when the previous one is
completed, and a world opens with its first level.

| # | World | Tagline | Mechanics introduced | Closest world in the brief |
|---|---|---|---|---|
| 1 | Toy Workshop | Where every chain reaction begins. | Dominoes, towers, careful aim | World 1, Domino Workshop |
| 2 | Frost Peaks | Slippery ice and fragile glass. | Ice slides, glass panes | World 4, Frozen Kingdom |
| 3 | Clockwork Garden | Swing, tip and tick. | Pendulums, seesaws, pressure plates | World 3, Clockwork Factory |
| 4 | Sunset Canyon | Let gravity do the work. | Ramps, boulders, bridges | World 2, Rolling Valley |
| 5 | Rope Harbor | Cut the line, drop the cargo. | Ropes, hanging weights (suspended structures) | Part of World 6, Gravity Island |
| 6 | Spring Factory | Bounce it, belt it, press it. | Springs, conveyors, movers, buttons | Part of World 3 (moving platforms) |
| 7 | Magnet Lab | Bend the shot, defy gravity. | Magnets, gravity fields | World 5, Magnetic Laboratory, plus World 6 gravity |
| 8 | Pop Festival | One spark, total chaos. | Pop crates, combined finales | Worlds 7–8, Chaos City and Master of Destruction |

**Deviation from the brief.** The themes and their order differ from the brief's suggested list. The order follows
mechanical complexity: friction before momentum, and signals before magnets. Every mechanic the brief lists is
covered somewhere, but there is no dedicated "Chaos City" world; the combined-mechanics finales are in World 8.

## 9. Level design

- **Teach, then test.** The first levels of each world are handcrafted (`Editor/Levels/HandcraftedLevels.cs`).
  Each has a `teaches` line and an in-level hint. Generated levels follow (`Editor/Levels/LevelGenerator.cs`).
  They come from per-world templates with seeded variation, and every candidate is simulated before it can ship.
  This is controlled generation with validation, not uncontrolled randomness. Generated levels have **not**
  had a human review pass (see [KnownLimitations.md](KnownLimitations.md)).
- **Validation gate** (`Scripts/Gameplay/Solver/LevelValidator.cs`). Every shipped level must:
  1. Stand still when every body is woken, in a fresh physics scene: under 5 cm and 3° of drift, no breaks, no
     targets lost.
  2. Have a winning shot that the solver can find.
  3. Keep winning across a 7×7 grid of aim offsets at 0.2° spacing, giving a tolerance of at least ±0.25°.
  4. Replay its recorded shot, exactly as stored, bit-identically in two fresh physics scenes.
  5. Keep winning after scene history. In four fresh scenes, a decoy attempt is played first, and the recorded shot
     must win in every one. The game runs each attempt in a fresh scene, so this only shows that the shot does not
     need a perfectly clean simulation.

  The record is tied to a content hash and the validator version, and the build refuses stale content.
- **Difficulty.** A heuristic score combines aim tolerance (45%), how sparse winning shots are in the map (40%) and
  body count (15%), and maps to a 1–5 label. Generated levels are spread evenly across each world's difficulty
  range. Handcrafted levels keep their slots.
- **Alternative solutions.** These are not designed or verified on purpose. The aim map shows how many nearby
  shots win, but different strategies are not detected.

## 10. Modes

| Mode | Status | Design |
|---|---|---|
| Classic (Campaign) | Built | The main experience: worlds in order, one ball, stars. |
| Daily Challenge | Built | One validated level per UTC day from a daily pool, with a modifier: none, *Heavy Ball* (free heavy ball), *No Arc* (no aim arc) or *Perfect Chain* (win only counts with every chain link fired). |
| Endless | Built | Validated levels in a shuffled run with increasing depth. A failure ends the run unless the player revives once with a rewarded video. Ends with a summary screen. |
| Perfect Reaction | Partial | Exists as the *Perfect Chain* daily modifier and the 3-star rule, not as a separate mode. |
| Precision | Partial | Protected objects appear throughout the campaign; there is no separate mode. |
| Expert | Not built | Only a mode tag in the level editor. |

## 11. Progression, economy and rewards

- **Coins.** Earned: 20 for a first clear, 10 per new star, 3 for a replay win, plus daily rewards, achievements and
  the (simulated) shop. Spent: boosters. The balance and every transaction are clamped and validated; local saves
  are treated as editable.
- **Daily reward track.** 7 steps, one claim per UTC day: 25 → 70 → 40 → 40 + Heavy Ball → 50 → 100 →
  100 + Second Shot. Missing a day never resets progress. (Days 2 and 6 gave a Long Sight before it was retired;
  they now add its 40-coin price.)
- **Achievements.** 11 milestones, each with a coin reward:

  | Achievement | Goal |
  |---|---|
  | First Topple | Win your first level |
  | Butterfingers | Break 100 objects |
  | Wrecking Crew | Break 1,000 objects |
  | Sharpshooter | Clear 50 crystal targets |
  | Star Collector | Earn 30 stars |
  | Constellation | Earn 90 stars |
  | Perfectionist | Three-star 10 levels |
  | Chain Reaction | Trigger every chain link in 5 levels |
  | Regular | Complete 7 daily challenges |
  | Marathon | Reach depth 10 in Endless |
  | World Tour | Finish the whole campaign |

- **Not built:** cosmetic cannon skins, projectile skins, purchasable environment themes and a cosmetic inventory.
  World themes are fixed per world.

## 12. Monetisation design

All of it sits behind `IAdsService` and `IStoreService`. The build uses **simulated** implementations
(`SimulatedAdModal`, `SimulatedStoreService`); no ad network or store SDK is integrated (see
[Deployment.md](Deployment.md)). The rules below are implemented and covered by tests.

- **No ads during gameplay** and none after a failed attempt.
- **Interstitials** only between levels: the first after 8 completed levels, then at most every 3, with a cooldown
  of at least 180 s. *Remove Ads* stops them.
- **Rewarded videos** are always optional, at most 12 per day:
  - `hint`: a hint before the free threshold.
  - `endless_revive`: one revive per Endless run.
  - `shop_coins`: free coins in the shop.
- **In-app products** (prices shown to players come from the store; these are fallbacks):

  | Product | Type | Fallback price | Content |
  |---|---|---|---|
  | Remove Ads | non-consumable | $2.99 | no interstitials |
  | Pouch of Coins | consumable | $0.99 | 300 coins |
  | Chest of Coins | consumable | $4.99 | 1,800 coins |
  | Booster Bundle | consumable | $1.99 | boosters |

- Purchases are fulfilled once per transaction id. Restore purchases is in Settings. The design has no
  countdowns, scarcity timers or paywalled levels.

## 13. Game feel

- **Camera** (`CameraDirector`): overview from behind the cannon, drift toward the action during the chain
  reaction, and an orbit for victory. It runs on unscaled time so slow motion stays smooth. Screen shake uses a
  trauma model and is disabled by *Reduce motion* or *Screen shake: off*.
- **Slow motion** (`TimeController`, triggered by `FeedbackRouter`), in three moments, each with a cooldown:
  - the final target: 0.28× for 0.75 s;
  - a protected object lost: 0.35× for 0.45 s;
  - a pop-crate burst: 0.5× for 0.22 s.

  It can be turned off in Settings and never changes physics results.
- **VFX** (`VfxService`): procedural bursts of seven kinds (dust, shards, sparkle, confetti, smoke, flash and
  ring), using one particle system per kind. Counts scale with the quality tier.
- **Audio** (`AudioService`): pooled voices with per-sound throttling, voice stealing and priorities, so a
  collapsing tower doesn't become noise. Pitch varies, stereo pan follows screen position, and music crossfades.
  All clips are synthesised offline by the editor (see [AssetLicences.md](AssetLicences.md)).
- **Haptics.** Android uses `VibrationEffect`, iOS uses UIKit feedback generators through a native plugin. Haptics
  are throttled and can be switched off in Settings.

## 14. Screens and flow

Splash → (first run) Consent → Home → World map → Level select → Level card → Gameplay HUD → Victory or Failure →
next level or home.

- **Level card** (campaign and daily levels): the level's goals, its boosters and a PLAY button. The level is built
  and framed behind it, so play starts the moment the card closes. Endless runs skip it.
- **Gameplay HUD:** the goals, with live counts, stay on screen for the whole attempt. The **?** button opens the
  level info (goals, what is new in this level, its tip and the controls) and pauses the game while it is open.
- **Overlays:** Pause, Level info, Settings, Shop, Achievements, Daily reward, Credits, Confirm dialogs, the
  simulated ad and the Endless summary.
- **Booster selection** is on the level card and in the gameplay HUD.
- **Onboarding:** a coach mark teaches drag-to-aim and release-to-fire until the first shot fired that way, and
  comes back after any drag that ends without a shot. The drag-back-to-cancel lesson follows once, on the next
  drag. Levels with vases get a one-time "keep the vases safe" note, and each level's hint shows on its first
  attempt. The first world's handcrafted levels teach the rest.
- **Not built:** a separate loading screen (levels load from local Addressables without one).

## 15. Settings and accessibility

Settings include:
- Music, SFX, Vibration, Fire with (release or FIRE button), Aim sensitivity, Invert aim, Show aim guide,
  Slow-motion and Screen shake.
- Reduce motion, High-contrast hints and Larger text.
- Quality (Auto/Low/Medium/High) and Frame rate.
- Privacy choices, Restore purchases, Credits and Reset progress.

The UI is English only (no localisation). It uses two open-licence fonts, Lilita One for display text and Fredoka
for reading text ([AssetLicences.md](AssetLicences.md)).

## 16. Analytics (privacy-conscious)

- Events: `level_start`, `level_complete`, `level_fail` (with attempt counts), `hint_used`, `booster_used`,
  `economy`, `ad_shown` and `purchase`.
- They are written by a local file sink only, so nothing leaves the device in this build.
- The first-run consent screen and Settings › Privacy have separate choices for analytics, crash reports and
  personalised ads. Withdrawing analytics consent deletes anything stored locally.
- There is no account, advertising ID or personal data.
- **Not built:** retention cohorts (D1/D7/D30), crash-free-session reporting and a remote analytics backend.

## 17. Art direction

Original, procedural and stylised:
- Rounded and bevelled primitives built in code.
- A palette per world.
- A gradient sky dome and fog.
- A directional sun with soft shadows (on the High tier; lower tiers reduce or drop shadows).
- A few distant procedural decorations (floating islands and clouds).

There are no imported models or textures, and no starter assets in the build. The look is cleaner and simpler
than a commercially art-directed title. Human art direction and art polish remain the largest content gap (see
[KnownLimitations.md](KnownLimitations.md)).
