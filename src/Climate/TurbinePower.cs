// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather;

internal enum TurbineMode { Vanilla, Balanced, Realistic }

internal static class TurbinePower
{
    // Stock units of 2300 W. Cap before applying direction.
    internal static float Output(TurbineMode mode, float wind, float from, bool horizontal)
    {
        float aligned = Math.Min(wind, 1.5f);
        if (mode == TurbineMode.Vanilla || !float.IsFinite(from))
            return aligned;
        float angle = MathF.Abs(MathF.IEEERemainder(from - (horizontal ? 90f : 0f), 180f));
        if (angle <= 45f)
            return aligned;
        float cosine = MathF.Max(0f, MathF.Cos((angle - 45f) * MathF.PI / 90f));
        return aligned * (mode == TurbineMode.Realistic ? cosine * cosine * cosine : .5f + .5f * cosine * cosine);
    }

    // WindManagerTick remaps weather-scaled noise onto the weather and condition minimum.
    internal static float NativeWind(float noise, float factor, float minimum)
    {
        float wind = noise * factor;
        if (minimum <= 0f || factor <= 0f)
            return wind;
        float low = .04f * factor, high = 2f * factor;
        return minimum + (wind - low) / (high - low) * (high - minimum);
    }
}
