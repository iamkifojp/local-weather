# Why ordinary pressure systems have little influence

30 December 2026 · Codex · 6C-2 follow-up. The owner included winter cyclones in 1.2 as a separate feature. This analysis covers ordinary highs and lows only. No 6C-3 tuning or runtime changes.

**The main constraint is how rarely a pressure gradient reaches a site.** Once there, it can produce plenty of wind. Across 158,400 calibration hours the mean increase in regional speed was **0.187 m/s**. The arithmetic behind it is 13.30% of hours with a substantial vector change × 1.407 m/s mean speed gain in those hours, plus a negligible remainder. This measures what the existing systems contribute. It cannot establish that an increase in their frequency would close the full ERA5 gap.

## How the model produces this result

1. [Phase 2A](2a-systems-and-fronts.md#changes-from-pass-1) deliberately spaced out front passages. The desired midlatitude interval was 72–120 hours and duration 12–24 hours. The base birth probability fell from 0.028 to 0.023. Those targets describe game pacing. They did not measure continuous wind coverage.
2. [AtmosphereSystems.Born](../../src/Climate/AtmosphereSystems.cs) tries 90 cells every 12 hours. A cell near 47° belt latitude gets the highest chance, modified by the temperature slope. The nominal 25% cap never binds since the maximum is 3.22%. Seed 0 produced 1,094 births in ten 60-day years, including 662 lows. Mean lifetime was 131.06 hours. Including carry-in, only 9.97 highs and lows were active planet-wide at an average hour.
3. Each circular pressure core ends at 10.5–13.5° from its centre. A 12° spherical cap covers (1 − cos 12°)/2 = 1.09% of the planet. Summing actual active cap areas gives **10.96% worldwide before subtracting overlaps**, excluding frontal extensions. Cities are concentrated nearer the storm belts and have 13.81% coverage including either kind of core.
4. The core's pressure slope is proportional to 12r(1−r)² inside the radius, where r is distance divided by radius. It peaks one-third of the way out, reaches only 6.1% of peak at r = 0.9 and vanishes at the edge. Age also scales it by sin(π × life fraction)^0.6. The inner three-quarters of a radius account for **7.98% of site hours and 86.43% of summed hourly vector magnitudes**. The outside quarter has a median effect of 0.41 m/s compared with 4.48 m/s inside half a radius.
5. [SiteAir.Read](../../src/Climate/AtmosphereWeather.cs) adds slopes from the cores and a narrow cold-front trough. Warm-front lift feeds weather but has no separate pressure gradient. The trough extends effective coverage beyond all cores by just 0.96 percentage points. Elsewhere the regional vector follows the same smooth seasonal interpolation every year. Terrain, breezes and typhoons enter later.

## What the trace rules out

An active hour here means the magnitude of the **difference between regional and seasonal wind vectors** is at least 0.1 m/s. This includes changes of direction. A quiet hour can still be windy. A speed change means the difference between the two magnitudes.

| Possible explanation | Observation |
|---|---|
| Changes hidden by direction | 13.30% of hours meet the vector threshold and 12.04% meet the speed threshold. Even at 0.01 m/s only 14.84% meet the vector threshold. |
| Systems cancelling each other | More than one core covers a site in 1.17% of hours. Summing individual wind magnitudes gives 0.361 m/s versus 0.346 after adding vectors. |
| Too much surface drag | Analytically applying the ocean coefficient 0.13 to the same moving gradients raises active hours from 13.30% to 13.39%. Drag matters for amplitude where a slope exists. |
| Weak wind during passages | Median active vector change is 1.94 m/s. Mean absolute speed change when active is 1.72 m/s. Across all hours the gains contribute +0.208 and losses −0.021 m/s. |
| Runtime skipping systems | Reconstructing from every active centre without the runtime distance or pressure filters reproduces saved regional speeds to within 0.00012 m/s. |
| Terrain alone | Before local terrain, the share below 3 m/s drops from 81.11% to 76.96% with systems. Hours ≥5 m/s rise from 4.99% to 7.43%. Most of the persistence is already present upstream. |

## How this looks at a colony

Each city has 14,400 model hours. Runs are consecutive hours across year boundaries, including partial runs at the record ends. The last two columns compare the median absolute change in speed from the same hour a day earlier. Final speed includes terrain, breezes and typhoons. ERA5 uses the independent 2010–2019 hourly series. The model year is shorter, so these describe persistence in clock hours, not equal fractions of a season.

| City | Active % | Median active h | Median quiet h | Regional gain m/s | Final 24 h change m/s | ERA5 24 h change m/s |
|---|---:|---:|---:|---:|---:|---:|
| Buenos Aires | 14.81 | 14 | 61 | 0.260 | 0.22 | 1.54 |
| Cape Town | 11.46 | 12 | 74 | 0.143 | 0.26 | 1.92 |
| Casey Station | 15.60 | 22.5 | 90.5 | 0.132 | 0.15 | 2.41 |
| Hamburg | 20.23 | 28 | 81.5 | 0.235 | 0.08 | 1.20 |
| Miami | 4.31 | 10 | 149 | 0.049 | 0.08 | 0.74 |
| Mumbai | 3.95 | 17 | 475.5 | 0.073 | 0.19 | 0.56 |
| Numazu | 13.20 | 16 | 68 | 0.280 | 0.14 | 1.08 |
| Seattle | 23.01 | 25 | 58 | 0.303 | 0.15 | 1.11 |
| Sydney | 11.12 | 13 | 69 | 0.182 | 0.20 | 1.70 |
| Tromsø | 7.81 | 38.5 | 401 | 0.056 | 0.07 | 0.66 |
| Ulaanbaatar | 20.82 | 27 | 73.5 | 0.345 | 0.07 | 0.90 |

The mean of the city medians rises from 0.094 m/s for seasonal wind to 0.117 with passing systems and 0.146 at the colony. ERA5 gives 1.257 m/s. The shortfall occurs in all 11 cities. At Hamburg and Seattle the mean absolute 12-hour pressure change from passing systems alone is 0.56 and 0.74 hPa. ERA5 total sea-level pressure changes by 3.15 and 3.09 hPa respectively. That comparison is indicative only. Local pressure change over time differs from a spatial gradient, and the model figures exclude the seasonal background.

## Implications for the next decision

Preserve the pacing of major fronts and precipitation while comparing a broader, weaker pressure influence around existing systems with a separate field of smaller moving disturbances between them. Merely stretching a core at fixed depth weakens its peak gradient in inverse proportion to radius. Doubling its radius would roughly quadruple area but halve peak slope. Raising peak depth alone still gives zero radial influence beyond the edge. Neither option guarantees an accurate mean speed.

Use same-hour day-to-day change and the length of quiet stretches alongside the [proposed speed, direction, terrain and spell measures](6c2-wind-diagnosis.md). Check both the mean and distribution. This single-seed result identifies a structural constraint. It does not tell us which new rule to choose. Winter cyclones stay outside the calibration and need their own precipitation and impact evidence.

## Reproduction

Use the [original 6C-2 replay files](6c2-wind-diagnosis.md#reproduction). Run from repository root. The diagnostic branch uses the same climate source and seed without generating typhoons or replaying the checks. Only calibration IDs are passed to the trace.

```sh
/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tools/atmosphere/diagnosis_6c2 -c Release -- .local/atmosphere/6c2 passages $(awk -F, '$2=="calibration" {print $3}' .local/atmosphere/6c1/cities_summary.csv)
.local/atmosphere/1c/venv/bin/python -B -m tools.atmosphere.passages_6c2 > .local/atmosphere/6c2/passage-summary.txt
```

[Trace](../../tools/atmosphere/diagnosis_6c2/PassageTrace.cs) and [summary](../../tools/atmosphere/passages_6c2.py). In the local passages.csv, radius is the nearest active centre distance in multiples of its own radius. The trace sums radial and trough contributions independently, then combines them per system and across systems. The drag calculation uses the magnitude ratio √(sin² latitude + local drag²) / √(sin² latitude + 0.13²) for the moving component alone. This is an offline diagnostic. No game launch, held-out city scoring or regression suite.
