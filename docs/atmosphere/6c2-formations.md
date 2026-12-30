# How often does a town notice an ordinary passage?

30 December 2026 · Codex · 6C-2 investigation. No coefficients selected. Winter cyclones remain a separate 1.2 feature.

**More formations help. Slower travel makes the change last longer at a town.** Stronger pressure differences alone mostly increase the extremes. I would compare a modest formation increase with slower travel in 6C-3 and retain the existing pressure range as the control. Sparse regions still need attention. Avoid using winter cyclones to supply missing everyday variability.

## What the old target measured

[2A](2a-systems-and-fronts.md) pooled intervals between ordinary crossings at 35–60° absolute latitude. [The scoring loop](../../tools/atmosphere/run_2a.py) takes intervals only from sites with two or more crossings. Busy towns supply more intervals. The target was a median of three to five days, with no requirement that any event be severe. The [current passage detector](../../src/Climate/AtmosphereWeather.cs) counts a high or low with a peak local anomaly of at least 2 hPa or a qualifying front crossing. It counts one system once, including a low with both fronts.

The following results use the 320 terrain sites from [6C-2](6c2-wind-diagnosis.md), seed 0, years 0–9. Counts include empty years. The sample deliberately balances five terrain groups and is not a population estimate for towns or a global area average.

| Sample | Sites | Passages per 60-day year | Years with none | Years with 0–2 | At twice the births | At four times the births |
|---|---:|---:|---:|---:|---:|---:|
| All sampled land | 320 | 4.70 | 28.0% | 46.9% | 9.44 | 18.70 |
| 35–60° | 112 | 9.62 | 0% | 2.9% | 19.40 | 38.08 |
| Within 15° of equator | 83 | 0.18 | 83.6% | 100% | 0.37 | 0.75 |

Across ten years, 42.2% of sites averaged at most two passages per year. The pooled midlatitude gap was 99 hours (4.14 days), falling to 48 and 24 hours at twice and four times the formation probability. Even the fourfold increase left 47.7% of tropical site-years without a passage. The belt preference near 47° persists. Tropical convection can still produce weather outside these passages.

## What feels distinct

The 11 calibration cities use seeds 0, 1 and 2, ten years each. I merged overlapping approach-to-clearing intervals and those separated by less than 12 hours. The moderate screen requires either three consecutive hours of local wind ≥5 m/s or ≥5 mm of water equivalent within at most 12 hours during the episode. The stricter screen uses ≥8 m/s or ≥10 mm. These are illustrative screens for coincident weather. They do not establish the cause of each shower or classify a cyclone. A compressed game year also concentrates the annual precipitation budget. Dry temperature changes can be noticeable and are outside these screens.

| City | All passages/year | With a front | Moderate episodes/year | Stricter episodes/year | Years with 0–2 stricter episodes |
|---|---:|---:|---:|---:|---:|
| Buenos Aires | 11.73 | 9.60 | 7.37 | 5.20 | 10% |
| Cape Town | 10.47 | 8.63 | 5.57 | 3.97 | 13% |
| Casey Station | 4.20 | 1.83 | 3.33 | 2.90 | 40% |
| Hamburg | 6.90 | 3.37 | 4.43 | 3.37 | 37% |
| Miami | 3.30 | 3.17 | 1.57 | 1.13 | 87% |
| Mumbai | 1.50 | 1.17 | 1.03 | 0.90 | 97% |
| Numazu | 9.40 | 6.97 | 6.07 | 4.87 | 10% |
| Seattle | 10.20 | 5.50 | 6.33 | 5.17 | 13% |
| Sydney | 10.30 | 8.27 | 5.60 | 3.97 | 33% |
| Tromsø | 1.27 | 0.53 | 0.97 | 0.93 | 97% |
| Ulaanbaatar | 10.73 | 6.57 | 4.50 | 2.17 | 63% |
| Equal city mean | 7.27 | 5.05 | 4.25 | 3.14 | 45% |

Of the 4.25 moderate episodes per year, 2.87 met the wind screen and 3.19 met the precipitation screen, with overlap. [AtmosphereWorld.Year](../../src/Climate/AtmosphereWorld.cs) currently takes the stronger of local and typhoon speed and combines rainfall. Ordinary systems continue under the storm. Future winter cyclone interactions have not been implemented. The study isolates ordinary weather before that combination.

## Frequency, duration and speed

All rows use the same 11 cities. Each change is relative to the unchanged model. Formation factors multiply the chance per cell per slot, retaining the same random draws. Depth scales the core pressure anomalies of both highs and lows, leaving the separate frontal trough unchanged. Longer life multiplies the entire 72–192 h lifetime by 1.5. Slower travel scales steering by two-thirds before the existing cap. No geometry or seasonal wind fields changed.

| Ordinary weather | Passages/yr | Moderate/yr | Hours affected | Typical run h | Mean m/s | Day-to-day change m/s | P99 m/s | Wet hours |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Current | 7.27 | 4.25 | 7.0% | 11.3 | 2.19 | 0.15 | 6.59 | 21.0% |
| 2× births | 14.38 | 7.43 | 13.1% | 11.6 | 2.36 | 0.23 | 8.15 | 22.6% |
| 4× births | 28.78 | 11.54 | 23.9% | 11.7 | 2.70 | 0.61 | 9.94 | 25.6% |
| 1.5× pressure differences | 7.78 | 4.91 | 8.3% | 13.4 | 2.32 | 0.15 | 9.08 | 21.0% |
| 1.5× life | 9.88 | 5.61 | 10.0% | 12.5 | 2.27 | 0.18 | 7.28 | 22.0% |
| Slower travel | 5.05 | 3.28 | 7.0% | 16.8 | 2.19 | 0.15 | 6.67 | 20.9% |
| 2× births and slower travel | 10.17 | 5.85 | 13.3% | 15.8 | 2.37 | 0.22 | 8.31 | 22.3% |
| 2× births and 1.5× pressure differences | 15.33 | 8.48 | 15.5% | 13.4 | 2.61 | 0.26 | 11.44 | 22.6% |
| ERA5 including storms | — | — | — | — | 3.61 | 1.26 | 9.73 | — |

Affected means regional speed changes by ≥1 m/s relative to seasonal wind, either sign. Duration is the median consecutive run, averaged over city/seed pairs. This differs from the [earlier vector threshold](6c2-ordinary-pressure.md) of 0.1 m/s. Speed statistics use local wind. Day-to-day change is the median absolute speed difference 24 hours apart. P99 is the 99th percentile of hourly speed. Both are computed per series and averaged. Wet hours have ≥0.1 mm. Mean annual water stayed at 1,105.1 mm in every case because yearly budgets are fixed. Total water alone hides the increase in wet hours. ERA5 covers 2010–19 and includes all storms. The earlier 2.26 m/s baseline included typhoons and used only seed 0.

The paired slower case gave mean speed 2.37–2.39 m/s and typical runs 15.5–16.2 h across seeds. The paired pressure case raised the upper tail beyond even the all-weather reference while leaving the typical daily change at about one fifth of ERA5. Four times the births produced daily midlatitude crossings and still left the typical day-to-day speed change below half the reference. More events alone cannot explain the full gap in these trials. Consider a wider range of weaker disturbances between substantial passages, and check rain timing and high-wind hours alongside speed.

## Why local pressure alone undercounts storm impacts

Using the owner's date ranges, the saved Open-Meteo ERA5 New York cell (40.75° N, 74° W) gives the following 72-hour UTC totals. The pressure and 4F precipitation timestamps and coordinates agree. These are grid estimates for the dates, not measured city snowfall, central pressures or a verification of the storms' classifications.

| Dates | Local minimum hPa | Total water mm | Estimated snowfall cm |
|---|---:|---:|---:|
| 22–24 January 2016 | 1003.5 | 45.3 | 31.7 |
| 3–5 January 2018 | 990.7 | 22.7 | 16.0 |
| 1–3 March 2018 | 992.1 | 51.1 | 12.2 |

All three windows would be missed by requiring local pressure ≤990 hPa. The earlier 189 minima are a count of qualifying pressure windows only. The resulting rain, snow and wind shares cannot be extrapolated to all winter cyclones. For that separate feature, follow the storm centre through time, then score wind and precipitation over the affected area even when the centre stays offshore. The saved decade ends in 2019.

## Reproduce offline

Use the [6C-2 inputs](6c2-wind-diagnosis.md#reproduction). [Preparation](../../tools/atmosphere/formation_6c2/prepare.py) makes an isolated source copy and expands the search horizon to 288 hours in every case to cover the longest lifetime. [Replay](../../tools/atmosphere/formation_6c2/Program.cs) writes hourly records and crossing lists. [Summary](../../tools/atmosphere/formation_6c2/summarize.py) compares the seed-0 control regional speeds with all 158,400 original hours to absolute tolerance 1e-10 m/s. That check passed. No held-out model scoring, game launch or runtime edits.

```sh
python3 tools/atmosphere/formation_6c2/prepare.py
(cd .local/atmosphere/6c2/formation && /opt/homebrew/opt/dotnet@10/bin/dotnet run -c Release > births.txt && /opt/homebrew/opt/dotnet@10/bin/dotnet run -c Release -- combined > combined-births.txt)
.local/atmosphere/1c/venv/bin/python -B tools/atmosphere/formation_6c2/summarize.py > .local/atmosphere/6c2/formation/report.txt
```
