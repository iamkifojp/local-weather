# 1O · General gyre-aware ocean currents

## Registered protocol · 26 December 2026 · Antigravity

General gyre-aware western/eastern boundary currents and coastal Ekman upwelling on top of frozen [`U2_broad`](1r5b-monsoon.md#revised-owner-decision--26-december-2026) (`regional_1r5b.LADDER[1]` at `3e17470`). `P3_belts` remains the fixed comparison.

**Phase gate.** Clear: `1A`–`1C`, `1M`, `1D`, `1R`, `1R-2`, `1R-3`, `1R-4-1`, `1R-4-2`, `1P`, `1R-5`, and `1R-5b` (reviewed by Antigravity and switched to `U2_broad` at `13f57aa`) have no unapproved blockers. Recorded carryovers/exceptions stand (1.1 carryovers, 1P NH surface westerly exceptions, 1R-5b DJF winter exceptions, revised away-from-monsoon-coast ocean check, `0.01°` P3 cap tolerance, `U2_broad` limits). `1E` and `parity-beta*` remain blocked until after `1T`. No earlier modules, `src/`, `Mod/`, or `.local/` archives are modified.

### Model equations (`tools/atmosphere/ocean_1o.py`)

Pure NumPy, zero Earth-specific coordinates or region names. Solved on `ocean = grid.ocean_frac >= 0.5` with periodic longitude wrap and `cos φ` clamped `>= 0.05`.

1. **Stommel gyre streamfunction (annual-mean surface wind):**
   Smooth annual-mean `U2_broad` surface winds `(u_ann, v_ann)` at `STRESS_SMOOTH_DEG = 2.5°` as linear wind stress `(τ_x, τ_y)`. Compute spherical curl `curl = (1/cos φ)(∂τ_y/∂λ − ∂(τ_x cos φ)/∂φ)`. Solve the M-matrix equation
   `(-ε ∇²ψ − ∂ψ/∂λ + μ ψ) = −curl`
   with `ε = 0.07`, `μ = 1e-3`, Dirichlet `ψ = 0` on land, and forward-upwind `∂ψ/∂λ`. Recover `u_g = −∂ψ/∂φ`, `v_g = +(1/cos φ) ∂ψ/∂λ` masked to ocean.
2. **Background ocean temperature profile:**
   Row-mean annual `0.5 (t_sl_water_winter + t_sl_water_summer)` over `ocean`, linearly interpolated across all-land rows, floored at `-1.8°C`, smoothed in latitude with a `7.5°` Gaussian → `(t_bg, ∂T_bg/∂φ)`.
3. **Coastal Ekman upwelling forcing (seasonal):**
   Outward-from-land unit normal `(-∇L)/|∇L|` from `L = smooth(land_frac, 3.0°)`. Coastal weight `clip(|∇L| / 0.08, 0, 1) * ocean`. Ekman transport `s = tanh(φ / 8.0°)`, `(e_x, e_y) = (s v, −s u)`, offshore component `max(e · n, 0)`. Thermocline factor `clip((t_bg − 4.0) / 14.0, 0, 1)`. Forcing `q_up = −4.0 * coast_w * offshore_ek * thermo`.
4. **SST anomaly advection–diffusion:**
   Capped gyre velocities `u = 0.80 tanh(0.10 u_g / 0.80)`, `v = 0.35 tanh(0.10 v_g / 0.35)`. Solve upwind advection + zero-flux Neumann diffusion (zero across land-ocean edges, periodic in longitude):
   `(u · ∇ − 0.08² ∇² + 1) T' = −v ∂T_bg/∂φ + q_extra`.
   All linear solves use Jacobi-preconditioned BiCGSTAB (`tol = 1e-8`, `maxiter = 600`), raising on `rel_res > 1e-6` or non-finite values.
5. **Coupling back to atmosphere:**
   For `1b_seasonal` and development worlds, apply `delta = α_air * T' * (ocean_frac / (1 − land_frac))` to `t_sl_water_winter` and `t_sl_water_summer` only (`t_sl_land_*` and lake tiles stay strictly unchanged, avoiding Planetsmith land double-counting), then re-evaluate `P3_belts` + `U2_broad`. For `observed_temperature` (ERA5 ocean air), simulated ocean increments are not added.

### Candidate ladder

| Candidate | Gyre | Upwelling | `α_air` | Description |
|---|---:|---:|---:|---|
| `O0_off` | No | No | `0.00` | Frozen `U2_broad` control (must match 1R-5b exactly) |
| `O1_gyre` | Yes | No | `0.50` | Persistent Stommel gyre SST anomaly |
| `O2_gyre_upwell` | Yes | Yes | `0.50` | Stommel gyre + seasonal coastal Ekman upwelling |
| `O3_soft` | Yes | Yes | `0.25` | Same SST as `O2` with halved air-sea coupling |

### Pass marks and selection

Run `python3 -B -m tools.atmosphere.run_1o` once into `.local/atmosphere/1o/`.

- **SST marks (1D/1R-2 protocol, `.local/atmosphere/1d/sst.npz`, zonal centring over `ocean_frac >= 0.9` with finite SST, cosine weights):**
  - `sst_4box`: equal-weighted annual MAE across `Japan`, `North Atlantic`, `California`, and `Atacama` `≤ 2.40°C` (strictly better than zero `3.015°C` and 1D `2.607°C`).
  - `sst_signs`: all 4 primary boxes have the right annual sign (`Japan > 0`, `North Atlantic > 0`, `California < 0`, `Atacama < 0`) AND at least one of 1D's NH subpolar wrong-sign boxes (`Labrador and Newfoundland < 0` or `Western Europe > 0`) has the right sign and lower MAE than zero.
  - `sst_global`: `Global valid ocean` annual MAE strictly `< zero_mae`.
  - Report `Western Arabian Sea`, `Western Europe`, `Labrador and Newfoundland`, `Western Australia`, and seasonal rows alongside.
- **Atmospheric checks:** exact 14 checks from `1R-5b` (using `P0_control`, `P3_belts`, and `1R-5b` `p3_scales`), plus `*_vs_p3` and `*_vs_u2` delta columns in `pressure.csv`, `turning.csv`, and `regions.csv`.
- **Selection rule:** First candidate in `(O1_gyre, O2_gyre_upwell, O3_soft)` passing ALL SST marks AND ALL 14 atmospheric checks. Otherwise `recommendation = None` and present coupled vs uncoupled options for owner review.

## Results and recommendation · 26 December 2026 · Antigravity

Scored once at `6044840` into `.local/atmosphere/1o/` (following the pre-registration commit `8893257` and import fix `6044840`). **`recommendation = None`.** Every candidate **passed all 3 SST marks** and **passed 12 of 14 atmospheric checks**, failing only the two tight P3 DJF exception caps by `+0.09°` to `+0.79°` when coupled back into air temperature. Nothing is frozen until the owner decides.

### Integrity & solver convergence

- `45/45` code hashes and `36/36` output hashes match `.local/atmosphere/1o/manifest.json`.
- `O0_off` matches `.local/atmosphere/1r5b/regions.csv` `U2_broad` exactly (`0` diffs).
- All BiCGSTAB solves converged cleanly on Earth (`stommel rel_res = 7.71e-9`, `sst rel_res ≤ 6.81e-9`) and all three development worlds (`0` non-finite values, `0` seam flags, `0.0` land/lake temperature delta).

### Annual zonally-centred SST (`day 0`, °C)

| Region | Cells | ERA5 mean | Zero MAE | `O1_gyre` mean | `O1_gyre` MAE | `O2_gyre_upwell` mean | `O2_gyre_upwell` MAE |
|---|---:|---:|---:|---:|---:|---:|---:|
| Japan | 31 | `+0.79` | `0.815` | `+2.04` | `1.254` | `+2.11` | `1.319` |
| North Atlantic | 66 | `+2.43` | `3.113` | `+0.46` | `3.098` | `+0.28` | `3.140` |
| California | 27 | `−3.52` | `3.522` | `−2.67` | `1.011` | `−2.60` | `1.026` |
| Atacama | 25 | `−4.61` | `4.608` | `−1.42` | `3.183` | `−2.04` | `2.572` |
| **4-box equal MAE** | — | — | **`3.015`** | — | **`2.137`** | — | **`2.014`** |
| Western Arabian Sea | 24 | `−0.32` | `0.477` | `+0.89` | `1.246` | `+0.79` | `1.144` |
| Western Europe (audit) | 38 | `+3.14` | `3.190` | `−0.67` | `3.810` | `−0.61` | `3.750` |
| Labrador & Newfoundland (audit) | 17 | `−2.91` | `2.910` | `−0.89` | `2.390` | `−1.02` | `2.250` |
| Western Australia (audit) | 39 | `−0.30` | `0.740` | `−1.57` | `1.267` | `−1.61` | `1.315` |
| **Global valid ocean** | 5,500 | `0.00` | **`1.406`** | `0.00` | **`1.223`** | `0.00` | **`1.183`** |

- `O2_gyre_upwell` and `O3_soft` share the same SST field: 4-box MAE **`2.014°C`** (vs `3.015°C` zero, `2.607°C` 1D, `2.40°C` mark), global valid ocean MAE **`1.183°C`** (nearly matching 1R-2's prescribed `1.15°C` with zero Earth-specific coordinates).
- All 4 primary boxes have the correct annual sign. **`Labrador and Newfoundland` flipped from 1D's wrong sign (`+0.41°C`, MAE `3.32°C`) to `−1.02°C` (MAE `2.25°C`, beating zero `2.91°C`).**
- **Seasonal upwelling response (`Western Arabian Sea`):** `O2_gyre_upwell` cools from `+1.10°C` (MAM) to `+0.02°C` (JJA, `−1.08°C` swing) as Somali/Oman summer winds drive offshore Ekman transport (ERA5: `+1.27°C` → `−1.31°C`), then rebounds to `+1.01°C` (SON) and `+1.04°C` (DJF).

### Seasonal SST (`O2_gyre_upwell` vs ERA5, °C)

| Region | MAM (obs / O2 / MAE) | JJA (obs / O2 / MAE) | SON (obs / O2 / MAE) | DJF (obs / O2 / MAE) |
|---|---|---|---|---|
| Western Arabian Sea | `+1.27 / +1.10 / 0.38` | `−1.31 / +0.02 / 1.35` | `−0.88 / +1.01 / 1.89` | `−0.39 / +1.04 / 1.43` |
| Japan | `+0.08 / +2.12 / 2.04` | `+1.30 / +2.16 / 0.91` | `+1.48 / +2.09 / 0.68` | `+0.31 / +2.07 / 1.76` |
| North Atlantic | `+2.60 / +0.21 / 3.84` | `+2.37 / +0.32 / 2.47` | `+2.11 / +0.33 / 2.44` | `+2.62 / +0.27 / 3.82` |
| California | `−2.44 / −2.61 / 0.51` | `−5.10 / −2.59 / 2.51` | `−4.19 / −2.62 / 1.62` | `−2.35 / −2.58 / 0.63` |
| Atacama | `−4.12 / −1.90 / 2.22` | `−4.85 / −1.85 / 3.00` | `−5.20 / −2.13 / 3.07` | `−4.27 / −2.26 / 2.00` |

### Atmospheric coupling & checks (`1b_seasonal` and dev worlds)

| Metric | `O0_off` (`U2`) | `O1_gyre` | `O2_gyre_upwell` | `O3_soft` | Limit |
|---|---:|---:|---:|---:|---:|
| SST 4-box / global MAE (°C) | `3.015 / 1.406` | `2.137 / 1.223` | **`2.014 / 1.183`** | **`2.014 / 1.183`** | `≤ 2.40 / < 1.406` |
| Arabian Sea sfc DJF (°) | `19.93` | `20.54` | `20.75` | `20.34` | `≤ 19.96` (P3 cap) |
| N. Atlantic westerlies sfc DJF (°) | `17.95` | `18.05` | `18.17` | `18.06` | `≤ 17.96` (P3 cap) |
| Arabian Sea JJA sfc / 850 hPa (°) | `3.90 / 7.97` | `4.36 / 8.17` | `4.59 / 8.35` | `4.25 / 8.16` | `≤ 45` |
| India & Bay JJA sfc / 850 hPa (°) | `8.93 / 11.16` | `8.78 / 11.13` | `8.68 / 11.08` | `8.81 / 11.12` | `≤ 45` |
| Arabian Sea 850 / 250 JJA speed | `0.600 / 1.167` | `0.602 / 1.208` | `0.603 / 1.214` | `0.602 / 1.190` | `0.5–1.5` |
| India & Bay 850 / 250 JJA speed | `1.245 / 1.430` | `1.246 / 1.478` | `1.250 / 1.499` | `1.247 / 1.465` | `0.5–1.5` |
| Japan DJF sfc error / sfc turn (°) | `24.26 / 83.6` | `21.28 / 86.1` | **`21.32 / 86.7`** | `22.79 / 85.2` | report |
| Worst false jet (m/s) | `4.81` | `4.87` | `4.88` | `4.84` | `≤ 5.0` |
| Dev annual sfc / 850 max Δ (°) | `+0.79 / +3.28` | `+0.50 / +3.33` | `+0.63 / +3.37` | `+0.45 / +3.22` | `≤ 10` |
| Dev away-from-coast sfc / 850 max Δ (°) | `+3.99 / +9.09` | `+4.06 / +9.18` | `+3.97 / +9.07` | `+3.75 / +9.14` | `≤ 10` |

- **Only two checks failed** on all three coupled candidates (`regional_limits` and `regional_rows`), both solely from tiny bumps on the pre-pinned P3 DJF caps (`Arabian Sea` surface DJF `+0.38°` to `+0.79°`; `North Atlantic` surface DJF `+0.09°` to `+0.21°`).
- **Notable side improvements:** Japan's DJF surface error improves **`−2.94°`** (`24.26° → 21.32°`), and its seasonal turn rises `83.6° → 86.7°`.
- **Tight speed margin:** `O2_gyre_upwell` pushes India/Bay 250 hPa JJA speed to `1.4992×` (just below `1.50×`), whereas `O3_soft` holds it at `1.4648×`.

### Maps inspected

Inspected `sst_annual.png`, `sst_seasonal.png`, `sst_dev_worlds.png`, `O2_gyre_upwell_Asia.png`, `O2_gyre_upwell_pressure.png`, and `O2_gyre_upwell_dev.png`:
- `sst_annual.png` shows coherent western-boundary warming (Kuroshio, Gulf Stream, Agulhas, Brazil, East Australian) and eastern-boundary cooling (California, Humboldt/Atacama, Canary, Benguela) plus the cold Labrador Current. The `O2 − ERA5` panel highlights the remaining model limit: the linear Stommel gyre misses the strong NE-tilted North Atlantic Drift reaching Western Europe (leaving Western Europe cool at `−0.61°C` vs ERA5 `+3.14°C`) and is slightly too warm east of Japan (`+2.11°C` vs `+0.79°C`).
- `sst_seasonal.png` clearly shows the seasonal blue upwelling tongue off Somalia/Oman appearing in Jun–Aug and clearing in Dec–Feb.
- `sst_dev_worlds.png` shows smooth, physically consistent gyres on `11-dev`, `earth30`, and `earth40`.
- `O2_gyre_upwell_Asia.png`, `pressure.png`, and `dev.png` show no regressions, seams, or visual artifacts compared to `U2_broad`.

### Owner decision options before `1T`

1. **Accept `O2_gyre_upwell` as an uncoupled SST layer for `1T` (preserves all 14 `U2_broad` wind checks intact):** retain `O2`'s gyre + seasonal Ekman upwelling SST field (`2.014°C` 4-box MAE, `1.183°C` global MAE, Labrador fixed) as a persistent ocean thermal layer feeding Phase 2 moisture / Phase 3 cyclones without altering `U2_broad`'s winds or tripping the two DJF exception caps.
2. **Accept `O3_soft` coupled (`α_air = 0.25`) with revised DJF exception caps:** smallest wind drift (`Arabian Sea` sfc DJF `+0.38°`, `N. Atlantic` sfc DJF `+0.10°`, India 250 hPa speed `1.465×`), Japan DJF sfc improves `−1.47°`, and full SST field retained.
3. **Accept `O2_gyre_upwell` coupled (`α_air = 0.50`) with revised DJF exception caps:** strongest Japan improvement (`−2.94°` DJF, turn `86.7°`), slightly larger cap bumps (`+0.79°`, `+0.21°`) and India 250 hPa speed at `1.499×`.

## Owner decision · 26 December 2026

**`O3_soft` (`ocean_1o.LADDER[3]`, `α_air = 0.25`) is frozen at `6044840` as the atmospheric+ocean base for `1T`.** `P3_belts` remains the fixed comparison. The owner chose `O3_soft` to retain ocean–atmosphere coupling (all 3 SST marks passed, global and tropical SLP correlation improved in all four seasons, `North Pacific westerlies` JJA cleared back under the original `+10°` limit at `21.10°`, Japan surface winds improved) while preserving comfortable `250 hPa` speed margin (`1.465×` vs `O2`'s `1.499×`) and smaller upper-wind side shifts (`≤ 4.5°` vs `8.9°`).

**Updated exceptions and carried-forward limits.**
- `Arabian Sea` surface DJF cap updated from `19.95°` (`P3`) to `20.34°` (`+0.39°`).
- `North Atlantic westerlies` surface DJF cap updated from `17.95°` (`P3`) to `18.06°` (`+0.11°`).
- `North Pacific westerlies` surface JJA cleared back under the original `P0 + 10°` limit (`21.10°` vs `21.14°`).
- Remaining limits carried forward: false jet `4.84 m/s` (limit `5.0`), `11-dev` away-from-coast 850 hPa `+9.14°` (limit `10°`), `India & Bay` 250 hPa JJA speed `1.465×` (limit `1.50×`), `Western Europe` SST `−0.61°C` vs ERA5 `+3.14°C`, and `Japan` JJA 850 hPa `18.62°`.

Codex reviewed `13f57aa..e677108` on 26 December. All 45 code and 36 output hashes matched, and all 312 control rows matched U2. Corrected the Arabian Sea control (19.93° for U2, 19.95° for P3) and Japan summer lower error (18.62° for O3, 18.40° for U2). `1E` and `parity-beta*` remain blocked.
