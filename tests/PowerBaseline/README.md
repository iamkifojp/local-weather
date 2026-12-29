# Coastal power observer · 4F-1

This Pickle fixture runs on disposable worlds only. It builds and maintains an unattended generator station and advances a full year. It has no dependency on either Planetsmith or Local Weather. Keep it outside the Workshop package. Full map simulations require owner approval.

## Profiles used on 29 December 2026

The three folders live under `.local/atmosphere/4f/`. Each has an isolated Config with fullscreen off, runInBackground on, 1024 × 768 and master volume zero. The only active DLC is Odyssey for Grasslands. Load Harmony, Core, Odyssey, then Planetsmith if used, RimLogging, Pickle, Local Weather if used, and the observer last. The other DLCs are listed in knownExpansions.

| Profile | Gameplay |
|---|---|
| vanilla | Core and Odyssey |
| v11 | Same plus Planetsmith 2.3.1 and Workshop Local Weather 1.1.0 |
| v12 | Same plus Planetsmith 2.3.1 and checkout Local Weather with newWeather enabled |

The two modded profiles use Balanced, regionalWind off, stormWind and stormDimming on. The observer verifies LiveAtmosphere.Active for the v12 folder. Confirm the loaded package paths in the log before interpreting results. The test-only observer translation lets RimWorld recognize a content pack containing only Pickle files.

## Commands

From the repository root, build with `/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/PowerBaseline -c Release`. Temporarily link `tests/PowerBaseline/Observer` as `PowerBaseline4F` in RimWorld.app/Mods. The Workshop copy supplies 1.1. For 1.2 only, link the checkout's `Mod` as `LocalWeather` and set `newWeather` in that profile's `Mod_LocalWeather_LocalWeatherMod.xml`. Keep existing player profiles untouched.

For an approved run, set `profile` to the relevant folder name and `game` to the RimWorld binary from [development setup](../../docs/DEVELOPMENT.md). Archive any previous trace before launch.

```sh
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$game" \
  --profile ".local/atmosphere/4f/$profile" --reports ".local/atmosphere/4f/reports/$profile" \
  --filter power-year.feature --seed 42 --minutes 100 --scenario-seconds 5900
```

Check the report verdict and stdout, including the selected tile, equipment replacements and any fallbacks. Remove the temporary links after use. When all three runs have passed, `python3 tests/PowerBaseline/report.py` reads the three power.csv files and writes results.json, energy.csv and quadrums.csv to the same parent folder. The local-time offsets in this report correspond to the recorded sites.

## Interpretation

Every 250 ticks the observer reads actual generator outputs, weather, temperature, charge and faults. It maintains clear wind corridors, repairs breakdowns and replaces lost equipment. Solar output follows the game's own sky calculation refreshed every 50 ticks during fast stepping. The native wind noise uses seed 101 in place of an unstable map hash. World generation uses seed local-weather-11-dev, 100% coverage and normal settings. Generator output is sampled after 251 warm-up ticks.

A granite enclosure supports the roof over both battery cells before the battery is spawned. Hidden conduits prevent the ordinary conduit incident. The observer checks the roof on each manual step and at frame returns, and rejects any unexpected drop of at least 0.1 Wd between readings. A confirmed mechanical breakdown discharges the battery by design and is recorded before repair. An unexplained discharge or a battery missing from the map fails the run. The initial traces with ordinary conduits are archived separately in `.local/atmosphere/4f/initial/` and excluded from the comparison.

The battery is connected in the game. The load and storage comparison is offline so demand follows the same rule in all profiles. Start at 300 of 600 Wd, lose 5 W to self-discharge, charge at 50% efficiency, serve 1,000 W before adding 200 W above 30 °C. Any partial deficit counts toward shortage time. The idealized comparison uses measured map wind and glow, bypassing faults and turbine caching. Quadrum totals group by local calendar. Daily totals use consecutive 24-hour windows from the start. Energy in kWh uses in-game hours.

## Direction estimate from saved data

For the recorded 1.2 site only, the replay reads the latest 1.2 autosave, grid coordinates from the 4B export and land classes from the matching 11-dev world. It reconstructs two calendar years with the existing climate source to cover the summer-to-summer trace. The native map wind samples reflect the preceding tick. The estimate uses the sampled wind direction and measured unobstructed generator watts. For a pair it assumes equal winds, no mutual obstruction and the same availability. No second turbine was simulated.

```sh
d=.local/atmosphere/4f
python3 tools/atmosphere/power_4f/extract.py
/opt/homebrew/opt/dotnet@10/bin/dotnet run -c Release --project tools/atmosphere/power_4f -- "$d/climate.bin" "$d/v12/power.csv" "$d/wind.csv"
python3 tools/atmosphere/power_4f/placement.py
```
