// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Appends Local Weather's tooltip to the HUD weather label on hover without altering its
/// layout, size, or text.
/// </summary>
internal static class LiveWeatherReadoutPatch
{
    internal static bool IsActive { get; private set; }

    internal static void Install(Harmony harmony)
    {
        try
        {
            var target = AccessTools.DeclaredMethod(typeof(WeatherManager), "DoWeatherGUI", [typeof(Rect)]);
            if (target is not { IsStatic: false } || target.ReturnType != typeof(void))
                throw new MissingMethodException(typeof(WeatherManager).FullName, "DoWeatherGUI");
            var mapField = AccessTools.DeclaredField(typeof(WeatherManager), "map");
            if (mapField is not { IsStatic: false } || mapField.FieldType != typeof(Map))
                throw new MissingFieldException(typeof(WeatherManager).FullName, "map");

            harmony.Patch(target, postfix: new HarmonyMethod(typeof(LiveWeatherReadoutPatch), nameof(AppendTooltip)));
            IsActive = true;
        }
        catch (Exception exception)
        {
            Disable(exception);
        }
    }

    private static void AppendTooltip(WeatherManager __instance, Rect __0)
    {
        if (!IsActive || Event.current?.type != EventType.Repaint ||
            (!Mouse.IsOver(__0) && !DebugViewSettings.drawTooltipEdges))
            return;

        if (LocalWeatherMod.Settings is not { } settings ||
            (!settings.ShowWeatherPreview && !(Prefs.DevMode && settings.Diagnostics)))
            return;

        try
        {
            string? tip = LiveWeatherReadout.BuildTooltip(__instance.map);
            if (!string.IsNullOrEmpty(tip))
                TooltipHandler.TipRegion(__0, new TipSignal(tip, 0x4C570106));
        }
        catch (Exception exception)
        {
            Disable(exception);
        }
    }

    private static void Disable(Exception exception)
    {
        IsActive = false;
        Log.Warning($"[Local Weather] Live weather readout is unavailable. {exception.Message}");
    }
}
