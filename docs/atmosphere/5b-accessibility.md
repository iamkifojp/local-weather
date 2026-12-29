# 5B · Can every player read the weather?

**Planned by Claude Code and approved by the owner, 30 December 2026**, with the three fixes, one windowed launch and the cloud wording below. Default turn: Antigravity.

## Goal

A player should be able to read the Sky HUD at any interface size, without relying on colour, and never see the picture and the words disagree. Cloud shadows should be clear by day, gone at night, and easy to turn off.

## Entry check · 30 December 2026

- 5A-3 reviewed. Its two code fixes are correct. [Corrections to its record](5a-hud.md#5a-3-record-corrections--30-december-2026--claude-code).
- The outdated typhoon test is fixed and built, not run in the game.
- Real mouse dragging, right-click reset and hovering: deferred by the owner on 30 December 2026 until the mod is finished.
- Status only: 4E deferred to colony play, floods in 5C, world clouds in 5D, Japanese and Chinese text in 6B, planet and wind tuning in 6C. Memory (up to 112.6 MiB) and the single 674 ms tick stay on watch.

## What we already know

| Finding | Evidence | Proposal |
|---|---|---|
| **Enlarging the interface can shrink the HUD.** The 70% size starts when the interface is 800 px tall or less. In a 1600 × 900 window, a 125% interface is 720 px tall. HUD icons drop from 56 to 49 px at normal scale, just when the player asked for larger ones | Calculated from `LiveSkyHud.Size` and the game's `UI.ApplyUIScale` | Decide from the screen height before the player's own scaling: `UI.screenHeight * Prefs.UIScalePreference`. A Steam Deck at 100% still gets 70%. The player's slider still wins |
| **The icon can contradict its tooltip.** "No stars. Cloud covers the sky" appeared beside a moon and a small cloud | `night.png` and its log in `pickle-x6gwdcvj`. The words follow total cloud, the icon follows cloud type | Keep the locked icons. When the cloud is cumulus, use new words (owner's choice): "Mostly cloudy, with some blue sky" by day and "Mostly cloudy, with a few stars" at night |
| **Shadows cannot be turned off** | No setting. 4D suggested a checkbox in 6B | Add it now: "Cloud shadows", on by default. It removes the moving shadows only. Overcast days still look dull |

## Steps

### 5B-1 · Check the pictures without the game

1. **Colour.** Show every HUD icon at 56, 39 and 34 px (100%, 70%, 60%) in normal colour, three simulated kinds of colour blindness, and grey. Pass when each family, warning, arrow direction and padlock can be told apart without colour.
2. **Compass letters.** NW, SW, NE and SE must be readable at 39 px. Report 34 px, the player's smallest choice, without a pass mark.
3. **Words and icons.** For the two saved colony years (`314338`, `72375`), list every pair of headline and cloud icon with its number of hours. Read each pair for contradictions, not only the grey one above.
4. **Flashing.** Confirm from the code that no warning flashes more than three times in a second.
5. **Shadows already filmed.** Review the 4D pictures in `.local/atmosphere/4d/looks/` on forest and desert before filming more.

Locked icons are not redrawn in this step. Any that fail go to the owner with a picture.

### 5B-2 · Small fixes

The three proposals above, and any wording contradictions found in step 3. English only, with new text added to the 6B translation list. The shadow checkbox needs its settings key, default, save and display reset, and must leave 1.1 weather unchanged.

Checks: Release builds and `Climate.Tests -- sky-readout`. Nothing wider.

### 5B-3 · One look in the game

One windowed launch, one new scenario, nothing else rerun.

| View | Pass when |
|---|---|
| Interface at 125% and 150%, set through `Prefs.UIScalePreference` | The interface really is larger (its height in units falls). HUD icons are no smaller on screen than at 100%. The HUD, colonist bar and Learning Helper do not overlap |
| Dusk, camera fixed, light falling from 60% to 30% | Shadows fade smoothly and are gone by 30% |
| Night | No shadows |
| Snowy ground by day | Shadows are visible and colonists stay easy to see |
| 3× speed for 10 seconds, then paused | No jumps, and no drift while paused |
| Checkbox off, then on | Moving shadows go and return. Nothing else changes |
| Typhoon after the rain has settled in | The Sky icon shows rain beside the typhoon warning. 5A-3 took its picture too early |

If the game limits 150% in the test window, record that instead of forcing it. Send the owner raw clips for dusk and 3× speed. Evidence goes to `.local/atmosphere/5b/`.

## Not in 5B

- Whether moving shadows tire the eye over long play, squalls and the orange sandstorm. The owner deferred these with [4E](4e-readability.md). 6F is the final visual review.
- Other visual mods (6D), settings layout and translations (6B), and new icon art.

## Done when

- Every row above is marked pass, fail or unseen, with its picture or log.
- The three fixes are in, or the owner has declined them.
- The owner has seen the clips and any failed icon.

## Owner decisions · 30 December 2026

1. Plan approved, including one windowed launch.
2. Add the cloud shadow checkbox now, not in 6B.
3. Keep the HUD full size when a player enlarges the interface. The catch is that a full-size HUD takes more of the screen: 200 of 1280 px across at 125% in a 1600 × 900 window.
