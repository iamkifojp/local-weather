# Local Weather — implementation plan

**Planning baseline · 13 December 2026 · RimWorld 1.7 first**

The first playable milestone is a pair of tropical colonies with the same biome and similar annual rainfall. At landing, the player can see which site concentrates rain in summer. After landing, the difference shows up in the game's weather, fire risk and, when enabled, rain-fed irrigation. A faction mod can ask about either tile without generating a map.

This is the working plan for Claude, Antigravity and Codex. Task status is recorded in §5. The original concept is in Git (`git show d15f8f7:planetsmith_local_weather_design_proposal.md`). That file now holds the [Workshop presentation proposal](docs/archive/planetsmith_local_weather_design_proposal.md), by owner decision on 14 December 2026. The [review](docs/archive/design_review.md) explains the changes and the [experiment](weather_sanity.py) supplies a reproducible starting point. Numerical values below are trial settings and release targets, subject to playtesting.

## Contents

> **27 December 2026 · 1.1.0 published.** [Phase 1](#atmosphere-phase-1) closed with `SC+M2+I` and `FZ` frozen. The [revised roadmap](#atmosphere-roadmap) keeps Planetsmith required through this release. **Phase 2 and Gate B revision (`fronts_v2`) complete; Gate B passed by owner; Phase T (T1–T3) passed Gate T by owner on the Beijing twin (`11-dev-earth30`, `tile 314338`), [3A-1 accepted](docs/atmosphere/3a-steering.md#claude-review), [3A-2 checks passed](docs/atmosphere/3a-calendar.md#results--28-december-2026). [Tropical temperature trial](docs/atmosphere/3a-tropics-trial.md#result--28-december-2026) run, no version passed ([reviewed](docs/atmosphere/3a-tropics-trial.md#antigravity-review--28-december-2026)). Owner chose a [world value checker](#world-value-checker) over more tuning. [3B-1](docs/atmosphere/3b-structure.md#results--28-december-2026) and [3B-2 (storm trail)](docs/atmosphere/3b-trail.md#results--28-december-2026) accepted; [3C](#atmosphere-3c) scored with no qualifying variant ([Antigravity review](docs/atmosphere/3c-review.md#antigravity-review--28-december-2026)). [3C-1b](docs/atmosphere/3c1-formation.md#3c-1b-results--28-december-2026) accepted (`dynamic_rate_both`, `24.5k–63.0k` open-water tiles); [3C-2](#atmosphere-3c-2) scored, two marks missed; 3C-2b replaced by [3E, calibrate on Earth first](docs/atmosphere/3e-earth.md), closed with 3 accepted misses. Corrected 4c accepted. [3C-4](docs/atmosphere/3c4-earth-check.md) scored 32/36 ([reviewed](docs/atmosphere/3c4-earth-check.md#antigravity-review--28-december-2026)). Owner froze the [3C-6 typhoon model](#atmosphere-3c-6) at 39/41 with both misses accepted. [3D-1](#atmosphere-3d) accepted (`extrapolate_systems` frozen; strike warnings to `48 h` with about one in five false, watch to `72 h`, outlook beyond). [3D-2 scored](docs/atmosphere/3d2-impacts.md#results-2) with [Gate C](docs/atmosphere/gate-c.md) accepted on condition of C1 and C2. Phase 4 closed; [Gate D passed by owner on 29 December 2026](docs/atmosphere/4f-gameplay.md#gate-d-decision--29-december-2026) (`HeavySnowMm = 3.0 mm/h`).**

> **Archived logs (split 25 December 2026):** Completed Tasks 01–13 through the public 1.0.0 release are in [docs/archive/IMPLEMENTATION_PLAN_1.0.0.md](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md). The post-1.0.0 typhoon model and 1.1.0 release log is in [docs/archive/IMPLEMENTATION_PLAN_1.1.0_typhoon_update.md](docs/archive/IMPLEMENTATION_PLAN_1.1.0_typhoon_update.md). An untouched backup of the full pre-split plan is preserved at [docs/archive/IMPLEMENTATION_PLAN_backup_2026-12-25.md](docs/archive/IMPLEMENTATION_PLAN_backup_2026-12-25.md).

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

### Post-1.1.0 decisions and proposals
- [Standalone on hold (21 December 2026, now planned for the next release)](#standalone-hold)
- [Dynamic wind proposal (25 December 2026)](#dynamic-wind-proposal)
- [On hold · day–night temperature cycle](#daily-temperature-hold)
- [On hold · more fronts and some dry ones](#front-variety-hold)
- [Later ideas · weather fronts and forecasting](#later-fronts)

### Archived implementation logs
- [1.0.0 implementation log — Tasks 01–13 & Appendices A–B](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md)
- [1.1.0 typhoon model & map update log](docs/archive/IMPLEMENTATION_PLAN_1.1.0_typhoon_update.md)
- [Full pre-split backup (25 December 2026)](docs/archive/IMPLEMENTATION_PLAN_backup_2026-12-25.md)

## 1. Ownership and scope

<a id="mod-name"></a>
**Name, owner decision, 20 December 2026.** The mod is called **Local Weather**. Its description opens with “An addon mod for Planetsmith”. This keeps the name usable if players want the weather without Planetsmith and a standalone version is explored later. No standalone work was planned then. **Changed 27 December 2026:** the owner intends to make the mod standalone. The [world data rules](#world-data-rules) prepare for it, and Planetsmith stays required in this release. Standalone is the next one.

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

**Task 11 temperature exception, owner approved.** RimWorld selects and times heat waves, cold snaps and volcanic winters. Local Weather replaces their fixed offsets with a magnitude derived from local climate, always clearly beyond the ordinary extremes of the season in which the incident can occur, and shows the result in the Weather tab. No survivability guarantee. See the [owner decisions](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#temperature-incidents-review) and the [follow-up](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#temperature-incidents-scope).

**First release.** Ship accepted weather, temperature, forecast, wind and the full [Task 11 scope](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#task-11-review-and-owner-decisions) together after filters and Task 13. No 1.6 claim without a separate build and test pass. Separate settlement integration depends on demand and a suitable extension point.

**Task 11 exceptions approved on 18 December 2026.** During scheduled episodes Local Weather selects eligible weather and duration. Outside them RimWorld retains control. Only enabled typhoons may require new save state. Serious rain episodes may start Odyssey's own river flood on river maps, and its season may follow the region ([owner decision](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#storm-flood-trigger-decision)). The owner also approved a constrained vanilla tornado trial inside typhoons. Preserve all other boundaries above.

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

**Entry check · 25 December 2026.** Tasks 01–13 through the verified 1.1.0 release, preview and design reviews through `36ddc91` have no outstanding blockers. Main matched origin, with no open PRs, listed Actions runs or head check runs. The owner cleared 1.1.x polish. Windows verification and forecasts for storms suppressed by other mods remain owner-approved carryovers. The [two-colony passage](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#passage-accepted) remains an accepted test limitation. ForestRainCounts was skipped as unrelated. No earlier checks are reopened.

| Stage | Default turn | Needs | Status and output |
|---|---|---|---|
| [1A](#atmosphere-1a) | Antigravity | Entry check | **Reviewed and complete, 25 December 2026** · frozen `1a-baseline-v1` ([evidence](docs/atmosphere/1a-planetsmith-baseline.md)) |
| [1B](#atmosphere-1b) | Codex | 1A | **Reviewed and complete, 25 December 2026** · [Real Earth reader and input comparison](docs/atmosphere/1b-real-earth.md) |
| [1C](#atmosphere-1c) | Claude Code | 1B | **Reviewed and complete, 25 December 2026** · [Earth comparison](docs/atmosphere/1c-earth-comparison.md) |
| [1M](#atmosphere-1m) | Codex | 1C | **Conditionally accepted, 25 December 2026** · [M5 provisional freeze](docs/atmosphere/1m-m5-m8.md#provisional-freeze) ([earlier evidence](docs/atmosphere/1m-monsoon.md)) |
| [1D](#atmosphere-1d) | Antigravity | 1M | **Owner authorized 1R with 1D unresolved** · [results](docs/atmosphere/1d-terrain-ocean.md), [gradient diagnosis](docs/atmosphere/1d-arabian-gradient.md), [heating reach](docs/atmosphere/1d-heating-reach.md), best 48.85° vs 45°, no freeze |
| [1R](#atmosphere-1r) | Codex | 1D | **Reviewed by the owner, 25 December 2026** · [prescribed Earth system](docs/atmosphere/1r-regional.md#results--25-december-2026--claude-code-substituting-for-codex), 8 of 10 requirements, no freeze |
| [1R-2](#atmosphere-1r-2) | Antigravity | 1R | **Owner-accepted, 25 December 2026** (reviewed by Codex) · [1R review](docs/atmosphere/1r-regional.md#review--25-december-2026--antigravity) + [1R-2 consistent Earth run](docs/atmosphere/1r2-regional.md), 10 of 10 requirements, no freeze |
| [1R-3](#atmosphere-1r-3) | Codex | 1R-2 | **Owner authorized 1R-4 with 1R-3 unresolved, 25 December 2026** · [six candidates](docs/atmosphere/1r3-regional.md#results-and-recommendation), no freeze ([reviewed by Claude Code](docs/atmosphere/1r3-regional.md#review--25-december-2026--claude-code)) |
| [1R-4-1](#atmosphere-1r-4) | Claude Code | 1R-3 | **Diagnosis complete, 25 December 2026** · [findings, observations and predictions](docs/atmosphere/1r4-diagnosis.md) |
| [1R-4-2](#atmosphere-1r-4-2) | Claude Code | 1R-4-1 | **Reviewed and complete, 25 December 2026** (reviewed by Antigravity) · [H0–H5](docs/atmosphere/1r4-regional.md#results-and-recommendation), none passed, no freeze |
| [1P](#atmosphere-1p) | Codex | 1R-4-2 | **Owner-accepted, 26 December 2026** · [P3_belts](docs/atmosphere/1p-core-physics.md#owner-decision-and-review) frozen for 1R-5 with two exceptions, 6/7 gates |
| [1R-5](#atmosphere-1r-5) | Claude Code | 1P | **Reviewed, 26 December 2026** (reviewed by Claude Code) · [T1–T4](docs/atmosphere/1r5-monsoon.md) restored South Asian summer winds, no freeze · [review](docs/atmosphere/1r5-monsoon.md#review--26-december-2026--claude-code) |
| [1R-5b](#atmosphere-1r-5b) | Claude Code | 1R-5 | **Reviewed and owner-accepted, 26 December 2026** (reviewed by Antigravity) · [U2_broad](docs/atmosphere/1r5b-monsoon.md#revised-owner-decision--26-december-2026) frozen for 1O, passed every registered check |
| [1O](#atmosphere-1o) | Antigravity | 1R-5b | **Owner-accepted, 26 December 2026** (reviewed by Codex) · [O3_soft](docs/atmosphere/1o-ocean-currents.md#owner-decision--26-december-2026) frozen for 1T, all 3 SST marks and 12/14 wind checks passed |
| [1T](#atmosphere-1t) | Codex | 1O | **Closed · deflection/shelter kept off, 26 December 2026** · superseded by the final freeze on `p3d_1000_2500_e5` |
| [1T-2](#atmosphere-1t-2) | Antigravity (Codex substituting) | 1T | **Reviewed and complete, 26 December 2026** · [Rockies findings](docs/atmosphere/1t2-rockies.md#findings--26-december-2026) |
| [1T-3](#atmosphere-1t-3) | Claude Code | 1T-2 | **Reviewed and complete, 26 December 2026** · [error narrowed to the broad wind, no candidate passed every check](docs/atmosphere/1t3-mountain-edges.md#results--26-december-2026) |
| [1T-4](#atmosphere-1t-4) | Antigravity | 1T-3 | **Reviewed and complete, 26 December 2026** · [`p3d_1000_2500_e5` retained, misses accepted, both reviews complete](docs/atmosphere/1t4-mountain-wind.md#owner-decision--26-december-2026) |
| [1T-5](#atmosphere-1t-5) | Claude Code | 1T-4 | **[Final freeze approved](#final-1e-freeze), 26 December 2026** · Codex review complete · [`seasonal_with_mountain` passed every mark](docs/atmosphere/1t5-ice-sheets.md#results--26-december-2026) |
| [1T-6](#atmosphere-1t-6) | Antigravity | 1T-5 | **Reviewed, follow-up approved, 26 December 2026** · [`E3_strong+M2_contrast`](docs/atmosphere/1t6-equator-monsoon.md#results--26-december-2026--antigravity) 19/22 checks, 3 Arabian Sea misses, no freeze |
| [1T-6b](#atmosphere-1t-6b) | Codex | 1T-6 | **Scored, carried into 1T-6c** · [C+M2 20/30, no pass](docs/atmosphere/1t6b-followup.md#results--26-december-2026--codex) |
| [1T-6c](#atmosphere-1t-6c) | Claude Code | 1T-6b | **Diagnosed, 26 December 2026** · [Findings](docs/atmosphere/1t6c-arabian-sea.md), misses carried into 1T-6d |
| [1T-6d](#atmosphere-1t-6d) | Antigravity | 1T-6c | **Owner approved freeze, 27 December 2026** · [`SC+M2+I` 24/31, 14/14 inherited](docs/atmosphere/1t6d-shelter-drag-heating.md#results--26-december-2026--antigravity) ([accepted limitations](#freeze-1t6d)) |
| [1E](#atmosphere-1e) | Claude Code | 1R-5b, 1O, 1T, 1T-2, 1T-3, 1T-4, 1T-5, 1T-6d and Codex + Claude read-only reviews | **Complete. Owner accepted the `parity-beta` miss, 27 December 2026** · [3 of 4 reserved worlds pass](docs/atmosphere/1e-confirmation.md#results--27-december-2026--claude-code), determinism passes, cost recorded |
| [1U](#atmosphere-1u) | Claude Code | 1E | **`FZ` frozen after Codex review, 27 December 2026** · [9 of 10 marks](docs/atmosphere/1u-upper-wind.md#results--27-december-2026--claude-code) |
| [1U-2](#atmosphere-1u-2) | Codex | 1U review | **Scored, FZ retained, 27 December 2026** · [Storm steering](docs/atmosphere/1u2-steering.md#results--27-december-2026--codex) |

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

<a id="atmosphere-1m"></a>
#### 1M · Codex · Monsoon

**Owner decision · 25 December 2026.** Fix the monsoon in its own stage before 1D, so mountains and ocean warmth are not measured on reversed winds. 1D and 1E keep their labels and turns. Codex takes 1M so that no tool has two stages in a row.

Review the [1C evidence](docs/atmosphere/1c-earth-comparison.md#why-the-monsoon-fails). Over northwest India in June–August, the fixed high-pressure belt nearly cancels summer heating. Test three causes, one at a time, on identical inputs:

1. Pressure belts that shift or weaken over heated and cooled land.
2. Bent belts for Earth, replacing 1B's straight estimate. Derive them from geography or Planetsmith's own rule, never from ERA5 winds.
3. Stronger or less smoothed land heating.

Then try at most one combination. Commit the settings to be tried before scoring them. Use one global rule with no region-specific settings. Leave `model.py` and `contract.py` untouched and put new equations in a separate module, so `1a-baseline-v1` and the 1C run stay reproducible. Surface turning and tropical upper winds are reported here, not tuned. Leave terrain deflection, ocean currents and rainfall outside this stage.

**Pass marks.** Use 1C's protocol, dates and calm rules. Pass or fail is judged on 1B inputs. Report observed temperatures beside them to separate input error.

- Arabian Sea and India in June–August: surface and 850 hPa winds within 45° of ERA5, and at least 90° of surface turning between summer and winter.
- No region and date that agreed in 1C stops agreeing or worsens by more than 10°. No seasonal pressure correlation falls by more than 0.02.
- West Africa (−15 to 10°E, 5 to 15°N) and Northern Australia are check regions. Do not adjust settings to suit them. If they miss their seasonal reversal, report the fix as regional rather than general.
- On 11-dev, `earth30` and `earth40`: finite winds, no flagged seams, and prevailing-belt error no more than 10° worse than 1A. Map where monsoons appear and explain them from the geography.

**Exit.** Deliver a table of every candidate against the marks, including failures, with paired summer and winter maps for South Asia, East Asia and one Planetsmith world. Freeze the simplest passing candidate for 1D. If none passes, stop and give the owner the closest result with the choice to proceed, revise or accept the limitation. Keep `parity-beta` closed.

**Owner decision · 25 December 2026.** Conditionally accept 1M and freeze [`M5_heat` / `m5-heat-v1`](docs/atmosphere/1m-m5-m8.md#provisional-freeze) from `d4843f9` for 1D. The only deferred mark is the Arabian Sea June–August 850 hPa regional wind direction error on 1B inputs (48.8° against ≤45°). This remains a measured failure. The owner approved proceeding to 1D with it open.

<a id="atmosphere-1d"></a>
#### 1D · Antigravity · Mountains and ocean warmth

Review 1M and the remaining 1C discrepancies. Use the provisional M5 freeze as the both-effects-off control. Compare four configurations on identical Earth and development-world inputs, with both effects off, terrain only, ocean warmth only and both together. Distinguish broad ridge deflection and shelter from colony-scale winds. Check windward and leeward samples in Taiwan, the Rockies and New Zealand.

Compare a persistent offshore thermal influence with independent sea-surface temperatures near Japan, the North Atlantic, California and the Atacama. Use geography and circulation to infer warm and cool routes. Avoid counting Planetsmith's existing coastal adjustments twice. Leave deep-ocean simulation and cyclone tracks outside this stage.

**Reassess at the end of 1D, before 1E.** Compare the deferred Arabian Sea error for all four configurations using the same day 20, 1B inputs, 1C masks, calm rules and ≤45° threshold. Record whether the selected configuration clears it. Report regional wind strength, non-calm area within 45° and the Arabian Sea to northwest India pressure gradient alongside the South Asian reversal, Siberian High and land-temperature sensitivity. If still over 45°, report the miss for owner review. This deferral covers 1D only.

**Exit.** Show maps and regional changes relative to 1M, 1C and 1A, including regressions and controls. Explain which effects to keep, revise or drop. Freeze a candidate, comparison measures and acceptance tolerances before opening the reserved seed family.

**Reassessment · 25 December 2026.** [All four runs](docs/atmosphere/1d-terrain-ocean.md) retained the reversal but missed the 45° Arabian Sea gate (off 48.85°, terrain 48.97°, ocean 49.65°, both 49.78°). The 1M deferral ends here. M5 remains a comparison only. No candidate frozen, pending owner decision before 1E.

<a id="atmosphere-1r"></a>
#### 1R · Codex · Prescribed regional circulation

**Owner decision · 25 December 2026.** Carry the 1D Arabian Sea 850 hPa miss (48.85° vs ≤45°), rejected terrain adjustment, incomplete offshore warmth and absent general freeze into Earth-only research. No waiver of the 1M limits. Authorize fixed Earth geography only in 1R. Keep frozen M5 as the baseline.

**First experiment.** [Prescribe the complete system together](docs/atmosphere/1r-regional.md) before investigating its causes. Include regional pressure centres, seasonal cross-equatorial winds and ocean-current heating and cooling. Commit settings and measures before scoring. Compare with M5 on identical Real Earth inputs and dates. Report spatial agreement, pressure balance, temperature sensitivity, SST, regressions and offline cost.

**Exit.** Record whether this combined system reproduces the intended patterns and which discrepancies remain. Stop for owner review. Leave individual mechanisms, generation on fictional planets and any general freeze for later decisions. Earth-only results cannot clear 1E or unlock the reserved family.

**Result · 25 December 2026.** [The combined system](docs/atmosphere/1r-regional.md#results--25-december-2026--claude-code-substituting-for-codex) reproduced the summer monsoon winds (Arabian Sea 850 hPa 1.69° against M5's 48.85°) but failed two requirements. Three winds that agreed in 1C regressed, and the Arabian Sea lower force bearing error rose from 22.92° to 38.27°. No tuning or freeze. Stopped for owner review.

<a id="atmosphere-1r-2"></a>
#### 1R-2 · Antigravity · Consistent regional circulation

**Owner decision · 25 December 2026.** Hand the 1R failures to Antigravity for a fresh perspective. Carry forward the [two failed 1R requirements](docs/atmosphere/1r-regional.md#what-failed) and the [1D review findings](docs/atmosphere/1d-terrain-ocean.md#review--25-december-2026--claude-code).

**Review first.** Read the 1R results, maps and `git diff 233f571..HEAD`. Form your own explanation of the pressure, upper-wind, winter and Northern Australia failures before reading the proposals below. Say where you disagree.

**Claude Code's proposals, untested.** Adopt, change or reject each with a reason.

1. Pressure and wind are prescribed separately and can disagree. Extend the summer low west over Arabia, calculate wind from that pressure and add the monsoon jet as a push in the momentum balance instead of replacing the wind. Report how much push is still needed.
2. Make the monsoon pressure change fade with height. Heat lows are shallow, and passing the change upward may have broken the Arabian Sea upper wind.
3. Drop the winter wind corridor and winter pressure targets. M5 already had the Arabian Sea winter wind within 3°. This gives up some winter gains over India and in Indian Ocean pressure.
4. Score ocean currents separately from the monsoon. They alone can cause the Northern Australia miss in September–November. Japan's prescribed warmth is too strong in winter and spring.

**Then one corrected run.** Commit the settings and measures before scoring. Keep frozen M5, 1R's requirements, dates, masks and calm rules. Leave `1r-earth-combined-v1` reproducible and put the new prescription under its own revision. These scores have already been seen, so a pass shows only that the pieces can fit together on Earth.

**Also give a view on the next stage.** The idea is a general regional layer between planetary and local weather. Geography triggers a system, which changes pressure, wind and moisture together, and local weather never feeds back. Candidate monsoon rules are comparing land heating with its surrounding region instead of its whole latitude, and letting wind keep some momentum from upwind. Neither is approved or tested. They would need to work for India, West Africa, Northern Australia and the development worlds without place-specific settings.

**Exit.** Record the review, the result against every requirement and the recommendation for the regional layer. Stop for owner review. No reserved seeds, game launch, general freeze or 1E work.

**Result · 25 December 2026.** Audited 1R (`f8db191`) and pre-registered `1r-earth-consistent-v1` (`0b3de27`, helper fix `9f013c4`). The single [1R-2 scoring run](docs/atmosphere/1r2-regional.md#results--25-december-2026--antigravity) met **10 of 10 requirements** with zero 1C or M5 regressions, 850 hPa force bearing error `6.38°` (down from `38.27°` in 1R and `22.92°` in M5), JJA pressure RMSE `2.11 hPa`, and 4-box SST MAE `1.10°C` (including fixing Labrador's sign and Japan's profile). With currents and upwelling retained, `no_push` clears all four South Asian JJA direction checks (`18.86–42.44°`). No freeze, reserved seeds or 1E work; stopped for owner review with a regional-layer recommendation.

**Owner decision · 25 December 2026.** Accepted `1R-2` as complete. Keep `1D` and `1R` carryovers recorded with no waiver of `1M` limits, and hand the `1R-2` review plus atmospheric-only `1R-3` to Codex.

<a id="atmosphere-1r-3"></a>
#### 1R-3 · Codex · General regional layer (atmospheric)

**Owner decision · 25 December 2026.** Limit `1R-3` to **atmospheric simulation only** (defer gyre-aware ocean boundary currents to a separate follow-up). Keep `1D` and `1R` carryovers recorded with no waiver of `1M` limits. `1E` and `parity-beta*` stay blocked.

**Review complete.** Codex reviewed `1R-2` (`f8db191..e11e9d5`) against its exit criteria and protocol on 25 December 2026.

**Isolation and pre-registration.** Leave `model.py`, `contract.py`, `monsoon.py`, `regional.py`, `regional_1r2.py`, and `run_1r*.py` untouched. Put `1R-3` in `tools/atmosphere/regional_1r3.py` and `tools/atmosphere/run_1r3.py`, writing outputs to `.local/atmosphere/1r3/`. Commit `docs/atmosphere/1r3-regional.md`, exact settings, and the runner before scoring once. No post-hoc tuning, no `parity-beta*`, no game launches, and no `src/`/`Mod/` edits.

**Fixed atmospheric candidate ladder** (zero Earth-specific coordinates or region names, built on frozen `M5_heat`):

- `G0_control`: Frozen `M5_heat` (`m5-heat-v1`).
- `G1_shallow`: Keep M5's extra seasonal continental thermal pressure shallow (`1.0` surface, `0.75` lower, `0.0` upper).
- `G2_drag`: Restrict `elev_std_m` roughness drag to land (`land_frac`-weighted, removing seafloor bathymetry drag from the 1C review) plus moderate tropical `r_eq_low`.
- `G3_regional_ref`: `G1 + G2` plus a broad regional smoothed temperature reference (`~25–35°` spherical scale) replacing latitude-wide mean subtraction.
- `G4_upwind`: `G1 + G2` plus general upwind momentum retention `(r + λ) u + f k × u = −s ∇P + λ u_upwind` (1–2 fixed passes from the pressure-driven flow, small global `λ`).
- `G5_combo`: Single pre-registered combination (`G1 + G2 + G3_regional_ref + G4_upwind`).

**Pass marks and selection** (unchanged `1M` / `1D` thresholds):

- **Earth (`1B`, 1C dates/masks/calm rules):** Arabian Sea and India & Bay JJA surface and 850 hPa `≤ 45°`, surface JJA→DJF turn `≥ 90°`; zero 1C non-regression violations (`≤ 10°`, SLP correlation loss `≤ 0.02`). Report 850 hPa force bearing (whole/south/north), `within_45` area, West Africa and Northern Australia reversals (`1B`, `observed_land`, `observed_temperature`), Japan, Siberian High, ocean surface-to-lower turning, and upper-trade oppositions.
- **Planetsmith dev worlds (`11-dev`, `earth30`, `earth40`):** `0` non-finite values, `0` seams across all heights/dates/variants, median prevailing-belt error increase `≤ 10°` vs `1A` (surface and lower), plus seasonal wind maps on at least one dev world.
- **Selection:** Prefer the simplest passing candidate (`G1/G2` → `G3`/`G4` → `G5`), then lowest Arabian Sea 850 hPa error.

**Exit.** Record the `1R-2` review, full `1R-3` candidate table, paired Earth and dev-world maps, and freeze recommendation. Stop for owner review. No reserved seeds, game launch, or `1E` work.

**Result · 25 December 2026.** The [registered ladder](docs/atmosphere/1r3-regional.md#results-and-recommendation) at `00da84f` produced no passing candidate. G3 and G5 cleared the South Asian wind checks but lost 0.1215 and 0.1004 in JJA and SON pressure correlation respectively against the 0.02 limit. All six preserved 1C wind agreements and passed all dev checks. M5 remains provisional.

<a id="atmosphere-1r-4"></a>
#### 1R-4-1 · Claude Code · Diagnose planetary and regional pressure

**Owner decision · 25 December 2026.** Proceed with the [1R-3 failures](docs/atmosphere/1r3-regional.md#results-and-recommendation) recorded. G0, G1, G2 and G4 missed South Asian wind targets. G3 and G5 missed seasonal pressure correlation. Keep the 1M limits, provisional M5 and 1D/1R carryovers. No candidate is frozen for 1E.

**Review and diagnose first.** Claude Code reviews `git diff 16a6f88..09bb947` against the [registered protocol](docs/atmosphere/1r3-regional.md#protocol-registered-before-scoring), results and paired maps. Check the phase gate and report any new findings. Use the saved evidence under `.local/atmosphere/1r3/`. The CSVs contain summaries, so reconstruct missing fields only as needed from the unchanged registered equations and inputs. Check reconstructed scores against the saved summaries. Preserve earlier outputs and keep new work under `.local/atmosphere/1r4/`.

1. Locate the JJA and SON pressure losses. Compare 1C, G0 and G3 against ERA5 across all four seasons by latitude band and land/ocean. Separate the zonal mean from deviations within each latitude on matched masks. Quantify which component accounts for the error, using area-weighted squared errors and the original global correlations. Use G4 versus G5 to isolate the reference change with momentum active.
2. Trace the Arabian Sea summer pressure gradient and 850 hPa wind through the original, observed-land, observed-ocean and all-observed temperature inputs. Compare whole, southern and northern force vectors, regional direction and moving area within 45°. Explain why G3 passes at 41.03° with only 44.8% coverage, yet reaches 168.91° error with observed land. Distinguish measured causes from hypotheses.
3. Compare the Arabia–India low, southern Indian Ocean high and intervening gradients with [1R-2](docs/atmosphere/1r2-regional.md). Its no-push case retains currents and upwelling. Use it as a spatial reference only.

**Diagnosis exit.** Commit the review, evidence, commands and conclusions in `docs/atmosphere/1r4-diagnosis.md` before implementing or scoring H candidates. State whether the evidence supports preserving latitude means and where the pressure error originates. Record uncertainty if the diagnosis is inconclusive.

**Diagnosis result · 25 December 2026.** [Evidence and predictions](docs/atmosphere/1r4-diagnosis.md). The pressure loss lies in latitude means south of 60°S. Tropical latitude means supply G3's southern Arabian Sea gain. (Corrected after 1R-4-2: added without the change north of 60°N, they do lower the global correlation.) H2 removes both, so H1 will repeat the pressure failure and H2 will probably miss the wind target. M5's monsoon depends on 1B's hot summer-afternoon land input. Planetsmith's seasonal values contain no daily part, so 1B's Earth land input is not like for like.

<a id="atmosphere-1r-4-2"></a>
#### 1R-4-2 · Claude Code · Register and score the regional corrections

**Owner decision · 25 December 2026.** Add H5. The owner first assigned the run to Antigravity, then reassigned it to Claude Code before any work started. Claude Code recommends an independent Antigravity review after the results. Before scoring, review `git diff 09bb947..HEAD` (the 1R-3 review and [1R-4-1 diagnosis](docs/atmosphere/1r4-diagnosis.md)) against the 1R-4-1 instructions and check the phase gate.

**Candidate tests after diagnosis.** Keep M5 as the planetary background. Add a separate regional pressure correction before solving winds. Keep all earlier modules unchanged. Use new `tools/atmosphere/regional_1r4.py` and `tools/atmosphere/run_1r4.py`. No Earth-specific triggers, G1 shallow adjustment, G2 drag changes, upstream momentum, ocean prescriptions or local weather feedback.

| ID | Change from frozen M5 |
|---|---|
| H0 | Unchanged control. Verify the frozen arrays. |
| H1 | Apply only the 1R-3 regional temperature reference change, expressed as a pressure difference from M5. |
| H2 | Remove each latitude's mean from the H1 correction to preserve planetary pressure. |
| H3 | Activate the regional correction using seasonal continental heating and surrounding land–sea thermal contrast, without the H2 constraint. |
| H4 | Apply H2's mean removal to the H3 correction after activation. |
| H5 | Keep H1's correction and fade only its latitude means toward both poles. |

**H5 definition.** At each affected height, take H1's fully smoothed correction D. Let Z be its unweighted mean along each full latitude row, and d = D − Z. Apply d + w·Z, with w = 1 − smoothstep((|latitude| − 45°) / 15°), smoothstep(x) = 3x² − 2x³ and x clipped to 0–1. So w is 1 up to 45° and 0 from 60°. H1, H2 and H5 must share the same D and vertical propagation, so w = 1 gives H1 and w = 0 gives H2. Check both limits numerically. Do not tune 45° or 60°.

**Daily-free Earth input.** Score every candidate on one extra input, `1b_seasonal`. On land, use mean ± (seasonal amplitude − daily amplitude) from `read_real_earth()`'s reference fields. Leave water unchanged. The annual mean is unchanged, so use the normal M5 path. Expected median land swing is 9.34°C. This is a diagnostic beside 1B and the observed-temperature controls. It does not change the 1B gate, and no candidate that passes on 1B alone should be recommended for a freeze.

**Extra reporting, not gates.** For every candidate and input give Arabian Sea coverage and errors for the whole box and both halves split at 15°N. Give agreements lost against M5 as well as 1C, including West Africa and all three heights. Give pressure correlation for 30°S–30°N beside the global value, using the same low-ground mask with anomalies from that band's own mean. Compare results with the recorded [predictions](docs/atmosphere/1r4-diagnosis.md#what-this-means-for-h0h4).

**Selection order.** Tier 1: H1, H2. Tier 2: H3, H5. Tier 3: H4. Take the lowest passing tier, then the smallest Arabian Sea JJA 850 hPa error on 1B. H5 was designed after seeing Earth scores. State this with any pass.

**Pre-registration and exit.** Commit exact equations, masks, scales, activation, vertical propagation, mean-preservation checks, tolerances, selection order and runner in code and `docs/atmosphere/1r4-regional.md` before scoring once. Verify the intended mean constraint at each affected height. Retain [1R-3's Earth and dev gates](#atmosphere-1r-3), dates, calm rules and diagnostics. Show observed-temperature controls and spatial coverage beside the 1B results for every candidate. Report transfer limitations even if a candidate passes. No post-score tuning.

**Next decision.** If no candidate holds up on both 1B and `1b_seasonal`, recommend against further heating-reference changes and propose one belt-movement test without running it. The owner must also decide before 1E whether Earth land input drops the daily swing. Claude Code recommends that it does.

Deliver a full candidate table, pressure decomposition, paired seasonal Earth and dev maps, and a freeze recommendation. Stop for owner review. No reserved seeds, game launch, runtime changes or 1E work.

<a id="atmosphere-1p"></a>
#### 1P · Codex · Core planetary physics and daily-free baseline

**Owner decisions · 25 December 2026.**

1. **Adopt daily-free Earth land temperatures (`1b_seasonal`)** — `mean ± (seasonal_amplitude − daily_amplitude)` (median `9.34°C`, 0 negative land tiles) — as the primary Earth benchmark matching Planetsmith's `SeasonalityPass`. Leave `.local/atmosphere/1b/` untouched for provenance, and report fresh `1a-baseline-v1` and `M5` reference scores on `1b_seasonal` alongside `ERA5 t2m`.
2. **Revise the dev-world prevailing-belt gate (`≤ 10°`)** to evaluate **annual-mean** winds (vector mean across the four sample dates) and **open-ocean** cells (`land_frac < 0.1`), rather than penalizing seasonally reversing summer coastal monsoons against Planetsmith's annual belt. Continue reporting per-date full-world belt deltas as diagnostics.
3. **Skip Claude's proposed `12°` belt-shift test on M5.** Fix the core planetary physics gaps first in `1P`, then resume general monsoon work (`1R-5`) and gyre-aware ocean currents (`1O`). Keep `1E` and `parity-beta*` blocked, and keep all earlier carryovers (`1M`, `1D`, `1R`, `1R-3`, `1R-4`) recorded.

**Isolation and pre-registration.** Leave `model.py`, `contract.py`, `monsoon.py`, `regional*.py`, and `run_1r*.py` untouched. Implement `1P` in `tools/atmosphere/planetary_1p.py` and `tools/atmosphere/run_1p.py`, writing outputs to `.local/atmosphere/1p/`. Commit `docs/atmosphere/1p-core-physics.md`, exact equations, parameters, and runner before scoring once. Zero Earth-specific coordinates, region names, or `parity-beta*` access. No post-score tuning, game launches, or `src/`/`Mod/` edits.

**Fixed cumulative candidate ladder** (built directly on `1a-baseline-v1`, not M5):

- `P0_control`: Unchanged `1a-baseline-v1` on `1b_seasonal` and `ERA5 t2m` (with frozen `M5_heat` reported alongside as a reference row).
- `P1_drag`: Land-only roughness (`elev_std_m` weighted by `land_frac`, removing seafloor bathymetry drag) plus recalibrated ocean surface drag (`r_sfc_ocean`) and tropical lower damping (`r_eq_low`).
- `P2_vertical`: `P1` plus separated vertical structure: surface thermal anomalies (`p_therm`) decay with height (`1.0` surface → `~0.60–0.70` at 850 hPa → `0.0` at 250 hPa), and surface `p_belt`/`p_sfc` is attenuated strongly at 250 hPa so thermal wind dominates aloft. The registered model supersedes the initial 0.25–0.35 estimate with 0.10 of the belt and zero direct thermal carryover at 250 hPa ([rationale](docs/atmosphere/1p-core-physics.md#owner-decision-and-review)).
- `P3_belts`: `P2` plus geography-aware planetary pressure belts: (a) subpolar trough depth (`~60°`) scales with the `50–70°` band's open-ocean fraction and seasonal phase (deep circumpolar trough over open-ocean bands, shallower over land-dominated subpolar bands); (b) subtropical ridge (`~30°`) concentrates over oceans and cool winter land, weakening over heated summer continents while conserving/preserving oceanic subtropical highs (avoiding winter-ocean erasure of highs like the Mascarene High). Do **not** use an isotropic 2D broad-blur temperature reference (`S30(T)`).

**Pass marks and diagnostics** (planetary-foundation stage; South Asian monsoon reversal is deferred to `1R-5`, not a `1P` gate):

- **Global & tropical SLP (`1b_seasonal` primary, `ERA5 t2m` control):** Global low-ground seasonal SLP correlation rises substantially over `P0` (`0.61–0.69` → target `≥ 0.80` in all 4 seasons, cutting `60–75°S` and `60–75°N` zonal-mean errors by at least half) while `30°S–30°N` tropical SLP correlation loses at most `0.02`.
- **Surface trades & midlatitudes:** All four trade-wind surface boxes and ocean surface-to-850 hPa turning (`5–20°` and `35–55°`) improve over `P0` with zero midlatitude westerly regressions (`≤ 10°`).
- **Upper troposphere (250 hPa):** Opposing tropical upper-trade count drops sharply (from `9/16` in `P0` toward `≤ 3/16`) with zero midlatitude 250 hPa regressions (`≤ 10°`).
- **Development worlds (`11-dev`, `earth30`, `earth40`):** `0` non-finite values, `0` seam flags, annual-mean and open-ocean prevailing-belt median error increase `≤ 10°` vs `1A` (reporting per-date full-world deltas alongside).
- **Diagnostic baseline for `1R-5`:** Report South Asia (whole/south/north, `within_45` coverage, and 850 hPa force bearings), West Africa, Northern Australia, Japan, Siberian High, Saharan low, and Mascarene High on both `1b_seasonal` and `ERA5 t2m`.

**Exit.** Deliver the `P0–P3` table, zonal-mean SLP profiles vs ERA5, paired global SLP and seasonal wind maps (Earth + `11-dev`), and a freeze recommendation for the new planetary base feeding `1R-5`. Stop for owner review.

**Result · 25 December 2026.** Scored once at `1538a05` ([evidence](docs/atmosphere/1p-core-physics.md#results-and-recommendation)). `P3_belts` passed **6 of 7 gates**: global SLP correlation `0.840–0.897` (up from `0.596–0.681`), `60–75°S`/`60–75°N` biases cut from `14.95/10.87` to `3.33/3.27 hPa`, all four surface trade-wind boxes improved `17–19°`, ocean turning improved in both bands, opposing 250 hPa upper trades dropped from `9/16` to `0/16`, `0` health/seam flags, and all dev-world belt checks passed (`+1.81°/+0.46°` annual, `+1.36°/+2.69°` open-ocean). Only `midlat_non_regression` missed strictly on two agreeing NH westerly surface cells (`5.5° → 17.9°` N. Atlantic DJF, `11.1° → 22.0°` N. Pacific JJA). The automatic selection remains empty.

**Owner decision · 26 December 2026.** Following independent review, freeze `P3_belts` at `1538a05` for `1R-5` with only the North Atlantic DJF (+12.48°) and North Pacific JJA (+10.85°) surface exceptions. Retain the 10° limit and `R_SFC_OCEAN = 0.13`. Skip the 0.16 trial. [Corrected evidence](docs/atmosphere/1p-core-physics.md#owner-decision-and-review) separates seasonal ERA5 observations from gate targets and completes the Arabian Sea diagnostics. Earlier carryovers stand. `1E` and `parity-beta*` remain blocked.

### Remaining Phase 1 comparisons · 26 December 2026

Keep the 1A mathematical checks and 1B reader evidence. Use daily-free `1b_seasonal` for Earth scoring and report the ERA5 temperature control separately. Keep 1R and 1R-2 as Earth benchmarks and reuse the 1R-3 and 1R-4 diagnoses without repeating their candidate searches.

For 1R-5, 1R-5b, 1O and 1T, check the phase gate and review the previous diff before work. Register equations, settings, thresholds and selection rules before scoring. Compare each change with the preceding accepted model on identical inputs and retain P3 as a fixed comparison to expose cumulative losses. Use geography and simulated fields only in the model. Named regions and ERA5 belong in evaluation only.

At every stage report the [1P gates](docs/atmosphere/1p-core-physics.md#pre-registered-pass-marks-7-gates) against P0 and changes from P3 in seasonal global and tropical pressure correlations, polar biases, surface trades, ocean turning and upper winds. Keep the original 10° regression limit. For the two accepted westerly exceptions flag any further worsening from P3. Retain the annual and open-ocean belt checks, finite outputs and seam checks on `11-dev`, `earth30` and `earth40`. Record misses for owner review before advancing. Keep the 0.13 ocean drag and existing land drag fixed.

<a id="atmosphere-1r-5"></a>
#### 1R-5 · Claude Code · General monsoon and regional recovery

**26 December 2026 · Scored at `3dc13f3`.** Scope is `tools/atmosphere/{regional_1r5,run_1r5}.py` and the [1R-5 protocol](docs/atmosphere/1r5-monsoon.md).

Use frozen `P3_belts` at `1538a05` as the control. Investigate continent-scale ITCZ and pressure trough migration. Test whether elevation, continental extent or a moisture proxy separates monsoon lows from heated deserts. Consider light upwind momentum relaxation only if the pressure force improves but the wind direction still misses. Leave ocean currents and ridge responses off.

**Regional recovery checks.** The following direction errors in degrees come from the saved 1P `regions.csv` on daily-free land. Smaller is better. Report each candidate beside P3 and the indicated reference, with its agreement label, moving-cell coverage within 45° and calm share. Evaluate each row separately. A calm result cannot establish recovery.

| Region | Season | Height | Reference error | P3 error | Recovery criterion |
|---|---|---|---:|---:|---|
| West Africa | JJA | Surface | M5 12.6° | 52.8° | Restore agreement ≤45° |
| West Africa | JJA | 850 hPa | M5 18.6° | 140.4° | Restore agreement ≤45° |
| Arabian Sea | JJA | 250 hPa | M5 19.1° | 52.7° | Restore agreement ≤45° |
| India and Bay of Bengal | JJA | 250 hPa | M5 11.4° | 56.3° | Restore agreement ≤45° |
| Arabian Sea | DJF | Surface | P0 3.7° | 20.0° | Within 10° of P0 or better |
| India and Bay of Bengal | DJF | 850 hPa | P0 2.5° | 13.1° | Within 10° of P0 or better |

Use unrounded values for decisions. M5 shows what was previously achievable. Report any remaining gap to M5 even when agreement returns. Also apply the [1M](#atmosphere-1m) non-regression checks to all previously agreeing P0 region/date/height combinations on the same daily-free input, including the two JJA upper rows. Report any loss of agreement or increase over 10° and any seasonal pressure correlation drop over 0.02. Only the two recorded 1P surface exceptions are accepted.

**Monsoon checks.** Require JJA surface and 850 hPa errors ≤45° and summer-to-winter surface turning ≥90° in both the Arabian Sea and India and Bay of Bengal boxes. Report Arabian Sea whole, south and north 850 hPa errors, coverage within 45° and pressure-force bearings against ERA5 on both inputs, using the [corrected 1P diagnostics](docs/atmosphere/1p-core-physics.md#owner-decision-and-review). Check West Africa and Northern Australia for seasonal reversal and correct direction in each season. Label a result regional if either reversal fails. Track Japan, the Siberian and Mascarene highs and the Saharan and northwest Indian lows for side effects.

**Exit.** Present the regional table, global and development-world checks, seasonal maps and a recommendation for owner review. List any unrecovered rows explicitly. Hand the accepted atmospheric configuration to 1O.

**Result · 26 December 2026.** [All four candidates](docs/atmosphere/1r5-monsoon.md#results-and-recommendation--26-december-2026) restored South Asian summer flow and seasonal surface reversal across all four regions. West Africa's winter reference was calm. T3 and T4 recovered four of six rows. T3 JJA surface / 850 hPa errors were 1.92° / 6.21° over the Arabian Sea and 7.78° / 10.69° over India and the Bay. All candidates missed both winter limits and the development-world 850 hPa open-ocean limit. The North Pacific surface error also rose by up to 0.000006°, exceeding the exact exception cap. T3's worst ocean increase was +16.96° vs the 10° limit. No freeze. Retain P3 and review T3's offshore reach and winter gradients before deciding how to proceed.

**Review · 26 December 2026.** [Claude Code's review](docs/atmosphere/1r5-monsoon.md#review--26-december-2026--claude-code) upholds no freeze. It traces both winter misses to 1P drag, finds a false jet at the 29–40° taper and excessive summer wind speeds, and places the ocean misses mainly near heated land.

<a id="atmosphere-1r-5b"></a>
#### 1R-5b · Claude Code · Monsoon correction round

**Owner decision · 26 December 2026.** Make one narrow round from T3 with the check changes below. Keep P3 as the accepted base and its drag frozen. Do not plan a 1R-5c.

**Changes to T3.** Register two or three candidates covering:
- A gradual poleward fade in place of the 29–40° cutoff, with no false jet.
- Weaker pressure corrections, especially at 250 hPa.
- Less reach across the equator and over deserts such as the Sahara, using geography and simulated fields only.

**Check changes.** Keep every other 1R-5 check.
- Accept the Arabian Sea surface and India and Bay 850 hPa DJF misses as exceptions. Neither may worsen from P3 (19.95° and 13.08°).
- Judge seasonal open-ocean winds away from monsoon coasts. Keep the annual check everywhere. Proposed exclusion: summer-tropical ocean within 10° of heated land. Report excluded cells separately.
- Allow 0.01° tolerance on limits measured against P3, including the North Pacific exception.
- Add a JJA speed check for both South Asian boxes at 850 and 250 hPa. Proposed range: 0.5–1.5 times ERA5 at P3 scale.
- Add a false-jet check on zonal wind near the fade, on Earth and `11-dev`.
- Report Arabian Sea south and north errors, the Saharan low and Japan 850 hPa beside P3 and T3.

Fix the exact equations, proposed ranges, jet limit and masks at registration, before scoring. Weaker forcing may lose the monsoon reversal, so passing is not assured. Use new `1r5b` files and leave 1R-5 code and evidence untouched.

**Exit.** Score once and stop for owner review. Recommend the first passing candidate. If none passes, the owner chooses between the best candidate with its misses recorded and plain P3. Hand the accepted configuration to 1O.

**Result · 26 December 2026.** Registered and scored once at `3e17470`. [U2_broad](docs/atmosphere/1r5b-monsoon.md#results-and-recommendation--26-december-2026) is the first tier to pass every check. U3 also passes and U1 misses only the jet limit. U2 keeps the monsoon reversal in all four regions, removes T3's false jet and brings South Asian summer speeds to 0.60–1.43 times ERA5. Margins are thin on the jet, India 250 hPa and ocean limits. Japan's JJA 850 hPa error rises 11.4° from P3 and the Saharan low remains too deep.

**Owner decision · 26 December 2026.** The owner initially accepted [U3_reach](docs/atmosphere/1r5b-monsoon.md#owner-decision--26-december-2026) at `3e17470` and, after Antigravity's [independent review](docs/atmosphere/1r5b-monsoon.md#review--26-december-2026--antigravity), switched the freeze to **[U2_broad](docs/atmosphere/1r5b-monsoon.md#revised-owner-decision--26-december-2026)** (`regional_1r5b.LADDER[1]`) at `3e17470` for 1O. `P3_belts` stays as the fixed comparison. `U2_broad` preserves the registered selection order, keeps more Arabian Sea 850 hPa speed margin (`0.60×` vs `0.53×`), and avoids `U3`'s Arabian Sea force-bearing regression and Sahara calm-hole quirk.

<a id="atmosphere-1o"></a>
#### 1O · Antigravity · General gyre-aware ocean currents

Compare currents off and on using the accepted post-1R-5b winds and coastlines. Derive warm poleward western-boundary currents and cold equatorward eastern-boundary currents and upwelling. Revisit the [1D offshore failures](docs/atmosphere/1d-terrain-ocean.md) using the [1R-2](#atmosphere-1r-2) SST benchmarks. Check signs, seasonal errors, offshore extent and pooled absolute error. Avoid double-counting Planetsmith coastal land warming.

**Exit.** Report matched SST and wind maps, changes in the 1R-5 regional checks and the shared planetary checks. Recommend retaining or omitting currents for owner review. Hand the accepted configuration to 1T.

**Result · 26 December 2026.** Registered at `8893257` (import fix `6044840`) and scored once into `.local/atmosphere/1o/`. [All three gyre candidates](docs/atmosphere/1o-ocean-currents.md#results-and-recommendation--26-december-2026--antigravity) passed all 3 SST marks (`O2_gyre_upwell`/`O3_soft`: 4-box MAE `2.014°C` vs `3.015°C` zero and `2.607°C` 1D, global valid ocean MAE `1.183°C`, Labrador flipped to `−1.02°C`, seasonal Somali upwelling swing `−1.08°C`) and passed 12 of 14 atmospheric checks. Coupling back into air temperature tripped only the two pre-pinned P3 DJF exception caps by `+0.09°` to `+0.79°` (`Arabian Sea` sfc DJF `19.95°→20.34–20.75°`, `N. Atlantic` sfc DJF `17.95°→18.05–18.17°`). No auto-freeze (`recommendation = None`).

**Owner decision · 26 December 2026.** Freeze **[O3_soft](docs/atmosphere/1o-ocean-currents.md#owner-decision--26-december-2026)** (`ocean_1o.LADDER[3]`, `α_air = 0.25`) at `6044840` as the base for `1T`, retaining `P3_belts` as the fixed comparison. Updated DJF exception caps: `Arabian Sea` surface DJF `20.34°` (`+0.39°` vs P3) and `North Atlantic westerlies` surface DJF `18.06°` (`+0.11°` vs P3); `North Pacific westerlies` surface JJA cleared back under `P0 + 10°` (`21.10°`). Remaining limits are recorded in `1o-ocean-currents.md`.

<a id="atmosphere-1t"></a>
#### 1T · Codex · Directional mountain effects and combined evaluation

The [1D ridge experiment](docs/atmosphere/1d-terrain-ocean.md#broad-terrain-response) increased pooled median direction error from 31.02° to 31.69° on M5. Reassess terrain on the accepted post-1O circulation. P3 already includes land, elevation and roughness damping. Leave those coefficients unchanged.

- Compare terrain response off, directional ridge deflection alone, lee shelter alone and both together against the same incoming wind. Distinguish cross-ridge and ridge-parallel flow. Keep this at regional grid scale.
- Reuse the Taiwan, Rockies and New Zealand samples on all four dates. Classify windward and lee cells from the untreated flow. Compare matched moving cells, report calm transitions, and separate direction error from speed error by region and side. Compare speeds with ERA5 using a common control scale. Slowing the wind alone does not establish shelter accuracy.
- Require lower pooled median direction error for deflection and improved lee speed error for shelter. Report regional losses and apply the shared planetary and 1R-5 checks before recommending either effect. Keep terrain off if neither helps.

**Exit.** Run the [1C Earth comparison](#atmosphere-1c) on the proposed combined configuration, including the terrain-off fallback. Use the same four dates, three heights, masks and calm rules, with daily-free Earth and observed-temperature results separate. Present regional and global errors, pressure and wind maps, development-world checks, retained effects and outstanding misses. Stop for owner review. Pin the approved general candidate, parameters and input hashes before 1E.

**Result · 26 December 2026.** [Registered and scored](docs/atmosphere/1t-terrain.md) at `e0b236d`. Deflection passed 14/14 and lowered pooled median error 24.82° → 23.74° on 146 moving samples, with no regional median gain. Shelter improved lee speed but missed the Arabian Sea winter cap alone. Both passed but required separate qualification. Off and deflection have full 1C comparisons. Awaiting owner decision.

<a id="atmosphere-1t-2"></a>
#### 1T-2 · Antigravity (Codex substituting) · Locate the Rockies error

**Owner direction · 26 December 2026.** Defer the 1T choice. Diagnose the 53.03° surface median on frozen O3 before any wind changes. Mountain edges and valley settlements matter even when global errors barely move. Scope is this plan, [diagnostic protocol and evidence](docs/atmosphere/1t2-rockies.md), `tools/atmosphere/run_1t2.py`, changelog and ignored local results.

1. Reproduce the exact 1T control sample. Separate calm selection, weak seasonal vectors, direction, vector error and speed. Check which cells and dates drive the result.
2. Compare upstream, crest and downstream sections, windward and lee classifications, surface and valid 850/250 hPa flow. Examine pressure gradients, observed-temperature sensitivity, earlier controls and loss of terrain detail. Compare other ranges.
3. Report the best-supported explanation, alternatives and resolution limits. Keep diagnostics separate from calibration. No model changes, tuning, freeze or reserved worlds.

**Exit.** Publish reproducible evidence and a recommendation for owner review before any new terrain work or 1E.

**Result · 26 December 2026.** [1T-2](docs/atmosphere/1t2-rockies.md#findings--26-december-2026) reproduced 53.03° on 57/144 moving surface samples versus 10.13° aloft. The largest pooled increase occurs with P3 pressure belts, especially in autumn and winter. U2 adds a summer miss. No model changes. The relative role of unresolved valleys remains unmeasured.

<a id="atmosphere-1t-3"></a>
#### 1T-3 · Claude Code · Vertical airflow and surface winds at playable mountain edges

**Owner direction · 26 December 2026.** Establish how elevation and the air above a range influence the winds a settlement experiences. Give an independent assessment before changing the wind model. Keep the 1T terrain decision open. Use frozen `O3_soft` with the 1T additions off. Scope is offline diagnostics under `tools/atmosphere/`, a report under `docs/atmosphere/`, local evidence under `.local/atmosphere/1t3/`, this plan and the changelog. Preserve earlier runs and model code. No tuning, new wind layers, gameplay changes or freeze.

1. **Review and register.** Independently review `2891347..14a1b1f` against [1T-2](docs/atmosphere/1t2-rockies.md), check the phase gate and report any disagreement. Reconcile the original 57/144 moving Rockies surface samples (53.03° median) with 250 hPa (10.13° on those 57) and 850 hPa (27.10° on only 25, surface 59.98° on those 25). Before new scoring, record hypotheses, reference availability, masks, upstream sampling, comparisons and what evidence would support or weaken each explanation.
2. **Identify playable edges first.** Verify RimWorld 1.7 settlement eligibility, hilliness and tile adjacency. Start with eligible land bordering impassable mountain tiles. Include separately identified passable valleys, passes and foothills where possible. Compare with nearby eligible land away from barriers, matched for region, season and elevation where feasible. Keep impassable interiors in the barrier and upstream geometry. They need no settlement-scale weather. Audit Real Earth’s `tileHilliness` and the development exports for missing eligibility or adjacency data. Label proxies explicitly. Report mixed 2.5° cells, edge coverage and distinct cell-dates. Do not count multiple tiles sharing one ERA5 wind as independent observations.
3. **Separate height above ground from pressure level.** ERA5 surface wind is 10 m above local ground. The model’s lower and upper winds are proxies. Compare surface vectors with local and upstream flow at valid heights, retaining the [1C masks and calm rules](docs/atmosphere/1c-earth-comparison.md). Exclude below-ground levels and report sample loss. Assess whether 700 or 500 hPa, terrain-following levels, surface pressure or vertical velocity data would resolve gaps in the cached 850/250 hPa comparison. Document sources, units, averaging and hashes for any additional data. Distinguish direct evidence for ascent, descent or mixing from directional alignment. Seasonal horizontal winds alone cannot trace an air parcel.
4. **Test competing explanations.** Compare exposed ridges, sheltered edges and windward versus lee sites using reference flow independent of the model. Examine vertical turning, speed changes, cross-ridge flow and whether current elevation and roughness drag coincide with excessive slowing. Check the P3 autumn/winter pressure gradients and U2 summer trough against earlier controls on identical samples. Separate weak winds, seasonal temperature and unresolved relief from evidence of vertical exchange. Note limits from missing humidity, snow and glacier feedback. Start in the Rockies and check whether findings recur in the Andes, Himalaya and maritime controls where coverage permits.

**Scope widened by owner · 26 December 2026.** "See if we can solve the model for mountain ranges." 1T-3 may also fit and test an offline tile-scale terrain rule under the [registered protocol](docs/atmosphere/1t3-mountain-edges.md). O3, earlier model code and gameplay stay unchanged. Adoption still needs owner approval. The owner approved a 1.5 GB sample of 0.25° ERA5 surface winds.

**Exit.** Deliver an edge-first comparison table and annotated cross-sections with denominators, calm exclusions, matched direction errors, speed bias and vector error on a common scale. Report the full-range baseline alongside playable edges, and separate Earth validation from development-world coverage. State what is supported, what remains uncertain at settlement scale and whether pressure, drag, vertical coupling or finer evidence deserves priority. Include reproducible commands and stop for owner review before any wind changes.

**Result · 26 December 2026.** [Report](docs/atmosphere/1t3-mountain-edges.md#results--26-december-2026) and [Antigravity review](docs/atmosphere/1t3-mountain-edges.md#independent-review--26-december-2026--antigravity). Broad wind causes about three quarters of the error on 9,374 playable edge tiles (though `58%` of broad MSE is ocean-calibrated speed bias and `43%` of edges sit in mixed coastal cells). Direct 2×2 separation shows high-ground pressure explains the gain and improves summer, whereas dropping drag to `r_low` causes the summer regression. Nothing adopted.

<a id="atmosphere-1t-4"></a>
#### 1T-4 · Antigravity · Mountain-edge wind, second opinion and trial

**Owner direction · 26 December 2026.** Most colonies are founded beside mountains and hills, so realistic wind there is very important. The owner wants another perspective on [1T-3](docs/atmosphere/1t3-mountain-edges.md) and a trial of its next steps. Disagreement is useful. Replace the approach below if the evidence supports a better one, and say why before scoring.

**Known.** O3's lower wind predicts surface direction on high ground better than O3's surface wind (36° → 31° over all edges). Summer gets worse in the Rockies (78° → 84°) and Himalaya (22° → 49°). Windward edges stay near 51°. No version beats a calm forecast on vector RMSE.

**Not known.** Whether pressure or drag is responsible, whether ranges turn the wind upstream, and how windy an edge is on an ordinary day.

**Scope.** Offline work in new files under `tools/atmosphere/`, a report at `docs/atmosphere/1t4-mountain-wind.md`, evidence in `.local/atmosphere/1t4/`, this plan and the changelog. Keep O3, runtime code, earlier runs and reserved worlds unchanged. Keep 1T deflection and shelter off.

1. **Review first.** Read `git diff e931655..0ccf47f` and form a view before reading 1T-3's recommendation. Check the tile graph, edge groups, broad and local split, seasonal sampling and Stage 2 selection. Look at `.local/atmosphere/1t3/views/sections.svg` against the claims made from it. Report disagreements, and fix scoped defects under the handoff rules.
2. **Register before scoring.** Commit equations, options, masks, thresholds and the choice rule. Both halves have now been seen by 1T-3, so neither is a clean holdout. Fit in both directions, also leave out one named range at a time, and call results development evidence.
3. **Separate the cause.** On high ground compare four surface winds: O3, the lower layer's pressure with surface drag, sea-level pressure with the lower layer's drag, and the full lower wind. Report by season. Explain the summer loss before building on any winner.
4. **High-ground rule.** Build it from the winner, on land only and without a slowing term. Choose on vector similarity, not RMSE, because weaker wind lowers RMSE by itself. Include the unchanged O3 and *slow only* controls.
5. **Upstream blocking.** Treat it as a hypothesis. Test whether wind slows and turns along a tall range before reaching it, using terrain several cells downwind of each site. Score windward edges separately, with a control that turns the wind at the slope only. The Chile example may instead reflect a misplaced Pacific high.
6. **Local rule last.** Add the 1T-3 surface terms without aloft terms, with their coefficients unchanged, and report the change at the tile.

**Pass marks.** On mountain edges against O3, in both fit directions: higher similarity with a 5° block interval above zero, lower median direction error on common samples, no worse direction in any season over all edges or in Rockies and Himalaya summer, and higher similarity in two thirds of named ranges with 50 or more edge tiles. For blocking, windward direction must also improve. Report tile, cell-date and calm counts, the calm-forecast RMSE and all misses.

**Inherited checks.** Run all 14, including development worlds. O3 itself has under 0.005° of headroom on two winter surface caps (Arabian Sea 20.34°, North Atlantic 18.06°). Report the result at the current caps and with a proposed 0.5° allowance on those two. **The owner has not approved the allowance.** A candidate that needs it is reported as conditional.

**Data.** Use the cached inputs. Any new download needs owner approval with file names and size. Average wind speed (`10m_wind_speed`) is the most useful addition, since seasonal vectors understate how windy a site feels. Without it, make no claim about wind strength.

**Tools to reuse.** `run_1t3.load()` returns tiles, groups, winds and splits. `run_1t3b.inherited()` runs the 14 checks for `mountain_1t3` options and needs a small adapter for other rules. The 1T-3 runs take about 35 seconds each and refuse to overwrite results. This checkout already holds the ignored data they need. A fresh clone does not.

**Exit.** An independent verdict on 1T-3, a plain answer on pressure against drag, results for the rule and for blocking, and a recommendation to adopt, continue or stop. Stop for owner review. No freeze, no gameplay change, no search beyond the registered options.

<a id="atmosphere-1t-5"></a>
#### 1T-5 · Claude Code · Winds on ice sheets

**Owner direction · 26 December 2026.** Players choose ice sheets for the challenge, so improve the wind over Antarctica and Greenland before the final freeze. e5 worsened Antarctica because it follows winds aloft where cold air drains downhill.

**Scope.** Add drainage wind on permanently frozen land and compare keeping the mountain layer on with switching it off, under the [registered protocol](docs/atmosphere/1t5-ice-sheets.md). Keep e5, O3, runtime code and reserved worlds unchanged. No fitting to either ice sheet and no downloads.

**Exit.** Score once, run all 14 inherited checks, report wind on generated ice and stop for owner review.

**Result · 26 December 2026.** [`seasonal_with_mountain`](docs/atmosphere/1t5-ice-sheets.md#results--26-december-2026) passed every mark and all 14 inherited checks. Surface wind within 45° rose from 42% to 87% in Antarctica and 12% to 63% in the Greenland region. Blizzards carry to Phases 2 and 4.

<a id="final-1e-freeze"></a>
**Historical 1T-5 control · owner approved, then reopened for [1T-6](#atmosphere-1t-6) · 26 December 2026.** Baseline for 1T-6: `P3_belts + U2_broad + O3_soft + p3d_1000_2500_e5 + seasonal_with_mountain` as scored at `8978d8a`. Pass the O3 state to [`ice_1t5.apply`](tools/atmosphere/ice_1t5.py#L45) with `OPTIONS[3]`. It applies e5 internally. Keep 1T deflection and shelter off, omit upstream blocking and leave local modifiers to 4B. The owner-approved 1P exceptions and 1T-4 misses stand.

**Codex review · 26 December 2026.** Reviewed `git diff 04c3ba7..f300412` and verified the input, code and output hashes against `.local/atmosphere/1t5/manifest.json`. The saved scores support the registered choice at the existing caps. Drainage has the correct downhill sign and pressure units. It uses O3 drag while e5 uses its adjusted drag for the background wind. All four observed-temperature dates use the fixed seasonal ice mask. No blocking defect found.

**Two limitations carried into confirmation**

1. **Greenland region.** The [127-cell land mask](tools/atmosphere/run_1t5.py#L109) includes parts of Arctic Canada and Iceland. Report 63% as a regional score. Accuracy on Greenland alone remains unknown.
2. **Frozen summits.** On `11-dev`, `earth30` and `earth40`, respectively, 77, 55 and 62 cells equatorward of 60° have ice weight above 0.5. These summits account for each world's strongest seasonal wind on ice (8.41, 8.20 and 8.08 m/s). The read-only calculation included all positive ice weights and found no speed above 15 m/s. Earth's five cells in that latitude band with any ice weight are mostly water and below 712 m. Neither they nor the reserved worlds validate summit wind strength. Check for double counting when adding local drainage in 4B and review strength across worlds in 6C.

<a id="atmosphere-1t-6"></a>
#### 1T-6 · Antigravity · Equator and monsoon timing

**Owner direction · 26 December 2026.** Hold 1E. The equatorial wind error must be fixed, and winds blowing opposite to ERA5 are serious.

**Diagnosis.** [No model change](docs/atmosphere/1t6-equator-monsoon.md). Spring and autumn over the Bay of Bengal and Arabian Sea have been mostly wrong since 1A and no mark tested them. Rebuilding from 1A in 1P also lost some spring gains from 1M. The summer trough is too short. Near the equator the seasonal pressure and the friction are both too strong, and a westward push is missing.

**Result · 26 December 2026 · Antigravity.** Pre-registered at `8c38feb` and scored once into `.local/atmosphere/1t6/` ([results](docs/atmosphere/1t6-equator-monsoon.md#results--26-december-2026--antigravity)). Selection picked **`E3_strong+M2_contrast`**, which passed **19 of 22 checks** (all 14 inherited checks, Equatorial sea `41 → 62%`, Equatorial Pacific `21 → 69%`, Bay of Bengal MAM/SON `0/0 → 94/54%`, India land MAM `13 → 78%`, World `73 → 76%`, Antarctica/Greenland unchanged, 850/250 hPa `32/27%`) and **missed 3 Arabian Sea checks** (`MAM 32.0%`, `SON 0.0%`, `JJA 69.1%` vs `75.6%`). No freeze. Awaiting owner decision; 1E stays on hold and `parity-beta*` sealed.

<a id="atmosphere-1t-6b"></a>
#### 1T-6b · Codex · Equatorial and monsoon follow-up

**Approved 26 December 2026.** Carry forward the three Arabian Sea misses, Indian Ocean, Maritime Continent and East Asia regressions and excessive winter speeds for investigation. Correct per-world temperatures, check every combination and correct attribution. Scope covers the offline 1T-4 inherited adapter, 1T-6 model and runner, 1T-6b comparison and evidence. No freeze or 1E access.

**Scored 26 December 2026.** [Results and corrections](docs/atmosphere/1t6b-followup.md#results--26-december-2026--codex). C+M2 passed 14/14 inherited, 19/22 original and 1/8 extra. All seven candidates missed Arabian Sea spring, summer and autumn. The owner requested a 1T-6c handoff to Claude Code. These misses remain open and no candidate is frozen.

<a id="atmosphere-1t-6c"></a>
#### 1T-6c · Claude Code · Arabian Sea wind diagnosis

**Ready for handoff · 26 December 2026.** Review `git diff 915a103..fe20c82` against the [1T-6b registration and results](docs/atmosphere/1t6b-followup.md). Keep Final (1T-5) as the baseline. Use the corrected 1T-6b controls. The owner requested diagnosis planning while the regional misses remain open. No acceptance thresholds have changed.

**Scope widened by the owner · 26 December 2026.** A review of 1T-6b agreed with its verdict and found the eastward shortfall in regional-mean Arabian wind in all 12 months, largest in summer. Question 1 now covers the full year with Bengal as control and traces the weak summer flow first. Report the share of reversed winds for every region and season. The open misses stay open until 1T-6c reports.

**Questions and evidence**

1. **Annual cycle, summer first.** Compare all 12 months, including why summer flow is too weak. For April and October determine whether the apparent lack of eastward flow is widespread or an artifact of averaging opposing winds. In the Arabian Sea compare Final, E3+M2, C+M2, PC+M2 and PC+L with ERA5. Use Bengal as the neighboring control. Report area-weighted eastward and northward components, speed, direction and the share more than 90° wrong. Distinguish weak or excluded cells from actual reversals. Keep monthly vectors separate from the seasonal MAM/SON scores. C+M2 scored 0% within 45° in Arabian autumn with 58.2% opposed.
2. **Winter.** Explain why C+M2 gives 6.61 m/s and 18.39° Arabian regional error while PC+M2 gives 5.76 m/s and 24.44° against ERA5 speed 4.55 m/s and the 20.34° cap. Compare E3+M2, P+M2, C+M2 and PC+M2 to isolate pressure and momentum at fixed drag. Separate pressure-gradient magnitude and direction, including the gradient of the spatial multiplier. Trace how drag, rotation and carried momentum affect the final vector. Check Bengal and the equatorial Indian Ocean for the same mechanism. Distinguish regional vector error from cell-level agreement.
3. **Interpretation.** Rank supported causes, uncertainties and any evidence against each explanation. Account for the remaining Arabian summer miss, Indian Ocean and Maritime Continent losses, and East Asian autumn sensitivity when recommending what to preserve. Identify one general physical hypothesis for a future trial only if supported. Explain which existing metric could falsify it.

**Scope.** Start with `.local/atmosphere/1t6b/{manifest.json,results.json,regions.csv,monthly.csv}` and the [registered runner](tools/atmosphere/run_1t6b.py). Verify hashes for the sources and outputs used. If intermediate fields are missing, reconstruct only the registered states needed from cached inputs in `tools/atmosphere/diagnose_1t6c.py`. Match the existing masks, speed thresholds, scales, adjusted annual fields and monthly SST convention. Check reproduced values against saved rows before drawing conclusions. Write new evidence under `.local/atmosphere/1t6c/`. Preserve prior evidence. No candidate search, tuning, full rescoring, downloads, game launch, freeze or access to `parity-beta*`.

**Diagnosed 26 December 2026 · Claude Code.** [Findings](docs/atmosphere/1t6c-arabian-sea.md). Summer flow is weak because the wind responds too little to pressure in both monsoon seas. The cause is unknown and excess tropical drag is ruled out as the main one. In April and October the east–west and north–south pressure slopes are about equally wrong. Pressure flattening causes the winter speed rise and the multiplier's edge causes most of P's direction failure. One hypothesis, that monsoon pressure should vary with land heating along each latitude, is recorded with a test that could disprove it. The three Arabian misses and the regional losses stay open. No candidate is frozen.

**Exit.** Record commands, input provenance, matched values, limitations and findings in `docs/atmosphere/1t6c-arabian-sea.md`. Update the plan, changelog and handoff, commit locally and stop for the owner. An inconclusive result should state what evidence is missing. 1E stays blocked.

<a id="atmosphere-1t-6d"></a>
#### 1T-6d · Antigravity · Smooth shelter, tight coastal drag, and seasonal land heating

**Approved and revised 26 December 2026 · Owner chose Option 1 after the 1T-6c review.** One registered offline trial isolating the three directly evidenced defects found in [1T-6c](docs/atmosphere/1t6c-arabian-sea.md) and its review. Full equations, constants and decision rules are pre-registered in [docs/atmosphere/1t6d-shelter-drag-heating.md](docs/atmosphere/1t6d-shelter-drag-heating.md).

**Dropped from the earlier draft.** Cause `R` (warm-sea rain low) has the wrong east–west sign on the `O3` ocean grid (western Arabian Sea is warmer than eastern Arabian Sea in all four seasons and warmer than Bay of Bengal in SON). The 4-season Arabian east–west sign requirement is also dropped because ERA5's SON low sits over the Bay of Bengal while Arabia stays warmer than India.

**Open at registration.** The three Arabian Sea misses, the Indian Ocean, Maritime Continent and East Asia losses, high winter speeds and the weak summer wind response. Starting this trial does not accept any of these.

**Three isolated mechanisms**

1. **`S` · Smooth basin-fetch shelter (paired with `C` as `SC`).** Periodic zonal Gaussian smoothing (`SHELTER_SIGMA_LON_DEG = 18.0°`) of `equator_1t6.open_ocean_weight(grid)` before applying it to `dp_eq` and `lam`. Cuts `P`'s spurious Arabian cap-box gradient by >92% (`+0.0394 → +0.0030`) while preserving `EqPac = 0.94`, `ArabCap = 0.22`, `Bengal = 0.13`, `EqInd = 0.18`.
2. **`D` · Tight coastal drag.** Recompute surface drag with `grid.land_frac * elev_norm` (fixing unweighted coastal elevation drag) and `TIGHT_DRAG_SMOOTH_DEG = 1.0°` instead of `2.5°` (Arabian Sea `0.194 → 0.165`, Bay of Bengal `0.210 → 0.182`, open-ocean trades unchanged at `0.135`). Use the same `land_frac * elev_norm` smoothed at `1.0°` inside `e5`'s `extra_elev` relief. Surface layer only (`r_low_eff` and `r_upp_eff` untouched).
3. **`H` · Seasonal-anomaly land heating (optional isolated arm).** Row-mean-preserving surface pressure term from `land_frac * (t_sl_c - annual)` with `C_SEASON_HEAT = 0.5 * cfg.thermal_pressure_coeff` (`0.425 hPa/°C`), faded smoothly between `32°` and `58°` latitude. Surface layer only.

**Arms (7 total, all with `E3` base constants and `M2` timing unchanged):** `Final` (1T-5 control), `C+M2` (1T-6b top control), `PC+M2+I` (unsmoothed shelter edge control), `SC+M2+I`, `SC+M2+I+D`, `SC+M2+I+H`, `SC+M2+I+DH`.

**Checks (31 total).** All 14 inherited checks at exact `1O`/`1T-4`/`1T-5` caps, all 22 original `1T-6` checks, all 8 `1T-6b` safeguards, and 1 new `1T-6c` reversed-wind safeguard (`reversed_guard`: `≤ +5` points above `Final` in every region and season with `≥ 30` scored cells).

**Scope and exit.** Offline only. Put new code in `tools/atmosphere/fix_1t6d.py` and `tools/atmosphere/run_1t6d.py`, leaving all earlier atmosphere modules untouched. Preserve `.local/atmosphere/1t6d/planning.txt`. Verify structure and commit pre-registration before scoring once into `.local/atmosphere/1t6d/`. Record mechanism verdicts (`S`, `D`, `H`), what got worse, and a recommendation for the owner. No auto-freeze, downloads, game launch, or `parity-beta*` access during 1T-6d.

<a id="freeze-1t6d"></a>
**1E freeze · owner approved 27 December 2026.** Pin `SC+M2+I` at `f239ef8`. The [registered trial](docs/atmosphere/1t6d-shelter-drag-heating.md) ranked it first with 24/31 checks (20/22 including the 14/14 inherited gate, 4/8 safeguards, reversed-wind guard failed). The formal `S` verdict remains false. Exclude `D` and `H`. Codex verified the saved code, output and planning file hashes against `.local/atmosphere/1t6d/manifest.json`. The recorded 112 states had zero seams and zero non-finite values.

**Reproduce the candidate.** Follow the [development-world calculation](tools/atmosphere/run_1t6d.py#L227). Use `P3_belts + U2_broad + O3_soft` via `run_1t6._base_o3` and the ocean-adjusted annual mean via `adjusted_annual`. Pass each O3 state once to [`fix_1t6d.apply`](tools/atmosphere/fix_1t6d.py) with `OPTIONS["SC+M2+I"]`. This includes e5 and seasonal ice drainage, smooth shelter for pressure and momentum, M2 timing and inland blending. Keep the saved common scales. The runner's `Final` is the old 1T-5 control. Use the original `M0_baseline` for the 1E comparison.

**Accepted for confirmation.** All seven misses remain visible. Arabian Sea direction within 45° reached 20.5% in MAM and 1.8% in SON against 50%, and DJF speed rose 0.51 m/s against a 0.50 allowance. Equatorial Indian Ocean DJF agreement fell 7.1 points and MAM winds over 90° wrong rose 11.4 points to 51.2%. Maritime Continent SON and DJF agreement fell 13.5 and 17.1 points. July Arabian Sea speed remains weak (5.78 vs 9.29 m/s). Across equatorial seas within 8° of the equator, lower and upper direction agreement is only 31.8% and 26.7%. Earlier accepted exceptions and [ice limitations](#final-1e-freeze) stand. Carry these risks to the [later reviews](#circulation-reviews).

<a id="atmosphere-1e"></a>
#### 1E · Claude Code · Confirmation and cost

**Next · Claude Code · 27 December 2026.** Check the phase gate and review `git diff 23e4f9b..f239ef8` against the [owner-approved freeze](#freeze-1t6d) before opening any reserved exports. Record the pinned configurations, [1D criteria](docs/atmosphere/1d-terrain-ocean.md), [1P exceptions](#atmosphere-1p) and numeric tolerances before measurement. Open `parity-beta*` only for 1E confirmation. Keep the model fixed through Gate A.

Compare the original and frozen candidate on the reserved full `parity-beta` family, reporting variants as related cases. Apply the predeclared 1D confirmation criteria with the owner-approved 1P annual and open-ocean belt measure. Report per-date full-world differences separately. Do not tune on confirmation results. Check repeated queries, reversed tile order, switching worlds and seasonal wrap. Compare numeric outputs within declared tolerances and isolate any differences.

Measure cold preparation, warmed sample cost, memory, allocations and batch cost for representative landing queries. Record machine, sample count, median and tail timings. Separate input decoding, calculation and rendering. Estimate the cost for the 20-year outlook with explicit assumptions. Actual steered-track timing belongs to Phase 3. The proposed 50 ms is unverified.

**Result · 27 December 2026.** Registered at `27f5810`, run once ([evidence](docs/atmosphere/1e-confirmation.md)). `parity-beta` misses the 850 hPa ocean mark on day 50 (12.30° against 10°). Its three variants pass every mark. Repeat, world switching, tile order and year wrap all pass. Preparation takes 211 ms per world in Python and a landing query 0.044 ms. The follow-up found the strongest 250 hPa wind at 14° latitude on all seven generated worlds, against about 30° on Earth. Mountain-edge direction error improved from 46.4° to 31.5°.

**Owner decision · 27 December 2026.** Accepted the miss and asked to fix 250 hPa first ("Accept and fix first"). Keep the frozen surface and 850 hPa winds and fix 250 hPa in one short stage ([1U](#atmosphere-1u)) before Phase 2. **Still proposed:** calibrate midlatitude 850 hPa speed in 2B, watch winter trade-wind peaks in 2C, and interpolate the four seasonal ocean states before 2D.

**Exit and Gate A.** Provide a reproducible comparison, cost table, unresolved risks and recommendation for each height and geographical effect. Present the owner with seasonal maps, Earth errors and reserved-world results. Record approval, requested revision or deferral before planning Phase 2 in detail.

<a id="atmosphere-1u"></a>
#### 1U · Claude Code · Upper wind fix

**Scope.** Correct only the 250 hPa wind, as a last step after the frozen model. Surface and 850 hPa results must stay exactly equal. Rules and marks are in the [stage document](docs/atmosphere/1u-upper-wind.md). The owner gave this stage to the session that measured 1E, so it stays with Claude Code. **Phase gate:** the 1E miss is accepted and nothing else is open.

**Result · 27 December 2026.** `FZ` (flatter tropical temperature aloft plus overturning) moves the jet out of the tropics (14° to 34°, a latitude largely set by the fix) on all seven generated worlds and raises 250 hPa agreement on Earth from 82.8% to 87%. Lower heights are exactly unchanged. It misses NW Pacific steering (38% of summer area over 90° wrong, limit 25%, and 53% at 250 hPa alone) and worsens the Equatorial Pacific and Atlantic. The [follow-up](docs/atmosphere/1u-upper-wind.md#follow-up) traced the miss to missing east–west differences aloft.

**Owner decision · 27 December 2026.** The owner froze `FZ`, accepted the confirmation issue and approved 1U-2 with both safeguards.

**Exit.** Report every candidate, recommend one, and stop for the owner to approve the new freeze before Phase 2 planning. No game launch.

<a id="atmosphere-1u-2"></a>
#### 1U review and 1U-2 · Codex · Storm steering winds

**Step 1 · Reviewed, 27 December 2026.** Codex agreed with conditions. The [review](docs/atmosphere/1u-upper-wind.md#codex-review) reproduced the scores. Earlier exceptions stand. No open PRs, remote check runs or unapproved blockers.

**Step 2 · Scored, 27 December 2026.** Neither addition passed. Water left NW Pacific blend opposition at 38.5% in summer and 29.4% in autumn. Summer land worsened both. Both preserved the equatorial Atlantic. Keep `FZ` and carry steering to 3A. [Results](docs/atmosphere/1u2-steering.md#results--27-december-2026--codex). [Claude Code agreed](docs/atmosphere/1u2-steering.md#claude-review) after reproducing them. The Earth input lacks the west Pacific warm pool, so the water trial had almost no heat source there. It also failed with observed temperatures.

**Trial design.** [Registered rules and safeguards](docs/atmosphere/1u2-steering.md) cover both the upper layer and the steering blend, with no equatorial Atlantic regression. Add the missing east–west pattern to the 250 hPa wind, in a new module that runs after `FZ`.

- **Idea.** Very warm tropical water and summer monsoon land push air up, which builds high pressure aloft on the poleward side. Air circles that high, giving winds from the east on its equatorward side. Drive it from how much warmer each place is than its latitude's average, using the world's own temperature, land and season. No Earth coordinates or region names.
- **Protect the jet.** Remove the average along each latitude from the added wind, so the `FZ` jet and its latitude marks stay the same.
- **Candidates.** `FZ` as control, warm water only, and warm water plus summer land. One strength, chosen and explained before scoring. One round only.
- **Marks, fixed and committed before scoring:**
  - Surface wind, 850 hPa wind and pressures exactly equal to the frozen model. No bad values or seams. All 1U jet marks still pass.
  - NW Pacific even blend at least 50% within 45° and no more than 25% over 90° wrong, in summer and autumn.
  - Every other storm basin and season in `diagnose_1e.BASINS` no more than 5 points worse than `FZ`. Australia in southern summer better than `FZ` (28% within 45°, 58% over 90° wrong).
  - Equatorial Pacific over-90° share lower than `FZ` (44%). World agreement no lower than `FZ`, and average vector error no higher.
  - Development worlds: strongest added wind and its location reported, with maps.
- **Not a fix.** Do not change the 850/250 weight to pass. It helps the NW Pacific and harms the Atlantic, southern Indian and Australian basins.
- **If it misses.** Keep `FZ`, record the miss and carry steering to 3A. No second round.

**Exit.** Update the stage document, plan and changelog, commit locally and stop for the owner. No game launch or reserved worlds. Phase 2 starts after the owner's final freeze.

**For 3A, not now.** [3A-1](#atmosphere-3a) tests steering weights on the two saved levels. Winds interpolated between them add no information. Ask the owner before downloading observed 700 and 500 hPa winds.

<a id="atmosphere-roadmap"></a>
### Phases 2–6 · Roadmap, revised 27 December 2026

**Owner direction · 27 December 2026.** Local Weather will become standalone. A player using any planet-building tool should be able to add this mod and get convincing weather that respects that world. **Scope decided the same day:** this release keeps Planetsmith required, and standalone is the next release. Stages here build and test on Planetsmith worlds only. They keep world data behind one neutral input so the later move stays easy. The owner also approved the new stage order, the rain rule, an early trial in the game and wind-bent storm tracks. Later that day the owner replaced the bend with [storms that steer themselves](#atmosphere-phase-3).

**The wind model is finished for now.** `SC+M2+I` followed by [`FZ`](docs/atmosphere/1u-upper-wind.md) is the base wind. Its known misses stay recorded, and storm steering goes to 3A. Reopen it only when a ten-day sequence or storm track visibly fails because of it, with a scoped proposal to the owner first.

<a id="world-data-rules"></a>
#### World data rules

These keep the next release easy without adding work to this one. [Evidence](docs/atmosphere/assumptions-review.md).

| Level | Data | Rule |
|---|---|---|
| **1. Any planet** | Tile position, land and water, elevation, hilliness, biome, annual temperature, annual rainfall, world seed | Always read. Never changed |
| **2. Worked out by us** | Seasonal temperatures, wind belts, distance from the sea, dryness, sheltered and windward sides, monsoon strength, coastal warmth | Next release: calculate from level 1 when no source supplies it. In this release, read Planetsmith's values |
| **3. Supplied by a source** | Planetsmith's bent storm track, seasonal temperatures, distance inland, rain shadow, monsoon and coastal values | Used throughout this release |

- **The world wins.** Never alter its temperature, rainfall, biomes or terrain. If our wind disagrees with a wet or dry region, keep the region.
- **Rain rule.** The world sets *how much* rain a place gets in a year. Our weather decides *when* it falls and from which direction. Planetsmith placed its rain with its own fixed belts, and our yearly wind blows the opposite way over 16–22% of land on the development worlds.
- **One way in.** Weather code reads the neutral world input ([`WorldInput`](tools/atmosphere/contract.py) offline, its runtime version from T1). No weather calculation names Planetsmith, Worldbuilder or Earth. This release needs only the Planetsmith reader in the game.
- **Note new dependencies.** When a stage starts using a level 3 field, record it in the handoff for the next release. No separate test without Planetsmith data is needed. Earth remains the check against reality.
- **Missing is not zero.** Label absent fields and partial planets as unknown. Avoid effects that need the missing part.

<a id="world-value-checker"></a>
#### World value checker · owner approved the idea, 28 December 2026

**Order changed later the same day.** The checker comes after [Earth calibration](docs/atmosphere/3e-earth.md) and a test on a default Planetsmith world. Earth is the benchmark for typhoon rules until then.

<a id="planet-calibration-last"></a>
**Planet calibration waits for the finished model (owner, 28 December 2026).** Do not calibrate on default Planetsmith planets until the whole wind model and its features are fixed. The finished model tells us which benchmarks and norms to use. The planet test, the birth rate and yearly cap for generated worlds, the checker's ranges and the runtime checker all move to 6C. Until then, Earth is the only benchmark. Earlier in-game stages may run on a Planetsmith world to check that features work, but must not tune to it.

**Order updated by the owner, 30 December 2026.** Recalibrate on Earth with ERA5 climate first, then the checker on the Real Earth mod, then default Planetsmith worlds. [Current 6C steps](docs/atmosphere/6-release-plan.md#6c--wind-model-and-calibration). The rules and lists below still apply where they agree.

**Phase 1 wind review in 6C · owner deferral, 29 December 2026.** Finish the planned weather features first. Keep the current atmosphere and terrain rules fixed during 4F. The [4F-2B comparison and turbine settings](docs/atmosphere/4f-gameplay.md#provisional-turbine-settings-and-6c-review) are the baseline for the following checks.

1. Audit which Phase 1 choices depended on Worldbuilder Real Earth climate fields. Repeat those comparisons on the completed model with the original preset, ERA5-corrected inputs and the same independent observations. Track the input versions, grids and season definitions. Include the wider Earth sample and distinguish mean vectors from hourly speeds.
2. Separate pressure gradients, surface drag, moving systems and wind variability from terrain and breezes. Compare speed distributions, prevailing directions and strong and calm spells. Check downstream effects on rain, temperature, typhoons, storm tracks, fire, visuals and turbine viability. Report before revising the frozen model. The five cities alone cannot justify a global multiplier.
3. After any model or Value Checker change, repeat the paired comparisons, all nine turbine combinations and Weather tab estimates across sheltered, open and coastal sites. Check that genuinely poor sites remain possible. Revisit `WeatherTransitions.HeavySnowMm` (`3.0 mm/h`) and `StormLooks.WhiteoutMs` (`6.0 m/s`) once base wind is retuned. Record the impact before finalizing the speed curves and defaults. Keep the default-planet and Value Checker work in 6C.
4. **Bring back site filters for the new weather (owner, 30 December 2026).** Do this after the wind review, because the wind filters depend on it. All site filters are hidden while the new weather is ticked, since they answer with 1.1's rules. Reading ten years for every land tile takes about 100 minutes, so find a cheaper way, such as reading a sample of tiles or using the planet's seasonal fields. Check the answers against the Weather tab. Start in [TileTraits](src/Filters/TileTraits.cs).

Local Weather checks each world's values when it loads and brings extremes into the range our weather expects. Players get sensible weather on any planet without tuning. **It is part of the mod and has no off switch** (owner decision, 28 December 2026). The Workshop page and mod options should say plainly that Local Weather works correctly within a range of world values and moderates anything outside it. This replaces further tuning of typhoon paths toward Earth. The [last trial](docs/atmosphere/3a-tropics-trial.md#result--28-december-2026) showed one fixed correction cannot suit both Earth and generated worlds.

**What it does.** The checker sits behind the neutral input and works on our own copy. The world's temperature, rainfall, biomes and terrain never change.

| Value found | Action |
|---|---|
| Inside the expected range | Used exactly as it is |
| Beyond the range | Eased smoothly toward a limit, keeping the order. A hotter world stays hotter and a stormier one stormier. Never a simple cut-off |
| Missing or impossible | Labelled unknown. Use a documented fallback, or leave out the effect that needs it |

- **No visible edge.** The owner does not want moderation to feel artificial. Easing starts gently at the edge of the range and grows with distance, with no kink. Two different extreme values never become the same one. Ease the broad pattern across the whole planet and keep local differences on top, so no region turns flat and neighbouring tiles never jump. Test this on maps as well as numbers.
- **Check patterns as well as single values.** The typhoon problem came from how fast the tropics cool away from the equator. Every single temperature was plausible. Start with that slope, seasonal range, sea warmth, land share, rainfall and elevation, and add others only where a weather rule reads them.
- **Check results too.** Good inputs can still combine badly. Limit wind and storm speeds, and keep typhoons on their own side of the equator.
- **Keep worlds different.** Calm and volatile places are both wanted. Set wide limits, and report how many values each world has eased. If ordinary worlds are eased often, the range is too narrow.
- **Scope.** Eased slopes feed typhoon steering first. On 31 December 2026 the owner extended this to typhoon birth and strength. Everyday winds and rain keep the world’s own values until tested. The owner reopened all Real Earth climate inputs on 30 December 2026, including those used for everyday winds. Keep the wind coefficients fixed. The steering-first restriction still applies to the generated worlds.
- **Same result every time.** Calculate from the world on load. Save nothing, and give the same answer after a reload.
- **Tell the player simply.** One line in the mod options, such as "This planet's tropics cool unusually fast. Typhoon paths were adjusted." Full details stay in developer diagnostics.

**Settings on top.** Typhoon paths ("Classic", the 1.1 curve, or "Follow this planet's winds"), westward push, typhoon frequency, storm strength and wind strength. Show a year of typhoon tracks on the world map as they change. Changes should reach future storms only, and the method needs its own check because storms are calculated and never saved. "Classic" is also the fallback when a world's data cannot support wind-driven paths.

| When | Work |
|---|---|
| 6B | Settings, map preview and the player's one-line note |
| 6C, in order | Benchmarks and norms from the finished model · test on a default Planetsmith planet · birth rate and yearly cap · checker ranges, registered with their sources · runtime checker behind the neutral input · calibration across Planetsmith worlds. Pass on behaviour: no equator crossings, no runaway speeds, paths that differ |
| Next release | Vanilla, Worldbuilder and Realistic Planets 2 worlds, whose ranges are not known yet |

#### Stages

Each phase needs a detailed plan and earlier-phase check before work begins.

| Phase | Stages in order | Owner gate |
|---|---|---|
| 2 · Everyday weather, offline | **2A Antigravity** moving highs, lows and fronts · **2B Codex** moisture, rain timing and temperature changes under the rain rule · **2C Claude Code** clouds, sky signs, ten-day sequences and educational HUD mockups · **2D Antigravity** review at coast, inland and mountain-edge colonies | B · Does ten days of weather make sense? |
| T · One-colony trial, in the game | **[T1 Codex passed, 27 December](#t1-evidence)** neutral world input at runtime, with the Planetsmith reader · **[T2 Claude Code passed, 27 December](#t2-evidence)** one colony living through Phase 2 weather with simple sky and HUD signs · **[T3 Antigravity passed, 27 December](docs/atmosphere/t3-readability.md)** readability review · **[Gate T passed by owner, 27 December](#gate-t-passed)** | T · Is it readable and fun? |
| [3 · Tropical systems](#atmosphere-phase-3) · proposed | **3A Codex** steering weights, then storms that move by themselves · **3B Antigravity** independent size and intensity, eye and decay · **3C** initial comparison and [four correction rounds](#atmosphere-3c-1) · **3D Codex** five-day forecasts, then passage timing, rain, floods and performance | C · Storm behaviour and cost |
| 4 · RimWorld integration | **4A Claude Code** full runtime field and interfaces, built on T1 · **4B Antigravity** local winds, mountain and hill edges first, then coasts and valleys · **4C Codex** hybrid authority, vanilla protections and storyteller · **4D Claude Code** clouds, shadows and directional effects ([owner notes](#t2-owner-review)) · **[4E Antigravity](docs/atmosphere/4e-readability.md)** visual review deferred by owner · **[4F Codex](docs/atmosphere/4f-gameplay.md)** wind power and storm effects (**Gate D passed, 29 December 2026**) | D · Passed |
| 5 · Player experience | **[5A](docs/atmosphere/5a-hud.md)** (**5A-1 Antigravity complete**, **5A-2 Claude Code complete**, **5A-3 Antigravity complete** · `sky-hud-5a3.feature` 1/1, middle-level tooltips locked; Codex skipped due to quota) · **[5B Antigravity](docs/atmosphere/5b-accessibility.md)** accessibility and shadow review (complete, clips approved) · **[5C](docs/atmosphere/5c-typhoons.md)** 5C-1 fronts deferred to extratropical cyclones, 5C-2a–5C-4 complete (reviewed and fixed at `9a27336`), 5C-5 Antigravity complete (`pickle-u8e9gppr` 1/1, accepted 30 December, revisit after 6C), supercell rate corrected at `61b8933` · **[5D Claude Code](docs/atmosphere/5d-presentation.md)** presentation, warnings and forecast consistency (5D-1 to 5D-3 complete offline, 5D-4 complete, look approved, 5D-5 complete (`pickle-ld47txy0` 1/1, pictures approved)) · **[5E Codex](docs/atmosphere/5e-coherence.md)** gameplay and visual coherence (Gate E passed 30 December 2026) | E · Player experience |
| [6 · Compatibility and release](docs/atmosphere/6-release-plan.md) · owner direction approved 30 December 2026, the linked plan replaces the order in this row | **[6A Codex complete](docs/atmosphere/6-release-plan.md#6a-results)** save tags, migration, fallback, API and [pre-load flood overrides](docs/atmosphere/5c-typhoons.md#5c-3-review-correction--30-december-2026) · **[6B-1 Claude Code complete](docs/atmosphere/6-release-plan.md#6b-1-results)** settings, upgrade notice and API-only reset guard · **[6B-2 Claude Code complete](docs/atmosphere/6b2-storm-settings.md)** typhoon settings, localization moved to 6B-3 · **6C-1 and 6C-2 complete** · **[6C-3 complete, 6C-4 ready](docs/atmosphere/6c3-recalibration.md)** more frequent, slower ordinary pressure systems and a constant moving background · **6C-4 to 6C-6** typhoon rescore, value checker and final values · **[Winter cyclones](docs/atmosphere/winter-cyclone-reference.md)** separate 1.2 work · **[6D Codex complete](docs/atmosphere/6d-performance.md)** performance and compatibility · **6E Claude Code** Workshop text and art · **6F Antigravity** final visual review · **6G Codex** packaging and handoff | F · Owner approves and uploads |

**Labels changed on 27 December 2026.** Documents written before then use the old Phase 2 letters: clouds were 2A (now 2C), pressure systems 2B (now 2A), moisture and rain 2C (now 2B), ten-day sequences 2D (now 2C) and review 2E (now 2D). Phases 3–6 keep their letters.

#### What each early stage must show

- **2A · Highs, lows and fronts.** Systems born from world seed and date, carried by the base wind. Passages should be frequent in middle latitudes and rare in the tropics. The same front reaches two colonies in the right order. Check two carried items first: 850 hPa winds over midlatitude oceans are 24–45% too slow in the north, and upper winds come out about 36% too strong with Planetsmith's temperature pattern.
- **2B · Moisture and rain.** Yearly rain at a site stays close to the world's own figure, and wet and dry seasons stay believable. Try reading the wet side of a mountain range from the world's rainfall, so rain arrives from a sensible direction. Deserts stay dry even when hot. Check for winter trade winds that are too strong. Planetsmith temperatures include random variation, so do not treat every warm patch of sea as a real current.
- **2C · Clouds and sequences.** Cloud follows from 2A and 2B, never from a separate roll. Interpolate sea temperature between the four sample dates first. Avoid upper-wind cloud signs near the equator and in the tropical NW Pacific, or on similar geography.
- **2D and T3.** Judge what a player sees over ten days at three kinds of colony. Wind scores are supporting evidence only.
- **T1 and T2.** Keep this small and behind a developer switch, with 1.1 behaviour unchanged when it is off. T1 replaces the [nine direct Planetsmith readers](docs/STANDALONE_PROPOSAL.md#41-current-planetsmith-coupling-audit) only where the trial needs it. Confirm the seasonal curve in game code.
- **3A.** Storms from one birthplace should take visibly different tracks. The turn comes from poleward drift out of the trades into the westerlies, never from a drawn curve.

<a id="circulation-reviews"></a>
#### Regional wind reviews · owner approved 27 December 2026

Keep `SC+M2+I` with `FZ` as the comparison for later changes. Use Earth and development worlds with analogous geography. The `parity-beta` family is no longer unseen. If downstream evidence shows a persistent circulation error, bring the owner a scoped proposal before revising the equations. Compare against the freeze at all affected heights, including reversed winds and seasonal means. Use geography and physical inputs, never Earth-specific corrections.

- **2A–2D · Pressure, moisture and rainfall.** Separate seasonal pressure errors from weak wind response over the Arabian Sea and possible compensation over Bengal. Trace lower-level moisture across the equatorial Indian Ocean to Indian land. Check monsoon onset, retreat and inland reach, migration of the rain belt, the opposite season in Australia, island convection and windward rain shadows. At 2D compare sequences and seasonal averages to see which biases persist.
- **3A–3C · Storm steering.** Compare lower and upper flow independently and in the steering blend. Check every storm basin, including Australia in southern summer. Use 20-year tracks to assess curvature around pressure systems, movement, trapping, equator crossings and landfall distributions. Keep local winds out of steering.
- **4B · Local geography.** Start with mountain and hill edges, where most colonies are. Hold regional flow fixed across an exposed coast, sheltered valley, mountain pass and small island. Check day/night breezes, terrain shelter, channelled wind and rainfall contrasts around archipelagos. Report remaining regional errors separately.
- **5D–5E and 6C · Presentation and calibration.** Check that cloud motion, forecasts and warnings agree with the weather colonies experience. Revisit persistent biases across world types and geographical extremes before release.

**Next release.** Standalone: readers for vanilla and Worldbuilder planets, derived climate fields, optional Planetsmith loading and testing without it. Planetsmith stays required until then.

**Still separate decisions.** Live Real Earth compatibility, weather technology and modded turbines.

**Weather Tech add-on candidates · 29 December 2026.** The owner wants to consider smaller 1 kW and 2 kW machines and vertical-axis turbines later. Keep new buildings in the add-on. Treat generator rating and rotor design separately so a vertical-axis machine can have its own power curve and ignore facing. See [wind calibration](docs/atmosphere/4f-gameplay.md). **Also deferred here (5A decision, 29 December 2026):** an in-game **Sky Field Guide / cloud encyclopedia** dialog showing all ten cloud types and weather signs.

<a id="atmosphere-phase-2"></a>
### Phase 2 · Everyday weather over ten days

**Owner decision · 27 December 2026.** Approved the offline 2A–2D plan with **moderate pacing** under the [Planetsmith-only roadmap](#atmosphere-roadmap). At Gate B the owner decides whether the weather is worth trying in one colony.

**Entry check through `9289533`.** No open items found. Checked the archived releases, §5 and §9 decisions, tags through `v1.1.0`, runtime diff since that tag (preview only), Phase 1 tools and evidence, and the preceding assumptions diff. No open GitHub issues or PRs returned. No combined statuses or push runs listed at `origin/main` (`7b31843`). The 86 local commits have no remote verification.

**Status only.** Earlier release exceptions in the [Phase 1 entry check](#atmosphere-phase-1) stand, including Windows and suppressed forecasts, the accepted two-colony test limitation and unrelated ForestRainCounts skip. The owner accepted the [surface and regional limitations](#freeze-1t6d) and [1E day 50 miss](docs/atmosphere/1e-confirmation.md). Keep [FZ](docs/atmosphere/1u2-steering.md) and carry tropical steering to 3A. No further Phase 1 tuning. Bring a scoped proposal first if a visible sequence or track failure implicates the base wind.

| Stage | Default turn | Starts after | Output for the next turn |
|---|---|---|---|
| [2A](#atmosphere-2a) | Antigravity | **Complete · Pass 2 passed, 27 December 2026** (`blend_bounded` selected; [report](docs/atmosphere/2a-systems-and-fronts.md)) | Fixed sites and clock, moving systems, crossing records |
| [2B](#atmosphere-2b) | Codex | **Complete** ([81/81 after second correction](docs/atmosphere/2b-rain-temperature.md)) | Moisture, temperature and timed precipitation at each site |
| [2C](#atmosphere-2c) | Claude Code | **Complete · 27 December 2026** ([rules and results](docs/atmosphere/2c-clouds-and-sequences.md)) | Cloud layers, ten-day strips and low-tech HUD mockups |
| [2D](#atmosphere-2d) | Antigravity | **Complete · Gate B passed by owner, 27 December 2026** (`fronts_v2`; `earth30` `70.4 h` interval note accepted; [2D review](docs/atmosphere/2d-review.md), [results](docs/atmosphere/front-variety-proposal.md#gate-b-revision-fronts_v2-results--27-december-2026--dec9a8b)) | Independent reading of the strips and Gate B recommendation |

#### Decisions on the [assumptions review](docs/atmosphere/assumptions-review.md#phase-2-recommendations)

The owner chose moderate pacing. These are illustrative crossings at one midlatitude site during ten game days. A passage lasts from the first local change to clearing. A travelling system can live 3–8 days and affect many sites.

| Pace | Example arrival days | Typical local passage | Median interval target |
|---|---|---|---|
| Quiet | 2, 8 | 18–30 hours | 5–7 days |
| **Moderate · approved** | 1, 5, 9 | 12–24 hours | 3–5 days |
| Busy | 1, 3, 5, 7, 9 | 8–16 hours | 1.5–2.5 days |

Moderate leaves room to notice the approach, watch a front pass overnight and spend several days between systems. Measure intervals over whole years. Never schedule a quota per strip.

- Adopt recommendations 1, 2, 3, 5 and 6. Fix the pace, use stateless systems, compare transport speeds, lock sites early and score rain amount and timing separately.
- **4 · I would use game time for the pass mark.** A published Earth frequency alone cannot choose a readable cadence for a 60-day year. Use the saved seasonal ERA5 means for spatial and seasonal comparisons only. Label passage targets as design choices. Claims about real passage rates need an independent, comparably defined reference agreed before scoring. Ask before downloading daily data.
- **7 · One correction is a ceiling.** A missed mark goes to the owner first under the phase gate. If approved, register one focused correction against the same sites and marks. Keep both results. Stop on another miss. No tuning round in 2D.
- **8 · Build the same strip in layers.** Show only available signals at each handoff. Invented rain in 2A or placeholder clouds in 2B would conceal whether later stages derive them correctly.

#### Shared inputs, clock and evidence

- Work under `tools/atmosphere/` and `docs/atmosphere/2<letter>-*.md`, with generated files under ignored `.local/atmosphere/2<letter>/`. Keep 1.1, C#, saves, game UI, runtime readers and storm tracks untouched. No standalone reader, stripped-field experiment or live Earth support. Earth is an offline reference only. Follow the [world data rules](#world-data-rules).
- Before scoring, register hashes, settings, selection rules, masks, tolerances, speed conversions, cadence choice and commands. Use the full `11-dev`, `11-dev-earth30` and `11-dev-earth40` Planetsmith exports as related cases. Keep results separate. No holdout claim for `parity-beta`. Use the same frozen seasonal fields throughout. Interpolate vector components around the year before deriving bearings. Report wind **from** and motion **toward**, calm direction unknown.
- Lock nine distinct land sites before seeing weather. In each world choose a coast within 1° of ocean, an interior at least 5° inland with low relief, and a lower slope within 2° of land at least 1,000 m higher. Prefer 35–55° absolute latitude, both hemispheres across the set and a coast/interior pair along the prevailing flow. Define low relief, exclusions and deterministic tie breaks in the manifest. Save tile IDs, coordinates, biome, relief and distances. Label habitability unverified where hilliness is absent. Preselect additional tropical, desert, monsoon, island and opposite-slope controls by geography. Report missing classes before scoring.
- Use absolute game hours (24 per day, 60 days per year), local solar hour for heating, and a shared clock for arrivals. Score years 1–3 with prior births included. Publish days [15,25) of year 1 for all nine sites plus a [55,65) year-boundary check. Keep quiet windows. For missing examples show the first qualifying event in chronological order as a labelled supplement. Never replace a fixed window.
- At each transition review the previous diff and gate before edits. Rebuild selected queries cold, shuffled and after switching worlds. Require identical event IDs, phases and crossing hours, numeric agreement within declared tolerances and no discontinuity from cache or calendar boundaries. Save commands, versions, input provenance including new level 3 dependencies, raw and summarized results, timings, misses and checks omitted. Update §5, §9 and the changelog for passed implementation milestones. Commit locally and hand off in 3–5 lines. Any available harness can substitute.

<a id="atmosphere-2a"></a>
#### 2A · Antigravity · Highs, lows and moving fronts

1. Audit the [reader](tools/atmosphere/readers/planetsmith_tsv.py) and [WorldInput](tools/atmosphere/contract.py) against the site list. Identify the source for 2B rainfall early. Recheck the [850 hPa ocean shortfall](docs/atmosphere/1e-confirmation.md) (24–45% in northern middle latitudes) and the [1.36 upper speed ratio](docs/atmosphere/assumptions-review.md) on Earth with the Planetsmith latitude pattern. Show seasonal pressure gradient and wind response separately for the Arabian Sea and Bengal, including reversed flow.
2. Give each birth a stable key from seed, absolute time slot, spatial cell and system index. Reconstruct only births within the maximum lifetime, including across year end. Move finite highs and lows over the sphere, growing and fading smoothly. Attach warm and cold boundaries to lows using air contrast and rotation. Handle overlap in stable order, poles, longitude wrap and weak tropical rotation. Keep background and passing pressure and wind contributions separately inspectable.
3. Hold births fixed. Compare transport by 850 alone, 250 alone and a bounded blend. Register weights, layer scales, speed cap and conversion from relative wind to angular travel per game hour before comparison. Prefer 850 alone if it passes, otherwise the passing bounded blend. Use 250 as a diagnostic. Do not change FZ or select typhoon weights here.
4. Return system and front IDs, track, signed distance, approach/crossing/clearing hours, pressure tendency, lift, air contrast and three wind vectors. Derive the crossing from the moving boundary once for all consumers. Show an hourly pressure and wind strip plus a paired-site track with expected order from geometry.

**Exit.** Count distinct crossings per site-year on a fixed equal-area sample. In each world require the median passage duration and interval at 35–60° to meet the chosen bands and the rate inside 15° to be at most one quarter of the middle-latitude rate. Include zero-count sites in rates. Require a shared crossing at two separated sites in each world, with correct order and arrival within one sample hour of independent track interpolation. Report stalls, skipped boundaries and any site without enough events to measure spacing. Review replay and seam checks before 2B.

<a id="atmosphere-2b"></a>
#### 2B · Codex · Moisture, rain timing and temperature

**Input prerequisite.** The [12-column exports](docs/atmosphere/1a-planetsmith-baseline.md) contain an aridity moisture index. They omit annual rainfall, hilliness, explicit monsoon strength and coastal anomaly. Obtain actual annual mm through the neutral input, checking existing exports and upstream source first. Join by world configuration and tile ID, verify coordinates and land mask, document units, coverage and missing values. Never invert `moist` or infer the budget from biome. If runtime-only, follow AGENTS.md calibration limits for a single read-only raw export, windowed, without a colony. Stop for the owner if a matching budget cannot be obtained. Keep unknown fields unavailable.

1. Sample a bounded upwind path at lower level for moisture supply, land drying and ridge loss. Compare windward lift alone with a weak directional preference from neighbouring rainfall across a ridge. Keep it only if wet arrivals align better with the wetter slope without reversing actual flow or erasing dry crossings. Log conflicts. Check winter trade peaks and suppress sensitivity to isolated sea temperature noise. Use the four saved sea states for seasonal diagnosis and a declared provisional daily convention until 2C.
2. Combine moisture with frontal lift, monsoon surges and local daytime instability. Assign a single event ledger per tile and hour with cause, direction, moisture, lift, unscaled amount, temperature anomaly in °C, dry/possible/committed state and rain or snow phase. Preserve night cooling and afternoon heating. Derive bounded air-mass changes from the same crossing and centre anomalies by season. Use one temperature decision for snow and rain.
3. Allocate each tile-year's supplied total over eligible hours in liquid-equivalent mm, counting overlapping causes once. Publish raw weights, scale factors, peak hourly amounts and residuals. Keep dry hours dry and zero budgets zero. Flag positive budgets with no eligible hours or implausible concentration as failures. Never dump a residual at year end. Keep any simulated veto separate from the atmospheric budget.
4. Trace lower flow and moisture from the equatorial Indian Ocean across the Arabian Sea and Bengal into India. Compare pressure, response, onset, retreat, inland reach and rain-belt migration with Australian summer and generated analogues. Include island convection, dry heat and paired rain shadows. Distinguish wind errors from moisture errors. A rainfall map used to infer exposure cannot independently validate it.

**Exit.** Require each known site-year within 1% of its budget, zero exact. Independently require the preselected strong monsoon controls in both hemispheres to put over half their raw and final precipitation in the local warm half, with the wet half reversed on the common calendar. Report wet hours, dry spells, onset and retreat before and after scaling. Require fewer wet hours at hot desert controls than paired moist controls and seasonal mean temperature drift within 0.1 °C at each site. Show a wet and a dry crossing with the same fields, including cooling and phase. Pass hourly records and the budget audit to 2C.

<a id="atmosphere-2c"></a>
#### 2C · Claude Code · Clouds, sky signs and ten-day sequences

1. First interpolate sea temperature cyclically between days 5, 20, 35 and 50, including 50 to next year's 5. Preserve all four values and check continuity at year end. Compare equatorial west–east contrast on Earth and analogous oceans, including the missing warm pool and noisy warm patches. Feed this series through the affected 2B calculations and verify the amount, timing and temperature marks again before drawing clouds. Report changes against the provisional series.
2. Derive cloud cover, opacity, height, growth and clearing from moisture, stability, heating and lift. Advect each layer with its own vector. Never roll cloud independently. Use broad geographic and flow criteria to withhold unreliable high-cloud clues near the equator and in tropical NW Pacific analogues. Retain lower clues and show where suppression applied.
3. Pair hourly diagnostic strips (pressure, three winds, boundary, cloud, temperature, precipitation and cause) with a player view showing only observable sky, sunlight and surface wind. Sketch a compact HUD and hover explanation of what to watch and what could still change. Keep it readable with shadows off. Reserve instruments, exact times and hidden tracks. Show similar signs followed by different outcomes.
4. Include sustained fair weather, a dry wind shift, a wet front reaching two sites, clearing and a scripted storyteller interruption. Show planned and blocked outcomes side by side with the veto reason. The mock interruption exercises the explanation only. Runtime authority belongs to 4C.

**Exit.** Deliver all nine aligned strips and mockups, with zero independent sky draws, no mismatched event IDs, precipitation phases or crossing times, and no unsupported upper clues in the masked cases. Every committed passage must appear on schedule or carry an explicit veto. Supply the player views separately for review.

<a id="atmosphere-2d"></a>
#### 2D · Antigravity · Independent review and Gate B

Read the shadows-off views before opening the diagnostic strips. Record what appears to be approaching, what remains uncertain and what a colonist might do at each change. Then compare with the hourly record. For every coast, interior and mountain edge report whether timing, wind shifts, cooling, cloud and wet or dry outcomes make sense. Cite site, hour and event ID for contradictions. Compare paired arrivals and explain any veto.

Compare ten-day impressions with three-year seasonal averages and the [regional review](#circulation-reviews). Separate persistent errors from a quiet sample, noisy input or a misleading cue. Include the worst sequence and all missed marks. Wind scores support the diagnosis. They cannot outweigh a misleading player view.

**Gate B.** Recommend proceeding only if 2A–2C marks pass or have explicit owner exceptions, all three site types offer a useful observable clue with shadows off, uncertainty is visible, and no unexplained contradiction remains. Present the nine strips, paired timeline, seasonal summary, limitations and a proposed single T1/T2 colony. Ask the owner to accept, revise or defer. Stop before planning or building the game trial. T1 retains the seasonal-curve source check and Planetsmith-only runtime reader.

<a id="atmosphere-phase-3"></a>
### Phase 3 · Tropical systems from formation through rainfall

**Revised 27 December 2026 · Claude Code, after owner direction. Codex begins 3A-1 when the owner starts that session.** All numerical limits below are proposed trial criteria. See [3A-1 results](docs/atmosphere/3a-steering.md#decision--27-december-2026).

**Owner direction · 27 December 2026.** Storms choose their own tracks. In 1.1 players can plainly see that every typhoon follows the same path. The bend must come from the storm drifting poleward out of the trade winds (blowing from the east) and into the midlatitude westerlies (blowing from the west). Test different steering weights, especially for mature storms, and look for other factors that may correct the regional steering errors. This replaces the earlier approval of a 1.1 curve bent by a limited amount.

**Why 1.1 looks the same every time.** [TyphoonTrack](src/Climate/TyphoonSchedule.cs) sends every storm through the same fixed points. All of them reach their westernmost point at 29° in belt coordinates. Mainly the distance west, 2–20°, varies.

**The question for [Gate C](#gate-c).** Do storms now look like individuals, move believably and stay affordable?

#### Entry check · clear through `ce27ddc`

Reviewed Git history, the T3 changes since `b9530a7` including the final handoff diff, implementation and saved evidence. The changes after `4271d7f` are plan text only. Clean local main, 132 commits ahead of origin before this revision. No open GitHub PRs, issues or listed Actions runs. Local work has no remote CI result.

| Earlier work | Evidence and disposition |
|---|---|
| Releases through 1.1.0 | [Release entry audit](#atmosphere-phase-1) stands. The track and flood calculations still match tag `v1.1.0`. |
| Phase 1 | [Freeze](#freeze-1t6d) and [1U-2 decision](docs/atmosphere/1u2-steering.md) stand. [2A](tools/atmosphere/systems_2a.py) applies FZ to the frozen fields. |
| Phase 2 and Gate B | [Owner accepted fronts_v2](docs/atmosphere/front-variety-proposal.md). Saved ledgers cover 27 sites and 81 site-years. The replay selector correction landed in `e76ff46`. |
| Trial and Gate T | T1 `pickle-god_skgn`, T2 `pickle-04rdnt7l` and T3 `pickle-crjvt1g5` each passed 1/1 without skips or flakes. [T3](docs/atmosphere/t3-readability.md) now brackets shot 16, counts the complete 5,060 perceived ticks and cleans up after the scenario. [Gate T remains passed](#gate-t-passed). |

**Status only.** Windows and suppressed forecasts remain owner-deferred, two-colony coverage accepted, ForestRainCounts skipped as unrelated. Phase 1 regional, ice and confirmation misses stand. Keep the accepted Gate B pacing, rainfall variation and day/night decisions. Drag, hover and extended human play remain manual. T3 did not inject a failure. The [Phase 4–5 assignments](#gate-t-passed) stand, including weather fades, snow phase, timing, shadows, HUD and caching. Policy skips remain closed.

#### Order of work

| Stage | Turn | Output |
|---|---|---|
| [3A-1](#atmosphere-3a) | Codex | 1.1 reference, steering weights scored on winds alone. Stop for the owner |
| [3A-2](#atmosphere-3a-2) | Codex | Storms that move by themselves, corrections tested one at a time, ocean effects. Stop for the owner to look at the tracks |
| [3B](#atmosphere-3b) | Antigravity | Separate size and intensity |
| [3C](#atmosphere-3c) | Codex | Initial comparison complete, neither variant qualified |
| [3C-1](#atmosphere-3c-1) | Antigravity | Review 3C, then dynamic birthplaces and frequency |
| [3C-2](#atmosphere-3c-2) | Codex (run by Claude Code) | Scored, two marks missed. Continues as [3E](docs/atmosphere/3e-earth.md) |
| [3C-3](#atmosphere-3c-3) | Claude Code | Closed, fixed in [3E](docs/atmosphere/3e-earth.md) |
| [3C-4](#atmosphere-3c-4) | Antigravity | [32/36, followed by 3C-5 and 3C-6](docs/atmosphere/3c4-earth-check.md#results--28-december-2026), Codex substituted |
| [3C-5](docs/atmosphere/3c5-trial.md) | Codex | Exploratory comparison, superseded by 3C-6 |
| [3C-6](#atmosphere-3c-6) | Codex | Frozen by owner, 39/41 with two accepted misses |
| [3D-1](#atmosphere-3d) | Antigravity | **Accepted, 28 December 2026** · `extrapolate_systems` frozen ([evidence](docs/atmosphere/3d1-forecasts.md#results--28-december-2026)) |
| [3D-2](#atmosphere-3d-2) | Claude Code, for Codex | **All three parts scored, 28 December 2026.** [Passage and cost](docs/atmosphere/3d2-impacts.md#results), [rain and floods](docs/atmosphere/3d2-impacts.md#results-2). One miss without storms (Yakutsk), skipped by the owner. [Gate C](docs/atmosphere/gate-c.md) accepted with conditions |
| C1 | Claude Code | [Storm rain from pressure, size and luck](docs/atmosphere/c1-storm-rain.md). **Scored 28 December 2026, all marks passed.** Rescored after C2, replaced by the C3 split |
| C2a | Claude Code | [Storm width and rain benchmarks](docs/atmosphere/c2-storm-width.md). **Scored 28 December 2026.** Widths, sizes and pressure match records. Two marks missed, accepted by the owner |
| C2b | Claude Code | [Different starting strengths](docs/atmosphere/c2b-starting-strength.md). **Scored 28 December 2026, registered marks passed.** Taiwan's rain share fell just under its C1 floor |
| C3 | Claude Code | [Ordinary rain makes room for typhoons](docs/atmosphere/c3-rain-split.md). **Scored 28 December 2026, all marks passed.** |
| C4 | Postponed by the owner, 28 December 2026 | Cold cyclones. Return after the rest of the mod is finished, together with storm birthplaces and the weak autumn |

<a id="best-track-decision"></a>
**Observed storm tracks · approved and downloaded 27 December 2026.** NOAA [IBTrACS v04r01, since 1980](https://www.ncei.noaa.gov/data/international-best-track-archive-for-climate-stewardship-ibtracs/v04r01/access/csv/ibtracs.since1980.list.v04r01.csv), stored in ignored `.local/atmosphere/reference/ibtracs/` with its response headers. 145,502,300 bytes, 5,024 storms, 312,677 rows, no malformed rows. SHA-256 `35be10a79ac3dc83f54c2e7679c10b2dd71079d505b806be381e14576a245ea4`. Offline reference only, never shipped. Use 1990–2019 to match the saved ERA5 averages, main tracks only, and register the wind-speed conventions.

<a id="mid-level-decision"></a>
**Observed 400, 500 and 600 hPa wind · approved and downloaded 27 December 2026.** Files `u` and `v`, chunk `0.0.2.0.0` of the [same ERA5 dataset](docs/atmosphere/1c-earth-comparison.md#credits), stored in ignored `.local/atmosphere/reference/era5-midlevel/`, apart from the hashed 1C inputs. 241.6 MB, published MD5 sums matched, all values finite. SHA-256 `2839f18facc2d64aec6315ec7d087610796bf04bdbe8829c3ca63511084490d6` (u) and `28bca0ee76882840a4473d39195644aedc4f56e6f9c656d05c00cabbc43a1ba2` (v). A reference for diagnosis, not a target.

#### Shared experiment and handoff rules

- Offline only. Work under `tools/atmosphere/` with an isolated .NET 10 harness for the 1.1 reference. Keep runtime, saves, API, art and frozen models unchanged. Use [WorldInput](tools/atmosphere/contract.py). Record all source-specific fields, especially belt latitude, seasonal extremes and inland fraction. Unknown ocean or incomplete neighbours cannot supply heat or create a coastline.
- Use the three Phase 2 development worlds (`11-dev`, `11-dev-earth30`, `11-dev-earth40`) and the Earth comparison grid. Use years 0–2 for development, then the same first 20 complete years for all 3C comparisons. Report years 3–19 separately. Include prior births and following tails at boundaries. Count births by formation year and impacts by occurrence. These worlds share a seed and are not independent holdouts.
- Use absolute ticks, 2,500 per hour and 60 days per year. Derive everything from world, seed, storm ID and time. Verify cold rebuild, reverse query order, year wrap and longitude seam. Move storms on the globe using physical latitude. Convert to the bent belt only where 1.1 rules need it, through the [1.1 map convention](src/Game/TileTyphoons.cs), and flag inversions outside one source-grid cell.
- **Earth limits.** The Earth grid has no west Pacific warm pool and no bent belt. Never judge where storms form on it. Start Earth storms from observed formation points.
- **No regional patches.** Every correction must work from wind, temperature, land, rotation and storm state on any planet. No basin names, Earth coordinates or per-basin constants.
- Before scoring each stage, record input hashes, seeds, masks, formulas, tolerances, controls, run command and output schema in `docs/atmosphere/3<letter>-*.md`. Save raw rows, maps, timings and manifest under `.local/atmosphere/3<letter>/`. Keep misses visible. Stop on a required miss for a scoped decision before retuning. No automatic new rounds or wind refits.
- At each transition check earlier phases and review the preceding diff against its registered plan. Use fresh sessions and the default turns, substituting on quota limits. Record checks and omissions in a 3–5 line §9 handoff, update this plan and changelog and commit locally. Run only directly affected offline checks.

<a id="atmosphere-3a"></a>
#### 3A-1 · Codex · What should steer a storm?

**Scored and accepted by the owner · 27 December 2026.** [Registration, scorecards and maps](docs/atmosphere/3a-steering.md). Recommend fixed 3/8, 1/4 and 5/12. Regional misses remain.

**Reviewed · 27 December 2026 · Claude Code.** [Agree with conditions](docs/atmosphere/3a-steering.md#claude-review). Scores reproduced. 1/4 and 3/8 tie overall but win in different basins. The owner accepted all three [conditions for 3A-2](#atmosphere-3a-2-conditions).

**1.1 reference.** Port the spacing, meeting, depth, open-sea and formation-rate rules from the private calendar in [TileTyphoons](src/Game/TileTyphoons.cs) into the offline harness, calling the unchanged [TyphoonSchedule](src/Climate/TyphoonSchedule.cs). The old `.local/11g-typhoon/replay` is a starting point and lacks those rules. Check any Python copy against the C# harness on the same inputs with exact IDs, stages and ticks and continuous values within 1e-6. The saved exports are rounded, so do not claim parity with a live game. Record 1.1 travel speeds by latitude and the spread of its tracks.

<a id="typhoon-band"></a>
**The typhoon band · owner direction, 27 December 2026.** Add one special band near 600 hPa whose only job is to drive typhoons realistically. **It does not need to resemble real 600 hPa wind.** Judge it by how storms move: their direction, speed, turns and variety. Fronts, clouds, rain and local wind never read it, so it can change without touching the frozen winds or anything passed at Gate B. Never show it to players as a measured wind.

**Owner clarification · 27 December 2026.** Every typhoon uses this one shared, independently tunable band at formation and throughout its calculated path. Initialize it from our two wind levels. Tune only the typhoon band. Direct ERA5 600 hPa remains a comparison.

What it must still obey:

- One smooth wind field shared by every storm, set by world, place and date. Never a path for a single storm.
- Built from the world's own wind belts, land, sea and season. The same rules on every planet, with no Earth regions.
- Tuned against part of the observed storm record and checked on the rest.

How it is tested:

- **Starting value.** `(1 − w) × 850 hPa + w × 250 hPa`, component by component. A 600 hPa band is `w` = 5/12, about 42% upper wind. This is only where the band begins. The typhoon-only corrections in [3A-2](#atmosphere-3a-2) then shape it.
- **Fixed height.** The same band for every storm, at `w` = 0, 1/8, 1/4, 3/8, 5/12 and 1/2.
- **Height that rises with strength.** `w` = 1/8 at strength 0.18, reaching each higher value above at 0.55.
- Prefer the fixed band unless the rising one is clearly better, because it is simpler and cheaper. The earlier separate 700/500 hPa experiment is dropped.

**Already seen, not registered evidence.** On 27 December Claude Code scored the frozen wind against ERA5 at the old proposal's weights. Each pair is the percentage of sea area within 45° / over 90° wrong. The 1/2 result reproduces [1U-2](docs/atmosphere/1u2-steering.md).

| Basin and season | `w` = 1/8 | `w` = 11/24 |
|---|---:|---:|
| NW Pacific, summer | 80 / 8 | 61 / 34 |
| NW Pacific, autumn | 84 / 4 | 64 / 26 |
| N Atlantic, summer | 99 / 0 | 77 / 15 |
| NE Pacific, summer | 47 / 23 | 88 / 6 |
| N Indian, spring | 51 / 19 | 72 / 5 |
| Australia / SW Pacific, southern summer | 40 / 33 | 15 / 69 |

More upper wind hurts some basins and helps others, so no single weight is likely to fix them all.

A second look compared three estimates with observed 700 hPa wind, averaged over the 12 basin-seasons:

| Estimate of 700 hPa wind | Within 45° / over 90° wrong | Vector error, m/s |
|---|---:|---:|
| Observed 850 and 250 hPa, blended | 78 / 12 | 1.7 |
| Our 850 and 250 hPa, blended | 61 / 23 | 2.7 |
| Our 850 hPa pattern on blended latitude averages | 57 / 25 | 3.3 |

Blending two levels works fairly well when the winds are right, except over the N Indian Ocean. Most of the remaining error comes from our winds, not from the missing middle layer. Simply carrying the full 850 hPa pattern upward was worse than the plain blend, so do not repeat it. The band needs its own corrections.

**Separate scores.** Never merge them.

1. **Our wind error.** Model against ERA5 at each `w`, for every [storm basin](tools/atmosphere/diagnose_1e.py) and season: direction, speed and the share under 1 m/s. The target changes with `w`, so this shows how far each mix can be trusted, not which is right.
2. **Does the band move storms like real ones? This score decides.** Compare the model band plus one common drift with average IBTrACS storm motion by basin, season, latitude and intensity. Choose settings on alternate years and check them on the others. Seasonal mean winds cannot reproduce single storms, so score averages only.
3. **Why it misses.** Repeat score 2 with ERA5 winds in place of ours, including observed 600 hPa. If ERA5 also misses, the simple steering rule is at fault. If only ours misses, our wind is. Differences between the band and ERA5 600 hPa are reported and never count as a failure.

**Exit.** Commit the scorecards with maps. Recommend a fixed or rising band and two or three weights to carry forward, and name the basins and seasons where storm motion is still wrong, for the 3A-2 corrections to address. Stop for the owner before track code.

<a id="atmosphere-3a-2"></a>
#### 3A-2 · Codex · Storms that move by themselves

**Offline checks passed · 28 December 2026.** [Calendar, ocean, movement and maps](docs/atmosphere/3a-calendar.md#results--28-december-2026). UV + 2C kept 378 births and ended 22 in meetings. All three worlds passed pooled turns. **The owner accepted the three map pages on 28 December 2026, including the eastward storms, and opened 3B.** [Claude review](docs/atmosphere/3a-calendar.md#claude-review): no code defect, but 133 of 281 five-day storms move east from birth and never west. The [wind check](docs/atmosphere/3a-tropics.md) traces it to Planetsmith's steeper tropical temperature. The owner approved [one trial](#atmosphere-3a-2-tropics) before 3B.

**Owner retained the band · 27 December 2026.** [Claude review](docs/atmosphere/3a-pacific-review.md#claude-review) agrees and finds that storms from one birthplace on similar dates nearly repeat their tracks. [Variety trial run once](#atmosphere-3a-2-variety). [Independent component band, charts and southwest Pacific diagnosis](docs/atmosphere/3a-band.md). No crossings, pooled variety passed at both speeds. Only 4–6 births were available then. The [calendar comparison](docs/atmosphere/3a-calendar.md) now supplies 20 per world. [Latitude control](docs/atmosphere/3a-latitude.md) and [earlier revision](docs/atmosphere/3a-steering-revision.md). Intensity coupling stays in 3B, including the rising-weight replay in the ocean paragraph below.

<a id="atmosphere-3a-2-variety"></a>
**Variety trial · [fixed-date requirement missed](docs/atmosphere/3a-variety.md), 27 December 2026 · [stronger wobble target met](docs/atmosphere/3a-wobble.md), [reviewed](docs/atmosphere/3a-wobble.md#claude-review) · [next round approved](#atmosphere-3a-2-limited).** One round on the retained band. Commit the registration before scoring.

- Compare the band alone, with 2A moving systems, with the slow wobble, and with both. Same 425 births and 16 prior tails, physical speed, unchanged band weights, drift and inertia. Everything stays inside the shared band.
- **Wobble alone.** The earlier `wobble` arm in [forcing_3a2.py](tools/atmosphere/forcing_3a2.py) also carried the static subtropical highs, which raised Earth error. Use only its changing part, with a long-term mean of zero. Its fixed 11-day cycle returns to the same phase every 11 game years, so report that repeat or register a longer one.
- **Main measure.** Median separation five days after birth for storms from one source on similar dates, as in the [review](docs/atmosphere/3a-pacific-review.md#claude-review). The band gives 0.10° for gaps of 0–2 days and 1.05° for 2–5 days, against 4.22° and 4.11° in 1.1. Register the required separation before scoring. Report pair counts, since only 11 and 14 qualify, and a larger set of repeated births at fixed places and dates across years 0–2.
- Repeat unrestricted crossings, pooled variety, stalls, fast tracks and basin scores, including NW Pacific typhoons. Synthetic weather dates on Earth test sensitivity only.
- Stop for the owner with paired charts. No second round, wind refit, ocean, meetings or 3B work.

<a id="atmosphere-3a-2-limited"></a>
**Owner decision · 28 December 2026.** Retain the [1× regional wobble](docs/atmosphere/3a-limited.md) with the [UV trade correction](#atmosphere-3a-2-trades) for offline steering. Leave moving systems out of typhoon steering. [Review](docs/atmosphere/3a-limited.md#claude-review): W1 crosses the equator on some other seeds, because our lower wind near the equator is too strong. W1 remains the comparison control.

**Limited moving systems · owner approved one round, 27 December 2026.** Follows the [wobble review](docs/atmosphere/3a-wobble.md#claude-review). Commit the registration before scoring.

- Compare the band, the regional wobble alone, and the regional wobble with limited moving systems. Keep the unlimited pair at current strength as a control. Same births, prior tails, physical speed, band weights, drift and inertia.
- **Wobble strength · owner added, 27 December 2026.** Try 1, 1.5 and 2 times the current 1.15 m/s east and 0.80 m/s north, alone and with the limited systems. The owner wants more variation. Run all three in the same round, with no values added after seeing results.
- **Wobble seed.** Keep it drawn from world seed and date, so it changes over time and storms nearby on the same dates share it. No seed per storm.
- **The limit.** Register one rule and its value before running. It must hold down the added wind both near the equator and inside a deep low's strong ring, 0.2–0.5 of the way out, without a hard jump. Take the value from the band's own speeds or published storm motion, not from the results. Report added wind and storm speed by variant, including the largest cases, and check the [storms that ran away](docs/atmosphere/3a-wobble.md#claude-review) by ID.
- **Measures.** Median separation of at least 4° after five days for identical dates. The earlier 6° ceiling no longer rejects a strength, but report it, with quartiles and all natural date groups beside 1.1. Repeat crossings, pooled variety, stalls and fast tracks. No storm may reach the 30 m/s cap.
- **Earth scores.** Give the wobble a separate year for each of the 30 real years and report the mean and range over at least 20 seeds, beside the band. Label the moving systems' three synthetic years as a remaining limit.
- **Seed check.** The three worlds share a seed. Repeat the identical-date separation for the wobble alone, at every strength, with at least five other registered wobble seeds.
- Recommend the strongest wobble that passes every movement safeguard, keeps the band's fastest storms believable and does not clearly raise the mean Earth error. Prefer it alone if the limited systems add little. Stop for the owner with maps of all three strengths side by side, including the year of any flagged storm. No refit, second attempt, ocean, meetings or 3B work.

<a id="atmosphere-3a-2-trades"></a>
**Trade wind correction · [UV retained](docs/atmosphere/3a-trades.md#path-a-result--28-december-2026), [reviewed](docs/atmosphere/3a-trades.md#claude-review) · 28 December 2026.** Our 850 hPa trades are too strong near the equator, which leaves some storms free to [cross it](docs/atmosphere/3a-limited.md#claude-review).

1. **Antigravity, read-only.** [Review complete, 28 December 2026](docs/atmosphere/3a-trades.md#antigravity-review): answers the [brief](docs/atmosphere/3a-trades.md) and evaluates the three exometeorology mechanisms. **Owner selected Path A, 28 December 2026.**
2. **Codex, [Path A registered](docs/atmosphere/3a-trades.md#path-a-registration--28-december-2026), run once 28 December 2026.** Both corrections eliminated crossings. All versions missed pooled turn spread on seed 17 in 11-dev. The owner retained UV and accepted its 5.946° spread only for that case. The 6° rule stands elsewhere. Scope this round to trades_3a2.py, offline evidence, plan and changelog. Commit the registration before scoring. Inside the typhoon band only, compare `W1` as it is, **`V_ek_rf=0.025`** (N–S only), and **`V_ek025+latU(0.35,16)`** (both parts). Size on even years, check on odd. Use only quantities every generated world has, with no longitude boxes.
   - Report every basin, with the SW Pacific split at 155°E. Reject a version that rises `>+0.10 m/s` on either parity split in Australia `110–<155°E`, the SW Indian Ocean, or NW Pacific typhoons `≥64 kt`.
   - Require zero crossings through hour 336 on the worlds' own wobble seed and at least 20 others, at least 4° separation, pooled turn variety and no storm at the 30 m/s cap.
   - Keep the 1× wobble, drift, inertia, upper-wind weights and frozen winds. Stop for the owner with paired maps. No refit, second attempt, ocean, meetings or 3B work.
   - **Deferred for a later revisit (owner decision, 28 December 2026):** wide-ocean trade winds (including basin fetch `d_east`) and the remaining `SW Pacific 155–180°E` `12–22°S` miss, to be revisited alongside frozen `850 + 250 hPa` winds.

3. **Claude Code.** [Review complete, 28 December 2026](docs/atmosphere/3a-trades.md#claude-review). Results reproduced, no code defect. UV raises winter NW Pacific typhoon error by about 0.5 m/s, which the full-year gate hides. Smooth its jump at the equator before any game use.

<a id="atmosphere-3a-2-tropics"></a>
**Tropical temperature trial · owner approved one round for Codex, 28 December 2026 · [run once, no version passed](docs/atmosphere/3a-tropics-trial.md#result--28-december-2026), by Claude Code at the owner's request.** T1 sends too few storms west. T2 brings back crossings and fails on Earth. **Owner decision, 28 December 2026:** stop tuning paths toward Earth and build a [world value checker](#world-value-checker) with player settings instead. The current band stays. Its eastward storms are a known limit for the checker to address. Runs before 3B. On generated worlds 133 of 281 five-day storms never move west. The [wind check](docs/atmosphere/3a-tropics.md) traces this to Planetsmith's tropics, which cool 6°C from the equator to 15–20° where Earth's cool about 1°C. Air above the real tropics stays nearly even in temperature. Our model lets it copy too much of the surface slope. Commit the registration before scoring.

**The change.** Inside the typhoon band only, reduce the wind that comes from the average temperature slope between latitudes. Keep east–west temperature contrasts, so coasts and monsoons still steer storms. Planet temperatures, everyday weather and the frozen winds stay unchanged.

- Let `s = min(1, |sin latitude| / sin 30°)`, the share the upper wind's `FZ` step in [upper_1u.py](tools/atmosphere/upper_1u.py) already keeps. It is zero at the equator and one from 30° to the poles.

| Version | Share kept, lower wind | Share kept, upper wind | Reason |
|---|---|---|---|
| **Current** | all | `s` | Control, as retained |
| **T1** | `s` | `s` | Gives the lower wind the rule the upper wind already has |
| **T2** | `s²` | `s²` | Stronger, because the upper wind is still too strong with `s` |

- Run each with and without the UV trade correction, six versions in all. UV weakens trades that are already weak on these worlds, so it may no longer be needed. Apply UV after the temperature step. No other strengths or shapes, and none added after seeing results.
- These shares are modelling choices, not fits. No upper-air temperature is saved locally and none is needed. Do not download any without asking the owner.
- First show that keeping the full share reproduces the saved lower and upper winds exactly, and that the change is zero from 30° poleward. If the average slope cannot be separated cleanly from the later steps of the frozen model, stop and report.

**Hold fixed.** The same 425 births and 16 prior tails, physical speed, 1× wobble, drift, inertia and band weights. Use the worlds' own wobble seed and seeds 1–20.

**Required of any version recommended.**

1. **Direction, new.** In every world, on its own wobble seed, at least half the storms still alive at 48 hours are west of their birthplace. The current version gives 32–47% on the settled births. Real basins run from 46% to 96%, and 81% together. Recompute the current version on the fixed births for the comparison.
2. **Earth.** No rise above +0.10 m/s over the current version, in even or odd years, for Australia `110–<155°E`, the SW Indian Ocean or NW Pacific typhoons `≥64 kt`. Report every basin and season, naming NW Pacific December–February and SW Indian September–November. For versions without UV, show the SW Pacific `155–180°E` cost plainly.
3. **Movement.** Zero equator crossings through hour 336 on all 21 seeds, at least 4° separation after five days, pooled turns of 15–85% with at least 6° spread, and no storm at the 30 m/s cap. The seed 17 exception covers the current version only.

**Report as well.** Five-day storms by world as west then east, always east, always west, or east then west. A storm that is always east no longer passes unnoticed as "never turns". Add net movement at 48 and 120 hours beside 1.1 and [real storms](docs/atmosphere/3a-calendar.md#claude-review), average lower and upper wind over ocean at 5–20°, and stalls and fast storms.

**Choosing.** Recommend the mildest version that meets all three requirements, T1 before T2. Between equals, prefer the one without UV. If none passes, report the misses and stop.

**Maps.** One page per world comparing 1.1, the current version and the recommended one. Show year 0 and the same 20 births from one birthplace. Register a rule that picks a birthplace in open water, using 1.1 storms only, because the last pages used coastal ones where storms died early.

Scope is one new offline runner, evidence, this plan and the changelog. Stop for the owner. No second round, wind refit, size, intensity or 3B work. If the owner retains a version, replay the [calendar](docs/atmosphere/3a-calendar.md) with it once, since spacing, meetings and water exposure all depend on the paths. Claude Code then reviews both before 3B.

<a id="atmosphere-3a-2-conditions"></a>
**Conditions from the [3A-1 review](docs/atmosphere/3a-steering.md#claude-review) · owner accepted, 27 December 2026.** Carry fixed `w` = 1/4, 3/8 and 5/12, with no leader yet.

1. **Judge by basin.** List the misses for each carried weight. Report every correction by basin and season at both 1/4 and 3/8, never by the overall average alone.
2. **Weight and drift together, first.** Score the three weights with drifts of 0, 1 and 2 m/s on average storm motion before adding any other correction. The review's drift results were seen in advance, so say so in the registration.
3. **Score the bend.** Compare the band with average IBTrACS motion at 20–35° latitude before relying on any weight there. Use the saved data.

Commit the registration on its own before scoring. Map the carried weights on the generated worlds.

**Movement.** At birth and every six hours, sample the steering band around the centre and add the drift. Relax the previous velocity toward the result, then move on the globe. No route points, turning latitude, target or pull toward the 1.1 curve. 1.1 stays as a benchmark only. Register the sampling neighbourhood, relaxation time and bounds. Exclude the storm's own circulation, terrain breezes and gusts. Interpolate continuously between steps, and compare six-hour with twelve-hour steps on the same turning, stalling and coastal cases.

**Speed scale.** Physical speed is 0.0324° per hour for each m/s. [2A](tools/atmosphere/systems_2a.py) uses 0.11 with separate height scales, chosen for the pace of fronts. Neither may be adopted silently. Compare physical speed with one common multiplier that matches the median 1.1 travel speed between 10° and 25°, chosen before looking at landfalls. Apply it to steering and drift together. On the generated worlds the estimated steering at 20–30° jumps from about 1–2 m/s at `w` = 1/8 to 6–11 m/s at 11/24, so check storms racing away as carefully as stalls.

**Weakening and lifetime.** 1.1 removes strength over land and cold water by distance travelled, so a stalled storm would never weaken there. Convert both to loss per hour, matching 1.1 at its typical travel speed. Allow at most 14 days from formation as 1.1 does, with a smooth fade over the last day, and report how many storms reach the limit. This also bounds how far back a query must look.

**What makes the bend.** Show each on simple fixtures before using real worlds:

1. In straight belts, a storm born in the trades moves west, drifts poleward, slows, crosses into the westerlies and turns east with nothing telling it where to turn.
2. Without the drift, the turn disappears or comes much later.
3. Moving the wind belts poleward moves the turn with them. Summer and autumn differ.
4. The southern hemisphere mirrors the north.

**What makes storms differ.** The seasonal wind repeats every year, and 2A systems form only about 8% as often at 15° belt latitude as at 47°. Two storms born at the same place and date in different years would otherwise follow nearly the same track. Add sources in this order and record how much variety each brings:

1. Birthplace, season and strength.
2. 2A moving highs and lows, which should matter most near the turn.
3. A slow wobble in the tropical and subtropical wind, seeded by world and date. It strengthens, weakens and shifts the subtropical highs over broad areas for several days to weeks, with a long-term mean of zero. Nearby storms on the same dates feel the same wobble. Never give a storm its own random curve.
4. Storm size, through the drift, once 3B supplies it.

**Corrections for the regional errors.** All of them act only inside the steering band or on the storm. Hold births, inputs and all other settings fixed. Settle weight and drift together first, as the [conditions](#atmosphere-3a-2-conditions) require. Then test each other factor alone against that baseline and combine only those that help.

| Factor | Trial | Why it might help |
|---|---|---|
| **Poleward and westward drift** | None, 1 and 2 m/s, mostly poleward, fading to zero at the equator | A real effect of the planet's rotation on a storm. It matters most where steering is weak |
| **Band height** | The two or three weights from 3A-1 | Less reliance on the upper wind where it is wrong |
| **Shallower steering under shear** | Lower `w` as the 850 and 250 hPa winds disagree more | Shear tilts and weakens a storm, so lower winds steer it. May help the NW Pacific, where our two levels oppose each other. Unlikely to help Australia |
| **Upper wind strength** | As frozen, and divided by the known [1.36](docs/atmosphere/assumptions-review.md) on generated worlds | Our upper wind is too strong with Planetsmith's temperature pattern |
| **Typhoon highs** | Off, and one registered strength. Broad subtropical highs inside the band, placed by the world's belts, the width of its oceans and the season | Supplies the missing east–west pattern. Storms travel west along the equatorward side, turn poleward around the western end and leave eastward. The wobble moves and weakens these same highs |
| **Moving highs and lows** | Off and on | Real storms turn through gaps between highs |

The underlying miss is the lack of east–west differences in our upper wind. The typhoon highs address it directly, inside the band only. They differ from the failed [1U-2](docs/atmosphere/1u2-steering.md) trial, which relied on warm water the Earth input lacks. Report the regional storm motion before and after each correction. If a basin still fails, report it. Do not reopen the frozen wind without a scoped proposal to the owner.

**Ocean.** On fixed paths, compare 1.1 seasonal water with [2C](tools/atmosphere/sea_2c.py) interpolation across four sea states. Apply any coastal anomaly once. Check warm pools, isolated noise, islands, land decay, re-entry and 36–44° coasts. Then let changed intensity alter the steering weight and trace the shift. First hold births fixed, then report what changes when spacing and meetings act on the new positions.

**Exit.**

- The four bend fixtures pass. Paths are finite and repeatable, with no new geographic equator crossings, seam jumps or oscillation, and no strength gain on all-land steps. A storm held still over land or cold water weakens.
- **Variety, pooled over years 0–2 in each world.** Of storms living at least five days, at least 15% turn from west to east and at least 15% never do. The turning latitude spans at least 6° between its 10th and 90th percentiles, measured in belt coordinates where 1.1 gives zero. Report hemispheres separately, and mark groups under 20 storms as too small to judge.
- **Believable motion.** Inspect every storm moving less than one grid cell in 24 hours, or ending within 10% of the distance it travelled. Keep stalls and loops that weak or opposing winds explain. List storms moving faster than the fastest 1.1 storm at the same latitude.
- **For the owner.** One page per world: 20 storms from the same birthplace beside 20 from 1.1, and one full year of tracks. Stop for the owner's look before 3B.

Hand off timestamped centre, velocity, strength, steering at both levels, drift, sea and land exposure and termination, keyed by world, variant and storm ID.

<a id="atmosphere-3b"></a>
#### 3B · Antigravity · How do size and intensity evolve separately?

**Opened by the owner, 28 December 2026.** Antigravity takes this turn. Claude Code takes 3C, so a different tool reviews the result. **3B complete & accepted (28 December 2026):** **3B-1 accepted** ([results](docs/atmosphere/3b-structure.md#results--28-december-2026)), **3B-2 (storm trail) accepted** ([results](docs/atmosphere/3b-trail.md#results--28-december-2026)). **3C was subsequently scored by Codex**, carrying `both` (24-day bounded look-back) beside `none` as control.

**Carried in from 3A-2.**

- Start from the current band with UV, 1× wobble and the [settled calendar](docs/atmosphere/3a-calendar.md). Repeat its movement marks after coupling: no crossings, separation, pooled turns and speed.
- Eastward storms are accepted until the [value checker](#world-value-checker) exists. Report the share west of birth at 48 hours. It is not a pass mark here, and do not adjust steering to improve it.
- Choose one water source for both formation and growth. 2C water is 1.7–1.9°C colder at birth than 1.1's and puts 70 of 425 births below the 26°C needed to form.
- **Owner decision · 28 December 2026:** run 3B in two sequential offline rounds so core structure is verified before adding another variable: **3B-1** (independent size, intensity, environmental ablations, consistent radial structure, pure sampler, and coupled steering replay) first, then **3B-2** (approved storm trail: none, sea only, moisture only, both) once 3B-1 passes.

**Structure.** Keep one centre and ID. Track peak wind intensity and outer circulation size as separate quantities with memory. Initialize size from disturbance extent where available, otherwise use a documented seeded spread independent of initial intensity. Update them every six hours with separate response times and bounded rates. Keep 3A-2 strength as the steering input for the first comparison. Then let intensity set the steering weight and size set the drift, replay the coupled variant from birth and repeat the 3A-2 exit marks before 3C.

- Compare intensity-only scaling with independent growth. Test sea warmth, moisture, shear and land exposure for intensity. Test surrounding low-level inflow and rotation, pressure distribution, latitude, age and frontal interaction for outer growth. Compare with each influence removed on matched paths. A single tile change cannot reset size.
- Record environmental pressure, central pressure deficit and the radial wind profile together. Derive a consistent deficit from the profile and latitude, then calculate central pressure relative to the surroundings. Compare similar deficits spread across different distances. Avoid prescribing peak wind, radius and pressure independently in ways that contradict one another.
- Return separate radii for the optional eye, maximum winds, destructive winds, outer circulation and rain bands. Derive threshold crossings from the wind profile, with no destructive zone below threshold. Rain may outlast or extend beyond circulation. Apply translation once and derive local exposure from the signed flank and distance. Carry the same ID through moist expansion, core loss and bounded decay with a dry cutoff.

**Storm trail · owner idea, 27 December 2026 · approved for 3B-2 (after 3B-1 passes), 28 December 2026.** A storm should leave cooler sea and drier air behind it, so the next one there is less likely to form or grow. 1.1 has no such effect. It only blocks births within 13.5° of a living storm.

- **Sea temperature.** Cool the water along the past track, more where the storm was strong and slow, little near a weak birth. Most real cooling comes from wind stirring up deeper water, so do not model it only as heat taken by the storm. Recover over days to weeks.
- **Moisture.** Dry the air behind the storm as a separate effect with its own, shorter recovery. Cooler water also supplies less moisture, so do not count that loss twice. No global moisture field exists yet: Planetsmith's is missing over ocean and 2B's covers single sites. Register a simple estimate from sea warmth and land first.
- **Effects.** Both lower the chance of a new storm and the growth of one crossing the trail. Neither forbids a birth, since real storms can follow each other within days.
- **Test.** Compare none, sea only, moisture only and both on the same births and paths. Register cooling, drying, width and recovery from published observations before scoring. Report births prevented, strength lost and gaps between births at one place. The shortest gap in years 0–2 is now 2.4 days.
- **Limits.** Each storm would depend on earlier ones. Fix a maximum look-back so a query never needs the whole history, include storms before the year boundary, and measure the cost. This does not replace the 3A-2 variety work, because a trail fades long before the next year.

**Exit.** Demonstrate compact and broad storms at both moderate and high intensity, including two broad storms with different pressure deficits. Plot radius, pressure, wind and rain through intensification, landfall, re-entry and post-tropical decay. Require smooth changes, a physically ordered eye and wind profile, and zero contribution beyond each field's reach. Show a weakening core with persistent broad rain and a dry case without a tail. Plot direct, opposite equal-distance flanks and distant crossings in both hemispheres. Require inward rotation counterclockwise north and clockwise south, stronger right flank north and left south in symmetric moving cases, no translation bias at rest and no false eye on weak or grazing passes. Hand off the pure time-and-position sampler and fixtures. HUD and tornado integration remain later work.

<a id="atmosphere-3c"></a>
#### 3C · Codex · Which tracks survive a twenty-year comparison?

**Scored · 28 December 2026 · [four correction rounds approved](#atmosphere-3c-1).** Codex completed the [registered comparison](docs/atmosphere/3c-comparison.md) and [blind review](docs/atmosphere/3c/blind.md). [Neither variant qualifies](docs/atmosphere/3c-results.md). Both passed pooled checks on three generated worlds, but crossed the equator on eight active Earth tracks each. No variant frozen. **3D remains blocked.**

Freeze variants before opening the long comparison. Plot 1.1 and each candidate on common scales. Cover every [steering basin](tools/atmosphere/diagnose_1e.py), including Australia in DJF, equatorial controls and analogous generated coasts. Show births, tracks, turns around highs, repeated loops, speed, lifetime, peak strength, first and repeat landfalls, latitude at decay and the fraction reaching temperate coasts. Separate ocean and steering effects. Show zero-count regions and year-to-year spread.

**First question: do they look like individuals?** Before reading the diagnostics, view unlabelled 1.1 and candidate maps and say whether a player would call the storms repetitive. Then repeat the 3A-2 variety marks over 20 years, overall and for each busy birthplace. Report how often consecutive storms reaching the same coast arrive from nearly the same direction.

Compare stall frequency and duration, recurvature, speed changes, peak wind, pressure deficit, wind radii and their evolution at matched life stages. Plot size against intensity by basin, with compact and broad cases at comparable peak wind. Check for broadening during weakening.

**Choosing a variant.** Drop any that fails a 3A-2 safeguard or variety mark. Start Earth storms from the same [observed formation points](#best-track-decision) and dates in every variant. Rank by equal-basin mean absolute error in landfall share, then median heading error by latitude band on six-hour samples. Landfall share is the fraction of storms born in a basin that reach land at least once. Record coverage, intensity conventions, averaging periods and missing radii. Report sample sizes and paired year uncertainty, and separate the years 3A-1 used for choosing weights. Keep game-year counts apart from real-year counts. The Earth grid's missing warm pool can still weaken storms too early, so report landfall errors caused by early death separately from steering errors.

**Exit.** Independently inspect the worst tracks and both hemispheres. Require all 3A-2 safeguards across the full window, and credible structure as well as tracks. Flag any basin whose absolute landfall-share error is more than five percentage points worse than 1.1. If no variant qualifies, bring the trade-offs to the owner. Do not fall back to the 1.1 curve without a decision. Hand off one frozen variant, alternatives, maps and named crossing cases to 3D.

#### 3C correction rounds · owner direction, 28 December 2026

The owner approved the following sequence after [3C](docs/atmosphere/3c-results.md). Preserve the original reports and [review findings](docs/atmosphere/3c-review.md). The failed comparison is the baseline for correction. No variant has been accepted for 3D. The owner prioritizes where storms form, how many form and whether they survive. The rare Earth crossings are lower priority, with the original safeguard still in force.

Use the shared Phase 3 experiment rules. Each incoming tool checks the phase gate and reviews the previous diff before edits. Register one scoped offline comparison with controls, inputs, exact measures and pass criteria before scoring. Record misses and stop for the owner at each handoff. Use the three development worlds and years 0–2 for mechanism work. 3C-4 now covers Earth only, and generated worlds wait for 6C. No runtime, save, release, frozen wind or regional tuning changes.

<a id="atmosphere-3c-1"></a>
#### 3C-1 · Antigravity · Dynamic birthplaces and formation frequency

**Complete · 28 December 2026.** Owner accepted the [3C-1b revision](docs/atmosphere/3c1-formation.md#3c-1b-results--28-december-2026). [Claude Code review](docs/atmosphere/3c1-formation.md#claude-code-review--28-december-2026) confirmed the cohort and corrected the handoff.

**Next handoff.** Independently review `e8fd8aa..4a30cc6` and the subsequent plan and [Codex review](docs/atmosphere/3c-review.md) before implementation. Reconcile the registered rules with the calendar, saved tracks and maps. Report agreement or new findings at the gate. Start with [TileTyphoons](src/Game/TileTyphoons.cs), [the reference calendar](tools/atmosphere/reference_3a/Program.cs), [3C inputs](tools/atmosphere/inputs_3c.py) and [the trail](tools/atmosphere/trail_3b2.py). Scope new work to offline formation tooling and evidence.

- Retain multiple eligible warm, deep, open-water tiles per region. Separate the chance of a formation opportunity from the weighted choice of its location. Account for water temperature, pressure, moisture, shear, rotation or convergence, and existing cooling and drying. Avoid counting a wake twice. Do not add a blanket rejection roll or multiply regional chances by tile count.
- Draw reproducibly from world seed, absolute date, region and opportunity ID. Preserve event identity across controls even when the selected tile changes. Include eligible opportunities the old fixed tile would have rejected. Keep the original 1.1 reference intact and compare fixed versus weighted selection at matched opportunities, then quantify any separate rate change with trails off and on. Keep growth and steering fixed.
- Show full-year birth maps and repeated events in the same region. Report eligible tiles, opportunities, births before and after each filter, spacing losses, births per year, distinct coordinates, repeat share, nearest gaps and concentration by region. Count actual elapsed ticks at day five, including fractional meeting endpoints. Report sparse tiles separately and register stable regional cohorts before scoring.
- **Exit.** Demonstrate reproducible location variation where alternatives exist, quantify the rate change against 1.1 and original 3C without forcing Earth counts, and verify no invalid births or spacing violations. Deliver the candidate ledger, source maps, selected and rejected events with reasons, deterministic replay evidence and a recommendation for owner review. Hand the same birth IDs, positions and ticks to 3C-2.

<a id="atmosphere-3c-2"></a>
#### 3C-2 · Codex · Intensification, decay and recovery

**Scored · 28 December 2026 · awaiting owner decision.** Claude Code substituted for Codex. [Results](docs/atmosphere/3c2-lifecycle.md#results--28-december-2026): the new lifecycle passed safety, cutoffs and Earth, but missed the lifetime gain on two worlds and temperate landfall on all three. The owner dropped the temperate landfall mark and wants crowded births cancelled, with a higher birth rate to cover them. [Diagnosis](docs/atmosphere/3c2-lifecycle.md#owner-decisions-and-diagnosis--28-december-2026): storms get too little support from sea and shear past 20°, land stops many, and loss rates are not the main cause. The owner approved 3C-2b with a 25% alive-past-30° mark. [Sizing](docs/atmosphere/3c2-lifecycle.md#3c-2b-sizing--28-december-2026--paused-before-scoring) showed storm rules alone cannot reach it, so it is paused before scoring. The owner then chose to [calibrate on Earth first](docs/atmosphere/3e-earth.md), test a default Planetsmith world and use the value checker [once the whole model is finished](#planet-calibration-last).

**Opened · 28 December 2026.** Uses the owner-accepted **3C-1b** cohort `dynamic_rate_both` (`.local/atmosphere/3c1b/handoff_3c2.csv`, years `-1..2`, all `24,537 / 62,974 / 54,225` warm, deep, open-water tiles, softened contrast; `PLANET_TARGET_RAW = 63` held per Option 2, with the ~2× global birth-rate revisit deferred until after 3C-2 restores lifetime and temperate reach).

- Hold the accepted birth cohort and initial steering fixed. Separate storms that never strengthen from those that weaken rapidly after peak. Compare the current rules with gradual loss over cooler seas, shear and dry-air effects, land exposure, warm-water recovery after re-entry and bounded moist post-tropical decay. Retain land and dry cutoffs. Check the 10 m/s endpoint separately from the wind evolution.
- Separate the atmospheric seasonal clock from actual elapsed hours between observed Earth births and wake samples, and advance intra-storm Earth seasonal phase at the real calendar rate (`1/365.25` yr/day rather than `1/60` yr/day). Verify the 576-hour window across years. Preserve identical observed starts. Keep Earth formation counts out of calibration.
- Follow the [corrected handoff](docs/atmosphere/3c1-formation.md#claude-code-review--28-december-2026). Verify the file hash, score years 0–2 and use year `-1` births for prior wakes and survivors. Save track rows. Report births that longer lifetimes place within `13.5°` of a living storm, without dropping them.
- **Superseded for later stages, 28 December 2026.** The birth rules in [3E step 4 to 4c](docs/atmosphere/3e-earth.md#step-4c-results--28-december-2026) replace `handoff_3c2.csv` and the 63 cap as of 28 December 2026, when the owner closed Earth calibration.
- When the deferred birth-rate revisit opens, change the base rate as well as the cap. `11-dev` is already below 63, so a higher `PLANET_TARGET_RAW` alone adds nothing there.
- **Exit.** Report matched and coupled wind, pressure, radii, survival at 48/120 hours, peak and decay rates, cause of ending, re-entry, repeat landfall and temperate-coast reach. Compare with 1.1 and the original 3C, separate wake effects and flag changes to crossing severity. Hand off an owner-reviewed lifecycle and named examples.

<a id="atmosphere-3c-3"></a>
#### 3C-3 · Equator crossings after the lifetime change

**Closed by the owner, 28 December 2026.** [3E](docs/atmosphere/3e-earth.md) fixed the cause: our low-level wind blew toward the equator, and storms kept their strength there. Crossings on Earth fell from 83 to 17 in step 2 and to 0 of 2,921 in step 2b. Steps 4, 4b and 4c also had none on either calendar.

The original task was written for generated worlds, which have not been run with the 3E rules. Crossings there, including the control crossing on `11-dev-earth30`, are checked in [6C](#planet-calibration-last). 3C-4 keeps zero crossings on Earth as a required mark.

<a id="atmosphere-3c-4"></a>
#### 3C-4 · Antigravity · Final Earth check and freeze

**[Scored 32/36](docs/atmosphere/3c4-earth-check.md#results--28-december-2026), followed by 3C-5 and 3C-6.** Original scope approved 28 December 2026. This replaces the long comparison on generated worlds, which moves to [6C](#planet-calibration-last). The question: do all the typhoon rules, run together from birth to decay, hold up on Earth when another tool checks them?

**Review completed 28 December.** Both fixes were approved. The [corrected 4c results](docs/atmosphere/3e-earth.md#corrected-4c-comparison--28-december-2026) were accepted by the owner on 28 December before registration.

**Review first.** Read [3E](docs/atmosphere/3e-earth.md) and review the code and results in `10ce0aa..0790e35` against its registrations. Report the phase gate before any edits. Fix scoped bugs only. Stop if a fix would change a rule or an accepted result.

**Frozen for this stage**

| Part | Where |
|---|---|
| Strength, movement and lifetime | `calibrate_3e.edge()` |
| Typhoon-only sea and wind corrections | `climate_3e.environment("all", level=True, upper=True, low=True)` |
| Births, spacing, season and rate | `births_3e.py` at `e426f2b`, 200 tries on the game calendar and 82 on the real one |

**Do**

1. Write a new runner and a report at `docs/atmosphere/3c4-earth-check.md`, with evidence in `.local/atmosphere/3c4/`. Running `births_3e.py` directly overwrites the corrected 4c evidence.
2. Register the marks and commit before scoring. Score once on years 40–59, which no earlier step used. They are new random draws on the same Earth climate and are compared with the same 1990–2019 storms, so they test repeatability, not new observations.
3. Start from the 4c marks. Keep every limit, except the three accepted misses. For those, register limits that catch a result worse than 4c: births a game year, and northern busy months on both calendars. Add the step 2b limits for the strongest storm, storms over 80 m/s, storms past 55° and 60°, and wind near the equator. Compare with real storms born at 8–20°, because ours only start there.
4. Rebuild the climate and birth chances from an empty cache and match the saved run. The corrected cache key includes both source files. Still verify a cold rebuild.
5. Check the same year when the run starts at different years. Births depend on earlier storms, so history may leak across the start. Report how many storms change and how long a warm-up removes it. 3D and 4A need this answer for reloads.
6. Check the date line, year boundary, day-five ages, storms over cells with missing sea data, and whether a storm can meet its own trail. Test the spacing rule from finished tracks.
7. Make a blind map verdict before reading the scores: a full year of tracks and birthplaces, unlabelled, for real storms, ours on both calendars and 1.1 where it can run on Earth. Say so if it cannot.

**Known weaknesses, not blockers.** Northern peak about a month early, too many births in the N Indian Ocean, too few in the N Pacific, some in the South Atlantic, smooth tracks, peaks 10–15% weak, high landfall, and with real sea and wind data 7 points too many storms alive at five days. Report them if they get worse.

**Exit.** Maps, marks, exceptions and the restart result, with a recommendation to freeze the typhoon rules for 3D or not. No tuning, generated worlds, game launch or runtime changes. A miss or failed review stops for the owner. The freeze needs owner acceptance.

#### 3C-5 · [Wider births and storm movement](docs/atmosphere/3c5-trial.md)

Owner direction, 28 December 2026. Allow for future extratropical cyclone births starting at 25° absolute latitude. Separate new formation from an existing tropical storm changing phase. Keep its identity across that transition. The trial did not decide a new tropical cutoff. The owner subsequently adopted the 25° exclusive ceiling in 3C-6.

<a id="atmosphere-3c-6"></a>
#### 3C-6 · Typhoon model frozen by owner · 28 December 2026

Use the [frozen specification and evidence](docs/atmosphere/3c6-taper.md#owner-freeze) at `19a55cf`. The accepted arm is `taper` in [trial_3c6.py](tools/atmosphere/trial_3c6.py). Tropical births require 8° ≤ |latitude| < 25°. Existing storms may move past 25°. The added wobble fades from full at 12° to zero at 4° in both hemispheres.

**Owner-accepted exceptions, 39/41.** On the game calendar the 8–10° birth share exceeded observations by 9.73 points against 8 allowed. No game fixes inside 5° were available for the wind check. Both are closed for this freeze. Planet calibration remains deferred to 6C.

<a id="atmosphere-3d"></a>
#### 3D-1 · Antigravity · Are five-day forecasts useful?

**Accepted by the owner, 28 December 2026.** Adopted **`extrapolate_systems`** ([results](docs/atmosphere/3d1-forecasts.md#results--28-december-2026)) with `0–48 h` for strike warnings (about one in five false, nearly one in three for gales), `48–72 h` broad watch corridor, and `72–120 h` wide cone/outlook only. Reload from derived checkpoints, never `reconstruct_storm` ([review](docs/atmosphere/3d1-forecasts.md#claude-review)). Use the [frozen 3C-6 model](#atmosphere-3c-6) for actual tracks. The precomputed storm offset array includes future innovations. Issued forecasts may use only the history through the issue tick. Keep three calculations separate.

| Calculation | Inputs and horizon |
|---|---|
| Actual path | Advance in six-hour steps (15,000 ticks), reconstructing from formation or a derived checkpoint on demand. The same query must give the same answer after reload or cache eviction. |
| Issued forecast | At formation and every 12 hours thereafter, copy the current storm state and project up to 120 hours in 20 six-hour steps. Use only fields available at issue time, including the current wobble and known pressure systems. The repeating seasonal climate is known in advance. Never read later actual states, future births or future weather anomalies. |
| Landing outlook | Run the actual solver over the requested historical or synthetic years for exposure statistics. Keep its future information out of player forecasts. |

Compare constant velocity, persistence of current steering and extrapolation of currently known systems. Preserve each issue by storm ID and issue tick. A new issue can revise the same valid time. End the projected path on predicted dissipation. Estimate uncertainty by lead time from years 0–2 only, freezing the method before years 3–19. No artificial rerolls.

**Exit.** Score each issue against the simulated storm at 12, 24, 48, 72, 96 and 120 hours. Report median and p90 position errors, uncertainty coverage and width, missed and false landfalls, dissipation errors, colony hits and misses, arrival error and warning lead. Include early deaths. Compare consecutive issues for corrections, reversals and repeated alerts. Verify identical issues on replay, no change to actual motion or other colonies when forecasts are disabled, and no response to changes confined to future inputs. Recommend a method only where it beats the simple controls, and name the leads where guidance is unreliable.

<a id="atmosphere-3d-2"></a>
#### 3D-2 · Codex · Do impacts and cost hold up?

1. **Passage.** Derive entry, core, eye, rear and exit from the 3B footprint along the selected tracks. Compare with the 1.1 fixed 18-hour passage. Resolve crossings to one game tick and verify against independent sampled crossings. Check warning lead, formation, closest approach, last rain, recovery, overlaps and year wrap. No warning before formation, false eye or duplicate event. Compare compact intense hits with broad moderate storms and stalls. Report the fraction of direct hits lasting 12–28 hours and eyes long enough for a 4,000-tick sky fade. Do not stretch geometry to fit.
2. **Rain and floods.** Replay the 81 Gate B site-years with and without storms plus matched coastal, inland, river and decay cases. Allocate bands and tails inside the existing annual budget, resolving overlaps once. Keep the [seeded ±18% variation](tools/atmosphere/weather_2b.py). Require each known total within 1% of its seeded target, zero exact, and retain the Gate B monsoon, desert and concentration checks. Report maximum hourly and 24-hour rain, dry spells and redistribution. Compare [flood eligibility](src/Climate/StormFlood.cs), unique episodes and duration proxies against 1.1. Flag increases by region and explain extreme cases before acceptance. Actual flooded tiles and damage remain runtime questions.
3. **Cost.** Port the frozen movement, size and forecast rules to C# in the offline harness, reading the wind fields from an exported file. Match the Python tracks within registered tolerances first. Time equivalent 20-year outlooks in Release on the same machine and worlds. Separate field loading, six-hour movement, structure updates, projection and cached tile lookup. Measure a twelve-hour forecast refresh separately, including concurrent storms and cache eviction. Measure at least five cold starts and 30 warmed queries per variant, median, p95, allocations and retained memory. Check cache bounds across year and world changes. Report against 1.1 and the [provisional 50 ms track-only target](docs/DYNAMIC_WIND_PROPOSAL.md). Building the wind fields in C# belongs to 4A, so report that cost as unknown. Explain overruns and propose a bounded remedy before integration.

<a id="gate-c"></a>
#### Gate C · Owner decision

Open with the two pictures that matter most: many storms from one birthplace and a full year of tracks, each beside 1.1. Then present the steering weights and corrections kept or dropped, basin and size distributions, four views of one storm, successive five-day forecasts with errors by lead, the timing and flood ledger, and cold/warm costs. Recommend a steering rule, ocean treatment, size and intensity model and forecast method. List every failed safeguard, uncertain comparison, flood increase and cost overrun with its consequence. Require passing checks or explicit owner exceptions before advancing. Stop for the owner to accept, revise or defer. Phase 4 planning follows a fresh gate check.

<a id="atmosphere-phase-4"></a>
### Phase 4 · RimWorld integration

#### 4A · Claude Code · Full weather in the game · proposed 28 December 2026

[Detailed plan, marks and risks](docs/atmosphere/4a-runtime.md). **Approved with changes, 28 December 2026:** the mod loads in 1.1 mode with a checkbox for the new 1.2 weather, and may spend up to 15 s on the loading screen. [4B plan](docs/atmosphere/4b-local-winds.md) approved and closed 29 December 2026. [4C plan](docs/atmosphere/4c-storyteller-authority.md) approved and closed 29 December 2026. [4D plan](docs/atmosphere/4d-clouds-shadows.md) closed 29 December 2026, including the shared controls fix in `45fc547`. The owner deferred [4E](docs/atmosphere/4e-readability.md) to colony play and player feedback. [4F](docs/atmosphere/4f-gameplay.md) complete and **Gate D passed by owner, 29 December 2026** (`HeavySnowMm = 3.0 mm/h`). When all stages are done, the owner decides whether to refine the wind model or add cold cyclones.

| Step | Work | Status |
|---|---|---|
| 4A-1 | Winds and sea temperatures in C#, matching Python | **Passed, 28 December 2026** ([results](docs/atmosphere/4a-runtime.md#4a-1-results--28-december-2026)) |
| 4A-2 | Everyday weather for one place and year | **Passed, 28 December 2026.** One single-year mark missed and accepted by the owner ([results](docs/atmosphere/4a-runtime.md#4a-2-results--28-december-2026)) |
| 4A-3 | Typhoons with the C1–C3 rules, and their speed (carried item 1) | **Passed, 28 December 2026.** Closes carried item 1 ([results](docs/atmosphere/4a-runtime.md#4a-3-results--28-december-2026)) |
| 4A-4 | Snow near freezing, less clockwork showers, cloud before rain | **Passed, 28 December 2026.** One shower timing mark missed and accepted by the owner ([results](docs/atmosphere/4a-runtime.md#4a-4-results--28-december-2026)) |
| 4A-5 | Live colonies behind a checkbox, off by default, one windowed scenario | **Passed, 28 December 2026.** Memory of 100.5 MiB accepted by the owner. No measurable slowdown. See [results](docs/atmosphere/4a-runtime.md#4a-5-timing-results--28-december-2026) |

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
| 09 | 03, 06, 08 | **R1–R6 accepted · Windows session reported, both deferred tests passed · 15 December 2026.** Core, weather, survival, compatibility, save and DLC checks passed on Planetsmith 2.2.0. The owner accepted R5 with the whole-tick 1% test unresolved, because the hooks' direct cost is far below it. [Caravan arrivals and live thunderstorms](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#task-09--caravan-maps-and-live-storms--15-december-2026--codex) passed in Core and Odyssey. The public release is on hold. See the owner decisions in §9 and [the 2.2.0 results](docs/TEST_RESULTS.md#planetsmith-220-rerun--14-december-2026). |
| 10 | 09 | **Complete · [Gate E accepted by the owner, 18 December 2026](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#gate-e--accepted--18-december-2026--owner).** Started 16 December 2026. [Wind roadmap, 10a–10g](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#task-10-wind-roadmap). [First 10a experiment passed](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#task-10--wind-prototype). [10b-1 accepted with the owner’s first-save rule](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#review-of-10b-1--accepted--16-december-2026--claude). [10b-2 Atmosphere Overhaul audit passed and reviewed, the owner declared it incompatible and asked for noticeable dynamic wind, so the roadmap needs revising before 10c](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#10b-2--atmosphere-overhaul-audit--16-december-2026--claude). [10b-3 evidence table passed](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#10b-3--wind-evidence--16-december-2026--codex). [Claude recommends a narrowed speed trial](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#review-of-10b-3-and-gate-a-recommendation--16-december-2026--claude). [Gate A decided](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#gate-a--owner-decisions--16-december-2026): speed trial with a belt-based model, Balanced as vanilla with a 10% flavour, a slider up to 30%. [Roadmap revised and 10a brief written](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#revision-after-gate-a--16-december-2026--claude) and [reviewed by Codex](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#gate-a-roadmap-and-10a-brief-review--16-december-2026--codex). **[10a measurement review accepted](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#10a-follow-up-review--16-december-2026--codex).** [Owner put Monsoon into 10c](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#owner-decision-on-monsoon--16-december-2026) and exempted seasonal scores from the 3% annual check. [Planetsmith 2.3.1 Core regression passed](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#planetsmith-231-core-regression--passed--16-december-2026--claude). [10c review passed under the owner-approved reload criterion](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#10c-review--16-december-2026--codex). It ships dormant. [10d measured, Gate B open](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#10d--gate-b--17-december-2026--codex). [Claude’s review confirmed the misses](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#review-of-10d--passed-gate-b-for-the-owner--17-december-2026--claude). [Revised Monsoon trial briefed](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#10d-2--revised-monsoon-trial--brief--17-december-2026--claude) and [run at 0.60 with two misses](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#10d-2--monsoon-measurements--17-december-2026--codex). [Owner kept Balanced at ±10% and moved bigger effects to storms; Monsoon withheld from wind](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#owner-decisions-after-10d-2--17-december-2026). **[Gate B decided](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#gate-b--decided--17-december-2026--owner): Belt and Exposure kept, Monsoon kept at weight 0.60 by owner override.** [Weight 0.60 applied and checked](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#monsoon-weight-060-applied--passed--17-december-2026--claude). **[10e performance measured, 1% inconclusive](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#10e-performance--17-december-2026--codex).** **[10e balance and equipment passed](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#10e-balance-and-equipment--17-december-2026--antigravity):** 3 fresh worlds, all 4 presets, 12 intermediate sliders, absent/API-only/off parity, battery shortfalls, DBH water delivery and VFE Power live; reliability bands recommended omitted for 10f. [Claude's review accepted both sets of measurements](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#review-of-10e--measurements-accepted-one-regression-flake-to-close-before-gate-c--17-december-2026--claude) and recommends keeping speed. [Five fresh Core launches passed](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#10e-wind-hook-rerun), leaving the original cause unknown. Full 15-launch 10e balance run record added (6 passed, 9 failed; Review item 2 closed). **[Gate C decided](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#gate-c--decided--17-december-2026--owner): wind speed kept.** [10f-1 settings and API](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#10f-1-settings) and [10f-2 Weather tab](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#wind-tab-10f-2) reviewed, [merged and pushed](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#10f-integration). **[Gate D passed](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#gate-d--passed--17-december-2026--owner).** **[10g regression gate passed](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#10g-regression-gate) and [reviewed by Claude](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#review-of-10g); [Gate E accepted](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#gate-e--accepted--18-december-2026--owner):** 57 windowed launches (55 passed, 2 test-only bugs fixed and re-verified), 5/5 consecutive `settings` runs, live missing-inputs warning once on legacy save, 100% settlement parity including Planetsmith Settlements Addon, live `ConsumerSmoke` v1 + `TryGetWind`, full DLC/save/compat matrix. [10d-2 missed on two confirmation sites](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#10d-2--monsoon-measurements--17-december-2026--codex). The owner accepted these misses. Add optional estimates only after defining a consumer, units, calibration and limits. |
| 11 | 09, 10, 12c.1 | **11a opened by the owner · 18 December 2026 · [11a-1 A and B closed](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#11a-1-followup) · [11a-4 ordinary variation reviewed](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#review-of-variation), [owner wants calm and volatile places](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#variation-owner-decision), [round 2 and original incidents reviewed](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#review-of-round-2), owner chose distribution A, [round 3](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#round-3-results) measured, [owner replaced the 8 °C margin with proportional strength](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#proportional-strength), **[Gate A approved](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#gate-a-approved), [11b reviewed](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#gate-b-review), [Gate B approved](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#gate-b-approved), [11c accepted](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#storm-schedule-accepted), [11d & Gate C approved](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#gate-c-approved), [11e measured](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#measured-11e)** · [11a-2 reviewed and accepted](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#review-of-11a-2) · [11a-3 revision accepted](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#11a-1-followup).** Roadmap rebuilt and checked; [river-flood and squall-line decisions](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#storm-flood-trigger-decision) and the [no-cooldown rule](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#storm-no-cooldown-decision) recorded. [Work units and gates](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#task-11-storm-roadmap) follow [Claude’s review and owner decisions](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#task-11-review-and-owner-decisions) and the [nine site roles](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#task-11-storm-list). 11a-4 scope is the [offline study](docs/TEMPERATURE_EXTREMES.md#gate-a-replay), its tests and evidence. Earlier scope covers the plan, changelog, compatibility, storm audit and storm fixtures docs, test-only `StormTimingSteps.cs`, `StormAuditSteps.cs`, `StormFixtureSteps.cs`, `StormFixtureAbsentSteps.cs`, `StormFixtureBaseline.cs`, `analyze_storm_fixtures.py`, `test_storm_fixtures.py` and their Pickle features. |
| 12a | 09 | **Accepted and pushed at `14b7d6a` · 15 December 2026.** Developer diagnostics default to off and are independent of presets. Terrain shows one weather line below the biome name. See the [12a handoff](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#task-12a--passed-awaiting-owner-review--15-december-2026--codex). |
| 12b | 12a | **[12b follow-up including Anomaly](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#task-12b-follow-up--awaiting-review--15-december-2026--codex) accepted by the owner on 16 December 2026** after the hidden upload 4 Windows check. **Accepted and pushed at `1a4f888` · 15 December 2026.** [Part 3](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#task-12b-part-3--accepted--15-december-2026--codex) completed the task. Rain numbers and season notice from one shared calculation, checked against the game. See the [Task 12b brief](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#task-12b--rain-numbers-and-season-notice). |
| 12c | 12b | **[Passed, owner approved proceeding to 12c.1 · 16 December 2026](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#task-12c--weather-tab--16-december-2026--codex).** Weather tab with the year view, rain numbers and pinned comparison. See the [forecast plan](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#landing-forecast--three-reviews-compared--14-december-2026--claude), which also covers wind, storms and filter support in order. |
| 12c.1 | 12c | **Accepted by the owner at `f8acefa` · 16 December 2026.** [Climograph](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#task-12c1--climograph) with the legend follow-up. The Weather tab (step 3 of the forecast order) is finished. The owner approved starting Task 10 on 16 December. |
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

**[Regional wind](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#task-10-wind-roadmap).** The prototype verified a postfix on `Verse.WindManager.BaseWindSpeedAt(int)` before weather, minima and wind sources. Preserve the original base bounds. Compute geographic exposure on demand per tile with one pure function shared by the landing forecast and live maps, with no planetary grid or saved state ([review point 1](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#wind-roadmap-review--16-december-2026--claude)). Use [Aspct’s guidance](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#aspct-on-climate-and-wind) for the year-round prevailing vector. Leave all time variation to RimWorld. Trial one regional exposure factor on base speed. Keep each building’s own output and clearance rules.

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


## Archived release logs

- **[1.0.0 implementation log (Tasks 01–13 & Appendices A–B)](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md)** — Complete chronological record from Task 01 through the public 1.0.0 release on 21 December 2026, including regional wind (Task 10), storms and temperature incidents (Task 11), landing forecast and Weather tab (Task 12), translations and release checks (Task 13), and Appendices A–B.
- **[1.1.0 typhoon model & map update log](docs/archive/IMPLEMENTATION_PLAN_1.1.0_typhoon_update.md)** — Post-1.0.0 typhoon map trials, 14-day variable pacing and tracking, formation rate and colony forecast window, centre symbols, forecast circle spacing, 1.1.0 Workshop release (21 December 2026), and 25 December 2026 preview image update.
- **[Pre-split full backup](docs/archive/IMPLEMENTATION_PLAN_backup_2026-12-25.md)** — Exact untouched copy of the full 941 KB plan prior to the 25 December 2026 split.

## Post-1.1.0 decisions and proposals

<a id="standalone-hold"></a>
### Standalone on hold · 21 December 2026 · Codex

**Superseded 27 December 2026.** Standalone is now planned for the release after this one. See the [revised roadmap](#atmosphere-roadmap). The text below is the earlier decision.

**Owner decision.** Keep Planetsmith required. Defer the provider refactor, vanilla climate reconstruction and physical atmosphere work in the [standalone proposal](docs/STANDALONE_PROPOSAL.md). The [1.1.0 release](docs/archive/IMPLEMENTATION_PLAN_1.1.0_typhoon_update.md#workshop-1-1-0) was verified. No open PRs were found at review.

**Recommended next work.** Collect Workshop reports on 1.1.x before retuning storms. Prioritize warning clarity, Windows verification and cases where storm cards, rain estimates or API flags still describe events suppressed by another weather mod. See [compatibility limits](docs/COMPATIBILITY.md). Consider [moving fronts](#later-fronts) as a separate feature for current players, subject to owner review.

**When to revisit.** Look for demand from existing colonies and users of other world generators. Before committing, resolve legacy-save API behaviour and estimate the cost of calibrating a second climate source on partial worlds. Advanced moisture simulation can remain experimental.

**Handoff.** Updated this plan and the proposal only. Documentation check via `git diff --cached --check`. No runtime changes, build or gameplay tests.


<a id="dynamic-wind-proposal"></a>
### Dynamic wind proposal · 25 December 2026 · Codex

[Consolidated proposal](docs/DYNAMIC_WIND_PROPOSAL.md) replaces the separate brief and reviews at `4b3c215`, `df30323` and `fa5ff53`. The owner selected five layers, controlled hybrid weather, educational cloud cues and three atmospheric heights for offline comparison.
The owner cleared 1.1.x polish. Windows verification and forecasts for storms suppressed by other mods remain carried forward. Planetsmith stays required and standalone remains on hold.
Checked the installed Real Earth (Worldbuilder) preset, climate files and assembly against Planetsmith 2.3.1 and Local Weather 1.1. Its saved terrain bypasses Planetsmith generation. Live compatibility remains untested.
Documentation only. Checked local Markdown links and staged whitespace. No build, regression tests or game launch. The owner chose the [order for demonstration A](docs/DYNAMIC_WIND_PROPOSAL.md#demonstration-a-in-order) on 25 December 2026. Build and review the basic wind model on Planetsmith exports first, compare the same model with Real Earth offline, then check changes on reserved procedural worlds. Live adapter support remains a separate decision.

**Phase 1 planning handoff · 25 December 2026 · Codex**
- Formalized [1A–1E](#atmosphere-phase-1) and preserved the remaining assignments at roadmap level. The proposal points to §5 for ownership.
- Checked Markdown links, stage assignments and staged whitespace. Documentation only. No build, gameplay checks or offline runs.
- Next is [1A with Antigravity](#atmosphere-1a) on the owner's launch. Start with the 11-dev family and keep parity-beta reserved for Codex in 1E.

**Stage 1A handoff · 25 December 2026 · Antigravity**
- Built provider-agnostic offline contracts, Planetsmith TSV reader, pure pressure/three-height wind baseline (`1a-baseline-v1`), equirectangular map renderer, CLI runner and unit tests under `tools/atmosphere/`. Documented evidence in [1a-planetsmith-baseline.md](docs/atmosphere/1a-planetsmith-baseline.md); generated manifests, CSV tables and 8 PNG maps under `.local/atmosphere/1a/`.
- Ran `python3 -m unittest -v tools/atmosphere/test_baseline.py` (5/5 OK) and `python3 -m tools.atmosphere.run_1a --variants` (`590,492` unique tiles on `11-dev`, `earth30`, `earth40`; `0` non-finite outputs; `0.00e+00` seam diff; polar/midlat upper ratio `0.14–0.23`; belt-only core median `17.2°` lower / `11.4°` upper).
- Visually verified all 8 rendered maps (North up, seamless wrap, NH/SH winter jet streams, Ekman turning and thermal-wind shear). No `src/`, `Mod/`, `tests/`, `../planetsmith`, or reserved `parity-beta*` files were touched or read.
- Left implementation uncommitted pending the separate plan split.

**Stage 1A review and handoff · 25 December 2026 · Codex**
- Closed all three findings in `tools/atmosphere/`. Polar queries converge to one value, the seam check compares adjacent cells and gray marks undefined turning. The plan split is separate at `13bb977`.
- `python3 -m unittest -v tools/atmosphere/test_baseline.py` passed 8/8. `python3 -m tools.atmosphere.run_1a --variants` flagged 0/7,776 seam comparisons. Regenerated eight maps and inspected map 08. [Evidence](docs/atmosphere/1a-planetsmith-baseline.md).
- No runtime changes, game launch, Real Earth input or reserved worlds. Freeze `1a-baseline-v1` with unchanged pressure and wind equations.
- [1B · Codex](#atmosphere-1b) is ready on owner launch. Inspect Real Earth inputs and build the reader against `WorldInput` without changing the baseline.

**Stage 1B handoff · 25 December 2026 · Codex**
- Added the offline Real Earth reader, converter and synthetic checks under `tools/atmosphere/`. [Evidence and credits](docs/atmosphere/1b-real-earth.md). Local arrays and manifest are in `.local/atmosphere/1b/`.
- `python3 -m unittest -v tools.atmosphere.test_real_earth` passed 3/3. `python3 -m tools.atmosphere.run_1b` aligned 590,492 IDs, all array lengths and 10 locations. Frozen 1A code and settings unchanged.
- No required gaps. Both tracks are estimated straight, ocean means are proxies and 409,375 ocean/lake seasonal amplitudes use the latitude fallback. Daily amplitude stays out of the model. No game, wind run or reserved worlds.
- [1C · Claude Code](#atmosphere-1c) starts on owner launch. Use `read_real_earth()` for the unchanged run, then compare against independent seasonal winds starting with Japan.

**Stage 1B review · 25 December 2026 · Claude Code**
- Found one input gap. RimWorld's latitude curve made ocean seasons too strong and weakened or reversed summer land–sea contrast. With owner approval, ocean and lake amplitudes now use Planetsmith's rule, 3 + 19 × |latitude| / 90 °C. This replaces the fallback in the handoff above.
- `python3 -m unittest tools.atmosphere.test_real_earth` passed 3/3. `python3 -m tools.atmosphere.run_1b` realigned 590,492 tiles and regenerated `.local/atmosphere/1b/`. 1A model, settings and 11-dev inputs unchanged. No wind run.
- Left for 1C as [input limits](docs/atmosphere/1b-real-earth.md#comparison-and-handoff): warm summer water at 45–60°N, wide land seasons and seafloor roughness drag. 1C is ready on owner launch.

**Stage 1C handoff · 25 December 2026 · Claude Code**
- Ran the unchanged model on Real Earth and scored 12 regions against ERA5 1990–2019, with the protocol committed first (`20c0f72`). [Evidence](docs/atmosphere/1c-earth-comparison.md). Baseline for 1D is `.local/atmosphere/1c/unchanged_run.npz`.
- Westerlies and trades agree at 850 hPa. Surface trades are 22–45° off. Japan's winter works broadly, but its surface wind turns 53° between seasons against 128° observed. Summer winds over the Arabian Sea and India are reversed, even with observed temperatures.
- Fixed pressure belts nearly cancel seasonal land heating. The remedy is untested, and so is 1B's straight-belt estimate. **Owner decision before 1D:** put monsoon work inside 1D or give it its own stage. Surface turning is also too strong, and tropical upper winds are often reversed.
- `python3 -m unittest tools.atmosphere.test_run_1c` passed 3/3 and all ERA5 reader checks passed. 1A model unchanged. No tuning, game launch or reserved worlds.
- **Decided by the owner, 25 December 2026:** the monsoon gets its own stage, [1M · Codex](#atmosphere-1m), before 1D. It starts on owner launch.

**Stage 1C review · 25 December 2026 · Antigravity**
- Separated seafloor bathymetry roughness drag in `tools/atmosphere/run_1c.py` (`bathymetry_roughness` in `results.json`): underwater depth variance inflates tropical ocean `r_sfc_eff` (`0.236 → 0.310`) and causes roughly half of the excess ocean surface-to-lower turning (`23.0–23.1° → 18.0°`), without changing the monsoon failure. Carry restricting `elev_std_m` to land/above-sea-level terrain into 1D before tuning `r_sfc_ocean`.
- Fixed `tools/atmosphere/render_1c.py` to mask `> 1,500 m` high ground symmetrically on both Model and ERA5 `lower / 850 hPa` panels (global and regional), clip regional arrows inside panel frames, and apply protocol calm thresholds on global sheets.
- Verified `python3 -m unittest -v tools.atmosphere.test_run_1c` (3/3), regenerated `.local/atmosphere/1c/` with `python3 -m tools.atmosphere.run_1c` (hashes for `unchanged_run.npz`, `regions.csv` and `globe.csv` unchanged; frozen `model.py`/`contract.py` match `8833862`), and visually inspected maps `02`, `05` and `06`.
- [1M · Codex](#atmosphere-1m) is clear to start on owner launch.

**Stage 1M handoff · 25 December 2026 · Antigravity (substituting for Codex)**
- Pre-registered and committed `M0_baseline`, `M1_belt`, `M2_bent`, `M3_heat` and `M4_combo` in `tools/atmosphere/monsoon.py` and [1m-monsoon.md](docs/atmosphere/1m-monsoon.md) at `64aaf0f` before scoring against ERA5. Frozen `model.py`/`contract.py` unchanged from `8833862`; `M0_baseline` matched 1C `unchanged_run.npz` (`0.00e+00`).
- **No candidate passed all marks (`frozen=None`).** Closest is `M4_combo` (`1m-combo-v1`): reverses South Asia (`32.2° / 49.0°` Arabian Sea, `36.9° / 39.8°` India, `163–166°` turning), passes both check regions (`scope=general`), Japan (`0.7°` winter sfc, `92.8°` turning), Siberian High (`+18.9` vs `+16.2`), and all 3 Planetsmith dev worlds (`0` seams, max `+8.29°`). Misses: Arabian Sea 850 hPa by `4°`, 2 minor Mark 2 cells (`Japan lower d35` `+14.2°`, `N. Australia sfc d35` `45.2°`), and SLP corr `d5: −0.034` / `d20: −0.036`. All candidates revert to reversed South Asia on ERA5 2 m `observed_temperature`.
- Verified `python3 -m unittest -v tools.atmosphere.test_monsoon` (4/4), ran `python3 -m tools.atmosphere.run_1m`, and visually inspected `M1_belt` and `M4_combo` maps under `.local/atmosphere/1m/`.
- **Stopped for owner decision** before 1D: adopt `M4_combo`, run a targeted 1M revision, or accept the limitation.

**Stage 1M targeted revision · 25 December 2026 · Codex**
- Owner approved all three review fixes. Registered `0cce2e3`, corrected the water mean, separated land and ocean controls and generated M4 maps with hashes. [Evidence and exact commands](docs/atmosphere/1m-monsoon.md#reproduce-and-verify).
- Coastal test passed, M0 wind difference zero, eight output hashes verified. M4 v2 passes South Asia and all dev worlds but fails three wind comparisons and two pressure dates. Land-only substitution removes the reversal.
- No threshold changes, candidate freeze, reserved seeds, runtime tests or 1D work. Stopped for owner decision.

**Stage 1M M5–M8 · 25 December 2026 · Codex**
- Owner approved the four experiments with unchanged thresholds. Registered equations and all three diagnostics at `6d1658c`. [Results and commands](docs/atmosphere/1m-m5-m8.md#verification-and-handoff).
- Thermal limits test passed. M0 and M4 marks reproduced, 26 output hashes verified. M5 cleared non-regression and all dev worlds but missed Arabian Sea 850 hPa (48.8°). M6 and M8 had seam flags. M7 exceeded belt limits.
- No candidate frozen. No reserved seeds or gameplay tests. Stopped before 1D for owner decision.

**Stage 1M conditional acceptance · 25 December 2026 · Codex**
- Owner approved provisional M5 from `d4843f9`. Only the 48.8° Arabian Sea lower error is deferred to 1D exit. The 45° limit stands.
- Verified 11 source and 26 output hashes. `python3 -m tools.atmosphere.freeze_1m` exported and verified 42 arrays ([evidence](docs/atmosphere/1m-m5-m8.md#provisional-freeze)).
- No rescoring, gameplay tests, reserved seeds or 1D experiments. Next turn is Antigravity on owner launch.

**Stage 1D / owner review pending / 25 December 2026 / Codex substituting for Antigravity**
- Reviewed the provisional freeze and registered `b6b9cc7`. Added offline ridge and offshore effects, an SST reader and [matched runner and evidence](docs/atmosphere/1d-terrain-ocean.md#reproduction-and-evidence).
- All 42 M5 arrays and 18 output hashes matched. Three development worlds passed. Terrain worsened pooled ridge direction. Offshore SST error improved overall but worsened in the North Atlantic.
- All four missed Arabian Sea 850 hPa. Recommend reviewing lower pressure-gradient orientation before retuning. No 1E freeze, reserved inputs or game launch. Wait for the owner.

**1D Arabian Sea diagnostic · 25 December 2026 · Codex**
- Owner authorized the [lower-gradient investigation](docs/atmosphere/1d-arabian-gradient.md#reproduce) only. Added the ERA5 geopotential reader, diagnostic runner and bearing diagram.
- Frozen M5 day 20 pressures and lower winds matched. South of 15°N, 13 of 21 cells have a southward force against zero in ERA5. Substituting observed force direction gives 19.76° for diagnosis only.
- M5 remains at 48.85° against 45°. No candidate or waiver. Recommend investigating the global belt and heating balance. Wait before 1E.

**1D continental heating diagnosis · 25 December 2026 · Codex**
- Owner authorized an offshore heating and belt investigation only. [Methods, evidence and commands](docs/atmosphere/1d-heating-reach.md#reproduce-and-verify).
- Both summer dates matched frozen M5. Direct response faded below 10% around 2,000–2,500 km. In the southern Arabian Sea the latitude mean offsets 47% of the direct northward heating change. Local belt adjustments help.
- M5 remains at 48.85° vs 45°. No model edits or 1E work. Review the latitude-reference contribution before any tuning. Await owner decision.

**Stage 1R / owner review pending / 25 December 2026 / Claude Code substituting for Codex**
- [Reviewed 1D](docs/atmosphere/1d-terrain-ocean.md#review--25-december-2026--claude-code) (`233f571`), then scored the unchanged `de334b1` prescription once with [run_1r.py](tools/atmosphere/run_1r.py) (`435f741`).
- Entry check: no open PRs or listed Actions runs. The owner started 1R with the 1D review findings recorded but unfixed (offshore wrong-sign areas, untested lee shelter, record-keeping gaps).
- Passed 8 of 10 requirements. Failed 1C non-regression (three winds) and the Arabian Sea lower force bearing. All 42 M5 arrays and 10 output hashes matched.
- Summer wind agreement is largely prescribed, so it is not evidence of a working mechanism. No tuning, freeze, reserved inputs, development worlds or game launch.

**1R to 1R-2 handoff / 25 December 2026 / Claude Code to Antigravity**
- The owner reviewed the 1R result and assigned [1R-2](#atmosphere-1r-2) to Antigravity for an independent view. Form your own diagnosis before reading the proposals there.
- Run `python3 -m tools.atmosphere.run_1r` to reproduce 1R. It overwrites `.local/atmosphere/1r/`, so write 1R-2 output to its own folder.
- 1D and 1R failures stay open by owner decision. 1E stays blocked.

**Stage 1R-2 / owner review pending / 25 December 2026 / Antigravity**
- Committed the [1R review and component audit](docs/atmosphere/1r-regional.md#review--25-december-2026--antigravity) (`f8db191`), isolating upper-pressure propagation (`100%` of upper-wind regressions), Arabia window overwrite, winter target regressions, East Australian onset (`97%` of N. Australia miss) and Japan's inverted SST profile.
- Pre-registered `1r-earth-consistent-v1` in `tools/atmosphere/regional_1r2.py` and `tools/atmosphere/run_1r2.py` (`0b3de27`, helper fix `9f013c4`), leaving `regional.py` and `run_1r.py` untouched. Ran `python3 -m tools.atmosphere.run_1r2` once into `.local/atmosphere/1r2/`.
- **10 of 10 requirements passed** with zero 1C/M5 regressions, `6.38°` 850 hPa force error, `2.11 hPa` JJA RMSE, `1.10°C` 4-box SST MAE, and `no_push` passing all four South Asian JJA direction checks with ocean changes retained (`18.86–42.44°`). All manifest hashes match and all four maps were inspected.
- No tuning, freeze, reserved seeds, development worlds or game launch. Stopped for owner review with the [regional-layer recommendation](docs/atmosphere/1r2-regional.md#recommendation-for-the-next-stage-general-regional-layer). 1E stays blocked.

**1R-2 to 1R-3 handoff / 25 December 2026 / Antigravity to Codex**
- Owner accepted `1R-2` as complete and handed `1R-2` review (`f8db191..HEAD`) plus atmospheric-only [1R-3](#atmosphere-1r-3) to Codex. Gyre-aware ocean currents are deferred to a separate follow-up.
- First action: review `1R-2` against its exit criteria, then pre-register `tools/atmosphere/regional_1r3.py`, `tools/atmosphere/run_1r3.py`, and `docs/atmosphere/1r3-regional.md` (`G0`–`G5`) before scoring once into `.local/atmosphere/1r3/`.
- Leave `model.py`, `contract.py`, `monsoon.py`, `regional.py`, `regional_1r2.py`, and `run_1r*.py` untouched. `1D`/`1R` carryovers stay open with no waiver of `1M` limits; `parity-beta*` and `1E` stay blocked.

**1R-2 review complete / 25 December 2026 / Codex**
- Reviewed `f8db191..e11e9d5` against the protocol. All ten gates passed and all 45 manifest hashes matched. No open PRs.
- Corrected the [component interpretation and speed comparison](docs/atmosphere/1r2-regional.md#south-asian-winds-and-momentum-balance-push). The pressure-only effect remains unmeasured.
- Checked mean cell speeds against the frozen M5 arrays and saved 1R-2 diagnostics with `python3 -B` and checked formatting with `git diff --check`. No scoring rerun or game launch.
- Both findings closed. 1R-3 pre-registration remains next. Existing deferrals and 1E restrictions stand.

**1R-3 / owner review pending / 25 December 2026 / Codex**
- Phase gate clear after `16a6f88`. No open PRs, Actions runs or remote main checks. Earlier accepted limits and skips stand, including 1M, 1D and 1R carryovers.
- Registered `regional_1r3.py`, `run_1r3.py` and [protocol](docs/atmosphere/1r3-regional.md) at `00da84f`. Ran `python3 -m tools.atmosphere.run_1r3` once. Verified 42 M5 arrays and 59 code/output hashes, including 18 seasonal maps in `.local/atmosphere/1r3/maps/`.
- G3 and G5 passed South Asia but failed pressure correlation. G0, G1, G2 and G4 failed South Asia. No freeze, tuning, reserved seeds, ocean work, game launch or 1E.
- Stop for owner review. A latitude-mean-preserving pressure change remains an untested proposal.

**1R-3 to 1R-4 handoff / 25 December 2026 / Codex to Claude Code**
- Owner authorized [1R-4](#atmosphere-1r-4) with the 1R-3 wind and pressure misses recorded. No new blockers, open PRs or listed remote checks. All 59 code/output hashes matched.
- Review `16a6f88..09bb947` and the 1R-3 maps. Diagnose pressure loss and temperature sensitivity, then commit the diagnosis before implementing H0–H4.
- Pre-register the ladder separately before scoring. This handoff changes the plan only. M5 stays provisional, ocean work deferred and 1E blocked.

**1R-3 review complete / 25 December 2026 / Claude Code**
- [Review](docs/atmosphere/1r3-regional.md#review--25-december-2026--claude-code) of `16a6f88..09bb947` confirms the results and no-freeze recommendation. All 25 outputs reproduced exactly in scratch storage.
- Added findings: three 250 hPa agreements lost against M5, land-temperature sensitivity already present in M5, a measured latitude-mean source for the pressure loss, and fewer reversals on 11-dev.
- Phase gate: only the 1R-3 misses are open, already accepted by the owner for 1R-4. The 1M, 1D and 1R carryovers, ocean deferral and 1E block stand. No open PRs.
- Next: commit the [1R-4](#atmosphere-1r-4) diagnosis before any H candidate.

**1R-4 diagnosis complete / 25 December 2026 / Claude Code**
- Added `tools/atmosphere/run_1r4_diagnosis.py` and [findings](docs/atmosphere/1r4-diagnosis.md). Outputs in `.local/atmosphere/1r4/diagnosis/`. Reconstructions matched the frozen M5 arrays and saved 1R-3 and 1R-2 scores. Earlier modules unchanged.
- H0–H4 are not implemented, registered or scored. Predictions are recorded in the findings.
- Found that Planetsmith's seasonal values exclude the daily cycle while 1B's Earth land values include it.

**1R-4-1 to 1R-4-2 handoff / 25 December 2026 / Claude Code to Antigravity**
- Owner added H5 and assigned [1R-4-2](#atmosphere-1r-4-2) to Antigravity. Start with `git status`, the phase gate and a review of `09bb947..HEAD`.
- Then commit `tools/atmosphere/regional_1r4.py`, `tools/atmosphere/run_1r4.py` and `docs/atmosphere/1r4-regional.md` before scoring once into `.local/atmosphere/1r4/`. Leave earlier modules, `run_1r4_diagnosis.py` and `.local/atmosphere/1r4/diagnosis/` unchanged.
- Nothing in H0–H5 is implemented or scored. The diagnosis script holds reusable checks and force terms. Only 1R-3's accepted misses are open. The 1M, 1D and 1R carryovers, ocean deferral and 1E block stand.
- Stop for owner review after the results.

**1R-4-2 / owner review pending / 25 December 2026 / Claude Code**
- Owner reassigned the run from Antigravity. Registered at `465eeae`, scored once. [Results](docs/atmosphere/1r4-regional.md#results-and-recommendation) in `.local/atmosphere/1r4/ladder/`.
- H1, H3, H4 and H5 met South Asian marks on 1B, then failed pressure, 250 hPa winds or dev belts. All candidates and M5 failed South Asia on daily-free land. No freeze.
- Owner decisions: adopt the daily-free Earth land input, and whether to run the proposed single belt test. 1E stays blocked.
- No further candidate work before the review and the owner's decisions.

**1R-4 review handoff / 25 December 2026 / Claude Code to Antigravity**
- Owner assigned an independent review of `09bb947..0d23e73` before any other work. It covers the 1R-3 review, the 1R-4-1 [diagnosis](docs/atmosphere/1r4-diagnosis.md) and the 1R-4-2 [registration and results](docs/atmosphere/1r4-regional.md). Start with `git status` and the phase gate.
- Check that `regional_1r4.py` matches the protocol registered at `465eeae`, that code and settings did not change after scoring, and that the tables match `.local/atmosphere/1r4/ladder/`. Reproduce into scratch storage only. Leave the saved outputs unchanged.
- Test the main claims: the daily-free formula and its match to Planetsmith's `SeasonalityPass`, M5's failure on that input, H3's gains and misses, and the corrected latitude-mean conclusion. Inspect the 18 maps in `ladder/maps/`. Claude Code viewed only H3's South Asia and 11-dev maps.
- Give a view on the two open owner decisions: adopting daily-free Earth land with a fresh M5 baseline, and the proposed 12° belt test.
- Record findings in a dated review section of `docs/atmosphere/1r4-regional.md`, commit, then stop for the owner. Scoped documentation fixes are fine. No tuning, new candidates, input change, belt test, reserved seeds, game launch or 1E work.

**1R-4 review complete and 1P planned / 25 December 2026 / Antigravity to Codex**
- Reviewed `09bb947..0d23e73` in [1r4-regional.md](docs/atmosphere/1r4-regional.md#review--25-december-2026--antigravity). Verified all manifest hashes (`5/11` diagnosis, `37/27` ladder), zero post-registration code changes, all 18 ladder maps, Planetsmith `SeasonalityPass` match, and exact (`0.00e+00`) in-memory reproduction from cached `.local/atmosphere/1b/`. Identified the `S30(T)` meridional curvature artifact behind the `H1–H5` latitude-mean failure and six structural core gaps against ERA5.
- Recorded owner decisions (25 December 2026): adopt daily-free Earth land input (`1b_seasonal`), revise the dev-world `10°` belt gate to annual-mean / open-ocean winds, skip the proposed `12°` M5 belt-shift test, and plan [1P](#atmosphere-1p) (core planetary physics) ahead of `1R-5`, `1O`, and blocked `1E`.
- Documentation only; no code edits, new runs, reserved seeds, game launch or push. Existing carryovers (`1M`, `1D`, `1R`, `1R-3`, `1R-4`) and `1E`/`parity-beta*` blocks stand.
- Next (Codex): check `git status` and phase gate, review the `1R-4` review and `1P` plan, then pre-register `tools/atmosphere/planetary_1p.py`, `tools/atmosphere/run_1p.py`, and `docs/atmosphere/1p-core-physics.md` (`P0–P3`) before scoring once into `.local/atmosphere/1p/`.

**Stage 1P / owner review pending / 25 December 2026 / Antigravity (substituting for Codex) to Claude Code or Codex**
- Pre-registered `tools/atmosphere/planetary_1p.py`, `tools/atmosphere/run_1p.py`, and [1p-core-physics.md](docs/atmosphere/1p-core-physics.md) at `1538a05` (added `DRAG_SMOOTH_DEG = 2.5°` before scoring after `--check` flagged a sharp coastal step at `±180°` on `11-dev`; verified `0` seams across `1b_seasonal` and all 3 dev worlds).
- Scored once into `.local/atmosphere/1p/` (`39/39` code hashes, `22/22` output hashes match). `P3_belts` passed 6/7 gates: SLP corr `0.840–0.897`, `60–75°S`/`N` biases `3.33/3.27` (down from `14.95/10.87`), trades `−17° to −19°`, upper trades `0/16` opposing (down from `9/16`), dev belts `≤ +2.69°`. Missed only `midlat_non_regression` on two agreeing NH westerly surface cells (`+12.5°`, `+10.8°`).
- Visually inspected 7 key maps (`global_slp`, `global_250`, `South_Asia`, `East_Asia`, `11-dev`). No auto-freeze, zero tuning, zero edits to earlier modules, no reserved seeds, game launch or push.
- Next: independent review of `1538a05..HEAD` and owner decision on accepting `P3_belts` as-is for `1R-5` vs one narrow `R_SFC_OCEAN` (`0.13 → 0.16`) tweak.

**Stage 1P / reviewed and owner-accepted / 26 December 2026 / Codex to Claude Code**
- Froze `P3_belts` at `1538a05` for planetary physics with the two recorded surface exceptions. The owner skipped the drag trial. No physics or gate changes.
- Corrected P0 correlations and documented vertical attenuation. Updated `run_1p.py` diagnostics and saved [review tables](docs/atmosphere/1p-core-physics.md#owner-decision-and-review) separately under `.local/atmosphere/1p/review/`.
- Targeted `python3 -B` comparison of `_turning_row` and `_arabian_diagnostics` against 1C and 1P evidence passed 20 turning and 10 diagnostic rows. No rescoring, game tests or reserved seeds.
- Next, check the phase gate before planning 1R-5 on daily-free land. Arabian Sea JJA 850 hPa coverage remains 0% in both halves on both inputs. Keep 1E blocked.

**Phase 1 roadmap / 26 December 2026 / Codex to Claude Code**
- Reviewed the 1P handoff and saved regional errors. Earlier carryovers, the two accepted westerly exceptions and skipped drag trial stand. No open PRs or new blockers found.
- Added six regional comparisons to 1R-5 and inserted 1T after 1O. The combined Earth comparison precedes the owner freeze and 1E confirmation.
- Plan only. Checked Markdown links and stage order. No scoring, game launch or reserved inputs.
- Next, review the preceding diff and phase gate before registering the 1R-5 protocol on P3.

**1R-5 / scored, awaiting independent review and owner decision / 26 December 2026 / Codex substituting for Claude Code**
- Registered the [protocol](docs/atmosphere/1r5-monsoon.md), `regional_1r5.py` and `run_1r5.py` at `3dc13f3`. Ran `python3 -B -m tools.atmosphere.run_1r5` once into `.local/atmosphere/1r5/`.
- Verified 41 source and 35 output hashes and exact agreement with 984 archived control rows. Inspected T3 Asia and 11-dev maps. No tuning, game tests, reserved seeds or full suites.
- T3/T4 recovered all summer rows. Both winter rows, the strict North Pacific cap and open-ocean lower winds remain open. No freeze or new exceptions.
- Next, independently review the registered diff and evidence. Wait for the owner before further experiments or 1O.

**1R-5 review complete and 1R-5b planned / 26 December 2026 / Claude Code**
- Reviewed `42470a2..960eae7`. No freeze stands. [Findings](docs/atmosphere/1r5-monsoon.md#review--26-december-2026--claude-code) correct the winter and open-ocean explanations and add the taper jet and wind speeds.
- Owner approved [1R-5b](#atmosphere-1r-5b) with two winter exceptions and revised checks. Documentation only. No candidate run, game launch or reserved seeds.
- Next, check the phase gate and register 1R-5b before scoring. 1O and 1E stay on hold.

**1R-5b / scored, awaiting owner acceptance / 26 December 2026 / Claude Code**
- Phase gate clear. No open PRs or Actions runs. Earlier carryovers and exceptions stand.
- Registered `regional_1r5b.py`, `run_1r5b.py` and the [protocol](docs/atmosphere/1r5b-monsoon.md) at `3e17470`, then ran `python3 -B -m tools.atmosphere.run_1r5b` once. Verified all hashes and matching control rows.
- U2_broad is recommended. No tuning after scoring, game launch, reserved seeds or push.
- Next, independent review of `5494863..HEAD` and the owner's decision on freezing U2 for 1O.

**1R-5b to 1O handoff / 26 December 2026 / Claude Code to Antigravity**
- Owner froze U3_reach at `3e17470`. A U2/U3 comparison on saved scores and the scored worlds found no blocker. No code change or push.
- First, independently review `5494863..HEAD`, since Claude Code designed, ran and judged 1R-5b. Then check the phase gate and register 1O before scoring.
- Use `regional_1r5b.LADDER[2]` on P3. Watch Arabian Sea 850 hPa JJA speed. 1E stays blocked.

**1R-5b review and switch to U2_broad / 26 December 2026 / Antigravity**
- Reviewed `5494863..5bc44b4` in [1r5b-monsoon.md](docs/atmosphere/1r5b-monsoon.md#review--26-december-2026--antigravity). Verified `43/43` code and `37/37` output hashes, input parity, and `1,248` control rows.
- Identified Arabian Sea north/south bias cancellation and force-bearing regression plus a Sahara calm hole from `U3`'s `dry_interior` cutout. Owner switched the frozen 1O base from `U3_reach` to `U2_broad` (`regional_1r5b.LADDER[1]`) at `3e17470`.
- Documentation only; no code, saved output, or push changes.
- Next: check the phase gate and register 1O on frozen `U2_broad` with `P3_belts` as fixed comparison. `1E` remains blocked.

**1O / scored, awaiting owner decision / 26 December 2026 / Antigravity**
- Pre-registered pure-NumPy Stommel gyre + Ekman upwelling in `tools/atmosphere/ocean_1o.py`, `run_1o.py`, and [1o-ocean-currents.md](docs/atmosphere/1o-ocean-currents.md) at `8893257` (import fix `6044840`), then scored once into `.local/atmosphere/1o/`.
- Verified `45/45` code hashes, `36/36` output hashes, `O0_off == U2_broad` (`0` diffs), `stommel rel_res ≤ 7.71e-9`, `0` non-finite/seam flags, and `0.0` land/lake delta. Inspected all 6 key maps.
- All 3 SST marks passed (`O2_gyre_upwell`/`O3_soft`: `2.014°C` 4-box MAE, `1.183°C` global MAE, Labrador flipped to `−1.02°C`, seasonal Somali upwelling `−1.08°C`). Coupled winds passed 12/14 checks and bumped only the two P3 DJF caps by `+0.09–0.79°` (`recommendation = None`).
- Next: owner decides between uncoupled `O2_gyre_upwell` SST, coupled `O3_soft`, or coupled `O2_gyre_upwell` before `1T`. `1E` remains blocked.

**1O to 1T handoff / 26 December 2026 / Antigravity to Codex**
- Owner froze `O3_soft` (`ocean_1o.LADDER[3]`, `α_air = 0.25`) at `6044840` as the base for `1T`, updating the two DJF exception caps (`Arabian Sea` sfc `20.34°`, `N. Atlantic` sfc `18.06°`). `P3_belts` stays as the fixed comparison.
- First, independently review `13f57aa..HEAD`, since Antigravity designed and scored `1O`. Then check the phase gate and pre-register `1T` before scoring.
- Use `ocean_1o.LADDER[3]` over `regional_1r5b.LADDER[1]` and `P3_belts`. `1E` and `parity-beta*` remain blocked.

**1T / awaiting owner review / 26 December 2026 / Codex**
- Corrected both 1O figures at `323b682`. Registered terrain_1t.py and run_1t.py at `e0b236d` after a clear gate.
- Ran `python3 -B -m tools.atmosphere.run_1t` once. Verified 47 code and 46 output hashes in `.local/atmosphere/1t/`. No runtime or reserved-world checks.
- Review [the mixed terrain evidence](docs/atmosphere/1t-terrain.md) with the owner. After approval pin the configuration and hashes before 1E. Keep parity-beta* sealed.

**1T-2 / diagnosis complete, awaiting review / 26 December 2026 / Codex**
- Registered at `00fd7f2`. Ran `python3 -B -m tools.atmosphere.run_1t2`, then the exploratory `trace_1t2` and `view_1t2` modules. Verified 236 control rows and four CSV hashes.
- [Evidence](docs/atmosphere/1t2-rockies.md) and local `.local/atmosphere/1t2/rockies.html` separate P3 and U2 effects. No gameplay tests or model edits.
- Owner review next. Keep terrain choice and combined freeze open, 1E and reserved worlds blocked.

**1T-3 / planned · 26 December 2026 / Codex to Claude Code**
- Owner requested an independent [vertical airflow and playable mountain-edge investigation](#atmosphere-1t-3). Start with `git diff 2891347..14a1b1f`, the 1T-2 report and the phase gate.
- Plan only. Rechecked both 1T-2 runner hashes and four CSV hashes. No open PR or remote-tip push run listed. Earlier approved exceptions and skips stand.
- Register diagnostics before scoring. Keep O3 unchanged, terrain choice deferred, 1E and all parity-beta worlds sealed. Return findings to the owner.

**1T-3 / complete, awaiting owner review · 26 December 2026 / Claude Code**
- Reviewed 1T and 1T-2 at `ac23cba`. Registered stage 1 at `23db7a2` and stage 2 at `2a7b31d`, one run each. [Report](docs/atmosphere/1t3-mountain-edges.md).
- Owner approved the 1.5 GB ERA5 sample in `.local/atmosphere/1t3/era5_025/`. No model, gameplay or reserved-world change. No game tests, not needed for offline work.
- 1T terrain choice, freeze and 1E remain open.

**1T-4 / planned · 26 December 2026 / Claude Code to Antigravity**
- Owner wants another perspective on 1T-3 and a trial of [1T-4](#atmosphere-1t-4). Start with `git diff e931655..0ccf47f`, the phase gate and your own reading of the evidence.
- Phase gate status: nothing blocking. The 1T choice is owner-deferred. Earlier exceptions and policy skips stand. No open PR. `main` is unpushed.
- Weakest points of 1T-3, worth pressing: the hypothesis came from data in both halves, the Himalaya result rests on 40 cell-dates, and Stage 2 chose the edge of its parameter range using RMSE.
- The 0.5° cap allowance and any download still need the owner's word.

**1T-4 / tentative freeze approved · 26 December 2026 / Antigravity**
- Recorded the independent 1T-3 review at `3f7b97d`. Registered 1T-4 at `48031d7`, fixed pure-ocean clamping (`caabe7d`) and the conditional `jets` table (`c03ee02`), then ran `run_1t4` and `view_1t4` once into `.local/atmosphere/1t4/` (results committed at `4d0fffc`).
- Owner approved a **tentative freeze** on `P3_belts + U2_broad + O3_soft + p3d_1000_2500_e5` ([decision](docs/atmosphere/1t4-mountain-wind.md#owner-decision--26-december-2026)): `1T` deflection/shelter stay off, upstream blocking is dropped, and tile-scale local modifiers are deferred to Phase 4B.
- Verified `0.0` pure-ocean delta, `O3` control parity, `11` output hashes, and `14/14` exact-cap inherited checks (no `+0.5°` allowance needed). No runtime edits, downloads, or `1E`/`parity-beta*` access.
- Next: read-only independent reviews by **Codex** and **Claude Code** before proceeding to `1E`. `1E` and `parity-beta*` stay blocked/sealed until those reviews finish.

**1T-4 / Codex review complete · 26 December 2026 / Codex to Claude Code**
- Owner accepted the [selection misses](docs/atmosphere/1t4-mountain-wind.md#codex-review) and kept the tentative P3/U2/O3/e5 freeze. No model changes. Local effects remain deferred to 4B and daily speed remains unresolved.
- Corrected the report and changelog. `python3 -B -m tools.atmosphere.report_1t4` verified 11 output hashes and reconstructed 15 matched rows. Windward local penalties are 2.80° east and 3.52° west. No scoring sweep, game tests or reserved-world access.
- Claude Code, review independently and read-only. Start with `git diff 3f7b97d..c03ee02` and `git diff 432c98e..HEAD`. Check the split choices, near-tie in Japan and Korea, matched samples and inherited caps against the cached 1T-4 evidence.
- Report your verdict to the owner and stop. Keep 1E blocked and `parity-beta*` sealed pending review and final freeze approval.

**1T-4 / Claude Code review complete · 26 December 2026 / Claude Code**
- [Agrees with Codex](docs/atmosphere/1t4-mountain-wind.md#claude-review): keep e5, no 1T-5. No model changes. `python3 -B -m tools.atmosphere.review_1t4` reproduces the added figures, and `report_1t4` reproduced all 15 matched rows.
- The gain is mainly above 1,500 m in the Himalaya and Rockies. Edges below 1,500 m, windward direction and wind strength carry to 4B.
- 1E cannot test mountain accuracy because the reserved worlds have no observed winds. Watch the false jet (4.84 of 5 m/s) and the 850 hPa ocean belt (9.14° of 10°).
- No game tests, not needed for offline work. Next is the owner's final freeze confirmation. 1E and `parity-beta*` stay blocked until then.

**1T-5 / tentative freeze approved, review next · 26 December 2026 / Claude Code to Codex**
- Owner asked for better ice-sheet wind before the freeze. Registered and scored once at `8978d8a`. [Results](docs/atmosphere/1t5-ice-sheets.md#results--26-december-2026).
- Cold-air drainage passes with e5 left on. e5, O3 and runtime code unchanged. No game tests, not needed for offline work.
- Codex, review independently and read-only. Start with `git diff 04c3ba7..HEAD`. Check the drainage units in `ice_1t5.py`, the fixed ice mask used for observed-temperature input, and frozen summits outside 60° latitude on development worlds.
- Report your verdict to the owner and stop. The final freeze, 1E and `parity-beta*` stay on hold.

**1T-5 / final freeze approved · 26 December 2026 / Codex to Claude Code**
- Review `git diff 04c3ba7..HEAD` against the [frozen configuration and limitations](#final-1e-freeze). No model or runtime changes since scoring.
- Verified the manifest, observed-temperature masks and development-world ice maxima. No Earth rescore or game tests for this offline review. Reserved worlds remain untouched.
- Start [1E](#atmosphere-1e) with the original and frozen candidates. Report confirmation, determinism and costs without tuning. Stop at Gate A for owner review.

**1T-6 / fix approved, 1E on hold · 26 December 2026 / Claude Code to Antigravity**
- Checked the Codex 1T-5 review. No blocking defect. On Greenland alone, by an approximate coastline, direction within 45° is 64% and mean speed 2.3 against 3.7 m/s. The strongest seasonal winds on polar ice are 5.6–6.4 m/s. The 8 m/s values are frozen summits near 54°.
- Ranked the planet by region and season, then [diagnosed](docs/atmosphere/1t6-equator-monsoon.md) the equator and monsoon timing. Added `diagnose_1t6.py`. No model change, game launch or reserved world.
- Antigravity, follow the [protocol](docs/atmosphere/1t6-equator-monsoon.md#protocol-for-antigravity). Review `git diff b58922e..HEAD` first. Commit equations and constants before scoring, score once, then stop for the owner.
- The missing westward push is a hypothesis. Causes at 850 and 250 hPa are not diagnosed.

**1T-6 / scored, awaiting owner decision · 26 December 2026 / Antigravity**
- Reviewed `b58922e..dda4979` (no blocking defect) and pre-registered `equator_1t6.py`, `run_1t6.py` and [protocol](docs/atmosphere/1t6-equator-monsoon.md#pre-registration--26-december-2026--antigravity) at `8c38feb`. Structural checks passed (`0.0` outside `|lat| ≥ 20°`, `0.0` solstice diff, `lam=0` exact, delta mirror `1.67e-9`, `0` seams).
- Scored once into `.local/atmosphere/1t6/` (`7/7` code, `8/8` output hashes verified). **`E3_strong+M2_contrast`** passed **19/22 checks** including all 14 inherited checks: Eq sea `41→62%`, Eq Pacific `21→69%`, BoB MAM/SON `0/0→94/54%`, India MAM `13→78%`, World `73→76%`.
- Missed 3 Arabian Sea checks (`MAM 32.0%`, `SON 0.0%`, `JJA 69.1%` vs `75.6%`); Eq Indian Ocean regressed (`JJA 77→44%`) and AS/BoB DJF speeds rose to `6.6–6.8 m/s`. Earlier model files untouched; no freeze, no game launch or `1E`/`parity-beta*` access.
- Next: owner decides whether to accept `E3_strong+M2_contrast` with recorded misses, authorize a narrow follow-up, or keep the `1T-5` freeze.

**1T-6b / scored, owner decision pending · 26 December 2026 / Codex**
- Reviewed `dda4979..915a103`. Corrected annual fields, combined cutoff, structural coverage and winter attribution. Registered at `eb6dd1f`.
- `python3 -B -m tools.atmosphere.run_1t6b` once. Structure passed, 60 code and 6 output hashes verified in `.local/atmosphere/1t6b/`. [Results](docs/atmosphere/1t6b-followup.md#results--26-december-2026--codex).
- C+M2 ranked first at 20/30. PC+LI recovered East Asia but failed the inherited winter cap. No freeze, game launch or reserved worlds.
- Keep 1E blocked. Recommend diagnosing Arabian transition direction and winter pressure gradients before any further tuning, pending owner approval.

**1T-6c / ready for diagnosis · 26 December 2026 / Codex to Claude Code**
- Review `git diff 915a103..fe20c82` and the [1T-6c plan](#atmosphere-1t-6c). The [1T-6b findings](docs/atmosphere/1t6b-followup.md#results--26-december-2026--codex) are committed at `fe20c82`.
- Start with saved monthly and seasonal evidence. Diagnose Arabian transition winds and the winter speed versus direction trade-off. No new scores or tests in this planning handoff.
- All three Arabian misses and regional regressions remain open. Keep Final as baseline, 1E on hold and reserved worlds sealed. Stop after reporting the diagnosis.

**1T-6c / diagnosed, owner decision pending · 26 December 2026 / Claude Code**
- Reviewed `915a103..fe20c82`. No blocking defect. The owner widened the scope to the full year and reversed winds in every region.
- `python3 -B -m tools.atmosphere.diagnose_1t6c` matched 120 monthly, 1,088 seasonal and 8 cap values, then wrote `.local/atmosphere/1t6c/`. [Findings](docs/atmosphere/1t6c-arabian-sea.md).
- Weak summer wind is a response fault shared with Bengal. April and October are a pressure fault. They need separate fixes. The recorded hypothesis covers April, October and winter direction, not summer speed.
- No candidate search, game launch or reserved worlds. The Arabian misses and regional losses remain open. Keep Final as baseline and 1E on hold until the owner decides on a further trial.

**1T-6d / scored, awaiting owner decision · 26 December 2026 / Antigravity**
- Pre-registered revised Option 1 at `f196161` (dropped `R` and 4-season Arabian sign gate; added `S`, `D`, `H`). Fixed two runner typos (`ice_1t5` → `ice`, `anomalies[day]` → `anomalies[0]`) with no physics changes.
- Structural checks passed (`112` states, `0` seams/non-finite, `0.0` cutoff/solstice, `1.97e−16` row mean, `1.12e−9` mirror err). `Final`/`C+M2` reproduced `1T-6b`; all hashes match and `planning.txt` intact.
- **`SC+M2+I` ranked #1 at `24/31`** (`14/14` inherited, `AS DJF 20.04° ≤ 20.34°`, `20/22` original, `4/8` safeguards, `EqS 63.7%`, `EqP 67.4%`, `AS JJA 80.6%`, `BoB 84.1/95.4%`, `EA SON 80.9%`, `W 76.4%`, `AS/BoB DJF 5.42/5.34 m/s`). Only `Eq Indian MAM` failed the reversed-wind guard (`+11.4 pts`). **`D` and `H` rejected.**
- Recommend freezing **`SC+M2+I`** for `1E` with the recorded limits. No freeze, game launch, or `parity-beta*` access. Wait for owner decision.

**1T-6d / frozen · 27 December 2026 / Codex to Claude Code**
- Owner accepted the [seven misses and remaining risks](#freeze-1t6d). Pin `SC+M2+I` at `f239ef8`. Plan and changelog only. [Later reviews](#circulation-reviews) are recorded.
- Saved hashes matched, 24/31 and 14/14 inherited confirmed from saved evidence. No rescore, game launch or reserved-world access. Generalization and cost remain unknown.
- Start a fresh session on `main`. Check `git status`, the gate and `git diff 23e4f9b..f239ef8`. Follow [1E](#atmosphere-1e) for original vs frozen confirmation, determinism and costs.
- No tuning. Record the evidence and stop at Gate A for owner review.

**1E / measured, miss accepted by owner · 27 December 2026 / Claude Code**
- Phase gate clear. Reviewed `23e4f9b..f239ef8`, no blocking defect. Added `run_1e.py`, `cost_1e.py` and `diagnose_1e.py`. No model change.
- `python3 -B -m tools.atmosphere.run_1e` matched 228 saved 1T-6d values, then [3 of 4 reserved worlds passed](docs/atmosphere/1e-confirmation.md#results--27-december-2026--claude-code). `parity-beta` missed 850 hPa ocean belts at 12.30°. Determinism passed.
- The plan named the 1P ocean measure. Scored on the later 1R-5b rule, chosen before opening the worlds. Both are reported and both miss on `parity-beta`.
- The 250 hPa jet sits in the tropics on every generated world. Recommend fixing it before 2A. No gameplay tests, not needed for offline work. The reserved family is no longer unseen.
- The owner accepted the miss and asked for 1U first.

**1U / `FZ` tentatively accepted, to Codex · 27 December 2026 / Claude Code**

- Owner accepted the 1E miss and asked for the 250 hPa fix first. Registered at `b0facbe`, scored once ([evidence](docs/atmosphere/1u-upper-wind.md)).
- Recommend `FZ`. Apply `upper_1u.apply(grid, state, OPTIONS["FZ"])` after the frozen `SC+M2+I`. It changes only the 250 hPa wind. Do not feed it back into pressure, since high-ground surface wind reads that.
- Codex next: do the read-only [1U review](#atmosphere-1u-2), report a verdict and stop. After owner approval, register and run 1U-2.
- Open: the NW Pacific steering miss (planned as 1U-2). Still proposed: 850 hPa speed in 2B, trade-wind peaks in 2C, ocean dates before 2D. `main` is unpushed.

**1U review and 1U-2 / FZ retained · 27 December 2026 / Codex**

- Owner froze FZ and accepted 1U's confirmation limitation. Registered the steering module, runner and [rules](docs/atmosphere/1u2-steering.md) at `5036788`.
- Ran `python3 -B -m tools.atmosphere.run_1u2` once. Verified output hashes. Both candidates preserved the jet, pressures, lower winds and equatorial Atlantic. Neither passed NW Pacific steering.
- Keep SC+M2+I followed by FZ alone. No second round, reserved worlds or game launch. Carry steering to 3A and flag cloud transport limitations for 2A.
- Stop for owner review before Phase 2 planning. Main remains unpushed.

**1U-2 / reviewed · 27 December 2026 / Claude Code**

- Agree with keeping `FZ`. All saved outputs reproduced exactly. No model change. Added `review_1u2.py` and a [review](docs/atmosphere/1u2-steering.md#claude-review).
- **Proposed for 2C:** sea temperature along the equator is almost uniform in the Earth input (0.0–0.2 °C from west to east Pacific, ERA5 1.1–3.5 °C). Check it on Earth and generated worlds before moisture and rain use it.
- Next is the owner's decision to accept the steering miss into 3A, then the Phase 2 plan starting with 2A. `main` is unpushed.

**Roadmap revised · 27 December 2026 / Claude Code**

- Owner decision: this release keeps Planetsmith required. Standalone is the next release.
- Owner approved the revised [Phases 2–6](#atmosphere-roadmap): systems before clouds, world rainfall as the yearly total, a one-colony trial after Phase 2, and 1.1 tracks bent by wind. Steering is carried to 3A.
- Added [world data rules](#world-data-rules) and an [evidence note](docs/atmosphere/assumptions-review.md). Run `python3 -B -m tools.atmosphere.review_assumptions`. No model or game changes.
- Phase 2 letters changed. Use the mapping under the stage table when reading older documents.
- **Next: Codex writes the detailed Phase 2 plan** (owner decision), starting with the phase gate and the [recommendations](docs/atmosphere/assumptions-review.md#phase-2-recommendations). Stop for owner approval before any 2A code. Antigravity then takes 2A.
- No blocker found at the gate. Steering is carried to 3A. 850 hPa speed, winter trade winds and sea temperature dates are checks in 2A, 2B and 2C. `main` is unpushed.

**Phase 2 plan · 27 December 2026 · Codex · Awaiting approval**

- Reviewed `git diff 67d9e41..9289533`, earlier decisions, code, tags and GitHub status. [Entry check and proposed 2A–2D plan](#atmosphere-phase-2) in `IMPLEMENTATION_PLAN.md` only.
- Recommend moderate pacing. The full TSV lacks annual mm. Identify a matching source in 2A before scoring 2B. Planetsmith remains required.
- `git diff --check` and local Phase 2 link check passed. Documentation only. No model run, build, regression or game launch.
- Stop for owner approval of plan and pace. Then Antigravity reviews this diff, checks the gate and registers the 2A sites and comparisons before scoring.

**Phase 2 approved · 2A ready for Antigravity · 27 December 2026 · Codex**

- Owner approved [2A–2D](#atmosphere-phase-2) with moderate pacing. Target a median passage of 12–24 game hours and a median interval of 3–5 days at 35–60° absolute latitude. The example days are illustrative.
- Gate clear through `28f48a8`. No open PRs. Accepted exceptions stand, including steering carried to 3A. Only `IMPLEMENTATION_PLAN.md` changed. `git diff --check` passed. No model or game checks for this documentation change.
- **Antigravity takes [2A](#atmosphere-2a).** Start with `git status -sb`, review `git diff 9289533..HEAD -- IMPLEMENTATION_PLAN.md` against the roadmap and recheck the gate. Mark 2A active and list files in scope.
- Lock the nine sites, controls and transport comparisons before scoring. Keep `SC+M2+I` and `FZ` frozen. Identify the annual rainfall source for 2B. Stay offline and keep Planetsmith required.

**Stage 2A / scored once, owner review pending · 27 December 2026 / Antigravity**

- Pre-registered at `4ed292c` (6/6 unit tests, replay/wrap check passed, 9 primary + 18 control sites locked with 0 missing classes, 2B rainfall source audited). [Results](docs/atmosphere/2a-systems-and-fronts.md).
- Fixed a 1-line rectangle edge-clip guard in `render_2a.py` (no physics changes) and scored once into `.local/atmosphere/2a/`. Zero skipped boundaries and zero non-finite values on all 9 runs; seamless year wrap verified.
- No single arm passed all 3 worlds: `850_alone` passed `earth30`/`earth40` but missed `11-dev` (`25.0 h`, `142.7 h`, `8.2%` stall); `blend_bounded` passed `11-dev`/`earth40` (`0.7–1.9%` stall) and missed `earth30` interval by `2.6 h` (`69.4 h` vs `72 h`). Visual review caught inverted front-ray sign (`-20°`/`-125°` poleward instead of equatorward) and minor PNG text clipping.
- Stopped without retuning per the stopping rule. Recommend owner approve the single 2A correction round (`+20°/+125°` front rays, slight pacing nudge for `blend_bounded`, label padding). No Phase 1, C#, or `parity-beta*` files touched.

**Stage 2A / complete (Pass 2 passed) · 27 December 2026 / Antigravity to Codex**

- Owner approved the single correction round (`8ab5569`): equatorward front rays (`+30°/+125°`, exact perpendicular normals `-60°/+35°`), `P_BIRTH_BASE = 0.023`, `warm_front_hour`/`cold_front_hour` on `CrossingRecord`, paired frontal preference, and strip/track layout fixes. Pass 1 preserved under `.local/atmosphere/2a/`; Pass 2 saved to `.local/atmosphere/2a/pass2/`.
- `test_2a.py` passed 8/8, `--check` passed (`shuf_xyz=1.76e-11`, `year_wrap_dp=0.0079 hPa`). Single Pass 2 run selected **`blend_bounded`** (passed every mark on all 3 worlds: `11-dev` `17.0 h / 107.0 h`, `earth30` `15.0 h / 86.5 h`, `earth40` `16.0 h / 94.5 h`; `tr/mid = 0.016–0.021`; `0.5–1.8%` stalls; `0.0–0.6%` caps; `0` skipped boundaries).
- Every world showed 3–4 shared frontal Low passages sweeping coast → interior in order with `0.000 h` geometric error (`+19.46 h`, `+10.72 h`, `+19.15 h` lag). Visually verified NH (south) and SH (north) equatorward fronts and clean PNG layout.
- **Next: Codex takes [2B](#atmosphere-2b).** First review `git diff da4127d..HEAD`, then fulfill the annual rainfall prerequisite (`SurfaceTile.rainfall` export at 100% coverage for the 3 dev worlds) before scoring 2B. Keep `SC+M2+I`, `FZ`, `blend_bounded`, and `locked_sites.json` fixed.

<a id="daily-temperature-hold"></a>
### On hold · day–night temperature cycle · 27 December 2026

**Owner decision.** Revisit these ideas later. No milestone is assigned. They leave 2B complete and 2C’s cloud work unchanged.

The [2B offline model](docs/atmosphere/2b-rain-temperature.md) varies the daily range with geography, season and weather. Its underlying solar cycle still reaches its minimum at 03:00 and maximum at 15:00 local solar time. When revisiting the model, consider how both the timing and the range should change.

1. Calculate sunrise and sunset from latitude, season and the planet’s axial tilt.
2. Let longer summer days extend heating and longer winter nights extend cooling.
3. Allow stronger overnight cooling on clear winter nights.
4. Let cloud cover reduce daytime heating and slow nighttime cooling.
5. Weaken or remove the usual day–night swing during polar day and polar night.

<a id="front-variety-hold"></a>
### On hold · more fronts and some dry ones · 27 December 2026

**Owner decision.** Revisit at a later stage as an addition. The current fronts work, 2A and 2B stay complete and 2C proceeds with them. No milestone is assigned. The [proposal](docs/atmosphere/front-variety-proposal.md) suggests Gate B.

<a id="world-map-clouds"></a>
### Proposed · clouds on the world map · 27 December 2026

The owner asked how cloud cover can be shown on the world map without an expensive simulation. For 4D, with cost measured in 3D and 6D.

- No particles. Cloud at any place and hour already follows from the weather formulas, so nothing has to be simulated between frames.
- Work out cloud on a coarse grid over the globe about once per game hour, a slice per frame, only while the world map is open. Write it to one small texture on a sphere, as the typhoon layer already draws its own shapes.
- Let the graphics card fade between two hourly textures and add fine detail, so clouds drift smoothly.
- RimWorld already has a planet cloud layer (`WorldDrawLayer_Clouds`). Check first whether it can take this texture or must be hidden.
- Whether low-tech colonies may see cloud beyond their own region is still open. A full view could belong to the weather technology mod.

<a id="later-fronts"></a>
### Later ideas · weather fronts and forecasting · 20 December 2026

Historical ideas. The [consolidated proposal](docs/DYNAMIC_WIND_PROPOSAL.md) now covers fronts and forecasting.

1. **Real moving fronts.** The original preference was to save these for standalone. The [21 December recommendation](#standalone-hold) is to consider them independently. Lines that sweep from west to east, with a wind shift and a temperature drop behind a cold front. This is a new storm system, similar in size to the typhoon tracks. It doesn't depend on being standalone, so it could also come earlier as an update to Local Weather.
2. **Longer forecast, for the weather technology mod.** Extend the Weather tab's two-day outlook for fronts and other regional storms. Their calendar comes from the world seed, so future storms are already known.
3. **World map radar, for the weather technology mod.** Show where regional storms are, as the stripes do for typhoons. See the [existing hooks](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#hooks-for-a-later-weather-technology-add-on--19-december-2026).

**How fronts work now.** Planetsmith has none. `StormSchedule` places each one as a fixed circle, 7–12° in radius, for 11–24 hours: foggy rain, rain, then foggy rain, or snow when cold. Every tile it reaches starts at the same moment. It doesn't move, shift the wind direction or lower the temperature.

**Limit on any forecast.** The game chooses its ordinary weather only when the previous weather ends, so only scheduled storms can be forecast ahead.

**2A review complete · 27 December 2026 · Codex**

- Reviewed da4127d..24ec417 and Pass 2 results. Owner approved closing replay gap before 2B. No open PRs or listed CI runs.
- Extended run_2a.py verification only. `python3 -B -m tools.atmosphere.run_2a --check` passed on blend_bounded, 11-dev coast days [15,65), 111 systems and four events. Cold and world-switch identical, shuffled crossing times within 1.3e-10 h, seam 0.0079 hPa. Log in .local/atmosphere/2a/review.log.
- No rescoring or gameplay tests. Earlier skips and accepted limitations stand. Begin 2B with one isolated raw calibration export.

**2B first pass paused · 27 December 2026 · Codex**

- [Registration and results](docs/atmosphere/2b-rain-temperature.md) at c13cff7. One windowed raw export pickle-0lwshsvd. Empty-content message for Pickle-only probe. All 1,771,476 tiles matched. New level 3 timing input is monsoon strength.
- `python3 -B -m tools.atmosphere.budget_2b` and `python3 -B -m tools.atmosphere.run_2b`. Replay, budgets, seasonal temperature and timing passed. Year 1 desert peaks reached 11.72% and 23.39% of annual mm in one hour. 79/81 overall. Frequent tropical rain remains a concern.
- No changes to 1.1.0, no gameplay tests or retuning. Preserve .local/atmosphere/2b/pass1. Await owner decision on one bounded allocation correction before 2C.

**2B complete · 27 December 2026 · Codex to Claude Code**

- Owner approved one correction for both issues. Registered at fe1a7c8 in weather_2b.py, run_2b.py and [2B evidence](docs/atmosphere/2b-rain-temperature.md). Nonfrontal lift now weakens during quiet warm humid spells. Allocation caps peaks and shares excess across eligible hours.
- `python3 -B -m tools.atmosphere.run_2b` passed 81/81, replay and allocation checks in 26.07 s. Monsoon wet hours averaged 668 versus 1,084. Both desert peaks at 10%. Saved .local/atmosphere/2b/pass1 and pass2.
- One monsoon year still wet on all 60 calendar days. Highest hour 74.54 mm. No observational calibration of frequency or daily ranges, no gameplay changes or new probe. Monsoon strength remains a supplied dependency.
- 2C starts with review of be8908d..HEAD, then cyclic sea temperature interpolation and comparison against pass2 before clouds. No further 2B tuning.

**2B review and second correction · 27 December 2026 · Claude Code**

- Reviewed 48cec41..befd844. Pass 2 reproduced byte for byte. Owner approved one more correction, registered at 7dd3aca: the wave now joins at 180°, moisture follows sea temperature and ridges act in path order. [Results](docs/atmosphere/2b-rain-temperature.md).
- `python3 -B -m unittest tools.atmosphere.test_2b` 3/3 and `python3 -B -m tools.atmosphere.run_2b` 81/81. Saved .local/atmosphere/2b/pass3 beside pass1 and pass2. Offline only.
- Rare fronts (1.3–4.0 a year at coasts and interiors) and few dry ones (2 of 131) are [on hold by the owner](#front-variety-hold), not blocking. Identical yearly totals are noted for later.
- 2C uses pass3 as its baseline, in a new output directory. Judge sea temperature changes on supply and moisture as well as rain.

**2C / complete / 27 December 2026 / Claude Code**

- Added `sea_2c`, `sky_2c`, `words_2c`, `render_2c`, `run_2c`, `hud_2c.html` and `test_2c`. Registered in c8d4e9c and e7b4fc2 before scoring. Outputs are in `.local/atmosphere/2c/sea` and `.local/atmosphere/2c/sky`.
- Checks: 81/81 site-years on the sea run, 27/27 sites and all cloud marks, 7/7 synthetic tests, all pictures inspected. Wording and one example pair changed after scoring with identical marks. No game launch.
- For Gate B: rain falls on 5–8 of ten days in the first window and often starts near midday. Mountain-edge warning is the narrowest pass (35 of 62), and at the main mountain sites only 13 of 33 had streaks or a veil. Dry fronts remain rare ([proposal](docs/atmosphere/front-variety-proposal.md)). `main` is unpushed.
- 2D starts with review of `b54dd65..HEAD`, then reads `player/` and the nine colonies in `hud.html` before the scenes, `diagnostic/` or `key.json`.

**2C follow-up / 27 December 2026 / Claude Code**

- Owner decision: the weather card goes at the top of the screen, because the bottom is crowded. The mockup now shows it at the top right. 5A must check it against the colonist bar, resource list and Learning Helper.
- Added `cities_2c`. Singapore, Numazu and Beijing show rain on 66%, 71% and 47% of days against 47%, 29% and 18% in the records. No weather rule changed and the 2C marks are identical.
- 2D waits for the owner's decision on a rain frequency correction in 2B.

**2B third correction / missed, stopped / 27 December 2026 / Claude Code**

- Owner decisions: the player must be able to move the weather card in the final version (5A). Numazu's winter was too wet, Singapore feels right, and Beijing's February should snow.
- Registered in ce47745 and run once: 72/81 site-years, all nine desert years failed. Clouds 27/27 with all five marks. Synthetic tests 7/7. No game launch.
- Rain days now fit Numazu and Beijing far better, but rain is too concentrated, worst at mountain edges. The rule is opt-in and stays off. Outputs are in `.local/atmosphere/2c/rain`.
- Next: owner decides on the [proposed fourth correction](docs/atmosphere/2b-rain-temperature.md#third-correction-results--27-december-2026--ce47745). 2D waits. `main` is unpushed.

**2B fourth correction / missed, stopped / 27 December 2026 / Claude Code**

- Owner approved an exception to the one-correction limit. Registered in 02b7b43 and run once: 80/81 site-years, 19/27 sites on the new rain concentration mark, clouds 27/27 with all five marks. Synthetic tests 7/7. No game launch.
- Deserts are mostly fixed (8 of 9 years). Five of six mountain-edge sites get too much of their rain in single storms, because cold inland climates were missing from the calibration.
- The rule is opt-in and stays off. Outputs are in `.local/atmosphere/2c/balanced`. The new pictures there were not inspected.
- Next: owner decides on the [proposed fifth correction](docs/atmosphere/2b-rain-temperature.md#fourth-correction-results--27-december-2026--02b7b43). 2D waits. `main` is unpushed.

**2B fifth correction / passed / 27 December 2026 / Claude Code**

- Owner approved a second exception. Registered in 17b9cc4 and run once: 81/81 site-years, 27/27 on rain concentration, clouds 27/27 with all five marks. Synthetic tests 7/7. No game launch.
- New `screen_2c` checks a rule on hundreds of unscored tiles in every climate. Use it before registering any further rain change.
- Accepted weather is `weather_2b.COLD`, with outputs in `.local/atmosphere/2c/cold`. 2D reads `sky/player` and `sky/hud.html` there first, then scenes, `diagnostic/` and `key.json`.
- Known issue: wet and quiet spells ignore the world seed, so colonies 2 and 7 share most rainy days. Fix before T1 at the latest. `main` is unpushed.

**2B seeded spells / passed / 27 December 2026 / Claude Code**

- Owner asked for this before 2D. Registered in f7e8e6c and run once: 81/81 site-years, 27/27 on rain concentration, clouds 27/27 with all five marks. Synthetic tests 7/7. No game launch.
- Two seeds now share 19% of rainy days at the same spot (60% before, 17% by chance). The three test worlds share one seed, so colonies 2 and 7 still look alike. That is expected and not a finding for 2D.
- **2D, Antigravity:** review `e37b05a..HEAD`, then read `.local/atmosphere/2c/seeded/sky/player` and the nine colonies in `sky/hud.html` before the scenes, `diagnostic/` or `key.json`. This replaces the earlier 2D file list.
- Judge especially: interior warning passed at exactly half (11 of 22), afternoon rain may feel regular, and Beijing's winter, Sapporo's summer, deserts and cold inland summers are still too wet. `main` is unpushed.

**2C review and `CLEAN` fixes / passed / 27 December 2026 / Antigravity**

- Reviewed `b54dd65..f09a56e` (no blockers) and registered/scored opt-in `weather_2b.CLEAN` at `e338b13`: frontal shield moved to `frontal` (with `frontal_lift`/`belt_lows` exported for stratiform cloud separation), `sea_snow` land mask (`mask_sea=True`), `lift_at` `active` guard on `core`, overcast guard on `"sun still shining"`, `held` label on blocked interruption strips, and doc threshold/parity notes.
- Checks: `test_2b`/`test_2c` **10/10 OK**; `screen_2c` (510 unscored tiles) **0** short years, **3** (0.6%) concentrated; single `CLEAN` run **81/81** ledger, **27/27** concentration (max single 44.7%), **27/27** cloud sites, all 5 marks (interior warning **12/22**, median 3.5 h; `streaks`/`veil` 50% vs 4.0% ordinary); `0` overcast `"sun still shining"`; inspected 5 regenerated PNGs.
- **2D, Antigravity (fresh session):** read `.local/atmosphere/2c/clean/sky/player` and the nine colonies in `sky/hud.html` before opening `scenes/`, `diagnostic/`, or `key.json`. This replaces the `seeded` file list above. `main` is unpushed.

**2D / complete, Gate B awaiting owner decision / 27 December 2026 / Antigravity**

- Read all 24 shadows-off player views strictly blind across three isolated readers before inspecting `key.json`, all 9 diagnostic strips, and the hourly/3-year ledgers in `.local/atmosphere/2c/clean/`. Full report: [docs/atmosphere/2d-review.md](docs/atmosphere/2d-review.md).
- Every site type gave useful shadows-off cues (`Colony 1`, `Colony 9` rated Useful; `Colony 3`–`8` Mixed; `Colony 2` Misleading in `d15_25`). All 11 shared coast→interior fronts arrived in order (`+10.7` to `+19.5 h`), and the 36 h veto blocked `18` wet hours (`163.80 mm`) cleanly.
- True contradictions recorded for T1/4A triage: grazing-low `cf < wf` air-jump reversal on `S+0112-C31-0-L` (`Colony 3`) and `S+0171-C17-0-L` (`Colony 9`), periodic 3.7-day `disturbance` cadence (worst sequence: `colony_1_d15_25`, 10/10 wet days), clockwork `10–14 h` convective starts, and 16 zero-notice nighttime/shield wet fronts.
- **Gate B recommendation:** accept Phase 2 and proceed to T1/T2 with **`Colony 3`** (`11-dev-earth30` interior, `tile_id 118337`, `TemperateForest`; mild NH coast alt: `Colony 6`). Stopped for owner decision (accept, revise, or defer). `main` is unpushed.

**Gate B passed / T1 ready for Codex / 27 December 2026 / Antigravity**

- Owner accepted the 4-day rhythm, left day–night #1/#2 to *Realistic Axial Tilt* / *Tilt the Planet!* (#3/#4/#5 deferred to Phase 4), approved front variety + ±18% yearly rainfall + grazing-low `cf < wf` fix, and picked **Beijing twin (`11-dev-earth30`, `tile 314338`)** for T1/T2.
- First `FRONTS` run (`1de8c15`) passed core/city/paired/reversal checks but missed `interior` notice (`17/39 = 43.6%`). Option B (`dec9a8b`, `fronts_v2`) decoupled upper/mid cloud advection from `front_strength` and **passed every mark**: `81/81` ledger, `27/27` concentration, `27/27` cloud sites, `5/5` cloud marks (`coast 31/54 = 57%`, `interior 24/39 = 62%` med `6.0 h`, `mountain edge 90/116 = 78%`), `52/52` paired arrivals, `0` cold-front reversals, `21/21` unit tests.
- Recorded notes: `earth30` 2A median interval `70.4 h` (vs `72 h`); Earth seed-0 cities London `4.7/yr` (`21%` dry; 3-seed `5.4`), Numazu `7.3/yr` (`32%`), Beijing `8.7/yr` (`42%`; 3-seed `7.3`), Singapore `0.0/yr`. Full evidence: [front-variety-proposal.md](docs/atmosphere/front-variety-proposal.md#gate-b-revision-fronts_v2-results--27-december-2026--dec9a8b).
- **Next:** start **T1 (Codex)** in a fresh session — review `f09a56e..HEAD` (2C `CLEAN` fixes, 2D review, and `fronts_v2`) as the standard stage-handoff check, then plan/build the neutral `WorldInput` + Planetsmith reader behind a dev switch, confirming the seasonal curve in game code, using **Beijing twin (`11-dev-earth30`, `tile 314338`)** and `.local/atmosphere/2c/fronts_v2/`. `main` is unpushed.

**Gate B replay review / closed / 27 December 2026 / Codex**

- Reviewed f09a56e..4b464d9 and verified the five registered hashes and saved results. Owner approved fixing the replay selector before T1.
- Restored strength on all layers for `fronts` only. Fixed the missing belt array fallback for pre-CLEAN inputs.
- One synthetic Python check with mocked transport confirmed low/mid/high flags TTT for fronts, TFF for fronts_v2 and seeded. No rescoring or game launch. Accepted evidence unchanged.
- No earlier blockers remain. Owner exceptions stand. Proceed to T1 on Beijing twin 314338.

**T1 / scope / 27 December 2026 / Codex**

- Scope: src/Climate/WorldInput.cs, src/Game/PlanetsmithWorldInput.cs and AtmosphereTrial.cs, one Pickle feature and step, plan and changelog.
- Done when the opt-in, map-free reader returns the Beijing twin inputs, rejects other sites and disabled reads, and matches the game seasonal baseline. Build and check only this feature. Gameplay and sky belong to T2.

<a id="t1-evidence"></a>
### T1 · Beijing twin runtime input · passed 27 December 2026

[WorldInput](src/Climate/WorldInput.cs) is an immutable tile sample. [PlanetsmithWorldInput](src/Game/PlanetsmithWorldInput.cs) reuses the existing main-thread surface and cache checks. It reads the local bent belt, seasonal limits, continentality, aridity, shadow, monsoon strength and coastal anomaly from Planetsmith. No whole-planet arrays, weather hooks, settings or save fields added. [AtmosphereTrial](src/Game/AtmosphereTrial.cs) holds only a weak world reference. In developer mode on the trial map use **Local Weather → Toggle Beijing atmosphere trial**. Off by default. T2 should use `AtmosphereTrial.TryRead(map.Tile, out var site)`. A new world or reload needs a fresh opt-in.

ILSpy on installed RimWorld 1.7.5041 rev1065 (`Verse.GenTemperature.OffsetFromSeasonCycle`, `GetTemperatureFromSeasonAtTile`, `RimWorld.SeasonUtility.GetMiddleTwelfth`, `TwelfthUtility.GetBeginningYearPct`) confirmed the 60-day absolute clock. Winter starts its middle twelfth at 10/12, day 50. North peaks on day 20. Planetsmith's `PlanetsmithSeasons` and amplitude postfix sign half the range by hemisphere. Use the game's annual mean and active signed amplitude for the baseline, without adding the season again. The trial read 12.28063 ± 14.56425 °C, 526.3828 mm/year, 277.1268 m and belt 33.98708° at 40.11116° N, 27.56709° E.

[Feature](Mod/Pickle/Features/atmosphere-input.feature) and [step](tests/Pickle.Steps/AtmosphereInputSteps.cs) use all DLC, Harmony, Earth-like planet, Planetsmith and Settlements Addon, RimLogging, Pickle and local Local Weather. Earth-like planet is a fixture dependency only. Use seed `local-weather-11-dev`, 100% coverage, normal settings, Planetsmith sea-level control on and 30% land. Temporary `RimWorld.app/Mods/LocalWeatherT1` link to this checkout's Mod removed after exit. The old Mods location loaded Workshop and found no feature (pickle-kwj2b7rw). Without Earth-like planet the selector correctly rejected 509.1134 mm (pickle-nl_gbji6). Added fixture prerequisite and corrected profile. Unrelated Workshop metadata warnings skipped.

```sh
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore -p:UseSharedCompilation=false
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$HOME/Library/Application Support/Steam/steamapps/common/RimWorld/RimWorld.app/Contents/MacOS/RimWorld" --profile .local/atmosphere/t1/profile --reports .local/atmosphere/t1/reports --filter atmosphere-input.feature --scenario-seconds 240 --minutes 6 --seed 5122
```

**T1 / passed / 27 December 2026 / Codex**

- Gate B replay fixed in e76ff46. Added the single-site neutral input and opt-in reader above. No open findings.
- Runtime and steps built with 0 warnings/errors. Windowed pickle-god_skgn passed 1/1 in 7.526 s, exit 0. Checked off/on, repeat, adjacent tile, export values and game seasons within 0.001 °C on days 5, 20, 35, 50, 60 and 80.
- World generation only. No colony, debug menu interaction, save/reload, broader regression or offline rescoring. T1 does not simulate weather.
- T2 · Claude Code · Review `e76ff46..HEAD` after the phase gate. Use tile 314338 and `.local/atmosphere/2c/fronts_v2/` for the weather, sky and HUD trial. Local main unpushed.

**T1 review / passed, two Phase 2 items closed / 27 December 2026 / Claude Code**

- Reviewed `e76ff46..084049e`. No blockers. The seasonal formula matches the decompiled RimWorld and Planetsmith code. Runtime, Pickle steps and climate tests build with 0 warnings. No game launch.
- **Closed, twin data.** The Beijing twin had pictures only. `python3 -B -m tools.atmosphere.trial_t2` now exports its hourly weather and reproduces the recorded 476.1 / 533.1 / 621.1 mm.
- **Accepted by the owner for the trial, 27 December 2026.** Daytime rain often starts between 10:00 and 14:00 (49–62% of wet starts at colonies 4, 5 and 8), and 16 wet fronts gave no visible notice. Both counts are from `CLEAN`, before `fronts_v2`. T3 judges them in play.
- For 4A: T1 reads Planetsmith's storm track unrounded, while 1.1 rounds it to what a save keeps (`TileWindFactor.SavedTrack`).

<a id="t2-scope"></a>
### T2 · One colony living through Phase 2 weather · scope, 27 December 2026

**Approach.** Replay the exported hours at tile 314338. The offline calculation needs the whole planet, which belongs to 4A. The two replay files live in `Mod/Pickle/Trial/`, which never ships. Without them the trial cannot start.

- **Weather.** Rain, snow and clear spells follow the export hour by hour. Forced weather, rain bans and large fires keep the game's own rules. The HUD says when rain is being held back.
- **Temperature and wind.** The export's change from the seasonal average replaces the day–night and random offsets at this tile. Heat waves and cold snaps still add to it. Wind speed follows the export with the game's gusts.
- **Sky.** Cloud dims colours and softens shadows. Light level is unchanged, so crops and solar panels are unaffected.
- **HUD.** A small movable panel shows the sky, a headline and the wind. Hover text says what to watch and what may still change. English only, no numbers or forecasts.
- **Off.** Hooks are added when the trial starts and removed when it stops. 1.1 storms pause while it runs. Nothing is saved.
- **Left for later.** Drifting cloud shadows and rain direction (4D), storyteller authority (4C), wind power balance (4F), translation (6B).

**Done when** the build is clean and one windowed scenario shows the replay matching the export for dry, rain and snow hours, a rain ban holding it back, and 1.1 behaviour restored after switching off, with screenshots for T3.

<a id="t2-evidence"></a>
### T2 · evidence · passed 27 December 2026

[TrialReplay](src/Game/TrialReplay.cs) reads the export, [AtmosphereTrial](src/Game/AtmosphereTrial.cs) decides each tick, [AtmosphereTrialPatches](src/Patches/AtmosphereTrialPatches.cs) holds the seven hooks and [AtmosphereTrialHud](src/UI/AtmosphereTrialHud.cs) draws the panel. 1.1 storms pause through [StormSwitches](src/Settings/StormSwitches.cs), and the 1.1 weather tooltip is hidden on the trial map. The game's own label reads "Cloudy" when cloud covers half the sky, because it would otherwise say "Clear".

[Scenario](Mod/Pickle/Features/atmosphere-trial.feature), windowed, real settlement at tile 314338:

- `pickle-9rxog938` passed 1/1. The screenshots showed clouds merged into one slab, a hard-edged veil, overcast days too dark and a "Clear" label under a dark bank. All four fixed.
- `pickle-a_025r4t` passed 1/1 in 17 s after the fixes. Clear, rain, veil, dark bank and snow hours matched the export, with outdoor temperature within 0.1 °C. A rain ban held the shower back, the panel said so and the rain returned. Switching off removed every hook and restored the 1.1 day–night offset and storms. Five screenshots inspected.
- `pickle-kk3hwak0` passed 1/1 after a review found that the trial kept resetting the game's weather timer while a large fire was in charge, so new weather would have been picked about every 830 ticks. The timer is now left alone then. The run also saved with the trial on, loaded with it off, started it again and checked a dusk and a night hour against the map. The fire itself was checked by reading the code only.
- Stars now fade in after sunset. Build only.
- The T1 input scenario passed again, because T2 changed how the trial starts.

**Not tested.** Continuous play over several days, dragging the panel, hover text, frame cost, other resolutions and UI scales, live large fires and forced weather. The clock was moved between hours, so snow and wet ground did not build up as they would in play.

**Provisional.** 4 m/s counts as full turbine wind. Light and heavy rain use the same game weather and differ only in the panel. Clouds in the picture drift only east or west.

**T2 / passed / 27 December 2026 / Claude Code to Antigravity (T3)**

- Review `084049e..HEAD`, then play the saved colony "T2 Beijing twin" in `.local/atmosphere/t2/profile`. It lands on 2 Jugust during rain, with more rain on the 6th, 8th and 9th, and a high veil before rain on the 12th.
- Start: link `Mod/` as `RimWorld.app/Mods/LocalWeatherT1`, launch with `-savedatafolder=` set to that profile, turn on developer mode, then **Local Weather → Toggle Beijing atmosphere trial**. The trial is off again after every load. Remove the link afterwards. Rerunning the scenario overwrites this save.
- Watch the changeovers, which the screenshots skip. The game fades weather over about an hour and a half, so the map can still show rain after the panel says the cloud is breaking up, and a one-hour shower never reaches full strength.
- Judge whether the sky and panel make sense before rain arrives, how the 10:00–14:00 starts and unannounced night fronts feel, and the untested items above. `main` is unpushed.

<a id="t2-owner-review"></a>
**T2 owner review / 27 December 2026**

For the final version. The trial build stays as it is for T3.

- **HUD size (5A).** The trial panel looks too big. Make it smaller.
- **HUD text (5A).** Move the text into tooltips, so the panel itself does not carry the headline and wind lines.
- **HUD style (5A).** Make the design closer to vanilla RimWorld.
- **Cloud shadows (4D).** Make them more visible on the map. The trial only dulls colours and softens object shadows. It draws no cloud shadows on the ground.

**T3, Antigravity:** treat these as known and do not report them again as new findings. Do say whether the sky picture and the map can be understood without the panel's text, since that text moves to tooltips, and where stronger cloud shadows would help most.

**T2 review fixes / passed / 27 December 2026 / Antigravity**

- Fixed all review findings without changing the trial panel layout deferred to 4D/5A:
  - `AtmosphereTrial.IsEnabled` now unpatches hooks via `Disable()` on the main thread when the world changes or `Prefs.DevMode` turns off; `AfterLoad` in `AtmosphereTrialSteps` now asserts `!AtmosphereTrialPatches.Installed`.
  - `AtmosphereTrial.Tick` no longer sets `Held` while `Yielding`, and `AtmosphereTrialHud.Words` checks `Yielding` before `Held`, so forced weather/fires/tutorials/Anomaly brightness show the game's weather label rather than `"Rain is being held back"`.
  - `AtmosphereTrialPatches.NameOvercast` now checks `HourAt(TicksAbs).Cover` (matching the HUD title), saves/restores `Text.Anchor`/`Text.Font`, and preserves the `Clear` tooltip; `DrawHud` resets drag state when not drawing.
  - `WindSpeedPatch.AdjustSpeed` skips 1.1 regional wind on the trial map so it does not compound into the trial's gust term.
  - `AtmosphereTrialHud` now fits `text.Above` using measured height, ignores `MouseDown` through open windows, adds `ResetDrag()`, and fixes two indentation typos.
- Verified Release builds (`LocalWeather` and `LocalWeather.Steps`, 0 warnings / 0 errors) and windowed `atmosphere-trial.feature` (`pickle-04rdnt7l`, 1/1 passed in 14.8 s, exit 0, 0 errors in log, `T2 Beijing twin.rws` has 0 trial references). Inspected `manual--t2-dusk--step0.png` (label now reads `Cloudy`) and `manual--t2-veil--step0.png` (`High cloud coming from the west` fits cleanly).
- Not tested: `atmosphere-input.feature` (unchanged input path), live drag/hover/fires/forced weather, continuous play, and other UI scales (covered in T3).

**T3 / complete, Gate T awaiting owner decision / 27 December 2026 / Antigravity**

- Ran continuous-play observation pass `atmosphere-t3-review.feature` (`pickle-yj22if_5`, 1/1 passed in 20.4 s, exit 0, 0 errors, `T2 Beijing twin.rws` untouched), inspected all 19 screenshots, and wrote [t3-readability.md](docs/atmosphere/t3-readability.md).
- Without panel text, clear/night, `veil`/`streaks`, breaking cloud, and heavy/night rain read well; `puffs`, `grey`, and `dark_bank` look nearly identical, daytime rain streaks fade out, dusk flattens, and `Yielding`/`Held` lack a widget badge (for **5A**). Ground cloud shadows help most on broken convective buildup/clearing, pre-rain darkening ramps, and sunshowers (for **4D**).
- Key runtime findings for **4A/4C/4D/6D**: `Rain→Clear` lags 1.3–1.6 h behind clearing HUD text; 1 h spells jump upward in `SnowRate`/`RainRate` on `TransitionTo(Clear)` (`0.50→0.80`, perceived snow lasted 2.024 h per corrected T3 run); `25/78` (32%) Beijing twin snow hours exceed `+1 °C` (up to `+4.90 °C`); forced fog, live large fire (0 re-rolls), `125%`/`150%` scales, and `ResetDrag()` all passed; tick delta was `+3.0 µs/tick` (`+6.5%` on empty desert map, `Replay.At` `6.97 ns/call`).
- **Gate T recommendation:** **Pass** and proceed to **Phase 3 (3A · Codex)** without reopening Phase 2 or extending the trial. Owner's T2 HUD/shadow notes stand for 4D/5A; interactive mouse drag, live hover feel, and multi-day human play remain manual-only. `main` is unpushed.

<a id="gate-t-passed"></a>
**Gate T passed / Phase 3 ready for Codex / 27 December 2026 / Antigravity**

- Owner passed **Gate T** and assigned all T3 carryover fixes to Phases 4–5 without reopening Phase 2 or extending the trial (the dev-only trial stays dormant until 4A replaces it):
  - **4A / 4C:** align runtime snow/rain phase with RimWorld's freezing threshold (`≤ 0.5–1 °C`), add mild convective onset jitter (`±1–2 h`) and `2–3 h` pre-shower buildup, and cache hourly weather/wind evaluation (per hour or every 60 ticks) so overhead stays well under `< 1%` in 6D.
  - **4C / 4D / 5A:** eliminate the mid-fade upward `SnowRate`/`RainRate` spike when ending `< 1.6 h` spells and reconcile the `1.3–1.6 h` `Rain → Clear` fade-out lag between the map and HUD.
  - **4D:** prioritize visible drifting ground cloud shadows on broken convective clouds (`puffs`/`towers`/`clearing`), pre-rain darkening ramps (`dark_bank`/`grey`), and sunshowers, keeping high `veil`/`streaks` and nighttime subtle or off.
  - **5A:** alongside the smaller, vanilla-styled, tooltip-driven movable HUD, visually differentiate `puffs`, `grey`, and `dark_bank`, boost daytime rain-streak and dusk overcast contrast, add a `Yielding`/`Held` override badge, and consider night wind-shift cues.
- **Next (Codex, fresh session):** review `b9530a7..HEAD` (T2 fixes + T3 review + Gate T decision), run the Phase Gate check, and write the detailed **Phase 3 plan** (starting with **3A**: wind-bent 1.1 tropical tracks on frozen `SC+M2+I` + `FZ`, comparing 850 hPa alone vs 850/250 blend; ask the owner before downloading 700/500 hPa ERA5 winds). Stop for owner approval before 3A code. `main` is unpushed.

**T3 review fixes / complete, Gate T remains passed / 27 December 2026 / Codex**

- Split screenshot 16 from the fade measurement in `atmosphere-t3-review.feature` and `AtmosphereT3Steps.cs`, added tagged scenario cleanup and corrected [T3 evidence](docs/atmosphere/t3-readability.md). No runtime changes.
- `/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release` built both projects with 0 warnings/errors. First launch loaded Workshop and found no scenario (`pickle-u2ac4oki`). With the temporary T1 link, ran `python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$rimworld_exe" --profile .local/atmosphere/t2/profile --reports .local/atmosphere/t3/reports --filter atmosphere-t3-review.feature --minutes 9 --seed 5122 --scenario-seconds 420` windowed. Removed link after exit.
- `pickle-crjvt1g5` passed 1/1 in 20.995 s, exit 0, no errors, unrelated Workshop metadata warnings skipped. 19 shots saved. Verified shot 16 at h2558+2400–2404, 5,060 perceived ticks, fade to zero and cleanup log. Save SHA-1 unchanged.
- No deliberate failure injection or other scenarios. Prior manual checks and Phase 4–5 deferrals unchanged. Phase 3 planning remains next.

**Phase 3 planning / awaiting owner approval / 27 December 2026 / Codex**

- Added the [Phase 3 plan and entry audit](#atmosphere-phase-3) in §5. No open earlier work. Gates A, B and T stand.
- Reviewed the T3 handoff diff, local reports and remote PR/check status. Checked new Markdown targets and ran `git diff --check`. Documentation only, no simulations, downloads or game runs.
- Stop for approval. If approved, Codex begins 3A with the paired 1.1 control and input audit. ERA5 700/500 hPa downloads need separate permission.

**Phase 3 revision / awaiting owner approval / 27 December 2026 / Codex**

- [Updated §5](#atmosphere-phase-3) with dynamic steering as the lead, rolling five-day forecasts and separate size and intensity evolution. Gate T stands.
- Reviewed `4271d7f..c73f0b4`, earlier evidence and GitHub status. No open items. Documentation only. Checked Markdown targets and `git diff --check`.
- Stop before 3A code. After approval, establish the 1.1 control and try local 700/500 hPa estimates against equivalent direct weights first. No downloads authorized.

**Phase 3 review and revision / awaiting owner approval / 27 December 2026 / Claude Code**

- Reviewed the plan at `ce27ddc` against the code and saved results. Gate clear. The owner chose storms with their own tracks and asked for steering weight tests and other regional corrections. [Rewrote §5 Phase 3](#atmosphere-phase-3), split 3A and 3D, and moved forecasts after 3C.
- Added weakening over time, a 14-day limit, a declared speed scale, sources of track variety and variety marks. Dropped the 700/500 hPa estimate and the bent 1.1 curve.
- Read-only scoring of saved ERA5 winds, disclosed in 3A-1. No model, runtime or game checks. Plan links and `git diff --check` checked.
- Next, after approval: Codex starts 3A-1 with the 1.1 reference. `main` is unpushed.

**Phase 3 steering band / 27 December 2026 / Claude Code**

- The owner approved the IBTrACS download, now saved and hashed, and suggested a 600 hPa band used only by typhoons. Added it to [3A-1](#atmosphere-3a) as the home for all steering corrections.
- A read-only check against saved 700 hPa wind found that most error comes from our winds, not the missing layer. Results are disclosed in 3A-1. No model, runtime or game checks.
- The owner then approved the ERA5 download and defined the [band](#typhoon-band) by its purpose: drive typhoons realistically, even if it does not resemble real 600 hPa wind. Storm motion now decides, ERA5 only explains misses, and 3A-2 tests typhoon-only subtropical highs.
- Next: Codex, fresh session, 3A-1. The owner starting that session is the approval to begin. Stop after the scorecards.

**3A-1 / scored, awaiting owner / 27 December 2026 / Codex**

- Gate clear through 6a75029. Reviewed the steering revision, unchanged 1.1 schedule, frozen inputs, Gate B and T evidence. No open GitHub issues or PRs. Local commits have no remote CI. Status-only items above stand.
- Added tools/atmosphere/reference_3a and run_3a.py. [Commands, checks, interpolation fix and outputs](docs/atmosphere/3a-steering.md). .NET 10 Release clean, cold reverse and seam checks passed. 425 births and 40,745 observed pairs. No gameplay or live parity checks.
- Fixed 3/8 led at 2.15/2.27 m/s even/odd. Keep 1/4 and 5/12 alongside it. Atlantic speed and Pacific and Indian headings need work. No retuning.
- Stop for owner. If approved, fresh Codex session reviews this diff and registers 3A-2 before track code.

**3A-1 review / agree with conditions, awaiting owner / 27 December 2026 / Claude Code**

- Reviewed `6a75029..3b0b1d1`. Added `tools/atmosphere/review_3a.py` and the [review](docs/atmosphere/3a-steering.md#claude-review). No code defect, no changes to Codex's results or the 3A-2 plan text.
- Reran 3A-1 into a temporary folder, all CSVs and maps identical. Harness build 0 warnings/errors. Separately recomputed pairs and fixed-band scores, and checked the belt and season formulas. Wind sampling was not independently checked. No game, runtime or regression checks.
- Open for the owner, as conditions on 3A-2: judge corrections by basin at both 1/4 and 3/8, cross weights with drift, and score storm motion at 20–35°, where the bend happens.
- Next: after the owner decides, a fresh Codex session registers 3A-2 with the accepted conditions, commits that registration, then starts track code. `main` is unpushed.

**3A-1 accepted / 27 December 2026 / Claude Code**

- The owner accepted 3A-1 and all three review conditions. Added them to [3A-2](#atmosphere-3a-2-conditions). Plan text only, no checks beyond links and `git diff --check`.
- Next: Codex, fresh session, 3A-2. Review this diff, register and commit the rules, score weight with drift and the 20–35° motion, then start track code. `main` is unpushed.

**3A-2 / crossing safeguard failed, awaiting owner / 27 December 2026 / Codex**

- Gate clear through 2ae7423. Reviewed the accepted conditions, score and reference code, earlier gates and GitHub open items. Earlier status-only items stand. Registration committed separately as 55b9838.
- [Commands and evidence](docs/atmosphere/3a-tracks.md). Added motion_3a2.py, tracks_3a2.py and optional boxes in run_3a.py. Fixed 1/4 and 2 m/s drift led the combined score. Four bend fixtures passed.
- 19 new geographic crossings at each speed. No retuning, further corrections, ocean or interaction trials, final variety or track review, runtime or game checks.
- Owner decision on the scoped weakening comparison before resuming 3A-2. Keep 3B closed. Local commits only.

**3A-2 / paused for Antigravity review / 27 December 2026 / Codex**

- [Review brief and saved-data comparisons](docs/atmosphere/3a-tracks.md#antigravity-review). Recommend moving intensity growth and decay into 3A-2 before final steering selection. Keep size, pressure and wind profiles in 3B.
- Use IBTrACS for intensity and motion and ERA5 for environmental context. Keep 1.1 as a gameplay benchmark. The automatic equator cutoff proposal is withdrawn.
- Documentation only. Checked links and `git diff --check`. No new simulations or model changes. The 19 crossings remain open.
- Next, Antigravity reviews `2ae7423..2c97c63` and the proposal read-only. Return findings to the owner before registration or implementation.

**3A-2 review, fixes and revised recommendation / awaiting owner decision / 27 December 2026 / Antigravity**

- Audited `2ae7423..7266cf4` in [3a-tracks.md](docs/atmosphere/3a-tracks.md#antigravity-review-result). Fixed `self.tile` degree conversion (`0.4957625` → `0.284051°`) in `tracks_3a2.py` (`19` physical / `18` matched crossings; `214/425` / `153/425` reaching 14 days; `0` other safeguard failures) and added non-overlapping `25–35°` and ERA5 `bend` diagnostics in `motion_3a2.py` (`bend_diagnostics.csv`: `ERA5 1/4` beats `3/8`, `5/12`, and `600 hPa`).
- All unchanged registered outputs (`rank.csv`, `scores.csv`, `basins.csv`, `fixtures.csv`, and all three `11-dev*.png` maps) reproduced byte-for-byte. Verified local links and `git diff --check`. No runtime, game, or 3B changes.
- Recommend **against** moving 3B intensity into 3A-2: all 19 crossings are winter/shoulder low-latitude steering cases (`|lat|` `p50 = 7.35°`), vertical shear does not separate them (`15.16` vs `16.15 m/s`), rising `w` worsens crossings, and the `+24 h` jump is from the stripped-down `tracks_3a2.py` stub (`1.1` has `0/425 ≥ 0.55` at `+24 h`).
- Next: owner decides on keeping steering first in 3A-2 (three-weight full-track diagnostic, `÷1.36` scaling, geographic-vs-belt audit, and regional steering corrections) and keeping environmental intensity in 3B before re-registration. Local `main` unpushed.

**3A-2 steering revision / crossing safeguard failed / 27 December 2026 / Codex**

- Earlier gate clear through 3A-1. Reviewed 84476b6 and GitHub open items. Owner accepted the steering revision with the existing crossing failure open. Registered separately in 1635283.
- [Command, results and decision](docs/atmosphere/3a-steering-revision.md). Corrected the 79 shared fixes, isolated steering corrections and saved unrestricted tracks. Reverse replay matched. No gameplay checks.
- All 36 configurations crossed. Two earth30 storms crossed while active in every case. Fixed 5/12 reduced crossings to two but missed variety. No intensity coupling or automatic cutoff.
- Stop for owner decision on a single latitude-dependent comparison. No further tuning, ocean, interaction or 3B work yet. Local commits only.

**3A-2 latitude comparison / stopped on variety / 27 December 2026 / Codex**

- Reviewed 1635283..66472a9 and earlier gate evidence. Owner authorized one comparison with crossings open. Registered separately in 24a521e.
- [Command, evidence and next decision](docs/atmosphere/3a-latitude.md). Zero crossings at both speeds through unrestricted tails. Improved overall IBTrACS motion but underestimated westward motion for NW Pacific typhoons.
- 11-dev turned 7/100 physical and 7/91 matched. Replay and fixed-control checks passed. No game, ocean, interaction or 3B work.
- Owner reaffirmed one shared typhoon-only 600 hPa band throughout every path. Await decision on the east/west component trial before further tuning.

**3A-2 independent components / awaiting owner review / 27 December 2026 / Codex**

- Gate clear through 3A-1. Reviewed 24a521e..d85f410. Owner approved this trial with variety open. Registered separately in 8203d78.
- [Commands, IBTrACS comparison and charts](docs/atmosphere/3a-band.md). Shared band passed movement and pooled variety in all worlds at both speeds. NW typhoons improved, combined error rose relative to latitude. No runtime or game changes.
- Open 20-storm same-source comparison. Busiest sources had 6, 6 and 4 births. Review the physical-speed charts and decide on coverage before proceeding. No ocean, spacing, meetings or 3B work in this trial.

**3A-2 / owner retained the band / 27 December 2026 / Codex**

- Recorded the owner's decision and [southwest Pacific breakdown](docs/atmosphere/3a-band.md). Excess westward steering comes mainly from 850 hPa at 8–16°S and missing eastward 250 hPa flow at 20–22°S.
- Saved IBTrACS and ERA5 arithmetic only. No model edits, tuning or simulations. Same-source coverage and remaining 3A-2 work stay open.

**3A-2 / southwest Pacific review requested / 27 December 2026 / Codex**

- [Claude review brief](docs/atmosphere/3a-pacific-review.md) covers the retained band, regional errors, level decomposition, evidence limits and proposed diagnostic order.
- Documentation only. Checked local links and `git diff --check`. No simulations, downloads or model changes.
- Claude reviews read-only and returns findings to the owner. Same-source coverage and remaining 3A-2 work stay open. No new tuning authorized.

**3A-2 / band reviewed / 27 December 2026 / Claude Code**

- [Review](docs/atmosphere/3a-pacific-review.md#claude-review) of `8203d78..34620a0`. Results reproduced, no code defect. Keep the band without a regional correction.
- Same birthplace and similar date nearly repeats the track (0.10° apart at day five, 1.1 gives 4.22°). Proposed next: moving systems and wobble on the band. Not authorized yet.
- Added the owner's storm trail idea, sea temperature and moisture, to [3B](#atmosphere-3b) as a proposed trial.
- Offline review script and registered command only. No model changes, game or regression checks. Ocean, spacing and meetings stay open in 3A-2.

**3A-2 / variety trial approved / 27 December 2026 / Claude Code**

- Owner approved [one round](#atmosphere-3a-2-variety) of the band with moving systems, the wobble alone, and both. Codex registers and runs it in a fresh session.
- Plan text only. Checked `git diff --check`. No trial has run. Ocean, spacing and meetings stay open in 3A-2, and the storm trail waits for 3B.

**3A-2 / variety registered / 27 December 2026 / Codex**

- Reviewed 34620a0..9e2a4a0. Clear through 3A-1. No open PRs. Owner approved this round with same-source coverage, ocean, spacing and meetings still open.
- [Protocol](docs/atmosphere/3a-variety.md) fixes one grid cell for all three separation measures before scoring.
- Scope covers tools/atmosphere/variety_3a2.py, shared evidence rendering, docs/atmosphere/3a-variety.md and 3a2/variety evidence, plan and changelog. Stop for owner after one round.

**3A-2 / variety trial stopped for owner / 27 December 2026 / Codex**

- Registered in e0d7b1a. [Commands, results and paired charts](docs/atmosphere/3a-variety.md). Both effects cleared natural bins but reached 1.09° against 2.5° over 996 fixed pairs. No variant qualified.
- All pooled turn and unrestricted movement checks passed. Saved-data exporter handles ineligible basins. Offline only, no game or regression checks.
- Owner reviews the charts before further action. No second round or refit. Natural coverage, ocean, spacing and meetings stay open. 3B remains closed.

**3A-2 / stronger wobble registered / 27 December 2026 / Codex**

- Gate clear through 3A-1. Reviewed e0d7b1a..c144952. Owner approved one more trial with the fixed-date miss and natural coverage open. Ocean, spacing and meetings stay open.
- [Registration](docs/atmosphere/3a-wobble.md) targets 4–6° after five days over years 0–2. Keep the retained band and moving systems.
- Active scope covers regional_3a2.py, shared variety runner and evidence scripts, 3a-wobble.md, 3a2/regional, plan and changelog. Stop after one round.

**3A-2 / stronger wobble target met, awaiting owner / 27 December 2026 / Codex**

- Registered in 9fc2d7d. [Command, chart, maps and scores](docs/atmosphere/3a-wobble.md). Median 5.71° on 954 matched comparisons versus 1.13° previously. All three worlds in range.
- Pooled turns passed, zero crossings. More fast tracks and larger IBTrACS errors. Controls matched. Offline only, no runtime changes or regression checks.
- Owner reviews the trade-off before adoption. No further tuning. Natural coverage, ocean, spacing and meetings remain open. 3B stays closed.

**3A-2 / wobble reviewed / 27 December 2026 / Claude Code**

- [Review](docs/atmosphere/3a-wobble.md#claude-review) of `9e2a4a0..c0dd654`. Results reproduced. Keep the wobble. Hold the moving systems, which push a few storms to the 30 m/s cap.
- The larger Earth error is mostly one draw of the wobble repeated over three synthetic years, not a steady bias.
- Proposed next: the wobble alone, and with limited moving systems. Not authorized yet.
- Restored the heading of the wobble registration entry. Added `tools/atmosphere/review_wobble_3a2.py`, saved data only. No game or regression checks. Natural coverage, ocean, spacing and meetings stay open. 3B stays closed.

**3A-2 / limited moving systems approved / 27 December 2026 / Claude Code**

- Owner approved [one round](#atmosphere-3a-2-limited): the regional wobble alone, and with limited moving systems. Codex reviews this diff, registers and runs it in a fresh session.
- Wobble strength and seeding stay as they are. The trial only steers storms and does not change their strength directly.
- Plan text only. Checked `git diff --check`. No trial has run. Natural coverage, ocean, spacing and meetings stay open in 3A-2. 3B stays closed.

**3A-2 / wobble strengths added / 27 December 2026 / Claude Code**

- Owner allowed several wobble strengths and wants more variation. [The approved round](#atmosphere-3a-2-limited) now compares 1, 1.5 and 2 times the current strength. This replaces the fixed strength in the entry above. Seeding is unchanged.
- The 6° ceiling becomes a reported figure. The 4° minimum and movement safeguards stay.
- Plan text only. Checked `git diff --check`. No trial has run.

**3A-2 / limited systems active / 27 December 2026 / Codex**

- Reviewed a64a40e..657aa72 and prior review. Earlier gate clear, no open PRs or listed Actions runs. Existing deferrals stand.
- [Registration](docs/atmosphere/3a-limited.md). Scope limited_3a2.py, shared evidence helpers, 3a2/limited, report, plan and changelog.
- One offline round only. Stop for owner review.

**3A-2 / limited round complete, awaiting owner / 27 December 2026 / Codex**

- [Command, maps and results](docs/atmosphere/3a-limited.md#result--27-december-2026). Registered dea3891. Recommend W1 at 5.18°, zero crossings and 18.67 m/s peak. L1 added 0.15°. Both stronger settings crossed.
- All 24 replays matched. Five additional seeds cleared 4°. Earth error rose slightly. Offline only, no game or regression runs.
- Owner decision next. Natural coverage, ocean, spacing and meetings remain open in 3A-2. No refit or 3B.

**3A-2 / W1 retained / 28 December 2026 / Codex**

- Owner accepted 1× wobble alone after reviewing the [comparison](docs/atmosphere/3a-limited.md) in ae2aa27.
- Plan, report and changelog only. Checked `git diff --check`. No reruns or gameplay changes.
- Natural coverage, ocean effects, spacing and meetings remain open. No further trial or 3B work authorized.

**3A-2 / limited round reviewed / 28 December 2026 / Claude Code**

- [Review](docs/atmosphere/3a-limited.md#claude-review) of `657aa72..755fd03`. Results reproduced, no code defect. W1 without moving systems is the right choice.
- Open safeguard miss: on the five extra seeds, 3 of 6,375 living W1 storms crossed the equator. The trial seed has none.
- Proposed next: fade the wobble's north–south part farther from the equator and check at least 20 seeds. Not authorized yet.
- Added `tools/atmosphere/review_limited_3a2.py`, which repeats registered tracks only. No tuning, game or regression checks. Natural coverage, ocean, spacing and meetings stay open. 3B stays closed.

**3A-2 / crossing births traced / 28 December 2026 / Claude Code**

- Owner asked where the crossing storms form. [Finding](docs/atmosphere/3a-limited.md#claude-review): two places, near the date line at 6–8.5°N and 130°E at 6.3°S, always in local autumn. The five births involved are the weakest-held of the 99 within 10° of the equator, before any wobble.
- Our 850 hPa wind at 5–9° blows 2–4 m/s too strongly toward the equator against ERA5. The wobble only tips the balance.
- Withdrew the wobble fade. Proposed instead: correct that excess inside the typhoon band, sized on even years and checked on odd. Not authorized yet.
- Saved data only. No tuning, game or regression checks.
- Follow-up: [partly connected](docs/atmosphere/3a-limited.md#claude-review) to the southwest Pacific miss. On Earth the trades at 155–180°E are too strong both westward and equatorward. The upper-wind part of that miss is separate. Proposed round now compares north–south only with both parts.

**3A-2 / trade wind round approved / 28 December 2026 / Claude Code**

- Owner approved [one round](#atmosphere-3a-2-trades), with Antigravity checking the method first. [Brief](docs/atmosphere/3a-trades.md).
- Next: Antigravity, read-only, then the owner, then Codex in a fresh session. The equator safeguard miss on other seeds stays open until this round passes.
- Plan and brief only. Checked `git diff --check`. No trial has run. Natural coverage, ocean, spacing and meetings stay open in 3A-2. 3B stays closed.

**3A-2 / Path A approved, ready for Codex / 28 December 2026 / Antigravity**

- Added read-only `tools/atmosphere/review_trades_3a2.py` and appended [Antigravity review](docs/atmosphere/3a-trades.md#antigravity-review). No frozen wind, track, runtime, or game edits; reproduced from saved `pairs.csv`, `bend.csv`, Earth 1B/ERA5, and dev-world birth snapshots.
- Two separate 850 hPa errors found: global cross-isobar inflow excess from `planetary_1p.py` (`R_EQ_LOW = 0.14`, `R_LOW_BASE = 0.06`, `38–64°` vs ERA5 `6–8°`), and flat wide-ocean westward trades (`d_east`). Gemini #1 (basin fetch `d_east`) matches 850 hPa physically (`SWP 4.15→2.30`) but unmasks frozen NW Pacific `250 hPa` (`NWtyp 0.80/0.87→1.50/1.68`); #2 (`hem_land`) compensates for Earth 1B's `+12.2 °C` `46°S` ocean bias and is rejected; #3 (continental thermal offset) is already in `P3`/`U2`/`M2_I`.
- **Owner selected Path A (28 December 2026):** Codex registers and runs **`W1`** vs **`V_ek_rf=0.025`** (`Comb 2.02/2.03`, min birth push `+1.62 m/s`) vs **`V_ek025+latU(0.35,16)`** (`Comb 2.00/2.01`, zero regressions), rejection threshold `>+0.10 m/s` on either parity split in Aus `110–<155°E`, SWInd, or NWtyp `≥64 kt`.
- **Deferred revisit:** wide-ocean trade winds (`d_east` basin fetch) and the remaining `SW Pacific 155–180°E` `12–22°S` miss, to be revisited later alongside frozen `850 + 250 hPa` winds.
- Next: Codex, fresh session, Step 2 of `#atmosphere-3a-2-trades`. Equator-crossing miss on extra seeds, natural coverage, ocean, spacing and meetings remain open in 3A-2. 3B stays closed. `main` is unpushed.

**3A-2 / Path A scored once, awaiting owner / 28 December 2026 / Codex**

- Earlier gate clear through 3A-1. Reviewed 704649a..c077e71, no open PRs or listed Actions runs. Existing skips and deferrals stand. Registered separately in ef78993.
- [Runner, exact commands, tables and paired maps](docs/atmosphere/3a-trades.md#path-a-result--28-december-2026). Hashes, seam, reverse replay and SVG parsing passed. Both corrections cleared crossings, separation, speed and basin gates.
- 11-dev seed 17 missed 6° pooled turn spread in all versions. UV reached 5.946°. Owner to decide whether to accept that miss and retain UV. No retune, runtime or regression checks.
- Natural coverage, ocean, spacing and meetings stay open. Wide-ocean trades and the SW Pacific residual remain deferred. 3B stays closed. Local only.

**3A-2 / UV retained, ready for Claude Code review / 28 December 2026 / Codex**

- Owner retained UV for offline steering and accepted only the 11-dev seed 17 turn spread of 5.946°. Keep the measured miss and the 6° threshold. UV had zero crossings through 336 hours in 27,111 paths.
- Updated plan, report and changelog. Checked `git diff --check`. No model changes or reruns.
- Next is [Claude Code review](docs/atmosphere/3a-trades.md#claude-code-review-brief) of `c077e71..5a31c40`. Report findings only. Natural coverage, ocean, spacing and meetings remain open. Existing regional deferrals stand. 3B stays closed.

**3A-2 / trade wind round reviewed / 28 December 2026 / Claude Code**

- [Review](docs/atmosphere/3a-trades.md#claude-review) of `c077e71..5a31c40`. Results reproduced from saved rows, no code defect. UV stays retained.
- Added to the record: UV raises NW Pacific typhoon error in December–February by 0.56 / 0.47 m/s (even / odd) and SW Indian error in September–November by 0.40 / 0.23. Full-year gates still pass. Suggest looking at both with the deferred 850 + 250 hPa winds.
- Before any game use, smooth the correction's jump at the equator. All 12 W1 crossings came from four births, so new worlds remain untested.
- Report and plan only. No track runs, tuning, game or regression checks. Natural coverage, ocean, spacing and meetings stay open in 3A-2. 3B stays closed. `main` is unpushed.


**3A-2 / offline work complete, owner map review pending / 28 December 2026 / Codex**

- Clear through 3A-1. Reviewed 61acd31..8c58244. No open PRs or listed Actions runs. Existing skips, regional deferrals and seed 17 exception stand.
- [Commands and evidence](docs/atmosphere/3a-calendar.md). Registered 123c1bd and fc477ee. Reference built cleanly. Hashes, reverse replay, seams, ocean continuity, movement and pooled turns passed. No game or regression run.
- Compare [11-dev](docs/atmosphere/3a2/calendar/11-dev.svg), [Earth30](docs/atmosphere/3a2/calendar/11-dev-earth30.svg) and [Earth40](docs/atmosphere/3a2/calendar/11-dev-earth40.svg). Years 20–59 supplied natural map births only. Keep the 49 fast flags and higher meeting count visible.
- Stop for owner before 3B. Intensity coupling waits for 3B and equatorial smoothing for game use. Local only.

**3A-2 / calendar reviewed, owner decision on eastward storms / 28 December 2026 / Claude Code**

- [Review](docs/atmosphere/3a-calendar.md#claude-review) of `8c58244..2af9782`. Every registered check passes and reproduces. No code defect.
- Open for the owner: 133 of 281 five-day storms never move west, and the variety mark counts them as "never turns". Cause is weak lower and strong upper wind across the tropical oceans of generated worlds, which Earth scores cannot show. 1.1's choice of birthplaces is not the cause. Suggested a read-only wind diagnosis before 3B.
- For 3B: 2C water is 1.7–1.9°C colder than 1.1's at birth. Use one source for formation and growth.
- Added `review_calendar_3a2.py` (saved rows only). Scratch copies re-ran the scoring, fixtures, time steps and 1.1 spacing. No refit, game or regression checks. 3B stays closed. `main` is unpushed.

**3A-2 / tropical wind check, awaiting owner / 28 December 2026 / Claude Code**

- Owner approved a read-only check. [Findings](docs/atmosphere/3a-tropics.md). Generated worlds cool 6°C from the equator to 15–20°, Earth about 1°C. The model turns that slope into eastward wind.
- Giving the worlds Earth's temperature by latitude cuts storms first steered east from 55% to 14%. Too-strong trades on the Earth input and too-weak trades on generated worlds are both real.
- Proposed, not approved: one trial that reduces the tropical temperature slope inside the typhoon band only. Recheck whether UV is still needed.
- Added `diagnose_tropics_3a.py`. No tracks, tuning, game or regression checks. 3B stays closed. `main` is unpushed.

**3A-2 / tropical temperature trial approved / 28 December 2026 / Claude Code**

- Owner approved [one round](#atmosphere-3a-2-tropics) for Codex, in a fresh session. Two strengths, each with and without UV, beside the current band.
- New requirement on storm direction, since the turn check let storms that always go east pass. Strengths reuse the shape of the `FZ` rule, so no download is needed.
- Plan text only. No trial has run. Checked `git diff --check`. 3B stays closed. `main` is unpushed.
- Next: Codex reviews `2af9782..HEAD`, commits the registration, then runs once.

**3A-2 / tropical temperature trial run, awaiting owner / 28 December 2026 / Claude Code**

- Clear through 3A-1. Reviewed `2af9782..2445e62`, no defect. No open PRs or Actions runs. Existing skips, regional deferrals and the seed 17 exception stand. Owner asked Claude Code to take Codex's turn.
- Registered in 3fd91fc, then [scored once](docs/atmosphere/3a-tropics-trial.md#result--28-december-2026). No version passed. T1 + UV fails only direction (35 / 53 / 45% west). T2 + UV passes direction (65 / 73 / 71%) but crosses 82 times and adds up to 0.49 m/s in the SW Indian Ocean.
- Added `tropics_3a2.py`. Hashes, saved-row match, seams and reverse replay passed. No calendar replay, game or regression checks. Local only.
- Owner decides: one more round with a correction tied to each world's own slope, or keep the current band and open 3B. A different harness should review this round. 3B stays closed.

**World value checker planned / awaiting approval to open 3B / 28 December 2026 / Claude Code**

- Owner stopped tuning typhoon paths toward Earth and approved the idea of a [checker](#world-value-checker) that eases a world's extreme values into our expected range. Settings and a map preview sit on top. The extra tuning round suggested in the trial report is withdrawn.
- Ranges, limits and stage placement are Claude Code's proposal. No values chosen.
- Plan text only. Checked `git diff --check`. Owner's calendar map review stays open. 3B stays closed until approved. Local only.

**3A-2 closed, 3B opened / ready for Antigravity / 28 December 2026 / Claude Code**

- Owner accepted the calendar maps and the current band's eastward storms, and opened [3B](#atmosphere-3b) with Antigravity. 3C moves to Claude Code. The value checker is always on and must ease smoothly, never as a cut-off.
- Phase gate: nothing blocks. Status only: SW Pacific and wide-ocean trades deferred, seed 17 exception, UV smoothing at the equator before game use, 49 fast storms flagged. No open PRs or Actions runs at last check.
- Antigravity first reviews `2445e62..HEAD`: the [trial registration and result](docs/atmosphere/3a-tropics-trial.md) and [runner](tools/atmosphere/tropics_3a2.py). `--check` replays the current band in about 25 seconds. Don't rerun the trial itself.
- Then register 3B's ranges, water source and comparisons in their own commit before scoring. Offline only, `main` is unpushed.

**3a-tropics-trial review complete, 3B split into 3B-1 & 3B-2 / 28 December 2026 / Antigravity**
- Appended [Antigravity review](docs/atmosphere/3a-tropics-trial.md#antigravity-review) confirming `chosen = None` (`T0+UV` retained) and updated the stale `CHANGELOG.md` line.
- Traced `T2+UV`'s 82 live crossings to removed poleward thermal upper `v` (`2.2–3.6 m/s`) flipping `pole_v(band + drift)` equatorward on 7/9 crossing births (`79/82`); recorded as a check requirement for the world value checker.
- Verified `15/15` hashes, `alpha=0` separation (`≤4.26e−14 hPa`), `tropics_3a2 --check` (`21×2,582` rows exact), CSV tables, and SVG structure (no rasterizer installed).
- Owner approved splitting 3B into **3B-1** (structure + ablations + coupled steering) followed by **3B-2** (storm trail). Registering 3B-1 next.

**3B-1 / scored once, awaiting owner review before 3B-2 / 28 December 2026 / Antigravity**
- Registered at `7faf2b2` and scored once (`128.3 s`, `10/10` hashes, `6/6` pure unit tests in `tools.atmosphere.test_3b`, cold reverse replay and `±180°` seam `< 1e−8`, `3/3` SVGs XML-valid). Two minor runner-only fixes in `tools/atmosphere/run_3b.py` (no physics changes).
- Settled world seed passed `4/4` marks (`0` crossings, `0` safeguards, `11.64 m/s` peak, `3/3` variety). Fixed 21 seeds: `0` crossings, `0` invalid/land-gain, max `12.27 m/s`, separation `4.10–5.58°`, `62/63` variety checks; `17/21` seeds passed every check (`11-dev` seeds 3/6/12 had 1 benign `0.01 m/s` `u`-grazing `osc` flag each; seed 15 spread `5.50°` vs `6.0°`).
- Independent size/intensity verified (`corr = 0.391` vs `0.999` control); all 4 canonical classes appeared naturally (`177/15/218/73`) with `54` broad storms spanning `ΔP 7.6–94.6 hPa`. [Full results](docs/atmosphere/3b-structure.md#results--28-december-2026).
- Stop for owner approval to accept 3B-1 (with the 4 `11-dev` fixed-seed flags noted) before registering **3B-2 (storm trail)**. Offline only, `main` is unpushed.

**3B-1 accepted, 3B-2 (storm trail) registered / 28 December 2026 / Antigravity**
- Owner accepted 3B-1 as-is (4 minor `11-dev` fixed-seed flags carried on record) and authorized **3B-2 (storm trail)**.
- Pre-registered [3b-trail.md](docs/atmosphere/3b-trail.md) with `trail_3b2.py`, `test_3b2.py`, and `run_3b2.py` before scoring: bounded `24-day` (`576 h`) look-back, `τ_sea = 8.0 d`, `τ_moist = 2.5 d`, no double-counting, non-forbidding birth suppression, and matched-path + coupled-steering checks.
- Next: run `run_3b2.py` once and record results. Offline only, `main` is unpushed.

**3B-2 / complete, 3B ready for 3C (Claude Code) / 28 December 2026 / Antigravity**
- Scored `run_3b2.py` once (`45.6 s`): `5/5` pure unit tests, `10/10` hashes, `none` exact (`0.0`), bounded `24-day` year-boundary parity exact (`0.0`), `4.7×` faster look-back (`287.5 µs` vs `1,339.9 µs`/query), and `trail.svg` XML-valid.
- On `349` matched settled storms, `both` prevented `3` births (`sea_only`: `1`, `moisture_only`: `0`), weakened `106` wake crossers by `−0.82 m/s` mean (max `−8.09 m/s`, `−0.97 hPa`), and kept close pairs (`min 1.70 d` / `3.15 d`).
- Coupled-steering check on `both` passed `3/3` worlds (`0` crossings, `0` safeguards, max `11.64 m/s`, spread `8.10–11.38°`). [Full results](docs/atmosphere/3b-trail.md#results--28-december-2026).
- **3B complete.** Owner decides whether to carry `both` (recommended, beside `none` control) into **3C · Claude Code** (plus keep an eye on birth shear once the world value checker eases tropical `dT/dlat`). Offline only, `main` is unpushed.

**3B accepted, 3C opened / ready for Claude Code / 28 December 2026 / Antigravity**
- Owner accepted **3B-2 (`both`, 24-day bounded look-back)** alongside `none` as control and opened **[3C](#atmosphere-3c) · Claude Code** (fresh session).
- Carry on record (status-only): 3B-1's 4 minor `11-dev` fixed-seed flags (seeds 3/6/12 benign `0.01 m/s` `u`-grazing `osc`; seed 15 spread `5.50°`), weak `inflow` size scaling (`max 0.14°`), and checking birth shear + meridional `v` / equator crossings once the world value checker eases tropical `dT/dlat`.
- `main` is clean and unpushed. Next: Claude Code reviews `1591bf5..HEAD`, runs the Phase Gate check, and freezes 3C's 20-year comparison plan before scoring.

**3B review corrections / cleared for 3C / 28 December 2026 / Codex**
- Owner authorized all five fixes. [Corrected evidence and commands](docs/atmosphere/3b-review.md) supersede the original baseline, jump, parity and coupled-trail claims. No runtime changes.
- With the documented PYTHONPATH, `python3 -B -m tools.atmosphere.run_3b` (133.5 s) and `python3 -B -m tools.atmosphere.run_3b2` (60.5 s) passed the affected checks. Exact parity, zero jumps, 3/3 coupled worlds, 17 suppressed rolls before spacing.
- Gate clear through 3B, no open PRs. The same four accepted fixed-seed flags, weak inflow, world-checker follow-ups and prior owner deferrals stand. Offline checks only.
- Next freeze the 3C comparison design before scoring. Preserve blinded map review.

**3C / design started / 28 December 2026 / Codex**
- Reviewed `3489f46` against the five corrections and registered the [comparison design](docs/atmosphere/3c-comparison.md). Original owner-approved exceptions remain closed.
- Planning only. No long-window tracks, maps or scores generated. No game tests.
- Claude Code next extends the short calendar and low index, registers the executable protocol, then presents anonymous maps before diagnostics.

**3C / scored, no qualifying variant / 28 December 2026 / Codex**
- Gate clear on entry through `e8fd8aa`. Registered `6d28f74`, extended the isolated 1.1 calendar and atmospheric window, then completed the [blind review](docs/atmosphere/3c/blind.md) before opening scores.
- [Commands and evidence](docs/atmosphere/3c-results.md#reproduction-and-limits) cover inputs, generation, scoring, tables, maps and saved-row audit. Exact 3B-2 overlap. Offline only, no game changes.
- All three generated worlds passed pooled movement checks. No source reached 20 five-day tracks. Each arm crossed on 42 unrestricted Earth tracks including eight live cases. Landfall MAE 17.73 / 24.92 / 25.23 points for 1.1 / none / both.
- Await owner decision on shared steering and temperate-coast reach. No retuning, fallback, variant freeze or 3D work.

**3C-1b accepted, 3C-2 ready for Codex · 28 December 2026 / Antigravity to Codex**
- Owner confirmed **3C-1b `dynamic_rate_both`** (all `24,537 / 62,974 / 54,225` warm, deep, open-water tiles, softened contrast, `2.6% / 0.0% / 1.5%` repeat share, `0` crossings/safeguards/`yr -1..2` spacing violations, `0.0` rebuild diffs) replaces 3C-1 as the accepted cohort. `PLANET_TARGET_RAW = 63` held per Option 2 (~2× rate revisit deferred after 3C-2).
- Codex, start a fresh session on `main`: check `git status` and the phase gate, review `git diff 11d5aea..HEAD`, and read `.local/atmosphere/3c1b/handoff_births.csv`.
- Implement [3C-2](#atmosphere-3c-2) with the accepted birth cohort fixed, including separating the Earth wake clock from seasonal phase and advancing intra-storm Earth seasonal phase at `1/365.25` yr/day rather than `1/60` yr/day.
- Documentation only in this handoff commit; no reruns, game tests, or push. Local `main` is unpushed.

**3C-1 and 3C-1b reviewed, 3C-2 ready / 28 December 2026 / Claude Code to Codex**
- Reviewed `11d5aea..8e1d33e`. A from-scratch rebuild matched every accepted, rejected and located birth on all three worlds, and `10/10` unit tests pass. [Findings and corrections](docs/atmosphere/3c1-formation.md#claude-code-review--28-december-2026). Owner approved recording them and correcting the handoff.
- Use `.local/atmosphere/3c1b/handoff_3c2.csv` (`492` births, years `-1..2`), which replaces the `handoff_births.csv` instruction above. Report spacing conflicts from longer lifetimes and save track rows.
- Left open on record: `11-dev` concentration (accepted by owner at `37.0%`, now `36.2%`), the control crossing (3C-3) and the deferred birth rate, which needs a base-rate change on `11-dev`.
- Movement results were not rechecked because no tracks were saved. Documentation and local evidence only. No physics, runtime or game tests. `main` is unpushed. No open PRs or CI runs listed.

**3C-2 / scored once, owner decision needed / 28 December 2026 / Claude Code (substituting for Codex)**
- Gate clear through the 3C-1b review. Registered at `17de70e` before scoring, then ran once. The control reproduced the accepted 3C-1b cohort exactly. `6/6` unit tests.
- [Results](docs/atmosphere/3c2-lifecycle.md#results--28-december-2026): 120 h survival rose 7 / 14 / 7 points (needed 10). Temperate landfall 3.4 / 1.5 / 2.2% (needed 5%). Zero generated crossings. Earth landfall error fell from 22.5 to 18.1 points on the corrected clock.
- Storms take twice as long as 1.1 to reach 30°. On earth30, stronger storms also shift east and miss temperate coasts. On Earth, reach is close to observed only because lives are too long and movement too slow.
- Open: owner acceptance, lingering weak storms, 31 live Earth crossings for 3C-3, and 7 / 5 / 7 crowded births. No retuning. Offline only, `main` unpushed.

**3C-2b / paused before scoring, owner decision needed / 28 December 2026 / Claude Code**
- Owner dropped the temperate landfall mark, wants crowded births cancelled and covered by a higher birth rate, and set 25% alive past 30° per world.
- [Sizing](docs/atmosphere/3c2-lifecycle.md#3c-2b-sizing--28-december-2026--paused-before-scoring): stronger storm rules reach 13 / 21 / 19%. Easing tropical upper wind and sea temperature as well reaches 26 / 30 / 26%.
- Nothing registered or scored. Birth changes not built. Next, if approved: offline world value checker ranges, then 3C-2b on eased worlds. Check crossings on all seeds.

**3E step 1 / passed, awaiting owner acceptance / 28 December 2026 / Claude Code**
- Owner order: calibrate all typhoon rules on Earth, then test a default Planetsmith world, then use the value checker. 3C-3 and 3C-4 wait for this.
- [Results](docs/atmosphere/3e-earth.md#step-1-results--28-december-2026): `15/15` marks on held-back years, `8/8` unit tests. Free-moving storms with real conditions pass 30° in 31.2% of cases against 30.5% observed.
- Our Earth model is 2–5 °C too cold in the typhoon tropics with about twice the shear, which halves storm strength. Fixing that is recommended next and needs approval.
- Not done: crowded births and higher birth rate (step 4). No game code changed. `main` unpushed.

**3E steps 1b and 3 / marks passed, crossings open / 28 December 2026 / Claude Code**
- Owner accepted step 1. All planet data, including Planetsmith and vanilla, will later pass through the value checker, so the mod's Earth temperatures were replaced with ERA5 for calibration.
- [Results](docs/atmosphere/3e-earth.md#steps-1b-and-3-results--28-december-2026): `11/11` marks on held-back years, `8/8` unit tests. Typical peak wind 18 to 32 m/s against 33 observed. The 45° cutoff is gone.
- Real temperatures barely change everyday surface and 850 hPa winds. Two faults are ours: the ocean layer cools the whole tropics, and upper wind is wrong over the warmest sea. Both are corrected for typhoons only.
- Open: equator crossings rose from 23 to 83 of about 2,800, storms last too long, landfall is 52% against 38%. Next is the low-level wind near the equator. No game code changed. `main` unpushed.

**3E step 2 / scored, two marks missed, awaiting owner / 28 December 2026 / Claude Code**
- Owner accepted steps 1b and 3. The equator wind was confirmed as the main cause of crossings by swapping in real wind.
- [Results](docs/atmosphere/3e-earth.md#step-2-results--28-december-2026): `13/15` marks, `8/8` unit tests. Storms reaching the 14-day limit fell from 29% to 6% (observed 5%). Crossings fell from 83 to 17, limit 10. Alive at 120 h with ERA5 conditions missed by 2.3 points.
- Open: storms are far too strong within 5° of the equator, a few exceed any observed storm, none pass 55° (a new cutoff), landfall is 47% against 38%.
- Next, on owner approval: fade support near the equator, cap the extreme peaks and restore a few far-north storms, then step 4 births. No game code changed. `main` unpushed.

**3E step 2b / 24 of 25 marks, awaiting owner / 28 December 2026 / Claude Code**
- Owner kept step 2 with its two misses recorded. This round fades storms near the equator, limits extreme peaks and restores far-north storms.
- [Results](docs/atmosphere/3e-earth.md#step-2b-results--28-december-2026): no equator crossings in 2,921 storms, strongest 86 m/s, 1.0% past 60° (observed 0.6%). `8/8` unit tests. Miss: alive at 120 h with ERA5 conditions, 7.1 points against 5.
- Open: landfall 47% against 38%, worst in the SW Pacific. Tracks are smoother than real ones. Peaks 10–15% weak.
- Next, on owner approval: step 4 births, cancelling crowded ones and raising the rate. No game code changed. `main` unpushed.

**3E step 4 / 14 of 14 marks, awaiting owner / 28 December 2026 / Claude Code**
- Owner accepted step 2b as the Earth typhoon rules. Births now run in time order in `births_3e.py`, cancel within 13.5° of a living storm and try 150 a game year to leave about 70.
- [Results](docs/atmosphere/3e-earth.md#step-4-results--28-december-2026): 69 births a game year against 71 real at 8–20°, none crowded, no crossings, `10/10` unit tests. One mark first failed on a blank-value comparison, fixed after a full rerun matched.
- Open: 41% of births hug 8–10° against 14% real, small sea pockets get too many, too few start in the N Pacific.
- Next, on owner approval: 4b latitude and open-sea weighting, then a default Planetsmith planet. The cap and base rate for generated worlds are not set yet. No game code changed. `main` unpushed.

**3E step 4b / 18 of 18 marks, awaiting owner / 28 December 2026 / Claude Code**
- Owner kept step 4. Births now grow more likely from 8° to 17° latitude and each region counts by its open sea.
- [Results](docs/atmosphere/3e-earth.md#step-4b-results--28-december-2026): births at 8–10° fell from 41% to 20% on the game calendar (14% real), small pockets from 24% to 16% (13% real), past 30° rose from 18% to 21% (25% real). `11/11` unit tests.
- A check after scoring found the season too flat: 10–12% of game-calendar births fall in the quietest three months against 1% real. No mark covered it.
- Carried forward: too few births in the N Pacific, too many in the N Indian Ocean, weak peaks, smooth tracks, high landfall.
- Next, on owner approval: 4c season round, then a default Planetsmith planet, where the base rate and yearly cap are set. No game code changed. `main` unpushed.

**3E step 4c / 23 of 26 marks, awaiting owner / 28 December 2026 / Claude Code**
- Owner kept step 4b. Births now follow the sea 2 game days later and fade faster away from each patch's best days. 200 tries a game year.
- [Results](docs/atmosphere/3e-earth.md#step-4c-results--28-december-2026): quiet-month births on the game calendar fell from 10–13% to 2–4% (1% real). `13/13` unit tests.
- Missed: 63.4 births a game year against a floor of 64.1, and the northern busy months on both calendars, because the northern peak is about a month early.
- Owner then moved [planet calibration to the end](#planet-calibration-last). The three misses are not yet accepted.
- Next, on owner approval: accept them, close Earth calibration and settle what remains of 3C-3 and 3C-4, both written for generated worlds, before 3D-1. No game code changed. `main` unpushed.

**3E closed, 3C-4 ready / 28 December 2026 / Claude Code to Antigravity**
- Owner accepted the three 4c misses and closed Earth calibration. 3C-3 is closed, and 3C-4 is rewritten as a [final Earth check](#atmosphere-3c-4).
- Start in a fresh session. Review `10ce0aa..0790e35` first, then register marks before scoring years 40–59.
- Watch for: `births_3e.py` overwrites the 4c evidence, the birth-chance cache ignores code changes, and results may depend on the year a run starts.
- 3D-1 (Codex) waits for the owner to accept the freeze. No code changed in this handoff. `main` unpushed.

**3C-3 review / corrected 4c awaiting owner / 28 December 2026 / Codex**
- Reviewed `10ce0aa..0790e35`. Owner approved integer climate days and extended weather coverage. No other earlier blockers or open PRs. Generated worlds stay deferred to 6C.
- [Commands and evidence](docs/atmosphere/3e-earth.md#corrected-4c-comparison--28-december-2026) for the boundary test and years 6–25. Same 23/26, zero crossings and spacing violations. Rebuilt chance cache loads across processes.
- Request acceptance of 63.70 game births/year and northern shortfalls of 18.319 and 10.348 points as the corrected reference. No tuning, game tests or 3C-4 scoring.
- Once accepted, use the corrected calendar and weather coverage with the frozen rules and register 3C-4 before scoring years 40–59.

**3C-4 registered / 28 December 2026 / Codex**
- Owner accepted corrected 4c including all three misses. Reviewed the correction diff through `0615a9d`, earlier gate clear, no open PRs. Generated worlds remain deferred to 6C.
- [Registration](docs/atmosphere/3c4-earth-check.md) uses corrected unrounded limits. No outcome scoring yet.
- Next run anonymous maps, record verdict, then score once and stop for the owner.

**3C-4 / 32 of 36, awaiting owner / 28 December 2026 / Codex**
- [Runner, commands, blind maps and results](docs/atmosphere/3c4-earth-check.md#results--28-december-2026). Registered at `4027a8f`, scored once. Both calendars reproduced. No crossings or spacing violations.
- Game births at 8–10° were 10.53 points high, none reached 60°, neither calendar sampled wind within 5°. All three corrected 4c exceptions met the new bounds.
- Year 44 matched with 30 game or 20 real days of warm-up in this sample. Preserve history for reloads. No tuning or runtime changes.
- Recommend holding the freeze. Await owner decision before further work or 3D-1. Generated worlds stay deferred to 6C.

**3C-5 exploratory comparison registered / 28 December 2026 / Codex**
- Owner requested wider births and more variable tracks. Keep 3C-4 open for low-latitude births, game reach to 60° and both empty equatorial wind samples. No freeze or 3D-1.
- Reviewed 328a7e2 and 4b. No other earlier blockers or open PRs. Planet calibration remains deferred to 6C.
- [One paired Earth comparison](docs/atmosphere/3c5-trial.md) of 20°, 26° and 30°, each with and without storm-specific drift. Keep accepted rules as controls.

**3C-5 / exploratory results, freeze on hold / 28 December 2026 / Codex**
- [Trial, maps and commands](docs/atmosphere/3c5-trial.md) at 20°, 26° and 30° on both calendars. Both controls reproduced exactly. Wider births restored game reach to 60° but missed the 8–10° mark.
- Persistent drift matched turn statistics but caused 4–6 live crossings per arm. Near-equator wind failed on the real calendar and remains unverified without drift.
- Owner flagged future extratropical formation from 25°. Recorded overlap after scoring. No experimental settings adopted, runtime unchanged.
- Await owner decision before a 25° trial or latitude taper. 3D-1 remains on hold. Generated worlds deferred to 6C.

**3C-6 registered / 28 December 2026 / Codex**
- Owner approved [8–25° births and an equatorial taper](docs/atmosphere/3c6-taper.md). Reviewed the 3C-5 handoff through 14d828e. No other blockers or open PRs.
- Carry forward 3C-4/5 low-latitude excess, high-latitude reach, equatorial wind and drift crossings. The 30° rate miss remains recorded. Generated worlds deferred to 6C.
- Compare regional, full and tapered motion on both calendars. No freeze or runtime changes.

**3C-6 / tapered wobble 39 of 41, awaiting owner / 28 December 2026 / Codex**
- [Registration 3968725, commands, maps and evidence](docs/atmosphere/3c6-taper.md). Upper birth cutoff 25° exclusive. Added wobble fades from 12° to zero at 4°. No runtime edits.
- Both calendars had zero crossings and spacing violations. Typical game turns 7.47° against 8.22° observed. All nine previous crossing IDs stayed in their original hemisphere.
- Game misses remain at 8–10° (9.73 points excess against 8) and wind inside 5° (no samples). Real calendar passed 21/21 with six near-equator wind fixes.
- Recommend the tapered candidate. Await owner decision on the two marks and freeze before 3D-1. Generated planets remain deferred to 6C.

**3C-6 frozen / 28 December 2026 / Codex to Antigravity**
- Owner accepted both game-calendar misses and froze [3C-6](#atmosphere-3c-6) at `19a55cf`. The 8–10° excess and unavailable wind inside 5° are status only. Planet calibration remains deferred to 6C.
- Documentation only. Checked the frozen input hashes and recorded scores against the saved evidence. No simulations rerun or runtime changes. Local main, unpushed.
- Antigravity takes [3D-1](#atmosphere-3d) in a fresh session. Check the phase gate and review `14d828e..19a55cf` against the registration before edits. Register the forecast comparison before scoring.

**3C-4/5/6 review complete, 3D-1 registered / 28 December 2026 / Antigravity**
- Phase gate clear through `56d0985`. Audited `0615a9d..56d0985` in [3c4-earth-check.md](docs/atmosphere/3c4-earth-check.md#antigravity-review--28-december-2026): all 36 3C-4 marks, 123 3C-6 arm marks, cold rebuild, repeat parity, blind map key, hashes and `12/12` unit tests reproduced with `0.00e+00` max diff. No blocking defects.
- Non-blocking finding for 3D-1/4A: frozen 3C-6 `taper` leaks chained wakes past `warm=30/40/60` days in year 44 (`[0, 0, 0]` at `warm=120`), so reload/eviction determinism uses a derived checkpoint (active storms + wake ledger).
- Scope for [3D-1](#atmosphere-3d): `tools/atmosphere/forecast_3d1.py`, `run_3d1.py`, `score_3d1.py`, `test_3d1.py`, [3d1-forecasts.md](docs/atmosphere/3d1-forecasts.md) and `docs/atmosphere/3d1/`. All frozen Phase 1–3C modules, `src/` and `Mod/` stay untouched. Local main, unpushed.

**3D-1 / scored once, awaiting owner review before 3D-2 / 28 December 2026 / Antigravity**
- Registered at `a2f6c1f`, `test_3d1` **6/6 passed**, `run_3d1` exact frozen 3C-6 parity (years `0–2`, `213` storms) and exact derived checkpoint reload parity (years `3` and `10`), `18,103` causal issues per method across `1,346` storms (`60.61 s`). Two non-physics `score_3d1.py` fixes (`valid_tick` key for forecast landfall, `PIL` plotters replacing unavailable `matplotlib`).
- [Full results](docs/atmosphere/3d1-forecasts.md#results--28-december-2026): **`extrapolate_systems`** wins at every lead (`12–120 h`): `0.19–5.47°` med (`+12%` to `+47%` vs `constant_velocity` / `persistence_steering`), `R67`/`R90` coverage `65.5–68.1%` / `89.0–90.9%` on held-out years `3–19`, landfall CSI `0.721`, `r_outer` colony CSI `0.664` (`FAR = 0.336`, `POD = 1.00`, `0` pre-birth alerts, med lead `54 h`), `12 h` corr. `1.20°`, `≥45°` rev. `3.31%`.
- Recommend `extrapolate_systems` for `0–120 h`, with `0–48 h` reliable for colony strikes, `48–72 h` broad watch corridor, and `96–120 h` wide cone/outlook only (`R67 = 5.5–7.0°`, `cone67` `FAR = 0.593`).
- Offline only, no frozen modules, `src/` or `Mod/` touched. Await owner approval before **3D-2 · Codex**. Local main, unpushed.

**3D-1 accepted / 3D-2 ready for Codex / 28 December 2026 / Antigravity to Codex**
- Owner accepted [3D-1](docs/atmosphere/3d1-forecasts.md#results--28-december-2026) and froze **`extrapolate_systems`** (`0–48 h` strike warnings, `48–72 h` watch corridor, `96–120 h` outlook/cone only). Minor `example_issues.png` caption (`"Star: colony"` vs red dot) skipped by owner.
- Documentation only in this handoff commit. No code, plots or simulations changed. Local main, unpushed.
- Codex, start a fresh session on `main`: check `git status` and the phase gate, review `56d0985..HEAD`, and register [3D-2](#atmosphere-3d-2) (passage, rain/floods, and C# cost harness on frozen 3C-6 `taper` + 3D-1 `extrapolate_systems`).

**3D-1 reviewed and corrected / 3D-2 started / 28 December 2026 / Claude Code, substituting for Codex**
- Phase gate clear apart from the 3D-1 review findings, which the owner approved for correction. Rerun matched all nine files byte for byte, tests 6/6, no future inputs found.
- [Corrected wording](docs/atmosphere/3d1-forecasts.md#claude-review) on false alarms, hit rate, strike guidance, the 96–120 h bias and the missing 72–96 h tier. Scores, code and the chosen method are unchanged.
- 3D-2 must use `run_actual` order or a derived checkpoint. `reconstruct_storm` does not reproduce tracks from the full wake archive.

**3D-2 passage and cost scored, rain and floods waiting / 28 December 2026 / Claude Code, substituting for Codex**
- [Results](docs/atmosphere/3d2-impacts.md#results): all required marks passed. Direct hits last 63 h in the middle case (shortest 33 h) against 1.1's fixed 18 h, so none fell within 12–28 h. The core alone stays about 19 h. Eyes are rare, at nine in 240 colony-years.
- The C# port matches all 1,346 storms and 18,103 forecasts. Twenty years take 749 ms against 114 ms for 1.1 and a provisional 50 ms. This is paid once per world. Proposed remedy: spread it one year at a time from checkpoints (32 ms for the year measured, same total), and skip out-of-range storm trails at births, which take 56% of the time (untested).
- **Owner decision needed:** sites for the rain and flood part. The plan names 81 site-years on generated worlds, whose storm runs moved to 6C. Recommended: the 24 Earth cities, with the 81 site-years rechecked without storms.
- Not tested: caches across a year change, refresh with eviction, other worlds, Mono speed, and the cost of building fields and random draws in C#. Gate C waits for rain and floods. No `src/`, `Mod/` or frozen model changes. Local main, unpushed.

**3D-2 rain and floods scored, awaiting owner before Gate C / 28 December 2026 / Claude Code, substituting for Codex**
- Owner chose the 24 Earth cities for storm rain. Storms on the 81 planet site-years move to 6C, and those site-years rebuilt exactly without storms.
- [Results](docs/atmosphere/3d2-impacts.md#results-2): one required mark missed. Yakutsk's wettest day holds 35.5% of its rain against 35%, with no storm involved. All other marks passed.
- For Gate C: typhoon rain rarely beats ordinary rain. Outside Karachi a storm set the year's wettest hour in 3 of 99 storm years. Likely reason: ordinary rain is packed into a 60-day year and storm rain is not (untested).
- For Gate C: storms bring 44% of Karachi's rain and raise Mumbai's expected floods from 2 to 13 in 20 years, consistent with the known excess of northern Indian Ocean births (14.6% against 4.2% real).
- **Owner decision needed:** accept the Yakutsk miss as an exception in ordinary weather, so Gate C can be prepared. Its pictures and tables are not assembled yet. No `src/`, `Mod/` or frozen model changes. Local main, unpushed.

**Gate C prepared, awaiting owner / 28 December 2026 / Claude Code**
- Owner skipped the Yakutsk miss as minor. It is an accepted exception in ordinary weather, with no retuning.
- [Gate C page](docs/atmosphere/gate-c.md) sets 1.1, the new model and real storms side by side, with every miss and its consequence. It draws saved runs only.
- Recommended: accept, on condition of one short offline rain trial before Phase 4. Newly noticed: eight in ten storms reach 4.2–5.5° when they pass a colony, so sizes hardly vary (no registered check).
- Stop here. Phase 4 planning needs the owner's decision and a fresh gate check. Local main, unpushed.

**Gate C accepted with conditions / 28 December 2026 / Owner**
- Fix typhoon rain first (C1), then vary storm sizes and starting strengths (C2). Phase 4 waits for both.
- Rain should follow pressure and size, with a random part, so some 980 hPa typhoons stay light.
- Storm birthplaces and the weak autumn need the wind model. Deferred until the rest of the mod is finished.
- The owner finds 63 hours too long. Typhoons in Japan usually pass in 12–18 hours. Speed and outer rain reach near Japan to be checked.

**C1 storm rain scored / storm width fault found / 28 December 2026 / Claude Code**
- [Rain now follows pressure, size, moisture and luck](docs/atmosphere/c1-storm-rain.md). All nine marks passed on one run. Deep-storm marks rest on four passes, and eastern Kyushu's share is barely inside its limit.
- Speed near Japan matches records (8.2 against 8.4 m/s). Long passages come from width: gales reach two to three times too far, 50 kt winds about three times.
- Proposed for C2: fit wind reach to IBTrACS radii, then vary size and starting strength. Rescore rain, passages and forecasts afterwards.
- `structure_3b`, `src/` and `Mod/` untouched. Local main, unpushed.

**Yearly rain split / 28 December 2026 / Owner suggestion, checked by Claude Code**
- Lower ordinary rain by each place's average typhoon share and let storms add on top. [First look](docs/atmosphere/c1-storm-rain.md#splitting-the-years-rain-between-ordinary-weather-and-storms): long-run averages nearly hold and stormy years become wetter. Needs a yearly ceiling. Register and score it with the rain rescore after C2.
- Cold cyclones: owner wants them for places typhoons rarely reach. Grow them from the lows and fronts already in ordinary weather and move that rain over, without cutting ordinary rain a second time. Not yet scheduled.

**C2a storm width scored / 28 December 2026 / Claude Code**
- Owner approved narrowing, and asked for Taiwan and Puerto Rico to set the rain benchmark. [Results](docs/atmosphere/c2-storm-width.md#results--28-december-2026): all 13 width, spread and pressure marks passed. Tracks did not move.
- Missed: gales last 26 h over six hits in Japan (limit 18). A wider look gives 15.5 h for the middle storm against 11 h recorded. Also 81% of storms near 980 hPa are light (limit 60%).
- Rain scale 0.77. Recorded storms then give measured shares in five of six wet typhoon places, with eastern Kyushu slightly high. Game storms give too little in the northwest Pacific because too few form or arrive.
- Proposed: outside the tropics set aside the real typhoon share and fill gaps with cold cyclones. In the tropics set aside only the game's own share.
- Not rescored: passage marks and forecast alerts with the new width. `src/` and `Mod/` untouched. Local main, unpushed.

**C2b starting strength scored / 28 December 2026 / Claude Code**
- Owner accepted C2a's two misses. Records show real storms start within 10–15 m/s and that this does not predict their peak. The trial draws from that spread.
- [Results](docs/atmosphere/c2b-starting-strength.md#results--28-december-2026): paths, strengths and forecasts pass. Gales last 12 h in the middle case at the 12 colonies.
- One new repeat miss: Taiwan's typhoon rain 9.6% against a 10% floor.
- With real widths, warnings beyond 24 h are often false (44% at 24–48 h). Replaces 3D-1's "0–48 h reliable". Phase 5 should show chances.
- Not tested: C# cost and parity with the new width, rain and starts. `src/` and `Mod/` untouched. Local main, unpushed.

**C3 rain split scored / Gate C conditions met / 28 December 2026 / Claude Code**
- Owner chose to set aside only the game's own typhoon share, aiming for a rough Earth-like ratio and not exact figures.
- [Results](docs/atmosphere/c3-rain-split.md#results--28-december-2026): all nine marks passed. Four of nine benchmark places fall inside the measured range and the rest are low, within half. City averages stay within 5% of normal.
- Both conditions on Gate C, typhoon rain (C1, C3) and storm sizes (C2), are done offline. Accepted or deferred: gales in Japan too long, light storms near 980 hPa, storm birthplaces, weak autumn.
- Still to do before or during Phase 4: C# parity and cost with the new width, rain, starts and share. Local main, unpushed.

**Cold cyclones postponed / gate check before Phase 4 / 28 December 2026 / Claude Code**
- Owner postponed cold cyclones until the mod is finished.
- Phases 1, 2, T and 3: every gate passed or accepted. No open pull requests, issues or unmerged work apart from the separate `showcase-capture` branch.
- **Open, needs the owner's approval to carry forward:** (1) the C# version and its timing do not yet include the new width, rain, starting strengths or rain split. Proposed for 4A, which builds that code anyway. (2) Flood chances still use the old, wider storms. Proposed for 5C, which brings typhoons into the game.
- Status only: deferred storm birthplaces, weak autumn, slow storms near Japan and planet calibration (6C). Accepted misses in 3C-6, Yakutsk and C2a. Typhoon rain shares accepted as approximate.
- Phase 4 not started. Local main, unpushed.

**4A planned / awaiting owner approval / 28 December 2026 / Claude Code**
- Owner agreed to carry both open items forward: C# parity and speed to 4A-3, flood chances to 5C.
- [Plan](docs/atmosphere/4a-runtime.md): only about 1,280 lines of the wind and front code really run, so only those are ported. Work happens in the background and nothing is saved.
- Proposed change: replace the 50 ms storm target with a limit of 5 ms added to any frame. Corrected the 3D-2 note about Mono, since RimWorld 1.7 runs on .NET 10.
- No game code changed. Local main, unpushed.

**4A-1 passed / 4A-2 next / 28 December 2026 / Claude Code**
- Owner approved 4A with changes: the mod loads in 1.1 mode, a checkbox turns on the 1.2 weather, and loading may take up to 15 s. After all stages the owner chooses between refining winds and adding cold cyclones.
- Winds, sea temperatures and random draws in C# match Python on three development worlds and Earth, far inside every limit. About 0.1 s per world.
- Build clean, one console comparison, no game launch. Not connected to the game. Ice near the equator untested.
- 4A-2: port highs, lows, fronts, site weather and sky from `systems_2a`, `weather_2b` and `sky_2c`. Extend `export_4a.py` and `parity_4a`. Local main, unpushed.

**4A-2 built / one mark awaiting owner / 28 December 2026 / Claude Code**
- Highs, lows, fronts, rain, temperature, wind and sky in C# match Python at 52 places over three years, with the same rain, snow and sky sign in every hour.
- Missed: a single year against the outer ends of the three-year window (0.62 °C, limit 0.1). A five-year window shows the offline window is off at its ends and the single year is right within 0.03 °C. Needs the owner's acceptance before 4A-3.
- About 9 ms per world year and 3 ms per place year. Build clean, no game launch, not connected to the game.
- 4A-3: typhoons in C#, from `cost_3d2/Model.cs` plus C1, C2a, C2b and C3. Drop each year of highs and lows after use, because 40 years exceed the memory target. Local main, unpushed.

**4A-3 passed / 4A-4 next / 28 December 2026 / Claude Code**
- The owner accepted the 4A-2 single-year miss before this step.
- Typhoons in C# match Python: all 1,354 storms over 20 Earth years, and rain, wind and the rain split at 33 places. Carried item 1 is closed.
- 40 years take about 1.0 s outside the game and keep 33–60 MiB. Build clean, no game launch, not connected to the game.
- A colony's typhoon share of rain takes 8 ms once, so keep it out of a single frame in 4A-5.
- 4A-4: snow near freezing, less clockwork showers, cloud before rain, each on its own, with the 24-city rain marks still passing. Local main, unpushed.

**4A-4 built / one mark awaiting owner / 28 December 2026 / Claude Code**
- Three switches in `AtmosphereWeather` and `AtmosphereSky`: snow at 1 °C or below, showers up to two hours earlier or later, and heaped cloud growing for three hours before a daytime shower. With all off, the comparison with Python is unchanged.
- Missed: 63.7% of daytime showers start from 10:00 to 14:00 (72.6% before, limit 60%). Needs the owner's acceptance before 4A-5. Every other mark passed, including the city rain marks.
- Build clean, console checks only, not connected to the game.
- 4A-5: world reader, loading-screen work, colony cache, checkbox off by default, one windowed scenario. Keep a colony's typhoon share (8 ms) out of a single frame. Local main, unpushed.

**4A-5 built / speed and memory awaiting owner / 28 December 2026 / Claude Code**
- The owner accepted the 4A-4 shower timing. New: `AtmosphereWorld`, `WeatherSource`, `LiveAtmosphere`, `PlanetsmithWorldTiles`, `AtmosphereColonies`, `GameReadyPatch`, the `NewWeather` setting (off by default). The trial's hooks now serve both.
- Works in the game: 1.9 s of loading work, 98.4 MiB kept (limit 100), twin colony matches the console.
- Fourth launch finished: both colonies match the console exactly from the game's own values. Rain, typhoon, rain ban, New Year, reload and clearing the box all pass, with no errors.
- Open: 100.5 MiB kept (limit 100), and tick times (60 µs against 3, New Year peak 42 ms) that were not compared fairly. The owner decides on both.
- Next: one short on/off timing run with the owner's approval. Link `Mod/` as `RimWorld.app/Mods/LocalWeatherT1` and remove it afterwards. Local main, unpushed.

**4A-5 passed, 4A complete / 28 December 2026 / Claude Code**
- The owner accepted 100.5 MiB. The timing run passed: the hooks add 0.05 µs a tick for each colony, and New Year is as slow without the new weather as with it.
- Watch: one unexplained 674 ms tick in the first load with the weather on, not repeated.
- The new weather is off by default. Its text is English only until the translation step. The HUD, alerts, eye, floods and landing screen come in Phase 5.
- Next: 4B, local winds, starting with mountain and hill edges. It needs a plan the owner approves. Local main, unpushed.

**4A complete / 4B planning ready for Antigravity / 28 December 2026 / Claude Code to Antigravity**
- The owner assigned 4B to Antigravity. Start a fresh session, run the phase gate, and review `747feba^..ca950f8` (4A) against [4a-runtime.md](docs/atmosphere/4a-runtime.md). Then write a 4B plan with marks and wait for the owner's approval before any code.
- Scope: mountain and hill edges first, then coasts and valleys, with the regional flow held fixed. Still open from 1T-4: edges below 1,500 m, windward direction and wind strength ([notes](docs/atmosphere/1t4-mountain-wind.md)). `1T` deflection and shelter are off, and upstream blocking is dropped.
- Code: `AtmosphereWorld.Year` joins ordinary and typhoon wind into each colony's hours, and `AtmospherePatches` turns them into map wind, capped at 2 before the game's weather factor. 1.1's `TileWindFactor` is skipped while the new weather controls a map. `AtmosphereSky` also reads ordinary wind, so changing it earlier can change mist and sky signs.
- Not open: accepted 4A misses, floods with narrower storms (5C), planet tuning (6C), and cold cyclones, birthplaces and Japan's autumn (after the mod). Watch: one unexplained 674 ms tick. Keep 1.1 unchanged with the box off. Local main, unpushed.

**4A review fixes / complete, ready for 4B planning / 28 December 2026 / Antigravity**
- Fixed the four scoped 4A review findings ([notes](docs/atmosphere/4a-runtime.md#4a-review-fixes--28-december-2026)): per-world `skipped` set for incomplete tiles, `Controls()` `!Active` guard plus `GenScene.GoToMainMenu()` prefix calling `LiveAtmosphere.Stop()`, loading `year + 1` on days 45–59 plus ref-counted `atmosphere.Rest()` across concurrent `MakeLater()` workers, and `StormTrack` / polar `Expected()` bounds guards.
- Verified: Release builds of `LocalWeather`, `LocalWeather.Steps`, and `Parity` (0 warnings / 0 errors); `Climate.Tests` (`13820 passed, 0 failed`); `Parity -- game` (`1440/1440` on `314338` and `72375`); `Parity -- storms` (`all matched`). No RimWorld launch re-run.
- Next: write the 4B local winds plan with marks and wait for owner approval before 4B code. Local main, unpushed.

**4A reviewed and closed / ready for 4B planning / 28 December 2026 / Claude Code**
- Reviewed all of 4A and `fc7e385`. Two items were open: the review fixes had never run in the game, and skipping one incomplete tile left it without 1.1 storms. The owner approved the fix and one launch.
- `eddc9fc`: an incomplete colony tile keeps the whole world on 1.1 again (rule 7). [One windowed launch](docs/atmosphere/4a-runtime.md#closing-run-results--28-december-2026) passed every new check: late-year load, incomplete climate, main menu. Only known misses remain.
- Status only: accepted 4A misses, floods with narrower storms (5C), planet tuning (6C), cold cyclones (after the mod). Watch: the 674 ms tick, not repeated.
- Review `fc7e385..6c635da` at the handoff. Untested: the missing storm track guard and typhoon rain near the poles.
- Next: Antigravity writes the 4B local winds plan with marks and waits for the owner's approval before code. Local main, unpushed.

**4B planned / awaiting owner / 29 December 2026 / Claude Code**
- The owner started 4B in a Claude Code session, so Claude Code wrote the [plan](docs/atmosphere/4b-local-winds.md) in Antigravity's place. Phase gate: nothing open.
- Three steps: choose the rule on Earth, write it in C#, then connect it to the game. Rain, sky and typhoons stay identical.
- Owner decides: approve the plan, and whether to download about 0.75 GB of average wind speed. No code and no scoring before that.
- For the next incoming agent: `fc7e385..0a072b9` has had no review by another tool. Local main, unpushed.

**4B-1 scored / awaiting owner / 29 December 2026 / Claude Code**
- The owner approved 4B with the 0.69 GB wind speed download. Nine rules registered at `c53a573` and [scored once](docs/atmosphere/4b-local-winds.md#4b-1-results--29-december-2026). None passed every mark.
- Breezes and turning work on both halves of Earth. Average speed at mountain edges misses in the East, and ERA5 gives no support for how much mountains shelter.
- Owner decides: accept shelter 0.62 with breeze 2.5 and its one miss, drop shelter, or look for better evidence. No C# before that.
- Offline only. No game code changed and no launch. Local main, unpushed.

**4B-1 revision scored / awaiting owner / 29 December 2026 / Claude Code**
- Checked shelter [by wind direction](docs/atmosphere/4b-local-winds.md#shelter-by-wind-direction--29-december-2026). Mountains slow the wind on both sides, and the surface wind serves as well as 850 hPa.
- The owner approved one revision, registered at `c07d63d` and [scored once](docs/atmosphere/4b-local-winds.md#revision-results--29-december-2026). It misses only average speed at eastern mountain edges (0.72 → 0.73 m/s).
- Next, if accepted: 4B-2, `REVISED` in `local_4b.py` to C#. No game code changed. Local main, unpushed.

**4B-2 built / 4B-3 next / 29 December 2026 / Claude Code**
- The owner accepted the 4B-1 revision. The [C# version](docs/atmosphere/4b-local-winds.md#4b-2-results--29-december-2026) matches Python at 52 places, and rain, sky, typhoons and every 4A comparison are unchanged.
- Missed once: 7–8 ms against 5 for one colony's year while .NET warms up, 0.4 ms after that.
- 4B-3: read each colony's nearby tiles (hills, height, water, seasonal temperature, rounded as saves round them), pass them to `AtmosphereWorld.Year` off the main thread, and use `LocalMs` in `AtmospherePatches.SetWind`. Then one windowed scenario. Not connected to the game yet. Local main, unpushed.

**4B-3 built, one check open / 29 December 2026 / Claude Code**
- Colony maps use the [local wind](docs/atmosphere/4b-local-winds.md#4b-3-results--29-december-2026) while the new weather box is ticked. Clouds keep the region's. One windowed launch: every new wind check passed and the console repeats all hours.
- Open: the scenario ended as failed, because its 1.1 wind check compared across a reload, which changes the game's own noise. The check is corrected and built, not run. A second launch needs the owner's approval. 4B closes after that, or if the owner accepts it as it is.
- Next after 4B: follow section 5. Local main, unpushed.

**4B-3 second launch / 29 December 2026 / Claude Code**
- The corrected 1.1 wind check and every other wind check pass. The scenario ended as failed on memory alone: 106.5 MiB against 100, after 93.5 with the same mod code. [Details](docs/atmosphere/4b-local-winds.md#4b-3-second-launch--29-december-2026).
- Open: the owner's decision on that reading. If accepted, 4B is closed and 4C (Codex) is next, starting with its phase gate. Local main, unpushed.

**4B closed / 4C next / 29 December 2026 / Claude Code**
- The owner accepted the 106.5 MiB memory reading and closed 4B. Accepted with it: one missed 4B-1 speed mark, shelter strength as a design choice, and 7-8 ms once while .NET warms up in 4B-2.
- **Review first:** no other tool has reviewed `fc7e385..0a072b9` (4A closing fix) or 4B (`git log --grep=4B`). Start with [LiveAtmosphere](src/Game/LiveAtmosphere.cs), [PlanetsmithWorldTiles](src/Game/PlanetsmithWorldTiles.cs) and [AtmosphereLocalWind](src/Climate/AtmosphereLocalWind.cs).
- **For 4C:** the hooks are in [AtmospherePatches](src/Patches/AtmospherePatches.cs). Rain bans already hold live rain back. Write the plan and wait for the owner's approval before code.
- **Left for later:** turbine balance, including very calm closed valleys (4F), drifting cloud shadows (4D). Local main, unpushed.

**4C planned / awaiting owner / 29 December 2026 / Antigravity**
- Reviewed `fc7e385..0a072b9` (4A closing) and `0a072b9..bbfa1da` (4B) read-only: clear, no blocking defects (`13,820` `Climate.Tests`, `52/52` `Parity -- local`, `1,440/1,440` `Parity -- game`, all hashes verified).
- Wrote [4C plan](docs/atmosphere/4c-storyteller-authority.md): per-map authority and reasons, vanilla protections, external mod yield, live temperature phase, and T3 reversal-mirroring / 2× wet→dry fade fixes.
- Owner decides: approve plan + 2× wet→dry fade, drought holding + first-8-day `SnowHard` downgrade, and folding two minor 4B review cleanups into 4C-1.
- Plan only; no `src/`, `tests/`, `Mod/`, builds, or game launches. Local `main`, unpushed.

**4C closed / 4D next / 29 December 2026 / Antigravity**
- Owner approved all three 4C recommendations. Implemented 4C-1 at `afd65c8` (per-map `AtmosphereAuthority`, pure `WeatherTransitions`, external mod yield, live temperature phase, `ProtectLargeFires`/`ProtectDroughts`/world `preventRain`/`WeatherCommonalityFactor` checks, reversal mirroring, 2× wet→dry fade, and both 4B review cleanups).
- Verified: Release builds 0 warnings/errors, `Climate.Tests` `13,820 passed, 0 failed`, `Parity -- local` `52/52` match (accepted `7.78 ms` JIT warmup), and windowed `atmosphere-authority.feature` (`pickle-ryjkgjrm`, **1/1 passed**, `0` errors, `+0.95 µs`/colony, 1 h reversal `0.6248 → 0.6250` at age `1500`, `Rain → Clear` perceived at `1,640` ticks and `0` at `1,998` ticks across mid-fade reload). [Results](docs/atmosphere/4c-storyteller-authority.md#4c-1-and-4c-2-results--29-december-2026).
- **For 4D / 5A:** read per-map state via `AtmosphereAuthority.Read(map)` (`Mode`, `Reason`, `Planned`, `Applied`). `AtmospherePatches.ShadeSky` and `NameOvercast` already skip while `Yielding`.
- **Next:** **4D (Claude Code)** — clouds, shadows and directional effects (write plan and wait for owner approval before code). Local `main`, unpushed.

**4C reviewed, fixed and closed / 4D next / 29 December 2026 / Claude Code**
- Reviewed 4C before 4D and found two bugs: relief rain in large fires stopped after one tick, and planned snow between -0.5 and 1 °C became clear sky or rain. The owner asked for both to be fixed first.
- Both are [fixed](docs/atmosphere/4c-storyteller-authority.md#review-and-fixes--29-december-2026). `Climate.Tests` 13,820 passed, and one windowed run (`pickle-ywfkusdp`) passed 1/1 with new checks for both. The 4C record is corrected: six launches before the review, and a tiny rain fade miss that is harmless.
- `AuthorityReason.TemperatureFallback` no longer exists. For Pickle runs, link `Mod/` into `RimWorld.app/Mods` first, or the game loads the Workshop copy.
- **Next:** 4D (Claude Code). Write the plan and wait for the owner's approval before code. Local `main`, unpushed.

**4D planned / awaiting owner / 29 December 2026 / Claude Code**
- Wrote the [4D plan](docs/atmosphere/4d-clouds-shadows.md). At the owner's direction it starts from a list of the clouds we show, then says which ones cast a shadow. Phase gate: nothing open.
- Revised the same day to NOAA's ten cloud types. The map shows six looks, and one shared rule will name the types for both the shadows and the 5A HUD, with everyday names for low-tech colonies. Rain and snow lean with the local wind. Found on the way: typhoons pass on no wind direction, so 4D-2 adds it.
- Owner decides: the cloud list, moving world map clouds to 5D, and leaving blowing dust out. The owner also approves the shadow look after 4D-1.
- Plan only. No code, builds or launches. Local `main`, unpushed.

**4D approved, 4D-1 built / awaiting the look / 29 December 2026 / Claude Code**
- The owner approved the [4D plan](docs/atmosphere/4d-clouds-shadows.md), with world map clouds moved to 5D and blowing dust left out. They added that clear sky must be common, cloud must match the weather, and no type may fill a quadrum without cause. A count at ten places supports this, and 4D-2 has a mark for it.
- 4D-1 draws six test skies (`CloudPattern`, `CloudShadows`). Three windowed launches passed, and `Climate.Tests` gives 13,820 passed, 0 failed. [Results](docs/atmosphere/4d-clouds-shadows.md#4d-1-results--29-december-2026).
- **Next:** the owner judges the look. Then 4D-2 connects live weather. Local `main`, unpushed.

**4D-2 built / 29 December 2026 / Claude Code**
- The owner approved the looks, and the live weather now draws them. [Results](docs/atmosphere/4d-clouds-shadows.md#4d-2-results--29-december-2026): `Climate.Tests` 13,820 passed, windowed run `pickle-8ntwb3os` passed 1/1, seven launches in all.
- Owner rule for 5D: planet clouds and each colony's sky must tie in. Draw both from the same moving systems, with no random variety of their own. [Rule](docs/atmosphere/4d-clouds-shadows.md#one-sky-for-the-planet-and-the-colony).
- Memory passed the 100 MiB mark in two of seven runs (up to 108). Checked in 4D-3: runs before the clouds varied just as much.
- **Next:** 4D-3, rain and snow that lean with `LocalFrom` and `LocalMs`. Local `main`, unpushed.

**4D-3 built / awaiting the look / 29 December 2026 / Claude Code**
- Rain and snow slant with `LocalMs` and `LocalFrom`. [Results](docs/atmosphere/4d-clouds-shadows.md#4d-3-results--29-december-2026): `Climate.Tests` 13,820 passed, `pickle-870x3uym` passed 1/1, five launches.
- **Next:** the owner judges the look, then 4D-4, the final two-colony scenario. It should include rain at both colonies, a sunshower, a front, night, dusk, and saving and reloading. Local `main`, unpushed.

**4D-3b built / awaiting the look / 29 December 2026 / Claude Code**
- The owner asked whether 1.1's storm looks are used. None were, and thunder was in no later step. All are connected through `StormLooks`. [Results](docs/atmosphere/4d-clouds-shadows.md#4d-3b-results--11s-storm-looks--29-december-2026): `Climate.Tests` 13,820 passed, `pickle-u8egaauh` passed 1/1, six launches.
- Owner decision reversed: dust storms are in. 4F must balance lightning fires, storm wind on turbines, dimming and heavier snow.
- After the owner's first look: rain tints halved, coastal rain grey, layers keep up at high speed. `pickle-7ugnweij` passed 1/1. Then light, normal and heavy rain, and cloud shadows for dry lightning. Light rain is a drizzle of the game's small streaks, the owner's choice. `pickle-dk2psdzk` passed 1/1. The owner approved coastal rain and dry lightning.
- **Next:** the owner judges the looks, then 4D-4, with a real change from one storm look to another added. Memory on watch (up to 112.6 MiB). Local `main`, unpushed.

**4D-4 passed / awaiting the owner's look / 29 December 2026 / Claude Code**
- `pickle-u0vp08bj` passed 1/1: whole storms, sunshower, front, night, two raining colonies, forced weather, reload, switching off. [Results](docs/atmosphere/4d-clouds-shadows.md#4d-4-results--29-december-2026).
- Owner decision: rain need not open or close with a drizzle. The model's own variety stays.
- **Next:** the owner's look closes 4D. Then the Phase Gate for the next stage. Local `main`, unpushed.

**4D closed / 4E next / 29 December 2026 / Claude Code**
- The owner approved the storms and skies and closed 4D ([record](docs/atmosphere/4d-clouds-shadows.md)). Phase check of 4A to 4D: nothing open. Status only: accepted 4A speed and memory misses, memory on watch (98.6 to 112.6 MiB, 100.0 in the last run), the single 674 ms tick to look for in 4E's long sessions, and the earlier deferrals.
- **For 4E (Antigravity), a visual and readability review.** Not seen in 4D: shadows fading at dusk, squalls, the extreme desert's orange sandstorm, looks at high game speed, and other visual mods. Also judge whether colonists stay easy to see in typhoons and thunderstorms, and whether constant shadow movement tires the eye.
- **To run the looks:** link `Mod/` into `RimWorld.app/Mods` first, then `storm-looks.feature`, `rain-levels.feature` or `cloud-final.feature`. Clips go to `.local/atmosphere/4d/looks/`. Judge the picture itself: rain once vanished while every setting was right.
- **For 4F:** lightning fires, storm wind on turbines, storm dimming on crops and solar panels, and heavy snow from 2 mm/h.
- **Next:** 4E writes a short plan and waits for the owner's approval. Local `main`, unpushed.

**4D review fix complete / 29 December 2026 / Codex**
- Owner approved fixing the three shared checkboxes before 4E. WeatherSettingsWindow enables storm colors, darker storms and heavier thunderstorm rain when either model is selected. Updated the StormSwitches comment. Runtime behavior and 1.1-only controls are unchanged.
- `/opt/homebrew/opt/dotnet@10/bin/dotnet build src/LocalWeather.csproj -c Release` passed with 0 warnings and 0 errors. Tier 0 UI change. Skipped regression tests, Pickle and live UI checks.
- Next is the 4E entry check and review plan on local main.

**4E planned / awaiting owner approval / 29 December 2026 / Codex**
- Gate clear through `45fc547`. Reviewed the 4D diff, saved reports and checkbox fix. No open PRs. Tier 0 skips, accepted misses, deferrals and performance watch items are listed in the [4E plan](docs/atmosphere/4e-readability.md).
- Proposed a review of pawn visibility, dusk, squalls, orange sandstorms, high speed, comfort and one visual mod. Planning only. No new game runs.
- After approval, Antigravity reviews the handoff diff and inventories the 4D frames before filling gaps. Local main, unpushed.

**4E deferred by owner / 4F planned / 29 December 2026 / Codex**
- Owner chose colony play after development and player feedback for 4E. Keep 5B and 6F, with visual mod compatibility in 6D. No 4E runs required.
- Gate clear through `f8bfdf0`. Reviewed the documentation-only handoff. Existing accepted misses, Tier 0 skips and deferrals stand.
- [4F plan](docs/atmosphere/4f-gameplay.md) covers wind power, gusts, turbine direction, lightning fires, dimming and heavy snow. No code, builds or launches. Local main, unpushed.
- Next after approval is 4F-1 with Codex, starting with installed rules and saved 4B data.

**4F plan revised / awaiting owner approval / 29 December 2026 / Codex**
- Owner requested three coastal grassland comparisons and Vanilla, Balanced and Realistic settings. [Revised plan](docs/atmosphere/4f-gameplay.md) separates the test setups from the player controls.
- Checked installed 1.7 generator classes and XML, Odyssey Grasslands, 1.2 wind and glow hooks and a passive-yaw reference. Angle outputs are calculations. No builds, probes or simulations.
- Proposed independent selectors, Balanced wind and Vanilla solar. Next is owner review before 4F-1 measurements.

**4F-1 started / 29 December 2026 / Codex**
- Gate clear through `20f445a`. Owner approved a ±45° margin for both wind modes. Updated the [4F plan and preliminary results](docs/atmosphere/4f-gameplay.md) and wind proposal. No runtime changes.
- Inspected RimWorld 1.7.5041 rev1065 classes and XML. Ran `python3 .local/atmosphere/4f/survey.py` on the 4B export and 4D save. Full thunder sets at least 2,875 W on a clear, working turbine even at minimum base wind.
- The three matched annual measurements remain open. No builds, probes or launches. Await owner approval for the three windowed map simulations before proceeding. Local main, unpushed.

**4F-1 baseline complete / 29 December 2026 / Codex**
- [Three 60-day repeats](docs/atmosphere/4f-gameplay.md#4f-1-measured-results--29-december-2026) passed 1/1 each. 43,200 samples, no exposure or unexplained battery discharge. Excluded earlier attempts are documented. Local main, unpushed.
- [Observer and replay commands](tests/PowerBaseline/README.md). Release builds clean. No shipped code changes. Estimated Balanced directional losses of 3.3% and 25.5% on the two axes at this coast.
- Owner prefers annual energy and player experimentation over further battery or placement testing. No extra launches. The 4F-2 settings are still a proposal. Check the gate and review this diff before implementation.

**4F-2 turbine settings / 29 December 2026 / Codex**
- Clear through `19ac383`. Added Vanilla, Balanced (default) and Realistic for stock turbines on live 1.2 maps, with prevailing and seasonal placement hints. Left solar and storm dimming unchanged.
- [Saved coastal comparison](docs/atmosphere/4f-gameplay.md) estimates east–west annual generation of 1,839, 1,549 and 32 kWh respectively. Realistic is a demanding opt-in.
- Release build, focused turbine check and translation XML checks passed. No new launches or live hook, settings reload or UI verification. Local main, unpushed.
- Next is the gate and diff review before 4F-3 storm consequences. Leave further charging and placement experiments to players.

**4F-2 direction-only revision / 29 December 2026 / Codex**
- Owner chose stock wind speed for all three turbine modes. Only direction differs. Balanced remains the default and both directional modes retain the ±45° margin.
- [Saved 60-day replay](docs/atmosphere/4f-gameplay.md) estimates east–west Vanilla / Balanced / Realistic at 1,839 / 1,718 / 1,560 kWh. This supersedes the initial speed-based estimates.
- Release build passed with zero warnings or errors. Focused turbine checks and translation XML validation passed. No new game launches or live UI verification.
- 4F-3 paused during the wind discussion. Review this diff and the gate before resuming. Local main, unpushed.

**4F-2B controls and tile summary complete / 29 December 2026 / Codex**
- Gate clear through `b30209e`. Owner approved independent speed and direction sliders and wants poor wind sites visible beside temperature in the Weather tab summary.
- [Offline audit](docs/atmosphere/4f-gameplay.md) found 22 of 24 Earth fixtures below the ERA5 sample, averaging 1.79 m/s regionally and 1.78 locally against 3.18. Saved energy comparisons for 1, 2 and 3 kW machines.
- No runtime changes, new simulations or tests. Accuracy remains unresolved. Review regional wind before speed controls and pre-settlement suitability estimates. 4F-3 stays paused.

**4F-2B provisional generation / 29 December 2026 / Codex**
- Owner deferred the Phase 1 wind investigation until the features are complete. Added the [6C review](#planet-calibration-last) and kept atmospheric and terrain code unchanged.
- Separate three-position turbine sliders keep Vanilla speed and the saved direction (Balanced by default). [Calibration and results](docs/atmosphere/4f-gameplay.md#provisional-turbine-settings-and-6c-review) use a provisional curve. Recheck after any underlying wind change.
- Release build and focused turbine checks passed, including nine combinations. Three translation files parsed. No new game launches, visual or save round-trip checks.
- Weather tab suitability beside temperature remains open in 4F-2B. 4F-3 remains paused. Local main, unpushed.

**4F-2B Weather tab wind summary complete / 29 December 2026 / Codex**
- Gate clear through `650ebd1`. Wind follows temperature in slot two for selected and pinned sites. The 1.2 preview estimates the better turbine orientation, average speed and seasonal winds.
- [Verification and limits](docs/atmosphere/4f-gameplay.md#weather-tab-wind-summary--29-december-2026). Release build, three translation sets and focused checks passed. Saved colony wind agreed on prevailing sector and site classification for all nine combinations. No live UI or timing checks.
- Revisit ordinary-year estimates and the poor-site threshold with wind calibration in 6C. Earlier skips and deferrals stand. Next is gate and diff review before 4F-3. Local main, unpushed.

**4F-2B wind card revision / 29 December 2026 / Codex**
- The 1.2 card describes wind strength beside temperature. The tooltip identifies the vanilla turbine and shows average watts or retained power. The earlier screenshot predates this revision.
- Release build passed with zero warnings or errors. All three WeatherPanel XML files parsed. Tier 0 skipped regression and in-game checks.
- Owner deferred modded turbine compatibility. No change to wind or power calculations. 4F-3 remains paused.

**4F-3 storm comparisons complete / Gate D awaiting owner / 29 December 2026 / Codex**
- Entry check clear through `380b49e`. No open PRs or reported remote checks. Earlier skips, accepted misses and deferrals stand, including 4E.
- [Five saved-input years](docs/atmosphere/4f-gameplay.md#4f-3-results--29-december-2026) cover lightning, dimming and snow. Fire losses, actual harvests and pawn travel remain unmeasured. No live simulations or gameplay changes.
- Recommend retaining current settings. Stop at 4F per owner. Gate D is pending and no subsequent stage has started.
- Owner accepted storm dimming as designed. Players manage additional light changes from mods such as Realistic Axial Tilt. Rain-related fertility bonuses from other mods may offset some growth losses. The light comparison does not predict net harvests for those combinations.

**4F review fixes & live verification complete / Gate D ready / 29 December 2026 / Antigravity**
- Fixed the three scoped 4F defects: `TurbinePlacement.Draw()` font/anchor save-restore and moved below colonist bar (`y = 112f`), `TurbineWind` transpiler non-null and zero-match guard, and missing `LocalWeather_WindFrom` in JP/ZH. Updated stale 4F-2 headers in `4f-gameplay.md` and Phase 4 status.
- Release builds of `LocalWeather`, `LocalWeather.Steps`, and `Climate.Tests` passed (0 warnings/errors); `turbine`, `wind-preview`, and all 10 translation XML checks passed.
- Windowed `atmosphere-turbines.feature` (`pickle-nsvsjir0`, `1/1 passed`, exit `0`, `14.1 s`, memory watch `107.2 MiB`) verified live `CompPowerPlantWind` across 5 speed/direction pairs within `0.4 W`, settings round-trip + legacy `turbinePower` migration, and both screenshots (`turbine-placement.png`, `weather-tab-wind.png`). [Details](docs/atmosphere/4f-gameplay.md#4f-review-fixes-and-live-verification--29-december-2026).
- Ready for owner **Gate D** decision on 4F-3 lightning and 2 mm/h heavy snow (storm dimming already accepted). Local `main`, unpushed.

**Gate D passed / Phase 5 (5A) ready for Claude Code / 29 December 2026 / Antigravity**
- Owner passed **Gate D** and closed Phase 4: storm dimming and lightning accepted as-is; `WeatherTransitions.HeavySnowMm` raised from `2.0` to `3.0 mm/h` (`StormLooks` whiteout range aligned; `WeatherTransitionsChecks` updated) after the 6-city ERA5-adjusted 1.2 vs 2010–2019 Open-Meteo ERA5 snow comparison (`.local/atmosphere/4f/snow/`).
- Tier 0 verification: Release builds of `LocalWeather` and `LocalWeather.Climate.Tests` (`0` warnings/errors) and `Climate.Tests` (`13,820 passed, 0 failed`). No game launch.
- Watch items/deferrals carry forward: `98.6–112.6 MiB` memory watch (`107.2 MiB` last run), isolated `674 ms` tick, 4E deferred to colony play/feedback, `HeavySnowMm`/`WhiteoutMs`/wind/turbine recalibration in 6C, floods/eye in 5C, world clouds in 5D, full localization in 6B.
- **Next (5A · Claude Code, fresh session):** review `7aa5fa9..HEAD`, run the Phase Gate, and write the 5A plan (smaller vanilla-styled tooltip-driven movable HUD at top of screen, `puffs`/`grey`/`dark_bank` separation, `Yielding`/`Held` badge, field guide) for owner approval before code. Local `main`, unpushed.

**5A-1 complete / 5A-2 ready for Claude Code / 29 December 2026 / Antigravity**
- Codex skipped for 5A due to quota; Antigravity took 5A-1 and Claude Code owns all graphics, textures, HUD layout, and the `LearningReadout` shift in 5A-2 ([spec](docs/atmosphere/5a-hud.md)). Field Guide deferred to Weather Tech add-on.
- Added pure zero-allocation `src/Climate/SkyReadout.cs`, `Mod/Languages/English/Keyed/SkyHud.xml` (approved everyday names: `Altocumulus` = `Mackerel sky`, `Cirrocumulus` = `Rippled high clouds`), persisted `SkyHudX`/`SkyHudY` in `LocalWeatherSettings`, and `tests/Climate.Tests/SkyReadoutChecks.cs`.
- Verified: Release builds of `LocalWeather`, `Climate.Tests`, and `LocalWeather.Steps` (`0` warnings/errors), `Climate.Tests` (`13,820 passed, 0 failed`), English XML parity (`473` unique keys, `101/101` resolved). No game launch in 5A-1.
- **Next (5A-2 · Claude Code, fresh session):** review `2aafe68..HEAD`, build the 6-family custom weather-silhouette 3-layer icon set across `Hud/` and `Panel/` (5 drawn in 5A-2: curved-horizon sky dome, 4-point compass rose, wide raindrop, short-ray sunburst, rounded red warning triangle; inward-arrows Pressure reserved for Weather Tech; zero Biotech shapes reused + 3 universal modifiers `▲`, `▼`, `🔒`; work systematically: 5 active frames → 3 corner modifiers → glyphs one family at a time → HUD wiring) and `src/UI/LiveSkyHud.cs` as a `200 × 72 px` 3-icon row (Clouds · Current Condition · Wind, zero face text; Slot 2 always shows active weather/event icon under `Held`/`Yielding`, `WindShifted` in tooltip) docked top-right with `LearningReadout.LearningReadoutOnGUI()` shifted beneath it, then hand off to Antigravity for 5A-3 windowed verification. Local `main`, unpushed.

**5A-1 reviewed and fixed / 5A-2 next / 29 December 2026 / Claude Code**
- Gate clear for Phases 1–4 through `ab48eb8`. No open PRs. Existing deferrals and watch items stand.
- Fixed three `SkyReadout` bugs with owner approval: planned instead of resolved rain or snow, rain vanishing when a ban begins, and a surface wind direction given for upper cloud ([details](docs/atmosphere/5a-hud.md#5a-1-review-fixes--29-december-2026--claude-code)).
- Release build clean and `Climate.Tests -- sky-readout` passed. Full suite, Steps build and game not run.
- **Next:** 5A-2 as specified above. Owner may still choose the early "Thunderstorm" wording. Local `main`, unpushed.

**5A-2 started / frames awaiting owner / 29 December 2026 / Claude Code**
- Vanilla window colours only, by owner decision. HUD wind words now match the Weather tab. Five frame drafts and a preview are ready ([progress](docs/atmosphere/5a-hud.md#5a-2-progress--29-december-2026--claude-code)). Build and `sky-readout` check passed.
- 30 December: owner kept the frames, in Biotech-style shading. Six redrawn, Pressure included.
- 30 December: graded frames and the menu section background locked. Corner marks and Wind drafted.
- **Next:** owner reviews Wind, then Light, Moisture, Hazards and Sky symbols, then `LiveSkyHud`. Local `main`, unpushed.

**5A-2 complete / 5A-3 ready for Antigravity / 30 December 2026 / Claude Code**
- Owner locked every icon family. Built `SkyIcons`, `WeatherIcons` and `LiveSkyHud`, moved the Learning Helper below the HUD, and switched the Weather tab to the shared `Icons/` folder ([results](docs/atmosphere/5a-hud.md#5a-2-results--30-december-2026--claude-code)).
- Added a crossfade and warning pulse at the owner's request. The HUD now waits for the game's own label before showing rain or snow.
- Release builds clean, `sky-readout` passed, `sky-hud.feature` 1/1 windowed. Full suite not run.
- Owner approved the result after larger Weather tab icons, HUD glows and a HUD size slider with a smaller Steam Deck default were added.
- **Next (5A-3 · Antigravity):** review this diff, then check the untested items listed in the results. Japanese and Chinese text stays in 6B. Local `main`, unpushed.

**5A-3 complete, 5A closed / 5B ready / 30 December 2026 / Antigravity**
- Fixed both 5A-2 review bugs in `src/UI/LiveSkyHud.cs` (`Box.Show` fresh timer reset before equality check; `ClimateAdjustment` padlock tooltip label) ([details](docs/atmosphere/5a-hud.md#5a-3-review-fixes-and-verification--30-december-2026--antigravity)).
- Release builds clean (`0` warnings/errors); full `Climate.Tests` `13,820 passed, 0 failed`. Windowed `sky-hud-5a3.feature` (`pickle-x6gwdcvj`) passed **1/1** (exit `0`), with all 9 screenshots visually verified (`night`, natural `snow`, `climate-adjuster`, `forced-padlock`, `tornado-warning`, coast `typhoon-warning`, `locked`, `uiscale-125`, `weather-tab-compare`) plus `SkyHudSize` save/load/clamp/reset.
- Owner locked 1.2 Sky HUD tooltips at the **middle level** (high-level instrument readouts reserved for Weather Tech via `WeatherInformation`). Real-mouse drag/right-click & live hover remain manual-only; JP/ZH text stays in 6B.
- **Next:** **5B** (accessibility and shadow review). Local `main`, unpushed.

**5A-3 reviewed / 5B approved, 5B-1 next / 30 December 2026 / Claude Code**
- Both 5A-3 code fixes hold. [Record corrected](docs/atmosphere/5a-hud.md#5a-3-record-corrections--30-december-2026--claude-code): larger interface scales were never tested, and one failed launch was missing.
- Fixed the outdated typhoon and rain ban checks in `LiveAtmosphereSteps`. Release builds clean and `sky-readout` passed. `atmosphere-live.feature` has not been rerun.
- [5B plan](docs/atmosphere/5b-accessibility.md): offline colour and wording checks, three small fixes, then one windowed launch.
- Status only: mouse checks deferred by the owner until the mod is finished, earlier deferrals and watch items stand. No open PRs.
- **Next (5B-1 · Antigravity, fresh session):** the owner approved the 5B plan and its cloud wording. Review `597de1b..HEAD`, then start the offline checks. Local `main`, unpushed.

**5B-1 complete / two owner choices before 5B-2 / 30 December 2026 / Claude Code**
- Claude Code took 5B-1 at the owner's request. [Results](docs/atmosphere/5b-accessibility.md#5b-1-results--30-december-2026--claude-code): shapes, letters and flashing pass. Red arrows are faint, and three kinds of tooltip and icon mismatch cover 237 of 2,880 hours.
- Added `tools/icons/check.py` and a `words` mode in the parity tool, which matched both saved colony years exactly. No mod change, regression tests or launch.
- **Next:** the owner decides on the rain cloud icon and brighter red arrows, then 5B-2. Local `main`, unpushed.

**5B-2 complete / 5B-3 next / 30 December 2026 / Claude Code**
- Owner rule: the Sky icon shows the cloud over the colony now and what falls from it. [Results](docs/atmosphere/5b-accessibility.md#5b-2-results--30-december-2026--claude-code): sunless raining cumulus, brighter red arrows, matching cloud words, HUD size that ignores the interface scale, and a cloud shadow checkbox.
- Release builds clean, `sky-readout` passed, and the 237 mismatched hours are gone in the same two colony years. Not run in the game.
- **Next (5B-3):** the one approved windowed launch in the [5B plan](docs/atmosphere/5b-accessibility.md#5b-3--one-look-in-the-game). Add a raining cumulus to its views. Local `main`, unpushed.

**5B-3 complete / 5C next / 30 December 2026 / Claude Code**
- One windowed launch passed 1/1 with no errors logged (`pickle-rkkim3i9`). [Results](docs/atmosphere/5b-accessibility.md#5b-3-results--30-december-2026--claude-code): larger interface, dusk, night, snowy ground, 3x speed, checkbox, puffy cloud rain and a typhoon in rain all look right.
- Corrected the HUD size example: the game refuses 125% at 1600 x 900, so the old bug needed an enlarged interface 768 to 800 px tall.
- The owner approved the raw dusk and 3x clips on 30 December 2026, which closes 5B. The Learning Helper can cover the top of a long alert list, left as is.
- **Next (5C · Codex, fresh session):** fronts, typhoons and tornado integration, including the carried flood chances. It has no detailed plan yet. Run the Phase Gate and review `735aba8^..HEAD` first. Local `main`, unpushed.

**5C-2a complete / 5C-2b next / 30 December 2026 / Codex**
- Reviewed `735aba8^..ebf23b4`. No open earlier gates or PRs. Owner deferred 5C-1 to extratropical cyclones and narrowed 5C-3 to trigger verification. [Approved plan and evidence](docs/atmosphere/5c-typhoons.md).
- Climate and game weather now resolve a passing eye between hours. The Sky HUD warns of returning winds. Release runtime and steps built cleanly and `typhoon-passage` passed. Live check in 5C-5.
- Next (Claude Code, fresh session) review the diff from `ebf23b4` and check the gate before 5C-2b. Keep the owner-approved damage pattern fixed for the entire typhoon, including after breaches. Edge weighting remains proposed. Local main, unpushed.

**5C-2a compass correction / 5C-2b planning / 30 December 2026 / Codex**
- Owner approved the review fix. The HUD compass now follows live local wind while sky and precipitation retain their hourly rules. [Evidence and damage decisions](docs/atmosphere/5c-typhoons.md).
- Release runtime built cleanly and `sky-readout` passed. Live reversal remains in 5C-5. No wind damage implemented.
- Next review the hourly damage proposal with the owner. Ignore young trees and fences as shelter. Keep the fixed pattern through repairs and recompute exposed edges.

**5C-2b complete / 5C-3 next / 30 December 2026 / Codex**
- Reviewed `b9ac6dc..39c69b2` after the approved compass fix. Gate clear, no open PRs. Owner chose option B and variable 5–20% scattered coverage. [Implementation and evidence](docs/atmosphere/5c-typhoons.md#5c-2b-evidence).
- Added wind damage rules, map visits and settings. Runtime and steps built cleanly, English XML parsed and `wind-damage` passed. In-game verification and timing remain in 5C-5.
- Next (Antigravity, fresh session) review the diff from `39c69b2` and gate before 5C-3. Connect the existing flood trigger without recalibration. Local main, unpushed.

**5C-2b Realistic tuning / 30 December 2026 / Codex**
- Owner approved [240 HP at 80 m/s](docs/atmosphere/5c-typhoons.md#hourly-damage) before shelter and edge multipliers. Balanced and roof rules unchanged.
- `/opt/homebrew/opt/dotnet@10/bin/dotnet build src/LocalWeather.csproj -c Release --no-restore -p:UseSharedCompilation=false` passed with zero warnings or errors. Regression and gameplay tests skipped per Tier 0.
- Next remains 5C-3 after handoff review and gate. Local main, unpushed.

**5C-2b Balanced tuning / 30 December 2026 / Codex**
- Owner approved 40% of the [Realistic curve](docs/atmosphere/5c-typhoons.md#hourly-damage) before rounding. Eligibility thresholds, scattered pattern and roof rules unchanged.
- `/opt/homebrew/opt/dotnet@10/bin/dotnet build src/LocalWeather.csproj -c Release --no-restore -p:UseSharedCompilation=false` passed with zero warnings or errors. Regression and gameplay tests skipped per Tier 0.
- Next remains 5C-3 after handoff review and gate. Local main, unpushed.

**5C-3 complete / 5C-4 next / 30 December 2026 / Codex**
- Reviewed `39c69b2..300061c`, no blocking findings or open PRs. Owner approved four rainfall bands and three units within six hours. [Flood trigger and evidence](docs/atmosphere/5c-typhoons.md#5c-3-evidence).
- Connected live typhoon rain to the existing odds and Odyssey checks. Release builds clean and `typhoon-flood` passed. Pre-load weather overrides cannot be reconstructed. Live flood and duplicate check in 5C-5.
- Next (Codex, fresh session) review the diff from `300061c` and gate before 5C-4. Local main, unpushed.

**5C-3 review correction / 30 December 2026 / Codex**
- Owner approved separating the rain and wind tracks and deferred historical weather overrides on reload to 6A.
- [Review evidence](docs/atmosphere/5c-typhoons.md#5c-3-review-correction--30-december-2026) covers clean Release builds and `typhoon-flood` including overlap and reconstruction. No game launch.
- Next 5C-4 after gate, using live wind thresholds. Local main, unpushed.

**5C-4 complete / 5C-5 next / 30 December 2026 / Codex**
- Reviewed 5C-3 including overlap correction `87279c1`. No open PRs. Pre-load flood overrides deferred by owner to 6A.
- [Live tornadoes and evidence](docs/atmosphere/5c-typhoons.md#5c-4-evidence) cover two wind thresholds per track and tile, existing tiers and shared 1.1 supercell rules. Release builds clean, `live-tornado` passed.
- Next Antigravity in a fresh session after owner approval. Review from `87279c1` and gate before the combined windowed check. Local main, unpushed.

**5C-1 to 5C-4 review fixes / ready for 5C-5 / 30 December 2026 / Antigravity**
- Reviewed `ebf23b4..e243fd9` and fixed all 6 findings with owner approval ([details](docs/atmosphere/5c-typhoons.md#5c-1-to-5c-4-review-fixes--30-december-2026)): roof lift exposure, `SampleEndTick` flood window expiry, 1.2 supercell `LiveStorms`/first-8-day gate, land/transition eyewall wind resolution, wind-damage barrier/conduit/wall-fallthrough fixes, and `TyphoonTornado` NaN heading guard plus `(Map, Id)` opportunity tracking.
- Release builds of `LocalWeather` and `LocalWeather.Steps` passed (0 warnings/errors). Focused `Climate.Tests` (`typhoon-passage`, `wind-damage`, `typhoon-flood`, `live-tornado`, `sky-readout`) all passed. No game launch or full suite.
- Ready for 5C-5 (combined windowed check). Local `main`, unpushed.

**5C-5 complete / awaiting owner review before 5D / 30 December 2026 / Antigravity**
- Windowed `typhoon-5c5.feature` (`pickle-u8e9gppr`, **1/1 passed**, game exit `0`, zero mod errors) verified 5C-2a (both eyewalls, calm eye, 180° reversal, Sky HUD), 5C-2b (nested/fixed scattered pattern, breach edge, shelter/cooler/mature/young/fence/grass/conduit, reversal, `None`/`Balanced`/`Realistic` roofs, `RoofRockThick`), 5C-3 (1 Odyssey flood at 3.0 units, no duplicate through final hour), 5C-4 (typhoon spin-ups capped at 2 + eye fade + switch off; 1.2 supercell first-8-day gate + single spawn + `RegionalStorms` fade), and `TyphoonDamage` Scribe round-trip. [Results](docs/atmosphere/5c-typhoons.md#5c-5-results--30-december-2026).
- Tick cost: baseline `0.319/13.865 ms`, damage `0.166/31.227 ms`, tornado `0.099/3.467 ms`. All 7 screenshots inspected under `.local/atmosphere/5c/verify/`. Earlier 4 attempts were harness-only fixes in `Typhoon5C5Steps.cs` (zero `src/` edits).
- Stop for owner review before **5D (Claude Code)**. Local `main`, unpushed.

**5C-4 supercell correction / ready for 5D / 30 December 2026 / Claude Code**
- Reviewed 5C-4 with its later fixes and 5C-5. Live supercells came about once in 770 years on suitable land because they needed 5 m/s of regional wind. The owner approved fixing this before 5D.
- Any rainy thunderstorm outside a typhoon can now bring one, at a provisional base chance of 0.7. The offline replay gives one in nine years, matching 1.1. [Evidence and limits](docs/atmosphere/5c-typhoons.md#5c-4-supercell-correction--30-december-2026). Release builds clean, `live-tornado` passed. No game launch.
- Status only: supercell funnel and longer stay to be seen in 5E, chance and peak tiers in 6C, Japanese and Chinese tooltips in 6B. Earlier deferrals and watch items stand. No open PRs.
- Next 5D (Claude Code). Local `main`, unpushed.

**5D-1 complete, not seen in game / 30 December 2026 / Claude Code**
- Gate clear through `61b8933`. [5D plan](docs/atmosphere/5d-presentation.md) revised with the owner: signs at 36 h, warning at 12 h as in 1.1, and the uncertain forecast kept for Weather Tech. World clouds show 230 km around a colony, or the whole planet from the ship and from a gravship in space.
- Typhoon signs and warnings now work with the new weather, and spiral cirrus runs ahead of the storm in the Sky HUD. Cirrus is only a hint, by owner decision. Release build clean, `typhoon-approach` passed. No game launch or full suite.
- Still wrong until 5D-2 and 5D-3: the landing screen shows 1.1 typhoons, and the Weather tab describes 1.1 rain and storms.
- Next 5D-2, typhoons on the world map and landing screen (Claude Code, or any harness). Local `main`, unpushed.

**5D-2 complete, not seen in game / 30 December 2026 / Claude Code**
- The world map and landing screen now show the new weather's own typhoons. The planet is worked out once in the background and handed to the starting game. [Evidence and limits](docs/atmosphere/5d-presentation.md#5d-2-results-30-december-2026). Release build clean, `typhoon-approach` passed. No game launch or full suite.
- Owner decided on 30 December 2026: no 8-day rule in the new weather.
- Next 5D-3, Weather tab, site choice and season letters (Claude Code). Local `main`, unpushed.

**5D-3 complete, not seen in game / 30 December 2026 / Claude Code**
- The Weather tab, Terrain line, outlook, season letters and API now describe the new weather. [Evidence and limits](docs/atmosphere/5d-presentation.md#5d-3-results-30-december-2026). Release build clean, `site-climate` passed. No game launch or full suite.
- Owner decided on 30 December 2026: hide the remaining 1.1 site filters while the new weather is ticked, and return to them after the wind review in 6C.
- Next 5D-4, clouds on the world map (Claude Code). Local `main`, unpushed.

**5D-4 complete, look approved by the owner on 30 December / 30 December 2026 / Claude Code**
- The world map shows the new weather's clouds: the whole planet from the ship or from space, and 230 km around a colony. [Evidence and limits](docs/atmosphere/5d-presentation.md#5d-4-results-30-december-2026). Release build clean, `planet-clouds` passed, `world-clouds.feature` 1/1 windowed. No full suite.
- Test setup: the game's `PlanetsmithLocalWeather` mod link is broken since the folder rename, so runs load the Workshop copy unless this checkout is linked in `RimWorld.app/Mods`.
- Next 5D-5, one combined windowed check (Antigravity, or any harness). Local `main`, unpushed.

**5D-5 complete, pictures approved by the owner on 30 December / 30 December 2026 / Claude Code**

- One typhoon followed windowed from the landing screen to its passing: same storm, strength and arrival everywhere. Signs from 36 h, warning at 12 h, 1.1 back with the box off. `pickle-ld47txy0` 1/1, no errors.
- Fixed the empty strip under the Weather tab's chart in the new weather (`Climograph.Height`). 1.1's layout is unchanged.
- Whole ticks took 0.19 ms in the new weather and 0.05 ms in 1.1, not a controlled comparison. Watch this in 5E.
- Not seen: pinned comparison, a real gravship, several colonies, hover text.
- Clouds now thin out steadily with zoom, 95% to 25% solid, at the owner's request (`pickle-89dfmv9i` 1/1). Next is 5E (Codex, owner's choice). Local `main`, unpushed.

**5E handoff to Codex / 30 December 2026 / Claude Code**

- 5D is finished and approved, with nothing blocking. Review `c3b5414` and `488b206` first. 5E has no written steps yet, only "gameplay and visual coherence", so agree a short checklist with the owner before running anything.
- Carried into 5E: see a storm tornado's funnel and its longer stay ([5C notes](docs/atmosphere/5c-typhoons.md)), and compare whole-tick cost with the box on and off at the same moment of the same colony.
- Never seen in the game: a pinned comparison in the Weather tab, a real gravship's view, several colonies at once, the hourly cloud fade, reloading mid-typhoon, and a colony's cloud circle with the new zoom fade.
- Not 5E: 6A flood history after a reload, 6B Japanese and Chinese, 6C wind, tornado and site filter calibration, HUD mouse checks after the mod is finished.
- To run: build `tests/Pickle.Steps`, then `sh .local/atmosphere/5d/clouds/run.sh <feature> '<log pattern>'` (local, ignored). It links this checkout into `RimWorld.app/Mods` for the run and removes the link after. Without the link the game loads the Workshop copy and Pickle finds no scenarios. `forecast-5d5.feature` is the best template.

**5D review fixes complete / 30 December 2026 / Codex**

- Reviewed 5D through `44a1aca`. Owner approved both fixes. `WorldCloudLayer` invalidates removed views, ignores outdated sight results and uses the zoom opacity during hourly fades.
- `/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore -p:UseSharedCompilation=false` built both projects with zero warnings or errors.
- `sh .local/atmosphere/5d/clouds/run.sh world-clouds.feature '5D-4'` windowed, `pickle-l1m2_r8g` 1/1, exit 0, no skips or flakes. The first assertion counted the cached ship view (`pickle-73czycpu`). Corrected it to check the colony tile at 230 → 0 → 230 km while paused.
- No full suite per scope. Stills follow the fade, so judge motion in 5E. Gate clear through 5D, no open PRs. Approved deferrals stand.

**5E proposed / awaiting owner approval / 30 December 2026 / Codex**

- [Checklist and exit criteria](docs/atmosphere/5e-coherence.md) follow the 5D review at `923a47d`. No new blockers, approved deferrals unchanged.
- Proposed order is matched saves and tick cost, player-facing checks, then evidence review with the owner.
- Planning only. No 5E code or runs. After approval, begin 5E-1 with the 5D coast.


**5E complete / Gate E awaiting owner / 30 December 2026 / Codex**

- Owner assigned all of 5E to Codex. [Evidence, commands, limits and pictures](docs/atmosphere/5e-coherence.md#results--30-december-2026). Shared the 5D coast and 5C setup with `coherence-5e.feature`. Only tests and documentation changed.
- Release build clean. Combined windowed `pickle-lp4pi3jc` passed 1/1 after two fixture corrections. Matched medians 0.2106 ms off, 0.1792 ms on. Same storm across reload, no repeat warning. Pinned sites, cloud transitions, two colonies and crewed orbit checked.
- The combined final funnel still was stale. Corrected frame waits and checked the fade alone in `pickle-4wwoskwn` (1/1). No full suite. Earlier approved deferrals stand.
- Recommend accepting Gate E. Await the owner's decision before 6A.


**Gate E passed / 30 December 2026 / Owner**

- The owner accepted the [5E results and measurement limits](docs/atmosphere/5e-coherence.md#results--30-december-2026) at `ea553dd`. Phase 5 is closed.
- Earlier approved deferrals stand. No performance tuning is planned from this comparison.
- Next is 6A (Codex), starting with the phase gate. No 6A work has begun.

**5E reviewed / Phase 6 plan proposed, awaiting owner / 30 December 2026 / Claude Code**

- Reviewed `44a1aca..c985fc8` against code, raw timings, logs and pictures. No mod defect and no fallback to 1.1 in either log. Release build clean. No game launch or other tests.
- Two items need the owner's word: the HUD clearing after a typhoon was pictured mid-fade (recommend one corrected windowed rerun before 6A), and the 5C-5 pictures are still marked as awaiting review. Tick cost is inconclusive and moves to 6D. [Details](docs/atmosphere/6-release-plan.md#entry-gate).
- [Phase 6 plan](docs/atmosphere/6-release-plan.md) proposes splitting 6B so translation follows 6C. 6A needs three owner decisions first: whether each save remembers its weather, how flood history survives a reload, and the API version.
- Next is 6A (Codex, fresh session) once both items are settled and the plan is approved. No 6A work has begun. Local `main`, unpushed.

**5E picture closed / Phase 6 direction set / 30 December 2026 / Claude Code**

- Owner approved fixing the clearing picture. `Coherence5ESteps.cs` now waits for the HUD's fade. Release build clean, windowed `coherence-5e.feature` 1/1 (`pickle-25um9edg`, exit 0). The typhoon icon clears. Test code only, no full suite.
- Owner decided: each save remembers 1.1 or 1.2 weather, recent typhoon rain is saved, the wind model is redone against ERA5, the checker covers Real Earth then default Planetsmith, and cold cyclones are evaluated for this release. [Updated plan](docs/atmosphere/6-release-plan.md).
- **Awaiting the owner before 6A:** the API recommendation (keep version 1, add one flag for the new weather) and the 5C-5 picture review.
- Also awaiting the owner: the 6C steps and cities, deciding on cold cyclones at the end of 6C-2, and rescoring typhoons before the checker.
- After approval, next is 6A (Codex, fresh session). No 6A work has begun. Local `main`, unpushed.

**Phase 6 plan approved / 6A assigned to Codex / 30 December 2026 / Claude Code**

- Owner approved the [Phase 6 plan](docs/atmosphere/6-release-plan.md) as written and accepted the 5C-5 pictures after a light look. Look again after 6C. This settles everything the previous handoff listed as awaiting the owner.
- Phase check clear: clean checkout, no open pull requests, nothing blocking 6A.
- Owner gave 6A to Codex. Claude Code only read the code. No 6A changes were made.
- For 6A: `NewWeather` is read straight from the settings in `LiveAtmosphere.Wanted`, four checks in `StormSwitches`, `TyphoonWindDamage` and the settings window. All of them need the save's own choice. The landing screen uses `Wanted` before a colony exists, so it follows the choice for new games. Many Pickle steps set `NewWeather` and call `SettingsChanged()` to switch a running game.
- Local `main`, unpushed.

**6A / complete / 30 December 2026 / Codex**

- Earlier gates clear. Added per-save weather, confirmed switching, plain map rain records, fallback notice and API v1 NewWeather. Updated settings, compatibility docs and Pickle switches.
- [Commands, profiles and limits](docs/atmosphere/6-release-plan.md#6a-results). Clean Release builds and XML. Offline record passed. Windowed API, migration and removal each passed 1/1. No full suite.
- Final label, spent-window tracking and cleanup edits received build and syntax checks only. Earlier approved deferrals stand.
- Next is 6B-1, Claude Code. Check the gate, review the save and API diff, then show the owner the settings mockup before building it. Local main, unpushed.

**6B-1 / complete / 30 December 2026 / Claude Code, reviewed by Antigravity**

- Phase check clear. Reviewed 6A, no defects. Built the approved settings mockup with the owner's changes: 1.2 options grayed out in 1.1, two version buttons, and a world cloud opacity slider.
- Antigravity review fix: `ResetDisplay()` returns early under `API only`, and `Reset storms` / `Reset display` buttons gray out while `API only` is on (`Reset all to Balanced` stays active). Owner accepted 6B-1 and authorized proceeding to 6C-1.
- [Results and limits](docs/atmosphere/6-release-plan.md#6b-1-results). Release build and XML clean, windowed look 1/1 (`pickle-vqr1vr05`). `settings.feature` updated but not run. No full suite.
- Next is 6C-1, Antigravity. Local main, unpushed.

**6C-1 / complete / 30 December 2026 / Antigravity**

- Downloaded approved WeatherBench 2 `0.25°` climate (`120` chunks, `1.5 GiB`: `2m_temperature`, `sea_surface_temperature`, `total_precipitation_24hr`), `128×64` full-year precipitation cross-check (`37 MiB`), and Open-Meteo `2010–2019` hourly ERA5 data (`13` new cities + `5` cold-cyclone `pressure_msl` series, `55 MiB`), reusing `5` saved cities.
- Added `tools/atmosphere/earth_6c1.py`, `run_6c1.py`, and `test_6c1.py` ([report](docs/atmosphere/6c1-earth-era5.md)). Global precip matches `128×64` full 366-day (`-0.02%`), zero city offset flags `≥0.4°`, tropical ocean mean SST `26.58 / 27.67 °C`, and `test_6c1` passed `199/199`. All frozen Phase 1–4 modules untouched.
- Next is **6C-2 (Codex, fresh session):** diagnose the unchanged model on `.local/atmosphere/6c1/earth_era5.{npz,bin}`, propose tolerances, and run the cold-cyclone study using `cities/cold_cyclone_pressure.json`. Local `main`, unpushed.

**6C-1 review / closed / 30 December 2026 / Codex**

- Owner approved the weighting fix and matching Halifax download. [Revised evidence](docs/atmosphere/6c1-earth-era5.md#review--30-december-2026) supersedes the earlier tile means, including tropical ocean 26.56 / 27.67 °C.
- Rebuilt with run_6c1 and passed test_6c1 199/199. Only terrain CSV changed among prior hashed outputs. No runtime change or game tests.
- Earlier phases clear, no open PRs. Prior approved deferrals and skips stand. Next 6C-2, offline diagnosis only.

**6C-2 / diagnosis complete, awaiting owner / 30 December 2026 / Codex**

- Reviewed 6C-1 and closed the approved corrections in 43be764. Earlier gates clear. No open PRs. Status-only items unchanged.
- [Commands, targets and results](docs/atmosphere/6c2-wind-diagnosis.md). Seed 0 offline Release replay, 320 terrain sites, four global dates, 11 calibration cities and five matched pressure records. No check-city scoring, runtime edits or game tests.
- Mean 2.26 vs 3.61 m/s. Lows change speed by <0.1 m/s in 92.2% of hours. Recommend ordinary variability first and no dedicated cold cyclones in 1.2.
- Stop for owner decision on targets, scope and cold cyclones. 6C-3 (Claude Code) has not started. Local main, unpushed.

**6C-2 follow-up / investigation complete / 30 December 2026 / Codex**

- Owner chose winter cyclones for 1.2 as a separate feature from ordinary wind recalibration. This supersedes the recommendation above. [Release plan](docs/atmosphere/6-release-plan.md#cold-cyclones).
- [Ordinary pressure trace and commands](docs/atmosphere/6c2-ordinary-pressure.md). Offline Release, seed 0, 158,400 calibration hours. Vector effect ≥0.1 m/s in 13.30% of hours, active mean gain 1.407 m/s, overall gain 0.187 m/s.
- No runtime changes, game tests or held-out scores. 6C-3 has not started. Await owner direction on ordinary wind scope and targets. Local main, unpushed.

**6C-2 formation investigation / complete / 30 December 2026 / Codex**

- [Experiments and commands](docs/atmosphere/6c2-formations.md). Ordinary passages averaged 4.70 per year across 320 sites and 9.62 in the midlatitude subset. 46.9% of sampled site-years had at most two.
- Offline Release, 11 calibration cities × 3 seeds × 10 years per case. Seed-0 control matched all 158,400 original regional speeds. Twice the formation chance with slower travel extended typical wind effects from 11.3 to 15.8 h. No runtime changes or game tests.
- Three New York storm windows missed the local 990 hPa screen. Keep the separate 1.2 winter cyclone work focused on tracked systems and local impacts.
- No coefficients selected. Await owner direction before 6C-3. Local main, unpushed.

**6C-3 / ready for Claude Code, not started / 30 December 2026 / Codex**

- Owner chose more frequent, slower ordinary systems. [Trial ranges, evidence and stop](docs/atmosphere/6-release-plan.md#6c-3--recalibration). Keep depth and lifetime unchanged initially. No coefficients selected.
- Claude Code, start fresh on main, check the gate and review `12b2c1e`. Begin with the [2× formation and two-thirds travel comparison](docs/atmosphere/6c2-formations.md). Keep seven check cities sealed until one candidate is locked. Stop for owner acceptance.
- [Owner’s bomb cyclone writeup](docs/atmosphere/winter-cyclone-reference.md) is saved for separate 1.2 work. No winter cyclone implementation in 6C-3.
- Gate clear, no open PRs. Prior approved deferrals and policy skips stand. Documentation and link checks only. Local main, unpushed.

**6C-2 review and layer check / complete, 6C-3 ready / 30 December 2026 / Claude Code**

- Reviewed 6C-2 through `f66cbd7`. Saved summaries reproduce exactly and no runtime code changed. Earlier phases clear, no open PRs, deferrals stand. No trial meets the proposed targets ([scores](tools/atmosphere/score_6c2.py)), mountainous tiles are 0.48 m/s too windy against a limit of 0.5.
- [Layer check](docs/atmosphere/6c2-layers.md) on one year of ERA5 (298 MB, owner approved). City surface wind rests within 0.5 m/s of its seasonal average 3% of the time in ERA5 and 77% in the model. Surface changes follow 850 hPa closely. The 250 hPa pattern accounts for up to about half in mid-latitudes and almost none in the tropics.
- Owner added a [constant moving background, layer ratios and a mountain shelter check](docs/atmosphere/6-release-plan.md#moving-background) to 6C-3, tested on top of the chosen 2× slower systems, with and without it.
- Next is 6C-3, Claude Code, fresh session. Owner approved a day-to-day change of at least 0.6 m/s and reporting Casey Station separately. 6C-3 not started. No game launch or tests. Local main, unpushed.

**6C-3 / candidate locked, awaiting owner acceptance / 30 December 2026 / Claude Code**

- Gate clear, no open PRs, prior deferrals stand. Limits registered in `f8820df`, candidate locked in `a79af39`, seven check cities scored once afterwards. [Results and commands](docs/atmosphere/6c3-recalibration.md).
- 2× systems at two-thirds speed, a drifting background at 0.65, slopes of 90% and 60% aloft, more shelter on rugged ground. Speed bias −1.14 to −0.02 m/s, daily change 0.15 to 1.37 m/s, all five terrain groups within 0.5 m/s.
- Misses: calm share 12.5 (limit 10), strong hours 9.0 (8), direction 39.3° (35). Check cities also miss mean error 0.66 (0.6) and both spell limits. Two general corrections did not close them, so tuning stopped. The pattern kept after a day is 0.23 at cities against ERA5's 0.46.
- `WindRules.Frozen` keeps the old winds for offline comparisons. The game uses `WindRules.Current`. No game launch. Base winds and typhoon steering unchanged.
- **Stop.** Owner accepts or redirects. Then 6C-4, Antigravity, fresh session. Local main, unpushed.

**6C-3 / accepted by the owner, 6C-4 ready / 30 December 2026 / Claude Code**

- The owner accepted the winds locked in `a79af39` as the new freeze, with every miss recorded in the [results](docs/atmosphere/6c3-recalibration.md). Do not reopen them or tune them again in 6C-4.
- Next is [6C-4](docs/atmosphere/6-release-plan.md#6c-4--what-was-waiting-for-the-wind), Antigravity, fresh session. Review `f8820df..82da31f` first. The seasonal winds that steer typhoons are unchanged, so tracks should match the 3C-6 freeze before any new trial. Check that first.
- Not yet looked at: the new winds in the game, and how the fuller upper slopes move cloud. Local main, unpushed.

**6C-3 review fixes / complete, 6C-4 ready / 30 December 2026 / Antigravity**

- Fixed all three review findings ([details](docs/atmosphere/6c3-recalibration.md#review-fixes--30-december-2026)): forwarded `WindRules` into `AtmosphereStorms` from `AtmosphereWorld`, added missing `WindRules.Frozen` args in `parity_4a`, keyed `study_6c3` typhoon caches by `(Births, Travel)`, and fixed `score_6c3.py` overwriting `final` `missing`/P99/max with `ordinary` (correcting `Before` to `2 cities missing` and Casey `2.07`).
- Verified (Release, 0 warnings/errors, offline only): `Climate.Tests` `13,820 passed, 0 failed`, `Parity.dll storms` `all matched`, `Parity.dll wind-preview` passed, `Parity.dll game` `34166` `1440/1440` (`72375` `1404/1440`, same 36-hour `all else as without` diff), `Study.dll` regenerated cleanly (`0.0e+000` backwards-read diff), and `score_6c3 verify` passed.
- **Note for 6C-4:** Live `AtmosphereStorms` keeps `WindRules.Current` passing lows (`1350/1354` Earth storms vs 3C-6), so tracks no longer match 3C-6 identically before new trials. Score that delta first at the start of 6C-4. Local main, unpushed.

**6C-4 Step 1 (baseline rescore & diagnostic) / complete, awaiting owner decision on 6C-4b / 30 December 2026 / Antigravity**

- Added offline [audit_6c4](tools/atmosphere/audit_6c4/Program.cs) and [report_6c4.py](tools/atmosphere/report_6c4.py), wrote [6c4-baseline.md](docs/atmosphere/6c4-baseline.md). Zero `src/` or `Mod/` changes, no game launch.
- 3C-6 holds under `WindRules.Current`: same storm counts (`1,337` on `3e`, `1,343` on `6c1`), `0` crossings, `0` spacing violations, median max track delta `0.00°` (worst `6.35°`). Rain and monsoon marks hold on all 24 4A and 18 6C-1 cities.
- Diagnosed remaining gaps: NW Pacific holds `21.5%` pre-crowding chance but drops to `13.0%` from spacing/trails; N peak is day `22` (N Indian `37`); `winds.SeaC` is `−1.23 °C` cooler than `storm.SeaC` at `0–20°` (`−0.022` `Supply`); wide-ocean Pacific trades are 2–3× too strong westward on basin flanks. Downstream shifts reported for turbines, snow/whiteouts, and supercell squalls (final values in 6C-6).
- **Stop for owner decision:** choose Option A (move to 6C-5), B (level `winds.SeaC`), C (targeted birth/season trial), and/or D (reopen trades — not recommended). Local main, unpushed.

**6C-4b (Option C trial) / scored once, awaiting owner decision / 30 December 2026 / Antigravity**

- Pre-registered at `6496fe2`; ran isolated [trial_6c4b](tools/atmosphere/trial_6c4b/Program.cs) and [score_6c4b.py](tools/atmosphere/score_6c4b.py) on `6c1` ERA5 Earth + `WindRules.Current`. `B0_control` matched `6c1_current` byte-for-byte. Zero `src/` or `Mod/` changes.
- [Results](docs/atmosphere/6c4b-births.md#results--30-december-2026): no arm cleared 25/25 hard gates, but **`B5_wake_spin`** passed **24/25** (all 9 C3 benchmarks, `0` crossings, `0` spacing violations `< 10°`), missing only `Alive 120 h` by `−0.66 pt` (`57.06%` vs `57.72%`). Major gains: `8–10°` `22.0% → 12.8%` (obs `12.5%`), `N Aug–Oct` `43.7% → 54.7%` (obs `59.9%`), `S Jan–Mar` `57.6% → 67.9%` (obs `69.3%`), `NW Pacific` `13.0% → 16.4%`, `N Indian` `13.1% → 11.1%`, `EastKyushu` `6.8% → 8.6%`, `8-basin L1` `57.2 → 48.3`.
- **Stop for owner decision:** waive `−0.66 pt` `alive120` to adopt `B5_wake_spin` (+ Option B `winds.SeaC` levelling), OR drop Option C and apply Option B only. Local main, unpushed.

**6C-4 / complete, 6C-5 ready / 30 December 2026 / Antigravity**

- Owner approved **Option 1** ([details and verification](docs/atmosphere/6c4b-births.md#applied--30-december-2026)): waived the `−0.66 pt` `Alive 120 h` miss (`57.06%` vs `57.72%`) and applied `B5_wake_spin` (`Late=5`, wake `48/24/144 h`, `Apart=10.0°`, `Rise=1.0`, `Rate=0.0678125`) plus Option B (`Level` moved into `AtmosphereWinds.SeaC` only, base winds untouched) under `WindRules.Current`. `WindRules.Frozen` keeps pre-6C-3/pre-6C-4 parity; Option D (wide-ocean trades) skipped.
- Verified offline (no game launch, no full suite): all 6 Release builds clean (0 warnings/errors); `Climate.Tests` `13,820 passed, 0 failed`; `Parity.dll` default, `storms`, and `wind-preview` passed (`everyday` has 0 non-edge misses); post-apply `audit_6c4` `6c1_current` matches `B5_wake_spin` byte-for-byte, `winds.SeaC == storm.SeaC` (`dT=+0.00 °C`, `0–20° = 27.09 °C`), and 24/18-city rain & monsoon marks hold. Downstream turbine/snow/squall shifts recorded for 6C-6.
- Next is **6C-5 Value Checker (Codex, fresh session)**. Review `9a2111d..HEAD` first, then run Real Earth (unchanged) and default Planetsmith worlds through the checker. Local `main`, unpushed.

**6C-4 review / reopened, 6C-5 blocked / 30 December 2026 / Codex**

- Fixed local arrival counting in `audit_6c4` and `report_6c4.py`. [Commands and evidence](docs/atmosphere/6c4b-births.md#warning-and-forecast-reassessment--30-december-2026). Release build clean, offline replay exited 1. No game launch or full suite.
- Exact warning, map and forecast timing passed for 718 arrivals. On current ERA5 tracks, reads at refresh boundaries can miss 2 of 184 alerts and 11 outlook windows, including 4 gale outlooks. The frozen comparison also shows misses.
- Await owner approval to address cache timing in TyphoonNotice and StormPreview before 6C-5. Runtime unchanged. Existing waivers and deferrals stand.

**6C-4 cache fixes / closed / 30 December 2026 / Codex**

- Owner approved both cache fixes. TyphoonNotice and StormPreview use TyphoonApproach.Cache and refresh when a storm forms. [Commands and results](docs/atmosphere/6c4b-births.md#cache-fix-and-replay--30-december-2026).
- Runtime and Audit Release builds clean. Offline replay passed 718 arrivals with no timing or cache misses. No game launch or full suite. UI polling frequency unmeasured.
- Gate clear through 6C-4. No open PRs or recent CI runs. Existing waivers and deferrals stand. Next is 6C-5, unchanged Real Earth first.

**6C-5 / active / 30 December 2026 / Codex**

- Start with an offline comparison under `tools/atmosphere/check_6c5` and `docs/atmosphere/6c5-checker.md`. Compare the installed Real Earth input to ERA5 first, then apply the same rules to saved default worlds.
- Keep the everyday wind freeze. Scope the trial to the copy used for storm steering and formation. Stop on a trade-off before runtime adoption.

**6C-5 / first comparison complete, awaiting owner decision / 30 December 2026 / Codex**

- [Checker trial, commands and results](docs/atmosphere/6c5-checker.md) in `tools/atmosphere/check_6c5`. Release build clean. Seven offline runs over 20 years each. No game launch, runtime adjustment or full suite.
- Real Earth surface vector error rose 1.086 → 1.142 m/s despite lower and upper improvements. Births fell 51.1 → 31.6/year and declined on both default examples. Zero crossings and no speed violations.
- Stop per 6C-5. Recommend isolating steering from birth and intensity inputs. Await owner decision. No rate or yearly cap set. Local main, unpushed.

**6C-5 / resumed / 30 December 2026 / Codex**

- Owner authorizes adjustment of every climate input on the private Real Earth copy. Aim for realistic weather even where the inputs differ from ERA5. Start with steering winds and compare broader climate adjustment. The earlier restriction to steering alone is superseded on Real Earth.
- Offline scope in `tools/atmosphere/check_6c5`. [Design and evidence](docs/atmosphere/6c5-checker.md#wind-and-climate-comparison--30-december-2026). Keep Planetsmith and preset files read-only.

**6C-5 / wind and regional trials scored, owner decision pending / 30 December 2026 / Codex**

- [Trial code](tools/atmosphere/check_6c5/weather) and [results, commands and limits](docs/atmosphere/6c5-checker.md#results-of-the-wind-and-climate-comparison). Both offline Release builds clean. Four new 20-year track runs and 18 matched cities over ten years. No game launch, full suite or mod changes.
- Steering alone preserved births. Regional adjustment improved storm strength but survival fell to 51.66%. Seven-city rain error rose from 110 to 146 mm/year, driven by Anchorage. No crossings or unsafe speeds.
- Stop at the trade-off. Recommend separating sea warmth from seasonality and evaluating coastal rainfall before setting rates or caps. Existing deferrals stand. Local main, unpushed.

**6C-5 / broader calibration resumed / 30 December 2026 / Codex**

- Owner approved separating ocean mean and seasonality, accounting for coastal terrain in rainfall and prioritizing storm survival. Scope is the offline weather comparison in `tools/atmosphere/check_6c5/weather` and [6C-5 evidence](docs/atmosphere/6c5-checker.md).
- Hold model coefficients, geography and storm birth rates fixed. Screen on years 0–19, then compare the leading input with the regional control on years 40–59.

**6C-5 / ocean and coastal terrain comparison complete, awaiting owner decision / 30 December 2026 / Codex**

- [Results, commands and city scores](docs/atmosphere/6c5-checker.md#results-and-next-decision). Offline Release build clean. Six new ocean screens, three later-period runs, three ten-year city comparisons. No game launch or full suite.
- The primary selection produced too many births. The secondary 75% range adjustment plus subtropical warming gave 81.25 births/year, 60.62% five-day survival versus 52.83% in years 40–59, but 34.28% passed 30°. No crossings or unsafe speeds. Coastal rain reduced check-city error from 146 to 122 mm/year.
- Keep the trial offline. Recommend testing a narrower warming band and separating storm ocean inputs from everyday winds. Runtime adoption, generated-world calibration, rate and cap remain open in 6C-5. Local main, unpushed.

**6C-5 / narrower ocean warming and separate inputs approved / 30 December 2026 / Codex**

- Compare the previous 35–45° fade with three earlier fades. Keep the coast-aware rainfall and trial climate coefficients fixed. Pair shared and separate ocean inputs in the offline weather tool.
- Priorities are five-day survival, fewer storms past 30° and more realistic coastal winds. [Design](docs/atmosphere/6c5-checker.md#narrower-warming-and-separate-oceans).

**6C-5 / narrower ocean bands and split inputs compared / 30 December 2026 / Codex**

- [Commands, results and limitations](docs/atmosphere/6c5-checker.md#narrower-band-results--30-december-2026). Release tool clean. Three narrower fades, seven new ten-year city runs and a separate 20-year comparison. No runtime changes, game launch or full suite.
- Only 27–37° qualified. Reserved years gave 58.79% survival vs 59.60%, 30.42% past 30° vs 30.96%. Coastal P95 error 2.388 → 2.293 m/s shared, 2.297 split. No crossings or unsafe speeds.
- Await owner direction. Recommend the shared 27–37° band as the offline baseline and a storm exposure comparison at Numazu, Miami and Darwin. No rate, cap or adoption decision. Local main, unpushed.

**6C-5 / storm exposure diagnosis approved / 30 December 2026 / Codex**

- Keep shared 27–37° ocean inputs. Investigate Numazu, Miami and Darwin with the same ten-year site records and separate local and storm winds. Offline scope in `tools/atmosphere/check_6c5/weather`. No parameter changes.

**6C-5 / exposure diagnosis complete, awaiting owner direction / 30 December 2026 / Codex**

- [Commands, findings and evidence](docs/atmosphere/6c5-checker.md#storm-exposure-at-three-cities--30-december-2026). Kept the shared 27–37° ocean. Release tool clean, 43,200 hourly speeds reproduced across the three sites, saved ERA5 and IBTrACS comparisons. No game launch, full suite or runtime change.
- Storms dominated 687/720 top hours at Numazu, 440/720 at Miami and 45/720 at Darwin. Everyday winds already run high at Miami and Darwin. No blanket wind change recommended.
- Next decision is whether to compare storm wind duration and reach first. Keep everyday calibration, tracks and survival fixed. Generated-world settings and runtime adoption still open in 6C-5. Local main, unpushed.

**6C-5 / site wind investigation approved / 30 December 2026 / Codex**

- Keep the shared 27–37° input, all tracks, storm survival and climate coefficients fixed. Compare Numazu and Miami passage lengths and radii with the saved IBTrACS records. Diagnose Darwin seasonality independently.
- Offline scope in `tools/atmosphere/check_6c5/weather` and the 6C-5 evidence. No runtime adoption.

**6C-5 / wind duration and seasonal diagnosis complete / 31 December 2026 / Codex**

- [Evidence and reproduction](docs/atmosphere/6c5-checker.md#wind-radius-results--31-december-2026). Offline Release replay matched the previous 20-year tracks and three city summaries byte for byte. Shared ocean, survival, runtime and gameplay unchanged. No full suite or game launch.
- Distant winds inflate Numazu’s P95. Miami retains excess ordinary wind. Reducing Darwin’s day-20 vector by 75% reproduced the dry-season mean but left too many light hours.
- Await owner direction on a smooth outer wind trial and a separate northern Australian seasonal diagnosis. Generated-world settings and adoption remain open in 6C-5. Local main, unpushed.

**6C-5 / gradual outer wind trial approved / 31 December 2026 / Codex**

- Offline wind-only comparison on the shared 27–37° catalogue. Preserve inner wind, gales, ocean inputs and storm survival. Diagnose northern Australia separately.

**6C-5 / gradual outer winds and northern Australia complete / 31 December 2026 / Codex**

- [Commands and evidence](docs/atmosphere/6c5-checker.md#gradual-outer-winds-and-northern-australia--31-december-2026). Release build clean. The fixed 20-year tracks and 18 baseline rows matched. Four saved-data variants preserved all inner winds and 360 gale hours. No runtime change, game launch or full suite.
- The 250–1,000 km full fade reduced coastal P95 error from 2.293 to 1.987 m/s. Mumbai and Sydney slipped slightly. Northern Australia retained excess northward flow even with ERA5 land temperatures.
- Await owner direction on separate-year validation and tracing the seasonal pressure and surface wind calculations. Generated-world settings and runtime adoption remain open in 6C-5. Local main, unpushed.

**6C-5 / separate-year taper validation and pressure trace approved / 31 December 2026 / Codex**

- Freeze the 250–1,000 km candidate. Use years 60–79 and trace northern Australian winds on the same shared 27–37° climate. No new tuning or runtime changes.

**6C-5 / separate-year validation and pressure trace complete / 31 December 2026 / Codex**

- [Evidence and commands](docs/atmosphere/6c5-checker.md#separate-year-validation-and-pressure-trace--31-december-2026). Release checker clean, years 60–79 track export identical, 518,400 site-hours and 192 seasonal vectors checked. No game launch, full suite or runtime adoption.
- The 250–1,000 km taper passed both decades and retained all 646 gale hours. Gains concentrate at Numazu. Four site-decade P95 errors worsened. Shared ocean and storm evolution unchanged.
- Darwin’s excess northward flow begins in the pressure belts and grows under equatorial levelling. Await owner direction on separate everyday levelling and belt trials. Generated-world settings and adoption remain open in 6C-5. Local main, unpushed.

**6C-5 / everyday tropical wind trials approved / 31 December 2026 / Codex**

- Test levelling, belt strength and timing independently. Preserve wet-season wind, nearby coasts, the shared 27–37° ocean, storm evolution and the validated 250–1,000 km wind taper.

**6C-5 / independent tropical wind trials complete / 31 December 2026 / Codex**

- [Commands and evidence](docs/atmosphere/6c5-checker.md#separate-tropical-wind-trials--31-december-2026). Release checker clean, original track export identical, validated taper and ocean fixed. All 7,200 protected Darwin hours identical per arm. No runtime change, full suite or game launch.
- All six independent adjustments improved northern Australia and Darwin in both seasons. None passed every coastal safeguard. The 80% belt improved group means but weakened already deficient westward flow in two central cells.
- Await owner direction on a direct 95% belt trial and a separate northward correction with wider coastal protection. Generated-world settings and adoption remain open in 6C-5. Local main, unpushed.

**6C-5 / 95% belt and northward trials complete / 31 December 2026 / Claude Code**

- Reviewed `474d21a`. All five result files reproduced byte for byte. Its single-cell veto covered 44 of the 72 coastal cells, now extended to all 72. No earlier verdict changes. Gate clear, no open PRs. Existing waivers and deferrals stand.
- [Commands and evidence](docs/atmosphere/6c5-checker.md#95-belt-strength-and-northward-only-trials--31-december-2026). Release checker clean. Tracks, taper, ocean and all December–May winds identical. No runtime change, full suite or game launch. Hourly winds checked at Darwin only.
- Three arms kept every coastal cell within 0.25 m/s. Regional error fell from 2.857 to 2.746 m/s with the 95% belt, 2.751 with its northward part alone and 2.617 with a 25% cut above 3 m/s. The last gains mostly in June–August and has larger open-ocean losses. Darwin still averages 6.81–7.11 m/s against 2.56 in June–August.
- Await owner choice between the northward part of the 95% belt (recommended) and the cut above 3 m/s, then end Darwin tuning. Generated-world settings and adoption remain open in 6C-5. Local main, unpushed.

**6C-5 / northward candidate chosen / 31 December 2026 / Claude Code**

- Owner chose the northward part of the 95% belt for everyday southern tropical winds in June–November. Offline candidate only, alongside the 250–1,000 km taper and shared 27–37° ocean. Darwin’s remaining dry-season excess is a known miss.
- Next in 6C-5 is the default Planetsmith worlds with these same settings, then birth rate and yearly cap. Runtime adoption remains open. Documentation only, no tests. Local main, unpushed.

**6C-5 / default Planetsmith worlds compared, owner decision pending / 31 December 2026 / Claude Code**

- [Commands and evidence](docs/atmosphere/6c5-checker.md#default-planetsmith-worlds--31-december-2026). Release checker clean. `11-dev` and `parity-beta` passed all gates over 80 years with Earth’s settings and their own oceans. No crossings, fastest travel 16.3 m/s, largest peak 95.9 m/s. No runtime change, full suite or game launch.
- Births per area of tropical ocean are 1.07 and 1.01 times Earth’s. Calm sites 22–30% and volatile sites 19–23% by regional wind. With local terrain on `11-dev`, 80% of low sites beside mountains are calm and none volatile. The 6C-3 shelter behind this is frozen. Two edited variants outside the gates each had one storm just over 100 m/s, which the planned result limit should handle.
- Await owner decision on the yearly cap, 110 by the registered rule or 120 to clear the warmed variant, with the rate unchanged. Still open in 6C-5: export settings of the two default worlds, checker ranges, map continuity, wider default-world sample, runtime integration and the player note. Local main, unpushed.

**6C-5 / yearly cap chosen / 31 December 2026 / Claude Code**

- Owner set a yearly cap of 120 storms for every world. `StormRate` stays at 0.0678125. The cap is not in the game yet. Add it with the runtime checker, and decide there how it acts within a year so that it does not simply cut off the last months.
- Next in 6C-5 is choosing the checker ranges and their sources, then map continuity, runtime integration and the player note. The export settings of the two worlds, a wider default-world sample and the calm sites beside mountains stay on record. Documentation only, no tests. Local main, unpushed.

**6C-5 / checker ranges drafted, owner decision pending / 31 December 2026 / Claude Code**

- [Draft ranges and evidence](docs/atmosphere/6c5-checker.md#draft-checker-ranges--31-december-2026). ERA5 Earth, Real Earth and both default Planetsmith worlds would be left untouched. Tropical sea mean up to 30 °C, fall to 20° at least 2.5 °C, seasonal range up to 17 °C. No edge at the cold end. Equator, peak wind and yearly cap guards act on results.
- Warm, ocean-heavy worlds reach the cap of 120 inside the ranges. Proposed: ease the average yearly count from 90 toward 105 and keep 120 as a backstop. Also needs approval: storm birth and strength read the eased sea, beyond the steering-first rule. Rain, land temperature and land height rows are placeholders.
- After approval: finish the provisional rows, then the runtime checker and map continuity. Offline Release checker clean, no runtime change, full suite or game launch. Local main, unpushed.

**6C-5 / checker ranges approved / 31 December 2026 / Claude Code**

- Owner approved the three tropical sea ranges, typhoon steering, birth and strength reading the eased sea, and average yearly storms easing from 90 toward 105 with 120 as a backstop. Land height, land temperature and rain rows are not approved.
- Next: build the easing offline first. Confirm that Earth and both default worlds are unchanged, that easing only the typhoon inputs works on extreme worlds, and that maps show no edges. Then settle the placeholder rows, the runtime checker and the player note. Documentation only, no tests. Local main, unpushed.

**6C-5 / easing built and tested offline / 31 December 2026 / Claude Code**

- [Method, marks and results](docs/atmosphere/6c5-checker.md#offline-easing--31-december-2026). ERA5, Real Earth and both default worlds identical over 80 years. 42 extreme cases had no crossings, no year over 120 and counts within 1.7% of target. One correction round, disclosed.
- Small misses: guards acted on 1.5 in 1,000 storms in the most extreme case against a mark of 1, the peak guard lowers 2 storms on each of three ocean-heavy variants, and births shift by up to 2.6 points in a ten-day block on two of 42 cases.
- For runtime: check supplied values before any Earth-only ocean correction, keep passing lows on the planet’s own winds, and add a fallback for planets with little tropical ocean. Still open: placeholder rows, site weather on eased worlds, loading time, saves and the player note. No full suite or game launch. Local main, unpushed.

**6C-5 / last checker ranges drafted, owner decision pending / 31 December 2026 / Claude Code**

- [Draft and evidence](docs/atmosphere/6c5-checker.md#land-height-land-temperature-and-rain--31-december-2026). No range for land height, land temperature or rain. New: below an 18 °C tropical sea, only rain timing reads a milder planet. This touches everyday rain, so it needs the owner’s approval.
- For the next release: land much hotter or colder than its own sea strengthens winds and can starve sites of rain. No Planetsmith setting tested does this, but other planet mods might.
- After approval, 6C-5 moves to the runtime checker, a fallback for planets with little tropical ocean and the player note. Offline Release checker clean, no full suite or game launch. Local main, unpushed.

**6C-5 / all checker rules approved / 31 December 2026 / Claude Code**

- Owner approved no range for land height, land temperature or rain, and the rain timing rule for tropical seas below 18 °C. The checker rules are now complete.
- Owner asked for a [land model review](docs/atmosphere/6-release-plan.md#not-in-this-release) in a later release. 6C-3 winds stay frozen here.
- Next: the runtime checker, with a fallback for planets with little tropical ocean, then map continuity in the game and the player note. Documentation only, no tests. Local main, unpushed.

**6C-5 / planet check in the game, Your planet page added / 31 December 2026 / Claude Code**

- [Results](docs/atmosphere/6c5-checker.md#the-check-in-the-game--31-december-2026). `AtmosphereWorld.Checked` is the game's only entry. `new AtmosphereWorld` stays bare for offline tools. All 50 offline cases match, `planet-check` passed, and one windowed scenario passed (`pickle-s5ukwmth`). No full suite.
- Fixed an ocean current error found on a made-up planet without tropical sea.
- Owner asked for the settings page and support report. English only until 6B-2.
- Next: compare the world map in the game on an eased planet, then the owner decides whether the northward belt, outer wind fade and 27–37° ocean enter the game. Gate otherwise clear, existing waivers stand. Local main, unpushed.

**6C-5 / Your planet page reworded, everyday wind and lows added / 31 December 2026 / Claude Code**

- [What changed](docs/atmosphere/6c5-checker.md#the-check-in-the-game--31-december-2026), after the owner's review. Calculations unchanged. `planet-check` and one windowed scenario passed.
- Owner deferred the look at map edges on an eased planet. Report it as a deferral, not as open work.
- Next: owner decides whether the northward belt, outer wind fade and 27–37° ocean enter the game. Local main, unpushed.

**6C-5 / Northward belt change and outer wind fade in the game / 31 December 2026 / Claude Code**

- [Parity result](docs/atmosphere/6c5-checker.md#northward-belt-change-and-outer-wind-fade-in-the-game--31-december-2026): both repeat the scored trials, with tracks, rain, December–May winds and gales unchanged. Added on the owner's approval on top of the 6C-3 winds. Four targeted checks and one windowed run passed.
- Weak typhoons can be noticed up to 39 hours later or not at all. The world map circle keeps the old edge.
- Saved trials need commit `f54becc` to repeat. Still an owner decision: the 27–37° ocean, for Real Earth only. Then 6C-6. Local main, unpushed.

**6C-5 / 27–37° ocean not built / 31 December 2026 / Claude Code**

- The owner approved it for Real Earth planets, but [1.2 weather cannot run there](docs/atmosphere/6c5-checker.md#real-earth-cannot-run-12-weather-yet--31-december-2026): Planetsmith stores no climate for that preset. Code reading only, no code changed.
- Awaiting the owner: move Real Earth support and this correction to the standalone release, which would close 6C-5. Then 6C-6. Local main, unpushed.

**6C-5 closed, handoff to 6C-6 / 31 December 2026 / Claude Code → Antigravity**

- Owner closed 6C-5, moved Real Earth support and the 27–37° ocean to the [standalone release](docs/atmosphere/6-release-plan.md#not-in-this-release), and gave 6C-6 to Antigravity.
- **Review first:** `git diff 30a75bd..HEAD`. Planet check and settings page, everyday wind numbers, northward belt change, outer typhoon wind fade.
- **Then [6C-6](docs/atmosphere/6-release-plan.md#6c-6--final-values-and-site-filters):** measure turbines, heavy snow, whiteouts and tornadoes again on the current winds, fix the numbers, and find a cheaper way to fill the site filters. `tools/atmosphere/audit_6c4` and `power_4f` made the earlier figures. Neither has been rebuilt since the wind changes.
- **Keep fixed:** 6C-3 winds, storm rules, checker ranges and the 120 cap. Ask the owner before final gameplay numbers.
- **Status only, do not reopen:** map edges on an eased planet (deferred by the owner), small easing misses in the most extreme test worlds, Darwin's windy dry season, land model review (later release), page text in English until 6B-2. Not watched in the game: a passing typhoon with the new fade.
- Nothing blocks 6C-6. Local main, unpushed.

**6C-6 complete / 31 December 2026 / Antigravity**

- Fixed 6C-5 review bugs #1 and #2 in `1214cc4` (`PlanetPage` `Find.World == null` guard, `LiveAtmosphere.Stop()` clearing `Trouble`, `Last loading` timing shown only in play). Finding #3 (`FeltAt` unconditional) left as-is.
- [6C-6 measurements and decisions](docs/atmosphere/6c6-final-values.md): kept Balanced/Realistic turbines, `HeavySnowMm = 3.0`, `LiveSupercellChance = 0.7`; raised `StormLooks.WhiteoutMs` from `6.0` to **`8.0 m/s`** (re-check after winter cyclones); added fast orbital-scan 1.2 site filters ([OrbitalFilter.cs](src/Climate/OrbitalFilter.cs) + [TileTraits.cs](src/Filters/TileTraits.cs), `51.3 ms` build + `1.15 µs/tile` → `493 ms` full planet single-threaded; 100% on `SeaWind`/`Monsoon`, 98.5% `Snow`, 99.5% `Typhoons`, 95% `RareTyphoons`, 93% `Calm`/`Dust`, 90% `HeavySnow`, 89.5% `Windy`).
- Verified (offline, no game launch, no full suite): Release builds of `LocalWeather`, `LocalWeather.Steps`, `Climate.Tests`, and `Measure` (`0` warnings/errors); targeted `Climate.Tests` (`orbital-filter`, `sky-readout`, `site-climate`, `planet-check`, `turbine`, `live-tornado`) all passed.
- Carry into 6D: live **Rim Embark** / **Landing Tile Filter** verification on 1.2. Next: **winter cyclones** (owner noted next after 6C-6) or **6B-2** (Claude Code). Local `main`, unpushed.

### 6C-6 review and W1 · 31 December 2026 · Claude Code

- **Review.** 6C-6 gameplay values stand. Five site filter problems were [fixed](docs/atmosphere/6c6-final-values.md#5-site-filter-corrections-after-review--31-december-2026) in `ca76ddb`, with the owner's approval.
- **W1.** [Winter cyclone model](docs/atmosphere/w1-winter-cyclones.md): `WindRules.Winter`, `MovingSystem.Winter`, `AtmosphereSystems.Deepen` and the added wind in `SiteAir.Read`. Off in `Frozen`. Typhoons and rain are identical.
- **Checks.** Release build clean, `site-climate` and `orbital-filter` passed, `study_w1` scored 24 Earth sites and `11-dev`.
- **Accepted by the owner, 31 December 2026.** Sapporo's extra wind and gales, Beijing's tie with New York, short passages at some cities and the quiet far north stay as they are. Do not retune. Not run in the game or timed, which W3 and 6D cover.
- **Next: W2, Codex.** Register marks first. Start from `system.Winter` in `SiteAir.Read`, which rain does not read yet. Keep yearly rain unchanged and typhoon tracks identical, and do not count a typhoon turning into a winter storm twice. `study_w1` checks identical rain, which W2 will change on purpose, so compare yearly totals there instead. Local `main`, unpushed.

### W1 review fix and W2 · 31 December 2026 · Antigravity

- **W1 review fix (`0569c0c`).** Passed `this.rules with { Winter = 0 }` to `AtmosphereStorms`'s internal `AtmosphereSystems` so typhoon generation skips wasted `Deepen`/`Favour` work.
- **W2.** Registered marks (`d635167`), implemented winter cyclone fronts, warm-sector mild break, narrow cold-front squall, dry slot, poleward wrap-around shield, offshore `ReachDeg` / `Passings` / `SiteSky.Carried`, `SiteSky.Wide` alignment, and `WeatherMoment.InWinter` typhoon-overlap suppression ([evidence](docs/atmosphere/w2-local-weather.md)). Registered and ran Round 2 (`bfe13c5`) after Round 1 missed Harbin wet hours and `11-dev` tropics.
- **Results (Round 2, `.local/atmosphere/w2/round2.txt`).** 8/10 marks met: 20-yr typhoons byte-for-byte identical (`1,388` / `1,339` / `1,001`), ordinary yearly rain diff `0.000000 mm/yr`, wind identical outside reach, strong equatorward warm break / squall / cold drop and poleward wrap-around shield, SH mirror confirmed, `0` `InWinter && InTyphoon` violations. Two small misses: `4f Harbin` wet hours `+15.3%` (limit `±15%`), and `17,555` `11-dev` tropical `|lat| < 15°` site-hours differing via indirect `lowWind` bowl (with `WinterAt == 0` there).
- **Checks.** Release builds clean (`0` warnings / `0` errors): `LocalWeather`, `Climate.Tests`, `study_w1`, `study_w2`. Targeted `Climate.Tests` (`planet-clouds`, `site-climate`, `planet-check`, `orbital-filter`, `sky-readout`, `live-tornado`) all passed. No game launch or full suite.
- **Accepted by the owner, 31 December 2026.** `4f Harbin` wet hours (`+15.3%`) and `11-dev` tropical `|lat| < 15°` indirect `lowWind` diffs stay as recorded. Do not retune.
- **Next: W3, Claude Code (fresh session).** Start from `WeatherMoment.InWinter`, `SiteWeather.WinterDropHpa`, and `MovingSystem.Winter` (name, warning, map symbol, unused `deep_low` icon, Weather tab line, wind damage, and one windowed storm at a test colony with reload and clearing). Local `main`, unpushed.

### W2 review · 31 December 2026 · Claude Code

- **Fixed with the owner's approval.** Winter cyclones' upper wind used the wrong component. [Mark 4's temperature evidence](docs/atmosphere/w2-local-weather.md#correction-after-review--31-december-2026) is corrected, with no model change.
- **`FeltAt` accepted by the owner, 31 December 2026.** The outer typhoon wind fade stays as built. This closes 6C-5 review finding #3.
- **Earlier phases.** Nothing else open. No pull requests.

### W3 · 31 December 2026 · Claude Code

- **Built.** [Winter storms in the game](docs/atmosphere/w3-in-the-game.md): warning, early signs, weather-map symbol, `deep_low` icon, Weather tab card and wind damage. The owner chose the signs and times, the L with fronts and no pressure lines, and the halo in the sky panel only.
- **Model change by the owner.** Winter storms stay 2,000 km apart (`AtmosphereSystems.Settle`). Typhoons are identical. London falls to 0.28 a year, just under W1's 0.3, and Harbin's wet hours now meet W2's limit. Do not retune.
- **Checks.** One windowed storm with reload and clearing passed, nine targeted checks passed, builds clean. The reload showed snow turning to rain for a moment after loading, now fixed.
- **After the owner's look.** Cirrus only in the sky panel, and [small wind streaks](docs/atmosphere/w3-in-the-game.md#wind-streaks--31-december-2026) where typhoons and winter storms do damage (`WindStreaks`). One windowed storm and three targeted checks passed.
- **Fronts on the map lengthened** at the owner's request, [drawing only](docs/atmosphere/w3-in-the-game.md#longer-fronts--31-december-2026). `winter-approach` and one windowed storm passed.
- **Next: W4, Antigravity.** Review this diff, then recheck `WhiteoutMs`, `HeavySnowMm` and the held-back snow, windy and calm filters. W2's whiteout baseline had winter cyclones off. One New York storm has 20–29 mm/h for four hours near −4 °C. Also look at the sky panel before a real storm and at a full blizzard, which W3 did not see. Tick cost is for 6D. Local `main`, unpushed.

### W3 review fixes · 31 December 2026 · Codex

- Owner approved both fixes. WinterNotice uses settlement ticks for the eight-day cutoff. WinterApproach keeps the map symbol through the last affected hour.
- .NET 10 `build src/LocalWeather.csproj -c Release --no-restore` clean. `run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release --no-restore -- winter-approach` passed with the stronger final-hour assertion, 41 storms. Day-eight warning reviewed in code only.
- Earlier stages clear, no open PRs. W1/W2 accepted misses and existing deferrals stand. Next W4, visual check first.

### W4 active · 31 December 2026 · Codex

- Scope: WinterW3Steps and winter-w4.feature for a natural sky panel and blizzard check, then measure_6c6 and docs/atmosphere for threshold and filter evidence.
- Compare the current 3 mm/h and 8 m/s with 6C-6 on the same fixtures. Score snow, windy and calm against ten-year site weather, and check whether heavy snow and blizzard can beat always saying no. Owner decision before final values.

### W4 measurements · 31 December 2026 · Codex · open

- [W4 evidence](docs/atmosphere/w4-recheck.md). .NET 10 `run --project tools/atmosphere/measure_6c6 -c Release --no-restore -- w4` completed. Keep 3 mm/h and 8 m/s provisionally. Retired severe filters still fail to beat always answering no. Owner approval pending.
- `build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore` clean. Two discovery failures, then the approved windowed `winter-w4.feature` launch found the local steps but no qualifying storm (pickle-8ysrezsp). No screenshots. No full suite.
- Next, with approval, separate natural cirrus and full blizzard into different storms in one windowed run. Use a temporary link in RimWorld.app/Mods. Current W4 scenario retains the failed selection for diagnosis.

### W4 two-storm check · 31 December 2026 · Codex

- Owner approved one windowed run. Revised winter-w4.feature and WinterW3Steps to find separate natural storms at the same colony. [Observations](docs/atmosphere/w4-recheck.md#two-storms-at-the-same-colony--31-december-2026).
- `python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$HOME/Library/Application Support/Steam/steamapps/common/RimWorld/RimWorld.app/Contents/MacOS/RimWorld" --profile .local/w4-profile --reports .local/test-runs --filter winter-w4.feature --scenario-seconds 480` passed 1/1, pickle-yd3el149. Temporary link removed.
- Cirrus image verified. Blizzard confirmed in live state only. Missing final PNG, added end-chunk wait and built with .NET 10 `build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore --disable-build-servers` clean. No second launch.
- W4 open for the blizzard visual and owner decision on thresholds and filters. Ask before another windowed run.

### W4 blizzard visual verified · 31 December 2026 · Codex

- One owner-approved windowed run using the two-storm command above passed 1/1, no skips or flakes, exit 0 (`pickle-eq2vxjzx`). Temporary link removed.
- [Both PNGs saved](docs/atmosphere/w4-recheck.md#blizzard-screenshot-verified--31-december-2026). Visually confirmed blowing snow, reduced visibility, storm icon and Hard snow at tile 2768. Live strength and level both 1. No gameplay changes.
- Visual check closed. W4 awaits owner approval of 3 mm/h, 8 m/s and the existing site filter choices.

### W4 complete · 31 December 2026 · Codex

- Owner approved the [W4 results](docs/atmosphere/w4-recheck.md). Keep heavy snow at 3 mm/h and whiteout wind at 8 m/s. Keep Snow, Windy and Calm in the 1.2 site search. Heavy snow and Blizzard stay unavailable as filters.
- Confirmed the approved settings in WeatherTransitions, StormLooks, OrbitalFilter and TileTraits. Offline measurements and the windowed two-storm check are complete. Documentation only at closure, no gameplay changes or test reruns.
- Nothing remains open in W4. Next planned task is 6B-2, Claude Code, after the phase gate. Local main, unpushed.

### W4 review and two Phase 5 display fixes · 31 December 2026 · Claude Code

- **W4 review.** No defects in its changes. Tables match the saved results, approved values are in the code, and both screenshots match the notes.
- **Fixed with the owner's approval**, both from Phase 5 and the same mistakes `537d150` fixed for winter storms. `StormPreview` judges the first eight days hour by hour, so the Weather tab no longer understates weather after them. `TyphoonApproach.LostAt` keeps the map symbol through the last affected hour. The weather itself is unchanged.
- **Checks.** Release build clean, `typhoon-approach` passed with the stronger last-hour assertion. The Weather tab fix was reviewed in code only. No game launch.
- Earlier phases clear, no open PRs. Accepted misses and existing deferrals stand. **Next: 6B-2, Claude Code.** Local `main`, unpushed.

### 6B-2 started · 31 December 2026 · Claude Code

- Owner moved Japanese and Chinese to [6B-3](docs/atmosphere/6-release-plan.md#6b-2--claude-code--storm-settings), after 6D and 6E and before 6F.
- [Typhoon settings mockup and offline trial](docs/atmosphere/6b2-storm-settings.md): number, strength and westward push, with a year of real tracks. Changes can reach future storms only. No game code changed, no game launch.
- **Awaiting the owner:** the mockup, and whether to leave out classic paths and wind strength as recommended. Local `main`, unpushed.
- **Owner review, same day.** No track map, because it spoils exploration and a later forecast technology. Quantity only, no classic paths in 1.2. Leaving out the westward push is recommended and awaits the owner.

### 6B-2 complete · 31 December 2026 · Claude Code

- [Typhoon settings as built](docs/atmosphere/6b2-storm-settings.md#as-built--31-december-2026): two sliders and the yearly number on the Storms page. No track map, classic paths, westward push or wind strength, as the owner decided.
- `TyphoonHistory` holds the settings and their start ticks, `AtmosphereWorld.With` applies them and `Lived` keeps past hours exact. A save without the value has normal typhoons.
- **Owner's steps, same day.** How many: Half, Three quarters, Realistic, Unlimited. How strong: Weak, Balanced, Realistic, Unlimited. The limit of 120 storms a year stays for all but Unlimited. Rerun after the change: `typhoon-settings`, `planet-check`, `orbital-filter` and one windowed run (`pickle-au3zv11l`).
- **Checks.** Release builds clean, `typhoon-settings`, `planet-check`, `typhoon-approach`, `site-climate` and `orbital-filter` passed, one windowed run passed 1/1 (`pickle-hrcmsk_4`). No full suite. Not checked in the game: the main menu sliders and a change during a typhoon.
- **Next: 6D, Codex**, after the phase gate. Local `main`, unpushed.

### 6B-2 review closed · 31 December 2026 · Codex

- Reviewed `27a1d6a..30550d9`. With owner approval, `TyphoonHistory.cs` now rejects undefined numeric enum values before they can reach the sliders. `TyphoonSettingsChecks.cs` covers both fields and a later invalid entry.
- `/opt/homebrew/opt/dotnet@10/bin/dotnet build src/LocalWeather.csproj -c Release` passed with zero warnings and errors. `/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release -- typhoon-settings` passed. No game launch or suite run for this fix.
- No earlier blockers remain. Accepted misses, policy skips and owner deferrals stand. Next is 6D, Codex, awaiting owner agreement on the exact checks.

### 6D complete · 31 December 2026 · Codex

- Owner approved all seven checks. Reviewed `13add1c`, no outstanding findings or open PRs. Recorded exceptions stand.
- Scope is Pickle steps and features for timing, memory, visuals, filters, competing weather and flight, the independent Location Matters harness, compatibility notes and evidence.
- [All seven checks passed](docs/atmosphere/6d-performance.md). Release builds of the steps and parity harness clean. Ten final windowed scenarios passed individually. [Compatibility](docs/COMPATIBILITY.md) updated. Only checks and documentation changed.
- Warm ticks near 0.05 ms, no 674 ms recurrence. Budget an extra 1.8–2.1 seconds and 316–353 MiB peak managed memory for loading. Whole-game heap readings cannot isolate retained mod memory. No full suite.
- Next is 6E, Claude Code, after reviewing this diff and the phase gate. Temporary test links removed. Local main, unpushed.

### 6D review closed · 31 December 2026 · Claude Code

- Reviewed `13add1c..38a1995`. No defects. Tables, parity snapshots and run reports reproduce. Two points earlier stages had left to 6D were missing, winter storm ticks and three site filter checks.
- [Both run with the owner's approval](docs/atmosphere/6d-performance.md#follow-up-from-the-6d-review), one windowed scenario each, passed 1/1 (`pickle-u7pzprqy`, `pickle-ejzvr77o`). Release builds clean. No gameplay changes, no full suite. Temporary test link removed.
- Winter storms add no measurable tick cost. Landing Tile Filter clears an early search without saying so, and the player searches again. 6C-6's note is corrected.
- No earlier blockers remain. Accepted misses, policy skips and owner deferrals stand. **Next: 6E, Claude Code.** Local `main`, unpushed.

### 6E third draft and turbine default · 31 December 2026 · Claude Code

- Owner decisions: turbine wind speed starts on Balanced (done), the gravship clip and clouds behind a ship in orbit are dropped, and the page takes the tone of a climate report. [Page, six clips and trial wind map](docs/atmosphere/6e-presentation.md) await approval. 1.2 as the default for new games stays open until release.
- Release builds clean. `atmosphere-turbines.feature` in `pickle-pehg8ifk`, windowed: the settings scenario passed (Balanced for new settings, stored choices kept, old files without a speed read as Balanced).
- **Not passed:** the live turbine scenario stopped in both launches (`pickle-3av5ggx9`, `pickle-pehg8ifk`) at "No suitable directional wind hour found in year 0 at the Beijing twin", before it reached any turbine. Lowering its 3.0 m/s limit to 2.2 did not help and was undone. **Open.** It last passed on 29 December (`pickle-nsvsjir0`), at hour 946 with 3.41 m/s, on a site that averaged only 1.20 m/s. The 6C-3 shelter among hills came later and probably calmed the site further. This is not proven. The offline `turbine` checks pass. Turbines under 1.2 have therefore not been checked live since 6C-3. Proposed: move the scenario to a windier site, have it print the strongest hour if it finds none, and run it once.
- Owner asked what Real Earth (Worldbuilder) does with the mod. It loads without errors and gets RimWorld's normal weather, because it has no Planetsmith climate. [Run and evidence](docs/atmosphere/6c5-checker.md#real-earth-cannot-run-12-weather-yet--31-december-2026). The page says so and recommends Earth-like planet. Full support stays with the standalone release.
- The owner asked for a brief to bring a basic Real Earth loader into 1.2: [6H, for Antigravity](docs/atmosphere/6h-real-earth-loader.md). The owner added measured sea temperatures: offline they raise Real Earth from 51 to 70 typhoons a year, against 69 on the ERA5 Earth. Merged, see below. It ran on its own branch beside 6E and is dropped from 1.2 if it is not accepted before 6F.
- **Next:** on approval, merge `main` into `showcase-capture`, search storm dates offline, then one still per shot. Local `main`, unpushed.

### 6H H3 review fixes · 31 December 2026 · Codex on real-earth-loader

- [H3 evidence](docs/atmosphere/6h-real-earth-loader.md#h3-review-fixes--31-december-2026--codex). Restored the climate scenario, pinned exact site values and timed landing work across callers. Tests and documentation only.
- .NET 10 `dotnet build <project> -c Release --no-restore` passed for `src/LocalWeather.csproj` and `tests/Pickle.Steps/LocalWeather.Steps.csproj`. Windowed `run_pickle.py --scenario-seconds 480` with profiles/filters `realearth-h3/real-earth.feature`, `realearth-h2/real-earth-climate.feature` and `control-11dev/real-earth-control.feature` passed 3/3. Unrelated suites skipped per scope.
- Measured landing work peaked at 22.31 ms in a frame. Visible smoothness remains unconfirmed. No runtime tuning, H4 or merge. The approved 6E carryovers remain separate.

### 6E fourth draft · 31 December 2026 · Claude Code

- [Page](docs/workshop/description-1.2.draft.en.txt) revised on the owner's notes: Planetsmith named at the top, two wind maps, the Sky Panel explained, bomb cyclones, map and colony pictures for storms, and site searches described as estimates. About 7,900 characters with real image links, limit 8,000. [Media list](docs/atmosphere/6e-presentation.md).
- Trial wind maps made offline for an Earth-like planet and Real Earth. **B2 and the Real Earth line go in only if 6H joins 1.2**; the fallback line is in the media list. No code changed and no game launched.
- **Open for the owner:** [strong everyday wind over open sea near the equator](docs/atmosphere/6e-presentation.md#open-strong-everyday-wind-near-the-equator), rare, and rarer still on coasts. Cause unknown. Also still open: approval of this draft, and the live turbine check.
- 6H: Antigravity reports H1 and H2 done and is on H3, on `real-earth-loader`. Not reviewed here yet; that is H4.
- **31 December 2026, later.** The owner approved the page and picture list. 6H passed its [H4 review](docs/atmosphere/6h-real-earth-loader.md) on `real-earth-loader`, and the owner decides whether to merge it. **Next in 6E:** merge `main` into `showcase-capture`, search storm dates offline, then one windowed still per shot.
- **6H merged into `main`** at the owner's request. Real Earth runs 1.2 weather. The owner asked for the stills to reuse the 1.1 colonies and show Henry with a name label.
- **First 6E stills taken**, from copies of the 1.1 colonies with real 1.2 storms. [Shots, hours and settings](docs/atmosphere/6e-presentation.md#first-stills-31-december-2026). The last typhoon, cloud shadow and turbine runs passed; Quiet Hollow found no suitable hour and Flatiron replaces it. Capture code is on `showcase-capture`. **Next:** the owner approves the stills, then raw clips in which everyone in view has a sensible job, then GIFs.
- **Raw 6E clips filmed** after the owner approved the stills. [Clips, checks and a drawing fix](docs/atmosphere/6e-presentation.md#raw-clips-31-december-2026). Capture code is on `showcase-capture`. **Next:** the owner approves the raw clips, then GIFs.

### History path cleanup · 31 December 2026 · Antigravity

- Replaced hardcoded local project paths across 6 docs and tools with relative `.local/` paths and environment variable overrides (`LW_REAL_BIN`, `LW_ERA5_BIN`, `LW_REAL_EARTH_DATA`), documented in [6H](docs/atmosphere/6h-real-earth-loader.md), then merged `main` into `showcase-capture` (leaving `real-earth-loader` to the rewrite).
- Rewrote `main`, `showcase-capture` and `real-earth-loader` in a separate bare mirror with `git-filter-repo` (`572` commit hashes changed; tags `v1.0.0`, `v1.0.0-hidden.5` and `v1.1.0` unchanged; authors, dates and messages preserved), verified zero username occurrences across all 11,060 objects, and reset all three worktrees with `git reset --keep`.
- Updated `598` rewritten commit hashes across `77` doc files from `commit-map` (leaving unchanged hashes, `63a723e`, `release-9882747` and `workshop-preview-9882747` intact).
- Checks: Release builds of `LocalWeather`, `LocalWeather.Steps` and `Check6H` clean (`0` warnings/errors), `build_sea_table.py` syntax OK, no game launch. Backup bundle preserved at `~/local-weather-backup-2026-12-31.bundle`.
- 6E open items stand (owner-approved carryover). Local `main` is unpushed awaiting the owner's `--force-with-lease` decision.

### 6E finished · 31 December 2026 · Claude Code

- The owner approved the GIFs and turbine picture. [Final media](docs/atmosphere/6e-presentation.md#final-media-31-december-2026). The page has its captions, and `About.xml`, README, update note and one in-game tip follow 1.2.
- Checks: XML valid, build clean, page under Steam's limit, no link repeated. Text only, so no game launch.
- The path cleanup was checked and pushed: `main` on GitHub matched `7f89366`.
- **Still open, owner decides:** the [turbine test](docs/atmosphere/6e-presentation.md) needs a windier site, rare [strong wind near the equator](docs/atmosphere/6e-presentation.md#open-strong-everyday-wind-near-the-equator), and 1.2 as the default at release.
- **Next:** 6B-3 translation.

### 1.2 is the default · 31 December 2026 · Claude Code

- **Owner's decisions.** New games start with 1.2 and the "in testing" wording is gone. The live turbine test is not needed. The equator winds are [deferred until after 1.2](docs/atmosphere/6e-presentation.md#open-strong-everyday-wind-near-the-equator).
- Settings without a stored choice now use 1.2. Saves without a recorded model still load as 1.1 (read in `ColonyWeather.Expose`).
- Checks: XML valid, mod and test steps build clean. No game launch. Older scenarios for 1.1 weather that rely on the default need a profile with 1.2 switched off.
- 6E has nothing open. **Next:** 6B-3 translation.

### 6B-3 translation · 31 December 2026 · Claude Code

- Japanese and Simplified Chinese are complete for the game text and the 1.2 Workshop page, with their own turbine pictures. [Details and what was not seen](docs/atmosphere/6-release-plan.md).
- Checks: keys, placeholders and XML match English, build clean, one windowed run per language passed 1/1 (`languages-6b3.feature`, pictures in ignored `.local/atmosphere/6b3/look/`).
- The owner accepted the Chinese, so 6B-3 is closed. **Next:** [6F visual review](docs/atmosphere/6f-visual-review.md), Antigravity.
- **Owner review, same day:** storm wind damage is now 风暴伤害 in the game and on the page. The English page lists the three included languages near the bottom.

### 6F deferred, 6G briefed · 31 December 2026 · Claude Code

- The owner skipped the 6F visual review for now. Its unseen scenes stay listed in [the brief](docs/atmosphere/6f-visual-review.md).
- [6G staging](docs/atmosphere/6g-staging.md) goes to Antigravity instead of Codex.
- Source Link wrote the local folder path into the DLL's debug data, in 1.1.0 as well. It is off, and the Release build is clean by `tools/release/check_dll.py`.
- **Next:** 6G, Antigravity. Then Gate F, the owner's upload.

### New preview · 31 December 2026 · Claude Code

- The owner approved the [new preview](docs/atmosphere/6e-presentation.md#new-preview-31-december-2026), now in `Mod/About/`. The winter storm GIF was refilmed to match the new fronts.
- Winter storm fronts lost their pale outline and start outside the L. Build clean, seen in the game. No other tests run.
- **Next:** 6G, Antigravity, unchanged.

### 6G staged, awaiting Gate F · 31 December 2026 · Antigravity

- Release revision `3a13048` on local `main` (unpushed, untagged). Metadata/notices/changelog committed in `c195859` (1.2.0, NumPy BSD-3 + PCG64 MIT + Julia ziggurat MIT in `NOTICE.txt`, staged `CHANGELOG.md` entry).
- Clean load of `c195859` caught `AtmosphereWinds.Solve` stalling at `1.4e-6` on 30%-coverage planet `gourd` (falling back to 1.1). Fixed in `3a13048` with up to 3 true-residual restarts and `omega` guard (`planet-check` passed, already-converged planets unchanged).
- Staged `101` allowlisted files (`3,259,350` bytes) to `.local/release-stage/release-3a13048/LocalWeather` (`check_dll.py` clean, DLL SHA-256 `39df055f2740d286b352f8287111322d95b59283b549caf46fe7e3a637b894e8`, 19 valid XML, 668 matching EN/JA/ZH keys, `Preview.png` `1,027,498` bytes, privacy clean).
- Clean windowed all-DLC load of a copy passed (`tapir`, 30% coverage, 0 errors/warnings, `[Local Weather] New weather ready for 1 map(s)`, `<localWeatherModel>12</localWeatherModel>` saved). Clean stage untouched (`manifest.sha256` OK) and linked at `RimWorld.app/Mods/LocalWeather`. Upload folder ready at `.local/release-stage/release-3a13048/page/` (`release-c195859/page/` preserved untouched).
- **Next:** Owner uploads Steam Artwork images and pastes links to update the three drafts, then **Gate F** upload.

### Gate F verified, 1.2.0 published · 31 December 2026 · Antigravity

- Owner uploaded `1.2.0` to Steam Workshop item `3855699905`. Verified via `GetPublishedFileDetails`: Public (`visibility: 0`), `time_updated: 1798700818` (`2026-12-31T16:06:58+09:00`), manifest `3213009992505104630`, `file_size: 3834960`, updated description (`7,883` chars / `7,905` bytes, 8 Steam Artwork embeds) and preview. Local subscribed copy synced `1.2.0`.
- All 10 SHA-1-verified Steam Artwork URLs inserted into `docs/workshop/description.{en,ja,zh-Hans}.txt` (`63ed0a0`); English trimmed under 8,000 CRLF bytes (`801e5e6`).
- Confirmed `Mod/About/PublishedFileId.txt` (`3855699905`), unlinked `RimWorld.app/Mods/LocalWeather` (restoring the pre-6G empty `Mods/` folder), and created annotated tag `v1.2.0` at release revision `3a13048`. Local `main` and `v1.2.0` remain unpushed awaiting owner approval.

### 1.2.0 released · 31 December 2026 · Claude Code

- **Gate F passed.** The owner uploaded 1.2.0. The Steam item is public, updated 16:06 JST, with no image placeholders left in the English page. The staged files still match their manifest. The Steam download was not compared.
- Release revision `3a13048`, tagged `v1.2.0`. [Change note](docs/workshop/update-1.2.0.txt).
- **Deferred by the owner:** the [6F visual review](docs/atmosphere/6f-visual-review.md) and the rare strong wind near the equator.
