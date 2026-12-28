# 3E · Calibrate typhoons on Earth

**Owner decision · 28 December 2026.** Calibrate every typhoon rule with Earth typhoons as the benchmark. Then test the finished model on a default Planetsmith world. Use the value checker last, to adjust that outcome. This replaces easing world values now, and Earth scores are no longer "information only" for typhoons.

One thing is tuned at a time.

| Step | Tune | Hold fixed |
|---|---|---|
| 1 | Storm strength, on observed tracks with real conditions | Path, birth |
| 2 | Steering, on observed births with real winds | Strength |
| 3 | Our Earth model's own sea temperature and winds in the tropics | Storm rules |
| 4 | Birth places, birth rate, cancelled crowded births | Everything above |

**Benchmark.** 2,779 IBTrACS storms, 1990–2019, to the last fix of 20 kt or more. "Past 30°" for observed storms is 31% overall, 57% in the N Atlantic, 38% in the NW Pacific and 5% in the NE Pacific. The target is this pattern by ocean, not a majority everywhere.

## Why real conditions

Median conditions at the observed storm positions over sea:

| Latitude | Sea, °C: our Earth model / ERA5 | Shear, m/s: our Earth model / ERA5 |
|---|---:|---:|
| 5–10° | 24.1 / 28.7 | 7.1 / 4.9 |
| 10–15° | 26.0 / 28.6 | 8.1 / 4.5 |
| 15–20° | 25.8 / 28.3 | 10.6 / 6.1 |
| 20–25° | 26.4 / 27.9 | 13.1 / 7.8 |
| 25–30° | 27.1 / 27.6 | 16.8 / 7.6 |
| 30–35° | 27.4 / 26.3 | 18.6 / 8.1 |

Our Earth model is too cold where typhoons are born and too windy aloft. Rules fitted to it would hide those errors, so step 1 uses the ERA5 monthly climate already saved for 1C and 1D. Moisture stays modelled, rescaled for the real sea temperature.

## Step 1 · Strength, registered before the held-back years

Nine global numbers are fitted on even years (1,402 storms). Odd years are scored once. The search and its even-year results were seen first, and the choice was made on them.

`warm 20.76, cool 22.19, width 13.12, grow 114.7, cold .0019, tear .0194, settle .0127, top 125.8, spread 3.839`

- `top` is the wind supported at 32 °C, `warm` at 26 °C, reaching zero at `cool`. `grow` is hours to close most of the gap. `settle` is loss of wind above what the sea supports. `spread` widens the difference between storms. The others keep their 3C-2 meaning.

**Marks on odd years, real conditions, observed tracks:** past 30° within 5 points overall and 10 points in each ocean with 50 or more storms; alive at 48, 120 and 240 h within 5 points; median and 90th percentile peak wind within 15%; mean error in 24 h wind change at most 2.5 m/s and below the 3C-2 rules; the land cutoffs still hold. A miss stops step 1 for the owner.

**Known limits.** Observed tracks stop when the real storm ends, so past 30° and survival can only fall short here. Storms that stay too strong show up in the end wind instead, which was 23 against 15 m/s on even years. Monthly climate has no daily weather, which ends some real storms.

**Then, for information,** the chosen rules run on free-moving storms from all observed births, with both our Earth model and ERA5 conditions. This shows what steps 2 and 3 must fix.

```sh
export PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages
python3 -B -m tools.atmosphere.bench_3e
python3 -B -m tools.atmosphere.calibrate_3e fit
python3 -B -m tools.atmosphere.calibrate_3e test
python3 -B -m tools.atmosphere.run_3e
```

## Step 1 results · 28 December 2026

**All 15 marks pass on the held-back years.** Registered at `1f93a59`. One unit test failed at that commit because it applied the 60 m/s land cutoff to a 75 m/s storm. The test was corrected before scoring and no rule changed. [Marks](3e/strength-marks.csv), [maps](3e/earth.png).

| Odd years, observed tracks, real conditions | Observed | 3C-2 rules | New rules |
|---|---:|---:|---:|
| Alive past 30° | 30.1% | 29.1% | 28.0% |
| Alive at 120 h | 63.9% | 61.4% | 60.4% |
| Median peak wind, m/s | 33.4 | 36.6 | 32.8 |
| Strongest tenth, m/s | 64.3 | 47.3 | 64.3 |
| Mean error in 24 h wind change, m/s | | 3.3 | 1.8 |

Past 30° was already right with the 3C-2 rules. What the fit improved is how strong storms get and how fast they change.

### Free-moving storms, all years, for information

These choose their own paths from the observed births, with trails. [Rows](3e/free.csv).

| | Observed | Real conditions | Our Earth model |
|---|---:|---:|---:|
| Alive past 30°, all | 30.5% | 31.2% | 28.7% |
| NW Pacific | 38% | 37% | 36% |
| N Atlantic | 57% | 74% | 60% |
| NE Pacific | 4% | 5% | 6% |
| SW Indian | 30% | 36% | 18% |
| SW Pacific | 28% | 8% | 17% |
| Australia | 8% | 0% | 3% |
| Median peak wind, m/s | 33 | 31 | **17** |
| Strongest tenth, m/s | 64 | 61 | **33** |
| Median life, h | 150 | 192 | 162 |
| Reach the 336 h limit | 5% | 19% | 25% |
| Make landfall | 38% | 47% | 38% |
| Cross the equator | 0 | 2 | 23 |

- **With real conditions the storms behave much like real ones.** Zonal speed is within about 0.6 m/s of observed at every latitude band. Poleward speed is 0.7 m/s too slow past 20°.
- **Our Earth model is now the largest error.** Its cold tropical sea and strong shear halve typhoon strength. It also causes most equator crossings: 23, against 2 with real conditions.
- **Still wrong:** the SW Pacific and Australia fall well short, storms live too long, and N Atlantic reach is too high. Real storms past 30° also travel further poleward than ours.
- **Weak storms still grow too fast,** 7.6 against 3.6 m/s a day at 8–20°, and storms end too strong, 23 against 15 m/s. Monthly climate has no daily weather to stop them.

### Recommendation

Accept the new strength rules. Do step 3 before step 2, because our Earth model's tropics cause a larger error than steering. That means correcting its tropical sea temperature and shear, which would reopen frozen parts for typhoons only and needs the owner's approval. Generated worlds use the same climate code, so they may share these errors. That has not been tested.

## Steps 1b and 3 · Registered 28 December 2026

**Owner decision.** Step 1 is accepted. Correct the tropical sea and wind shear against real data for typhoons, then report how much the wind model changes. The owner also saw that our storms stop near 45° while a few real ones pass 60°. The mod's Earth data matters less, since every planet will later pass through a value checker.

**What was found first.**

- The mod's Earth gives open sea at 25–40° a median of about 9 °C in winter and 28 °C in summer. Its tropical sea is 22.7 °C against 27.1 °C real.
- **Two faults are ours.** The ocean layer cools the whole tropical belt by about 1.4 °C, where it should only move heat along it. With real temperatures the unchanged wind model has *more* shear at low-latitude storm positions, 11.4 m/s against 4.4 real (7.6 with the mod's temperatures). The mod's cold tropics had hidden this.
- **The 45° cutoff is ours.** Past 40° our storms lose 14 m/s a day against 4 observed. The change into a mid-latitude storm almost never starts.

**Changes, for typhoons only.** Everyday sea temperature and wind stay as frozen.

| Change | Rule | Fitted on |
|---|---|---|
| Real temperatures | ERA5 sea and air replace the mod's Earth input | none |
| Level sea | Remove the belt average from the ocean layer | none |
| Upper wind | Over sea from 25 to 29.5 °C, push the 250 hPa wind west by up to 5 m/s and remove up to 15% of shear | Northern ocean cells |
| Mid-latitude change | `turn 3` per day over cool sea poleward of 25°, keeping up to `north 30` m/s | Even years |

The nine accepted strength numbers do not change. Southern cells were seen while choosing the upper wind form, so they are only a partial check: their error falls slightly.

**Marks on odd years, observed tracks:** past 40, 45 and 50° within 2 points; 24 h wind change at 40–60° within 3 m/s in each class with 30 or more cases; past 30°, survival and peaks keep their step 1 limits; land cutoffs hold. Free-moving storms are reported with each change added in turn. A miss stops for the owner.

```sh
python3 -B -m tools.atmosphere.winds_3e
python3 -B -m tools.atmosphere.calibrate_3e north
python3 -B -m tools.atmosphere.run_3e second
```
