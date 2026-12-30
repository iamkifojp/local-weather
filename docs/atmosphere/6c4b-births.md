# 6C-4b · Bounded typhoon-birth and autumn trial (Option C)

**Pre-registered 30 December 2026 · Antigravity** · Committed before running any candidate. Zero changes to `src/` or `Mod/`.

Tests whether general (non-Earth-specific) birth-timing, wake-decay, spacing, and planetary-spin adjustments fix Japan's weak autumn (`N Aug–Oct = 43.7%` vs `59.9%` obs), reduce `8–10°` birth excess (`22.0%` vs `12.5%`), and narrow the `NW Pacific` vs `N Indian` / `Other` gap while keeping `AtmosphereWinds`, `AtmosphereSystems`, `AtmosphereStormSea` (steering, shear, SST), storm strength, width, and rain rules 100% fixed.

## Fixed setup

- Input: `.local/atmosphere/6c2/sample.bin` (`6c1` ERA5 `0.25°` Earth), `WindRules.Current`, seed `-1401110502`.
- Isolated runner: `tools/atmosphere/trial_6c4b/` compiles `src/Climate/*.cs` with local copies of `AtmosphereStorms.cs` and `AtmosphereStormSea.cs` parameterized only by `BirthTrialConfig(int Late, double SeaDecayH, double AirDecayH, int OldestH, double ApartDeg, double Rise, double Rate)`.
- Calibration window for `Rate`: years `10–19` (6-step bisection targeting `70.0` births/yr).
- Evaluation window: held-out years `40–59` (`3C-6` metrics) and years `0–19` (9 `C3` rain benchmarks).

## Candidate ladder

| Arm | `Late` (game d) | Wake `sea / air / max` (h) | `Apart` (°) | `Rise` (`8–17°`) | `Rate` |
|---|---:|---|---:|---:|---|
| `B0_control` | 2 | 192 / 60 / 576 | 13.5 | 0.7 | `0.08286479405803851` (frozen) |
| `B1_late4` | 4 | 192 / 60 / 576 | 13.5 | 0.7 | `0.08286479405803851` (frozen) |
| `B2_late5` | 5 | 192 / 60 / 576 | 13.5 | 0.7 | `0.08286479405803851` (frozen) |
| `B3_wake` | 5 | 48 / 24 / 144 | 13.5 | 0.7 | sized on `y10–19` to `~70`/yr |
| `B4_wake_space` | 5 | 48 / 24 / 144 | 10.0 | 0.7 | sized on `y10–19` to `~70`/yr |
| `B5_wake_spin` | 5 | 48 / 24 / 144 | 10.0 | 1.0 | sized on `y10–19` to `~70`/yr |

`B0_control` must reproduce `.local/atmosphere/6c4/storms-6c1_current-y40_59.csv` (`1,343` storms) identically before any other arm is interpreted.

## Registered pass marks and selection rule

**Hard gates (all must pass on `y40–59` / `y0–19`):**
- `Equator crossings == 0`
- `Spacing violations (< Apart) == 0`
- `Births / year` in `[63.7, 85.5]`
- `N Jan–Mar (quiet) <= 5.0%` and `S Jul–Sep (quiet) <= 5.0%`
- `Median turn / 6 h` within `±2.0°` of `8.22°` (`[6.22, 10.22]`)
- `Turns > 45°` within `±5.0` pts of `4.91%` (`[0.0, 9.91]`)
- `Births 20–25°` within `±8.0` pts of `8.49%` (`[0.49, 16.49]`)
- `Alive 120 h` within `±7.0` pts of `64.72%` (`[57.72, 71.72]`)
- `Past 30°` within `±5.0` pts of `27.43%` (`[22.43, 32.43]`)
- `Past 55°` within `±2.0` pts of `1.03%` (`[0.0, 3.03]`)
- `0 < Past 60° <= 2.5%`
- `Median peak` in `[26.75, 40.13]` m/s, `P90 peak` in `[51.45, 77.17]` m/s, `Max peak <= 100.0` m/s, `Over 80 m/s <= 1.5%`
- All 9 C3 typhoon-rain benchmarks inside `[0.5 * real_low, min(50%, 2.0 * real_high)]`: Taiwan `10–50%`, Luzon `15–50%`, Hainan `15–50%`, HongKong `10–50%`, EastKyushu `6–40%`, PuertoRico `4.5–50%`, PortHedland `17.5–50%`, BajaSur `17.5–50%`, GulfCoast `3–20%`.

**Improvement targets (for selection):**
- `N Aug–Oct` improves by `>= +5.0` pts over `B0_control` (`>= 48.7%`) while keeping `S Jan–Mar >= 54.0%`.
- Report `8–10°` share (3C-6 target `<= 20.5%`), `NW Pacific`, `NE Pacific`, `N Indian`, `Other`, and total 8-basin L1 error vs IBTrACS.

**Selection rule:** Choose the simplest arm clearing all hard gates that improves both `N Aug–Oct` and birthplace/basin balance. If no arm qualifies, drop Option C and fall back to Option B (level `AtmosphereWinds.SeaC` only).

---

## Results · 30 December 2026

**No arm cleared all 25/25 hard gates** under the pre-registered bounds, so no `src/Climate/` change was made. However, **`B5_wake_spin` passed 24/25** (all 9 C3 benchmarks, 0 crossings, 0 spacing violations) and **massively improved nearly every season, latitude, and basin metric** — missing only `Alive 120 h` by **`0.66` percentage points** (`57.06%` vs `57.72%` floor).

`B0_control` matched `.local/atmosphere/6c4/storms-6c1_current-y40_59.csv` (`1,343` storms) **byte-for-byte**.

### Calibrated rates (`y10–19` bisection targeting `70`/yr)

| Arm | `Late` (d) | Wake `sea / air / max` (h) | `Apart` (°) | `Rise` | `Rate` | `y40–59` births/yr |
|---|---:|---|---:|---:|---:|---:|
| `B0_control` | 2 | 192 / 60 / 576 | 13.5 | 0.7 | `0.08286479` | 67.15 |
| `B1_late4` | 4 | 192 / 60 / 576 | 13.5 | 0.7 | `0.08286479` | 68.10 |
| `B2_late5` | 5 | 192 / 60 / 576 | 13.5 | 0.7 | `0.08286479` | 69.50 |
| `B3_wake` | 5 | 48 / 24 / 144 | 13.5 | 0.7 | `0.08750000` | 72.45 |
| `B4_wake_space` | 5 | 48 / 24 / 144 | 10.0 | 0.7 | `0.05656250` | 71.00 |
| `B5_wake_spin` | 5 | 48 / 24 / 144 | 10.0 | 1.0 | `0.06781250` | 69.05 |

### Held-out years `40–59` metrics

| Metric | Obs | `B0_control` | `B1_late4` | `B2_late5` | `B3_wake` | `B4_wake_space` | `B5_wake_spin` |
|---|---:|---:|---:|---:|---:|---:|---:|
| Births / yr | 77.77 | 67.15 | 68.10 | 69.50 | 72.45 | 71.00 | 69.05 |
| Births `8–10°` % | 12.52 | 21.97 | 22.03 | 22.23 | 22.57 | 19.58 | **12.82** |
| Births `20–25°` % | 8.49 | 7.45 | 7.34 | 7.48 | 7.59 | 8.45 | 9.41 |
| N Jan–Mar (quiet) % | 1.18 | 2.51 | 1.55 | 1.75 | 1.68 | 1.10 | **0.75** |
| N Aug–Oct (busy) % | 59.93 | 43.67 | 47.48 | 48.56 | 48.74 | 53.11 | **54.68** |
| N Jul–Sep % | — | 54.88 | 57.68 | 56.05 | 56.32 | 63.34 | 64.04 |
| S Jul–Sep (quiet) % | 0.95 | 1.88 | 2.04 | 2.21 | 2.10 | 1.50 | **1.38** |
| S Jan–Mar (busy) % | 69.26 | 57.61 | 60.82 | 60.27 | 59.06 | 66.78 | **67.93** |
| Median turn / 6 h (°) | 8.22 | 7.48 | 7.43 | 7.45 | 7.51 | 7.44 | 7.59 |
| Turns `> 45°` % | 4.91 | 3.34 | 3.20 | 3.16 | 3.18 | 3.22 | 3.34 |
| Alive `120 h` % | 64.72 | 59.87 | 58.37 | **57.55** | 59.77 | **57.32** | **57.06** |
| Median peak (m/s) | 33.44 | 28.25 | 28.14 | 27.57 | 28.48 | 29.09 | 28.96 |
| P90 peak (m/s) | 64.31 | 58.42 | 54.63 | 54.48 | 57.81 | 58.16 | 58.09 |
| Max peak (m/s) | 95.17 | 89.25 | 89.25 | 89.93 | 89.93 | 89.93 | 87.68 |
| Over `80 m/s` % | — | 0.67 | 1.10 | 0.86 | 1.04 | 0.85 | 0.72 |
| Landfall % | 38.62 | 48.40 | 48.24 | 46.47 | 46.31 | 43.94 | **44.46** |
| Past `30°` % | 27.43 | 26.14 | 24.74 | 23.31 | 24.09 | 24.79 | 25.78 |
| Past `55°` % | 1.03 | 1.86 | 1.32 | 1.37 | 1.31 | 1.13 | 1.30 |
| Past `60°` % | 0.51 | 0.97 | 0.66 | 0.65 | 0.69 | 0.63 | **0.51** |
| Equator crossings | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| Spacing violations | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| 8-basin L1 error | — | 57.17 | 57.25 | 56.90 | 56.94 | 49.48 | **48.34** |

### Basin birth shares (%)

| Basin | Obs | `B0_control` | `B1_late4` | `B2_late5` | `B3_wake` | `B4_wake_space` | `B5_wake_spin` |
|---|---:|---:|---:|---:|---:|---:|---:|
| NW Pacific | 26.9 | 13.0 | 12.7 | 13.0 | 13.0 | 15.4 | **16.4** |
| NE Pacific | 20.3 | 6.2 | 6.6 | 6.3 | 6.6 | 7.3 | **7.4** |
| N Atlantic | 7.9 | 7.7 | 7.6 | 7.8 | 7.7 | 7.8 | 7.5 |
| N Indian | 3.9 | 13.1 | 12.6 | 12.6 | 12.4 | 10.9 | **11.1** |
| SW Indian | 7.7 | 7.4 | 7.3 | 7.3 | 7.0 | 7.6 | 7.3 |
| Australia | 7.0 | 9.5 | 9.0 | 8.6 | 8.8 | 8.0 | 8.4 |
| SW Pacific | 4.6 | 5.8 | 5.5 | 5.5 | 5.9 | 6.3 | 6.2 |
| Other | 21.6 | 37.4 | 38.7 | 38.9 | 38.5 | 36.7 | **35.7** |

### C3 typhoon-rain benchmarks (`set_aside` %, `y0–19`)

| Place | Range % | `B0_control` | `B1_late4` | `B2_late5` | `B3_wake` | `B4_wake_space` | `B5_wake_spin` |
|---|---|---:|---:|---:|---:|---:|---:|
| Taiwan | 10–50 | 13.9 | 14.3 | 14.1 | 14.9 | 15.8 | 17.4 |
| Luzon | 15–50 | 25.0 | 19.1 | 20.3 | 25.6 | 27.6 | 26.4 |
| Hainan | 15–50 | 16.2 | 18.7 | 16.6 | 16.6 | 16.8 | 21.5 |
| HongKong | 10–50 | 19.4 | 16.7 | 15.7 | 19.7 | 19.9 | 21.6 |
| EastKyushu | 6–40 | 6.8 | 6.0 | **4.7** | **5.6** | **5.8** | **8.6** |
| PuertoRico | 4.5–50 | 19.5 | 19.1 | 17.5 | 18.2 | 12.2 | 12.6 |
| PortHedland | 17.5–50 | 50.0 | 50.0 | 50.0 | 50.0 | 50.0 | 50.0 |
| BajaSur | 17.5–50 | 26.3 | 21.7 | 23.6 | 23.8 | 27.3 | 26.4 |
| GulfCoast | 3–20 | 6.6 | 7.0 | 5.7 | 7.5 | 6.1 | 5.0 |

### Hard-gate verdicts

- `B0_control`: `25/25` | `dN_ASO = +0.00 pt`, `S_JFM = 57.6%`, `L1 = 57.2`
- `B1_late4`: `24/25` | fails: `c3:EastKyushu` (`6.0%` rounded from `< 6.0`)
- `B2_late5`: `23/25` | fails: `alive120`, `c3:EastKyushu`
- `B3_wake`: `24/25` | fails: `c3:EastKyushu`
- `B4_wake_space`: `23/25` | fails: `alive120`, `c3:EastKyushu`
- `B5_wake_spin`: **`24/25`** | fails: **`alive120` only (`57.06%` vs `57.72%`, `−0.66` pt)** | `dN_ASO = +11.01 pt`, `S_JFM = 67.9%`, `L1 = 48.3`

## Recommendation (owner decision needed)

1. **Recommended: waive the `−0.66 pt` `alive120` miss and adopt `B5_wake_spin` (+ Option B to level `AtmosphereWinds.SeaC`).** `B5_wake_spin` turns the old 3C-6 `8–10°` excess (`22.0%` vs `12.5%`) into a near-exact match (`12.8%`), lifts `N Aug–Oct` from `43.7%` to `54.7%` and `S Jan–Mar` from `57.6%` to `67.9%`, lifts `NW Pacific` (`13.0% → 16.4%`) and `EastKyushu` (`6.8% → 8.6%`), trims `N Indian` (`13.1% → 11.1%`) and `Other` (`37.4% → 35.7%`), and drops landfall (`48.4% → 44.5%`) — with **0 crossings**, **0 spacing violations**, and **all 9 C3 benchmarks passing**.
2. **Strict fallback:** drop Option C and apply **Option B only** (level `AtmosphereWinds.SeaC`, keeping frozen 3C-6 births unchanged).

## Reproduction

```sh
DOTNET_CLI_HOME=/tmp/dotnet-cli /opt/homebrew/opt/dotnet@10/bin/dotnet build tools/atmosphere/trial_6c4b/Trial.csproj -c Release -p:UseSharedCompilation=false
/opt/homebrew/opt/dotnet@10/bin/dotnet tools/atmosphere/trial_6c4b/bin/Release/net10.0/Trial.dll
.local/atmosphere/1c/venv/bin/python -B -m tools.atmosphere.score_6c4b > .local/atmosphere/6c4b/scores.txt
```

## Applied · 30 December 2026

The owner approved **Option 1**: waive the `−0.66 pt` `Alive 120 h` miss (`57.06%` vs `57.72%` floor) and apply both **`B5_wake_spin`** and **Option B** (level `AtmosphereWinds.SeaC`) into `src/Climate/`. Option D (wide-ocean trades) remains skipped.

### Code changes (`src/Climate/`)

- `AtmosphereBackground.cs`: extended `WindRules` with defaulted 6C-4 fields (`LevelSea`, `StormLate`, `StormSeaDecayH`, `StormAirDecayH`, `StormOldestH`, `StormApartDeg`, `StormRise`, `StormRate`). `WindRules.Frozen` keeps pre-6C-3/pre-6C-4 defaults (`false, 2, 192, 60, 576, 13.5, 0.7, AtmosphereStormBirths.Rate`). `WindRules.Current` sets `LevelSea: true, StormLate: 5, StormSeaDecayH: 48, StormAirDecayH: 24, StormOldestH: 144, StormApartDeg: 10.0, StormRise: 1.0, StormRate: 0.0678125`.
- `AtmosphereWinds.cs`: moved `Level(double[] temperature, double[] change)` here from `AtmosphereStormSea`, added `internal bool SeaLevelled { get; }`, and added `bool levelSea = true` to `AtmosphereWinds(AtmosphereGrid, bool)` applied to `SeaC` only (`Warmed` and base winds untouched).
- `AtmosphereStormSea.cs`: `AtmosphereStormSea` reads `winds.SeaC[n]` directly when `winds.SeaLevelled` is true (calls `winds.Level` otherwise). `AtmosphereStormBirths` takes `int late = Late, double rise = .7` and keeps `internal const double Rate` as the frozen 3C-6 rate.
- `AtmosphereStorms.cs`: uses `rules.StormRate`, `rules.StormOldestH`, `rules.StormSeaDecayH`, `rules.StormAirDecayH`, `rules.StormApartDeg`, `rules.StormLate`, and `rules.StormRise` (`rules ?? WindRules.Current`).
- `AtmosphereWorld.cs`: passes `(rules ?? WindRules.Current).LevelSea` to `AtmosphereWinds`.
- Offline tools updated: `tools/atmosphere/parity_4a/Program.cs` passes `WindRules.Frozen.LevelSea` to keep 4A Python parity exact (leaving `Plain` and `cold` on default `true`); `tools/atmosphere/audit_6c4/Program.cs` and `tools/atmosphere/report_6c4.py` accept an optional output directory and use the active `Apart` spacing (`10.0°` for `Current`, `13.5°` for `Frozen`).
- Note: `tools/atmosphere/trial_6c4b/` is historical evidence from `0d69489` (before Option B moved `Level` into `AtmosphereWinds`) and was left untouched.

### Post-apply offline verification (no game launch, no full suite)

- **Release builds (0 warnings / 0 errors):** `LocalWeather`, `LocalWeather.Steps`, `LocalWeather.Climate.Tests`, `Parity`, `Audit`, `Study`.
- **`LocalWeather.Climate.Tests.dll`:** `13,820 passed, 0 failed`.
- **`Parity.dll`:** default (`all matched`, including `all land`/`all sea` with `levelSea: true`), `storms` (`all matched`), `wind-preview` (`wind preview checks passed`), `everyday` (`0` non-edge misses; only the known pre-existing `year 0/2 alone C` window-edge checks).
- **Post-apply audit (`.local/atmosphere/6c4/post/report.txt`):**
  - `cmp .local/atmosphere/6c4/post/storms-6c1_current-y40_59.csv .local/atmosphere/6c4b/storms-B5_wake_spin-y40_59.csv`: **byte-for-byte identical** (`1,381` storms, `69.05`/yr, `8–10° = 12.82%`, `N Aug–Oct = 54.68%`, `S Jan–Mar = 67.93%`, `NW Pacific = 16.4%`, `N Indian = 11.1%`, `EastKyushu = 8.6%`, `0` crossings, `0` spacing violations `< 10.0°`, all 9 C3 benchmarks in range).
  - Sea levelling: `winds.SeaC == storm.SeaC` (`dT = +0.00 °C`, `dSupply = +0.000` in all bands; `0–20° = 27.09 °C` vs `27.25 °C` ERA5).
  - Rain & monsoon: all 24 4A Earth cities (`20 y`, `mean_ratio=[0.81, 1.01]`, `max_yr/ceil=0.780`, `max_hr/cap=0.920`, `monsoon_min_warm=0.784`, `wd_over=none`) and 18 6C-1 cities (`10 y`, `mean_ratio=[0.95, 1.05]`, `max_yr/ceil=0.684`, `max_hr/cap=0.613`, `monsoon_min_warm=0.711`, `wd_over=none`) hold.
  - Downstream shifts recorded for 6C-6 (report only): `terrain320` thunder runs `2.015 → 1.924`/yr, squall runs `0.075 → 0.118`/yr (`ge5% 3.8 → 5.9%`); snowy cities see higher wind in snow (`Tromsø whiteout 0.5 → 5.2`/yr, `Halifax 5.4 → 13.0`/yr, `Sapporo 4.5 → 7.9`/yr); windier sites see higher Balanced/Realistic turbine output (e.g. `Hamburg ms 2.36 → 4.39`, `colony_34166 1.68 → 1.33`).

### Warning and forecast reassessment · 30 December 2026

**6C-4 remains open for a UI timing decision.** The offline forecast picked the correct arrival across all four comparisons. A cached answer can hide a short warning until impact. This also happens with frozen rules.

The old audit counted storms that came near a city and used their first track hour as the arrival. [The corrected audit](../../tools/atmosphere/audit_6c4/Program.cs) reads the first local `InTyphoon` hour for each storm ID from `AtmosphereWorld.Year`. It follows storms born in years 0–19 into year 20. All four runs used the same 24 city sites and seed −1401110502. The 6C-1 comparisons use ERA5 world fields with the same 24 local inputs as the 3E comparisons.

| World and rules | Local arrivals | Mean sign window | Mean warning window | Alert windows missed | Outlook windows missed (gales) |
|---|---:|---:|---:|---:|---:|
| 3E frozen | 178 | 29.21 h | 10.56 h | 3 | 16 (2) |
| 3E current | 181 | 30.45 h | 10.98 h | 2 | 12 (3) |
| 6C-1 frozen | 175 | 28.95 h | 10.56 h | 3 | 16 (2) |
| 6C-1 current | 184 | 30.65 h | 11.06 h | 2 | 11 (4) |

- **Timing passed.** All 718 local arrivals agreed with the map visit and ship forecast checks. Every hourly approach matched the earliest eligible local arrival. At the exact 36 h sign boundary (or formation if later), the nearer storm took priority when two approached Sapporo. Each storm was available at its 12 h warning or formation, whichever came later. The 120 h ship list excluded storms before formation or outside its horizon. [5D](5d-presentation.md) reserves the separate 3D-1 prediction model for Weather Tech.
- **Refresh check failed.** The table assumes a read at the beginning of each [250-tick alert interval](../../src/Game/TyphoonNotice.cs#L55) and [2,500-tick outlook hour](../../src/UI/StormPreview.cs#L169), with the same weather source and authority. In 6C-1 current, two weak storms formed 225 and 43 ticks before hitting Mumbai. The previous cached answer could last through both windows. The 11 outlook cases include those two. Four involved gales. These are possible misses under that schedule. Actual UI polling and sign visibility were not measured.
- **Recommendation.** Invalidate cached approaches and outlook text when a newly formed storm becomes eligible. Preserve the rule against revealing any storm before formation. Await owner approval before changing runtime code.

The first replay sampled only whole hours. Exact formation checks separated short notice from cache delays. The final replay accounted for overlapping signs in the frozen Sapporo case. Release build clean. The audit exits 1 for the refresh misses. Saved results are in `.local/atmosphere/6c4/notice/`. No game launch or full suite.

```sh
dotnet10=/opt/homebrew/opt/dotnet@10/bin/dotnet
"$dotnet10" build tools/atmosphere/audit_6c4 -c Release --no-restore -p:UseSharedCompilation=false
"$dotnet10" tools/atmosphere/audit_6c4/bin/Release/net10.0/Audit.dll .local/atmosphere/6c4/notice --warnings
.local/atmosphere/1c/venv/bin/python -B -m tools.atmosphere.report_6c4 .local/atmosphere/6c4/notice --warnings
```

### Cache fix and replay · 30 December 2026

**6C-4 closed.** The owner approved both fixes. The alert and Weather tab now share the same cache logic. Each keeps its normal refresh interval but expires early when an approaching storm forms. A changed weather source or a backwards time jump also forces a fresh read.

The replay primed the runtime caches before the warning and read them one tick before, at eligibility and at arrival. All 718 arrivals in the four rows above passed. Zero timing disagreements, early disclosures, stale arrivals or missed windows. This includes both short Mumbai warnings. The 120-hour ship forecast and map timing checks also passed. The UI must still be read during the window. The replay does not establish actual frame or alert polling frequency.

Both Release builds had zero warnings and errors. Offline only, no game or full suite. Results in `.local/atmosphere/6c4/cache/report.txt`.

```sh
dotnet10=/opt/homebrew/opt/dotnet@10/bin/dotnet
"$dotnet10" build src/LocalWeather.csproj -c Release --no-restore -p:UseSharedCompilation=false
"$dotnet10" build tools/atmosphere/audit_6c4 -c Release --no-restore -p:UseSharedCompilation=false
"$dotnet10" tools/atmosphere/audit_6c4/bin/Release/net10.0/Audit.dll .local/atmosphere/6c4/cache --warnings
.local/atmosphere/1c/venv/bin/python -B -m tools.atmosphere.report_6c4 .local/atmosphere/6c4/cache --warnings
```
