// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using HarmonyLib;
using RimWorld;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Vanilla already filters by seasonal comfort before weighting random wildlife.
/// Check current safety here so an explicitly requested kind bypasses both filters.
/// </summary>
internal static class WildAnimalTemperaturePatch
{
    internal static bool IsActive { get; private set; }

    internal static void Install(Harmony harmony)
    {
        try
        {
            var type = typeof(WildAnimalSpawner);
            var target = AccessTools.DeclaredMethod(type, "CommonalityOfAnimalNow", [typeof(PawnKindDef), typeof(IntVec3)]);
            if (target is not { IsStatic: false } || target.ReturnType != typeof(float))
                throw new MissingMethodException(type.FullName, "CommonalityOfAnimalNow");
            if (AccessTools.DeclaredField(type, "map") is not { IsStatic: false } field || field.FieldType != typeof(Map))
                throw new MissingFieldException(type.FullName, "map");

            harmony.Patch(target, postfix: new HarmonyMethod(typeof(WildAnimalTemperaturePatch), nameof(FilterWeight)));
            IsActive = true;
        }
        catch (Exception exception)
        {
            Disable(exception);
        }
    }

    private static void FilterWeight(Map ___map, PawnKindDef __0, ref float __result)
    {
        if (!IsActive || __result <= 0f || LocalWeatherMod.Settings is not
            { WildlifeTemperature: true, Preset: not WeatherPreset.ApiOnly })
            return;

        try
        {
            // Map generation can run off the main thread. Use the spawning map, never the selected map.
            if (___map is not { Disposed: false, IsPocketMap: false } || !___map.Tile.Valid ||
                ___map.Tile.Layer is not { IsRootSurface: true })
                return;

            float outdoor = ___map.mapTemperature.OutdoorTemp;
            if (!float.IsFinite(outdoor))
                return;
            FloatRange safe = GenTemperature.SafeTemperatureRange(__0.race);
            if (safe.min <= safe.max && !safe.Includes(outdoor))
                __result = 0f;
        }
        catch (Exception exception)
        {
            Disable(exception);
        }
    }

    private static void Disable(Exception exception)
    {
        IsActive = false;
        Log.Warning($"[Local Weather] Wildlife temperature filter disabled for this session. Vanilla wildlife selection applies. {exception}");
    }
}
