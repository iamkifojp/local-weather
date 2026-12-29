// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather;

internal enum TurbineMode { Vanilla, Balanced, Realistic }

internal static class TurbinePower
{
    // Provisional 4F-2B fit to annual energy, not measured instantaneous output.
    // Recheck against site distributions after the Phase 1 wind review in 6C.
    private static readonly float[] Speeds = [2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 14, 25];
    private static readonly float[] Watts = [0, 90, 200, 360, 600, 900, 1200, 1500, 1750, 1900, 2200, 3000];

    // Convert local m/s directly to game wind units. Storms already contribute to local speed.
    internal static float Speed(TurbineMode mode, float native, float ms, float forced)
    {
        if (mode == TurbineMode.Vanilla || !float.IsFinite(ms))
            return native;
        float local = mode == TurbineMode.Balanced ? ms / 4f : Curve(ms) / 2000f;
        return Math.Max(forced, local);
    }

    private static float Curve(float ms)
    {
        if (ms <= Speeds[0])
            return 0f;
        for (int i = 1; i < Speeds.Length; i++)
        {
            if (ms > Speeds[i])
                continue;
            float t = (ms - Speeds[i - 1]) / (Speeds[i] - Speeds[i - 1]);
            return Watts[i - 1] + t * (Watts[i] - Watts[i - 1]);
        }
        return Watts[^1];
    }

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
