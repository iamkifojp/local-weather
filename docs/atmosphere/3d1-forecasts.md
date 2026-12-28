# 3D-1 · Five-day typhoon forecasts

## Registration · 28 December 2026

Registered before running or scoring the 20-year forecast comparison. No retuning after scoring.

### Frozen inputs

Uses the owner-frozen [3C-6 `taper` typhoon model](3c6-taper.md#owner-freeze) at `6223da4` on Earth (game calendar, 60-day year, seed `-1401110502`), with no edits to any frozen Phase 1–3C module, `src/`, or `Mod/`:

- Birth pools: `.local/atmosphere/3c6/pools.pkl` (`8° ≤ |latitude| < 25°`, `132` regions, `LATE=2`, `SHARP["game"]=1.0`, `TRIES["game"]=200`).
- Steering: `Trade(env.winds, "UV", OWN)` wrapped with `trial_3c6.Taper` (`tau = 36 h, sigma = 1.2 m/s` and `tau = 9 h, sigma = 2.4 m/s`, tapered by `x²(3−2x)` from `12°` to `0` at `4°`).
- Lifecycle and climate: `calibrate_3e.edge()`, `climate_3e.environment("all", level=True, upper=True, low=True)`, frozen wake trails (`576 h` look-back), spacing (`13.5°`) and meetings (`9°`).
- Years: continuous game years `0–19` with `40` warm-up days. **Calibration split:** years `0–2` ONLY (uncertainty radii `R67`, `R90` frozen before scoring). **Evaluation split:** held-out years `3–19`.

### Three strictly separated calculations

1. **Actual path (`ActualSolver` + `Checkpoint`):** Reproduces `births_3e.season(..., calendar="game", storm_band=Taper)` bit-for-bit (`repr` equality verified on years `0–2`). Derived `Checkpoint` snapshots (active storms, contacts, deaths, internal states, wake ledger) guarantee exact reload/cache-eviction parity (verified at years `3` and `10`), addressing the 3C-6 `taper` warm-up leakage found during the [3C-4 review](3c4-earth-check.md#antigravity-review--28-december-2026).
2. **Issued forecast (`issue_forecast`):** At formation (`age = 0`) and every `12 h` while active (`reason == ""`), projects up to `120 h` in `20` six-hour steps (`lead_h = 0..120`, capped at `336 h` total age), terminating on predicted dissipation (`wind < 10 m/s` for `age ≤ 312 h`, or `age == 336 h`). Keyed immutably by `(storm_id, issue_tick)`. Uses **only** issue-time state (`lon, lat, u, v, old_uv, v_max_raw, r_outer, front_phase, dry_h, late, spell_0, o1_0, o2_0`), repeating seasonal climate, alive 2A lows at `issue_tick` with backward velocity (`h−1 → h`), and strictly causal wake segments (`seg_tick ≤ issue_tick`, other storms only, `576 h` look-back). Uses neutral unknown storm traits (`vigour = 1.0`, `life = rules.span = 370 h`). **Never** reads future actual tracks, future `Drift.offset` values, future regional waves, future 2A lows, or future births/wakes.
3. **Landing outlook (`compute_landing_outlook`):** Separate exposure summary over actual years `3–19` (annual `r_outer` and `r_gale` hits/yr, peak game months, mean approach bearing) with zero coupling to `issue_forecast`.

### Four pre-registered forecast methods

| Method | Motion | Environment (2A lows + shear spell) |
|---|---|---|
| `constant_velocity` | Great-circle step at constant issue speed/bearing | Seasonal climate + causal wakes (no lows, `spell = 0`) |
| `persistence_steering` | Repeating seasonal steering + beta drift + pole push + frozen `reg_0 + gain(y)·(o1_0 + o2_0)` | Seasonal climate + causal wakes + known lows frozen at `issue_tick` + constant `spell_0` |
| `extrapolate_systems` | Repeating seasonal steering + beta drift + pole push + damped `anomaly(x, y, issue_tick)·exp(−lead/72 h)` + OU-decayed `gain(y)·(o1_0·exp(−lead/36 h) + o2_0·exp(−lead/9 h))` | Seasonal climate + causal wakes + known lows extrapolated linearly (`amp·exp(−lead/72 h)`) + `spell_0·exp(−lead/24 h)` |
| `seasonal_climate` *(diagnostic ablation)* | Repeating seasonal steering + beta drift + pole push (zero anomaly) | Seasonal climate + causal wakes (no lows, `spell = 0`) |

### Fixed 12-colony set

`Numazu (138.86, 35.10)`, `Taiwan (121.50, 24.00)`, `Luzon (121.00, 15.50)`, `Hainan (110.30, 20.00)`, `Mumbai (72.82, 18.90)`, `Chennai (80.27, 13.08)`, `Miami (-80.19, 25.76)`, `Cuba (-79.50, 22.00)`, `Baja (-109.91, 23.50)`, `Cairns (145.77, -16.92)`, `Darwin (130.89, -12.42)`, `Madagascar (49.40, -18.15)`.

### Uncertainty cones & evaluation metrics

- **Cones (years `0–2` only):** At `L ∈ {12, 24, 48, 72, 96, 120}` h over `both_alive` pairs, compute cumulative-max `R67` (67th percentile) and `R90` (90th percentile) great-circle error (deg). Freeze into `docs/atmosphere/3d1/calibration_y0_2.json` before evaluating years `3–19`.
- **Years `3–19` metrics:** median & p90 position error (deg and km), skill vs `constant_velocity` and `persistence_steering`, empirical `R67`/`R90` coverage, early-death contingency counts (including merger share), landfall TP/FN/FP/TN/miss/FAR/CSI/timing/position errors, dissipation bias/MAE/p90/within-12h/within-24h (all storms and non-merged), colony event-level POD/FAR/CSI and warning lead (`deterministic_r_outer`, `deterministic_r_gale`, `cone67_r_outer`, verifying `0` pre-birth alerts), arrival time error by lead bucket, consecutive-issue 12h-to-12h corrections, `≥45°` 48h heading reversals, and `Alert → Clear → Alert` flip-flops.
- **Invariance checks (`test_3d1.py`):** drift component exact sum, `integrate_with_state` exact parity with frozen 3C-6, derived checkpoint reload parity, reverse-order replay parity, colony-list/disabled-forecast invariance, strict zero-future-input leakage (blocking `_low_context` and non-`issue_tick` `anomaly`, injecting bogus future wake rows), date-line wrap, year boundary, and dissipation cap.

### Reproduction commands

```sh
export PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages
python3 -B -m unittest tools.atmosphere.test_3d1 -v
python3 -B -m tools.atmosphere.run_3d1
python3 -B -m tools.atmosphere.score_3d1
```

Input hashes: [docs/atmosphere/3d1/inputs.sha256](3d1/inputs.sha256).
