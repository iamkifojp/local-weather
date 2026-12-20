// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather;

internal readonly record struct WeatherTuning(
    float RainContrast, float MinimumRainFactor, float MaximumRainFactor, float MaximumFogBoost,
    float SwingIntensity, float MinimumSwingFactor, float MaximumSwingFactor)
{
    internal static readonly WeatherTuning ApiOnly = new(0f, 1f, 1f, 0f, 0f, 1f, 1f);
    internal static readonly WeatherTuning Gentle = new(0.5f, 0.70f, 1.30f, 0.10f, 1f, 0.95f, 1.05f);
    internal static readonly WeatherTuning Balanced = new(1f, 0.25f, 1.75f, 0.25f, 1f, 0.85f, 1.15f);
    internal static readonly WeatherTuning Realistic = new(1.25f, 0.15f, 2.00f, 0.50f, 1f, 0.65f, 1.45f);
    internal static readonly WeatherTuning Extreme = new(1.75f, 0.10f, 2.50f, 0.75f, 1.5f, 0.55f, 1.60f);

    internal const float RainContrastLimit = 1.75f;
    internal const float RainFactorFloor = 0.10f;
    internal const float RainFactorCeiling = 2.50f;
    internal const float FogBoostLimit = 0.75f;
    internal const float SwingIntensityLimit = 1.5f;
    internal const float SwingFactorFloor = 0.55f;
    internal const float SwingFactorCeiling = 1.60f;

    // Keep all custom settings within the tested Extreme envelope; non-finite values fall back to Balanced.
    internal WeatherTuning Normalize() => new(
        Bounded(RainContrast, 0f, RainContrastLimit, Balanced.RainContrast),
        Bounded(MinimumRainFactor, RainFactorFloor, 1f, Balanced.MinimumRainFactor),
        Bounded(MaximumRainFactor, 1f, RainFactorCeiling, Balanced.MaximumRainFactor),
        Bounded(MaximumFogBoost, 0f, FogBoostLimit, Balanced.MaximumFogBoost),
        Bounded(SwingIntensity, 0f, SwingIntensityLimit, Balanced.SwingIntensity),
        Bounded(MinimumSwingFactor, SwingFactorFloor, 1f, Balanced.MinimumSwingFactor),
        Bounded(MaximumSwingFactor, 1f, SwingFactorCeiling, Balanced.MaximumSwingFactor));

    private static float Bounded(float value, float min, float max, float fallback) =>
        float.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;
}
