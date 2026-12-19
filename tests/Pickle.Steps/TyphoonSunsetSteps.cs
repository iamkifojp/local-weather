using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorks.Pickle;
using UnityEngine;
using Verse;
using static PlanetsmithLocalWeather.StormSchedule;

namespace PlanetsmithLocalWeather.Tests;

public static partial class StormScheduleSteps
{
    [Then("I compare the ordinary and red sunset at the same colony", TimeoutSeconds = 120)]
    public static async Task CompareSunsets(PickleContext ctx)
    {
        if (!UnityData.IsInMainThread) await ctx.WaitFrames(1);
        var map = MapAt(Coast);
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        map.weatherManager.curWeather = map.weatherManager.lastWeather = Def("Clear");
        map.weatherManager.curWeatherAge = 5000;
        int dusk = SunsetInHint(map);
        ctx.Require(dusk > 0, "No complete sunset inside a real typhoon hint");
        var def = ThingDefOf.SolarGenerator;
        var open = GenRadial.RadialCellsAround(map.Center, 16f, true).First(c =>
            GenAdj.OccupiedRect(c, Rot4.North, def.size).All(cell => cell.InBounds(map) &&
                !cell.Roofed(map) && cell.Standable(map) && cell.GetEdifice(map) == null && !cell.Fogged(map)));
        var panel = GenSpawn.Spawn(def, open, map).TryGetComp<CompPowerPlantSolar>();
        var dir = Path.GetFullPath(".local/11i/sunset");
        Directory.CreateDirectory(dir);
        var settings = LocalWeatherMod.Settings;
        var capture = new Harmony("iamkifojp.planetsmithlocalweather.tests.sunset");
        bool original = settings.StormColours;
        bool screenshot = Find.ScreenshotModeHandler.Active;
        try
        {
            int changed = 0;
            float maxGlow = 0, maxWatts = 0;
            for (int i = -Hour / 2; i <= Hour / 2; i++)
            {
                Find.TickManager.DebugSetTicksGame(dusk + i - GameOffset);
                var off = Read(false);
                var on = Read(true);
                maxGlow = Math.Max(maxGlow, Math.Abs(on.glow - off.glow));
                maxWatts = Math.Max(maxWatts, Math.Abs(on.watts - off.watts));
                if (on.sky != off.sky) changed++;
                if (i % (Hour / 4) == 0)
                    Log.Message($"[Sunset] deltaTicks={i} glow={off.glow:R}/{on.glow:R} watts={off.watts:R}/{on.watts:R} sky={off.sky}/{on.sky}");
            }
            Log.Message($"[Sunset] tile={map.Tile} dusk={dusk} pairs={Hour + 1} changed={changed} maxGlow={maxGlow:R} maxWatts={maxWatts:R}");
            ctx.Assert(maxGlow == 0 && maxWatts == 0 && changed > Hour * .9f, "Sunset glow, power or colour mismatch");
            // Pickle fast mode advances the simulation even when the game is paused.
            // Allow rendering frames but keep the clock and colony fixed for the pair.
            capture.Patch(AccessTools.Method(typeof(TickManager), nameof(TickManager.DoSingleTick)),
                prefix: new HarmonyMethod(typeof(StormScheduleSteps), nameof(FreezeSunset)));
            SetAbs(dusk);
            Current.Game.CurrentMap = map;
            Find.CameraDriver.JumpToCurrentMapLoc(open);
            Find.CameraDriver.SetRootPosAndSize(open.ToVector3Shifted(), 18f);
            Find.ScreenshotModeHandler.Active = true;
            foreach (bool tint in new[] { false, true })
            {
                var sample = Read(tint);
                ctx.Require(sample.watts > 0 && (TyphoonNotice.Read(map).Signs & TyphoonSigns.Sunset) != 0,
                    "Expected the sunset sign and a generating panel in both modes");
                await ctx.WaitFrames(20);
                ctx.Require(GenTicks.TicksAbs == dusk, "Capture time changed");
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, tint ? "red.png" : "ordinary.png"));
                await ctx.WaitFrames(8);
            }
        }
        finally
        {
            capture.UnpatchAll(capture.Id);
            settings.StormColours = original;
            Find.ScreenshotModeHandler.Active = screenshot;
        }

        (float glow, float watts, Color sky) Read(bool enabled)
        {
            settings.StormColours = enabled;
            map.skyManager.SkyManagerUpdate();
            panel.UpdateDesiredPowerOutput();
            return (map.skyManager.CurSkyGlow, panel.PowerOutput, map.skyManager.CurSky.colors.sky);
        }
    }

    private static bool FreezeSunset() => false;

    private static int SunsetInHint(Map map)
    {
        foreach (var pass in TileTyphoons.Reaching(map.Tile, First, Last))
        {
            long from = Math.Max(pass.Formed, pass.Arrival - 36 * Hour);
            for (long t = from + Hour; t < pass.Warning - Hour; t += Hour / 4)
            {
                int tick = (int)t;
                if (!GenCelestial.IsDaytime(GenCelestial.CelestialSunGlow(map, tick)) ||
                    GenCelestial.IsDaytime(GenCelestial.CelestialSunGlow(map, tick + Hour / 4))) continue;
                while (GenCelestial.IsDaytime(GenCelestial.CelestialSunGlow(map, tick))) tick++;
                SetAbs(tick);
                if (TyphoonNotice.SunsetWeight(map) == 1f) return tick;
            }
        }
        return 0;
    }
}
