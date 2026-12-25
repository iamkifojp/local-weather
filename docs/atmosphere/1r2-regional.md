# 1R-2 · Consistent prescribed Earth circulation

25 December 2026 · Antigravity. Follow-up to [1R](1r-regional.md#review--25-december-2026--antigravity) (`1r-earth-combined-v1`, 8 of 10 requirements). Frozen M5 remains the baseline. `tools/atmosphere/regional.py` and `tools/atmosphere/run_1r.py` stay untouched so 1R remains reproducible.

## Protocol before scoring

These scores have already been seen in 1R, so a pass here shows only that the prescribed pieces fit together consistently on Earth. It cannot establish that the mechanism generalizes to other worlds, clear 1E or unlock the reserved `parity-beta` family.

### Response to Claude Code's four 1R-2 proposals

1. **Extend the summer low west over Arabia + momentum-balance push (adopted with refinement).** Replace 1R's 90%-velocity blending with a linear relaxation push in the momentum balance:
   `(drag + lam) * u - f * v = -s * G_x + lam * u_jet`, `f * u + (drag + lam) * v = -s * G_y + lam * v_jet`,
   with `lam = 0.45 * summer * weight` (`SURFACE_JET_FACTOR = 0.68`, no artificial `16°` surface rotation). Report the exact push-to-pressure force ratio `rms(|F_push|) / rms(|-grad P|)` alongside the `no_push` (pressure + ocean only) run. Note from the 1R audit: `solve_damped_wind` turns 850 hPa wind only `+62°` clockwise of the pressure force in the Arabian Sea vs `+88°` in ERA5 (`−26°` tropical under-turning), so part of any remaining push compensates for damping rather than missing inertia.
2. **Fade the monsoon pressure adjustment with height (adopted).** Keep weight `1.0` at surface, `0.75` at 850 hPa and `0.0` at 250 hPa so the shallow heat low does not disturb upper winds.
3. **Drop the winter wind corridor and winter pressure target (adopted).** M5 already had Arabian Sea winter winds within `3°` at all three heights.
4. **Score ocean currents separately and refine SST placement (adopted).** Report `monsoon_only` (no persistent currents) and `ocean_only` (persistent currents only) separately from the combined system. Refine the prescribed paths to address the 1R audit findings:
   - Start East Australian Current at `23°S` (`154°E, 23°S → 151°E, 38°S`) instead of `16°S` to avoid pulling Northern Australia SON winds across `45°`.
   - Shift Kuroshio slightly south/weaker (`2.2°C`) and add the Oyashio (`−2.5°C`) to stop inverting Japan's latitude profile.
   - Add the Labrador Current (`−3.5°C`) and route the North Atlantic Drift slightly south/east (`−18°E, 50°N → −4°E, 58°N → 4°E, 65°N`).

### Fixed parameters (`1r-earth-consistent-v1`)

Implemented in [regional_1r2.py](../../tools/atmosphere/regional_1r2.py) and scored by [run_1r2.py](../../tools/atmosphere/run_1r2.py) into `.local/atmosphere/1r2/`.

- **Longitude-wrapped summer pressure window:** `window = 0.85 * exp(-0.5 * ((dx / 34)^4 + ((y + 2) / 38)^4))` centered at `(64°E, 2°S)`. Uses the low-ground global mean (`≤1,500 m`) consistently with scoring.
- **Summer pressure targets (rel. hPa):** Mascarene High `+11.5` at `(60°E, 30°S, 24×12°)`, Arabia/Red Sea low `−7.5` at `(48°E, 24°N, 16×10°)`, NW India low `−8.5` at `(72°E, 28°N, 15×10°)`, Bay of Bengal trough `−4.5` at `(90°E, 21°N, 12×9°)`.
- **Upwelling:** unchanged from 1R (`sigma = 3°`, `−3°C`, Somalia/Oman corridor).
- **Summer jet corridor:** unchanged `SUMMER` waypoints from 1R, applied only via the momentum-balance push (`lam = 0.45 * summer * weight`).
- **Requirements:** the exact same 10 requirements, four dates, masks and calm rules as 1R (via `run_1r.decide`), plus seam checks across all four input variants (not only `1b`). Also reports the three 1D wrong-sign SST areas and global valid ocean MAE as audit columns (not part of the 4-box `annual_sst` gate).
