using System;

namespace PlanetsmithLocalWeather.Tests;

// Experimental only. Continentality describes distance from maritime influence,
// not measured wind. Preserve the bounds of 1.7's noise before weather and minima.
internal static class WindTrial
{
    internal static float Factor(float continentality) =>
        continentality is >= 0f and <= 1f ? 1f + 0.1f * (1f - 2f * continentality) : 1f;

    internal static float Adjust(float speed, float factor) =>
        speed is >= 0.04f and <= 2f && factor is >= 0.9f and <= 1.1f
            ? Math.Clamp(speed * factor, 0.04f, 2f) : speed;
}
