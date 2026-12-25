# 1R-3 · General atmospheric circulation

25 December 2026 · Codex · `1r3-atmosphere-v1`

## Protocol registered before scoring

The [1R-2 review](../../IMPLEMENTATION_PLAN.md#atmosphere-1r-3) closed both findings at `6af4781`. Its no-push result includes prescribed ocean effects. This experiment starts from frozen [M5](1m-m5-m8.md#provisional-freeze) without any prescribed systems, ocean adjustments, terrain deflection or location rules. It tests atmospheric mechanisms on previously seen data. No reserved seeds or confirmation run.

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
