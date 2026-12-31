# Stage 1P · Core planetary physics and daily-free baseline

25 December 2026 · Antigravity (substituting for Codex) · `1p-core-physics-v1`

## Protocol registered before scoring

Following the [1R-4 independent review](1r4-regional.md#review--25-december-2026--antigravity) and the owner decisions recorded in [IMPLEMENTATION_PLAN.md](../../IMPLEMENTATION_PLAN.md#atmosphere-1p), Stage `1P` fixes four world-agnostic core-physics gaps directly on `1a-baseline-v1` before resuming monsoon work (`1R-5`) or ocean currents (`1O`). Earlier modules (`model.py`, `contract.py`, `monsoon.py`, `regional*.py`, `run_1r*.py`) remain untouched. Zero Earth-specific coordinates, region names, isotropic 2D broad-blur temperature references (`S30(T)`), or reserved `parity-beta*` worlds are used.

### Inputs

- **Primary Earth benchmark (`1b_seasonal`):** Daily-free land temperatures `mean ± (seasonal_amplitude − daily_amplitude)` from hash-verified `.local/atmosphere/1b/{inputs,reference}.npz` (water unchanged, expected land median `9.34°C`, zero negative land tiles). All 42 frozen `M5` arrays are verified before scoring to confirm exact equivalence to `read_real_earth()`.
- **Observed-temperature control (`observed_temperature`):** ERA5 1990–2019 `t2m` seasonal means everywhere.
- **Development worlds:** `11-dev`, `earth30`, and `earth40`.
- **Reference row (`M5_ref`):** Frozen `M5_heat` evaluated on `1b_seasonal` and `observed_temperature` for comparison only (not eligible for selection).

### Cumulative candidate ladder

Built directly on `1a-baseline-v1` (`ModelConfig`) in [planetary_1p.py](../../tools/atmosphere/planetary_1p.py):

| Candidate | Tier | Changes added cumulatively |
|---|---:|---|
| `P0_control` | 0 | Unchanged `1a-baseline-v1` (control) |
| `P1_drag` | 1 | Land-only roughness + recalibrated ocean and tropical damping |
| `P2_vertical` | 2 | `P1` + separated vertical decay + damped seasonal temperature aloft |
| `P3_belts` | 3 | `P2` + geography-aware subpolar ocean scaling + row-conserving continental belt breakdown |

Exact pre-registered constants:

- **`P1_drag`:** `R_SFC_OCEAN = 0.13`, `R_EQ_SFC = 0.20`, `R_LOW_BASE = 0.06`, `R_EQ_LOW = 0.14`, `DRAG_SMOOTH_DEG = 2.5°` (coastal boundary-layer smoothing of `r_sfc_base` and `r_low_base`); roughness uses `land_frac * clip(elev_std_m / 800, 0, 1)`. All other drag constants match `1a-baseline-v1`.
- **`P2_vertical`:** Separate `p_belt_sfc = S3(p_belt)` and `p_therm_sfc = S3(p_therm)`.
  - `p_low = S5(0.90 * p_belt_sfc + 0.65 * p_therm_sfc) + alpha_low * S10(t_sl - t_ref)`
  - `t_col = t_ann + 0.40 * (t_sl - t_ann)`
  - `p_upp = S7.5(0.10 * p_belt_sfc + 0.0 * p_therm_sfc) + alpha_upp * S12(t_col - t_ref)`
- **`P3_belts`:** Subpolar band `50–70°` cosine-area-weighted `ocean_frac` mapped via `ocn_factor = clip((f_ocn - 0.35) / 0.45, 0, 1)` per hemisphere.
  - Knots `BELT_KNOTS_DEG = (0, 30, 62, 90)`:
    - `k0 = -2.0`
    - `k30 = 8.0 - 1.5 * p_h`
    - `k62 = lerp(-3.0 + 1.5 * p_h, -24.0, ocn_factor)`
    - `k90 = lerp(2.0, -16.0, ocn_factor)`
  - Smooth equatorial blend `w_nh = 0.5 * (1 + tanh(beta / 10°))`.
  - Continental breakdown (`land_s = S6(land_frac)`, `warm_s = ramp(S6(t_sl - t_ann), 0, 6°C)`, `cool_s = ramp(S6(t_ann - t_sl), 0, 6°C)`): suppress positive ridge up to `70%` over warm summer land and negative trough up to `50%` over cool winter land, redistributing `50%` of the removed row mean back to the remaining cells along each latitude (capped at `±4.0 hPa`).
  - Thermal pressure remains `1a-baseline-v1`'s `−0.85 * S8(t_sl - row_mean(t_sl))`.

### Pre-registered pass marks (7 gates)

South Asian monsoon reversal is deferred to `1R-5` and is **not** a `1P` gate.

1. **`slp_global` (`1b_seasonal`):** Global low-ground seasonal SLP correlation `≥ 0.80` in all 4 seasons, AND 4-season mean `|zonal bias|` in both `60–75°S` and `60–75°N` is `≤ 0.50 × P0_control`.
2. **`slp_tropics` (`1b_seasonal`):** `30°S–30°N` low-ground SLP correlation `≥ P0_control − 0.02` in all 4 seasons.
3. **`trades_and_turning` (`1b_seasonal`):** All 4 trade-wind boxes improve their 4-season mean surface error over `P0_control`, AND ocean surface-to-850 hPa median turning (`5–20°` and `35–55°`, days 20 & 50 mean) moves closer to ERA5 (`12.65°` and `7.50°`).
4. **`midlat_non_regression` (`1b_seasonal`):** Zero `P0_control` agreeing cells across the 4 midlatitude westerly regions × 3 heights × 4 dates lose agreement or worsen by `> 10.0°`.
5. **`upper_trades` (`1b_seasonal`):** Opposing upper-trade count (`4 trade regions × 4 dates` at 250 hPa) `≤ 3 / 16`.
6. **`health`:** `0` non-finite values and `0` seam/wrap flags across all Earth and dev-world runs.
7. **`dev_belts` (`11-dev`, `earth30`, `earth40`):** Prevailing-belt median error increase vs `P0_control` (`1A`) `≤ 10.0°` at both surface and lower for **annual-mean** winds (vector mean across the 4 dates) and **open-ocean** cells (`land_frac < 0.1`). Per-date full-world deltas are also recorded as diagnostics.

**Selection:** Lowest passing tier (`tier > 0`) becomes `freeze_candidate`. No post-score tuning.

### Reproduce

```sh
python3 -m tools.atmosphere.run_1p --check
python3 -m tools.atmosphere.run_1p
```

Outputs are written to ignored `.local/atmosphere/1p/`. [ERA5 credits](1c-earth-comparison.md#credits) apply.

## Results and recommendation

**25 December 2026 · Scored once at `1538a05` with no subsequent physics or gate changes. `P3_belts` passed 6 of 7 pre-registered gates (`freeze_candidate = None`).** Global SLP correlation jumped from `0.596–0.681` to `0.840–0.897` across all four seasons, opposing tropical upper trades dropped from `9/16` to `0/16`, all four surface trade-wind boxes improved by `17–19°`, and all dev-world belt checks and seam checks passed. The single missed gate (`midlat_non_regression`) first appeared at `P1_drag` alongside reduced midlatitude surface-to-850 hPa turning (`12.81° → 5.79°` vs ERA5 `7.50°`). Two agreeing NH westerly surface cells exceeded `+10°` delta (both still stay well inside `agrees` at `17.9°` and `22.0°`).

### Gate summary (`1b_seasonal` primary + dev worlds)

| Candidate | `slp_global` | `slp_tropics` | `trades_and_turning` | `midlat_non_reg` | `upper_trades` | `health` | `dev_belts` | Min SLP r | Opp 250 | Result |
|---|:-:|:-:|:-:|:-:|:-:|:-:|:-:|---:|---:|---|
| `P0_control` | Fail | Pass | Fail | Pass | Fail | Pass | Pass | 0.596 | 9/16 | Control |
| `P1_drag` | Fail | Pass | Pass | **Fail** | Fail | Pass | Pass | 0.596 | 9/16 | Fail |
| `P2_vertical` | Fail | Pass | Pass | **Fail** | Pass | Pass | Pass | 0.596 | 0/16 | Fail |
| `P3_belts` | **Pass** | **Pass** | **Pass** | **Fail** | **Pass** | **Pass** | **Pass** | **0.840** | **0/16** | **6/7** |
| `M5_ref` | Fail | Pass | Fail | Pass | Fail | Pass | Pass | 0.630 | 9/16 | Reference |

All `P1`–`P3` runs share the same two `midlat_non_regression` deltas (both still labeled `agrees`):
- `North Atlantic westerlies`, surface, day 50: `5.5° → 16.9°` (`P1`/`P2`) / `17.9°` (`P3`).
- `North Pacific westerlies`, surface, day 20: `11.1° → 21.5°` (`P1`/`P2`) / `22.0°` (`P3`).

### Global and zonal-mean SLP (`1b_seasonal`, low ground)

| Candidate / input | MAM d5 | JJA d20 | SON d35 | DJF d50 | `60–75°S` absolute bias | `60–75°N` absolute bias | Min Δ trop |
|---|---:|---:|---:|---:|---:|---:|---:|
| `P0_control` (`1b_seasonal`) | 0.613 | 0.676 | 0.681 | 0.596 | 14.95 | 10.87 | +0.0000 |
| `P3_belts` (`1b_seasonal`) | **0.886** | **0.840** | **0.897** | **0.881** | **3.33** | **3.27** | **−0.0050** |
| `P3_belts` (`observed_temperature`) | 0.876 | 0.844 | 0.898 | 0.874 | 3.14 | 3.37 | — |
| `M5_ref` (`1b_seasonal`) | 0.630 | 0.697 | 0.704 | 0.646 | 15.42 | 9.66 | +0.0031 |

Zonal-mean anomalies (relative hPa vs ERA5 hPa) on key latitudes:

| Latitude | JJA ERA5 / P0 / P3 | DJF ERA5 / P0 / P3 |
|---:|---:|---:|
| `−71.25°` | −25.12 / −9.58 / **−20.92** | −24.48 / −11.08 / **−24.07** |
| `−61.25°` | −23.58 / −11.14 / **−22.27** | −24.03 / −11.16 / **−22.30** |
| `−31.25°` | +9.18 / +6.80 / +6.77 | +5.02 / +8.40 / **+5.85** |
| `−1.25°` | +0.36 / −1.86 / **+0.39** | −1.37 / −2.82 / **−1.05** |
| `+28.75°` | +2.28 / +7.82 / **+5.93** | +7.75 / +8.00 / +8.81 |
| `+58.75°` | −0.52 / −10.23 / **−0.74** | +0.81 / −11.48 / **−4.16** |
| `+73.75°` | +0.65 / −8.18 / **−0.63** | +1.76 / −6.48 / **−1.74** |

### Surface trades, ocean turning, and upper troposphere

- **Surface trades (4-season mean delta vs `P0_control`):** `P3_belts` improved North Pacific `−17.3°`, North Atlantic `−18.9°`, South Pacific `−18.4°`, and South Atlantic `−17.0°`.
- **Ocean surface-to-850 hPa turning (days 20 & 50 mean):** `5–20°` improved from `22.95° → 15.38°` (ERA5 `12.65°`); `35–55°` moved from `12.81° → 5.79°` (ERA5 `7.50°`, closer in error `5.31° → 1.71°` though slightly under-turned).
- **250 hPa opposing upper trades:** `9/16` (`P0`, `P1`, `M5_ref`) → **`0/16`** (`P2`, `P3`).

### Development worlds (`11-dev`, `earth30`, `earth40`)

Worst prevailing-belt median delta vs `P0_control` (`1A`), limit `≤ 10.0°` on annual-mean and open-ocean:

| Candidate | Annual sfc / low | Open-ocean sfc / low | Full per-date sfc / low (diag) |
|---|---:|---:|---:|
| `P1_drag` | −2.93 / −4.40 | −6.64 / −4.14 | −2.26 / −4.37 |
| `P2_vertical` | −2.93 / −6.22 | −6.64 / −6.17 | −2.26 / −6.05 |
| `P3_belts` | **+1.81 / +0.46** | **+1.36 / +2.69** | +6.32 / +4.63 |
| `M5_ref` | — | — | — |

Zero non-finite values, zero seam flags, and zero wrap differences across all Earth and dev-world runs.

### Starting-point diagnostics for `1R-5` (`1b_seasonal`)

| Candidate | Arabian Sea JJA sfc / low (w45, S / N) | NW India JJA (ERA5 −11.36) | Sahara JJA (ERA5 −1.62) | Mascarene JJA (ERA5 +12.38) | Siberia DJF (ERA5 +16.18) |
|---|---:|---:|---:|---:|---:|
| `P0_control` | 169.5° / 168.6° (0%, 164.3° / 171.3°) | +3.66 | +0.21 | +6.97 | −1.02 |
| `P3_belts` | 164.2° / 175.9° (0%, 174.4° / 177.7°) | **−0.37** | **−0.99** | +6.97 | **+6.78** |
| `M5_ref` | 179.7° / 178.8° (0%, 174.9° / 163.7°) | −3.33 | −4.44 | +7.25 | +6.18 |

`P3_belts` eliminates the `P0` subtropical high wall over NW India (`+3.66 → −0.37`), cuts the Sahara over-deepening from `M5_ref` (`−4.44 → −0.99` vs ERA5 `−1.62`), and matches/exceeds `M5_ref` on the Siberian High (`+6.78` vs `+6.18`). South Asian monsoon reversal and the weak Mascarene High (`+6.97` vs `+12.38`) remain open for `1R-5` as planned.

### Maps and recommendation

- Visually inspected `P0_control_global_slp.png`, `P3_belts_global_slp.png`, `P0_control_global_250.png`, `P3_belts_global_250.png`, `P3_belts_South_Asia.png`, `P3_belts_East_Asia.png`, and `P3_belts_11-dev.png` under `.local/atmosphere/1p/maps/`.
- **`P3_belts_global_slp.png`:** The massive red Southern Ocean and blue Arctic error bands seen in `P0_control` are nearly eliminated in every season.
- **`P3_belts_global_250.png`:** Tropical upper flow reverses into coherent westerlies matching ERA5 bands (`0/16` opposing); speed scale is slightly weaker than ERA5 (because `W_BELT_UPP = 0.10` and `C_SEASON_UPP = 0.40` damp amplitudes uniformly), which does not affect direction scores.
- **`P3_belts_11-dev.png`:** Clean, seamless flow with strong belt alignment and no coastal discontinuities.

## Owner decision and review

**26 December 2026 · Accepted.** The owner froze `P3_belts` from `1538a05` as the planetary base for `1R-5`. The two exceptions apply only to the North Atlantic DJF (+12.48°) and North Pacific JJA (+10.85°) surface westerlies. The 10° gate stays in force. The original 6/7 result and null automatic selection stand. Keep `R_SFC_OCEAN = 0.13`. The owner skipped the proposed 0.16 trial.

**Vertical structure.** The preliminary plan suggested a 0.25–0.35 surface contribution at 250 hPa. The registered equation retains 0.10 of the belt and zero direct surface thermal pressure. This limits the surface trade pattern carried aloft while retaining a weak belt signal. The smoothed column temperature supplies the main upper pressure gradient. P2 changed several terms together, so the ladder cannot isolate the effect of the 0.10 coefficient.

**Evidence corrections.** The corrected P0 row above comes from `pressure.csv`. The original `turning.csv` repeats the fixed gate targets in the ERA5 column. Use `.local/atmosphere/1p/review/turning.csv` for seasonal observations and `gate_target_deg` for the registered comparison. All values below are degrees.

| Ocean band | ERA5 JJA | ERA5 DJF | Fixed target | P3 JJA | P3 DJF |
|---|---:|---:|---:|---:|---:|
| 5–20° | 12.62 | 12.71 | 12.65 | 15.00 | 15.76 |
| 35–55° | 5.95 | 8.96 | 7.50 | 5.78 | 5.79 |

**Arabian Sea, JJA at 850 hPa.** Each triplet gives the whole region, south of 15°N and at or north of 15°N. Coverage measures the area share of moving cells within 45° of ERA5. Bearings describe the direction of the pressure force.

| P3 input | Coverage | Model force (°) | ERA5 force (°) |
|---|---|---|---|
| `1b_seasonal` | 0% / 0% / 0% | 184.1 / 184.9 / 183.3 | 352.4 / 351.4 / 353.4 |
| `observed_temperature` | 0% / 0% / 0% | 193.1 / 189.4 / 196.7 | 352.4 / 351.4 / 353.4 |

## Handoff

- Codex verified all 39 code and 22 output hashes before the reporting changes. The original manifest identifies the runner at `1538a05`. Its outputs remain intact.
- A targeted Python check reconstructed days 20 and 50 for the primary input and day 20 for the temperature control. All 20 turning rows matched the original model values and 1C seasonal observations. All 10 rows in `.local/atmosphere/1p/review/diagnostics.csv` retained the original Arabian Sea metrics and added split coverage and ERA5 bearings.
- No gate rerun, tuning, reserved worlds or game launch. The planetary freeze leaves monsoon reversal for `1R-5` and confirmation at `1E` blocked.
