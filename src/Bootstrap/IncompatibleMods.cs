using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Announces mods whose own weather simulation replaces what Local Weather changes and forecasts.
/// The owner declared Atmosphere Overhaul incompatible on 16 December 2026: it runs its own wind and rain.
/// </summary>
internal static class IncompatibleMods
{
    internal const string AtmosphereOverhaulPrefix = "acutus.atmosphereoverhaul";

    internal static string? ActiveAtmosphereOverhaul() =>
        ModLister.AllInstalledMods.FirstOrDefault(m => m.Active &&
            m.PackageIdNonUnique.StartsWith(AtmosphereOverhaulPrefix, StringComparison.OrdinalIgnoreCase))?.Name;

    private static bool announced;

    // The notice shown this launch, for tests.
    internal static Dialog_MessageBox? Notice { get; private set; }

    // The main menu builds a new window stack after mods load, so the notice waits for it. Once per launch.
    internal static void Install(Harmony harmony) =>
        harmony.Patch(AccessTools.Method(typeof(MainMenuDrawer), nameof(MainMenuDrawer.Init)),
            postfix: new HarmonyMethod(typeof(IncompatibleMods), nameof(Announce)));

    private static void Announce()
    {
        if (announced || ActiveAtmosphereOverhaul() is not { } name)
            return;
        announced = true;
        Log.Warning($"[Planetsmith Local Weather] Not compatible with {name}. It runs its own wind and rain, so Local Weather's rain odds, forecast and season notices will not match its weather.");
        Notice = new Dialog_MessageBox("LocalWeather_IncompatibleAtmosphereOverhaul".Translate(name),
            title: "LocalWeather_IncompatibleTitle".Translate());
        Find.WindowStack.Add(Notice);
    }
}
