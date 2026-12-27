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
