# 6C-2 · Wind diagnosis and cold cyclones

**30 December 2026 · Owner decision.** Include winter cyclones in 1.2 separately from ordinary wind recalibration. See the [ordinary pressure follow-up](6c2-ordinary-pressure.md). Keep the current freeze as the control. No runtime code or settings changed.

Across 11 cities the model gives **2.26 m/s against 3.61**. It already has slightly stronger seasonal resultant winds at those sites, yet only half the observed variation around them. Even on open flats, where terrain takes away just 0.01 m/s, the shortfall is 1.61 m/s. A universal increase would overshoot the mountain edges and amplify some seasonal winds that point the wrong way.

## Proposed targets before tuning · 30 December 2026

**Updated by the owner:** Casey Station is reported separately and day-to-day change now has a [target](6-release-plan.md#moving-background).

Use the other ten calibration cities equally. Lock one candidate before scoring the seven check cities once in 6C-3. Apply the same limits to each set separately. No city or region multipliers.

| Measure | Proposed limit |
|---|---|
| Hourly mean speed | Mean absolute city error ≤0.6 m/s and absolute set bias ≤0.3 m/s |
| Strong wind | Mean absolute error ≤8 percentage points for hours ≥5 m/s and ≤1.5 m/s for the 95th percentile |
| Calm share | Mean absolute error ≤10 percentage points for hours below 3 m/s |
| Persistence | Median absolute error in typical uninterrupted calm and strong spell lengths ≤3 hours each, where both records have ≥30 spells. Missing strong spells where ERA5 has ≥30 count as a failure. |
| Direction | Median shortest bearing error ≤35° across city seasons with ERA5 resultant ≥1 m/s. Count a model resultant below 0.5 m/s there as 180°. |
| Terrain | Mean speed within 0.5 m/s of matched samples in each of the five groups, report mountain and hill edges first |
| Global pattern | Each season, area-weighted mean angular error ≤45° where ERA5 resultant ≥1 m/s, same missing-direction rule. No increase >2° over the unchanged baseline. Report ocean, land and monsoon reversals separately. |

These are proposed gameplay tolerances. A 0.6 m/s allowance is under a third of the gap between the two speed thresholds. Ten points allows 2.4 hours a day of calm error. A wider tail tolerance accommodates rare storms and short model years. Opposing winds can leave an unstable mean bearing, hence the vector thresholds. Report individual misses even if the set passes.

For the study, take October–March pressure minima at or below 990 hPa, separated by at least 48 hours, deepest first. Also count 980 hPa events. Measure the peak hourly speed within ±12 hours, and compare with all cold-season hours and with non-event windows. These are local low-pressure passages, not tracked cyclone centres.

## What to change in 6C-3

1. **Recover ordinary changes in wind.** [Passing systems](../../src/Climate/AtmosphereSystems.cs) start in 12-hour slots. Their pressure cores end at 10.5–13.5° and [SiteAir](../../src/Climate/AtmosphereWeather.cs) adds their gradients to a smooth interpolation between four seasonal winds. Lows change speed by less than 0.1 m/s for 92.2% of sampled hours. Hamburg's typical calm lasts 76.5 hours against seven. First compare broader, weaker outer gradients or more frequent modest disturbances, holding rain and storm peaks fixed. Measure calm spells and residual variation alongside speed. Changing birth rates also changes rain and fronts, so start with the wind response to existing passages.
2. **Revisit the climate-dependent Phase 1 decisions.** [1O](1o-ocean-currents.md) reconstructs current and upwelling effects on synthetic sea temperatures. [AtmosphereWinds](../../src/Climate/AtmosphereWinds.cs) still applies a mean absolute 1.66–1.69 °C adjustment to observed ocean input that already includes currents. Compare bypassing this correction on observed SST, retaining it for synthetic seas. Re-evaluate the [1R-5b](1r5b-monsoon.md) land heating response and [1T-6d](1t6d-shelter-drag-heating.md) seasonal timing, equatorial transport and ocean shelter against the new pressure contrasts. Both seas reverse in summer and winter, but spring and autumn blow west instead of east. Arabian summer eastward flow is half the reference. Recheck the common surface conversion from [1C](1c-earth-comparison.md) against seasonal vectors only after those choices. Its least-squares fit to seasonal winds cannot supply missing hourly variance.
3. **Keep the other rules fixed initially.** Preserve the pressure-belt framework, terrain geometry, height mixing, upper steering, drag and 4B breezes. The [1T-5](1t5-ice-sheets.md) ice mask and drainage depend on summer temperature. Recheck their regional coverage and strength given Casey's 16.60 m/s observed P95 versus 3.68 modelled. One coastal tile cannot establish a new ice rule. Review shelter after the regional fix, especially at Seattle and Numazu. Carry the existing fictional-world safeguards and typhoon rescore forward. These are candidate explanations and comparisons, with no new coefficients selected.

## Cold-cyclone decision

The five records contain **189** qualifying minima in ten years, **40** at or below 980 hPa. Halifax sees 8.2 per year and Seattle 1.7. Median event peaks exceed the non-event window peaks at all five sites. Yet those windows capture only 2.52–10.47% of October–March hours at or above 5 m/s. Broader storm circulation can matter outside the windows. The records do not identify storm tracks, tropical origins or causation.

The original 4 m/s estimate is too low as a ceiling. The code draws a 10–16 hPa core depth before life-cycle strength, with an extra frontal trough and possible overlapping lows. The largest hourly increase with lows was 17.21 m/s at Buenos Aires. Increases above 4 m/s occur in only 1.49% of calibration hours. Model pressure anomalies are relative to a moving seasonal background. The ERA5 local deficits of about 30–32 hPa are relative to the cold-season median. Do not substitute one directly for the other.

**For the separate winter cyclone feature**, allow roughly four stages. The moving system already has an ID, travel, strength and fronts. The extra work extends beyond making the pressure dip larger.

1. Model an evolving deep subset of existing lows and exclude duplicate events during tropical transition. Check the five observed passage distributions and ordinary wind scores.
2. Integrate gradients, cloud, rain and snow in [AtmosphereWeather](../../src/Climate/AtmosphereWeather.cs). Redistribute within its existing annual amounts. [AtmosphereWorld](../../src/Climate/AtmosphereWorld.cs) already combines typhoon rain separately. Guard against double counting.
3. Extend forecasts, map, HUD, warnings and impact handling. [Wind damage](../../src/Game/TyphoonWindDamage.cs) requires a typhoon passage ID. A cold low needs its own identity and warning rules without enabling typhoon tornadoes or eye effects. Include the postponed front and squall presentation if chosen.
4. Check the affected runtime paths in a windowed encounter, including overlapping systems, save continuity and clearing. This is a scope estimate only.

## Reading the evidence

- All speeds are m/s. Terrain uses 64 random sites per group, seed 602, model years 0–2. Coast can overlap other groups. The standard error describes the sample spread divided by √64 and ignores spatial correlation. ERA5 uses the saved 4B scalar climatology interpolated to each site. The terrain sample and city records cover different years and locations.
- Global comparisons use the four model dates and 4B seasonal mean east/north components at the 2.5° cell centres, weighted by cosine latitude. Land and ocean splits use populated cells with ≥50% land or >50% ocean. Vector magnitudes omit empty polar cells. Arabian Sea and Bay of Bengal columns give signed eastward components over ocean at 8–22° N, 55–72° E and 80–95° E respectively.
- Cities use seed 0, years 0–9, 14,400 game hours each against 87,648 independent ERA5 hours. Seasonal windows centre on days 5, 20, 35 and 50. A dash indicates too few spells or no eligible direction. Undefined bearings contribute zero vector. Residual RMS is the root mean square distance from each season's mean vector. It includes typhoons and changes within a season.
- Component columns are successive speed means. The terrain column calls the existing private terrain method. Breeze includes the game's cloud cover. Final includes the typhoon maximum. Minimum low pressure is the combined low anomaly and maximum gain is the largest hourly speed difference from steady wind with only lows added. For a fixed passing pressure gradient, the drag ratio is √(sin² latitude + 0.13²) / √(sin² latitude + local drag²) from the wind equation. This isolates drag analytically relative to the ocean coefficient. It does not estimate the effect of changing the entire model.
- Cold-season pressure and wind agree in coordinates and UTC timestamps at all five sites. Sapporo uses the 4F snow archive, Halifax the new record and the rest the 6C-1 winds. Only observed New York data enter this study. Event is the mean across 25-hour windows. Peak and control peak are median window maxima. Controls are centred at noon UTC each cold-season day with no overlap with events. P90 is across event peaks. The last column divides strong hours in event windows by all cold-season strong hours.

### Terrain sample

| Group | Regional | Terrain | Final | ERA5 | Bias | SE of paired differences |
|---|---|---|---|---|---|---|
| mountain edge | 2.09 | 1.74 | 1.91 | 1.80 | 0.11 | 0.18 |
| hill edge | 1.73 | 1.59 | 1.69 | 2.90 | -1.21 | 0.16 |
| open | 1.63 | 1.62 | 1.64 | 3.26 | -1.61 | 0.15 |
| coast | 2.26 | 2.13 | 2.33 | 3.59 | -1.26 | 0.22 |
| mountainous | 1.83 | 1.75 | 1.96 | 1.48 | 0.48 | 0.13 |

### Seasonal surface vectors

| Season | Error ° | Land ° | Ocean ° | Model | ERA5 | Mean abs sea adjustment °C | Arabian east | ERA5 east | Bengal east | ERA5 east |
|---|---|---|---|---|---|---|---|---|---|---|
| MAM | 41.53 | 67.99 | 33.84 | 2.80 | 3.31 | 1.66 | -1.02 | 1.38 | -0.52 | 1.17 |
| JJA | 40.25 | 52.21 | 36.66 | 3.42 | 3.72 | 1.69 | 3.99 | 7.92 | 4.71 | 5.25 |
| SON | 41.08 | 58.29 | 35.93 | 2.88 | 3.42 | 1.66 | -1.05 | 0.98 | -0.77 | 0.36 |
| DJF | 39.46 | 50.91 | 34.87 | 3.21 | 3.64 | 1.66 | -4.93 | -2.85 | -5.12 | -2.88 |

### Wind components

| City | Drag ratio | Steady | With lows | With highs too | Terrain | Breeze | Final | ERA5 | Min low hPa | Max low gain |
|---|---|---|---|---|---|---|---|---|---|---|
| Buenos Aires | 0.86 | 2.98 | 3.24 | 3.24 | 3.25 | 3.27 | 3.27 | 4.48 | -22.47 | 17.21 |
| Cape Town | 0.92 | 3.28 | 3.41 | 3.42 | 2.91 | 3.09 | 3.09 | 5.34 | -14.33 | 10.23 |
| Casey Station | 0.93 | 2.63 | 2.77 | 2.76 | 1.97 | 2.05 | 2.05 | 5.34 | -13.59 | 6.47 |
| Hamburg | 0.93 | 2.15 | 2.32 | 2.39 | 2.39 | 2.39 | 2.39 | 3.80 | -15.19 | 7.72 |
| Miami | 0.95 | 1.73 | 1.76 | 1.78 | 1.79 | 1.81 | 2.24 | 2.67 | -10.52 | 11.05 |
| Mumbai | 0.75 | 2.02 | 2.05 | 2.09 | 1.99 | 2.26 | 2.43 | 3.09 | -9.67 | 10.60 |
| Numazu | 0.94 | 1.01 | 1.23 | 1.29 | 0.76 | 1.43 | 1.86 | 2.73 | -15.12 | 12.95 |
| Seattle | 0.87 | 2.16 | 2.36 | 2.46 | 1.61 | 1.63 | 1.63 | 2.39 | -13.29 | 8.33 |
| Sydney | 0.88 | 3.17 | 3.34 | 3.35 | 2.66 | 2.78 | 2.80 | 4.91 | -12.66 | 10.52 |
| Tromsø | 0.97 | 1.39 | 1.44 | 1.44 | 1.30 | 1.72 | 1.72 | 2.29 | -8.43 | 6.13 |
| Ulaanbaatar | 0.82 | 1.09 | 1.36 | 1.44 | 1.28 | 1.37 | 1.37 | 2.68 | -15.05 | 8.60 |
| Mean | 0.89 | 2.15 | 2.30 | 2.33 | 1.99 | 2.16 | 2.26 | 3.61 | -13.66 | 9.98 |

### Model / ERA5

| City | Mean | Calm % | Strong % | P95 | Calm h | Strong h | Seasonal vector | Residual RMS | Median error ° |
|---|---|---|---|---|---|---|---|---|---|
| Buenos Aires | 3.27 / 4.48 | 46.62 / 23.18 | 19.53 / 36.46 | 5.63 / 7.94 | 15.00 / 4.00 | 10.00 / 6.00 | 2.96 / 1.10 | 1.74 / 4.73 | 106.70 |
| Cape Town | 3.09 / 5.34 | 49.55 / 19.77 | 7.85 / 52.17 | 5.16 / 9.70 | 15.00 / 6.00 | 8.00 / 10.00 | 2.84 / 2.33 | 1.68 / 5.24 | 107.08 |
| Casey Station | 2.05 / 5.34 | 78.52 / 39.10 | 1.82 / 35.27 | 3.68 / 16.60 | 20.00 / 7.00 | – / 8.00 | 1.92 / 4.03 | 1.04 / 6.01 | 31.84 |
| Hamburg | 2.39 / 3.80 | 84.52 / 35.74 | 3.64 / 23.38 | 4.33 / 6.97 | 76.50 / 7.00 | 10.00 / 5.00 | 2.09 / 1.34 | 1.54 / 3.94 | 11.95 |
| Miami | 2.24 / 2.67 | 93.82 / 65.30 | 4.00 / 7.61 | 3.14 / 5.41 | 53.00 / 9.00 | – / 4.00 | 1.72 / 1.00 | 2.81 / 2.87 | 32.81 |
| Mumbai | 2.43 / 3.09 | 73.17 / 53.01 | 2.86 / 13.55 | 4.34 / 6.07 | 17.00 / 14.00 | 6.50 / 3.00 | 1.73 / 2.06 | 2.22 / 2.47 | 53.29 |
| Numazu | 1.86 / 2.73 | 90.67 / 64.93 | 4.41 / 9.53 | 4.40 / 5.86 | 37.50 / 13.00 | 5.00 / 5.00 | 0.70 / 0.87 | 3.26 / 3.04 | 39.93 |
| Seattle | 1.63 / 2.39 | 94.52 / 70.91 | 2.36 / 7.78 | 3.20 / 5.54 | 97.50 / 15.00 | 5.50 / 5.00 | 1.43 / 1.03 | 1.34 / 2.66 | 23.95 |
| Sydney | 2.80 / 4.91 | 58.89 / 21.44 | 2.90 / 44.99 | 4.75 / 9.04 | 15.00 / 5.00 | 8.00 / 7.00 | 2.50 / 1.44 | 1.59 / 5.18 | 49.40 |
| Tromsø | 1.72 / 2.29 | 97.17 / 80.39 | 0.30 / 2.79 | 2.88 / 4.39 | 23.00 / 14.00 | – / 3.00 | 1.39 / 0.87 | 1.14 / 2.33 | 47.92 |
| Ulaanbaatar | 1.37 / 2.68 | 92.39 / 69.57 | 2.14 / 9.72 | 3.81 / 5.89 | 91.00 / 13.00 | 6.50 / 5.00 | 0.91 / 0.73 | 1.50 / 2.99 | 124.17 |

Mean absolute errors for mean, calm, strong and P95 are 1.35, 28.77, 17.40, 3.46. Mean speed bias -1.35 m/s. Median direction error 37.3° across 26 city seasons. Median absolute spell errors 13.0 / 1.8 h, 3 strong comparisons unavailable.

Equal-city model / ERA5 averages for seasonal vector magnitude and residual RMS are 1.84 / 1.53 and 1.81 / 3.77 m/s.

Lows change speed by less than 0.1 m/s in 92.2% of hours. They increase speed by at least 1 m/s in 4.1% and by more than 4 m/s in 1.49%.

### Cold-season passages over ten years

| City | ≤990 | ≤980 | Median hPa | Min hPa | Median deficit hPa | Oct–Mar | Event | Peak | Control peak | P90 peak | Strong hours in windows % |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Hamburg | 47 | 12 | 984.20 | 970.60 | 30.80 | 4.10 | 5.56 | 7.52 | 5.24 | 10.68 | 5.45 |
| Halifax | 82 | 21 | 984.75 | 957.80 | 30.35 | 4.42 | 6.87 | 9.73 | 5.89 | 12.66 | 10.47 |
| Sapporo | 25 | 4 | 984.50 | 973.20 | 31.10 | 2.68 | 5.08 | 7.79 | 4.32 | 9.84 | 7.70 |
| Seattle | 17 | 1 | 986.50 | 979.30 | 31.20 | 2.71 | 3.85 | 7.00 | 4.10 | 9.94 | 2.52 |
| New York | 18 | 2 | 986.60 | 965.90 | 31.50 | 3.43 | 6.44 | 9.18 | 4.77 | 12.17 | 4.07 |

## Reproduction

From the repository root with the [saved inputs](6c1-earth-era5.md), 4B hourly grid, 4F snow archive and 2B analogue tables. The sample builder copies the canonical binary and appends terrain sites. The offline Release project compiles the production climate sources, excluding the unrelated game-only tornado threshold helper whose mutable flag is assigned outside the climate assembly.

```sh
.local/atmosphere/1c/venv/bin/python -B -m tools.atmosphere.sample_6c2
/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tools/atmosphere/diagnosis_6c2 -c Release -- .local/atmosphere/6c2
.local/atmosphere/1c/venv/bin/python -B -m tools.atmosphere.report_6c2 > .local/atmosphere/6c2/results.md
```

Release replay completed with 259,200 hourly rows and 320 terrain summaries. The binary contains all 18 cities. The analysis selects only the 11 calibration sites for model scoring. No check-city scoring, tuning, game launch, full suite or Planetsmith simulation.
