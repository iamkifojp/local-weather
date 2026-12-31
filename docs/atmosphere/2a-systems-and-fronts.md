# Stage 2A · Moving Highs, Lows, and Fronts (Offline)

**Status:** **Complete (Pass 2 accepted · `blend_bounded` selected)** · 27 December 2026 · Antigravity.

## Phase Gate and Prior-Diff Review

- **Git state at entry:** `main` at `da4127d` (`ahead 88` of `origin/main` `7b31843`), working tree clean.
- **Runtime diff since `v1.1.0`:** `git diff --stat v1.1.0..HEAD -- src/ Mod/` shows only `Mod/About/Preview.png` (25 December 2026 preview update). Zero C#, save, or gameplay edits during Phase 1.
- **Prior diff review (`9289533..HEAD -- IMPLEMENTATION_PLAN.md`):** Commits `28f48a8` (Phase 2 plan) and `da4127d` (owner approval of 2A–2D with moderate pacing, handed to Antigravity) match `#atmosphere-roadmap`: Planetsmith required, offline only, `SC+M2+I` + `FZ` frozen, moderate pacing (12–24 h passage, 3–5 d median interval at 35–60° abs lat), all 8 assumptions-review decisions recorded.
- **Open/blocking items:** **None.**
- **Status-only items (not reopened):** 1.0/1.1 carryovers (Windows verification, suppressed-storm forecasts, accepted two-colony test limit, unrelated `ForestRainCounts` skip); Phase 1 owner-accepted limits (`SC+M2+I` seven misses in `#freeze-1t6d`, 1E `parity-beta` day-50 850 hPa ocean miss `12.30°` vs `10°`, 1T-5 Greenland regional mask & midlatitude frozen summits, 1P surface westerly exceptions, 1U-2 tropical storm steering carried to 3A). `main` is unpushed (0 open PRs/issues at `da4127d`).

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

---

## Results · Single Pre-Registered Scoring Pass (27 December 2026 · Antigravity)

Pre-registration committed at `4ed292c`. Ran `python3 -B -m tools.atmosphere.run_2a` **once** (no physics/constant changes; a 1-line rectangle edge-clip guard in `render_2a.py` was fixed so the script could finish saving `results.json` and the paired-track PNGs).

### Transport Comparison (3 Years `[0, 4320)` h, Fixed Births per World)

| World | Arm | Births (3 yr) | Mid rate (/yr) | Mid dur med (h) `[12,24]` | Mid int med (h) `[72,120]` | Trop/Mid ratio `≤0.25` | Stall % | Cap % | Skipped bounds | Pair lag (h) | Interp err C/I (h) | Verdict |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|
| `11-dev` | `850_alone` | `437` | `5.53` | **`25.0`** | **`142.7`** | `0.082` | `8.2%` | `0.1%` | `0` | `+25.73` | `0.75 / 0.06` | **FAIL** |
| `11-dev` | `blend_bounded` | `437` | `10.34` | `17.0` | `85.5` | `0.022` | `0.7%` | `0.0%` | `0` | `+20.41` | `0.00 / 0.00` | **PASS** |
| `11-dev` | `250_diag` | `437` | `15.34` | `14.0` | **`62.1`** | `0.016` | `0.0%` | `9.1%` | `0` | `+11.78` | `0.17 / 0.33` | **FAIL** |
| `11-dev-earth30` | `850_alone` | `443` | `8.73` | `18.0` | `94.7` | `0.062` | `7.1%` | `0.1%` | `0` | `+9.20` | `0.00 / 0.00` | **PASS** |
| `11-dev-earth30` | `blend_bounded` | `443` | `12.70` | `15.0` | **`69.4`** | `0.016` | `1.7%` | `0.6%` | `0` | `+7.27` | `0.00 / 0.00` | **FAIL** |
| `11-dev-earth30` | `250_diag` | `443` | `15.97` | `14.0` | **`59.5`** | `0.014` | `0.1%` | `9.1%` | `0` | `+6.66` | `0.00 / 0.00` | **FAIL** |
| `11-dev-earth40` | `850_alone` | `437` | `7.02` | `21.0` | `115.8` | `0.073` | `8.1%` | `0.1%` | `0` | `+44.76` | `0.00 / 0.00` | **PASS** |
| `11-dev-earth40` | `blend_bounded` | `437` | `11.57` | `16.0` | `76.4` | `0.016` | `1.9%` | `0.1%` | `0` | `+14.20` | `0.00 / 0.00` | **PASS** |
| `11-dev-earth40` | `250_diag` | `437` | `15.70` | `14.0` | **`60.4`** | `0.014` | `0.1%` | `9.0%` | `0` | `+7.18` | `0.00 / 0.00` | **FAIL** |

- **Selected transport:** **`None`** (no single arm passed all 3 worlds; **stopped without retuning** per the stopping rule).
- **Zero skipped front boundaries** across all 9 `(world, arm)` runs.
- **Zero non-finite values** and seamless `Day 59 → Day 0` transitions on all worlds.
- **Few-event sites (`< 2` crossings in 3 yr):** `0` on every run except `11-dev-earth40 / 850_alone` (`1` of `176` midlatitude sites).
- **Paired arrivals:** Every `(world, arm)` passed with positive downstream lag and independent geometry-interpolation error `0.00–0.75 h` (`≤ 1.0 h`).
- **Fixed window `[15, 25)` crossings on the 9 locked sites (`850_alone` diagnostic render):** `11-dev` coast `1`, interior `1`, lower_slope `0` (supplement rendered); `11-dev-earth30` coast `3`, interior `2`, lower_slope `1`; `11-dev-earth40` coast `0`, interior `0`, lower_slope `0` (supplements rendered for all three).

### Timings (Apple M5, Python 3.14 / NumPy 2.5)

- World prep (`prepare_grid` + `SC+M2+I + FZ`): `0.92–0.98 s` per world.
- 3-year track generation (`437–443` systems): `3.04–3.16 s` per arm.
- 600-point equal-area crossing scoring: `0.41–0.96 s` per arm.
- Single-site 10-day (`240 h`) hourly strip query: `3.2–17.1 ms`.

### Visual Inspection Findings (PIL PNGs in `.local/atmosphere/2a/`)

Inspected `11-dev_coast_d15_25.png`, `11-dev_coast_d55_65.png`, `11-dev_paired_track.png`, and `11-dev-earth30_paired_track.png`:

1. **Year-boundary wrap (`[55, 65)`) is seamless:** Pressure, wind speeds at all 3 heights, and wind arrows flow smoothly across Day 59 → Day 0. Warm front (`S+0111-C79-0-L`) and cold/warm frontal sequence (`S+0123-C70-0-L`) show clear pressure tendency bars, cyclonic wind shifts, lift spikes, and air contrast swings.
2. **High-pressure control (`11-dev_coast_d15_25.png`):** Clean `+6.9 hPa` ridge, calm wind trough at the center with anticyclonic turning, zero lift/contrast, zero rain/clouds.
3. **Defect found in front-ray sign (`systems_2a.py`):** In `11-dev-earth30_paired_track.png` (SH Low `S+0022-C19-0-L`), `WF_RAY_ANGLE_DEG = -20°` and `CF_RAY_ANGLE_DEG = -125°` use negative `sin(...)` along `e_hat`, placing both front rays on the **poleward** side (`-e_hat`, south in SH) instead of the **equatorward** side (`+e_hat`, north in SH). Fix in the owner-approved correction round by flipping the ray/normal angle signs to `+20°` and `+125°` (normal `+35°`).
4. **Minor cosmetic clipping in `render_2a.py`:** Right-edge text wrap on the paired-track summary line, slight overlap between `Surface Pressure`/`Wind Speed` left labels and axis tick numbers (`6.9`, `12`), and white system-ID text extending past short bars.

### Recommendation for Owner Review (One Allowed Correction Round)

**Recommend `blend_bounded` as the target transport arm** (it already has far lower stalls than `850_alone`: `0.7–1.9%` vs `7.1–8.2%`, virtually zero capping: `0.0–0.6%`, and misses `earth30` median interval by only **2.6 h** — `69.4 h` vs `72.0 h`). With owner approval, run the single allowed 2A correction round:

1. Flip `WF_RAY_ANGLE_DEG`/`WF_NORMAL_ANGLE_DEG` and `CF_RAY_ANGLE_DEG`/`CF_NORMAL_ANGLE_DEG` to positive (`+20°`, `+20°`, `+125°`, `+35°`) so fronts extend equatorward in both hemispheres.
2. Slightly reduce `P_BIRTH_BASE` (`0.028 → 0.024`) or `blend_bounded` speed scale (`K_STEER 0.11 → 0.10`) so `blend_bounded` clears `72–120 h` median interval on **all three worlds** (`11-dev`, `earth30`, `earth40`).
3. Fix the minor label clipping/padding in `render_2a.py`.

All saved outputs and SHA-256 hashes are recorded in `.local/atmosphere/2a/manifest.json`.

---

## Pass 2 Correction · Pre-Registration (Owner-Approved Single Round, 27 December 2026)

Pass 1 outputs under `.local/atmosphere/2a/` remain untouched. Pass 2 writes to `.local/atmosphere/2a/pass2/`, reusing the identical locked sites (`.local/atmosphere/2a/pre_registration/locked_sites.json`), frozen Phase 1 wind model (`SC+M2+I + FZ`), and exit marks.

### Changes from Pass 1

1. **Equatorward front geometry & perpendicular normals (`systems_2a.py`):**
   - `WF_RAY_ANGLE_DEG`: `-20° → +30°`, `WF_NORMAL_ANGLE_DEG`: `-20° → -60°` (`ray - 90°`), `WF_LENGTH_FRAC`: `0.85 → 0.90`.
   - `CF_RAY_ANGLE_DEG`: `-125° → +125°`, `CF_NORMAL_ANGLE_DEG`: `-35° → +35°` (`ray - 90°`), `CF_LENGTH_FRAC`: `1.00`.
   - Exact checks: `r · n = 0`, `r · E_hat > 0` (equatorward in both NH and SH), `n · T_hat > 0` (pointing ahead of motion).
   - Added `warm_front_hour` and `cold_front_hour` to `CrossingRecord` (keeping single passage record per system so intervals are not double-counted).
2. **Pacing nudge for `blend_bounded` (`systems_2a.py`):**
   - `P_BIRTH_BASE`: `0.028 → 0.023` (keeps `K_STEER = 0.11`, `SCALE_LOW = 1.55`, `SCALE_UPP = 0.36`, `V_MAX = 1.60` unchanged so durations remain ~15–17 h while lifting `blend_bounded` median interval on `11-dev-earth30` into `[72, 120] h`).
3. **Render & paired-frontal tracking improvements (`render_2a.py`, `run_2a.py`):**
   - Right-aligned y-axis tick labels with wider left margin (`ml = 104`), smart bar-tag placement outside narrow bars, `(WF+CF)` dual-front ticks & dashed lines on strips, wider paired-track canvas (`1080 × 650`) with 3-line footer.
   - Runner supports `--round pass2`, prefers a **shared frontal Low crossing** for `paired_info`, and logs `shared_frontal_pairs_found` plus both WF/CF hours at both sites.

### Pre-Scoring Checks (Passed)

- `python3 -B -m unittest -v tools/atmosphere/test_2a.py` — **8/8 OK** (0.025 s), covering NH & SH dual-front warm-then-cold ordering and paired downstream order.
- `python3 -B -m tools.atmosphere.run_2a --check` — **PASSED** (`prep=1.00s`, `systems=42`, `shuf_xyz=1.76e-11`, `shuf_p=1.27e-11`, `shuf_u=1.01e-12`, `year_wrap_dp=0.0079 hPa`).

```bash
python3 -B -m tools.atmosphere.run_2a --round pass2
```

### Pass 2 Results · Single Scoring Run (`python3 -B -m tools.atmosphere.run_2a --round pass2`)

Committed pre-registration at `8ab5569`. Outputs saved in `.local/atmosphere/2a/pass2/` (Pass 1 under `.local/atmosphere/2a/` preserved intact).

| World | Arm | Births (3 yr) | Mid rate (/yr) | Mid dur med (h) `[12,24]` | Mid int med (h) `[72,120]` | Trop/Mid ratio `≤0.25` | Stall % | Cap % | Skipped bounds | Shared frontal pairs | Pair lag (h) | Interp err C/I (h) | Verdict |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|
| `11-dev` | `850_alone` | `360` | `4.42` | **`25.0`** | **`169.3`** | `0.089` | `8.7%` | `0.1%` | `0` | `3` | `+26.50` | `0.00 / 0.00` | **FAIL** |
| `11-dev` | **`blend_bounded`** | `360` | `8.31` | **`17.0`** | **`107.0`** | **`0.021`** | `0.5%` | `0.0%` | `0` | **`4`** | **`+19.46`** | **`0.00 / 0.00`** | **PASS** |
| `11-dev` | `250_diag` | `360` | `12.15` | `12.0` | `77.3` | `0.017` | `0.1%` | `9.0%` | `0` | `6` | `+12.20` | `0.00 / 0.00` | PASS (diag only) |
| `11-dev-earth30` | `850_alone` | `366` | `6.96` | `17.0` | `108.7` | `0.061` | `6.8%` | `0.1%` | `0` | `3` | `+15.41` | `0.00 / 0.00` | PASS |
| `11-dev-earth30` | **`blend_bounded`** | `366` | `10.17` | **`15.0`** | **`86.5`** | **`0.016`** | `1.6%` | `0.6%` | `0` | **`3`** | **`+10.72`** | **`0.00 / 0.00`** | **PASS** |
| `11-dev-earth30` | `250_diag` | `366` | `12.64` | `12.0` | `73.8` | `0.016` | `0.1%` | `8.6%` | `0` | `7` | `+8.23` | `0.00 / 0.00` | PASS (diag only) |
| `11-dev-earth40` | `850_alone` | `364` | `5.61` | `21.0` | **`138.8`** | `0.072` | `7.8%` | `0.0%` | `0` | `3` | `+26.43` | `0.00 / 0.00` | **FAIL** |
| `11-dev-earth40` | **`blend_bounded`** | `364` | `9.31` | **`16.0`** | **`94.5`** | **`0.016`** | `1.8%` | `0.1%` | `0` | **`3`** | **`+19.15`** | **`0.00 / 0.00`** | **PASS** |
| `11-dev-earth40` | `250_diag` | `364` | `12.49` | `12.0` | `74.4` | `0.016` | `0.1%` | `9.1%` | `0` | `7` | `+13.67` | `0.00 / 0.00` | PASS (diag only) |

- **Selected transport:** **`blend_bounded`** (`w_low = 0.5, w_upp = 0.5`, `SCALE_LOW = 1.55`, `SCALE_UPP = 0.36`, `K_STEER = 0.11`, `V_MAX = 1.60 deg/h`, `P_BIRTH_BASE = 0.023`). Every exit mark passed on all 3 dev worlds with `0` few-event sites, `0` skipped boundaries, `0` non-finite values, `0.5–1.8%` stalls, and `0.0–0.6%` capping.

### Following a Frontal System Across Two Sites (`blend_bounded`)

Every world recorded **3–4 shared frontal Low passages** where the same moving front swept the locked coast site first and the locked interior site second, with `0.000 h` error against independent geometric track interpolation:

| World (hemi) | System ID | Coast (tile) WF / CF (h) | Interior (tile) WF / CF (h) | Lag (h) | Geom diff C/I (h) |
|---|---|---|---|---:|---:|
| `11-dev` (NH) | `S+0045-C70-0-L` | `594.81` / `598.22` (`452264`) | `616.74` / `617.68` (`22264`) | `+19.46` | `0.000 / 0.000` |
| `11-dev-earth30` (SH) | `S+0053-C19-0-L` | `710.13` / `712.48` (`72375`) | `714.77` / `723.20` (`118337`) | `+10.72` | `0.000 / 0.000` |
| `11-dev-earth40` (NH) | `S+0061-C73-0-L` | `—` / `742.27` (`31398`) | `754.91` / `761.42` (`43879`) | `+19.15` | `0.000 / 0.000` |

### Visual Inspection (Pass 2 PNGs)

Inspected `11-dev_paired_track.png`, `11-dev-earth30_paired_track.png`, `11-dev-earth40_paired_track.png`, and `11-dev_coast_d55_65.png`:
- **Front orientation confirmed:** NH lows extend warm (red) and cold (cyan) fronts **southward** (equatorward); SH low (`11-dev-earth30`) mirrors **northward** (equatorward).
- **Layout fixed:** Zero clipping on paired-track 3-line footers, crisp right-aligned y-axis tick labels, bar tags cleanly placed outside narrow bars, seamless Day 59 → Day 0 transition.

### Timings & Handoff to 2B (Codex)

- Prep: `0.93–0.99 s/world`; 3-yr track gen (`360–366` systems): `2.52–2.75 s/arm`; 600-site scoring: `0.59–0.65 s/arm`; 10-day single-site query: `3.5–16.6 ms`.
- **No Phase 1, C#, save, or `parity-beta*` files touched.** All hashes saved in `.local/atmosphere/2a/pass2/manifest.json`.
- **2B prerequisite reminder:** Annual rainfall in mm/year is absent from the 12-column TSVs. Perform one read-only windowed RimWorld calibration export of `SurfaceTile.rainfall` (plus `hilliness`, `monsoon_strength`, `coastal_anomaly`, `rain_shadow`) for the 3 dev worlds at 100% coverage before scoring 2B.
