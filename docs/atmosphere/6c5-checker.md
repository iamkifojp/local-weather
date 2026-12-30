# 6C-5 · World value checker

## First offline comparison · 30 December 2026

The [owner's constraints](../../IMPLEMENTATION_PLAN.md#world-value-checker) keep everyday winds frozen. Compare seasonal fields on a private storm input, using the accepted ERA5 Earth as the reference. Start with the installed Real Earth preset and follow with the two full-size base exports, excluding Earth-like and warm variants. Read supplied temperature and terrain as-is. Use the [existing reader](../../tools/atmosphere/readers/real_earth.py) convention for missing water amplitudes. No generated world contributes to the reference.

### Trial registered before scoring

- Measure the mean tropical ocean temperature, seasonal span and cooling away from the equator. Fit annual temperature on squared latitude over ocean tiles within 25°, with latitude scaled by 20°. This gives the fitted drop from 0 to 20° without a corner at the equator. Report elevation, rain availability and land share without altering them.
- As a first sensitivity check, leave the mean and fitted drop alone within 1 °C of the ERA5 reference and allow twice the reference seasonal span. These are trial tolerances. Beyond each boundary, ease the excess x to x / (1 + x / w), with w equal to the tolerance. This preserves order and slope at the boundary. Use one offset and curvature change across the ocean, centred to preserve the chosen tropical mean. Scale the seasonal span proportionally. Fade the adjustment from 25° to 40° as in the [3C-2 study](3c2-lifecycle.md). Report counts and the largest change between adjacent latitude bands.
- Compare the four seasonal surface, lower and upper wind vectors against ERA5 at the same grid cells within 25°. Use cosine area weights. Report vector error separately from average speed. Look for smaller vector errors on Real Earth across all three layers. Compare typhoon paths over years 0–19 with the current rules and existing birth rate. Use the [3C-2](3c2-lifecycle.md) travel ceiling of 30 m/s, [6C-4b](6c4b-births.md) peak ceiling of 100 m/s, no equator crossings and finite fixes. Report annual counts and the share west of birth after 48 hours. Stop for a decision if the correction worsens a layer or compromises track safety. No retuning of Earth.

## Results and decision

**Stop before adopting this adjustment.** The trial improved lower and upper wind agreement but increased surface vector error by 5%. It also reduced births on all three worlds. On Real Earth the gap from ERA5 grew from 18.3 to 37.8 storms a year. No game code uses the trial.

**Recommendation for owner approval.** Keep the original sea temperatures for birth and intensity calculations. Evaluate easing only the broad steering winds against the same unmodified controls. That separates the track question from the cost of suppressing summer sea warmth. The outcome is unknown. Raising the birth rate immediately would mask that cost and would not address the surface wind error. Keep Earth and the everyday wind model frozen.

### Input and extent of adjustment

Each input has 590,492 tiles. The base Planetsmith exports are the unsuffixed 11-dev and parity-beta worlds from the saved 11g survey. They are the two available default examples. The Earth-like and warm variants were excluded. The installed Real Earth files lack seasonal amplitudes for 409,375 ocean and lake tiles. The existing reader supplies a half-range of 3 + 19 × |latitude| / 90 °C there. This explains why the comparison includes assumptions about seasonality even with the original preset.

| Input | Tropical mean °C | Fitted drop °C | Seasonal span °C | Changed tiles | Changed seasonal values | Largest adjacent 0.5° band change in adjustment |
|---|---:|---:|---:|---:|---:|---:|
| ERA5 | 26.67 | 2.51 | 1.38 | 0 | 0 | 0 °C |
| Real Earth | 23.76 → 25.01 | 2.54 | 11.05 → 3.95 | 280,167 | 560,334 | 0.35 °C |
| 11-dev | 26.07 | 6.70 → 4.27 | 11.22 → 3.95 | 152,689 | 305,378 | 0.50 °C |
| parity-beta | 26.64 | 7.45 → 4.30 | 11.15 → 3.95 | 151,315 | 302,630 | 0.57 °C |

The trial changes roughly a quarter of **all** tiles on both generated worlds. That is broad for a checker intended to handle exceptions. Band averages alone cannot establish visual continuity. No map inspection was performed. The exports include elevation and land masks but lack rainfall in mm. Land rainfall averages 738 mm on Real Earth and 837 mm on ERA5. The seasonal wind and storm input does not consume a local rainfall field.

### Seasonal wind vectors

Four dates on the 2.5° grid, within 25° of the equator. Speeds are means of vector magnitudes in m/s. Errors are root mean squared vector differences in m/s. Only the two Earth inputs have matching geography. These comparisons concern the storm input, not local hourly winds.

| Layer | ERA5 speed | Real Earth speed | Real Earth vector error | 11-dev speed | parity-beta speed |
|---|---:|---:|---:|---:|---:|
| Surface | 3.68 | 3.71 → 3.74 | **1.086 → 1.142** | 2.64 → 2.63 | 2.56 → 2.55 |
| Lower | 4.68 | 4.36 → 4.55 | 1.507 → 1.167 | 3.51 → 3.64 | 2.91 → 3.14 |
| Upper | 8.28 | 7.23 → 7.45 | 5.429 → 3.985 | 13.37 → 12.56 | 14.47 → 13.30 |

### Storms

Current rules throughout. Earth uses seed −1401110502, matching 11-dev. The second generated world uses its own seed 553810270. Years 0–19 include only visible track fixes through mergers. Each run had zero crossings and finite fixes. Westward share is among storms still tracked at 48 h.

| Input | Births per year | Annual range | Maximum travel m/s | Peak wind m/s | West at 48 h |
|---|---:|---:|---:|---:|---:|
| ERA5 | 69.4 | 62–80 | 19.96 | 91.39 | 85.7% |
| Real Earth | 51.1 → 31.6 | 43–58 → 26–44 | 17.43 → 16.00 | 70.29 → 57.68 | 94.8 → 90.6% |
| 11-dev | 50.05 → 38.7 | 43–58 → 28–47 | 16.33 → 17.20 | 95.90 → 90.07 | 51.0 → 51.7% |
| parity-beta | 46.25 → 38.35 | 40–51 → 31–45 | 14.31 → 17.38 | 88.26 → 80.50 | 55.5 → 58.9% |

Still open in 6C-5 are the range decision, a wider default-world sample, calm and volatile site comparisons, map continuity, birth rate and annual cap, runtime integration and the player note. No 6C-6 work started.

### Reproduction

Run from the repository root. Input hashes, fitted values, band data, seasonal vectors summary, track summaries and individual paths are under `.local/atmosphere/6c5/`. The executable produces measurements. Evaluate the decision criteria above against the CSVs. Release build clean. Offline only.

```sh
.local/atmosphere/1c/venv/bin/python -B -m tools.atmosphere.check_6c5.inputs
dotnet10=/opt/homebrew/opt/dotnet@10/bin/dotnet
"$dotnet10" build tools/atmosphere/check_6c5 -c Release -p:UseSharedCompilation=false
"$dotnet10" tools/atmosphere/check_6c5/bin/Release/net10.0/Check.dll
```
