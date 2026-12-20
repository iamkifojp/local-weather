using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using LocalWeatherReleaseChecks;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;
using static PlanetsmithLocalWeather.StormSchedule;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>Task 11g-2: the stripes on the world map, against the dated lists they come from, and a forest core.</summary>
public static partial class StormScheduleSteps
{
    private const int EarthForest = 21933;
    private static int forest;

    [Given("a typhoon will reach a temperate forest", TimeoutSeconds = 300)]
    public static async Task ForestTyphoon(PickleContext ctx)
    {
        LocalWeatherMod.Settings.ApplyPreset(WeatherPreset.Balanced);
        // A whole planet, so a storm can be followed from birth to end. Earth-like planet gives wide oceans when loaded.
        bool earth = GenTypes.GetTypeInAnyAssembly("EarthLikePlanet.EarthLikePlanetMod") != null;
        await StormFixtureSteps.GenerateWorldAndStart(ctx, earth ? "local-weather-parity-beta" : StormFixtureBaseline.DevWorldSeed, 1f, earth ? EarthForest : FullPlanetStart);
        if (!UnityData.IsInMainThread) await ctx.WaitFrames(1);
        ElapsedWeatherMatrix.ConfigureAnomaly(ctx);
        NoIncidents();
        var s = Find.WorldGrid.Surface;
        var storms = Enumerable.Range(0, s.TilesCount)
            .Where(i => s.Tiles[i] is { WaterCovered: false, hilliness: Hilliness.Flat } t && t.PrimaryBiome.defName == "TemperateForest" &&
                TileFinder.IsValidTileForNewSettlement(new PlanetTile(i))).Where((_, n) => n % 5 == 0)
            .SelectMany(i => TileTyphoons.Between(new(i), First, First + 6 * TyphoonSchedule.Year).Where(p => p.Strength >= .4f).Select(p => (i, p)))
            .GroupBy(x => x.p.Id).Select(g => g.OrderByDescending(x => x.p.Strength).First()).OrderByDescending(x => x.p.Strength).ToList();
        // Prefer the storm with the fewest others near it, so the pictures show one path.
        int Others((int Tile, TyphoonPass Pass) x)
        {
            var track = TileTyphoons.Track(x.Pass.Id, x.Pass.Formed)!;
            var saved = TileWindFactor.SavedTrack(Planetsmith.Generation.PlanetsmithClimateCache.StormTrack);
            Vector3 middle = s.GetTileCenter(new PlanetTile(x.Tile)).normalized;
            return new[] { x.Pass.Formed + 14 * Hour, x.Pass.Formed + 2 * Day, x.Pass.Arrival + 7 * Hour }.Sum(at => TileTyphoons.Footprint(at, 6 * Hour).Count(t =>
                Vector3.Angle(s.GetTileCenter(new PlanetTile(t.Tile)), middle) < 40 &&
                track.Project(s.LongLatOf(new PlanetTile(t.Tile)).x, saved.BeltLatitude(s.LongLatOf(new PlanetTile(t.Tile))), 0) == null));
        }
        ctx.Require(storms.Count > 0, "No typhoon core in a temperate forest");
        var chosen = storms.Take(60).Select(x => (x, n: Others(x))).OrderBy(x => x.n).First();
        (forest, here) = chosen.x;
        Log.Message($"[Typhoon map] earth={earth}, {storms.Count} storms, {chosen.n} tiles of other storms near the chosen one");
        Log.Message($"[Typhoon map] forest {forest} {s.LongLatOf(new PlanetTile(forest))}: {here}, formed {(here.Arrival - here.Formed) / (float)Day:F1} days before arrival");
    }

    [Then("the world map shows only where it is and the next few hours", TimeoutSeconds = 300)]
    public static async Task MapStripes(PickleContext ctx)
    {
        var s = Find.WorldGrid.Surface;
        string dir = Path.GetFullPath(".local/11g-typhoon/map");
        Directory.CreateDirectory(dir);
        TyphoonSwitches(true);
        ctx.Assert(TyphoonMapPatch.IsActive && !TyphoonWorldLayer.TrialEnabled, "The map trial should be installed and off");
        var clock = Stopwatch.StartNew();
        var before = TileTyphoons.Footprint(here.Formed - 1, 6 * Hour).Select(t => t.Tile).ToHashSet();
        Log.Message($"[Typhoon map] first drawing scan {clock.ElapsedMilliseconds} ms");
        (string Name, long At, int Ahead)[] shots =
        [
            ("1-half-day-old", here.Formed + 12 * Hour, 6), ("2-day-one", here.Formed + Day, 6), ("3-day-two", here.Formed + 2 * Day, 6),
            ("4-half-day-before", here.Arrival - 12 * Hour, 6), ("5-over-forest", here.Arrival + 7 * Hour, 6),
            ("6-a-day-later", here.Arrival + 31 * Hour, 6), ("8-close", here.Arrival + 7 * Hour, 6), ("7-whole-path", here.Formed + 12 * Hour, 24 * 6),
        ];
        try
        {
            TyphoonWorldLayer.TrialEnabled = true;
            foreach (var shot in shots)
            {
                SetAbs(shot.At);
                Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
                TyphoonWorldLayer.HoursAhead = shot.Ahead;
                clock.Restart();
                var tiles = TileTyphoons.Footprint(shot.At, shot.Ahead * Hour);
                double ms = clock.Elapsed.TotalMilliseconds;
                // The stripes must say the same as the weather lists, on a sample of land tiles.
                if (shot.Ahead == 6)
                {
                    var shown = tiles.ToDictionary(t => t.Tile);
                    foreach (int i in Enumerable.Range(0, s.TilesCount).Where(i => i % 97 == 0 && TileStormReader.TryRead(new PlanetTile(i), out _, out _)))
                    {
                        var due = TileTyphoons.Between(new(i), shot.At - Day, shot.At + 2 * Day).Where(p => p.Formed <= shot.At &&
                            p.Arrival <= shot.At + 6 * Hour && p.Arrival + 15 * Hour > shot.At).ToList();
                        ctx.Assert(due.Count > 0 == shown.ContainsKey(i) && (due.Count == 0 || shown[i].Here == due.Any(p => p.Arrival <= shot.At)), $"Map and weather differ at tile {i}");
                    }
                }
                // The mark must sit where the weather has the middle of the storm.
                var centres = TileTyphoons.Centres(shot.At);
                if (TileTyphoons.Track(here.Id, here.Formed)!.CentreAt(shot.At) is { } centre && shot.At > here.Formed + Day / 2)
                {
                    var mark = centres.OrderBy(c => Mathf.Abs(Mathf.DeltaAngle(c.LongLat.x, (float)centre.Longitude)) + Math.Abs(c.Strength - centre.Strength)).First();
                    int under = Enumerable.Range(0, s.TilesCount).OrderBy(i => { var ll = s.LongLatOf(new PlanetTile(i)); var d = new Vector2(Mathf.DeltaAngle(ll.x, mark.LongLat.x), ll.y - mark.LongLat.y); return d.sqrMagnitude; }).First();
                    var belts = TileWindFactor.SavedTrack(Planetsmith.Generation.PlanetsmithClimateCache.StormTrack);
                    var over = TileTyphoons.Track(here.Id, here.Formed)!.Project(s.LongLatOf(new PlanetTile(under)).x, belts.BeltLatitude(s.LongLatOf(new PlanetTile(under))), 0);
                    Log.Message($"[Typhoon map] {shot.Name} centre {mark.LongLat} strength {mark.Strength:F2}, tile under it off by {(over is { } o ? (o.Arrival + 15 * Hour / 2 - shot.At) / (float)Hour : 99):F1} h, {centres.Count} living storms");
                    ctx.Assert(over is { } q && Math.Abs(q.Arrival + 15 * Hour / 2 - shot.At) <= 2 * Hour, "The mark is not at the middle of the storm");
                }
                int look = shot.Ahead > 6 ? forest : Nearest(s, shot.At);
                CameraJumper.TryShowWorld();
                await ctx.WaitUntil(() => WorldRendererUtility.WorldSelected, 10f);
                Find.MainTabsRoot.EscapeCurrentTab(playSound: false);
                Find.WorldSelector.ClearSelection();
                Messages.Clear();
                Find.ScreenshotModeHandler.Active = true;
                Find.WorldCameraDriver.JumpTo(new PlanetTile(look));
                float height = shot.Ahead > 6 ? 420f : shot.Name == "8-close" ? 170f : 300f;
                for (int f = 0; f < 40; f++)
                {
                    Find.WorldCameraDriver.altitude = height;
                    HarmonyLib.AccessTools.Field(typeof(WorldCameraDriver), "desiredAltitude").SetValue(Find.WorldCameraDriver, height);
                    await ctx.WaitFrames(1);
                }
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, shot.Name + ".png"));
                await ctx.WaitFrames(5);
                Find.ScreenshotModeHandler.Active = false;
                Log.Message($"[Typhoon map] {shot.Name}: {tiles.Count} tiles, {tiles.Count(t => t.Core)} core, {tiles.Count(t => t.Here)} now, {ms:F0} ms");
            }
            ctx.Assert(TyphoonMapPatch.IsActive, "Drawing failed");
        }
        finally
        {
            Find.ScreenshotModeHandler.Active = false;
            TyphoonWorldLayer.TrialEnabled = false;
            TyphoonWorldLayer.HoursAhead = TyphoonWorldLayer.DefaultAhead;
        }
        await ctx.WaitFrames(2);
    }

    // The tile this storm is closest to now.
    private static int Nearest(PlanetLayer s, long now) => Enumerable.Range(0, s.TilesCount).Where(i => i % 7 == 0)
        .SelectMany(i => TileTyphoons.Track(here.Id, here.Formed)?.Project(s.LongLatOf(new PlanetTile(i)).x, TileWindFactor.SavedTrack(Planetsmith.Generation.PlanetsmithClimateCache.StormTrack)
            .BeltLatitude(s.LongLatOf(new PlanetTile(i))), 0) is { } p ? [(i, p)] : Array.Empty<(int i, TyphoonPass p)>())
        .OrderBy(x => Math.Abs(x.p.Arrival + 6 * Hour - now) / (double)Hour - 6 * x.p.Strength).First().i;

    [Then("its core brings torrential rain to the forest", TimeoutSeconds = 180)]
    public static void ForestCore(PickleContext ctx)
    {
        SetAbs(here.Arrival + 6 * Hour);
        ctx.Assert(!KnownWeather.ListsTorrentialRain(new PlanetTile(forest).Tile.PrimaryBiome), "The biome's own list changed");
        Map map = Land(forest);
        Run(3);
        ctx.Assert(map.weatherManager.curWeather.defName == "TorrentialRain" && ScheduledWeather.TryGetActiveEffect(map, out var e) &&
            e.Type == StormType.Typhoon, $"Forest core brought {map.weatherManager.curWeather}");
        Run(300);
        ctx.Assert(map.weatherManager.curWeather.defName == "TorrentialRain", "The forest core ended early");
        Log.Message($"[Typhoon map] forest core: {map.weatherManager.curWeather.defName}, wind {map.windManager.WindSpeed:F2}");
        TyphoonSwitches(false);
    }
}
