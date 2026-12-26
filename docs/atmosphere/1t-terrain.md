# 1T · Regional terrain and combined Earth comparison

## Protocol registered before scoring · 26 December 2026 · Codex

The release through 1.1 and stages 1A–1O have no unapproved open items. GitHub listed no open PR or remote-tip push run. Release carryovers, the accepted passage limitation, unrelated ForestRainCounts skip, earlier diagnostic misses and owner-approved exceptions stand. Codex reviewed 1O and corrected two transcribed values. Keep 1E and reserved worlds sealed.

Run `python3 -B -m tools.atmosphere.run_1t` once under `.local/atmosphere/1t/`. Verify 1O source and inputs, control rows and P3 scales. Use O3_soft at ddabbdb over U2_broad and P3_belts. Change only the final surface and lower winds. Keep drag, pressure, upper winds and ocean feedback fixed. Observed air already includes ocean influence.

- Use 1D slope geometry, with uphill unit normal n and strength weight w including polar taper. For untreated wind V set q = V·n. Off leaves V alone. Deflection subtracts b w max(q,0) n and restores original speed. Shelter multiplies by 1 − s w max(−q,0)/max(|V|,1e−9). Both uses the same incident q. Reuse 1D (b,s) of (.45,.20) at surface and (.22,.10) at 850 hPa. Parallel flow is unaffected.
- Reuse 1D surface Taiwan, Rockies and New Zealand boxes, slope ≥10 m/degree and days 5,20,35,50 on daily-free Earth. Windward means q > 0. Cross-ridge means |q| ≥ |V|/√2. Report calm transitions and matched errors by side, region and incidence. Each cell-date counts once. Compare moving ERA5 (≥1 m/s) and moving control and treatment at the model threshold. Also report speed MAE including calms. Use one global 1C least-squares scale per height fitted on terrain-off daily-free O3 for speed errors and maps. Keep P3 scales for inherited checks.
- Deflection must strictly reduce pooled matched median angular error. Shelter must strictly lower lee speed MAE both matched and including calms. Require all 14 inherited atmospheric checks, including the revised away-from-monsoon measure, P0 +10° for North Pacific summer, absolute DJF surface caps of 20.34° Arabian Sea and 18.06° North Atlantic, and unchanged India winter P3 tolerance. Retain original 1P checks separately. Prefer both if both single arms qualify and the combined arm passes both criteria and checks. Otherwise prefer qualifying deflection then shelter, else off. Report losses without tuning.
- Use 1C comparison and paired maps for off and any proposed treatment, keeping daily-free and observed temperatures separate. Include shared-flow and belts-only controls, P0, P3 and O3 comparisons, the three development worlds and all regional rows. Stop for owner review.

## Results · 26 December 2026

**The registered rule selects deflection alone.** It passes 14/14 atmospheric checks and improves the pooled ridge median by 1.08°. Treat that as weak evidence. Taiwan and New Zealand medians worsen and the Rockies median stays flat. The pooled mean rises from 31.05° to 31.19°. Terrain off remains a reasonable simpler option for the owner. No freeze yet.

Scored once at `e9b452f` using the command above. All 312 terrain-off regional rows reproduced 1O O3, P3 scales matched, and all 47 Python and 46 output hashes verified. Local evidence lives in `.local/atmosphere/1t/`. No gameplay build, Pickle, full suite or confirmation run was needed for this offline comparison.

### What changed at ridges

Of 236 surface cell-dates, 146 were moving in model and reference, including 92 lee samples. No treatment changed calm status. Each arrow compares off with the active effect. Deflection preserves speed and shelter preserves bearing, so the combined treatment has the same local directional and speed results as the respective single treatments.

| Sample | Moving | Median direction error (°) | Lee moving | Lee speed MAE (m/s) |
|---|---:|---:|---:|---:|
| Taiwan | 24 | 9.80 → 10.13 | 9 | 2.593 → 2.647 |
| Rockies | 57 | 53.03 → 53.03 | 42 | 0.341 → 0.310 |
| New Zealand | 65 | 11.39 → 12.32 | 41 | 3.995 → 3.753 |
| Pooled | 146 | 24.82 → 23.74 | 92 | 2.190 → 2.073 |

The pooled median ranks all individual errors together. It can move even when each region's middle observation stays unchanged or worsens. Cross-ridge median fell from 24.31° to 22.90° (105), while predominantly parallel flow rose from 25.99° to 29.94° (41). Windward medians changed from 25.67° to 22.86° in Taiwan, 25.99° to 30.85° in the Rockies and 24.74° to 20.58° in New Zealand. Lee bearings were unchanged. See `ridges.csv` and `summary.csv` for side, incidence, calm and speed detail.

Shelter also lowered lee MAE including calms from 1.761 to 1.662 m/s. Alone it raised Arabian Sea winter surface error to 20.379° against 20.34°, failing both regional checks (12/14). Both together reached 20.079° and passed 14/14. The registered rule requires shelter to pass independently. Regional bearings depend on the vector average, so reducing individual speeds can change a region's direction.

### Combined Earth comparison

[1C reference and masks](1c-earth-comparison.md) apply. ERA5 1990–2019 seasonal vector means on the 2.5° model grid, 10 m, 850 and 250 hPa, excluding ground above 1500 m at 850 hPa. The table averages the four seasonal area-weighted median angular errors in degrees at zero month shift. The final column is daily-free deflection vector correlation. The observed-air control bypasses simulated ocean heating.

| Height | Daily-free off → deflect | Observed air off → deflect | Shared flow | Belts only | Correlation |
|---|---:|---:|---:|---:|---:|
| Surface | 19.205 → 19.215 | 19.102 → 19.116 | 17.216 | 32.530 | 0.735 |
| 850 hPa | 16.593 → 16.585 | 17.196 → 17.172 | 17.180 | 23.920 | 0.759 |
| 250 hPa | 10.134 → 10.134 | 9.729 → 9.729 | 35.329 | 66.426 | 0.858 |

Shared flow scores better on moving surface median but excludes 26.4% for calm versus 20.2% and has weaker vector correlation (0.654). Separate layers help most aloft. The upper wind and pressure are identical across treatments. Daily-free low-ground pressure correlations in MAM, JJA, SON and DJF are 0.887, 0.860, 0.898 and 0.884, compared with 0.876, 0.860, 0.898 and 0.875 with observed air. Tropical daily-free correlations range from 0.773 to 0.825.

| Daily-free deflection | Surface JJA / DJF (°) | 850 JJA / DJF (°) | 250 JJA / DJF (°) |
|---|---:|---:|---:|
| Japan | 20.48 / 23.02 | 18.59 / 14.75 | 5.56 / 13.17 |
| Arabian Sea | 4.65 / 20.04 | 8.15 / 9.52 | 17.03 / 6.06 |
| India and Bay | 8.44 / 3.49 | 10.77 / 12.53 | 23.16 / 5.05 |
| N. Atlantic westerlies | 7.74 / 17.96 | 4.95 / 18.48 | 12.30 / 0.53 |
| N. Pacific westerlies | 21.11 / 1.29 | 8.19 / 10.42 | 7.38 / 5.50 |

Japan surface error falls to 0.60° / 8.07° with observed temperatures, while summer 850 error rises to 22.61°. This comparison cannot isolate land from ocean temperature effects. Against O3 the largest surface loss is India and Bay in spring (+0.50°) and the largest gain is Northern Australia in austral summer (−1.49°, DJF). South Asia still has seven opposing regional rows in spring and autumn, including 173.76° at the India and Bay surface in spring and 175.36° over the Arabian Sea at 250 hPa in autumn. The 1O Western Europe cold anomaly remains.

Paired wind and pressure maps are in `maps/{off,deflect}/{1b_seasonal,observed_temperature}/`. The reused renderer labels its comparison format Stage 1C. Directory names identify the actual 1T run. In each arm's 1C files, `unchanged` denotes that arm on daily-free Earth. Common map scales are 3.792, 5.872 and 23.193 m/s per relative unit. See `*_globe.csv`, `*_regions.csv`, `*_seasonal_turning.csv` and `*_1c.json` for the full controls. The unprefixed regional, pressure and turning tables include P3 and O3 differences.

### Development and inherited limits

Worst deflection changes from P0 in degrees, surface / 850 hPa. Annual and ocean away from monsoon coasts are the approved gates. Unrestricted ocean and full-world seasonal differences remain diagnostic.

| World | Annual | Away | All ocean | Full seasonal |
|---|---:|---:|---:|---:|
| 11-dev | +0.27 / +3.09 | +3.67 / +9.13 | +4.60 / +15.49 | +13.05 / +32.57 |
| earth30 | −4.63 / −2.53 | −3.38 / −0.31 | −2.49 / +3.95 | +0.40 / +8.65 |
| earth40 | −3.26 / −0.93 | −1.61 / +3.51 | −0.39 / +9.18 | +4.96 / +16.20 |

No nonfinite or seam flags. The original 1P midlatitude and unrestricted ocean checks still miss for all four arms. Deflection passes the approved exceptions. North Pacific summer surface has just 0.035° headroom. Worst false jet is 4.836 m/s against 5, India and Bay JJA 250 speed is 1.465× ERA5 against 1.50×. See `results.json`, `dev.csv`, `regressions.csv` and `recovery.csv`. Keep 1E blocked pending owner review and a separate approved freeze.

## Independent review · 26 December 2026 · Claude Code

No code defect or incorrect figure found. All 47 code and 46 output hashes match, and the ridge, global, regional and development-world figures above were recomputed from the saved tables. The model was not rerun and the maps were not inspected.

**Recommendation: keep both terrain additions off.** The registered rule was applied correctly, but the 1.08° deflection gain is not robust.

- Dropping any one region reverses it: without the Rockies 11.29° → 11.39°, without New Zealand 48.78° → 50.11°, without Taiwan 25.19° → 25.29°.
- Of 54 windward samples, 26 improve and 28 worsen. Resampling the 50 grid cells gives a 95% range of −3.3° to +2.7° for the change.
- Shelter's lee gain comes mainly from New Zealand, where the model is already 4.0 m/s too fast on the lee side and 3.4 m/s too fast to windward. Taiwan's lee winds are 2.6 m/s too slow and shelter slows them further.

The owner's decision remains deferred through 1T-3.
