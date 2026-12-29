// SPDX-License-Identifier: GPL-3.0-or-later

using System.Collections.Generic;

namespace PlanetsmithLocalWeather;

/// <summary>One opportunity per track at a colony. Absolute hours keep gaps and New Year in the same window.</summary>
internal sealed class TyphoonRain
{
    private const int Window = 6;
    private const float Threshold = 3;
    private readonly Queue<(long Hour, float Units)> wet = new(Window);
    private long last = long.MinValue;
    private float total;
    private bool spent;

    internal static float Units(float mm) => mm >= 24 ? 1.5f : mm >= 12 ? 1f : mm >= 6 ? .5f : 0;

    internal bool Record(long hour, float mm)
    {
        if (spent || hour <= last)
            return false;
        last = hour;
        while (wet.Count > 0 && wet.Peek().Hour <= hour - Window)
            total -= wet.Dequeue().Units;
        float units = Units(mm);
        if (units == 0)
            return false;
        wet.Enqueue((hour, units));
        total += units;
        spent = total >= Threshold;
        return spent;
    }

    // Reconstruct a passage already in progress on load. A past opportunity stays spent, even if its roll failed.
    // Overrides before loading are not in the generated weather history.
    internal void Restore(WeatherSource source, TyphoonPassage passage, long currentHour)
    {
        for (long hour = passage.FirstHour; hour < currentHour && !spent; hour++)
        {
            long tick = (hour + 1) * WeatherSource.TicksPerHour - 1;
            if (!source.Covers(tick))
                continue;
            WeatherMoment m = source.HourAt(tick);
            if (m.Passage?.Id == passage.Id && m.Falling == FallingKind.Rain && m.StormRain)
                Record(hour, m.Mm);
        }
    }
}
