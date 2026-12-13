# Planetsmith Local Weather — Public API (v1)

Namespace: `PlanetsmithLocalWeather`
Entry point: `PlanetsmithLocalWeather.LocalWeatherAPI` (assembly `LocalWeather.dll`)
Package ID: `iamkifojp.planetsmithlocalweather` (RimWorld 1.7)

## Overview

`LocalWeatherAPI` provides read-only, immutable snapshots of Planetsmith-derived tile climate traits, seasonal phase, live outdoor conditions, and active Local Weather modifiers.

- **Main-thread rule:** Every query that reads RimWorld game objects or `PlanetsmithClimateCache` (`TryGetTileClimate`, `TryGetSeason`, `TryGetConditions`, `TryGetModifiers`) must be called on RimWorld's main thread (`UnityData.IsInMainThread`).
- **Zero-side-effect guarantee:** Queries never allocate or log during normal lookups, never draw from `Verse.Rand`, never trigger world generation, and never call the patched `WeatherDecider.CurrentWeatherCommonality` method.
- **No permanent negative caching:** If a query returns `false` (for example, too early during world generation), retry later once `Find.World` and Planetsmith's climate cache are ready.
- **`API only` preset:** Selecting `API only` disables all gameplay weather/temperature changes and player-facing UI additions while keeping `TryGetTileClimate`, `TryGetSeason`, `TryGetConditions`, and `TryGetModifiers` active (`Modifiers` reports `WeatherFactor = 1f` and `DailySwingFactor = 1f`). The reason is usually `FactorReason.FeatureOff`. A weather Local Weather never adjusts, such as `Clear`, reports `WeatherNotAdjusted` whatever the settings.

## Safe Load Timing

| Stage | `TryGetTileClimate` | `TryGetSeason` | `TryGetConditions` / `TryGetModifiers` |
|---|---|---|---|
| Before `World` exists (main menu) | `false` | `false` | `false` |
| During `BiomePass` in worldgen | `false` (climate cache not yet populated) | Not guaranteed. It can return `true` with only the seasonal phase, so check `HasSummerPhase` and `HasPotentialRainFactor` | `false` |
| First NPC settlement (`TileFinder.RandomSettlementTileFor`) & post-worldgen | `true` (all 11 `ClimateFields` when Planetsmith generated the world) | `true` (climate data is enough; check `HasSummerPhase`) | `false` until a surface map is initialized |
| Initialized surface colony map | `true` | `true` | `true` |
| Orbital map (`Orbit` layer) | `false` | `false` | `TryGetConditions`: `false`; `TryGetModifiers`: `true` with neutral `1f` factors |
| Pocket map (`map.IsPocketMap`) | `N/A` (invalid tile) | `N/A` | `TryGetConditions`: `false`; `TryGetModifiers`: `true` with neutral `1f` (`FactorReason.PocketMap`) |
| Legacy save created without Planetsmith | `false` | `true` with the season phase only (`HasPotentialRainFactor = false`), or `false` where the tile has almost no seasonal temperature change | `TryGetConditions`: `true`; `TryGetModifiers`: `true` with neutral `1f` (`FactorReason.ClimateUnavailable`) |

> On Planetsmith 2.2.0, the settlement timing probe sampled both queries on three fixed seeds. During `BiomePass`, the season query returned a phase without a potential rain factor. At first NPC placement it returned both values. The probe observed no RNG drift.

> **Known limit:** Colony maps created when a caravan settles or camps can run map generation off the main thread, where `LocalWeatherAPI` queries return `false` until the map is accessed on the main thread.

## Contract Reference

### `LocalWeatherAPI.ApiVersion` and `Capabilities`

```csharp
public static int ApiVersion => 1;
public static CapabilitySnapshot Capabilities { get; }
```

- `CapabilitySnapshot(WeatherCapabilities Supported, WeatherCapabilities Active)`
- `WeatherCapabilities` flags:
  - Queries: `TileClimate`, `Seasons`, `Conditions`, `Modifiers` (always active in v1)
  - Gameplay features: `SeasonalRain`, `CoastalFog`, `DailyTemperature` (active when both the player setting and its Harmony hook are enabled)

### `TryGetTileClimate(PlanetTile tile, out TileClimate climate)`

Constant-time, map-free geographic query. Validates active `Find.World`, `tile.Valid`, root surface layer (`tile.Layer.IsRootSurface`), cache validity, and finiteness of each field. Check `climate.Has(...)` before reading individual fields (`0` is never used as a missing-data sentinel).

```csharp
public readonly record struct TileClimate(
    ClimateFields Available,
    float AnnualRainfallMm,        // mm/year
    float AnnualMeanCelsius,       // °C
    float Continentality,          // dimensionless Planetsmith field
    float AridityRatio,            // dimensionless Planetsmith field (can exceed 1)
    float RainShadow,              // dimensionless Planetsmith field
    float CoastalAnomaly,          // signed (-1..+1, negative = cold upwelling)
    float DrainageIndex,           // dimensionless Planetsmith field
    float MonsoonStrength,         // finite raw Planetsmith monsoon strength, >= 0
    float MonsoonShare,            // tuned monsoon rainfall / positive annual rainfall [0..1]
    float WinterMinimumCelsius,    // °C
    float SummerMaximumCelsius,    // °C
    float CoastalInfluence);       // active world's coastal influence dial
```

Planetsmith 2.2.0 can report `MonsoonStrength` above 1 on wet planets. The API returns that raw value and bounds the derived `MonsoonShare` to 0–1.

### `TryGetSeason(PlanetTile tile, int absTick, out SeasonSample season)`

Samples RimWorld's seasonal cycle at `absTick` on root-surface tiles. Returns `true` when either the seasonal phase or the tile climate is available, so check both `Has...` flags before using the values.

```csharp
public readonly record struct SeasonSample(
    int SampleAbsTick,
    bool HasSummerPhase,
    float SummerPhase,           // −1 (midwinter) to +1 (midsummer), hemisphere-aware
    bool HasPotentialRainFactor,
    float PotentialRainFactor);  // baseline Balanced rain factor (independent of user preset)
```

### `TryGetConditions(Map? map, out Conditions conditions)`

Samples observed outdoor conditions on an initialized surface map outside pocket maps.

```csharp
public readonly record struct Conditions(
    float OutdoorCelsius,        // °C
    string WeatherDefName,       // curWeather.defName
    float RainRate,              // raw vanilla WeatherManager.RainRate
    float SnowRate,              // raw vanilla WeatherManager.SnowRate
    float WindSpeed,             // raw vanilla WindManager.WindSpeed
    int SampleAbsTick);
```

### `TryGetModifiers(Map? map, WeatherDef? weather, out Modifiers modifiers)`

Returns the multipliers Local Weather intends for `(map, weather)` before vanilla eligibility or other mods' adjustments. Forced weather conditions bypass vanilla odds rolls entirely.

```csharp
public readonly record struct Modifiers(
    WeatherFeature WeatherFeature, // None, SeasonalRain, CoastalFog
    bool WeatherEnabled,
    float WeatherFactor,
    FactorReason WeatherReason,    // Applied, WeatherNotAdjusted, FeatureOff, HookInactive,
                                   // PocketMap, LargeFire, Drought, ClimateUnavailable,
                                   // SeasonUnavailable, NoLocalEffect
    bool DailySwingEnabled,
    float DailySwingFactor,
    FactorReason DailySwingReason)
{
    public bool WeatherBypassed => WeatherReason is FactorReason.LargeFire or FactorReason.Drought;
}
```

## Optional Dependency Binding Example

Do **not** take a hard assembly reference if your mod should also run when Local Weather is absent. Check `ModLister.GetActiveModWithIdentifier`, isolate `LocalWeatherAPI` references inside a `[MethodImpl(MethodImplOptions.NoInlining)]` helper, verify `ApiVersion == 1`, and bind a delegate once at startup (no per-query reflection). This exact pattern is tested in [OptionalClimate.cs](../tests/ConsumerSmoke/OptionalClimate.cs).

```csharp
using System;
using System.IO;
using System.Runtime.CompilerServices;
using PlanetsmithLocalWeather;
using RimWorld.Planet;
using Verse;

public static class OptionalLocalWeather
{
    private static readonly Func<PlanetTile, float?>? annualRainfall = Bind();

    public static float? TryReadAnnualRainfallMm(PlanetTile tile) => annualRainfall?.Invoke(tile);

    private static Func<PlanetTile, float?>? Bind()
    {
        if (ModLister.GetActiveModWithIdentifier("iamkifojp.planetsmithlocalweather") == null)
            return null;

        try
        {
            return BindV1();
        }
        catch (Exception ex) when (ex is FileNotFoundException or TypeLoadException or MissingMethodException)
        {
            // Missing optional dependency or incompatible version: degrade cleanly to unavailable.
            return null;
        }
    }

    // Keep LocalWeatherAPI types out of caller JIT paths when Local Weather is absent.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Func<PlanetTile, float?>? BindV1() =>
        LocalWeatherAPI.ApiVersion == 1 ? ReadV1 : null;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static float? ReadV1(PlanetTile tile) =>
        LocalWeatherAPI.TryGetTileClimate(tile, out TileClimate climate) &&
        climate.Has(ClimateFields.AnnualRainfall)
            ? climate.AnnualRainfallMm
            : null;
}
```

## Explicit Limitations (v1.0)

- **No physical units for rain, snow, or wind:** `RainRate`, `SnowRate`, and `WindSpeed` are RimWorld's own dimensionless game values, never converted to `mm/hour` or `m/s`. Both `RainRate` and `SnowRate` can be positive simultaneously during transitions or snow.
- **No relative humidity, wind direction, or moisture indices in v1.0:** Prevailing wind and optional moisture estimates are deferred to v1.1.
- **No settlement suitability score:** `LocalWeatherAPI` intentionally exposes raw climate facts rather than a combined suitability score.
