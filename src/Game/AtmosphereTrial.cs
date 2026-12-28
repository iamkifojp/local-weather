// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using LudeonTK;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// The developer trial colony. It replays the exported weather at one tile and is never saved, so a loaded game starts
/// with it off.
/// </summary>
internal static class AtmosphereTrial
{
    private const int Tile = 314338;

    // The three development planets share a seed. Check geography as well.
    private static System.WeakReference<World>? enabledWorld;
    private static PlanetTile enabledTile = PlanetTile.Invalid;
    private static TrialReplay? replay;

    /// <summary>The export has rain or snow now, and a rule of the game is keeping it away.</summary>
    internal static bool Held => AtmosphereAuthority.IsHeld(Find.CurrentMap);
    /// <summary>The game or an event is choosing the weather for now.</summary>
    internal static bool Yielding => AtmosphereAuthority.IsYielding(Find.CurrentMap);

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
            Log.Message("[Local Weather] Trial requires the Beijing twin on 11-dev-earth30, its climate fields and the Pickle/Trial files.");
    }

    internal static bool IsEnabled
    {
        get
        {
            if (enabledWorld == null)
                return false;
            if (Prefs.DevMode && enabledWorld.TryGetTarget(out var world) && ReferenceEquals(world, Find.World))
                return true;
            if (UnityData.IsInMainThread)
                Disable();
            return false;
        }
    }

    internal static void Disable()
    {
        enabledWorld = null;
        enabledTile = PlanetTile.Invalid;
        AtmosphereTrialHud.ResetDrag();
        if (!LiveAtmosphere.Active)
        {
            AtmosphereAuthority.Clear();
            AtmospherePatches.Remove();
        }
    }

    internal static void Fail(Exception exception)
    {
        Disable();
        Log.Warning($"[Local Weather] Atmosphere trial stopped. The normal weather applies. {exception}");
    }

    internal static bool Controls(PlanetTile tile, [NotNullWhen(true)] out TrialReplay? source)
    {
        source = replay;
        return source != null && tile == enabledTile && tile.Valid && IsEnabled;
    }

    internal static bool Controls(Map? map, [NotNullWhen(true)] out TrialReplay? source)
    {
        source = null;
        return map is { Disposed: false, IsPocketMap: false } && Controls(map.Tile, out source);
    }

    internal static bool TryEnable(PlanetTile tile, out WorldInput input)
    {
        Disable();
        input = default;
        if (!Prefs.DevMode || LiveAtmosphere.Active || !TrySite(tile, out input))
            return false;

        try
        {
            replay ??= TrialReplay.Load(Path.Combine(
                LoadedModManager.GetMod<LocalWeatherMod>().Content.RootDir, "Pickle", "Trial"));
            AtmospherePatches.Install();
        }
        catch (Exception exception)
        {
            Fail(exception);
            return false;
        }
        enabledTile = tile;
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
        if (tile.tileId != Tile || !PlanetsmithWorldInput.TryRead(tile, out var site) ||
            site.Seed != -1401110502 || !site.IsLand || site.Biome != "Desert" ||
            Math.Abs(site.LongitudeDeg - 27.567f) > .001f || Math.Abs(site.LatitudeDeg - 40.111f) > .001f ||
            Math.Abs(site.AnnualRainfallMm - 526.383f) > .51f)
            return false;

        input = site;
        return true;
    }
}
