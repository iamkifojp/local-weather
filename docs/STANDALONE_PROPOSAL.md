# Proposal: Standalone Local Weather & Physical Atmosphere Roadmap

**Planned for the next release · owner decision, 27 December 2026.** The current release keeps Planetsmith required. The [revised roadmap](../IMPLEMENTATION_PLAN.md#atmosphere-roadmap) and its [world data rules](../IMPLEMENTATION_PLAN.md#world-data-rules) govern scope and order. Stage T1 adds only the neutral input and the Planetsmith reader. The rest of section 4 waits for the next release. Where this document differs, the roadmap applies. Sections below are the earlier proposal.

**Earlier status:** on hold by owner decision, 21 December 2026

**Baseline:** Local Weather `1.1.0` (RimWorld 1.7, published on Steam Workshop `3855699905`)

## Decision and priorities

Planetsmith remains required. Keep this proposal for future review. Neither the provider refactor nor the physical atmosphere engine is scheduled. The [implementation plan](../IMPLEMENTATION_PLAN.md#standalone-hold) records the handoff.

1. **Polish 1.1.x first.** Use Workshop reports to prioritize storm balance, warning clarity and compatibility. Follow up on Windows verification and discrepancies between forecast information and storms that other weather mods suppress.
2. **Consider moving fronts independently.** They could give current players advance warning of a wind shift, rain and a temperature drop. They can use the existing storm calendar, forecast and map rendering without a new climate source. The owner has yet to schedule this feature.
3. **Revisit standalone if players need it.** Look for repeated requests from players who want weather in an existing colony or want to keep another world generator. The main benefit is access for those players. Existing Planetsmith colonies would see little immediate benefit from a second climate source.
4. **Keep atmospheric simulation experimental.** Evaluate terrain effects, moisture transport and emergent monsoons separately. None is a prerequisite for standalone support.

## 1. Objective if reopened

Make **Local Weather** work as a **standalone mod** on vanilla RimWorld 1.7 and alongside compatible world-generation mods—while keeping **Planetsmith** fully supported as an optional, first-class climate source.

## 2. Core Invariants (Must Preserve)

1. **Zero save state:** No `WorldComponent`, `MapComponent`, `GameComponent`, or custom `Def`s. All derived fields live in memory (keyed via `WeakReference` / `ConditionalWeakTable<World, ...>`) and recompute deterministically from `World` + `PlanetLayer` + `world.info.Seed` + `tick`.
2. **Non-invasive world generation:** Never alter biomes, annual rainfall totals, terrain, or NPC settlement placement.
3. **Tile/layer-keyed evaluation:** Evaluate against `(PlanetLayer, tileId)` on the root surface rather than assuming static `Map` bindings (keeps orbital/pocket maps safe and stays compatible with moving-window mods).
4. **Planetsmith parity:** When Planetsmith is active, Phase 1 must remain bit-for-bit identical to `1.1.0` for all existing Planetsmith players.
5. **Public API v1 stability:** Keep existing `API v1` signatures and semantics intact.

## 3. Recommended scope if reopened

Keep one Workshop item, one settings interface and one weather engine. First isolate the nine direct Planetsmith consumers and verify parity. Then evaluate a conservative vanilla provider against the same gameplay outcomes. The pure calculations in `src/Climate/` are already independent of the Planetsmith assembly.

**Calibration is the largest uncertainty.** Planetsmith generates climate and geography together. A standalone provider has to infer climate from a finished world. When a predicted rain shadow conflicts with a wet biome, preserve the world's rainfall and limit the inferred effect. Compare inland temperature swings, storm frequency, typhoon formation and landing forecasts across representative sites before adopting existing thresholds.

## 4. Phase 1 — Standalone Architecture & `IClimateProvider`

### 4.1 Current Planetsmith Coupling Audit

`src/Climate/` is already 100% Planetsmith-free. Only **9 files** in `src/` import `Planetsmith`:

| File | What it reads from Planetsmith |
|---|---|
| `src/Game/TileClimateReader.cs` | `PlanetsmithClimateCache` (`IsValid`, `Continentality`, `AridityIndex`, `RainShadow`, `CoastalAnomaly`, `FlowAccumulation`, `MonsoonStrength`, `WinterMinimumTemperature`, `SummerMaximumTemperature`), `PlanetsmithWorldComponent.Settings.tuning`, `MonsoonPass.RainfallAt`, `GenerationContext.UNSET_SEASONAL_TEMPERATURE` |
| `src/Game/TileWindReader.cs` | `PlanetsmithClimateCache.IsValid`, `StormTrack`, `WindModel.PrevailingWind` |
| `src/Game/TileWindFactor.cs` | `PlanetsmithClimateCache` (`IsValid`, `StormTrack`, `MonsoonStrength`), `PlanetsmithWorldComponent.Settings.tuning` |
| `src/Game/TileStormReader.cs` | `PlanetsmithClimateCache` (`StormTrack`, `SummerMaximumTemperature`), `PlanetsmithWorldComponent.Settings.tuning`, `MonsoonPass.RainfallAt` |
| `src/Game/TileTyphoons.cs` | `PlanetsmithClimateCache` (`StormTrack`, `SummerMaximumTemperature`, `WinterMinimumTemperature`, `Continentality`) |
| `src/Game/ScheduledWeather.cs` | `PlanetsmithClimateCache` (`Continentality`, `StormTrack`) for cache invalidation |
| `src/Game/TemperatureExtremes.cs` | `PlanetsmithClimateCache` (`IsValid`, `Continentality`, `StormTrack`) |
| `src/Game/TyphoonWorldLayer.cs` | `PlanetsmithClimateCache` (`StormTrack`, `SummerMaximumTemperature`, `WinterMinimumTemperature`) |
| `src/Filters/TileTraits.cs` | `PlanetsmithClimateCache` (`IsValid`, `Continentality`) |

### 4.2 Provider Boundary (`IClimateProvider`)

Introduce a single internal provider interface + immutable world-cache version token (replacing repeated `ReferenceEquals` checks on raw `float[]` arrays across those 9 files):

- **Cache identity:** A monotonic `WorldClimateToken` (or reference-equatable `IClimateSnapshot` bound to a `World` + `PlanetLayer`) so `TileWindFactor`, `ScheduledWeather`, `TemperatureExtremes`, `TileTyphoons`, `TyphoonWorldLayer`, and `TileTraits` only check snapshot identity instead of Planetsmith's internal arrays.
- **Data contract:**
  - `bool IsValid`
  - `TileClimate` (with `ClimateFields` bitmask — already exists)
  - `WindBelts` (own value type wrapping `float[] North`, `float[] South`, and `BeltLatitude(Vector2 longLat)`)
  - `Vector3 PrevailingWind(PlanetTile tile)` (or `(Vector3 center, Vector2 longLat)`)
  - `float MonsoonShareAt(int tileId, float annualRainfallMm)` / `float MonsoonStrengthAt(int tileId)`
  - `bool TryGetSeasonalTemperatures(int tileId, out float winterMin, out float summerMax)`
  - `bool TryGetSwingInputs(PlanetTile tile, out float continentality, out float aridity)`

### 4.3 Optional Planetsmith Loading

- Prefer a small optional bridge DLL after verifying conditional loading on RimWorld 1.7. Keep the core assembly free of Planetsmith types. Retain load order and remove the hard dependency only once both paths work.
- Select the source by world and root layer. An invalid cache alone cannot distinguish these cases.

| State | Recommended behaviour |
|---|---|
| Planetsmith data ready for this world | Use Planetsmith, preserving the existing rounding and saved precision in storm and wind calculations. |
| Planetsmith initializing | Return unavailable and retry later. Never cache a temporary fallback. |
| Planetsmith active on a legacy save without climate data | Preserve neutral behaviour. Any opt-in needs a separate API decision. |
| Planetsmith absent on a supported surface | Use standalone estimates. Document their origin and resolve the [API v1 legacy-save contract](API.md) before exposing them. Leave unavailable fields such as drainage unflagged. |
| Unsupported layer | Return neutral or unavailable results. |

### 4.4 Phase 1 Baseline `StandaloneClimateProvider`

Before building the full Phase 2 physics, ship a fast, deterministic baseline provider computed once per `World` (in memory, zero save state) so standalone mode works end-to-end immediately:

- **Wind belts (`WindBelts`):** Pure zonal Trade Winds / Westerlies / Polar Easterlies with a deterministic `world.info.Seed` Rossby wave for `North`/`South`.
- **Continentality (0–1):** Start with Planetsmith’s distance scaling (20 tiles on an ordinary planet for full continentality). Recalibrate before shortening that distance.
- **AridityIndex (0–3):** Computed per tile from vanilla `tile.rainfall` vs. temperature-based potential evaporation (`tile.temperature`).
- **RainShadow (0–1):** Step 2–4 tiles upwind along `PrevailingWind` and score upwind elevation/mountain barriers above the tile's elevation.
- **Ocean seasonal temps & `CoastalAnomaly`:** Ocean summer/winter temperatures from RimWorld's `GenTemperature` seasonal amplitude; coarse cold/warm current anomaly from latitude + east/west coastal orientation.
- **Monsoon proxy (opt-in pending calibration):** Geographic proxy from subtropical/tropical latitude, landmass/ocean proximity, and sufficient vanilla rainfall without changing stored annual rainfall. Measure actual rainy time separately because weather odds cannot guarantee an annual total.

---

## 5. Experimental ideas for a physical atmosphere

These ideas can be assessed separately. Keep Planetsmith authoritative on its worlds. Consider dynamic wind and fronts on top of its climate without running a competing monsoon solver.

### 5.1 Mountains & Wind Flow Modification
- Start from the planetary zonal wind belts.
- Compute local terrain elevation gradients (`dElev`) across tile neighbors.
- **Deflection & channeling:** Rotate the tangent wind vector away from steep upslope barriers (channeling flow parallel to mountain chains and through passes) while attenuating cross-barrier wind speed.
- **Surface friction:** Higher wind speed over open ocean (low roughness), gradual drag over flat land, stronger drag over hills/mountains.

### 5.2 Water Mass, Land Moisture & Emergent Monsoon Formation
Real-world monsoons are continent-scale seasonal sea breezes driven by:
1. **Differential heating:** Large landmasses heat and cool much faster than oceans, creating a summer continental thermal low and winter continental high.
2. **Pressure-gradient inflow + Coriolis:** Moist oceanic air flows inland toward the summer low, deflected by Coriolis (right in NH, left in SH).
3. **Orographic lift & winter reversal:** Onshore moist air forced over rising terrain dumps heavy summer rain; in winter, the pressure reverses and dry air blows offshore.

**Grid-level approximation (no heavy CFD required):**
1. **Smoothed landmass / thermal-mass field:** Run a few diffusion passes over the land/ocean mask (~800–1,500 km equivalent radius). Large continents build strong thermal contrast; small islands barely register.
2. **Seasonal thermal wind:** Take the gradient of the smoothed landmass field (pointing ocean → continental interior in summer, reversed in winter), apply Coriolis deflection by hemisphere, and blend with the zonal wind belts + mountain deflection.
3. **Downwind moisture advection:** Propagate a scalar moisture field along the seasonal wind vectors:
   - Ocean tiles recharge moisture as a function of sea temperature.
   - Land tiles gradually lose moisture with distance traveled over land.
   - Upslope flow over mountains causes sharp moisture drop (orographic windward rain + leeward rain shadow).
4. **Emergent monsoon strength:** Compute seasonal contrast from `(summer onshore moisture flux) - (winter offshore moisture flux)`, normalized against the tile's existing `annualRainfall` so deserts stay dry and wet/dry seasons emerge from geography rather than hard-coded latitude bands.

### 5.3 Physical Wind Speed
- Derive base wind speed from the local wind vector magnitude (zonal belt + seasonal monsoon thermal gradient + ocean fetch + mountain channeling/blocking), modulated by passing fronts and storms.
- Retain the existing `Gentle` / `Balanced` / `Realistic` / `Extreme` / `Custom` scaling clamps so wind turbines and Dubs Bad Hygiene wind pumps stay balanced on high-wind coasts and mountain passes.

### 5.4 Moving Weather Fronts
- Reuse the stateless, deterministic architecture proven by `TyphoonSchedule` and `TyphoonWorldLayer`.
- Generate mid-latitude frontal systems (~30°–60°, moving west-to-east along the Westerlies / `StormTrack`), deterministic from `(worldSeed, tick)`:
  - **Leading warm front:** Broad band of steady rain or snow, gradual pressure/wind shift.
  - **Trailing cold front:** Narrower band of heavier rain/squalls/thunderstorms, sharper wind shift, and post-frontal temperature drop.
- Optional world-map overlay (matching the `1.1.0` typhoon presentation style) and colony forecast integration.

---

## 6. Review recommendations and remaining evidence

- **Partial planets.** Treat clipped terrain as unknown. Reduce effects that depend on missing ocean or upwind observations near the edge. Check 30% and 50% coverage before claiming support.
- **Performance.** Measure generation, reload and first query separately. Treat 100 ms for a full planet as a provisional target until profiled. Keep world-wide calculations out of weather queries.
- **Fronts.** Feed moving systems into `ScheduledWeather` so the Weather tab, alerts and map agree. Replace overlapping fixed events where appropriate and compare precipitation frequency to avoid double counting. Preserve typhoon priority.
- **Verification if Phase 1 opens.** Follow the repository’s scoped testing policy. Build and compare affected Planetsmith outputs against 1.1.0, including saved precision. Check startup, weather and UI without Planetsmith installed. Cover reload, world switching and legacy cache readiness in the affected provider checks. No full matrix is implied.
