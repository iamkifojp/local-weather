# 3B-2 · Storm Trail (Cold Wake and Drying)

## Registration · 28 December 2026

Base: accepted **3B-1** (`525bb84`). Approved by the owner on 28 December 2026. Leave `tools/atmosphere/structure_3b.py`, `tools/atmosphere/run_3b.py`, `src/`, `Mod/`, `tests/`, `tools/atmosphere/reference_3a/`, frozen Phase 1/2/3A modules, and `parity-beta*` untouched. No RimWorld launch or remote push.

### Pinned inputs

Same 10 SHA-256 inputs pinned in [3b-structure.md](3b-structure.md#pinned-inputs) (three full TSVs, three `3a/tracks/*.npz`, `rolls.csv`, and three `2b/*.tsv`).

### Literature basis

- **Cold wake amplitude & slow-storm dwell:** Price (1981), *J. Phys. Oceanogr.*; Lloyd & Vecchi (2011), *J. Climate* — peak SST cooling `~1–5 °C`, strongly amplified by intensity and slow translation speed (wind-driven vertical mixing).
- **Ocean recovery timescale:** Dare & McBride (2011), *Mon. Weather Rev.*; Mei & Pasquero (2013), *J. Climate* — e-folding recovery typically `~5–10` days (`τ_sea = 8.0 days = 192 h` chosen here; `< 5%` at `24 days`).
- **Atmospheric drying recovery:** faster boundary-layer moistening (`τ_moist = 2.5 days = 60 h`; `< 5%` at `7.5 days`).

### Exact wake, look-back & birth equations

- **Bounded look-back:** `LOOKBACK_H = 576 h` (`24 days` = `3 × τ_sea`). Any prior segment older than `576 h` contributes strictly `0.0`. Late year `-1` storms with `end_tick > -576 h` are included so year `0` queries see prior-year wakes identically to a continuous run.
- **Self-exclusion:** only distinct earlier settled storms (`other_id != self_id`, `0 < query_tick − seg_tick ≤ 576 h`) contribute.
- **Per-segment deposit** (for `land < 0.8`, `v_trans_ms = hypot(u, v)`):
  - **Sea cooling:**
    - `slow_factor = clip(5.0 / max(v_trans_ms, 2.0), 0.55, 2.2)`
    - `dT_0 = clip(2.8 · (max(0, v_max − 10) / 35) ** 1.8 · slow_factor · (1 − land), 0.0, 5.5)` °C (`≈ 0.06 °C` newborn at `14 m/s`, `0.61 °C` at `25 m/s`, `2.80 °C` at `45 m/s`).
    - `w_sea = clip(0.55 · r_outer, 1.5, 4.5)` deg; Gaussian `exp(−0.5 · (dist / w_sea)²)` for `dist ≤ 2.5 · w_sea`, strictly `0` beyond.
    - Recovery `exp(−dt_h / 192.0)`. Max over each prior storm's segments; sum across distinct prior storms capped at `6.0 °C`.
  - **Air drying:**
    - `dq_0 = clip(0.24 · (max(0, v_max − 10) / 35) ** 1.2 · (1 − 0.5 · land), 0.0, 0.32)` (`≈ 0.018` at `14 m/s`, `0.087` at `25 m/s`, `0.24` at `45 m/s`).
    - `w_moist = clip(0.70 · r_outer, 2.0, 5.5)` deg; Gaussian `exp(−0.5 · (dist / w_moist)²)` for `dist ≤ 2.5 · w_moist`, strictly `0` beyond.
    - Recovery `exp(−dt_h / 60.0)`. Max over each prior storm's segments; sum across distinct prior storms capped at `0.40`.
- **No double-counting environmental update:**
  - If `sea_trail` and `isfinite(sst_base)`: `sst_eff = sst_base − dT_wake`, and thermodynamic moisture supply adjusts cleanly via the existing `structure_3b` SST factor:
    `q_therm = q_base · (clip((sst_eff − 12) / 14, 0.25, 1) / clip((sst_base − 12) / 14, 0.25, 1))`.
  - If `moisture_trail`: `q_eff = clip(q_therm · (1 − dq_wake), 0.05, 1.0)`.
- **Non-forbidding deterministic birth suppression:**
  - `f_sea`: using `base_c = 0.0164 + 0.0491 · clip((sst_base − 26) / 6, 0, 1)`; if `sst_eff ≥ 26`: `clip(c_eff / base_c, 0.15, 1.0)`, else `max(0.05, 0.15 · exp(−0.45 · (26 − sst_eff)))`.
  - `f_moist = clip(1.0 − 1.5 · dq_wake, 0.25, 1.0)`.
  - `p_keep = f_sea · f_moist` (always `≥ 0.0125 > 0`, never forbids a birth).
  - Deterministic draw `u = _seeded_unit(world_seed, storm_id, "trail_birth")`; birth survives iff `u < p_keep`. Prevented births deposit no wake.

### Arms & required checks

Arms: `none` (control), `sea_only`, `moisture_only`, `both`.

1. **Test A (matched settled paths, years −1..2, scoring years 0..2):**
   - `none` must reproduce 3B-1 peak `V_max` / `ΔP` within `< 1e−12`.
   - Report births kept/prevented, wake-crossing count (`max dT_wake > 0.05 °C` or `max dq_wake > 0.005`), peak `V_max` and `ΔP` lost (overall mean, wake-crossing mean, max), consecutive birth gaps (same source tile and within `≤ 5°`: min, p10, median in days).
   - **Year-boundary equivalence:** re-run year `0` alone with only late year `-1` storms inside the `24-day` look-back (`end_tick > -576 h`) and require `0.0` diff against the continuous year `-1..2` run.
   - **Cost:** measure bounded `24-day` look-back vs unbounded full-history scan (µs/query and total ms).
2. **Test B (coupled-steering sanity check on `both`, world seed settled calendar):**
   - Require `0` equator crossings, `0` invalid/land-gain steps, peak speed `< 30 m/s`, and `3/3` pooled variety.

### Outputs & run command

- Raw outputs & `manifest.json`: `.local/atmosphere/3b2/`
- Published tables & plot: `docs/atmosphere/3b2/{summary,worlds,gaps,coupled,cost}.csv` and `trail.svg`.

```sh
PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages python3 -B -m unittest -v tools.atmosphere.test_3b2
PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages python3 -B -m tools.atmosphere.run_3b2
```
