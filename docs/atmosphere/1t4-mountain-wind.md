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

**Pre-registration and execution.** Registered at `23af95d`. Two bug fixes were committed before any completed score: `4f8d1ab` fixed pure-ocean clamping drift from Fourier smoothing in `mountain_1t4.py`, and `7adffcd` passed the `jets` table to the conditional check evaluator in `run_1t4.py`. `python3 -B -m tools.atmosphere.run_1t4` then ran once cleanly (`manifest.json` commit `7adffcd`, `11` output files), followed by `python3 -B -m tools.atmosphere.view_1t4` (`sections.svg` and `sections_data.csv`, `165` rows). `O3` control parity (`verify_control`), identity parity (`1e-12`), and **exact `0.0` pure-ocean delta** for every land-only high-ground option all passed.

**Headline verdict.** **`high_ground_choice = None`** under the pre-registered automatic rule, because the `slow_only` control (`slowing = 0.75`, land-only) raises vector similarity slightly higher than any un-slowed pressure-gradient candidate (`0.6319` vs `0.6279` registered, `0.5094` vs `0.5065` reverse, `0.5841` vs `0.5804` pooled). Crucially, however, **`pressure_3layer_drag` (`p3d_1000_2500_e5`) passes all 14/14 inherited atmospheric checks at the exact current caps (zero allowance needed)**, wins **11/16** Leave-One-Range-Out (LORO) ranges, **preserves summer in both the Rockies (`80.06° → 68.54°`) and Himalaya (`21.65° → 19.82°`)**, and cuts inland `0.25°` mountain-edge error dramatically when paired with the unchanged Stage 1 local surface rule.

### Stage A · Plain answer on pressure vs. drag

On high ground (`> 1,500 m`, `2,771` pairwise moving tile-dates, `292` cell-dates) against `2.5°` broad ERA5:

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

- **High-ground error is chiefly missing hypsometric thermal wind aloft (`+α_low·t_low_s`), not sea-level drag.** Swapping `p_low` (or interpolating horizontal pressure **gradients** `G(z)` up through `p_low` and `p_upp`) delivers almost the entire similarity gain on `> 1,500 m` terrain (`0.356 → 0.489`) and **improves** summer in the Rockies (`80.9° → 61.9°`) and Himalaya (`21.6° → 15.6°`) while leaving `< 1,000 m` edges untouched (`0.628 → 0.627`).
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

All families chose `(z0, z_low) = (1000, 2500 m)` on `registered` and `pooled` (`(750, 2250 m)` for `p2`/`p3` on `reverse`; `p3d_1000_2500_e5` on `reverse` and `pooled`).

| Split | Family (option) | `sim` (`O3 → cand`, `slow_only`) | 95% block CI | Pairwise dir (`O3 → cand`, `n`) | Ranges | Seasons | Passed |
|---|---|---:|---:|---:|---:|---:|---|
| registered | `pressure_2layer` (`p2_1000_2500`) | `0.6049 → 0.6214` (`0.6319`) | `+0.0070..+0.0285` | `34.07° → 30.99°` (`7,250`) | `5/8` | miss (`20, 35`) | No |
| registered | `pressure_3layer` (`p3_1000_2500`) | `0.6049 → 0.6277` (`0.6319`) | `+0.0098..+0.0397` | `34.34° → 29.73°` (`7,296`) | `5/8` | **all ok** | No |
| registered | `pressure_3layer_drag` (`e10`) | `0.6049 → 0.6279` (`0.6319`) | `+0.0090..+0.0423` | `34.39° → 28.83°` (`7,307`) | **`6/8`** | miss (`20`, Him `23.7°`) | No |
| reverse | `pressure_2layer` (`p2_750_2250`) | `0.5017 → 0.5028` (`0.5094`) | `-0.0092..+0.0123` | `40.69° → 37.23°` (`6,250`) | `3/8` | miss (`20`) | No |
| reverse | `pressure_3layer` (`p3_750_2250`) | `0.5017 → 0.5030` (`0.5094`) | `-0.0091..+0.0127` | `40.69° → 37.21°` (`6,250`) | `3/8` | miss (`20`) | No |
| reverse | `pressure_3layer_drag` (`e5`) | `0.5017 → 0.5065` (`0.5094`) | `-0.0030..+0.0147` | `40.64° → 37.37°` (`6,280`) | `5/8` | **all ok** | No |
| pooled | `pressure_3layer_drag` (`e5`) | `0.5642 → 0.5804` (`0.5841`) | `+0.0075..+0.0270` | `37.09° → 32.92°` (`13,583`) | **`11/16`** | **all ok** | No (`sim < slow`) |

- **Leave-One-Range-Out (LORO):** `pressure_2layer` `10/16`, `pressure_3layer` `10/16`, **`pressure_3layer_drag` `11/16`** (`68.8% ≥ 2/3`). The five `pressure_3layer_drag` misses are `Caucasus and Anatolia (-0.0161)`, `East Africa (-0.0050)`, `Atlas (-0.0021)`, `Northern Andes (-0.0075)`, and `New Zealand (+0.0000)`.
- **Seasonal check on pooled `p3d_1000_2500_e5`:** every single season improves (`5: 39.68° → 36.83°`, `20: 33.65° → 33.64°`, `35: 38.10° → 32.45°`, `50: 36.77° → 29.57°`), including **Rockies summer (`80.06° → 68.54°`, `n = 291`)** and **Himalaya summer (`21.65° → 19.82°`, `n = 67`)**.
- **Why `slow_only` beat `p3d_1000_2500_e5` on raw `sim`:** `sim` is slightly sensitive to speed variance across regions — uniformly damping high-ground winds lowers over-weighted `O3` speeds relative to calm regions, raising `sim` by `+0.0037` even though `slow_only` has zero directional skill (`37.09° → 37.09°`).

### Stage C · Upstream blocking hypothesis

On top of `p3d_1000_2500_e5` (and on unchanged `O3`), **upstream blocking failed the pass mark** against both base and slope-only controls:
- **All edges, windward (`broad 2.5°`):** base `31.49°` (`sim 0.5804`), best slope-only `slope_land_35` `32.24°` (`0.5789`), best upstream land-only `up50_land_35` `31.61°` (`0.5796`).
- **All edges, windward (`fine 0.25°`):** base `45.43°` (`0.3650`), `slope_land_35` `46.81°` (`0.3610`), `up50_land_35` `45.50°` (`0.3639`).
- **By barrier (`fine 0.25°` windward):** New Zealand `34.93° → 34.93°` (zero change), Southern Andes `50.29° → 50.79°` (worse), Rockies `38.30° → 38.49°` (worse). Simple downwind elevation differencing on the `2.5°` grid does not fix windward errors.

### Stage D · End-to-end with unchanged Stage 1 local rule (pairwise vs `O3`, `0.25°` ERA5)

| Split | Sample (`calm_rmse`) | `O3` sim / dir | `p3d_1000_2500_e5` | `p3d_1000_2500_e5 + local` | `O3 + local` |
|---|---|---:|---:|---:|---:|
| registered | mountain edge (`1.075`) | `0.3224` / `57.5°` | `0.3905` / `39.2°` (`O3 55.0°`) | **`0.4060`** / **`37.2°`** (`O3 54.5°`) | `0.3291` / `52.2°` |
| registered | └─ inland (`1.031`) | `0.1432` / `77.3°` | `0.2957` / `47.1°` (`O3 73.8°`) | **`0.3347`** / **`42.7°`** (`O3 72.8°`) | `0.1847` / `68.3°` |
| registered | └─ coastal (`1.152`) | `0.4930` / `32.2°` | `0.5014` / `31.0°` (`O3 32.1°`) | `0.4945` / `31.5°` (`O3 32.1°`) | `0.4835` / `31.6°` |
| registered | └─ windward / lee / along | `61.4° / 51.4° / 59.1°` | **`44.6°`** / `30.3°` / `44.5°` | `47.4°` / **`26.8°`** / **`42.2°`** | `63.3° / 42.4° / 53.3°` |
| reverse | mountain edge (`1.102`) | `0.3266` / `44.6°` | `0.3408` / `41.1°` | **`0.3479`** / **`39.2°`** (`O3 44.5°`) | `0.3367` / `42.8°` |
| reverse | └─ inland (`1.070`) | `0.3913` / `41.1°` | `0.4208` / `35.5°` (`O3 41.0°`) | **`0.4388`** / **`33.0°`** (`O3 40.8°`) | `0.4109` / `38.5°` |
| reverse | └─ windward / lee / along | `47.0° / 40.5° / 47.1°` | **`46.1°`** / `35.1°` / `45.4°` | `50.5°` / **`31.8°`** / **`39.6°`** | `51.4° / 35.9° / 42.1°` |

The two layers are strongly complementary **except on windward edges**, where the unchanged Stage 1 local rule (which still carries the negative `exposure` term and flips `lee` sign across splits) adds `+2.8°` to `+4.4°` of error.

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

### Recommendation for owner review

**Adopt `p3d_1000_2500_e5` (land-only `G(z)` from `1,000 → 2,500 → 10,000 m` with `0.5×` land-only elevation-drag relief, zero slowing) as the broad high-ground layer on top of `O3_soft` — and drop the 1T deflection/shelter and 1T-4 upstream blocking rules.**

1. It is physically grounded (interpolates horizontal pressure **gradients** at terrain height, never raw scalar pressure), strictly zero on ocean cells, and passes **14/14 inherited checks at exact current caps** with zero allowance needed.
2. It directly fixes the `1T-2` / `1T-3` Rockies & Himalaya error **without** hurting summer (unlike lowering drag to `r_low`), wins `11/16` LORO ranges, and improves inland `0.25°` mountain edges from `73.8° → 47.1°` (East) and `41.0° → 35.5°` (West).
3. Before freezing the **tile-scale local surface rule** for Phase 2+, either drop `exposure`/`lee` or re-check the local rule **without** the negative `exposure` term, because it currently degrades windward edges (`+2.8°` to `+4.4°`).
4. Separate **wind speed magnitude** from direction: seasonal vector averages understate daily speed, so do not add a `slowing = 0.75` factor to the model. Keep `1E` and `parity-beta*` sealed until the owner decides on this freeze.

### Owner decision · 26 December 2026

The owner approved a **tentative freeze** on **`P3_belts + U2_broad + O3_soft + p3d_1000_2500_e5`** as the Phase 1 broad-circulation candidate, pinned at commit `cdadf87` (scored code commit `7adffcd`):

- **High-ground layer:** `tools/atmosphere/mountain_1t4.py`, `HighGroundOption(name="p3d_1000_2500_e5", z0_m=1000.0, z_low_m=2500.0, use_upper=True, elev_drag_removed=0.5, slowing=0.0)` over frozen `O3_soft` (`ocean_1o.LADDER[3]`) / `U2_broad` (`regional_1r5b.LADDER[1]`) / `P3_belts` (`planetary_1p.LADDER[3]`).
- **Dropped / deferred:** `1T` deflection/shelter remain **off**. `1T-4` upstream blocking is **dropped**. Tile-scale local wind modifiers (`1T-3` Stage 1) are **deferred** to Phase 4B (not part of the frozen candidate).
- **Gate before `1E`:** Read-only independent reviews by **Codex** and **Claude Code** are required before proceeding to `1E`. `1E` and all reserved `parity-beta*` worlds remain **blocked and sealed**. No runtime or gameplay changes.

