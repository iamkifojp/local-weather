# Stage 1M · Monsoon experiments

25 December 2026 · Antigravity (substituting for Codex) · Protocol pre-registered before ERA5 scoring

## Purpose

Stage 1C showed that the frozen `1a-baseline-v1` model reproduces steady trades and westerlies but misses monsoon reversals because fixed planetary pressure belts nearly cancel seasonal land heating. Stage 1M tests three global causes one at a time, plus one combination, before Stage 1D adds terrain deflection and ocean warmth. `tools/atmosphere/model.py` and `tools/atmosphere/contract.py` stay untouched (`0fb0ab1`), and all `parity-beta*` worlds remain closed.

## Pre-registered candidates (frozen before scoring)

All rules are global with zero region-specific settings. Implementation lives in [monsoon.py](../../tools/atmosphere/monsoon.py).

| Candidate | Revision | Cause | Key parameters (all others at `1a-baseline-v1` defaults) |
|---|---|---|---|
| `M0_baseline` | `1a-baseline-v1` | Control | Unchanged Stage 1A baseline |
| `M1_belt` | `1m-belt-v1` | 1 · Belt weakening & local shift | `belt_weaken_t_c = 4.0`, `belt_shift_max_deg = 12.0`, `belt_shift_t_c = 6.0`, `land_sigma_deg = 6.0` |
| `M2_bent` | `1m-bent-v1` | 2 · Bent belts for Earth | `use_planetsmith_land_track = True` (deterministic port of Planetsmith `StormTrackPass` + `StormTrack.AddLandWaves`, omitting random free waves) |
| `M3_heat` | `1m-heat-v1` | 3 · Stronger, less smoothed heating | `thermal_pressure_coeff = 1.20`, `thermal_sigma_deg = 4.5`, `use_ocean_ref = True` (water-mean reference, blended to zonal mean below 20% water fraction) |
| `M4_combo` | `1m-combo-v1` | Single combination (1 + 3) | `belt_weaken_t_c = 6.0`, `belt_shift_max_deg = 6.0`, `belt_shift_t_c = 6.0`, `land_sigma_deg = 6.0`, `thermal_pressure_coeff = 0.95`, `thermal_sigma_deg = 5.0`, `use_ocean_ref = True` |

### Equations

- **Cause 1 (`M1_belt`, `M4_combo`):** Smooth land fraction `land_s = smooth_spherical(land_frac, land_sigma_deg)` and zonal thermal anomaly `t_anom_belt = smooth_spherical(t_sl - t_zonal, 8.0°)` stay decoupled from Cause 3.
  - Local belt shift: `local_shift = belt_shift_max_deg * tanh(lat / 10°) * land_s * tanh(t_anom_belt / belt_shift_t_c)`, added to `belt_shift_deg`.
  - Belt weakening (only where belt opposes thermal anomaly, `conflict = max(0, sign(p_belt) * t_anom_belt)`): `p_belt *= 1 - land_s * (1 - exp(-conflict / belt_weaken_t_c))`.
- **Cause 2 (`M2_bent`):** For `primor.realearth`, compute 360-sample midlatitude (30–65°) mean land height (`max(0, elev)`) per hemisphere and apply Planetsmith's `StormTrack.AddLandWaves` (waves 1–8, standing wave 4, friction 6, `0.03°/m`, capped by `16 * tanh(disp / 16)`). No random free waves and no ERA5 winds.
- **Cause 3 (`M3_heat`, `M4_combo`):** When `use_ocean_ref = True`, reference `t_anom_raw` to the zonal water mean `t_ocn` weighted by `1 - land_frac`, blending linearly with the all-tile zonal mean `t_zonal` over `mean(1 - land_frac) ∈ [0, 0.20]`. Smooth with `thermal_sigma_deg` and scale by `-thermal_pressure_coeff`.

## Pass marks (verbatim from plan §5)

Evaluated with Stage 1C's protocol, dates, heights, masks and calm rules (`0.08 rel_wind` model, `1.0 m/s` 10 m / 850 hPa, `2.0 m/s` 250 hPa). Pass or fail is judged on **1B inputs**; observed ERA5 2 m temperatures are reported beside them to separate input error.

1. **South Asia summer & turning:** Arabian Sea (`55–72°E, 8–22°N`) and India & Bay of Bengal (`75–95°E, 8–24°N`) in June–August (day 20): surface and 850 hPa winds within **45°** of ERA5 (not calm), and at least **90°** of surface turning between summer (day 20) and winter (day 50).
2. **1C non-regression:** No region and date (among the 12 Stage 1C regions × 3 heights × 4 dates) that agreed in 1C stops agreeing or worsens by more than **10°**. No seasonal sea-level pressure correlation falls by more than **0.02**.
3. **Check regions (reported only, not tuned):** West Africa (`−15 to 10°E, 5 to 15°N`) and Northern Australia (`120 to 145°E, −20 to −10°N`). If they miss their seasonal reversal (`>= 90°` surface turning and summer surface wind within `45°`), report the fix as **regional** rather than **general**.
4. **Planetsmith dev worlds (`11-dev`, `earth30`, `earth40`):** Finite winds, `0` flagged seam rows, and core-band prevailing-belt median error (`surface` and `lower`) no more than **10°** worse than `1a-baseline-v1` on any date. Map where monsoons appear on `11-dev` and explain them from geography.

Surface turning and tropical upper winds are reported diagnostically, not tuned. Terrain deflection, ocean currents and rainfall remain outside Stage 1M.

## Results

_Pending: protocol and candidate settings will be committed before ERA5 scoring is run._
