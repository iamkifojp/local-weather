// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>5D-5: what a player reads before landing and during a typhoon, against the weather the colony gets.</summary>
[PickleSteps]
public static class Forecast5D5Steps
{
    private const int Hour = 2500;
    private const string Folder = ".local/atmosphere/5d/final";
    private static PlanetTile site;
    private static ulong stormId;
    private static long arrival;
    private static bool strong, lessons;

    [AfterScenario]
    public static void Cleanup()
    {
        if (!site.Valid)
            return;
        site = PlanetTile.Invalid;
        Prefs.AdaptiveTrainingEnabled = lessons;
    }

    private static void Say(string text) => Log.Message("[5D-5] " + text.Replace("\n", " / "));

    [Then("the landing screen describes a coast with a typhoon on the way", TimeoutSeconds = 280)]
    public static async Task Landing(PickleContext ctx)
    {
        await ChooseCoast(ctx);
        var init = Find.GameInitData;
        var chosen = init.startingSeason;
        var surface = Find.WorldGrid.Surface;
        long landing = GenTicks.TicksAbs;
        string text = new StormPreview(site).Read();
        Say("ship says: " + text);
        string period = ((int)(arrival - landing)).ToStringTicksToPeriod(allowSeconds: false);
        ctx.Assert(text.Contains((strong ? "LocalWeather_LandingStrong" : "LocalWeather_LandingWeak").Translate(period)), "The landing text misses the typhoon: " + text);
        ctx.Assert(LiveTyphoonMap.BeforeLanding(landing)!.Count > 0, "No storm on the ship's map");

        await Tab(ctx, site, 300f);
        await Shot(ctx, "01-ship-typhoon-coast");
        await Frames(ctx, "ship, tab open");
        // Three unlike places, chosen by their own climate.
        PlanetTile Find1(Func<int, bool> ok) => new(Enumerable.Range(0, surface.TilesCount).First(i => i % 11 == 0 && !surface.Tiles[i].WaterCovered && ok(i) && TileFinder.IsValidTileForNewSettlement(new PlanetTile(i))));
        float[] damp = Planetsmith.Generation.PlanetsmithClimateCache.AridityIndex!, monsoon = Planetsmith.Generation.PlanetsmithClimateCache.MonsoonStrength!, inland = Planetsmith.Generation.PlanetsmithClimateCache.Continentality!;
        float Lat(int i) => Mathf.Abs(surface.LongLatOf(new PlanetTile(i)).y);
        foreach (var (name, tile) in new[]
        {
            ("02-ship-dry-inland", Find1(i => damp[i] < .2f && inland[i] > .5f && Lat(i) is > 15 and < 45)),
            ("03-ship-monsoon", Find1(i => monsoon[i] > .6f && damp[i] > .7f)),
            ("04-ship-cold-coast", Find1(i => damp[i] > 1f && inland[i] < .15f && Lat(i) is > 48 and < 60)),
        })
        {
            long asking = Stopwatch.GetTimestamp();
            await Tab(ctx, tile, 300f);
            Say($"{name} tile {tile.tileId}, ready after {Stopwatch.GetElapsedTime(asking).TotalMilliseconds:F0} ms with the camera, wet half starts {SiteForecast.Read(tile, out _)?.Live?.WetStart}");
            await Shot(ctx, name);
        }
        // 1.1 on the same screen, then back.
        LocalWeatherMod.Settings!.NewWeather = false;
        await Tab(ctx, site, 300f);
        ctx.Assert(!SiteForecast.Applies && !WorldCloudLayer.IsReady && TileTyphoons.BeforeLanding, "1.1 should speak on the ship with the box off");
        await Shot(ctx, "05-ship-box-off");
        LocalWeatherMod.Settings.NewWeather = true;
        await ctx.WaitUntil(() => LandingPlanet.Ready() != null && WorldCloudLayer.ShowsAll, 40f);
        (init.startingSeason, init.startingTile) = (chosen, site);
        ctx.Assert(GenTicks.TicksAbs == landing, "The landing date moved");
    }

    internal static async Task<(PlanetTile Tile, ulong Id, long Arrival)> ChooseCoast(PickleContext ctx)
    {
        Directory.CreateDirectory(Folder);
        lessons = Prefs.AdaptiveTrainingEnabled;
        Prefs.AdaptiveTrainingEnabled = false;
        var init = Find.GameInitData;
        var surface = Find.WorldGrid.Surface;
        // Settleable coasts only, so that all three signs are possible.
        List<(PlanetTile Tile, Vector3 Way)> coasts = [];
        for (int i = 0; i < surface.TilesCount; i += 2)
            if (!surface.Tiles[i].WaterCovered && surface.Tiles[i].hilliness <= Hilliness.LargeHills &&
                Enumerable.Range(0, surface.GetTileNeighborCount(new PlanetTile(i))).Any(n => surface.GetTileNeighbor(new PlanetTile(i), n).Tile.PrimaryBiome == BiomeDefOf.Ocean))
                coasts.Add((new(i), surface.GetTileCenter(new PlanetTile(i)).normalized));
        Say($"{coasts.Count} coasts to choose from");

        site = PlanetTile.Invalid;
        PlanetTile spare = PlanetTile.Invalid;
        Season chosen = default, spareSeason = default;
        int asked = 0, points = 0, near = 0;
        bool spareStrong = false;
        HashSet<(int, Season)> tried = [];
        // The ship's date belongs to the selected tile: its hemisphere sets the season and its longitude the hour.
        var north = coasts.First(t => surface.LongLatOf(t.Tile).y > 10).Tile;
        var south = coasts.First(t => surface.LongLatOf(t.Tile).y < -10).Tile;
        foreach (var (season, from) in new[] { Season.Fall, Season.Summer, Season.Winter, Season.Spring }.SelectMany(s => new[] { (s, north), (s, south) }))
        {
            init.startingSeason = season;
            init.startingTile = from;
            long when = GenTicks.TicksAbs;
            foreach (var storm in LandingPlanet.Ready()!.Storms((int)(when / GenDate.TicksPerYear)).Where(s => s.Start <= when && when + 40 * Hour < s.ShownEnd).ToList())
                for (long ahead = 40; ahead <= 114 && !site.Valid && when + ahead * Hour < storm.ShownEnd; ahead += 4)
                {
                    Direction c = storm.CentreAt(when + ahead * Hour);
                    Vector3 way = TileTyphoons.Direction(new Vector2((float)c.Longitude, (float)c.Latitude));
                    points++;
                    var (tile, at) = coasts.Where(t => !tried.Contains((t.Tile.tileId, season))).DefaultIfEmpty(coasts[0]).MaxBy(t => Vector3.Dot(t.Way, way));
                    if (Vector3.Dot(at, way) < Mathf.Cos(3f * Mathf.Deg2Rad))
                        continue;
                    near++;
                    tried.Add((tile.tileId, season));
                    if (!TileFinder.IsValidTileForNewSettlement(tile))
                        continue;
                    init.startingTile = tile;
                    long now = GenTicks.TicksAbs;
                    if (Math.Abs(now - when) > GenDate.TicksPerDay)
                        continue;
                    asked++;
                    if (LandingPlanet.Hours(tile, now) is not { } hours || TyphoonApproach.Within(hours, now, TyphoonWorldLayer.MostAhead).FirstOrDefault() is not { Arrival: > 0 } first ||
                        first.Arrival < now + 37 * Hour)
                        continue;
                    if (!spare.Valid || first.Strong && !spareStrong)
                        (spare, spareSeason, spareStrong) = (tile, season, first.Strong);
                    if (!first.Strong)
                        continue;
                    // Prefer one that also has a wetter half for the season letter.
                    float until = Time.realtimeSinceStartup + 5f;
                    RainYear? year = null;
                    while (Time.realtimeSinceStartup < until && (year = SiteForecast.Read(tile, out string? why)) == null && why == SiteForecast.Waiting)
                        await ctx.WaitFrames(1);
                    if (year?.Live?.WetStart != null)
                        (site, chosen) = (tile, season);
                }
            if (site.Valid)
                break;
        }
        if (!site.Valid)
            (site, chosen) = (spare, spareSeason);
        ctx.Require(site.Valid, $"No coast has a typhoon on the way ({points} storm places, {near} near a coast, {asked} asked)");
        (init.startingSeason, init.startingTile) = (chosen, site);
        long landing = GenTicks.TicksAbs;
        var coming = TyphoonApproach.Within(LandingPlanet.Hours(site, landing)!, landing, TyphoonWorldLayer.MostAhead).First();
        (stormId, arrival, strong) = (coming.Passage.Id, coming.Arrival, coming.Strong);
        Say($"{chosen}, tile {site.tileId} at {surface.LongLatOf(site)}, {site.Tile.PrimaryBiome.defName}, landing {landing}, storm {stormId} in {(arrival - landing) / (float)Hour:F1} h after {asked} asked");
        return (site, stormId, arrival);
    }

    [Then("the clouds thin out as the camera comes closer", TimeoutSeconds = 60)]
    public static async Task Zoom(PickleContext ctx)
    {
        Directory.CreateDirectory(Folder);
        PlanetTile tile = new(1276);
        Find.WorldSelector.ClearSelection();
        Find.WorldCameraDriver.JumpTo(tile);
        foreach (float height in new[] { 900f, 500f, 250f, 125f })
        {
            for (int i = 0; i < 60; i++)
            {
                Find.WorldCameraDriver.altitude = height;
                AccessTools.Field(typeof(WorldCameraDriver), "desiredAltitude").SetValue(Find.WorldCameraDriver, height);
                await ctx.WaitFrames(1);
            }
            Say($"zoom {height}: {Find.WorldCameraDriver.AltitudePercent:P0} of the way out");
            await Shot(ctx, $"zoom-{height:F0}");
        }
    }

    internal static async Task Settle(PickleContext ctx)
    {
        LongEventHandler.QueueLongEvent(() =>
        {
            Find.WindowStack.TryRemove(typeof(Page_SelectStartingSite), doCloseSound: false);
            Find.GameInitData.startingTile = site;
            Find.GameInitData.mapSize = 150;
            Find.Scenario.PostIdeoChosen();
            PageUtility.InitGameStart();
        }, null, false, GameAndMapInitExceptionHandlers.ErrorWhileGeneratingMap);
        await ctx.WaitUntil(() => Current.ProgramState == ProgramState.Playing && !LongEventHandler.AnyEventNowOrWaiting && Find.CurrentMap != null && LiveAtmosphere.Active, 200f);
        await ctx.WaitTicks(2);
        Map map = Find.CurrentMap;
        ctx.Require(AtmosphereColonies.Controls(map, out var source), "The new weather does not run the colony");
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        Find.WindowStack.Windows.OfType<Dialog_NodeTree>().ToList().ForEach(d => d.Close(false));
        Say($"landed at {GenTicks.TicksAbs}, {(arrival - GenTicks.TicksAbs) / (float)Hour:F1} h before; planet handed over: copy {LiveAtmosphere.Took.CopyMs:F0} ms, work {LiveAtmosphere.Took.WorkMs:F0} ms");
    }

    [Then("the colony there meets the same typhoon from first signs to passing", TimeoutSeconds = 290)]
    public static async Task Passage(PickleContext ctx)
    {
        await Settle(ctx);
        Map map = Find.CurrentMap;
        ctx.Require(AtmosphereColonies.Controls(map, out var source), "The new weather does not run the colony");
        var next = TyphoonApproach.Next(source!, arrival - Hour);
        ctx.Require(next is { } same && same.Passage.Id == stormId && same.Arrival == arrival && same.Strong == strong,
            $"The colony's typhoon is not the ship's: {next?.Passage.Id} at {next?.Arrival}, expected {stormId} at {arrival}");

        var quiet = new Alert_TyphoonSigns();
        var critical = new Alert_TyphoonWarning();
        string Told()
        {
            string s = quiet.GetReport().active ? "signs: " + quiet.GetLabel() : "", w = critical.GetReport().active ? "warning: " + critical.GetLabel() : "";
            return s + w == "" ? "nothing" : s + w;
        }
        Jump(arrival - 36 * Hour - 60);
        ctx.Assert(!quiet.GetReport().active && !critical.GetReport().active, "Signs before 36 hours: " + Told());

        // Every hour from the first signs to the warning.
        int cirrus = 0, day = 0, red = 0;
        long dusk = 0;
        for (long t = arrival - 36 * Hour + 30; t < arrival - 12 * Hour; t += Hour / 4)
        {
            Jump(t);
            if (t % Hour < Hour / 4)
                Tick(3);
            var (warn, signs) = TyphoonNotice.Read(map);
            ctx.Assert(warn == null, $"Warned {(arrival - t) / (float)Hour:F1} h ahead");
            var sky = source!.HourAt(t);
            if (GenCelestial.IsDaytime(GenCelestial.CelestialSunGlow(map, (int)t)))
            {
                day++;
                if (CloudTypes.High(sky) != CloudType.Clear && CloudTypes.Leading(sky) == CloudTypes.High(sky))
                    cirrus++;
            }
            float redness = TyphoonNotice.SunsetWeight(map);
            if (redness > .8f)
                (red, dusk) = (red + 1, t);
            if ((arrival - t) / Hour % 6 == 0 && t % Hour < Hour / 4)
                Say($"{(arrival - t) / (float)Hour:F1} h before: {Told()}; sky {CloudTypes.Leading(sky)}, high {sky.High:F2}, low {sky.Low:F2}, {map.weatherManager.curWeather.defName}");
        }
        Say($"high cloud leads in {cirrus} of {day} daylight quarter hours; full red sunset in {red}");

        Jump(arrival - 30 * Hour);
        Tick(120);
        ctx.Assert(quiet.GetReport().active, "No beach swells 30 hours ahead");
        await MapShot(ctx, map, "06-colony-signs");
        if (dusk > 0)
        {
            Jump(dusk);
            await MapShot(ctx, map, "07-colony-red-sunset");
        }
        var calm = Timed(600);

        Jump(arrival - 12 * Hour - 60);
        ctx.Assert(!critical.GetReport().active, "Warned early");
        Jump(arrival - 12 * Hour);
        ctx.Assert(critical.GetReport().active && !quiet.GetReport().active && critical.GetLabel().Contains("12 h"), "No warning at 12 hours: " + Told());
        ctx.Assert(TyphoonNotice.Read(map).Warning?.Id == stormId, "The warning names another storm");
        Jump(arrival - 10 * Hour);
        Tick(120);
        Dictionary<ulong, long> visible = [];
        Dictionary<ulong, MapStorm> storms = [];
        LiveTyphoonMap.AddTracked(map, visible, storms);
        ctx.Assert(storms.ContainsKey(stormId), "The warned storm is not on the world map");
        Say("10 h before: " + Told() + " / " + critical.GetExplanation());
        await MapShot(ctx, map, "08-colony-warning");
        CameraJumper.TryShowWorld();
        await ctx.WaitUntil(() => WorldRendererUtility.WorldSelected, 10f);
        await Tab(ctx, site, 180f);
        string outlook = new StormPreview(site).Read();
        Say("outlook: " + outlook);
        await Shot(ctx, "09-colony-world-map-and-tab");
        await Frames(ctx, "colony world map, tab open");

        CameraJumper.TryHideWorld();
        await ctx.WaitUntil(() => !WorldRendererUtility.WorldSelected, 10f);
        ctx.Assert(outlook.Contains("yphoon"), "The outlook misses a warned typhoon: " + outlook);
        long gone = arrival, worst = arrival;
        while (source!.Covers(gone) && gone < arrival + 96 * Hour && (source.HourAt(gone).InTyphoon || source.HourAt(gone + 3 * Hour).InTyphoon))
        {
            if (source.HourAt(gone).LocalMs > source.HourAt(worst).LocalMs)
                worst = gone;
            gone += Hour;
        }
        Jump(arrival + 60);
        ctx.Assert(!critical.GetReport().active && !quiet.GetReport().active, "Still warning after arrival: " + Told());
        ctx.Assert(source.HourAt(arrival + Hour).InTyphoon || source.HourAt(arrival).InTyphoon, "The typhoon did not arrive on time");
        Jump(worst - 200);
        Tick(400);
        var storm = Timed(600);
        Say($"worst {(worst - arrival) / Hour} h after arrival: {source.HourAt(worst).LocalMs:F0} m/s, {source.HourAt(worst).Mm:F1} mm/h, {map.weatherManager.curWeather.defName}; passes after {(gone - arrival) / Hour} h");
        await MapShot(ctx, map, "10-colony-in-typhoon");
        await Frames(ctx, "colony in the typhoon");
        Jump(gone + 2 * Hour);
        Tick(120);
        Say("after passing: " + Told() + $"; {map.weatherManager.curWeather.defName}");
        ctx.Assert(TyphoonNotice.Read(map).Warning?.Id != stormId, "Warning again after passing");
        Say($"ticks: before the storm middle {calm.Middle:F3} ms, slowest {calm.Slowest:F1}; in the storm middle {storm.Middle:F3}, slowest {storm.Slowest:F1}");
    }

    [Then("a season letter follows the site's own wetter half", TimeoutSeconds = 90)]
    public static async Task Letter(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        RainYear? year = null;
        await ctx.WaitUntil(() => (year = SiteForecast.Read(map.Tile, out string? why)) != null || why != SiteForecast.Waiting, 30f);
        if (year?.Live?.WetStart is not { } wet)
        {
            Say("letter: this site has no wetter half, so none is due");
            return;
        }
        const int twelfth = GenDate.TicksPerYear / 12;
        long at = (long)GenTicks.TicksAbs / GenDate.TicksPerYear * GenDate.TicksPerYear;
        int turn = Enumerable.Range(0, 24).First(k => (k % 12 == wet || k % 12 == (wet + 6) % 12) && at + (long)k * twelfth > GenTicks.TicksAbs + 10 * Hour);
        at += (long)turn * twelfth;
        Find.LetterStack.LettersListForReading.ToList().ForEach(Find.LetterStack.RemoveLetter);
        LocalWeatherMod.Settings!.SeasonNotices = true;
        Jump(at - 5);
        Tick(10);
        // The site may still be being worked out, so the notice is asked for again each hour.
        for (int h = 0; h < 4 && !Mine().Any(); h++)
        {
            await ctx.WaitFrames(30);
            Tick(Hour);
        }
        string label = (turn % 12 == wet ? "LocalWeather_WetLetter" : "LocalWeather_DryLetter").Translate();
        var letter = Mine().FirstOrDefault();
        ctx.Assert(letter != null && letter.Label.ToString().Contains(label), $"Expected '{label}', got {string.Join(", ", Find.LetterStack.LettersListForReading.Select(l => l.Label))}");
        Say($"letter in twelfth {turn % 12}, wet half starts {wet}: {letter?.Label} / {(letter as ChoiceLetter)?.Text}");
        await MapShot(ctx, map, "11-season-letter");

        IEnumerable<Letter> Mine() => Find.LetterStack.LettersListForReading.Where(l => l.Label.ToString().Contains("LocalWeather_WetLetter".Translate()) || l.Label.ToString().Contains("LocalWeather_DryLetter".Translate()));
    }

    [Then("the old weather returns with the box off and the same typhoon with it on", TimeoutSeconds = 150)]
    public static async Task BoxOff(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        Jump(arrival - 10 * Hour);
        LocalWeatherMod.Settings!.NewWeather = false;
        LiveAtmosphere.SettingsChanged();
        ctx.Assert(!LiveAtmosphere.Active && !AtmosphereColonies.Controls(map, out _) && !LiveTyphoonMap.Applies && !SiteForecast.Applies, "The new weather still runs");
        var old = Timed(600);
        CameraJumper.TryShowWorld();
        await ctx.WaitUntil(() => WorldRendererUtility.WorldSelected, 10f);
        await Tab(ctx, site, 180f);
        ctx.Assert(!WorldCloudLayer.IsReady, "New clouds over 1.1 weather");
        Say("1.1 outlook: " + new StormPreview(site).Read());
        await Shot(ctx, "12-colony-box-off");
        Say($"1.1 ticks: middle {old.Middle:F3} ms, slowest {old.Slowest:F1}");

        LocalWeatherMod.Settings.NewWeather = true;
        LiveAtmosphere.SettingsChanged();
        await ctx.WaitUntil(() => LiveAtmosphere.Active && !LongEventHandler.AnyEventNowOrWaiting, 60f);
        Jump(arrival - 10 * Hour);
        ctx.Assert(TyphoonNotice.Read(map).Warning is { } again && again.Id == stormId && again.Arrival == arrival, "Another typhoon after working the planet out again");
        Say($"box on again: worked out in {LiveAtmosphere.Took.WorkMs:F0} ms, same warning");
    }

    internal static void Jump(long abs)
    {
        Find.TickManager.DebugSetTicksGame((int)(GenTicks.TicksGame + abs - GenTicks.TicksAbs));
        Find.World.tileTemperatures.ClearCaches();
    }

    internal static void Tick(int count)
    {
        for (int i = 0; i < count; i++)
            Find.TickManager.DoSingleTick();
    }

    private static (double Middle, double Slowest) Timed(int count)
    {
        var times = new double[count];
        for (int i = 0; i < count; i++)
        {
            long start = Stopwatch.GetTimestamp();
            Find.TickManager.DoSingleTick();
            times[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }
        Array.Sort(times);
        return (times[count / 2], times[^1]);
    }

    /// <summary>Opens the Weather tab on a site and waits until the site is described.</summary>
    internal static async Task Tab(PickleContext ctx, PlanetTile tile, float height)
    {
        if (Current.ProgramState == ProgramState.Playing)
            Find.MainTabsRoot.EscapeCurrentTab(playSound: false);
        Find.WorldSelector.ClearSelection();
        Find.WorldSelector.SelectedLayer = tile.Layer;
        Find.WorldSelector.SelectedTile = tile;
        if (TileTyphoons.BeforeLanding)
            Find.GameInitData.startingTile = tile;
        Find.WorldInterface.inspectPane.OpenTabType = typeof(WeatherTab);
        Find.WorldCameraDriver.JumpTo(tile);
        float from = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup < from + 3f || SiteForecast.Applies && SiteForecast.Read(tile, out string? why) == null && why == SiteForecast.Waiting && Time.realtimeSinceStartup < from + 20f)
        {
            Find.WorldCameraDriver.altitude = height;
            AccessTools.Field(typeof(WorldCameraDriver), "desiredAltitude").SetValue(Find.WorldCameraDriver, height);
            await ctx.WaitFrames(1);
        }
    }

    private static async Task Shot(PickleContext ctx, string name)
    {
        Messages.Clear();
        await ctx.WaitFrames(5);
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(Path.Combine(Folder, name + ".png")));
        await ctx.WaitFrames(5);
    }

    private static async Task MapShot(PickleContext ctx, Map map, string name)
    {
        long at = GenTicks.TicksAbs;
        Current.Game.CurrentMap = map;
        Find.MainTabsRoot.EscapeCurrentTab(playSound: false);
        Find.CameraDriver.SetRootPosAndSize(map.Center.ToVector3Shifted(), 30f);
        await ctx.WaitFrames(60);
        await Shot(ctx, name);
        Say($"{name}: {(arrival - at) / (float)Hour:F1} h before arrival, clock moved {GenTicks.TicksAbs - at}");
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
        Say($"frames, {name}: middle {times[60]:F1} ms, slowest {times[^1]:F1} ms");
    }
}
