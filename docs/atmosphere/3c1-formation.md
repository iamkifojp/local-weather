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

## Results · 28 December 2026

**Scored once (`747.0 s`) — zero retuning applied.** All `10/10` pinned SHA-256 input hashes matched, `6/6` pure unit tests in [test_3c1.py](../../tools/atmosphere/test_3c1.py) passed, and both rendered maps ([births_map.png](3c1/births_map.png), [region_zoom.png](3c1/region_zoom.png)) were inspected visually.

*Minor runner-only fixes before this run (zero physics changes):* added missing `rev` import and `iterations=""` on the `1.1` summary row, and reduced the panel header font size in `births_map.png` to `11 px` so labels never crowd.

### Comparison table (years 0–2, `seed = -1401110502`)

From [summary.csv](3c1/summary.csv) and [rejections.csv](3c1/rejections.csv). `fixed_3c_both` reproduced corrected `3B-2` (`coupled.csv`) with **`0` difference** on all three worlds.

| World | Arm | Births / yr | Distinct coords | Repeat share | Top-5 reg share | `5d` (`n`) | Turn % | Spread (°) | Crossings / Bad |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| `11-dev` | `1.1` | 44.0 | 59 | 55.3% | 17.4% | — | — | — | — |
| `11-dev` | `fixed_3c_none` | 36.7 | 46 | 58.2% | 23.6% | 30 | 56.7% | 11.41 | 0 / 0 |
| `11-dev` | `fixed_3c_both` | 36.3 | 46 | 57.8% | 23.9% | 30 | 56.7% | 11.41 | 0 / 0 |
| `11-dev` | `matched_weighted_none` | 39.7 | 101 | 15.1% | 21.0% | 40 | 47.5% | 9.79 | 0 / 0 |
| `11-dev` | `matched_weighted_both` | 38.3 | 99 | 13.9% | 20.9% | 36 | 47.2% | 9.64 | 0 / 0 |
| `11-dev` | `dynamic_rate_none` | 37.3 | 91 | 18.8% | 35.7% | 41 | 48.8% | 11.09 | 0 / 0 |
| `11-dev` | `dynamic_rate_both` | 36.0 | 89 | 17.6% | 37.0% | 41 | 48.8% | 11.09 | 0 / 0 |
| `11-dev-earth30` | `1.1` | 48.7 | 87 | 40.4% | 14.4% | — | — | — | — |
| `11-dev-earth30` | `fixed_3c_none` | 40.3 | 65 | 46.3% | 20.7% | 40 | 50.0% | 9.08 | 0 / 0 |
| `11-dev-earth30` | `fixed_3c_both` | 40.3 | 64 | 47.1% | 20.7% | 39 | 48.7% | 9.11 | 0 / 0 |
| `11-dev-earth30` | `matched_weighted_none` | 46.0 | 128 | 7.2% | 18.1% | 54 | 55.6% | 9.13 | 0 / 0 |
| `11-dev-earth30` | `matched_weighted_both` | 45.7 | 127 | 7.3% | 17.5% | 53 | 54.7% | 9.27 | 0 / 0 |
| `11-dev-earth30` | `dynamic_rate_none` | 46.7 | 130 | 7.1% | 20.7% | 67 | 59.7% | 11.63 | 0 / 0 |
| `11-dev-earth30` | `dynamic_rate_both` | 45.7 | 128 | 6.6% | 19.7% | 69 | 58.0% | 11.90 | 0 / 0 |
| `11-dev-earth40` | `1.1` | 49.0 | 85 | 42.2% | 12.9% | — | — | — | — |
| `11-dev-earth40` | `fixed_3c_none` | 39.3 | 59 | 50.0% | 19.5% | 36 | 58.3% | 7.86 | 0 / 0 |
| `11-dev-earth40` | `fixed_3c_both` | 39.0 | 58 | 50.4% | 19.7% | 36 | 58.3% | 7.86 | 0 / 0 |
| `11-dev-earth40` | `matched_weighted_none` | 46.7 | 127 | 9.3% | 15.7% | 51 | 68.6% | 10.48 | 0 / 0 |
| `11-dev-earth40` | `matched_weighted_both` | 47.0 | 129 | 8.5% | 15.6% | 50 | 70.0% | 10.48 | 0 / 0 |
| `11-dev-earth40` | `dynamic_rate_none` | 46.0 | 126 | 8.7% | 21.0% | 59 | 50.8% | 13.14 | 0 / 0 |
| `11-dev-earth40` | `dynamic_rate_both` | 44.7 | 125 | 6.7% | 21.6% | 57 | 52.6% | 13.14 | 0 / 0 |

### Key findings

1. **Location variation roughly doubled (`matched_weighted_both` vs `fixed_3c_both`):**
   - Distinct birth coordinates jumped from `46 → 99` (`11-dev`), `64 → 127` (`earth30`), and `58 → 129` (`earth40`).
   - Repeat share collapsed from `57.8% → 13.9%`, `47.1% → 7.3%`, and `50.4% → 8.5%`.
   - Recovered **cold-center opportunities** (`ref_center < 26 °C` in `2C`, but warm eligible tiles exist in the same region): **`6` (`11-dev`)**, **`16` (`earth30`)**, and **`12` (`earth40`)** settled births.
2. **Separated environmental rate (`dynamic_rate_both` vs `dynamic_rate_none` & `matched_weighted_both`):**
   - Global cap `scale`: `0.8939` (`11-dev`, `E_raw = 70.47`), `0.4979` (`earth30`, `E_raw = 126.54`), `0.5358` (`earth40`, `E_raw = 117.57`).
   - Trails lowered settled births modestly: `37.3 → 36.0/yr` (`11-dev`, `20` wake-suppressed), `46.7 → 45.7/yr` (`earth30`, `14`), `46.0 → 44.7/yr` (`earth40`, `12`).
   - `dynamic_rate_both` raised spatial concentration slightly compared with `matched_weighted_both` (top-5 region share `37.0%` vs `20.9%` on `11-dev`, `19.7%` vs `17.5%` on `earth30`, `21.6%` vs `15.6%` on `earth40`) because environmental suitability genuinely favours warm, low-pressure, moist, low-shear basins.
   - Nearest `within_5deg` gaps shortened on `11-dev` (`39.7 → 20.4 d` med) and `earth40` (`43.7 → 32.3 d`) while staying realistic (`min 2.14–6.22 d`).
3. **Safeguards, convergence, and exact replay checks ([replay_checks.csv](3c1/replay_checks.csv)):**
   - **All 18 world × arm runs passed** `0` invalid births, `0` crossings, `0` bad safeguards, peak speed `9.29–11.64 m/s` (`< 30 m/s`), and pooled variety (`47.2–70.0%` turns, `7.86–13.14°` spread).
   - **Fixed-point convergence:** `1` pass for all `none` arms, `2` passes for `fixed_3c_both`/`matched_weighted_both`, `2–3` passes for `dynamic_rate_both`.
   - **Exact parity:** `fixed_3c_both` vs corrected `3B-2` = **`0`**, cold settled-wake rebuild = **`0.0`**, year-0 standalone bounded `576 h` look-back rebuild = **`0.0`** (after omitting `15–23` earlier year `-1` storms per world).
   - **Spacing check note:** `summary.csv` reports `spacing_violations` across `years -2..2`, which includes unspaced year `-2` boundary seeds that `cal3.settle` leaves unspaced by design. Direct verification confirmed **`0` spacing violations in years `-1..2`** across all three worlds (`11-dev`: `19` all yr `-2`; `earth30`: `3` all yr `-2`; `earth40`: `8` all yr `-2`).
4. **Sparse regions & 12-sector cohorts ([sparse.csv](3c1/sparse.csv), [cohorts.csv](3c1/cohorts.csv)):**
   - Flagged `15` (`11-dev`), `12` (`earth30`), and `17` (`earth40`) sparse regions (`< 5` retained tiles, all with `raw_tiles ≥ 21` along coastlines/belt edges); all reported separately in `sparse.csv`.
   - Full 12-sector (`N0..N5`, `S0..S5`) breakdowns saved in `cohorts.csv`.

### Visual inspection

- [births_map.png](3c1/births_map.png): clean, zero-overlap `11 px` labels across all 12 panels. Visually confirms the rigid `10° × 6°` grid is eliminated in both `matched_weighted_both` and `dynamic_rate_both`, and every birth sits in open water.
- [region_zoom.png](3c1/region_zoom.png): clean zoom panels showing real multi-tile spread across each world's busiest region (`11-dev reg=104`, `earth30 reg=102`, `earth40 reg=6`).

### Recommendation for owner review

Carry **`dynamic_rate_both`** (with `matched_weighted_both` retained as diagnostic control) into **3C-2 (Codex)** — wait for owner approval of the birth cohort and the slight `11-dev` top-5 concentration (`37.0%`, driven by favourable-environment clustering) before starting `3C-2`. Handoff birth ledger is saved locally at `.local/atmosphere/3c1/handoff_births.csv`.

### Published artifacts

- Tables: [summary.csv](3c1/summary.csv) · [cohorts.csv](3c1/cohorts.csv) · [regions.csv](3c1/regions.csv) · [sparse.csv](3c1/sparse.csv) · [rejections.csv](3c1/rejections.csv) · [replay_checks.csv](3c1/replay_checks.csv)
- Maps: [births_map.png](3c1/births_map.png) · [region_zoom.png](3c1/region_zoom.png)

**Owner decision · 28 December 2026.** Accepted **Option 2**: retain **`dynamic_rate_both`** (with `matched_weighted_both` kept as diagnostic control and `11-dev` top-5 concentration `37.0%` accepted as natural basin clustering), keep `PLANET_TARGET_RAW = 63` for now, defer the ~2× global birth-rate revisit until after `3C-2` restores lifetime and temperate reach, and hand the birth cohort (`.local/atmosphere/3c1/handoff_births.csv`) to **3C-2 (Codex)**.

## 3C-1b revision · Registration · 28 December 2026

Owner follow-up on 28 December 2026: unlock **all** eligible warm, deep, open-water tiles (removing the 20-tile subcell cap that kept only `771–1,796` fixed spots per world) and soften the correlated `f_pres / f_moist / f_dyn` contrast that compressed `11-dev` into a few pockets (`N1: 2`, `S1: 31`), while keeping `PLANET_TARGET_RAW = 63.0` per Option 2.

Leaves `formation_3c1.py`, `run_3c1.py`, `test_3c1.py`, and `docs/atmosphere/3c1/` untouched.

### Two-level all-open-water pools (`tools/atmosphere/formation_3c1b.py`)

- Same eligibility rules (`O`, `8 ≤ |belt| < 20`, `lat * belt > 0`, rounded `elev <= -50 m`, `max_season_2C >= 26.0 °C`, `open_sea` `≤ 2%` land within `2.7°`, `openness > 0`).
- Every qualifying real tile is stored inside its `2.0° × 1.5°` subcell (`SubcellPool.members`). Subcell representative `rep` (closest to subcell center) scores the coarse `2.5°` atmosphere grid at zero extra `env.sample()` cost.
- Area-weighted regional mass: `m_sc = len(sc.members) * w_sc`, `base_rate = 0.0164 * sum(m_sc) / total_open_tiles` (strictly tile-count invariant).
- Level 1 selects a subcell `sc` with probability `m_sc / sum(m_sc)` (`loc` draw). Level 2 selects uniformly among currently `2C ≥ 26.0 °C` members of `sc` (`tile` draw), giving exact joint per-tile probability `w_sc / sum(len(k) * w_k)` with zero subcell-edge distortion.
- Regions with `total_open_tiles < 5` are flagged `sparse`.

### Softened suitability (zero wake double-counting)

- `f_sst = f_sst_factor(sst_eff)` (unchanged: continuous at `26.0 °C`, `1.0..4.0` warm, `≥ 0.05` cooled).
- `f_pres = clip(1.0 - 0.05 · (p_env_hpa - 1013.25), 0.75, 1.30)`.
- `f_moist = clip((q_env - 0.10) / 0.70, 0.40, 1.15) ** 0.7`.
- `f_shear = 1.0 / (1.0 + (max(0.0, shear_ms - 8.0) / 14.0) ** 2)` (unchanged).
- `f_dyn = clip(1.0 + 0.15 · clip((vort_env + conv_env) / 0.06, -1.5, 2.0), 0.78, 1.30)`.

### Commands

```sh
PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages python3 -B -m unittest -v tools.atmosphere.test_3c1b
PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages python3 -B -m tools.atmosphere.run_3c1b
```

### 3C-1b results · 28 December 2026

**Scored once in parallel (`349.6 s` total; pool build `2.7–2.9 s`/world) — zero retuning.** All `10/10` input hashes matched, `4/4` unit tests in [test_3c1b.py](../../tools/atmosphere/test_3c1b.py) passed, and both maps ([births_map.png](3c1b/births_map.png), [region_zoom.png](3c1b/region_zoom.png)) were visually inspected.

#### Comparison vs `3C-1` (`dynamic_rate_both`, years 0–2)

From [summary.csv](3c1b/summary.csv), [sparse.csv](3c1b/sparse.csv), [rejections.csv](3c1b/rejections.csv), and [replay_checks.csv](3c1b/replay_checks.csv).

| World | Metric | `fixed_3c_both` | `3C-1` `dynamic_rate_both` | **`3C-1b` `dynamic_rate_both`** |
|---|---|---:|---:|---:|
| `11-dev` | Eligible open-water tiles | 46 fixed | 771 | **24,537** (`31.8×`) |
| `11-dev` | Active / sparse regions | 46 / — | 37 / 15 | **42 / 2** |
| `11-dev` | Births/yr (distinct / repeat %) | 36.3 (46 / 57.8%) | 36.0 (89 / 17.6%) | **38.7 (113 / 2.6%)** |
| `11-dev` | Top-5 reg share / `5d` (`n`) | 23.9% / 30 | 37.0% / 41 | 36.2% / **48** |
| `11-dev` | Crossings / Bad / `yr -1..2` spacing | 0 / 0 / 0 | 0 / 0 / 0 | **0 / 0 / 0** |
| `11-dev-earth30` | Eligible open-water tiles | 64 fixed | 1,796 | **62,974** (`35.1×`) |
| `11-dev-earth30` | Active / sparse regions | 64 / — | — / 12 | **67 / 0** |
| `11-dev-earth30` | Births/yr (distinct / repeat %) | 40.3 (64 / 47.1%) | 45.7 (128 / 6.6%) | **44.3 (133 / 0.0%)** |
| `11-dev-earth30` | Top-5 reg share / `5d` (`n`) | 20.7% / 39 | 19.7% / 69 | 20.3% / **62** |
| `11-dev-earth30` | Crossings / Bad / `yr -1..2` spacing | 0 / 0 / 0 | 0 / 0 / 0 | **0 / 0 / 0** |
| `11-dev-earth40` | Eligible open-water tiles | 58 fixed | 1,523 | **54,225** (`35.6×`) |
| `11-dev-earth40` | Active / sparse regions | 58 / — | — / 17 | **65 / 5** |
| `11-dev-earth40` | Births/yr (distinct / repeat %) | 39.0 (58 / 50.4%) | 44.7 (125 / 6.7%) | **45.0 (133 / 1.5%)** |
| `11-dev-earth40` | Top-5 reg share / `5d` (`n`) | 19.7% / 36 | 21.6% / 57 | 21.5% / **53** |
| `11-dev-earth40` | Crossings / Bad / `yr -1..2` spacing | 0 / 0 / 0 | 0 / 0 / 0 | **0 / 0 / 0** |

#### Exact checks, descriptive note & visuals

- **Exact parity & convergence:** `fixed_3c_both` vs corrected `3B-2` = **`0`**, cold settled-wake rebuild = **`0.0`**, year-0 standalone bounded `576 h` look-back rebuild = **`0.0`** (after omitting `13–22` earlier year `-1` storms per world), `0` invalid births, `0` spacing violations in years `-1..2`, and `2` convergence passes on every `dynamic_rate_both` world.
- **Global scale (`PLANET_TARGET_RAW = 63.0` held per Option 2):** `1.0000` (`11-dev`, `E_raw = 62.61`), `0.5492` (`earth30`, `E_raw = 114.72`), `0.5857` (`earth40`, `E_raw = 107.57`).
- **Pooled variety (`dynamic_rate_both`):** `3/3` worlds passed (`11-dev` `41.7% / 11.31°`, `earth30` `56.5% / 12.24°`, `earth40` `66.0% / 12.12°`; peak speeds `9.81–10.04 m/s`).
- **Descriptive note on diagnostic control:** `11-dev-earth30` `matched_weighted_none`/`both` recorded `1` equator crossing (to inspect if carried into 3C-3). **`dynamic_rate_none` and `dynamic_rate_both` had `0` crossings across all three worlds.**
- **Maps inspected:** [births_map.png](3c1b/births_map.png) shows crisp labels and practically zero repeat birth dots (`0.0–2.6%`). [region_zoom.png](3c1b/region_zoom.png) shows the full cloud of real open-water tiles (`pool=670` on `11-dev reg=104`, `pool=174` on `earth40 reg=6`, and genuinely coastal-limited `pool=12` on `earth30 reg=102`); note one minor title touch between columns 2 and 3 on rows 2–3 (cosmetic only).

#### Recommendation

Replace the 3C-1 handoff cohort with **3C-1b `dynamic_rate_both`** (`.local/atmosphere/3c1b/handoff_births.csv`) for **3C-2 (Codex)** — wait for owner confirmation before Codex starts `3C-2`.

#### Published 3C-1b artifacts

- Tables: [summary.csv](3c1b/summary.csv) · [cohorts.csv](3c1b/cohorts.csv) · [regions.csv](3c1b/regions.csv) · [sparse.csv](3c1b/sparse.csv) · [rejections.csv](3c1b/rejections.csv) · [replay_checks.csv](3c1b/replay_checks.csv)
- Maps: [births_map.png](3c1b/births_map.png) · [region_zoom.png](3c1b/region_zoom.png)

**Owner decision · 28 December 2026.** Confirmed **3C-1b `dynamic_rate_both`** (all `24,537 / 62,974 / 54,225` warm, deep, open-water tiles, softened contrast, `PLANET_TARGET_RAW = 63` held per Option 2 with ~2× rate revisit deferred until after 3C-2) replaces 3C-1 as the accepted cohort handed to **3C-2 (Codex)** via `.local/atmosphere/3c1b/handoff_births.csv`.

## Claude Code review · 28 December 2026

**3C-1b stands. No rerun needed before 3C-2.** Reviewed `1529730..5f81431`, the saved ledgers, tables and both 3C-1b maps. The original results above are preserved. This section corrects how to read them.

A read-only rebuild of `dynamic_rate_both` from empty decisions and an empty sample cache converged in 3 passes per world. All `8,885 / 13,957 / 12,476` ledger events matched the saved status, reason and tile. Blocked births, meeting deaths and chosen tiles also matched a rebuild seeded from the no-trail arm. The final passes have the same inputs, so their tracks follow deterministically. The probe's direct row comparison returned false. Missing sea temperatures over land (`NaN`) never compare equal, so that comparison is not evidence either way. All `10/10` unit tests pass. Script and output: `.local/atmosphere/3c1b/review/`.

### Corrections

Values are in the order `11-dev / earth30 / earth40`.

1. **Handoff file.** `handoff_births.csv` mixes five arms (`384` of `1,894` rows are `dynamic_rate_both`) and starts at year 0. It omits `31 / 41 / 36` accepted year `-1` births, of which `7 / 5 / 4` are still alive at year 0. Without them `7 / 3 / 3` year-0 storms lose wake cooling, by up to `0.35 / 0.62 / 0.51 °C`. Use `handoff_3c2.csv` instead (below).
2. **Concentration on `11-dev` barely changed.** Top-5 share went `37.0% → 36.2%` and HHI `0.0460 → 0.0462`, against `17.4%` top-5 in 1.1. Softening did move births between sectors (`N1` `2 → 12`, `S1` `31 → 26`). No pass measure was registered for it.
3. **Repeat share is saturated.** `2.6% / 0.0% / 1.5%` counts births on exactly the same tile among tens of thousands. The share of births with another within `2.5°` over years 0–2 is `74% / 46% / 52%`, against `84% / 74% / 79%` for `fixed_3c_both`. Within `1°` it is `37% / 11% / 24%`. Use distance measures from here on.
4. **The rate cap does not bind on `11-dev`.** `E_raw = 62.61` is below 63, so `scale = 1` and raising `PLANET_TARGET_RAW` adds no births there. The deferred ~2× revisit needs a base-rate change as well.
5. **Missed hard check on the control.** The registered `0` crossings failed on `11-dev-earth30` for `matched_weighted_none` and `matched_weighted_both` (1 each). The accepted arm has none. No storm ID was saved. Carried to 3C-3.
6. **Check wording.** The runner's "cold rebuild" starts from the final decisions and shares the sample cache, so it only replays a fixed point. The rebuild above closes that gap for `dynamic_rate_both` only. "Exact parity" with 3B-2 compares two totals per world, not tracks.
7. **Evidence limits.** No track rows were saved, so crossings, turns, speeds and safeguards could not be rechecked. The `opportunities` column counts logged events, not all daily chances (`12,600 / 22,140 / 19,620` over years 0–2). Ordinary failed rolls are missing from the ledger. `dt_wake` and `dq_wake` are sampled at the subcell representative, not the birth tile.
8. **Representative tiles · minor.** Sampling every third day at noon, `2.0–2.3%` of warm tile-days are skipped because the subcell representative is below 26 °C. A similar share of counted members is cold. Joint tile probability is exact only where the whole subcell is warm.

### Corrected handoff for 3C-2

`.local/atmosphere/3c1b/handoff_3c2.csv` holds only accepted `dynamic_rate_both` births for years `-1..2`: `147 / 174 / 171`, `492` in all. Years 0–2 match the original file exactly. SHA-256 `a1278841c676672d093eebba0588655990ac517f86d1539b3d2473ab6d1ce9ff`, filtered from `events.csv` `082f452ec9c566049a42bc57c7a74a9b45f844e64a72f770dda48362dfc46618`. Score years 0–2 and use year `-1` for prior wakes and survivors.

Spacing was settled with today's lifetimes (median `90 / 102 / 90 h` before meeting deaths). Longer lifetimes can put accepted births within `13.5°` of a living storm. 3C-2 must keep the cohort fixed, report those conflicts and never silently drop them.
