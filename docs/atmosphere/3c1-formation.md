# 3C-1 · Dynamic birthplaces and formation frequency

## Registration · 28 December 2026

Base commit: `ad87e66` (following Antigravity's independent review of 3C in [3c-review.md](3c-review.md)). Offline only — no changes to `src/`, `Mod/`, `tests/`, frozen Phase 1/2/3A/3B/3C modules, `parity-beta*`, RimWorld launches, or remote pushes.

### Pinned inputs

Same 10 SHA-256 inputs pinned in [3b-structure.md](3b-structure.md#pinned-inputs) (three full 590,492-tile TSVs, three `3a/tracks/*.npz`, `rolls.csv`, and three `2b/*.tsv`).

### Candidate pools and eligibility

For each development world (`11-dev`, `11-dev-earth30`, `11-dev-earth40`) on seed `OWN = -1401110502`:
- Match `TileTyphoons.cs` / `reference_3a/Program.cs` geometry: ocean tiles (`O`), `8.0 <= |belt| < 20.0`, `lat * belt > 0`, rounded elevation `<= -50 m`, `open_sea(lon, lat)` (`≤ 2%` land within `2.7°`), and `openness(lon, belt) > 0`.
- Warm requirement uses the unified `2C` sea temperature source (`grid.ocean_frac > 0` and max seasonal `2C` SST `≥ 26.0 °C`).
- Within each `10° × 6°` belt region (`0..143`): keep **all** eligible tiles if `raw_eligible_count ≤ 20`; otherwise retain one eligible tile closest to each `5 × 4` subcell center (`2.0° lon × 1.5° belt`), always including the 1.1 center tile if it is 2C-warm eligible, sorted deterministically by `tile_id`.
- Regions with `raw_eligible_count < 5` or `len(tiles) < 5` are flagged `sparse` and reported separately in `sparse.csv`.
- Stable regional cohorts are the 12 belt sectors `N0..N5` and `S0..S5` (`60°` longitude bins by hemisphere, matching 3C's `regional.csv`).

### Suitability, separated rate, and zero double-counting

At `(region, abs_tick)`, active warm set `C` contains pool tiles with finite unwaked `2C` SST `≥ 26.0 °C`. For each tile in `C`, post-wake state `e_eff = apply_trail_env(e_raw, dT_wake, dq_wake, cfg)` enters **once** (never multiplied by `birth_survival_prob` again):
- `f_sst = (0.0164 + 0.0491 · clip((sst_eff - 26)/6, 0, 1)) / 0.0164` for `sst_eff ≥ 26.0 °C`, else `max(0.05, exp(-0.55 · (26.0 - sst_eff)))` (continuous at `26.0 °C`, non-forbidding).
- `f_pres = clip(1.0 - 0.12 · (p_env_hpa - 1013.25), 0.45, 1.80)` (seasonal background + 2A low `dp_2a`).
- `f_moist = clip((q_env - 0.20) / 0.60, 0.15, 1.25)`.
- `f_shear = 1.0 / (1.0 + (max(0.0, shear_ms - 8.0) / 14.0) ** 2)`.
- `f_dyn = clip(1.0 + 0.30 · clip((vort_env + conv_env) / 0.06, -1.5, 2.0), 0.55, 1.60)`.
- `w_tile = openness · f_sst · f_pres · f_moist · f_shear · f_dyn`.

**Tile-count-invariant regional rate:** `base_rate = 0.0164 · (sum(w_tile for tile in C) / len(pool.tiles))`.
Global cap `scale = min(1.0, 63.0 / E_raw)` uses unwaked annual background expectation across `d = 0..59` at `12:00` with seasonal `p_sfc_rel_hpa` only.

**Deterministic draws:** `opp_id` and `abs_tick` derive from `(world_seed, region, abs_day)` via `blake2b`, independent of tile pool and trail so event identity is preserved across controls. Location selection uses `w_waked / sum(w_waked)` with a separate `loc` draw.

- **`matched_weighted` (`both`):** exact regional wake survival `p_wake = clip(sum(w_waked) / sum(w_unwaked), 0.0125, 1.0)`, so joint selection probability is `w_waked[i] / sum(w_unwaked)`.
- **`dynamic_rate` (`both`):** single opportunity roll `p_opp = min(0.95, scale · base_rate_waked)`, so joint selection probability is `scale · 0.0164 · w_waked[i] / len(pool.tiles)`.
- Both pass `force_birth=True` to `integrate_coupled_with_trail` so the wake is never counted twice.

### Arms, actual-tick day-five rule, and checks

Seven arms over years `−2..2` (scoring years `0–2` plus prior survivors):
1. `1.1` (intact reference benchmark)
2. `fixed_3c_none` and `fixed_3c_both` (must reproduce corrected 3B-2 `coupled.csv` with `0` diff)
3. `matched_weighted_none` and `matched_weighted_both` (same `rolls.csv` opportunities, weighted selection; tracks `warm_center` vs `recovered_cold_center`)
4. `dynamic_rate_none` and `dynamic_rate_both` (separated opportunity chance + weighted selection)

Hard checks:
- `0` invalid births, `0` spacing violations (`< 13.5°`), `0` deposits from blocked/rejected/ended storms.
- `0.0` diff on `fixed_3c_both` vs corrected 3B-2, cold settled-wake rebuild, and year-0 standalone bounded `576 h` look-back rebuild.
- Actual elapsed ticks for day-five eligibility (`elapsed_h >= 120.0 - 1e-9` and exact `start + 120 h` sample).
- All 3A-2/3B movement safeguards: `0` crossings, `0` bad safeguards, peak speed `< 30 m/s`, pooled variety pass (`15–85%` turns, `≥ 6.0°` spread).

Score **once** with no post-hoc retuning, inspect `births_map.png` and `region_zoom.png`, and stop for owner review before handing the birth cohort to `3C-2`.

### Commands

```sh
PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages python3 -B -m unittest -v tools.atmosphere.test_3c1
PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages python3 -B -m tools.atmosphere.run_3c1
```
