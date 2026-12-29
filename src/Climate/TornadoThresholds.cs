// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather;

/// <summary>Two fixed draws for one track at one colony. Stronger wind can unlock a draw only once.</summary>
internal sealed class TornadoThresholds(double first, double second)
{
    internal const int Interval = 25;
    private const int Hour = WeatherSource.TicksPerHour;
    internal long FirstTick { get; private set; } = -1;
    internal bool FirstFormed;
    private bool spent;

    internal static double Chance(float ms, bool followUp) => ms switch
    {
        < 33 => 0,
        < 43 => followUp ? (ms - 33) * .005 : .02 + (ms - 33) * .003,
        < 50 => .05 + (ms - 43) / 7d * .05,
        < 59 => .10 + (ms - 50) / 9d * .10,
        < 70 => .20 + (ms - 59) / 11d * .10,
        >= 70 => .30,
        _ => 0
    };

    internal int Advance(long tick, in WeatherMoment wind)
    {
        if (spent || wind.EyeClear > 0 || !wind.InTyphoon) return 0;
        if (FirstTick < 0)
        {
            if (first >= Chance(wind.LocalMs, false)) return 0;
            FirstTick = tick;
            return 1;
        }
        if (tick <= FirstTick || second >= Chance(wind.LocalMs, true)) return 0;
        spent = true;
        return FirstFormed ? 2 : 0;
    }

    // Replay opportunities only. The game's letter history supplies evidence of an actual first spawn.
    internal void Restore(WeatherSource source, TyphoonPassage passage, long now)
    {
        if (first >= .30) return;
        for (long start = passage.FirstHour * Hour; start < now && !spent; start += Hour)
        {
            if (!source.Covers(start) || source.BaseHour(start).Passage?.Id != passage.Id) continue;
            long end = Math.Min(start + Hour, now);
            for (long at = start; at < end && !spent; at += Interval)
                Advance(at, source.At(at));
        }
    }

    internal static bool Squall(in WeatherMoment m) =>
        StormLooks.Of(m, m.Falling, StormPlace.Usual, 20, false, false).Type == StormType.Squall;

    // A contiguous run of squall hours has one opportunity, an hour into the run.
    internal static bool SupercellTime(WeatherSource source, long now) =>
        now % Hour == 0 && source.Covers(now - Hour) && Squall(source.BaseHour(now - Hour)) &&
        (!source.Covers(now - 2 * Hour) || !Squall(source.BaseHour(now - 2 * Hour)));
}
