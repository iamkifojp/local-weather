# 1U-2 · Tropical steering winds

## Registration · 27 December 2026 · Codex

The owner froze [1U FZ](1u-upper-wind.md), accepted the confirmation issue and approved one round with two safeguards. Protect the equatorial Atlantic and measure the actual steering blend alongside upper wind. No reserved worlds, game launch, new observations or second round.

### Candidates and fixed strength

[steering_1u2.py](../../tools/atmosphere/steering_1u2.py) runs after FZ. Compare unchanged FZ, warm ocean only (`water`) and warm ocean plus summer land (`water_land`). The hypothesis is that heating builds a high aloft on the poleward side, with westward wind on its equatorward flank. The 1U diagnostic established a missing longitudinal pattern. Its cause remains a hypothesis.

Use the positive departure of sea-level temperature from the latitude mean, capped at 4 °C to limit continental extremes. Weight by ocean fraction, optionally adding land fraction times the positive local summer phase (land phase times tanh of latitude divided by 5°). Fade between 20° and 30° and smooth over 6°. Divide heating smoothly between hemispheres over 6° around the equator. Spread each contribution with a 10° Gaussian centred at 16° into its hemisphere plus 0.55 times signed source latitude. This places the response to equatorial through 20° heating around 16–27°.

Rotate the gradient clockwise in the north and counterclockwise in the south. Use **60 m/s per °C per degree of arc**. A broad 1 °C contrast over 10° gives 6 m/s, comparable to the 3–6 m/s missing east–west component in 1U. Fade from 30° to 45°, then subtract both component means at each latitude. These are modelling assumptions fixed before scoring. No basin inputs or pressure feedback.

### Decision rules

Run `python3 -B -m tools.atmosphere.run_1u2` once. [Runner](../../tools/atmosphere/run_1u2.py) uses 1U dates, scales, area weights, calm rules and masks. Compare unrounded values. Save tables, change maps and hashes under `.local/atmosphere/1u2/`.

- Earth and three development worlds. Exact frozen pressure and lower wind components, no nonfinite values, seam flags or wrap errors. Both latitude means preserved within 1e-12 m/s. Retain 1U marks 3–5 for winter jet latitude, tropical ratio and spin limit. Report peak additions and locations with maps.
- Earth. Score both 250 hPa and the equal 850/250 vector blend against the corresponding ERA5 fields in every 1E basin-season. Basin gates use the blend. NW Pacific summer and autumn each need ≥50% within 45° and ≤25% over 90°. Australia/SW Pacific DJF must improve both shares strictly. Elsewhere allow at most 5 percentage points less agreement and 5 points more opposition per basin-season.
- Earth 250 hPa. Pool four dates for direction. Reduce equatorial Pacific opposition strictly. Equatorial Atlantic opposition cannot increase and agreement cannot fall. Maintain or improve world agreement and the mean of four global vector RMSEs.
- Only a complete pass qualifies. Choose lower mean vector RMSE then water alone on a tie. Otherwise retain FZ and carry steering to 3A.
