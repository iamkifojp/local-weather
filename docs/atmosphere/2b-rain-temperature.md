# 2B · Rain timing and daily temperatures

## Registration · 27 December 2026 · Codex

2A replay cleared in 4d96d4f. No open PRs or listed CI runs. Prior accepted limits and policy skips unchanged. Offline only. Use the exact [2A inputs and controls](2a-systems-and-fronts.md), no reserved worlds. Preserve SC+M2+I, FZ and blend_bounded at moderate pacing. Relative wind to m/s multipliers 3.792324, 5.871622 and 23.193407 from 1E (full precision in runner). All directions from, system motion toward. Calm below 0.08 relative units has no bearing.

### Calibration

No complete annual mm in the 11g exports. ClimatePass sets rainfall, then moisture advection and orography modify it. Read final SurfaceTile.rainfall in mm/year. One windowed Pickle-only export (pickle-0lwshsvd, 1/1, exit 0), no colony, no assertions. Vanilla reported no ordinary content in the temporary Pickle-only mod. Pickle discovered and executed its step. No second launch. Under ignored .local/atmosphere/2b keep Budget.cs, Budget.csproj, profile/Config, reports, the TSVs and join.json. Game 1.7.5041, all DLC, Harmony, Planetsmith, settlements addon, RimLogging and Pickle. Plain world first, then load Earth-like planet's normal elevation patch in process for 40% default and 30% with Planetsmith sea-level control. Seed local-weather-11-dev, Rand 5122, 100% coverage, normal settings. The raw reader joins by exact configuration and tile ID. All three sets of 590,492 matched coordinates (three decimals), land mask and rounded metres, no missing annual amounts. No inversion of aridity. Hilliness, monsoon, coastal anomaly and rain shadow supplied. New level 3 dependency for timing is monsoon strength. Retain 2A site choices even for mountainous or impassable tiles.

Run `python3 -B -m tools.atmosphere.budget_2b` on saved data, then `python3 -B -m tools.atmosphere.run_2b` once. Python 3.14.8 and NumPy 2.5.5. SHA-256 in world order 11-dev, earth30, earth40 followed by site lock and code.

```
2a9886d42cdaa6139a6f1eb3e32ba8a36f31e11445a3826242c1e76fbb5f6bee  .local/11g-typhoon/full-local-weather-11-dev.tsv
37678b47416f2b17f3301c0e30f040302d30800a240580107583ff35bee68f31  .local/11g-typhoon/full-local-weather-11-dev-earth30.tsv
28c7d7c3a4e51581d5f6021c0b9d76f47ab83b6cb7955cc183bae8cc430d99da  .local/11g-typhoon/full-local-weather-11-dev-earth40.tsv
3c3cf88a6b1f047ba208ed7d2b51f5ab3641ad19c552fd4e405df83182c01ad1  .local/atmosphere/2b/11-dev.tsv
ac06bc4015063b880cfe8c3cd07f6fdbe43acbd58d07e5e392a37b178e868b81  .local/atmosphere/2b/11-dev-earth30.tsv
1e6cea36cdeedaed1d1b960c2633a33045b203be97f87ac19630cc2a9f058aa1  .local/atmosphere/2b/11-dev-earth40.tsv
5bc0ba60f03b4fbb38096702292568372fb036a9ea427ef9bff0b9cc2707ef8b  .local/atmosphere/2a/pre_registration/locked_sites.json
80a579bdc29f925ad174bc97a9bb3e2d75573ef9097ab397f9daf1d5dfb66c30  tools/atmosphere/contract.py
eaa5e5fdd592f09776600a0ba9a6388d17d1c8dd07b5467f79f95fd8241056c0  tools/atmosphere/budget_2b.py
8535222d2ddcb34064659725610a71ed92da0cda814b9c93588b3c6fbc5e155d  tools/atmosphere/run_2b.py
e7ca77334ba4d6ccc857c5fc62ef12a5349014c6aee7ffe95429cd26aea1d2c5  tools/atmosphere/trace_2b.py
247e1834261f00c825d989aa3e59764e29466a26c6c06f4efd2da06cf2017d06  tools/atmosphere/weather_2b.py
```

### First pass rules

- Score absolute hours [0,4320) including prior births. Cold, shuffled (seed 7) and switched replay of the 11-dev coast, identical IDs and phases, exact numeric except shuffled tolerance 1e-6. Publish full ledgers, primary windows [15,25) and [55,65), first supplements for quiet primary windows, first wet and dry frontal examples within two hours with matching primary system throughout.
- Six upwind 2.5° samples along local 850 flow. Use nearest saved ocean date, 3×3 ocean-weighted mean with residual limited to ±2°C, 14% land drying per step, ridge depletion up to 65%. A smooth two-wave disturbance modulates convection and monsoon surges. Combine independent lift contributions by complement product. Eligibility requires lift × √moisture above 0.14 + 0.12 × dryness. One weight per hour. No veto. Test ±12% exposure by mirrored rainfall across the highest nearby ridge. Only retain if wet arrival counts align better on wetter slopes with dry crossings preserved. Reweighting alone cannot establish that, so keep diagnostic results separate.
- Scale annual weight once, zero exact, positive without eligible hours fails. Require error ≤1%, no hour over 100 mm or 10% of annual supply (design guardrails for a compressed year). Dry means zero. Compare each desert with its world's tropical moist site by wet hours each year. Both locked monsoon controls must exceed 50% raw and scaled in local warm half, NH [5,35), SH complement. Report 10% and 90% accumulation dates from local summer-centred years, wrapping within each scored year, and longest in-year dry run in hours.
- Daily solar range 3–26°C, maximum 15 local, modulated by latitude, season, continentality, aridity, moisture, lift and speed. Front transitions span four hours with 14 h relaxation, combined air effect limited to ±6°C. Rain cooling up to 3°C. Remove a continuous piecewise linear baseline fitted to each 15-day mean. Require ≤0.1°C drift each block. Snow at or below 0°C, rain above, using the same corrected temperature. No inferred cloud layers.
- Diagnostic masks in trace_2b.py. Compare days 5/20/35/50, ocean fraction >0.5 at 10–25° for trades. Earth uses verified 1B inputs and cached seasonal ERA5 winds only. Daily flux and migration are model proxies. No daily observational claims. First miss goes to owner before any correction.

## First pass · b2d9f88 · stopped for owner review

The registered command completed in 26.44 s. **79 of 81 site-years passed.** No corrections or retries. The two misses are concentration failures in year 1. Both peaks came from fronts. A single multiplier preserved a disproportionate share of the year's raw weight in one hour.

| World | Tile | Hour | Wet hours | Annual mm | Peak mm | Annual share | Scale |
|---|---:|---:|---:|---:|---:|---:|---:|
| 11-dev | 453134 | 251 | 48 | 91.72 | 10.75 | 11.72% | 408.37 |
| 11-dev-earth40 | 492212 | 241 | 46 | 112.35 | 26.27 | 23.39% | 492.29 |

All budgets matched within 9.1e-13 mm, with no unallocated site or newly wet hour. No natural zero budget occurred. Synthetic zero stayed zero. All seasonal means stayed within 1.5e-15°C by construction. Exact cold and world-switch replay and shuffled tolerance checks passed on the coast. The model uses a full three-year window for centring. Independent short-window temperature queries remain unverified. No live gameplay, map simulation, cloud model or full regression run.

### What the daily range looks like

Mean of local-day maximum minus minimum for the 179 complete local days in each 11-dev ledger, grouped by local noon season. Includes fronts and rain cooling. These are model outputs, without observational calibration.

| Tile | Cold half °C | Warm half °C |
|---|---:|---:|
| Coast 452264 | 10.2 | 13.2 |
| Interior 22264 | 11.7 | 15.2 |
| Desert 453134 | 19.1 | 23.0 |
| Tropical 576049 | 5.1 | 4.1 |

A wetter summer can suppress daytime warming enough to narrow the range. A wet day can still have a wider range than a dry winter day. The provisional moisture and lift terms do not model actual cloud cover.

### Rain timing

Raw and final hours, dry spells and accumulation dates agree in all 81 cases. Each entry gives years 1, 2 and 3. Warm shares are rounded percentages for both series. A smaller retreat date than onset crosses day zero.

| World | Control | Warm % | Wet h | Longest dry h | Onset day | Retreat day |
|---|---|---|---|---|---|---|
| 11-dev | N | 75/77/76 | 1004/1032/1016 | 17/16/16 | 2.7/3.3/3.3 | 36.3/35.4/35.4 |
| 11-dev | S | 85/85/84 | 1164/1163/1185 | 16/17/15 | 37.0/36.3/36.0 | 2.9/2.7/2.7 |
| earth30 | N | 70/66/66 | 1064/1069/1070 | 16/15/16 | 59.3/58.3/59.3 | 39.3/41.3/41.3 |
| earth30 | S | 78/79/77 | 1158/1112/1114 | 19/17/19 | 32.9/32.1/33.5 | 3.2/2.1/4.0 |
| earth40 | N | 78/79/78 | 1066/1078/1062 | 16/16/16 | 3.3/4.8/4.3 | 35.3/35.2/35.1 |
| earth40 | S | 78/79/77 | 1076/1034/1040 | 51/64/40 | 33.1/33.5/33.9 | 5.6/2.2/4.2 |

The warm half reverses as required. Seasonal totals conceal persistent drizzle risk. Five monsoon sites never went 20 consecutive hours dry within any scored year. Both earth variants recorded rain on all 180 calendar days at the island, with convection dominant for 1,823 wet hours on earth30. The daytime instability term can trigger even with modest forcing. Desert wet hours per year averaged 39/102/49 versus 944/828/986 at the tropical controls, passing all nine pairs.

| First qualifying front | Absolute h | 850 from | Moisture | Lift | Air °C | Cooling °C | Temperature °C | Phase | mm |
|---|---:|---:|---:|---:|---:|---:|---:|---|---:|
| earth40 slope | 79 | 299° | .61 | .80 | +.66 | −1.76 | −7.84 | snow | 2.57 |
| 11-dev coast | 3748 | 278° | .30 | .36 | +2.00 | 0 | 8.29 | none | 0 |

Over ±2 hours the wet crossing cooled from −4.22 to −10.12°C and the dry one from 14.33 to 4.05°C. The dry crossing remained below the moisture and lift threshold.

### Flow and exposure

Daily transects use the model's lower-level pressure and wind. Flux is a dimensionless imported moisture proxy before local recycling. On Earth the day 20 equatorial wind comes from 153° versus 238° in the nearest ERA5 cell, a directional error despite high flux (.84). Arabian Sea and Bengal gradients of .46 and .65 hPa/degree drive 9.79 and 12.23 m/s from 251° and 255°, versus 266° and 246° observed. Day 50 reverses to 74° and 76° with speeds of 6.27 and 4.59 m/s. Arabian and Bengal sea estimates move from 26.1/24.5°C to 19.4/18.8°C.

- South, central and north India day 20 flux falls from 1.00 to .62 to zero. Central India reaches .5 on day 13 and drops below on day 26. At 27°N the weak 0.92 m/s northwesterly and bounded fetch miss the ocean. This is a supply limit, with the model bearing within 14° of the reference.
- Day 50 Timor Sea flux .69 reaches .60 in northern Australia and zero in the interior. Northern Australia crosses .5 on day 45 and falls below on day 55. Its wind is from 288° versus 190° observed. The interior's day 20 wind is also reversed. These are model transport windows, without observed daily rain onset data.
- Along 11-dev's northern transect the .5 supply contour reaches 8° on day 20 and only the equator on day 50. In the south it reaches 16° on day 50. At the earth30 northern control and both earth variant southern controls, imported supply is higher in the cold half at the two solstices. The seasonal surge and recycling terms can overcome that signal. Passing the rainfall test alone cannot verify rain-belt migration.
- Winter ocean 850 p95 in m/s (N/S) is 8.21/7.91 on Earth versus 8.70/8.02 in ERA5, 4.26/5.34 on 11-dev, 6.72/6.56 on earth30 and 6.35/6.02 on earth40. The strongest generated northern winter cell reaches 10.16 on earth30.
- Leave the directional preference off. Across earth30 ridge 499884, the wetter side receives only 14.0% of raw weight in flow toward the ridge, rising to 14.1% with preference. The other side receives 95.0%. There were 792 and 1,121 conflicting wet hours. Neither wet hours nor dry crossings changed. The mirrored mask lacked qualifying far-side land at tile 498828 on 11-dev and earth40. The opposite sites yielded 686 and 766 conflicts. No independent exposure validation is claimed.

### Evidence and decision

Ignored .local/atmosphere/2b/pass1 holds manifest.json, audit.csv, 27 hourly CSVs (116,640 rows), nine windows per fixed interval, supplements, crossings.csv, wet.csv, dry.csv, trade.csv, slopes.csv and flow.csv. Keep these intact.

Proposed single correction, subject to approval. Cap each hour at the registered smaller of 100 mm and 10% of budget and redistribute excess proportionally among the remaining eligible hours until stable. Fail if capacity is insufficient. Keep every raw weight and dry hour fixed. Report timing after redistribution and recheck the same marks. Persistent rain frequency remains a separate limitation for owner review.

## Registered correction · 27 December 2026

Owner approved the one correction for concentration and excessive tropical frequency. Reviewed 4d96d4f..7f0a0de and the saved replay. No other open gate items. Earlier deferrals and skips stand. Retain the first pass under pass1 and use pass2 for the single `python3 -B -m tools.atmosphere.run_2b` run. All original inputs, locations, atmospheric fields, clock, replay tolerances, concentration limits and pass marks remain fixed. Reuse the verified raw export, no game launch.

1. Apply a continuous suppression factor to nonfrontal lift. Sensitivity is local humidity index times a ramp from 5 to 20°C seasonal temperature. At full sensitivity the existing wave drives activity from zero at 0.30 to full at 0.75. Leave frontal lift intact. No site classes, new random rolls or wet-day quotas. Temperature equations stay fixed, with updated lift and raw precipitation feeding the range and cooling. Report wet hours, wet calendar days and longest dry runs against the first pass for both monsoon controls, tropical and island sites. These are frequency diagnostics, without a new pass threshold.
2. Fix excessive hours at min(100 mm, 10% of budget) and iteratively scale the remaining positive weights to the remaining amount. A lack of capacity fails without creating new wet hours. The ledger scale applies to unsaturated hours and capped marks hours at the ceiling. Include synthetic zero, surplus and infeasible checks. Compare amounts and timing before and after scaling.

SHA-256 of registered changes and first-pass audit

```
396d70fb72a4e795d7c1f0b2de7913aad07ccf3850e2d151b19292c8807f23c4  tools/atmosphere/weather_2b.py
d41920ed866a2c864266b81c0e690a62079c3dd12692cb54e332c11222c90310  tools/atmosphere/run_2b.py
51cf27e54734bb614a91462577dd4256df3653ecb6530e79397da429b5d97b9e  .local/atmosphere/2b/pass1/audit.csv
```

## Correction results · 27 December 2026 · 3881cfe

**81/81 site-years passed.** The single registered run took 26.07 s. All 27 sites retained their original three-year clocks and annual inputs. Cold, switched and shuffled coast replay and synthetic allocation checks passed. Maximum budget error was 9.1e−13 mm and maximum 15-day mean anomaly was 7.5e−16°C or less. Every desert had fewer wet hours than its paired moist site each year. All 18 monsoon site-years received at least 65.38% in their local warm half before and after scaling.

### Frequency and intensity

A wet hour has any positive liquid equivalent. Wet days use the shared 24-hour calendar, so even brief showers count. Counts are means per 60-day year. Dry spells are the median of each site-year's longest continuous dry run.

| Controls | Wet hours before → after | Wet days before → after | Longest dry spell in hours before → after |
|---|---:|---:|---:|
| Monsoon | 1,084 → 668 | 59.9 → 49.3 | 16 → 63.5 |
| Tropical | 919 → 570 | 60.0 → 46.9 | 16 → 65 |
| Island | 797 → 546 | 59.6 → 50.1 | 16 → 65 |
| Desert | 64 → 61 | 16.4 → 16.1 | 456 → 456 |

The shortest annual maximum dry spell among the 18 monsoon cases is now 40 hours. One earth30 southern monsoon year still has precipitation on every calendar day. A dry interval can start after a morning shower and end before the next day's evening shower. Less frequent precipitation concentrates the same total into heavier events. The largest hourly amount rose from 45.36 to 74.54 mm at the overall maximum, now at earth30's northern monsoon site in year 1. These design limits have no observational calibration.

Only three hours reached the ceiling. Year 1 peaks fell from 10.75 to 9.17 mm at 11-dev desert and 26.27 to 11.23 mm at earth40 desert. Both are 10% of annual supply. Within pass 2 the allocator left wet hours and dry spells unchanged. At the first desert it delayed the 90% date by one hour. At the second it advanced the 10% date by 12 hours and delayed the 90% date by two hours. All other accumulation dates were unchanged by allocation. See pass2/audit.csv for individual raw and final dates, weights, scales, counts and amounts.

### How to read the hourly model

The world's annual rainfall fixes the total liquid equivalent, including snowfall. Each hour samples six points upwind at 850 hPa. Warm ocean supplies moisture, land dries it, intervening mountains reduce supply and local humidity contributes recycled moisture. The wind direction sets the path. The experimental rainfall preference stays off because it changed no wet arrivals. Monsoon strength is supplied by the neutral input. The four sea temperatures still use nearest-date lookup.

The model combines frontal, monsoon, afternoon, terrain and disturbance lift into one chance to precipitate each hour. A deterministic pair of travelling waves modulates nonfrontal activity. It does not simulate individual clouds. If lift times the square root of moisture exceeds the local threshold, moisture and monsoon strength weight the excess. A single annual allocation sets amounts. Several causes can act together but the ledger records the largest contributor and one amount. Below threshold, near misses remain possible with zero precipitation.

Temperature starts at a smooth seasonal interpolation of local winter and summer temperatures. The solar component peaks at 15:00 and bottoms at 03:00 local solar time. Its 3–26°C nominal range grows inland and in dry air, varies with latitude and season and shrinks with moisture, lift and wind. Front offsets develop over four hours and relax with a 14-hour time constant, bounded together at ±6°C. Cooling of up to 3°C follows raw precipitation weight, independent of annual scaling. A continuous correction removes the mean anomaly in each 15-day block. The corrected temperature selects snow at or below freezing and rain above. Front timing can shift actual daily extrema outside the solar limits.

| 11-dev control | Mean cold-half daily range °C | Mean warm-half daily range °C |
|---|---:|---:|
| Coast | 10.2 | 13.4 |
| Interior | 11.6 | 15.7 |
| Desert | 19.1 | 23.0 |
| Tropical rainforest | 6.4 | 5.7 |

These use 179 complete local days per site and the season at local noon. At the tropical site in the warm half, 68 wet days averaged 5.25°C and 22 dry days averaged 7.07°C. In the cold half the corresponding values were 5.78 and 7.66°C.

| Crossing | Hour | 850 from | Moisture | Lift | Air °C | Cooling °C | Temperature °C | Phase | mm |
|---|---:|---:|---:|---:|---:|---:|---:|---|---:|
| earth40 slope | 79 | 299° | .61 | .80 | +.66 | −1.76 | −7.84 | snow | 2.78 |
| 11-dev coast | 3748 | 278° | .30 | .36 | +2.00 | 0 | 8.28 | none | 0 |

The wet front cooled from −4.22 to −10.12°C over the five samples. The dry front cooled from 14.33 to 4.04°C. The flow diagnostics and limitations above still apply. Replaying whole years does not establish independent short-window equivalence. No runtime changes, game launch, new probe or full suite in this correction.

### Handoff

Keep .local/atmosphere/2b/pass1 and pass2. Each has the 27 ledgers, nine primary windows for each interval, supplements, crossing examples, diagnostic CSVs and manifest. The comparison used saved data only. Review 7f0a0de through the handoff commit before 2C. Preserve pass2 as the provisional baseline for sea temperature interpolation. Use a new output directory for 2C.

## Second registered correction · 27 December 2026 · Claude Code

The [handoff](#handoff) review reran pass 2 byte for byte (56 of 56 CSVs) and found no failed mark. It found three formula errors the marks do not cover. The owner approved one more correction beyond the single-correction ceiling. Pass 1 and pass 2 stay as they are. Run `python3 -B -m tools.atmosphere.run_2b` once into pass3. Inputs, sites, clock, tolerances and every pass mark are unchanged. Stop for the owner on any miss.

1. **Dateline.** The travelling wave used 360/95 cycles around the globe, so it broke at 180°. Use four whole cycles (95° becomes 90°). Eastward drift changes from 25.7 to 24.3° per day.
2. **Sea temperature.** Six steps of accumulation filled the air almost completely over any sea (0.97 at 0 °C against 1.00 at 30 °C). Each step over sea now draws the air toward that sea's own source value. The source curve is unchanged and results over a 30 °C sea are identical. No new constant.
3. **Mountain order.** The ridge cut used the highest cell on the path wherever it stood. Apply it at the ridge, so open sea between the ridge and the site can restore moisture. A lower or equal second ridge on the same land is not charged twice. The 65% limit and 1,800 m scale are unchanged. `ridge_loss` now records the loss still felt at the site.

Before scoring, `python3 -B -m unittest tools.atmosphere.test_2b` passed 3 of 3 on synthetic paths (wave equal at ±180°, open sea reaching its source value, ridge order). No scored site was evaluated with the new code.

Report without thresholds, using `review3.py` on each world: shared wet hours for the pair across 180° and a pair elsewhere, the response to seas 10 °C colder, the mean ridge cut, and pass 2 against pass 3 for wet hours, wet days, dry spells and peaks. Annual totals are fixed, so colder seas can only move rain between hours. Front frequency, dry fronts and equal yearly totals are outside this correction.

```
2afabaf1cc5dea3f913f15ff536115a97faea058e7b8e29fa7a06aded360df0d  tools/atmosphere/weather_2b.py
1d5fe3ec889d810e96b6f7fc39058d1878911a5c4f11d80e1a0e1da33164edb9  tools/atmosphere/trace_2b.py
44cb233e67f7912edb5ad63253686b41ad31f69e5780aeb5e7d8dce7d0ef0067  tools/atmosphere/run_2b.py
e60a973817c7b8696f66d1cabe19e5282721701fe4fd613a4f057d6bcb12155a  tools/atmosphere/test_2b.py
cefce9ea4bd4a967c81e918b6f4575fc75beef79cc1806bcffcc71bba85fdbf4  .local/atmosphere/2b/review3.py
3d1bacd0efa6796f122e349ec2cae2a2787b2b5d9a75a66aeaae41e53ec0f959  .local/atmosphere/2b/pass2/audit.csv
```

## Second correction results · 27 December 2026 · 254ad76

**81/81 site-years passed** in one registered run of 27.26 s, including cold, switched and shuffled coast replay. Maximum budget error was 9.1e−13 mm and maximum 15-day mean anomaly 9.9e−16 °C. Monsoon sites kept at least 66.8% of rain in their local warm half. The budget and drift marks hold by construction, so they confirm the bookkeeping, not the weather.

| Check | Pass 2 | Pass 3 |
|---|---:|---:|
| Shared wet hours for neighbours across 180° | 36–38% | 95–97% |
| Shared wet hours for a pair elsewhere | 96–98% | 95–99% |
| Moisture supply at earth30 island, normal seas → 10 °C colder | 1.00 → 1.00 | .94 → .75 |
| Largest share of a site's rain moved by 10 °C colder seas | 4.1% | 5.2% |
| Mean ridge cut at earth40 coast | 17.7% | 0% |
| Mean ridge cut at 11-dev island | 10.3% | 0% |

Rain timing still responds weakly to a uniform sea change. The yearly total is fixed, so a site that dries evenly gets the same amount back when scaled. Supply now responds clearly, so 2C should judge its sea temperature interpolation on `supply` and `moisture` as well as rain.

| Controls | Wet hours pass 2 → 3 | Wet days | Median longest dry spell, hours |
|---|---:|---:|---:|
| Monsoon | 668 → 660 | 49.3 → 49.0 | 63.5 → 63.5 |
| Tropical | 570 → 570 | 46.9 → 45.7 | 65 → 65 |
| Island | 546 → 541 | 50.1 → 49.6 | 65 → 65 |
| Desert | 61 → 59 | 16.1 → 15.9 | 456 → 619 |

The median site had 19% of its rain move to other hours. The wave's new timing is the likely main cause, but the three fixes were not run separately. The largest hour is 74.13 mm (74.54 before). Two hours reached the ceiling, down from three. The wettest monsoon year has precipitation on 60 of 60 days. Winter trade diagnostics are identical. On Earth, day 20 flux over south, central and north India is now .93, .57 and 0 (1.00, .62 and 0 before).

### Carried to the owner

These are outside this correction. The owner put the first two [on hold](front-variety-proposal.md).

- **Fronts are rare.** Coast and interior sites cross 1.3–4.0 fronts a year. Three of the nine primary days 15–25 windows contain one. 2A's pacing also counts highs and lows without fronts.
- **Fronts are nearly always wet**, 129 of 131. 2C asks for dry wind shifts and similar signs with different outcomes.
- **Every year has the same total**, as the plan requires. The owner has described Singapore's monsoon years as uneven.

Use pass3 as the baseline for 2C. Keep pass1 and pass2. Logs are `pass3.log` and `review3_0.log` to `review3_2.log` under ignored `.local/atmosphere/2b/`. No game launch, runtime change or full suite. Limits on short-window queries and observational calibration still apply.

## Third registered correction · 27 December 2026 · Claude Code

The owner approved a rain correction after the three-city comparison in the [2C report](2c-clouds-and-sequences.md): Numazu has too much winter rain, Singapore feels right, and Beijing's February precipitation should be snow. Earlier passes and 2C's two runs stay intact. The rule is opt-in (`quiet=weather_2b.QUIET`), so they still reproduce.

**Cause.** The quiet spells added in the first correction switched off as the season cooled to 5 °C. Cool places therefore had almost no quiet weather.

**Rules**

1. Quiet spells apply in every climate, longest outside the tropics. The warm, humid tropics and an active monsoon keep close to their old rhythm. Monsoon land waits for its warm season.
2. Weak lows bring light rain in sea air poleward of about 38°, in any season. Freezing air over warmer sea brings snow showers.
3. Cold inland air holds less water, which moves part of the yearly total into the warm season. Yearly totals do not change.
4. Snow falls up to 1 °C in damp air and up to 5 °C in very dry air.

**Calibration, not validation.** Values were chosen on ten real cities. The first three were the owner's. Berlin and Mumbai, then New York, Sapporo and Darwin, then Halifax and Vladivostok were added to test the values. Each group exposed a miss and led to a change, so no city remains unseen. No locked site was looked at.

**The single run.** `python3 -B -m tools.atmosphere.rain_2c 0|1|2`, then `merge`, writing to `.local/atmosphere/2c/rain`. It must keep the marks already registered for 2B (81 site-years) and 2C (27 sites and five cloud marks). Front crossings must match pass 3, and the ledger of 2C's first run must still reproduce with the rule off. A missed mark stops for the owner.

**Diagnostics without a mark.** Wet days by season, longest dry spells, peak hours and rain moved, compared with 2C's first run.

```
d069440efd437508e3802c17dd5d301140cecfecee68c01a4cc2e177d099d425  tools/atmosphere/weather_2b.py
0951fab2cd5ce7faff5a433ef405ff6b7d88f0e4e7b5347b1673e01d9806d518  tools/atmosphere/sea_2c.py
dfd1e4431040b2fe1796908c9cc8454733a6540901206356282d70d590303815  tools/atmosphere/run_2c.py
cc0f87c4464169ab647715d0e7f4e33c04883cb38d712ee023e96fb14e4c1cdc  tools/atmosphere/rain_2c.py
c7015da1816127f3834b6aca63609b3d5b3b3f1c6b26272b69d4f5678b699490  tools/atmosphere/cities_2c.py
2f88a5f5c43646e49d2a9499f5e5c3b1764661fff86a021f987e81f9ea2c95c9  tools/atmosphere/sky_2c.py
```

## Third correction results · 27 December 2026 · 72e7194

**Missed: 72 of 81 site-years passed. All nine desert years failed.** Stopped for the owner, with no rerun. The rule stays off, so 2C's first run remains the accepted weather.

- **Deserts lost their rain.** They had 0–5 wet hours a year. With each hour capped at 10% of the year's rain, there was no room for the yearly total, and four of the nine years stayed completely dry. The ten calibration cities included no desert, which is why this was not caught.
- **Rain became too concentrated.** This was not a mark, but it matters as much. The total is fixed, so fewer wet hours make each one heavier. At the six mountain-edge sites the nine wettest days of three years now bring 83–93% of all rain (23–31% before). The largest day at Numazu rose from 174 to 389 mm, and at Beijing from 90 to 344 mm.

Everything else passed: the other 72 site-years, 27 of 27 cloud sites and all five cloud marks. Front crossings and the earlier ledger reproduced.

| Share of days with rain or snow, real → before → now | Dec–Feb | Mar–May | Jun–Aug | Sep–Nov |
|---|---:|---:|---:|---:|
| Singapore | 45 → 67 → 64% | 46 → 68 → 66% | 45 → 64 → 64% | 52 → 67 → 64% |
| Numazu | 20 → 78 → 24% | 33 → 73 → 34% | 33 → 67 → 33% | 31 → 67 → 29% |
| Beijing | 6 → 24 → 20% | 15 → 52 → 16% | 35 → 65 → 27% | 17 → 49 → 9% |

In Beijing, 18 of 21 wet February hours are now snow (5 of 34 before). These cities were used to choose the values, so the table shows fit, not proof. Sapporo's summer became too wet (32% real, 76% now), and Halifax and Vladivostok are too dry in spring and autumn.

**Proposed fourth correction, needs approval as an exception to the one-correction limit.** Keep the quiet spells and snow rule. Ease quiet spells in dry climates so deserts keep occasional showers. Spread each storm's rain over more hours and more evenly between storms, so a strong front no longer takes most of the year. Add desert cities and largest-day records to the calibration, and register a mark for rain concentration before scoring.

## Fourth registered correction · 27 December 2026 · Claude Code

The owner approved this as an exception to the one-correction limit. It keeps the third correction's quiet spells and snow rule, and is opt-in as `quiet=weather_2b.BALANCED`. Earlier results stay intact, and the third rule still reproduces.

**Rules**

1. Quiet spells are 40% shorter in effect in the driest climates, easing to no change at a dampness index of 0.55. Deserts keep occasional showers.
2. Strong lift adds rain more and more slowly (power 0.6). Wet hours do not change, but big storms take less of the year.
3. A front's rain shield reaches up to nine hours either side of its strongest lift, at half strength, so its rain lasts longer.

**Real storm sizes.** Daily rain for 2001–2020 came from ERA5 through [Open-Meteo](https://open-meteo.com). ERA5 smooths local downpours, so real extremes are larger. A game year has 60 days, so one random day was drawn from each six real days. The wettest day then brings a median 8–33% of the year's rain outside deserts, and 43–60% in Phoenix, Alice Springs, Riyadh and Karachi.

**Calibration.** Phoenix and Alice Springs joined the ten earlier cities. Riyadh, Karachi and Denver were looked at once, after the values were fixed, and nothing changed afterwards. All their years kept their full rain. Rain days by season (real → model):

| Unseen city | Dec–Feb | Mar–May | Jun–Aug | Sep–Nov |
|---|---:|---:|---:|---:|
| Riyadh | 5 → 0% | 6 → 11% | 0 → 20% | 3 → 16% |
| Karachi | 2 → 13% | 1 → 15% | 12 → 17% | 3 → 17% |
| Denver | 13 → 16% | 25 → 18% | 21 → 13% | 15 → 13% |

**The single run.** `python3 -B -m tools.atmosphere.rain_2c 0|1|2`, then `merge`, writing to `.local/atmosphere/2c/balanced`. The marks are the same 81 site-years, 27 cloud sites and five cloud marks, plus one new mark on all 27 sites:

- **Rain concentration.** The wettest day's share of a year's rain, as the median of three years, is at most 35% (deserts 60%). No single year passes 55% (deserts 92%).

Front crossings must match pass 3. A missed mark stops for the owner.

```
cb5b38f1c4cc2c0451925d8e689fc45640f0618f94ac83cfa278c09d22ff014a  tools/atmosphere/weather_2b.py
0951fab2cd5ce7faff5a433ef405ff6b7d88f0e4e7b5347b1673e01d9806d518  tools/atmosphere/sea_2c.py
dfd1e4431040b2fe1796908c9cc8454733a6540901206356282d70d590303815  tools/atmosphere/run_2c.py
6ea2afae1f5d55e9c127d1c4930c782703e4298fdda96e68e0e7d52e8b0bb602  tools/atmosphere/rain_2c.py
aa58f777c4df41fc52939ee783a460d332a4bdba99af6b15ee388ac4d11a29f9  tools/atmosphere/cities_2c.py
2f88a5f5c43646e49d2a9499f5e5c3b1764661fff86a021f987e81f9ea2c95c9  tools/atmosphere/sky_2c.py
```

## Fourth correction results · 27 December 2026 · dd00455

**Missed: 80 of 81 site-years and 19 of 27 sites on rain concentration.** All 27 cloud sites and the five cloud marks passed. Stopped for the owner, with no rerun. The rule stays off, so 2C's first run remains the accepted weather.

| Miss | What happened |
|---|---|
| 11-dev desert, year 3 | No rain at all. It also fails the concentration mark, since a dry year has no share. The other eight desert years passed (none in the third run). |
| Five of the six mountain-edge sites | The wettest day brings a median 40–65% of the year's rain (limit 35%). It was 9–13% in the accepted weather. |
| 11-dev-earth40 interior | Median 35.1%, just over the limit. |
| 11-dev coast | One year had 94% of its rain on one day (limit 55%). It is fairly dry, with 34 wet hours a year. |

**Cause at the mountain edges.** These sites are far inland and very cold, with coldest temperatures of −22 to −32 °C. None of the fifteen cities has winters like that. In such cold the quiet spells are always at their longest, and the cold-air rule removes nearly all winter amounts. Wet days fall from 26–37 to 9–13 a year, so a few summer storms carry the total.

**What held.** Numazu, Beijing and the February snow kept most of their gains. In the city run Numazu has rain on 27% of winter days (20% real) and 36% of summer days (33% real). Its wettest day is 358 mm, against 389 mm before, but its median share of the year, 17%, is close to the 20% expected from real records.

**Proposed fifth correction, needs approval.** Give cold inland places frequent light snow, as they have in reality, and soften the cold-air rule there. Two changes to the method matter more than the rule itself: add cold inland cities, and check rain days and storm sizes on a few hundred unscored colony tiles in every climate before registering. Both misses came from climates the cities did not cover. The marks and locked sites stay the same.

## Fifth registered correction · 27 December 2026 · Claude Code

The owner approved a second exception to the one-correction limit. It builds on the fourth rule and is opt-in as `quiet=weather_2b.COLD`.

**Rules**

1. Where winters are bitter, the short warm season is the rainy one even if it stays cool. Quiet spells there no longer stay at their longest all year.
2. The cold-air rule can cut winter amounts to about a ninth, and no further.
3. Sea snow and drizzle stay near the sea and fade out inland.
4. Fairly dry places also get shorter quiet spells, and the driest deserts slightly shorter still.

The proposal also had frequent light snow for cold inland places. It was tried and dropped, because real winters there are fairly dry. Irkutsk, Harbin and Yakutsk have 1 mm or more on only 3–8% of winter days.

**Calibration.** Irkutsk, Harbin, Calgary, Odesa and Yakutsk were added from the same ERA5 source. Calgary's borrowed inputs are coastal, so it was set aside. Ulaanbaatar, Fairbanks and Astana were looked at once. They have the right dry winters but too many rainy summer days (53–58%, real 30–35%).

**Screening, new this time.** `screen_2c` runs the rule on ordinary colony tiles in every climate, never the 27 locked sites, with the same limits as the marks.

| Rule and tiles | Years short of rain | Tiles too concentrated |
|---|---:|---:|
| Fourth rule, 270 tiles | 2 of 810 | 38 (14%) |
| Fifth rule, 510 fresh tiles, before easing the driest deserts | 1 of 1,530 | 3 |
| Final fifth rule, 510 more fresh tiles | 0 of 1,530 | 7 (1.4%) |
| Final fifth rule, 160 desert tiles | 0 of 480 | 0 |

**The single run.** `python3 -B -m tools.atmosphere.rain_2c 0|1|2`, then `merge`, writing to `.local/atmosphere/2c/cold`. All marks are the same as for the fourth correction. A missed mark stops for the owner.

```
06023a47627f0f0627d04b1e8293c04037cfb0b863fa7758fe7c20396505f454  tools/atmosphere/weather_2b.py
0951fab2cd5ce7faff5a433ef405ff6b7d88f0e4e7b5347b1673e01d9806d518  tools/atmosphere/sea_2c.py
dfd1e4431040b2fe1796908c9cc8454733a6540901206356282d70d590303815  tools/atmosphere/run_2c.py
6363817281a37a79e9350c3ebd6ee10ae86b3f1758dc2e8cc1462ee9c2df8ca9  tools/atmosphere/rain_2c.py
78655713b5d7f75debf4a0d13b99801f69270721ee7b9f8df9c5f9bb9e019873  tools/atmosphere/cities_2c.py
2b73849bda4269ec9e236268ee55cf9cd56e2d6a20da88269c2c467c1c891d55  tools/atmosphere/screen_2c.py
2f88a5f5c43646e49d2a9499f5e5c3b1764661fff86a021f987e81f9ea2c95c9  tools/atmosphere/sky_2c.py
```

## Fifth correction results · 27 December 2026 · 8c0625e

**Everything passed on the single run:** 81 of 81 site-years, 27 of 27 sites on rain concentration, 27 of 27 cloud sites and all five cloud marks. Front crossings and the earlier ledger reproduced. This is now the accepted weather. Run it with `quiet=weather_2b.COLD`. Earlier rules stay available for replays.

| Scored sites | First run of 2C | Now |
|---|---:|---:|
| Mountain edges, days with rain or snow a year | 27–37 of 60 | 17–19 |
| Mountain edges, wettest day's median share of the year | 9–13% | 21–25% (limit 35%) |
| Deserts, days with rain a year | 11–18 | 9–12 |
| Mountain-edge fronts with 3 hours of warning | 35 of 62 | 47 of 62 |

| City, days with rain or snow, real → first → now | Dec–Feb | Mar–May | Jun–Aug | Sep–Nov |
|---|---:|---:|---:|---:|
| Singapore | 45 → 67 → 64% | 46 → 68 → 66% | 45 → 64 → 64% | 52 → 67 → 64% |
| Numazu | 20 → 78 → 27% | 33 → 73 → 34% | 33 → 67 → 36% | 31 → 67 → 36% |
| Beijing | 6 → 24 → 22% | 15 → 52 → 25% | 35 → 65 → 31% | 17 → 49 → 20% |

These cities helped choose the values, so this shows fit, not proof. In Beijing 29 of 38 wet February hours are snow, and all of January's.

**Pictures.** All 24 player views, 11 player scenes and the nine day 15–25 diagnostic strips were inspected, and both mockups load without errors. The remaining diagnostic strips were not.

**Known limits**

- **Worlds share their rainy days.** `disturbance` sets the wet and quiet spells from place and time only, without the world seed. Colonies 2 and 7 sit at the same coordinates in two worlds and share 50 of 60 wet days (99 of 118 before). It dates from 2B's first pass and matters more now that quiet spells follow it.
- Beijing's winter still has rain or snow on too many days. Sapporo's summer is far too wet (80%, real 32%). Cold inland summers and deserts also have too many rainy days.
- Heavy monsoon days remain very large, up to 1,438 mm at a site with 4,662 mm a year squeezed into 60 days.

**Proposed small follow-up.** Shift the wet and quiet pattern by the world seed, screen it, and rerun the same marks. Best done before 2D, because its strips would change.

## Seeded rain spells, registered · 27 December 2026 · Claude Code

The owner asked for this before 2D. The fifth rule is unchanged except that each world now starts at its own point in both spell cycles, taken from a hash of its seed. It is opt-in as `quiet=weather_2b.SEEDED`.

**Correction to the note above.** The three test worlds are versions of one planet and share one seed. Colonies 2 and 7 will therefore still share most of their rainy days after this change, and that is expected. The fault was that worlds with different seeds also shared them.

**Checked before registering**

- On 40 unscored tiles, two different seeds shared 60% of their rainy days under the old rule and 19% now. Chance alone gives 17%.
- `screen_2c` with the real seed and two others: 1,080 tile checks, no year short of rain in 3,240, and 11 tiles (1.0%) too concentrated.

**The single run.** `python3 -B -m tools.atmosphere.rain_2c 0|1|2`, then `merge`, writing to `.local/atmosphere/2c/seeded`. All marks are the same as for the fifth correction. A missed mark stops for the owner.

```
5df0104341c2095ce0be58f231a0421669edb4d4d4ce12af181187dae42fd783  tools/atmosphere/weather_2b.py
0951fab2cd5ce7faff5a433ef405ff6b7d88f0e4e7b5347b1673e01d9806d518  tools/atmosphere/sea_2c.py
dfd1e4431040b2fe1796908c9cc8454733a6540901206356282d70d590303815  tools/atmosphere/run_2c.py
0a00d8bef7b64f09e69f3958e9c521210fe25d530d4ccddbeaa161a8d7189632  tools/atmosphere/rain_2c.py
1b55e931339dfa3696bc3a35509b391b4cf54e59267ddab04da820268982f444  tools/atmosphere/cities_2c.py
40d0bddca6e2b38ce8aacc2d6a0292efeee3362be6f9c96d61b14136866de395  tools/atmosphere/screen_2c.py
2f88a5f5c43646e49d2a9499f5e5c3b1764661fff86a021f987e81f9ea2c95c9  tools/atmosphere/sky_2c.py
```

## Seeded rain spells, results · 27 December 2026 · a97e356

**Everything passed on the single run:** 81 of 81 site-years, 27 of 27 sites on rain concentration, 27 of 27 cloud sites and all five cloud marks. This is now the accepted weather. Run it with `quiet=weather_2b.SEEDED`.

- Mountain edges have rain or snow on 16–19 of 60 days (`≥ 1 mm` threshold; 18–22 at `> 0 mm`), and their wettest day brings a median 19–26% of the year's rain. Deserts have 9–12 rainy days (`≥ 1 mm`; 12–14 at `> 0 mm`).
- **Narrowest pass:** interior fronts gave 3 hours of visible warning 11 times out of 22, exactly the required half (16 of 22 before seeding). Coasts gave it 15 of 22 times and mountain edges 47 of 62.
- Numazu now has rain on 27, 39, 42 and 29% of days from winter to autumn (real 20, 33, 33, 31%). Beijing has 22, 27, 38 and 24% (real 6, 15, 35, 17%). One seed and three years, so a few points either way is chance.
- All 24 player views and 11 player scenes were inspected, and both mockups load without errors. The diagnostic strips were not reviewed this time.

The other known limits of the fifth correction still stand.

## 2C review fixes (`CLEAN`), registered · 27 December 2026 · Antigravity

Applies all findings from the [independent 2C review](2c-clouds-and-sequences.md#independent-review--27-december-2026--antigravity) as an opt-in rule (`quiet=weather_2b.CLEAN`), leaving `None`, `QUIET`, `BALANCED`, `COLD`, and `SEEDED` reproducible.

**Changes from `SEEDED`**

1. **Frontal rain shield attribution (`weather_2b.py`).** Merge `quiet['shield']*near` into `frontal` instead of `belt_lows`, so frontal-shield rain is labelled `front` rather than `disturbance` and competes directly with `convection`. Expose `frontal_lift` and `belt_lows` on `columns` when `clean` is set.
2. **`sea_snow` land mask (`weather_2b.py`).** Add `mask_sea=False` to `fetch()` and pass `mask_sea=True` under `CLEAN` so `sea_c.max(axis=0)` ignores land cells (`sea == 0`).
3. **Stratiform cloud classification and `core` guard (`sky_2c.py`).** Include `frontal_lift` and `belt_lows` in `other` when computing `heaped`, so frontal-shield and belt-low rain stay layered instead of convective. Add `* active` to `core` in `lift_at()`.
4. **Wording and diagnostic strip (`words_2c.py`, `render_2c.py`).** Require `low < 0.75` for `"with the sun still shining"`, and show `held` instead of `rain` in the `Player sign` row of `render_2c.strip` for blocked wet hours.

**Checked before registering**

- `python3 -B -m unittest -v tools.atmosphere.test_2b tools.atmosphere.test_2c`: **10/10 OK** (3 new tests for `fetch(..., mask_sea=True)`, overcast sun-rain wording, and `lift_at` `core` guard).
- `python3 -B -m tools.atmosphere.screen_2c 0|1|2 20 CLEAN`: **510 unscored tiles**, **0 years short of rain** in 1,530 tile-years, **3 tiles (0.6%)** too concentrated (`11-dev`: 2, `earth30`: 1, `earth40`: 0).

**The single run.** `python3 -B -m tools.atmosphere.rain_2c 0|1|2`, then `merge`, writing to `.local/atmosphere/2c/clean`. All marks are the same as for `SEEDED` (81 site-years, 27 concentration sites, 27 cloud sites, and five cloud marks). A missed mark stops for the owner.

```
bde3cf5aa86ef3740650f7686ee9271a0399b98196d875c4ac5c64e42e2a7871  tools/atmosphere/weather_2b.py
0951fab2cd5ce7faff5a433ef405ff6b7d88f0e4e7b5347b1673e01d9806d518  tools/atmosphere/sea_2c.py
dfd1e4431040b2fe1796908c9cc8454733a6540901206356282d70d590303815  tools/atmosphere/run_2c.py
ba4637095409d9204539e69a4a81b555460394b68df217acc60939b2e3b7a6ec  tools/atmosphere/rain_2c.py
3f5e82c92e1872e647be85fb32d6297993332eb18fe733c08a491c1e811a1656  tools/atmosphere/cities_2c.py
e6d14e704f1e2991c171ab06f383520df3f1fd9c723fd25d91141a2b0a1b3ca3  tools/atmosphere/screen_2c.py
cb5149e9595fe53213ddc21f51f7cb7ab8b191bfbecdfcf4e2c5fa6a4260776e  tools/atmosphere/sky_2c.py
1c9237148f41fb8656450e6aedf1cfd04c8f9d4bcc3ccc14e4c1b087d3d834bc  tools/atmosphere/words_2c.py
2ed021346b2d44a26505e92a08548d482be0a8257aef77f017e8b01edb737404  tools/atmosphere/render_2c.py
```

## 2C review fixes (`CLEAN`), results · 27 December 2026 · 285a85d

**Everything passed on the single run:** **81 of 81** site-years (`samples_kept: true`, `year_end_smooth: true`), **27 of 27** sites on rain concentration (max median `30.9%`, max single year `44.7%`, down from `54.2%`), **27 of 27** cloud sites, and all five cloud marks. This is now the accepted weather. Run it with `quiet=weather_2b.CLEAN`. Earlier rules remain available for replays.

| Check (27 sites, 3 years) | `SEEDED` | `CLEAN` |
|---|---:|---:|
| Front rain total (`front_mm`) | 5,742 mm | 6,179 mm |
| Disturbance wet hours (total) | 7,349 (22,626 mm) | 6,578 (21,390 mm) |
| Disturbance hours in ±9 h shield window (where background > tapered shield) | 521 (740 mm) | 373 (635 mm) |
| Shield hours classified `heaped >= 0.5` | 102 (65 wet) | 71 (57 wet) |
| Disturbance wet hours classified `heaped >= 0.5` | 562 (7.6%) | 439 (6.7%) |
| `"with the sun still shining"` during overcast rain (`low >= 0.75`) | 53 (`low >= 0.80`) | **0** |
| Wettest-day single-year maximum share | 54.2% | 44.7% |
| Mountain edges, wet days/yr (`≥ 1 mm` / `> 0 mm`) | 16.0–18.3 / 18.0–22.3 | 14.7–17.7 / 17.7–22.3 |
| Deserts, wet days/yr (`≥ 1 mm` / `> 0 mm`) | 9.0–12.0 / 11.7–14.3 | 9.0–12.0 / 11.7–14.3 |

**Front warnings (≥ 3 h lead before first rain/snow) and ordinary-hour base rates**

| Place | `streaks`/`veil` before wet front (vs ordinary) | Any warning before wet front (vs ordinary) |
|---|---|---|
| Coast | 6 of 21 (29% vs 3.1%) | 13 of 21 (62% vs 21.2%; median 4.0 h) |
| Interior | 11 of 22 (50% vs 4.0%) | 12 of 22 (55% vs 12.4%; median 3.5 h) |
| Mountain edge, main | 23 of 33 (70% vs 7.5%) | 25 of 33 (76% vs 23.4%) |
| Mountain edge, opposite | 20 of 29 (69% vs 7.4%) | 21 of 29 (72% vs 15.9%) |

**Cities (`clean/cities/summary.json`, real → `CLEAN`)**

- Singapore: Dec–Feb `45→58%`, Mar–May `46→64%`, Jun–Aug `45→64%`, Sep–Nov `52→64%` (`wettest_day_share` 0.07).
- Numazu: `20→29%`, `33→39%`, `33→42%`, `31→29%` (front share 28%, `wettest_day_share` 0.15).
- Beijing: `6→20%`, `15→30%`, `35→38%`, `17→22%` (winter snow 81%, `wettest_day_share` 0.32).
- Sapporo: `68→60%`, `44→61%`, `32→71%`, `48→51%` (winter snow 86%).

**Visuals and HUD.** `hud.html` holds 9 colonies, 7 scenes, and 12 field-guide rows with `0` numeric or `%` strings in player text. Visually inspected `scenes/interruption_blocked_diagnostic.png` (`Player sign` now reads `held` during blocked wet hours), `diagnostic/11-dev_coast_d15_25.png`, `diagnostic/11-dev_interior_supplement.png`, `diagnostic/11-dev-earth30_lower_slope_d15_25.png` (frontal shield snow bars now blue `front`), and `player/colony_8_d15_25.png`.

**Known limits.** One withheld hour showed a mid-cloud `veil` (same documented limitation as original 2C). Remaining rain limits from the fifth correction still stand.
