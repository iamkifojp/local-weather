# 3D-1 · Five-day typhoon forecasts

## Registration · 28 December 2026

Registered before running or scoring the 20-year forecast comparison. No retuning after scoring.

### Frozen inputs

Uses the owner-frozen [3C-6 `taper` typhoon model](3c6-taper.md#owner-freeze) at `19a55cf` on Earth (game calendar, 60-day year, seed `-1401110502`), with no edits to any frozen Phase 1–3C module, `src/`, or `Mod/`:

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

## Results · 28 December 2026

**Corrected after [Claude Code's review](#claude-review), 28 December 2026.** Wording only. The registered scores and the chosen method are unchanged.

**Owner accepted · 28 December 2026.** Adopted **`extrapolate_systems`** for `0–120 h` with `0–48 h` reliable for strike warnings, `48–72 h` as a broad watch corridor, and `96–120 h` as wide cone/outlook only. Cleared to proceed to **3D-2 · Codex**. (Minor caption note on `example_issues.png` — `"Star: colony"` vs red-dot marker — skipped by owner.)

**`extrapolate_systems` is clearly the best method at every lead time (`12–120 h`)**, beating `constant_velocity`, `persistence_steering` and the `seasonal_climate` diagnostic ablation in track error, landfall detection and dissipation timing. It also beats the first two on colony false alarms and consecutive-issue stability. The seasonal ablation is slightly better on `r_outer` false alarms (`0.332` against `0.336`) and steadier between issues (`0.96°` against `1.20°` median correction). No retuning was performed. After registration (`a2f6c1f`), `score_3d1.py` required two non-physics fixes only: passing `"valid_tick"` to `_first_landfall_tick` for forecast rows, and replacing `matplotlib` plotting with `PIL` rendering (all 10 other files in `inputs.sha256` remain byte-for-byte unchanged).

### Parity & invariance checks

- **Frozen 3C-6 parity (years `0–2`, `213` storms):** `EXACT` (`repr` match against `births_3e.season(..., storm_band=Taper)`).
- **Derived checkpoint reload parity:** year `3` (`65` storms) `EXACT`; year `10` (`64` storms) `EXACT`.
- **Actual 20-year run (`game` calendar, years `0–19`, `warmup=40`):** `1,346` storms (`raw=3,941`, `cancelled=1,977`, `trail=618`, `merged=99`), `18,103` causal forecast issues per method in `60.61 s` total.
- **Unit & causality tests (`test_3d1.py`):** `6/6` passed (`drift` exact sum, `integrate_with_state` exact parity, checkpoint reload parity, reverse-order replay & colony-list invariance, zero future-input leakage, date-line/year-wrap/dissipation cap).
- **Pre-birth alerts:** `0` across all methods and modes.

### Track error, skill & cone calibration (held-out years `3–19`, cones frozen on years `0–2`)

[All lead rows](3d1/errors_by_lead.csv) · [Frozen years 0–2 cones](3d1/calibration_y0_2.json) · [Summary chart](3d1/skill_by_lead.png) · [Example issues](3d1/example_issues.png)

| Lead | `const_vel` med / p90 | `persistence` med / p90 | `extrapolate_systems` med / p90 | `seasonal` med / p90 | Skill vs CV / Persist | `extrap.` `R67` (cov%) | `extrap.` `R90` (cov%) |
|---:|---:|---:|---:|---:|---:|---:|---:|
| 12 h | `0.21°` / `0.40°` | `0.22°` / `0.40°` | **`0.19°` (`21 km`) / `0.35°` (`39 km`)** | `0.25°` / `0.45°` | `+12.1%` / `+12.5%` | `0.24°` (`66.3%`) | `0.36°` (`90.9%`) |
| 24 h | `0.92°` / `1.72°` | `0.99°` / `1.82°` | **`0.74°` (`83 km`) / `1.38°` (`153 km`)** | `0.95°` / `1.73°` | `+19.5%` / `+25.0%` | `0.96°` (`68.1%`) | `1.38°` (`90.1%`) |
| 48 h | `2.92°` / `5.47°` | `3.17°` / `5.89°` | **`1.97°` (`220 km`) / `3.69°` (`410 km`)** | `2.41°` / `4.46°` | `+32.3%` / `+37.7%` | `2.55°` (`67.2%`) | `3.68°` (`89.9%`) |
| 72 h | `5.22°` / `9.96°` | `5.58°` / `10.52°` | **`3.16°` (`351 km`) / `6.00°` (`667 km`)** | `3.74°` / `7.07°` | `+39.5%` / `+43.5%` | `4.01°` (`66.6%`) | `5.86°` (`89.0%`) |
| 96 h | `7.62°` / `14.90°` | `8.01°` / `15.57°` | **`4.26°` (`473 km`) / `8.39°` (`933 km`)** | `4.93°` / `9.78°` | `+44.1%` / `+46.8%` | `5.50°` (`66.6%`) | `8.19°` (`89.2%`) |
| 120 h | `10.09°` / `19.52°` | `10.31°` / `20.52°` | **`5.47°` (`608 km`) / `10.94°` (`1,216 km`)** | `6.12°` / `12.51°` | `+45.8%` / `+46.9%` | `6.95°` (`65.5%`) | `11.21°` (`90.8%`) |

Early-death contingency (`extrapolate_systems`, years `3–19`): at `120 h`, `5,127` both alive, `1,970` actual dead / forecast alive, `753` actual alive / forecast dead, `5,938` both dead (`7.1%` of actual deaths are mergers). Cones calibrated on years `0–2` generalize cleanly to held-out years `3–19` (`R67` coverage `65.5–68.1%`, `R90` coverage `89.0–90.9%`).

### Landfall, dissipation, colony alerts & stability

[Landfall & dissipation](3d1/landfall_dissipation.csv) · [Colony alerts](3d1/colony_alerts.csv) · [Arrival error by lead](3d1/arrival_error_by_lead.csv) · [Issue stability](3d1/issue_stability.csv) · [Landing outlook](3d1/landing_outlook.csv)

| Method | Landfall CSI (miss / FAR) | Landfall timing MAE / pos med | Diss. MAE (no-merge) / ≤24 h | Det. `r_outer` CSI (FAR) | Lead med (`≥48 h`) | Flip-flop | 12h corr. med / p90 | ≥45° rev. |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| `constant_velocity` | `0.624` (`18.3%` / `27.5%`) | `12.2 h` / `1.16°` | `13.8 h` / `81.6%` | `0.458` (`0.542`) | `42 h` (`49.2%`) | `30.7%` | `1.99°` / `5.96°` | `9.95%` |
| `persistence_steering` | `0.623` (`22.1%` / `24.2%`) | `11.9 h` / `1.14°` | `13.4 h` / `81.3%` | `0.443` (`0.557`) | `54 h` (`54.9%`) | `43.9%` | `2.93°` / `10.46°` | `23.85%` |
| **`extrapolate_systems`** | **`0.721` (`15.6%` / `16.8%`)** | **`10.3 h` / `0.85°`** | **`13.1 h` / `83.0%`** | **`0.664` (`0.336`)** | **`54 h` (`54.9%`)** | **`20.0%`** | **`1.20°` / `2.93°`** | **`3.31%`** |
| `seasonal_climate` *(abl.)* | `0.698` (`17.1%` / `18.4%`) | `12.1 h` / `0.97°` | `14.7 h` / `80.3%` | `0.668` (`0.332`) | `42 h` (`49.2%`) | `9.3%` | `0.96°` / `2.10°` | `0.31%` |

- **Colony hit totals (`12` colonies, `17` held-out years):** `415` actual `r_outer` events and `242` `r_gale` events (`POD = 1.00` for every method across all modes, which is not evidence of skill, see the [review](#claude-review)). `extrapolate_systems` cuts `r_outer` false alarms from `522` (`persistence`) and `491` (`constant_velocity`) down to `210` (`FAR = 0.336`), and cuts `r_gale` FAR from `0.636` / `0.627` to `0.457` (`CSI = 0.543`). Adding the full `R67` cone (`cone67_r_outer`) lifts median lead to `72 h` but increases false alarms to `604` (`FAR = 0.593`, `CSI = 0.407`).
- **Why `seasonal_climate` slightly edges `extrapolate_systems` on `r_outer` flip-flop (`9.3%` vs `20.0%`) and `CSI` (`0.668` vs `0.664`):** it ignores the storm's current wobble, so it moves smoothly along the climatological curve at the cost of much worse short/medium-range track errors (`-15.0%` skill at `12 h`, `-2.5%` at `24 h`, `+17–39%` at `48–120 h`) and shorter warning lead (`42 h` vs `54 h`).
- **Arrival time error (`extrapolate_systems`, `deterministic_r_outer`):** `≤24 h`: MAE `1.0 h` (bias `+0.7 h`); `24–48 h`: MAE `6.7 h` (`+3.4 h`); `48–72 h`: MAE `12.7 h` (`+3.5 h`); `72–96 h`: MAE `14.9 h` (`−2.3 h`); `96–120 h`: MAE `17.4 h` (`−14.2 h`, mostly a scoring effect because forecasts stop at 120 h and late arrivals cannot be counted).

### Recommendation & unreliable lead times

- **Recommended method: `extrapolate_systems`** for all leads `0–120 h` — it beats both `constant_velocity` and `persistence_steering` by `+12%` (`12 h`) to `+47%` (`120 h`) in median track error and reduces colony false alarms by `~38–40%`.
- **Guidance reliability by lead time:**
  - *Later finding: with storms at real widths, only 0–24 h is reliable for a single colony. See [C2b](c2b-starting-strength.md#warnings-are-less-certain-with-narrow-storms).*
  - **0–48 h (reliable strike guidance):** `extrapolate_systems` median error `≤ 1.97°` (`220 km`), `R67 ≤ 2.55°`, arrival MAE `≤ 6.7 h`. Suitable for colony-specific strike warnings and timing.
  - **48–72 h (watch / broad corridor):** median error `3.16°` (`351 km`), `R67 = 4.01°`, `R90 = 5.86°`, arrival MAE `12.7 h`. Useful for general basin watches, **not** precise landfall timing.
  - **72–96 h (outlook only, added in the [review](#claude-review)):** median error reaches `4.26°` by 96 h, arrival MAE `14.9 h`, and about four in ten strike forecasts are false.
  - **96–120 h (unreliable for pinpoint colony alerts):** median error `4.26–5.47°` (`473–608 km`), `R67 = 5.50–6.95°`, `R90 = 8.19–11.21°`, arrival MAE `17.4 h`, and `cone67_r_outer` FAR reaches `0.593`. Display only as a wide probabilistic outlook/cone, not a deterministic colony strike warning.

![Track error, cone coverage, and colony alert skill by lead time](3d1/skill_by_lead.png)

![Successive 12-hour forecast issues on four representative years 3–19 storms](3d1/example_issues.png)

<a id="claude-review"></a>
## Claude Code review · 28 December 2026

The owner approved these corrections before 3D-2. A full rerun reproduced all nine result files byte for byte and the tests passed 6/6. The seasonal fields that forecasts read ahead were identical between years at 400 random samples. Issuing forecasts left the actual tracks unchanged. The scorer changes after registration were limited to the disclosed landfall key and plotting code.

The figures below were calculated from the saved issues after scoring. They are diagnostics, not registered marks. All use years 3–19, the 12 colonies and `extrapolate_systems`.

| Forecast arrival | False `r_outer` strikes | Actual hits that far ahead that were forecast | False `r_gale` strikes |
|---|---:|---:|---:|
| 0–24 h | 6% | 95% | 18% |
| 24–48 h | 22% | 80% | 32% |
| 48–72 h | 33% | 67% | 42% |
| 72–96 h | 42% | 61% | 45% |
| 96–120 h | 45% | 41% | 55% |

- **Hit rate.** An alert counts even when the first one coincides with arrival, so 1.00 is nearly automatic. Of 415 `r_outer` hits, 61 (15%) had under 12 hours' notice. That includes 36 storms that formed already in range.
- **Strike warnings within 48 h.** Per storm and colony, 18% of `r_outer` warnings and 31% of `r_gale` warnings are false. At least 24 hours' notice reaches 72% and 80% of actual hits. "Reliable" describes track error, not certainty of a strike.
- **Use checkpoints.** `reconstruct_storm` in `forecast_3d1.py` is unused and untested. Given the full wake archive it matched 0 of 53 sampled storms and drifted by up to 7.6°, because a storm feels its own wake. 3D-2 and 4A must use `run_actual` order or a derived checkpoint.
