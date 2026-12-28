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
    internal static bool Held { get; private set; }
    /// <summary>The game or an event is choosing the weather for now.</summary>
    internal static bool Yielding { get; private set; }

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
        Held = Yielding = false;
        AtmosphereTrialHud.ResetDrag();
        if (!LiveAtmosphere.Active)
            AtmospherePatches.Remove();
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

    /// <summary>
    /// Sets this hour's weather, for live colonies too. Returns true when the game should decide instead. Its own forced weather and large
    /// fires come first, and a ban on rain turns a wet hour dry.
    /// </summary>
    internal static bool Tick(Map map, WeatherSource source, int rainAllowedAgain, ref int duration)
    {
        WeatherMoment now = source.HourAt(GenTicks.TicksAbs);
        WeatherManager manager = map.weatherManager;
        WeatherDef? planned = KnownWeather.ForStage(now.Falling switch
        {
            FallingKind.Rain => StormWeather.Rain,
            FallingKind.Snow => now.Mm < 6f ? StormWeather.SnowGentle : StormWeather.SnowHard,
            _ => StormWeather.Clear,
        });
        Yielding = planned == null || TutorSystem.TutorialMode || map.weatherDecider.ForcedWeather != null ||
            map.fireWatcher.LargeFireDangerPresent || (ModsConfig.AnomalyActive && map.gameConditionManager.BrightnessChanging);
        Held = false;
        if (Yielding)
            return true;
        // The decider's timer is saved. Keep it short so the game takes over soon after a load or switching off.
        // Never touch it while the game decides: it quarters the timer in a fire and would pick again and again.
        duration = manager.curWeatherAge + GenDate.TicksPerHour;
        if (now.Falling == FallingKind.Rain && RainBanned(map, rainAllowedAgain))
        {
            Held = true;
            planned = WeatherDefOf.Clear;
        }
        if (manager.curWeather != planned)
        {
            manager.TransitionTo(planned);
            duration = GenDate.TicksPerHour;
        }
        return false;
    }

    private static bool RainBanned(Map map, int rainAllowedAgain)
    {
        if (GenTicks.TicksGame < rainAllowedAgain)
            return true;
        List<GameCondition> conditions = map.gameConditionManager.ActiveConditions;
        for (int i = 0; i < conditions.Count; i++)
            if (conditions[i].def.preventRain)
                return true;
        return false;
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
