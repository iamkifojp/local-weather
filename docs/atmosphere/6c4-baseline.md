# 6C-4 · Baseline rescore and diagnostic after 6C-3

**30 December 2026 · Antigravity** · Offline baseline audit on `main` (`52e2613`) with zero changes to `src/` or `Mod/`. Measures all five items in [6C-4](6-release-plan.md#6c-4--what-was-waiting-for-the-wind) across `WindRules.Frozen` vs `WindRules.Current` and both Earth inputs (`3e` from 4A and `6c1` ERA5 `0.25°`), so the owner can choose the scoped `6C-4b` work before any climate code changes.

## Key findings

1. **The 6C-3 winds barely move typhoons — 3C-6 still holds.** Across years `40–59` (`seed -1401110502`), `Frozen` and `Current` produce the exact same storm counts (`1,337` on `3e`, `1,343` on `6c1`), **zero equator crossings**, and **zero `< 13.5°` spacing violations** in all four arms. Although `43%` of tracks interact slightly with the new `2×` slower passing lows (max `6.35°` position difference), the median max difference is **`0.00°`**, and every aggregate 3C-6 mark moves by `≤ 0.1°` or `≤ 0.1%`. **3D-1 forecast rescoring is not needed.**
2. **All deferred typhoon birthplace and seasonal gaps remain unchanged.** NW Pacific (`13.0%` vs `26.9%` obs), NE Pacific (`6.2%` vs `20.3%`), N Indian (`13.1%` vs `3.9%`), `Other` (`37.4%` vs `21.6%`), `8–10°` births (`22.0%` vs `12.5%`), and N Aug–Oct busy share (`43.7%` vs `59.9%`) persist on both Earth inputs.
3. **The `~1.4 °C` tropical `SeaC` cooling is real and quantified.** In `0–20°`, `winds.SeaC` averages **`25.86 °C`** vs `storm.SeaC` (`27.09 °C`) and ERA5 `0.25°` SST (`27.25 °C`) — a **`−1.23 °C`** belt-wide drop (`−1.03 °C` at `20–35°`). That lowers `AtmosphereWeather.Supply`'s moisture factor by **`−0.022`** and removes **`986` (`19%`)** of warm-water cell-seasons (`≥ 26 °C`: `4,309` vs `5,295`; ERA5 `5,521`).
4. **Wide-ocean trade winds stay too flat across the Pacific.** In `10–18°` warm+storm seasons, the model over-blows westward `u850` on the western edges of the N/S Pacific (`N Pac W`: `−5.31` vs `−1.79 m/s`; `S Pac W`: `−5.20` vs `−1.70 m/s`) and eastern N Pacific (`−5.62` vs `−2.68 m/s`). Fixing those trades would reopen the frozen `AtmosphereWinds` base flow that steers typhoons and sets 6C-3 directions.
5. **Rain budgets and monsoons hold cleanly.** Every 24-city and 18-city C3/4A-4 mark holds under `Current` (no wettest-day misses outside Yakutsk, no year over ceiling, no hour over cap, monsoon warm-half shares `≥ 0.70`).
6. **Downstream gameplay shifts are large enough that 6C-6 recalibration matters.** Under `Current`, turbine `Balanced` watts roughly double at several inland/northern sites (`Hamburg 1,284 → 2,043 W`, `New York 960 → 1,692 W`, `Tromsø 917 → 1,830 W`), whiteouts (`≥ 3 mm/h` snow + `≥ 6 m/s`) jump sharply at windy snow cities (`Halifax 5.4 → 13.0 h/yr`, `Sapporo 4.5 → 7.9`, `Tromsø 0.5 → 5.6`), and `squall_runs` (`≥ 5 m/s` thunderstorms) rise `0.075 → 0.120/yr` across the 320 terrain sites while total `thunder_runs` stay flat (`2.02 → 1.94/yr`).

---

## 1. Typhoon 3C-6 rescore (`years 40–59`, `seed -1401110502`)

IBTrACS `1990–2019` (`8° ≤ |lat| < 25°`) from [3C-6 results](3c6/results.csv).

| Metric | Obs | `3e_frozen` | `3e_current` | `6c1_frozen` | `6c1_current` |
|---|---:|---:|---:|---:|---:|
| Births / year | 77.77 | 66.85 | 66.85 | 67.15 | 67.15 |
| Births `8–10°` % | 12.52 | 22.06 | 22.06 | 21.97 | 21.97 |
| Births `20–25°` % | 8.49 | 7.40 | 7.40 | 7.45 | 7.45 |
| Median turn / 6 h (°) | 8.22 | 7.48 | 7.47 | 7.48 | 7.48 |
| Turns `> 45°` % | 4.91 | 3.30 | 3.29 | 3.34 | 3.34 |
| Median speed (m/s) | 4.51 | 4.95 | 4.95 | 4.96 | 4.96 |
| Alive `120 h` % | 64.72 | 59.99 | 59.99 | 59.79 | 59.87 |
| Median peak (m/s) | 33.44 | 28.39 | 28.48 | 28.19 | 28.25 |
| P90 peak (m/s) | 64.31 | 57.48 | 57.48 | 58.42 | 58.42 |
| Max peak (m/s) | 95.17 | 89.22 | 89.22 | 89.25 | 89.25 |
| Landfall % | 38.62 | 49.29 | 49.21 | 48.47 | 48.40 |
| Past `30°` % | 27.43 | 25.95 | 25.95 | 26.06 | 26.14 |
| Past `55°` % | 1.03 | 1.87 | 1.94 | 1.86 | 1.86 |
| Past `60°` % | 0.51 | 0.97 | 0.97 | 0.97 | 0.97 |
| **Equator crossings** | 0 | **0** | **0** | **0** | **0** |
| **Spacing violations (`< 13.5°`)** | 0 | **0** | **0** | **0** | **0** |
| N Jan–Mar (quiet) % | 1.18 | 2.50 | 2.50 | 2.51 | 2.51 |
| N Aug–Oct (busy) % | 59.93 | 43.55 | 43.55 | 43.67 | 43.67 |
| N Jul–Sep % | — | 54.21 | 54.21 | 54.88 | 54.88 |
| S Jul–Sep (quiet) % | 0.95 | 1.91 | 1.91 | 1.88 | 1.88 |
| S Jan–Mar (busy) % | 69.26 | 57.71 | 57.71 | 57.61 | 57.61 |

**Track delta (`Frozen` vs `Current`, `y40–59`):**
- `3e`: `1,337` shared IDs, `764` (`57.1%`) identical, `573` changed, median max difference **`0.00°`**, worst `6.35°`.
- `6c1`: `1,343` shared IDs, `772` (`57.5%`) identical, `571` changed, median max difference **`0.00°`**, worst `6.33°`.

### Basin birth shares (%) and `6c1` birthplace environment

| Basin | Obs % | `3e` % | `6c1` % | Chance % | Patches | Tiles | Peak day | SST °C | Shear | Spin+G | Damp |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| NW Pacific | 26.9 | 13.1 | 13.0 | 21.5 | 243 | 8,699 | 22 | 30.15 | 5.18 | 0.0333 | 0.814 |
| NE Pacific | 20.3 | 6.2 | 6.2 | 7.5 | 95 | 3,607 | 21 | 29.07 | 4.96 | 0.0614 | 0.796 |
| N Atlantic | 7.9 | 7.7 | 7.7 | 4.9 | 160 | 4,854 | 22 | 27.76 | 5.68 | 0.0019 | 0.740 |
| N Indian | 3.9 | 13.4 | 13.1 | 8.9 | 108 | 3,825 | 37 | 28.33 | 5.23 | 0.0433 | 0.753 |
| SW Indian | 7.7 | 7.5 | 7.4 | 6.5 | 164 | 6,329 | 52 | 28.17 | 7.38 | 0.0442 | 0.838 |
| Australia | 7.0 | 9.3 | 9.5 | 10.8 | 71 | 1,986 | 52 | 30.94 | 4.76 | 0.0584 | 0.759 |
| SW Pacific | 4.6 | 5.7 | 5.8 | 8.8 | 97 | 3,205 | 52 | 30.22 | 5.03 | 0.0309 | 0.869 |
| Other | 21.6 | 37.2 | 37.4 | 31.1 | 894 | 30,958 | 52 | 28.55 | 6.86 | 0.0296 | 0.809 |

**Why the birthplace shares miss:**
- **NW Pacific** actually holds **`21.5%`** of pre-crowding `Chance`, but yields only **`13.0%`** of actual births because the `13.5°` spacing and trail cooling hit this crowded ocean hardest on the 60-day calendar (`N` peaks at model day `22`, right around the northern summer solstice rather than late summer).
- **N Indian** has only `8.9%` of `Chance` yet yields **`13.1%`** of births because its peak is later (**day `37`**), after the crowded mid-summer peak, and it shares few wakes with other oceans.
- **NE Pacific** is genuinely under-favoured (`7.5%` chance, `3,607` tiles, `95` patches) because the `OPEN = 0.41` rule treats small/narrow coastal basins with modest shear generously while capping large open-ocean regions, and **Other** holds `894` patches (`30,958` tiles, mostly central South/North Pacific).
- **Japan's weak autumn:** N peak is at model day `22` (mid-summer, `N Jul–Sep = 54.9%`, `N Aug–Oct = 43.7%` vs `59.9%` obs). The `LATE = 2` day delay is global and still ~1 month early for the northern oceans.

---

## 2. Benchmarks, passages and warnings (`y0–19`)

| Benchmark | `3e_frozen` % | `3e_current` % | `6c1_frozen` % | `6c1_current` % | `3e` gale h (F / C) | `6c1` eye h (F / C) | `6c1_current` exp. spin-ups |
|---|---:|---:|---:|---:|---:|---:|---:|
| Taiwan | 13.2 | 13.1 | 13.7 | 13.9 | 139 / 139 | 0 / 0 | 0.155 |
| Luzon | 25.6 | 25.1 | 25.0 | 25.0 | 258 / 250 | 1 / 1 | 0.344 |
| Hainan | 15.2 | 15.1 | 16.2 | 16.2 | 136 / 137 | 0 / 0 | 0.027 |
| HongKong | 20.0 | 20.0 | 19.4 | 19.4 | 412 / 415 | 2 / 2 | 0.272 |
| EastKyushu | 7.8 | 7.8 | 6.8 | 6.8 | 201 / 202 | 0 / 0 | 0.066 |
| PuertoRico | 18.7 | 18.7 | 19.4 | 19.5 | 116 / 116 | 0 / 0 | 0.000 |
| PortHedland | 50.0 | 50.0 | 50.0 | 50.0 | 214 / 213 | 0 / 0 | 0.072 |
| BajaSur | 29.1 | 29.1 | 26.3 | 26.3 | 15 / 15 | 0 / 0 | 0.000 |
| GulfCoast | 7.2 | 7.2 | 6.6 | 6.6 | 152 / 151 | 0 / 0 | 0.037 |

**Historical 24-city proximity counts (`y0–19`). The hits below include near misses.**
- `3e_frozen`: `782` hits, `1` direct, `31` gale passages (`16.6 h` avg), `22` core h, `0` eyes.
- `3e_current`: `780` hits, `1` direct, `32` gale passages (`16.5 h` avg), `22` core h, `0` eyes.
- `6c1_frozen`: `774` hits, `2` direct, `35` gale passages (`16.4 h` avg), `28` core h, `1` eye.
- `6c1_current`: `774` hits, `2` direct, `36` gale passages (`16.3 h` avg), `28` core h, `1` eye.

The original audit measured from the first track sample. Its zero lead times and inference about unchanged warnings are superseded by the [warning reassessment](6c4b-births.md#warning-and-forecast-reassessment--30-december-2026).

---

## 3. Sea cooling and wide-ocean trades (`6c1` Earth vs ERA5)

| Latitude band | `winds.SeaC` (°C) | `storm.SeaC` (°C) | ERA5 `0.25°` SST (°C) | `winds − storm` | `ΔSupply` factor | Cells×4 `≥ 26 °C` (w / s / ERA5) |
|---|---:|---:|---:|---:|---:|---:|
| `0–20°` | 25.86 | 27.09 | 27.25 | **−1.23** | **−0.022** | 4,309 / 5,295 / 5,521 |
| `20–35°` | 21.51 | 22.54 | 22.58 | **−1.03** | **−0.019** | 742 / 1,207 / 750 |
| `35–60°` | 10.88 | 10.46 | 10.27 | +0.42 | +0.008 | 66 / 46 / 3 |

Levelling `AtmosphereWinds.SeaC` globally (the same belt-mean removal `AtmosphereStormSea.Level` already applies to typhoons) fixes the `−1.23 °C` tropical drop and brings `0–20°` close to ERA5 (`27.09` vs `27.25 °C`), with only a tiny moisture change (`+0.022` in `Supply`). Notice that in `20–35°` levelling slightly overshoots `≥ 26 °C` cells (`1,207` vs `750`), though mean SST matches ERA5 (`22.54` vs `22.58 °C`).

**Wide-ocean trades (`10–18°`, local warm+storm seasons, m/s, negative = west):**

| Region | `u850` model | `u850` ERA5 | `u10` model | `u10` ERA5 |
|---|---:|---:|---:|---:|
| N Pac W (`125–145°E, 10–18°N`) | **−5.31** | −1.79 | **−3.76** | −1.59 |
| N Pac C (`160°E–160°W, 10–18°N`) | −6.47 | −7.19 | −5.06 | −6.09 |
| N Pac E (`140–110°W, 10–18°N`) | **−5.62** | −2.68 | **−4.53** | −2.88 |
| S Pac W (`160–180°E, 10–18°S`) | **−5.20** | −1.70 | **−4.14** | −2.38 |
| S Pac C (`170–130°W, 10–18°S`) | −5.04 | −4.65 | −3.97 | −4.20 |
| S Indian W (`45–65°E, 10–18°S`) | −4.45 | −2.98 | −3.04 | −2.59 |
| S Indian E (`85–110°E, 10–18°S`) | −4.59 | −3.26 | −4.10 | −4.07 |
| N Atlantic (`60–30°W, 10–18°N`) | −5.91 | −6.51 | −4.38 | −5.64 |
| Darwin box (`125–136°E, 14–10°S`) | −2.53 | −4.07 | −1.93 | −0.92 |

The model's zonal trades are too uniform across ocean basins — accurate in central oceans, but **2–3× too strong westward** on the western and eastern flanks of the Pacific.

---

## 4. Rain and monsoon (`Frozen` vs `Current`)

| Dataset | Rule | Annual ratio | Max yr / ceil | Max hr / cap | Wet hours % | Dry spell med (h) | Wet days/yr | Monsoon min warm | Wettest-day misses |
|---|---|---:|---:|---:|---:|---:|---:|---:|---|
| 24 4A cities (`20 y`) | `frozen` | 0.92–1.01 | 1.000 | 0.738 | 16.4 | 59.3 | 23.4 | 0.788 | none (excl. Yakutsk) |
| 24 4A cities (`20 y`) | `current` | 0.92–1.01 | 1.000 | 0.918 | 17.5 | 56.0 | 24.7 | 0.789 | none (excl. Yakutsk) |
| 18 6C-1 cities (`10 y`) | `frozen` | 0.91–1.06 | 1.000 | 0.802 | 22.8 | 54.4 | 27.8 | 0.700 | none |
| 18 6C-1 cities (`10 y`) | `current` | 0.91–1.06 | 1.000 | 0.802 | 23.6 | 50.4 | 28.8 | 0.710 | none |

---

## 5. Downstream gameplay effects (report only — final values wait for 6C-6)

- **Turbines (`Balanced/Balanced` and `Realistic/Balanced`):** Mean speeds and output rise sharply at most mid-/high-latitude sites while `Vanilla` directional efficiency drops slightly (`~2–10` points). Selected examples (`Frozen → Current`):
  - `colony_34166`: `1.68 → 1.33 m/s`, `BalW 883 → 692 W`, `RealW 24 → 15 W`
  - `colony_72375`: `3.88 → 5.26 m/s`, `BalW 2,142 → 2,385 W`, `RealW 256 → 586 W`
  - `Hamburg`: `2.36 → 4.39 m/s`, `BalW 1,284 → 2,043 W`, `RealW 69 → 410 W`
  - `New York`: `1.84 → 3.55 m/s`, `BalW 960 → 1,692 W`, `RealW 35 → 254 W`
  - `Numazu`: `1.40 → 2.34 m/s`, `BalW 772 → 1,203 W`, `RealW 22 → 93 W`
  - `Tromsø`: `1.68 → 3.47 m/s`, `BalW 917 → 1,830 W`, `RealW 14 → 219 W`
  - No site switched `balanced_poor` (`False → False` across all 20 sites).
- **Heavy snow (`≥ 3.0 mm/h`) and whiteouts (`≥ 6.0 m/s`, `StormType.InlandSnow`):** Mean wind during snow rises at nearly every city; whiteout hours rise roughly `1.5–11×`:
  - `4f Halifax`: snow `31.2 → 42.2 h/yr`, heavy `24.2 → 31.6`, whiteout **`5.4 → 13.0`**
  - `4f Sapporo`: snow `101.4 → 117.7`, heavy `12.1 → 13.8`, whiteout **`4.5 → 7.9`**
  - `4f New York`: snow `7.9 → 10.0`, heavy `5.9 → 7.3`, whiteout `1.6 → 2.5`
  - `6c1 Tromsø`: snow `59.9 → 94.9`, heavy `46.3 → 69.8`, whiteout **`0.5 → 5.6`**
  - `6c1 Casey Station`: snow `350.7 → 397.8`, heavy `10.2 → 5.4`, whiteout `1.9 → 2.5`
- **Supercell tornadoes (`terrain320`, 3 y each, plus cities):** Total rainy-thunderstorm runs stay almost flat (`2.015 → 1.939/yr` on `terrain320`), while windy `squall_runs` (`≥ 5 m/s`) rise **`0.075 → 0.120/yr`** (mean wind in thunderstorms `1.74 → 2.13 m/s`, `≥ 5 m/s` hours `3.8% → 6.0%`). City peaks: `Beijing` squalls `0.0 → 0.3/yr`, `New York` `0.1 → 0.8/yr`, `Darwin` `0.8 → 1.1/yr`.

---

## Proposed options for 6C-4b (owner decision needed)

All changes below are offline first; no `src/Climate` edits will be made until approved.

| Option | Scope | Expected benefit | Risk / trade-off |
|---|---|---|---|
| **A. Accept 6C-4 baseline and move to 6C-5** *(smallest risk)* | Keep current 3C-6 typhoon rules and frozen base winds; proceed to the value checker (6C-5) and tune turbines/snow/tornadoes in 6C-6. | Zero risk of breaking 3C-6 or accepted 6C-3 directions; fastest path to 1.2 release. | Leaves N Pacific low, N Indian high, Japan autumn early, wide-ocean trades flat, and `winds.SeaC` `−1.23 °C` cool in the tropics. |
| **B. Level `AtmosphereWinds.SeaC` only** *(low risk)* | Apply the belt-mean removal already used in `AtmosphereStormSea.Level` to `AtmosphereWinds.SeaC` so everyday `Supply`/`Doubtful` see ERA5-accurate tropical SST. | Removes the `−1.23 °C` tropical cooling (`+0.022` moisture) with no track or wind change. | Small parity delta on `winds.SeaC`; slightly more `≥ 26 °C` cells in `20–35°`. |
| **C. One targeted typhoon-birth/season trial (`6C-4b`)** *(medium risk)* | Keep `AtmosphereWinds` and 6C-3 frozen. Test (1) a slightly longer/stronger seasonal lag (`LATE` / `SHARP`) to shift the N peak toward Aug–Sep and (2) adjusting the `13.5°` spacing or `OPEN` exponent to reduce NW Pacific crowding and `Other` share. | Directly targets Japan's weak autumn and the NW Pacific vs N Indian imbalance without reopening the wind model. | Reopens 3C-6 birth calibration; must keep 0 crossings, 0 spacing violations, and Earth benchmarks intact. |
| **D. Reopen wide-ocean trade winds** *(not recommended for 1.2)* | Modify `AtmosphereWinds` equatorial/trade transport to weaken N/S Pacific flanks. | Closer Pacific `u850` / `u10` flanks vs ERA5. | Directly alters 6C-3 seasonal directions and 3C-6 typhoon steering; high regression risk. Better deferred after 1.2. |

**Recommendation:** **Option B + skip D** (optionally paired with **C** if you want to take one targeted swing at Japan's autumn and NW Pacific crowding before the value checker in 6C-5).

---

## Reproduction

```sh
DOTNET_CLI_HOME=/tmp/dotnet-cli /opt/homebrew/opt/dotnet@10/bin/dotnet build tools/atmosphere/audit_6c4/Audit.csproj -c Release -p:UseSharedCompilation=false
/opt/homebrew/opt/dotnet@10/bin/dotnet tools/atmosphere/audit_6c4/bin/Release/net10.0/Audit.dll
.local/atmosphere/1c/venv/bin/python -B -m tools.atmosphere.report_6c4 > .local/atmosphere/6c4/report.txt
```
