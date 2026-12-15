using System;
using System.Text;
using RimWorld;
using Verse;

namespace PlanetsmithLocalWeather;

internal static class RainText
{
    private static int Percent(double share) => (int)Math.Round(100 * share, MidpointRounding.AwayFromZero);

    private static double? QuadrumPair(RainYear year, int start) =>
        (year.Local[start].TypicalRain + year.Local[start + 1].TypicalRain) / 2;

    internal static string Tooltip(RainYear year)
    {
        double? annual = (QuadrumPair(year, 0) + QuadrumPair(year, 2)) / 2;
        StringBuilder text = new("LocalWeather_TypicalRain".Translate().ToString());
        if (annual.HasValue)
            text.Append(" ").Append("LocalWeather_AnnualRain".Translate(Percent(annual.Value)).ToString());
        for (int i = 0; i < 4; i++)
        {
            text.Append('\n').Append(QuadrumUtility.QuadrumsInChronologicalOrder[i].Label()).Append("  ");
            if (year.Local[i].TypicalRain is not double share)
            {
                text.Append("LocalWeather_UncertainRain".Translate().ToString());
                continue;
            }
            text.Append("LocalWeather_RainTime".Translate(Percent(share),
                (share * GenDate.DaysPerQuadrum).ToString("F1")).ToString());
            if (annual.HasValue)
            {
                int difference = Percent(share) - Percent(annual.Value);
                text.Append(" ").Append((difference > 0 ? "LocalWeather_Wetter" :
                    difference < 0 ? "LocalWeather_Drier" : "LocalWeather_Average").Translate().ToString());
            }
        }
        return text.Append("\n\n").Append("LocalWeather_RainLimits".Translate().ToString()).ToString();
    }

    internal static string WithRange(string line, RainYear year)
    {
        int low = 100, high = 0;
        foreach (var quarter in year.Local)
        {
            if (quarter.TypicalRain is not double share) return line;
            int value = Percent(share);
            low = Math.Min(low, value);
            high = Math.Max(high, value);
        }
        return "LocalWeather_TerrainRain".Translate(line.TrimEnd('.'), low == high ? low.ToString() : $"{low}–{high}");
    }

    private static double? Half(RainYear year, int start)
    {
        double? sum = 0;
        for (int i = 0; i < 6; i++)
            sum += year.LocalTwelfths[(start + i) % 12].TypicalRain;
        return sum / 6;
    }

    internal static string? Notice(RainYear year, int start, bool wet, string colony)
    {
        if (year.SeasonalRainDisabled) return null;
        double? current = Half(year, start);
        double? previous = Half(year, start + 6);
        if (current is not double now || previous is not double then)
            return (wet ? "LocalWeather_WetStart" : "LocalWeather_DryStart").Translate(colony);

        // Never announce a direction opposite the live modifier. Allow for
        // binary subtraction at exactly five percentage points.
        if ((wet ? now - then : then - now) + 1e-12 < 0.05)
            return null;
        return (wet ? "LocalWeather_WetChange" : "LocalWeather_DryChange")
            .Translate(colony, Percent(now), Percent(then));
    }
}
