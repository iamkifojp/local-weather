// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather;

/// <summary>The weather at a colony at one moment. Clouds and shade run from 0 to 1.</summary>
/// <param name="AnomalyC">How far the temperature is from the season's average.</param>
/// <param name="WindMs">The region's wind, which clouds follow.</param>
/// <param name="LocalMs">The wind on the ground at the colony, after its hills and coast.</param>
/// <param name="Text">The trial's words for this hour, or -1.</param>
internal readonly record struct WeatherMoment(
    FallingKind Falling, string Sign, int Text, float AnomalyC, float Mm, float WindMs, float WindFrom,
    float Low, float Mid, float High, float Cover, float Dark, float Heaped, float Depth, float Sun, float Shade,
    float LocalMs, float LocalFrom, bool InTyphoon = false);

/// <summary>Where the game's weather hooks read a colony's weather, hour by hour from the start of year 0.</summary>
internal abstract class WeatherSource
{
    internal const int TicksPerHour = 2500;

    /// <summary>Whether this hour is known. Never read one that is not.</summary>
    protected abstract bool Has(long hour);
    protected abstract WeatherMoment Get(long hour);

    internal bool Covers(long absoluteTick) => Has(Hour(absoluteTick));

    /// <summary>The whole hour in effect. Rain, snow and words change on the hour.</summary>
    internal WeatherMoment HourAt(long absoluteTick) => Get(Hour(absoluteTick));

    /// <summary>As <see cref="HourAt"/>, with temperature, wind speed and cloud moving smoothly to the next hour.</summary>
    internal WeatherMoment At(long absoluteTick)
    {
        long hour = Hour(absoluteTick);
        WeatherMoment a = Get(hour), b = Has(hour + 1) ? Get(hour + 1) : a;
        float t = (absoluteTick - hour * TicksPerHour) / (float)TicksPerHour;
        float Mix(float x, float y) => x + (y - x) * t;
        return a with
        {
            AnomalyC = Mix(a.AnomalyC, b.AnomalyC), WindMs = Mix(a.WindMs, b.WindMs), LocalMs = Mix(a.LocalMs, b.LocalMs),
            Low = Mix(a.Low, b.Low), Mid = Mix(a.Mid, b.Mid), High = Mix(a.High, b.High), Cover = Mix(a.Cover, b.Cover),
            Dark = Mix(a.Dark, b.Dark), Heaped = Mix(a.Heaped, b.Heaped), Depth = Mix(a.Depth, b.Depth),
            Sun = Mix(a.Sun, b.Sun), Shade = Mix(a.Shade, b.Shade),
        };
    }

    private static long Hour(long tick) => (long)Math.Floor(tick / (double)TicksPerHour);
}
