# Regional storm schedule · Task 11c

[Rules](../src/Climate/StormClimate.cs) · [Calendar](../src/Climate/StormSchedule.cs) · [Map driver](../src/Game/ScheduledWeather.cs) · [Game hook](../src/Patches/StormStagePatch.cs) · [Game checks](../Mod/Pickle/Features/storm-schedule.feature)

**Dormant prototype.** The code is in the mod, but no setting turns it on. Only tests do. It covers two storm families, trialled at sites 1 and 8. Chances and lengths are placeholders for 11d.

## How it works

The world is divided into bands of 10° cells. Each cell has fixed opportunities for every day, worked out from the world seed, the cell and the date. An opportunity sets the place, radius, strength, start, stages and a roll. Nothing is saved and no game random number is drawn.

| Family | Opportunities | Radius | Stages |
|---|---|---|---|
| Afternoon thunder | 2 a day, starting 13:00–17:00 at the cell's reference longitude | 5–9° | Rainy thunderstorm 2.4–4.8 hours, then clear 2–5 hours |
| Settled weather | 1 a day | 8–14° | Clear 2–5 days |

Thunder wins over settled weather. After that the stronger episode wins, then the lower ID.

**On a map.** A stage steps in on its first tick, when a new colony lands during it, or when the last protection ends. Otherwise the game's weather stands. The regional clock never waits, so a missed stage is not replayed. The game ends each stage itself through its normal duration.

**Protections.** Forced weather, Anomaly brightness changes, the stage weather's own temperature limits, conditions that prevent rain, the rain lockout, the opening days and the tutorial all hold a stage back. API-only turns the schedule off.

## For review: a change from the plan

The plan proposed testing the climate at one source point per region. Here **each tile compares its own climate chance with the same fixed roll**.

- Neighbouring colonies agree because their climates are similar. Region borders play no part.
- A dry source point cannot starve a rainy island, and a wet one cannot bring storms to a desert.
- It needs no scan of the planet.

The cost is that a storm can skip a tile inside its radius if that tile's chance is lower. At the storm times of one colony, another has the same stage this often:

| Distance | 0.3° | 1° | 2° | 4° | 8° | 16° |
|---|---:|---:|---:|---:|---:|---:|
| Same stage | 94.3% | 83.3% | 71.0% | 51.5% | 21.9% | 0.4% |

Typhoons in 11g still need a source and a path.

## Results in the game

RimWorld 1.7.5041, windowed, seed 5122, `local-weather-11-dev`.

- **Calendar.** Sites 1 and 8 had episodes. Sites 2, 3, 4a, 4b, 5 and 6 had none, as their climates require. Site 7 had settled spells. All 154,787 land tiles kept the same climate and the nine sites the same calendar after saving and loading.
- **Two maps and more.** Three colonies 0.55° and 2.85° apart, two of them in different region cells, started one thunderstorm on the same tick. It interrupted clear, foggy and rainy weather. After a save and reload partway through, all three cleared on the same tick and handed back to the game on the same tick. Slip was zero ticks throughout.
- **Gray Pall.** It held one colony through the onset and a reload while the other followed the storm. When it ended, the first colony joined the remaining 7,052 ticks. Both cleared together.
- **Other protections.** With two protections overlapping, the stage waited for the last one. Forced weather that outlasted a stage left nothing to replay. API-only, the tutorial, switching on partway and another mod's hook all left the weather alone.
- **Cold crossing.** A staged rain stage met a cold snap at the approved Gate A strength on the game's own ramps. Rain gave way below 0 °C after 9,573 ticks and returned at 0 °C after 17,973, then ended on time. This shows the mechanics only, because no rain family is scheduled at that site yet.
- **Dormant.** A year of weather at each site was identical with and without the hook, including durations, temperatures and the random state.
- **Cost.** 3 ns per map per tick while dormant, 13–14 ns between stages and 44–51 ns in a stage, with no allocation. Looking up a tile from cold took 30–98 µs. Whole-tick cost is not measured yet.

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

Eight fires per row on all-DLC maps: nine wooden rooms and fresh grass, with about 120 cells lit. The storm stage was due 1,500 ticks after ignition and planned for 8,000. Runs lasted 12,000 ticks. Rows share their setup and seeds but are not identical tick by tick.

| Map | Arm | Walls lost | Grass lost | Below the large-fire level and staying there |
|---|---|---:|---:|---:|
| Tropical rainforest | No storm | 52% | 32% | 5 of 8 |
| | Rain | 36% | 22% | 7 of 8 |
| | Rainy thunderstorm | 32% | 21% | 7 of 8 |
| Extreme desert, built colony | No storm | 90% | 33% | 0 of 8 |
| | Rain | 53% | 24% | 1 of 8 |
| | Rainy thunderstorm | 54% | 23% | 1 of 8 |

- Scheduled rain helped most in the desert, where the game brought none of its own. In the rainforest the game usually brought rain at once.
- Thunder rain did no worse than plain rain here.
- **The game cuts the rain short.** In a large fire it ends any weather at a quarter of its length. An 8,000-tick stage stopped after 2,000. In the desert the weather then usually turned dry and the fires grew again. The [approved fire trial](STORM_AUDIT.md#large-fires-and-temperature-incidents) keeps this rule, so the prototype does not work around it.
- **Scheduled lightning starts large fires.** During the two-map storm, one to three of the three colonies passed the large-fire level in each run. A dry stage then ends early by the same rule. The timing test records these fires and then holds fire danger at zero, because it tests the calendar. 11d needs to measure losses.

## Temperature hook

`AggregateTemperatureOffset` has one reader outside the game conditions: `TileTemperaturesComp.CheckCache`, which looks up the loaded map for its tile. A later hook can therefore identify the map. World-wide conditions add nothing there, because the game asks them with no map. `CompCauseGameCondition_TemperatureOffset` reads single conditions for display only.

## Known limits

- If another mod patches `WeatherDeciderTick`, `StartNextWeather` or `ChooseNextWeather`, scheduled storms stay off and one warning is logged.
- A storm that interrupts a change of weather drops the earlier blend. One thousand ticks into a change to foggy rain, the rain rate jumped from 0.25 to 1.00. The look of this belongs to 11e.
- Not tested in the game: the opening eight days, a live brightness change with the real calendar, landing partway through a real storm, large-fire losses with colonists, and Windows.
