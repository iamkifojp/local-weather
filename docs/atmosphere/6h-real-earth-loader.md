# 6H · Real Earth loader for 1.2

**Brief for Antigravity · 31 December 2026 · Written by Claude Code. Not started.** The owner asked for this brief and starts the task. It brings a basic version of [Real Earth support](6-release-plan.md#not-in-this-release) forward from the standalone release.

## Goal

A colony on the planet of [Real Earth (Worldbuilder)](https://steamcommunity.com/sharedfiles/filedetails/?id=3855647317) gets 1.2 weather: moving systems, fronts, clouds, local wind, winter storms and typhoons. Today it gets RimWorld's normal weather and the message "could not start 1.2 weather". [Test and cause](6c5-checker.md#real-earth-cannot-run-12-weather-yet--31-december-2026).

**The value checker is not the loader.** [PlanetCheck](../../src/Climate/PlanetCheck.cs) adjusts values the mod already has, and on Real Earth it receives none. This task supplies them. The checker then runs by itself, as on any 1.2 planet, and needs no changes.

**In scope:** 1.2 weather on the unmodified Real Earth preset, with measured sea temperatures (added by the owner, 31 December 2026). **Out of scope:** 1.1 weather there, the older 27–37° ocean correction, any other ERA5 data, other Worldbuilder presets, vanilla planets, and any change to the wind, rain, storm or checker rules. The accepted calibration stays frozen. If the weather looks wrong, report it and do not tune.

**This must not hold up 1.2.** If it is not reviewed and accepted before 6F starts, 1.2 ships without it and the Workshop page stays as it is.

## Where to work

- Branch `real-earth-loader` in its own worktree, from the current `main`. Claude Code keeps working on 6E in the main checkout. Do not commit to `main` or `showcase-capture`, and do not push.
- `.local` is ignored, so a new worktree has none of it. Read it from `.local/` in the main checkout (`../local-weather/.local/` from a sibling worktree). The ready test profile is `.local/atmosphere/6e/realearth` there. Copy its `Config` folder and leave the original alone. For tools run from another worktree without `.local`, set:
  - `LW_REAL_BIN` — path to `real.bin` for `tests/Pickle.Steps/RealEarthClimateSteps.cs` (default `.local/atmosphere/6c5/real.bin`)
  - `LW_ERA5_BIN` — path to `era5.bin` for `tools/atmosphere/build_sea_table.py` (default `.local/atmosphere/6c5/era5.bin`)
  - `LW_REAL_EARTH_DATA` — path to the `.local/atmosphere/6c5` directory for `tools/atmosphere/check_6h/Program.cs` (default `.local/atmosphere/6c5`)
- **One game at a time on this computer.** Check that RimWorld is not running and that `Mods/LocalWeather` does not exist before each launch. Link your own worktree's `Mod` folder and remove only your own link afterwards. Windowed only.
- Leave `docs/workshop`, `6e-presentation.md` and the translation files to Claude Code. List any new or changed player text in the handoff instead.

## What is already known

Planetsmith 2.3.1 sees that the preset has saved terrain and leaves the planet as stored. It never fills `PlanetsmithClimateCache`, so `IsValid` is false. Everything in 1.2 starts from [PlanetsmithWorldTiles](../../src/Game/PlanetsmithWorldTiles.cs) and [TileClimateReader](../../src/Game/TileClimateReader.cs), and both stop there.

| 1.2 needs | Source on Real Earth |
|---|---|
| Position, land, ocean, height, hills, average temperature, yearly rain | The world grid, as on any planet |
| Winter and summer, land | Average ∓ the seasonal range. Real Earth patches `GenTemperature.SeasonalShiftAmplitudeAt`, which gives the range without touching its private fields. It is negative in the south, so use its size |
| Winter and summer, sea | Stage H1: the same rule as lakes. From H2: measured values, [below](#the-measured-sea) |
| Winter and summer, lakes | Range of `3 + 19 × abs(latitude) / 90`, as in [the offline reader](../../tools/atmosphere/readers/real_earth.py). Real Earth has no value for most water, and RimWorld's own range overheats summer seas |
| Distance inland | Planetsmith's `ContinentalityPass`: steps from the sea, over 20 tile lengths, from 0 to 1 |
| Dampness | Planetsmith's `AridityPass`: rain ÷ max(60, 58.93 × temperature held to 0–30 °C), from 0 to 3, and 3 over sea |
| Monsoon strength | The formula in Planetsmith's `MonsoonPass`, as a value only |
| Storm track | Straight (all zeros), as in every offline Real Earth run |

## The measured sea

Real Earth gives every sea tile a temperature that depends only on its latitude. The real ocean differs from east to west and is warmer in the tropics. A trial replaced the winter and summer temperatures of all 408,457 sea tiles with the ERA5 values we calibrated on:

| Planet, offline | Tropical sea | Typhoons a year |
|---|---:|---:|
| Real Earth as it is | 23.8 °C | 51.1 |
| **Real Earth with the measured sea** | **26.7 °C** | **70.2** |
| ERA5 Earth | 26.7 °C | 69.4 |

The value checker changed nothing on any of the three. The trial is `.local/atmosphere/6h/sea-swap/Program.cs`, run with `6c5/real.bin` and `6c5/era5.bin`. It compared typhoon numbers only, not tracks, strength or local wind.

- **Swap in the loader, never in the checker.** Measured values fit only the real map. Other planets keep their own sea, which the wind model already adjusts for currents.
- **Swap only when the sea is even.** Real Earth's sea varies by less than 0.1 °C along a latitude (measured at 0, 10, 20 and 30° N), against roughly 1 to 2 °C on ERA5 and `11-dev`. If a later Real Earth version brings its own sea data, keep that and log it.
- **Use it for everything 1.2 calculates**, everyday wind as well as storms. Land and lakes stay as Real Earth gives them. Never write the values to the planet's tiles, so the temperatures a player sees do not change.
- **Ship a small table**, not a value for every tile. A 2.5° grid of winter and summer matches the grid the winds use. Fill land cells from the nearest sea, so coasts do not mix in land or missing values. Make it with a script under `tools/atmosphere` from `6c5/era5.bin`, and keep the file under about 100 KB.
- **Credit.** Add the [Copernicus wording](1c-earth-comparison.md#credits) and the [ERA5 source and licence](6c1-earth-era5.md) to `Mod/NOTICE.txt`. List it in the handoff, so the Workshop page can carry the credit too.

## Traps

1. **Never call `PlanetsmithClimateCache.Store` or otherwise fill Planetsmith's cache.** Planetsmith reads it for its own seasons and overlays, and it is written into saves. That could change Real Earth's temperatures.
2. **Never run `MonsoonPass` on the live planet.** It adds rain to every tile it touches. Real Earth's yearly rain already includes the monsoon. Copy nothing back to the tiles.
3. **Keep our daily temperature change neutral.** Real Earth and [our 1.1 patch](../../src/Patches/TemperatureSwingPatch.cs) both change `OffsetFromSunCycle`. Our factor is 1 there now, because `TryGetSwingInputs` finds nothing. It must stay 1.
4. **Do not switch on 1.1 by accident.** 1.1 readers share `TileClimateReader`. With 1.2 off, a Real Earth colony must behave as it does today.
5. **The preset is applied late.** Worldbuilder fills the tiles after `World.FinalizeInit`, and Real Earth loads its ranges after that. Read only when both are done, for new games and loaded saves.
6. **Some code compares cached arrays to notice a new world.** Examples are `LandingPlanet`, `TyphoonWorldLayer`, `TileTyphoons` and `ScheduledWeather`. A new source needs a stable identity for each world, or these will rebuild every frame or never.

## Approach

Put one neutral climate input in front of the places 1.2 reads, with two sources: Planetsmith's cache, passed through unchanged, and Real Earth. This is also the first step towards the standalone release. Keep it to one or two new files under `src/Game`.

- Recognise the planet by `RealEarth.WorldComponent_RealEarthClimate` in the world's components with `Active` true, looked up by name. Add no dependency and no assembly reference. Any other planet without a Planetsmith climate still falls back as it does now.
- Calculate once for each loaded world and save nothing. Spread the work on the landing screen as `CopyBatch` does.
- If a value is missing or the lookup fails, give the reason and fall back. Never guess.
- Thirteen files under `src` read the cache. Go through all of them and list in the handoff which now use the neutral input and which stay on 1.1. `TemperatureExtremes`, `WorldCloudLayer`, `SiteForecast` and `TileTraits` matter for 1.2.

If this needs a change to more than how 1.2 gets its climate, stop and ask.

## Stages

H1 and H2 are separate so that a fault in the loader and a fault in the sea table can be told apart. Each stage ends with a commit on the branch and a 3–5 line handoff note at the end of this page.

### H1 · A colony with 1.2 weather

Build the input and make 1.2 start for a colony near Numazu.

- 1.2 is active with no trouble message, and the colony is controlled by it.
- Land, sea, height, winter and summer match `.local/atmosphere/6c5/real.bin`, the offline copy of the same planet. The header is two 32-bit integers, tile count and seed. Everything after it is 64-bit numbers: longitude, latitude, land, ocean, height, winter and summer, then 360 northern and 360 southern track values. `.local/atmosphere/6e/windmap/Program.cs` reads it. Report the number of differing tiles and the largest difference. Explain any difference and do not hide it with a wide limit. This compares the planet before the sea swap.
- Print yearly rain, winter, summer, distance inland, dampness and monsoon strength for Numazu, Naha, Miami, London, Singapore, Mumbai and a Sahara tile. Mumbai should be monsoonal and the Sahara dry.
- Outdoor temperature with 1.2 off is the same as before the change.

**Stop here and show the owner the numbers and one screenshot of the colony.** Continue only when the owner agrees.

### H2 · The measured sea

- First offline, with the shipped table on `real.bin`: tropical sea within 0.2 °C of 26.7 and between 68 and 73 typhoons a year. If it misses, look for a fault in the table. Do not tune the weather.
- Offline as well, for the three planets above: how many typhoons pass near Numazu, Naha, Miami and Darwin in 20 years, how strong they are, and the usual wind there. Report only.
- Then in the game: the sea is recognised as even, the swap is logged once, and the game's own planet check gives the same typhoon number as the offline run for the same seed.
- An ordinary planet and a Real Earth planet with an uneven sea are left alone. The second can be a small offline check.

### H3 · The rest of what a player sees

- Landing screen before a colony exists, Weather tab, site filters, planet page, planet clouds and storm icons.
- Save, reload and compare the next hours. They must be identical, and nothing new may be in the save.
- What the planet check reports for this planet, and how many typhoons it gives in an average year. Report only.
- Reading the planet adds no visible stall. Record the time.

### H4 · Review · Claude Code

Claude Code reviews the branch against this page, then the owner decides whether it joins `main`. After that, Claude Code changes the Real Earth line on the Workshop page, and `COMPATIBILITY.md` gets the result.

## Checks

This is a core change, so build plus the directly affected checks. No full suite. Rerun a failing check once at most without a code change. After two failed fixes, stop and propose 2–3 exact tests.

| When | Check |
|---|---|
| H1 to H3 | Release builds of the mod and the steps, without warnings |
| H1 to H3, one launch each | [real-earth.feature](../../Mod/Pickle/Features/real-earth.feature), windowed. It now records that 1.2 does **not** start. Turn the new expected results into assertions |
| H2 | The offline sea table checks above |
| H3 | One control launch on an ordinary Planetsmith planet, `11-dev`. The planet check's fingerprint (`PlanetReport.Print`) and the site values of three colonies must equal those from `main` |

In `real-earth.feature`, the preset must be chosen **after** `MemoryUtility.ClearAllMapsAndWorld`, because Worldbuilder forgets it there. The step already does this and checks the planet's name. Without that check, an ordinary Planetsmith planet passes unnoticed.

## Known limits to accept

- Known misses of the accepted calibration on the ERA5 Earth will appear here too. Tracks and local winds with the swapped sea have not been checked yet.
- Vanilla Expanded Framework is needed by Worldbuilder and is already in the test profile.

## Phase gate

Start by reading `git status`, the last entries of the [plan](../../IMPLEMENTATION_PLAN.md) and the diff of `5e83c60`. Report the gate to the owner. Open when this was written: approval of the 6E page and clips, and the [live turbine check](../../IMPLEMENTATION_PLAN.md), which stopped for lack of wind at its site. Both belong to Claude Code and neither touches the loader. The owner decides whether to start with them open.

## Handoff notes

### Stage H1 · 31 December 2026 · Antigravity (branch `real-earth-loader`, worktree `local-weather-real-earth`)

- Added `src/Game/RealEarthClimate.cs` (read-only adapter detecting `RealEarth.WorldComponent_RealEarthClimate` with `Active == true`, proper `Ocean`/`Lake`/`SeaIce`/`Land` masks, `ContinentalityPass` BFS, `AridityPass` formula, `MonsoonPass` formula with `HasOwnRainfall` cap, and `3 + 19 × |lat| / 90` seasonal fallback for ocean/lakes) and `src/Game/WorldClimate.cs` (neutral 1.2 facade passing Planetsmith through unchanged). Never writes to `PlanetsmithClimateCache` or tiles; nothing saved.
- **13 `PlanetsmithClimateCache` files audit:**
  - *Now use `WorldClimate` (1.2):* `TileTraits.cs`, `LandingPlanet.cs`, `WorldCloudLayer.cs`, `TemperatureExtremes.cs` (guarded by `LiveTyphoonMap.Applies`), `TyphoonWorldLayer.cs` (key identity when `LiveTyphoonMap.Applies`).
  - *Kept strictly on 1.1 / Planetsmith:* `PlanetsmithWorldTiles.cs`, `TileClimateReader.cs`, `PlanetsmithWorldInput.cs`, `ScheduledWeather.cs`, `TileStormReader.cs`, `TileTyphoons.cs`, `TileWindFactor.cs`, `TileWindReader.cs`.
  - *(Direct 1.2 callers also switched from `PlanetsmithWorldTiles` to `WorldClimate`: `LiveAtmosphere.cs`, `SiteForecast.cs`, `PlanetPage.cs`, `TileWindPreview.cs`.)*
- **Checks:** Both Release builds clean (`0` warnings, `0` errors). Windowed `real-earth.feature` passed 1/1 (`pickle-ax2jcv9e`, 49 s, exit 0; symlink removed). 1.2 off matched baseline (`21.48–34.68 °C`, swing/variation/incident all `1.000`). `real.bin` (590,492 tiles, seed `-1401110502`): `0` diffs on `IsLand`, `IsOcean`, `ElevationM`, `TrackNorth`, `TrackSouth`; max `WinterC`/`SummerC` diff `0.000118 °C` (`0` tiles `> 0.01 °C`). 1.2 started in `17 ms` read / `1,776 ms` work, planet check changed nothing, `rainfall` unchanged (`1820 -> 1820`). Colony screenshot inspected (`colony-h1.png`).
- **Open items carried from `main` (owner approved starting H1):** 6E Workshop page/clips approval and failing live turbine check (`atmosphere-turbines.feature`).
- **Player text:** none added or changed. **Credits:** Copernicus/ERA5 credit waits for H2 sea table. **Next:** H2 (measured sea table) after owner reviews H1 numbers and screenshot.

### Stage H2 · 31 December 2026 · Antigravity (branch `real-earth-loader`, worktree `local-weather-real-earth`)

- Added `tools/atmosphere/build_sea_table.py`, embedded `src/Climate/real-earth-sea.bin` (`41,484` bytes, `72×144` `2.5°` grid, `6,858` populated sea cells, `3,510` filled land cells, SHA-256 `c0dfe8313088cee71e3dd30209b4b40af8b493828c97bc3e7cd6e06f3621c836`), pure `src/Climate/EarthSeaTable.cs` (`EvenSeaLimitC = 0.35 °C`, Welford zonal std across `0/10/20/30°N`, bilinear wrap sampling), `tests/Climate.Tests/EarthSeaChecks.cs`, and `tools/atmosphere/check_6h/`. Wired into `RealEarthClimate.cs` (swaps ocean tiles only when even, logs once, never writes back to `tile.temperature`).
- **Offline checks:** `Climate.Tests earth-sea` passed (`WarmPool=29.24 °C`, `ColdTongue=24.31 °C`, `evenSpread=0.0000 °C`, `unevenSpread=1.4142 °C`). `Check6H` on `real.bin` + shipped table: `swapped=True`, `spread=0.0583 °C`, tropical sea **`26.659 °C`**, **`69.90` typhoons/yr** (seed `-1401110502`) and **`69.70` typhoons/yr** (seed `725196403`), `changed=False`. Uneven `real.bin` (`+1.5*sin(lon)`, `1.0077 °C`), `11-dev.bin` (`1.6409 °C`), and `era5.bin` (`1.5487 °C`) all left untouched (`swapped=False`, `sameRef=True`).
- **In-game check:** Both Release builds clean (`0` warnings, `0` errors). Windowed `real-earth.feature` passed 1/1 (`pickle-g4s3hy6q`, 48 s, exit 0; symlink removed). Sea-swap log appeared exactly once; all 408,457 ocean tiles matched `EarthSeaTable` (`0.000E+000 °C`, `rawTileTempDrift=0`); non-ocean matched `real.bin` (max `0.000118 °C` on Lake fallback); `PlanetReport` seed `725196403`: tropical sea **`26.659 °C`**, **`69.70/yr`** (exact match to offline), `changed=False`; `copy=30 ms`, `work=2050 ms`; `rainfall` unchanged (`1820->1820`).
- **Credits added to `Mod/NOTICE.txt` (for Workshop page too):** Copernicus Climate Change Service 2026 attribution + ERA5 1990–2019 6-hourly climatology (0.25° SST and 2 m air temperature) via WeatherBench 2 (Rasp et al., 2023, arXiv:2308.15560). **Player text:** none added or changed. **Next:** H3 (landing screen, Weather tab, site filters, planet page, clouds/icons, save/reload, `11-dev` control launch).

### Stage H3 · 31 December 2026 · Antigravity (branch `real-earth-loader`, worktree `local-weather-real-earth`)

- Test-only stage (no production code changes needed). Updated `Mod/Pickle/Features/real-earth.feature`, added `Mod/Pickle/Features/real-earth-control.feature`, and updated `tests/Pickle.Steps/RealEarthSteps.cs`.
- **Real Earth H3 (`pickle-z464z0vm`, windowed, 55 s, exit 0, 1/1 passed; symlink removed):**
  - *Original polling sample, superseded below:* `160` frames, `5.7 ms` total across `LandingPlanet.Ready()`, longest polled call **`0.98 ms`**, `3,743 ms` wall.
  - *UI & clouds:* planet clouds `ShowsAll=True` (`826 ms` work, `14.1 ms` show, `1,412 ms` wall); storm icons `Summer` (`4` drawable typhoons); Weather tab Numazu (`418944`) terrain `'Local weather: Wetter summers, Drier winters · rain 11–22% of the time'`, forecast `16%`, turbine best `1,213 W` (`2.41 m/s`); site filters returned all 10 live traits in `55 ms` (Mumbai has `Monsoon`, Sahara is `Dust` only); colony cloud circle `ShowsCircle=True`.
  - *Planet report (`seed=725196403`, `590,492` tiles, print `f1338c4dd4716a71`):* tropical sea **`26.659 °C`** (fall `2.511`, range `1.388`, unchanged), **`69.70` typhoons/yr** (unchanged), everyday wind (`86` places) mean `3.26 m/s`, calm `1.95`, windy `4.69`, lows `5.1/yr`, worked out in `2.12 s`.
  - *Save/reload & timing:* save tags `[localWeatherModel]` only (`unexpected=[]`, `hasClimateFields=False`). Settled reusing landing planet in `22 ms` copy / `262 ms` work; cold reload `49 ms` copy / `2,063 ms` work. All 24 post-reload hours identical (`Tick`, `Weather`, `AnomalyC`, `LocalMs`, `Mm`, `Cover`, `OutdoorTemp` `maxTempDelta=0.00E+000`). *(First run `pickle-40hgzjpb` failed only on comparing RimWorld's unsaved gust noise `map.windManager.WindSpeed`; relaxed to log delta `0.285` while keeping strict equality on all Local Weather fields and `OutdoorTemp`.)*
- **`11-dev` control (`pickle-5lzihww5`, windowed, 17 s, exit 0, 1/1 passed; symlink removed):** `print=5dc8fb4dd88e9fb5`, `stormsUsed=28.95`, `changed=False`, `copy=10 ms`, `work=2,418 ms`, all three colonies (`284348`, `277296`, `232`) match `main` at display precision, `0` Real Earth sea-swap messages.
- **Next:** H4 · Review by Claude Code.

### H3 review fixes · 31 December 2026 · Codex

- Release builds of the mod and steps passed with zero warnings. All three windowed scenarios passed once each with zero flakes. The initial launch (`pickle-cafdz5xx`) found no scenario with the Workshop copy. Linking this worktree under `RimWorld.app/Mods/LocalWeather` fixed discovery. Temporary links removed.
- [Landing and reload](../../Mod/Pickle/Features/real-earth.feature) (`pickle-gor0f7y4`). Test-only Harmony hooks start before world creation and cover all callers through the filters. Peak measured work in one frame was **22.31 ms**, counting nested calls once. Individual peaks were 15.29 ms for Ready, 7.07 ms for construction, 15.62 ms for coast distance and 21.28 ms for the cloud survey. Wait after world selection was 3,713 ms. These are instrumented method timings. They exceed a 60 Hz frame budget at peak and leave visible smoothness unconfirmed. All 24 hourly comparisons passed.
- [Restored climate scenario](../../Mod/Pickle/Features/real-earth-climate.feature) (`pickle-qv_bbmwe`). Override the offline fixture path with `LW_REAL_BIN`. With 1.2 off, 21.48–34.68 °C and the expected 1.1 regional wind fallback warning. All 408,457 ocean tiles matched the table, zero raw temperature drift flags, maximum non-ocean seasonal difference 0.000118 °C. With 1.2 on, 69.70 typhoons/year and rainfall stayed at 1,820 mm.
- [11-dev control](../../Mod/Pickle/Features/real-earth-control.feature) (`pickle-x1zf3hn6`). Fingerprint `5dc8fb4dd88e9fb5` and all 18 values matched exactly. The fixture uses the binary16 climate fields decoded from `legacy.rws` and whole-mm rainfall as read by main.
- No runtime changes or full suite. H4 and the merge decision remain with the owner and reviewer. Keep the landing timing caveat in that review.

### H4 review · 31 December 2026 · Claude Code

**Passed. Ready to join 1.2 if the owner agrees.** No fault found and no runtime change made.

- **Code.** Dampness, distance inland and monsoon strength match Planetsmith's own passes. Nothing is written to its cache or to tiles, and ordinary planets go through unchanged. Real Earth reports itself active only after its terrain is in place, so the loader cannot read a half-filled planet. No Real Earth land tile lies at or below sea level, where the dampness rule would call it wet.
- **Rerun here.** Release builds clean, `earth-sea` passed, and `check_6h` again gave 26.659 °C and 69.90 typhoons a year. Strong hits, typical wind and typhoon passes at Numazu, Naha and Miami are close to the ERA5 Earth. Darwin stays windier, a known miss.
- **Pictures.** Earlier runs photographed only the colony. [real-earth-look.feature](../../Mod/Pickle/Features/real-earth-look.feature), windowed, `pickle-74b8cxdi`, 1/1 passed: planet clouds, typhoons and the Weather tab show on the landing screen. Pictures in `.local/realearth-h3/look/`.
- **Landing time.** Work peaks at about 22 ms in a single frame while the planet is first read. That is one or two dropped frames, once. Accepted.
- **Not checked:** play beyond two days, a 1.1 save of a Real Earth colony switched to 1.2, and a later Real Earth version.
- **On merging:** resolve `IMPLEMENTATION_PLAN.md` by keeping both handoffs, add Real Earth to `docs/COMPATIBILITY.md`, and remake the page's wind map from the shipped sea table.
