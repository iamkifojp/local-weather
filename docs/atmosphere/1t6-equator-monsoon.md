# 1T-6 · Equator and monsoon timing

26 December 2026 · Claude Code. The owner put 1E on hold after a whole-planet ranking found two large errors in the frozen candidate. The owner approved the fix on 26 December 2026. Antigravity implements it and Codex may review it. **No model change has been made yet.**

## Findings

Share of area with surface wind within 45° of ERA5. Spring is March–May and autumn is September–November.

| | Bay of Bengal, spring / summer / autumn / winter | Arabian Sea, same order | Equatorial sea, 8°S–8°N |
|---|---|---|---:|
| 1A original | 0 / 0 / 0 / 83% | 14 / 0 / 0 / 97% | 32% |
| 1M `M5_heat` | 6 / 5 / 0 / 83% | 32 / 11 / 0 / 95% | 32% |
| 1P `P3_belts` | 0 / 10 / 0 / 85% | 8 / 13 / 0 / 94% | 39% |
| 1R-5b `U2_broad` | 0 / 100 / 0 / 85% | 8 / 82 / 0 / 94% | 40% |
| Final candidate | 0 / 100 / 0 / 85% | 8 / 81 / 0 / 94% | 41% |
| Observed pressure, same wind equation | 82 / 93 / 86 / 90% | 87 / 95 / 75 / 97% | 66% |

All rows use the daily-free `1b_seasonal` inputs adopted in 1P. 1M was judged on the earlier inputs. The `M5_heat` row reproduces the frozen 1M winds.

1. **Spring and autumn were never fixed over these seas.** Both have been mostly wrong since 1A. 1M required summer direction and a summer-to-winter turn. Its other checks only stopped regions that agreed in 1C from getting worse, so a region wrong from the start raised no flag.
2. **Rebuilding from 1A in 1P lost some of 1M's gains.** The final model does not descend from `M5_heat`. India's land in spring fell from 56% to 13% and the Arabian Sea in spring from 32% to 8%. The 1M summer turn was also fragile. It covered 40% of the Arabian Sea and 32% of the Bay of Bengal by area on 1M's own inputs, and 11% and 5% after the inputs were corrected. 1R-5b is what fixed summer.
3. **Monsoon timing is a pressure fault.** Observed pressure in the unchanged wind equation gives 75–87% in spring and autumn. The [1R-5b trough](../../tools/atmosphere/regional_1r5b.py) scales with the square of the summer phase and is zero for the other half of the year. The Bay of Bengal therefore turns southwesterly in June and back by October. In ERA5 it turns by April and is still weakly southwesterly in October. The winter northeasterlies also stay too strong in March, April and October.
4. **The equator has at least two faults, probably three.**
   - **Pressure.** Observed pressure raises direction from 41% to 66%, so the seasonal pressure pattern pushes too hard across the equator.
   - **Friction.** Removing the extra equatorial drag, recalibrated in 1P, raises that to 76% overall and 80% in the Pacific.
   - **A missing westward push.** Even then the Pacific wind in spring is 1.1 m/s against 4.1. About 2 m/s remains unexplained within 10° of the equator. The likely cause is trade winds carrying their momentum toward the equator, which the equation omits. This is a hypothesis.

These faults partly cancel. The current cross-equator flow has about the right strength only because strong pressure meets strong friction, so correcting one alone could look worse.

**Probe.** Sharing the final wind between neighbouring latitudes near the equator, at widths of 4, 6, 8 and 10°, gives 51, 56, 60 and 62% over the equatorial sea. December–February stays at 39–41%. These were seen before any registration and none is a candidate.

**Not diagnosed.** Causes at 850 and 250 hPa, where equatorial winds are also poor (31% and 27%), and the smaller weak regions such as the Mediterranean and Central Asia.

## Proposed fix, to register before scoring

General rules only, with no region names or Earth coordinates.

- **Equator.** Treat pressure, friction and momentum carry-over as one coupled correction. Report each part alone for information and judge the combination.
- **Monsoon season.** Follow the land heating so the trough builds in spring and fades through autumn.

Keep summer and winter South Asia, the trades, the ice sheets and all 14 inherited checks. Add spring, autumn and equatorial marks. Rank the whole planet by region and season before any freeze, so a region that is wrong from the start is reported. With observed pressure this wind equation reaches 66–76% near the equator, so about 60–75% is a realistic aim there.

## Protocol for Antigravity

1. **Register.** Put the equations and every constant in a new `equator_1t6.py` and add them here. Commit before scoring. Register at most three equator strengths, three monsoon season shapes and one rule for combining them. Leave earlier model files unchanged.
2. **Baseline.** Use the [frozen configuration](../../IMPLEMENTATION_PLAN.md#final-1e-freeze). State where each correction enters, because surface wind also drives the O3 ocean currents, e5 and the ice rule.
3. **Check structure without scores.** Winds are finite, seams are clean, and the equator correction fades out by 20° latitude. Hemispheres mirror each other when geography and season are swapped.
4. **Score once.** Score the equator correction, the monsoon season and the combination. No changes afterwards. The probe widths above were already seen, so disclose any that are reused.

**Marks for the combination.** Surface wind on `1b_seasonal`, share of area within 45° of ERA5, using the regions in `diagnose_1t6.py` and the scoring in `run_1t5.py`.

| Region | Now | Required |
|---|---|---:|
| Equatorial sea, all seasons | 41% | ≥ 60% |
| Equatorial sea, each season | 34 / 55 / 38 / 36% | none lower, and December–February ≥ 45% |
| Equatorial Pacific, all seasons | 21% | ≥ 50% |
| Bay of Bengal, spring and autumn | 0 / 0% | ≥ 50% each |
| Arabian Sea, spring and autumn | 8 / 0% | ≥ 50% each |
| India land, spring | 13% | ≥ 50% |
| Both seas, summer and winter | 81–100% | no more than 5 points lower |
| Trades sea, 10–25° | 89% | ≥ 86% |
| Antarctica and the Greenland region | 87 / 63% | no more than 2 points lower |
| World | 73% | no lower |

- All 14 inherited checks pass at the current caps. The false jet has 0.16 m/s of room and one development-world belt has 0.86°.
- Equatorial sea at 850 and 250 hPa falls no more than 2 points from 31% and 27%. Report any gain.
- Report mean speed beside each direction score, month-by-month wind over both seas, and a ranking of the whole planet by region and season. Run the three development worlds and show where monsoons and equatorial winds change.

**Exit.** Record passes and misses, commit, and stop for the owner. If no combination passes, report the closest one and do not search further. Do not freeze anything. Keep 1E blocked and `parity-beta*` sealed. No downloads, runtime changes or game launches.

## Reproduce

`python3 -m tools.atmosphere.diagnose_1t6` from the repository root, with the [1P](1p-core-physics.md) inputs and [1T](1t-terrain.md) results. Output is saved in `.local/atmosphere/1t6/diagnosis.txt`. [ERA5 credits](1c-earth-comparison.md#credits).

---

## Pre-registration · 26 December 2026 · Antigravity

### Review of `git diff 49316a7..7189d95`

Checked `diagnose_1t6.py` and the diagnosis document against the frozen baseline (`P3_belts + U2_broad + O3_soft + p3d_1000_2500_e5 + seasonal_with_mountain`).

1. **Diagnosis verification.** The force balance in `solve_damped_wind`, removal of `R_EQ_SFC * exp(-(lat/10)^2)` in quadrature, and `M5_heat` reproduction on `1b_seasonal` are all correct. No blocking defect.
2. **Baseline decomposition (read-only, zero candidate scoring).**
   - **Equator pressure:** `100%` of the excess cross-equatorial meridional pressure gradient in `8°S–8°N` comes from `P3`'s shifted planetary belt `p_belt` (`gy_belt = +0.285` vs `obs +0.028` in DJF, `−0.281` vs `−0.112` in JJA, `+0.095` vs `−0.010` in MAM). `p_therm`, `U2`, and `O3` contribute negligibly at the equator.
   - **Monsoon timing:** `U2_broad` vanishes in MAM and SON for two compounding reasons: (a) `summer = max(sign * phi_nh_land, 0)^2` is `0.000` on day 5 (`phi_nh_land = −0.156`) and `0.024` on day 35 (`+0.156`); (b) `footprints()` gates on `base.t_sl_c - annual > 0`, which is negative over India in MAM (`−1.31°C`), zeroing `land` and `plateau` even if `summer` were nonzero.
   - **Inherited margins constraining pipeline placement:** `North Atlantic DJF sfc` (`18.058°` vs `18.06°`, `+0.002°`), `Arabian Sea DJF sfc` (`20.336°` vs `20.34°`, `+0.004°`), `India lower DJF` (`13.076°` vs `13.09°`, `+0.016°`), `North Pacific JJA sfc` (`21.10°` vs `21.14°`, `+0.041°`), `India upper JJA speed` (`1.465` vs `1.50`), `false_jet` (`4.839` vs `5.00 m/s`), and `11-dev d=20 away_lower_delta` (`9.137°` vs `10.0°`).

### Pipeline entry points

All earlier model files (`model.py`, `planetary_1p.py`, `regional_1r5b.py`, `ocean_1o.py`, `mountain_1t4.py`, `ice_1t5.py`) stay untouched. No Earth coordinates, region names, or reused 2D probe widths enter `equator_1t6.py`.

1. Frozen `P3_belts → U2_broad → O3_soft` stays unchanged so all 1O SST benchmarks and midlatitude ocean temperatures remain intact.
2. **Monsoon season timing** enters right after `O3_soft` and before `e5`/`ice_1t5`, replacing `U2_broad`'s `(p_sfc, p_low, p_upp)` delta with the extended monsoon-season delta and re-solving `(surface, lower, upper)` winds.
3. **Equatorial pressure flattening** enters right after monsoon timing and before `e5`/`ice_1t5`, adding `ΔP_eq` to `p_sfc_rel_hpa` only (leaving `p_low_rel_hpa` and `p_upp_rel_hpa` unchanged so 850/250 hPa equatorial baselines, `India lower DJF`, `false_jet`, and `away_lower_delta` stay intact).
4. **`e5` + `ice_1t5`** (`ice_1t5.apply(..., OPTIONS[3])`) runs next.
5. **Equatorial drag relief + 2-pass zonal momentum carry-over** enters on the `surface` wind strictly inside `|lat| < 20°`, using `e5`'s effective high-ground pressure gradient and elevation-drag relief (where `land_frac > 0`) together with 1T-6's equatorial drag relief, and adding `ice_1t5`'s katabatic drainage where `ice > 0`. For `|lat| ≥ 20°`, surface wind is bit-for-bit identical to `ice_1t5` (with C¹ smooth transition to zero before `20°`).

### Registered equations and constants (`tools/atmosphere/equator_1t6.py`)

**Smooth C¹ equatorial bump:**

$$\text{bump}(\phi, L) = \begin{cases} \cos^2\!\left(\frac{\pi \phi}{2 L}\right) & |\phi| < L \\ 0 & |\phi| \ge L \end{cases}$$

#### 1. Coupled equator correction (`EQUATOR_OPTIONS`)

| Option | `c_shift` | `c_flat` | `l_p` | `c_r` | `l_r` | `lam0` | `l_m` | `l_adv` | `sigma_m` |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| `E1_light` | 0.55 | 0.25 | 16.0 | 0.50 | 12.0 | 0.16 | 14.0 | 5.0 | 7.5 |
| `E2_medium` | 0.75 | 0.35 | 16.0 | 0.70 | 12.0 | 0.28 | 14.0 | 5.0 | 7.5 |
| `E3_strong` | 0.90 | 0.45 | 16.0 | 0.85 | 12.0 | 0.42 | 14.0 | 5.0 | 7.5 |

Diagnostic single-part ablations of `E2_medium` (`EQUATOR_DIAGNOSTICS`, reported for information only, never selected):
- `E2_pressure_only`: `c_r = 0.0`, `lam0 = 0.0`
- `E2_drag_only`: `c_shift = 0.0`, `c_flat = 0.0`, `lam0 = 0.0`
- `E2_momentum_only`: `c_shift = 0.0`, `c_flat = 0.0`, `c_r = 0.0`

Equations:
- **Pressure flattening (`ΔP_eq`):**
  - `w_p = bump(lat, l_p)`
  - `beta_orig = clip(belt_lat_grid - belt_shift_deg * cos(lat), -90, 90)`
  - `shift_eff = belt_shift_deg * cos(lat) * (1 - c_shift * w_p)`
  - `beta_eff = clip(belt_lat_grid - shift_eff, -90, 90) * (1 - c_flat * w_p)`
  - `gate = 1 - ramp(|lat|, 16.0, 20.0)`
  - `dp_eq = gate * smooth_spherical(p_belt_flat - p_belt_orig, p_sfc_sigma_deg)`
  - `p_sfc_new = p_sfc_rel_hpa + dp_eq` (strictly unchanged for `|lat| ≥ 20°`).
- **Drag relief (`r_eff`):**
  - Reconstruct `e5` high-ground pressure gradient `(gx_hg, gy_hg)` and base drag `r_base_hg` identically to `mountain_1t4.apply_high_ground(..., ice_1t5.E5)`.
  - `t_old = R_EQ_SFC * exp(-(lat / eq_damping_width_deg)^2)`
  - `t_new = t_old * (1 - c_r * bump(lat, l_r))`
  - `r_eff = sqrt(r_base_hg^2 + t_new^2)`
  - `(u0, v0) = solve_damped_wind(gx_hg, gy_hg, lat, r_eff, cfg)`
- **Zonal momentum carry-over (2-pass Picard solve, `V_REF = 0.40`, `N_PASSES = 2`):**
  - `lat_up = clip(lat - l_adv * tanh(v0 / V_REF), -88.75, 88.75)`
  - `w_k = cos(lat_k) * exp(-0.5 * ((lat_k - lat_up) / sigma_m)^2)` normalized over `k`, giving `u_carry = sum_k w_k * u_k / sum_k w_k`
  - `lam = lam0 * bump(lat, l_m)`
  - `f = sin(lat)`, `r_u = r_eff + lam`, `r_v = r_eff`, `det = r_u * r_v + f^2`
  - Each pass: `rx = -wind_scale * gx_hg + lam * u_carry`, `ry = -wind_scale * gy_hg`, `u = (r_v * rx + f * ry) / det`, `v = (-f * rx + r_u * ry) / det`.
  - Where `ice > 0` inside `|lat| < 20°`, add `ice_1t5`'s katabatic drainage vector at `state.r_sfc_eff`.
  - Outside `|lat| < 20°`, keep `ice_state.surface` bit-for-bit unchanged.

#### 2. Monsoon season timing (`MONSOON_OPTIONS`)

| Option | `power` | `contrast_gamma` |
|---|---:|---:|
| `M1_solar` | 1.00 | 0.00 |
| `M2_contrast` | 1.00 | 0.25 |
| `M3_broad` | 0.75 | 0.20 |

Equations:
- **Static summer heating footprints (`summer_footprints(grid, sign)`):**
  - `phi_peak_land = phi_nh(20.0, cfg.land_lag_days, cfg)` (`0.9877`)
  - `phi_peak_ocean = phi_nh(20.0, cfg.ocean_lag_days, cfg)` (`0.7431`)
  - `h_lat = tanh(lat / cfg.equatorial_blend_width_deg)`
  - `dt_peak = land_frac * 0.5 * (t_sl_land_summer - t_sl_land_winter) * h_lat * (sign * phi_peak_land) + (1 - land_frac) * 0.5 * (t_sl_water_summer - t_sl_water_winter) * h_lat * (sign * phi_peak_ocean)`
  - `heated = land_frac * ramp(dt_peak, 0, 5)`, `high = heated * ramp(land_elev_m, 500, 3000)`
  - Exact `regional_1r5b.footprints` broad smoothing and banding: `smooth(heated, 9)` band `(23, 7)` ramp `(0.04, 0.55)`, `smooth(high, 20)` band `(31, 8)` ramp `(0.045, 0.155)`.
  - On single-date `observed_temperature` grids (`t_sl_land_winter == t_sl_land_summer`), supply `ref_grid` (the seasonal grid) for the static summer footprints.
- **Seasonal phase curve:**
  - `u2_peak = phi_nh(20.0, cfg.land_lag_days, cfg)^2`
  - `phi0 = sign * phi_nh(day, 0.0, cfg)`, `phi_l = sign * phi_nh(day, cfg.land_lag_days, cfg)`, `phi_o = sign * phi_nh(day, cfg.ocean_lag_days, cfg)`
  - `s_raw = clip(0.5 * (1.0 + phi0 + contrast_gamma * (phi_l - phi_o)), 0.0, 1.0)`
  - `weight = u2_peak * (s_raw ** power)`
  - Exactly `0.0` at hemisphere winter (`day 50` NH / `day 20` SH) and exactly `u2_peak` at hemisphere summer (`day 20` NH / `day 50` SH).
  - Where `|weight - max(sign * phi_l, 0)^2| < 1e-12` (solstice dates), keep that hemisphere's contribution bit-for-bit equal to `U2_broad`.

### Combination and selection rule

1. Score `E1_light`, `E2_medium`, `E3_strong` standalone (plus the 3 `E2` diagnostic ablations). Choose `E*` with highest mean `(Equatorial sea all within45, Equatorial Pacific all within45)` among those passing all equator-side guards (14 inherited checks, Eq sea all ≥ 60%, no Eq season lower than baseline, Eq DJF ≥ 45%, Eq Pacific ≥ 50%, Trades ≥ 86%, Antarctica/Greenland within 2 pts, 850/250 hPa within 2 pts, World ≥ baseline); if none passes all, choose fewest missed guards then highest mean equatorial `within45`.
2. Score `M1_solar`, `M2_contrast`, `M3_broad` standalone. Choose `M*` with highest mean of the 5 spring/autumn marks (`Bay of Bengal MAM/SON`, `Arabian Sea MAM/SON`, `India land MAM`) among those passing all monsoon-side guards (14 inherited checks, all 5 spring/autumn marks ≥ 50%, both seas JJA/DJF within 5 pts, 850/250 hPa within 2 pts, Trades ≥ 86%, Antarctica/Greenland within 2 pts, World ≥ baseline); if none passes all, choose fewest missed guards then highest mean spring/autumn `within45`.
3. Compose **`E* + M*`** with `apply(..., eq_opt=E*, mon_opt=M*)` and evaluate against every mark above. Report passes and misses without further searching.

### Structural checks (`--check`, no ERA5 scoring)

- Finite values and zero seams on Earth (`1b_seasonal`) and all three dev worlds (`11-dev`, `earth30`, `earth40`) for `E1–E3`, `M1–M3`, and `E2+M2`.
- Exact `0.0` change for `|lat| ≥ 20°` (`p_sfc_rel_hpa`, `surface.u`, `surface.v`) vs `ice_1t5` across `E1–E3`.
- Exact solstice parity (`day 20`, `day 50`) for `M1–M3` vs `ice_1t5`.
- Exact agreement with `solve_damped_wind` when `lam0 = 0` (`E2_drag_only`).
- Hemisphere mirror symmetry (`lat -> -lat`, `day -> (day + 30) % 60`): `max|p_flip - p[::-1]| < 1e-11`, `max|u_flip - u[::-1]| < 1e-11`, `max|v_flip + v[::-1]| < 1e-11`.

```bash
python3 -B -m tools.atmosphere.run_1t6 --check
python3 -B -m tools.atmosphere.run_1t6
```

---

## Results · 26 December 2026 · Antigravity

Pre-registered at `e2c8ff8` and scored once via `python3 -B -m tools.atmosphere.run_1t6` into `.local/atmosphere/1t6/`. No parameters or model code were modified after scoring. All `7/7` code hashes and `8/8` output hashes match `manifest.json`.

**Structural checks (`--check`):** `max_lam0_diff = 0.000e+00`, `max_outside_diff = 0.000e+00` (`|lat| ≥ 20°`), `max_solstice_diff = 0.000e+00` (days 20 & 50), `max_base_mirror_err = 3.603e-08`, `max_mirror_err = 1.673e-09` (delta hemisphere symmetry), `0` non-finite values, `0` seam flags on Earth and all three development worlds.

### Selection and headline outcome

Pre-registered selection picked **`E3_strong + M2_contrast`**. It **missed 3 of 22 checks** (all in the Arabian Sea: `MAM 32.0%`, `SON 0.0%`, `JJA 69.1%` vs `75.6%` floor), so **no freeze is recommended** and 1E stays on hold. On the rest of the planet it produced major gains:

| Region / Metric | Final | `E3_strong` | `M2_contrast` | `E3_strong+M2_contrast` | Target | Status |
|---|---:|---:|---:|---:|---:|---|
| Equatorial sea 8°S–8°N, all (spd m/s) | 40.9% (3.49/4.08) | 62.0% | 41.7% | **62.0%** (3.47/4.08) | ≥ 60% | **PASS** |
| Equatorial sea, MAM / JJA / SON / DJF | 34 / 55 / 38 / 36% | 70 / 70 / 54 / 53% | 34 / 55 / 41 / 36% | **71 / 70 / 54 / 53%** | none lower, DJF ≥ 45% | **PASS** |
| Equatorial Pacific, all (spd m/s) | 20.9% (3.69/4.94) | 67.3% | 22.0% | **68.7%** (3.99/4.94) | ≥ 50% | **PASS** |
| Bay of Bengal, MAM / SON (spd m/s) | 0.0 / 0.0% (3.55/3.64) | 0.0 / 0.0% | 84.4 / 95.3% | **93.7 / 54.3%** (0.90/0.89) | ≥ 50% each | **PASS** |
| Arabian Sea, MAM / SON (spd m/s) | 7.7 / 0.0% (3.69/3.26) | 7.7 / 0.0% | 21.8 / 2.2% | **32.0 / 0.0%** (1.31/1.41) | ≥ 50% each | **MISS** |
| India land, MAM (spd m/s) | 12.5% (0.95/1.43) | 12.5% | 74.0% | **78.4%** (0.75/1.43) | ≥ 50% | **PASS** |
| Bay of Bengal, JJA / DJF | 100.0 / 85.3% | 97.4 / 87.9% | 100.0 / 85.3% | **97.4 / 87.9%** | within −5 pp | **PASS** |
| Arabian Sea, JJA / DJF | 80.6 / 93.7% | 69.1 / 93.7% | 80.6 / 93.7% | **69.1 / 93.7%** | within −5 pp | **MISS** (JJA −11.6 pp) |
| Trades sea 10–25°, all | 89.5% | 89.4% | 90.8% | **90.7%** | ≥ 86% | **PASS** |
| Antarctica / Greenland region | 87.4 / 63.0% | 87.4 / 63.0% | 87.4 / 63.0% | **87.4 / 63.0%** | within −2 pp | **PASS** |
| World, all (spd m/s) | 73.1% (3.00/3.41) | 75.5% | 73.9% | **76.5%** (3.05/3.41) | ≥ 73.1% | **PASS** |
| Equatorial sea 850 / 250 hPa | 30.6 / 27.2% | 30.6 / 27.2% | 31.8 / 26.7% | **31.8 / 26.7%** | within −2 pp | **PASS** |
| 14 inherited checks (exact caps) | PASS | PASS | PASS | **PASS** | PASS | **PASS** |

- **Inherited check headroom on `E3_strong+M2_contrast`:** `Arabian Sea DJF sfc` improved from `20.34°` to `16.57°` (`+3.77°` headroom), `North Atlantic DJF sfc` stayed `18.06°` (`+0.002°`), `max_jet_ms` stayed `4.839 m/s`.
- **Single candidate failure in inherited checks:** `M3_broad` failed `regional_limits` (and `eq_sea_MAM_not_lower`).

### All candidates and `E2_medium` single-part ablations

| Candidate | Eq sea (M/J/S/D) | Eq Pac | BoB (M/J/S/D) | AS (M/J/S/D) | Ind M | Trades | World | Inh |
|---|---:|---:|---:|---:|---:|---:|---:|---|
| `Final` | 41% (34/55/38/36) | 21% | 0/100/0/85 | 8/81/0/94 | 13% | 89% | 73% | OK |
| `E1_light` | 55% (60/67/49/46) | 51% | 0/97/0/85 | 8/72/0/94 | 13% | 89% | 75% | OK |
| `E2_medium` | 60% (67/69/53/50) | 62% | 0/97/0/88 | 8/71/0/94 | 13% | 89% | 75% | OK |
| `E3_strong` | 62% (70/70/54/53) | 67% | 0/97/0/88 | 8/69/0/94 | 13% | 89% | 76% | OK |
| `E2_pressure_only` | 38% (36/46/34/36) | 20% | 0/100/0/85 | 8/79/0/94 | 13% | 89% | 73% | — |
| `E2_drag_only` | 43% (36/56/39/39) | 23% | 0/100/0/85 | 8/82/0/94 | 13% | 89% | 73% | — |
| `E2_momentum_only` | 54% (57/67/51/40) | 44% | 0/97/0/85 | 8/74/0/94 | 13% | 89% | 75% | — |
| `M1_solar` | 42% (34/55/42/36) | 22% | 84/100/95/85 | 17/81/7/94 | 74% | 91% | 74% | OK |
| `M2_contrast` | 42% (34/55/41/36) | 22% | 84/100/95/85 | 22/81/2/94 | 74% | 91% | 74% | OK |
| `M3_broad` | 42% (33/55/42/36) | 23% | 91/100/95/85 | 26/81/9/94 | 65% | 91% | 74% | FAIL |
| **`E3_strong+M2_contrast`** | **62% (71/70/54/53)** | **69%** | **94/97/54/88** | **32/69/0/94** | **78%** | **91%** | **76%** | **OK** |

The ablation confirms Claude Code's hypothesis: zonal momentum carry-over accounts for most of the equatorial gain (`41% → 54%` alone, `44%` Pacific), while pressure flattening alone regresses (`41% → 38%`) and drag relief alone adds only `+2 pp`. Coupled together (`E2_medium`) they reach `60% / 62%` (and `E3_strong` reaches `62% / 67%`), beating the sum of parts.

### Why the Arabian Sea still misses

- **Spring and autumn (MAM/SON):** In ERA5 the Arabian Sea transition wind is very weak and northwesterly (`0.94@312` in Apr, `1.07@303` in Oct), whereas the Bay of Bengal is already southwesterly (`1.57@211` in Apr, `1.27@212` in Oct). `M2_contrast` successfully weakens the winter northeasterly (`3.54@054 → 0.74@073` in Apr, `3.21@055 → 0.93@090` in Oct), raising Bay of Bengal from `0% / 0%` to `94% / 54%`, and lifting Arabian Sea spring from `8%` to `32%` (`May 5% → 48%`, `Sep 21% → 55%`). Because it still points from the east or east-northeast rather than northwest, it stays outside 45° of ERA5 in April and October.
- **Summer (JJA −11.6 pp):** `E3_strong`'s westward momentum carry-over pulls the southern Arabian Sea's cross-equatorial flow slightly more southerly (`223° → 216°` vs ERA5 `234°`), dropping Arabian Sea JJA from `80.6%` to `69.1%`.
- **Equatorial Indian Ocean side effect:** Adding uniform westward momentum carry-over fixes the Pacific (`21% → 69%`) and Atlantic (`51% → 80%+` in MAM/DJF), but reverses the Equatorial Indian Ocean westerlies (`JJA 76.8% → 43.9%`, `DJF 64.3% → 42.1%`, `SON 47.1% → 32.5%`). Real Equatorial Indian winds are westerly in JJA/SON (weakly easterly only in MAM), driven by the Walker cell / Asian monsoon rather than Pacific-style trades.

### Month-by-month Arabian Sea & Bay of Bengal (`annual O3 SST`, 5 days/month)

| Mo (day) | AS ERA5 | AS Final (`%`) | AS `E3+M2` (`%`) | BoB ERA5 | BoB Final (`%`) | BoB `E3+M2` (`%`) |
|---:|---|---|---|---:|---|---|
| 1 (50) | 4.75@038 | 4.79@049 (97%) | 6.49@047 (97%) | 4.11@045 | 4.86@042 (83%) | 6.67@042 (85%) |
| 2 (55) | 3.80@037 | 4.49@049 (80%) | 5.81@047 (84%) | 2.89@046 | 4.49@041 (77%) | 5.69@041 (77%) |
| 3 (00) | 2.24@030 | 4.14@051 (60%) | 3.64@048 (74%) | 0.86@057 | 4.09@042 (54%) | 2.82@040 (52%) |
| 4 (05) | 0.94@312 | 3.54@054 (26%) | 0.74@073 (43%) | 1.57@211 | 3.47@044 (0%) | 0.86@222 (74%) |
| 5 (10) | 3.95@246 | 1.92@060 (5%) | 2.45@210 (48%) | 4.62@222 | 1.42@052 (0%) | 4.35@219 (97%) |
| 6 (15) | 7.83@237 | 2.56@219 (74%) | 4.80@216 (69%) | 6.72@225 | 4.12@221 (100%) | 6.89@220 (97%) |
| 7 (20) | 8.85@234 | 5.14@223 (84%) | 5.19@216 (72%) | 7.01@227 | 7.18@223 (100%) | 7.19@218 (97%) |
| 8 (25) | 7.58@234 | 4.32@222 (74%) | 4.55@214 (63%) | 6.52@228 | 6.17@222 (100%) | 6.39@217 (97%) |
| 9 (30) | 4.76@242 | 0.74@198 (21%) | 2.62@208 (55%) | 4.81@227 | 1.58@210 (98%) | 4.07@213 (95%) |
| 10 (35) | 1.07@303 | 3.21@055 (0%) | 0.93@090 (13%) | 1.27@212 | 3.58@050 (0%) | 0.61@149 (57%) |
| 11 (40) | 3.15@038 | 4.53@052 (90%) | 3.96@053 (86%) | 2.32@060 | 4.75@046 (97%) | 3.69@049 (94%) |
| 12 (45) | 4.66@040 | 4.92@050 (98%) | 6.02@049 (98%) | 4.03@051 | 5.07@044 (90%) | 6.24@044 (93%) |

Note: `Arabian Sea` and `Bay of Bengal` DJF speeds rise from `4.9 m/s` to `6.6–6.8 m/s` (vs ERA5 `3.9–4.6 m/s`) in the combined run. **Review correction.** The E2 pressure-only run reaches 6.27/6.41 m/s, drag alone 5.07/5.10 and momentum alone 4.90/4.96. Pressure is the strongest isolated contributor at E2. The exact partition at E3 was not measured.

### Whole-planet ranking highlights (`.local/atmosphere/1t6/planet_ranking.csv`)

- **Top gains (`Final → E3+M2`):** Bay of Bengal MAM (`0 → 94%`, `+93.7 pp`), Amazon SON (`14 → 81%`, `+66.7 pp`), India land MAM (`13 → 78%`, `+65.9 pp`), Eq Pacific MAM (`20 → 77%`, `+56.6 pp`), Bay of Bengal SON (`0 → 54%`, `+54.3 pp`), Eq Atlantic MAM (`43 → 93%`, `+50.1 pp`), Eq Pacific JJA (`33 → 80%`, `+47.5 pp`), Amazon JJA (`0 → 47%`, `+46.6 pp`), Eq Atlantic DJF (`21 → 68%`, `+46.3 pp`), Eq Pacific SON (`16 → 61%`, `+45.1 pp`), Congo MAM (`25 → 70%`, `+45.0 pp`), Eq Pacific DJF (`15 → 57%`, `+41.9 pp`).
- **Biggest losses:** Eq Indian JJA (`77 → 44%`, `−32.9 pp`), East Asia land SON (`84 → 51%`, `−32.2 pp`), Maritime Continent DJF (`69 → 44%`, `−25.3 pp`), Eq Indian DJF (`64 → 42%`, `−22.3 pp`), Maritime Continent SON (`72 → 55%`, `−17.3 pp`), Eq Indian SON (`47 → 33%`, `−14.7 pp`), Japan SON (`56 → 45%`, `−11.8 pp`), Arabian Sea JJA (`81 → 69%`, `−11.6 pp`).
- **Lowest remaining overall:** Arabian Sea SON (`0%`), India land SON (`0%`), Mediterranean SON (`7%`), West Africa land SON (`9%`), Mediterranean DJF (`24%`), West Africa land MAM (`24%`), Eq Indian MAM (`25%`), Central Asia MAM (`27%`), East Asia land MAM (`28%`), Southern Africa MAM (`31%`), Arabian Sea MAM (`32%`).

### Development worlds (`11-dev`, `earth30`, `earth40`)

All three worlds have `0` non-finite values, `0` seams, and pass all inherited dev-belt and jet checks (`max_jet_ms = 4.839 m/s`). Equatorial sea (`8°S–8°N`) turns westward by `24–37°` across all seasons with zonal mean `u` strengthening from `−0.32..−0.97 m/s` to `−1.01..−2.50 m/s` and mean speed staying realistic (`2.57–4.38 m/s`). Tropical seas (`5–25°`) shift by only `1.3–7.8°`.

### Recommendation (no freeze)

Per the protocol, **do not freeze** and **do not search further**. `E3_strong+M2_contrast` is the sole composed candidate and misses 3 checks (all in the Arabian Sea: `MAM 32.0%`, `SON 0.0%`, `JJA 69.1%`), while raising Equatorial sea `41 → 62%`, Equatorial Pacific `21 → 69%`, Bay of Bengal MAM/SON `0/0 → 94/54%`, India land MAM `13 → 78%`, and World `73 → 76%` with all 14 inherited checks passing. Owner decision needed:
1. Accept `E3_strong+M2_contrast` with the recorded Arabian Sea misses and Equatorial Indian Ocean regression (plus DJF speed rise to `6.6–6.8 m/s`) as the new freeze for `1E`.
2. Authorize a follow-up (e.g., `1T-6b`) to test `E2_medium+M2_contrast` or address Equatorial Indian / Arabian Sea cross-equatorial turning and DJF speed.
3. Keep the `1T-5` freeze (`Final`) and carry equatorial/shoulder-season misses as known limitations.


## Review · 26 December 2026 · Codex

The original 19/22 count matches the saved output. The inherited adapter supplied Earth’s adjusted annual field on development worlds and each season’s temperature as the observed annual mean. Structural coverage included E2+M2 but omitted E3+M2. Use the [corrected comparison](1t6b-followup.md) for the latter combination. The original files in `.local/atmosphere/1t6/` remain the historical record at `e2c8ff8`.
