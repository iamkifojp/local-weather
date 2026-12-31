# 6C-6 · Final gameplay values and fast site filters

**Measured 31 December 2026 · Antigravity · Offline only, approved by the owner.** [Site filters corrected after review](#5-site-filter-corrections-after-review--31-december-2026), which replaces the figures in section 4. All runs use the post-6C-5 `src/Climate/` code (`WindRules.Current`, `AtmosphereWorld.Checked`, northward belt ease, and 250–1,000 km outer typhoon wind fade).

- **Tool:** [Measure.csproj](../../tools/atmosphere/measure_6c6/Measure.csproj) / [Program.cs](../../tools/atmosphere/measure_6c6/Program.cs)
- **Outputs:** `.local/atmosphere/6c6/` (`turbines_cities.csv`, `turbines_11dev.csv`, `snow.csv`, `tornadoes_supercell.csv`, `tornadoes_typhoon.csv`, `filters_sample.csv`)
- **Reproduction:**
  ```sh
  DOTNET_CLI_HOME=/tmp /opt/homebrew/opt/dotnet@10/bin/dotnet build tools/atmosphere/measure_6c6/Measure.csproj -c Release -p:UseSharedCompilation=false
  DOTNET_CLI_HOME=/tmp /opt/homebrew/opt/dotnet@10/bin/dotnet tools/atmosphere/measure_6c6/bin/Release/net10.0/Measure.dll
  ```

---

## 1. Turbines

### 1.1 `11-dev` 600 settleable land sites (ordinary year 0, local sheltered wind)

| Group | Sites | Median m/s | `Bal` (`ms/4.0`) mean W (% poor) | `Bal` poor at `230 W` | `Bal` (`ms/3.5`) mean W (% poor) | `Bal` (`ms/3.0`) mean W (% poor) | `Real` (`Curve/2000`) mean W (% poor) |
|---|---:|---:|---:|---:|---:|---:|---:|
| **All 600** | 600 | 2.61 | 1,284 W (2%) | 0% | 1,437 W (1%) | 1,619 W (0%) | 136 W (94%) |
| Flat / Small hills (open) | 426 | 2.97 | 1,453 W (0%) | 0% | 1,621 W (0%) | 1,818 W (0%) | 171 W (92%) |
| Flat / Small beside mountains | 51 | 1.53 | 888 W (1%) | 0% | 1,007 W (0%) | 1,160 W (0%) | 45 W (100%) |
| Large hills | 55 | 2.43 | 1,198 W (0%) | 0% | 1,352 W (0%) | 1,542 W (0%) | 98 W (100%) |
| Mountains | 68 | 0.90 | 590 W (23%) | 1% | 674 W (11%) | 783 W (4%) | 14 W (100%) |

- **Balanced (`ms / 4.0`):** Already generous and playable across the planet — open plains average `1,453 W`, sheltered mountain-edge colonies still average `888 W` (`1%` poor), and only mountainous tiles are frequently poor (`23%`).
- **Realistic (`Curve / 2000`):** Under the current provisional curve (`2 m/s` cut-in), **94% of all sites on `11-dev` and 100% of sheltered/mountain sites are rated poor** (average `136 W` overall, `45 W` beside mountains, `14 W` in mountains). Even among the 18 real-world ERA5 cities below, **13 of 18** are rated poor in Realistic mode (only Cape Town, Buenos Aires, Hamburg, London, and Darwin clear `345 W`).

### 1.2 Post-6C-5 vs pre-6C-3/6C-4 (`6c1` 18 ERA5 cities + 2 `4b` colonies)

Selected highlights from `.local/atmosphere/6c6/turbines_cities.csv` (10-year live includes typhoons; preview is ordinary year 0):

| Site | Frozen → Current `preview m/s` | Frozen → Current `Bal/4` W | Current `Bal/4` live 10y W | Frozen → Current `Real` W | Current `Real` poor |
|---|---:|---:|---:|---:|---|
| Numazu | 1.47 → 2.35 | 797 → 1,237 | 1,249 | 35 → 90 | True |
| Mumbai | 2.26 → 2.67 | 1,245 → 1,423 | 1,398 | 65 → 109 | True |
| Cape Town | 3.04 → 4.36 | 1,646 → 2,058 | 2,004 | 158 → 412 | False |
| Hamburg | 2.28 → 4.99 | 1,247 → 2,101 | 2,008 | 53 → 542 | False |
| London | 2.60 → 4.79 | 1,477 → 2,176 | 2,168 | 75 → 507 | False |
| Darwin | 3.76 → 4.04 | 2,005 → 2,095 | 2,007 | 365 → 405 | False |
| Anchorage | 0.95 → 1.72 | 525 → 878 | 890 | 7 → 27 | True |
| `colony_34166` (mtn edge) | 1.68 → 1.33 | 883 → 692 | 658 | 24 → 15 | True |
| `colony_72375` (coast) | 3.88 → 5.26 | 2,142 → 2,385 | 2,491 | 256 → 586 | False |

**Note:** `preview` vs `live10` agrees within `~1–5%` on nearly every site, confirming the Weather tab's ordinary-year estimate is reliable. Outer typhoon fade (`FeltAt`) keeps Numazu's live mean closer to preview (`2.75 m/s` vs `2.35 m/s`).

**Options for owner approval:**
- Keep **Balanced (`ms / 4.0`)** and **`Poor` (`345 W` / `75%` weak)** as-is (recommended).
- For **Realistic** (opt-in demanding mode), either keep the provisional curve (clearly labeled demanding) or lower its cut-in/scale slightly so windy open plains (`~3.0 m/s`) generate usable power instead of `92%` poor.

---

## 2. Heavy snow & whiteouts

Current settings: `WeatherTransitions.HeavySnowMm = 3.0f`, `StormLooks.WhiteoutMs = 6.0f`.

### 2.1 `4f` 6 cities (10 model years on `corrected.bin`) vs 2010–2019 hourly ERA5

| City | 1.2 snow h/yr | ERA5 snow h/yr | 1.2 `≥ 3.0 mm/h` h/yr (%) | ERA5 `≥ 3.0` h/yr (%) | 1.2 `ms` in `h3` | `wo(3, 6)` h/yr (%) | `wo(3, 7)` | `wo(3, 8)` | `wo(3.5, 6)` |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Sapporo | 98.4 | 882.5 | 14.2 (14.4%) | 0.2 (0.0%) | 7.48 | 7.9 (8.0%) | 7.1 | 6.5 | 4.8 |
| Halifax | 41.2 | 346.0 | 31.5 (76.5%) | 5.2 (1.5%) | 5.57 | **13.0 (31.6%)** | 8.6 | 5.1 | 11.7 |
| Berlin | 32.0 | 175.8 | 1.2 (3.8%) | 0.0 (0.0%) | 6.27 | 0.8 (2.5%) | 0.5 | 0.1 | 0.4 |
| Harbin | 29.3 | 227.7 | 0.0 (0.0%) | 0.0 (0.0%) | — | 0.0 (0.0%) | 0.0 | 0.0 | 0.0 |
| Beijing | 11.2 | 66.3 | 1.1 (9.8%) | 0.0 (0.0%) | 4.41 | 0.4 (3.6%) | 0.0 | 0.0 | 0.3 |
| New York | 10.0 | 190.4 | 7.3 (73.0%) | 3.4 (1.8%) | 5.10 | **2.5 (25.0%)** | 1.8 | 1.3 | 2.3 |

### 2.2 `6c1` 7 snowy cities & cold-eased `11-dev` (`−15 °C`, `MilderC = 5.38 °C`)

| City / Set | Snow h/yr | `ms` in snow | `h3` h/yr | `wo(3, 6)` h/yr (%) | `wo(3, 7)` | `wo(3, 8)` |
|---|---:|---:|---:|---:|---:|---:|
| Tromsø | 56.9 | 2.91 | 43.6 | 1.5 (2.6%) | 0.4 | 0.0 |
| Ulaanbaatar | 45.7 | 4.36 | 0.3 | 0.1 (0.2%) | 0.0 | 0.0 |
| Hamburg | 42.9 | 4.43 | 0.0 | 0.0 (0.0%) | 0.0 | 0.0 |
| Casey Station | 353.2 | 3.65 | 10.8 | 2.5 (0.7%) | 1.3 | 0.7 |
| New York | 7.3 | 5.19 | 5.3 | 1.7 (23.3%) | 1.0 | 0.6 |
| Beijing | 9.4 | 2.54 | 1.5 | 0.0 (0.0%) | 0.0 | 0.0 |
| Anchorage | 417.9 | 1.64 | 10.1 | 0.0 (0.0%) | 0.0 | 0.0 |
| **`cold11dev` (−15 °C, 200 sites)** | 43.8 | 3.84 | 9.7 (22.2%) | 1.4 (3.1%) | — | 0.6 (1.4%) |

- The cold-eased `11-dev` planet (`MilderC = 5.38 °C`) behaves cleanly: `22.2%` heavy snow, `3.1%` whiteouts at `6 m/s` (`1.4%` at `8 m/s`).
- Because the game fits a 365-day year into 60 days (`6.09×` compression), hourly snow rates are higher than ERA5 while total snow hours are lower. Raising **`WhiteoutMs` from `6.0` to `8.0 m/s`** cuts Halifax's whiteout hours from `13.0` (`31.6%` of snow) to `5.1` (`12.4%`) and New York's from `2.5` (`25%`) to `1.3` (`13%`), while keeping Sapporo's windy snowstorms (`6.5 h/yr`) prominent.

**Options for owner approval:**
- **Keep `HeavySnowMm = 3.0 mm/h`** (recommended; works cleanly on both Earth and cold-eased `11-dev`).
- **`WhiteoutMs`:** keep `6.0 m/s` OR raise to **`7.0` / `8.0 m/s`** (recommend **`8.0 m/s`** so blizzards/whiteouts stay distinct from ordinary heavy coastal snow on windy 6C-3 plains).

---

## 3. Tornadoes

### 3.1 Supercell tornadoes (`11-dev`, real `TrackNorth`/`TrackSouth`, 98/600 suitable sites with `potential > 0.1`, 10 years)

| `LiveSupercellChance` | Mean tornadoes/yr (suitable sites) | Average return | Worst site / yr | 1.1 measured target |
|---|---:|---:|---:|---|
| 0.5 | 0.074 | 1 in 13.5 y | 0.350 | mean `0.111/yr`, worst `0.45/yr` |
| 0.6 | 0.089 | 1 in 11.3 y | 0.420 | mean `0.111/yr`, worst `0.45/yr` |
| **0.7 (current)** | **0.103** | **1 in 9.7 y** | **0.490** | mean `0.111/yr`, worst `0.45/yr` |
| 0.8 | 0.118 | 1 in 8.5 y | 0.560 | mean `0.111/yr`, worst `0.45/yr` |

- **Mean thunderstorm runs/yr** on suitable `11-dev` sites: `1.64`.
- **Tier distribution** (`0.55 * pot + 0.45 * strength`): `T0 = 19.0%`, `T1 = 60.5%`, `T2 = 17.8%`, `T3 = 2.8%` (vs 1.1's `14%` peak tier `T3`).

**Recommendation:** Keep **`LiveSupercellChance = 0.7f`** — it matches 1.1's mean (`0.103` vs `0.111/yr`) and worst site (`0.49` vs `0.45/yr`) closely without retuning.

### 3.2 Typhoon spin-ups (20 years, post-6C-5 tracks & `FeltAt`)

- **`6c1` 18 ERA5 cities:** 4 gale-hit sites, `0.23` expected spin-ups over 20 years total (`0.0029`/site/yr), `T0 = 100%`.
- **`11-dev` 600 sites:** 24 gale-hit sites, `0.29` expected spin-ups over 20 years total (`0.0006`/site/yr), `T0 = 71.7%`, `T1 = 28.6%`.
- (Note: the offline approximation takes the per-storm max hourly `Chance`; in-game `TornadoThresholds.Advance` samples every `25` ticks across the peak window, so live rates are higher for sustained `≥ 33 m/s` cores.)

---

## 4. Fast 1.2 orbital site-filter (applied & benchmarked)

**Owner decisions · 31 December 2026:**
1. **Turbines:** Keep **Balanced** (`ms / 4.0`) and **Realistic** (`Curve / 2000`, demanding opt-in) speed and direction curves and the `Poor` cutoff (`345 W` / `75%` weak) unchanged.
2. **Heavy snow & blizzards:** Keep `WeatherTransitions.HeavySnowMm = 3.0f` and raise `StormLooks.WhiteoutMs` from `6.0f` to **`8.0f`** now (re-check both after winter cyclones).
3. **Supercells:** Keep `TornadoThresholds.LiveSupercellChance = 0.7f`.
4. **Site filters:** Use the fast orbital-scan filter ([OrbitalFilter.cs](../../src/Climate/OrbitalFilter.cs)) wired into [TileTraits.cs](../../src/Filters/TileTraits.cs) for 1.2, leaving 1.1 filters untouched.

### 4.1 Timing & accuracy (`world11.Orbital()` vs 10-year `SiteClimate`, 200 stratified `11-dev` sites, `WhiteoutMs = 8.0`, `sandAllowed = true`)

- **Ground truth (`10-year SiteClimate`):** `7.31 s` parallel (`36.5 ms/tile` → **~2,340 minutes single-threaded** for `384,184` land tiles).
- **`OrbitalFilter`:** Stage 1 (seasonal wind grid + 20-year typhoon footprint stamp) = **`51.3 ms`**; Stage 2 (O(1) per-tile lookup) = **`1.149 µs/tile`** → **`493 ms` single-threaded for the entire `384,184`-tile planet**.

| Trait | GT pos | Est pos | Accuracy | Precision | Recall | F1 |
|---|---:|---:|---:|---:|---:|---:|
| `SeaWind` | 24 | 24 | **100.0%** | 100.0% | 100.0% | **100.0%** |
| `Monsoon` | 17 | 17 | **100.0%** | 100.0% | 100.0% | **100.0%** |
| `Snow` | 87 | 90 | **98.5%** | 96.7% | 100.0% | **98.3%** |
| `Typhoons` | 3 | 4 | **99.5%** | 75.0% | 100.0% | **85.7%** |
| `RareTyphoons` | 21 | 29 | **95.0%** | 69.0% | 95.2% | **80.0%** |
| `Blizzard` | 0 | 3 | **98.5%** | 0.0% | — | — |
| `Calm` | 60 | 66 | **93.0%** | 84.8% | 93.3% | **88.9%** |
| `Dust` | 28 | 24 | **93.0%** | 79.2% | 67.9% | **73.1%** |
| `HeavySnow` | 20 | 8 | **90.0%** | 50.0% | 20.0% | 28.6% |
| `Windy` | 34 | 21 | **89.5%** | 81.0% | 50.0% | 61.8% |
| `WetSummer` | 137 | 133 | 72.0% | 80.5% | 78.1% | **79.3%** |
| `DryWinter` | 137 | 123 | 72.0% | 82.9% | 74.5% | **78.5%** |

### 4.2 Verification (offline only, no game launch, no full suite)

- Release builds clean (`0` warnings, `0` errors): `src/LocalWeather.csproj`, `tests/Pickle.Steps/LocalWeather.Steps.csproj`, `tests/Climate.Tests/LocalWeather.Climate.Tests.csproj`, `tools/atmosphere/measure_6c6/Measure.csproj`.
- Targeted `Climate.Tests` all passed: `orbital-filter` (new [OrbitalFilterChecks.cs](../../tests/Climate.Tests/OrbitalFilterChecks.cs)), `sky-readout`, `site-climate`, `planet-check`, `turbine`, `live-tornado`.
- Not tested live in RimWorld: **Rim Embark** / **Landing Tile Filter** UI integration with 1.2 orbital traits (add to 6D compatibility check), and `WhiteoutMs = 8.0` visual feel in colony play (re-check after winter cyclones).

## 5. Site filter corrections after review · 31 December 2026

Claude Code. The review rescored the filters on the 400 `11-dev` sites section 4 did not use. The owner approved fixing all five findings.

| Finding | Correction |
|---|---|
| "Wind off the sea" compared distance to the coast with itself, hence 100% | Checks whether the neighbour the year's usual wind crosses is water, as 1.1 does |
| Flat ground beside mountains was judged by its own hills only | Uses the game's own shelter rule over the three rings of tiles around the site |
| Heavy snow and blizzard did no better than always answering no | Not offered in 1.2 until the recheck after winter cyclones |
| A saved Landing Tile Filter preset with a choice 1.2 cannot answer found nothing | The choice is skipped and marked "1.1 only, ignored" |
| A search begun before the planet was ready left the weather out for good | Rim Embark starts again once the planet is ready. Landing Tile Filter clears the results and the player searches again |

| Held-out sites (400) | True | Found | Correct | Accuracy % | Always answering no % |
|---|---:|---:|---:|---:|---:|
| Wind off the sea | 7 | 10 | 7 | 99.2 | 98.2 |
| Windy | 67 | 47 | 38 | 90.5 | 83.2 |
| Calm | 109 | 101 | 89 | 92.0 | 72.8 |
| Snow | 170 | 177 | 168 | 97.2 | 57.5 |
| Dust | 65 | 47 | 34 | 89.0 | 83.8 |
| Typhoons | 7 | 14 | 7 | 98.2 | 98.2 |
| Rare typhoons | 46 | 61 | 39 | 92.8 | 88.5 |
| Wet summer | 295 | 266 | 228 | 73.8 | 26.2 |

Beside mountains (51 sites), calm finds 28 of 30, from 11, and windy wrongly picks 0, from 7. Windy still misses 4 in 10 windy sites, and "typhoons" picks some places where they are rare. True means ten years of the site's own weather. The wind line was fitted on the other 200 sites.

A tile takes about 6.5 µs to judge offline. Reading its neighbours in the game adds to that and has not been timed. Release build clean, `orbital-filter` passed. Not run in the game: both filter mods stay in 6D, with the restart, the skipped choice and the scan time.

Repeat with `Measure.dll filters` at `ca76ddb`. Later commits add winter cyclone wind, so W4 also rechecks windy and calm. `.local/atmosphere/6c6/filters_sample.csv` holds the corrected run.
