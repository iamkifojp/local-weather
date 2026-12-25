# Stage 1M · Monsoon experiments

25 December 2026 · Codex · **No candidate passed all marks. No candidate is frozen. 1D remains on hold.**

M4 now passes the South Asia mark on 1B inputs. Correcting the water reference reduced its Arabian Sea summer 850 hPa error from 49.0° to 44.9°. Its regressions elsewhere increased from two wind comparisons to three, and the worst seasonal pressure correlation loss grew from 0.036 to 0.052.

## Targeted revision · 25 December 2026

Owner approved all three review fixes within 1M. Keep the original run in `.local/atmosphere/1m/`. Write the revision to `.local/atmosphere/1m-v2/`.

- Repeat the same five candidates and all original marks from `d3ecc34`. Only M3 and M4 change equations (v2). Compute the zonal water mean from `t_water` weighted by `1 - land_frac`, including lakes as in 1A. Keep the 20% fallback blend, all coefficients, dates, masks and calm rules.
- Score only 1B for acceptance. Substitute seasonal ERA5 temperature on land only, ocean only, and all tiles separately. Leave lakes at 1B in both isolated controls. Report South Asian errors and turns alongside the original controls. Do not tune against them.
- Render M4 explicitly and hash each map. Preserve the simplest-passing selection rule. Stop before 1D.

The original settings were committed at `d3ecc34`, the original results at `3d57ae5` and this revision protocol at `671f161`. The first run used mixed land and water temperatures in the water mean. Its joint temperature substitution could not separate their effects. Its runner rendered M1 and omitted the separately produced M4 maps from the manifest.

## Pre-registered candidates

All rules are global with zero region-specific settings. Implementation lives in [monsoon.py](../../tools/atmosphere/monsoon.py).

| Candidate | Revision | Cause | Key parameters (all others at `1a-baseline-v1` defaults) |
|---|---|---|---|
| `M0_baseline` | `1a-baseline-v1` | Control | Unchanged Stage 1A baseline |
| `M1_belt` | `1m-belt-v1` | 1 · Belt weakening & local shift | `belt_weaken_t_c = 4.0`, `belt_shift_max_deg = 12.0`, `belt_shift_t_c = 6.0`, `land_sigma_deg = 6.0` |
| `M2_bent` | `1m-bent-v1` | 2 · Bent belts for Earth | `use_planetsmith_land_track = True` (deterministic port of Planetsmith `StormTrackPass` + `StormTrack.AddLandWaves`, omitting random free waves) |
| `M3_heat` | `1m-heat-v2` | 3 · Stronger, less smoothed heating | `thermal_pressure_coeff = 1.20`, `thermal_sigma_deg = 4.5`, `use_ocean_ref = True` (water-mean reference, blended to zonal mean below 20% water fraction) |
| `M4_combo` | `1m-combo-v2` | Single combination (1 + 3) | `belt_weaken_t_c = 6.0`, `belt_shift_max_deg = 6.0`, `belt_shift_t_c = 6.0`, `land_sigma_deg = 6.0`, `thermal_pressure_coeff = 0.95`, `thermal_sigma_deg = 5.0`, `use_ocean_ref = True` |

## Results on 1B inputs

South Asia columns give summer surface error, 850 hPa error and summer-to-winter surface turning in degrees. Both regions need errors ≤45° and turning ≥90°. The regression check allows no lost agreement, no increase above 10° for previously agreeing winds and no pressure correlation loss above 0.02. Check regions describe scope only. All three development worlds require finite winds, zero flagged seams and at most 10° additional median core-belt error.

| Candidate | South Asia | Arabian Sea | India and Bay of Bengal | Regression check (wind violations / worst Δr) | Check regions | Dev worlds (max Δsurface / Δlower) |
|---|---|---|---|---|---|---|
| M0_baseline | Fail | 174.5 / 170.9 / 12.9 | 176.1 / 167.3 / 14.6 | Pass (0 / 0.0) | regional | Pass (0.0 / 0.0) |
| M1_belt | Fail | 147.5 / 172.6 / 50.8 | 76.9 / 174.6 / 122.6 | Pass (0 / 0.014) | regional | Pass (5.14 / 8.1) |
| M2_bent | Fail | 170.0 / 179.4 / 24.4 | 164.3 / 177.2 / 29.4 | Fail (10 / -0.0066) | regional | Pass (0.0 / 0.0) |
| M3_heat | Fail | 34.2 / 69.4 / 163.6 | 48.0 / 60.2 / 152.2 | Fail (3 / -0.0771) | general | Pass (7.09 / 8.88) |
| M4_combo | Pass | 30.8 / 44.9 / 167.2 | 36.1 / 38.3 / 164.0 | Fail (3 / -0.052) | general | Pass (6.89 / 8.4) |

### M4 regressions and limitations

- Japan at 850 hPa worsened from 1.8° to 18.6° on day 35 (+16.9°) and 10.1° to 20.6° on day 50 (+10.5°). Northern Australia surface error crossed the agreement boundary on day 35 (41.9° to 45.3°).
- Pressure correlation changed by −0.052, −0.039, +0.104 and +0.159 on days 5, 20, 35 and 50 respectively. The first two fail independently.
- Only 42.2% of non-calm Arabian Sea area and 37.1% of non-calm India and Bay area fell within 45° at the surface in summer. Median cell errors were 58.6° and 53.9°. Regional means conceal substantial local errors.
- West Africa and Northern Australia passed the check-region rule with 165.5° and 178.5° of model turning and summer surface errors of 0.1° and 15.3°. West Africa's ERA5 winter regional wind was calm (0.95 m/s), so its observed turning is undefined.
- Upper winds opposed the tropical trades reference in 7 of 16 comparisons. Day 20 median surface-to-lower turning over open ocean was 23.2° at 5–20° latitude and 13.1° at 35–55°. Neither diagnostic was tuned.

## ERA5 temperature controls

Each entry gives the same three angles as above, first for the Arabian Sea and then for India and the Bay of Bengal. Only the selected tiles receive the seasonal 2 m temperature in both temperature fields before gridding. All other tiles retain their original seasonality.

| Candidate | Land only | Ocean only | All tiles |
|---|---|---|---|
| M0_baseline | 176.3 / 172.7 / 15.8 · 167.5 / 164.6 / 4.9 | 175.0 / 171.4 / 15.9 · 176.6 / 167.9 / 12.6 | 176.8 / 173.3 / 19.1 · 167.6 / 164.9 / 2.2 |
| M1_belt | 170.7 / 174.5 / 28.5 · 170.0 / 167.5 / 6.5 | 98.8 / 153.4 / 103.2 · 58.7 / 153.2 / 138.1 | 164.5 / 167.3 / 39.1 · 170.2 / 167.5 / 3.5 |
| M2_bent | 174.3 / 179.1 / 20.0 · 177.3 / 177.7 / 13.0 | 166.3 / 177.1 / 31.1 · 163.6 / 175.5 / 28.3 | 172.7 / 177.2 / 25.2 · 176.9 / 178.8 / 11.9 |
| M3_heat | 171.4 / 173.1 / 35.2 · 169.5 / 164.9 / 1.8 | 22.8 / 31.5 / 177.9 · 41.9 / 40.2 / 156.9 | 159.9 / 158.7 / 47.5 · 171.1 / 165.9 / 5.3 |
| M4_combo | 168.0 / 169.6 / 36.4 · 170.1 / 166.1 / 3.6 | 22.7 / 26.8 / 178.1 · 31.6 / 29.0 / 166.8 | 150.4 / 143.6 / 55.7 · 172.0 / 167.2 / 6.1 |

For M4, replacing land temperatures alone eliminates the South Asian reversal. Replacing ocean temperatures alone preserves it and reduces all four summer errors. This isolates sensitivity to the land input in this experiment. It does not identify a particular temperature product or season as the sole cause. ERA5 also blends land and sea near coasts.

## Planetsmith

All candidates had zero non-finite values and zero flagged seams across 11-dev, earth30 and earth40. On 11-dev, M4 turns at least 90° in 4,457 of 10,010 non-calm cells (368 coastal, 3,453 land and 636 ocean). Of these, 1,524 lie within 35° of the equator. The largest land and coastal clusters span 5°S–10°N at 120–90°W and 150–120°W (68 and 65 cells). Broad continents heat and cool relative to nearby water, reversing the pressure gradient as the belts migrate. Turning alone does not establish a rainfall cycle.

## Reproduce and verify

Use the existing [1C inputs and unchanged run](1c-earth-comparison.md#reproduce) and the three development exports. Run from the repository root.

```sh
python3 -m unittest -v tools.atmosphere.test_monsoon.TestMonsoon.test_coastal_water_reference
python3 -m tools.atmosphere.run_1m
```

The mixed coastal cell test passed. M0 matched all 1C wind components exactly. The runner wrote `summary.csv`, `regions.csv`, `planetsmith.csv`, `results.json` and four map sheets under `maps/M4_combo/` in `.local/atmosphere/1m-v2/`. All eight SHA-256 hashes matched `manifest.json`. The maps cover South Asia, East Asia, global pressure and winds, and 11-dev. No game launch, full suite, reserved seeds or 1D experiments.

**Owner decision pending.** M4 is closest on South Asia. Further revision would require a new protocol. Alternatives are accepting its documented regressions or retaining the baseline with the monsoon limitation.
