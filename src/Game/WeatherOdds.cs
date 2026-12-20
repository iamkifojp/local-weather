// SPDX-License-Identifier: GPL-3.0-or-later

using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithLocalWeather;

public enum WeatherFeature
{
    None,
    SeasonalRain,
    CoastalFog,
}

/// <summary>Why a factor has its value. Every reason except Applied comes with a factor of exactly 1.</summary>
public enum FactorReason
{
    Applied,
    WeatherNotAdjusted,
    FeatureOff,
    HookInactive,
    PocketMap,
    LargeFire,
    Drought,
    ClimateUnavailable,
    SeasonUnavailable,
    NoLocalEffect,
}

internal readonly record struct WeatherModifiers(WeatherFeature Feature, float WeatherFactor, FactorReason Reason);

/// <summary>
/// Works out how Local Weather changes one weather's odds. The live patch, the modifier query and the
/// diagnostics all use this, so they cannot disagree. It never reads the game's patched odds and never
/// draws random numbers.
/// </summary>
internal static class WeatherOdds
{
    /// <summary>
    /// The factor Local Weather intends for this weather on this map now. It says nothing about whether the
    /// game allows the weather, and the game skips the odds entirely while a condition forces the weather.
    /// Returns false off the main thread or without a live map.
    /// </summary>
    internal static bool TryGetModifiers(Map? map, WeatherDef? weather, out WeatherModifiers modifiers)
    {
        modifiers = default;
        if (!UnityData.IsInMainThread || weather == null ||
            map is not { Disposed: false, fireWatcher: not null, gameConditionManager: not null } ||
            Current.Game?.tickManager == null || Find.World?.gameConditionManager == null)
            return false;

        modifiers = Evaluate(map, weather);
        return true;
    }

    /// <summary>
    /// Local season from −1 (midwinter) to +1 (midsummer). Uses the game's own seasonal offset, so it follows
    /// Planetsmith, vanilla or another mod's seasons, whichever is in play.
    /// </summary>
    internal static bool TryGetSummerPhase(PlanetTile tile, int absTick, out float phase)
    {
        phase = 0f;
        return TileClimateReader.TryGetRootSurface(tile, out _, out _) &&
            TryReadSummerPhase(tile, absTick, out phase);
    }

    private static bool TryReadSummerPhase(PlanetTile tile, int absTick, out float phase) =>
        WeatherTendency.TryGetSummerPhase(GenTemperature.OffsetFromSeasonCycle(absTick, tile),
            GenTemperature.SeasonalShiftAmplitudeAt(tile), out phase);

    /// <summary>The tile's factor at the configured strength, before map conditions and feature switches.</summary>
    internal static float TileFactor(WeatherFeature feature, PlanetTile tile, int absTick, out FactorReason reason)
    {
        float factor = 1f;
        reason = FactorReason.ClimateUnavailable;
        if (!TileClimateReader.TryGetTileClimate(tile, out TileClimate climate))
            return factor;

        WeatherTuning tuning = LocalWeatherMod.Settings.Tuning;
        if (feature == WeatherFeature.SeasonalRain)
        {
            if (!climate.Has(ClimateFields.MonsoonShare))
                return factor;

            if (!TryReadSummerPhase(tile, absTick, out float phase))
            {
                reason = FactorReason.SeasonUnavailable;
                return factor;
            }

            factor = WeatherTendency.RainFactor(climate.MonsoonShare, phase, tuning.RainContrast,
                tuning.MinimumRainFactor, tuning.MaximumRainFactor);
        }
        else if (feature == WeatherFeature.CoastalFog)
        {
            if (!climate.Has(ClimateFields.CoastalAnomaly | ClimateFields.CoastalInfluence))
                return factor;

            factor = WeatherTendency.FogFactor(climate.CoastalAnomaly, climate.CoastalInfluence,
                tuning.MaximumFogBoost);
        }

        reason = factor == 1f ? FactorReason.NoLocalEffect : FactorReason.Applied;
        return factor;
    }

    private static WeatherModifiers Evaluate(Map map, WeatherDef weather)
    {
        WeatherFeature feature = KnownWeather.FeatureFor(weather);
        if (feature == WeatherFeature.None)
            return Neutral(FactorReason.WeatherNotAdjusted);

        LocalWeatherSettings settings = LocalWeatherMod.Settings;
        if (!(feature == WeatherFeature.SeasonalRain ? settings.RainActive : settings.FogActive))
            return Neutral(FactorReason.FeatureOff);
        if (!WeatherOddsPatch.IsActive)
            return Neutral(FactorReason.HookInactive);

        // A pocket map can share its parent's tile, but it has no sky.
        if (map.IsPocketMap)
            return Neutral(FactorReason.PocketMap);

        // Same test the game uses before it multiplies rain odds by 15.
        if (settings.ProtectLargeFires && map.fireWatcher.LargeFireDangerPresent)
            return Neutral(FactorReason.LargeFire);

        // Covers Odyssey's hidden first stage too. The class exists without the DLC.
        if (settings.ProtectDroughts && map.gameConditionManager.GetActiveCondition<GameCondition_Drought>() != null)
            return Neutral(FactorReason.Drought);

        float factor = TileFactor(feature, map.Tile, GenTicks.TicksAbs, out FactorReason reason);
        return new WeatherModifiers(feature, factor, reason);

        WeatherModifiers Neutral(FactorReason reason) => new(feature, 1f, reason);
    }
}

/// <summary>
/// The only weathers Local Weather adjusts, matched by definition. Rain rate is not a safe test because hard
/// snow, blizzards, toxic rain and blood rain also have one.
/// </summary>
[StaticConstructorOnStartup]
internal static class KnownWeather
{
    // Missing if another mod removes them. That weather is then simply left alone.
    private static readonly WeatherDef? rain = DefDatabase<WeatherDef>.GetNamedSilentFail("Rain");
    private static readonly WeatherDef? foggyRain = DefDatabase<WeatherDef>.GetNamedSilentFail("FoggyRain");
    private static readonly WeatherDef? rainyThunderstorm = DefDatabase<WeatherDef>.GetNamedSilentFail("RainyThunderstorm");
    private static readonly WeatherDef? fog = DefDatabase<WeatherDef>.GetNamedSilentFail("Fog");

    private static readonly WeatherDef? snowGentle = DefDatabase<WeatherDef>.GetNamedSilentFail("SnowGentle");
    private static readonly WeatherDef? snowHard = DefDatabase<WeatherDef>.GetNamedSilentFail("SnowHard");
    private static readonly WeatherDef? dryThunderstorm = DefDatabase<WeatherDef>.GetNamedSilentFail("DryThunderstorm");
    private static readonly WeatherDef? sandstorm = DefDatabase<WeatherDef>.GetNamedSilentFail("Sandstorm");
    private static readonly WeatherDef? blizzard = DefDatabase<WeatherDef>.GetNamedSilentFail("Blizzard");
    private static readonly WeatherDef? torrentialRain = DefDatabase<WeatherDef>.GetNamedSilentFail("TorrentialRain");
    internal static WeatherDef? RepresentativeRain => rain ?? foggyRain ?? rainyThunderstorm;
    internal static WeatherDef? FogDef => fog;

    /// <summary>The installed weather for a scheduled stage, or null if it is missing.</summary>
    internal static WeatherDef? ForStage(StormWeather weather) => weather switch
    {
        StormWeather.SnowGentle => snowGentle,
        StormWeather.SnowHard => snowHard,
        StormWeather.DryThunderstorm => dryThunderstorm,
        StormWeather.Sandstorm => sandstorm,
        StormWeather.Blizzard => blizzard,
        StormWeather.Clear => WeatherDefOf.Clear,
        StormWeather.Rain => rain,
        StormWeather.FoggyRain => foggyRain,
        StormWeather.RainyThunderstorm => rainyThunderstorm,
        StormWeather.TorrentialRain => torrentialRain,
        _ => null,
    };

    /// <summary>Rain a large fire may call for. Torrential rain puts fires out too, though its odds are never adjusted.</summary>
    internal static bool IsRain(WeatherDef weather) =>
        weather == torrentialRain || FeatureFor(weather) == WeatherFeature.SeasonalRain;

    /// <summary>Whether the game lists torrential rain for this biome.</summary>
    internal static bool ListsTorrentialRain(BiomeDef? biome)
    {
        if (torrentialRain == null || biome?.baseWeatherCommonalities is not { } records) return false;
        foreach (WeatherCommonalityRecord record in records)
            if (record.weather == torrentialRain && record.commonality > 0f) return true;
        return false;
    }

    /// <summary>
    /// Whether our storms may bring torrential rain here. The game leaves it out of temperate forest, so our own
    /// storms add it there by owner decision. The biome's list and the game's random weather are untouched.
    /// </summary>
    internal static bool HasTorrentialRain(BiomeDef? biome) =>
        ListsTorrentialRain(biome) || torrentialRain != null && biome?.defName == "TemperateForest";

    /// <summary>The weather whose rules decide: ordinary rain stands in where the biome does not list torrential rain.</summary>
    internal static WeatherDef AskFor(WeatherDef planned, BiomeDef? biome) =>
        planned == torrentialRain && !ListsTorrentialRain(biome) && ForStage(StormWeather.Rain) is { } rain ? rain : planned;

    internal static WeatherFeature FeatureFor(WeatherDef weather)
    {
        if (weather == rain || weather == foggyRain || weather == rainyThunderstorm)
            return WeatherFeature.SeasonalRain;
        return weather == fog ? WeatherFeature.CoastalFog : WeatherFeature.None;
    }

    internal static bool BiomeAllowsRain(BiomeDef? biome, float rainfallMm) =>
        BiomeAllows(biome, rainfallMm, WeatherFeature.SeasonalRain);

    internal static bool BiomeAllowsFog(BiomeDef? biome, float rainfallMm) =>
        BiomeAllows(biome, rainfallMm, WeatherFeature.CoastalFog);

    private static bool BiomeAllows(BiomeDef? biome, float rainfallMm, WeatherFeature feature)
    {
        if (biome?.baseWeatherCommonalities is not { } records || !float.IsFinite(rainfallMm) || rainfallMm < 0f)
            return false;

        for (int i = 0; i < records.Count; i++)
        {
            WeatherCommonalityRecord record = records[i];
            if (record.weather == null || FeatureFor(record.weather) != feature || !(record.commonality > 0f))
                continue;
            if (record.weather.commonalityRainfallFactor == null ||
                record.weather.commonalityRainfallFactor.Evaluate(rainfallMm) > 0f)
                return true;
        }

        return false;
    }
}
