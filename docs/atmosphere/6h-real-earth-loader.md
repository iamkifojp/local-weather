# 6H · Real Earth loader for 1.2

**Brief for Antigravity · 31 December 2026 · Written by Claude Code. Not started.** The owner asked for this brief and starts the task. It brings a basic version of [Real Earth support](6-release-plan.md#not-in-this-release) forward from the standalone release.

## Goal

A colony on the planet of [Real Earth (Worldbuilder)](https://steamcommunity.com/sharedfiles/filedetails/?id=3855647317) gets 1.2 weather: moving systems, fronts, clouds, local wind, winter storms and typhoons. Today it gets RimWorld's normal weather and the message "could not start 1.2 weather". [Test and cause](6c5-checker.md#real-earth-cannot-run-12-weather-yet--31-december-2026).

**The value checker is not the loader.** [PlanetCheck](../../src/Climate/PlanetCheck.cs) adjusts values the mod already has, and on Real Earth it receives none. This task supplies them. The checker then runs by itself, as on any 1.2 planet, and needs no changes.

**In scope:** 1.2 weather on the unmodified Real Earth preset. **Out of scope:** 1.1 weather there, the 27–37° ocean correction, ERA5 data, other Worldbuilder presets, vanilla planets, and any change to the wind, rain, storm or checker rules. The accepted calibration stays frozen. If the weather looks wrong, report it and do not tune.

**This must not hold up 1.2.** If it is not reviewed and accepted before 6F starts, 1.2 ships without it and the Workshop page stays as it is.

## Where to work

- Branch `real-earth-loader` in its own worktree, from the current `main`. Claude Code keeps working on 6E in the main checkout. Do not commit to `main` or `showcase-capture`, and do not push.
- `.local` is ignored, so a new worktree has none of it. Read it from `<project>/.local/`. The ready test profile is `.local/atmosphere/6e/realearth` there. Copy its `Config` folder and leave the original alone.
- **One game at a time on this computer.** Check that RimWorld is not running and that `Mods/LocalWeather` does not exist before each launch. Link your own worktree's `Mod` folder and remove only your own link afterwards. Windowed only.
- Leave `docs/workshop`, `6e-presentation.md` and the translation files to Claude Code. List any new or changed player text in the handoff instead.

## What is already known

Planetsmith 2.3.1 sees that the preset has saved terrain and leaves the planet as stored. It never fills `PlanetsmithClimateCache`, so `IsValid` is false. Everything in 1.2 starts from [PlanetsmithWorldTiles](../../src/Game/PlanetsmithWorldTiles.cs) and [TileClimateReader](../../src/Game/TileClimateReader.cs), and both stop there.

| 1.2 needs | Source on Real Earth |
|---|---|
| Position, land, ocean, height, hills, average temperature, yearly rain | The world grid, as on any planet |
| Winter and summer, land | Average ∓ the seasonal range. Real Earth patches `GenTemperature.SeasonalShiftAmplitudeAt`, which gives the range without touching its private fields. It is negative in the south, so use its size |
| Winter and summer, sea and lakes | Range of `3 + 19 × abs(latitude) / 90`, as in [the offline reader](../../tools/atmosphere/readers/real_earth.py). Real Earth has no value for most water, and RimWorld's own range overheats summer seas |
| Distance inland | Planetsmith's `ContinentalityPass`: steps from the sea, over 20 tile lengths, from 0 to 1 |
| Dampness | Planetsmith's `AridityPass`: rain ÷ max(60, 58.93 × temperature held to 0–30 °C), from 0 to 3, and 3 over sea |
| Monsoon strength | The formula in Planetsmith's `MonsoonPass`, as a value only |
| Storm track | Straight (all zeros), as in every offline Real Earth run |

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

Each stage ends with a commit on the branch and a 3–5 line handoff note at the end of this page.

### H1 · A colony with 1.2 weather

Build the input and make 1.2 start for a colony near Numazu.

- 1.2 is active with no trouble message, and the colony is controlled by it.
- Land, sea, height, winter and summer match `<project>/.local/atmosphere/6c5/real.bin`, the offline copy of the same planet. The header is two 32-bit integers, tile count and seed. Everything after it is 64-bit numbers: longitude, latitude, land, ocean, height, winter and summer, then 360 northern and 360 southern track values. `.local/atmosphere/6e/windmap/Program.cs` reads it. Report the number of differing tiles and the largest difference. Explain any difference and do not hide it with a wide limit.
- Print yearly rain, winter, summer, distance inland, dampness and monsoon strength for Numazu, Naha, Miami, London, Singapore, Mumbai and a Sahara tile. Mumbai should be monsoonal and the Sahara dry.
- Outdoor temperature with 1.2 off is the same as before the change.

**Stop here and show the owner the numbers and one screenshot of the colony.** Continue only when the owner agrees.

### H2 · The rest of what a player sees

- Landing screen before a colony exists, Weather tab, site filters, planet page, planet clouds and storm icons.
- Save, reload and compare the next hours. They must be identical, and nothing new may be in the save.
- What the planet check reports for this planet, and how many typhoons it gives in an average year. Report only.
- Reading the planet adds no visible stall. Record the time.

### H3 · Review · Claude Code

Claude Code reviews the branch against this page, then the owner decides whether it joins `main`. After that, Claude Code changes the Real Earth line on the Workshop page, and `COMPATIBILITY.md` gets the result.

## Checks

This is a core change, so build plus the directly affected checks. No full suite. Rerun a failing check once at most without a code change. After two failed fixes, stop and propose 2–3 exact tests.

| When | Check |
|---|---|
| H1 and H2 | Release builds of the mod and the steps, without warnings |
| H1 and H2 | [real-earth.feature](../../Mod/Pickle/Features/real-earth.feature), windowed. It now records that 1.2 does **not** start. Turn the new expected results into assertions |
| H2 | One control launch on an ordinary Planetsmith planet, `11-dev`. The planet check's fingerprint (`PlanetReport.Print`) and the site values of three colonies must equal those from `main` |

In `real-earth.feature`, the preset must be chosen **after** `MemoryUtility.ClearAllMapsAndWorld`, because Worldbuilder forgets it there. The step already does this and checks the planet's name. Without that check, an ordinary Planetsmith planet passes unnoticed.

## Known limits to accept

- Without the ocean correction, typhoon numbers and tracks will be less accurate than on the real Earth. Offline, the uncorrected planet had about 18 fewer storms a year than the ERA5 comparison under the rules of that time.
- Vanilla Expanded Framework is needed by Worldbuilder and is already in the test profile.

## Phase gate

Start by reading `git status`, the last entries of the [plan](../../IMPLEMENTATION_PLAN.md) and the diff of `5e83c60`. Report the gate to the owner. Open when this was written: approval of the 6E page and clips, and the [live turbine check](../../IMPLEMENTATION_PLAN.md), which stopped for lack of wind at its site. Both belong to Claude Code and neither touches the loader. The owner decides whether to start with them open.

## Handoff notes

None yet.
