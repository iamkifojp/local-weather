// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Reflection;
using HarmonyLib;
using LudeonTK;
using RimWorld;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Applies storm sky colour tints, optional functional dimming, and optional
/// heavier thunder rain ambience. Patches WeatherWorker.CurSkyTarget so adjustments run before
/// GameCondition darkening (eclipse, Gray Pall), lightning flashes, and CompAffectsSky.
/// </summary>
internal static class StormSkyPatch
{
    private static void ConfigureClonedOverlay(WeatherOverlayDualPanner overlay, float tileScale, Vector2 initOffset)
    {
        if (overlay.worldOverlayMat == null)
            return;
        Material cloned = new(overlay.worldOverlayMat);
        if (Mathf.Abs(tileScale - 1f) > 0.01f)
        {
            cloned.mainTextureScale *= tileScale;
            if (cloned.HasProperty("_MainTex2"))
                cloned.SetTextureScale("_MainTex2", cloned.GetTextureScale("_MainTex2") * tileScale);
        }
        cloned.mainTextureOffset = initOffset;
        overlay.worldOverlayMat = cloned;
    }

    private sealed class OffsetFogOverlay : WeatherOverlay_Fog
    {
        internal OffsetFogOverlay(float speedScale, Vector2 dir1, Vector2 dir2, float tileScale = 1f, Vector2 initOffset = default)
        {
            worldOverlayPanSpeed1 *= speedScale;
            worldOverlayPanSpeed2 *= speedScale;
            worldPanDir1 = dir1.normalized;
            worldPanDir2 = dir2.normalized;
            ConfigureClonedOverlay(this, tileScale, initOffset);
        }
    }

    private sealed class OffsetSnowOverlay : WeatherOverlay_SnowHard, IFallingLayer
    {
        public Vector2 Falls { get; }

        private Vector2 usual, usual2;
        private float size = 1f;

        /// <summary>Draws the flakes this many times as large. Their speed over the ground stays the same.</summary>
        internal void Flakes(float times)
        {
            if (worldOverlayMat == null || times == size)
                return;
            if (size == 1f)
                (usual, usual2) = (worldOverlayMat.GetTextureScale("_MainTex"), worldOverlayMat.GetTextureScale("_MainTex2"));
            size = times;
            worldOverlayMat.SetTextureScale("_MainTex", usual / times);
            worldOverlayMat.SetTextureScale("_MainTex2", usual2 / times);
        }

        internal OffsetSnowOverlay(float speedScale, Vector2 dir1, Vector2 dir2, float tileScale = 1f, Vector2 initOffset = default)
        {
            Falls = dir1.normalized + dir2.normalized;
            worldOverlayPanSpeed1 *= speedScale;
            worldOverlayPanSpeed2 *= speedScale;
            worldPanDir1 = dir1.normalized;
            worldPanDir2 = dir2.normalized;
            ConfigureClonedOverlay(this, tileScale, initOffset);
        }
    }

    private sealed class OffsetRainOverlay : WeatherOverlay_Rain, IFallingLayer
    {
        public Vector2 Falls { get; }

        internal OffsetRainOverlay(float speedScale, Vector2 dir1, Vector2 dir2, float tileScale = 1f, Vector2 initOffset = default)
        {
            Falls = dir1.normalized + dir2.normalized;
            worldOverlayPanSpeed1 *= speedScale;
            worldOverlayPanSpeed2 *= speedScale;
            worldPanDir1 = dir1.normalized;
            worldPanDir2 = dir2.normalized;
            ConfigureClonedOverlay(this, tileScale, initOffset);
        }
    }

    private sealed class ClonedSandCloudOverlay
    {
        private static readonly ComplexCurve SpeedCurve = new(
            new UnityEngine.Keyframe(0f, 0f), new UnityEngine.Keyframe(1f, 1f),
            new UnityEngine.Keyframe(2f, 1.075f), new UnityEngine.Keyframe(3f, 1.15f));

        private readonly Material material;
        private readonly TexturePannerSpeedCurve panner0;
        private readonly TexturePannerSpeedCurve panner1;

        private ClonedSandCloudOverlay(Material mat, float speedScale, Vector2 dir1, Vector2 dir2)
        {
            material = mat;
            panner0 = new TexturePannerSpeedCurve(mat, "_MainTex", SpeedCurve, dir1, 0.04f * speedScale);
            panner1 = new TexturePannerSpeedCurve(mat, "_MainTex2", SpeedCurve, dir2, 0.08f * speedScale);
        }

        internal static ClonedSandCloudOverlay? TryCreate(float speedScale, float tileScale, Vector2 dir1, Vector2 dir2, bool dark)
        {
            if (!ModsConfig.OdysseyActive)
                return null;
            Material? baseMat = MatLoader.LoadMat("Weather/Sandstorm/CloudLayer");
            if (baseMat == null)
                return null;
            Material cloned = new(baseMat);
            // RainOverlay already alpha-blends. Its two Perlin samples are summed and doubled,
            // but vanilla weights their alpha by only 0.043 and 0.035 and tints both yellow.
            // Let the biome palette supply the hue and keep the two moving masks independent.
            Color textureTint = new(1f, 1f, 1f, dark ? 0.185f : 0.135f);
            cloned.SetColor("_MainTexColor", textureTint);
            cloned.SetColor("_MainTex2Color", textureTint);
            if (dark)
                cloned.renderQueue = baseMat.renderQueue + 1;
            if (Mathf.Abs(tileScale - 1f) > 0.01f)
            {
                cloned.mainTextureScale *= tileScale;
                if (cloned.HasProperty("_MainTex2"))
                    cloned.SetTextureScale("_MainTex2", cloned.GetTextureScale("_MainTex2") * tileScale);
            }
            return new ClonedSandCloudOverlay(cloned, speedScale, dir1, dir2);
        }

        internal void TickAndDraw(Map map, Color color, bool shouldTick, float altitude)
        {
            float n = 0.5f + 0.5f * GenCelestial.CurCelestialSunGlow(map);
            material.color = new Color(color.r * n * n, color.g * n * n, color.b * n, color.a);
            if (shouldTick)
            {
                panner0.Tick();
                panner1.Tick();
            }
            FallingWind.DrawDrift(material, map, altitude, EastSouthEast);
        }
    }

    // The way 1.1's cloud and dust pictures move by themselves. The new weather turns them to the wind.
    private static readonly Vector2 WestSouthWest = new(-1f, -.1f), EastSouthEast = new(1f, -.2f);

    private static OffsetFogOverlay? mistOverlay1;
    private static OffsetFogOverlay? mistOverlay2;
    private static OffsetFogOverlay? mistOverlay3;
    private static OffsetFogOverlay? dustSmoke1;
    private static OffsetFogOverlay? dustSmoke2;
    private static OffsetFogOverlay? cloudShadowOverlay;
    private static ClonedSandCloudOverlay? sandCloudDark;
    private static ClonedSandCloudOverlay? sandCloudLight;
    private static bool sandCloudChecked;
    private static OffsetSnowOverlay? snowOverlay1;
    private static OffsetSnowOverlay? snowOverlay2;
    private static OffsetSnowOverlay? snowOverlay3;
    private static OffsetRainOverlay? rainOverlay1;
    private static OffsetRainOverlay? rainOverlay2;
    private static Material? veilMaterial;
    private static int lastOverlayTick = -1, mistFrame = -1;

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
            if (ModsConfig.OdysseyActive)
            {
                var drawSand = AccessTools.DeclaredMethod(typeof(WeatherOverlay_SandHard), nameof(SkyOverlay.DrawOverlay), [typeof(Map)])
                    ?? throw new MissingMethodException(nameof(WeatherOverlay_SandHard), nameof(SkyOverlay.DrawOverlay));
                harmony.Patch(drawSand, prefix: new HarmonyMethod(typeof(StormSkyPatch), nameof(DrawVanillaSand)));
            }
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
                // The new weather's looks fade by themselves, so they go on the outgoing sky too.
                (!ReferenceEquals(__instance, map.weatherManager.curWeather.Worker) && !AtmosphereColonies.Controls(map, out _)))
                return;

            StormVisualSample sample = StormPresentationState.CurrentVisual(map);
            if (sample.Tint.BlendWeight > 0f)
            {
                SkyTint tint = sample.Tint;
                float w = tint.BlendWeight;
                __result.colors.sky = BlendRgb(__result.colors.sky, tint.Sky, w);
                // Dark here means hard shadows beside trees and walls. The new weather knows its clouds, and thick cloud leaves almost none.
                if (!AtmosphereColonies.Controls(map, out _))
                    __result.colors.shadow = BlendRgb(__result.colors.shadow, tint.Shadow, w);
                __result.colors.overlay = BlendRgb(__result.colors.overlay, tint.Overlay, w);
                __result.colors.saturation *= tint.Saturation;
                __result.lightsourceShineIntensity *= sample.LampShineIntensity;
                __result.lightsourceShineSize *= sample.LampShineSize;
            }

            // A red sunset is a visual warning only. Keep alpha, glow and lamp settings intact.
            if (StormPresentationState.VisualTrialEnabled && UnityData.IsInMainThread &&
                Current.ProgramState == ProgramState.Playing && (ScheduledWeather.TyphoonTrial || ScheduledWeather.LiveTyphoons) &&
                TyphoonNotice.SunsetWeight(map) is > 0f and var sunset)
            {
                __result.colors.sky = BlendRgb(__result.colors.sky, new Rgb(1f, .24f, .19f), .56f * sunset);
                __result.colors.shadow = BlendRgb(__result.colors.shadow, new Rgb(.69f, .34f, .38f), .37f * sunset);
            }

            if (StormPresentationState.VisualTrialEnabled && UnityData.IsInMainThread && Current.ProgramState == ProgramState.Playing)
                WinterSky.Colour(map, ref __result);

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

    internal static bool DrawVanillaSand(Map map)
    {
        if (!StormPresentationState.VisualTrialEnabled || !IsActive)
            return true;

        try
        {
            if (map is not { Disposed: false } || map.IsPocketMap ||
                !(StormPresentationState.VisualIntensity > 0f))
                return true;
            // Every sandstorm of the new weather is ours, also while it fades.
            if (AtmosphereColonies.Controls(map, out _))
                return AtmosphereAuthority.IsYielding(map);
            // Include the first tick (zero envelope) and the outgoing worker's entire fade.
            if (ScheduledWeather.IsOutgoingDust(map))
                return false;
            return map.weatherManager.curWeather != KnownWeather.ForStage(StormWeather.Sandstorm) ||
                !StormPresentationState.TryGetEffect(map, out var effect) || effect.Type != StormType.Dust;
        }
        catch (Exception exception)
        {
            Disable(exception);
        }
        return true;
    }

    private static void DrawMistOverlay(Map ___map)
    {
        if (!StormPresentationState.VisualTrialEnabled || !IsActive || ___map != Find.CurrentMap || mistFrame == Time.frameCount)
            return;
        // Another mod may send the game's weather drawing through here twice a frame.
        mistFrame = Time.frameCount;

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
            // The game moves its rain and snow every tick, several times a frame at high speed. Ours keep up in the new weather.
            int steps = !shouldTick ? 0 : AtmosphereColonies.Controls(___map, out _) ? Mathf.Clamp(ticks - lastOverlayTick, 1, 30) : 1;
            if (shouldTick)
                lastOverlayTick = ticks;

            float baseAlt = AltitudeLayer.Weather.AltitudeFor();

            // Draw the screen veil strictly beneath world weather overlays so blowing smoke and snow stay crisp on top.
            if (sample.ScreenVeilAlpha > 0f)
            {
                veilMaterial ??= new Material(SolidColorMaterials.SimpleSolidColorMaterial(Color.white));
                veilMaterial.color = new Color(sample.ScreenVeilColor.R, sample.ScreenVeilColor.G, sample.ScreenVeilColor.B, sample.ScreenVeilAlpha);
                SkyOverlay.DrawScreenOverlay(veilMaterial, baseAlt - 0.02f);
            }

            bool usedOdysseySandClouds = false;
            if (sample.SuppressVanillaOverlay)
            {
                if (!sandCloudChecked)
                {
                    sandCloudChecked = true;
                    sandCloudDark = ClonedSandCloudOverlay.TryCreate(0.65f, 0.72f, new Vector2(1f, -0.32f), new Vector2(0.9f, 0.25f), dark: true);
                    sandCloudLight = ClonedSandCloudOverlay.TryCreate(1.0f, 1.0f, new Vector2(1f, -0.30f), new Vector2(1f, -0.28f), dark: false);
                }
                if (sandCloudLight != null)
                {
                    usedOdysseySandClouds = true;
                    if (sample.MistAlpha > 0f)
                    {
                        Color mistCol = new(sample.MistColor.R, sample.MistColor.G, sample.MistColor.B, sample.MistAlpha);
                        sandCloudLight.TickAndDraw(___map, mistCol, shouldTick, baseAlt - 0.004f);
                    }
                    if (sample.DarkCloudAlpha > 0f && sandCloudDark != null)
                    {
                        Color darkCol = new(sample.DarkCloudColor.R, sample.DarkCloudColor.G, sample.DarkCloudColor.B, sample.DarkCloudAlpha);
                        sandCloudDark.TickAndDraw(___map, darkCol, shouldTick, baseAlt + 0.006f);
                    }
                }
            }

            if (!usedOdysseySandClouds && sample.DarkCloudAlpha > 0f)
            {
                Color darkCol = new(sample.DarkCloudColor.R, sample.DarkCloudColor.G, sample.DarkCloudColor.B, sample.DarkCloudAlpha);
                cloudShadowOverlay ??= new OffsetFogOverlay(8f, new Vector2(-0.95f, -0.30f), new Vector2(-0.75f, 0.45f), 0.65f, new Vector2(0.37f, 0.61f));
                if (shouldTick) cloudShadowOverlay.TickOverlay(___map, sample.DarkCloudAlpha);
                cloudShadowOverlay.SetOverlayColor(darkCol);
                FallingWind.DrawDrift(cloudShadowOverlay.worldOverlayMat, ___map, baseAlt - 0.008f, WestSouthWest);
            }

            if (!usedOdysseySandClouds && sample.MistPasses > 0 && sample.MistAlpha > 0f)
            {
                Color mistCol = new(sample.MistColor.R, sample.MistColor.G, sample.MistColor.B, sample.MistAlpha);
                if (sample.MistSpeedScale >= 2.5f && sample.MistPasses == 1)
                {
                    cloudShadowOverlay ??= new OffsetFogOverlay(8f, new Vector2(-0.95f, -0.30f), new Vector2(-0.75f, 0.45f), 0.65f, new Vector2(0.37f, 0.61f));
                    if (shouldTick) cloudShadowOverlay.TickOverlay(___map, sample.MistAlpha);
                    cloudShadowOverlay.SetOverlayColor(mistCol);
                    FallingWind.DrawDrift(cloudShadowOverlay.worldOverlayMat, ___map, baseAlt, WestSouthWest);
                }
                else if (sample.MistSpeedScale >= 2.5f && sample.MistPasses >= 2)
                {
                    dustSmoke1 ??= new OffsetFogOverlay(10f, new Vector2(-1f, -0.22f), new Vector2(-0.90f, 0.18f), 0.85f, new Vector2(0.13f, 0.29f));
                    if (shouldTick) dustSmoke1.TickOverlay(___map, sample.MistAlpha);
                    dustSmoke1.SetOverlayColor(mistCol);
                    FallingWind.DrawDrift(dustSmoke1.worldOverlayMat, ___map, baseAlt, WestSouthWest);

                    dustSmoke2 ??= new OffsetFogOverlay(15f, new Vector2(-0.95f, 0.14f), new Vector2(-1f, -0.35f), 1.30f, new Vector2(0.67f, 0.43f));
                    if (shouldTick) dustSmoke2.TickOverlay(___map, sample.MistAlpha);
                    dustSmoke2.SetOverlayColor(mistCol);
                    FallingWind.DrawDrift(dustSmoke2.worldOverlayMat, ___map, baseAlt + 0.008f, WestSouthWest);
                }
                else
                {
                    mistOverlay1 ??= new OffsetFogOverlay(1.2f, new Vector2(1f, 1f), new Vector2(1f, -1f), 0.90f, new Vector2(0.11f, 0.23f));
                    if (shouldTick) mistOverlay1.TickOverlay(___map, sample.MistAlpha);
                    mistOverlay1.SetOverlayColor(mistCol);
                    SkyOverlay.DrawWorldOverlay(___map, mistOverlay1.worldOverlayMat, baseAlt);

                    if (sample.MistPasses >= 2)
                    {
                        mistOverlay2 ??= new OffsetFogOverlay(1.8f, new Vector2(-0.8f, 0.6f), new Vector2(0.6f, 0.8f), 1.15f, new Vector2(0.53f, 0.17f));
                        if (shouldTick) mistOverlay2.TickOverlay(___map, sample.MistAlpha);
                        mistOverlay2.SetOverlayColor(mistCol);
                        SkyOverlay.DrawWorldOverlay(___map, mistOverlay2.worldOverlayMat, baseAlt + 0.008f);
                    }

                    if (sample.MistPasses >= 3)
                    {
                        mistOverlay3 ??= new OffsetFogOverlay(2.4f, new Vector2(-1f, -0.2f), new Vector2(-0.6f, 0.8f), 1.40f, new Vector2(0.79f, 0.41f));
                        if (shouldTick) mistOverlay3.TickOverlay(___map, sample.MistAlpha);
                        mistOverlay3.SetOverlayColor(mistCol);
                        SkyOverlay.DrawWorldOverlay(___map, mistOverlay3.worldOverlayMat, baseAlt + 0.016f);
                    }
                }
            }

            if (sample.ExtraSnowLayers > 0 && sample.Tint.BlendWeight > 0f)
            {
                // The game's flakes are pinpricks at normal zoom. The new weather's snow should be seen.
                bool live = AtmosphereColonies.Controls(___map, out _);
                Color snowCol = new(sample.Tint.Overlay.R, sample.Tint.Overlay.G, sample.Tint.Overlay.B,
                    Mathf.Clamp01(sample.Tint.BlendWeight * (live ? 2.1f : 1.4f)));
                snowOverlay1 ??= new OffsetSnowOverlay(1.30f, new Vector2(-0.68f, -1f), new Vector2(-0.32f, -1f), 0.88f, new Vector2(0.21f, 0.37f));
                snowOverlay1.Flakes(live ? 2.2f : 1f);
                for (int i = 0; i < steps; i++) snowOverlay1.TickOverlay(___map, 1f);
                snowOverlay1.SetOverlayColor(Layer(snowCol, sample.ExtraSnowLayers));
                FallingWind.DrawLayer(snowOverlay1, ___map, baseAlt + 0.024f);

                if (sample.ExtraSnowLayers > 1f)
                {
                    snowOverlay2 ??= new OffsetSnowOverlay(1.65f, new Vector2(-0.85f, -0.9f), new Vector2(-0.20f, -1f), 1.14f, new Vector2(0.63f, 0.19f));
                    snowOverlay2.Flakes(live ? 1.8f : 1f);
                    for (int i = 0; i < steps; i++) snowOverlay2.TickOverlay(___map, 1f);
                    snowOverlay2.SetOverlayColor(Layer(snowCol, sample.ExtraSnowLayers - 1f));
                    FallingWind.DrawLayer(snowOverlay2, ___map, baseAlt + 0.028f);
                }

                if (sample.ExtraSnowLayers > 2f)
                {
                    snowOverlay3 ??= new OffsetSnowOverlay(2.05f, new Vector2(-1f, -0.75f), new Vector2(-0.12f, -1f), 1.36f, new Vector2(0.41f, 0.73f));
                    snowOverlay3.Flakes(live ? 1.6f : 1f);
                    for (int i = 0; i < steps; i++) snowOverlay3.TickOverlay(___map, 1f);
                    snowOverlay3.SetOverlayColor(Layer(snowCol, sample.ExtraSnowLayers - 2f));
                    FallingWind.DrawLayer(snowOverlay3, ___map, baseAlt + 0.032f);
                }
            }

            if (sample.ExtraRainLayers > 0 && sample.Tint.BlendWeight > 0f)
            {
                Color rainCol = new(sample.Tint.Overlay.R, sample.Tint.Overlay.G, sample.Tint.Overlay.B, sample.RainAlpha);
                rainOverlay1 ??= new OffsetRainOverlay(1.32f, new Vector2(-0.34f, -1f), new Vector2(-0.18f, -1f), 0.90f, new Vector2(0.29f, 0.51f));
                for (int i = 0; i < steps; i++) rainOverlay1.TickOverlay(___map, 1f);
                rainOverlay1.SetOverlayColor(Layer(rainCol, sample.ExtraRainLayers));
                FallingWind.DrawLayer(rainOverlay1, ___map, baseAlt + 0.024f);

                if (sample.ExtraRainLayers > 1f)
                {
                    rainOverlay2 ??= new OffsetRainOverlay(1.70f, new Vector2(-0.48f, -1f), new Vector2(-0.12f, -1f), 1.18f, new Vector2(0.71f, 0.13f));
                    for (int i = 0; i < steps; i++) rainOverlay2.TickOverlay(___map, 1f);
                    rainOverlay2.SetOverlayColor(Layer(rainCol, sample.ExtraRainLayers - 1f));
                    FallingWind.DrawLayer(rainOverlay2, ___map, baseAlt + 0.028f);
                }
            }
        }
        catch (Exception exception)
        {
            Disable(exception);
        }
    }

    /// <summary>How far our first snow and rain layers have moved, for tests.</summary>
    internal static (Vector2 Snow, Vector2 Rain) Moved =>
        (snowOverlay1?.worldOverlayMat.mainTextureOffset ?? default, rainOverlay1?.worldOverlayMat.mainTextureOffset ?? default);

    /// <summary>A layer that is only partly there while one look becomes another.</summary>
    private static Color Layer(Color colour, float share) => new(colour.r, colour.g, colour.b, colour.a * Mathf.Clamp01(share));

    private static Color BlendRgb(Color original, Rgb target, float weight) =>
        new(
            Mathf.Lerp(original.r, target.R, weight),
            Mathf.Lerp(original.g, target.G, weight),
            Mathf.Lerp(original.b, target.B, weight),
            original.a);

    private static void Disable(Exception exception)
    {
        IsActive = false;
        Log.Warning($"[Local Weather] Storm sky presentation is off for this session. The game's normal sky applies. {exception}");
    }
}
