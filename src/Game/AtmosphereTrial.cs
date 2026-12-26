// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using LudeonTK;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithLocalWeather;

internal static class AtmosphereTrial
{
    // The three development planets share a seed. Check geography as well.
    private static System.WeakReference<World>? enabledWorld;

    [DebugAction("Local Weather", "Toggle Beijing atmosphere trial", allowedGameStates = AllowedGameStates.PlayingOnMap)]
    private static void Toggle()
    {
        if (IsEnabled)
        {
            Disable();
            Log.Message("[Local Weather] Atmosphere trial off.");
        }
        else if (TryEnable(Find.CurrentMap.Tile, out var input))
            Log.Message($"[Local Weather] Atmosphere trial on. {input}");
        else
            Log.Message("[Local Weather] Trial requires the Beijing twin on 11-dev-earth30 with climate fields.");
    }

    private static bool IsEnabled => Prefs.DevMode && enabledWorld != null &&
        enabledWorld.TryGetTarget(out var world) && ReferenceEquals(world, Find.World);

    internal static void Disable() => enabledWorld = null;

    internal static bool TryEnable(PlanetTile tile, out WorldInput input)
    {
        Disable();
        input = default;
        if (!Prefs.DevMode || !TrySite(tile, out input))
            return false;

        enabledWorld = new(Find.World);
        return true;
    }

    internal static bool TryRead(PlanetTile tile, out WorldInput input)
    {
        input = default;
        return IsEnabled && TrySite(tile, out input);
    }

    private static bool TrySite(PlanetTile tile, out WorldInput input)
    {
        input = default;
        if (tile.tileId != 314338 || !PlanetsmithWorldInput.TryRead(tile, out var site) ||
            site.Seed != -1401110502 || !site.IsLand || site.Biome != "Desert" ||
            Math.Abs(site.LongitudeDeg - 27.567f) > .001f || Math.Abs(site.LatitudeDeg - 40.111f) > .001f ||
            Math.Abs(site.AnnualRainfallMm - 526.383f) > .51f)
            return false;

        input = site;
        return true;
    }
}
