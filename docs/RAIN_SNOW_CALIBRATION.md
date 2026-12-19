# Rain and snow calibration · 19 December 2026

**Resolved with fresh seeds.** Keep the current ordinary snow estimate. The [larger replay](#fresh-winter-replay) put both forecasts within 0.70 percentage points of observed Jugust snow. Use that result for the two storms-off winter cells. The table below preserves the original short replay for comparison.

**Original observation.** In Jugust with regional storms off, the model understated snow at both cold sites in every five-year block. At 4a the forecast was 27.49% against 41.53% observed. At 4b it was 19.48% against 30.69%. These two errors are larger than any other component error in the sample.

Rain in the 12 quadrums hidden by the current rain rule had a mean absolute error of 0.41 percentage points and a maximum of 1.85. For the 12 shown, those figures were 1.87 and 4.31. This supports showing more rain estimates at these sites. Rain eligibility alone cannot decide snow reliability. At 4a in Jugust the observed snow share was lower with storms on, even though the two forecasts suggest an increase. The chart should use the matched ordinary baseline for caps. Toggling the setting changes the forecast horizon too.

## Absolute error in percentage points

Each cell gives the mean and largest absolute difference across the 12 site and quadrum pairs. Combined error uses the sum of the shares before taking the absolute difference.

| Regional storms | Rain | Snow | Combined |
|---|---:|---:|---:|
| Off | 1.15 / 3.11 | 2.91 / 14.04 | 3.45 / 14.04 |
| On | 1.13 / 4.31 | 1.57 / 4.68 | 2.62 / 4.54 |

## Measurements

Shares are percentages of local time, rounded only for display. A displayed 0.00 can include a trace. The last two columns give raw counts in three successive blocks of 18,000 observations each. The visibility column refers to the existing liquid rain rule.

| Site | Storms | Quadrum | Rain shown | Rain forecast | Rain observed | Snow forecast | Snow observed | Rain counts | Snow counts |
|---|---|---|---|---:|---:|---:|---:|---|---|
| 3 | Off | Aprimay | Yes | 11.92 | 15.02 | 1.23 | 1.64 | 2883 / 2380 / 2850 | 155 / 449 / 281 |
| 3 | Off | Jugust | Yes | 3.97 | 4.68 | 4.78 | 2.95 | 75 / 1499 / 952 | 527 / 898 / 167 |
| 3 | Off | Septober | Yes | 15.41 | 16.35 | 0.08 | 0.00 | 2373 / 3854 / 2602 | 0 / 0 / 0 |
| 3 | Off | Decembary | Yes | 16.37 | 17.17 | 0.00 | 0.00 | 2707 / 3196 / 3368 | 0 / 0 / 0 |
| 3 | On | Aprimay | Yes | 32.11 | 34.51 | 2.36 | 3.25 | 6357 / 6521 / 5757 | 435 / 729 / 592 |
| 3 | On | Jugust | Yes | 8.06 | 10.97 | 9.38 | 9.61 | 2174 / 2265 / 1484 | 1950 / 1955 / 1283 |
| 3 | On | Septober | Yes | 26.33 | 26.44 | 0.13 | 0.39 | 4386 / 4754 / 5139 | 0 / 95 / 114 |
| 3 | On | Decembary | Yes | 24.03 | 19.72 | 0.00 | 0.00 | 2807 / 4304 / 3539 | 0 / 0 / 0 |
| 4a | Off | Aprimay | No | 1.28 | 0.64 | 17.30 | 21.58 | 0 / 137 / 206 | 3211 / 2988 / 5454 |
| 4a | Off | Jugust | No | 0.00 | 0.00 | 27.49 | 41.53 | 0 / 0 / 0 | 6687 / 8881 / 6859 |
| 4a | Off | Septober | No | 5.88 | 4.03 | 10.83 | 13.45 | 640 / 934 / 603 | 1778 / 2823 / 2662 |
| 4a | Off | Decembary | Yes | 15.98 | 13.66 | 0.21 | 0.14 | 3355 / 1827 / 2195 | 78 / 0 / 0 |
| 4a | On | Aprimay | No | 6.34 | 6.69 | 26.34 | 26.53 | 909 / 1424 / 1281 | 2622 / 6644 / 5060 |
| 4a | On | Jugust | No | 0.00 | 0.00 | 31.90 | 35.17 | 0 / 0 / 0 | 5384 / 6690 / 6916 |
| 4a | On | Septober | No | 8.55 | 8.98 | 12.93 | 15.37 | 2421 / 1017 / 1409 | 3032 / 3421 / 1846 |
| 4a | On | Decembary | Yes | 20.46 | 18.59 | 0.64 | 0.95 | 1947 / 4022 / 4067 | 405 / 61 / 46 |
| 4b | Off | Aprimay | No | 0.25 | 0.30 | 15.66 | 15.63 | 0 / 160 / 0 | 2061 / 2991 / 3388 |
| 4b | Off | Jugust | No | 0.00 | 0.00 | 19.48 | 30.69 | 0 / 0 / 0 | 3696 / 6614 / 6264 |
| 4b | Off | Septober | No | 1.08 | 1.79 | 10.51 | 10.37 | 0 / 814 / 153 | 1454 / 2209 / 1935 |
| 4b | Off | Decembary | Yes | 4.60 | 1.92 | 0.76 | 0.93 | 483 / 308 / 246 | 0 / 157 / 347 |
| 4b | On | Aprimay | No | 0.28 | 0.13 | 25.82 | 30.50 | 72 / 0 / 0 | 4406 / 6163 / 5901 |
| 4b | On | Jugust | No | 0.00 | 0.00 | 34.17 | 37.97 | 0 / 0 / 0 | 5809 / 7089 / 7606 |
| 4b | On | Septober | No | 1.22 | 1.94 | 18.74 | 21.43 | 0 / 911 / 139 | 3122 / 4155 / 4297 |
| 4b | On | Decembary | Yes | 5.43 | 5.18 | 0.88 | 0.86 | 739 / 1747 / 309 | 0 / 225 / 242 |

## Method and limits

One windowed run on main at `89e9abc`. RimWorld 1.7.5041 rev1065, Harmony, Core and all five expansions in release order, Planetsmith, Planetsmith Addon Settlements, RimLogging, Pickle and Local Weather. Checkout metadata versions are Planetsmith 2.3.1 and Local Weather 1.0.0. Balanced settings with defaults restored and only Regional Storms toggled. World `local-weather-11-dev`, 50% coverage, seed 5122, 75 × 75 fixture maps.

| Site | Tile | Longitude | Latitude |
|---|---:|---:|---:|
| 3 | 274818 | −26.09146 | −44.67952 |
| 4a | 55673 | −51.17581 | −59.28076 |
| 4b | 232147 | −27.23023 | −58.27237 |

[TileRain](../src/Game/TileRain.cs) uses years 1–5 with storms off and 1–20 with storms on. Compare its raw local shares with the [weather decider replay](../tests/Pickle.Steps/StormScheduleSteps.cs) in years 21–25, 26–30 and 31–35, paired seeds 5122, 5123 and 5124. Each block starts with a lead-in quadrum. The replay advances the clock, temperature cache, weather age and actual patched weather decider each tick. Sample the current weather every 250 ticks. Positive snow rate counts as snow, otherwise positive rain rate counts as rain. This measures weather duration, excluding blends, full colony simulation and incidents.

These are three southern sites on one world. Consecutive samples within weather events are correlated. The comparison does not isolate the cause of the winter discrepancy or establish general error bounds. Before changing the rule, separate the forecast window effect from weather selection and duration at the two cold sites. Do not fit a global snow multiplier to these observations.


## Jugust follow-up · storms off · 19 December 2026

The 15-year replay measures a particular sequence of weather. It uses only three weather seeds, shared between sites. Each Jugust lasts 900,000 ticks. With a mean spell of 88,000 ticks this is roughly ten draws per winter. The 54,000 observations at each site represent about 150 spells. The two sites do not provide independent replications.

| Site | Current estimate | Frozen-weather calculation | Earlier 100-seed Jugust | Short replay |
|---|---:|---:|---:|---:|
| 4a | 27.49% | 27.49% | 28.40% | 41.53% |
| 4b | 19.48% | 19.48% | 20.18% | 30.69% |

**Independent calculation.** For continuously freezing weather with no forced stages, the ordinary choices have equal duration distributions (16,000–160,000 ticks). The game excludes the current weather from the next draw unless it is repeatable. For weight w and total W, the long-run share is proportional to w × W for repeatable weather or w × (W − w) otherwise. This follows because for any distinct pair the resulting probability flow in either direction is proportional to the product of the two weights. Equal mean durations preserve those shares in elapsed time.

Using the saved base weights for Clear, Fog, Overcast, Windy, SnowGentle, SnowHard and Blizzard respectively, 4a has (18, 1, 2, 0, 4, 4, 1) and 4b has (18, 0.47, 2, 2, 2.622, 2.622, 0.6555). Clear and Windy can repeat. Sum the last three shares. This is a frozen reference calculation, excluding seasonal transitions, fog adjustments and finite boundary effects. In the saved 20-year hourly temperature series even the warmest Jugust samples were below the −0.5 °C snow cutoff at both sites. A longer forecast window alone has little basis for raising snow by 11–14 points.

**Seed selection.** The earlier [fixture measurement](../tests/ReleaseChecks/StormFixtureBaseline.cs) uses 100 weather seeds on one temperature year with the earlier Balanced configuration. For seeds 5122–5124, annual snow averaged 17.16% at 4a and 16.25% at 4b. For the other 97 it averaged 13.60% and 11.94%. These are annual comparisons only. The original three seeds also ran snowy in that separate measurement. The 100-seed Jugust results above predate 11i-1 and cannot rule out a current runtime difference.

Sources under `.local/11a/fixtures/` are `meta-all-dlcs.json` (WeatherWeights), `temperature-all-dlcs.json` (outdoor hours 360–719 each year) and `balanced_10g-all-dlcs.json` (QuadrumSnowShare index 1 and PerYearSnowShare). The installed 1.7 WeatherDef defaults, Core and Odyssey weather XML and WeatherDecider determine durations and repeat rules. Keep the short replay as observed data.

## Fresh winter replay

On 19 December 2026 the owner approved a second windowed measurement. Same build, world, profile, Balanced settings, quadrum lead-in and sampling interval as above, restricted to 4a and 4b with regional storms off. Each site used 150 distinct weather seeds. For index i from 0 through 149 the seed was 720000 + tile ID + i and the local year was 21 + (i modulo 15). Each one-year replay therefore contributed one Jugust, with ten weather sequences per temperature year. The sites used disjoint seeds.

| Site | Forecast | Observed snow | Observed minus forecast | Blizzard share of Jugust | Snow samples | Of which blizzard |
|---|---:|---:|---:|---:|---:|---:|
| 4a | 27.494% | 26.799% | −0.695 pp | 2.917% | 144,714 | 15,752 |
| 4b | 19.477% | 19.652% | +0.175 pp | 2.142% | 106,119 | 11,565 |

Each denominator is 540,000 observations. Odyssey blizzards have positive snow and rain rates. [TileRain](../src/Game/TileRain.cs) and the replay count them only as snow. Both sites get ordinary blizzards. With regional storms enabled, [the calendar](../src/Climate/StormSchedule.cs) can additionally replace the final hard snow stage of a supported inland storm at strength ≥ 0.75 with a blizzard. Of these sites only 4b qualifies for that substitution.

The large short-run deficit did not recur. Raising the forecast to match the original three seeds would overstate ordinary winter snow. This resolves the 4a and 4b storms-off concern. It does not recalibrate other seasons or test the scheduled substitution. Local evidence includes the [per-seed counts](../.local/11i/rain-snow/fresh/jugust.csv) and [run log](../.local/11i/rain-snow/fresh/stdout.log).
