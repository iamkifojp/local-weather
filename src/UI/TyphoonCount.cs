// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// How many typhoons a planet has in an average year with the settings on screen, counted in the background. It gives away
/// nothing about where or when they come. Main thread only.
/// </summary>
internal static class TyphoonCount
{
    // The report stays the same object when the settings change, and keeps no planet in memory.
    private static PlanetReport? planet;
    private static readonly Dictionary<TyphoonDial, double> known = [];
    private static Task<double>? work;
    private static (PlanetReport? Planet, TyphoonDial Dial) working;

    /// <summary>One sentence for the settings, or null without a planet.</summary>
    internal static string? Line(AtmosphereWorld? world, TyphoonDial dial)
    {
        if (world?.Report is not { } report)
            return null;
        if (!ReferenceEquals(planet, report))
        {
            planet = report;
            known.Clear();
        }
        if (work is { IsCompleted: true } done)
        {
            work = null;
            if (done.IsFaulted)
                Log.Warning($"[Local Weather] Typhoons could not be counted for the settings. {done.Exception}");
            if (ReferenceEquals(working.Planet, report))
                known[working.Dial] = done.IsFaulted ? double.NaN : done.Result;
        }
        if (known.TryGetValue(dial, out double count))
            return double.IsNaN(count) ? null : Words(count);
        if (work == null)
        {
            working = (report, dial);
            work = Task.Run(() => world.TyphoonsAYear(dial));
        }
        return "LocalWeather_TyphoonsCounting".Translate();
    }

    private static string Words(double count) =>
        count == 0 ? "LocalWeather_TyphoonsNone".Translate() :
        count < .75 ? "LocalWeather_TyphoonsFew".Translate() :
        count < 1.5 ? "LocalWeather_TyphoonsOne".Translate() :
        "LocalWeather_TyphoonsMany".Translate(Math.Round(count).ToString("N0"));
}
