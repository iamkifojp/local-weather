// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather;

/// <summary>What a storm needs to know about a place. See <see cref="AtmospherePlace"/>.</summary>
internal readonly record struct StormPlace(float Dampness, float Inland, float Monsoon, float Latitude)
{
    internal static readonly StormPlace Usual = new(1f, .5f, 0f, 45f);
}

/// <summary>One hour's weather for the game and the 1.1 look that goes with it.</summary>
/// <param name="Type">The look, or Settled for none.</param>
/// <param name="Level">How much of the look to show, from 0 to 1.</param>
internal readonly record struct StormLook(StormType Type, StormWeather Weather, float Strength, float Level)
{
    internal static StormLook None(StormWeather weather) => new(StormType.Settled, weather, 0f, 0f);
}

/// <summary>
/// Matches each hour of the new weather to one of 1.1's storms. It never changes how much rain or snow there is, or when.
/// Lightning only comes from a cumulonimbus or a typhoon's core, so the sky and the thunder always agree.
/// </summary>
internal static class StormLooks
{
    internal const float WhiteoutMs = 6f, SquallMs = 5f, DustC = 10f, DryLightningC = 15f, MonsoonPlace = .5f, MonsoonMm = 4f;
    // Below this the ground is too dry to hold its dust, and showers can dry up before they land.
    internal const float DryPlace = .65f;

    /// <param name="falling">Rain or snow after the colony's own temperature has decided.</param>
    /// <param name="early">A new colony's first days, which 1.1 also spares from lightning and heavy snow.</param>
    /// <param name="sand">Whether the game has sandstorms.</param>
    internal static StormLook Of(in WeatherMoment m, FallingKind falling, in StormPlace place, float celsius, bool early, bool sand)
    {
        if (m.EyeClear > 0)
            return new(StormType.Typhoon, StormWeather.Clear, 0, 0);
        StormWeather weather = WeatherTransitions.ResolveStage(falling, m.Mm, m.InTyphoon, early);
        switch (falling)
        {
            case FallingKind.Snow:
                bool heavy = weather == StormWeather.SnowHard;
                return heavy && m.LocalMs >= WhiteoutMs
                    ? new(StormType.InlandSnow, weather, Part(m.Mm, WeatherTransitions.HeavySnowMm, 6f), .7f + .3f * Part(m.LocalMs, WhiteoutMs, 12f))
                    : new(StormType.CoastalSnow, weather, Part(m.Mm, 0f, 6f), heavy ? 1f : .35f + .5f * Part(m.Mm, 0f, WeatherTransitions.HeavySnowMm));
            case FallingKind.Rain when m.InTyphoon:
                float force = Math.Max(Part(m.LocalMs, 5f, 25f), Part(m.Mm, 0f, 20f));
                return new(StormType.Typhoon, !early && m.LocalMs >= 17f ? StormWeather.RainyThunderstorm : weather, force, .4f + .6f * force);
            case FallingKind.Rain when CloudTypes.Low(m) == CloudType.Cumulonimbus:
                return new(m.WindMs >= SquallMs ? StormType.Squall : StormType.Thunder, early ? weather : StormWeather.RainyThunderstorm,
                    Part(m.Mm, CloudTypes.StormMm, 24f), .8f + .2f * Part(m.Mm, CloudTypes.StormMm, 16f));
            case FallingKind.Rain when place.Monsoon >= MonsoonPlace && m.Mm >= MonsoonMm:
                return new(StormType.Monsoon, weather, Part(m.Mm, MonsoonMm, 24f), .6f + .4f * Part(m.Mm, MonsoonMm, 12f));
            case FallingKind.Rain when place.Inland <= .15f && Math.Abs(place.Latitude) >= 25f && m.Heaped < .5f:
                return new(StormType.Marine, weather, Part(m.Mm, 0f, 8f), .5f + .5f * Part(m.Mm, 0f, 4f));
            case FallingKind.Rain:
                return StormLook.None(weather);
        }
        if (place.Dampness >= DryPlace)
            return StormLook.None(weather);
        // The drier the place, the less wind it takes to raise dust.
        float raises = 6f + 5f * Part(place.Dampness, .2f, DryPlace);
        if (sand && celsius >= DustC && m.LocalMs >= raises)
            return new(StormType.Dust, StormWeather.Sandstorm, Part(m.LocalMs, raises, raises + 6f), .75f + .25f * Part(m.LocalMs, raises, raises + 3f));
        if (!early && celsius >= DryLightningC && CloudTypes.Low(m) == CloudType.Cumulonimbus)
            return new(StormType.DryLightning, StormWeather.DryThunderstorm, .5f, .9f);
        return StormLook.None(weather);
    }

    /// <summary>Ordinary rain below the first is light and above the second heavy, in mm an hour.</summary>
    internal const float LightRainMm = 2.5f, HeavyRainMm = 8f;

    /// <summary>
    /// Fits 1.1's rain and dry lightning to the new weather, where the clouds already darken the sky: lighter, and coastal rain less
    /// green. From light to dark they stay coastal rain, monsoon, thunder and typhoon. 1.1 itself keeps its own.
    /// Rain also shows how hard it falls: light rain has only the smaller half of the game's streaks and heavy rain two layers more. Looks only.
    /// </summary>
    internal static StormVisualSample Fit(in StormVisualSample s, in StormLook look, float mm)
    {
        StormVisualSample fit = s;
        if (look.Weather == StormWeather.Rain && look.Type != StormType.Typhoon)
        {
            fit = fit with { RainShare = .5f + .5f * Part(mm, LightRainMm - .5f, LightRainMm + .5f) };
            float heavy = 2f * Part(mm, HeavyRainMm - 1f, HeavyRainMm + 1f);
            if (look.Type is StormType.Settled or StormType.Marine && heavy > 0f)
                fit = fit with
                {
                    ExtraRainLayers = Math.Max(fit.ExtraRainLayers, heavy), RainAlpha = Math.Max(fit.RainAlpha, .8f),
                    // The layer takes its colour from the tint, which is too weak to see here.
                    Tint = look.Type == StormType.Marine ? fit.Tint : new(new(.7f, .7f, .7f), new(1f, 1f, 1f), new(.85f, .88f, .92f), 1f, .01f),
                };
        }
        float keep = look.Type switch
        {
            StormType.Marine or StormType.Monsoon or StormType.Thunder or StormType.Squall or StormType.DryLightning => .5f, StormType.Typhoon => .55f, _ => 1f,
        };
        if (keep == 1f)
            return fit;
        SkyTint tint = fit.Tint with { BlendWeight = fit.Tint.BlendWeight * keep, Saturation = 1f + (fit.Tint.Saturation - 1f) * keep };
        if (look.Type == StormType.Marine)
        {
            tint = tint with { Sky = new(.37f, .50f, .46f), Overlay = new(.79f, .87f, .86f) };
            fit = fit with { MistColor = new(.77f, .83f, .82f) };
        }
        // Bright mist does not darken, so only the storms' dark cloud is thinned. A dry storm's shows as shadows on the ground instead.
        float mist = look.Type switch { StormType.Marine or StormType.Monsoon => 1f, StormType.DryLightning => 0f, _ => keep };
        return fit with { Tint = tint, MistAlpha = fit.MistAlpha * mist };
    }

    private static float Part(float x, float from, float to) => Math.Clamp((x - from) / (to - from), 0f, 1f);
}
