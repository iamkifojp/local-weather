# 6B-2 · Typhoon settings

31 December 2026 · Claude Code · **Built as approved: two sliders and a yearly number.**

## Owner review · 31 December 2026

- **No map of tracks.** It would spoil exploration and defeat the purpose of a later weather forecast technology. Show only the quantity.
- **No classic paths in 1.2.**
- **Push to the west** is confusing without a map. Left out, approved by the owner.
- Left: how many and how strong, on the existing Storms page.

## As built · 31 December 2026

- **Storms page, under Typhoons.** The owner named the steps on 31 December 2026 and asked for one between Half and Realistic. A short line under each slider says what the step means, then "About 50 typhoons a year on this planet". That number is a 20-year average of every storm, weaker ones included. It needs a planet, so the main menu shows none.
- In the main menu they set new games, in a game only that save. They stay usable with storm events off, because typhoons still bring wind and rain then.

| How many | Chance of a storm | Storms a year, `11-dev` / `parity-beta` / both with a sea 10 °C warmer |
|---|---|---|
| Half | × 0.33 | 25 / 23 / 48 / 38 |
| Three quarters | × 0.6 | about 37 / 34 / 67 / 56, between trials at 0.58 and 0.62 |
| Realistic, the default | × 1 | 50 / 46 / 88 / 74 |
| Unlimited | × 2, no yearly limit, no easing by the planet check | 67 / 63 / 118 / 101 |

| How strong | Target strength | Median / largest peak on `11-dev`, m/s |
|---|---|---|
| Weak | × 0.7 | 23 / 67 |
| Balanced | × 0.85 | 26 / 82 |
| Realistic, the default | × 1 | 29 / 96 |
| Unlimited | × 1.3, without the easing above 98 m/s | 35 / 125 |

- **The save** keeps every setting with the tick it began (`localWeatherTyphoons`). Without it, typhoons are normal. A change starts at the next whole hour when the window closes, after about 1 s of loading.
- **The past stays exact.** Each stretch of a year comes from that year calculated with only the settings known then, including its own usual typhoon rain. The Weather tab, landing screen and site filters describe the present settings.
- **Yearly limit.** The planet check's limit of 120 storms a year applies to every step except Unlimited. With it, twice the chance on `11-dev` with a sea 10 °C warmer lost 102 storms in 20 years, each after its year was already full.

**Checks.** Release builds clean. `typhoon-settings` passed: normal repeats the same storms, a change in mid-typhoon and a second one leave every earlier hour and older path the same, and a planet loaded from the saved text gives the same three years. `planet-check`, `typhoon-approach`, `site-climate` and `orbital-filter` still pass. Year 10 with three changes took 2.9 s on the very stormy planet. `typhoon-settings-6b2.feature` passed 1/1 in two windowed runs, the second with the named steps (`pickle-au3zv11l`): landing screen, colony, reset, change, save and reload. Screenshots are in `.local/atmosphere/6b2/look-named`.

**Not checked:** in the game, the sliders in the main menu, a change during a typhoon over the colony, and the note on the Your planet page. Unlimited on a planet whose typhoons the check had thinned out was not run anywhere, as none of the four test planets needed it.

The rest of this page is the proposal as reviewed. The mockup is `.local/atmosphere/6b2/mockup.html`. Every slider position shows storms calculated for `11-dev`. The trial ran on a scratch copy of the climate code, kept as `trial.patch` and `Program.cs` beside it.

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
