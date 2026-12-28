// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>4D-1: pictures of the six looks for the owner to judge.</summary>
[PickleSteps]
public static class CloudLookSteps
{
    private sealed class Grabber : MonoBehaviour
    {
        internal IEnumerator Grab(string path, Action<Exception?> finished)
        {
            yield return new WaitForEndOfFrame();
            Exception? error = null;
            Texture2D? shot = null;
            try
            {
                shot = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(path, path.EndsWith(".png") ? shot.EncodeToPNG() : shot.EncodeToJPG(90));
            }
            catch (Exception exception) { error = exception; }
            finally { if (shot != null) Destroy(shot); }
            finished(error);
        }
    }

    private static Grabber? grabber;
    private static IntVec3 middle;

    internal static string Folder => Directory.CreateDirectory(
        Path.GetFullPath(Path.Combine(GenFilePaths.SaveDataFolderPath, "..", "..", "4d", "looks"))).FullName;

    internal static async Task Shoot(PickleContext ctx, string name)
    {
        if (grabber == null)
        {
            GameObject host = new("LocalWeatherGrabber");
            UnityEngine.Object.DontDestroyOnLoad(host);
            grabber = host.AddComponent<Grabber>();
        }
        bool done = false;
        Exception? error = null;
        grabber.StartCoroutine(grabber.Grab(Path.Combine(Folder, name), e => (error, done) = (e, true)));
        await ctx.WaitUntil(() => done, 20f);
        ctx.Require(error == null, $"Could not save {name}: {error}");
    }

    internal static async Task Look(PickleContext ctx, IntVec3 at, float size)
    {
        for (int i = 0; i < 2; i++)
        {
            Find.CameraDriver.JumpToCurrentMapLoc(at);
            Find.CameraDriver.SetRootSize(size);
            await ctx.WaitFrames(3);
        }
    }

    /// <summary>A roofed and an open wooden room on open ground beside the map's own rock.</summary>
    private static void Build(PickleContext ctx, Map map)
    {
        static bool Open(IntVec3 c, Map map) => !c.Roofed(map) && !c.Fogged(map) && c.GetEdifice(map) == null;
        float best = -1f;
        foreach (IntVec3 c in map.AllCells)
        {
            if (c.x % 4 != 0 || c.z % 4 != 0 || !CellRect.CenteredOn(c, 110, 64).InBounds(map))
                continue;
            CellRect rooms = new(c.x - 13, c.z - 5, 26, 10);
            int clear = 0, open = 0, all = 0;
            foreach (IntVec3 r in rooms)
                clear += Open(r, map) ? 1 : 0;
            foreach (IntVec3 r in CellRect.CenteredOn(c, 46, 26))
            {
                all++;
                open += Open(r, map) ? 1 : 0;
            }
            // About a quarter of the view should be rock.
            float score = clear / (float)rooms.Area - 2f * Mathf.Abs(open / (float)all - .75f);
            if (score > best)
                (best, middle) = (score, c);
        }
        ctx.Require(best > .5f, $"No open ground beside rock, best {best:F2}.");
        foreach (int x in new[] { middle.x - 12, middle.x + 3 })
        {
            CellRect room = new(x, middle.z - 4, 9, 7);
            foreach (IntVec3 c in room)
                c.GetEdifice(map)?.Destroy();
            foreach (IntVec3 c in room.EdgeCells)
                GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.WoodLog), c, map);
            if (x < middle.x)
                foreach (IntVec3 c in room)
                    map.roofGrid.SetRoof(c, RoofDefOf.RoofConstructed);
        }
        Log.Message($"[4D-1] Scene at {middle}, score {best:F2}.");
    }

    /// <summary>Stops the clock on a bright, dry afternoon with the interface hidden.</summary>
    private static async Task<int> Afternoon(PickleContext ctx, Map map, WeatherSource source)
    {
        // Early afternoon with several dry hours after it.
        int first = (int)((GenTicks.TicksAbs - GenTicks.TicksGame) / 2500) + 1, hour = -1;
        for (int h = first; h < 1430 && hour < 0; h++)
        {
            bool dry = source.HourAt(h * 2500L).Sun > .6f && source.HourAt(h * 2500L).WindMs > 1.5f;
            for (int k = 0; k < 4; k++)
                dry &= source.HourAt((h + k) * 2500L).Falling == FallingKind.None;
            if (dry)
                hour = h;
        }
        ctx.Require(hour > 0, "No dry afternoon.");
        Find.TickManager.DebugSetTicksGame(GenTicks.TicksGame + hour * 2500 - GenTicks.TicksAbs);
        Find.World.tileTemperatures.ClearCaches();
        map.weatherManager.curWeather = map.weatherManager.lastWeather = WeatherDefOf.Clear;
        map.weatherManager.curWeatherAge = 4000;
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        Find.UIRoot.screenshotMode.Active = true;
        Find.Selector.ClearSelection();
        await ctx.WaitFrames(5);
        return hour;
    }

    [Then("four clouds are captured on a flat forest and a flat desert", TimeoutSeconds = 240)]
    public static async Task Biomes(PickleContext ctx)
    {
        try
        {
            foreach (string biome in new[] { "TemperateForest", "Desert" })
            {
                int found = -1;
                for (int i = 0; i < Find.WorldGrid.TilesCount && found < 0; i++)
                {
                    PlanetTile at = new(i);
                    Tile tile = Find.WorldGrid[at];
                    if (tile.PrimaryBiome.defName == biome && tile.hilliness == Hilliness.Flat && tile.temperature is > 12f and < 24f &&
                        Find.WorldGrid.LongLatOf(at).y > 20f && tile.Mutators.Count == 0 && !tile.IsCoastal &&
                        tile is SurfaceTile { Rivers: null or { Count: 0 }, Roads: null or { Count: 0 } } && TileFinder.IsValidTileForNewSettlement(at))
                        found = i;
                }
                ctx.Require(found >= 0, $"No flat {biome}.");
                PlanetTile site = new(found);
                Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
                SettleUtility.AddNewHome(site, Faction.OfPlayer);
                Map map = GetOrGenerateMapUtility.GetOrGenerateMap(site, new IntVec3(250, 1, 250), null);
                Current.Game.CurrentMap = map;
                Find.TickManager.DoSingleTick();
                await ctx.WaitUntil(() => AtmosphereColonies.Controls(map, out _), 20f);
                ctx.Require(AtmosphereColonies.Controls(map, out var source), "No live weather here.");
                int hour = await Afternoon(ctx, map, source!);
                Log.Message($"[4D-1] {biome} at {site}, {Find.WorldGrid.LongLatOf(site)}, hour {hour}, {map.mapTemperature.OutdoorTemp:F1} C, glow {map.skyManager.CurSkyGlow:F2}.");
                foreach (var (look, weather, name) in new[] { (CloudLook.Patches, "Clear", "cumulus"), (CloudLook.Patterned, "Clear", "stratocumulus"),
                    (CloudLook.Rain, "Rain", "nimbostratus"), (CloudLook.Storm, "Clear", "cumulonimbus"), (CloudLook.Storm, "RainyThunderstorm", "cumulonimbus-rain"), (CloudLook.Clear, "Clear", "clear") })
                {
                    CloudShadows.Test = CloudShade.Of(look);
                    map.weatherManager.curWeather = map.weatherManager.lastWeather = DefDatabase<WeatherDef>.GetNamed(weather);
                    map.weatherManager.ResetSkyTargetLerpCache();
                    await Look(ctx, map.Center, 60f);
                    await Shoot(ctx, $"{biome}-{name}.png");
                }
                map.weatherManager.curWeather = map.weatherManager.lastWeather = WeatherDefOf.Clear;
                map.weatherManager.ResetSkyTargetLerpCache();
                if (biome != "Desert")
                    continue;
                // The picture's own edges start on the middle of the map, where any seam would show.
                foreach (var (look, name) in new[] { (CloudLook.Patches, "cumulus"), (CloudLook.Patterned, "stratocumulus") })
                {
                    CloudShadows.Test = CloudShade.Of(look);
                    CloudShadows.Moved = Vector2.zero;
                    await ctx.WaitFrames(3);
                    for (int i = 0; i < 120; i++)
                    {
                        for (int k = 0; k < 6; k++)
                            Find.TickManager.DoSingleTick();
                        await Shoot(ctx, $"seam-{name}-{i:D3}.jpg");
                    }
                    Log.Message($"[4D-1] {name}: seam moved from the middle to {CloudShadows.Moved.x:F1} east, {CloudShadows.Moved.y:F1} north.");
                }
            }
        }
        finally
        {
            CloudShadows.Test = null;
            Find.UIRoot.screenshotMode.Active = false;
        }
    }

    [Then("the six cloud looks are captured", TimeoutSeconds = 120)]
    public static async Task Looks(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        ctx.Require(AtmosphereColonies.Controls(map, out var source), "The new weather does not control this map.");
        Build(ctx, map);
        int hour = await Afternoon(ctx, map, source!);
        float glow = map.skyManager.CurSkyGlow;
        WeatherMoment now = source!.At(GenTicks.TicksAbs);
        Log.Message($"[4D-1] Hour {hour}, wind {now.WindMs:F1} m/s from {now.WindFrom:F0}, glow {glow:F2}.");
        foreach (CloudLook look in Enum.GetValues(typeof(CloudLook)))
        {
            long start = Stopwatch.GetTimestamp();
            CloudShadows.Test = CloudShade.Of(look);
            CloudShadows.Draw(map);
            Log.Message($"[4D-1] {look}: first draw {Stopwatch.GetElapsedTime(start).TotalMilliseconds:F2} ms.");
            await Look(ctx, middle, 26f);
            ctx.Assert(Mathf.Abs(map.skyManager.CurSkyGlow - glow) < 1e-4f, $"{look} changed the light level.");
            await Shoot(ctx, $"{(int)look + 1}-{look}.png");
            await Look(ctx, middle, 60f);
            await Shoot(ctx, $"{(int)look + 1}-{look}-wide.png");
        }
        // The two rain clouds again, with their rain.
        foreach (var (look, weather, name) in new[] { (CloudLook.Rain, "Rain", "7-Rain-wet"), (CloudLook.Storm, "RainyThunderstorm", "6-Storm-wet") })
        {
            CloudShadows.Test = CloudShade.Of(look);
            map.weatherManager.curWeather = map.weatherManager.lastWeather = DefDatabase<WeatherDef>.GetNamed(weather);
            map.weatherManager.ResetSkyTargetLerpCache();
            await Look(ctx, middle, 26f);
            await Shoot(ctx, $"{name}.png");
            await Look(ctx, middle, 60f);
            await Shoot(ctx, $"{name}-wide.png");
        }
        map.weatherManager.curWeather = map.weatherManager.lastWeather = WeatherDefOf.Clear;
        map.weatherManager.ResetSkyTargetLerpCache();
        CloudShadows.Test = CloudShade.Of(CloudLook.Patches);
        const int draws = 200;
        long from = Stopwatch.GetTimestamp();
        for (int i = 0; i < draws; i++)
            CloudShadows.Draw(map);
        Log.Message($"[4D-1] Drawing takes {Stopwatch.GetElapsedTime(from).TotalMilliseconds / draws * 1000:F1} microseconds a frame.");
    }

    [Then("moving cloud shadows are captured", TimeoutSeconds = 200)]
    public static async Task Moving(PickleContext ctx)
    {
        try
        {
            await Look(ctx, middle, 40f);
            foreach (var (look, ticks, name) in new[]
                { (CloudLook.Patches, 2, "patches"), (CloudLook.Patterned, 2, "patterned"), (CloudLook.Storm, 2, "storm"), (CloudLook.Patches, 6, "patches-triple") })
            {
                CloudShadows.Test = CloudShade.Of(look);
                await ctx.WaitFrames(3);
                Vector2 from = CloudShadows.Moved;
                for (int i = 0; i < 120; i++)
                {
                    for (int k = 0; k < ticks; k++)
                        Find.TickManager.DoSingleTick();
                    await Shoot(ctx, $"clip-{name}-{i:D3}.jpg");
                }
                Vector2 moved = CloudShadows.Moved - from;
                Log.Message($"[4D-1] {name}: moved {moved.x:F1} east, {moved.y:F1} north in 4 s.");
            }
        }
        finally
        {
            CloudShadows.Test = null;
            Find.UIRoot.screenshotMode.Active = false;
        }
    }
}
