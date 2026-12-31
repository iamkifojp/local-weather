# 1R-3 · General atmospheric circulation

25 December 2026 · Codex · `1r3-atmosphere-v1`

## Protocol registered before scoring

The [1R-2 review](../../IMPLEMENTATION_PLAN.md#atmosphere-1r-3) closed both findings at `16a6f88`. Its no-push result includes prescribed ocean effects. This experiment starts from frozen [M5](1m-m5-m8.md#provisional-freeze) without any prescribed systems, ocean adjustments, terrain deflection or location rules. It tests atmospheric mechanisms on previously seen data. No reserved seeds or confirmation run.

| Candidate | Changes from M5 | Selection tier |
|---|---|---|
| G0_control | Frozen M5, verify all 42 arrays | Reference |
| G1_shallow | Shallow seasonal heating | 1 |
| G2_drag | Land-weighted roughness and moderate lower damping | 1 |
| G3_regional_ref | G1 + G2 + regional reference | 2 |
| G4_upwind | G1 + G2 + upstream momentum | 2 |
| G5_combo | G1 + G2 + regional reference + upstream momentum | 3 |

[Equations](../../tools/atmosphere/regional_1r3.py) use 1A spherical smoothing S with Gaussian widths in degrees. Keep M5's belt response, seasonal heating mask and thickness terms fixed.

- **Shallow heating.** For sea-level temperature T, define B = −0.85 S8(T − zonal mean T). Isolate the extra surface pressure E = S3(M5 thermal pressure − B). Leave surface pressure unchanged, subtract 0.25 S5(E) at 850 hPa and S7(E) at 250 hPa. This gives the extra heating weights 1, 0.75 and 0.
- **Drag.** Multiply the clipped roughness contribution by land fraction. Mixed cells retain some bathymetry in their original elevation variance. Reduce the equatorial 850 hPa damping coefficient from 0.25 to 0.15. All other damping stays fixed.
- **Regional reference.** Replace B with R = −0.85 S8(T − S30(T)). Add D = S3(R − B) at the surface and S5(D), S7(D) aloft. The separate M5 seasonal increment E stays shallow. The broad reference can change meridional gradients as well as land–sea contrasts.
- **Upwind.** At surface and 850 hPa, solve the pressure-driven flow first. Sample its east/north components bilinearly upstream, wrapping longitude and clipping latitude to grid centres. Subtract 7.5° × (u, v cos latitude) / max(speed, 0.5) from (longitude, latitude). This local approximation tapers physical distance toward the poles and in light winds. Solve once more with drag r + 0.05 and force −0.85 ∇P + 0.05 times the sampled vector. No time integration or upper-level retention.

## Decision and evidence

Run `python3 -m tools.atmosphere.run_1r3` once from the repository root using the [1R-2 prerequisites](1r2-regional.md#reproduce) except SST, plus the three existing [1M](1m-monsoon.md) dev exports. Use [ERA5 credits](1c-earth-comparison.md#credits). The [runner](../../tools/atmosphere/run_1r3.py) writes to ignored `.local/atmosphere/1r3/`.

- Reuse 1M scoring on the 2.5° grid for days 5, 20, 35 and 50. Use the same high-ground exclusion above 1,500 m for 850 hPa and pressure, cosine latitude weights, model calm threshold 0.08 and ERA5 thresholds 1/1/2 m/s. On 1B inputs require both South Asian boxes within 45° of ERA5 in JJA at surface and 850 hPa and at least 90° JJA–DJF surface reversal in each. Keep every 1C agreement across 12 regions, three heights and four dates within agreement and at most 10° worse. Seasonal pressure correlation may fall at most 0.02.
- Report the 1R force split at 15°N, moving area within 45°, Japan, Siberia, ocean turning, upper trades and temperature controls. West Africa and Northern Australia determine scope using the 1M local summer and reversal checks. These diagnostics do not select candidates.
- Require finite pressures, wind components, speeds and non-calm bearings, exact longitude wrap and zero 1A seam flags at every height and date on all four Earth variants and 11-dev, earth30 and earth40. On each dev world and date, surface and lower median core-belt errors may rise at most 10° against 1A.
- Select by lowest passing tier, then smallest Arabian Sea JJA 850 hPa error, then candidate ID. If none passes, recommend no freeze. Preserve every failure. Stop for owner review before any further work.
- Archive hashes and settings in `manifest.json`, gates and diagnostics in `results.json`, detailed rows in six CSVs and paired seasonal maps for South Asia, East Asia and 11-dev under `maps/`. Earth arrows share G0 speed scales. No tuning after scoring.

## Results and recommendation

**25 December 2026 · No candidate qualifies for a freeze.** G3 is the simplest candidate to pass the South Asian direction and reversal checks. Its loss of global sea-level pressure correlation exceeds the 0.02 limit in both JJA (−0.1215) and SON (−0.1004). G5 has identical pressure. All six preserve every 1C wind agreement within tolerance.

### Decisions by candidate

JJA errors in degrees are surface / 850 hPa. Surface turns are Arabian Sea / India and Bay. Δr is the smallest seasonal pressure correlation change from 1C. Belt columns give the worst surface / lower change in degrees across 12 dev world–date pairs against 1A. Every candidate passed both health checks and the belt limit. Each failed at least one Earth requirement.

| ID | Arabian Sea | India and Bay | Turns | Min Δr | Belt Δ | South Asia | Non-regression |
|---|---:|---:|---:|---:|---:|---:|---:|
| G0 | 36.65 / 48.85 | 31.33 / 32.51 | 161.72 / 167.63 | +0.0080 | 6.70 / 8.86 | Fail | Pass |
| G1 | 36.65 / 88.21 | 31.33 / 42.81 | 161.72 / 167.63 | +0.0080 | 6.70 / 7.87 | Fail | Pass |
| G2 | 26.50 / 50.17 | 28.67 / 32.33 | 166.23 / 165.74 | +0.0080 | 6.29 / 8.31 | Fail | Pass |
| G3 | 17.72 / 41.03 | 19.88 / 19.64 | 178.26 / 175.87 | -0.1215 | 2.93 / -0.36 | Pass | Fail |
| G4 | 25.42 / 87.38 | 30.03 / 47.96 | 169.07 / 166.10 | +0.0080 | 6.74 / 7.98 | Fail | Pass |
| G5 | 20.79 / 40.64 | 20.49 / 18.92 | 177.00 / 176.95 | -0.1215 | 3.32 / -0.07 | Pass | Fail |

G1 weakened the lower-level Arabian Sea response enough to raise direction error from 48.85° to 88.21°. G2 improved the surface by 10.15° while leaving the lower wind outside tolerance. G4 missed both lower wind targets. Comparing G5 directly with G3 isolates the upstream pass. It improved Arabian Sea lower error by only 0.39° and worsened surface error by 3.07°. Comparing G4 with G5 isolates the regional reference with upstream momentum active. It reduces Arabian Sea lower error by 46.74° but introduces both pressure failures. The ladder lacks a G1 + G2 arm to isolate the same change without momentum retention.

### Arabian Sea forcing and South Asian coverage

JJA 850 hPa force bearings point toward motion, clockwise from north. Whole / south / north ERA5 bearings are 352.43° / 351.38° / 353.45°. The last columns give percentages of moving area within 45° at surface / 850 hPa.

| ID | Force bearings | Absolute errors | Arabian Sea % | India and Bay % |
|---|---:|---:|---:|---:|
| G0 | 329.51 / 261.37 / 346.58 | 22.92 / 90.01 / 6.87 | 42.2 / 40.0 | 42.0 / 51.2 |
| G1 | 303.84 / 230.88 / 339.32 | 48.59 / 120.50 / 14.13 | 42.2 / 25.7 | 42.0 / 44.7 |
| G2 | 329.51 / 261.37 / 346.58 | 22.92 / 90.01 / 6.87 | 42.1 / 35.1 | 52.4 / 53.0 |
| G3 | 336.37 / 295.71 / 348.18 | 16.06 / 55.67 / 5.27 | 51.8 / 44.8 | 66.5 / 85.4 |
| G4 | 303.84 / 230.88 / 339.32 | 48.59 / 120.50 / 14.13 | 37.3 / 25.7 | 52.3 / 42.8 |
| G5 | 336.37 / 295.71 / 348.18 | 16.06 / 55.67 / 5.27 | 51.8 / 46.0 | 64.7 / 93.0 |

G3 still points too far west in the southern Arabian Sea. Its passing regional 850 hPa wind direction masks large local errors. Only 44.8% of the moving area agrees, up from 40.0% in G0.

### Temperature sensitivity

Surface turns in degrees are West Africa / Northern Australia. A dagger marks failure of the 1M check requiring both a 90° turn and local summer error ≤45°. The last column gives Arabian Sea JJA 850 hPa direction errors with ERA5 land / all temperatures.

| ID | 1B | ERA5 land | ERA5 all | Arabian Sea controls |
|---|---:|---:|---:|---:|
| G0 | 163.1 / 178.4 | 102.4† / 2.2† | 144.1 / 2.2† | 167.61 / 143.39 |
| G1 | 163.1 / 178.4 | 102.4† / 2.2† | 144.1 / 2.2† | 171.44 / 155.09 |
| G2 | 162.8 / 177.3 | 102.7† / 1.6† | 144.2 / 3.5† | 166.26 / 142.51 |
| G3 | 167.9 / 179.1 | 142.7 / 2.8† | 157.7 / 5.4† | 168.91 / 153.84 |
| G4 | 164.2 / 176.1 | 102.2† / 4.8† | 146.5 / 2.3† | 170.70 / 156.00 |
| G5 | 169.5 / 179.5 | 145.7 / 6.1† | 160.9 / 10.9† | 169.89 / 156.37 |

Both check regions pass on 1B. The G3 response is sensitive to temperature inputs. Substituting observed land temperature reverses the modeled Arabian Sea summer flow relative to ERA5. Northern Australia loses its reversal with observed land or all temperatures. A passing 1B regional mean gives little assurance that this mechanism transfers.

### Other diagnostics on 1B

Japan surface errors are JJA / DJF followed by the seasonal turn. Aloft, pairs give JJA / DJF errors at 850 then 250 hPa. Siberia is the DJF pressure anomaly in relative hPa (ERA5 +16.18 hPa). Ocean values are median surface-to-lower turning for JJA / DJF at 5–20° then 35–55° absolute latitude. All angles are degrees. The last column counts opposing upper trade winds.

| ID | Japan surface | Japan aloft | Siberia | Ocean turning | Opposes / 16 |
|---|---:|---:|---:|---:|---:|
| G0 | 29.4 / 37.9 / 60.7 | 5.1 / 7.1 / 7.4 / 4.8 | 9.37 | 22.8 / 22.9 / 13.1 / 12.9 | 9 |
| G1 | 29.4 / 37.9 / 60.7 | 3.0 / 7.1 / 3.7 / 4.8 | 9.37 | 22.7 / 22.9 / 13.1 / 12.8 | 9 |
| G2 | 36.0 / 30.5 / 61.6 | 5.1 / 7.1 / 7.4 / 4.8 | 9.37 | 20.0 / 20.0 / 9.5 / 9.4 | 9 |
| G3 | 34.2 / 17.4 / 76.4 | 2.8 / 4.3 / 12.4 / 8.0 | 13.6 | 19.9 / 20.2 / 9.4 / 9.5 | 11 |
| G4 | 33.9 / 31.1 / 63.0 | 4.8 / 8.0 / 3.7 / 4.8 | 9.37 | 18.9 / 19.0 / 9.4 / 9.6 | 9 |
| G5 | 32.3 / 17.2 / 78.6 | 4.4 / 5.6 / 12.4 / 8.0 | 13.6 | 18.8 / 19.0 / 9.4 / 9.7 | 11 |

### Development worlds and maps

Across 72 dev and 96 Earth candidate–input–date cases there were zero non-finite values in the checked fields, seam flags or wrap differences. On 11-dev, G3 produced 3,183 reversals among 9,917 non-calm surface pairs. The largest land/coast cluster was low terrain at 120–90°W, 5°S–10°N (67 cells averaging 268 m elevation and 166.8° turn). G0 already had 66 reversing cells there. The seasonal shift of the equatorial belt across low land is a plausible contributor. These counts alone cannot establish a new monsoon mechanism.

The 18 PNGs in `.local/atmosphere/1r3/maps/` pair days 20 and 50 for each candidate. See `G3_regional_ref_South_Asia.png`, `G3_regional_ref_East_Asia.png` and `G3_regional_ref_11-dev.png` alongside the corresponding `G0_control` maps.

### Handoff

- Ran `python3 -m tools.atmosphere.run_1r3` once at `00da84f` with Python 3.14.8 and NumPy 2.5.5. Verified frozen M5, all 34 code hashes and 25 output hashes. No changes to registered settings.
- Keep M5 provisional and 1E blocked. The G3/G5 reference changes the latitude-wide pressure structure because smoothing T across latitudes also changes the zonal mean. A future owner-approved experiment could preserve the original latitude mean and apply only the longitudinal deviations of the regional pressure change. This remains untested.
- No reserved seeds, game launch, runtime changes, ocean experiments or freeze. Stop for owner review.

## Review · 25 December 2026 · Claude Code

Reviewed `16a6f88..09bb947`. **The conclusion stands: no candidate qualifies and M5 stays provisional.** The code matches the registered equations and leaves earlier modules unchanged. All 34 code hashes match. A rerun into scratch storage reproduced all 25 outputs byte for byte. File times are consistent with one scoring run after registration but cannot prove it. Four of the 18 maps were viewed. The sections above are unchanged.

1. **G3 and G5 lose three 250 hPa agreements held by M5.** The gate compares 12 regions with 1C, so its zero violations are correct. West Africa DJF goes from 14.0° to 116.7° (opposes), India and Bay MAM from 17.1° to 51.0° (partial) and Northern Australia SON from 2.2° to calm. 1C also agreed in West Africa DJF (9.6°), but that region is outside the gate. The reference change reaches 250 hPa at full weight. 1R-4 should report agreements lost against M5 as well as 1C.
2. **The temperature sensitivity is inherited from M5.** With observed land temperatures all six candidates miss the Arabian Sea JJA 850 hPa direction by 166–171°, including G0. With observed ocean temperatures, omitted above, all six pass every South Asian check and G0 improves to 30.95°.
3. **The latitude-mean explanation is supported.** Between 93% and 98% of the variance of G3's surface pressure change lies in latitude means. From G0 to G3 the area-weighted squared error changes by +14.4 (latitude means) and −1.4 (deviations) in JJA, and by +12.4 and −0.7 in SON, in squared relative hPa. Whether the Arabian Sea gain survives without the latitude means is untested.
4. **G3 reduces seasonal reversals on 11-dev** from 3,933 to 3,183 surface cells, about 19%. Only the second figure appears above.

Minor: the protocol's S7 at 250 hPa denotes the configured 7.5° width.
