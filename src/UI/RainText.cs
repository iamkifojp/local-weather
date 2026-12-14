using System;
using System.Text;
using RimWorld;
using Verse;

namespace PlanetsmithLocalWeather;

internal static class RainText
{
    private static int Percent(double share) => (int)Math.Round(100 * share, MidpointRounding.AwayFromZero);

    private static double? Half(RainYear year, int start) =>
        (year.Local[start].TypicalRain + year.Local[start + 1].TypicalRain) / 2;

    internal static string Tooltip(RainYear year)
    {
        double? annual = (Half(year, 0) + Half(year, 2)) / 2;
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

    internal static string? Notice(RainYear year, bool firstHalf, bool northern, string colony)
    {
        double? current = Half(year, firstHalf ? 0 : 2);
        double? previous = Half(year, firstHalf ? 2 : 0);
        if (current is not double now || previous is not double then)
            return (firstHalf == northern ? "LocalWeather_WetStart" : "LocalWeather_DryStart").Translate(colony);

        // Allow for binary subtraction at exactly five percentage points.
        if (Math.Abs(now - then) + 1e-12 < 0.05)
            return null;
        return (now > then ? "LocalWeather_WetChange" : "LocalWeather_DryChange")
            .Translate(colony, Percent(now), Percent(then));
    }
}
