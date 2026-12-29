// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather.Tests;

internal static class TurbineChecks
{
    internal static void Check()
    {
        static void Near(float actual, float expected)
        {
            if (!float.IsFinite(actual) || Math.Abs(actual - expected) > .00001f)
                throw new Exception($"Turbine produced {actual}, expected {expected}.");
        }

        foreach (var (angle, balanced, realistic) in new[]
        {
            (0f, 1f, 1f), (45f, 1f, 1f), (60f, .875f, .649519f), (75f, .625f, .125f),
            (90f, .5f, 0f), (float.NaN, 1f, 1f),
        })
        foreach (bool eastWest in new[] { false, true })
        foreach (float reversal in new[] { 0f, 180f, -180f })
        {
            float from = angle + reversal + (eastWest ? 90f : 0f);
            foreach (float wind in new[] { .04f, .2f, .8f, 1.5f, 2f })
            {
                float capped = Math.Min(wind, 1.5f);
                Near(TurbinePower.Output(TurbineMode.Vanilla, wind, from, eastWest), capped);
                Near(TurbinePower.Output(TurbineMode.Balanced, wind, from, eastWest), capped * balanced);
                Near(TurbinePower.Output(TurbineMode.Realistic, wind, from, eastWest), capped * realistic);
            }
        }
        Near(TurbinePower.NativeWind(.55f, 1.5f, 0f), .825f);
        Near(TurbinePower.NativeWind(.04f, 1.5f, 1.25f), 1.25f);
        Near(TurbinePower.NativeWind(1.02f, 1.5f, 1.25f), 2.125f);
    }
}
