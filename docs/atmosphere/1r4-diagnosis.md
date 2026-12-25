# 1R-4 · Diagnosis of the 1R-3 misses

25 December 2026 · Claude Code · Committed before implementing or scoring any H candidate

The [1R-3 review](1r3-regional.md#review--25-december-2026--claude-code) confirmed the saved results. This page explains the two misses using the unchanged 1R-3 equations. No H candidate was built or scored.

## Conclusions

1. **The JJA and SON pressure losses come entirely from latitude means, mainly south of 60°S.** The evidence supports preserving latitude means.
2. **G3's southern Arabian Sea gain comes from those same latitude means.** The regional part of its change pushes the wrong way there. Removing the means should fix the global pressure and remove the wind gain, so H2 is unlikely to pass.
3. **M5 and G3 pass or nearly pass because the 1B land input is much hotter than ERA5's seasonal mean.** With observed South Asian land temperatures, both reverse the Arabian Sea summer wind.
4. **The model's summer pressure systems are misplaced.** Its low sits over Africa and its Indian Ocean high is too weak and too far west. The reference change barely moves either.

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

- The area south of 60°S holds about 5% of the scored weight. G0 is already about 15–19 relative hPa too high there. Subtracting a 30° average makes the cold cap look colder than its surroundings and raises its pressure further.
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
- Whether Planetsmith worlds share 1B's afternoon bias was not checked.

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
| Highest point | 61°E, 31°S | 31°E, 24°S | 31°E, 21°S | 61°E, 29°S |
| Lowest point | 54°E, 24°N | 36°E, 14°N | 36°E, 16°N | 74°E, 26°N |

- The land lows have about the right depth. The gradient over the sea is wrong. At 55–72°E and 8.75–13.75°N, ERA5's northward surface force is 0.35–0.63 hPa per degree. G0 gives −0.09 to −0.02 and G3 −0.01 to +0.06. No push gives 0.39–0.54.
- G0's force is too strong near the equator, 0.50 at 3.75°S against 0.18. Its pressure along 55–72°E has a local minimum near 6°N. In ERA5 pressure keeps falling to about 26°N.
- This fits a planetary trough left over the sea instead of merging with the land low. A thermal reference change does not address that directly.

## What this means for H0–H4

These are predictions recorded before scoring.

| ID | Prediction |
|---|---|
| H1 | **Will fail pressure.** Its surface pressure equals G3's by construction, with the same −0.1215 and −0.1004 losses. |
| H2 | **Should keep pressure, but probably miss the Arabian Sea.** The remaining deviations oppose the required force. |
| H3 | **Uncertain.** Activation would confine the change to heated land and nearby coast, limiting the polar error and the southern sea gain. |
| H4 | **Uncertain.** Mean removal adds an opposite change elsewhere along each latitude. |

**Recommendation.** Keep M5 provisional. The ladder is cheap and still answers whether activation helps, so it can run as planned with these expectations. A pass on 1B alone should not support a freeze. Before 1E, the owner should decide whether land input means a summer afternoon or a seasonal average, because the monsoon result depends on it.

**Limits.** One resolution, one ERA5 climatology and four dates. Force terms add exactly, but wind direction scores do not. The low-ground mask excludes most of Antarctica's interior, so the southern polar result describes its margins and nearby ocean.

## Reproduce

Needs the [1R-3 inputs and outputs](1r3-regional.md#decision-and-evidence) and the 1R-2 `results.json`. ERA5 [credits](1c-earth-comparison.md#credits).

```sh
python3 -m tools.atmosphere.run_1r4_diagnosis
```

The [script](../../tools/atmosphere/run_1r4_diagnosis.py) writes nine CSVs, `pressure.png` and `manifest.json` to ignored `.local/atmosphere/1r4/diagnosis/`. It stops unless it matches the frozen M5 arrays, the saved 1R-3 pressure correlations, Arabian Sea wind errors, coverage and force bearings, and the 1R-2 no-push force. All matched. The force terms rebuild the M5 and G3 850 hPa pressures within 1e−9. No reserved seeds, development worlds, game launch or runtime changes.
