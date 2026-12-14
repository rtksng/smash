# Domino Smash playtest results

December 13, 2026 · Windows x64 · Unity 6000.7.0f1 · Internal QA

**136/136 stable boards. 272/272 cold wins. 408/408 session wins. 60/60 screen-tap wins.**

Every board passed the four-second wake test. Two fresh PhysX scenes per level reproduced a win with matching sampled state hashes and no protected losses. The gameplay session then replayed each level at simulated 30, 60 and 120 fps with a fixed 60 Hz physics step. The 120 fps pass ran in reverse order. The 60 fps pass used reduced detail. The shot column shows standard balls used and allowed. No booster was used.

The first 20 puzzles also passed screen-coordinate taps at 540 × 960, 486 × 1080 and 768 × 1024, with duplicate inputs rejected and the full budget restored after restart. The miss test used all three balls before the first level failed. The extracted Windows archive passed an opening campaign playthrough from first tap through victory and loading level 2. A synthetic save retained stars, coins, product ownership and transaction history.

Of 80 additional trials perturbing only the first shot by 0.3 degrees horizontally or vertically, 78 won. One variation each lost on Aftershock and Twin Viaducts. Later levels have recorded aims. Their tap-only path was not checked.

**Performance.** Time and peak columns come from the recorded desktop solver run. The median of per-level peak physics-step times was 0.561 ms, the 95th percentile was 1.122 ms and the maximum was 7.474 ms. The largest sampled awake count was 48. These timings exclude rendering, audio and UI. Simulated render rates are inputs to a replay test. They do not establish 60 fps on any device.

**Release status.** Mobile scripts compiled. Editor licensing blocked a full rebuild and Unity Test Runner execution. Hardware testing, subjective sound review, human difficulty calibration and cross-platform replay are outstanding. The first 20 boards are new. The other 116 retain earlier designs.

## Level evidence

| # | ID and name | Band | Balls | Cleared | Cold wins | Session wins | Tap wins | Sim seconds | Peak awake | Peak step ms |
|---:|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | w1-01 · First Smash | Easy | 1 / 3 | 1 / 1 | 2/2 | 3/3 | 3/3 | 1.47 | 1 | 0.427 |
| 2 | w1-02 · Double Decker | Easy | 1 / 3 | 2 / 2 | 2/2 | 3/3 | 3/3 | 1.53 | 7 | 7.474 |
| 3 | w1-03 · High Rise | Easy | 1 / 4 | 4 / 4 | 2/2 | 3/3 | 3/3 | 1.73 | 9 | 0.422 |
| 4 | w1-04 · Balancing Act | Easy | 1 / 3 | 4 / 4 | 2/2 | 3/3 | 3/3 | 1.67 | 9 | 0.409 |
| 5 | w1-05 · Side by Side | Easy | 2 / 5 | 6 / 6 | 2/2 | 3/3 | 3/3 | 3.10 | 8 | 0.568 |
| 6 | w1-06 · The Gate | Easy | 2 / 4 | 3 / 3 | 2/2 | 3/3 | 3/3 | 2.68 | 11 | 0.630 |
| 7 | w1-g20 · Three Steps | Easy | 3 / 5 | 9 / 9 | 2/2 | 3/3 | 3/3 | 4.55 | 12 | 0.651 |
| 8 | w1-g05 · The Keel | Easy | 1 / 4 | 6 / 6 | 2/2 | 3/3 | 3/3 | 1.73 | 11 | 0.364 |
| 9 | w1-g39 · Courtyard | Easy | 3 / 5 | 10 / 10 | 2/2 | 3/3 | 3/3 | 4.55 | 12 | 0.356 |
| 10 | w1-g32 · Open Windows | Easy | 2 / 4 | 8 / 8 | 2/2 | 3/3 | 3/3 | 3.23 | 12 | 0.412 |
| 11 | w1-g33 · Glass Feet | Easy | 2 / 4 | 5 / 5 | 2/2 | 3/3 | 3/3 | 2.65 | 21 | 0.503 |
| 12 | w1-g01 · Fine China | Easy | 2 / 4 | 5 / 5 | 2/2 | 3/3 | 3/3 | 3.02 | 19 | 0.880 |
| 13 | w1-g07 · Heavy Crown | Easy | 1 / 3 | 5 / 5 | 2/2 | 3/3 | 3/3 | 1.63 | 30 | 0.533 |
| 14 | w1-g40 · Ice Road | Easy | 3 / 4 | 6 / 6 | 2/2 | 3/3 | 3/3 | 4.53 | 10 | 0.561 |
| 15 | w1-g38 · Split Decision | Easy | 2 / 4 | 6 / 6 | 2/2 | 3/3 | 3/3 | 2.82 | 28 | 0.648 |
| 16 | w1-g14 · Ripple | Easy | 1 / 3 | 6 / 6 | 2/2 | 3/3 | 3/3 | 2.12 | 10 | 0.390 |
| 17 | w1-g16 · Two Lanes | Easy | 2 / 4 | 10 / 10 | 2/2 | 3/3 | 3/3 | 3.37 | 16 | 0.688 |
| 18 | w2-01 · Aftershock | Easy | 1 / 3 | 6 / 6 | 2/2 | 3/3 | 3/3 | 2.28 | 6 | 0.194 |
| 19 | w2-02 · Castle Run | Easy | 2 / 4 | 9 / 9 | 2/2 | 3/3 | 3/3 | 3.08 | 19 | 0.555 |
| 20 | w2-03 · Twin Viaducts | Easy | 3 / 3 | 7 / 7 | 2/2 | 3/3 | 3/3 | 4.10 | 22 | 0.536 |
| 21 | w2-04 · Curling | Medium | 1 / 4 | 2 / 2 | 2/2 | 3/3 | — | 4.28 | 17 | 0.494 |
| 22 | w2-g11 · Silent Summit | Medium | 1 / 4 | 1 / 1 | 2/2 | 3/3 | — | 3.48 | 18 | 0.463 |
| 23 | w2-g18 · Brittle Lantern | Medium | 1 / 4 | 1 / 1 | 2/2 | 3/3 | — | 2.92 | 18 | 0.370 |
| 24 | w2-g38 · Icy Summit | Medium | 1 / 4 | 2 / 2 | 2/2 | 3/3 | — | 2.67 | 20 | 0.511 |
| 25 | w2-g26 · Icy Crevasse | Medium | 1 / 4 | 2 / 2 | 2/2 | 3/3 | — | 3.42 | 48 | 0.672 |
| 26 | w2-g27 · Crisp Hollow | Medium | 1 / 4 | 2 / 2 | 2/2 | 3/3 | — | 2.85 | 21 | 0.477 |
| 27 | w2-g04 · Snowy Crevasse | Medium | 1 / 4 | 1 / 1 | 2/2 | 3/3 | — | 2.68 | 15 | 0.405 |
| 28 | w2-g07 · Pale Ridge | Medium | 1 / 4 | 1 / 1 | 2/2 | 3/3 | — | 3.43 | 15 | 0.397 |
| 29 | w2-g24 · Frosty Icefall | Medium | 1 / 4 | 2 / 2 | 2/2 | 3/3 | — | 4.42 | 33 | 0.838 |
| 30 | w2-g22 · Chilly Hollow | Medium | 1 / 4 | 2 / 2 | 2/2 | 3/3 | — | 2.83 | 34 | 0.925 |
| 31 | w2-g09 · Shiny Window | Medium | 1 / 4 | 2 / 2 | 2/2 | 3/3 | — | 2.68 | 19 | 0.473 |
| 32 | w2-g23 · Silent Drift | Medium | 1 / 4 | 2 / 2 | 2/2 | 3/3 | — | 4.45 | 21 | 0.479 |
| 33 | w2-g21 · Shiny Crevasse | Medium | 1 / 3 | 3 / 3 | 2/2 | 3/3 | — | 3.20 | 21 | 0.400 |
| 34 | w2-g13 · Gleaming Pass | Medium | 1 / 3 | 1 / 1 | 2/2 | 3/3 | — | 2.90 | 16 | 0.364 |
| 35 | w3-01 · Swing Time | Medium | 1 / 3 | 2 / 2 | 2/2 | 3/3 | — | 5.87 | 15 | 0.867 |
| 36 | w3-02 · Relay | Medium | 1 / 3 | 2 / 2 | 2/2 | 3/3 | — | 4.32 | 22 | 0.581 |
| 37 | w3-03 · Clockwork | Medium | 1 / 3 | 2 / 2 | 2/2 | 3/3 | — | 5.20 | 15 | 0.571 |
| 38 | w3-04 · Wrecking Ball | Medium | 1 / 3 | 2 / 2 | 2/2 | 3/3 | — | 4.07 | 15 | 0.958 |
| 39 | w3-g33 · Mellow Orchard | Medium | 1 / 3 | 1 / 1 | 2/2 | 3/3 | — | 3.97 | 8 | 0.442 |
| 40 | w3-g23 · Dewy Pergola | Medium | 1 / 3 | 1 / 1 | 2/2 | 3/3 | — | 3.97 | 9 | 0.374 |
| 41 | w3-g20 · Winding Greenhouse | Medium | 1 / 3 | 2 / 2 | 2/2 | 3/3 | — | 6.85 | 21 | 0.591 |
| 42 | w3-g06 · Humming Pergola | Medium | 1 / 3 | 2 / 2 | 2/2 | 3/3 | — | 6.78 | 18 | 0.403 |
| 43 | w3-g32 · Winding Lawn | Medium | 1 / 3 | 1 / 1 | 2/2 | 3/3 | — | 3.98 | 8 | 0.674 |
| 44 | w3-g02 · Breezy Sundial | Medium | 1 / 3 | 1 / 1 | 2/2 | 3/3 | — | 3.98 | 8 | 0.561 |
| 45 | w3-g10 · Blooming Lawn | Medium | 1 / 3 | 3 / 3 | 2/2 | 3/3 | — | 3.02 | 21 | 0.482 |
| 46 | w3-g17 · Swinging Arbor | Hard | 1 / 3 | 2 / 2 | 2/2 | 3/3 | — | 21.53 | 10 | 0.587 |
| 47 | w3-g26 · Breezy Gazebo | Hard | 1 / 3 | 3 / 3 | 2/2 | 3/3 | — | 3.93 | 22 | 0.619 |
| 48 | w3-g35 · Dewy Meadow | Hard | 1 / 3 | 2 / 2 | 2/2 | 3/3 | — | 5.75 | 17 | 0.476 |
| 49 | w3-g22 · Blooming Maze | Hard | 1 / 3 | 3 / 3 | 2/2 | 3/3 | — | 4.38 | 35 | 0.733 |
| 50 | w3-g01 · Mossy Meadow | Hard | 1 / 3 | 1 / 1 | 2/2 | 3/3 | — | 3.98 | 13 | 0.311 |
| 51 | w3-g28 · Clicking Pergola | Hard | 1 / 3 | 3 / 3 | 2/2 | 3/3 | — | 3.83 | 38 | 0.814 |
| 52 | w4-01 · Boulder Run | Hard | 1 / 3 | 3 / 3 | 2/2 | 3/3 | — | 7.53 | 22 | 0.687 |
| 53 | w4-02 · Bridge Out | Hard | 1 / 3 | 3 / 3 | 2/2 | 3/3 | — | 4.05 | 28 | 1.128 |
| 54 | w4-03 · Monoliths | Hard | 1 / 3 | 2 / 2 | 2/2 | 3/3 | — | 5.07 | 18 | 0.596 |
| 55 | w4-04 · Log Roll | Hard | 1 / 3 | 3 / 3 | 2/2 | 3/3 | — | 4.52 | 22 | 1.131 |
| 56 | w4-g30 · Crumbly Overlook | Hard | 1 / 3 | 2 / 2 | 2/2 | 3/3 | — | 5.53 | 15 | 0.479 |
| 57 | w4-g40 · Craggy Arch | Hard | 1 / 3 | 2 / 2 | 2/2 | 3/3 | — | 5.17 | 16 | 0.571 |
| 58 | w4-g05 · Rolling Butte | Hard | 1 / 3 | 2 / 2 | 2/2 | 3/3 | — | 5.18 | 16 | 0.771 |
| 59 | w4-g19 · Warm Canyon | Hard | 1 / 3 | 2 / 2 | 2/2 | 3/3 | — | 4.65 | 16 | 0.660 |
| 60 | w4-g25 · Amber Trail | Hard | 1 / 3 | 1 / 1 | 2/2 | 3/3 | — | 3.63 | 15 | 0.513 |
| 61 | w4-g21 · Sandy Outcrop | Hard | 1 / 3 | 2 / 2 | 2/2 | 3/3 | — | 3.35 | 26 | 0.691 |
| 62 | w4-g26 · Rusty Outcrop | Hard | 1 / 2 | 1 / 1 | 2/2 | 3/3 | — | 5.43 | 21 | 0.391 |
| 63 | w4-g33 · Sandy Ravine | Hard | 1 / 2 | 2 / 2 | 2/2 | 3/3 | — | 6.68 | 15 | 0.420 |
| 64 | w4-g18 · Crumbly Arch | Hard | 1 / 2 | 4 / 4 | 2/2 | 3/3 | — | 5.48 | 30 | 0.403 |
| 65 | w4-g22 · Golden Butte | Hard | 1 / 2 | 3 / 3 | 2/2 | 3/3 | — | 3.55 | 23 | 0.297 |
| 66 | w4-g08 · Windy Overlook | Hard | 1 / 2 | 2 / 2 | 2/2 | 3/3 | — | 11.25 | 15 | 0.512 |
| 67 | w4-g35 · Sunlit Arch | Hard | 1 / 2 | 2 / 2 | 2/2 | 3/3 | — | 3.32 | 16 | 0.607 |
| 68 | w4-g28 · Craggy Bluff | Hard | 1 / 2 | 3 / 3 | 2/2 | 3/3 | — | 4.97 | 27 | 0.689 |
| 69 | w5-01 · Cut Loose | Hard | 1 / 2 | 1 / 1 | 2/2 | 3/3 | — | 3.25 | 8 | 0.619 |
| 70 | w5-02 · Double Drop | Hard | 1 / 2 | 2 / 2 | 2/2 | 3/3 | — | 4.20 | 16 | 0.550 |
| 71 | w5-03 · Swing Shift | Hard | 1 / 3 | 2 / 2 | 2/2 | 3/3 | — | 7.93 | 13 | 0.649 |
| 72 | w5-04 · Anchors Away | Hard | 1 / 2 | 2 / 2 | 2/2 | 3/3 | — | 15.48 | 13 | 0.533 |
| 73 | w5-g35 · Breezy Harbour | Hard | 1 / 2 | 1 / 1 | 2/2 | 3/3 | — | 3.30 | 8 | 0.605 |
| 74 | w5-g23 · Breezy Jetty | Hard | 1 / 2 | 2 / 2 | 2/2 | 3/3 | — | 7.38 | 15 | 0.531 |
| 75 | w5-g19 · Foggy Wharf | Hard | 1 / 2 | 1 / 1 | 2/2 | 3/3 | — | 3.23 | 8 | 0.466 |
| 76 | w5-g37 · Anchored Cargo | Extreme | 1 / 2 | 2 / 2 | 2/2 | 3/3 | — | 4.38 | 31 | 0.980 |
| 77 | w5-g07 · Foggy Dock | Extreme | 1 / 2 | 2 / 2 | 2/2 | 3/3 | — | 10.52 | 17 | 0.623 |
| 78 | w5-g26 · Drifting Crane | Extreme | 1 / 2 | 1 / 1 | 2/2 | 3/3 | — | 4.97 | 8 | 0.693 |
| 79 | w5-g31 · Foggy Mooring | Extreme | 1 / 2 | 2 / 2 | 2/2 | 3/3 | — | 3.72 | 16 | 0.946 |
| 80 | w5-g15 · Misty Cargo | Extreme | 1 / 2 | 1 / 1 | 2/2 | 3/3 | — | 4.10 | 8 | 0.530 |
| 81 | w5-g33 · Coiled Lighthouse | Extreme | 1 / 3 | 2 / 2 | 2/2 | 3/3 | — | 5.80 | 16 | 0.621 |
| 82 | w5-g03 · Misty Pulley | Extreme | 1 / 2 | 2 / 2 | 2/2 | 3/3 | — | 16.33 | 17 | 0.581 |
| 83 | w5-g25 · Anchored Pulley | Extreme | 1 / 2 | 1 / 1 | 2/2 | 3/3 | — | 5.17 | 8 | 0.634 |
| 84 | w5-g14 · Drifting Mooring | Extreme | 1 / 2 | 1 / 1 | 2/2 | 3/3 | — | 2.92 | 8 | 0.370 |
| 85 | w5-g36 · Salty Mooring | Extreme | 1 / 2 | 3 / 3 | 2/2 | 3/3 | — | 3.23 | 21 | 0.487 |
| 86 | w6-01 · Bounce House | Extreme | 1 / 2 | 2 / 2 | 2/2 | 3/3 | — | 5.40 | 15 | 1.486 |
| 87 | w6-02 · Assembly Line | Extreme | 1 / 2 | 3 / 3 | 2/2 | 3/3 | — | 4.05 | 3 | 0.695 |
| 88 | w6-03 · Piston | Extreme | 1 / 2 | 1 / 1 | 2/2 | 3/3 | — | 4.25 | 12 | 0.331 |
| 89 | w6-g28 · Geared Spring | Extreme | 1 / 2 | 2 / 2 | 2/2 | 3/3 | — | 8.60 | 13 | 0.644 |
| 90 | w6-g04 · Geared Assembly | Extreme | 1 / 2 | 2 / 2 | 2/2 | 3/3 | — | 4.55 | 13 | 0.464 |
| 91 | w6-g01 · Whirring Gauge | Extreme | 1 / 3 | 2 / 2 | 2/2 | 3/3 | — | 7.57 | 13 | 0.440 |
| 92 | w6-g09 · Rattling Line | Extreme | 1 / 2 | 2 / 2 | 2/2 | 3/3 | — | 5.30 | 13 | 0.430 |
| 93 | w6-g34 · Buzzing Press | Extreme | 1 / 2 | 2 / 2 | 2/2 | 3/3 | — | 5.25 | 13 | 0.515 |
| 94 | w6-g06 · Busy Spring | Extreme | 1 / 2 | 2 / 2 | 2/2 | 3/3 | — | 6.93 | 13 | 0.530 |
| 95 | w6-g21 · Rattling Assembly | Extreme | 1 / 2 | 1 / 1 | 2/2 | 3/3 | — | 4.00 | 11 | 0.510 |
| 96 | w6-g22 · Buzzing Foundry | Extreme | 1 / 2 | 2 / 2 | 2/2 | 3/3 | — | 3.13 | 33 | 0.495 |
| 97 | w6-g11 · Bouncy Workshop | Extreme | 1 / 2 | 1 / 1 | 2/2 | 3/3 | — | 3.88 | 11 | 0.598 |
| 98 | w6-g17 · Clanking Press | Extreme | 1 / 2 | 1 / 1 | 2/2 | 3/3 | — | 3.00 | 11 | 0.324 |
| 99 | w6-g29 · Clanking Piston | Extreme | 1 / 2 | 3 / 3 | 2/2 | 3/3 | — | 6.15 | 37 | 0.830 |
| 100 | w6-g20 · Pressed Lever | Extreme | 1 / 2 | 1 / 1 | 2/2 | 3/3 | — | 4.52 | 10 | 0.303 |
| 101 | w6-g39 · Steamy Press | Extreme | 1 / 3 | 1 / 1 | 2/2 | 3/3 | — | 3.83 | 10 | 0.335 |
| 102 | w6-g30 · Busy Valve | Extreme | 1 / 2 | 2 / 2 | 2/2 | 3/3 | — | 4.10 | 24 | 0.430 |
| 103 | w7-01 · Iron Pull | Extreme | 1 / 2 | 2 / 2 | 2/2 | 3/3 | — | 6.10 | 16 | 1.122 |
| 104 | w7-02 · Zero-G Room | Extreme | 1 / 2 | 3 / 3 | 2/2 | 3/3 | — | 7.32 | 21 | 0.669 |
| 105 | w7-03 · Polarity | Extreme | 1 / 2 | 2 / 2 | 2/2 | 3/3 | — | 7.37 | 16 | 0.383 |
| 106 | w7-g07 · Quantum Chamber | Extreme | 1 / 2 | 2 / 2 | 2/2 | 3/3 | — | 3.82 | 14 | 0.437 |
| 107 | w7-g34 · Charged Coil | Extreme | 1 / 2 | 2 / 2 | 2/2 | 3/3 | — | 5.63 | 16 | 0.738 |
| 108 | w7-g14 · Static Reactor | Extreme | 1 / 2 | 2 / 2 | 2/2 | 3/3 | — | 3.40 | 14 | 0.465 |
| 109 | w7-g31 · Quantum Reactor | Extreme | 1 / 2 | 2 / 2 | 2/2 | 3/3 | — | 6.03 | 18 | 0.368 |
| 110 | w7-g16 · Buzzing Prototype | Extreme | 1 / 2 | 3 / 3 | 2/2 | 3/3 | — | 3.70 | 21 | 0.567 |
| 111 | w7-g19 · Quantum Field | Extreme | 1 / 3 | 3 / 3 | 2/2 | 3/3 | — | 5.60 | 21 | 0.591 |
| 112 | w7-g11 · Curious Prototype | Extreme | 1 / 2 | 2 / 2 | 2/2 | 3/3 | — | 6.13 | 16 | 0.458 |
| 113 | w7-g13 · Weightless Orbit | Extreme | 1 / 2 | 2 / 2 | 2/2 | 3/3 | — | 3.57 | 14 | 0.792 |
| 114 | w7-g25 · Weightless Signal | Extreme | 1 / 2 | 3 / 3 | 2/2 | 3/3 | — | 5.65 | 21 | 0.623 |
| 115 | w7-g06 · Glowing Pole | Extreme | 1 / 2 | 2 / 2 | 2/2 | 3/3 | — | 3.08 | 14 | 0.297 |
| 116 | w7-g23 · Curious Pole | Extreme | 1 / 2 | 2 / 2 | 2/2 | 3/3 | — | 7.17 | 30 | 0.780 |
| 117 | w7-g33 · Orbital Prototype | Extreme | 1 / 2 | 2 / 2 | 2/2 | 3/3 | — | 3.15 | 14 | 0.457 |
| 118 | w7-g20 · Polar Signal | Extreme | 1 / 2 | 3 / 3 | 2/2 | 3/3 | — | 3.88 | 42 | 0.545 |
| 119 | w7-g22 · Charged Pulse | Extreme | 1 / 2 | 3 / 3 | 2/2 | 3/3 | — | 3.52 | 21 | 0.660 |
| 120 | w8-01 · Confetti | Extreme | 1 / 2 | 5 / 5 | 2/2 | 3/3 | — | 2.68 | 41 | 1.987 |
| 121 | w8-02 · Chain Pop | Extreme | 1 / 3 | 3 / 3 | 2/2 | 3/3 | — | 4.15 | 45 | 0.525 |
| 122 | w8-03 · Grand Finale | Extreme | 1 / 2 | 3 / 3 | 2/2 | 3/3 | — | 4.32 | 35 | 1.369 |
| 123 | w8-g01 · Jolly Party | Extreme | 1 / 2 | 6 / 6 | 2/2 | 3/3 | — | 2.53 | 42 | 1.081 |
| 124 | w8-g12 · Popping Finale | Extreme | 1 / 2 | 3 / 3 | 2/2 | 3/3 | — | 6.13 | 36 | 0.597 |
| 125 | w8-g15 · Sparkly Spectacle | Extreme | 1 / 2 | 4 / 4 | 2/2 | 3/3 | — | 3.22 | 30 | 0.826 |
| 126 | w8-g17 · Dazzling Parade | Extreme | 1 / 2 | 3 / 3 | 2/2 | 3/3 | — | 2.53 | 24 | 0.739 |
| 127 | w8-g25 · Jolly Jubilee | Extreme | 1 / 2 | 4 / 4 | 2/2 | 3/3 | — | 8.70 | 30 | 0.713 |
| 128 | w8-g28 · Fizzy Bandstand | Extreme | 1 / 2 | 3 / 3 | 2/2 | 3/3 | — | 4.50 | 24 | 0.583 |
| 129 | w8-g31 · Zany Fanfare | Extreme | 1 / 2 | 3 / 3 | 2/2 | 3/3 | — | 4.65 | 42 | 0.550 |
| 130 | w8-g37 · Jolly Spectacle | Extreme | 1 / 2 | 2 / 2 | 2/2 | 3/3 | — | 5.88 | 19 | 0.524 |
| 131 | w8-g40 · Fizzy Party | Extreme | 1 / 3 | 5 / 5 | 2/2 | 3/3 | — | 4.53 | 36 | 0.976 |
| 132 | w8-g07 · Zany Finale | Extreme | 1 / 2 | 3 / 3 | 2/2 | 3/3 | — | 4.70 | 40 | 1.056 |
| 133 | w8-g24 · Popping Carnival | Extreme | 1 / 2 | 2 / 2 | 2/2 | 3/3 | — | 3.68 | 14 | 0.306 |
| 134 | w8-g03 · Sparkly Jubilee | Extreme | 1 / 2 | 2 / 2 | 2/2 | 3/3 | — | 5.98 | 25 | 0.589 |
| 135 | w8-g13 · Jolly Encore | Extreme | 1 / 2 | 4 / 4 | 2/2 | 3/3 | — | 5.08 | 37 | 0.570 |
| 136 | w8-g30 · Loud Encore | Extreme | 1 / 2 | 3 / 3 | 2/2 | 3/3 | — | 4.00 | 43 | 1.072 |
