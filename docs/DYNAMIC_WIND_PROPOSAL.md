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
