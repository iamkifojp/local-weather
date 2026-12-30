// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather;

/// <summary>The weather at a colony at one moment. Clouds and shade run from 0 to 1.</summary>
/// <param name="AnomalyC">How far the temperature is from the season's average.</param>
/// <param name="WindMs">The region's wind, which clouds follow.</param>
/// <param name="LocalMs">The wind on the ground at the colony, after its hills and coast.</param>
/// <param name="HighMs">The upper wind, which carries high cloud.</param>
/// <param name="HighFrom">Where the upper wind comes from, in degrees.</param>
/// <param name="Text">The trial's words for this hour, or -1.</param>
internal readonly record struct WeatherMoment(
    FallingKind Falling, string Sign, int Text, float AnomalyC, float Mm, float WindMs, float WindFrom,
    float Low, float Mid, float High, float Cover, float Dark, float Heaped, float Depth, float Sun, float Shade,
    float LocalMs, float LocalFrom, bool InTyphoon = false, float HighMs = 0f,
    TyphoonPassage? Passage = null, float EyeClear = 0f, TyphoonPassage? RainPassage = null, WinterPassage? Winter = null, float HighFrom = float.NaN)
{
    /// <summary>Whether a winter storm has this hour. Never together with a typhoon.</summary>
    internal bool InWinter => Winter != null;

    internal WeatherMoment Resolve(long tick) => Passage == null ? this : Passage.Resolve(this, tick);
}

/// <summary>Where the game's weather hooks read a colony's weather, hour by hour from the start of year 0.</summary>
internal abstract class WeatherSource
{
    internal const int TicksPerHour = 2500;

    /// <summary>How dry, inland and monsoonal the colony's place is.</summary>
    internal virtual StormPlace Place => StormPlace.Usual;

    /// <summary>Whether this hour is known. Never read one that is not.</summary>
    protected abstract bool Has(long hour);
    protected abstract WeatherMoment Get(long hour);

    internal bool Covers(long absoluteTick) => Has(Hour(absoluteTick));

    // The two ends of a visual crossfade must exclude the eye. Apply it once at the current tick.
    internal WeatherMoment BaseHour(long tick) => Get(Hour(tick));

    /// <summary>The hour in effect, with the typhoon eye resolved at the requested tick.</summary>
    internal WeatherMoment HourAt(long absoluteTick) => BaseHour(absoluteTick).Resolve(absoluteTick);

    /// <summary>As <see cref="HourAt"/>, with temperature, wind and cloud moving smoothly to the next hour.</summary>
    internal WeatherMoment At(long absoluteTick)
    {
        long hour = Hour(absoluteTick);
        WeatherMoment a = Get(hour), b = Has(hour + 1) ? Get(hour + 1) : a;
        float t = (absoluteTick - hour * TicksPerHour) / (float)TicksPerHour;
        float Mix(float x, float y) => x + (y - x) * t;
        var smooth = a with
        {
            AnomalyC = Mix(a.AnomalyC, b.AnomalyC), WindMs = Mix(a.WindMs, b.WindMs), LocalMs = Mix(a.LocalMs, b.LocalMs),
            WindFrom = Turn(a.WindFrom, b.WindFrom, t), LocalFrom = Turn(a.LocalFrom, b.LocalFrom, t),
            Low = Mix(a.Low, b.Low), Mid = Mix(a.Mid, b.Mid), High = Mix(a.High, b.High), Cover = Mix(a.Cover, b.Cover),
            Dark = Mix(a.Dark, b.Dark), Heaped = Mix(a.Heaped, b.Heaped), Depth = Mix(a.Depth, b.Depth),
            Sun = Mix(a.Sun, b.Sun), Shade = Mix(a.Shade, b.Shade),
        };
        return smooth.Resolve(absoluteTick);
    }

    /// <summary>The look of the sky, changing smoothly over an hour whenever the clouds change.</summary>
    internal SkyChange SkyAt(long absoluteTick)
    {
        long hour = Hour(absoluteTick);
        WeatherMoment moment = Get(hour);
        CloudSky now = CloudSky.Of(moment);
        if (moment.Passage != null && moment.Resolve(absoluteTick) is { EyeClear: > 0 } eye)
            return new(now, CloudSky.Of(eye), eye.EyeClear, eye.WindFrom);
        return SkyChange.Between(Has(hour - 1) ? CloudSky.Of(Get(hour - 1)) : now, now, Has(hour + 1) ? CloudSky.Of(Get(hour + 1)) : now,
            (absoluteTick - hour * TicksPerHour) / (float)TicksPerHour, moment.WindFrom);
    }

    /// <summary>Turns the shorter way round. Still air has no direction, so the other hour's is used.</summary>
    internal static float Turn(float from, float to, float t)
    {
        if (!float.IsFinite(from) || !float.IsFinite(to))
            return float.IsFinite(from) ? from : to;
        float turned = from + t * MathF.IEEERemainder(to - from, 360f);
        return turned < 0f ? turned + 360f : turned >= 360f ? turned - 360f : turned;
    }

    private static long Hour(long tick) => (long)Math.Floor(tick / (double)TicksPerHour);
}
