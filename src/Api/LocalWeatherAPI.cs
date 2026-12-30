// SPDX-License-Identifier: GPL-3.0-or-later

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
    /// <summary>The TryGetStormClimate query. Added within v1.</summary>
    StormClimate = 1 << 9,
    /// <summary>InformationAccess, GetInformationAccess and ForecastHours. Added within v1.</summary>
    InformationAccess = 1 << 10,
    /// <summary>Scheduled regional storms in gameplay. Added within v1.</summary>
    RegionalStorms = 1 << 11,
    /// <summary>Typhoons in gameplay. Needs RegionalStorms. Added within v1.</summary>
    Typhoons = 1 << 12,
    /// <summary>Local day-to-day temperature variation in gameplay. Added within v1.</summary>
    TemperatureVariation = 1 << 13,
    /// <summary>Local strength of heat waves, cold snaps and volcanic winters. Added within v1.</summary>
    TemperatureIncidents = 1 << 14,
    /// <summary>The planet-wide 1.2 model is running.</summary>
    NewWeather = 1 << 15,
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

/// <summary>Versioned weather queries, read-only apart from what the forecast shows. Call game-object queries on the game's main thread.</summary>
public static class LocalWeatherAPI
{
    public static int ApiVersion => 1;

    /// <summary>Active features can still have no effect at a particular tile, time or map.</summary>
    public static CapabilitySnapshot Capabilities
    {
        get
        {
            const WeatherCapabilities queries = WeatherCapabilities.TileClimate | WeatherCapabilities.Seasons |
                WeatherCapabilities.Conditions | WeatherCapabilities.Modifiers | WeatherCapabilities.Wind |
                WeatherCapabilities.StormClimate | WeatherCapabilities.InformationAccess;
            const WeatherCapabilities supported = queries | WeatherCapabilities.SeasonalRain |
                WeatherCapabilities.CoastalFog | WeatherCapabilities.DailyTemperature | WeatherCapabilities.RegionalWind |
                WeatherCapabilities.RegionalStorms | WeatherCapabilities.Typhoons |
                WeatherCapabilities.TemperatureVariation | WeatherCapabilities.TemperatureIncidents | WeatherCapabilities.NewWeather;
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
            if (ScheduledWeather.IsActive)
                active |= ScheduledWeather.TyphoonTrial
                    ? WeatherCapabilities.RegionalStorms | WeatherCapabilities.Typhoons : WeatherCapabilities.RegionalStorms;
            else if (LiveAtmosphere.Active)
            {
                if (ScheduledWeather.LiveStorms) active |= WeatherCapabilities.RegionalStorms;
                if (ScheduledWeather.LiveTyphoons) active |= WeatherCapabilities.Typhoons;
            }
            if (TemperatureExtremesPatch.VariationActive && TemperatureExtremes.VariationEnabled)
                active |= WeatherCapabilities.TemperatureVariation;
            if (TemperatureExtremesPatch.IncidentsActive && TemperatureExtremes.IncidentsEnabled)
                active |= WeatherCapabilities.TemperatureIncidents;
            if (LiveAtmosphere.Active)
            {
                active &= ~(WeatherCapabilities.SeasonalRain | WeatherCapabilities.CoastalFog |
                    WeatherCapabilities.RegionalWind | WeatherCapabilities.DailyTemperature | WeatherCapabilities.TemperatureVariation);
                active |= WeatherCapabilities.NewWeather;
            }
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

    /// <summary>
    /// The storms a land tile's climate suits in each local season, and its temperature extremes. Needs no map.
    /// False while the new weather model is in use, because it does not schedule storms by family.
    /// </summary>
    public static bool TryGetStormClimate(PlanetTile tile, out StormClimateSample sample) =>
        TryReadStormClimate(tile, out sample);

    private static bool TryReadStormClimate(PlanetTile tile, out StormClimateSample sample)
    {
        sample = default;
        return !SiteForecast.Applies && TileStormClimate.TryGet(tile, out sample);
    }

    /// <summary>
    /// Decides which parts of Local Weather's forecast the player may see. Null, the default, shows everything. It
    /// changes only what is drawn, never the weather or any result here. It is asked every frame, so answer quickly.
    /// There is one rule at a time. Combine with the previous one if your mod should respect it. A rule that throws
    /// is dropped and everything is shown. Nothing is saved, so set it again each session.
    /// </summary>
    public static Func<WeatherAccessRequest, WeatherAccess>? InformationAccess
    {
        get => WeatherInformation.Rule;
        set => WeatherInformation.Rule = value;
    }

    /// <summary>What the current rule answers for a section now.</summary>
    public static WeatherAccess GetInformationAccess(PlanetTile tile, WeatherSection section) =>
        WeatherInformation.Ask(tile, section);

    /// <summary>
    /// Colony forecast ceiling in hours, 0 (current position only) to 120 (default).
    /// Forecasts always stop when the last tracking colony loses contact. The ship sees five days
    /// unless InformationAccess hides the selected site's Storms section. Set again on load.
    /// </summary>
    public static int ForecastHours
    {
        get => TyphoonWorldLayer.HoursAhead;
        set => TyphoonWorldLayer.HoursAhead = Math.Clamp(value, 0, TyphoonWorldLayer.MostAhead);
    }

    /// <summary>
    /// How far a colony sees the new weather's clouds on the world map, in kilometres. 230 is the default, 0 hides them and 2000 or
    /// more shows the whole planet. The starting ship and colonists in space always see everything. Set again on load.
    /// </summary>
    public static float CloudSightKm
    {
        get => WorldCloudLayer.SightKm;
        set => WorldCloudLayer.SightKm = float.IsFinite(value) ? Math.Clamp(value, 0f, WorldCloudLayer.MostSightKm) : WorldCloudLayer.UsualSightKm;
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

        if (LiveAtmosphere.Active)
        {
            modifiers = new Modifiers(odds.Feature, false, 1f, FactorReason.FeatureOff, false, 1f, FactorReason.FeatureOff);
            return true;
        }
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
        float k = !LiveAtmosphere.Active && WindSpeedPatch.IsActive ? TileWindFactor.ActiveStrength : 0f;
        bool hasInputs = TileWindFactor.TryGetScores(map.Tile, out _);
        float factor = k > 0f && hasInputs ? TileWindFactor.ForMap(map, sample.SampleAbsTick, k) : 1f;
        wind = new WindSample(sample.SampleAbsTick, hasDirection, hasDirection ? from : float.NaN,
            k > 0f, hasInputs, factor, sample.WindSpeed);
        return true;
    }
}
