using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Applies dormant Task 11e storm sky colour tints, optional functional dimming, and optional
/// heavier thunder rain ambience. Patches WeatherWorker.CurSkyTarget so adjustments run before
/// GameCondition darkening (eclipse, Gray Pall), lightning flashes, and CompAffectsSky.
/// </summary>
internal static class StormSkyPatch
{
    private static WeatherOverlay_Fog? mistOverlay;
    private static int lastMistTick = -1;

    /// <summary>False if the game's methods could not be patched, or if the patch failed while running.</summary>
    internal static bool IsActive { get; private set; }

    internal static void Install(Harmony harmony)
    {
        try
        {
            MethodInfo? skyTarget = AccessTools.DeclaredMethod(typeof(WeatherWorker), "CurSkyTarget", [typeof(Map)]);
            if (skyTarget is not { IsStatic: false } || skyTarget.ReturnType != typeof(SkyTarget))
                throw new MissingMethodException(typeof(WeatherWorker).FullName, "CurSkyTarget");

            MethodInfo? ambientVol = AccessTools.DeclaredMethod(typeof(WeatherManager), "VolumeOfAmbientSound", [typeof(SoundDef)]);
            if (ambientVol is not { IsStatic: false } || ambientVol.ReturnType != typeof(float))
                throw new MissingMethodException(typeof(WeatherManager).FullName, "VolumeOfAmbientSound");

            MethodInfo? drawAll = AccessTools.DeclaredMethod(typeof(WeatherManager), "DrawAllWeather", Type.EmptyTypes);
            if (drawAll is not { IsStatic: false } || drawAll.ReturnType != typeof(void))
                throw new MissingMethodException(typeof(WeatherManager).FullName, "DrawAllWeather");

            FieldInfo? mapField = AccessTools.DeclaredField(typeof(WeatherManager), "map");
            if (mapField is not { IsStatic: false } || mapField.FieldType != typeof(Map))
                throw new MissingFieldException(typeof(WeatherManager).FullName, "map");

            harmony.Patch(skyTarget, postfix: new HarmonyMethod(typeof(StormSkyPatch), nameof(AdjustSkyTarget)));
            harmony.Patch(ambientVol, postfix: new HarmonyMethod(typeof(StormSkyPatch), nameof(AdjustAmbientVolume)));
            harmony.Patch(drawAll, postfix: new HarmonyMethod(typeof(StormSkyPatch), nameof(DrawMistOverlay)));
            IsActive = true;
        }
        catch (Exception exception)
        {
            Disable(exception);
        }
    }

    private static void AdjustSkyTarget(WeatherWorker __instance, Map map, ref SkyTarget __result)
    {
        if (!StormPresentationState.AnySkyTrialActive || !IsActive)
            return;

        try
        {
            if (map is not { Disposed: false } || map.IsPocketMap ||
                (map.Biome != null && map.Biome.disableSkyLighting) ||
                !ReferenceEquals(__instance, map.weatherManager.curWeather.Worker))
                return;

            StormVisualSample sample = StormPresentationState.CurrentVisual(map);
            if (sample.Tint.BlendWeight > 0f)
            {
                SkyTint tint = sample.Tint;
                float w = tint.BlendWeight;
                __result.colors.sky = BlendRgb(__result.colors.sky, tint.Sky, w);
                __result.colors.shadow = BlendRgb(__result.colors.shadow, tint.Shadow, w);
                __result.colors.overlay = BlendRgb(__result.colors.overlay, tint.Overlay, w);
                __result.colors.saturation *= tint.Saturation;
            }

            if (sample.OverlayDensityBoost > 1f)
            {
                Color ov = __result.colors.overlay;
                ov.r = Mathf.Clamp01(ov.r * sample.OverlayDensityBoost);
                ov.g = Mathf.Clamp01(ov.g * sample.OverlayDensityBoost);
                ov.b = Mathf.Clamp01(ov.b * sample.OverlayDensityBoost);
                __result.colors.overlay = ov;
            }

            if (StormPresentationState.DimmingTrialEnabled && sample.GlowMultiplier < 1f)
                __result.glow = Mathf.Clamp01(__result.glow * sample.GlowMultiplier);
        }
        catch (Exception exception)
        {
            Disable(exception);
        }
    }

    private static void AdjustAmbientVolume(Map ___map, ref float __result)
    {
        if (!StormPresentationState.HeavyRainTrialEnabled || !IsActive || __result <= 0f)
            return;

        try
        {
            StormVisualSample sample = StormPresentationState.CurrentVisual(___map);
            if (sample.AudioVolumeBoost > 1f)
                __result = Mathf.Clamp(__result * sample.AudioVolumeBoost, 0f, 1.5f);
        }
        catch (Exception exception)
        {
            Disable(exception);
        }
    }

    private static void DrawMistOverlay(Map ___map)
    {
        if (!StormPresentationState.VisualTrialEnabled || !IsActive || ___map != Find.CurrentMap)
            return;

        try
        {
            if (___map is not { Disposed: false } || ___map.IsPocketMap)
                return;

            StormVisualSample sample = StormPresentationState.CurrentVisual(___map);
            if (sample.MistAlpha <= 0f)
                return;

            mistOverlay ??= new WeatherOverlay_Fog();
            int ticks = Find.TickManager.TicksGame;
            if (ticks != lastMistTick)
            {
                lastMistTick = ticks;
                mistOverlay.TickOverlay(___map, sample.MistAlpha);
            }
            mistOverlay.SetOverlayColor(new Color(sample.MistColor.R, sample.MistColor.G, sample.MistColor.B, sample.MistAlpha));
            mistOverlay.DrawOverlay(___map);
        }
        catch (Exception exception)
        {
            Disable(exception);
        }
    }

    private static Color BlendRgb(Color original, Rgb target, float weight) =>
        new(
            Mathf.Lerp(original.r, target.R, weight),
            Mathf.Lerp(original.g, target.G, weight),
            Mathf.Lerp(original.b, target.B, weight),
            original.a);

    private static void Disable(Exception exception)
    {
        IsActive = false;
        Log.Warning($"[Planetsmith Local Weather] Storm sky presentation is off for this session. The game's normal sky applies. {exception}");
    }
}
