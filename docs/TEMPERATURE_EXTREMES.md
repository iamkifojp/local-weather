# Regional temperature incidents · 18 December 2026

## Owner decisions after review · 18 December 2026

These supersede the moderation and taper below; see the [review](../IMPLEMENTATION_PLAN.md#temperature-incidents-review). A heat wave or cold snap must go clearly beyond the site's ordinary seasonal extremes. Vanilla's fixed offsets are replaced by a magnitude derived from latitude band, continentality, prevailing wind and sea exposure, and seasonal contrast, which moderates the event but never cancels it. Drop the taper to the 6–36 °C safe range: no survivability guarantee, and local hazards such as Odyssey heat vents stay untouched. Simulate combinations with the storyteller's other weather-related conditions before accepting them. The trial results below remain as evidence of the earlier approach. [Follow-up decisions](../IMPLEMENTATION_PLAN.md#temperature-incidents-scope): measure against the ordinary extreme of the eligible season, include volcanic winter, compute each tile's magnitude on demand and keep it fixed, leave quest timing out of the Weather tab, and let storms run during incidents under the normal temperature limits.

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

[11a-4 assignment and later checks](../IMPLEMENTATION_PLAN.md#incident-work-plan) · proposed method for review. Preserve the table above as historical evidence.

1. Join Core and all-DLC temperature rows to their respective development metadata by site and tile. Verify world, profile and all nine identities. Compare a simple coast-to-interior gradient with additions for latitude belt, seasonal span and prevailing over-water exposure. Continentality already measures coastal distance. Show how each addition changes matched sites. Use one fixed climate response with separate scales for +17, −20 and −7 °C. No comfort taper or upper cap.
2. Compare three cases at identical hours and daily variation. Reconstruct Local Weather off by removing only the extra solar swing from ordinary Balanced samples and using vanilla incidents. Verify the solar formula, local tick alignment and captured swing factor against the eight recorded day/night means per site. Label this a reconstruction pending live absent validation. Also show Balanced with vanilla incidents to isolate the effect of changing incident strength, then Balanced with the proposal.
3. For each eligible start window use the ordinary maximum for heat (seasonal ≥20 °C) or minimum for cold (0 < seasonal <15 °C). Separate disjoint windows and join across year rollover. Replay complete events, including tails beyond eligibility. Report peaks within the window separately from later peaks. Compare the same hours without the incident to flag seasonal drift. Mark no eligible starts explicitly.
4. Report ordinary extreme, incident extreme and positive exceedance in °C (heat peak minus ordinary high, ordinary low minus cold trough). Show the range of tile offsets and the weakest site. **Trial threshold for owner review** is 8 °C beyond the eligible window extreme for the heat or cold stress case, one degree beyond ordinary ±7 °C variation. Also report the median, worst and fraction below threshold across individual eligible starts at short and long durations. The maximum over alternative starts cannot establish that every event clears the margin. Report misses without adjusting strength by start date.
5. Preserve the 12,000-tick heat and cold ramps. Evaluate volcanic winter separately over 7.5–40 days with 50,000-tick ramps and no heat or cold start filter. Report sustained cooling and the cold snap overlap with aligned and staggered ramps against the same hours. At full strength the vanilla pair adds −27 °C. Show each contribution and total before and after scaling. Keep the long cooling effect separate from the proposed short-event threshold for owner review.
