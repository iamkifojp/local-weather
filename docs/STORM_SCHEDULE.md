# Regional storm schedule · Tasks 11c–11d

> **In ordinary play since 11i-1 · 19 December 2026.** Storms and temperature extremes now follow the player's settings and are on by default. See [the record](archive/IMPLEMENTATION_PLAN_1.0.0.md#integration-11i1). Notes below that call them dormant, trial only or test-only describe the time they were written.

**Current 11d trial** · See the [autumn update](#autumn-fronts) and [earlier seasonal retune](#season-retune) for changes to the earlier rules and results below.

[Rules](../src/Climate/StormClimate.cs) · [Calendar](../src/Climate/StormSchedule.cs) · [Map driver](../src/Game/ScheduledWeather.cs) · [Game hook](../src/Patches/StormStagePatch.cs) · [Game checks](../Mod/Pickle/Features/storm-schedule.feature)

**Dormant prototype.** The code is in the mod, but no setting turns it on. Only tests do. The original 11c driver covers sites 1 and 8. The [11d offline replay](#ordinary-replay) and [game trials](#ordinary-live) opt into seven more families. Chances and durations remain provisional.

## How it works

The world is divided into bands of 10° cells. Each cell has fixed opportunities for every day, worked out from the world seed, the cell and the date. An opportunity sets the place, radius, strength, start, stages and a roll. Nothing is saved and no game random number is drawn.

| Family | Opportunities | Radius | Stages |
|---|---|---|---|
| Afternoon thunder | 2 a day, starting 13:00–17:00 at the cell's reference longitude | 5–9° | Rainy thunderstorm 2.4–4.8 hours, then clear 2–5 hours |
| Settled weather | 1 a day | 8–14° | Clear 2–5 days |

Thunder wins over settled weather. After that the stronger episode wins, then the lower ID.

**On a map.** A stage steps in on its first tick, when a new colony lands during it, or when the last protection ends. A large fire ending counts only if the stage has not had its turn. Weather with no odds for now, for example because of another mod's condition, waits in the same way. Otherwise the game's weather stands. The regional clock never waits, so a missed stage is not replayed. The game ends each stage itself through its normal duration.

**Protections.** Forced weather, Anomaly brightness changes, the stage weather's own temperature limits, conditions that prevent rain, the rain lockout, the opening days and the tutorial all hold a stage back. API-only turns the schedule off.

## For review: a change from the plan

The plan proposed testing the climate at one source point per region. Here **each tile compares its own climate chance with the same fixed roll**.

- Neighbouring colonies agree because their climates are similar. Region borders play no part.
- A dry source point cannot starve a rainy island, and a wet one cannot bring storms to a desert.
- It needs no scan of the planet.

The cost is that a storm can skip a tile inside its radius if that tile's chance is lower. Figures count the hours when either of two tiles has a storm.

**Real neighbours.** All adjacent land tiles where at least one has a storm climate, measured in the game on about 300 pairs of each kind:

| Adjacent tiles | Share of pairs | Same stage |
|---|---:|---:|
| Both in a storm climate | 93.1% | 88.0% |
| Across a climate cutoff | 6.9% | 0% |

Inside a storm climate, the chances of two neighbours differ by 2.6% at the median and 16.1% at the 95th percentile. **At a cutoff the storm stops dead**, because one tile supports no storm family at all. The chance also jumps from zero to 5% for thunder and 2% for settled weather there. 11d should decide whether to ease chances to zero at the edge.

**Distance alone.** Two points given the same humid climate, so only the storm's shape matters. Real pairs agree less.

| Distance | 0.3° | 1° | 2° | 4° | 8° | 16° |
|---|---:|---:|---:|---:|---:|---:|
| Same stage | 94.3% | 83.3% | 71.0% | 51.5% | 21.9% | 0.4% |

Typhoons in 11g still need a source and a path.

## Results in the game

RimWorld 1.7.5041, windowed, seed 5122, `local-weather-11-dev`.

- **Calendar.** Over two years, site 1 had 81 thunder episodes, site 7 had 33 and site 8 had 23 settled spells. Sites 2, 3, 4a, 4b, 5 and 6 had none, as their climates require. All 154,787 land tiles kept the same climate and the nine sites the same calendar after saving and loading.
- **Two maps and more.** Three colonies 0.55° and 2.85° apart, two of them in different region cells, started one thunderstorm on the same tick. It interrupted clear, foggy and rainy weather. After a save and reload partway through, all three cleared on the same tick and handed back to the game on the same tick. Slip was zero ticks throughout.
- **Ten years live.** The map driver matched a fresh calendar lookup every 250 ticks at both sites. All 823 stages began on time with the planned weather, including 126 that followed straight on from another storm.
- **Landing.** A colony created 2,000 ticks into the storm worked out the same storm and joined it on its first tick. The results did not depend on the order the colonies opened.
- **Gray Pall.** It held one colony through the onset and a reload while the other followed the storm. When it ended, the first colony joined the remaining 7,052 ticks. Both cleared together. A third colony lost the storm partway through and stayed covered until after it ended. Nothing was replayed.
- **Other protections.** With two protections overlapping, the stage waited for the last one. Forced weather that outlasted a stage left nothing to replay. API-only, the tutorial, switching on partway and another mod's hook all left the weather alone.
- **Cold crossing.** A staged rain stage met a cold snap at the approved Gate A strength on the game's own ramps. Rain gave way below 0 °C and returned at 0 °C, once each, then ended on time. Rain in a heat wave ran its full length, peaking at 30.4 °C. This shows the mechanics only, because no rain family is scheduled at that site yet.
- **Dormant.** A year of weather at each site was identical with and without the hook, including durations, temperatures and the random state.
- **Cost.** About 3 ns per map per tick while dormant, 13–14 ns between stages and 46–52 ns in a stage. A stage waiting for its odds costs 150–210 ns. No allocation, except when the plan is rebuilt every two days. Looking up a tile from cold took 30–98 µs. Whole-tick cost is not measured yet.

### Rainy time

Ten years through the real decision path, one history per row. These are indications, not the Gate C calibration.

| Site | Version | Storms off | Storms on | Change | Thunder off → on |
|---|---|---:|---:|---:|---:|
| 1 | Core | 25.07% | 29.16% | +4.09 points | 4.01% → 12.67% |
| 1 | All DLC | 29.19% | 33.68% | +4.49 points | 4.11% → 12.56% |
| 8 | Core | 7.44% | 4.19% | −3.25 points | 1.07% → 0.63% |
| 8 | All DLC | 7.09% | 3.64% | −3.45 points | 0.67% → 0.49% |

All four are inside the ±5 point limit but close to it. 11d has little room before it needs the wet-mix adjustment. The Weather tab does not include scheduled storms yet.

### Large fires

Thirty-two fires per row from two Core and two all-DLC runs: nine wooden rooms and fresh grass, with about 120 cells lit. The storm stage was due 1,500 ticks after ignition and planned for 8,000. Runs lasted 12,000 ticks. The runs are not paired, because the same seed can still lead to different game weather. Compare the averages only.

| Map | Arm | Walls lost | Grass lost | New fires after 1,500 ticks | Below the large-fire level and staying there |
|---|---|---:|---:|---:|---:|
| Tropical rainforest | No storm | 50% | 31% | 748 | 21 of 32 |
| | Rain | 36% | 23% | 498 | 30 of 32 |
| | Rainy thunderstorm | 35% | 22% | 481 | 29 of 32 |
| Extreme desert, built colony | No storm | 83% | 31% | 211 | 3 of 32 |
| | Rain | 53% | 23% | 387 | 6 of 32 |
| | Rainy thunderstorm | 55% | 24% | 414 | 3 of 32 |

- Scheduled rain helped most in the desert, where the game rarely brought its own. In the rainforest the game often brought rain at once.
- Thunder rain did no worse than plain rain here.
- The desert had more new fires with rain, because more was left standing to burn again.
- **The game cuts the rain short.** In a large fire it ends any weather at a quarter of its length. An 8,000-tick stage stopped after 2,000. In the desert the weather then usually turned dry and the fires grew again. The [approved fire trial](STORM_AUDIT.md#large-fires-and-temperature-incidents) keeps this rule, so the prototype does not work around it.
- **A stage gets one turn.** Each map tracks whether a stage is still owed. A fire that cuts it short uses it up. A protection that takes it away does not. See [loading during a fire](#loading-during-a-fire).
- **Scheduled lightning starts large fires.** In the two-map test, up to three of the three colonies passed the large-fire level, though none did in the last two runs. It was usually well into the clear stage after the thunder. That dry stage then ends early by the same rule. 11d should weigh this before keeping a fixed clear stage, and measure losses. The timing test records these fires, then holds fire danger at zero, because it tests the calendar.

### Loading during a fire

Nothing extra is saved, so a map works out from the game's own saved weather whether a stage is still owed. Tested with and without a save in the middle:

| What happened before the save | After the fire ends |
|---|---|
| The fire cut a dry or wet stage short | Stays away, same as without a save |
| The fire held a dry stage back | Joins the remainder, same as without a save |
| Rain was already falling when a wet stage was due | Joins the remainder, same as without a save |
| The fire held a stage back and the game changed the weather meanwhile | **Stays away. Without a save it would join** |

The last save looks the same as one where the fire cut the stage short. The fallback loses the rest of that one stage rather than risk forcing it back. The owner approved this on 18 December 2026.

**Accepted exception · 18 December 2026.** If a fire cuts rain short and a rain lock then starts, loading a save while both are active can bring rain back when the lock expires. This case came from [code review](archive/IMPLEMENTATION_PLAN_1.0.0.md#storm-schedule-accepted) and was outside the tested histories above.

## Temperature hook

`AggregateTemperatureOffset` has one reader outside the game conditions: `TileTemperaturesComp.CheckCache`, which looks up the loaded map for its tile. A later hook can therefore identify the map. World-wide conditions add nothing there, because the game asks them with no map. `CompCauseGameCondition_TemperatureOffset` reads single conditions for display only.

## Known limits

- If another mod patches `WeatherDeciderTick`, `StartNextWeather` or `ChooseNextWeather`, scheduled storms stay off and one warning is logged.
- A storm that interrupts a change of weather drops the earlier blend. One thousand ticks into a change to foggy rain, the rain rate jumped from 0.25 to 1.00. The look of this belongs to 11e.
- Not tested in the game: the opening eight days, a live brightness change with the real calendar, large-fire losses with colonists, and Windows.

<a id="ordinary-replay"></a>

## 11d · First ordinary family replay · 18 December 2026

[Replay and assertions](../tests/Climate.Tests/FamilyReplay.cs) use the 11b fresh and reloaded development captures. From the repository root run

```sh
/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests -c Release -- families .local/11a/fixtures
```

Each site uses schedule seed 12345 for 30 synthetic 60-day years with local summer at day zero. The table counts scheduled hours per year after resolving overlaps, clipped to the study window. Episode IDs and hours matched across reload in both profiles. Each family also ran in isolation. Combining families removed 1.19 hours at 3, 1.07 at 4a and 4.29 at 7 per year through overlap. No other site lost time to another family.

| Site | Core hours per year | All DLC changes |
|---|---|---|
| 1 | 110.50 rainy thunder, 107.17 clear | Same |
| 2 | 147.38 rain, 6.67 rainy thunder | Same |
| 3 | 59.54 foggy rain, 95.04 rain, 23.96 snow | Same |
| 4a | 19.87 foggy rain, 31.65 rain, 80.03 snow | Same |
| 4b | 30.63 gentle snow, 108.77 hard snow, 0.99 rainy thunder, 0.98 rain | 12.87 hard snow hours became blizzard |
| 5 | 2.33 dry thunder | Added 51.99 sandstorm |
| 6 | None | Added 79.20 sandstorm |
| 7 | 45.99 rainy thunder, 43.65 clear, 45.57 rain | Same |
| 8 | 668.00 clear | Same |

**Wet mix alone.** (Replaced on 19 December by [thunder from warmth, moisture and strength](#storm-thunder). The mix code is removed.) Use the paired biome weights for Rain and RainyThunderstorm only in the middle monsoon stage. With identical episode rolls and durations, F=2 versus F=1 moved 2.82 hours/year at 2 and 0.99 at 7 from rain to thunder. FoggyRain and total scheduled wet hours stayed fixed. Neither arm changes ordinary draws. Live vetoes, transitions and interruptions can change realized wet hours.

**After thunder.** Independently replacing the first hour of the tropical clearing with rain added 29.68 scheduled rain hours/year at 1 and 12.20 at 7. Measure ignitions and losses before choosing this option. This trial retained the 11c thunder and settled cutoffs. New families taper near selected temperature, moisture or shadow thresholds. Real neighbour agreement still needs measurement.

**Limits.** Provisional durations, chances and inland blizzard threshold (strength ≥0.75). Site 4b had only nine evening squalls in 30 years. Site 8 spent 46% of time in scheduled clear alone. Check both against live controls. These are calendar requests before hourly eligibility, ordinary draws, daylight and hazards. The development captures are local. No held-out world, dated forecast, typhoon or flood trial here.

<a id="ordinary-live"></a>

## 11d · Loaded development maps · 18 December 2026

[Scenarios](../Mod/Pickle/Features/storm-families.feature) · [Measurements](../tests/Pickle.Steps/StormFamilySteps.cs) · [Sites, settings and prior controls](STORM_FIXTURES.md)

**Balanced, RimWorld 1.7.5041 rev1065, windowed macOS.** Same development world and load order as 11a-3. Harmony, Core, either no DLC or all five, Planetsmith 2.3.1, Settlements Addon 1.0.1, RimLogging, Pickle, Local Weather. The second switch is private to tests. No new public API, default episodes, cyclone or flood trigger.

**Selection.** The middle monsoon stage used the paired tile weights with F=1 until [19 December](#storm-thunder). FoggyRain stays separate. Live temperature selects the coastal form at each band, including rain in winter and snow in an unexpected freeze. Neither form may start between −0.5 and 0 °C. Only supported inland snow can end in a blizzard. Real weather vetoes and the existing fire relief rule remain in force.

**Forecast.** The tab estimates an average over five local years at two-hour midpoints. At an eligible scheduled sample the ordinary distribution is interrupted. On expiry the game’s repeat restriction applies to the next draw. A temperature veto leaves the ordinary model in charge. This approximates short stages and temperature changes. A dated query instead looks up the exact calendar segment. Plans across 20 years matched before and after reload for all nine sites. Reading the plan, rain estimate and climate and conditions APIs left current weather, age, duration, stage and game RNG unchanged.

**Controlled comparison.** The patched weather decider ran every tick, with temperature cache updates, ordinary draws and a 15-day lead-in after the opening. No storyteller, fire simulation or forced conditions. Three ordinary RNG seeds (5122–5124) each covered the same five consecutive local years per arm, 21,600 measured hours per site and arm. Column pairs show episodes off → on. The prior absent column is the separate 100-year 11a-3 control with different sampling. Estimates, population SD and extremes are for episodes on. Shares are percentages of all ticks by current Def. Dry means neither snow nor rain. Longest runs stop at local year boundaries. Missed starts include the lead-in and count each replay of a date. Every miss was outside the allowed temperature range. No disagreement with fresh hourly lookups on the first seed. Daylight sampled every 250 ticks with celestial glow above 0.6 never fell below 0.6 sky glow in the controlled runs.

### core

| Site | Prior absent rain | Rain off → on | Est. rain | Snow off → on | Est. snow | SD rain / snow | Longest dry / rain (h) | Dry thunder off → on | Missed / starts |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 24.68 | 26.70 → 31.14 | 30.65 | 0.00 → 0.00 | 0.00 | 6.06/0.00 | 163.1 / 115.1 | 0.37 → 0.47 | 0/1041 |
| 2 | 11.93 | 13.14 → 24.57 | 23.63 | 0.13 → 0.06 | 0.27 | 4.59/0.16 | 767.1 / 94.6 | 1.31 → 1.26 | 0/357 |
| 3 | 12.33 | 15.05 → 23.06 | 21.22 | 1.95 → 2.55 | 3.07 | 5.56/1.02 | 326.7 / 115.8 | 1.11 → 1.06 | 3/504 |
| 4a | 5.39 | 6.40 → 8.17 | 7.62 | 15.64 → 17.12 | 17.14 | 3.80/2.67 | 496.5 / 63.1 | 0.52 → 0.71 | 3/441 |
| 4b | 1.68 | 1.46 → 1.93 | 1.94 | 12.06 → 20.19 | 19.57 | 1.16/4.84 | 481.5 / 46.5 | 0.54 → 0.44 | 3/228 |
| 5 | 0.67 | 0.68 → 0.49 | 0.56 | 0.00 → 0.00 | 0.01 | 0.93/0.00 | 1440.0 / 50.3 | 1.69 → 1.79 | 0/24 |
| 6 | 3.09 | 1.71 → 1.71 | 2.92 | 0.00 → 0.00 | 0.00 | 2.11/0.00 | 1440.0 / 60.1 | 1.89 → 1.89 | 0/0 |
| 7 | 20.68 | 23.27 → 25.59 | 24.64 | 0.00 → 0.00 | 0.00 | 6.31/0.00 | 450.0 / 116.9 | 0.41 → 0.50 | 0/489 |
| 8 | 7.36 | 7.93 → 4.66 | 4.33 | 0.00 → 0.00 | 0.00 | 3.87/0.00 | 1440.0 / 61.3 | 1.30 → 0.81 | 0/150 |

### all-dlcs

| Site | Prior absent rain | Rain off → on | Est. rain | Snow off → on | Est. snow | SD rain / snow | Longest dry / rain (h) | Dry thunder off → on | Missed / starts |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 25.22 | 27.46 → 33.53 | 31.52 | 0.00 → 0.00 | 0.00 | 5.33/0.00 | 146.5 / 75.3 | 0.18 → 0.25 | 0/1041 |
| 2 | 11.27 | 14.27 → 24.76 | 23.60 | 0.23 → 0.14 | 0.25 | 5.44/0.31 | 632.8 / 99.4 | 1.08 → 1.03 | 0/357 |
| 3 | 11.48 | 12.93 → 21.94 | 20.42 | 1.38 → 2.81 | 2.94 | 4.85/1.27 | 404.7 / 111.1 | 0.82 → 1.09 | 3/504 |
| 4a | 5.15 | 5.55 → 9.48 | 7.77 | 15.86 → 19.51 | 17.67 | 4.93/3.16 | 436.9 / 162.4 | 0.60 → 0.43 | 3/441 |
| 4b | 1.48 | 0.93 → 1.33 | 1.68 | 14.47 → 20.77 | 19.37 | 1.47/4.78 | 495.9 / 53.8 | 0.34 → 0.53 | 3/228 |
| 5 | 0.53 | 0.57 → 0.21 | 0.52 | 0.00 → 0.00 | 0.01 | 0.50/0.00 | 1440.0 / 26.4 | 1.63 → 2.23 | 0/69 |
| 6 | 2.85 | 3.28 → 3.20 | 2.72 | 0.00 → 0.00 | 0.00 | 2.54/0.00 | 1440.0 / 61.3 | 1.05 → 1.49 | 3/78 |
| 7 | 20.35 | 20.94 → 24.64 | 25.23 | 0.00 → 0.00 | 0.00 | 4.46/0.00 | 438.7 / 91.6 | 0.32 → 0.36 | 0/489 |
| 8 | 6.64 | 7.53 → 4.34 | 3.98 | 0.00 → 0.00 | 0.00 | 3.12/0.00 | 1440.0 / 63.0 | 1.60 → 0.86 | 0/150 |

**Interpretation.** All 18 annual rain comparisons and four cold-site snow comparisons passed ±5 percentage points on unrounded values. The largest gaps were about 2.01 points for rain and 1.84 for snow. The trial roughly doubles rain at 2. At 8, at least one measured year had no precipitation in both profiles. Accurate averages alone do not establish that these changes are desirable.

**Cutoffs.** Among adjacent land pairs with some chance at either tile in the three sampled phases, 5.9% crossed a cutoff on Core and 4.8% with all DLC. In samples of about 300 pairs per group over 30 days, neighbours inside shared the stage in 89.3% and 93.2% of hours when either had a storm. Across the cutoff both figures were zero. Retain hard exclusions for missing weather and the approved geographic restrictions. Reducing a chance near a cutoff can reduce total disagreement hours, but cannot improve the conditional share against an ineligible neighbour. No additional smoothing chosen.

### Regional rain ranges

The [annual and quadrum range model](../src/Climate/RainRange.cs) estimates the middle 80 of 100 simulated years by sorting their liquid rain shares and dropping the lowest and highest ten. It replays five local temperature years twenty times with independent ordinary draws from one private deterministic random stream. When testing storms, each repeat sees the same five calendar years. Weather persists for a sampled duration and respects repeat and temperature rules. This estimates year-to-year variability in rainy **time**, not millimetres of precipitation or a confidence interval for the mean.

Each quadrum gets its own distribution from the same runs. The [chart](../src/UI/Climograph.cs) lists those ranges in the tooltip. The top of each blue bar shows mean rainy time for that quadrum. Pinned charts share a scale based on their means. An uncertain quadrum keeps its question mark.

In ordinary play the whole bar is solid. In the trial, estimate the same local year twice, keeping temperature, biome weights and local settings fixed and toggling scheduled episodes alone. If rainy time rises from 18% to 21%, draw 18% solid and three percentage points pale blue. If it falls to 16%, draw 16% solid. The tooltip compares both estimates where available. With only the total available, draw it solid. The base is an estimate, never a guaranteed minimum. Ordinary weather already includes random storms. Counting all storm hours again would count some rain twice. No allowance is added for fire relief or future typhoons.

The Weather tab keeps the existing average and the Terrain line still spans quadrums. If a quadrum is uncertain, the tab omits the yearly mean and comparison. A whole-year simulation can still supply a range. Missing estimates and endpoints that round to the same percentage get no extra line. Ranges follow each tile’s biome weights, rainfall, temperature, modifiers, weather durations and, in the trial, scheduled intervals. No tree-count multiplier. A fresh world has no standing vegetation survey for a prospective colony. Fires, droughts and other unexpected events can move an individual year outside the range.

The 100 controlled Core years in the [11a-3 reference](STORM_FIXTURES.md) already varied more in the rainforest at 1 (middle 80 years, 16.4–31.2%) than in the desert at 6 (0–7.0%) or extreme desert at 5 (0–2.6%). At 5, 75 years had no rain. These are pre-storm data without fire feedback. They support estimating each tile separately and cannot establish a causal effect of trees.

### Estimated variability and continuous play

The model range is shown to one decimal place below. “Inside” counts the 15 controlled years inside the unrounded interval. Winter counts both ordinary and scheduled dry or rainy thunder starts in the game's reported winter or permanent winter. These counts exclude the lead-in. They do not count individual strikes or separate flashstorm incidents. No thunder weather began below 0 °C.

[Continuous play](../Mod/Pickle/Features/storm-year.feature) started at absolute tick 62,505. All nine 75×75 maps ran together for 3,600,000 consecutive ticks (1,440 hours per map) under Cassandra Easy, no player orders, including opening days, conditions and large fires. No forced weather ticks were recorded. Play percentages use the full year. The last column measures time with the game's large-fire flag, which boosts eligible wet weights. One play year does not isolate the effect of that boost. These observations do not set a cap on individual years.

| Profile | Site | Model range (%) | Inside | Winter / all thunder starts | Play rain % | Play snow % | Large fire % |
|---|---|---:|---:|---:|---:|---:|---:|
| Core | 1 | 23.1–38.3 | 11/15 | 0/521 | 40.68 | 0.00 | 3.76 |
| Core | 2 | 16.4–32.1 | 14/15 | 6/91 | 24.50 | 0.63 | 0.04 |
| Core | 3 | 15.6–27.6 | 9/15 | 5/50 | 16.12 | 3.53 | 0.00 |
| Core | 4a | 3.2–12.4 | 10/15 | 0/23 | 4.62 | 18.24 | 0.00 |
| Core | 4b | 0.0–5.0 | 15/15 | 0/22 | 0.00 | 13.05 | 0.00 |
| Core | 5 | 0.0–1.9 | 14/15 | 10/56 | 1.06 | 0.00 | 0.00 |
| Core | 6 | 0.0–6.1 | 14/15 | 14/41 | 0.00 | 0.00 | 0.00 |
| Core | 7 | 17.9–32.1 | 10/15 | 0/274 | 29.39 | 0.00 | 0.11 |
| Core | 8 | 1.1–9.0 | 11/15 | 0/25 | 2.34 | 0.00 | 0.15 |
| All DLC | 1 | 24.7–37.1 | 10/15 | 0/533 | 36.93 | 0.00 | 5.94 |
| All DLC | 2 | 14.9–31.8 | 14/15 | 12/89 | 25.36 | 0.00 | 0.63 |
| All DLC | 3 | 14.2–26.1 | 10/15 | 7/51 | 15.09 | 4.35 | 0.00 |
| All DLC | 4a | 3.3–11.9 | 6/15 | 0/18 | 6.30 | 20.12 | 0.00 |
| All DLC | 4b | 0.0–4.0 | 14/15 | 0/23 | 0.06 | 22.27 | 0.00 |
| All DLC | 5 | 0.0–2.2 | 15/15 | 12/63 | 0.52 | 0.00 | 0.00 |
| All DLC | 6 | 0.0–5.8 | 13/15 | 11/32 | 4.25 | 0.00 | 0.00 |
| All DLC | 7 | 18.9–31.5 | 13/15 | 0/273 | 25.69 | 0.00 | 0.92 |
| All DLC | 8 | 0.0–8.3 | 14/15 | 0/30 | 2.46 | 0.26 | 0.01 |

Across both profiles 217 of 270 controlled site-years fell inside the annual bands (108/135 Core, 109/135 all DLC). Coverage varies. Only 6/15 at the all-DLC snowy coast fell inside, so check more winters before claiming site-level coverage. The tab states the share of **simulated** years. At the tropical site the unfiltered Core year exceeded the interval and the all-DLC year came close to its upper end. There is no evidence yet of persistent bias attributable to fires. Keep fire feedback in the game and explain it on the tab. Planting quantities remain outside the weather estimate.

### Regional survey

Median width of the annual range in percentage points. For each biome take 50 non-water tiles spaced across the ordered IDs on the development world. All 50 yielded distinct rounded endpoints in each arm. These estimates use each tile's weather inputs. No assumption that tree cover by itself causes the difference.

| Biome | Core off → on | All DLC off → on |
|---|---:|---:|
| Tropical rainforest | 15.62 → 14.31 | 15.97 → 13.68 |
| Temperate forest | 14.17 → 13.12 | 10.90 → 12.01 |
| Boreal forest | 7.92 → 7.50 | 7.36 → 7.08 |
| Desert | 5.14 → 5.28 | 5.49 → 5.42 |
| Extreme desert | 1.94 → 1.94 | 2.01 → 1.88 |

<a id="season-retune"></a>
## 11d retune · 18 December 2026 · Gate C open

This section supersedes the initial 11d trial figures above for the [owner's retune](archive/IMPLEMENTATION_PLAN_1.0.0.md#storm-retune-decision). Only the extended test calendar changes. The shipping mod still uses its ordinary five-year estimate and no scheduled episodes.

**Fronts.** Moist temperate land in the westerlies can receive fronts even when the immediate upwind neighbour is land. Multiply the existing chance by 1 − 0.85 × continentality. Keep the positive belt score, temperature and moisture gates. Keep the local onshore requirement for coastal snow. Squalls ramp from zero at seasonal phase −0.25 to full strength at 0.65. No cooldown. The typhoon window is a separate 11g decision.

**Monsoons.** Exclude Desert and ExtremeDesert. Ramp moisture from 0.5 to 1.3 and seasonal phase from −0.25 to 0.85. Retain the wet-share and temperature ramps. Reduce the base chance from 10% to 6% per opportunity. Each source region draws a year multiplier of 0.2 + 2.4 × U² for a uniform U and a four-day multiplier of 2.2 (40%) or 0.2 (60%). Each averages one. Both are deterministic functions of region, local date and world seed. Shift the southern boundary by 30 days. Nearby tiles sharing an opportunity get the same multipliers. Keep the weighted thunder middle stage. Halve the clearing after standalone afternoon thunder to 1–2.5 hours in the extended trial.

### Core survey

Repeated Claude’s one-in-four land survey and 20-year calendars on the three development worlds. Summer is the local quadrum with the highest mean seasonal phase. Autumn follows it. Eligibility uses all sampled temperate tiles with absolute belt latitude 30–60° and moisture ≥0.5. Starts use up to 40 tiles per group and hemisphere, weighted equally per sampled tile. Counts include scheduled thunder, monsoon, marine and squall onsets before overlap and vetoes. The offshore column means a coast without an upwind ocean tile. It includes other orientations besides east.

| World | Temperate tiles | Autumn eligible, old → new | Starts per autumn, old → new | Offshore starts, old → new | Warm coast summer monsoon hours, old → new | Warm coast summer rainy time, old → new |
|---|---:|---:|---:|---:|---:|---:|
| 11-dev | 12,497 | 1.17 → 67.58% | 0.13 → 0.36 | 0 → 0.45 | 72.0 → 32.3 | 38.2 → 30.4% |
| parity-beta | 5,169 | 1.95 → 75.20% | 0.25 → 0.71 | 0 → 0.89 | 25.8 → 13.9 | 30.3 → 28.8% |
| wind-10a-south | 6,032 | 0.75 → 81.86% | 0.13 → 0.41 | 0 → 0.46 | 56.4 → 28.3 | 35.7 → 29.8% |

The highest offshore averages were 2.20, 3.05 and 2.20 starts per autumn. Many eligible tiles still see less than one per season. Warm coast summer thunder opportunities that became episodes averaged 3.79, 5.29 and 4.20 starts in both runs. Summer rainy time compares the previous five-year forecast with the new 20-year forecast, so the sampling window also changed. Scheduled hours use the same 20 years for both runs. All 464 sampled desert and extreme desert tiles had zero monsoon hours across 9,280 tile-years.

**Mild and severe years.** On tiles averaging at least one summer monsoon start per year, count hours won by monsoons after overlaps at hourly midpoints. A break is a gap between two such runs within one local calendar year. Ordinary rain or another storm may fill it. Annual boundaries can split long spells. The percentiles pool tile-years within each world.

| World | Tiles | Annual hours P10 / median / P90 | Longest uninterrupted run | Median breaks per year | Years with a break | Thunder hours within monsoons |
|---|---:|---:|---:|---:|---:|---:|
| 11-dev | 117 | 23 / 85 / 172 | 135 h | 2 | 1,756 / 2,340 | 7,263 |
| parity-beta | 45 | 28 / 89 / 179 | 118 h | 2 | 702 / 900 | 3,387 |
| wind-10a-south | 67 | 21 / 89 / 198 | 136 h | 2 | 979 / 1,340 | 5,825 |

### Independent calendar years

Use local years 1–20 for the trial forecast, both with and without episodes. The range now uses five repetitions of 20 years. [Storm families](../tests/Pickle.Steps/StormFamilySteps.cs) runs three disjoint five-year blocks in years 21–35, seeds 5122–5124, paired off and on. Each block has one quadrum of unscored lead-in. The table compares mean liquid rain percentages. Thunder counts include ordinary and scheduled rainy and dry thunder starts during the 15 scored years.

| Site | Core forecast / measured | All DLC forecast / measured | Core thunder off → on | All DLC thunder off → on |
|---|---:|---:|---:|---:|
| 1 | 31.55 / 32.48 | 32.50 / 33.61 | 73 → 543 | 78 → 555 |
| 2 | 18.61 / 16.59 | 18.49 / 18.07 | 47 → 60 | 45 → 59 |
| 3 | 20.31 / 21.16 | 19.51 / 20.24 | 48 → 45 | 50 → 51 |
| 4a | 7.83 / 7.42 | 7.98 / 9.17 | 24 → 23 | 23 → 22 |
| 4b | 2.00 / 1.69 | 1.73 / 1.59 | 17 → 19 | 15 → 25 |
| 5 | 0.57 / 0.68 | 0.52 / 0.24 | 37 → 46 | 37 → 47 |
| 6 | 2.92 / 1.71 | 2.71 / 2.56 | 41 → 41 | 29 → 27 |
| 7 | 24.31 / 25.36 | 24.93 / 25.17 | 56 → 271 | 51 → 283 |
| 8 | 4.24 / 4.22 | 3.90 / 4.20 | 38 → 26 | 45 → 31 |

Annual mean rain passed ±5 percentage points at all nine sites on both profiles. Maximum absolute error was about 2.02 points on Core and 1.19 with all DLC. Frozen time at 4a and 4b passed too (largest difference 2.90 points at 4b with all DLC). The annual range covered 114/135 Core and 113/135 all-DLC years. These checks do not establish accuracy for individual quadrums. The longest observed liquid run was 118.6 hours on Core at 3 and 130 hours with all DLC at 7. Lightning frequency at 1 and 7 still needs explicit review.

### Higher thunderstorm rate · keep experimental

The [Core rate probe](../tests/Pickle.Steps/StormRateSteps.cs) temporarily added 0.5 times the transition fraction to WeatherManager.RainRate only during a matching scheduled rainy thunderstorm. At full strength the scheduled map read 1.5, the ordinary map and shared Def stayed at 1.0. The overlay object and two ambient sound volumes stayed the same. This checks renderer inputs and mixer values only. The game draws the worker overlays independently of this getter. A higher number alone gives no demonstrated visual or audible improvement.

In four fire runs per arm, relief crossed 0.01 at ticks 1527, 1527, 42, 42 with the higher rate and 42, 1541, 1541, 1541 with the normal rate. The scheduled onset was tick 1500. Earlier rain pre-empted several observations. The 14-tick difference follows the 4,000-tick blend. No inference about fire damage. The game also multiplies electrical fire chance by the live rate. Static inspection of installed 1.7 assemblies found live readers in Dubs Bad Hygiene water storage, PipeSystem and Uncompromising Fires. Other code reads the unchanged Def. No live cross-mod validation of values above one. Keep the rate patch in Pickle only, pending review.

<a id="autumn-fronts"></a>
## Autumn front update · 18 December 2026

[Owner target](archive/IMPLEMENTATION_PLAN_1.0.0.md#autumn-storm-target). Compare the local midday seasonal phase with the previous day at each marine opportunity. Only while cooling, blend the usual chance into a 12–21% peak as phase falls from 0.60 to 0.40. Fade from −0.05 to −0.88. The peak gains up to five points from moisture and four from westerlies. Retain temperature, biome support and inland attenuation. This opens the calm belt edge during the peak. Spring stays unchanged. The ramp begins in late summer.

Twenty years per tile, same Core sample as before. Count thunder, marine, monsoon and squall starts before overlap. Group by each tile's mean in the quadrum after local summer. Counts below cover ocean-adjacent tiles with absolute belt latitude 30–60° and moisture ≥1.

| World | Tiles | Starts before → after | Below 0.5 | 0.5–<2 | 2–<4 | 4+ | Quiet autumns | Busiest 10% mean | Autumn rainy time before → after |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 11-dev | 126 | 0.62 → 3.60 | 0 | 14 | 76 | 36 | 5.4% | 8.00 | 9.6 → 19.2% |
| parity-beta | 78 | 0.95 → 4.07 | 0 | 6 | 32 | 40 | 3.8% | 8.53 | 9.0 → 18.0% |
| wind-10a-south | 75 | 0.51 → 3.44 | 1 | 6 | 44 | 24 | 5.5% | 7.61 | 8.2 → 17.1% |
| Pooled | 279 | 0.68 → 3.69 | 1 | 26 | 152 | 100 | 5.0% | 8.11 | 9.0 → 18.3% |

One boreal coast (105370, winter −26.69 °C, summer 7.61 °C) cooled through the rain window early and averaged 0.15 starts. The 28 coasts at 36.6–40° averaged 3.83. The 211 moist inland samples averaged 1.81. Autumn exceeded both spring and summer on 270/279 coasts. Spring stayed at 0.97 starts and summer rose from 1.28 to 1.37, with summer rain increasing 0.21 percentage points.

Of 5,580 individual autumns, 279 had no starts. The 90th percentile was seven and the maximum 17. At hourly midpoints 43,163 of 360,757 hours with an active episode had overlapping episodes. The longest consecutive scheduled wet run within an autumn was 75 hours before map vetoes and local conversion to snow. The longest liquid run across all seasons in the nine Core site logs was 122.6 hours. The calendar counts precede any typhoon work.

<a id="torrential-rainy-season"></a>
## Torrential rain in the rainy season · 19 December 2026

Owner decision. Rainy-season storms of strength 0.75 or more (the top quarter) bring Odyssey's torrential rain in their heavy band, where the biome allows it (or in temperate forest, which the owner added) and the season is above freezing. Others keep thunder or rain. The river's one chance to flood moves to an hour into that band, because torrential water starts covering the banks after 1.6 hours. Trial only, off in ordinary play.

At site 2, 9 of 41 storms in ten years had it. Windowed `@long-storm` passed (`pickle-wymteq2g`) on a strength 0.75 storm: 10.2 h rain, 7.8 h torrential, 18.8 h rain, one river flood, one torrential flood through a reload, and the torrential water stopped with the band. The default climate checks passed. Not rerun: the annual rain comparison in `storm-families` (all these weathers rain at the same rate, so totals should not move).

<a id="monsoon-length"></a>
## Rainy-season storm length · 19 December 2026

The owner asked for length to follow how a storm forms. Afternoon convection stays short. Stalled fronts and monsoon surges, both `Monsoon` episodes, now last longer when stronger. Trial only, off in ordinary play.

| Part | Before, any strength | Weakest | Strongest |
|---|---:|---:|---:|
| First rain | 6–14.4 h | 4–8.8 h | 8.8–12.8 h |
| Heavy band | 2.4–4.8 h | 2–4 h | 8–12 h |
| Last rain | 9.6–24 h | 7.2–16 h | 13.6–23.2 h |
| Whole storm | 18–43.2 h | 13.2–28.8 h | 30.4–48 h |

Ranges move evenly with strength. Episode IDs, starts, places and strengths are unchanged. Two days stays the maximum, so the calendar still looks back far enough.

Thirty-year offline replay, same episodes before and after, all DLC:

| Site | Weak, middle, strong third: mean whole storm | Mean heavy band | Rain h/y | Thunder h/y | Storm floods a year |
|---|---|---|---:|---:|---:|
| 2 before | 31.4 / 31.1 / 31.9 h | 3.6 / 3.7 / 3.8 h | 131.6 | 3.7 | 1.17 |
| 2 after | 24.5 / 30.3 / 37.2 h | 4.2 / 6.6 / 9.2 h | 126.2 | 6.8 | 1.13 |
| 7 before | 30.5 / 30.9 / 30.2 h | 3.8 / 3.7 / 3.8 h | 36.9 | 46.8 | 0.33 |
| 7 after | 24.1 / 30.5 / 37.4 h | 4.4 / 6.7 / 9.6 h | 34.1 | 48.6 | 0.33 |

Every other site is identical. Rain plus thunder falls 1.7% at site 2 and 1.2% at site 7.

**Limit, fixed [below](#storm-thunder).** The biome's own odds chose thunder or plain rain for the heavy band. It was thunder in 32 of 105 storms at site 2 and 15 of 38 at site 7. In the rest the band was ordinary rain, with nothing to set it apart on screen.

**Evidence.** Offline `families` and `storm-flood` replays passed, with new length checks. Windowed `zsh .local/11a/run.sh 'all-dlcs|@long-storm|0'` passed 1/1 (`pickle-ga871a_9`). It found a strength 0.75 storm on site 2's real calendar with 10.2, 7.8 and 18.8 hour bands, skipped through the quiet parts, saved and reloaded in the heavy band, finished on time and flooded once. Before and after output is in `.local/11d-length`.

**Not tested.** The default `Climate.Tests` run, `storm-families` and its annual rain check, `storm-schedule`, Core, the multi-world season survey above, and wind, power and dimming over longer storms.

<a id="storm-thunder"></a>
## Thunder in rainy-season storms · 19 December 2026

Lightning needs air that rises fast enough to carry water well above freezing. Warmth and moisture feed the updraught and something has to lift it. The owner asked for thunder to follow that instead of the biome's fixed weights.

**Chance that the heavy band thunders = warmth × moisture × (0.5 + strength)**, capped at 100%.

| Part | Value |
|---|---|
| Warmth | 0 at 12 °C to 1 at 26 °C, from the tile's seasonal temperature when the storm starts |
| Moisture | 0 at 0.5 to 1 at 1.5. One yearly figure per tile |
| Strength | The episode's own, 0 to 1, standing in for lift |

Zero where the biome never allows rainy thunderstorms. Each episode has one fixed draw, so nothing is saved and no game random number is used. Lengths, timing, afternoon thunderstorms, sea fronts and the game's strike rate are unchanged.

Thirty-year offline replay, all DLC, share of rainy-season storms with a thundery heavy band:

| Site | Weak third | Middle third | Strong third | All | Thunder h/y | Rain h/y |
|---|---:|---:|---:|---:|---:|---:|
| 2 before | 33% | 24% | 34% | 30% | 6.8 | 126.2 |
| 2 after | 33% | 50% | 77% | 53% | 12.3 | 120.6 |
| 7 before | 36% | 38% | 50% | 39% | 48.6 | 34.1 |
| 7 after | 64% | 88% | 100% | 82% | 52.2 | 30.5 |

Rain plus thunder is the same before and after, and every other site is identical. Site 7's hours include its afternoon thunderstorms. At the game's two strikes an hour, site 2 gains about 12 strikes a year and site 7 about 8.

**Evidence.** Offline `families` passed with new checks on warmth, moisture, strength and missing data. Windowed `zsh .local/11a/run.sh 'all-dlcs|@long-storm|0'` passed 1/1 (`pickle-n2f3gr9d`). Ten years of site 2's real calendar gave thunder in 5 of 14 weak, 9 of 14 middle and 11 of 13 strong storms. A strength 0.97 storm ran 10.1 hours of rain, 8.2 of thunder and 19.9 of rain, through a reload, and flooded once. Before and after output is in `.local/11d-length`.

**Not tested.** Fire losses from the extra strikes, the default `Climate.Tests` run, `storm-families`, `storm-schedule`, Core, and wind and dimming over longer storms.
