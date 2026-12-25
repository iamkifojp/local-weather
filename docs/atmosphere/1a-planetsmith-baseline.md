# Stage 1A · Planetsmith baseline pressure and three-height wind

**25 December 2026 · Frozen revision `1a-baseline-v1` · Antigravity**

Stage 1A establishes the reproducible, provider-agnostic offline atmospheric baseline on Planetsmith full-world exports before reading Real Earth (Stage 1B) or comparing with Earth observations (Stage 1C). Runtime files, game tests and the Planetsmith checkout stayed read-only. The review checked Planetsmith’s WindModel and StormTrack source. All reserved exports stayed unopened.

## Reproduction and environment

```bash
python3 -m unittest -v tools/atmosphere/test_baseline.py
python3 -m tools.atmosphere.run_1a --variants
```

| Item | Value |
|---|---|
| Model revision | `1a-baseline-v1` (review run on working tree based on `b2879fa`) |
| Environment | Python `3.14.8`, `macOS-27.3-arm64`, NumPy `2.5.5`, Pillow `13.0.0` (no `scipy`, `matplotlib`, or `pandas`) |
| Primary input | `.local/11g-typhoon/full-local-weather-11-dev.tsv` (SHA-256 `2a9886d42cdaa6139a6f1eb3e32ba8a36f31e11445a3826242c1e76fbb5f6bee`) |
| Dev variants (non-tuned) | `full-local-weather-11-dev-earth30.tsv` (`37678b47416f2b17f3301c0e30f040302d30800a240580107583ff35bee68f31`), `full-local-weather-11-dev-earth40.tsv` (`28c7d7c3a4e51581d5f6021c0b9d76f47ab83b6cb7955cc183bae8cc430d99da`) |
| Code | [contract.py](../../tools/atmosphere/contract.py), [planetsmith_tsv.py](../../tools/atmosphere/readers/planetsmith_tsv.py), [model.py](../../tools/atmosphere/model.py), [render.py](../../tools/atmosphere/render.py), [run_1a.py](../../tools/atmosphere/run_1a.py), [test_baseline.py](../../tools/atmosphere/test_baseline.py) |
| Generated outputs (gitignored) | `.local/atmosphere/1a/` (`manifest.json`, `inventory.json`, `summary.json`, `samples.csv`, `samples.json`, `variants_summary.json`, `maps/*.png`) |
| Runtime (`11-dev`) | TSV read `0.931 s`, grid prep `0.028 s`, 4-date eval `0.012 s`, 8 PNG renders `0.319 s` |

## Input contract and TSV inventory (`full-local-weather-11-dev.tsv`)

The common `WorldInput` contract lives in `tools/atmosphere/contract.py`. `model.py` has zero imports from `readers/`, so Stage 1B can supply Real Earth arrays through a second reader without modifying any model equation.

- **Header:** `# seed -1401110502 average 0.4957625 tiles 590492`; `#N` (360 floats, `[-15.672, +13.797]°`); `#S` (360 floats, `[-15.102, +13.117]°`), 1° steps from `−180°`.
- **Columns (12):** `id`, `lon`, `lat`, `belt`, `kind`, `winter`, `summer`, `inland`, `moist`, `east`, `biome`, `elev`.
- **Counts & integrity:** `590,492` rows, `590,492` unique tile IDs (`0..590491`), `0` non-finite numeric values.
  - Land (`L`): `384,184` tiles (`elev` `0..5961 m`, `winter` `−74.62..+31.75 °C`, `summer` `−14.30..+41.31 °C`, `inland` `0.05..1.00`, `moist` `0.069..3.000`).
  - Ocean (`O`): `199,978` tiles (`elev` `−500..0 m`, `winter` `−41.06..+29.59 °C`, `summer` `−3.96..+38.44 °C`).
  - Other water (`W`): `6,330` tiles (`Lake`: `3,462`, `SeaIce`: `2,868`).
- **Sentinels converted:** `inland` and `moist` store `-1.000` on all `O` and `W` tiles; converted to `NaN` so water is never averaged as `−1`. No `UNSET_SEASONAL_TEMPERATURE` values appear.
- **Excluded / absent fields:**
  - `east` (`L_east_1 = 6,743`, `O/W = 0`) is a binary adjacent-east-ocean flag from `TileStormReader`, **not** a wind vector, and is excluded from wind derivation.
  - `monsoon_strength` and `coastal_anomaly` are **absent** from full-world 11g TSV exports and recorded as `status="unavailable"`.
- **Prevailing wind recovery:** Reconstructed `StormTrack.BeltLatitude` from `#N`/`#S` matches the TSV `belt` column to `max |err| = 0.00173°` (3-decimal TSV rounding). Prevailing direction follows Planetsmith's `WindModel.PrevailingWind` (trades `< 30°` westward, westerlies `30–60°` eastward, polar easterlies `≥ 60°` westward, scaled along the bent belt's poleward slope).
- **Equatorial seasonal step:** Raw `winter`/`summer` values are local-hemisphere minima/maxima, creating a mean `summer − winter` amplitude of `8.20 °C` (`0..+2.5°`) and `8.19 °C` (`−2.5..0°`) across the equator. The baseline uses `tanh(lat / 10°)` to blend the seasonal sign smoothly through the equator without a step discontinuity.

## Baseline equations and frozen configuration (`1a-baseline-v1`)

1. **Grid (`2.5° × 2.5°`, `72 × 144`):** `10,332` populated cells and `36` empty polar-cap cells filled by nearest populated cell on the unit sphere. Tile temperatures are lapse-adjusted to sea level (`min(45, max(0, elev − 250) × 0.006) °C`) before binning separately for land and water. `belt_lat` is evaluated directly from `#N`/`#S` at grid centers.
2. **Seasonal interpolation (60-day year):** Sampled at Days `5` (NH Spring / SH Autumn), `20` (NH Midsummer / SH Midwinter), `35` (NH Autumn / SH Spring), and `50` (NH Midwinter / SH Midsummer).
   $$\phi_{\mathrm{NH}}(d, \mathrm{lag}) = -\cos\!\left(\frac{2\pi ((d - \mathrm{lag}) - 50)}{60}\right)$$
   Lags: `land = 1.5 d`, `ocean = 7.0 d`, `belt = 3.0 d`.
3. **Single-source pressure (`rel_hPa`):** Planetary belts enter **only** via the belt pressure profile (`P_belt`):
   - `β = clip(belt_lat − 6° · φ_NH(d, 3.0) · cos(lat), −90°, +90°)`
   - `P_belt(|β|)` raised-cosine knots: `(0°, −4.0)`, `(30°, +9.0)`, `(60°, −12.0)`, `(90°, −2.0) rel_hPa`.
   - Thermal anomaly: `P_therm = −0.85 · smooth(T_sl − zonal_mean(T_sl), σ=8°)`.
   - Surface: `P_sfc = smooth(P_belt + P_therm, σ=3°)`
   - Lower: `P_low = smooth(P_sfc, σ=5°) + 0.25 · smooth(T_sl − 10°, σ=10°)`
   - Upper: `P_upp = smooth(P_sfc, σ=7.5°) + 1.15 · smooth(T_sl − 10°, σ=12°)`
   All smoothing (`smooth_spherical`) uses an across-the-pole meridional Gaussian pass (180° longitude shift) and a zonal Fourier Gaussian filter scaled by `1/cos(lat)` to prevent polar amplification.
4. **Damped geostrophic / Ekman wind (`rel_wind`):** With `G_x = (1/cos lat) ∂P/∂λ`, `G_y = ∂P/∂φ` (`rel_hPa/deg`), `f = sin(φ)`, `wind_scale = 0.85`:
   $$u = s \frac{-r_{\mathrm{eff}} G_x - f G_y}{f^2 + r_{\mathrm{eff}}^2}, \qquad v = s \frac{f G_x - r_{\mathrm{eff}} G_y}{f^2 + r_{\mathrm{eff}}^2}$$
   Effective damping `r_eff = sqrt(r_base² + (r_eq · exp(−(lat/10°)²))²)`:
   - Surface: `r_base = 0.22(1−f_L) + 0.42 f_L + 0.22 clip(h_L/3000,0,1) + 0.16 clip(σ_h/800,0,1)`, `r_eq = 0.30`.
   - Lower: `r_base = 0.10 + 0.05 f_L + 0.04 clip(h_L/3000,0,1)`, `r_eq = 0.25`.
   - Upper: `r_base = 0.05`, `r_eq = 0.28`.
5. **Conventions:** Vectors `(u, v)` point **toward** destination (`+u` East, `+v` North). Tables report **source bearing** (`deg_from_north_cw`), undefined (`None` / `NaN`) when speed `< 0.08 rel_wind`. Arrows on maps point **toward** destination.
6. **Shared-flow control:** Lower-atmosphere direction scaled by fixed multipliers (`0.65×` surface, `1.00×` lower, `1.65×` upper) with `0°` vertical turning wherever both bearings are defined.

## Verification results

All 8 unit tests in `tools/atmosphere/test_baseline.py` passed (`0.034 s`), confirming provider independence (synthetic dummy world without `planetsmith_tsv`), bearing conventions, `WindModel` signs/seam, NH/SH aqua-planet belt signs, thermal low/high hydrostatic reversal, exact longitude wrap, detection of a synthetic seam jump, the calm map mask and polar convergence.

### Geometry, seam, polar, and finiteness checks

Location queries beyond ±88.75° blend linearly from the outermost grid ring to its mean pressure and zero wind at the pole. This convention makes polar samples independent of longitude and leaves the gridded model unchanged. Both poles have undefined bearings.

The table's ±180° difference checks equivalent coordinates only. For continuity, compare the absolute step from +178.75° to −178.75° with the largest interior longitude step in the same row for pressure, u and v at each height. Flag a step above 1.5 times that maximum plus `1e-9` in field units. This diagnostic threshold allows a local maximum at the seam. The runner exits unsuccessfully if any row exceeds it.

Across 72 rows × 9 fields × 4 dates × 3 worlds, **0 of 7,776** comparisons were flagged. Maximum ratios were 1.186 on 11-dev, 1.028 on earth30 and 1.029 on earth40. See `geometry_checks.seam_steps` in `summary.json` and the variant maxima in `variants_summary.json`.

#### Primary world (11-dev)

| Date | `P_sfc` (`rel_hPa`) | `P_upp` (`rel_hPa`) | Surface med / max (`calm%`) | Upper med / max (`calm%`) | `±180°` seam diff | Eq. absolute ΔP_sfc (`−1.25°↔+1.25°`) | Upper polar/midlat | Non-finite |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Day 5 (shift `−1.9°`) | `−15.3..+12.6` | `−53.9..+21.7` | `0.53 / 2.74` (`5.2%`) | `0.80 / 2.82` (`4.2%`) | `0.00e+00` | `1.30` | `0.16` | `0` |
| Day 20 (shift `+5.7°`) | `−18.9..+12.6` | `−77.9..+28.3` | `0.54 / 2.62` (`4.3%`) | `1.10 / 3.63` (`6.5%`) | `0.00e+00` | `1.80` | `0.21` | `0` |
| Day 35 (shift `+1.9°`) | `−17.1..+12.7` | `−51.8..+21.9` | `0.53 / 2.80` (`4.6%`) | `0.85 / 2.77` (`3.7%`) | `0.00e+00` | `0.97` | `0.14` | `0` |
| Day 50 (shift `−5.7°`) | `−20.5..+12.8` | `−78.9..+25.2` | `0.56 / 3.01` (`3.2%`) | `1.01 / 3.74` (`5.7%`) | `0.00e+00` | `1.93` | `0.23` | `0` |

### Belt-only ablation vs Planetsmith `WindModel.PrevailingWind`

With `thermal_enabled=False` and `belt_shift_amp_deg=0`, the comparison includes 5,493 non-calm surface cells, 5,492 lower cells and 5,458 upper cells.

| Band | Surface med (`≤45°`) | Lower med (`≤45°`) | Upper med (`≤45°`) |
|---|---:|---:|---:|
| NH trades (`7–23°`) | `54.1°` (`26.1%`) | `26.7°` (`86.9%`) | `12.4°` (`94.2%`) |
| NH westerlies (`37–53°`) | `31.8°` (`84.9%`) | `12.1°` (`100.0%`) | `6.1°` (`100.0%`) |
| NH polar (`67–83°`) | `23.4°` (`95.0%`) | `14.4°` (`93.7%`) | `15.9°` (`85.7%`) |
| SH trades (`7–23°`) | `44.6°` (`51.4%`) | `23.1°` (`87.7%`) | `13.4°` (`94.7%`) |
| SH westerlies (`37–53°`) | `30.3°` (`93.5%`) | `11.5°` (`100.0%`) | `6.6°` (`100.0%`) |
| SH polar (`67–83°`) | `25.2°` (`97.5%`) | `17.2°` (`94.3%`) | `22.2°` (`85.5%`) |
| **All core bands** | **`33.4°` (`73.6%`)** | **`17.2°` (`93.5%`)** | **`11.4°` (`93.3%`)** |

**Why the trades exceed pure zonal belts by ~23–27° at lower level (and 45–54° at surface):** Planetsmith's `WindModel` blows strictly along the bent belt with zero equatorward Hadley inflow. Because `f = sin(lat)` is small in `7–23°`, the damped geostrophic/Ekman balance naturally turns the NE and SE trades equatorward toward the ITCZ (`atan(r_eff / f)`). At upper level (low `r`), the trade median drops to `12.4°–13.4°`.

### Dev-family variant transfer (non-tuned)

| Variant | Unique tiles (`L`/`O`/`W`) | Belt-only lower core med | Full lower Day 20 core med | Seam diff | Upper polar/midlat | Coast `Δdir ≥ 90°` | Non-finite |
|---|---:|---:|---:|---:|---:|---:|---:|
| `11-dev-earth30` | `590,492` (`176,088`/`400,849`/`13,555`) | `15.0°` | `22.1°` | `0.00e+00` | `0.16` | `24.0%` | `0` |
| `11-dev-earth40` | `590,492` (`234,702`/`344,416`/`11,374`) | `15.4°` | `23.3°` | `0.00e+00` | `0.18` | `29.3%` | `0` |

## Seasonal changes, calm cases, and three heights vs shared-flow control

- **Seasonal circulation (`Day 20` vs `Day 50`):** Land `P_sfc` shifts by `−13.6` to `+16.5 rel_hPa` between solstices. A broad winter high develops over the northern high-latitude continent (`+60°..+75° N, +60°..+120° E`) while a strong oceanic low deepens north-west of it. Across all coastal cells (`0.15 ≤ land_frac ≤ 0.85`), `29.9%` reverse wind direction by `≥ 90°` (median shift `32.3°`; land median `35.2°`, p90 `156.0°`).
- **Calm cases (`< 0.08 rel_wind`):** `3.2%–5.2%` of surface cells and `4.5%–7.1%` of lower cells fall calm, concentrated near subtropical ridge axes, continental thermal-pressure saddles, and the poles. All calm bearings are `None` / `NaN`.
- **Three heights vs shared-flow control:** The shared-flow control has `0°` turning wherever both bearings are defined. Map 08 shows gray wherever either layer is calm, including 1,108 lower–upper cells on Day 20.
  - **Surface vs Lower (`median 20.7°–22.0°` turning):** Cross-isobar Ekman inflow is visibly stronger over continents and mountain ranges (`r_sfc` up to `1.0` with roughness/elevation drag) than over ocean.
  - **Lower vs Upper (`median 24.5°–37.2°` turning):** Hydrostatic thickness creates a distinct winter subtropical westerly jet (`3.6–3.7 rel_wind` in the winter hemisphere, weaker and poleward in summer), reverses shallow winter continental highs and summer thermal lows aloft, and separates midlatitude westerlies from tropical/polar easterlies.

## Representative location samples (`11-dev`, Days 20 & 50)

Source bearings are `deg_from_north_cw` (`None` = calm `< 0.08 rel_wind`). Full 4-date table (64 rows) is in `.local/atmosphere/1a/samples.csv`.

| Role | Tile (`lon`, `lat`) | Elev (m) | Day | `P_sfc` | `P_upp` | Surface `spd@from` | Lower `spd@from` | Upper `spd@from` | Ctrl Sfc `from` |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| NH tropical coast | `23486` (`+102.4`, `+13.0`) | `0` | 20 | `+3.24` | `+25.62` | `1.75@19.9°` | `2.09@44.7°` | `1.75@66.9°` | `44.7°` |
| NH tropical coast | `23486` (`+102.4`, `+13.0`) | `0` | 50 | `+10.01` | `+14.86` | `1.28@16.0°` | `0.79@30.2°` | `2.59@249.8°` | `30.2°` |
| SH tropical coast | `13954` (`−178.4`, `−16.2`) | `0` | 20 | `+1.63` | `+12.33` | `0.64@99.9°` | `0.56@56.3°` | `1.49@287.7°` | `56.3°` |
| SH tropical coast | `13954` (`−178.4`, `−16.2`) | `0` | 50 | `−3.01` | `+19.14` | `0.48@87.4°` | `0.60@70.2°` | `0.38@63.4°` | `70.2°` |
| NH midlat coast | `175259` (`−39.3`, `+42.0`) | `183` | 20 | `+7.03` | `+21.43` | `0.67@238.7°` | `0.79@257.7°` | `1.08@260.9°` | `257.7°` |
| NH midlat coast | `175259` (`−39.3`, `+42.0`) | `183` | 50 | `−2.64` | `−17.31` | `0.74@228.3°` | `1.18@249.8°` | `2.47@263.1°` | `249.8°` |
| SH midlat coast | `124116` (`+44.5`, `−42.0`) | `22` | 20 | `−4.13` | `−18.22` | `1.18@297.6°` | `1.42@285.2°` | `2.55@278.6°` | `285.2°` |
| SH midlat coast | `124116` (`+44.5`, `−42.0`) | `22` | 50 | `+6.99` | `+18.86` | `0.67@279.7°` | `0.73@273.9°` | `1.04@280.6°` | `273.9°` |
| NH deep inland | `818` (`+90.0`, `+55.0`) | `2490` | 20 | `−8.03` | `−2.65` | `0.06@None` | `0.14@250.1°` | `0.65@262.5°` | `250.1°` |
| NH deep inland | `818` (`+90.0`, `+55.0`) | `2490` | 50 | `+1.60` | `−47.02` | `0.28@56.7°` | `0.02@None` | `1.12@265.3°` | `None` |
| NH high mountain | `523262` (`+63.5`, `+47.0`) | `5961` | 20 | `−8.20` | `+7.19` | `0.64@256.2°` | `0.98@285.1°` | `1.42@289.8°` | `285.1°` |
| NH high mountain | `523262` (`+63.5`, `+47.0`) | `5961` | 50 | `−4.69` | `−36.49` | `0.13@121.6°` | `0.41@265.6°` | `1.72@276.9°` | `265.6°` |
| NH tropical ocean | `169536` (`−59.4`, `+15.0`) | `−28` | 20 | `−1.52` | `+23.37` | `1.28@52.1°` | `1.38@70.8°` | `1.08@71.0°` | `70.8°` |
| NH tropical ocean | `169536` (`−59.4`, `+15.0`) | `−28` | 50 | `+1.87` | `+14.50` | `1.00@26.0°` | `0.66@39.0°` | `1.52@254.4°` | `39.0°` |
| NH storm-track ocean | `333470` (`−122.7`, `+46.0`) | `−62` | 20 | `+9.45` | `+18.79` | `0.18@214.2°` | `0.39@261.7°` | `1.07@269.7°` | `261.7°` |
| NH storm-track ocean | `333470` (`−122.7`, `+46.0`) | `−62` | 50 | `−1.81` | `−19.31` | `1.01@259.9°` | `1.29@268.1°` | `2.19@271.4°` | `268.1°` |
| Equator control | `8` (`+58.3`, `0.0`) | `−2` | 20 | `−2.17` | `+18.82` | `0.36@226.2°` | `0.23@271.1°` | `0.96@4.5°` | `271.1°` |
| North polar control | `516619` (`−90.0`, `+89.8`) | `254` | 20 | `−2.39` | `−16.01` | `0.01@None` | `0.01@None` | `0.00@None` | `None` |

## Rendered maps (visually inspected)

The original 8 PNG maps in `.local/atmosphere/1a/maps/` were visually verified (North up, crisp coastline masks, periodic `±180°` wrap, arrows pointing toward destination):
`01_terrain_mask_elevation.png`, `02_prevailing_belts.png`, `03_temperature_seasonal_4dates.png`, `04_pressure_seasonal_4dates.png`, `05_wind_surface_4dates.png`, `06_wind_lower_4dates.png`, `07_wind_upper_4dates.png`, `08_heights_vs_control_day20_day50.png`.

## Limitations and handoff to Stages 1B–1D

- **No ridge deflection or ocean warmth currents yet:** By design, elevation enters only through surface/lower drag and sea-level lapse adjustment. Broad ridge deflection, rain-shadow shelter, and persistent warm/cool ocean currents belong to Stage 1D.
- **Relative units only:** `rel_hPa` and `rel_wind` are uncalibrated against m/s or hPa.
- **Frozen for 1B–1C:** Codex (1B) should build `tools/atmosphere/readers/real_earth.py` populating `WorldInput` without modifying `model.py` or `ModelConfig` (`1a-baseline-v1`).
- **Reserved data untouched:** No `parity-beta*` file was read or inspected in Stage 1A.
- **Review update:** Regenerated all eight maps, shortened the terrain caption and visually checked the revised turning mask on map 08.
