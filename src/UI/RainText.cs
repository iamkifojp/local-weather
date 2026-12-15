using System;
using System.Text;
using RimWorld;
using Verse;

namespace PlanetsmithLocalWeather;

internal static class RainText
{
    internal static int Percent(double share) => (int)Math.Round(100 * share, MidpointRounding.AwayFromZero);

    private static double? QuadrumPair(RainYear year, int start) =>
        (year.Local[start].TypicalRain + year.Local[start + 1].TypicalRain) / 2;

    internal static double? Annual(RainYear year) => (QuadrumPair(year, 0) + QuadrumPair(year, 2)) / 2;

    internal static string Quarter(RainYear year, int i)
    {
        if (year.Local[i].TypicalRain is not double share)
            return "LocalWeather_UncertainRain".Translate();
        string time = "LocalWeather_RainTime".Translate(Percent(share),
            (share * GenDate.DaysPerQuadrum).ToString("F1"));
        if (Annual(year) is not double annual) return time;
        int difference = Percent(share) - Percent(annual);
        return time + " " + (difference > 0 ? "LocalWeather_Wetter" :
            difference < 0 ? "LocalWeather_Drier" : "LocalWeather_Average").Translate();
    }

    internal static string Tooltip(RainYear year)
    {
        StringBuilder text = new("LocalWeather_TypicalRain".Translate().ToString());
        if (Annual(year) is double annual)
            text.Append(" ").Append("LocalWeather_AnnualRain".Translate(Percent(annual)).ToString());
        for (int i = 0; i < 4; i++)
            text.Append('\n').Append(QuadrumUtility.QuadrumsInChronologicalOrder[i].Label()).Append("  ").Append(Quarter(year, i));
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

    internal static double? Half(RainYear year, int start)
    {
        double? sum = 0;
        for (int i = 0; i < 6; i++)
            sum += year.LocalTwelfths[(start + i) % 12].TypicalRain;
        return sum / 6;
    }

    internal static bool Distinct(double wet, double dry) => wet - dry + 1e-12 >= 0.05;

    internal static string? Notice(RainYear year, int start, bool wet, string colony)
    {
        if (year.SeasonalRainDisabled) return null;
        double? current = Half(year, start);
        double? previous = Half(year, start + 6);
        if (current is not double now || previous is not double then)
            return (wet ? "LocalWeather_WetStart" : "LocalWeather_DryStart").Translate(colony);

        // Never announce a direction opposite the live modifier. Allow for
        // binary subtraction at exactly five percentage points.
        if (!(wet ? Distinct(now, then) : Distinct(then, now)))
            return null;
        return (wet ? "LocalWeather_WetChange" : "LocalWeather_DryChange")
            .Translate(colony, Percent(now), Percent(then));
    }
}
