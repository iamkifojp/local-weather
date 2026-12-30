# 6B-2 · Typhoon settings

31 December 2026 · Claude Code · **Mockup reviewed by the owner. No game code changed.**

## Owner review · 31 December 2026

- **No map of tracks.** It would spoil exploration and defeat the purpose of a later weather forecast technology. Show only the quantity.
- **No classic paths in 1.2.**
- **Push to the west** is confusing without a map. Recommended to leave out, owner to confirm.
- Left: how many and how strong, on the existing Storms page. The rest of this page is the proposal as reviewed.

The mockup is `.local/atmosphere/6b2/mockup.html`. Every slider position shows storms calculated for `11-dev`. The trial ran on a scratch copy of the climate code, kept as `trial.patch` and `Program.cs` beside it.

## Proposed page

- A new **Typhoons** group with three sliders: how many, how strong, and push to the west. A small map under them shows one year of tracks on the player's own planet and redraws as they move.
- The map sits in the settings window because the window would cover the world map.
- **Each save remembers its typhoon settings** and the day they changed. In a game, "Use in this colony" applies them.

## What each setting does

Averages over 20 years, storms on the whole planet. A typhoon here has winds of at least 33 m/s.

| Setting | `11-dev` storms / typhoons / reach land | `parity-beta` |
|---|---|---|
| Normal | 50 / 20 / 18 | 46 / 21 / 24 |
| Chance of a storm × 0.5 | 33 / 14 / 13 | 30 / 15 / 16 |
| Chance of a storm × 2 | 67 / 26 / 23 | 63 / 28 / 32 |
| Strength × 0.7 | 51 / 12 / 15 | 47 / 12 / 20 |
| Strength × 1.3 | 49 / 27 / 20 | 46 / 27 / 26 |
| 2 m/s less westward push | 49 / 20 / 18 | 48 / 21 / 26 |
| 4 m/s more westward push | 55 / 21 / 27 | 51 / 20 / 30 |
| Classic paths, approximated from 1.1's curve | 65 / 20 / 35 | 60 / 17 / 39 |

- Storms cool the sea for each other, so twice the chance gives about a third more storms. The slider needs words, not numbers.
- Normal repeats the game's storms exactly. One year takes about 0.1 s and twenty about 0.5 s on this Mac.

## Changes reach future storms only

Storms are recalculated on every load, so a changed setting would rewrite the past. The save keeps the old settings, the new ones and the day of the change, and each storm uses the settings from the day it was born. A trial change on day 320 (twice the chance, strength × 1.3) left the paths of all 270 and 247 earlier storms the same on the two planets. A new storm may still end an old one early when they meet, which did not happen here.

**Still to solve when building.** A colony's ordinary rain leaves room for its usual typhoon rain, read from the first 20 years. New settings need their own 20-year average, also used only from the day of the change.

## Owner decisions

1. **Classic paths.** Recommended to leave out. Nearly every storm goes west (98–99% after two days, against 50–55%), and about twice as many reach land. Planets the wind model cannot read already fall back to 1.1.
2. **Wind strength.** Recommended to leave out. The accepted everyday winds also set turbines, whiteouts and dust. Turbine and wind damage settings already exist.
