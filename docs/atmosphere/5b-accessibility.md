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
| **Enlarging the interface can shrink the HUD.** The 70% size starts when the interface is 800 px tall or less. At 1600 × 1000, a 125% interface is 800 px tall. HUD icons drop from 56 to 49 px at normal scale, just when the player asked for larger ones. (Corrected in 5B-3: the first example was 1600 × 900, where the game refuses 125%) | Calculated from `LiveSkyHud.Size` and the game's `UI.ApplyUIScale` | Decide from the screen height before the player's own scaling: `UI.screenHeight * Prefs.UIScalePreference`. A Steam Deck at 100% still gets 70%. The player's slider still wins |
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
3. Keep the HUD full size when a player enlarges the interface. The catch is that a full-size HUD takes more of the screen: 200 of 1280 px across at 125% in a 1600 × 1000 window.

## 5B-1 results · 30 December 2026 · Claude Code

Claude Code took this stage at the owner's request. No game launch and no change to the mod. Pictures and tables are in `.local/atmosphere/5b/`.

| Check | Result |
|---|---|
| Colour | **Pass, with one weak point.** Every icon, arrow direction and padlock can be told apart by shape in all three simulations and in grey, judged by eye. The red arrows are faint: 1.7 to 1 against the panel, 1.5 with red-weak sight. The green arrow has 3.4. A common guide for symbols is 3 |
| Compass letters | **Pass** at 39 px, and still readable at 34 px |
| Words and icons | **Three mismatches**, below |
| Flashing | **Pass.** A new warning swells and glows about 1.1 times a second and stops after 4 seconds |
| Saved shadow pictures | Shadows read on forest and desert, faintest for cumulus on dark forest soil. None at night. Snowy ground was never filmed with moving shadows, and dusk only as a still. Both stay in 5B-3 |

### Mismatches

Two colony years, 2,880 hours. The rebuilt hours match the ones saved by the game exactly. The season was approximated, which only affects dust, dry lightning and whether rain falls as snow.

| Words | Icon | Hours | Proposal |
|---|---|---|---|
| "A plain grey sky" or "No stars. Cloud covers the sky" | Cloud with gaps (cumulus or stratocumulus). Often only half the sky is covered | 110 | Approved words: "Mostly cloudy, with some blue sky" and "Mostly cloudy, with a few stars". Use them for stratocumulus too, not only cumulus |
| "Clear sky" or "The stars are out" | A cloud | 66 | Use "A few clouds" by day, and the existing "Stars between drifting clouds" at night, whenever the icon shows a cloud |
| Steady or heavy rain or snow | Sun or moon beside the cloud | 61 | Keep the same cloud and leave out the sun or moon. Keep the sun for "Rain with the sun still shining" |

The first plan knew only about the grey night with cumulus, which is 2 of these hours. "A few low clouds" becomes "A few clouds", because the cloud is sometimes higher up. High cloud words above a low cloud icon (22 hours) are left alone, since the tooltip names both clouds.

### Owner decisions before 5B-2 · 30 December 2026

1. **The Sky icon shows the cloud over the colony now, and the rain or snow falling from it.** The first proposal, a grey rain cloud for raining cumulus, was dropped because it shows a cloud that is not there. Clouds still change from hour to hour, storm clouds included.
2. Brighten the red arrows from `124, 60, 60` to `208, 96, 88`, which gives 3.0 or more in every simulation. This replaces Biotech's own red on the arrows only.

Repeat with `python3 tools/icons/check.py .local/atmosphere/5b` and `dotnet run --project tools/atmosphere/parity_4a -c Release -- words .local/atmosphere/4a/profile/LiveWeather`.

## 5B-2 results · 30 December 2026 · Claude Code

| Change | Detail |
|---|---|
| Raining clouds | New `cloud-cumulus-rain` picture: the same puffy clouds without the sun or moon. Used while rain or snow falls or fades, except in a sunshower. Nimbostratus and cumulonimbus already had no sun |
| Red arrows | Brighter on the HUD and the Weather tab. The red "none" slash keeps Biotech's red |
| Words | "Mostly cloudy, with some blue sky" or "with a few stars" for cumulus and stratocumulus, with matching advice below. "A few clouds" whenever a small cloud shows, and "Stars between drifting clouds" at night |
| HUD size | The automatic size now ignores the player's interface scale. By calculation, the panel stays at 100% when the interface is enlarged, and a 1280 x 800 screen stays at 70% |
| Cloud shadows | New checkbox under the new weather, on by default, saved, and restored by both resets. Turning it off removes the moving shadows and a storm's dark edge. Dull light on cloudy days stays |

**Checked:** Release builds of the mod and steps have 0 warnings and 0 errors. `Climate.Tests -- sky-readout` passed with new checks for the words and raining clouds. The same two colony years now have none of the 237 mismatched hours. Exporting the icons before the change reproduced the shipped set exactly, so only the intended pictures changed.

**Not checked:** nothing has run in the game. The HUD size, checkbox and pictures there are for 5B-3. The full test suite was not run.

**For 6B:** translate the changed "A few clouds", the four new headline and advice lines, and the two checkbox lines.

## 5B-3 results · 30 December 2026 · Claude Code

One windowed launch: [accessibility-5b3.feature](../../Mod/Pickle/Features/accessibility-5b3.feature) passed 1/1 with no errors logged (`pickle-rkkim3i9`). Pictures and clips are in `.local/atmosphere/5b/`.

| View | Result |
|---|---|
| Interface at 100%, 125%, 150% | Pass. The panel stays at 100% and its icons grow from 112 to 140 and 168 px on this 2x display. No overlap with the colonist bar or Learning Helper |
| Dusk | Pass. Shadows fade evenly from 55% light and are gone at 30%. No step in the light between pictures |
| Night | Pass. The pictures with shadows on and off are identical |
| Snowy ground | Pass. Shadows are clear and colonists stay easy to see. The snow was laid by the test on a desert colony |
| 3x speed, then paused | Pass. Even movement, and no drift while paused |
| Checkbox | Pass. Off only removes darkening, and on again gives back the identical picture |
| Rain from puffy clouds | Pass. The same clouds with rain and no sun |
| Typhoon in rain | Pass. The Sky icon shows heavy rain beside the typhoon warning |

**Window size:** the game needs an interface at least 768 px tall, so it refuses 125% at 1600 x 900. The scale check used 1920 x 1200, where it allows both sizes. This narrows the old HUD size bug to screens whose enlarged interface is 768 to 800 px tall.

**Seen, not changed:** in the typhoon picture, the bottom of the Learning Helper covers the top of a long alert list. The panel moves the helper down 78 px, so this can happen sooner than without it. Closing the helper or moving the panel clears it.

**Not checked:** the mouse (after the mod is finished), the settings window's new checkbox by eye, snow in a naturally snowy colony, and the full test suite. The dusk clip is sped up.

**Owner review:** dusk and 3x speed clips approved on 30 December 2026. 5B is closed.
