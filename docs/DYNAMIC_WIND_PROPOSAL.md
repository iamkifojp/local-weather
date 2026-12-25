# Dynamic wind, moving fronts and a world weather map

**Design brief for discussion · 25 December 2026 · Local Weather 1.1.0**

Keep Planetsmith required and 1.1.x polish first. This proposal leaves [standalone](STANDALONE_PROPOSAL.md) on hold. No release or implementation work is scheduled.

## The player experience

Two colonies sit on opposite sides of a typhoon track. Both get heavy rain, but the wind blows in different directions. At a colony under the eye, the wind eases and then returns from roughly the opposite direction. A nearby colony misses the eye and gets no lull. A player watching the world map can see why.

That is the first question worth answering with a stronger wind model. Can one moving storm explain what both colonies experience, what the forecast said and what the map shows?

## What we have

| Source | What it tells us | What is missing |
|---|---|---|
| Planetsmith, read through [TileWindReader](../src/Game/TileWindReader.cs) | The usual direction at a tile, from the trade winds, westerlies and polar easterlies following the world's storm track | Which way the wind blows this hour |
| [RegionalWind](../src/Climate/RegionalWind.cs) and [WindSpeedPatch](../src/Patches/WindSpeedPatch.cs) | Belt, upwind water and monsoon season influence gameplay wind speed. Storms can already change that speed. | A direction that changes with the same storm |
| [TyphoonSchedule](../src/Climate/TyphoonSchedule.cs) and [TileTyphoons](../src/Game/TileTyphoons.cs) | Seeded tracks, moving centres, local strength and timed passages through bands, core and sometimes eye | A rotating wind pattern around the centre |
| [Regional fronts](../IMPLEMENTATION_PLAN.md#later-fronts) | A scheduled rain or snow event over a fixed area | A boundary that reaches successive tiles at different times |

Rain already has regional and seasonal calibration. Preserve it while investigating wind. The immediate gain is a more convincing passage of a storm, even if its formation date and route stay exactly the same.

## Which drives which?

**Background wind steers a front. The passing front changes local wind.** Keep those calculations separate so a storm cannot steer itself with its own circulation.

1. **Background flow.** Start with Planetsmith's prevailing direction and our regional strength. Add smooth, seeded variation shared by neighbouring tiles. It should be possible to query a place and time without loading a colony or advancing the world clock.
2. **Storm motion.** Keep existing typhoon tracks as the source of centre position and timing. For moving fronts, use the background flow along the storm belt to choose a route and travel speed. Compare with a simple west-to-east passage before adding more complexity.
3. **Local wind.** Combine background flow with the effects of nearby systems as eastward and northward components. Derive speed and compass direction from the result. Keep gusts separate from sustained wind. Report calm when direction becomes unreliable.
4. **Gameplay.** Apply the resulting storm effect once. Reconcile it with existing weather and typhoon speed adjustments before changing turbine output. Keep the present behaviour as the fallback when climate data is unavailable.

This gives us a wind field, meaning a speed and direction at any surface location and time. We can calculate it on demand. A continuously running global pressure and moisture simulation would be a separate undertaking.

### Typhoons and hurricanes

Use one circulation model for both names. Rotate counterclockwise in the northern hemisphere and clockwise in the southern hemisphere, with a slight inward flow. Let wind strengthen toward the eyewall, ease inside an existing eye and fade toward the outer edge. A weak storm should never acquire an eye just because the renderer draws a spiral.

The current passage uses timed stages. The moving centre and those stages may disagree about when a colony is inside the eye. Compare them first. If they disagree, resolve the timing in the shared storm calculation before exposing the overlay. A map showing calm while the colony experiences peak winds would undermine the forecast.

### Moving cold fronts

Replace simultaneous starts across a circle with a travelling boundary. The same crossing time should drive the forecast, wind shift, rain or snow band and temporary cooling. For a pair of colonies along the route, the upstream colony should experience the shift first. Preserve existing precipitation eligibility and avoid counting the old circular event as a second storm. Leave warm fronts and pressure systems for later consideration.

## A Windy-style world map

Use [Windy](https://www.windy.com/) as a visual reference. Open the globe and select **Wind**. Colour shows sustained speed. Short animated trails move with the air. Select a tile to read where the wind comes from and when the next shift is expected. Scrub forward to see a front cross the colony or a cyclone turn offshore. Returning to **Now** restores the live view without changing the game.

- **One source for map and colony.** Sample the wind field on a coarse grid across the visible globe, with finer detail near storm centres. Interpolate vectors across the longitude seam. Draw trails toward the destination and label bearings from the source. A westerly wind must flow east on screen.
- **Forecast limits.** Start with the existing two-day outlook. Show modelled wind and scheduled events. Distinguish these from observed map speed and ordinary weather that RimWorld has yet to choose. Mark suppressed events consistently with gameplay.
- **Cost.** Refresh samples at simulation intervals and animate between them. Stop rendering and discard display caches when the layer closes. Measure tick cost with the view closed and frame cost while panning and scrubbing before choosing grid resolution.
- **Scope.** Local Weather owns the calculation and colony conditions. A weather technology addon could provide the animated globe and forecast controls. Keep that packaging decision open. Temperature and precipitation layers can follow when data supports them. Omit isobars until pressure is actually modelled.

## Smallest useful demonstration

Use one existing seeded typhoon with an eye. Plot wind arrows at the same times for two locations on opposite sides of its track and a third under the eye. Include a distant control. Start with a read-only comparison so we can judge the model before changing gameplay or building a polished map.

| Question | Evidence that would justify proceeding |
|---|---|
| Does position matter? | Opposite flanks have opposing circulation components. Only the direct crossing shows an eye lull and reversal. The distant control retains background wind. |
| Can a player trust the forecast? | For the same world, tile and tick, forecast and live model agree across reload and regardless of which colony was opened first. Observed game speed is labelled separately. |
| Does the new model preserve balance? | Compare peak speed, time at the speed cap and turbine output against the same 1.1.0 passage. Explain any difference before changing defaults. |
| Does the map add information? | A player can identify which colony will be hit first and which will miss the eye from the overlay alone. |

**Compatibility boundary.** Preserve the meaning of prevailing direction and observed speed in [the public API](../src/Api/LocalWeatherAPI.cs). Expose time-specific modelled wind separately if needed. No dependency on another wind mod, item physics, gas movement or building-scale airflow.

**Decision for later review.** Is the three-location passage convincing enough to make dynamic wind part of the next weather feature? If so, use the same calculation for moving fronts and evaluate the animated map separately.

---

<a id="addendum-wind-foundation"></a>
# Addendum: a shared wind foundation

**Owner discussion with Claude · 25 December 2026 · For Antigravity to review, then a final check and joint discussion. No implementation is scheduled.**

This addendum keeps the brief above as the starting point and proposes a different order of work. Where the two differ, the addendum is the newer suggestion.

## What the owner has said

- Treat 1.1.x polish as cleared, so that new work can be considered. The public release is four days old, with about 65 visitors, 20 subscribers and no comments.
- Build the underlying wind system first. Typhoons, fronts and monsoons should all use it. Separate approximations would each need balancing, then rebuilding for a later standalone version.
- Generate a mostly static wind pattern with the world. Seasonal winds, typhoons and other systems change it only while they are present.
- Calculate as much as possible in advance, including a typhoon's path and whether it meets warm or cold water.
- Keep tick cost low. No continuous hourly simulation and no Windy-style moving arrows. A full world weather view may come later through the weather technology addon.

## Proposed design: four layers

Pressure is the base quantity. Wind follows from pressure differences, the planet's spin and surface drag.

| Layer | When it is calculated | What it provides |
|---|---|---|
| 1. Base | Once per world | Usual pressure and wind, consistent with Planetsmith's belts, plus warm and cold ocean currents |
| 2. Seasons | Blended by date | Seasonal highs and lows over land and sea, and monsoon winds |
| 3. Passing highs and lows | In advance, from the world seed | Day-to-day wind changes, warm and cold air, and fronts |
| 4. Typhoons | At formation, using layers 1–3 | A path that follows the surrounding wind, then a local change to that wind |

Each layer reads only the layers above it. A typhoon therefore cannot steer itself, and its path can be calculated once. The cost of this rule is that a typhoon does not push nearby highs and lows.

Layer 3 is Claude's addition. Without it, wind outside typhoons would barely change within a season and there would be no source for a cold front. To tell warm air from cold, look upwind and use Planetsmith's seasonal temperatures there. A front forms where the two meet around a low.

**Planetsmith keeps its role.** It sets each place's long-term climate. The new layers describe how a given day differs from it. A standalone climate source could later feed the same layers.

**Ocean currents belong in layer 1.** Currents such as the Gulf Stream and the Kuroshio flow all year, so model them as warmer or colder sea. [Existing typhoon notes](TYPHOON_OUTLOOK.md) record that Planetsmith has no warm currents along eastern coasts and that storms at 36–44° stay mostly weak. A warm current could sustain them for longer.

**What remains an approximation.** The seed places the passing highs and lows, and the typhoon core keeps its own model. The aim is one consistent cause for wind, temperature change, fronts and storm paths.

## What the code shows today

- **Typhoon paths do not respond to changing wind.** [TyphoonSchedule](../src/Climate/TyphoonSchedule.cs) forms storms over warm, open sea, then follows a preset curve with a seeded turning point. The curve bends with Planetsmith's wind belts, which are the same all year. Sea temperature and land change a storm's strength, never its route.
- **Fronts do not move.** [StormSchedule](../src/Climate/StormSchedule.cs) places a fixed circle by climate and chance. Every tile it reaches starts at the same time.
- **Local timing and the moving centre disagree.** Every passage lasts 18 hours: 15 of rain bands, then 3 of recovery. An eye lasts 2 hours. An estimate for a direct hit by a mid-sized, strong storm gives 33–79 hours inside the drawn rain disc around the turn, at 21–33°, but 13–19 hours at 36–44°. These figures come from the path formula and are not a sampled storm. A colony within 2° of the centre can receive an eye, although the drawn eye never exceeds 1°.
- **Direction has few visible uses.** It appears in the Weather tab, and [TyphoonTornado](../src/Game/TyphoonTornado.cs) turns the prevailing wind by 60° and reverses it after the eye. Storm rain and cloud overlays use fixed directions. A single-colony player needs some of these to respond before a wind change is noticeable.
- **Both flanks are equally strong.** Adding the storm's forward motion would strengthen the right side in the northern hemisphere and the left side in the southern.

## Cost and compatibility

- **During play:** each colony needs only its own wind, refreshed at intervals. An open world map can redraw a still picture occasionally. The typhoon layer already refreshes every half hour of game time.
- **Before landing:** this is the main performance risk. The landing screen uses 20 years of storms, or roughly 1,000 typhoon paths at the current rate of about 45 a year. Measure wind-following paths early.
- **Saves:** keep the current rule of storing nothing. The same world and date must give the same weather in any order of calls and on any computer.
- **Existing colonies:** new paths and fronts will move storms in current saves. Decide how to handle this before release.
- **Balance:** a shared foundation prevents contradictions but does not balance the results. Rain, storm frequency, floods and turbine output need recalibration together. Front rain must replace the existing front events and must not be added on top of them.
- **Hidden storms:** in play, the map shows only storms that a colony has been warned about. A world wind view would reveal others unless they are masked.
- **Earlier decision:** Task 10 excluded a rotating wind direction and pressure simulation. Adopting this design would replace that limit.

Leave the released 1.1.0 behaviour in place until the replacement is ready. The size of the change suggests a 2.0 release.

## Suggested order

1. **Offline test.** Work outside the game with the saved planets, after checking that their exports hold enough data. Produce still pressure and wind maps for each season, a sequence of a few days showing passing highs and lows, and a set of typhoon paths over them.
2. **Owner review.** Continue only if the planet looks believable.
3. **Typhoons** on the new wind, including passage timing and direction.
4. **Fronts**, with the wind shift, rain and temperature drop arriving together.
5. **Recalibration**, then replacement of the old rules.
6. **World weather view**, as a separate decision for the technology addon.

This replaces the three-location typhoon demonstration above as the first test. Opposite winds on opposite flanks would appear in any rotating storm, so that check says little about the wider model.

| Question for the offline test | Evidence to look for |
|---|---|
| Do seasons change the wind? | Monsoon coasts show a clear seasonal shift, and other regions keep their usual belts. |
| Do highs and lows look natural? | They drift along the belts, vary in strength and do not repeat an obvious pattern. |
| Do typhoons respond to them? | Paths bend around highs and vary between storms, with some reaching temperate coasts. |
| Is it affordable? | Time for 20 years of paths is measured against the current calendar on the same planet. |

## Questions for Antigravity and the final check

1. Can pressure be calculated for any date directly and still look natural, or would passing highs and lows look artificial?
2. Is it acceptable that typhoons do not affect nearby highs and lows?
3. Should passage length follow the moving centre, which requires new rain and flood calibration, or keep the present 18 hours?
4. Can ocean currents be inferred reliably from coastlines, including on partial planets, or should they wait?
5. Which changes would a player with one colony notice first, and does the order above deliver them soon enough?
6. What should happen to storms in existing colonies when the new system arrives?
