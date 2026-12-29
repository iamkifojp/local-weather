// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>5A-2: the sky panel on a live map, and the Learning Helper below it.</summary>
[PickleSteps]
public static class SkyHudSteps
{
    private const string Folder = ".local/atmosphere/5a/verify";
    private static readonly FieldInfo HelperRect = AccessTools.DeclaredField(typeof(LearningReadout), "windowRect");

    private static async Task Shoot(PickleContext ctx, string name)
    {
        Directory.CreateDirectory(Folder);
        string shot = Path.GetFullPath(Path.Combine(Folder, name + ".png"));
        File.Delete(shot);
        ScreenCapture.CaptureScreenshot(shot);
        await ctx.WaitUntil(() => File.Exists(shot) && new FileInfo(shot).Length > 0, 10f);
    }

    private static async Task Wait(PickleContext ctx, float seconds)
    {
        float until = Time.realtimeSinceStartup + seconds;
        await ctx.WaitUntil(() => Time.realtimeSinceStartup >= until, seconds + 10f);
    }

    private static float HelperTop => ((Rect)HelperRect.GetValue(Find.Tutor.learningReadout)!).y;

    private static void Tips(string when)
    {
        foreach (string tip in new[] { "WindTip", "SkyTip", "ThirdTip" })
            Log.Message($"[5A] {when} {tip}: " + ((string)AccessTools.DeclaredMethod(typeof(LiveSkyHud), tip).Invoke(null, null)!).Replace("\r", "").Replace("\n", " | "));
    }

    private static void Pass(int ticks)
    {
        for (int i = 0; i < ticks; i++)
            Find.TickManager.DoSingleTick();
    }

    [Then("the sky panel sits above the Learning Helper", TimeoutSeconds = 60)]
    public static async Task Docked(PickleContext ctx)
    {
        LocalWeatherMod.Settings.ResetSkyHudPosition();
        CameraJumper.TryHideWorld();
        Find.PlaySettings.showLearningHelper = true;
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        Pass(5);
        await ctx.WaitFrames(5);
        await Shoot(ctx, "docked");
        Tips("Docked");
        ctx.Assert(Mathf.Approximately(HelperTop, 86f), $"The Learning Helper starts at {HelperTop}, not 86.");
    }

    [Then("a heat wave takes the third box and gives it back", TimeoutSeconds = 60)]
    public static async Task HeatWave(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        GameCondition wave = GameConditionMaker.MakeCondition(GameConditionDefOf.HeatWave, 60000);
        map.gameConditionManager.RegisterCondition(wave);
        Pass(1);
        await ctx.WaitFrames(8);
        await Shoot(ctx, "warning-fading-in");
        await Wait(ctx, 2.5f);
        await Shoot(ctx, "warning");
        Tips("Heat wave");
        wave.End();
        Pass(1);
        await Wait(ctx, 1.2f);
        await Shoot(ctx, "warning-over");
    }

    [Then("rain shows in the sky and the third box", TimeoutSeconds = 150)]
    public static async Task Rain(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        ctx.Require(AtmosphereColonies.Controls(map, out WeatherSource? source), "No live weather.");
        int from = GenTicks.TicksAbs / 2500 + 1;
        bool Wet(int h) => source!.HourAt(h * 2500L).Falling != FallingKind.None;
        int hour = Enumerable.Range(from + 5, 1000).FirstOrDefault(h => Enumerable.Range(h - 5, 5).All(d => !Wet(d)) && Enumerable.Range(h, 3).All(Wet));
        ctx.Require(hour > 0, "No rain after a dry spell.");
        Find.TickManager.DebugSetTicksGame(GenTicks.TicksGame + (hour - 4) * 2500 - GenTicks.TicksAbs);
        Pass(9000);
        await Wait(ctx, 1.2f);
        await Shoot(ctx, "dry");
        Tips("Dry");
        Pass(hour * 2500 + 200 - GenTicks.TicksAbs);
        await Wait(ctx, 1.2f);
        await Shoot(ctx, "rain-coming");
        Tips("Rain coming");
        ctx.Assert(LiveSkyHud.Falls == SkyPrecipVisual.None, $"The panel shows {LiveSkyHud.Falls} before the map does.");
        Pass(900);
        await Wait(ctx, 1.2f);
        await Shoot(ctx, "rain");
        ctx.Assert(LiveSkyHud.Falls != SkyPrecipVisual.None, "It rains on the map and the panel does not show it.");
        Tips("Rain");
    }

    [Then("a moved panel lets the Learning Helper go home", TimeoutSeconds = 60)]
    public static async Task Moved(PickleContext ctx)
    {
        (LocalWeatherMod.Settings.SkyHudX, LocalWeatherMod.Settings.SkyHudY) = (500f, 300f);
        await ctx.WaitFrames(5);
        await Shoot(ctx, "moved");
        ctx.Assert(Mathf.Approximately(HelperTop, 8f), $"The Learning Helper starts at {HelperTop}, not 8.");
        LocalWeatherMod.Settings.ResetSkyHudPosition();
    }

    [Then("the Weather tab shows the new icons", TimeoutSeconds = 60)]
    public static async Task Tab(PickleContext ctx)
    {
        PlanetTile tile = Find.CurrentMap.Tile;
        CameraJumper.TryShowWorld();
        await ctx.WaitFrames(3);
        Find.WorldSelector.ClearSelection();
        Find.WorldSelector.SelectedTile = tile;
        Find.WorldInterface.inspectPane.OpenTabType = typeof(WeatherTab);
        await Wait(ctx, 4f);
        await Shoot(ctx, "weather-tab");
        ctx.Assert(Mathf.Approximately(HelperTop, 8f), $"On the world map the Learning Helper starts at {HelperTop}, not 8.");
        CameraJumper.TryHideWorld();
        await ctx.WaitFrames(3);
    }

    [Then("clearing the box removes the sky panel", TimeoutSeconds = 60)]
    public static async Task Off(PickleContext ctx)
    {
        LocalWeatherMod.Settings.NewWeather = false;
        LiveAtmosphere.SettingsChanged();
        await ctx.WaitFrames(5);
        await Shoot(ctx, "off");
        ctx.Assert(!AtmospherePatches.Installed && Mathf.Approximately(HelperTop, 8f), $"Something is left. The Learning Helper starts at {HelperTop}.");
    }
}
