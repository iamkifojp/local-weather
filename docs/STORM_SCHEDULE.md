# Regional storm schedule · Tasks 11c–11d

[Rules](../src/Climate/StormClimate.cs) · [Calendar](../src/Climate/StormSchedule.cs) · [Map driver](../src/Game/ScheduledWeather.cs) · [Game hook](../src/Patches/StormStagePatch.cs) · [Game checks](../Mod/Pickle/Features/storm-schedule.feature)

**Dormant prototype.** The code is in the mod, but no setting turns it on. Only tests do. The game driver covers two storm families, trialled at sites 1 and 8. The [11d offline replay](#ordinary-replay) opts into seven more. Chances and lengths are placeholders for 11d.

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

**Accepted exception · 18 December 2026.** If a fire cuts rain short and a rain lock then starts, loading a save while both are active can bring rain back when the lock expires. This case came from [code review](../IMPLEMENTATION_PLAN.md#storm-schedule-accepted) and was outside the tested histories above.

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

**Wet mix alone.** Use the paired biome weights for Rain and RainyThunderstorm only in the middle monsoon stage. With identical episode rolls and durations, F=2 versus F=1 moved 2.82 hours/year at 2 and 0.99 at 7 from rain to thunder. FoggyRain and total scheduled wet hours stayed fixed. Neither arm changes ordinary draws. Live vetoes, transitions and interruptions can change realized wet hours.

**After thunder.** Independently replacing the first hour of the tropical clearing with rain added 29.68 scheduled rain hours/year at 1 and 12.20 at 7. Measure ignitions and losses before choosing this option. This trial retained the 11c thunder and settled cutoffs. New families taper near selected temperature, moisture or shadow thresholds. Real neighbour agreement still needs measurement.

**Limits.** Provisional durations, chances and inland blizzard threshold (strength ≥0.75). Site 4b had only nine evening squalls in 30 years. Site 8 spent 46% of time in scheduled clear alone. Check both against live controls. These are calendar requests before hourly eligibility, ordinary draws, daylight and hazards. The development captures are local. No held-out world, dated forecast, typhoon or flood trial here.
