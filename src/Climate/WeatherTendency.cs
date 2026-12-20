// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Pure calculations that turn a tile's climate into weather weight factors. Inputs are plain
/// numbers so the preview, live patches, API and tests can share one path. Nothing here throws,
/// allocates or draws random numbers. Missing or malformed input gives exactly 1, meaning no change.
/// </summary>
internal static class WeatherTendency
{
    /// <summary>Seasonal swings (°C either side of the mean) smaller than this have no usable summer.</summary>
    internal const float MinimumSeasonalAmplitude = 0.1f;

    /// <summary>Change in rain weight at full monsoon share, midsummer or midwinter, and contrast 1.</summary>
    internal const float SeasonalRainStrength = 0.75f;

    /// <summary>Fraction of annual rainfall brought by the monsoon, 0 to 1. Zero when either amount is unusable.</summary>
    internal static float MonsoonShare(float monsoonRainMm, float annualRainMm) =>
        IsPositive(monsoonRainMm) && IsPositive(annualRainMm)
            ? Math.Min(monsoonRainMm / annualRainMm, 1f)
            : 0f;

    /// <summary>
    /// Local season from −1 (midwinter) to +1 (midsummer). Pass the game's seasonal temperature offset
    /// and its amplitude for the tile. Both are signed by hemisphere, so dividing by the absolute
    /// amplitude already gives the local summer. Never flip it again for the south.
    /// </summary>
    internal static bool TryGetSummerPhase(float seasonalOffset, float seasonalAmplitude, out float phase)
    {
        phase = 0f;
        float amplitude = Math.Abs(seasonalAmplitude);
        if (!float.IsFinite(seasonalOffset) || !float.IsFinite(amplitude) || amplitude < MinimumSeasonalAmplitude)
            return false;

        phase = Math.Clamp(seasonalOffset / amplitude, -1f, 1f);
        return true;
    }

    /// <summary>
    /// Multiplier for rain weights at a given season. Bounds must satisfy 0 &lt; minimum ≤ 1 ≤ maximum,
    /// which keeps neutral reachable and stops an eligible weather from being zeroed.
    /// </summary>
    internal static float RainFactor(float monsoonShare, float summerPhase, float contrast, float minimum, float maximum)
    {
        if (!IsPositive(monsoonShare) || !float.IsFinite(summerPhase) || !IsPositive(contrast) ||
            !IsPositive(minimum) || minimum > 1f || !float.IsFinite(maximum) || maximum < 1f)
            return 1f;

        float seasonal = Math.Min(monsoonShare, 1f) * Math.Clamp(summerPhase, -1f, 1f);
        return Math.Clamp(1f + SeasonalRainStrength * seasonal * contrast, minimum, maximum);
    }

    /// <summary>
    /// Multiplier for the Fog weight on coasts chilled by upwelling, which have a negative anomaly.
    /// Planetsmith stores the anomaly before the world's coastal influence dial is applied, so the dial
    /// is applied here. The result never exceeds 1 + maximumBoost.
    /// </summary>
    internal static float FogFactor(float coastalAnomaly, float coastalInfluence, float maximumBoost)
    {
        if (!float.IsFinite(coastalAnomaly) || coastalAnomaly >= 0f || !IsPositive(coastalInfluence) ||
            !IsPositive(maximumBoost))
            return 1f;

        return 1f + maximumBoost * Math.Min(-coastalAnomaly * coastalInfluence, 1f);
    }

    /// <summary>Scales a weight the game has already allowed if the result stays positive and finite.</summary>
    internal static float Apply(float weight, float factor)
    {
        if (!IsPositive(weight) || !IsPositive(factor))
            return weight;

        float scaled = weight * factor;
        return IsPositive(scaled) ? scaled : weight;
    }

    private static bool IsPositive(float value) => value > 0f && float.IsFinite(value);
}
