# 6C-3 · Ordinary wind recalibration

30 December 2026 · Claude Code. Follows the [release plan](6-release-plan.md#6c-3--recalibration). The 1.2 freeze from 6C-2 is the control.

## Limits registered before tuning

Committed before any candidate was run. The day-to-day limit and Casey Station's separate treatment were approved by the owner. The rest are the [6C-2 proposals](6c2-wind-diagnosis.md#proposed-targets-before-tuning--30-december-2026), unchanged, with their open details fixed here.

| Measure | Limit |
|---|---|
| Hourly mean speed | Mean absolute city error ≤0.6 m/s and absolute set bias ≤0.3 m/s |
| Strong wind | Mean absolute error ≤8 percentage points for hours ≥5 m/s and ≤1.5 m/s for the 95th percentile |
| Calm share | Mean absolute error ≤10 percentage points for hours below 3 m/s |
| Persistence | Median absolute error in median calm and strong spells ≤3 h each, where both records have ≥30 spells. A missing strong record where ERA5 has ≥30 is a failure |
| Day-to-day change | Mean of the cities' median absolute 24 h changes ≥0.6 m/s |
| Direction | Median bearing error ≤35° over city seasons where the ERA5 resultant is ≥1 m/s. A model resultant below 0.5 m/s counts as 180° |
| Terrain | Mean speed within 0.5 m/s of ERA5 in each of five groups, mountain and hill edges first |
| Global pattern | Each season ≤45° and no more than 2° worse than the control |

**Fixed details**

- **Speed** is the final speed at the colony, with terrain, breezes and typhoons. Ordinary weather alone is reported beside it.
- **Cities** are the ten calibration cities, weighted equally. Casey Station is always reported separately.
- **Sample** is seeds 0, 1 and 2, ten 60-day years each. Each city measure is averaged over the seeds before the error is taken. Spells are counted per seed.
- **Terrain** uses the 320 sites of 6C-2, seed 0, years 0–2.
- **Check cities** stay sealed. Scripts drop them before reading any series. They are scored once, after one candidate is locked and committed, under the same limits.
- **Choice.** Take the smallest change that meets the limits. If two targeted corrections fail to close a gap, stop and show it.
- **No city or region multipliers.** Rain, typhoon steering and the 250 hPa seasonal winds stay fixed. Report wet hours and dry spells.

## Result · accepted by the owner, 30 December 2026

The owner accepted these winds as the new freeze, with the misses below. They are closed, not open work.

**Wind now changes from day to day, but three calibration limits are still missed.** Across the ten cities the typical daily change rises from 0.15 to 1.37 m/s (target 0.6, ERA5 1.14) and the average over all ten matches ERA5, with a typical error of 0.53 m/s at each city. Calm share, strong-hour share and direction miss. The seven check cities, scored once after the candidate was locked in `707331b`, improve in the same way and also miss some limits.

| Measure | Limit | Before | Now | Check cities before | Check cities now |
|---|---|---:|---:|---:|---:|
| Mean speed bias, m/s | ±0.3 | −1.14 | −0.03 | −0.54 | 0.26 |
| Mean speed error, m/s | 0.6 | 1.14 | 0.53 | 0.96 | **0.66** |
| Calm share error, points | 10 | 27.4 | **12.5** | 23.2 | **14.0** |
| Hours ≥5 m/s error, points | 8 | 15.6 | **9.0** | 9.5 | **8.1** |
| P95 error, m/s | 1.5 | 2.45 | 1.09 | 1.73 | 1.42 |
| Calm spell error, h | 3 | 19.3 | 1.8 | 27.4 | **3.5** |
| Strong spell error, h | 3 | 1.3, 2 cities missing | 1.8 | 5.3, 3 cities missing | **3.3, 3 cities missing** |
| Day-to-day change, m/s | ≥0.6 | 0.15 | 1.37 | 0.17 | 0.98 |
| Direction error, ° | 35 | 40.8 | **39.3** | 27.2 | 25.1 |

Bold means a miss. The missing cities on calibration `Before` are Miami and Tromsø; on check they are Anchorage, Singapore and Antofagasta, which have fewer than 30 strong spells in ten short model years.

| Terrain, m/s against ERA5 | Before | Now |
|---|---:|---:|
| Mountain edge | +0.11 | +0.16 |
| Mountainous | +0.48 | +0.35 |
| Hill edge | −1.21 | −0.39 |
| Open | −1.61 | −0.48 |
| Coast | −1.26 | −0.28 |

All five groups pass the 0.5 limit. The seasonal global maps are unchanged and still pass, because the base winds were not touched and the background averages out to nothing. **Casey Station**, reported separately, goes from 2.07 to 3.60 m/s against 5.34, with a P95 of 6.9 against 16.6.

## What changed

1. **Twice as many highs and lows, moving at two-thirds speed.** Ordinary passages rise from 7.6 to 10.6 a year.
2. **A drifting background** at 0.65 strength, in [AtmosphereBackground](../../src/Climate/AtmosphereBackground.cs). It is a sum of plain waves fixed by the world's seed, so any hour can be read first and reloads agree. It reaches the surface and 850 hPa. Its sizes, drift and fading were [fitted to ERA5's correlations](../../tools/atmosphere/fit_6c3.py), and its strength by latitude is [what highs and lows leave over](../../tools/atmosphere/profile_6c3.py). Only the overall strength was chosen from city and terrain scores.
3. **Pressure slopes of 90% at 850 hPa and 60% at 250 hPa,** up from 75% and 35%. Changes now run 1 : 1.48 : 2.12 at 35–60°, against ERA5's 1 : 1.48 : 3.52. The upper level stays low because the background does not reach it.
4. **More shelter on rugged ground.** Rough tiles all around slow the wind from every direction. Small hills barely count.

Rain reads the lower wind without the background, so the background leaves rain alone. Checked exactly: adding it changed no hour of rain. The extra systems and fuller slopes do move rain. Yearly totals are unchanged, wet hours go from 20.7% to 21.8% and the median dry spell from 63 to 57 h.

## The aims for the background

| Aim | ERA5 | Before | Now |
|---|---:|---:|---:|
| Hours within 0.5 m/s of the seasonal wind, cities | 3% | 77% | 2.6% |
| Pattern kept at one place after a day, cities | 0.46 | 0.06 | **0.23** |
| The same at 35–60° | 0.39 | −0.01 | **0.20** |
| Match with places 11° and 17° east, storm belts | 0.38, 0.09 | – | 0.51, 0.13 |
| The same in the tropics | 0.34, 0.15 | – | 0.20, −0.16 |

Quiet hours and reach are close to ERA5, though the tropical pattern ends sooner. **The wind forgets yesterday faster than intended:** the aim was about half after a day. The background alone was fitted to 0.39 at one place in the storm belts, but short-lived systems pass on top of it. The last two rows measure the background alone in the game code.

## What each part does

Ten calibration cities, final wind. Terrain is the bias in m/s.

| Case | Speed bias | Calm error | Strong error | Daily change | Mountainous | Open |
|---|---:|---:|---:|---:|---:|---:|
| Before | −1.14 | 27.4 | 15.6 | 0.15 | +0.48 | −1.61 |
| 2× systems, slower, no background | −0.96 | 23.8 | 13.1 | 0.23 | +0.63 | −1.44 |
| Background, normal systems | −0.15 | 13.0 | 9.3 | 1.30 | +0.29 | −0.59 |
| Background, 2× systems, normal speed | −0.03 | 12.9 | 9.3 | 1.37 | +0.36 | −0.47 |
| **Chosen** | −0.02 | 12.5 | 9.0 | 1.37 | +0.35 | −0.48 |

The background does most of the work. The extra systems bring open flats inside their limit. **Slower travel and the layer slopes do not move any registered limit.** Slower travel is there because the owner chose longer passages. The slopes are there to match ERA5's layers. They change the rain in 3.7% of hours and leave average cloud cover at 0.31, but their effect on cloud drift has not been looked at.

## Why the misses remain

- **Calm and strong shares.** Sydney and Cape Town are too calm. Miami, Tromsø and Hamburg are too windy. One worldwide strength cannot fix both. At 0.55 the strong share passes at 7.9, but open flats fail at −0.69. Two general corrections, the wave shape and the strength by latitude, did not close the gap, so tuning stopped as registered.
- **Direction.** The worst seasons are at Cape Town, Buenos Aires, Mumbai and Ulaanbaatar. The seasonal base winds set them. Removing our sea-current correction, the first suspect in 6C-2, moved the median only from 39.1° to 38.9°. Going further would change the winds that steer typhoons.
- **Darwin** has steady trade winds that were already 1.5 m/s too strong. It weighs on several of the check scores.

## Checks and limits

- The study reproduced the 6C-2 control (158,400 regional and final hours, 320 terrain means) and the saved 2× slower case before any new trial.
- Release build clean. Planet cloud check passed, 260 of 260 sheets and 484 of 484 open skies. Offline `save-6a` passed. Year 40 read backwards hour by hour equals the whole year exactly.
- With the old rules, the Python comparison matches all winds. Its everyday and local parts report 70 and 5 misses, identical with the code from before 6C-3. The tool needed one build fix, unrelated to this work. It now guards the old rules only. The new parts have no Python twin.
- The Pickle test steps and the older 6C-2 tools build. The 6C-2 layer tool still reproduces its saved output.
- A colony year takes about 7 ms to calculate, from about 3 ms.
- **Not tested:** nothing was run in the game. Typhoons, warnings, turbines, snow and whiteouts wait for 6C-4 and 6C-6. Existing 1.2 test colonies will see different weather.
- ERA5's wave shape comes from 2018 alone, on a 5.6° grid.

## Review fixes · 30 December 2026

After the handoff review, three 6C-3 defects were fixed on `main`:

1. **`AtmosphereStorms` now accepts `WindRules? rules = null`** (and `AtmosphereWorld` forwards `rules`). Live runs continue to use `WindRules.Current` (so typhoons interact with the new 2× slower passing lows; `1350/1354` Earth storms match 3C-6 — 6C-4 scores that delta first). Offline parity passes `WindRules.Frozen`.
2. **Remaining `WindRules.Frozen` sites added in `parity_4a`** (`Corrected`, `Typhoons`, `Generated`, `Memory`, `Game`, `Words`).
3. **`study_6c3` caches typhoons by `(Births, Travel)`** and passes each arm's `rules` into `AtmosphereStorms`, instead of sharing one `typhoons-{split}.bin` file across arms.
4. **`score_6c3.py` preserves `final` (`column = 3`) `missing` and `m`** instead of letting `ordinary` (`column = 2`) overwrite them. That corrected `Before` final strong-spell missing cities from 3 to 2 (`Miami`, `Tromsø`), the footer P99/max, and Casey Station's `Before` baseline (`2.05` → `2.07`).

Verification (Release, 0 warnings/errors, no game launch): `LocalWeather.Climate.Tests` `13,820 passed, 0 failed`; `Parity.dll storms` `all matched`; `Parity.dll wind-preview` passed; `Parity.dll game` matched `colony 34166` `1440/1440` (`colony 72375` `1404/1440`, matching the pre-existing 36-hour `all else as without` difference); `Study.dll` regenerated calibration and check arms (`0.0e+000` backwards-read diff); `score_6c3 verify` passed. Regenerated table shifts were tiny (`locked` bias `−0.02 → −0.03`, mean `0.54 → 0.53`, P95 `1.10 → 1.09`; `control` check P95 `1.72 → 1.73`).

## Reproduction

```sh
D=/opt/homebrew/opt/dotnet@10/bin/dotnet; P=.local/atmosphere/1c/venv/bin/python
"$D" build tools/atmosphere/study_6c3 -c Release
"$D" tools/atmosphere/study_6c3/bin/Release/net10.0/Study.dll .local/atmosphere/6c3 calibration layers control:1,1,.75,.35,0,0 slow2:2,.6666666666666666,.75,.35,0,0 locked:2,.6666666666666666,.9,.6,.65,1.5
"$P" -B -m tools.atmosphere.score_6c3 verify
"$P" -B -m tools.atmosphere.score_6c3 calibration control locked full
"$D" tools/atmosphere/study_6c3/bin/Release/net10.0/Study.dll .local/atmosphere/6c3 calibration check
"$P" -B -m tools.atmosphere.shape_6c3
"$P" -B -m tools.atmosphere.fit_6c3
"$P" -B -m tools.atmosphere.profile_6c3
```

The numbers after each name are births, travel, slope at 850 and 250 hPa, background and shelter. The one-time score used `check` in place of `calibration layers`. The call ending in `calibration check` tests repeatability and cost.
