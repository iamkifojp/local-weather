// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using HarmonyLib;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Scales the game's day–night temperature offset for a tile. Monthly averages, the growing period and
/// caravans away from a map use seasonal temperatures only, so they never reach this method.
/// </summary>
internal static class TemperatureSwingPatch
{
    /// <summary>False if the game's method could not be patched, or if the patch failed while running.</summary>
    internal static bool IsActive { get; private set; }

    internal static void Install(Harmony harmony)
    {
        try
        {
            var target = AccessTools.DeclaredMethod(typeof(GenTemperature), "OffsetFromSunCycle", [typeof(int), typeof(PlanetTile)]);
            if (target is not { IsStatic: true } || target.ReturnType != typeof(float))
                throw new MissingMethodException(typeof(GenTemperature).FullName, "OffsetFromSunCycle");

            harmony.Patch(target, postfix: new HarmonyMethod(typeof(TemperatureSwingPatch), nameof(ScaleOffset)));
            IsActive = true;
        }
        catch (Exception exception)
        {
            Disable(exception);
        }
    }

    private static void ScaleOffset(PlanetTile __1, ref float __result)
    {
        if (!IsActive || LocalWeatherMod.Settings is not { SwingActive: true })
            return;

        try
        {
            __result *= TemperatureSwing.TileFactor(__1, out _);
        }
        catch (Exception exception)
        {
            // Outdoor temperature is read all the time, so an error here must not repeat.
            Disable(exception);
        }
    }

    private static void Disable(Exception exception)
    {
        IsActive = false;
        Log.Warning($"[Local Weather] Day and night temperature changes are off for this session. The game's normal swing applies. {exception}");
    }
}
