# Regional temperature incidents · 18 December 2026

> **In ordinary play since 11i-1 · 19 December 2026.** Storms and temperature extremes now follow the player's settings and are on by default. See [the record](archive/IMPLEMENTATION_PLAN_1.0.0.md#integration-11i1). Notes below that call them dormant, trial only or test-only describe the time they were written.

## Owner decisions after review · 18 December 2026

These supersede the moderation and taper below; see the [review](archive/IMPLEMENTATION_PLAN_1.0.0.md#temperature-incidents-review). A heat wave or cold snap must go clearly beyond the site's ordinary seasonal extremes. Vanilla's fixed offsets are replaced by a magnitude derived from latitude band, continentality, prevailing wind and sea exposure, and seasonal contrast, which moderates the event but never cancels it. Drop the taper to the 6–36 °C safe range: no survivability guarantee, and local hazards such as Odyssey heat vents stay untouched. Simulate combinations with the storyteller's other weather-related conditions before accepting them. The trial results below remain as evidence of the earlier approach. [Follow-up decisions](archive/IMPLEMENTATION_PLAN_1.0.0.md#temperature-incidents-scope): measure against the ordinary extreme of the eligible season, include volcanic winter, compute each tile's magnitude on demand and keep it fixed, leave quest timing out of the Weather tab, and let storms run during incidents under the normal temperature limits.

## Decision and player experience

The storyteller keeps the timing, eligibility, duration and letters for heat waves and cold snaps. Local Weather should moderate the incident's temperature offset using local climate. Never alter pawn health stats, remove a naturally harsh winter or guarantee that a colony can survive everywhere. Keep ordinary storm eligibility tied to actual outdoor temperature. Test overlaps before accepting combined hazards.

Show possible incident extremes as approximate bands on the chart, in tooltips and in comparisons. The preview uses 5 °C bands, so a heat wave might reach 35–40 °C. Band widths are a presentation choice and carry no probability or guarantee. Keep precise results in developer evidence only.

The Weather tab should show daytime and nighttime averages, the ordinary hourly range and separate conditional incident extremes per quadrum. Use the same model for landing, a pinned comparison and a loaded map. Show a missing estimate explicitly. Avoid suggesting a probability, a date, a guaranteed maximum or a survivability rating. Include the ordinary extremes even when they exceed the incident-window extremes. The [review sheet generator](../tests/ReleaseChecks/temperature_preview.py) makes an offline prototype. The game UI is unchanged.

## Inputs verified on this installation

- Planetsmith 2.3.1 ContinentalityPass measures distance from the sea in scale-adjusted tile widths, saturating at 20. Counting distance again would double the effect. SeasonalityPass already incorporates continentality into seasonal amplitude. Compare each added input against a simpler model.
- AridityPass gives effective moisture, annual rain divided by potential evaporation. Larger means wetter. This is neither relative humidity nor current soil moisture. Cold tundra can score as damp. Test heat and cold separately before retaining moisture. The existing daily swing already uses both aridity and continentality.
- RimWorld 1.7.5041 Human base comfort is 16–26 °C. GenTemperature.SafeTemperatureRange extends both ends by 10 °C. The reference is **6–36 °C** without apparel or pawn-specific modifiers. These are exposure thresholds, not instant death temperatures. Use them for comparison only. No per-pawn simulation or global outdoor temperature clamp.
- The incident workers test seasonal temperature at the start (heat ≥20 °C, cold strictly between 0 and 15 °C). TemperatureOffset ramps over 12,000 ticks at both ends. GameConditionManager aggregates offsets, including parent conditions. A future hook must isolate only the two supported map-local contributions, preserve other sources and avoid recursively reading adjusted outdoor temperature. Leave API-only, unsupported conditions and missing data untouched.

## Conditional stress test

[Pickle](../Mod/Pickle/Features/temperature-extremes.feature) sampled 20 local years at hourly midpoints after reload, 28,800 samples per tile. Each of the nine [development sites](STORM_FIXTURES.md) used Balanced on Core and all DLCs. The two profiles produced identical summaries. The current climograph's day/night averages matched the reconstructed no-noise means within 0.001 °C.

[Replay](../tests/ReleaseChecks/temperature_extremes.py) tries every temperature-eligible hourly start, a maximum ordinary duration of 84 hours and 4.8-hour ramps including year crossings. It takes the strongest available offset at each hour. These are alternative cases. They cannot all happen in one year. No actual storyteller runs, frequency estimate, repeated-event sequence, other incidents or pawn losses are simulated. The comparison uses vanilla incident offsets on the same Balanced baseline.

| Site | Ordinary middle 90% °C | Ordinary sampled min to max °C | Heat peak, vanilla → trial °C | Cold trough, vanilla → trial °C |
|---|---:|---:|---:|---:|
| 1 Tropical coast | 26.4 to 43.7 | 19.7 to 51.5 | 68.5 → 54.9 | — |
| 2 Monsoon coast | 0.9 to 25.7 | −7.6 to 33.3 | 50.3 → 35.3 | −27.6 → −10.3 |
| 3 Temperate coast | −5.2 to 27.6 | −13.7 to 37.0 | 54.0 → 37.0 | −31.9 → −17.4 |
| 4a Boreal coast | −23.2 to 15.1 | −31.8 to 23.6 | — | −35.1 → −20.7 |
| 4b Inland tundra | −40.7 to 16.3 | −51.3 to 25.6 | — | −40.4 → −37.4 |
| 5 Extreme desert | 2.1 to 34.2 | −8.2 to 43.1 | 60.1 → 43.1 | −28.2 → −14.0 |
| 6 Desert | 10.3 to 41.0 | 2.0 to 49.0 | 66.0 → 55.0 | — |
| 7 Typhoon coast | 18.8 to 40.5 | 11.9 to 48.3 | 65.3 → 50.4 | — |
| 8 Sheltered interior | 6.8 to 30.1 | −1.2 to 38.2 | 55.2 → 38.2 | −21.2 → −1.2 |

A dash means no eligible start. A cold snap can be milder than the ordinary winter minimum because it starts in a warmer season. Site 4b is southern tundra, not a North Pole test.

## Trial only

For comparison use 25% of vanilla strength plus 60% times continentality times seasonal temperature span scaled to 30 °C, plus 15% times dryness. Clamp each scaled input to 0–1. Dryness uses the existing 0.8 aridity threshold. Scale the vanilla +17 or −20 °C contribution and preserve the time ramp. These are sensitivity choices, not established physical coefficients.

On site 8, coast alone allowed 55.2 °C. Including seasonal contrast reduced this to 46.7 °C. Adding moisture gave 46.5 °C. Geography alone still produced a large excursion.

The last trial treats heat and cold independently. When the ordinary 95th percentile is at most 36 °C, taper only the extra heat as the current unmodified temperature approaches 36 °C. Mirror this for the fifth percentile and 6 °C. For remaining room H ≥ 0 and requested incident magnitude A > 0, use A × (1 − exp(−H/A)). As the relevant percentile goes beyond the reference, blend back to the geographic magnitude over 10 °C. Already extreme ordinary weather stays extreme. Site 8 gained no new hours beyond either reference limit under this test, though the largest individual shifts reached +8.1 and −8.9 °C.

**Limitations before implementation.** Only site 8 qualified as mild on both sides. Site 5 also qualified on the hot side despite its desert climate. The taper can flatten peaks and make some incident letters misleading. Compare a simpler fixed regional cap and test additional mild inland/coastal and polar samples on development worlds. Check whether moisture adds independent value. Use a bounded map-free approximation instead of the 20-year replay in game. Verify ordinary and conditional ranges against live incidents, including starts near season boundaries, save/load, overlapping conditions, identical inputs on multiple maps, disabled settings and measured performance. Keep the confirmation planet untouched.

## Gate A replay

[11a-4 assignment and later checks](archive/IMPLEMENTATION_PLAN_1.0.0.md#incident-work-plan) · proposed method for review. Preserve the table above as historical evidence.

1. Join Core and all-DLC temperature rows to their respective development metadata by site and tile. Verify world, profile and all nine identities. Compare a simple coast-to-interior gradient with additions for latitude belt, seasonal span and prevailing over-water exposure. Continentality already measures coastal distance. Show how each addition changes matched sites. Use one fixed climate response with separate scales for +17, −20 and −7 °C. No comfort taper or upper cap.
2. Compare three cases at identical hours and daily variation. Reconstruct Local Weather off by removing only the extra solar swing from ordinary Balanced samples and using vanilla incidents. Verify the solar formula, local tick alignment and captured swing factor against the eight recorded day/night means per site. Label this a reconstruction pending live absent validation. Also show Balanced with vanilla incidents to isolate the effect of changing incident strength, then Balanced with the proposal.
3. For each eligible start window use the ordinary maximum for heat (seasonal ≥20 °C) or minimum for cold (0 < seasonal <15 °C). Separate disjoint windows and join across year rollover. Replay complete events, including tails beyond eligibility. Report peaks within the window separately from later peaks. Compare the same hours without the incident to flag seasonal drift. Mark no eligible starts explicitly.
4. Report ordinary extreme, incident extreme and positive exceedance in °C (heat peak minus ordinary high, ordinary low minus cold trough). Show the range of tile offsets and the weakest site. **Trial threshold for owner review** is 8 °C beyond the eligible window extreme for the heat or cold stress case, one degree beyond ordinary ±7 °C variation. Also report the median, worst and fraction below threshold across individual eligible starts at short and long durations. The maximum over alternative starts cannot establish that every event clears the margin. Report misses without adjusting strength by start date.
5. Preserve the 12,000-tick heat and cold ramps. Evaluate volcanic winter separately over 7.5–40 days with 50,000-tick ramps and no heat or cold start filter. Report sustained cooling and the cold snap overlap with aligned and staggered ramps against the same hours. At full strength the vanilla pair adds −27 °C. Show each contribution and total before and after scaling. Keep the long cooling effect separate from the proposed short-event threshold for owner review.

## 11a-4 results · 18 December 2026

**The 8 °C stress test passes in all 14 windows at both durations. It is a poor description of a typical coastal event.** At the typhoon coast the ordinary high is 48.34 °C and the hottest simulated heat wave reaches 58.05 °C. Only 542 of 28,717 long starts beat that high by 8 °C. The median heat wave peaks 1.02 °C below the ordinary high. Yet 95.43% raise the peak by 8 °C relative to the same hours without an incident. Even vanilla offsets clear the seasonal threshold in only 41.50% of long starts there.

**Recommendation for review.** Keep the 8 °C seasonal test for possible extremes. Also report the paired effect for typical gameplay. If most events must break the seasonal record by that margin, the trial needs revision. Only five of 14 windows reach 50% at 84 h and four at 36 h. Do not tune from a maximum alone. At the other end, the tundra stack already exceeds vanilla cooling by 3.28 °C.

### Method and controls

Run `python3 tests/ReleaseChecks/incident_replay.py` with the [development captures](STORM_FIXTURES.md) in `.local/11a/fixtures`. The [replay](../tests/ReleaseChecks/incident_replay.py) writes `incidents-{profile}.json`. Both profiles matched exactly across 368,902 complete start/duration pairs each. They repeat the same weather samples. Temperature files identify sites by code and tile, with profile from filename and world verified against the matching metadata. Solar reconstruction matched all 72 means per profile within 0.000001 °C. Off remains an estimate until checked live.

The trial multiplies +17, −20 and −7 °C by a single factor. Start at 0.50, add 0.30 × continentality, 0.10 per 60° of absolute wind belt latitude, 0.10 per 40 °C of summer–winter span and 0.10 for land upwind. These are provisional sensitivity weights. The base keeps short-event offsets above 8 °C even at zero contributions. No upper cap, taper or second distance term. Only the measured seasonal span from metadata is used for strength. No per-start adjustment.

H and C denote heat and cold. Numbers distinguish disjoint start windows in local year order. Site 3 has two cold windows. Windows at 4a, 5 and 6 cross year end. Missing incidents had no eligible start. Each hourly midpoint is a possible start, including age zero at zero strength. The last eligible hour can therefore contribute no in-window change. Full events include both ramps. No quest, probability, live survival or scheduling claim follows from these overlapping samples.

### Share of starts clearing 8 °C

Seasonal compares the in-window peak or trough with the most extreme ordinary hour in that same eligible window across 20 years. Paired compares the complete event with the same hours without it. Vanilla uses unscaled incidents on Balanced. All other columns use the trial.

| Window | 36 h seasonal % | 84 h seasonal % | 84 h vanilla % | 36 h paired % | 84 h paired % |
|---|---|---|---|---|---|
| 1 H1 | 0.91 | 2.25 | 56.29 | 95.90 | 98.31 |
| 2 H1 | 6.06 | 13.66 | 95.86 | 94.65 | 97.75 |
| 2 C1 | 5.47 | 11.98 | 80.03 | 98.85 | 99.52 |
| 3 H1 | 5.32 | 11.71 | 77.58 | 96.64 | 98.58 |
| 3 C1 | 7.57 | 15.95 | 76.30 | 99.79 | 99.92 |
| 3 C2 | 12.05 | 16.24 | 54.62 | 99.48 | 99.65 |
| 4a C1 | 8.68 | 16.19 | 63.69 | 99.85 | 99.98 |
| 4b C1 | 60.46 | 79.75 | 56.08 | 100.00 | 100.00 |
| 5 H1 | 42.80 | 61.85 | 69.17 | 100.00 | 100.00 |
| 5 C1 | 63.64 | 80.26 | 85.53 | 100.00 | 100.00 |
| 6 H1 | 34.31 | 47.68 | 52.33 | 100.00 | 100.00 |
| 7 H1 | 0.72 | 1.89 | 41.50 | 90.23 | 95.43 |
| 8 H1 | 53.15 | 78.82 | 92.52 | 99.98 | 100.00 |
| 8 C1 | 89.86 | 94.21 | 95.27 | 100.00 | 100.00 |

### Seasonal stress cases

Each cell gives ordinary extreme → 84 h in-window extreme (exceedance), in °C. Off removes the solar adjustment and uses vanilla incidents. Vanilla keeps Balanced day/night swings. The last column shows the trial extreme strictly after the start window closes, among events spilling over. A dash means no boundary.

| Window | First local hour / hours eligible | Off | Vanilla | Trial | Tail |
|---|---|---|---|---|---|
| 1 H1 | 0 / 1440 | 52.57 → 69.57 (17.00) | 51.54 → 68.54 (17.00) | 51.54 → 62.28 (10.74) | — |
| 2 H1 | 1058 / 284 | 34.36 → 51.36 (17.00) | 33.31 → 50.31 (17.00) | 33.31 → 43.63 (10.32) | 39.60 |
| 2 C1 | 74 / 812 | -8.63 → -28.63 (20.00) | -7.61 → -27.61 (20.00) | -7.61 → -19.75 (12.14) | -6.48 |
| 3 H1 | 1009 / 378 | 38.05 → 55.05 (17.00) | 37.00 → 54.00 (17.00) | 37.00 → 48.17 (11.17) | 39.43 |
| 3 C1 | 51 / 315 | -12.73 → -32.73 (20.00) | -11.69 → -31.69 (20.00) | -11.69 → -24.83 (13.15) | -25.08 |
| 3 C2 | 590 / 315 | -11.52 → -31.52 (20.00) | -10.47 → -30.47 (20.00) | -10.47 → -23.62 (13.15) | -8.09 |
| 4a C1 | 895 / 604 | -11.07 → -31.07 (20.00) | -10.05 → -30.05 (20.00) | -10.05 → -23.69 (13.65) | -28.76 |
| 4b C1 | 959 / 478 | -11.44 → -31.44 (20.00) | -12.49 → -32.49 (20.00) | -12.49 → -34.92 (22.43) | -42.80 |
| 5 H1 | 157 / 642 | 42.01 → 59.01 (17.00) | 43.06 → 60.06 (17.00) | 43.06 → 59.33 (16.28) | 49.65 |
| 5 C1 | 909 / 578 | -7.12 → -27.12 (20.00) | -8.17 → -28.17 (20.00) | -8.17 → -27.32 (19.15) | -17.22 |
| 6 H1 | 1417 / 1002 | 47.95 → 64.95 (17.00) | 49.00 → 66.00 (17.00) | 49.00 → 65.12 (16.12) | 48.44 |
| 7 H1 | 0 / 1440 | 49.39 → 66.39 (17.00) | 48.34 → 65.34 (17.00) | 48.34 → 58.05 (9.71) | — |
| 8 H1 | 913 / 572 | 37.13 → 54.13 (17.00) | 38.18 → 55.18 (17.00) | 38.18 → 53.93 (15.75) | 47.76 |
| 8 C1 | 288 / 382 | -0.19 → -20.19 (20.00) | -1.22 → -21.22 (20.00) | -1.22 → -19.75 (18.53) | -18.15 |

### Individual starts

Worst, median and best are trial exceedances in °C within the start window. Negative values fall short of the ordinary extreme. Complete % allows the event to finish beyond the window, using the same ordinary reference. Omitted starts would need a 21st year.

| Window | Hours | Starts | Omitted | Worst | Median | Best | Below 8 °C | Complete % ≥8 |
|---|---|---|---|---|---|---|---|---|
| 1 H1 | 36 | 28765 | 35 | -9.84 | 0.66 | 10.74 | 28503 | 0.91 |
| 1 H1 | 84 | 28717 | 83 | -5.36 | 2.23 | 10.74 | 28071 | 2.25 |
| 2 H1 | 36 | 5680 | 0 | -16.07 | 4.08 | 10.32 | 5336 | 6.06 |
| 2 H1 | 84 | 5680 | 0 | -16.07 | 5.57 | 10.32 | 4904 | 13.66 |
| 2 C1 | 36 | 16240 | 0 | -25.23 | 2.10 | 12.14 | 15351 | 5.47 |
| 2 C1 | 84 | 16240 | 0 | -25.23 | 4.03 | 12.14 | 14295 | 11.98 |
| 3 H1 | 36 | 7560 | 0 | -17.45 | 3.03 | 11.17 | 7158 | 5.32 |
| 3 H1 | 84 | 7530 | 30 | -17.45 | 4.39 | 11.17 | 6648 | 11.71 |
| 3 C1 | 36 | 6300 | 0 | -11.29 | 1.86 | 13.15 | 5823 | 8.89 |
| 3 C1 | 84 | 6300 | 0 | -11.29 | 4.38 | 13.15 | 5295 | 25.51 |
| 3 C2 | 36 | 6300 | 0 | -35.68 | 1.47 | 13.15 | 5541 | 12.05 |
| 3 C2 | 84 | 6300 | 0 | -35.68 | 1.95 | 13.15 | 5277 | 16.24 |
| 4a C1 | 36 | 12045 | 35 | -15.25 | 1.38 | 13.65 | 11000 | 10.45 |
| 4a C1 | 84 | 11997 | 83 | -15.25 | 3.22 | 13.65 | 10055 | 20.11 |
| 4b C1 | 36 | 9528 | 32 | -16.86 | 9.07 | 22.43 | 3767 | 63.40 |
| 4b C1 | 84 | 9480 | 80 | -16.86 | 11.62 | 22.43 | 1920 | 82.70 |
| 5 H1 | 36 | 12840 | 0 | -29.90 | 7.42 | 16.28 | 7345 | 42.80 |
| 5 H1 | 84 | 12840 | 0 | -29.90 | 9.20 | 16.28 | 4898 | 61.85 |
| 5 C1 | 36 | 11525 | 35 | -28.47 | 9.24 | 19.15 | 4191 | 64.11 |
| 5 C1 | 84 | 11477 | 83 | -28.47 | 10.65 | 19.15 | 2265 | 81.58 |
| 6 H1 | 36 | 20017 | 23 | -25.58 | 5.59 | 16.12 | 13150 | 34.31 |
| 6 H1 | 84 | 20017 | 23 | -25.58 | 7.54 | 16.12 | 10473 | 47.68 |
| 7 H1 | 36 | 28765 | 35 | -14.13 | -2.37 | 9.71 | 28559 | 0.72 |
| 7 H1 | 84 | 28717 | 83 | -11.19 | -1.02 | 9.71 | 28175 | 1.89 |
| 8 H1 | 36 | 11405 | 35 | -19.72 | 8.21 | 15.75 | 5343 | 53.27 |
| 8 H1 | 84 | 11357 | 83 | -19.72 | 9.66 | 15.75 | 2405 | 79.06 |
| 8 C1 | 36 | 7640 | 0 | -23.43 | 11.38 | 18.53 | 775 | 93.77 |
| 8 C1 | 84 | 7640 | 0 | -23.43 | 12.79 | 18.53 | 442 | 99.63 |

### Sensitivity to climate inputs

Cumulative 84 h seasonal pass percentages with Balanced ordinary temperatures. Each column adds one term to the previous model. Exposure adds strength only when the wind arrives over land. The terms are correlated in these fixtures, so this comparison cannot establish their independent predictive value.

| Window | Coast | + belt | + span | + wind |
|---|---|---|---|---|
| 1 H1 | 0.27 | 0.27 | 0.28 | 2.25 |
| 2 H1 | 1.55 | 6.06 | 13.66 | 13.66 |
| 2 C1 | 4.47 | 7.36 | 11.98 | 11.98 |
| 3 H1 | 3.07 | 8.11 | 11.71 | 11.71 |
| 3 C1 | 4.05 | 9.33 | 15.95 | 15.95 |
| 3 C2 | 4.35 | 9.38 | 16.24 | 16.24 |
| 4a C1 | 4.42 | 8.48 | 16.19 | 16.19 |
| 4b C1 | 27.90 | 42.04 | 59.05 | 79.75 |
| 5 H1 | 25.36 | 32.59 | 45.25 | 61.85 |
| 5 C1 | 36.69 | 44.94 | 62.95 | 80.26 |
| 6 H1 | 20.59 | 27.06 | 33.13 | 47.68 |
| 7 H1 | 0.80 | 1.34 | 1.89 | 1.89 |
| 8 H1 | 38.06 | 38.48 | 48.95 | 78.82 |
| 8 C1 | 88.15 | 88.42 | 91.30 | 94.21 |

### Volcanic winter

All values in °C. Full offsets apply even at sites where a seasonal gate prevents a short incident from starting. Winter mean is the average change throughout one event at the two duration endpoints. Troughs span all possible hourly starts. Both lengths give the same minimum here.

| Site | Heat | Cold | Winter | Winter mean 7.5 / 40 days | Winter trough off / vanilla / trial |
|---|---|---|---|---|---|
| 1 | 10.74 | -12.63 | -4.42 | -3.93 / -4.33 | 11.66 / 12.71 / 15.29 |
| 2 | 10.32 | -12.14 | -4.25 | -3.78 / -4.16 | -15.63 / -14.61 / -11.86 |
| 3 | 11.17 | -13.15 | -4.60 | -4.09 / -4.51 | -21.77 / -20.72 / -18.32 |
| 4a | 11.60 | -13.65 | -4.78 | -4.25 / -4.68 | -39.86 / -38.81 / -36.59 |
| 4b | 19.07 | -22.43 | -7.85 | -6.98 / -7.69 | -57.27 / -58.31 / -59.17 |
| 5 | 16.28 | -19.15 | -6.70 | -5.96 / -6.56 | -14.12 / -15.17 / -14.88 |
| 6 | 16.12 | -18.97 | -6.64 | -5.90 / -6.50 | -3.94 / -4.99 / -4.63 |
| 7 | 9.71 | -11.43 | -4.00 | -3.55 / -3.92 | 3.81 / 4.86 / 7.86 |
| 8 | 15.75 | -18.53 | -6.49 | -5.77 / -6.35 | -7.19 / -8.22 / -7.70 |

### Cold snap during volcanic winter

Trial full drop sums the two signed offsets above. Vanilla full drop is −27 °C. Each pair gives the coldest complete 84 h event with simultaneous starts / with winter starting 48 h earlier. Even the shortest winter stays active past the cold snap in both cases. These are offset stress tests, without storyteller scheduling.

| Window | Trial full drop | Off | Vanilla | Trial |
|---|---|---|---|---|
| 2 C1 | -16.39 | -35.63 / -35.63 | -34.61 / -34.61 | -24.00 / -24.00 |
| 3 C1 | -17.75 | -39.96 / -39.96 | -38.93 / -38.93 | -29.68 / -29.68 |
| 3 C2 | -17.75 | -38.24 / -38.52 | -37.19 / -37.47 | -27.94 / -28.22 |
| 4a C1 | -18.42 | -43.17 / -43.17 | -42.12 / -42.12 | -33.54 / -33.54 |
| 4b C1 | -30.28 | -46.32 / -46.32 | -47.37 / -47.37 | -50.65 / -50.65 |
| 5 C1 | -25.85 | -34.12 / -34.12 | -35.17 / -35.17 | -34.02 / -34.02 |
| 8 C1 | -25.02 | -27.19 / -27.19 | -28.22 / -28.22 | -26.24 / -26.24 |
