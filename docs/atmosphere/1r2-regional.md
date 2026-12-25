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

## Results · 25 December 2026 · Antigravity

**All 10 requirements passed on the single scoring run (`protocol_commit: a6c1abd`).** No settings were tuned after scoring. No candidate is frozen and 1E remains blocked. Because these Earth regions and scores were already seen in 1R, this shows only that the revised pieces fit together consistently on Earth—not that they generalize to fictional planets.

| Requirement | M5 | 1R | 1R-2 | Result |
|---|---|---|---|---|
| South Asian direction ≤45° and reversal ≥90° on 1B | Missed (48.85°) | Worst 14.34°, turn 171.03° | Worst 13.13°, turn 148.53° | Pass |
| No 1C agreement lost or worsened by >10°, pressure correlation loss ≤0.02 | Pass | Fail (3 winds) | Pass (0 violations, min Δr +0.0187) | Pass |
| More area within 45° in both boxes at both heights | 40.0–51.2% | 96.6–100% | 96.6–100% | Pass |
| Lower June–August pressure RMSE, 40–100°E, 35°S–35°N | 3.15 hPa | 2.75 hPa | 2.11 hPa | Pass |
| Lower Arabian Sea 850 hPa force bearing error | 22.92° | 38.27° | 6.38° | Pass |
| South Asian marks with ERA5 land temperature | Reversed | Pass | Pass | Pass |
| South Asian marks with ERA5 temperature everywhere | Reversed | Pass | Pass | Pass |
| Lower annual SST error than 1D's route (2.61°C) | – | 1.40°C | 1.10°C | Pass |
| Finite fields | 0 non-finite | 0 non-finite | 0 non-finite | Pass |
| Seam flags (all four input variants) | 0 | 0 (`1b` only) | 0 (all four) | Pass |

### South Asian winds and momentum-balance push

June–August (day 20) direction errors compare regional mean wind vectors with ERA5. Parentheses give the area-weighted mean of individual cell speeds in relative units. The `no_push` run keeps the prescribed pressure adjustment, currents and upwelling. Only the jet push is disabled.

| Region and height | M5 | 1R-2 (`no_push`) | 1R-2 (full) | Within 45° (full) |
|---|---:|---:|---:|---:|
| Arabian Sea, surface | 36.65° (0.70) | 18.86° (1.05) | 13.13° (1.30) | 100.0% |
| Arabian Sea, 850 hPa | 48.85° (0.58) | 19.08° (0.78) | 12.69° (2.10) | 100.0% |
| India and Bay, surface | 31.33° (0.56) | 34.96° (0.78) | 2.46° (0.67) | 100.0% |
| India and Bay, 850 hPa | 32.51° (0.45) | 42.44° (0.65) | 1.57° (1.05) | 96.6% |

For M5, average `hypot(u, v)` from day 20 in `.local/atmosphere/1m-m5-provisional/frozen_run.npz` with cosine latitude weights over the same 42 Arabian Sea and 56 India/Bay cells at both heights. Both 1R-2 columns use the corresponding `push_diagnostics` means in `results.json`. The separate `regions.csv` field `model_speed` measures the magnitude of the regional mean vector, which can be smaller when winds vary in direction.

**Jet push and pressure-gradient force on day 20** (ratio of their RMS magnitudes)

| Height | Region | Cells | Mean `λ` | RMS pressure force | RMS jet push | Ratio | Mean cell speed (`no_push` → `full`) |
|---|---|---:|---:|---:|---:|---:|---:|
| Surface | Arabian Sea | 42 | 0.341 | 0.502 | 0.337 | 0.672 | 1.05 → 1.30 |
| Surface | India and Bay | 56 | 0.339 | 0.444 | 0.245 | 0.553 | 0.78 → 0.67 |
| Surface | Corridor core (`w ≥ 0.5`) | 241 | 0.361 | 0.427 | 0.295 | 0.691 | 0.77 → 0.96 |
| 850 hPa | Arabian Sea | 42 | 0.341 | 0.256 | 0.494 | 1.927 | 0.78 → 2.10 |
| 850 hPa | India and Bay | 56 | 0.339 | 0.240 | 0.268 | 1.116 | 0.65 → 1.05 |
| 850 hPa | Corridor core (`w ≥ 0.5`) | 236 | 0.362 | 0.264 | 0.382 | 1.449 | 0.76 → 1.59 |

- **Pressure field:** Arabian Sea 850 hPa force bearing improved from `329.5°` (M5, `22.92°`) and `30.7°` (1R, `38.27°`) to **`358.8°`** (`6.38°` vs ERA5 `352.4°`), with the southern half jumping from `90.01°` (M5) to `5.67°` and the northern half at `6.96°`. Summer pressure RMSE in `40–100°E, 35°S–35°N` fell to `2.11 hPa`.
- **Non-regression:** Zero violations against 1C (worst deltas: `+3.10°` surface, `+1.72°` lower, `+2.66°` upper; min pressure correlation delta `+0.0187`) and zero violations against M5 directly (worst deltas: `+1.27°` surface, `+0.96°` lower, `+2.04°` upper). Dropping upper-level pressure propagation kept Arabian Sea upper wind at `20.71°` (JJA) and `0.55°` (DJF). Dropping the winter prescriptions kept Arabian Sea DJF at `2.92°` surface / `1.32°` 850 hPa / `0.55°` upper.
- **Separate component runs (Proposal #4):**
  - `no_push` (pressure + ocean, zero jet push) already passes all four South Asian JJA direction marks (`18.86° / 19.08°` Arabian Sea, `34.96° / 42.44°` India/Bay) and passes 1C non-regression (`0` violations, min Δr `+0.0187`).
  - `monsoon_only` (no persistent currents) keeps South Asia at `13.07° / 12.55°` and `2.56° / 1.28°`, Northern Australia SON at `42.86°`, and passes 1C non-regression (`0` violations).
  - `ocean_only` (persistent currents only) leaves Northern Australia SON at `43.83°` (under `45°` after shifting East Australian onset to `23°S`), passes 1C non-regression (`0` violations), and leaves South Asia at M5 levels (`38.32° / 52.67°` Arabian Sea).

### Offshore temperatures (annual mean, °C)

Four scored boxes equal-weighted MAE: `3.01°C` (zero), `2.61°C` (1D), `1.40°C` (1R), **`1.10°C` (1R-2)**. The remaining rows are audit diagnostics and are not part of the 4-box gate.

| Region | Cells | ERA5 mean | No anomaly MAE | 1D MAE | 1R-2 mean | 1R-2 MAE |
|---|---:|---:|---:|---:|---:|---:|
| Japan | 31 | +0.79 | 0.81 | 0.69 | +0.71 | 0.57 |
| North Atlantic | 66 | +2.43 | 3.11 | 3.17 | +1.69 | 1.37 |
| California | 27 | −3.52 | 3.52 | 2.82 | −2.77 | 1.04 |
| Atacama | 25 | −4.61 | 4.61 | 3.75 | −3.19 | 1.41 |
| Western Arabian Sea | 30 | −0.28 | 0.50 | 0.58 | −0.25 | 0.38 |
| Western Europe (audit) | 38 | +3.14 | 3.19 | 3.65 | +1.53 | 1.61 |
| Labrador & Newfoundland (audit) | 17 | −2.91 | 2.91 | 3.32 | −1.59 | 1.49 |
| Western Australia (audit) | 39 | −0.30 | 0.74 | 1.01 | +0.15 | 0.79 |
| Global valid ocean (audit) | 5,500 | 0.00 | 1.41 | 1.36 | 0.00 | 1.15 |

### Maps and cost

- All four maps in `.local/atmosphere/1r2/maps/` were inspected. `Indian_Ocean.png` shows coherent cross-equatorial JJA flow across the Arabian Sea and India at both 10 m and 850 hPa, matching ERA5 cleanly without 1R's abrupt edges, while DJF remains aligned with M5. `East_Asia.png` is little changed from M5. `pressure.png` shows the extended Arabia–Iran–NW India low and stronger Mascarene High in JJA without disturbing DJF. `sst.png` shows the Labrador Current cooling, improved North Atlantic Drift reaching Western Europe, tighter Kuroshio/Oyashio boundary off Japan, and southward-shifted East Australian Current.
- **Cost:** four dates on a prepared grid took a median `16.47 ms` (p95 `16.88 ms`) against `13.19 ms` (p95 `13.37 ms`) for M5 (30 interleaved repeats, offline Python). Not an in-game benchmark.

## Recommendation for the next stage (general regional layer)

The full prescription passed all ten Earth requirements. Without the jet push, the four South Asian regional direction errors still ranged from 18.86° to 42.44° in June–August. Because this run retained currents and upwelling, whether the pressure adjustment alone would meet the 45° threshold remains unknown.

Before testing general rules on fictional planets (`11-dev`, `earth30`, `earth40`, keeping `parity-beta` closed and `1E` blocked), sequence the next stage as follows:

1. **Two foundational prerequisites first (cheap, isolated, global):**
   - **Shallow vertical decay of continental thermal lows:** do not propagate 100% of the surface thermal anomaly straight to 250 hPa without warm-core thickness compensation; 1R showed full propagation alone causes `100%` of the JJA/DJF upper-wind regressions.
   - **Audit tropical damping (`r_eq_low`) and seafloor drag:** 1R showed `solve_damped_wind` under-turns 850 hPa flow by `~26°` over the Arabian Sea, and 1C showed bathymetry depth variance inflates ocean surface drag. Any general momentum-retention rule should not compensate for avoidable drag errors.
2. **Test the two general monsoon candidates one at a time on unchanged 1B + dev worlds:**
   - **Regional (rather than latitude-wide) temperature reference:** the 1D heating-reach diagnosis showed the latitude-wide mean subtraction offsets `47%` of the direct heating force in the southern Arabian Sea, while the combined pressure and ocean changes in `no_push` reduced Arabian Sea 850 hPa error from `48.85°` to `19.08°`.
   - **Upwind momentum retention (`(r + lam) u + f k × u = −s ∇P + lam u_upwind`):** 1R-2 proves the linear relaxation form integrates cleanly and smoothly with the pressure solver; note that at 850 hPa over the Arabian Sea the prescribed jet push still had `push/pressure = 1.93` (raising mean cell speed `0.78 → 2.10` and aligning India/Bay from `35–42°` to `1.6–2.5°`), so test it cautiously with small `lam` and measure both wind speed and direction.
3. **Keep winter planetary belts alone** until a general continental high rule is needed, and revisit **gyre-aware ocean boundary currents** separately from the monsoon (since current placement alone explained 97% of 1R's Northern Australia miss and the Labrador/Oyashio reversals).

## Reproduce

Needs the 1B inputs, [1C climatology](1c-earth-comparison.md#reproduce), [M5 freeze](1m-m5-m8.md#provisional-freeze), [1D SST](1d-terrain-ocean.md#reproduction-and-evidence) and [850 hPa geopotential](1d-arabian-gradient.md#reproduce). No new data. [ERA5 credits](1c-earth-comparison.md#credits) apply.

```sh
python3 -m tools.atmosphere.run_1r2
```

Pre-registered at `e6bb3a3` with a diagnostic-helper bugfix (`a6c1abd`) committed before the single scoring run. All 42 M5 arrays matched and all manifest code/reference/output hashes in `.local/atmosphere/1r2/manifest.json` verified cleanly. `results.json` includes timings, so its hash will differ on a rerun. No game launch, development worlds, reserved seeds or 1E work.
