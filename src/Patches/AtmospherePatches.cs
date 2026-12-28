// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// The new weather's hold on the game, for live colonies and the developer trial. Every hook is added when either starts
/// and removed when it stops, so 1.1 play never runs this code. Hooks run after 1.1's own and only answer for those colonies.
/// </summary>
internal static class AtmospherePatches
{
    private static readonly Harmony harmony = new("iamkifojp.localweather");
    private static readonly List<(MethodBase Target, MethodInfo Patch)> installed = [];

    internal static bool Installed => installed.Count > 0;

    internal static void Install()
    {
        Remove();
        try
        {
            Add(AccessTools.DeclaredMethod(typeof(WeatherDecider), "WeatherDeciderTick", Type.EmptyTypes), nameof(ChooseWeather), true);
            Add(AccessTools.DeclaredMethod(typeof(GenTemperature), "OffsetFromSunCycle", [typeof(int), typeof(PlanetTile)]), nameof(SetAnomaly));
            Add(AccessTools.DeclaredMethod(AccessTools.Inner(typeof(TileTemperaturesComp), "CachedTileTemperatureData"),
                "OffsetFromDailyRandomVariation", [typeof(int)]), nameof(ClearVariation));
            Add(AccessTools.DeclaredMethod(typeof(WindManager), "BaseWindSpeedAt", [typeof(int)]), nameof(SetWind));
            Add(AccessTools.DeclaredMethod(typeof(WeatherWorker), "CurSkyTarget", [typeof(Map)]), nameof(ShadeSky));
            Add(AccessTools.DeclaredMethod(typeof(WeatherManager), "DoWeatherGUI", [typeof(Rect)]), nameof(NameOvercast), true);
            Add(AccessTools.DeclaredMethod(typeof(WeatherManager), "DrawAllWeather", Type.EmptyTypes), nameof(DrawShadows));
            Add(AccessTools.DeclaredMethod(typeof(MapInterface), "MapInterfaceOnGUI_BeforeMainTabs", Type.EmptyTypes), nameof(DrawHud));
        }
        catch
        {
            Remove();
            throw;
        }

        static void Add(MethodInfo? target, string name, bool prefix = false)
        {
            if (target == null)
                throw new MissingMethodException($"No game method for the new weather's {name} hook.");
            MethodInfo patch = AccessTools.DeclaredMethod(typeof(AtmospherePatches), name);
            HarmonyMethod hook = new(patch, Priority.Last);
            harmony.Patch(target, prefix ? hook : null, prefix ? null : hook);
            installed.Add((target, patch));
        }
    }

    internal static void Remove()
    {
        foreach (var (target, patch) in installed)
            harmony.Unpatch(target, patch);
        installed.Clear();
    }

    private static bool ChooseWeather(Map ___map, int ___ticksWhenRainAllowedAgain, ref int ___curWeatherDuration)
    {
        LiveAtmosphere.Prepare(___map);
        if (!AtmosphereColonies.Controls(___map, out WeatherSource? source))
            return true;
        try
        {
            return AtmosphereAuthority.Tick(___map, source, ___ticksWhenRainAllowedAgain, ref ___curWeatherDuration);
        }
        catch (Exception exception)
        {
            AtmosphereColonies.Fail(exception);
            return true;
        }
    }

    // The hour's change already holds day and night, air masses and rain cooling.
    private static void SetAnomaly(int __0, PlanetTile __1, ref float __result)
    {
        if (AtmosphereColonies.Controls(__1, __0, out WeatherSource? source))
            __result = source.At(__0).AnomalyC;
    }

    private static void ClearVariation(int __0, PlanetTile ___tile, ref float __result)
    {
        if (AtmosphereColonies.Controls(___tile, __0, out _))
            __result = 0f;
    }

    // The wind on the ground, after the hills and coast around the colony. Clouds keep the region's.
    // 4 m/s stands for the game's full turbine wind. Provisional until the power balance in 4F.
    private static void SetWind(int __0, Map ___map, ref float __result)
    {
        if (AtmosphereColonies.Controls(___map, out WeatherSource? source))
            __result = Mathf.Clamp(source.At(source.Covers(__0) ? __0 : GenTicks.TicksAbs).LocalMs / 4f * (.7f + .3f * __result), .04f, 2f);
    }

    /// <summary>Colours only. Glow drives crops, solar panels and moods, so it stays the game's.</summary>
    private static void ShadeSky(WeatherWorker __instance, Map map, ref SkyTarget __result)
    {
        if (!AtmosphereColonies.Controls(map, out WeatherSource? source) || AtmosphereAuthority.IsYielding(map))
            return;
        if (CloudShadows.Test is { } look)
        {
            CloudShadows.Light(look, ReferenceEquals(__instance, WeatherDefOf.Clear.Worker), ref __result);
            return;
        }
        float shade = source.At(GenTicks.TicksAbs).Shade;
        // Nights are already dark. Cloud takes away less there so the map stays readable.
        float k = Mathf.Lerp(1f, Mathf.Lerp(.85f, .70f, __result.glow), shade);
        bool clear = ReferenceEquals(__instance, WeatherDefOf.Clear.Worker);
        if (!clear)
            k = Mathf.Min(1f, k / .8f);      // the game's rain and snow skies are already this grey
        Color sky = __result.colors.sky;
        __result.colors.sky = new Color(sky.r * k, sky.g * k, sky.b * Mathf.Lerp(1f, k, .85f), sky.a);
        if (!clear)
            return;
        __result.colors.saturation *= Mathf.Lerp(1f, .72f, shade);
        Color shadow = __result.colors.shadow;
        Color soft = Color.Lerp(shadow, new Color(.97f, .97f, .97f), shade);
        __result.colors.shadow = new Color(soft.r, soft.g, soft.b, shadow.a);
    }

    private static void DrawShadows(WeatherManager __instance)
    {
        try
        {
            CloudShadows.Draw(__instance.map);
        }
        catch (Exception exception)
        {
            AtmosphereColonies.Fail(exception);
        }
    }

    /// <summary>The game has no cloudy weather. Its own label would say Clear under a grey sky.</summary>
    private static bool NameOvercast(WeatherManager __instance, Rect __0)
    {
        if (__instance.CurWeatherPerceived != WeatherDefOf.Clear || !AtmosphereColonies.Controls(__instance.map, out WeatherSource? source) ||
            AtmosphereAuthority.IsYielding(__instance.map) || source.HourAt(GenTicks.TicksAbs).Cover < .5f)
            return true;
        TextAnchor anchor = Text.Anchor;
        GameFont font = Text.Font;
        Text.Anchor = TextAnchor.MiddleRight;
        Text.Font = GameFont.Small;
        Widgets.Label(new Rect(__0.x, __0.y, __0.width - 15f, __0.height), "Cloudy");
        if (!WeatherDefOf.Clear.description.NullOrEmpty())
            TooltipHandler.TipRegion(__0, WeatherDefOf.Clear.description);
        Text.Anchor = anchor;
        Text.Font = font;
        return false;
    }

    private static void DrawHud()
    {
        // The live weather gets its own HUD in 5A.
        if (!AtmosphereTrial.Controls(Find.CurrentMap, out TrialReplay? replay) || !WorldRendererUtility.DrawingMap)
        {
            AtmosphereTrialHud.ResetDrag();
            return;
        }
        if (Find.UIRoot.screenshotMode.FiltersCurrentEvent)
            return;
        try
        {
            AtmosphereTrialHud.Draw(Find.CurrentMap, replay);
        }
        catch (Exception exception)
        {
            AtmosphereColonies.Fail(exception);
        }
    }
}
