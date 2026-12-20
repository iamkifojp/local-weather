// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather;

internal enum RainPreviewKind
{
    None,
    ModerateSeasonal,
    StrongSeasonal,
    ModerateWetSummer,
    StrongWetSummer,
}

internal enum FogPreviewKind
{
    None,
    MoreFrequent,
}

internal enum LiveRainState
{
    None,
    WetterNow,
    DrierNow,
    NearAverage,
}

internal readonly record struct TileWeatherPreview(
    RainPreviewKind Rain,
    FogPreviewKind Fog,
    float SummerRainFactor,
    float WinterRainFactor,
    float FogFactor)
{
    internal bool HasAny => Rain != RainPreviewKind.None || Fog != FogPreviewKind.None;
}

/// <summary>
/// Pure classification of landing traits and live weather notes from tile climate and current
/// map state. Keeps low-share noise silent and leaves freezing winters free of dry-spell claims
/// while snow stays untouched. Never throws or allocates.
/// </summary>
internal static class WeatherPreview
{
    internal const float ModerateRainThreshold = 0.20f;
    internal const float StrongRainThreshold = 0.40f;
    internal const float FogBoostThreshold = 0.05f;
    internal const float LiveRainActiveThreshold = 0.10f;
    internal const float RainFreezingCelsius = 0f;

    internal static TileWeatherPreview EvaluateTile(
        bool rainEnabled,
        bool biomeAllowsRain,
        bool hasMonsoonShare,
        float monsoonShare,
        float seasonalAmplitude,
        float annualMeanCelsius,
        float rainContrast,
        float minRainFactor,
        float maxRainFactor,
        bool fogEnabled,
        bool biomeAllowsFog,
        bool hasCoastalData,
        float coastalAnomaly,
        float coastalInfluence,
        float maxFogBoost)
    {
        float summerRain = 1f;
        float winterRain = 1f;
        RainPreviewKind rainKind = RainPreviewKind.None;

        if (rainEnabled && biomeAllowsRain && hasMonsoonShare &&
            WeatherTendency.TryGetSummerPhase(0f, seasonalAmplitude, out _) &&
            float.IsFinite(annualMeanCelsius))
        {
            float absAmp = Math.Abs(seasonalAmplitude);
            float summerMean = annualMeanCelsius + absAmp;
            float winterMean = annualMeanCelsius - absAmp;
            if (summerMean > RainFreezingCelsius)
            {
                summerRain = WeatherTendency.RainFactor(monsoonShare, 1f, rainContrast, minRainFactor, maxRainFactor);
                winterRain = WeatherTendency.RainFactor(monsoonShare, -1f, rainContrast, minRainFactor, maxRainFactor);
                bool winterCanRain = winterMean > RainFreezingCelsius && winterRain < 1f;
                float effectiveDelta = winterCanRain
                    ? Math.Max(summerRain - 1f, 1f - winterRain)
                    : summerRain - 1f;

                if (effectiveDelta >= ModerateRainThreshold)
                {
                    bool strong = effectiveDelta >= StrongRainThreshold;
                    rainKind = winterCanRain
                        ? (strong ? RainPreviewKind.StrongSeasonal : RainPreviewKind.ModerateSeasonal)
                        : (strong ? RainPreviewKind.StrongWetSummer : RainPreviewKind.ModerateWetSummer);
                }
            }
        }

        float fogFactor = 1f;
        FogPreviewKind fogKind = FogPreviewKind.None;
        if (fogEnabled && biomeAllowsFog && hasCoastalData)
        {
            fogFactor = WeatherTendency.FogFactor(coastalAnomaly, coastalInfluence, maxFogBoost);
            if (fogFactor - 1f >= FogBoostThreshold)
                fogKind = FogPreviewKind.MoreFrequent;
        }

        return new TileWeatherPreview(rainKind, fogKind, summerRain, winterRain, fogFactor);
    }

    internal static LiveRainState EvaluateLiveRain(
        RainPreviewKind tileRain,
        float currentRainFactor,
        bool isApplied,
        float outdoorCelsius)
    {
        if (tileRain == RainPreviewKind.None || !isApplied ||
            !float.IsFinite(currentRainFactor) || !float.IsFinite(outdoorCelsius) ||
            outdoorCelsius < RainFreezingCelsius)
            return LiveRainState.None;

        if (currentRainFactor - 1f >= LiveRainActiveThreshold)
            return LiveRainState.WetterNow;
        if (1f - currentRainFactor >= LiveRainActiveThreshold)
            return LiveRainState.DrierNow;
        return LiveRainState.NearAverage;
    }
}
