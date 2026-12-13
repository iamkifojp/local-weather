# Planetsmith Local Weather — Release Verification Results

**Verification baseline (14 December 2026):**
- **OS / Hardware:** macOS arm64 (Apple M5, 2560×1640 Retina / 1280×820 logical window, 100% UI scale unless noted)
- **Game:** RimWorld `1.7.5028 rev893` (Waylith CLR `.NET 10.0.15`)
- **SDK:** `.NET 10.0.404`
- **Dependencies:** Harmony `3.0.5.0` (`2009463077`), Planetsmith `2.0.1` (`3773634615`, `63a723e`)
- **Test tools:** RimLogging (`3733484696`), Pickle (`3791648678`), runner seed `5122`
- **Load order:** Harmony → Core → (optional DLCs) → (VEF if needed) → Planetsmith → (optional compat mods) → RimLogging → Pickle → Planetsmith Local Weather → (optional test harness)

> **Review status (14 December 2026):** An independent Codex review of Task 09 found that some checks proved less than this page first said. The wording below has been corrected, and the affected checks are marked **rerun pending**. See the Task 09 review entry in [IMPLEMENTATION_PLAN.md](../IMPLEMENTATION_PLAN.md) §9.

---

## 1. Pure Logic & Rain Calibration

- **`tests/Climate.Tests` (`LocalWeather.Climate.Tests.csproj`):** **3,539 passed, 0 failed**. Covers invalid/NaN/infinite inputs, zero intensity and zero monsoon tuning, monotonicity, bounded extremes (including `Realistic` and `Extreme`), hemisphere sign alignment, 24-hour mean preservation, and landing preview thresholds.
- **`python3 weather_sanity.py` + C# port (`WeatherSimulation.cs`):**
  - 1,400 mm/year, strength `1.0` (30-year × 100-seed C# baseline): baseline summer/winter/annual `15.18% / 15.37% / 15.27%` vs Balanced `20.37% / 8.84% / 14.60%` (`−0.67` pts annual drift, `+11.53` pts separation; Python trial `14.56%` annual, `20.43% / 8.69%`).
  - Single-year C# model at `1,400 mm / 1.0`: `+11.78` pts separation, wetter summer in `86.5%` of years. At `2,000 mm / 0.75`: `+6.98` pts, wetter summer in `72.6%`. At `2,600 mm / 0.6`: `+4.67` pts, wetter summer in `64.7%`.

---

## 2. Settlement Parity (3 Fixed Seeds, 30% Coverage, 119,904 Tiles Each)

All four Task 09 profiles (`API-only`, `API-only + Location Matters`, `Balanced`, `Balanced + Location Matters`) matched Task 03's mod-absent controls **100% bit-for-bit** on biome digests, rainfall digests, temperature digests, 60-tile seasonal digests, all 91–101 NPC settlement lists, and 24-tile Location Matters `Desirability` breakdowns (both `default` and `zero_temperate_forest` modes).

| Profile | Runs | Seeds (`alpha`, `beta`, `gamma`) | `LargestDayNightChange` | Verdict |
|---|---|---|---|---|
| Absent vs `API-only` | `pickle-a6ycab8x` | `default` (91, 91, 99 NPCs) | `0.000 °C` | **PASS** (100% match) |
| Absent vs `API-only + LM` | `pickle-jxfda_sz` | `default` + `zero_temperate_forest` (94, 91, 101 NPCs; 0 in TemperateForest) | `0.000 °C` | **PASS** (100% match) |
| Absent vs `Balanced` | `pickle-j0oyt6yr` | `default` (91, 91, 99 NPCs) | `1.046 °C` | **PASS** (100% match) |
| Absent vs `Balanced + LM` | `pickle-j8owqlp2` | `default` + `zero_temperate_forest` | `1.046 °C` | **PASS** (100% match) |

---

## 3. Core Regression & 6-Archetype Elapsed Weather Matrix

Core suite passed **9/9** (`pickle-422nylma`, 0 errors/skips/flakes) covering `smoke`, `tile-climate`, `settlement-timing`, `weather-odds`, `landing-and-weather`, `daily-temperature`, `settings`, `@weather-matrix`, and `@wider-presets`. A post-review scoped Core regression (`pickle-6pqp5b8h`, **4/4** passed) verified exposing `Realistic` and `Extreme` in `settings.feature` (keeping `Balanced` as default) alongside `smoke`, `weather-odds`, and `daily-temperature`.

### 6-Archetype Elapsed Weather Matrix (`local-weather-parity-beta`, 30% coverage, seed `5122`)

**Rerun pending.** The control here is Balanced with seasonal rain and coastal fog switched off. Balanced day–night temperatures stayed on in both columns, so this is not a true `API only` or mod-absent control. Near freezing, that can affect which weather is eligible and how long it lasts. The matrix used one random seed and did not run `Realistic` or `Extreme`.

| Archetype | Tile & Coordinates | Biome / Climate | 60-Day (rain/fog off → `Balanced`) | 5-Year / 300d (rain/fog off → `Balanced`) |
|---|---|---|---|---|
| **Tropical monsoon** | `53393` (`-22.04°, 17.39°`) | `TropicalRainforest`, `2047 mm`, share `63.3%`, coast `+1.00` | Ann `25.61% → 25.51%`, Sep `+3.53 → +12.01` pts, DryW `109.7h → 115.9h` | Ann `18.78% → 19.91%`, Sep `+4.92 → +11.42` pts, DryW `136.9h → 154.4h` (max `417.4h → 570.4h`), `rainRateH 1352.7 → 1433.7`, `storm 276.0h → 260.9h` |
| **Non-monsoon control** | `39151` (`10.38°, 2.99°`) | `TropicalRainforest`, `2047 mm`, share `0.0%`, coast `0.00` | Bit-for-bit identical (`25.61%`, Sep `+3.53` pts) | Bit-for-bit identical (`18.78%`, Sep `+4.92` pts, `storm 276.0h`) |
| **Southern monsoon** | `65731` (`10.18°, -12.46°`) | `TemperateForest`, `1306 mm`, share `69.9%`, coast `-1.00` | Ann `17.66% → 13.61%`, Sep `+8.21 → +16.31` pts, Fog `88.6h → 98.2h` | Ann `13.12% → 11.74%`, Sep `−5.69 → +7.97` pts (local summer reversed), Fog `339.2h → 546.3h`, DryW `126.0h → 195.3h` |
| **Cold upwelling coast** | `10428` (`51.36°, 37.94°`) | `TemperateForest`, `359 mm`, `6.6 °C`, share `35.1%`, coast `-1.00` | Ann `4.15% → 4.15%`, Snow `36.0h → 36.0h` | Ann `2.53% → 2.61%`, Fog `149.5h → 175.3h`, Snow `86.0h → 95.8h` (`snowRateH 91.2 → 97.5`) |
| **Desert upwelling coast** | `8689` (`-26.58°, 36.79°`) | `Desert`, `420 mm`, `8.2 °C`, share `39.0%`, coast `-1.00` | Fog `0.0h → 0.0h`, Ann `7.30% → 7.30%` | Fog `0.0h → 0.0h`, Ann `2.63% → 2.63%`, Snow `56.1h → 56.1h` |
| **Mixed snow / rain** | `94487` (`36.02°, 27.16°`) | `Desert`, `371 mm`, `10.0 °C`, share `63.9%`, coast `0.00` | Ann `3.32% → 7.30%` (rain in summer, 0 snow in 60d) | Ann `1.23% → 2.48%`, Sep `+2.24 → +4.74` pts, Snow `27.8h → 27.8h` (`snowRateH 27.5 → 27.5`) |

- **Yearly rainy time:** it moved by +1.13 points at the tropical monsoon site and −1.38 at the southern one, inside the provisional 2-point target for warm sites. The test itself allowed 2.5 points. At the dry mixed snow/rain site it roughly doubled, from 1.23% to 2.48%. Do not describe yearly rain as unchanged everywhere.
- **Not measured:** lightning strikes, incident periods and the game's full weather transitions. Storm figures are hours of storm weather, and daylight is astronomical.
- **Fire-relief bypass (dry season on `53393`):** With `LargeFireDangerPresent = true`, `Rain` commonality stayed `46.592` (exact unpatched vanilla `46.592`).

---

## 4. Real-Time Paired Survival & Wider-Preset Evaluation

### Paired Live-Colony Survival (4 Sites × Two 48-Hour Real-Tick Windows, `local-weather-parity-beta`)

Measured via real `TickManager.DoSingleTick()` (`120,000` ticks in `Midsummer` day 20 + `120,000` ticks in `AutumnShoulder` day 40) across `Absent` (`pickle-6rfcy38y`), `API-only` (`pickle-bwznsyzp`), and `Balanced` (`pickle-no23tuy5`), using granite walls, walled crop plots (`5 Plant_Rice` + `5 Plant_Potato`, starting growth `0.100`), a powered `Heater` (target `21 °C`), and two world caravans:

| Site (`Tile`) | Window | `Absent` Out °C (Mean) / Crops / Growth | `API-only` Out °C (Mean) / Crops / Growth | `Balanced` Out °C (Mean) / Crops / Growth |
|---|---|---|---|---|
| **Temperate coast** (`13527`) | Midsummer | `12.7..28.6` (`20.6`) / `10/10` / `0.133` | `12.7..28.6` (`20.6`) / `10/10` / `0.133` | `13.8..27.5` (`20.6`) / `10/10` / `0.133` |
| **Temperate interior** (`43654`) | Midsummer | `17.8..34.1` (`25.5`) / `10/10` / `0.135` | `17.8..34.1` (`25.5`) / `10/10` / `0.132` | `16.8..35.1` (`25.5`) / `10/10` / `0.136` |
| **Frost margin** (`25676`) | Midsummer | `2.5..19.1` (`11.1`) / `10/10` / `0.130` | `2.5..19.1` (`11.1`) / `10/10` / `0.130` | `3.6..18.1` (`11.1`) / `10/10` / `0.130` |
| **Desert interior** (`50893`) | Midsummer | `15.8..32.0` (`23.5`) / `10/10` / `0.354` | `15.8..32.0` (`23.5`) / `10/10` / `0.354` | `14.7..33.1` (`23.5`) / `10/10` / `0.354` |
| **Temperate coast** (`13527`) | AutumnShoulder | `−8.1..11.4` (`1.7`) / `10/10` / `0.120` | `−8.1..11.4` (`1.7`) / `10/10` / `0.120` | `−7.1..10.4` (`1.7`) / `10/10` / `0.120` |
| **Temperate interior** (`43654`) | AutumnShoulder | `−11.8..3.9` (`−4.2`) / `10/10` / `0.103` | `−11.8..3.9` (`−4.2`) / `10/10` / `0.103` | `−12.9..5.0` (`−4.2`) / `10/10` / `0.104` |
| **Frost margin** (`25676`) | AutumnShoulder | `−21.0..−6.0` (`−13.1`) / `10/10` / `0.100` | `−21.0..−6.0` (`−13.1`) / `10/10` / `0.100` | `−19.9..−7.0` (`−13.1`) / `10/10` / `0.100` |
| **Desert interior** (`50893`) | AutumnShoulder | `−6.1..7.4` (`0.5`) / `10/10` / `0.220` | `−6.1..7.4` (`0.5`) / `10/10` / `0.220` | `−7.2..8.4` (`0.5`) / `10/10` / `0.227` |

- **Caravans:** Off-map caravan stayed identical across all three runs (`24.70..26.69 °C` Midsummer, `−1.37..−0.16 °C` AutumnShoulder). On-map caravan on tile `13527` matched the colony's outdoor temperatures (`12.73..28.56 °C` Absent/API-only vs `13.77..27.51 °C` Balanced in Midsummer; `−8.11..11.38 °C` vs `−7.06..10.35 °C` in AutumnShoulder).
- **Thermal health & heating:** `Heater` held indoor rooms around `14–21 °C` in `AutumnShoulder` (`5.6–19.9 °C` at `frost margin`). No heatstroke was recorded. Peak hypothermia severity was `0.337` outdoors and `0.323` indoors, both at `frost margin` under `Balanced`; the `Absent` peaks were `0.087` and `0.073`.
- **Pawn deaths (rerun pending):** seven test pawns died in `AutumnShoulder`, five under `API-only`, two under `Balanced` and none under `Absent`. The harness recorded neither the cause of death nor whether pawns stayed in their rooms, so temperature can be neither blamed nor ruled out.

### Wider-Preset Hourly Evaluation (153 Temperate Forest Tiles × 2 Years, `5501`–`5502`)

Evaluated to inform exposing `Realistic` and `Extreme` alongside `Balanced` (default).

**Rerun pending.** This study adds the seasonal and day–night terms but leaves out the game's random daily temperature variation, so it can miss hours that cross a heat or frost threshold. Sampling the game's real outdoor temperature for `Balanced` gave growth minima of `−2.39%` and `−2.11%` in the two years, against `−2.22%` here. The desert column covers year `5501` only. The study covers temperature, not the rain or fog strengths of the wider presets.

| Preset Trial | Intensity / Bounds | 153-Tile Growth Δ | 153-Tile Sowable Δ | Warm-Month `<-10 °C` Increases | Desert Interior `50893` (`hot>36 °C` / `<−10 °C`) |
|---|---|---|---|---:|---|
| **Gentle** (exposed) | `1.00` / `0.95–1.05` | `−0.74%..+0.54%` | `−0.98%..+0.85%` | `0` | `0h` / `0h` (factor `1.050`) |
| **Balanced** (exposed, default) | `1.00` / `0.85–1.15` | `−2.22%..+1.55%` | `−2.31%..+2.23%` | `0` | `8h` / `0h` (factor `1.150`) |
| **Realistic** (exposed) | `1.00` / `0.65–1.45` | `−4.41%..+1.98%` | `−3.46%..+4.43%` | `0` | `46h` / `9h` (factor `1.427`) |
| **Extreme** (exposed) | `1.50` / `0.55–1.60` | `−6.15%..+3.12%` | `−4.23%..+6.27%` | `0` | `66h` / `31h` (factor `1.600`) |

> Per owner decision, `Balanced` remains the default while both `Realistic` and `Extreme` (plus widened advanced day–night slider bounds up to `150%` strength and `0.55×–1.60×`) are selectable in Mod Options for players who want stronger regional variation.

---

## 5. Compatibility & Save Lifecycle Matrix

| Profile / Suite | Run ID | Passed | Key Verification |
|---|---|---|---|
| **Odyssey** (`smoke`, `weather-odds`, `daily-temperature`, orbit+pocket lifecycle) | `pickle-ve_gnis5` | `4/4` | Real `Drought` bypasses fog; `AsteroidBasic` orbit map (`0,1`, `250×250`) and `AncientHatch` pocket (`-1,0`) stay neutral across save reload + 600 ticks |
| **Anomaly** (`smoke`, `weather-odds`, `daily-temperature`, Anomaly weather defs) | `pickle-9dq1dtr2` | `4/4` | All 7 Anomaly `WeatherDef`s untouched (`WeatherFactor = 1`, exact vanilla odds) |
| **Dubs Bad Hygiene** `3.2.3260` (`smoke`, `weather-odds`, `daily-temperature`, DBH) | `pickle-pkfsir50` | `4/4` | `RainIrrigation` off/on × 1,200 ticks + reload without errors; 0 LW patches on DBH. Water collected and irrigation output were not measured (**rerun pending**) |
| **Location Matters + DBH** (`smoke`, `landing-and-weather`, `daily-temperature`) | `pickle-kzwu8mcb` | `3/3` | Clean coexistence across UI, landing traits, and temperatures. Rain irrigation was not exercised in this combination |
| **Alpha Biomes + Weather Reimagined + VEF** (`smoke`, custom pack) | `pickle-0wizx5wo` | `2/2` | 20 Alpha Biomes tiles formatted without exceptions (text not checked); odds for 11 custom `WeatherDef`s untouched before reload, no errors after it |
| **Tilt the Planet!** (`smoke`, `DailyTemperature = false`) | `pickle-qs1wun0o` | `2/2` | Non-vanilla daily offsets present with LW temperature off (`maxDiffFromVanilla = 0.49 °C`), and LW temperature stays off after reload. Not compared with a Tilt-only baseline; LW rain/fog not checked here |
| **Consumer API v1** (present & absent) | `pickle-v31x3bhe`, `pickle-oz32glm2` | `1/1`, `1/1` | `OptionalClimate` reads tile `4000` when present and degrades cleanly when absent |
| **Add LW to existing Planetsmith save** + **Older Core-only save** | `pickle-2hsgqc1x`, `pickle-wuvbzbc3` | `1/1`, `2/2` | `perf-3map.rws` answers climate, condition and modifier queries on reload (active gameplay features not asserted); `local-weather-added.rws` XML lists LW only in `<modIds>`/`<modNames>` (4 lines total); `core-only-legacy.rws` stays safely neutral |
| **Remove LW (Core, Odyssey orbit+pocket, Location Matters)** | `pickle-udqesuhv`, `pickle-hxbf_93q`, `pickle-39_zhs7a`, `pickle-tu_hhm0r`, `pickle-5oe2tvrs` | `5/5` runs | Two runs create the saves and three load them without Local Weather, tick, and save again cleanly |

---

## 6. Performance Profiling (Diagnostics Disabled, Warmed 600 Ticks + 3 × 3,000 Ticks)

| Metric | `Absent` (`pickle-ceuc519g`) | `API-only` (`pickle-3tfvcrn4`) | `Balanced` (`pickle-yvhxf7ad`) |
|---|---|---|---|
| **30% Worldgen (3 seeds median)** | `1,847.5 ms` (`[4746.7, 1847.5, 1667.8]`) | `1,862.8 ms` (`[3368.9, 1862.8, 1651.8]`) | `1,850.4 ms` (`[3493.5, 1850.4, 1584.4]`) |
| **1-Map Tick Median / Mean** | `0.1805 ms` / `0.2033 ms` | `0.1839 ms` / `0.2116 ms` | `0.1768 ms` / `0.1995 ms` |
| **1-Map p95 / p99 / Max** | `0.3245` / `0.6478` / `16.764 ms` | `0.3420` / `0.6290` / `19.463 ms` | `0.3139` / `0.6136` / `19.541 ms` |
| **1-Map Allocations / Tick** | `1,153.0 B` | `1,169.8 B` | `1,147.0 B` |
| **3-Map Tick Median / Mean** | `0.1957 ms` / `0.2220 ms` | `0.1695 ms` / `0.1876 ms` | `0.1689 ms` / `0.1802 ms` |
| **3-Map p95 / p99 / Max** | `0.3851` / `0.6420` / `21.254 ms` | `0.3527` / `0.5547` / `8.060 ms` | `0.3307` / `0.5582` / `8.292 ms` |
| **3-Map Allocations / Tick** | `1,506.3 B` | `1,377.1 B` | `1,382.8 B` |
| **`OffsetFromSunCycle` (200k calls)** | `43.8 ns/call` (`40 B`) | `63.8 ns/call` (`0 B`) | `229.4 ns/call` (`0 B`) |
| **`CurrentWeatherCommonality` (200k, reflection)** | `384.1 ns/call` | `367.6 ns/call` | `968.8 ns/call` |

> **Inconclusive against the `< 1%` target; rerun pending.** Each setup was measured in three consecutive blocks from one loaded save. Block medians ranged over `0.13–0.20 ms` on one map and `0.10–0.21 ms` on three, far more than 1%. `API-only` was 1.9% above `Absent` on one map, while `Balanced` was below it. The **0 bytes allocated** over 200,000 calls to the temperature hook is supported.

---

## 7. Real-Pointer HUD Tooltip & Dual-Row Terrain UI (`pickle-w_tf4r_h`, Watch Mode)

- **Dual-row Terrain tab (`task09-terrain-both-rows`):** Inspected tile `17103` (`Local weather: Summer rains, drier winters · Coastal fog`, `Day–night difference: 12C (usually 14C)`) scrolled into view with `Prefs.DevMode = false`. Visual inspection confirmed crisp text and zero overlap.
- **Real OS pointer hover (`task09-live-hud-tooltip` & `task09-live-hud-tooltip-dev`):** Warped the macOS cursor onto `WeatherManager.DoWeatherGUI` via CoreGraphics (`CGEventPostToPid`, UI coords `(2513, 1407)` inside rect `(2338, 1389, 230, 26)`), waited past `TipSignal.delay`, verified `0x4C570106` active alongside vanilla's `Rain` tooltip, and inspected both non-dev and dev screenshots cleanly.

---

## 8. Reproduction Commands & Coverage Gaps

```bash
DOTNET_CLI_HOME=/tmp/dotnet-cli-home /opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release --disable-build-servers
python3 weather_sanity.py
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile .local/gamedata-task09-core --reports .local/test-runs --filter 'smoke.feature,tile-climate.feature,settlement-timing.feature,weather-odds.feature,landing-and-weather.feature,daily-temperature.feature,settings.feature,@weather-matrix,@wider-presets' --seed 5122 --minutes 12
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile .local/gamedata-task09-core --reports .local/test-runs --mode watch --filter '@real-pointer' --seed 5122 --minutes 4
```

**Coverage gaps:**
- Royalty, Ideology and Biotech have not been active in any test profile.
- The checks marked **rerun pending** above.
- No dedicated Odyssey storm run; lightning, incident periods and full weather transitions were not measured.
- Windows x64 runtime has not been tested locally (macOS arm64 only).
- Multi-year continuous map simulation relies on deterministic `WeatherDecider` stepping (`60d` / `300d` / `600d`) and paired `48h` real-tick windows (`Midsummer`, `AutumnShoulder`) rather than multi-year real-time play.
- Off-main-thread caravan camp/settle map creation remains code-inspected rather than live-tested.
- Steam Workshop `About/Preview.png` and gallery media belong to `showcase-capture` (deferred to owner/capture phase).
