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
