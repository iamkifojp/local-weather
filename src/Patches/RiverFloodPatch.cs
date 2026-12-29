// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Gives the storyteller's random river floods the region's season. Every check the game makes before this one still
/// applies, including the 40 days between floods. Does nothing while the player has it off.
/// </summary>
internal static class RiverFloodPatch
{
    /// <summary>False if the game's method could not be patched, or if it failed while running.</summary>
    internal static bool IsActive { get; private set; }

    internal static void Install(Harmony harmony)
    {
        try
        {
            MethodInfo? check = AccessTools.DeclaredMethod(typeof(IncidentWorker_SeasonalFlooding), "CanFireNowSub", [typeof(IncidentParms)]);
            if (check is not { IsStatic: false } || check.ReturnType != typeof(bool))
                throw new MissingMethodException(typeof(IncidentWorker_SeasonalFlooding).FullName, "CanFireNowSub");
            if (AccessTools.DeclaredField(typeof(IncidentWorker), "lastCheckCanRunTick") is not { IsStatic: false } field ||
                field.FieldType != typeof(int))
                throw new MissingFieldException(typeof(IncidentWorker).FullName, "lastCheckCanRunTick");
            harmony.Patch(check, prefix: new HarmonyMethod(typeof(RiverFloodPatch), nameof(UseRegionalSeason)));
            IsActive = true;
        }
        catch (Exception exception)
        {
            Disable(exception);
        }
    }

    /// <summary>Runs after the storm calendar, so a storm that began on this tick already counts.</summary>
    internal static void AfterStorms(Map map)
    {
        if (!RiverFlood.EpisodeTrialEnabled || !IsActive)
            return;
        try
        {
            RiverFlood.Tick(map);
        }
        catch (Exception exception)
        {
            Disable(exception);
        }
    }

    internal static void AfterLiveHour(Map map, WeatherSource source)
    {
        if (!IsActive || !ModsConfig.OdysseyActive || !map.IsPlayerHome || map.IsPocketMap)
            return;
        try
        {
            RiverFlood.LiveHour(map, source);
        }
        catch (Exception exception)
        {
            Disable(exception);
        }
    }

    private static bool UseRegionalSeason(IncidentParms parms, ref int ___lastCheckCanRunTick, ref bool __result)
    {
        if (!RiverFlood.SeasonTrialEnabled || !IsActive || parms.target is not Map map ||
            LocalWeatherMod.Settings is not { IsApiOnly: false })
            return true;
        try
        {
            __result = RiverFlood.CanStorytellerStart(map);
            // The game reuses one answer for every map it asks about on the same tick. Make it ask again.
            ___lastCheckCanRunTick = -1;
            return false;
        }
        catch (Exception exception)
        {
            Disable(exception);
            return true;
        }
    }

    private static void Disable(Exception exception)
    {
        IsActive = false;
        Log.Warning($"[Local Weather] River floods follow the game's own rules for this session. {exception}");
    }
}
