# Local Weather 2.0 proposal — a readable atmosphere

**25 December 2026 · Design for review · Baseline 1.1.0 on RimWorld 1.7**

This consolidates the owner's discussions with Codex, Claude and Antigravity. The owner chose a shared atmosphere, controlled hybrid weather and an offline experiment with three atmospheric heights. **2.0 is a working name.** The [implementation plan](../IMPLEMENTATION_PLAN.md#atmosphere-phase-1) details Phase 1 and assigns the later roadmap. Planetsmith remains required. **Updated 27 December 2026:** [standalone](STANDALONE_PROPOSAL.md) is planned for the next release, and the [revised roadmap](../IMPLEMENTATION_PLAN.md#atmosphere-roadmap) sets the stage order and [world data rules](../IMPLEMENTATION_PLAN.md#world-data-rules).

## What a player should notice

A player with one colony should be able to look at the sky, form an expectation and make a decision. On a bright morning, scattered clouds cast brief shadows. By noon the gaps might widen into a fine afternoon. On a different day, the clouds grow taller, their bases darken and the wind picks up. A player may decide to bring the harvest under cover. Both mornings began with the same sign.

**Success means ordinary days are worth watching.** Fair conditions need as much variety as hazardous ones. A coastal mist can burn away, a sun shower can pass without a storm, and broken cloud after a front can give way to a crisp evening. A player who turns shadows off must still be able to learn these patterns.

The same model must explain why two settlements experience a front at different times, why a typhoon turns offshore, and why a forecast changes when a quest takes control of the sky.

<a id="addendum-wind-foundation"></a>
## Five layers of weather

The layers describe causes, from planet to colony. The three heights below describe where wind is sampled. A storm moves through the regional flow while a colony experiences that flow modified by local terrain.

| Layer | Inputs and calculation | What it controls |
|---|---|---|
| 1. Planetary climate | Build once per world from Planetsmith's wind belts and bent storm track, temperatures, elevation, land and water. Estimate pressure, ocean warmth and broad mountain barriers. | Usual circulation, persistent warm and cool waters, regional wind corridors |
| 2. Seasonal circulation | Blend seasonal fields by date and hemisphere. Let land heat and cool faster than sea. | Seasonal highs and lows, monsoon reversals and moisture supply |
| 3. Regional weather | Place moving highs and lows with seeded start times, paths, strengths and lifetimes. Sample upwind temperature and moisture. | Air masses, fronts, cloud development, calm spells, precipitation and temperature changes |
| 4. Tropical systems | At formation, calculate a track through layers 1–3 at successive dates. Sample warm water, land and terrain along it. | Steering, intensity, rotating winds, eye, rain bands and decay |
| 5. Local weather | Sample the regional result for a colony. Account for ridges, valleys, upwind slope, nearby water and gusts. | Surface wind, downslope warming, coastal breezes, local cloud cues and actual weather |

Each system reads the earlier layers. A typhoon changes local wind without steering itself or moving nearby pressure systems. This deliberate approximation lets us calculate its route in advance. Local valley winds must never steer the typhoon.

### Three heights for the offline experiments

| Height | Question to answer | Visible or measurable result |
|---|---|---|
| Surface | How do friction, shelter, slope and coastlines alter the wind? | Turbine output, fog, dust, drifting precipitation and gusts |
| Lower atmosphere | Where does moist air travel and rise? | Rain-bearing cloud movement, mountain cloud, fronts and precipitation |
| Upper atmosphere | Does an additional broad flow improve early cloud signs and storm steering? | High cloud arriving ahead of rain, directional differences with height, more plausible tracks |

Compare a shared wind direction at all heights with three distinct but related flows on the same dates. Try a blend of lower and upper winds for steering. Record where the extra height improves the result, where it creates contradictions and what it costs. Exact altitudes, weights and the runtime representation remain open. Three independent global simulations would be excessive.

### Pressure, time and cost

- Start with pressure gradients, planetary rotation and surface drag. Use vectors tangent to the globe and damp the response near the equator. Check the poles, longitude seam, cross-equatorial monsoon flow and transitions between land and sea. Draw cloud motion **toward** its destination and label wind **from** its source.
- Try a coarse 2–3° grid for persistent fields. Resolve mountain ranges at that scale and investigate short upwind terrain samples for local effects. Compare with an unobstructed control before attributing a wind change to a valley.
- Preserve morning heating, afternoon convection and overnight cooling within the 60-day year. Compress multi-day developments selectively. Trial values include land and ocean seasonal lags of 1–2 and 7 game days respectively, and 3–8 days for travelling pressure systems. Judge them against a 15-day season.
- Derive systems from world seed and absolute date, including systems born in the previous year. Query any date without advancing an hourly simulation. Cache derived fields, refresh active colonies at intervals and keep expensive lookups out of per-tick hooks. No animated global wind trails.
- Measure landing-screen cost early. Its 20-year outlook can require roughly a thousand tracks. Compare cold and warm timings, allocations and memory with 1.1 on the same worlds. The suggested 50 ms for tracks is an unverified hypothesis. Report what the timing includes.

## What changes for storms

### Fronts and everyday weather

[Today's fronts](../IMPLEMENTATION_PLAN.md#later-fronts) start simultaneously inside a stationary circle. Replace them with moving boundaries associated with lows. Use the contrast between air masses to decide whether a crossing brings rain, snow or only a wind shift. A single crossing time drives cloud progression, precipitation, wind and cooling. A second colony downwind should experience the same sequence later.

| Existing family | Proposed source |
|---|---|
| Settled | Persistent high pressure, often with light winds |
| Marine, CoastalSnow, InlandSnow, Squall and frontal Dust | Passing lows and fronts, with local temperature, moisture and surface conditions deciding the outcome |
| Monsoon | Seasonal onshore circulation with intermittent surges |
| Thunder and DryLightning | Local convection influenced by moisture, instability and pressure |

Replace old events as their successors become active. Count each rain contribution once. Compare ordinary temperature variation with air-mass changes before reducing vanilla randomness. The suggested 60–75% reduction is a trial range. Preserve seasonal means and distinguish incident offsets from frontal cooling. Test whether calm sunny spells and windy cloudy days create useful choices between solar and wind power.

### Tropical cyclones and lingering rain

[Existing tracks](../src/Climate/TyphoonSchedule.cs) follow seeded curves. Water and land affect strength. A fixed 18-hour passage can disagree with the moving centre, and the colony's eye criterion can extend beyond the drawn eye. Use [one centre and geometry](../src/Game/TileTyphoons.cs) for the map, wind, warnings, rain bands, eye and local stage times.

- Compare wind-steered tracks with current curves. Investigate a small poleward and westward drift, avoiding artificial trapping and equator crossings. Measure turns around highs and weakening over land.
- Rotate inward, counterclockwise north of the equator and clockwise south. Account for forward motion once. Check the stronger right flank in the north and left flank in the south. Use local wind for [tornado steering](../src/Game/TyphoonTornado.cs) and evaluate flank-dependent spin-up risk separately.
- Let size, forward speed and distance determine passage length. Explore 12–28 hours for typical direct hits. Do not force every track into that window. Allow time for the sky to clear within a genuine eye. A weak storm or near miss should have no false lull.
- Let a weakening cyclone broaden into a rainy depression where moisture supports it. Wind can ease while rain and flood risk persist. Carry the same event through decay to avoid duplicate warnings and rainfall.

<a id="addendum-antigravity-review"></a>
## Who decides whether it rains?

**Use controlled hybrid weather (Option B).** Local Weather decides the atmospheric situation, important transition times and any required precipitation. RimWorld renders and runs compatible weather. Its ordinary weighted selection can vary the details only within the permitted outcomes.

| Situation | What happens at the colony |
|---|---|
| Fair or variable conditions | Allow compatible ordinary choices. Clear game weather can still have moving cloud and intermittent sunshine. |
| Showers possible | Resolve whether the shower reaches this tile from moisture, track and seeded local variation. Keep the player's warning tentative. |
| Rain committed for this tile and time | Initiate an eligible rain transition at the scheduled time. Vanilla cannot roll clear or postpone it until the old weather expires. If one rain type is unavailable, consider another eligible one. |
| Wet front reaches freezing air | Use the same temperature decision for the forecast and actual precipitation phase. Update rain to snow when conditions warrant. |
| Forced weather, rain prohibition or no compatible wet choice | Respect the restriction. Mark affected forecasts and API results as blocked or revised. Never silently substitute sunshine under a definite rain warning. |

Use one decision for the forecast, clouds, scheduled transition and HUD. Distinguish observed weather from a forecast. Uncertainty comes from limited observations, future local conditions and interventions. Avoid a second independent roll after committing to rain.

[WeatherOddsPatch](../src/Patches/WeatherOddsPatch.cs) currently changes positive vanilla weights. [ScheduledWeather](../src/Game/ScheduledWeather.cs) already starts eligible stages directly and checks vetoes. The new design extends the latter mechanism. Preserve tutorial, temperature, early-colony, large-fire rescue, DLC, quest and mod protections. Avoid competing with another weather owner. A stage starting on time can still take time to become visible through the game's weather transition.

### Storyteller and quests

Leave incident selection, frequency, duration and letters to RimWorld. React when an incident becomes known. Never imply the colony observed advance signs of an unscheduled event. Keep regional time moving during overrides. When a restriction ends, resume only the portion still relevant. See the [existing combined hazard evidence](COMBINED_HAZARDS.md).

| Intervention | Local response |
|---|---|
| Cold snap or heat wave | Coordinate wind, clouds and frost or heat cues with the existing temperature ramp. Avoid adding another full temperature penalty. |
| Flashstorm or drought | Honour rain suppression, including the post-flashstorm lockout. Show dry convection or drying conditions where appropriate. |
| Volcanic winter or toxic fallout | Respect the existing sky, sunlight and hazard effects. Avoid duplicate dimming. |
| Weather controller, Blood Rain or other forced weather | Yield locally, including conflicting visuals and warnings. Preserve the regional system elsewhere. |

Begin with visual coordination. Assess compound power, crop and survival effects before adding mechanical penalties.

## Reading the sky from a colony

Clouds evolve independently of the game's weather label. Drive coverage, shape, growth and opacity from moisture, lift and stability. Move each cloud family with the wind at its height. Let the sun angle displace its shadow. A broad approaching bank should gradually close the gaps in sunlight. Avoid random dark patches unrelated to the sky.

| Visible sign | What the tooltip can teach | What remains uncertain |
|---|---|---|
| Thin streaks high above low clouds moving another way | Winds differ with height. Watch for a spreading veil and lowering cloud. | The system may pass to one side. |
| Small puffy clouds in bright sunshine | Daytime heating is lifting air. Watch for vertical growth. | Fair weather can persist or showers can develop. |
| Morning mist lifting off the coast | Sunlight is warming the surface. | Low cloud may linger over cool water. |
| Dark bank, closing gaps and a wind shift | A boundary is passing. Cooler air may follow. | The air near the ground may be too dry for rain. |
| Fast broken shadows and returning sun | Cloud is breaking behind the front. | A few showers can still follow. |

**Basic HUD.** A compact corner icon and a short description show sun, cloud and observable wind. Hover text describes what is visible, what to watch next and why the outcome is uncertain. A small illustrated field guide can reinforce these signs. Keep this useful with shadows disabled. Allow the player to hide the HUD, adjust tooltip detail and set shadow intensity independently. Preserve pawn, item and blueprint readability. Visual settings must leave solar generation unchanged.

**Weather technology.** Reserve measured pressure trends and the barometer for instruments. A station can add calibrated wind, humidity, time windows and forecast confidence. A later addon can provide a TV-style chart with highs, lows, isobars, fronts and cyclone tracks. Mask systems the colony cannot know about, including indirect clues in the chart. Review how the existing 1.1 outlook and warnings coexist with research before moving any information behind it. Do not invent metric units from game wind speed.

**Wind in play.** Align cloud, mist, dust and snow movement with the appropriate flow. Check bounded slant for rain because the streaks are drawn into the texture. Separate sustained wind from gusts and apply storm speed once in [WindSpeedPatch](../src/Patches/WindSpeedPatch.cs). Keep current gameplay as the fallback if inputs are unavailable.

**Turbines.** Establish the speed distribution first. Then try a switchable directional efficiency rule on vanilla turbines. Both directions along the axis give full output. The owner approved a [±45° margin](atmosphere/4f-gameplay.md#placement-rule-approved-29-december-2026) for Balanced and Realistic on 29 December 2026. Perpendicular output is 50% and 0% respectively. Vanilla ignores direction. Show prevailing and seasonal direction during placement. Measure annual yield, calm spells, batteries and heat-wave cooling risk before selecting defaults. Evaluate modded turbines separately. No coupling to item physics, gas drift or another wind mod.

## Planetsmith first, then Real Earth

**Owner decision · 25 December 2026.** Develop the basic wind model on full Planetsmith worlds first. Once that baseline is reviewed, run the same model against Real Earth (Worldbuilder) offline. Check any resulting improvements on a reserved Planetsmith world before accepting them.

Keep the offline calculations independent of the source. Each reader supplies tile positions, elevation, land and water, seasonal temperatures and available climate fields in common units. Record which values are supplied, derived or missing. Keep file formats and game APIs in the readers. This boundary applies to the experiment only. It does not require a runtime provider refactor.

### Demonstration A in order

1. **Build the Planetsmith baseline.** Use existing full-world exports to derive pressure and basic wind from prevailing flow, temperature contrasts and terrain. Compare surface, lower and upper winds across seasons. Save the model revision, parameters, inputs and maps before opening the Earth comparison.
2. **Read Real Earth offline.** Map the installed preset's terrain and climate arrays to the same inputs. Verify tile coordinates and units. Document how to estimate missing wind belts and storm-track inputs and what cannot be reconstructed. Flag estimates separately so an input mismatch can be distinguished from a wind-model error.
3. **Compare with Earth.** Run the baseline revision and settings unchanged at all three heights. Compare seasonal directions, pressure belts and monsoon reversals with independent observations. Start with Japan's winter and summer winds. Report discrepancies before tuning. Use the later cyclone experiment for typhoon tracks.
4. **Check transfer to procedural worlds.** Compare any proposed correction against the original baseline on both Earth and the reserved Planetsmith seed family. Reject location-specific fixes. Record what each height contributes and whether the added cost is justified.

**Possible future live support.** After offline validation, separately consider detecting an active Real Earth preset and reading its climate through an adapter with Planetsmith, Worldbuilder, Real Earth and Local Weather installed. Ordinary generated worlds would keep their Planetsmith inputs. No live support is promised.

### What Planetsmith supplies

Planetsmith 2.3.1 supplies long-term climate and prevailing wind. Its [ocean current pass](https://github.com/aspctt/planetsmith/blob/bfeb7170ea2f12d549889dda9b60cb5241dbd32e/src/Generation/Passes/OceanCurrentPass.cs) uses coastal exposure. Before distance and tuning, onshore conditions add up to 2.5°C and 25% rainfall. Offshore upwelling at 12–38° can subtract up to 3.5°C and 55% rainfall. These adjustments reach inland and do not describe an offshore warm-water route.

[Earlier trials](TYPHOON_OUTLOOK.md) found weak storms at 36–44° even with more ocean. Test whether a missing warm corridor contributes. Start with the existing sea-temperature proxy, then compare the same tracks with and without a persistent ocean temperature anomaly. Infer warm and cool routes from coast orientation, latitude, winds and connected ocean, including Kuroshio-like warming and North Atlantic heat transport. Preserve existing coastal adjustments. Leave deep circulation, terrain and biome generation alone.

### Real Earth (Worldbuilder) compatibility

**Use [Real Earth (Worldbuilder)](https://steamcommunity.com/sharedfiles/filedetails/?id=3855647317) as the second offline test case.** It supplies a climate baseline. Its saved terrain prevents the usual Planetsmith generation path required by Local Weather 1.1. Having Planetsmith installed does not guarantee a valid climate cache for this preset.

| Evidence checked on 25 December 2026 | Consequence |
|---|---|
| Installed package `primor.realearth`, Workshop 3855647317, `Worldbuilder/Real Earth/Preset.xml` sets `saveTerrain=True` and full coverage. | [Planetsmith's compatibility check](https://github.com/aspctt/planetsmith/blob/bfeb7170ea2f12d549889dda9b60cb5241dbd32e/src/Compatibility/ModCompatibility.cs) reads that flag. Its [terrain patch](https://github.com/aspctt/planetsmith/blob/bfeb7170ea2f12d549889dda9b60cb5241dbd32e/src/Patches/Patch_WorldGenStep_Terrain.cs) leaves the preset intact and skips climate generation. |
| Installed `TerrainData.xml` contains elevation, biome, temperature and rainfall. `RealEarthClimate.xml` declares 590,492 tiles and daily and seasonal temperature amplitudes. | Useful geography and climate references. These fields do not supply Planetsmith's storm track or climate cache. [Local Weather's reader](../src/Game/TileClimateReader.cs) requires a valid cache. |
| Installed `RealEarth.dll` adjusts daily temperature through `GenTemperature.OffsetFromSunCycle` when its climate is active. [Real Earth source](https://github.com/pprimor/rimworld-earth/blob/ef0c3edf3bec3b0dd60377dad73496bf4aff3f76/mod/Source/RealEarth.cs) and [our patch](../src/Patches/TemperatureSwingPatch.cs) use the same hook. | A second non-neutral multiplier would distort the measured daily range. [Our factor](../src/Game/TemperatureSwing.cs) is neutral without valid inputs. A shared hook alone does not demonstrate a live conflict. |

This was a file and code review. No world was launched. A future integration would need to verify cache ownership, coordinate seasonal and daily temperature ownership and supply missing fields. Keep that separate from these experiments.

**Other Earth options.** [The Earth](https://steamcommunity.com/sharedfiles/filedetails/?id=3534543546) and [The Earth Odyssey](https://steamcommunity.com/sharedfiles/filedetails/?id=3556550577) are separate Worldbuilder presets. The same rule applies if they save terrain. Their flags were not verified. [RimEarth](https://steamcommunity.com/workshop/filedetails/?id=3828317506) explicitly lists Planetsmith as incompatible. [Earth-like planet](https://steamcommunity.com/sharedfiles/filedetails/?id=3760877232) provides procedural planets with different land fractions and has already been used with Planetsmith.

### Avoid testing the model against its own inputs

Verify tile indexing, coordinates, units, ocean values and missing data before using the preset. Matching tile counts alone do not establish correspondence. Use terrain as input and reserve measured climate for comparison wherever possible. If measured temperature drives a run, score its wind and storm behaviour independently. Never add a second coastal warming effect to measured coastal temperatures. Keep external datasets local and follow the package's `Credits.txt` for attribution and individual data licences.

The [Real Earth preset generator](https://github.com/pprimor/rimworld-earth/blob/ef0c3edf3bec3b0dd60377dad73496bf4aff3f76/tools/build_preset.py) approximates open-ocean air temperature from latitude. Do not treat that value as observed sea-surface temperature or evidence of a Kuroshio warm corridor.

If necessary, use [NOAA ETOPO](https://www.ncei.noaa.gov/products/etopo-global-relief-model) for independent geography. Compare offshore warmth with [NOAA OISST](https://psl.noaa.gov/data/gridded/data.noaa.oisst.v2.highres.html). Compare seasonal patterns and distributions, rather than trying to replay particular dates on a 60-day calendar. Repeat the same algorithms on procedural worlds without special rules for Earth.

## Offline experiments and review decisions

Demonstrations A, B and C correspond to Phases 1, 2 and 3. [Section 5](../IMPLEMENTATION_PLAN.md#atmosphere-phase-1) assigns each stage and supersedes the earlier single-owner assignments. Any available harness may substitute. Review the preceding diff and evidence before moving on. At each handoff record the inputs, changed files, results, limitations and decision requested. No experiment is approved by this document.

| Demonstration | Deliverable | Decision before proceeding |
|---|---|---|
| **A. Planetary circulation** | A reviewed Planetsmith baseline, then a [Real Earth comparison](#demonstration-a-in-order) and a check on reserved procedural worlds. Match seasonal maps of geography, baseline temperatures, prevailing winds, ocean anomalies, pressure and wind at **all three heights**. Compare with and without terrain deflection and current warmth. | Can we explain the patterns from the inputs? Show seasonal reversal, persistent belts, mountain shelter and errors against independent observations. Identify what each height adds. |
| **B. Everyday weather** | Ten game days at coastal, inland and mountain colonies. Pair pressure, wind at each height, cloud, temperature and rain with the HUD signs available to a low-tech player. Include a fair spell, a dry crossing, a wet front and a storyteller interruption example. | Can a player learn something useful with shadows off? Do uncertain signs have multiple plausible outcomes? Do committed wet passages reach successive colonies on time or show a specific veto? |
| **C. Tropical systems** | Twenty years of tracks, intensity, landfalls, decay rainfall and timings against 1.1. Compare steering heights and warm-water effects. Plot two opposite flanks, a direct eye crossing and a distant control for one storm. | Do track, eye, winds, alerts and rainfall agree? Do temperate storms remain credible without excessive floods? Is the landing outlook affordable? |

Start with Japan, the Philippines and Taiwan for steering, seasonal winds, mountains and rain after landfall. Use India for monsoons, western Europe for maritime warmth, California and the Atacama for cool coasts, the Rockies and New Zealand for rain shadows, and Antarctica for polar behaviour. Report failures as well as recognizable successes.

**Available comparison worlds.** Local storage under `.local/11g-typhoon/` has six standard full-world exports plus a warmer variant across two seed families. These are related cases. Reserve a seed family for confirmation. Full exports lack explicit monsoon strength and coastal anomaly. Three partial exports also lack elevation and biome columns. Tune full planets first. Later check 50% and 30% coverage with missing neighbours treated as unknown so artificial coastlines cannot drive rim monsoons.

## Boundaries for a future implementation

- **World identity.** Persist one weather-model version tag per world. Untagged existing colonies keep 1.1 and receive a clear opt-in, preferably between storms. New games start tagged for the new model. Show the active choice. Store no evolving atmospheric state. Verify reload, year boundaries, world switching and query-order independence.
- **Delivery order if approved.** Bring the shared field and visible everyday cues into one colony first. Integrate cyclone geometry and decay, then moving fronts and local winds. Evaluate turbines after speed calibration. Review these as separate handoffs before joint balance work. Leave 1.1 available until the replacement is ready.
- **Balance and compatibility.** Compare precipitation, snow, flood duration, temperature extremes, tornado risk, solar and wind power, and tick cost against matched 1.1 cases. Check warnings against suppressed storms. Keep prevailing direction and observed speed meanings in [the public API](../src/Api/LocalWeatherAPI.cs). Expose modelled flow, forecast and actual suppression separately. Decide API versioning after identifying consumers.
- **Separate decisions.** Weather technology and modded turbines remain outside the first experiments. Standalone and other climate sources belong to the next release. Future checks follow repository verification limits. The experiment descriptions are design criteria, not a request for a full suite.

## Review history

This document supersedes the [original brief](https://github.com/iamkifojp/local-weather/commit/4b3c215), [Claude's foundation review](https://github.com/iamkifojp/local-weather/commit/df30323) and [Antigravity's review](https://github.com/iamkifojp/local-weather/commit/fa5ff53). The [implementation plan](../IMPLEMENTATION_PLAN.md#dynamic-wind-proposal) records the handoff.
