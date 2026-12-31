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

## Wind and climate comparison · 30 December 2026

The owner opened **all Real Earth climate inputs** to adjustment. Judge the resulting weather. Differences from ERA5 input values are acceptable. The mod works on its own copy. The original terrain, geography and the 6C-3 model coefficients stay fixed. The earlier steering-only restriction no longer applies to Real Earth.

**Design before scoring.** Use the previous controls and the same seeds, weather rules and years. First change only the flow read by the steering equation on each world. Birth, shear, sea temperature, intensification and moving lows still use the raw world. A changed track can encounter different water or affect later births through spacing and wakes.

For Real Earth also try a broad regional correction. Smooth local mean and seasonal temperature biases and precipitation ratios over roughly 5° with separate land and water averages. Remove 85% of the broad difference as a sensitivity trial. Derive dampness, inland influence and monsoon strength again from comparable climates using the 6C-1 method. Daily amplitude is available for some tiles but the current atmosphere input has no daily-amplitude field. No new game dependency on ERA5 is proposed.

Score local mean wind, calm and strong hour shares, P95, rain and snow at the 18 matched cities over ten years. Separate the original calibration and check cities. Use the same track limits and compare frequency, movement, peak wind and survival to the observed 3C-6 record. Treat the ERA5 climate run as a model comparison. The broad correction uses historical climate data from the same geography, so its temperature and rain results are diagnostics, not independent validation.

### Results of the wind and climate comparison

**Keep both trials offline.** Changing only steering largely preserved the number of births but left Real Earth storms weak. The regional climate trial improved storm growth, seasonal temperatures and wet and snowy hours. Five-day survival fell, and the rain correction made Anchorage too wet. The difference between Earth and generated planets also persists. The same steering change moved median travel speed closer to observations on Earth and farther away on both generated worlds.

**Recommended next comparison.** Keep the wind coefficients fixed. On Real Earth, separate the effects of ocean mean temperature and seasonal range on storm growth and survival. Keep the raw land rainfall control beside a regional estimate that also accounts for elevation and distance from the coast. Judge those runs on storm outcomes and the seven check cities, retaining Anchorage. Avoid increasing birth rates to offset storms that die early. Planetsmith needs its own comparison against the unchanged base exports before choosing settings.

#### What the storms did

Each run spans 20 years. The [observed row](3c6/results.csv) is the existing storm record. ERA5 is a simulation with ERA5 climate inputs. The 48-hour westward share is among survivors. The model uses one weather seed per planet. The results are a sensitivity comparison.

| Input | Births/year | Median travel m/s | Median peak m/s | Peak P90 m/s | Alive at 120 h | West at 48 h |
|---|---:|---:|---:|---:|---:|---:|
| Observed | 77.77 | 4.51 | 33.44 | 64.31 | 64.72% | — |
| ERA5 simulation | 69.40 | 5.02 | 29.56 | 56.88 | 55.69% | 85.68% |
| Real Earth original | 51.10 | 5.64 | 21.72 | 40.41 | 55.97% | 94.83% |
| Real Earth steering only | 51.35 | 5.14 | 21.18 | 39.62 | 55.50% | 90.01% |
| Real Earth regional | 57.20 | 4.92 | 25.89 | 49.81 | 51.66% | 84.28% |
| 11-dev original | 50.05 | 4.17 | 29.26 | 56.90 | 41.86% | 50.97% |
| 11-dev steering only | 50.25 | 4.08 | 29.57 | 57.74 | 42.79% | 52.07% |
| parity-beta original | 46.25 | 3.84 | 30.72 | 59.40 | 40.11% | 55.49% |
| parity-beta steering only | 46.00 | 3.74 | 31.05 | 59.53 | 42.07% | 58.77% |

All four new runs had finite fixes and zero equator crossings. Maximum travel was 18.16 m/s and maximum peak wind was 95.30 m/s. On Real Earth the fraction reaching 33 m/s rose from 20.9% to 32.6% with regional correction. Among storms still tracked at 48 hours the median gain rose from 6.5 to 9.8 m/s. The ERA5 simulation gives 42.8% and 12.3 m/s. Growth improved while longevity worsened.

#### What the cities experienced

Mean absolute errors across ten simulated years per city. Wind targets are the [matched city records](6c1-earth-era5.md). Rain is yearly liquid equivalent compared with the ERA5 normal. Wet and snow hours use the ERA5 **simulation** as a reference because the game year lasts 60 days. The regional and raw city runs use their own full climate inputs. Steering only was evaluated on tracks.

| Sites and input | Mean speed m/s | Calm share error, points | Strong share error, points | P95 m/s | Annual rain mm | Wet hours/year | Snow hours/year |
|---|---:|---:|---:|---:|---:|---:|---:|
| 11 calibration, raw | 0.699 | 12.01 | 10.05 | 1.89 | 249 | 50.6 | 46.5 |
| 11 calibration, regional | 0.687 | 12.12 | 9.80 | 1.98 | 171 | 23.9 | 11.4 |
| 7 check, raw | 0.715 | 16.83 | 8.55 | 1.52 | 110 | 33.3 | 24.9 |
| 7 check, regional | 0.704 | 15.37 | 8.92 | 1.46 | 146 | 14.0 | 8.0 |
| All 18, raw | 0.705 | 13.89 | 9.47 | 1.74 | 195 | 43.9 | 38.1 |
| All 18, regional | 0.694 | 13.38 | 9.46 | 1.78 | 161 | 20.1 | 10.1 |
| All 18, ERA5 simulation | 0.689 | 13.22 | 9.45 | 1.92 | 35 | — | — |

- **Anchorage** went from 928 to 1,405 mm/year against 1,003 mm. Its error alone grew by 327 mm. The other six check cities averaged 116 → 103 mm absolute error. Anchorage stays in every reported check score.
- **Darwin** still has excessively strong local winds, 3.77 → 3.95 m/s against 2.31. **Casey Station** gives 3.74 → 3.64 against 5.34. Without Casey, the ten calibration cities' mean wind error was 0.609 → 0.586 m/s.
- Winter and summer **input** errors across the 18 cities went from 5.59 and 5.31 °C to 0.93 and 1.10 °C. The trial did not measure in-game thermometer readings.

#### Scope and reproduction

[Preparation](../../tools/atmosphere/check_6c5/weather/prepare.py) computes regional differences from a matched grid with separate masks for land and water. It changes the mean temperature and seasonal span on all 590,492 tiles. Median absolute changes are 1.73 °C and 13.05 °C. Land rainfall changes on 171,662 tiles, with a median absolute change of 69 mm/year. Multiplicative scaling keeps zero rain at zero and water rainfall is unused. This prototype requires the saved Earth reference for fitting. It does not provide a universal runtime rule or edit a preset.

Preparation also generates a private copy of the storm solver under ignored storage, substituting only the steering flow at the call to Steer. The [offline project](../../tools/atmosphere/check_6c5/weather/Weather.csproj) excludes the original solver. The regional run uses the original flow throughout. No trial code enters the mod assembly. Run after the first comparison above. The two Release projects built cleanly. No game, full suite or map simulation. Inputs and detailed outputs are under `.local/atmosphere/6c5/weather/`.

```sh
py=.local/atmosphere/1c/venv/bin/python
dotnet10=/opt/homebrew/opt/dotnet@10/bin/dotnet
"$py" -B -m tools.atmosphere.check_6c5.weather.prepare
"$dotnet10" build tools/atmosphere/check_6c5/weather/Weather.csproj -c Release -p:UseSharedCompilation=false
"$dotnet10" tools/atmosphere/check_6c5/weather/bin/Release/net10.0/Weather.dll
"$py" -B -m tools.atmosphere.check_6c5.weather.score
```

## Ocean and coastal terrain trial · 30 December 2026

### Design before scoring

Keep the regional land and lake inputs, steering equations, birth rate, loss rates and maximum life fixed. On ocean tiles cross the original and regional mean with the original and regional half-range. Include a 75% blend towards the regional range with the regional mean. For both 75% and full range adjustment, also try adding 1.5 °C to the mean in the subtropics. This is a smaller sensitivity adjustment than the 2 °C [3C-2 trial](3c2-lifecycle.md), with the same smooth rise from 10° to 20°, full effect to 35° and a fade to 45°. It tests whether cool water along poleward paths shortens life. No local overrides.

Screen years 0–19 using seed −1401110502. Reuse the saved regional result. Exclude any crossing, nonfinite fix, travel at or above 30 m/s or peak over 100 m/s. Among candidates with at least the regional frequency and median peak, prefer the closest five-day survival to the observed 64.72%. Break ties by median peak error. Compare the winner with the regional input on years 40–59, with the same safety checks. Report frequency, peak, poleward reach, seasonal timing, land encounters and survival. The earlier 57.72% survival floor remains a useful reference. No new waiver is assumed.

For rainfall, compare the regional control with a terrain estimate using nearby land of similar elevation, local relief and ocean exposure. Exclude a 1° radius around all 18 cities from the reference rainfall used to fit the terrain estimate. Keep the same regional temperature fields for the rain-only comparison, then check the combined candidate. Compare ten years of hourly weather, including the original seven check sites and Anchorage. Report absolute rain errors on both city groups, wet and snow hours and wind. The city sample has been seen before. This is a diagnostic comparison.

**After screening, before years 40–59.** The registered rule picked the regional mean with the original ocean range (57.59% survival), but it produced 97.15 births/year. Retain that selection and also report the best survival among candidates meeting the older [6C-4b frequency range](6c4b-births.md) of 63.7–85.5 per year. This secondary comparison, chosen after seeing the screen, uses subtropical warming and 75% range adjustment (57.48%, 81.25 births/year). Score both against the regional control in the same later period and keep both city results.

### Results and next decision

**Carry the 75% seasonal adjustment and subtropical warming forward as an offline candidate.** In years 40–59, five-day survival rose from 52.83% to 60.62% with 81.25 births a year. This clears the historical survival floor in that period. It is still 4.10 percentage points short of the observed rate. In the earlier period it missed the floor by 0.24 points. No new waiver or runtime change.

**Before adoption**, I recommend narrowing the warming toward the equator and comparing storm-only use with applying it to the whole atmosphere. Preserve the coast-aware rainfall comparison. The questions are whether fewer storms travel past 30° and whether the strongest local winds improve without losing the survival gains. Leave the existing birth and lifetime rules unchanged.

#### Why separate ocean warmth and seasonality

[Screening results, years 0–19](6c5/screen.csv). Original here means the original ocean on the same regionally adjusted land. All rows used the same model.

| Ocean input | Births/year | Alive at 120 h | Median peak m/s | Past 30° |
|---|---:|---:|---:|---:|
| Original mean and range | 54.15 | 56.97% | 22.28 | 27.52% |
| Regional mean only | 97.15 | 57.59% | 36.26 | 30.26% |
| Regional range only | 2.95 | 28.81% | 16.05 | 1.69% |
| Regional mean and range, control | 57.20 | 51.66% | 25.89 | 21.15% |
| Regional mean, 75% range adjustment | 65.35 | 55.09% | 29.15 | 25.71% |
| Control plus subtropical warming | 72.95 | 56.20% | 30.01 | 28.92% |
| 75% range adjustment plus subtropical warming | 81.25 | 57.48% | 31.95 | 30.89% |

Reducing seasonal variation while keeping the original cool ocean nearly eliminated births. Raising the mean alone produced too many. The 75% adjustment retains one quarter of the original range and three quarters of the regional range. The added 1.5 °C applies equally to winter and summer at 20–35°, with smooth transitions at each side.

#### Survival in the separate period

[Years 40–59](6c5/later.csv), compared with the [observed record](3c6/results.csv). These are different weather years on the same planet and seed. The candidates change which storms are born, so the comparisons describe populations.

| Measure | Regional control | Mean only | 75% plus warming | Observed |
|---|---:|---:|---:|---:|
| Births/year | 56.60 | 95.65 | 81.25 | 77.77 |
| Alive at 48 h | 90.99% | 88.60% | 90.95% | — |
| Still alive at 120 h among 48 h survivors | 58.06% | 67.79% | 66.64% | — |
| Alive at 120 h among all births | 52.83% | 60.06% | 60.62% | 64.72% |
| Median peak m/s | 25.43 | 36.83 | 32.50 | 33.44 |
| Median travel m/s | 4.92 | 5.65 | 5.43 | 4.51 |
| Crossed 30° latitude | 23.41% | 30.89% | 34.28% | 27.43% |
| Land encounter | 46.91% | 41.04% | 43.88% | 38.62% |

The 75% candidate improved survival in 17 of 20 later years. Its early survival was essentially unchanged. The gain came between days two and five. All tested tracks were finite and stayed on their side of the equator. No spacing or speed violation appeared. The candidate exceeded the [6C-4b](6c4b-births.md) 32.43% upper bound on reaching 30°. The mean-only run also exceeded earlier frequency, high-latitude and extreme-wind bounds. The nine rain-share benchmarks were outside this comparison.

#### Rainfall and the rest of the weather

The [terrain estimator](../../tools/atmosphere/check_6c5/weather/coast.py) uses a 2.5° distance scale, ocean fraction, elevation, local relief and height relative to nearby ground. It blends a local rain ratio with the typical rainfall in similar terrain. Sparse matches receive less weight. Only the 18 study sites were fitted. The original land temperature and rainfall study areas informed the design, so the check cities are diagnostic even with their one-degree rainfall exclusion.

[City results](6c5/cities.csv) show ten-year mean absolute errors. Rain is liquid equivalent in mm/year against ERA5. Wind is in m/s against matched records. Wet and snow hours compare with the ERA5-input simulation.

| Input | Calibration rain | Check rain | All rain | Wet hours | Snow hours | Mean wind | Wind P95 |
|---|---:|---:|---:|---:|---:|---:|---:|
| Original preset | 249 | 110 | 195 | 43.9 | 38.1 | 0.705 | 1.742 |
| Regional control | 171 | 146 | 161 | 20.1 | 10.1 | 0.694 | 1.777 |
| Coastal rainfall only (coast) | 123 | 122 | 123 | 17.2 | 10.0 | 0.694 | 1.777 |
| Coastal rainfall and mean only (combined) | 143 | 117 | 133 | 35.9 | 25.2 | 0.767 | 2.505 |
| Coastal rainfall and 75% plus warming (secondary) | 141 | 122 | 133 | 19.1 | 11.3 | 0.730 | 2.215 |

- Anchorage improved from 1,405 to 1,222 mm with the rainfall correction alone and 1,240 mm with the 75% candidate. The target is 1,003 mm. The raw preset gave 928 mm. All seven check cities remain in the score.
- The combined 75% candidate leaves Numazu dry at 1,748 mm against 2,354 mm. Its P95 wind reaches 12.10 m/s against 5.86 m/s. Darwin and Miami also remain too windy. This limits the case for applying the warmer ocean to everyday weather.
- This trial used saved Real Earth inputs only. No map or game launch, full suite, new Planetsmith evaluation or change to the mod. The offline Release build passed with zero warnings or errors.

#### Reproduce the comparison

Use the files prepared by the preceding weather run, including its regional tracks. The six new screens plus the saved control select `mean`. The extra frequency comparison is `shelf-partial`. Detailed outputs are in `.local/atmosphere/6c5/weather/ocean/`.

```sh
py=.local/atmosphere/1c/venv/bin/python
dotnet10=/opt/homebrew/opt/dotnet@10/bin/dotnet
tool=tools/atmosphere/check_6c5/weather
"$dotnet10" build "$tool/Weather.csproj" -c Release -p:UseSharedCompilation=false
"$dotnet10" "$tool/bin/Release/net10.0/Weather.dll" ocean
"$py" -B -m tools.atmosphere.check_6c5.weather.coast
"$py" -B -m tools.atmosphere.check_6c5.weather.ocean
"$dotnet10" "$tool/bin/Release/net10.0/Weather.dll" compare mean shelf-partial
"$py" -B -m tools.atmosphere.check_6c5.weather.ocean --later
```

## Narrower warming and separate oceans

**30 December 2026 · design before scoring.** Keep the previous 75% range correction, 1.5 °C warming, 10–20° ramp and coast-aware rainfall. Move the smooth poleward fade from 35–45° to 27–37°, 24–34° or 21–31° in both hemispheres. Keep the game seed, land, birth and lifetime rules fixed. The shared arm applies that ocean to both weather systems. The split arm gives everyday weather, including local sea breezes, the regional ocean without added warmth and with full range correction. Typhoons keep their own ocean throughout, including their moving systems. Compare each pair on identical storm paths.

Use the two previous periods (years 0–19 and 40–59) for selection. Reuse saved wide-band results. Prefer an arm with no crossings, invalid fixes or speed violations, 63.7–85.5 births/year, mean five-day survival at least 57.72% and no more than two percentage points below the wide control, and fewer tracks reaching 30° in each period. Average the two periods equally. Among candidates meeting those marks, prefer the closest mean reach to the observed 27.43%, then higher survival. Report the 32.43% upper reference in each period. If none qualify, report the trade-off. Reserve years 60–79 for a comparison with the original wide band.

Use the first ten years of hourly weather at the same 18 sites. Define coastal sites before scoring as those with at least 0.05 local ocean exposure from the terrain trial. Compare P95 and mean wind errors with the matched records, plus strong-hour share, rain and the seven-city check group. Evaluate actual winds including typhoons. Separate ordinary hours to help explain changes. The observed wind statistics include all hours, so use ordinary-hour figures only for diagnosis.

### Narrower band results · 30 December 2026

**Recommendation.** Keep the 27–37° fade with a shared ocean as the next offline baseline. The narrower band reduced the share reaching 30° in all three periods, at a cost of 0.56–0.82 percentage points of five-day survival. Splitting the inputs had little effect on coastal high winds and would require another set of wind fields. No candidate has been adopted.

**Remaining decision.** Before adjusting the ocean again, compare typhoon hours and ordinary hours separately at Numazu, Miami and Darwin. Measure how often storm winds reach each site, how long they last and their strength at the site. Numazu's high winds are concentrated in storm hours. Darwin is windy even outside storms. Keep the previously accepted wind calibration fixed.

#### Storm selection and validation

[Selection periods](6c5/bands/selection.csv) and [reserved years](6c5/bands/validation.csv). Each entry in the middle columns pairs five-day survival with the share reaching 30° absolute latitude. Each period is 20 years on the same Real Earth seed. The observed references are 64.72% and 27.43%.

| Fade | Years 0–19 | Years 40–59 | Mean survival across selection periods | Years 60–79 |
|---|---:|---:|---:|---:|
| 35–45° control | 57.48% / 30.89% | 60.62% / 34.28% | 59.05% | 59.60% / 30.96% |
| 27–37° | 56.92% / 30.30% | 59.80% / 33.21% | 58.36% | 58.79% / 30.42% |
| 24–34° | 55.90% / 29.15% | 59.13% / 33.33% | 57.52% | — |
| 21–31° | 56.11% / 28.63% | 58.52% / 31.55% | 57.31% | — |

The narrowest band met the 32.43% poleward reference in both selection periods but missed the mean survival floor of 57.72%. Only 27–37° qualified. It still exceeded 32.43% in years 40–59 and fell below 57.72% survival in years 0–19. Its 3.05% share past 55° in years 0–19 also slightly exceeds the old 3.03% reference. There is no new waiver.

In years 60–79, 488 of 1,604 storms reached 30° with the selected band versus 508 of 1,641 with the control. Both the number of births and the fraction travelling that far changed. Five-day survivors numbered 943 versus 978. The selected band produced 80.2 births/year, a median peak of 31.99 m/s and median travel of 5.36 m/s. All tested periods had zero equator crossings and spacing violations, finite fixes, travel below 30 m/s and peaks below 100 m/s. The smaller difference in the reserved period warrants caution.

#### Coastal weather

[Group errors](6c5/bands/scores.csv) and [site winds](6c5/bands/sites.csv) cover 16 coastal sites of the 18 total. The seven original check cities form a separate, overlapping group. The table gives mean absolute errors. P95 measures the high end of the hourly wind distribution. The regional row retains the earlier coastal rainfall estimate without extra ocean warming.

| Ocean and fade | Coastal P95 m/s | Coastal mean m/s | Coastal strong hours, points | Seven-city P95 m/s | All-city rain mm/year |
|---|---:|---:|---:|---:|---:|
| Regional | 1.896 | 0.721 | 10.15 | 1.458 | 122.7 |
| Shared 35–45° | 2.388 | 0.761 | 10.35 | 1.560 | 133.4 |
| Split 35–45° | 2.362 | 0.758 | 10.24 | 1.520 | 133.5 |
| Shared 27–37° | 2.293 | 0.763 | 10.28 | 1.513 | 135.4 |
| Split 27–37° | 2.297 | 0.758 | 10.24 | 1.496 | 135.4 |
| Shared 24–34° | 2.279 | 0.761 | 10.28 | 1.492 | 133.0 |
| Split 24–34° | 2.284 | 0.755 | 10.21 | 1.492 | 133.0 |
| Shared 21–31° | 2.284 | 0.763 | 10.31 | 1.504 | 131.5 |
| Split 21–31° | 2.288 | 0.756 | 10.23 | 1.507 | 131.6 |

The shared 27–37° band improved P95 error at nine of 16 coasts compared with the shared control. Numazu accounted for about two thirds of the total reduction. Its P95 went from 12.10 to 11.13 m/s against 5.86 m/s. Splitting the ocean gave 11.01 m/s, or 5.06 m/s outside the 1,067 hours classified as typhoon weather over ten years. Darwin gave 8.12 m/s with split inputs and 8.07 m/s outside storms, against 4.63 m/s overall. Miami gave 9.31 and 7.24 m/s against 5.41 m/s. The ordinary-hour numbers are diagnostic only. Identical tracks can have slightly different local arrival hours because the rain threshold includes everyday rain.

#### Reproduction

The [offline constructor](../../tools/atmosphere/check_6c5/weather/split_world.py) shares one storm catalogue across each pair. The shared wide-band control reuses its saved scores and lacks an ordinary-hour breakdown. Run after the preceding ocean comparison. Release build clean. No changes to runtime, game launch, full suite or additional generated-world runs. Output is under `.local/atmosphere/6c5/weather/bands/`.

```sh
py=.local/atmosphere/1c/venv/bin/python
dotnet10=/opt/homebrew/opt/dotnet@10/bin/dotnet
tool=tools/atmosphere/check_6c5/weather
"$py" -B -m tools.atmosphere.check_6c5.weather.split_world
"$dotnet10" build "$tool/Weather.csproj" -c Release -p:UseSharedCompilation=false
"$dotnet10" "$tool/bin/Release/net10.0/Weather.dll" bands
"$py" -B -m tools.atmosphere.check_6c5.weather.bands
"$dotnet10" "$tool/bin/Release/net10.0/Weather.dll" holdout 27
"$py" -B -m tools.atmosphere.check_6c5.weather.bands --holdout
```

## Storm exposure at three cities · 30 December 2026

**Keep the shared 27–37° ocean.** Numazu’s high-wind error is concentrated in typhoon hours. Miami has strong storm winds and a high everyday baseline. Darwin is already too windy in the seasonal field. A global reduction in storm intensity would leave Darwin’s main problem untouched and risk the gains in survival.

### What reaches a colony

[Hourly wind layers](6c5/exposure/layers.csv) and [exposure counts](6c5/exposure/summary.csv). P95 is the speed at the 95th percentile in m/s. Everyday wind is recomputed at **every** hour with ordinary clouds, terrain and breezes, without typhoon wind. Outside-contact P95 instead drops hours flagged as typhoons. The final column counts the hours in the fastest 5% when the storm wind exceeded the local wind.

| City | ERA5 P95 | Everyday P95 | Outside-contact P95 | Final P95 | Typhoon-dominated top hours |
|---|---:|---:|---:|---:|---:|
| Numazu | 5.86 | 5.02 | 5.04 | 11.13 | 687/720 (95.4%) |
| Miami | 5.41 | 7.10 | 7.01 | 9.03 | 440/720 (61.1%) |
| Darwin | 4.63 | 8.12 | 8.12 | 8.17 | 45/720 (6.3%) |

[Individual passages](6c5/exposure/events.csv) are grouped by storm ID across ten game years. Contact includes real rain without wind. Durations count affected hours across any gaps. Gales start at 17.5 m/s. The wind maximum is the storm wind **at the city**.

| City | Contacts / with wind / with gales | Median contact | Hours in contact | Storm stronger | Storm gale hours | Peak storm m/s |
|---|---:|---:|---:|---:|---:|---:|
| Numazu | 21 / 19 / 8 | 30 h | 1,066 | 904 | 163 | 41.46 |
| Miami | 21 / 19 / 6 | 36 h | 859 | 545 | 85 | 32.95 |
| Darwin | 1 / 1 / 1 | 114 h | 114 | 54 | 2 | 17.85 |

- **Numazu.** Everyday wind averages 2.38 m/s compared with 2.73 in the complete ERA5 record. Direct storm wind adds 0.76 m/s on average. Typhoons account for 812 of 1,535 crossings of the 5 m/s threshold counted by hour. Of 904 hours when storm wind prevailed, 765 fall in September–November on the game calendar.
- **Miami.** Everyday wind already averages 3.40 m/s against 2.67. It reaches 5 m/s in 17.94% of hours against 7.61% in ERA5. The seasonal field plus passing systems gives a regional P95 of 3.75 m/s. Adding drifting pressure variation brings this to 7.06. Local terrain and breezes shift it only to 7.10. Storm wind adds another 0.38 m/s to the mean.
- **Darwin.** Seasonal wind alone has a P95 of 7.83 m/s. June–August averages 7.11 m/s before adding passing systems, against 2.56 in ERA5. No typhoon won an hour in that season. Ordinary wind accounts for 32 of 34 gale hours over the decade. One storm is too small a sample to estimate typical storm strength. [Seasonal breakdown](6c5/exposure/seasons.csv).

### Track frequency and time near a storm

The game fits a year into 60 days. Comparing counts alone can hide how much of a colony’s time is spent near a storm. [Proximity estimates](6c5/exposure/nearby.csv) use saved model tracks and IBTrACS main tracks for 2010–2019, paired with the existing ERA5 city winds. Each pair below gives model and historical values, in that order.

| City | Tracks within 500 km | Share of hours within 500 km | P95 inside, m/s | P95 outside, m/s |
|---|---:|---:|---:|---:|
| Numazu | 18 / 64 | 3.61% / 1.49% | 29.93 / 9.93 | 7.33 / 5.79 |
| Miami | 20 / 25 | 5.06% / 0.94% | 22.25 / 10.40 | 7.85 / 5.37 |
| Darwin | 3 / 27 | 1.26% / 1.84% | 14.48 / 7.05 | 8.13 / 4.55 |

[Reweighting the model hours](6c5/exposure/matched.csv) to the historical time shares at 0–250, 250–500, 500–1,000 and over 1,000 km takes P95 from 11.13 to **7.50** at Numazu, 9.03 to **7.48** at Miami and 8.17 to **8.18** at Darwin. Numazu’s gap shrinks by about 69%. Differences remain within distance bands. This calculation changes no storm and cannot separate calendar compression from track geometry, storm size or the time a storm spends nearby.

**Limits.** The diagnostic samples six-hour fixes, interpolating intact steps hourly, and follows historical main tracks from the first TS flag through their recorded remainder. It uses the city tile coordinates for both sets. Proximity is a common geometric measure, not a claim that a named storm caused each observed wind. Model years 0–9 and the historical decade represent different storms. ERA5 grid winds smooth local extremes, and Numazu’s comparison grid point is 0.218° from its model tile. These results do not establish a site-specific wind multiplier.

### Next decision

First compare the duration and radial reach of strong typhoon winds at Numazu and Miami against the available historical storm wind radii. Keep the accepted ocean, track and lifetime rules fixed. Investigate Darwin’s seasonal field and Miami’s drifting pressure contribution separately before considering changes to the accepted everyday wind calibration. No tuning or runtime adoption in this diagnosis.

### Reproduction

[Exposure replay](../../tools/atmosphere/check_6c5/weather/Exposure.cs) and [analysis](../../tools/atmosphere/check_6c5/weather/exposure.py). The previous shared case matched exactly at all three sites. Across 43,200 hours the larger of the local wind under actual cloud and the strongest storm wind reproduced final speed within 0.0001 m/s. Resolving the eye at hour boundaries changed no sampled speeds. Subhourly conditions were not measured. The analysis uses the [existing city records](6c1-earth-era5.md), saved IBTrACS v04r01 tracks and the previous 27° track file. No network data retrieval, game launch or full suite. The offline Release build had zero warnings and errors.

```sh
dotnet10=/opt/homebrew/opt/dotnet@10/bin/dotnet
tool=tools/atmosphere/check_6c5/weather
"$dotnet10" build "$tool/Weather.csproj" -c Release -p:UseSharedCompilation=false
"$dotnet10" "$tool/bin/Release/net10.0/Weather.dll" exposure
.local/atmosphere/1c/venv/bin/python -B -m tools.atmosphere.check_6c5.weather.exposure
```

## Wind radius, passage duration and Darwin · 30 December 2026

**Design.** Reconstruct the unchanged 27–37° shared catalogue and compare its full first 20 years of fixes with the saved file. Use years 0–9 for local exposure against 2010–2019 as before. Derive actual radii from the wind at distance, including the outer taper. Report storm wind events and durations at 5, 12 and 17.5 m/s, and compare 34 and 50 kt reaches with IBTrACS near each city. Use 1,000 km as the local sampling radius, separate strength classes and distinguish missing data from zero. Compare how long each city falls within the reported quadrant facing it. Use the previous ERA5 comparison for local wind context. Radii describe the storm footprint and do not measure a land station directly.

**Darwin separately.** Inspect seasonal vectors, ordinary wind and final wind. As a diagnostic, reduce only the day-20 (June–August) seasonal vector contribution by 25%, 50% and 75% at this site, with the model’s existing seasonal interpolation. Keep hourly moving systems, cloud, local terrain and all storm winds unchanged. This bounds the contribution of that seasonal peak. No local exception is proposed for the game.

### Wind radius results · 31 December 2026

The Release checker rebuilt the shared ocean case. The 20-year track export and three ten-year site summaries matched the previous files byte for byte. Hourly maxima over individual storms reproduced the previous storm series at both sites. Darwin's zero-change calculation reproduced local speeds within 0.0001 m/s. No gameplay or climate settings changed.

#### How long the winds last

[Duration by threshold](6c5/radius/duration.csv) counts distinct storms, total hours and continuous runs. R34 and R50 include the eye inside the outer wind radius. Actual wind counts use the wind curve at the site and can split around an eye. Compare hours per storm separately from the percentage of time exposed. Ten 60-day years contain 14,400 hours against 87,648 hours in the reference decade.

| City and radius | Model storms × median hours | IBTrACS storms × median known hours | Model / observed total hours | Model / observed time |
|---|---:|---:|---:|---:|
| Numazu R34 | 8 × 22 | 25 × 6 | 164 / 197 | 1.14% / 0.22% |
| Numazu R50 | 6 × 9.5 | 12 × 4 | 48 / 53 | 0.33% / 0.06% |
| Miami R34 | 6 × 12 | 4 × 15 | 88 / 73 | 0.61% / 0.08% |
| Miami R50 | 4 × 6 | 1 × 19 | 28 / 19 | 0.19% / 0.02% |

Use main tracks from the first TS classification onward, including later transitions. Within 1,000 km of each tile, interpolate positions and USA quadrants between consecutive six-hour fixes. Select the quadrant toward the tile each hour. A reported peak below threshold implies no reach. Otherwise retain reported zeros and leave missing radii unknown. Uncovered gaps between fixes are excluded. At Numazu 309 storm-hours within 500 km lacked R34, so observed totals are lower bounds. Restricting to storms with complete R34 while sampled within 1,000 km leaves nine encounters with a seven-hour median. Miami had no missing facing radii in sampled hours, but just one historical R50 encounter. These are footprint estimates, distinct from ERA5 local wind measurements.

#### Where the high winds come from

[Radius by strength](6c5/radius/widths.csv) compares the model’s tapered wind curve at site latitude with the mean of four reported quadrants at each fix. The strongest class (at least 55 m/s) stands out. Median R34 was 536 versus 282 km at Numazu (42 model and 16 historical fixes) and 327 versus 236 km at Miami (58 and 51). Median R50 was 223 versus 130 km and 137 versus 116 km respectively. Fixes repeat within storms. Below 43 m/s Numazu’s model median R34 was smaller in every class. A uniform radius reduction would worsen those comparisons.

[Individual storms](6c5/radius/events.csv) show that Numazu's longest spell above 12 m/s lasted 135 hours. Storm 532914249933942040 came no closer than 1,124 km, yet its 12 m/s radius reached 1,740 km. It never delivered a gale. Miami's two longest gale events supplied 52 of 85 gale hours.

[Distance sensitivity](6c5/radius/distance.csv) recomputes the hourly maximum using existing local wind under unchanged cloud and storms inside each distance. The cutoffs isolate contributions on saved data only.

| City | All winds P95 | Within 1,000 km | Within 500 km | Storm wind removed | ERA5 P95 |
|---|---:|---:|---:|---:|---:|
| Numazu | 11.13 | 7.50 | 5.93 | 5.02 | 5.86 |
| Miami | 9.03 | 9.03 | 7.86 | 7.10 | 5.41 |

All speeds are m/s. At Numazu, 217 of 663 hours at or above 12 m/s came from beyond 1,000 km. All 163 gale hours survived that exclusion, but only 141 survived the 500 km cutoff. Miami kept all 85 gale hours even at 250 km. Its ordinary winds alone exceed the reference P95.

**Recommendation.** Trial a smooth reduction of distant sub-gale winds on fixed tracks, preserving the inner profile and checking gale hours, rain and pressure independently. The current shape derives the outer edge from the 12 m/s reach and tapers only the last quarter. Audit the strongest storms separately before changing gale radii. Miami gives little support for shortening every passage.

#### Darwin seasonal response

[Darwin by season](6c5/radius/darwin-seasons.csv) uses the same season boundaries as the exposure study. The day-20 surface vector was 7.94 m/s from 143°. The June–August ERA5 vector average was 1.72 m/s from 110°. The first is a seasonal anchor and the second averages three months. No affected hours lacked a bearing.

| Day-20 reduction | June–August mean | June–August P95 | Hours below 3 m/s in June–August | Annual P95 |
|---|---:|---:|---:|---:|
| None | 7.22 | 8.78 | 0.3% | 8.17 |
| 25% | 5.62 | 6.95 | 1.1% | 6.43 |
| 50% | 4.04 | 5.34 | 17.3% | 5.16 |
| 75% | 2.55 | 4.01 | 78.3% | 4.71 |
| ERA5 | 2.56 | 4.74 | 63.5% | 4.63 |

The 75% reduction matches the dry-season mean closely but produces too many light hours. September–November still averages 3.26 versus 1.94 m/s. December–February remains weak at 1.52 versus 2.46 m/s. Next inspect how the regional seasonal vectors turn and vary across northern Australia, using Darwin as a check site. Keep storm winds fixed and avoid applying a city multiplier.

#### Reproduction

After the preceding bands and exposure exports, from the repository root run

```sh
dotnet10=/opt/homebrew/opt/dotnet@10/bin/dotnet
tool=tools/atmosphere/check_6c5/weather
out=.local/atmosphere/6c5/weather
"$dotnet10" build "$tool/Weather.csproj" -c Release -p:UseSharedCompilation=false
"$dotnet10" "$tool/bin/Release/net10.0/Weather.dll" radius
cmp "$out/bands/27-0.csv" "$out/radius/fixed.csv"
cmp "$out/exposure/replay.csv" "$out/radius/replay.csv"
.local/atmosphere/1c/venv/bin/python -B -m tools.atmosphere.check_6c5.weather.radius
```

### Gradual outer winds and northern Australia · 31 December 2026

**Trial design.** Use the 18 sites and ten years of the shared 27–37° run. Test a smooth distance fade from 500 to 1,500 km and an earlier fade from 250 to 1,000 km, each at 50% and 100% maximum reduction. Protect the core through peak radius and all winds at or above 34 kt. Blend the reduction from full at 12 m/s to zero at 34 kt. Apply it per storm before taking the maximum with other storms and unchanged cloudy local winds. Require exact track and baseline site export parity, unchanged inner winds and gale hours, and no wind increases. Compare coastal, check and all-site absolute errors, plus individual regressions. Keep this diagnostic outside gameplay.

**Separate regional comparison.** Examine four seasonal surface wind vectors in the 10–20°S, 120–150°E box. Compare the shared case with the archived ERA5 wind climatology. As a sensitivity check substitute only ERA5 land temperatures on a separate copy with the same ocean inputs. Never feed that copy to the storms or city replay.

#### Outer wind findings

The **250–1,000 km full fade** gave the lowest coastal P95 error in this trial. Keep it as the offline candidate. Across 259,200 site-hours all four trials preserved every inner wind sample and every wind at or above 34 kt. The 20-year track file and all 18 baseline city rows matched the prior exports byte for byte. The calculation runs after storm evolution, so it leaves survival, the shared 27–37° ocean, rainfall, pressure and cloud unchanged. It does not exercise gameplay, warnings or forecast integration.

| Fade and maximum reduction | Coastal P95 error | Check P95 error | All-site P95 error | Hours ≥12 m/s | Hours ≥17.5 m/s |
|---|---:|---:|---:|---:|---:|
| Baseline | 2.293 | 1.513 | 2.131 | 1,425 | 360 |
| 500–1,500 km, 50% | 2.159 | 1.505 | 2.012 | 1,213 | 360 |
| 500–1,500 km, 100% | 2.091 | 1.502 | 1.951 | 1,145 | 360 |
| 250–1,000 km, 50% | 2.093 | 1.494 | 1.953 | 1,020 | 360 |
| 250–1,000 km, 100% | 1.987 | 1.485 | 1.858 | 908 | 360 |

[Errors](6c5/taper/errors.csv) are mean absolute differences in m/s across 16 coastal sites, seven check sites or all 18. The groups overlap. Hours count the strongest storm at each site each hour before the ordinary wind comparison. The fade multiplies cubic smoothstep weights for distance and speed. If the peak radius exceeds the start distance, shift the whole fade out to begin at the peak. Even at full distance weight a wind between 12 m/s and 34 kt retains part of its strength.

[Site results](6c5/taper/sites.csv) show only five P95 changes at four decimal places. Numazu improved from 11.13 to 7.18 m/s against 5.86, Miami from 9.03 to 8.14 against 5.41 and New York from 8.25 to 8.05 against 6.13. Numazu kept all 163 gale hours while its 12 m/s hours fell from 663 to 320. Applying the same weights to the earlier 1,124 km near miss cut its peak from 15.66 to 11.60 m/s and eliminated all 135 hours at or above 12 m/s.

Mumbai slipped from 6.06 to 5.94 against 6.07 and Sydney from 7.12 to 7.10 against 9.04. Across all sites, mean speed error improved from 0.731 to 0.712 m/s but error in the share below 3 m/s rose from 13.57 to 13.64 percentage points. Numazu accounts for most of the gain. Check the candidate on separate years before adoption, keeping the same track inputs and recording any loss of weaker storm exposure.

#### Northern Australian seasonal winds

[Regional vectors](6c5/taper/region.csv) compare days 5, 20, 35 and 50 with day-weighted seasonal means from the archived 1990–2019 ERA5 10 m grid, interpolated to 48 model cell centres. Area weights use cosine latitude. Land cells have at least 80% land, water cells at most 20%, with 11 mixed cells between. The four cells surrounding Darwin overlap these groups. Speeds average the magnitudes of seasonal cell vectors. Bearings use the group mean vector. These are coarser than the prior hourly Darwin comparison.

| Darwin area | Shared speed | ERA5 speed | Shared wind from | ERA5 wind from | Model speed with ERA5 land temperatures |
|---|---:|---:|---:|---:|---:|
| March–May | 3.05 | 1.90 | 142° | 113° | 3.16 |
| June–August | 8.01 | 3.80 | 141° | 116° | 7.85 |
| September–November | 3.77 | 1.03 | 144° | 47° | 3.81 |
| December–February | 1.99 | 2.69 | 316° | 288° | 1.65 |

June–August winds were faster than the reference in 39 of 48 cells. The northward component averaged 3.25 versus 1.52 m/s over land, 4.80 versus 2.58 in mixed cells and 6.39 versus 3.16 over water. Around Darwin it was still +3.04 m/s in September–November when ERA5 averaged −0.40. The reference vector is weak then, so the component difference is more informative than the bearing alone. In December–February the eastward flow was only 1.38 versus 2.54 m/s.

Replacing land temperatures across the separate world copy barely affected the September–November discrepancy and weakened the December–February flow further. Next trace the seasonal pressure gradient and the conversion to surface wind across northern Australia. Compare the northward component before and after the tropical wind corrections before selecting any adjustment. Keep the ocean and storm inputs frozen.

#### Reproduce the taper trial

Use the existing bands inputs and the 1C monthly wind archive. From the repository root run

```sh
dotnet10=/opt/homebrew/opt/dotnet@10/bin/dotnet
tool=tools/atmosphere/check_6c5/weather
"$dotnet10" build "$tool/Weather.csproj" -c Release -p:UseSharedCompilation=false
"$dotnet10" "$tool/bin/Release/net10.0/Weather.dll" taper
.local/atmosphere/1c/venv/bin/python -B -m tools.atmosphere.check_6c5.weather.taper
```

### Separate-year validation and pressure trace · 31 December 2026

**Before scoring.** Compare baseline with only the full 250–1,000 km sub-gale fade in years 60–69 and 70–79. These tracks were scored for ocean calibration, but their site winds were never used to choose the fade. Require byte parity with the 27–37° shared track export for years 60–79, unchanged inner and gale winds and no increases. For a repeatable improvement require lower coastal and all-site P95 mean absolute error in both decades and no increase in check-site P95 error in either. Report individual regressions, light winds and weaker storm hours. No retuning on these years.

**Trace.** Keep ocean temperatures and storm evolution fixed. Reconstruct seasonal pressure and wind at the previous 48 cells from the model’s pressure belts, thermal pattern, monsoon, timing, equatorial levelling, drag and momentum transport. Verify the final vectors against the saved shared run. Compare both gradient components with the archived ERA5 mean sea level pressure and both surface wind components with the 10 m reference.

#### Validation outcome

**Passed both decades.** The [error table](6c5/validation/errors.csv) reports mean absolute errors in m/s for the same 16 coastal, seven check and 18 total sites. All six P95 comparisons improved. The 20-year storm export matched `bands/27-60.csv` byte for byte, retaining 58.79% five-day survival and 30.42% reaching 30°. The taper runs on saved wind samples after evolution. The shared 27–37° ocean, track generation, rainfall, cloud and pressure remain fixed.

| Years | Coastal P95 error | Check P95 error | All-site P95 error | Storm hours ≥12 m/s | Gale hours |
|---|---:|---:|---:|---:|---:|
| 60–69 | 2.047 → 1.951 | 1.493 → 1.453 | 1.878 → 1.792 | 1,252 → 826 | 321 → 321 |
| 70–79 | 1.985 → 1.875 | 1.551 → 1.523 | 1.862 → 1.763 | 1,342 → 900 | 325 → 325 |

The checker reproduced storm maxima and checked the local wind combination across 518,400 site-hours. No individual storm wind increased. Core samples, winds inside 250 km and all winds at or above 34 kt stayed identical. The table counts 17.5 m/s gale hours as in previous trials. Hours with storm winds of at least 5 m/s fell from 3,510 to 2,726. The error in the share of hours below 3 m/s increased by 0.055 and 0.024 percentage points across the two decades.

[City detail](6c5/validation/sites.csv) shows that Numazu drove most of the improvement. Its P95 fell from 8.15 to 6.94 and 8.97 to 7.27 m/s against 5.86. Miami fell from 7.50 to 7.21 and 7.14 to 7.07 against 5.41. Excluding Numazu, mean P95 error still fell by 0.019 and 0.005 m/s. Four site-decade P95 errors worsened. In years 60–69 Mumbai lost 0.220 m/s, Casey Station 0.025 and Anchorage 0.002. In years 70–79 Sydney lost 0.201 m/s. These sites already ran low in those decades.

**Decision.** Retain the full 250–1,000 km fade as the validated offline wind candidate. Avoid tuning it further on these years. A future gameplay implementation should apply it to site wind alone, preserving the shared pressure and rain profile. Integration with warnings, forecasts and other wind consumers remains untested.

#### Where the seasonal wind error enters

[Pressure and wind trace](6c5/validation/pressure.csv) uses the same 48 cells, four seasons and area weighting as the previous regional comparison. The checker invoked the existing model functions on the unchanged wind object. It recovered all 192 final pressure samples and wind vectors exactly and matched the earlier saved vectors. The first five rows per model sequence use the same ground wind calculation as pressure changes. The pressure-belt diagnostic substitutes only the surface field. The drag row runs the tropical calculation with momentum transport disabled. The last row restores that transport.

Slopes use centred 2.5° grid differences with the eastward distance corrected for latitude. ERA5 mean sea level pressure is in hPa and the model uses relative pressure units. Compare the sign and pattern of slopes per degree. A negative northward slope means lower pressure toward the north. Wind components below are in m/s, positive northward, for the four cells around Darwin.

| Calculation | June–August north slope | June–August wind | September–November north slope | September–November wind |
|---|---:|---:|---:|---:|
| ERA5 | −0.383 | 1.67 | ≈0 | −0.40 |
| Pressure belts | −0.525 | 3.89 | −0.508 | 3.74 |
| With thermal contrast | −0.668 | 4.70 | −0.513 | 3.70 |
| With monsoon lows | −0.656 | 4.73 | −0.513 | 3.70 |
| With seasonal timing | −0.656 | 4.73 | −0.320 | 2.40 |
| With equatorial levelling | −0.834 | 6.16 | −0.396 | 3.01 |
| With tropical drag | −0.834 | 6.17 | −0.396 | 3.01 |
| With momentum transport | −0.834 | 6.27 | −0.396 | 3.04 |

- **Dry season.** The belts alone produce excess northward wind. Heat contrast adds 0.81 m/s. Equatorial levelling adds another 1.44 m/s near Darwin and 0.98 m/s over the full region. Drag and transport together add only 0.10 m/s near Darwin.
- **Transition.** Seasonal timing removes 1.30 m/s near Darwin in September–November, then levelling restores 0.61 m/s. Across all 48 cells the final northward component is 2.76 versus 0.62 m/s. The model retains a strong northward pressure force when the local reference gradient is nearly flat.
- **Wet season.** Monsoon lows reverse the Darwin-area pressure slope from −0.156 to +0.192, close to ERA5’s +0.182. The final eastward wind remains weak at 1.38 versus 2.54 m/s. A year-round reduction would risk weakening this flow further.

**Next comparison.** Isolate the contribution of equatorial levelling to everyday surface winds across the dry and transition seasons, with the original storm and ocean inputs. Check neighbouring tropical coasts and wet-season flow. Even removing the entire levelling contribution would leave excess northward flow, so assess pressure-belt strength and timing separately. No correction was applied in this trace.

#### Reproduce the validation

With the saved 27–37° holdout tracks, prior taper regional export and 1C monthly archive, run from the repository root

```sh
dotnet10=/opt/homebrew/opt/dotnet@10/bin/dotnet
tool=tools/atmosphere/check_6c5/weather
"$dotnet10" build "$tool/Weather.csproj" -c Release -p:UseSharedCompilation=false
"$dotnet10" "$tool/bin/Release/net10.0/Weather.dll" validate-taper
.local/atmosphere/1c/venv/bin/python -B -m tools.atmosphere.check_6c5.weather.validate_taper
```

### Separate tropical wind trials · 31 December 2026

**Before scoring.** Compare the unchanged surface wind with half and zero equatorial levelling, 80% and 60% base belt strength, and base belt phase advanced two and four model days. Change one term at a time at day 20 and day 35. Keep monsoon timing, heat, drag, transport, levelling in the belt trials, storm inputs and ocean fixed. Apply the resulting everyday vector difference across all longitudes, fading in from 0 to 10°S and out from 16 to 20°S. Smooth the hourly adjustment to zero at the June–November boundaries to leave every December–May hour intact. No city overrides.

**Selection.** Require smaller vector error in both June–August and September–November over the previous 48 cells and smaller Darwin hourly mean and P95 errors in both seasons. Require no mean vector error increase in either season on mixed coast cells (20–80% land) in each of 100–120, 120–150 and 150–165°E within 0–20°S or across the full southern tropical coastal belt. Flag any nearby mixed cell losing more than 0.25 m/s as a veto. Compare vectors at the four seasonal anchors against the archived monthly ERA5 grid. Check Darwin years 0–9 against hourly ERA5 with the saved validated taper, frozen cloud and moving systems. Require identical wet-season speeds, baseline parity and identical archived tracks. If several qualify prefer the smallest mean regional vector error over the two target seasons. Keep failures offline.

#### Tropical trial findings

**None of the six candidates passed the coastal safeguards.** Keep the current everyday winds and the validated 250–1,000 km storm taper as the offline baseline. [Selection results](6c5/tropics/selection.csv) list each missed criterion.

| Independent change | Northern Australia vector error | Darwin June–August mean | Darwin September–November mean | Coastal reason to reject |
|---|---:|---:|---:|---|
| Unchanged | 2.857 | 7.22 | 3.79 | Reference run |
| Half levelling | 2.591 | 6.64 | 3.49 | Central cell and eastern mean |
| No levelling | 2.380 | 6.07 | 3.19 | Central and eastern cells, eastern mean |
| Belt strength 80% | 2.447 | 6.51 | 3.11 | Two central cells |
| Belt strength 60% | 2.153 | 5.80 | 2.45 | Western and eastern means, western and central cells |
| Belt phase 2 days earlier | 2.823 | 7.19 | 3.65 | All four June–August coastal means |
| Belt phase 4 days earlier | 2.786 | 7.16 | 3.47 | All four June–August coastal means and two sectors with individual losses |
| ERA5 | 0 | 2.56 | 1.94 | Observations |

Speeds are in m/s. Regional error averages the two seasonal mean vector errors over 48 cells. [Darwin hourly results](6c5/tropics/darwin.csv) include the unchanged tapered storms. All six changes improved its mean and P95 in both target seasons. Even the strongest belt reduction left just 1.58% of June–August hours below 3 m/s against 63.50% observed. The December–February mean remains low at 1.52 against 2.46 m/s.

[Coastal and regional vectors](6c5/tropics/vectors.csv) cover 72 mixed cells across the southern tropical belt. The nearby western, central and eastern groups contain 14, 29 and just one cell respectively. Treat the eastern result as a single location. The 80% belt trial improved all group means. Its largest nearby loss was 0.578 m/s at 16.25°S, 146.25°E in September–November. [Component comparison](6c5/tropics/components.csv) shows the westward wind was already weak at 3.13 versus 4.57 m/s there and weakened further to 2.56. Reducing the northward bias alone would avoid some of that cost.

**Exploratory follow-up.** [Saved-vector blends](6c5/tropics/sensitivity.csv) measure fractions of the response to the 80% strength trial. A quarter of that response lowered regional error by 0.125 and 0.098 m/s, with maximum individual losses of 0.226 and 0.127 across all 72 coastal cells. A 40% blend kept nearby losses below 0.25 but lost 0.362 elsewhere. These post-selection estimates do not establish an hourly result or an equivalent pressure coefficient. Next test 95% belt strength directly and compare a separate adjustment to the northward component that preserves the westward flow. Keep the wet-season lock and include the wider coastal screen.

#### Scope and reproduction

The checker solves the existing tropical drag and momentum equations on private pressure fields. Levelling trials scale the difference between timed and levelled surface pressure. Belt trials change only the original smoothed belt contribution. Advancing the belt phase evaluates its seasonal shift and pressure profile at a later date on the same thermal field. Days 22 and 24 are symmetric about the day-23 seasonal peak, so the two phase trials have identical day-20 anchor vectors. The differing day-35 vectors affect interpolated hours.

Only the seasonal surface wind difference enters the diagnostic. It uses the ordinary seasonal interpolation and smooth ramps over days 12.5–20 and 35–42.5. Moving systems, cloud, terrain and the shared 27–37° ocean remain fixed. Of 14,400 Darwin hours, six in the affected window had no reliable wind bearing and kept their baseline speed. The prior Darwin replay, cloudy local winds, 192 regional baseline vectors and 20-year track export matched. All 7,200 December–May Darwin hours and both protected seasonal grid fields remained identical for every trial. Coastal checks compare grid anchors, without hourly replays outside Darwin. No gameplay changes or game launch.

With the earlier taper exports and ERA5 archives available, run from the repository root

```sh
dotnet10=/opt/homebrew/opt/dotnet@10/bin/dotnet
tool=tools/atmosphere/check_6c5/weather
"$dotnet10" build "$tool/Weather.csproj" -c Release -p:UseSharedCompilation=false
"$dotnet10" "$tool/bin/Release/net10.0/Weather.dll" tropics
.local/atmosphere/1c/venv/bin/python -B -m tools.atmosphere.check_6c5.weather.tropics
```

### 95% belt strength and northward-only trials · 31 December 2026

**Review of the previous trials.** The `be0ca4e` checker reproduced all five committed result files byte for byte. The levelling, belt and phase arms change one term each, and the wet-season lock holds. One gap in the screen: the 0.25 m/s single-cell veto covered the 44 cells nearest Australia and Indonesia, while the other 28 southern coastal cells counted only through their mean. The 80% belt lost 0.91 m/s at 13.75°S, 48.75°E in northern Madagascar in June–August, larger than the 0.58 m/s quoted for the nearby cells. No earlier verdict changes, since all six arms had already failed.

**Before scoring.** Test the following on the same private wind fields, latitude fades and June–November window as before. Keep the 250–1,000 km taper, storm evolution, 27–37° ocean, monsoon and levelling fixed. All coefficients apply at every longitude.

- **Belt 95%.** Solve directly with 95% of the original belt pressure. Compare against the earlier 25% blend estimate.
- **Northward part of the belt response.** Solve belts at 95%, 90% and 80%, keep the northward difference and set the eastward difference to zero.
- **Uniform northward cut.** Scale northward flow by 90% and 80%. Leave southward flow unchanged.
- **Strong northward cut.** Remove 25% or 50% of the northward flow above 3 m/s only.

The saved baseline and 80% vectors informed the size of these steps and the 3 m/s threshold, so this is calibration on the same reference, not independent validation.

**Selection.** Keep every earlier regional, Darwin and group-mean requirement for both June–August and September–November. Extend the veto to all 72 coastal cells. No cell may lose more than 0.25 m/s of vector accuracy in either season. Northward-only arms must leave the eastward component identical in every cell. Require identical December–May hours and grid fields, tracks, Darwin baseline and earlier baseline and 80% scores. If several qualify, prefer the smallest mean regional vector error. For qualifying arms also report monthly June–November cell losses, without using them for selection. Do not move the threshold after scoring.

#### 95% belt and northward findings

**Three of eight new adjustments passed, including the direct 95% belt.** The 25% cut to northward flow above 3 m/s ranks first under the rule set before scoring, with the lowest regional error. It also has the fewest worsened coastal cells. Passing means no coastal cell loses more than 0.25 m/s. Every arm made some coastal cells slightly worse, so none would pass a rule allowing no loss at all. [Selection results](6c5/northward/selection.csv) list every missed criterion.

| Change | Regional vector error | Darwin June–August mean | Darwin September–November mean | Largest coastal loss | Coastal cells worse, June–August / September–November | Result |
|---|---:|---:|---:|---:|---:|---|
| Unchanged | 2.857 | 7.22 | 3.79 | | | Reference run |
| Belt 95% | 2.746 | 7.04 | 3.62 | 0.226 | 17 / 20 | Pass |
| Belt 95%, northward part | 2.751 | 7.11 | 3.69 | 0.151 | 13 / 16 | Pass |
| Belt 90%, northward part | 2.648 | 7.00 | 3.59 | 0.311 | 14 / 16 | Two cells |
| Belt 80%, northward part | 2.450 | 6.79 | 3.40 | 0.640 | 15 / 19 | Four cells, then one |
| Northward cut 10% | 2.587 | 6.89 | 3.61 | 0.268 | 14 / 16 | Two cells, then one |
| Northward cut 20% | 2.335 | 6.58 | 3.43 | 0.553 | 16 / 18 | Four cells, then three |
| **Above 3 m/s, cut 25%** | **2.617** | **6.81** | **3.72** | **0.147** | **5 / 2** | **Pass, ranked first** |
| Above 3 m/s, cut 50% | 2.406 | 6.43 | 3.65 | 0.293 | 7 / 3 | One cell |
| ERA5 | 0 | 2.56 | 1.94 | | | Observations |

Speeds and errors are in m/s. [Vectors](6c5/northward/vectors.csv), [Darwin hours](6c5/northward/darwin.csv) and [every coastal cell that worsened](6c5/northward/cells.csv) carry the detail.

- **The direct 95% belt matched its estimate.** It lowered northern Australian error by 0.125 and 0.098 m/s in the two seasons, equal to the earlier 25% blend. Its largest coastal loss, 0.226 at 13.75°S, 48.75°E in northern Madagascar, is close to the limit. It also shifted the wind eastward in every coastal cell, against the goal of preserving westward flow.
- **Preserving westward flow helps the coast.** At 95% strength the northward part alone gave nearly the same regional gain with a smaller largest loss. All northward-only arms left the eastward component identical in every cell.
- **Northern Madagascar and northern Peru set the limit.** Northward flow there is already near or below the reference, so a uniform cut makes it worse. Cutting only strong northward flow largely avoids Madagascar. Its largest losses are at 6.25°S, 81.25°W in northern Peru.
- **The first-ranked cut mostly helps the dry season.** Regional error fell by 0.452 m/s in June–August but by only 0.028 in September–November. The 95% belt is more even at 0.125 and 0.098.
- **Darwin stays too windy.** The first-ranked cut removes 0.40 m/s of a 4.66 m/s June–August excess. Hours below 3 m/s remain near 0.3% against 63.5% observed. Every larger cut tested broke the coastal limit elsewhere while leaving Darwin above 6.4 m/s in June–August.
- **Some open-ocean cells lose more than coastal ones.** The veto covers coasts only. Across all 1,152 cells from 0 to 20°S, the first-ranked cut lowered mean error by 0.170 and 0.049 m/s in the two seasons, but 17 and then 6 cells lost more than 0.25, up to 0.566. The northward part of the 95% belt lowered it by 0.068 and 0.055 with just 4 and 0 such cells, up to 0.266. The 95% belt lowered it by 0.039 and 0.022, with 79 and 69 such cells and a largest loss of 0.399. [Results by surface type](6c5/northward/wide.csv) were computed after selection.

**Monthly report, not used for selection.** [June–November losses](6c5/northward/monthly.csv) for the three passing arms stay below 0.25 m/s in all 72 cells. The largest are 0.222 in August for the 95% belt and 0.198 in September for the first-ranked cut.

**Owner decision · 31 December 2026.** Keep the northward part of the 95% belt as the offline candidate. The recommendation was also to stop tuning Darwin. This departs from the ranking above. Its gain is smaller but similar in both seasons, and it has the fewest large losses over the wider ocean. The cut above 3 m/s gives about twice the regional gain, nearly all in June–August. Its threshold was chosen after seeing the baseline and sits just above northern Madagascar’s 2.94 m/s, so it passes there partly by design. Every arm was scored on the same ERA5 climatology that informed its size, with no independent check.

#### Scope and reproduction of the northward trials

The 20-year track export, Darwin replay, taper, baseline and 80% fields all matched the previous run. Every December–May Darwin hour and both protected grid fields stayed identical in every arm. Two inland Andean cells gained less than 0.00002 m/s of northward flow in the belt-response arms, so that check allows 0.0001. No coastal cell gained any. The coastal checks compare seasonal and monthly mean vectors. Darwin is the only site replayed hourly. The strong-flow cut acts on the seasonal wind before moving systems are added, not on each hour. The belt arms change surface pressure alone. A belt change in the game would also alter the lower and upper pressure that steers storms. No gameplay changes, game launch or full suite.

After the tropical trial above, run from the repository root

```sh
dotnet10=/opt/homebrew/opt/dotnet@10/bin/dotnet
tool=tools/atmosphere/check_6c5/weather
"$dotnet10" build "$tool/Weather.csproj" -c Release -p:UseSharedCompilation=false
"$dotnet10" "$tool/bin/Release/net10.0/Weather.dll" northward
.local/atmosphere/1c/venv/bin/python -B -m tools.atmosphere.check_6c5.weather.northward
```

## Default Planetsmith worlds · 31 December 2026

### Planet comparison registered before scoring

**What carries over from Earth.** All model coefficients, the storm rate, the 250–1,000 km site wind taper and the northward part of the 95% belt (0–20°S, June–November) apply unchanged. The 27–37° ocean does not. Its mean temperature correction removes a bias measured on Earth’s own geography. These planets keep their own ocean, following the rule that the world wins.

**Worlds.** The two saved default exports, `11-dev` and `parity-beta`, for years 0–79. `11-dev` is recorded with default Planetsmith settings and normal sliders in the [fixtures](../STORM_FIXTURES.md). Reproduce the earlier 1,001 and 925 storms in years 0–19 first. The calibrated Real Earth run is the reference. Five edited variants (30% and 40% land, one of them warmed) are reported only as extra breadth.

**Gates on both default worlds.**

- **Safe.** Every fix finite, no equator crossings, travel below 30 m/s, peak wind no more than 100 m/s and no births within 10° of a living storm.
- **Paths differ.** Take each storm’s direction from birth to 48 hours, with poleward counted the same way in both hemispheres. The directions must be at least as spread as on Earth, measured by the length of their mean unit vector.
- **Calm and volatile places.** Sample 600 settleable land tiles within 60° on each planet and compute ten years of hourly regional wind with typhoons. On Earth, call the lowest quarter by mean speed calm and the highest quarter by P95 volatile. Each planet needs at least 10% of its sample in each group using those same two limits.

Survival, poleward reach, strength and westward share are reported without a mark, since a planet need not resemble Earth. The westward shares of 51% and 55% were already known before this registration.

**Report only.**

- Local winds at the `11-dev` sample, using its saved rain, hills and monsoon. `parity-beta` lacks those fields, so only regional wind is available there. First confirm that regional wind does not depend on them.
- One sensitivity run on each default world with Earth’s average ocean season correction by latitude and the 1.5 °C warm band fading at 27–37°, without any mean temperature correction. No adoption from this run.

**Rate and cap.** Keep the Earth rate if births per area of ocean at 8–30° fall within a third below or a half above the calibrated Earth value. Propose a yearly cap by raising the largest annual count on Earth and both default worlds by 10% and rounding up to the next ten. It is a guard against extreme worlds and should never act on ordinary ones. Propose only.

Stop at any failed gate. No Earth retuning, runtime change or game launch.

### Planet results

**Both default worlds passed every gate with Earth’s settings.** No Earth retuning is needed. [Gates](6c5/planets/gates.csv), [storms](6c5/planets/tracks.csv) and [yearly counts](6c5/planets/years.csv) cover years 0–79. Years 0–19 repeated the earlier 1,001 and 925 storms.

| World | Births/year (range) | Births per million km² of ocean at 8–30° | Direction spread, 0 widest | West at 48 h | Alive at 120 h | Past 30° | Median / largest peak m/s | Fastest travel m/s |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Calibrated Real Earth | 79.9 (66–95) | 0.601 | 0.758 | 87.8% | 58.4% | 31.3% | 32.5 / 92.9 | 20.1 |
| 11-dev | 48.9 (41–61) | 0.646 | 0.576 | 51.6% | 43.6% | 22.6% | 29.3 / 95.9 | 16.3 |
| parity-beta | 44.3 (36–55) | 0.608 | 0.650 | 55.2% | 42.3% | 21.5% | 32.2 / 95.9 | 15.9 |

- **Safe.** No crossings, spacing violations or broken fixes.
- **Paths differ.** The registered gate measures variety within one world. Storms head in more varied directions than on Earth. About half move east of their birthplace by 48 hours, and fewer last five days.
- **Birth rate.** These planets have about 55% of Earth’s tropical ocean and get 55–61% as many storms. Births per area are 1.07 and 1.01 times the offline calibrated Earth’s, or 1.10 and 1.04 times the observed 77.8 a year over the same ocean area. The same rate holds.
- **The worlds differ from each other.** Added after scoring, [track maps](6c5/planets/overlap.csv) on a 10° grid share 21% of their density between the two planets, against 93% between the two halves of one planet’s 80 years.

#### Calm and volatile places

Limits from the Earth sample are a mean of 2.15 m/s or less for calm and a P95 of 7.54 m/s or more for volatile. These are regional winds with typhoons, before local terrain. [All latitude groups](6c5/planets/places.csv).

| World | Calm sites | Volatile sites | Median mean wind m/s | Sites with a gale in ten years | Most gale hours at a site in ten years |
|---|---:|---:|---:|---:|---:|
| Real Earth | 25.0% | 25.0% | 2.77 | 9.7% | 286 |
| 11-dev | 22.3% | 19.3% | 2.96 | 2.8% | 576 |
| parity-beta | 29.8% | 23.2% | 2.69 | 4.0% | 363 |

Calm sites are mostly within 15° of the equator and volatile sites mostly beyond 45°, as on Earth. Typhoon gales reach fewer land sites than on Earth but come more often at the worst ones. [Local wind on 11-dev](6c5/planets/local.csv) ranges from a median of 2.91 m/s on flat ground to 0.92 among mountains, where 95% of hours stay below 3 m/s.

**Local terrain makes mountain colonies calm.** The gate used regional wind. Applying the same two limits to local wind on `11-dev`, added after scoring as a report only, gives a different picture. [All groups](6c5/planets/edges.csv).

| Ground on 11-dev | Sites | Calm | Volatile | Sites with a gale in ten years |
|---|---:|---:|---:|---:|
| All | 600 | 37.8% | 13.3% | 2.8% |
| Flat or small hills beside mountains | 51 | 80.4% | 0% | 7.8% |
| Flat or small hills elsewhere | 426 | 23.5% | 18.3% | 1.9% |
| Large hills | 55 | 41.8% | 3.6% | 7.3% |
| Mountains | 68 | 92.6% | 0% | 1.5% |

This comes from the shelter accepted in 6C-3, which stays frozen. Typhoon gales still reach sites beside mountains, because typhoon wind is not sheltered. There is no matching Earth sample with local terrain, so this does not show whether Earth’s mountain edges behave the same way.

#### Extra breadth and sensitivity

- **Peak wind.** Two edited variants, `11-dev` with 30% and 40% land, each had one storm slightly above 100 m/s in 80 years, at 100.5 and 100.4. They are outside the gates, but show that the planned limit on extreme results has a job to do.
- **Earth’s ocean season correction.** Applying it by latitude cut births to 43.0 and 40.8 a year and barely changed survival or direction. It brings no benefit, so these worlds should keep their own ocean.
- **Northward wind change.** Mean wind at sampled sites within 20°S changed by about −0.03 m/s with the 95% belt and taper together. There is no observed reference for a generated planet, so this shows a small effect, not an improvement.

#### Rate and cap

- **Rate.** Keep `StormRate` at 0.0678125 for every world.
- **Cap.** The registered result is **110** a year, from Earth’s largest count of 95. No default world came near it. The warmed 40% variant averaged 100 and passed 110 in 4 of 80 years, reaching 112. A cap of **120** would leave that world alone too. **Owner decision · 31 December 2026: use 120.** This departs from the registered rule and was chosen after seeing the result. Not yet in the game.

#### Limits and reproduction

Two planets are a thin sample. No saved record confirms the settings used for these full exports, though their land share fits Planetsmith’s defaults. The fixtures record covers the 50% `11-dev` save only. Also, `11-dev` and Real Earth share a weather seed. Site winds cover one ten-year period. Regional wind was confirmed not to depend on rain, dampness, distance inland or monsoon at five sites per world. Rainfall, warnings and gameplay were not tested. The fade in the checker matched the validated Python version at Darwin. The earlier northward and taper outputs still reproduce. No runtime change, game launch or full suite.

```sh
dotnet10=/opt/homebrew/opt/dotnet@10/bin/dotnet
tool=tools/atmosphere/check_6c5/weather
py=.local/atmosphere/1c/venv/bin/python
"$dotnet10" build "$tool/Weather.csproj" -c Release -p:UseSharedCompilation=false
"$py" -B -m tools.atmosphere.check_6c5.weather.planets prepare
"$dotnet10" "$tool/bin/Release/net10.0/Weather.dll" planets
"$py" -B -m tools.atmosphere.check_6c5.weather.planets
```

## Draft checker ranges · 31 December 2026

**Owner approved, 31 December 2026:** the three tropical sea rows, typhoon birth and strength reading the eased sea as well as steering, and easing the average yearly storm count from 90 toward 105 with 120 as a backstop. The land height, land temperature and rain rows are placeholders and are not approved. A [later draft](#land-height-land-temperature-and-rain--31-december-2026) replaces them. The storm track row was not put to the owner separately. No checker code is written. The ranges say which worlds are left exactly as they are. Outside them, values ease toward a limit and keep their order.

### Draft

An excess of x beyond an edge becomes x / (1 + x / w), so the change starts gently and never passes the limit, which is the edge plus or minus w. Each row uses one broad adjustment across the planet, with local differences kept on top.

| Value | Left alone | Furthest it can reach | What the edge prevents | Source of the edge |
|---|---|---|---|---|
| Mean sea temperature within 25° of the equator | up to 30 °C | 32 °C | Keeps the sea near where storm strength stops rising with warmth. Does not control the storm count | Judgement. The model’s warm-sea support tops out at a local 32 °C. ERA5 is 26.7, default Planetsmith 26.1–26.6 |
| Fall in sea temperature from the equator to 20° | 2.5 °C or more | 1.5 °C | Equator crossings | ERA5 2.51, the flattest observed case |
| Winter-to-summer range of the sea within 25° | up to 17 °C | 21 °C | Equator crossings | 1.5 times default Planetsmith’s 11.2, or about a 35° tilt |
| Storm track shift from its usual latitude | up to 16° | 20° | None found. Margin for other mods | Planetsmith’s own maximum |
| Land height | up to 6,500 m | 8,000 m | None found at double height. Strong winds at triple height | ERA5 and Real Earth 6,155 m. Placeholder |
| Land winter and summer temperature | −80 to 50 °C | −90 to 60 °C | Impossible air temperatures. Placeholder, not stressed | Saved worlds span −77 to 48 °C |
| Yearly rain on land | up to 6,000 mm | 8,000 mm | Placeholder, not stressed | `11-dev` reaches 5,222 mm |

**No edge at the cold end for typhoons.** Rain timing on cold planets is [handled separately](#land-height-land-temperature-and-rain--31-december-2026). Colder seas, a steeper fall and weaker seasons only make storms fewer or shorter-lived, apart from the crossings below. At 8 °C below default there are about 5 storms a year, and at 12 °C below there are none. That is the planet’s own character. Land share has no edge either, but it strongly affects the storm count, which is handled below.

**Limits on results.** Inputs alone cannot prevent these, so the runtime also needs three guards. The plan already asks for limits on speeds and the equator.

- **Equator.** A storm fades out before it can cross.
- **Peak wind.** Ease storm peaks near 100 m/s. The largest in any run was 101.0.
- **Yearly storm count.** The owner chose the cap of 120 as a guard for extreme worlds. These runs show that less extreme worlds reach it too. `11-dev` with 40% land passed 120 in 47 of 80 years at 30 °C and in every year at 32. One hotter temperature setting eases to about 31.3. Cutting every such world to 120 would make them all alike, against the plan’s rule. **Approved:** leave a planet’s average alone up to 90 storms a year, then ease it toward 105, thinning births evenly through the year. An average of 100 becomes 96, 133 becomes 101 and 168 becomes 103. The cap of 120 stays as a backstop. In these runs, planets averaging 80–95 a year never passed 120, and those averaging 95–106 did in 7 of 2,240 years.

**Which rules read the eased values, approved.** The plan applied easing to typhoon steering first on generated worlds. The sea-mean row does nothing unless storm birth and strength read it too. Typhoon steering, birth and strength now all read the eased copy, while everyday winds and rain keep the world’s own values until tested.

### How saved worlds fare

| World | Sea mean °C | Fall °C | Season °C | Eased |
|---|---:|---:|---:|---|
| ERA5 Earth | 26.67 | 2.51 | 1.38 | Nothing |
| Real Earth mod | 23.76 | 2.54 | 11.05 | Nothing |
| `11-dev` | 26.07 | 6.70 | 11.22 | Nothing |
| `parity-beta` | 26.64 | 7.45 | 11.15 | Nothing |
| Both at 30% and 40% land | 26.25–26.78 | 6.73–7.16 | 11.04–11.11 | Nothing |
| `parity-beta` 40% land, 4 °C warmer | 30.76 | 7.16 | 11.11 | Mean, to 30.55 |

ERA5 and Real Earth sit just inside the fall edge, by 0.01 and 0.04 °C. That is deliberate, but a small change to either input would start a very slight easing.

RimWorld’s temperature setting moves Planetsmith’s equator 7 °C a step. One step hotter gives a sea mean near 33 °C, eased to about 31.3. One step colder is left alone. Planetsmith’s own +20 °C slider would ease from 46 to about 31.8. Its tilt and season sliders can push the range far past 17, and these ease below 21.

### Evidence

A [20-year sweep](6c5/ranges/stress.csv) changed one value at a time on both default worlds. It was too short for rare events and both worlds are about 60% land. The edges were therefore checked over 80 years on six worlds with 34–70% ocean: [first points](6c5/ranges/edges80.csv), [limits](6c5/ranges/limits80.csv), [corners](6c5/ranges/box80.csv) and [eased end points](6c5/ranges/eased80.csv). Later points were chosen after seeing earlier results, so this is exploration and not a registered test.

- **Warmth sets the storm count, together with ocean area.** With default fall and seasons:

| Sea mean | `11-dev`, 34% ocean: average, most | `parity-beta`, 39%: average, most | Four worlds with 60–70% ocean: average | Years over 120, of 320 |
|---|---:|---:|---:|---:|
| 28 °C | 62, 77 | 53, 65 | 78–110 | 6 |
| 30 °C | 77, 94 | 65, 79 | 95–133 | 124 |
| 32 °C | 88, 101 | 75, 92 | 109–152 | 200 |
| 34 °C | 99, 115 | 83, 96 | 120–168 | 278 |

- **Crossings are rare inside the ranges.** Twelve among about 756,000 storms. Eleven came with almost no seasons and a sea at 30 °C. ERA5 Earth has equally weak seasons at 26.7 °C and had none in 80 years. Outside the ranges, a flat tropical sea gave 69 in 454,000 storms and a 28 °C season gave 34 in 174,000. At the points that easing can reach, a 1.5 °C fall gave one crossing with normal seasons and three with 32 °C seas and a 21 °C range, across six worlds. The equator guard is still needed. A planet without tilt but otherwise default had none and 22–52 storms a year.
- **Peak wind does not depend on the ranges.** Storms just over 100 m/s appeared on ocean-heavy worlds throughout. None did on the two default worlds inside the ranges.
- **Travel speed was never close to unsafe.** The fastest was 24.3 m/s against the 30 m/s limit.
- **Mountains.** Doubling land height raised the strongest regional surface wind on `11-dev` from 15.5 to 16.6 m/s. Tripling it gave 24.8.

### Land share

Planetsmith’s land target of 40% is off by default, so RimWorld decides. The 59–65% land on the two saved worlds fits default settings but does not confirm them, so that item stays open. A player who switches the target on gets a much wetter planet, as in the 30% and 40% variants.

### Limits and reproduction

The runs changed the whole planet at once, winds included. They show where trouble starts, not that easing only the typhoon inputs removes it. Rain, dampness and monsoon inputs were not stressed. Neither were land temperatures apart from sea ones, land shares outside 30–65%, or a planet with several edges crossed beyond the listed points. The easing formula itself, map edges and loading cost are untested. Vanilla and other planet mods wait for the next release. Release checker clean. No runtime change, game launch or full suite.

```sh
"$dotnet10" build "$tool/Weather.csproj" -c Release -p:UseSharedCompilation=false
for part in sweep edges limits box eased; do "$dotnet10" "$tool/bin/Release/net10.0/Weather.dll" stress $part; done
```

## Offline easing · 31 December 2026

### Registered before the run

**Two measurements came first.** They shaped the design.

- The calibrated Earth input, `Ocean("shelf-partial", 27)`, has a fall of 1.26 °C. That is outside the approved edge of 2.5 and past its limit of 1.5. ERA5 (2.51) and Real Earth (2.54) are inside. The checker therefore reads a world’s supplied values, and the Earth-only ocean correction must come after it. The calibrated Earth had no crossings in 80 years, so 2.5 is a cautious edge and not the point where storms fail.
- Birth chances alone predict the yearly count poorly. Over 240 saved cases a power fit had errors up to 28%, because the share of tries that become storms runs from about 0.31 to 0.45 between worlds. Count easing therefore measures years 0–19, which the game already works out on load.

**Method.**

1. Measure the sea within 25° for mean, fall and seasonal range. Ease each beyond its edge with x / (1 + x / w), using the approved rows.
2. If nothing is outside, pass the same input through without copying it. Otherwise change the season, then the fall, then the mean on a private copy, with the same shapes as the stress runs.
3. Build typhoon winds, sea, births and tracks from the copy. Passing lows near typhoons still come from the planet’s own winds, so that they match the weather a colony sees.
4. Average storms over years 0–19. Above 90, ease toward 105 and scale every birth chance by the same factor.
5. Guards. A storm about to cross the equator fades over its last day and ends there. Peaks above 96 m/s ease toward 100. No year takes more than 120 births. Since 6B-2 the limits do not apply to the typhoon settings' [Unlimited steps](6b2-storm-settings.md#as-built--31-december-2026).

**Worlds.** Untouched set: ERA5, Real Earth, both default Planetsmith worlds and their 30% and 40% land variants. Extreme set, on the six Planetsmith inputs: seas 7, 14 and 20 °C warmer, season range 3 and 4 times, no fall, and 14 °C warmer with 3 times the season and no fall. Eighty years each.

**Pass marks.**

- **Untouched.** Same input object, factor 1, and tracks identical to a run without the checker, over 80 years with guards on. Those with saved tracks must match the files.
- **Arithmetic.** Each eased world’s measured mean, fall and range match the formula within 0.01 °C.
- **Safe.** No nonfinite values or crossings, travel below 30 m/s, peaks at or below 100 m/s, no year over 120. Report how often each guard acted. If guards act on more than 1 storm in 1,000, the easing is not doing its job.
- **Count.** The 80-year average is within 5% of its target.
- **Order.** Hotter inputs keep hotter seas and higher count targets. Realised averages are reported only, because the targets are closer together than sampling noise.
- **Evenness.** No ten-day block’s share of births moves by more than 2 percentage points when births are thinned.
- **No edges.** Between neighbouring 2.5° cells the adjustment to the annual sea temperature changes by less than 1 °C. The zonal mean sea never becomes warmer toward the pole where it was not before.
- **Cost.** Report the extra loading time. The owner accepts up to 15 s in all.

### First run and one correction

The [first run](6c5/easing/results-first.csv) failed two marks.

- **Count.** Scaling chances by target over measured was too weak. Fewer storms cool less sea and get in each other’s way less, so the count falls more slowly than the chances. The worst world came back to 120 a year and the backstop refused 2,850 births, shifting one ten-day block by 11 points. The factor is now tried once and corrected from the count it gives, still using years 0–19.
- **Untouched.** The peak guard began at 96 m/s and changed a few storms on all four land variants. It now begins at 98, still easing toward 100.

These are changes made after seeing results. The final run below uses both.

### Results

[All 50 cases](6c5/easing/results.csv). Three marks are missed in small ways and the rest pass.

| Mark | Result |
|---|---|
| Untouched | **Pass for ERA5, Real Earth, both default worlds and `parity-beta-earth30`.** Every storm identical over 80 years. **Miss for three land variants.** Their inputs and counts are untouched, but the peak guard lowered 2 storms on each. Two of them exceeded 100 m/s, so this mark and the peak mark could not both pass |
| Arithmetic | Pass. Largest error below 0.0001 °C |
| Safe | Pass. No crossings, fastest travel 23.9 m/s, highest peak 99.1 m/s, no year over 120 |
| Count | Pass. Within 1.7% of target on all thinned worlds |
| Order | Pass. Seas 7, 14 and 20 °C warmer keep rising in eased warmth and in target count on every world. Realised averages also rise on the two worlds that needed no thinning. On the four thinned worlds they sit within 1 storm of each other, too close to tell apart |
| Guard use | **Miss on 2 of 50.** The most extreme mix on `11-dev` with 30% and 40% land needed guards for 12 of 8,270 and 9 of 8,177 storms, 1.5 and 1.1 in 1,000 against a limit of 1. Nearly all were peak winds |
| Evenness | **Miss on 2 of 42.** The most extreme mix on the two `11-dev` variants shifts a ten-day block by 2.3 and 2.6 points against a limit of 2 |
| No edges | Pass. Largest step between neighbouring sea cells 0.94 °C, close to the limit of 1. No new poleward warming |
| Cost | Rough only. 4–7 s for thinned worlds and 2–4 s for others, including the usual storms, with eight worlds running at once |

**Easing the typhoon inputs alone is enough.** Without it, 18 of the 42 extreme cases had at least one crossing, up to 56 in 80 years. With it, only two storms in all those runs needed the equator guard. The backstop refused two births.

| World, 80 years | Before: storms a year | After | Busiest year after |
|---|---:|---:|---:|
| `11-dev`, 7 °C warmer | 96 | 86 | 101 |
| `parity-beta`, 7 °C warmer | 80 | 71 | 85 |
| `11-dev` 40% land, 7 °C warmer | 153 | 100 | 117 |
| `11-dev` 30% land, everything extreme | 223 | 103 | 120 |

**Map.** [One extreme world before and after](6c5/easing/extreme-world.png): sea on top, typhoon tracks in the middle, the change at the bottom left. The change is smooth bands of latitude with no jump at coasts. The same seas stay stormy and quiet ones stay quiet.

### Limits and reproduction

The placeholder rows are not included. Passing lows around typhoons use the planet’s own winds, but typhoon steering uses the eased ones, so on an eased world a typhoon’s path can differ a little from the wind shown on the map. Site weather on eased worlds, warnings, forecasts, saves and real loading time were not tested. The easing measures the sea pattern from ocean tiles only. A planet with little or no tropical ocean needs a fallback, not yet written. No runtime change, game launch or full suite.

```sh
"$py" -B -c "from tools.atmosphere.check_6c5.weather.prepare import storm_variant as f; f()"
"$dotnet10" build "$tool/Weather.csproj" -c Release -p:UseSharedCompilation=false
"$dotnet10" "$tool/bin/Release/net10.0/Weather.dll" easing
"$py" -B -m tools.atmosphere.check_6c5.weather.easing_map
```

## Land height, land temperature and rain · 31 December 2026

**Owner approved, 31 December 2026:** drop the three ranges and add the rain timing rule for cold planets. This replaces the three placeholder rows. No checker code in the game.

| Value | Placeholder | New draft | Why |
|---|---|---|---|
| Land height | 6,500 m, at most 8,000 | **No range** | Colony winds were unchanged at double height, near 11,900 m for the tallest tile. A tested range of 8,000 to 10,000 m helped little |
| Yearly rain on land | 6,000 mm, at most 8,000 | **No range** | Totals held up to 24,190 mm, with more downpours. The rain rules already stop at 100 mm an hour. The placeholder would have changed Real Earth, whose wettest tile has 7,863 mm |
| Land temperature | −80 to 50 °C, at most −90 to 60 | **No range** | Warmer planets and Planetsmith’s full mountain-cooling slider caused no trouble. Easing the temperature used for rain or snow could make snow fall on a day the game shows as warm |
| **New: rain timing on cold planets** | – | When the mean sea within 25° is below 18 °C, only the timing of rain reads a milder planet, never milder than 18 and approaching 16 °C for the coldest | Without it, some colonies get no rain or snow at all |

ERA5 Earth (26.7), Real Earth (23.8) and all saved Planetsmith worlds (26.1–30.8) are above 18 °C. None of them changes.

### What the runs did

Four years of hourly weather with typhoons at 200 `11-dev` colony sites, spread over the planet. Separate runs changed [land alone](6c5/easing/sites-land.csv) and the [whole planet](6c5/easing/sites-planet.csv), then [tried the draft](6c5/easing/sites-eased.csv) and [mountain cooling](6c5/easing/sites-cooling.csv). No pass marks were registered, because the aim was to find where things break. The timing rule was chosen after seeing the results.

**Cold planets lose their rain.** Away from the poles the model times rain mostly by daytime heat, since few fronts reach there. When that heat is gone, dry inland places have almost no wet hours and wet places pour out the year in a few.

| Planet | Tropical sea | Sites with under half their rain: now, with draft | Sites with 60 mm in an hour: now, with draft |
|---|---:|---:|---:|
| `11-dev` as saved | 26.1 °C | 0, 0 | 0, 0 |
| Temperature setting one step colder | 18.7 | 0, 0 | 0, 0 |
| Two steps colder | 11.2 | 11, 1 | 1, 0 |
| Three steps colder | 3.8 | 23, 2 | 50, 0 |
| 10 °C colder | 16.1 | 1, 1 | 0, 0 |
| 15 °C colder | 11.1 | 9, 1 | 0, 0 |
| 30 °C colder | −3.9 | 33, 1 | 54, 0 |

One dry site or two still get well under half. Snow and rain are decided by the true temperature, so these planets stay as snowy as they should be. Cold planets still have few or no typhoons, as approved.

**Heat.** Planets 10 to 30 °C warmer kept their rain at every site, with no errors.

**Land against sea.** What does cause trouble is land much hotter or colder than its own sea. The strongest regional wind, 15.5 m/s as saved, reached 19.3 with land 10 °C colder, 23.4 at 20 and 32.4 at 40, where a colony saw 40.7 m/s without a typhoon. Land 20 and 40 °C hotter gave 19.8 and 28.0. Land 20 °C colder also left 14 sites short of rain, and the new timing rule would not catch that, because it looks at the sea. No Planetsmith setting tested makes such a planet. Its mountain-cooling slider, from none to double, gave 14.6 to 16.7 m/s and no short sites. Other planet mods might, so check land against sea when their ranges are set for the next release.

**Height.** With mountains cooled as Planetsmith does, the strongest regional surface wind was 15.5 m/s as saved, 14.4 at 1.5 times, 20.1 at double and 29.6 at triple height. A range of 8,000 to 10,000 m brought the last two only to 19.3 and 23.6. Average colony wind was the same at double height and 5% higher at triple. Such a range would also ease each tall tile alone, against the rule to ease broad patterns, and would change everyday winds. It is not worth adding.

**Height matters less than expected.** The owner asked for the land model to be reviewed in a [later release](6-release-plan.md#not-in-this-release). This run does not show that height has no effect. It compares averages over 200 sites, of which 138 are flat and half lie below about 410 m.

**Rain.** At 1.75 times, 1 of 200 sites passed 60 mm in an hour. At 3.5 times, 86 did. Planetsmith’s highest rainfall setting with its slider at the top gives 3.5 times. Such planets have violent downpours, but keep at least 91% of their yearly total and have no more wet hours than before. That is the planet the player chose. At a quarter of normal rain, one site received 44% of its already small total.

### Limits and reproduction

One planet only. Sites on ice-free lowland, coast and mountains are included, but no other mod’s worlds. The cold trial shifted one copy of the whole planet to stand in for the rain rules alone. The real rule must keep everyday winds on true values. A drier year than the world says can already happen on normal worlds: the lowest saved site got 68% over these four years, partly because rain is set aside for typhoons that did not come. Clouds, sky text, floods and gameplay on eased planets were not tested. Offline Release checker clean. No runtime change, game launch or full suite.

```sh
for part in land planet eased cooling; do "$dotnet10" "$tool/bin/Release/net10.0/Weather.dll" sites $part; done
```

## The check in the game · 31 December 2026

The approved rules now run in the game, in [PlanetCheck.cs](../../src/Climate/PlanetCheck.cs). Every 1.2 planet passes through it on loading and on the landing screen. Offline comparisons that build a world directly still skip it. The offline tool now calls the same code, so there is one version of the rules.

| Check | Result |
|---|---|
| Same as offline | All 50 cases in [results.csv](6c5/easing/results.csv) match in every column except time |
| Rounding | The game rounds temperatures as a save does. All eight saved worlds stay [inside every range](6c5/easing/rounded.csv), Real Earth and ERA5 included |
| Rain timing on cold planets | New code, not the stand-in copy. Sites short of rain repeat the approved figures: 11 to 1 at two steps colder, 23 to 2 at three, 33 to 1 at 30 °C colder. Regional winds are untouched and average colony wind is within 0.01 m/s of the same cold planet without the rule. The wettest site’s wet hours differ from the trial by up to 3 points. [New run](6c5/easing/sites-timing-game.csv). `sites eased` now makes this file, and the committed `sites-eased.csv` stays as the first trial |
| Little or no tropical sea | The sea ranges and rain timing are skipped below 2% sea in the tropics. That limit is judgement. Storm count easing and safety limits still apply |
| Forecasts and clouds | A preview reads the same rain timing as the colony |
| In the game | [One scenario](../../Mod/Pickle/Features/planet-page.feature), windowed, passed 1/1 twice (`pickle-_06b7fp_`, then `pickle-s5ukwmth` after text fixes). The 50% `11-dev` save was left unchanged. About 2.5 s to load with three colonies, against the 15 s limit |

**A bug found on the way.** A made-up test planet without tropical sea stopped the ocean current step with an error, so the game would have fallen back to 1.1 weather. The solver now returns no current when there is almost nothing to drive one. All 50 offline cases were run again after the fix and still match.

**Your planet.** A new page in the mod settings gives a one-line verdict, says in plain words what was adjusted and why, shows wind, lows and typhoons beside Earth’s, and lists how the weather is made. A button copies an English report for support: versions, seed, coverage, sea values before and after, storm counts, safety limits used, load time and each colony’s climate. If 1.2 could not run, the page and report give the reason. It holds no colony or colonist names.

**Wording and everyday wind, owner’s review.** The owner liked the page but found “typhoons feel” unclear and asked why it covered only typhoons. It now says typhoons are *calculated as if* the sea were a given temperature, and the column is “Calculated with”. The check adjusts typhoons, and rain timing on very cold planets, so everyday wind and lows had been left out. They now have their own section and are described, never adjusted: average wind on land, in calm and windy regions (the calmest and windiest tenth of places), and lows passing a place in a year. [PlanetWinds.cs](../../src/Climate/PlanetWinds.cs) samples four years at 100 to 200 land places without typhoons or shelter from hills, in about 0.2 s. Earth’s wind and lows are what the mod makes from ERA5, averaged over eight seeds. Earth’s 78 typhoons are observed. [All worlds](6c5/easing/page.csv). Seen in a windowed run (`pickle-e0fzq2bv`). The sample was then limited to generated tiles, checked in the console only.

**Not tested.** The page on the landing screen, while still loading, after a failure and with API only. Loading time for a thinned world in the game (4 to 10 s offline with eight running at once). Real Earth and other planet mods in the game. The line about left-out typhoons, since neither test planet had enough. The 1.2 report does not list Planetsmith’s sliders or other mods, and has no planet numbers when 1.2 could not run. Warnings and floods on an eased world in play. English text only, so Japanese and Chinese wait for 6B-2.

**Not included.** The 27–37° ocean is still an offline candidate. The northward belt change and the outer fade [followed later the same day](#northward-belt-change-and-outer-wind-fade-in-the-game--31-december-2026). The storm track row was never approved. Sea adjustments leave no edge offline, but the world map in the game was not compared. The owner chose to skip that look for now.

The finished 6C-4 trial tool (`trial_6c4b`) replaces two storm files with its own copies and no longer builds against the current code. Use commit `c22f3ec` to repeat it. `parity_4a` and `study_6c3` still build.

```sh
"$dotnet10" tests/Climate.Tests/bin/Release/net10.0/LocalWeather.Climate.Tests.dll planet-check
```

## Northward belt change and outer wind fade in the game · 31 December 2026

**Owner decision.** Add both changes that passed offline. The 27–37° ocean stays out, because it corrects Earth’s own geography.

**Before building.** The game must repeat the arms that were scored, so the marks are parity with their saved exports, not new scores.

- **Belt change.** Keep it as a separate northward field for days 20 and 35 and add it by the hour in the June–November window. `Dates` stays as it was, so storms, moving systems, sea temperature and rain cannot change. Darwin’s hourly local wind must equal the `beltnorth95` column to rounding. One intended difference: the trial skipped hours too calm to have a direction and the game does not.
- **Outer fade.** Apply it to a storm’s wind at a place only. The wind curve behind pressure and rain, the edge behind cloud and floods, and the map circle keep the old shape. Each storm hour must equal `Tapered()` of the saved wind. Expect 908, 826 and 900 hours at 12 m/s or more in years 0–9, 60–69 and 70–79, with gale hours unchanged at 360, 321 and 325.
- **Locks.** December–May everyday wind, places outside 0–20°S, rain, cloud, temperature and tracks identical to `07799ab`. Gales and warnings of strong typhoons unchanged.
- **Report.** Typhoon hours and warning times at Numazu, Miami and Darwin, and loading time.

### Result

**Both match the scored trials, and every lock held.** [Site results](6c5/game/sites.csv), [every storm visit](6c5/game/visits.csv).

- **Belt change.** All 4,608 saved cells and Darwin’s 14,400 hours agree with `beltnorth95` to rounding. In the 254 hours without a direction the local wind also agrees within 0.0005 m/s.
- **Outer fade.** Every storm hour at the 18 sites equals the trial. Hours at 12 m/s or more fell from 1,425 to 908 in years 0–9 and from 2,594 to 1,726 in years 60–79 (826 and 900 together). Gale hours are unchanged, at 362 and 647. The earlier 360 and 646 used 17.5 m/s instead of 34 kt.
- **Locks.** The 20-year track export is identical byte for byte. December–May wind, sites outside 0–20°S, ordinary rain, cloud and pressure are unchanged. Winds of 34 kt or more are untouched, so strong typhoon warnings stay the same.

**Weaker storms arrive later and some no longer count.** Over 30 years a place counts as inside a typhoon from its first storm wind or real rain, and the warning comes 12 hours before.

| Site | Storm visits before | No longer counted | Start later | Average delay of those |
|---|---:|---:|---:|---:|
| Numazu | 71 | 2 | 20 | 14 h |
| Miami | 54 | 0 | 3 | 3 h |
| Darwin | 13 | 0 | 0 | – |
| All 18 | 243 | 10 | 33 | 13 h |

The longest delay is 39 hours. Two visits start earlier, both at Numazu, not traced. Typhoon hours fell from 3,552 to 3,219 and from 5,807 to 5,305.

**The game.** `planet-check`, `typhoon-passage`, `typhoon-approach` and `typhoon-flood` passed. One windowed run passed (`pickle-dtrum78c`). Loading took 2.4 s with three colonies, as before. The Earth numbers on the settings page did not move at one decimal.

**Known limits.** The world map circle still marks the old, wider edge, so faint outer wind stops before it. Both changes were scored on the 27–37° ocean, which is not in the game. Darwin’s dry season stays too windy. Warnings and the storm preview were not watched in the game with a passing typhoon. No full suite.

**Reproduce.** `Weather.dll game` compares with the saved `taper`, `validation` and `northward` exports. Make those with commit `07799ab`: the older trial commands would now apply the changes twice. `parity_4a` and `study_6c3` still build.

## Real Earth cannot run 1.2 weather yet · 31 December 2026

The owner approved adding the 27–37° ocean for Real Earth planets. Reading the code first showed that it would never run, so nothing was built.

- **No Planetsmith climate.** The Real Earth preset (`primor.realearth`) saves its own terrain. For such presets Planetsmith 2.3.1 [stands aside](https://github.com/aspctt/planetsmith/blob/bfeb7170ea2f12d549889dda9b60cb5241dbd32e/src/Patches/Patch_WorldGenStep_Terrain.cs) and never stores its climate fields. [Our reader](../../src/Game/PlanetsmithWorldTiles.cs) needs them and stops with “this world has no Planetsmith climate”. The colony falls back from 1.2, and 1.1 reads the same fields.
- **The offline runs hid this.** They read the preset’s files directly and filled missing seasons with an assumed formula. Every Real Earth result on this page is offline. The [December 25 review](../DYNAMIC_WIND_PROPOSAL.md#real-earth-worldbuilder-compatibility) had already noted that live support was untested.
- **It is more than a latitude band.** It starts from sea temperatures moved 85% toward ERA5 region by region, then blends the seasons and adds 1.5 °C between 10° and 37°. The game would need a small ERA5 table with attribution.

**What live support needs.** Seasonal temperatures, yearly rain, dampness, distance inland, monsoon strength and a storm track from the preset’s own data. Then a way to recognise the planet, the ERA5 table and the correction, applied after the check. That is an adapter for a planet without Planetsmith’s climate, which the owner has placed in the standalone release.

This comes from reading code. No Real Earth world was launched. The calibration itself is unaffected: it used Earth to choose rules that every planet shares.

**Confirmed in the game · 31 December 2026.** The owner asked for a run with Harmony, Vanilla Expanded Framework, Worldbuilder, Planetsmith 2.3.1, Real Earth and Local Weather. [real-earth.feature](../../Mod/Pickle/Features/real-earth.feature), windowed, `pickle-jrbo08h8`, 1/1, no errors logged. Colony near Numazu on the saved planet (590,492 tiles, 478 bases at real towns).

- Planetsmith logs “A Worldbuilder preset with saved terrain is loading; leaving the planet as stored”. Its climate cache is not valid.
- 1.2 does not start: “this world has no Planetsmith climate”. The player is told the game will use 1.1 weather instead.
- 1.1 has no climate there either: no reading at Numazu, Naha, Miami, London or Singapore, and no typhoons in ten years at any of them. The Weather tab shows temperatures, with “No estimate” for wind and rain.
- Real Earth’s own temperatures and seasons work. Two summer days were clear, 21.5 to 34.7 °C.
- The first launch (`pickle-w5c4hlq2`) says nothing about Real Earth. The test chose the preset too early and got an ordinary Planetsmith planet.
- Not checked: other mods, saving and loading, and longer play.

**Owner decision · 31 December 2026.** Real Earth support and the 27–37° ocean go to the standalone release. 6C-5 is closed.
