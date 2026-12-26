# 1O · General gyre-aware ocean currents

## Registered protocol · 26 December 2026 · Antigravity

General gyre-aware western/eastern boundary currents and coastal Ekman upwelling on top of frozen [`U2_broad`](1r5b-monsoon.md#revised-owner-decision--26-december-2026) (`regional_1r5b.LADDER[1]` at `d167944`). `P3_belts` remains the fixed comparison.

**Phase gate.** Clear: `1A`–`1C`, `1M`, `1D`, `1R`, `1R-2`, `1R-3`, `1R-4-1`, `1R-4-2`, `1P`, `1R-5`, and `1R-5b` (reviewed by Antigravity and switched to `U2_broad` at `94cd370`) have no unapproved blockers. Recorded carryovers/exceptions stand (1.1 carryovers, 1P NH surface westerly exceptions, 1R-5b DJF winter exceptions, revised away-from-monsoon-coast ocean check, `0.01°` P3 cap tolerance, `U2_broad` limits). `1E` and `parity-beta*` remain blocked until after `1T`. No earlier modules, `src/`, `Mod/`, or `.local/` archives are modified.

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
