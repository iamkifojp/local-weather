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

1. C# version and speed of the new typhoon rules: 4A-3.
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
