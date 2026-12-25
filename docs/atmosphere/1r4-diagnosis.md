# 1R-4-1 · Diagnosis of the 1R-3 misses

25 December 2026 · Claude Code · Committed before implementing or scoring any H candidate

The [1R-3 review](1r3-regional.md#review--25-december-2026--claude-code) confirmed the saved results. This page explains the two misses using the unchanged 1R-3 equations. No H candidate was built or scored.

## Conclusions

1. **The JJA and SON pressure losses come from latitude means south of 60°S.** The evidence supports preserving the latitude means there. Farther north the same change raises the correlation in every season.
2. **G3's southern Arabian Sea gain also comes from latitude means, but tropical ones.** The regional part of its change pushes the wrong way there. H2 removes both, so it should fix the global pressure and lose the wind gain. H0–H4 do not separate the two, so H5 was added.
3. **M5 and G3 pass or nearly pass because the 1B land input is much hotter than ERA5's seasonal mean.** With observed South Asian land temperatures, both reverse the Arabian Sea summer wind.
4. **The model's summer pressure systems are misplaced.** Its deepest low lies over the western Sahara and its southern high over southern Africa. The Indian Ocean high is too weak. The reference change does not correct any of these.

> **Correction after scoring · 25 December 2026.** [1R-4-2](1r4-regional.md#what-this-shows) showed that conclusion 1 is incomplete. The correlation gain north of 60°S depended on the change north of 60°N. Latitude means between 60°S and 60°N help the tropics but lower the global correlation when added alone (JJA 0.705 to 0.659). The text and predictions here are otherwise as recorded before scoring.

## 1. Pressure loss

Area-weighted squared error against ERA5 in squared relative hPa, on 1C's low-ground mask. It splits exactly into latitude means and deviations from them. G1, G2 and G4 share G0's surface pressure, and G5 shares G3's.

| Season | Correlation 1C / G0 / G3 | Latitude means 1C / G0 / G3 | Deviations 1C / G0 / G3 |
|---|---:|---:|---:|
| MAM | 0.612 / 0.630 / 0.641 | 37.06 / 33.96 / 32.00 | 5.41 / 5.87 / 5.07 |
| JJA | 0.690 / 0.698 / **0.568** | 28.75 / 25.57 / **39.96** | 9.45 / 12.20 / 10.77 |
| SON | 0.682 / 0.705 / **0.582** | 35.41 / 32.36 / **44.74** | 4.70 / 4.88 / 4.14 |
| DJF | 0.611 / 0.660 / 0.675 | 40.71 / 34.27 / 31.36 | 7.72 / 8.26 / 7.87 |

G3 improves the deviations in every season. The change in latitude-mean error from G0 to G3 divides as follows (land / ocean).

| Season | 90–60°S | 60°S–60°N | 60–90°N | Total |
|---|---:|---:|---:|---:|
| MAM | +5.75 / +5.18 | −2.98 / −2.62 | −3.74 / −3.56 | −1.96 |
| JJA | +6.61 / +9.03 | −0.20 / +1.08 | −1.58 / −0.55 | +14.39 |
| SON | +5.66 / +10.80 | −1.71 / +1.34 | −2.16 / −1.56 | +12.38 |
| DJF | +4.09 / +5.32 | −4.32 / −3.56 | −2.58 / −1.86 | −2.91 |

The gate uses correlation, so the same change was also added to G0 in parts.

| G0 plus part of G3's surface pressure change | MAM | JJA | SON | DJF |
|---|---:|---:|---:|---:|
| Nothing (G0) | 0.630 | 0.698 | 0.705 | 0.660 |
| Deviations only | 0.636 | 0.705 | 0.712 | 0.660 |
| Latitude means south of 60°S only | 0.517 | 0.562 | 0.549 | 0.574 |
| Latitude means north of 60°S only | 0.755 | 0.706 | 0.752 | 0.763 |
| Everything (G3) | 0.641 | 0.568 | 0.582 | 0.675 |

These are pressure tests only. The deviations row anticipates H2's surface pressure closely, though H2 may average over whole latitudes instead of low ground.

- The area south of 60°S holds about 5% of the scored weight. G0 is already about 14–19 relative hPa too high there. Subtracting a 30° average makes the cold cap look colder than its surroundings and raises its pressure further.
- The same effect helps north of 60°N, where G0 is too low. In MAM and DJF the gains outweigh the southern loss. In JJA and SON they do not.
- **With momentum active,** the G4 to G5 pressure change is identical to G0 to G3. The [1R-3 table](1r3-regional.md#decisions-by-candidate) gives the matching wind changes.

The three [250 hPa agreements lost against M5](1r3-regional.md#review--25-december-2026--claude-code) have a similar source. Latitude means supply most of the changed northward force in West Africa DJF (−0.067 against −0.030 from deviations) and Northern Australia SON (+0.051 against +0.005). India and Bay MAM is mixed, with an eastward +0.029 from deviations and a northward −0.024 from latitude means.

## 2. Arabian Sea summer wind

### Why G3 passes with 44.8% coverage

| Run and part | Force toward (ERA5) | Wind error | Area within 45° |
|---|---:|---:|---:|
| G0 whole | 329.5° (352.4°) | 48.85° | 40.0% |
| G0 south / north of 15°N | 261.4° / 346.6° | 123.80° / 25.19° | 14.3% / 66.6% |
| G3 whole | 336.4° (352.4°) | 41.03° | 44.8% |
| G3 south / north of 15°N | 295.7° / 348.2° | 84.41° / 23.45° | 23.8% / 66.6% |

The north barely changes. The south improves but is still 84° wrong. The regional score compares mean vectors, and the stronger northern winds dominate that mean. The pass reflects a smaller southern error, not a correct southern flow.

### Where the gain comes from

Northward 850 hPa force on 1B, in relative hPa per degree. The first five terms sum to M5. G3 also reduces the extra heating term by a quarter.

| Term | Whole | South | North |
|---|---:|---:|---:|
| Belt | −0.263 | −0.226 | −0.302 |
| Baseline heating, local | +0.407 | +0.409 | +0.405 |
| Baseline heating, latitude mean | −0.169 | −0.225 | −0.110 |
| Extra continental heating | +0.240 | +0.153 | +0.329 |
| Thickness | −0.119 | −0.120 | −0.118 |
| **M5 total** | **+0.095** | **−0.010** | **+0.204** |
| Reference change, latitude means | +0.088 | +0.107 | +0.067 |
| Reference change, deviations | −0.031 | −0.037 | −0.024 |

Keeping only the deviations would lower M5's northward force to about +0.064 overall and −0.047 in the south. This is arithmetic on force terms, not a wind score.

### Temperature inputs

Arabian Sea 850 hPa results. Coverage is the moving area within 45°. The last two rows are new M5 and G3 diagnostics that replace land temperature only inside or outside 30–100°E, 5–40°N, a box fixed before measuring.

| Input | G0 whole / south / north error | G0 coverage | G3 whole / south / north error | G3 coverage |
|---|---:|---:|---:|---:|
| 1B | 48.8 / 123.8 / 25.2 | 40.0% | 41.0 / 84.4 / 23.4 | 44.8% |
| ERA5 land | 167.6 / 179.9 / 152.2 | 0% | 168.9 / 178.5 / 158.2 | 0% |
| ERA5 ocean | 30.9 / 64.3 / 21.6 | 52.1% | 32.3 / 61.1 / 22.6 | 52.1% |
| ERA5 everywhere | 143.4 / 170.0 / 108.8 | 0% | 153.8 / 173.1 / 125.0 | 0% |
| ERA5 land, South Asia only | 168.3 / 178.0 / 147.6 | 0% | 170.3 / 179.4 / 156.9 | 0% |
| ERA5 land, elsewhere only | 46.5 / 98.6 / 25.9 | 45.9% | 35.3 / 59.3 / 22.2 | 54.5% |

**Measured causes**

- **The reversal comes from nearby land.** Replacing only South Asian land reproduces it. Replacing all other land does not.
- **Observed land there is much cooler.** 1B summer averages 40.9°C over Northwest India and 42.5°C over Arabia at ground level. ERA5's June–August means are 29.8°C and 34.6°C. [1B](1b-real-earth.md) already records that its land seasons run from winter nights to summer afternoons.
- **Heating weakens while the belt does not.** With ERA5 land, M5's northward force falls by 0.278 to −0.183. Local baseline heating accounts for −0.204, extra heating −0.157 and the belt response −0.059. The latitude mean (+0.082) and thickness (+0.059) offset part of this.
- **Weaker temperature contrast matters more than switching.** Extra heating falls from 0.240 to 0.095 with observed temperatures alone, and to 0.192 with observed activation alone. Activation stays high over Northwest India (0.87) and Arabia (0.99).
- **G3 cannot compensate.** Its latitude-mean gain halves to +0.046 with ERA5 land and its deviations remain negative.

**Hypotheses, not tested**

- M5's heating strength may have been selected to suit summer-afternoon temperatures. A seasonal-mean input would then need a different strength.
- Moist heating over India may sustain the real low when the ground is no hotter than 30°C. The model has no such term.

## 3. Pressure systems against 1R-2

June–August sea-level pressure from the global low-ground mean, in relative hPa for the model and hPa for ERA5. The 1R-2 no-push case keeps its prescribed currents and upwelling. It was built from known Earth features, so it is a spatial reference only.

| Place | ERA5 | G0 | G3 | 1R-2 no push |
|---|---:|---:|---:|---:|
| Southern Indian Ocean, 45–75°E, 38–22°S | +12.4 | +6.9 | +7.0 | +9.0 |
| Equatorial, 50–75°E, 5°S–5°N | −0.2 | −1.5 | −0.8 | −0.3 |
| Arabian Sea south of 15°N | −3.0 | −2.4 | −2.4 | −3.9 |
| Arabian Sea north of 15°N | −8.0 | −3.1 | −3.7 | −7.9 |
| Arabia | −9.7 | −9.6 | −10.3 | −9.1 |
| Northwest India | −11.4 | −9.6 | −10.5 | −10.9 |
| Highest point, 20°W–110°E, 45–15°S | 61°E, 31°S | 24°E, 24°S | 24°E, 21°S | 61°E, 29°S |
| Lowest point, 20°W–95°E, 5–40°N | 54°E, 24°N | 4°E, 19°N | 1°E, 21°N | 1°E, 19°N |

- The model's Saharan low is too deep, reaching −14.1 in G0 and −15.8 in G3. The 1R-2 case shares it because its prescribed window fades out over West Africa.
- The lows over Arabia and India have about the right depth. The gradient over the sea is wrong. At 55–72°E and 8.75–13.75°N, ERA5's northward surface force is 0.35–0.63 hPa per degree. In relative hPa, G0 gives −0.09 to −0.02 and G3 −0.01 to +0.06. No push gives 0.39–0.54.
- G0's force is too strong near the equator, 0.50 at 3.75°S against 0.18. Its pressure along 55–72°E has a local minimum near 6°N. In ERA5 pressure keeps falling to about 26°N.
- This fits a planetary trough left over the sea instead of merging with the land low. A thermal reference change does not address that directly.

## Observations and assumptions to revisit

**Narrowed, not fixed.** The polar pressure damage has a clear remedy. The southern Arabian Sea error is only partly reduced by the tropical latitude means. No H candidate directly targets the misplaced trough. M5 remains a usable provisional baseline, but its monsoon marks deserve less confidence than before.

1. **Earth and Planetsmith define summer differently.** Planetsmith's `SeasonalityPass` (read-only checkout `bfeb717`) sets winter and summer to the annual mean minus and plus a seasonal swing with no daily part. 1B's Earth land swing includes the daily part. Subtracting Real Earth's own daily amplitude lowers the median land swing from 15.36 to 9.34°C and the summer means from 40.9 to 33.8°C over Northwest India and from 42.5 to 35.5°C over Arabia. ERA5 gives 29.8 and 34.6°C. The daily-free input is the like-for-like one. The 14.54°C median land swing in 11-dev is close to 1B's, but it measures a different quantity on different geography. It does not validate the hot Earth input.
2. **Heating alone may not produce the monsoon.** The trough stays over the sea near 6°N. The planetary belts may need to respond more strongly to hot continents. This is a hypothesis.
3. **A regional mean direction is a weak pass mark.** G3 passed with 44.8% coverage and an 84° error in the southern half. Coverage and both halves should be reported beside every pass.
4. **One global pressure correlation hides where errors sit.** About 5% of the weight decided G3's failure. Keep the limit and also report the tropics separately.

## What this means for H0–H4

These are predictions recorded before scoring.

| ID | Prediction |
|---|---|
| H1 | **Will fail pressure.** Its surface pressure equals G3's by construction, with the same −0.1215 and −0.1004 losses. |
| H2 | **Should keep pressure (about 0.705 in JJA and 0.712 in SON), but probably miss the Arabian Sea.** The remaining deviations oppose the required force. |
| H3 | **Uncertain.** Activation would confine the change to heated land and nearby coast, limiting the polar error and the southern sea gain. |
| H4 | **Uncertain.** Mean removal adds an opposite change elsewhere along each latitude. |

**Recommendation.** Keep M5 provisional. The ladder is cheap and still answers whether activation helps, so it can run as planned with these expectations. H0–H4 do not test keeping the tropical latitude means while protecting the southern polar ones, which these results favour. H5 below does. Its boundary was chosen after seeing Earth scores, so an Earth pass is weak evidence. A pass on 1B alone should not support a freeze. Before 1E, the owner should decide whether Earth land input keeps 1B's daily swing. Claude Code recommends the daily-free input because it matches Planetsmith's definition.

**H5, added by the owner on 25 December 2026.** Keep H1's correction but fade its latitude means between 45° and 60° in both hemispheres. The [plan](../../IMPLEMENTATION_PLAN.md#atmosphere-1r-4-2) fixes the equation. The fade is symmetric because a southern-only rule would be specific to Earth. It therefore also gives up the improvement north of 60°N. Expected result: little pressure loss and part of G3's southern Arabian Sea gain. Whether that clears 45° is uncertain, and the daily-free input will probably be harder to pass than 1B.

**After the run.** If no candidate holds up on both land inputs, stop adjusting the heating reference and propose one belt-movement test. If that fails too, consider accepting M5 with its monsoon limits documented. The mod needs believable winds on fictional worlds, and continued tuning to one Earth region risks overfitting.

**Limits.** One resolution, one ERA5 climatology and four dates. Force terms add exactly, but wind direction scores do not. The low-ground mask excludes most of Antarctica's interior, so the southern polar result describes its margins and nearby ocean.

## Reproduce

Needs the [1R-3 inputs and outputs](1r3-regional.md#decision-and-evidence) and the 1R-2 `results.json`. ERA5 [credits](1c-earth-comparison.md#credits).

```sh
python3 -m tools.atmosphere.run_1r4_diagnosis
```

The [script](../../tools/atmosphere/run_1r4_diagnosis.py) writes ten CSVs, `pressure.png` and `manifest.json` to ignored `.local/atmosphere/1r4/diagnosis/`. It stops unless it matches the frozen M5 arrays, the saved 1R-3 pressure correlations, Arabian Sea wind errors, coverage and force bearings, and the 1R-2 no-push force. All matched. The force terms rebuild the M5 and G3 850 hPa pressures within 1e−9. No reserved seeds, development worlds, game launch or runtime changes.
