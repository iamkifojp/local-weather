# Weather mods on the Workshop · survey · 16 December 2026 · Claude

The owner asked for this before Task 10 goes further: what other RimWorld 1.6/1.7 weather mods already do, so Local Weather does not repeat something done better elsewhere.

**Method.** Subscriber counts and update dates come from Steam's public `GetPublishedFileDetails` API on 16 December 2026, because the Workshop pages returned HTTP 429 to automated reads. Descriptions come from the same API. Where source or an installed copy was available, the hook behaviour below was read from code and is marked **code**. Everything else is marked **description**. No comments were read and no mod was run.

## The axis that matters

Every mod that changes weather odds does it **per biome by calendar season**: one table for spring, one for summer and so on, applied to every map of that biome. Local Weather changes odds **per tile, from Planetsmith's geography**: two tropical rainforests with the same annual rain get different wet seasons because their monsoon strength differs. None of the surveyed mods reads Planetsmith or any tile-level climate field. Nobody else offers a landing-time forecast either.

## Mods surveyed

| Mod | ID | Subs | Updated | Versions | What it really does | Overlap with us |
|---|---|---:|---|---|---|---|
| Atmosphere Overhaul | 3830470974 | 28,936 | 23 Nov 2026 | 1.6, 1.7 | Global GPU atmosphere simulation that owns wind, turbines and rain. **code** (10b-2 audit) | Declared incompatible on 16 December. |
| Seasonal Weather (Continued), Mlie | 2045114229 | 10,418 | 17 Oct 2026 | 1.0–1.7 | Replaces `map.Biome.baseWeatherCommonalities` with one of four season lists, using the season at the player's home map with the earliest timezone. Adds Dust, Dry Duststorm, Foggy Snow, Cloudy and Windy, plus wildfire and earthquake disasters and a rare "double rainbow" mood event. A transpiler on `CurrentWeatherCommonality` zeroes "follows rain" weathers unless the last weather was rainy. **code** | Same goal as our seasonal rain, done crudely: one biome-wide calendar, shared Def edited in place, one home map's season used for every map of that biome. |
| Nature's Pretty Sweet: Weather Effects, Halicade | 3838152996 | 221 | 8 Dec 2026 | 1.6, 1.7 | Rewrite of NPS, split into Weather Effects, Biomes and snow textures. Wet ground, tides, river levels by rainfall and season, frost, seasonal weather lists per biome, seasonal heat waves and diseases, droughts, wind storms, fog, dust storms, hot and cold springs. **description**, seasonal mechanism **code**: rewrites the shared `baseWeatherCommonalities` per map season. | Seasonal weather overlaps. Its own compatibility list turns NPS seasonal weather off when Seasonal Weather or WeatherControl is present. |
| [Legacy] Nature's Pretty Sweet (Continued) | 2532618635 | 7,674 | 5 Aug 2025 | to 1.5 | Older version, superseded. | None on 1.7. |
| WeatherControl, NightmareCorporation | 3047040031 | 5,483 | 19 Oct 2026 | 1.4–1.7 | Player-edited per-biome weather commonality and duration, temperature offsets by hour and by day of season, wind sock and weather station buildings. Installed here. Its DLL references `CurrentWeatherCommonality`, `OffsetFromSunCycle` and `OffsetFromSeasonCycle` and contains a `Patch_Temperature` transpiler. **code, identifiers only, not decompiled** | Touches the two methods we hook. Exact patch shape unverified. |
| Dynamic Atmosphere | 3808191148 | 5,994 | 18 Oct 2026 | 1.6, 1.7 | Shader sky. Per-world jet streams and pressure built from the world's terrain, rainfall and temperature, a world-view Circulation panel, clouds piling on mountains with a rain shadow, colony cloud shadows drifting with the jet stream over the tile. Hurricanes form over warm seas, follow the jets and arrive as real game conditions with a warning letter. Otherwise visual only, lightning rate unchanged. **description** | Closest in concept. Not Planetsmith-aware, so its jets need not match Planetsmith's wind arrows. Its hurricanes overlap Task 11. |
| Predictable Weather, Mlie | 3854587272 | 283 | 12 Dec 2026 | 1.7 | Pre-rolls a queue of future weather by calling the game's own `ChooseNextWeather`, stores each entry with its duration, then makes the game play the queue. Forecast window unlocked through four research tiers. Default 7 days ahead, up to 30. **code** | No overlap in feature. Interaction: our odds are applied when the queue is rolled, up to a week (or 30 days) before the weather starts. |
| Meteorology HUD, kongkim | 3764553941 | 162 | 4 Dec 2026 | 1.6, 1.7 | Overlay with weather, time of day, outdoor temperature, season and long events. **description** | None. |
| Weather System Expansion | 3833628319 | 781 | 10 Nov 2026 | 1.7 | Weather visuals and residues (snow on objects, dust, wet ground) with small gameplay effects: wet ground slows walking, hurricanes speed downwind and slow upwind movement. **description** | None. Wind direction as a gameplay idea. |
| Lingering Weather | 3226838222 | 248 | 4 Dec 2026 | 1.5–1.7 | Slows the end of a weather transition at about 20% so rain can put out storm fires. **description** | Relevant to Task 11 persistence. |
| Dynamic Weather Work | 3764479976 | 150 | 14 Jul 2026 | 1.6 | Weather slows outdoor work. **description** | None. |
| Climate Cycle++ / Custom Climate Cycle | 2024296023, 3243964178 | 2,864, 580 | Oct 2026 | to 1.7 | Long temperature cycles over years. **description** | None. |
| Realistic Rain, Weather Reimagined, Weathering | installed | — | — | 1.7 | Visual: rain, puddles, snow, shadows, freezing water, building wear. **description** | None. |

## What this means for Local Weather

**Nobody does what we do.** The idea that the place you land decides your weather, readable from the world map before landing, is unoccupied. Seasonal weather by calendar is common and popular (Seasonal Weather has 10,400 subscribers after six years), which shows demand for seasons that feel different. Our version is more specific: when the wet season comes and how strong it is depends on the tile.

**Owner decision · 16 December 2026.** Declare Seasonal Weather and NPS Weather Effects incompatible, as with Atmosphere Overhaul: `incompatibleWith` in About.xml plus the launch notice. See [COMPATIBILITY](COMPATIBILITY.md#incompatible-mods).

**Tested in game · 16 December 2026.** Predictable Weather and Dynamic Atmosphere were each run alongside Local Weather. Both are compatible and neither patches Local Weather's hooks. Predictable Weather delays our seasonal rain by about 7.5–7.9 days, and a new map's local effects start about a week late. Dynamic Atmosphere's jet stream over one test colony appeared to blow against Planetsmith's prevailing wind. Details in [COMPATIBILITY](COMPATIBILITY.md#tested-third-party-mods). **Superseded 18 December 2026:** the owner declared both incompatible for Task 11 storms. See [COMPATIBILITY](COMPATIBILITY.md#incompatible-mods).

**Real conflicts to handle.**

1. **Seasonal Weather** patches `CurrentWeatherCommonality` with a transpiler. Our `RainCompatibility` already treats any unknown owner of that method as a blocker, so the rain numbers and season notice switch off and one warning is logged. Our live rain factor still multiplies on top of its season table. Decide: declare it incompatible, or support it as we do ReGrowth and VEE. Supporting it means our forecast must model its four lists and its home-map season, which is the double seasonality problem in another form.
2. **NPS Weather Effects** edits the same biome list without patching the method, so `RainCompatibility` cannot see it. Our Weather tab and live factor read `PrimaryBiome.baseWeatherCommonalities`, so the forecast would describe whichever season list NPS last installed. This needs a check (compare the list against the Def's original at startup or read time) or a declared incompatibility with its seasonal option.
3. **Predictable Weather** is likely compatible in spirit, since it calls the real chooser. The costs: seasonal phase, fire and drought bypasses and setting changes take effect up to the forecast length late, and it pre-rolls durations, which Task 11 persistence would also want to own.
4. **WeatherControl** may stack its own hourly temperature offset into `OffsetFromSunCycle`. If it adds inside the method and our postfix scales the result, the "daily mean preserved" promise breaks for users who set offsets. Needs decompiling to confirm.
5. **Dynamic Atmosphere** is visual, but its wind and jet streams come from its own model. On a Planetsmith world, its clouds could drift one way while our Weather tab says the prevailing wind comes from another. Worth one windowed look.

**Ideas worth taking, within the owner's rule that effects trace back to Planetsmith.**

- **Visible wind and storms make weather noticeable.** Dynamic Atmosphere and Atmosphere Overhaul are the two most-subscribed recent weather mods, and both make the atmosphere visible on the world and on the map. That supports the owner's call that wind must be noticeable, and suggests a world map mode (Planetsmith 2.3 addon map modes) as the cheapest place to show it.
- **Storms that travel along a track.** Dynamic Atmosphere's hurricanes follow jet streams and arrive with a warning letter. Planetsmith already saves a `StormTrack`. Task 11 could use the saved track for storm season and frequency without simulating a moving storm.
- **A forecast players can read during play.** Predictable Weather reached 283 subscribers in five days with only a forecast window. Our Weather tab already gives the climate view at landing. A short in-colony outlook ("the wet season starts in about 6 days") from our existing season calculation would fit and needs no weather queue.
- **Turn our feature off rather than stack.** NPS turns off its seasonal weather when another seasonal mod is present. That is a simple precedent for 1 and 2.

**Not worth copying.** New weather types, disasters, mood events and visual effects are covered by many mods and do not trace to Planetsmith.

## Gaps

- Workshop comments were not read (HTTP 429), so complaints and requests are unknown.
- Only the first page of 12 for "weather" (1.7 tag) and the first pages for "climate" and "wind" were checked. Weather added by ReGrowth 2, Vanilla Temperature Expanded and Vanilla Events Expanded was not reviewed here (VEE and ReGrowth already have rain-number support).
- WeatherControl was not decompiled. Dynamic Atmosphere, NPS Weather Effects, Seasonal Weather and Predictable Weather were not run with Local Weather.

## Sources

- Steam Web API `ISteamRemoteStorage/GetPublishedFileDetails` for the IDs above, 16 December 2026.
- [Predictable Weather source](https://github.com/emipa606/PredictableWeather), [Seasonal Weather source](https://github.com/emipa606/SeasonalWeather), [NPS Weather Effects source](https://github.com/Halicade/NPSWeatherEffects) and its `ModCompatibility.md`.
- Installed Workshop copies of WeatherControl, Realistic Rain, Weather Reimagined and Weathering.
- [Atmosphere Overhaul audit](archive/IMPLEMENTATION_PLAN_1.0.0.md#10b-2--atmosphere-overhaul-audit--16-december-2026--claude).
