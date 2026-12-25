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

---

<a id="addendum-antigravity-review"></a>
# Review and owner direction: daily presence and wind foundation

**Owner discussion with Antigravity · 25 December 2026 · For Codex final review, summary and joint decision. No implementation is scheduled.**

## Owner decisions from this review

- **Own the weather layer where Planetsmith leaves gaps.** Keep Planetsmith's terrain and biomes untouched, but compute our own wind, mountain-range deflection/channeling, and ocean-current warmth where Planetsmith's broad model falls short—building a complete weather foundation that also prepares for standalone later.
- **Make weather clearly seen and felt in daily play.** Avoid hiding the simulation behind subtle vanilla tweaks, while staying grounded (not going overboard like Atmosphere Overhaul). A single-colony player should see and feel wind, clouds, temperature swings, and storms every day.
- **Simple clouds and natural signs for low-tech forecasting.** Generate simple cloud patterns from the wind and pressure layers. Before forecasting technology, a colony sees only clouds around its own tile alongside wind, heat, and sky cues as early warning.
- **Forecasting tools belong behind weather technology.** A TV-style synoptic weather map (pressure `H`/`L` markers, isobars, front lines) and a HUD barometer unlock through forecasting tech rather than appearing naturally in the sky.
- **Directional wind turbines (moderate penalty + toggle).** Aligning vanilla wind turbines (and popular modded turbines later) with the wind becomes part of base layout. Use a moderate crosswind penalty (not zero power) so aligning with usual wind pays off without blacking out a base on every wind shift, plus a settings toggle to disable directional efficiency.
- **Dying typhoons become lingering rainstorms.** Rather than vanishing abruptly over cool water or late in life, weakening typhoons should transition into broader rainy depressions / post-tropical rainstorms (like late-stage typhoons in Japan) that keep bringing rain as they wind down.
- **Full planet first.** Build and tune on the 100% planet first, then refine 50% and 30% partial planets later.
- **Stateless and opt-in for existing colonies.** Preserve zero save state. Existing colonies default to the 1.1 weather system; players can opt in to the new model in settings (advised to switch when no storm is active).
- **Typhoon passage length & calendar math.** Leave exact passage-duration tuning and 60-day calendar details to engineering review, ensuring the map centre and colony weather agree.

## Answers to Claude's six questions

1. **Direct-date pressure:** Yes, using discrete seed-placed moving highs and lows (same stateless `Draws` pattern as [StormSchedule](../src/Climate/StormSchedule.cs)) rather than raw noise or static sine waves. Attach trailing cold-front arcs to lows for crisp crossing times, and use upwind temperature/moisture to set front cooling and intensity.
2. **Typhoons independent of highs/lows:** Accepted by the owner to stay stateless and fast. Add a small poleward-westward beta drift so typhoons do not get trapped running straight west in steady trades, and prevent cross-equatorial drift near the equator.
3. **Passage length:** Keep map centre, wind rotation, and local stages driven by one geometry rather than a detached 18-hour timer, tightening core radius and minimum forward speed so typical direct hits stay playable (~12–28 hours instead of 33–79 hours) and eye clear-sky timing matches the drawn eye.
4. **Ocean currents:** The owner wants ocean currents (e.g., Kuroshio / Gulf Stream warming) modelled where Planetsmith lacks them. Test on existing ocean temperatures first in Step 1, then add a lightweight warm/cold coastal current layer (local east/west coastal SST ribbon) that works on both full and partial planets without needing closed ocean basins.
5. **Single-colony noticeability and order:** Pull colony-visible weather forward into Step 3 (directional cloud/mist/snow/dust overlays, bounded rain slant or improved rain texture, local cloud horizon cues, directional wind turbines, wind-steered [TyphoonTornado](../src/Game/TyphoonTornado.cs), and coherent warm-sector → cold-front → cool-air swings).
6. **Existing colonies:** Keep 1.1 default for existing saves with an explicit opt-in switch in settings (ideally toggled between storms).

## Technical notes and risks for Codex's final check

- **Offline exports already available.** `.local/11g-typhoon/` already holds 6 full-planet exports (`full-local-weather-*.tsv`, 590,492 tiles) and 3 partial-planet exports (~50% and ~30%) containing `StormTrack` (`#N`/`#S`), `lon`, `lat`, `belt`, `kind`, `winter`, `summer`, `inland`, `moist`, `biome`, and `elev`. Only `MonsoonStrength` and `CoastalAnomaly` are absent from those TSVs.
- **Singularity-free pressure → wind.** Solve damped Ekman/linear-friction balance (`f (k × v) + r v = −(1/ρ) ∇P`) in 3D tangent-plane vectors so wind never blows up at the equator or poles, flows smoothly into the ITCZ and across the equator for monsoons, and encodes ocean/land/mountain drag in `r`. Align Layer 1 zonal pressure with Planetsmith's bent `StormTrack` where Planetsmith is active, while letting mountain deflection and ocean currents add missing detail.
- **Mountains and local winds.** Model mountain-range deflection/channeling plus a cheap 1–2 tile upwind check on live wind for local Foehn/Chinook downslope warming and onshore/offshore coastal shifts.
- **RimWorld 60-day year & land/sea thermal lag.** Keep Layer 3 synoptic lifecycles on playable RimWorld days (3–8 days), and use separate seasonal lags for land (~1–2 days) vs. ocean (~7 days) in Layer 2 for realistic spring vs. autumn asymmetry.
- **Reconcile existing systems (avoid double-counting or cancellation):**
  - Map `StormSchedule`'s 9 families cleanly (`Settled` → highs; `Marine`, `CoastalSnow`, `InlandSnow`, `Squall`, frontal `Dust` → moving fronts/lows; `Monsoon` → seasonal onshore surge; `Thunder`, `DryLightning` → local convection modulated by pressure/humidity).
  - Replace ~60–75% of vanilla's uncorrelated daily temperature variation ([TemperatureExtremesPatch](../src/Patches/TemperatureExtremesPatch.cs)) with Layer 3 temperature advection so random noise does not cancel cold fronts.
  - Blend sustained synoptic wind with scaled vanilla Perlin gusts in [WindSpeedPatch](../src/Patches/WindSpeedPatch.cs) so blocking highs bring real calm (solar-vs-wind power rhythm) and fronts stay consistently windy.
- **Rain overlay texture note.** Clouds, mist, snow, and dust pan cleanly in 360° in [StormSkyPatch](../src/Patches/StormSkyPatch.cs), whereas rain streaks are drawn vertically in the texture and need bounded horizontal slant or a redrawn/rotated texture.
- **Asymmetric typhoon flanks & post-tropical decay.** Forward motion strengthens the dangerous flank (right in NH, left in SH) for both wind speed and spin-up tornado odds; weakening typhoons transition into broad rainy depressions.
- **Performance & partial-planet hygiene.** Precomputing Layer 1+2 on a coarse 2°–3° grid (~7k–16k cells) with year-bucketed discrete Layer 3 systems keeps 20 years of steered typhoon paths well under ~50 ms. Even while building full-planet first, use zero-flux boundary smoothing on the land/sea mask so 50%/30% maps avoid artificial rim monsoons when tuned later.

## Revised suggested order

1. **Offline full-planet test** (existing `.local/11g-typhoon/full-*.tsv`, plus a quick 50%/30% sanity check): Layer 1+2 seasonal pressure/wind with mountains and ocean currents, 10-day Layer 3 highs/lows/fronts/clouds, and 20-year Layer 4 steered typhoons + rainy-depression decay + runtime benchmark.
2. **Owner review** of maps, cloud/front sequences, and timings.
3. **Core wind field + daily colony presence + typhoons** (sustained/gust wind, wind-aligned overlays & rain texture/slant check, local cloud cues, directional wind turbines with soft penalty + toggle, wind-steered tornadoes, unified typhoon passage & decay).
4. **Moving fronts, highs/lows, and local winds** (replace circular `StormSchedule` fronts, temperature advection + Foehn/coastal flips, blocking-high calm spells).
5. **Joint recalibration, opt-in 1.1/2.0 settings switch, and API v2.**
6. **Weather technology addon** (TV-style synoptic chart with `H`/`L`, isobars, front lines and fog-of-war masking, plus HUD barometer and numeric forecasts).
