using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using HarmonyLib;
using LocalWeatherReleaseChecks;
using RimWorld;
using RimWorks.Pickle;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

public static partial class StormPresentationSteps
{
    private static void Pin(Map map, StormType type, StormWeather weather, int stage, int count, float strength)
    {
        int now = GenTicks.TicksAbs;
        StormPresentationState.EffectOverride = m => m == map
            ? new ScheduledWeather.ActiveStormEffect(type, weather, stage, count, strength,
                now - 30000, now + 30000, now - 20000, now + 20000,
                type is StormType.Marine or StormType.CoastalSnow)
            : null;
    }

    private static (float Before, float Peak) VerifyNightFlash(PickleContext ctx, Map map)
    {
        SetLocalHour(map, 0);
        map.weatherManager.curWeather = map.weatherManager.lastWeather = WeatherDef.Named("RainyThunderstorm");
        Pin(map, StormType.Thunder, StormWeather.RainyThunderstorm, 0, 2, 0.9f);
        StormPresentationState.VisualTrialEnabled = true;
        StormPresentationState.DimmingTrialEnabled = false;
        map.skyManager.SkyManagerUpdate();
        float before = map.skyManager.CurSkyGlow;
        ctx.Require(before < 0.5f && StormPresentationState.CurrentVisual(map).Tint.BlendWeight > 0f,
            $"Expected tinted night before flash, glow {before}");
        var flash = new WeatherEvent_LightningFlash(map);
        map.weatherManager.eventHandler.AddEvent(flash);
        flash.FireEvent();
        // A new flash starts at zero brightness and reaches full strength on tick three.
        for (int i = 0; i < 3; i++) flash.WeatherEventTick();
        map.skyManager.SkyManagerUpdate();
        float peak = map.skyManager.CurSkyGlow;
        ctx.Assert(peak > before, $"Storm lightning failed to brighten the sky: {before} to {peak}");
        map.weatherManager.eventHandler.LiveEventsListForReading.Remove(flash);
        map.skyManager.SkyManagerUpdate();
        ctx.Assert(map.skyManager.CurSkyGlow == before, "Night did not recover after flash");
        return (before, peak);
    }

    private static List<double>? drawMicros;
    private static void BeginDraw(out long __state) => __state = Stopwatch.GetTimestamp();
    private static void EndDraw(long __state) => drawMicros?.Add(Stopwatch.GetElapsedTime(__state).TotalMicroseconds);

    private static async Task<object> MeasureDraw(PickleContext ctx, string shot)
    {
        // Time the real draw including the mod postfix. Alternate order to limit warmup bias.
        List<double>[] cpu = [new(128), new(128)];
        List<double>[] frames = [new(), new()];
        foreach (int mode in new[] { 0, 1, 1, 0 })
        {
            StormPresentationState.VisualTrialEnabled = mode == 1;
            await ctx.WaitFrames(8);
            drawMicros = cpu[mode];
            for (int i = 0; i < 4; i++)
            {
                long start = Stopwatch.GetTimestamp();
                await ctx.WaitFrames(12);
                frames[mode].Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds / 12);
            }
            drawMicros = null;
        }
        static double Median(List<double> v)
        {
            v.Sort();
            return (v[(v.Count - 1) / 2] + v[v.Count / 2]) / 2;
        }
        object Stats(int mode)
        {
            var samples = cpu[mode];
            ctx.Require(samples.Count > 0, $"No weather draws recorded for {shot}");
            return new { calls = samples.Count, medianUs = Median(samples),
                p95Us = samples[(int)(0.95 * samples.Count)], medianFrameMs = Median(frames[mode]) };
        }
        return new { shot, off = Stats(0), on = Stats(1) };
    }

    // Feed the same solar generator into a real battery with a fixed load, isolated from colony consumers.
    private static object SolarCharge(PickleContext ctx, Map map)
    {
        SetLocalHour(map, 9);
        int start = GenTicks.TicksGame;
        map.weatherManager.curWeather = map.weatherManager.lastWeather = WeatherDef.Named("Rain");
        var open = FindUnroofedCell(map);
        var panel = GenSpawn.Spawn(ThingDefOf.SolarGenerator, open, map);
        var solar = panel.TryGetComp<CompPowerPlantSolar>();
        var cell = GenSpawn.Spawn(DefDatabase<ThingDef>.GetNamed("Battery"), open + new IntVec3(8, 0, 0), map);
        var battery = cell.TryGetComp<CompPowerBattery>();
        const int duration = 6 * GenDate.TicksPerHour;
        const float loadW = 900f;
        var rows = new List<object>();
        var glow = new float[duration];
        var watts = new float[duration];
        var ground = new float[duration];
        float[] end = new float[3];
        Pin(map, StormType.Marine, StormWeather.Rain, 1, 3, 0.8f);
        for (int mode = 0; mode < 3; mode++)
        {
            StormPresentationState.VisualTrialEnabled = mode != 0;
            StormPresentationState.DimmingTrialEnabled = mode == 2;
            battery.SetStoredEnergyPct(0.5f);
            double energyWd = 0;
            int dark = 0, overlit = 0, parityErrors = 0;
            for (int i = 0; i < duration; i++)
            {
                Find.TickManager.DebugSetTicksGame(start + i);
                map.skyManager.SkyManagerUpdate();
                solar.UpdateDesiredPowerOutput();
                float w = solar.PowerOutput;
                float g = map.skyManager.CurSkyGlow;
                float light = map.glowGrid.GroundGlowAt(open);
                if (mode == 0) (glow[i], watts[i], ground[i]) = (g, w, light);
                if (mode == 1 && (glow[i] != g || watts[i] != w || ground[i] != light)) parityErrors++;
                if (light <= 0.3f) dark++;
                if (light > 0.9f) overlit++;
                energyWd += w / GenDate.TicksPerDay;
                float net = (w - loadW) / GenDate.TicksPerDay;
                if (net >= 0) battery.AddEnergy(net);
                else battery.DrawPower(Math.Min(battery.StoredEnergy, -net));
                battery.CompTick();
            }
            ctx.Assert(parityErrors == 0, $"Colour-only changed solar or light on {parityErrors} ticks");
            end[mode] = battery.StoredEnergy;
            rows.Add(new { mode, energyWd, endWd = end[mode], dark, overlit, parityErrors });
        }
        ctx.Assert(end[0] == end[1] && end[2] < end[1], $"Unexpected battery charge {string.Join(", ", end)}");
        panel.Destroy();
        cell.Destroy();
        return new { startHour = 9, duration, loadW, rows };
    }

    [Then("I measure storm nights, overlay frame cost and solar battery charging", TimeoutSeconds = 300)]
    public static async Task MeasureLight(PickleContext ctx)
    {
        string dir = Path.GetFullPath(Path.Combine(".local/11e", StormFixtureBaseline.RequireValidatedProfileTag(ctx)));
        Directory.CreateDirectory(dir);
        Map Site(string code) => Find.Maps.Single(m => m.Tile.tileId == StormFixtureBaseline.DevSites.Single(s => s.Code == code).TileId);
        Map marine = Site("3");
        ScheduledWeather.TrialEnabled = false;
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        var timing = new Harmony("iamkifojp.planetsmithlocalweather.tests.draw");
        var draws = new List<object>();
        var nights = new List<object>();
        try
        {
            timing.Patch(AccessTools.Method(typeof(WeatherManager), "DrawAllWeather"),
                prefix: new HarmonyMethod(typeof(StormPresentationSteps), nameof(BeginDraw)),
                postfix: new HarmonyMethod(typeof(StormPresentationSteps), nameof(EndDraw))
                    { after = ["iamkifojp.planetsmithlocalweather"], priority = Priority.Last });
            Find.ScreenshotModeHandler.Active = true;
            foreach (var cap in Captures(marine, Site("4b"), Site("6")))
            {
                if (cap.WeatherDefName == "Clear") continue;
                StormPresentationState.Reset();
                Map map = cap.TargetMap;
                Current.Game.CurrentMap = map;
                SetLocalHour(map, 0);
                map.weatherManager.curWeather = map.weatherManager.lastWeather = WeatherDef.Named(cap.WeatherDefName);
                map.weatherManager.curWeatherAge = 5000;
                Find.CameraDriver.JumpToCurrentMapLoc(map.Center);
                Find.CameraDriver.SetRootPosAndSize(map.Center.ToVector3Shifted(), 22f);
                map.skyManager.SkyManagerUpdate();
                float off = map.skyManager.CurSkyGlow;
                if (cap.Type is { } type)
                {
                    Pin(map, type, cap.Weather, cap.Stage, cap.StageCount, 0.85f);
                    StormPresentationState.VisualTrialEnabled = true;
                    StormPresentationState.SandstormVariantOverride = cap.SandstormVariant;
                    ctx.Assert(StormPresentationState.CurrentVisual(map).Tint.BlendWeight > 0f, $"Inactive {cap.Key}");
                }
                map.skyManager.SkyManagerUpdate();
                float on = map.skyManager.CurSkyGlow;
                ctx.Assert(off == on, $"Night glow changed for {cap.Key}");
                nights.Add(new { cap.Key, off, on });
                await ctx.WaitFrames(5);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, cap.Key + ".png"));
                await ctx.WaitFrames(4);
                if (cap.Key is "storm-thunder" or "storm-inland_snow" or "storm-dust")
                    draws.Add(await MeasureDraw(ctx, cap.Key));
            }
            StormPresentationState.Reset();
            Current.Game.CurrentMap = marine;
            var battery = SolarCharge(ctx, marine);
            var (before, peak) = VerifyNightFlash(ctx, marine);
            File.WriteAllText(Path.Combine(dir, "light.json"), JsonSerializer.Serialize(
                new { nights, draws, battery, before, peak }, new JsonSerializerOptions { WriteIndented = true }));
        }
        finally
        {
            drawMicros = null;
            timing.UnpatchAll(timing.Id);
            Find.ScreenshotModeHandler.Active = false;
            StormPresentationState.Reset();
        }
    }
}
