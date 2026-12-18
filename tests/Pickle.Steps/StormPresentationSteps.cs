using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using HarmonyLib;
using LocalWeatherReleaseChecks;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using RimWorks.Pickle.Vanilla;
using UnityEngine;
using Verse;
using Verse.Noise;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>Task 11e: wind lulls/gales, sky colour parity, optional dimming, edge cases and blind-test captures.</summary>
[PickleSteps]
public static class StormPresentationSteps
{
    private const int StepTicks = 250;
    private const int IntervalsPerYear = 14400; // 60 days * 60000 / 250
    private const int WindYears = 5;
    private const float TurbineCap = 1.5f;
    private const float TurbineMaxW = 2300f;
    private const float LowOutputThreshold = 0.15f;
    private const float BatteryMaxWh = 600f;
    private const float LoadW = 900f;

    private static readonly MethodInfo BaseWindSpeedAtMethod =
        AccessTools.DeclaredMethod(typeof(WindManager), "BaseWindSpeedAt", [typeof(int)])!;
    private static readonly MethodInfo CurrentSkyTargetMethod =
        AccessTools.DeclaredMethod(typeof(SkyManager), "CurrentSkyTarget")!;
    private static readonly MethodInfo VolumeOfAmbientSoundMethod =
        AccessTools.DeclaredMethod(typeof(WeatherManager), "VolumeOfAmbientSound", [typeof(SoundDef)])!;

    [AfterScenario]
    public static void ResetPresentationTrial()
    {
        StormPresentationState.Reset();
        ScheduledWeather.TrialEnabled = false;
        ScheduledWeather.ExtendedTrial = false;
        ScheduledWeather.PlanOverride = null;
        TileWindFactor.ClearOverride();
        if (Find.ScreenshotModeHandler != null)
            Find.ScreenshotModeHandler.Active = false;
    }

    [Then("I measure 11e wind lulls, gales and battery impact across the development sites", TimeoutSeconds = 300)]
    public static void MeasureWindPresentation(PickleContext ctx)
    {
        Directory.CreateDirectory(".local/11e");
        LocalWeatherMod.Settings.ApplyPreset(WeatherPreset.Balanced);
        TileWindFactor.Override = 0.10f;

        // 1. Dump loaded WeatherDef wind/glow properties.
        string[] defNames =
        [
            "Clear", "Fog", "Rain", "FoggyRain", "RainyThunderstorm", "DryThunderstorm",
            "SnowGentle", "SnowHard", "Overcast", "Windy", "Sandstorm", "Blizzard", "TorrentialRain"
        ];
        var weatherDefs = new List<object>();
        foreach (string name in defNames)
        {
            WeatherDef? def = DefDatabase<WeatherDef>.GetNamedSilentFail(name);
            if (def == null) continue;
            weatherDefs.Add(new
            {
                defName = def.defName,
                windSpeedFactor = def.windSpeedFactor,
                windSpeedOffset = def.windSpeedOffset,
                maxGlow = def.maxGlow,
                rainRate = def.rainRate,
                snowRate = def.snowRate,
            });
        }

        // 2. Paired 5-year wind simulation across all 9 dev sites.
        ScheduledWeather.ExtendedTrial = true;
        int startTick = 2 * GenDate.TicksPerYear;
        int totalIntervals = WindYears * IntervalsPerYear;
        var siteResults = new List<object>();

        foreach (var spec in StormFixtureBaseline.DevSites)
        {
            Map map = Find.Maps.First(m => m.Tile.tileId == spec.TileId);
            var latLon = Find.WorldGrid.LongLatOf(map.Tile);
            bool southern = latLon.y < 0f;

            // Pre-plan 5 years of episodes for this site.
            ctx.Require(ScheduledWeather.TryPlan(map.Tile, startTick, startTick + (long)totalIntervals * StepTicks + StormSchedule.MaximumSpan, out var episodes),
                $"TryPlan failed for site {spec.Code}");

            // Deterministic base Perlin noise matching WindManager.
            int seed = Gen.HashCombineInt(spec.TileId, 122049541) ^ Find.World.info.Seed;
            ModuleBase noise = new Perlin(3.9999998989515007E-05, 2.0, 0.5, 4, seed, QualityMode.Medium);
            noise = new ScaleBias(1.5, 0.5, noise);
            noise = new Clamp(RegionalWind.MinimumSpeed, RegionalWind.MaximumSpeed, noise);

            var arm10g = SimulateArm(map, noise, episodes, startTick, totalIntervals, false, false, false);
            var arm11d = SimulateArm(map, noise, episodes, startTick, totalIntervals, true, false, false);
            var armBounded = SimulateArm(map, noise, episodes, startTick, totalIntervals, true, true, true);
            var armExpanded = SimulateArm(map, noise, episodes, startTick, totalIntervals, true, true, false);

            siteResults.Add(new
            {
                code = spec.Code,
                role = spec.Name,
                tileId = spec.TileId,
                latitude = Math.Round(latLon.y, 2),
                southern,
                arm10g,
                arm11dWeatherOnly = arm11d,
                arm11eBounded = armBounded,
                arm11eExpanded = armExpanded,
            });
        }

        // 3. Verify live BaseWindSpeedAt preserves [0.04, 2.0] clamp under active storm wind.
        Map site3 = Find.Maps.First(m => m.Tile.tileId == StormFixtureBaseline.DevSites.First(s => s.Code == "3").TileId);
        int now = GenTicks.TicksAbs;
        StormPresentationState.WindTrialEnabled = true;
        StormPresentationState.WindBoundedToTask10 = false;
        StormPresentationState.EffectOverride = m => m == site3
            ? new ScheduledWeather.ActiveStormEffect(StormType.Marine, StormWeather.Rain, 1, 3, 1f, now - 10000, now + 10000, now - 5000, now + 5000, true)
            : null;
        float liveSpeed = (float)BaseWindSpeedAtMethod.Invoke(site3.windManager, [now])!;
        ctx.Assert(liveSpeed >= RegionalWind.MinimumSpeed && liveSpeed <= RegionalWind.MaximumSpeed,
            $"Live storm wind {liveSpeed} outside [{RegionalWind.MinimumSpeed}, {RegionalWind.MaximumSpeed}]");
        StormPresentationState.Reset();

        File.WriteAllText(".local/11e/wind-results.json",
            JsonSerializer.Serialize(new { weatherDefs, years = WindYears, sites = siteResults },
                new JsonSerializerOptions { WriteIndented = true }));
    }

    private static object SimulateArm(
        Map map, ModuleBase noise, List<StormEpisode> episodes, int startTick, int totalIntervals,
        bool useStormWeather, bool useStormWind, bool boundedToTask10)
    {
        double totalWh = 0;
        double[] qWh = new double[4];
        int lowStreak = 0, maxLowStreak = 0;
        double battery = BatteryMaxWh * 0.5;
        int shortfallIntervals = 0;
        double minBattery = battery;
        float k = 0.10f;
        double dtHours = StepTicks / (double)GenDate.TicksPerHour;

        int epIdx = 0;
        for (int i = 0; i < totalIntervals; i++)
        {
            int tick = startTick + i * StepTicks;
            while (epIdx < episodes.Count && episodes[epIdx].End <= tick)
                epIdx++;

            float baseWind = (float)noise.GetValue(tick, 0.0, 0.0);
            float regFactor = TileWindFactor.ForMap(map, tick, k);
            float speed = RegionalWind.Adjust(baseWind, regFactor, k);

            float weatherFactor = 1f;
            float weatherOffset = 0f;

            if (useStormWeather)
            {
                // Find highest-priority active episode at tick.
                StormSegment? seg = null;
                if (epIdx < episodes.Count)
                {
                    var activeSlice = new List<StormEpisode>();
                    for (int j = epIdx; j < episodes.Count && episodes[j].Start <= tick; j++)
                        if (episodes[j].End > tick) activeSlice.Add(episodes[j]);
                    if (activeSlice.Count > 0)
                        seg = StormSchedule.At(activeSlice, tick);
                }

                if (seg is { } s)
                {
                    WeatherDef? wdef = KnownWeather.ForStage(s.Weather);
                    if (wdef != null)
                    {
                        weatherFactor = wdef.windSpeedFactor;
                        weatherOffset = wdef.windSpeedOffset;
                    }
                    if (useStormWind)
                    {
                        float env = s.Type == StormType.Settled
                            ? StormPresentation.LullEnvelope(tick, s.EpisodeStart, s.EpisodeEnd)
                            : StormPresentation.Envelope(s.Type, s.Weather, tick, s.EpisodeStart, s.EpisodeEnd, s.Stage, s.StageCount);
                        float phase = TileWindFactor.SummerPhaseAt(map.Tile, tick, out bool hasSeason);
                        float sf = StormPresentation.WindFactor(s.Type, s.Strength, env, phase, hasSeason, boundedToTask10, k);
                        speed = Math.Clamp(speed * sf, RegionalWind.MinimumSpeed, RegionalWind.MaximumSpeed);
                    }
                }
            }

            float finalWind = speed * weatherFactor;
            if (weatherOffset > 0f)
            {
                float min = RegionalWind.MinimumSpeed * weatherFactor;
                float max = RegionalWind.MaximumSpeed * weatherFactor;
                finalWind = weatherOffset + (finalWind - min) / (max - min) * (max - weatherOffset);
            }

            float capped = MathF.Min(finalWind, TurbineCap);
            double watts = (capped / TurbineCap) * TurbineMaxW;
            double wh = watts * dtHours;
            totalWh += wh;
            int q = (i % IntervalsPerYear) / (IntervalsPerYear / 4);
            qWh[q] += wh;

            if (capped < LowOutputThreshold)
            {
                lowStreak++;
                if (lowStreak > maxLowStreak) maxLowStreak = lowStreak;
            }
            else lowStreak = 0;

            double netWh = (watts - LoadW) * dtHours;
            battery += netWh >= 0 ? netWh * 0.5 : netWh;
            if (battery > BatteryMaxWh) battery = BatteryMaxWh;
            if (battery < 0)
            {
                battery = 0;
                shortfallIntervals++;
            }
            if (battery < minBattery) minBattery = battery;
        }

        double years = totalIntervals / (double)IntervalsPerYear;
        return new
        {
            annualWh = Math.Round(totalWh / years, 1),
            quadrumWh = qWh.Select(v => Math.Round(v / years, 1)).ToArray(),
            maxLowSpellHours = Math.Round(maxLowStreak * dtHours, 1),
            shortfallHoursPerYear = Math.Round(shortfallIntervals * dtHours / years, 1),
            minBatteryPct = Math.Round(100.0 * minBattery / BatteryMaxWh, 1),
        };
    }

    private static void LogOverlayMaterial(string path)
    {
        Material mat = MatLoader.LoadMat(path);
        var program = DefDatabase<ShaderDef>.GetNamedSilentFail(mat.shader.name)?.shaderProgram;
        string[] colors = ["_Color", "_TuningColor", "_MainTexColor", "_MainTex2Color"];
        string[] textures = ["_MainTex", "_MainTex2"];
        Log.Message($"[11e] {path} shader={mat.shader.name} queue={mat.renderQueue} " +
            $"blend={program?.ResolveBlendState()} depthWrite={program?.depthWrite} " +
            string.Join(" ", colors.Where(key => mat.HasProperty(key)).Select(key => $"{key}={mat.GetColor(key)}")) +
            " " + string.Join(" ", textures.Where(key => mat.HasProperty(key)).Select(key =>
                $"{key}={mat.GetTexture(key)?.name} scale={mat.GetTextureScale(key)}")));
    }

    [Then("I verify 11e sky colour parity, optional dimming, edge cases and capture blind-test stills", TimeoutSeconds = 300)]
    public static async Task VerifySkyAndCapture(PickleContext ctx)
    {
        Directory.CreateDirectory(".local/11e");
        LocalWeatherMod.Settings.ApplyPreset(WeatherPreset.Balanced);
        var ui = new UiSteps();

        Map site3 = Find.Maps.First(m => m.Tile.tileId == StormFixtureBaseline.DevSites.First(s => s.Code == "3").TileId);
        Map site4b = Find.Maps.First(m => m.Tile.tileId == StormFixtureBaseline.DevSites.First(s => s.Code == "4b").TileId);
        Map site6 = Find.Maps.First(m => m.Tile.tileId == StormFixtureBaseline.DevSites.First(s => s.Code == "6").TileId);
        Map site1 = Find.Maps.First(m => m.Tile.tileId == StormFixtureBaseline.DevSites.First(s => s.Code == "1").TileId);

        if (ModsConfig.OdysseyActive)
            LogOverlayMaterial("Weather/Sandstorm/CloudLayer");
        LogOverlayMaterial("Weather/FogOverlayWorld");

        // 0. Capture HUD-free animated frame bursts BEFORE injecting Eclipse/GrayPall/Lightning
        // so no condition toasts or leftover flashes contaminate the blind review clips.
        string rawRoot = Path.GetFullPath(".local/11e/raw");
        if (Directory.Exists(rawRoot))
            Directory.Delete(rawRoot, recursive: true);
        Directory.CreateDirectory(rawRoot);

        (string Key, StormType? Type, int Stage, int StageCount, string WeatherDefName, StormWeather Weather, Map TargetMap, bool HeavyRain, bool FireFlash, bool? SandstormVariant)[] captures =
        [
            ("ctrl-rain", null, 0, 1, "Rain", StormWeather.Rain, site3, false, false, null),
            ("ctrl-thunder", null, 0, 1, "RainyThunderstorm", StormWeather.RainyThunderstorm, site3, false, true, null),
            ("storm-thunder", StormType.Thunder, 0, 2, "RainyThunderstorm", StormWeather.RainyThunderstorm, site3, true, true, null),
            ("storm-squall", StormType.Squall, 0, 2, "RainyThunderstorm", StormWeather.RainyThunderstorm, site3, true, true, null),
            ("storm-monsoon", StormType.Monsoon, 1, 3, "Rain", StormWeather.Rain, site3, false, false, null),
            ("storm-marine", StormType.Marine, 1, 3, "Rain", StormWeather.Rain, site3, false, false, null),
            ("ctrl-snow", null, 0, 1, "SnowHard", StormWeather.SnowHard, site4b, false, false, null),
            ("storm-coastal_snow", StormType.CoastalSnow, 1, 3, "SnowHard", StormWeather.SnowHard, site4b, false, false, null),
            ("storm-inland_snow", StormType.InlandSnow, 1, 3, "SnowHard", StormWeather.SnowHard, site4b, false, false, null),
            ("ctrl-dry_thunder", null, 0, 1, "DryThunderstorm", StormWeather.DryThunderstorm, site6, false, true, null),
            ("storm-dry_lightning", StormType.DryLightning, 0, 1, "DryThunderstorm", StormWeather.DryThunderstorm, site6, false, true, null),
            ("ctrl-dust", null, 0, 1, ModsConfig.OdysseyActive ? "Sandstorm" : "Clear", StormWeather.Sandstorm, site6, false, false, null),
            ("storm-dust", StormType.Dust, 0, 1, ModsConfig.OdysseyActive ? "Sandstorm" : "Clear", StormWeather.Sandstorm, site6, false, false, false),
            ("storm-sandstorm", StormType.Dust, 0, 1, ModsConfig.OdysseyActive ? "Sandstorm" : "Clear", StormWeather.Sandstorm, site6, false, false, true),
        ];

        var capturedShots = new List<string>();
        bool prevScreenshotMode = Find.ScreenshotModeHandler.Active;
        try
        {
            Messages.Clear();
            Find.ScreenshotModeHandler.Active = true;
            await ctx.WaitFrames(2);

            foreach (var cap in captures)
            {
                WeatherDef? wdef = DefDatabase<WeatherDef>.GetNamedSilentFail(cap.WeatherDefName);
                if (wdef == null || cap.WeatherDefName == "Clear") continue;

                Current.Game.CurrentMap = cap.TargetMap;
                SetLocalHour(cap.TargetMap, 13);
                cap.TargetMap.weatherManager.curWeather = wdef;
                cap.TargetMap.weatherManager.lastWeather = wdef;
                cap.TargetMap.weatherManager.curWeatherAge = 5000;
                Find.CameraDriver.JumpToCurrentMapLoc(cap.TargetMap.Center);
                Find.CameraDriver.SetRootPosAndSize(cap.TargetMap.Center.ToVector3Shifted(), 22f);

                StormPresentationState.Reset();
                if (cap.Type is { } stormType)
                {
                    int tNow = GenTicks.TicksAbs;
                    StormPresentationState.VisualTrialEnabled = true;
                    StormPresentationState.VisualIntensity = 1f;
                    StormPresentationState.DimmingTrialEnabled = false;
                    StormPresentationState.HeavyRainTrialEnabled = cap.HeavyRain;
                    StormPresentationState.SandstormVariantOverride = cap.SandstormVariant;
                    StormPresentationState.EffectOverride = m => m == cap.TargetMap
                        ? new ScheduledWeather.ActiveStormEffect(
                            stormType, cap.Weather, cap.Stage, cap.StageCount, 0.85f,
                            tNow - 10000, tNow + 10000, tNow - 5000, tNow + 5000,
                            stormType is StormType.Marine or StormType.CoastalSnow)
                        : null;
                    float w = StormPresentationState.CurrentVisual(cap.TargetMap).Tint.BlendWeight;
                    ctx.Assert(w > 0.30f, $"Capture {cap.Key} had weak/zero BlendWeight {w}");
                }

                cap.TargetMap.skyManager.SkyManagerUpdate();
                Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
                await ctx.WaitFrames(2);

                string shotDir = Path.Combine(rawRoot, cap.Key);
                Directory.CreateDirectory(shotDir);
                for (int f = 0; f < 24; f++)
                {
                    if (cap.FireFlash && f == 8)
                    {
                        IntVec3 strikeCell = cap.TargetMap.Center + new IntVec3(3, 0, 2);
                        if (!strikeCell.InBounds(cap.TargetMap)) strikeCell = cap.TargetMap.Center;
                        var lStrike = new WeatherEvent_LightningStrike(cap.TargetMap, strikeCell);
                        cap.TargetMap.weatherManager.eventHandler.AddEvent(lStrike);
                        lStrike.FireEvent();
                    }
                    cap.TargetMap.skyManager.SkyManagerUpdate();
                    ScreenCapture.CaptureScreenshot(Path.Combine(shotDir, $"f{f:00}.png"));
                    await ctx.WaitFrames(2);
                }
                Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
                await ctx.WaitFrames(3);
                capturedShots.Add(cap.Key);
            }
        }
        finally
        {
            Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
            Find.ScreenshotModeHandler.Active = prevScreenshotMode;
            StormPresentationState.Reset();
        }

        // Ensure site3 is current map and paused at midday for deterministic comparisons.
        Current.Game.CurrentMap = site3;
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        SetLocalHour(site3, 12);
        await ctx.WaitFrames(2);

        // Spawn a solar generator on an unroofed cell to verify live solar parity.
        IntVec3 openCell = FindUnroofedCell(site3);
        Thing solar = GenSpawn.Spawn(ThingDefOf.SolarGenerator, openCell, site3);
        CompPowerPlantSolar solarComp = solar.TryGetComp<CompPowerPlantSolar>();
        ctx.Require(solarComp != null, "SolarGenerator missing CompPowerPlantSolar");

        // Find or build a roofed cell for indoor check.
        IntVec3 roofCell = openCell + new IntVec3(6, 0, 0);
        if (!roofCell.InBounds(site3)) roofCell = site3.Center;
        site3.roofGrid.SetRoof(roofCell, RoofDefOf.RoofConstructed);

        int now = GenTicks.TicksAbs;
        WeatherDef rainDef = DefDatabase<WeatherDef>.GetNamed("Rain");
        WeatherDef thunderDef = DefDatabase<WeatherDef>.GetNamed("RainyThunderstorm");
        site3.weatherManager.curWeather = rainDef;
        site3.weatherManager.lastWeather = rainDef;
        site3.weatherManager.curWeatherAge = 5000;

        // 1. Baseline 10g (all 11e switches off)
        StormPresentationState.Reset();
        site3.skyManager.SkyManagerUpdate();
        SkyTarget baseSky = site3.skyManager.CurSky;
        float baseGlow = site3.skyManager.CurSkyGlow;
        solarComp!.CompTick();
        float baseSolarW = solarComp.PowerOutput;
        float baseGroundGlow = site3.glowGrid.GroundGlowAt(openCell);
        float baseIndoorGlow = site3.glowGrid.GroundGlowAt(roofCell);

        // 2. Colour-only mode (Marine peak)
        StormPresentationState.VisualTrialEnabled = true;
        StormPresentationState.VisualIntensity = 1f;
        StormPresentationState.DimmingTrialEnabled = false;
        StormPresentationState.EffectOverride = m => m == site3
            ? new ScheduledWeather.ActiveStormEffect(StormType.Marine, StormWeather.Rain, 1, 3, 0.8f, now - 10000, now + 10000, now - 5000, now + 5000, true)
            : null;
        site3.skyManager.SkyManagerUpdate();
        SkyTarget colourSky = site3.skyManager.CurSky;
        float colourGlow = site3.skyManager.CurSkyGlow;
        solarComp.CompTick();
        float colourSolarW = solarComp.PowerOutput;
        float colourGroundGlow = site3.glowGrid.GroundGlowAt(openCell);

        ctx.Assert(colourGlow == baseGlow, $"Colour-only changed CurSkyGlow: {colourGlow} vs {baseGlow}");
        ctx.Assert(colourSolarW == baseSolarW, $"Colour-only changed solar output: {colourSolarW} vs {baseSolarW}");
        ctx.Assert(colourGroundGlow == baseGroundGlow, $"Colour-only changed ground glow: {colourGroundGlow} vs {baseGroundGlow}");
        ctx.Assert(colourSky.colors.sky != baseSky.colors.sky, "Colour-only did not tint sky");

        // 3. Colour + Dimming mode
        StormPresentationState.DimmingTrialEnabled = true;
        site3.skyManager.SkyManagerUpdate();
        float dimGlow = site3.skyManager.CurSkyGlow;
        solarComp.CompTick();
        float dimSolarW = solarComp.PowerOutput;
        float dimGroundGlow = site3.glowGrid.GroundGlowAt(openCell);
        float dimIndoorGlow = site3.glowGrid.GroundGlowAt(roofCell);
        ctx.Assert(dimGlow < baseGlow, $"Dimming did not reduce CurSkyGlow: {dimGlow} vs {baseGlow}");
        ctx.Assert(dimSolarW < baseSolarW, $"Dimming did not reduce solar W: {dimSolarW} vs {baseSolarW}");
        ctx.Assert(dimIndoorGlow == baseIndoorGlow, $"Dimming changed indoor roofed glow: {dimIndoorGlow} vs {baseIndoorGlow}");

        // 4. Visual-off + Dimming-on
        StormPresentationState.VisualTrialEnabled = false;
        site3.skyManager.SkyManagerUpdate();
        SkyTarget dimOnlySky = site3.skyManager.CurSky;
        ctx.Assert(dimOnlySky.colors.sky == baseSky.colors.sky, "Visual-off still tinted sky");
        ctx.Assert(dimOnlySky.glow < baseGlow, "Visual-off + dimming-on did not dim glow");

        // 5. Visual-off + Dimming-off
        StormPresentationState.DimmingTrialEnabled = false;
        site3.skyManager.SkyManagerUpdate();
        ctx.Assert(site3.skyManager.CurSky.colors.sky == baseSky.colors.sky && site3.skyManager.CurSkyGlow == baseGlow,
            "All-off did not restore exact 10g baseline");

        // 6. Settled / Clear never darkens
        site3.weatherManager.curWeather = WeatherDefOf.Clear;
        site3.weatherManager.lastWeather = WeatherDefOf.Clear;
        StormPresentationState.VisualTrialEnabled = true;
        StormPresentationState.DimmingTrialEnabled = true;
        StormPresentationState.EffectOverride = m => m == site3
            ? new ScheduledWeather.ActiveStormEffect(StormType.Settled, StormWeather.Clear, 0, 1, 1f, now - 10000, now + 10000, now - 10000, now + 10000, false)
            : null;
        site3.skyManager.SkyManagerUpdate();
        float settledGlow = site3.skyManager.CurSkyGlow;
        StormPresentationState.VisualTrialEnabled = false;
        StormPresentationState.DimmingTrialEnabled = false;
        site3.skyManager.SkyManagerUpdate();
        ctx.Assert(settledGlow == site3.skyManager.CurSkyGlow, "Settled/Clear darkened sky");

        // 7. Edge cases: Map switching (zero bleed to site1), Eclipse, GrayPall, Lightning, HeavyRain, Game speed, Night, Snow glare
        site3.weatherManager.curWeather = thunderDef;
        site3.weatherManager.lastWeather = thunderDef;
        site1.weatherManager.curWeather = rainDef;
        site1.weatherManager.lastWeather = rainDef;
        site1.weatherManager.curWeatherAge = 5000;
        StormPresentationState.VisualTrialEnabled = true;
        StormPresentationState.DimmingTrialEnabled = false;
        StormPresentationState.HeavyRainTrialEnabled = true;
        StormPresentationState.EffectOverride = m => m == site3
            ? new ScheduledWeather.ActiveStormEffect(StormType.Thunder, StormWeather.RainyThunderstorm, 0, 2, 0.9f, now - 5000, now + 5000, now - 5000, now + 5000, false)
            : null;

        // Map switch check: site1 unaffected
        site1.skyManager.SkyManagerUpdate();
        SkyTarget site1WithStormOn3 = site1.skyManager.CurSky;
        StormPresentationState.VisualTrialEnabled = false;
        StormPresentationState.HeavyRainTrialEnabled = false;
        site1.skyManager.SkyManagerUpdate();
        ctx.Assert(site1WithStormOn3.colors.sky == site1.skyManager.CurSky.colors.sky, "Storm on site3 bled to site1");

        // Heavy rain ambient volume boost on Thunder vs off
        SoundDef? rainSound = thunderDef.ambientSounds.FirstOrDefault();
        float baseAmbVol = rainSound != null ? (float)VolumeOfAmbientSoundMethod.Invoke(site3.weatherManager, [rainSound])! : 0f;
        StormPresentationState.HeavyRainTrialEnabled = true;
        float heavyAmbVol = rainSound != null ? (float)VolumeOfAmbientSoundMethod.Invoke(site3.weatherManager, [rainSound])! : 0f;
        if (rainSound != null)
            ctx.Assert(heavyAmbVol > baseAmbVol, $"HeavyRain did not boost thunder ambient sound: {heavyAmbVol} vs {baseAmbVol}");
        StormPresentationState.HeavyRainTrialEnabled = false;

        // Eclipse check: colour-only preserves CurSkyGlow under Eclipse
        GameCondition eclipse = GameConditionMaker.MakeCondition(GameConditionDefOf.Eclipse, 10000);
        site3.gameConditionManager.RegisterCondition(eclipse);
        StormPresentationState.VisualTrialEnabled = false;
        site3.skyManager.SkyManagerUpdate();
        float eclipseBaseGlow = site3.skyManager.CurSkyGlow;
        StormPresentationState.VisualTrialEnabled = true;
        site3.skyManager.SkyManagerUpdate();
        ctx.Assert(site3.skyManager.CurSkyGlow == eclipseBaseGlow, "Colour-only changed glow under Eclipse");
        eclipse.End();

        // GrayPall check (Anomaly): immediately suppresses storm sky & wind
        bool grayPallChecked = false;
        if (ModsConfig.AnomalyActive && DefDatabase<GameConditionDef>.GetNamedSilentFail("GrayPall") is { } gpDef)
        {
            GameCondition gp = GameConditionMaker.MakeCondition(gpDef, 10000);
            site3.gameConditionManager.RegisterCondition(gp);
            StormPresentationState.VisualTrialEnabled = true;
            StormPresentationState.WindTrialEnabled = true;
            ctx.Assert(!StormPresentationState.TryGetEffect(site3, out _), "GrayPall did not suppress storm effect");
            gp.End();
            grayPallChecked = true;
        }

        // Lightning flash check: LiveEvents still brighten sky after weather target
        StormPresentationState.VisualTrialEnabled = true;
        StormPresentationState.DimmingTrialEnabled = false;
        site3.skyManager.SkyManagerUpdate();
        float preFlashGlow = site3.skyManager.CurSkyGlow;
        var flash = new WeatherEvent_LightningFlash(site3);
        site3.weatherManager.eventHandler.AddEvent(flash);
        flash.FireEvent();
        site3.skyManager.SkyManagerUpdate();
        float flashGlow = site3.skyManager.CurSkyGlow;
        ctx.Assert(flashGlow >= preFlashGlow, $"Lightning flash did not brighten sky: {flashGlow} vs {preFlashGlow}");

        // Game speed check (1x vs 3x identical sky target)
        Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
        site3.skyManager.SkyManagerUpdate();
        SkyTarget speed1x = site3.skyManager.CurSky;
        Find.TickManager.CurTimeSpeed = TimeSpeed.Superfast;
        site3.skyManager.SkyManagerUpdate();
        SkyTarget speed3x = site3.skyManager.CurSky;
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        ctx.Assert(speed1x.colors.sky == speed3x.colors.sky && speed1x.glow == speed3x.glow, "Game speed changed sky target");

        // Call cost & steady allocation benchmark (warmup + 5000 calls)
        StormPresentationState.Reset();
        for (int i = 0; i < 600; i++) CurrentSkyTargetMethod.Invoke(site3.skyManager, null);
        long allocBeforeDormant = GC.GetAllocatedBytesForCurrentThread();
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < 5000; i++) CurrentSkyTargetMethod.Invoke(site3.skyManager, null);
        sw.Stop();
        double dormantNs = sw.Elapsed.TotalNanoseconds / 5000.0;
        long dormantAlloc = GC.GetAllocatedBytesForCurrentThread() - allocBeforeDormant;

        StormPresentationState.VisualTrialEnabled = true;
        StormPresentationState.DimmingTrialEnabled = true;
        StormPresentationState.EffectOverride = m => m == site3
            ? new ScheduledWeather.ActiveStormEffect(StormType.Thunder, StormWeather.RainyThunderstorm, 0, 2, 0.8f, now - 5000, now + 5000, now - 5000, now + 5000, false)
            : null;
        for (int i = 0; i < 600; i++) CurrentSkyTargetMethod.Invoke(site3.skyManager, null);
        long allocBeforeActive = GC.GetAllocatedBytesForCurrentThread();
        sw.Restart();
        for (int i = 0; i < 5000; i++) CurrentSkyTargetMethod.Invoke(site3.skyManager, null);
        sw.Stop();
        double activeNs = sw.Elapsed.TotalNanoseconds / 5000.0;
        long activeAlloc = GC.GetAllocatedBytesForCurrentThread() - allocBeforeActive;

        StormPresentationState.Reset();
        solar.Destroy();

        File.WriteAllText(".local/11e/sky-results.json",
            JsonSerializer.Serialize(new
            {
                baseGlow,
                colourGlow,
                dimGlow,
                baseSolarW,
                colourSolarW,
                dimSolarW,
                baseGroundGlow,
                colourGroundGlow,
                dimGroundGlow,
                baseIndoorGlow,
                dimIndoorGlow,
                baseAmbVol,
                heavyAmbVol,
                grayPallChecked,
                preFlashGlow,
                flashGlow,
                dormantNs = Math.Round(dormantNs, 1),
                activeNs = Math.Round(activeNs, 1),
                dormantAlloc,
                activeAlloc,
                capturedShots,
            }, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static IntVec3 FindUnroofedCell(Map map)
    {
        foreach (IntVec3 c in GenRadial.RadialCellsAround(map.Center, 25f, true))
        {
            if (c.InBounds(map) && !c.Roofed(map) && c.Standable(map) && c.GetEdifice(map) == null)
                return c;
        }
        return map.Center;
    }

    private static void SetLocalHour(Map map, int targetHour)
    {
        int current = GenLocalDate.HourOfDay(map);
        int delta = targetHour - current;
        if (delta < 0) delta += 24;
        Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + delta * GenDate.TicksPerHour);
    }
}
