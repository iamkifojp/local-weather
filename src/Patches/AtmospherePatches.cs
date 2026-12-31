// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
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

    private static float speed1, speed2;
    private static Vector2 falls1, falls2;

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
            Add(AccessTools.DeclaredMethod(typeof(CompPowerPlantWind), nameof(CompPowerPlantWind.CompTick), Type.EmptyTypes),
                nameof(TurbineWind), transpiler: true);
            Add(AccessTools.DeclaredMethod(typeof(WeatherWorker), "CurSkyTarget", [typeof(Map)]), nameof(ShadeSky));
            Add(AccessTools.DeclaredMethod(typeof(WeatherManager), "DoWeatherGUI", [typeof(Rect)]), nameof(NameOvercast), true);
            Add(AccessTools.DeclaredMethod(typeof(WeatherManager), "DrawAllWeather", Type.EmptyTypes), nameof(DrawShadows));
            Add(AccessTools.DeclaredMethod(typeof(WeatherOverlayDualPanner), nameof(SkyOverlay.DrawOverlay), [typeof(Map)]), nameof(TurnFalling), true);
            Add(AccessTools.DeclaredMethod(typeof(WeatherOverlayDualPanner), nameof(SkyOverlay.TickOverlay), [typeof(Map), typeof(float)]), nameof(HurryFalling), true);
            Add(AccessTools.DeclaredMethod(typeof(WeatherOverlayDualPanner), nameof(SkyOverlay.TickOverlay), [typeof(Map), typeof(float)]), nameof(ResetFalling));
            Add(AccessTools.DeclaredMethod(typeof(MapInterface), "MapInterfaceOnGUI_BeforeMainTabs", Type.EmptyTypes), nameof(DrawHud));
            Add(AccessTools.DeclaredMethod(typeof(LearningReadout), nameof(LearningReadout.LearningReadoutOnGUI), Type.EmptyTypes),
                nameof(LowerLearningHelper), transpiler: true);
        }
        catch
        {
            Remove();
            throw;
        }

        static void Add(MethodInfo? target, string name, bool prefix = false, bool transpiler = false)
        {
            if (target == null)
                throw new MissingMethodException($"No game method for the new weather's {name} hook.");
            MethodInfo patch = AccessTools.DeclaredMethod(typeof(AtmospherePatches), name);
            HarmonyMethod hook = new(patch, Priority.Last);
            harmony.Patch(target, prefix ? hook : null, prefix || transpiler ? null : hook, transpiler ? hook : null);
            installed.Add((target, patch));
        }
    }

    internal static void Remove()
    {
        foreach (var (target, patch) in installed)
            harmony.Unpatch(target, patch);
        installed.Clear();
        LiveSkyHud.Reset();
    }

    private static bool ChooseWeather(Map ___map, int ___ticksWhenRainAllowedAgain, ref int ___curWeatherDuration)
    {
        LiveAtmosphere.Prepare(___map);
        if (!AtmosphereColonies.Controls(___map, out WeatherSource? source))
            return true;
        try
        {
            bool letGameDecide = AtmosphereAuthority.Tick(___map, source, ___ticksWhenRainAllowedAgain, ref ___curWeatherDuration);
            if (LiveAtmosphere.Active)
                StormStagePatch.SafeTickTornado(___map, TornadoPatch.IsActive, source);
            if (GenTicks.TicksAbs % WeatherSource.TicksPerHour == WeatherSource.TicksPerHour - 1)
                RiverFloodPatch.AfterLiveHour(___map, source);
            return letGameDecide;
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
    // At 4 m/s the base wind is one game unit before gusts.
    private static void SetWind(int __0, Map ___map, ref float __result)
    {
        if (AtmosphereColonies.Controls(___map, out WeatherSource? source))
        {
            if (__0 == GenTicks.TicksAbs && LiveAtmosphere.Active)
                TurbineWindInput.Remember(___map, __result);
            __result = Mathf.Clamp(source.At(source.Covers(__0) ? __0 : GenTicks.TicksAbs).LocalMs / 4f * (.7f + .3f * __result), .04f, 2f);
        }
    }

    // Change only the generator's wind read. The game still handles obstructions and breakdowns.
    private static IEnumerable<CodeInstruction> TurbineWind(IEnumerable<CodeInstruction> instructions)
    {
        var getter = AccessTools.PropertyGetter(typeof(WindManager), nameof(WindManager.WindSpeed))
            ?? throw new MissingMethodException(typeof(WindManager).FullName, $"get_{nameof(WindManager.WindSpeed)}");
        var adjust = AccessTools.Method(typeof(TurbineWindInput), nameof(TurbineWindInput.For))
            ?? throw new MissingMethodException(typeof(TurbineWindInput).FullName, nameof(TurbineWindInput.For));
        int matched = 0;
        foreach (var instruction in instructions)
        {
            yield return instruction;
            if (instruction.Calls(getter))
            {
                matched++;
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Call, adjust);
            }
        }
        if (matched == 0)
            throw new InvalidOperationException("No WindManager.WindSpeed read found in CompPowerPlantWind.CompTick.");
    }

    /// <summary>Colours only. Glow drives crops, solar panels and moods, so it stays the game's.</summary>
    private static void ShadeSky(WeatherWorker __instance, Map map, ref SkyTarget __result)
    {
        if (!AtmosphereColonies.Controls(map, out WeatherSource? source) || AtmosphereAuthority.IsYielding(map))
            return;
        bool clear = ReferenceEquals(__instance, WeatherDefOf.Clear.Worker);
        if (CloudShadows.Test is { } look)
        {
            CloudShadows.Light(look.Even, look.Flat, clear, ref __result);
            return;
        }
        SkyChange sky = source.SkyAt(GenTicks.TicksAbs);
        CloudShadows.Light(CloudShadows.Under(map, sky.Even), sky.Flat, clear, ref __result);
    }

    private static int drawnFrame = -1;

    private static void DrawShadows(WeatherManager __instance)
    {
        // Weather Reimagined stops the game's own call and makes another, and both reach this. Twice over, shadows are too dark and streaks too fast.
        if (drawnFrame == Time.frameCount)
            return;
        drawnFrame = Time.frameCount;
        try
        {
            CloudShadows.Draw(__instance.map);
            WindStreaks.Draw(__instance.map);
        }
        catch (Exception exception)
        {
            AtmosphereColonies.Fail(exception);
        }
    }

    private static bool TurnFalling(WeatherOverlayDualPanner __instance, Map __0, Vector2 ___worldPanDir1)
    {
        try
        {
            return FallingWind.Draw(__instance, __0, ___worldPanDir1);
        }
        catch (Exception exception)
        {
            AtmosphereColonies.Fail(exception);
            return true;
        }
    }

    // The game's own tick does the moving. Its speeds and directions are changed for that tick only.
    private static bool HurryFalling(WeatherOverlayDualPanner __instance, Map __0, ref float ___worldOverlayPanSpeed1, ref float ___worldOverlayPanSpeed2,
        ref Vector2 ___worldPanDir1, ref Vector2 ___worldPanDir2)
    {
        (speed1, speed2, falls1, falls2) = (___worldOverlayPanSpeed1, ___worldOverlayPanSpeed2, ___worldPanDir1, ___worldPanDir2);
        if (FallingWind.Speed(__instance, __0) is not { } speed)
            return false;
        ___worldOverlayPanSpeed1 *= speed;
        ___worldOverlayPanSpeed2 *= speed;
        FallingWind.Along(__instance, ref ___worldPanDir1, ref ___worldPanDir2);
        return true;
    }

    private static void ResetFalling(ref float ___worldOverlayPanSpeed1, ref float ___worldOverlayPanSpeed2, ref Vector2 ___worldPanDir1, ref Vector2 ___worldPanDir2) =>
        (___worldOverlayPanSpeed1, ___worldOverlayPanSpeed2, ___worldPanDir1, ___worldPanDir2) = (speed1, speed2, falls1, falls2);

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
        Widgets.Label(new Rect(__0.x, __0.y, __0.width - 15f, __0.height), "LocalWeather_Cloudy".Translate());
        if (!WeatherDefOf.Clear.description.NullOrEmpty())
            TooltipHandler.TipRegion(__0, WeatherDefOf.Clear.description);
        Text.Anchor = anchor;
        Text.Font = font;
        return false;
    }

    /// <summary>
    /// The Learning Helper's window is 200 wide and starts 8 from the top. Only that top edge changes, and only while our panel
    /// is above it. Without a match the two overlap, which is no reason to stop the weather.
    /// </summary>
    private static IEnumerable<CodeInstruction> LowerLearningHelper(IEnumerable<CodeInstruction> instructions)
    {
        List<CodeInstruction> code = [.. instructions];
        int top = code.FindIndex(i => i.LoadsConstant(8f));
        while (top >= 0 && !(top + 1 < code.Count && code[top + 1].LoadsConstant(200f)))
            top = code.FindIndex(top + 1, i => i.LoadsConstant(8f));
        if (top < 0)
            Log.Warning("[Local Weather] The Learning Helper has changed, so it may overlap the sky panel. Drag the panel to move it.");
        else
            code.Insert(top + 1, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(LiveSkyHud), nameof(LiveSkyHud.LearningTop))));
        return code;
    }

    private static void DrawHud()
    {
        if (LiveAtmosphere.Active && WorldRendererUtility.DrawingMap && !Find.UIRoot.screenshotMode.FiltersCurrentEvent)
            TurbinePlacement.Draw();
        LiveSkyHud.OnGUI(Find.CurrentMap);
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
