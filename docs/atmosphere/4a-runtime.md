# 4A · The new weather running in the game

Plan written 28 December 2026 by Claude Code. **Approved with changes by the owner the same day:** up to 15 s of calculation on the loading screen is fine, and players choose the new model with a checkbox that is off by default.

## Goal

Any colony on a Planetsmith world gets the accepted weather, worked out inside the game: highs, lows, fronts, rain, snow, temperature, wind, cloud and typhoons. The trial colony only replays a file made offline. 4A replaces that file with live calculation.

**The mod loads in 1.1 mode.** A checkbox in the mod options turns on the new 1.2 weather. It arrives in 4A-5 and stays off by default. 4C settles how the new weather shares control with the game's own events before release.

**Not in 4A:** local mountain and coast winds (4B), storyteller and protections (4C), cloud shadows (4D), turbine balance (4F), HUD (5A), typhoon alerts, eye and floods (5C), forecasts and the landing screen (5D), save tags (6A), tuning on generated worlds (6C). Cold cyclones, storm birthplaces and the weak autumn stay postponed.

## What was found

| Fact | Effect on the plan |
|---|---|
| The wind and front code pulls in 45 files and 14,000 lines, but building one world runs only about **1,280 lines** in 18 files | Port only the lines that run. Rejected experiments stay in Python |
| Site weather and sky add about 300 lines. Storms already have a 583-line C# version | The storm version is a starting point, not finished. It lacks C1–C3 |
| Building one world and three years of highs and lows takes 7.8 s in Python with the profiler on. Nearly all of it steps 366 systems one at a time | Should be much faster in C#. Not measured yet |
| Wind works on a 72 × 144 grid with four sample dates. Its fields take about 4 MiB | Cheap to keep in memory |
| Twenty storm years took 749 ms in C#, against a 50 ms target. That left out wind fields and random draws | Run it on the loading screen, never on the landing click |
| Daily temperature is balanced across all three offline years together | A single game year needs one fixed window (rule 4) |
| Highs, lows and storm wobble use numpy's random generator | Port it, so the game gives the same accepted weather (rule 2) |
| RimWorld 1.7 runs on .NET 10, the runtime used for the timings | The [3D-2](3d2-impacts.md) note about Mono was wrong and is corrected. Timing inside the game is still unmeasured |

## Rules

1. **Two layers.** Calculation goes in `src/Climate` with no RimWorld, Unity or Planetsmith types, so it can be tested without the game. `src/Game` copies the world's values in and applies the results. Only the Planetsmith reader names Planetsmith.
2. **Same weather as offline.** No retuning while porting. The random generator is copied exactly, so each stage is compared number by number with Python.
3. **Work on the loading screen.** With the checkbox on, calculate when a world is made or a game is loaded, or when the box is ticked. World values are copied first, and the calculation touches no game objects. With it off, none of this runs. Results for an old world are thrown away.
4. **Same answer every time.** Weather depends only on the world, its seed, the place and the date. Never on what was asked first, when the game was loaded or how many colonies exist. Each year is calculated with one fixed margin on either side.
5. **Storms start from year 0 of the game calendar** and run forward, because each storm feels the trails of earlier ones. Keep yearly checkpoints in memory. Save nothing.
6. **Work by the hour.** Each colony keeps its current year by the hour. Ticks only read between two hours.
7. **Fail safely.** If a value is missing or the calculation fails, that world keeps 1.1 weather, with one line in the log.
8. **1.1 is unchanged when the checkbox is off**, including its API, settings and saves.

## Steps

One commit each, in order. Stop and report if a required mark is missed.

| Step | Work | Done when |
|---|---|---|
| **4A-1** Winds | Random generator, world grid, frozen winds (`SC+M2+I` with `FZ`), sea temperatures | Earth and the three development worlds match Python. Timed |
| **4A-2** Everyday weather | Highs, lows, fronts, rain, temperature and sky for one place and year | The Beijing twin, nine development colonies and four Earth cities match Python. Timed |
| **4A-3** Typhoons | Extend the C# storms with real widths, pressure-based rain, starting strengths and the ordinary–typhoon rain split. Skip distant old trails. Make all inputs live | Twenty Earth years match the C2b storms and C3 rain. Timed. **Closes carried item 1** |
| **4A-4** Small corrections | The changes promised at Gates B and T: snow only near freezing, less clockwork starts for daytime showers, cloud building 2–3 hours before them. Each separate and compared with the exact version | Yearly rain unchanged and the 24-city rain marks still pass |
| **4A-5** In the game | World reader, loading-screen work, colony cache and the checkbox. The seven trial hooks read live weather | One windowed scenario passes (below) |

4A-1 to 4A-4 change nothing a player can see, even with the checkbox on. 4A-5 is the first to see in play.

**During typhoons in 4A-5,** rain and wind come through the same live values as everyday weather. Alerts, the eye, storm stages and floods wait for 5C. Until then 1.1 storms pause on the new-weather colony, as in the trial.

## Marks

Registered here before any code. Scored once per step, except that a porting mistake may be fixed and compared again. Changing a rule or number to pass is not allowed.

**Match with Python**

- Random draws identical. Winds and pressure within 1e-6 of their own units. The ocean solver stops at a small error, so sea temperature is allowed 0.001 °C.
- Same highs, lows and fronts, with positions within 0.001° and times within 0.01 h.
- Hourly rain within 0.01 mm, temperature within 0.01 °C, and the same rain, snow and sky sign in at least 99.9% of hours.
- Same storms and meetings, with positions within 0.001° and winds within 0.01 m/s.
- For these comparisons C# uses the offline three-year window. The single-year window is checked separately: rain within 1% for the year, temperature within 0.1 °C of the three-year answer, and no jump over 0.1 °C at New Year beyond the usual hourly change.

**Same answer every time**

- Asking in reverse order, from two threads, after clearing the cache or after a rebuild gives identical results.
- Year 19 from checkpoints equals year 19 calculated straight through.

**Speed on this Mac.** Targets are provisional and may be missed only with the owner's agreement.

| What | Target |
|---|---|
| **Everything added to the loading screen** | aim for 5 s, never over 15 s |
| Longest pause added to one frame while playing | under 5 ms |
| Added to each tick for one colony | no more than the trial's 3 µs |
| Memory kept | under 100 MiB |

The old 50 ms target is dropped. The owner compared this with another weather mod that adds about 30 s to each load without complaints, and set 15 s as the limit.

**During play.** Only small pieces are left, such as a colony's next year or a new settlement. Prepare those ahead of time so they fit the frame target.

## Checks

Only what the change needs, as the project rules require:

- **4A-1 to 4A-4:** build, and one console comparison per step. No game launch.
- **4A-5:** build, and **one windowed scenario** on `11-dev-earth30`: the Beijing twin matches the hours the console test wrote after 4A-4 (the old trial file predates those corrections), a second colony has its own weather, a rain ban holds rain back, a save and reload gives the same hour, and clearing the checkbox restores 1.1. It also records the added loading time, longest frame and tick time.
- No full suite, no matrix and no planet tuning.

## Risks

- **Long saves.** Year 40 needs forty storm years, about 1.3 s of loading at the measured speed. Everyday weather needs only its own year. Storms also feel passing lows, so those lows are needed for every storm year. That cost is unknown until 4A-2.
- **Generated worlds.** Typhoons are tuned on Earth only. On generated worlds 4A checks that they work, not that they are right.
- **Mismatch on screen.** The landing screen and Weather tab describe 1.1 weather until 5D. That is one reason the checkbox stays off.
- **Size.** About 2,500 lines of C#. If 4A-1 cannot match Python after two targeted fixes, stop and bring the owner a choice.

## Carried items

1. C# version and speed of the new typhoon rules: 4A-3, **closed 28 December 2026**.
2. Flood chances with narrower storms: 5C.

Both were agreed by the owner on 28 December 2026.

## 4A-1 results · 28 December 2026

**All marks passed on the first comparison.** Nothing was retuned. The new code is not connected to the game yet.

| Compared with Python | Largest difference | Limit |
|---|---|---|
| Pressure, four worlds | 9e-9 | 1e-6 |
| Wind at three heights | 1e-9 | 1e-6 |
| Sea temperature | 3e-7 °C | 0.001 °C |
| Even random draws | none | identical |
| Bell-curve draws, 900,000 | 9e-16, in the rare tail only | identical |

The last row is a rounding difference in the final digit, because .NET lacks one function numpy uses. The sequence of draws never drifts apart.

| Speed, outside the game | Time |
|---|---|
| Averaging 590,492 tiles onto the grid | 8 ms |
| Winds and sea temperatures | 65–91 ms, 150 ms in a new process |

- Worlds that are all land or all sea give usable numbers.
- The mod and climate tests build with no warnings. No game launch, and the older test suite was not run.
- **Not tested:** ice within 20° of the equator, which none of the four worlds has, and copying tile values from the game (4A-5).
- **Different computers** may differ in the last digits, because sums are split to suit each processor. The weather should look the same, but this has not been checked.
- **For release (6G):** the draw tables come from NumPy, so include its licence notice with the mod.

Code: [winds](../../src/Climate/AtmosphereWinds.cs), [grid](../../src/Climate/AtmosphereGrid.cs), [random draws](../../src/Climate/AtmosphereRandom.cs).

```bash
python3 -B -m tools.atmosphere.export_4a winds
```

```bash
/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tools/atmosphere/parity_4a/Parity.csproj -c Release
```

## 4A-2 results · 28 December 2026

**The C# weather matches Python. One mark about working out a single year missed. The owner accepted it on 28 December 2026.** No rule or number was changed. Nothing is connected to the game yet.

Compared over three years at 52 places: the 27 locked sites on the development worlds, the Beijing twin and 24 Earth cities. The registered 14 are among them.

| Compared with Python | Largest difference | Limit |
|---|---|---|
| Which highs and lows form, and when | none | same |
| Their positions | 7e-8° | 0.001° |
| Front times | 1e-8 h | 0.01 h |
| Hourly rain | 2e-8 mm | 0.01 mm |
| Temperature | 6e-9 °C | 0.01 °C |
| Wind | 1e-8 m/s | 1e-6 |
| Pressure | 4e-9 hPa | 1e-6 hPa |
| Rain or snow, and sky sign | same in every hour | 99.9% |

Asking in reverse order, after a rebuild, from two threads or after clearing gives identical years.

**Two porting mistakes were fixed after the first comparison.** Python leaves out the outermost edge of a high, and any system that only brushes past. The C# kept both, which moved the wind by up to 0.00002 m/s.

### The missed mark

The game works out one year at a time, with 30 days on either side. That was to stay within 0.1 °C of the three-year answer.

| | Largest gap from the three-year answer |
|---|---|
| Middle year | 0.03 °C |
| First and last year | **0.62 °C**, missed in 70 of 104 cases |
| Step at New Year | 0.04 °C (passed) |
| Rain for the year | none (passed) |

The largest gaps are all within a few hours of the two outer ends of the three-year window. The cause is the window: it stops there, so its own balancing is off at the ends. An added check, not a registered mark, used a five-year window with ends a full year away. The single years are within 0.03 °C of it everywhere, and the three-year answer is off by the same 0.62 °C. **The single-year answer is the better one.** The mark should have covered only the middle year.

### Speed, outside the game

| | Time |
|---|---|
| Highs and lows for one year of a world | 9 ms |
| One place for one year | 1.4–3.1 ms |
| Highs and lows for 40 years, four threads | 0.1–0.3 s |

- **Long saves:** the unknown cost in Risks is small.
- **Memory:** 40 years of highs and lows take 121–146 MiB, over the 100 MiB target. 4A-3 needs each year only once, so it should drop them as it goes.
- The mod builds with no warnings. No game launch, and the older test suite was not run.

Code: [highs, lows and fronts](../../src/Climate/AtmosphereSystems.cs), [rain and temperature](../../src/Climate/AtmosphereWeather.cs), [sky](../../src/Climate/AtmosphereSky.cs).

```bash
python3 -B -m tools.atmosphere.export_4a sites
```

```bash
/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tools/atmosphere/parity_4a/Parity.csproj -c Release -- everyday
```

## 4A-3 results · 28 December 2026

**The C# typhoons match Python on every mark. Carried item 1 is closed.** No rule or number was changed. Nothing is connected to the game yet.

| Twenty Earth years | Largest difference | Limit |
|---|---|---|
| Storms, lengths, meetings and ends | none, 1,354 of 1,354 storms | none |
| Position | 0.0000001° | 0.001° |
| Storm strength | 0.0000002 m/s | 0.01 m/s |
| Typhoon rain by the hour, 33 places | 0.0000003 mm | 0.01 mm |
| Wind by the hour, 33 places | 0.000001 m/s | 0.01 m/s |
| Ordinary and typhoon rain together, 24 cities | 0.0000001 mm | 0.01 mm |

- **Same answer every time:** one year at a time, all at once, an earlier year asked late, two threads and a fresh start give identical storms.
- **Checkpoints:** the game code has none. A load works out all storms again from the start, so the mark was checked as a run continued year by year against one straight through. They are identical.
- **Generated worlds:** three worlds give usable storms, 44 to 78 a year, with winds up to 100 m/s. These are not tuned (6C).

### What the first comparisons found

1. **Two porting mistakes, both fixed.** The turning and gathering of the wind used the wrong unit. Sea that is colder in summer than in winter, as off Somalia, must be left out when judging how open the sea is. Earth has 20,801 such tiles and the three generated worlds have none.
2. **One mistake in the reference export, fixed.** It left out storms that bring wind without rain, so 18 places showed a false miss in wind. The game code was right and was not changed for this.

### Speed, outside the game

| | Time |
|---|---|
| Storm sea, wind and birthplaces | 0.02 s |
| Everything for 20 years of storms | 0.57 s |
| Everything for 40 years of storms | 1.0 s |
| Typhoon share of rain at one place, once | 8 ms |
| One place for one year | 0.1 ms |

- **Old trails:** a storm whose whole trail is too far away is skipped at once. The result is identical.
- **Memory:** 40 years of storms keep 33–60 MiB in two runs. Each year of highs and lows is dropped after use. The total with a colony's own weather is not measured yet (4A-5).
- **Frame limit:** a colony's typhoon share takes longer than 5 ms, so it belongs on the loading screen or in the background, never in one frame.
- The mod builds with no warnings. No game launch, and the older test suite was not run.
- **Not included:** forecasts, alerts, eyes and floods, which belong to Phase 5.

Code: [births, paths and strength](../../src/Climate/AtmosphereStorms.cs), [sea and birthplaces](../../src/Climate/AtmosphereStormSea.cs), [width, rain and the rain split](../../src/Climate/AtmosphereStormWinds.cs).

```bash
python3 -B -m tools.atmosphere.export_4a storms
```

```bash
/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tools/atmosphere/parity_4a/Parity.csproj -c Release -- storms
```

## 4A-4 rules and marks · registered 28 December 2026

Three corrections, each with its own switch. With all of them off, the weather still repeats the accepted offline rules exactly.

1. **Snow near freezing.** Snow falls at 1 °C or below everywhere. Before, very dry air allowed it up to 5 °C.
2. **Shower timing.** The day's heat makes showers up to two hours earlier or later, evenly spread, with one draw a day that neighbours share. Only the heat that makes showers shifts. The daily temperature curve does not.
3. **Cloud before showers.** In the three dry hours before a daytime shower, heaped cloud grows to 62%, 80% and 95% of what would rain. Only cloud changes. A daytime shower is one with at least half of its lift from the day's heat.

**Measured before registering**, with everything off, over three years at 52 places:

| | Uncorrected |
|---|---|
| Snow hours above 1 °C | 207 of 4,635 |
| Daytime showers starting from 10:00 to 14:00 | 73% of 1,088 |
| Next day's shower starting within an hour of the last | 58% of 182 |
| Daytime showers with two or more hours of growing cloud first | 56% |

No correction had been run when these marks were written.

**Marks.** Scored once. On a miss, stop for the owner. No retuning.

- **All:** rain in every year unchanged, hourly limit kept. The city rain marks from 3D-2 hold with each correction and with all three: wettest day (Yakutsk excepted by the owner), warm-season rain in Mumbai and Darwin, and fewer wet days in the desert cities than in Singapore.
- **Off:** the full comparison with Python from 4A-2 gives the same result as before.
- **Snow:** none above 1 °C. Rain amounts, temperature and wind are identical to the exact version, and the only change is snow becoming rain.
- **Timing:** at most 60% of daytime showers start from 10:00 to 14:00, and at most 45% start within an hour of the day before. Wind and pressure are identical, and no 15-day average temperature moves by 0.1 °C.
- **Cloud:** at least 80% of daytime showers have two or more hours of growing cloud first. Rain, temperature and wind are identical.
- **All three together:** the snow, timing and cloud marks again. Each uncertain sign (dark bank, towers, veil, streaks, change of wind, puffs) is followed by rain or snow within 12 hours in 10–90% of cases at coasts, interiors and slopes, so no sign is a certain promise.

## 4A-4 results · 28 December 2026

**Every mark passed except one about shower timing. The owner accepted it on 28 December 2026.** Scored once at `9bc360d`. Nothing was retuned. The corrections are on by default in the new code, and nothing is connected to the game yet.

| All three corrections, 52 places, three years | Before | After | Mark |
|---|---|---|---|
| Snow hours above 1 °C | 207 | 0 | 0 |
| Daytime showers starting from 10:00 to 14:00 | 72.6% | **63.7%** | at most 60%, **missed** |
| Next day's shower starting within an hour of the last | 57.7% | 41.8% | at most 45% |
| Daytime showers with two or more hours of growing cloud first | 56.0% | 93.6% | at least 80% |

- **The miss.** Starts now spread from 07:00 to 19:00 instead of 09:00 to 18:00, and no hour holds more than 18% (21% before). A shift of two hours either way cannot empty a four-hour window around the usual time much further. The 60% was my estimate before any run. A wider shift would reach it, but the promise at Gate T was one to two hours.
- **Rain.** Every year's rain is unchanged. All city rain marks hold with each correction and with all three. Yakutsk stays the owner's exception.
- **Signs.** Towers now bring rain within 12 hours in 89.7% of cases (75% before), just inside the limit of 90%. Players can nearly rely on them. The other uncertain signs range from 22% to 60%.
- **Temperature.** The 15-day averages do not move, but they are levelled by the way the rules work, so that mark could hardly fail. Hour by hour, temperature changes a little where a shower moved.
- **With everything off,** all 1,600 comparisons with Python give the same lines as in 4A-2, including the 70 misses the owner accepted.
- A place takes about 5 ms or less for one year, as before. The mod builds with no warnings. No game launch, and the older test suite was not run.

```bash
/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tools/atmosphere/parity_4a/Parity.csproj -c Release -- corrections
```

## 4A-5 registration · 28 December 2026

Written before the windowed run. One scenario, [atmosphere-live.feature](../../Mod/Pickle/Features/atmosphere-live.feature), on `11-dev-earth30`.

**Design.** The world is copied and worked out on the loading screen after a game is started or loaded, or when the box is ticked during play. Every value is rounded the way a save rounds it, so a loaded game keeps its weather. Each colony holds whole years by the hour. The next year is made in the background from day 45. A colony founded later shows 1.1 weather until its first year is ready. Nothing is saved.

**Typhoons on the map.** Hours with at least 0.5 mm of rain that include typhoon rain show as rain, under thick dark cloud. Lighter outer rain counts towards the year but does not turn the sky to rain. The hour's wind is the stronger of the ordinary and the typhoon wind.

**Reference hours.** The console works them out from the exported world file, which holds temperatures to two decimals. The game has the full values. Six runs with that rounding varied changed no rain or snow hour at any of ten places, and moved temperature by at most 0.001 °C, rain by 0.006 mm and wind by 0.005 m/s.

| Mark | Limit |
|---|---|
| Beijing twin (tile 314338) and a stormy coast (tile 72375), all 1,440 hours of year 0 | Same rain or snow in every hour. Rain within 0.02 mm, temperature 0.01 °C, wind 0.02 m/s, shade 0.01 |
| The two colonies differ | In more than 100 hours |
| The map itself, in a wet hour at the twin and the typhoon's worst hour at the coast | Same weather, and temperature within 0.1 °C |
| Rain ban | Holds rain back and lets it return |
| Save and reload | Every hour of the current year identical at both colonies |
| Clearing the box | No hook left, 1.1 storms and day and night back |
| Loading | Adds less than 15 s (aim 5 s) |
| Each tick | At most 3 µs more for each colony, by the median |
| Longest tick | At most 5 ms more, over New Year and while a year is being made |
| Memory kept | Under 100 MiB |
| Errors | None logged |

```bash
/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tools/atmosphere/parity_4a/Parity.csproj -c Release -- colony reference beijing_twin-primary coast-primary
```

## 4A-5 progress · 28 December 2026

**Built, but the windowed scenario has not finished.** Three launches stopped partway. The code runs in the game behind the checkbox, off by default. Waiting for the owner before a fourth launch.

| Launch | Reached | Result |
|---|---|---|
| 1 | Ticking the box | 136.0 MiB kept, over 100. Loading work 1.9 s |
| 2, after dropping world tiles, old storm trails and used highs and lows | Same step | 102.2 MiB, still over |
| 3, after letting go of the copied world | Second colony | 98.4 MiB, passes. Twin matches. **Coast missed** |

| Compared with the console, year 0 | Same rain or snow | Rain | Temperature | Wind | Shade |
|---|---|---|---|---|---|
| Limit | 1,440 | 0.02 mm | 0.01 °C | 0.02 m/s | 0.01 |
| Beijing twin | 1,440 | 0.0151 | 0.0059 | 0.0037 | 0.0016 |
| Stormy coast | 1,440 | **0.0608** | **0.0415** | **0.0240** | 0.0037 |

- **The memory fixes change no weather.** All 184 storm comparisons still pass and the reference hours are identical. In the console the same planet keeps 30 to 44 MiB, so more than half of the 98.4 is not explained by the weather itself.
- **The coast's gap is not explained.** The registration varied only the world's temperatures. It left out the rounding of the colony's own values. Varying those too reaches 0.017 to 0.020 °C and 0.08 to 0.09 mm: enough for the rain, not for the temperature.
- **White screenshots.** The automatic screenshot at each stop is plain white. Earlier trial screenshots show the map. Cause unknown. It may be the moment it was taken or the new sky hook.
- **Not tested yet:** the map in rain and in a typhoon, the rain ban, New Year, tick times, save and reload, clearing the box, errors.

**Prepared for the next launch.** The limits are unchanged, and a missed number no longer stops the run. The game saves the exact values it copied, and the console must repeat every hour identically from them, which separates rounding from a mistake in the reader. A screenshot before and after ticking the box shows whether the new sky causes the white picture.

```bash
/opt/homebrew/opt/dotnet@10/bin/dotnet .local/atmosphere/4a/bin/Parity.dll game .local/atmosphere/4a/profile/LiveWeather
```

## 4A-5 results · 28 December 2026

**The scenario ran to the end on the fourth launch, approved by the owner. Everything works, but three numbers missed their limits.** Nothing was retuned. Waiting for the owner.

| Mark | Result |
|---|---|
| Rain or snow in all 1,440 hours, both colonies | Same |
| Twin's amounts | Pass |
| Coast's amounts | **Missed**, as before: 0.0608 mm, 0.0415 °C, 0.0240 m/s. Explained below |
| Colonies differ | Pass. The second had its weather 53 ms after its first tick |
| Map in rain, and in the typhoon's worst hour | Pass: rain, 22.6 °C at the twin. Rain, 17.0 °C, 24.7 m/s at the coast |
| Rain ban, New Year, save and reload, clearing the box, no errors | Pass |
| Loading, aim 5 s | 1.8 s when the box is first ticked, 0.9 s on the reload |
| Memory kept | **Missed:** 100.5 MiB, limit 100 (98.4 in launch 3) |
| Median tick, limit 3 µs for each colony | **Missed as measured:** 60.65 µs. Not a fair reading, see below |
| Longest tick | Pass as registered, but the reading is weak, see below |

- **The coast's gap comes from the exported file.** From the exact values the game copied, the console repeats all 1,440 hours identically at both colonies. The game reads and calculates correctly.
- **Memory.** Stopping both colonies frees only 23.5 MiB, so much of the total is not the weather itself. It varies by a few MiB between launches.
- **Tick times cannot be trusted yet.** With the weather on, the median was 0.247 ms against 0.126 ms off, but those were different hours with different weather. In another stretch, on was faster (0.094 ms) than off (0.185 ms). One lookup takes 7 ns in the console, so 60 µs would need about 8,000 lookups in a tick.
- **New Year.** The longest tick was 42 ms. It passes only against the 49 ms measured without the new weather straight after a clock jump. Ordinary ticks without it peaked at 12 ms. New Year without the new weather was not measured, so a pause there is not ruled out.
- **White pictures.** The screenshots before and after ticking the box both show a normal map, so the sky hook does not cause them. Cause not found.
- **In the typhoon picture** the game shows -2 °C while the map's outdoor temperature was 17.0 °C. The clock had just jumped from winter to summer, and that readout probably had not caught up. Not checked.

**Proposed check.** One short windowed run that alternates the weather on and off over the same hours from the same save, New Year included, with the limits unchanged. It confirms or clears both tick readings.

## 4A-5 timing registration · 28 December 2026

**The owner accepted the memory result (100.5 MiB) and approved one more launch.** Written before the run: [atmosphere-timing.feature](../../Mod/Pickle/Features/atmosphere-timing.feature), same two colonies.

| Mark | How | Limit |
|---|---|---|
| Each tick | Only the hooks go on and off, 24 pairs of 200 ticks, order reversed each time. Same hours, weather and colonists. Median of the paired differences | 3 µs for each colony, as before |
| Longest tick | The same save loaded on, off, off, on, with 9,000 ticks across New Year each time. The next year is also made in the background then. The smaller of the two longest ticks on each side, since a real pause repeats and a chance one does not | 5 ms more than without, as before |
| Ground temperature | Open ground at the coast against the map's outdoor temperature, after 9,000 ticks without a jump | Within 1 °C |

The medians from the four loads are recorded but have no limit, because 1.1 picks different weather for those hours. The hours and memory were scored in the first scenario and are not scored again.

## 4A-5 timing results · 28 December 2026

**All three marks passed on the one approved launch. With the memory accepted by the owner, 4A-5 and the whole of 4A are done.**

| Mark | Result | Limit |
|---|---|---|
| Each tick, hooks only | **0.05 µs** more for each colony. Most turns fell between -2.6 and 3.8 | 3 µs |
| Longest tick across New Year, same save | 30.30 ms on, 28.88 ms off | 5 ms more |
| Ground temperature | 15.1 °C, the same as outdoors, both times | Within 1 °C |

- **The earlier 60 µs came from comparing different hours.** The median over 9,000 ticks was 0.081 ms on and 0.079 ms off.
- **New Year is slow in the game itself.** The long tick falls one tick before New Year in the three loads where nothing longer happened, with or without the new weather.
- **The -2 °C reading does not come back** once the game runs without a clock jump.
- **To watch: one tick of 674 ms.** It came early in the first load with the weather on, close to when the next year is made in the background. The second load with it on did not repeat it, so the registered rule leaves it out. It was also the first load of that session, and nothing was logged. The cause is unknown. Look for it in the long play sessions of 4E and in the performance work of Phase 6.
- Memory kept was 96.7 MiB this time.

## 4A review fixes · 28 December 2026

Four scoped runtime robustness fixes from the pre-4B review of 4A:

1. **Replaced the same day, see the [closing run](#4a-closing-run--registered-28-december-2026).** **Incomplete map tiles stay on 1.1 instead of stopping the whole world.** `LiveAtmosphere.Start()` and `LiveAtmosphere.Prepare()` now track tiles rejected by `PlanetsmithWorldTiles.TryPlace` in a per-world `skipped` set, log one warning per tile, and leave only that tile on 1.1 weather.
2. **Clean up immediately when leaving a world or returning to the main menu.** `LiveAtmosphere.Controls()` now checks `!Active` before scanning `colonies`, and `GameReadyPatch` also prefixes `GenScene.GoToMainMenu()` (verified parameterless in RimWorld 1.7 `Assembly-CSharp.dll`) with `LiveAtmosphere.Stop()` in its own `try/catch`.
3. **Avoid New Year worker stampedes and premature cache clears.** `LiveAtmosphere.Start()` now also builds `year + 1` on the loading screen when `day >= PrepareDay`, and `Colony.MakeLater()` reference-counts active background workers per world so `atmosphere.Rest()` runs only when the last concurrent worker finishes.
4. **Edge-case guards.** `PlanetsmithWorldTiles.TryCopy()` now checks `PlanetsmithClimateCache.StormTrack` for non-null 360-entry arrays before calling `SavedTrack`. `AtmosphereStormSite.Expected()` clamps `Cos(lat)` to at least `0.15` and `lat ± 2°` to `[-90, 90]`.

**Verified (no RimWorld launch re-run):**
- `LocalWeather.csproj`, `LocalWeather.Steps.csproj`, and `tools/atmosphere/parity_4a/Parity.csproj` built in `Release` with 0 warnings and 0 errors.
- `tests/Climate.Tests`: `13820 passed, 0 failed`.
- `Parity -- game .local/atmosphere/4a/profile/LiveWeather`: `1440 / 1440` exact match on `314338` and `72375`.
- `Parity -- storms`: `all matched` (`1,354` storms, `33` places, `3` generated worlds).

## 4A closing run · registered 28 December 2026

**Correction to review fix 1.** An incomplete colony tile now keeps the whole world on 1.1, as rule 7 says. Skipping only that tile left it without 1.1 storms, typhoons, tornadoes and storm floods, because that switch covers the whole world. The per-tile `skipped` set is gone.

**One windowed launch, approved by the owner.** It runs [atmosphere-live.feature](../../Mod/Pickle/Features/atmosphere-live.feature) and [atmosphere-timing.feature](../../Mod/Pickle/Features/atmosphere-timing.feature), because the review fixes had never run in the game. Every earlier limit stays the same. New checks:

- A game loaded just before New Year already has the next year.
- A colony without a complete climate stops the new weather for the whole world and brings 1.1 storms back, both at the start and when the colony is new.
- Quitting to the main menu stops the new weather at once.

**Expected misses.** The first scenario ends as failed when any number is over its limit. These are known and are not scored again: the coast against the exported file (0.0608 mm, 0.0415 °C, 0.0240 m/s), memory near 100 MiB, and its tick comparison between different hours. The second scenario scores tick cost. Any other miss counts.

### Closing run results · 28 December 2026

**Every new check passed, and the only misses are the known ones listed above.** Run at `eddc9fc`, one launch. The first scenario ends as failed for those known numbers alone. The second passed.

| Check | Result |
|---|---|
| Loaded just before New Year | The next year was ready |
| Colony without a complete climate, at the start and newly founded | Whole world on 1.1, storms back, one line in the log each time |
| Quitting to the main menu | Stopped at once |
| Rain, typhoon, rain ban, New Year, save and reload, clearing the box | Pass |
| Cost of the hooks, limit 3 µs for each colony | No measurable cost (-0.00) |
| Longest tick across New Year, limit 5 ms more | 31.82 ms on, 29.76 off |
| Memory kept, limit 100 MiB | 97.4 MiB |
| Known misses | Coast against the exported file, unchanged. 10.25 µs in the tick comparison between different hours |

- The console repeats all 1,440 hours at both colonies from this run's own values.
- The 674 ms tick did not come back. The longest was 45 ms, in the first load with the weather on.
- The incomplete climate was made by blanking one value for a moment. The newly founded case also emptied the list of known colonies instead of founding a third one.
- **Side effect of rule 7.** Any surface map with an incomplete climate, a temporary one included, puts the whole world on 1.1 until the next load or until the mod settings are closed again. The box stays ticked.
- **Not tested:** the guard for a missing storm track, and typhoon rain close to a pole (the guard starts at about 81°, and no compared place lies beyond 65°).
- **Harmless and left alone:** a background worker can clear shared data just after another starts. It is worked out again to the same values.
