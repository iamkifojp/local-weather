# 1T-4 · High-ground pressure gradient, drag, blocking, and mountain-edge trial

## Protocol registered before scoring · 26 December 2026 · Antigravity

**Phase gate.** All earlier stages through `1T-3` are reviewed and complete with no blocking items (`1T-3` independent review recorded in [1t3-mountain-edges.md](1t3-mountain-edges.md#independent-review--26-december-2026--antigravity)). Status only: `1T` terrain choice remains owner-deferred, earlier exceptions and policy skips stand, no open PR, `main` is unpushed, and `parity-beta*` remains sealed.

**Important caveat.** Both halves (West and East) were already inspected during `1T-3`, so neither half is a clean holdout. Results are therefore development evidence only. No parameter search happens after scoring.

### Scope and hard boundaries

- Frozen `O3_soft` (`ocean_1o.py`, `regional_1r5b.py`, `planetary_1p.py`, `model.py`), `1T` terrain off, all `1T-3` scripts and outputs, `src/`, `Mod/`, `tests/`, and `parity-beta*` stay untouched.
- Zero new downloads, zero game launches, zero gameplay changes, no general freeze, and no `1E` work.
- All outputs go under `.local/atmosphere/1t4/` via `tools/atmosphere/run_1t4.py` and `tools/atmosphere/view_1t4.py`.

### Stage A · Cause separation & elevation/coast controls

On unchanged `O3_soft` fields (against `2.5°` full-season ERA5), compare:
- `O3` (`p_sfc`, `r_sfc`), `lower_pressure` (`p_low`, `r_sfc`), `hypsometric_only` (`p_sfc + α_low·t_low_s`, `r_sfc`), `non_hypsometric` (`p_low - α_low·t_low_s`, `r_sfc`), `lower_drag` (`p_sfc`, `r_low`), `full_lower` (`p_low`, `r_low`), `grad_z_3layer` (`G(z)` `750 → 2250 → 10000 m`, `r_sfc`), and `scalar_Pz_pitfall` (`∇P(z)` demonstrating why blending scalar pressure before taking the gradient creates spurious slope forces).
- Report similarity, RMSE, speed ratio, **pairwise-matched** and common moving direction medians, and distinct cell-dates across all edges, `< 1000 m`, `> 1500 m`, inland (`land_frac > 0.95`) vs coastal (`land_frac ≤ 0.95`), and named ranges.
- Output elevation-matched controls (`< 500 m`, `500–1500 m`, `> 1500 m`) across `open`, `hill edge`, `mountain edge`, and `mountainous`.

### Stage B · Land-only high-ground rule (`mountain_1t4.py`)

**Key equation.** Interpolate the horizontal **pressure gradient** (never scalar pressure prior to differentiation) toward lower/upper model levels as a function of `land_elev_m`, strictly weighted by `land_frac` (identically `0.0` on pure ocean cells):

```text
w_low = land_frac * clip((z - z0) / (z_low - z0), 0, 1)
w_upp = land_frac * clip((z - z_low) / (10000 - z_low), 0, 1)   [if use_upper]
G(z)  = grad(P_sfc) + w_low * (grad(P_low) - grad(P_sfc)) + w_upp * (grad(P_upp) - grad(P_low))
```

No slowing term is included in any candidate family (only in the `slow_only` control). High-ground elevation-drag relief removes `elev_drag_removed * land_frac * clip((z - z_gate) / 500, 0, 1) * smooth(r_sfc_elev_coeff * elev_norm)` strictly on land with floor `R_SFC_OCEAN`.

**Families:**
- `slow_only`: control (`z0 = inf`, `slowing = 0.75`, land-only)
- `pressure_2layer`: `(z0, z_low) ∈ {(300, 1500), (500, 2000), (750, 2250), (1000, 2500)}`, `use_upper = False`
- `pressure_3layer`: same `(z0, z_low)` with `use_upper = True`
- `pressure_3layer_drag`: `(z0, z_low) ∈ {(500, 2000), (750, 2250), (1000, 2500)}`, `use_upper = True`, `elev_drag_removed ∈ {0.5, 1.0}`

**Selection and validation:** Choose by **maximum vector similarity** (not RMSE) on `(mountain edge | mountainous)` in the fit mask, across `registered` (West → East), `reverse` (East → West), `pooled`, and **Leave-One-Range-Out (LORO)** across all 16 named ranges with `≥ 50` edge tiles.

**Pass marks (must pass in BOTH `registered` and `reverse` splits):**
1. Higher vector similarity on unseen mountain edges than both `O3` and `slow_only`, with a `5°` block bootstrap 95% CI for `sim(C) - sim(O3)` strictly above zero (`2,000` draws, seed `13`).
2. Lower pairwise-matched median direction error (`cand` & `O3` both moving; never truncated by `slow_only`).
3. Pairwise-matched direction error `≤ O3` in every season (`5, 20, 35, 50`) over unseen edges, and `≤ O3` in Rockies Day 20 / Himalaya Day 20 when in the test half.
4. Higher similarity than `O3` in `≥ 2/3` of named test ranges (`≥ 50` edge tiles).
5. All 14 inherited atmospheric checks (including 3 Planetsmith dev worlds).

Prefer the simplest passing family within `0.005` similarity of best. If none passes automatically, take the highest pooled-similarity family forward as `best_diagnostic` for Stages C–E without freezing anything.

### Stage C · Upstream blocking hypothesis

On top of both `O3` and the Stage B winner/`best_diagnostic`, test downwind-barrier blocking:
- Slope-only controls: `slope_land_35`, `slope_land_70` (`reach_deg = 0.0`, `beta ∈ {0.35, 0.70}`, `land_only = True`)
- Upstream land-only: `up25_land_35`, `up25_land_70`, `up50_land_35`, `up50_land_70` (`reach_deg ∈ {2.5, 5.0}`)
- Upstream coastal: `up25_coast_35`, `up50_coast_35` (`land_only = False`, checked against ocean caps)

Score windward / lee / along-slope edges (from observed broad wind) against both `2.5°` and `0.25°` ERA5, plus New Zealand, Southern Andes (`33°S`), and Rockies. Pass mark: strictly improves windward direction over both base and slope-only control without breaking Stage B or inherited checks.

### Stage D · Local surface rule last (unchanged coefficients)

Apply `terrain_1t3.LADDER["surface"]` (no aloft terms) with the unchanged Stage 1 coefficients from `.local/atmosphere/1t3/results.json`. Score against `0.25°` fine ERA5 on **pairwise-matched** moving samples (`cand` vs `O3`) alongside calm-forecast RMSE.

### Stage E · Inherited checks & cap allowances

Run all 14 inherited checks on `off`, `slow_only`, each pooled-selected high-ground family, and the best slope/upstream-blocking options. Report both **exact current caps** (`Arabian Sea DJF sfc ≤ 20.34°`, `North Atlantic DJF sfc ≤ 18.06°`) and the **unapproved `+0.5°` allowance** (`20.84°`, `18.56°`), labelling any candidate that needs it as `conditional`.

## Results · 26 December 2026

**Pre-registration and execution.** Registered at `48031d7`. Two bug fixes were committed before any completed score: `caabe7d` fixed pure-ocean clamping drift from Fourier smoothing in `mountain_1t4.py`, and `c03ee02` passed the `jets` table to the conditional check evaluator in `run_1t4.py`. `python3 -B -m tools.atmosphere.run_1t4` then ran once cleanly (`manifest.json` commit `c03ee02`, `11` output files), followed by `python3 -B -m tools.atmosphere.view_1t4` (`sections.svg` and `sections_data.csv`, `165` rows). `O3` control parity (`verify_control`), identity parity (`1e-12`), and **exact `0.0` pure-ocean delta** for every land-only high-ground option all passed.

**Verdict.** No family passed the registered selection rule (`high_ground_choice = null`). The owner accepted the misses and retained the pooled diagnostic `p3d_1000_2500_e5` (e5) as the tentative broad wind candidate. It passed all 14 inherited checks at the exact caps. Both geographical halves had already informed development. See the [independent review](#codex-review) for the limits on interpretation.

### Stage A · Plain answer on pressure vs. drag

Above 1,500 m, O3 has 2,771 moving tile-dates across 292 cell-dates. Each variant uses its own overlap with O3 for direction. The gradient variant has 2,706 pairs across 288 cell-dates. All eight variants share 2,498 moving tile-dates. Su denotes Day 20.

| Variant | `edges > 1,500 m` sim / dir (Su) | `edges < 1,000 m` sim / dir | Rockies sim / dir (Su) | Himalaya sim / dir (Su) | Speed ratio (`> 1,500 m`) |
|---|---:|---:|---:|---:|---:|
| `O3` (`p_sfc`, `r_sfc`) | `0.356` / `52.6°` (`42.8°`) | `0.628` / `31.2°` | `0.610` / `48.9°` (`80.9°`) | `0.221` / `53.4°` (`21.6°`) | `1.76` |
| `lower_pressure` (`p_low`, `r_sfc`) | `0.452` / `31.6°` (`46.2°`) | `0.525` / `36.6°` | `0.688` / `29.5°` (`59.7°`) | `0.531` / `27.9°` (`19.1°`) | `1.76` |
| └─ `hypsometric_only` | `0.443` / `37.3°` (`43.0°`) | `0.568` / `34.4°` | `0.675` / `37.6°` (`62.7°`) | `0.486` / `33.6°` (`20.5°`) | `2.03` |
| └─ `non_hypsometric` | `0.376` / `44.1°` (`44.9°`) | `0.610` / `33.0°` | `0.648` / `41.1°` (`82.1°`) | `0.270` / `42.2°` (`20.6°`) | `1.42` |
| `lower_drag` (`p_sfc`, `r_low`) | `0.368` / `35.7°` (**`73.4°`**) | **`0.636`** / `25.1°` | `0.647` / `26.2°` (**`112.9°`**) | `0.344` / `23.6°` (**`57.6°`**) | `2.98` |
| `full_lower` (`p_low`, `r_low`) | `0.483` / `26.9°` (**`64.2°`**) | `0.573` / `28.4°` | `0.676` / `15.3°` (**`91.5°`**) | `0.603` / `12.2°` (**`55.0°`**) | `2.81` |
| **`grad_z_3layer` (`G(z)`)** | **`0.489`** / **`30.8°`** (`43.0°`) | `0.627` / `31.4°` | **`0.697`** / `32.3°` (**`61.9°`**) | **`0.669`** / `22.5°` (**`15.6°`**) | `1.75` |
| `scalar_Pz_pitfall` (`∇P(z)`) | `0.038` / `69.2°` (`102.0°`) | `0.386` / `48.0°` | `0.481` / `44.2°` (`122.3°`) | `0.080` / `32.6°` (`42.3°`) | `2.51` |

- **High-ground error is chiefly missing hypsometric thermal wind aloft (`+α_low·t_low_s`), not sea-level drag.** Swapping `p_low` (or interpolating horizontal pressure **gradients** `G(z)` up through `p_low` and `p_upp`) delivers almost the entire similarity gain on `> 1,500 m` terrain (`0.356 → 0.489`) and **improves** summer in the Rockies (`80.9° → 61.9°`) and Himalaya (`21.6° → 15.6°`) while changing similarity little below 1,000 m (`0.628 → 0.627`).
- **Dropping drag to `r_low` causes the summer regressions.** It rotates winds closer to geostrophic, destroying cross-isobar inflow into summer heat lows (`Rockies: 80.9° → 112.9°`, `Himalaya: 21.6° → 57.6°`, `edges > 1,500 m: 42.8° → 73.4°`) and inflating speed to `2.98×` ERA5.
- **Never differentiate a blended scalar pressure field `P(z)`.** `scalar_Pz_pitfall` adds a spurious `(P_low - P_sfc)∇w` force along slopes, collapsing similarity from `0.564` to `0.248` (`0.038` above `1,500 m`). Always interpolate the horizontal gradients `G(z)`.

### Elevation-matched controls & coastal vs. inland split

| Band | Group | Tiles | Inland frac | `broad_sim` | `amp` / `pat` MSE | `local` MSE | `O3 / truth` | `broad_dir` |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| `< 500 m` | open | 44,908 | 0.76 | `+0.578` | `0.78 / 2.03` | `0.12` | `1.12` | `27.2°` |
| `< 500 m` | mountain edge | 2,074 | 0.11 | `+0.654` | `2.81 / 2.60` | `1.63` | `3.07` | `31.2°` |
| `500–1,500 m` | open | 7,380 | 0.99 | `+0.511` | `0.92 / 1.98` | `0.16` | `1.01` | `44.6°` |
| `500–1,500 m` | mountain edge | 4,430 | 0.56 | `+0.520` | `1.68 / 1.03` | `0.65` | `1.96` | `35.7°` |
| `> 1,500 m` | open | 256 | 0.99 | **`-0.010`** | `2.03 / 6.47` | `0.77` | `0.39` | **`98.9°`** |
| `> 1,500 m` | hill edge | 609 | 0.95 | `+0.181` | `1.32 / 2.10` | `1.00` | `0.74` | `66.1°` |
| `> 1,500 m` | mountain edge | 2,870 | 0.91 | `+0.356` | `1.30 / 0.65` | `0.58` | `1.39` | `52.6°` |

The broad error grows with **elevation** across all land groups (plateaus included), while the `local` MSE and `O3 / truth` speed excess concentrate in **coastal** cells (`< 500 m` mountain edges are only `11%` inland, `local = 1.63 m²/s²`, `O3 / truth = 3.07`).

### Stage B · Land-only high-ground rule (`registered`, `reverse`, `pooled`, `LORO`)

The drag family selected full relief (e10) when fitted in the West and half relief (e5) when fitted in the East or pooled. Both use 1,000 and 2,500 m. The registered row therefore evaluates e10 in the East. The pooled row evaluates e5 on its fit data.

| Split | Family (option) | `sim` (`O3 → cand`, `slow_only`) | 95% block CI | Pairwise dir (`O3 → cand`, `n`) | Ranges | Seasons | Passed |
|---|---|---:|---:|---:|---:|---:|---|
| registered | `pressure_2layer` (`p2_1000_2500`) | `0.6049 → 0.6214` (`0.6319`) | `+0.0070..+0.0285` | `34.07° → 30.99°` (`7,250`) | `5/8` | miss (`20, 35`) | No |
| registered | `pressure_3layer` (`p3_1000_2500`) | `0.6049 → 0.6277` (`0.6319`) | `+0.0098..+0.0397` | `34.34° → 29.73°` (`7,296`) | `5/8` | **all ok** | No |
| registered | `pressure_3layer_drag` (`e10`) | `0.6049 → 0.6279` (`0.6319`) | `+0.0090..+0.0423` | `34.39° → 28.83°` (`7,307`) | **`6/8`** | miss (`20`, Him `23.7°`) | No |
| reverse | `pressure_2layer` (`p2_750_2250`) | `0.5017 → 0.5028` (`0.5094`) | `-0.0092..+0.0123` | `40.69° → 37.23°` (`6,250`) | `3/8` | miss (`20`) | No |
| reverse | `pressure_3layer` (`p3_750_2250`) | `0.5017 → 0.5030` (`0.5094`) | `-0.0091..+0.0127` | `40.69° → 37.21°` (`6,250`) | `3/8` | miss (`20`) | No |
| reverse | `pressure_3layer_drag` (`e5`) | `0.5017 → 0.5065` (`0.5094`) | `-0.0030..+0.0147` | `40.64° → 37.37°` (`6,280`) | `5/8` | **all ok** | No |
| pooled | `pressure_3layer_drag` (`e5`) | `0.5642 → 0.5804` (`0.5841`) | `+0.0075..+0.0270` | `37.09° → 32.92°` (`13,583`) | **`11/16`** | **all ok** | No (`sim < slow`) |

- **Leave-One-Range-Out (LORO):** `pressure_2layer` `10/16`, `pressure_3layer` `10/16`, **`pressure_3layer_drag` `11/16`** under the registered strict greater-than comparison. Tian Shan and Altai selected e10, the other 15 folds e5. Japan and Korea counts as a win by only 1.11 × 10⁻¹⁶, effectively a tie. That leaves ten gains beyond roundoff. The five `pressure_3layer_drag` misses are `Caucasus and Anatolia (-0.0161)`, `East Africa (-0.0050)`, `Atlas (-0.0021)`, `Northern Andes (-0.0075)`, and `New Zealand (+0.0000)`.
- **Seasonal check on pooled `p3d_1000_2500_e5`:** Day 20 is effectively flat (0.00285° improvement) and the other three dates improve (`5: 39.68° → 36.83°`, `20: 33.65° → 33.64°`, `35: 38.10° → 32.45°`, `50: 36.77° → 29.57°`), including **Rockies summer (`80.06° → 68.54°`, `n = 291`)** and **Himalaya summer (`21.65° → 19.82°`, `n = 67`)**.
- **Slowing control.** In `high_ground.csv`, pooled O3 and slow-only errors are 36.43° and 36.41° on 13,245 pairs. Damping varies by grid cell, so it can change the sampled direction slightly after interpolation. Its similarity advantage over e5 is 0.0037. The 37.09° O3 median belongs to the separate e5 comparison.

### Stage C · Upstream blocking

Every tested blocking option on e5 worsened pooled windward direction at both resolutions. Each row below uses its own matched windward observations from `blocking.csv`. The file’s similarity and RMSE columns cover the whole geographic sample across positions, so they cannot measure windward performance.

| Option on e5 | Broad base → option | Pairs | Fine base → option | Pairs |
|---|---:|---:|---:|---:|
| `slope_land_35` | 31.49° → 32.24° | 5,133 | 45.43° → 46.81° | 3,778 |
| `up50_land_35` | 31.43° → 31.61° | 5,146 | 45.20° → 45.50° | 3,812 |

For `up50_land_35` the fine windward errors were unchanged in New Zealand (34.93°, 27 pairs), worse in the Southern Andes (50.46° → 50.79°, 777) and worse in the Rockies (38.30° → 38.49°, 191).

### Stage D · Fine mountain edges and the local surface rule

Vector similarity and RMSE use all tile-dates in each half of `end_to_end.csv`. The local rule uses the original 1T-3 surface coefficients. Only the local coefficients vary by split here. Both halves use pooled e5.

| Test half | O3 similarity | e5 | e5 + local | O3 + local | RMSE in m/s, O3 / e5 / e5 + local / calm |
|---|---:|---:|---:|---:|---:|
| Registered (East) | 0.3224 | 0.3905 | 0.4060 | 0.3291 | 2.194 / 2.114 / 1.811 / 1.075 |
| Reverse (West) | 0.3213 | 0.3318 | 0.3479 | 0.3367 | 1.831 / 1.813 / 1.559 / 1.102 |

Run `python3 -B -m tools.atmosphere.report_1t4` from the project root to verify the 11 saved output hashes and reconstruct the counts below from cached Earth inputs. The original positional rows store zero as a placeholder for cell-dates and repeat the whole split’s tile count. Use this table for positional coverage.

Each row uses one common direction sample. The two-value rows compare O3 / e5. Three-value rows compare O3 / e5 / e5 + local against fine ERA5. Reference calm means below 1 m/s. Model calm counts remaining tile-dates with any compared model below 0.3 m/s. These two counts plus moving equal total tile-dates. Cells count distinct 2.5° cell-date pairs among moving samples. A tile can change position by season.

| Sample | Tiles | Tile-dates | Reference calm | Model calm | Moving | Cells | Median errors |
|---|---:|---:|---:|---:|---:|---:|---|
| Broad pooled | 9,374 | 37,496 | 23,553 | 360 | 13,583 | 1,712 | 37.09° / 32.92° |
| Fine registered | 5,270 | 21,080 | 14,297 | 369 | 6,414 | 1,074 | 55.02° / 39.24° |
| registered all | 5,270 | 21,080 | 14,297 | 489 | 6,294 | 1,064 | 53.76° / 38.94° / 37.11° |
| registered inland | 3,442 | 13,768 | 9,380 | 440 | 3,948 | 605 | 72.41° / 45.94° / 42.57° |
| registered coastal | 1,828 | 7,312 | 4,917 | 49 | 2,346 | 540 | 31.79° / 30.86° / 31.52° |
| registered windward | 3,393 | 7,573 | 5,318 | 222 | 2,033 | 580 | 56.28° / 44.46° / 47.26° |
| registered lee | 2,711 | 5,787 | 3,586 | 125 | 2,076 | 547 | 48.75° / 29.98° / 26.75° |
| registered along | 3,588 | 7,720 | 5,393 | 142 | 2,185 | 722 | 56.15° / 43.76° / 42.08° |
| Fine reverse | 4,104 | 16,416 | 11,302 | 177 | 4,937 | 964 | 44.84° / 42.05° |
| reverse all | 4,104 | 16,416 | 11,302 | 318 | 4,796 | 949 | 44.44° / 41.67° / 39.14° |
| reverse inland | 1,876 | 7,504 | 5,088 | 126 | 2,290 | 437 | 40.75° / 35.04° / 33.00° |
| reverse coastal | 2,228 | 8,912 | 6,214 | 192 | 2,506 | 626 | 49.50° / 49.20° / 46.12° |
| reverse windward | 2,607 | 5,924 | 4,186 | 82 | 1,656 | 449 | 46.86° / 46.31° / 49.83° |
| reverse lee | 2,083 | 4,470 | 2,833 | 105 | 1,532 | 486 | 40.41° / 35.10° / 31.72° |
| reverse along | 2,919 | 6,022 | 4,283 | 131 | 1,608 | 609 | 45.91° / 44.53° / 39.62° |

On matched samples the local rule improves inland and lee direction in both halves. Windward error rises by 2.80° in the East and 3.52° in the West. The eastern coastal median also worsens slightly. The local rule stays outside the freeze.

### Stage E · All 14 inherited atmospheric checks

Every single candidate tested passed **14/14 checks at the exact current caps** — the `+0.5°` allowance is **not needed**:

| Candidate | Exact 14/14 | Arabian Sea DJF sfc (`≤ 20.34°`) | North Atlantic DJF sfc (`≤ 18.06°`) | Max false jet (`≤ 5 m/s`) |
|---|---:|---:|---:|---:|
| `off` (`O3_soft`) | **True** | `20.3362°` | `18.0584°` | `4.839` |
| `slow_only` | **True** | `20.3362°` | `18.0584°` | `4.839` |
| `pressure_2layer` (`p2_1000_2500`) | **True** | `20.3362°` | `18.0584°` | `4.839` |
| `pressure_3layer` (`p3_1000_2500`) | **True** | `20.3362°` | `18.0584°` | `4.839` |
| **`pressure_3layer_drag` (`p3d_1000_2500_e5`)** | **True** | **`20.3362°`** | **`18.0584°`** | **`4.839`** |
| `best + slope_land_35` | **True** | `20.3244°` | `18.0584°` | `4.839` |
| `best + up50_land_35` | **True** | `20.3138°` | `18.0584°` | `4.839` |
| `best + up50_coast_35` | **True** | `20.1302°` | `17.9967°` | `4.839` |

Zero non-finite values, zero seam flags, and identical `dev_belts` checks across all three Planetsmith dev worlds (`11-dev`, `earth30`, `earth40`).

<a id="codex-review"></a>
### Independent review by Codex · 26 December 2026

I support retaining e5 for confirmation. Interpolating pressure gradients accounts for most of the high-ground gain. Substituting lower-layer drag worsens summer direction. Half relief retains the pooled summer gains in the Rockies and Himalaya, although the Rockies still have 68.54° median error. Keep blocking off and defer local effects to Phase 4B.

**Owner accepted the missed selection criteria on 26 December.** Both fitted choices lost to slowing on similarity. Registered e10 also regressed on Day 20 overall and in the Himalaya. Reverse e5 won 5/8 ranges and its 95% interval included zero (−0.0030 to +0.0147). Pooled e5 lost to slowing too. The owner retained the tentative freeze with these misses recorded. The automatic verdict and exact caps stand.

**Speed remains unresolved.** Pooled broad mountain-edge vector RMSE in m/s is 1.754 for O3, 1.723 for e5, 1.524 for slowing and 1.379 for calm. Seasonal vectors cannot establish daily wind strength. Keep gameplay speed calibration open. Require 1E confirmation and Gate A before detailed Phase 2 planning.

The review checked the registered protocol, scored source at `c03ee02`, saved tables and all 11 output hashes. The reporting supplement preserves the original files. It corrects the reverse comparison, separates positional direction from whole-sample similarity, and replaces differences between unmatched medians with common-sample comparisons.

<a id="claude-review"></a>
### Independent review by Claude Code · 26 December 2026

**Verdict. Keep e5 and confirm the freeze for 1E. No 1T-5.** I agree with Codex. I reviewed the original report before reading Codex's review. The registered equations match the code, the 11 saved hashes match, and Codex's 15 matched rows reproduce exactly. The corrected West row (0.3213 and 0.3318) now agrees with `end_to_end.csv`.

The checks below were made after scoring, so they explain the result and select nothing. Rerun them with `python3 -B -m tools.atmosphere.review_1t4`. All use broad ERA5 at mountain edges.

**The gain belongs to very high ground.** It comes mainly from the Himalaya and the Rockies, the two ranges that prompted the hypothesis. They rest on 64 and 99 cell-dates.

| Mountain edges | Tiles | Similarity, O3 → e5 | 95% interval of the change | Direction, O3 → e5 |
|---|---:|---:|---:|---:|
| All | 9,374 | 0.5642 → 0.5804 | +0.0075 to +0.0270 | 37.1° → 32.9° |
| Without Rockies and Himalaya | 7,846 | 0.5715 → 0.5721 | −0.0048 to +0.0056 | 35.2° → 34.8° |
| Below 1,000 m | 4,342 (46%) | 0.6283 → 0.6276 | −0.0015 to −0.0002 | 31.2° → 31.3° |
| 1,000–1,500 m | 2,162 (23%) | 0.4242 → 0.4127 | −0.0212 to −0.0007 | 45.2° → 44.2° |
| 1,500–2,500 m | 1,786 (19%) | 0.3928 → 0.4319 | −0.0033 to +0.0887 | 52.8° → 39.9° |
| Above 2,500 m | 1,084 (12%) | 0.2836 → 0.6055 | +0.2049 to +0.4470 | 50.8° → 22.4° |

**Additions to the accepted misses**

- The registered row scores e10 in the East. The frozen e5 also misses summer there (33.67° → 33.99°), though it passes direction and ranges.
- In the West without the Rockies, similarity falls slightly (0.4893 → 0.4846).
- Half drag relief is not shown to improve on `p3_1000_2500`, the same rule without it (0.5800 against 0.5804, interval −0.0008 to +0.0016). Keep e5 because it avoids a small pooled summer loss. Do not cite the relief as a proven effect.
- The 14 inherited checks show that this land rule does no harm elsewhere. They do not measure mountain accuracy.

**In its favour.** At equal speeds, e5's directions beat slow-only in both halves (East +0.0047 to +0.0143, West +0.0015 to +0.0111). Its loss to that control reflects wind strength, not worse direction.

**What 1E can settle.** The reserved worlds have no observed winds. 1E can confirm stability, planetary behaviour and cost, but not mountain accuracy. That stays supported by Earth development data only. Two inherited results sit close to their limits on development worlds: the false jet (4.84 of 5 m/s) and the 850 hPa ocean belt away from monsoon coasts (9.14° of 10°). If a reserved world exceeds either, report it to the owner without retuning.

**Carry to Phase 4B.** Mountain edges below 1,500 m, windward direction and wind strength remain open.

### Owner decision · 26 December 2026

The owner approved a **tentative freeze** on **`P3_belts + U2_broad + O3_soft + p3d_1000_2500_e5`** as the Phase 1 broad-circulation candidate, pinned at commit `4d0fffc` (scored code commit `c03ee02`):

- **High-ground layer:** `tools/atmosphere/mountain_1t4.py`, `HighGroundOption(name="p3d_1000_2500_e5", z0_m=1000.0, z_low_m=2500.0, use_upper=True, elev_drag_removed=0.5, slowing=0.0)` over frozen `O3_soft` (`ocean_1o.LADDER[3]`) / `U2_broad` (`regional_1r5b.LADDER[1]`) / `P3_belts` (`planetary_1p.LADDER[3]`).
- **Dropped / deferred:** `1T` deflection/shelter remain **off**. `1T-4` upstream blocking is **dropped**. Tile-scale local wind modifiers (`1T-3` Stage 1) are **deferred** to Phase 4B (not part of the frozen candidate).
- **Gate before `1E`.** Codex and [Claude Code](#claude-review) reviews complete. Both support the freeze. The owner has since added the [1T-5 ice-sheet rule](1t5-ice-sheets.md#owner-decision--26-december-2026) to the tentative freeze. Its Codex review and final owner confirmation remain pending. Keep `parity-beta*` sealed.
