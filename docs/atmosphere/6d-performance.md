# 6D · Performance and compatibility

31 December 2026 · Codex · Runtime at `13add1c`. The owner approved the seven checks below. No change to gameplay.

## Setup

RimWorld 1.7.5041 rev1065, macOS, windowed at 1600 × 900 (3200 × 1800 captures). Harmony 3.0.5.0, Core, Royalty, Ideology, Biotech, Anomaly, Odyssey, Earth-like planet, Planetsmith 2.3.1, Settlements Addon 1.0.1, the indicated optional mod(s), RimLogging, Pickle, local Local Weather. The settlement comparison uses its own Core profile below. The local files, per-profile Config/ModsConfig.xml, saves, raw samples, images and runs/<report ID>/stdout.log are under `.local/atmosphere/6d/`. The initial parity launch found no scenario in the outer Mods directory. Temporary links in RimWorld.app/Mods exposed the local test assemblies.

Built the independent parity harness and Pickle steps with the .NET 10 host, Release configuration. Used [the isolated runner](../DEVELOPMENT.md#test-profiles-and-launch) with each named feature alone, 16 minutes and 840 seconds per scenario. Pickle seed 42. No full suite. The all-DLC save copies use the [5E coast](5e-coherence.md), full planet `local-weather-11-dev`, seed −1401110502, tile 189560 (29.21°S, 79.77°E), Balanced, Realistic typhoon number and strength. Insert the model number at the start of the game node in each legacy save copy. The performance step checks the loaded model before measuring anything.

For a repeat, use fresh disposable profiles. For each model M (11 or 12), copy `LW-5E-start.rws` and `LW-5E-storm.rws` as `startM.rws` and `stormM.rws`, adding `<localWeatherModel>M</localWeatherModel>` directly below `<game>`. Make `lateM.rws` from `startM.rws` as described below. Only the performance check needs both models and the late save. The visual profiles need the two 12 saves, flight needs start12 and Predictable Weather needs storm12. The other profiles generate their own worlds. Use a new output folder for each run so that screenshot waits cannot pick up old files.

## 6D-1 · Tick time

[Paired measurements](../../tests/Pickle.Steps/Release6DSteps.cs) · `perf` · `performance-6d.feature` · `pickle-nu0iyvtk`. Discarded the initial fixture run `pickle-tttlt5m8` because Pickle's trial switches disabled storm events. The corrected fixture restores player settings and checks both switches.

Each condition used four pairs in the order 1.1 then 1.2, reversed, then repeated. Each load started with one map and 18 pawns. The world map stayed closed. After warming up for 600 ticks, the step timed 2,500 consecutive single ticks. The [per-run data](6d/ticks.csv) give each sample separately. The table pools all 10,000 observations per row, including cold runs. Values are milliseconds, using nearest-rank percentiles.

| Condition | Model | Median | p95 | p99 | Maximum |
|---|---|---:|---:|---:|---:|
| Calm | 1.1 | 0.0551 | 0.2780 | 0.4374 | 12.43 |
| Calm | 1.2 | 0.0817 | 0.2598 | 0.4115 | 3.02 |
| Typhoon | 1.1 | 0.0515 | 0.0896 | 0.1232 | 6.98 |
| Typhoon | 1.2 | 0.0526 | 0.0912 | 0.1216 | 1.87 |
| Day 45 boundary | 1.1 | 0.0519 | 0.0965 | 0.1997 | 41.56 |
| Day 45 boundary | 1.2 | 0.0531 | 0.0975 | 0.2501 | 32.21 |

- **Why 5E varied.** On the calm save at tick 2,763,103 the four medians for 1.1 were 0.2390, 0.0512, 0.0515 and 0.0506. For 1.2 they were 0.2165, 0.1043, 0.0513 and 0.0487. Even within the second 1.2 sample, successive 500-tick blocks dropped from 0.2142 to 0.0738. Both models were slow early in the process. The 600-tick warmup did not remove that effect. This explains how order could skew 5E. These timings cannot distinguish runtime optimization from other startup work.
- **Typhoon.** Loaded `LW-5E-storm` at 2,990,400. At sample start 1.2 reported 18.19 m/s and 0.83 mm/h in a typhoon. The 1.1 control uses the same save and time with its own weather rules. It does not simulate the same track.
- **Year preparation.** A copy of `LW-5E-start` with gameStartAbsTick set to 2,698,000 starts at absolute tick 2,698,603. The next year was unavailable before the sample and ready afterwards in every 1.2 run. All eight maxima occurred on the tick reaching 2,700,000, including in 1.1. No 674 ms recurrence in 60,000 measured ticks. The shared spike cannot be attributed solely to 1.2.

## 6D-2 · Loading and memory

Same run, passed 1/1. Three direct loads per model and map count, alternating order. One map used the start save. Three used the same home plus two additional 250 × 250 settlements at tiles 1 and 3, 40 pawns total. The step copied that save with only the weather model changed. These were newly generated maps, not developed bases.

[Measurements](6d/memory.csv) are medians. The load timer ends when the game is playable and long events finish. Managed heap samples were taken every 10 ms during load and world view. Peak was always during load. Ground and world readings follow forced collection, the latter after 120 rendered frames with local cloud coverage verified for every 1.2 home. The last column takes the median of the paired differences.

| Homes | Model | Load (s) | Peak (MiB) | Ground (MiB) | World (MiB) | Opening map (MiB) |
|---:|---|---:|---:|---:|---:|---:|
| 1 | 1.1 | 1.16 | 2304 | 1362 | 1474 | +112 |
| 1 | 1.2 | 2.96 | 2657 | 1303 | 1401 | +99 |
| 3 | 1.1 | 2.36 | 3317 | 1756 | 1843 | +82 |
| 3 | 1.2 | 4.44 | 3632 | 1753 | 1854 | +94 |

Allow about 1.8–2.1 extra seconds and 316–353 MiB more managed heap at peak on this Mac. These are whole-game managed readings in a reused process. Caches carry over, especially on first opening the world. They cannot isolate the mod's retained cost or GPU memory. The earlier 112.6 MiB measurement used a different method and remains on watch.

## 6D-3 · Visual mods

[Visual checks](../../tests/Pickle.Steps/Compatibility6DSteps.cs) · `visual-6d.feature`. Each separate profile passed 1/1.

| Mod | Profile | Report |
|---|---|---|
| Realistic Rain 1.0.26 (3835737267) | rain | pickle-8b6ui2dp |
| Weather Reimagined (3838111458) | reimagined | pickle-zhk4mxej |
| Weathering 1.1.0 (3850358035) | weathering | pickle-n6uepwq0 |

The ground went from dry at 2,872,100 to Rain at 2,874,200 (1.28 mm/h). After loading the storm save, the panel read Typhoon at 2,991,300 (0.83 mm/h). All three produced the same weather readings and the precipitation icon followed the map. Reviewed the nine dry.png, rain.png and storm.png captures. Weather Reimagined's startup news covered the middle of its first two frames. The surrounding terrain and panel were visible. These stills cannot establish smoothness in motion.

The final scenarios logged no game errors. Logs include pre-existing asset initialization warnings and the game restoring missing funeral precepts on older saves. Predictable Weather produced its expected conflict warnings.

## 6D-4 · Full planet searches

[Live filter check](../../tests/Pickle.Steps/Filters6DSteps.cs) · `filters` · `filters-6d.feature` · `pickle-as09jkts` passed 1/1 with Rim Embark 1.5.0 (3829585169) and Landing Tile Filter (3745223377) together. The first fixture (`pickle-xnyjf_9k`) edited an unattached list before the panel drew. Opening the panel and using its actual menu fixed the test.

The world had 590,492 tiles and 177,916 candidate sites. Both mods returned the expected tile IDs for each choice using the live orbital scan. This checks the adapters against the shared classification. It does not simulate years of weather at every site. Rim Embark timings include the frame wait after selecting an option on a ready cache. Landing Tile Filter timings include all pages of an exact search (1,378 ms unfiltered). Neither includes world generation.

| Filter | Matching sites in both | Rim Embark (ms) | Landing Tile Filter (ms) |
|---|---:|---:|---:|
| Snow | 113,483 | 43 | 1,011 |
| Windy | 47,591 | 24 | 425 |
| Calm | 31,634 | 30 | 301 |
| Typhoons, Realistic for both sliders | 13,388 | 19 | 156 |
| Typhoons, Half and Weak | 5,599 | 169 | 194 |

Changing the settings rebuilt Rim Embark's cache and cleared the old Landing Tile Filter results. The final search used the new planet. The fixture restored both sliders to Realistic.

## 6D-5 · Location Matters

[Independent parity harness](../../tests/Parity.Steps/SettlementParitySteps.cs) · `settlement-parity.feature`. Harmony, Core, Planetsmith, Location Matters (3840582600), RimLogging, Pickle, optional Local Weather, parity harness. Control `pickle-8tm6737a`, API only `pickle-32fzd1v9`, 1.2 Balanced `pickle-h3xo0c3t` each passed 1/1. The [snapshot comparison](../../tests/Parity.Steps/compare_parity.py) matched all six cases for each treatment.

Generated the 30% worlds `local-weather-parity-alpha`, `-beta` and `-gamma` twice per profile with default weights and again with Temperate Forest set to zero. NPC placements and 24 sampled desirability breakdowns per world matched exactly, as did biome, rain, temperature and seasonal hashes.

## 6D-6 · Predictable Weather

[Competing weather check](../../tests/Pickle.Steps/Compatibility6DSteps.cs) · `other` · `owner-6d.feature` · `pickle-iy202w3x` passed 1/1. Predictable Weather 1.7.3 (3854587272) triggered exactly one incompatibility notice. With a typhoon approaching at tick 2,900,000 and warnings enabled, Local Weather yielded to the external owner at 2,885,120 and again at 2,885,240 after reload. The map had Rain and no Local Weather warning both times. This checks the safeguard. The combination remains incompatible.

## 6D-7 · Crewed flight

[Odyssey round trip](../../tests/Pickle.Steps/Flight6DSteps.cs) · `flight` · `flight-6d.feature` · `pickle-nbhzolpw` passed 1/1. Staged the Odyssey sketch, a pilot and a grav anchor on the surface. Prepared an uncrewed asteroid map nearby. The fixture supplies launch quality and a pilot, skipping ceremony, fuel and cooldown checks. It starts the game's takeoff, waits for the moving world object to reach each map, chooses a valid cell with the landing designator and lets the landing sequence finish.

The same pilot (Human13911) and engine left tile 189560 at tick 2,763,105, landed at orbital tile 238 at 2,763,421 and returned home at 2,763,667. The orbital map had no local weather source. The surface simulation remained active and controlled Clear on return. The home map stayed loaded because of the anchor.

## Follow-up from the 6D review

31 December 2026 · Claude Code. Earlier stages left two points to 6D that the seven checks did not cover. The owner approved one windowed run for each. Test code and documents only.

### Winter storm ticks

[Paired ticks](../../tests/Pickle.Steps/Winter6DSteps.cs) · `winter` · `winter-6d.feature` · `pickle-u7pzprqy` passed 1/1. Harmony, Core, Planetsmith, RimLogging, Pickle, Local Weather. The save is W3's `LW-W3-storm`, a natural winter storm at its peak on tile 59959, 17 pawns, copied with only the model number changed. Same method as 6D-1, with one extra pair first as a warmup. In 1.2 the whole sample had hard snow at 7.6 mm/h with light wind near 2 m/s. In 1.1 the weather was clear, so the two differ in weather as well as model. The [per-run data](6d/winter-ticks.csv) include the warmup.

| Pairs 1–4 | Median | p95 | p99 | Maximum |
|---|---:|---:|---:|---:|
| 1.1 | 0.0341 | 0.0850 | 0.1869 | 6.96 |
| 1.2 | 0.0363 | 0.1603 | 0.2712 | 0.64 |

The first 1.2 load after the warmup was still slow, 0.1171. In the last three pairs the medians were 0.0334–0.0348 for 1.1 and 0.0338–0.0347 for 1.2. A winter storm adds no measurable tick cost. Wind strong enough for damage was not timed, and drawing the snow is outside a tick. A first launch (`pickle-rt0gzxrj`) ran no check because the test build had failed.

### Filters before the planet is ready

[Early searches](../../tests/Pickle.Steps/FilterStart6DSteps.cs) · `filterstart` · `filter-start-6d.feature` · `pickle-ejzvr77o` passed 1/1. Mods as in 6D-4. The presets were in Landing Tile Filter's settings file before the game started. The test clears the finished planet to return to the state of a newly opened landing screen, which then took 2.6 s to be ready.

- **Rim Embark** began without the weather, started over once the planet was ready and had its 10 choices 4.6 s later.
- **Landing Tile Filter** drops the results of an early search, finished or still running. It does not search again by itself, so the player has to press the button again. No message says so.
- **1.1 choices.** A preset asking for Snow and Heavy snow, without Blizzard, found the 113,483 snow sites. One asking only for Heavy snow found all 177,916. The label reads "Heavy snow (1.1 only, ignored)", checked as text. The screenshot had scrolled past that section, so its look in the panel was not seen.
- **Scan time, main thread, nothing kept.** Preparing the scan 66 ms, all 590,492 tiles 1,012 ms and 42 ms once kept. Opening the weather menu took under 1 ms. A first weather search took 1.9 s of work, which the window spreads over frames.
