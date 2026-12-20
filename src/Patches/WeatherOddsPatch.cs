// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using HarmonyLib;
using RimWorld;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Scales the odds the game has already worked out for a weather. Its eligibility rules run first, so a
/// weather it ruled out stays ruled out. Forced weather never reaches this method.
/// </summary>
internal static class WeatherOddsPatch
{
    /// <summary>False if the game's method could not be patched, or if the patch failed while running.</summary>
    internal static bool IsActive { get; private set; }

    internal static void Install(Harmony harmony)
    {
        try
        {
            var target = AccessTools.DeclaredMethod(typeof(WeatherDecider), "CurrentWeatherCommonality", [typeof(WeatherDef)]);
            if (target is not { IsStatic: false } || target.ReturnType != typeof(float))
                throw new MissingMethodException(typeof(WeatherDecider).FullName, "CurrentWeatherCommonality");
            var mapField = AccessTools.DeclaredField(typeof(WeatherDecider), "map");
            if (mapField is not { IsStatic: false } || mapField.FieldType != typeof(Map))
                throw new MissingFieldException(typeof(WeatherDecider).FullName, "map");

            harmony.Patch(target, postfix: new HarmonyMethod(typeof(WeatherOddsPatch), nameof(AdjustOdds)));
            IsActive = true;
        }
        catch (Exception exception)
        {
            Disable(exception);
        }
    }

    private static void AdjustOdds(WeatherDef __0, Map ___map, ref float __result)
    {
        if (!IsActive || !(__result > 0f) || LocalWeatherMod.Settings is { RainActive: false, FogActive: false })
            return;

        try
        {
            if (WeatherOdds.TryGetModifiers(___map, __0, out WeatherModifiers modifiers))
                __result = WeatherTendency.Apply(__result, modifiers.WeatherFactor);
        }
        catch (Exception exception)
        {
            // Most likely a Planetsmith update changed something we read. Without this, the game could
            // never pick new weather and would log an error every tick.
            Disable(exception);
        }
    }

    private static void Disable(Exception exception)
    {
        IsActive = false;
        Log.Warning($"[Local Weather] Weather changes are off for this session. The game's normal weather odds apply. {exception}");
    }
}
