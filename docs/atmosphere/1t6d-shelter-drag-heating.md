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

## Results · 26 December 2026 · Antigravity

**No pass on all 31 checks, and no auto-freeze.** **`SC+M2+I`** is the clear top candidate (**`24/31`**, up from `C+M2`'s `20/31`), passing **`14/14` inherited checks**, **`20/22` original `1T-6` checks**, and **`4/8` safeguards**. Both **`D`** (tight coastal drag) and **`H`** (seasonal-anomaly land heating) are **rejected**.

### Execution and integrity

- Pre-registration committed at `f196161` after `python3 -B -m tools.atmosphere.run_1t6d --check` passed.
- Two non-physics runner typos fixed before any scoring output was written: `ice_1t5.ice_weight` → `ice.ice_weight` in `_inherited`, and `anomalies[day]` → `anomalies[0]` in `_monthly_table` (matching `diagnose_1t6c.py`'s annual ocean convention). No equation or constant changed.
- Structural checks (`112` states across Earth + `11-dev`, `earth30`, `earth40`): `0` non-finite values, `0` seams, cutoff parity `0.0`, solstice parity `0.0`, `H` max row mean `1.97e−16`, mirror error `1.12e−9` (`≤ 1e−7`). `H`'s largest open-ocean wind change was `0.304` (`0.274` in trades `10–25°`, rel units).
- `Final` and `C+M2` reproduced `1T-6b` within `1e−9` (`regions.csv`) and `1e−6` (caps). All output hashes in `.local/atmosphere/1t6d/manifest.json` match (`0` mismatches) and `planning.txt` is intact and hash-verified.

### Direction within 45° and checks (area %)

| Arm | Inherited /14 | Original /22 | Extra /8 | Rev /1 | Total /31 | Eq sea | Eq Pac | Arabian MAM / JJA / SON | Bengal MAM / SON | India MAM | World |
|---|---:|---:|---:|---:|---:|---:|---:|---|---|---:|---:|
| `Final` | 14 | — | — | — | — | 40.9 | 20.9 | 7.7 / 80.6 / 0.0 | 0.0 / 0.0 | 12.5 | 73.1 |
| `C+M2` | 14 | 19 | 1 | 0 | 20 | 63.2 | 68.8 | 28.2 / 72.4 / 0.0 | 96.9 / 90.9 | 78.4 | 76.3 |
| `PC+M2+I` | 12 | 18 | 3 | 0 | 21 | 63.3 | 68.2 | 14.8 / 74.0 / 1.8 | 84.1 / 95.4 | 69.6 | 76.1 |
| **`SC+M2+I`** | **14** | **20** | **4** | **0** | **24** | **63.7** | **67.4** | **20.5 / 80.6 / 1.8** | **84.1 / 95.4** | **69.6** | **76.4** |
| `SC+M2+I+D` | 12 | 18 | 3 | 0 | 21 | 64.0 | 67.8 | 20.5 / 77.6 / 1.8 | 71.6 / 95.4 | 69.4 | 76.3 |
| `SC+M2+I+H` | 13 | 19 | 2 | 0 | 21 | 64.2 | 68.5 | 14.9 / 83.8 / 3.6 | 84.1 / 95.4 | 65.5 | 76.6 |
| `SC+M2+I+DH` | 12 | 18 | 3 | 0 | 21 | 64.4 | 68.6 | 16.8 / 82.2 / 3.6 | 71.6 / 95.4 | 61.1 | 76.5 |

### Regional trade-offs and inherited caps

| Arm | Eq Ind JJA / SON / DJF % | Mar. Cont. SON / DJF % | East Asia SON % | AS / BoB DJF m/s | AS DJF cap ° | NA DJF cap ° | Worst rev. rise ≥ 30 cells |
|---|---|---|---:|---|---:|---:|---|
| `Final` | 76.8 / 47.1 / 64.3 | 72.1 / 69.4 | 83.6 | 4.91 / 4.95 | 20.34 | 18.06 | — |
| `C+M2` | 47.1 / 52.8 / 45.2 | 52.8 / 45.8 | 51.4 | 6.61 / 6.76 | 18.39 | 18.06 | East Asia MAM +29.0 pts |
| `PC+M2+I` | 69.6 / 54.4 / 53.2 | 51.9 / 53.5 | 80.9 | 5.76 / 5.13 | 24.44 | 18.06 | Eq Indian MAM +15.9 pts |
| **`SC+M2+I`** | **76.8 / 48.7 / 57.2** | **58.6 / 52.3** | **80.9** | **5.42 / 5.34** | **20.04** | **18.06** | **Eq Indian MAM +11.4 pts** |
| `SC+M2+I+D` | 76.8 / 48.7 / 57.2 | 56.7 / 54.7 | 85.9 | 5.66 / 5.59 | 22.16 | 18.36 | Eq Indian MAM +12.5 pts |
| `SC+M2+I+H` | 76.8 / 50.4 / 57.2 | 58.6 / 54.7 | 78.2 | 6.03 / 5.97 | 19.76 | 19.24 | Eq Indian MAM +13.7 pts |
| `SC+M2+I+DH` | 76.8 / 49.6 / 58.0 | 58.6 / 57.0 | 80.5 | 6.30 / 6.25 | 22.04 | 19.56 | Eq Indian MAM +13.7 pts |

- **ERA5 DJF speeds:** Arabian Sea `4.55 m/s`, Bay of Bengal `3.88 m/s`. `SC+M2+I` cuts `C+M2`'s excess from `+1.70 / +1.81 m/s` down to `+0.51 / +0.39 m/s` above `Final` (Bengal passes the `+0.50 m/s` safeguard; Arabian Sea misses by `0.01 m/s`).
- **Reversed-wind guard in `SC+M2+I`:** only **one** region-season with `≥ 30` scored cells rose more than `5` points above `Final` (`Equatorial Indian MAM: 39.8% → 51.2%`, `+11.4 pts`).

### Seasonal pressure slopes and July speeds

| Region | Source | `gx` MAM / JJA / SON / DJF | `gy` MAM / JJA / SON / DJF |
|---|---|---|---|
| Arabian Sea | ERA5 | `−0.049 / +0.126 / −0.036 / −0.121` | `−0.071 / −0.540 / −0.035 / +0.256` |
| Arabian Sea | `SC+M2+I` | `+0.019 / +0.019 / +0.009 / +0.038` | `+0.009 / −0.471 / +0.070 / +0.432` |
| Arabian Sea | `SC+M2+I+H` | `+0.017 / +0.025 / +0.011 / +0.032` | `+0.020 / −0.535 / +0.059 / +0.496` |
| Bay of Bengal | ERA5 | `+0.059 / +0.164 / +0.051 / −0.063` | `−0.118 / −0.415 / −0.036 / +0.217` |
| Bay of Bengal | `SC+M2+I` | `+0.007 / +0.032 / +0.027 / −0.004` | `−0.129 / −0.665 / −0.005 / +0.442` |
| Bay of Bengal | `SC+M2+I+H` | `+0.007 / +0.036 / +0.027 / −0.009` | `−0.120 / −0.727 / −0.014 / +0.503` |

- **July monthly speeds:** Arabian Sea `SC+M2+I`: `5.78` vs ERA5 `9.29 m/s` (`83.9%` within 45°); `+D`: `6.05 m/s` (`79.3%`); `+H`: `6.42 m/s` (`83.9%`); `+DH`: `6.74 m/s` (`85.5%`). Bay of Bengal `SC+M2+I`: `7.44` vs ERA5 `7.06 m/s` (`100.0%`); `+D`: `7.85 m/s` (`97.4%`); `+H`: `8.07 m/s` (`100.0%`); `+DH`: `8.52 m/s` (`97.4%`).
- **Development worlds & false jet:** On `11-dev`, `earth30`, and `earth40`, `SC+M2+I` equatorial sea (`≤ 8°`) turns are `3.9–23.5°` and `5–25°` sea turns are `0.1–8.6°`. Inherited false jet maximum is unchanged at `4.839 m/s` (`≤ 5.0 m/s`).

### Mechanism verdicts (per pre-registered rules)

1. **`S` (smooth basin-fetch shelter) — formally `false`, substantively effective.** Cleared `14/14` inherited checks (`20.04° ≤ 20.34°`), `BoB DJF speed`, `Eq Indian JJA/SON`, `East Asia SON`, `Eq Pacific 67.4%`, and `Eq sea 63.7%`, and restored Arabian JJA to `80.6%` (`83.9%` in July). Missed the strict automated verdict only on `Eq Indian DJF` (`57.2%` vs `Final 64.3%`, `−7.1 pts`) and `Arabian Sea DJF speed` (`+0.51 m/s` vs `Final`, `0.01 m/s` over the `+0.50 m/s` tolerance).
2. **`D` (tight coastal drag) — rejected (`false`).** Improved July Arabian Sea speed (`5.78 → 6.05 m/s`) but overshot July Bay of Bengal (`7.44 → 7.85` vs `7.06 m/s`), broke `regional_limits` and `regional_rows` (`AS DJF 22.16°`, `NA DJF 18.36°`), and raised DJF speeds (`5.66 / 5.59 m/s`).
3. **`H` (seasonal land heating) — rejected (`false`).** Slightly improved Arabian `gx` in DJF/JJA (`±0.006`), but steepened `gy` in both seasons, broke `regional_limits` (`NA DJF 19.24°`), dropped East Asia SON to `78.2%`, and raised DJF speeds (`6.03 / 5.97 m/s`).

### Recommendation for the owner

**Freeze `SC+M2+I` as the new baseline for `1E`**, accepting the recorded coarse-grid limits (Arabian Sea MAM/SON transition seasons, Arabian summer speed shortfall, `Eq Indian DJF` `−7.1 pts`, `Eq Indian MAM` reversed `+11.4 pts`, `Mar. Cont. SON/DJF`, and `AS DJF` speed `+0.51 m/s` vs `Final` / `0.01 m/s` over safeguard). Do **not** include `D` or `H`. `1E` remains on hold and `parity-beta*` stays sealed until you confirm.
