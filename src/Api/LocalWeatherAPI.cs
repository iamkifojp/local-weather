using System;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithLocalWeather;

[Flags]
public enum WeatherCapabilities
{
    None = 0,
    TileClimate = 1 << 0,
    Seasons = 1 << 1,
    Conditions = 1 << 2,
    Modifiers = 1 << 3,
    SeasonalRain = 1 << 4,
    CoastalFog = 1 << 5,
    DailyTemperature = 1 << 6,
    /// <summary>The TryGetWind query. Added within v1.</summary>
    Wind = 1 << 7,
    /// <summary>Regional wind speed in gameplay. Added within v1.</summary>
    RegionalWind = 1 << 8,
}

public readonly record struct CapabilitySnapshot(WeatherCapabilities Supported, WeatherCapabilities Active);

/// <summary>Baseline rain bias uses Balanced strength independently of player settings.</summary>
public readonly record struct SeasonSample(
    int SampleAbsTick, bool HasSummerPhase, float SummerPhase, bool HasPotentialRainFactor, float PotentialRainFactor);

/// <summary>RainRate, SnowRate and WindSpeed are separate values in the game's own units.</summary>
public readonly record struct Conditions(
    float OutdoorCelsius, string WeatherDefName, float RainRate, float SnowRate, float WindSpeed, int SampleAbsTick);

/// <summary>Intended multipliers before vanilla eligibility and other mods' adjustments.</summary>
public readonly record struct Modifiers(
    WeatherFeature WeatherFeature, bool WeatherEnabled, float WeatherFactor, FactorReason WeatherReason,
    bool DailySwingEnabled, float DailySwingFactor, FactorReason DailySwingReason)
{
    public bool WeatherBypassed => WeatherReason is FactorReason.LargeFire or FactorReason.Drought;
}

/// <summary>
/// Wind on a map. The prevailing direction is Planetsmith's year-round wind for the tile, given as the compass
/// bearing it blows from (degrees clockwise from north). It is not the wind blowing at this moment. RimWorld has no
/// instantaneous direction. ObservedWindSpeed is the game's current map wind in its own units, after weather and
/// every adjustment, Local Weather's included. HasRegionalInputs says whether Planetsmith's climate gives this tile
/// a regional factor at all. RegionalFactor is the multiplier Local Weather intends for the base wind at
/// SampleAbsTick: 1 when regional wind is off or the inputs are missing.
/// </summary>
public readonly record struct WindSample(
    int SampleAbsTick, bool HasPrevailingDirection, float PrevailingFromDegrees,
    bool RegionalWindEnabled, bool HasRegionalInputs, float RegionalFactor, float ObservedWindSpeed);

/// <summary>Versioned, read-only weather queries. Call game-object queries on the game's main thread.</summary>
public static class LocalWeatherAPI
{
    public static int ApiVersion => 1;

    /// <summary>Active features can still have no effect at a particular tile, time or map.</summary>
    public static CapabilitySnapshot Capabilities
    {
        get
        {
            const WeatherCapabilities queries = WeatherCapabilities.TileClimate | WeatherCapabilities.Seasons |
                WeatherCapabilities.Conditions | WeatherCapabilities.Modifiers | WeatherCapabilities.Wind;
            const WeatherCapabilities supported = queries | WeatherCapabilities.SeasonalRain |
                WeatherCapabilities.CoastalFog | WeatherCapabilities.DailyTemperature | WeatherCapabilities.RegionalWind;
            WeatherCapabilities active = queries;
            if (LocalWeatherMod.Settings is { } settings)
            {
                if (WeatherOddsPatch.IsActive && settings.RainActive)
                    active |= WeatherCapabilities.SeasonalRain;
                if (WeatherOddsPatch.IsActive && settings.FogActive)
                    active |= WeatherCapabilities.CoastalFog;
                if (TemperatureSwingPatch.IsActive && settings.SwingActive)
                    active |= WeatherCapabilities.DailyTemperature;
            }
            if (WindSpeedPatch.IsActive && TileWindFactor.ActiveStrength > 0f)
                active |= WeatherCapabilities.RegionalWind;
            return new CapabilitySnapshot(supported, active);
        }
    }

    /// <summary>Call once the active world and Planetsmith's climate cache are available. Check Available for partial results.</summary>
    public static bool TryGetTileClimate(PlanetTile tile, out TileClimate climate) =>
        TileClimateReader.TryGetTileClimate(tile, out climate);

    /// <summary>Samples the game's seasonal cycle at an absolute tick. Phase runs from midwinter (−1) to midsummer (+1).</summary>
    public static bool TryGetSeason(PlanetTile tile, int absTick, out SeasonSample season)
    {
        season = default;
        bool hasPhase = WeatherOdds.TryGetSummerPhase(tile, absTick, out float phase);
        bool hasClimate = TileClimateReader.TryGetTileClimate(tile, out TileClimate climate);
        if (!hasPhase && !hasClimate)
            return false;

        bool hasRain = hasPhase && climate.Has(ClimateFields.MonsoonShare);
        WeatherTuning baseline = WeatherTuning.Balanced;
        float factor = hasRain ? WeatherTendency.RainFactor(climate.MonsoonShare, phase, baseline.RainContrast,
            baseline.MinimumRainFactor, baseline.MaximumRainFactor) : 1f;
        season = new SeasonSample(absTick, hasPhase, phase, hasRain, factor);
        return true;
    }

    /// <summary>Samples the current observed weather on an initialized surface map.</summary>
    public static bool TryGetConditions(Map? map, out Conditions conditions)
    {
        conditions = default;
        if (!MapConditions.TryGet(map, out MapConditions sample) ||
            !float.IsFinite(sample.OutdoorCelsius) || !float.IsFinite(sample.RainRate) ||
            !float.IsFinite(sample.SnowRate) || !float.IsFinite(sample.WindSpeed))
            return false;

        conditions = new Conditions(sample.OutdoorCelsius, sample.Weather.defName, sample.RainRate,
            sample.SnowRate, sample.WindSpeed, sample.SampleAbsTick);
        return true;
    }

    /// <summary>Samples Local Weather's intended factors. Forced weather can skip vanilla's odds roll entirely.</summary>
    public static bool TryGetModifiers(Map? map, WeatherDef? weather, out Modifiers modifiers)
    {
        modifiers = default;
        if (!WeatherOdds.TryGetModifiers(map, weather, out WeatherModifiers odds) ||
            !TemperatureSwing.TryGetModifier(map, out SwingModifier swing))
            return false;

        WeatherCapabilities active = Capabilities.Active;
        bool weatherEnabled = odds.Feature switch
        {
            WeatherFeature.SeasonalRain => (active & WeatherCapabilities.SeasonalRain) != 0,
            WeatherFeature.CoastalFog => (active & WeatherCapabilities.CoastalFog) != 0,
            _ => false,
        };
        modifiers = new Modifiers(odds.Feature, weatherEnabled, odds.WeatherFactor, odds.Reason,
            (active & WeatherCapabilities.DailyTemperature) != 0, swing.Factor, swing.Reason);
        return true;
    }

    /// <summary>Samples wind on an initialized surface map. Check HasPrevailingDirection: there is none at the poles.</summary>
    public static bool TryGetWind(Map? map, out WindSample wind)
    {
        wind = default;
        if (!MapConditions.TryGet(map, out MapConditions sample) || !float.IsFinite(sample.WindSpeed))
            return false;

        bool hasDirection = TileWindReader.TryGetFromHeading(map!.Tile, out float from);
        float k = WindSpeedPatch.IsActive ? TileWindFactor.ActiveStrength : 0f;
        bool hasInputs = TileWindFactor.TryGetScores(map.Tile, out _);
        float factor = k > 0f && hasInputs ? TileWindFactor.ForMap(map, sample.SampleAbsTick, k) : 1f;
        wind = new WindSample(sample.SampleAbsTick, hasDirection, hasDirection ? from : float.NaN,
            k > 0f, hasInputs, factor, sample.WindSpeed);
        return true;
    }
}
