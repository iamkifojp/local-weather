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
            Near(TurbinePower.Output(TurbineMode.Vanilla, .8f, 11f, from, eastWest), .8f);
            Near(TurbinePower.Output(TurbineMode.Balanced, 2f, 11f, from, eastWest), 1.5f * balanced);
            Near(TurbinePower.Output(TurbineMode.Realistic, .2f, 11f, from, eastWest), 1.5f * realistic);
        }
        Near(TurbinePower.NativeWind(.55f, 1.5f, 0f), .825f);
        Near(TurbinePower.NativeWind(.04f, 1.5f, 1.25f), 1.25f);
        Near(TurbinePower.NativeWind(1.02f, 1.5f, 1.25f), 2.125f);
        foreach (var (speed, output) in new[] { (3f, 0f), (6f, 1.5f * 189f / 1304f), (17f, 1.5f), (18f, 0f) })
            Near(TurbinePower.Output(TurbineMode.Realistic, 2f, speed, 0f, false), output);
    }
}
