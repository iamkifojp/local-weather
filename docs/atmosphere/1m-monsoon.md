# Stage 1M · Monsoon experiments

25 December 2026 · Antigravity (substituting for Codex) · **No candidate passed all pre-registered marks — awaiting owner decision**

## Targeted revision · 25 December 2026

Owner approved all three review fixes within 1M. Keep the original run in `.local/atmosphere/1m/`. Write the revision to `.local/atmosphere/1m-v2/`.

- Repeat the same five candidates and all original marks from `d3ecc34`. Only M3 and M4 change equations (v2). Compute the zonal water mean from `t_water` weighted by `1 - land_frac`, including lakes as in 1A. Keep the 20% fallback blend, all coefficients, dates, masks and calm rules.
- Score only 1B for acceptance. Substitute seasonal ERA5 temperature on land only, ocean only, and all tiles separately. Leave lakes at 1B in both isolated controls. Report South Asian errors and turns alongside the original controls. Do not tune against them.
- Render M4 explicitly and hash each map. Preserve the simplest-passing selection rule. Stop before 1D.

## Original experiment · 3d57ae5

No pre-registered candidate passed every pass mark simultaneously, so **no candidate is frozen** and Stage 1D waits for the owner's decision. Protocol and candidate settings were committed at `d3ecc34` before any ERA5 scoring. `M0_baseline` reproduced Stage 1C's `unchanged_run.npz` with `max_diff = 0.00e+00`, and `model.py`/`contract.py` remain byte-identical to `0fb0ab1`.

**Closest scientific result: `M4_combo` (`1m-combo-v1`).** It achieves the full seasonal monsoon reversal across South Asia, **both** independent check regions (`West Africa` and `Northern Australia` → `scope = general`), Japan (`0.7°` winter surface error, `92.8°` seasonal turning), the Siberian High (`+18.9` vs `+16.2` ERA5) and Aleutian Low (`−10.7` vs `−11.1`), and passes all three Planetsmith dev worlds. It misses only three narrow thresholds:

- Arabian Sea 850 hPa JJA error: **`49.0°`** (limit `≤ 45°`, missed by `4.0°`).
- Mark 2 non-regression (2 of 144 cells): `Japan lower day 35` stayed `agrees` (`1.8° → 15.9°`, `+14.2°` vs `+10°` limit) and `Northern Australia surface day 35` slipped `0.2°` into `partial` (`41.9° → 45.2°`).
- Mark 2 SLP correlation: day 5 **`−0.034`** and day 20 **`−0.036`** (limit `≥ −0.02`), while day 35 (**`+0.096`**) and day 50 (**`+0.157`**) improved strongly.

**Important input caveat (`observed_temperature`).** When all 1B temperatures are replaced with ERA5 2 m air temperatures, **every** candidate (including `M4_combo`) reverts to reversed South Asia summer winds (`150.8°` Arabian Sea, `171.9°` India) and misses Northern Australia (`169.9°`). This joint substitution cannot distinguish land from ocean effects.

## Pre-registered candidates (frozen at `d3ecc34`)

All rules are global with zero region-specific settings. Implementation lives in [monsoon.py](../../tools/atmosphere/monsoon.py).

| Candidate | Revision | Cause | Key parameters (all others at `1a-baseline-v1` defaults) |
|---|---|---|---|
| `M0_baseline` | `1a-baseline-v1` | Control | Unchanged Stage 1A baseline |
| `M1_belt` | `1m-belt-v1` | 1 · Belt weakening & local shift | `belt_weaken_t_c = 4.0`, `belt_shift_max_deg = 12.0`, `belt_shift_t_c = 6.0`, `land_sigma_deg = 6.0` |
| `M2_bent` | `1m-bent-v1` | 2 · Bent belts for Earth | `use_planetsmith_land_track = True` (deterministic port of Planetsmith `StormTrackPass` + `StormTrack.AddLandWaves`, omitting random free waves) |
| `M3_heat` | `1m-heat-v1` | 3 · Stronger, less smoothed heating | `thermal_pressure_coeff = 1.20`, `thermal_sigma_deg = 4.5`, `use_ocean_ref = True` (water-mean reference, blended to zonal mean below 20% water fraction) |
| `M4_combo` | `1m-combo-v1` | Single combination (1 + 3) | `belt_weaken_t_c = 6.0`, `belt_shift_max_deg = 6.0`, `belt_shift_t_c = 6.0`, `land_sigma_deg = 6.0`, `thermal_pressure_coeff = 0.95`, `thermal_sigma_deg = 5.0`, `use_ocean_ref = True` |

## Master pass/fail table (1B inputs)

Pass marks follow [IMPLEMENTATION_PLAN.md §5](../../IMPLEMENTATION_PLAN.md#atmosphere-1m) using Stage 1C's protocol, dates, heights, masks and calm rules.

| Candidate | All pass? | M1 · South Asia JJA & turn | Arab sfc / low / turn | India sfc / low / turn | M2 · Non-reg (viol. / min Δr) | M3 · Scope (WA turn / d20, NA turn / d50) | M4 · Dev worlds (max Δsfc / Δlow / seams) |
|---|---|---|---|---|---|---|---|
| `M0_baseline` | No | FAIL | `174.5° / 170.9° / 12.9°` | `176.1° / 167.3° / 14.6°` | PASS (`0 / 0.000`) | regional (`100.9° / 63.6°`, `0.6° / 162.3°`) | PASS (`0.00° / 0.00° / 0`) |
| `M1_belt` | No | FAIL | `147.5° / 172.6° / 50.8°` | `76.9° / 174.6° / 122.6°` | PASS (`0 / +0.014`) | regional (`153.1° / 13.7°`, `calm / calm`) | PASS (`+5.14° / +8.10° / 0`) |
| `M2_bent` | No | FAIL | `170.0° / 179.4° / 24.4°` | `164.3° / 177.2° / 29.4°` | FAIL (`10 / −0.007`) | regional (`128.1° / 39.9°`, `0.1° / 163.1°`) | PASS (`0.00° / 0.00° / 0`) |
| `M3_heat` | No | FAIL | `37.3° / 82.5° / 160.5°` | `49.9° / 66.1° / 150.4°` | FAIL (`3 / −0.055`) | **general** (`164.9° / 0.0°`, `178.7° / 15.5°`) | PASS (`+7.38° / +8.70° / 0`) |
| `M4_combo` | No | FAIL (by 4° low) | **`32.2°`** / `49.0°` / **`165.9°`** | **`36.9° / 39.8° / 163.2°`** | FAIL (`2 / −0.036`) | **general** (`165.1° / 0.5°`, `178.5° / 15.3°`) | PASS (`+6.88° / +8.29° / 0`) |

### Observed-temperature control (ERA5 2 m air, side-by-side)

| Candidate | Arab sfc / low / turn | India sfc / low / turn | WA turn / d20 | NA turn / d50 | Scope |
|---|---|---|---|---|---|
| `M0_baseline` | `176.8° / 173.3° / 19.1°` | `167.6° / 164.9° / 2.2°` | `37.5° / 125.3°` | `1.6° / 162.3°` | regional |
| `M1_belt` | `164.5° / 167.3° / 39.1°` | `170.2° / 167.5° / 3.5°` | `134.7° / 29.4°` | `4.4° / 160.5°` | regional |
| `M2_bent` | `172.7° / 177.2° / 25.2°` | `176.9° / 178.8° / 11.9°` | `calm / calm` | `1.4° / 162.9°` | regional |
| `M3_heat` | `160.3° / 159.1° / 47.1°` | `171.0° / 165.9° / 5.2°` | `164.5° / 1.0°` | `6.5° / 172.6°` | regional |
| `M4_combo` | `150.8° / 144.2° / 55.3°` | `171.9° / 167.2° / 6.0°` | `161.0° / 2.8°` | `4.3° / 169.9°` | regional |

## Non-regression audit (Mark 2, 1B inputs)

- **`M1_belt`:** 0 violations; worst deltas `+5.21°` sfc / `+3.09°` low / `+1.60°` upp; SLP correlations improved on every date (`+0.014` to `+0.059`).
- **`M2_bent`:** 10 violations, **all in Japan** (up to `+79.3°` at surface day 50 and `+49.1°` lower day 50), because Planetsmith's midlatitude land-wave track bends down to `−14.05°` near `110°E` (East Asia) from the Tibetan Plateau.
- **`M3_heat`:** 3 violations (`Japan lower d35` `+36.1°`, `Japan lower d50` `+20.6°`, `Northern Australia upper d20` turned calm); SLP correlation `d5: −0.055`, `d20: −0.050`, `d35: +0.096`, `d50: +0.155`.
- **`M4_combo`:** 2 violations (`Japan lower d35` `1.8° → 15.9°`, still `agrees`, `+14.2°`; `Northern Australia surface d35` `41.9° → 45.2°`, `partial` by `0.2°`); SLP correlation `d5: −0.034`, `d20: −0.036`, `d35: +0.096`, `d50: +0.157`.

## Diagnostic report (not tuned)

| Candidate | Upper trade opposes (/16) | Japan sfc d20 / d50 / turn | Japan low d20 / d50 | Japan upp d20 / d50 | NW India d20 (ERA5 `−11.4`) | Siberia d50 (ERA5 `+16.2`) | Aleutians d50 (ERA5 `−11.1`) | Ocean turn 5–20° / 35–55° (d20) |
|---|---:|---|---|---|---|---|---|---|
| `M0_baseline` | 9 | `35.5° / 39.7° / 52.8°` | `4.3° / 10.1°` | `4.4° / 5.3°` | `+1.2` | `+1.4` | `−15.3` | `23.0° / 13.0°` |
| `M1_belt` | 9 | `38.2° / 42.0° / 47.9°` | `5.4° / 9.4°` | `4.3° / 5.7°` | `−4.9` | `+10.0` | `−15.4` | `22.9° / 13.1°` |
| `M2_bent` | 8 | `10.1° / 118.9° / 1.0°` | `21.3° / 59.2°` | `21.7° / 23.1°` | `+1.0` | `+0.9` | `−11.2` | `22.7° / 13.2°` |
| `M3_heat` | 7 | `30.6° / 13.7° / 111.2°` | `2.5° / 30.7°` | `3.1° / 3.0°` | `−7.4` | `+16.7` | `−11.0` | `23.1° / 13.1°` |
| `M4_combo` | 7 | `34.6° / 0.7° / 92.8°` | `1.4° / 18.0°` | `1.1° / 1.3°` | `−9.0` | `+18.9` | `−10.7` | `23.2° / 13.1°` |

Open-ocean surface turning is unaffected by monsoon changes (consistent with Stage 1C's review finding that seafloor bathymetry roughness accounts for roughly half of the excess turning).

## Planetsmith dev worlds (`11-dev`, `earth30`, `earth40`)

All five candidates passed Mark 4 with **0 non-finite values**, **0 flagged seam rows**, and core-band prevailing-belt deltas well within `+10°` on every date (`M1_belt`: `+5.14° / +8.10°`; `M3_heat`: `+7.38° / +8.70°`; `M4_combo`: `+6.88° / +8.29°`).

On `11-dev` under `M4_combo`, `4,453` of `10,009` non-calm cells turn `≥ 90°` between Day 20 and Day 50 (`366` coastal, `3,453` land, `634` ocean; `1,505` within `±35°` latitude). The largest land/coastal monsoon clusters sit along the broad equatorial–subtropical continents where thermal lows alternate with seasonal highs across adjacent oceans: `5°S–10°N, 120°–90°W` (68 cells, mean `165.7°`), `5°S–10°N, 150°–120°W` (63 cells, mean `168.2°`), `5°S–10°N, 150°–180°E` (57 cells, mean `156.0°`), and the southern subtropical coast `35°–20°S, 90°–120°E` (49 cells, mean `148.7°`).

## Visual inspection

Maps were inspected for both `M1_belt` (`.local/atmosphere/1m/maps/`) and `M4_combo` (`.local/atmosphere/1m/maps_m4_combo/`):
- In `01_south_asia_M4_combo.png`, summer (Jun–Aug) orange model arrows sweep southwest-to-northeast across the Arabian Sea, India and Bay of Bengal alongside ERA5, then cleanly reverse northeast-to-southwest in winter (Dec–Feb).
- In `03_pressure_and_surface_M4_combo.png`, the winter Siberian High and Aleutian Low closely match ERA5, and the summer South Asian thermal low breaks cleanly through the subtropical ridge.
- In `04_planetsmith_11dev_monsoons.png`, reversing zones align cleanly with tropical/subtropical coasts and the migrating ridge belt, with no seam discontinuities.

## Options for the owner

1. **Adopt `M4_combo` (`1m-combo-v1`) as the frozen baseline for 1D** (waiving the three small misses: `4°` on Arabian Sea 850 hPa, `2` minor Mark 2 cells, and `−0.014`/`−0.016` SLP correlation gap in spring/summer).
2. **Revise 1M with one targeted follow-up** (for example, testing a slightly softer ocean-reference weight or fixing 1B's BIO5-vs-mean summer temperature bias so ERA5 observed temperatures also reverse).
3. **Keep `M1_belt` or `1a-baseline-v1`** (accepting the weak/absent Indian monsoon as a limitation) and proceed to 1D.

## Reproduce

```sh
python3 -m unittest -v tools.atmosphere.test_monsoon
python3 -m tools.atmosphere.run_1m
```

Outputs under ignored `.local/atmosphere/1m/`: `manifest.json`, `results.json`, `summary.csv`, `regions.csv`, `planetsmith.csv`, `maps/*.png` (runner-selected `M1_belt`), and `maps_m4_combo/*.png` (closest candidate `M4_combo`). Protocol commit: `d3ecc34`.
