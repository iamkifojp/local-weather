using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using LocalWeatherReleaseChecks;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;
using static PlanetsmithLocalWeather.StormSchedule;

namespace PlanetsmithLocalWeather.Tests;

public static partial class StormScheduleSteps
{
    private static PlanetTile seenSite;
    private static TyphoonPass seenPass;

    [Given("the starting screen shows a planet in typhoon season", TimeoutSeconds = 300)]
    public static async Task OpenStartingScreen(PickleContext ctx)
    {
        StormSwitches.TestsDecide = false;
        Choices.ApplyPreset(WeatherPreset.Balanced);
        Choices.ResetStorms();
        await StormFixtureSteps.GenerateWorldAndStart(ctx, StormFixtureBaseline.DevWorldSeed, StormFixtureBaseline.DevWorldCoverage, -1);
        if (!UnityData.IsInMainThread) await ctx.WaitFrames(1);
        Find.WindowStack.Add(new Page_SelectStartingSite());
        await ctx.WaitUntil(() => WorldRendererUtility.WorldSelected && Find.WorldInterface.everReset, 30f);
        ctx.Require(TileTyphoons.BeforeLanding, "Not on the starting screen");
        var init = Find.GameInitData;
        var surface = Find.WorldGrid.Surface;
        var clock = Stopwatch.StartNew();
        var born = Enumerable.Range(1, 3).SelectMany(y => TileTyphoons.FormedIn(y)).ToList();
        Log.Message($"[Typhoon landing] first calendar {clock.Elapsed.TotalMilliseconds:F0} ms, {born.Count / 3f:F0} typhoons a year");
        ctx.Require(born.Count > 0, "No typhoons form");
        // Measured from the tiles, not from the model's own grid.
        var land = Enumerable.Range(0, surface.TilesCount).Where(i => surface.Tiles[i].PrimaryBiome != BiomeDefOf.Ocean)
            .Select(i => surface.GetTileCenter(new PlanetTile(i)).normalized).ToList();
        var places = born.Select(t => t.Source).Distinct().Select(i =>
        {
            var at = surface.GetTileCenter(new PlanetTile(i)).normalized;
            float limit = Mathf.Cos(2.6f * Mathf.Deg2Rad);
            return (Tile: i, Near: land.Count(v => Vector3.Dot(v, at) > limit), Depth: -surface.Tiles[i].elevation);
        }).ToList();
        Log.Message($"[Typhoon landing] {places.Count} birthplaces, at most {places.Max(p => p.Near)} land tiles within 290 km, shallowest {places.Min(p => p.Depth):F0} m");
        // A disc of this size holds about 300 tiles. The model allows six within 300 km for small islands.
        ctx.Assert(places.All(p => p.Near <= 9 && p.Depth >= 49.5f), "A typhoon forms in a narrow or shallow sea");
        var rivers = Enumerable.Range(0, surface.TilesCount).Where(i => surface.Tiles[i] is SurfaceTile { WaterCovered: false } t && !t.Rivers.NullOrEmpty() &&
                t.hilliness == Hilliness.Flat && KnownWeather.HasTorrentialRain(t.PrimaryBiome) && TileFinder.IsValidTileForNewSettlement(new PlanetTile(i)) &&
                Enumerable.Range(0, surface.GetTileNeighborCount(new PlanetTile(i))).Any(n => surface.Tiles[surface.GetTileNeighbor(new PlanetTile(i), n).tileId].PrimaryBiome == BiomeDefOf.Ocean))
            .Select(i => (Tile: i, Passes: TileTyphoons.Between(new(i), First, Last)))
            .OrderByDescending(x => x.Passes.Count(p => p.Strength >= .4f)).ThenByDescending(x => x.Passes.Count).Take(6);
        Log.Message("[Typhoon landing] river coasts: " + string.Join("; ", rivers.Select(x => $"{x.Tile} {surface.Tiles[x.Tile].PrimaryBiome.defName} {surface.LongLatOf(new PlanetTile(x.Tile))} {x.Passes.Count} passes {x.Passes.Count(p => p.Strength >= .4f)} cores")));
        Season best = Season.Fall;
        seenPass = default;
        foreach (var season in new[] { Season.Fall, Season.Summer })
        {
            init.startingSeason = season;
            for (int i = 0; i < surface.TilesCount; i += 3)
            {
                var tile = new PlanetTile(i);
                if (surface.Tiles[i].WaterCovered || !TileStormReader.TryRead(tile, out var inputs, out _) || !inputs.Supported.HasFlag(StormPotential.Monsoon) ||
                    !TileFinder.IsValidTileForNewSettlement(tile)) continue;
                init.startingTile = tile;
                long now = GenTicks.TicksAbs;
                foreach (var hit in TileTyphoons.Between(tile, now, now + 5 * Day))
                    if (hit.Formed <= now && hit.Arrival > now + 8 * Hour && hit.Strength > seenPass.Strength) (seenSite, seenPass, best) = (tile, hit, season);
            }
        }
        ctx.Require(seenPass.Id != 0, "No settleable site in the way of an existing typhoon");
        init.startingSeason = best;
        init.startingTile = seenSite;
        Find.WorldInterface.SelectedTile = seenSite;
        Log.Message($"[Typhoon landing] {best}, tile {seenSite.tileId} {surface.LongLatOf(seenSite)} {seenSite.Tile.PrimaryBiome.defName}, landing {GenTicks.TicksAbs}, {seenPass}");
    }

    [Then("the whole typhoon paths and the selected site's arrival agree", TimeoutSeconds = 120)]
    public static async Task CheckStartingScreen(PickleContext ctx)
    {
        await ctx.WaitFrames(10);
        ctx.Assert(Find.GameInitData.startingTile == seenSite, "The page changed the site");
        long now = GenTicks.TicksAbs;
        var clock = Stopwatch.StartNew();
        var near = TileTyphoons.Footprint(now, 6 * Hour);
        var whole = TileTyphoons.Footprint(now, TyphoonWorldLayer.MostAhead * Hour);
        Log.Message($"[Typhoon landing] 6 h {near.Count} tiles, whole path {whole.Count}, {TileTyphoons.Centres(now).Count} typhoons, scan {clock.Elapsed.TotalMilliseconds:F0} ms of {Find.WorldGrid.Surface.TilesCount} tiles");
        ctx.Assert(whole.Count > near.Count && whole.Any(t => t.Tile == seenSite.tileId) && near.All(t => t.Tile != seenSite.tileId), "The path should reach the site beyond 6 hours");
        string text = new StormPreview(seenSite).Read();
        string period = ((int)(seenPass.Arrival - now)).ToStringTicksToPeriod(allowSeconds: false);
        ctx.Assert(text.Contains((seenPass.Strength >= .4f ? "LocalWeather_LandingStrong" : "LocalWeather_LandingWeak").Translate(period)) && text.Contains("LocalWeather_LandingNote".Translate()), text);
        Log.Message("[Typhoon landing] " + text.Replace("\n", " / "));

        var layer = AccessTools.DeclaredField(typeof(TyphoonWorldLayer), "current").GetValue(null) as TyphoonWorldLayer;
        ctx.Require(layer != null && TyphoonMapPatch.IsActive, "The stripes are not drawn");
        clock.Restart();
        foreach (object _ in layer!.Regenerate()) { }
        Log.Message($"[Typhoon landing] redraw {clock.Elapsed.TotalMilliseconds:F0} ms");
        string dir = Path.GetFullPath(".local/13/typhoon-landing");
        Directory.CreateDirectory(dir);
        Find.WorldCameraDriver.JumpTo(seenSite);
        foreach (float height in new[] { 420f, 250f })
        {
            for (int f = 0; f < 40; f++)
            {
                Find.WorldCameraDriver.altitude = height;
                AccessTools.Field(typeof(WorldCameraDriver), "desiredAltitude").SetValue(Find.WorldCameraDriver, height);
                await ctx.WaitFrames(1);
            }
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"paths-{height}.png"));
            await ctx.WaitFrames(5);
        }
        Find.WorldSelector.ClearSelection();
        Find.WorldSelector.SelectedLayer = seenSite.Layer;
        Find.WorldSelector.SelectedTile = seenSite;
        Find.WorldInterface.inspectPane.OpenTabType = typeof(WeatherTab);
        await ctx.WaitUntil(() => Find.WindowStack.IsOpen<WorldInspectPane>(), 10f);
        await ctx.WaitFrames(15);
        ctx.Assert(Find.WorldInterface.inspectPane.OpenTabType == typeof(WeatherTab) && Find.GameInitData.startingTile == seenSite, "The Weather tab is not open on the site");
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "tab.png"));
        await ctx.WaitFrames(5);

        // A site already in the storm, and one whose biome has no rain to show it.
        var init = Find.GameInitData;
        bool over = false, dry = false;
        try
        {
            for (int i = 0; i < Find.WorldGrid.Surface.TilesCount && !(over && dry); i += 3)
            {
                var tile = new PlanetTile(i);
                if (tile.Tile.WaterCovered || !TileStormReader.TryRead(tile, out var inputs, out _)) continue;
                init.startingTile = tile;
                long at = GenTicks.TicksAbs;
                var passes = TileTyphoons.Between(tile, at, at + 6 * Day).Where(p => p.Formed <= at).ToList();
                if (passes.Count == 0) continue;
                if (!inputs.Supported.HasFlag(StormPotential.Monsoon))
                {
                    dry = true;
                    ctx.Assert(new StormPreview(tile).Read() == "", $"A rainless site {i} promised something");
                }
                else if (!over && passes[0].Arrival <= at)
                {
                    over = true;
                    string line = new StormPreview(tile).Read();
                    Log.Message($"[Typhoon landing] overhead at {i}: " + line.Replace("\n", " / "));
                    ctx.Assert(line.Contains("LocalWeather_LandingStrongNow".Translate()) || line.Contains("LocalWeather_LandingWeakNow".Translate()), line);
                }
            }
        }
        finally { init.startingTile = seenSite; }
        Log.Message($"[Typhoon landing] found overhead {over}, rainless {dry}");
        ctx.Assert(over, "No site under a typhoon");
    }

    [When("the colony lands in the way of that typhoon", TimeoutSeconds = 300)]
    public static async Task LandInTheWay(PickleContext ctx)
    {
        long expected = GenTicks.TicksAbs;
        LongEventHandler.QueueLongEvent(() =>
        {
            Find.WindowStack.TryRemove(typeof(Page_SelectStartingSite), doCloseSound: false);
            Find.GameInitData.startingTile = seenSite;
            Find.GameInitData.mapSize = 150;
            Find.Scenario.PostIdeoChosen();
            PageUtility.InitGameStart();
        }, null, false, GameAndMapInitExceptionHandlers.ErrorWhileGeneratingMap);
        await ctx.WaitUntil(() => Current.ProgramState == ProgramState.Playing && !LongEventHandler.AnyEventNowOrWaiting && Find.CurrentMap != null, 200f);
        await ctx.WaitTicks(2);
        ctx.Assert(Find.TickManager.gameStartAbsTick == expected && Find.GameInfo.startingTile == seenSite, "The landing moved");
    }

    [Then("no unseen typhoon forms to reach the colony within 8 days", TimeoutSeconds = 200)]
    public static async Task CheckCancelled(PickleContext ctx)
    {
        if (!UnityData.IsInMainThread) await ctx.WaitFrames(1);
        NoIncidents();
        ctx.Assert(!TileTyphoons.BeforeLanding && TileTyphoons.Reaching(seenSite, seenPass.Arrival, seenPass.Arrival + 1).Any(p => p.Id == seenPass.Id), "The seen typhoon was spared");
        // Pretend the landing was elsewhere, where a later typhoon would have come within 8 days.
        long landed = Find.TickManager.gameStartAbsTick;
        var info = Find.GameInfo;
        var surface = Find.WorldGrid.Surface;
        TyphoonPass later = default;
        try
        {
            for (int i = 0; i < surface.TilesCount && later.Id == 0; i += 5)
            {
                var tile = new PlanetTile(i);
                later = TileTyphoons.Between(tile, landed, landed + 8 * Day).FirstOrDefault(p => p.Formed > landed && p.Arrival < landed + 8 * Day);
                if (later.Id != 0) info.startingTile = tile;
            }
            ctx.Require(later.Id != 0, "No later typhoon to cancel");
            var home = info.startingTile;
            long over = later.Arrival + Hour;
            ctx.Assert(TileTyphoons.Reaching(home, over, over + 1).All(p => p.Id != later.Id), "It still reaches the colony");
            int gone = TileTyphoons.Footprint(over, 0).Count, left = TileTyphoons.Centres(over).Count;
            info.startingTile = PlanetTile.Invalid;
            int natural = TileTyphoons.Footprint(over, 0).Count, all = TileTyphoons.Centres(over).Count;
            Log.Message($"[Typhoon landing] {later} cancelled: {natural} → {gone} tiles, {all} → {left} typhoons");
            ctx.Assert(gone < natural && left < all, "It is still on the planet");
            ctx.Assert(TileTyphoons.Between(home, over, over + 1).Any(p => p.Id == later.Id), "The climate calendar changed");
            // A later storm that misses the landing site reaches every other place in its way, even in the first 8 days.
            ctx.Assert(TileTyphoons.Reaching(home, over, over + 1).Any(p => p.Id == later.Id) &&
                TileTyphoons.Footprint(over, 0).Any(t => t.Tile == home.tileId), "Storm and stripes disagree away from the landing site");
        }
        finally { info.startingTile = seenSite; }
    }

    [Then("the colony meets the typhoon it could see", TimeoutSeconds = 300)]
    public static async Task MeetTyphoon(PickleContext ctx)
    {
        if (!UnityData.IsInMainThread) await ctx.WaitFrames(1);
        Map map = MapAt(seenSite.tileId);
        FireDanger(map.fireWatcher) = 0;
        RainLock(map.weatherDecider) = 0;
        SetAbs(seenPass.Arrival - 6 * Hour);
        Run(2);
        ctx.Assert(TyphoonNotice.Read(map).Warning?.Id == seenPass.Id, "No countdown");
        SetAbs(seenPass.Arrival - 3);
        Ordinary(map, "Clear", 5000);
        Run(10);
        string outer = map.weatherManager.curWeather.defName;
        SetAbs(seenPass.Rain.CoreStart - 3);
        Run(10);
        string core = map.weatherManager.curWeather.defName;
        Log.Message($"[Typhoon landing] day {GenDate.DaysPassedSinceSettle}: outer {outer}, core {core}, {map.mapTemperature.OutdoorTemp:F1} °C");
        ctx.Assert(GenDate.DaysPassedSinceSettle < 8 && outer == "Rain" && (seenPass.Strength >= .4f ? core is "TorrentialRain" or "RainyThunderstorm" : core == "Rain"), $"Outer {outer}, core {core}");
        if (seenPass.Eye)
        {
            // After the eye the core returns as a thunderstorm, which the game allows no other storm yet.
            SetAbs(seenPass.Arrival + 9 * Hour - 3);
            Run(10);
            Log.Message($"[Typhoon landing] after the eye: {map.weatherManager.curWeather.defName}");
            ctx.Assert(map.weatherManager.curWeather == Def("RainyThunderstorm"), "No thunderstorm after the eye");
        }
        else ctx.Assert(core == "RainyThunderstorm", "This storm never tries a thunderstorm");
        // The game still blocks its own thunderstorms. Clear first, because no weather may follow itself.
        var thunder = Def("RainyThunderstorm");
        Ordinary(map, "Clear", 5000);
        float blocked = StormStagePatch.LiveWeight(map.weatherDecider, thunder), allowed;
        Favorability own = thunder.favorability;
        thunder.favorability = Favorability.Neutral;
        try { allowed = StormStagePatch.LiveWeight(map.weatherDecider, thunder); }
        finally { thunder.favorability = own; }
        Log.Message($"[Typhoon landing] thunderstorm odds with the 8-day block {blocked}, without {allowed}");
        ctx.Assert(blocked == 0 && allowed > 0, "The game's 8-day block is gone");
        ctx.Assert(Def("RainyThunderstorm").favorability == Favorability.Bad || (int)Def("RainyThunderstorm").favorability < 2, "The game's weather rating was not restored");
    }
}
