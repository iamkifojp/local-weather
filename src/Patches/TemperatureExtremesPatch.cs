// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Scales the game's random day-to-day temperature variation for a tile, and each temperature incident's own offset
/// on the map it affects. Seasonal averages, the growing period, the sky, animals, letters and how long an incident
/// lasts stay the game's. The incident's ramps are scaled with it, so a reload partway through changes nothing.
/// </summary>
internal static class TemperatureExtremesPatch
{
    /// <summary>False if the game's method could not be patched, or if the patch failed while running.</summary>
    internal static bool VariationActive { get; private set; }
    internal static bool IncidentsActive { get; private set; }

    internal static void Install(Harmony harmony)
    {
        try
        {
            // The inner method, so forecasts for a time, landing estimates and the live temperature all agree.
            Type? data = AccessTools.Inner(typeof(TileTemperaturesComp), "CachedTileTemperatureData");
            MethodInfo? variation = data == null ? null
                : AccessTools.DeclaredMethod(data, "OffsetFromDailyRandomVariation", [typeof(int)]);
            if (variation is not { IsStatic: false } || variation.ReturnType != typeof(float))
                throw new MissingMethodException("CachedTileTemperatureData", "OffsetFromDailyRandomVariation");
            if (AccessTools.DeclaredField(data, "tile") is not { IsStatic: false } tile || tile.FieldType != typeof(PlanetTile))
                throw new MissingFieldException("CachedTileTemperatureData", "tile");
            harmony.Patch(variation, postfix: new HarmonyMethod(typeof(TemperatureExtremesPatch), nameof(ScaleVariation)));
            VariationActive = true;
        }
        catch (Exception exception)
        {
            DisableVariation(exception);
        }

        try
        {
            foreach (Type type in (Type[])[typeof(GameCondition_HeatWave), typeof(GameCondition_ColdSnap), typeof(GameCondition_VolcanicWinter)])
            {
                MethodInfo? offset = AccessTools.DeclaredMethod(type, nameof(GameCondition.TemperatureOffset), Type.EmptyTypes);
                if (offset is not { IsStatic: false } || offset.ReturnType != typeof(float))
                    throw new MissingMethodException(type.FullName, nameof(GameCondition.TemperatureOffset));
                harmony.Patch(offset, postfix: new HarmonyMethod(typeof(TemperatureExtremesPatch), nameof(ScaleIncident)));
            }
            IncidentsActive = true;
        }
        catch (Exception exception)
        {
            DisableIncidents(exception);
        }
    }

    private static void ScaleVariation(PlanetTile ___tile, ref float __result)
    {
        if (!VariationActive)
            return;
        try
        {
            __result *= TemperatureExtremes.VariationFor(___tile);
        }
        catch (Exception exception)
        {
            DisableVariation(exception);
        }
    }

    private static void ScaleIncident(GameCondition __instance, ref float __result)
    {
        if (!IncidentsActive || __result == 0f || !TemperatureExtremes.IsIncident(__instance.def) || !TemperatureExtremes.IncidentsEnabled)
            return;
        try
        {
            // A world-wide condition has no map of its own and keeps the game's offset.
            __result *= TemperatureExtremes.IncidentFor(__instance.gameConditionManager?.ownerMap);
        }
        catch (Exception exception)
        {
            DisableIncidents(exception);
        }
    }

    private static void DisableVariation(Exception exception)
    {
        VariationActive = false;
        Log.Warning($"[Local Weather] Day-to-day temperatures follow the game's own range for this session. {exception}");
    }

    private static void DisableIncidents(Exception exception)
    {
        IncidentsActive = false;
        Log.Warning($"[Local Weather] Heat waves, cold snaps and volcanic winters keep the game's own strength for this session. {exception}");
    }
}
