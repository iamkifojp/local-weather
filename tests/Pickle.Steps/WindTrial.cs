using System;

namespace PlanetsmithLocalWeather.Tests;

// Experimental only. Continentality describes distance from maritime influence,
// not measured wind. Preserve the bounds of 1.7's noise before weather and minima.
internal static class WindTrial
{
    internal const float MaxSupportedStrength = 0.30f;

    internal static float Factor(float continentality, float strength = 0.10f) =>
        continentality is >= 0f and <= 1f && strength is >= 0f and <= MaxSupportedStrength
            ? (strength == 0f ? 1f : 1f + strength * (1f - 2f * continentality))
            : 1f;

    internal static float Adjust(float speed, float factor, float maxStrength = 0.10f) =>
        speed is >= 0.04f and <= 2f && maxStrength is >= 0f and <= MaxSupportedStrength &&
        float.IsFinite(factor) && factor >= 1f - maxStrength && factor <= 1f + maxStrength
            ? (maxStrength == 0f || factor == 1f ? speed : Math.Clamp(speed * factor, 0.04f, 2f))
            : speed;
}
