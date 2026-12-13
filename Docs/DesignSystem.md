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

| Role | Font | Size (px at 1080 wide) | Fill | Outline | Shadow |
|---|---|---|---|---|---|
| Logo | Lilita One | 150 | White over a gold gradient (baked sprite) | 12 px ink | 0 10 ink 55% |
| Banner title ("Level complete") | Lilita One | 92 | White | 8 px, ribbon outline colour | 0 6 |
| Screen title | Lilita One | 80 | White | 7 px ink | 0 6 ink 45% |
| Level number, big counters | Lilita One | 64 | White | 6 px surface outline | 0 4 |
| Button large / medium / small | Lilita One | 64 / 50 / 38 | White | 6 / 5 / 4 px, button outline colour | 0 4 |
| Counters and currency | Lilita One | 46 | White | 5 px night outline | 0 3 |
| Panel heading | Fredoka Bold | 50 | Ink | none | none |
| Objective line (HUD) | Fredoka Bold | 34 | White | 4 px night outline | 0 2 |
| Body | Fredoka SemiBold | 38 | Ink | none | none |
| Caption | Fredoka SemiBold | 30 | Ink, muted | none | none |

Rules:
- Two families only. Lilita One is a single weight, so bold is never synthesised; Fredoka uses its Medium, SemiBold and Bold cuts.
- Display text is always outlined when it sits on colour or on the 3D world. Body text sits only on paper.
- Large text mode raises body and caption by 20% and objective lines by 15%. Layouts wrap text; they never clip it.

## Space, shape and depth

- **Grid.** 8 px base unit; spacing steps are 8, 16, 24, 32, 48 and 64.
- **Screen margins.** 40 px at the sides, plus the device safe area.
- **Touch targets.** At least 120 px, which is about 44 pt on a 390 pt-wide phone. Round icon buttons are 132 px; the HUD's are 120 px.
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

## Components

| Component | Anatomy | States |
|---|---|---|
| Button | Slab, Lilita label, optional leading icon | Normal; pressed (sinks into the lip, 96% scale); disabled (gray slab, 70% opacity); loading (pips cycle) |
| Icon button | Round slab with a white or ink glyph | Same as Button; a badge dot shows when something is waiting |
| Modal | Scrim, then a paper slab, a ribbon header, content, and the action row at the bottom | Enter: scale 0.86 to 1 with ease-out-back, 320 ms. Exit: 0.94 with a fade, 180 ms |
| Ribbon | Coloured banner with folded tails; baked Lilita title | Drops in from 40 px above |
| Plate | Night slab for gameplay information (goal panel, level badge, shots) | A gold rim flashes when it updates |
| Goal chip | Icon, live count and a progress pip | Done: a green tick pops in, with a chime and a light haptic |
| Currency pill | Night plate, an overlapping coin or gem icon, a Lilita count and a "+" | The count ticks up; the icon bumps when coins arrive |
| Domino tile (level) | Ivory domino, number on top, three star pips below | Locked (gray with a lock); current (green glow and a bob); completed (gold pips) |
| World card | World colour slab, procedural emblem, name, star progress | Locked shows a padlock and the stars needed |
| Toggle | Pill track with a round knob | The knob slides in 120 ms; the track turns green |
| Slider | Night track, gold fill, ivory knob | — |
| Toast | Night plate with an icon and a short message | Slides down from the top; gone after 2.4 s |
| Coach mark | Hand pointer, a dotted path and a short instruction | Loops until done; never blocks the buttons the player needs |

## Gameplay HUD layout

Portrait, inside the safe area:

```
+------------------------------------------------+
| [Lv 12]   [ crystal 3/5 | vase 2/2 | chain 1/4 ]   [?][||] |
|           Smash every crystal, keep vases safe             |
|                                                            |
|                      (structure)                           |
|                                                            |
| [booster]                                                  |
| [booster]        "Drag to aim, release to fire"      [restart] |
|                   (  cannon zone: no UI  )                 |
+------------------------------------------------+
```

- **The objective never disappears.** The goal panel and its one-line objective stay on screen for the whole attempt. Counts update from game events, and the info button opens the full instructions at any time.
- **The cannon zone stays clear.** No interface element overlaps the cannon's on-screen bounds or the aim guide's first metre.
- **Thumb reach.** Frequent actions (restart, boosters) sit in the bottom corners. Rare ones (pause, info) sit at the top.

## Aiming

1. **Aim.** Touch and drag anywhere outside the interface to aim. Slow, deliberate drags turn the cannon more finely.
2. **Fire.** Lifting the finger fires, but only after the aim has stayed steady for 120 ms. A tap or a fast flick never fires.
3. **Cancel.** Drag back to where your finger started to cancel; a ✕ marks that spot. You can also lift off during a fast flick.
4. **Guide.** The aim guide draws the projectile's real flight to its first contact, using the same gravity and the same 1/60 s integration steps as the physics. An impact marker sits at that first contact.
5. **Alternative control.** Settings › Controls › "Fire with" can switch to a FIRE button, for players who prefer to aim in several strokes.

## Motion

| Use | Duration | Easing |
|---|---|---|
| Button press / release | 70 ms / 140 ms | ease-out-cubic / ease-out-back (overshoot 1.15) |
| Screen enter / exit | 260 ms / 180 ms | ease-out-cubic / ease-in-cubic |
| Modal enter / exit | 320 ms / 180 ms | ease-out-back / ease-in-cubic |
| Star reveal | 350 ms each, 220 ms apart | ease-out-back, then a sparkle burst |
| Counter tick-up | 600 to 900 ms | ease-out-quad |
| Idle (Play button breathing, current tile bob) | 1.6 s loop | sine |

Rules:
- Input is never blocked by an animation: every transition can be interrupted.
- Nothing bounces more than once.
- With Reduce Motion on, slides and scale pops become 120 ms fades, and idle loops and screen shake turn off.

## Feedback

| Event | Sound | Haptic | Visual |
|---|---|---|---|
| Button tap | Soft plastic click | Light | Press sink |
| Confirm / purchase | Bright two-note | Medium | Burst of pips |
| Aim moves | Ratchet tick every 1.5° (throttled) | Selection tick every 1.5° | Guide updates every frame |
| Fire | Cannon thump | Heavy | Recoil, muzzle flash, smoke ring |
| Goal completed | Chime | Light success | The chip's tick pops in |
| Protected object broken | Low buzz | Warning | Its chip shakes and turns red |
| Victory | Fanfare | Success | Banner, stars, confetti, coins fly to the counter |
| Failure | Soft descending tone | Failure | Banner shake, gentle desaturation |

## Performance rules

- **Sprites.** All UI sprites go in one atlas per screen group. Slabs are 9-sliced, so one texture serves every width.
- **Layout and text.** No layout is rebuilt per frame: counters change text only when the value changes, and HUD updates are event-driven. Text uses SDF font assets with static character sets.
- **Particles.** UI particles come from a small pool of reused elements (at most 64 live); world effects use pooled particle systems.
- **Allocation.** The aim guide allocates nothing per frame, and the predictor runs only when the aim changes.
