// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Announces mods whose own weather rules replace or stack on what Local Weather changes and forecasts.
/// The owner declared the first three incompatible on 16 December 2026 and the last two on 18 December 2026.
/// See docs/COMPATIBILITY.md.
/// </summary>
internal static class IncompatibleMods
{
    // Package ID or prefix, whether it is a prefix, and the keyed reason. Match About.xml's incompatibleWith.
    private static readonly (string Id, bool Prefix, string Reason)[] Known =
    [
        ("acutus.atmosphereoverhaul", true, "LocalWeather_IncompatibleAtmosphereOverhaul"),
        ("mlie.seasonalweather", false, "LocalWeather_IncompatibleSeasonalWeather"),
        ("hali.npsweathereffects", false, "LocalWeather_IncompatibleNpsWeatherEffects"),
        ("astryl.dynamicatmosphere", false, "LocalWeather_IncompatibleDynamicAtmosphere"),
        ("mlie.predictableweather", false, "LocalWeather_IncompatiblePredictableWeather"),
    ];

    /// <summary>Active incompatible mods in installed-mod order (not load order), as display name and reason key.</summary>
    internal static List<(string Name, string Reason)> Active()
    {
        var found = new List<(string, string)>();
        foreach (var mod in ModLister.AllInstalledMods.Where(m => m.Active))
        {
            string id = mod.PackageIdNonUnique;
            foreach (var (known, prefix, reason) in Known)
                if (prefix ? id.StartsWith(known, StringComparison.OrdinalIgnoreCase)
                           : id.Equals(known, StringComparison.OrdinalIgnoreCase))
                {
                    found.Add((mod.Name, reason));
                    break;
                }
        }
        return found;
    }

    internal static string NoticeText(List<(string Name, string Reason)> active) =>
        string.Join("\n\n", active.Select(m => (string)m.Reason.Translate(m.Name))) +
        "\n\n" + "LocalWeather_IncompatibleAdvice".Translate();

    private static bool announced;

    // The main menu builds a new window stack after mods load, so the notice waits for it. Once per launch.
    internal static void Install(Harmony harmony) =>
        harmony.Patch(AccessTools.Method(typeof(MainMenuDrawer), nameof(MainMenuDrawer.Init)),
            postfix: new HarmonyMethod(typeof(IncompatibleMods), nameof(Announce)));

    private static void Announce()
    {
        if (announced)
            return;
        var active = Active();
        if (active.Count == 0)
            return;
        announced = true;
        Log.Warning($"[Local Weather] Not compatible with {string.Join(", ", active.Select(m => m.Name))}. Their weather rules replace, stack on or delay Local Weather's weather, so its forecast and season notices will not match the weather.");
        Find.WindowStack.Add(new Dialog_MessageBox(NoticeText(active), title: "LocalWeather_IncompatibleTitle".Translate()));
    }
}
