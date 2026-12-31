# 5D · Forecasts, warnings and the planet view

Plan written 30 December 2026 by Claude Code. Revised the same day with the owner's decisions. **5D-1 to 5D-4 are built and the owner approved the cloud look on 30 December. 5D-5 passed in the game on 30 December. The owner approved its pictures the same day.**

**Goal.** With the new weather on, everything a player reads before and during a colony describes the weather that colony will really get.

## Phase gate

Clear. 5C was reviewed through `61b8933`, including the supercell correction, and the owner said to start 5D. No open PRs. The owner's review of the 5C-5 screenshots was still marked as awaited, and is listed here as a status item.

Status only: 4E deferred to colony play, storm tornado to be seen in 5E, flood history after a reload in 6A, Japanese and Chinese text in 6B, wind, planet and tornado calibration in 6C, HUD mouse checks after the mod is finished. Memory, the single 674 ms tick and one 31 ms wind damage tick stay on watch.

## What is wrong today with the box ticked

Read from the code on 30 December, not observed in a new game run.

| Where | What the player gets | Why |
|---|---|---|
| Colony alerts | No typhoon warning and no early signs | [StormSwitches](../../src/Settings/StormSwitches.cs) turns 1.1 typhoons off while the new weather runs. Nothing replaces [TyphoonNotice](../../src/Game/TyphoonNotice.cs) |
| World map in play | No typhoons | [TyphoonWorldLayer](../../src/Game/TyphoonWorldLayer.cs) follows the same switch |
| Landing screen | **1.1 typhoons that will never happen** | The new weather starts only once the game is playing, so 1.1 still answers before landing |
| Weather tab | Rain, seasons and storms from 1.1, beside wind from the new model. No two-day outlook in play | Only the wind card was moved, in 4F |
| Wet and dry season letters | Dates and amounts from 1.1 | [SeasonNotice](../../src/Patches/SeasonNotice.cs) reads the 1.1 rain year |
| Site filters | 1.1 rain, storm and typhoon traits | [TileTraits](../../src/Filters/TileTraits.cs) uses the 1.1 rules |
| Other mods | Told that typhoons and regional storms are off, and given 1.1's storm climate | [LocalWeatherAPI](../../src/Api/LocalWeatherAPI.cs) follows the 1.1 switches |
| World map clouds | None | Moved here from 4D |

The Sky HUD already reads the new weather and needs no change.

## Rules

- With the box off, 1.1 stays exactly as it is.
- **One source.** Every display reads the same planet the colony uses. No separate rolls.
- **No weather technology yet** (owner, 30 December). Colonies know what they knew in 1.1: signs in the sky and sea 1.5 days ahead, then a warning 12 hours ahead. Longer and less certain forecasts belong to the Weather Tech add-on.
- **Warnings are right, as in 1.1.** They read the storm's real path. The [3D-1 forecast](3d1-forecasts.md), which can be wrong, is kept for the add-on and is not built here.
- Plain words, no percentages. Small and vanilla in style. The `WeatherSection` access rules still lock or hide each part for add-ons.
- Nothing is saved. Work goes on the loading screen or in the background, never in one frame.

## Stages

Claude Code takes 5D-1 to 5D-4 by default, since they are mostly wording and layout. Codex can take 5D-1 instead. Antigravity takes 5D-5, which is judged from pictures. Each step ends with a short handoff.

### 5D-1 · Typhoon signs and warnings

The most serious gap, so it comes first.

| Time before the typhoon's edge arrives | What the player sees |
|---|---|
| 36 h | 1.1's early signs: a red sunset and swells on the beach in the alert, and high cloud in the Sky HUD |
| 12 h | 1.1's critical alert, with strength and a countdown |
| During the storm | The Sky HUD, including the eye, as now |

- **The edge** arrives with the first hour of the storm's wind or its real rain, whichever comes first. A storm that brings gales is "strong" and any other is "weak".
- A storm that forms closer than this gives less notice, as in 1.1. In the saved storms 17% of arrivals had formed less than 36 hours earlier, and 1.5% less than 12.
- Reuse 1.1's alerts, text and sky rules, reading the new storms.
- **Cirrus ahead of a typhoon** (owner, 30 December). Thin streaks begin up to about 780 km beyond the edge. Spiral bands thicken 150 to 80 km out, and closer in they join into a high sheet. Like other high cloud it is seen by day, through gaps in lower cloud, and does not change light, rain or wind.
- **Cirrus is a hint, not proof** (owner, 30 December). Ordinary weather and typhoons that pass by bring it too, so the 12-hour warning is the first named one. Weather Tech is how players will tell them apart later. The alert therefore leaves cirrus out with the new weather, because it appears only for storms that do arrive. Swells and the red sunset still give those away, as in 1.1.
- Gales last about 12 hours in the middle case ([C2b](c2b-starting-strength.md)), close to 1.1's 18-hour storm but far more varied, so check that no advice promises a fixed length. The 63 hours in Gate C is out of date.

**Done when:** one targeted offline check shows the signs at 36 hours, the warning at 12, the shorter notice for a storm that forms nearby, and the same answer after a reload.

#### Results, 30 December 2026

- Code: [TyphoonApproach](../../src/Climate/TyphoonApproach.cs), [high cloud](../../src/Climate/AtmosphereStormWinds.cs), [TyphoonNotice](../../src/Game/TyphoonNotice.cs). Release build 0 warnings, 0 errors.
- [`typhoon-approach`](../../tests/Climate.Tests/TyphoonApproachChecks.cs) passed: first seen at 36 h, warned at 12, short notice for a storm that forms nearby, one warning when the outer rain pauses, the same after a rebuild, spiral bands mirrored in the south, and cirrus without a warning for a miss. Its first run failed because outer rain came well before the wind edge and hid the bands. The edge now counts rain too.
- One offline replay on one saved planet, 108 sites over 10 years with 660 arrivals (`.local/atmosphere/5d/approach`). Every arrival was found at its warning time.

| Daytime hours before arrival | High cloud visible | HUD shows clear sky |
|---|---|---|
| 1–12 h | 70% | 1% or less |
| 13–24 h | 68% | 3% |
| 25–36 h | 57% | 14% |

- In the other hours lower cloud covers it. Of all daytime hours when the HUD shows high cloud, only 15% come before an arrival.
- 27% of these arrivals had formed less than 36 h before and 10% less than 12 h, more than in the comparison colonies above.
- **Not seen in the game:** the alerts, red sunset and HUD icon under the new weather. 5D-5 covers them. With typhoons switched off, no warning is given, as for the other typhoon effects.

### 5D-2 · Typhoons on the world map and landing screen

- Draw the new storms and paths as 1.1 did: up to five days ahead from the ship before landing, and in play once a colony has been warned.
- Before landing, prepare the planet once in the background, share it with the wind card, and pass it to the game when the colony starts. Show a short "working it out" line until it is ready, never 1.1's storms.

**Done when:** the storm on the map, the alert and the colony's weather name the same storm. Preparation time and memory are recorded.

#### 5D-2 results, 30 December 2026

- **One planet.** [LandingPlanet](../../src/Game/LandingPlanet.cs) copies the world over several frames and works it out in the background. The wind card, map and landing text share it, and the starting game takes it over only if a fingerprint of every tile still matches. Otherwise the game works it out again. If the new weather cannot run on a planet, the landing screen shows 1.1's, as the game will.
- **Map.** [MapStorm](../../src/Game/MapStorm.cs) gives both weathers to the same drawing code. In play a storm appears at its 12-hour warning and is lost once it has passed and is farther off than it was then, as in 1.1.
- **Landing text** reads the selected site's own hours for the next five days. Until the planet is ready it says "Looking for typhoons…". Japanese and Chinese wait for 6B.
- **Circle.** Storms reach further on their poleward side, so the circle is shifted and sized to fit. Against 300 sites over one year on the saved planet, 1,385 of 1,491 typhoon hours lie inside it, and no hour inside it is without a typhoon. Of the 106 outside, 33 are more than 50 km out. Many of those mix ordinary rain with a trace of typhoon rain.
- **Cost, offline on one fast Mac:** planet 1.4–1.5 s in the background, 30 MiB kept while choosing a site, tile fingerprint 6 ms, paths of up to six storms 8 ms, first site 55 ms on click and less afterwards. The wind card now waits for the whole planet, so it appears a little later than before. Frame times in the game are not measured.
- **Checks:** Release build 0 warnings, 0 errors. `typhoon-approach` passed with the ship's list, the map and the alert naming the same storm and hour. No game launch. The look, the handover to a starting game and 1.1 with the box off are for 5D-5.
- **Decided by the owner, 30 December 2026: no 8-day rule in the new weather.** 1.1 removes any typhoon that would form after landing and reach the starting site within 8 days. The new weather has no such rule. Measured at the owner's request on the saved planet, 1,743 storms over 40 years (`.local/atmosphere/5d/grace`):

| Strongest wind anywhere in the storm | Storms that get there | Fastest | Middle |
|---|---|---|---|
| 43 m/s, Balanced starts to damage walls | 28% | 1.8 days | 2.2 days |
| 50 m/s, 20 HP an hour | 19% | 2.2 days | 3 days |
| 60 m/s | 9% | 3.2 days | 4 days |
| 70 m/s | 4% | 4.5 days | 5 days |
| 80 m/s, 96 HP an hour | 1% | 6 days | 6.8 days |

  At 40,000 land sites the earliest wind of 50 m/s came 3.2 days after the storm's birth and of 60 m/s 4.8 days. None had 70 m/s. At the worst site, the chance that a storm born after landing brings 43 m/s or more within 8 days is 0.9%. **Recommended: no 8-day rule.** One planet only, so check again on others in 6C.
- **Fixed after 5D-2:** the ship's map could have drawn a storm twice for a landing after the first year.

### 5D-3 · Weather tab, site choice and season letters

- Keep the present tab: chart, six cards and side by side comparison. It already follows the owner's proposal and mockup (now in `.local/archive`), whose aim is that no weather knowledge is needed. This step changes what the tab says, not its layout.
- Describe each site from several years of its own new weather: how often it rains, snowy months, thunderstorms, wet and dry seasons, and how often typhoons come. This is what helps a player choose a site, so it gets the most care in wording.
- Bring back the outlook through tomorrow, in words such as "Rain likely this evening". Typhoons appear in it only once the 12-hour warning is out.
- Season letters use the same yearly rain. Hide any 1.1 line that has no counterpart instead of showing it beside new values.
- Site filters: measure the cost of reading the new weather for a whole planet first. If it is too slow, hide the 1.1 storm filters while the box is ticked and ask the owner about the rest.
- Other mods: report the new weather's storms and typhoons as active, within API version 1. Storm climate says it has no answer instead of giving 1.1's.

**Done when:** the text at a wet coast, dry inland, monsoon and typhoon coast site agrees with the hours those colonies get.

#### 5D-3 results, 30 December 2026

- **One summary.** [SiteClimate](../../src/Climate/SiteClimate.cs) reads ten years of the site's own new weather, with the colony's temperature and storm rules. The chart, cards, Terrain line and season letters all use it. [SiteForecast](../../src/Game/SiteForecast.cs) works each site out once in the background, on the ship and in play. It says "Working out this site's weather…" until ready.
- **Cards:** rain, wetter and drier seasons in any part of the year, typhoons a year, then days a year with blizzards, thunderstorms, dust, dry lightning and snow, and the longest usual dry spell. Six show at most, in that order. Tips say when they come and how often a typhoon brings gales.
- **Chart:** day, night and yearly range come from the new weather. 1.1's day and night line, fog and "extra from storms" are hidden.
- **Outlook:** today and tomorrow for a colony, from its own hours. A typhoon is named only after its 12-hour warning. Before that its rain is just rain.
- **Season letters** follow the wetter half wherever it falls in the year. A cold half with less rain because it snows is not called dry.
- **Agreement:** at 15 sites (wet coast, dry inland, monsoon, temperate, typhoon coast) the tab's years 0–9 were compared with years 10–29. Rain in each quadrum was within 4 points of the time, typhoons within 0.7 a year, and snow days within 0.7. Thunderstorm days were 2.9 against 4.1 a year at worst. `.local/atmosphere/5d/tab`. Season temperatures there are the model's own, not the game's.
- **Cost:** about 35 ms a site, plus 0.2 s for the first. About 40 MiB is kept while choosing a site and released after each site in play. Frame times are not measured.
- **Site filters:** describing all 384,184 land tiles would take about 100 minutes on ten threads. All site filters are hidden while the box is ticked, because they use 1.1's rules.
- **Other mods:** storms and typhoons are reported as active. `TryGetStormClimate` returns false.
- **Checks:** Release build 0 warnings, 0 errors. `site-climate` passed. No game launch. Layout, wording in place, letters and 1.1 with the box off are for 5D-5. Japanese and Chinese wait for 6B.
- **Decided by the owner, 30 December 2026:** hide the remaining filters too, and return to them after the [wind review in 6C](../../IMPLEMENTATION_PLAN.md#planet-calibration-last).

### 5D-4 · Clouds on the world map

One cloud layer for the whole planet, with a separate rule for how much of it the player may see. Weather Tech can later open the rest through research without a second cloud system.

| Who | What they see |
|---|---|
| The ship, before landing | The whole planet |
| Colonists in space on a gravship, while they are there | The whole planet |
| A colony | Cloud within **230 km, about 7 tiles**, with a soft edge. Several colonies each show their own circle |
| Weather Tech, later | Wider, up to the whole planet, set through the mod's public API |

**Why 230 km.** Measured on the 20 saved years of storms at the 12 comparison colonies (340 arrivals):

| | Slow tenth | Middle | Fast tenth |
|---|---|---|---|
| Distance a typhoon travels in the 12 h before arriving | 125 km | **229 km** | 341 km |
| Distance to its edge 12 h before arriving | 105 km | **221 km** | 357 km |
| Distance to its edge 36 h before arriving | 296 km | 656 km | 1,027 km |

- These distances use the wind edge. Rain can arrive sooner.
- So for an average typhoon its edge enters the circle as the warning comes. The warning itself stays at 12 hours for every storm, and a warned typhoon is always drawn, so a fast one is never missing from the map.
- The owner's 80–150 km is right for low cloud. Sight depends on height: over flat ground, cloud at 1 km can be seen from about 110 km, at 2 km from 160 km and at 10–12 km from 360–390 km. 230 km falls between the low cloud and a typhoon's high cloud, and one radius keeps the map simple.
- A tile is about 32 km across on a full-size planet (590,492 tiles).

How it is built:

- Measure cost first. Work out a grid about once a game hour, a slice per frame, only while the map is open, and fade between two hourly pictures. A colony circle is only about 4° wide, so a coarse planet grid would look blurred there. Compare one fine grid with a coarse one plus a fine patch around each colony.
- Draw wide cloud from the same highs, lows, fronts and typhoons as each colony's sky, under the owner's [one sky rule](4d-clouds-shadows.md#one-sky-for-the-planet-and-the-colony). Small local clouds stay off the map.
- RimWorld's own cloud layer fades out when the surface is selected and uses a fixed picture, so this needs a layer of its own.

**Done when:** an offline comparison with `CloudTypes` at several colonies follows the one sky rule, and the owner approves the look. If the cost is too high, stop and bring the figures to the owner.

#### 5D-4 results, 30 December 2026

- **What is drawn:** [PlanetClouds](../../src/Climate/PlanetClouds.cs) reads wide cloud with the colony's own sky rule (`SiteSky.Wide`) on a 1.25° grid, and adds each typhoon with its eye and spiral arms. [WorldCloudLayer](../../src/Game/WorldCloudLayer.cs) shows it.
- **Who sees it:** as in the table above. The game's own fixed clouds step aside when the whole real sky is shown. Other mods set the sight through [`CloudSightKm`](../API.md#cloudsightkm).
- **Cost:** one picture per game hour, worked out in the background and only while the map is open. In the game the first whole planet took 469 and 897 ms in two runs, and a colony circle 40 to 79 ms. Putting a picture on screen took 5 to 16 ms on the main thread, so a frame can be dropped once per game hour. The middle frame was 16.7 ms with clouds on and with them hidden. The slowest was about 34 ms both ways.
- **One sky rule:** 40 sites in five climates over 180 hours. When a colony has a wide sheet, its own circle shows it 95 to 100% of the time and the ship's picture 90 to 99%, measured before the picture's final light blur. Open skies agree 98 to 100%, and typhoon rain 100% in 104 hours. The ship is lower because its cloud edges are bent by up to a degree, to hide the straight edges of the wind grid, and thin out over a few degrees.
- **Colony weather is unchanged:** splitting the shared rules left 60 sites over two years identical.
- **Checks:** release build clean, `planet-clouds` passed, `world-clouds.feature` 1/1 windowed (`pickle-yz1zh0km` with the final look).
- **Fixed after the first look** (`pickle-krsinjj8`): the colony's circle looked like a glass bubble, sheets had straight edges, and cloud covered settlements and storm marks.
- **Softer edges, at the owner's request:** the hard line came from the game's lit map shader, which drops everything less than a tenth solid. The mod now brings its own [cloud shader](../../Mod/1.7/Shaders/LocalWeatherClouds.frag.glsl) with the same day and night and no such limit, and falls back to the game's if it is missing. Also, sheets on the ship's map thin out a little at their edges, and the picture is blurred by about a quarter of a degree. A first version with twice the blur looked too soft to the owner. The colony's circle fades over its outer two thirds. Clear sky is stored white, since black drew a dark rim around each cloud. Storms below about 38 m/s are wound less tightly, so weak ones look like loose cloud.
- **What the shapes mean:** where cloud lies, how much there is and its level come from the weather. The outlines are a fixed pattern. Low and rain cloud is drawn as thick white banks, middle cloud as thinner patches, high cloud as faint streaks, and typhoons as spirals. The ten named types are not told apart, and small heaps and local showers are left off.
- **How many typhoons at once:** 20 years of the saved planet have 44 births a year, 20 of them reaching 33 m/s, and a typical life of 5 days. On average 4 are alive, 2.9 of them at 17 m/s or more and 1.2 at 33 or more. In the busiest quarter that rises to 6.3, and the most was 14. This follows from fitting a year of storms into 60 days, as [recorded in 3E](3e-earth.md). The rate is unchanged and stays with the 6C calibration.
- **Limits:** one planet and one Mac. The gravship view was tested by raising the sight to the whole planet, not by flying one. Several colonies at once and the hourly fade were not watched. At night the clouds are drawn dim blue.
- **Test setup:** the project folder was renamed, so the `PlanetsmithLocalWeather` link in the game's outer `Mods` folder points nowhere. The game reads `RimWorld.app/Mods`, which was empty, and loaded the Workshop copy instead. All runs used a temporary `LocalWeather` link there to this checkout's `Mod` folder, removed afterwards.

### 5D-5 · One combined windowed check (Claude Code, at the owner's request)

One run covers the landing screen, a typhoon from first signs to passing, the Weather tab, the clouds and 1.1 with the box off. Record tick, frame and loading cost. Send raw pictures or clips to the owner before 5E.

#### 5D-5 results, 30 December 2026

`forecast-5d5.feature` passed 1/1 windowed (`pickle-ld47txy0`, and `pickle-9w7awl4b` before the layout fix). Two earlier runs stopped in the test's own site search and showed nothing about the mod. Raw pictures are in the ignored `.local/atmosphere/5d/final/`.

One strong typhoon was followed on one planet, at a coast at 29°S:

- **Ship:** the landing text named the typhoon 56 hours ahead. After landing, the colony's typhoon had the same identity, strength and arrival tick.
- **Signs:** nothing before 36 hours, then swells, and a red sunset once. The alert never named cirrus. High cloud led the sky in 45 of 51 daylight quarter hours.
- **Warning:** at exactly 12 hours, for the same storm. The world map mark and the Weather tab outlook agreed. It ended on arrival and did not return after the storm passed, 55 hours later. The strongest local wind was 18 m/s.
- **Weather tab:** four unlike sites, all readable. **Fixed:** an empty strip under the chart, where 1.1 explains its storm extras, pushed the last cards out of view.
- **Season letter:** the dry season letter came in the twelfth opposite the site's own wet half.
- **Box off:** 1.1's tab, outlook and text returned on the ship and in the colony, with no new clouds. Box on again gave the same storm and arrival.
- **No errors were logged.**

| Cost | Result |
|---|---|
| Frames: landing screen, world map with tab, colony in the typhoon | middle 16.7 ms, slowest 33–34 ms |
| Whole game tick, new weather | middle 0.19 ms, slowest 13.8 ms, no higher in the storm |
| Whole game tick, 1.1 later in the same colony | middle 0.05 ms, slowest 33.2 ms |
| Starting a game with the ship's planet | 18 ms copy, 275 ms work |
| Working the planet out again | 826 ms (first passing run) |

The two tick rows are not a controlled comparison, because they were timed at different moments of the same colony. The new weather's extra 0.14 ms is a figure to watch in 5E.

**Not seen:** an eye or a damaging wind in this run (5C-5 covers them), a pinned comparison, a real gravship view, several colonies at once, the hourly cloud fade and hover text. At night the colony's cloud circle shows as a dim blue haze.

**Zoom, owner request, 30 December:** clouds thin out steadily as the camera comes closer, from 95% solid from halfway out to 25% at the closest view. Before, they stopped at 60%. The same fade applies to a colony's circle. `cloud-zoom.feature` 1/1 windowed (`pickle-89dfmv9i`), pictures `zoom-*.png`.

## Testing

Each stage gets a Release build and at most one targeted offline check. The only planned game launch is 5D-5, plus one look check in 5D-4. No full suite.

## Owner decisions

1. **Warning times, decided 30 December:** signs at 1.5 days, warning at 12 hours from the typhoon's edge, as in 1.1.
2. **Clouds, decided 30 December:** a colony sees only its surroundings. The layer covers the whole planet so that Weather Tech can open it. The ship and a gravship in space see all of it. The radius is 230 km, proposed on 30 December without objection.
3. **Order:** as written, unless the owner prefers the Weather tab first.
