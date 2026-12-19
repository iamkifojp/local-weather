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
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;
using static PlanetsmithLocalWeather.StormSchedule;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>Task 11g-2: a real dated typhoon crossing two river colonies, then the separate tornado trial.</summary>
public static partial class StormScheduleSteps
{
    private static TyphoonPass here, there;
    private static int secondRiver;
    // Storms with an eye are rare on one tile, so look further ahead than the calendar checks do.
    private const int Horizon = First + 200 * TyphoonSchedule.Year;
    private static (int Coast, int Second) floodsBefore;
    private static int riverHome;
    private static readonly Dictionary<int, List<Sample>> Passage = [];
    private static readonly System.Reflection.MethodInfo BaseWind = AccessTools.Method(typeof(WindManager), "BaseWindSpeedAt");

    private sealed record Sample(long Tick, TyphoonStage Stage, string Weather, float Wind, float Base, float Rain, float Glow, int Wet);

    [AfterScenario("@typhoon-live")]
    public static void RestoreTyphoon()
    {
        ScheduledWeather.TyphoonTrial = TyphoonTornado.TrialEnabled = false;
        StormPresentationState.Reset();
        if (Find.ScreenshotModeHandler != null) Find.ScreenshotModeHandler.Active = false;
        Passage.Clear();
    }

    private static void TyphoonSwitches(bool on)
    {
        ScheduledWeather.TrialEnabled = ScheduledWeather.ExtendedTrial = ScheduledWeather.TyphoonTrial = on;
        RiverFlood.EpisodeTrialEnabled = on;
        StormPresentationState.WindTrialEnabled = StormPresentationState.VisualTrialEnabled = on;
        StormPresentationState.DimmingTrialEnabled = StormPresentationState.HeavyRainTrialEnabled = on;
    }

    [Given("two river colonies wait for the same typhoon", TimeoutSeconds = 300)]
    public static async Task PrepareTyphoon(PickleContext ctx)
    {
        ctx.Require(StormFixtureBaseline.RequireValidatedProfileTag(ctx) == "all-dlcs", "Use the all-DLC profile.");
        ctx.Require(!ScheduledWeather.TyphoonTrial && !TyphoonTornado.TrialEnabled, "Typhoons should start switched off.");
        LocalWeatherMod.Settings.ApplyPreset(WeatherPreset.Balanced);
        // The whole planet. On the usual half of it no typhoon reaches a river with its core.
        await StormFixtureSteps.GenerateWorldAndStart(ctx, StormFixtureBaseline.DevWorldSeed, 1f, Coast);
        if (!UnityData.IsInMainThread) await ctx.WaitFrames(1);
        ElapsedWeatherMatrix.ConfigureAnomaly(ctx);
        NoIncidents();

        // A real storm with an eye over one river tile that also reaches a second one nearby and floods both. It
        // searches 25 years at a time, which stay in the calendar's cache.
        bool Floods(int tile, TyphoonPass p) => StormFlood.Floods(p.Id,
            RiverFlood.ChanceAt(new PlanetTile(tile), StormType.Typhoon, p.Strength, (int)(p.Arrival + 6 * Hour)) * .98f);
        var surface = Find.WorldGrid.Surface;
        // Another storm due within two days would share the warning and the rain.
        static bool Alone(int tile, TyphoonPass p) => TileTyphoons.Between(new(tile), p.Warning - 2 * Day, p.Departure + 2 * Day).Count == 1;
        var rivers = Enumerable.Range(0, surface.TilesCount).Where(i => surface.Tiles[i] is SurfaceTile { WaterCovered: false } t &&
            !t.Rivers.NullOrEmpty() && t.hilliness is Hilliness.Flat or Hilliness.SmallHills && KnownWeather.HasTorrentialRain(surface.Tiles[i].PrimaryBiome) &&
            TileFinder.IsValidTileForNewSettlement(new PlanetTile(i))).ToList();
        (riverHome, secondRiver) = (-1, -1);
        int eyes = 0;
        for (int from = First; from < Horizon && secondRiver < 0; from += 25 * TyphoonSchedule.Year)
        {
            int until = from + 25 * TyphoonSchedule.Year - 1;
            foreach (int home in rivers)
            {
                var mine = TileTyphoons.Between(new(home), from, until).Where(p => p.Eye && Floods(home, p) && Alone(home, p)).ToDictionary(p => p.Id);
                if (mine.Count == 0) continue;
                eyes++;
                Vector3 centre = surface.GetTileCenter(new PlanetTile(home));
                foreach (int i in rivers.Where(i => i != home).OrderBy(i => (surface.GetTileCenter(new PlanetTile(i)) - centre).sqrMagnitude).Take(40))
                {
                    foreach (var q in TileTyphoons.Between(new(i), from, until))
                        if (mine.TryGetValue(q.Id, out var p) && q.Strength >= .4f && q.Arrival != p.Arrival && Floods(i, q) && Alone(i, q))
                        { (riverHome, secondRiver, here, there) = (home, i, p, q); break; }
                    if (secondRiver >= 0) break;
                }
                if (secondRiver >= 0) break;
            }
        }
        Log.Message($"[Typhoon live] {rivers.Count} river tiles, {eyes} flooded under an eye before a match, chose {riverHome} and {secondRiver}");
        ctx.Require(secondRiver >= 0, "No second river colony shares a flooding storm");
        // Start again on the same planet, at the river.
        await StormFixtureSteps.GenerateWorldAndStart(ctx, StormFixtureBaseline.DevWorldSeed, 1f, riverHome);
        if (!UnityData.IsInMainThread) await ctx.WaitFrames(1);
        ElapsedWeatherMatrix.ConfigureAnomaly(ctx);
        NoIncidents();
        ctx.Require(TileTyphoons.Between(new(riverHome), here.Arrival, here.Arrival + 1).Contains(here), "The storm changed on the same planet");
        Rand.PushState(StormFixtureBaseline.WorldgenSeed);
        try
        {
            SettleUtility.AddNewHome(new PlanetTile(secondRiver), Faction.OfPlayer);
            GetOrGenerateMapUtility.GetOrGenerateMap(new PlanetTile(secondRiver), new IntVec3(150, 1, 150), null);
        }
        finally { Rand.PopState(); }
        foreach (Map map in Find.Maps) Ordinary(map, "Clear");
        TyphoonSwitches(true);
        SetAbs(here.Warning - 3);
        Log.Message($"[Typhoon live] {riverHome} {here} | {secondRiver} {there}");
    }

    private static void Follow(int ticks)
    {
        long start = GenTicks.TicksAbs;
        while (GenTicks.TicksAbs < start + ticks)
        {
            Find.TickManager.DoSingleTick();
            if (GenTicks.TicksAbs % 500 != 0) continue;
            foreach (Map map in Find.Maps)
            {
                long now = GenTicks.TicksAbs;
                if (!Passage.TryGetValue(map.Tile.tileId, out var list)) Passage[map.Tile.tileId] = list = [];
                bool wind = StormPresentationState.WindTrialEnabled;
                StormPresentationState.WindTrialEnabled = false;
                float plain = (float)BaseWind.Invoke(map.windManager, [(int)now])!;
                StormPresentationState.WindTrialEnabled = wind;
                map.skyManager.SkyManagerUpdate();
                var pass = map.Tile.tileId == riverHome ? here : there;
                list.Add(new(now, pass.At(now), map.weatherManager.curWeather.defName, map.windManager.WindSpeed, plain,
                    map.weatherManager.RainRate, map.skyManager.CurSkyGlow, Wet(map)));
            }
        }
    }

    [When("the typhoon is announced and its core arrives", TimeoutSeconds = 300)]
    public static async Task Announce(PickleContext ctx)
    {
        // The save was made just before the warning. It must appear on its own tick, with no saved notice.
        long now = GenTicks.TicksAbs;
        if (now >= here.Warning) SetAbs(now = here.Warning - 3);
        ctx.Assert(TileTyphoons.Outlook(new(riverHome), here.Warning - 1).Next?.Id != here.Id &&
            TileTyphoons.Outlook(new(riverHome), here.Warning).Next == here, "Warning did not appear on time after loading");
        long first = Math.Min(here.Arrival, there.Arrival);
        SetAbs(first - Hour);
        foreach (Map map in Find.Maps) Ordinary(map, "Clear");
        long stop = here.Arrival + 6 * Hour + Hour / 2;
        Follow((int)(stop - GenTicks.TicksAbs));
        Map coast = MapAt(riverHome);
        ctx.Require(coast.weatherManager.curWeather.defName == "TorrentialRain", $"Core brought {coast.weatherManager.curWeather}");
        ctx.Assert(Duration(coast.weatherDecider) == coast.weatherManager.curWeatherAge + (int)(here.Arrival + 7 * Hour - GenTicks.TicksAbs) - 1,
            "Core does not end on time");
        ctx.Assert(RiverFloods(coast).Count == 1, "The river did not rise an hour into the core");
        floodsBefore = (RiverFloods(coast).Single().thingIDNumber, RiverFloods(MapAt(secondRiver)).FirstOrDefault()?.thingIDNumber ?? -1);
        await Picture(ctx, coast, "core");
    }

    private static async Task Picture(PickleContext ctx, Map map, string name)
    {
        string dir = Path.GetFullPath(".local/11g-typhoon/shots");
        Directory.CreateDirectory(dir);
        Current.Game.CurrentMap = map;
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        Find.CameraDriver.JumpToCurrentMapLoc(map.Center);
        Find.CameraDriver.SetRootPosAndSize(map.Center.ToVector3Shifted(), 26f);
        Find.ScreenshotModeHandler.Active = true;
        await ctx.WaitFrames(20);
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
        await ctx.WaitFrames(5);
        Find.ScreenshotModeHandler.Active = false;
    }

    [Then("the rest of the typhoon passes once over both colonies", TimeoutSeconds = 400)]
    public static async Task Passes(PickleContext ctx)
    {
        Map coast = MapAt(riverHome), second = MapAt(secondRiver);
        var title = "LetterLabelSeasonalFlooding".Translate().ToString();
        ctx.Assert(RiverFloods(coast).Single().thingIDNumber == floodsBefore.Coast, "Loading changed the flood");
        Follow((int)(here.Arrival + 8 * Hour + Hour / 2 - GenTicks.TicksAbs));
        await Picture(ctx, coast, "eye");
        Follow((int)(here.Arrival + 13 * Hour + Hour / 2 - GenTicks.TicksAbs));
        await Picture(ctx, coast, "rear");
        Follow((int)(Math.Max(here.Departure, there.Departure) + Hour - GenTicks.TicksAbs));

        foreach (var (map, pass) in new[] { (coast, here), (second, there) })
        {
            var all = Passage[map.Tile.tileId];
            var expected = new Dictionary<TyphoonStage, string[]>
            {
                [TyphoonStage.Outer] = ["Rain"], [TyphoonStage.Eye] = ["Clear"], [TyphoonStage.Rear] = ["Rain"],
                [TyphoonStage.Recovery] = ["FoggyRain"],
                [TyphoonStage.Core] = KnownWeather.HasTorrentialRain(map.Biome) ? ["TorrentialRain", "RainyThunderstorm"] : ["RainyThunderstorm"],
            };
            foreach (var group in all.Where(s => expected.ContainsKey(s.Stage)).GroupBy(s => s.Stage))
            {
                var s = group.ToList();
                Log.Message($"[Typhoon live] {map.Tile.tileId} {map.Biome.defName} strength {pass.Strength:F2} {group.Key}: " +
                    $"{string.Join("/", s.Select(x => x.Weather).Distinct())} wind {s.Average(x => x.Wind):F2} ({s.Min(x => x.Wind):F2}-{s.Max(x => x.Wind):F2}) " +
                    $"base {s.Average(x => x.Base):F2} rain {s.Average(x => x.Rain):F2} glow {s.Average(x => x.Glow):F2} wet {s.Max(x => x.Wet)} " +
                    $"turbine {s.Average(x => Math.Min(x.Wind, 1.5f) / 1.5f):P0} vs {s.Average(x => Math.Min(x.Base, 1.5f) / 1.5f):P0}");
                ctx.Assert(s.All(x => expected[group.Key].Contains(x.Weather)), $"{map.Tile} {group.Key}: {string.Join("/", s.Select(x => x.Weather).Distinct())}");
            }
            var core = all.Where(s => s.Stage == TyphoonStage.Core).ToList();
            // A gale is a least wind. A natural gust can make the outer bands blow harder, so test the core itself.
            ctx.Assert(core.Count > 0 && core.Average(x => x.Wind) > 1.2f, "The core has no gale");
            ctx.Assert(map.listerThings.ThingsOfDef(DefDatabase<ThingDef>.GetNamed("TorrentialRainFlood")).Count == 0, "Torrential water still rising after the storm");
            ctx.Assert(ScheduledWeather.Current(map) is not { Type: StormType.Typhoon }, "Typhoon did not end");
        }
        var eye = Passage[riverHome].Where(s => s.Stage == TyphoonStage.Eye).ToList();
        ctx.Assert(eye.Min(x => x.Wind) < .3f, $"No calm in the eye {eye.Min(x => x.Wind)}");
        int letters = Find.LetterStack.LettersListForReading.Count(l => l.Label.ToString() == title);
        Log.Message($"[Typhoon live] flood letters {letters}, floods {RiverFloods(coast).Count}/{RiverFloods(second).Count}, second flood before save {floodsBefore.Second}");
        ctx.Assert(RiverFloods(coast).Count == 1 && RiverFloods(second).Count == 1 && letters == 2, "Expected exactly one river flood per colony");
        Directory.CreateDirectory(".local/11g-typhoon");
        File.WriteAllText(".local/11g-typhoon/passage.json", JsonSerializer.Serialize(Passage));
    }

    // Opens and closes the colony the way a gravship does: the game's own map call on arrival, its own abandon on leaving.
    private static Map Land(int tile, int size = 150)
    {
        SettleUtility.AddNewHome(new PlanetTile(tile), Faction.OfPlayer);
        Rand.PushState(StormFixtureBaseline.WorldgenSeed);
        try { return GetOrGenerateMapUtility.GetOrGenerateMap(new PlanetTile(tile), new IntVec3(size, 1, size), null); }
        finally { Rand.PopState(); }
    }

    [Then("a ship can land in the storm, leave and return without a second flood", TimeoutSeconds = 400)]
    public static void LandAndLeave(PickleContext ctx)
    {
        void Leave() => MapAt(secondRiver).Parent.Abandon(wasGravshipLaunch: true);
        Leave();
        // The next strong storm here, so the clock only moves forward.
        there = TileTyphoons.Between(new(secondRiver), there.Departure + Day, Horizon).First(p => p.Strength >= .4f && !p.Eye);
        ctx.Assert(Find.Maps.All(m => m.Tile.tileId != secondRiver), "The old map is still open");
        bool torrential = KnownWeather.HasTorrentialRain(new PlanetTile(secondRiver).Tile.PrimaryBiome);
        foreach (var (hours, stage) in new[] { (-1, "before"), (2, "Rain"), (6, torrential ? "TorrentialRain" : "RainyThunderstorm"), (16, "FoggyRain"), (19, "after") })
        {
            long at = there.Arrival + hours * Hour + Hour / 2;
            SetAbs(at);
            Map map = Land(secondRiver);
            Find.TickManager.DoSingleTick();
            Find.TickManager.DoSingleTick();
            var weather = map.weatherManager.curWeather.defName;
            var pass = there;
            var segment = ScheduledWeather.Current(map);
            bool storm = segment is { Type: StormType.Typhoon } s && s.Episode == pass.Id;
            Log.Message($"[Typhoon live] landed {hours}.5 h from arrival: {weather}, typhoon {storm}, wind {map.windManager.WindSpeed:F2}, outlook {TileTyphoons.Outlook(map.Tile, GenTicks.TicksAbs)}");
            ctx.Assert(storm == (hours is >= 0 and < 18), $"Wrong storm at {hours}");
            if (storm) ctx.Assert(weather == stage, $"Landed in {weather}, expected {stage}");
            if (hours == 6)
            {
                Run(3 * Hour);
                ctx.Assert(RiverFloods(map).Count == 0, "Landing after the flood hour replayed the flood");
            }
            Leave();
        }
        // Settling a little under 8 days before it arrives keeps it and its warning away. A full 8 days does not.
        var settled = AccessTools.FieldRefAccess<TickManager, int>("lastSettleTicksInt");
        int original = settled(Find.TickManager);
        foreach (int late in new[] { 1, 0 })
        {
            SetAbs(there.Arrival - 8 * Day + late);
            Find.TickManager.ResetSettlementTicks();
            bool warned = TileTyphoons.Outlook(new(secondRiver), there.Arrival - Hour).Next?.Id == there.Id;
            // The colony is spared, but the place keeps its storm for a forecast. Opening and closing more maps in one frame upsets the game's path jobs.
            bool storm = TileTyphoons.Reaching(new(secondRiver), there.Arrival, there.Arrival + Hour).Any(p => p.Id == there.Id);
            ctx.Assert(ScheduledWeather.SegmentAt(new(secondRiver), there.Arrival + 6 * Hour) is { Type: StormType.Typhoon } s && s.Episode == there.Id, "The forecast lost the storm");
            Log.Message($"[Typhoon live] settled 8 days less {late} ticks before arrival: warned {warned}, storm {storm}");
            ctx.Assert(warned == (late == 0) && storm == (late == 0), $"Wrong first 8 days at {late}");
        }
        settled(Find.TickManager) = original;
        // Settling anew drops the storm from an open map at once, without waiting for its two-day plan to run out.
        SetAbs(there.Arrival + 6 * Hour + Hour / 2);
        Map calm = Land(secondRiver);
        Run(2);
        bool InStorm() => ScheduledWeather.Current(calm) is { Type: StormType.Typhoon };
        bool before = InStorm();
        Find.TickManager.ResetSettlementTicks();
        Run(1);
        bool after = InStorm();
        settled(Find.TickManager) = original;
        Run(1);
        ctx.Assert(before && !after && InStorm(), $"Settling anew left the old plan: {before}, {after}");
        // Switched off, the same date is ordinary weather again.
        TyphoonSwitches(false);
        Run(3);
        ctx.Assert(!ScheduledWeather.TryGetActiveEffect(calm, out _) && RiverFloods(calm).Count == 0, "The trial left something running");
        Leave();
    }

    // ---- Tornado trial ----

    private static int mountainTile, tornadoId;
    private static Vector2 tornadoAt;
    private static readonly AccessTools.FieldRef<Tornado, Vector2> TornadoAt = AccessTools.FieldRefAccess<Tornado, Vector2>("realPosition");

    private static List<Tornado> Ours(Map map) =>
        map.listerThings.ThingsOfDef(DefDatabase<ThingDef>.GetNamed("Tornado")).Where(TyphoonTornado.IsOurs).Cast<Tornado>().ToList();

    private static void HoldCore(Map map, long episodeStart, long end)
    {
        Ordinary(map, "Clear");
        RainLock(map.weatherDecider) = 0;
        // The scheduler plans ahead. A gap in the clock makes it look again.
        SetAbs(GenTicks.TicksAbs + 2);
        // A stage found partway through counts as used, so the staged one begins two ticks from now.
        long start = GenTicks.TicksAbs + 2;
        PlanetTile tile = map.Tile;
        ScheduledWeather.PlanOverride = (t, now) => t == tile && now >= start && now < end
            ? new StormSegment(9, 1, StormWeather.RainyThunderstorm, start, end, false, StormType.Typhoon, 1f,
                episodeStart, end, 4, episodeStart) : null;
    }

    [Given("a flat colony and a mountain colony are ready for tornadoes", TimeoutSeconds = 300)]
    public static async Task PrepareTornado(PickleContext ctx)
    {
        LocalWeatherMod.Settings.ApplyPreset(WeatherPreset.Balanced);
        await StormFixtureSteps.GenerateWorldAndStart(ctx, StormFixtureBaseline.DevWorldSeed, StormFixtureBaseline.DevWorldCoverage, Coast);
        if (!UnityData.IsInMainThread) await ctx.WaitFrames(1);
        ElapsedWeatherMatrix.ConfigureAnomaly(ctx);
        NoIncidents();
        var surface = Find.WorldGrid.Surface;
        Vector3 centre = surface.GetTileCenter(new PlanetTile(Coast));
        mountainTile = Enumerable.Range(0, surface.TilesCount).Where(i => surface.Tiles[i] is { WaterCovered: false, hilliness: Hilliness.Mountainous } t &&
            t.PrimaryBiome.defName.StartsWith("Tropical") && Find.WorldObjects.MapParentAt(new PlanetTile(i)) == null)
            .OrderBy(i => (surface.GetTileCenter(new PlanetTile(i)) - centre).sqrMagnitude).First();
        Land(mountainTile);
        WarmStart();
        ScheduledWeather.TrialEnabled = ScheduledWeather.TyphoonTrial = true;
    }

    [When("tornadoes cross the mountain map", TimeoutSeconds = 400)]
    public static void Mountains(PickleContext ctx)
    {
        Map map = MapAt(mountainTile);
        double rock = (double)map.AllCells.Count(c => TyphoonTornado.IsMountain(map, c)) / map.cellIndices.NumGridCells;
        ctx.Require(rock > .1, $"Only {rock:P0} mountain");
        long end = GenTicks.TicksAbs + 60 * Hour;
        HoldCore(map, GenTicks.TicksAbs - 8 * Hour, end);
        Run(3);
        ctx.Require(ScheduledWeather.TryGetActiveEffect(map, out _), "The staged core is not running");
        int spawned, steps = 0, inside = 0;
        var rand = SettlementTimingProbe.getRandState();
        var ours = Enumerable.Range(0, 24).Select(i => TyphoonTornado.TrySpawn(map, i)).Where(t => t != null).ToList();
        spawned = ours.Count;
        ctx.Assert(rand.Equals(SettlementTimingProbe.getRandState()), "Spawning moved the game's random numbers");
        // One of the game's own must stay free of the rule, so the mark works both ways.
        var plain = (Tornado)GenSpawn.Spawn(DefDatabase<ThingDef>.GetNamed("Tornado"), ours[0]!.Position, map);
        ctx.Assert(!TyphoonTornado.IsOurs(plain) && ours.All(t => TyphoonTornado.IsOurs(t!)), "Wrong mark");
        int plainInside = 0;
        var last = ours.ToDictionary(t => t!, t => TornadoAt(t!));
        Run(9000, () =>
        {
            if (!plain.Destroyed && TyphoonTornado.IsMountain(map, plain.Position)) plainInside++;
            foreach (var t in ours)
            {
                if (t!.Destroyed) continue;
                Vector2 now = TornadoAt(t), was = last[t];
                // Every quarter cell of the swept path, not only where it ended up.
                for (int i = 1; i <= 4; i++)
                {
                    Vector2 p = Vector2.Lerp(was, now, i / 4f);
                    steps++;
                    if (TyphoonTornado.IsMountain(map, new Vector3(p.x, 0f, p.y).ToIntVec3())) inside++;
                }
                last[t] = now;
            }
        });
        Log.Message($"[Tornado] mountain {rock:P0}, spawned {spawned}/24, swept points {steps}, over mountain {inside}, game's own over mountain {plainInside} ticks");
        ctx.Assert(spawned > 0 && steps > 10000 && inside == 0, $"{inside} steps over mountain");
        if (!plain.Destroyed) plain.Destroy();
        // The core ends: every one of ours must be gone within the game's two-second fade.
        ScheduledWeather.PlanOverride = (_, _) => null;
        Run(130);
        ctx.Assert(Ours(map).Count == 0, "A tornado outlived the core");

        // Spawning: once, on its own tick, and it survives a save.
        long start = GenTicks.TicksAbs + 10 - 6 * Hour - Hour / 2;
        while (TyphoonTornado.Draw(start, map) >= TyphoonTornado.Chance) start++;
        long due = start + 6 * Hour + Hour / 2;
        HoldCore(map, start, due + 4 * Hour);
        TyphoonTornado.TrialEnabled = true;
        while (GenTicks.TicksAbs < due - 1) Find.TickManager.DoSingleTick();
        ctx.Assert(Ours(map).Count == 0, "Early tornado");
        Run(200);
        ctx.Assert(Ours(map).Count == 1, $"{Ours(map).Count} tornadoes on the spawn tick");
        (tornadoId, tornadoAt) = (Ours(map)[0].thingIDNumber, TornadoAt(Ours(map)[0]));
    }

    [Then("the saved tornado is still ours and ends with the core", TimeoutSeconds = 300)]
    public static void TornadoResumes(PickleContext ctx)
    {
        Map map = MapAt(mountainTile);
        var t = Ours(map).Single();
        ctx.Assert(t.thingIDNumber == tornadoId && (TornadoAt(t) - tornadoAt).magnitude < 5f, "A different tornado after loading");
        int inside = 0;
        Run(2000, () => { if (!t.Destroyed && TyphoonTornado.IsMountain(map, t.Position)) inside++; });
        ctx.Assert(inside == 0 && Ours(map).Count <= 1, "Lost its rule or doubled after loading");
        ScheduledWeather.PlanOverride = (_, _) => null;
        Run(130);
        ctx.Assert(Ours(map).Count == 0, "The tornado outlived the core after loading");
        TyphoonTornado.TrialEnabled = false;
    }

    [Then("I measure what tornadoes cost a small colony", TimeoutSeconds = 800)]
    public static void TornadoCost(PickleContext ctx)
    {
        // A normal 250 by 250 map, since a small one would send every tornado through the base.
        var surface = Find.WorldGrid.Surface;
        int flat = Enumerable.Range(0, surface.GetTileNeighborCount(new PlanetTile(Coast))).Select(i => surface.GetTileNeighbor(new PlanetTile(Coast), i).tileId)
            .First(i => surface.Tiles[i] is { WaterCovered: false, hilliness: Hilliness.Flat or Hilliness.SmallHills });
        Map map = Land(flat, 250);
        var clock = Stopwatch.StartNew();
        MapAt(mountainTile).Parent.Abandon(wasGravshipLaunch: true);
        var rows = new List<object>();
        const int length = 13, rooms = 6;
        IntVec3 corner = map.Center - new IntVec3(21, 0, 14);
        List<Building> Build()
        {
            var built = new List<Building>();
            foreach (IntVec3 c in new CellRect(corner.x - 2, corner.z - 2, 46, 32))
            {
                foreach (Thing t in c.GetThingList(map).Where(t => t is not Pawn && t.def.destroyable).ToList()) t.Destroy();
                map.terrainGrid.SetTerrain(c, TerrainDefOf.Concrete);
                map.roofGrid.SetRoof(c, null);
            }
            for (int r = 0; r < rooms; r++)
            {
                var rect = new CellRect(corner.x + r % 3 * 14, corner.z + r / 3 * 14, length, length);
                foreach (IntVec3 c in rect.EdgeCells)
                    built.Add((Building)GenSpawn.Spawn(Own(ThingDefOf.Wall, ThingDefOf.WoodLog), c, map));
                built.Add((Building)GenSpawn.Spawn(Own(ThingDefOf.Wall, ThingDefOf.WoodLog), rect.CenterCell, map));
                foreach (IntVec3 c in rect) map.roofGrid.SetRoof(c, RoofDefOf.RoofConstructed);
            }
            return built;
        }
        static Thing Own(ThingDef def, ThingDef stuff)
        {
            Thing t = ThingMaker.MakeThing(def, stuff);
            t.SetFaction(Faction.OfPlayer);
            return t;
        }
        double worst = 0, total = 0;
        int hit = 0, people = 0, deaths = 0;
        const int trials = 24;
        // -1 is the same staged core without a tornado.
        for (int trial = -1; trial < trials; trial++)
        {
            var built = Build();
            double hp = built.Sum(b => b.MaxHitPoints);
            int roofs = map.AllCells.Count(c => map.roofGrid.RoofAt(c) == RoofDefOf.RoofConstructed);
            var crew = Enumerable.Range(0, 5).Select(_ => (Pawn)GenSpawn.Spawn(PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer),
                CellRect.CenteredOn(corner + new IntVec3(6, 0, 9), 2).RandomCell, map)).ToList();
            HoldCore(map, GenTicks.TicksAbs - 6 * Hour, GenTicks.TicksAbs + 3 * Hour + Hour / 2);
            Run(3);
            if (trial >= 0) ctx.Require(TyphoonTornado.TrySpawn(map, 100 + trial) != null, "No room to spawn");
            Run(3 * Hour + Hour / 2 + 150);
            ctx.Assert(Ours(map).Count == 0, "Tornado outlived the core");
            double lost = built.Sum(b => b.Destroyed ? b.MaxHitPoints : b.MaxHitPoints - b.HitPoints);
            int gone = built.Count(b => b.Destroyed), torn = roofs - map.AllCells.Count(c => map.roofGrid.RoofAt(c) == RoofDefOf.RoofConstructed);
            int hurt = crew.Count(p => p.Dead || p.health.hediffSet.hediffs.Any(h => h is Hediff_Injury && !h.IsPermanent())), dead = crew.Count(p => p.Dead);
            double work = built.Where(b => b.Destroyed).Sum(b => b.GetStatValue(StatDefOf.WorkToBuild));
            rows.Add(new { trial, walls = built.Count, hp, lost, gone, torn, hurt, dead, rebuildWork = work });
            if (trial >= 0)
            {
                total += lost / hp; worst = Math.Max(worst, lost / hp); people += hurt; deaths += dead;
                if (lost > 0) hit++;
            }
            else ctx.Assert(lost == 0 && hurt == 0, $"The core alone did damage: {lost}, {hurt} hurt");
            foreach (Pawn p in crew) if (!p.Destroyed) p.Destroy();
            foreach (Thing corpse in map.listerThings.ThingsInGroup(ThingRequestGroup.Corpse).ToList()) corpse.Destroy();
        }
        ScheduledWeather.PlanOverride = null;
        File.WriteAllText(".local/11g-typhoon/tornado.json", JsonSerializer.Serialize(rows, new JsonSerializerOptions { WriteIndented = true }));
        Log.Message($"[Tornado] {trials} tornadoes: {hit} hit the base, mean loss {total / trials:P1} of wall HP, worst {worst:P1}, people hurt {people}/{trials * 5}, dead {deaths}, wall {clock.Elapsed.TotalSeconds:F0}s");
    }
}
