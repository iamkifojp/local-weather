# Local Weather — implementation plan

**Planning baseline · 13 December 2026 · RimWorld 1.7 first**

The first playable milestone is a pair of tropical colonies with the same biome and similar annual rainfall. At landing, the player can see which site concentrates rain in summer. After landing, the difference shows up in the game's weather, fire risk and, when enabled, rain-fed irrigation. A faction mod can ask about either tile without generating a map.

This is the working plan for Claude, Antigravity and Codex. Task status is recorded in §5. The original concept is in Git (`git show d15f8f7:planetsmith_local_weather_design_proposal.md`). That file now holds the [Workshop presentation proposal](docs/archive/planetsmith_local_weather_design_proposal.md), by owner decision on 14 December 2026. The [review](docs/archive/design_review.md) explains the changes and the [experiment](weather_sanity.py) supplies a reproducible starting point. Numerical values below are trial settings and release targets, subject to playtesting.

## Contents

> **25 December 2026 · 1.1.0 published.** [Phase 1 · Offline atmospheric research](#atmosphere-phase-1) is planned. **Next is [1A · Antigravity](#atmosphere-1a)**, awaiting the owner's launch. [Phases 2–6](#atmosphere-roadmap) are roadmap only.

> **Historical status (20 December 2026)** Tasks 01–09, [Task 10 (Wind)](#task-10--regional-wind-completed), and [Task 12 (Forecast & Weather Tab)](#task-12--landing-forecast-rain-estimates-and-weather-tab-completed) are complete. **Also complete:** [Task 11 · Storms and temperature incidents](#task-11--storms-and-temperature-incidents-completed) — [11d and Gate C accepted](#gate-c-approved), [11e measured](#measured-11e), [11f reviewed](#review-11f), [Gate D approved](#gate-d-storms), 11g-1 reviewed and revised, [catch-up checks passed](#catch-up-before-11g2), [11g-2 measured](#typhoons-11g2) and [Gate E approved](#gate-e-storms), [reviewed by Antigravity](#review-11g2), [fixed](#fixes-11g2), [11g-3 measured](#hazards-11g3), [reviewed](#review-11g3), [fixes accepted](#close-11g3) (now [1–10 typhoon tornadoes](#typhoon-count-11g3), closed by the owner), [11h whiskers settled & tuning frozen at `8abd203`](#freeze-11h), and [11h held-out runs](#confirm-11h) with [five review corrections recorded](#fixes-11h). [Gate F approved](#gate-f-storms). [Wildlife filter added](#wildlife-temperature). [11i-1 reviewed](#review-11i1) and [corrected](#fixes-11i1). [11i-2 reviewed and fixed](#review-11i2). **[11j audit](#audit-11j) [reviewed](#review-11j) and [corrected](#fixes-11j)**, with [Gates G and H approved](#gate-h-storms). [Live checks originally deferred](#deferred-confirmation), now [partly complete](#deferred-live-4d8d81e), with [one test failure accepted](#passage-accepted). **Filter support:** [Rim Embark and Landing Tile Filter built and checked in game](#filters-built), [reviewed by Antigravity](#review-filters) and [corrected](#fixes-filters). More filter mods [wait for player requests](#filters-on-request). Next is [Task 13 · Translation and final release](#task-13--translation-and-final-release-pending).

### Core specification (§1–§9)
- [1. Ownership and scope](#1-ownership-and-scope)
- [2. Settlement generation and Location Matters](#2-settlement-generation-and-location-matters)
- [3. Build and project layout](#3-build-and-project-layout)
- [4. Data flow and public contract](#4-data-flow-and-public-contract)
- [5. Delivery sequence](#5-delivery-sequence)
- [6. Calculation and hook details](#6-calculation-and-hook-details)
- [7. Player controls](#7-player-controls)
- [8. Evidence required for release](#8-evidence-required-for-release)
- [9. Working across coding tools](#9-working-across-coding-tools)

### Implementation log by task
- [Tasks 01–09 · Foundation, weather, temperature, API and release gate (Completed)](#tasks-0109--foundation-weather-temperature-api-and-release-gate-completed)
  - [Task 01](#task-01--passed--13-december-2026--codex) · [Task 02](#task-02--passed--13-december-2026--codex) · [Task 03](#task-03--passed--13-december-2026--antigravity) · [Task 04](#task-04--passed--13-december-2026--claude) · [Task 05](#task-05--passed--13-december-2026--claude) · [Task 06](#task-06--passed--13-december-2026--antigravity) · [Task 07](#task-07--passed--13-december-2026--claude) · [Task 08](#task-08--passed--14-december-2026--codex) · [Task 09 & R1–R6](#task-09--passed--14-december-2026--antigravity)
- [Task 10 · Regional wind (Completed — Gate E accepted)](#task-10--regional-wind-completed)
  - [Prototype & Aspct guidance](#task-10--wind-prototype) · [Roadmap](#task-10-wind-roadmap) · [Gate A](#gate-a--owner-decisions--16-december-2026) · [Gate B](#gate-b--decided--17-december-2026--owner) · [Gate C](#gate-c--decided--17-december-2026--owner) · [Gate D](#gate-d--passed--17-december-2026--owner) · [Gate E](#gate-e--accepted--18-december-2026--owner) · [Wind roadmap review](#wind-roadmap-review--16-december-2026--claude)
- [Task 11 · Storms and temperature incidents (Completed)](#task-11--storms-and-temperature-incidents-completed)
  - [Storm roadmap](#task-11-storm-roadmap) · [Owner decisions](#task-11-review-and-owner-decisions) · [11a & Gate A approved](#gate-a-approved) · [11b & Gate B approved](#gate-b-approved) · [11c accepted](#storm-schedule-accepted) · [11d & Gate C approved](#gate-c-approved) · [11e measured](#measured-11e)
- [Task 12 · Landing forecast, rain estimates and Weather tab (Completed)](#task-12--landing-forecast-rain-estimates-and-weather-tab-completed)
  - [Task 12a](#task-12a--passed-awaiting-owner-review--15-december-2026--codex) · [Task 12b (parts 1–3 & Anomaly)](#task-12b-part-1--rain-calculation--15-december-2026--codex) · [Task 12c · Weather tab](#task-12c--weather-tab--16-december-2026--codex) · [Task 12c.1 · Climograph](#task-12c1--climograph) · [Design proposal & build briefs](#addendum--landing-forecast-proposal-14-december-2026)
- [Task 13 · Translation and final release (Pending)](#task-13--translation-and-final-release-pending)

### Reference appendices
- [Appendix A · Dependency and mod compatibility notes](#appendix-a--dependency-and-mod-compatibility-notes)
- [Appendix B · Early baseline reviews (13 December 2026)](#appendix-b--early-baseline-reviews-13-december-2026)

## 1. Ownership and scope

<a id="mod-name"></a>
**Name, owner decision, 20 December 2026.** The mod is called **Local Weather**. Its description opens with “An addon mod for Planetsmith”. This keeps the name usable if players want the weather without Planetsmith and a standalone version is explored later. No standalone work is planned now, and Planetsmith stays a required dependency.

- **Package ID, changed the same day:** `iamkifojp.localweather`, before the public release, because a later change would break mod lists and other mods that refer to it. It was `iamkifojp.planetsmithlocalweather`. Anyone with a hidden test build must turn the mod on again, and older test saves list the old ID.
- **Folder and repository, renamed the same day:** `local-weather`, at [iamkifojp/local-weather](https://github.com/iamkifojp/local-weather).
- **Checked:** all four projects build with 0 warnings, and [smoke.feature](Mod/Pickle/Features/smoke.feature) passed 1/1 windowed on Core ([`pickle-afh39gru`](.local/test-runs/pickle-afh39gru/pickle-reports/summary.json)).
- **Unchanged:** code names, the `LocalWeather_` text keys, settings, the [API](docs/API.md) and the Workshop item. Older records and saved test evidence keep the old names. Before rerunning an old local profile outside `.local/gamedata*`, update the ID in its `ModsConfig.xml`.
- **On Steam:** an upload updates the title but not the description, which RimWorld sends only when an item is first created. The owner pastes the new description by hand. The presentation proposals still use the old name in their Workshop text and preview banner.

| Owner | Decisions |
|---|---|
| Planetsmith | Planet generation, biome scoring, annual temperature and rainfall, climate fields and seasonal amplitude |
| Local Weather | Translate those fields into local tendencies, adjust eligible weather odds and optionally daily temperature swings, describe effects and expose read-only observations |
| RimWorld | Weather eligibility, random selection, duration, transitions, fires, incidents, health and tile validity |
| Settlement and faction mods | Where factions settle, what they value, wealth, defenses, raids and settlement layouts |
| Water, farming and heat mods | Soil moisture, irrigation, water collection, thirst, ventilation, indoor temperatures and health effects |

No biome reassignment, edits to shared Defs, extra planetary grids, per-pawn or per-cell loops, new saved weather state or background world simulation. Use normal mod settings for preferences. Leave existing weather and its remaining duration alone when toggling features. Never use the private Atmosphere Overhaul project as a code source.

**Task 11 temperature exception, owner approved.** RimWorld selects and times heat waves, cold snaps and volcanic winters. Local Weather replaces their fixed offsets with a magnitude derived from local climate, always clearly beyond the ordinary extremes of the season in which the incident can occur, and shows the result in the Weather tab. No survivability guarantee. See the [owner decisions](#temperature-incidents-review) and the [follow-up](#temperature-incidents-scope).

**First release.** Ship accepted weather, temperature, forecast, wind and the full [Task 11 scope](#task-11-review-and-owner-decisions) together after filters and Task 13. No 1.6 claim without a separate build and test pass. Separate settlement integration depends on demand and a suitable extension point.

**Task 11 exceptions approved on 18 December 2026.** During scheduled episodes Local Weather selects eligible weather and duration. Outside them RimWorld retains control. Only enabled typhoons may require new save state. Serious rain episodes may start Odyssey's own river flood on river maps, and its season may follow the region ([owner decision](#storm-flood-trigger-decision)). The owner also approved a constrained vanilla tornado trial inside typhoons. Preserve all other boundaries above.

## 2. Settlement generation and Location Matters

Three decisions occur at different times.

1. **Create the terrain.** In Planetsmith commit `63a723e`, `src/Generation/PlanetsmithGeneration.cs` runs BiomePass before storing the climate cache and marking seasons. A caller asking during generation may be too early. Return unavailable immediately, never create a world or run a pass to satisfy a query. Verify the first usable point during faction generation in a diagnostic build.
2. **Place a base.** In Job Posting's `Decompiled/RimWorld.Planet/TileFinder.cs`, RandomSettlementTileFor samples candidate tiles, considers biome eligibility and settlementSelectionWeight, optionally applies a faction's minimum temperature curve, and checks validity. The same path serves player starts, roads and ancient sites. The installed Location Matters (`BlackPhoenix.locationmatters`, Workshop 3840582600) applies configurable biome weights in `Source/BiomeWeights.cs`. Leave all these weights, validators and calls untouched.
3. **Value a base.** Location Matters `Source/Desirability.cs` uses twelve seasonal averages, the annual mean, temperature extremes by month, rainfall and terrain. Its LocationMattersWorldComponent uses desirability for settlement levels. Vanilla GenTemperature's monthly averages and minimum sample the seasonal curve. Our daily swing should leave those values unchanged. A site may have higher nocturnal frost exposure without losing a point of desirability. Explain that distinction in the preview.

**Integration decision.** Offer stable climate facts, with no single settlement suitability score. An agricultural faction may prefer even rainfall, while another might welcome a predictable wet season. For two otherwise identical sites with 2,000 mm/year and default tuning, strengths 0 and 0.75 give monsoon shares 0 and 0.525. A consumer can distinguish them without scoring annual rainfall twice. Location Matters will not automatically consume the new fields.

**Future adapter experiment.** Only pursue if a consumer can accept extra factors safely. Prefer its own extension point or an upstream contribution. Prototype a read-only breakdown first. For an explicitly enabled new-world placement experiment, modify positive NPC candidate weights only, with faction-defined preferences and a provisional 0.9–1.1 multiplier. Preserve zeroes, null factions, player starts and validators. Never move existing bases or change prosperity, raids or loot implicitly. Skip when data is absent or another placement system owns the choice. If implementation needs a global TileFinder replacement or compiler-generated lambda patch, stop at the API. [Faction choose biomes](https://steamcommunity.com/workshop/filedetails/?id=3556493424&l=english) is another example of user-defined faction preferences. Confirm version support before testing.

## 3. Build and project layout

Reference baseline checked locally — RimWorld 1.7.5028 rev893, Planetsmith 2.0.1, Dubs Bad Hygiene 3.2.3260 and the installed Location Matters source. Recheck assembly signatures before patching. The decompiled reference may diverge from the installed build.

- Target `net10.0` like Planetsmith 1.7. This Mac has SDK 11.0.100 and a cached Microsoft.NETCore.App.Ref 10.0.15 package. The default dotnet host lists only runtime 11.0.0. Verify restore and compilation separately. Run pure tests on an available compatible target and use a .NET 10 runtime for exact-target tests. Verify the mod inside RimWorld before release. For 1.6, Planetsmith freezes at 1.3.0. Do not share the 1.7 binary.
- Resolve paths through overridable MSBuild properties. On this Mac, under Steam's steamapps, use `common/RimWorld/RimWorld.app/Contents/MacOS` for Assembly-CSharp, UnityStubs and Waylith, and `workshop/content/294100/2009463077/1.7/Assemblies` for 0Harmony. Reference `../planetsmith/Mod/1.7/Assemblies/Planetsmith.dll` as a binary. All references have Private=false. Do not build into either reference checkout.
- Declare Harmony and aspctt.planetsmith as required dependencies and load after them. No direct DBH or Location Matters references. Choose a unique package and Harmony ID before first public build. Confirm licensing and attribution before distribution. Use original code and ship no vendor binaries or decompiled source.

Proposed paths, created incrementally by the tasks below.

| Path | Responsibility |
|---|---|
| Mod/About, Mod/1.7/Assemblies, Mod/Languages/English/Keyed | Metadata, release DLL and translated labels |
| src/LocalWeather.csproj, src/Bootstrap | Build and feature-specific patch discovery |
| src/Climate | Pure calculations with scalar inputs, no game objects |
| src/Game | Cache reader, weather classification, phase, map guards |
| src/Api | Versioned public snapshots and capability queries |
| src/Patches | Thin game hooks, one file per feature |
| src/Settings, src/UI | Preferences, tile readout, dev inspector |
| tests/Climate.Tests, tests/ConsumerSmoke | Pure unit tests and independent API consumer |
| docs/API.md, docs/COMPATIBILITY.md, docs/TEST_RESULTS.md | Consumer examples, tested versions, reproduction evidence |

## 4. Data flow and public contract

Use one calculation path for tile preview, live patches, API and diagnostics. Resolve inputs through a narrow adapter to Planetsmith. Keep Planetsmith arrays internal and read-only. Avoid copying arrays or retaining references across world changes.

| Proposed public entry on LocalWeatherAPI v1 | Meaning |
|---|---|
| TryGetTileClimate(PlanetTile, out TileClimate) | Map-free, constant-time geographic query. Annual rainfall in mm/year, annual mean °C, continentality, aridity ratio, rain shadow, signed coastal anomaly, drainage index, tuned monsoon share and availability flags |
| TryGetSeason(PlanetTile, int absTick, out SeasonSample) | Local summer phase −1 to +1, potential rainfall bias and phase availability at a specified time |
| TryGetConditions(Map, out Conditions) | Observed outdoor °C, current weather identity, interpolated vanilla RainRate and SnowRate, game wind speed and sample tick |
| TryGetModifiers(Map, WeatherDef, out Modifiers) | Our current intended weather and diurnal factors, enabled/bypassed flags and reason. Never call the patched weight calculator here |
| ApiVersion, Capabilities | Stable major version, supported features and which are active. Add optional capabilities without changing v1 meanings |

- Provide immutable value snapshots and named units. Keep raw RainRate and SnowRate separate. Both can be positive in snow or transitions. No conversion to physical mm/hour. Aridity can exceed one. Never use zero to signal missing data. Use Try methods plus per-field flags for partial results. No normal query logs or RNG draws.
- Validate active world, tile.Valid, layer and root surface, cache validity, each required field, bounds and finiteness. Skip pocket maps for map features. Never require Find.CurrentMap for a tile query. Do not block geographic data on PlanetsmithSeasons.IsActive. Check the active seasons separately for seasonal effects. If generation timing is uncertain, return unavailable and let callers retry later. Never cache a failed result permanently.
- Keep annual traits independent of current weather, player difficulty and elapsed time. Derive expensive Köppen summaries only on explicit inspection if needed. Avoid twelve monthly samples per candidate. Represent biome identity separately from predicted weather. API-only mode returns data and neutral applied factors.
- Make game-object queries main-thread only. Document safe load timing, optional dependency discovery, a one-time cached binding example and how consumers handle missing or mismatched versions. Test a consumer with Local Weather present and absent. Avoid per-query reflection, event subscriptions and hard dependencies on other submods.
- Later add a separate wind sample with prevailing direction, coordinate convention and speed in game units. Label estimated moisture and evaporation as dimensionless indices until validated. Do not advertise measured relative humidity, forecast accuracy or wind chill from game units.

## 5. Delivery sequence

<a id="atmosphere-phase-1"></a>
### Phase 1 · Offline atmospheric research

**Owner direction · 25 December 2026.** Establish a basic wind model on Planetsmith worlds, then evaluate the same model on Real Earth. The [design proposal](docs/DYNAMIC_WIND_PROPOSAL.md) explains the five layers and three heights. This section governs assignments and sequencing. Phase 1 covers planetary and seasonal circulation only. Pressure and directional flow are in scope for offline research. The released 1.1 rules stay intact.

**Entry check · 25 December 2026.** Tasks 01–13 through the verified 1.1.0 release, preview and design reviews through `5b2be47` have no outstanding blockers. Main matched origin, with no open PRs, listed Actions runs or head check runs. The owner cleared 1.1.x polish. Windows verification and forecasts for storms suppressed by other mods remain owner-approved carryovers. The [two-colony passage](#passage-accepted) remains an accepted test limitation. ForestRainCounts was skipped as unrelated. No earlier checks are reopened.

| Stage | Default turn | Needs | Status and output |
|---|---|---|---|
| [1A](#atmosphere-1a) | Antigravity | Entry check | Ready, unstarted · reproducible Planetsmith baseline |
| [1B](#atmosphere-1b) | Codex | 1A | Waiting · offline Real Earth reader and input comparison |
| [1C](#atmosphere-1c) | Claude Code | 1B | Waiting · unchanged Earth run, reference maps and errors |
| [1D](#atmosphere-1d) | Antigravity | 1C | Waiting · terrain and ocean experiments, frozen candidate |
| [1E](#atmosphere-1e) | Codex | 1D | Waiting · determinism, cost and independent confirmation |

#### Working agreement and evidence

- Use `main`, one writer and a fresh session on rotation. At every transition check earlier work against §5, code, Git and available PRs/checks. Report blockers and status-only items separately. Wait for owner approval on open gate items before edits. Review the previous diff against its exit criteria. Follow AGENTS.md for scoped fixes and substitutions.
- Keep reproducible offline tools under `tools/atmosphere/`, concise evidence and commands under `docs/atmosphere/`, and generated data, maps and timings under ignored `.local/atmosphere/<stage>/`. Keep reference checkouts and installed mods read-only. No runtime patches, game launches, new world generation, full suites or release work. Use existing exports. Follow the project calibration policy if inputs prove insufficient.
- **Input contract.** A reader supplies source and world ID, tile ID, longitude and latitude in degrees, land/water mask, elevation in metres, seasonal temperatures in °C and available climate fields. Document hemisphere conventions, native units, conversions, sentinels and whether each field is supplied, estimated or unavailable. Keep provider-specific code outside the wind calculation.
- **Output contract.** For a world, configuration, date and location return relative pressure, eastward and northward wind components at surface, lower and upper heights, speed and source bearing. Label relative units. Direction is undefined in calm air. Include grid, date, source, model revision and settings in the run manifest. A second reader must work without changing the calculation.
- Record input hashes, exact commands and environment, parameters, output locations, measurements, failures, skips and limitations. Compare like dates, masks and grids. State tolerances and reference regions before measuring. Document negative results. At handoff update this table, append a dated 3–5 line note in §9, record passed implementation milestones in CHANGELOG.md and commit scoped work. Follow repository push rules.

<a id="atmosphere-1a"></a>
#### 1A · Antigravity · Basic pressure and wind

**Start here.** Review the planning diff and [three-height experiment](docs/DYNAMIC_WIND_PROPOSAL.md#three-heights-for-the-offline-experiments). Inspect the full-world header and the export conventions before interpreting temperature, elevation, ocean or missing values. Start with `.local/11g-typhoon/full-local-weather-11-dev.tsv` (590,492 tiles). Its `earth30` and `earth40` siblings are procedural variants. Reserve **all** `parity-beta` variants, including `warm4`, for 1E. Exclude spot summaries and partial worlds from tuning.

1. Inventory the tile columns and north/south storm-track headers. Recover prevailing direction using Planetsmith's WindModel convention. Derive the baseline from belt position, land/sea temperature contrasts and elevation. Document absent monsoon strength and coastal anomaly. Do not infer a wind vector from the `east` column alone.
2. Specify the equations, signs, grid resolution, seasonal interpolation and drag. Start with a smooth pressure field and a damped response to its gradient and planetary rotation. Check that the imposed belts do not enter twice. Handle the equator, poles and longitude wrap explicitly. Leave detailed ridge deflection and current warmth for 1D.
3. Sample four evenly spaced dates in a 60-day year, identifying hemisphere and seasonal phase. Compare a shared-flow control with three related height fields. Produce matched still maps of terrain, land/sea temperature, prevailing flow, pressure and wind, plus a small table of representative coastal, inland, mountain and ocean samples.

**Exit.** Reproducible command and manifest, unique tile counts and missing-data summary, finite pressure and vector components on every valid sample, no unexplained seam jumps or reversals, and wind direction compared with prevailing belts in both hemispheres. Explain seasonal changes, calm cases and differences between heights. Freeze the revision and configuration for 1B–1C. No Real Earth fitting, travelling fronts or cyclone work.

<a id="atmosphere-1b"></a>
#### 1B · Codex · Real Earth input adapter

Review the frozen baseline. Read the installed [Real Earth (Worldbuilder) preset](docs/DYNAMIC_WIND_PROPOSAL.md#real-earth-worldbuilder-compatibility) offline. Inspect its generator and licences. Decode terrain, seasonal and daily amplitudes using documented units. Confirm coordinate orientation and tile indexing against known land, sea and mountain locations. Equal tile counts alone are insufficient.

Map the fields into the 1A contract. Specify estimates for missing wind belts and storm-track inputs, with uncertainty. Keep measured climate separate from predictors used to score the model. Treat latitude-based ocean air temperature as a proxy. Do not apply another daily temperature multiplier or copy third-party datasets into Git.

**Exit.** Reconcile all 590,492 tile IDs and array lengths, report valid and missing counts per field, show coordinate spot checks and supply a reproducible conversion command and provenance table. Confirm that 1A's equations and settings are unchanged. Flag any unresolved alignment or required input gap before 1C.

<a id="atmosphere-1c"></a>
#### 1C · Claude Code · Earth comparison

Run the frozen 1A calculation on 1B inputs before tuning. Align the four seasonal samples with independent seasonal observations. Record dataset, years, geographic coverage, height or pressure level and averaging method. Identify unmatched heights explicitly. Use common map scales, direction conventions and masks.

Begin with Japan's summer and winter winds. Include Indian monsoon reversal, midlatitude westerlies, tropical trades and southern hemisphere controls. Tabulate regional direction error using the shortest angular distance, calm exclusions and seasonal changes. Compare pressure patterns and relative speeds where units allow. Contrast the shared-flow control with all three heights.

**Exit.** Deliver paired model/reference maps, regional error table, input limitations and an explanation of where each height helps or fails. Separate reader errors from model errors. Preserve the unchanged run for 1D. No Japan-specific tuning.

<a id="atmosphere-1d"></a>
#### 1D · Antigravity · Mountains and ocean warmth

Review 1C discrepancies. Compare four configurations on identical Earth and development-world inputs, with both effects off, terrain only, ocean warmth only and both together. Distinguish broad ridge deflection and shelter from colony-scale winds. Check windward and leeward samples in Taiwan, the Rockies and New Zealand.

Compare a persistent offshore thermal influence with independent sea-surface temperatures near Japan, the North Atlantic, California and the Atacama. Use geography and circulation to infer warm and cool routes. Avoid counting Planetsmith's existing coastal adjustments twice. Leave deep-ocean simulation and cyclone tracks outside this stage.

**Exit.** Show maps and regional changes relative to 1C and 1A, including regressions and controls. Explain which effects to keep, revise or drop. Freeze a candidate, comparison measures and acceptance tolerances before opening the reserved seed family.

<a id="atmosphere-1e"></a>
#### 1E · Codex · Confirmation and cost

Compare the original and frozen candidate on the reserved full `parity-beta` family, reporting variants as related cases. Apply the predeclared 1D criteria. Do not tune on confirmation results. Check repeated queries, reversed tile order, switching worlds and seasonal wrap. Compare numeric outputs within declared tolerances and isolate any differences.

Measure cold preparation, warmed sample cost, memory, allocations and batch cost for representative landing queries. Record machine, sample count, median and tail timings. Separate input decoding, calculation and rendering. Estimate the cost for the 20-year outlook with explicit assumptions. Actual steered-track timing belongs to Phase 3. The proposed 50 ms is unverified.

**Exit and Gate A.** Provide a reproducible comparison, cost table, unresolved risks and recommendation for each height and geographical effect. Present the owner with seasonal maps, Earth errors and reserved-world results. Record approval, requested revision or deferral before planning Phase 2 in detail.

<a id="atmosphere-roadmap"></a>
### Phases 2–6 · Roadmap only

These assignments preserve the agreed rotation. Each phase needs a detailed plan and earlier-phase check before work begins.

| Phase | Stages in order | Owner gate |
|---|---|---|
| 2 · Everyday weather | **2A Claude Code** cloud development and signs · **2B Antigravity** pressure systems, air masses and fronts · **2C Codex** temperature advection, moisture and precipitation · **2D Claude Code** ten-day sequences and educational HUD mockups · **2E Antigravity** visual and geographical review | B · Variety, coherence and readability |
| 3 · Tropical systems | **3A Codex** wind-steered tracks and ocean interaction · **3B Claude Code** circulation, eye and post-tropical decay · **3C Antigravity** 20-year tracks and Earth comparison · **3D Codex** passage timing, rain, floods and performance | C · Storm behaviour and cost |
| 4 · RimWorld integration | **4A Claude Code** runtime field and interfaces · **4B Antigravity** regional and local winds · **4C Codex** hybrid authority, vanilla protections and storyteller · **4D Claude Code** clouds, shadows and directional effects · **4E Antigravity** visual and readability review · **4F Codex** turbines, gusts and power balance | D · Colony gameplay |
| 5 · Player experience | **5A Claude Code** HUD, tooltips and field guide · **5B Antigravity** accessibility and shadow review · **5C Codex** fronts, typhoons and tornado integration · **5D Claude Code** presentation, warnings and forecast consistency · **5E Antigravity** gameplay and visual coherence | E · Player experience |
| 6 · Compatibility and release | **6A Codex** save tags, migration, fallback and API · **6B Claude Code** settings, upgrade UI and localization · **6C Antigravity** calibration across worlds · **6D Codex** performance, compatibility and release verification · **6E Claude Code** Workshop text and art · **6F Antigravity** final visual review · **6G Codex** packaging and handoff | F · Owner approves and uploads |

Live Real Earth compatibility, weather technology, modded turbines and [standalone](#standalone-hold) remain separate decisions. Planetsmith stays required.

### 1.1 release history

Each row is a handoff unit. Complete prerequisites and record evidence before starting dependent work. Initial status for every task is **open**.

| ID | Needs | Work and acceptance check |
|---|---|---|
| 01 | — | **Passed, 13 December 2026 · Codex.** Built the empty 1.7 mod and verified one initialization message, zero startup errors and no bundled dependencies. See the Task 01 handoff in §9. |
| 02 | 01 | **Passed, 13 December 2026 · Codex.** Implemented the internal geographic reader and dev-only Terrain inspector. Verified Planetsmith field parity before landing, after loading and after switching worlds. Early and invalid queries returned unavailable. See the Task 02 handoff in §9. |
| 03 | 02 | **Passed, 13 December 2026 · Antigravity.** Added a dev-only settlement timing probe in the Pickle steps assembly (excluded from `LocalWeather.dll`) and a standalone parity harness. Verified cache unavailability during `BiomePass`, full 10-field availability at first NPC placement with zero RNG drift, and 100% paired-world parity across three fixed seeds with and without Location Matters (including zeroed `TemperateForest` weight). See the Task 03 handoff in §9. |
| 04 | 02 | **Passed, 13 December 2026 · Claude.** Added pure share, season, rain, fog and weight calculations in `src/Climate` and a game-free test program. Verified both hemispheres, annual wrap, zero intensity, zero monsoon tuning and malformed inputs, using recorded tiles, and reproduced the §6 baseline. Not yet connected to the game. See the Task 04 handoff in §9. |
| 05 | 04 | **Passed and reviewed, 13 December 2026 · Claude and Codex.** Connected seasonal rain and coastal fog to the game's weather odds, with four opt-out switches and internal condition and modifier queries. Live odds matched an unpatched copy of the game's method times the reported factor through a full year in both hemispheres. All five review findings were fixed and the Core and Odyssey regressions passed again. See the Task 05 handoff and review in §9. |
| 06 | 05 | **Passed, 13 December 2026 · Antigravity.** Added player landing traits on `WITab_Terrain`, live HUD weather tooltip readout on `WeatherManager.DoWeatherGUI`, and the `ShowWeatherPreview` setting. Verified 2,224 pure checks, matched `TropicalRainforest` 1-year and 10-year runs (+11.11 pts seasonal separation, −0.25 pts annual drift, 146.1 h vs 94.5 h mean dry spell), and Location Matters UI compatibility at 100% and 125% UI scales. See the Task 06 handoff in §9. |
| 07 | 06 | **Passed and reviewed, 13 December 2026 · Claude and Codex.** Added an independent day–night temperature patch, on by default at Balanced. It changes the solar offset at any hour by at most 1.05 °C and preserves its daily mean and the game's seasonal averages. The review follow-up passed yearly temperate farming, freezing weather, a real Odyssey pocket map and settlement parity. See §9 for release coverage that remains open. |
| 08 | 05, 07 decision | **Passed and reviewed, 14 December 2026 · Codex and Claude.** Added presets, advanced controls, section resets, settings migration and the read-only API v1. Verified neutral API-only gameplay across a save reload, preserved legacy opt-outs, and ran an independent consumer with Local Weather present and absent. See §9. |
| 09 | 03, 06, 08 | **R1–R6 accepted · Windows session reported, both deferred tests passed · 15 December 2026.** Core, weather, survival, compatibility, save and DLC checks passed on Planetsmith 2.2.0. The owner accepted R5 with the whole-tick 1% test unresolved, because the hooks' direct cost is far below it. [Caravan arrivals and live thunderstorms](#task-09--caravan-maps-and-live-storms--15-december-2026--codex) passed in Core and Odyssey. The public release is on hold. See the owner decisions in §9 and [the 2.2.0 results](docs/TEST_RESULTS.md#planetsmith-220-rerun--14-december-2026). |
| 10 | 09 | **Complete · [Gate E accepted by the owner, 18 December 2026](#gate-e--accepted--18-december-2026--owner).** Started 16 December 2026. [Wind roadmap, 10a–10g](#task-10-wind-roadmap). [First 10a experiment passed](#task-10--wind-prototype). [10b-1 accepted with the owner’s first-save rule](#review-of-10b-1--accepted--16-december-2026--claude). [10b-2 Atmosphere Overhaul audit passed and reviewed, the owner declared it incompatible and asked for noticeable dynamic wind, so the roadmap needs revising before 10c](#10b-2--atmosphere-overhaul-audit--16-december-2026--claude). [10b-3 evidence table passed](#10b-3--wind-evidence--16-december-2026--codex). [Claude recommends a narrowed speed trial](#review-of-10b-3-and-gate-a-recommendation--16-december-2026--claude). [Gate A decided](#gate-a--owner-decisions--16-december-2026): speed trial with a belt-based model, Balanced as vanilla with a 10% flavour, a slider up to 30%. [Roadmap revised and 10a brief written](#revision-after-gate-a--16-december-2026--claude) and [reviewed by Codex](#gate-a-roadmap-and-10a-brief-review--16-december-2026--codex). **[10a measurement review accepted](#10a-follow-up-review--16-december-2026--codex).** [Owner put Monsoon into 10c](#owner-decision-on-monsoon--16-december-2026) and exempted seasonal scores from the 3% annual check. [Planetsmith 2.3.1 Core regression passed](#planetsmith-231-core-regression--passed--16-december-2026--claude). [10c review passed under the owner-approved reload criterion](#10c-review--16-december-2026--codex). It ships dormant. [10d measured, Gate B open](#10d--gate-b--17-december-2026--codex). [Claude’s review confirmed the misses](#review-of-10d--passed-gate-b-for-the-owner--17-december-2026--claude). [Revised Monsoon trial briefed](#10d-2--revised-monsoon-trial--brief--17-december-2026--claude) and [run at 0.60 with two misses](#10d-2--monsoon-measurements--17-december-2026--codex). [Owner kept Balanced at ±10% and moved bigger effects to storms; Monsoon withheld from wind](#owner-decisions-after-10d-2--17-december-2026). **[Gate B decided](#gate-b--decided--17-december-2026--owner): Belt and Exposure kept, Monsoon kept at weight 0.60 by owner override.** [Weight 0.60 applied and checked](#monsoon-weight-060-applied--passed--17-december-2026--claude). **[10e performance measured, 1% inconclusive](#10e-performance--17-december-2026--codex).** **[10e balance and equipment passed](#10e-balance-and-equipment--17-december-2026--antigravity):** 3 fresh worlds, all 4 presets, 12 intermediate sliders, absent/API-only/off parity, battery shortfalls, DBH water delivery and VFE Power live; reliability bands recommended omitted for 10f. [Claude's review accepted both sets of measurements](#review-of-10e--measurements-accepted-one-regression-flake-to-close-before-gate-c--17-december-2026--claude) and recommends keeping speed. [Five fresh Core launches passed](#10e-wind-hook-rerun), leaving the original cause unknown. Full 15-launch 10e balance run record added (6 passed, 9 failed; Review item 2 closed). **[Gate C decided](#gate-c--decided--17-december-2026--owner): wind speed kept.** [10f-1 settings and API](#10f-1-settings) and [10f-2 Weather tab](#wind-tab-10f-2) reviewed, [merged and pushed](#10f-integration). **[Gate D passed](#gate-d--passed--17-december-2026--owner).** **[10g regression gate passed](#10g-regression-gate) and [reviewed by Claude](#review-of-10g); [Gate E accepted](#gate-e--accepted--18-december-2026--owner):** 57 windowed launches (55 passed, 2 test-only bugs fixed and re-verified), 5/5 consecutive `settings` runs, live missing-inputs warning once on legacy save, 100% settlement parity including Planetsmith Settlements Addon, live `ConsumerSmoke` v1 + `TryGetWind`, full DLC/save/compat matrix. [10d-2 missed on two confirmation sites](#10d-2--monsoon-measurements--17-december-2026--codex). The owner accepted these misses. Add optional estimates only after defining a consumer, units, calibration and limits. |
| 11 | 09, 10, 12c.1 | **11a opened by the owner · 18 December 2026 · [11a-1 A and B closed](#11a-1-followup) · [11a-4 ordinary variation reviewed](#review-of-variation), [owner wants calm and volatile places](#variation-owner-decision), [round 2 and original incidents reviewed](#review-of-round-2), owner chose distribution A, [round 3](#round-3-results) measured, [owner replaced the 8 °C margin with proportional strength](#proportional-strength), **[Gate A approved](#gate-a-approved), [11b reviewed](#gate-b-review), [Gate B approved](#gate-b-approved), [11c accepted](#storm-schedule-accepted), [11d & Gate C approved](#gate-c-approved), [11e measured](#measured-11e)** · [11a-2 reviewed and accepted](#review-of-11a-2) · [11a-3 revision accepted](#11a-1-followup).** Roadmap rebuilt and checked; [river-flood and squall-line decisions](#storm-flood-trigger-decision) and the [no-cooldown rule](#storm-no-cooldown-decision) recorded. [Work units and gates](#task-11-storm-roadmap) follow [Claude’s review and owner decisions](#task-11-review-and-owner-decisions) and the [nine site roles](#task-11-storm-list). 11a-4 scope is the [offline study](docs/TEMPERATURE_EXTREMES.md#gate-a-replay), its tests and evidence. Earlier scope covers the plan, changelog, compatibility, storm audit and storm fixtures docs, test-only `StormTimingSteps.cs`, `StormAuditSteps.cs`, `StormFixtureSteps.cs`, `StormFixtureAbsentSteps.cs`, `StormFixtureBaseline.cs`, `analyze_storm_fixtures.py`, `test_storm_fixtures.py` and their Pickle features. |
| 12a | 09 | **Accepted and pushed at `14b7d6a` · 15 December 2026.** Developer diagnostics default to off and are independent of presets. Terrain shows one weather line below the biome name. See the [12a handoff](#task-12a--passed-awaiting-owner-review--15-december-2026--codex). |
| 12b | 12a | **[12b follow-up including Anomaly](#task-12b-follow-up--awaiting-review--15-december-2026--codex) accepted by the owner on 16 December 2026** after the hidden upload 4 Windows check. **Accepted and pushed at `1a4f888` · 15 December 2026.** [Part 3](#task-12b-part-3--accepted--15-december-2026--codex) completed the task. Rain numbers and season notice from one shared calculation, checked against the game. See the [Task 12b brief](#task-12b--rain-numbers-and-season-notice). |
| 12c | 12b | **[Passed, owner approved proceeding to 12c.1 · 16 December 2026](#task-12c--weather-tab--16-december-2026--codex).** Weather tab with the year view, rain numbers and pinned comparison. See the [forecast plan](#landing-forecast--three-reviews-compared--14-december-2026--claude), which also covers wind, storms and filter support in order. |
| 12c.1 | 12c | **Accepted by the owner at `f8acefa` · 16 December 2026.** [Climograph](#task-12c1--climograph) with the legend follow-up. The Weather tab (step 3 of the forecast order) is finished. The owner approved starting Task 10 on 16 December. |
| 13 | 10, 11, filter support | **Translation, the last step before release.** Add Simplified Chinese (`ChineseSimplified`) and Japanese (`Japanese`) for all player-facing text: the keyed strings, letters, tab and settings labels, and the About description. Developer diagnostics stay English. Start only once the English text is final. Use Planetsmith's Chinese terms where they overlap, and the game's official terms in both languages. Check layout at 100%, 125% and 150% in each language, because Chinese and Japanese labels differ in width. The owner reviews the Chinese. |

## 6. Calculation and hook details

**Rain.** Match Planetsmith's KoppenMapMode. Use MonsoonPass.RainfallAt(strength, PlanetsmithWorldParameters.Active.tuning), divided by positive tile rainfall and clamped to [0,1]. Neutral on zero rainfall or invalid data. Respect zero tuning even with nonzero raw strength. For live season phase use the signed seasonal offset divided by absolute amplitude, clamped to [−1,1], aligned with the game's seasonal cycle. Neutral with negligible amplitude or unavailable seasonal data. Avoid a second hemisphere flip. Never infer summer from a permanent-summer UI label.

```text
rainFactor = clamp(1 + 0.75 × share × phase × contrast, presetMin, presetMax)
newWeight = positiveOriginalWeight × rainFactor
```

Patch the private RimWorld.WeatherDecider.CurrentWeatherCommonality(WeatherDef) result using its instance map. Validate target and map field at startup. Disable only the failed feature and warn once if signatures change. Resolve known Def identities at startup. Start with Rain, FoggyRain and RainyThunderstorm. Keep Clear, snow, unknown weather, DLC storms and dry lightning unchanged initially. No rerolls or edits to eligibility. Bypass large fires and active Odyssey drought by default. Preserve forced weather and tutorial behavior. Do not infer that other mods' normalized probabilities stay fixed.

**Fog.** For eligible Fog only, test a multiplier of 1 + fogStrength × clamp01(−coastalAnomaly) with a neutral result when coastal influence is disabled. Check the actual tuning and cache semantics. No fog creation, morning cancellation or stacked FoggyRain boosts. Defer valley fog until drainage proves useful.

**Preview.** Inspect RimWorld.Planet.WITab_Terrain.ListTemperatureDetails as a candidate for a small appended listing row. Verify layout and patch compatibility. Use a separate optional info pane if unsafe. Example for strong seasonality — “Rain is more likely in summer. Expect longer dry spells in winter.” Only describe eligible, enabled changes. Never promise specific weather. Show reasons for neutral factors in dev mode only.

**Temperature.** Postfix Verse.GenTemperature.OffsetFromSunCycle(int absTick, PlanetTile tile). Use raw factor = 0.65 + 0.60 × continentality + 0.20 × (1 − clamp01(aridity / 0.8)). Interpolate from 1 by intensity and clamp the factor to the preset's bounds. Apply that one scalar to the solar offset at every hour to preserve its mean. The seasonal calculation and its monthly averages stay the same. RimWorld still evaluates the resulting outdoor temperature against its weather, plant and health thresholds. Check the tile-only path outside loaded colonies and in shared tile contexts.

**[Regional wind](#task-10-wind-roadmap).** The prototype verified a postfix on `Verse.WindManager.BaseWindSpeedAt(int)` before weather, minima and wind sources. Preserve the original base bounds. Compute geographic exposure on demand per tile with one pure function shared by the landing forecast and live maps, with no planetary grid or saved state ([review point 1](#wind-roadmap-review--16-december-2026--claude)). Use [Aspct’s guidance](#aspct-on-climate-and-wind) for the year-round prevailing vector. Leave all time variation to RimWorld. Trial one regional exposure factor on base speed. Keep each building’s own output and clearance rules.

## 7. Player controls

Offer preset selection, per-system toggles, advanced sliders with units, explanatory tooltips and reset per section. Manual edits select Custom. Treat the following as starting experiments, with unavailable options hidden or explicitly disabled.

| Preset | Rain contrast | Rain factor bounds | Max fog boost | Daily swing factor bounds |
|---|---:|---:|---:|---:|
| API only | 0 | 1–1 | 0% | 1–1 |
| Gentle | 0.5 | 0.70–1.30 | 10% | 0.95–1.05 |
| Balanced, default | 1 | 0.25–1.75 | 25% | 0.85–1.15 |
| Realistic | 1.25 | 0.15–2.00 | 50% | 0.65–1.45 |
| Extreme | 1.75 | 0.10–2.50 | 75% | 0.55–1.60 |

For Extreme, trial temperature intensity 1.5 before clamping, otherwise the wider bounds have little effect. Realistic means stronger geographic variation, with no claim of physical validation. Keep emergency protections independent of intensity. Preserve vanilla zeroes and forced conditions in every mode. Provide separate switches for preview, rain, fog, temperature, fire/drought bypasses and diagnostics. API-only disables gameplay and hides UI additions by default. Apply preferences on the next relevant calculation, invalidate derived caches, and never force an immediate weather roll. Warn that global settings affect other saves. Test save/reload and reset.

Task 08 exposed API only, Gentle and Balanced; per owner decision after Task 09 wider-preset verification, v1.0.0 keeps Balanced as the default while exposing both Realistic and Extreme in the preset menu and widening custom day–night controls to Extreme's tested limits (`0–150%` strength, `0.55×–1.60×` bounds). Manual edits still select Custom, section resets restore that system's Balanced values, and the global reset restores all Balanced defaults.

## 8. Evidence required for release

**Owner decision · 18 December 2026.** Full-matrix runs are no longer required at gates, because they cost too much time and too many tokens for little benefit. Use this table to choose checks for the subsystems a change affects, within the testing limits in [AGENTS.md](AGENTS.md). Run all of it only when the owner says "run full suite" or "release check".

Record game, dependency and mod versions, load order, seed, world settings, coordinates, DLC, preset, duration, measurements and logs. Compare against **Planetsmith with Local Weather absent**, holding other mods fixed. API-only is a second control.

| Check | Method and decision |
|---|---|
| Pure logic | Test invalid arrays, NaN, neutral inputs, monotonicity, bounded extremes, direction of seasons and mean of the 24-hour offset. Test independent flags. No random draw or allocation per hot query. |
| Settlement parity | Generate at least three fixed seeds twice to establish repeatability, then compare absent, API-only and Balanced. Repeat with Location Matters and a custom zero biome weight. Compare biome, rainfall, seasonal averages, NPC tile/faction lists, sampled desirability breakdowns and levels. Repeat with temperature enabled. Investigate differences against baseline variability before claiming compatibility. |
| Rain calibration | Run python3 weather_sanity.py. At 1,400 mm and strength 1, baseline annual rainy time is about 15.3%, trial 14.6%, with trial warm/cool halves 20.4% and 8.7%. This independent model omits game transitions and incidents. Port cases to C# and replay captured weights. Provisional Balanced target within 2 percentage points annually for warm fixtures, with at least 5 points of seasonal separation at high share. |
| In-game weather | Observe matched tropical sites, reversed hemispheres, cold coast, desert without Fog, mixed snow/rain and a non-monsoon control. Start with a 60-day smoke run, then repeat seeds and years for balance. Split durations at season boundaries. Track weather starts, hours, dry spells, interpolated precipitation, lightning, fire relief and daylight. Separate incident periods. |
| Survival | Check paired live colonies on temperate coast, continental interior, frost margin and desert. Compare sowing and crop growth by local year and cold exposure by local warm month. Count hours below −10 °C as a risk indicator and measure actual crop losses, pawn exposure, indoor heating and caravan temperatures separately. Balanced should preserve ordinary farm viability. If repeated losses emerge, narrow the bounds or default temperature off. |
| Compatibility | Core plus dependencies, Odyssey drought and storms, Anomaly restrictions, DBH rain irrigation off/on, Location Matters alone and together, a custom biome/weather pack, then another temperature mod with our temperature disabled. Verify collection, irrigation, weather transitions and snow. Never patch DBH fertility or double-apply rainfall. |
| Save lifecycle | New world, existing copy with climate fields, older save without them, two colonies, orbit, pocket map, world switch, add/remove on copies. No stale data or unhandled exceptions. Verify safe removal with typhoons off. Only enabled typhoons have the §1 save exception. |
| Performance | Compare repeated warmed runs on the same saves at one and three maps. Record median and tail tick time, allocations, weather selection time and generation time. Provisional goal under 1% median overhead with no steady per-tick allocation. Report noisy or inconclusive results. Disable diagnostics for timing. |

Release only the features with evidence. If weather balance fails, retune and rerun. If the settlement probe finds the cache unavailable, document the supported timing and leave placement unmodified. If no suitable UI hook exists, use a separate readout. Preserve the API-only escape hatch.

## 9. Working across coding tools

Use this document as the shared task list. Pick one open ID with prerequisites met, mark it active and list the files in scope. One writer per file at a time. Keep the reference projects read-only. Any of the three tools can implement, test or review. Rotate reviewers for Harmony hooks, public API changes and save behavior. Keep changes small enough that one feature can be disabled independently.

At each handoff append a short entry below. Update the task's status and link the actual tests. Distinguish a successful compile from a live game test. If a finding changes a public contract or feature boundary, record the decision here before dependent tasks proceed.

```text
ID / status / date / tool
Changed files and decision
Checks run, exact commands and results
Unverified behavior, blockers or risks
Next task and first action
```

**Initial handoff** — Planning only. Task 01 is ready. Verify net10 targeting and runtime, then build the empty 1.7 module. First player-facing checkpoint is task 06. No game code, metadata or release package has been created yet.

**Workflow setup · 13 December 2026 · Codex** — Added [repository instructions](AGENTS.md), the [build and test setup](docs/DEVELOPMENT.md) and a [reusable RimWorld workflow](docs/rimworld-mod-workflow/SKILL.md). A temporary `net10.0` Release probe built against the installed RimWorld, Harmony and Planetsmith references with only the probe DLL in its output. `python3 weather_sanity.py` reproduced the baseline. The Pickle runner was exercised with simulated process and report outcomes. Task 01 remains open for the real mod scaffold, test profile and live startup check.

**Plugin and workflow import · 13 December 2026 · Antigravity** — Created the global Antigravity plugin `~/.gemini/config/plugins/rimworld-modding/` (`rules/AGENTS.md` plus `rimworld-mod-dev`, `rimworld-workshop-release`, and `rimworld-media-capture` skills) adapted from the owner's Claude rules, memories, Glycogen/Just Pedal build and packaging setups, Pickle/Quickstarts docs, and media-capture skill. Enriched `docs/DEVELOPMENT.md` and `docs/rimworld-mod-workflow/` (`--mode` flag in `run_pickle.py`, `ilspycmd` invocation, Pickle step assembly list, and Workshop local-vs-subscribed profile note). Task 01 remains open; no mod code written.

**Identity and licence decided · 13 December 2026 · Claude** — The owner chose `iamkifojp.planetsmithlocalweather` as the `<packageId>` and GPL-3.0-or-later as the licence. Use the same string as the Harmony ID. Added `LICENSE`. The `Mod` subclass name and `CHANGELOG.md` are left for task 01, which remains open. Next: confirm Planetsmith is installed in the game, then scaffold the mod.

## Tasks 01–09 · Foundation, weather, temperature, API and release gate (Completed)

### Task 01 · Passed · 13 December 2026 · Codex

- Added the [runtime project](src/LocalWeather.csproj), [shared build properties](Directory.Build.props), [metadata](Mod/About/About.xml), [load folders](Mod/LoadFolders.xml), [Pickle steps](tests/Pickle.Steps/LocalWeather.Steps.csproj) and [changelog](CHANGELOG.md). The development version is 0.1.0 and `PlanetsmithLocalWeather.LocalWeatherMod` is the startup class. It emits a single message and applies no patches.
- Tested macOS arm64 with .NET SDK 10.0.404 and host runtime 10.0.15, RimWorld 1.7.5028 rev893 with Waylith CLR 10.0.15, Harmony mod 3.0.5.0 with library 3.0.0.0-rc.11, and Planetsmith 2.0.1 at `63a723e`. The [local build setup](docs/DEVELOPMENT.md) uses the sibling checkout for compilation. The installed Workshop Planetsmith DLL matched it byte for byte (SHA-256 `e5f556b921713ece20ed1373c8353f1f96816514bd5dfa5dc0ec8a68f8ba73d2`). The Pickle run used Workshop Pickle 3791648678 and RimLogging 3733484696, both with assembly version 1.0.0.0.
- Both Release projects built with zero warnings and zero errors. Output inspection found `LocalWeather.dll` under `Mod/1.7/Assemblies` and `LocalWeather.Steps.dll` under `Mod/Pickle/Assemblies`. No other DLLs were present. `python3 weather_sanity.py` reproduced the planning baseline.
- Production and control boots used Harmony → Core → Planetsmith, with Local Weather last in the production profile. Both reached the Planetsmith startup marker and ran for six more seconds before the probe stopped them. Production logged one Local Weather initialization and control logged zero. Both logged zero errors and the same seven metadata warnings from inactive installed mods. [Production log](.local/test-runs/production.log), [control log](.local/test-runs/production-control.log).
- The [startup scenario](Mod/Pickle/Features/smoke.feature) passed 1/1 with zero failures, skips or flakes and exit 0. It verified the main menu, required mods and their load order, one Local Weather mod instance, and no startup errors. Captured output contained one initialization message and the same seven metadata warnings. Pickle and RimLogging were the only additions to the production mod set. [Pickle summary](.local/test-runs/pickle-opb2_i5o/pickle-reports/summary.json), [Pickle stdout](.local/test-runs/pickle-opb2_i5o/stdout.log).
- Coverage was Core-only startup. No colony, world seed, DLC, compatibility, Windows or save lifecycle checks were run. Quickstarts was skipped because the scenario uses the main menu. Climate and consumer tests start with their respective implementation tasks. PR and check status was unavailable to this session at the planning baseline.
- Next up is Task 02. Verify the installed Planetsmith cache signatures, then implement the internal tile reader and compare it with Planetsmith's overlays.

```bash
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --nologo
/opt/homebrew/opt/dotnet@10/bin/dotnet build src/LocalWeather.csproj -c Release --nologo --no-restore
rimworld_exe="$HOME/Library/Application Support/Steam/steamapps/common/RimWorld/RimWorld.app/Contents/MacOS/RimWorld"
# Launch these production profiles one at a time.
"$rimworld_exe" "-savedatafolder=$PWD/.local/gamedata-production-control"
"$rimworld_exe" "-savedatafolder=$PWD/.local/gamedata-production"
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" \
  --profile .local/gamedata --reports .local/test-runs --filter smoke.feature --minutes 3
```

### Task 02 · Passed · 13 December 2026 · Codex

- Added the [internal tile reader](src/Game/TileClimateReader.cs), [immutable climate snapshot](src/Game/TileClimate.cs) and [Terrain inspector](src/Patches/TileClimateInspector.cs). The contract stays internal at the owner's direction. The static binding uses weak references to the active world, Planetsmith's continentality array and its settings component. Reads use the current root surface and return independent availability flags. The inspector is gated by `Prefs.DevMode` and its Harmony postfix runs after Planetsmith's `WITab_Terrain.ListTemperatureDetails` postfix. Local Weather adds no serialized components.
- Prerequisite review found Task 01 complete in the plan, source, Git and local smoke evidence. GitHub PR and check status was unavailable. The installed and sibling Planetsmith 2.0.1 DLLs still matched byte for byte.
- Built the runtime and Pickle steps in Release with .NET 10.0.404 and zero warnings or errors. Runtime output contained `LocalWeather.dll` only. `python3 weather_sanity.py` reproduced the baseline.
- Ran [startup](Mod/Pickle/Features/smoke.feature) and [tile climate](Mod/Pickle/Features/tile-climate.feature) in a windowed macOS arm64 RimWorld 1.7.5028 rev893 profile at UI scale 100%. Load order was Harmony, Core, Planetsmith 2.0.1, RimLogging, Pickle, Local Weather. Pickle passed 2/2 with zero failures, skips or flakes and game exit 0. No startup or scenario errors were logged. The Terrain tab's scroll content measured 567 without dev mode and 865 with it. [Summary](.local/test-runs/pickle-vbvlb55u/pickle-reports/summary.json), [stdout](.local/test-runs/pickle-vbvlb55u/stdout.log).
- Both fixtures used 10% coverage and normal world temperature, rainfall, population and landmarks. On seed `local-weather-monsoon`, tile 4984 at 29.138° N, 1.957° W returned 1819.069 mm/year, raw monsoon strength 0.4533 and a tuned share of 34.88%. The reloaded tile returned 1819 mm/year and 34.89%, within vanilla tile and Planetsmith half-float save precision. Tile 60 returned a signed coastal anomaly of −1. On seed `local-weather-second-world`, the same tile ID returned 289.946 mm/year and zero monsoon share. Comparisons used the vanilla tile properties and Planetsmith's overlay inputs and monsoon formula. The scenario also checked missing or invalid tile IDs, a pre-restore query, the `999f` seasonal sentinel, nonfinite aridity and zero tuning with positive raw monsoon strength.
- The world-only fixture logged two vanilla warnings about a missing pawn relation on reload. Coverage was Core-only and map-free. Quickstarts, full colony save/load, legacy saves, orbit and pocket maps, DLC, Windows and cross-mod layout remain outside this run.
- Task 03 can now check settlement-generation timing with the internal reader and the §8 Location Matters baseline.

```bash
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --nologo --no-restore
rimworld_exe="$HOME/Library/Application Support/Steam/steamapps/common/RimWorld/RimWorld.app/Contents/MacOS/RimWorld"
# Use a copy of the Pickle profile with fullscreen disabled and a nonzero window size.
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" \
  --profile .local/gamedata-task02 --reports .local/test-runs \
  --filter smoke.feature,tile-climate.feature --seed 5122 --minutes 5
```

### Task 03 · Passed · 13 December 2026 · Antigravity

- Prerequisite audit found Tasks 01 and 02 complete against §5, code, Planetsmith 2.0.1 source, Git (`main` at `f56c8a8`), and local logs; online PR/check status was not queried offline.
- Added the dev-only [settlement timing probe](tests/Pickle.Steps/SettlementTimingProbe.cs), [timing steps](tests/Pickle.Steps/SettlementTimingSteps.cs), [timing feature](Mod/Pickle/Features/settlement-timing.feature), and [Harmony test reference](tests/Pickle.Steps/LocalWeather.Steps.csproj), plus the standalone [parity harness](tests/Parity.Steps/LocalWeather.Parity.Steps.csproj), [parity steps](tests/Parity.Steps/SettlementParitySteps.cs), [parity feature](tests/Parity.Steps/Mod/Pickle/Features/settlement-parity.feature), [harness metadata](tests/Parity.Steps/Mod/About/About.xml), [harness keyed label](tests/Parity.Steps/Mod/Languages/English/Keyed/ParityHarness.xml), and [snapshot comparator](tests/Parity.Steps/compare_parity.py). Updated [.gitignore](.gitignore) to exclude `**/Pickle/Assemblies/*`. Left `src/` and [LocalWeather.dll](Mod/1.7/Assemblies/LocalWeather.dll) untouched and verified via `ilspycmd -l class` that the runtime assembly contains zero probe code.
- Built runtime, Pickle steps, and parity steps in Release with .NET 10.0.404 (`--disable-build-servers`) with zero warnings and errors. Ran four windowed (`1120x760`, `--seed 5122`) Core-only profiles on macOS arm64, RimWorld 1.7.5028 rev893, Harmony 3.0.5.0 / 3.0.0.0-rc.11, Planetsmith 2.0.1, Location Matters (`BlackPhoenix.locationmatters`, Workshop 3840582600), RimLogging, and Pickle:
  - Control (`.local/gamedata-task03-control`, [summary](.local/test-runs/pickle-l9503c1b/pickle-reports/summary.json), [stdout](.local/test-runs/pickle-l9503c1b/stdout.log)): `settlement-parity.feature` 1/1 passed, exit 0, 0 errors, 0 non-metadata warnings.
  - Control-LM (`.local/gamedata-task03-control-lm`, [summary](.local/test-runs/pickle-io6byzc4/pickle-reports/summary.json), [stdout](.local/test-runs/pickle-io6byzc4/stdout.log)): `settlement-parity.feature` 1/1 passed, exit 0, 0 errors, 0 non-metadata warnings.
  - Treatment (`.local/gamedata-task03-treatment`, [summary](.local/test-runs/pickle-0vvvdnjt/pickle-reports/summary.json), [stdout](.local/test-runs/pickle-0vvvdnjt/stdout.log)): `smoke.feature,tile-climate.feature,settlement-timing.feature,settlement-parity.feature` 4/4 passed, exit 0, 0 errors, 0 non-metadata warnings.
  - Treatment-LM (`.local/gamedata-task03-treatment-lm`, [summary](.local/test-runs/pickle-_z5u9dx3/pickle-reports/summary.json), [stdout](.local/test-runs/pickle-_z5u9dx3/stdout.log)): `smoke.feature,settlement-timing.feature,settlement-parity.feature` 3/3 passed (`tile-climate.feature` skipped on LM since cache save/reload is independent of LM and `src/` was untouched), exit 0, 0 errors, 0 non-metadata warnings.
  - Removed the temporary `LocalWeatherParityHarness` symlink from RimWorld `Mods/` after the runs completed.
- Probe findings: `BiomePass.Run` prefix observed `PlanetsmithClimateCache.IsValid == false` and `TileClimateReader.TryGetTileClimate == false` (default snapshot, 0 RNG drift). `TileFinder.RandomSettlementTileFor` first NPC prefix and all NPC postfixes (91–101 NPC settlements across default and zero-weight modes) observed `PlanetsmithClimateCache.IsValid == true`, `PlanetsmithSeasons.IsActive == true`, all 10 `ClimateFields`, and 0 RNG drift.
- Parity findings (`compare_parity.py`): 100% repeatability (`run 1 == run 2`) and 100% bit-for-bit match across all three seeds (`local-weather-parity-alpha`, `local-weather-parity-beta`, `local-weather-parity-gamma`, 30% coverage, 119,904 tiles) for Local Weather absent vs present and absent vs present + probe, both without and with Location Matters (default weights and `TemperateForest = 0`, confirming 0 NPC settlements in `TemperateForest`).
- Addendum climate distribution observations for Task 04: across the three seeds (54,782–66,161 land tiles), monsoon tiles covered 27%–42% of land (`20,913`, `25,002`, `17,812` tiles) with median `MonsoonShare` 12.9%–29.3%, p90 69.9%–82.5%, max 95.8%–96.6%; `CoastalAnomaly < 0` land tiles were 74%–95% `Fog`-eligible (`1125/1521`, `1107/1160`, `988/1256`, predominantly `TemperateForest` and `TemperateSwamp`, with `Desert` at 5%–26%).
- Coverage gaps: Core-only (no DLCs), weather/Balanced/temperature modes are not yet implemented (parity will be re-checked in Tasks 07 and 09), and runs are macOS arm64 only.
- Next up is Task 04: write pure seasonal rain and coastal fog calculations plus unit tests reproducing the §6 baseline.

```bash
/opt/homebrew/opt/dotnet@10/bin/dotnet build-server shutdown
/opt/homebrew/opt/dotnet@10/bin/dotnet build src/LocalWeather.csproj -c Release --nologo --disable-build-servers
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --nologo --disable-build-servers
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Parity.Steps/LocalWeather.Parity.Steps.csproj -c Release --nologo --disable-build-servers
rimworld_exe="$HOME/Library/Application Support/Steam/steamapps/common/RimWorld/RimWorld.app/Contents/MacOS/RimWorld"
ln -s "$PWD/tests/Parity.Steps/Mod" "$HOME/Library/Application Support/Steam/steamapps/common/RimWorld/Mods/LocalWeatherParityHarness"
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile .local/gamedata-task03-control --reports .local/test-runs --filter settlement-parity.feature --seed 5122 --minutes 5
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile .local/gamedata-task03-control-lm --reports .local/test-runs --filter settlement-parity.feature --seed 5122 --minutes 5
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile .local/gamedata-task03-treatment --reports .local/test-runs --filter smoke.feature,tile-climate.feature,settlement-timing.feature,settlement-parity.feature --seed 5122 --minutes 5
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile .local/gamedata-task03-treatment-lm --reports .local/test-runs --filter smoke.feature,settlement-timing.feature,settlement-parity.feature --seed 5122 --minutes 5
rm "$HOME/Library/Application Support/Steam/steamapps/common/RimWorld/Mods/LocalWeatherParityHarness"
python3 tests/Parity.Steps/compare_parity.py --control .local/gamedata-task03-control/parity-snapshot.json --treatment .local/gamedata-task03-treatment/parity-snapshot.json --label "Core+Planetsmith: Absent vs LocalWeather"
python3 tests/Parity.Steps/compare_parity.py --control .local/gamedata-task03-control/parity-snapshot.json --treatment .local/gamedata-task03-treatment/probe-parity-snapshot.json --label "Core+Planetsmith: Absent vs LocalWeather+Probe"
python3 tests/Parity.Steps/compare_parity.py --control .local/gamedata-task03-control-lm/parity-snapshot.json --treatment .local/gamedata-task03-treatment-lm/parity-snapshot.json --label "Core+Planetsmith+LM: Absent vs LocalWeather"
python3 tests/Parity.Steps/compare_parity.py --control .local/gamedata-task03-control-lm/parity-snapshot.json --treatment .local/gamedata-task03-treatment-lm/probe-parity-snapshot.json --label "Core+Planetsmith+LM: Absent vs LocalWeather+Probe"
```

### Task 04 · Passed · 13 December 2026 · Claude

- Prerequisite review found no unfinished work in Tasks 01–03, and one Task 02 test failure that its handoff left out (next bullet). `main` matched `origin/main` at `e444ea6`, GitHub had no pull requests, issues or workflow runs, the recorded Pickle summaries all passed, all three projects rebuilt with zero warnings, and `compare_parity.py` matched again on the four saved snapshot pairs. Their recorded coverage gaps belong to later tasks.
- **Task 02 test history:** `tile-climate.feature` passed, failed (`pickle-uq_s49si`), then passed again with the same profile and seed 5122. The log line numbers show the steps file was edited between those runs. The failure was a null reference in RimWorld's random starting-pawn generator (`PawnRelationWorker_Sibling`) while the fixture made its second world. No Local Weather runtime code was in the stack. The committed version passed 5 of 5 fresh windowed runs on seeds 5122, 1, 2, 3 and 4 with no pawn errors (`pickle-4i9mjj66`, `pickle-7vnf3wt4`, `pickle-uyog_4og`, `pickle-ly843la_`, `pickle-sj597_1k`). The cause was not proven. If it returns, stop the fixture from generating starting pawns.
- Added [WeatherTendency](src/Climate/WeatherTendency.cs) and the [climate tests](tests/Climate.Tests/Program.cs) with a [C# port of weather_sanity.py](tests/Climate.Tests/WeatherSimulation.cs) that uses the runtime's own rain and weight code. Updated the [development setup](docs/DEVELOPMENT.md) and [changelog](CHANGELOG.md). The calculations take plain numbers, never throw or allocate, and return exactly 1 for missing or malformed input.
- **Choices made here, open to the owner's change:**
  - Season phase is unavailable when the seasonal swing is under 0.1 °C either side of the mean. On worlds that follow Planetsmith's seasons, tiles below the guard have almost no monsoon, because it needs a 7 °C swing for full strength. Older saves and external season mods can separate the two, and a strong monsoon tile there would go neutral only if its swing in play is under 0.1 °C.
  - Fog scales with the world's coastal influence dial, capped at the preset's maximum boost, instead of only switching off at zero. This adds a term to §6's written formula and gives the same result at the default dial. It matches how the monsoon share uses its dial. Fog still applies to upwelling coasts only, as §6 says.
  - Rain bounds must satisfy 0 < minimum ≤ 1 ≤ maximum, otherwise the factor is neutral. A zero minimum would remove weather the game allows.
  - Kept §6's linear rain curve. Snow is untouched, so wording for freezing winters stays open for Task 06.
- **Checks:** 2,188 passed, 0 failed. Recorded inputs were Task 02's tile 4984 (share 34.88%, and 0 in the zero-tuning world) and tile 60 (anomaly −1), plus monthly averages for two northern and two southern tiles from Task 03. Those monthly averages confirm the shape and timing of the season formula to 0.01 °C. The snapshots hold no latitude, so hemisphere was inferred from the warm months. The sign convention itself comes from the installed game's decompile and Planetsmith's source. Check it live in Task 05. Six deliberate faults were tried in scratch copies. Five were caught, and a check was added for the sixth, a maximum bound below 1.
- **Baseline (30 years × 100 seeds):** at 1,400 mm and strength 1, summer/winter/annual rainy time is 15.2/15.4/15.3% without the mod and 20.4/8.8/14.6% on Balanced. The 2,600 mm and 4,000 mm rows also matched the review within 0.6 points. Balanced meets §8's provisional targets in this model (annual drift within 2 points, at least 5 points of separation at high share).
- **Correction to addendum C7:** its one-year table came from 3,000 seeds and reads slightly high. Both models agree at 30,000 seeds: separations of 11.8, 7.0, 4.7–4.8 and 0.1–0.2 points, with wetter summers in 87%, 73%, 65% and 50% of years. Two one-year checks failed at first against the 3,000-seed table. The references were then replaced with the 30,000-seed Python results and the tolerances tightened (0.8 to 0.3 points, 3 to 1.2% of years). The runtime formulas did not change.
- **For Tasks 06 and 08 (one-year model, linear curve, percentage of years with a wetter summer):**

  | Monsoon share | Where it falls in Task 03's worlds | Gentle | Balanced | Realistic | Extreme |
  |---|---|---:|---:|---:|---:|
  | 1.00 | above every recorded tile | 68% | 86% | 92% | 97% |
  | 0.75 | about the 90th percentile of monsoon land | 65% | 80% | 85% | 94% |
  | 0.29 | median in the most monsoonal world | 57% | 63% | 66% | 72% |
  | 0.13 | median in the least monsoonal world | 53% | 56% | 57% | 60% |

  Task 03's log (`pickle-0vvvdnjt`) also holds the spread C7 asked for. Across its three worlds, monsoon land had median rainfall of 976–1,468 mm (90th percentile 2,359–2,906 mm) and median raw strength of 0.11–0.20 (90th percentile 0.59–0.65).

  A typical monsoon tile shows little within one year, even on Extreme. Choose high-share sites for the first playable comparison and keep seasonal wording off low-share tiles.
- **Curve comparison (Antigravity addendum B8):** winter clipping did not push annual rain up. The linear curve drifts down by up to 1.2 points. A log curve with base 1.75 gives less seasonal contrast. Base 3 gives more, with annual drift up to +1.6 points on Extreme. Reconsider base 3 in Task 08 if playtests find the seasons too subtle.
- **Not covered:** no game code calls the calculations, so the Pickle runs above show only that the rebuilt `LocalWeather.dll` loads and Task 02 still works. The settlement timing and parity features were skipped because no placement or reader code changed. The simulation leaves out weather transitions, incidents, snow and cold-season eligibility. The 24-hour temperature mean in §8 belongs to Task 07.
- Next up is Task 05. First replace the share formula inside `TileClimateReader` with `WeatherTendency.MonsoonShare` so there is one copy, and rerun `tile-climate.feature`. Then read the phase from `GenTemperature.OffsetFromSeasonCycle` and `SeasonalShiftAmplitudeAt`, without checking `PlanetsmithSeasons.IsActive`.

```bash
/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release
/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release -- report
# Repeated with --seed 1, 2, 3 and 4
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile .local/gamedata-task02 --reports .local/test-runs --filter smoke.feature,tile-climate.feature --seed 5122 --minutes 3
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --nologo --disable-build-servers
python3 weather_sanity.py
```

### Task 05 · Passed · 13 December 2026 · Claude

- **Prerequisite review:** Tasks 01–04 had no unfinished work. `main` matched `origin/main` at `499787a`, GitHub had no pull requests, issues or workflow runs, all three projects rebuilt with zero warnings and the 2,188 climate checks passed. **Owner decisions, 13 December 2026:** the four Task 04 choices marked "open to the owner's change" are accepted. The unproven Task 02 pawn-generator failure is accepted as an open item to watch. `tile-climate.feature` passed in all four runs that included it today.
- **Added:** the [weather hook](src/Patches/WeatherOddsPatch.cs), the [shared odds calculation and modifier query](src/Game/WeatherOdds.cs), the [conditions query](src/Game/MapConditions.cs), [settings](src/Settings/LocalWeatherSettings.cs) with [English labels](Mod/Languages/English/Keyed/LocalWeather.xml), a [developer odds log](src/Patches/WeatherOddsInspector.cs), and [tests](Mod/Pickle/Features/weather-odds.feature) with their [steps](tests/Pickle.Steps/WeatherOddsSteps.cs). The Terrain tab's developer section also shows the season, rain factor and fog factor. The tile reader now uses `WeatherTendency.MonsoonShare` and reads the world's coastal influence dial as an eleventh field.
- **How it works:** a postfix on `WeatherDecider.CurrentWeatherCommonality` multiplies odds that are already positive. The hook, query and diagnostics share one calculation. Only Rain, FoggyRain, RainyThunderstorm and Fog are adjusted, matched by definition, because hard snow, blizzards, toxic rain and blood rain also have a rain rate. Numbers are fixed at Balanced until Task 08.
- **Choices made here:**
  - Both queries stay internal, following the owner's Task 02 direction. There is no public `LocalWeatherAPI` yet. The modifier query covers weather only, and Task 07 adds the daily temperature factor.
  - The phase comes from the game's own seasonal offset, without checking `PlanetsmithSeasons.IsActive`.
  - Odyssey already zeroes rain in both drought stages, so drought protection only changes fog.
  - If the hook throws while running, for example after a Planetsmith update, it logs one warning and turns itself off for the session. Otherwise the game could never choose new weather.
- **Known limit:** maps made when a caravan settles or camps are generated off the main thread, where the reader is unavailable. Their opening weather uses the game's normal odds, and later weather is adjusted. This comes from reading the decompiled code and has no test.
- **Checks:** RimWorld 1.7.5028 rev893, macOS arm64, Planetsmith 2.0.1, windowed, seed 5122. Final runs passed 4/4 on Core ([summary](.local/test-runs/pickle-8711lrhz/pickle-reports/summary.json)) and 2/2 with Odyssey ([summary](.local/test-runs/pickle-1gtxs3ao/pickle-reports/summary.json)), with one initialization each. The only error line in either log is RimWorld reporting a duplicate installed copy of Simple Sidearms, which was not active.
  - The colony test uses world `local-weather-parity-beta` at 30% coverage with three maps: tile 33113 (24.7° N, share 91%), tile 7251 (11.9° S, share 50%) and tile 2240 (17.0° N, anomaly −1). With Odyssey, tile 7251 is Grasslands instead of AridShrubland.
  - The control is a Harmony reverse patch of the original method, so it contains no patches. Every weather was compared for exact equality in all 12 months, then again after saving and reloading. All four adjusted weathers had positive odds at some point in the year, and foggy rain was allowed on every map in every month.
  - Rain was favoured in each map's warmest month and disfavoured in its coldest, with opposite phases north and south. This closes Task 04's live sign check.
  - Over 500 seeded choices, the random state afterwards always matched the control. With both features off, every choice matched too. With them on, 68 (Core) and 67 (Odyssey) choices changed at midsummer on tile 33113.
  - Large fires kept the full 15× rain odds in the dry season (1.416 to 21.235). Core has no drought definition, so that run used a stand-in with the game's drought class. The Odyssey run used the real one.
  - Also passed: forced weather, rain the game had switched off, another mod's rain, snow in summer, pocket-map handling (by setting the map's flag briefly), the failure fallback, and settings saved and read back.
- **Earlier failed runs:** `pickle-4gn9e_y6` failed because the fixture picked three foggy coasts. `pickle-av00wa5_` failed because the test counted warnings in the wrong place. Two later passing runs (`pickle-4br4mavg`, `pickle-p8m4a08l`) are superseded: the fixture left rain switched off on the first map, so part of the check after reloading compared zero with zero. All of these were test faults and the mod code did not change. The test now fails if rain is ruled out in any month it checks.
- **Skipped:** settlement parity and Location Matters, since no generation or placement code changed. Parity with weather active belongs to Task 09's matrix.
- **Not covered:** weather over real elapsed time, dry spells and how noticeable the seasons feel (Task 06), a real pocket or orbital map, Anomaly and other DLC, other weather mods, adding or removing the mod on an existing save, Windows, and timing. Runs that quit with a colony open log "not freed before shutdown" engine warnings. Glycogen's older logs contain them too.
- **Harmony review:** Codex reviewed the hooks. The findings and follow-up checks are recorded below.
- Next up is Task 06, the first playable build. Choose a high-share site and a matched low-share site, then add the landing text. Word it only for effects that are switched on, and leave out winter dry spells where winters freeze.

```bash
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --nologo --disable-build-servers
/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile .local/gamedata-task05 --reports .local/test-runs --filter smoke.feature,tile-climate.feature,settlement-timing.feature,weather-odds.feature --seed 5122 --minutes 7
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile .local/gamedata-task05-odyssey --reports .local/test-runs --filter smoke.feature,weather-odds.feature --seed 5122 --minutes 7
```

### Task 05 review follow-up · Passed · 13 December 2026 · Codex

- Closed all five findings from the cross-tool review at `c1d7fb4`. The season and climate queries share root-surface tile validation. Map queries guard their required game state and managers, and the conditions query returns unavailable for pocket and non-root maps. The Harmony installer validates the instance map field. The developer log labels weights as candidates. Scaling retains the original weight on overflow or underflow to zero, and the Pickle fixture requires valid seasonal temperatures and scoring inputs.
- The read-only `advisor` reviewed the diff and approved all five fixes. Tasks 01–04 had no unresolved prerequisites in the local review evidence. All four saved Task 03 parity comparisons matched during that review.
- Repeated the Release build and both Pickle commands above. Ran the climate command with `--no-restore`. The runtime and steps built with zero warnings and errors, and all 2,191 climate checks passed, including three new weight-scaling cases. `git diff --check` passed.
- On RimWorld 1.7.5028 rev893 with Planetsmith 2.0.1, seed 5122 and 1120 × 760 windowed profiles, [Core passed 4/4](.local/test-runs/pickle-px9izvn3/pickle-reports/summary.json) and [Odyssey passed 2/2](.local/test-runs/pickle-m2ryls7h/pickle-reports/summary.json), with zero skips or flakes. Weather odds covered missing layers, out-of-bounds tiles, partial maps and a simulated pocket map. Both logs showed one initialization, the new candidate-weight heading and the expected injected failure warning. Both also showed the previously recorded inactive Simple Sidearms duplicate and engine shutdown warnings. The first sandboxed launch stopped before Pickle and was retried with access to the standard RimWorld log path.
- A fresh settlement parity and Location Matters run was outside this check because generation and placement code did not change. Real pocket and orbital maps, Anomaly, elapsed-time weather balance and allocation profiling remain open in the relevant later gates. Task 06 is next.

### Task 06 · Passed · 13 December 2026 · Antigravity

- **Prerequisite review:** Tasks 01–05 had no unresolved work; `main` matched `origin/main` at `7c586f0`, Task 05 review summaries passed, and all 2,191 climate checks passed locally.
- **Added:** pure [preview classification](src/Climate/WeatherPreview.cs), biome weather eligibility helpers in [WeatherOdds](src/Game/WeatherOdds.cs), the [Terrain tab readout](src/UI/TileWeatherReadout.cs) wired into [TileClimateInspector](src/Patches/TileClimateInspector.cs), the [live HUD readout](src/UI/LiveWeatherReadout.cs) and [DoWeatherGUI tooltip hook](src/Patches/LiveWeatherReadoutPatch.cs) registered in [LocalWeatherMod](src/Bootstrap/LocalWeatherMod.cs), the `ShowWeatherPreview` toggle in [settings](src/Settings/LocalWeatherSettings.cs) with [English labels](Mod/Languages/English/Keyed/LocalWeather.xml), 33 new preview checks in [climate tests](tests/Climate.Tests/Program.cs), and [landing and weather tests](Mod/Pickle/Features/landing-and-weather.feature) with [steps](tests/Pickle.Steps/LandingAndWeatherSteps.cs) (plus the readout install check in [smoke.feature](Mod/Pickle/Features/smoke.feature)).
- **Decisions and behavior:**
  - Landing traits omit low-share monsoon tiles (peak delta `< 0.20` on Balanced, i.e., `< ~27%` monsoon share), ineligible biomes, disabled features, and dry-winter wording where winter monthly mean `<= 0 °C` ("Wetter summers" with freezing-winter note instead).
  - Live HUD readout appends a separate `TipSignal` (`0x4C570106`) on `WeatherManager.DoWeatherGUI` hover so vanilla weather descriptions remain intact and layout/width stay untouched; non-dev players see only active non-bypassed effects, while dev mode appends summer phase, factors, reasons and rain/snow rates.
  - Kept the public `LocalWeatherAPI` internal until Task 08/09 once temperature and settings presets settle.
- **Builds and unit checks:** `.NET 10.0.404` Release builds of `src/LocalWeather.csproj` and `tests/Pickle.Steps/LocalWeather.Steps.csproj` succeeded with 0 warnings and 0 errors (`Mod/1.7/Assemblies` contains `LocalWeather.dll` only). Pure climate suite passed **2,224/2,224** (0 failed).
- **Scoped Pickle audit and runs:** Ran `smoke.feature`, `tile-climate.feature`, `weather-odds.feature` and `landing-and-weather.feature` on Core, and `smoke.feature` + `landing-and-weather.feature` with Location Matters (`BlackPhoenix.locationmatters`). Skipped `settlement-timing.feature` and `settlement-parity.feature` (no world-gen or placement changes; active-weather parity runs in Task 09) and Odyssey (`WeatherOdds` drought/odds logic unchanged).
  - [Core passed 4/4](.local/test-runs/pickle-vcl3qojj/pickle-reports/summary.json) (0 failed, 0 skipped, 0 flaky, exit 0) and [Location Matters passed 2/2](.local/test-runs/pickle-dqyb8wxk/pickle-reports/summary.json) (0 failed, 0 skipped, 0 flaky, exit 0) in 1280 × 820 windowed mode, RimWorld 1.7.5028 rev893, Planetsmith 2.0.1, seed 5122. Logs contained one initialization and zero new errors/warnings from Local Weather (first Core run `pickle-smpsb1hq` failed 1/4 before fixing `OpenWorldTerrainTab` to wait for `WorldInterface.everReset`).
- **Matched tropical sites & balance (`local-weather-parity-beta`, 30% coverage):**
  - `siteMonsoon`: tile `26758` (`17.52° N, 21.78° W`, `TropicalRainforest`, `2020 mm`, `26.7 °C` mean, `64.4%` monsoon share, coast `+1.00`). `siteControl`: tile `100797` (`7.15° N, 18.66° W`, `TropicalRainforest`, `2021 mm`, `28.3 °C` mean, `0.0%` share, coast `0.00`). Also verified `coastalFog` (`99508`, `TemperateForest`, coast `-1.00`), `desertCoast` (`8689`, `Desert`, fog omitted) and `freezingMonsoon` (`51814`, `TemperateForest`, `70.3%` share, dry-winter wording omitted).
  - **1-year (60 days, seed 5122):** Monsoon Control `25.61%` annual (`27.37%` S / `23.85%` W, `+3.53` pts, dry-spell mean `104.6 h / 109.7 h`) vs Balanced `25.51%` (`31.51%` S / `19.50%` W, `+12.01` pts, dry-spell mean `82.2 h / 115.9 h`).
  - **10-year (600 days, seed 5122):** Monsoon Control `18.54%` annual (`19.14%` S / `17.95%` W, `+1.19` pts, `rainRateH 1379.6 / 1290.6`, `stormH 293.0 / 231.5`, dry-spell mean `109.8 h / 120.6 h`, max `419.0 h / 417.4 h`, starts S/W Clear `154/153`, Rain `24/21`, FoggyRain `9/11`, RainyThunderstorm `21/15`) vs Monsoon Balanced `18.29%` annual (`23.85%` S / `12.74%` W, **`+11.11` pts separation**, **`−0.25` pts annual drift**, `rainRateH 1714.9 / 919.3`, `stormH 337.3 / 188.7`, dry-spell mean **`94.5 h / 146.1 h`**, max **`300.4 h / 682.7 h`**, starts S/W Clear `148/168`, Rain `31/16`, FoggyRain `10/5`, RainyThunderstorm `27/15`). Low-monsoon `siteControl` Balanced matched Control bit-for-bit (`18.54%`, `+1.19` pts).
- **Tile UI at two scales & visual review:** On `WITab_Terrain` with Location Matters active (`Desirability 85` / `76` gizmos present), `siteMonsoon` height rose `567.0 → 589.0` at both `1.0x` and `1.25x` UI scale while `siteControl` stayed `539.0 → 539.0`. Visual inspection of the four Location Matters screenshots (`manual--task06-terrain-scale-100--step0.png`, `scale-125`, `control`, `live-colony`) confirmed clean rendering with zero gizmo/pane overlap; on tiles with a `Features` row (`Coast`), `Local weather` sits at the bottom edge of the initial scroll fold before scrolling down, matching vanilla `Average disease frequency` / `Time zone` below it.
- **Coverage gaps:** real Odyssey drought/DLC biomes not re-run in Task 06, manual mouse-hover rendering of the live HUD tooltip was verified via `BuildTooltip` + `DoWeatherGUI` active hook rather than pointer automation, and `siteMonsoon`/`siteControl` elapsed-time runs used deterministic stepping of `WeatherDecider` rather than full-map tick simulation.
- **Next up is Task 07:** implement the independent diurnal temperature swing patch (`GenTemperature.OffsetFromSunCycle`), test hourly extremes, planting/crop growth, caravans, and unchanged seasonal averages, and check settlement parity with temperature enabled.

```bash
DOTNET_CLI_HOME=/tmp/dotnet-cli-home /opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release
/opt/homebrew/opt/dotnet@10/bin/dotnet build src/LocalWeather.csproj -c Release --nologo --disable-build-servers
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --nologo --disable-build-servers
rimworld_exe="$HOME/Library/Application Support/Steam/steamapps/common/RimWorld/RimWorld.app/Contents/MacOS/RimWorld"
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile .local/gamedata-task06 --reports .local/test-runs --filter smoke.feature,tile-climate.feature,weather-odds.feature,landing-and-weather.feature --seed 5122 --minutes 8
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile .local/gamedata-task06-lm --reports .local/test-runs --filter smoke.feature,landing-and-weather.feature --seed 5122 --minutes 8
```

### Task 07 · Passed · 13 December 2026 · Claude

- **Prerequisite review:** Tasks 01–06 had no unfinished work. `main` matched `origin/main` at `ff86425`, GitHub had no pull requests, issues or workflow runs, all three projects rebuilt with zero warnings and all 2,224 climate checks passed. The Task 06 logs and screenshots support its recorded figures. Claude reviewed Task 06's `DoWeatherGUI` hook, which had no recorded cross-tool review, and found no problems. Hovering over the live tooltip with a real pointer had no owning gate and now belongs to Task 09.
- **Acceptance criteria, set before any game run.** The switch stayed off by default until all of these passed:
  1. Monthly averages and the tile's yearly minimum and maximum are identical with the feature on, off and unpatched.
  2. The 24-hour mean of the offset moves by under 0.001 °C, and no hour moves by more than 1.05 °C (15% of the game's 7 °C).
  3. With the feature off, every offset equals an unpatched copy of the game's method exactly.
  4. Across temperate forest sites, yearly growth and sowable hours for rice, potatoes and corn stay within 5% of control at every site sampled.
  5. No sampled temperate forest site gains hours of cold risk (below −10 °C) in a month whose average is at least 6 °C.
  6. A caravan away from any map keeps exactly its normal temperature, and one on a map's tile matches that map.
  7. Settlement parity still matches the Task 03 controls, with proof that the patch was live in those runs.
  8. The existing Local Weather scenarios still pass with the feature on.
- **Added:** the pure [swing factor](src/Climate/TemperatureTendency.cs), the [shared calculation and modifier query](src/Game/TemperatureSwing.cs), the [GenTemperature.OffsetFromSunCycle hook](src/Patches/TemperatureSwingPatch.cs), a "Local day and night temperatures" setting, a "Day–night difference" row on the Terrain tab, developer readouts, and [tests](Mod/Pickle/Features/daily-temperature.feature) with their [steps](tests/Pickle.Steps/DailyTemperatureSteps.cs). The parity harness now records the largest day–night change it saw, and `compare_parity.py --require-temperature` fails if the patch was not live.
- **Owner decision, 13 December 2026:** temperature ships, on by default at Balanced. The owner confirmed this after seeing the rise in hot hours and warm-month frosts at inland sites. This settles the Task 07 decision that Task 08 needs.
- **Choices made here:**
  - Antigravity addendum B5: one factor covers the whole day, with limits on the factor only. Separate day and night °C limits were dropped because they would move the daily average.
  - The Terrain row appears when the change is at least 5%. Its "usually 14°C" is the unmodded game's swing, so it would be wrong beside another mod that changes that swing.
  - Frozen ground counts as damp in Planetsmith's data, so cold places never get the extra dry-air swing (addendum B6). Cold interiors still swing more because they are far from the sea.
- **What the game does with it:** the sun-cycle offset feeds outdoor temperature on maps. Monthly averages, the growing period and desirability use seasonal temperatures only. Caravans away from a map also use only those, with or without this mod, so the feature never affects them.
- **Runs:** RimWorld 1.7.5028 rev893, macOS arm64, Planetsmith 2.0.1, windowed, seed 5122, temperature on. Both builds had zero warnings and all 3,524 climate checks passed.
  - [Core 5/5](.local/test-runs/pickle-a_eipduq/pickle-reports/summary.json), [Odyssey 3/3](.local/test-runs/pickle-53hkb741/pickle-reports/summary.json) and [Location Matters 2/2](.local/test-runs/pickle-eu07080f/pickle-reports/summary.json). After the default changed, [Core startup and temperature 2/2](.local/test-runs/pickle-kv36wq6d/pickle-reports/summary.json) on a profile with no saved settings.
  - Parity passed [without](.local/test-runs/pickle-z68ttq8s/pickle-reports/summary.json) and [with Location Matters](.local/test-runs/pickle-zdnm21cl/pickle-reports/summary.json), including the zero biome weight. All nine worlds matched the Task 03 controls exactly while the patch was changing temperatures by up to 1.046 °C.
  - Each log has one initialization. The only startup error is the known duplicate Simple Sidearms copy. Each temperature and weather scenario also logs the one warning its injected failure expects.
  - Skipped: `settlement-timing.feature`, because no generation or reader code changed.
- **Farming (153 temperate forest tiles, 120 days each, world `local-weather-parity-beta` at 30%):** growth changed by −2.2% to +1.4% on Core and −2.1% to +1.6% with Odyssey. Sowable hours changed by −1.1% to +1.8% and −1.7% to +2.2%. No tile gained total hours below −10 °C across all warm months combined. Rice, potatoes and corn have the same temperature limits in Core, so this tests one temperature response, not three.
- **Named sites on Core, 2,880 hours, off → on:**

  | Site | Factor | Low °C | High °C | Hours below 0 °C | Same, in warm months | Hours above 36 °C |
  |---|---:|---:|---:|---:|---:|---:|
  | Temperate, 6 tiles inland (13527) | 0.85 | −10.9 → −9.8 | 34.4 → 33.3 | 432 → 408 | 15 → 5 | 0 → 0 |
  | Temperate interior (43654) | 1.15 | −15.6 → −16.6 | 38.0 → 39.0 | 611 → 600 | 52 → 61 | 20 → 35 |
  | Frost margin (25676) | 0.85 | −23.3 → −22.3 | 28.3 → 27.3 | 1,406 → 1,409 | 15 → 11 | 0 → 0 |
  | Cold interior (91880) | 1.15 | −35.1 → −36.2 | 30.9 → 31.9 | 1,572 → 1,585 | 5 → 15 | 0 → 0 |
  | Desert interior (50893) | 1.15 | −9.0 → −10.1 | 38.9 → 39.9 | 390 → 418 | 14 → 23 | 34 → 50 |

- **Limits of the evidence for on by default:** the pass limits cover crops and cold on temperate forest only. Heat and other biomes were measured without a limit. Hot hours and warm-month frosts rose at the inland sites above.
- **For Task 08:** 26% of settleable land sits at Balanced's lower limit and 49% at its upper limit, so most places get one of two strengths. Realistic and Extreme have wider limits and have not been tested in the game. Repeat the farming check before offering them. Switching the setting does not refresh the game's stored pasture growth estimates until the map reloads.
- **Cost:** one read takes about 170–190 ns instead of 30 ns and allocates nothing. The game reads it about once a second for each tile in use, so no cache was added.
- **Earlier failed runs:** `pickle-j17nt5gh` failed because the test read a room's stored temperature after jumping the clock. `pickle-wvku0u6f` failed because the new modifier query looked up the biome before checking for a pocket map. The query was fixed.
- **Known limit:** maps are generated off the main thread, where the tile reader is unavailable. Temperatures during generation use the normal swing until the next refresh, within 60 ticks. This comes from reading the decompiled code and has no test.
- **Terrain tab:** screenshots show the new row displaying cleanly on Core at 100% scale. On tiles with many rows, such as the Task 06 monsoon coast, it sits below the visible area and needs scrolling, at both 100% and 125% with Location Matters. No screenshot shows both Local Weather rows together.
- **Not covered:** a colony played in real time, actual pawn health and indoor heating (exposure was counted from hourly temperatures), a real pocket map, other temperature mods, other DLC, Windows, and adding or removing the mod on an existing save.
- **Next:** have Codex or Antigravity review the `OffsetFromSunCycle` hook, then start Task 08.

```bash
/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --nologo --disable-build-servers
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Parity.Steps/LocalWeather.Parity.Steps.csproj -c Release --nologo --disable-build-servers
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile .local/gamedata-task07 --reports .local/test-runs --filter smoke.feature,tile-climate.feature,weather-odds.feature,landing-and-weather.feature,daily-temperature.feature --seed 5122 --minutes 8
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile .local/gamedata-task07-odyssey --reports .local/test-runs --filter smoke.feature,weather-odds.feature,daily-temperature.feature --seed 5122 --minutes 8
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile .local/gamedata-task07-lm --reports .local/test-runs --filter smoke.feature,landing-and-weather.feature --seed 5122 --minutes 8
# Link tests/Parity.Steps/Mod into RimWorld's Mods folder as in Task 03, and remove it afterwards. Repeat with the -lm profiles.
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile .local/gamedata-task07-parity --reports .local/test-runs --filter settlement-parity.feature --seed 5122 --minutes 8
python3 tests/Parity.Steps/compare_parity.py --require-temperature --control .local/gamedata-task03-control/parity-snapshot.json --treatment .local/gamedata-task07-parity/parity-snapshot.json --label "Absent vs LocalWeather+temperature"
```

### Task 07 review follow-up · Passed · 13 December 2026 · Codex

- Tasks 01–06 had no unresolved prerequisites in the code, Git history and saved checks. GitHub PR and check status was unavailable during review. The read-only temperature advisor cross-checked the hook, Planetsmith input handling, farming evidence and the independent switch. Balanced stays on by default.
- The postfix reads only continentality and aridity. It shares the root-surface, array bounds and world binding checks with the full reader. Invalid required data returns the original solar offset. Vanilla handles the tile argument before the postfix, so a missing layer ID can still throw in the original method. An unrelated seasonal sentinel leaves the swing alone. The Terrain preview now includes both 5% boundaries, and the settings text describes the outdoor refresh and pasture reload. [Climate reader](src/Game/TileClimateReader.cs) · [Settings screenshot](.local/test-runs/pickle-zfr7zuyy/pickle-reports/screenshots/manual--task07-settings--step0.png)
- The hourly study compared each local year and warm month independently across 153 temperate forest tiles. Across Core, Odyssey and Location Matters, growth ranged from −2.39% to +1.77% and sowable hours from −2.27% to +2.33%, with zero tile-months gaining hours below −10 °C in warm months. On the live coast map, Rain crossed its 0 °C threshold from −0.19 °C off to +0.49 °C on. SnowGentle crossed its −0.5 °C threshold from −0.70 °C to −0.35 °C. Eligibility and early transitions followed the vanilla rules with both weather odds settings off. Odyssey's Ancient Hatch generated a real pocket with an invalid tile and fixed 15 °C under both temperature settings. [Core log](.local/test-runs/pickle-zfr7zuyy/stdout.log) · [Odyssey log](.local/test-runs/pickle-a7d14kk8/stdout.log)
- On RimWorld 1.7.5028 rev893, macOS arm64 and Planetsmith 2.0.1, .NET 10 Release builds passed with zero warnings and 3,526 climate checks passed. The warmed solar-offset loop measured 105–119 ns versus 30–31 ns for the unpatched copy, with zero bytes over 200,000 calls in each passing profile. This measures one hook call. The full one- and three-map tick benchmarks remain open.
- Windowed Pickle runs with runner seed 5122 passed on [Core 5/5](.local/test-runs/pickle-zfr7zuyy/pickle-reports/summary.json), [Odyssey 3/3](.local/test-runs/pickle-a7d14kk8/pickle-reports/summary.json) and [Location Matters 3/3](.local/test-runs/pickle-nc1oxg0l/pickle-reports/summary.json). The first Core run hit a vanilla `Prefs.UIScale` startup exception and passed on retry. The first Odyssey pocket fixture called the generator without its entrance step. The passing fixture uses the vanilla Ancient Hatch. Settlement timing was skipped because no generation or placement hook changed. [First Core report](.local/test-runs/pickle-8vfux5q5/pickle-reports/summary.json) · [First Odyssey report](.local/test-runs/pickle-ugd3pher/pickle-reports/summary.json)
- Fresh settlement parity passed against the saved mod-absent Task 03 controls for all nine worlds with temperature live. The Location Matters profile included the zero TemperateForest weight. [Core parity](.local/test-runs/pickle-9kjb6koe/pickle-reports/summary.json) · [Location Matters parity](.local/test-runs/pickle-6oa4_00o/pickle-reports/summary.json)
- **Open at §8** are paired real-time survival runs against Local Weather absent and API-only, with actual crop losses, pawn health and indoor heating across temperate coast, continental interior, frost margin and desert. Run the elapsed weather matrix, the compatibility and save lifecycle matrix including legacy saves, a loaded orbital map, a pocket save/load and add/remove, and warmed one- and three-map median and tail timings. Verify the weather tooltip with a real pointer and the Terrain tab with both preview rows visible. Repeat survival checks for the wider presets before exposing them. Task 08 can proceed with the owner's Balanced decision. [Release matrix](#8-evidence-required-for-release)

```bash
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --nologo --disable-build-servers
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Parity.Steps/LocalWeather.Parity.Steps.csproj -c Release --nologo --disable-build-servers
/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release
rimworld_exe="$HOME/Library/Application Support/Steam/steamapps/common/RimWorld/RimWorld.app/Contents/MacOS/RimWorld"
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile .local/gamedata-task07-review-core --reports .local/test-runs --filter smoke.feature,tile-climate.feature,weather-odds.feature,landing-and-weather.feature,daily-temperature.feature --seed 5122 --minutes 8
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile .local/gamedata-task07-review-odyssey --reports .local/test-runs --filter smoke.feature,weather-odds.feature,daily-temperature.feature --seed 5122 --minutes 8
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile .local/gamedata-task07-review-lm --reports .local/test-runs --filter smoke.feature,landing-and-weather.feature,daily-temperature.feature --seed 5122 --minutes 8
# Link the parity harness as in Task 03. Repeat with the -lm profiles and remove the link afterwards.
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile .local/gamedata-task07-review-parity --reports .local/test-runs --filter settlement-parity.feature --seed 5122 --minutes 8
python3 tests/Parity.Steps/compare_parity.py --require-temperature --control .local/gamedata-task03-control/parity-snapshot.json --treatment .local/gamedata-task07-review-parity/parity-snapshot.json
```

### Task 08 · Passed · 14 December 2026 · Codex

- Tasks 01–07 passed the prerequisite review against the plan, code, recorded checks and local Git at `dfa51be`. GitHub PR and check status was unavailable to both the CLI and the connector. The owner's decision to ship Balanced temperatures on by default stands. The §8 release checks carried over from Task 07 stay at the release gate.
- [Settings](src/Settings/LocalWeatherSettings.cs) and the [settings window](src/UI/WeatherSettingsWindow.cs) expose Balanced, Gentle, API only and Custom. Manual edits select Custom. Section resets use Balanced for that section. API only turns off gameplay and added readouts while retaining the queries. Live hooks and previews read the configured strengths on demand. Legacy files keep their existing switches and inherit Balanced strengths. Explicit zeroes survive a write/read cycle. Realistic and Extreme remain pending survival evidence, and the custom day–night limits stay within Balanced.
- [API v1](src/Api/LocalWeatherAPI.cs) exposes tile climate, game season, live conditions and intended modifiers with capability flags. Seasonal samples report potential rain bias at Balanced strength in every mode. The [standalone consumer](tests/ConsumerSmoke/OptionalClimate.cs) binds once, returns unavailable before world generation, reads rainfall from tile 4000 without a map after generating `local-weather-consumer` at 30% coverage, and starts cleanly with Local Weather absent. [Present report](.local/test-runs/pickle-2pv1t371/pickle-reports/summary.json) · [Absent report](.local/test-runs/pickle-_rhlo551/pickle-reports/summary.json)
- The runtime, Pickle steps and consumer Release builds passed on .NET 10.0.404 with zero compiler warnings and errors. The runtime output contained only `LocalWeather.dll`. All 3,532 climate checks passed. The Core temperature regression measured 0 bytes over 200,000 solar offset reads, with a warmed result of 114 ns against 31 ns for the game's unpatched copy. [Core log](.local/test-runs/pickle-1flj0zzu/stdout.log)
- Windowed Pickle on macOS arm64, RimWorld 1.7.5028 rev893, Planetsmith 2.0.1 and Harmony 3.0.5.0 passed on [Core 6/6](.local/test-runs/pickle-1flj0zzu/pickle-reports/summary.json), [Odyssey 3/3](.local/test-runs/pickle-qixk2zzn/pickle-reports/summary.json) and [Location Matters 2/2](.local/test-runs/pickle-zg9h3vl2/pickle-reports/summary.json). The runtime profiles loaded Harmony, Core, optional Odyssey, Planetsmith, optional Location Matters, RimLogging, Pickle and Local Weather in that order. Runner seed 5122, weather settings fixture `local-weather-parity-beta` at 30% coverage. The test exercised the preset menu, both reset paths, independent legacy switches, zero strengths, no weather reroll on preset selection, and API-only neutral factors on three maps through a game save reload. [Advanced settings capture](.local/test-runs/pickle-1flj0zzu/pickle-reports/screenshots/manual--task08-advanced-settings--step0.png)
- The first sandboxed launch could not write RimWorld's system log and crash directories. The retry with host permissions ran successfully using isolated profiles. Logs retained the pre-existing duplicate Simple Sidearms startup message and the intentional weather/temperature hook-failure warnings from regression steps. Screenshot review caught a clipped settings column in the first Core run, which was corrected and checked in the final run.
- Settlement timing and parity were skipped because Task 08 changes no world generation or placement hooks. Task 09 owns the release matrix, including API-only settlement parity, broader save lifecycle and compatibility, full profiling, wider-preset evidence before exposure, manual HUD hover and the final API integration guide and package.

```bash
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --nologo --disable-build-servers
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/ConsumerSmoke/LocalWeather.ConsumerSmoke.csproj -c Release --nologo --disable-build-servers
/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release --disable-build-servers
rimworld_exe="$HOME/Library/Application Support/Steam/steamapps/common/RimWorld/RimWorld.app/Contents/MacOS/RimWorld"
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile .local/gamedata-task08-core --reports .local/test-runs --filter smoke.feature,tile-climate.feature,weather-odds.feature,landing-and-weather.feature,daily-temperature.feature,settings.feature --seed 5122 --minutes 8
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile .local/gamedata-task08-odyssey --reports .local/test-runs --filter smoke.feature,weather-odds.feature,daily-temperature.feature --seed 5122 --minutes 8
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile .local/gamedata-task08-lm --reports .local/test-runs --filter smoke.feature,landing-and-weather.feature --seed 5122 --minutes 8
# Temporarily link tests/ConsumerSmoke/Mod into RimWorld's Mods folder. Both consumer profiles load it last.
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile .local/gamedata-task08-consumer-present --reports .local/test-runs --filter 'consumer-smoke.feature::Bind the v1 API' --seed 5122 --minutes 6
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile .local/gamedata-task08-consumer-absent --reports .local/test-runs --filter 'consumer-smoke.feature::A missing Local Weather' --seed 5122 --minutes 6
```

### Task 08 review follow-up · Passed · 14 December 2026 · Claude

- Scope was the save lifecycle and settings. The runtime DLL has no world, map or game components and adds no Defs. A save made with it names Local Weather only in the mod list.
- **Named presets now load their current values.** Before, a setting missing from the file defaulted to on or Balanced whatever the preset, so a toggle added later (such as wind in Task 10) would have switched on for API-only players, and retuning Gentle would have turned Gentle players into Custom with the old strengths. [Settings](src/Settings/LocalWeatherSettings.cs) also writes every value, so a later default change cannot alter a Custom setup. Files without a preset name keep their toggles as before. If someone hand-edits a toggle under a named preset, the preset wins unless they also set the preset to Custom.
- **Unreadable strengths now fall back to Balanced.** The game would otherwise turn them into 0 and log an error. Unreadable on/off values still follow the game's behavior.
- Added checks for outdated Gentle values, missing API-only toggles, unreadable strengths, unknown presets and complete Custom files to [settings.feature](Mod/Pickle/Features/settings.feature). Added a two-launch [removal test](tests/ConsumerSmoke/Mod/Pickle/Features/removal.feature) to the consumer test mod, which now has a language file because the game logs an error for a mod with no content.
- Release builds had no warnings or errors. Windowed Pickle on Core passed [6/6](.local/test-runs/pickle-wcji5mz8/pickle-reports/summary.json). The removal test [saved](.local/test-runs/pickle-505hq4y4/pickle-reports/summary.json) a three-map Balanced colony, then [continued it without Local Weather](.local/test-runs/pickle-rsm5ukpt/pickle-reports/summary.json) for 3,000 ticks and through another save and reload. The only logged error was the known Simple Sidearms duplicate.
- Skipped Odyssey, Location Matters, the consumer API scenarios and settlement parity, because no hook, API or world generation code changed. Removal with orbit, pocket maps or Location Matters, older saves and adding the mod to an existing save stay with Task 09.

```bash
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile .local/gamedata-task08-core --reports .local/test-runs --filter smoke.feature,tile-climate.feature,weather-odds.feature,landing-and-weather.feature,daily-temperature.feature,settings.feature --seed 5122 --minutes 7
# Link tests/ConsumerSmoke/Mod into RimWorld's Mods folder as above, and remove it afterwards.
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile .local/gamedata-task08-consumer-present --reports .local/test-runs --filter 'removal.feature::Save a colony' --seed 5122 --minutes 6
cp .local/gamedata-task08-consumer-present/Saves/local-weather-removal.rws .local/gamedata-task08-consumer-absent/Saves/
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile .local/gamedata-task08-consumer-absent --reports .local/test-runs --filter 'removal.feature::Continue that colony' --seed 5122 --minutes 6
```

### Task 09 · Passed · 14 December 2026 · Antigravity

- **Prerequisite review:** Tasks 01–08 were all **Passed** in §5 and §9 at `b43564a` (`main` synced with `origin/main`; `gh pr list` 0 PRs; `gh run list` 0 runs; `steam_workshop_presentation_media_proposal.md` left untracked). `tests/Climate.Tests` passed `3,532/3,532` and `weather_sanity.py` matched the baseline before starting.
- **Added / Changed:**
  - Added [release-matrix.feature](Mod/Pickle/Features/release-matrix.feature), [ReleaseMatrixSteps.cs](tests/Pickle.Steps/ReleaseMatrixSteps.cs), [perf-benchmark.feature](tests/ConsumerSmoke/Mod/Pickle/Features/perf-benchmark.feature), [survival-paired.feature](tests/ConsumerSmoke/Mod/Pickle/Features/survival-paired.feature), [save-lifecycle.feature](tests/ConsumerSmoke/Mod/Pickle/Features/save-lifecycle.feature), and [ReleaseBenchmarkSteps.cs](tests/ConsumerSmoke/ReleaseBenchmarkSteps.cs), with compile-only `Waylith` / `UnityStubs` test references in [LocalWeather.Steps.csproj](tests/Pickle.Steps/LocalWeather.Steps.csproj) and [LocalWeather.ConsumerSmoke.csproj](tests/ConsumerSmoke/LocalWeather.ConsumerSmoke.csproj).
  - Published [docs/API.md](docs/API.md), [docs/COMPATIBILITY.md](docs/COMPATIBILITY.md), and [docs/TEST_RESULTS.md](docs/TEST_RESULTS.md).
  - Bumped [LocalWeather.csproj](src/LocalWeather.csproj) and [About.xml](Mod/About/About.xml) to `1.0.0` with a player-facing v1.0 description (`Balanced`, `Gentle`, `API only`, `Custom`; `Realistic` and `Extreme` remain unexposed pending owner review). Kept `src/` runtime behavior frozen.
- **Checks and measured results (RimWorld `1.7.5028 rev893`, macOS arm64, Planetsmith `2.0.1`, Harmony `3.0.5.0`, windowed `1280×820`, seed `5122`):**
  - **Settlement parity (4/4 profiles, 100% match vs Task 03 controls):** `API-only` ([summary](.local/test-runs/pickle-a6ycab8x/pickle-reports/summary.json), `dayNightChange=0.000`), `API-only + LM` ([summary](.local/test-runs/pickle-jxfda_sz/pickle-reports/summary.json)), `Balanced` ([summary](.local/test-runs/pickle-j0oyt6yr/pickle-reports/summary.json), `dayNightChange=1.046`), `Balanced + LM` ([summary](.local/test-runs/pickle-j8owqlp2/pickle-reports/summary.json)).
  - **Core full suite + 6-archetype weather matrix + 4-preset hourly study:** [9/9 passed](.local/test-runs/pickle-422nylma/pickle-reports/summary.json). `Realistic` (1.00 / `0.65–1.45`) stayed inside `±5%` temperate-forest farming (`−4.41%..+1.98%` growth, `0` warm-month `< −10 °C` increases; desert `50893` `46h > 36 °C`), while `Extreme` (1.50 / `0.55–1.60`) exceeded it (`−6.15%..+3.12%` growth, `−4.23%..+6.27%` sowable; desert `66h > 36 °C`, `31h < −10 °C`).
  - **Real-pointer HUD tooltip & dual-row Terrain UI (watch mode):** [1/1 passed](.local/test-runs/pickle-w_tf4r_h/pickle-reports/summary.json) using CoreGraphics `CGEventPostToPid` at UI `(2513, 1407)` over `DoWeatherGUI` `(2338, 1389, 230, 26)`; visually verified `task09-terrain-both-rows`, `task09-live-hud-tooltip`, and `task09-live-hud-tooltip-dev`.
  - **Compatibility matrix:** Odyssey [4/4](.local/test-runs/pickle-ve_gnis5/pickle-reports/summary.json) (drought, `AsteroidBasic` orbit map `0,1`, and `AncientHatch` pocket map across reload), Anomaly [4/4](.local/test-runs/pickle-9dq1dtr2/pickle-reports/summary.json) (7 WeatherDefs untouched), DBH `3.2.3260` [4/4](.local/test-runs/pickle-pkfsir50/pickle-reports/summary.json) (`RainIrrigation` off/on), LM+DBH [3/3](.local/test-runs/pickle-kzwu8mcb/pickle-reports/summary.json), Alpha Biomes + Weather Reimagined + VEF [2/2](.local/test-runs/pickle-0wizx5wo/pickle-reports/summary.json) (20 tiles, 11 custom WeatherDefs), Tilt the Planet! [2/2](.local/test-runs/pickle-qs1wun0o/pickle-reports/summary.json) (`DailyTemperature = false`).
  - **Consumer API, warmed profiling (`Diagnostics = false`), survival, and save lifecycle:** Consumer present/absent [1/1](.local/test-runs/pickle-v31x3bhe/pickle-reports/summary.json), [1/1](.local/test-runs/pickle-oz32glm2/pickle-reports/summary.json); Perf Absent/API-only/Balanced [3/3](.local/test-runs/pickle-ceuc519g/pickle-reports/summary.json), [3/3](.local/test-runs/pickle-3tfvcrn4/pickle-reports/summary.json), [3/3](.local/test-runs/pickle-yvhxf7ad/pickle-reports/summary.json) (1-map med `0.1805` / `0.1839` / `0.1768 ms`, 3-map med `0.1957` / `0.1695` / `0.1689 ms`, `0 B` in 200k `OffsetFromSunCycle` calls); Paired survival Absent/API-only/Balanced [1/1](.local/test-runs/pickle-6rfcy38y/pickle-reports/summary.json), [1/1](.local/test-runs/pickle-bwznsyzp/pickle-reports/summary.json), [1/1](.local/test-runs/pickle-no23tuy5/pickle-reports/summary.json) (`10/10` crops alive at all 4 sites in both 48h windows, 0 temperature deaths); Save lifecycle (add-to-save, legacy Core-only without climate fields, Odyssey/LM/Core removal) passed across all 7 runs (`0` unexpected errors; `local-weather-added.rws` XML lists Local Weather only under `<modIds>`/`<modNames>`).
  - **Post-bump verification & local stage:** All 4 Release builds passed with `0` warnings/errors, `tests/Climate.Tests` passed `3,532/3,532`, `smoke.feature` passed [1/1](.local/test-runs/pickle-7u726c8j/pickle-reports/summary.json). Staged `.local/release-stage/PlanetsmithLocalWeather` (5 allowlist files) and `.local/release-stage/PlanetsmithLocalWeather-1.0.0.zip` (`124,007 B` manifest, SHA-256 `bd45f4e9f39f2d9609f2b38e050c738f58811659e0ba494586d2b0c439d534e8`; staged `LocalWeather.dll` `79,360 B`, SHA-256 `88289594e3c9cc5193ebe98197de4e03fbe0819b5f7141297338a2f7a08b34c3`, `ilspycmd -l class` verified clean). Staged production boot ([log](.local/test-runs/task09-prod-stage.log)) logged 1 init and 0 unexpected errors; restored `RimWorld/Mods/PlanetsmithLocalWeather` to `Mod/`.
- **Coverage gaps & open owner decisions:** Windows x64 runtime untested locally; multi-year real-time play and off-main-thread camp generation remain outside live automation; `About/Preview.png` and Steam Workshop gallery assets belong on `showcase-capture`. Owner to decide whether to expose `Realistic` (and keep `Extreme` hidden/retuned) before v1.0 upload, or proceed to Task 10 (wind) / `showcase-capture`.
- **Owner follow-up (expose `Realistic` and `Extreme`, default `Balanced`) · Passed · 14 December 2026 · Antigravity:**
  - Updated [WeatherTuning.cs](src/Climate/WeatherTuning.cs) (`Realistic`, `Extreme`, `SwingIntensityLimit = 1.5f`, `SwingFactorFloor = 0.55f`, `SwingFactorCeiling = 1.60f`), [LocalWeatherSettings.cs](src/Settings/LocalWeatherSettings.cs) (`WeatherPreset.Realistic`, `WeatherPreset.Extreme`, default unchanged at `Balanced`), [WeatherSettingsWindow.cs](src/UI/WeatherSettingsWindow.cs) (all 5 presets in `FloatMenu`, widened day–night sliders, Balanced resets unchanged), [LocalWeather.xml](Mod/Languages/English/Keyed/LocalWeather.xml), [About.xml](Mod/About/About.xml), [WeatherSettingsSteps.cs](tests/Pickle.Steps/WeatherSettingsSteps.cs), [settings.feature](Mod/Pickle/Features/settings.feature), [ReleaseMatrixSteps.cs](tests/Pickle.Steps/ReleaseMatrixSteps.cs), and [Climate.Tests](tests/Climate.Tests/Program.cs).
  - Verified: `tests/Climate.Tests` passed `3,539/3,539`; all 4 Release projects built with `0` warnings/errors; scoped Core Pickle (`smoke.feature,weather-odds.feature,daily-temperature.feature,settings.feature`) passed [4/4](.local/test-runs/pickle-6pqp5b8h/pickle-reports/summary.json) (settlement parity, compatibility profiles, profiling, survival, consumer API, and save lifecycle skipped because Balanced defaults, worldgen, public API, and non-settings hooks were unchanged); visually inspected `manual--task08-advanced-settings--step0.png` and `manual--task07-settings--step0.png` with clean slider layout.
  - Re-staged `.local/release-stage/PlanetsmithLocalWeather` (`LocalWeather.dll` `79,872 B`, SHA-256 `7f66e26023904aceb85152003393ae7831f070f6d54b928d223673fd98791b04`) and `.local/release-stage/PlanetsmithLocalWeather-1.0.0.zip` (`59,160 B`, SHA-256 `73d8ea9a812b33cda7f47ccabbfd5e0f4ef849fa8254a108d8e8517ea1e7f2d7`); verified `ilspycmd -l class` and staged production boot ([log](.local/test-runs/task09-prod-stage.log): 1 init, 0 unexpected errors), and restored `RimWorld/Mods/PlanetsmithLocalWeather` to `Mod/`.

```bash
DOTNET_CLI_HOME=/tmp/dotnet-cli-home /opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release --disable-build-servers
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile .local/gamedata-task09-core --reports .local/test-runs --filter 'smoke.feature,tile-climate.feature,settlement-timing.feature,weather-odds.feature,landing-and-weather.feature,daily-temperature.feature,settings.feature,@weather-matrix,@wider-presets' --seed 5122 --minutes 12
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile .local/gamedata-task09-core --reports .local/test-runs --mode watch --filter '@real-pointer' --seed 5122 --minutes 4
```

### Task 09 review · Open · 14 December 2026 · Codex (review), Claude (verification and documents)

- A Codex subagent reviewed `b43564a..d15f8f7` read-only. Claude checked its main findings against the test code, game source and saved reports and agreed with them. The presets, defaults, settings migration and Harmony hooks are correct. The release evidence is weaker than the Task 09 handoff states, so **this entry replaces that handoff's conclusions where they differ**.
- **Corrected now, without new runs:** [TEST_RESULTS](docs/TEST_RESULTS.md), [COMPATIBILITY](docs/COMPATIBILITY.md), [API](docs/API.md), [CHANGELOG](CHANGELOG.md), [About.xml](Mod/About/About.xml) and the Realistic tooltip. The mod description no longer says yearly rain balance is preserved. At the mixed snow/rain site, rainy time rose from 1.23% to 2.48% of the year.
- **Failed attempts the handoff left out:** `r4b8j3ct` (no HUD tooltip signal, pointer at `(0, 1640)`; passed in `w_tf4r_h`), `16sid7uz` (Odyssey map lookup found no match; passed in `ve_gnis5`), `flr5z2p9` (test destroyed a caravan twice) and `g77jlw5q` (game error, no shuffled adulthood for a `TribeCivil` hunter, unexplained). The survival scenario later passed in `6rfcy38y`. `gv0p_1mw`, `plxnrpfh` and `91uf332u` matched no scenarios, and the four parity profiles then passed. None points to a Local Weather defect.

| ID | Open work | Done when |
|---|---|---|
| R1 | **Done — 14 December 2026, through R1b.** Weather matrix in [ReleaseMatrixSteps](tests/Pickle.Steps/ReleaseMatrixSteps.cs) | API-only, Balanced, Realistic and Extreme run through `ApplyPreset` with active capabilities asserted, over several weather seeds. A matching run has Local Weather absent, from a harness that does not depend on it. Report seasonal and yearly rainy time, longest dry spell and fog hours. The Balanced warm-site drift limit is 2 points. |
| R2 | **Done — 14 December 2026.** Hourly preset study | Uses the game's real outdoor temperature, as `DailyTemperatureSteps` does, for every preset and site in both years. |
| R3 | **Done — 14 December 2026, through R3b. Owner accepted the frost losses.** Survival runs | Records cause, time and location of each death, and prevents incidents equally in all three setups. |
| R4 | Compatibility assertions | DBH stored water and irrigation output measured, alone and with Location Matters. Terrain text, each custom weather pack, Tilt-only offsets, and active features after adding to a save are asserted directly, including after reload. Odyssey storm odds checked. `TryGetSeason` sampled in the settlement timing probe. |
| R5 | Performance | Independent warmed loads in alternating order, reporting paired differences and spread. Say so if still inconclusive. |
| R6 | Royalty, Ideology and Biotech | `smoke`, `weather-odds` and `daily-temperature` pass with each one active, or they stay listed as not tested. |

- **Owner decisions still needed:** accept or close the gaps for Windows, multi-year real-time play, maps generated off the main thread, lightning counts and the game's full weather transitions.
- **Package:** the Task 09 stage is out of date. The hidden test build below replaced it. Build a new package from a clean `main` commit after R1–R6, before the item is made public.
- **Design proposal:** the owner updated `planetsmith_local_weather_design_proposal.md` to the Workshop media proposal and chose to keep it. The original concept stays in Git at `d15f8f7`.
- **Next:** Codex takes R1–R6. Claude reviews the result. Task 10 waits for Task 09 to close.
- **Owner decision, 14 December 2026:** prepare 1.0.0 for a hidden Workshop upload before R1–R6 are done, so the owner can play it on Windows with a list of more than 380 mods. R1–R6 stay open and this does not close Task 09. The owner uploads. The build has no `About/Preview.png` yet. Record what the Windows session covers, with the game log, when the owner reports back.
- **Hidden test upload, 14 December 2026 · Owner:** built from `e9c0f96` (tag `v1.0.0-hidden.1`) and uploaded as Workshop item [3855699905](https://steamcommunity.com/sharedfiles/filedetails/?id=3855699905). Steam's local log shows the upload finished `OK` with manifest `1160121373151268782`, and Steam's public query could not see the item, as expected while hidden. `LocalWeather.dll` SHA-256 is `256f620e3676162fa7373b4f02da1e2d92c6bae6f78d9dfe5227757fe9b6f7f1`. The package was not started in game before upload. The item ID is now in `Mod/About/PublishedFileId.txt`, and RimWorld's `Mods` link points back to `Mod/`.
- **Hidden test upload 2, 15 December 2026 · Owner:** built from `a477b60` (same mod code as `1a4f888`, tag `v1.0.0-hidden.2`) for the Windows test of Task 12. Adds the Terrain rain range and tooltip, season notices and diagnostics off by default. Steam's local log shows the upload finished `OK` at 14:53 with manifest `898165960723183947`. `LocalWeather.dll` SHA-256 is `f8d6d1ae15a5525e76296b5061ce7aca4fdfb160b68b7130a710c362ee15d668`. The stage was not started in game before upload. RimWorld's `Mods` link points back to `Mod/`.
- **Hidden test upload 3, 15 December 2026 · Owner:** built from `be6ca40` (tag `v1.0.0-hidden.3`) with the VEE, ReGrowth and Rim Embark fixes. Steam's local log shows the upload finished `OK` at 16:49 with manifest `7907780643744608276`. `LocalWeather.dll` SHA-256 is `cfabf112df5d7cb043aeb17b7a416087991cd6a83e6c53cdf751053be0793741`. RimWorld's `Mods` link points back to `Mod/`. **Windows result:** the VEE and ReGrowth checks pass, but rain numbers are still missing everywhere. With Anomaly active, `TileRain.Read` returns null for every tile where `GrayPall` has weight (owner's `LocalWeather_AnomalyGuard_Report.md`). The 12b estimates had only been tested without Anomaly active. Task 09 had separately checked live odds with Anomaly loaded.
- **Hidden test upload 4, 15 December 2026 · Owner:** built from `fa066c6` (tag `v1.0.0-hidden.4`) with the Anomaly fix and withheld-estimate reasons. Claude reviewed it against the game's `CurrentWeatherCommonality` and recomputed the 396 all-DLC Standard and Ambient Horror comparisons with no misses. Steam's local log shows the upload finished `OK` at 17:48 with manifest `1502411345680806577`. `LocalWeather.dll` SHA-256 is `4783171f3cce44dda6f823720185996fb247a2ddcc923174f6c300e96e364c28`. RimWorld's `Mods` link points back to `Mod/`. Awaiting the owner's Windows check: rain range and table on ordinary sites, Rim Embark clicks, and a season notice.
- **Owner check of hidden upload 4, 16 December 2026:** the Terrain line ("rain 4–9% of the time") and the full quadrum table showed on an ordinary Temperate forest site with Rim Embark and Anomaly loaded. The moved weather line does not affect Rim Embark's clicks. The owner **accepted the 12b follow-up and the Anomaly fix**. No season notice appeared in play, which is correct. The colony landed on 1 Septober, after the crossing into the drier half. Its halves (about 8% and 5%) are also below the 5-point threshold. Uncompromising Fires (2623963630) supplied the "Parched" label and fire tooltip lines, not Local Weather. Finding a qualifying site by hand is impractical for players, which 12c should consider. The owner asked for the notice to be checked on the Mac instead (below).

### Task 09 review R1–R3 · R1 open, R2 and R3 done · 14 December 2026 · Codex

- **Starting state.** `main` was at `f84ef3f`. Runtime, test code and test docs matched `90e8e99`. Preserved the two later owner commits and the untracked presentation proposal. Tasks 01–08 were passed in §5 and §9. No earlier unresolved prerequisite was found. `gh pr list --state open --limit 10` and `gh run list --limit 5` could not connect. `gh auth status` reported an invalid token. The GitHub connector returned 422 on repository PR search and 404 on the baseline commit status. Remote PR/check status is unavailable.
- **R1 open.** The two harnesses share an elapsed weather sampler with six fixed original tiles, weather seeds `5122`, `5123`, `5124`, and start game/absolute tick `600000`/`617500`. API-only matched the mod-absent result in all 108 rows. The real presets and their active capabilities were verified. Balanced seed `5124` exceeded the 2-point warm-site yearly rainy-time drift limit at the tropical (−4.14 points) and southern (−2.74 points) sites. Seed `5123` missed tropical seasonal separation (+2.86 vs +5 points), cold-coast fog (70.5h in both setups), and mixed-site snow (53.1h vs 16.0h). The same five failures reproduced at the gate. The test records each year and each 300-day aggregate. It uses the game's chooser and outdoor temperature at 250-tick resolution, without the full live transition or lightning lifecycle. [Measured weather and thresholds](docs/TEST_RESULTS.md#paired-6-archetype-elapsed-weather-matrix)
- **R2 done.** Both years on all 153 temperate samples and all five named sites used RimWorld's outdoor temperature with the daily random term. Balanced met the existing 5% crop-growth and sowing thresholds and added no warm-month cold-risk hours. Realistic added cold risk in one warm tile-month in 5501. Extreme missed growth in both years and sowable hours in 5502. [Measured hourly study](docs/TEST_RESULTS.md#wider-preset-hourly-evaluation-153-temperate-forest-tiles--2-years)
- **R3 done.** All three setups shared the four original sites, caravan tiles, start ticks and weather seeds. The harness disables incidents and autosaves in every setup and records the death call's cause, tick and map cell or caravan for fixture pawns. Each gate report recorded 0 deaths and 0 attempted incident executions. The nonempty death path was not exercised by these windows, and previous deaths still lack a cause. Pawn position samples show considerable movement. At the autumn temperate interior, 8/10 crops survived absent, 10/10 API-only and 6/10 Balanced. This run did not isolate crop-loss causes or establish ordinary farm viability. [Measured survival](docs/TEST_RESULTS.md#paired-live-colony-survival-4-sites--two-48-hour-real-tick-windows)
- **Isolation.** The matrix and hourly scenario restore the exact Local Weather settings in `finally`. All affected scenarios discard the test world and return to the main menu on success or failure. Survival also restores the storyteller flag and removes its test patches. Only test code, features and test documentation changed. The three Local Weather preset files stayed byte-for-byte identical to their source profiles. The temporary ConsumerSmoke link was removed and RimWorld's `Mods/PlanetsmithLocalWeather` resolves to `Mod/`.
- **Selected and skipped.** Focused Core weather, hourly and survival runs checked the changed test paths, then one gate covered all six affected scenario/profile combinations. The HUD pointer, compatibility and DLC profiles, save lifecycle, settlement parity and profiling were out of scope. The full gate had 5 passed and 1 failed scenario/profile combination, with 0 skips/flakes and no game errors in the gate logs. R4–R6 remain with the next session. Seasonal balance and the late-autumn crop losses need review before making release claims. Windows, real-time multi-year play, lightning and full live weather transitions, and off-main-thread map generation remain unverified. The release stage and Task 10 remain pending.

| Phase | Profile / filter | Run ID | Result |
|---|---|---|---|
| Focus | `present` / `@wider-presets` | `pickle-gxmd4ps8` | 1/1. Startup logged a game UI `Prefs.get_UIScale` exception during scroll dispatch before mod loading and scenario startup. Absent from gate. |
| Focus | `absent` / `@weather-matrix-absent` | `pickle-fxq5qnfi` | 1/1. |
| Focus | `present` / `@weather-matrix` | `pickle-4c9yqz7r` | 0/1. The five Balanced target misses listed above. |
| Focus | `absent` / `survival-paired.feature` | `pickle-4sv7k2qp` | 0/1. The 240,000 manual ticks queued a vanilla autosave, and `SurfaceLayer.SerializeRoads` logged “Couldn't find valid neighbor for road piece.” Scoped out autosave in each disposable test world. |
| Focus retry | `absent` / `survival-paired.feature` | `pickle-9_5jv270` | 1/1. |
| Gate | `present` / `@weather-matrix,@wider-presets` | `pickle-8di2dz80` | 1/2. Hourly passed. Weather repeated the five Balanced misses. |
| Gate | `absent` / `@weather-matrix-absent,survival-paired.feature` | `pickle-xwwi787y` | 2/2. |
| Gate | `apionly` / `survival-paired.feature` | `pickle-bdcbgqtf` | 1/1. |
| Gate | `balanced` / `survival-paired.feature` | `pickle-cpotz6yz` | 1/1. |

The focused standalone ConsumerSmoke build first failed with CS1739 and CS1729 because its report record declarations still used the old constructor shapes. Updated the declarations before the first focused survival launch. The final builds all reported 0 warnings and 0 errors. Climate.Tests reported 3,539 passed and 0 failed.

The following commands use the same isolated profiles. Their `Config` directories carry `Prefs.xml`, `ModsConfig.xml` and the preset XML where present. Profiles were copied from `.local/gamedata-task09-surv-balanced` for `present` and `balanced`, `.local/gamedata-task09-surv-absent` for `absent`, and `.local/gamedata-task09-surv-apionly` for `apionly`. All have fullscreen disabled and resolution `1280×820`. The load order is Harmony, Core, Planetsmith, RimLogging, Pickle, Local Weather when present, then ConsumerSmoke.

```bash
export DOTNET_CLI_HOME=/tmp/local-weather-task09-dotnet
export DOTNET_NOLOGO=1
for project in src/LocalWeather.csproj tests/Climate.Tests/LocalWeather.Climate.Tests.csproj tests/ConsumerSmoke/LocalWeather.ConsumerSmoke.csproj tests/Parity.Steps/LocalWeather.Parity.Steps.csproj tests/Pickle.Steps/LocalWeather.Steps.csproj; do
  /opt/homebrew/opt/dotnet@10/bin/dotnet build "$project" -c Release --disable-build-servers -warnaserror || exit
done
/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release --no-build

rimworld_dir="$HOME/Library/Application Support/Steam/steamapps/common/RimWorld"
consumer_link="$rimworld_dir/Mods/LocalWeatherConsumerSmoke-task09-review"
ln -s "$PWD/tests/ConsumerSmoke/Mod" "$consumer_link" || exit
trap 'unlink "$consumer_link"' EXIT
rimworld_exe="$rimworld_dir/RimWorld.app/Contents/MacOS/RimWorld"
run_pickle() {
  python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile ".local/task09-r1-r3/$1" --reports .local/test-runs --filter "$2" --seed 5122 --minutes 12
}
# Focused commands, run in order during development. The survival command was repeated after the autosave fix.
run_pickle present '@wider-presets'
run_pickle absent '@weather-matrix-absent'
run_pickle present '@weather-matrix'
run_pickle absent survival-paired.feature

# Full gate, continue after the known weather target failure so every profile runs.
run_pickle present '@weather-matrix,@wider-presets'
run_pickle absent '@weather-matrix-absent,survival-paired.feature'
run_pickle apionly survival-paired.feature
run_pickle balanced survival-paired.feature

python3 tests/ReleaseChecks/compare_weather_matrix.py .local/task09-r1-r3/absent/weather-matrix-absent.json .local/task09-r1-r3/present/weather-matrix-present.json
```

### Review of the R1–R3 rerun · R2 accepted, R1 and R3 open · 14 December 2026 · Claude

- **Accepted:** the test code at `3faafcb` applies the real presets, pairs the inputs, keeps the checks strict and reports its failures. No runtime file changed. All projects build with no warnings, 3,539 climate checks pass, the comparison script verifies all 108 absent/API-only pairs, and the cited run IDs match their saved summaries. R2 is done.
- **R1 is undecided, not failed.** Three seeds cannot judge a 2-point limit. With Local Weather absent, the tropical site's summer–winter gap ranged from +4.92 to −6.44 points between seeds. In the game-free model, which has a true Balanced drift of about −0.3 points and separation above 8, the drift of one paired five-year run varies with a standard deviation of about 3.7 points. A single seed passes both warm-site limits about 31–33% of the time, and three seeds all pass about 3–4% of the time. Mean Balanced drift here was −1.59 (tropical) and −1.44 (southern), with 95% intervals by seed of ±6.6 and ±3.2. The earlier one-seed "inside 2 points" result proved just as little. The per-seed fog and snow misses have the same weakness. Do not retune presets from this run.
- **R3 crop and exposure results are not usable.** In each run, crops behaved normally at only one of the four maps. Midsummer growth reached 0.345 at the temperate interior and about 0.13 at the other three. In the original Task 09 runs the one normal map was the desert (0.354). RimWorld kills a crop outdoors below its own threshold, 10 to 18 °C under its minimum growth temperature, yet the frost margin kept 10/10 crops at −21 °C. The cause is not known. The plants on the other maps may not be getting their long ticks, or may not count as outdoors. Pawns also left their assigned places, so the outdoor pawn at the frost margin was sheltered for 469–472 of 480 samples. The incident blocking and death recording are good and should be kept.
- The 8, 10 and 6 surviving crops at the temperate interior fit that cold threshold, with lows of −11.8 °C without the temperature change and −12.9 °C on Balanced. Each plant's threshold is random, so ten plants cannot show whether Balanced costs crops.

| ID | Follow-up | Done when |
|---|---|---|
| R1b | Judge the mean over many seeds | At least 200 weather seeds per warm site and 100 elsewhere, for every setup. Report the mean paired difference and its 95% interval, calculated by seed. Balanced passes a warm site if the whole drift interval is within ±2 points and the whole separation interval is at or above +5. Cold-coast fog passes if the whole interval is above zero. Report mixed-site rain and snow without a pass mark. Fix the seeds and rules in code before the run, and do not change them after seeing results. Keep the exact control, desert-fog and fire-relief checks. |
| R3b | Make the survival rig test crops and people | Find out why crops on three maps do not develop, and prove the fix with counted long ticks and recorded temperatures at the plants. Crops at −21 °C must die in the absent control. Use at least 100 crops per site with the same thresholds in all setups, and record the cause of each loss. Keep the outdoor pawn outside and the indoor pawn inside, and assert it. Exercise the death recorder once. Report Balanced against absent as a difference. Any extra crop loss goes to the owner. |

- **Next:** Codex takes R1b and R3b, then R4–R6. No preset or `src/` change before R1b is reviewed.

### Task 09 follow-ups · R1b passed, R3b rig passed · 14 December 2026 · Codex

- **Starting state.** `main` was at `6c62b25` with one writer. Tasks 01–08 were complete and R2 was accepted in the plan and Git evidence. The CLI could not connect to GitHub. The connector returned 422 for PR search and 404 for the baseline status request. The owner assigned R1b and R3b here and deferred R4–R6 to the next session.
- **R1b passed.** Seed lists, per-seed pairing, limits and verdict rules were committed at `269bc82` before either full run. The five setups shared 200 seeds per warm site and 100 per other site. The 4,800 absent/API-only rows matched exactly, including the individual years. The warm-site drift and separation intervals and cold-coast fog interval passed. The non-monsoon control, zero desert fog and fire-relief bypass passed. The mixed site's rain and snow differences are descriptive. [Estimates and 95% intervals](docs/TEST_RESULTS.md#r1b--passed--14-december-2026)
- **R3b diagnosis.** Instrumented the original rig before editing its layout. All 40 midsummer crops received their 60 vanilla long ticks. The cultivated enclosures triggered auto-roof designations. Roof-job stacks showed why three plots lost daylight. Their rooms crossed the outdoor-temperature cutoff once nine cells were roofed, so the vanilla cold death check skipped those three plots. The temperate interior stayed open. The fix designates both the 100-cell crop plot and the outdoor pawn's pen as no-roof areas, and encloses the indoor pawn in a roofed heated room. It pairs 50 rice and 50 potato thresholds by plot slot within the vanilla threshold range. The test records each long tick, cell temperature, light, room, outdoor-temperature flag and destruction cause, and checks pawn positions every tick and exposure every 250 ticks. [Diagnosis and measurements](docs/TEST_RESULTS.md#paired-live-colony-survival-4-sites--two-48-hour-real-tick-windows)
- **R3b rig passed.** All four maps grew midsummer crops, every surviving crop ran 60 long ticks per window, and the live pawns stayed in their assigned exposure. All 100 mod-absent frost-margin autumn plants died of cold at spawn. Both separate unroofed control crops died at exactly −21 °C, and the absent profile exercised the death recorder once with a scripted Blunt death. All setups had a natural frost-margin hypothermia death. The absent profile also had a temperate-interior frostbite death. Incident execution attempts were zero.
- **Owner decision pending on Balanced crop loss.** Autumn temperate interior lost **36/100** with Balanced and **22/100** in each control, a matched difference of **+14 cold deaths**. Minimum outdoor temperature changed by −1.04 °C from absent. All other crop-loss differences were zero. [Paired differences](.local/task09-r1b-r3b/survival-comparison.txt)
- **Coverage.** Selected Core elapsed-weather reports for the absent and four present setups, plus the Core survival diagnostic, focused proof and three paired gate profiles. Skipped the accepted hourly study and the HUD, settlement parity, save lifecycle, compatibility, performance and DLC suites because their paths were outside these two test changes. The elapsed weather sampler still omits live lightning, full transitions and incidents. Two 48-game-hour windows leave multi-season survival and general farm viability open. Windows and off-main-thread map generation remain open. R4–R6 are for the next session and Task 10 still waits for Task 09.
- **Isolation.** The windowed profiles used `1280×820`, with Harmony, Core, Planetsmith, RimLogging, Pickle, Local Weather where present, and ConsumerSmoke at the end. The existing `Mods/PlanetsmithLocalWeather` link resolved to this repo's `Mod/` after the runs. The temporary ConsumerSmoke link was removed. The Local Weather preset XML files still matched their source profiles byte for byte, and runtime source files were outside the commits. Gate logs had zero errors and the present profiles logged one Local Weather initialization each. The logs also recorded dependency metadata warnings for inactive mods and Waylith shutdown allocation warnings. The release and Workshop work remains outside this handoff.

| Phase and profile | Filter | Run ID | Result |
|---|---|---|---|
| Old rig, absent | `survival-paired.feature` | `pickle-jk6o6wty` | Failed in autumn when the first logger dereferenced the map of a crop that died at spawn. Midsummer traces covered all four maps. |
| Weather, absent | `@weather-matrix-absent` | `pickle-l77fjxa9` | 1/1 in 38.6 s. |
| Weather, present | `@weather-matrix` | `pickle-bcjsdwny` | Failed after Pickle's 120-second per-scenario watchdog tripped in Extreme. Added the runner's `--scenario-seconds` option. |
| Old rig, absent with roof and spawn-loss traces | `survival-paired.feature` | `pickle-f1jc1v85` | 1/1. The diagnostic reproduced the invalid crop exposure and traced roof construction to the game's build-roof job. |
| Repaired rig, absent focus | `survival-paired.feature` | `pickle-qjatdhxc` | Failed to find an entirely standable 18×13 coast pad. Allowed clearable terrain and preferred the fewest initially impassable cells. |
| Weather retry, present | `@weather-matrix` | `pickle-o2rc5jmd` | 1/1 in 152.3 s. The fixed comparison exited 0. |
| Repaired rig, absent focus retry | `survival-paired.feature` | `pickle-tnhf3zov` | Frost target failed. The natural sample minimum was −20.98 °C, so the first positive-control setup did not reach −21 °C. All 100 study crops had already died of cold. Added a separate exact-temperature probe. |
| Exact frost and recorder proof, absent focus | `survival-paired.feature` | `pickle-r2n4m76p` | 1/1. Both probe plants died at exactly −21 °C and the scripted death record matched cause, time and location. |
| Survival gate, absent | `survival-paired.feature` | `pickle-sfv4403l` | 1/1. Both positive controls passed. |
| Survival gate, API-only | `survival-paired.feature` | `pickle-hwzt_phd` | 1/1. Same crop losses as absent in every matched slot. |
| Survival gate, Balanced | `survival-paired.feature` | `pickle-_tpzrwum` | 1/1. The paired comparison exited 0 and reported the additional autumn crop losses. |

The weather and survival gate passed 5/5 scenario-profile combinations, with zero skips or flakes. The final build log covered all five Release builds with zero warnings and errors. `tests/Climate.Tests` reported 3,539 passed and 0 failed. [Build and climate log](.local/task09-r1b-r3b/build-and-climate.txt)

```bash
export DOTNET_CLI_HOME=/tmp/local-weather-r1b-r3b-dotnet DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
for project in src/LocalWeather.csproj tests/Climate.Tests/LocalWeather.Climate.Tests.csproj tests/ConsumerSmoke/LocalWeather.ConsumerSmoke.csproj tests/Parity.Steps/LocalWeather.Parity.Steps.csproj tests/Pickle.Steps/LocalWeather.Steps.csproj; do
  /opt/homebrew/opt/dotnet@10/bin/dotnet build "$project" -c Release --disable-build-servers -warnaserror || exit
done
/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release --no-build

# Profile Config directories were copied from the matching .local/task09-r1-r3 profiles.
# The diagnose, diagnose-roof and survival-focus profiles used the absent Config.
rimworld_dir="$HOME/Library/Application Support/Steam/steamapps/common/RimWorld"
rimworld_exe="$rimworld_dir/RimWorld.app/Contents/MacOS/RimWorld"
consumer_link="$rimworld_dir/Mods/LocalWeatherConsumerSmoke-r1b-r3b"
[ "$(realpath "$rimworld_dir/Mods/PlanetsmithLocalWeather")" = "$PWD/Mod" ] || exit
ln -s "$PWD/tests/ConsumerSmoke/Mod" "$consumer_link" || exit
trap 'unlink "$consumer_link"' EXIT
run_pickle() {
  python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" \
    --profile ".local/task09-r1b-r3b/$1" --reports .local/test-runs --filter "$2" --seed 5122 --minutes "$3" "${@:4}"
}
# The old-rig invocations used the diagnostic build at the test-mod link.
# The second diagnostic build and its source snapshot live under old-rig-mod and old-rig-source.
run_pickle diagnose survival-paired.feature 12
run_pickle absent @weather-matrix-absent 15
run_pickle present @weather-matrix 25
run_pickle diagnose-roof survival-paired.feature 12 --scenario-seconds 600
run_pickle present @weather-matrix 25 --scenario-seconds 1250
run_pickle survival-focus survival-paired.feature 12 --scenario-seconds 600
# The survival focus command was run three times as the fixture changed.
for profile in absent apionly balanced; do
  run_pickle "$profile" survival-paired.feature 12 --scenario-seconds 600
done

python3 tests/ReleaseChecks/compare_weather_matrix.py \
  .local/task09-r1b-r3b/absent/weather-matrix-absent.json .local/task09-r1b-r3b/present/weather-matrix-present.json
python3 tests/ReleaseChecks/compare_survival.py \
  .local/task09-r1b-r3b/absent .local/task09-r1b-r3b/apionly .local/task09-r1b-r3b/balanced
```

### Review of R1b and R3b · both accepted · 14 December 2026 · Claude

- **R1b accepted.** The seeds and pass rules were committed at `269bc82` (02:31), before the first full run started (02:32), and did not change afterwards. The only weather attempts saved are the two passing runs and the reported watchdog timeout. The comparison script reproduces the saved output, and a separate bootstrap of the raw data gives nearly the same intervals. Presets stay as they are. The larger rain rise seen earlier at the mixed dry site was mostly chance: over 100 seeds it is +0.29 points on a base of 2.36%.
- **R3b accepted.** The roof diagnosis explains the old results, and the repaired rig grows crops on all four maps in midsummer. Crops now die only once the temperature passes their own threshold. All crops at the frost margin died at planting in every setup, so that site shows the test detects cold but cannot show a difference between setups.
- **The 14 extra crop losses are the intended day–night change at work.** At this inland site Balanced makes nights about 1 °C colder and days about 1 °C warmer. The test spreads crop thresholds evenly over 8 °C, so 1 °C accounts for about 13 crops in 100. It matters only on nights between about −10 and −18 °C, when crops are already being lost. Surviving crops grew slightly more. The two sites nearer the sea had lows about 1 °C milder. This is one cold spell at one site, not a typical loss rate.
- **Owner decision, 14 December 2026:** accepted as within acceptable limits. Balanced stays as it is. Players who want less can choose Gentle, which caps the day–night change at 5% instead of 15% (about 0.35 °C instead of 1.05 °C each way), or turn off "Local day and night temperatures". Gentle's crop losses were not measured.
- All projects build with no warnings and 3,539 climate checks pass. No `src/` file changed.
- **Next:** Codex takes R4–R6. Task 10 still waits for Task 09.

---

### Task 09 wet-world fix · 14 December 2026 · Codex

- R1b, R2, R3b and the earlier compatibility and performance evidence used Planetsmith 2.0.1 (`63a723e`). R4–R6 were paused at the owner's direction. The checkout had no tracked R4–R6 work to commit. GitHub's PR and check status was unavailable.
- For this fix, the Planetsmith 2.2.0 (`1ca627b`) checkout and 1.7 Workshop DLLs matched SHA-256 `b7319d9ae00b88cdbb4826a3a011edf130da88d6a78ffd9c4c521c4e002e2e54`. The wet-world scenario used windowed RimWorld 1.7.5028 rev893, Core, Harmony, Workshop Planetsmith, RimLogging, Pickle and Local Weather under Balanced. World `local-weather-parity-beta`, RNG seed `5122`, 30% coverage, VeryHigh rainfall.
- On 2.2.0, Pickle `t5omuz3m` aborted at launch when the sandbox denied access to the game's player log. `1tpjo8v9` then reproduced missing strength and share before the reader fix. `f14sr4yz` passed after the change and logged zero game errors. Tile `116869` (36.72° E, 18.05° N, TropicalRainforest) reported raw strength 1.6528 and share 70.18%. The Terrain row formatter produced the strong seasonal rain preview. Live midsummer Rain commonality was 7.4798 against 4.9588 from the unpatched game.
- The owner approved changing only the raw strength range in runtime source. It now accepts finite nonnegative values. The share remains bounded to 0–1. The API and compatibility docs record the new range. Core, R1b and survival reruns on 2.2.0 precede R4–R6. The owner asked to keep all preset settings and the current release version.

### Task 09 Core, R1b and R3b on 2.2.0 · Passed · 14 December 2026 · Codex

- The weather eligibility and survival rankings audits passed before measurement on Planetsmith 2.2.0 (`1ca627b`). All original tiles remained eligible and no tile was replaced. The repeated wet-world test captured the Terrain row “Summer rains, drier winters.”
- The six Core feature runs and 3,539 game-free checks passed. R1b passed the locked comparison and fire bypass. All 24,000 weather rows matched the baseline evidence from 2.0.1 (`63a723e`). The three survival profiles paired and passed, reproducing the owner's accepted extra 14 Balanced inland autumn frost losses. Presets stayed as configured. See [run IDs and measurements](docs/TEST_RESULTS.md#planetsmith-220-rerun--14-december-2026).
- Ran the default Pickle runner windowed with a 1280×820 profile, seed 5122, filters `@weather-fixtures`, `@survival-fixtures`, `@weather-matrix-absent`, `@weather-matrix` and `@survival-profile`. The present matrix used a 1,250-second watchdog. Both original Python comparators exited zero. Successful runs logged no game errors. Usual inactive mod metadata and Waylith shutdown warnings were present. Live multi-year weather transitions, Windows and ordinary multi-season farm viability remain outside the reruns.

### Task 09 R4–R6 on 2.2.0 · R4 and R6 passed, R5 target open · 14 December 2026 · Codex

- The prior gate passed Core, R1b and R3b on Planetsmith 2.2.0. Older Task 09 compatibility and profiling evidence used 2.0.1 (`63a723e`). All new compatibility, DLC and profiling launches used the matching 2.2.0 Workshop DLL (`1ca627b`) when Planetsmith was active. The legacy save creation used Core with Planetsmith absent.
- **R4 passed.** Added direct assertions for DBH collection and irrigation with and without Location Matters, exact Terrain wording, Alpha Biomes weather definitions and Weather Reimagined's Rain overlay, real and controlled Odyssey storm odds, and Balanced modifiers across the added and reloaded save. The settlement probe sampled `TryGetSeason` during `BiomePass` and first NPC placement. Six parity profiles matched across three seeds. Tilt matched all 24 hourly offsets bit for bit across a same-save baseline and reload. The first Tilt attempt missed the Harmony control setup and the second exposed float JSON rounding. Both harness problems were fixed. [Run IDs and measured results](docs/TEST_RESULTS.md#compatibility-and-dlcs-on-220)
- **R5 ran and missed the three-map target.** Created fresh benchmark saves on 2.2.0. Four independent blocks alternated Absent → API-only → Balanced and the reverse using identical copied saves. All 36 profiling scenarios passed, with a 600-tick warmup and 9,000 measurements per save and run. Balanced's paired median tick difference was −0.72% on one map (−1.01% to +1.75%) and +7.31% on three (+0.24% to +9.76%, or +0.00600 ms median). The one-map estimate and whole-tick allocation effect were inconclusive. API-only also had a higher three-map median. The direct solar-offset loop recorded zero bytes in 200,000 calls in each present run. [Paired spread and other timings](docs/TEST_RESULTS.md#r5-paired-performance-on-220)
- **R6 passed.** Smoke, live weather odds and daily temperature passed on individual Royalty, Ideology and Biotech profiles. The wider hourly study also reran in Core. Balanced met its original thresholds. Extreme still exceeded the 5% growth bound in both years and the sowing bound in year 5502. [DLC and Core run IDs](docs/TEST_RESULTS.md#compatibility-and-dlcs-on-220)
- The gate used windowed profiles and runner seed 5122 under `.local/task09-ps220/`. See the [batch log](.local/task09-ps220/r4-r5-run.log) for profile/filter pairs and the [Tilt retry evidence](docs/TEST_RESULTS.md#compatibility-and-dlcs-on-220) for follow-up runs. The temporary harness links were removed. The existing runtime link points to this checkout. Runtime, preset and release changes were outside this follow-up commit. Task 09 remains open for the performance result. Combined DLCs, Windows, off-main-thread generation and full long-term live weather and survival remain outside the gate.

### Task 09 R5 diagnosis · Target open · 14 December 2026 · Codex

#### R5 analysis rules

Scope: consumer benchmark steps and feature, results and handoff. No runtime changes. Prior groups through 08 passed, R1–R4 and R6 have evidence or accepted decisions above. Task 10 waits. The following rules are fixed before timing.

- Use separate Core processes for count-only API-only and Balanced. Multiply each hook's mean calls/tick by its prior paired median incremental ns/call and sum per state. Also show median, p95 and maximum counts. Compare with 800 ns (approximate 1%) and the prior 6,000 ns Balanced gap.
- Reload the same three-map save before each block and reset Verse RNG to 5122. Check initial ticks and compare state snapshots. Record 9,000 warmup and 9,000 measured ticks, without trimming. Show 3,000-tick segment medians. Flag absolute changes above 800 ns between last warm and first measured and between first and last measured segments, and compare them to repeat noise. Keep failed runs visible, excluding incomplete or wrong-state runs from estimates.
- R means loaded with the two gameplay postfixes removed, distinct from Absent. A and B mean API-only and Balanced. Rotate RABRAB, ABRABR and BRABRA across three fresh launches. Within each launch average the two block medians for each state. Report median and range of launch differences A−R and B−R. Noise is the maximum absolute difference between same-state block medians within any launch.
- Attribute a state's cost to hooks if all three differences are positive, the median exceeds twice the noise and agrees within a factor of two with its count estimate. Rule out hooks as the explanation at this resolution if both estimates are below 800 ns and both absolute median differences are within noise. Otherwise leave attribution unresolved. If noise exceeds 0.0008 ms, the method cannot resolve 1% and cannot pass the target.
- Only if hooks do not explain the gap, run four fresh Absent/API-only pairs reversing order on even pairs. Call the gap persistent if all four API-only differences are positive and their median exceeds the switched repeat noise. Show fresh spread independently. These are practical comparisons, without statistical significance claims.

#### R5 handoff

Claude reviewed 324807d, 96f497a and da630ce on 14 December 2026 from code and saved evidence, with no game reruns. No defects found. R5's cause remained open.

- At `da630ce` local `main` matched `origin/main`. The GitHub CLI listed no open PRs or workflow runs. No new gate started. Changed `tests/ConsumerSmoke/ReleaseBenchmarkSteps.cs`, its `Mod/Pickle/Features/r5-diagnosis.feature`, the plan, results and changelog. Runtime, presets, thresholds, version and package are unchanged.
- [Three-map results and all run IDs](docs/TEST_RESULTS.md#r5-three-map-diagnosis--14-december-2026). The first launch failed before measurement when RimWorld could not initialize Steam. Temporarily linking the four installed Workshop dependencies allowed 13/13 subsequent windowed Core runs to pass. The saved runner is `.local/task09-r5-diagnosis/run.sh`. With that path as `runner`, commands were `zsh "$runner" count` (failed), `zsh "$runner" count-retry-apionly apionly @r5-count`, `zsh "$runner" count-balanced balanced @r5-count`, `zsh "$runner" switch` and `zsh "$runner" fresh`. All temporary links were removed and `Mods/PlanetsmithLocalWeather` verified against this checkout. Skipped one-map, world generation, direct microbenchmarks and other gameplay, parity, compatibility and DLC suites because this test-only follow-up isolates three-map ticks and reuses the earlier paired hook costs.
- With `dotnet=/opt/homebrew/opt/dotnet@10/bin/dotnet`, ran `for proj in src/*.csproj tests/*/*.csproj; do "$dotnet" build "$proj" -c Release -warnaserror --no-restore; done` (all five clean) and `"$dotnet" run --project tests/Climate.Tests -c Release --no-build` (3,539 passed).
- Direct estimates of 0.845 and 5.708 ns/tick and the within-noise switches rule out the gameplay hooks as the explanation under the recorded rules. The fresh API-only gap was inconsistent (+0.583 µs median). Launch position dominated and the simulations diverged. Repeat noise of 85.333 µs prevents a 1% verdict. No runtime fix is justified. Task 09 remains open for the owner's decision on accepting this uncertainty or requiring a more stable benchmark. Task 10 waits.

### Review of the R5 diagnosis · accepted · 14 December 2026 · Claude

Reviewed `032047c` from the raw output, test code and decompiled game code, with no game reruns. The call counts, block medians and differences all recomputed to the reported values.

- **The hooks did not cause the gap.** `TileTemperaturesComp` caches outdoor temperature and refreshes it every 60 ticks per tile, which matches the 480 calls in 9,000 ticks. The cost grows with map tiles in use and not with colonists.
- **The 85 µs noise figure comes from warm-up.** It includes the first two blocks of each launch, before timings settled. In blocks 3–6 the mean medians were 20.28 µs with the hooks removed, 20.16 µs API-only and 20.38 µs Balanced, with a 1.5 µs spread between identical states. This split was chosen after seeing the data, so it supports the conclusion and is not a pass.
- **Limits.** The fresh Absent and API-only launches measured only the slow first block. The analysis rules were committed together with the results, so Git cannot show they came first.

### Owner decisions · 14 December 2026

- **R5 accepted** on the basis above. The whole-tick 1% test stays inconclusive.
- **Public release on hold.** Continue with Tasks 10 and 11 first, and make the mod readable for ordinary players. The hidden Workshop build predates the wet-world fix.
- **Windows.** The owner has loaded the hidden build on Windows and seen the Terrain tab rows. A fuller session was reported on 15 December. See the [Windows colony run](#windows-colony-run--reported-15-december-2026).
- **Multi-year real-time play** will not be done. Accepted as a gap.
- **To be automated, not played by the owner:** (a) the opening weather and temperature of maps made when a caravan settles or camps, which the game generates off the main thread, and (b) live weather changes and lightning in a fast-forwarded colony.
- **Planetsmith's author (Aspct)** has given the go-ahead in a Workshop comment, pasted here by the owner. See the guidance check below.
- **Landing screen feedback.** The numbers on the Terrain tab mean little to an ordinary player. The mod's value must be clear while choosing a landing site. The owner's updated proposal (`steam_workshop_presentation_media_proposal.md`) and mockup image are design input for this, not only for the Workshop page. Both are still untracked.

#### Task 09 · Caravan maps and live storms · 15 December 2026 · Codex

Both deferred checks passed on Core and Core plus Odyssey. See [12b part 3](#task-12b-part-3--accepted--15-december-2026--codex) for the fixture, commands, logs and regressions. R5 stays inconclusive and multi-year live play remains out of scope.

- Generated a colonist and caravan at each destination. Called Settle directly and invoked the enabled Set Up Camp action. Verified entry into the correct map. On tile 65731 (12.459° S, 10.182° E) settlement opened at 23.667 °C. Camp on 39089 (12.765° S, 10.707° E) opened at 34.337 °C. Both profiles drew Clear for previous and current weather at both sites. All worker weight calls per map (20 Core, 36 Odyssey) matched the unpatched game. Outdoor temperature matched the normal swing within 0.001 °C. The cache refreshed with the Balanced ×0.85 solar offset at +60 ticks and local rain odds applied on both maps. Travel and settlement UI limits were outside this test.
- Fast-forwarded full colony ticks on 33113 (24.658° N, 8.838° E). Backdated settlement to lift the eight-day restriction and started incompatible hard snow on a warm map. It lasted through tick 2,500 of the 10,000-tick opening duration and expired on 2,501. The rainy thunderstorm weight changed from 0.707841 to 0.5209605. Core drew the storm on expiry. Odyssey used seed 5212 for a further StartNextWeather draw. Neither forced lightning nor shortened storms.
- Rain interpolation passed at 2,000 and 4,000 ticks. The storm ended one tick past its drawn duration in each run. Core drew 36,107 ticks then Clear, Odyssey 31,031 then Fog. Each logged 25 completed lightning strikes. At the next live draw two weight calls changed in each profile and all 10 Core and 19 Odyssey calls matched the control times the reported factor. These are exercised cases, not estimates of storm frequency or fire impact.

#### Planetsmith author guidance · checked 14 December 2026 · Claude

- **Scope.** Planetsmith covers climate and seasons, with no current plans for daily weather, so the two mods do not overlap.
- **Rain: matches.** The game already weights rain and fog by annual rainfall, monsoon included, so we should move rain into summer and not add more. Balanced changed annual rainy time by −0.34 and −0.29 points at the two monsoon sites while raising seasonal separation by 8.62 and 7.43.
- **Daily temperature: matches.** Planetsmith leaves the day–night swing the same on every tile.
- **Fields: mostly matches.** The eight cache fields keep their names. Values can change between versions, but a generated world keeps its own. We also use `MonsoonPass.RainfallAt`, `PlanetsmithWorldComponent.Settings.tuning` and `GenerationContext.UNSET_SEASONAL_TEMPERATURE`, which are not on the documented list. If a future version removes them, our weather and temperature changes can switch off with a warning. Recheck them on every Planetsmith update. [Aspct confirmed these interfaces, WindModel and StormTrack on follow-up](#aspct-on-climate-and-wind).
- **Licence: compatible, release work left.** Our GPL-3.0-or-later licence fits Planetsmith's. The GitHub repository is private, and the packaged mod has no licence file or notice. Before the Workshop item goes public, make the source available to everyone who can download it, and add `LICENSE`, a licence notice and the source link to the package.

#### Windows colony run · reported 15 December 2026

- **Owner's report.** A 5-day colony on the Windows PC with more than 390 mods, with no issues. As expected, the owner could not see how local weather was working.
- **Screenshot.** Temperate forest at 31.54°N 2.10°E, 1,098 mm of rain with 394 mm from the monsoon. Both of our Terrain rows appear below Planetsmith's: “Wetter summers, drier winters” and “12C (usually 14C)”. Location Matters' Desirability button is also on screen.
- **Expected effect on that tile.** On Balanced, the monsoon share of 0.36 changes rain odds by at most ±27%, at midsummer and midwinter. A desk simulation with Core's temperate forest odds (40,000 runs per case, no snow, events, DLC or other mods) gave:

  | Case | Raining, first 5 days | 5-day runs with no rain | Raining, a later 15-day quadrum |
  |---|---|---|---|
  | Local Weather absent | 10.9% | 62% | 12.0% |
  | Balanced, midsummer odds throughout | 13.4% | 55% | 14.7% |
  | Balanced, midwinter odds throughout | 8.3% | 70% | 9.2% |

  A 5-day run therefore cannot show a player the difference. Even a full quadrum varies by more than the mod's change. This supports showing the rain numbers and season notice in the game.
- **Not covered.** The game log, mod list, DLC, preset, build version and start season were not supplied. The run does not cover a season change, save and reload, or performance measurements.

## Task 10 · Regional wind (Completed)

### Task 10 · Wind prototype

**Active · 16 December 2026 · Codex.** Owner authorized wind only. Tasks 01–09 and 12a–12c.1 checked against main, code and handoffs at bb6ca3b. No open PRs or HEAD check runs. Carry forward the accepted gaps above. Translation stays last.

First experiment in tests/Pickle.Steps, Mod/Pickle/Features, tests/Climate.Tests, this plan and CHANGELOG.md. No shipping hook. Use continentality as a trial proxy for exposure, +10% at maritime through neutral at 0.5 to −10% deep inland. Require monotone bounded base speed, exact off control, unchanged weather processing, Odyssey minimum ≥1.5 in clear weather, and turbine watts and DBH pump capacity tracking capped wind within 0.01 output units on clear paths. Compare hourly paired base samples for a year. The first trial used neither WindModel nor StormTrack. No moisture estimate.

**First experiment passed · 16 December 2026 · Codex.** [WindTrial](tests/Pickle.Steps/WindTrial.cs) is linked into the pure tests only from the steps project. [Pickle scenario](Mod/Pickle/Features/wind-trial.feature) and [steps](tests/Pickle.Steps/WindTrialSteps.cs) install a temporary postfix on private Verse.WindManager.BaseWindSpeedAt(int), cache one factor for the disposable map, then unpatch. No runtime, settings, save or API changes. Verified against installed 1.7.5028 DLL and XML. Weather, minima and local sources remain downstream. Both consumers poll at 250 ticks and cap at 1.5. The first Core fixture j79h3mwq read zero watts because its clearance rectangle missed trees. Switched to the game's wind cells.

Mac, 1280×820 window, Harmony → Core → Odyssey where indicated → Workshop Planetsmith 2.2.1 → DBH 3.2.3260 where indicated → RimLogging → Pickle → Local Weather defaults. Final build uses the Workshop DLL because the reference checkout is 2.2.0. Seed local-weather-parity-beta, 5122, 30%, normal world settings. Each row compares the same map and noise before and during the patch. Annual means use 1,440 clear hourly samples in game units. Outputs use one moderate sample held for a component update, with unobstructed paths.

| Profile and tile (longitude, latitude) | Continentality / factor | Mean wind | Turbine W | DBH capacity |
|---|---|---|---|---|
| [Core](.local/wind/pickle/pickle-_508bams) 53393 (−22.04°, 17.39°) | 0.05 / 1.09 | 0.54972 → 0.59853 | 2288.88 → 2494.88 | — |
| [DBH](.local/wind/pickle/pickle-pj1480br) 53393 (−22.04°, 17.39°) | 0.05 / 1.09 | 0.55595 → 0.60534 | 1332.55 → 1452.48 | 1158.74 → 1263.03 |
| [Odyssey](.local/wind/pickle/pickle-o_qojntp) 39151 (10.38°, 2.99°) | 1 / 0.90 | 0.56030 → 0.50502 | 1151.61 → 1036.45 | — |

All paired samples matched, disabling restored exact control, Rain applied its own factor, Windy preserved its minimum and the turbine cap held. Including [Core smoke](.local/wind/pickle/pickle-so5egijs), four passes, zero skips or flakes, exits 0. Only Steam initialization and shutdown allocation warnings. Clean Release build, 3,777 pure checks passed.

```sh
dotnet10=/opt/homebrew/opt/dotnet@10/bin/dotnet
"$dotnet10" run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release --no-restore
"$dotnet10" build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore -p:UseSharedCompilation=false -p:PlanetsmithDir="$HOME/Library/Application Support/Steam/steamapps/workshop/content/294100/3773634615/1.7/Assemblies"
zsh .local/wind/run.sh core/wind-trial dbh/wind-trial odyssey/wind-trial core/smoke
```

**Still active.** Continentality is a balance hypothesis. No whole-colony production, delivered water, local wind source, blocked equipment, Windows or multi-map measurements yet. The control disables the experiment with Local Weather present. Skipped the absent/API-only release matrix, settlement, UI, weather calibration and saves as shipping code is unchanged. The [roadmap below](#task-10-wind-roadmap) schedules the remaining checks.

### Aspct on climate and wind

**Recorded 16 December 2026 · Owner-supplied Steam reply from [Aspct](https://steamcommunity.com/id/aspctt), Planetsmith author.** This resolves the interface question raised on 14 December. The author plans to add these details to the guide.

> @kifo No problem.
>
> 1. Those are all safe, I'll keep them as they are and add them to the guide. Check IsValid first, since the tuning is there on every world but only means something on ones Planetsmith made. RainfallAt wants that saved tuning, as anything the planet itself does is already in MonsoonStrength. The unset value only stays behind if a world failed to work out its seasons. PrevailingWind is the direction the air moves in, the same all year, so the monsoon isn't in it. StormTrack is never null, older worlds just have straight belts.
>
> 2. No clash, go for it. Planetsmith already adds a few lines to the Terrain tab right after the game's temperature and rainfall: climate zone, aridity, wind, monsoon and so on. It's a postfix on WITab_Terrain.ListTemperatureDetails, so one with a lower priority puts your line below them.

**Integration decisions**

- Check `PlanetsmithClimateCache.IsValid` before using saved climate data. A tuning object alone cannot identify a Planetsmith world. Pass `PlanetsmithWorldComponent.Settings.tuning` to `MonsoonPass.RainfallAt` with the saved strength. Applying planetary effects again would double-count them. Treat `GenerationContext.UNSET_SEASONAL_TEMPERATURE` as unavailable seasonal data.
- Task 10b may use `WindModel.PrevailingWind` and `PlanetsmithClimateCache.StormTrack`. Straight belts are valid on older worlds. Monsoon strength implies no reversal.
- The author sees no conflict with Local Weather. If appending beneath Planetsmith’s climate rows, use a lower-priority postfix on `WITab_Terrain.ListTemperatureDetails`. Keep the accepted Terrain layout and put the wind comparison on the Weather tab.

### Aspct on the storm track · 17 December 2026

**Owner-supplied Steam reply from [Aspct](https://steamcommunity.com/id/aspctt), answering the 10c dependency question.**

> @kifo Yes, all of those are safe. BeltLatitude, the StormTrack(north, south) constructor and the North and South arrays will keep their names. They mean in order: 360 samples per hemisphere, one per degree of longitude starting at 180 west, each the degrees the belts are carried toward that hemisphere's pole. Saves already rely on the arrays meaning exactly that, so they couldn't change anyway. I'll add them to the guide's list.
>
> Building your own track is fine. The constructor keeps the arrays you give it rather than copying them, so round into new arrays and leave North and South alone, or you'll be rounding Planetsmith's own track too. A loaded track is already at half precision, rounding it again changes nothing and your result matches before and after the first save.

**Integration decisions.**

- Local Weather may rely on `StormTrack.BeltLatitude(Vector2)`, `new StormTrack(float[] north, float[] south)` and the `North` and `South` arrays: 360 samples per hemisphere, one per degree of longitude from 180° W, each the poleward shift of the belts in degrees.
- Never round or write into Planetsmith's own arrays. The constructor keeps the arrays it is given, so always round into new ones. TileWindFactor does this.
- Rounding a loaded track again is a no-op, which confirms the 10b-1 first-save rule for speed: the factor is the same before and after the first save.
- `StormTrack.STRAIGHT` is not covered by this reply. The hook only compares against it and passes it through unchanged.

### Task 10 wind roadmap

#### Revision after Gate A · 16 December 2026 · Claude

**Status.** Written for the [Gate A decisions](#gate-a--owner-decisions--16-december-2026). Codex reviewed this revision on 16 December. This brief governs 10a, including the comparison arms and fixtures. It supersedes these parts of the roadmap below: the "One map-wide speed, one prevailing direction" paragraph, the second and third rows of the inference table, the 10c multiplier range [0.90, 1.10] and its "no larger preset effects" line, 10d's single geographic adjustment and usefulness criteria, and the 10a and 10d rows of the delegation table. Everything else stands, including:
- direction from Planetsmith, unchanged;
- the §1 limits;
- the paired energy method, reliability and cost measures;
- the owner's defaults for fresh and existing installations;
- 10f and 10g.

**Model.** Direction stays Planetsmith's prevailing wind. Speed is vanilla's map-wide base speed multiplied by a factor F for the map's tile and the day of the year:

F = 1 + k · clamp(Σ wᵢ · Sᵢ, −1, 1)

Here k is the player's strength setting. Each score Sᵢ lies in [−1, 1] and is a pure function of saved Planetsmith fields for the tile and a bounded set of nearby tiles. Each one must trace back to an overlay the player can see.

| Score | Input | What it does | Overlay |
|---|---|---|---|
| Belt | `StormTrack.BeltLatitude` | Calm at the equator and near the 30° boundary (doldrums and horse latitudes), steady in the trade winds, strongest in the middle of the westerlies near the storm track, moderate in the polar easterlies. The profile's shape is a 10a parameter. | Wind belts |
| Exposure | Immediate upwind neighbour along the half-precision track | +1 when it is open water, otherwise 0 | Wind arrow and coastline |
| Monsoon | `MonsoonStrength` and the hemisphere's season | Stronger in the wet season. Speed only, never direction. | Monsoon |
| Temperature contrast | `WinterMinimumTemperature`, `SummerMaximumTemperature` and elevation, by season | Difference in sea-level temperature between the tile and nearby tiles. Remove cooling with height first, so mountain fronts do not read as contrast. Strongest on coasts in summer and winter, and along the storm track. | Winter temperature, coastline |
| Moisture contrast | `AridityIndex` across the same tiles | Kept only if it separates sites that temperature contrast does not | Aridity |

Rain shadow and continentality are not inputs. Continentality stays the 10a comparison curve. Rain shadow stays a display value.

**Candidate character.** Shape vanilla's noise around its mean: steadier in the trade winds, gustier in the westerlies near the storm track, with a gain in [0.8, 1.2]. This is a pure function of vanilla's value, with no new random stream. Clamping and the turbine cap can change mean energy even when the input mean is preserved. Compare shaping alone, F alone and both together on identical histories. Record the reference mean, gain and order of operations. Keep the combined base speed within [0.04, 2] and the paired energy change within k. Bypass shaping for off, zero strength, API-only and neutral inputs.

**Strength.** Off gives exact vanilla.
- **Balanced** is vanilla with a 10% flavour: annual energy within ±10% of vanilla at every tested site, using the existing paired ceiling.
- **Slider.** Players can raise the strength up to ±30%. Each setting must hold its own ceiling at every site.
- **Preset ladder · owner decision · 16 December 2026.** Gentle 5%, Balanced 10%, Realistic 20%, Extreme 30%, with the slider for values in between. Keep 30% as the maximum unless 10e shows it is still not noticeable. The upside is smaller than the downside: the turbine's output cap cuts the gain at windy sites, while an actual 30% annual energy loss would require about 43% more equivalent capacity to replace it. 10e measures every rung.

Fresh and existing installations follow the owner's defaults below.

**Computation.** Compute on demand only for tiles that are requested (the landing selection, pinned sites and settled maps). Cache per tile, and invalidate the cache on world or settings changes.
- **Seasonal terms:** store each as two values, combined by day of year, keyed to the supplied absolute tick’s local day. A future query must never affect a later query for the present. Test out-of-order ticks, year wrap and both hemispheres.
- **Limits:** use a fixed neighbourhood radius, set in 10a. No planetary grid, saved state or new random stream.
- **Ocean data:** if ocean tiles lack the seasonal temperature fields, use the game's annual tile temperature at sea, and record that.

**Revised steps.**

1. **10a · Antigravity writes, Codex reviews.** Measure the scores and freeze the parameters. See the brief below.
2. **10c · Claude.** Live hook as before, with F in [1 − k, 1 + k] for k up to 0.30, and the seasonal terms as a pure function of the supplied tick. Test the character shaping here if 10a keeps it.
3. **10d · Codex fixes the rule, Antigravity runs the energy measurements, Claude reviews.** Vary one signed score at a time with the other inputs and wind history fixed. Verify monotonic response in the intended direction, allowing plateaus at the caps. The belt profile itself has peaks and troughs. At Balanced require at least 3% annual energy separation between representative high and low values for each score, relative to the matched vanilla year. Seasonal terms must show a difference between quadrums that a player can see in turbine output, with the threshold fixed in 10a. Neutral inputs give exact vanilla. Apply the paired annual ceiling for each tested strength at every site. The 3% annual separation applies to Belt and Exposure only. [By owner decision](#owner-decision-on-monsoon--16-december-2026), seasonal scores such as Monsoon are judged by the quadrum threshold, measured in changing weather as well as Clear. Still report their annual effect. Gate B is unchanged.
4. **10e.** Run the balance measurements at Gentle (5%), Balanced (10%), Realistic (20%) and Extreme (30%), with the planned controls and fresh seeds. Check intermediate slider settings against their own ceilings by replaying matched traces. Performance is unchanged from the roadmap.
5. **10f.** The Weather tab explains the current factor by its causes: belt, sea exposure and season.

#### 10a brief · belt, exposure and contrast survey

**Writer** Antigravity. Neon High plans and Neon Low runs a fixed list. **Reviewer** Codex.

**Files** `tests/Pickle.Steps`, `tests/Climate.Tests`, `Mod/Pickle/Features`, this plan and `CHANGELOG.md`. No runtime code. Only a test-only postfix, as in the first experiment.

1. **Scoring function.** Write one pure function in test code that gives each score from saved fields only, using the half-precision storm track. Unit-test each score's range, missing inputs and neutral value. Use the following checks before collecting results.

   - **Save precision.** For speed only, round the track samples before interpolation and all used Planetsmith cache fields through half precision. Match RimWorld SurfaceLayer serialization for elevation (including the land minimum of 1 m) and any fallback annual temperature (tenths). Compare the inputs, upwind choice, scores and factor at identical ticks before landing, after landing and after reload. Keep the original Terrain label rule.
   - **Contrast.** On ordinary Planetsmith 2.3.1 worlds, add back `min(45, max(0, elevation − 250) × 0.006 × elevationCooling)` °C. Check the tuning, including zero. Worlds retaining their own temperatures follow another calculation. Omit unsupported corrections and report missing coverage. Test ocean seasonal fields for availability and the unset sentinel. Aridity is annual and open sea is assigned the maximum. Compare land-only and coastal results to detect duplication of exposure. Record any proposed seasonal weighting separately.
   - **Strength.** [WindTrial](tests/Pickle.Steps/WindTrial.cs) currently rejects factors outside 0.90–1.10 and fixes the continentality curve at 10%. Parameterize the test path for both strengths. At a base speed of 1, assert that 0.70 and 1.30 actually reach the adjusted result. Retain the original Balanced regression, invalid-input fallback and exact neutral control.
2. **Survey.** Use world seed `local-weather-parity-beta` plus two new world seeds. Record the separate Pickle seed (5122 for the baseline). Run each at 30% coverage, and run one at 100%. Score every land tile. Before the paired runs, record candidate weights, radius, belt profile, thresholds for redundancy and seasonal visibility, and the fixed run list. Distinguish tuning runs from confirmation runs. Report:
   - the distribution of each score;
   - the correlation between scores, and drop any that are redundant;
   - the share of tiles where F at Balanced departs from 1 by more than 3% and by more than 7%, by season and coverage, with missing inputs counted separately;
   - whether ocean tiles carry seasonal temperatures.

   The survey runs only in test code.
3. **Fixtures.** Pick at least eight fixtures per seed, recorded by coordinates and coverage. Cover:
   - each belt zone, including the doldrums, the horse latitudes and the middle of the westerlies near the storm track;
   - a sea-facing coast and a coast with the sea downwind;
   - a strong monsoon site;
   - a strong land–sea contrast;
   - an inland plain;
   - a mountain, to show that the height correction works.
4. **Paired runs.** Run full years in game with the test-only postfix. Compare:
   - vanilla;
   - the belt score alone;
   - belt plus exposure;
   - each candidate individually added to belt plus exposure, then the combined model;
   - the character shaping;
   - the continentality curve.

   Run each comparison at Balanced and at 30%. Use the same map, absolute ticks, weather, sources, conditions and equipment phase for each pair. The [prototype](tests/Pickle.Steps/WindTrialSteps.cs) samples hourly and checks output at one instant. Integrate unobstructed turbine watts every 250 ticks (14,400 intervals per 60-day year), with the 1.5 cap. Separate fixed-weather replay from live weather. Compare quadrum changes against the same quadrum of the control. Record annual and quadrum energy, low-output time, the longest lull, time at the cap, the noise seed and the starting phase. Keep fresh seeds unused for 10e.
5. **Report.** List which scores survive, meaning they are monotone, distinct and noticeable. Give one proposed set of weights, the belt profile and the neighbourhood radius, plus a list of cut scores with reasons. Link raw logs for every number. The owner sees the summary before 10c.

**Confirmed scope · 16 December 2026 · Codex.** This revision incorporates the [owner’s direction and Claude’s nine review points](#wind-roadmap-review--16-december-2026--claude) at `c5542ef` and supersedes the earlier 10a–10g table. The owner chose the Balanced trial ceiling and migration policy below. The remaining numerical criteria are engineering test limits set before further trials. They apply only if the inventory supports a speed trial. Only the [first 10a experiment](#task-10--wind-prototype) has passed.

**What the player can infer from the world map**

| What Planetsmith shows | What Local Weather may do |
|---|---|
| Prevailing wind arrows and belts, bent by the saved storm track | Use that same year-round direction to identify what lies upwind. Match the Terrain compass label. The track describes the shape of the belts, not a moving storm. |
| Coastline, terrain and rain shadow | Test one small exposure adjustment. A sea-facing site may benefit when the wind comes off open water. A mountain immediately upwind may shelter a site where the rain shadow corroborates the barrier. Use neutral speed where evidence is missing or ambiguous. |
| Continentality, rainfall and monsoon | Keep the continentality curve as a comparison only. Do not stack it with exposure, infer weak wind from inland location alone, reverse the wind in monsoon season or reapply mountain drying to rainfall. |

Planetsmith supplies no local wind speed. Rain shadow records moisture depletion that can persist far beyond a ridge. Exposure is a Local Weather hypothesis, never a direct conversion of dryness to wind or a claim of measured speed. Every changed site must have a reason a player can check against the existing overlays. Leave those overlays untouched.

**One map-wide speed, one prevailing direction.** RimWorld supplies all timing through its existing noise, weather, minima and sources. Drop the proposed second noise process, rotating compass, seasonal wind cycle, invented gusts and special calm events. No new directional effect on turbine orientation, clearance, individual buildings or cells. No additional rain, pressure or moisture simulation in Task 10.

#### 10b wind inventory

**First step · static inspection complete, in-game comparison pending.** On 16 December the owner asked to establish what Planetsmith already simulates before choosing a model. Keep the stage IDs for continuity. Finish 10b first, then extend 10a against the relevant controls before any live adjustment.

| Installed Planetsmith 2.2.1 evidence | Available after landing and reload? | Consequence |
|---|---|---|
| `PlanetsmithClimateCache.StormTrack`, `WindModel.PrevailingWind`, `WindMapMode.Describe` | Saved track or straight fallback. Direction is calculated on demand. The nonzero vector is normalized. | Its length cannot supply speed. Use the track and vector for direction and verify the compass result against Terrain. |
| Eight cached climate fields including rain shadow, continentality, coastal anomaly and monsoon strength | Available on valid worlds subject to field checks. | These describe climate outcomes. None records wind energy, gusts, calm duration or a time series. |
| Generation context’s upwind graph, oceanic moisture and distance to coast, plus the ocean current pass’s onshore/offshore classification | Intermediate calculations absent from the saved climate fields. | Do not rebuild the planetary graph or infer a saved coastal wind class from coastal anomaly. |
| Visible world terrain and water relative to the prevailing vector | Can be inspected locally on the world grid. | A possible bounded inference only. No energy change follows automatically from a compass direction. |

**Decision before 10a expansion.** Produce a compact evidence table for fixed sites showing overlay and Terrain readings, accessible inputs, persistence before landing and after reload, and any inference separately. Include counterexamples such as opposite coasts, a distant rain shadow and a high exposed interior. If no repeatable overlay distinction supports a speed adjustment, retain vanilla speed, document that outcome and omit speed-specific trials and UI claims. If a distinction survives, record the candidate rule and comparison fixtures before running the extended 10a controls. No further simulation is justified just to produce a difference.

#### Limits and measures fixed before trials

- **Owner’s Balanced ceiling.** For each tested site, seed and complete 60-day year, require `abs(Ewind / Econtrol − 1) ≤ 0.10` using unrounded energy from an unobstructed vanilla turbine. Compare identical base noise, weather transitions, conditions, sources and equipment update phase with only our wind change toggled. Integrate actual watts over time, including the turbine cap. A zero control requires zero trial output and a separate positive-control run. No pooling to hide failures. This is a maximum, never a target. Report absent and API-only controls separately from this paired comparison.
- **10c safety.** Start with a single multiplier in [0.90, 1.10] across all gameplay trials. Keep base wind inside the verified 1.7 range [0.04, 2] and fail neutral on invalid inputs. Require exact off, API-only and neutral samples, zero altered random draws and bit-identical regional factors on reload with speeds recomputed from the reloaded vanilla noise. The multiplier bound alone cannot establish the energy result. Retune or drop failures before release. No larger preset effects without a separate decision and evidence.
- **10d usefulness.** For matched wind histories require exposed ≥ neutral ≥ sheltered at every base sample. At representative clear-path sea-facing and sheltered fixtures require at least 3% annual energy difference from neutral in the expected direction for each class, within the ceiling. A neutral fixture must match exactly. Cut any effect that cannot meet both usefulness and cost checks. Direction-only information remains possible if speed fails.
- **Reliability.** Sample at the equipment’s 250-tick cadence across full years, including different starting phases. Count a low-output interval below 10% of unobstructed rated peak (usable wind below 0.15 for the tested 1.5 cap). Record time below threshold, longest continuous lull and time at cap. Internal bands by low-output time are under 10%, 10% to under 25%, and 25% or more. These describe generation, not battery survival. Publish a band only if held-out estimates agree with the observed band and differ by at most 2 percentage points at each site and displayed period. Otherwise omit it. Require sampled component outputs within 0.01 W or 0.01 capacity units of the corresponding game calculation.
- **Cost.** Use §8 warmed one- and three-map comparisons, zero steady allocations and the provisional under-1% median whole-tick goal. Measure direct hook cost too. Report inconclusive timing explicitly. Keep geography out of the tick path and remove any extra work with no demonstrable benefit.

#### Delivery and acceptance

1. **10b · Read-only overlay and compatibility audit.** Check `PlanetsmithClimateCache.IsValid` first. Use [Aspct’s confirmed interfaces](#aspct-on-climate-and-wind). Installed 2.2.1 inspected on 16 December exposes `Vector3 WindModel.PrevailingWind(Vector3 tileCenter, Vector2 longLat, StormTrack stormTrack)` and `PlanetsmithClimateCache.StormTrack`. Older straight belts are valid. For normalized center c, east = normalize(c × up), north = east × c. Project the **toward** vector onto east and north. Look back along its negative for the **from** label and upwind terrain. Match Planetsmith’s eight-way heading on every valid fixture, including both hemispheres, belt and compass boundaries, and older worlds. Withhold degenerate directions at poles. Compare against rendered Terrain text. No runtime dependency on `EastTangent`, `BeltAt`, `UpwindGraph` or `WindMapMode`.
   - Read only the selected tile and a bounded set of adjacent world tiles. Record the prevailing source, upwind water, relative elevation and saved `RainShadow`. One pure function over those inputs serves landing, pinned and settled sites. Require identical results before and after landing and reload. Cache only requested sites, invalidate on world, tile or settings changes. No planetary grid, background simulation or saved wind state.
   - Before designing the live hook, inspect the public Workshop Atmosphere Overhaul build (3830470974) and observe its baseline in a windowed profile. Claude found a `WindManagerTick` transpiler and ambient speed consumption. Document ownership and test the interaction in isolation. Default to bypassing our speed adjustment where double application or competing control cannot be ruled out. Never use its private project.
2. **10a · Extend the baseline after the inventory.** Before choosing a curve, repeat the paired prototype across at least three world seeds, with sea-facing coast, sheltered coast, open interior and mountain lee represented across the set. Record tiles, settings, noise seeds and starting phases. Compare vanilla, neutral and the prototype continentality curve over full years. Include low-output hours and capped production. Reserve fresh seeds for 10e. The first two tiles on one world only established that the hook reaches equipment.
3. **10c · Validate the live path in isolation.** Test fixed neutral and boundary factors on `Verse.WindManager.BaseWindSpeedAt(int)` with vanilla noise intact. Preserve weather scaling, Odyssey minima and local wind sources downstream. The same input speed, tile inputs and settings must repeat at the supplied tick, independently of call order. No extra random stream or sub-250-tick effects. Verify 10c safety before enabling geography.
4. **10d · Test a single geographic adjustment.** Freeze the upwind selection and terrain thresholds from 10b before measuring output. Use one mutually exclusive exposure result per tile. Compare opposing coast orientations, windward and lee sides, an inland plain, and a distant dry tile with no nearby barrier. Reverse the vector only in synthetic tests to isolate geometry. Test missing inputs and the 10d usefulness criteria. Do not add secondary coastal or rain-shadow multipliers.
5. **10e · Balance, equipment and cost.** Use at least three fresh world seeds, multiple noise histories and full years, all presets, wind off, absent and API-only controls. Run the paired ceiling check alongside realistic play with matched loads. Report yearly and quadrum energy, cap time, low-output runs, battery shortfalls, DBH pump capacity and water delivered separately. Test clear and obstructed paths and existing buildings without rebuilding. Vanilla Furniture Expanded – Power remains **unverified** until measured live alongside vanilla turbines and DBH. Measure performance here before committing to player features.
6. **10f · Controls, Weather tab and API.** Apply the defaults below. Explain the upwind reason and compare pinned sites. Label direction as prevailing “from” and live speed in game units. Never label the prevailing direction as an observed instantaneous heading. Avoid duplicating Terrain. Only show calibrated estimates with stated limits. Use keyed English text and preserve API v1. A separate read-only sample must distinguish prevailing direction, availability and observed map speed.
7. **10g · Regression gate.** Run the required §8 matrix once, including Atmosphere Overhaul, disabled wind, settings migration, multiple maps, world switching, missing climate, orbit, pockets, existing saves, removal, performance and load order. Verify no changes to weather odds, settlement or equipment rules. Record remaining gaps. Storm-specific work stays in Task 11, then filters, then Task 13 translation. Release remains on hold.

**Owner’s defaults.** After the gates pass, enable wind for Gentle, Balanced, Realistic and Extreme on fresh installations. API-only always disables gameplay wind. Preserve existing installations with wind off until explicitly enabled, including named presets and Custom. Settings apply across saves. Persist the choice independently of named preset refresh so reload, preset changes and unrelated resets cannot silently opt existing players in. Test fresh, legacy, missing-key, Custom, API-only and explicit opt-in round trips. A missing settings file alone cannot prove a fresh installation. Resolve ambiguous cases conservatively with wind off and document how fresh installs are identified before shipping.

**Handoff · 16 December 2026 · Codex.** Plan only. Reviewed `c5542ef`, installed Planetsmith 2.2.1 direction and label logic, rain-shadow semantics and current preset loading. No game tests or runtime edits. Next finish 10b with the live overlay comparison and public Atmosphere Overhaul audit. Run the 10a follow-up only for supported candidates. The prototype remains test-only.

#### Task 10 delegation · 16 December 2026 · Claude, recorded at the owner's request

**Earlier work checked.** `main` matched `origin/main` with no open PRs. §5 records Tasks 01–09 and 12a–12c.1 as accepted. The "Open" and "awaiting review" headings on the Task 09 review, 12a, the 12b follow-up and Anomaly/hidden.3 are outdated, because later §5 entries accept each of them. Accepted gaps carry forward: R5's whole-tick 1% test, multi-year real-time play, a single Windows run, and the licence notice and public source link before release. Within Task 10, the prototype covers one seed and two tiles and is test-only, the 10b in-game comparison is pending, and VFE Power is unmeasured. The owner's Gemini mockup and presentation proposal remain untracked.

**Basis.** The three tools were not benchmarked. Each step went to a tool based on its work in this repository and the shape of the step. Codex wrote the wind prototype, run script, roadmap, Weather tab and R5 analysis. Claude wrote the pure calculations and reviews, found the Atmosphere Overhaul transpiler and fixed preset loading in Task 08. Antigravity built the settlement harness, the Task 06 interface and the Task 09 matrix. Antigravity uses Neon High as orchestrator and Neon Low as executor. Codex uses GPT Astra 6.3 Medium and Claude uses Opus 5.5. Every step has a reviewer from a different tool, as §9 requires for Harmony hooks, public API changes and save behaviour.

| Step | Writer | Reviewer | Done when | Owner gate |
|---|---|---|---|---|
| 10b-1 Direction function and Terrain label parity | Codex | Claude | A pure function over the tile and bounded neighbours gives "from X" equal to Planetsmith's Terrain line on every fixture: both hemispheres, belt and compass boundaries, older worlds, none at the poles. Identical before landing, after landing and after reload. No new dependencies. | — |
| 10b-2 Atmosphere Overhaul audit, public Workshop build only | Claude | Codex | Records which mod controls map wind speed and whether our change would apply twice. Default to bypassing our speed change if that cannot be ruled out. Its game run waits until the 10b-1 runs finish. | — |
| 10b-3 Evidence table and recommendation | Codex builds the table, Claude writes the recommendation | — | Fixed sites including opposite coasts, a distant rain shadow and a high exposed interior. Overlay readings and any inference listed separately. | **A** · speed trial or direction only |
| 10a Extended baseline, only if gate A supports a speed trial | Antigravity | Codex | At least 3 world seeds. Sea-facing, sheltered, interior and mountain-lee sites. Full years. Low output and time at the cap recorded. Noise seeds and starting phases recorded. Fresh seeds reserved for 10e. | — |
| 10c Live Harmony hook in isolation | Claude | Codex | Exact off, API-only and neutral samples. Zero extra random draws. Repeat every regional factor exactly and apply it to the reloaded base speed with clamping. Speed within [0.04, 2]. Weather scaling, Odyssey minima and local sources still downstream. | — |
| 10d Single geographic adjustment | Codex fixes the rule and thresholds, Antigravity's executor runs the energy measurements | Claude | Exposed ≥ neutral ≥ sheltered at every sample. At least 3% annual energy difference each way within ±10%. Neutral tiles exact. No secondary coastal or rain-shadow multiplier. | **B** · keep or cut speed |
| 10e Balance and equipment | Antigravity | Claude decides keep or cut | 3 fresh seeds, all presets, with off, absent and API-only controls. Yearly and quadrum energy, cap time, lulls, battery shortfalls, DBH pump capacity and water delivered. VFE Power measured live. | — |
| 10e Performance | Codex | Claude | Warmed one- and three-map runs, no steady allocation, direct hook cost, inconclusive results reported as such. | **C** · is the effect worth its tick cost |
| [10f-1 Settings migration and API sample](#10f-1-settings) · [Review passed](#10f-1-confirmed), [integrated](#10f-integration), done | Claude | Codex | Fresh, legacy, missing-key, Custom, API-only and opt-in round trips. Existing installations keep wind off. API v1 unchanged. Separate read-only sample. | — |
| [10f-2 Weather tab wind](#wind-tab-10f-2) · [Review passed](#review-10f2), [integrated](#10f-integration), [wording changed](#gate-d-wording), [Gate D passed](#gate-d--passed--17-december-2026--owner) | Codex | Claude | Prevailing "from" direction, live speed in game units, upwind reason, pinned comparison, no repetition of the Terrain tab, keyed English text. Files are separate from 10f-1, so the two may run in parallel in separate worktrees. | **D** · owner checks visually |
| [10g Regression gate (§8)](#10g-regression-gate) · passed, [reviewed](#review-of-10g) and [accepted at Gate E](#gate-e--accepted--18-december-2026--owner) | Antigravity | Claude records evidence and gaps | The full §8 matrix plus Atmosphere Overhaul, wind off, multiple maps, world switching, orbit and pocket maps, existing saves, removal and load order. | **E** · accept Task 10 |

**If gate A finds no supportable overlay distinction,** skip 10a and 10d and leave the 10c hook unbuilt. 10e then covers performance only and confirms vanilla speed is unchanged. 10f shows direction only, and 10g runs as planned.

**Rules for every handoff.**

- Run only one windowed RimWorld at a time on this Mac. Only code-only or read-only work runs in parallel, in its own worktree.
- Neon Low runs only a fixed list of runs from Neon High. It changes no thresholds, fixtures or code, stops and reports on any failure, and links raw Pickle logs for every number.
- Each step's writer adds a §9 handoff and a `CHANGELOG.md` entry, then commits before the next tool starts.

#### 10b-1 · Terrain wind direction · 16 December 2026 · Codex

**Terrain parity verified. [Accepted after review](#review-of-10b-1--accepted--16-december-2026--claude) with the owner’s first-save rule.** Reviewed §5, history and code at `63914cc`. No open PRs, status contexts or check runs. Earlier acceptances and deferrals in the delegation above stand.

[TileWindReader](src/Game/TileWindReader.cs) checks cache validity and the existing surface binding, reads the saved track and asks Planetsmith for the toward vector. Reject zero wind before RimWorld can turn it into north. Use the game's heading to the source at 1% of the layer radius to preserve Terrain rounding. [Pure calculation](src/Climate/PrevailingWind.cs) rounds clockwise to even and selects the closest upwind tangent among at most six immediate neighbours, breaking ties by lower tile ID. Water, relative elevation and saved shadow are observations only. No retained wind cache, new dependency, runtime patch, speed, UI, save or API change.

[Pure tests](tests/Climate.Tests/Program.cs) cover both sides and ties at all eight compass boundaries. [Pickle feature](Mod/Pickle/Features/wind-direction.feature) and [steps](tests/Pickle.Steps/WindDirectionSteps.cs) capture the English Prevailing wind row at Listing_Standard.LabelDouble before landing, in a colony and after reload. Core profile and build as in the wind prototype above, 1280×820 window, seed local-weather-parity-beta, 5122, 30%, normal settings, Balanced. The legacy case uses a disposable world with zero track samples and reloads a copy stripped of both track nodes. No historical player save tested.

Build and checks from the repository root:

```sh
dotnet10=/opt/homebrew/opt/dotnet@10/bin/dotnet
"$dotnet10" run --project tests/Climate.Tests -c Release --no-restore
"$dotnet10" build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore -p:UseSharedCompilation=false -p:PlanetsmithDir="$HOME/Library/Application Support/Steam/steamapps/workshop/content/294100/3773634615/1.7/Assemblies"
zsh .local/wind/run.sh core/wind-direction core/tile-climate
zsh .local/wind/run.sh core/wind-direction
```

Clean runtime and steps build, 3,803 pure checks passed. [Tile climate](.local/wind/pickle/pickle-eyb6o04z) 1/1 passed with the known world-only pawn reference warnings. Direct launch without temporary Workshop links failed to find Harmony. [Fixture search](.local/wind/pickle/pickle-9uq5wszn) missed the southern hemisphere. Added tile 65731. [First lifecycle run](.local/wind/pickle/pickle-h6l96xuz) exposed Terrain drift on 53860 and the legacy fixture needed RimWorld’s Deflate XML suffixes.

[Precision diagnostic](.local/wind/pickle/pickle-y82ft4um) 42/42 rendered rows agreed. First reload reproduced every sample of the track after Mathf.FloatToHalf and HalfToFloat. **Strict identity failed on 1 of 14 fixtures.** At tile 53860 (25.89861° E, 43.62816° N) the original heading was 0.00107° below the W/NW boundary. Terrain itself changed from W to NW. Neighbour 53862 stayed upwind. Rounding the track in advance would disagree with Terrain before saving. Preserving the old label would disagree after loading. The diagnostic follows Terrain and permits only this observed first-save crossing in the final regression. Raw elevation and shadow values also have save precision limits. No speed inference follows from this sample.

| Track | 30° below / above | 60° below / above | Compass below / above | South / colony |
|---|---|---|---|---|
| Generated | 24726 / 62899 | 40550 / 2768 | 53860 / 43924 | 65731 / 100797 |
| Straight | 28063 / 77723 | 22485 / 16543 | Exact ties covered in pure tests | 65731 / 100797 |

[Final direction run](.local/wind/pickle/pickle-a13qwip_) after repeating `zsh .local/wind/run.sh core/wind-direction` with a second curved-track reload. 2/2 scenarios passed under the documented diagnostic allowance. 50/50 Terrain readings matched, both pole vectors withheld, 14/14 stable through landing, 13/14 stable on first reload, 8/8 stable on repeat reload. All selected final runs exited 0, no skips or flakes. Steam initialization and shutdown allocation warnings. Skipped equipment, speed, UI layout, DLC and compatibility suites because those paths are unchanged. Full matrix due at 10g.

**Next.** Claude reviews the direction reader and the save-precision evidence. Owner decision pending on tracking Terrain when its own label changes. Recommend matching Terrain at every stage and requiring stability once saved. No change to the acceptance criterion assumed. Windowed test slot released for Claude’s independent 10b-2 audit. Gate A remains open.

#### Review of 10b-1 · Accepted · 16 December 2026 · Claude

Reviewed `5122bd1` against the code, a fresh decompile of the installed Planetsmith 2.2.1 DLL and Codex's saved run logs.

- **Matches Terrain by construction.** `WindMapMode.Describe` computes `Mathf.RoundToInt(GetHeadingFromTo(c, c − PrevailingWind · Radius · 0.01) / 45) % 8` with `PlanetsmithClimateCache.StormTrack`. [TileWindReader](src/Game/TileWindReader.cs) uses the same vector, scale, track and round-half-to-even rounding. At runtime it calls only `WindModel.PrevailingWind` and `StormTrack`. No saved state, retained cache, patch, speed, UI or API change. Poles and invalid tiles return nothing.
- **Reran.** 3,803 pure checks passed. The steps build had no warnings or errors. The [final run](.local/wind/pickle/pickle-a13qwip_) log has 50 Terrain-matching readings and the single recorded 53860 W→NW shift. Two scenarios passed, none failed or skipped.
- **Southern boundaries untested (minor).** Every 30°, 60° and compass boundary fixture is northern. The south has only tile 65731 at 12.5° S, mid-belt. Planetsmith keeps a separate southern track. Risk is low because the reader calls Planetsmith's own function. Codex adds southern −30°, −60° and compass-boundary fixtures to its next game run, the 10b-3 evidence table.
- **Notes.** The first-save allowance is specific to tile 53860 on parity-beta, so a Planetsmith change fails loudly. The legacy case simulates an older world by stripping the track nodes. No historical player save was tested. `TileWindReader` ships but has no caller yet.

**Owner decision · 16 December 2026 · first-save rule accepted.** Planetsmith saves the storm track at half precision, so its own Terrain label can change once at the first save on a tile within about 0.001° of a compass boundary. Local Weather's "from" label matches Terrain at every stage, landing preview included, and must stay identical across every reload after the first save. This amends the 10b requirement that results be identical before and after landing and reload. It applies to the label only.

**Carried to 10d.** Any speed or exposure effect must use the storm track rounded to saved precision with `Mathf.FloatToHalf` and `Mathf.HalfToFloat`, for the speed calculation as well as the upwind-neighbour choice. Rounding is idempotent, so speed stays identical before and after the first save even where the label crosses a boundary. The upwind neighbour did not change in the runs, but a near tie could flip at first save in the same way.

**Next.** 10b-2 is Claude's Atmosphere Overhaul audit, followed by Codex's 10b-3 evidence table with the southern fixtures added. Gate A remains open.

#### 10b-2 · Atmosphere Overhaul audit · 16 December 2026 · Claude

**Owner direction · 16 December 2026.** Local Weather does not need feature parity with Atmosphere Overhaul. Atmosphere Overhaul is built on a very different framework. This audit only establishes compatibility: which mod controls map wind speed, whether our change would reach its systems or apply twice, and how the two behave when loaded together. It does not adopt Atmosphere Overhaul's features, models or presentation as targets for Local Weather.

**Result · passed. Owner decisions recorded below.** Static reading of the public Workshop build 3830470974 (1.7 assemblies dated 30 November 2026, ILSpy 11.2) and one windowed observation. No runtime or settings change. The private project was not used.

**Static findings.**

- **Atmosphere Overhaul reads map wind and never writes it.** Its `WindManagerTick` transpiler replaces only the plant-sway speed read and the sway shader call. Nothing in it patches `BaseWindSpeedAt` or the `WindSpeed` getter, so Local Weather's base-speed change cannot be applied twice.
- **Its own simulation owns wind, turbines and weather by default.** Defaults are the simulator weather engine (`weatherEngine` 0) and `globalDrivesMapWeather` on.
  - Ambient map wind comes from its global atmosphere sample first. Only without a sample does its vanilla-derived engine use `map.windManager.WindSpeed × 10` m/s, with a seeded rotating heading of its own rather than Planetsmith's.
  - On every map with its component, `CompPowerPlantWind` power comes from its cell-level wind field, scaled by air density and the turbine's facing. It also replaces blockage checks and rescales `PowerPercent`.
  - A priority-0 prefix skips vanilla `WeatherDeciderTick` whenever its global simulation supplies precipitation. Vanilla weather selection then stops, and with it Local Weather's `CurrentWeatherCommonality` rain and fog adjustment.
  - It also patches `MapTemperature.OutdoorTemp` and `SeasonalTemp`. The effect on Local Weather's day–night patch is unverified.
- **Not patched.** DBH wind pumps keep reading vanilla map wind. Its DBH compatibility assembly patches water storage, ceiling fans and needs only.
- **Tile IDs differ.** On a new world it builds the full globe whatever the coverage: 590,492 tiles at 30% instead of 119,904. Fixture tile IDs do not carry over. Saved partial worlds are expanded on load, and the old tiles keep their IDs.

**Observation.** [AO audit run](.local/wind/pickle/pickle-spudoe0m) on Mac, 1280×820 window. Harmony → Core → Workshop Planetsmith 2.2.1 → Atmosphere Overhaul → RimLogging → Pickle → Local Weather defaults (Balanced). Seed local-weather-parity-beta, 30%, normal settings. The wind trial's tile 53393 is ocean on the full-globe world, so the [scenario](Mod/Pickle/Features/wind-atmosphere.feature) and [steps](tests/Pickle.Steps/AtmosphereWindSteps.cs) settle the nearest valid land tile, 133482 at (−21.78°, 17.52°), tropical rainforest. They read Atmosphere Overhaul by reflection only.

- Its GPU global climate ran through WebGPU on Metal (Apple M5). After two game hours, the global sample was available and it was driving map weather.
- Map wind was 0.214 in game units while its ambient wind was 11.76 m/s. Turbine cell winds were 4.5–10.0 m/s and an unobstructed vanilla turbine produced 1,130.8 W. Vanilla's formula at that map wind would give about 490 W.
- A temporary ×1.10 postfix on `BaseWindSpeedAt` moved map wind from 0.21452 to 0.23597 at the same tick, but left its ambient wind unchanged at 11.762939 m/s. Switching it to its vanilla-derived engine gave the same result, because the global sample still takes precedence.
- 1/1 passed with no errors logged, game exit 0. Two earlier attempts failed in the test itself: the ocean fixture, then a reflection lookup. Neither involved Local Weather code.

**Conclusion for 10c.** Atmosphere Overhaul controls turbine output and ambient wind on its maps, so a Local Weather speed change would not reach turbines there. It would still reach DBH pumps and anything else that reads vanilla map wind, which would give an inconsistent story. Recommend bypassing the speed adjustment, neutral factor, whenever Atmosphere Overhaul is active. Keep the Planetsmith direction label, describe it as prevailing, and do not try to match Atmosphere Overhaul's own heading. Per the owner's direction, there is no attempt at parity.

**Open for the owner.**

1. Approve the 10c bypass above.
2. Rain and temperature, outside Task 10. With default settings, Atmosphere Overhaul replaces vanilla weather selection, so Local Weather's seasonal rain and fog odds, and the landing forecast built on them, do not describe weather on its maps. Decide whether to document this as a known limitation in `docs/COMPATIBILITY.md` and the Weather tab, or to investigate further. The temperature interaction is unverified.

**Coverage gaps.** One seed, one tile, two game hours, Core only, Mac. No DBH, reload, Windows or Atmosphere Overhaul settings beyond the weather engine switch. The no-sample vanilla-derivation path was read but not exercised. 10g fixtures must use coordinates when Atmosphere Overhaul is loaded.

**Owner decisions · 16 December 2026.** These supersede the two open items above.

- **Declare Atmosphere Overhaul incompatible.** Do not build a 10c bypass. Atmosphere Overhaul runs its own wind and rain cycles, and its rain would break the Weather tab forecast as well as our wind. The mod should state the incompatibility openly and announce it when the game launches. Planetsmith's own `incompatibleWith` list does not name Atmosphere Overhaul, and no Planetsmith compatibility statement for it is on record. The announcement mechanism is still to be chosen: `incompatibleWith` in `About.xml`, a launch message, or both.
- **Wind and rain must be noticeable in every playthrough.** Atmosphere Overhaul shows that dynamic wind makes players notice it. Local Weather's wind and rain should do the same. Ideas from Atmosphere Overhaul may be considered, but its model is a cell-based simulation and differs in many ways. Use only its public behaviour and ideas, never its code.
- **Roadmap conflict to resolve before 10c.** The [roadmap](#task-10-wind-roadmap) currently says one map-wide speed and one prevailing direction, and drops a second noise process, seasonal cycles, invented gusts and special calm events. The new direction asks for wind dynamic enough to notice. Revise the 10c–10e scope and limits before 10c starts. The earlier direction still applies: variation should trace back to what Planetsmith simulates, and it must justify its tick cost.

**Incompatibility declared · 16 December 2026 · Claude.** The owner chose both mechanisms. [About.xml](Mod/About/About.xml) lists `acutus.AtmosphereOverhaul.release` under `incompatibleWith` and its description says so. [IncompatibleMods](src/Bootstrap/IncompatibleMods.cs) postfixes `MainMenuDrawer.Init`, logs one warning and opens one keyed notice per launch when any active package ID starts with `acutus.atmosphereoverhaul`. Gameplay features keep running. [COMPATIBILITY](docs/COMPATIBILITY.md#incompatible-mods) records the decision.

- **Checks.** Clean runtime and steps builds, 3,803 pure checks. [Incompatible mods](Mod/Pickle/Features/incompatible-mods.feature) passed 1/1 in the [Atmosphere Overhaul profile](.local/wind/pickle/pickle-g_e34swu) with the expected title and text, and 1/1 in the [Core profile](.local/wind/pickle/pickle-jqscbdl4) with no notice. No errors logged.
- **Gap.** The runner's main-menu step closes open dialogs before the check, so the test confirms the notice was created and reopens it for a [screenshot](.local/wind/pickle/pickle-g_e34swu/pickle-reports/screenshots/manual--incompatible-notice--step0.png). A normal launch without Pickle was not observed. Two earlier attempts showed only the log warning: the first opened the dialog before the main menu built its window stack. Text is English only until Task 13.

```sh
# .local/wind/run-ao.sh is run.sh plus a temporary link to Workshop item 3830470974.
# The .local/wind/ao profile is the core profile with acutus.atmosphereoverhaul.release after Planetsmith.
zsh .local/wind/run-ao.sh ao/wind-atmosphere
```

#### Review of 10b-2 · Accepted · 16 December 2026 · Codex

Reviewed `a26fbf0`, `545b3b1` and `912365a`. The [paired readings](.local/wind/pickle/pickle-spudoe0m/stdout.log) show a single ×1.10 response in map wind and unchanged ambient wind with a global sample in both engine modes. Only the default map ratio is asserted automatically. The turbine reading was a snapshot, not a paired power test. The public Workshop package ID matches About.xml. Keep the incompatibility declaration and launch warning. No speed bypass.

[Pickle’s startup check](tests/Pickle.Steps/IncompatibleModsSteps.cs) now waits for the initial menu without dismissing dialogs, counts the original windows and checks translated text. Run [the feature](Mod/Pickle/Features/incompatible-mods.feature) alone on fresh launches. Removed the static test reference from [IncompatibleMods](src/Bootstrap/IncompatibleMods.cs). The hook and gameplay are unchanged.

- `/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release` built both projects with zero warnings or errors. `/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release` passed 3,803 checks.
- `zsh .local/wind/run-ao.sh ao/incompatible-mods core/incompatible-mods` on Mac, windowed 1.7.5028 rev893, same load order as the audit, Planetsmith 2.2.1, Pickle seed 5122, no world. [Atmosphere Overhaul](.local/wind/pickle/pickle-t8f9fn7c) logged one warning and had one original dialog open. [Core](.local/wind/pickle/pickle-wtv58svr) had neither. Each passed 1/1, exit 0, no errors, skips or flakes. Both logged Steam initialization warnings outside Steam.
- No non-Pickle launch or Windows check. Reused the unchanged wind audit evidence. Direction, DLC, saves and balance are unaffected. Prior tasks accepted, no open PRs or GitHub checks reported. Existing release gaps stand.

**Next.** 10b-3 evidence table including southern boundaries. Gate A remains open. Revisit dynamic wind before 10c.

#### 10b-3 · Wind evidence · 16 December 2026 · Codex

**Evidence for Gate A.** Checked §5, the direction reader, incompatibility code and history through `0340546`. No open PRs, status contexts or check runs. Earlier acceptances and deferrals stand, including Dynamic Atmosphere. Workshop Planetsmith updated to 2.3.1. Only the [Pickle feature](Mod/Pickle/Features/wind-direction.feature), [wind steps](tests/Pickle.Steps/WindDirectionSteps.cs), [optional world coverage](tests/Pickle.Steps/LandingAndWeatherSteps.cs), plan and changelog changed.

**Observed before landing.** Full globe, local-weather-parity-beta. Coordinates are longitude then latitude in degrees, east and north positive. The test reads Wind and Rain Shadow tile colours from the active overlay code and captures the rendered Terrain row. These are tile values, not screenshot samples or an arrow at every tile. W means “Westerlies, from W” (RGB 240/163/46), NE means “Polar easterlies, from NE” (133/117/224). All vectors had unit length within 0.0001. Shadow is saved moisture depletion, followed by its overlay RGB. Δ is the nearest upwind neighbour’s elevation minus the site's. Only 382204 is water.

| Tile | Longitude, latitude | Wind | Elevation m | Rain mm/y | Shadow % · RGB | Upwind tile · Δ m |
|---|---|---|---:|---:|---|---|
| 382205 | 175.9096, 45.0648 | W | 18.3 | 1105 | 0 · 71/71/76 | 382204 ocean · −22.5 |
| 247961 | 59.1826, 44.9793 | W | 17.7 | 631 | 0.0022 · 71/71/77 | 8523 · +6.8 |
| 337268 | −61.1444, −31.7389 | W | 399.6 | 300 | 0 · 71/71/76 | 67148 · −4.5 |
| 93356 | 143.2403, 29.2089 | W | 2667.8 | 362 | 60.30 · 217/150/70 | 494534 · −266.8 |
| 224577 | 143.5139, 29.3673 | W | 2780.7 | 197 | 71.23 · 208/124/59 | 93356 · −112.9 |
| 494549 | 144.6159, 29.9955 | W | 2318.2 | 298 | 20.68 · 180/192/114 | 494548 · +286.5 |
| 142641 | 38.7353, 34.9033 | W | 622.8 | 157 | 2.84 · 110/132/105 | 273861 · −40.8 |
| 501532 | 168.0904, −73.6099 | NE | 837.7 | 196 | 13.93 · 163/186/120 | 501531 · +17.6 |

**Inference for review.** The two temperate coasts have the same wind reading. At 382205 the ocean is directly upwind, while at 247961 ocean tile 459995 is downwind (alignment 0.990). The latter has little local rise. Offshore alone does not establish shelter. Compare the inland plain 337268 with the rising slope 93356, exposed summit 224577 and lee 494549. Every neighbour of the summit is at least 82 m lower, yet its shadow exceeds the lee's. At the two dry sites the highest neighbour is only 6 and 18 m above the site. In the [discovery survey](.local/wind/core/sites.csv), eight successive nearest-upwind steps reach 498909 (1048 m) and 274349 (1371 m) respectively. This illustrates distant relief without identifying the exact moisture source. The regression reads only immediate neighbours. Neither the shadow nor the belt measures local wind speed.

**Persistence.** Across preview, landing and two reloads, all eight sites kept both overlay colours, the Terrain description, upwind ID, water status and terrain contrast. Raw readings matched through landing and between reloads. First save rounded elevation and rainfall to whole units and changed shadow by at most 0.00015 absolute on these sites. Do not rely on raw float identity.

**Southern boundaries.** On the generated southern track, 256266 / 429098 bracket −30° (E / W), 540818 / 203348 bracket −60° (SW / SE), and 383346 / 283107 bracket 247.5° (SW / W at preview). The belt coordinates include track displacement. The [initial run](.local/wind/pickle/pickle-0y530cei) failed 1 of 3 because Terrain at 283107 shifted W → SW on first reload. The accepted first-save rule now checks both observed crossings against the predicted half-precision track. At 283107 the heading moved 247.5127° → 247.4052° with neighbour 283111 unchanged. At 53860 it moved 292.4989° → 292.5054° with neighbour 53862 unchanged. The shift can exceed 0.1°. Neither changed again. Keep the 10d saved-precision requirement.

**Reproduction.** Mac, windowed 1280×820, Harmony 3.0.5.0, Core 1.7.5028 rev893, Planetsmith 2.3.1, RimLogging 3733484696, Pickle 3791648678, Local Weather 1.0.0 Balanced, in that order. Seed 5122, default Planetsmith, normal world settings, parity-beta 30% curved and simulated legacy (colony 100797), 100% generated track (3217). No time-series trial.

```sh
dotnet10=/opt/homebrew/opt/dotnet@10/bin/dotnet
"$dotnet10" run --project tests/Climate.Tests -c Release --no-restore
"$dotnet10" build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore -p:UseSharedCompilation=false -p:PlanetsmithDir="$HOME/Library/Application Support/Steam/steamapps/workshop/content/294100/3773634615/1.7/Assemblies"
zsh .local/wind/run.sh core/smoke core/tile-climate
zsh .local/wind/run.sh core/wind-direction
```

Clean build and 3,803 pure checks passed. [Smoke](.local/wind/pickle/pickle-ofi65nnk) and [tile climate](.local/wind/pickle/pickle-y1zqpx33) each passed 1/1. [One-off full-globe discovery](.local/wind/pickle/pickle-42_u4lz0) passed 1/1. Removed the survey scan after selecting fixed sites. The initial direction launch and [first passing rerun](.local/wind/pickle/pickle-99s5ni8z) logged a pre-scenario OnGUI exception in Prefs.UIScale during Waylith scroll handling.

[Final wind log](.local/wind/pickle/pickle-bhbddz5r/stdout.log) and [summary](.local/wind/pickle/pickle-bhbddz5r/pickle-reports/summary.json) passed 3/3 with no errors, 110/110 Terrain matches and 32 overlay pairs. The globe scenario took 16.4 s. All final runs exited 0 without skips or flakes. Installed mod metadata and shutdown allocation warnings remain. One seed, Core only. No equipment, DLC, compatibility or balance runs for this test-only change. Broader 2.3.1 Core regression still due before 10c and full matrix at 10g.

**Next.** Claude writes the Gate A recommendation using these observations. Owner decides whether to trial speed or retain direction alone. No hook or speed rule introduced.

#### Review of 10b-3 and Gate A recommendation · 16 December 2026 · Claude

**Review · accepted.** Checked `a91a9dc` against the code and the [final log](.local/wind/pickle/pickle-bhbddz5r/stdout.log). 3/3 scenarios passed, with 110 Terrain matches and 32 overlay readings (8 sites × 4 stages). Both overlay colours and the Terrain line stayed the same at every stage. Only rounding changed at first save, including one water alignment at 247961 moving from 0.408 to 0.407. Reran 3,803 pure checks and the steps build against the 2.3.1 DLL, with zero warnings. Overlay access through `PlanetsmithOverlay` and `WindMapMode` is in test steps only. The runtime reader is unchanged. The Waylith OnGUI exception appeared only in earlier runs, before the scenario started.

- **First-save note corrected.** The accepted rule says the Terrain label can change "on a tile within about 0.001° of a compass boundary". The measured heading shifts were 0.0065° at 53860 and 0.1075° at 283107. More tiles can change label at first save than that wording implies. The rule itself (match Terrain at every stage, stable after first save) and the 10d half-precision requirement are unchanged.
- **Fixture IDs.** The eight evidence sites are on a 100% globe. Record them by coordinates and coverage, because their IDs do not carry to 30% worlds.

**What the evidence shows for Gate A**

1. **Sea-facing is a repeatable distinction a player can read.** 382205 and 247961 share the same belt, the same zero rain shadow and almost the same elevation. The only difference is whether the ocean lies upwind (382205) or downwind (247961). A player can see it at landing from the wind arrow and the coastline, and it held at all four stages. This is the one distinction that meets the roadmap's bar: an overlay reason the player can check.
2. **Rain shadow does not mark shelter.** Shadow ranks the sites as summit 71%, windward slope 60%, lee 21%, distant southern site 14%, distant northern site 2.8%. The exposed summit is the most depleted, and the sheltered lee is one of the least. Shadow records moisture lost along the whole path, not local shelter. So the roadmap's clause "where the rain shadow corroborates the barrier" fails on this world. Do not use rain shadow as a speed input. It stays a display value.
3. **Shelter would rest on terrain alone.** At 494549 the upwind neighbour is 287 m higher. A shelter rule would depend on that neighbour's elevation only. Planetsmith's overlays do not show it, although the player can check elevation on the Terrain tab. This is a Local Weather hypothesis, not something Planetsmith simulates. The same applies to treating the summit 224577 as exposed.
4. **Limits.** One seed, Core only, one site per class, picked by hand. These are counterexamples, not calibration. They say nothing about how many tiles fall into each class, so they cannot show whether players would often notice. Thresholds belong to 10d.

**Conflict with the owner's 10b-2 direction.** Gate A was written as "speed trial or direction only", with a single static factor per tile within ±10% of annual energy. On 16 December the owner asked for wind that is noticeable and dynamic in every playthrough, and asked for the roadmap to be revised before 10c. A static factor that only affects sea-facing coasts, and perhaps lee slopes, cannot meet that alone. Most colonies would be neutral, and a few per cent of turbine output is hard to notice. The 10c–10e scope needs revising whichever way Gate A goes.

**Recommendation.** Approve a narrowed speed trial rather than direction only.

- One exposure class per tile from the immediate upwind neighbour along the half-precision track. **Exposed** if it is open water. **Sheltered** only if the owner accepts terrain-only shelter (point 3). **Neutral** otherwise. No rain-shadow or continentality input. Continentality stays a comparison curve.
- 10a, run by Antigravity, adds the class count across at least three seeds before any threshold is fixed. If almost every tile is neutral, report that before 10c.
- Revise the 10c–10e scope for noticeable dynamic wind before 10c starts, as the owner already decided. Variation must still trace to Planetsmith's belts and storm track and justify its tick cost.
- If the owner rejects terrain-only shelter, the trial has only exposed and neutral classes. 10d's "exposed ≥ neutral ≥ sheltered" check then reduces to exposed ≥ neutral.
- Direction only remains the fallback if 10d or 10e cuts speed.

**Open before 10c.** Owner Gate A decision and the shelter question. Roadmap revision for dynamic wind. Broader Planetsmith 2.3.1 Core regression. Dynamic Atmosphere stays deferred by the owner. No code, hook or threshold changed in this review.

**Next.** Owner decides Gate A. If approved, Antigravity runs 10a with the class count, then the roadmap is revised before 10c.

#### Gate A · Owner decisions · 16 December 2026

**What Planetsmith simulates.** Checked against the [guide](https://aspctt.github.io/planetsmith/) and the 2.3.1 source. `WindModel` gives direction only: a unit vector by belt (trade winds below 30°, westerlies to 60°, polar easterlies beyond), constant all year. There is no wind speed or air pressure. The storm track is the jet stream above the middle latitudes. It is not a belt of its own. It moves all three belt boundaries poleward or equatorward at each longitude, separately in each hemisphere, from random waves plus waves raised by mountains (Charney and Eliassen). Rain shadow is moisture already lost by the air, carried downwind and reset at the sea. `OrographyPass` notes that 74% of land rises less than 25 m to its upwind tile and 98% less than 100 m, so shelter from terrain would be rare.

**Decisions.**

1. **Gate A · speed trial approved, with a belt-based model.** Base speed comes from the tile's position in its belt, from `StormTrack.BeltLatitude`. Calmer near the equator and the 30° boundary, steady in the trade winds, strongest in the westerlies near the storm track, moderate in the polar easterlies. Sea-facing exposure from 10b-3 is added on top. Rain shadow is not an input.
2. **Balanced is vanilla with a 10% flavour.** The existing Balanced ceiling, `abs(Ewind / Econtrol − 1) ≤ 0.10`, stays. Describe Balanced to players that way.
3. **Slider up to 30%.** Players can choose a stronger wind effect, up to ±30% of vanilla annual energy. This is the separate decision the 10c safety rule asked for. 10e must measure the 30% setting as well as Balanced.
4. **Explore variation for interest.** The owner wants wind that develops more interest than a fixed belt profile. Two candidates for 10a, each traced to Planetsmith fields and measured separately:
   - **Monsoon season.** Stronger wind in the wet season where `MonsoonStrength` is high. Speed only, never direction, because `PrevailingWind` excludes the monsoon.
   - **Local contrast.** Temperature and moisture differences between a tile and a bounded set of nearby tiles, by season. Use sea-level temperature, because cooling with height is not a pressure difference. Compute on demand per requested tile and cache it, so the tick reads only a stored factor. No planetary grid, per §1.

**Consequences.**

- The roadmap's "one map-wide speed", "no seasonal wind cycle" and "no larger preset effects" lines are superseded. Revise 10a–10e for the belt model, the two candidates, the slider and their tests before 10a starts.
- 10a compares vanilla, the belt profile alone, belt plus exposure, and each candidate. Report how many tiles fall in each class and how often each colony would notice a difference.
- Players must be able to predict the effect from overlays they can see: wind belts, the storm track's bend, coastlines and the Monsoon map. Any candidate that cannot be explained that way is cut.

**Task 11 · storms, for later.** Planetsmith does not simulate tropical cyclones. Storm seasons and frequency per tile can follow the same belt, monsoon and contrast inputs as wind.

<a id="storm-owner-hurricanes"></a>

**Owner direction on hurricanes · 16 December 2026.** No moving hurricane on Planetsmith's world map. Aspct may add one after seeing what Local Weather models from his climate data. A hurricane on the local map is enough. Design notes for Task 11, not yet scoped:

- **Path.** Work out a typical path from the belts rather than simulating storms: forming over warm sea at low latitudes, moving west in the trade winds, turning poleward near the 30° boundary, then east along the storm track. Score each requested tile by its distance from that path. Intensity is highest at the centre and weakens inland with `Continentality`. Compute on demand per tile, as for wind.
- **Rolls.** Each roll is a deterministic function of the world seed, the year, the season and a coarse ocean region. Every colony inside one storm's swath is hit by the same storm, with no saved state, and the roll repeats after a reload. Rolls run only when conditions are ripe: late summer and warm sea.
- **Timing.** No movement is simulated. Rather than hitting every tile at once, delay each map's arrival by its distance along the path, from hours to about a day. A warning letter can go out ahead.
- **Effect.** A game condition on each affected map, using the game's own storm weathers and high wind. Optional, with its own setting.
- **Gravship storm chasing · owner direction · 16 December 2026.** With Odyssey, a gravship colony chooses where to land, so a hurricane season it can forecast becomes a choice: chase the storm or flee it. The deterministic rolls already decide in advance which tiles a storm hits and when. Show this as a warning or forecast on the tile, not as a moving storm on Planetsmith's map. Chasing needs a reward worth the risk, such as a turbine surge or fire-quenching rain, against damage or a hazardous landing. Orbit and pocket maps never get hurricanes. Test forecast agreement after reload, landing during a storm, departure and return without duplicate effects. Measure incremental turbine energy against a matched landing. Wind at or above 1.5 already saturates vanilla turbines, so a further surge may give no benefit.
- **Checks when scoped.** §1 still holds: no background world simulation and no planetary grid at runtime. Dynamic Atmosphere already simulates moving hurricanes, and the owner has deferred the decision on it. Revisit that decision when Task 11 starts.

#### Gate A roadmap and 10a brief review · 16 December 2026 · Codex

**Accepted for test-only 10a with the corrections above.** Reviewed the recommendation and owner decisions at `50bb12a` and `6202c6c`, the revision at `27dafbb` and the additions at `f31ced7`. Earlier groups through 10b-3 are clear under §5 and the recorded deferrals. No open PRs, check runs or status contexts on the reviewed head. Changed this plan and CHANGELOG.md only.

- The [10b-3 evidence](#10b-3--wind-evidence--16-december-2026--codex) supports testing ocean exposure. The summit’s shadow rules out a simple shadow-to-shelter mapping. Belt strength, seasonality and contrast remain hypotheses. The owner’s Gate A decision supersedes the earlier shelter proposal.
- The prototype’s factor guard would silently disable the strongest samples. Hourly speed averages also miss capped energy and short lulls. The revised brief specifies endpoint checks, matched turbine measurements and individual comparisons. The four-preset matrix belongs to 10e. The hurricane reward remains unverified.
- Verified the Planetsmith 2.3.1 reference and Workshop DLLs with `shasum` (both `6058a4c58a36a6b25a90117243b8b67024481a28`). Inspected PlanetsmithClimateCache, ClimatePass, SeasonalityPass, AridityPass and StormTrack. Checked installed RimWorld 1.7.5028 with `ilspycmd -t RimWorld.SurfaceLayer` and `ilspycmd -t RimWorld.CompPowerPlantWind` against Assembly-CSharp.dll, plus Verse.WindManager. Rechecked the [3/3 direction report](.local/wind/pickle/pickle-bhbddz5r/pickle-reports/summary.json). No build or new Pickle runs for documentation changes. `git diff --check` passed.

**Next.** Antigravity prepares the fixed survey and paired runs under the [10a brief](#10a-brief--belt-exposure-and-contrast-survey). Codex reviews the results. The owner sees the summary and the broader Planetsmith 2.3.1 Core regression remains due before 10c. Dynamic Atmosphere stays deferred. No live speed change approved by this review.

#### 10a · Belt, exposure and contrast survey · 16 December 2026 · Antigravity

**Test runs passed. [Review reopened 10a](#10a-review--16-december-2026--codex).** No runtime code changed (`src/` and `Mod/1.7/Assemblies/LocalWeather.dll` untouched). Added [WindSurveyModel](tests/Pickle.Steps/WindSurveyModel.cs) (pure scoring and shaping linked into `Climate.Tests`), parameterized [WindTrial](tests/Pickle.Steps/WindTrial.cs) up to `0.30f`, added pure unit tests in [Program.cs](tests/Climate.Tests/Program.cs), and added [wind-survey.feature](Mod/Pickle/Features/wind-survey.feature) and [WindSurveySteps.cs](tests/Pickle.Steps/WindSurveySteps.cs).

**Pre-registered trial parameters (before running).**
- **Belt profile (`|beltLat|` raised-cosine):** `(0°, −0.80), (15°, +0.15), (30°, −0.75), (47°, +1.00), (60°, +0.10), (75°, +0.35), (90°, −0.20)`.
- **Candidate weights:** `w_belt = 0.65`, `w_exposure = 0.35`, `w_monsoon = 0.35`, `w_temp = 0.30`, `w_moist = 0.25`. Neighbourhood radii surveyed: `R = 1, 2, 3` (paired runs at `R = 2`, comparing all-neighbour vs land-only).
- **Character shaping:** `gain` in `[0.8, 1.2]` (`15° → 0.8`, `47° → 1.2`, `0°/30°/60°/90° → 1.0`), `ReferenceMean = 0.55` (empirical clamped mean of RimWorld 1.7 `WindManager.BaseWindSpeedAt`), order of operations: shape around `0.55` clamped `[0.04, 2]`, then multiply by `F` clamped `[0.04, 2]`.
- **Decision thresholds:** drop redundant scores at `|r| >= 0.70` or negligible land-only dynamic range; require `>= 3.0%` Balanced annual separation or `>= 3.0 pts` Balanced peak-minus-trough quadrum spread (`>= 8.0 pts` at 30%) within `±k` annually at every site. Fresh seeds reserved for 10e.

**Save precision, out-of-order ticks, and live turbine check.**
- Verified `Verse.WindManager`, `RimWorld.SurfaceLayer`, `RimWorld.CompPowerPlantWind`, and Planetsmith 2.3.1 `MonsoonPass.RainfallAt` via `ilspycmd`. `System.Half` matched `Mathf.FloatToHalf/HalfToFloat` on all 720 `StormTrack` samples.
- Across all 12 `local-weather-parity-beta` fixtures (both hemispheres) and 5 out-of-order/year-wrap ticks (`day 45 → day 5 → day 59 → day 0 → day 45`), quantized inputs, upwind neighbour ID/water flag, all 5 scores, and `F` matched 100% bit-for-bit across landing preview, landed colony, and save reload.
- `WindTrial.Adjust(1.0, 0.70, 0.30) == 0.70` and `WindTrial.Adjust(1.0, 1.30, 0.30) == 1.30` reached `WindManager.WindSpeed` cleanly. Live unobstructed `CompPowerPlantWind` (`250` `CompTick`s) matched `-PowerConsumption × min(WindSpeed, 1.5)` within `0.01 W` across calm, moderate, capped (`>= 1.5`), and `Rain`.

**Four-world land survey (`R = 2`, Pickle seed 5122, normal settings).**
- **Ocean seasonal temperatures & missing inputs:** `100.0%` of ocean tiles (`435,103 / 435,103`) carried valid `WinterMinimumTemperature` and `SummerMaximumTemperature` (`0` fallbacks to annual temperature; `0` missing land fields across `515,101` land tiles).

| World (coverage) | Land / Ocean | Belt `>=0.3` / `<=-0.3` | Exp `=1` | Monsoon `>=0.3` | TempAll / Land `>=0.3` | MoistAll / Land `>=0.3` | Balanced `|F−1|>3%` / `>7%` (sum / eq / win) | Mtn `>=1500m` raw → sea |
|---|---:|---:|---:|---:|---:|---:|---|---|
| `parity-beta` (100%) | 348,808 / 241,684 | 20.7% / 33.5% | 1.7% | 11.2% | 0.9% / 0.7% | 3.0% / 0.0% | 40.1/0.7 · 39.6/0.5 · 40.1/0.3 | 0.005 → 0.001 (n=7,066) |
| `parity-beta` (30%) | 59,236 / 60,668 | 24.2% / 39.8% | 2.2% | 11.4% | 0.8% / 0.6% | 2.8% / 0.3% | 50.4/1.0 · 50.1/0.9 · 51.1/0.8 | 0.084 → 0.000 (n=285) |
| `wind-10a-north` (30%) | 56,219 / 63,685 | 32.9% / 25.7% | 1.9% | 12.1% | 1.3% / 1.0% | 3.6% / 0.4% | 40.7/0.9 · 41.4/0.7 · 43.0/0.5 | 0.035 → 0.000 (n=1,966) |
| `wind-10a-south` (30%) | 50,838 / 69,066 | 33.0% / 31.7% | 2.3% | 12.6% | 1.6% / 1.3% | 4.6% / 0.8% | 51.2/1.1 · 50.8/0.8 · 51.3/0.5 | 0.060 → 0.000 (n=2,054) |

- **Key correlations (`parity-beta` 100%, `R1 / R2 / R3`):** `temp_sum_all` vs `temp_win_all` = `+0.965 / +0.955 / +0.944` (not seasonal); `temp_win_all` vs `moist_all` = `+0.573 / +0.605 / +0.627`; `monsoon` vs `continentality` = `−0.623`; `Belt` and `Exposure` had `|r| < 0.35` with every other score.

**Selected fixtures (34 settleable tiles across three 30% worlds; recorded in `.local/wind/10a/fixtures-*.json`).**
- `local-weather-parity-beta` (12): `doldrums` 180 (−25.46°, 0.00°), `trade_winds` 87962 (−38.22°, +13.07°), `horse_latitudes` 62899 (−34.03°, +26.47°), `westerlies_stormtrack` 110861 (−31.98°, +42.55°), `polar_easterlies` 5457 (−10.48°, +70.31°), `sea_facing_coast` 91525 (−55.23°, +41.98°), `leeward_coast` 24663 (−48.66°, +42.37°), `strong_monsoon` 38364 (+37.00°, +18.19°), `strong_contrast` 54185 (+35.63°, +17.49°), `inland_plain` 37100 (−17.46°, +12.19°), `mountain` 28975 (+39.67°, +32.17°, 2,518 m, `rawT 0.24 → 0.00`), `southern_control` 95363 (+11.23°, −13.07°).
- `local-weather-wind-10a-north` (11): `doldrums` 3898, `trade_winds` 46133, `horse_latitudes` 42272, `westerlies_stormtrack` 10241, `polar_easterlies` 84678, `sea_facing_coast` 99344, `leeward_coast` 23357, `strong_monsoon` 12004, `strong_contrast` 112068, `inland_plain` 90976, `mountain` 54807 (2,741 m, `rawT 0.14 → 0.00`).
- `local-weather-wind-10a-south` (11): `doldrums` 3898, `trade_winds` 112514, `horse_latitudes` 15061, `westerlies_stormtrack` 46450, `polar_easterlies` 79029, `sea_facing_coast` 105506, `leeward_coast` 108491, `strong_monsoon` 1262, `strong_contrast` 2523, `inland_plain` 56995, `mountain` 42578 (3,077 m, `rawT 0.28 → 0.00`).

**Paired 250-tick full-year turbine energy (14,400 intervals/year, 1.5 cap; `k = 0` matched vanilla bit-for-bit on all 34 sites).**

| Arm | Fixed Clear `k=0.10` (34 sites) min / max / maxQSpd | Fixed Clear `k=0.30` (34 sites) min / max / maxQSpd | Synthetic weather (no interpolation; superseded below) `k=0.10` (12 beta sites) | Synthetic weather (no interpolation; superseded below) `k=0.30` (12 beta sites) | Ceiling check |
|---|---|---|---|---|---|
| `vanilla` | 0.00 / 0.00 / 0.00 (low 22.58%, lull 9.1h, cap 3.30%) | — | 0.00 / 0.00 / 0.00 (low 21.83%, lull 9.4h, cap 7.45%) | — | Control |
| `belt` | −4.87% / +5.84% / 1.10 | −14.96% / +16.90% / 3.52 | −4.24% / +5.30% / 1.67 | −13.05% / +15.17% / 4.77 | Pass |
| `belt_exposure` | −4.87% / +8.90% / 1.73 | −14.96% / +25.07% / 5.50 | −4.24% / +7.35% / 1.67 | −13.05% / +20.56% / 4.77 | Pass |
| `belt_exposure_monsoon` | −4.81% / +8.90% / 2.85 | −14.77% / +25.07% / 8.41 | −4.24% / +7.35% / 2.16 | −13.05% / +20.56% / 6.29 | Pass |
| `belt_exposure_temp` | −4.87% / +8.90% / 1.73 | −14.96% / +25.07% / 5.50 | −4.24% / +7.35% / 1.80 | −13.05% / +20.56% / 5.22 | Pass |
| `belt_exposure_moist` | −4.87% / +8.90% / 1.73 | −14.96% / +25.07% / 5.50 | −4.24% / +7.35% / 1.67 | −13.05% / +20.56% / 4.77 | Pass |
| `combined_no_moist` | −4.81% / +8.90% / 2.89 | −14.77% / +25.07% / 8.31 | −4.24% / +7.35% / 1.96 | −13.05% / +20.56% / 5.35 | Pass |
| `character_only` | +0.00% / +2.08% / 2.04 | +0.00% / +2.08% / 2.04 | +0.00% / +1.69% / 2.46 | +0.00% / +1.69% / 2.46 | Pass alone |
| `combined_character` | −4.81% / **+10.21%** / 3.28 | −14.77% / +25.15% / 9.04 | −4.24% / +8.01% / 3.75 | −13.05% / +20.02% / 7.08 | **BREACH at `k=0.10`** (`beta/sea_facing_coast` +10.17%, `south/sea_facing_coast` +10.21%) |
| `continentality` | −9.43% / +8.23% / 1.55 | −29.00% / +23.48% / 4.95 | −8.53% / +7.22% / 2.27 | −27.33% / +20.28% / 6.49 | Pass |

- Phase `+125` ticks and 2 alternate `WindManager` noise seeds (`101`, `202`) on 3 `parity-beta` fixtures (`trade_winds`, `westerlies_stormtrack`, `strong_monsoon`; 9 runs) reproduced the same deltas and zero ceiling breaches on all F-only arms (`max |%| = 5.84%` at `k = 0.10`, `16.70%` at `k = 0.30`).

**Surviving vs cut scores & proposed frozen parameters for 10c/10d.**
- **Survive (3):**
  1. **`Belt`** — `10.52 pts` Balanced high-vs-low separation (`+5.74%` westerlies vs `−4.78%` doldrums), orthogonal (`|r| < 0.35`), visible on Wind belts overlay.
  2. **`Exposure`** — `+3.00%` incremental Balanced gain on `sea_facing_coast` (`+5.71% → +8.71%`) vs matched `leeward_coast` (`+5.79%`), orthogonal (`|r| < 0.35`), visible on wind arrow + coastline.
  3. **`Monsoon`** — `2.56 pts` mean (`2.85 pts` max) Balanced quadrum spread and `7.34 pts` (`8.41 pts` max) at 30% on `strong_monsoon` at `w = 0.35`; visible on Monsoon overlay. Propose `w_monsoon = 0.45` so Balanced quadrum spread clears `3.0 pts` (`~3.3 pts` Balanced / `~9.5 pts` at 30%). *Note per §Revision:* one-sided seasonal Monsoon shifts annual energy by `~+1.5%` at `w = 0.35` (`~+2.0%` at `w = 0.45`), which misses the 3% annual high-vs-low check while delivering clear seasonal quadrum contrast.
- **Cut (3):**
  1. **`Moisture contrast`** — land-only `>= 0.3` is `0.0%–0.8%` of land (`0.0%` on 100% globe); `moist_all` (`2.8%–4.6%`) is an ocean-edge `Aridity = 3.0` artifact correlated `r = +0.59 to +0.63` with `TempContrast`, and annual-only.
  2. **`Temperature contrast`** — lapse-rate removal worked cleanly (`>= 1500 m` mountains dropped to `0.000`), leaving only `0.7%–1.6%` of land with `>= 0.3`, summer–winter correlation `r = +0.944 to +0.965` (`0.26 pts` Balanced quadrum spread on `strong_contrast`), and `+2.04%` annual delta (below `3.0%`). Dropping both contrast terms removes multi-hop neighbourhood BFS entirely.
  3. **`Character shaping`** — left-tail clamping at `0.04` adds `+1.8% to +2.0%` mean energy in westerlies even at `F = 1`, breaching the `±10%` Balanced ceiling on `sea_facing_coast` (`+10.17%`, `+10.21%`). (Reliability trade-off noted: `trade_winds` low-output `22.1% → 17.1%`, `westerlies` `22.5% → 26.4%`; reconsider only if later redesigned to preserve mean energy within ceiling.)
- **Proposed frozen parameters:** Belt profile `(0°, −0.80), (15°, +0.15), (30°, −0.75), (47°, +1.00), (60°, +0.10), (75°, +0.35), (90°, −0.20)`; weights **`w_belt = 0.60, w_exposure = 0.40, w_monsoon = 0.45`** (clamped `clamp(Σ w_i S_i, −1, 1)`); radius **`R = 1`** (immediate upwind neighbour only); 10d seasonal visibility threshold **`>= 3.0 pts`** Balanced (`>= 8.0 pts` at 30%) peak-minus-trough quadrum spread relative to matched vanilla.

**Verification & raw logs.** Mac arm64, windowed 1280×820, RimWorld 1.7.5028 rev893, Harmony 3.0.5.0, Workshop Planetsmith 2.3.1, RimLogging 3733484696, Pickle 3791648678, Local Weather 1.0.0. Clean Release build (0 warnings, 0 errors), **4,038** pure checks passed (`0` failed). Selected Pickle runs: [wind-survey](.local/wind/pickle/pickle-1ueq19s_) (3/3), [wind-trial](.local/wind/pickle/pickle-z96bn35f) (1/1), [wind-direction](.local/wind/pickle/pickle-mho0s52p) (3/3), [smoke](.local/wind/pickle/pickle-6sr2m6cu) (1/1) — all exit 0, 0 failures, 0 skips, 0 flakes, 0 `ERROR` lines. Skipped unrelated UI, weather-odds, temperature, settings, DLC, and compatibility suites because `src/` runtime code is untouched. Coverage gaps: Core-only, Mac, no DBH/Odyssey/VFE/Windows in 10a; broader Planetsmith 2.3.1 Core regression remains due before 10c.

```sh
DOTNET_CLI_HOME=/tmp /opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release --no-restore
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore -p:UseSharedCompilation=false -p:PlanetsmithDir="$HOME/Library/Application Support/Steam/steamapps/workshop/content/294100/3773634615/1.7/Assemblies"
zsh .local/wind/run.sh core/wind-survey core/wind-trial core/wind-direction core/smoke
```

**Next.** Codex reviews 10a, and the owner reviews this summary and proposed 3-score model (`Belt`, `Exposure`, `Monsoon`) before 10c starts. Broader Planetsmith 2.3.1 Core regression remains due before 10c.

#### 10a review · 16 December 2026 · Codex

**Changes requested on `701b628`.** Earlier groups through 10b-3 remain clear under the recorded deferrals. Remote main `f31ced7` had no open PRs, check runs or status contexts. The two newer commits were local. This review changes the plan and changelog only. Keep the fixed Clear observations and the two character ceiling breaches. Hold 10c.

1. **Confirm the model.** [Weights](tests/Pickle.Steps/WindSurveyModel.cs) tested 0.65/0.35/0.35. No arm used 0.60/0.40/0.45. On the strong monsoon fixtures in [beta](.local/wind/10a/paired-local-weather-parity-beta.csv), [north](.local/wind/10a/paired-local-weather-wind-10a-north.csv) and [south](.local/wind/10a/paired-local-weather-wind-10a-south.csv), fixed Clear, phase and noise variant zero, Balanced three-score quadrum spreads were 2.421, 2.737 and 2.512 points. Both reported maxima (2.846 and 8.410) came from the north strong_contrast fixture. Subtracting belt plus exposure from the three-score annual deltas gives +1.509, +1.514 and +1.502 points. Neither Balanced criterion passed there. Keep Monsoon provisional. Run the proposed weights at both strengths on the same fixtures with matched two-score controls. Report per-site results, incremental seasonal effects and annual misses separately. Reserve fresh seeds for 10e.
2. **Correct the weather comparison.** [RecordLiveWeatherTrace and RunOne](tests/Pickle.Steps/WindSurveySteps.cs) manually select weather at 250-tick boundaries and replay the same def as current and previous. This skips WeatherDeciderTick duration changes and WeatherManager interpolation of wind factor and offset. Relabel these rows as synthetic. Capture actual weather transitions and replay matched states for live coverage.
3. **Make the evidence reproducible.** Record actual Perlin seed, absolute first tick, quadrum Wh and unrounded ceiling checks including zero controls. Variant 0 represents map-derived noise and 101/202 are before XOR. The CSV omits the absolute offset and writes quadrum deltas only. The paired scenario asserts zero-strength identity but a disconnected nonzero arm could still pass. Add a positive response check. SnapshotFixtures compares scores, upwind selection and factors. Include quantized inputs in landing and reload comparisons before claiming input identity.

**Checks.** Reran the pure command in the handoff above (4,038 passed), `git diff --check HEAD^ HEAD` and `python3 .local/wind/10a/analyze.py`. Independently grouped the three CSVs by fixture, mode, phase, noise variant and strength. Inspected the four linked Pickle summaries and stdout logs (8/8, no skips, flakes or ERROR lines). No new game launch for this review. The broader Planetsmith 2.3.1 Core regression and owner review remain due before 10c.

#### 10a follow-up · Proposed weights, authentic weather transitions, and reproducibility · 16 December 2026 · Antigravity

**Passed (test-only; [reviewed with corrections](#10a-follow-up-review--16-december-2026--codex), awaiting owner review before 10c).** Addressed all three findings from [Codex's 10a review](#10a-review--16-december-2026--codex) in [WindSurveyModel.cs](tests/Pickle.Steps/WindSurveyModel.cs), [WindSurveySteps.cs](tests/Pickle.Steps/WindSurveySteps.cs), and [Program.cs](tests/Climate.Tests/Program.cs). `src/` and `Mod/1.7/Assemblies/LocalWeather.dll` remain untouched.

1. **Confirmed proposed weights (`0.60 / 0.40 / 0.45`) against matched two-score (`0.60 / 0.40`) and belt-only (`0.60`) controls:**
   - **4-world Balanced departure (`|F − 1| > 3% / > 7%`, summer / equinox / winter):** `parity-beta` 100%: `37.8/0.5 · 36.2/0.2 · 37.8/0.2`; `parity-beta` 30%: `47.6/0.6 · 46.6/0.5 · 48.5/0.5`; `wind-10a-north` 30%: `37.5/0.5 · 37.9/0.3 · 41.1/0.3`; `wind-10a-south` 30%: `48.1/0.7 · 46.7/0.2 · 48.8/0.2`.
   - **Per-site `strong_monsoon` confirmation (Fixed Clear, `phase = 0`, `noiseVariant = 0`):**
     - `local-weather-parity-beta` (`38364`, `perlinSeed = 510069108`, `startAbsTick = 620000`): `k = 0.10`: `2score = +2.982% (qSpd 0.218)` → `3score = +4.809% (qSpd 2.946)`, `incAnn = +1.827%`, `incQSpd = +3.154`; `k = 0.30`: `2score = +8.749% (qSpd 0.599)` → `3score = +13.881% (qSpd 8.123)`, `incAnn = +5.132%`, `incQSpd = +8.722`.
     - `local-weather-wind-10a-north` (`12004`, `perlinSeed = 1159038803`, `startAbsTick = 615000`): `k = 0.10`: `2score = +1.845% (qSpd 0.203)` → `3score = +3.703% (qSpd 3.362)`, `incAnn = +1.857%`, `incQSpd = +3.319`; `k = 0.30`: `2score = +5.464% (qSpd 0.582)` → `3score = +10.768% (qSpd 9.520)`, `incAnn = +5.304%`, `incQSpd = +9.419`.
     - `local-weather-wind-10a-south` (`1262`, `perlinSeed = 1752996311`, `startAbsTick = 615000`): `k = 0.10`: `2score = +0.325% (qSpd 0.008)` → `3score = +2.194% (qSpd 3.196)`, `incAnn = +1.869%`, `incQSpd = +3.194`; `k = 0.30`: `2score = +0.973% (qSpd 0.024)` → `3score = +6.451% (qSpd 9.232)`, `incAnn = +5.479%`, `incQSpd = +9.228`.
     - **Assessment:** All three `strong_monsoon` sites clear `>= 8.0 pts` at 30% (`8.12–9.52 pts`); at Balanced (`k = 0.10`), `north` (`3.362 pts`) and `south` (`3.196 pts`) clear `>= 3.0 pts` while `parity-beta` falls short (`2.946 pts` on `perlinSeed = 510069108`). Incremental annual deltas (`+1.83% to +1.87%` at Balanced) remain below `3.0%` because one-sided Monsoon is seasonal (reported explicitly per §Revision).
   - **Per-site `sea_facing_coast` vs `leeward_coast` (Fixed Clear):** incremental Exposure gain (`proposed_belt_exposure − proposed_belt`) is `+3.454%` (`beta`), `+3.356%` (`north`), `+3.419%` (`south`) at Balanced (`+9.12% to +9.18%` at 30%), clearing `>= 3.0%` on every seed.
   - **All-site proposed summary (Fixed Clear, `n = 34`):** `proposed_belt` `−4.481% / +5.430%` (`k = 0.10`), `−13.684% / +15.833%` (`k = 0.30`); `proposed_belt_exposure` `−4.481% / +8.782%` (`k = 0.10`), `−13.684% / +24.477%` (`k = 0.30`); `proposed_3score` `−4.379% / +8.782%` (`k = 0.10`, `maxQSpd 3.543`), `−13.444% / +24.478%` (`k = 0.30`, `maxQSpd 10.472`). Zero unrounded ceiling breaches.
2. **Weather transitions and interpolation sampled at 250-tick intervals (`parity-beta`, 12 sites):**
   - Replaced synthetic 250-tick weather switching with RimWorld's actual `WeatherDecider.WeatherDeciderTick()` + `WorldComponentTick()` and replayed matched `(lastWeather, curWeather, curWeatherAge)` states so `WeatherManager.CurWindSpeedFactor` / `CurWindSpeedOffset` use RimWorld's 4,000-tick `TransitionLerpFactor` interpolation. Captured `8–30` real transitions and `128–480` interpolated steps per site (`strong_monsoon`: `26` transitions / `416` interpolated steps; `sea_facing_coast`: `30` / `480`).
   - Results (`n = 12`, `vanilla`: low `21.61%`, maxLull `9.4h`, cap `7.12%`): `proposed_belt` `−3.827% / +4.755%` (`k = 0.10`), `−11.764% / +13.679%` (`k = 0.30`); `proposed_belt_exposure` `−3.827% / +7.363%` (`k = 0.10`), `−11.764% / +20.389%` (`k = 0.30`); `proposed_3score` `−3.827% / +7.363%` (`k = 0.10`), `−11.764% / +20.389%` (`k = 0.30`). Because Rain (`1.5×` wind) hits the `1.5` turbine cap (`cap = 7.12%` vs `3.30%` Clear), `strong_monsoon` live-weather spread is attenuated to `2.048 pts` Balanced (`5.538 pts` at 30%) and `sea_facing_coast` Exposure increment is `+2.882%` Balanced (`+7.566%` at 30%). Zero ceiling breaches.
3. **Full reproducibility & direct input identity:**
   - CSVs now record actual reflected `perlinSeed` (verified against `HashCombineInt(map.GetHashCode(), 122049541) ^ worldSeed` or `altSeed ^ worldSeed`), `startAbsTick`, and six-decimal `annualWh` + `q0Wh..q3Wh`.
   - Added in-code unrounded ceiling assertions (`abs(E / E_ctrl − 1) <= k + 1e-12`), positive-control assertions (`vanilla.AnnualWh > 0`), and positive-response assertions (`proposed_3score` `AnnualWh != vanilla.AnnualWh` on non-neutral tiles).
   - Extended `SnapshotFixtures` to compare quantized `StormTrack.North`/`South` (720 floats), all 11 quantized per-tile inputs, and all immediate-neighbour quantized inputs across preview, landing, and reload; quantized `SummerPhaseForTick` through `Half` to eliminate 1-ULP `SeasonalShiftAmplitudeAt` reload drift on `strong_contrast (54185)`.

**Verification & raw logs.** Clean Release build (0 warnings, 0 errors), **4,043** pure checks passed (`0` failed). Scoped windowed Core Pickle runs (all exit 0, 0 errors, 0 skips, 0 flakes): [wind-survey](.local/wind/pickle/pickle-m214yeer) (3/3), [wind-trial](.local/wind/pickle/pickle-keudhty4) (1/1), [wind-direction](.local/wind/pickle/pickle-7_infrmw) (3/3), [smoke](.local/wind/pickle/pickle-9cmg0kz2) (1/1). Skipped unrelated suites because `src/` is untouched.

#### 10a follow-up review · 16 December 2026 · Codex

**Accepted for test-only measurement at `34811e0`.** The proposed weights were exercised, weather interpolation was restored, and the harness now checks the actual noise seed, positive response, unrounded ceilings and reload parity for the proposed inputs. Earlier groups through 10b-3 remain clear under recorded deferrals. Remote main `f31ced7` had no open PRs, checks or status contexts. Review changed only the plan and changelog.

**Correction to the handoff above.** Subtracting two peak-to-trough spreads can compare different quadrums. For each quadrum compute `100 × (three-score Wh − two-score Wh) / vanilla Wh` first, then take the range of those four differences. Updated incQSpd above from [beta](.local/wind/10a/paired-local-weather-parity-beta.csv), [north](.local/wind/10a/paired-local-weather-wind-10a-north.csv) and [south](.local/wind/10a/paired-local-weather-wind-10a-south.csv). Removed a second beta seed absent from these files. The ignored local confirm.py uses the older subtraction.

| Strong monsoon, default history | Monsoon alone, Balanced / 30% spread (points) | Whole model vs vanilla, Balanced / 30% spread (points) | Balanced annual increment (points) |
|---|---:|---:|---:|
| Beta Clear | 3.154 / 8.722 | 2.946 / 8.123 | 1.827 |
| North Clear | 3.319 / 9.419 | 3.362 / 9.520 | 1.857 |
| South Clear | 3.194 / 9.228 | 3.196 / 9.232 | 1.869 |
| Beta changing weather | 2.599 / 7.113 | 2.048 / 5.538 | 1.502 |

**Decision.** Keep Belt and Exposure for trial. Monsoon clears the isolated seasonal threshold in Clear but misses both thresholds in changing weather and the Balanced annual criterion everywhere in the table. Exposure also falls to 2.882 points in changing weather. Preserve the 10d criteria. [RecordLiveWeatherTrace](tests/Pickle.Steps/WindSurveySteps.cs) advances age by 250 and calls the decider once per sample. It exercises actual interpolation with approximate timing. Full tick-by-tick play remains unverified.

**Checks.** Reran `DOTNET_CLI_HOME=/tmp /opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release --no-restore -p:UseSharedCompilation=false` (4,043 passed) and `git diff --check HEAD^ HEAD`. Independently grouped the three CSVs by world, fixture, weather, phase, noise variant, Perlin seed and absolute start. All 55 groups had 29 rows each, quadrum Wh summed to annual Wh within 0.00001 Wh, and all proposed arms met both ceilings. Reviewed four linked Pickle summaries and stdout logs (8/8, zero skips, flakes or ERROR lines). No new game launch.

**Next.** Owner reviews whether to carry Monsoon provisionally into the trial. Run the broader Planetsmith 2.3.1 Core regression before 10c. No gameplay change approved here.

#### Owner decision on Monsoon · 16 December 2026

**Monsoon goes into 10c with Belt and Exposure, at the proposed weights 0.60 / 0.40 / 0.45 and radius 1.** In the owner's words, "Monsoon is a season, the 3% annual cap is too demanding for a seasonal feature." The 3% annual separation in 10d applies to Belt and Exposure only. Seasonal scores are judged by the seasonal quadrum spread instead, and every arm still has to stay within the paired annual ceiling of ±k. Monsoon cleared the 3.0-point Balanced spread in Clear weather on all three worlds, but fell to 2.599 points in changing weather on beta. 10d measures it again in changing weather and reports the result against that threshold. Moisture contrast, temperature contrast and character shaping stay cut.

Checked before 10c on 16 December 2026: `main` equals `origin/main` at `52c0a17`, no open PRs and no check runs. The broader Planetsmith 2.3.1 Core regression is still due before 10c.

#### Planetsmith 2.3.1 Core regression · passed · 16 December 2026 · Claude

Mac, windowed 1280×820, RimWorld 1.7.5028 rev893, Harmony, Workshop Planetsmith 2.3.1 (3773634615), RimLogging, Pickle, Local Weather at `90ff7c3`, Core profile `.local/wind/core`, Pickle seed 5122, Balanced. Clean runtime and steps builds against the 2.3.1 DLL with zero warnings. 4,043 pure checks passed.

| Scenario | Result |
|---|---|
| [smoke](.local/wind/pickle/pickle-ah5_dk6w) | 1/1 |
| [tile-climate](.local/wind/pickle/pickle-7kdir0r7) | 1/1 |
| [landing-and-weather](.local/wind/pickle/pickle-8i0anz6x) | 1/1 |
| [weather-odds](.local/wind/pickle/pickle-2gbzy8zq) | 1/1. Its one "Weather changes are off" warning is the scenario's own fault injection, which it expects. |
| [live-weather](.local/wind/pickle/pickle-wrhp3t33) | 2/2 |
| [wet-world-monsoon](.local/wind/pickle/pickle-2xu9gxfh) | 1/1 |
| daily-temperature | [Failed](.local/wind/pickle/pickle-wzswud4b) on a stale check, then [passed 1/1](.local/wind/pickle/pickle-325o09ik) |
| [season-notices](.local/wind/pickle/pickle-o4uyd9ib) | 3/4, with the expected DLC skip |
| [settings](.local/wind/pickle/pickle-ax1630q5) | 1/1 |
| [terrain-weather-line](.local/wind/pickle/pickle-drhsji52) | 1/1 |
| [weather-tab](.local/wind/pickle/pickle-9qw67td0) | 1/1 |
| [wind-direction](.local/wind/pickle/pickle-xax6j1w8) | 3/3 |

**Stale check.** Since `fa066c6` (15 December, accepted with the 12b follow-up) the Terrain line reads "Climate data unavailable" when climate inputs are missing, instead of disappearing. `daily-temperature` had not been run since and still expected the line to disappear. [The step](tests/Pickle.Steps/DailyTemperatureSteps.cs) now expects the unavailable line. Gameplay unchanged.

**Skipped and why.** Atmosphere Overhaul, incompatible-mods and neighbour-mods profiles: unchanged since they passed today. `release-matrix`, Odyssey, Anomaly and DBH: due at 10g. `settlement-timing` parity: 2.3.1 changes only height-limited biomes, and the harness needs its own linked mod. Wind survey and trial: run by 10a. **Gaps.** One seed, Mac only, no Windows.

#### 10c brief · live hook in isolation · 16 December 2026 · Claude

**Writer** Claude. **Reviewer** Codex. Starts only after the Planetsmith 2.3.1 Core regression passes.

**Files** `src/Climate/RegionalWind.cs` (new, pure), `src/Game/TileWindFactor.cs` (new), `src/Patches/WindSpeedPatch.cs` (new), `src/Bootstrap/LocalWeatherMod.cs` (one install line), `tests/Climate.Tests`, `tests/Pickle.Steps` (survey model now calls the runtime functions, new wind-hook steps), `Mod/Pickle/Features/wind-hook.feature` (new), this plan and `CHANGELOG.md`. Settings, presets, UI, keyed text and API v1 are out of scope.

1. **Dormant by default.** No gameplay change is approved until Gates B and C. Wind stays out of `WeatherTuning`, `ApplyPreset`, the `Preset` getter and `ExposeData`, because loading a named preset would otherwise switch it on for existing installations. The hook reads an unsaved internal strength, 0 unless a Pickle step sets it. API-only forces it to 0. Saved settings and migration belong to 10f-1.
2. **One pure function.** Move the three surviving scores, the belt profile, the quantizers and `CombineFactor` from [WindSurveyModel](tests/Pickle.Steps/WindSurveyModel.cs) into `src/Climate/RegionalWind.cs`, with weights 0.60 / 0.40 / 0.45 and radius 1. The survey keeps the cut scores as test-only code and calls the runtime functions, so 10a's numbers stay reproducible. Pure tests compare the runtime factor with `Proposed3Score` bit for bit.
3. **Inputs exactly as 10a.** The storm track is rounded through half precision once per track instance and used for both `BeltLatitude` and the upwind neighbour. Monsoon is the half-rounded saved strength times the saved tuning. The seasonal phase is read at the local day's midday for the supplied tick and rounded through half precision. `TileWindReader` keeps the raw track for the Terrain label.
4. **Hook.** Postfix `Verse.WindManager.BaseWindSpeedAt(int)` and validate the method and the `map` field at startup. On error disable once and warn. Return the game's value unchanged when strength is 0, the factor is 1, or the input is outside [0.04, 2]. Clamp the result to [0.04, 2]. Cache the tile scores per map and the phase by local day. A result depends only on the tile, settings and supplied tick, never on call order. Pocket maps, orbit, missing climate and invalid tiles are neutral. No random draws, saved state or planetary grid.
5. **Test postfixes.** The wind-trial and wind-survey scenarios add their own postfix to the same method. Their steps assert that runtime strength is 0 first, so the two cannot stack.
6. **Acceptance.** Off, API-only and neutral samples are bit-identical to the unpatched method. Factors 0.70 and 1.30 reach `WindSpeed` (pure tests only: see the handoff below). `Rand` state is unchanged by the hook. Factors repeat exactly after reload. Speeds use the reloaded base and the same clamp. Check out-of-order ticks and year wrap. Weather scaling, the Odyssey Windy minimum and local wind sources stay downstream. Core, Odyssey and DBH runs.

**Runtime dependency confirmed by Aspct · 17 December 2026.** [His reply](#aspct-on-the-storm-track--17-december-2026) confirms `StormTrack.BeltLatitude`, the `StormTrack(float[], float[])` constructor and the `North` and `South` arrays. [TileWindFactor](src/Game/TileWindFactor.cs) already rounds into new arrays with `Array.ConvertAll`, as he advises. `StormTrack.STRAIGHT` was not named in the question or the reply. Player wind stays off until Gates B and C.

#### 10c · Live wind hook · implementation passed · 16 December 2026 · Claude

**Built to the brief above. Dormant: no player sees any change.** [RegionalWind](src/Climate/RegionalWind.cs) holds the belt profile, exposure, monsoon pair, seasonal blend, factor and adjustment, with weights 0.60 / 0.40 / 0.45. [TileWindFactor](src/Game/TileWindFactor.cs) reads saved-precision inputs (half-rounded track, rounded once per track instance; half-rounded monsoon times the saved tuning; phase at the local day's midday, half-rounded), caches scores per map and the factor by local day and strength, and returns 1 for pocket maps, orbit, missing climate and calls off the main thread. Its strength is an unsaved static, 0 by default, and API-only forces 0. [WindSpeedPatch](src/Patches/WindSpeedPatch.cs) postfixes `WindManager.BaseWindSpeedAt(int)`, validates the method and `map` field at startup, returns at once while dormant, and disables itself once on error. [WindSurveyModel](tests/Pickle.Steps/WindSurveyModel.cs) now calls the shipped functions. The wind-trial, wind-survey and Atmosphere Overhaul test postfixes require runtime strength 0 first. No settings, preset, UI, keyed text, save or API change.

**Vanilla wind is not reload-stable.** RimWorld seeds each map's wind noise from `map.GetHashCode()`, and `Map` does not override it, so the seed is a per-session object hash. Across one save and reload the game's own base wind changed at 1,472–1,492 of 1,536 sampled ticks. **Amended criterion, accepted by the owner on 16 December 2026.** The delegation table originally asked for "100% replay agreement on reload", which vanilla itself cannot meet. The 10c check instead requires every regional factor to repeat bit for bit and each live speed to equal the game's new speed times the recorded factor. Paired comparisons in 10d and 10e must hold the map instance fixed, as 10a did, and cannot pair across a reload.

**Checks.** Clean runtime and steps builds against Planetsmith 2.3.1, zero warnings. 8,909 pure checks passed, including bit-for-bit parity of the shipped factor with 10a's `Proposed3Score` on 3,920 input combinations and the adjustment against `WindTrial.Adjust`. [Wind hook scenario](Mod/Pickle/Features/wind-hook.feature) and [steps](tests/Pickle.Steps/WindHookSteps.cs): dormant and API-only samples are bit-identical to the game's noise; scores match the 10a world-buffer path bit for bit; at k = 0.10 and 0.30 every live speed equals the survey's prediction, stays in [0.04, 2], repeats under reversed and strided call order and across the year boundary, and draws no random numbers; clear wind equals the adjusted base, rain scales it, the turbine (and pump with DBH) track it within 0.01, and with Odyssey the Windy minimum stays at or above 1.5; factors repeat after reload.

| Run | Result |
|---|---|
| [core/wind-hook](.local/wind/pickle/pickle-evs0yw2p), [rerun with all-tile check](.local/wind/pickle/pickle-uid92gxq) | 1/1 each. All 59,236 land tiles match the survey bit for bit (1,278 exposed, 24,747 with monsoon) and the season phase matches on 23 southern tiles. Tile 53393 (belt −0.063, monsoon 0.925): mean base 0.5560 → 0.5651 at 0.10, 0.5832 at 0.30 |
| [odyssey/wind-hook](.local/wind/pickle/pickle-2ksk9gpa) | 1/1. Tile 39151 (belt −0.720): 0.5537 → 0.5301 at 0.10, 0.4828 at 0.30 |
| [dbh/wind-hook](.local/wind/pickle/pickle-zdoj1lwk) | 1/1. At adjusted clear wind 0.7297 the turbine gave 1,678.3 W and the pump 1,459.4 |
| [core/wind-survey](.local/wind/pickle/pickle-f830mv6k) | 3/3, after its steps were changed to call the shipped functions |
| [core/wind-trial](.local/wind/pickle/pickle-vv8yq73o), [core/smoke](.local/wind/pickle/pickle-4b_tiy6w) | 1/1 each |

Two later attempts failed only on the coverage check's southern-tile threshold (fixed to any southern tile, with counts reported). The first core attempt failed only because the reload step expected identical speeds; that is how the reload finding above was found. All passing runs exited 0 with no errors.

**Skipped and why.** Atmosphere Overhaul audit (declared incompatible; only a guard line changed). Weather, temperature and UI suites (no shared code changed). Performance, multiple maps, world switching, orbit and pocket maps in game, existing saves and Windows: 10e and 10g. Neutral and missing-climate inputs are covered by pure tests and code paths only, not in game. No straight-track (older) world has run through the hook.

**Endpoints.** The lowest weighted sum is 0.60 × −0.80 = −0.48, so geography alone never goes below F = 1 − 0.48k (0.856 at 30%), matching 10a's −14.96% belt minimum. F = 1.30 needs a sea-facing coast near the storm track (0.60 + 0.40 = 1). Both 0.70 and 1.30 are checked through `RegionalWind.Adjust` in pure tests; in game the hook was checked at the factors the test tiles produce.

#### 10c review · 16 December 2026 · Codex

**Passed for the dormant trial.** Reviewed `2eb0dc1..360b9ae` including the Harmony target, cache, score migration, test postfixes and amended reload rule. Prior groups through 10b and the 2.3.1 Core regression are clear under recorded deferrals. No open PRs, check runs or status contexts on the reviewed main tip. The hook scales existing noise with a daily factor and adds no independent gusts, settings or save state.

**One low-priority test issue.** [WindHookSteps.Dormant](tests/Pickle.Steps/WindHookSteps.cs#L61) replaces Custom with Balanced and restores API-only before the steps that need active wind. Use a known gameplay preset for the active steps and restore the full settings snapshot at scenario exit before reusing this test with arbitrary profiles. The isolated gameplay profiles here are unaffected.

**Dependency.** Verified local Planetsmith tag 2.3.1, its guide §4.3 and the live Workshop build. The guide covers the cache track, prevailing wind and saved tuning. The hook also uses public `StormTrack.BeltLatitude`, the two-array constructor, `North`, `South` and `STRAIGHT`. Their stability is unconfirmed. Keep player wind off pending Aspct's reply and Gates B and C.

**Checks.** With `dotnet=/opt/homebrew/opt/dotnet@10/bin/dotnet`, `$dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore -t:Rebuild` rebuilt both projects with zero warnings or errors. `$dotnet run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release --no-restore` passed 8,909 checks. `git diff --check 2eb0dc1..360b9ae` passed.

**Windowed rerun.** Same versions and sites as above, seed `local-weather-parity-beta`, isolated copies of the three profile configs. `zsh .local/wind/review10c/run.sh core/wind-hook odyssey/wind-hook dbh/wind-hook core/wind-trial core/smoke core/wind-survey` passed 8/8 with no skips or flakes. [Core](.local/wind/review10c/pickle/pickle-7vwvs1rw), [Odyssey](.local/wind/review10c/pickle/pickle-pm25ahvm) and [DBH](.local/wind/review10c/pickle/pickle-p48u5nqn) each matched 59,236 land tiles. Vanilla changed at 1,478, 1,490 and 1,476 of 1,536 ticks respectively. All factors repeated exactly. [Smoke](.local/wind/review10c/pickle/pickle-yeyd_5dg) initialized once. [Survey](.local/wind/review10c/pickle/pickle-_ouyi5cr) reproduced all seven fixture and survey JSON files byte for byte.

**Supplemental Core check.** [Temporary Pickle steps](.local/wind/review10c/Probe.cs) set only the cached factor for the endpoint checks. [Live results](.local/wind/review10c/pickle/pickle-m32rr1ug) at clear base 0.5012307 gave 0.5012307, 0.3508615 and 0.6515999 for 1, 0.70 and 1.30. A synthetic 1.85 local source took precedence. Clearing climate validity restored vanilla and re-enabling it restored the adjustment. Original steps restored. The [first trial](.local/wind/review10c/pickle/pickle-ww88u76q) and [first probe](.local/wind/review10c/pickle/pickle-obsl985o) logged a Verse UI scale exception before Harmony loaded. Both the [trial repeat](.local/wind/review10c/pickle/pickle-4gazoo2j) and probe repeat passed without it. Logs also contain shutdown allocation warnings and one survey ruins placement warning.

**Next.** Freeze the 10d comparisons using the same map instance for each pair. The incompatible Atmosphere Overhaul and unrelated weather and UI suites were skipped. Older straight-track saves, orbit, pocket maps, multiple maps and performance remain for later gates. No release approval.

#### 10c test fix and RimWorld 1.7.5041 · 17 December 2026 · Claude

**Codex's test issue is fixed.** [WindHookSteps](tests/Pickle.Steps/WindHookSteps.cs) now snapshots every field `LocalWeatherSettings` declares in a `[BeforeScenario("@wind-hook")]` hook, then applies Balanced for the active steps. An `[AfterScenario("@wind-hook")]` hook puts every field back, and Pickle runs it even when a step fails. A new last step, "the settings from before the scenario are restored exactly", restores and asserts each field and that regional wind is dormant again. `Dormant` now requires Balanced at the start and reapplies Balanced afterwards, instead of mapping Custom to Balanced.

**Checks.** Steps build with zero warnings or errors. On RimWorld 1.7.5041 rev1065 and Planetsmith 2.3.1, `core/smoke` and `core/wind-hook` passed ([wind-hook](.local/wind/pickle/pickle-9jh97_0x)). A temporary copy of the Core profile set to Custom (`rainContrast` 1.3, `maximumFogBoost` 0.4, season notices off) also passed `wind-hook`, and its settings file was byte-identical afterwards. The copy was then deleted.

**RimWorld 1.7.5041 moved the local mods folder.** Steam updated RimWorld from 1.7.5028 rev893 to 1.7.5041 rev1065 on 17 December 2026. The game now reads local mods from `RimWorld.app/Mods`, the parent of its new `RimWorld.app/Data`, instead of `RimWorld/Mods` beside the app. Local links in the old folder are no longer loaded. Two runs that morning loaded the owner's hidden Workshop upload (3855699905, no `Pickle` folder, older DLL) and found no Local Weather scenarios; after the owner unsubscribed it, Local Weather did not load at all. Added a `PlanetsmithLocalWeather` link in `RimWorld.app/Mods` and pointed the four `.local/wind` runners there. The old link stays in place. The Workshop release staging step in [workshop.md](docs/rimworld-mod-workflow/references/workshop.md) must use the new folder. A Steam update or file check may remove links inside the app, so check the folder before each test session.

**Evidence affected.** All earlier game evidence, through Codex's 10c review, was recorded on 1.7.5028 and loaded the repo copy. Only `smoke` and `wind-hook` have run on 1.7.5041. Rerun the Core regression on 1.7.5041 before 10d's measurements; the Harmony target `WindManager.BaseWindSpeedAt` and its `map` field still resolve, since `wind-hook` passed.

#### RimWorld 1.7.5041 Core regression · passed · 17 December 2026 · Claude

RimWorld 1.7.5041 rev1065, Planetsmith 2.3.1, Core profile, windowed, seed 5122, Local Weather loaded from the repo link in `RimWorld.app/Mods`.

| Scenario | Result |
|---|---|
| smoke, tile-climate, landing-and-weather, weather-odds, wet-world-monsoon, daily-temperature, settings, terrain-weather-line, weather-tab, wind-trial | 1/1 each |
| live-weather | 2/2 |
| wind-direction, wind-survey | 3/3 each |
| season-notices | 3/4 with the expected skip, after the fix below |
| wind-hook (run earlier the same day) | 1/1 |

**season-notices failed 3 of 4 in the batch run, then passed alone.** The first failure was "Stack empty" from `Rand.PopState` while the second colony's map was generated, with `Random state stack is not empty` warnings from the main thread at the same moment; the other two failures followed in the same game. The owner reported that the game's "name your colony" prompt was holding scenarios until someone pressed Enter, on 1.7.5028 as well. The game opens it once a colony is 4.3 days old and its faction or a home is unnamed, and the long scenarios reach that age. Added [NamingPromptSteps](tests/Pickle.Steps/NamingPromptSteps.cs): a test-only Harmony prefix, installed before the first scenario, that makes `NamePlayerFactionAndSettlementUtility.CanNameAnythingNow` return false. Nothing ships to players. With it, `season-notices` passed 3/4 with the expected skip ([run](.local/wind/pickle/pickle-vfs_6tzm)), and the log shows no naming dialog. The owner had been asked not to press Enter during that run. The batch failure was not reproduced, so the link between the prompt and the `Rand` error is likely but unproven.

**Earlier evidence.** Earlier long scenarios may have depended on the owner dismissing the prompt in time. The results stand, since each passed, but they were not fully unattended.

**Skipped:** release-matrix, settlement-timing, anomaly-rain, the Odyssey, DBH, neighbour-mods, incompatible-mods and Atmosphere Overhaul profiles, and wind-atmosphere. These belong to the 10g gate or cover code that has not changed.

#### 10d · Gate B · 17 December 2026 · Codex

**Measured, usefulness missed.** Owner assigned the run to Codex. Claude reviews. Scope is WindSurveySteps, wind-energy.feature, test analysis, plan and changelog. Through 10c clear at `b1470fa`, including 1.7.5041 Core, accepted R5 and reload limits. No open PRs, checks or statuses. Release remains held.

**Frozen before measurement.** Keep 10c weights 0.60/0.40/0.45, saved track, radius one. Reuse all 10a fixtures on the three 30% worlds, default map noise, day 10 phase 0, Clear and changing weather on each. Compare on one map per site without reload. Integrate capped watts every 250 ticks for 60 days. Require exact neutral, nondecreasing sample speeds including plateaus, positive controls and each arm within its own annual ±10% or ±30% ceiling. Compare isolated Belt −0.80 to +1 and Exposure 0 to 1 against the same vanilla year at each site (≥3 points Balanced). Also check the sea-facing coast with its actual belt held fixed. On each strong monsoon fixture compare actual summer score to zero with local phase and actual Belt and Exposure fixed. Range of four same-quadrum increments divided by respective vanilla Wh must reach 3 points Balanced and 8 at 30% in both modes. Report annual increments without a minimum. No pooling or tuning. Check actual three-score replay against the live hook.

**Results.** All 68 histories passed sample ordering, exact neutral and live hook parity. All 1,088 non-control arm-years passed the unrounded ceiling check, including duplicate live verification. Annual changes spanned −4.505% to +9.006% at Balanced and −13.767% to +25.238% at 30%. The Pickle verdict covers measurement integrity. The separate [energy comparison](tests/ReleaseChecks/compare_wind_energy.py) returned 1 for usefulness misses.

| Difference in percentage points of matched vanilla | Clear | Changing | Changing misses |
|---|---:|---:|---:|
| Belt annual, Balanced | 9.347–9.998 | 7.847–9.460 | 0/34 |
| Exposure annual, Balanced | 3.457–3.696 | 2.893–3.501 | 8/34 |
| Exposure with actual belt on sea-facing coast, Balanced | 3.384–3.539 | 2.839–3.064 | 2/3 |
| Monsoon quadrum spread, Balanced | 3.134–3.329 | 2.541–2.664 | 3/3 |
| Monsoon quadrum spread, 30% | 8.755–9.501 | 7.106–7.765 | 3/3 |

**Raw years and annual Monsoon increment** in points, Balanced / 30%. Each CSV includes coordinates, absolute start, noise seed, annual and quadrum Wh, lulls and cap time. The [summary](.local/wind/10d/results.txt) lists individual misses.

| World | Coast tile and changing annual exposure | Monsoon tile | Clear annual | Changing annual |
|---|---|---|---|---|
| [beta](.local/wind/10d/paired-local-weather-parity-beta.csv) | 91525 +2.938 | 38364 | +1.919 / +5.487 | +1.573 / +4.405 |
| [north](.local/wind/10d/paired-local-weather-wind-10a-north.csv) | 99344 +2.839 | 12004 | +1.870 / +5.284 | +1.529 / +4.299 |
| [south](.local/wind/10d/paired-local-weather-wind-10a-south.csv) | 105506 +3.064 | 1262 | +1.936 / +5.707 | +1.610 / +4.720 |

**Checks.** Release build of steps and runtime clean, 8,909 pure checks passed. Windowed RimWorld 1.7.5041 rev1065, Harmony 3.0.5.0 → Core → Planetsmith 2.3.1 → RimLogging → Pickle → Local Weather 1.0.0 at b1470fa plus these test changes. Balanced profile, default Planetsmith settings, normal world sliders, 75×75 maps, seed 5122. [wind-energy](.local/wind/pickle/pickle-jjlniu35) 1/1, [wind-hook](.local/wind/pickle/pickle-s_jen0bk) 1/1, [wind-survey](.local/wind/pickle/pickle-3y4q1xig) 3/3, exits 0, no skips or flakes. Logs showed installed mod metadata warnings, a vanilla ruins scatter warning on small maps and shutdown allocation warnings. No Local Weather errors. Preserved [survey rerun](.local/wind/10d/survey-regression) separately from prior 10a evidence.

```sh
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release
/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release
zsh .local/wind/run.sh core/wind-energy core/wind-hook core/wind-survey
python3 tests/ReleaseChecks/compare_wind_energy.py .local/wind/10d
```

**Limits and next action.** The changing replay advances weather age and calls the decider once per 250 ticks. All three strong monsoon sites are northern. Noise depends on map identity. These are paired controls with wind off. Fresh seeds, absent/API-only profiles, equipment and performance belong to 10e. Unchanged UI, settlement, DLC and compatibility suites wait for 10g. Claude should review the comparisons before the owner decides Gate B. Recommend retaining Belt and withholding Exposure and Monsoon unless a revised trial clears the same thresholds. No runtime change or 10e start.

#### Review of 10d · passed, Gate B for the owner · 17 December 2026 · Claude

**Verdict.** The measurement is sound and the misses are real. Nothing found changes Codex's numbers or verdict.

**What I checked.**
- **Script.** I reran [compare_wind_energy.py](tests/ReleaseChecks/compare_wind_energy.py) on the preserved CSVs. It exits 1 and its output matches [results.txt](.local/wind/10d/results.txt) byte for byte.
- **Arithmetic.** I recomputed every summary independently from the delta columns the game wrote (`annualDeltaPct`, `qNDeltaPct`), not from Wh. All ranges and miss counts agree.
- **Build and pure checks.** The steps project built clean in Release and 8,909 pure checks passed.
- **Pickle runs.** I did not rerun them. The step code is unchanged since Codex's run and the review needed only its CSVs.
- **Step code.**
  - Monotonic checks cover Belt both ways, isolated Exposure, actual Exposure over actual Belt, and Monsoon over the pair.
  - Live-hook parity sets the real strength and restores it in `finally`.
  - The new `if (regional) continue;` sits inside the per-fixture `try`, so map teardown still runs and the CSV write after the loop is unaffected.
  - The "pair" arm zeroes both Monsoon scores. It still matches the brief's "summer to zero", because `MonsoonPair` always returns a winter score of 0.
- **Clamp.** At the three strong monsoon tiles Σ wS peaks at 0.635–0.756, so `clamp(…, −1, 1)` never trims Monsoon there. At the sea-facing coasts Belt ≈ 1 and Exposure = 1 already reach 1.0, so the clamp hides their small Monsoon scores but not Exposure.
- **Brief.**
  - The run follows the 10d rule as revised after Gate A, and the [owner's Monsoon decision](#owner-decision-on-monsoon--16-december-2026).
  - It uses the frozen 10a parameters (0.60/0.40/0.45, radius 1, 3 points at Balanced and 8 at 30%) and pairs on one map instance without reload.
  - It deviates from the brief only on who ran it: Codex instead of Antigravity, which the owner assigned.
  - Codex judged Exposure at all 34 sites, which is stricter than the roadmap's "representative" fixtures. The representative sea-facing coast with its actual Belt also misses on 2 of 3 worlds, so the result is the same.

**The misses are structural, not noise.**
- **Different noise, same result.** 10d drew a different noise seed from 10a: beta's monsoon site was −1171205721 in 10a and 1097350530 in 10d. Beta's changing-weather Monsoon spread still came out at 2.596 against 2.599 in 10a.
- **Changing weather brings more cap time.** Vanilla time at the turbine cap roughly doubles in changing weather, from a mean of 3.35% to 7.05% of samples. The seven sites with the most cap time all miss on Exposure, and the eighth miss ranks ninth.
- **Why the effect shrinks.** Windier weather raises the vanilla denominator and pushes extra speed past the cap, so the same 4% speed change yields less than 3% energy.
- **Margins.**
  - Exposure falls short by at most 0.107 points.
  - Monsoon falls short by 0.34–0.46 points at Balanced and 0.24–0.89 at 30%.
  - Belt clears with 4.8–7.0 points to spare.

**What Gate B decides.** Withholding Exposure and Monsoon is a runtime change. The dormant 10c hook combines all three scores, so their weights or scores would have to go to zero, and the 10c parity and reload checks would need rerunning before 10e. Belt alone is a fixed multiplier per tile on vanilla's moving wind, with no seasonal or weather-linked change from Local Weather. The owner [asked for noticeable dynamic wind](#10b-2--atmosphere-overhaul-audit--16-december-2026--claude) and put Monsoon in personally. The options are:

1. **Belt only.** This is Codex's recommendation and follows the frozen thresholds. It ships a static regional difference.
2. **Keep all three under a recorded deferral.** Exposure and Monsoon pass in Clear on every site and miss in changing weather by the margins above. This relaxes a frozen criterion, so the owner would have to record it.
3. **Revise and re-measure.** Any revised trial has to clear the same thresholds. Two constraints apply:
   - Raising the Exposure weight would be clamped at windward westerly coasts, where Belt plus Exposure already reach 1.0.
   - Raising Balanced above 10% would reopen a Gate A decision.

**Open items.** Codex's 10d commit `7149a3e` and this review are on `main` and not pushed. The release stays on hold. 10e has not started. Stopped at Gate B: no runtime change was made.

#### 10d-2 · Revised Monsoon trial · brief · 17 December 2026 · Claude

**On hold · 17 December 2026.** The owner proposed a much stronger target: at Balanced, turbines in a strong monsoon region should run at full output about half the time during the monsoon season. Turbines reach full output at wind 1.5. At the three 10d monsoon sites the vanilla mean wind is 0.55–0.65, and turbines run at full output 3–9% of the year. Even the 30% setting reaches only 10–12%. Half the season at full output needs roughly two to three times vanilla wind in that season. That is far outside Balanced's ±10% Gate A limit and the 30% maximum, and annual energy at those sites would rise by an estimated 25–35%. Weight 0.60 cannot reach that target, so this brief waits for the owner to set the monsoon target and decide whether Monsoon gets its own limit outside the 10% flavour. *Correction:* Claude wrote this note without seeing that Codex had already run the brief at `6445282`. See [the results](#10d-2--monsoon-measurements--17-december-2026--codex) and the [owner decisions that follow](#owner-decisions-after-10d-2--17-december-2026).

**Why.** The owner asked for this brief after the 10d review. Monsoon is the only dynamic, seasonal wind effect. It missed the seasonal bar in changing weather by 0.34–0.46 points at Balanced and 0.24–0.89 at 30%, because windier weather puts turbines at their ceiling more often. Monsoon tiles still have headroom under the 1.0 limit, so a larger weight can widen the seasonal swing. The windward westerly coasts have no such headroom, which is why this trial does not cover Exposure.

**Scope.**
- **In scope:** the Monsoon weight only.
- **Unchanged:** Belt (0.60), Exposure (0.40), the belt profile, radius 1, `MonsoonPair`, the Balanced strength of 10%, the 30% maximum and every threshold.
- **Still for the owner at Gate B:** whether Belt ships, and whether Exposure is kept with a recorded deferral or dropped. This trial keeps Exposure at 0.40. That is the cautious case, because Exposure uses up the headroom under the 1.0 limit that Monsoon needs.
- **Not started by this brief:** 10e, and any change to UI, settlements or compatibility.

**Frozen before measurement.**
- **One candidate weight, 0.60.** This replaces 0.45 and makes Monsoon as strong as Belt. Over 0.45 the seasonal increment scales by 1.333 before turbine-ceiling losses. Scaled linearly, the weakest 10d site would reach 3.39 points in changing weather at Balanced and 9.47 at 30%. That leaves room for the losses, which grow with the larger factor.
- **Headroom.** At midsummer, the combined score at the six 10d monsoon and contrast fixtures stays at or below 0.898 at 0.60, so the limit does not cut it there. It could cut it on an exposed monsoon coast in the trade-wind belt, where 0.6 × 0.15 + 0.4 + 0.6 × 1 = 1.09.
- **One round, no further tuning.** If any confirmation site misses, Monsoon is withheld at Gate B. There is no second weight.
- **These are the 10d bars, unchanged.** In both Clear and changing weather, the range of the four same-quadrum increments (full − pair), each divided by that quadrum's matched vanilla Wh, must be at least 3 points at Balanced and at least 8 at 30%. Every arm stays within its annual ±k ceiling. The ceiling holds by construction, since min(v·f, cap) ≤ f·min(v, cap), but check it anyway. Also require neutral inputs to give exact vanilla, nondecreasing samples for Monsoon over the pair, and live-hook parity.

**Sites.** The 10d set was chosen by hand and all three of its strong monsoon sites are northern. It is now the tuning set.
- **Tuning set.** Rerun the three 10d monsoon sites (38364, 12004, 1262) and report them separately. They must also pass, but they don't count as confirmation.
- **Confirmation set.**
  - **Worlds.** Generate two new worlds at 30% coverage under fixed seed names, with Pickle seed 5122 and default Planetsmith settings.
  - **Order of seeds.** Record a list of four seed names in order before generating any of them, and use them in that order.
  - **Sites per world.** On each world take:
    - the strongest northern tile with `MonsoonSummer` ≥ 0.45;
    - the strongest southern tile with `MonsoonSummer` ≥ 0.45;
    - the tile with `MonsoonSummer` ≥ 0.45, Exposure 1 and the highest midsummer combined score. This is the case where the 1.0 limit applies, if such a tile exists.
  - **Southern coverage.** If the two worlds give fewer than two southern sites, use the next seed from the list until they do.
  - **No swaps.** Record every chosen site before any energy run.
- **Measurement.** Same as 10d. Use one map per site without reload, default map noise, day 10 phase 0, and capped watts integrated every 250 ticks for 60 days, in Clear and changing weather. Also report the annual Monsoon increment (no minimum), the peak summer factor and the time at the turbine cap.

**How to measure without a runtime change.**
- **Add an overload.** Give `RegionalWind.Factor` an internal overload that takes the Monsoon weight. The existing signature calls it with `MonsoonWeight`, so the runtime is unchanged. Pure checks must still pass, and they must show that the overload with 0.45 matches the existing method bit for bit on every land tile of the three 10d worlds.
- **What the trial arms use.** The overload with 0.60. The shipped constant stays at 0.45 during the trial, so the live-hook parity check runs at 0.45 as in 10d.
- **If it passes and the owner accepts at Gate B:**
  - Change `MonsoonWeight` to 0.60.
  - Update the pure check at [Program.cs#L132](tests/Climate.Tests/Program.cs#L132).
  - Rerun live-hook parity at 0.60 and the 10c score and reload checks.

**Limit report.** For every land tile on the three 10d worlds and the new worlds, count the tiles where the combined summer score exceeds 1 at 0.45 and at 0.60, and how much Monsoon the limit removes there. The 10c every-tile scoring already reads these inputs.

**Pickle runs.**
- **Run:** an extended `core/wind-energy` for the trial, plus `core/wind-hook` and `core/wind-survey` as regressions.
- **Windowed:** run in windowed mode on RimWorld 1.7.5041 with the Core load order from 10d.
- **Skipped:** release-matrix, settlement, UI, DLC, neighbour-mod and Atmosphere Overhaul profiles. They belong to 10g, or cover code the trial doesn't change.

**Roles.** Codex runs the trial with the 10d harness, unless the owner assigns someone else. Claude reviews. The owner decides Gate B, covering Belt, Exposure and Monsoon together.

**Hand back.**
- **Data:** the frozen site list with coordinates and seeds, the CSVs under `.local/wind/10d-2/`, and the comparison script's output.
- **Results:** a pass or miss for each site, mode and strength, and the limit report.
- **Records:** the plan and changelog entries.

#### 10d-2 · Monsoon measurements · 17 December 2026 · Codex

**Measured at ff74d8e plus trial changes. Monsoon withheld.** Earlier work clear through Claude’s 10d review, with Gate B open. Remote b1470fa had no open PRs, checks or status contexts. Scope is RegionalWind.Factor, pure checks, wind-energy, survey steps, comparison script and records.

**Frozen before world generation.** Use `local-weather-10d-monsoon-01`, `local-weather-10d-monsoon-02`, `local-weather-10d-monsoon-03`, `local-weather-10d-monsoon-04` in order. Take the first two, then only as many more as needed for two southern selections. Use the 10a settleable land filter and lower tile ID for ties. Rank hemispheres independently by summer Monsoon, exposed sites by unclamped candidate summer score. A tile winning two roles gets one map with both roles recorded. No replacements. Use the brief’s three fixed tuning tiles and thresholds.

**Result.** All 12 tuning comparisons passed. Confirmation passed 30/36 comparisons, with 7/9 sites clearing all four tests. Both misses were on world 01. All four seeds were exhausted with only one qualifying southern site. No extra seeds, swaps or second weight. The [frozen manifest](.local/wind/10d-2/sites.json) includes coordinates, scores and summer limits. The [comparison output](.local/wind/10d-2/results.txt) gives every verdict, annual increment, peak summer factor and candidate cap time. CSV links below include noise seeds and absolute starts.

Each cell shows quadrum spread in percentage points at Balanced / 30%. Thresholds are 3 / 8. Bold values missed.

| Seed and CSV | Role | Tile | Clear | Changing |
|---|---|---:|---:|---:|
| [beta](.local/wind/10d-2/paired-local-weather-parity-beta.csv) | tuning | 38364 | 4.105 / 11.327 | 3.299 / 9.186 |
| [north](.local/wind/10d-2/paired-local-weather-wind-10a-north.csv) | tuning | 12004 | 4.236 / 11.862 | 3.321 / 9.665 |
| [south](.local/wind/10d-2/paired-local-weather-wind-10a-south.csv) | tuning | 1262 | 4.464 / 12.907 | 3.705 / 10.430 |
| [01](.local/wind/10d-2/paired-local-weather-10d-monsoon-01.csv) | north | 12857 | 4.482 / 12.694 | 3.866 / 10.601 |
| 01 | south | 2795 | **2.338 / 6.393** | **2.058 / 5.619** |
| 01 | exposed | 119334 | 3.720 / 10.182 | **2.886 / 7.781** |
| [02](.local/wind/10d-2/paired-local-weather-10d-monsoon-02.csv) | north | 112474 | 4.527 / 13.234 | 3.742 / 10.849 |
| 02 | exposed | 111998 | 4.311 / 11.481 | 3.333 / 9.023 |
| [03](.local/wind/10d-2/paired-local-weather-10d-monsoon-03.csv) | north | 12823 | 3.967 / 11.176 | 3.116 / 8.375 |
| 03 | exposed | 80454 | 4.110 / 11.665 | 3.390 / 9.612 |
| [04](.local/wind/10d-2/paired-local-weather-10d-monsoon-04.csv) | north | 12825 | 4.415 / 13.155 | 3.665 / 10.916 |
| 04 | exposed | 87650 | 3.648 / 9.967 | 3.118 / 8.273 |

**Summer limit.** Across 376,054 land tiles, 0.45 clipped 127 tiles and removed 1.0691 weighted score units in total (maximum 0.02722 on one tile). At 0.60 it clipped 213 and removed 3.3203 (maximum 0.05291). Neither failing site clipped. Their summer Monsoon scores were 0.4868 and 0.7852, versus 0.9443 on all tuning sites. The clipped exposed sites on 02 and 03 passed. The explicit 0.45 overload matched the runtime bit for bit on every land tile at phases −1, 0 and +1 at both strengths.

**Verification.** Same windowed 1.7.5041 Core profile, load order, default settings, 30% coverage, 75×75 maps, day 10, phase zero and Pickle seed 5122 as 10d. One map and default noise per site, 14,400 intervals per year. Weather age and decider still advanced in 250-tick steps. Exact neutral, ordering, annual ceilings and live parity at 0.45 passed. The 0.60 candidate used only the test transform. Release build clean, 12,830 pure checks passed. [wind-energy trial](.local/wind/pickle/pickle-uezgf74l) 1/1, [wind-hook](.local/wind/pickle/pickle-rm5_uzdq) 1/1, [wind-survey](.local/wind/pickle/pickle-_c75fn8b) 3/3. All exits 0, no skips or flakes, one initialization each. Installed mod metadata, shutdown allocations and a survey ruins placement warning only. [Regression data](.local/wind/10d-2/survey-regression) kept separately. Skipped release, settlement, UI, DLC, neighbour and Atmosphere Overhaul suites per brief.

```sh
/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore
zsh .local/wind/run.sh core/@wind-monsoon core/wind-hook core/wind-survey
python3 tests/ReleaseChecks/compare_monsoon.py .local/wind/10d-2
python3 tests/ReleaseChecks/compare_wind_energy.py .local/wind/10d
```

Both comparisons returned 1 as expected. Independent subtraction of quadrum delta columns confirmed all six misses. Original 10d output still matches byte for byte. Claude reviews next. Gate B stays with the owner. The dormant hook retains 0.45 and no 10e work has begun.

#### Owner decisions after 10d-2 · 17 December 2026

Recorded by Claude from the owner's chat. The owner decided these before learning the 0.60 results.

1. **Balanced stays close to vanilla.** It keeps the Gate A limit of ±10%, described as "vanilla with a small bonus for running the mod". The slider up to 30% stays for players who want more. This replaces the owner's earlier idea of turbines at full output for half the monsoon season, which would need two to three times vanilla wind.
2. **Players must see the difference at site selection.** Within ±10% the effect barely changes calm spells or moment-to-moment wind. In 10d, time at low output moved by about half a point at Balanced and the longest calm stayed near 8.6 hours. The effect shows only in seasonal and yearly totals, so site selection and the Weather tab (10f) must state it in turbine terms.
3. **Bigger, more visible effects belong to Task 11 (storms)**, for players who want a new experience or a challenge. That includes how often calm spells happen.

**Monsoon is withheld from wind · owner decision, [superseded the same day at Gate B](#gate-b--decided--17-december-2026--owner): Monsoon kept at 0.60.** The owner reversed the 10c decision to include it: a monsoon is mainly a rain season, so wind does not need a monsoon boost. This also agrees with the frozen 10d-2 rule, under which the 0.60 trial's two misses withheld Monsoon. There will be no 1.0 trial. Removing Monsoon from the runtime factor is a runtime change. It waits until Gate B has settled Exposure, then the 10c parity and reload checks are rerun. Monsoon rain stays with the existing rain features.

- **Reviewed by Claude, 17 December 2026.** `compare_monsoon.py` reproduces [results.txt](.local/wind/10d-2/results.txt) byte for byte and exits 1 with six misses. The 10d output still matches after Codex's refactor of `compare_wind_energy.py`. The runtime change only adds a `Factor` overload taking the Monsoon weight. The existing signature passes 0.45, and pure checks confirm it is bit for bit identical. With Monsoon withdrawn, the overload and the 0.60 check become unused. Remove them along with Monsoon in the runtime change after Gate B.

#### Gate B · decided · 17 December 2026 · owner

- **Belt: kept.** It passed in every mode with 4.8–7.0 points to spare.
- **Exposure: kept**, with the shortfall recorded as an accepted deferral:
  - In changing weather it fell below the 3-point bar at 8 of 34 sites, by at most 0.107 points.
  - The representative windward coast fell short on 2 of 3 worlds.
  - In watts, a turbine on a windward westerly coast gains about 40 W from Exposure, against about 42 W for the bar, out of about 1,400 W vanilla.
  - The cause is turbine-ceiling saturation in windy weather, not a weak effect.
- **Monsoon: kept at weight 0.60**, as an owner override, recorded the same day:
  - **Earlier the same day** the owner had withheld Monsoon, as a monsoon is mainly a rain season.
  - **The decision:** the owner then chose to keep the more distinct 0.60 effect as game licence.
  - **Misses accepted as a deferral:** the 10d-2 trial missed at 2 of 9 confirmation sites. These were 2795, with a summer Monsoon score of 0.4868, and 119334 in changing weather.
  - **Rule overridden:** the brief's rule that any miss withholds Monsoon is set aside.
  - **No more trials or tuning.**
- **Strength:** Balanced stays at ±10% and the slider at 30%.

**Next, before 10e.**
- **Set `MonsoonWeight` to 0.60.** Remove the 10d-2 weight overload, or keep it only if a test still needs it. Update the pure checks at [Program.cs](tests/Climate.Tests/Program.cs), including the monsoon summer check that expects 0.45.
- **Rerun** the pure checks, then `core/wind-hook` (live-hook parity at 0.60) and the 10c score and reload checks.
- **Confirm Belt and Exposure are unchanged:** the factor must stay bit for bit identical on every land tile where Monsoon is 0.

The hook stays dormant until Gate C.

#### Monsoon weight 0.60 applied · passed · 17 December 2026 · Claude

**Change.**
- **Runtime:** `RegionalWind.MonsoonWeight` is now 0.60. The 10d-2 overload stays, because the trial step uses it.
- **Test model:** `WindWeights.GateB` (0.60/0.40/0.60) is the shipped model for the pure parity grid and the live hook test. `Proposed3Score` stays at 0.45, so the 10a survey arms still reproduce.
- **Pure checks:** the parity grid now also checks two things on every grid case. The 0.45 overload must still equal `Proposed3Score`. Wherever Monsoon is 0, the shipped factor must equal the 0.45 factor bit for bit, which shows Belt and Exposure are unchanged. The monsoon summer check expects 1 + 0.1 × 0.60.
- **10d-2 trial step:** it now asserts that the runtime equals the trialled weight instead of 0.45. The 10d energy step already measures at the runtime weight and checks live parity against it.

**Checks.**
- **Build:** the runtime and steps built clean in Release.
- **Pure checks:** 13,810 passed, 0 failed.
- **Game runs:** windowed RimWorld 1.7.5041 with the Core profile and load order from 10d, seed 5122.
  - [wind-hook](.local/wind/pickle/pickle-skk2poip) 1/1 passed. All 59,236 land tiles matched the survey. The colony tile 53393 has a summer Monsoon score of 0.9248. Live wind matched the Gate B model at 0.10 and 0.30, and mean wind rose from 0.5776 to 0.5909 and 0.6172. Factors repeated after reload, and settings were restored.
  - [wind-survey](.local/wind/pickle/pickle-fl7db78y) 3/3 passed. The seven fixture and survey JSON files matched the earlier 10a files byte for byte.
  - [smoke](.local/wind/pickle/pickle-5r5te20l) 1/1 passed.
  - All runs exited 0 with one initialization each. No Local Weather errors appeared.
- **Survey CSVs:** the three paired 10a CSVs differed only in rows on the map's default noise, whose seed comes from the map's identity in each session. All alternate-seed rows matched. This run's CSVs are kept in [survey-regression](.local/wind/gateb/survey-regression), and the original 10a evidence was restored.

**Skipped.**
- `wind-energy` and `@wind-monsoon` would overwrite the 10d and 10d-2 evidence, and `wind-hook` covers live parity.
- The Odyssey and DBH `wind-hook` runs and the other suites belong to 10g. This change does not touch their code paths.

**Next.** 10e. The hook stays dormant until Gate C.

#### 10e performance · 17 December 2026 · Codex

Measured, awaiting Claude review. Direct postfix check passed. Through 10d clear at 36beff9, including Gate B's accepted Exposure and Monsoon misses. No open PRs or checks on remote main b1470fa. The 11 subsequent commits were local.

- Ran `/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release` (clean) and `zsh .local/wind/run.sh core/wind-cost core/wind-hook`. Windowed 1.7.5041, 10d Core order, Pickle 5122, local-weather-parity-beta 30% Normal, tile 53393, first absolute tick 17505. [Cost](.local/wind/pickle/pickle-htoi9z6j) and [live parity and reload](.local/wind/pickle/pickle-rr607xdx) each passed 1/1, exit 0, one initialization, no errors or flakes.
- Eight alternating rounds in one process, 60,000 warmup then 600,000 consecutive calls per strength per round, diagnostics off. Median batch means in ns/call (range) were off 2.13 (1.88–2.14), 10% 42.67 (41.05–46.65), 30% 42.83 (41.20–44.73). Zero main-thread managed bytes in all 24 measured batches. Includes delegate and loop, excludes Harmony dispatch and game wind noise. No runtime edits. Skipped survey and energy to preserve prior evidence, unrelated and DLC suites wait for 10g.

**Whole-tick method.** [ConsumerSmoke steps](tests/ConsumerSmoke/ReleaseBenchmarkSteps.cs), [feature](tests/ConsumerSmoke/Mod/Pickle/Features/wind-ticks.feature) and [analysis](tests/ReleaseChecks/compare_wind_ticks.py). No runtime changes. Windowed 1280×820 RimWorld 1.7.5041 rev1065, Harmony 3.0.5.0, Core, Planetsmith 2.3.1, RimLogging, Pickle, optionally Local Weather 1.0.0, ConsumerSmoke in that order. Pickle and Verse RNG 5122. Generated [saves](.local/wind/10e/fixture/Saves) without Local Weather on local-weather-parity-beta, 30%, Normal, 75×75, tiles 27273 then 44729 and 703. Each profile received identical copies. Only the first settlement has colonists.

Four rounds alternate absent/present launch order. Reload for each block. Rotate API-only (30% requested, zero active), Balanced wind off, Balanced 10%, Balanced 30% across rounds and reverse the second pass. Diagnostics off. Each block warms 9,000 ticks then times 9,000 individual DoSingleTick calls. Average the two block medians per state per round, then take the median of four paired changes. Apply the same aggregation to nearest-rank p95, p99 and main-thread managed bytes per tick. If the largest same-state repeat gap in either arm exceeds 1% of the baseline median, the comparison cannot resolve 1%.

**Warmup check.** The [original series](.local/wind/10e/pickle) measured 76.04 and 38.69 µs for the first absent one-map launch. The first two slots dominated even with 9,000 warmup ticks. Retained all 40 one-map blocks, with repeat gaps up to 65.75 µs. The [supplementary one-map series](.local/wind/10e/warmed/pickle) adds two unscored 18,000-tick blocks on independent reloads per process. Same orders, sample sizes and repeat rule. Three-map blocks already followed two or more complete blocks in each process.

**Commands.** Run from the root. The local wrappers use the windowed Core profiles above, the save creator, then `@wind-ticks-absent` and `@wind-ticks-present` for both counts or `@wind-warmed-absent` and `@wind-warmed-present` for one map. Set `LW_PERF_ROUND` to the numeric prefix for each launch. Use fresh output directories for reruns.

```sh
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/ConsumerSmoke/LocalWeather.ConsumerSmoke.csproj -c Release --no-restore
zsh .local/wind/10e/run.sh fixture
zsh .local/wind/10e/run.sh 1-absent 1-present 2-present 2-absent 3-absent 3-present 4-present 4-absent
zsh .local/wind/10e/warm.sh 1-absent 1-present 2-present 2-absent 3-absent 3-present 4-present 4-absent
python3 tests/ReleaseChecks/compare_wind_ticks.py .local/wind/10e
python3 tests/ReleaseChecks/compare_wind_ticks.py .local/wind/10e/warmed 1
```

**Results · 17 December 2026.** Both Release builds clean. 33/33 scenarios in 17 windowed launches exited 0 with no skips, flakes or errors. The fixture passed once, then 16 scenarios in each series. Identical save copies verified. Each present launch initialized once. Unity persistent allocation warnings at shutdown occurred equally in absent and present logs within each series. Temporary mod links removed.

| Maps | State | Median µs | p95 µs | p99 µs | B/tick | Max repeat gap µs | Paired vs absent | Paired vs wind off |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| 1 warmed | Absent | 13.135 | 40.198 | 61.989 | 468 | 0.917 | — | — |
| 1 warmed | API-only | 13.365 | 40.489 | 57.948 | 493 | 0.417 | +0.72% | — |
| 1 warmed | Off | 13.531 | 40.938 | 60.052 | 445 | 0.667 | +2.19% | — |
| 1 warmed | 10% | 13.708 | 40.739 | 59.479 | 445 | 0.667 | +4.36% | +2.73% |
| 1 warmed | 30% | 13.521 | 39.614 | 56.062 | 474 | 0.542 | +2.77% | +0.22% |
| 3 | Absent | 20.364 | 54.364 | 74.917 | 959 | 0.874 | — | — |
| 3 | API-only | 20.291 | 52.042 | 67.781 | 973 | 0.334 | −0.15% | — |
| 3 | Off | 20.500 | 52.458 | 67.812 | 930 | 0.416 | +0.87% | — |
| 3 | 10% | 20.770 | 52.604 | 69.010 | 963 | 0.792 | +1.58% | +1.37% |
| 3 | 30% | 20.698 | 53.896 | 70.219 | 957 | 2.625 | +1.77% | +1.38% |

**1% inconclusive for both counts.** Paired percentages use per-round baselines. At 10% versus off, one map gave −2.58, +1.87, +3.59, +4.08%, with a median +0.364 µs against 0.667 µs repeat variation and a 0.135 µs target. Three maps gave +1.22, +2.24, +1.52, −1.91%, median +0.282 µs against 0.792 µs repeat variation and a 0.205 µs target. One-map Balanced was slower than absent in all four rounds, even with wind off. The comparison includes other gameplay features. No attribution or runtime change justified. Whole-tick bytes include the simulation. Only the direct postfix test establishes zero measured hook allocation.

**Limits and handoff.** Pickle started at ticks 35–37 and 39–40 respectively. Reload changes vanilla noise. Despite resetting RNG, 36/40 and 40/40 distinct map snapshots appeared at measurement start. These are timing comparisons only. Skipped generation and weather selection timing, equipment, DLC and unrelated gameplay suites for this scoped test. Antigravity owns balance and equipment. Claude reviews performance. Gate C stays open, wind dormant.

#### 10e balance and equipment · 17 December 2026 · Antigravity

**Passed, awaiting Claude review for Gate C. No runtime (`src/`) edits; wind stays dormant.** Prerequisite check clear at `6ee4d3e` (13 commits ahead of `origin/main`, clean working tree aside from the owner's two untracked files): Tasks 01–09, 12a–12c.1, 10a–10d-2, Gate A, Gate B (Monsoon weight 0.60 at `36beff9`, Exposure and Monsoon misses recorded as accepted deferrals), and Codex's 10e performance (`97f9928`, `6ee4d3e`, awaiting Claude review) are all recorded. Pure checks (`tests/Climate.Tests`): 13,810 passed, 0 failed.

**Scope and frozen fresh worlds.** Added [10e balance and equipment steps](tests/Pickle.Steps/WindBalance10eSteps.cs), [feature](Mod/Pickle/Features/wind-balance-10e.feature), [absent/present ConsumerSmoke steps](tests/ConsumerSmoke/WindAbsent10eSteps.cs), [feature](tests/ConsumerSmoke/Mod/Pickle/Features/wind-balance-absent-10e.feature), and [analysis script](tests/ReleaseChecks/analyze_wind_10e.py). Used three fresh world seeds never used in 10a/10d/10d-2 (`local-weather-10e-balance-01`, `local-weather-10e-balance-02`, `local-weather-10e-balance-03`) at 30% coverage, Normal sliders, 75×75 maps, Pickle/Verse seed `5122`, default Planetsmith 2.3.1 settings, windowed RimWorld 1.7.5041 rev1065. Selected 25 frozen settleable sites across the three worlds (8 core archetypes per world plus 1 southern control) via the real shipped `TileWindFactor.TryGetScores`, exercising only the real `WindSpeedPatch` Harmony hook (zero test postfixes). Five full-year (14,400 × 250-tick) histories per site (125 site-histories): `fixed_clear` (default noise), `live_weather` (matched Balanced weather trace, default noise), `live_weather` with explicit Perlin `101` and `202`, and `live_weather` at `phaseOffset = 125`.

**Preset ladder and intermediate sliders.** All 125 site-histories passed `api_only == off` bit-for-bit (`0.000000 Wh` diff) and unrounded annual ceilings `abs(Ewind / Econtrol - 1) <= k` across every preset rung (`Gentle 5%`, `Balanced 10%`, `Realistic 20%`, `Extreme 30%`), live `slider_15` (`15%`), and all 12 replayed intermediate slider settings (`1%`–`27.5%`, 1,500 slider-history checks; worst ratio error `0.181060 <= 0.275`). Noise variants (`101`, `202`) and phase offset (`+125`) shifted Balanced `live_weather` annual deltas by `< 0.12` percentage points. Full tables in [results.txt](.local/wind/10e-balance/results.txt).

| Mode (`n=25`, `n0`, `p0`) | Arm (`k`) | AnnDelta% (min / med / max) | Worst Repl% | Monsoon Spread (min/max) | LowOut% med | LullHr med | Cap% med | SF1000Hr med | SF1200Hr med |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| `fixed_clear` | Off (`0.00`) | +0.00 / +0.00 / +0.00 | +0.00% | 0.00 / 0.00 | 22.12% | 8.80 | 3.35% | 6.00 | 289.90 |
| `fixed_clear` | Gentle (`0.05`) | −2.17 / +1.21 / +3.43 | +2.22% | 1.87 / 2.27 | 22.19% | 8.80 | 3.47% | 0.00 | 268.50 |
| `fixed_clear` | Balanced (`0.10`) | −4.37 / +2.41 / +6.80 | +4.57% | 3.70 / 4.49 | 22.34% | 8.80 | 3.53% | 0.00 | 240.80 |
| `fixed_clear` | Realistic (`0.20`) | −8.82 / +4.78 / +13.37 | +9.68% | 7.13 / 8.79 | 22.03% | 8.80 | 4.01% | 0.00 | 208.50 |
| `fixed_clear` | Extreme (`0.30`) | −13.35 / +7.11 / +19.65 | +15.41% | 10.24 / 12.83 | 21.81% | 8.80 | 4.38% | 0.00 | 176.80 |
| `live_weather` | Off (`0.00`) | +0.00 / +0.00 / +0.00 | +0.00% | 0.00 / 0.00 | 21.47% | 8.80 | 6.99% | 0.00 | 164.80 |
| `live_weather` | Gentle (`0.05`) | −1.92 / +1.01 / +2.76 | +1.96% | 1.39 / 1.77 | 21.47% | 8.70 | 7.06% | 0.00 | 157.80 |
| `live_weather` | Balanced (`0.10`) | −3.88 / +2.02 / +5.42 | +4.03% | 2.72 / 3.47 | 21.44% | 8.70 | 7.26% | 0.90 | 150.20 |
| `live_weather` | Realistic (`0.20`) | −7.86 / +3.99 / +10.47 | +8.53% | 5.12 / 6.69 | 21.39% | 8.70 | 8.36% | 0.60 | 119.40 |
| `live_weather` | Extreme (`0.30`) | −11.90 / +5.93 / +15.26 | +13.51% | 7.26 / 9.73 | 21.15% | 8.80 | 9.48% | 0.00 | 92.30 |

**Reliability band hold-out check (10f decision).** Calibrating `predLowOutPct = 32.239 - 10.422 * effFactor` on the 10d worlds (`n=102`) and evaluating on the held-out 10e worlds gave `maxErr = 3.23 pp` (`0/75` band misses) annually and `maxErr = 5.68 pp` (`18/300` band misses) across quadrums. Because both exceed the 2.0 pp / 100% band-agreement publication bar, **omit reliability bands in 10f**.

**Separate Absent vs Present controls (ConsumerSmoke, 3 fresh worlds, 9 key sites).** With explicit Perlin seed `101` in `fixed_clear`, cross-process `max |API-only - Absent| = 0.000000 Wh` and `max |Off - Absent| = 0.000000 Wh`. In `live_weather_own_preset` (each preset running its own `WeatherDeciderTick` rain/fog odds), `api_only` matched `absent` (`0.000%`), while `off` (`Balanced` rain/fog, wind off) shifted median annual wind energy by `+2.46%` (`0.00%` to `+5.93%`) from rain's higher vanilla `windSpeedFactor`, and `Balanced` / `Extreme` spanned `−3.48% to +11.36%` and `−11.19% to +22.92%` vs Absent.

**Live equipment verification (Vanilla, DBH, VFE Power).**
- **Vanilla `WindTurbine` + `PowerNet`/`Battery`** ([vanilla-live.json](.local/wind/10e-balance/vanilla-live.json)): All 16 clear (`0%–30%`), Rain, cap (`3450 W`), and obstructed (`1/2/5` blockers → `80%/60%/0%`) checks matched within `0.01 W`. Existing pre-built turbine updated across `0% → 10% → 30% → 0%` both before and after save/reload without rebuilding. Live 2-day `DoSingleTick()` PowerNet (`1000 W` roofed load, 2 roofed batteries): `600.0 → 552.5 Wd`, `119,805/120,000` powered ticks, zero shortfalls.
- **Dubs Bad Hygiene `WindPump` + `PlumbingNet` water delivery** ([dbh-live.json](.local/wind/10e-balance/dbh-live.json), [dbh-equipment.csv](.local/wind/10e-balance/dbh-equipment.csv)): All 16 clear (`0%–30%`), Rain, cap (`3000 L/d`), and obstructed (`1/2/5` blockers) checks matched within `0.01 L/d`. Existing `WindPump` updated before and after save/reload without rebuilding. Live 3-day `DoSingleTick()` water delivery (`Perlin 101`, `180,000` ticks, `sea_facing_coast`, `groundCap = 12,630 L/d`) into `WaterTowerL`: `Off = 3,452.25 L` (`0.042%` err), `Balanced = 3,769.81 L` (`+9.20%`, `0.014%` err), `Extreme = 4,320.81 L` (`+25.16%`, `0.022%` err). Full-year `live_weather` on `doldrums` / `sea_facing_coast` / `strong_monsoon`: Balanced `−3.48% / +7.74% / +5.01%` uncapped (`−2.87% / +6.05% / +3.96%` at `2000 L/d` well cap), Extreme `−10.74% / +21.74% / +14.27%` uncapped (`−9.04% / +16.32% / +11.03%` well-capped).
- **Vanilla Furniture Expanded – Power (`VFE_AdvancedWindTurbine`) alongside Vanilla & DBH** ([vfe-live.json](.local/wind/10e-balance/vfe-live.json), [vfe-equipment.csv](.local/wind/10e-balance/vfe-equipment.csv)): Loaded cleanly on RimWorld 1.7.5041 (`VanillaPowerExpanded.dll` via `loadfolders.xml` → `1.6/`) with zero errors. Harmony audit confirmed `WindManager.BaseWindSpeedAt` is patched only by Local Weather and `WindManagerTick` has zero patches. All 16 simultaneous clear/Rain/cap (`7800 W` / `3450 W` / `3000 L/d`) and VFE obstructed (`1/2/5` blockers) checks matched within `0.01`. All three pre-built buildings updated across `0% → 10% → 30% → 0%` before and after save/reload without rebuilding. Full-year side-by-side ratio matched `5200 / 2300 = 2.2609` exactly on all 3 sites, with all ceilings holding.

**Scoped Pickle audit and runs.** 15 windowed RimWorld 1.7.5041 Pickle launches total in `.local/wind/10e-balance/pickle/` (17 December 2026, chronological): **6 passed, 9 failed** (0 skips, 0 flakes). Every passing launch exited 0 with 1 Local Weather init on present profiles (0 on `absent`) and zero Local Weather errors. Failure causes below come from each run's `pickle-reports/messages.ndjson` (`testStepFinished` failure messages for the 7 failed steps; `text/x.plain` `Log.Error` attachments with `testRunFinished.success = false` for the 2 `FailOnLoggedError` aborts):

| # | Finished (JST) | Run | Profile / filter | Outcome (ms) | Cause / notes (`messages.ndjson`) |
|---:|---|---|---|---|---|
| 1 | 15:05:03 | [pickle-nwmn1u6_](.local/wind/10e-balance/pickle/pickle-nwmn1u6_) | `core/@wind-10e-balance` | Failed (`17,541`) | `FailOnLoggedError` (`text/x.plain` attachment; `When I save and reload` and later steps skipped): `MakeThing error: HiTechResearchBench is madeFromStuff but stuff=null. Assigning default.` (4× at `WindBalance10eSteps.cs:875` in `VerifyVanillaLiveEquipment`). |
| 2 | 15:06:10 | [pickle-l9rbb9u5](.local/wind/10e-balance/pickle/pickle-l9rbb9u5) | `core/@wind-10e-balance` | Failed (`18,937`) | `Then the reloaded vanilla wind turbine updates without rebuilding`: `Reloaded map should contain the pre-built WindTurbine.` |
| 3 | 15:07:12 | [pickle-07cs13hs](.local/wind/10e-balance/pickle/pickle-07cs13hs) | `core/@wind-10e-balance` | Failed (`18,799`) | `Then the reloaded vanilla wind turbine updates without rebuilding`: `Reloaded map should contain the pre-built WindTurbine.` |
| 4 | 15:08:42 | [pickle-_agntt1z](.local/wind/10e-balance/pickle/pickle-_agntt1z) | `core/@wind-10e-balance` | Failed (`19,057`) | `Then the reloaded vanilla wind turbine updates without rebuilding`: `Reloaded map should contain the pre-built WindTurbine.` |
| 5 | 15:11:41 | [pickle-46789cmg](.local/wind/10e-balance/pickle/pickle-46789cmg) | `core/@wind-10e-balance` | Failed (`14,854`) | `And I prepare and verify live vanilla wind turbine, obstructions and PowerNet battery`: `Expected turbine, batteries and consumers on the same PowerNet.` |
| 6 | 15:12:42 | [pickle-vh80s58b](.local/wind/10e-balance/pickle/pickle-vh80s58b) | `core/@wind-10e-balance` | Failed (`14,741`) | `And I prepare and verify live vanilla wind turbine, obstructions and PowerNet battery`: `Object reference not set to an instance of an object.` |
| 7 | 15:14:44 | [pickle-3ltcktlj](.local/wind/10e-balance/pickle/pickle-3ltcktlj) | `core/@wind-10e-balance` | **Passed** (`19,586`) | 1/1; wrote frozen fixtures, balance/slider CSVs, `vanilla-live.json`. |
| 8 | 15:14:51 | [pickle-jeofgs64](.local/wind/10e-balance/pickle/pickle-jeofgs64) | `absent/@wind-10e-absent` | Failed (`340`) | `Then I measure 10e wind controls with Local Weather absent`: `Expected frozen 10e fixtures at <repo>/.local/wind/10e-balance/10e-balance/fixtures-local-weather-10e-balance-01.json. Run @wind-10e-balance first.` (doubled `10e-balance/10e-balance` path). |
| 9 | 15:15:56 | [pickle-n2t9ari5](.local/wind/10e-balance/pickle/pickle-n2t9ari5) | `absent/@wind-10e-absent` | **Passed** (`8,298`) | 1/1, init=0; wrote `controls-absent.csv`. |
| 10 | 15:16:12 | [pickle-95heu3xa](.local/wind/10e-balance/pickle/pickle-95heu3xa) | `present/@wind-10e-present-controls` | **Passed** (`10,221`) | 1/1; wrote `controls-present.csv`. |
| 11 | 15:16:37 | [pickle-tp2l86we](.local/wind/10e-balance/pickle/pickle-tp2l86we) | `dbh/@wind-10e-dbh` | Failed (`17,628`) | `FailOnLoggedError` (`text/x.plain` attachment; `When I save and reload` and later steps skipped): `More than 1 pipe comp in the same cell at (37, 0, 37), things with pipes cannot overlap!` (5 cells: `(37,0,37)`, `(38,0,37)`, `(42,0,37)`, `(43,0,37)`, `(44,0,37)` at `WindBalance10eSteps.cs:1023` in `SetupDbhNetwork`). |
| 12 | 15:17:48 | [pickle-paormz83](.local/wind/10e-balance/pickle/pickle-paormz83) | `dbh/@wind-10e-dbh` | **Passed** (`20,227`) | 1/1; wrote `dbh-live.json`, `dbh-equipment.csv`. |
| 13 | 15:18:02 | [pickle-ue93s3nl](.local/wind/10e-balance/pickle/pickle-ue93s3nl) | `vfepower/@wind-10e-vfe` | **Passed** (`7,000`) | 1/1; wrote `vfe-live.json`, `vfe-equipment.csv`. |
| 14 | 15:18:10 | [pickle-ndovs7ns](.local/wind/10e-balance/pickle/pickle-ndovs7ns) | `core/wind-hook.feature` | Failed (`3,596`) | `And regional wind matches the 10a survey path at strength 0.10`: `Expected regional wind inputs.` (cause unknown; did not reproduce on rerun or in Codex's 5 fresh Core launches below). |
| 15 | 15:19:39 | [pickle-b1v6rtng](.local/wind/10e-balance/pickle/pickle-b1v6rtng) | `core/wind-hook.feature` | **Passed** (`5,102`) | 1/1; direct rerun of the same build. |

- **Code changes between failed and passing attempts.** Zero runtime (`src/`) edits occurred between any of the 15 launches (`LocalWeather.dll` was untouched). Because all 10e test files were committed once in `4454861` after the passing runs, intermediate harness diffs are not preserved in Git. What is directly evidenced by `stdout.log` (source line numbers, warnings, log output) and the committed code (`4454861`):
  - `pickle-nwmn1u6_` → `pickle-l9rbb9u5` (`tests/Pickle.Steps/WindBalance10eSteps.cs`): passed `GenStuff.DefaultStuffFor(benchDef)` to `ThingMaker.MakeThing` when spawning `HiTechResearchBench` (final line 889), clearing the four `madeFromStuff` errors.
  - `pickle-l9rbb9u5` / `07cs13hs` / `_agntt1z` / `46789cmg` / `vh80s58b` → `pickle-3ltcktlj` (`tests/Pickle.Steps/WindBalance10eSteps.cs`): the three-world balance, preset and slider measurement code above line 701 kept the same completion log line (`WindBalance10eSteps.cs:701`) across all seven launches; edits were confined to `VerifyVanillaLiveEquipment` below it (its PowerNet log line shifted `891 → 892 → 904 → 924`). Starting conduits past the turbine footprint (`turbThing.OccupiedRect().maxX + 1`, final line 844) removed the four `Two power nets on the same cell (40..37, 37)` warnings between `07cs13hs` and `_agntt1z`. Because intermediate edits were not committed, the exact cause of the missing `WindTurbine` on reload in `l9rbb9u5`–`_agntt1z` (where `consumerOffTicks=120000`) and the exact null site in `vh80s58b` are not preserved in Git; the passing run (`3ltcktlj`) uses the committed `VerifyVanillaLiveEquipment` setup (lines 843–919: clearing buildings on bench footprints, laying east/north conduits outside the turbine, roofing batteries and benches, calling `UpdatePowerNetsAndConnections_First()` + `PowerConnectionMaker.TryConnectToAnyPowerNet` + `WaitTicks(1)`, and asserting shared `PowerNet` and surviving buildings).
  - `pickle-jeofgs64` → `pickle-n2t9ari5` (`tests/ConsumerSmoke/WindAbsent10eSteps.cs`): fixed `OutputDir()` (lines 148–153) to stop appending a second `10e-balance` directory segment.
  - `pickle-tp2l86we` → `pickle-paormz83` (`tests/Pickle.Steps/WindBalance10eSteps.cs`): updated `SetupDbhNetwork` (lines 1026–1037) to skip spawning `sewagePipeStuff` on cells that already have a `CompPipe`.
  - `pickle-ndovs7ns` → `pickle-b1v6rtng` (`core/wind-hook.feature`): no code or profile change.
- **Skipped:** `wind-survey`, `wind-energy`, `@wind-monsoon`, `wind-cost`, `wind-ticks` (preserve prior evidence; no `src/` edits); unrelated UI/weather/DLC/AO/settlement suites (wait for 10g).

```sh
DOTNET_CLI_HOME=/tmp/dotnet-home /opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release --no-restore --disable-build-servers
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore --disable-build-servers
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/ConsumerSmoke/LocalWeather.ConsumerSmoke.csproj -c Release --no-restore --disable-build-servers
zsh .local/wind/10e-balance/run.sh core/@wind-10e-balance absent/@wind-10e-absent present/@wind-10e-present-controls dbh/@wind-10e-dbh vfepower/@wind-10e-vfe core/wind-hook
python3 tests/ReleaseChecks/analyze_wind_10e.py .local/wind/10e-balance
```

**Gaps and next action.** macOS arm64 only (no Windows run); DBH and VFE Power live equipment runs used one fresh seed (`local-weather-10e-balance-01`, 3 sites). Next: Claude reviews both Codex's 10e performance (`6ee4d3e`) and this 10e balance & equipment pass for **Gate C** (keep or cut wind speed). Wind remains dormant.

#### Review of 10e · measurements accepted, one regression flake to close before Gate C · 17 December 2026 · Claude

**Verdict.** Both sets of numbers reproduce and the methods match the roadmap. Codex's performance handoff is accepted as written. Antigravity's balance and equipment numbers are accepted, but its run record is incomplete and the `core/wind-hook` failure it called transient has a cause that needs ruling out before Gate C.

**Earlier groups.** Through Gate B and the 0.60 weight, nothing is open except the recorded deferrals (10d-2 Monsoon misses, release on hold). `main` is 14 commits ahead of `origin/main` and not pushed. `gh pr list` shows no open PRs. The owner's two untracked files are untouched.

**What I checked.**
- **Scripts.** [compare_wind_ticks.py](tests/ReleaseChecks/compare_wind_ticks.py) on both series and [analyze_wind_10e.py](tests/ReleaseChecks/analyze_wind_10e.py) on the balance folder reproduce every figure in both handoffs.
- **Build and pure checks.** Steps and ConsumerSmoke built clean in Release with no warnings. 13,810 pure checks passed. `git diff --check` is clean across the three commits. No `src/` file changed.
- **Provenance.** The balance, slider, control, DBH and VFE files were written during the passing runs `3ltcktlj`, `n2t9ari5`, `95heu3xa`, `paormz83` and `ue93s3nl`.
- **Fixtures.** The three seeds are new. All three strong monsoon tiles have the same summer score, 0.9443, because the picker takes the maximum.
- **Game runs.** I did not rerun them.

**Performance (Codex).**
- **Direct cost is the usable Gate C number.** About 42.7 ns per call at 10% and 30%, 2.1 ns with wind off, and 0 bytes. If the hook runs once per map per tick from `WindManagerTick`, that is about 0.3% of the 13.1 µs one-map tick. I did not confirm the call count against the game's code.
- **Whole-tick deltas are noise, as Codex says.** Balanced against off is +0.364 µs on one map and +0.282 µs on three, but hook cost should grow with map count. 30% shows +0.031 µs on one map at the same direct cost as 10%. The fixture is nearly empty, so 1% is only 0.13 µs.
- **Carry forward to the release gate.** Local Weather with wind off was slower than absent in 4 of 4 one-map rounds (+2.19% median). That is weather cost, not wind, and the 1% goal for the whole mod is still unresolved.
- **Nit.** `wind-cost.feature` is tagged `@wind-hook`, so a tag run of `@wind-hook` also runs the cost scenario.

**Balance and equipment (Antigravity).**
- **Run record.** The evidence folder holds 15 launches, and 9 of them failed. The handoff mentions one.
  - 6 failed balance attempts (15:05–15:12) all failed in the live turbine part. The errors were the reloaded turbine missing, the PowerNet not connecting, and a null reference. None was a measurement assertion. They look like harness development, but the code was committed only once, so the passing code cannot be compared with the failing code.
  - 1 absent run failed on a doubled output path, and 1 DBH run failed with no message recorded.
  - **1 `core/wind-hook` run failed with "Expected regional wind inputs."** On the same world and tile, `TileWindFactor.TryGetScores` returned false. That happens only when there is no root surface or `PlanetsmithClimateCache.IsValid` is false. In play, the hook would then be neutral without any warning. This regression passed at 10c, Gate B and Codex's 10e run. One failure is not enough to call it transient.
- **Ceilings.** These follow the roadmap: paired against wind off, with absent reported separately. The check cannot fail while the factor stays within 1 ± k, so it guards the code rather than adding evidence.
- **Battery shortfalls are bigger than the medians show.** Across the 25 default-noise sites, Balanced adds up to 66 hours a year of shortfall at a 1,000 W load (Clear) and removes up to 110 at 1,200 W. Extreme ranges from +230 to −280 hours. About 9 sites get worse and 10–16 get better. These figures come from the offline `SimulateBattery` model. The one live PowerNet run had no shortfall, so the shortfall branch was never compared with the game. The model also serves part of a load that the game would switch off.
- **Monsoon on fresh worlds.** On world 02 in changing weather, the Balanced spread is 2.72 points and the 30% spread 7.26, under 3.0 and 8.0. The other two worlds pass. This confirms the miss the owner accepted at Gate B on new seeds. These are full three-score spreads, not 10d's isolated increments.
- **Compared with vanilla.** With wind off, Local Weather's rain already changes turbine energy by a median +2.46% (up to +5.93%). Balanced therefore spans −3.48% to +11.36% against absent, and Extreme −11.19% to +22.92%. The paired ceiling holds by its definition. Even so, "vanilla with a 10% flavour" is beaten by up to 11.4% at one site, counting the weather.
- **Reliability bands.** The recommendation to omit them stands, because omitting is the roadmap default. The test is weak, though. The predictor uses the measured annual change as its input and scores quadrum results against an annual prediction. That shows this predictor fails, not that bands can't work.
- **Coverage gaps not listed in the handoff.** Only 1 of 25 sites is southern. Every strong monsoon fixture sits near 18°N with Exposure 1. DBH and VFE used one world. VFE Power ran its 1.6 assembly on 1.7.

**Gate C recommendation (the owner decides).** Keep wind speed, once the regression below passes. The direct cost is about 0.3% of a tick and allocates nothing. The effect is modest at Balanced: median +2%, a −3.9% to +5.4% range in changing weather, and a quadrum swing of about 3 points at monsoon sites. Batteries are where players will notice it most. At Realistic and Extreme it is clearly noticeable. The owner has already moved larger effects to storms. The hook stays dormant until the owner decides.

**Before Gate C.**
1. Rerun `core/wind-hook` windowed at least 5 times. If "Expected regional wind inputs" comes back, find when `PlanetsmithClimateCache` becomes valid after a new game and fix the readiness order before turning the hook on.
2. Add the missing run record to Antigravity's section: 15 launches and 9 failures with their causes.
3. Optional: check `SimulateBattery` against a live PowerNet shortfall at one site before quoting shortfall hours to players.

<a id="10e-wind-hook-rerun"></a>
#### 10e · Before Gate C, item 1 · 5/5 passed · 17 December 2026 · Codex

“Expected regional wind inputs” from `pickle-ndovs7ns` **did not reproduce**. Each windowed RimWorld 1.7.5041 rev1065 process passed the single scenario on its first attempt, including both strengths and save/reload. All five exited 0 with no skips, flakes, logged errors or exceptions. The original failure does not distinguish an unavailable root surface from an invalid climate cache. These runs cannot establish its cause.

- Ran `zsh .local/wind/10e-rerun/run.sh core/wind-hook core/wind-hook core/wind-hook core/wind-hook core/wind-hook` at `ef8b5a3`. The local copy of the 10e balance launcher retained its Workshop links and skipped unrelated profile copies. Game arguments matched the failed launch except for fresh report paths (`wind-hook.feature`, fast, seed 5122, 25 minutes, 1200 seconds per scenario).
- Unchanged `.local/wind/core` order was Harmony → Core → Planetsmith → RimLogging → Pickle → Local Weather, no DLC. World `local-weather-parity-beta`, 30% coverage, normal rainfall and temperature, tile 53393. Steam API initialization warned on all five reruns, unlike the original launch. Planetsmith loaded and Local Weather initialized once per process.
- Under `.local/wind/10e-rerun/pickle/`, see `stdout.log` and `pickle-reports/summary.json` in `pickle-njpe83ha`, `pickle-6xdjdrij`, `pickle-m55amdbu`, `pickle-f3_rfuik` and `pickle-k970ukyq`.
- Only this plan and `CHANGELOG.md` changed in Git. No runtime or test changes. Wind remains dormant. The separate run-record follow-up (item 2) remains open. Gate C belongs to the owner.
- *Note added by Claude at Gate C:* Antigravity closed item 2 later the same day in `e3bf496`.

#### Gate C · decided · 17 December 2026 · owner

**Wind speed: kept.** The owner accepted [Claude's recommendation](#review-of-10e--measurements-accepted-one-regression-flake-to-close-before-gate-c--17-december-2026--claude). The direct hook cost is about 0.3% of a one-map tick with no allocation. The effect is modest at Balanced and clearly noticeable at Realistic and Extreme. Presets stay Gentle 5%, Balanced 10%, Realistic 20% and Extreme 30%.

**Before Gate C, checked by Claude.**
- **Item 1 closed.** [Five fresh windowed Core launches](#10e-wind-hook-rerun) passed. Claude read all five `summary.json` files: each 1/1, no skips or flakes.
- **Item 2 closed.** Antigravity's run record lists all 15 launches. Two causes were checked against `messages.ndjson`: the `core/wind-hook` failure in `pickle-ndovs7ns` and the DBH pipe overlap in `pickle-tp2l86we`. The DBH run did record a message, which corrects the review.
- **Planetsmith 2.3 note of 16 December closed.** The [1.7.5041 Core regression](#rimworld-175041-core-regression--passed--17-december-2026--claude) ran on Planetsmith 2.3.1, and every 10d and 10e run since used 2.3.1.

**Accepted deferrals.**
- **Cause of "Expected regional wind inputs" unknown.** In play the hook would fall back to neutral without a warning. 10f-1 adds a one-time warning when `TileWindFactor.TryGetScores` fails while wind is on, so a recurrence is visible in player logs.
- **Battery model not checked against the game (item 3).** Do not quote shortfall hours to players until `SimulateBattery` is compared with a live PowerNet shortfall.
- **Reliability bands omitted** in 10f, as the roadmap default. The 10e test showed only that its predictor fails.
- **Monsoon spread below the bar on fresh world 02** (2.72 and 7.26 points). This repeats the miss accepted at Gate B.
- **Whole-mod 1% tick target** is still unresolved and carries to the release gate. The gap is weather cost, not wind.
- **Coverage gaps carried to 10g:** only 1 of 25 sites is southern, DBH and VFE Power ran on one world, VFE Power ran its 1.6 assembly, and there is no Windows run.

**Next.** 10f-1 settings migration and API sample (Claude, reviewed by Codex), and 10f-2 Weather tab wind (Codex, reviewed by Claude). They may run in parallel in separate worktrees. The hook stays dormant until 10f-1 adds the settings; existing installations keep wind off.

<a id="10f-1-settings"></a>
#### 10f-1 · Settings migration and API sample · 17 December 2026 · Claude

**Core passed, Codex review pending.** Branch `10f-1-wind-settings` in the sibling worktree `../planetsmith-local-weather-10f1`, from `dbef847`. Earlier groups checked first: `main` matched `origin/main`, no open PRs, Gate C deferrals recorded. Ran alongside Codex's 10f-2, which merges with this branch without conflicts in the code.

**How a fresh installation is identified · owner decision, 17 December 2026.** Fresh means no Local Weather settings file and no `.rws` in the saves folder whose `<modIds>` lists `iamkifojp.planetsmithlocalweather` (with or without `_steam`). Only then does wind start on. A file without the `regionalWind` key, an unreadable settings file, or a failed check keeps it off. After deciding, the mod writes the settings file, so later versions never have to guess. Reason: RimWorld writes the file only when the settings window closes, so a missing file alone cannot tell a new player from one who never opened settings. The owner chose the save scan over treating every missing file as fresh.

**Changes.**
- [Settings](src/Settings/LocalWeatherSettings.cs): `regionalWind` (the opt-in) and `windStrength` (k), both always written. Presets set k to 5/10/20/30%, API-only to 0. The slider makes Custom. The opt-in is outside the `Preset` comparison, and `ApplyPreset`, `ResetAll`, the section reset and reloading a named preset never change it. Unreadable strengths use 10% and are clamped to 0–30%.
- [Startup](src/Bootstrap/LocalWeatherMod.cs) runs the first-run rule once and logs the result.
- [TileWindFactor](src/Game/TileWindFactor.cs): strength comes from settings. `Strength` remains as an unsaved test override with `ClearOverride()`. `ActiveStrength` is unchanged as the seam the hook and 10f-2 read, with API-only still 0 and no extra work when wind is off. One warning per session when a map on the root surface has no inputs, naming which check failed: root surface not found, climate cache not valid, or both (Gate C deferral). Orbit and other layers are judged by the tile's own layer and stay quiet.
- [API](src/Api/LocalWeatherAPI.cs): `TryGetWind(Map)` returns `WindSample` with the prevailing "from" bearing and its availability, whether regional wind is on, whether the tile has regional inputs, the intended factor at the sample tick, and the observed map speed in game units. Capability bits `Wind` and `RegionalWind` are added. `ApiVersion` stays 1. An ILSpy diff of the public API types between `dbef847` and this build shows only the new method.
- [Settings window](src/UI/WeatherSettingsWindow.cs) and [English keys](Mod/Languages/English/Keyed/LocalWeather.xml): a Regional wind checkbox, and an Advanced strength slider with a reset.
- Tests: [settings round trips](tests/Pickle.Steps/WeatherSettingsSteps.cs) (fresh, legacy, missing key, Custom 17% and 0%, API-only, opt-in both ways through every preset and Reset All, out-of-range and unreadable strengths, the first-run rule on scratch folders including a 2,000-mod list and `_steam`), and [live settings and `TryGetWind`](tests/Pickle.Steps/WindHookSteps.cs) at every rung, Custom, API-only and opted out, with direction against Terrain's octant, and the warning's causes. Four base-wind tests now set the override to 0 explicitly, because a fresh profile would otherwise have wind on. A [hook after every scenario](tests/Pickle.Steps/WindOverrideHooks.cs) clears the override, so later scenarios read the settings again.

**Checks.** Release builds of runtime, steps and ConsumerSmoke: 0 warnings. 13,810 pure checks passed. `git diff --check` clean. Windowed RimWorld 1.7.5041 rev1065, Harmony → Core → Planetsmith 2.3.1 → RimLogging → Pickle → Local Weather, seed 5122, runner `.local/wind/10f-1/go.sh`, which points the `RimWorld.app/Mods` link at the worktree and restores it:
- `fresh/smoke` (no settings file, no saves): passed, logged `First run: Fresh`, wrote `regionalWind True`. [Report](.local/wind/10f-1/pickle/pickle-0i0ykfdg/pickle-reports/summary.json)
- `existing/smoke` (no settings file, Core saves that list the mod): passed, `ExistingSaves`, wrote `False`. [Report](.local/wind/10f-1/pickle/pickle-d7yduteo/pickle-reports/summary.json)
- `core/wind-hook`: passed. [Report](.local/wind/10f-1/pickle/pickle-fwyi84g5/pickle-reports/summary.json)
- `core/settings`: the first run (`pickle-jii6v74k`) failed because a test case fed `<regionalWind>abc</regionalWind>`, and the game's own parser logs an error for that. Removed that case. The value read back was not checked. The rerun passed. [Report](.local/wind/10f-1/pickle/pickle-38s2kplm/pickle-reports/summary.json)
- After review fixes (warning causes, override clearing, `HasRegionalInputs`), `core/wind-hook` and `core/settings` passed again: [wind-hook](.local/wind/10f-1/pickle/pickle-xa18eor2/pickle-reports/summary.json), [settings](.local/wind/10f-1/pickle/pickle-3iqif6h9/pickle-reports/summary.json).
- No errors and no Local Weather warnings in any stdout. The Core profile's legacy settings file migrated to `regionalWind False`, and the settings test restored it exactly.

**Not covered.** The warning's decision is tested, but the log line itself has not fired live, because valid climate never triggers it. The ConsumerSmoke present/absent runs were not repeated. API compatibility rests on the public-surface diff and a clean consumer build. Not run: the base-wind tests touched only by the override pin (survey, trial, atmosphere, 10e balance), because their strength was already 0. Not covered: Odyssey, Windows and the full §8 matrix, which go to 10g.

**Merge note.** The code merges cleanly with `codex/10f-2`. This plan and `CHANGELOG.md` conflict, because both sections sit at the same place and the delegation rows are adjacent. Keep both sides.

**Next.** Codex reviews 10f-1. Claude reviews 10f-2. Then merge both into `main`, rerun `weather-tab` with migrated and fresh settings, and the owner checks Gate D.

<a id="review-10f1"></a>
#### 10f-1 review · 17 December 2026 · Codex

**Hold for a migration fix.** Reviewed `dbef847..64d16b1`. Gate C decisions and deferrals stand. GitHub listed no open PRs or recent runs. The v1 query is additive. The scenario cleanup in WindOverrideHooks clears test overrides between scenarios.

[LocalWeatherSettings.AnySaveLists](src/Settings/LocalWeatherSettings.cs#L252) treats an incomplete search as proof of absence. With no settings file, this enables wind and startup writes that choice. In a temporary .NET 10 console harness using lines 199–269 verbatim, ran `DOTNET_CLI_HOME=$PWD /opt/homebrew/opt/dotnet@10/bin/dotnet run --file probe.cs` with one .rws per case. A normal modIds list containing the package returned ExistingSaves/off. EOF after `<modIds><li>ludeon.rimworld</li>`, 1,048,576 spaces before the matching entry, and a legal `<li >` opening tag each returned Fresh/on. Read XML elements within modIds and return Unknown/off if the list cannot be checked completely. Add these cases to settings and verify Unknown leaves the settings file absent.

`git diff --check main` passed. Verified the linked fresh and existing smoke logs and final wind-hook and settings summaries, each 1/1. No new game launch for this review. Rerun windowed settings and first-run smoke after the fix. At integration check fresh and migrated values before weather-tab sets its 10% override. ConsumerSmoke live coverage and the release matrix remain open.

<a id="10f-1-migration-fix"></a>
#### 10f-1 · migration fix for Codex's review · 17 December 2026 · Claude

**Fixed.** [ScanSaves](src/Settings/LocalWeatherSettings.cs) replaces the text search. It reads each save with `XmlReader` (DTD prohibited, no resolver) down `savegame > meta > modIds`, and compares each `<li>` entry's trimmed text with the package ID, ignoring case and a `_steam` suffix. There are three results:
- **Listed:** any save lists the mod, so the installation is existing and wind stays off.
- **NotListed:** every list was read to its closing tag and none lists the mod, so the installation is fresh and wind is on.
- **Incomplete:** at least one list ended early, was malformed or was missing, and none lists the mod. Wind stays off and nothing is written, so the next start decides again.

A whitespace gap is no longer capped, because the reader streams until the list closes. One unreadable save now keeps a no-file installation off, as the owner's rule requires when the check cannot finish.

**Checks.**
- An offline .NET 10 probe of the shipped method gave the expected result in all 13 cases: the mod second in the list, a lookalike `.consumersmoke` ID, the ID only in `<modNames>`, EOF inside the list, 1 MiB of spaces before the entry, `<li >`, an upper-case `_steam` entry with whitespace, an empty list, no `<modIds>`, non-XML, a nested element, a mix of readable and unreadable saves, and a missing folder.
- The [settings step](tests/Pickle.Steps/WeatherSettingsSteps.cs) adds the second-entry case, Codex's three cases, a missing `<modIds>`, non-XML, and a listing save beside an unreadable one.
- Release builds of runtime, steps and ConsumerSmoke: 0 warnings. `git diff --check` clean.
- Windowed RimWorld 1.7.5041 on the Core order as before, first-run profiles reset to no settings file:
  - [fresh](.local/wind/10f-1/pickle/pickle-06h0bbqj/pickle-reports/summary.json) logged `Fresh` and wrote `regionalWind True`.
  - [existing](.local/wind/10f-1/pickle/pickle-bhd27iky/pickle-reports/summary.json) logged `ExistingSaves` and wrote `False`.
  - New [unknown](.local/wind/10f-1/pickle/pickle-p08sam6g/pickle-reports/summary.json) profile: one save cut off after `<li>ludeon.rimworld</li>`. Logged `Unknown`, and no settings file was written.
  - [core/settings](.local/wind/10f-1/pickle/pickle-jputygxj/pickle-reports/summary.json) passed. No errors in any of these four.
- **One intermittent failure.** The `core/settings` launch before that pass (`pickle-rvn404t5`) failed in "presets and zero custom strengths reach the live calculations", a step 10f-1 did not change, with "Sequence contains no matching element" 1 ms in and no stack trace. The new wind step before it had passed, and the colony tiles matched the passing runs. The immediate rerun with the same build passed. Cause unknown. Watch for it at 10g.
- The Core settings file was the same after every run.

**Next.** Codex confirms the fix. Then merge both branches, apply the 10f-2 test fix, rerun weather-tab with migrated and fresh settings, and the owner checks Gate D.

<a id="10f-1-confirmed"></a>
#### 10f-1 migration review passed · 17 December 2026 · Codex

Confirmed `8ccf1be`. Ran `/opt/homebrew/opt/dotnet@10/bin/dotnet run --file probe.cs` in a temporary directory with LocalWeatherSettings.cs lines 199–321 and one savegame/meta/modIds fixture per run. All six passed. EOF after the Core entry gave Unknown/off. A 1 MiB gap before the ID, a spaced li tag, a normal ID and a second-entry Workshop ID gave ExistingSaves/off. Core alone gave Fresh/on. `git diff --check a25bc50` passed.

Verified the four linked passing Pickle summaries, startup logs and profile files. Unknown wrote no settings file. No new game launch. The earlier intermittent settings failure remains for 10g. Migration blocker closed. After integration check both profiles before the Weather tab test overrides strength, then proceed to owner Gate D.

<a id="wind-tab-10f-2"></a>
#### 10f-2 · Weather tab wind · 17 December 2026 · Codex

**Core passed, Claude review and owner Gate D pending.** Started at dbef847 in the separate codex/10f-2 worktree. Checked §5, Gate C, the reader, factor and live patch, Git and GitHub (no open PRs or recent runs listed). Earlier decisions and Gate C deferrals stand.

[WeatherTab](src/UI/WeatherTab.cs) aligns selected and pinned [wind details](src/UI/WindTab.cs) above the charts. [English keys](Mod/Languages/English/Keyed/WindTab.xml) explain turbine implications without reliability or battery estimates. Direction follows Terrain, exposure follows the saved-precision hook. Landing shows seasonal endpoints because the starting date depends on the eventual site. During play the tab also shows today's variable factor and each loaded surface map's own observed speed. No Terrain, settings, gameplay or API changes.

[Tab steps](tests/Pickle.Steps/WeatherTabSteps.cs) check off, open water, missing tile, preview versus live speed and hook parity. Core 1.7.5041 rev1065, windowed 1280×820, Harmony, Core, Planetsmith 2.3.1, RimLogging, Pickle, Local Weather. Private app copy and profile in this worktree. Seed local-weather-parity-beta, normal 30% plus 100% direction globe. Balanced with test strength 10%, tiles 100797 (7.15° N, 18.66° W) and 26758 (17.52° N, 21.78° W). Commands from the worktree root:

```sh
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release -p:PlanetsmithDir=../planetsmith/Mod/1.7/Assemblies
for feature in weather-tab wind-direction; do
  python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game .local/RimWorld.app/Contents/MacOS/RimWorld --profile .local/core --reports .local/pickle --filter "$feature.feature" --seed 5122 --minutes 15 --scenario-seconds 600
done
```

Release build clean, 14 English keys verified. [First tab run](.local/pickle/pickle-9jh56gtv/pickle-reports/summary.json) 1/1. Moved live speed below common rows for alignment and added the water assertion. [Final tab](.local/pickle/pickle-4puob8p5/pickle-reports/summary.json) 1/1, [screenshots](.local/pickle/pickle-4puob8p5/pickle-reports/screenshots/) at 100/125/150% comparison before and after landing. [Direction](.local/pickle/pickle-sstiw8q6/pickle-reports/summary.json) 3/3 including legacy, both hemispheres and reload. All exited 0, no skips, flakes or logged errors. Unrelated Workshop metadata and shutdown allocation warnings in stdout.log beside each report directory.

**Next.** Claude reviews 10f-2 and owner checks Gate D visually. Integrate with 10f-1 on main and rerun weather-tab with migrated and fresh settings. This branch exercised the existing test strength only. Equipment, performance, Windows and DLC coverage remain with 10g.

<a id="review-10f2"></a>
#### 10f-2 review · passed, one integration fix · 17 December 2026 · Claude

**Verdict.** Meets every 10f-2 criterion: prevailing "from" direction, live speed in game units, upwind reason (belt and open water), pinned comparison and keyed English. No reliability or shortfall figures are shown, as Gate C requires. No code defect blocks the merge. One test fix is due when it is merged with 10f-1, and four wording points go to the owner at Gate D.

**What I checked.** Read `dbef847..80d019f`. The seasonal endpoints are correct: `CombineSeasonal` is linear in the phase and Monsoon's winter score is 0, so −1 and +1 give the lowest and highest factor. "Today" uses the same tick and factor as the hook, and the test asserts this against `ForMap`. Drawing reads the tile each frame but caches the text. The work is bounded: six neighbours and no heap state. Codex's reports `pickle-9jh56gtv`, `pickle-4puob8p5` and `pickle-sstiw8q6` passed with 0 errors, and the screenshots at 100% and 150% match the code. `codex/10f-2` merges into `10f-1-wind-settings` with conflicts only in this plan and `CHANGELOG.md`. In a throwaway merge of `64d16b1` and `80d019f`, runtime and steps built with 0 warnings. Windowed RimWorld 1.7.5041 on the Core profile passed [`weather-tab`](.local/wind/10f-1/pickle/pickle-jh352vqp/pickle-reports/summary.json) 1/1 and [`wind-direction`](.local/wind/10f-1/pickle/pickle-vq_3jq0l/pickle-reports/summary.json) 3/3, with 0 errors. These paths are in the main checkout. The Core settings file was unchanged afterwards.

**Fix at integration.**
1. [WeatherTabSteps](tests/Pickle.Steps/WeatherTabSteps.cs) saves `TileWindFactor.Strength` and restores it. Under 10f-1 the getter returns the settings value when no override is set, so the restore pins an override until the scenario ends. Save and restore `TileWindFactor.Override` instead. Also check, with the override cleared, that the tab follows the saved setting: off for a migrated profile, Balanced 10% when opted in. Codex's own handoff and its 10f-1 review ask for the same check.

**For the owner at Gate D.**
2. **Off text.** With 10f-1, every existing installation starts with wind off, so most current players will read "Regional wind adjustment off" with no hint where to change it. Suggest "Regional wind is off. Turn it on in Local Weather's mod settings."
3. **Belt label from the sign alone.** The belt score passes through zero near 11°, 19°, 38° and 84°. Tiles there read "Stronger" or "Weaker wind belt" for an effect near 0%. Suggest "Neutral" below about |0.1|.
4. **Season split for a weak monsoon.** At 31.6° N the tab shows "−1.0% in winter, +0.9% at peak monsoon" while the rain row above says "Wet and dry seasons uncertain". Suggest showing one year-round value when the two ends differ by under about 1 point. A value that rounds to zero prints as "+0.0%".
5. **Plain words.** "Base speed" and "game units" follow the plan, but the owner wants this to read like a weather forecast at site selection. The prevailing direction also repeats Terrain's wind line, which the criteria require. Both are Gate D judgements.

**Next.** Fix 10f-1 for Codex's review finding (incomplete save headers). Merge both branches, apply item 1, rerun settings, first-run smoke and weather-tab with migrated and fresh settings. Then the owner checks Gate D.

<a id="10f-integration"></a>
#### 10f integration · passed, Gate D open · 17 December 2026 · Claude

**Merged on `main`.** The owner approved the merge after both reviews passed. `10f-1-wind-settings` (through Codex's confirmation `33e44b3`) and `codex/10f-2` (through `88cdd03`) were merged with `--no-ff`. Only this plan and `CHANGELOG.md` conflicted, and both sides were kept. Not pushed.

**10f-2 review item 1 applied.** [WeatherTabSteps](tests/Pickle.Steps/WeatherTabSteps.cs) now saves and restores `TileWindFactor.Override` and every settings field. Before setting its 10% override, it clears the override and checks that the tab follows the saved choice. Then it checks: opted out at Extreme shows off, opted in at Balanced uses 10%, and API-only shows off.

**Checks.**
- Release builds of runtime, steps and ConsumerSmoke: 0 warnings. 13,810 pure checks passed. `git diff --check` clean.
- Windowed RimWorld 1.7.5041 Core, run from the main checkout with its own Mods link:
  - [core/weather-tab](.local/wind/10f-1/pickle/pickle-qwpu8ttp/pickle-reports/summary.json): migrated profile. The tab read regional wind off before and after landing.
  - [fresh/weather-tab](.local/wind/10f-1/pickle/pickle-lslp_niw/pickle-reports/summary.json): the profile that first ran as fresh. The tab read on at Balanced 10% at both stages, and its screenshots show that.
  - [core/settings](.local/wind/10f-1/pickle/pickle-31nuf7gy/pickle-reports/summary.json) and [core/wind-hook](.local/wind/10f-1/pickle/pickle-anizoxzy/pickle-reports/summary.json): passed.
  - All 1/1, with no errors or Local Weather warnings. Both profiles' settings files were unchanged afterwards.

**Open.**
- **Gate D (owner).** Check the Weather tab visually and decide the four wording points in [the 10f-2 review](#review-10f2).
- **Carried to 10g:**
  - the intermittent `settings` failure;
  - a live ConsumerSmoke run;
  - the warning's log line firing live;
  - the other wind features (touched only by the override pin);
  - Odyssey, Windows and the full §8 matrix.
- **Worktrees.** `../planetsmith-local-weather-10f1` and Codex's `codex/10f-2` worktree can be removed once the owner agrees.

<a id="gate-d-wording"></a>
#### Gate D wording · all four review points changed · 17 December 2026 · Claude

The owner asked for all four [10f-2 review](#review-10f2) wording points to be changed. Files: [WindTab](src/UI/WindTab.cs), [English keys](Mod/Languages/English/Keyed/WindTab.xml) and [tab steps](tests/Pickle.Steps/WeatherTabSteps.cs).

1. **Off.** "Regional wind is off. Turn it on in Local Weather's mod settings."
2. **Belt band.** A score under 0.10 either way reads "Between wind belts". Otherwise "In a windy belt" or "In a calm belt".
3. **Weak season.** One figure for the year unless winter and summer differ by at least 1 percentage point. The figure is the midpoint, which is the year's average because the seasonal term is linear in phase. Changes that round to 0.0% read "as normal". Today's line shows only with a split.
   - At 31.6° N the two seasons still differ by 1.9 points, so the split stays. It now says "in summer" instead of "at the height of the monsoon", so it no longer contradicts "Wet and dry seasons uncertain". The rain row uses a different test (rain settings and sampling), so the wind split is not tied to it.
4. **Plain words.**
   - "Wind usually blows from the east", with keyed full direction names, in place of "Prevailing wind from E". The direction stays because 10f-2's criteria require it.
   - "Wind comes in off the sea" or "Wind comes over land".
   - "Wind 1.6% weaker than normal all year" in place of "Base speed".
   - "Wind on the map now: 0.38 on the game's wind scale" in place of "game units".
   - Turbine note: "Stronger wind means more power from wind turbines over a season. Calm spells and each turbine's maximum output still apply."

**Checks.**
- The tab steps compare against keyed text instead of English fragments. They add direct checks for the band, the one-point split rule with tie-free values, "as normal" rounding, unknown direction and the off message.
- Release builds: 0 warnings.
- Windowed Core [weather-tab, migrated profile](.local/wind/10f-1/pickle/pickle-ns9_su41/pickle-reports/summary.json) and [fresh profile](.local/wind/10f-1/pickle/pickle-7nn9elzr/pickle-reports/summary.json) passed. The fresh profile [passed again](.local/wind/10f-1/pickle/pickle-rk8osyhi/pickle-reports/summary.json) after the "in summer" change. No errors. Profile settings unchanged.

**Next.** The owner checks the tab for Gate D. Simplified Chinese and Japanese follow later, per the owner's translate-last rule.

#### Gate D · passed · 17 December 2026 · owner

The owner checked the reworded Weather tab, using the [screenshots from `pickle-rk8osyhi`](.local/wind/10f-1/pickle/pickle-rk8osyhi/pickle-reports/screenshots/), and passed it with no changes. 10f is complete.

**Carried to 10g:**
- the intermittent `settings` failure (`pickle-rvn404t5`);
- a live ConsumerSmoke run;
- the missing-inputs warning firing live;
- rerunning the other wind features, touched only by the test override pin;
- the Gate C deferrals;
- Odyssey, Windows and the full §8 matrix.

Simplified Chinese and Japanese follow later, per the owner's translate-last rule.

**Housekeeping.** The `10f-1-wind-settings` and `codex/10f-2` branches and their worktrees were removed after merging. Codex's Pickle reports from its worktree were kept under `.local/pickle/` in the main checkout, so the [10f-2 links](#wind-tab-10f-2) still resolve.

**Next.** 10g regression gate (Antigravity, with Claude recording evidence and gaps).

<a id="10g-regression-gate"></a>
#### 10g · Regression gate · passed, awaiting Claude review · 17 December 2026 · Antigravity

**Verdict.** Passed with zero runtime (`src/`) edits. All 5 Release builds are clean (0 warnings, 0 errors), all 13,810 pure climate checks pass, `weather_sanity.py` reproduces the baseline, both production boots without Pickle pass, and all 55 final windowed Pickle launches (out of 57 total launches, with 2 test-only bugs caught, fixed and re-verified) pass with zero unexpected errors. Awaiting Claude's review, documentation/evidence pass (`docs/API.md`, `docs/COMPATIBILITY.md`, `docs/TEST_RESULTS.md`), and **Gate E** (owner accepts Task 10).

**Prerequisite check.** Tasks 01–09, 12a–12c.1, and 10a–10f (including Gates A–D) are complete and owner-accepted. `main` matched `origin/main` at `cf73839`, `gh pr list --state open` listed no open PRs, 10f branches and worktrees were removed, and the owner's two untracked design files remain untouched.

**Test-only changes (zero `src/` edits).**
- [WeatherSettingsSteps.cs](tests/Pickle.Steps/WeatherSettingsSteps.cs): added a `UnityData.IsInMainThread && PlanetsmithClimateCache.IsValid && Find.Maps.Count == 3` precondition in `CheckTuning` to diagnose any recurrence of `pickle-rvn404t5`.
- [ReleaseMatrixSteps.cs](tests/Pickle.Steps/ReleaseMatrixSteps.cs): added Odyssey orbit and pocket regional-wind neutrality (`!TryGetWind`, `ForMap == 1f`, `MissingInputsReason == null`, live `WindManagerTick()`) to `AssertOrbitAndPocketNeutral`; updated `ApplyStudyPreset` to include `WeatherCapabilities.Wind` and active `RegionalWind` (test-only fix after `pickle-xune1wc3`).
- [wind-hook.feature](Mod/Pickle/Features/wind-hook.feature) and [WindHookSteps.cs](tests/Pickle.Steps/WindHookSteps.cs): added a second `@wind-hook` scenario verifying multiple surface maps, disabled wind (`RegionalWind = false` bit-for-bit vanilla), and world switching (`local-weather-10g-switch`).
- [WindTrialSteps.cs](tests/Pickle.Steps/WindTrialSteps.cs): moved `TileWindFactor.Strength = 0f` before sampling `control` so the prototype test stays neutral on fresh profiles where regional wind defaults on (test-only fix after `pickle-0uz87mri`).
- [OptionalClimate.cs](tests/ConsumerSmoke/OptionalClimate.cs): kept the existing v1 `OptionalClimate.AnnualRainfall` binding unchanged and added an isolated `[MethodImpl(MethodImplOptions.NoInlining)]` `OptionalWind` binding checking `WeatherCapabilities.Wind | RegionalWind` and `TryGetWind`.
- [ReleaseBenchmarkSteps.cs](tests/ConsumerSmoke/ReleaseBenchmarkSteps.cs): added `TryGetWind` verification to `AssertLocalWeatherOnMaps` (add-to-save) and `AssertClimateUnavailableOnMaps` (legacy Core-only save, ticking `WindManagerTick()` twice so the one-time missing-inputs warning fires live once).

**Environment & builds.** macOS arm64, RimWorld `1.7.5041 rev1065` (windowed `1280×820`), Harmony `3.0.5.0`, Planetsmith `2.3.1` (`3773634615`), RimLogging (`3733484696`), Pickle (`3791648678`), seed `5122`. All 5 Release projects built with `/opt/homebrew/opt/dotnet@10/bin/dotnet` (`--disable-build-servers`): 0 warnings, 0 errors. `Mod/1.7/Assemblies/` contains only `LocalWeather.dll`. All 10g profiles and artifacts are isolated under `.local/wind/10g/`, leaving prior `.local/wind/10a`–`10e-balance` evidence untouched. Verified zero leftover temporary symlinks in `RimWorld.app/Mods/` after completion.

**Key 10g results.**
- **Production boots without Pickle (`.local/wind/10g/prod_boot.py`):** `prod-control` (0 inits, 0 errors) and `prod-fresh` (1 init, `First run: Fresh. Regional wind is on.`, `<regionalWind>True</regionalWind>` written, 0 errors).
- **First-run migration & 5× `settings.feature`:** `first-fresh` (`pickle-ihrkhsvi`) wrote `<regionalWind>True</regionalWind>`, `first-existing` (`pickle-71v88g9j`) wrote `<regionalWind>False</regionalWind>`, `first-unknown` (`pickle-cf8h9_z_`) left the settings file absent. Five consecutive fresh launches of `core-fresh/settings.feature` (`pickle-pqelql8o`, `pickle-zln4vd23`, `pickle-iydt3u37`, `pickle-mbzw1fxz`, `pickle-lu8wfdat`) passed **5/5** with 0 intermittent failures.
- **Core full regression & migrated Weather tab:** 11/11 Core suite (`pickle-63_u5943`), `season-notices` 3/4 with 1 expected skip (`pickle-xittio36`), `wind-hook` 2/2 (`pickle-hzefl0nf`: multi-map `tile 53393 (1.0115) vs tile 0 (0.9577)` and world-switch `tile 0 (1.0109)`), `wind-direction` 3/3 (`pickle-q9hb32tg`), `wind-cost` 1/1 (`pickle-jkv4b5ob`: 0 B allocated across all 24 batches; ~4.6 ns/call off, ~52 ns/call at 10% and 30%), `@weather-fixtures,@wider-presets` 2/2 (`pickle-5rdjqncq`, after fixing `ApplyStudyPreset` from `pickle-xune1wc3`), and `core-migrated/weather-tab` 1/1 (`pickle-4mikfn6m`).
- **Override-pinned wind features (Gate D carried item):** `wind-trial` 1/1 (`pickle-bcpvp1l1`, after fixing pin order from `pickle-0uz87mri`), `wind-survey` 3/3 (`pickle-lcemogr6`), `ao/wind-atmosphere` 1/1 (`pickle-4tz66cfn`), `@wind-10e-balance` 1/1 (`pickle-5_v12utt`), `dbh/@wind-10e-dbh` 1/1 (`pickle-3v2vm02s`), and `vfepower/@wind-10e-vfe` 1/1 (`pickle-wpqclb6k`).
- **Independent `ConsumerSmoke` (Gate D carried item):** `consumer-present` 1/1 (`pickle-1cnzgapr`) and `consumer-absent` 1/1 (`pickle-ws7vhxxt`) passed with both v1 `OptionalClimate` and `OptionalWind`.
- **§8 Settlement parity (including Planetsmith - Settlements Addon `3856908241`):** All 8 launches (`pickle-0ce8qsr9`, `u7qocc06`, `0_p627ie`, `5age65v5`, `sfq9bo31`, `vx1roxlh`, `nm89fpxw`, `v35itv6s`) and all 5 `compare_parity.py` comparisons passed **100% bit-for-bit** across Core, Location Matters (default and zeroed `TemperateForest`), and Planetsmith - Settlements Addon 1.0.1 (`npc=94/95/101`, `dayNightChange=1.046`, Regional Wind ON).
- **§8 Save lifecycle & live missing-inputs warning:**
  - `legacy-core` (`pickle-q73lxc6w`) → `legacy-continue` (`pickle-v46vggw8`): neutral modifiers and `TryGetWind` (`HasRegionalInputs == false`), and the one-time warning `[Planetsmith Local Weather] Regional wind has no inputs for surface tile 0: Planetsmith climate cache not valid.` fired **exactly once** in `stdout.log`, 0 errors.
  - `perf-absent` (`pickle-ulq4cp66`) → `add-to-save` (`pickle-iw1n2z75`): `rain=True, fog=True, temperature=True, windActive=True` across all 3 maps before and after reload.
  - `removal-present` (`pickle-q1y39cri`) → `removal-absent` (`pickle-k5hy55mp`): save XML `local-weather-removal.rws` references `iamkifojp.planetsmithlocalweather` ONLY in `<modIds>` (zero custom components or saved wind state); continuation passed with 0 errors.
  - `lm-present` (`pickle-jyzpuubb`) → `lm-absent` (`pickle-jatgvogw`) and `odyssey-fresh` (`pickle-0mg2rruf`, orbit & pocket wind neutral with **0** missing-inputs warnings) → `odyssey-absent` (`pickle-d_mox0va`): all passed with 0 errors.
- **§8 DLC matrix (fresh profiles, Regional Wind ON):** Odyssey 5/5 (`pickle-8_i6o223`), Anomaly 2/2 (`pickle-3mqtv4fn`), All 5 DLCs 3/3 (`pickle-bi896bc8`), Royalty-only 3/3 (`pickle-5sved7zc`), Ideology-only 3/3 (`pickle-k9jk2ug5`), Biotech-only 3/3 (`pickle-qax7qp5_`).
- **§8 Third-party compatibility & incompatible notices:** `incompat-ao` 1/1 (`pickle-mubvrbtt`), `incompat-seasonal` 1/1 (`pickle-viba62k4`), `core-fresh/incompatible-mods` 1/1 (`pickle-c8int8il`), `dbh` 5/5 (`pickle-1lmbl_q4`), `lm-dbh` 4/4 (`pickle-zl9_lds3`), `custom-pack` (Alpha Biomes + Weather Reimagined) 2/2 (`pickle-djxqfktf`), `pw` 1/2 with 1 expected skip (`pickle-924sxwh6`), `da` 1/2 with 1 expected skip (`pickle-tll92q9q`).

**Complete Pickle launch record (57 launches: 55 passed, 2 test-only failures fixed and re-verified).** All directories under `.local/wind/10g/pickle/`:
- Failed attempts (2): `pickle-xune1wc3` (`core-fresh/@weather-fixtures,@wider-presets`: `ApplyStudyPreset` expected pre-10f `WeatherCapabilities` without `Wind|RegionalWind`, fixed in `ReleaseMatrixSteps.cs`, rerun `pickle-5rdjqncq` passed 2/2); `pickle-0uz87mri` (`core-fresh/wind-trial.feature`: `WindTrialSteps.Measure` pinned `TileWindFactor.Strength = 0f` after sampling `control`, fixed in `WindTrialSteps.cs`, rerun `pickle-bcpvp1l1` passed 1/1).
- Passing launches (55): all 55 listed above exited 0 with 1 Local Weather init on every present profile (0 on absent/legacy-core/perf-absent) and 0 unexpected errors.

**Explicitly skipped runs (1-line reasons):**
- `wind-energy.feature` (`10d` / `@wind-monsoon`): untouched by 10f-1 override pin; Gate B measurements accepted and live parity covered by `wind-hook.feature`.
- `wind-ticks.feature`: Codex's 10e warmed whole-tick series already established repeat noise > 1% and Gate C deferred the whole-mod 1% target; 10g re-verified direct hook ns/call and 0 B allocation via `wind-cost.feature`.
- `@weather-matrix` (R1b) & `survival-paired.feature` (R3b): `WindSpeedPatch` does not touch `CurrentWeatherCommonality` or `OffsetFromSunCycle`; live odds, tropical separation, and hourly farming were re-verified via `weather-odds`, `live-weather`, `landing-and-weather`, `daily-temperature`, `@weather-fixtures`, and `@wider-presets`.
- `@real-pointer` (`--mode watch`): takes over OS cursor; Terrain, Weather tab, and HUD readouts are covered by `landing-and-weather`, `terrain-weather-line`, and `weather-tab`.
- `Tilt the Planet!` (`3520836521`): not installed in Workshop on this Mac (previously verified bit-for-bit on 2.2.0 in Task 09; `WindSpeedPatch` does not touch `OffsetFromSunCycle`).
- Windows automated run: macOS arm64 only.

**Remaining gaps & next action.** Gaps carried forward: Windows automated run, `Tilt the Planet!` (uninstalled locally), whole-mod 1% tick target (deferred at R5/Gate C), offline battery shortfall model (unverified live; omitted from UI), 10e single-world DBH/VFE & 1/25 southern site & VFE Power 1.6 assembly on 1.7 (carried from Gate C), `docs/API.md` needing `TryGetWind` / `WindSample` / `WeatherCapabilities.Wind|RegionalWind` documentation, and Task 13 translations (Simplified Chinese and Japanese). **Next:** Claude reviews 10g evidence, updates `docs/API.md`, `docs/COMPATIBILITY.md`, and `docs/TEST_RESULTS.md`, and presents **Gate E (owner accepts Task 10)**.

<a id="review-of-10g"></a>
#### Review of 10g · accepted, ready for Gate E · 18 December 2026 · Claude

**Verdict.** The 10g evidence holds. Claude read all 57 `summary.json` files and the counts match the record: 55 passed, and the 2 failures were test assumptions, fixed and passed on rerun. The 3 skips are the expected ones (Dynamic Atmosphere and Predictable Weather scenarios that need the other mod, and the permanent-weather case). No passing run logged a Local Weather error. The warnings that matched an error search come from the two tests that break the weather and temperature hooks on purpose to check they switch off safely. The missing-inputs warning appears once in `legacy-continue` and not at all on the Odyssey orbit and pocket maps. Claude rebuilt the three Release projects (0 warnings) and reran the 13,810 offline checks and `weather_sanity.py`. All passed, and `git diff --check` is clean. 10g changed no `src/` code. The new `@wind-hook` scenario restores settings through the existing before and after hooks, so a failed step can't leave a profile changed.

**Test points fixed in this review.**
1. **The optional wind binding now reads real maps.** Before, the consumer test checked only the capability flags and a null map through `OptionalWind`. [ReleaseBenchmarkSteps](tests/ConsumerSmoke/ReleaseBenchmarkSteps.cs) now reads every map through it and requires the same factor as `TryGetWind`. On the old Core-only save it must read 1.
2. **The preset check no longer trusts the API's own input.** [ApplyStudyPreset](tests/Pickle.Steps/ReleaseMatrixSteps.cs) used to expect `RegionalWind` from `TileWindFactor.ActiveStrength`, the same value the API reads, so it could not catch a wrong flag. It now works it out from the saved wind choice, the strength, any test override and whether the hook is installed.

**Reruns after the fixes.** Release builds 0 warnings. Windowed, saves recopied from their source profiles first:
- [`legacy-continue`](.local/wind/10g/pickle/pickle-glszip2h/pickle-reports/summary.json) 1/1, missing-inputs warning exactly once;
- [`add-to-save`](.local/wind/10g/pickle/pickle-r7qwl4p6/pickle-reports/summary.json) 1/1, rain, fog, temperature and wind active;
- [`core-fresh` weather fixtures and wider presets](.local/wind/10g/pickle/pickle-07v9im91/pickle-reports/summary.json) 2/2, with `RegionalWind` expected and seen in 9 preset checks and absent in the 4 API-only ones.

No errors, and no leftover mod links. The consumer present and absent runs were not repeated because `OptionalClimate.cs` did not change.

**Documents.** [API](docs/API.md) now covers `TryGetWind`, `WindSample`, the `Wind` and `RegionalWind` flags, the timing table and the optional wind binding. [Compatibility](docs/COMPATIBILITY.md) and [test results](docs/TEST_RESULTS.md) record the 10g matrix, the Settlements Addon and VFE Power rows, the regional wind settings and the gaps below. The 10g changelog entry was shortened.

**Left open, for the owner at Gate E.**
- **Not yet accepted:** no Windows run, and Tilt the Planet! not rerun on Planetsmith 2.3.1 (not installed here; regional wind doesn't touch the solar offset).
- **Accepted at Gate C, still open:** the whole-mod 1% tick target, the battery shortfall model, one-world DBH and VFE Power, VFE Power's 1.6 assembly and 1 of 25 southern sites.
- **Watched:** the one-off `settings` failure from 10f (`pickle-rvn404t5`) didn't recur in 5 launches. Its cause is still unknown, and the new precondition will say more if it returns.
- **Push:** pushed after Gate E (see below).
- **Later tasks:** storms (Task 11), filters, then Simplified Chinese and Japanese (Task 13). Release stays on hold.

**Next.** Owner decides Gate E: accept Task 10 and the two new gaps above.

#### Gate E · accepted · 18 December 2026 · owner

**Task 10 accepted.** The owner accepted the [10g evidence and Claude's review](#review-of-10g). Task 10 is complete. Regional wind ships as built: presets Gentle 5%, Balanced 10%, Realistic 20%, Extreme 30%, on for new installations and off for existing ones until the player turns it on.

**Accepted deferrals.**
- **New at Gate E:** no Windows run of the Task 10 matrix, and Tilt the Planet! not rerun on Planetsmith 2.3.1 (not installed on the test Mac; regional wind doesn't touch the solar offset).
- **Carried from Gate C:** the whole-mod 1% tick target stays inconclusive; the battery shortfall model is not checked against the game and is not shown to players; DBH and VFE Power wind checked on one world, with VFE Power's 1.6 assembly; 1 of 25 wind sites southern.
- **Watched:** the one-off `settings` failure from 10f (`pickle-rvn404t5`), cause unknown. The precondition added in 10g reports the state if it returns.

**Pushed.** At the owner's request, `main` was pushed to `origin/main` at `2e6d1dd` on 18 December 2026, including the 10g, review and Gate E commits.

**Next.** Task 11 (storms) is the next task group, then filter support, then Task 13 translation. Release stays on hold.

### Wind roadmap review · 16 December 2026 · Claude

**Accepted by the owner on 16 December 2026.** Review of `402f9f6` against the code, Planetsmith 2.2.0 source, the installed Workshop mods and `779c008`. The [revised roadmap](#task-10-wind-roadmap) incorporates these points. The review below records the original findings.

**Owner direction.** In the owner's words:

> I think our mod should follow and enhance the general strength of the Planetsmith mod, bring out its underlying structure into the local tile. Try to avoid adding too much flavour details that does not match what is being simulated in the Planetsmith overlay on the World interface. That said, a local weather mod like ours need to make sure our wind and rain simulation is compelling, immersive and believable so players won't mind paying tick tax to run Planetsmith: Local Weather.

How this applies to wind:

- Every wind effect should trace back to something Planetsmith simulates and shows on its world overlay: the prevailing belts, the storm track, the terrain, coastlines and rain shadow. A player who reads the overlay should be able to predict what the colony gets.
- Drop departures that the overlay cannot explain, such as seasonal reversals, invented local wind names or gust behaviour that has no source. Live variation in 10c is acceptable only where it makes the prevailing pattern feel real. It must not become a separate story.
- Being believable is the bar the cost has to clear. A wind change that players cannot notice in turbine output, pump capacity or the Weather tab does not justify its tick cost. Measure both in 10e, and cut any part whose effect is not worth what it costs to run.

**Confirmed.**

- The 10b direction formula matches Planetsmith's `WindModel.EastTangent` and `PrevailingWind`. East = normalize(c × up), north = east × c, the vector points **toward** the destination, and it is zero at the poles.
- Aspct's guidance is already applied: `IsValid`, the saved tuning and `UNSET_SEASONAL_TEMPERATURE` in [TileClimateReader](src/Game/TileClimateReader.cs).
- 3,777 pure checks pass. There are no open PRs. `779c008` and `402f9f6` are not pushed.

**Required changes to the roadmap.**

1. **Keep within §1's limits.** §1 forbids extra planetary grids, new saved weather state and background world simulation. Compute exposure on demand for each tile shown (landing selection, pinned sites, colony maps), not for the whole planet. Use one pure tile function for both the landing forecast and the live map, so the two always agree. A tile without a map must give the same answer as the map later settled on it. Live departures in 10c must be a pure function of the tick passed to `BaseWindSpeedAt`, the map's tile and a fixed seed, so a reload repeats them without saving anything. §6 has been updated to match.
2. **Move the Atmosphere Overhaul check to 10b.** The installed Workshop build (3830470974) transpiles `WindManager.WindManagerTick` and reads map wind speed as its own ambient wind. It does not name `BaseWindSpeedAt`, so our change would flow into its airflow. A short read-only look in 10b is needed before 10c is designed. Use the public Workshop build and live behaviour only. §1 forbids the private project as a code source.
3. **Restore the 10a follow-up.** `779c008` said to test more sites and seeds before choosing settings. Do that before 10b–10d rely on the ±10% curve. The present evidence is two tiles and one seed.
4. **Set limits and measures first.** Before 10c, record (a) a cap on the total effect, such as annual turbine output within ±X % of vanilla at Balanced (the owner sets X, in the way temperature uses ≤1.05 °C); (b) the calm threshold, reliability bands and tolerances now in 10e; and (c) acceptance numbers for 10c and 10d.
5. **Gusts must reach the equipment.** Turbines and DBH pumps read wind every 250 ticks, and vanilla noise already makes gusts and lulls. 10c must say whether Local Weather adds variance or only shapes the existing noise. Drop any variation faster than the equipment can register.
6. **Count each barrier once.** Decide whether the continentality factor stays when 10d's directional exposure arrives. Both reward the coast. Prefer one model that derives from Planetsmith's structure.
7. **Use Planetsmith's own inputs and labels.** Add `PlanetsmithClimateCache.RainShadow` as an exposure input in 10b. Our "from X" compass label must equal Planetsmith's Terrain tab line (`WindMapMode.Describe`) on every tested tile, in both hemispheres and across belt boundaries. Planetsmith's code notes a past bug that reversed every wind.
8. **Limit the interface to what Aspct confirmed.** Use `WindModel.PrevailingWind` and `PlanetsmithClimateCache.StormTrack`. Compute east, belts and upwind sources ourselves, or ask Aspct before depending on `EastTangent`, `BeltAt`, `UpwindGraph` or `WindMapMode`. Confirm the `PrevailingWind` signature against the installed 2.2.1 DLL. This review read the 2.2.0 source.
9. **Keep VFE Power unverified until measured.** The roadmap states that Vanilla Furniture Expanded – Power reads the same map speed, without evidence. Keep it marked unverified until 10e.

**Resolution · 16 December 2026.** The owner selected ±10% for Balanced annual energy trials and fresh gameplay presets on, existing installations off until enabled, API-only off. The [revised 10a–10g sequence](#task-10-wind-roadmap) replaces the original proposal. Its trial criteria are subject to measurement. The original approval did not establish the safety of any gameplay effect.

## Task 11 · Storms and temperature incidents (Completed)

<a id="task-11-storm-roadmap"></a>
### Task 11 · Storm roadmap after Claude’s review · 18 December 2026 · Codex

**[Gate D approved](#gate-d-storms) · 11g-1 reviewed and revised · 19 December 2026.** [Claude’s record of the owner decisions](#task-11-review-and-owner-decisions) and the [approved storm list](#task-11-storm-list) govern scope. This replaces the first proposal at `e80a25d`. The [timing and outlook decisions](#storm-timing-decisions) are approved. Remaining implementation details are proposals. Claude checked the rebuild and the owner opened 11a. Test probes only.

**One release.** Include ordinary storms, winter weather, dry lightning, dust where available, settled spells, sky effects, typhoons behind a setting and Odyssey floodwater. Keep optional trials independently removable. If a required type cannot be explained by visible climate or cannot be implemented safely, withhold it and return the scope decision to the owner. Do not silently split the release. The [accepted limitations](#task-11-review-and-owner-decisions) cover hail, ice storms, freezing rain, föhn/chinook winds and landslides. No new terrain, debris physics or general building damage.

#### Start with what a player can recognize

Use these draft lines in 11b reports and the first tile preview. Each line needs a visible explanation and a testable local difference. Show only supported variants. Validate the map labels, signs, units, seasons and thresholds before using them. Exposure means the prevailing wind arrives across water. The track places the circulation belts. Neither indicates a moving storm by itself.

| Site | Candidate Planetsmith evidence | Draft Weather tab line | What to verify |
|---|---|---|---|
| 1 · Afternoon thunderstorms | Warm season, humid climate, low aridity stress and local heating | “Hot, humid afternoons often end in thunder and a quick clearing.” | Rainy thunder starts by local hour, brief contrast and clearing. Test optional evening squall lines at 4b in summer, where a continental interior has warmth and moisture. |
| 2 · Rainy season | Tuned monsoon share, coastal influence and seasonal land–sea contrast | “Moist winds bring long spells of rain in the wet season.” | Southern river coast. Distinguish bursts from steady mist and rain. Require evidence for a separate stalled-front label. Test torrential rain and both flood paths. |
| 3 · Grey, windy rain from the sea | Bent westerlies, upwind sea and coastal exposure | “Sea winds bring grey, rainy spells here, with stronger gales in winter.” | Gradual grey onset, lingering rain and recovery. Verify winter wind before claiming gales. |
| 4a · Snowy windward coasts | Cold seasonal temperatures, wind from open water, coastal anomaly | “Cold winds crossing the sea bring repeated snow showers.” | Gentle and hard snow bands. Withhold sea-effect attribution if open water cannot be established. |
| 4b · Cold continental blizzards | Continentality, winter minimum, track and regional thermal contrast | “Inland winters bring sustained heavy snow, sometimes turning to blizzards.” | SnowGentle → SnowHard → eligible Odyssey Blizzard. Omit the blizzard clause on Core. Measure accumulation and travel restrictions. |
| 5 · Dry thunderstorms | Hot inland climate, aridity, rain shadow and seasonal dryness | “Lightning near the end of the dry season can start fires before rain arrives.” | Actual dry strikes, ignitions, fire relief and worst losses. Dryness alone cannot guarantee lightning. |
| 6 · Dust storms | Arid desert, dry upwind terrain and belt exposure | “Strong winds can sweep dust across this desert.” | Odyssey Sandstorm eligibility, visibility and duration. No dust forecast on Core. |
| 7 · Typhoons / hurricanes | Warm ocean source, local late summer, bent trades, exposed east-facing coast and inland attenuation | “Late-summer typhoons can bring bands of heavy rain and severe winds to this coast.” | River mouth, warning, bands, core, recovery, inland weakening, water rise and optional tornado trial. |
| 8 · Settled weather | Sheltered interior, dry belt and weak regional contrast | “Shelter favours long clear spells when turbines may slow down.” | Clear run lengths and turbine lulls. Omit the power claim if unmeasured or disabled. |

**Sites and controls.** Nine colonies on one development world and the same nine roles on one untouched confirmation world, 18 total. Put at least three roles per world in the south, including 2. Require rivers at 2 and 7. Reuse the cold river at 4b for snowmelt where feasible. Fix site-selection rules before tuning. Record all nine expected outcomes at every site by season and DLC, distinguishing impossible, unlikely and coexisting types. Assert absence only where excluded. A rare vanilla draw is not evidence that a Local Weather episode occurred. Use read-only tile samples for distance, boundary and scale checks. Reuse saves across profiles. Keep §8 compatibility and lifecycle checks distinct from calibration sites.

Load Planetsmith - Settlements Addon 1.0.1 (3856908241) in Task 11 profiles, including matched controls. Keep explicit addon-absent parity comparisons at the final gate. Use River and Shore overlays to locate candidates, never NPC placement to assign weather. Include a visited settlement map. No simulation on unloaded settlements. Compare Planetsmith without Local Weather, API-only, 10g behaviour with storms off and each trial. Record versions, seeds, coordinates, settings, observed hours, event counts and uncertainty. Start with §8’s 60-day smoke, then repeat seeds/years on those sites for unresolved effects. Separate forced, incident and opening periods. A deliberately staged rare event tests mechanics only.

#### Work units and owner decisions

One lead writes at a time on `main` under §9. The reviewer checks the scoped commit, evidence and gaps. Keep experiments in tests or dormant behind explicit trial switches. Never use a reference project as a workspace. Each gate records the owner’s choices before dependent work.

| ID | Lead → reviewer | Deliverable |
|---|---|---|
| Before 11a | Claude → owner | Short check against the 11 decisions, timing and outlook follow-up and nine roles. Discuss unresolved choices and stop. |
| 11a-1 | Codex → Claude | First deliver the selection/duration hook and Predictable Weather verdict. Then audit eligibility, climate sources, sky, hazards, sea flooding and SeasonalFlooding. |
| 11a-2 | Claude → Codex | Implement both approved incompatibilities, Dynamic Atmosphere and Predictable Weather. Verify metadata, warnings and docs together. |
| 11a-3 | Antigravity → Codex | Establish nine development fixtures, reserve the confirmation world and capture baselines. Accepted. |
| 11a-4 | Codex → Claude | [Offline temperature redesign](#incident-work-plan) measured on nine development sites. [Incident results](#incident-results) and [round 2](#contrast-results) [reviewed](#review-of-round-2). Owner chose distribution A and [proportional strength](#proportional-strength). [Decisions](#temperature-decisions) and [completed review](#gate-a-review). Gate A approved on 18 December 2026. |
| 11b | Codex → Antigravity | [Trial](#regions-review) [reviewed by Antigravity](#gate-b-review). Climate classification, contrast trials, map-free storm query contract and nine plain-language previews. Gate B approved on 18 December 2026. |
| 11c | Claude → Codex | Prototype shared schedule, eligibility and duration on sites 1 and 8. Demonstrate interruption, reload and two-map agreement before extending. |
| 11d | Codex → Claude | **Accepted · 18 December 2026 · [Gate C approved](#gate-c-approved).** [Offline checkpoint](#ordinary-checkpoint) · [Live trial and rain range](#ordinary-live) · [Revised rain bars](#rain-bars-review) · [Seasonal storm balance](#storm-season-review). [Reviewed by Claude](#storm-season-results). [Owner approved a retune](#storm-retune-decision) · [Retune ready for Claude](#storm-retune-review) · [Snow bars](#snow-bars-review) · [Re-reviewed by Claude](#storm-retune-results), [owner set the autumn target](#autumn-storm-target) · [Autumn retune](#autumn-recheck), [target met](#autumn-results). Scope includes the calendar, climate and weather adapters, TileRain, RainEstimate, RainRange, Weather tab, Climograph and English text, climate and Pickle tests, storm docs, plan and changelog. Implement wet, frontal, winter, dry and dust sequences in trials. Compare wet mix separately. **Gate C** checks all ordinary roles, forecast and hazard balance. |
| 11e | Antigravity → Codex | **[Measured](#measured-11e) · [Five review findings addressed](#fixes-11e) · 19 December 2026.** Scope: `src/Climate/StormSchedule.cs`, `src/Climate/StormPresentation.cs`, `src/Game/ScheduledWeather.cs`, `src/Game/StormPresentationState.cs`, `src/Patches/WindSpeedPatch.cs`, `src/Patches/StormSkyPatch.cs`, `src/Bootstrap/LocalWeatherMod.cs`, `tests/Climate.Tests/`, `tests/Pickle.Steps/StormPresentationSteps.cs`, `Mod/Pickle/Features/storm-presentation.feature`, `docs/STORM_PRESENTATION.md`. Measure wind lulls, gales, equipment, sky colours and optional functional dimming independently. Repeat visual tests for 7 after 11g. |
| 11f | Claude → Antigravity | **[Measured](#flooding-11f) · [Reviewed](#review-11f) · [Gate D approved](#gate-d-storms) · 19 December 2026.** Scope: `StormFlood.cs`, `StormSchedule.cs`, `RiverFlood.cs`, `RiverFloodPatch.cs`, `StormStagePatch.cs`, `LocalWeatherMod.cs`, climate and Pickle flood tests, `docs/STORM_FLOODING.md`. Verify Odyssey torrential floodwater, then isolate the river-flood trial: regional season and episode-started floods. **Gate D** decides ordinary visuals, wind, flood season and the flood chance per storm type, subject to 7 confirmation. |
| 11g-1 | Codex → Claude | **[Reviewed and revised](#review-11g1) · 19 December.** Scope `src/Climate/{StormSchedule,TyphoonSchedule}.cs`, `src/Game/TileTyphoons.cs`, targeted climate and Pickle checks, docs. Typhoon pathways, schedule, tile outlook, warnings and save design. [Extend the season into autumn and test curved tracks reaching temperate east coasts](#storm-retune-decision). Review any persistent state before writing it. |
| 11g-2 | Claude → Antigravity | **[Measured](#typhoons-11g2) · [Gate E approved](#gate-e-storms) · [Reviewed](#review-11g2) · [Fixed](#fixes-11g2) · 19 December 2026.** Local typhoon stages, Odyssey gravship and flood behaviour, then separate vanilla tornado trial. **Gate E** decides save design, cyclone presentation, river timing and tornado inclusion. |
| 11g-3 | Antigravity → Claude | **[Measured](#hazards-11g3) · [Reviewed](#review-11g3) · [Fixed](#fixes-11g3) · [Accepted](#close-11g3) · [1–10 typhoon tornadoes](#typhoon-count-11g3) · 19 December 2026.** Two-type dormant tornado system (Typhoon spin-ups + Mid-latitude supercells) with 6 review fixes, visual scaling screenshots, direct-hit wall calibration, and 6-group combined hazards matrix. Review fixes 1–7 passed (pickle-yjvq39g7, pickle-zvu0rnj_). **Closed**, accepted by the owner. |
| 11h | Antigravity → Codex | **[Whiskers settled & tuning frozen at `8abd203`](#freeze-11h) · [Held-out confirmation complete](#confirm-11h) · 19 December 2026.** All 5 final windowed runs passed (`0` Gate A misses, `0` reload/parity diffs; honest role zeros & `4a` DLC biome difference recorded in [docs/HOLDOUT_CONFIRMATION.md](docs/HOLDOUT_CONFIRMATION.md)). [Review](#review-11h) and [corrections](#fixes-11h) complete. [Gate F approved](#gate-f-storms) by the owner. 11i-1 authorized. |
| 11i-1 | Claude → Codex | **[Built and checked](#integration-11i1) · 19 December 2026. [Reviewed](#review-11i1) · [Corrections verified](#recheck-11i1).** Integrate approved runtime paths, independent settings with the [Gate D defaults](#gate-d-storms), migration, API, diagnostics, consumer tests, removal warnings, Workshop wording and the [weather technology hooks](#weather-technology-hooks). |
| 11i-2 | Codex → Antigravity | **[Reviewed and fixed at `f08410b`](#review-11i2) · 20 December 2026.** Complete Weather tab, climograph with [rain and snow bars](#snow-bars-review) and [temperature whiskers](#temperature-whiskers), comparison, warnings with the [typhoon signs and countdown alert](#typhoon-alert) and keyed English from the 11b explanations. Build the tab in [sections that can be hidden](#weather-technology-hooks). Live UI confirmation deferred post-Task 13. |
| 11j | Antigravity → Claude | **[Offline audit complete](#audit-11j) · 20 December 2026.** Zero game launches per [deferred confirmation](#deferred-confirmation). Audited code, 25 final passing Pickle summaries, English claims, docs, XML keys and all 5 Release builds. [Reviewed](#review-11j) and [corrected](#fixes-11j) by Claude. **[Gates G and H approved](#gate-h-storms).** Filters and Task 13 still follow. |

#### 11a · Answer the interception question first

1. **Can a scheduled stage choose an eligible weather and duration without fighting the game?** Trace the installed 1.7 opening, expiry, chooser, transition, duration draw and save paths. Identify where an episode can take over and yield cleanly without changing shared Defs, adding random draws or recursively reading patched odds. Verify that the scheduled onset can interrupt ordinary weather with a normal transition, even when the storm is shorter than the remaining weather. Test the current map and tick, initial generation thread, landing mid-event, settings changes, other Harmony owners and fail-closed fallback. Present call order and a measured timing error before selecting a hook. No shipping hook in 11a.
2. **Predictable Weather.** The [earlier live results](#task-11-predictable-evidence) found 7.49–8.39 days of delay at the default forecast length. The queue and reload check confirmed a conflict. The owner declared Predictable Weather incompatible on 18 December 2026. No adapter project. Dynamic Atmosphere is already decided incompatible. In 11a-2 update `Mod/About/About.xml`, `src/Bootstrap/IncompatibleMods.cs`, keyed reasons, `docs/COMPATIBILITY.md` and affected profile expectations. Verify `astryl.DynamicAtmosphere` (3808191148), notice and clean controls with `incompatible-mods`.
3. **Audit table.** For every listed weather record Core/DLC identity, actual biome and mutator eligibility, repeat limits, temperature, opening restrictions, fire relief, drought, rain lockouts, Anomaly and forced conditions. Verify ocean values, open-water evidence, saved precision and tile scale. Trace sky composition, tornado motion and damage, shuttles and gravships. Verify whether TorrentialRain spreads water from sea, river and lake separately. Check SeasonalFlooding’s river, temperature and season tests against the affected map and a different selected world tile. Record unknowns before making UI claims.
4. **[Gate A metrics · owner decisions · 18 December 2026](#storm-gate-a).** At Balanced compare the long-run annual shares with the Weather tab, separately for rain at each site and frozen time at cold sites 4a and 4b. Both tolerances are **±5 percentage points inclusive**. A 15% estimate passes at 10–20%. No intermediate review threshold or individual-year quota. Count ordinary and scheduled time together. Use the [measurement protocol](docs/STORM_AUDIT.md#gate-a-measurement-proposal) and also report unfiltered play, §8 absent-control balance and change from 10g. This supersedes the two-point target for Task 11 only.

<a id="incident-work-plan"></a>
#### Temperature incidents within Task 11 · 18 December 2026

Keep [the owner's scope](#temperature-incidents-scope). Incident strength belongs to the tile. The storm schedule never starts, delays or strengthens an incident. These assignments extend the rows above and follow the same lead and reviewer unless specified.

- **11a-4 · Codex → Claude.** Replace the discarded taper in a new offline comparison. Keep the old trial reproducible. Use `tests/ReleaseChecks/temperature_extremes.py`, its tests, the [replay brief](docs/TEMPERATURE_EXTREMES.md#gate-a-replay) and local captures. Claude independently checks eligibility, controls, the weakest coast and the largest stacked drop. Return the proposed margin and any misses to the owner before 11b. No runtime edits or confirmation samples.
- **11b · Codex → Antigravity.** Specify a pure tile query with three signed full-strength offsets and explicit unavailability. Reproduce approved cases in game-free tests. Check saved precision, wind fallback, both hemispheres and missing inputs. Draft ordinary and conditional bands in player units for the nine previews. Explain climate drivers without predicting dates or quest outcomes.
- **11c–11g-2 · Claude → Codex for 11c.** Trace all readers of `AggregateTemperatureOffset` and parent conditions before choosing a hook. Build a test-only way to exercise approved offsets with real ramps. Prove a cold crossing changes stage eligibility while the clock advances. Keep focused overlap cases in each storm trial. If a map cannot be identified reliably, resolve that before integration.
- **11g-3 · Antigravity → Claude.** Run the [combination matrix](#temperature-incidents-review) on development worlds with ordinary storms and typhoons available. Include allowed cold snap plus volcanic winter, protected weather, rain vetoes, sky, fire and untouched temperature sources. Separate naturally legal cases from forced probes. Compare individual and combined effects against matched controls, including actual weather, temperature, power and prepared versus unprepared losses. Record worst cases and owner decisions before 11h.
- **11h · Antigravity → Codex.** Freeze once. Repeat the approved incident metrics on the nine held-out roles with the trial harness. Report misses and unavailable cases before Gate F. Preserve the holdout rules below.
- **11i-1 · Claude → Codex.** Integrate the reviewed hook and independent incident setting. Scale each supported def's own ramp once, including quest starts. Preserve other contributions, sky, animal effects, letters and duration. Check opt-out, API-only, absent, missing fields, unsupported maps, world switches, two maps, reload mid-ramp and warmed cost. Cache by world and tile on demand without save data.
- **11i-2 · Codex → Antigravity.** Compare the Weather tab, pins and tooltips with measured ordinary and conditional ranges before landing and after loading. Check unit conversion, settings, missing estimates and rounding. Explain standalone possibilities without promising a maximum under stacking. Leave quests out.
- **11j · Antigravity → Claude.** Include live incident, quest, stack and stage checks in the targeted candidate checks, where Task 11 changed them. Compare against the trial and record gaps for Gate H.

#### 11b · Explain the region before scheduling events

Begin with belt position, thermal suitability, moisture, exposure and local season. Compare elevation-corrected temperature and moisture contrast at one, 3, 6 and 12 normal tile widths and broad angular sectors over continents, oceans and polar regions. Bound samples, handle poles, seams, partial worlds and missing data. Avoid counting the existing monsoon rain factor twice. A pressure proxy may amplify measured differences. No independent noise, moving pressure window or previous-weather persistence model.

Flatten differences and the contrast term must vanish. Remove required inputs and the dependent classification must become unavailable. Change only the scheduling seed on identical fields and no new region becomes storm-prone. Check hemispheres, neighbouring sites, saved-precision track and straight fallback, first save, reload, map order and world switching. Keep the simplest model that survives these checks and can be explained from visible overlays.

**Proposed API.** Specify an additive v1 capability and map-free `TryGetStormClimate(tile, out sample)` for filters. Return stable type flags, availability, local seasonal windows and explanation codes. Distinguish climate potential, installed support and active effects. Keep dated episode windows in a separate query. Never return a guaranteed strike, flood or realized probability. Share the calculation with preview, diagnostics and live maps. Preserve existing v1 meanings, API-only observations and neutral modifiers. Benchmark bulk tile filtering separately from single-tile inspection. Avoid strings, per-tile year simulations, retained world references and unbounded sampling. Prove present/absent and older-consumer behaviour.

#### 11c–11d · One regional schedule, local eligibility

**Proposed schedule contract.** Every forecast or loaded map must reconstruct the same episode without replaying weather history.

1. Use stable coarse source regions with a common reference longitude for local dates. Derive a bounded set of candidate windows from world seed, region, absolute date and slot using a stable hash independent of game RNG. Make the windows dense enough that climate, not the number of slots, limits how often a storm type can happen. No cooldown between episodes of any type ([owner decision](#storm-no-cooldown-decision)). Use saved-precision Planetsmith fields and seasonal phase at the source to gate candidates. A seed can choose timing only within supported climates. Freeze type, footprint, start, end, stage order and stage durations for each candidate at its reference date. Use a shared canonical source for cross-border events. Check adjacent regions and enough preceding dates for the maximum span, including year rollover.
2. Resolve overlaps deterministically before applying a map’s conditions. Trial typhoon priority, then stronger supported episodes, with a stable ID tie-break. Keep that decision fixed for the overlap. Test nearby colonies across a boundary, opposite map load orders and unloaded intervals. Cache the immutable calculation per episode, reconstruct on demand after load, invalidate on world/settings change and measure actual lookup cost. Use absolute ticks for stage boundaries. No saved ordinary episode, random draw per tick or calendar drift from interruptions.
3. **Local timing · owner approved.** Begin on schedule, interrupting ordinary unprotected weather through a normal transition. Never truncate weather merely because a setting was toggled. Yield immediately to forced conditions and suppress conflicting local effects. Respect tutorial, opening rules, temperature, drought, DLC vetoes, orbit and pockets. Follow the [approved wet-stage trial and hybrid temperature direction](#storm-gate-a). Keep the regional clock running. When the restriction clears, recheck eligibility and join the remaining part of the current stage. The vanilla repeat ban (no non-repeatable weather twice in a row) applies to ordinary draws only. If the current weather is already the stage's weather, continue it as part of the stage rather than skipping the storm. Skip elapsed stages and expired episodes. Outside episodes preserve 10g weather odds, draws and durations.
4. **Wet-mix trial.** For eligible ordinary rain R and rainy thunder T and positive factor F, compare T′ = (R + T) × F × T / (R + F × T), R′ = R + T − T′ against unchanged weights in replay. Use as a candidate for planning the wet sequence only where both weights are known safely. Leave missing or zero choices alone. Test FoggyRain separately. No second live odds read assumed, no compounding inter-episode multiplier. Combined weight alone does not preserve wet hours. Keep snow independent and never create a missing DLC weather.
5. **Evidence.** Compare ordinary roles separately before combining. Measure stage timing, missed stages, run lengths, dark daylight, longest dry spell, wet and frozen hours, dry lightning, actual ignitions and fire relief. Recalibrate `RainEstimate` for scheduled intervals plus ordinary draws. Distinguish a typical year from a dated outlook. Prove no episode side effects from opening the tab, calling the API, toggling maps or reloading. Include dual colonies, interruptions longer than the event and a live return to vanilla selection.

#### 11e–11f · Presentation, wind and water

**Wind and light.** Measure weather-only wind first. Rain, FoggyRain and RainyThunderstorm all have factor 1.5 in the inspected Core defs. Trial extra lulls and gusts separately, preserving Task 10 bounds unless explicitly revised, wind sources, minima and turbine caps. Compare seasonal energy, longest low-output spell, battery depletion, DBH and VFE Power. Check the southern roles directly.

Trial map-local colour and overlay blends through onset, peak and clearing. Compare identical camera, weather and hour under 10g, colour only and optional functional dimming. Preserve normal lightning and other sky effects. Require unchanged sky glow, solar output and crop light for colour only. Check actual dimming separately for solar, crops, darkness and batteries. Test day/night, indoors, snow glare, game speed, eclipse, Anomaly, map switching and frame cost. Provide visual off. Owner identifies families and vanilla controls in shuffled, unlabelled clips using the same fixtures. Record mistaken identities and readability. No staged clear-map darkening based solely on risk.

**Odyssey flooding.** At 2 and 7 compare eligible TorrentialRain with ordinary rain, holding the river incident out. Observe water source, spread, pawn movement and recession, including after reload. Verify sea contribution separately before calling it coastal flooding. Do not promise a surge from tide or wind. Core has no flooding. Use only the game’s flood terrains and water rules.

**Separate SeasonalFlooding trial.** Two parts, [owner decision](#storm-flood-trigger-decision). First, a regional season gate on the incident’s target map in place of spring only, preserving river, temperature, storyteller, cooldown and unrelated vetoes. Second, a serious rain episode (rainy-season peak, typhoon core and other heavy-rain stages approved at Gate C) may start the game’s own river flood once on an eligible river map, decided with the episode from its seed and climate, never by a game random draw or per tick. Keep the river and −7 °C checks, which a started incident would otherwise skip. No refire gap: the only limit is no new river flood while one is still active on the map ([owner decision](#storm-no-cooldown-decision)). The storyteller’s own random river floods keep the vanilla 40-day refire. Test spring snowmelt, southern monsoon, typhoon and out-of-season controls, changing the selected world tile independently. Measure incident counts, overlap with torrential water, worst inundation and recovery. If unsafe, retain natural torrential flooding alone. Reserve the wading-through-floodwater Workshop scene for `showcase-capture` later.

<a id="storm-11-cyclones"></a>
#### 11g · Typhoons and hurricanes

Follow the [16 December direction](#storm-owner-hurricanes). Establish warm ocean support and a seasonally suitable source before rolling. Trace a typical westward, poleward and eastward path from the belts. Use cross-track distance for strength, along-track distance for staggered arrival and continentality for weakening. Test near misses, islands, seams and year rollover. Derive warning, outer bands, core, optional eye near centre, rear bands and recovery on demand. No moving world-map object. Check dated outlook, arrival, departure, return and a second map. Compare Odyssey chasing and avoidance against a matched landing. Measure rain relief, losses, grounding and actual incremental energy with turbine saturation at 1.5.

**Save contract.** Try stateless reconstruction first, including a repeatable outlook instead of repeated letters. Separate storm identity from one-time effects. Test saving just before and after warnings, tornado creation, map departure and reload. If necessary, propose a versioned per-save record limited to event ID, affected map identity, issued effects and expiry. Review cleanup and migration before persistence. No state for ordinary storms or saves with typhoons never enabled. The setting tooltip and Workshop text must warn that enabling typhoons can make mid-save removal unsafe. Ensure disabled-mode removal on copies, including previously enabled saves. If switching off cannot safely clear references, stop for an owner decision before claiming safe removal.

**Tornado trial only.** Compare the same exposed core with and without the game’s Tornado. Require a veto on spawning **and every movement step** over mountain rock or under overhead mountain roof. Check swept paths, boundaries, reload and end of core. If vanilla movement cannot be constrained safely, reject the trial. No tornado outside the typhoon. Measure building HP, injuries, repair time, worst losses and duplicate spawns. The vanilla damage precedent does not authorize general structural damage.

#### 11h–11j · Release evidence

Freeze parameters before confirmation. Report per-role misses and sample sizes, including zeros, rather than averaging away failures. Retuning consumes the holdout. Record that fact before asking for further confirmation. Show typical seasons, supported variants, reasons and active windows separately in the Weather tab, pinned comparison and climograph. Verify filters can consume flags without map creation. Check settings migration, disabled behaviour, old saves, warnings, UI at 100/125/150% and English before translation.

**Pickle plan.** Before every windowed batch state selected and skipped runs with reasons. Offline classification skips game launches until validating captured inputs. Use focused runs in development.

| Work | Existing regressions and new evidence |
|---|---|
| 11a–b | `incompatible-mods`, `neighbour-mods`, `tile-climate`, `wind-survey`, `wind-direction`, `wet-world-monsoon` plus hook, queue and fixture probes |
| 11c–d | `weather-odds`, `live-weather`, `anomaly-rain`, `daily-temperature` plus deterministic schedule, local bypass, wet/frozen and fire cases |
| 11e–g | `wind-hook`, `wind-energy`, `wind-balance-10e`, `wind-cost`, save/DLC rows of `release-matrix` plus light, flood, gravship, tornado and 11g-3 combination checks |
| 11h–i | `settings`, `landing-and-weather`, `weather-tab`, `season-notices`, consumer, holdout, temperature incidents and selected integration reruns |

At 11j run Release builds and targeted checks of the subsystems Task 11 changed. Choose them from §8 and [10g coverage](#10g-regression-gate), and run the full matrix only if the owner asks for it. Inspect process results, reports and logs. Record skips, failures, targeted reruns, unresolved gaps and prior wind deferrals. Update this plan, CHANGELOG, API, compatibility and test documentation per §9. Release stays on hold.

<a id="task-11-review-and-owner-decisions"></a>
#### Review of the storm roadmap and owner decisions · 18 December 2026 · Claude

**Earlier task groups checked before review.** Task 10 complete and Gate E accepted. Local `main` level with `origin/main` at `e80a25d`. No open PRs, other branches or worktrees. Gate E deferrals stand as accepted. One earlier item was open: the 16 December note to revisit Dynamic Atmosphere when Task 11 starts. The owner decided it below.

**Kept from the roadmap.** Every regional signal must trace back to a Planetsmith field, and seed-only signals are forbidden. The 11b falsification checks. The wet-mix formula that keeps the combined Rain and RainyThunderstorm weight. No liquid-to-snow transfer and no invented DLC weathers. Colour-only sky kept separate from functional dimming, with solar parity. The owner's blind, shuffled clip test. The cyclone rules from the [16 December owner direction](#storm-owner-hurricanes). Optional pieces can be dropped one at a time. Building damage beyond the tornado trial below stays a paper design.

**Owner decisions.** Recorded by Claude from the owner's chat.

1. **One complete first release.** Task 11 is not split. Ordinary storms, snow and blizzards, dry thunderstorms, typhoons and the sky work ship together in the first release. This replaces the 1.0 / 1.1 / 1.2 split in §1. Release stays on hold until Task 11, filter support and Task 13 are done.
2. **Player experience first.** The roadmap is rebuilt from the storm list below. Each storm type must have a plain-words line for the Weather tab and site selection, from 11b onwards, not only at 11i. Any type that cannot be explained from overlays players can see is cut. Plan a storm-type query in the API now, for filter support.
3. **Tests sized to the storm list.** One test site per storm type, 9 sites. Each site also checks the others' absence, for example no blizzards at the desert site. Several sites go in the southern hemisphere, which also closes the Gate E gap of too few southern wind sites. The same 9 site types are repeated once on a fresh world withheld from tuning, 18 colonies in all. Measure only what feeds a storm type's visible result or a §8 guardrail.
4. **Storms are decided at the start.** When a storm episode begins, its type, length and the order of its weathers are fixed. They come from the world seed, the coarse region and the date, so nearby colonies share the storm, the Weather tab can forecast it, it costs one calculation per episode and nothing is saved. Between episodes, RimWorld chooses weather as now, with the existing seasonal odds. **§1 exception, approved:** during an episode Local Weather chooses the weather and its duration, which §1 gives to RimWorld. Forced weather, protected conditions, orbit and pocket maps still bypass. This replaces the "previous-weather bias" and "moving regional window" persistence trials in 11b and 11d. It should also remove the need for the wet-mix hook to see two weights at once; 11a-1 confirms this.
5. **Rain drift guardrail revised by the owner, 18 December 2026.** The long-run Balanced annual rainy-time share at each site must be within ±5 percentage points of the Weather tab, inclusive. Individual years may vary freely. Gate A applies the same ±5 percentage points to frozen time at cold sites.
6. **Typhoons and hurricanes are in.** They are part of the release, behind their own setting. **§1 exception, approved:** with that setting on, a typhoon may leave state in the save, so the mod is no longer safe to remove mid-save. With it off, removal stays safe. The setting's tooltip and the Workshop description must say so. Prefer the stateless design first, and use saved state only where it is needed.
7. **Tornadoes during typhoons, trial approved.** In Japan tornadoes spawn inside typhoons. Trial the game's own `Tornado` during a typhoon's core on exposed maps only. It must never enter or spawn over mountain rock or under overhead mountain roof, and it is never used outside a typhoon. Measure damage, the repair burden and the worst losses against the same typhoon without tornadoes. The owner decides at the cyclone gate. This narrows the roadmap's "spawning tornadoes are outside the approved prototype" line.
8. **Rival weather mods are declared incompatible rather than adapted.** **Dynamic Atmosphere** (`astryl.DynamicAtmosphere`, 3808191148) is now incompatible: it simulates its own atmosphere and moving hurricanes. Add it to `About.xml`, `IncompatibleMods` and [COMPATIBILITY](docs/COMPATIBILITY.md) in 11a, and rerun `incompatible-mods`. **Predictable Weather** picks weather a week ahead, so storm episodes and typhoon timing would lag. The owner declared it incompatible on 18 December after the 11a-1 reload probe.
9. **Accepted limitations.** Ice storms, freezing rain and hail are left out because RimWorld has no such weather; revisit if the game adds one. Föhn and chinook downslope winds are left out because Planetsmith barely models the downslope effect. **Landslides** are left out: the game has no landslide, the nearest mechanic is a cave-in under unsupported mined roof, a rain-caused cave-in would be a new and harsh damage source for mountain bases, and Planetsmith has no slope or soil data at map scale to trace it to.
10. **Flooding is in, with Odyssey.** Storms should bring water rising around pawns, not only rain falling. Use the game's own Odyssey flooding, never new terrain or water rules:
    - **Floodwater from torrential rain.** Odyssey's `TorrentialRain` spreads temporary floodwater (`ShallowFloodwater`, `MarshFlood` and the other `Flood`-tagged terrains) from bodies of water. The rainy season and typhoons use it, so flooding follows those storms. 11a-1 verified river and lake sources. Saltwater is excluded, so do not promise a storm surge.
    - **River floods in each region's flood season, trial.** Odyssey's `SeasonalFlooding` incident (`IncidentWorker_SeasonalFlooding`) only fires on maps with a river, at or above −7 °C, in spring or permanent summer, so it fits snowmelt rivers but not monsoon rivers. Trial letting it come in the region's own flood season: the rainy season, spring snowmelt in cold regions, and during a typhoon. **§1 exception, approved for the trial:** RimWorld owns incidents, and this steers one. The owner decides at a gate. Vanilla quirk to note: its season check reads the tile selected on the world map, not the colony's tile.
    - **Sites.** The rainy-season and typhoon test sites must have a river, so both kinds of flooding can be measured there. No extra site.
    - **Limitation.** Without Odyssey the game has no flooding, so Core-only players get none.
    - **Showcase.** A river colony flooding under a heavy storm, with pawns wading through floodwater, is a planned Workshop scene. Capture it later on `showcase-capture`.
11. **Planetsmith - Settlements Addon in the Task 11 test profiles.** The addon (3856908241, 1.0.1) places faction settlements on rivers, coasts and farmland and joins them with one road network, and its settlement parity with Local Weather already passed in 10g. Load it in the Task 11 profiles, since it is how many Planetsmith players will set up worlds. It does not pick our test sites: Local Weather only runs weather on loaded maps, never on faction settlements on the world map, and each test site is chosen by its storm type's climate. Its map mode and land classes (River, Shore) can help find river and coast sites. A faction settlement's map, when visited, gets local storms like any other map.

<a id="task-11-storm-list"></a>
**Storm list · owner approved.** These are the storm types the Weather tab names. Variants share their type's test site unless a site is listed. Odyssey weathers are used only when Odyssey is active and the weather is eligible there; 11a checks this.

| # | Storm type | Variants | Where players meet it | Game weathers | Test site |
|---|---|---|---|---|---|
| 1 | Afternoon thunderstorms | Inland squall lines, optional: an evening line of storms with a gust front | Hot, humid tropics; squall lines in warm continental interiors | RainyThunderstorm | Humid tropical site; squall lines at site 4b in summer |
| 2 | Rainy season | Monsoon (Singapore, South Asia) and the East Asian stalled front (Japan's tsuyu); flooding and river floods with Odyssey | Strong-monsoon coasts in the wet season; weeks of steady rain | Rain, FoggyRain, TorrentialRain (Odyssey) | Strong-monsoon coast with a river, southern hemisphere |
| 3 | Grey, windy rain from the sea | Winter gales: the winter-strength version, with the Task 10 wind | Middle-latitude windward coasts near the storm track | Rain, FoggyRain, Overcast and Windy (Odyssey) | Windward westerly coast; gales tested there in winter |
| 4a | Snowy windward coasts | Sea-effect snow (Japan's Sea of Japan side, the Great Lakes) | Cold-season wind blowing from open sea onto a cold coast | SnowGentle, SnowHard | Cold windward coast |
| 4b | Cold continental blizzards | Summer squall lines from type 1 are tested here | Cold continental interiors in winter | SnowGentle → SnowHard → Blizzard (Odyssey) | Cold continental interior |
| 5 | Dry thunderstorms | — | Hot dry interiors and the end of a dry season; lightning without rain, so a wildfire risk | DryThunderstorm | Hot dry interior |
| 6 | Dust storms | — | Deserts | Sandstorm (Odyssey only, eligibility to be checked) | Desert |
| 7 | Typhoons / hurricanes | Tornadoes in the core, trial only (decision 7); torrential rain and river floods with Odyssey (11a-1 ruled out sea-sourced floodwater) | Warm east-facing coasts in late summer | Warning, outer bands, core, recovery, from existing weathers | Warm east-facing coast with a river |
| 8 | Settled weather (not a storm) | — | Sheltered interiors and dry belts; long calm, clear spells with wind lulls | Clear | Sheltered interior |

**Original handoff to Codex (addressed below).** Codex rebuilds the [Task 11 roadmap](#task-11-storm-roadmap) around these decisions and the storm list, keeping the parts listed as kept, then hands it to Claude for a short check before the owner opens 11a. First actions:
- Restate the work units and gates against the 9 storm types.
- Give each type's Planetsmith inputs and its player-facing line.
- Specify the storm-episode schedule (what is fixed at the start, from which inputs) and the typhoon save-state design.
- Make the hook question and the Predictable Weather check the first deliverable of 11a-1.
- Add the flooding audit (sea flooding, `SeasonalFlooding` timing) to 11a-1 and the river-flood trial to the work units.

#### Task 11 roadmap rebuild · 18 December 2026 · Codex → Claude

**Planning only.** Replaced the original proposal with the [revised roadmap](#task-11-storm-roadmap) and aligned §1, §5 and §8. Prior tasks through 10g and 12c.1 remain accepted, including the Gate E deferrals. Started at `e4fe3cc` on main, matching the remote. Checked `git status -sb`, `git log -5 --oneline`, `git ls-remote origin refs/heads/main`, `gh pr list`, `gh run list --limit 3` and main check runs. No open PRs or listed checks. Two unrelated untracked files left untouched. Compared the existing odds patch, API, incompatibility list and prior Predictable Weather evidence. Verified section links, site and assignment rows and `git diff --check`. No builds or game runs for this plan change.

<a id="storm-timing-decisions"></a>
#### Owner follow-up · storm timing and outlook · 18 December 2026 · Codex

**Decisions.** Scheduled storms interrupt ordinary weather. A forced game condition takes priority for its entire duration. Apply the regional clock rule in 11c, including for permanent conditions. In 11a-1 and 11c verify Gray Pall active before onset, starting mid-storm, clearing during the event and outlasting it. Check both maps, including after reload. No competing storm sky, wind boost or new hazards on the affected map. Other maps remain on schedule.

**Weather tab.** Add advance notice of upcoming ordinary episodes in broad local time windows, for example “Thunderstorms expected tomorrow afternoon.” Keep seasonal climate separate. Avoid exact times and invented forecast error. For an affected colony show when an active condition blocks the forecast and refresh on clearance. Reserve letters for exceptional hazards such as typhoons. No forecast equipment or research. Verify window boundaries, local midnight, interruption, expiry and absence of routine letters in 11i-2.

**Evidence.** Checked installed RimWorld 1.7.5041 rev1065 Anomaly `GameConditions_Misc.xml` and `Weathers.xml`, and inspected `RimWorld.GameCondition_GrayPall`, `GameCondition_ForceWeather`, `GameCondition` and `WeatherDecider` via `ilspycmd -t`. Gray Pall’s game condition inherits forced weather. The decider queries all conditions affecting the map. The base condition returns no override. Planning only, `git diff --check` passed. No build or live tests.

**Next · Claude’s short check.** Verify all owner decisions survived the rewrite. Focus on regional timing versus local vetoes, typhoon removal after disabling, nine-site coverage and evidence for flood claims. Record any corrections for owner discussion. Do not start 11a without the owner’s go-ahead.

<a id="storm-flood-trigger-decision"></a>
#### Short check of the rebuild · owner decisions · 18 December 2026 · Claude

**Check.** Codex's rebuild (`a30b25c`, `a9236e1`) carries all eleven [owner decisions](#task-11-review-and-owner-decisions), the nine site roles and the [timing and outlook decisions](#storm-timing-decisions). Section links resolve. No open PRs. Earlier task groups have nothing open beyond the accepted Gate E deferrals.

**Owner decisions.**
1. **Our serious rain storms can always flood a river.** The storyteller is not reliable enough for this. A serious rain episode can start Odyssey's own river flood on a map with a river, without waiting for the storyteller. Which storm stages count, and the chance for each, are set at Gate C and Gate D. It is decided with the episode, from its seed and climate, with no game random draw. The game's river and temperature rules stay. The minimum gap first recorded here was replaced the same day by the [no-cooldown decision](#storm-no-cooldown-decision). This widens the §1 exception from steering the flood season to starting the event. Torrential rain floodwater stays as it is.
2. **Squall lines move to site 4b in summer.** Site 5 is dry and squall lines need moisture.

**Next.** The owner opens 11a. Codex leads 11a-1: the selection and duration hook and the Predictable Weather verdict first.

<a id="storm-no-cooldown-decision"></a>
#### No cooldowns for our storms · owner decision · 18 December 2026 · Claude

**Decision.** Our storms, rain patterns, floods and typhoons happen whenever the climate makes them likely, with no cooldown between them. A rainy-season coast can flood twice in a few weeks, as stalled fronts did in Chiba. Climate sets how often an event happens, and the chance for each storm type is tuned at Gates C and D.

**Why the 40-day rule was dropped.** `IncidentWorker.CanFireNow` enforces `minRefireDays` for every storyteller, Randy included; only forced incidents skip it. It is pacing for random events with no link to weather. A 40-day gap is two-thirds of a 60-day RimWorld year, far longer than real flood repeats.

**Limits that remain.**
- No new river flood while one is still active. Corrected in 11a-1. A `SeasonalFlood` schedules recession after a 240,000-tick spread period plus 240,000–360,000 ticks, roughly 8–10 days total, unless it ends early.
- A started flood bypasses the incident checks, so 11f keeps the river and −7 °C checks itself.
- The storyteller's own random river floods keep the vanilla rule.
- Vanilla's "no non-repeatable weather twice in a row" applies to ordinary draws only. An episode whose stage matches the current weather continues it instead of being skipped.
- The episode schedule must not cap frequency through a small number of candidate slots.

#### 11a opened · handoff · 18 December 2026 · Claude → Codex

**Owner go-ahead.** The owner opened 11a after the short check. Earlier task groups have nothing open beyond the accepted Gate E deferrals. No open PRs or other branches. `main` pushed with the rebuild, the check and the no-cooldown rule.

**Codex's first action, 11a-1.** No shipping code. First deliver:
1. The selection and duration hook: call order, where an episode can take over and yield, timing error measured.
2. The Predictable Weather verdict.

Then the audit table, including sea flooding, `SeasonalFlooding` timing and the no-cooldown rule. Hand to Claude for review.

#### 11a-1 · timing probe and Predictable Weather · 18 December 2026 · Codex

**In progress.** Checked §5, the odds, estimate and wind paths, Git and GitHub at `da11aeb`. Local and remote main matched, no open PRs or listed checks. Prerequisites accepted with the recorded deferrals. The owner set the Task 11 Balanced annual tolerance to ±5 percentage points per site, inclusive. §8 absent controls and Task 12b quadrum checks stay separate. No climate tuning or runtime changes.

**Timing.** Inspected installed 1.7.5041 rev1065 with ILSpy. Map generation calls StartInitialWeather. Game initialization prefers Clear for 10,000 ticks, otherwise a biome entry. Later maps choose current and previous weather, then draw duration and age. Leave generation alone and evaluate the current stage on the first eligible map tick. Map ticks conditions, then WeatherManager increments age and runs weather workers, then WeatherDecider tests age > effective duration. Normally StartNextWeather chooses through tutorial, forced weather or weighted odds, calls TransitionTo and draws duration. The game saves weather identities, age, duration and rain lockout.

**Candidate.** A map-scoped WeatherDeciderTick prefix at stage onset can call TransitionTo once, set duration to remaining ticks minus one and skip that call only. Leave expiry to the game. No Def edits, odds recursion or extra selection rolls. The [probe](tests/Pickle.Steps/StormTimingSteps.cs) interrupted a 10,000-tick Clear at tick 8 and yielded at 128 in both profiles, zero ticks of selection error. Workers see the change next tick. Rain intensity blends over 4,000 ticks, so this deliberately short test never reached full rain. It forces Rain for timing only. Safety and eligibility remain unproven.

**Incompatible by owner decision, 18 December 2026.** Implement the declaration with Dynamic Atmosphere in 11a-2. Predictable Weather prefixes the initial, chooser and next paths. When active it supplies queued weather and duration and saves the queue per map. An injected 6,000-tick Rain left all seven entries unchanged across reload. Calling StartNextWeather then resumed Clear for 66,563 ticks as originally queued. Combined with the earlier 7.49–8.39 day lag, keeping both forecasts aligned would require rewriting the queue. No metadata change yet.

**Checks.** `/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release` passed with zero warnings. Windowed `zsh .local/wind/10g/run.sh 'core-fresh|storm-timing.feature|1' 'pw|storm-timing.feature|0'` ran [the scenarios](Mod/Pickle/Features/storm-timing.feature) on local-weather-parity-beta, tile 33113, seed 5122. [Core](.local/wind/10g/pickle/pickle-bnai4rbz) passed one with the expected missing-mod skip. [Predictable Weather](.local/wind/10g/pickle/pickle-t7chmket) passed both. Both exited 0, no flakes or logged errors. Metadata and shutdown allocation warnings. No DLC, hazard, UI or full release matrix for this test-only experiment.

**Next within 11a-1.** Verify opening and mid-event landing, generation thread, settings, fallback and competing patches, two-map Gray Pall across reload, then the eligibility, climate, sky, hazards and flooding audit before Claude review. Gate A remains open.

<a id="storm-audit-handoff"></a>
#### 11a-1 · ready for Claude review · 18 December 2026 · Codex

**Decision and scope.** The owner declared Predictable Weather incompatible. Aligned the older Dynamic Atmosphere listing with its existing decision too. Updated [compatibility](docs/COMPATIBILITY.md), [audit and Gate A proposals](docs/STORM_AUDIT.md), [scenarios](Mod/Pickle/Features/storm-audit.feature), [test steps](tests/Pickle.Steps/StormAuditSteps.cs), plan and changelog. No runtime, Def or save changes. Prerequisite review above still applies. The original timing runs omitted the Settlements Addon. Repeated all timing checks with it.

**Findings.** Use a map-local decider boundary, leave initialization to RimWorld and join the remaining stage on eligibility. Initial generation ran on a worker. Later homes had their own ages. Background entry, API-only, competing Harmony owner, lockout and continuation passed. On two maps a permanent Gray Pall took priority before onset and mid-stage, transitioning in 595 and 600 ticks. Reacquired maps after both reloads. Resumed only the remaining time on clearance. With a second interruption held through expiry, the other map expired on time and nothing replayed. Test window only. Repeat with production effects and schedule in 11c.

**Site constraints.** Use the audit table for 11a-3. Ocean climate has seasonal air values but no verified ice-cover observation. TorrentialRain cannot seed from saltwater. Both river and lake controls spread. The river incident switched from eligible to ineligible by changing only selection from tile 45 (35.748°E 23.926°N) to 9 (17.902°W 47.347°N). Temperature floor inclusive at −7 °C. No storm cooldown, preserve the storyteller’s own 40-day rule. No unconstrained tornado. Sky, travel and damage paths inspected only. No full shoreline lifecycle, losses, visual comparison, flights, calibration or release matrix yet.

**Evidence.** Mac windowed 1.7.5041 rev1065, Pickle seed 5122, Balanced, local-weather-parity-beta 30%, 75×75. Harmony, Core, optional all five DLCs, Planetsmith 2.3.1, Settlements Addon 1.0.1, optional Predictable Weather (pw), RimLogging, Pickle, Local Weather. Primary tiles 33113 (8.838°E 24.658°N), 7251 (10.176°E 11.898°S), 2240 (20.461°W 17.037°N). Local profiles copy the corresponding 10g ModsConfig and windowed Prefs with the addon inserted after Planetsmith. Commands from repository root, using the 10g runner adapted to .local/11a and only the required Workshop links.

```sh
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore -p:UseSharedCompilation=false
/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release --no-restore -p:UseSharedCompilation=false
python3 weather_sanity.py
zsh .local/11a/run.sh 'all-dlcs|storm-audit.feature|0'
zsh .local/11a/run.sh 'core-fresh|storm-audit.feature|2'
zsh .local/11a/run.sh 'core-fresh|storm-timing.feature|1' 'pw|storm-timing.feature|0' 'all-dlcs|storm-timing.feature|1'
zsh .local/11a/run.sh 'core-fresh|live-weather.feature|0' 'core-fresh|weather-odds.feature|0' 'pw|neighbour-mods.feature|1'
```

- Release build clean. [13,810 offline passes](.local/11a/pure.log), [sanity](.local/11a/sanity.log) 15.29% baseline and 14.56% trial at 1,400 mm. Initial [all DLC](.local/11a/pickle/pickle-neym6ph_) and [Core](.local/11a/pickle/pickle-47o19mxy) failed on an ambiguous test callback. Renamed it and passed [all DLC](.local/11a/pickle/pickle-6hfx9qmo) and [Core](.local/11a/pickle/pickle-93d9il0s). Strengthened the probe to advance real ticks through both forced transitions and expiry.
- Final [all DLC audit](.local/11a/pickle/pickle-wprpyy59) 3 passed, [Core audit](.local/11a/pickle/pickle-rc8enfrv) 1 passed, 2 DLC skips. Timing [Core](.local/11a/pickle/pickle-id4xtbrt), [pw](.local/11a/pickle/pickle-owvf11i7) and [all DLC](.local/11a/pickle/pickle-539i8u79) 4 passed, 2 absent-pw skips. Zero ticks of selection error and the same seven saved queue entries.
- [Core live](.local/11a/pickle/pickle-i94m8n6r) 2 passed including settlement, camp and 17 lightning strikes. [Core odds](.local/11a/pickle/pickle-83s6f94n) 1 passed with intentional hook failure and recovery to vanilla odds. [pw neighbour](.local/11a/pickle/pickle-2fsaq6ja) 1 passed with Dynamic Atmosphere absent, 7.07–7.72 days of lag. Across eight final launches 12 passed, 5 expected skips, no flakes, exits 0. Reviewed summaries and logs. Metadata, small-map placement, ritual precept and shutdown warnings, no unexpected errors.

**Next.** Claude reviews both 11a-1 commits, then implements the two declarations and notice checks in 11a-2. Climate and wind survey regressions follow with fixtures in 11a-3 and classification in 11b. Gate A and release remain open.

<a id="review-of-11a-1"></a>
#### Review of 11a-1 · accepted with two items before Gate A · 18 December 2026 · Claude

**Scope.** `a044da4` and `db31124`, against the installed 1.7.5041 decompile in `.local/11a`, `pw.cs`, the eight final run logs and both step files. Steps build with zero warnings and 13,810 offline checks pass on rerun. Final runs: 12 passed, 5 expected skips, no errors or exceptions in the logs. The owner opened 11a-2 after this review.

**Confirmed.** Map tick order and the minus-one duration (age increments before the strict `>` test). Predictable Weather patches StartInitialWeather, ChooseNextWeather and StartNextWeather but not WeatherDeciderTick. TorrentialRainFlood excludes `Saltwater` bodies (logged: ocean `Saltwater` no flood, river and lake `Freshwater` one wet neighbour each). SeasonalFlood runs 240,000 ticks of spread plus start delay, then 240,000–360,000 held, so roughly 8–10 days. Gray Pall took over in 595 and 600 ticks. Selected tile 9 against river tile 45 reversed flood eligibility, −7 accepted and −7.01 rejected. Regional-clock joining is stateless: background landing, clearance after reload and an outlasted stage that never replays all passed. A continuing same-weather stage keeps its age.

**Before Gate A selects a hook (back to Codex).**
- **A. Early expiry and rejoining.** Vanilla quarters the effective duration for a large fire, unsuitable temperature and, with Anomaly, `BrightnessChanging`. The probe's join check vetoes the first two but not brightness. If the shipping prefix rejoins every eligible tick, vanilla would end the stage and the hook would restart it, repeatedly. State when the join check runs and whether a stage ended early by vanilla may rejoin, then probe one stage cut short.
- **B. Wet-mix confirmation.** Decision 4 says 11a-1 confirms the wet-mix hook no longer needs two weights at once. Not yet answered.

**Carried to 11c, not blocking.** The prefix skips the original decider call at onset, which appears unnecessary because age is 0 after TransitionTo; prefer a non-skipping prefix if equivalent. Interrupting mid-blend, including just after Gray Pall clears, discards the previous blend; compare visually. The competing-owner veto disables storms when any mod patches WeatherDeciderTick: cache it and list it as a known limitation. The shipping join check must include the tutorial veto the audit names.

**Corrected here.** The [weather mods survey](docs/WEATHER_MODS_SURVEY.md) still called Predictable Weather and Dynamic Atmosphere compatible; it now points to the 18 December decisions.

<a id="11a-2-incompatibilities"></a>
#### 11a-2 · Dynamic Atmosphere and Predictable Weather declared incompatible · passed · 18 December 2026 · Claude

**Done.** [About.xml](Mod/About/About.xml) lists `astryl.DynamicAtmosphere` and `Mlie.PredictableWeather` under `incompatibleWith`, and the description now lists all five incompatible mods with a reason each. [IncompatibleMods](src/Bootstrap/IncompatibleMods.cs) has both in its table with keyed reasons `LocalWeather_IncompatibleDynamicAtmosphere` and `LocalWeather_IncompatiblePredictableWeather`; the log warning now says "replace, stack on or delay". The [Pickle step](tests/Pickle.Steps/IncompatibleModsSteps.cs) expects both. [COMPATIBILITY](docs/COMPATIBILITY.md#incompatible-mods) no longer says the warning is pending. Comment corrected: the notice lists mods in installed-mod order, not load order. English only; translations follow at release. Gameplay unchanged.

**Checks.** Clean Release build of runtime and steps, zero warnings. 13,810 offline checks passed. Windowed Mac 1.7.5041 rev1065, Pickle seed 5122, Planetsmith 2.3.1 with Settlements Addon 1.0.1, `zsh .local/11a/run.sh` with Dynamic Atmosphere (3808191148) added to its links. New local profile `incompat-new` is the 11a `pw` profile with `astryl.dynamicatmosphere` before Predictable Weather.

- [Both mods](.local/11a/pickle/pickle-mqkffq15): one warning and one notice naming both, with each reason ([screenshot](.local/11a/pickle/pickle-mqkffq15/pickle-reports/screenshots/manual--incompatible-notice--step0.png)).
- [Predictable Weather alone](.local/11a/pickle/pickle-69ycv47o): one notice naming it. [Core control](.local/11a/pickle/pickle-onkymcjw): none.
- [Predictable Weather `neighbour-mods`](.local/11a/pickle/pickle-fg0k9pba): 1 passed, 1 expected skip, with the notice present at launch. Lag 8.19 days.
- Four launches, all 1/1 or with the expected skip, exit 0, no flakes, no logged errors.

**Skipped and why.** Atmosphere Overhaul and Seasonal/NPS profiles: their table rows and detection code are unchanged and passed at 10g. Dynamic Atmosphere alone: detected in the combined run by its own table row. **Gaps.** Mac only. Earlier Dynamic Atmosphere results (`da` profile) were not rerun.

**Next.** Codex reviews 11a-2 and takes back [review items A and B](#review-of-11a-1). Then 11a-3 fixtures with Antigravity, and Gate A.

<a id="review-of-11a-2"></a>
#### Review of 11a-2 · accepted · 18 December 2026 · Codex

Reviewed `e40351e`. Only this plan changed during review. Both installed Workshop IDs match About.xml and the runtime table. The English keys, description and compatibility guide agree. No blocking findings. The Pickle step uses the production formatter for its expected text, so swapped reason keys could pass. The [combined screenshot](.local/11a/pickle/pickle-mqkffq15/pickle-reports/screenshots/manual--incompatible-notice--step0.png) independently confirms both reasons.

Reran `/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore` (runtime and steps, zero warnings or errors) and `/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release --no-restore` (13,810 passed). Inspected the four [linked Mac reports and logs](#11a-2-incompatibilities) without relaunching. Four passed, one expected skip, no flakes. One notice with both mods, one with Predictable Weather alone, none on Core. Dynamic Atmosphere alone remains untested for this change. `gh pr list` and `gh run list --limit 3` returned no entries.

Next, Codex investigates [early expiry and wet mix](#review-of-11a-1) before Gate A. 11a-3 remains with Antigravity.

<a id="11a-3-fixtures"></a>
#### 11a-3 · ready for Codex review · 18 December 2026 · Antigravity

**Prerequisite check.** Tasks 01–09, 12a–12c.1, and 10a–10g (Gates A–E) are complete and owner-accepted with recorded R5 and Gate E deferrals. `11a-1` (`ab20163`) is accepted with two open items before Gate A (Codex: early expiry/rejoining and wet-mix confirmation); `11a-2` (`d4c0772`) is accepted by Codex with no blocking findings. `main` started at `d4c0772` (5 ahead of `origin/main`), no other branches or worktrees, two unrelated untracked owner files untouched. `gh` is blocked in sandbox; Codex confirmed empty `gh pr list` and `gh run list --limit 3` at `d4c0772`.

**Deliverables (zero `src/` edits).** Added [docs/STORM_FIXTURES.md](docs/STORM_FIXTURES.md), shared [StormFixtureBaseline.cs](tests/ReleaseChecks/StormFixtureBaseline.cs), [analyze_storm_fixtures.py](tests/ReleaseChecks/analyze_storm_fixtures.py), present [StormFixtureSteps.cs](tests/Pickle.Steps/StormFixtureSteps.cs) and [storm-fixtures.feature](Mod/Pickle/Features/storm-fixtures.feature), and absent [StormFixtureAbsentSteps.cs](tests/ConsumerSmoke/StormFixtureAbsentSteps.cs) and [storm-fixtures-absent.feature](tests/ConsumerSmoke/Mod/Pickle/Features/storm-fixtures-absent.feature).
- **Development world:** `local-weather-11-dev` (50% coverage, Normal settings, Planetsmith 2.3.1 + Settlements Addon 1.0.1, `Rand.PushState(5122)`), chosen after 30% worlds (`local-weather-parity-beta` and `local-weather-11-dev`) had `0` strict southern river-coast `TorrentialRain` candidates for role `2`. All 9 roles passed strict saved-precision rules with 6 southern roles (`1, 2, 3, 4a, 4b, 8`) and 3 northern roles (`5, 6, 7`), identical biomes across `all-dlcs` and `core`, zero quantized reload drift, and max `TileRain` first-save drift `0.011 pp` rain / `0.0045 pp` snow.
- **Reserved confirmation world:** `local-weather-11-confirm` (50% coverage, identical settings) — **untouched and withheld until 11h**.
- **Baselines (100 controlled local years/site):** `all-dlcs` and `core` across `absent`, `api_only`, and `balanced_10g` (Regional Wind 10%, storms off), all measured post-reload. `TileRain` vs `balanced_10g` rain error is **−0.64 to +0.20 pp** (limit ±5 pp) and snow error is **−0.71 to +0.52 pp** (proposed limit ±2 pp, SD `4.36–4.97 pp`). Absent vs API-only matched **bit-for-bit (`0` tick diff, `0` start diff)** on all 9/9 sites in both `all-dlcs` and `core`. Reusable 9-colony absent saves written to `.local/11a/saves/lw-11a-dev-{all-dlcs,core}.rws`. Visited surface NPC settlement verified (`tile 923` on `all-dlcs`, `tile 1440` on `core`; `248` other surface NPC settlements unloaded).

**Checks.** Clean Release builds of `LocalWeather`, `LocalWeather.Steps`, and `LocalWeather.ConsumerSmoke` (0 warnings, 0 errors; `Mod/1.7/Assemblies/` contains only `LocalWeather.dll`). `Climate.Tests` `13,810 passed, 0 failed`; `weather_sanity.py` `15.29%` baseline / `14.56%` trial at 1,400 mm; `analyze_storm_fixtures.py` exit 0. Windowed macOS arm64 `1.7.5041 rev1065`, Pickle seed `5122`, Settlements Addon `1.0.1`:
- Earlier discovery/fix/superseded launches (6): `pickle-j84ir1lx` (failed on `NaN` JSON serialization in discovery, fixed), `pickle-ierr5vv3` (30% discovery passed, role 2 pool 0), `pickle-fr7ltg_o` (50% discovery passed, all 9 roles found), `pickle-32vvyw03` (failed in `CheckVisitedNpcSettlement` on an Odyssey orbital platform, filtered to surface layer), `pickle-i89j7hzq` and `pickle-envmd80t` (pre-reload absent runs, superseded by post-reload absent runs for exact parity).
- Final 8 launches (12/12 scenarios passed, 0 failed, 0 skipped, 0 flaky, 0 errors, exact init counts):
  - `all-dlcs/storm-fixtures` ([pickle-4xdf7ste](.local/11a/pickle/pickle-4xdf7ste)), `core-fresh/storm-fixtures` ([pickle-_gv5tto5](.local/11a/pickle/pickle-_gv5tto5)), `all-dlcs-absent/storm-fixtures-absent` ([pickle-vcdpqjzz](.local/11a/pickle/pickle-vcdpqjzz)), `core-absent/storm-fixtures-absent` ([pickle-38v0y_lq](.local/11a/pickle/pickle-38v0y_lq)).
  - `core-fresh/tile-climate` ([pickle-fj79oq8g](.local/11a/pickle/pickle-fj79oq8g)), `core-fresh/wind-direction` ([pickle-e1itfy3k](.local/11a/pickle/pickle-e1itfy3k)), `core-fresh/wet-world-monsoon` ([pickle-1edw4qrj](.local/11a/pickle/pickle-1edw4qrj)), `core-fresh/wind-survey` ([pickle-0qvl2zuz](.local/11a/pickle/pickle-0qvl2zuz)).

```sh
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore -p:UseSharedCompilation=false
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/ConsumerSmoke/LocalWeather.ConsumerSmoke.csproj -c Release --no-restore -p:UseSharedCompilation=false
/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release --no-restore -p:UseSharedCompilation=false
python3 weather_sanity.py
zsh .local/11a/run.sh 'all-dlcs|storm-fixtures.feature|0' 'core-fresh|storm-fixtures.feature|0' 'all-dlcs-absent|storm-fixtures-absent.feature|0' 'core-absent|storm-fixtures-absent.feature|0'
zsh .local/11a/run.sh 'core-fresh|tile-climate.feature|0' 'core-fresh|wind-direction.feature|0' 'core-fresh|wet-world-monsoon.feature|0' 'core-fresh|wind-survey.feature|0'
python3 tests/ReleaseChecks/analyze_storm_fixtures.py
```

**Gaps & next.** Mac only; Core + all-DLCs only (individual DLCs covered at 10g; `src/` untouched). **Next:** Codex reviews 11a-3 and closes [11a-1 items A & B](#review-of-11a-1), then **Gate A** goes to the owner.

<a id="review-of-11a-3"></a>
#### Review of 11a-3 · changes requested · 18 December 2026 · Codex

Reviewed `c361701` and `3afb960` against the [site rules](#task-11-storm-list). Only this plan changed in review. 11a-2 accepted, 11a-1 A and B remain open. `gh pr list` and `gh run list --limit 3` returned no entries. `git diff --check d4c0772` passed.

Rechecked the [eight linked reports](#11a-3-fixtures) with Python json.load (12/12 passed, zero skipped or flaky). Compared all six arm files under `.local/11a/fixtures`. All 54 rows total 360,000,000 ticks each. All 18 absent/API-only pairs match across every field except Arm. Six southern sites including 2, rivers at 2, 4b and 7. No fresh game runs, Windows check or confirmation-world generation.

1. [Analyzer](tests/ReleaseChecks/analyze_storm_fixtures.py) accepts incomplete or mismatched evidence. Ran `python3 tests/ReleaseChecks/analyze_storm_fixtures.py` with copied inputs in a temporary working directory. Original and three independent mutations each exited 0. In meta-core.json set Sites[0].TileId to 999 or remove the last site, or in api_only-core.json reverse the first PerYearRainShare array. Require nine unique locked role/tile pairs across metadata and all arms, matching profile/settings and complete years, and compare the paired per-seed outputs. Add negative checks.
2. [Present runner](tests/Pickle.Steps/StormFixtureSteps.cs) uses LW_STORM_SEED and LW_STORM_COVERAGE outside discovery while writing the development constants and filenames. Restrict overrides to discovery or reject mismatches before generation. Both runners also classify every Odyssey profile as all-DLCs and everything else as Core. Validate the DLC sets before replacing baseline files.

Next, Antigravity revises the fixture checks and verifies the original and negative cases. Keep confirmation reserved for 11h. Codex still owns 11a-1 A and B before owner Gate A.

<a id="11a-3-revision"></a>
#### 11a-3 revision · ready for Codex review · 18 December 2026 · Antigravity

**Fixes (zero `src/` edits).**
1. **[analyze_storm_fixtures.py](tests/ReleaseChecks/analyze_storm_fixtures.py) & [test_storm_fixtures.py](tests/ReleaseChecks/test_storm_fixtures.py):** Now enforces the exact 9 unique locked `(Code, Name, TileId)` pairs across `meta` and all three arms (`absent`, `api_only`, `balanced_10g`), validates `Profile`, `WorldSeed`, `Coverage`, `OdysseyActive`, `AnomalyActive`, `AnomalyLevel == 0`, `AmbientHorror == False`, `YearCount == 100`, `StepTicksValue == 250`, `sum(WeatherTicks) == 360,000,000`, `ForcedOrInterruptedTicks == 0`, `StartAbsTick` alignment, `TileRainSummary`, hemisphere/river invariants, and **strict field-by-field paired per-seed equality** between `absent` and `api_only` across every field except `Arm`. Added 13 unit tests in `test_storm_fixtures.py` covering the valid synthetic bundle, the real `.local/11a/fixtures` bundle, and negative mutations (including Codex's three mutations: `Sites[0].TileId = 999`, missing last site, reversed `PerYearRainShare`, plus snow/dry/quadrum/wind/thunder/DLC/tick/biome/river mismatches).
2. **[StormFixtureBaseline.cs](tests/ReleaseChecks/StormFixtureBaseline.cs), [StormFixtureSteps.cs](tests/Pickle.Steps/StormFixtureSteps.cs) & [StormFixtureAbsentSteps.cs](tests/ConsumerSmoke/StormFixtureAbsentSteps.cs):** Added `RequireValidatedProfileTag(ctx)` checking all five official DLC flags (accepts only Core-only or all 5 DLCs; rejects mixed DLC sets before worldgen or file writes). Restricted `LW_STORM_SEED` and `LW_STORM_COVERAGE` strictly to discovery mode (`LW_STORM_DISCOVER=1`) and blocked `ConfirmWorldSeed` even in discovery mode.

**Checks.** Clean Release builds of `LocalWeather.Steps` and `LocalWeather.ConsumerSmoke` (0 warnings, 0 errors). `python3 -m unittest tests/ReleaseChecks/test_storm_fixtures.py -v` passed 13/13; `python3 tests/ReleaseChecks/analyze_storm_fixtures.py` passed exit 0 on the refreshed baselines. Windowed macOS arm64 `1.7.5041 rev1065`, Pickle seed `5122`, Settlements Addon `1.0.1`:
- Live negative runner checks (2, both failed immediately before worldgen as expected): `LW_STORM_SEED=wrong-seed` on `core-fresh` ([pickle-uf2hzkt7](.local/11a/pickle/pickle-uf2hzkt7)), temporary Odyssey-only mixed-DLC profile ([pickle-vgic0yff](.local/11a/pickle/pickle-vgic0yff), temporary profile removed).
- Refreshed positive fixture runs (4/4 passed `1/1`, 0 errors, exact init counts, zero leftover `G11a-*` links): `all-dlcs/storm-fixtures` ([pickle-6c7msz3y](.local/11a/pickle/pickle-6c7msz3y)), `core-fresh/storm-fixtures` ([pickle-776ild7u](.local/11a/pickle/pickle-776ild7u)), `all-dlcs-absent/storm-fixtures-absent` ([pickle-bnsovdya](.local/11a/pickle/pickle-bnsovdya)), `core-absent/storm-fixtures-absent` ([pickle-c90z3u_y](.local/11a/pickle/pickle-c90z3u_y)).
- Skipped: `tile-climate`, `wind-direction`, `wet-world-monsoon`, `wind-survey`, `incompatible-mods`, `neighbour-mods`, `storm-audit`, `storm-timing`, `Climate.Tests`, and `weather_sanity.py` (none of their files or `src/` changed; already passed at `c361701` / `11a-1` / `11a-2`).

```sh
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore -p:UseSharedCompilation=false
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/ConsumerSmoke/LocalWeather.ConsumerSmoke.csproj -c Release --no-restore -p:UseSharedCompilation=false
LW_STORM_SEED=wrong-seed zsh .local/11a/run.sh 'core-fresh|storm-fixtures.feature|0'
zsh .local/11a/run.sh 'all-dlcs|storm-fixtures.feature|0' 'core-fresh|storm-fixtures.feature|0' 'all-dlcs-absent|storm-fixtures-absent.feature|0' 'core-absent|storm-fixtures-absent.feature|0'
python3 tests/ReleaseChecks/analyze_storm_fixtures.py
python3 -m unittest tests/ReleaseChecks/test_storm_fixtures.py -v
```

**Next.** Codex re-reviews 11a-3 and closes [11a-1 items A & B](#review-of-11a-1) before **Gate A**.

<a id="11a-1-followup"></a>
#### 11a-1 A and B closed · 11a-3 revision accepted · 18 December 2026 · Codex

**Prerequisites.** Reviewed `1f0a0f6`, the [four refreshed fixture reports and two expected rejections](#11a-3-revision), and reran the analyzer and 13 tests. Both findings resolved. 11a-2 already accepted. No open PRs or workflow runs returned by `gh pr list` and `gh run list --limit 3`. Prior deferrals unchanged.

**Decision.** [Audit](docs/STORM_AUDIT.md) and [timing scenarios](Mod/Pickle/Features/storm-timing.feature) updated with StormTimingSteps and StormAuditSteps. The non-skipping prefix held both normal boundaries (8–128). Anomaly brightness cut a 120-tick stage at age 30. No restart during protection. One rejoin on clearance at tick 47 preserved the end at 126. No retry on weather mismatch alone. Planned Rain and RainyThunderstorm each needed only their own eligibility read. Opening thunder vetoed without substitution. Reserve the paired weights for 11d replay. No runtime or save changes.

**Evidence.** Windowed macOS arm64 1.7.5041 rev1065, Planetsmith 2.3.1, Settlements Addon 1.0.1, seed 5122. Six exits 0, 12 passed, five expected skips, zero failures or flakes, one initialization each. [Timing all](.local/11a/pickle/pickle-l01c7auu/pickle-reports/summary.json) 3+1 skipped, [Core](.local/11a/pickle/pickle-9_g8n8h3/pickle-reports/summary.json) 2+2 skipped. [Audit all](.local/11a/pickle/pickle-mu_7rtsp/pickle-reports/summary.json) 3/3, [Core](.local/11a/pickle/pickle-_nnu4h51/pickle-reports/summary.json) 1+2 skipped. Core [odds](.local/11a/pickle/pickle-kl3_mglc/pickle-reports/summary.json) 1/1 and [live weather](.local/11a/pickle/pickle-pt9k4mza/pickle-reports/summary.json) 2/2. No ERROR entries. Odds deliberately logs its fallback exception. Existing dependency, small-map generation and shutdown allocation warnings remain. Release build clean, Climate.Tests 13,810 passed, sanity at 1,400 mm 15.29% baseline and 14.56% trial.

```sh
python3 -m unittest tests/ReleaseChecks/test_storm_fixtures.py
python3 tests/ReleaseChecks/analyze_storm_fixtures.py
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore -p:UseSharedCompilation=false
/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release --no-restore -p:UseSharedCompilation=false
python3 weather_sanity.py
zsh .local/11a/run.sh 'all-dlcs|storm-timing.feature|1' 'core-fresh|storm-timing.feature|2' 'all-dlcs|storm-audit.feature|0' 'core-fresh|storm-audit.feature|2'
zsh .local/11a/run.sh 'core-fresh|weather-odds.feature|0' 'core-fresh|live-weather.feature|0'
git diff --check
```

**Gaps and next.** Predictable Weather incompatible, Core lacks Anomaly and Odyssey. No repeat of unchanged fixtures, compatibility or release matrix. Windows untested. Staged brightness interpolation, no scheduled fire/temperature or overlapping protection test yet. Carry those and mid-blend visuals to 11c. Owner Gate A reviews [site rules](docs/STORM_FIXTURES.md), feasibility and [proposed limits](docs/STORM_AUDIT.md#gate-a-measurement-proposal) before 11b. Confirmation remains reserved for 11h.

<a id="storm-gate-a"></a>
#### Gate A · owner decisions · 18 December 2026 · Codex

**Accepted.** Schedule rain and rainy thunder with zero selection slip on eligible loaded maps. Keep the regional clock running while a map yields to forced weather. On clearance join only the eligible remainder at the first opportunity. Never bank a missed storm. Preserve ordinary RimWorld weather, temperature checks and other protections. Test both temperature incidents and overlapping vetoes in 11c.

- Keep [nine development roles](docs/STORM_FIXTURES.md) together and reserve the second planet for 11h. Use ±5 percentage points for both rain and snow as specified above.
- Aim for ≥80% storm versus ordinary recognition and ≥70% correct storm family in shuffled unlabelled clips. Record confusion and readability for owner review. Let players reduce or disable visual effects independently of storm frequency, strength, hazards and gameplay light. Slider or checkbox remains a UI choice.
- Balanced is the minimum active storm intensity, focused on survival and preparation. Expect disruption and meaningful losses. Compare prepared and unprepared colonies, including worst losses, repeated unavoidable deaths, collapse and destruction of prepared bases. Review numerical loss limits with paired evidence before tuning. No atmospheric storm preset for now. Consider stronger storms under the existing Extreme preset later. Retain API-only and feature-off controls.
- Aim for <1% median simulation overhead, no new steady tick allocations and the §8 one- and three-map comparisons. Bring measured issues back to the owner, especially for typhoons.

**Owner follow-up · 18 December 2026.** Approved the [wet-stage fire trial](docs/STORM_AUDIT.md#large-fires-and-temperature-incidents). The [hybrid direction](#temperature-extremes-trial) keeps the actual weather temperature limits. Check simultaneous effects during 11c.

**Forecast check.** Ran `zsh .local/11a/read.sh RimWorld.IncidentWorker_ColdSnap RimWorld.IncidentWorker_HeatWave` and `zsh .local/11a/read.sh RimWorld.Planet.TileTemperaturesComp`. Compared the incident offsets with TemperatureSwingPatch, TileRain and WeatherTab. Seasonal temperature gates the incidents, their offsets affect live temperature, and the tab estimates typical climate. No live forecast accuracy claim.

**Evidence.** Updated plan, storm audit and fixture limits. Inspected installed 1.7.5041 WeatherDecider, WeatherManager, WeatherEvent_LightningStrike, loaded weather rates from [all-DLC audit](.local/11a/pickle/pickle-mu_7rtsp/stdout.log) and existing WeatherOdds protection. Ran `zsh .local/11a/read.sh RimWorld.FireWatcher RimWorld.Fire RimWorld.GameCondition_ColdSnap RimWorld.GameCondition_HeatWave` and `git diff --check`. Documentation only. No new game run or measurement of net fire damage.

<a id="temperature-extremes-trial"></a>
#### Gate A · hybrid temperature trial ready for review · 18 December 2026 · Codex

**Owner direction.** Keep storyteller incident selection, timing and duration. Moderate heat and cold offsets from existing geography, with ordinary variability and conditional extremes visible in the climograph. Use the normal human reference range to check mild climates. No global survivability guarantee. Temperature feasibility only, no shipping patch or UI changes. Prior 11a findings closed. No open PRs or runs from `gh pr list` and `gh run list --limit 3`.

**Scope and evidence.** [Trial report](docs/TEMPERATURE_EXTREMES.md), [feature](Mod/Pickle/Features/temperature-extremes.feature), [sampling steps](tests/Pickle.Steps/TemperatureExtremeSteps.cs), analysis, preview and tests below. Windowed macOS arm64 1.7.5041 rev1065 with Planetsmith 2.3.1 and Settlements Addon 1.0.1, seed 5122. [Core](.local/11a/pickle/pickle-jt3kjyyo/pickle-reports/summary.json), [all DLCs](.local/11a/pickle/pickle-q75w7bmb/pickle-reports/summary.json), [daily temperature](.local/11a/pickle/pickle-oxdfbuj4/pickle-reports/summary.json) and [Weather tab](.local/11a/pickle/pickle-v3u64tvr/pickle-reports/summary.json) passed 4/4 without skips, flakes or errors. One initialization each. Daily temperature deliberately injects a fallback exception. Base Human safe range 6–36 °C. Identical hourly study summaries on both profiles. Clean build and 18 Python tests passed. [Local review sheet](.local/11a/fixtures/temperature-preview.html) has nine structurally checked SVG plots.

```sh
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore -p:UseSharedCompilation=false
zsh .local/11a/run.sh 'core-fresh|temperature-extremes.feature|0' 'all-dlcs|temperature-extremes.feature|0' 'core-fresh|daily-temperature.feature|0' 'core-fresh|weather-tab.feature|0'
python3 tests/ReleaseChecks/temperature_extremes.py
diff -q .local/11a/fixtures/temperature-{core,all-dlcs}.summary.json
python3 tests/ReleaseChecks/temperature_preview.py
python3 -m unittest tests/ReleaseChecks/test_temperature_extremes.py tests/ReleaseChecks/test_storm_fixtures.py
git diff --check
```

**Next.** Review the mild-climate criterion and desert result. Carry contrast and moisture checks into 11b, incident replay against live conditions into 11c and shared landing/play chart ranges into the Weather tab work before 11h confirmation. No live incident hook, storyteller frequency or pawn loss study. Windows, individual DLC and unchanged storm/release suites skipped for this test-only study. Trial numbers remain provisional.

<a id="forecast-bands-review"></a>
#### Gate A · owner accepted hybrid direction · 18 December 2026 · Codex → Claude

**Presentation decision.** Show how hot or cold it **could** get during an incident. Use approximate bands throughout the Weather tab, pinned comparisons and tooltips. Keep precise simulation results in developer evidence. The [preview](tests/ReleaseChecks/temperature_preview.py) uses 5 °C bands as a trial display choice. A heat wave could reach 35–40 °C. This is neither a guaranteed limit nor a probability interval. Apply the same principle in the player's temperature units.

**Review request.** Read the [temperature trial](docs/TEMPERATURE_EXTREMES.md) and [Gate A decisions](#storm-gate-a). Check whether the proposed moderation overprotects deserts, whether moisture adds independent information and whether the display communicates uncertainty. Coefficients remain provisional. The next development step is 11b.

**Checks.** Regenerated the [local preview](.local/11a/fixtures/temperature-preview.html) with `python3 tests/ReleaseChecks/temperature_preview.py`. Parsed all nine SVG plots and checked for decimal temperature labels. `python3 -m unittest tests/ReleaseChecks/test_temperature_extremes.py tests/ReleaseChecks/test_storm_fixtures.py` passed 19/19. `git diff --check` passed. No new game run because only documentation, the offline preview and its tests changed.

<a id="temperature-incidents-review"></a>
#### Gate A · temperature incident review and owner decisions · 18 December 2026 · Claude → Codex

**Owner decisions.**

1. **Heat waves and cold snaps must be real events.** Each must go clearly beyond the site's ordinary seasonal extremes. A small ordinary fluctuation does not count. Vanilla's fixed +17 °C or −20 °C offset is replaced by a magnitude derived from the site's climate: latitude band, continentality, prevailing wind and sea exposure, and seasonal contrast. Geography moderates the size of the event but never cancels it.
2. **No survivability guarantee.** Drop the mild-climate taper to the 6–36 °C human safe range. Variability and harsh places are wanted. Local hazards such as Odyssey heat vents may make parts of a map uninhabitable without protective gear, which is realistic. Leave those conditions untouched.
3. **Simulate combinations before accepting them.** Measure how the storyteller's other weather-related conditions combine with these incidents and with our storms. Bring the results to the owner and accept or limit each combination on the evidence. Favour variability over toning effects down.

**Owner follow-up · same day.**

4. **The storyteller keeps the pacing.** It decides when heat waves and cold snaps happen, as the §1 exception already says. Local Weather decides how strong they are, from the tile's climate. A player running Planetsmith with Local Weather has chosen a realistic climate, so the strength must follow it.
5. **Local Weather's own settings, not the difficulty switch.** Typhoons stay behind their own setting (decision 6 of the [Task 11 decisions](#task-11-review-and-owner-decisions)). The game's "extreme weather incidents" switch is not tied to our storms for now. Players turn off what they don't want in Local Weather's settings.

6. **Quest-started heat waves and cold snaps follow the tile's climate too.** Royalty's joiner-threat, item-pod threat and monument quests can pick one through `QuestNode_GetRandomNegativeGameCondition`. The satellite works through the planet's own systems, so the strength comes from the same climate model as the storyteller's incidents. The quest keeps its own 4–8 day duration and its acceptance timing. The quest checks the seasonal gate when it is generated and can start a day or two later; test that case. `GameCondition.quest` is set for these conditions, which helps the tests and diagnostics, but the hook treats both kinds the same.

**Review findings** on the [trial](docs/TEMPERATURE_EXTREMES.md), its summary in `.local/11a/fixtures/temperature-core.summary.json` and installed 1.7.5041.

- **The trial removed heat waves at most sites.** Measured as the peak beyond the site's ordinary sampled maximum, the guarded trial adds +0 °C at sites 3, 5 and 8, about +2 °C at sites 2 and 7, +3.4 °C at site 1 and +6 °C at site 6, against vanilla's +17 °C. Coastal sites sit at the 25% floor, about +4.5 °C, below vanilla's ±7 °C daily random variation. Site 8 cold snaps add 0 °C. Report this exceedance, not absolute peaks.
- **The mild test used the wrong statistic.** It took the whole year's 95th percentile. Winter pulled site 5 to 34.2 °C, although its hottest quadrum reaches 37.0 °C, so the extreme desert counted as mild. Owner decision 2 removes the taper; any remaining climate statistic should use the incident-eligible season and treat heat and cold separately.
- **Moisture adds almost nothing.** Across all nine sites it changed the peak by at most 0.6 °C. Drop it unless a new site shows otherwise.
- **No feature-off baseline.** Site 1's ordinary hours reach 51.5 °C. Add a Local Weather off column so our own daily swing and the incident can be told apart.
- **Hook boundaries.** `TileTemperaturesComp.CheckCache` adds `AggregateTemperatureOffset` to the plain outdoor temperature with the map known, so a replacement there avoids recursion. Identify incidents by def, not class: Odyssey `DeepFreeze`, caused by `AncientTerraformer`, uses `GameCondition_ColdSnap`. The Royalty joiner-threat quest also creates `HeatWave` and `ColdSnap`. *Corrected in the [follow-up](#temperature-incidents-scope): the quest does apply the seasonal gate, refire timer and difficulty check at generation.*
- **Stacking.** The offset total also includes VolcanicWinter (−7 °C for 7.5–40 days), ClimateCycle (±20 °C), Royalty ClimateAdjustment, Anomaly UnnaturalHeat and Odyssey HeatVentHeat. HeatWave excludes ColdSnap and VolcanicWinter; ColdSnap excludes only HeatWave, so a cold snap during volcanic winter reaches about −27 °C at vanilla strength. State whether the new magnitude is computed before or after these sources, and say in the bands that they are not included.
- **Difficulty switch.** `extremeWeatherIncidentsDisabled` disables Flashstorm, ToxicFallout, VolcanicWinter, NoxiousHaze, VolcanicAsh and Odyssey Drought, but not HeatWave, ColdSnap or SeasonalFlooding. No plan, doc or source mentions it.

**Combination study for Codex.** Offline replay first, then selected Pickle runs on the development sites. Record peak, trough, hours beyond the 6–36 °C reference, rain and fire outcomes, and sky brightness for:

| Group | Conditions | Concern |
|---|---|---|
| Temperature stacking | ColdSnap + VolcanicWinter, either incident with ClimateCycle, ClimateAdjustment, UnnaturalHeat, HeatVentHeat | Extreme totals, bands that understate them |
| Rain vetoes | Flashstorm, Odyssey Drought during scheduled rain or typhoon stages | Dropped storms, lightning fires against the wet-stage fire trial |
| Forced weather | BloodRain, DeathPall, UnnaturalDarkness, Royalty WeatherController (Gray Pall already tested) | Forced-weather yield and regional clock rule |
| Sky only | Eclipse, Aurora, ToxicFallout, VolcanicAsh, NoxiousHaze | Darkness when overlapping storm skies, gameplay light |
| Our storms | Heat wave or cold snap during scheduled storm stages | Rain versus snow eligibility, combined hazards |

**Next for Codex.** Replace the trial coefficients with a climate-derived magnitude that meets decision 1. For each site, report the exceedance beyond the ordinary seasonal maximum or minimum, a Local Weather off baseline, and both before-and-after stacking values. Propose a minimum meaningful margin for owner review, remembering that anything within ±7 °C reads as ordinary variation. Then run the combination study. Numbers stay provisional. Documentation only; no game run for this review.

<a id="temperature-incidents-scope"></a>
#### Temperature incidents · review accepted with corrections and owner decisions · 18 December 2026 · Claude

**Review accepted.** The owner accepted Claude's [temperature incident review](#temperature-incidents-review) with the corrections below. Checked against installed 1.7.5041 and `.local/11a/fixtures/temperature-core.summary.json`. Documentation only, no build or game run.

**Corrections.**
- Most of the lost heat-wave effect came from the mild taper, which owner decision 2 removed. Without it, peaks exceed the ordinary sampled maximum by 8.3–12.9 °C inland (sites 5, 6, 8) but only 4.4–4.7 °C on coasts (1, 2, 3, 7), inside the ±7 °C daily variation. The coastal 25% floor is the coefficient failure to fix.
- `QuestNode_GetRandomNegativeGameCondition.PossibleNow` applies the seasonal gate, `FiredTooRecently` and `disabledWhen` when the quest is generated. Quest conditions are not created outside the gate.
- The difficulty switch also disables DeathPall, VolcanicDebris and DroughtInitial. Not HeatWave or ColdSnap. Not otherwise pursued, by owner decision.
- Only HeatWave (+17 °C), ColdSnap (−20 °C) and VolcanicWinter (−7 °C, 7.5–40 days, darker sky) are storyteller temperature incidents. ClimateAdjustment, UnnaturalHeat, HeatVentHeat, DeepFreeze and ClimateCycle come from buildings, devices or scenarios.
- Unverified: other readers of `AggregateTemperatureOffset` beyond the decompiled subset. Check in 11c.

**Owner decisions.**
1. **Season window.** "Beyond ordinary extremes" means the ordinary extreme of the season in which the incident can start, not the year. A cold snap only starts at seasonal 0–15 °C, so a whole-year minimum would be unreachable at cold sites.
2. **Quests out of the Weather tab.** Quest-started incidents keep the climate magnitude (decision 6), but the tab and bands do not describe them. No need to replay the quest's 4–8 day duration or delayed start.
3. **Three incidents, one model.** HeatWave, ColdSnap and VolcanicWinter get magnitudes from the tile's climate: latitude band, distance from the coast, continentality, prevailing wind and sea exposure, and seasonal contrast. Each keeps the storyteller's timing, duration and other effects, including volcanic winter's sky. Device, building, heat-vent and ClimateCycle offsets stay untouched. Identify by def, so DeepFreeze is excluded.
4. **Fixed per tile, computed on demand.** A tile's magnitudes never change during a game. Compute them from Planetsmith fields when first needed and cache the result, as for Task 10 wind. No planet-wide pass at load and no saved state (§1).
5. **Storms run during incidents.** Answers the [storm audit question](docs/STORM_AUDIT.md#large-fires-and-temperature-incidents): scheduled stages are not paused. The incident's offset continues and the game's weather temperature limits still apply, so a cold snap can turn a rain stage to snow but never rain at −15 °C.
6. **Combination study after the storms exist.** Run the full study once storms and cyclones are built (11c–11g), not before 11b.

**Next · Codex · redesign before 11b.** Handed to Codex at the owner's request; Claude reviews. Offline only, no `src` changes. Replace the trial coefficients with the decision 3 model. For each development site report the season-window ordinary extreme, the incident peak, the exceedance, a Local Weather off baseline and the full range of magnitudes from the mildest coast to the harshest interior. Propose a minimum margin for the owner, remembering ±7 °C reads as ordinary variation. No upper cap. Include volcanic winter's scaling and its stacking with a cold snap. Then the owner reviews and 11b starts. The runtime hook, its own setting and its API-only behaviour belong in 11i-1.

#### Temperature plan review · 18 December 2026 · Codex

**Planning complete, Gate A open.** Reviewed Claude’s handoff at `928a923`. Tasks 01–10 and 12a–12c.1 have no outstanding prerequisite beyond recorded owner exceptions. 11a-1 through 11a-3 accepted. `git status -sb` showed two unrelated untracked media files. GitHub main matched HEAD, `gh pr list` and `gh run list -L 3` returned no rows. No CI result claimed.

Updated this plan and [the study brief](docs/TEMPERATURE_EXTREMES.md#gate-a-replay). Checked the temperature sampler, swing patch, fixture fields and local 1.7 incident workers, condition ramps and aggregation. `python3 -m unittest discover -s tests/ReleaseChecks -p 'test_temperature_extremes.py'` passed 6 existing trial tests. `git diff --check` passed. Skipped builds and all Pickle runs for documentation only. The new model, off control and live overlaps remain unverified.

**Next · 11a-4 · Codex.** Join the development captures and validate the off reconstruction first. Claude reviews the offline results before the owner decides. The later scope decisions above supersede the earlier request for an immediate full combination study.

<a id="incident-results"></a>
#### 11a-4 · simulations complete · 18 December 2026 · Codex → Claude

[Results and methods](docs/TEMPERATURE_EXTREMES.md#11a-4-results--18-december-2026) · [replay](tests/ReleaseChecks/incident_replay.py) · [tests](tests/ReleaseChecks/test_incident_replay.py). Updated these files, this plan and CHANGELOG.md. No runtime change. Previous prerequisites unchanged since the planning review.

- `python3 tests/ReleaseChecks/incident_replay.py` reproduced identical Core and all-DLC results on the nine development sites. 368,902 complete start/duration pairs per profile. Both durations cleared 8 °C in each window's strongest case. The 84 h median cleared it in five of 14 windows. Separate tick-based enumeration confirmed site 7 heat passes (206/28,765 short and 542/28,717 long) and site 4b stacked trough (−50.65 °C for both alignments).
- `python3 -m unittest discover -s tests/ReleaseChecks -p 'test_*.py'` passed 31 tests. `git diff --check` passed. Offline only. Skipped all Pickle runs and builds because the replay uses existing captures. No confirmation world, live off validation, actual incident frequencies or survival measurements.
- **Next · Claude** independently review controls, seasonal boundaries, the weak coast and strongest stack. Owner decides the threshold interpretation and model before 11b. Gate A stays open. The combined storm study remains in 11g-3.

#### 11a-4 · owner follow-up on the tropical coast · 18 December 2026 · Codex

Owner accepts the 8 °C minimum in principle for heat waves and cold snaps. Coefficients, the per-start criterion and Gate A remain open. The owner asked about the tropical coast baseline. Rechecked site 1 in the Core capture with Python using `incident_replay.load("core")`. Across 1,200 local days, the median daily maximum in the warmest quadrum was 43.83 °C. Three days reached 50 °C and none reached 52 °C at hourly midpoints. At sample 19983 the seasonal 38.19 °C plus solar 5.81 °C and residual daily variation 7.53 °C gave 51.54 °C before rounding. The game's 7 °C noise multiplier is not a hard bound. The trial adds 10.74 °C at full strength for a conditional 62.28 °C. Review the 35.1 °C annual mean and ordinary variation separately from incident strength. No runtime change or new game run.

<a id="variation-results"></a>
#### 11a-4 · ordinary variation compared · 18 December 2026 · Codex → Claude

Owner requested an offline comparison before Gate A closes. [Nine-site results and integration notes](docs/TEMPERATURE_VARIATION.md), [replay](tests/ReleaseChecks/temperature_variation.py), [tests](tests/ReleaseChecks/test_temperature_variation.py), this plan and CHANGELOG.md only. Earlier prerequisites unchanged. No runtime decision.

- `python3 tests/ReleaseChecks/temperature_variation.py` reproduced the existing 11a-4 control and matched Core and all DLCs for all three models. Site 1 ordinary high 51.54 / 47.96 / 47.42 °C for current / distance / geography. Heat-wave peaks 62.28 / 58.70 / 58.16 °C. All 14 windows retained 8 °C potential. Review reduced site 2 freezing and site 3 severe cold.
- `python3 -m unittest discover -s tests/ReleaseChecks -p 'test_*.py'` passed 36 tests. `git diff --check` passed. Builds and all Pickle runs skipped for offline replay. No confirmation world. Inner hook, absent comparison, snow, survival and compatibility still need live verification if chosen.
- **Next · Claude** review the original incidents and ordinary residual isolation, especially the landing rain baseline. Owner chooses whether to include ordinary variation and which model to trial. Gate A remains open before 11b.

<a id="review-of-variation"></a>
#### Review of the ordinary variation comparison · direction accepted, second round needed · 18 December 2026 · Claude

Reviewed `4c67bbe`. Scope was [TEMPERATURE_VARIATION.md](docs/TEMPERATURE_VARIATION.md), its replay and tests, and the landing and rain code the integration notes name. The review of the [original incident results](#incident-results) is still open and is not covered here.

**Reproduced.** `python3 -m unittest discover -s tests/ReleaseChecks -p 'test_*.py'` passed 36 tests. `python3 tests/ReleaseChecks/temperature_variation.py` from the repository root reproduced the control and matched Core and all DLCs. The rewritten `variation-core.json` was byte-identical to the committed run. Spot-checked sites 1–3: highs, 50 °C days, freezing and severe-cold hours match the tables.

**Confirmed.**
- The version-matched decompile in `.local/decompiled` confirms the integration claim. `CachedTileTemperatureData.OffsetFromDailyRandomVariation(int)` returns Perlin noise × 7. `CalculateOutdoorTemperatureAtTile` adds it only when daily variation is included, and the public `(PlanetTile, int)` wrapper calls it. The inner method is public on a private nested class, not private. The noise wavelength is about 200,000 ticks, roughly 3.3 days. Its spread is about 2.4 °C SD at every site (`noise_sd` 2.28–2.56). The seed is `HashCombineInt(tile hash, 199372327)` with no location input, so every tile draws from the same process.
- Residual isolation holds. The capture reads `OutdoorTemperatureAt` at world level, with no map conditions. With noise removed, site 1 peaks at 44.23 °C, its seasonal maximum plus the solar term. No other systematic term remains.
- Rain baseline. [LandingTemperature.ForTile](src/Game/LandingTemperature.cs) creates a delegate to the inner method, and the in-game path in [TileRain.SampleYear](src/Game/TileRain.cs) calls the public wrapper, which calls the inner method. A postfix on the inner method therefore applies exactly once on both paths. The baseline currently folds noise into `daily` and undoes only the solar multiplier. Separate the noise term so the absent baseline can divide out our multiplier. The multiplier must stay above zero.
- Coastal spread falls from about 2.4 to 1.1–1.3 °C. That result is robust. The tail counts are not: three 50 °C days to none, and 123 to 4 hours below −10 °C. Each comes from one noise realisation per tile.
- Distance and geography differ by about 0.6 °C or less on these sites, so the sites cannot tell them apart. Choosing the simpler distance rule first is reasonable. The exposure term (+0.10) is too small to show and could be dropped.

**Not yet adequate.**
1. Both models only reduce variation, and only by distance to sea. Site 8, an equatorial interior, keeps full vanilla variation. In the geography model the mildness term is multiplied by coast, so tropical interiors get nothing. On Earth, the latitude belt matters at least as much as the sea. Day-to-day variation is small in the tropics and large in mid- and high-latitude continental interiors, especially in winter. Neither model can give a place more variation than vanilla.
2. The test sites sample only the ends of the distance scale: continentality 0.05 (five sites), 0.90 and 1.0. Continentality saturates 20 tile widths inland, and the ramp between is untested. Many settlements sit there.
3. The proposal moderates without adding contrast. Coastal heat-wave peaks fall about 3.5 °C (site 1: 62.28 → 58.70 °C). At sites 1 and 7, typical events still beat the 20-year ordinary record in under 10% of starts, so weak coastal incidents are not fixed.
4. The integration notes omit a settings or preset control and its migration, API v1, and how the landing screen and Weather tab would show steadier or more volatile weather. They give no calibration target for the 0.50 coefficient.
5. The inner method is a one-line body, so it is an inlining candidate under Mono. The existing [solar hook](src/Patches/TemperatureSwingPatch.cs) patches a similarly small method and works. Still, verify the inner hook live with patched and unpatched outdoor readings first. If inlining defeats it, postfix `CalculateOutdoorTemperatureAtTile` instead and correct by the inner offset when daily variation is included.

<a id="variation-owner-decision"></a>
**Owner decision · 18 December 2026.** Variability over survivability does not mean equal variability everywhere. The planet should contrast calm places with stable temperatures, which are easier to live in, with volatile places that swing much more than vanilla. Geography sets that contrast. Ordinary variation may therefore rise above vanilla as well as fall below it. Heat waves and cold snaps must still clearly exceed each site's own ordinary extremes, calm or volatile. The owner agreed to a second offline round before choosing.

<a id="variation-round-2"></a>
#### 11a-4 · ordinary variation round 2 · brief · 18 December 2026 · Claude → Codex

Completed · Codex · 18 December 2026. Scope: temperature-extremes feature and steps, StormFixtureSteps metadata access, offline replay and tests, variation report, plan and changelog.

Offline only. Use the development world and leave the confirmation world untouched. No gameplay change. Gate A stays open.

1. **Arms.** Keep current and distance as controls. Add a **contrast** arm that multiplies a coast term by a latitude-belt term and is not gated by coast. It may exceed 1. Use saved Continentality and absolute BeltLatitude. Add seasonal span only if it improves on these two, since SeasonalityPass already includes continentality. Drop exposure unless a site pair can separate it. Treat the following shape as a starting point, not physics: tropical coasts about 0.4–0.5 of vanilla, tropical interiors about 0.6–0.7, mid-latitude coasts about 0.7–0.9, and high-latitude continental interiors about 1.3–1.5. Report the coefficients chosen and why. A larger winter spread is optional. Include it only as a separate sub-arm.
2. **World contrast.** Compute the contrast factor for every settleable surface tile in both profiles. Report its distribution: shares calmer than 0.75, near vanilla, and above 1.25, by biome and belt. The contrast must exist across the planet, not only at the nine sites.
3. **Middle of the scale.** Capture four to six extra development tiles with continentality 0.2–0.8 across tropical, mid-latitude and high-latitude belts, using the existing temperature capture. List the relevant Pickle runs before launching. Run them windowed.
4. **More than one realisation.** Vanilla noise is location-blind, so each captured tile's residual is an independent draw of the same process. Replay each site against every captured residual and report tail counts as median and range, not one draw.
5. **Report per arm and site.** Ordinary spread (SD and day change), highs and lows, 50 °C days, freezing and below −10 °C hours, and incident exceedance against the site's own ordinary record. Check most of all that incidents still clearly exceed ordinary extremes at the volatile sites, such as 4b and 5.
6. **Integration notes.** Add the settings or preset control and its migration, the API v1 position, the landing and Weather tab presentation, and the noise-separated rain baseline above. Keep the inlining check and fallback.

**Next · Codex** runs round 2 and hands back to Claude. Claude's review of the original incident results remains open alongside it.

<a id="contrast-results"></a>
#### 11a-4 · round 2 ready for review · 18 December 2026 · Codex → Claude

[Report](docs/TEMPERATURE_VARIATION.md#round-2) · [tables](docs/TEMPERATURE_CONTRAST_TABLES.md) · [Pickle capture](tests/Pickle.Steps/TemperatureExtremeSteps.cs) · [replay](tests/ReleaseChecks/temperature_contrast.py) · [tests](tests/ReleaseChecks/test_temperature_contrast.py). Also changed temperature-extremes.feature, StormFixtureSteps test metadata visibility, contrast_tables.py, this plan and CHANGELOG.md. No gameplay changes. Tasks 01–10 and 12 prerequisites clear subject to recorded exceptions, 11a-1 through 11a-3 accepted. Before work main was five local commits ahead of remote 928a923. No open PRs or listed runs via gh. No CI verdict.

Windowed [Core](.local/11a/pickle/pickle-piyrx3th/pickle-reports/summary.json) and [all DLCs](.local/11a/pickle/pickle-6ojiytn9/pickle-reports/summary.json) passed 2/2, exit 0, no skips, flakes or logged errors, one Local Weather initialization each. Unrelated mod metadata warnings. [11a profiles and dependencies](docs/STORM_FIXTURES.md), RimWorld 1.7.5041 rev1065, Balanced, local-weather-11-dev at 50%, Pickle seed 5122. First nine captures unchanged by SHA-1 (b80b63f1c8de581e2befd47b5fdde547171407e0). Six intermediate tiles added separately. Both profiles matched on 15 replay inputs. Censuses differ. Local outputs under .local/11a/fixtures include contrast-{core,all-dlcs}.json and round2.json. Build clean, 42 offline tests passed. Checked the nine own-history current and distance measurements against variation-core.json for ordinary metrics and seasonal pass rates.

```sh
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore -p:UseSharedCompilation=false
zsh .local/11a/run.sh 'core-fresh|temperature-extremes.feature|0' 'all-dlcs|temperature-extremes.feature|0'
python3 tests/ReleaseChecks/temperature_contrast.py
python3 tests/ReleaseChecks/contrast_tables.py | diff -u docs/TEMPERATURE_CONTRAST_TABLES.md -
python3 -m unittest discover -s tests/ReleaseChecks -p 'test_*.py'
git diff --cached --check
```

**Next · Claude** review both this round and the [original incidents](#incident-results). Check the rarity of volatile tiles (1.56–1.57%), residual transfer, site 5's low belt latitude, sites 4b and H2, weak coast 7 and the earlier winter stack. Review the proposed settings, API and rain fallback. Owner still chooses the distribution, coefficients and minimum share of starts clearing 8 °C. Gate A remains open before 11b. Skipped daily temperature, Weather tab, broader storm and compatibility runs because the runtime is unchanged. No confirmation seed, live variation hook, independent absent capture or full gate matrix.

<a id="review-of-round-2"></a>
#### Review of round 2 and the original incidents · measurements accepted, test and distribution to revise · 18 December 2026 · Claude

Reviewed `3a04411` and the [original incident results](#incident-results). This closes both reviews. Gate A stays open and 11b has not started. Only this plan changed.

**Reproduced.** From the repository root, `incident_replay.py`, `temperature_variation.py` and `temperature_contrast.py` rewrote their Core outputs and `round2.json` byte for byte. `contrast_tables.py` matched the committed tables. All 42 offline tests passed. Both captures still have the quoted SHA-1 and both Pickle summaries show 1/1 passed. The counts of 6 and 11 of 24 windows (4 and 7 in every history) are correct, but 4b at 36 h and H2 at 84 h miss the line at 49.5%, and M2 H1 at 36 h at 49.8%. The −50.65 °C tundra stack reproduces. No builds or Pickle runs, because nothing in the game or its tests changed. `gh pr list` and `gh run list` returned nothing.

**Findings.**

1. **The seasonal test mostly measures the start date.** It compares every event with the hottest or coldest hour of the whole eligible window. At sites 1 and 7 that window is the full year, so an early-spring heat wave must beat the midsummer record. Even vanilla's +17 °C passes only 56% and 42% of 84 h starts there. Choosing a required share of this number would not tell us whether events are strong enough.
2. **The other two measures pass by construction.** The smallest possible heat offset is 8.5 °C, already over the 8 °C margin, so paired rates of 90–100% are built in. The strongest case normally equals the full offset, so "every window clears 8 °C" only restates the offset. Neither shows how noticeable an event feels.
3. **A same-time-of-year test separates the sites. Proposed, not decided.** The owner's [season-window decision](#temperature-incidents-scope) still sets the official measure. This test compares each event with the record for the same dates instead. It takes departures from the normal for that hour and date, which removes seasonal drift and the day–night cycle. The reference is the 20-year extreme departure for each hour of the year, from 168 h before the start to 168 h after the end, wrapping the year. An event passes if any hour after the first beats that by 8 °C. Share of eligible starts passing, contrast arm, median of 15 histories:

   | Windows | 36 h | 84 h |
   |---|---:|---:|
   | 5, 6, 8, T1, T2, M2, 4b, H1, H2 | 86–100% | 100% (rounded) |
   | M1 cold / heat | 97–98% / 65% | 100% / 93% |
   | 2, 3, 4a cold | 50–61% | 78–86% |
   | 1 heat | 42% | 67% |
   | 2, 3, 7 heat | 14–16% | 26–28% |

   A cross-check on raw temperatures within 1 day gave the same overall ranking. At 84 h it put heat at 2, 3 and 7 at 27–38% and the cold windows at 3 and 4a at 59–66%.

   The two measures disagree about volatile sites. On the owner's season measure, contrast lowers 4b from 66% to 49.5% and H2 from 42% to 33% at 36 h. On the same-date measure both stay above 95%. Coastal heat waves are weak on both.
4. **Required strength follows the variation multiplier.** On the same-date test, for multiplier m, half of 84 h events clear the margin at about 8 + 5.2m °C and 80% at 8 + 6.6m. For 36 h events the figures are 8 + 6.4m and 8 + 7.9m. On raw temperatures the 36 h, 80% figure ranges from 7.2m to 8.6m across windows. Coast 7 needs about 11.6 °C for 80% of short events and now gets 9.7. A 1.6× interior would need about 20.6. Incident strength and ordinary variation should be set together, not separately.
5. **The distribution is mostly calm.** Volatile tiles are 1.6% of the world, nearly all tundra and boreal forest, and none exceeds 1.40×. A fully inland site at 45° gets only 1.12×. That ceiling came from my round 2 brief, not from the owner, who asked for places that swing much more than vanilla. Recalculated from the saved census (both profiles agree within 0.1 point):

   | Option | Calm | Middle | Volatile | ≥1.5× | Tropical coast / interior | 45° coast / interior | 60° interior |
   |---|---:|---:|---:|---:|---|---|---:|
   | Round 2 | 55.7% | 42.7% | 1.6% | 0% | 0.45 / 0.65 | 0.78 / 1.12 | 1.40 |
   | **A, recommended** | 50.3% | 34.9% | 14.8% | 3.6% | 0.40 / 0.65 | 0.89 / 1.44 | 1.60 |
   | B | 48.1% | 29.6% | 22.3% | 10.2% | 0.40 / 0.65 | 1.00 / 1.61 | 1.80 |

   A is `(0.60 + 0.40 × inland) × (0.65 + 0.95 × belt)`, with belt rising from 20° to 50°. B replaces 0.95 with 1.15. In both, volatile places include inland desert, boreal forest, tundra and temperate forest. A keeps coasts at 45° below vanilla, while B puts them level with it.

   What that means in ordinary weather, as medians of 15 histories. Each cell gives the average change from one day to the next, then the 20-year low and high, in °C:

   | Site | Vanilla | Round 2 | A | B |
   |---|---|---|---|---|
   | 1 tropical coast | 1.9, 19 to 51 | 0.9, 23 to 47 | 0.8, 23 to 47 | 0.8, 23 to 47 |
   | 3 temperate coast | 2.0, −14 to 36 | 1.7, −12 to 35 | 1.9, −13 to 35 | 2.1, −14 to 36 |
   | M2 inland at 42° | 2.1, −16 to 43 | 2.0, −16 to 43 | 2.4, −17 to 44 | 2.6, −18 to 45 |
   | H2 inland at 62° | 2.3, −46 to 27 | 2.8, −48 to 28 | 3.0, −48 to 29 | 3.3, −50 to 30 |
   | 4b inland tundra | 2.4, −51 to 26 | 3.0, −53 to 28 | 3.3, −55 to 30 | 3.7, −56 to 31 |

   Every option removes the tropical coast's 50 °C days. Freezing hours at the other five sites checked (these and M1) change by about 1% or less.
6. **Coverage gaps.** 4b, H1 and H2 have cold windows only, so no heat wave was tested above 0.96×. Round 2 did not repeat volcanic winter. My check at 4b gives a median winter trough of −61.2 °C under contrast, against −58.6 °C now, and −53.4 °C for the own-history stack, against −50.65 °C. That is in keeping with the no-cap decision.

**Accepted.** Residual transfer between sites is sound: the noise is the same location-blind process everywhere. Site 5 is calm because its wind belt is only 21°, which is a fair result for a low-latitude desert. The [original incident](#incident-results) controls, window boundaries and winter arithmetic hold. Its 8 °C conclusion is replaced by findings 1–4. SeaIce has continentality 0, so "starts near 0.05" applies to land only.

**Integration notes.** The opt-in with a missing key read as off matches how `RegionalWind` works, including surviving preset changes and staying off under API only. Leaving v1 signatures alone is right. The inlining fallback is sound: in the decompile, `CalculateOutdoorTemperatureAtTile` adds the noise only with daily variation and feeds the live reading. Separating the noise term in `TileRain` is safe because the multiplier never reaches zero. **Change one thing:** do not show players the multiplier. The owner has said raw factors mean nothing to ordinary players. Use plain words, such as "Steady temperatures" or "Big swings from day to day", and keep the number in developer diagnostics.

<a id="variation-round-3"></a>
**Round 3 brief.** Completed by Claude on 18 December 2026, see [results](#round-3-results).

1. Replace the contrast formula with the chosen option and rerun the census for both profiles.
2. If the owner agrees, make the same-time-of-year test the main measure, with its own tests, and keep the season-window rate as background. Otherwise keep the season window as the main measure. Drop the paired rate as evidence.
3. Tie heat and cold strength to the multiplier. If the owner accepts a target of about 80% of short events, start from at least 8 + 8m °C. Keep any stronger climate-derived value. Report the result at every site.
4. Capture two or three development tiles at 1.25× or more that have a heat window. List the relevant Pickle runs first and run them windowed.
5. Repeat volcanic winter and the cold-snap stack with the chosen distribution.

**Evidence kept locally.** My scripts and output are in `.local/11a/review-round2` (ignored by Git). They are review checks, not the round 3 implementation. Run from the repository root:

```sh
clang -O3 -shared -o .local/11a/review-round2/k.dylib .local/11a/review-round2/k.c
python3 .local/11a/review-round2/anom.py     # same-date test, required strength
python3 .local/11a/review-round2/cand.py     # tile shares for the options
python3 .local/11a/review-round2/options.py  # ordinary temperatures for the options
python3 .local/11a/review-round2/stack.py    # volcanic winter and stack
python3 .local/11a/review-round2/recount.py  # season-window counts
```

**Next · owner** chooses round 2, A or B, and accepts or rejects the same-date test and the 80% target. Claude recommends A with both. Then Codex runs round 3 and Claude reviews it. Still open before Gate A closes: the distribution, the measure, the required share and the strength rule. No live variation hook, independent feature-off capture, survival test or confirmation world yet.

<a id="round-3-results"></a>
#### 11a-4 · round 3 ready for review · 18 December 2026 · Claude → Codex

**Superseded on incident strength** by [proportional strength](#proportional-strength). Distribution A, the captures and the new sites still apply.

**Owner decision.** Distribution A: about half of settleable tiles calm and 15% volatile. The owner did not comment on the same-date measure, the 80% target or the tied strength rule, so all three remain proposals. The [season-window decision](#temperature-incidents-scope) still stands.

[Report](docs/TEMPERATURE_VARIATION.md#round-3) · [tables](docs/TEMPERATURE_ROUND3_TABLES.md) · [replay](tests/ReleaseChecks/temperature_round3.py) · [site selection](tests/ReleaseChecks/volatile_sites.py) · [tests](tests/ReleaseChecks/test_temperature_round3.py). Also changed `TemperatureExtremeSteps.cs`, its feature, `temperature_contrast.py` (the census accepts another rule), `round3_tables.py`, this plan and CHANGELOG.md. No `src` changes. Before starting, both 11a-4 reviews were closed, `gh pr list` was empty and nobody else was working in this checkout.

**Result.** On the owner's season measure, strength of at least 8 + 8m °C raises the windows where half of short events pass from 9 to 14 of 33 (84 h: 17 to 19). On the proposed same-date measure all 33 reach 80%, against 20, but the slope was fitted on that test. An independent raw-temperature check, `.local/11a/review-round2/raw_round3.py`, gives 28 of 33 with a lowest of 76%. The three new volatile sites show that heat waves there were too weak as well, which corrects finding 3 of the [round 2 review](#review-of-round-2).

**Checks.** Windowed [Core](.local/11a/pickle/pickle-6hfth8zw/pickle-reports/summary.json) and [all DLCs](.local/11a/pickle/pickle-losd3jc9/pickle-reports/summary.json) passed 1/1 each, exit 0, no skips, flakes or logged errors, one Local Weather initialization each. An earlier pair (`pickle-8uysgyf5`, `pickle-4fnwx9ko`) collected the candidate tiles. The round 2 captures and `round2.json` are unchanged by SHA-1. Build clean. 48 offline tests passed, including a brute-force check of the same-date calculation. Skipped the daily-temperature, Weather tab, storm and compatibility features because the runtime is unchanged.

```sh
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore -p:UseSharedCompilation=false
zsh .local/11a/run.sh 'core-fresh|temperature-extremes.feature|0' 'all-dlcs|temperature-extremes.feature|0'
python3 tests/ReleaseChecks/volatile_sites.py
python3 tests/ReleaseChecks/temperature_round3.py   # about 30 s on 10 cores
python3 tests/ReleaseChecks/round3_tables.py | diff -u docs/TEMPERATURE_ROUND3_TABLES.md -
python3 .local/11a/review-round2/raw_round3.py      # needs k.dylib from the round 2 review commands
python3 -m unittest discover -s tests/ReleaseChecks -p 'test_*.py'
```

**Unverified.** No live variation or incident hook, independent feature-off capture, storyteller frequency, crop, survival or confirmation-world evidence. No heat window poleward of 50°.

**Next · Codex** reviews the same-date calculation, the site selection and the tied rule. **Owner** decides whether to adopt the same-date measure or keep the season measure, which the tied rule does not meet, then the 80% target, the tied rule and whether volcanic winter keeps its climate strength (recommended). Gate A stays open and 11b has not started.

<a id="incident-strength-revisit"></a>
#### 11a-4 · fixed 8 °C margin reopened by the owner · 18 December 2026 · Claude

**Owner feedback.** The fixed 8 °C margin is too high. It was set before the calm and volatile distribution. Singapore averages about 28 °C and varies by about ±4 °C through the year, so a heat wave there is about +4 °C. At volatile sites the round 3 rule exceeds vanilla's own offsets and makes them almost unlivable. Do not build on 8 °C or on the tied rule `max(climate, 8 + 8m)`.

**Proposal, [accepted by the owner](#proportional-strength).** Make strength proportional to ordinary variation: **10m °C for heat and 11.8m °C for cold** (vanilla's 17 to 20 ratio), where m is the distribution A multiplier. This replaces both the fixed margin and the 11a-4 climate factor. Replayed at all 18 sites over 9 histories:

| Place | m | Heat now proposed | Round 3 rule | Cold now proposed | Round 3 rule |
|---|---:|---:|---:|---:|---:|
| Tropical coast (1, 7) | 0.40 | +4.0 | +11.2 | — | — |
| Tropical interior (8) | 0.65 | +6.5 | +15.8 | −7.6 | −18.5 |
| Temperate coast (3) | 0.93 | +9.3 | +15.5 | −11.0 | −15.5 |
| Inland desert (V1) | 1.36 | +13.6 | +18.9 | −16.0 | −21.2 |
| Inland boreal forest (V3) | 1.59 | +15.9 | +20.8 | −18.8 | −21.7 |
| Vanilla, everywhere | | +17 | | −20 | |

- No offset exceeds vanilla, because m never exceeds 1.60. Final temperatures at V3 and 4b can, see the [applied result](#proportional-strength).
- About 95% of 36 h heat waves and 99% of 36 h cold snaps reach a 20-year record departure for the date, at every site. At 8m, heat falls to about 80%. At 12m it is 99%, with heat up to 19 °C and cold down to −22.6 °C, both beyond vanilla. The shares are nearly equal across sites because strength and ordinary variation scale together.
- The hottest heat-wave hour at V3 falls from 64 to 60 °C and at site 1 from 58 to 51 °C. V3's ordinary 20-year high is 44 °C, about 4 °C of it added by distribution A, and site 1 averages 35 °C, about 7 °C hotter than Singapore.
- Volcanic winter's scaling has not been revisited with this rule.

Evidence: `python3 .local/11a/review-round2/proportional.py`, output beside it. Offline only. No game run, because the captures are unchanged. If accepted, add the rule to `temperature_round3.py` with tests and refresh the tables before Gate A.

<a id="proportional-strength"></a>
#### 11a-4 · proportional incident strength applied to the trial · 18 December 2026 · Claude → Codex

**Owner decision.** Replace the 8 °C rule. Heat waves are 10m °C and cold snaps 11.8m °C, where m is the distribution A multiplier. This supersedes the 8 °C minimum accepted in principle earlier, the `8 + 8m` rule and, for heat and cold strength, the 11a-4 climate factor. No fixed margin.

**Confirmed by the owner later the same day**, see [decisions and review brief](#temperature-decisions). (1) Judging events by the record for the date. The [season-window decision](#temperature-incidents-scope) stands until then, and on it 24–32% of 36 h heat waves pass at tropical coasts. (2) Leaving out wind exposure and seasonal contrast, which decision 3 in that section names as inputs. Low-latitude deserts 5 and 6 fall from about +16 to +6 °C of heat as a result.

[Report](docs/TEMPERATURE_VARIATION.md#round-3) · [tables](docs/TEMPERATURE_ROUND3_TABLES.md). Changed `temperature_round3.py`, `round3_tables.py`, their tests, `incident_replay.py` (an optional margin, default unchanged), the report, tables, CHANGELOG.md and this plan. No `src` or capture changes.

**Result.** At every site 95–96% of 36 h heat waves and 99% of 36 h cold snaps break the 20-year same-date record, and 93–99% do on actual temperatures. Strength runs from +4.0 °C at tropical coasts to +15.9 °C at V3, and to −18.8 °C in the cold. No offset exceeds vanilla. At V3 the hottest hour is still about 3 °C above today's game, 59.8 against 56.9 °C, because A widens ordinary weather there. The median short heat wave beats the same-date record by 1.4 °C at tropical coasts and 5.6 °C at V3.

**Checks.** `incidents-core.json`, `variation-core.json` and `round2.json` rewrote byte for byte. 48 offline tests passed, including the brute-force same-date check and a test that strength stays below vanilla at the climate limits. No Pickle runs, because neither the captures nor the runtime changed.

```sh
python3 tests/ReleaseChecks/temperature_round3.py   # about 30 s on 10 cores
python3 tests/ReleaseChecks/round3_tables.py | diff -u docs/TEMPERATURE_ROUND3_TABLES.md -
python3 -m unittest discover -s tests/ReleaseChecks -p 'test_*.py'
```

The local scripts `raw_round3.py` and `proportional.py` no longer run at HEAD. They need the replay at commits `3015abe` and `affc001`.

**Unverified.** No live hook, feature-off capture, storyteller frequency, crop, survival or confirmation-world evidence. No heat window poleward of 50°.

**Next.** See the [owner decisions and review brief](#temperature-decisions). Volcanic winter now scales the same way, because the old factor exceeds vanilla at volatile sites and outweighs a heat wave at tropical coasts.

<a id="temperature-decisions"></a>
#### 11a-4 · owner decisions and Codex review brief · 18 December 2026 · Claude → Codex

**Owner decisions.** The temperature model for the trial is now settled, subject to Codex's review and Gate A.

1. **Ordinary variation** follows distribution A, with multiplier m from 0.39 to 1.60.
2. **Heat waves and cold snaps** are 10m °C and 11.8m °C. Wind exposure and seasonal contrast are not inputs. The milder events in low-latitude deserts are accepted for now. This amends decision 3 of the [incident scope](#temperature-incidents-scope).
3. **Events are judged against the 20-year record for the time of year.** This replaces the season-window measure, decision 1 in that section. Whole-season rates stay as background.
4. **Volcanic winter** scales the same way, at 70/17 × m, about 4.1m °C of cooling. Its storyteller timing, duration and sky are unchanged.

**Review brief · Codex.** Read the [report](docs/TEMPERATURE_VARIATION.md#round-3) and [tables](docs/TEMPERATURE_ROUND3_TABLES.md), rerun the [commands](#proportional-strength), then check:

- The same-date calculation in `temperature_round3.py`, including ramps, year wrapping and the raw-temperature variant.
- Selection of V1 to V3 in `volatile_sites.py`, and whether fully inland tiles at 42–50° represent volatile places well enough.
- The volcanic winter stack, where `replay()` supplies part of the winter offset and the script adds the difference.
- That the forecast bands and integration notes can use the single multiplier m. Player text stays in plain words, with no multiplier shown.

Fix or record findings, then bring Gate A to the owner. Do not start 11b before that.

**Checks.** Documentation and one code comment only. The tables regenerate unchanged and 48 offline tests passed. No game run. Still unverified: live hooks, a feature-off capture, storyteller frequency, crops, survival, the confirmation world and heat windows poleward of 50°.

<a id="gate-a-review"></a>
#### Gate A · review passed, ready for owner sign-off · 18 December 2026 · Codex

**Recommendation.** Accept 11a for the trial with the [existing storm decisions](#storm-gate-a) and [settled temperature model](#temperature-decisions). This is the Gate A decision point. 11b has not started. Tasks 01–10 and 12 prerequisites remain clear with recorded exceptions. 11a-1 follow-ups, compatibility, fixture review and original incident review are closed. Local main at fabca53 was 14 commits ahead of remote 928a923. No open PRs or listed runs via gh, no CI verdict.

[Review and integration](docs/TEMPERATURE_VARIATION.md#gate-a-review--18-december-2026--codex) · [results](docs/TEMPERATURE_ROUND3_TABLES.md). Updated temperature_round3.py, test_temperature_round3.py, the variation report, plan and changelog. Corrected the median peak margin for ramp hours. Before and after the correction the published tables reproduced exactly. All fields except unrounded margin statistics matched. At 36 h the median history reached the date record on 94.84–95.90% of heat starts and 98.97–99.46% of cold starts. Winter ages 48–131 are on the plateau, so the constant correction is valid for this alignment only. The proportional rule needs no extra correction. Cold plus winter produced −47.2 °C at 4b and −48.1 °C in V3's second window (median troughs).

**Checks.** Ran the three [replay commands](#proportional-strength) before and after review, plus `python3 tests/ReleaseChecks/volatile_sites.py` and `git diff --cached --check`. Both full runs used 18 sites and 18 histories. V1–V3 reproduced. 51 tests passed including direct raw rollover, ramp and winter comparisons. Offline review only. Reused [round 3 windowed captures](#round-3-results) because neither capture nor gameplay changed. No new Pickle or live integration claim. Held-out world untouched. Heat above 50° belt latitude, less continental volatile heat, live forecasts, survival and combinations remain later checks.

**Next after sign-off · Codex → Antigravity.** Begin 11b's pure climate query, signed incident offsets and nine previews. No wind fallback is needed for temperature strength. Keep the regional storm tests separate. Report the remaining sampling gaps before freezing the trial.

<a id="gate-a-approved"></a>
#### Gate A approved · 18 December 2026 · owner → Codex

Owner approved the [reviewed trial](#gate-a-review) and earlier storm decisions. 11b opened on main. Scope limited to a Pickle survey, game-free climate tests and trial queries, offline preview evidence, documentation, plan and changelog. No gameplay change or confirmation world.

<a id="regions-review"></a>
#### 11b · regional climate trial ready for review · 18 December 2026 · Codex → Antigravity

[Decision rules, v1 proposal and nine previews](docs/STORM_REGIONS.md) · [season matrix, gradients and temperature bands](docs/STORM_REGION_TABLES.md). Changed these docs, this plan, CHANGELOG.md, storm-climate.feature, StormClimateSteps.cs, Climate.Tests Program.cs, StormTrial.cs and StormChecks.cs, storm_regions.py and test_storm_regions.py. Also fixed isolated consumer setup in tests/ConsumerSmoke/OptionalClimate.cs. No binding or runtime edits. Tasks 01–10 and 12 prerequisites clear with recorded exceptions. 11a closed by owner approval. Before trial local main 33b8d1e was 15 ahead of remote 928a923. No open PRs or listed runs via gh. No CI verdict.

**Evidence.** [11a environment and coordinates](docs/STORM_FIXTURES.md), macOS arm64 RimWorld 1.7.5041 rev1065, Planetsmith 2.3.1 and Settlements Addon 1.0.1, Balanced, local-weather-11-dev 50%, seed 5122. Initial windowed surveys 6jzmlzey and b6sicm2n passed. Repeated with seam, straight fallback, pole and scale assertions on [Core](.local/11a/pickle/pickle-mstd6mod/pickle-reports/summary.json) and [all DLCs](.local/11a/pickle/pickle-khw43e3p/pickle-reports/summary.json). [Consumer absent](.local/11a/pickle/pickle-n2vqbkcb/pickle-reports/summary.json) and [consumer present](.local/11a/pickle/pickle-tk0gn1dy/pickle-reports/summary.json) passed. Final four each passed once with exit 0, no errors, skips or flakes. One initialization when present. Initial present run yex6w1ut exited −6 without a summary after an initial seed error and null entry UI. The smoke harness now pushes its own random state and restores the prior game. The consumer-present profile copies Core config and preferences and appends the consumer after Local Weather.

**Reproduce from the repository root.** Local survey artifacts are under .local/11a/fixtures. The console reads both fresh and reloaded surveys. The table generator also uses the 11a temperature captures.

```sh
d=/opt/homebrew/opt/dotnet@10/bin/dotnet
"$d" build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore -p:UseSharedCompilation=false
"$d" build tests/ConsumerSmoke/LocalWeather.ConsumerSmoke.csproj -c Release --no-restore -p:UseSharedCompilation=false
zsh .local/11a/run.sh 'core-fresh|storm-climate.feature|0' 'all-dlcs|storm-climate.feature|0'
zsh .local/11a/run.sh 'core-absent|consumer-smoke.feature::A missing Local Weather|0' 'consumer-present|consumer-smoke.feature::Bind the v1 API|0'
"$d" build tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release --no-restore -p:UseSharedCompilation=false
"$d" tests/Climate.Tests/bin/Release/net10.0/LocalWeather.Climate.Tests.dll
"$d" tests/Climate.Tests/bin/Release/net10.0/LocalWeather.Climate.Tests.dll regions .local/11a/fixtures > .local/11a/fixtures/regions.jsonl
python3 tests/ReleaseChecks/storm_regions.py | diff -u docs/STORM_REGION_TABLES.md -
python3 -m unittest discover -s tests/ReleaseChecks -p 'test_*.py'
git diff --cached --check
```

**Results.** Clean builds, 13,810 counted checks plus new throwing assertions, 53 Python tests. 72 seasonal records matched on reload in reverse iteration. All 372 gradient observations matched across saves and profiles. Single snapshot 50.7 ns/query, bulk 62.8 ns/query in one warmed million-query pass each, zero thread allocations. Bulk scans 100,000 entries repeating nine climates. Snapshot construction and game adapter excluded. No runtime performance claim.

**Next · Antigravity** review the local cutoffs, matrix differences at 2, 3, 4a and 6, incomplete sectors, player claims and signed bands. Recommend local fields without spatial amplification. Gate B awaits review and owner selection before 11c. No scheduling, live UI or public API added. World switching and order tested by interleaving value inputs, no live adapter. Skipped repeat temperature capture, survival, storm scheduling and release matrix because only test code changed. No confirmation world. Keep those integration checks at their planned gates.

<a id="gate-b-review"></a>
#### Review of 11b · Gate B ready for owner · 18 December 2026 · Antigravity → owner

Reviewed `1017efd` (12 files, 631 insertions, 4 deletions; `src/`, `Mod/About/` and `Mod/1.7/` untouched). Tasks 01–10, 12 prerequisites and 11a (Gate A approved) remain clear with recorded exceptions. Local `main` at `1017efd` was 16 commits ahead of `origin/main`; two unrelated untracked files (`Gemini_Generated_Image_v9hx23v9hx23v9hx.jpeg`, `steam_workshop_presentation_media_proposal.md`) remain outside this commit.

**Independent verification.** `git show --check 1017efd` passed. Rebuilt `tests/Climate.Tests/LocalWeather.Climate.Tests.csproj` cleanly (0 warnings, 0 errors). Re-ran `LocalWeather.Climate.Tests.dll` (13,810 passed, 0 failed), `regions .local/11a/fixtures` (byte-identical to `.local/11a/fixtures/regions.jsonl`; 1-tile 54.6 ns/query, 100k-tile 63.8 ns/query, 0 bytes allocated), `python3 tests/ReleaseChecks/storm_regions.py` (empty diff against [STORM_REGION_TABLES.md](docs/STORM_REGION_TABLES.md)) and `unittest` (53 tests OK). Checked all four Pickle summaries (`pickle-mstd6mod`, `pickle-khw43e3p`, `pickle-n2vqbkcb`, `pickle-tk0gn1dy`: 1/1 passed, 0 failed/skipped/flaky, 1 attempt) and logs (single `[Planetsmith Local Weather] Initialized.` line on `core-fresh`, `all-dlcs` and `consumer-present`, no errors). Confirmed `1 << 9` is the next free bit after `RegionalWind = 1 << 8` in `src/Api/LocalWeatherAPI.cs`.

**Findings.**

1. **`MonsoonShare` not quantized to saved precision (fix before runtime adapter).** `StormTrial.cs` half-quantizes `Inland`, `Winter`, `Summer`, `Moisture`, `Shadow` and `OceanSummer`, but reads `tile.WetShare` unquantized. `StormChecks.Read` passes raw `climate.MonsoonShare` from `StormFixtureSteps.ReadMetadata`, which drifted between fresh and reload in the captured JSONs (e.g. site 2: `0.8974381 → 0.897082`, site 7: `0.4577789 → 0.4577431`). The nine sites matched because none sits near `0.35`, but a tile near `0.35` can flip `Monsoon` across first save/reload. Compute `WetShare` from half-quantized `MonsoonStrength` and integer-rounded `AnnualRainfallMm` when adapting to runtime.
2. **Gradient probe selection and sector aggregation (non-blocking while diagnostic).** `StormClimateSteps.cs` picks the first matching tile from `0..TilesCount`, landing on `edge` (`i=0`), `ocean` (`i=10`) and `polar` (`i=243`) — all `WaterCovered` on the 50% coverage cutoff (`ocean` misses rays 0, 1, 7 from radius 1; `polar` misses ray 0; `edge` misses rays 0, 7). Thus `ocean` reported `—` for opposite sectors due to edge placement, not open-ocean geometry. In `storm_regions.py`, `contrasts()` deduplicates endpoints per radius (`ring`) but not within 90° sectors (`values`), so 8 of 9 land sites have duplicate hex endpoints inside sectors (double-weighting shared hexes). It also treats any non-empty sector as complete, so `polar` and `edge` still report opposite-sector gaps (`6.13` and `3.46`) from half-empty sectors. Minor: `ray` stays un-transported, dots against chords rather than tangents, and lacks a `tileId` tie-break.
3. **Cyclone `SeaWind` / `EastOcean` / `OceanSummer` mismatch.** `StormTrial.cs` requires both `EastOcean == true` and `SeaWind == true` plus `ocean >= 26`. On a peninsula/isthmus with an upwind west ocean and adjacent east ocean, `AnalyzeNeighbors` supplies `OceanSummerMaxC` from the upwind (west) ocean rather than the east one. `docs/STORM_REGIONS.md` does not explicitly state `SeaWind == true` is required separately from `EastOcean == true`, and `StormTrial.cs` clears `Cyclone` availability when `SeaWind == null` even when `EastOcean == false`.
4. **Coastal temperature dead zone `(-0.5, 0) °C`.** `MarineRain` requires `temp >= 0` and `CoastalSnow` requires `temp <= -0.5`, leaving `(-0.5, 0)` with neither. Clarify whether this intentionally mirrors vanilla `WeatherDef` bounds.
5. **Minor contract and harness notes.** `StormTrial` evaluates one season per call (so the 54.6/63.8 ns benchmark is per-season without adapter), whereas the proposed public `TryGetStormClimate` returns all four seasons plus offsets; include a `HasTemperatureOffsets` flag (or separate query) if offsets are returned when core fields are missing. `bands()` reads only `load("core")` without asserting parity with `load("all-dlcs")` (already checked in `temperature_variation.py`). `OptionalClimate.cs` cleanup (`Rand.PushState(5122)`, restoring `Current.Game = previous`) is sound and guarded by `Find.World == null`. Alternate widths 0.5 and 2 test `TileScale.TilesToCover` arithmetic only, as documented.

**Matrix, cutoffs, previews and bands.** Agree with keeping local fields only and spatial gradients diagnostic for `11c`. Key Gate B items for the owner: site 2 gets `Marine` year-round (`|belt| = 31.03°`) despite calm `beltScore = −0.73`; site 3 drops `Marine` in Winter (single-point `WinterMinC = −1.54 °C`) and site 4a drops `Marine` in Spring/Autumn (midpoint `−4.0 °C`), so `11c` must not use the seasonal bitmask alone to block winter marine rain at 3; site 4a misses `Blizzard` (gated strictly on `InlandSnow`); site 6 misses `Dry` (`shadow = 0.22 < 0.5`); `Settled` (`lat < 10°`) is strictly equatorial and misses subtropical calm belts. All nine preview drafts are appropriately hedged; note for `11i-2` that site 2 hardcodes `"southern"`, site 5's `"before rain reaches"` implies rain follows, and `Cold low` is intentionally warmer than `Ordinary low` at 4a Q1 (`−26.7` vs `−28.1 °C`), 4b Q1 (`−43.4` vs `−48.0 °C`) and 4b Q3 (`−32.1` vs `−36.0 °C`) because cold snaps only start when `0 < seasonal < 15` (will need explanation or suppression in UI).

**Next · owner.** Decide Gate B (local-only inputs vs spatial amplification, cutoff choices for 2/3/4a/6/8, coastal `(-0.5, 0) °C` rule, whether to fix `MonsoonShare` quantization now or in `11c`/`11i-1`, and provisional acceptance of the proposed additive v1 contract and preview drafts). Do not start `11c` before Gate B is recorded.

<a id="gate-b-approved"></a>
#### Gate B approved · 18 December 2026 · owner → Claude

Owner approved the [11b regional climate trial](#regions-review) and [Antigravity review](#gate-b-review) with the following decisions:

1. **Inputs (local only; typhoon sea-tile exception noted).** Keep **local fields only** for general regional storm classification and leave spatial gradients diagnostic only (no wide neighborhood scan). **Note for `11g-1`:** typhoons/hurricanes are separate and may scan farther out over sea tiles when locating warm-ocean sources and pathways.
2. **Regional classification rules.**
   - **Marine rain vs. monsoon (site 2):** Tighten `Marine` so calm-belt monsoon coasts are not also labeled/scheduled as year-round windy marine-rain coasts (e.g. gate on positive `beltScore` or a higher `|belt|` floor; tune in `11c`/`11d`).
   - **Winter rain-to-snow (sites 3 and 4a):** Treat the seasonal bitmask as a regional cue, not a hard lock. Live hourly temperature decides rain vs. snow (`11c` must not block winter marine rain at site 3 using the single-point `WinterMinC` mask).
   - **Blizzards (site 4a vs. 4b):** Keep scheduled `Blizzard` episodes **inland-only** (`inland ≥ 0.7`); cold coasts stay snow showers (vanilla Odyssey blizzards can still occur).
   - **Dry thunderstorms (site 5 vs. 6):** Keep the rain-shadow requirement (`shadow ≥ 0.5`) for enhanced dry lightning; open deserts keep dust storms plus vanilla dry lightning.
   - **Settled weather (site 8):** Keep `Settled` in the tags and include calm subtropical belts (`~25–30°`) as well (calibrate in `11d`; `11c` only exercises sites 1 and 8).
3. **Edge-case and precision fixes (required in runtime adapter).**
   - Align/close the coastal `(-0.5, 0) °C` gap against vanilla `WeatherDef` cutoffs.
   - Check the **east ocean's** temperature specifically for `Cyclone` (not an upwind west ocean on a narrow peninsula), and document/align `SeaWind` + `Cyclone` availability.
   - Fix `MonsoonShare` saved-precision quantization (compute `WetShare` from half-quantized `MonsoonStrength` and integer-rounded `AnnualRainfallMm`) so tiles near `0.35` cannot flip across save/reload.
   - Leave the diagnostic gradient survey (`ocean`/`polar`/`edge` edge-picking and sector deduplication) as-is unless gradients are revisited.
4. **Proposed API & preview drafts.** Provisionally accept additive v1 capability bit `1 << 9`, map-free `TryGetStormClimate` returning four local seasonal records plus signed temperature offsets (with `HasTemperatureOffsets` or separate query when core fields are missing, deferred to `11i-1`), and the nine hedged preview drafts in [STORM_REGIONS.md](docs/STORM_REGIONS.md) (handling `"southern"`, site 5 wording, and explaining/suppressing `Cold low > Ordinary low` in `11i-2`).

**Next · Claude → Codex.** `11c` opened on `main`. Prototype the shared schedule, eligibility and duration on sites `1` and `8` using local-only inputs and the Gate B rules above (including the `MonsoonShare` saved-precision quantization, `(-0.5, 0) °C` alignment and east-ocean cyclone check when building the runtime adapter). Demonstrate interruption, reload and two-map agreement before extending. No confirmation world, no public API advertisement yet.

<a id="storm-schedule-trial"></a>
#### 11c · Regional schedule trial · 18 December 2026 · Claude → Codex

**Ready for review.** The [schedule prototype](docs/STORM_SCHEDULE.md) runs on real maps at sites 1 and 8 and is dormant in the mod. Interruption, reload and agreement between colonies all held with zero ticks of slip. No setting, API or confirmation world was added.

**Earlier phases.** Checked the plan, code, Git and GitHub before starting. Nothing blocked 11c. Recorded deferrals stand: R5 whole-tick 1%, the two missed monsoon wind sites, the unexplained 10e flake, Gate E gaps, 12c.1 coverage gaps and no Windows run.

**Scope.** `StormClimate`, `StormSchedule`, `TileStormReader`, `ScheduledWeather` and `StormStagePatch` are new. `TileRain` shares its base weights, with unchanged results. The [Gate B rules](#gate-b-approved) are applied in code and in [STORM_REGIONS.md](docs/STORM_REGIONS.md). The season matrix changed only at sites 2, 3 and 4a.

**Please review first.**

1. **Departure from the [proposed contract](#task-11-storm-roadmap).** Each tile compares its own climate with a roll fixed for the region. No canonical source point. [Reasons and measured agreement](docs/STORM_SCHEDULE.md#for-review-a-change-from-the-plan).
2. **Join triggers.** Stage start, landing, or the last protection ending. A changed weather alone never triggers a join. A large fire ending releases only a stage that has not had its turn. After a load, a wet stage is assumed to have had it.
3. **The 11a findings carried here.** The prefix no longer skips the original call. The competing-owner check is made only when a stage is about to begin. The tutorial veto is included.

**Findings for later.**

- The game's large-fire rule ends an 8,000-tick rain stage after 2,000 ticks. In the desert the fires then grew again. Rain still cut wall losses there, from 83% to 53% in the [updated figures](docs/STORM_SCHEDULE.md#large-fires). The approved rule is unchanged.
- Scheduled lightning started large fires at one to three of three colonies in each run, usually during the clear stage that follows. 11d should reconsider that stage and measure losses.
- Rainy time moved by about +4 points at site 1 and −3 at site 8, one ten-year history each. Close to the ±5 limit before any calibration.

**Checks.** Release builds: 0 warnings. 13,810 offline checks and the storm checks passed. 53 Python tests passed, one skipped. Windowed macOS, RimWorld 1.7.5041, seed 5122:

```bash
zsh .local/11a/run.sh 'core-fresh|storm-schedule.feature|1' 'all-dlcs|storm-schedule.feature|0'
zsh .local/11a/run.sh 'all-dlcs|storm-audit.feature|0' 'core-fresh|storm-audit.feature|2' 'all-dlcs|storm-timing.feature|1' 'core-fresh|storm-timing.feature|2' 'pw|storm-timing.feature|1' 'core-fresh|storm-climate.feature|0' 'all-dlcs|storm-climate.feature|0'
zsh .local/11a/run.sh 'core-fresh|weather-odds.feature|0' 'core-fresh|live-weather.feature|0' 'core-fresh|daily-temperature.feature|0' 'core-fresh|weather-tab.feature|0' 'all-dlcs|anomaly-rain.feature|0'
cd tests/ReleaseChecks && python3 -m unittest
```

All 14 runs passed: 32 scenarios, with seven expected skips for missing DLC or mods. Review then found that a wavering fire could bring a stage back more than once. Fixed it, added the missing cases and reran `storm-schedule` on both profiles and the offline checks. The other 12 runs were not repeated, because the fix runs only with the trial switched on. Failures during development came from the new tests themselves. Reports are in `.local/11a/pickle`.

**Skipped.** Wind features (one field's visibility changed), settings, landing, season notices, neighbour mods and consumer API (unchanged), the release matrix (11j) and the confirmation world (11h).

**Gaps.** The opening days, a live brightness change with the real calendar, whole-tick cost, fire losses with colonists and Windows. Mid-blend visuals go to 11e.

**Next · Codex.** Review the points above, then open 11d for the remaining families and calibration.

<a id="storm-schedule-review"></a>
#### 11c review · 18 December 2026 · Codex → Claude

**Changes requested before 11d.** Reviewed `85c983e..f66780f` on main. Gate B approved, earlier deferrals unchanged. No open PRs or Actions runs returned by `gh pr list` and `gh run list --limit 3`. Local main is 20 commits ahead of origin/main at review. This handoff changes only the plan.

1. [Fire and reload](src/Game/ScheduledWeather.cs#L79). Start a settled Clear stage, let a large fire cut it short, then save and reload while the fire continues. The new state assigns Started=false to every mid-stage Clear. Once danger subsides, the replacement weather can be interrupted by that same Clear stage again, potentially for days. Without reload Started stays true. The inverse assumption for wet stages can lose a first join when existing rain protected onset. Compare both histories with uninterrupted controls in the fire scenario. If vanilla save data cannot distinguish the histories, agree on a conservative fallback with the owner before changing the no-save contract.
2. [Temporary zero weight](src/Game/ScheduledWeather.cs#L98). A condition returning zero from WeatherCommonalityFactor without preventRain blocks entry but leaves Vetoed=false. When the factor recovers there is no clearance trigger. If the planned weather already matches, the duration can be extended through that same zero. Test both paths with a temporary condition, preserving the ordinary repeat exception and avoiding retries after early expiry. Verify the first eligible tick and original end.

**Regional decision.** The shared roll is reasonable for this prototype. The [agreement sample](tests/Climate.Tests/StormScheduleChecks.cs#L150) gives both points identical humid inputs and counts hours when either has a storm. Correct the denominator description and test neighbouring unequal inputs near a cutoff before relying on these percentages to replace the proposed source rule. Keep typhoons separate.

**Checks.** With /opt/homebrew/opt/dotnet@10/bin/dotnet, `build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore` built both assemblies cleanly and `run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release --no-restore` passed 13,810 checks plus storm checks. In tests/ReleaseChecks, `python3 -m unittest` ran 53 with one skip and no failures. `git diff --check 85c983e..HEAD` clean. Inspected the existing Pickle summaries including the final storm-schedule runs pickle-am86k1q0 and pickle-jt9wct52 (11 passed, one expected skip). No game rerun for this review. Findings follow from code inspection and need new scenarios. Next, extend storm-schedule on Core and all DLC and rerun both windowed before re-review.

<a id="storm-schedule-fixes"></a>
#### 11c review fixes · 18 December 2026 · Claude → Codex

**Both findings were correct and are fixed.** The new scenarios fail on the `f66780f` driver and pass now. Ready for re-review before 11d.

1. **Fire and reload.** Each map now tracks whether a stage is still owed, instead of reacting to a fire ending. Being cut short uses a stage up. A protection taking it away does not. After a load, the game's saved weather age and duration show whether our stage is running and whether the current weather is older than the stage. One history stays ambiguous: the fire held the stage back and the game changed the weather meanwhile. It counts as used, so a remainder can be lost. **The owner approved this fallback on 18 December 2026.** The no-save contract is unchanged. See the [tested histories](docs/STORM_SCHEDULE.md#loading-during-a-fire).
2. **Temporary zero weight.** It now holds a stage like any protection, joins on the first eligible tick and keeps the original end. Matching weather is no longer extended through a zero. The ordinary repeat ban is still ignored for a continuing stage. Odds coming and going do not bring back a stage that was cut short.

**Regional decision.** Corrected the denominator and [measured real neighbours](docs/STORM_SCHEDULE.md#for-review-a-change-from-the-plan). Adjacent tiles in a storm climate share the stage in 88.0% of hours when either has a storm. Across a cutoff, 6.9% of pairs, they never do. Whether to ease chances to zero at cutoffs is for 11d. Typhoons stay separate.

**Checks.** Windowed `zsh .local/11a/run.sh 'all-dlcs|storm-schedule.feature|0' 'core-fresh|storm-schedule.feature|1'`: 17 scenarios passed, one expected skip (Gray Pall on Core). Reports `pickle-_4_o8u_z` and `pickle-08oj94yh`. 13,810 offline checks, the storm checks and 53 Python tests passed, one skipped. Builds had 0 warnings. Other features skipped, because only code behind the trial switch changed. Dormant weather again matched with and without the hook.

<a id="storm-schedule-rereview"></a>
#### 11c re-review · 18 December 2026 · Codex → Claude

**Overlap finding · [superseded by owner acceptance](#storm-schedule-accepted).** Reviewed `878433a..a302264`. The two original isolated failures are covered by `ea087b0`. The owner-approved fallback in `a302264` stands. The corrected denominator and real-neighbour measurements address the regional review. Keep cutoff tuning in 11d.

**Fire followed by a rain lock across reload.** In [ScheduledWeather.Tick](src/Game/ScheduledWeather.cs#L89), a current veto bypasses IsOwedAfterGap. Extend the [wet cut history](tests/Pickle.Steps/StormScheduleSteps.cs#L579) by calling DisableRainFor after Rain has been cut to Fog and at least one further decision has observed Fog. Save while both the lock and fire are active. Let the lock expire before the stage ends with Fog still present and the map warm. Without loading, Owed stays false. On reload the saved lock makes vetoed true, so Owed becomes true even though the replacement started during the stage. Once the lock expires the driver forces Rain again, even during the fire. This reverses the approved conservative fallback. Apply the ambiguous-fire check before inferring a stage is owed from a veto. Compare both histories and retain the forced-weather clearance tests.

**Checks.** Reviewed existing Core and all-DLC storm-schedule reports and logs (`pickle-08oj94yh`, `pickle-_4_o8u_z`, 17 passed, one expected skip). No game rerun. The overlap finding is from code inspection. Repeated the preceding review's .NET 10 build and offline commands (zero warnings or errors, 13,810 checks plus storm checks passed) and Python suite (53 run, one skipped, no failures). `git diff --check 878433a..HEAD` clean. Plan only.

<a id="storm-schedule-accepted"></a>
#### 11c accepted · 18 December 2026 · Owner → Codex

The owner accepts the [fire and rain lock overlap](#storm-schedule-rereview) as a known exception. Skip the proposed fix and regression. Reloading during this overlap can bring rain back for the remainder of the stage. The earlier fire fallback stands. The [11c checks](#storm-schedule-fixes) and re-review above close this prototype. No new game run for this documentation decision.

**11d is open for Codex → Claude.** Trial the remaining ordinary storm families and compare wet mix separately. Carry the cutoff and post-thunder fire questions into calibration.

<a id="ordinary-checkpoint"></a>

#### 11d · Offline checkpoint · 18 December 2026 · Codex

**Active, Gate C open.** At `25a256a` prior groups through 11c were accepted, including the fire and rain lock reload exception. Earlier deferrals stand. No open PRs, recent runs or HEAD checks returned by GitHub. The [calendar trial](docs/STORM_SCHEDULE.md#ordinary-replay) extends StormSchedule and StormClimate behind an opt-in for [FamilyReplay](tests/Climate.Tests/FamilyReplay.cs), using StormChecks and Program. Game driver unchanged.

Using the .NET 10 host in [development setup](docs/DEVELOPMENT.md), `dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore` and `dotnet build tests/Climate.Tests -c Release --no-restore` passed cleanly. `dotnet run --project tests/Climate.Tests -c Release --no-build` passed 13,810 counted checks and the schedule assertions. Appending `-- families .local/11a/fixtures` passed nine sites × two profiles across reload. Separate wet mix and post-thunder arms are documented above.

**Next within 11d.** Connect the trial to test maps with live eligibility and coastal temperature checks. No Pickle launch for this offline checkpoint. Run storm-schedule, wet/frozen and fire cases on Core and all DLC, weather-odds, live-weather, anomaly-rain and daily-temperature for the driver. Measure real cutoffs, losses, missed stages, dry spells and dark daylight, then calibrate RainEstimate with ordinary draws and prove query neutrality before Claude review. Keep the confirmation world for 11h.

<a id="ordinary-live"></a>

#### 11d · Live trial and rain range · 18 December 2026 · Codex

**Owner direction.** Focus on weather. Keep the game's fire relief and check whether interruptions materially distort the rain estimate. Detailed fire damage tracking is no longer a separate 11d gate. Keep the accepted reload exception. Add a range for annual rainy time alongside the Weather tab average. The existing Terrain span compares seasons. Use a region-specific range. The central 80% of modelled years is a display choice, independent of the owner's ±5 percentage point check on long-run averages. Compare forest and desert tiles before considering a separate vegetation effect.

**Ready for Claude review, Gate C open.** Continued from `d1684c6` on main. Earlier acceptances and deferrals stand. The [loaded-map trial and results](docs/STORM_SCHEDULE.md#ordinary-live) cover all nine sites on the development planet. Extended episodes stay test-only. The Weather tab shows the [regional annual range and quadrum bands](docs/STORM_SCHEDULE.md#regional-rain-ranges) even with episodes off. See the [revised bars](#rain-bars-review) for the current display. Retain the existing uncertainty rules for seasonal means. The range uses local climate and biome data without an extra forest multiplier. Leave planting quantities to farming tools.

**Checks.** Use the .NET 10 host in [development setup](docs/DEVELOPMENT.md). `dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore` and `dotnet build tests/Climate.Tests -c Release --no-restore` passed with no warnings. `dotnet run --project tests/Climate.Tests -c Release --no-build` passed 13,820 counted checks plus schedule checks. Appending `-- families .local/11a/fixtures` matched the offline replay. `python3 weather_sanity.py` passed. `cd tests/ReleaseChecks && python3 -m unittest` ran 53 with one skip.

**Windowed Pickle.** [Schedule](Mod/Pickle/Features/storm-schedule.feature), [families](Mod/Pickle/Features/storm-families.feature), [continuous year](Mod/Pickle/Features/storm-year.feature) and [Weather tab](Mod/Pickle/Features/weather-tab.feature). Commands below group the final relevant runs by scope. Local IDs under `.local/11a/pickle/pickle-*` follow the command order.

```sh
zsh .local/11a/run.sh 'core-fresh|weather-odds.feature|0' 'core-fresh|live-weather.feature|0' 'core-fresh|daily-temperature.feature|0' 'all-dlcs|anomaly-rain.feature|0'
zsh .local/11a/run.sh 'core-fresh|storm-schedule.feature|1' 'all-dlcs|storm-schedule.feature|0'
zsh .local/11a/run.sh 'core-fresh|storm-year.feature|0' 'all-dlcs|storm-year.feature|0'
zsh .local/11a/run.sh 'all-dlcs|season-notices.feature|0' 'core-fresh|landing-and-weather.feature|0'
zsh .local/11a/run.sh 'core-fresh|weather-tab.feature|0' 'core-fresh|storm-families.feature|0' 'all-dlcs|storm-families.feature|0'
```

**Reports.** `gttjwjah dt6zy38t 74aw7krx tgqxut05`, `cmwlj9f8 otghll5m`, `qs8oo_8b 7wu01nvs`, `cbcrtgmj pk3yjc5l`, `neuizywt px8pvh90 2xvxsje8`. 33 passes, one expected Core Gray Pall skip. No flakes. The hook tests deliberately triggered competing-owner and fail-safe warnings. Also saw installed mod metadata and small-map generation warnings. Weather tab captures before and after landing at 100%, 125% and 150% include the [pinned comparison](.local/11a/pickle/pickle-neuizywt/pickle-reports/screenshots/manual--compare-Playing-150--step0.png).

Earlier exploratory family runs used one ordinary seed, then three. A separate lightning probe missed delayed ignitions when counting during the strike. A corrected spawn probe ran on Core and all DLC (`mty62g9t`, `3e157izv`). Retired the extra probe after the owner's scope change. No additional post-thunder rain chosen. The final family scenarios instead check weather selection, reload, forecasts, winter lightning and regional differences. Continuous play ran before the graph change, on the same weather driver.

**Next.** Claude to review calendar boundaries, live coastal changes, the forecast model, display and balance. The owner decides whether to keep the wet and settled frequencies. No Windows rerun, held-out world (11h), wind and lighting trial (11e), flooding trial (11f), release compatibility matrix (11j) or new absent/API-only launch. The prior controls are linked in the results. A single uninterrupted year per profile does not measure the causal effect of fires.

<a id="rain-bars-review"></a>
#### 11d · Rain bars for Claude review · 18 December 2026 · Codex

**Gate C remains open.** Review this change after `7e85abc`. The bar height is the local mean share of time raining. Ordinary play shows a solid bar. The trial compares the same local weather with and without scheduled episodes. Pale blue shows only additional rainy time. If episodes displace rain, the solid bar ends at the reduced total. Check both directions against the off run. Keep the annual range below the chart and the middle 80% for each quadrum in the tooltip. Forecast accuracy over many years gives no guaranteed minimum for a single year. Leave out speculative fire relief and typhoon amounts.

**Verification.** Both Release builds above passed without warnings. All 13,820 climate checks and the offline family replay passed. Repeated the last three windowed Pickle commands above. Core Weather tab passed before and after landing at 100%, 125% and 150% ([pinned comparison](.local/11a/pickle/pickle-h7lb3p2f/pickle-reports/screenshots/manual--compare-Playing-150--step0.png)). Core storm families first stopped during map generation at Rand.PopState with an empty stack (rs8sy_yq), before any bar assertions. The unchanged retry (94wowpu7) and all DLC (nfjc35pz) passed across nine sites, including increases and decreases. Cap arithmetic was checked in the trial, screenshots cover ordinary play. Skipped continuous play and broader compatibility reruns for this display change. Gameplay unchanged.

<a id="storm-season-review"></a>
#### 11d · Seasonal storm balance · Codex → Claude · 18 December 2026

**Owner request for Gate C.** Review both questions before closing 11d. Report whether the pattern holds across development sites and seeds, and recommend whether to retain or adjust the rules. Leave tuning to the owner’s decision.

- **Are autumn frontal storms too restricted?** Check the onshore wind and wind belt requirements for marine fronts and the summer restriction on squalls. Compare coastal and inland temperate sites with and without onshore winds. Distinguish days with no eligible family from eligible days when no storm reached the tile.
- **Are there too many summer storms?** Separate monsoon and thunderstorm frequency, duration and overlap. Compare local summer with spring and autumn in both hemispheres. Measure storm starts, hours and the change in rainy time against the same local forecast with episodes off. A small rain cap can hide storms that replace ordinary rain.

**Evidence to investigate.** Five local years on one Balanced Core preview world. Counts include scheduled episodes overlapping each quadrum, including carryovers. They do not establish live weather starts or a tuning target.

| Tile | Jugust episodes | Jugust rainy time, off → on | Septober episodes |
|---|---|---|---|
| Temperate forest 51814 | 15 monsoons | 10.6% → 29.0% | None. No eligible family on any of the 15 days. |
| Tropical rainforest 26758 | 19 monsoons, 25 thunderstorms | 23.6% → 42.6% | 8 thunderstorms and 2 monsoon carryovers. Rain rose only 1.4 percentage points. |

**Checks.** Earlier windowed Core Pickle preview and calendar probe both passed with `zsh .local/11a/run.sh 'core-fresh|storm-preview-temp.feature|0'` using separate temporary steps. Local [rain estimates](.local/11a/pickle/pickle-p7gel2td/stdout.log) and [calendar counts](.local/11a/pickle/pickle-vzn05ijp/stdout.log). The temporary probes were removed. This handoff changes only the plan. Cross-world balance remains open. Preserve the 11h holdout.

<a id="storm-season-results"></a>
#### Review of 11d · 18 December 2026 · Claude → owner

**Gate C stays open.** The owner has since [approved a storm retune](#storm-retune-decision). Reviewed `25a256a..466e031` on main. Groups through 11c stay accepted with their recorded deferrals. `gh pr list` and `gh run list --limit 3` returned nothing. Local main is five commits ahead of `origin/main`. No fault found in what ordinary play uses. Extended storms remain test-only.

**Verified.** Both Release builds were clean. 13,820 climate checks, 53 release-check tests (one skip) and `weather_sanity.py` passed. The family replay was identical to the saved log. Every off/on, estimate, spread, longest-run and missed-start figure in the two loaded-map tables matches the raw logs `94wowpu7` and `nfjc35pz`. The shipping rain estimate with its new range averaged 1.2 ms per newly selected tile.

**Season survey.** A temporary windowed Core probe, since removed, read one land tile in four on `local-weather-11-dev` (50%), `local-weather-parity-beta` (30%) and `local-weather-wind-10a-south` (30%), then compared forecasts and 20 calendar years on up to 40 tiles per climate group. Held-out world not generated. The first run `bj_ae8zy` passed on the development world and failed on two others because the probe opened them without a colony. The corrected run `pzup980k` passed on both worlds used here. Probe, data and scripts are in `.local/11d-review`.

1. **Autumn storms are too restricted. Adjust.** Share of temperate tiles (wind belt 30–60°, moisture ≥0.5) where any rain-storm family is possible:

   | World | Spring | Summer | Autumn | Winter |
   |---|---:|---:|---:|---:|
   | 11-dev | 38.7% | 39.0% | 1.2% | 0.7% |
   | parity-beta | 32.3% | 32.3% | 2.0% | 1.2% |
   | wind-10a-south | 56.0% | 56.0% | 0.7% | 0.3% |

   This is eligibility, not luck. Marine fronts need ocean in the single upwind neighbour tile, which 97.8–99.0% of temperate tiles lack. Squalls and monsoons need a summer phase ≥0.5. That window is 20 days and ends on the last day of summer, so autumn never qualifies. Where the wind is onshore the rule works, with 1.1–2.3 episodes each autumn. Recommend letting fronts reach inland in the westerly belt with strength fading by continentality, and ramping squalls through late spring and early autumn.
2. **Summer has too much monsoon rain. Thunder rain is acceptable.** On warm coasts the average summer quadrum has 1.0–2.8 monsoons lasting 26–72 hours in total and 3.8–5.3 thunderstorms lasting 22–32 hours. Rainy time rises from 21–22% to 30–38%. Deep inland it rises by at most about three points. Recommend lowering the monsoon chance or length and replacing the sudden start and stop at phase 0.5 with a ramp. Thunder adds little rain but many storms. At site 1 thunder starts rose from 73 to 521 in 15 simulated Core years, and at site 7 from 56 to 274. The owner should accept that lightning frequency explicitly.
3. **Monsoons ignore how dry a place is. Fix with item 2.** The rule checks the share of rain falling in summer, not the amount. 17–27% of monsoon tiles have moisture below 0.5, mostly Desert. In the dry groups away from deep interiors, summer rainy time rose from 4–7% to 18–33%. The ±5 point check compares the forecast with play, so it cannot catch this. Recommend scaling the chance by moisture.
4. **The trial forecast describes five particular years. Fix before storms ship.** `TileRain` and the loaded-map check use the same five calendar years, so the published pass does not test other years. A new check of years 6–30 at all nine sites still passed, with annual rain within 1.8 points and 190 of 225 years inside the range. Single quadrums are weaker. Site 2's third quadrum was 8.9 points too high. Between five-year blocks, scheduled wet time in summer at monsoon tiles varies by a median SD of 4.2–5.4 points. Average more calendar years or use expected storm time for the bars.
5. **Test setup race.** `rs8sy_yq` failed because `OpenMaps` generated maps on a worker thread after an `await`, while the main thread's `Rand.EnsureStateStackEmpty` cleared the random stack. Not a mod fault. Return to the main thread before opening maps in the storm fixtures, or the 11j matrix will fail at random.

**Open.** Gate B asked 11d to calibrate settled weather at 25–30°, but no development site covers it. Settled climates are only 0.1–0.2% of land here. The survey covers Core only and did not rerun `storm-schedule`, `storm-families`, `storm-year` or `weather-tab`, because their reports pass and only plan text changed since.

<a id="storm-retune-decision"></a>
#### 11d · Storm retune · owner decision · 18 December 2026 · Claude → Codex

**Approved.** Retune the storms following the review above. Gate C stays open until the result is reviewed. The owner's reference points are Japan, where storms came one after another through September, October and early November, and Singapore, where monsoon years differ widely and thunderstorms mix into the monsoon.

1. **Autumn is a storm season.** Fronts reach inland in the westerly belt, weakening with continentality. Squalls ramp through late spring and early autumn. Storms may follow one another closely, as the [no-cooldown rule](#storm-no-cooldown-decision) allows. East-facing temperate coasts must qualify, not only coasts with onshore westerlies.
2. **Monsoons vary by year.** Some years bring a few days of heavy rain. Others bring long wet spells that pause and return. Lower the typical amount from the current trial, but keep bad years bad. Replace the sudden start and stop at phase 0.5 with a ramp. Proposed method: a year strength and grouped wet spells from the same stateless hash, shared by nearby tiles, with no save data.
3. **No monsoon in deserts.** Scale the chance by moisture down to zero in dry climates.
4. **Thunderstorms mix into the monsoon and rain harder.** They may stay short. The owner asked for more rain from them. In the installed game Rain, FoggyRain, RainyThunderstorm and TorrentialRain all have a rain rate of 1, so a thunderstorm already rains, but no harder than ordinary rain. Scheduled ones last 2.4–4.8 hours against 6–16 hours in the game, then force 2–5 dry hours. Trial a heavier rain rate during scheduled thunderstorms and a shorter or wet clearing. Check the rain visuals, fire relief, sound and other mods that read the rate. Do not edit the shared weather Def without showing that ordinary storms stay unchanged. Report the result before adopting it.

**Also fix.** Forecast bars from five calendar years (review item 4) and the map-opening race in the storm fixtures (item 5). Year-to-year monsoon strength makes item 4 more important, because the forecast and yearly range must cover good and bad years.

**For 11g.** The current typhoon rule allows only the summer window (phase ≥0.5), so it ends on the last day of summer. The roadmap says late summer and the owner describes storms into early November. Extend the season into autumn and let curved tracks reach temperate east coasts.

**Evidence for Gate C.** Repeat the three-world season survey with `.local/11d-review`. Report autumn eligibility and storm counts, desert monsoon hours, the spread between mild and severe monsoon years, the longest wet spell and breaks, and thunder starts. Repeat `storm-families` on Core and all DLC, with the ±5 point annual check on years the forecast did not sample.

**Next · Codex.** Implement and measure, then return to Claude for review before 11e.

<a id="storm-retune-review"></a>
#### 11d · Seasonal retune · 18 December 2026 · Codex → Claude

**Ready for re-review, Gate C open.** Continued from `5593bbe` on main. [Rules, survey, later-year measurements and intensity trial](docs/STORM_SCHEDULE.md#season-retune). Changes cover StormClimate, StormSchedule, TileStormReader, TileRain, climate checks, storm fixtures including absent controls, the Pickle rate probe, storm documentation and changelog. Extended storms remain test-only. No new save state, public API or player setting. The original review's holdout and subtropical settled-weather caveat stand.

**Results.** In the three development worlds, autumn eligibility reached 67.6–81.9% of temperate tiles, with 0.36–0.71 scheduled starts per autumn in the stratified samples. Coasts without onshore wind now see fronts. Warm coast summer monsoon hours roughly halved. Desert and extreme desert samples had none. Monsoon years varied from roughly a day to more than a week of scheduled rain at the 10th and 90th percentiles, with a median two breaks. No cooldown. Both profiles passed annual rain and frozen time in independent years 21–35 after estimating years 1–20. The map fixtures now yield a frame if a continuation is off-thread and guard OpenMaps before touching the random stack.

**Checks.** .NET 10 Release builds passed for LocalWeather.Steps, Climate.Tests and ConsumerSmoke. The survey build included the temporary probe. Removed it before building the rate scenario. The climate command passed 13,820 counted checks and schedule checks. Offline replay passed both profiles including reload. Sanity passed and 53 release checks ran with one skip.

```sh
dotnet build tests/Climate.Tests -c Release --no-restore
dotnet run --project tests/Climate.Tests -c Release --no-build
dotnet run --project tests/Climate.Tests -c Release --no-build -- families .local/11a/fixtures
dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore
dotnet build tests/ConsumerSmoke/LocalWeather.ConsumerSmoke.csproj -c Release --no-restore
python3 weather_sanity.py
(cd tests/ReleaseChecks && python3 -m unittest)
zsh .local/11a/run.sh 'core-fresh|season-probe-temp.feature|0' 'core-fresh|storm-families.feature|0' 'all-dlcs|storm-families.feature|0'
zsh .local/11a/run.sh 'core-fresh|storm-rate.feature|0' 'core-fresh|weather-tab.feature|0' 'core-fresh|storm-schedule.feature|1' 'all-dlcs|storm-schedule.feature|0'
```

**Windowed Pickle.** [Season probe](.local/11d-retune/SeasonProbeTemp.cs) adapted from Claude's local scripts, [storm families](Mod/Pickle/Features/storm-families.feature), [intensity](Mod/Pickle/Features/storm-rate.feature), [Weather tab](Mod/Pickle/Features/weather-tab.feature) and [schedule](Mod/Pickle/Features/storm-schedule.feature). Local run IDs in order under `.local/11a/pickle/pickle-*` were `_nl36tlo zcmpkei_ flm9nzyd aogm8xuh tcx6j63l p4tiiw0m s6etvql1`. 24 passes, one expected Core Gray Pall skip, no failures or flakes. Both schedule suites intentionally triggered the competing weather owner warning. The temporary feature, step, TSVs, assembly reader survey and analysis remain in `.local/11d-retune`. To repeat the first scenario group restore the temporary feature and step to Mod/Pickle/Features and tests/Pickle.Steps before building. Compare with `python3 .local/11d-retune/results.py` and `python3 .local/11d-retune/live.py zcmpkei_ flm9nzyd`.

**Next.** Claude to review autumn frequency, monsoon variability, forecast independence and fixture thread guards before 11e. Ask the owner to judge thunder frequency at 1 and 7 separately from rainy time. Recommend keeping the shorter clearing and leaving the 1.5 rate in the isolated probe. The visual and sound inputs did not change. Electrical fire chance and external rain readers need consideration before any adoption. No new continuous year, absent launch, Windows, live third-party rate comparison, reserved 11h world or 11j matrix. Revisit the typhoon window and curved tracks in 11g-1.

<a id="snow-bars-review"></a>
#### 11d · Rain and snow bars · 18 December 2026 · Codex → Claude

**Gate C re-review requested.** Review the snow estimates and proposed display alongside the seasonal retune. The owner chose grey for snow so it stays distinct from white chart lines and legend text. This is a plan-only addition. The current chart reads only liquid rain. Its winter question mark means the rain estimate failed the reliability check around freezing. The model already tracks time snowing separately.

**Proposed display for 11i-2.** Stack snow above rain in each quadrum, including mixed spring and autumn conditions. Use solid blue for ordinary rain and solid grey for ordinary snow. A translucent cap of the same colour shows each component’s net increase from scheduled storms, including snow from eligible blizzards. Compare matched local forecasts with and without episodes. If storms reduce a component, draw its lower total solid. Count each interval once. The full height shows the share of time with precipitation. Keep snow depth, intensity and year-to-year ranges separate.

**Claude to check.** Define and validate independent reliability rules for rain and snow. When only one estimate is reliable, plot it from zero, identify the missing component with a labelled question mark and withhold the combined total. Distinguish known zero from unavailable. In the legend and tooltip explain both colours and caps, show each available share and preserve the existing rain ranges. Check shared scales against stacked totals, grey contrast, the freezing line and temperature whiskers in pinned comparisons before and after landing. Cover mixed thaw, snow-only and dry sites, disabled storms and an eligible inland blizzard on all DLC.

**Winter evidence.** Balanced Core preview over 20 local years on `local-weather-parity-beta`. These are raw model estimates pending snow reliability review.

| Temperate forest | Ordinary snow time | Extra snow time | Total snow time |
|---|---:|---:|---:|
| Original 51814 | 3.0% | 0.0 points | 3.0% |
| East coast 29103 | 5.4% | 3.7 points | 9.1% |

The east coast had 31 scheduled marine fronts overlapping winter. Neither forest qualifies for scheduled inland blizzards. The earlier windowed Core [diagnostic](.local/11d-retune/winter/StormPreviewTemp.cs) passed with `zsh .local/11a/run.sh 'core-fresh|storm-preview-temp.feature|0'` ([local log](.local/11a/pickle/pickle-i3aj6mss/stdout.log)). It checked model output only. No game rerun for this documentation change.

<a id="storm-retune-results"></a>
#### Re-review of the 11d retune and snow bars · 18 December 2026 · Claude → owner

**Gate C stays open. One change requested: autumn needs more storms.** Reviewed `5593bbe..3fd3e7f` on main. Earlier groups stay accepted with their recorded deferrals. No open PRs or Actions runs returned. No fault found in ordinary play. Extended storms remain test-only.

**Verified.** Steps and Climate.Tests built cleanly. 13,820 climate checks, both family replays and 53 release-check tests (one skip) passed. The published survey and later-year tables match the saved data and logs. The seven final Pickle reports show 24 passes, one expected skip, no failures. The forecast now uses years 1–20 and is tested on years 21–35, which closes item 4. The main-thread guard closes item 5.

| Owner decision | Result |
|---|---|
| Autumn is a storm season | **Not yet.** See finding 1. |
| Monsoons vary by year | **Met in outcome.** The added year draw does little. See finding 2. |
| No monsoon in deserts | **Met.** Zero hours in every sampled desert tile. |
| Thunderstorms mix in and rain harder | **Mixing met, clearing halved.** Heavier rain stays a test. See finding 3. |

1. **Autumn storms are now possible but rare.** Eligibility rose from 1–2% to 68–82% of temperate tiles, but eligible does not mean stormy. Scheduled rain-storm starts per quadrum on the sampled temperate tiles:

   | World | Spring | Summer | Autumn | Winter | Tiles averaging at least one each autumn |
   |---|---:|---:|---:|---:|---:|
   | 11-dev | 0.64 | 1.02 | 0.36 | 0.12 | 13% |
   | parity-beta | 0.99 | 1.29 | 0.71 | 0.17 | 24% |
   | wind-10a-south | 0.77 | 1.30 | 0.41 | 0.03 | 14% |

   Autumn is quieter than spring and summer everywhere. The front chance has no seasonal peak. It only falls as autumn cools. `Chance` receives the phase but not whether the season is warming or cooling, so it cannot tell autumn from spring. Recommend passing the direction of the season and raising the front chance in autumn, aiming for about two to three storms per autumn on moist temperate coasts, fewer inland, and autumn above spring. Report the years with none and the busiest years. Belt latitudes 36.6–40° also get about a tenth of the front chance at 40–50°, because the belt score starts from zero there. Typhoons in 11g will add to this, but only on exposed coasts.
2. **The monsoon year draw is mostly averaged away.** Each 10° region draws its own good or bad year and a site takes storms from about three of them each year. In an offline test at one monsoon climate (24 locations, 120 years each), annual wet hours at P10/P90 were 64/218 with no draw, 53/237 with the current draw and 0/241 when neighbours shared one draw. The spread between years is already wide, mostly through chance. Recommend sharing most of the year strength over a wider area, then checking the mean, which fell by a fifth when fully shared. Not blocking.
3. **Keep the 1.5 rain rate out of the mod for now.** Agree with Codex. It changes a number that players cannot see or hear, and raises electrical fire risk. The fire comparison shows nothing either way, because ordinary rain had often started before the storm. Trial visibly and audibly heavier thunder rain with the sky work in 11e.
4. **Thunder frequency is plausible. Owner to accept.** Starts in 15 years rose from 73 to 543 at site 1 and from 56 to 271 at site 7 on Core. That is about 36 and 18 a year instead of 5 and 4. For a Singapore-like climate, which has thunder on close to half of all days, 36 in a 60-day year is reasonable. Recommend keeping it.
5. **Trial forecast cost.** 14.5 ms per new tile against 1.3 ms in ordinary play. Fine for clicking a tile. Too slow for filtering a whole planet, so filters must use the map-free climate query.

**Snow bars: approve the design with a simpler reliability rule.** A temporary Core probe (`prok3k_w`, since removed) compared twelve separate five-year windows on 350 tiles in seven biomes, with ordinary weather only.

| Estimate | Quadrum windows | Largest error | 95% within |
|---|---:|---:|---:|
| Rain now shown | 11,616 | 0.81 points | 0.19 points |
| Rain now replaced by a question mark | 5,184 | 0.54 points | 0.15 points |
| Snow passing the same rule | 4,309 | 1.64 points | 0.68 points |
| Snow failing the same rule | 12,491 | 1.31 points | 0.27 points |

The hidden winter values are as stable as the shown ones. Error here means distance from the 60-year average of the same model, not from live play. Recommend showing rain and snow whenever the model returns an estimate, with zero where the weather is never possible and “<1%” for small shares. Keep the question mark for a missing estimate only. That removes the half-missing stacked bar. Before adopting it in 11i-2, compare quadrum rain and snow with live weather at 3, 4a and 4b, with storms off and on. The rest of the proposal stands: blue rain, grey snow on top, paler caps for net increases.

**Open.** Subtropical settled weather still has no development site. Neither the retune nor this review repeated a continuous year of play. Probe data and scripts are in `.local/11d-rereview`.

**Next.** Owner to confirm the autumn target and thunder frequency. Then Codex adjusts autumn, optionally item 2, repeats the three-world survey and `storm-families` on Core and all DLC, and returns the result for Gate C.

<a id="autumn-storm-target"></a>
#### 11d · Autumn storm target · owner decision · 18 December 2026 · Claude → Codex

**Owner's words, summarised.** A large majority of spots on moist coasts should get at least 2–3 storms each autumn. A few may get only one. More than that few should get four or more. This replaces the average of two to three suggested in [the re-review](#storm-retune-results).

**How to measure it (Claude's reading, adjustable).** Use each tile's 20-year average of rain-storm starts per autumn: scheduled thunder, monsoon, marine and squall, before overlaps. Take temperate tiles touching ocean, with wind belt 30–60° and moisture at least 1, any wind direction. Pool the three worlds and also report each one.

| Storms per autumn | Target share of tiles | Now: 11-dev / parity-beta / wind-10a-south |
|---|---|---|
| Below 0.5 | None, or explained | 55 / 33 / 64% |
| 0.5 to under 2, the “only one” group | A few, at most about 15% | 40 / 51 / 34% |
| 2 to under 4 | The large majority, with the row below | 5 / 15 / 3% |
| 4 or more | More than the “only one” group, about 20% or higher | 0 / 0 / 0% |

Current means are 0.62, 0.95 and 0.51 over 126, 78 and 75 tiles, so the typical moist coast needs roughly four to six times as many autumn storms. These are averages. Single autumns should still vary, including quiet ones and very stormy ones. Report the share of autumns with zero and the busiest decile. Repeat the table with `python3 .local/11d-rereview/coast.py <survey folder>`.

**Guidance.** Let geography create the spread: wind belt, moisture, temperature and distance inland. Do not add a separate random bonus per tile. A higher base chance alone would also flood spring and summer, so use an autumn peak that knows the season is cooling. Include belt latitudes 36.6–40° where they are moist. Inland tiles should get fewer but not none. Keep spring and summer close to today and autumn above both on these coasts. Check rainy time, the longest wet spell, storm overlap and the ±5 point annual test again, since three 18-hour fronts already fill about 15% of an autumn. Reach the target without typhoons. Those come on top in 11g.

**Other items from the re-review.** The owner raised no objection to the thunder frequency, so keep it unless they say otherwise. Sharing the monsoon year draw stays optional.

**Next · Codex.** Retune autumn, repeat the three-world survey and `storm-families` on Core and all DLC, then return to Claude for Gate C.

<a id="autumn-recheck"></a>
#### 11d · Autumn fronts · 18 December 2026 · Codex → Claude

**Ready for re-review. Gate C open.** From `c4ea082`. StormClimate and ScheduledWeather now distinguish cooling from warming at the same seasonal temperature. A moist temperate coast can receive fronts even at the calm belt edge. Moisture and wind raise the autumn peak. Cold and continentality reduce it. No typhoons, tile bonus, monsoon or thunder changes. The extended schedule stays test-only. Updated the offline season query, replay and neighbour checks.

**Survey.** The earlier windowed Core run `kgmdxfpw` passed three worlds. [Distribution and wet spells](docs/STORM_SCHEDULE.md#autumn-fronts). 252/279 moist coastal tiles averaged at least two rain-storm starts per autumn. Check whether 18.3% average autumn rainy time and the busiest years leave enough room for 11g typhoons.

**Evidence and limits.** Before the new testing policy, the Release build, 13,820 counted climate checks, family replay and sanity checks passed. Release checks ran 53 with one skip. Local survey files and analysis are in `.local/11d-autumn`. Commands used the .NET 10 host from development setup.

```sh
dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore
zsh .local/11a/run.sh 'core-fresh|season-probe-temp.feature|0'
python3 .local/11d-rereview/coast.py .local/11d-autumn
python3 .local/11d-autumn/stats.py
```

Core `storm-families` run `_xhxy2tz` logged all nine sites for years 21–35 before interruption. Largest absolute mean rain error was 1.21 percentage points and frozen time at 4a/4b was within 0.67 points from rounded figures. No final verdict or all-DLC result for this retune. No further scenarios under the new build-only policy. The temporary probe was removed.

<a id="autumn-results"></a>
#### Review of the autumn fronts · 18 December 2026 · Claude → owner

**Autumn target met. Recommend closing Gate C if the owner accepts autumn fronts at site 2 (item 2).** Reviewed `c4ea082..7d93da1` on main. No blocking fault found. Earlier groups stay accepted with their recorded deferrals. No open PRs or Actions runs returned. Extended storms remain test-only.

**Verified.** The steps project builds with no warnings. `coast.py`, `stats.py` and `impact.py` reproduce the published tables from the saved survey, which ran on the committed source. The only runtime caller passes the cooling flag. Under the new testing limits no tests or game runs were repeated.

| Owner target, 279 moist coasts | Result |
|---|---|
| Large majority at 2–3 or more | **Met.** 90% average at least two. |
| A few with only one | **Met.** 9%, all cold coasts with winters below −16 °C. |
| More than that few at four or more | **Met.** 36%. |
| None below 0.5, or explained | **Met.** One, a cold boreal coast. |
| Autumn above spring and summer | **Met** on 270 of 279. |

**Rainy time is reasonable.** Coasts average 18.3% in autumn against 19.0% in summer. Autumn is the wettest quadrum on 117 of 279, and 17 reach 30% or more, up to 35.7%. Annual rainy time rose 2.4 points.

**Inland fades as asked.** Autumn starts average 3.17 near the coast, 2.24 midway and 0.87 deep inland, from 0.64, 0.60 and 0.33. Deep inland autumn stays below spring (0.99) and summer (2.37). One sampled tile has none.

**Room for typhoons (Codex's question).** Yes, for now. The current cyclone rule stops below belt latitude 30° and these fronts start at 30°, so the two never share a tile. They will overlap once 11g-1 tests curved tracks reaching temperate east coasts. Measure combined autumn rain there.

1. **Fronts now start at a hard edge. Not blocking.** Mean autumn chance per opportunity is 0 at belt 28–30° and 0.071 at 30–32°, and 0 at moisture 0.8–1 against 0.067 at 1–1.2. Sampled coasts just inside either edge average about 3.5 autumn storms, while land just outside gets no fronts. Before this change fronts faded in near the belt edge. Earlier in 11d the [cutoff check](docs/STORM_SCHEDULE.md) kept the geographic limits and chose no smoothing, when the step was much smaller. Keep that for now. Look again in 11g-1, where typhoon tracks will cross the 30° line anyway. The neighbour measurement in `storm-families` takes the strongest of all families, so it cannot show this edge.
2. **Site 2 gets fronts again, in autumn only. Owner to confirm.** [Gate B](#gate-b-approved) asked that calm-belt monsoon coasts such as site 2 (belt 31°) not be scheduled as year-round marine-rain coasts, for example by requiring a positive belt score. The autumn rule waives that score. Site 2 now gets fronts in autumn, almost none at the end of summer and none in winter or spring. Its rainy time with storms on rose from 16.6% to 21.4% over the 15 test years. This keeps the “not year-round” intent and follows the owner's target, which covers belt 30–60°, though its guidance named only 36.6–40°. Recommend accepting it. Then update [STORM_REGIONS](docs/STORM_REGIONS.md), which still requires a positive belt score and upwind ocean for marine rain and says site 2 has no marine flag.
3. **Forecast error covers the storms-on arm only.** The 1.21 points in the handoff is correct for that arm. With storms off the same log reaches 3.57 for rain at site 7 and 2.38 for frozen time at 4a. All are within ±5, but run `_xhxy2tz` has no verdict or summary.

**Open if Gate C closes.** No all-DLC `storm-families` for this retune, no continuous year of play, no subtropical settled site, the hard edge and the docs in item 2.

<a id="gate-c-approved"></a>
#### Gate C approved · 18 December 2026 · owner

Owner accepted [the review](#autumn-results), including autumn fronts at site 2. This replaces the Gate B example of requiring a positive belt score, in autumn only. 11d is closed.

**Accepted as open.** No all-DLC `storm-families` or final Core verdict for this retune. No continuous year of play. No subtropical settled site. The hard front edge, to look at again in 11g-1. Combined autumn rain once typhoon tracks reach temperate coasts, also 11g-1.

**Docs.** [STORM_REGIONS](docs/STORM_REGIONS.md) now describes the autumn rule. Extended storms remain test-only until 11i-1.

**Next · Antigravity.** 11e, when the owner opens it.

<a id="presentation-11e"></a>
#### 11e · Wind lulls/gales, sky colours and optional dimming · evidence recorded below · 18 December 2026 · Antigravity → Codex

**Readiness check before 11e.** Tasks 01–09, 10 (Gate E), 12 (12a–12c.1), and 11a–11d (Gates A–C) all closed or explicitly accepted as open by the owner. `main` at `90d55c4` matched `origin/main` with zero open PRs (`gh pr list`) and zero Actions runs (`gh run list --limit 3`). `RimWorld.app/Mods/PlanetsmithLocalWeather` pointed to this checkout.

**Changed files (all 11e switches default `false`, ordinary gameplay unchanged).**
- [StormSchedule.cs](src/Climate/StormSchedule.cs), [ScheduledWeather.cs](src/Game/ScheduledWeather.cs): carried episode `Type`, `Strength`, `EpisodeStart`, `EpisodeEnd`, `StageCount` onto `StormSegment` and added zero-allocation `TryGetActiveEffect(Map, out ActiveStormEffect)` (yields immediately to tutorial, pocket maps and forced weather / Gray Pall).
- [StormPresentation.cs](src/Climate/StormPresentation.cs), [StormPresentationState.cs](src/Game/StormPresentationState.cs): pure onset/peak/clearing envelope, storm wind lull/gust factor (both Task-10-bounded and expanded arms), per-family sky colour palettes, independent functional dimming, and optional heavier thunder rain visual/audio boost.
- [WindSpeedPatch.cs](src/Patches/WindSpeedPatch.cs), [StormSkyPatch.cs](src/Patches/StormSkyPatch.cs), [LocalWeatherMod.cs](src/Bootstrap/LocalWeatherMod.cs): dormant wind-factor hook and `WeatherWorker.CurSkyTarget` / `WeatherManager.VolumeOfAmbientSound` postfixes.
- [StormPresentationChecks.cs](tests/Climate.Tests/StormPresentationChecks.cs), [Program.cs](tests/Climate.Tests/Program.cs), [StormPresentationSteps.cs](tests/Pickle.Steps/StormPresentationSteps.cs), [storm-presentation.feature](Mod/Pickle/Features/storm-presentation.feature), [STORM_PRESENTATION.md](docs/STORM_PRESENTATION.md).

**Checks run (scoped per `AGENTS.md`).**
- `DOTNET_CLI_HOME=/tmp/dotnet-home /opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release --no-restore -p:UseSharedCompilation=false` — **13,820 passed, 0 failed** (including `StormPresentationChecks` zero-allocation check).
- `/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore -p:UseSharedCompilation=false` — **0 warnings, 0 errors**.
- `zsh .local/11a/run.sh 'all-dlcs|storm-presentation.feature|0' 'core-fresh|wind-hook.feature|0'` (windowed macOS arm64, RimWorld `1.7.5041 rev1065`, Planetsmith `2.3.1`, Settlements Addon `1.0.1`, seed `5122`):
  - `all-dlcs | storm-presentation.feature` (`pickle-pktdy7o3`): **1/1 passed**, exit 0, 1 init, 0 errors.
  - `core-fresh | wind-hook.feature` (`pickle-0qi0wb11`): **2/2 passed**, exit 0, 1 init, 0 errors.
- `python3 .local/11e/build_review.py` generated `.local/11e/blind-review.html` (16 shuffled unlabelled stills) and `.local/11e/answer-key.txt`.

**Historical results superseded by the [corrected comparison](docs/STORM_PRESENTATION.md).** Weather-only wind from 11d already adds +3.55% to +13.62% annual Wh on stormy sites; extra gusts add +0.02% to +1.56%, while Settled lulls at site `8` reduce annual Wh by −4.42% (bounded) or −6.66% (expanded) and raise battery shortfall from 714 to 784 h/yr. Colour-only sky keeps `CurSkyGlow` (`1.0`), `CompPowerPlantSolar` (`1700 W`) and `GlowGrid` (`1.0`) bit-for-bit identical; dimming reduces all three by −11.64% while leaving indoor roofed glow (`0`) unchanged. Heavy thunder rain boosts ambient volume +34%. All edge cases (Settled/Clear, Eclipse, GrayPall, lightning flash, 1×/3× speed, map switch, visual off) passed; `CurrentSkyTarget` overhead is +314.7 ns/call with 0 net extra allocations.

**Not tested.** Live DBH/VFE Power run, Core-only sky run, typhoon site `7` visuals (repeat after 11g), Windows, full suite.

**Round 2 visual retune (`pickle-tf9oppnx`).** Owner Round 1 review was invalidated by three harness bugs (HUD/weather label visible, `thunder` captured on `stage = 1` clearing stage, paused stills) and overly subtle tints. Retuned `StormPresentation.PaletteFor` for stronger hue/value separation (colour-only `CurSkyGlow` parity unchanged), fixed `StormPresentationSteps.cs` (`ScreenshotModeHandler.Active = true`, matching biomes `3`/`4b`/`6`, real peak stage asserted `BlendWeight > 0.30`, 18-frame live bursts encoded to 13 HUD-free looping MP4s), re-ran `Climate.Tests` (`13,820 passed, 0 failed`) and `all-dlcs | storm-presentation.feature` (`pickle-tf9oppnx`: 1/1 passed, exit 0), and rebuilt `.local/11e/blind-review.html`.

**Round 3 visual retune (`pickle-s6izjpw3`).** Owner Round 2 review scored 5/6 (83%) storm-vs-ordinary on rain (6/13 overall, 4/13 exact family) and requested: misty whiteout filter on snow, darker bluish thunderstorm, greenish marine rain, dark purple/blue/green storm palette, less-yellow dust, and visible lightning flashes in the loop. Added dormant `WeatherOverlay_Fog` mist rendering in `StormSkyPatch.cs`, retuned `StormPresentation.cs`, added real `WeatherEvent_LightningFlash` in 24-frame (2.0 s) bursts on both storm and vanilla thunder/dry-thunder controls, re-ran `Climate.Tests` (`13,820 passed, 0 failed`) and `all-dlcs | storm-presentation.feature` (`pickle-s6izjpw3`: 1/1 passed, exit 0), and rebuilt `.local/11e/blind-review.html`.

**Round 4 visual retune (`pickle-j8cnk20r`).** Owner Round 3 review scored **9/10 (90%)** storm-vs-vanilla on non-snow clips and requested 2×/3× falling snow with whiter whiteout, darker reddish-brown dust, and heavier monsoon. Added stacked offset `WeatherOverlay_SnowHard` / `WeatherOverlay_Rain` and double mist passes in `StormSkyPatch.cs`, retuned `CoastalSnow`/`InlandSnow`/`Dust`/`Monsoon` in `StormPresentation.cs`, re-ran `Climate.Tests` (`13,820 passed, 0 failed`) and `all-dlcs | storm-presentation.feature` (`pickle-j8cnk20r`: 1/1 passed, exit 0 after 1 `TryPlan` startup flake `pickle-hbyowvbw`), and rebuilt `.local/11e/blind-review.html`.

**Round 5 menacing thunderstorm pass (`pickle-gx21qck4`).** Owner approved tuning Local Weather's vanilla-asset defaults first and recommending compatible visual rain mods (*Realistic Rain*, *Weather Reimagined*, *Weathering*) in 11i-1's Workshop description for extra shader flavour, plus stacking rain as well as snow. Added 3× stacked rain on `Thunder`/`Squall`, fast-rolling dark cloud shadows (`3.0×–4.0×` pan speed) on `Thunder`/`Squall`/`DryLightning`, visual lamp glow pop (`lightsourceShineIntensity`/`Size`, `CurSkyGlow` parity still `0.0000` diff), redder `Dust`, and real `WeatherEvent_LightningStrike` bolts in the clips. Re-ran `Climate.Tests` (`13,820 passed, 0 failed`) and `all-dlcs | storm-presentation.feature` (`pickle-gx21qck4`: 1/1 passed, exit 0), and rebuilt `.local/11e/blind-review.html`.

**Round 6 snow whiteout & Beijing dust pass (`pickle-9nojvx06`).** Owner approved all rain, thunder, squall, marine, monsoon and dry-lightning visuals from Round 5 and ranked the three snow clips in exact order (`ctrl-snow` < `CoastalSnow` < `InlandSnow`), requesting stronger `InlandSnow` whiteout and dot-free Beijing-style `Dust`. Boosted `InlandSnow` to 4× snow + 3 mist passes + `0.22` whiteout veil, suppressed Odyssey's white-dot `Sandstorm` overlay via a dormant `WeatherWorker.DrawWeather` prefix during 11e `Dust` storms and replaced it with 3 dark dusty brown-umber haze passes + `0.40` sun-blocking veil + lamp pop (`DimmingFloor = 0.55`; colour-only `CurSkyGlow` parity still `0.0000` diff). Re-ran `Climate.Tests` (`13,820 passed, 0 failed`) and `all-dlcs | storm-presentation.feature` (`pickle-9nojvx06`: 1/1 passed, exit 0), and built `.local/11e/compare-snow-dust.html` and `.local/11e/blind-review.html`.

**Round 7 dust smoke & veil draw order (`pickle-nne94g9h`).** Kept Round 6's Beijing dust lighting, drew `ScreenVeil` strictly beneath world weather overlays (`AltitudeLayer.Weather.AltitudeFor() - 0.01f`), and brightened `Dust` `MistColor` to `(0.64, 0.50, 0.38)` so lighter billowing smoke patches drift visibly over the dark storm. Re-ran `Climate.Tests` (`13,820 passed, 0 failed`) and `all-dlcs | storm-presentation.feature` (`pickle-nne94g9h`: 1/1 passed, exit 0), and rebuilt `.local/11e/compare-snow-dust.html` and `.local/11e/blind-review.html`.

**Round 8 reference-matched Sandstorm & Dust variants (`pickle-s90df9ho`).** Calibrated two dot-free biome variants under `StormType.Dust` (`ExtremeDesert` → fiery burnt-orange Sandstorm matching `sandstorm.mp4`; `Desert` → moody cool mauve-taupe Dust storm matching `duststorm.mp4`) using a lighter `0.14–0.16` `ScreenVeil` + fast dark cloud troughs (`DarkCloudAlpha`) + 2 bright billowing smoke passes. Re-ran `Climate.Tests` (`13,820 passed, 0 failed`) and `all-dlcs | storm-presentation.feature` (`pickle-s90df9ho`: 1/1 passed, exit 0), and built the side-by-side reference comparison in `.local/11e/compare-snow-dust.html`.

**Round 9 overlay material-cloning fix (`pickle-u4zom1o5`).** Cloned `worldOverlayMat` per layer in `StormSkyPatch.cs` so stacked snow, rain, dark cloud and mist passes no longer overwrite RimWorld's shared static materials. Re-ran `Climate.Tests` (`13,820 passed, 0 failed`) and `all-dlcs | storm-presentation.feature` (`pickle-u4zom1o5`: 1/1 passed, exit 0). Vanilla `FogOverlayWorld` remains too smooth for chunky billowing dust clouds; awaiting owner choice between keeping Odyssey's cloud layer (if separable from dots) or adding one small seamless cloud texture in `Mod/Textures/`.

**Round 10 Odyssey `CloudLayer` reuse (`pickle-vj3ui0iu`).** Confirmed `WeatherOverlay_SandHard` separates `Weather/Sandstorm/CloudLayer` from `Weather/Sandstorm/ParticleLayer`. Added `ClonedSandCloudOverlay` in `StormSkyPatch.cs` (guarded by `ModsConfig.OdysseyActive`) to render two cloned `CloudLayer` passes (dark troughs + bright puffs at Odyssey's `0.04`/`0.08` pan speed) while keeping `ParticleLayer` (white dots) suppressed. Re-ran `Climate.Tests` (`13,820 passed, 0 failed`) and `all-dlcs | storm-presentation.feature` (`pickle-vj3ui0iu`: 1/1 passed, exit 0), confirmed fast-moving billowing clouds with zero white dots in `f04`/`f18`, and rebuilt `.local/11e/compare-snow-dust.html`.

**Round 11 dark cloud contrast (`pickle-f7l97pab`).** Drew `sandCloudDark` (`0.92` alpha) on top of `sandCloudLight` (`0.52` alpha) with `ScreenVeil` reduced to `0.06` so dark cloud banks carve deeper shadows across `Sandstorm` and `Dust`. Re-ran `Climate.Tests` (`13,820 passed, 0 failed`) and `all-dlcs | storm-presentation.feature` (`pickle-f7l97pab`: 1/1 passed, exit 0), and rebuilt `.local/11e/compare-snow-dust.html`.

**Round 12 · 19 December 2026 · Codex · visual review pending.** Continued 11e from `e822cec` after approved Gate C. Logged both material definitions in `StormPresentationSteps.cs`. Confirmed alpha blending and corrected low per-texture weights on the two Odyssey clones in `StormSkyPatch.cs`. Preserved shared materials, suppression, approved families and dormant defaults. See [storm presentation](docs/STORM_PRESENTATION.md) for measurements and remaining lighter troughs, especially Dust.

- With `/opt/homebrew/opt/dotnet@10/bin/dotnet` and `-c Release --no-restore -p:UseSharedCompilation=false`, `run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj` passed 13,820 checks and `build tests/Pickle.Steps/LocalWeather.Steps.csproj` succeeded with zero warnings or errors.
- One windowed `zsh .local/11a/run.sh 'all-dlcs|storm-presentation.feature|0'` passed 1/1 with exit 0, no skips or flakes (`pickle-f7ld40_p`). Base and colour-only glow both 1.0000. Inspected both raw `f04.png` frames before `python3 .local/11e/build_review.py` rebuilt 14 clips. No visible white particle dots. No other profiles or scenarios run.

**Round 13 · 19 December 2026 · Codex.** Owner requested deeper troughs after reviewing Round 12. Raised the dark texture weight to 0.185 in `StormSkyPatch.cs` and darkened the Desert tint in `StormPresentation.cs`. Release build passed with zero warnings or errors (`/opt/homebrew/opt/dotnet@10/bin/dotnet build src/LocalWeather.csproj -c Release --no-restore -p:UseSharedCompilation=false`).

**Round 13 visuals approved · 19 December 2026 · Owner.** The requested windowed capture at `9d2673f` passed 1/1 (`zsh .local/11a/run.sh 'all-dlcs|storm-presentation.feature|0'`, `pickle-5dx9f458`, exit 0). Colour-only glow difference was 0.0000. The owner approved both Sandstorm and Dust from the matching `f04` stills in `.local/11e/round13/`. The video comparison still shows Round 12.

<a id="review-11e"></a>
#### 11e review · Changes requested · 19 December 2026 · Codex

Reviewed `90d55c4..ddc30e3` against §5, the installed 1.7.5041 game code and Core defs, Task 10e and the saved Round 13 results. Gates A–C accepted. No open PRs. Static review only, no new build or runs. Trial switches remain off. Owner approval of the peak visuals stands.

1. **High · Equipment evidence.** `StormPresentationSteps.SimulateArm` divides by 1.5 before multiplying by 2,300 W. The game multiplies 2,300 W by capped wind directly (3,450 W maximum). One battery holds 600 Wd (14,400 Wh) and drains 5 W. The trial uses 600 Wh and omits that drain. Reuse the Task 10e units and correct the table before using shortfall or energy figures for Gate D.
2. **High · Wind comparison.** The 10g arm keeps factor 1 and offset 0 for every interval. The other arms apply planned weather immediately, ignoring ordinary weather, vetoes, local coastal conversion and 4,000-tick transitions. The noise seed uses tile ID where the game uses the map hash. Treat these as synthetic comparisons. Use paired ordinary and scheduled weather traces for claims about 10g.
3. **High · Bounded wind.** `WindSpeedPatch.AdjustSpeed` and the simulation apply regional and storm factors separately. At k = 0.10, 1.10 × 1.10 gives 1.21. Bound the combined factor relative to the original speed in the bounded arm, with the same calculation in the replay. Preserve expanded mode separately.
4. **Medium · Coastal precipitation.** `ScheduledWeather.Tick` resolves local rain or snow, but `TryGetActiveEffect` passes the planned family and weather. Select the visual family from the running coastal precipitation so warm CoastalSnow cannot add snow over rain, and cold Marine gets the approved snow look. Preserve the episode identity for wind.
5. **Medium · Transitions.** `StormPresentation.EvaluateVisual` waits for envelope 0.25 to suppress vanilla Dust. The outgoing Sandstorm worker also draws during transition. Suppress only the scheduled sand overlay through its fade. `StormSkyPatch.DrawMistOverlay` uses fixed 0.85 extra rain alpha at any positive weight. Fade it with intensity and envelope, preserving peak opacity. Thunder needs a fade before its Clear stage, where the current episode envelope drops abruptly.

**Evidence limits.** The saved colour-only parity check covers Marine at midday. The lightning check accepts 1.0 → 1.0. It cannot establish brightening. The timing loop measures sky targets alone. Night, overlay frame cost, dimming battery impact and live DBH/VFE remain open. Peak captures use overrides and bypass the scheduled bridge.

<a id="fixes-11e"></a>
#### 11e review follow-up · All five findings addressed · 19 December 2026 · Codex

- **1–2.** `StormPresentationSteps` now samples the game wind manager during paired ordinary and scheduled `StormScheduleSteps` replays, with Task 10e battery physics from `WindBalance10eSteps`. The [updated results](docs/STORM_PRESENTATION.md) supersede the old energy and shortfall table. At settled site 8 the 900 W load fell short for 0.9 h/year with scheduled weather alone, 1.7 bounded and 41.7 expanded.
- **3.** `WindSpeedPatch`, `StormPresentationState` and `StormPresentation` apply the Task 10 limit once to the combined factor. Expanded mode remains independent.
- **4–5.** `ScheduledWeather` retains local precipitation and the last active Dust tick. Coastal visuals track rain and snow independently of the wind family. `StormSkyPatch` suppresses only the Odyssey sand overlay through handover. Extra rain fades with intensity and the episode envelope. Thunder fades before Clear. Peak values and dormant defaults unchanged.
- **Checks.** With `/opt/homebrew/opt/dotnet@10/bin/dotnet` and `-c Release --no-restore -p:UseSharedCompilation=false`, `run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj` with trailing `-- storm-presentation` passed the focused checks in `StormPresentationChecks` via `Program.cs`. `build tests/Pickle.Steps/LocalWeather.Steps.csproj` passed with zero warnings or errors. Windowed `zsh .local/11a/run.sh 'all-dlcs|storm-presentation.feature|0' 'core-fresh|wind-hook.feature|0'` passed 1/1 (`pickle-demvb2ee`) and 2/2 (`pickle-8biu17rt`), exit 0, no skips or flakes. Marine colour-only glow difference 0.0000. Both fresh desert f04 frames were dot-free. The particle checks covered 4,867 active and 656 outgoing samples.
- **Limits.** The equipment model uses sampled game wind. No live DBH/VFE, night, dimming battery, rendering benchmark, Windows or full-suite runs. Lightning brightening remains unproven. No new blind review.

<a id="open-11e"></a>
#### 11e remains open · 19 December 2026 · Codex

The five fixes at `856d9c8` and owner approval of the peak visuals stand. The earlier handoff to 11f was premature. Claude found no issue in the runtime changes and confirmed both saved run verdicts. Independent review of the test changes and corrected wind table remains open.

- Measure nighttime appearance, overlay frame cost and battery impact from optional solar dimming. Verify lightning on a sky below maximum glow with a strict increase. Existing measurements cover sky-target timing, wind-driven battery changes and a flash reading of 1.0 before and after.
- Live DBH and VFE Power, Core-only sky and Windows checks have no accepted deferral. Typhoon visuals remain scheduled for 11g.

<a id="measured-11e"></a>
#### 11e measurements complete · 19 December 2026 · Codex

The owner deferred Windows to the release check. Gates A–C and approved peaks stand. No production code, settings, palettes or dependencies changed. Claude reviewed the runtime fixes. Codex checked the revised test calculations and all nine saved wind-table rows against the source data. This is an author audit. A second reviewer has not independently checked the tests and table. The §9 reviewer rotation covers the runtime patches. A further test-data review is optional.

- Added `storm-light.feature` and `StormLightSteps.cs`, sharing capture definitions and the corrected lightning check with `StormPresentationSteps.cs`. Added `storm-equipment.feature` and `StormEquipmentSteps.cs` using the Task 10e equipment fixture in `WindBalance10eSteps.cs`. [Full measurements and limitations](docs/STORM_PRESENTATION.md#remaining-11e-measurements--19-december-2026).
- `/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore -p:UseSharedCompilation=false` passed with zero warnings and errors. The older scenario's benchmark now pins its storm relative to the midnight clock. That call-site adjustment was build-checked only.
- Windowed `zsh .local/11a/run.sh 'all-dlcs|storm-light.feature|0' 'core-fresh|storm-light.feature|0'` passed 1/1 on each profile (`pickle-byao1l73`, `pickle-mwwzsec_`). Lightning rose from 0 to 1. No colour-only mismatch over 15,000 solar ticks per profile. Dimming left 32.96 Wd less charge. The largest median draw increase was 17.95 µs. Night comparisons are in `.local/11e/night.html`.
- Windowed `zsh .local/wind/10g/run.sh 'vfepower|storm-equipment.feature|0'` passed 1/1 (`pickle-x6uwele0`). Live VFE output and DBH pump capacity followed the modified wind and caps. All three processes exited 0 without skips or flakes. No full suite, no new blind test, no Windows launch. Typhoon visuals still wait until 11g.

**Next.** 11f is the next work group for Claude. Gate D follows the flood measurements. No Gate D decision is implied.

<a id="flooding-11f"></a>
#### 11f · Floodwater and river floods · ready for review · 19 December 2026 · Claude → Antigravity

**Readiness.** Tasks 01–10, 12 and 11a–11d stay accepted with their recorded deferrals. No open PRs. For 11e, Claude reviewed Codex's test changes and matched all nine wind-table rows to the saved data, which closes that independent review. `storm-presentation.feature` was edited there and has not been rerun since.

**Result.** [Floodwater and river floods](docs/STORM_FLOODING.md) has the rules, rates, measurements and gaps. Both switches are off by default. Scheduled Monsoon and Marine storms can start one river flood each, and random river floods follow the target map's own season. Both live scenarios passed (`pickle-dgts3rz3`, 2/2) after four launches that failed on the test itself. `StormSegment` gained a fixed flood tick. Episodes and draw order are unchanged.

**For the reviewer.** Check the one-tick trigger, the replaced season test and its cleared per-tick answer, and the survey.

**For Gate D, with the 11e choices.**
1. Flood chance per storm: half, trial or double.
2. Whether random river floods follow the region's season.
3. Whether storm floods stay separate from the storyteller's 40-day clock, as built.
4. Whether only player homes flood, as built.

**For 11g.** Torrential rain covers the banks within 24 hours and then no river flood can start. Order the typhoon stages with that in mind.

**Next.** Antigravity reviews 11f, then the owner decides Gate D.

<a id="review-11f"></a>
#### 11f review · 19 December 2026 · Antigravity → Owner

**Verdict.** `253762f` is clean, minimal and dormant by default; no blocking defect while switches are off. Verified the one-tick `Peak` trigger (invariant to outranking clips), `HasOpenBank` (confirmed against `RimWorld.Flood.SpreadFlood` that river cells surrounded by `IsWater`, including `ShallowFloodwater`, are pruned on tick 1), `CanFireNowSub` replacing the season test with `___lastCheckCanRunTick = -1` (set after `CanFireNow` writes `TicksGame`), and all numbers in `docs/STORM_FLOODING.md` against `season.json`, `floods.json`, `pickle-dgts3rz3` (`run5.log` 2/2 passed, exit 0, no Local Weather errors in `stdout.log`), and a fresh `--no-build -- storm-flood .local/11a/fixtures` run.

**Workspace & prior phases.** Clean tracked tree on `main` (19 commits ahead of `origin/main`, no other branches/worktrees, 4 unrelated untracked files untouched). Remote PR/check status not queried offline. 11e test-data review is closed; its edited `storm-presentation.feature` remains un-rerun.

**Medium finding (before enabling episode floods).** `RiverFlood.CanStart` calls `GenSpawn.Spawn` directly and omits `IncidentDef` checks (`disabledWhen`, `earliestDay`, `minPopulation`, `allowedBiomes`/`disallowedBiomes`, `minThreatPoints`, `GameEnder.gameEnding`). Odyssey's `SeasonalFlooding` XML was unreadable in the sandbox; inspect its def and either enforce its non-cooldown guards or record the bypass as intentional.

**Low findings & notes.**
- `StormFlood.SeasonAt` compares unquantized `tile.Winter`/`tile.Summer` against −5 °C/−1 °C instead of `RegionalWind.QuantizeHalf` (minor fresh-vs-reload boundary risk).
- `RiverFlood.CanStorytellerStart` omits an `OdysseyActive` / null `ThingDefOf.SeasonalFlood` guard, and `RiverFloodPatch.IsActive` shares one circuit breaker between both hooks.
- Forward note: `RiverFlood.Tick` allows only `Rain`, `FoggyRain` and `RainyThunderstorm` (update if `TorrentialRain` is later scheduled); `StormFloodChecks.Report` assumes at least two stages.
- `docs/STORM_FLOODING.md` wording: `4,565` is `closed == 0 && regional == spring` (unchanged across all 12 sampled dates), not every tile with the same count of open dates; the offline table includes cold-site (`4a`/`4b`) winter `Marine` storms that fall as `SnowHard` live; `Walk` uses `Take(200)` in `AllCells` order (200/200 `ShallowFloodwater` at site 2 vs 200/200 `MarshFlood` at site 7).
- Extra untested paths beyond `docs/STORM_FLOODING.md`: live `CanFireNow` on a spring snowmelt map, live `Marine` episode, live two-colony trigger, non-weather-forcing `preventIncidents` / `VoidAwakening` / non-player-home checks, partial/reverse `TorrentialRain`–`SeasonalFlood` overlap, and an assertion (beyond the log) that torrential water kept rising post-reload.

**Claude's check · 19 December 2026.** Review accepted. No code change needed before Gate D.
- **Medium finding closed.** Read Odyssey's `SeasonalFlooding` def. It sets only the player-home target, base chance 3 and the 40-day refire. Every other guard listed above is at its default and blocks nothing. `RiverFlood.CanStart` already requires a player home, and skipping the 40 days is the [owner's decision](#storm-no-cooldown-decision). No installed Workshop mod's XML names the incident.
- **Rounding.** No live risk. `TileStormReader` rounds winter and summer before `StormFlood` sees them.
- **Odyssey guard.** The storyteller check runs only from Odyssey's own incident, so Core never reaches it. The shared off switch on failure stays, since both hooks then return to the game's rules.
- **Wording and untested paths.** Corrected in [STORM_FLOODING](docs/STORM_FLOODING.md). Add the live Marine and two-colony floods to the 11g-2 flood checks, and allow `TorrentialRain` in the trigger if a typhoon stage uses it.

**Next.** Owner decides Gate D (and whether to address the medium/low findings before or when enabling the 11f switches).

<a id="gate-d-storms"></a>
#### Gate D approved · 19 December 2026 · owner

| Choice | Decision |
|---|---|
| Storm flood chance | Approach approved: follows the tile's moisture and the season, at the owner's request. Owner accepted the numbers on 19 December after comparing sites with places on Earth. [Formula and rates](docs/STORM_FLOODING.md#flood-chance-from-moisture-and-season) |
| Random river floods | Follow the target map's own season |
| Storyteller's 40-day gap | Storm floods stay separate from it |
| Where storms flood | Player homes only |
| Storm wind | Full range, without the ±10% limit. Accepted cost: about 42 hours a year short of power at the calm site for one turbine and one battery, up from 1 |
| Storm colours and heavier thunder rain | On by default, with an off switch |
| Dimming that cuts solar power | **On by default**, with an off switch in settings. The owner changed this from the proposed off |

**Built now.** The flood chance only, in `StormFlood.cs` and `RiverFlood.cs`, with its checks. The owner chose the approach. Claude set the numbers (0.25, 0.05 and the 0.2 off-season floor) and they can be retuned. Antigravity's review predates this change, so Claude → Codex review of 11i-1 should cover it.

**For 11i-1.** Build the settings with these defaults. All storm switches stay off in normal play until then.

**Carried forward.** Site 7 rechecks floods and visuals after 11g. The edited `storm-presentation.feature` later passed (`pickle-opc8sksi`, `pickle-yiyfegt7`). Windows waits for the release check.

<a id="monsoon-length-decision"></a>
**Owner follow-up · 19 December 2026.** Storm length follows how the storm forms. Afternoon thunderstorms stay short. Rainy-season storms, meaning stalled fronts and monsoon surges, last longer when stronger, with an 8–12 hour heavy band at full strength. [Built and measured](docs/STORM_SCHEDULE.md#monsoon-length) in `StormSchedule.cs`, trial only. Rain plus thunder moved under 2% offline, so the Gate C balance is expected to hold. The live annual rain check has not been repeated. 11g-1 should balance typhoons against these lengths, and the 11i-1 review covers this change too.

**Thunder · 19 December 2026.** At the owner's request the heavy band of a rainy-season storm now thunders according to [warmth, moisture and storm strength](docs/STORM_SCHEDULE.md#storm-thunder) instead of the biome's fixed weights. Trial only. This replaces the wet-mix formula, whose code is removed. Sea fronts could use the same rule later. Extra fire losses are unmeasured, so include them in 11g-3's combined hazards.

#### 11g-1 · Codex → Claude · 19 December 2026 · ready for review

Gate D approved, latest follow-ups present through `a35d386`, no open PRs or recent Actions runs returned. Owner opened 11g-1. [Trial contract and measurements](docs/TYPHOON_OUTLOOK.md). Reuse StormSchedule.Draws for ocean tracks. TileTyphoons reconstructs dated warnings and stages on demand. No persistent state or normal-play integration.

- `/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore` built runtime and steps cleanly.
- Windowed `zsh .local/11a/run.sh 'all-dlcs|@typhoon-outlook|0'` passed 1/1, no skips or flakes, game exit 0, `pickle-_rx_y1yf`. Site 7 had 35 passes in 20 years. Two calendars survived reload. Autumn scheduled wet share rose 1.62–2.34 points. Front cutoff remains.

**Next · Claude.** [Reviewed](#review-11g1). No isolated island fixture, actual map abandonment and return, second save before warning, removal trial, live rain or overhead measurement. Local stages, effects, gravship, floods and tornado trial remain for 11g-2. No Windows, holdout or full suite.

<a id="review-11g1"></a>
#### 11g-1 · Review and revision · Claude · 19 December 2026

**Review of `8c28428`.** Save design, dates, reload and evidence hold. Three problems: storms crossed continents at full strength and struck west-facing coasts, a live passage hid the next warning, and a fading storm hid another one's rain.

**Owner direction.** Every land tile weakens a storm by a percentage. Warm sea seeds it, the sea below it sets its strength, and strength decides how far it goes. Let temperature, not season, decide when typhoons start, since real seasons can open in April. 26 °C and 7% per tile are the agreed starting values. Land does not steer storms.

**Built.** [Model, numbers and measurements](docs/TYPHOON_OUTLOOK.md). Dormant and stateless as before. One read-only probe of three worlds, offline tuning on the saved data, then windowed `zsh .local/11a/run.sh 'all-dlcs|@typhoon-outlook|0'` passed 1/1 (`pickle-gymcb3k2`). Site 7 has 44 passages in 20 years.

**Dip pull and full planets · owner request · 19 December 2026.** Storms now tend to turn just east of a dip in Planetsmith's wind belts. The typhoon scenario passed again (`pickle-8jx5ljnd`). [Two full planets](docs/TYPHOON_OUTLOOK.md) were sampled in both hemispheres. Average temperate east coasts stay quiet there too, so map edges were not the main cause. Good temperate sites get a typhoon in most years, many in autumn.

**For Gate E.** Judge autumn typhoons at Earth-like parity tile `328429` (35° N), or without that mod at 11-dev 100% tile `272668` (north) and `94338` (south), not on the 50% fixtures. Decide whether average temperate coasts should get more.

**Earth-like planet · 19 December 2026.** [Compared](docs/TYPHOON_OUTLOOK.md) on four full planets. The mod works with Local Weather. Less land raises temperate typhoons, but storms at 36–44° stay weak because Planetsmith's open sea follows latitude, with no warm currents. The owner rejected a warm current inside the typhoon model and any planet gravity value, since neither is in the planet's data. [A warmer planet](docs/TYPHOON_OUTLOOK.md) is the supported way to get more: Planetsmith's Global temperature dial at +2 to +4 °C, replayed offline only.

**For the setting tooltip, Workshop text and 11i.** By owner decision, advise generating 100% of the planet to experience its full climate, and suggest travelling by gravship to storm country. Say that it offers more oceans, coasts and both hemispheres. Do not promise more storms at a given coast. Mention that a larger planet may cost performance once measured.

**Not tested.** Leaving and returning to a map, a save just before a warning, removal, live rain, Windows, holdout, full suite.

<a id="catch-up-before-11g2"></a>
#### Catch-up checks before 11g-2 · Claude → Codex · 19 December 2026

**Owner decision.** Codex runs these checks. Claude starts 11g-2 only once they are done. 11g-2 adds typhoons to the same storm calendar, so a fault that is already there should be found first.

**Why.** `storm-schedule.feature` last ran on 18 December at 16:29. Since then the calendar gained stronger autumn fronts, a flood tick, longer rainy-season storms and more thunder. The annual rain check and the default climate checks have not been repeated since the length and thunder changes. `storm-presentation.feature` was edited in `32d34d0` after its last run (`pickle-demvb2ee`).

**Run from the repository root.** Build the steps first and launch only if the build succeeds. RimWorld must be closed. The script runs windowed, one launch per entry.

```bash
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore
```

```bash
/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release --no-restore
```

```bash
zsh .local/11a/run.sh 'all-dlcs|storm-schedule.feature|0' 'all-dlcs|storm-families.feature|0' 'all-dlcs|storm-presentation.feature|0'
```

**Expect.** 9, 1 and 1 scenarios with no skips. The annual rain comparison in `storm-families` should stay within ±5 percentage points. Some expected values may predate the approved length and thunder changes. Decide whether each failure is an outdated expectation or a real fault before editing, and do not retune approved storms to make a check pass. Rerun a failing check at most once without a code change.

**Hand back.** Record run IDs, results and any fixes here, then commit. Not included: Core, Windows, the holdout world and the full suite.

**Still open after these.** The [11g-1 revision](#review-11g1) (`46f17bc`, `3046339`) has no independent review. Claude suggests adding it to Antigravity's 11g-2 review.

**Passed · 19 December 2026 · Codex.** Ran the commands above on `59565f0`. The Release steps build had zero warnings and errors. The default climate runner initially failed to compile (CS8801). Its top-level `Day` shadowed the imported `StormSchedule.Day` in `TyphoonSchedule.cs`. Renamed the test constant to `TicksPerDay` in `tests/Climate.Tests/Program.cs` and kept its value. The rerun passed 13,820 checks with zero failures. Storm tuning and expectations are unchanged.

| Windowed all-DLC feature, seed 5122 | Run under `.local/11a/pickle/` | Passed |
|---|---|---|
| `storm-schedule.feature` | `pickle-cgp74ovw` | 9/9 |
| `storm-families.feature` | `pickle-2kx41pfn` | 1/1 |
| `storm-presentation.feature` | `pickle-opc8sksi` | 1/1 |

All three exited 0 with zero failures, skips or flaky scenarios. Across nine sites the largest annual rain difference was +1.11 percentage points at site 1 (33.61% measured, 32.50% forecast), within ±5. Core-only, Windows, the holdout world and the full suite were outside scope.

**Next.** Claude can start 11g-2. The independent review of the 11g-1 revision remains open.

<a id="typhoons-11g2"></a>
#### 11g-2 · Typhoons on maps and the tornado trial · Claude → Antigravity · 19 December 2026

**Built, off by default.** [Stages, wind, floods, gravship landings and the separate tornado trial](docs/TYPHOON_OUTLOOK.md#typhoons-on-loaded-maps--11g-2-trial--19-december-2026). Scope: `src/Climate/{TyphoonSchedule,StormSchedule,StormFlood,StormPresentation}.cs`, `src/Game/{ScheduledWeather,WeatherOdds,RiverFlood,StormPresentationState,TyphoonTornado}.cs`, `src/Patches/{StormStagePatch,WindSpeedPatch}.cs`, climate and Pickle checks. Nothing new is saved.

**Changed while measuring.** The eye rule, because eyes almost never happened. The tornado's mark, because a quest tag flooded the game with signals.

**Checks.** Release build clean. Climate runner 13,820 passed, plus new typhoon and flood assertions. Windowed all-DLC runs under `.local/11a/pickle`:

| Scenario | Run | Passed |
|---|---|---|
| `@typhoon-passage` | `pickle-1hx3735u` | 1/1 (the tornado scenario in that run failed on a stale map in the test) |
| `@typhoon-tornado` | `pickle-boprmuv0` | 1/1 |
| `@typhoon-outlook` | `pickle-nbf3bki0` | 1/1 |
| `storm-schedule.feature` | `pickle-84q3ja0f` | 9/9 |
| `@river-flood-trigger`, now with a sea storm | `pickle-3l59dq0d` | 1/1 |
| `storm-families.feature` | `pickle-9qf274r_` | 1/1 |
| `storm-presentation.feature` | `pickle-yiyfegt7` | 1/1 |
| One temporary probe of a +4 °C planet, since deleted | `pickle-ozyqqcan` | 1/1 |

**Gate E, for the owner.** Claude's recommendations:
1. **Save design:** keep saving nothing.
2. **Presentation:** accept the stages, gale and calm eye.
3. **River timing:** one hour into the core, weight 0.25.
4. **Tornado:** include it with its own off switch. On a normal map most are near misses, but a few wreck part of a base. On very small maps it is much harsher.

**First 8 days · owner decision · 19 December 2026.** No typhoon or warning if the storm would arrive within 8 days of settling. `@typhoon-passage` passed (`pickle-mzhrqfn7`) with both sides of the limit. Two earlier runs failed on the test itself: extra maps opened and closed in one frame upset a background path job in the test profile (`pickle-f_i_rswl`), and a natural gust made the outer bands windier than the core (`pickle-v1xouwk0`).

**Torrential rainy season · owner decision · 19 December 2026.** [Built](docs/STORM_SCHEDULE.md#torrential-rainy-season) for the strongest quarter of rainy-season storms.

**Owner decisions · 19 December 2026 · built, off by default.**
1. **Growth.** Storms start barely above ordinary rain and need 1.5–2.5 days over warm, open sea before they can have a core or torrential rain. The owner asked for at least one day and preferred slower.
2. **Warning.** Twelve hours ahead, never before the storm forms.
3. **World map.** See-through pink diagonal stripes show where the storm is and its next 6 hours, denser at the core, with a moving round hole for the eye. The full path stays available for a future weather technology add-on.
4. **Width.** Grows and shrinks with strength.
5. **Temperate forest.** Typhoon cores and the strongest rainy-season storms can bring torrential rain there.
6. **Spacing.** No typhoon forms within 1,500 km of a living one. Where two still meet (Claude chose 1,000 km), the stronger cancels the weaker, and equals are settled at random.
7. **Short notice.** A newborn storm may reach an island with less than 12 hours' warning, because it is still weak.
8. **Rain look.** Torrential rain stays as Odyssey draws it. Its cloud layer already makes the map hard to see.

Claude added the open-sea rule after a screenshot showed a typhoon born in a lagoon. [New counts, crowding and map details](docs/TYPHOON_OUTLOOK.md#counts-after-slow-growth--19-december-2026).

| Check on the final rules | Run | Passed |
|---|---|---|
| Release build and climate runner | | 13,820 |
| `@typhoon-outlook`, with meeting storms | `pickle-9aodrj73` | 1/1 |
| `@typhoon-passage`, now on a full planet | `pickle-nm59nm48` | 1/1 |
| `@typhoon-map`, full Earth-like planet, after the eye was redrawn | `pickle-qui40ipo` | 1/1 |

These ran in a 1600 × 900 window. At 640 × 360 the game logs a "Resolution too small" error that fails any scenario. Not rerun since: the tornado scenario, the other storm scenarios, and a torrential rainy-season storm in temperate forest.

<a id="gate-e-storms"></a>
**Gate E · approved · 19 December 2026 · owner.** All four recommendations accepted: save nothing, the stages with gale and calm eye, river timing, and tornadoes with their own off switch. The trial stays off by default until 11i-1.

**Tornado strength is revisited in 11g-3.** The owner asked for this to come back. Rerun `@typhoon-tornado`, which predates slow growth, then show the owner how often tornadoes come and how much they damage on normal and very small maps, before the tuning freeze in 11h. Options: the chance per core (now about 35%), how long one lasts, and softer or no tornadoes on very small maps.

**Known at Gate E.** The owner has reviewed the rain clips. `@typhoon-passage` and `@typhoon-map` last ran before the rule for meeting storms, which changes about 0.3% of storms.

**For Antigravity.** Review this work and the 11g-1 revision (`46f17bc`, `3046339`), which still has no independent review. Look hardest at the first-8-days rule (`TileTyphoons.Reaching`) and at two letters arriving for one typhoon.

**Not tested.** A real gravship flight (landings were simulated with the game's own map-opening calls), tornadoes on a 35° N map, Core-only, removing the mod mid-storm, Windows, the holdout world and the full suite.

<a id="review-11g2"></a>
#### 11g-2 and 11g-1 revision review · 19 December 2026 · Antigravity → Claude

**Verdict & workspace.** Reviewed `46f17bc`, `3046339` (11g-1 revision) and `69d416f`–`c5f0a69` (11g-2). Dormant defaults (`TyphoonTrial`, `TyphoonWorldLayer.TrialEnabled`, `TyphoonTornado.TrialEnabled` all off), stateless save design, reload-invariant `TyphoonSchedule.Met` ordering across 3-year windows and core 11g-1 sea-temperature / land-loss / dip-pull math hold. Clean tracked tree on `main` at `c5f0a69` (39 commits ahead of `origin/main`, 4 unrelated untracked files untouched); remote PR/check status not queried offline.

**Fixes for Claude (before 11g-3 / 11i).**
1. **First-8-days rule (`TileTyphoons.Reaching`, `ScheduledWeather`).** Guard `Reaching` on `Current.ProgramState == ProgramState.Playing && Find.TickManager is { gameStartAbsTick: > 0 } clock` and compute `earliest = (long)clock.gameStartAbsTick + clock.SettleTick + GraceDays * Day` (avoids `NullReferenceException` when `TickManager` is null and `ConfiguredTicksAbsAtGameStart` drift during site selection). Track `SettleTick` in `ScheduledWeather.IsCurrent` so the 2-day `state.Passes` cache invalidates on `ResetSettlementTicks()`. Keep map-free forecast/climatology `ScheduledWeather.SegmentAt` separate from the live colony settle cutoff.
2. **`TemperateForest` `TorrentialRain` forecast drop and mutator/rainfall eligibility (`TileRain.SampleYear`, `KnownWeather.HasTorrentialRain`, `TileStormReader.Supported`, `ScheduledWeather.Refresh`).** In `TileRain.SampleYear` (`src/Game/TileRain.cs:186-187`), `TorrentialRain` is absent from `TemperateForest`'s `defs`, so `defs.IndexOf(def)` returns `-1` and drops strong Monsoon 8–12 h heavy bands from the Weather tab estimate; resolve via `KnownWeather.AskFor(def, data.PrimaryBiome)` before `IndexOf`. Also align `HasTorrentialRain` / `Supported` / `state.Torrential` with `TileRain.BaseWeight` so rainfall curves or tile mutators that zero `TorrentialRain` fall back to `RainyThunderstorm` rather than skipping the stage in `HasLiveWeight`.
3. **11g-1 revision and meeting-storm edge bugs (`src/Climate/TyphoonSchedule.cs`).** In `TyphoonSurface.Cell` (`L143-L149`), check `!(Math.Abs(belt) < Rows)` before casting to `int` (on x64 Windows `(int)double.NaN == int.MinValue < Rows`, producing a negative index and `IndexOutOfRangeException`; on ARM64 it maps to row 0). In `TyphoonSchedule.Met` (`L386`), replace `order[j].Start / Hour` with `FloorDiv(order[j].Start, Hour)` so negative ticks (year `-1` on Day 0 spring starts) do not truncate toward zero and skip an hour.
4. **Presentation polish (`StormPresentation.cs`, `StormPresentationState.cs`).** End the `stageCount == 6` eye-entry `Level` ramp at `7.0h` (instead of `7.5h`) so tint, mist and extra rain finish fading before `Eye` (`Clear`) snaps `EvaluateVisual` to `Neutral` at `7.0h`. Early-return `1f` in `StormPresentationState.CurrentWindFactor` when `effect.Type == StormType.Typhoon` to skip unused `Envelope`/`SummerPhaseAt` work per tick.

**Two (or three) letters per typhoon (decision before 11i).** Today `TransitionTo(TorrentialRain)` and `SeasonalFlood` send two Odyssey letters (one hour apart) for both typhoons and strong rainy-season `Monsoon` storms; once 11i adds the 12 h warning that becomes 3 letters per river colony (6 across two colonies). A temporary veto (`BrightnessChanging`, brief freeze, `ForcedWeather`) during Core stage 1 also lets `state.Owed` call `TransitionTo(TorrentialRain)` a second time and fire a duplicate letter. Meanwhile `TyphoonTornado.TrySpawn` sends no letter or alert at all. Keep shared Defs untouched (§1); confirm with the owner before 11i whether to keep both Odyssey letters and make the 12 h warning a non-letter alert/message, or suppress `TorrentialRain`'s letter during warned Local Weather storms (and whether tornadoes should alert).

**Carry into 11g-3 (tornado review).**
- `TyphoonTornado.Open` and `@typhoon-tornado` check centerline ±0.5 cells rather than RimWorld's ~4.2-cell damage radius.
- Spawn at `EpisodeStart + 6.5h` leaves only 0.5 h before the Eye (`7.0h`) kills it (comment says 2 h into core).
- No `map.IsPlayerHome` guard on `TyphoonTornado.Tick`.
- Guard `CellFinder.RandomNotEdgeCell(15, map)` for tiny maps.
- Re-normalize `Heading` in `Steer` to `Mark + GenMath.PositiveMod(heading + side, 360f)` to prevent repeated negative turns from drifting toward `Mark / 2`.
- Toggling Typhoons off mid-tornado leaves an already-spawned marked tornado unsteered.

**World map and minor notes (for 11i).**
- `TyphoonWorldLayer.Key` misses `SummerMaximumTemperature` and `WinterMinimumTemperature`.
- Static `current` retains the previous `PlanetLayer`/`World` on the Main Menu while enabled.
- `Regenerate()` rebuilds all meshes in one frame every 30 in-game minutes; measure frame pacing at 3×/4× on 100% planets.
- The world map still draws storms during Days 0–7 while `Reaching` spares the colony (confirm UX with the owner).
- `EndedAt(tick)` removes the eye immediately while projected rain stripes and weather continue ~7.5–10.5 h.
- Near-equator bent-belt sources with `SeasonalShiftAmplitudeAt < 0.1 °C` pass `phase = 0` along the entire track.

**Next.** Hand back to Claude to apply the four scoped fix items and run targeted verification (`Climate.Tests` plus only affected checks), then open 11g-3.

<a id="fixes-11g2"></a>
#### 11g-2 review fixes · 19 December 2026 · Claude

All four items checked against the code, accepted and fixed. Trials stay off by default.
1. **First 8 days.** `Reaching` uses the colony's own settle date and filters nothing before a game is playing. Settling anew now refreshes an open map's two-day plan at once. `SegmentAt` no longer applies the colony's typhoon-free days, so a forecast shows every storm of the place.
2. **Temperate forest rain.** The Weather tab estimate now counts our torrential bands there as rain. They had been left to ordinary weather. A tile feature that rules torrential rain out now gives a rainy thunderstorm instead of a skipped stage. Not checked live, because no test tile has such a feature.
3. **Edge cases.** A missing belt value is rejected before it is turned into a map cell, and meetings before day 0 use the right hour.
4. **Eye.** The darkness is gone by hour 7, when the clear sky arrives. The unused wind work for typhoons is skipped.

| Check | Run | Passed |
|---|---|---|
| Release build and climate runner | | 13,820 |
| `@typhoon-outlook`, with early meetings and forest rain | `pickle-72zheh37` | 1/1 |
| `@typhoon-passage`, with settling anew on an open map | `pickle-lt2x8f4v` | 1/1 |
| `@long-storm` | `pickle-zytipwzr` | 1/1 |

**Still open from the review.** The tornado list goes to 11g-3, and the world map notes to 11i. The owner decides before 11i whether a tornado alerts, and whether the map shows storms that spare a new colony. A short veto in the core can still send the torrential rain letter twice. Fix it with the alert in 11i.

<a id="typhoon-alert"></a>
**Typhoon warning · owner decision · 19 December 2026.** An on-screen alert, not a letter. It must be hard to miss, stay until the typhoon arrives and count down the hours. Build it in 11i-2 on the game's own critical alert (red pulse, bell and bounce when it appears). Say which colony it is for and how strong the storm will be, and jump to the colony when clicked. The game's torrential rain and flood letters stay.

**Earlier hint · owner decision · 19 December 2026.** About 1.5 days before arrival, coastal colonies get a quiet alert such as “Unusual swells”, from the sailors' sign of swells arriving ahead of a storm. It gives no time, strength or direction, to build suspense and leave exact early forecasts to a weather technology add-on. It never appears before the storm has formed, so a storm born nearby gives a shorter hint or none. The red countdown replaces it at 12 hours. Inland colonies get only the countdown. The first-8-days rule applies to both. Leave out the clear-weather sign, which would change the colony's weather.

**Three signs · owner decision · 19 December 2026.** Replaces “inland colonies get only the countdown” above. From about 1.5 days before arrival, colonies get the signs people once watched for:

| Sign | Coast | Inland | When |
|---|---|---|---|
| Unusual swells | Yes | No | The whole hint period |
| Cirrus clouds | Yes | Yes | By day |
| Red sunset | Yes | Yes | Only around the colony's own sunset |

The other rules stay: no time, strength or direction, nothing before the storm has formed, the first-8-days rule, and the red countdown takes over at 12 hours. That leaves 24 hours of hints, so a storm seen from the full 1.5 days always has one sunset in it. Claude's suggestions for 11i-2: one quiet alert that lists the signs showing now, instead of three alerts, and no cirrus or red sunset while rain, snow or fog hides the sky.

**Red sunset tints the sky · owner decision · 19 December 2026.** The map's sky turns red around the colony's own sunset while the sign shows, fading in and out. Colour only: sky glow, solar power, crops and the weather stay the same. Reuse the storm colour path in `StormSkyPatch` and its off switch. With colours off, the alert still names the sign. In 11i-2, check that glow and solar output are unchanged and show the owner a screenshot beside an ordinary sunset.

<a id="weather-technology-hooks"></a>
#### Hooks for a later weather technology add-on · 19 December 2026

**Owner's idea, for a later add-on.** Colonists research weather, build simple weather stations and start recording. Only then do they get a Weather tab. Better research and more equipment give more information, including better typhoon forecasts. The owner wants hooks for this in the Weather tab now. The add-on itself is outside Task 11.

**Claude's proposal for the hooks.** Without the add-on, players see everything, as now.

| Hook | Built in | What it does |
|---|---|---|
| Tab in sections | 11i-2 | Summary, wind, climograph, wet and dry seasons, yearly rain, quarters, storms and typhoons, and temperature extremes each draw separately. `WeatherTab.Site.Describe` currently makes one fixed list of nine rows |
| One access check | 11i-1 | The tab asks one place whether a section may be shown for a tile. The add-on can answer shown, locked with a reason (such as “Needs a weather station”) or hidden. Locked sections show the reason |
| Forecast range | 11i-1 | One value for how many hours ahead the typhoon stripes reach, replacing the internal `TyphoonWorldLayer.HoursAhead`. Default 6 |

**Rules.**
- The hooks are a small public addition to `LocalWeatherAPI`. They change what is displayed, never the weather or the existing API results.
- If the add-on is missing, removed or throws an error, show everything.
- This mod saves nothing for it. Research, stations and records belong in the add-on's own save data.
- The typhoon signs and the 12-hour red countdown always work, so nobody needs the add-on for basic safety.
- Check with one targeted test using the `ConsumerSmoke` sample mod: lock a section, show its reason, then unlock it.

**Landing site · owner decision · 19 December 2026.** The full forecast always shows while choosing a landing site. The story reason: the colonists still have their ship's weather instruments before they escape in the drop pods. Once they land, the add-on's research and stations decide what they see.

**Tribal starts · owner decision · 19 December 2026.** A setting for hardcore players hides the weather information while choosing a site for a tribal start, so they work up the technology tree from nothing. Claude's placement: the setting belongs in the add-on and is off by default, because without the add-on nothing could ever unlock the information again.

What this needs from the hooks:
- The access check says whether the player is still choosing a site, and the technology level of their faction. Check in 11i-1 that both are known on the landing screen.
- It covers this mod's weather lines on the landing screen as well as the Weather tab. Otherwise a tribal player could still read them there.
- The game's and Planetsmith's own temperature and rainfall figures stay. They are not ours to hide.

**Open for the owner, when the add-on is designed.** Whether a station covers only its own colony or nearby tiles too, and what each level shows.

<a id="hazards-11g3"></a>
#### 11g-3 · Combined hazards and two-type tornadoes · 19 December 2026 · Antigravity → Claude

**Readiness check.** Tasks 01–09 (R5 accepted), 10 (Gate E accepted; 10d-2 misses accepted), 12 (12a–12c.1 accepted), 11a–11f (Gates A–D approved), 11g-1 (reviewed/revised), and 11g-2 (Gate E approved, reviewed, and all 4 fixes applied in `f614781`) are complete with no unexpected blockers. `main` started at `ce7d7d3` matching `origin/main` (4 unrelated untracked files untouched; `gh` blocked in sandbox, last confirmed empty). Holdout world `local-weather-11-confirm` remains untouched.

**Owner decisions incorporated (19 December 2026).** Two distinct stateless tornado types, both dormant behind `TyphoonTornado.TrialEnabled` (off by default):
- **Typhoon spin-ups (`TornadoKind.Typhoon`):** short (`900–2,400` ticks), narrow (`R = 2.2–2.6`, visual `0.52×–0.62×`), `1–4` spaced bursts per core (skipping the Eye), straight-line path aligned to cyclonic typhoon wind (reversing across an eye), calibrated to destroy roofs, `WoodDoor` (`104 HP`), and `WoodWall` (`195 HP`) while leaving stone walls (`360–510 HP`) standing.
- **Mid-latitude supercells (`TornadoKind.Supercell`):** wide (`R = 4.5–6.0`, visual `1.07×–1.43×`), single tornado per severe continental `Squall` storm (`SupercellChance = 0.22 × potential × strength`), long-tracked (`3,600–10,080` ticks, wandering noise), derived from westerly wind shear (`BeltScore`), `Moisture`, continental swing (`Continentality`, `Summer − Winter`), and flat/small-hill terrain, calibrated so a single centerline pass of peak T3 destroys every wall up to `LimestoneWall` (`465 HP`) while leaving `GraniteWall` (`510 HP`) barely standing (wandering trials can still collapse granite).

**Changed files.** `src/Climate/TornadoProfile.cs`, `src/Game/TyphoonTornado.cs`, `src/Patches/TornadoPatch.cs`, `src/Patches/StormStagePatch.cs`, `src/Bootstrap/LocalWeatherMod.cs`, `tests/Climate.Tests/TornadoProfileChecks.cs`, `tests/Climate.Tests/Program.cs`, `tests/Pickle.Steps/TyphoonStageSteps.cs`, `tests/Pickle.Steps/CombinedHazardsSteps.cs`, `Mod/Pickle/Features/combined-hazards.feature`, [docs/COMBINED_HAZARDS.md](docs/COMBINED_HAZARDS.md).

**Checks run (scoped per `AGENTS.md`).**
- `DOTNET_CLI_HOME=/tmp/dotnet-home /opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release --no-restore -p:UseSharedCompilation=false` — **`13,820 passed, 0 failed`** (includes `TornadoProfileChecks`).
- `/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore -p:UseSharedCompilation=false` — **`0 warnings, 0 errors`** (`Mod/1.7/Assemblies/` contains only `LocalWeather.dll`).
- `zsh .local/11a/run.sh 'all-dlcs|@typhoon-tornado|0'` (`pickle-ftpvfkuw`, windowed `1600×900`): all assertions, 6 tornado review fixes, 4 comparison screenshots (`tornado-{compare-3up,typhoon,original,midlat}.png`), direct-hit wall calibration, and map-size damage matrix completed and wrote `.local/11g-typhoon/tornado-11g3.json`. Logged one unrelated RimWorld map-switch error (`Called DrawWorldLayers() but already regenerating`).
- `zsh .local/11a/run.sh 'all-dlcs|combined-hazards.feature|0'` (`pickle-cw6gl7xr`, windowed `1600×900`): **`3/3 passed, 0 failed, 0 skipped, 0 flaky, exit 0`**; wrote `.local/11g-3/combined-hazards.json`.

**Skipped (with rationale).** `@typhoon-passage`, `@typhoon-outlook`, `@typhoon-map`, `storm-*`, `river-flood`, `wind-*`, Core-only, Windows, holdout (`local-weather-11-confirm`), and full suite: untouched subsystems already verified in `f614781` and earlier gates; holdout reserved for 11h.

**Key results & limitations.** Full tables in [docs/COMBINED_HAZARDS.md](docs/COMBINED_HAZARDS.md). `OffsetFromDailyRandomVariation` is **not** JIT-inlined in 1.7.5041 (`patched=True, calls=2` live). Colour-only sky keeps `0.0000` glow/solar diff across all 30 storm × condition pairs; forced weather (`BloodRain`, `DeathPall`, `UnnaturalDarkness`, `WeatherController`), `Drought`, and `Flashstorm` rain-lock all yielded and rejoined cleanly. Cold survival at `4b` (`ColdSnap + VolcanicWinter + Blizzard`, `−30.4 °C`): unprepared `3/3` dead vs. prepared `0/3` downed/dead. Caveats recorded honestly: static Group 4 snapshot did not run dimmed `Running` ticks, Group 5 solar generator was un-wired (`0 W`), Group 6 500-tick post-strike window had `0/120` walls burned.

**Owner decisions confirmed (19 December 2026).** Tornadoes avoid mountains for both types; funnel visual scale differences (`0.62×` / `1.00×` / `1.43×`) accepted; `Supercell` tier `DamageScale` tuned down (`T0: 1.00`, `T1: 1.02`, `T2: 1.05`, `T3: 1.08`) and verified in `pickle-5upo6gvj` (`Climate.Tests` `13,820 passed, 0 failed`, Release build `0` warnings/errors): peak Supercell T3 destroys `WoodDoor`, `WoodWall`, `SteelWall`, `MarbleWall`, `SlateWall`, `SandstoneWall`, and `LimestoneWall` (`465 HP`) while leaving `GraniteWall` (`510 HP`) barely standing at **`52/510 HP`** (`~10%`).

**Owner decisions before 11h.** Confirm typhoon burst counts (`1–4`), `SupercellChance` (`0.22`), and tiny-map (`75×75`) severity.

<a id="review-11g3"></a>
#### 11g-3 review · 19 December 2026 · Claude

**Verdict.** No bug found in the mod code by reading `be666b3` and `eb356f7`. Trials stay off by default. Groups 1–3 of the hazard matrix match their saved results. Parts of groups 4–6 and the damage table do not measure what they report, so 11g-3 stays open. No game was launched for this review.

**Fixes.**
1. **Tornado scenario has no pass.** `@typhoon-tornado` is recorded as failed, 0/1, in both `pickle-ftpvfkuw` and `pickle-5upo6gvj`. Its own assertions held. The same logged `DrawWorldLayers` error failed it both times, at the 250 to 75 map switch that 11g-3 added. Fix the switch in the test before running it again.
2. **Supercells barely tested.** They never spawned on their own in game: the squall-hour trigger, the tile's potential and the chance draw have only unit checks. The mountain sweep used 24 typhoon tornadoes of tier 2 and no supercell, though small hills can hold rock.
3. **Damage table counts false hits.** In both the 11g-2 and 11g-3 files, trials far from the base alternate between no damage and about 100–130 HP with 5–6 roof cells gone, whatever the tornado type. The likely cause is rebuilding the test base. The single control without a tornado came first and showed nothing. Leaving those out, 250 × 250 maps had no clear hit in 20 typhoon tornadoes and 3 in 20 supercells. Typhoon storms can bring up to four tornadoes, but one was tested.
4. **Group 4 proves nothing about storm skies.** The pinned storm ends 30,000 ticks after the pin, and the test jumps about 60,000 before reading. The storm sky was off in all three modes, so the 0.0000 difference is empty. `state.Running` is not the cause, because the override is read first. The 11e checks of colour and dimming still stand.
5. **Group 5 solar is a sign error.** The test negates the solar output, then cuts negatives to zero. Wiring is not involved. The pinned storm also covers 12 of the 24 hours, and there is no run without the storm or heat wave.
6. **Group 6 does not answer its question.** Every arm gets 20 strikes, so the extra fire loss from added rainy-season thunder is still unknown.
7. **Text.** `COMBINED_HAZARDS.md` §3 gives 13/60 and 3/60 deaths where the final table has 4 and 2, and still asks about mountains, which the owner settled. The handoff above still says peak supercells destroy granite. A granite wall survives one pass, but 16 were destroyed in one wandering trial.

**How often tornadoes come.** Gate E asked for this and the handoff has no figures. Calculated from saved worlds, before live weather vetoes:

| Type | Where | How often |
|---|---|---|
| Supercell | 8–9% of land on two worlds, 22% on the southern one, treating all land as flat, so an upper limit | One per 5–6 years on a typical such tile, one per 3 years on the worst. About 18% are peak tier |
| Typhoon | East coasts, belt 20–30° | 0.4–1.1 a year |
| Typhoon | East coasts, belt 30–36° | 0.1–0.6 a year |

About half of typhoon cores (45–66%) now bring at least one tornado, against about 35% at Gate E.

**Earlier groups.** 01–10, 12 and 11a–11g-2 have no open blocker. No open pull requests. Carried: Windows to the release check, the double torrential rain letter and the world map notes to 11i.

**Next · Antigravity.** The owner sent fixes 1–7 back to Antigravity on 19 December 2026. Work on `main`, change tests and docs only, and keep the trials off by default. If a fix needs a mod code change, report it first.
- Test a supercell spawning on its own at the squall hour, and supercells steering on a small-hills map with rock.
- Run a control without a tornado beside every damage trial, and test a full typhoon core with all its bursts.
- For groups 4–6, keep the storm active while measuring, add runs without the storm or heat wave, and compare fires at ordinary and added thunder rates.
- Run two windowed scenarios: `@typhoon-tornado` and `combined-hazards.feature`. Rerun a failure at most once without a targeted fix. No full suite and no holdout world.
- Correct the text, record run IDs and verdicts as saved in `summary.json`, commit, and hand back to Claude for review.

The owner then decides burst counts, supercell chance and very small maps. Do not start 11h before that.

<a id="fixes-11g3"></a>
#### 11g-3 review fixes · 19 December 2026 · Antigravity → Claude

**Scope.** Tests and docs only (`git diff src/` empty). All trial switches remain off by default. Holdout world `local-weather-11-confirm` was untouched; 11h was not started; burst counts, `SupercellChance` (`0.22`), and small-map severity were not changed.

**Fixes applied (1–7):**
1. **Map switch `DrawWorldLayers` error (`TyphoonStageSteps.cs`):** Added `AbandonSafely`, opening the new map (`flat` `250×250` and distinct adjacent `flat75` `75×75`) *before* abandoning the previous one and dropping `WaitFrames` during switches. Zero `DrawWorldLayers` errors in both final runs.
2. **Supercell live auto-spawn & SmallHills steering (`TyphoonStageSteps.cs`):** Verified `TyphoonTornado.SupercellPotential(mountainMap) == 0.0`. On `SmallHills` tile `91260` (`rock = 5.9%`, `potential = 0.750`), a `T3` supercell auto-spawned at the squall hour, faded when the squall ended, and passed a 12-supercell (`6 T2 / 6 T3`) steering sweep (`215,444` swept points, `center over mountain = 0`, `own-disk mountain ticks = 11`, `headingBad = 0`).
3. **False hits, paired controls & full typhoon cores (`TyphoonStageSteps.cs`):** Cleared roofs and `roofCollapseBuffer` before removing walls in `Build()` and calibration. Ran a paired no-tornado control beside every trial (`64/64` had `gone=0, torn=0, hurt=0, dead=0`; wood arms recorded `0–7` natural `RainyThunderstorm` lightning hits, `0` on granite). Ran full 5-hour typhoon cores (`meanBursts = 3.33–3.67`, max `4`). Updated direct-hit calibration: `supercell_peak_t3` left `GraniteWall` at `40/510 HP`.
4. **Group 4 sky overlaps (`CombinedHazardsSteps.cs`):** Fixed `PinVisual` to compute `GenTicks.TicksAbs` inside the delegate (with peak envelope for 4-stage `Typhoon`), fixed solar output sign, and asserted `TryGetEffect`, `BlendWeight > 0.3`, `GlowMultiplier < 0.99`, and dimmed drop whenever `controlGlow > 0.05`.
5. **Group 5 storm temp & power (`CombinedHazardsSteps.cs`):** Fixed solar sign, set `WindBoundedToTask10 = false` in `AllStormSwitches(true)`, kept storms active for all `240/240` sampled ticks over 24 h, and added matched 2×2 controls at Site `8` (`Settled` ± `HeatWave`) and Site `6` (`Clear`/`Dust` ± `HeatWave`, dim on/off).
6. **Group 6 thunder fire losses (`CombinedHazardsSteps.cs`):** Paired-seed comparison at ordinary vs. added rainy-season thunder rates (`1,250`-tick spacing, `2,500`-tick burn, wood stacks as fuel): Site `2` `14` vs. `25` strikes (`26→20` walls, `19→36` fuel), Site `7` `24` vs. `26` strikes (`8→20` walls, `27→28` fuel), Site `5` dry control `14` strikes (`120/120` walls, `65/65` fuel).
7. **Outdated text:** Updated [docs/COMBINED_HAZARDS.md](docs/COMBINED_HAZARDS.md) with all fresh tables, the tornado frequency table from `#review-11g3`, corrected §3 deaths (`12/60` on `75×75` Supercell T3, `1/60` Typhoon T3), and removed the settled mountain question; fixed the granite wording in `#hazards-11g3` above.

**Runs & exact `summary.json` verdicts (windowed `1600×900`, seed `5122`):**
- Build: `/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore -p:UseSharedCompilation=false` — **`0 Warning(s), 0 Error(s)`**.
- Intermediate failed attempts (before final fix):
  - `pickle-bstyf9t7` (`@typhoon-tornado`): **`0/1 passed, 1 failed, 0 skipped, 0 flaky`** — `Expected 1 auto-spawned supercell at squall hour, got 0` (cold mid-latitude season vetoed `RainyThunderstorm`; fixed with warm-season midday advance).
  - `pickle-4917jigk` (`@typhoon-tornado`): **`0/1 passed, 1 failed, 0 skipped, 0 flaky`** — `250x250 Typhoon wood: 1/12 no-tornado controls had damage` (later confirmed as lightning `lost=116, gone=0, torn=0, hurt=0, dead=0`; changed to log every control hit and finish all 6 arms).
- **Final passing runs:**
  - `pickle-yjvq39g7` (`@typhoon-tornado`): **`1/1 passed, 0 failed, 0 skipped, 0 flaky, exitReason: "passed"`** (`150,498 ms`, 1 attempt, zero `DrawWorldLayers` errors).
  - `pickle-zvu0rnj_` (`combined-hazards.feature`): **`3/3 passed, 0 failed, 0 skipped, 0 flaky, exitReason: "passed"`** (`21,490 / 6,312 / 59,606 ms`, 1 attempt each).

**Skipped:** Full suite, `local-weather-11-confirm`, and untouched scenarios (not requested; scoped to the two specified scenarios). **Next · Claude:** Review fixes 1–7 and `pickle-yjvq39g7` / `pickle-zvu0rnj_`. Owner then decides burst counts, `SupercellChance`, and `75×75` severity before starting 11h.

<a id="close-11g3"></a>
#### 11g-3 fixes accepted · 19 December 2026 · Claude

**Verdict.** Fixes 1–7 accepted at `1b81d5c`. Read the test changes and matched the damage, sky, power and fire tables to the saved files. `summary.json` confirms both final passes, 1/1 and 3/3, with no skips or flakes, and the two earlier failures. `src/` and `Mod/` are unchanged. No game launched for this check.

**Reading the numbers.**
- The typhoon damage arms use full-strength storms only, averaging 3.3–3.7 tornadoes per core. The [calendar average](#review-11g3) is 0.5–0.9. All trials use peak tier tornadoes, and all five colonists stand in one room.
- On 250 × 250 maps tornadoes tore roofs in 3 of 20 typhoon cores and 3 of 20 supercells. On 75 × 75 maps it was 12 of 12 and 11 of 12.
- Extra rainy-season thunder showed no clear effect on fire losses. Claude corrected the wording and a broken link in [COMBINED_HAZARDS](docs/COMBINED_HAZARDS.md).
- Turbine differences between single 24-hour runs, such as with and without a heat wave, are ordinary wind variation.

**Open.** Windows stays with the release check, and the 11i items are unchanged. **Next · owner:** decide burst counts, supercell chance and very small maps. Then Antigravity starts 11h.

<a id="typhoon-count-11g3"></a>
#### 11g-3 · One to ten typhoon tornadoes · Claude · 19 December 2026

**Owner decisions.** Tornadoes stand in for typhoon damage, so every typhoon core brings at least one. They are not aimed. The owner offered 1–8 or 1–10 by strength and Claude chose 1–10. Supercell chance stays 0.22. No change to damage on very small maps was asked for.

**Built, off by default.** One tornado at strength 0.4, rising evenly to ten at 0.75, because saved worlds almost never give a colony a stronger core (highest seen 0.82). Each has its own share of the core, and none forms in or just before the eye. A typhoon without a core here brings none. Scope: `TornadoProfile.cs`, `TyphoonTornado.cs` and their tests.

**How many.** East coasts at belt 20–30° average about 4 per core and 2–6 a year. At 30–36° it is 4–5 per core and 0.7–3.4 a year. About 3–12% of cores on these coasts bring eight or more. Calculated from two saved worlds, before live weather vetoes.

**Damage.** 250 × 250 map, a 31 × 25 base of twelve rooms and six colonists, with a control without tornadoes beside every storm:

| Storm | Tornadoes | Walls | Storms that hit the base | Mean wall health lost, all storms | Worst | Deaths |
|---|---:|---|---:|---:|---:|---:|
| Typical (0.5) | 4 | Wood | 6 of 30 | 1.0% | 10.2% | 1 of 180 |
| About the strongest seen (0.76) | 10 | Wood | 11 of 30 | 3.0% | 27.4% | 1 of 180 |
| About the strongest seen (0.76) | 10 | Granite | 3 of 10 | 0.9% | 4.2% | 0 of 60 |

Two controls lost 22 and 76 HP to lightning and none lost a roof. The older damage tables use full-strength storms at peak tier, which colonies do not see.

**Checks.** Climate runner 13,820 passed. Release build clean. Windowed `@typhoon-tornado` passed 1/1 (`pickle-ljdh3_iy`), no skips or flakes. Not tested: very small maps and an eye storm's tornadoes live (their times are checked).

**Accepted · 19 December 2026 · owner.** 11g-3 is closed. Two owner changes followed:
- **Map size.** The count scales with map area, with 250 × 250 as the base, so every map has the same number of tornadoes per cell. A core still brings at least one. Not run in game, since only the count changes. The climate checks (13,820) and Release build passed.
- **Standard colony.** The owner's six-pawn base for later tests is in the [development setup](docs/DEVELOPMENT.md#standard-colony). The table above used the earlier 31 × 25 base.

| Map | Weakest core | Typical (0.5) | Strongest seen (0.76) |
|---|---:|---:|---:|
| 75 × 75 | 1 | 1 | 1 |
| 200 × 200 | 1 | 2 | 6 |
| 250 × 250 | 1 | 4 | 10 |
| 300 × 300 | 1 | 5 | 14 |
| 325 × 325 | 2 | 6 | 17 |

**Next · Antigravity:** 11h. First settle the [temperature range calculation](#temperature-whiskers) on the nine development sites, which is due before the freeze. Then freeze, and only then open the held-out world.

<a id="freeze-11h"></a>
#### 11h · Temperature whiskers settled and tuning frozen · 19 December 2026 · Antigravity

**Earlier phases check.** Tasks 01–09 (R5 accepted), 10 (Gate E accepted; 10d-2 misses accepted), 12 (12a–12c.1 accepted), and 11a–11g-3 (Gates A–E approved; 11g-3 closed by the owner at `b67ec1c`, followed by planning-only commits `1b1c30b..ffcb87f`) are complete with accepted deferrals (Windows at release check; double torrential letter, world map notes, and weather-tab/settings items in 11i). Started from `ffcb87f` on `main`. Four unrelated untracked files (`Gemini_Generated_Image_v9hx23v9hx23v9hx.jpeg`, `sandstorm.prin`, `sandstorm.prproj`, `steam_workshop_presentation_media_proposal.md`) left untouched. Holdout world `local-weather-11-confirm` remains **untouched**.

**Settled temperature whisker calculation (`8abd203`).** Added pure, game-free [TemperatureRange.cs](src/Climate/TemperatureRange.cs) (zero RimWorld/Unity/Planetsmith types, zero RNG, no `src/UI/` changes — display stays in 11i-2). `StormTrial.TryOffsets` now delegates to `TemperatureRange.TryModel` as the single source of truth.
- **Inputs & scaling:** 20 local years of hourly midpoints (`HoursPerYear = 1,440`, `SampleYears = 20`, `28,800` samples). Applies `DiurnalSwingFactor` once in the seasonal+solar baseline and the Gate A distribution-A multiplier `m` once to the random residual (`TryScaleHourlySeries`).
- **Proportional offsets (saved-precision `Continentality` via half-float quantization):** `m = (0.60 + 0.40 × inland) × (0.65 + 0.95 × clamp((|belt| − 20) / 30, 0, 1))`, domain `[0.39, 1.60]`. Heat wave `+10m °C`, cold snap `−(200/17)m °C`, volcanic winter `−(70/17)m °C`.
- **Event scan & inward suppression:** Complete 84 h events with 4.8 h ramps (`IncidentHours = 84`, `RampHours = 4.8f`), never wrapping past the final captured hour (`lastStart = N − 84`). Start eligibility: heat `seasonal ≥ 20 °C`, cold `0 < seasonal < 15 °C`. O(N) prefix-sum scan assigns each affected hour (including cross-quadrum and Q4→Q1 rollover tails) to its own quadrum. Suppresses inward extensions (`HeatHigh = null` when `≤ OrdinaryHigh`, `ColdLow = null` when `≥ OrdinaryLow`). `VolcanicLow = OrdinaryLow + VolcanicWinter` is kept separate for the tooltip.
- **Fixed vs unavailable:** `TryFixed(constantTemp)` returns `IsFixed = true` with `OrdinaryLow == OrdinaryHigh == T` and null extensions; invalid/missing inputs return `false`.
- **Verification (offline, zero game launches):**
  - `src/LocalWeather.csproj` Release build: `0 Warning(s), 0 Error(s)`; `Mod/1.7/Assemblies/` contains only `LocalWeather.dll`.
  - `tests/Climate.Tests` default run (includes `TemperatureRangeChecks.Check()`): **`13820 passed, 0 failed`**.
  - `tests/Climate.Tests -- temperature-whiskers .local/11a/fixtures`: **36/36** site-quadrums exact `0.1 °C` match with [docs/STORM_REGION_TABLES.md](docs/STORM_REGION_TABLES.md); **Core vs all-DLC exact match** across all 9 development sites; suppressed inward cold extensions verified as **`4a Q1` (`−26.7`), `4b Q1` (`−43.4`), `4b Q3` (`−32.1`)** while `4a Q3` (`−21.1`) and `4b Q4` (`−35.0`) are retained; warmed `TryCalculate` latency **`0.264 ms/tile`**.
  - `python3 -m unittest discover -s tests/ReleaseChecks -p 'test_*.py'`: **`53 tests OK`**.
  - `python3 tests/ReleaseChecks/storm_regions.py | diff -u docs/STORM_REGION_TABLES.md -`: empty diff.

**Frozen tuning (code commit `8abd203`).** **No tuning edits are permitted after opening `local-weather-11-confirm`.**

| Subsystem | Source file(s) | Frozen parameters |
|---|---|---|
| Weather & daily swing presets | `WeatherTuning.cs`, `WeatherTendency.cs`, `TemperatureTendency.cs` | Balanced default: rain contrast `1.0`, bounds `0.25–1.75`, seasonal rain strength `0.75`, min amplitude `0.1`, fog boost `0.25`; swing `0.65 + 0.60×inland + 0.20×dryness`, `damp = 0.8`, Balanced bounds `0.85–1.15`; Extreme envelope `1.75 / 0.10–2.50 / 0.75 / 1.5 / 0.55–1.60` |
| Regional wind | `RegionalWind.cs` | Speed bounds `0.04–2.0`, max strength `0.30`; weights: belt `0.60`, exposure `0.40`, monsoon `0.60` (Gate B override); 7-knot raised-cosine belt profile |
| Temperature variation, incidents & whiskers | `TemperatureRange.cs` | `m = (0.60 + 0.40×inland) × (0.65 + 0.95×clamp((|belt|−20)/30, 0, 1))`; heat `+10m`, cold `−(200/17)m`, volcanic `−(70/17)m`; 20 y hourly midpoints, 84 h / 4.8 h ramps; heat `≥20 °C`, cold `(0, 15) °C`; inward suppression enabled |
| Storm classification & chances | `StormClimate.cs` | `FreezingMargin = 5 °C`, rain min `0 °C`, snow max `−0.5 °C`; local-only fields, saved-precision `WetShare`, east-ocean cyclone screen, inland-only blizzards (`inland ≥ 0.7`), `shadow ≥ 0.5` dry lightning; Thunder `0.05–0.20`, Settled `0.02–0.06`, Monsoon `0.060`, Marine usual `0.06×wind` / autumn peak `0.12–0.21`, CoastalSnow `0.10`, InlandSnow `0.035`, Squall `0.09`, DryLightning `0.025`, Dust `0.04`; `ThunderChance = min(1, ramp(T, 12, 26) × ramp(moisture, 0.5, 1.5) × (0.5 + strength))` |
| Storm schedule & rain range | `StormSchedule.cs`, `RainRange.cs`, `TileRain.cs` | 10° latitude bands, max span `5 d`, max radius `14°`; Thunder 2 slots (5–9°), Settled 1 (8–14°), Monsoon 1 (8–13°), Marine 1 (7–12°), CoastalSnow 1 (6–10°), InlandSnow 1 (8–13°), Squall 1 (5–9°), DryLightning 1 (5–8°), Dust 1 (6–11°); Monsoon strength-scaled length (13–48 h, heavy 2–12 h), year/pulse multipliers (`0.2+2.4u²`, `40% 2.2 / 60% 0.2`, south shift 30 d); Blizzard & TorrentialRain at `strength ≥ 0.75`; `RainRange`: 100 runs, deterministic seed `5122`, middle 80% |
| Storm presentation | `StormPresentation.cs` | `RampTicks = 3000`; wind peaks: Settled `0.85`, Marine `1.06+0.18w+0.06sw`, Squall `1.24–1.34`, InlandSnow `1.14–1.24`, CoastalSnow `1.08–1.15`, Dust `1.18–1.26`, Thunder `1.08–1.14`, Monsoon `1.06–1.12`, DryLightning `1.02–1.05`; dimming floors: Dust/Typhoon `0.55`, Squall `0.65`, Thunder `0.68`, Monsoon `0.78`, InlandSnow `0.80`, Marine `0.84`, DryLightning `0.86`, CoastalSnow `0.88`; approved sky palettes incl. Sandstorm & Dust Round 13 |
| Flooding | `StormFlood.cs` | Weights: Monsoon `0.25`, Typhoon `0.25`, Marine `0.05`, others `0`; `OffPeak = 0.2`, `Chance = weight × moisture × season × (0.5 + strength)`; snowmelt winter `≤−5 °C`, warming `−1..10 °C`; peak window `≥ 0.5 × peak` with `minPeak = 0.02` |
| Typhoons | `TyphoonSchedule.cs`, `TileTyphoons.cs`, `TyphoonWorldLayer.cs` | `SeaLagDays = 7`, `WarmSea = 26 °C`, `LandLoss = 0.07`/tile, `Weakest = 0.15`, `Spent = 0.10`, `Newborn = 0.18`, `GrowthPerDay = 2`, `Maturity = 1.5–2.5 d`, `DipPull = 5`, `Apart = 13.5°` (1,500 km), `Meeting = 9°` (1,000 km), `EyeWithin = 2°` at `strength ≥ 0.55`, `Width = 6–10°`, `Days = 5` (legs 3 / 0.9 / 0.6 / 0.5 d), core `strength ≥ 0.4`, warning `12 h`, `HoursAhead = 6`, first 8 days suppressed on colonies |
| Tornadoes | `TornadoProfile.cs`, `TyphoonTornado.cs` | Typhoon: 1–10 per core from `strength 0.4..0.75` on `250×250` scaled by map area (min 1), T0–T3 (`R = 2.2–2.6`, dmg `0.75–1.35×`, visual `0.52–0.62×`, `900–2400` ticks); Supercell: `SupercellChance = 0.22 × potential × strength`, T0–T3 (`R = 4.5–6.0`, dmg `1.00–1.08×`, visual `1.07–1.43×`, `3600–10080` ticks); stateless `Tornado.direction` marks; mountain avoidance on spawn & movement |

**Dormant trial switches confirmed `false` by default (11/11):** `ScheduledWeather.{TrialEnabled, ExtendedTrial, TyphoonTrial}`, `StormPresentationState.{WindTrialEnabled, VisualTrialEnabled, DimmingTrialEnabled, HeavyRainTrialEnabled}`, `RiverFlood.{EpisodeTrialEnabled, SeasonTrialEnabled}`, `TyphoonTornado.TrialEnabled`, `TyphoonWorldLayer.TrialEnabled`.

**Next · owner:** approve the 5 windowed held-out runs on `local-weather-11-confirm` before Antigravity builds or launches the game.

<a id="confirm-11h"></a>
#### 11h · Held-out confirmation on `local-weather-11-confirm` · 19 December 2026 · Antigravity → Codex

**Freeze preserved.** Tuning remained frozen at **`8abd203`** (`git diff 8abd203 -- src/` empty). All **11/11** dormant trial switches remain `false` by default and are reset in `[AfterScenario]`. Zero retuning was performed after opening `local-weather-11-confirm`.

**Environment.** RimWorld `1.7.5041 rev1065` (macOS arm64, windowed `1600×900`), Planetsmith `2.3.1`, Planetsmith - Settlements Addon `1.0.1`, seed `5122`, `local-weather-11-confirm` (`50%` coverage, default Planetsmith settings). Full per-role tables in [docs/HOLDOUT_CONFIRMATION.md](docs/HOLDOUT_CONFIRMATION.md).

**Final passing windowed runs (exact `summary.json` verdicts verbatim):**
- **Launch 1 (`all-dlcs` · `holdout-confirm-discover.feature`, `pickle-kua0x4d5`, init count `1`):** `{"total":1,"passed":1,"failed":0,"skipped":0,"flaky":0,"exitReason":"passed","scenarios":[{"name":"Discover nine confirmation roles, verify reload parity, capture baselines and world census","outcome":"Passed","durationMs":19239,"attempts":1}]}`
- **Launch 2 (`all-dlcs` · `holdout-confirm-storms.feature`, `pickle-1mdxt27d`, init count `1`):** `{"total":1,"passed":1,"failed":0,"skipped":0,"flaky":0,"exitReason":"passed","scenarios":[{"name":"Compare 15-year controlled storms and record one unfiltered continuous year","outcome":"Passed","durationMs":500432,"attempts":1}]}`
- **Launch 3 (`core-fresh` · `holdout-confirm-core.feature`, `pickle-5cubl8tp`, init count `1`):** `{"total":1,"passed":1,"failed":0,"skipped":0,"flaky":0,"exitReason":"passed","scenarios":[{"name":"Verify Core parity, baselines, temperatures, 15-year paired storms and unfiltered year","outcome":"Passed","durationMs":401372,"attempts":1}]}`
- **Launch 4 (`all-dlcs-absent` · `holdout-confirm-absent.feature`, `pickle-om7gf3cn`, init count `0`):** `{"total":1,"passed":1,"failed":0,"skipped":0,"flaky":0,"exitReason":"passed","scenarios":[{"name":"Capture absent control baselines on locked confirmation fixtures","outcome":"Passed","durationMs":13497,"attempts":1}]}`
- **Launch 5 (`core-absent` · `holdout-confirm-absent.feature`, `pickle-bwur73r4`, init count `0`):** `{"total":1,"passed":1,"failed":0,"skipped":0,"flaky":0,"exitReason":"passed","scenarios":[{"name":"Capture absent control baselines on locked confirmation fixtures","outcome":"Passed","durationMs":11636,"attempts":1}]}`

**Intermediate failed / superseded harness runs (all resolved in test harness only; zero `src/` edits):**
- `pickle-tusz08cf` (`all-dlcs` · `holdout-confirm-storms.feature`): `1/2 passed, 1 failed, 0 skipped, 0 flaky, exitReason: "failed"` (`Scenario 1` passed in `146,065 ms`; `Scenario 2` timed out at `180 s` inside `GenerateWorldAndStart`).
- `pickle-greg99vk` (`all-dlcs` · `holdout-confirm-storms.feature` Scenario 2 retry): `0/1 passed, 1 failed, 0 skipped, 0 flaky, exitReason: "failed"` (`WaitUntil` timed out at `120 s` in `LoadGame`).
- `pickle-wfrylym6` (`all-dlcs` · `holdout-confirm-storms.feature` single-scenario): `0/1 passed, 1 failed, 0 skipped, 0 flaky, exitReason: "failed"` (`WaitUntil` timed out at `120 s` in `SaveAndReload`).
- `pickle-fhq52eh1` (`all-dlcs` · `holdout-confirm-storms.feature` built-in reload): `0/1 passed, 1 failed, 0 skipped, 0 flaky, exitReason: "failed"` (`WaitUntil` timed out at `180 s` in `GenerateWorldAndStart`).
  - **Root cause found via `ilspycmd` on `Verse.LongEventHandler`:** non-null `textKey` (`"GeneratingMap"` / `"LoadingLongEvent"`) with `doAsynchronously: false` stalls forever when the windowed app is occluded on macOS because `ShouldWaitUntilDisplayed` waits for `LongEventsOnGUI()`. Fixed in test steps by passing `textKey: null`.
- Superseded partial 8/9 or 0/9 JSON runs from checking `TileFinder.IsValidTileForNewSettlement` *after* settling: `pickle-wjg6u3od` (`1/1 passed`, `ReloadParity.Sites` empty), `pickle-xgvmi4o1` (`1/1 passed`, `Core` post-settle empty), `pickle-czjdddei` (`1/1 passed`, `all-dlcs-absent` missed role `1`), `pickle-bktja_0z` (`1/1 passed`, `core-absent` missed role `1`). Fixed by checking `Current.Game.FindMap(tile) != null || TileFinder.IsValidTileForNewSettlement(tile)` and re-run cleanly above.

**Headline per-role results (zero misses, zero unavailable; full tables in [docs/HOLDOUT_CONFIRMATION.md](docs/HOLDOUT_CONFIRMATION.md)):**
- **Discovery & DLC biome parity:** `152,517` land tiles, `139,559` common-eligible, **`3`** southern roles (`2`, `4b`, `7`; zero forced south). **8/9** roles have identical biomes on `all-dlcs` and `core`; role **`4a` (`129559`)** is `Scarlands` on `all-dlcs` vs `TemperateForest` on `core`.
- **Reload parity:** **9/9** exact on quantized climate, wind, 11b climate, 20 y ordinary storm calendar, and 20 y typhoon calendar on both profiles. Max `TileRain` reload drift: `0.000046` rain / `0.000103` snow (`all-dlcs`), `0.000049` / `0.000113` (`core`). Visited NPC settlements: tile `811` (`all-dlcs`, `247` unloaded), tile `1302` (`core`, `247` unloaded).
- **100-year Absent vs API-only parity:** **`0` tick diff and `0` start diff** across all **9/9** roles on both `all-dlcs` and `core`.
- **Gate A 15-year paired storms (`±5.00 pp` inclusive):** **0 misses** on all 9 roles' rain (`all-dlcs` `−1.25` to `+2.13 pp`; `core` `−1.14` to `+2.19 pp`) and cold-site snow (`4a`: `−1.39` all-DLC / `+0.00` Core; `4b`: `+2.12` all-DLC / `−0.75` Core). **`0` unexpected missed stages**, **`0` calendar disagreements**, coldest thunder `≥ 0.0 °C` everywhere.
- **Gate A Round 3 temperature incidents (15 eligible windows across 9 confirmed roles, 9 histories):** `36 h` median same-date record pass **`94.6–95.7%`** heat and **`99.0–99.8%`** cold (**`100.0%`** at `84 h` everywhere). World volatility census (`n = 151,803`): **`46.9%` calm**, **`38.4%` middle**, **`14.7%` volatile**. Max solar reconstruction error `0.000001 °C`.
- **Honest role-level zeros for Codex & owner review at Gate F (no retuning performed):**
  - **Role `7` (`275880`, typhoon role):** **`0` typhoons** (0 cores, 0 typhoon tornadoes, 0 storm floods, `Unexplained:12`) in years 2–21; role `2` (`89773`) saw `6` weak passages (`0` cores, max strength `0.30`). World east-coast census confirms typhoons are active (`20–30° E`: `0.53` pass/y, `0.12` cores/y, `0.51` tornadoes `250×250`/y, `4.14`/core; `30–36° E`: `0.34` pass/y, `0.13` cores/y, `0.49` tornadoes/y, `3.74`/core).
  - **Role `8` (`199452`, settled role):** **`0` `Settled` episodes** in 20 y (`—` in 11b) because moisture is `1.09` (`> 1.0` cutoff; frozen 11a-3 discovery rule did not filter role `8` on `aridity < 1.0`).
  - **Role `4b` (`168350`, cold blizzard / squall role):** `47` summer `Squall` episodes in 20 y, **`0` supercell spawns** (`SupercellPotential = 0.000`, even flat ref `0.000`). World supercell scan (`n = 36,186`): **`8.08%`** actual eligible (`10.16%` flat upper bound), **`0.111/y`** mean on 50 sampled eligible tiles (`0.45/y` max, `14.4%` peak T3).

**Offline verification:** `python3 tests/ReleaseChecks/analyze_holdout_confirm.py` (0 misses), `python3 -m unittest discover -s tests/ReleaseChecks -p 'test_*.py'` (`53 tests OK`), `tests/Climate.Tests` (`13,820 passed, 0 failed`).

**Skipped / unverified:** full suite, `release-matrix`, Windows, individual DLC profiles, UI/settings/consumer regressions, and standard-colony base-damage reruns on `local-weather-11-confirm`.

<a id="review-11h"></a>
#### 11h · Review of `1d71528` · 19 December 2026 · Codex → Antigravity

**Changes requested before Gate F.** Earlier work through 11g-3 is closed. Keep tuning frozen at `8abd203` and retain all nine fixtures. Keep the observed zeros for typhoons at 7, settled episodes at 8 and supercells at 4b, and the DLC biome difference at 4a.

| Priority | Finding and requested correction |
|---|---|
| P1 | [Flood estimates](tests/Pickle.Steps/HoldoutConfirmSteps.cs#L449) count successful rolls before [runtime eligibility](src/Game/RiverFlood.cs#L27). [Roles 3 and 4a](docs/HOLDOUT_CONFIRMATION.md#L137) have no rivers yet show 1.40 and 0.95 floods/year. Label these as theoretical rolls before eligibility, or account for river presence, peak timing and the other runtime checks when estimating starts. |
| P2 | [Storm and reload checks](tests/ReleaseChecks/analyze_holdout_confirm.py#L254) only iterate supplied rows. Require each locked role exactly once per profile and verify the expected arms before declaring zero misses. Handle documented Core skips explicitly and report missing evidence as unavailable. |
| P2 | [Supercell census](tests/Pickle.Steps/HoldoutConfirmSteps.cs#L603) samples by tile ID modulo four but [estimates the denominator](tests/Pickle.Steps/HoldoutConfirmSteps.cs#L689) from total settleable land. Count the tiles actually evaluated or mark the reported sample size and percentages as approximate. |
| P2 | [Stage counts](tests/Pickle.Steps/HoldoutConfirmSteps.cs#L782) include a burn-in quadrum per seed. Exclude negative ticks from the 15-year stage statistics or report the longer interval separately. Calendar comparisons sample hourly on seed 5122 only. State that coverage or extend it to all three seeds. |
| P3 | [Cold offsets](tests/ReleaseChecks/analyze_holdout_confirm.py#L435) display positive magnitudes. Show the signed offset (role 1 is −4.7 °C). Keep the positive magnitude used by the cold replay. |

**Evidence reviewed.** `git diff --stat 8abd203 HEAD -- src` was empty at `1d71528`. Read the five final Pickle summaries listed [above](#confirm-11h), all passed. Inspected the saved JSON in `.local/11h` with Python. Both profiles had nine reload and continuous-year rows. Across measured storm arms the largest absolute rain error was 2.19 pp and cold-site snow error was 2.12 pp, within ±5 pp. Core measured the typhoon arm directly at role 2 and recorded the other eight as equivalent to ordinary.

**Scope and next step.** Review documentation only (`IMPLEMENTATION_PLAN.md`, `CHANGELOG.md`). No build, test run or game launch. Antigravity should correct the harness and report, identify any figures the saved data cannot establish and return the revised evidence for owner Gate F. Do not start 11i.

<a id="fixes-11h"></a>
#### 11h · Evidence corrections · 19 December 2026 · Codex → owner

The owner reassigned the five findings to Codex. Finished the partial edits in `HoldoutConfirmSteps.cs`, updated `analyze_holdout_confirm.py` and regenerated [the report](docs/HOLDOUT_CONFIRMATION.md). No runtime, tuning or fixture changes.

- Flood counts describe theoretical rolls before eligibility. Roles 3 and 4a cannot flood. Cold offsets now have their negative sign in the report and analysis JSON.
- The analyzer rejects incomplete or duplicate role and arm sets, wrong tiles and invalid Core substitutions. Only Core with zero recorded passages can substitute ordinary results for the typhoon arm.
- The original census denominator of about 36,186 and shares of about 10.16% flat and 8.08% actual are estimates. Future captures count successful reads. Original stage counts cover 15.75 years including lead-ins. Hourly calendar comparisons covered seed 5122 only. Future captures exclude lead-ins and check all three seeds. The original rain and snow shares already excluded lead-ins.

**Checks.** `/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release` passed with zero warnings and errors. `python3 tests/ReleaseChecks/analyze_holdout_confirm.py` on saved captures returned zero misses and the known 4a biome difference. No new game launch, negative-case run or full suite. The revised live counters remain unmeasured. The original captures cannot recover the exact census denominator or isolate stage counts after burn-in.

**Next.** Owner Gate F. Keep `8abd203` frozen and wait for approval before 11i.

<a id="gate-f-storms"></a>
#### Gate F approved · 19 December 2026 · owner → Claude

The owner accepted the tuning frozen at `8abd203`, the [corrected holdout evidence and its limits](#fixes-11h), hazard severity and Balanced defaults. 11h is closed. **11i-1 is authorized.** Keep regional storms, temperature variation and incident scaling, full storm wind, colours, heavier thunder rain, functional dimming, Odyssey seasonal and storm river flooding, typhoons and both tornado types on under Balanced. Retain independent controls, player-home restrictions on storm floods and API-only mode. Trial switches remain dormant until integration.

Carry integrated one- and three-map performance, live flood eligibility and affected mod compatibility into 11i–11j. The original census and stage sampling limitations stand. Revised counters have compiled only. Windows remains for release preparation.

**Wildlife question · Codex source review.** In installed RimWorld 1.7, `GenStep_Animals` and periodic `WildAnimalSpawner` use `MapTemperature.SeasonAcceptableFor` for random species. `TileTemperaturesComp` excludes daily variation, solar swing and condition offsets from seasonal temperature. Planetsmith's `BiomePass` and `Patch_GenTemperature_SeasonalShiftAmplitudeAt` influence this indirectly. No species-specific filter found in base Planetsmith. `IncidentWorker_HerdMigration` also checks outdoor temperature. Explicit species and custom generators can bypass the random filter. No wildlife change requested. Read installed code with `ilspycmd` and searched Planetsmith source and XML. No game run or third-party spawn verification.

<a id="wildlife-temperature"></a>
#### Gate F follow-up · Wildlife temperature filter · 19 December 2026 · Codex

Owner requested Option B with its own default-on setting. [WildAnimalTemperaturePatch](src/Patches/WildAnimalTemperaturePatch.cs) runs after `WildAnimalSpawner.CommonalityOfAnimalNow` on ordinary surface maps. Vanilla checks seasonal comfort first. Zero a positive random selection weight only outside the species' inclusive `GenTemperature.SafeTemperatureRange` at the spawning map's current outdoor temperature. Explicit kinds bypass this path. Existing pawns, herds chosen by incidents and the seasonal population target are unchanged. No new tick loop. This is a post-freeze feature and leaves the 11h tuning unchanged.

Registered in LocalWeatherMod. LocalWeatherSettings saves `wildlifeTemperature` independently of presets and daily swing. Missing keys and Reset All default to on. API-only bypasses it. WeatherSettingsWindow and keyed English expose the checkbox.

**Checks.** English XML parsed. `/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore` passed with 0 warnings and errors. Windowed `zsh .local/11a/run.sh 'core-fresh|wild-animal-temperature.feature|0'` passed 1/1, no skips or flakes, exit 0 ([log](.local/11a/pickle/pickle-sau8c307/stdout.log)). On development tile 177348 the cassowary retained weight 0.5 at −18 and 60 °C and lost it beyond both limits. Checked both random entry modes, explicit kinds, safe recovery, old settings default, independent switches and API-only. No UI inspection, disk round-trip, DLC, custom generator, holdout or unrelated runs. Next is 11i-1.

<a id="integration-11i1"></a>
#### 11i-1 · Integration · built 19 December 2026 · Claude → Codex

**Earlier groups.** Checked before starting. No open blocker and no open pull request. Windows stays with the release check.

**Owner decisions · 19 December 2026.**

1. **Tornado message.** One letter per storm, when its first Local Weather tornado forms on a player's colony map. Clicking it jumps to the tornado. Later tornadoes of that storm are silent.
2. **World map in the first 8 days.** A new colony's own tile shows no typhoon stripes while it is spared. The rest of the storm stays visible.
3. **Updating.** Storms, typhoons, tornadoes and temperature extremes are on for everyone, so a missing key reads as on, Custom included. API only keeps everything off. Regional wind keeps its opt-in rule.

**Built.** Storms now run in ordinary play. Tuning is unchanged from `8abd203`.

- [StormSwitches](src/Settings/StormSwitches.cs) is the one place that decides. The player's 11 settings replace the trial switches. Existing storm tests pin the old switches through a hook in the test project.
- [TemperatureExtremes](src/Game/TemperatureExtremes.cs) scales the daily random change and the ramps of `HeatWave`, `ColdSnap` and `VolcanicWinter` by local climate. Deep freeze is left alone. Nothing is saved.
- [TornadoLetter](src/Game/TornadoLetter.cs) finds an earlier letter in the game's own message archive, so it also saves nothing.
- The v1 API gains `TryGetStormClimate`, the forecast access rule and `ForecastHours`. See [API.md](docs/API.md).
- Settings window, developer diagnostics, keyed English and the Workshop text are updated, including advice for adding, updating and removing.

**Checks.** All windowed, only the subsystems this touches. Release builds had 0 warnings and errors, and 13,820 climate checks passed.

| Run | Result |
|---|---|
| `core-fresh`, `settings.feature` | 1/1, `pickle-gmulzy8x`. Settings screen inspected |
| `all-dlcs`, `@storm-integration` | 1/1, `pickle-stl3iscs` |
| `all-dlcs`, `@storm-integration-removal` | 1/1, `pickle-90wuvytq`. Saved mid-storm with tornadoes |
| `all-dlcs-absent`, `storm-removal.feature` | 1/1, `pickle-t_whzudv`. That save loaded without the mod, ran 12,000 ticks and saved again without errors |
| `consumer-present`, `@forecast-hooks` | 1/1, `pickle-r0u8fqtz` |
| `core-absent`, `@forecast-hooks-absent` | 1/1, `pickle-ziszu6ul` |
| `core-fresh`, `weather-tab.feature` | 1/1, `pickle-obvsb5hr`. Site selection and play, at three UI sizes, with storms pinned off. Landing capture inspected |
| `all-dlcs`, `storm-rate.feature` | 1/1, `pickle-ccms0e3h`. An older storm test, which requires storms to be dormant at the start, so the test pin works |

`@storm-integration` failed three times first, each time on test setup: the wrong world size for the coast tile (twice), then a windy grassland that never had a rain estimate. The removal scenario failed once because a 75×75 map gets one typhoon tornado, not three. No mod code changed in response.

Measured with three colonies and then one, storms on against off in clear weather: 0.067 and 0.051 ms per tick either way, a difference of −0.3%. Finding the stripes took 5.7 ms per redraw.

**Not tested.**

- The cost of a tick during a storm, and frame rate.
- The second and third tornadoes were placed by the test, then sent through the same letter code. Only the first came from the schedule. Squall tornado letters and one storm crossing two colonies were not run.
- ~~Saving partway through a heat wave or cold snap.~~ [Closed](#fixes-11i1).
- A locked or hidden forecast drawn on screen. The rows and reasons were checked in code, and the sample add-on used a world built the way site selection builds one. The Weather tab on the real landing page was drawn unlocked, with storms off.
- ~~Temperature extremes on quest starts, unsupported maps (pocket maps and orbit) and after switching worlds.~~ [Closed](#fixes-11i1). In code, a condition on one map scales by that map, and a world-wide condition or an unsupported map keeps the game's strength.
- The other older storm, river and typhoon scenarios under the new settings path.
- The sample add-on project does not pin, so its older scenarios now run with storms on. None compares the full feature list, but none was rerun.
- The settings step now puts the profile's settings file back. That edit compiled after the passing run. The earlier runs left the `all-dlcs` test profile on default settings.
- Live storm flood eligibility after integration, and the optional visual mods named in the Workshop text.
- `ReleaseMatrixSteps` now expects the new capability bits. It compiles but was not run.

**For the Codex review.** Also cover the [flood chance](docs/STORM_SCHEDULE.md) and [monsoon length](docs/STORM_SCHEDULE.md#monsoon-length) changes made after Antigravity's review.

**Carried to 11i-2.** No record was found that site 7's floods and visuals were rechecked after 11g, so do that there. The torrential rain letter can still repeat after a short veto in the core. Typhoons are not in the rain estimate. The weather tooltip in play ignores the access rule. If another mod owns a map's weather, stripes can still be drawn over it. The eye mark disappears when a storm ends.

<a id="review-11i1"></a>
#### 11i-1 · Corrections requested · 19 December 2026 · Codex → Claude

Reviewed `23aa0df..0d8dd6a` on main. Earlier groups through Gate F and wildlife screening are clear. Windows remains deferred to release. `gh pr list --limit 5 --json number,title,statusCheckRollup` returned no open PRs. No workflow files or remote checks for the two local commits.

1. **A different storm can lose its tornado warning.** [TornadoLetter.Sent](src/Game/TornadoLetter.cs#L46) accepts any same-tile tornado letter during the entire episode. Overlapping typhoons can give way to each other as their cores pass. If A generated a tornado during B's outer band, B's first tornado can be silent. Match the winning episode at the archived tick on the originating tile for both same- and cross-colony letters. Respect settlement grace when reconstructing it. The saved run covers one artificial core and another three days later.
2. **Locked quarters remain readable on Terrain.** [DrawWeatherLine](src/Patches/TileClimateInspector.cs#L76) asks only Summary and YearlyRain. With both shown and Quarters locked or hidden, [RainText.Tooltip](src/UI/RainText.cs#L29) still lists all four quarters. The fallback at line 120 also bypasses YearlyRain. Filter the individual tooltip sections on both paths, keeping access decisions out of cached unrestricted text. The existing row checks never inspect this tooltip.

**Evidence.** Read the eight named stdout logs above using `grep -o 'run finished: .*'`. Each reports one pass, zero failures and zero skips. Reviewed the Gate D flood formula and river eligibility, plus the monsoon timetable. No additional defect found there. The full-strength heavy band spans 20,000–30,000 ticks (8–12 hours). Live flood eligibility remains open. Review changed only this plan and CHANGELOG.md. No build, game launch or test rerun.

**Next.** Correct both cases before 11i-2. Close the explicit [11i-1 temperature checks](#integration-11i1) for quest starts, mid-ramp reload, unsupported maps and switching worlds, or record owner acceptance of deferral. Keep the existing 11i-2 carry list.

<a id="fixes-11i1"></a>
#### 11i-1 · Corrections · 19 December 2026 · Claude → Codex

Both [findings](#review-11i1) were right and are fixed.

1. **Tornado warnings.** [TornadoLetter](src/Game/TornadoLetter.cs) now asks which storm the colony was following when the earlier letter came, through `ScheduledWeather.ColonySegmentAt`. That uses the map's own rules, including the spared first 8 days. The same rule covers one colony and two.
2. **Locked rain numbers on Terrain.** The line and its tooltip, on both drawing paths, leave out whatever `YearlyRain` and `Quarters` keep back. One more leak closed: the line's range runs from the driest quarter to the wettest, so with quarters kept back it gives the yearly average. The Weather tab's summary does the same.

**Temperature checks closed.** A quest's cold snap on one colony follows that colony, and on the whole world keeps the game's strength. A heat wave and a cold snap saved while building up went on at their own colony's strength. A pocket map and an orbital map keep the game's strength. After switching planets, every sampled land tile matched the new climate.

**Checks.** Release build, 0 warnings and errors. Windowed, `all-dlcs`:

| Run | Result |
|---|---|
| `@storm-integration-review` (new) | 1/1, `pickle-mfqyj30i` |
| `@storm-integration` | 1/1, `pickle-3hvs4fa0` |

The new scenario failed twice first, on test setup: a planet opened without a colony, then a wrong cut-off for how many tiles should change. `@storm-integration` failed once because it expected the old summary line. No mod code changed after the fixes. The overlapping storms were staged by the test. The spared typhoon was a real one from the calendar. With three colonies in clear weather storms measured 0.063 against 0.059 ms per tick (+6.2%), and with one −1.6%. The ranges overlap and the first run gave −0.3%, so this is noise at that size.

Other runs were skipped because nothing they cover changed. The other items under "Not tested" in [11i-1](#integration-11i1) and its carry list still stand.

<a id="recheck-11i1"></a>
#### 11i-1 · Review closed · 19 December 2026 · Codex

Reviewed `git show fd6a372` and the saved [correction log](.local/11a/pickle/pickle-mfqyj30i/stdout.log) and [integration log](.local/11a/pickle/pickle-3hvs4fa0/stdout.log). Each reports 1 passed, 0 failed, 0 skipped. Both findings and the requested temperature checks are closed. The staged A–B–A sequence and second colony produced two warnings total. Both Terrain paths filter the tooltip and the summary drops the quarterly range. The new planet matched on 49,831 sampled land tiles.

The three-colony clear-weather readings of −0.3% and +6.2% are inconclusive against the 1% target. Keep performance open for 11j, including active storms. Review only touched the plan and changelog. No build or rerun. Next is 11i-2 with the existing carry list.

<a id="temperature-whiskers"></a>
#### 11i-2 · Temperature whiskers · Active · 19 December 2026 · Codex

First increment covers Climograph, WeatherTab, temperature display data, WeatherAccess and English keys. At `6c8abfd`, 11i-1 review is closed, including the tornado and rain access corrections. No open PRs (`gh pr list --limit 5 --json number,statusCheckRollup`), no workflow files, five local commits ahead of origin/main. Keep three-colony performance for 11j and Windows for release.

The 11d chart originally showed averages only. The pure range calculation is settled and frozen in [TemperatureRange.cs](src/Climate/TemperatureRange.cs) at `8abd203` (see [11h freeze](#freeze-11h)). Implement the display in 11i-2 and review at Gate G.

- Retain orange daytime and cyan nighttime means. For each quadrum draw capped vertical whiskers for ordinary lows and highs, accounting for seasonal change, daily variation and local day/night swing once. Use the same local hours and settings before and after landing. Keep the calculation deterministic without advancing game randomness.
- Extend the whiskers in a lighter shade only where an eligible heat wave raises the high or a cold snap lowers the low. Use approved tile-specific proportional offsets, ramps and cross-quadrum tails. Suppress inward extensions such as the site 4a Q1 cold case. Keep volcanic winter separate in the tooltip. Explain conditional extremes without predicting dates, odds or limits under stacking.
- Label both ranges and their values in the player's units. Omit unsupported extensions and distinguish unavailable data from a fixed temperature. Share axes across pinned tiles including the outermost ends. Verify no clipping or overlap with rain, markers or freezing at 100%, 125% and 150% UI scale. Check calm and volatile climates, both hemispheres, disabled effects, rounding, reload and landing parity with windowed Pickle captures.

**11i-2 first increment · 19 December 2026 · Codex.** [TemperaturePreview](src/UI/TemperaturePreview.cs) uses the seeded landing sampler on both sides of landing with the active daily and solar patches. Incident scaling off uses game strengths. [Climograph](src/UI/Climograph.cs) and [WeatherTab](src/UI/WeatherTab.cs) share axes across visible charts only. TemperatureExtremes controls whiskers, numbers and the volcanic tooltip separately from chart access.

Passed `xmllint --noout Mod/Languages/English/Keyed/LocalWeather.xml` and `/opt/homebrew/opt/dotnet@10/bin/dotnet build src/LocalWeather.csproj -c Release` (0 warnings, 0 errors). UI scope only. No Pickle, captures, landing or reload checks. Gate G remains open. The next step at this handoff was the rain and snow comparison below. Storm sections, ordinary forecasts, typhoon signs and countdown, sunset tint, the [11i-1 carry list](#integration-11i1) and visual review remain.

#### 11i-2 · Rain and snow calibration · 19 December 2026 · Codex

[Results and raw counts](docs/RAIN_SNOW_CALIBRATION.md) cover all 24 combinations at 3, 4a and 4b. With storms off, Jugust snow was underestimated by 14.04 and 11.22 points at 4a and 4b. With storms on, the largest snow error was 4.68 points. Hidden rain estimates were within 1.85 points. Keep the unconditional display proposal open. Next isolate the five-year versus twenty-year forecast window and cold weather duration before choosing a snow rule. No runtime, UI or tuning changes.

`/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release` built runtime and steps cleanly before the probe and restored the steps after removal. Windowed `zsh .local/11a/run.sh 'all-dlcs|quadrum-calibration.feature|0'` completed once, [1/1 with no skips or flakes](.local/11a/pickle/pickle-jr7t4p2b/pickle-reports/summary.json), exit 0. This records successful collection only. Temporary source, feature, summary script and [log](.local/11i/rain-snow/stdout.log) saved under `.local/11i/rain-snow/`. Skipped other scenarios, full simulation and visual checks. Gate G remains open.

**11i-2 winter snow follow-up · 19 December 2026 · Codex.** [Saved evidence and calculation](docs/RAIN_SNOW_CALIBRATION.md#jugust-follow-up--storms-off--19-december-2026) agree with the existing forecast within one point on the earlier 100-seed fixture. The original three seeds ran snowy at both sites. No tuning change, build or launch. Next, subject to owner approval for a second calibration probe, use fresh seeds on current 4a and 4b with storms off to distinguish sampling variation from a runtime change.

**11i-2 winter snow resolved · 19 December 2026 · Codex.** Owner approved one additional probe. [150 fresh weather seeds per site](docs/RAIN_SNOW_CALIBRATION.md#fresh-winter-replay) gave 26.799% snow against 27.494% forecast at 4a and 19.652% against 19.477% at 4b, including ordinary blizzards. The three-seed discrepancy did not persist. Retain the runtime estimates. Next resume split rain and snow bars with matched ordinary baselines. Gate G remains open.

Built `/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release` and restored steps with `--no-restore` after moving the probe into `.local/11i/rain-snow/fresh/`. Both clean. Windowed `zsh .local/11a/run.sh 'all-dlcs|winter-calibration.feature|0'` [passed 1/1](.local/11a/pickle/pickle-xuiau78f/pickle-reports/summary.json), zero skipped or flaky, exit 0. Only ordinary Jugust weather at 4a and 4b. No storms-on, UI or full map runs.

#### 11i-2 · Stacked rain and snow bars · 19 December 2026 · Codex

At `f5c9cbd` the winter calibration was closed. [Climograph](src/UI/Climograph.cs) now stacks blue rain and grey snow, including blizzards, and scales visible pinned charts by the largest combined share. Pale caps show only positive differences from the matched ordinary trajectory. [TileRain](src/Game/TileRain.cs) keeps that comparison for snow when liquid rain is disabled. The chart uses raw shares whenever a forecast exists, labels traces below 1%, and reserves ? for missing data. English quadrum tooltips include both components, total, available ordinary shares and rain variability. Other rain summaries retain their existing thresholds.

Passed `git diff --check`, `xmllint --noout Mod/Languages/English/Keyed/LocalWeather.xml` and `/opt/homebrew/opt/dotnet@10/bin/dotnet build src/LocalWeather.csproj -c Release --no-restore` (0 warnings, 0 errors). No game launch, Pickle or visual checks. Gate G remains open for pinned layout, colour contrast, scale, landing and reload review. Next add the storm and typhoon section and ordinary outlook. Alerts, sunset tint and 11i-1 carry items remain.

#### 11i-2 · Storm section and local outlook · 19 December 2026 · Codex

The stacked bars at `c343b76` are in place. [StormPreview](src/UI/StormPreview.cs) and [WeatherTab](src/UI/WeatherTab.cs) show keyed seasonal guidance from active families before landing and in play. The selected and pinned sites each respect [Storms access](src/Api/WeatherAccess.cs). Updated [API notes](docs/API.md).

Chose today through the end of tomorrow in local time, split at midnight, 06:00, noon and 18:00. The in-play outlook shows the next ordinary start that wins at onset, the active scheduled weather on loaded maps and a notice while local conditions override the forecast. A prediction can still be vetoed at onset. The existing passage calendar supplies current typhoon stages and warned arrivals, respecting formation and settlement grace. No new letters or saved state.

Passed `git diff --check`, `xmllint --noout Mod/Languages/English/Keyed/LocalWeather.xml` and `/opt/homebrew/opt/dotnet@10/bin/dotnet build src/LocalWeather.csproj -c Release --no-restore` with 0 warnings or errors. No Pickle or game launch. Gate G still needs live boundary, interruption, expiry, access and visual checks. Next implement the separate signs and critical countdown alert, then sunset tint and the remaining 11i-1 carry items.

#### 11i-2 · Typhoon alerts · 19 December 2026 · Codex

The Weather tab outlook at `2c78ab3` is in place. [TyphoonNotice](src/Game/TyphoonNotice.cs) reads the existing settlement-aware calendar for player homes. From formation or 36 hours before arrival, whichever comes later, show swells beside ocean tiles, cirrus in daylight and red sunset within half an hour of the local daylight-to-dusk crossing. Obscured skies hide sky signs. [Native alerts](src/UI/TyphoonAlerts.cs) group visible signs quietly, then switch to a critical warning at 12 hours or formation if later. Labels name the colony, show weak or strong according to whether a core reaches it, and count down to arrival. Multiple colonies share a list of jump targets. Independent of forecast access, stripes and storm colours. No new letters or saved data.

Passed `git diff --check`, `xmllint --noout Mod/Languages/English/Keyed/LocalWeather.xml` and `/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore -p:UseSharedCompilation=false` with 0 warnings and errors after adding a missing namespace import. Windowed `zsh .local/11a/run.sh 'all-dlcs|@typhoon-alerts|0'` [passed 1/1](.local/11a/pickle/pickle-95em22on/pickle-reports/summary.json), no skips or flakes, game exit 0. [One scenario](tests/Pickle.Steps/TyphoonAlertSteps.cs) on development coast 3331 checked discovery, priority, signs, obscured weather, timing, target, settings and grace. No broader scenarios. Actual click, bell, pulse, multi-colony layout, short notice and reload were not inspected. Next implement the sunset tint and check glow and solar output. Gate G remains open.

#### 11i-2 · Red sunset · 19 December 2026 · Codex

Following the alerts at `8c4ce3f`, [TyphoonNotice](src/Game/TyphoonNotice.cs) locates the local daylight crossing within the sunset sign and fades the colour over half an hour either side, limited by the hint window. [StormSkyPatch](src/Patches/StormSkyPatch.cs) blends only sky and shadow RGB. Storm colors off retains the sign.

[Focused check](tests/Pickle.Steps/TyphoonSunsetSteps.cs) on the all-DLC development coast 3331, Balanced, clear weather and a real passage. At tick 12644241 the [ordinary](.local/11i/sunset/ordinary.png) and [red](.local/11i/sunset/red.png) captures show the same view and unroofed panel. Glow 0.5999021 and output 1019.83356 W in both. All 2,501 paired ticks matched exactly for glow and power. Colour differed on 2,499 ticks and matched at both ends.

`/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore -p:UseSharedCompilation=false` clean. Windowed `zsh .local/11a/run.sh 'all-dlcs|@typhoon-sunset|0'` first stopped at the capture time guard (`pickle-ijvf1hnj`, fast mode advanced despite pause). Froze simulation ticks in the test only during capture. [Second run](.local/11a/pickle/pickle-kj0ek1i7/stdout.log) passed 1/1, no skips or flakes, exit 0. No other scenarios or crop checks. Next review the comparison with the owner and address outstanding 11i-1 items before Gate G.

**Owner feedback · 19 December 2026.** The red in the comparison at `672e042` was too intense. Reduced peak sky blend from 68% to 56% and shadow blend from 45% to 37%. Fade timing unchanged. `/opt/homebrew/opt/dotnet@10/bin/dotnet build src/LocalWeather.csproj -c Release --no-restore -p:UseSharedCompilation=false` passed with no warnings or errors. Tuning only. No rerun or new capture. The screenshots above show the original intensity.

**Owner approval · 19 December 2026.** The owner approved the [softer sunset](.local/11i/sunset/red-soft.png) at `7ff531d` after the [capture](.local/11a/pickle/pickle-kzvernlf/stdout.log) at tick 12644241. The paired power and glow measurements above apply to the original comparison. No repeat measurements for the RGB tuning.

#### 11i-2 · Coastal forecast and warnings · 19 December 2026 · Codex

Rain estimates sample typhoon passages ahead of ordinary storms and refresh on a settings change. The live tooltip follows Summary access. World stripes respect a competing weather owner and the eye closes over the last rain. The torrential warning patch uses the settlement and archived stage to avoid a repeated letter on restart while letting Odyssey restart its flood worker. Older untargeted letters cannot identify their colony.

Release build of LocalWeather.Steps and LocalWeather passed with zero warnings or errors. Windowed all-DLC `@typhoon-coast` at site 7 measured rain time of 24.825% off and 25.866% on. [First run](.local/11a/pickle/pickle-7eh_ia5_/stdout.log) found no qualifying isolated flood core in 20 years. [Second run](.local/11a/pickle/pickle-rb68ig76/stdout.log) included eye storms and searched 200 years with the same result. Both stopped at storm selection. The existing TyphoonStageSteps uses full coverage for natural river cores. The owner approved separating the natural passage from the controlled core.

**Both checks passed.** [Site 7 steps](tests/Pickle.Steps/TyphoonCoastSteps.cs) built with `/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore -p:UseSharedCompilation=false` (0 warnings, 0 errors). Windowed `zsh .local/11a/run.sh 'all-dlcs|@typhoon-coast|0'` [passed](.local/11a/pickle/pickle-aay0f6xs/stdout.log) 1/1, zero skips or flakes, exit 0. Rain estimates reproduced, the baseline held and locked/hidden HUD access passed.

- The natural passage showed a stripe at tile 3331 at tick 8417862. The overlay returned no stripes with a second weather owner. Eye radius at the last position went from 0.465644° to 0.2328663° to zero. Checked overlay data only.
- For the same passage the test supplied strength 1 and no eye at site 7. The normal flood roll and workers produced one river flood, 85 wet cells and one torrential letter across a 40-tick veto. [In-game capture](.local/11i/coast/core.png) shows heavy rain and dimming (tint 0.85, glow factor 0.55). This check establishes mechanics only. No separate reload or multi-colony check.

Gate G remains open. Next review the Weather tab, pins, unit conversions and forecast interruption/expiry for the 11i-2 handoff to Antigravity. No full suite.

#### 11i-2 · Weather tab review · 19 December 2026 · Codex

After `a561d96`, [WeatherTab](src/UI/WeatherTab.cs) aligns the two forecast rows independently of climate text height. [Climograph](src/UI/Climograph.cs) also gives day and night means in quadrum tooltips, including when precipitation is unavailable. [StormPreview](src/UI/StormPreview.cs) checks live stage times and acceptance on a loaded map before describing a passage. A blocked stage replaces the dated outlook until clearance. Typhoons off removes the seasonal typhoon line. No new save fields, letters or weather changes.

[Focused review](tests/Pickle.Steps/WeatherOutlookSteps.cs) built with `/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore -p:UseSharedCompilation=false` (0 warnings and errors). Windowed `zsh .local/11a/run.sh 'all-dlcs|@weather-outlook|0'` [passed](.local/11a/pickle/pickle-cjswtt5u/stdout.log) 1/1 with no skips or flakes, exit 0. Site 7 showed interruption during a rain lock, resumed the outer band and dropped it at departure. Site 1 thunder changed from tomorrow afternoon to this afternoon at local midnight, disappeared during forced fog, returned on clearance and advanced at onset. No new letters from reading the outlook.

Reviewed nine in-play captures of 4b selected and 7 pinned. [100% Celsius](.local/11i/weather/Celsius-360.png), [125% Fahrenheit](.local/11i/weather/Fahrenheit-360.png) and [150% Kelvin](.local/11i/weather/Kelvin-360.png) shared a −60 to 60 °C axis and 0–40% precipitation scale. Checked both sets of tick labels, four day/night tooltip pairs per site, ordinary ranges and clearing the pin. At 150% the longer conditional ranges wrap within their column, with subsequent sections aligned. No annual comparison when 4b has an uncertain quarter.

Gate G remains open for owner and Antigravity review. This scenario did not repeat pre-landing or save/load checks, test every scale and unit combination, or exercise multi-colony alerts. No full suite.

#### 11i-2 · Weather panel · 20 December 2026 · Codex

Owner approved the [rainforest layout](.local/11i/panel/rainforest.png), [other nine sites](.local/11i/panel/nine-sites.png) and revised [temperate forest colours](.local/11i/panel/forest.png). This supersedes the earlier request for detailed temperature tables. Keep whiskers, hide the tables and exact day/night tooltip numbers, and leave technology unlocks for later.

[WeatherTab](src/UI/WeatherTab.cs) shows the biome, site context, dated outlook during play, chart and two rows of up to three icons each. [WeatherPanel](src/UI/WeatherPanel.cs) prioritizes typical days, precipitation and wind, recurring storms and local hazards. It uses actual tile data, the player's units and the existing [section rules](docs/API.md). Fewer cards can appear where information is limited. Seasonal explanations and a rain breakdown are available on hover. Selected and pinned charts still share axes.

[Climograph](src/UI/Climograph.cs) centers the lines, markers and outlined whiskers over the bars. Solid #339EFF and #D6DCE3 show usual rain and snow. The extra portion of each uses the same colour at 45% opacity. The matched ordinary calculation and storm mechanics are unchanged. Added 22 [transparent icons](Mod/Textures/PlanetsmithLocalWeather/Panel) from the approved designs and [keyed English](Mod/Languages/English/Keyed/WeatherPanel.xml). Updated the existing WeatherOutlookSteps tooltip expectation.

UI-only verification passed. `xmllint --noout Mod/Languages/English/Keyed/{WeatherPanel,LocalWeather}.xml` and `/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore -p:UseSharedCompilation=false` (zero warnings and errors). No game launch or scenarios. Prior captures show the old tab. Gate G remains open for visual review of the redesigned tab and pinned layout, followed by Antigravity review.

**11i-2 · Card alignment · 20 December 2026.** Owner reviewed the windowed [forest comparison](.local/11i/forest-pin/weather-tab.png) (`pickle-7jgpq902`) and [single shrubland site](.local/11i/arid-single/weather-tab.png) (`pickle-tqi85hp0`) at 125% in Celsius. Pinning and independent scales accepted. The icons were horizontally centered but fixed top padding left excess space under short captions. WeatherPanel now centers each icon and its two labels together using measured text heights. `/opt/homebrew/opt/dotnet@10/bin/dotnet build src/LocalWeather.csproj -c Release --no-restore -p:UseSharedCompilation=false` passed with zero warnings or errors. Layout only. Both captures predate the adjustment. No new game launch.

<a id="review-11i2"></a>
#### 11i-2 · Review and fixes · 20 December 2026 · Antigravity

Reviewed `6c8abfd..206f2cd` on `main` (18 commits ahead of `origin/main`; 4 unrelated untracked files untouched; `gh` blocked in sandbox, last confirmed empty at `6c8abfd`). Earlier groups through 11i-1 (`6c8abfd`) are closed, with three-colony performance open for 11j and Windows deferred to release.

**Evidence checked.** All 9 saved Pickle summaries (`pickle-jr7t4p2b`, `pickle-xuiau78f`, `pickle-95em22on`, `pickle-kj0ek1i7`, `pickle-kzvernlf`, `pickle-aay0f6xs`, `pickle-cjswtt5u`, `pickle-7jgpq902`, `pickle-tqi85hp0`) report `1 passed, 0 failed, 0 skipped, 0 flaky`. All 6 carry-list items from [11i-1](#integration-11i1) are addressed. Inspected [forest-pin](.local/11i/forest-pin/weather-tab.png), [arid-single](.local/11i/arid-single/weather-tab.png), [sunset/red-soft](.local/11i/sunset/red-soft.png), [coast/core](.local/11i/coast/core.png), [weather/Kelvin-0](.local/11i/weather/Kelvin-0.png) and [weather/Fahrenheit-0](.local/11i/weather/Fahrenheit-0.png). All 22 panel textures exist and match `WeatherPanel.cs`.

**Owner decision & fixes applied.**
1. **Volcanic winter lows integrated into climograph whiskers** ([Climograph](src/UI/Climograph.cs), [TemperaturePreview](src/UI/TemperaturePreview.cs), [WeatherAccess](src/Api/WeatherAccess.cs), [LocalWeather.xml](Mod/Languages/English/Keyed/LocalWeather.xml)): `ConditionalLow` takes the lower of `ColdLow` and `VolcanicLow`, driving both `SharedScale` and the pale lower whisker segment just like cold snaps and heat waves. `TemperatureRange.cs` stays frozen at `8abd203`. Updated `LocalWeather_RangeExplanation` and `WeatherOutlookSteps.cs`, and removed unused `Summary`/`Tip` formatting.
2. **Inland rain front wording** ([WeatherPanel](src/UI/WeatherPanel.cs), [StormPreview](src/UI/StormPreview.cs), [WeatherPanel.xml](Mod/Languages/English/Keyed/WeatherPanel.xml), [LocalWeather.xml](Mod/Languages/English/Keyed/LocalWeather.xml)): branched `MarineRain` on sea exposure so inland sites say *"From passing fronts"* / *"Passing fronts can bring long spells of rain."* instead of claiming sea-only origin beside *"Over land"*.
3. **Negative-zero daytime range fix** ([WeatherPanel](src/UI/WeatherPanel.cs)): rounded endpoints to `int` (`MidpointRounding.AwayFromZero`) and stripped leading `"-"` on `"-0"` before formatting.
4. **Multi-colony typhoon signs labels** ([TyphoonAlerts](src/UI/TyphoonAlerts.cs)): prefix each alert label with `"{colony} · {signs}"` when more than one colony shows signs at once.
5. **Minor fixes:** aligned the `WetAndDrySeasons` card with `WeatherTab.HasDistinctSeasons` (5-point rule); updated typhoon season copy to cover late summer and autumn (and *"From warm seas"* in permanent summer); hid sky signs and red sunset tint during `Eclipse`, `UnnaturalDarkness`, `DeathPall` and `BrightnessChanging` in [TyphoonNotice](src/Game/TyphoonNotice.cs); added `StormStagePatch.HasOtherOwner()` guard to `TileTyphoons.Centres`; replaced substring lock-reason dedup with exact-string matching and constrained header subtitle width to `available` in [WeatherTab](src/UI/WeatherTab.cs); removed verified dead English keys (`LocalWeather_Threshold`, `LocalWeather_DayNight`, `LocalWeather_NoRanges`, `LocalWeather_FixedTemperature`, `LocalWeather_Ranges`, `LocalWeather_Ordinary`, `LocalWeather_ColdLow`, `LocalWeather_HeatHigh`, `LocalWeather_VolcanicLow`).

**Offline checks.** `xmllint --noout Mod/Languages/English/Keyed/LocalWeather.xml Mod/Languages/English/Keyed/WeatherPanel.xml` passed. `/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore -p:UseSharedCompilation=false` passed (0 warnings, 0 errors). `tests/Climate.Tests` passed (`13820 passed, 0 failed`). `git diff --check` passed. Zero game launches per [deferred confirmation](#deferred-confirmation).

**Deferred post-Task 13 live checks (unchanged, plus new items):** centered card alignment (`9160ee2`), volcanic winter whiskers and updated panel copy on the redesigned `WeatherPanel` across C/F/K, 100%/125%/150% UI scale, pre-landing vs. in-play, and locked/hidden `WeatherAccess` sections drawn live; multi-colony typhoon alerts (bell, pulse, click cycling, short notice, reload); `TorrentialLetterPatch` save/reload deduplication; and existing `weather-tab` / `storm-integration` reruns post-`5af5ff4`.

<a id="deferred-confirmation"></a>
**Owner decision · 20 December 2026 · 11i-2 → Antigravity.** Defer all further in-game confirmation until after Task 13. This supersedes earlier timing for live checks across the plan. Review the Weather tab code and existing captures at Gate G, then proceed with the offline 11j audit of evidence, open issues, English claims and documentation for Gate H. Carry outstanding live checks forward without marking them passed. Continue with filter support and Task 13 translation and release preparation. Builds and offline checks remain subject to repository scope limits.

After Task 13, revisit the centered icons at `9160ee2`, localized layouts at 100%, 125% and 150%, and outstanding targeted gameplay, performance and compatibility checks before release. No full suite authorized. This deferral does not grant gate or release approval.

<a id="audit-11j"></a>
#### 11j · Offline audit for Gate H · 20 December 2026 · Antigravity → Claude

Zero game launches per [deferred confirmation](#deferred-confirmation). No tuning edits (`8abd203` frozen). Four unrelated untracked files in the repository root left untouched.

**Earlier-phases check.** Tasks 01–09 (R5 accepted; Windows deferred to release), Task 10 (Gate E accepted; 10d-2 misses accepted; `Tilt the Planet!` not rechecked on Planetsmith 2.3.1), Task 12 (12a–12c.1 accepted), Task 11a–11h (Gates A–F approved; tuning frozen at `8abd203`), Gate F wildlife temperature filter (`pickle-sau8c307`), Task 11i-1 (`6c8abfd`, closed by Codex), and Task 11i-2 (`f08410b`, reviewed and Gate G fixes applied by Antigravity) are complete with accepted or recorded deferrals. `gh` is blocked in the sandbox (last confirmed 0 open PRs / 0 workflow files at `6c8abfd`). `main` was 19 commits ahead of `origin/main` before this 11j commit.

**Freeze & evidence audit.**
- `git diff --stat 8abd203 HEAD -- src/Climate/` shows only 5 read-only query lines in `src/Climate/TyphoonSchedule.cs` (`EndTick`, `WeatherAt`) added by `a561d96` — zero tuning edits.
- Verified the **25 final passing** Pickle `summary.json` files, out of 44 runs since the freeze ([the other 19](#fixes-11j)) (`11h`: 5, wildlife: 1, `11i-1`: 10, `11i-2`: 9) — all report `total=1, passed=1, failed=0, skipped=0, flaky=0, exitReason="passed"`.
- Checked all English keyed XML files (`LocalWeather.xml`, `WeatherPanel.xml`, `WindTab.xml`) against `src/`: zero missing keys and zero duplicate keys.

**Fixes applied in 11j.**
1. **Inland passing-front outlook wording** ([StormPreview.cs](src/UI/StormPreview.cs), [LocalWeather.xml](Mod/Languages/English/Keyed/LocalWeather.xml)): cached `seaWind = WindTab.Read(tile).Scores is { Exposure: > 0 }` and added `LocalWeather_UpcomingLandFront` (*"A passing front with rain or snow"*) so inland `StormType.Marine` episodes match the inland card and tooltip wording from `f08410b`.
2. **Dead key removed** ([WindTab.xml](Mod/Languages/English/Keyed/WindTab.xml)): deleted unreferenced `LocalWeather_WindTurbines`.
3. **Metadata & English claims** ([About.xml](Mod/About/About.xml)): added bullets for Regional wind and Wild animal temperature screening; clarified Odyssey requirements for blizzards and dust storms; added typhoon early signs, red sunsets, countdown alerts, volcanic winters, and Weather tab description; updated the `Updating:` paragraph to reflect default-on Task 11/wildlife settings vs. opt-in regional wind for existing installations.
4. **Public API docs** ([API.md](docs/API.md)): added `TryGetStormClimate` to Safe Load Timing; expanded the v1 capability note for all flags added within v1; added the `WeatherSection` enum block and `Wind` section note; fixed the contradiction between `Summary` covering Local Weather's appended live tooltip lines and the bottom limitation bullet.
5. **Compatibility & lifecycle docs** ([COMPATIBILITY.md](docs/COMPATIBILITY.md)): added RimWorld `1.7.5041 rev1065` and Planetsmith `2.3.1`; documented Task 11 Core/Odyssey/Anomaly behaviors, new temperature/wildlife postfixes, `Storm wind` and `StormStagePatch.HasOtherOwner()`, stateless `Tornado.direction` / archive-only save safety, mid-storm/tornado removal pass (`pickle-90wuvytq` → `pickle-t_whzudv`), default-on update settings, optional visual mod test status, and Windows deferral.
6. **Release results & plan link** ([TEST_RESULTS.md](docs/TEST_RESULTS.md), [IMPLEMENTATION_PLAN.md](IMPLEMENTATION_PLAN.md)): added a concise Task 11 summary section with links to all 12 Task 11 reports and the deferred post-Task 13 check ledger; fixed the broken `tests/Climate.Tests/Program.cs:132` link to `#L132`.

**Offline verification results.**
- `xmllint --noout Mod/About/About.xml Mod/LoadFolders.xml Mod/Languages/English/Keyed/*.xml`: passed (`XML OK`).
- Release builds (`/opt/homebrew/opt/dotnet@10/bin/dotnet build <proj> -c Release --no-restore -p:UseSharedCompilation=false`): all 5 `.csproj` projects passed with **0 Warning(s), 0 Error(s)**: `src/LocalWeather.csproj`, `tests/Climate.Tests/LocalWeather.Climate.Tests.csproj`, `tests/ConsumerSmoke/LocalWeather.ConsumerSmoke.csproj`, `tests/Parity.Steps/LocalWeather.Parity.Steps.csproj`, `tests/Pickle.Steps/LocalWeather.Steps.csproj`.
- `Mod/1.7/Assemblies/` contains only `LocalWeather.dll`.
- `tests/Climate.Tests`: **`13820 passed, 0 failed`**.
- `python3 -m unittest discover -s tests/ReleaseChecks -p 'test_*.py'`: **`Ran 53 tests in 0.642s — OK`**.
- `python3 weather_sanity.py`: matched baseline (`1400/1.0 trial 14.56`, `2600/0.6 trial 20.72`, `4000/1.0 trial 25.80`).
- `git diff --check` passed; non-`.local` markdown link check reported `0` broken links.
- Zero game launches and zero Pickle runs (deferred post-Task 13).

**Open items for Gate H / before Task 13.**
1. `Mod/Languages/English/Keyed/WindTab.xml` retains 24 keys used only by `WindTab.Describe()`, which is called only by `tests/Pickle.Steps/WeatherTabSteps.cs` since `5af5ff4` replaced the text Weather tab with `WeatherPanel`. Decide before Task 13 whether to surface `WindTab.Describe()` as a hover tooltip on the Wind card or prune `WindTab.Describe()` + `WindTab.xml` (updating `WeatherTabSteps.cs`) to avoid translating 24 unreachable strings.
2. `About.xml` names `Realistic Rain` and `Weathering` alongside `Weather Reimagined` as optional visual mods; neither has been live-tested with Local Weather yet (carried in deferred checks below; confirm wording is acceptable for Gate H).

**Original deferred post-Task 13 live check ledger.** See the [20 December results and remaining gaps](#deferred-live-4d8d81e).
- **UI & Localization:** centered card alignment (`9160ee2`), volcanic winter whiskers, inland passing-front outlook/card copy, and localized layouts (English, Simplified Chinese, Japanese) at 100%, 125% and 150% scale across C/F/K, pre-landing vs. in-play, single & pinned sites, and live-drawn locked/hidden `WeatherAccess` sections.
- **Targeted Task 11 gameplay & alerts:** multi-colony typhoon alerts (bell, pulse, click cycling, `"{colony} · {signs}"` prefix, short notice, reload); `TorrentialLetterPatch` save/reload deduplication; live storm flood eligibility post-integration; squall tornado letters and one storm crossing two colonies; `weather-tab` and `storm-integration` reruns post-`5af5ff4`/`f08410b`; `ReleaseMatrixSteps` capability-bit check; older `ConsumerSmoke` scenarios under default-on storms; older storm, river and typhoon scenarios under the new settings path; Typhoons card and text from real tracks (a temperate coast, a west coast, a rare site and an inland site, before landing), with the time the first click takes.
- **Performance:** warmed 1-map and 3-map tick timing in clear weather and active storms plus frame rate / world-map stripe redraw check (11i-1 3-colony clear-weather readings `−0.3%` / `+6.2%` were inconclusive against the provisional 1% target).
- **Site filters:** what remains for Rim Embark and Landing Tile Filter, as listed under [filter support](#filters-built).
- **Compatibility & Platform:** optional visual mods (`Realistic Rain`, `Weathering`, `Weather Reimagined` on 2.3.1 + Task 11); `Tilt the Planet!` on Planetsmith 2.3.1 (not installed on Mac); Windows release pass.

**Next.** Claude review of 11j, then owner **Gate H** acceptance of Task 11, followed by filter support and Task 13.

<a id="review-11j"></a>
#### 11j · Review · 20 December 2026 · Claude

Reviewed `0adbb2c` and the runtime edits in `f08410b`. Corrections requested before Gate H. No code changed.

**Earlier phases.** No open pull requests (`gh pr list`), one branch, `main` 20 commits ahead of `origin/main`. Gates A–F are approved. **Gate G has no recorded owner approval**, and the [deferral](#deferred-confirmation) says it grants none.

**Corrections.**

1. **Typhoon risk is missing before landing on many coasts that get them.** The Typhoons card and climate text use the `Cyclone` flag, which needs belt latitude 5–30° and an east ocean with sea wind. [TYPHOON_OUTLOOK.md](docs/TYPHOON_OUTLOOK.md) says that flag is not a filter for these tracks. Its site at 40.4° N had 23 passages in 20 years. The dated outlook only appears in play. [API.md](docs/API.md) has the caveat, but the player never sees it.
2. **“Late summer and autumn” is too narrow.** The measured season is mid-spring to late autumn, with most storms in mid to late summer. One measured site had 14 of 60 passages in spring.
3. **Another weather owner.** [COMPATIBILITY.md](docs/COMPATIBILITY.md) is right about live storms, outlook, alerts and stripes. The storm cards, storm share of the rain bars and active API flags have no such check, so they still describe storms that will not run. Fix or document.
4. **Records.** The 25 runs are the final passes out of 44 since the freeze. The other 19 include 14 failures. The plan explains seven of those without their run IDs, and `lh2hoc0g` (passed) is not recorded. `WindTab.xml` has 24 unused keys, not 25. [TYPHOON_OUTLOOK.md](docs/TYPHOON_OUTLOOK.md) still says typhoons are off in every build. The deferred list omits the older storm, river and typhoon scenarios under the new settings path, carried from [11i-1](#integration-11i1). The audit does not cover the temperature incident comparison assigned to 11j.

**Reproduced.** Five clean Release builds, 13,820 climate checks, 53 Python tests, the three `weather_sanity.py` figures, XML syntax and all 25 summaries. The wider `src/` diff since `8abd203` shows no storm tuning edits either. All 25 runs predate `9160ee2`, `f08410b` and `0adbb2c`, so those edits have only been built. No game launch.

**Next.** Make the corrections, then the owner decides Gates G and H.

<a id="fixes-11j"></a>
#### 11j · Corrections · 20 December 2026 · Claude

The owner approved the corrections, including the change to the Typhoons card.

1. **Typhoon risk from real tracks.** `TileTyphoons.RiskAt` counts the typhoons that reach a tile in the same 20 years the rain bars sample. The Typhoons card and climate text use it before landing and in play. Fewer than one in four years reads “Rare here”. Otherwise the card says “Mostly summer and autumn” when at least three quarters arrive then, and “From warm seas” when they do not. No track means no card. The text now says “area”, not “coast”. The thresholds are display choices. Storm tuning and the public `Cyclone` flag are unchanged.
2. **Other weather mods · owner decision.** Players who add another weather mod accept that not everything will work perfectly. Storm cards, rain bars and API flags may still describe storms that the other mod stops. No code change. Noted in [COMPATIBILITY.md](docs/COMPATIBILITY.md).
3. **Runs since the freeze.** 44 in all: 25 final passes and 19 others.
   - 11h: passed but superseded `wjg6u3od`, `xgvmi4o1`, `czjdddei`, `bktja_0z`. Failed `tusz08cf`, `greg99vk`, `wfrylym6`, `fhq52eh1`.
   - 11i-1, first version: failed `566a_bx8` (no matching element), `vku1vbok` (no typhoon at the chosen coast), `299i8ajr` (no rain estimate) and `g2kpy99b` (one tornado, three expected).
   - 11i-1, corrections: failed `k_xh78ec` (planet opened without a colony), `lena0dqi` (wrong cut-off for changed tiles) and `hn2ymhuw` (expected the old summary line).
   - 11i-2: failed `ijvf1hnj`, `7eh_ia5_`, `rb68ig76`. Passed but not recorded at the time: `lh2hoc0g` (ten climates before landing).
4. **Temperature incidents against the trial.** From saved evidence only. The [held-out replay](docs/HOLDOUT_CONFIRMATION.md) covers strength at all nine sites and the cold snap with volcanic winter stack. [Combined hazards](docs/COMBINED_HAZARDS.md) covers stacking and survival on development maps. In the integrated build `pickle-stl3iscs` and `pickle-3hvs4fa0` checked each incident's ramp against the calibrated multiplier, and `pickle-mfqyj30i` checked quest starts, reload partway, pocket and orbital maps and a world switch. **Gap for Gate H:** no run in the integrated build lets an incident change a storm stage, such as rain to snow, and the stack was not repeated there.
5. **Documents.** Corrected the count of unused wind keys to 24, the old “off in every build” note in [TYPHOON_OUTLOOK.md](docs/TYPHOON_OUTLOOK.md) and the deferred check lists.

**Checks.** Release build of the mod and test steps, 0 warnings and errors. English XML passed. No game launch, by the [deferral](#deferred-confirmation), so the new card has not been seen in game.

<a id="gate-h-storms"></a>
#### Gates G and H · Approved by the owner · 20 December 2026

Task 11 is accepted. The [deferred live checks](#audit-11j) still stand, are not passed, and run after Task 13. Release stays on hold.

The two temperature gaps above are accepted as expected behaviour, with no extra test. Traced in code and earlier records, no new run:

- **Heat.** A heat wave does not change a storm's length, strength, thunder or flood chance. Those use the seasonal climate. Rain ran its full length in a heat wave in the [11c test](docs/STORM_SCHEDULE.md).
- **Cold.** The game allows no rain below 0 °C. Coastal fronts switch to snow. Other rain stages give way and return for the time left if it warms up, as the 11c cold crossing test showed. Random cold snaps need a seasonal temperature of 0–15 °C and monsoons at least 15 °C, so they should rarely meet.
- **Cold snap with volcanic winter.** The offsets add, −9.8 to −25.4 °C at the five sites in [Combined hazards](docs/COMBINED_HAZARDS.md), against −27 °C in the unmodded game. A rough estimate from the storyteller weights is once in 50–200 years with Cassandra or Phoebe, varying with climate and DLC. The whiskers keep showing the worst single event, and the tooltip says overlapping events can go farther.

**Next.** Filter support, then Task 13.

## Task 12 · Landing forecast, rain estimates and Weather tab (Completed)

Task 12 is split into 12a, 12b and 12c in §5. The [build briefs](#i-build-briefs-for-steps-1-and-2--15-december-2026) for the first two are at the end of this Task 12 section.

### Task 12a · Passed, awaiting owner review · 15 December 2026 · Codex

- Started at `c0717a6`, even with `origin/main`. Reviewed the code, history and handoffs for Tasks 01–09. Tasks 01–08 passed and the owner accepted R1–R6. GitHub reported zero open PRs, workflow runs, check runs and commit statuses on the baseline. The whole-tick 1% target remains inconclusive. The owner deferred two Task 09 automation gaps to 12b, covering caravan map opening weather and temperature, and live weather changes and lightning.
- Settings and UI now store opt-in diagnostics as `developerDiagnostics` while keeping the reflected `Diagnostics` field. The old key is ignored. Both resets disable diagnostics, and changing the checkbox or selecting any preset preserves the other choice. Reset Display only switches to Custom when it also changes the preset's preview setting. The baseline settings run reproduced Balanced turning diagnostics back on ([Pickle report](.local/task12a/pickle/pickle-cjw23weg/pickle-reports/summary.json)).
- Confirmed the installed `WITab_Terrain.DrawScrollContents(Listing_Standard, Rect)` starts below the biome name and measures the listing after drawing. The new prefix reuses `TileWeatherReadout` and its English traits, with a neutral line only where there is enough data to assess the applicable effects. The existing temperature postfix still draws the day–night row. A failed top hook warns and falls back to the old lower row. Updated the Terrain, settings and climate Pickle steps and feature files, English keys, changelog and compatibility notes.
- Built all five .NET 10 Release projects with `-c Release --no-restore -warnaserror`, passing `-p:PlanetsmithDir=<Workshop 3773634615>/1.7/Assemblies` for the installed 2.2.1 target. `dotnet run --project tests/Climate.Tests -c Release --no-restore` passed 3,539 checks. `git diff --check` passed.
- Ran `zsh .local/task12a/run.sh gate`, then `zsh .local/task12a/run.sh core tile-climate.feature` and `zsh .local/task12a/run.sh core-fresh tile-climate.feature`. Windowed macOS, RimWorld 1.7.5028 rev893, 1280×820 at Retina density, Harmony 3.0.5.0, Planetsmith 2.2.1, RimLogging and Pickle seed 5122. The Location Matters profile inserted its Workshop package after Planetsmith. The gate's first tile-climate run `pickle-c4ccx6tm` assumed the old publication timing. The installed 2.2.1 DLL publishes in `LoadingVars`, where the 2.2.0 checkout waits for `PostLoadInit`. The updated test verifies unavailability before reading the saved world, verifies valid fields once published, and retains the reload and world-switch assertions. The runtime reader is unchanged.
- Final Task 12a coverage passed across nine profile and feature pairs. Core smoke `pickle-zvu2fcu4`, settings `pickle-4078g3bs`, weather odds `pickle-lfb915ki`, daily temperature `pickle-t3z0oa69`, landing and live HUD `pickle-45qtoni5`, VeryHigh rainfall `pickle-_wzuoa38`, Terrain `pickle-4v7b0p2a`, and tile climate `pickle-07ti6z2s` and `pickle-dmgc9s7o` (fresh profile with no settings file). Location Matters Terrain passed `pickle-47mv3shl`. Each successful run had one initialization and zero logged errors. Steam initialization warnings were handled using temporary links to the installed dependencies. [Run reports](.local/task12a/pickle/)
- Terrain checks found one line above the description without scrolling at 100%, 125% and 150% before landing and during play, both with and without Location Matters. World `local-weather-parity-beta` used seasonal tile `26758`, foggy tile `99508`, low-monsoon tile `100797` (misclassified as neutral, see review below) and water tile `1`. Pickle also checked API-only and preview-off visibility and the remaining day–night row. [Core screenshots](.local/task12a/pickle/pickle-4v7b0p2a/pickle-reports/screenshots/) · [Location Matters screenshots](.local/task12a/pickle/pickle-47mv3shl/pickle-reports/screenshots/)
- Coverage gaps for 12a are Windows, other UI resolutions and the missing-signature fallback, which was reviewed in code. Kept the release DLC, settlement parity, performance and long-run matrices outside this gate since 12a changes settings and display. The live HUD regression checked tooltip text and gating without moving the owner's pointer. Public release remains on hold.
#### Claude review of `853dca8` · fix passed, awaiting review · 15 December 2026 · Codex

- Claude found that tile 100797 showed “Little local change here.” alongside a noticeable day–night difference. The earlier neutral fixture ruled out only rain and fog. The remaining 12a checks passed review.
- Updated `TileWeatherReadout`, `TileClimateInspector` and English keys. The localized “Local weather:” line prioritizes rain and fog, then uses the lower row’s swing factor, threshold and tooltip. A missing input for an enabled, applicable effect suppresses the summary. The cache compares the swing result. The fallback shows only rain and fog beside its existing label, keeping the numerical day–night row separate.
- Extended Terrain, landing and daily temperature steps and adjusted the release fixture’s rain/fog selection. On the same Balanced world, 100797 now shows hotter days and colder nights, 3 shows cooler days and milder nights, and 73 is neutral. Checked the line and lower row together, toggling temperatures on the selected tile, strength changes, missing inputs and fallback formatting. [150% landing screenshot](.local/task12a/pickle/pickle-b3fxfqtn/pickle-reports/screenshots/manual--task12a-landing-larger-150--step0.png)
- Built runtime and steps cleanly with the installed 2.2.1 DLL. All 3,539 climate checks passed. The first Core Terrain run `pickle-p2pc1xww` failed to select the smaller-swing fixture. Moved selection into world setup and repeated both Terrain profiles and landing. Final windowed runs passed with one initialization each, zero logged errors and zero flakes. [Core Terrain](.local/task12a/pickle/pickle-b3fxfqtn/pickle-reports/summary.json) and [Location Matters Terrain](.local/task12a/pickle/pickle-m7cvfryd/pickle-reports/summary.json) covered 100%, 125% and 150% before landing and during play. Core landing `pickle-tm179kae`, settings `pickle-09qohfy3` and daily temperature `pickle-mbmtphu3` passed. The earlier platform and release coverage gaps still apply. Tested fallback formatting directly with the top hook installed.

```sh
dotnet=/opt/homebrew/opt/dotnet@10/bin/dotnet
"$dotnet" build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore -warnaserror "-p:PlanetsmithDir=$HOME/Library/Application Support/Steam/steamapps/workshop/content/294100/3773634615/1.7/Assemblies" -p:UseSharedCompilation=false
"$dotnet" run --project tests/Climate.Tests -c Release --no-build
zsh .local/task12a/run.sh core settings.feature
zsh .local/task12a/run.sh core daily-temperature.feature
zsh .local/task12a/run.sh core terrain-weather-line.feature
zsh .local/task12a/run.sh lm terrain-weather-line.feature
zsh .local/task12a/run.sh core landing-and-weather.feature
```

- Next action is owner review of this commit. After approval, begin 12b by recording the measurement tolerances before testing and keep the two deferred Task 09 automation cases in scope.

### Task 12b part 1 · Rain calculation · 15 December 2026 · Codex

- Owner accepted 12a at `14b7d6a` on main and origin/main. Prior tasks 01–08 passed, Task 09 R1–R6 accepted with whole-tick cost inconclusive and two tests deferred to part 3. GitHub had no open PRs, runs, checks or statuses. Public release stays on hold.
- Set the [part 1 tolerance](#task-12b--rain-numbers-and-season-notice) before measurement. [RainEstimate](src/Climate/RainEstimate.cs) weights legal successors and mean durations for each temperature sample. [TileRain](src/Game/TileRain.cs) reads loaded biome odds, rainfall curves, all weather definitions and tile mutators. It evaluates baseline and local temperatures every three hours across five years, including daily variation. Only the same weather definitions as gameplay get seasonal or fog scaling. Rain counts all positive liquid rates without snow. Unusable inputs and foreign odds patches at calculation time suppress the estimate. Results are cached by world, tile and gameplay settings. No new tick hook, save data or UI.
- [ElapsedWeatherMatrix](tests/ReleaseChecks/ElapsedWeatherMatrix.cs), both Pickle features and their steps add dedicated quadrum runs alongside the old half-year gate. In windowed macOS 1280×820, RimWorld 1.7.5028 rev893 loaded Harmony 3.0.5.0, Core, optional Odyssey, Planetsmith 2.2.1, RimLogging, Pickle, optional Local Weather and ConsumerSmoke. Normal settings, 30% world `local-weather-parity-beta`, generation and Pickle seed 5122, 75×75 maps. Fresh weather seeds 812300–812499 per site and configuration, five years each starting on game day 10. Used the game's ChooseNextWeather and duration draws, checking temperature expiry every 250 ticks and splitting time at local quadrum boundaries. This measures weather occupancy without incidents or opening restrictions. It does not simulate individual live lightning events or interpolated precipitation.
- [Core absent](.local/task12b/pickle/pickle-eq7ebn9w/pickle-reports/summary.json) and [present](.local/task12b/pickle/pickle-tohl2zc0/pickle-reports/summary.json) passed. Odyssey's first pair `7m1kwhsi` and `ornnl7bk` stopped on the Core biome expectation for 65731. Preserved all tile IDs and checked matching biomes within each DLC pair. [Odyssey absent](.local/task12b/pickle/pickle-ylx_s__9/pickle-reports/summary.json) and [present](.local/task12b/pickle/pickle-4y41h4jy/pickle-reports/summary.json) passed with unchanged estimator and seeds. The [comparison](.local/task12b/comparison.txt) checked all 288 rain shares across absent, API-only, Gentle, Balanced, Realistic and Extreme. All 2,400 absent/API-only seed pairs matched exactly. No site requires words for rain. A separate negative check on copied reports rejected an omitted seed and flagged a forced outlier on 94487 for words only.

| Tile | Latitude, longitude | Core / Odyssey biome | Max error Core (points) | Max error Odyssey (points) |
|---|---|---|---:|---:|
| 53393 | 17.39, −22.04 | TropicalRainforest | 0.877 | 1.061 |
| 39151 | 2.99, 10.38 | TropicalRainforest | 0.398 | 0.426 |
| 65731 | −12.46, 10.18 | TemperateForest / Grasslands | 0.996 | 0.515 |
| 10428 | 37.94, 51.36 | TemperateForest | 1.111 | 1.075 |
| 8689 | 36.79, −26.58 | Desert | 1.015 | 1.046 |
| 94487 | 27.16, 36.02 | Desert / LavaField | 0.951 | 1.008 |

- The worst rain case was Core 10428 in Decembary without adjustments, 1.60% estimated versus 0.49% measured. Snow is diagnostic only. Its largest error was 6.27 points on Odyssey 8689. The stationary calculation does not model early expiry as temperatures cross eligibility limits. Keep snow qualitative. Other worlds, custom weather packs, patches installed after caching and Windows remain unverified.
- Build and gate commands from the checkout, using [isolated profiles and local scripts](.local/task12b/). The build wrapper uses the .NET 10 host with Release and the installed Workshop Planetsmith DLL. The retry command ran only the corrected Odyssey pair and the save suite.

```zsh
base=.local/task12b
zsh "$base/build.sh" src/LocalWeather.csproj tests/{Pickle.Steps,ConsumerSmoke,Parity.Steps}/*.csproj
/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests -c Release
zsh "$base/run.sh" regress
source "$base/parity.sh" > "$base/parity.txt"
zsh "$base/run.sh" matrix
zsh "$base/run.sh" retry
shasum -a 256 -c "$base/frozen.sha256"
python3 -B tests/ReleaseChecks/compare_quadrums.py "$base"/{absent,matrix-core,odyssey-absent,matrix-odyssey} > "$base/comparison.txt"
```

- Release builds passed, 3,551 pure checks passed. [Pickle reports](.local/task12b/pickle/) show 28 final passes, no skips, flakes or logged errors. Eight Core regressions covered smoke, tile climate, settings, weather odds, daily temperature, landing, wet world and Terrain. Six settlement runs gave [four matching comparisons](.local/task12b/parity.txt) on three seeds including Location Matters and zero TemperateForest weight. Four matrix runs covered mapless queries, foreign patch fallback, unchanged game RNG and zero allocations in 1,000 cached queries per preset/site on each present profile. Ten lifecycle runs covered legacy Core, removal, Location Matters, Odyssey orbit and pocket, and adding to a three-map save. Logs included Steam and shutdown warnings, intentional hook failure probes and a pawn relation warning in the tile-climate reload. Skipped unrelated compatibility packs, survival, pointer UI and whole-tick profiling for this calculation-only change.
- Stop for owner review. After acceptance, part 2 adds Terrain rain numbers and the opt-in/out season notice using the shared estimates. Choose and record the notice threshold then. Part 3 covers caravan settle/camp and live transitions with lightning. Each part gets a separate handoff and commit.

#### Part 1 review · 15 December 2026

Claude accepted the warm results at `99dd0ca`. The stationary model ignores the game's quarter-duration expiry outside the temperature range. The original six lacked wet freezing sites. Before measuring, retain the 2.00-point absolute ceiling and require estimates between ⅔ and 1.5 times measured rain inclusive unless both shares are strictly below 1%. Suppress unreliable quadrums using climate inputs. Select four additional land tiles above 800 mm with seasonal lows below zero, targeting 900, 1,200, 1,600 and 2,000 mm, plus a mild freeze-prone tile targeting 1,100 mm, 15 °C and 5–26 °C. Use climate alone, before viewing estimates. Check uncached cost against 10 ms and inspect Odyssey conditions. Freeze before repeating all sites with fresh seeds.

Before running the old estimator, surveyed both profiles and selected shared settleable land by minimum squared distance in 100 mm and °C units to (rain, mean, seasonal amplitude) targets (900,6,17), (1200,9,15), (1600,5,15), (2000,10,14), (1100,15.5,10.5). Excluded Windy for the incident-free matrix. All five are TemperateForest. [Selection script](.local/expiry/select.py)

| Tile | mm | Mean °C | Seasonal low to high °C |
|---|---:|---:|---:|
| 79912 | 912 | 6.36 | −10.91 to 23.63 |
| 13726 | 1189 | 9.04 | −5.26 to 23.34 |
| 99466 | 1565 | 4.78 | −9.94 to 19.49 |
| 91324 | 1998 | 9.95 | −3.07 to 22.97 |
| 62884 | 1104 | 15.32 | 5.05 to 25.59 |

**Frozen rule before the final run.** Use words when rain is temperature-eligible for less than half the quadrum, or when eligibility is intermittent and the modeled share is below 2%. Brief thaws and rare precipitation make ratios especially sensitive to day-to-day variation. Apply separately to each quadrum and settings combination without checking any tile ID. Use words throughout tiles with added game conditions. Final seeds 953100–953299, five years each, all 11 tiles, Core and Odyssey, absent and all five named presets. Report suppressed raw misses as well as failures of displayed estimates.

**Review fix and verification · Codex · 15 December 2026**

- Verified the two original runtime file hashes before running the expanded [baseline](.local/expiry/before.txt) on seeds 812300–812499. The unchanged calculation missed 100 of 528 rows, including 66 outside the absolute tolerance. In Core Decembary without Local Weather, tile 91324 gave 7.63% against 2.66%, and mild 62884 gave 10.32% against 6.28%. Even a seasonal mean above 0 °C can include freezing nights.
- `RainEstimate.TryYear` now moves probability through successive two-hour intervals for all sites. Each draw respects repeat restrictions and uses eight equally weighted midpoints of the loaded duration range. Each portion ends at the earlier of normal expiry and the first out-of-range sample after a quarter of that duration. A lead-in quadrum carries ongoing weather across New Year. `TileRain` samples the actual seasonal, solar and daily offsets over five continuous years. No game RNG or new runtime hooks. Use `TypicalRain` for display in part 2. A null value means words. Raw rain and snow remain available to tests.
- In the installed Odyssey XML, `WindyMutator` adds `WindyGameCondition` as well as increasing Windy odds. [GameCondition_Windy.WeatherCommonalityFactor](.local/expiry/RimWorld.GameCondition_Windy.cs) returns zero for Fog and FoggyRain. The estimator declines all mutators with additional game conditions, including unknown mod conditions. Odyssey Pickle verified the fallback on tile 233. The other mutator workers still supply odds.
- Development replay on the old seeds gave [zero raw misses](.local/expiry/dev.txt). Froze the [runtime and gate hashes](.local/expiry/frozen.sha256) before fresh seeds. The [final comparison](.local/expiry/final.txt) passed **528/528** raw estimates under both limits. The climate rule conservatively suppressed 84 of these, all Decembary on 10428, 8689, 94487, 79912, 13726, 99466 and 91324. Worst overall error was 0.909 points on Core 91324 Balanced in Decembary. The largest error eligible for a number was 0.856 points on Odyssey 13726 Gentle in Aprimay. Core 10428 in Decembary now gives 0.58% against 0.50% without adjustments. The mild site gives 6.82% against 6.27%.
- Same windowed setup, world, order and settings as above. [Core absent](.local/expiry/pickle/pickle-45rbk0np/pickle-reports/summary.json), [Odyssey absent](.local/expiry/pickle/pickle-j074wt4q/pickle-reports/summary.json), [Core present](.local/expiry/pickle/pickle-6orn7r14/pickle-reports/summary.json) and [Odyssey present](.local/expiry/pickle/pickle-bsw4ntig/pickle-reports/summary.json) passed, with all 4,400 absent/API-only seed pairs identical. The harness timed each first call after a tile or settings change including input reads and both trajectories. Core median/worst 1.069/4.472 ms, Odyssey 1.199/4.379 ms, combined 1.143/4.472 ms (110 calls). Repeating each lookup 1,000 times allocated zero bytes. Verified unchanged RNG and mapless readings. These timings are from this Mac only.

| Tile | Latitude, longitude | Max Core error (points) | Max Odyssey error (points) |
|---|---|---:|---:|
| 53393 | 17.39, −22.04 | 0.494 | 0.697 |
| 39151 | 2.99, 10.38 | 0.509 | 0.375 |
| 65731 | −12.46, 10.18 | 0.585 | 0.625 |
| 10428 | 37.94, 51.36 | 0.309 | 0.397 |
| 8689 | 36.79, −26.58 | 0.350 | 0.365 |
| 94487 | 27.16, 36.02 | 0.490 | 0.243 |
| 79912 | 43.40, −34.67 | 0.379 | 0.201 |
| 13726 | 43.20, −45.68 | 0.783 | 0.856 |
| 99466 | 46.40, −47.36 | 0.589 | 0.440 |
| 91324 | 43.98, −53.33 | 0.909 | 0.652 |
| 62884 | 29.23, −39.35 | 0.723 | 0.790 |

The climate survey used temporary [Pickle steps](.local/expiry/ClimateSurvey.cs) and a [feature](.local/expiry/climate-survey.feature) removed from the build before the baseline. The old-seed comparison is preserved with the [original reports](.local/expiry/before/). Run the final gate with the prepared local profiles as follows.

```zsh
base=.local/expiry
zsh "$base/build.sh" src/LocalWeather.csproj tests/{Pickle.Steps,ConsumerSmoke,Parity.Steps}/*.csproj
/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests -c Release
python3 -B tests/ReleaseChecks/test_quadrums.py
zsh "$base/run.sh" gate
shasum -a 256 -c "$base/frozen.sha256"
python3 -B tests/ReleaseChecks/compare_quadrums.py "$base"/{absent,matrix-core,odyssey-absent,matrix-odyssey} > "$base/final.txt"
source "$base/parity.sh" > "$base/parity.txt"
```

All four Release builds, 3,563 pure checks and the Python tolerance boundary tests passed. On a copy of the final reports, changing only the Core 91324 Balanced Decembary estimate to 4% produced a ratio-only miss. The checker accepted that row with words and rejected it with a number.

Coverage limits remain. The weather matrix advances in 250-tick steps and measures occupancy. The estimator approximates timings with discrete samples, and the conservative climate rule has no guarantee on other worlds or custom weather packs. There were no raw misses in the final sample to measure the rule's sensitivity against. Snow stays diagnostic. Windows, whole-tick profiling, survival, pointer UI and unrelated compatibility packs were outside this fix.

[Windowed Pickle reports](.local/expiry/pickle/) show eight development passes and 28 final passes with zero skips, flakes and logged errors. The final gate covered four matrix runs, ten save lifecycle checks, eight Core regressions including settings and Terrain, and six settlement runs. [All four parity comparisons](.local/expiry/parity.txt) matched on three worlds, including Location Matters and the zero TemperateForest weight. As before, logs included Steam and shutdown warnings, a missing pawn relation during tile-climate reload, and injected hook failure warnings. Frozen hashes still matched after the gate.

**Owner acceptance · 15 December 2026.** Part 1 accepted at `fbbb91b`. Claude independently recomputed all 528 rows and tested `RainEstimate` on 60 unseen climates with no misses among displayed numbers.

### Task 12b part 2 · accepted · 15 December 2026 · Codex

Scope covers Terrain tooltip, clock hook, settings and English strings, Pickle and handoff. Task 09 caravan and lightning checks stay in part 3 pending review. Release remains on hold.

**Fixed before testing.** At local midnight starting Aprimay or Septober, compare the two adjacent quadrum pairs from Local Weather's own typical year. Require a seasonal rain trait and an unrounded difference of at least **5 percentage points**. Core Balanced game measurements in [.local/expiry/final.txt](.local/expiry/final.txt) separate 53393 by 6.58 points, 65731 by 6.33 in the opposite direction and control 39151 by 0.32. Five clears twice the two-point tolerance. Where a quadrum is withheld, use the existing moderate-or-strong trait (at least 20% summer/winter weight change) as the qualitative threshold, using the signed local season for direction. Never infer a percentage from a withheld value. Without a year at all, retain the Terrain wording and suppress notices per §I.

**Implementation and review notes.** [RainText](src/UI/RainText.cs) reads only `Local[].TypicalRain`. [Terrain](src/UI/TileWeatherReadout.cs) retains its short trait line. Its cached tooltip gives whole percentages, tenths of a day per 15 days, a comparison with the site's own year and exclusions. With any missing quadrum it keeps the other rows but omits the yearly average and comparison. A missing year preserves the entire old tooltip.

- [Verified] [SeasonNotice](src/Patches/SeasonNotice.cs) runs after `TickManager.DoSingleTick` advances the clock, checking player homes only on whole hours. A colony gets one named Core NeutralEvent message at its local boundary. No archived message, saved component or catch-up on load. Debug clock jumps that skip midnight skip that notice. The independent, default-on setting survives presets and resets with Display or Reset All. Changed bootstrap, settings, settings window and English keyed text.
- [Verified] The first landing run logged an unset clock in `CachedTileTemperatureData.CheckCache`. [LandingTemperature](src/Game/LandingTemperature.cs) reverse-patches a private constructor for [TileRain](src/Game/TileRain.cs) before play, removing only its final clock-dependent refresh from the copy. No change to the game's constructor. A changed signature or final call can disable pre-landing numbers. Compared 720 daily offsets per site on the six original tiles with the live reader, all equal. The accepted estimator and in-play calculation remain unchanged.
- [Season cases](tests/Pickle.Steps/SeasonNoticeSteps.cs) exercise 53393 Hilltown (22% vs 15%) and 65731 Bayview (10% vs 17%), both directions, independent longitude, settings off, seasonal rain off, API only, saves either side, the five-point boundary, neutral 39151 and mixed 10428. Neutral and worded cases exercise the formatter. Foreign Harmony owner tested on a fresh calculation after a preset change. As in part 1, patches added after a year was cached require invalidation. Odyssey Windy 233 has no estimate. The hourly check allocated zero bytes over 1,000 calls on two maps. [Removal](tests/ConsumerSmoke/Mod/Pickle/Features/season-removal.feature) continued the post-notice save for 3,000 ticks and round-tripped without Local Weather.
- [Terrain](tests/Pickle.Steps/TerrainWeatherLineSteps.cs) tests line order and visibility plus rendered seasonal tooltip bounds and content on 26758 (17.52° N, 21.78° W) at 100%, 125% and 150%, before landing and during play, with and without Location Matters. Direct input simulation timed out during development. The final test simulates `Mouse.IsOver` on the first label during drawing and observes the game's own ActiveTip. Physical pointer placement is unverified. [Screenshots](.local/part2/screenshots/) include the [line](.local/part2/screenshots/line-landing-seasonal-100.png), [tooltip](.local/part2/screenshots/lm-tooltip-colony-seasonal-150.png) and [notice](.local/part2/screenshots/wet-season.png). Updated landing and settings assertions.

Windowed macOS, 1280×820, RimWorld 1.7.5028 rev893, Harmony, Core, optional Odyssey, Planetsmith 2.2.1, optional Location Matters, RimLogging, Pickle, Local Weather, harness where applicable. See [profile configs and logs](.local/part2/). Balanced, normal 30% world `local-weather-parity-beta`, seed 5122, 75×75 colonies, coordinates in part 1. [Gate log](.local/part2/gate.log), [report index](.local/part2/results.txt), [raw reports](.local/part2/pickle/), [parity](.local/part2/parity.txt).

```zsh
base=.local/part2
zsh "$base/build.sh" src/LocalWeather.csproj tests/{Pickle.Steps,ConsumerSmoke,Parity.Steps}/*.csproj
/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests -c Release
python3 -B tests/ReleaseChecks/test_quadrums.py
zsh "$base/run.sh" gate > "$base/gate.log" 2>&1
python3 "$base/check.py" > "$base/results.txt"
source "$base/parity.sh" > "$base/parity.txt"
```

**Gate · 15 December 2026.** Four Release builds, 3,563 pure checks, three Python tests and all 28 windowed runs passed with no skips, flakes or logged errors. Four new profile checks, ten lifecycle runs, eight Core regressions and six settlement runs. All four parity comparisons matched across three worlds, including Location Matters with zero TemperateForest weight. Warnings included Steam and shutdown messages, a missing pawn relation, the injected patch failures and an unresolved LayoutRoom_0 reference in Odyssey both with and without Local Weather. The 528-row calibration, Windows, survival, unrelated compatibility packs and whole-tick timing were outside this display and notice gate.

**Claude review of `02f23d5` · 15 December 2026.** Tooltip accepted. Calendar notices contradicted the HUD on 53393 (phase −0.5 on 1 Aprimay). Scope includes RainEstimate, TileRain, notice, Terrain, keyed strings, pure and Pickle tests, matrix comparator and handoff. Before measurement, retain the part 1 limits per unrounded half and quadrum (≤2 points and ratio ≤1.5 unless both below 1%), 11 sites × Core/Odyssey × absent/API only/four gameplay presets, fresh seeds 967100–967299 × five years. Keep the five-point notice threshold.

**Review follow-up · 15 December 2026 · Codex.** This supersedes the calendar trigger and quadrum-pair notice percentages above. [SeasonNotice](src/Patches/SeasonNotice.cs) compares the sign of each home tile’s summer phase on adjacent absolute ticks. Zero belongs to the nonnegative half. No saved flag or catch-up. On this game build the cosine uses absolute time, so opposite hemispheres cross together in opposite directions, independent of longitude. Only after detecting the change do we round to the nearest twelfth boundary to absorb cosine precision error.

[RainEstimate](src/Climate/RainEstimate.cs) accumulates twelve absolute twelfths alongside the original local quadrums, splitting two-hour intervals at odd-hour offsets. [TileRain](src/Game/TileRain.cs) caches both sets for absent and active weather. [RainText](src/UI/RainText.cs) averages six twelfths per half, wrapping through New Year. Any withheld twelfth gives words for both halves. The moderate-or-strong trait requirement still applies and a missing year still suppresses notices. A numerical change must clear five unrounded points in the direction of the HUD. [Terrain](src/UI/TileWeatherReadout.cs) adds the rounded quadrum range, or one percentage when equal, only if all four values are reliable. No changes to the odds, save schema or tooltip wording.

**Fresh evidence.** Same Mac, game, mod order, world, colony size and coordinates as above. [Four windowed runs](.local/phase/matrix.log) used the frozen estimator, [game harness](tests/ReleaseChecks/ElapsedWeatherMatrix.cs) and [comparison](tests/ReleaseChecks/compare_quadrums.py). Each 250-tick occupancy interval is assigned by the game’s phase at its midpoint. All 264 half-years and 528 quadrums passed both limits, including raw values withheld from display. Worst half errors were 0.6001 points in Core and 0.7641 in Odyssey. Worst quadrum errors were 0.9563 and 1.2410 respectively. All 4,400 absent/API-only seed pairs matched. Both quadrum trajectories matched the part 1 JSON exactly for all 110 estimates. [Full results](.local/phase/final.txt).

| Core Balanced | Warm estimate / game | Cool estimate / game | Notice |
|---|---:|---:|---|
| 53393 Hilltown | 22.27% / 22.27% | 13.88% / 14.21% | 22% vs 14% |
| 65731 Bayview | 17.18% / 17.19% | 9.72% / 9.65% | 17% vs 10% |

[Notice tests](tests/Pickle.Steps/SeasonNoticeSteps.cs) check both transitions, both hemispheres, independent colony names, the old local calendar boundaries, settings, API only, reload either side, post-notice removal and zero allocated bytes over 1,000 ordinary two-map checks. At each notice, test the HUD decision every tick under rain-eligible conditions until the next crossing and read the formatted map tooltip hourly plus the last tick. [Terrain checks](tests/Pickle.Steps/TerrainWeatherLineSteps.cs) cover the new suffix at 100%, 125% and 150%, landing and in play, Core and Location Matters. The example wraps to two lines within one visible label. An initial neutral label had a period before the separator and capitalized Rain. Removed the period before appending the suffix. [Screenshots](.local/phase/screenshots/).

**Reproduce** with the isolated [.local/phase profiles](.local/phase/). The four calibration runs preceded UI changes. Estimator and measurement harness hashes stayed frozen. After the main gate, the notice steps replaced the reduced-contrast trial with separate Balanced fixtures and repeated the affected scenarios.

```zsh
base=.local/phase
zsh "$base/build.sh" src/LocalWeather.csproj tests/{Pickle.Steps,ConsumerSmoke,Parity.Steps}/*.csproj
/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests -c Release
python3 -B tests/ReleaseChecks/test_quadrums.py
zsh "$base/run.sh" matrix > "$base/matrix.log" 2>&1
shasum -a 256 -c "$base/frozen.sha256"
python3 -B tests/ReleaseChecks/compare_quadrums.py "$base"/{absent,matrix-core,odyssey-absent,matrix-odyssey} > "$base/final.txt"
python3 "$base/identity.py"
zsh "$base/run.sh" gate > "$base/gate.log" 2>&1
source "$base/parity.sh" > "$base/parity.txt"
zsh "$base/notices.sh" > "$base/notices.log" 2>&1
python3 "$base/reports.py" > "$base/results.txt"
```

**Results and limits.** Four Release builds, 3,570 pure checks and four Python tests passed. [Windowed index](.local/phase/results.txt) and [raw reports](.local/phase/pickle/) include four calibration passes, 27/28 initial gate passes, four diagnostic passes and three final notice/removal passes. No skips. Balanced moderate rainforest sites 477 (15.58° N, 16.50° E) and 792 (12.82° S, 11.75° E) passed both directions. The [eight Core checks](.local/phase/gate.log) passed and [four settlement comparisons](.local/phase/parity.txt) matched, including Location Matters and zero TemperateForest weight.

The separate Odyssey orbit/pocket removal check [failed once](.local/phase/pickle/pickle-tiokamaz/pickle-reports/summary.json) in RimWorld’s WorldPawnsTick with an out-of-range index. Local Weather was absent. Preserved [the original save](.local/phase/original.rws). Two byte-identical retries passed, though [the second log](.local/phase/pickle/pickle-q0z9l4t1/stdout.log) had an unrelated startup null reference in Prefs.get_UIScale before the scenario. A newly generated Odyssey save and its removal both passed cleanly. See [recheck.sh](.local/phase/recheck.sh) and [results](.local/phase/recheck.log). Cause unconfirmed. No error allowance added. Other logs include Steam and shutdown warnings, a pawn relation warning and intentional hook failure tests. The post-notice two-colony removal passed both times. Windows, survival, other mod packs, physical pointer placement and whole-tick profiling remain outside this fix.

**Accepted 15 December 2026 at `71b54a2`.** Claude recomputed all 264 half-years and checked notice timing over 595 game years, finding one sign change per crossing.

### Task 12b part 3 · accepted · 15 December 2026 · Codex

- Tasks 01–08 passed, Task 09 R1–R6 accepted, 12a and 12b parts 1–2 accepted. At `71b54a2` main matched origin/main and GitHub showed no open PRs, runs, checks or statuses. The two owner design files remain untracked.
- [Live weather scenarios](Mod/Pickle/Features/live-weather.feature) use the [single-map fixture](tests/Pickle.Steps/WeatherOddsSteps.cs) and [temporary observers](tests/Pickle.Steps/LiveWeatherSteps.cs). No shipped code changed. The control is the unpatched game method in the same process and the game's solar formula. No new absent or API-only balance comparison.
- macOS windowed 1280×820, RimWorld 1.7.5028 rev893, Harmony 3.0.5.0, Core, optional Odyssey, Planetsmith 2.2.1, RimLogging, Pickle, Local Weather Balanced. Pickle and generation seed 5122, 30% normal world `local-weather-parity-beta`, 75×75 starting colony. Caravan arrivals use the game's settlement and camp sizes. See the [Task 09 results](#task-09--caravan-maps-and-live-storms--15-december-2026--codex).
- Release build clean and 3,570 pure checks passed. Commands from the repository root with the [local windowed runner](.local/live/run.sh) and [raw reports](.local/live/pickle/).

```sh
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release
/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release
zsh .local/live/run.sh live-weather
zsh .local/live/run.sh live-weather weather-odds daily-temperature
# Rebuild steps after correcting the test's count, then repeat the affected feature.
zsh .local/live/run.sh live-weather
```

- Focused runs passed (`v_hxq5kv`, `add6xg6k`). A stricter call count failed on Core and Odyssey (`b_6ou1hf`, `smj2caq_`). RimWorld's weighted draw totals all candidates and scans again through the selected one. The first assertion counted only the total pass. Corrected the expected count for both opening draws and the live draw. No error allowances.
- Final coverage was 8/8 scenarios across six windowed launches, game exit 0, no skips or flakes. Report directories under the raw reports link start with `pickle-`. Core and Odyssey respectively passed live-weather (`obwnr2zo`, `4fh_jgwt`), weather-odds (`sul4odxy`, `ywby9pz7`) and daily-temperature (`1pyhsidz`, `zn7hdg8o`). Logs had no unexpected errors. Steam and shutdown warnings and the regressions' deliberate hook failure warnings remain. Removed temporary test links.
- Skipped UI, settings, standalone save lifecycle, settlement parity, balance, survival, profiling and other compatibility runs because this change only adds Pickle coverage. The odds and temperature regressions include reloads. No Windows rerun. Stop for owner review. No push, release or 12c work.

**Accepted 15 December 2026 at `1a4f888`.** Claude read the new steps, rebuilt the mod and steps without warnings, reran 3,570 pure checks and confirmed the six final reports passed. Still open: Windows has not run the rain numbers or season notices, and the tooltip has only had simulated hover. The owner plans a Windows session next. The Odyssey WorldPawnsTick failure from part 2 remains unexplained. 12c, Tasks 10–11 and the release stay on hold.

### Task 12b follow-up · awaiting review · 15 December 2026 · Codex

The owner’s Windows report `LocalWeather_RainConflict_Report.md` and `20261215.xml` (392 active packages, 1.7.5028 rev893, hidden.2) identified missing numbers on Grasslands with GL_BiomeTransitions at 1,598 mm and a separate Rim Embark click conflict. All six packages were present. Started on main at `a41e9c5` matching origin/main. Tasks 01–08 passed, 09 R1–R6 and 12a–b accepted, both deferred tests passed. The accepted whole-tick uncertainty and prior Odyssey removal flake remain. GitHub showed no open PRs, runs, checks or commit statuses.

**Read-only review and decisions.** Inspected installed XML and ILSpy output in ignored local storage. IDs below are Workshop IDs followed by DLL SHA-256 prefixes. No foreign mod, live odds, save data or public API changed.

- **Vanilla Events Expanded** 1938420742 / `acd959ef2f79`. The surface postfix scans world MultiStage conditions. A preventRain stage zeros weathers with rainRate > 0.1. Whiteout then replaces weights with the stage list, zero elsewhere. It **can raise odds**, even from zero (e.g. SnowGentle and Fog at weight 1). Exclude temporary events from the typical year and explain overrides in the tooltip.
- **ReGrowth 2** 2260097569 / `3e33ea6dc228`, 5.3-rev4. LoadFolders selects 1.6 on 1.7. Its postfix only zeros explicit false entries by defName. Read the patch’s public Handle.weatherDefStates. Missing keys stay enabled. Apply the veto after tile mutators to both trajectories. Detect edits against a dictionary snapshot on cached reads. Removing every rain choice yields a reliable 0% when the remaining weather model is valid. Removing all seasonal rain suppresses the seasonal claim and notice. Unreadable states get words.
- **Weather Reimagined** 3838111458 / `f105c98224c5` changes rendering through DrawAllWeather, MapUpdate, overlays and lightning effects. Reads precipitation for effects. **Weathering** 3850358035 / `7e24534dba73`, 1.0.5, reads baseWeatherCommonalities in BiomeFacts to detect possible blowing sand and rainRate for exposure. **Realistic Rain** 3835737267 / `01744c521c46`, 1.0.24, replaces particle materials and interpolates a separate WeatherWetness.puddleRate for puddles and streaks. None of these three changes weather duration, WeatherDef rainRate, biome weights or weather choice in the inspected configuration. Keep the occupancy estimate unchanged. No claim about visible intensity or puddle time.
- **Rim Embark** 3829585169 / `0ab7910a942b`, 1.5.0. WITab_Terrain begins the listing at y=35. Patch_TileInfo.DrawScrollContentsPrefix subtracts 35 inside that group, placing its medium-font biome title rectangle at local y=0. DrawToken uses the same rectangle for TipRegion and both mouse buttons. Its geometric row interceptor targets LabelDouble. With this package loaded, [TileClimateInspector](src/Patches/TileClimateInspector.cs) uses a normal Label in the ListGeometricDetails prefix after the description, clearing at least one medium line even for empty descriptions. This applies during play too. Other profiles retain the top position. The original listing measures the resulting height.

[RainCompatibility](src/Game/RainCompatibility.cs) checks owner, kind, declaring type and signature on world or tuning changes. [TileRain](src/Game/TileRain.cs), [Terrain](src/UI/TileWeatherReadout.cs) and [notice text](src/UI/RainText.cs) share the result. Unknown patches keep words, name the assembly’s mod or fall back to the exact Harmony ID in the [English tooltip](Mod/Languages/English/Keyed/LocalWeather.xml), and log the blocking owners once per session. A future change inside an identical postfix signature needs another review. Runtime patch swaps without a cache reset are outside this check.

**Evidence.** Windowed Mac 1280×820, RimWorld 1.7.5028 rev893, Harmony 3.0.5.0, Core, optional Odyssey, Planetsmith 2.2.1, RimLogging, Pickle, Local Weather. Combined order inserts Vanilla Expanded Framework before Planetsmith, then VEE, ReGrowth and Rim Embark before RimLogging. Balanced unless changed by a step, normal 30% world `local-weather-parity-beta`, seed 5122. Same fixtures as part 2. [Local runner and profiles](.local/follow/) and [reports](.local/follow/pickle/) use the following commands.

```sh
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore
/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release
zsh .local/follow/run.sh embark/terrain-weather-line
zsh .local/follow/run.sh core/season-notices embark/terrain-weather-line core/terrain-weather-line core/settings odyssey/season-notices
zsh .local/follow/run.sh combined/terrain-weather-line core/season-notices
zsh .local/follow/run.sh odyssey/season-notices core/season-notices
```

- Clean Release build, 3,570 pure checks. [Terrain feature](Mod/Pickle/Features/terrain-weather-line.feature) and [steps](tests/Pickle.Steps/TerrainWeatherLineSteps.cs) passed Core `n0e5o0bw`, Rim Embark `1cczwxim` (also `d9myvsj8`) and combined `a4ljoyco`. Measured the real biome tooltip/click rectangle and verified no overlap before landing. Simulated weather hover before and after landing at 100/125/150%. Combined tile 26758 showed 12–24% and the event note. [150% screenshot](.local/follow/pickle/pickle-a4ljoyco/pickle-reports/screenshots/manual--line-landing-seasonal-150--step0.png). Settings passed `6i58hlxy`.
- [Fake postfixes](tests/Pickle.Steps/RainPatchFixtures.cs) and [notice checks](tests/Pickle.Steps/SeasonNoticeSteps.cs) cover VEE alone and together, true, false, missing and unreadable states, partial and full rain removal, cache refresh, unknown owner and unexpected method with known ID. Core `nbxngvxy` caught capitalization of the fallback ID by the translator. Append names verbatim after the translated label. Core passed `wn15lp_j`. Odyssey `lklw0ozk` exposed Core-only expected values. Used the accepted part 2 Odyssey matrix for the separate exact assertions (Hilltown 22/15%, Bayview 11/6%). No model retuning.
- Final notice runs Core `5905o_q5` and Odyssey `hka9u_yz`. Windy requires Odyssey and skips on Core. Together with the three Terrain profiles and settings, nine applicable scenarios passed with game exit 0, no flakes or unexpected errors. One deliberate foreign-owner warning per notice process. Other warnings concern installed dependency metadata and shutdown allocations.
- No physical click injection, live Whiteout, full Windows stack, or separate live runs of the three effects mods. Skipped unrelated settlement, balance, survival, profiling and removal matrices for this targeted compatibility fix. Stop for owner review. For Windows confirmation revisit the Grasslands tile, hover the weather line for the table and event note, and try both mouse buttons there with filters open. Neither should change the biome filter. No push, upload or 12c work.

#### Anomaly and hidden.3 · 15 December 2026 · Codex · awaiting owner review

On main at `7fe6dd6` matching origin/main. No open PRs, Actions runs, checks or statuses. Earlier acceptances, whole-tick uncertainty and the old Odyssey removal flake stand. The owner requested this follow-up before release. Verified the Windows report against the tagged guard and installed 1.7.5028 rev893. One correction to the profile history: [Task 09](.local/test-runs/pickle-9dq1dtr2/pickle-reports/summary.json) did load Anomaly and checked seven untouched weather definitions. The later 12b estimate matrices did not load it. No change to game odds, saves, APIs or the calibration thresholds.

**Rule and cache.** In [TileRain](src/Game/TileRain.cs), reject one weather before biome and mutator weights exactly when Anomaly is active, the minimum level exceeds the highest reached and the weather lacks the active Ambient Horror exception. The game checks the same rule in `WeatherDecider.CurrentWeatherCommonality`. Both values now invalidate the shared year and cached failures, including Terrain text and future colony notices. `Page_SelectStoryteller` assigns the chosen difficulty to the new game before selecting a site. At Entry with no map, Current.Game and Find.Anomaly exist, highest level is 0 and AmbientHorrorMode reads the storyteller difficulty. Read that same playstyle directly so a missing component still uses the choice at level 0. With no game there is no storyteller to read and no usable surface. The [setup test](tests/Pickle.Steps/AnomalyRainSteps.cs) selects Ambient Horror before generating the world, then switches to Standard and simulates highest level 1. Notice tests also change the stored high-water mark during play and restore it.

**Withhold audit.** Zero weights and disabled ReGrowth definitions still skip one choice. No other whole-year exit corresponds to a game veto on one weather. Missing biome odds or required climate fields leave the distribution unknown. Permanent conditions can change several weights before mutators. Windy suppresses Fog and FoggyRain. Invalid positive-weight durations cannot safely be omitted because the game may select them. Missing landing temperature variation or unsuccessful validation of either sampled trajectory means no trusted comparison. [Terrain](src/UI/TileWeatherReadout.cs) explains each failure, including missing climate before a trait can be calculated, inactive hooks and the existing named compatibility blockers. Unreliable quadrums retain words with a short reason. Water, invalid layers and disabled previews remain outside the readout.

**DLC audit.** Checked installed XML and ILSpy output. Only GrayPall has a positive minimum (1, ambient allowed). Ordinary Odyssey Windy, Sandstorm, BlindFog and Overcast compete as dry choices. ToxRain and TorrentialRain count as rain, Blizzard as snow. The existing mutator worker handles added weights. WindyMutator was the only installed tile mutator adding a permanent game condition. Orbit and Anomaly special maps are outside root-surface estimates. Forced Blood Rain, Death Pall, Gray Pall, Unnatural Darkness and Royalty weather controllers bypass normal selection. Drought, temperature events, changing brightness, large fires and opening limits also alter odds or expiry. They remain outside the incident-free year as disclosed in the tooltip. No additional ordinary surface weather veto found.

**Measurements.** Same Mac, dependencies and world as above. [All-DLC profile](tests/Profiles/AllDLC/Config/ModsConfig.xml) loads Royalty, Ideology, Biotech, Anomaly and Odyssey after Core. Windowed 1280×820. Standard absent/present `ja1wt91w`/`0vm5_uyq`, Ambient Horror `7euwc1v7`/`hh2sciiy`. 11 part 2 sites, 75×75 maps, 200 paired seeds 967100–967299 × 5 years per site and configuration, day 10 start, 250-tick resolution. Reused accepted seeds to check exact equivalence. Absent, API-only, Gentle, Balanced, Realistic and Extreme. Standard matched all 55 Odyssey years and 13,200 measured rows exactly. Gray Pall selections across the six configurations rose from 0 to 80,580 in Ambient Horror, positive at all sites. All 55 predictions changed. In both modes every absent/API-only pair matched. All 528 quadrums and 264 halves passed the 2-point and 1.5× limits, including raw values withheld for uncertainty. Worst quadrum/half errors in points were 1.24100/0.76411 Standard and 0.78999/0.66556 ambient. Tile 53393 Balanced Jugust changed from 23.73% to 22.98% versus 24.15% and 23.29% measured.

**Reproduce.** The tracked [profile](tests/Profiles/AllDLC/Config/) is a template for isolated save folders. Keep the same mod order for ambient. For each absent control replace Local Weather with ConsumerSmoke. [Local runner](.local/guard/run.sh) verifies windowed preferences, temporarily links installed packages and the test consumer, sets `LW_AMBIENT=1` only for ambient profiles, and runs Pickle with seed 5122. The [comparison](tests/ReleaseChecks/compare_anomaly.py) reads the accepted Odyssey estimates and the two new coverage reports separately.

```zsh
dotnet10=/opt/homebrew/opt/dotnet@10/bin/dotnet
for project in tests/{ConsumerSmoke,Pickle.Steps}/*.csproj; do "$dotnet10" build "$project" -c Release --no-restore; done
"$dotnet10" run --project tests/Climate.Tests -c Release --no-restore
python3 tests/ReleaseChecks/test_quadrums.py
zsh .local/guard/run.sh all-absent/@quadrums-absent ambient-absent/@quadrums-absent
zsh .local/guard/run.sh all/@quadrums ambient/@quadrums all/season-notices
zsh .local/guard/run.sh all/terrain-weather-line all/anomaly-rain stack/terrain-weather-line odyssey/terrain-weather-line
zsh .local/guard/run.sh all/season-notices core/season-notices odyssey/season-notices all/anomaly-rain odyssey/@rain-coverage all/anomaly-odds core/settings core/terrain-weather-line embark/terrain-weather-line combined/terrain-weather-line
zsh .local/guard/run.sh all/@anomaly-setup all/season-notices core/season-notices odyssey/season-notices
zsh .local/guard/run.sh all/@rain-coverage odyssey/@rain-coverage
zsh .local/guard/run.sh core/landing-and-weather
python3 tests/ReleaseChecks/compare_anomaly.py .local/guard/odyssey .local/phase/matrix-odyssey .local/guard/{all-absent,all,ambient-absent,ambient}
```

**Regression evidence.** Release builds clean, 3,570 pure checks and four Python tests passed. [Windowed reports](.local/guard/pickle/) and [gate log](.local/guard/gate.log). Terrain passed before and after landing at 100/125/150% on Core `1f3h9ksv`, Odyssey `23x6bfo_`, all DLCs `0wgukp51`, Rim Embark `o2me99mz`, VEE/ReGrowth/Rim Embark `d6kmm99u` and all DLCs plus that stack `p2i0g8yt`. The [combined 150% screenshot](.local/guard/pickle/pickle-p2i0g8yt/pickle-reports/screenshots/manual--tooltip-landing-seasonal-150--step0.png) shows 13–24%, the full table and event note clear of the biome filter. Core settings `0u3u36tg` and live all-DLC Anomaly odds `7hnqkjqg` passed. Initial all-DLC notices `3wbxyia0` passed. After adding invalid-input tests, the VEE fixture failed on all three profiles (`tunr344i`, `2cpvri30`, `zycro0ns`). It reused the deliberately failed Realistic sample after restoring definitions without an intervening Balanced lookup. Required a successful restored Balanced year before changing presets and registering test patches. No runtime workaround.

The [reruns](.local/guard/recheck.log) passed the preselected Ambient Horror page `4k4jqwlu` and notices on all DLCs `f2yb29su`, Core `rf905s3s` and Odyssey `w4pa2b4y`. Only Core skipped Windy as expected. Verified the Terrain table and a changed notice after a simulated level-up, Windy and injected missing monsoon, invalid duration and failed sampling messages, compatibility vetoes, both hemispheres and reloads.

**Starting-site survey.** [All five DLCs](.local/guard/all/rain-coverage.csv) and [Odyssey](.local/guard/odyssey/rain-coverage.csv) each had 59,236 land tiles across 16 biomes. All had Gray Pall weight with Anomaly active. Standard returned 58,892 tables and 344 explicit Windy exclusions. Of the tables, 25,368 had all four percentages, 32,514 had one to three, and 1,010 had only uncertain quadrums (771 Tundra, 177 GlacialPlain, 59 IceSheet, 3 Desert). Kept the accepted reliability rule. Forcing numbers here would bypass the part 1 safeguard. Initial surveys `g591vbbx` and `w7z49y9d` showed different Windy placements. [Repeated both](.local/guard/survey.log) with weather mutators recorded in `wmw3v2s3` and `wls5sdcv`.

The [comparison](.local/guard/comparison.txt) matched the number of reliable quadrums on all 55,542 tiles with identical weather mutators. All 991 differences were among the 3,694 sites with different modifiers. Of the 1,010 all-uncertain sites, 990 were also uncertain on Odyssey, ten were Windy there and ten had one reliable quadrum there but gained Sunny on the all-DLC world. No unexplained loss from Anomaly. These counts measure estimate availability, not accuracy outside the 11 measured sites.

[Core landing and live weather](.local/guard/landing.log) passed `g4i75ppc`. Final selection across 19 windowed runs totals 24 passed, one expected Core skip, no flakes or unexpected errors. Warnings included intended foreign odds probes, missing ritual precepts, small-map scatter placement and shutdown allocations. Skipped unrelated settlement, survival, performance and removal suites. No physical pointer input, natural monolith progression, forced-event simulation, Windows session or reproduction of the owner’s exact world and full mod list. Stop for owner review on main. No push or upload. Next check is the owner’s Windows starting-site preview with the same mods.

#### Season notice letters · 16 December 2026 · Claude

On main at `c62c211` matching origin/main, no open PRs. **Owner check of hidden.4:** the Terrain range and table showed on an ordinary site, the moved line leaves Rim Embark's clicks unchanged, and the owner accepted the 12b follow-up and the Anomaly fix. No notice appeared in the owner's game, which is correct: the colony landed after the Septober crossing, and its halves (about 8% and 5%) are under the five-point threshold. The owner found the gray message easy to miss and chose a letter that must be dismissed.

**Change.** [SeasonNotice](src/Patches/SeasonNotice.cs) now sends a vanilla `LetterDefOf.NeutralEvent` letter labelled "Wet season" or "Dry season", targeting the settlement. The body is the unchanged notice sentence plus one paragraph: rain stays more or less likely than usual for about the next half year, and events can override it. The trigger, threshold, numbers and setting are unchanged. Letters are saved and archived as plain vanilla letters. [Notice tests](tests/Pickle.Steps/SeasonNoticeSteps.cs) read the letter stack. The two-colony save now keeps its letters, and the reload check requires the same two letters with no repeat. A new scenario starts a colony at 53393 three in-game hours before its crossing and lets the game run at Ultrafast through it. It requires exactly one letter with the expected text, type, label and target, and that letter is still there two hours later.

**Evidence.** Release builds clean, 3,570 pure checks. Windowed 1280×820, same dependencies as the Anomaly follow-up. `season-notices` on Core `4mmu4kly`, Odyssey `byu12qgm` and all DLCs `5mvu8hs9` passed the two-colony, both-hemisphere and Windy scenarios (Core skips Windy as expected). The play-through scenario first timed out at 420 s while waiting half a day before the crossing. It was shortened and passed on Core `8pn3sywf` (14%), Odyssey `pqaizylw` and all DLCs `fi3u6ian` (15%), each after about 7,770 played ticks. The earlier message version had also passed on Core, `u_8kahfj`. The save holding the two letters loaded without Local Weather and round-tripped after 3,000 ticks, `ybarx4ln`. Screenshots of the letter are in those reports. Logs: [letters.log](.local/guard/letters.log), [letters-live.log](.local/guard/letters-live.log). Skipped Terrain, settings, matrices and settlement parity, since that code did not change. No Windows run, no physical click on the letter, no translation beyond English.

**Open for 12c.** Most sites never reach the five-point threshold, and the owner noted that finding one by hand is impractical. The Weather tab should show whether a site has a distinct wet and dry season.

### Task 12c · Weather tab · 16 December 2026 · Codex

The owner requested step 3. At c7a1595, local and remote main matched, no open PRs or Actions runs were listed. Tasks 01–08 passed, 09 accepted with the whole-tick profiling caveat, both deferred tests passed, 12a and 12b accepted. The letter change passed its Mac checks. Steps 4–6 remain on hold.

[WeatherTab](src/UI/WeatherTab.cs) uses [1.7 XML](Mod/1.7/Patches/WeatherTab.xml) to follow Terrain on layers and world objects. Include that Patches folder in future stages. The existing Terrain line opens it. Terrain stays the default. One pin lasts within the world, with no save data. Both sites use TileRain and the same quadrum text and five-point comparison as the tooltip and letters. Bars show the share of all time spent raining. Local season names follow the game's latitude rules. The setting controls both tabs' weather previews. No gameplay, API or weather model changes.

Mac, same dependencies as the Anomaly follow-up. Windowed profiles, seed 5122, normal 30% world `local-weather-parity-beta`, Balanced. Used the .NET 10 host from DEVELOPMENT.md with `build src/LocalWeather.csproj -c Release`, `build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore` (clean) and `run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release --no-restore` ([3,570 passed](.local/guard/weather-tab-pure.log)). After a Core development pass, ran `zsh .local/guard/run.sh core/weather-tab all/weather-tab embark/weather-tab embark/terrain-weather-line core/terrain-weather-line core/season-notices`.

- [Weather scenario](Mod/Pickle/Features/weather-tab.feature) passed before landing and in play on [Core](.local/guard/pickle/pickle-f3l42251), [all DLC](.local/guard/pickle/pickle-ju1l2ta6) and [Rim Embark](.local/guard/pickle/pickle-lyjwd2l_). Reviewed comparison screenshots at 100%, 125% and 150%. Core sites near 7.2°N 18.7°W and 17.5°N 21.8°W both averaged 18%, only the latter had distinct halves (22% and 14%). [Terrain with Rim Embark](.local/guard/pickle/pickle-zigsj1tr) and [Core Terrain](.local/guard/pickle/pickle-na6h89oz) passed.
- [Core letters](.local/guard/pickle/pickle-l9ci0ldm) passed all three applicable scenarios. Both hemispheres, neutral and uncertain labels checked. One wet letter after 7,777 ticks showed 22% versus 14%. The Windy case requires Odyssey. Across six runs, eight passed, one expected skip, no flakes, all exits zero. Logs included the deliberate unknown odds patch, Steam initialization and shutdown allocation warnings and a vanilla AncientExostriderRemains placement warning. No unexpected Local Weather errors.
- Checks use the open and pin handlers directly. Physical clicks, Windows, translations and the full release matrix remain unverified. Skipped unrelated gameplay, survival, settlement, profiling, balance, removal and compatibility runs for this UI change. Next action is owner review of the tab and comparison.

### Task 12c.1 · Climograph

On 16 December 2026 the owner approved proceeding from 12c at e054611. No open PRs or listed Actions runs. The prior Windows and physical click coverage gaps carry forward. Scope is the Weather tab, read-only temperature sampling, English labels, Pickle checks, plan and changelog.

- Plot the four quadrums in calendar order. Blue bars use typical percentage of time raining on the right axis. Leave unreliable estimates blank and explain missing data.
- Plot average daytime temperature in orange and nighttime temperature in light blue. Use the game's temperature unit on the left axis and mark freezing. Include the active day–night adjustment once. Document how the averages are calculated.
- Keep wet and dry season information above the chart and detailed values below. Share both axis ranges across pinned comparisons. Cache samples and refresh on settings and world changes.
- Check a warm and a freezing site, temperature units, adjustment on/off, missing rain, and comparison before and after landing at 100%, 125% and 150%. Review screenshots. No gameplay changes. Wind, storms, filters and release stay on hold.

**12c.1 handoff · 16 December 2026 · Codex.** Pushed 12c and the plan through 2b57749 before implementation. [Climograph](src/UI/Climograph.cs) samples the midpoint of each local hour over a year. Day is 06:00–18:00 and night is the remaining hours. Means include seasonal temperature and the already adjusted solar offset, or the biome's fixed outdoor temperature. Daily noise and events are excluded. These are averages, not frost predictions. [WeatherTab](src/UI/WeatherTab.cs) caches both sites, shares the axes and retains detail below the graph. Missing rain gets a question mark. English XML supplies the legend and explanation.

Same Mac, dependencies, profiles and fixtures as 12c, including cold tile 51814. .NET 10 `build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore` rebuilt both assemblies cleanly. `run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release --no-build` [3,570 passed](.local/guard/chart-pure.log). After Core development run 0ehxegtt, enlarged the labels. Final windowed `zsh .local/guard/run.sh core/weather-tab all/weather-tab embark/weather-tab` passed [Core](.local/guard/pickle/pickle-4r2ag37p), [all DLC](.local/guard/pickle/pickle-le0bv12l) and [Rim Embark](.local/guard/pickle/pickle-prea5iul), three passes, zero skips or flakes, exits zero. Only Steam, shutdown allocation and vanilla scatter warnings. [Steps](tests/Pickle.Steps/WeatherTabSteps.cs) cover swing on/off, shared scale, missing rain and comparison before and after landing. Reviewed screenshots at 100% and 150% in Celsius and 125% in Fahrenheit. The cold site's uncertain Decembary retained both temperatures.

No Windows, Kelvin or physical click check. Details scroll when space runs out. Skipped Terrain, notices, simulation, settlement, profiling, saves and full release matrix because only chart sampling and UI changed. Next action is owner review of 12c.1 before wind.

**12c.1 legend follow-up · 16 December 2026 · Codex.** In [Climograph](src/UI/Climograph.cs), rain bars and the square legend key share 55% opacity. Temperature lines use round points and the legend uses larger dots centered on short lines. The existing automatic width and fixed height remain. No calculations changed.

.NET 10 `build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore` built both assemblies without warnings. Same windowed Mac fixtures and seed as above. `zsh .local/guard/run.sh core/weather-tab all/weather-tab embark/weather-tab` passed all three before and after landing, no skips or flakes, exits zero. Reviewed [Core 100%](.local/guard/pickle/pickle-yavl9v65), [Rim Embark 125%](.local/guard/pickle/pickle-oo4pn9ln) and [all DLC 150%](.local/guard/pickle/pickle-jpf2whf1) screenshots. Same Steam, shutdown and scatter warnings. Skipped pure, gameplay, save and release matrices for drawing-only changes. Windows still unverified. Next action is owner review.

**Accepted 16 December 2026 at `f8acefa`.** The owner declared the Weather tab finished, covering 12c, 12c.1 and the legend follow-up. Carried forward as open coverage gaps, not blockers: no Windows run of the Weather tab, rain numbers or season letters; no physical clicks on the tab, pin or letters; no Kelvin check; translations beyond English; the full release matrix; the unexplained Odyssey WorldPawnsTick failure from 12b part 2; and the inconclusive whole-tick 1% profiling test from Task 09. Tasks 10–11, filter support and the release stay on hold until the owner approves the next step.

### Addendum — landing forecast proposal, 14 December 2026

**Status: proposal by Claude. The owner likes the direction and wants a second and third opinion from Codex and Antigravity before deciding. Do not build it yet.**

#### A. The problem

The owner tried the hidden build on Windows. On the landing screen our contribution is a few rows in the Terrain tab, and the numbers mean little to someone who does not follow geography or weather. Choosing a landing site is when this mod is worth the most. If players cannot read the local weather then, they land blind and wait to see what comes, as in the base game.

**Goal:** a player with no climate knowledge can look at two sites and say how their weather will differ and what that means for a colony.

Design input from the owner, in the repository root and untracked: `steam_workshop_presentation_media_proposal.md` (§2 is the in-game part) and `Gemini_Generated_Image_v9hx23v9hx23v9hx.jpeg`.

#### B. Task 12 — Forecast tab

1. **A Forecast tab** beside Terrain and Planet. It opens by default on the landing screen. The game currently opens Terrain there, in `WorldInterface.Reset`.
2. **One line in plain words**, such as “Wet summers, dry winters, foggy coast.”
3. **A year chart** with expected rainy days per quadrum, and typical day highs and night lows.
4. **Up to four cards** saying what it means for the colony, such as “Dry winters: fires are less likely to be rained out.” Show only effects that are enabled and apply to the tile.
5. **No raw factors.** Turn developer diagnostics off by default. They default to on and add about 17 rows whenever developer mode is on. Decide how existing settings files should be treated.

**Rainy days** come from the game's own weather odds and durations for the tile, with our factors applied. The live method needs a loaded map, so this needs a separate read-only calculation, checked against the weather matrix results. This is the main technical risk. Calculate once per selected tile and settings change, never every frame.

#### C. Changes needed to the mockup

| Mockup | Problem | Use instead |
|---|---|---|
| Rain in millimetres per month | The game does not simulate it | Expected rainy days |
| Heavier storms, frequent lightning | The mod does not change storms | Leave out until Task 11 |
| Crops watered by rain | Rain does not water crops in the base game | Leave out |
| Morning fog, “+21%” | Our fog has no time of day, and 21% is a change in odds | “Fog is more common here” |
| Climate codes such as “Cwa”, “upwelling”, “monsoon share” | Specialist terms | Everyday words |

#### D. Suggested order

1. **Task 12**, with the rain, fog and temperature effects that already exist.
2. **Task 10, wind**, adding to the forecast.
3. **Task 11, storms**, adding to the forecast.
4. **Release** with a new package and the licence steps in §9.

Forecast first, because wind and storms would otherwise be two more features players cannot see. The two automated tests left from Task 09 can run alongside it: opening weather on caravan maps, and live weather changes with lightning.

#### E. Suggested acceptance checks

- Rainy days agree with the weather matrix for the six test sites, within a tolerance set before measuring.
- The tab matches live behavior in every preset, hides in API only, and never describes a disabled effect.
- It stays readable at 100%, 125% and 150% UI scale, with and without Location Matters, before landing and during play.
- The owner can compare two sites and describe the difference without help.

#### F. Questions for Codex and Antigravity

1. Is Forecast, then wind, then storms the right order? If not, what should change?
2. Can rainy days be predicted reliably for a tile without a map? Consider weather durations, the non-repeat rule, temperature limits, tile mutators, the early-game weather limit and other mods. How should uncertainty be shown?
3. Is a separate tab that opens by default the best place, or would players be better served by something always visible or a map overlay?
4. Should it use four quadrums or twelve shorter periods?
5. Does anything in the text or mockup still promise more than the mod does?
6. What is missing that would help a player choose between two sites?

**How to respond:** read this addendum, the two design files and the current UI code in `src/UI` and `src/Patches`. Add your own dated section below and leave the text above unchanged. Give a verdict, answers to the questions, and anything you disagree with, with evidence. Review only, no code. Work one at a time, because the checkout is shared, and commit only your section to this plan. The owner decides after both reviews.

### Landing forecast review · 14 December 2026 · Codex

**Verdict — go ahead with changes.** As a Planetsmith player I already know how wet the forest is and how long I can grow outdoors. I installed Local Weather to feel the difference once I land. When two forests look equally good, I want to know which one gets long breaks between rains and whether I should get heat indoors before the first cold nights. “Forecast” makes me expect tomorrow’s weather. I’d call this **Local weather** and label the chart **A typical year**.

#### Answers to §F

1. **Order.** Do the landing summary and seasonal view first, then wind, then storms. Keep the two outstanding Task 09 tests moving alongside them. Treat numerical rain estimates as a separate experiment. A useful comparison can ship without them, and any later change to storm duration would require recalibration. Keep the owner’s release hold.

2. **Rainy days.** A long-run estimate is plausible for supported tiles. I would leave day counts out of the first version. Six hours of rain on each of four days and one continuous wet day can give the same bar for rainy time. A player planning outdoor work cares about the difference.

   In RimWorld 1.7.5028 rev893, `WeatherDecider` excludes a non-repeatable current weather, checks **current outdoor temperature**, applies biome weights, rainfall curves, conditions and tile mutators, then Local Weather scales positive weights. Competing weathers matter. Durations are drawn separately and can be cut to a quarter when temperatures leave range. New games start clear where allowed. The first eight days exclude candidates with favorability below 2. Forced weather, rain blocks and other mods can change the outcome.

   Start with “Rain is more likely in the warmer part of the year.” For numbers, model successive choices and durations across local days without touching game RNG. Label rounded estimates “Typical time in rain after the first eight days. Individual years vary.” Fall back to words for unknown weather rules or mutators, and omit even those if eligibility is uncertain. Cache by world, layer, tile and effective settings, including Custom.

   **Change §E.** [ElapsedWeatherMatrix](tests/ReleaseChecks/ElapsedWeatherMatrix.cs) starts at day 10 and counts time in three rain definitions by warm and cool **half-year**. Its separate rain-rate integral also cannot tell us how many dates saw rain. Collect matching quadrum totals across seeds for all six sites, set tolerances in advance and check fresh seeds. If keeping “days with rain”, define a wet day and count distinct local dates. Test opening days separately.

3. **Placement.** Keep Terrain open. I’m still checking rocks, growing period and roads. Put one visible, clickable weather line near the biome name, above the long description, and let me keep the detail tab open across tile clicks. Skip another overlay. `WorldInterface.Reset` does select Terrain during game setup. `WorldInspectPane.CurTabs` distinguishes layer tabs from selected objects’ tabs. Respect that distinction and hide the addition with preview off or in API only. Terrain scrolls at a nominal 440 × 540. The [existing checks](docs/TEST_RESULTS.md) show rows reachable by scrolling and Location Matters at 100% and 125%. They establish no guaranteed space at 150%.

4. **Four named quadrums.** Sample more finely underneath. Show local seasons where meaningful, with no fixed “Jugust = summer” or invented winter in permanent summer. Highlight the starting period when known. Keep the mockup’s day/night band and add a freezing line in the player’s units. A quadrum average can hide a cold start.

5. **Promises.** Drop the wildfire prediction, frost guarantee and compulsory four cards. I’d keep “Longer gaps between rains are possible” and “Nights can still dip below freezing” where supported. Explain what changes on this tile compared with Planetsmith alone. A neutral modifier proves neither “Clear Air” nor steady rain. Distinguish “Little local change” from “Climate data unavailable.”

6. **Most useful change — pin one site for comparison.** Keep its name and weather line beside the next selection, with the same dates and scale. Try the two rainforest tiles **53393 and 39151** without coaching. Their annual rainfall differs by just 0.014 mm. In the [2.2.0 rerun](docs/TEST_RESULTS.md#planetsmith-220-rerun--14-december-2026), Balanced increased the warm–cool gap in rainy time by 8.62 percentage points on the first and left the control unchanged. Can a player pick the more seasonal forest and explain why, without thinking it gets more rain overall?

#### Other corrections from the source review

- **The current problem is visibility.** Planetsmith 2.2.0 (`1ca627b`, `TileClimateReadout`) already describes climate, wind and monsoon on Terrain. [TileWeatherReadout](src/UI/TileWeatherReadout.cs) already adds plain seasonal and fog traits plus a temperature comparison. [TileClimateInspector](src/Patches/TileClimateInspector.cs) gates the raw rows behind both developer mode and diagnostics. Turning diagnostics off alone changes nothing for ordinary players. Default them off on new installs and resets, preserve saved choices and decouple diagnostics from preset matching and switching. [Settings](src/Settings/LocalWeatherSettings.cs) force-save the old default, so a stored true cannot prove deliberate opt-in.
- **Storm selection already changes.** [KnownWeather](src/Game/WeatherOdds.cs) includes RainyThunderstorm alongside Rain and FoggyRain. Storm intensity and lightning frequency within a storm are separate claims. The proposed fire card also overlooks the default large-fire bypass and the game’s 15× weight for eligible wet weather during large fires. The mockup’s morning fog and natural crop watering have no basis in these patches. The irrigation evidence is for DBH with irrigation enabled.
- **A smaller daily swing can still mean freezing nights.** Planetsmith patches seasonal amplitude. [Local Weather](src/Patches/TemperatureSwingPatch.cs) scales the solar offset. The media proposal’s mean ± 7 °C times the factor describes the solar contribution around that mean. `TileTemperaturesComp` also includes daily variation and map conditions. The 2.2.0 interior trial recorded 36 autumn cold losses on Balanced versus 22 in each control. An unchanged growing-period label cannot promise unchanged harvests.

Review only. I checked the local sources, installed Core weather definitions, decompile and recorded results. No game or Pickle runs. Task 12 remains proposed pending the owner’s decision.

### Landing forecast review · 14 December 2026 · Antigravity

#### Verdict

**Go ahead with changes.**

The core problem is real, and solving landing-site readability before adding wind and storms is the right move. As an ordinary RimWorld player installing *Planetsmith Local Weather* as an addon to *Planetsmith*, you expect two things on the landing screen: first, immediate proof that the addon is alive and doing something meaningful on this planet; second, a clear, jargon-free answer to *"what will daily life actually feel like here compared to another tile?"* Right now, players get neither—either our two plain-English lines are buried below Planetsmith's own climate rows in the `Terrain` scroll pane, or (if dev mode is on) they are drowned in 17 raw diagnostic rows.

Before building Task 12, however, several parts of the proposal need to change: **do not replace `Terrain` as the default landing tab**, decouple `Diagnostics` from presets and turn it off by default immediately, reframe "rainy days" honestly around RimWorld's weather duration and year-to-year variance (and its mod-patch limits), fix the remaining overpromises and hemisphere bugs in the mockup and media spec, and account for `WorldInspectPane` tab ownership and 150% UI scale clamping.

#### Answers to §F

1. **Is Forecast, then wind, then storms the right order?**
   **Yes, with two guardrails.** Adding wind (Task 10) and storms (Task 11) before players can read what the mod already does would pile two more invisible mechanics onto an invisible base. However:
   - **Fix `Diagnostics` default and Terrain-row placement first** (a tiny, low-risk cleanup that improves the landing screen immediately).
   - **Keep Task 12's forecast model and card layout modular**, because Task 11 (storm redistribution and persistence) directly touches weather weights and potentially weather durations/transitions. Don't build a brittle, hardcoded 4-card UI or a complex mapless simulator that Task 11 will have to rewrite; keep the read-only estimator as a clean pure calculation in `src/Climate` that accepts weights + mean durations, and let cards grow naturally when wind and storms land.
   - Running the two leftover Task 09 automated tests (caravan map opening weather and live weather transitions with lightning) alongside Task 12 makes sense.

2. **Can rainy days be predicted reliably for a tile without a map? How should uncertainty be shown?**
   **Partly—accurately for Core/Odyssey long-run averages, NOT reliably for single years or third-party weather mods.**
   - **What works cleanly without a `Map`:** Checking decompiled `RimWorld.WeatherDecider.CurrentWeatherCommonality` and `Weathers.xml`, the game's core selection is a semi-Markov chain: only `Clear` (plus Odyssey `Windy`, `Underground`, `Orbit`) has `repeatable = true`, while `Rain`, `FoggyRain`, `RainyThunderstorm`, `DryThunderstorm`, `Fog`, and snow all have `repeatable = false` and different `durationRange` means (`88,000` ticks = `1.47` days default vs. `27,500` ticks = `0.46` days for thunderstorms and `60,000` ticks = `1.0` day for Odyssey `TorrentialRain`). For any constant-eligibility slice, the stationary state distribution has an exact closed form ($\pi_i \propto w_i(W - w_i)$ for non-repeatable weathers, $\pi_i \propto w_i W$ for repeatable ones), weighted by mean duration $\bar{D}_i$—which reproduces `weather_sanity.py`'s `15.27%` baseline to `15.25%` with zero Monte Carlo noise or allocations. Moreover, `TileMutatorWorker.MutateWeatherCommonalityFor(WeatherDef, PlanetTile, ref float)` does **not** require a `Map`, so Odyssey's `FoggyMutator`, `SunnyMutator`, `WetClimate`, and `WindyMutator` (`+10` commonality offset) can be evaluated directly on a tile.
   - **What still breaks or introduces error without a `Map`:**
     - **Third-party Harmony patches on `CurrentWeatherCommonality(WeatherDef)`** cannot run without a `Map`, so modded weather-odds hooks are invisible to a mapless estimator.
     - **Mutator `additionalGameConditions`** (e.g., `WindyGameCondition` on `WindyMutator`, or custom mods' map conditions implementing `WeatherCommonalityFactor(weather, map)`) need a `Map`.
     - **Freeze/thaw transitions near `0 °C`:** `Rain` requires `0~100 °C` and snow requires `-999~-0.5 °C`, `TileTemperaturesComp.OffsetFromDailyRandomVariation` adds Perlin swings (`±7 °C` scale) on top of the diurnal cycle, and `WeatherDeciderTick` cuts remaining weather duration to `25%` when outdoor temperature leaves `curWeather.temperatureRange`. A predictor must integrate over the temperature distribution near freezing (not assume `monthlyMean <= 0 °C` means zero rain).
     - **Day 0–7 early-game rule:** `WeatherDecider` blocks `favorability < 2` (`RainyThunderstorm`, `DryThunderstorm`, `ToxRain`) for the first 8 days after settling (`DaysPassedSinceSettle < 8`), and starts with `10,000` ticks of `Clear`—a small downward bias in the first quadrum only.
     - **Single-year variance and unit confusion:** In `docs/TEST_RESULTS.md`, even unmodded tropical tiles swung from `+4.92` to `−6.44` percentage points between summer and winter across seeds, and a single rainstorm averages `1.47` days (straddling 2–3 calendar days). Labeling `"3.2 rainy days"` as a hard promise will feel wrong when a player gets 0 rain or 7 days of rain in Year 1.
   - **How to show uncertainty:** Present it as **typical wet time** (e.g., `"~3 days of rain (typical)"` or `"Typical rainy time per quadrum"` with a short muted footer/tooltip: *"Long-term average from base weather odds. Individual years vary, and fires, droughts, quests, or other weather mods can shift actual weather."*). If another mod patches `CurrentWeatherCommonality` (detectable via Harmony patch info!), note that the estimate reflects vanilla + Local Weather odds only.

3. **Is a separate tab that opens by default the best place, or would players be better served by something always visible or a map overlay?**
   **Separate tab YES; opening it by default NO; separate map overlay NO (for now).**
   - **Why NOT open by default over `Terrain`:** On `Page_SelectStartingSite`, every RimWorld player's first checks on each tile click are **growing period, stone types, hilliness, rivers/roads, Odyssey landmarks/mutators, and biome description**—all of which live in `WITab_Terrain`. Hijacking `WorldInterface.Reset` to open Forecast instead of Terrain breaks years of RimWorld muscle memory and forces players to click back to Terrain on every new game (and risks clashing with `Page_SelectStartingSite`'s tutorial flow).
   - **Why NOT the always-visible bottom-left inspect box (`WorldInspectPane`):** `WorldInspectPane.TileInspectString` already packs up to 7 lines (lat/long, hilliness, road, movement difficulty, AvgTemp, Biotech pollution, Odyssey mutators) into `165 px` height—there is no safe room for charts or multi-line weather copy there.
   - **Why NOT a new map overlay right now:** Planetsmith 2.2.0 already provides 13 map modes (`PlanetsmithMapModeBar`) covering Monsoon, Coastal currents, Distance from sea, Effective moisture, Köppen zones, Rainfall, Temperature, and Wind. A competing Local Weather map-mode button would clutter the world screen. (If a "Local Weather intensity" overlay is ever wanted later, coordinate it with Planetsmith rather than adding a rival bar.)
   - **Best placement:** Keep `WITab_Terrain` as the default open tab, **lift our compact 1-line plain-English weather summary above the scroll fold in `WITab_Terrain`** (before Planetsmith's 5–8 detailed climate rows, with a small inline button/link to jump to the full tab), and provide the dedicated **`Weather`** (or `Forecast`) tab beside `Terrain` and `Planet`. Once a player clicks the `Weather` tab, RimWorld's `WorldInspectPane.OpenTabType` keeps it open as they click tile to tile comparing sites! (Also: prefer **`Weather`** over `Climate` as the tab label—Planetsmith owns *climate*, Local Weather owns *weather*, and `Weather` fits RimWorld's fixed `72 px` `InspectPaneUtility.TabWidth` better than `Forecast`, especially in translations.)

4. **Should it use four quadrums or twelve shorter periods?**
   **Hybrid: 4 quadrum bars for rain, with a 12-twelfth curve for temperature.**
   - RimWorld does **not** have 12 months—it has **4 named quadrums** (`Aprimay`, `Jugust`, `Septober`, `Decembary`, 15 days each), split into **12 twelfths** (5 days each).
   - For **rain**, a single `Rain` weather averages `1.47` days (`0.27–2.67` days). Over a 5-day twelfth, expected rain is `0.3–1.2` days—fractional noise that doesn't read well in 12 skinny bars inside a `~420 px` IMGUI pane at 125–150% UI scale. **4 quadrum bars** give legible, human-scale numbers (e.g., `~3.5 days` vs `~1.5 days` out of 15) and match how players plan RimWorld seasons.
   - For **temperature**, plotting the **12 twelfth points** (`GenTemperature.AverageTemperatureAtTileForTwelfth` ± typical diurnal swing) smoothly across the same 4 quadrum columns preserves 5-day frost-timing accuracy (so players see *when* within Septober or Aprimay overnight lows cross `0 °C` or `−10 °C`) without crowding the x-axis. Always label the seasons dynamically via `SeasonUtility.GetReportedSeason` for the tile's latitude—never hardcode `Jugust = Summer`!

5. **Does anything in the text or mockup still promise more than the mod does?**
   **Yes—several claims in the mockup, in `steam_workshop_presentation_media_proposal.md` (§2 and §3), and one in the addendum itself still overpromise or contradict RimWorld's actual rules:**
   - **Addendum §B.4 (`"Dry winters: fires are less likely to be rained out"`):** Half-true and easily misread. `LocalWeatherSettings.ProtectLargeFires` defaults to `true` (`WeatherOdds.cs:123`), so as soon as `map.fireWatcher.LargeFireDangerPresent` triggers RimWorld's `15×` fire-rain boost, Local Weather steps aside (`FactorReason.LargeFire`, factor `1.0`). Dry winters do bring longer rain-free stretches where small/medium fires aren't put out by ambient rain, so phrase it accurately (e.g., *"Longer dry stretches between rains; large blazes still trigger emergency rain"* when protection is on).
   - **Mockup (`Gemini_Generated_Image`):** Still claims **"Winter sowing"** (nonsensical—winter isn't a sowing season and Local Weather never changes growing periods), **"Parched brush"** (no flammability/vegetation drying exists), **"No extreme winter frost due to marine buffering"** (under Balanced, coastal buffering moves night lows by at most `+1.05 °C` and cannot prevent cold snaps or winter frost), **"91.9% Summer Monsoon"** (reads as 92% of annual rain falling in summer, whereas Balanced shifts high-monsoon sites to roughly `1.5–1.9×` summer-to-winter rainy time), **"RimWorld Months 1–12"** with Northern-Hemisphere-only season labels, and **"Reduced long-range sight"** (vanilla `Fog` has `accuracyMultiplier = 0.5` and `maxRangeCap = -1`; only Odyssey's `BlindFog`, which we leave untouched, caps range).
   - **`steam_workshop_presentation_media_proposal.md` §2 & §3:**
     - Still contains **"Frequent storms & downpours"**, **"natural watering"**, and **"drought-hardy crops advised"** (§2 lines 86, 88)—none of which exist in vanilla RimWorld or Local Weather.
     - Claims **"Ice Blue: Freezing month (`monthlyMean <= 0 °C`, where vanilla RimWorld uses snow and rain odds stay neutral)"** (§2 line 72)—factually wrong. Because `Rain` works at `>= 0 °C` and daytime highs + Perlin variation push afternoons above `0 °C` even when `monthlyMean` is `0 °C` to `−4 °C`, rain still occurs and is modified in freezing-mean shoulder months (confirmed by `docs/TEST_RESULTS.md` mixed site `94487`).
     - Claims **"Fog ... shifting mood"** (§3 line 114)—factually wrong. In Core `Weathers.xml`, `Fog` has **no `weatherThought`** (`SoakingWet` is on `Rain`, `FoggyRain`, and `RainyThunderstorm`, not `Fog`). Meanwhile, it misses a huge real RimWorld effect of `Fog`: **`windSpeedFactor = 0.5`** (halving wind turbine power!).
     - Calls Balanced coastal fog **"far more often"** (§3 line 114)—overstated for `+25%` max weight (`+22.2` hours over 5 years, or `~+4.4` hours/year at cold coast `10428` in `docs/TEST_RESULTS.md`).
     - Labels `monthlyMean ± 7 × dayNightFactor` as **"Daytime High / Nighttime Low"** without calling them *"typical"*—omitting `TileTemperaturesComp.OffsetFromDailyRandomVariation` (`±7 °C` Perlin scale), which causes real days/nights to swing several degrees beyond the curve.

6. **What is missing that would help a player choose between two sites?**
   - **Side-by-side site comparison (pin a candidate tile):** Clicking Tile A, memorizing it, clicking Tile B, and clicking back is the biggest friction in RimWorld site selection.
   - **Explicit "what Local Weather changes here" contrast (including neutral tiles):** Ordinary players installing this as an addon want to know whether a tile actually *has* distinctive local weather or is near-normal. Currently, neutral tiles show silence, making players wonder if the mod is broken. Showing a clear neutral line (*"Near-normal weather here—try a monsoon coast, cold current, or dry interior for stronger local effects"*) and an unobtrusive active-preset badge (`Preset: Balanced`—since Balanced's `±1.05 °C` swing is subtle and many players won't realize `Realistic`/`Extreme` exist) directly answers that expectation.
   - **Real RimWorld colony mechanics instead of generic weather flavor:**
     - **Overnight frost vs. vanilla's Growing Period:** Vanilla's `Outdoor growing period` (`Zone_Growing.GrowingQuadrumsDescription`) uses monthly averages (`≥ 6 °C`) only. Flagging when typical overnight lows (including our diurnal swing) dip near `0 °C` or `−10 °C` (crop death, as seen in R3b's +14 autumn crop losses on interior tile `43654`) gives players actionable farming intel vanilla hides.
     - **Wind turbine & combat impacts:** `Fog` cuts both ranged accuracy (`0.5×`) and wind power (`0.5×`); `Rain` boosts wind power (`1.5×`) while adding `Soaking wet` (`−3` mood) and `0.8×` accuracy / `0.9×` move speed.
     - **Snow vs. rain months:** Clearly show when precipitation falls as snow (left untouched by Local Weather).
   - **Temperature unit support (`Prefs.TemperatureMode`):** Respect Celsius, Fahrenheit, and Kelvin everywhere (`ToStringTemperature` / `ToStringTemperatureOffset`), not hardcoded `°C`.
   - **Hemisphere, equatorial/polar, and non-land tile handling:** Use `SeasonUtility` for local seasons on Southern Hemisphere and permanent-summer/winter tiles, and handle ocean/impassable/Orbit tiles gracefully without unexpectedly collapsing the tab pane (`InspectPaneUtility.UpdateTabs` closes the open tab whenever `IsVisible` flips to `false`).

#### Disagreements and technical corrections (with evidence)

1. **§A misdiagnoses why the current Terrain tab reads poorly:**
   - **Proposal claim:** *"On the landing screen our contribution is a few rows in the Terrain tab, and the numbers mean little to someone who does not follow geography or weather."*
   - **Evidence:** In non-dev mode (`Prefs.DevMode == false`), `src/UI/TileWeatherReadout.cs` shows **zero raw climate numbers**—only up to two plain-English rows (`Local weather: Summer rains, drier winters · Coastal fog` and `Day–night difference: 12°C (usually 14°C)`). The specialist numbers on `WITab_Terrain` come from (a) **Planetsmith 2.2.0's `TileClimateReadout`** (`Patch_WITab_Terrain_ListTemperatureDetails`), which inserts up to 8 climate rows (`Climate zone` Köppen code, `Waterlogging`, `Effective moisture`, `Distance from sea`, `Prevailing wind`, `Monsoon rain`, `Rain shadow`, `Coast`) right above our `after = ["aspctt.planetsmith"]` postfix—pushing our 2 rows below the scroll fold—and (b) our own **`LocalWeatherSettings.Diagnostics = true` default**, which dumps **17 label rows** (`TileClimateInspector.cs:53–81`) whenever dev mode is on.
2. **`Diagnostics` is coupled to presets in `LocalWeatherSettings.cs`:**
   - **Evidence:** `LocalWeatherSettings.cs:28` defaults `Diagnostics = true`, `ApplyPreset` (line 111) forces `Diagnostics = true` for every non-`ApiOnly` preset, the `Preset` getter (line 44) checks `Diagnostics == enabled` (so unchecking `Diagnostics` silently flips the player to `Custom`!), and `WeatherSettingsWindow.cs:91` (`ResetDisplay`) resets `Diagnostics = true`. Turning `Diagnostics` off by default also requires **decoupling `Diagnostics` from `Preset` / `ApplyPreset`** and adding a one-time settings migration (or version field) so existing saved files don't keep `<diagnostics>True</diagnostics>` stuck on.
3. **Tab registration needs BOTH `PlanetLayerDef` and `WorldObjectDef` (or `WorldInspectPane.CurTabs`):**
   - **Evidence:** Decompiled `RimWorld.Planet.WorldInspectPane.CurTabs` (lines 73–87) returns `PlanetLayer.Selected.Def.Tabs` (`Core/Defs/PlanetLayerDefs/PlanetLayers.xml`) only when `NumSelectedObjects == 0 && SelectedTile.Valid`. When a Settlement or other `WorldObject` is selected (`NumSelectedObjects == 1`, the normal case when clicking your own colony during play), `CurTabs` returns `SingleSelectedObject.GetInspectTabs()` (`Core/Defs/WorldObjectDefs/WorldObjects.xml` `StaticWorldObjectBase`). Registering only on `PlanetLayerDefOf.Surface` will fail acceptance check §E (*"before landing and during play"*) whenever a settlement is selected.
4. **Fixed `440 × 450 px` tab geometry collides with `PlanetsmithMapModeBar` and clips off-screen at 150% UI scale:**
   - **Evidence:** `Verse.InspectTabBase.TabRect` positions tabs at `x = 0, y = PaneTopY - 30f - size.y`, where `PaneTopY = UI.screenHeight - 165f` (landing) or `- 200f` (playing). Meanwhile, Planetsmith 2.2.0's `PlanetsmithMapModeBar.OnGUI()` draws its Map modes button at `x = 10, y = 200..252` (`w = 172`) and its legend at `x = 10, y = 258..UI.screenHeight - 60` (`w = 300`). At `1920×1080` and 150% UI scale (`UI.screenHeight = 720`), `PaneTopY - 30` is `525 px` (landing) / `490 px` (playing), so a `450 px` tab sits at `y = 75`/`40` and covers the Map modes button; on a `1280×820` logical window at 150% scale (`UI.screenHeight = 547`), `PaneTopY - 30 = 352 px`, pushing the tab's title and close button off the top of the screen. The new `WITab` **must** clamp `size.y` dynamically in `UpdateSize()` to fit inside `PaneTopY - 30f` with a scroll fallback, and §E should test with Planetsmith's map-mode legend open as well as Location Matters.
5. **Balanced's `±1.05 °C` temperature swing is visually tiny on a full-year chart:**
   - **Evidence:** Under `Balanced` (`0.85×–1.15×`), afternoon highs and overnight lows move by at most `1.05 °C` relative to vanilla's `±7 °C` (`12 °C` vs `14 °C` vs `16 °C`), which is only 2–3 pixels on a `40–50 °C` y-axis. The chart's temperature band is still genuinely valuable for showing **absolute highs/lows and frost/heat crossings** (which vanilla's Terrain tab hides), and scales up nicely under `Realistic` and `Extreme`, but the UI copy must not oversell a `1 °C` Balanced shift as a dramatic climate change.

#### The one change that would help players most

**Add a one-click "Pin to compare" toggle inside the `Weather` tab.**

The stated goal is letting an ordinary player compare two landing sites and understand how colony life will differ between them. Without pinning, RimWorld forces players to click Site A, memorize its chart and cards, click Site B, and bounce back and forth—turning comparison into mental arithmetic. Letting the player pin one candidate site and rendering the currently selected tile alongside a faint ghost comparison (e.g., pinned site's rain bars/temp band or compact inline deltas like `"+1.5 rainy days in summer · −2 °C colder nights vs. pinned site"`) makes the mod's value unmistakable in two clicks and directly delivers on what players actually do while choosing a landing site.

### Landing forecast · three reviews compared · 14 December 2026 · Claude

**Status: the owner has settled the direction (see H). Steps 1 and 2 are approved to build (see I). The rest is not approved yet.** Review and code reading only, with no game runs.

#### A. Three kinds of player · from the owner

| Player | How they land | What the mod must do for them |
|---|---|---|
| **Takes any tile** | Every site is a fun challenge | The weather itself is the game. It must be noticeable and understandable during play. |
| **Compares a few** (probably most players, in the owner's view) | Reads the terrain info for several sites | Say in plain words how two sites differ. |
| **Filters the planet** (the owner plays this way) | Uses Prepare Landing or a similar mod to find the best tile | Let those tools search by our weather. |

The original proposal served only the second group.

#### B. What all reviews agree on

- Make the weather readable before adding wind and storms.
- Use four quadrums for rain, local seasons that follow latitude, and no codes or raw factors.
- Let the player pin one site and compare it with the next. Both reviewers rated this the most useful addition.
- Turn diagnostics off by default and separate them from presets. Today, switching diagnostics off turns the preset into Custom.

#### C. Corrections to my proposal

- **Do not open our tab by default.** Keep Terrain open, because players check stone, growing period and roads there. Put one plain weather line near the top of it, with a link to the full tab.
- **“The mod does not change storms” was wrong.** Rainy thunderstorms already shift with the seasons, alongside Rain and Foggy rain. Storm strength and lightning within a storm do not change.
- **The fire card was misleading.** Large fires still bring the game's emergency rain, because our protection is on by default. Say “Longer dry spells between rains are possible.”
- **Call the tab Weather.** “Forecast” suggests tomorrow's weather.

#### D. Rain numbers

**Owner decision, 14 December 2026:** show rain as a number, not only as “a lot” or “a little”. This replaces the earlier recommendation to start with words and bars alone.

**Show the share of time it rains in each quadrum**, for example “Raining about 22% of the time”. Add the day equivalent (“about 3 days' worth in a 15-day quadrum”) and the local comparison (drier or wetter than this site's yearly average).

**Desk check.** Antigravity's formula was compared with the saved 2.2.0 weather matrix for the tropical site, tile 53393 (200 seeds × 5 years per preset). The formula used Core's weather odds and mean durations, with 2,047 mm of annual rain.

| Preset | Calculated summer / winter half | Measured in the game | Largest gap |
|---|---|---|---|
| Local Weather absent | 18.5% / 18.5% | 18.1% / 18.5% | 0.3 points |
| Balanced | 22.2% / 14.0% | 22.1% / 13.9% | 0.1 points |
| Realistic | 23.0% / 12.8% | 23.0% / 12.5% | 0.3 points |
| Extreme | 24.6% / 10.0% | 24.8% / 9.6% | 0.4 points |

- **Limit of this check:** the saved rows do not include the tile's monsoon share, so 0.615 was fitted to Balanced. The absent, Realistic and Extreme rows are therefore the real test. One warm Core site is not enough for release.
- **Single quadrums vary widely.** A separate simulation at 18% gave an average of 2.8 days' worth of rain per quadrum, with the middle 80% of quadrums between 0.5 and 5.2. Say “typical”, and never present the number as a forecast.
- **Rainy time is not the number of rainy days.** At 18%, about 5 of 15 days saw some rain in that simulation. Do not call 2.8 days' worth “3 rainy days”.

**Before it ships**

1. Read the odds from the game and loaded mods, including Odyssey's extra weathers and map features. Do not hardcode Core's values.
2. Handle freezing sites, where the game blocks rain and allows snow. Label snow separately.
3. Check quadrum totals in the game against tolerances fixed in advance, on warm, dry, cold and southern sites, in Core and Odyssey.
4. Fall back to words wherever the number cannot be worked out reliably.

Fires, droughts, other events and the first eight days are not included, and the tooltip should say so.

#### E. Filter mods

**Owner decision, 14 December 2026:** support three filter mods, built in this order: Rim Embark, Landing Tile Filter, Prepare Landing. This sets the targets and their order. It is not approval to start building. **Changed 20 December 2026:** the first two are built, and Prepare Landing [waits for player requests](#filters-on-request).

**Audience.** Steam figures read on 14 December 2026, for mods tagged 1.7. Steam does not split subscribers by game version.

| Mod | Subscribers now | Ever subscribed | Average new per day since release |
|---|---|---|---|
| [Prepare Landing (Continued)](https://steamcommunity.com/sharedfiles/filedetails/?id=3221125358) | 34,017 | 65,363 | about 67 |
| [Landing Tile Filter](https://steamcommunity.com/sharedfiles/filedetails/?id=3745223377) | 29,674 | 52,478 | about 288 |
| [Rim Embark](https://steamcommunity.com/sharedfiles/filedetails/?id=3829585169) | 6,325 | 8,379 | about 182 |

RimKeeper (728), Landfall (587), Terrain Finder (301), Tile Atlas (71) and World Feature Highlighter (49) get no adapter of their own. Planetsmith has 16,238 subscribers. How many of them use a filter mod is unknown.

**What each one needs.** From reading code only; nothing has been built or run. Rim Embark 1.5.0 and Landing Tile Filter's 1.7 build were decompiled from the installed copies.

| Order | Mod | Can it use our data? | Work |
|---|---|---|---|
| 1 | **Rim Embark** | **Yes, fairly easily.** Its filter lists are public and open to additions, and it reads tiles in small steps from its update loop. | Optional adapter that adds our filters when both mods are active. Clear its cached results when our settings change. |
| 2 | **Landing Tile Filter** | **Yes, with patches.** Its filters are fixed in code, with no way for other mods to add one. It searches in small steps from the game's normal update, so our API can answer directly. | Patch its tile checks and filter panel, or ask the author, Lucius, for a way to register filters. See below. |
| 3 | **Prepare Landing** | **Possible, harder.** Filters are fixed in its constructor. Normal searches run in the background, where our API returns no data. | Offer the maintainer a change that accepts filters from other mods. Patching it ourselves is the fallback. |

**Landing Tile Filter details**

- It has two search modes with separate checks: exact matches, and closest matches with a score. Our filter must apply to both. Start with a strict yes/no rule in each, and leave the score alone.
- The checks are in a private class, so an update could break our patches. If a patch target is missing, skip the whole adapter and log one message.
- Its filter panel is one scrolling list, so our options can be added at the end with a small patch.
- Its presets, Clear button and “search changed” check know only its own filters. Ours need matching handling, or a preset would silently drop the weather choice.
- It already lets players pin tiles. It saves them with the world, so our own pin and compare should not copy that approach: our plan adds no save data.

**Prepare Landing source**

The Workshop page links to [m00nl1ght's repository](https://github.com/m00nl1ght-dev/PrepareLanding), whose main branch has no 1.7 update. The 1.7 code read here is in [aemonke's copy](https://github.com/aemonke/PrepareLanding). Confirm which one the Workshop version is built from before offering a change.

**Shared approach**

- **Precedent.** Geological Landforms patches Prepare Landing to work with it, and before 1.6 added its own filter that way.
- **Offer plain traits, not raw numbers:** wet summers, dry winters, foggy coast, mild days and nights, big day–night swings, and little local change. Filter support now comes after the rain numbers, so a rain percentage range can be offered too.
- **Prepare them once per world and settings change on the main thread**, then share a read-only copy. All three adapters read the same copy, which also covers Prepare Landing's background searches.
- **Keep each adapter optional and separate**, so a change in one filter mod cannot affect the others or the weather itself.
- **Use our own code only.** Landing Tile Filter and Rim Embark include no licence file, so copy nothing from them.
- **Rejected:** adding our weather as map features (`TileMutatorDef`). Filter mods would list them at once, but it would write to the world and the save, and could affect map generation.

#### F. Players who take any tile

Balanced changes the temperature by at most 1.05 °C at any hour, so it is easy to miss. Wind and storms matter most to this group.

**Season notice · owner decision, 14 December 2026:** build it together with the rain numbers and use the same calculation, for example “The wet season has begun. Expect rain about 22% of the time, up from 14%.”

- Show it only where the two seasons clearly differ, and let players switch it off.
- Send it at the moment the season changes during play. Loading a save then repeats nothing, and no save data is needed.

#### G. Order

1. **Quick cleanup:** diagnostics off and separate from presets, and the plain weather line near the top of Terrain.
2. **Rain numbers and season notice**, from one shared calculation.
3. **Weather tab** with the year view, rain numbers and pinned comparison.
4. **[Wind](#task-10-wind-roadmap)** (Task 10), then **storms** (Task 11), each adding to the tab.
5. **Filter support**: Rim Embark and Landing Tile Filter. Others [only on request](#filters-on-request). Filters can then cover rain, wind and storms in one pass.
6. **Translation** into Simplified Chinese and Japanese (Task 13), once the English text is final.
7. **Release.**

Storms may change how often it rains, so repeat the rain number checks after Task 11.

**Task 09 update:** both automated tests passed in 12b part 3. The owner's Windows session was reported on 15 December.

#### H. Owner decisions · 14 December 2026

1. **Order:** as in G, with filter support last.
2. **Rain numbers:** include them, as in D.
3. **Season notice:** include it, together with the rain numbers.
4. **Approval to build:** given on 15 December for steps 1 and 2 only. See I.
5. **Languages · 16 December 2026:** the mod ships in English, Simplified Chinese and Japanese, as all the owner's mods will from now on. Translation is the last step before release (G step 6, Task 13). The owner is a native Simplified Chinese speaker and reviews the Chinese. Planetsmith 2.2.1 has a partial community Simplified Chinese translation (84 of 161 entries) and no Japanese.

#### I. Build briefs for steps 1 and 2 · 15 December 2026

**Owner decision:** build steps 1 and 2, with Codex as the intended builder. Do 12a first and hand it off as its own commit, then 12b. Steps 3–6 in G still need approval. Sections D, F and H stay in force. These briefs turn them into tasks, and where they go further they are proposals the builder may change with a recorded reason.

**Status of earlier work, checked 15 December 2026.** Tasks 01–08 passed. Task 09 R1–R6 are accepted and the Windows run is recorded in §9. The owner accepted starting with two deferred Task 09 tests. Both passed in [12b part 3](#task-12b-part-3--accepted--15-december-2026--codex).

- the opening weather and temperature on maps made when a caravan settles or camps
- live weather changes and lightning in a fast-forwarded colony.

##### Task 12a · Quick cleanup

**Diagnostics**

- Off by default, on new installs and after either settings reset (Reset all, and the Display section's reset). Only the player's checkbox turns it on.
- Separate from presets. Choosing a preset leaves it alone, and changing it never turns the preset into Custom. Today `Preset`, `ApplyPreset` and the settings window's shared `Toggle` all tie them together.
- **Existing settings files.** Every saved file holds `diagnostics` as True whether or not the player chose it. Save the choice under a new key with a default of off and ignore the old one. Anyone who wants diagnostics ticks the box once. This replaces the review advice to keep stored choices, which cannot tell a choice from the old default.
- Keep the C# field name `Diagnostics`. The ConsumerSmoke benchmark finds it by reflection.

**Plain weather line**

- Draw it directly under the biome name, above the description. `WITab_Terrain.FillTab` calls `DrawScrollContents(Listing_Standard, Rect)`, which starts with the description, so a prefix there is the likely hook. The tab measures the listing height afterwards. Validate the target as the other patches do. If it is missing, warn once and keep today's row.
- Use the existing evaluation in `TileWeatherReadout`, so the line never describes an effect that is switched off or does not apply.
- Where the site has no clear local effect, say so, for example “Little local change here.” Say nothing about an effect when climate data is unavailable, and draw nothing on water.
- Remove the lower “Local weather” row, so the same words do not appear twice. Keep “Day–night difference” where it is.
- Hide the line in API only and when the preview setting is off. Leave the link to the full tab for 12c, because the tab does not exist yet.

**Done when**

- A new install shows no developer rows, with RimWorld's developer mode on or off.
- Settings tests cover a new file, an old file with `diagnostics` True, every preset with diagnostics both on and off, both resets, and a save and reload. Some checks in `WeatherSettingsSteps` assert the old coupling and need changing.
- The line is visible without scrolling, before landing and during play, at 100%, 125% and 150% UI scale, with and without Location Matters. Check a seasonal, a foggy, a neutral and a water tile.

##### Task 12b · Rain numbers and season notice

**One shared calculation**

- A pure, read-only estimate in `src/Climate`: the typical share of time it rains in each quadrum on a tile, with and without Local Weather. It takes weather odds, mean durations, repeat rules and temperature limits as plain inputs, uses no game random numbers, and needs no map.
- A game-side reader supplies those inputs from the loaded game and mods, including rainfall curves, Odyssey's extra weathers and tile features. Hardcode none of Core's values.
- Start from Antigravity's closed formula in its answer 2 above. It matched the tropical site within 0.4 points by half-year.
- Near freezing, account for temperatures through the day and from day to day. A quadrum whose average is below 0 °C can still have rain. Label snow separately.
- Where the number cannot be worked out reliably, including when another mod patches `CurrentWeatherCommonality`, use words alone.
- Calculate once per tile, world and settings change, never every frame. Task 11 may change weather durations, so keep the inputs replaceable.

**Rain numbers**

- Add them to the weather line or its tooltip on the Terrain tab. The full four-quadrum view belongs to 12c.
- Follow D: “Raining about 22% of the time”, the day equivalent, and the comparison with this site's yearly average. Say “typical”. Never call it a forecast or a number of rainy days. The tooltip names what is left out: fires, droughts, other events and the first eight days.

**Season notice**

- For example: “The wet season has begun. Expect rain about 22% of the time, up from 14%.” Its numbers come from the same calculation.
- Send it once when a colony's local season passes into its wetter or drier half. Use the tile's own season, so it works in the south.
- Show it only where the two halves clearly differ. Choose the threshold from the measured results and record it. Send nothing in API only, with seasonal rain off, or where the number is unavailable.
- Add its own on/off setting, on by default, with text in the language file.
- Add no save data. Detect the change from the clock while playing, so loading a save repeats nothing. If it uses a letter or an archived message, the game saves that entry, so use only the game's own definitions and check that a save containing one still loads after Local Weather is removed.
- With several colonies, each is judged on its own tile and the notice names the colony.

**Done when**

- Tolerances are written in this plan **before** measuring. Suggested start: within 2 percentage points per quadrum at each site where a number is shown, averaged over at least 200 seeds × 5 years. Use fresh seeds for the final check.
- Quadrum totals match the game on the six recorded weather sites (53393, 39151, 65731, 10428, 8689, 94487), in Core and Odyssey, with Local Weather absent and in every gameplay preset. `ElapsedWeatherMatrix` records half-years today and needs quadrum totals. Sites that miss the tolerance show words instead.
- Notice tests cover both hemispheres, both directions, two colonies, a neutral site, the setting off, API only, reload just before and just after the change, and removing the mod.
- The calculation adds no steady per-tick memory use, and existing Core, settings, settlement parity and save lifecycle checks still pass.
- The two Task 09 tests above pass, or their remaining gaps are recorded.

**For both tasks:** follow §9 for handoffs, update `CHANGELOG.md`, use windowed mode, and list the chosen and skipped Pickle runs before testing. The public release stays on hold. The owner's two untracked design files in the repository root are not part of this work, so leave them out of commits.

**12b part 1 · fixed before measurement · 15 December 2026.** Scope is src/Climate, src/Game, pure tests, Pickle matrix and comparisons, plan and changelog. For each of the six sites require absolute error ≤2.00 percentage points in **every** calendar quadrum for rainy time, comparing unrounded shares against duration split at boundaries over at least 200 fresh weather seeds × 5 full years per combination. Check Core and Odyssey separately, absent and every gameplay preset. No pooling across quadrums, presets, sites or DLC. A site missing any check gets words only. Count rain weather occupancy, excluding snow, incidents and opening restrictions. Report snow separately as diagnostic only. Freeze the estimator before the final seed set. Stop for owner review before UI and notices. The two accepted Task 09 deferrals follow in part 3.

<a id="filters-built"></a>
### Filter support · Rim Embark and Landing Tile Filter · built 20 December 2026 · Claude

**Built and checked in game.** Started at the owner's request from `9ee507e`.

**Earlier phases.** Tasks 01–12 are accepted, through Gates G and H. One branch, `main` even with `origin/main`, no open PRs. Still open by [owner decision](#deferred-confirmation), and not passed: the [live check list](#audit-11j), including the Windows pass.

**What players get.** A “Local weather” group in each mod with 20 plain choices: wetter summers, drier winters, coastal fog, bigger or milder day–night swings, wind off the sea, windy or calm belt, two kinds of thunderstorm, monsoon rain, long rains, snow showers, heavy snow, blizzards, dust storms, dry lightning, clear spells, typhoons and rare typhoons. Each can be included or excluded. English text is in `SiteFilters.xml` for Task 13.

- **[TileTraits](src/Filters/TileTraits.cs)** answers from the rules behind the Terrain line and Weather tab, once per tile, world and settings. Off when the weather preview is off or on API only. It respects the [forecast hooks](docs/API.md), so a filter never reveals what another mod hides.
- **[Rim Embark](src/Filters/RimEmbarkFilter.cs)**: one entry in its public list. No patches. A weather settings change restarts its scan, which also clears its pinned results.
- **[Landing Tile Filter](src/Filters/LandingTileFilter.cs)**: seven patches. Weather is a strict yes or no in both search modes. Clear, presets and “find more” include it.
- Both bind by name after all mods load, because the game rejects an assembly whose references load later. A missing target turns off that adapter only, with one warning.
- **Typhoons.** `RiskAt` now sorts the 20 years of storms into strips of longitude, so it projects about a tenth of them per tile. Same rule and result, also for the Weather tab.

**No rain percentage filter.** The estimate simulates 20 years and took 14.5 ms per tile, or about 24 minutes for 100,000 tiles.

**Checks.** Release builds of the mod and Pickle steps, 0 warnings. Climate checks 13,820 passed. The new `TyphoonReachChecks` found 116,625 storm hits and none dropped, at 21 ns per projection. A scratch program, without the game, installed both adapters against the installed Rim Embark 1.5.0 and Landing Tile Filter 1.7 files. All seven patches applied. Copy, Clear, the “find more” rule and a preset's save and reload kept the weather choices. Adding an option through Rim Embark's collector worked. It also exposed adapters starting too early when settings are saved on a first run, now fixed.

**In-game check, at the owner's request.** [site-filters.feature](Mod/Pickle/Features/site-filters.feature) passed 1/1 in [`pickle-sreks6nc`](.local/test-runs/pickle-sreks6nc/pickle-reports/summary.json): windowed, RimWorld 1.7.5028, Core and Odyssey, both filter mods active, 30% planet with 119,904 tiles and 58,704 sites, UI scale 100%. The three launches before it (`pickle-0rosmlcn`, `pickle-9iax4rqs`, `pickle-q_czxz6i`) stopped on mistakes in the new test steps. The mod's code did not change between launches.

- **Matches.** Storm, typhoon and fog choices agreed with the Weather tab and Terrain line text at 403 sites. Typhoons gave 2,844 sites, and 1,233 without monsoon rain, the same number in both mods.
- **Time.** Rim Embark's whole scan took 401 ms of work with weather and 420 ms without, so the cost is within the noise. A full Landing Tile Filter search took 117 ms with weather and 99 ms without.
- **Behaviour.** Closest matches kept the weather choices at all 250 results. An existing preset loaded with its weather. Clear, save and load, the lock during a search, and a new search after a change all worked. Turning typhoons off refreshed both open windows, and hiding the weather preview hid both groups.
- **Looks.** Screenshots reviewed: both groups fit, with no cut-off text.

**Still not tested, kept in the [deferred live checks](#audit-11j).** Rim Embark's gravship and caravan filters, a large mod list, other UI scales, and Chinese and Japanese text. Wind, swing and wet or dry season choices were not compared with the tab.

**Handoff to Antigravity for review.** Start with these:

1. [LandingTileFilter.cs](src/Filters/LandingTileFilter.cs): the seven patches, and `ReadPresets`, which reads that mod's settings file a second time at startup.
2. [RimEmbarkFilter.cs](src/Filters/RimEmbarkFilter.cs): `Refresh` closes Rim Embark's window so that it scans again, which also clears its pinned results.
3. [TileTyphoons.cs](src/Game/TileTyphoons.cs): the Weather tab now uses the faster typhoon lookup too.
4. [TileTraits.cs](src/Filters/TileTraits.cs): whether each choice matches what the Weather tab and Terrain line say, especially wind, swing and wet or dry season, which the in-game check did not compare.

To repeat the in-game check, use the local profile `.local/gamedata-site-filters`. Its saved preset is needed by the feature.

**Next.** [Wait for player requests](#filters-on-request) before any other filter mod.

<a id="review-filters"></a>
### Filter support review · 20 December 2026 · Antigravity

Review only of `cc49de0`. No code edited and no builds or tests run. Cross-checked against decompiled `.local/decompiled/filters/RimEmbark.cs` and `TileFilter.cs`, `src/UI/*`, `src/Game/*`, `src/Climate/*`, and the `pickle-sreks6nc` logs and screenshots.

**Findings in [LandingTileFilter.cs](src/Filters/LandingTileFilter.cs) (handed back to Claude):**

1. **Medium — `OpenMenu` (lines 186–199) offers disabled or unavailable traits.** It iterates all 20 `TileTraits.Options` unconditionally, unlike Rim Embark (which only lists options emitted by at least one tile). Picking a disabled trait under Include silently returns 0 matches. Affected: `WindyBelt`/`CalmBelt` when Regional Wind is off, `Typhoons`/`RareTyphoons` when Typhoons are off, storm traits when Regional Storms are off, `Blizzard`/`Dust` on Core without Odyssey (`KnownWeather.ForStage(...) == null`), and `WetSummer`/`DryWinter`/`CoastalFog`/`WideSwing`/`MildSwing` when their toggles are off. **Fix:** filter `OpenMenu` against `TileTraits.Rules.Now` and `KnownWeather.ForStage(...) != null` for Odyssey-only storm weathers.
2. **Medium — `Refresh()` (lines 202–205) leaves `TileFilterPanelWindow.displayResults` stale.** It calls `TileFilterSession.ClearResults()`, which clears `Results`, sets `HasSearched = false`, and bumps `TileFilterOverlayState.PageVersion`. Landing Tile Filter's own Clear / Load Preset handlers also call `RefreshCurrentResults()`. Because `SyncPageHighlight()` checks `displayResults.Count > 0` (not `HasSearched`), "Highlight page" re-highlights the stale tiles on the map after a settings change. **Fix:** invoke `RefreshCurrentResults()` on `TileFilterPanelWindow.Instance` if non-null.
3. **Medium — `SearchStarted` (lines 145–153) skips updating `used` when `!TileTraits.Available`.** If a player searches with the preview on (setting `used`), turns preview off (`Refresh()` clears results while `Criteria` retains hidden weather choices), searches while preview is off (returning unfiltered tiles without updating `used`), and turns preview back on, `used == TileTraits.Rules.Now` so `Refresh()` does not clear those unfiltered results. **Fix:** record `used = TileTraits.Rules.Now;` before the `!TileTraits.Available` early return. (Minor related edge: saving a preset while preview is off or on API only still serializes hidden choices via `Exposed()`.)
4. **Low — `Cleared` and `Copied` (lines 108, 115) call `Choices.Remove(__instance)`.** This orphans any `Choice` / `List<string>` captured by an open `OpenMenu` `FloatMenu`, so clicking an item after Clear or Load Preset writes to a detached list. **Fix:** clear `Include`/`Exclude` in place or re-fetch the current `Choice` inside the callback. (Minor null-safety nit in `ReadPresets`, line 97: use `if (presets.GetValue(settings) is not IList { Count: > 0 } loaded) return;`.)

**Verified clean across the four handoff items:**

1. **[LandingTileFilter.cs](src/Filters/LandingTileFilter.cs):** all seven patch targets, signatures and parameter names (`other`, `criteria`, `id`, `view`, `y`) match decompiled 1.7 `TileFilter.cs`. Every `TileFilterCriteria` copy path uses `CopyFrom`. `ReadPresets` is safe (initialized before `[StaticConstructorOnStartup]`, same `Mod_{FolderName}_{TypeName}.xml` filename, `list.Count == loaded.Count` guard, failure rolls back all seven patches via `UnpatchAll`). `Exposed` omits empty XML tags and is cleanly ignored if Local Weather is removed.
2. **[RimEmbarkFilter.cs](src/Filters/RimEmbarkFilter.cs):** clean zero-patch `Criteria.Options` binding, sound contravariant delegate, all 20 English labels unique (so `OptionData.indexByLabel` cannot merge any two), language changes rebuild cached labels, and `Refresh()` (`SetContext(None)` + `ClearKept()`) is safe across `StartingSite`, `Gravship`, `Caravan` and parked `Kept` caches. Claude's note that setting `EmbarkSearch.Cache = null` directly would stall `Update()` is confirmed. Minor UX trade-off: `SetContext(None)` clears pinned/visited tiles and reopens a manually closed Rim Embark window on the next frame; replacing `Cache` with a fresh `TileCache` and resetting `computedFilterVersion = -1` is an optional alternative if preserving pins or closed state is desired.
3. **[TileTyphoons.cs](src/Game/TileTyphoons.cs) & [TyphoonSchedule.cs](src/Climate/TyphoonSchedule.cs):** `MayReach` / `Near` geometry is a strict superset of `Project` (leg 3 midpoint `40°` has the smallest `cos(lat)` scale, `points[2].X..0` bounds every leg, `EndedAt` tracks remain covered). Dateline wraparound is safe (`x_tile` stays far from `±180°` with `margin = 2.51°`). Year range `0..21` matches `Between(tile, start, end)`, stays under the `years` (32) and `spaced` (40) cache caps, and adds no duplicate tracks per strip.
4. **[TileTraits.cs](src/Filters/TileTraits.cs):** matches `TileWeatherReadout` (`WetSummer`/`DryWinter`, `WideSwing`/`MildSwing`), `WeatherPanel`/`StormPreview` (`SeaWind` stays on when Regional Wind is off; storms and typhoons match `ClimateText`), and `WindTab.BeltNeutralBand` (`WindyBelt`/`CalmBelt` when Regional Wind is on; note 11i-2 `WeatherPanel` cards no longer display belt wording). Minor UX nuance: `Typhoons`/`RareTyphoons` (and `Thunder`/`Squall`) are mutually exclusive, so excluding `Typhoons` still allows `RareTyphoons`.

**Next.** Claude addresses findings 1–4 in `LandingTileFilter.cs` (and decides whether to keep or refine `RimEmbarkFilter.Refresh()`), then proceeds to Prepare Landing.

<a id="fixes-filters"></a>
### Filter support corrections · 20 December 2026 · Claude

All four findings were confirmed in the code and fixed in [LandingTileFilter.cs](src/Filters/LandingTileFilter.cs).

1. **Menu.** It now offers only weather found somewhere on the current planet, as Rim Embark does. One rule covers switched-off settings, missing DLC and weather hidden by another mod. `TileTraits.OnPlanet` reads the planet on the first click, and searches reuse the answers.
2. **Old results.** A settings change also refreshes the open panel, so “Highlight page” cannot show old tiles.
3. **Hidden weather.** A search made while the weather is hidden is cleared when it comes back.
4. **Open menu.** Clear and Load empty the lists in place, so a menu left open still works.

**Kept as they are.** Rim Embark's refresh: weather settings rarely change while choosing a site, and replacing its data directly would depend on more of its private code. It still clears pins and reopens a closed window. Presets keep weather choices that are hidden for now. `ReadPresets` needs no null check because Landing Tile Filter always creates the list. “Typhoons, but rarely” stays a separate choice, so avoiding all typhoons means excluding both.

**Checks.** Release build, 0 warnings. [site-filters.feature](Mod/Pickle/Features/site-filters.feature), extended to cover each fix, passed 1/1 in [`pickle-2rtkoepy`](.local/test-runs/pickle-2rtkoepy/pickle-reports/summary.json) with the same profile and planet. The first weather menu took 119 ms on 119,904 tiles. Not tested on Core without Odyssey.

<a id="filters-on-request"></a>
**Owner decision, 20 December 2026.** Skip Prepare Landing for now. Landfall, which the owner says is getting popular, waits too. Build an adapter for either only when players ask for it on the Steam Workshop. The same goes for asking Lucius for help with Landing Tile Filter. Filter support is complete for this release.

**Next.** [Task 13](#task-13--translation-and-final-release-pending), after the usual check of earlier work. The [deferred live checks](#audit-11j) follow it.

## Task 13 · Translation and final release (Pending)

Waiting on Task 11 completion and filter support (see [§5 Delivery sequence](#5-delivery-sequence)).

- **Scope:** Add Simplified Chinese (`ChineseSimplified`) and Japanese (`Japanese`) for all player-facing text (keyed strings, letters, tab and settings labels, and About description). Keep developer diagnostics in English.
- **Prerequisites:** Final English text across all shipped features, Planetsmith's Chinese terms for shared concepts, and official RimWorld terms in both languages.
- **Name:** [Local Weather](#mod-name) and its “An addon mod for Planetsmith” line. **Owner decision, 20 December 2026:** 一方天气 in Chinese and 土地の天気 in Japanese. A native reader still needs to check the Japanese, and both names need a Workshop search for duplicates before release.
- **Glossary:** [reviewed by the owner](docs/GLOSSARY.md), 20 December 2026. Squall and "line of thunderstorms" are the same storm in the mod, so both use 飑线 in Chinese and スコールライン in Japanese. The owner chose these proper weather terms as an exception to the wording rule below. Row 82 ("Typical days") was corrected after the review: it labels daytime temperatures, not a number of days.
- **Translated, 20 December 2026 · Claude:** all 304 entries in [Chinese](Mod/Languages/ChineseSimplified/Keyed) and [Japanese](Mod/Languages/Japanese/Keyed), everything except the wind entries below. The [Chinese](docs/workshop/description.zh-Hans.txt) and [Japanese](docs/workshop/description.ja.txt) descriptions are for the Steam page. `About.xml` stays in English. Update both if the English description changes. All three descriptions, including `About.xml`, now open with "Every place has its own weather.", at the owner's request.
  - **Evidence:** XML parses. Keys, their order, placeholders and paragraph breaks match the English. The 20 filter names are distinct in each language. `TraitNeutral` has no closing 。 because `RainText.WithRange` trims only an ASCII full stop.
  - **Rain range wording, owner decision, 20 December 2026:** the yearly and chart ranges now say "most years" in all three languages. The numbers are unchanged: the middle 80% of simulated years, leaving out the wettest and driest 10% ([RainRange.cs](src/Climate/RainRange.cs)).
  - **Season notices, owner decision, 20 December 2026:** no percentages, because players don't think in them. Notices say how many times rainier the wet half is than the dry half: 1.5, 2, 3, 4, 5 or "more than 5" times. Below 1.25 they name only the wetter or drier half. When a notice appears is unchanged. The `SeasonNoticeSteps` check now looks for the new wording. It was built but not run.
  - **Stays in English:** the mod's name in the mod list and settings menu, because RimWorld takes both from `About.xml`. Developer diagnostics too.
  - **Not tested:** nothing was seen in game, so fonts, wrapping and layout are unchecked. No native reader has checked the Japanese.
  - **Owner review, 20 December 2026:** the owner read and approved the Chinese and Japanese text, with the wording changes below. The season notices and typhoon sign descriptions needed small code changes. Their Release build passed.
- **Wording rule, owner decision, 20 December 2026:** where RimWorld already has a word in that language, use it, so players don't mistake game weather for a new feature.
- **Wind entries, owner decision, 20 December 2026:** keep the [24 unused entries](#audit-11j) in `WindTab.xml`, in English only, because later addon mods may need them. Don't translate them for now.
- **Checks.** The owner reviews the Chinese translation. [After Task 13](#deferred-confirmation), verify UI layout at 100%, 125% and 150% scale in each language. Include `LICENSE`, licence notice, and public source link before public Workshop release.

<a id="landing-typhoons"></a>
### Typhoons on the starting screen · built, 20 December 2026

**Owner's idea.** The colony ship has a full-range typhoon sensor. Players see every current typhoon and its whole remaining path before landing, and may choose to land in one as a challenge. This replaces the [blanket typhoon-free first 8 days](#integration-11i1) for a new game.

1. **Starting screen only.** Show every typhoon that exists at the landing time, with its full remaining path. Stripes fade as the storm weakens, including over land. After landing, the world map returns to the next 6 hours, which leaves room for a weather technology add-on.
2. **Weather tab.** Say when a typhoon will reach the selected site and how strong it will be, for example "A strong typhoon will arrive about 2 days after landing".
3. **First 8 days, owner decision (not stated in player text).** A typhoon that exists at landing follows its path and can hit the colony. No typhoon may form after landing if it would reach the colony's tile within 8 days of landing. It is removed from the planet, not just hidden at the colony. Typhoons that miss the tile still form.
4. **Moving the colony later (Claude's reading, adjustable).** There is no ship sensor then, so the full 8 typhoon-free days stay.

**Notes for the build.**
- `GenTicks.ConfiguredTicksAbsAtGameStart` sets the date and time from the selected tile and season, so the typhoons shown can change with each selection. Add a short note that they are for a landing at this site. Suggest a summer or autumn start to players who want a typhoon.
- Apply rule 3 after spacing and meetings, so removing a storm changes no other. `GameInfo.startingTile`, `gameStartAbsTick` and `SettleTick` are already saved by the game, so no new save data should be needed.
- `ScheduledWeather.IsVetoed` follows the game's 8-day block on thunderstorms. Typhoons allowed by rule 3 need an exception.
- Check the redraw cost of full paths when the selection changes, and how often the default start shows a typhoon. Neither is measured.
- New text needs Chinese and Japanese.
- Update the typhoon line in all three descriptions, which says a new colony has no typhoons for its first 8 days. `LocalWeather_TyphoonsTip` says the same.

**Built, 20 December 2026 · Claude.** All four rules above.
- `TileTyphoons.Cancelled` leaves out storms that form after the first landing and would reach `GameInfo.startingTile` within 8 days. Only live storms are filtered. The calendar, climate, risk and rain estimates are the same for every landing. Nothing new is saved.
- A typhoon seen before landing may bring thunderstorms in the first 8 days. Both the mod's and the game's 8-day blocks are lifted for its stages only. Other storms keep them.
- The starting screen draws whole paths in five fading steps. If an add-on hides or locks the Storms section for the selected site, the map keeps to the usual hours ahead.
- The Weather tab line shows only for the selected site. A pinned site has no line, because the date belongs to the selected one. A site whose biome has no rain says nothing when a typhoon crosses it.
- The summer or autumn suggestion is in the Typhoons setting's tooltip, not on the Weather tab.

**Owner review, 20 December 2026.**
- The fade is approved.
- The Weather tab says nothing about typhoons when none is coming to the selected site. The first 8 days are no longer mentioned in any player text, because the mod shouldn't appear to control the weather. The rule itself stays.
- Typhoons must not start in narrow or shallow seas. Built as [open sea for every birthplace](docs/TYPHOON_OUTLOOK.md#open-sea): 300 km of sea on every side and at least 50 m deep. Full planets get about 10–15% more typhoons, and coasts on narrow seas get fewer.

**Check on the final code.** Release builds: 0 warnings, 0 errors. Pure climate checks: 13,820 passed, plus a new strait check. Both scenarios ran windowed on the `all-dlcs` profile with no errors logged, under `.local/11a/pickle`.
- `typhoon-landing.feature` passed (`pickle-zc50296x`). The [Weather tab](.local/13/typhoon-landing/tab.png) showed a strong typhoon 11 hours after landing. The countdown, rain and torrential rain followed on day 0. A typhoon due to form later and reach the colony was absent from the planet but still in the climate calendar.
- In the same run, every birthplace was measured tile by tile. None had more than 5 land tiles within 290 km, out of about 300, and the shallowest was 78 m deep.
- `typhoon-outlook.feature` passed, with a save and reload (`pickle-ggq_ec62`).
- Earlier failures came from the tests. The landing scenario insisted on a strong typhoon at one landing date (`pickle-7nqfepjn`). The calendar scenario sampled 16 coasts along one narrow sea (`pickle-jdlnaiki`). Both now look across the planet.

**Test coast moved.** `Coast` in the typhoon steps is now tile `284348`, because site 7 (`3331`) gets only 9 weak typhoons in 20 years. Full-planet scenarios still start at `3331`. These use the new coast or the new storms and were built but not run: `storm-integration`, `typhoon-coast`, `typhoon-alerts`, `typhoon-sunset`, `weather-outlook`, and the live typhoon and map scenarios. From reading the setups, each opens the new coast itself. Whether its river and storms satisfy every check is unknown. They were part of the evidence for Gates G and H, so rerun them with the [deferred in-game checks](#deferred-confirmation).

**Not checked.**
- Landing with a typhoon already overhead. The message was checked, the landing wasn't played.
- A biome without rain under a typhoon's path. No run found such a site.
- The tab in Chinese and Japanese, and at 125% and 150% scale.
- How often a default start shows a typhoon.
- Floods and tornadoes from a typhoon in the first 8 days.

**Test profiles.** Only `all-dlcs` and the site filter profile were confirmed to use the new package ID. Change `iamkifojp.planetsmithlocalweather` to `iamkifojp.localweather` in any other profile before using it.

**Known limit.** Moving the colony within its first 8 days ends rule 3, so a typhoon it had removed can appear on the world map. The moved colony is still spared for 8 days.

**Accepted deferral, owner, 20 December 2026.** This was built with the [in-game checks](#deferred-confirmation), the Japanese reader check, the Workshop name search and the licence items still open.

**Order (Claude's recommendation).** Finish the owner's read-through of the translations and commit it, build this, then run the [deferred in-game checks](#deferred-confirmation) on everything together.

<a id="review-landing-typhoons"></a>
**Review of `a81e618` (vs. `6b7560f`) · 20 December 2026 · Antigravity.** Review only; no code changed. Checks run: Release builds of `src/LocalWeather.csproj` and `tests/Pickle.Steps/LocalWeather.Steps.csproj` (0 warnings, 0 errors), pure climate checks via `tests/Climate.Tests/LocalWeather.Climate.Tests.csproj` (13,820 passed, 0 failed), and XML parse check on `Mod/About/About.xml` and all `Mod/Languages/*/Keyed/*.xml` (all valid). No RimWorld launch.

*Findings (most serious first):*
1. **High — `IsSpared` still suppresses live post-landing typhoons on non-starting tiles during days 0–7 (`src/Game/TileTyphoons.cs:111, 172, 184-185`).** While `FirstLanding` is active (`SettleTick == 0`), rule 3 (`Cancelled`) already removes from the planet every post-landing storm that would reach `GameInfo.startingTile` within 8 days, while storms that miss `startingTile` still form and draw on the world map. However, `IsSpared(pass)` still returns `true` for any post-landing storm (`Formed > landed`) with `Arrival < EarliestArrival`:
   - On a **second colony** founded during days 0–7 (`SettleTick` stays `0`), `Reaching` drops the storm and `Footprint` (`L111`) skips that single tile, punching a 1-tile hole in a live typhoon's stripes on the world map.
   - On any **non-home map** (camp, caravan ambush, quest site, or temporary gravship landing where `IsPlayerHome` is false), `IsColony(tile)` is false so `Footprint` draws pink stripes over the tile, while `ScheduledWeather` (via `Reaching`) suppresses the typhoon weather — the world map and loaded map disagree.
   - Inspecting any other tile in the Weather tab during days 0–7 (`StormPreview.Read` → `Reaching`) hides a live typhoon whose stripes visibly cross that tile.
   - **Suggested fix:** Gate `IsSpared` on `FirstLanding == null` (i.e. `FirstLanding == null && pass.Arrival < EarliestArrival`, or only fall back when `!Find.GameInfo.startingTile.Valid`) so that after a first landing only `Cancelled` suppresses post-landing storms, and every remaining storm on the planet behaves consistently across maps, world stripes, alerts, and the Weather tab. (If a second colony settled during days 0–7 is also meant to be protected, include player home tiles in `Cancelled` rather than punching single-tile holes via `IsSpared`.)
2. **High — `typhoon-landing.feature` never exercised the 8-day thunderstorm bypass (`src/Game/ScheduledWeather.cs:165-171, 329`; `tests/Pickle.Steps/TyphoonLandingSteps.cs:221-226`).** In RimWorld's Odyssey XML, `TorrentialRain`, `Rain`, and `FoggyRain` all have `favorability = Neutral` (`2`); only `RainyThunderstorm` has `favorability = Bad` (`1`). In `pickle-zc50296x` (`all-dlcs`), the test landed on `TemperateForest` (`95142`, which had `Eye = True`) and checked only Stage 1 (`TorrentialRain`). Neither `IsVetoed`'s `!typhoon` exception (`ScheduledWeather.cs:329`) nor `HasLiveWeight`'s `favorability` mutation/restore (`ScheduledWeather.cs:165-171`) ever executed, and `TyphoonLandingSteps.cs:226` only asserted the untouched initial `RainyThunderstorm.favorability`.
   - **Suggested fix:** In `MeetTyphoon`, also advance to a `RainyThunderstorm` stage on day 0–7 (e.g. the post-eye core stage when `seenPass.Eye` is true, or run a Core / non-torrential biome case) and assert both that the typhoon thunderstorm runs and that an ordinary non-typhoon `RainyThunderstorm` remains blocked on days 0–7.
3. **Medium — `StormPreview.Landing` announces a typhoon already overhead during its 15–18 h recovery tail when no stripes exist (`src/UI/StormPreview.cs:114-123`).** `TileTyphoons.Between` returns a pass until `Departure` (`Arrival + 18 h`), whereas `TileTyphoons.Footprint` (`src/Game/TileTyphoons.cs:108-109`) stops drawing stripes at `pass.Rain.End` (`Arrival + 15 h`). Landing between 15 h and 18 h after arrival shows `"A strong typhoon is already over this site. You would land in the storm."` plus the pink-stripes note when there are no stripes on the tile and only fading `FoggyRain` recovery remains. Also, if `pass.Arrival - now` is 1–124 ticks (<3 in-game minutes), `ToStringTicksToPeriod(allowSeconds: false)` formats `"0 hours"` (`"about 0 hours after landing"`).
   - **Suggested fix:** Skip recovery tails (`if (pass.Formed > now || pass.Rain.End <= now) continue;`) to match `Footprint`, and treat `pass.Arrival - now < 125` (or `< Hour / 4`) as already arriving (or clamp the period floor so it never prints `0 hours`).
4. **Medium — `TyphoonSurface.OpenSea` edge cases on partial planets, exact integer latitudes near the equator, and permanent `shores` memory (`src/Climate/TyphoonSchedule.cs:147-179`; `src/Game/TileTyphoons.cs:255, 290-329`).**
   - **Partial planets (`TyphoonSchedule.cs:158-170`):** `OpenSea` counts only land tiles in `shores` against a full-circle area allowance. Beyond the cutoff edge of a 30% or 50% planet there are no tiles, so unmapped void is treated as open water; an ocean tile on the planet rim passes even when half its 300 km disc is off-map (allowing up to ~4% land in the mapped half). **Fix:** Either also count mapped ocean tiles in the 300 km disc and require minimum mapped coverage / `land / mapped <= 0.02`, or document the partial-planet rim behavior in `docs/TYPHOON_OUTLOOK.md#open-sea`.
   - **Equator bin skip (`TyphoonSchedule.cs:162, 172-179`):** `Cell` maps `[0, 1)` to row `0`, `(-1, 0)` to row `Rows + 0`, and `[-2, -1]` to row `Rows + 1`. Because `TileTyphoons.cs:314` filters on `|belt| in [8, 20)` (not true latitude), a bent belt can place a candidate at `|ll.y| < 3°`; at any exact integer latitude in `{-2, -1, 0, 1, 2}`, stepping `latitude + dy` (`dy = -3..3`) jumps from `0.0` (row `0`) straight to `-1.0` (row `Rows + 1`), completely skipping `shores` in `(-1, 0)`. **Fix:** Index `shores` with uniform `Math.Floor(latitude)` rows (`-Rows..Rows - 1`) instead of `Cell`'s sign-and-truncation layout.
   - **Retained memory (`TyphoonSchedule.cs:147`; `TileTyphoons.cs:255, 328`):** `shores` (~15k–22k `List` objects / several MB on a 590k-tile full planet) is used only once during `Calendar`'s constructor to choose the 144 birthplaces, yet stays referenced on `Calendar.map` for the entire world session. **Fix:** Clear/null `shores` after line 328 (or keep shore bins in a temporary local builder during `Calendar` construction).
5. **Low–Medium — `ScheduledWeather.HasLiveWeight` mutates `WeatherDef.favorability` before `KnownWeather.AskFor` and exposes `Neutral` to other mods (`src/Game/ScheduledWeather.cs:163-186`).**
   - `planned.favorability` is checked and mutated on `L165-171` *before* `planned = KnownWeather.AskFor(planned, map.Biome)` on `L175`. Vanilla is unaffected today because both `TorrentialRain` and `Rain` are `Neutral`, but if a mod lowers `Rain.favorability` below `Neutral` while `TorrentialRain` remains `Neutral`, the wrong `WeatherDef` is mutated.
   - While `LiveWeight` runs, any other mod's Harmony patch on `WeatherDecider.CurrentWeatherCommonality`, `GameCondition.WeatherCommonalityFactor`, or `TileMutatorWorker.MutateWeatherCommonalityFor` observes `Favorability.Neutral` instead of `Bad` on `RainyThunderstorm` (so a modded rule suppressing `favorability < Neutral` weather will not veto that stage).
   - **Suggested fix:** Move `planned = KnownWeather.AskFor(planned, map.Biome);` above line 165. (Keeping `try/finally` is safe for vanilla and non-typhoon storms; if strict mod isolation is ever needed, bypass vanilla's 8-day check via a narrow transpiler instead of mutating the shared `WeatherDef`.)
6. **Low — `TyphoonWorldLayer.WholePath`, `TileTyphoons.BeforeLanding`, and `StormPreview.Landing` minor UI/lifecycle edge cases (`src/Game/TyphoonWorldLayer.cs:38-39`; `src/Game/TileTyphoons.cs:177`; `src/UI/StormPreview.cs:105`; `docs/API.md:178, 199`).**
   - `TyphoonWorldLayer.cs:38-39`: when `Current.Game.InitData.startingTile` is invalid (`!Valid`), `WholePath` short-circuits to `true` without asking `WeatherInformation.IsShown`, bypassing an add-on that hides `WeatherSection.Storms` globally before a tile is selected. Also, `docs/API.md:199` still states that `Storms` *"does not control ... world map stripes"*, contradicting `src/Api/LocalWeatherAPI.cs:151-152`. **Fix:** Ask `WeatherInformation.IsShown` even when `startingTile` is invalid (or return `false` when `Rule != null && !site.Valid`), and align `docs/API.md:199`.
   - `TileTyphoons.cs:177`: `BeforeLanding` omits RimWorld's `string.IsNullOrEmpty(init.gameToLoad)` check (`Verse.GenTicks.cs:24`), so it is briefly true while loading a save from the main menu. **Fix:** Add `&& string.IsNullOrEmpty(Current.Game.InitData.gameToLoad)`.
   - `StormPreview.cs:105`: on the single GUI frame when clicking from a pinned tile `A` to a new tile `B`, if `WeatherTab` draws before `Page_SelectStartingSite.DoWindowContents` copies `SelectedTile` to `startingTile`, the pinned column (`A`) briefly matches `startingTile` and flashes its landing line for 1 frame. **Fix:** Require `tile == Find.WorldInterface.SelectedTile && tile == Current.Game.InitData.startingTile`.
7. **Low — Elevation rounding can differ from RimWorld's saved ocean elevation by 1 m near −49.5 m (`src/Game/TileTyphoons.cs:321`).** `TileTyphoons.cs:321` checks `Mathf.RoundToInt(surface.Tiles[i].elevation) > -50`, whereas RimWorld's `SurfaceLayer.TilesToRawData()` serializes ocean elevation as `(ushort)Mathf.Clamp(Mathf.RoundToInt(elevation + 8192f), 0, 65535)` and reloads `data - 8192`. Because adding `8192f` raises the `float32` ULP to `2^-11 ≈ 0.000488`, an elevation in `(-49.5f, -49.499756f]` rounds to `-49` before save (rejected) but rounds `elevation + 8192f` to `8142.5f` → `8142` (round-to-even) → `-50` after reload (accepted), potentially shifting a birthplace across a reload.
   - **Suggested fix:** Match RimWorld's exact formula: `Mathf.Clamp(Mathf.RoundToInt(surface.Tiles[i].elevation + 8192f), 0, 65535) - 8192 > -TyphoonSchedule.DeepSea`.
8. **Low — Remaining test and text polish (`tests/Climate.Tests/TyphoonReachChecks.cs:26`; `tests/Pickle.Steps/TyphoonLandingSteps.cs:45, 49-50`; `tests/Pickle.Steps/TyphoonSteps.cs:172`; `Mod/Languages/*/Keyed/LocalWeather.xml:207`).**
   - `TyphoonReachChecks.cs:26` calls `sea.OpenSea(179.9, -14.2)` on an all-ocean surface with zero shores, so it does not actually verify date-line shore detection; add a strait straddling `±180°` (and an equatorial test once Finding 4 is fixed).
   - `TyphoonLandingSteps.cs:45, 49-50` checks within `2.6°` (~289 km, not `2.7°` / 300 km) with `<= 9` (and stale comment *"measured along the bent belts"*), and does not cover pinned-site silence, `InformationAccess` hiding `Storms`, redraw on site switch, save/reload of `Cancelled`, or moving the colony (`SettleTick > 0`).
   - `TyphoonSteps.cs:172` indexes `coasts[k * coasts.Count / 16]` without guarding `coasts.Count == 0` before `L198`.
   - `LocalWeather_RainLimits` (`Mod/Languages/{English,ChineseSimplified,Japanese}/Keyed/LocalWeather.xml:207`) still mentions *"the first eight days"* / *"前八天"* / *"最初の8日間"* for vanilla rain estimates (not typhoons); flagged for the owner in case `"no longer mentioned in any player text"` (`L5120`) was meant to cover that tooltip too.

*Checked and found clean:*
- **Exact boundaries & persistence (`TileTyphoons.Cancelled`):** `track.Start > landed` matches `pass.Formed <= landed`; `track.Start < until` cannot miss any pass with `pass.Arrival < until` (since `Project` clamps `arrival >= Start`); `pass.Arrival < until` matches `EarliestArrival` and `DaysPassedSinceSettle < 8`; the year loop `FloorDiv(landed, Year)..FloorDiv(until, Year)` handles year crossings; `Cancelled` runs after `Spaced` and `Met` so removing a storm alters no other; RimWorld serializes `GameInfo.startingTile`, `TickManager.gameStartAbsTick`, and `TickManager.lastSettleTicksInt` cleanly across reloads.
- **Climate, risk, rain estimates, and site filters:** `TileTyphoons.RiskAt`, `TileTyphoons.Between`, `TileRain.SampleYear`, `TileTraits`, `TileStormClimate`, `StormPreview.Climate`, `WeatherPanel`, `ScheduledWeather.SegmentAt`, and `LocalWeatherAPI.TryGetStormClimate` are completely independent of landing tile and landing date.
- **8-day block for non-typhoon storms:** Non-typhoon scheduled stages remain blocked by `IsVetoed` (`ScheduledWeather.cs:329`) and never enter the `favorability` mutation in `HasLiveWeight`; `try/finally` restores `favorability` synchronously on the main thread before vanilla `ChooseNextWeather()` can run.
- **`OpenSea` date-line geometry, ties, and speed:** `Cell` and `TyphoonSchedule.Degrees` wrap cleanly across `±180°`; `side` covers the full 300 km longitude span at all birthplace latitudes; `places.Sort` breaks ties strictly by unique ascending tile ID; full-planet first-calendar cost is modest (~11 ms at 50%, ~25 ms estimated at 100%, once per world).
- **`TyphoonWorldLayer` lifecycle & redraws:** Whole paths draw only when `BeforeLanding && WholePath`; `MostAhead = 120 h` covers a storm's full 5-day lifetime; `Release()` destroys both `mainTexture` and `Material` for all `materials`, lazily allocated `paths` (skipping nulls), and `rim`; `Key` includes `HalfHour`, `WholePath`, `HoursAhead`, `GraceKey`, and Planetsmith cache arrays, so site switches that change starting date/time zone or `WholePath` redraw cleanly.
- **`StormPreview.Landing` refresh:** Refreshes when landing date (`GenTicks.TicksAbs`) changes, when settings (`RegionalStorms`, `Typhoons`, `IsApiOnly`) change (`StormPreview.Matches`), when `InformationAccess` hides/locks `Storms`, and when entering `Playing` (`midnight = long.MinValue` overwrites `text`); silent for a pinned site once `startingTile` updates.
- **English, Chinese, and Japanese translations:** All new and updated strings in `LocalWeather.xml`, `About.xml`, `description.zh-Hans.txt`, and `description.ja.txt` match in meaning, read naturally, keep consistent storm wording across languages, and remove every typhoon 8-day promise.
- **Test-fixture edits & moved coast (`284348`):** Broadening `TyphoonLandingSteps` across Summer/Fall settleable tiles and spreading `TyphoonSteps.MeasureCoasts` across longitudes were honest fixture fixes rather than weakened assertions; `Coast = 284348` is a valid flat `TropicalSwamp` river coast (31 passes, 4 cores in 20 years), and `L5129` accurately records the unrun scenarios still queued for deferred verification.

<a id="fixes-landing-typhoons"></a>
**Outcome of the review · 20 December 2026 · Claude.** Each finding was checked against the code and the game's own files.
1. **Fixed.** After a first landing, only storms that would reach the starting tile within 8 days are removed. Every other typhoon now reaches whatever lies in its way, and the map stripes, the weather and the Weather tab agree. A second colony or camp in the first 8 days can therefore be hit, following rule 3, which protects the landing tile only. Moving the colony keeps its 8 clear days.
2. **Partly right, test extended.** The latest run had only torrential rain, but `pickle-y000gf8i` and `pickle-5yejd477` did reach a typhoon thunderstorm on day 1. The scenario now always runs one and checks that the game still blocks its own thunderstorms.
3. **Fixed.** The arrival line stops when the stripes do, and a storm less than half an hour away counts as already there.
4. **Partly fixed.** Land tiles are freed once birthplaces are chosen. The open rim of a partial planet is accepted and documented. The equator gap needs a tile on an exact whole degree of latitude, so it was left.
5. **Order fixed.** The weather actually asked for is now worked out first. The brief change to the game's rating stays: it is restored at once, even after an error, and only during a typhoon in the first 8 days. Another mod that blocks bad weather by that rating won't block that stage.
6. **Two fixed.** An add-on that hides storms now limits the stripes before a site is selected, and loading a save no longer counts as the starting screen. `docs/API.md` matches. The one-frame flash of a pinned site's line was left.
7. **Fixed.** Depth is rounded exactly as the game saves it.
8. **Partly fixed.** Added a date-line check and a clear message when no coast is found. `LocalWeather_RainLimits` still mentions the first eight days, because it explains what the rain numbers leave out and makes no promise about typhoons. Pinned sites, hidden storms, reloading a removed storm and moving the colony still have no scenario.

**Check on the fixes.** Release builds: 0 warnings, 0 errors. Climate checks: 13,820 passed. `typhoon-landing.feature` passed windowed (`pickle-h28w065i`): a typhoon thunderstorm ran on day 0, the game's own had no chance, and a later storm away from the landing site had both stripes and weather. One earlier run failed because the new check looked for a storm that world didn't have (`pickle-kxgjthdl`). `typhoon-outlook.feature` was not rerun.

<a id="deferred-live-4d8d81e"></a>
### Deferred live checks · 20 December 2026 · Codex · partial

The owner authorized the named checks on `main` at `4d8d81e`. Earlier gates were accepted, the checkout matched `origin/main`, and `gh pr list` found no open PRs. No full suite, release approval, commit or push. The four existing untracked files were left alone. No runtime, tuning, language or owner-rule changes.

**Reproduction.** macOS, RimWorld 1.7.5041 rev1065 windowed, Local Weather 1.0.0 and Planetsmith 2.3.1. From the repo root use `zsh .local/11a/run.sh 'all-dlcs|<name>.feature|0'`, Pickle seed 5122. The storm fixtures use `local-weather-11-dev` (50% or full as specified by the scenario), generally Balanced. Profile load orders are in `.local/11a/profiles/<profile>/Config/ModsConfig.xml`. Updated the Earth and consumer profiles to the current IDs before use. All report IDs below are under [.local/11a/pickle](.local/11a/pickle) with the verdict in `pickle-reports/summary.json` and measurements in `stdout.log`. Passing runs had one Local Weather initialization and no logged errors. Coast runs deliberately install a competing weather owner and log its name. Release builds of the mod, steps and ConsumerSmoke succeeded with zero warnings or errors. Temporary checks and the compatibility launcher are kept out of the distributed mod in [.local/13/review](.local/13/review).

**Typhoon reruns.** Ten of eleven scenarios passed across the seven named all-DLC features after the coast fixture correction. The separate Earth-like map passed too. The earlier [landing pass](#fixes-landing-typhoons) stands.

| Feature | Report | Evidence |
|---|---|---|
| storm-integration | pickle-nbgenbnd | 3/3 including storm settings, tornado letters, overlapping storms, reload and a world change |
| typhoon-coast | pickle-g4rds1j1 → pickle-s32dupzv | 0/1 → 1/1. One river flood, 173 wet cells and one torrential letter after interruption |
| typhoon-alerts, typhoon-sunset, weather-outlook | pickle-u7rkay59, pickle-r8diisay, pickle-6t_i6z2e | Each 1/1, including shared temperature axes and volcanic lows |
| typhoon-live | pickle-ss6x83p0 | 2/3. Tornado and world-map/forest passed. Two wood controls lost 131 and 52 HP without roof loss, so damage estimates include background damage. Passage failed as detailed below |
| typhoon-outlook | pickle-hepjl2ta | 1/1 after the review fixes. 31 passes in 20 years, same calendar and queries after reload |
| all-dlcs-earth, @typhoon-map | pickle-7yigo9fq | 1/1 with `zsh .local/11g-typhoon/run-earth.sh 'all-dlcs-earth|@typhoon-map|0'`, full `local-weather-parity-beta` |

**Coast fixture correction.** The first storm on 284348 ended at strength 0.1100. A centre can exist down to 0.10 while projected rain needs 0.15. The old test dereferenced a missing final rain band. [TyphoonCoastSteps.cs](tests/Pickle.Steps/TyphoonCoastSteps.cs) still checks the first stripe. It now verifies dry endings disappear, requires a storm with trailing rain and checks the eye shrinks then vanishes (0.4615 → 0.2308 → 0). [Feature wording](Mod/Pickle/Features/typhoon-coast.feature) no longer calls this site 7.

Unrelated failure observed: One typhoon crosses two river colonies through two saves, landings and departures — skipped

The passage recorded one flood per colony, two letters, the landing/departure stages and the 8-day boundary before vanilla `PawnTextureAtlas.GC` logged an invalid map index for Fingerspike23970. Pickle failed the run. No retry or suppression.

**Weather tab.** `weather-tab` passed before and after landing (pickle-pxntxr9l). On 95142 in autumn, English (pickle-fx7_bom4 entry captures, pickle-j19_3_h7 in play), Simplified Chinese (pickle-qagyn3re) and Japanese (pickle-ecyf9g0f) showed the strong typhoon 11 hours after landing. Inspected 100% C, 125% F and 150% K, single and pinned with 284348. The arrival line stayed on the selected side, icons aligned, chart whiskers and the scrollable lower captions fit. In play each column showed its own forecast. Hiding the chart and locking storms showed the supplied Station reason in play. English entry lacks the 150% restricted capture. This is paired scale/unit coverage, not every permutation.

**Capture setup.** The profiles need the full native language folder names. Discarded English fallback runs pickle-pwmn5yjf and pickle-hl0a6b_y. After the language assertion, pickle-dtjv8b9f logged the Japanese 11-hour line but the GUI size stayed constant and no panel frames were saved. Both it and pickle-qml54okj timed out waiting for the inspect pane. Earlier English setup timeouts were pickle-0kmnzz8u and pickle-nwu7q623, then pickle-fx7_bom4 after landing. The existing terrain-page helper resolved the English in-play setup. The owner approved a foreground windowed capture. It passed, with 36 Japanese images and GUI dimensions 3200×1800, 2560×1440 and 2133×1200. No fallback run was needed.

**Landing and gameplay.** Scoped local features used only the checks below.

- `other-review` (pickle-683i3q7p, 4/5). On one development planet, every 97th tile screened for valid land gave 1,509 sites and 103 default dates. 1,366 (90.5%) showed some stripes worldwide and 8 (0.53%) had a local line. These observations share dates and a world. Landing on 19626 with a weak typhoon already overhead produced Rain from that same episode. No natural rainless path was found in 2,480 tile/season combinations. In `interaction-review` (pickle-mvv5s2zv), substituting GlacialPlain from 2278 on 95142 temporarily kept the real storm ID and stripe but gave an empty line. The original biome was restored.
- On 284348 a controlled day-one core with a winning flood roll exercised the real workers. After saving, reloading, briefly vetoing rain and resuming, one torrential letter, one river flood and one tornado warning remained. This checks eligibility and deduplication, not natural frequency. A staged squall issued one warning for two spawns. The existing preset capability check passed for all five presets without running the release matrix.
- The immediate neighbour search found no second eligible coast. Using the closest eligible coast 143054, `other-review.feature::Two alerts` passed (pickle-vos8aghv). Both sign rows had colony prefixes. Both under-one-hour countdown targets survived reload. The first action probe read an instance timestamp as static (pickle-mvv5s2zv). Corrected `interaction-review.feature::Alert actions` passed (pickle-mnu21a0p), with the bell timestamp advancing, 36 distinct pulse samples and three left-click handler calls jumping 284348 → 143054 → 284348. No audio recording or physical mouse test.
- `legacy-review` (pickle-wws9yj7q) passed both the neighbouring thunderstorm and long river storm through reload on player settings. The latter had a 7.8-hour torrential band and ended on time. Entering a starting page directly after live maps failed in the game date notifier. A fresh main menu for the remaining site check (pickle-u718edy0) showed Typhoons among the first six card candidates and matching climate text on rare sites 42 and 49 (49 inland), and west coast 1995. Panel data preparation took 44.9–53.9 ms there and 60.3 ms on temperate coast 95142. These are code timings, not end-to-end click latency. No screenshots were saved for the three additional sites.

**Timing.** Clear weather in pickle-nbgenbnd, eight alternating 600-tick samples per setting, median off → on. One map 0.041 → 0.041 ms/tick, three maps 0.064 → 0.067 (+3.9%, overlapping ranges). The 1% goal remains unconfirmed. After 620 warmup ticks, eight 600-tick batches with staged cores in pickle-683i3q7p measured 0.0597 ms/tick on one map and 0.0895 on three. All three had scheduled segments, but only two showed thunder at the end, so this is mixed load. No matched absent-mod baseline. The starting map with stripes took 1.54 s for 60 Pickle frames (about 39 frames/s), with four synchronous layer regenerations of 5.7–13.9 ms. Not a sustained play benchmark.

**Filters and compatibility.**

- `consumer-present` passed `consumer-smoke.feature::Bind the v1 API` (pickle-aiq1vdik) and `forecast-hooks.feature::Lock a section` (pickle-ta3ita3l).
- Scoped compatibility launches used `zsh .local/13/review/compat.sh '<profile>|<feature>.feature|0'` with the extra Workshop links. `typhoon-coast` passed separately with Realistic Rain (`review-rain`, pickle-bhngut10) and Weathering (`review-weathering`, pickle-jbmgssgn). Weathering had a fresh image. Exclude the stale Realistic Rain image from visual evidence. Weather Reimagined (`review-reimagined`, pickle-1auh17if) recorded one flood, 173 wet cells, one letter and the expected tint, but failed on vanilla `Tornado.Tick` logging “Tornado sustainer is null.” No evidence isolates the cause to Weather Reimagined.

Unrelated failure observed: Natural typhoon stripes and a controlled core at the river colony (Weather Reimagined, vanilla tornado audio) — skipped

- `filter-review` used copies of the Core + Odyssey site-filter profile. In pickle-2on3hcdq, Rim Embark's gravship and caravan search contexts returned exactly 3,373 and 3,331 typhoon matches respectively. These were in-game context and cache checks without flying, fuel range or a caravan trip. The overall scenario failed because a wind description was requested even on tiles with no Weather tab. In pickle-ztx_uods all six such tiles were sea ice and exposed no traits. All seven rain-season, swing and wind choices agreed at the remaining 112 sites with Terrain and WindTab descriptions. This compares the underlying descriptions, not a guarantee that every choice has one of the six visible cards.
- English at 125/150% (pickle-ztx_uods, 100% already recorded at filter support), Simplified Chinese (pickle-jgr8eym4) and Japanese (pickle-8kftoqx7) at 100/125/150% captured both filter menus. Local weather labels fit in the captured menus. The game's learning helper can overlap the top of the filter window.

**Inland wording.** `inland-review` passed (pickle-646yvb88). The [live tab on tile 31](.local/13/review/inland.png) showed “A passing front with rain or snow expected this evening” and “From passing fronts”, alongside an over-land wind and rare typhoons.

**Remaining before sign-off.** The [two-run investigation](#deferred-failure-investigation) cleared the Weather Reimagined scenario. The passage remains failed, [accepted by the owner](#passage-accepted). No large mod list was configured in the local test profiles. No Tilt the Planet! installation was found in the Mac Workshop library, and there was no Windows game environment for the release pass. The timing target, missing captures noted above, physical alert audio, very short notice from a newly formed storm, and natural incidence of rainless or early hazard crossings remain unconfirmed. No release or language-reader approval is implied. The temporary sources and feature files are archived in `.local/13/review/steps`. To reproduce those checks, restore the two .cs files to tests/Pickle.Steps and only the needed features to Mod/Pickle/Features, use a fresh capture directory, then build and run the matching filter. Use profile names `review-panel-ChineseSimplified`, `review-panel-Japanese` or `review-filter-<language>` as appropriate.

<a id="deferred-failure-investigation"></a>
### Deferred failure investigation · 20 December 2026 · Codex

One owner-approved windowed rerun per failure, seed 5122, RimWorld 1.7.5041 rev1065. The test assembly used temporary diagnostic copies of the steps, archived in `.local/13/review/diagnose`. No runtime mod changes, error allowances or changes to expected weather. The only retained change from this investigation is a wait in [CheckCoastForecast](tests/Pickle.Steps/TyphoonCoastSteps.cs). The standard assembly was rebuilt without diagnostics.

- **Weather Reimagined coast — passed 1/1** ([pickle-uxz1e5b7](.local/11a/pickle/pickle-uxz1e5b7/pickle-reports/summary.json), [log](.local/11a/pickle/pickle-uxz1e5b7/stdout.log)). Ran `zsh .local/13/review/compat.sh 'review-reimagined|typhoon-coast.feature|0'`. The failure in pickle-1auh17if came from test timing. Weather Reimagined's map-generation postfix queues WR_PreparingMap. RimWorld normally pauses and creates tornado sustainers through LongEventHandler.ExecuteWhenFinished. The test called DoSingleTick directly while that callback could not run. Vanilla Tornado.Tick logged a missing sustainer 7,326 times and UpdateSustainerVolume threw on four tornadoes. The rerun observed the active event, ForcePause true and a deferred callback before direct ticks. After waiting for the queue to drain, the callback had fired and ForcePause was false. All four tornadoes had sustainers. One flood, 173 wet cells, one letter, tint 0.85 and glow factor 0.55. No further compatibility change indicated.
- **Two-colony passage — failed 0/1** ([pickle-mqb4z497](.local/11a/pickle/pickle-mqb4z497/pickle-reports/summary.json), [log](.local/11a/pickle/pickle-mqb4z497/stdout.log)). Ran `zsh .local/11a/run.sh 'all-dlcs|@typhoon-passage|0'`. Weather Reimagined was absent. All six setup, reload and gameplay steps passed. The logged error prevented the final no-errors step. No atlas keys pointed to map index 1 after either reload or the original departure. On the first return, before storm arrival, the vanilla pawn texture atlas contained Trispike24284 with index 1, absent from both maps' AllPawns. After abandonment it was the only cached pawn still pointing to the removed index. Two more such entries accumulated on later visits. PawnTextureAtlas.GC queried Thing.Spawned after the map count fell to one and logged the invalid index, as with Fingerspike23970 in pickle-ss6x83p0. Both are Anomaly fleshbeasts. This isolates the observed error to vanilla pawn/atlas lifetime during the fixture's rapid generation and abandonment loop. It does not establish why the pawn was missing from the roster or whether normal gravship play reproduces it. No atlas clearing, log suppression or changes to the passage were made.

<a id="passage-accepted"></a>
**Owner decision · 20 December 2026 · two-colony passage accepted as a known test limitation.** Claude compared the recorded verdicts with 27 saved reports and reviewed the coast test change. No new mod bugs found, and no tests run. `@typhoon-passage` still fails its final no-errors step, after every gameplay step passes. The logged stack contains only RimWorld's own code, and Local Weather has no code that handles pawns. The test opens and abandons the same map repeatedly within seconds. Whether normal gravship play can cause the same error is unknown. Expect this scenario to keep failing in later runs, and don't rerun or debug it for this error alone. Any other failure in it still counts. The other [remaining checks](#deferred-live-4d8d81e) stay open. This is not release approval.

<a id="hidden-5-staged"></a>
**Hidden test upload 5 · uploaded by the owner · 20 December 2026 · staged by Claude.** Built from `128c583` for the existing hidden Workshop item [3855699905](https://steamcommunity.com/sharedfiles/filedetails/?id=3855699905). First upload under the name Local Weather and the new package ID. Includes `LICENSE` and a new `NOTICE.txt` with the source link.
- **Package:** `.local/release-stage/hidden-128c583/LocalWeather`, 1.7 MB with the preview, runtime files only. `LocalWeather.dll` SHA-256 is `d26ea520ac11352d4c053da1e86a68e603bc6e3720b5c65145abff995efa0b0f`.
- **Checks:** Release build with 0 warnings and 0 errors, and all XML parses. Runtime code, text and textures match `4d8d81e`, which had the [in-game checks](#deferred-live-4d8d81e). The package itself was not started in game. [Preview version 1](#preview-v1) was added later the same day at the owner's request, and matches the copy in `Mod/About`. Nothing else in the package changed.
- **Uploaded:** Steam's local log shows the upload finished `OK` at 18:18 with manifest `4537896559960267239`. The item page shows the new date, 1.835 MB and the animated preview. It is still hidden. Tag `v1.0.0-hidden.5` marks the commit with the uploaded preview. Its source differs from the uploaded build only by licence headers.
- **RimWorld's `Mods/PlanetsmithLocalWeather` link points back to `Mod/`.**
- **Steam text is out of date.** The upload left the title and description alone: the English is still from 14 December, and Japanese has no text, so Steam shows the English. Both are edited on the Steam page, one language at a time. Chinese wasn't opened.
- **Before the item goes public:** the GitHub repository is still private, so the source link doesn't work for anyone else yet.

<a id="standalone-hold"></a>
### Standalone on hold · 21 December 2026 · Codex

**Owner decision.** Keep Planetsmith required. Defer the provider refactor, vanilla climate reconstruction and physical atmosphere work in the [standalone proposal](docs/STANDALONE_PROPOSAL.md). The [1.1.0 release](#workshop-1-1-0) was verified. No open PRs were found at review.

**Recommended next work.** Collect Workshop reports on 1.1.x before retuning storms. Prioritize warning clarity, Windows verification and cases where storm cards, rain estimates or API flags still describe events suppressed by another weather mod. See [compatibility limits](docs/COMPATIBILITY.md). Consider [moving fronts](#later-fronts) as a separate feature for current players, subject to owner review.

**When to revisit.** Look for demand from existing colonies and users of other world generators. Before committing, resolve legacy-save API behaviour and estimate the cost of calibrating a second climate source on partial worlds. Advanced moisture simulation can remain experimental.

**Handoff.** Updated this plan and the proposal only. Documentation check via `git diff --cached --check`. No runtime changes, build or gameplay tests.

<a id="workshop-preview-9882747"></a>
**Preview image update · uploaded by owner and verified · 25 December 2026 · Antigravity.** Staged from `main` revision `9882747` (version `1.1.0` unchanged; no `src/` or gameplay changes) to `.local/release-stage/release-9882747/LocalWeather` (40 allowlisted files, 1,433,675 bytes, 13 valid XML files, manifest in parent directory). Clean `Release` build (`0` warnings, `0` errors; `LocalWeather.dll` SHA-256 `0f280f094fbc5f283bb92fcf79033f1c00999cc554832af10e7faaf7f55cf6d2`, differing from `003235e` only in the embedded commit hash and derived PE/MVID/PDB hashes). `About/Preview.png` is `725,122` bytes (< 1 MiB, animated GIF89a 640×360, SHA-256 `66b9433e5e89b7b0b4d8508b701a2c8c83da1ed1c38e6c7bac681adeaed89254`). `38/40` staged files are bit-identical to `release-003235e`.
- **Verified on Steam:** `GetPublishedFileDetails` for item `3855699905` confirms public `visibility: 0`, `time_updated: 1798131975` (`2026-12-25T02:06:15+09:00`), manifest `6281723889918204610`, `file_size: 1590948`, and updated `preview_url`. Local subscribed copy had not synced the two updated files yet at check time (`38/40` matched `release-9882747`). Confirmed `Mod/About/PublishedFileId.txt` is `3855699905`.
- **Wrap-up:** Restored and verified `RimWorld.app/Mods/PlanetsmithLocalWeather` → `/Users/ong261548/Projects/local-weather/Mod`. Release tag `v1.1.0` remains at `003235e`.

<a id="workshop-1-1-0"></a>
**1.1.0 · published by owner and verified · 21 December 2026 · Codex.** Previous typhoon work and spacing fix pushed to main through 17c3228. No open PRs or listed GitHub runs. Owner reviewed the ship and alert screenshots. The separate ForestRainCounts failure is recorded below. Workshop item [3855699905](https://steamcommunity.com/sharedfiles/filedetails/?id=3855699905) is public and updated.
- Release revision `003235e`, RimWorld 1.7.5041 rev1065. `/opt/homebrew/opt/dotnet@10/bin/dotnet build src/LocalWeather.csproj -c Release --no-restore -p:UseSharedCompilation=false` clean. Fresh stage `.local/release-stage/release-003235e/LocalWeather` from tracked About, LoadFolders, 1.7/Patches, Languages, Textures, NOTICE, LICENSE and the compiled DLL. Includes 1.7/Patches/WeatherTab.xml missing in both the previous stage and local Workshop copy. ElementTree parsed 13 XML files. Verified mod and item IDs, 1.1.0 metadata, load folders and 979,026-byte preview. Reviewed 40 files, 1,687,579 bytes, no test or reference assemblies. SHA-256 manifest in parent directory. DLL SHA-256 `4bf9dab98659a76e75d2d7dbd4084e31456a7a34bfa046f56805b375fb230b7f`. No additional simulations, full suite or post-spacing screenshots.
- Confirmed game closed and switched the verified RimWorld.app/Mods/PlanetsmithLocalWeather symlink from this checkout's Mod/ to the stage. [Update notes](docs/workshop/update-1.1.0.txt) and three description drafts prepared.
- Steam logged upload OK at 17:17:12 JST on 21 December 2026. GetPublishedFileDetails confirmed public visibility 0, time_updated 1797841032, manifest 864304808256529011 and 1,844,852 bytes. The subscribed copy reports 1.1.0 and the same manifest. All 40 release file checksums matched in both the stage and subscribed copy, including the Weather tab patch. Restored and verified RimWorld.app/Mods/PlanetsmithLocalWeather → /Users/ong261548/Projects/local-weather/Mod. Release tag v1.1.0 points to 003235e, the staged revision.

<a id="forecast-spacing"></a>
**Forecast circle spacing · 21 December 2026 · Codex.** Owner reviewed windowed captures of 2f14d0f (pickle-ir7a0rqu, site 338945, 43 h of tracking). TyphoonWorldLayer now skips a proposed circle if it would overlap any earlier mark on the same track, including the centre dot, with 0.10° clearance. Applies to both map views. The rain outline still uses every hourly sample. Release build via `/opt/homebrew/opt/dotnet@10/bin/dotnet build src/LocalWeather.csproj -c Release --no-restore -p:UseSharedCompilation=false` clean. No new screenshot or regression runs for this layout change. Next is Workshop staging.

<a id="typhoon-symbols"></a>
**Typhoon centre symbols · 21 December 2026 · Codex.** Follows 4d58aa0. TyphoonWorldLayer uses a solid white strength-scaled dot even without a core. Forecast circles grow with lead time and connect via two spherical tangents, all at 58% opacity. Updated [map notes](docs/TYPHOON_OUTLOOK.md#current-map-symbols--21-december-2026) and the EN, JA and zh-Hans landing legend. No changes to weather or contact times.
- `/opt/homebrew/opt/dotnet@10/bin/dotnet build src/LocalWeather.csproj -c Release --no-restore -p:UseSharedCompilation=false` passed with 0 warnings and errors. ElementTree parsed the three LocalWeather.xml files. No live screenshots or regression runs for this revision. Next is owner review of the connectors and contrast.

<a id="typhoon-rate"></a>
**Formation target and colony forecast · 21 December 2026 · Codex.** [Rate and forecast rules](docs/TYPHOON_OUTLOOK.md#formation-rate-and-forecast-window--21-december-2026). TyphoonSchedule and TileTyphoons weight formation chances by the full seasonal cycle and mapped area. TyphoonNotice and TyphoonWorldLayer use the latest loss time among current contacts. ForecastHours now caps that window (default 120, 0 disables projections). Updated API notes and integration expectation.
- Archived replay in `.local/11g-typhoon/rates` via `YEARS=51 /opt/homebrew/opt/dotnet@10/bin/dotnet run --project Replay.csproj -c Release --no-restore -p:UseSharedCompilation=false -- local-weather-11-dev local-weather-parity-beta local-weather-11-dev-earth40 local-weather-parity-beta-earth40` (one leading year, rates.log and final.log). 9,065 formations in 200 planet-years. No live annual count or partial-world calibration.
- Release runtime and helper builds clean. Windowed `run_pickle.py --profile .local/radar/profile --reports .local/formation-map/reports --filter radar-shot.feature --minutes 6` passed 1/1 (pickle-ctd3yuwj). Core, Balanced, local-weather-11-dev at 100%. Reviewed .local/formation-map/{group0,group1,ship,alert,colony,gone}.png. At tile 338945 the warning storm had 43 h of contact and 65.83 h of travel remaining. Temporary capture helper removed. No regression runs or multi-colony checks. Next is owner review of the screenshots.

<a id="typhoon-lifetime"></a>
**Variable typhoon pacing and tracking · 21 December 2026 · Codex.** Previous map work committed through f77b190. No open PRs or listed runs. [Model and measurements](docs/TYPHOON_OUTLOOK.md#tracking-and-lifetime--21-december-2026). Extended TyphoonSchedule to 14 days, shared distance/time interpolation across projections, collisions and centres, climate grid through 63°. Same strength equations and 12 h warning. TileTyphoons/TyphoonNotice reconstruct outgoing range for each colony. Ship map and StormPreview capped at 120 h. Updated API notes, EN/JA/zh-Hans tooltips and affected test expectations. Calendar changes can move storms in existing saves.
- Saved-data calibration in `.local/11g-typhoon/lifetime` via .NET 10 `dotnet run --project Replay.csproj -c Release -- local-weather-11-dev local-weather-parity-beta local-weather-11-dev-earth40 local-weather-parity-beta-earth40` (baseline.log, extended.log, paced.log). Mean 3.75 → 5.11 days, 6,137 → 5,682 storms across 80 planet-years. No strength retuning.
- Three XML files parsed with ElementTree. `/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore -p:UseSharedCompilation=false` clean including runtime. Isolated `Replay.csproj -- reach` passed, 220 storms and 446,484 hits, zero missed. Windowed Core `run_pickle.py --profile .local/radar/profile --reports .local/11g-typhoon/lifetime/reports --filter typhoon-outlook.feature --minutes 6` ([log](.local/11g-typhoon/lifetime/reports/pickle-wew7und5/stdout.log)) 0/1. Calendar and 34 contact endpoints matched on reload, 20 retained after passage. 11 meetings in 40 years. The independent ordinary rainfall check stopped the scenario before later synthetic assertions. No retry, suite, live visual check or old-save migration check. Next is owner review of pace and frequency.
- Unrelated failure observed: ForestRainCounts — skipped

<a id="typhoon-map-trial"></a>
**Five-day ship forecast · 21 December 2026 · Codex.** Replaces the centreline and future dots with dashed white circles for possible core weather and a red outline around the hourly rain discs. TyphoonWorldLayer uses TyphoonTrack's offshore strength falloff and adds 0.2° × days² to both radii for illustrative uncertainty. Inland attenuation can reduce actual effects. Existing five-day maximum now capped explicitly at 120 hours, ending earlier at dissipation. EN/JA/zh-Hans notes updated. No change to alerts, tracking or simulation.
- Release build via `/opt/homebrew/opt/dotnet@10/bin/dotnet build src/LocalWeather.csproj -c Release --no-restore -p:UseSharedCompilation=false` clean. ElementTree parsed all three LocalWeather.xml files. No live visual or regression run for this revision. Next is owner review of circle spacing and spread.


**Alert-based map · 21 December 2026 · Codex.** Supersedes the 600 km trial. TyphoonWorldLayer now uses TyphoonNotice's cached outlook for each colony. Show current and warned storm IDs, never the 36-hour hints alone. No range ring or toggle. Ship forecast has a dashed centreline, widening dashed position circles and red border, schematic only. ForecastHours default changed from 6 to 0, positive overrides still supported. Updated API notes, integration expectation and EN/JA/zh-Hans text.
- Release build via `/opt/homebrew/opt/dotnet@10/bin/dotnet build src/LocalWeather.csproj -c Release --no-restore -p:UseSharedCompilation=false` and steps clean. Three XML files parsed with ElementTree. Same windowed visual fixture below with `--reports .local/alert-map/reports`, pickle-5hapw8kd 1/1 passed. Reviewed .local/alert-map/{ship,colony,warning,arrival}.png. Hidden at landing, visible with warning and on arrival. Capture advanced 53 ticks during framing, so before.png also shows the warning. Exact tick unverified. Removed temporary helper. No other scenarios run. Next is owner review of ship forecast.


**600 km revision · 21 December 2026 · Codex.** Owner requested a smaller range, thinner rim and more transparent fill. TyphoonWorldLayer now uses 5.4° for detection, 0.08° for rim width, 78% rim opacity and 16% fill opacity. Whole circles switch together on centre crossing. No mask or toggle. Ship forecast unchanged.
- `/opt/homebrew/opt/dotnet@10/bin/dotnet build src/LocalWeather.csproj -c Release --no-restore -p:UseSharedCompilation=false` clean. Same visual setup as below with `--reports .local/radar600/reports`, pickle-ie31to4h 1/1 passed. Reviewed .local/radar600/{ship,near,before,after}.png. Whole disc disappears at the sampled 5.451° exit. Temporary capture step removed. No regression runs. Owner to judge the abrupt cutoff and need for a toggle.


**Post-release typhoon map trial · 21 December 2026 · Codex.** 1.0.0 published, main clean at ecb2493, no open PRs or listed runs. Earlier accepted deferrals stand. Owner wants to judge the 1,500 km trial visually before choosing a final range. TyphoonWorldLayer draws offshore rain radius as a schematic red disc and white centre, with forecast marks along the existing track. These marks do not measure probability. TileTyphoons shares surface coordinates with the forecast. Landing retains global paths and the existing information rule. Each surface home detects centres within 13.5° and shows the whole disc. Map default remains 6 hours, warning up to 12 hours. No weather, save or research changes. Updated EN, JA and zh-Hans text.
- Release build via `/opt/homebrew/opt/dotnet@10/bin/dotnet build src/LocalWeather.csproj -c Release` clean, three LocalWeather.xml files parsed with ElementTree. Windowed visual capture only via `run_pickle.py --profile .local/radar/profile --reports .local/radar/reports --filter radar-shot.feature --minutes 5`, local-weather-11-dev, 50%, Balanced, Core, 1/1 passed (pickle-ik1hbsyw). Reviewed .local/radar/{ship,colony,near}.png. Smooth fill, visible terrain, short six-hour track. Temporary capture helper removed from mod. No gameplay, compatibility or regression runs. Next decision is range and whether to keep the ring always visible.

<a id="public-release-1-0-0"></a>
**Public release 1.0.0 · uploaded and published by the owner · 21 December 2026 · staged by Antigravity.** Built cleanly in `Release` from `8792142` (0 warnings, 0 errors) and staged to `.local/release-stage/release-8792142/LocalWeather` (1.7 MB, allowlisted runtime files only; `LocalWeather.dll` SHA-256 `388360ca4ae0d4f9fc451a3bbc335e098dbd5f7456b9520d1bbd1c46b0d4f3b5`; `Preview.png` 979,026 bytes; all XML valid) for existing Workshop item [3855699905](https://steamcommunity.com/sharedfiles/filedetails/?id=3855699905).
- **Verified on Steam:** Steam's local upload log recorded `OK` at `06:08:16` with manifest `5783885575328397954`. Steam's public `GetPublishedFileDetails` API confirms item `3855699905` (`Local Weather`) is now **Public** (`visibility: 0`), `file_size: 1834667`, `hcontent_file: 5783885575328397954`, `time_updated: 1797800896` (2026-12-21 06:08:16 JST), tagged `Mod` and `1.7`, with the updated BBCode description and 6 personal Steam Artwork GIF embeds.
- **Descriptions:** Updated [description.en.txt](docs/workshop/description.en.txt) (6,698 bytes), [description.zh-Hans.txt](docs/workshop/description.zh-Hans.txt) (6,972 bytes), and [description.ja.txt](docs/workshop/description.ja.txt) (7,169 bytes, tightened under Steam's 8,000 UTF-8 byte limit) with all 14 SHA-1-verified Steam Artwork GIF URLs.
- **Wrap-up:** Confirmed `Mod/About/PublishedFileId.txt` is `3855699905`, pointed `RimWorld.app/Mods/PlanetsmithLocalWeather` back to `Mod/`, and tagged `v1.0.0`.

<a id="preview-v1"></a>
**Preview image · version 1 accepted by the owner · 20 December 2026 · Claude.** [Preview.png](Mod/About/Preview.png) is an animated GIF under a `.png` name: 640 × 360, 90 frames, 9 seconds, 979,026 bytes. The title page cycles through the three languages beside real footage of the mod's thunderstorm, sandstorm and snow, reused from the 11e look tests with brightness, contrast and colour raised.
- **Checks:** decodes in ffmpeg, macOS and Chrome. Two builds gave identical files. The first frame's left page matches the approved still apart from edge smoothing.
- **On Steam:** animates in the item list and on the item page. RimWorld's own mod list is not checked.
- **Accepted weakness:** no pawns, so the places look dead. Ideas for version 2 are in the showcase plan.

**Showcase plan.** `docs/SHOWCASE_PLAN.md` on the `showcase-capture` branch covers the video, animated preview, description GIFs and gallery.

<a id="dynamic-wind-proposal"></a>
### Dynamic wind proposal · 25 December 2026 · Codex

[Consolidated proposal](docs/DYNAMIC_WIND_PROPOSAL.md) replaces the separate brief and reviews at `ffa3627`, `3a637c3` and `1f942b3`. The owner selected five layers, controlled hybrid weather, educational cloud cues and three atmospheric heights for offline comparison.
The owner cleared 1.1.x polish. Windows verification and forecasts for storms suppressed by other mods remain carried forward. Planetsmith stays required and standalone remains on hold.
Checked the installed Real Earth (Worldbuilder) preset, climate files and assembly against Planetsmith 2.3.1 and Local Weather 1.1. Its saved terrain bypasses Planetsmith generation. Live compatibility remains untested.
Documentation only. Checked local Markdown links and staged whitespace. No build, regression tests or game launch. The owner chose the [order for demonstration A](docs/DYNAMIC_WIND_PROPOSAL.md#demonstration-a-in-order) on 25 December 2026. Build and review the basic wind model on Planetsmith exports first, compare the same model with Real Earth offline, then check changes on reserved procedural worlds. Live adapter support remains a separate decision.

**Phase 1 planning handoff · 25 December 2026 · Codex**
- Formalized [1A–1E](#atmosphere-phase-1) and preserved the remaining assignments at roadmap level. The proposal points to §5 for ownership.
- Checked Markdown links, stage assignments and staged whitespace. Documentation only. No build, gameplay checks or offline runs.
- Next is [1A with Antigravity](#atmosphere-1a) on the owner's launch. Start with the 11-dev family and keep parity-beta reserved for Codex in 1E.

<a id="later-fronts"></a>
### Later ideas · weather fronts and forecasting · 20 December 2026

Historical ideas. The [consolidated proposal](docs/DYNAMIC_WIND_PROPOSAL.md) now covers fronts and forecasting.

1. **Real moving fronts.** The original preference was to save these for standalone. The [21 December recommendation](#standalone-hold) is to consider them independently. Lines that sweep from west to east, with a wind shift and a temperature drop behind a cold front. This is a new storm system, similar in size to the typhoon tracks. It doesn't depend on being standalone, so it could also come earlier as an update to Local Weather.
2. **Longer forecast, for the weather technology mod.** Extend the Weather tab's two-day outlook for fronts and other regional storms. Their calendar comes from the world seed, so future storms are already known.
3. **World map radar, for the weather technology mod.** Show where regional storms are, as the stripes do for typhoons. See the [existing hooks](#hooks-for-a-later-weather-technology-add-on--19-december-2026).

**How fronts work now.** Planetsmith has none. `StormSchedule` places each one as a fixed circle, 7–12° in radius, for 11–24 hours: foggy rain, rain, then foggy rain, or snow when cold. Every tile it reaches starts at the same moment. It doesn't move, shift the wind direction or lower the temperature.

**Limit on any forecast.** The game chooses its ordinary weather only when the previous weather ends, so only scheduled storms can be forecast ahead.

## Appendix A · Dependency and mod compatibility notes

### Planetsmith 2.3 and the Settlements Addon · 16 December 2026 · Claude

The owner asked whether [Planetsmith - Settlements Addon](https://steamcommunity.com/sharedfiles/filedetails/?id=3856908241) ([source](https://github.com/aspctt/planetsmith-addon-settlements), GPL-3.0, 1.0.1) needs factoring in. Read its README, About.xml and land survey source, the Planetsmith 2.3.0 and 2.3.1 release notes and the [guide](https://aspctt.github.io/planetsmith/). Not installed or run.

- **The addon itself: no conflict expected.** It replaces faction settlement placement and road layout during world generation. Its land survey reads `tile.temperature`, `tile.rainfall` and `GenTemperature.SeasonalShiftAmplitudeAt`. Local Weather patches none of these, and nothing of ours runs during world generation. Add it to the 10g settlement-parity row, absent against present, as a confirmation.
- **Planetsmith 2.3.x is out, but this Mac still has 2.2.1.** The addon requires 2.3.0 or newer. 2.3.0 says worlds generate exactly as in 2.2.1, and 2.3.1 changes only height-limited biomes. Local Weather's tests and the Task 10 evidence so far are on 2.2.1. Once the Workshop copy updates, rerun the pure checks, the wind-direction scenario and the Core regressions before 10c.
- **Our interfaces are now documented.** The 2.3.0 guide lists the five members Local Weather relies on beyond the eight cache fields: `PlanetsmithWorldComponent.Settings.tuning`, `MonsoonPass.RainfallAt`, `GenerationContext.UNSET_SEASONAL_TEMPERATURE`, `WindModel.PrevailingWind` and `PlanetsmithClimateCache.StormTrack`. It promises that names and meanings stay, and that values never change on an existing world. This closes the 14 December risk about undocumented members. The guide gives no wind speed, which matches 10b.
- **Opportunity for the owner to consider.** Planetsmith 2.3.0 lets mods register as addons, with per-planet settings behind a button in the Planetsmith window (kept in presets and saves) and extra world map modes. A Local Weather map mode, for example seasonal rain or wind exposure, would show the weather while choosing a site, which serves the landing-screen goal. Per-planet settings would change the current rule that settings apply across saves. Neither is planned yet.
- **Compatibility list.** The guide names Settlements Addon as made for Planetsmith and Realistic Planets and Tilt the Planet as incompatible. It does not mention Atmosphere Overhaul.

### Weather mods survey and two more incompatibilities · 16 December 2026 · Claude

**Survey.** At the owner's request, before Task 10 continues, Claude surveyed the 1.6/1.7 weather mods on the Workshop: [WEATHER_MODS_SURVEY](docs/WEATHER_MODS_SURVEY.md). No surveyed mod reads Planetsmith or changes weather per tile, and none forecasts at landing. Every one that changes weather odds uses a per-biome calendar-season table. Ideas recorded there for later decisions: a Planetsmith world map mode to make wind visible, storm seasons from the saved `StormTrack` for Task 11, and a short in-colony seasonal outlook. Not yet checked: Workshop comments (HTTP 429), WeatherControl's patches (not decompiled), and Predictable Weather and Dynamic Atmosphere alongside Local Weather in game.

**Owner decision.** Declare Seasonal Weather (Continued) (`Mlie.SeasonalWeather`, 2045114229) and Nature's Pretty Sweet: Weather Effects (`Hali.NPSWeatherEffects`, 3838152996) incompatible, the same way as Atmosphere Overhaul. Both rewrite the shared biome weather list by calendar season, so our seasonal rain would stack a second season on top. NPS does this without patching the game's weather method, so `RainCompatibility` cannot detect it and the Weather tab would describe whichever season list it last installed.

**Done.** [About.xml](Mod/About/About.xml) lists both under `incompatibleWith` and names them in the description. [IncompatibleMods](src/Bootstrap/IncompatibleMods.cs) now keeps one table of declared mods and opens one notice per launch listing each active mod with its own keyed reason. The [Pickle step](tests/Pickle.Steps/IncompatibleModsSteps.cs) checks the detected list against `ModsConfig` and the combined text. [COMPATIBILITY](docs/COMPATIBILITY.md#incompatible-mods) records both. Gameplay is unchanged.

- Clean Release build of runtime and steps, zero warnings. 3,803 pure checks passed.
- `zsh .local/wind/run-incompat.sh seasonal/incompatible-mods ao/incompatible-mods core/incompatible-mods` on Mac, windowed 1.7.5028 rev893, Planetsmith 2.2.1, Pickle seed 5122. `run-incompat.sh` is `run-ao.sh` plus temporary links to 2045114229 and 3838152996. The `.local/wind/seasonal` profile is the AO profile with both mods in place of Atmosphere Overhaul. [Both mods](.local/wind/pickle/pickle-lz5ocyuc) logged one warning and opened one notice naming both ([screenshot](.local/wind/pickle/pickle-lz5ocyuc/pickle-reports/screenshots/manual--incompatible-notice--step0.png)). [Atmosphere Overhaul](.local/wind/pickle/pickle-qt2icxjq) opened one notice naming it. [Core](.local/wind/pickle/pickle-j9r21_m4) had none. Each 1/1, exit 0, no errors.
- **Gaps.** Each new mod was not tested alone or with Atmosphere Overhaul at the same time. No normal launch without Pickle, no Windows run. Text is English only until Task 13.

<a id="task-11-predictable-evidence"></a>
### Predictable Weather and Dynamic Atmosphere in game · 16 December 2026 · Claude

**Owner request.** Test both alongside Local Weather. New [scenario](Mod/Pickle/Features/neighbour-mods.feature) and [steps](tests/Pickle.Steps/NeighbourModsSteps.cs) read both mods by reflection only. Profiles `.local/wind/pw` and `.local/wind/da` are the core profile with one mod after Planetsmith. `run-neighbours.sh` is `run-ao.sh` plus links to 3854587272 and 3808191148. Mac, windowed 1.7.5028 rev893, Planetsmith 2.2.1, seed 5122, Balanced.

**Selected runs.** neighbour-mods with each mod, then weather-odds, live-weather and the season-change colony (live-notice) with each mod. Skipped daily temperature, Weather tab and Terrain UI, because the hook check shows neither mod patches those methods.

| Run | Predictable Weather | Dynamic Atmosphere |
|---|---|---|
| neighbour-mods | [Passed](.local/wind/pickle/pickle-k5spjpe3) | [Passed](.local/wind/pickle/pickle-8c4czjbv) |
| weather-odds | [Failed](.local/wind/pickle/pickle-ihk8u45d), test assumption | [Passed](.local/wind/pickle/pickle-czo8kiql) |
| live-weather | [Failed 2/2](.local/wind/pickle/pickle-0qcc18sg), test assumptions, then covered by the settle step | [Passed 2/2](.local/wind/pickle/pickle-qs9y8oxh) |
| live-notice | [Passed](.local/wind/pickle/pickle-x25nh2yw) | [Passed](.local/wind/pickle/pickle-bgeydr87) |

The run script prints FAILED for neighbour-mods only because each profile skips the other mod's scenario. No errors were logged in the passing runs.

**Predictable Weather.** Prefixes `ChooseNextWeather`, `StartInitialWeather` and `StartNextWeather`. None of Local Weather's hooks. Rain numbers stay on.

- Its queue is rolled through the game's own chooser, so all 60–65 odds reads matched the game, with rain ×1.659 in the warmest month and ×0.341 in the coldest.
- Each weather is rolled when it joins the queue. Over 12 days at the default 7-day forecast, weathers rolled during play started 7.49–8.39 days later. The means were 7.85 and 7.45 days in two runs, about 45° of the local season. Local seasonal rain, and the Weather tab's quadrum numbers in practice, lag by that much. Season letters follow the clock, so they come about a week before the rain changes.
- A newly settled map's first queue (5 entries) was rolled on the generation thread, where Local Weather keeps the game's odds. All came from the biome's own list, so its temperature-only fallback did not fire. Local effects begin about a week after settling.
- The weather-odds and live-weather failures come from the tests calling `ChooseNextWeather` directly. Predictable Weather answers from its queue without drawing random numbers, so the random-draw comparison and the storm seed search fail, and the opening-odds probe sees nothing. Gameplay is not affected.

**Dynamic Atmosphere.** Patches `WeatherEventMakerTick` (lightning placement), `DrawAllWeather`, `GameConditionManagerDraw`, `RoofGrid.SetRoof`, two global control panels and `UIRootUpdate`. None of Local Weather's hooks. All selected regressions passed.

- At colony tile 33113 Planetsmith's prevailing wind comes from the east (octant 2). Dynamic Atmosphere's `Api.PlanetWindAt` returned (0.385, −0.090) and its map wind (0.786, 0). Read as x east, y north, its wind blows toward the east, opposite to Planetsmith's. The convention is assumed, and a still screenshot cannot show drift.

**Owner decision · 16 December 2026.** Document Predictable Weather's lag as a known limitation. Do not compensate for it in code. **Deferred by the owner on 16 December 2026:** Dynamic Atmosphere, to revisit later. The owner's view is that players should not load two atmospheric simulations, so a later decision may declare it incompatible. Until then it stays listed as compatible.

**Gaps.** One seed and one colony each. Forecast length other than 7 days, reload, Windows and both mods together were not tested. Dynamic Atmosphere's hurricanes were not triggered.

## Appendix B · Early baseline reviews (13 December 2026)

### Addendum — review by Claude, 13 December 2026

Review only. Nothing has been built or tested in the game. The sections above are unchanged; where this addendum suggests something different, it is a recommendation until the owner accepts it.

#### A. Confirmed

- The weather, sun-cycle, season-cycle and Terrain tab methods in §6 exist as described. The files holding them are identical in the Job Posting decompile and the Glycogen decompile.
- `python3 weather_sanity.py` reproduces the figures in `design_review.md`.
- The signed seasonal offset divided by the absolute amplitude gives +1 at local summer in both hemispheres, so no second flip is needed.
- `Mod/1.7/Assemblies/Planetsmith.dll` is present in the Planetsmith checkout, so the compile reference works.

#### B. Before or during task 01

1. **Git.** The folder was not a repository. It now is, on `main`. **Owner decision, 13 December 2026:** Claude, Codex and Antigravity work on one shared version, so §9 applies. Because they share one folder, recommended practice is one tool editing at a time: check `git status` and the latest handoff entry before starting, then commit the work and add a handoff entry before another tool takes over. If two tools need to work at once, give the second its own branch in a separate git worktree.
2. **Planetsmith is not installed in the game on this Mac.** It is in neither the Workshop folder (item 3773634615) nor RimWorld's `Mods` folder. Subscribe to it or link the checkout's `Mod` folder before the load test.
3. **Correction to §3: .NET 10 is installed.** SDK 10.0.404 and runtime 10.0.15 are at `/opt/homebrew/opt/dotnet@10`. The default `dotnet` command shows only .NET 11. Exact-target tests can run here.
4. **Start from a working build setup.** Glycogen already builds for 1.7 on this Mac. Reuse its `Directory.Build.props`, project files and test project layout. It compiles as `net8.0` against the .NET 10 reference assemblies; plain `net10.0` with the .NET 10 SDK should also work, but has not been tried here.
5. **Name the in-game test tools.** Use Pickle and Quickstarts (both installed), with a separate save folder through `-savedatafolder` so the owner's mod list is untouched. Both need RimLogging. Planetsmith's `tests/Run-Tests.ps1` is written for Windows paths and `RimWorld.exe`, so it needs porting before use on this Mac.
6. **Licence.** §3 leaves this open. Planetsmith is GPL-3.0-or-later and this mod links to it. **Owner decision, 13 December 2026:** GPL-3.0-or-later. The licence text is in [LICENSE](LICENSE). Publish the source with the first public build.

#### C. During tasks 02–06

7. **The rain effect may be too subtle to notice.** The sanity script reports 30-year averages, but players see one year at a time. Re-running its `trial` model with `YEARS = 1` and 3,000 seeds per row gave:

   | Annual mm / strength | Monsoon share | Mean summer minus winter rainy time | Years with a wetter summer |
   |---|---:|---:|---:|
   | 1,400 / 1.0 | 1.00 | 12.2 points | 88% |
   | 2,000 / 0.75 | 0.53 | 7.3 points | 74% |
   | 2,600 / 0.6 | 0.32 | 5.1 points | 66% |
   | 2,000 / 0 (control) | 0 | 0.5 points | 52% |

   This is the same simplified model, with the limits listed in `design_review.md`. Planetsmith adds monsoon rain on top of a tile's other rain, so a share of 1.0 needs almost no other rainfall and is probably rare. In task 02, record the real spread of rainfall, strength and share over several worlds. Before fixing the presets in §7, add a one-year target, such as the share of years in which summer is clearly wetter at a strong monsoon site.
8. **Keep the API internal until task 06.** No other mod uses it yet, and a public v1 is hard to change. Build the tile reader in task 02 as internal code, then publish only what a real consumer needs.
9. **The landing preview overlaps with Planetsmith.** Planetsmith already postfixes `WITab_Terrain.ListTemperatureDetails` and lists climate zone, moisture, distance from the sea, wind, monsoon, rain shadow and coastal current. Add only what those mean in play, such as "Expect dry winters", and check the line order with both patches active.
10. **Read each Planetsmith array once per query.** World generation runs on another thread, and the arrays can be replaced when the world changes. Copy the array reference to a local variable, check it, then read from it, as `PlanetsmithSeasons.TryGetSwing` does.

#### D. Workflow rules to carry over

- Before starting a new task group, check earlier ones for open items, report them to the owner, and wait for an answer if anything is open.
- Normal work stays on `main`. Showcase capture code lives only on `showcase-capture`, which is never merged into `main`.
- Choose test runs by what a change affects, rather than rerunning everything.
- The owner does the Steam Workshop upload. Tools only prepare the files and change notes.

#### E. Open questions

- For the Planetsmith author: are seasonal weather changes planned in Planetsmith itself, and will the public climate fields stay stable?

---

### Addendum — review by Antigravity, 13 December 2026

Review only, cross-checked against the local Planetsmith 2.0.1 checkout (`../planetsmith`). No code was written and no game tests were run. The sections above are unchanged; items below are recommendations until the owner accepts them.

#### A. Verified against Planetsmith 2.0.1 source

1. **`CoastalAnomaly` semantics and biome mismatch for coastal fog.**
   - In `OceanCurrentPass.cs`, `CoastalAnomaly` is a dimensionless value in `[−1, +1]` (not °C, despite a stale comment in `PlanetsmithClimateCache.cs`), and is stored **unscaled** by `context.Tuning.coastalInfluence` (same pattern as `MonsoonStrength`). Decide whether fog should scale continuously with `coastalInfluence` or only gate on `> 0`.
   - More importantly, negative `CoastalAnomaly` only occurs on subtropical offshore-wind upwelling coasts (`12°–38°` latitude, ≤3 tiles inland), where `OceanCurrentPass` also suppresses rainfall by up to 55%. Those tiles skew heavily toward Desert/ExtremeDesert (where Core `Fog` is ineligible) or AridShrubland, while cool humid maritime coasts (`Cfb`/`Cfc`, onshore winds) have **positive** `CoastalAnomaly`. In task 02, sample how many `CoastalAnomaly < 0` tiles actually land on biomes with eligible `Fog`, and decide whether coastal fog should remain upwelling-only or also cover cool onshore maritime coasts.
2. **Do not gate seasonal rain on `PlanetsmithSeasons.IsActive`.**
   - §4 says *"Check the active seasons separately for seasonal effects."* In `PlanetsmithSeasons.cs` and `ModCompatibility.cs`, Planetsmith intentionally leaves `IsActive == false` whenever Realistic Axial Tilt is installed (even though `MonsoonPass` still runs using RAT's axial tilt and `KoppenMapMode.cs` still classifies monsoons via `GenTemperature.SeasonalShiftAmplitudeAt`).
   - Gating seasonal rain on `PlanetsmithSeasons.IsActive` would silently disable monsoons for Realistic Axial Tilt users and for older saves that carry `PlanetsmithClimateCache` without the seasons flag. Derive seasonal phase directly from `GenTemperature.OffsetFromSeasonCycle` / `|GenTemperature.SeasonalShiftAmplitudeAt|`, using a small amplitude guard (e.g. `0.05–0.1°C`, lower than `KoppenMapMode`'s `1°C` threshold so low-tilt tropical monsoons are not zeroed out).
3. **Settlement timing (task 03) and partial-failure guards.**
   - `PlanetsmithGeneration.RunPostTerrain` stores `PlanetsmithClimateCache` at the end of `WorldGenStep_Terrain` (before `WorldGenStep_Factions`), so the cache is expected to be populated by first NPC settlement placement unless another mod reorders generation steps. Task 03's probe is still useful to confirm this with Location Matters active.
   - `RunPostTerrain` catches per-pass exceptions and still calls `PlanetsmithClimateCache.Store(context)`, so a failed pass can leave default placeholders (such as `GenerationContext.UNSET_SEASONAL_TEMPERATURE = 999f`). Also null-check `PlanetsmithWorldParameters.Active` and `.tuning` (`GenerationContext` itself falls back with `world.tuning ?? new ClimateTuning()`).

#### B. Design and math items to resolve in tasks 04–07

4. **Avoid `WorldComponent`, `MapComponent`, and `GameComponent` for caching.**
   - RimWorld automatically instantiates and serializes every concrete `*Component` subclass into save XML even with an empty `ExposeData()`, which produces red load errors if the mod is later removed. To meet §1/§8 (*"no new save references"*, clean add/remove), keep any derived caches in static state keyed on `Find.World` and `object.ReferenceEquals` against a Planetsmith cache array (e.g. `PlanetsmithClimateCache.Continentality`) rather than adding a RimWorld component.
5. **Resolve the mean-preservation contradiction in §6 temperature limits.**
   - §6 specifies both *"optional asymmetric °C limits on the amplitude change"* and *"Keep one scalar for the entire cycle to preserve its mean."* A single scalar scales day and night symmetrically and preserves the 24-hour mean; asymmetric day/night °C limits shift the mean. Choose either a symmetric `±Δ°C` amplitude cap (preserving the mean) or explicitly document the mean shift if an asymmetric frost floor is preferred.
6. **Cold dry interiors and `AridityIndex` in the temperature formula.**
   - `AridityPass.cs` clamps biotemperature at `0°C` with a `60 mm` minimum evaporation floor, so sub-freezing dry interiors saturate toward `AridityIndex = 3.0` (maximum humid) and get `0` from `1 − clamp01(aridity / 0.8)`. Document this as expected behavior (helpful for cold-biome survivability) so it is not misread as a bug during task 07.
7. **Freezing-winter monsoon asymmetry (`Cwa`/`Cwb`/`Dwa`/`Dwb`).**
   - Scaling `Rain`, `FoggyRain` and `RainyThunderstorm` while leaving `SnowGentle` and `SnowHard` unchanged means monsoon tiles with sub-zero winters get wetter summers without drier winters (since vanilla already zeroes rain below freezing). In tasks 04–06, decide whether snow stays untouched in 1.0—and if so, avoid displaying *"Expect longer dry spells in winter"* on freezing-winter tiles in the landing preview.
8. **Asymmetric floor clipping in Realistic and Extreme rain presets.**
   - Under `1 + 0.75 × share × phase × contrast`, Balanced (`contrast = 1`) never reaches `[0.25, 1.75]`, while Realistic (`1.25`) and Extreme (`1.75`) clip heavily against the winter floor (`0.15` / `0.10`) without clipping in summer, pushing annual rainy time upward and flattening winter contrast. In task 04, compare the linear formula against a log-symmetric curve (e.g. `base^(share × phase × contrast)`) in `weather_sanity.py` alongside Claude's one-year noticeability check.
9. **Hook resilience, hot-path cost and DLC guards.**
   - Register Harmony patches explicitly per feature (rather than `PatchAll`) so one signature break disables only that feature, and keep hooks attached behind a fast `bool` guard so §7 live settings toggles take effect without a restart.
   - `GenTemperature.OffsetFromSunCycle` runs on a much hotter path than `WeatherDecider.CurrentWeatherCommonality` (maps, caravans and tile tooltips) and receives only `PlanetTile` (no `Map`), so pocket maps sharing a parent surface tile cannot be distinguished there; verify 1.7 pocket-map `PlanetTile` behavior in task 07 and keep the postfix allocation-free.
   - Match vanilla's exact fire-rescue predicate (`map.fireWatcher.LargeFireDangerPresent`) and resolve Odyssey's drought `GameConditionDef` via `DefDatabase<GameConditionDef>.GetNamedSilentFail` so Core-only installs without Odyssey stay clean.

#### C. Before starting task 01

10. **Commit the pending workflow setup first.** `git status` currently shows uncommitted changes to `IMPLEMENTATION_PLAN.md` plus untracked `AGENTS.md` and `docs/`. Commit the preparation baseline on `main` so task 01 begins from a clean working tree.
11. **Lock in `<packageId>`, Harmony ID, `Mod` subclass name and licence up front.** RimWorld keys `ModSettings` filenames and Pickle `ModsConfig.xml` profiles on `<packageId>` and the `Mod` class name; settling them (plus GPL-3.0-or-later `LICENSE` and `CHANGELOG.md`) before task 01 avoids renames across metadata, settings and test profiles.
12. **Do not rely on `global.json` for `.NET 10` on this Mac.** Because Homebrew's `dotnet@10` is keg-only and separate from the default `.NET 11` host, keep invoking `/opt/homebrew/opt/dotnet@10/bin/dotnet` explicitly (or via a small repo build script) across all three harnesses.

---
