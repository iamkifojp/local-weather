# Does the surface follow the air above?

30 December 2026 · Claude Code · 6C-2 follow-up at the owner's request. Offline only. No rules or settings changed.

**All three of our layers stay too still.** ERA5's city surface wind is within 0.5 m/s of its seasonal average 3% of the time. Ours is 77% of the time. ERA5's surface moves with 850 hPa almost everywhere. Up to about half of its mid-latitude change goes with the pattern at 250 hPa, and almost none does in the tropics.

## How the model treats the layers

[AtmosphereWinds](../../src/Climate/AtmosphereWinds.cs) builds a separate pressure pattern, drag and wind for the surface, 850 hPa and 250 hPa. The upper layers are never mixed into the surface wind. [Steering](../../src/Climate/AtmosphereSystems.cs) blends 850 and 250 hPa to move highs and lows. Clouds and typhoons also read both. Each layer follows a fixed seasonal map. [SiteAir](../../src/Climate/AtmosphereWeather.cs) disturbs all three with the same passing systems, at 100%, 75% and 35% of the surface pressure slope.

## Results

Averages over the 11 calibration cities, and over 600 evenly spread points within 75° of the equator, land and sea. Each cell gives surface / 850 / 250 hPa.

| Measure | ERA5, cities | Model, cities | ERA5, globe | Model, globe |
|---|---:|---:|---:|---:|
| Mean change in speed after 24 h, m/s | 1.53 / 2.67 / 7.08 | 0.50 / 0.65 / 1.37 | 1.53 / 2.47 / 5.64 | 0.43 / 0.58 / 0.99 |
| Typical (RMS) distance from the seasonal wind, m/s | 3.60 / 6.03 / 16.68 | 1.25 / 1.64 / 3.17 | 3.82 / 5.71 / 13.86 | 1.25 / 1.72 / 2.93 |
| Time within 0.5 m/s of the seasonal wind, % | 3 / 1 / 0.2 | 77 / 71 / 39 | 6 / 2 / 0.3 | 82 / 70 / 52 |

Share of ERA5's surface changes that other layers account for:

| Compared with | Cities | Globe | 0–20° | 35–60° |
|---|---:|---:|---:|---:|
| 850 hPa directly above | 84% | 79% | 65% | 89% |
| 250 hPa directly above | 15% | 12% | 0% | 22% |
| 250 hPa above and around (±15° east–west, ±6° north–south) | 35% | 28% | 5% | 46% |
| Same, dates shuffled (should be zero or less) | −9% | −10% | −11% | −8% |

Ten-day spells of stronger 250 hPa wind barely go with more changeable surface wind (mean correlation 0.17 at the cities, 0.12 globally).

ERA5's surface disturbances keep about half their pattern after a day at the cities (correlation 0.46) and little after two (0.17). Along a latitude they fade by about 17° of longitude. Their typical size runs from 2.1 m/s within 20° of the equator to 5.5 m/s at 35–60°.

## Can the measured ratios be applied?

**Between layers, yes. Between ERA5 and the model, no.** Multiplying every passing change by the gap to ERA5 (3.0, 4.1 and 5.2 times) matches the average and nothing else. City surface wind before terrain, m/s:

| | ERA5 | Now | Multiplied |
|---|---:|---:|---:|
| Mean 24 h change | 1.53 | 0.50 | 1.58 |
| Median 24 h change | 1.22 | 0.12 | 0.13 |
| P99 speed | 9.1 | 6.9 | 18.8 |
| Strongest | 16.0 | 20.2 | 57.3 |

Quiet hours have nothing to multiply, so all the increase lands on passing storms. The balance between layers is steadier. RMS departures relative to the surface:

| | ERA5 | Passing systems | Slopes that would match |
|---|---:|---:|---:|
| Cities | 1 : 1.68 : 4.64 | 1 : 1.33 : 2.47 | 100 / 95 / 66% |
| Globe | 1 : 1.49 : 3.63 | 1 : 1.37 : 2.37 | 100 / 82 / 54% |
| 0–20° | 1 : 1.62 : 3.98 | 1 : 1.67 : 2.46 | 100 / 73 / 57% |
| 35–60° | 1 : 1.48 : 3.52 | 1 : 1.23 : 2.28 | 100 / 90 / 54% |

## What this suggests for 6C-3

The owner added these to the [6C-3 plan](6-release-plan.md#moving-background) on 30 December 2026.

1. Treat the surface and 850 hPa as one moving lower layer. A jet that shifts from day to day could account for part of the mid-latitude change, but not for the tropics or the whole gap.
2. The gap is mainly one of coverage. Four times as many systems changed speed by at least 1 m/s in only [24% of hours](6c2-formations.md#frequency-duration-and-speed). Compare a continuous background of weak, moving pressure disturbances, present everywhere, with the chosen case of twice the systems at two-thirds speed.
3. Keep highs, lows and fronts as the noticeable events. Hold rain fixed at first.
4. Check mountain shelter in the same step. A background would raise wind everywhere, and mountainous tiles are already [0.48 m/s too windy](6c2-wind-diagnosis.md#terrain-sample) against a proposed limit of 0.5.

## Limits

One year, 2018, every six hours on a 5.6° grid. This smooths ERA5, so its real changes are larger than shown. It says nothing about mountain edges. The shares use linear regression tested on ten-day blocks left out of the fit. They show association, not cause, and a wider or nonlinear link to the jet could be stronger. Model winds are before terrain, breezes and typhoons, seed 0, ten 60-day years. ERA5 includes the daily cycle and the model side excludes it. Using daily means instead, the cities rest at the seasonal wind 4% of the time in ERA5 and 74% in the model. Seasons are removed from both with annual and half-yearly waves. Only calibration cities were scored individually. Global points use broad averages.

## Source and reproduction

ERA5 via [WeatherBench 2](https://storage.googleapis.com/weatherbench2/datasets/era5/1959-2023_01_10-6h-64x32_equiangular_conservative.zarr), Copernicus Climate Change Service. The owner approved the download on 30 December 2026. 60 wind files, chunks 862–876 of `u_component_of_wind`, `v_component_of_wind` and both 10 m components, 298 MB, plus coordinates, in `.local/atmosphere/6c2/layers/era5` (`jobs.txt` lists each one). Chunk 862 starts on 1 January 2018. Dates agree with the separate hourly city records: correlation peaks at zero shift at ten cities, with Numazu level at 0 and −6 h.

```sh
.local/atmosphere/1c/venv/bin/python -B -m tools.atmosphere.layers_6c2 points
/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tools/atmosphere/layers_6c2 -c Release -- .local/atmosphere/6c2/sample.bin .local/atmosphere/6c2/layers/points.txt .local/atmosphere/6c2/layers/model.bin 10
.local/atmosphere/1c/venv/bin/python -B -m tools.atmosphere.layers_6c2 > .local/atmosphere/6c2/layers/results.txt
.local/atmosphere/1c/venv/bin/python -B -m tools.atmosphere.layers_6c2 ratios > .local/atmosphere/6c2/layers/ratios.txt
```
