# Local Weather — Release Verification Results

**Verification baseline (14 December 2026):**
- **OS / Hardware:** macOS arm64 (Apple M5, 2560×1640 Retina / 1280×820 logical window, 100% UI scale unless noted)
- **Game:** RimWorld `1.7.5028 rev893` (Waylith CLR `.NET 10.0.15`)
- **SDK:** `.NET 10.0.404`
- **Dependencies:** Harmony `3.0.5.0` (`2009463077`), Planetsmith `2.0.1` (`3773634615`, `63a723e`)
- **Test tools:** RimLogging (`3733484696`), Pickle (`3791648678`), runner seed `5122`
- **Load order:** Harmony → Core → (optional DLCs) → (VEF if needed) → Planetsmith → (optional compat mods) → RimLogging → Pickle → Planetsmith Local Weather → (optional test harness)

> **Review status (14 December 2026):** R1b, R2 and R3b were accepted on Planetsmith 2.0.1. The 2.2.0 reruns passed R4 and R6. R5 recorded a three-map performance target miss. See the record in the [Task 09 handoffs](../IMPLEMENTATION_PLAN.md#9-working-across-coding-tools).

---

## Task 11 · Storms, typhoons, tornadoes, temperature extremes & Weather tab (11a–11j) · 20 December 2026

**Setup.** macOS arm64, windowed `1600×900` / `1280×820`, RimWorld `1.7.5041 rev1065`, Harmony `3.0.5.0`, Planetsmith `2.3.1`, Planetsmith - Settlements Addon `1.0.1`, seed `5122`, tuning frozen at `8abd203` (`git diff 8abd203 HEAD -- src/Climate/` shows only 5 read-only query lines in `src/Climate/TyphoonSchedule.cs` from `a561d96`). Full record in [IMPLEMENTATION_PLAN.md](archive/IMPLEMENTATION_PLAN_1.0.0.md#audit-11j).

**Detailed reports:** [STORM_AUDIT.md](STORM_AUDIT.md) · [STORM_FIXTURES.md](STORM_FIXTURES.md) · [TEMPERATURE_EXTREMES.md](TEMPERATURE_EXTREMES.md) · [TEMPERATURE_VARIATION.md](TEMPERATURE_VARIATION.md) · [STORM_REGIONS.md](STORM_REGIONS.md) · [STORM_SCHEDULE.md](STORM_SCHEDULE.md) · [STORM_PRESENTATION.md](STORM_PRESENTATION.md) · [STORM_FLOODING.md](STORM_FLOODING.md) · [TYPHOON_OUTLOOK.md](TYPHOON_OUTLOOK.md) · [COMBINED_HAZARDS.md](COMBINED_HAZARDS.md) · [HOLDOUT_CONFIRMATION.md](HOLDOUT_CONFIRMATION.md) · [RAIN_SNOW_CALIBRATION.md](RAIN_SNOW_CALIBRATION.md).

| Stage | Result |
|---|---|
| `11a–11g-3` (Gates A–E & tornado closure) | Completed on `local-weather-11-dev`; storm schedule, presentation, flooding, typhoons, two-type tornadoes (`1–10` typhoon spin-ups by strength scaled by map area + mid-latitude supercells) and combined hazards verified. |
| `11h` held-out confirmation (`local-weather-11-confirm`, Gate F) | **5/5** saved `summary.json` passes (`pickle-kua0x4d5`, `pickle-1mdxt27d`, `pickle-5cubl8tp`, `pickle-om7gf3cn`, `pickle-bwur73r4`): 0 Gate A ±5 pp misses, 0 reload/parity diffs, Round 3 temperature incidents verified. Honest zeros (role `7` typhoons, role `8` settled, role `4b` supercells) and `4a` DLC biome difference recorded. |
| Gate F wildlife temperature filter | **1/1** (`pickle-sau8c307`). |
| `11i-1` runtime integration & review fixes | **10/10** saved `summary.json` passes (`pickle-gmulzy8x`, `pickle-stl3iscs`, `pickle-90wuvytq`, `pickle-t_whzudv`, `pickle-r0u8fqtz`, `pickle-ziszu6ul`, `pickle-obvsb5hr`, `pickle-ccms0e3h`, `pickle-mfqyj30i`, `pickle-3hvs4fa0`), including mid-storm/tornado save removal, consumer forecast hooks, overlapping tornado letters, locked Terrain filtering, and quest/reload/orbit/pocket/world-switch temperature checks. |
| `11i-2` Weather tab, calibration, alerts, sunset & coast | **9/9** saved `summary.json` passes (`pickle-jr7t4p2b`, `pickle-xuiau78f`, `pickle-95em22on`, `pickle-kj0ek1i7`, `pickle-kzvernlf`, `pickle-aay0f6xs`, `pickle-cjswtt5u`, `pickle-7jgpq902`, `pickle-tqi85hp0`); post-`5af5ff4`/`f08410b` live UI confirmation deferred post-Task 13. |
| `11j` offline audit (25 final passes verified, out of 44 runs since the freeze, [14 failed](archive/IMPLEMENTATION_PLAN_1.0.0.md#fixes-11j)) | Zero game launches per [deferred confirmation](archive/IMPLEMENTATION_PLAN_1.0.0.md#deferred-confirmation). All 5 Release `.csproj` builds clean (`0` warnings, `0` errors), `Mod/1.7/Assemblies/` contains only `LocalWeather.dll`, `tests/Climate.Tests` (`13,820 passed, 0 failed`), `tests/ReleaseChecks` (`53 tests OK`), `weather_sanity.py` matches baseline, XML validation passed. |

**Deferred post-Task 13 live checks (unverified — NOT passed):**
- **UI & Localization:** centered card alignment (`9160ee2`), volcanic winter whiskers, inland passing-front outlook/card copy, and localized layouts (English, Simplified Chinese, Japanese) at 100%, 125% and 150% scale across C/F/K, pre-landing vs. in-play, single & pinned sites, and live-drawn locked/hidden `WeatherAccess` sections.
- **Targeted Task 11 gameplay & alerts:** multi-colony typhoon alerts (bell, pulse, click cycling, `"{colony} · {signs}"` prefix, short notice, reload); `TorrentialLetterPatch` save/reload deduplication; live storm flood eligibility post-integration; squall tornado letters and one storm crossing two colonies; `weather-tab` and `storm-integration` reruns post-`5af5ff4`/`f08410b`; `ReleaseMatrixSteps` capability-bit check; older `ConsumerSmoke` scenarios under default-on storms; older storm, river and typhoon scenarios under the new settings path; Typhoons card and text from real tracks (a temperate coast, a west coast, a rare site and an inland site, before landing), with the time the first click takes.
- **Performance:** warmed 1-map and 3-map tick timing in clear weather and active storms plus frame rate / world-map stripe redraw check (11i-1 3-colony clear-weather readings `−0.3%` / `+6.2%` were inconclusive against the provisional 1% target).
- **Compatibility & Platform:** optional visual mods (`Realistic Rain`, `Weathering`, `Weather Reimagined` on 2.3.1 + Task 11); `Tilt the Planet!` on Planetsmith 2.3.1 (not installed on Mac); Windows release pass.

---

## Task 10 regional wind regression gate (10g) · 17 December 2026

Antigravity ran the gate and Claude reviewed it on 18 December 2026. Full record, including every run ID: [10g in the plan](archive/IMPLEMENTATION_PLAN_1.0.0.md#10g-regression-gate).

**Setup.** macOS arm64, windowed 1280×820, RimWorld `1.7.5041 rev1065`, Harmony `3.0.5.0`, Planetsmith `2.3.1` (`3773634615`), RimLogging `3733484696`, Pickle `3791648678`, runner seed `5122`. Regional wind on unless a row says otherwise. Runs and profiles are under `.local/wind/10g/`.

**Result.** 60 windowed launches. 58 passed. Two failed on test assumptions that predated wind (preset capabilities and the order of a test pin), and both passed after the test fix. Three runs were repeated after Claude's review tightened two tests, and all passed. No Local Weather errors in any passing run. Release builds had 0 warnings, the 13,810 offline checks passed and `weather_sanity.py` matched its baseline.

| Area | Result |
|---|---|
| Production boots without Pickle | Existing profile: Local Weather started once with no errors. Fresh profile: regional wind turned on and saved. |
| First-run wind choice | Fresh profile on, existing profile off, unknown profile left without a settings file. `settings.feature` passed 5 launches in a row. |
| Core suite | 11/11, plus season notices, wind direction, wind cost (0 bytes allocated), weather fixtures and wider presets, and the Weather tab on a migrated profile. |
| Regional wind in play | Two surface maps get different factors. Wind off is bit for bit the game's own wind. After switching worlds the factor follows the new world. Survey, trial, Atmosphere Overhaul, 10e balance, DBH and VFE Power wind features all passed again. |
| API consumer | A separate test mod bound v1 with and without Local Weather. It saw the wind flags and read the same factor as the API on real maps. |
| Settlement parity | 8 launches and 5 comparisons, identical bit for bit across Core, Location Matters (default and zeroed Temperate Forest) and Planetsmith - Settlements Addon 1.0.1. |
| Saves | Older Core-only save: neutral wind, and the missing-inputs warning appeared exactly once. Adding Local Weather to a three-map save: rain, fog, temperature and wind all active. Removal from Core, Location Matters and Odyssey orbit and pocket saves: clean. |
| DLCs | Odyssey 5/5 (orbit and pocket wind neutral, no warning), Anomaly 2/2, all five DLCs 3/3, Royalty, Ideology and Biotech alone 3/3 each. |
| Other mods | Atmosphere Overhaul and Seasonal Weather notices, DBH, Location Matters with DBH, Alpha Biomes with Weather Reimagined, Predictable Weather and Dynamic Atmosphere passed, the last two each with one expected skip. |

**Not run.** `wind-energy` and `wind-ticks` (their measurements were accepted at Gates B and C), the long weather matrix and paired survival runs (the wind hook doesn't touch weather odds or the solar offset), the real-pointer run (it takes over the mouse), Tilt the Planet! (not installed on this Mac) and Windows.

---

## Planetsmith 2.2.0 rerun · 14 December 2026

Game runs in this section used the 1.7 Workshop DLL for Planetsmith 2.2.0, matched to checkout `1ca627b`, whenever Planetsmith was enabled. The original runs in the numbered sections used Planetsmith 2.0.1 (`63a723e`) when enabled. The pure tests, Python comparisons and Core-only legacy save creation used no Planetsmith DLL.

| Check | Pickle run | Result |
|---|---|---|
| VeryHigh monsoon before the fix | `pickle-1tpjo8v9` | Reproduced the missing raw strength and rain share on tile 116869. An earlier sandboxed attempt (`pickle-t5omuz3m`) aborted before mod load. |
| VeryHigh monsoon after the fix | `pickle-f14sr4yz`, `pickle-fgjmm8fm` | API strength 1.6528, share 70.18%, live midsummer Rain odds 7.4798 against the unpatched 4.9588. The [Terrain tab screenshot](../.local/task09-ps220/pickle/pickle-fgjmm8fm/pickle-reports/screenshots/manual--wet-world-monsoon-terrain--step0.png) shows “Summer rains, drier winters.” |
| Core smoke, tile climate, weather odds, daily temperature, settings, landing and weather | `pickle-4idnj2cx`, `pickle-uxk5_msc`, `pickle-ckj0s5d4`, `pickle-au7d20bg`, `pickle-7dn0qxgf`, `pickle-b87vjlrf` | All six passed. |
| R1b weather fixture audit | `pickle-o9docxlg` | All six locked tiles still meet their original climate criteria. The matched tropical sites differ by 0.014 mm annual rainfall. No replacements. |
| R3b survival fixture audit | `pickle-xdomfgc2` | The original four climate rankings still select tiles 13527, 43654, 25676 and 50893. No replacements. |
| R1b matrix, absent and four present setups | `pickle-93hpfpkw`, `pickle-ujne6wzf` | Both runs and the locked comparison passed. The 4,800 absent and 19,200 present rows match their 2.0.1 counterparts exactly. |
| R3b survival, absent, API-only and Balanced | `pickle-wfhhh7ac`, `pickle-2l6n2_ge`, `pickle-z6qs3va0` | All three passed and paired. Balanced reproduced 36 autumn cold losses at the temperate interior versus 22 in each control. No other site or window had additional Balanced losses. [Paired results](../.local/task09-ps220/survival-comparison.txt) |

Balanced warm-site annual rain drift was −0.34 points (95% interval −0.62 to −0.07) at the tropical site and −0.29 (−0.57 to −0.01) at the southern site. Seasonal separation gained 8.62 points (8.02 to 9.21) and 7.43 (6.82 to 8.04). Cold-coast fog rose 22.23 hours (7.87 to 36.60). API-only matched absent in every paired row. The non-monsoon control, zero desert fog and fire-relief bypass also passed. The mixed site's rain rose 0.29 points (0.15 to 0.44) and snow rose 1.45 hours (−3.58 to 6.49) under Balanced. [All R1b estimates](../.local/task09-ps220/weather-comparison.txt)

All five Release projects built with warnings treated as errors. The standalone climate suite passed 3,539 checks.


### Compatibility and DLCs on 2.2.0

| Profile | Pickle run | Result |
|---|---|---|
| Royalty only | `pickle-3s_upro0` | 3/3, smoke, weather odds and daily temperature. |
| Ideology only | `pickle-0zul8ei9` | 3/3, same checks. |
| Biotech only | `pickle-p_4lwqny` | 3/3, same checks. |
| Core hourly preset study | `pickle-dfn3fc73` | 1/1. Sampled 153 temperate tiles and five named sites across both local years. Balanced stayed within ±2.29% and added no warm-month cold-risk hours. Extreme missed the 5% growth bound both years and the sowing bound in year 5502. |
| DBH and DBH + Location Matters | `pickle-i9xjfqi8`, `pickle-29s9rtwo`, `pickle-rjkqswm0`, `pickle-0_f2o26p` | Four-scenario suites and both standalone weather-odds reruns passed. DBH collection and irrigation matched with seasonal odds off and on, before and after reload. At rain rate 1, the Water Butt gained one unit per interval. With irrigation enabled, the measured soil gain was 1.50 units in DBH and 1.74 or 1.98 with Location Matters. With irrigation disabled it stayed at zero. Clear weather gave zero across both outputs. The fixture directly stepped the DBH collector and cell-update methods at a fixed rain rate. |
| Alpha Biomes + Weather Reimagined | `pickle-j5g4hdmh` | 2/2. Eleven Alpha Biomes weather definitions kept exact game odds and neutral modifiers. Twenty custom-biome tiles formatted cleanly. Weather Reimagined supplied the Rain overlay before and after reload. |
| Anomaly | `pickle-hkffie9s` | 4/4. All seven Anomaly weather definitions retained vanilla odds and neutral modifiers. |
| Odyssey | `pickle-xd5jk_8z`, `pickle-ljzzicwi` | 4/4 for the DLC suite and 1/1 for the positive storm check. Sandstorm, Blizzard and TorrentialRain kept exact live and game odds before and after reload. The second run used temporary positive biome weights because all three storms had zero natural odds on the lifecycle map. |
| Settlement timing | `pickle-f2k8f2eg`, `pickle-u_axhb0o` | Core and Location Matters passed. Early calls exposed the phase with no rain factor. The first NPC placement exposed both, with zero RNG drift. |
| Terrain and real-pointer HUD | `pickle-ni4gwlot`, `pickle-nuad_s4a` | Core and Location Matters + DBH passed. The exact seasonal rain, coastal fog and day–night values were asserted before and after reload. The Location Matters landing check also rendered the Desirability gizmo next to the Terrain tab at 100% and 125% scale. |
| Settlement parity | `pickle-lce9csdh`, `pickle-5e3_mnc8`, `pickle-obuhffrt`, `pickle-1ltjpv4h`, `pickle-0jaq8ag5`, `pickle-4ocslsh0` | All six profiles and all four comparisons passed. Absent, API-only and Balanced matched across three seeds, with Location Matters default and zero TemperateForest weights also covered. |
| Tilt the Planet! | `pickle-v5lexdwt`, `pickle-aap8jzv4`, `pickle-kjaxrll6` | Created a Tilt-only save and verified all 24 hourly offsets bit for bit with Local Weather temperatures disabled, before and after reload. The first comparison (`pickle-m1xw6bwj`) missed the Harmony control setup on save load. The second (`pickle-38wjodak`) exposed precision loss in JSON float serialization. The final paired comparison serialized float bits and passed. |
| Optional API consumer | `pickle-2y7sh_vf`, `pickle-tct3x1ko` | The independent consumer bound API v1 when Local Weather was active and returned unavailable with Local Weather absent. |
| Save lifecycle | `pickle-txxbt7l7`, `pickle-_k3bh3bn`, `pickle-4ggrgl53`, `pickle-v3lcilk6`, `pickle-_43ng14g`, `pickle-bb43e23s`, `pickle-spcap590`, `pickle-u6qkeiuc` | Core legacy creation and continuation, removal on Core, Location Matters and Odyssey, and adding to a previously generated 2.2.0 save all passed. On the added save all three gameplay capabilities were enabled and each produced a non-neutral modifier across the three maps, before and after reload. The Local Weather package ID appeared only in save metadata. |

The DLC checks cover isolated profiles. Royalty, Ideology and Biotech interactions with each other and with third-party mods were outside this gate.

### R5 paired performance on 2.2.0

Four blocks independently launched Absent, API-only and Balanced against byte-identical one-map and three-map saves. Blocks 2 and 4 reversed the setup order. Each save warmed for 600 ticks, then measured 9,000 ticks in three blocks. Diagnostics were off. All 36 Pickle scenarios completed.

| Block | Absent | API-only | Balanced |
|---|---|---|---|
| 1 | `pickle-o76ruu9i` | `pickle-26umfkmi` | `pickle-a1ruepr9` |
| 2 | `pickle-0q8hyvqx` | `pickle-c65yihz3` | `pickle-yvnejg35` |
| 3 | `pickle-ugipkrr_` | `pickle-3g4bcku0` | `pickle-fzsyesod` |
| 4 | `pickle-qul5q02i` | `pickle-lbqedqaj` | `pickle-qnv20w9o` |

Paired differences are treatment minus Absent within each block. Ranges are the observed minimum and maximum.

| Map count | Metric | Absent median | API-only paired median [range] | Balanced paired median [range] |
|---|---|---:|---:|---:|
| 1 | Median tick | 0.06900 ms | +0.15% [−0.58%, +3.18%] | −0.72% [−1.01%, +1.75%] |
| 1 | p95 tick | 0.11340 ms | +0.00185 [−0.00040, +0.00550] ms | +0.00065 [−0.00090, +0.00090] ms |
| 1 | p99 tick | 0.19500 ms | +0.00885 [+0.00240, +0.01470] ms | +0.00480 [−0.00320, +0.01140] ms |
| 1 | Process bytes/tick | 1,119 B | +16.34 [−6.66, +24.94] B | +1.18 [−5.80, +11.13] B |
| 3 | Median tick | 0.08215 ms | +8.65% [0.00%, +16.79%] | +7.31% [+0.24%, +9.76%] |
| 3 | p95 tick | 0.13450 ms | +0.00840 [−0.00090, +0.02120] ms | +0.00830 [−0.00140, +0.01250] ms |
| 3 | p99 tick | 0.20040 ms | +0.01035 [−0.00680, +0.02890] ms | +0.01025 [−0.00570, +0.01420] ms |
| 3 | Process bytes/tick | 1,219 B | −10.80 [−63.60, +24.97] B | −4.96 [−62.25, +22.13] B |

**One map was inconclusive. Three maps missed the provisional under-1% target on the measured median.** Balanced increased the median by 0.00600 ms in three maps. Three of four Balanced pairs exceeded 1%. API-only also showed higher three-map median times. This experiment leaves the source of the difference unresolved. The direct solar-offset loop measured 0 B over 200,000 calls in all eight present runs. Process-wide allocation sampling leaves the whole-tick allocation claim inconclusive.

Balanced weather selection commonality added a paired median 248 ns per call (231–337 ns) in the reflection-based microbenchmark. The solar offset hook added 102 ns (93–105 ns). The median paired worldgen difference was −11 ms (−174 to +196 ms). The [full performance comparison](../.local/task09-ps220/perf-comparison.txt) includes all individual values.


### R5 three-map diagnosis · 14 December 2026

**The gameplay hooks do not explain the prior 0.00600 ms gap at this resolution.** The same-state spread makes the 1% goal unresolvable here. Task 09 stays open. The largest repeatable pattern follows launch position. Every first block took about 0.104 ms per tick, whichever state ran first. Later blocks in those processes fell to about 0.020 ms. This points to process warmup or other run-order effects. The experiment cannot identify a particular compiler, scheduling or hardware mechanism.

#### Protocol and controls

The [rules recorded before timing](archive/IMPLEMENTATION_PLAN_1.0.0.md#r5-analysis-rules) use the prior paired microbenchmarks above. Windowed Core on RimWorld 1.7.5028 rev893 loaded Harmony, Core, Planetsmith 2.2.0, RimLogging, Pickle, optionally Local Weather, and ConsumerSmoke in that order. The mod runtime came from `da630ce`. The Steam client was unavailable to RimWorld. Initial counter attempt `pickle-mkv2u1ux` could not load Harmony and was stopped before any block or summary. For all retries and measurements the same installed Workshop dependencies were linked locally. The Planetsmith DLL matched the checkout (SHA-256 prefix `b7319d9a`). Successful logs contained Steam initialization and Unity shutdown allocation warnings. Neither is a measure of per-tick allocation.

Each profile used a copy of the matching `.local/task09-ps220/perf-*/Config` (API-only for switches) and the Absent `perf-3map.rws` (SHA-256 `06ca621e82c23ed65d7cc3c626dc1455595936c908a8375f3abde850ca367c83`). Pickle seed 5122, fast mode, one game at a time. Before each block Pickle reloaded the save. The step then applied the condition, disabled diagnostics and reset Verse RNG to 5122 for 9,000 warmup and 9,000 measured calls to `DoSingleTick`. Each block restored settings and patches in a finally block. [Local evidence](../.local/task09-r5-diagnosis/) contains the runner, profiles, Pickle logs and `<profile>/r5-<block>.json` with 18,000 ordered count or stopwatch buckets and per-map snapshots before warmup, before measurement and at the end. Divide elapsed values by Frequency for seconds. No trimming or discarded completed blocks.

#### Call counts

Separate `@r5-count` launches used test-only Harmony prefixes and no stopwatch. API-only `pickle-4bm9gv2j` and Balanced `pickle-f8way2d2` each recorded 480 solar calls and 10 weather calls over the measured 9,000 ticks. Both began at game tick 29. Prefixes were removed and checked before exit. Timing used fresh processes without counters.

| Hook | Calls/tick median, mean, p95, max | API-only ns/call → mean ns/tick | Balanced ns/call → mean ns/tick |
|---|---|---|---|
| GenTemperature.OffsetFromSunCycle | 0, 0.053333, 0, 4 | 15.83625 → 0.8446 | 101.85850 → 5.4325 |
| WeatherDecider.CurrentWeatherCommonality | 0, 0.001111, 0, 10 | 0.53625 → 0.0006 | 248.22775 → 0.2758 |

Mean counts times prior median paired increments give **0.845 ns/tick for API-only and 5.708 ns/tick for Balanced**. Even the latter is under 1% of the 800 ns budget and under 0.1% of the 6,000 ns observed gap. This estimates direct work only. The reflection-based odds loop had a noisy API-only increment spanning zero. The sum of mean costs does not predict the exact median or indirect simulation changes.

#### Within-process switches

Each row is one fresh launch of `@r5-switch-1`, `-2` or `-3`. R keeps Local Weather loaded in API-only with just the two gameplay postfixes removed. A has both hooks in API-only and B has both in Balanced. Units below are µs/tick. Differences compare the averages of each state's two block medians within the launch.

| Pickle run | Order | Six block medians in order | A−R | B−R |
|---|---|---|---:|---:|
| `pickle-kuflt0y0` | RABRAB | 104.958, 84.7705, 20.375, 19.625, 20.375, 19.833 | −9.71875 | −42.1875 |
| `pickle-s76vsbm4` | ABRABR | 103.333, 27.750, 20.541, 20.208, 20.958, 19.834 | +41.583 | +4.1665 |
| `pickle-5eoa80vg` | BRABRA | 103.250, 41.375, 20.208, 20.333, 21.125, 19.833 | −11.2295 | +30.5415 |

A−R median −9.719 µs [−11.230, +41.583], B−R +4.167 µs [−42.188, +30.542]. Both changed sign and fell within the maximum absolute same-state change of **85.333 µs** (nine repeats, median 20.250, minimum 0.375). Both count estimates were below 0.8 µs, triggering the fresh comparison. The noise alone exceeds 1% by more than two orders of magnitude.

The 3,000-tick segment medians show incomplete settling. First measured minus last warm was +0.073 µs median [−59.563, +1.625], exceeding 0.8 µs in absolute value in 5/18 blocks. Last minus first measured was −3.094 µs [−72.146, −1.374], exceeding 0.8 µs in all 18. Neither change exceeded the repeat maximum. In launch 1 block 2 the six medians were 103.229, 115.105, 120.792, 103.271, 89.042 and 31.125 µs.

Pickle's loader advanced the tick-6 save to 30–31 on first load and 39 thereafter. The RNG reset cannot undo that phase difference. All switched snapshots had 29 spawned pawns, three free colonists and 29 current jobs. Total things began at 8,168, ranged from 8,169–8,180 after warmup and ended at 8,164–8,184. Job mixes differed across all 18 measurement starts. Weather began measurement Clear/Rain/Clear, ending that way 14 times and with Rain or Fog on map one twice each. Even repeated states diverged.

#### Fresh launches

Each `@r5-fresh` process measured one block. Even pairs launched API-only first. Times are µs/tick.

| Pair | Absent run | Median | API-only run | Median | API-only − Absent |
|---|---|---:|---|---:|---:|
| 1 | `pickle-ssxlxeo9` | 103.667 | `pickle-gx2rme24` | 104.083 | +0.416 |
| 2 | `pickle-h0ol4dz8` | 103.916 | `pickle-7zbflun3` | 108.208 | +4.292 |
| 3 | `pickle-x_0qzms_` | 104.6875 | `pickle-d43u2xec` | 103.166 | −1.5215 |
| 4 | `pickle-wut953yq` | 103.875 | `pickle-cz2lxc6r` | 104.625 | +0.750 |

The prior API-only gap did **not** persist under the locked rule. Paired median +0.583 µs [−1.5215, +4.292], or +0.56% [−1.45%, +4.13%]. Three pairs were positive. Only one exceeded +1%. The first measured segment differed from the last warm by −4.135 µs median [−5.750, +5.730] and the last measured from the first by −11.105 µs [−23.855, −10.125]. All 16 absolute changes exceeded 0.8 µs and none exceeded switched repeat noise.

Initial ticks were 29–31. Every snapshot had 29 pawns with jobs, three free colonists and Clear/Rain/Clear weather. Things rose from 8,168 to 8,170–8,176 before measurement and ended at 8,164–8,174. Job mixes at measurement start differed in all eight launches. This comparison changes the warmup, preceding workload and Steam availability from the historical experiment. It cannot isolate which changed the result. These checks leave one-map performance, whole-tick allocations and other colony sizes unresolved. No runtime optimization is supported by these data.

**Review, 14 December 2026.** The raw data reproduced these results. The 85.333 µs repeat noise includes the first two blocks of each launch, before timings settled. In blocks 3–6 the mean medians were 20.28 µs (hooks removed), 20.16 µs (API-only) and 20.38 µs (Balanced), and identical states differed by up to 1.5 µs. That split was made after the results were known. The owner accepted R5 with the whole-tick 1% test unresolved. [Review and decision](archive/IMPLEMENTATION_PLAN_1.0.0.md#review-of-the-r5-diagnosis--accepted--14-december-2026--claude)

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

The original Task 09 Core suite passed **9/9** (`pickle-422nylma`, 0 errors/skips/flakes) covering `smoke`, `tile-climate`, `settlement-timing`, `weather-odds`, `landing-and-weather`, `daily-temperature`, `settings`, `@weather-matrix`, and `@wider-presets`. A post-review scoped Core regression (`pickle-6pqp5b8h`, **4/4** passed) verified exposing `Realistic` and `Extreme` in `settings.feature` (keeping `Balanced` as default) alongside `smoke`, `weather-odds`, and `daily-temperature`.

### Paired 6-Archetype Elapsed Weather Matrix

#### R1b · Passed · 14 December 2026

The Core matrix used 200 fixed weather seeds at each warm site and 100 at each other site, in each of five setups. Commit `269bc82` fixed the seeds and decision rules before launch. Each 95% Student t interval uses one five-year paired difference per seed. Seasonal separation is the change in summer-minus-winter rainy-time share against the mod-absent control. Pickle passed in both profiles, and the comparison verified exact absent/API-only equality in all 4,800 rows and matched the fixtures in all 19,200 present rows. [Absent run `pickle-l77fjxa9`](../.local/test-runs/pickle-l77fjxa9/pickle-reports/summary.json) · [Present run `pickle-o2rc5jmd`](../.local/test-runs/pickle-o2rc5jmd/pickle-reports/summary.json) · [All paired estimates by preset and site](../.local/task09-r1b-r3b/weather-comparison.txt)

| Balanced target | Seeds | Mean difference [95% CI] | Result |
|---|---:|---:|---|
| Tropical annual rainy time within ±2 points | 200 | −0.342 [−0.620, −0.065] points | Pass |
| Tropical seasonal separation gain ≥5 points | 200 | +8.615 [+8.022, +9.208] points | Pass |
| Southern annual rainy time within ±2 points | 200 | −0.294 [−0.574, −0.014] points | Pass |
| Southern seasonal separation gain ≥5 points | 200 | +7.426 [+6.815, +8.037] points | Pass |
| Cold-coast fog gain >0 hours | 100 | +22.231 [+7.865, +36.597] hours | Pass |
| Non-monsoon control rain and separation | 100 | 0 on every seed | Pass |
| Desert-coast fog | 100 | 0 hours in both setups on every seed | Pass |

The fire-relief bypass returned `46.592` for Rain at the dry-season tropical site, matching the unpatched odds at the displayed precision. The comparison also reports summer and winter rain, longest dry spell, fog and snow for every setup. [Present test log](../.local/test-runs/pickle-o2rc5jmd/stdout.log)

| Mixed snow/rain site, 100 seeds | Annual rainy time difference [95% CI], points | Snow difference [95% CI], hours |
|---|---:|---:|
| API-only | 0 [0, 0] | 0 [0, 0] |
| Balanced | +0.294 [+0.152, +0.437] | +1.454 [−3.580, +6.488] |
| Realistic | +0.329 [+0.173, +0.486] | +2.604 [−2.440, +7.648] |
| Extreme | +0.429 [+0.261, +0.597] | +2.718 [−2.219, +7.655] |

#### Earlier three-seed rerun · Historical evidence

RimWorld generated the same 30%-coverage world (`local-weather-parity-beta`, worldgen seed `5122`) on both Core profiles. All five configurations used the six fixed maps, start game tick `600000` (absolute tick `617500`), and weather seeds `5122`, `5123`, `5124`. The present harness applied `ApiOnly`, `Balanced`, `Realistic`, and `Extreme` through `ApplyPreset`. API-only advertised the four read APIs, and each gameplay preset advertised seasonal rain, coastal fog, and day–night temperature as active. ConsumerSmoke ran the other control with Local Weather absent. All **108** absent/API-only measurements matched field for field. The test checked the existing 300-day targets on each seed and enforced a **2-point** warm-site drift limit. [Mod-absent Pickle verdict](../.local/test-runs/pickle-xwwi787y/pickle-reports/summary.json) · [Mod-present Pickle verdict](../.local/test-runs/pickle-8di2dz80/pickle-reports/summary.json)

| Site | Tile (longitude, latitude) | Biome |
|---|---|---|
| Tropical monsoon | `53393` (-22.04°, 17.39°) | `TropicalRainforest` |
| Non-monsoon control | `39151` (10.38°, 2.99°) | `TropicalRainforest` |
| Southern monsoon | `65731` (10.18°, -12.46°) | `TemperateForest` |
| Cold upwelling coast | `10428` (51.36°, 37.94°) | `TemperateForest` |
| Desert upwelling coast | `8689` (-26.58°, 36.79°) | `Desert` |
| Mixed snow/rain | `94487` (36.02°, 27.16°) | `Desert` |

Rain percentages and fog hours average the three seeds. Yearly and seasonal percentages pool each seed's five years. The longest dry spell is the largest uninterrupted stretch across the three 300-day runs, including spells that crossed a season or year boundary. The reports contain all individual years and seeds, seasonal fog and dry spells, snow, storm hours, interpolated precipitation, weather starts, and daylight. [Absent measurements](../.local/task09-r1-r3/absent/weather-matrix-absent.json) · [Present measurements](../.local/task09-r1-r3/present/weather-matrix-present.json)

| Site (tile) | Preset | First 60 days rainy | Yearly rainy | Summer / winter rainy | Longest dry spell | Fog per 300d |
|---|---|---:|---:|---:|---:|---:|
| Tropical monsoon (53393) | Absent / API-only | 20.63% | 20.38% | 19.09% / 21.66% | 793.2h | 326.8h |
| Tropical monsoon (53393) | Balanced | 21.02% | 18.78% | 22.29% / 15.27% | 882.9h | 248.1h |
| Tropical monsoon (53393) | Realistic | 19.86% | 18.29% | 22.62% / 13.97% | 882.9h | 216.3h |
| Tropical monsoon (53393) | Extreme | 17.71% | 16.50% | 22.73% / 10.28% | 950.5h | 214.3h |
| Non-monsoon control (39151) | Absent / API-only | 20.63% | 20.38% | 19.09% / 21.66% | 793.2h | 326.8h |
| Non-monsoon control (39151) | Balanced | 20.63% | 20.38% | 19.09% / 21.66% | 793.2h | 326.8h |
| Non-monsoon control (39151) | Realistic | 20.63% | 20.38% | 19.09% / 21.66% | 793.2h | 326.8h |
| Non-monsoon control (39151) | Extreme | 20.63% | 20.38% | 19.09% / 21.66% | 793.2h | 326.8h |
| Southern monsoon (65731) | Absent / API-only | 14.52% | 15.12% | 15.87% / 14.37% | 882.9h | 370.4h |
| Southern monsoon (65731) | Balanced | 11.56% | 13.68% | 19.07% / 8.30% | 1369.4h | 583.8h |
| Southern monsoon (65731) | Realistic | 11.21% | 13.64% | 20.09% / 7.18% | 844.8h | 596.3h |
| Southern monsoon (65731) | Extreme | 14.29% | 14.87% | 25.05% / 4.69% | 989.0h | 548.5h |
| Cold upwelling coast (10428) | Absent / API-only | 2.18% | 2.71% | 4.16% / 1.26% | 2936.4h | 125.3h |
| Cold upwelling coast (10428) | Balanced | 3.23% | 2.70% | 4.44% / 0.96% | 2374.3h | 163.8h |
| Cold upwelling coast (10428) | Realistic | 3.22% | 3.11% | 5.10% / 1.11% | 2331.4h | 182.7h |
| Cold upwelling coast (10428) | Extreme | 3.41% | 3.26% | 5.79% / 0.73% | 1614.5h | 231.7h |
| Desert upwelling coast (8689) | Absent / API-only | 3.40% | 2.37% | 3.93% / 0.80% | 2696.6h | 0.0h |
| Desert upwelling coast (8689) | Balanced | 3.53% | 2.67% | 4.65% / 0.69% | 2647.2h | 0.0h |
| Desert upwelling coast (8689) | Realistic | 3.53% | 2.64% | 4.63% / 0.64% | 2646.5h | 0.0h |
| Desert upwelling coast (8689) | Extreme | 2.48% | 2.81% | 4.92% / 0.69% | 2352.3h | 0.0h |
| Mixed snow/rain (94487) | Absent / API-only | 1.40% | 1.58% | 2.56% / 0.60% | 2977.9h | 0.0h |
| Mixed snow/rain (94487) | Balanced | 3.48% | 2.66% | 4.71% / 0.62% | 2608.8h | 0.0h |
| Mixed snow/rain (94487) | Realistic | 2.43% | 2.39% | 4.24% / 0.53% | 2398.6h | 0.0h |
| Mixed snow/rain (94487) | Extreme | 2.43% | 2.68% | 4.86% / 0.51% | 2398.9h | 0.0h |

**Undecided in this rerun.** Balanced missed five 300-day targets on single seeds. With Local Weather absent, the tropical site's summer-to-winter gap ranged from +4.92 to −6.44 points. Mean Balanced drift was −1.59 points (tropical) and −1.44 (southern), with 95% intervals of about ±6.6 and ±3.2. The R1b results above supersede this three-seed verdict.

| Site | Seed | Measured result | Target |
|---|---:|---|---|
| Tropical monsoon | 5123 | +2.86 points summer-to-winter rain separation | At least +5.00 points |
| Tropical monsoon | 5124 | −4.14 points yearly rainy time vs absent | Within 2.00 points |
| Southern monsoon | 5124 | −2.74 points yearly rainy time vs absent | Within 2.00 points |
| Cold upwelling coast | 5123 | 70.5h of fog in both setups | More fog than control |
| Mixed snow/rain | 5123 | 53.1h of snow vs 16.0h in control | Difference below 24.0h |

The non-monsoon control matched the baseline and the desert coast had 0h of fog under every preset. The large-fire bypass matched unpatched Rain commonality (`46.592`). The run stepped the game's weather choice and duration logic at 250-tick intervals. Lightning and the full live transition and incident lifecycle remain open.

---

## 4. Real-Time Paired Survival & Wider-Preset Evaluation

### Paired Live-Colony Survival (4 Sites × Two 48-Hour Real-Tick Windows)

#### R3b · Rig passed · 14 December 2026

All three setups ran on the four fixed Core sites with 50 rice and 50 potato plants per site per window. The frost thresholds spanned the vanilla −18 to −10 °C range below each species' growth minimum, with the same threshold by plot slot across all three setups. The plots stayed open to the sky. Every survivor received 60 long ticks per window, and the midsummer crops developed on all four maps. The crop traces give the temperature, light, room and outdoor-temperature flag at each long tick and each loss. [Absent run `pickle-sfv4403l`](../.local/test-runs/pickle-sfv4403l/pickle-reports/summary.json) · [API-only run `pickle-hwzt_phd`](../.local/test-runs/pickle-hwzt_phd/pickle-reports/summary.json) · [Balanced run `pickle-_tpzrwum`](../.local/test-runs/pickle-_tpzrwum/pickle-reports/summary.json)

**Accepted by the owner on 14 December 2026 as intended behaviour.** Balanced lost 14 additional crops to cold at the temperate interior in autumn. In the absent and API-only controls, 22 of 100 died. Under Balanced, 36 of 100 died, including all 22 matching control losses. The minimum outdoor temperature fell from −11.81 to −12.86 °C. No other site or window had additional Balanced losses. [Paired crop differences and growth among joint survivors](../.local/task09-r1b-r3b/survival-comparison.txt)

| Window and site | Absent lost | API-only lost | Balanced lost | Balanced minus absent | Balanced minus absent minimum outdoor °C |
|---|---:|---:|---:|---:|---:|
| Midsummer, temperate coast | 0 | 0 | 0 | 0 | +1.04 |
| Midsummer, temperate interior | 0 | 0 | 0 | 0 | −1.05 |
| Midsummer, frost margin | 0 | 0 | 0 | 0 | +1.03 |
| Midsummer, desert interior | 0 | 0 | 0 | 0 | −1.05 |
| Autumn, temperate coast | 0 | 0 | 0 | 0 | +1.05 |
| Autumn, temperate interior | 22 | 22 | 36 | +14 | −1.04 |
| Autumn, frost margin | 100 | 100 | 100 | 0 | +1.03 |
| Autumn, desert interior | 0 | 0 | 0 | 0 | −1.05 |

- **Frost proof.** On the absent frost-margin map, all 100 autumn study crops died of cold at planting as the outdoor temperature reached −20.98 °C. A separate positive control replayed the coldest sampled tick and set the unroofed pen's cell temperature to exactly −21 °C. One rice and one potato died during the game's spawn-time cold check. Both plants had the coldest tested threshold, −18 °C. [Absent autumn crop trace](../.local/task09-r1b-r3b/absent/survival-crops-AutumnShoulder.json) · [Exact −21 °C probe trace](../.local/task09-r1b-r3b/absent/survival-crops-FrostControl.json)
- **Pawn exposure and deaths.** No live fixture pawn left its assigned pen or room in the per-tick checks, and the roof and outdoor-temperature checks matched every exposure sample. No indoor or caravan pawn died. The frost-margin outdoor pawn died of hypothermia in all three autumn runs. The absent temperate-interior outdoor pawn also died of frostbite. The separate absent death-recorder control logged one scripted Blunt death, including exact tick, cause and location. No incident execution was attempted. [Absent report](../.local/task09-r1b-r3b/absent/survival-report.json) · [API-only report](../.local/task09-r1b-r3b/apionly/survival-report.json) · [Balanced report](../.local/task09-r1b-r3b/balanced/survival-report.json)

#### R3b · Diagnosis before the rig change

In the old rig, all 40 midsummer crops received exactly 60 long ticks. The 2×5 crop plots were enclosed by player-built walls, so RimWorld marked them for roofing. `JobDriver_BuildRoof.DoEffect` appeared in the roof-change stacks at three sites. Pawns roofed nine of ten crop cells on each of those maps. Each plot then had one open cell, below the three open cells needed for a ten-cell room to keep using outdoor temperature. The roofs blocked daylight and the game's cold leaf-loss check requires a room that uses outdoor temperature. The temperate interior stayed fully open throughout that run. Only that map's whole crop plot grew, and the roofed frost-margin plot kept all ten crops by the time its outdoor temperature reached −20.98 °C. [Diagnostic run `pickle-f1jc1v85`](../.local/test-runs/pickle-f1jc1v85/pickle-reports/summary.json) · [Midsummer long ticks and roof-change stacks](../.local/task09-r1b-r3b/diagnose-roof/survival-crops-Midsummer.json) · [Autumn crop trace](../.local/task09-r1b-r3b/diagnose-roof/survival-crops-AutumnShoulder.json)

| Old rig site | Long ticks per crop | Roofed cells after midsummer | Long ticks using outdoor temperature | Mean ground glow | Final mean growth |
|---|---:|---:|---:|---:|---:|
| Temperate coast | 60 | 9/10 | 0/600 | 0.058 | 0.133 |
| Temperate interior | 60 | 0/10 | 600/600 | 0.579 | 0.345 |
| Frost margin | 60 | 9/10 | 10/600 | 0.061 | 0.130 |
| Desert interior | 60 | 9/10 | 0/600 | 0.058 | 0.133 |

#### Earlier R3 rerun · Historical evidence

**The historical crop and exposure results below had an invalid fixture.** Roof construction affected crops at three sites, and pawns frequently left their assigned places. The incident blocking and temperature ranges remain evidence for the earlier runs.

ConsumerSmoke used the same `local-weather-parity-beta` world (30% coverage, worldgen seed `5122`), four maps and two caravan tiles in all setups. It drove `TickManager.DoSingleTick()` for 120,000 ticks per window. Midsummer started at game tick `1200000` (absolute `1520000`, weather seed `5122`) and AutumnShoulder at game tick `2400000` (absolute `2720000`, weather seed `5123`). Storyteller scheduling and incident execution were disabled in all three setups. No incident execution was attempted. [Absent](../.local/test-runs/pickle-xwwi787y/pickle-reports/summary.json) · [API-only](../.local/test-runs/pickle-bdcbgqtf/pickle-reports/summary.json) · [Balanced](../.local/test-runs/pickle-cpotz6yz/pickle-reports/summary.json)

Each cell shows outdoor temperature range in °C, surviving crops, and mean growth among surviving crops. Each plot started with five rice and five potato plants at growth `0.100`. The powered indoor heater targeted `21 °C`. [Absent measurements](../.local/task09-r1-r3/absent/survival-report.json) · [API-only measurements](../.local/task09-r1-r3/apionly/survival-report.json) · [Balanced measurements](../.local/task09-r1-r3/balanced/survival-report.json)

| Site (tile) | Window | Absent | API-only | Balanced |
|---|---|---|---|---|
| Temperate coast (13527) | Midsummer | 12.7 to 28.6 / 10/10 / 0.133 | 12.7 to 28.6 / 10/10 / 0.133 | 13.8 to 27.5 / 10/10 / 0.133 |
| Temperate interior (43654) | Midsummer | 17.8 to 34.1 / 10/10 / 0.345 | 17.8 to 34.1 / 10/10 / 0.347 | 16.8 to 35.1 / 10/10 / 0.345 |
| Frost margin (25676) | Midsummer | 2.5 to 19.1 / 10/10 / 0.130 | 2.5 to 19.1 / 10/10 / 0.130 | 3.6 to 18.1 / 10/10 / 0.130 |
| Desert interior (50893) | Midsummer | 15.8 to 32.0 / 10/10 / 0.133 | 15.8 to 32.0 / 10/10 / 0.133 | 14.7 to 33.1 / 10/10 / 0.133 |
| Temperate coast (13527) | AutumnShoulder | −8.1 to 11.4 / 10/10 / 0.120 | −8.1 to 11.4 / 10/10 / 0.120 | −7.1 to 10.4 / 10/10 / 0.120 |
| Temperate interior (43654) | AutumnShoulder | −11.8 to 3.9 / 8/10 / 0.129 | −11.8 to 3.9 / 10/10 / 0.127 | −12.9 to 5.0 / 6/10 / 0.140 |
| Frost margin (25676) | AutumnShoulder | −21.0 to −6.0 / 10/10 / 0.100 | −21.0 to −6.0 / 10/10 / 0.100 | −19.9 to −7.0 / 10/10 / 0.100 |
| Desert interior (50893) | AutumnShoulder | −6.1 to 7.4 / 10/10 / 0.115 | −6.1 to 7.4 / 10/10 / 0.116 | −7.2 to 8.4 / 10/10 / 0.116 |

- **Deaths and exposure.** Zero of the ten fixture pawns died in any setup. The recorder captures game and absolute tick, tile and map cell or caravan, and the damage or hediff passed to the game's death call. This rerun produced no death record and leaves the causes of the seven earlier deaths unresolved. Location samples show pawns frequently left their assigned exposure. In Midsummer the indoor pawn was outside the room for 453–471 of 480 samples per site, depending on site and setup. In autumn at the frost margin, the outdoor pawn was sheltered for 469–472 of 480 samples. The highest hypothermia severity was 0.267 under Balanced at the autumn temperate coast. No heatstroke occurred.
- **Crops.** Autumn survival at the temperate interior was 8/10 absent, 10/10 API-only, and 6/10 Balanced. Crop loss causes were outside this check. The difference between the two controls and the single pair of short windows leave attribution and ordinary farm viability unresolved.
- **Caravans.** The mapless caravan on tile `0` had the same temperatures in all setups, `24.70–26.69 °C` in Midsummer and `−1.37 to −0.16 °C` in AutumnShoulder. The caravan on colony tile `13527` followed the colony's outdoor range in each setup.

### Wider-Preset Hourly Evaluation (153 Temperate Forest Tiles × 2 Years)

**R2 complete.** Both local years (`5501` and `5502`) used the game's `TileTemperaturesComp.OutdoorTemperatureAt`, including its random daily variation. The study applied each real preset, measured every temperate sample and all five named sites under each preset, and used API-only as its hourly comparison. The forest ranges cover rice, potato and corn. Named sites were temperate coast `13527`, temperate interior `43654`, frost margin `25676`, cold interior `91880`, and desert interior `50893`. [Pickle verdict](../.local/test-runs/pickle-8di2dz80/pickle-reports/summary.json) · [Named-site temperatures, frost, heat, crop growth and sowing hours](../.local/test-runs/pickle-8di2dz80/stdout.log)

| Preset | Local year | Growth Δ | Sowable hours Δ | Warm tile-months with extra <−10 °C hours | Desert hours >36 °C / <−10 °C |
|---|---:|---:|---:|---:|---:|
| API-only | 5501 | 0.00% to 0.00% | 0.00% to 0.00% | 0 | 11h / 0h |
| Gentle | 5501 | −0.77% to +0.57% | −0.93% to +0.96% | 0 | 14h / 0h |
| Balanced | 5501 | −2.39% to +1.68% | −1.39% to +2.00% | 0 | 20h / 1h |
| Realistic | 5501 | −3.74% to +2.57% | −2.32% to +3.49% | 1 | 38h / 13h |
| Extreme | 5501 | −5.53% to +3.61% | −2.74% to +4.81% | 2 | 63h / 28h |
| API-only | 5502 | 0.00% to 0.00% | 0.00% to 0.00% | 0 | 16h / 0h |
| Gentle | 5502 | −0.67% to +0.64% | −0.56% to +0.98% | 0 | 22h / 0h |
| Balanced | 5502 | −2.11% to +1.63% | −1.41% to +1.86% | 0 | 29h / 0h |
| Realistic | 5502 | −3.84% to +2.70% | −2.08% to +4.33% | 0 | 56h / 9h |
| Extreme | 5502 | −5.23% to +4.02% | −2.59% to +5.83% | 0 | 70h / 30h |

Balanced stayed within the 5% growth and sowing limits and added zero warm-month cold-risk hours. Realistic stayed within the percentage limits but increased cold risk in one warm tile-month in 5501. Extreme fell below the growth limit in both years, exceeded the sowing-hours limit in 5502, and increased cold risk in two warm tile-months in 5501.

---

## 5. Compatibility & Save Lifecycle Matrix

| Profile / Suite | Run ID | Passed | Key Verification |
|---|---|---|---|
| **Odyssey** (`smoke`, `weather-odds`, `daily-temperature`, orbit+pocket lifecycle) | `pickle-ve_gnis5` | `4/4` | Real `Drought` bypasses fog; `AsteroidBasic` orbit map (`0,1`, `250×250`) and `AncientHatch` pocket (`-1,0`) stay neutral across save reload + 600 ticks |
| **Anomaly** (`smoke`, `weather-odds`, `daily-temperature`, Anomaly weather defs) | `pickle-9dq1dtr2` | `4/4` | All 7 Anomaly `WeatherDef`s untouched (`WeatherFactor = 1`, exact vanilla odds) |
| **Dubs Bad Hygiene** `3.2.3260` (`smoke`, `weather-odds`, `daily-temperature`, DBH) | `pickle-pkfsir50` | `4/4` | `RainIrrigation` off/on × 1,200 ticks + reload without errors; 0 LW patches on DBH. Output measurements appear in the 2.2.0 rerun above |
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

> **Historical Planetsmith 2.0.1 result.** The [2.2.0 paired measurements](#r5-paired-performance-on-220) supersede this comparison. The original measurements were inconclusive against the `< 1%` target. Each setup was measured in three consecutive blocks from one loaded save. Block medians ranged over `0.13–0.20 ms` on one map and `0.10–0.21 ms` on three, far more than 1%. `API-only` was 1.9% above `Absent` on one map, while `Balanced` was below it. The **0 bytes allocated** over 200,000 calls to the temperature hook is supported.

---

## 7. Real-Pointer HUD Tooltip & Dual-Row Terrain UI (`pickle-w_tf4r_h`, Watch Mode)

- **Dual-row Terrain tab (`task09-terrain-both-rows`):** Inspected tile `17103` (`Local weather: Summer rains, drier winters · Coastal fog`, `Day–night difference: 12C (usually 14C)`) scrolled into view with `Prefs.DevMode = false`. Visual inspection confirmed crisp text and zero overlap.
- **Real OS pointer hover (`task09-live-hud-tooltip` & `task09-live-hud-tooltip-dev`):** Warped the macOS cursor onto `WeatherManager.DoWeatherGUI` via CoreGraphics (`CGEventPostToPid`, UI coords `(2513, 1407)` inside rect `(2338, 1389, 230, 26)`), waited past `TipSignal.delay`, verified `0x4C570106` active alongside vanilla's `Rain` tooltip, and inspected both non-dev and dev screenshots cleanly.

---

## 8. Reproduction Commands & Coverage Gaps

The Task 09 review handoffs in [§9 of the plan](../IMPLEMENTATION_PLAN.md#9-working-across-coding-tools) have the exact commands, profiles and run IDs for R1–R3 and the R1b and R3b follow-ups. The commands below cover the earlier Core and UI regressions. The current weather matrix runs separately with the timeout and paired comparison from the R1b handoff.

```bash
DOTNET_CLI_HOME=/tmp/dotnet-cli-home /opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release --disable-build-servers
python3 weather_sanity.py
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile .local/gamedata-task09-core --reports .local/test-runs --filter 'smoke.feature,tile-climate.feature,settlement-timing.feature,weather-odds.feature,landing-and-weather.feature,daily-temperature.feature,settings.feature,@wider-presets' --seed 5122 --minutes 12
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile .local/gamedata-task09-core --reports .local/test-runs --mode watch --filter '@real-pointer' --seed 5122 --minutes 4
```

**Coverage gaps:**
- Royalty, Ideology and Biotech were tested individually on 2.2.0. The combined DLC stack remains outside this matrix.
- The three-map performance result missed the provisional target. The two survival windows leave ordinary farm viability across multiple seasons open.
- Odyssey storm odds were checked on a controlled fixture. Lightning, incident periods and full live weather transitions remain outside the weather matrix.
- Automated tests ran on macOS arm64 only. On Windows, the owner reported a 5-day colony with more than 390 mods and no issues (15 December 2026). The log has not been reviewed.
- Multi-year continuous map simulation relies on deterministic `WeatherDecider` stepping (`60d` / `300d` / `600d`) and paired `48h` real-tick windows (`Midsummer`, `AutumnShoulder`) rather than multi-year real-time play.
- Off-main-thread caravan camp/settle map creation remains code-inspected rather than live-tested.
- Steam Workshop `About/Preview.png` and gallery media belong to `showcase-capture` (deferred to owner/capture phase).
- **Regional wind (10g):** no Windows run. Tilt the Planet! not rerun on Planetsmith 2.3.1. The whole-mod 1% tick target stays inconclusive (deferred at Gate C). The battery shortfall estimate is not checked against the game, so it is not shown to players. DBH and VFE Power wind ran on one world, VFE Power loaded its 1.6 assembly, and only 1 of 25 wind sites was southern. The one-off `settings` failure from 10f did not recur in five launches, and its cause is still unknown.
