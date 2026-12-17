# Ordinary temperature variation · 11a-4 follow-up · 18 December 2026

## Round 3

**18 December 2026 · Claude · awaiting Codex review. Gate A remains open.** The owner chose distribution **A**. On the owner's season-window measure, tying incident strength to ordinary variation raises the windows where half of short events clear 8 °C from 9 to 14 of 33. Tropical coasts stay low on it, at 16–21% of short heat waves. On the proposed same-date measure the tied rule reaches 80% of short events in all 33 windows, against 20 without it. **That result is expected, because the rule's slope was fitted on the same test.** An independent check on raw temperatures gives 28 of 33, with the lowest at 76%. The same-date measure, the 80% target and the tied rule are still proposals.

[All results](TEMPERATURE_ROUND3_TABLES.md) · [Replay](../tests/ReleaseChecks/temperature_round3.py) · [Site selection](../tests/ReleaseChecks/volatile_sites.py) · [Capture](../tests/Pickle.Steps/TemperatureExtremeSteps.cs)

### What was tested

```text
belt     = clamp((abs(BeltLatitude) − 20) / 30, 0, 1)
m        = (0.60 + 0.40 × Continentality) × (0.65 + 0.95 × belt)
climate  = 17 °C heat or 20 °C cold × the 11a-4 factor
tied     = max(climate, 8 + 8m)
```

- **World.** 50.3% of settleable tiles are calm, 34.9% middle and 14.8% volatile on Core. With all DLCs the figures are 50.4%, 34.8% and 14.8%. Volatile tiles are 53% of tundra, 40% of boreal forest, 15% of desert and 10% of temperate forest on Core. No tile below 30° is volatile.
- **New sites.** V1 inland desert (1.36×), V2 inland temperate forest (1.43×) and V3 inland boreal forest (1.59×). They are the most typical volatile tiles of their biomes with a summer maximum of at least 25 °C, chosen from tiles identical on both profiles. They close the round 2 gap, where no heat window was tested above 0.96×. They are world-level samples without a colony.
- **Histories.** 18 noise histories at 18 sites. Both profiles gave identical site inputs.
- **Measures.** Season compares the in-window peak with the 20-year ordinary extreme of the whole eligible window. Date compares departures from the normal for that hour and date, over the complete event, with the 20-year extreme departure from 168 h before the start to 168 h after the end.

### Results

Number of the 33 windows where the median history reaches the share of starts shown.

| Measure | Duration | Share | Climate strength | Tied strength |
|---|---|---|---:|---:|
| Same date | 36 h | 80% | 20 | 33 |
| Same date | 84 h | 80% | 25 | 33 |
| Season window | 36 h | 50% | 9 | 14 |
| Season window | 84 h | 50% | 17 | 19 |
| Raw temperature, independent check | 36 h | 80% | 20 | 28 |
| Raw temperature, independent check | 84 h | 80% | 26 | 33 |

The raw check compares each complete event with the 20-year hottest or coldest hour from 24 h before its start to 24 h after its end. It includes the day–night cycle and seasonal drift, and played no part in choosing the slope. The five windows under 80% are site 2 cold, both at site 3 cold, 4a cold and site 7 heat, at 76–79%.

- **Volatile heat waves are also too weak without the tied rule.** At V1, V2 and V3 the climate strength passes 69%, 62% and 50% of short events on the same-date measure. This corrects the round 2 review, which had only cold windows at volatile sites and blamed coasts alone.
- **Where the tied rule adds strength, in °C.** Heat: site 3 11.2 → 15.5, site 2 10.3 → 13.0, V3 18.4 → 20.8, M1 14.1 → 15.8, site 7 9.7 → 11.2, V2 18.0 → 19.4, M2 16.3 → 17.5, V1 18.0 → 18.9, site 1 10.7 → 11.2. Cold: site 3 13.1 → 15.5, site 4a 13.6 → 15.9, site 2 12.1 → 13.0. Elsewhere the climate strength already exceeds it.
- **Some harsh outcomes.** Under the tied rule the hottest hour of any heat wave is about 65 °C at V3 and 63 °C at V1 and V2. Their ordinary 20-year highs are 43–44 °C. Desert site 6 already reaches 63 °C with no change. No cap, by owner decision.
- **The season measure depends heavily on the start date.** A start far from midsummer or midwinter has to beat a much hotter or colder part of the season. In 11a-4 even vanilla's +17 °C passed only 42–56% of long events at sites 1 and 7. The lowest median under the tied rule is 16% of short events, at 4a and site 7. If the season measure is kept, the tied rule does not meet it.
- **Single histories vary.** The least favourable history for a window still passes 55% of short events (site 2 heat).

**Volcanic winter.** Tying cold strength also scales volcanic winter here, which makes it at most 0.8 °C colder at sites 2, 3 and 4a. The coldest case is 4b, with a median winter trough of −62.4 °C. A cold snap during volcanic winter reaches −52 °C at 4b and V3. The owner's 8 °C rule covers heat waves and cold snaps only, so keeping volcanic winter at climate strength is the simpler choice. I recommend that.

**Limits.** V3 represents only the warm-summer part of volatile boreal forest, 319 tiles. All three new sites are fully inland at 42–50°, and no heat window was tested poleward of 50°. Offline replay of one development world. No live hook, storyteller frequency, survival, crop or confirmation-world evidence. The slope of 8 is rounded up from the 7.6–8.1 found in the round 2 review and confirmed on the new sites.

## Round 2

**18 December 2026 · Gate A remains open.** The contrast model produces the requested calm and volatile climates. Very volatile settlements are scarce on this world. The unchanged heat waves and cold snaps can still break local records, but a typical incident often misses the proposed margin. I recommend reviewing the regional distribution and the incident criterion separately before choosing coefficients.

[Full results by profile, biome, belt, site and window](TEMPERATURE_CONTRAST_TABLES.md) · [Capture](../tests/Pickle.Steps/TemperatureExtremeSteps.cs) · [Replay](../tests/ReleaseChecks/temperature_contrast.py)

### Geography and coverage

Keep current (1×) and distance (0.5 + 0.5 × continentality). For contrast use

```text
belt = clamp((abs(BeltLatitude) − 20) / 40, 0, 1)
scale = (0.68 + 0.32 × Continentality) × (0.65 + 0.75 × belt)
```

The latitude term anchors tropical interiors at 0.65 and interiors at 60° and beyond at 1.40. The coast term retains 68% at the shoreline, giving 0.44 at the equator and 0.76 at 45°. Saved continentality starts near 0.05 on this world, so the actual minimum is 0.452. This is a trial calibrated to the brief. The linear transition keeps the low subtropics fairly calm (site 2 at 31° is 0.596). No additional exposure, seasonality or winter term. We lack independent calibration for them and seasonal span already reflects continentality.

On Core, 55.73% of 151,141 settleable tiles fall below 0.75× and 1.57% exceed 1.25×. With all DLCs those shares are 55.83% and 1.56% of 151,134. The remainder includes the thresholds. The median is about 0.69×. Even at 60° and above, continentality must exceed 0.665 for a volatile result. About 8.9% of that belt qualifies. Decide whether this rarity is desirable before broadening the gradient. These are equal tile counts on one development world, with no weighting by player choices.

The census uses every surface tile accepted by RimWorld's new settlement check after reload, including SeaIce. Existing maps are separate controls. Of 149,566 common settlement IDs, 21,365 differ in biome, none in saved belt latitude or continentality. Core has 1,575 unique IDs and all DLCs 1,568. Keep profile tables separate. Only the six additional temperature sites exclude constant temperatures and weather or condition mutators. Select near inland 0.30 and 0.70 at absolute belt 10°, 42° and 62°, breaking ties by ID. These are world-level samples without a colony. The original nine maps still use the locked fixtures.

### Replaying 15 histories

Each target keeps its seasonal series, Balanced solar cycle, incident amplitudes and eligibility. Subtract seasonal and solar terms at each source as in round 1, then add the scaled residual to each target by local hour. This yields 675 site, history and model combinations. World-level hourly midpoints cover 20 local years each. The 15 histories include each site's own. They share a noise algorithm and a world. The ranges describe sensitivity to sampled histories and do not establish statistical independence or bounds. Site inputs matched exactly across profiles, so the replay uses them once. Both censuses were computed separately.

- Tropical coast 1 has a median three days at or above 50 °C in 20 years under current variation (range zero to six). Both alternatives give zero for all 15 histories. Its underlying hot season remains.
- Equatorial interior 8 now receives 0.65×. Inland site 5 is also calm at 0.647× because its belt latitude is only 21°. Median 84 h seasonal pass rates there reach 80.1% for heat and 94.3% for cold. High-latitude H2 is a better second volatility test.
- At 4b, noise SD reaches 3.36 °C and the median 20-year minimum falls from −50.8 to −53.4 °C. For 36 and 84 h cold snaps, median pass rates drop from 66.2% and 84.2% to 49.5% and 69.1%. At H2 (1.266×), the rates are 32.8% and 49.5%. Both sites clear the paired threshold for every start in both durations.
- Coast 7 remains weak. Only 5.8% of 84 h starts clear the seasonal margin in the median history, against 98.6% for the paired measure. Even the best history reaches only 10.5% seasonal.

**Decision for review.** Seasonal rates require an in-window peak at least 8 °C beyond that history's own 20-year eligible-window extreme. Paired rates compare complete events with the same hours without an event. Both use [the prior replay](TEMPERATURE_EXTREMES.md#gate-a-replay), including ramps, disjoint windows and no wrapping past year 20. These are fractions of eligible hourly starts, without storyteller weighting. Every contrast window has a strongest case clearing 8 °C in every history at both durations. If at least half of starts must clear it in the median history, only 6 of 24 windows pass at 36 h and 11 at 84 h. Only 4 and 7 respectively pass in all histories. I recommend retaining the seasonal requirement for records and using paired rates to explain how noticeable events feel. A strong paired result alone cannot meet the owner's record goal. Choose the required share before tuning incident strength. The original volcanic winter and stacking review remains separate.

### Integration proposal for review

- Give ordinary variation an independent opt-in setting. Missing key on migration means off. Preserve the choice across preset changes and suppress it under API only. Keep daily solar swing independent. Consider a Balanced default only after live testing.
- Leave v1 signatures and the solar meaning of `DailySwingFactor` unchanged. Any public variation query needs separate review and a neutral effective value of 1 when disabled.
- Use the same effective multiplier on landing, pinned comparisons and the Weather tab. Show “Day-to-day variation” with the multiplier and a calm, near-vanilla or volatile label using the census cutoffs. Keep ordinary ranges separate from conditional incident extremes and show unavailable data explicitly.
- Check the public inner noise method on the private cached type with patched and unpatched live readings, including the landing delegate and public wrapper. If inlined, move the outdoor correction to `CalculateOutdoorTemperatureAtTile` only when daily variation is included. In that fallback, explicitly scale the unpatched standalone noise used for landing and rain. Never enable both corrections. Separate solar and noise terms in rain calculations. Recover baseline noise by dividing the effective term by our positive multiplier and undo solar scaling independently. Check against absent and API-only controls before shipping.

No runtime changes, confirmation world, incident frequency estimates, live hook checks, crop or survival tests in this round.

## Round 1

**Earlier recommendation, superseded by round 2.** Trial distance alone first in game if coastal moderation is wanted. It removes all three sampled 50 °C days at the tropical coast. The more detailed rule lowers that site's maximum another 0.54 °C and preserves a little more winter variability at the boreal coast. Both affect frost and snow eligibility. Neither has been accepted or applied to gameplay.

## What changed in the replay

The [original simulation](TEMPERATURE_EXTREMES.md#11a-4-results--18-december-2026) held ordinary temperatures fixed. Here each alternative keeps the same seasonal cycle, Balanced solar swing, hourly noise pattern, incident strengths, start windows and ramps. The control reproduces the previous regional incident trial, which has yet to ship. Each profile repeats the same 368,902 possible start/duration pairs for each of the three models. The two profiles matched exactly.

Subtract the seasonal series and local solar term from the captured outdoor series to estimate the game's signed random variation. Scale that residual towards zero, preserving warm and cool deviations symmetrically. The seasonal series repeats the first captured year, so small floating-point differences may remain in the residual. The previous solar check still passes. No direct live noise samples or absent control were collected here.

- **Current** keeps the full variation.
- **Distance** uses `1 − 0.50 × coast`, where coast is one minus saved continentality. Planetsmith already measures distance to sea.
- **Geography** uses `1 − coast × (0.30 + 0.10 × exposure + 0.35 × mild)`. Exposure is the existing prevailing upwind water flag. Mild is `max(0, 1 − seasonal span in °C / 30)`. The seasonal span comes from the saved summer and winter fields. The trial retains 25–100% of ordinary variation. The coefficients are sensitivity choices. Coastal distance already influences seasonal span. These sites cannot establish independent effects of wind and seasonality.
- **Diagnostic only** removes the random component entirely. Site 1 still reaches 44.23 °C. Its warmest quadrum's median daily high is 43.83 °C with current variation and 43.86 °C under geography. Reducing noise addresses unusual peaks, leaving the underlying hot climate intact.

## What matters for play

- Across all nine sites the largest change in a 20-year mean was under 0.004 °C. The largest individual year shifted by 0.166 °C. Unchanged seasonal inputs do not guarantee unchanged realized means.
- Site 2 falls from 953 freezing hours to 656 or 614. Site 3 falls from 123 hours below −10 °C to 4 or 7. Site 4a gains some hours below −10 °C because smaller warm deviations also matter. Check winter thaws, precipitation, heating and crops live before choosing defaults.
- All 14 eligible windows still clear 8 °C at their strongest for both durations. Only four windows clear it at the median for 36 h and five for 84 h under every model. Under geography even the weakest paired rate is 97.68% for short events and 98.75% for long ones. These are different criteria. Rates rise against a lower seasonal high even when the absolute heat-wave peak falls.
- Sites 4b and 8 are fully continental and stay identical. The unchanged tundra cold snap and volcanic winter stack still reaches −50.65 °C.

## Integration investigation

RimWorld 1.7.5041's `TileTemperaturesComp.CachedTileTemperatureData.CalculateOutdoorTemperatureAtTile` adds the inner `OffsetFromDailyRandomVariation(int)` and solar term only for daily variation. The seasonal cache skips both. Live conditions are added later in `CheckCache`. Patching only the public two-argument wrapper would miss the live inner call.

If approved, trial a narrowly scoped postfix on the inner method using the cached tile field. Multiply the returned offset once. Verify the inner signature and actual callers on the installed build, including possible inlining. Use a neutral factor if the feature is off, API-only, unsupported, missing fields or running outside safe access. Keep independent settings, seed, clock, seasonal values and existing solar hook intact. Check compatibility with other offset patches, cached refresh on toggles, world changes and allocation cost. No new saved data.

[LandingTemperature](../src/Game/LandingTemperature.cs) invokes that same inner method before landing. [TileRain.SampleYear](../src/Game/TileRain.cs) currently shares the daily offset between its baseline and local series. If the offset is scaled, undo only our active multiplier in the baseline, as for solar, or the absent rain and snow comparison will be contaminated. Recheck live and pre-landing parity, incident bands, map and caravan readers, freeze crossings, old saves, orbit and pocket maps. Verify actual growing and survival outcomes separately. No settlement or weather-parity claim follows from this replay.

## Reproduction

Use the existing [development captures](STORM_FIXTURES.md). Run `python3 tests/ReleaseChecks/incident_replay.py` first if the control JSON is missing, then `python3 tests/ReleaseChecks/temperature_variation.py`. The [script](../tests/ReleaseChecks/temperature_variation.py) checks the previous incident results and writes `.local/11a/fixtures/variation-{profile}.json`. The [unit tests](../tests/ReleaseChecks/test_temperature_variation.py) cover geography, invalid inputs, residual isolation, year wrapping and exposure counts. No confirmation samples.

### Ordinary weather

Every triple follows the same order, **current / distance / geography**. The factor multiplies the daily variation only. Day change is the mean absolute difference between consecutive daily means. Temperatures and differences use °C. Counts cover 28,800 hourly samples per tile. The reconstructed off range also removes the existing solar adjustment.

| Site | Off range | Factor | Day change | Minimum | Maximum |
|---|---|---|---|---|---|
| 1 | 18.66 to 52.57 | 1.000 / 0.525 / 0.453 | 1.92 / 1.02 / 0.89 | 19.71 / 22.71 / 23.17 | 51.54 / 47.96 / 47.42 |
| 2 | -8.63 to 34.36 | 1.000 / 0.525 / 0.467 | 1.94 / 1.10 / 1.01 | -7.61 / -4.22 / -3.81 | 33.31 / 30.39 / 30.05 |
| 3 | -14.77 to 38.05 | 1.000 / 0.525 / 0.571 | 1.97 / 1.23 / 1.29 | -13.72 / -10.57 / -10.87 | 37.00 / 33.53 / 33.87 |
| 4a | -32.86 to 24.62 | 1.000 / 0.525 / 0.620 | 2.05 / 1.37 / 1.49 | -31.81 / -28.94 / -29.52 | 23.57 / 20.69 / 21.27 |
| 4b | -50.27 to 24.59 | 1.000 / 1.000 / 1.000 | 2.45 / 2.45 / 2.45 | -51.31 / -51.31 / -51.31 | 25.64 / 25.64 / 25.64 |
| 5 | -7.12 to 42.01 | 1.000 / 0.950 / 0.959 | 2.03 / 1.94 / 1.96 | -8.17 / -7.77 / -7.84 | 43.06 / 42.73 / 42.79 |
| 6 | 3.06 to 47.95 | 1.000 / 0.950 / 0.958 | 1.97 / 1.88 / 1.89 | 2.01 / 2.31 / 2.26 | 49.00 / 48.70 / 48.75 |
| 7 | 10.81 to 49.39 | 1.000 / 0.525 / 0.425 | 1.96 / 1.08 / 0.90 | 11.86 / 14.58 / 15.15 | 48.34 / 44.92 / 44.29 |
| 8 | -0.19 to 37.13 | 1.000 / 1.000 / 1.000 | 1.91 / 1.91 / 1.91 | -1.22 / -1.22 / -1.22 | 38.18 / 38.18 / 38.18 |

| Site | Hours below 0 °C | Hours below −10 °C | Hours ≥40 °C | Days ≥50 °C |
|---|---|---|---|---|
| 1 | 0 / 0 / 0 | 0 / 0 / 0 | 5820 / 5457 / 5399 | 3 / 0 / 0 |
| 2 | 953 / 656 / 614 | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 |
| 3 | 4570 / 4525 / 4521 | 123 / 4 / 7 | 0 / 0 / 0 | 0 / 0 / 0 |
| 4a | 16837 / 16841 / 16831 | 10653 / 10756 / 10737 | 0 / 0 / 0 | 0 / 0 / 0 |
| 4b | 19570 / 19570 / 19570 | 15270 / 15270 / 15270 | 0 / 0 / 0 | 0 / 0 / 0 |
| 5 | 586 / 566 / 571 | 0 / 0 / 0 | 48 / 40 / 41 | 0 / 0 / 0 |
| 6 | 0 / 0 / 0 | 0 / 0 / 0 | 1961 / 1948 / 1949 | 0 / 0 / 0 |
| 7 | 0 / 0 / 0 | 0 / 0 / 0 | 1804 / 1532 / 1503 | 0 / 0 / 0 |
| 8 | 7 / 7 / 7 | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 |

### Same incidents on each baseline

H denotes heat and C cold. Site 3 has two separate cold windows. Missing rows have no eligible starts. Peak is the strongest 84 h in-window extreme in °C. Seasonal % compares against that model’s own 20-year ordinary window record. Paired % compares the complete incident with the same hours on the same model without the incident. Both require at least 8 °C. Percentages count eligible hourly starts, including the ramp, without storyteller probabilities.

| Site | Peak | Seasonal % 36 h | Seasonal % 84 h | Paired % 36 h | Paired % 84 h |
|---|---|---|---|---|---|
| 1 H1 | 62.28 / 58.70 / 58.16 | 0.9 / 4.3 / 6.6 | 2.2 / 9.1 / 14.0 | 95.9 / 99.5 / 99.8 | 98.3 / 99.8 / 99.9 |
| 2 H1 | 43.63 / 40.71 / 40.37 | 6.1 / 19.2 / 22.2 | 13.7 / 39.2 / 44.6 | 94.6 / 99.2 / 99.6 | 97.7 / 99.8 / 99.9 |
| 2 C1 | -19.75 / -16.36 / -15.95 | 5.5 / 22.9 / 27.6 | 12.0 / 36.5 / 39.6 | 98.9 / 100.0 / 100.0 | 99.5 / 100.0 / 100.0 |
| 3 H1 | 48.17 / 44.71 / 45.04 | 5.3 / 19.5 / 17.4 | 11.7 / 37.2 / 34.5 | 96.6 / 99.7 / 99.5 | 98.6 / 99.9 / 99.8 |
| 3 C1 | -24.83 / -22.09 / -22.35 | 7.6 / 25.4 / 23.7 | 16.0 / 40.6 / 39.0 | 99.8 / 100.0 / 100.0 | 99.9 / 100.0 / 100.0 |
| 3 C2 | -23.62 / -21.28 / -21.50 | 12.0 / 23.8 / 22.1 | 16.2 / 25.3 / 24.6 | 99.5 / 100.0 / 100.0 | 99.7 / 100.0 / 100.0 |
| 4a C1 | -23.69 / -21.49 / -21.91 | 8.7 / 17.5 / 14.3 | 16.2 / 26.0 / 22.4 | 99.9 / 100.0 / 100.0 | 100.0 / 100.0 / 100.0 |
| 4b C1 | -34.92 / -34.92 / -34.92 | 60.5 / 60.5 / 60.5 | 79.7 / 79.7 / 79.7 | 100.0 / 100.0 / 100.0 | 100.0 / 100.0 / 100.0 |
| 5 H1 | 59.33 / 59.01 / 59.07 | 42.8 / 46.8 / 46.2 | 61.9 / 64.3 / 64.1 | 100.0 / 100.0 / 100.0 | 100.0 / 100.0 / 100.0 |
| 5 C1 | -27.32 / -26.91 / -26.99 | 63.6 / 66.8 / 66.1 | 80.3 / 81.9 / 81.5 | 100.0 / 100.0 / 100.0 | 100.0 / 100.0 / 100.0 |
| 6 H1 | 65.12 / 64.83 / 64.87 | 34.3 / 36.7 / 36.7 | 47.7 / 49.0 / 49.0 | 100.0 / 100.0 / 100.0 | 100.0 / 100.0 / 100.0 |
| 7 H1 | 58.05 / 54.63 / 54.00 | 0.7 / 2.6 / 3.5 | 1.9 / 6.0 / 7.4 | 90.2 / 96.4 / 97.7 | 95.4 / 98.1 / 98.7 |
| 8 H1 | 53.93 / 53.93 / 53.93 | 53.2 / 53.2 / 53.2 | 78.8 / 78.8 / 78.8 | 100.0 / 100.0 / 100.0 | 100.0 / 100.0 / 100.0 |
| 8 C1 | -19.75 / -19.75 / -19.75 | 89.9 / 89.9 / 89.9 | 94.2 / 94.2 / 94.2 | 100.0 / 100.0 / 100.0 | 100.0 / 100.0 / 100.0 |

### Winter and stacking

Coldest temperatures in °C. Winter alone uses unrestricted starts. Both 7.5 and 40 days gave the same minimum. The two stack cases use a complete 84 h cold snap with volcanic winter starting simultaneously or 48 hours earlier. Site 3 shows the colder of its two windows.

| Site | Winter alone | Simultaneous | Winter first |
|---|---|---|---|
| 1 | 15.29 / 18.29 / 18.75 | — | — |
| 2 | -11.86 / -8.47 / -8.06 | -24.00 / -20.61 / -20.20 | -24.00 / -20.61 / -20.20 |
| 3 | -18.32 / -15.17 / -15.48 | -29.68 / -27.44 / -27.65 | -29.68 / -27.44 / -27.65 |
| 4a | -36.59 / -33.72 / -34.29 | -33.54 / -31.33 / -31.77 | -33.54 / -31.33 / -31.77 |
| 4b | -59.17 / -59.17 / -59.17 | -50.65 / -50.65 / -50.65 | -50.65 / -50.65 / -50.65 |
| 5 | -14.88 / -14.47 / -14.55 | -34.02 / -33.62 / -33.69 | -34.02 / -33.62 / -33.69 |
| 6 | -4.63 / -4.33 / -4.38 | — | — |
| 7 | 7.86 / 10.58 / 11.15 | — | — |
| 8 | -7.70 / -7.70 / -7.70 | -26.24 / -26.24 / -26.24 | -26.24 / -26.24 / -26.24 |
