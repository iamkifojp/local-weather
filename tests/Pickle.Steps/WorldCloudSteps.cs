// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using Planetsmith;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;
using Verse.Profile;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>5D-4: one look at the clouds on the world map, from the ship, from a colony and as from space.</summary>
[PickleSteps]
public static class WorldCloudSteps
{
    private const int Coast = 72375;
    private const string Folder = ".local/atmosphere/5d/clouds/game";
    private static bool started, devMode;

    [AfterScenario]
    public static void Cleanup()
    {
        if (!started)
            return;
        started = false;
        WorldCloudLayer.SightKm = WorldCloudLayer.UsualSightKm;
        LocalWeatherMod.Settings.NewWeather = false;
        if (Current.Game != null) ColonyWeather.Switch(false);
        Prefs.DevMode = devMode;
        if (Find.ScreenshotModeHandler is { } hidden)
            hidden.Active = false;
    }

    [Given("the ship looks down on a planet with the new weather", TimeoutSeconds = 280)]
    public static async Task Ship(PickleContext ctx)
    {
        (started, devMode) = (true, Prefs.DevMode);
        Prefs.DevMode = false;
        StormSwitches.TestsDecide = false;
        Directory.CreateDirectory(Folder);
        await ctx.WaitUntil(() => !LongEventHandler.AnyEventNowOrWaiting, 30f);
        Game? previous = Current.Game;
        var settings = PlanetsmithWorldParameters.Pending;
        LongEventHandler.QueueLongEvent(() =>
        {
            MemoryUtility.ClearAllMapsAndWorld();
            Rand.PushState(5122);
            try
            {
                Current.ProgramState = ProgramState.Entry;
                Current.Game = new Game { InitData = new GameInitData(), Scenario = ScenarioDefOf.Crashlanded.scenario };
                Find.Scenario.PreConfigure();
                Current.Game.storyteller = new Storyteller(StorytellerDefOf.Cassandra, DifficultyDefOf.Easy);
                PlanetsmithWorldParameters.Pending = new PlanetsmithWorldSettings { isSeaLevelControlEnabled = true, targetLandFraction = .3f };
                Current.Game.World = WorldGenerator.GenerateWorld(1f, "local-weather-11-dev", OverallRainfall.Normal,
                    OverallTemperature.Normal, OverallPopulation.Normal, LandmarkDensity.Normal);
            }
            finally
            {
                Rand.PopState();
                PlanetsmithWorldParameters.Pending = settings;
            }
        }, "GeneratingWorld", false, null);
        await ctx.WaitUntil(() => Current.Game != null && !ReferenceEquals(Current.Game, previous) && Find.World != null && !LongEventHandler.AnyEventNowOrWaiting, 200f);
        LocalWeatherMod.Settings!.NewWeather = true;
        Find.GameInitData.startingSeason = Season.Fall;
        Find.GameInitData.startingTile = new PlanetTile(Coast);
        Find.WindowStack.Add(new Page_SelectStartingSite());
        await ctx.WaitUntil(() => WorldRendererUtility.WorldSelected && Find.WorldInterface.everReset, 30f);
        await ctx.WaitUntil(() => WorldCloudLayer.ShowsAll, 40f);
        Log.Message($"[5D-4] ship: worked out in {WorldCloudLayer.Took.WorkMs:F0} ms, put on screen in {WorldCloudLayer.Took.ShowMs:F1} ms");
    }

    [Then("the whole planet's clouds are photographed from the ship", TimeoutSeconds = 120)]
    public static async Task ShipPictures(PickleContext ctx)
    {
        var storms = LiveTyphoonMap.BeforeLanding(GenTicks.TicksAbs)!;
        foreach (Season season in new[] { Season.Summer, Season.Fall, Season.Winter, Season.Spring })
        {
            Find.GameInitData.startingSeason = season;
            if ((storms = LiveTyphoonMap.BeforeLanding(GenTicks.TicksAbs)!).Count > 0)
                break;
        }
        Vector3 look = Way(new(Coast));
        float most = 0f;
        foreach (MapStorm storm in storms)
            if (storm.At(GenTicks.TicksAbs, out Vector3 centre, out float strength, out _, out _) && strength > most)
                (look, most) = (centre, strength);
        Log.Message($"[5D-4] {storms.Count} typhoons, strongest {most:F2}");
        PlanetTile below = Nearest(look);
        await Shoot(ctx, "1-ship-far", below, 900f, hide: false);
        await Shoot(ctx, "2-ship-typhoon", below, 380f);
        await Shoot(ctx, "3-ship-site", new(Coast), 200f, hide: false);
        await Shoot(ctx, "4-ship-north", Nearest(new Vector3(.5f, .75f, -.45f)), 600f);
        await Frames(ctx, "ship, clouds on");
    }

    [Then("a colony sees its own circle of cloud before a typhoon", TimeoutSeconds = 280)]
    public static async Task Colony(PickleContext ctx)
    {
        LongEventHandler.QueueLongEvent(() =>
        {
            Find.WindowStack.TryRemove(typeof(Page_SelectStartingSite), doCloseSound: false);
            Find.GameInitData.startingTile = new PlanetTile(Coast);
            Find.GameInitData.mapSize = 150;
            Find.Scenario.PostIdeoChosen();
            PageUtility.InitGameStart();
        }, null, false, GameAndMapInitExceptionHandlers.ErrorWhileGeneratingMap);
        await ctx.WaitUntil(() => Current.ProgramState == ProgramState.Playing && !LongEventHandler.AnyEventNowOrWaiting && Find.CurrentMap != null && LiveAtmosphere.Active, 200f);
        await ctx.WaitTicks(2);
        ctx.Require(AtmosphereColonies.Controls(Find.CurrentMap, out var source), "The new weather does not run the colony");
        long hour = GenTicks.TicksAbs / 2500 + 40;
        while (source!.Covers(hour * 2500) && !source.HourAt(hour * 2500).InTyphoon)
            hour++;
        ctx.Require(source.Covers(hour * 2500), "No typhoon this year");
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        foreach (var (name, at, height) in new[] { ("5-colony-10h-before", hour - 10, 130f), ("6-colony-10h-before-far", hour - 10, 260f), ("7-colony-inside", hour + 6, 130f) })
        {
            Find.TickManager.DebugSetTicksGame((int)(GenTicks.TicksGame + at * 2500 + 1200 - GenTicks.TicksAbs));
            CameraJumper.TryShowWorld();
            await ctx.WaitUntil(() => WorldRendererUtility.WorldSelected, 10f);
            Find.MainTabsRoot.EscapeCurrentTab(playSound: false);
            await Shoot(ctx, name, new(Coast), height, hide: false);
            var m = source.HourAt(GenTicks.TicksAbs);
            Log.Message($"[5D-4] {name}: hour {at}, colony sky low {m.Low:F2} middle {m.Mid:F2} high {m.High:F2} {CloudTypes.Leading(m)}, " +
                $"picture {WorldCloudLayer.Took.WorkMs:F0} ms, shown {WorldCloudLayer.Took.ShowMs:F1} ms");
        }
        ctx.Assert(WorldCloudLayer.ShowsCircle(new(Coast)), "A colony should see only its own circle");
        await Frames(ctx, "colony, clouds on");
        LocalWeatherAPI.CloudSightKm = 0;
        await ctx.WaitFrames(60);
        ctx.Assert(!WorldCloudLayer.ShowsCircle(new(Coast)), "The colony's cloud circle stayed visible at zero sight");
        await Frames(ctx, "colony, clouds hidden");
        LocalWeatherAPI.CloudSightKm = WorldCloudLayer.UsualSightKm;
        await ctx.WaitUntil(() => WorldCloudLayer.ShowsCircle(new(Coast)), 10f);
    }

    [Then("the whole planet shows when sight is unlimited", TimeoutSeconds = 120)]
    public static async Task Everything(PickleContext ctx)
    {
        LocalWeatherAPI.CloudSightKm = 2000;
        await ctx.WaitUntil(() => WorldCloudLayer.ShowsAll, 30f);
        bool sun = Find.PlaySettings.usePlanetDayNightSystem;
        Find.PlaySettings.usePlanetDayNightSystem = false;
        await Shoot(ctx, "8-all-no-night", new(Coast), 700f);
        Find.PlaySettings.usePlanetDayNightSystem = true;
        await Shoot(ctx, "9-all-with-night", new(Coast), 700f);
        Find.PlaySettings.usePlanetDayNightSystem = sun;
        await Frames(ctx, "whole planet, clouds on");
        if (Find.WorldGrid.PlanetLayers.Values.FirstOrDefault(l => l.Def.isSpace) is { } orbit)
        {
            PlanetLayer.Selected = orbit;
            await Shoot(ctx, "10-from-orbit", new(Coast), 500f, hide: false);
            PlanetLayer.Selected = Find.WorldGrid.Surface;
        }
        ctx.Assert(WorldCloudLayer.ShowsAll, "The clouds stopped");
    }

    private static Vector3 Way(PlanetTile tile) => Find.WorldGrid.Surface.GetTileCenter(tile).normalized;

    private static PlanetTile Nearest(Vector3 way)
    {
        way = way.normalized;
        return new(Enumerable.Range(0, Find.WorldGrid.Surface.TilesCount).Where(i => i % 7 == 0).MaxBy(i => Vector3.Dot(Way(new(i)), way)));
    }

    private static async Task Frames(PickleContext ctx, string name)
    {
        var times = new float[120];
        for (int i = 0; i < times.Length; i++)
        {
            await ctx.WaitFrames(1);
            times[i] = Time.unscaledDeltaTime * 1000f;
        }
        Array.Sort(times);
        Log.Message($"[5D-4] frames, {name}: middle {times[60]:F1} ms, slowest {times[^1]:F1} ms");
    }

    private static async Task Shoot(PickleContext ctx, string name, PlanetTile over, float height, bool hide = true)
    {
        Messages.Clear();
        Find.ScreenshotModeHandler.Active = hide;
        Find.WorldCameraDriver.JumpTo(over);
        // Long enough for a new picture to fade in.
        float until = Time.realtimeSinceStartup + 4f;
        while (Time.realtimeSinceStartup < until)
        {
            Find.WorldCameraDriver.altitude = height;
            AccessTools.Field(typeof(WorldCameraDriver), "desiredAltitude").SetValue(Find.WorldCameraDriver, height);
            await ctx.WaitFrames(1);
        }
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(Path.Combine(Folder, name + ".png")));
        await ctx.WaitFrames(5);
        Find.ScreenshotModeHandler.Active = false;
    }
}
