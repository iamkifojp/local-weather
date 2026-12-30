// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;

namespace PlanetsmithLocalWeather;

/// <summary>
/// The next typhoon on its way to a colony, read from the same hours the colony will live through. Its edge arrives with
/// the first hour of its wind or rain.
/// </summary>
internal readonly record struct TyphoonApproach(TyphoonPassage Passage, long Arrival)
{
    /// <summary>1.1's early signs begin this long before the edge arrives.</summary>
    internal const int SignHours = 36;
    internal const double GaleMs = 17.5;

    internal bool Strong => Passage.PeakMs >= GaleMs;

    /// <summary>A storm's time at a colony, from its warning to the last hour it touches.</summary>
    internal readonly record struct Visit(TyphoonPassage Passage, long Arrival, long Last)
    {
        internal long Warning => Math.Max(Arrival - 12 * WeatherSource.TicksPerHour, Passage.Formed);

        /// <summary>
        /// When the colony loses sight of it: once it has passed and is farther off than at the warning. Sampled each half hour,
        /// like the map's symbol.
        /// </summary>
        internal long LostAt(Direction place)
        {
            AtmosphereStorm storm = Passage.Storm;
            double range = AtmosphereStorm.Distance(storm.CentreAt(Warning), place);
            for (long t = Last + WeatherSource.TicksPerHour; t < storm.ShownEnd; t += WeatherSource.TicksPerHour / 2)
                if (AtmosphereStorm.Distance(storm.CentreAt(t), place) > range)
                    return t;
            return Math.Max(storm.ShownEnd, Last + WeatherSource.TicksPerHour);
        }
    }

    /// <summary>Every storm that is warned of, overhead or still near a colony, as far as its hours are known.</summary>
    internal static List<Visit> Visits(WeatherSource source, long tick)
    {
        const int hour = WeatherSource.TicksPerHour, longest = 14 * 24;
        long now = Math.DivRem(tick, hour).Quotient;
        var found = new List<Visit>();
        // A storm lives two weeks, and one overhead now may stay that long.
        for (long h = Math.Max(0, now - longest); h <= now + longest && (h <= now + 12 || found.Exists(v => v.Last == (h - 1) * hour || h * hour < v.Passage.EndTick)); h++)
        {
            if (!source.Covers(h * hour) || source.BaseHour(h * hour) is not { InTyphoon: true, Passage: { } passage })
                continue;
            int i = found.FindIndex(v => v.Passage.Id == passage.Id);
            if (i >= 0)
                found[i] = found[i] with { Last = h * hour };
            else if (h <= now + 12)
                found.Add(new(passage, h * hour, h * hour));
        }
        return found;
    }

    /// <summary>Storms that have formed and reach the colony within some hours, soonest first. One already overhead arrives now.</summary>
    internal static List<TyphoonApproach> Within(WeatherSource source, long tick, int hours)
    {
        const int hour = WeatherSource.TicksPerHour;
        long now = Math.DivRem(tick, hour).Quotient;
        var found = new List<TyphoonApproach>();
        for (long h = now; h * hour <= tick + hours * (long)hour && source.Covers(h * hour); h++)
            if (source.BaseHour(h * hour) is { InTyphoon: true, Passage: { } passage } && passage.Formed <= tick &&
                !found.Exists(a => a.Passage.Id == passage.Id))
                found.Add(new(passage, Math.Max(tick, h * hour)));
        return found;
    }

    // A storm can form and arrive within one refresh interval. Remember when
    // to look again without exposing a future storm to either display.
    internal sealed class Cache(int interval)
    {
        private WeatherSource? source;
        private long from, until;
        internal TyphoonApproach? Value { get; private set; }

        internal bool Refresh(WeatherSource current, long tick)
        {
            if (ReferenceEquals(source, current) && tick >= from && tick < until)
                return false;
            Value = Next(current, tick, out long formation);
            source = current;
            from = tick;
            until = Math.Min((tick / interval + 1) * interval, formation);
            return true;
        }
    }

    /// <summary>The first storm that has formed but not touched the colony yet, or null when none comes within the signs' reach.</summary>
    internal static TyphoonApproach? Next(WeatherSource source, long tick) => Next(source, tick, out _);

    private static TyphoonApproach? Next(WeatherSource source, long tick, out long formation)
    {
        formation = long.MaxValue;
        const int hour = WeatherSource.TicksPerHour;
        long now = Math.DivRem(tick, hour).Quotient;
        TyphoonPassage? last = null;
        for (long h = now + 1; h * hour <= tick + SignHours * hour && source.Covers(h * hour); h++)
        {
            WeatherMoment m = source.BaseHour(h * hour);
            if (!m.InTyphoon || m.Passage is not { } passage || passage.Id == last?.Id)
                continue;
            last = passage;
            if (passage.Formed > tick)
                formation = Math.Min(formation, passage.Formed);
            else if (!Touched(source, passage, now))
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
