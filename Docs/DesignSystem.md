> **Historical baseline.** See [Gameplay overhaul](GameplayOverhaul.md) for the current controls, levels, build status and test results.

# Domino Smash design system

The game's visual and interaction language: one source for every screen, component and effect.

The art is original and generated from code. The procedural UI art comes from [Tools/ui-art](../Tools/ui-art), so every asset can be rebuilt and kept consistent. The two fonts are open-licence downloads ([AssetLicences.md](AssetLicences.md)).

## Identity: "Playroom physics"

Domino Smash is a toy box come to life: dominoes, building blocks, marbles and a toy cannon on a tabletop world tour. The interface is made of the same toys.

- **Chunky toy plastic.** Buttons, plates and tiles are glossy slabs with a thick darker lip underneath. Pressing one pushes it down into its lip.
- **Domino tiles and pips.** Level cells are domino tiles: the number sits on the top half and the stars are pips on the bottom half. Round pips mark progress throughout the game.
- **Bold, friendly type.** Lilita One sets every display word and number, in white with a coloured outline that matches the surface underneath. Fredoka sets anything you read in sentences.
- **Clear world, quiet interface.** During play, the interface keeps to the top edge and the corners. The cannon, the aim guide and the structure always win.

Inspiration came only from publicly observable patterns in casual games: goal panels with live counts, lipped buttons, ribbon banners, and coins that fly to a counter. No layouts, assets or branding were copied.

## Colour

All colours are sRGB hex.

### Surfaces

Each slab is defined by four colours, used by buttons, plates and tiles.

| Token | Face top | Face bottom | Lip | Outline | Use |
|---|---|---|---|---|---|
| `green` | #9BF06A | #3CC23F | #278F33 | #18561F | Primary action: Play, Next, Continue, Claim |
| `blue` | #7EDBFF | #2F9EEE | #1D6DBE | #123F78 | Secondary action, info |
| `gold` | #FFE873 | #FFB11F | #D9800A | #7E4306 | Rewards, currency, purchase |
| `red` | #FF9A86 | #F2473E | #B32A2C | #6E161C | Close, destructive, failure |
| `purple` | #CDA6FF | #8D5CF2 | #6238C6 | #371C7E | Boosters, specials |
| `ivory` | #FFFFFF | #F2E8DA | #CBB79E | #5E4D40 | Neutral and icon buttons |
| `night` | #5544A8 | #3A2C80 | #241A55 | #160F38 | Gameplay plates (goal panel, level badge, counters) |
| `gray` | #E2E2EA | #B9B9C9 | #8F8FA6 | #55556B | Disabled |

### Ink and paper

| Token | Value | Use |
|---|---|---|
| `ink` | #2B1F4F | Body text on light surfaces, panel outlines |
| `ink-muted` | #2B1F4F at 65% | Secondary text |
| `paper` | #FFF9EC to #FCEBCB | Modal and card faces |
| `paper-rim` | #E2B985 | Modal lip |
| `scrim` | #120C2A at 62% | Behind modals |

### Meaning

Semantic colours match the objects in the 3D world.

| Token | Value | Meaning |
|---|---|---|
| `target` | #FF3D8B | Crystals: things you must smash |
| `protected` | #3D7BFF | Vases: things that must survive |
| `chain` | #FFB020 | Chain links and triggers |
| `success` | #3CC23F | Completed goals, ticks |
| `danger` | #F2473E | A broken protected object, failure |
| `star` | #FFC83D, with a #B86E00 outline | Stars |

Never use colour alone for a state: every state also has an icon, a tick or a count.

## Typography

Sizes are layout units on the 1080-wide reference screen (the panel scales to the device).

| Role | Font | Size | Fill | Outline | Shadow |
|---|---|---|---|---|---|
| Logo and result titles ("PERFECT!", "SO CLOSE!") | Lilita One, baked into sprites | — | White over a gradient | Thick ink | Baked |
| Banner | Lilita One | 92 | White | 5 px ink | 0 7, ink 55% |
| Screen title | Lilita One | 76 | White | 4 px, ink or the world's colour | 0 5, ink 55% |
| Ribbon title | Lilita One | 66 | White | 4 px, the ribbon's outline colour | 0 5, ink 55% |
| Coins won | Lilita One | 84 | White | 4 px ink | 0 5, ink 55% |
| HUD level plate | Lilita One | 52 | White | 3 px ink | 0 5, ink 55% |
| Button XL / L / M / S | Lilita One | 76 / 58 / 46 / 34 | White (ink on ivory) | 4 / 3.5 / 3 / 2.5 px, the button's outline colour | 0 3, black 22% (XL: 0 5) |
| Counters and currency | Lilita One | 44 | White | ink | — |
| Panel heading | Fredoka Bold | 50 | Ink | none | none |
| HUD text (goal line, coach marks) | Fredoka Bold | 34 (goal line 32) | White | 2.5 px ink | 0 3, ink 45% |
| Body | Fredoka SemiBold | 38 | Ink | none | none |
| Caption | Fredoka SemiBold | 30 | Ink, muted | none | none |

Rules:
- Two families only, in three font assets: Lilita One (a single weight, so bold is never synthesised), Fredoka SemiBold and Fredoka Bold.
- The font assets are dynamic SDF assets, filled in advance with every character the game's own text uses (`Editor/Setup/UiAssets.cs`) and kept filled in builds, so no glyph is rendered during play. A character outside that set is added at run time.
- Every text style names its font in the stylesheet. Nothing relies on a default theme font, which a player build does not have.
- Display text is always outlined when it sits on colour or on the 3D world. Body text sits only on paper.
- "Larger text" (Settings › Accessibility) raises body and caption text by about 20% and the HUD's lines by 18 to 25%. Layouts wrap text; they never clip it.

## Space, shape and depth

- **Grid.** 8 px base unit; spacing steps are 8, 16, 24, 32, 48 and 64.
- **Screen margins.** 40 px at the sides, plus the device safe area.
- **Touch targets.** Every control takes taps across at least 120 × 120 units, about 44 pt on a 390 pt-wide phone, centred on it.
  - Round buttons are drawn smaller than that: S 88 × 98, M 116 × 129, L 140 × 156, XL 176 × 196. Small rectangular buttons are 88 tall.
  - `TouchArea` (`Scripts/UI/Kit/Controls.cs`) gives each button and switch an invisible touch area that grows it to 120 on any short side. A press that starts or ends there still counts.
  - A settings or privacy row with a switch is one touch target: tapping anywhere on the row flips the switch, and the row is at least 120 tall.
- **Corner radii.** Buttons use a third of their height; plates 32 px; modals 56 px; domino tiles 28 px.
- **Depth.**
  - Lip height is 10% of the slab height, at least 8 px.
  - Drop shadow: ink at 30%, 6 px down, 5 px blur.
  - A pressed slab sinks by 65% of its lip.
- **Layering.**
  1. The 3D world.
  2. The HUD.
  3. Screens.
  4. The modal scrim and modals.
  5. Toasts.
  6. Flying rewards and particles.
- **Inside a screen.** UI Toolkit draws children in order and has no z-index, so the screen base class (`UiScreen`) keeps the order fixed. Backgrounds, shades, scrims, glows and light rays sit behind the content, so they never cover it or take its taps. Only an explicit overlay, such as the aiming cancel ring, sits above.

## Components

| Component | Anatomy | States |
|---|---|---|
| Button | Slab, Lilita label, optional leading icon, optional second line | Normal; pressed (sinks into the lip, 97% scale); disabled (gray slab) |
| Icon button | Round slab with a white or ink glyph | Same as Button; a badge dot shows when something is waiting |
| Modal | Scrim, then a paper panel with the ribbon across its top edge and, where the modal can be dismissed, a red close button on its top-right corner; content; the action row at the bottom | Enter: the scrim fades in (200 ms) and the panel pops from 82% (340 ms). Exit: 90% scale and fade (140 ms). Ribbon and close button are always drawn over the panel and its content (`Layout.ModalPanel`) |
| Ribbon | Coloured banner with folded tails and a Lilita title | Moves with its modal |
| Plate | Night slab for gameplay information (goal panel, level badge, shots) | A gold rim flashes when it updates |
| Goal chip | Icon, live count and a progress pip | Done: a green tick pops in, with a chime and a light haptic |
| Currency pill | Night plate, an overlapping coin or gem icon, a Lilita count and a "+" | The count ticks up; the icon bumps when coins arrive |
| Domino tile (level) | Ivory domino, number on top, three star pips below | Locked (gray with a lock); current (green glow and a bob); completed (gold pips) |
| World card | World colour slab, procedural emblem, name, star progress | Locked shows a padlock and the stars needed |
| Toggle | Pill track with a round knob | The knob slides in 160 ms with a slight overshoot; the track turns green |
| Slider | Night track, gold fill, ivory knob | — |
| Toast | Night plate with an icon and a short message | Slides down from the top (380 ms), then back up |
| Coach mark | Night plate with a short instruction and an animated hand pointer | Stays until the lesson is done; never blocks the buttons the player needs. In the HUD it sits under the goals, in the band the aim camera keeps clear of the targets and the arc, and it steps aside while a card covers the HUD |

## Gameplay HUD layout

Portrait, inside the safe area:

```
+--------------------------------------------------+
| [||]      [   Level 12   ]                  [?]   |
|           [ crystal 3/5 ][ vase 2/2 ]             |
|        Smash every crystal, keep vases safe       |
|        [===*=====*=====*]  62%   (after a shot)   |
|                                                   |
|                   (structure)                     |
|                                                   |
|                     (cannon)                      |
| [Heavy][+1 Shot]   (shots)              [restart] |
+--------------------------------------------------+
```

- **The objective never disappears.** The goal chips and the one-line objective stay on screen for the whole attempt. Counts update from game events. The info button pauses the game and opens the full instructions at any time.
- **The cannon zone stays clear.** While aiming, the camera puts the cannon's pivot low and centred on screen, between the bottom corners (see Aiming). No control overlaps it.
- **Thumb reach.** Frequent actions (restart, boosters) sit in the bottom corners. Rare ones (pause, info) sit at the top.
- **"Fire with: FIRE button"** adds a FIRE button to the bottom-right corner. The HUD also has a POWER slider there for levels that allow cannon power, but no shipped level does.

## Aiming

1. **Aim.** Touch and drag anywhere outside the interface to aim. Slow, deliberate drags turn the cannon more finely.
2. **Fire.** Lifting the finger fires, but only after the aim has stayed steady for 120 ms. A tap or a fast flick never fires.
3. **Cancel.** Drag back to where your finger started to cancel; a ✕ marks that spot. You can also lift off during a fast flick.
4. **Guide.** The aim guide draws the projectile's real flight to its first contact, using the same gravity and the same 1/60 s integration steps as the physics. It sweeps the ball's full radius, so the impact marker sits where the ball first touches anything, including a glancing touch on an edge. The marker turns green and beats faster when lifting the finger would fire.
   - The arc is a row of round dots, a white core in an ink rim, so it reads on light and dark ground. They flow from the muzzle to the marker, faster when a release would fire, and fade in and out at the ends.
   - The marker is a gold ring with a centre dot, each on a wider dark shadow, so it stays readable on light surfaces and on blocks of its own colour.
   - The camera's Neutral tonemapper shows plain white as light grey (about 208 of 255), so the dots and the marker are tinted in HDR: on the High tier the dots show at about 240 and the marker as a warm gold. Without an HDR colour buffer (Medium and Low tiers) the tint clamps, which gives the plain colours.
   - Each dot faces the camera, so it stays round however the arc runs away from the viewer, and keeps its size in the world (28 cm, 36 cm in high-contrast mode), so the row shrinks into the distance like the table. Dots are at least 2.4 diameters apart along the arc, and further apart under a low camera, so they never merge on screen. All dots are one mesh and one draw call.
   - The trajectory accuracy test (`Tests/PlayMode/TrajectoryAccuracyTests.cs`) fires real shots in shipped levels: the solution and nearby aims.
   - The arc must follow the real ball within 1 cm. The marker must be within 3 cm of where the ball first touches, on the same object and in the same physics step (±1) in which the engine reports the contact.
   - The latest results are in [TestReport.md](TestReport.md).
5. **Alternative control.** Settings › Controls › "Fire with" can switch to a FIRE button, for players who prefer to aim in several strokes.
6. **Camera.** While aiming, the camera stands behind and above the cannon (`CameraDirector.AimFraming`).
   - The cannon's pivot always appears at 21% of the screen height, centred, about 8.5 m from the camera.
   - The camera's height is solved so the targets sit in the open middle of the screen. It backs away when the targets would spread past the sides or reach the goals at the top.

## Motion

| Use | Duration | Easing |
|---|---|---|
| Button press / release | 70 ms / 180 ms | ease-out-cubic / ease-out-back |
| Screen enter / exit | 220 ms / 180 ms fade | ease-out / ease-in |
| Level change (wipe) | 300 ms in, 340 ms out | ease-out-cubic / ease-in-cubic |
| Modal enter / exit | 340 ms / 140 ms | ease-out-back pop from 82% / ease-in-quad |
| List entry | 320 ms per row, staggered | slide up 60 units |
| Star reveal | 360 ms each, 320 ms apart | scale from 190%, ease-out-back, then a sparkle burst |
| Counter tick-up | 800 ms | ease-out |
| Idle (Play button breathing, current tile bob) | about 1.6 s loop | sine |

Rules:
- Input is never blocked by an animation: every transition can be interrupted.
- Nothing bounces more than once.
- With Reduce Motion on, slides and scale pops become 120 ms fades, and idle loops and screen shake turn off.

## Feedback

| Event | Sound | Haptic | Visual |
|---|---|---|---|
| Button tap | Soft plastic click | Light | Press sink |
| Confirm / purchase | Bright two-note | Medium | Burst of pips |
| Aim settles (ready to fire) | — | Selection tick, at most every 0.35 s | The impact marker turns green and beats faster |
| Finger enters the cancel circle | — | Light | The circle grows and turns red |
| Fire | Cannon thump | Medium | Recoil, muzzle flash, smoke |
| Target smashed | Chime, rising in pitch | Medium | The goal chip counts up; a green tick pops in when it is done |
| Protected object broken | Low failure tone | Failure | Its chip shakes and turns red |
| Explosion | Pop | Heavy | Blast |
| Victory | Fanfare | Success | Banner, stars, confetti, coins fly to the counter |
| Failure | Soft descending tone | Failure | Banner shake, gentle desaturation |

## Performance rules

- **Sprites.** UI art is individual textures in `Resources/UI/Art`, each loaded once when first used and then cached (`Skin`). Slabs are 9-sliced from the borders in `SkinTable`, so one texture serves every width.
- **Layout and text.** No layout is rebuilt per frame: counters change text only when the value changes, and HUD updates are event-driven. The font assets come pre-filled (see Typography), so no glyph is rendered during play.
- **Particles.** UI particles come from a pool of reused elements (at most 96 live); world effects use pooled particle systems.
- **Allocation.** The aim guide allocates nothing per frame, and the predictor runs only when the aim changes.
