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
    private sealed class OffsetFogOverlay : WeatherOverlay_Fog
    {
        internal OffsetFogOverlay(float speedScale, Vector2 dir1, Vector2 dir2)
        {
            worldOverlayPanSpeed1 *= speedScale;
            worldOverlayPanSpeed2 *= speedScale;
            worldPanDir1 = dir1.normalized;
            worldPanDir2 = dir2.normalized;
        }
    }

    private sealed class OffsetSnowOverlay : WeatherOverlay_SnowHard
    {
        internal OffsetSnowOverlay(float speedScale, Vector2 dir1, Vector2 dir2)
        {
            worldOverlayPanSpeed1 *= speedScale;
            worldOverlayPanSpeed2 *= speedScale;
            worldPanDir1 = dir1.normalized;
            worldPanDir2 = dir2.normalized;
        }
    }

    private sealed class OffsetRainOverlay : WeatherOverlay_Rain
    {
        internal OffsetRainOverlay(float speedScale, Vector2 dir1, Vector2 dir2)
        {
            worldOverlayPanSpeed1 *= speedScale;
            worldOverlayPanSpeed2 *= speedScale;
            worldPanDir1 = dir1.normalized;
            worldPanDir2 = dir2.normalized;
        }
    }

    private static WeatherOverlay_Fog? mistOverlay1;
    private static OffsetFogOverlay? mistOverlay2;
    private static OffsetFogOverlay? mistOverlay3;
    private static OffsetFogOverlay? cloudShadowOverlay;
    private static OffsetSnowOverlay? snowOverlay1;
    private static OffsetSnowOverlay? snowOverlay2;
    private static OffsetSnowOverlay? snowOverlay3;
    private static OffsetRainOverlay? rainOverlay1;
    private static OffsetRainOverlay? rainOverlay2;
    private static Material? veilMaterial;
    private static int lastOverlayTick = -1;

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

            MethodInfo? drawWeather = AccessTools.DeclaredMethod(typeof(WeatherWorker), "DrawWeather", [typeof(Map)]);
            if (drawWeather is not { IsStatic: false } || drawWeather.ReturnType != typeof(void))
                throw new MissingMethodException(typeof(WeatherWorker).FullName, "DrawWeather");

            FieldInfo? mapField = AccessTools.DeclaredField(typeof(WeatherManager), "map");
            if (mapField is not { IsStatic: false } || mapField.FieldType != typeof(Map))
                throw new MissingFieldException(typeof(WeatherManager).FullName, "map");

            harmony.Patch(skyTarget, postfix: new HarmonyMethod(typeof(StormSkyPatch), nameof(AdjustSkyTarget)));
            harmony.Patch(ambientVol, postfix: new HarmonyMethod(typeof(StormSkyPatch), nameof(AdjustAmbientVolume)));
            harmony.Patch(drawAll, postfix: new HarmonyMethod(typeof(StormSkyPatch), nameof(DrawMistOverlay)));
            harmony.Patch(drawWeather, prefix: new HarmonyMethod(typeof(StormSkyPatch), nameof(SuppressWeatherDraw)));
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
                __result.lightsourceShineIntensity *= sample.LampShineIntensity;
                __result.lightsourceShineSize *= sample.LampShineSize;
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

    private static bool SuppressWeatherDraw(WeatherWorker __instance, Map map)
    {
        if (!StormPresentationState.VisualTrialEnabled || !IsActive)
            return true;

        try
        {
            if (map is { Disposed: false } && !map.IsPocketMap &&
                ReferenceEquals(__instance, map.weatherManager.curWeather.Worker) &&
                StormPresentationState.CurrentVisual(map).SuppressVanillaOverlay)
                return false;
        }
        catch (Exception exception)
        {
            Disable(exception);
        }
        return true;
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
            if (sample.MistPasses <= 0 && sample.ExtraSnowLayers <= 0 && sample.ExtraRainLayers <= 0 &&
                sample.ScreenVeilAlpha <= 0f && sample.DarkCloudAlpha <= 0f)
                return;

            int ticks = Find.TickManager.TicksGame;
            bool shouldTick = ticks != lastOverlayTick;
            if (shouldTick)
                lastOverlayTick = ticks;

            // Draw the screen veil strictly beneath world weather overlays so blowing smoke and snow stay crisp on top.
            if (sample.ScreenVeilAlpha > 0f)
            {
                veilMaterial ??= new Material(SolidColorMaterials.SimpleSolidColorMaterial(Color.white));
                veilMaterial.color = new Color(sample.ScreenVeilColor.R, sample.ScreenVeilColor.G, sample.ScreenVeilColor.B, sample.ScreenVeilAlpha);
                SkyOverlay.DrawScreenOverlay(veilMaterial, AltitudeLayer.Weather.AltitudeFor() - 0.01f);
            }

            if (sample.DarkCloudAlpha > 0f)
            {
                Color darkCol = new(sample.DarkCloudColor.R, sample.DarkCloudColor.G, sample.DarkCloudColor.B, sample.DarkCloudAlpha);
                cloudShadowOverlay ??= new OffsetFogOverlay(3.6f, new Vector2(-0.9f, -0.4f), new Vector2(-0.7f, 0.7f));
                if (shouldTick) cloudShadowOverlay.TickOverlay(___map, sample.DarkCloudAlpha);
                cloudShadowOverlay.SetOverlayColor(darkCol);
                cloudShadowOverlay.DrawOverlay(___map);
            }

            if (sample.MistPasses > 0 && sample.MistAlpha > 0f)
            {
                Color mistCol = new(sample.MistColor.R, sample.MistColor.G, sample.MistColor.B, sample.MistAlpha);
                if (sample.MistSpeedScale >= 2.5f && sample.MistPasses == 1)
                {
                    cloudShadowOverlay ??= new OffsetFogOverlay(3.6f, new Vector2(-0.9f, -0.4f), new Vector2(-0.7f, 0.7f));
                    if (shouldTick) cloudShadowOverlay.TickOverlay(___map, sample.MistAlpha);
                    cloudShadowOverlay.SetOverlayColor(mistCol);
                    cloudShadowOverlay.DrawOverlay(___map);
                }
                else
                {
                    mistOverlay1 ??= new WeatherOverlay_Fog();
                    if (shouldTick) mistOverlay1.TickOverlay(___map, sample.MistAlpha);
                    mistOverlay1.SetOverlayColor(mistCol);
                    mistOverlay1.DrawOverlay(___map);

                    if (sample.MistPasses >= 2)
                    {
                        mistOverlay2 ??= new OffsetFogOverlay(1.45f, new Vector2(-0.8f, 0.6f), new Vector2(0.6f, 0.8f));
                        if (shouldTick) mistOverlay2.TickOverlay(___map, sample.MistAlpha);
                        mistOverlay2.SetOverlayColor(mistCol);
                        mistOverlay2.DrawOverlay(___map);
                    }

                    if (sample.MistPasses >= 3)
                    {
                        mistOverlay3 ??= new OffsetFogOverlay(2.15f, new Vector2(-1f, -0.2f), new Vector2(-0.6f, 0.8f));
                        if (shouldTick) mistOverlay3.TickOverlay(___map, sample.MistAlpha);
                        mistOverlay3.SetOverlayColor(mistCol);
                        mistOverlay3.DrawOverlay(___map);
                    }
                }
            }

            if (sample.ExtraSnowLayers > 0 && sample.Tint.BlendWeight > 0f)
            {
                Color snowCol = new(sample.Tint.Overlay.R, sample.Tint.Overlay.G, sample.Tint.Overlay.B,
                    Mathf.Clamp01(sample.Tint.BlendWeight * 1.4f));
                snowOverlay1 ??= new OffsetSnowOverlay(1.30f, new Vector2(-0.68f, -1f), new Vector2(-0.32f, -1f));
                if (shouldTick) snowOverlay1.TickOverlay(___map, 1f);
                snowOverlay1.SetOverlayColor(snowCol);
                snowOverlay1.DrawOverlay(___map);

                if (sample.ExtraSnowLayers >= 2)
                {
                    snowOverlay2 ??= new OffsetSnowOverlay(1.65f, new Vector2(-0.85f, -0.9f), new Vector2(-0.20f, -1f));
                    if (shouldTick) snowOverlay2.TickOverlay(___map, 1f);
                    snowOverlay2.SetOverlayColor(snowCol);
                    snowOverlay2.DrawOverlay(___map);
                }

                if (sample.ExtraSnowLayers >= 3)
                {
                    snowOverlay3 ??= new OffsetSnowOverlay(2.05f, new Vector2(-1f, -0.75f), new Vector2(-0.12f, -1f));
                    if (shouldTick) snowOverlay3.TickOverlay(___map, 1f);
                    snowOverlay3.SetOverlayColor(snowCol);
                    snowOverlay3.DrawOverlay(___map);
                }
            }

            if (sample.ExtraRainLayers > 0 && sample.Tint.BlendWeight > 0f)
            {
                Color rainCol = new(sample.Tint.Overlay.R, sample.Tint.Overlay.G, sample.Tint.Overlay.B, 0.85f);
                rainOverlay1 ??= new OffsetRainOverlay(1.32f, new Vector2(-0.34f, -1f), new Vector2(-0.18f, -1f));
                if (shouldTick) rainOverlay1.TickOverlay(___map, 1f);
                rainOverlay1.SetOverlayColor(rainCol);
                rainOverlay1.DrawOverlay(___map);

                if (sample.ExtraRainLayers >= 2)
                {
                    rainOverlay2 ??= new OffsetRainOverlay(1.70f, new Vector2(-0.48f, -1f), new Vector2(-0.12f, -1f));
                    if (shouldTick) rainOverlay2.TickOverlay(___map, 1f);
                    rainOverlay2.SetOverlayColor(rainCol);
                    rainOverlay2.DrawOverlay(___map);
                }
            }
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
