// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>Plain words for a site's new weather.</summary>
internal static class SiteWords
{
    private static string L(string key) => ("LocalWeather_" + key).Translate();

    /// <summary>Title and caption for the wetter and drier halves, or null when there are none.</summary>
    internal static (string Wet, string Dry)? Seasons(PlanetTile tile, SiteClimate site)
    {
        if (site.WetStart is not { } start)
            return null;
        var at = Find.WorldGrid.LongLatOf(tile);
        if (Quadrum.Aprimay.GetSeason(at) is Season.PermanentSummer or Season.PermanentWinter)
        {
            // Quarters of the year mean nothing to a place without seasons, so name the middle of the wet half.
            Quadrum middle = QuadrumUtility.QuadrumsInChronologicalOrder[(start + 3) % 12 / 3];
            return (L("SiteWetSeason"), "LocalWeather_SiteWettest".Translate(middle.Label()));
        }
        // The warm half of the year starts a quarter after midwinter.
        int warm = ((int)Season.Winter.GetMiddleTwelfth(at.y) + 3) % 12;
        return ((start - warm + 12) % 12) switch
        {
            11 or 0 or 1 => (L("PanelWetSummer"), L("PanelDryWinter")),
            2 or 3 or 4 => (L("SiteWetAutumn"), L("SiteDrySpring")),
            5 or 6 or 7 => (L("SiteWetWinter"), L("SiteDrySummer")),
            _ => (L("SiteWetSpring"), L("SiteDryAutumn")),
        };
    }

    internal static string Days(double days) => days < .75 ? L("SiteNotYearly") :
        days < 1.5 ? L("SiteOneDay") : "LocalWeather_SiteDays".Translate(Whole(days));

    internal static string When(PlanetTile tile, in DaysAYear kind)
    {
        if (kind.AllYear)
            return L("SiteAnyTime");
        Quadrum peak = QuadrumUtility.QuadrumsInChronologicalOrder[kind.Peak];
        return "LocalWeather_SiteMostly".Translate(peak.Label(), peak.GetSeason(Find.WorldGrid.LongLatOf(tile)).Label());
    }

    internal static string Typhoons(double aYear) => aYear >= 1.5 ? "LocalWeather_SiteTyphoons".Translate(Whole(aYear)) :
        L(aYear >= .75 ? "SiteOneTyphoon" : aYear >= .3 ? "SiteFewTyphoons" : "PanelTyphoonRare");

    internal static string Gales(double aYear) => aYear >= 1.5 ? "LocalWeather_SiteGales".Translate(Whole(aYear)) :
        aYear >= .75 ? L("SiteGalesMostYears") : aYear > 0 ? "LocalWeather_SiteGalesEvery".Translate(Whole(1 / aYear)) : L("SiteGalesNone");

    private static string Whole(double value) => ((int)Math.Round(value, MidpointRounding.AwayFromZero)).ToString();
}
