# Screenshots: before and after the UI overhaul

Captured by the screen tour (`Scripts/App/Dev/ScreenTour.cs`) in Windows builds made with `-screenTour`, at window
shapes that match phones and tablets. The tour walks every screen and modal with seeded demo data and runs the
layout audit on each one.

* **Before:** the baseline commit `9f9afdc`, at three shapes.
* **After:** commit `2cb0678` on the branch `feature/premium-ui-gameplay-overhaul`, at four shapes. The
  notched-phone shape is new, so it has no "before". Two modals are new too: the level-start card and the level
  info sheet.

> **The "before" images show no text.** The old interface had no font in its builds, so a built player drew no
> labels, captions or numbers at all, only icons (defect 27 in [TestReport.md](../TestReport.md)). In the editor it
> showed text in Unity's default font. The comparisons show what a player of those builds would have seen.

| Shape | Window | Before | After |
|---|---|---|---|
| Phone 16:9 | 540 × 960 | yes | yes, plus the aim gallery |
| Phone 20:9 | 450 × 1000 | yes | yes |
| Notched phone 19.5:9 | 462 × 1000, simulated notch and home indicator | no | yes |
| Tablet 4:3 | 750 × 1000 | yes | yes |

## Per-screen comparisons (before | after)

| Screen | Phone 16:9 | Phone 20:9 | Tablet 4:3 |
|---|---|---|---|
| Consent | [compare](phone16x9/Consent.jpg) | [compare](phone20x9/Consent.jpg) | [compare](tablet/Consent.jpg) |
| DailyReward | [compare](phone16x9/DailyReward.jpg) | [compare](phone20x9/DailyReward.jpg) | [compare](tablet/DailyReward.jpg) |
| Home | [compare](phone16x9/Home.jpg) | [compare](phone20x9/Home.jpg) | [compare](tablet/Home.jpg) |
| WorldMap | [compare](phone16x9/WorldMap.jpg) | [compare](phone20x9/WorldMap.jpg) | [compare](tablet/WorldMap.jpg) |
| LevelSelect | [compare](phone16x9/LevelSelect.jpg) | [compare](phone20x9/LevelSelect.jpg) | [compare](tablet/LevelSelect.jpg) |
| Settings | [compare](phone16x9/Settings.jpg) | [compare](phone20x9/Settings.jpg) | [compare](tablet/Settings.jpg) |
| Shop | [compare](phone16x9/Shop.jpg) | [compare](phone20x9/Shop.jpg) | [compare](tablet/Shop.jpg) |
| Achievements | [compare](phone16x9/Achievements.jpg) | [compare](phone20x9/Achievements.jpg) | [compare](tablet/Achievements.jpg) |
| Credits | [compare](phone16x9/Credits.jpg) | [compare](phone20x9/Credits.jpg) | [compare](tablet/Credits.jpg) |
| Confirm | [compare](phone16x9/Confirm.jpg) | [compare](phone20x9/Confirm.jpg) | [compare](tablet/Confirm.jpg) |
| SimulatedAd | [compare](phone16x9/SimulatedAd.jpg) | [compare](phone20x9/SimulatedAd.jpg) | [compare](tablet/SimulatedAd.jpg) |
| LevelStart | [compare](phone16x9/LevelStart.jpg) | [compare](phone20x9/LevelStart.jpg) | [compare](tablet/LevelStart.jpg) |
| Hud | [compare](phone16x9/Hud.jpg) | [compare](phone20x9/Hud.jpg) | [compare](tablet/Hud.jpg) |
| LevelInfo | [compare](phone16x9/LevelInfo.jpg) | [compare](phone20x9/LevelInfo.jpg) | [compare](tablet/LevelInfo.jpg) |
| Pause | [compare](phone16x9/Pause.jpg) | [compare](phone20x9/Pause.jpg) | [compare](tablet/Pause.jpg) |
| HudReaction | [compare](phone16x9/HudReaction.jpg) | [compare](phone20x9/HudReaction.jpg) | [compare](tablet/HudReaction.jpg) |
| Victory | [compare](phone16x9/Victory.jpg) | [compare](phone20x9/Victory.jpg) | [compare](tablet/Victory.jpg) |
| Failure | [compare](phone16x9/Failure.jpg) | [compare](phone20x9/Failure.jpg) | [compare](tablet/Failure.jpg) |
| Failure-Endless | [compare](phone16x9/Failure-Endless.jpg) | [compare](phone20x9/Failure-Endless.jpg) | [compare](tablet/Failure-Endless.jpg) |
| EndlessSummary | [compare](phone16x9/EndlessSummary.jpg) | [compare](phone20x9/EndlessSummary.jpg) | [compare](tablet/EndlessSummary.jpg) |
| Splash | [compare](phone16x9/Splash.jpg) | [compare](phone20x9/Splash.jpg) | [compare](tablet/Splash.jpg) |

## Overviews

Every "after" screen of a shape on one sheet:

* [Phone 16:9](phone16x9-overview.jpg)
* [Phone 20:9](phone20x9-overview.jpg)
* [Notched phone](notch-overview.jpg)
* [Tablet 4:3](tablet-overview.jpg)

## Aim gallery

The first, middle and last level of each world, as the player first sees it: the camera's aim framing, the cannon,
the dotted aim arc of the recorded solution and its impact marker, the goals and the level's hint.

![Aim gallery](aim-gallery-phone16x9.jpg)
