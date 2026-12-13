using System;

namespace PlanetsmithLocalWeather;

internal readonly record struct WeatherTuning(
    float RainContrast, float MinimumRainFactor, float MaximumRainFactor, float MaximumFogBoost,
    float SwingIntensity, float MinimumSwingFactor, float MaximumSwingFactor)
{
    internal static readonly WeatherTuning ApiOnly = new(0f, 1f, 1f, 0f, 0f, 1f, 1f);
    internal static readonly WeatherTuning Gentle = new(0.5f, 0.70f, 1.30f, 0.10f, 1f, 0.95f, 1.05f);
    internal static readonly WeatherTuning Balanced = new(1f, 0.25f, 1.75f, 0.25f, 1f, 0.85f, 1.15f);

    internal const float RainContrastLimit = 1.75f;
    internal const float RainFactorFloor = 0.10f;
    internal const float RainFactorCeiling = 2.50f;
    internal const float FogBoostLimit = 0.75f;

    // Keep all custom temperature changes within the tested Balanced envelope.
    internal WeatherTuning Normalize() => new(
        Bounded(RainContrast, 0f, RainContrastLimit, Balanced.RainContrast),
        Bounded(MinimumRainFactor, RainFactorFloor, 1f, Balanced.MinimumRainFactor),
        Bounded(MaximumRainFactor, 1f, RainFactorCeiling, Balanced.MaximumRainFactor),
        Bounded(MaximumFogBoost, 0f, FogBoostLimit, Balanced.MaximumFogBoost),
        Bounded(SwingIntensity, 0f, Balanced.SwingIntensity, Balanced.SwingIntensity),
        Bounded(MinimumSwingFactor, Balanced.MinimumSwingFactor, 1f, Balanced.MinimumSwingFactor),
        Bounded(MaximumSwingFactor, 1f, Balanced.MaximumSwingFactor, Balanced.MaximumSwingFactor));

    private static float Bounded(float value, float min, float max, float fallback) =>
        float.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;
}
