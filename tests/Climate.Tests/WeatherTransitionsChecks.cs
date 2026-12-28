// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using PlanetsmithLocalWeather;

namespace PlanetsmithLocalWeather.Tests;

internal static class WeatherTransitionsChecks
{
    internal static void Check()
    {
        static void Assert(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException("WeatherTransitions check failed: " + message);
        }

        // MirrorAge: 1 h wet spell ends at 2500/4000 = 0.625 -> mirrored age 1500 gives identical rate.
        int mirrored = WeatherTransitions.MirrorAge(0.625f);
        Assert(mirrored == 1500, $"Expected mirrored age 1500, got {mirrored}");
        float before = 0f + (0.8f - 0f) * 0.625f;
        float after = 0.8f + (0f - 0.8f) * (mirrored / 4000f);
        Assert(Math.Abs(after - before) < 1e-6f, $"Mirrored rate mismatch: {before} vs {after}");
        Assert(WeatherTransitions.MirrorAge(0f) == 4000, "MirrorAge(0) should be 4000");
        Assert(WeatherTransitions.MirrorAge(1f) == 0, "MirrorAge(1) should be 0");
        Assert(WeatherTransitions.MirrorAge(-0.5f) == 4000, "MirrorAge(-0.5) should clamp to 4000");
        Assert(WeatherTransitions.MirrorAge(1.5f) == 0, "MirrorAge(1.5) should clamp to 0");

        // ExtraFadeTicks: 2x wet-to-dry fade only while Clear after wet and age in [0, transitionTicks).
        Assert(WeatherTransitions.ExtraFadeTicks(true, true, 0) == 1, "Age 0 Clear after wet");
        Assert(WeatherTransitions.ExtraFadeTicks(true, true, 3999) == 1, "Age 3999 Clear after wet");
        Assert(WeatherTransitions.ExtraFadeTicks(true, true, 4000) == 0, "Age 4000 should stop");
        Assert(WeatherTransitions.ExtraFadeTicks(true, true, -1) == 0, "Negative age should be 0");
        Assert(WeatherTransitions.ExtraFadeTicks(false, true, 100) == 0, "Non-Clear should be 0");
        Assert(WeatherTransitions.ExtraFadeTicks(true, false, 100) == 0, "Clear after dry should be 0");

        // ResolveFalling: live outdoor temperature decides rain vs snow.
        Assert(WeatherTransitions.ResolveFalling(FallingKind.Rain, -5f) == FallingKind.Snow, "Rain at -5 C -> Snow");
        Assert(WeatherTransitions.ResolveFalling(FallingKind.Rain, 1f) == FallingKind.Snow, "Rain at 1 C -> Snow");
        Assert(WeatherTransitions.ResolveFalling(FallingKind.Rain, 1.1f) == FallingKind.Rain, "Rain at 1.1 C -> Rain");
        Assert(WeatherTransitions.ResolveFalling(FallingKind.Snow, 10f) == FallingKind.Rain, "Snow at 10 C -> Rain");
        Assert(WeatherTransitions.ResolveFalling(FallingKind.None, -20f) == FallingKind.None, "None stays None");
        Assert(WeatherTransitions.ResolveFalling(FallingKind.Rain, float.NaN) == FallingKind.Rain, "NaN keeps planned");

        // YieldsToFire: only a dry hour, whatever is falling now.
        Assert(WeatherTransitions.YieldsToFire(true, true, false), "Dry hour in a fire yields");
        Assert(!WeatherTransitions.YieldsToFire(true, true, true), "Wet hour in a fire stays ours");
        Assert(!WeatherTransitions.YieldsToFire(false, true, false), "Setting off never yields");
        Assert(!WeatherTransitions.YieldsToFire(true, false, false), "No fire never yields");

        // ResolveStage: early-colony SnowHard softens to SnowGentle unless a typhoon is active.
        Assert(WeatherTransitions.ResolveStage(FallingKind.Snow, 5.9f, false, false) == StormWeather.SnowGentle, "Light snow");
        Assert(WeatherTransitions.ResolveStage(FallingKind.Snow, 6f, false, false) == StormWeather.SnowHard, "Heavy snow normally");
        Assert(WeatherTransitions.ResolveStage(FallingKind.Snow, 10f, false, true) == StormWeather.SnowGentle, "Early-colony non-typhoon snow softens");
        Assert(WeatherTransitions.ResolveStage(FallingKind.Snow, 10f, true, true) == StormWeather.SnowHard, "Early-colony typhoon snow stays hard");
        Assert(WeatherTransitions.ResolveStage(FallingKind.Rain, 5f, false, true) == StormWeather.Rain, "Early-colony rain stays Rain");
        Assert(WeatherTransitions.ResolveStage(FallingKind.None, 5f, false, true) == StormWeather.Clear, "None -> Clear");
    }
}
