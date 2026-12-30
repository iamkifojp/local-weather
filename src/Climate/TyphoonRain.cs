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
        if (hour <= last)
            return false;
        last = hour;
        while (wet.Count > 0 && wet.Peek().Hour <= hour - Window)
            total -= wet.Dequeue().Units;
        float units = Units(mm);
        if (units == 0)
            return false;
        wet.Enqueue((hour, units));
        total += units;
        // Keep the six hours current even after this storm has used its chance.
        if (spent || total < Threshold)
            return false;
        spent = true;
        return true;
    }

    // Six hourly bands, oldest first, in half units. Zeroes include suppressed rain.
    internal string Save(ulong id, long end)
    {
        char[] bands = new string('0', Window).ToCharArray();
        foreach (var (hour, units) in wet)
            bands[Window - 1 - (int)(last - hour)] = (char)('0' + (int)(units * 2));
        return System.FormattableString.Invariant($"{id}:{end}:{last}:{(spent ? 1 : 0)}:{new string(bands)}");
    }

    internal static bool TryLoad(string record, out (ulong Id, long End, TyphoonRain Rain) entry)
    {
        entry = default;
        string[] parts = record.Split(':');
        if (parts.Length != 5 || !ulong.TryParse(parts[0], out ulong id) ||
            !long.TryParse(parts[1], out long end) || !long.TryParse(parts[2], out long hour) ||
            hour < 0 || hour > end / WeatherSource.TicksPerHour ||
            parts[3] is not ("0" or "1") || parts[4].Length != Window)
            return false;

        TyphoonRain rain = new() { last = hour, spent = parts[3] == "1" };
        for (int i = 0; i < Window; i++)
        {
            int band = parts[4][i] - '0';
            if (band is < 0 or > 3) return false;
            if (band == 0) continue;
            rain.wet.Enqueue((hour - Window + 1 + i, band * .5f));
            rain.total += band * .5f;
        }
        entry = (id, end, rain);
        return true;
    }

    // Reconstruct a passage already in progress on load. A past opportunity stays spent, even if its roll failed.
    // Only used on first contact when there is no saved window.
    internal void Restore(WeatherSource source, TyphoonPassage passage, long currentHour)
    {
        for (long hour = passage.FirstHour; hour < currentHour && !spent; hour++)
        {
            long tick = (hour + 1) * WeatherSource.TicksPerHour - 1;
            if (!source.Covers(tick))
                continue;
            WeatherMoment m = source.HourAt(tick);
            if (m.RainPassage?.Id == passage.Id && m.Falling == FallingKind.Rain)
                Record(hour, m.Mm);
        }
    }
}
