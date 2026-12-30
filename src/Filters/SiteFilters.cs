// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Adds Local Weather's traits to the site filter mods that are active. Everything binds by name once all mods have
/// loaded: an assembly that referenced a filter mod would be rejected whenever that mod loads after this one. Each
/// adapter stands alone, so a change in one filter mod cannot affect the other or the weather.
/// </summary>
internal static class SiteFilters
{
    // Apart from the rest, because settings are also saved while mods are still loading, and any call to a class
    // runs its static constructor.
    [StaticConstructorOnStartup]
    private static class Startup
    {
        static Startup() => Install();
    }

    private static void Install()
    {
        if (ModsConfig.IsActive("kechna.rimembark")) Try("Rim Embark", RimEmbarkFilter.Install);
        if (ModsConfig.IsActive("lucius.tilefilters")) Try("Landing Tile Filter", LandingTileFilter.Install);
    }

    /// <summary>Drops results worked out under the old settings.</summary>
    internal static void SettingsChanged()
    {
        if (RimEmbarkFilter.Installed) Try("Rim Embark", RimEmbarkFilter.Refresh);
        if (LandingTileFilter.Installed) Try("Landing Tile Filter", LandingTileFilter.Refresh);
    }

    private static bool wasReady;

    /// <summary>Asked every frame. A search that began before the planet was ready left the weather out, so it starts again.</summary>
    internal static void Watch()
    {
        if (!RimEmbarkFilter.Installed && !LandingTileFilter.Installed) return;
        bool ready = TileTraits.Rules.Now.Live;
        if (ready == wasReady) return;
        wasReady = ready;
        if (ready) SettingsChanged();
    }

    private static void Try(string name, Action action)
    {
        try
        {
            action();
        }
        catch (Exception exception)
        {
            Report(name, exception);
        }
    }

    internal static void Report(string name, Exception exception) =>
        Log.WarningOnce($"[Local Weather] Weather filters for {name} are unavailable. {name} may have changed. {exception}",
            name.GetHashCode() ^ 0x4C57);

    internal static T Need<T>(T? member, string name) where T : class => member ?? throw new MissingMemberException(name);
}
