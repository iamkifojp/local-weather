# 1T-6d · Smooth shelter, tight coastal drag, and seasonal land heating

## Pre-registration · 26 December 2026 · Antigravity

The owner approved Option 1 after the independent review of [1T-6c](1t6c-arabian-sea.md). The [1T-5 baseline](../../IMPLEMENTATION_PLAN.md#final-1e-freeze) (`Final`) remains unchanged. All earlier accepted exceptions and carryovers stand. No `1E` access, `parity-beta*` reads, downloads, game launch, runtime edits, or freeze.

### Changes from the earlier 1T-6d draft

- **Dropped cause `R` (warm-sea rain low).** On the `O3` ocean grid, the western Arabian Sea (`52–63°E`) is warmer than the eastern Arabian Sea (`63–74°E`) in all four seasons (`+0.22 / +0.02 / +0.25 / +0.19°C` vs `−0.04 / −0.09 / +0.08 / −0.02°C` relative to the sea zonal mean) and warmer than the Bay of Bengal in SON (`27.2°C` vs `27.1°C`). There is no warm-pool signal to drive an October Bay of Bengal low.
- **Dropped the 4-season Arabian east–west sign gate.** In ERA5, SON's only low sits over the Bay of Bengal (`−0.6 hPa`) while Arabia (`+1.4 hPa`) stays warmer than India (`+3.4°C` vs `+0.1°C` in ERA5; `+2.8°C` vs `+0.8°C` in the model).
- **Added `S` (smooth basin-fetch shelter) and `D` (tight coastal drag)** to directly fix the two defects isolated in `1T-6c` and its review.

### Equations and constants

All equations live in [tools/atmosphere/fix_1t6d.py](../../tools/atmosphere/fix_1t6d.py). Zero Earth-specific coordinates, region names, or edits to earlier modules (`model.py`, `contract.py`, `planetary_1p.py`, `regional_1r5b.py`, `ocean_1o.py`, `mountain_1t4.py`, `ice_1t5.py`, `equator_1t6.py`, `run_1t6.py`, `run_1t6b.py`, `diagnose_1t6c.py`, `trace_1t6d.py`).

1. **`S` · Smooth basin-fetch shelter (`SHELTER_SIGMA_LON_DEG = 18.0°`).**
   Apply a periodic zonal FFT Gaussian filter along longitude (matching `model.smooth_spherical`'s zonal kernel `exp(-0.5 * min((k * radians(sigma))^2, 80.0))`) to `equator_1t6.open_ocean_weight(grid)` before multiplying `dp_eq` and `lam`.
   - *Physical/model justification:* `18.0°` (~2,000 km basin fetch scale) matches `U2_broad`'s `20°` plateau scale and prevents a sharp longitudinal step along coastal basin boundaries. On Earth it reduces `P`'s spurious Arabian cap-box gradient by >92% (`+0.0394 → +0.0030`) while preserving `EqPac = 0.94`, `ArabCap = 0.22`, `Bengal = 0.13`, `EqInd = 0.18`.

2. **`D` · Tight coastal drag (`TIGHT_DRAG_SMOOTH_DEG = 1.0°`).**
   Recompute `r_sfc_base` with `grid.land_frac * elev_norm` (fixing unweighted coastal elevation drag) and `TIGHT_DRAG_SMOOTH_DEG = 1.0°` instead of `2.5°`:
   ```text
   raw = R_SFC_OCEAN * (1 - land_frac)
       + cfg.r_sfc_land * land_frac
       + cfg.r_sfc_elev_coeff * land_frac * elev_norm
       + cfg.r_sfc_rough_coeff * land_frac * rough_norm
   r_sfc_base_tight = smooth_spherical(raw, 1.0, lat, cfg.grid_deg)
   r_sfc_eff_tight = sqrt(r_sfc_base_tight^2 + (R_EQ_SFC * eq_gauss)^2)
   ```
   Use the same `extra_elev_tight = smooth_spherical(cfg.r_sfc_elev_coeff * land_frac * elev_norm, 1.0, lat, cfg.grid_deg)` inside `e5`'s land-only elevation-drag relief, and compose equatorial drag relief cleanly on top of `r_base_hg_tight`. Surface layer only (`r_low_eff` and `r_upp_eff` untouched).
   - *Physical/model justification:* `1.0°` is the tightest smoothing scale tested that clears `0` seams on Earth and all three development worlds (`11-dev`, `earth30`, `earth40`). It lowers mean drag from `0.194 → 0.165` (Arabian Sea) and `0.210 → 0.182` (Bay of Bengal) while leaving open-ocean trades unchanged at `0.135`.

3. **`H` · Seasonal-anomaly land heating (`C_SEASON_HEAT_FRAC = 0.5`, `HEAT_FADE_START_DEG = 32.0°`, `HEAT_FADE_END_DEG = 58.0°`).**
   Row-mean-preserving surface pressure term from seasonal land temperature anomaly:
   ```text
   raw = smooth_spherical(land_frac * (t_sl_c - annual), cfg.thermal_sigma_deg, lat, cfg.grid_deg)
   anom = raw - raw.mean(axis=1, keepdims=True)
   fade = 1 - ramp(|lat|, 32.0, 58.0)
   dp_h = fade * smooth_spherical(-0.5 * cfg.thermal_pressure_coeff * anom, cfg.p_sfc_sigma_deg, lat, cfg.grid_deg)
   ```
   Surface layer only. Recomputes `state.surface` using `state.r_sfc_eff`.
   - *Physical/model justification:* `0.5 * cfg.thermal_pressure_coeff = 0.425 hPa/°C` matches `P3`'s `0.50` redistribution fraction without fitting to ERA5 slopes. Subtracting each latitude's zonal mean guarantees zero change to any latitude's average pressure.

### Registered arms

All non-`Final` arms use `E3` base constants and `M2` timing unchanged. `I` is `LI`'s inland blend (`foothill_low=False, inland=True`).

| Arm | Purpose |
|---|---|
| `Final` | Frozen `1T-5` baseline (must reproduce `1T-6b` exactly) |
| `C+M2` | Top `1T-6b` control (must reproduce `1T-6b` exactly) |
| `PC+M2+I` | Unsmoothed `PC` shelter + `I` (isolates `P`'s edge defect with `C` and `I` active) |
| `SC+M2+I` | Smooth shelter `S` + `C` + `I` |
| `SC+M2+I+D` | Adds tight coastal drag `D` |
| `SC+M2+I+H` | Adds seasonal land heating `H` alone |
| `SC+M2+I+DH` | Adds both `D` and `H` |

### Structural checks (`--check` before scoring)

1. Earth + all 3 development worlds (`11-dev`, `earth30`, `earth40`), all 4 dates, all 7 arms: `0` non-finite values, `0` seams.
2. Hemisphere mirror symmetry on Earth for all 7 arms (`max_mirror_err <= 1e-7` vs baseline mirror error).
3. Equator cutoff parity outside `|lat| >= 20°` (`0.0` diff comparing `SC+M2+I+DH` vs `M2+I+DH` with `eq_opt=None`).
4. Solstice parity on days 20 and 50 (`0.0` diff comparing `SC+M2+I+DH` vs `SC+DH` with `mon_opt=None`).
5. `H` latitude-row-mean conservation (`max|mean(dp_H, axis=1)| < 1e-12`), plus reporting the largest open-ocean wind change (`Trades sea 10–25` and all `sea`) caused by `H`.

### Evaluation (31 checks), verdicts, and ranking

- **14 inherited checks** at exact `1O`/`1T-4`/`1T-5` caps (`Arabian Sea DJF sfc ≤ 20.34°`, `N. Atlantic DJF sfc ≤ 18.06°`, all 3 dev worlds, false jet `≤ 5.0 m/s`).
- **22 original `1T-6` checks** (14 inherited counted as 1 group + Eq sea, Eq Pacific, BoB MAM/SON, India MAM, World, Arabian MAM/JJA/SON).
- **8 `1T-6b` safeguards** (`Eq Indian JJA/SON/DJF`, `Maritime Continent SON/DJF`, `East Asia land SON`, `Arabian Sea DJF speed`, `Bay of Bengal DJF speed`).
- **1 new `1T-6c` reversed-wind safeguard (`reversed_guard`):** in every region and season with `≥ 30` scored (`moving`) cells, the share `> 90°` wrong may rise no more than `5` percentage points above `Final`.

**Mechanism verdicts**

- **`S` supported** if `SC+M2+I` passes all 14 inherited checks (specifically clearing the `20.34°` Arabian winter cap), both DJF speed safeguards, and `Eq Indian` / `East Asia` safeguards while holding `Eq Pacific ≥ 65%` and `Eq sea ≥ 60%`.
- **`D` supported** if `SC+M2+I+D` moves July Arabian Sea and Bay of Bengal speeds closer to ERA5 with `0` seams on all 4 worlds and no new inherited or safeguard failures.
- **`H` supported** if `SC+M2+I+H` moves Arabian Sea DJF/JJA east–west slopes toward ERA5 with no new inherited or safeguard failures.

**Ranking.** Rank non-baseline arms by `(inherited_14, total_31, extra_and_rev_9, original_22, Arabian_MAM_JJA_SON_sum, World_all)`, preserving listed order on ties.

Run once with `python3 -B -m tools.atmosphere.run_1t6d` into `.local/atmosphere/1t6d/` (preserving `planning.txt`). No post-hoc tuning and no auto-freeze.
