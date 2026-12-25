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
