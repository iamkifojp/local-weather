// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;

namespace PlanetsmithLocalWeather;

/// <summary>
/// The next winter storm on its way to a colony, read from the same hours the colony will live through. Its timing is the
/// typhoon's: signs from 36 hours before it arrives and a warning from 12.
/// </summary>
internal readonly record struct WinterApproach(WinterPassage Passage, long Arrival)
{
    private const int Hour = WeatherSource.TicksPerHour, WarningHours = 12, RingHours = 24;

    internal long Warning => Math.Max(Arrival - WarningHours * Hour, Passage.Formed);
    /// <summary>High streaks first, from here until <see cref="Rings"/>.</summary>
    internal long Signs => Math.Max(Arrival - TyphoonApproach.SignHours * Hour, Passage.Formed);
    /// <summary>Then a ring round the sun or moon and a red sunrise, until <see cref="Warning"/>.</summary>
    internal long Rings => Math.Max(Arrival - RingHours * Hour, Passage.Formed);

    /// <summary>How far a sign shows at a moment between two others, fading for an hour at both ends.</summary>
    internal static float Fade(long now, long from, long until) => Math.Clamp(Math.Min(now - from, until - now) / (float)Hour, 0f, 1f);

    /// <summary>A storm's time at a colony, from its warning to the last hour it touches.</summary>
    internal readonly record struct Visit(WinterPassage Passage, long Arrival, long Last)
    {
        internal long Warning => new WinterApproach(Passage, Arrival).Warning;

        /// <summary>When the colony loses sight of it: once it has passed and is farther off than at the warning, or is gone.</summary>
        internal long LostAt(Direction place)
        {
            WinterTrack track = Passage.Track;
            double range = track.CentreAt(Warning).Dot(place);
            for (long t = Last + Hour; t < track.End; t += Hour / 2)
                if (track.CentreAt(t).Dot(place) < range)
                    return t;
            return Math.Max(track.End, Last + Hour);
        }
    }

    /// <summary>Every storm that is warned of, overhead or still near a colony, as far as its hours are known.</summary>
    internal static List<Visit> Visits(WeatherSource source, long tick)
    {
        long now = Math.DivRem(tick, Hour).Quotient;
        var found = new List<Visit>();
        for (long h = Math.Max(0, now - AtmosphereSystems.LongestLife); h <= now + WarningHours; h++)
            if (At(source, h) is { } passage && !found.Exists(v => v.Passage.Id == passage.Id))
            {
                long last = h;
                for (long k = h + 1; k <= passage.LastHour; k++)
                    if (At(source, k)?.Id == passage.Id)
                        last = k;
                found.Add(new(passage, h * Hour, last * Hour));
            }
        return found;
    }

    /// <summary>Storms that have formed and reach the colony within some hours, soonest first. One already overhead arrives now.</summary>
    internal static List<WinterApproach> Within(WeatherSource source, long tick, int hours)
    {
        var found = new List<WinterApproach>();
        for (long h = Math.DivRem(tick, Hour).Quotient; h * Hour <= tick + hours * (long)Hour && source.Covers(h * Hour); h++)
            if (At(source, h) is { } passage && passage.Formed <= tick && !found.Exists(a => a.Passage.Id == passage.Id))
                found.Add(new(passage, Math.Max(tick, h * Hour)));
        return found;
    }

    /// <summary>The first storm that has formed but not touched the colony yet, or null when none comes within the signs' reach.</summary>
    internal static WinterApproach? Next(WeatherSource source, long tick) => Next(source, tick, out _);

    private static WinterApproach? Next(WeatherSource source, long tick, out long formation)
    {
        formation = long.MaxValue;
        long now = Math.DivRem(tick, Hour).Quotient;
        for (long h = now + 1; h * Hour <= tick + TyphoonApproach.SignHours * Hour && source.Covers(h * Hour); h++)
        {
            if (At(source, h) is not { } passage)
                continue;
            if (passage.Formed > tick)
                formation = Math.Min(formation, passage.Formed);
            else if (!Touched(source, passage, now))
                return new(passage, h * Hour);
        }
        return null;
    }

    // A deeper storm can hide this one for a while. That does not make it a new arrival.
    private static bool Touched(WeatherSource source, WinterPassage passage, long now)
    {
        for (long h = now; h >= passage.FirstHour; h--)
            if (At(source, h)?.Id == passage.Id)
                return true;
        return false;
    }

    private static WinterPassage? At(WeatherSource source, long hour) => source.Covers(hour * Hour) ? source.BaseHour(hour * Hour).Winter : null;

    /// <summary>Looks again each interval, and when a storm forms close by.</summary>
    internal sealed class Cache(int interval)
    {
        private WeatherSource? source;
        private long from, until;
        internal WinterApproach? Value { get; private set; }

        internal bool Refresh(WeatherSource current, long tick)
        {
            if (ReferenceEquals(source, current) && tick >= from && tick < until)
                return false;
            Value = Next(current, tick, out long formation);
            (source, from, until) = (current, tick, Math.Min((tick / interval + 1) * interval, formation));
            return true;
        }
    }
}
