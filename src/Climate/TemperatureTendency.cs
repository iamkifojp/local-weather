// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Pure calculation of how strongly a tile's temperature swings between day and night. Coasts and damp
/// places swing less, dry interiors more. Never throws or allocates, and returns exactly 1 (no change)
/// for missing or malformed input.
/// </summary>
internal static class TemperatureTendency
{
    private const float CoastalSwing = 0.65f;
    private const float InlandSwing = 0.60f;
    private const float DrySwing = 0.20f;

    /// <summary>Aridity ratio (rainfall over potential evaporation) at and above which air counts as damp.</summary>
    private const float DampAridity = 0.8f;

    /// <summary>Smallest change worth a line on the Terrain tab, about 0.7 °C across the whole day.</summary>
    private const float PreviewThreshold = 0.05f;

    /// <summary>
    /// Multiplier for the game's day–night offset. The same factor applies at every hour, so an offset that
    /// averages zero over a day still does. Limits belong on the factor: different day and night limits
    /// would move the daily mean. Bounds must satisfy 0 &lt; minimum ≤ 1 ≤ maximum.
    /// </summary>
    internal static float DailySwingFactor(float continentality, float aridityRatio, float intensity, float minimum, float maximum)
    {
        if (!(continentality is >= 0f and <= 1f) || !float.IsFinite(aridityRatio) || aridityRatio < 0f ||
            !float.IsFinite(intensity) || intensity <= 0f ||
            !(minimum is > 0f and <= 1f) || !float.IsFinite(maximum) || maximum < 1f)
            return 1f;

        float dryness = 1f - Math.Min(aridityRatio / DampAridity, 1f);
        float raw = CoastalSwing + InlandSwing * continentality + DrySwing * dryness;
        return Math.Clamp(1f + (raw - 1f) * intensity, minimum, maximum);
    }

    internal static bool IsNoticeable(float factor) =>
        float.IsFinite(factor) && (factor <= 1f - PreviewThreshold || factor >= 1f + PreviewThreshold);
}
