# Planetsmith: Local Weather — Submod Design Proposal

**Target Game Version:** RimWorld 1.6 / 1.7  
**Required Dependency:** `brrainz.harmony`, `aspctt.planetsmith` (Planetsmith)  
**License:** GPL-3.0-or-later (required for derivative/linked works under Planetsmith's license)

---

## 1. Executive Summary

**Planetsmith** replaces RimWorld’s threshold-based biome placement with a physical climate simulation—calculating prevailing wind belts, wandering storm tracks, rain shadows, ocean currents, monsoons, watersheds, and Köppen climate zones during world generation. While **PlanetsmithSeasons** carries the planet's axial tilt and seasonal temperature range into active play, local map weather (`WeatherDecider`), daily temperature curves (`GenTemperature`), and wind behavior (`WindManager`) still fall back to generic vanilla biome tables.

**Planetsmith: Local Weather** is a lightweight C# Harmony companion mod that bridges Planetsmith's persisted per-tile climate data into local map meteorology. Instead of running a heavy real-time fluid dynamics solver, it translates the climate parameters Planetsmith has already computed for each tile into seasonally aware weather weights, continentality-scaled day-night temperature swings, and geographically grounded wind behavior.

---

## 2. Design Goals & Non-Goals

### Goals
* **Bridge Macro-Climate to Local Play:** Ensure a tropical monsoon coast (`Am`/`Aw`), a leeward rain-shadow steppe (`BSk`), and a cold-current oceanic shore (`Cfb`) feel distinct day-to-day after landing, not just on the world map.
* **Preserve World-Gen Guarantees:** Keep daily mean temperatures unchanged so growing periods, crop survival thresholds, and Köppen classifications previewed during landing-site selection remain accurate.
* **Negligible Tick Overhead:** Read cached tile arrays and apply lightweight arithmetic inside existing vanilla hooks rather than adding per-cell map grids or continuous background solvers.
* **Plug-and-Play Save Safety:** Store zero custom data in save files so the submod can be added to or removed from an existing Planetsmith save at any time without save corruption.

### Non-Goals
* **No Indoor Airflow, Pressure, or Gas Simulation:** Avoid per-cell indoor pressure spikes, oxygen depletion, wall/roof blowouts, or mandatory HVAC ductwork micromanagement.
* **No Terrain or Biome Mutation:** Never alter tile biomes, elevations, or river paths after world generation.

---

## 3. Technical Architecture & Data Contract

Planetsmith serializes its post-generation climate fields inside `PlanetsmithWorldComponent` via `PlanetsmithClimateCache` (encoded as 16-bit half-floats and restored on `PostLoadInit`). Because these fields are exposed as `public static` properties in the `Planetsmith.Generation` namespace, the submod can reference `Planetsmith.dll` as a compile-only assembly (`<Private>False</Private>`) without reflection or patches to Planetsmith itself.

### Available Tile Inputs (`PlanetsmithClimateCache` & `WindModel`)
* `PlanetsmithClimateCache.IsValid`: Master boolean guard confirming the active world contains valid Planetsmith climate arrays.
* `MonsoonStrength` (`0.0` to `1.0`): Seasonal summer rainfall intensity driven by onshore tropical winds.
* `RainShadow` (`0.0` to `1.0`): Share of moisture stripped from arriving air by upwind topography.
* `AridityIndex` (`0.0+`): Effective moisture weighing rainfall against potential evaporation (`< 0.2` arid, `>= 0.65` humid).
* `Continentality` (`0.0` to `1.0`): Exposure scale from maritime coast (`0.0`) to deep continental interior (`1.0`).
* `CoastalAnomaly` (`float`): Signed ocean-current effect—positive for warm/damp onshore currents, negative for cold coastal upwelling.
* `FlowAccumulation` (`0.0` to `1.0`): Logarithmic watershed runoff (`~0.0` on ridges, `~1.0` in major river valleys).
* `WindModel.PrevailingWind(center, longLat, StormTrack)`: Computes the 3D surface wind direction vector from the planet's saved wandering storm track.

### Safety Guards
Every Harmony patch will exit immediately and defer to vanilla behavior if:
1. `!PlanetsmithClimateCache.IsValid`
2. The map's `PlanetTile` is invalid or `!tile.Layer.IsRootSurface` (preventing interference with orbital layers or pocket dimensions)
3. Any queried cache array is `null` or `tile.tileId >= array.Length`

---

## 4. Core Simulation Systems (MVP)

### System 1: Seasonal & Geographic Weather Weights
**Hook:** `[HarmonyPostfix]` on `WeatherDecider.CurrentWeatherCommonality(WeatherDef weather)`

In vanilla RimWorld, precipitation probability is flat across all four quadrums, which is why Planetsmith's `KoppenClimate` classifier explicitly treats monsoon rain as an analytical summer surplus when sorting `Am`, `Aw`, and `Cwa`/`Dwa` zones. This patch brings that seasonal split into live weather selection:

* **Monsoon Wet/Dry Cycle (`MonsoonStrength > 0.1`):**
  * Determine seasonal phase `S` (`-1.0` at mid-winter solstice to `+1.0` at mid-summer solstice) using `GenDate.DayOfYear` and hemisphere (`longLat.y >= 0f`).
  * **High-Sun Wet Season (`S > 0`):** Multiply `Rain`, `RainyThunderstorm`, and `FoggyRain` weights by `1.0 + (MonsoonStrength * S * 2.0)`, while scaling `Clear` down toward `0.35x` at peak monsoon.
  * **Low-Sun Dry Season (`S < 0`):** Suppress precipitation weights down toward `0.25x` and boost `Clear` (`1.0 + MonsoonStrength * |S| * 1.5`), creating an authentic dry season without altering annual water totals.
* **Rain-Shadow & Interior Aridity (`RainShadow > 0.2` or `AridityIndex < 0.35`):**
  * Scale down sustained rain (`Rain`, `FoggyRain`) by `1.0 - (RainShadow * 0.6)`.
  * Scale up `DryThunderstorm` in warm weather (`1.0 + RainShadow * 1.2`) to reflect dry convective storms and brushfire hazards in leeward basins.
* **Cold Coastal Upwelling & Valley Mist (`CoastalAnomaly`, `FlowAccumulation`):**
  * When `CoastalAnomaly < -0.15` (cold offshore current), boost `Fog` commonality by up to `2.5x`, weighted toward dawn/morning hours (`GenLocalDate.HourOfDay` between `04:00` and `10:00`).
  * When `FlowAccumulation > 0.6` (major valley floor), apply a mild morning boost (`~1.4x`) to `Fog` and `FoggyRain`.

### System 2: Continentality-Driven Diurnal Temperature Swings
**Hook:** `[HarmonyPostfix]` on `GenTemperature.OffsetFromSunCycle(int absTick, int tile)`

Vanilla RimWorld applies an identical sinusoidal day-night temperature swing (`±7°C`) to every tile on the globe. Scaling this offset based on `Continentality` and `AridityIndex` creates realistic thermal inertia without shifting the daily or monthly mean temperature:

```csharp
float dryness = 1f - Mathf.Clamp01(aridityIndex / 0.8f);
float swingMultiplier = Mathf.Lerp(0.65f, 1.25f, continentality) + (dryness * 0.20f);
__result *= Mathf.Clamp(swingMultiplier, 0.60f, 1.50f);
```

* **Maritime Coasts (`Continentality ~ 0.0`, humid):** Dampens daily swing to `~0.65x` (`±4.5°C`), producing mild nights and moderated afternoons.
* **Arid Continental Interiors (`Continentality ~ 1.0`, `AridityIndex < 0.2`):** Widens daily swing up to `1.45x–1.50x` (`±10°C`), making interior deserts and steppes hot by afternoon and crisp at night.

### System 3: Geographic Wind Exposure & Prevailing Direction
**Hook:** `[HarmonyPostfix]` on `WindManager` target wind calculation

* **Exposure & Relief Scaling:** Modulate target wind speed within a conservative `0.75x–1.30x` band—boosting gusts on exposed coasts (`Continentality < 0.15`) and high-elevation ridges (`tile.elevation > 1000f`), while dampening wind in sheltered interior basins (`FlowAccumulation > 0.6` and `Continentality > 0.5`).
* **Prevailing Wind Direction:** Expose a lightweight helper querying `WindModel.PrevailingWind` (with seasonal direction reversal on high-`MonsoonStrength` tiles) so visual/audio weather effects or compatible downstream mods can align wind slant with planetary circulation.

---

## 5. Calibration Guardrails & Mod Compatibility

### Balance Safeguards
* **Clamped Weather Multipliers:** All `WeatherDef` weight multipliers are clamped to `[0.25f, 3.0f]` with a minimum floor on `Clear` weather. This prevents runaway storm loops (which cause perpetual darkness mood debuffs and outdoor item deterioration) and ensures modded weather types (e.g., *Vanilla Events Expanded*, *Regrowth*) remain able to roll.
* **Crop-Safe Diurnal Bounds:** Capping the diurnal swing multiplier at `1.50x` adds at most `~3.5°C` to predawn lows in deep interiors—preserving spring/autumn crop viability in mid-latitude temperate forests (`Dfa`/`Dfb`/`Cfb`).
* **Mod Settings Sliders:** Expose three global intensity sliders (`0%` to `200%`, defaulting to `100%`) for **Seasonal Weather Contrast**, **Diurnal Temp Swing**, and **Wind Exposure Scaling** so players can tune severity without editing XML.

### Compatibility Matrix
* **Modded Biomes & Weather:** Works automatically with any biome or weather mod because it scales `WeatherDecider` weights dynamically rather than replacing biome XML definitions.
* **Atmosphere Overhaul:** Explicitly marked incompatible in `About.xml` (`incompatibleWith`), as Atmosphere Overhaul overrides RimWorld's weather and temperature engines directly.
* **Realistic Axial Tilt / Earth-Like Planet:** Fully compatible; Planetsmith already accounts for external axial tilt in its cached climate fields.

---

## 6. Implementation & Verification Plan

1. **Phase 1 — Project Scaffold & Diagnostics:**
   * Set up C# project targeting `.NET Framework 4.7.2` (RimWorld 1.6/1.7 standard) referencing `Assembly-CSharp.dll`, `UnityEngine.CoreModule.dll`, `0Harmony.dll`, and `Planetsmith.dll`.
   * Add a debug inspector readout (or dev-mode command) showing the active map tile's cached Planetsmith metrics alongside live weather weight multipliers and diurnal amplitude.
2. **Phase 2 — Core Patches (`WeatherDecider` & `GenTemperature`):**
   * Implement System 1 and System 2 with `ModSettings` intensity sliders.
   * Run a headless 60-day year simulation across four reference Köppen tiles (`Am` tropical monsoon, `Cfb` oceanic temperate, `Dfb` humid continental, `BWh` hot interior desert), logging daily min/max temperatures and weather distribution counts to verify seasonal transitions and crop safety.
3. **Phase 3 — Wind Exposure & Optional Upwind Fronts:**
   * Implement System 3 wind exposure scaling.
   * Evaluate a lightweight `WorldComponent` storm-front wave traveling along Planetsmith's `UpwindGraph` / `StormTrack` to correlate multi-day low-pressure systems with mountain rain shadows.