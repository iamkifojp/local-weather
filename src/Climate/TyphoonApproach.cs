// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather;

/// <summary>
/// The next typhoon on its way to a colony, read from the same hours the colony will live through. Its edge arrives with
/// the first hour of its wind or rain.
/// </summary>
internal readonly record struct TyphoonApproach(TyphoonPassage Passage, long Arrival)
{
    /// <summary>1.1's early signs begin this long before the edge arrives.</summary>
    internal const int SignHours = 36;
    private const double GaleMs = 17.5;

    internal bool Strong => Passage.PeakMs >= GaleMs;

    /// <summary>The first storm that has formed but not touched the colony yet, or null when none comes within the signs' reach.</summary>
    internal static TyphoonApproach? Next(WeatherSource source, long tick)
    {
        const int hour = WeatherSource.TicksPerHour;
        long now = Math.DivRem(tick, hour).Quotient;
        TyphoonPassage? last = null;
        for (long h = now + 1; h * hour <= tick + SignHours * hour && source.Covers(h * hour); h++)
        {
            WeatherMoment m = source.BaseHour(h * hour);
            if (!m.InTyphoon || m.Passage is not { } passage || passage.Id == last?.Id)
                continue;
            last = passage;
            if (passage.Formed <= tick && !Touched(source, passage, now))
                return new(passage, h * hour);
        }
        return null;
    }

    // Outer rain can pause, and a stronger storm can hide this one for a while. Neither makes it a new arrival.
    private static bool Touched(WeatherSource source, TyphoonPassage passage, long now)
    {
        const int hour = WeatherSource.TicksPerHour;
        for (long h = now; h >= passage.FirstHour && h >= 0 && source.Covers(h * hour); h--)
            if (source.BaseHour(h * hour) is { InTyphoon: true, Passage: { } p } && p.Id == passage.Id)
                return true;
        return false;
    }

    /// <summary>Whether the calm eye will cross the colony.</summary>
    internal bool HasEye(WeatherSource source)
    {
        const int hour = WeatherSource.TicksPerHour;
        long middle = Passage.ClosestHour * hour;
        for (long t = Math.Max(Arrival, middle - 2 * hour); t <= middle + 2 * hour; t += hour / 10)
            if (source.Covers(t) && source.HourAt(t).EyeClear > .5f)
                return true;
        return false;
    }
}
