# Stage 2A · Moving Highs, Lows, and Fronts (Offline)

**Status:** Pre-registered before scoring · 27 December 2026 · Antigravity.

## Phase Gate and Prior-Diff Review

- **Git state at entry:** `main` at `cf9c18b` (`ahead 88` of `origin/main` `30dc28f`), working tree clean.
- **Runtime diff since `v1.1.0`:** `git diff --stat v1.1.0..HEAD -- src/ Mod/` shows only `Mod/About/Preview.png` (25 December 2026 preview update). Zero C#, save, or gameplay edits during Phase 1.
- **Prior diff review (`beed305..HEAD -- IMPLEMENTATION_PLAN.md`):** Commits `2b86378` (Phase 2 plan) and `cf9c18b` (owner approval of 2A–2D with moderate pacing, handed to Antigravity) match `#atmosphere-roadmap`: Planetsmith required, offline only, `SC+M2+I` + `FZ` frozen, moderate pacing (12–24 h passage, 3–5 d median interval at 35–60° abs lat), all 8 assumptions-review decisions recorded.
- **Open/blocking items:** **None.**
- **Status-only items (not reopened):** 1.0/1.1 carryovers (Windows verification, suppressed-storm forecasts, accepted two-colony test limit, unrelated `ForestRainCounts` skip); Phase 1 owner-accepted limits (`SC+M2+I` seven misses in `#freeze-1t6d`, 1E `parity-beta` day-50 850 hPa ocean miss `12.30°` vs `10°`, 1T-5 Greenland regional mask & midlatitude frozen summits, 1P surface westerly exceptions, 1U-2 tropical storm steering carried to 3A). `main` is unpushed (0 open PRs/issues at `cf9c18b`).

---

## Pre-Registration (Committed Before Scoring)

### Files in Scope

- `tools/atmosphere/audit_2a.py` — read-only input, rainfall source, wind-speed, and monsoon-response audit.
- `tools/atmosphere/sites_2a.py` — weather-blind site, control, and equal-area Fibonacci sample selector.
- `tools/atmosphere/systems_2a.py` — stateless moving highs, lows, and attached warm/cold fronts engine.
- `tools/atmosphere/render_2a.py` — PIL-only hourly strips and paired-site track maps (no rain or clouds).
- `tools/atmosphere/run_2a.py` — `--audit`, `--check`, and single scoring pass runner.
- `tools/atmosphere/test_2a.py` — unit tests (6/6 passed).
- `docs/atmosphere/2a-systems-and-fronts.md` — this report.
- Ignored outputs under `.local/atmosphere/2a/`.
- No Phase 1 module, `src/`, `Mod/`, `tests/`, or `parity-beta*` file is touched.

### 1. Input Audit and 2B Rainfall Source Finding

| World | SHA-256 (prefix) | Seed | Tiles | Land / Ocean / Other Water |
|---|---|---:|---:|---|
| `11-dev` | `2a9886d42cda…` | `-1401110502` | `590,492` | `384,184` / `199,978` / `6,330` |
| `11-dev-earth30` | `37678b47416f…` | `-1401110502` | `590,492` | `176,088` / `400,849` / `13,555` |
| `11-dev-earth40` | `28c7d7c3a4e5…` | `-1401110502` | `590,492` | `234,702` / `344,416` / `11,374` |

- **Absent fields in the 12-column TSVs:** `hilliness`, `annual_rainfall_mm`, `monsoon_strength`, `coastal_anomaly`, `rain_shadow`.
- **Habitability status:** `unverified (hilliness absent)` for every locked site and control.
- **2B rainfall source finding:** No full 590,492-tile annual rainfall export exists in `.local/` (`.local/11a/fixtures/meta-core.json` is 50% coverage / 9 tiles only). Runtime reads `SurfaceTile.rainfall` (mm/year) via `src/Game/TileClimateReader.cs:46`. `moist` in the TSV is Planetsmith's dimensionless aridity index and must never be inverted to annual mm. **Recommendation for 2B:** perform one read-only windowed RimWorld calibration export for `11-dev`, `11-dev-earth30`, and `11-dev-earth40` at 100% coverage containing `id, lon, lat, kind, rainfall_mm, hilliness, monsoon_strength, coastal_anomaly, rain_shadow`, joined by `(world_id, tile_id)` with coordinate/land-mask verification.

### 2. Carried Phase 1 Wind-Speed & Monsoon-Response Checks (`SC+M2+I + FZ`)

Using saved Phase 1 common Earth scales: `surface = 3.792324`, `lower = 5.871622`, `upper = 23.193407` m/s per `rel_wind`.

**Midlatitude 850 hPa ocean speed shortfall (Earth, `FZ` vs ERA5):**

| Band | MAM | JJA | SON | DJF |
|---|---:|---:|---:|---:|
| `40–60°N` (`FZ / ERA5`, shortfall %) | `3.78 / 5.04` (`24.9%`) | `2.91 / 4.68` (`38.0%`) | `3.42 / 6.20` (`44.9%`) | `4.17 / 6.89` (`39.6%`) |
| `40–60°S` (`FZ / ERA5`, shortfall %) | `7.42 / 11.25` (`34.0%`) | `6.75 / 10.76` (`37.3%`) | `7.30 / 11.47` (`36.4%`) | `7.22 / 11.14` (`35.2%`) |

**Upper 250 hPa Planetsmith latitude-profile ratio (Earth, `FZ` vs ERA5):**

| Arm | World `FZ / ERA5` (ratio) | `35–60°` abs lat `FZ / ERA5` (ratio) | World `within45` |
|---|---:|---:|---:|
| `Earth_FZ` | `15.65 / 16.42` (`0.953×`) | `23.35 / 23.92` (`0.976×`) | `87.0%` |
| `Earth_FZ_PlanetsmithProfile` | `22.39 / 16.42` (`1.364×`) | `30.29 / 23.92` (`1.266×`) | `83.8%` |

**Arabian Sea & Bay of Bengal surface pressure gradient vs wind response (`FZ` vs ERA5):**

| Region | Season | `|∇P|` model / ERA5 (ratio) | Wind speed model / ERA5 (m/s) | Response `sp/|∇P|` model / ERA5 | `within45` | `> 90°` wrong |
|---|---|---:|---:|---:|---:|---:|
| Arabian Sea | MAM | `0.112 / 0.162` (`0.69×`) | `1.23 / 2.25` | `11.0 / 13.9` | `20.5%` | `24.4%` |
| Arabian Sea | JJA | `0.490 / 0.523` (`0.94×`) | `5.77 / 8.54` | `11.8 / 16.3` | `80.6%` | `1.5%` |
| Arabian Sea | SON | `0.109 / 0.310` (`0.35×`) | `1.16 / 1.73` | `10.6 / 5.6` | `1.8%` | `63.8%` |
| Arabian Sea | DJF | `0.436 / 0.322` (`1.35×`) | `5.42 / 4.55` | `12.4 / 14.1` | `93.7%` | `0.0%` |
| Bay of Bengal | MAM | `0.135 / 0.097` (`1.39×`) | `1.39 / 2.00` | `10.3 / 20.5` | `84.1%` | `0.0%` |
| Bay of Bengal | JJA | `0.667 / 0.488` (`1.37×`) | `7.42 / 6.80` | `11.1 / 13.9` | `100.0%` | `0.0%` |
| Bay of Bengal | SON | `0.068 / 0.313` (`0.22×`) | `0.73 / 1.41` | `10.7 / 4.5` | `95.4%` | `0.0%` |
| Bay of Bengal | DJF | `0.442 / 0.274` (`1.61×`) | `5.34 / 3.88` | `12.1 / 14.1` | `85.3%` | `0.0%` |

Full CSVs (including 850 hPa rows and dev-world `35–60°` wind quantiles) are saved in `.local/atmosphere/2a/pre_registration/`.

### 3. Weather-Blind Locked Primary Sites (9) and Controls (18)

Selected strictly from static `WorldInput` geography and static annual-mean frozen `SC+M2+I + FZ` 850 hPa flow (no moving weather seen). Zero missing control classes across all three worlds (`missing = {'11-dev': [], '11-dev-earth30': [], '11-dev-earth40': []}`). All sites have `habitability_status = "unverified (hilliness absent)"`.

| World | Category | Tile ID | Lat, Lon (°) | Biome | Elev (m) | Relief 1° (m) | Ocean dist (°) | +1000 m peak (°) | Flow toward (°) | Pair sep / align |
|---|---|---:|---:|---|---:|---:|---:|---:|---:|---:|
| `11-dev` | `coast` | `452264` | `45.03, -38.18` | Desert | `46` | `117` | `0.296` | — | `77.7` | `14.01° / 0.71°` |
| `11-dev` | `interior` | `22264` | `46.46, -18.15` | Desert | `316` | `113` | `5.308` | — | `76.8` | `14.01° / 0.71°` |
| `11-dev` | `lower_slope` | `498828` | `45.49, 42.12` | Tundra | `2390` | `862` | `20.634` | `1.507` | `93.1` | — |
| `11-dev-earth30` | `coast` | `72375` | `-43.08, -163.34` | TemperateForest | `72` | `137` | `0.294` | — | `65.0` | `11.61° / 0.19°` |
| `11-dev-earth30` | `interior` | `118337` | `-37.33, -150.10` | TemperateForest | `457` | `262` | `5.079` | — | `89.9` | `11.61° / 0.19°` |
| `11-dev-earth30` | `lower_slope` | `402765` | `-45.88, 129.07` | Tundra | `2081` | `898` | `11.625` | `1.268` | `106.3` | — |
| `11-dev-earth40` | `coast` | `31398` | `39.54, 14.16` | TemperateForest | `16` | `52` | `0.274` | — | `90.8` | `14.06° / 0.67°` |
| `11-dev-earth40` | `interior` | `43879` | `37.79, 32.06` | Desert | `767` | `129` | `7.505` | — | `133.3` | `14.06° / 0.67°` |
| `11-dev-earth40` | `lower_slope` | `498828` | `45.49, 42.12` | Tundra | `2086` | `861` | `11.331` | `1.507` | `99.6` | — |

The 18 control sites (`tropical`, `desert`, `monsoon_nh`, `monsoon_sh`, `island`, `opposite_slope` per world) and the deterministic 600-point golden-angle Fibonacci sphere sample are locked in `.local/atmosphere/2a/pre_registration/locked_sites.json` and `locked_sites.csv`.

*Note on `lower_slope` elevation:* Planetsmith mountains form broad plateaus, so no non-ice land tile within 2° of a +1,000 m higher tile sits below 1,200 m on `11-dev` or `11-dev-earth40`. The selector removes the arbitrary 1,200 m cap (not in the Phase 2 plan) while keeping the plan's exact rule: non-ice land within 2° of land ≥1,000 m higher, preferring lower elevation in each 1°×1° bin.

### 4. Registered Equations, Constants, and Transport Arms

- **Clock:** `24 h/day`, `60 days/year` (`1440 h/year`). Cyclic C¹ raised-cosine interpolation between frozen days `5, 20, 35, 50` (vector components `(u, v)` interpolated before speed and `from` bearing). Local solar hour `(abs_hour + lon/15) % 24`.
- **Births (stateless):** 90 near-equal-area cells across `[-75°, +75°]`, `SLOT_HOURS = 12 h`, `lifetime in [72, 192] h`, `radius in [10.5, 13.5]°`, `60%` lows (`[-16, -10] hPa`) / `40%` highs (`[+7, +12] hPa`). Key `(world_seed, slot_idx, cell_idx, sys_idx)` hashed via `blake2b(8)`. `lat_w = 0.03 + 0.97 * exp(-0.5 * ((|belt_lat| - 47)/13)^2)`, `grad_w = clip(|dT_sl/dlat|/0.45, 0.60, 1.40)`, `p_birth = min(0.25, 0.028 * lat_w * grad_w)`.
- **Spherical RK2 tracks (`dt = 1 h`):** Unit-sphere Rodrigues rotation (pole- and antimeridian-safe). `SCALE_LOW = 1.55`, `SCALE_UPP = 0.36`, `K_STEER = 0.11 deg/h per m/s`, `V_MAX = 1.60 deg/h`, `V_STALL = 0.12 deg/h`.
- **Three transport arms (held births fixed):**
  - `850_alone`: `w_low = 1.0, w_upp = 0.0` (preferred if all exit marks pass on all 3 worlds).
  - `blend_bounded`: `w_low = 0.5, w_upp = 0.5` (selected if `850_alone` misses and this passes all 3 worlds).
  - `250_diag`: `w_low = 0.0, w_upp = 1.0` (diagnostic only, never selected).
- **Compact perturbation & fronts:** `phi(r) = (1 - r)^3 (1 + 3r)` for `r = d/R_outer < 1`, strictly 0 outside. Lifecycle `amp(u) = sin(pi u)^0.6`. Pressure scales `(1.0, 0.75, 0.35)` at `(sfc, 850, 250)`. Analytical gradient solved through the same damped Ekman balance. Warm front (`-20°` ray, len `0.85R`, half-width `3.2°`, lift `0.55`) and cold front (`-125°` ray, len `1.0R`, half-width `2.0°`, lift `0.85`) attached to lows when `amp >= 0.15` and `rot_factor >= 0.15`.
- **Conventions:** Wind bearings are **FROM** (deg CW from N); motion bearings are **TOWARD** (deg CW from N).

### 5. Exit Marks (Moderate Pacing, 3 Years `[0, 4320)` h)

1. `mid_duration_12_24h`: median passage duration on `35–60°` abs lat equal-area sample in `[12.0, 24.0]` h.
2. `mid_interval_72_120h`: median inter-crossing interval on `35–60°` abs lat equal-area sample in `[72.0, 120.0]` h.
3. `tropical_rate_le_0p25`: mean crossing rate on `|lat| <= 15°` (including zero-count sites) `<= 0.25 ×` mean rate on `35–60°`.
4. `paired_shared_crossing`: shared crossing at locked `(coast, interior)` in each world with `interior > coast` and `|crossing_hour - independent_interp_hour| <= 1.0 h` at both sites.
5. `replay_determinism`: cold rebuild & world switch exact; shuffled tile order `<= 1e-6` with identical IDs/phases.
6. `finite_and_seams`: zero non-finite values, smooth `[55, 65)` year wrap.

*Stopping rule:* Score once. If any mark misses across both selectable arms, do not retune; record the miss and stop for owner review.

### 6. Pre-Scoring Verification (Passed)

- `python3 -B -m unittest -v tools/atmosphere/test_2a.py` — **6/6 OK** (0.025 s).
- `python3 -B -m tools.atmosphere.run_2a --audit` — **9 primary + 18 control sites locked**, 0 missing classes.
- `python3 -B -m tools.atmosphere.run_2a --check` — **PASSED** (`prep=1.04s`, `systems=53`, `shuf_xyz=1.76e-11`, `shuf_p=1.27e-11`, `shuf_u=1.01e-12`, `year_wrap_dp=0.0079 hPa`).

### Commands

```bash
python3 -B -m unittest -v tools/atmosphere/test_2a.py
python3 -B -m tools.atmosphere.run_2a --audit
python3 -B -m tools.atmosphere.run_2a --check
python3 -B -m tools.atmosphere.run_2a
```
