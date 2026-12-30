# Local Weather — Public API (v1)

Namespace: `PlanetsmithLocalWeather`
Entry point: `PlanetsmithLocalWeather.LocalWeatherAPI` (assembly `LocalWeather.dll`)
Package ID: `iamkifojp.localweather` (RimWorld 1.7)

## Overview

`LocalWeatherAPI` provides read-only, immutable snapshots of Planetsmith-derived tile climate traits, seasonal phase, live outdoor conditions, active Local Weather modifiers and wind.

- **Main-thread rule:** Every query that reads RimWorld game objects or `PlanetsmithClimateCache` (`TryGetTileClimate`, `TryGetSeason`, `TryGetConditions`, `TryGetModifiers`, `TryGetWind`, `TryGetStormClimate`) must be called on RimWorld's main thread (`UnityData.IsInMainThread`).
- **Zero-side-effect guarantee:** Queries never allocate or log during normal lookups, never draw from `Verse.Rand`, never trigger world generation, and never call the patched `WeatherDecider.CurrentWeatherCommonality` method.
- **No permanent negative caching:** If a query returns `false` (for example, too early during world generation), retry later once `Find.World` and Planetsmith's climate cache are ready.
- **`API only` preset:** Selecting `API only` disables all gameplay weather/temperature changes and player-facing UI additions while keeping `TryGetTileClimate`, `TryGetSeason`, `TryGetConditions`, `TryGetModifiers` and `TryGetWind` active (`Modifiers` reports `WeatherFactor = 1f` and `DailySwingFactor = 1f`, and `WindSample` reports `RegionalWindEnabled = false` with `RegionalFactor = 1f`). `TryGetStormClimate` keeps reporting the climate with empty `Active` flags. The reason is usually `FactorReason.FeatureOff`. A weather Local Weather never adjusts, such as `Clear`, reports `WeatherNotAdjusted` whatever the settings.

Check `Capabilities.Active` for `WeatherCapabilities.NewWeather` (bit 15). It reports the running 1.2 model and clears during fallback or API only. The stored preference can differ. Version 1 also gained `CloudSightKm` after 1.1.0.

While 1.2 runs, `TryGetStormClimate` returns false. `RegionalStorms` and `Typhoons` describe the new storms. The 1.1 capabilities `SeasonalRain`, `CoastalFog`, `RegionalWind`, `DailyTemperature` and `TemperatureVariation` are inactive. `TryGetModifiers` reports disabled factors of 1 for weather odds and daily swing. `TryGetWind` reports regional wind disabled and a factor of 1 while retaining observed speed and prevailing direction where available.

## Safe Load Timing

| Stage | `TryGetTileClimate` | `TryGetSeason` | `TryGetConditions` / `TryGetModifiers` / `TryGetWind` |
|---|---|---|---|
| Before `World` exists (main menu) | `false` | `false` | `false` |
| During `BiomePass` in worldgen | `false` (climate cache not yet populated) | Not guaranteed. It can return `true` with only the seasonal phase, so check `HasSummerPhase` and `HasPotentialRainFactor` | `false` |
| First NPC settlement (`TileFinder.RandomSettlementTileFor`) & post-worldgen | `true` (all 11 `ClimateFields` when Planetsmith generated the world) | `true` (climate data is enough; check `HasSummerPhase`) | `false` until a surface map is initialized |
| Initialized surface colony map | `true` | `true` | `true` |
| Orbital map (`Orbit` layer) | `false` | `false` | `TryGetConditions` and `TryGetWind`: `false`; `TryGetModifiers`: `true` with neutral `1f` factors |
| Pocket map (`map.IsPocketMap`) | `N/A` (invalid tile) | `N/A` | `TryGetConditions` and `TryGetWind`: `false`; `TryGetModifiers`: `true` with neutral `1f` (`FactorReason.PocketMap`) |
| Legacy save created without Planetsmith | `false` | `true` with the season phase only (`HasPotentialRainFactor = false`), or `false` where the tile has almost no seasonal temperature change | `TryGetConditions`: `true`; `TryGetModifiers`: `true` with neutral `1f` (`FactorReason.ClimateUnavailable`); `TryGetWind`: `true` with `HasRegionalInputs = false` and `RegionalFactor = 1f` |

> **Safe load timing for `TryGetStormClimate`:** Same world and cache readiness as `TryGetTileClimate`, for land tiles on the root surface only. Returns `false` on water, orbital maps, pocket maps, legacy non-Planetsmith saves, or calls off the main thread.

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
  - Queries: `Wind` (the `TryGetWind` query, added within v1; always active)
  - `NewWeather` reports active 1.2 weather. The following rain, fog, daily swing and regional wind flags apply to 1.1 only.
  - Gameplay features: `SeasonalRain`, `CoastalFog`, `DailyTemperature` (active when both the player setting and its Harmony hook are enabled)
  - Gameplay feature: `RegionalWind` (added within v1; active when the player has regional wind on, the strength is above zero and the wind hook is installed)

  - Queries: `StormClimate` (`TryGetStormClimate`) and `InformationAccess` (the forecast hooks below), both added within v1 and always active
  - Gameplay features: `RegionalStorms`, `Typhoons`, `TemperatureVariation` and `TemperatureIncidents`, added within v1. Each is active when the player has it on and its hook is installed. `API only` turns all four off

`Wind`, `RegionalWind`, `StormClimate`, `InformationAccess`, `RegionalStorms`, `Typhoons`, `TemperatureVariation` and `TemperatureIncidents` were all added after the first v1 release without changing `ApiVersion`. Consumers should check `Capabilities.Supported` for the flags they need rather than relying on `ApiVersion == 1` alone.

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

### `TryGetWind(Map? map, out WindSample wind)`

Samples wind on an initialized surface map outside pocket and orbit maps. Returns `false` where `TryGetConditions` would, or if the game's wind speed is not finite.

```csharp
public readonly record struct WindSample(
    int SampleAbsTick,
    bool HasPrevailingDirection,
    float PrevailingFromDegrees, // compass bearing the year-round wind blows FROM, clockwise from north; NaN without a direction
    bool RegionalWindEnabled,    // regional wind is on and its hook is installed
    bool HasRegionalInputs,      // Planetsmith's climate gives this tile a regional factor
    float RegionalFactor,        // multiplier Local Weather intends for the base wind at SampleAbsTick
    float ObservedWindSpeed);    // the game's current map wind, in its own units, after every adjustment
```

- **Direction is the prevailing wind, not the current wind.** It is Planetsmith's year-round wind for the tile. RimWorld has no direction for the wind at a given moment.
- **`RegionalFactor` is 1** when regional wind is off, when `API only` is selected, or when `HasRegionalInputs` is `false`. With wind on, it stays within the player's strength: ±5% at Gentle, ±10% at Balanced, ±20% at Realistic, ±30% at Extreme, or the Custom slider (0–30%).
- **`ObservedWindSpeed`** equals `Conditions.WindSpeed` for the same tick. It already includes weather, other mods and `RegionalFactor`, so do not multiply it by `RegionalFactor` again.
- **Missing inputs.** On a surface map whose tile has no Planetsmith climate (for example an older save made without Planetsmith), the query still returns `true` with `HasRegionalInputs = false`. With regional wind on, Local Weather writes one warning per tile to the log the first time this happens, then keeps the game's wind.
- **No save state.** Regional wind is worked out from the tile and the tick each time. Nothing is saved, and the factor is the same after a reload.

### `TryGetStormClimate(PlanetTile tile, out StormClimateSample sample)`

The kinds of storm a land tile's climate suits in each of its own seasons, and the strength of its temperature extremes. Needs no map. Check `Supported` for `StormClimate` first. Returns `false` for water, an invalid tile or world, a missing core climate field, or a call off the main thread.

```csharp
public readonly record struct StormClimateSample(
    StormSeason Spring, StormSeason Summer, StormSeason Autumn, StormSeason Winter, // the tile's own seasons
    bool HasTemperatureOffsets,      // false where the biome fixes the outdoor temperature
    float VariationFactor,           // multiplier on the game's random day-to-day change
    float HeatWaveCelsius,           // full strength, signed
    float ColdSnapCelsius,
    float VolcanicWinterCelsius);

public readonly record struct StormSeason(
    StormFamilies Available,  // families whose climate inputs are known here
    StormFamilies Climate,    // families the climate fits
    StormFamilies Supported,  // families the biome has weather for
    StormFamilies Active);    // all of the above, and switched on now
```

- Read a family only where `Available` has its flag. Without it the answer is unknown, not no.
- It describes the climate. It gives no dates or odds and promises no storm.
- `Cyclone` marks warm coasts that face an ocean where typhoons form. Typhoons also cross other coasts and reach inland, so a missing flag does not mean a tile is safe. The Weather tab counts the actual tracks instead, so it can show typhoons where this flag is missing.
- The offsets do not change with the player's settings. `Capabilities.Active` says whether they are in use. They apply to the game's `HeatWave`, `ColdSnap` and `VolcanicWinter` conditions only, not to others that share their code, such as Odyssey's deep freeze.

### Forecast hooks: `InformationAccess`, `GetInformationAccess` and `ForecastHours`

For a mod that makes players earn their forecast. These change only what Local Weather draws, never the weather or any API result. Check `Supported` for `InformationAccess` first.

```csharp
public static Func<WeatherAccessRequest, WeatherAccess>? InformationAccess { get; set; } // null shows everything
public static WeatherAccess GetInformationAccess(PlanetTile tile, WeatherSection section);
public static int ForecastHours { get; set; } // typhoon forecast on the world map, 0–120, default 120. The starting screen shows up to five days

public readonly record struct WeatherAccessRequest(
    PlanetTile Tile, WeatherSection Section, bool ChoosingSite, TechLevel PlayerTechLevel);

public enum WeatherSection
{
    Summary = 0,
    Wind = 1,
    Climograph = 2,
    WetAndDrySeasons = 3,
    YearlyRain = 4,
    Quarters = 5,
    Storms = 6,
    TemperatureExtremes = 7,
}
```

- Answer `WeatherAccess.Shown`, `WeatherAccess.Locked("Needs a weather station")` or `WeatherAccess.Hidden`. A locked section shows its reason, so translate it. If every section is hidden, the Weather tab goes too.
- `Summary` also covers Local Weather's lines on the Terrain tab and in the live weather tooltip. Their rain numbers and tooltip leave out whatever `YearlyRain` and `Quarters` keep back. With `Quarters` kept back, the line gives the yearly average instead of the range between quarters.
- `Wind` covers wind cards on the Weather tab.
- `Storms` covers seasonal storm guidance, the ordinary outlook and typhoon passages in the Weather tab. It does not control safety alerts or the world map in play. Colonies track warned storms through passage and until they move beyond their distance at warning time. Each colony forecast ends at loss of contact. `ForecastHours` can shorten it further, with 0 showing only the current position. Hiding the selected site’s Storms section on the starting screen hides the projected path.
- `Climograph` controls the chart. `TemperatureExtremes` controls its whiskers and conditional ends. The Weather tab omits detailed temperature tables. The typical daytime card belongs to `Summary` and uses rounded seasonal daytime averages. `Quarters` controls precipitation details on hover. The six cards only draw from visible sections, independently for selected and pinned tiles.
- `ChoosingSite` is true on the landing screen. `PlayerTechLevel` is known there too.
- The rule is asked every frame while a forecast is open, so answer from something already worked out.
- There is one rule at a time. A rule that throws is dropped with one warning, and everything is shown.
- Local Weather saves neither value. Set the rule once per session, and set `ForecastHours` again whenever a game loads.
- The game's and Planetsmith's own temperature, rainfall and weather descriptions are not covered; only Local Weather's appended lines in the live weather tooltip follow `Summary`.

[OptionalForecast.cs](../tests/ConsumerSmoke/OptionalForecast.cs) is a working sample that also runs without Local Weather.

### `CloudSightKm`

How far a colony sees the new weather's clouds on the world map, in kilometres. The default is `230`, `0` hides them, and `2000` or more shows the whole planet. The starting ship and colonists in space always see everything. The value is not saved, so set it again after each load. It has no effect on 1.1 weather.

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
        if (ModLister.GetActiveModWithIdentifier("iamkifojp.localweather") == null)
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

To bind wind the same way, check the capability flags inside the isolated method, then read the sample:

```csharp
[MethodImpl(MethodImplOptions.NoInlining)]
private static Func<Map?, float?>? BindWindV1()
{
    const WeatherCapabilities wind = WeatherCapabilities.Wind | WeatherCapabilities.RegionalWind;
    if (LocalWeatherAPI.ApiVersion != 1 || (LocalWeatherAPI.Capabilities.Supported & wind) != wind)
        return null; // an older Local Weather without the wind query
    return ReadWindV1;
}

[MethodImpl(MethodImplOptions.NoInlining)]
private static float? ReadWindV1(Map? map) =>
    LocalWeatherAPI.TryGetWind(map, out WindSample sample) ? sample.RegionalFactor : null;
```

Wrap the call to `BindWindV1` in the same `try`/`catch` as `BindV1`. The [consumer test](../tests/ConsumerSmoke/OptionalClimate.cs) binds it this way and reads real maps through it.

## Explicit Limitations (v1.0)

- **No physical units for rain, snow, or wind:** `RainRate`, `SnowRate`, and `WindSpeed` are RimWorld's own dimensionless game values, never converted to `mm/hour` or `m/s`. Both `RainRate` and `SnowRate` can be positive simultaneously during transitions or snow.
- **No relative humidity or moisture indices:** optional moisture estimates are deferred. Wind direction is the prevailing direction only (see `TryGetWind`).
- **No turbine or power estimates:** `TryGetWind` gives the wind factor and the game's wind speed, not expected power output or calm-spell odds.
- **No settlement suitability score:** `LocalWeatherAPI` intentionally exposes raw climate facts rather than a combined suitability score.
