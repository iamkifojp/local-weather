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

## Results · 27 December 2026 · Codex

**Retain FZ.** Registered at `5036788`, scored once with the command above. Neither addition met the NW Pacific opposition limit. The row means moved by at most 7.41 × 10⁻¹⁶ m/s. All jet checks passed with exact lower winds and pressures, no seam or wrap errors and no nonfinite values.

Each pair below gives the percentage within 45° / over 90° wrong. The steering blend uses equal weights on both sides of the comparison. Rounded values are for display only.

| Region and wind | FZ | Water | Water + summer land |
|---|---:|---:|---:|
| NW Pacific JJA, upper | 38.28 / 52.53 | 38.28 / 51.87 | 27.61 / 57.82 |
| NW Pacific JJA, blend | 57.00 / 38.50 | 57.00 / 38.50 | 47.23 / 44.96 |
| NW Pacific SON, upper | 39.18 / 50.83 | 39.18 / 50.15 | 38.49 / 50.83 |
| NW Pacific SON, blend | 61.59 / 29.36 | 62.29 / 29.36 | 61.59 / 31.47 |
| Australia/SW Pacific DJF, blend | 28.21 / 58.18 | 29.72 / 56.66 | 28.30 / 52.13 |
| Equatorial Pacific, upper | 36.91 / 43.90 | 37.00 / 43.90 | 37.10 / 43.71 |
| Equatorial Atlantic, upper | 49.16 / 33.33 | 49.40 / 33.33 | 49.40 / 33.33 |
| World, upper | 87.05 / 5.96 | 87.14 / 5.90 | 86.92 / 5.74 |
| Mean global vector RMSE (m/s) | 8.2532 | 8.2507 | 8.2822 |

- Water reduced upper opposition slightly in both NW Pacific seasons but made no difference to blend opposition. Its third miss was unchanged equatorial Pacific opposition.
- Adding summer land missed both NW Pacific seasons and both world gates. Blend agreement also fell beyond the five-point allowance in NE Pacific JJA (86.04 to 78.24), North Atlantic JJA (74.34 to 58.40) and SW Indian DJF (95.38 to 82.70). Both candidates improved Australia and protected the equatorial Atlantic.
- The water response peaked below 1 m/s on Earth but near 10 m/s on development worlds. Increasing its strength to fit Earth would risk large changes on generated worlds. This trial leaves the proposed heating mechanism unconfirmed.

### Peak added speed and map locations

Each cell gives m/s, northern season, latitude and longitude in degrees (positive north/east). Maps show all four dates under `.local/atmosphere/1u2/`.

| Map | Water | Water + summer land |
|---|---|---|
| Earth.png | 0.87 MAM −31.25, 148.75 | 8.55 JJA 26.25, −13.75 |
| 11-dev.png | 9.75 DJF 26.25, −66.25 | 9.51 DJF 26.25, −63.75 |
| 11-dev-earth30.png | 10.55 MAM −26.25, 91.25 | 10.55 MAM −26.25, 91.25 |
| 11-dev-earth40.png | 10.63 JJA −26.25, 91.25 | 10.63 JJA −26.25, 91.25 |

Verified all hashes in `manifest.json` (SHA-256 `318b54b557d4b427a62397481fa300c321980c145157de317ae22399dc61dca0`). See `basins.csv` for all 12 basin-season pairs at both heights of interest (upper and blend), `regions.csv` for global and equatorial results, `bands.csv` for jets, `health.csv` for peaks and `results.json` for misses. No reserved worlds or game tests. Keep 2A cloud limitations from 1U. Carry steering to 3A, where intermediate-level observations would help assess the blend. No second round.

<a id="claude-review"></a>
## Claude Code review · 27 December 2026

**Agree: keep `FZ`. The reason needs correcting: the `water` trial had almost no warm water to work with on Earth.** Reviewed `c0ac6cf..e5f3337`.

**Confirmed.** All ten saved output files, including maps and manifest, reproduced byte for byte in a temporary folder. The model and runner have not changed since registration at `5036788`, and the outputs were written after that commit. The gates match the registered rules, the added wind turns the right way in both hemispheres and the gain units are as stated. No blocking defect in the code.

**The heat source was nearly empty on Earth.** Reproduce with:

```bash
python3 -B -m tools.atmosphere.review_1u2
```

| Air over the equatorial Pacific | Model input | ERA5 |
|---|---:|---:|
| West minus east, by season | 0.0–0.2 °C | 1.1–3.5 °C |
| Tropical sea warmer than its latitude average | 3–20% of area | 61–66% of area |

The Earth test input has almost the same sea temperature all along the equator, so the west Pacific warm pool is missing. That explains the added wind below 1 m/s on Earth against about 10 m/s on development worlds. The registered 6 m/s estimate assumed a 1 °C contrast that the input does not have. The rule to compare with the latitude average came from the [plan](../../IMPLEMENTATION_PLAN.md#atmosphere-1u-2) Claude Code wrote, which did not check for this.

**The decision still holds.** As a diagnostic, the same module was given ERA5 temperatures. Pairs are within 45° / over 90° wrong for the even blend.

| Basin and season | `FZ` | `water` with ERA5 temperature |
|---|---:|---:|
| NW Pacific, summer | 57 / 38 | 60 / 38 |
| NW Pacific, autumn | 62 / 29 | 66 / 27 |
| N Indian, spring | 73 / 6 | 61 / 14 |
| SW Indian, southern summer | 95 / 0 | 86 / 0 |
| Australia / SW Pacific, southern summer | 28 / 58 | 15 / 72 |

It still misses both NW Pacific marks and harms three other basins. A better ocean alone would not rescue this design. A second round is not justified.

**Summer land is a separate flaw.** `water_land` treats any hot land as rising moist air. Its largest effect on Earth is over the Sahara (26°N, 14°W), which is dry. That is a likely cause of the North Atlantic loss, not tested. Any later attempt needs moisture, which arrives in 2C.

**Carry forward.** The missing warm pool also matters for rain in 2C and storm formation in 3A. Check sea temperature along the equator on Earth and generated worlds before 2C uses it.
