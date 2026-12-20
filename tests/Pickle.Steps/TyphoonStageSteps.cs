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
        await StormFixtureSteps.GenerateWorldAndStart(ctx, StormFixtureBaseline.DevWorldSeed, 1f, FullPlanetStart);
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
    private static readonly AccessTools.FieldRef<Tornado, float> TornadoHeading = AccessTools.FieldRefAccess<Tornado, float>("direction");
    private static int fakeNonHomeMapId = -1;
    private static void ForceNonHome(Map __instance, ref bool __result)
    {
        if (__instance.uniqueID == fakeNonHomeMapId) __result = false;
    }

    private static List<Tornado> Ours(Map map) =>
        map.listerThings.ThingsOfDef(DefDatabase<ThingDef>.GetNamed("Tornado")).Where(TyphoonTornado.IsOurs).Cast<Tornado>().ToList();

    private static ulong nextEp = 9;
    private static void HoldCore(Map map, long episodeStart, long end, int stage = 1, int stageCount = 4, float strength = 1f)
    {
        Ordinary(map, "Clear");
        RainLock(map.weatherDecider) = 0;
        // The scheduler plans ahead. A gap in the clock makes it look again.
        SetAbs(GenTicks.TicksAbs + 2);
        // A stage found partway through counts as used, so the staged one begins two ticks from now.
        long start = GenTicks.TicksAbs + 2;
        ulong ep = nextEp++;
        PlanetTile tile = map.Tile;
        ScheduledWeather.PlanOverride = (t, now) => t == tile && now >= start && now < end
            ? new StormSegment(ep, stage, StormWeather.RainyThunderstorm, start, end, false, StormType.Typhoon, strength,
                episodeStart, end, stageCount, episodeStart) : null;
    }

    private static void HoldSquall(Map map, long episodeStart, long end)
    {
        Ordinary(map, "Clear");
        RainLock(map.weatherDecider) = 0;
        SetAbs(GenTicks.TicksAbs + 2);
        long start = GenTicks.TicksAbs + 2;
        ulong ep = nextEp++;
        PlanetTile tile = map.Tile;
        ScheduledWeather.PlanOverride = (t, now) => t == tile && now >= start && now < end
            ? new StormSegment(ep, 0, StormWeather.RainyThunderstorm, start, end, false, StormType.Squall, 1f,
                episodeStart, end, 2, episodeStart) : null;
    }

    private static void AbandonSafely(Map oldMap, Map keepLive)
    {
        if (Current.Game.CurrentMap == oldMap)
            Current.Game.CurrentMap = keepLive;
        oldMap.Parent.Abandon(wasGravshipLaunch: true);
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
        int spawned, steps = 0, inside = 0, diskHits = 0, headingBad = 0;
        int closeCells = GenRadial.NumCellsInRadius(4.2f);
        var rand = SettlementTimingProbe.getRandState();
        var ours = Enumerable.Range(0, 24).Select(i => TyphoonTornado.TrySpawn(map, i)).Where(t => t != null).ToList();
        spawned = ours.Count;
        ctx.Assert(rand.Equals(SettlementTimingProbe.getRandState()), "Spawning moved the game's random numbers");
        // One of the game's own must stay free of the rule, so the mark works both ways.
        var plain = (Tornado)GenSpawn.Spawn(DefDatabase<ThingDef>.GetNamed("Tornado"), ours[0]!.Position, map);
        ctx.Assert(!TyphoonTornado.IsOurs(plain) && ours.All(t => TyphoonTornado.IsOurs(t!)), "Wrong mark");
        int plainInside = 0;
        var last = ours.ToDictionary(t => t!, t => TornadoAt(t!));
        var aliveTicks = ours.ToDictionary(t => t!, _ => 0);
        Run(9000, () =>
        {
            if (!plain.Destroyed && TyphoonTornado.IsMountain(map, plain.Position)) plainInside++;
            foreach (var t in ours)
            {
                if (t!.Destroyed) continue;
                aliveTicks[t]++;
                float h = TornadoHeading(t);
                if (!TornadoProfile.TryDecode(h, out _, out _)) headingBad++;
                Vector2 now = TornadoAt(t), was = last[t];
                // Every quarter cell of the swept path, not only where it ended up.
                for (int i = 1; i <= 4; i++)
                {
                    Vector2 p = Vector2.Lerp(was, now, i / 4f);
                    steps++;
                    if (TyphoonTornado.IsMountain(map, new Vector3(p.x, 0f, p.y).ToIntVec3())) inside++;
                }
                // Check this tornado's own close-damage disk around its current cell.
                if (TyphoonTornado.TryGetProfile(t, out TornadoProfile prof))
                {
                    int rCells = GenRadial.NumCellsInRadius(prof.CloseRadius);
                    IntVec3 pos = t.Position;
                    for (int k = 0; k < rCells; k++)
                    {
                        if (TyphoonTornado.IsMountain(map, pos + GenRadial.RadialPattern[k]))
                        {
                            diskHits++;
                            break;
                        }
                    }
                }
                last[t] = now;
            }
        });
        int surviving = ours.Count(t => !t!.Destroyed);
        int shortLived = ours.Count(t => aliveTicks[t!] < 500);
        Log.Message($"[Tornado] mountain {rock:P0}, spawned {spawned}/24, surviving@9000 {surviving}, shortLived(<500) {shortLived}, " +
            $"swept points {steps}, center over mountain {inside}, own-disk mountain ticks {diskHits}, headingBad {headingBad}, game's own over mountain {plainInside} ticks");
        ctx.Assert(spawned > 0 && steps > 10000 && inside == 0 && headingBad == 0,
            $"center={inside}, disk={diskHits}, headingBad={headingBad}");
        if (!plain.Destroyed) plain.Destroy();

        // Toggle Typhoons off mid-tornado: our active tornado must fade out cleanly within 2 seconds.
        if (Ours(map).Count > 0)
        {
            ScheduledWeather.TyphoonTrial = false;
            Run(130);
            ctx.Assert(Ours(map).Count == 0, "A tornado kept running after Typhoons were switched off");
            ScheduledWeather.TyphoonTrial = true;
        }
        // The core ends: every one of ours must be gone within the game's two-second fade.
        ScheduledWeather.PlanOverride = (_, _) => null;
        Run(130);
        ctx.Assert(Ours(map).Count == 0, "A tornado outlived the core");

        // Supercell live coverage: 0 potential on mountainous map, auto-spawn at squall hour + steering on SmallHills with rock.
        ctx.Assert(TyphoonTornado.SupercellPotential(map) == 0f, "Expected 0 supercell potential on mountainous tile");
        var surface = Find.WorldGrid.Surface;
        int scTile = -1;
        float scBestPot = 0f;
        for (int i = 0; i < surface.TilesCount; i++)
        {
            if (surface.Tiles[i] is not { WaterCovered: false, hilliness: Hilliness.SmallHills }) continue;
            var pt = new PlanetTile(i);
            float lat = Math.Abs(Find.WorldGrid.LongLatOf(pt).y);
            if (lat < 20f || lat > 60f) continue;
            if (Find.WorldObjects.MapParentAt(pt) != null) continue;
            if (!TileStormReader.TryRead(pt, out StormRegionInputs inputs, out _)) continue;
            float pot = TornadoProfile.SupercellPotential(inputs, 0.75f);
            if (pot > scBestPot) { scBestPot = pot; scTile = i; }
        }
        ctx.Require(scTile >= 0 && scBestPot > 0.1f, $"No SmallHills mid-latitude supercell tile found (best={scBestPot:F3})");
        Map scMap = Land(scTile);
        Current.Game.CurrentMap = scMap;
        try
        {
            double scRock = (double)scMap.AllCells.Count(c => TyphoonTornado.IsMountain(scMap, c)) / scMap.cellIndices.NumGridCells;
            ctx.Require(scRock > 0.0, $"Expected rock cells on SmallHills supercell map {scTile}, got 0");
            float livePot = TyphoonTornado.SupercellPotential(scMap);
            ctx.Assert(Math.Abs(livePot - scBestPot) < 0.01f, $"Supercell potential mismatch: {livePot:F3} vs {scBestPot:F3}");

            // Ensure a warm midday season so RainyThunderstorm is not vetoed by freezing temperatures on a mid-latitude tile.
            for (int jump = 0; jump < 4 && !KnownWeather.ForStage(StormWeather.RainyThunderstorm)!.temperatureRange.Includes(scMap.mapTemperature.OutdoorTemp); jump++)
            {
                SetAbs(GenTicks.TicksAbs + 15 * Day);
                Find.World.tileTemperatures.ClearCaches();
            }
            long scOff = GenDate.LocalTicksOffsetFromLongitude(Find.WorldGrid.LongLatOf(scMap.Tile).x);
            long scNowLocal = GenTicks.TicksAbs + scOff;
            long scNoon = ((scNowLocal / Day) + 1) * Day + 12 * Hour - scOff;
            SetAbs(scNoon);
            Find.World.tileTemperatures.ClearCaches();

            // Auto-spawn on its own at EpisodeStart + Hour during a Squall.
            ScheduledWeather.ExtendedTrial = true;
            TyphoonTornado.TrialEnabled = true;
            long scStart = GenTicks.TicksAbs + 10 - Hour;
            float scProb = TyphoonTornado.SupercellChance * livePot * 1f;
            while (TyphoonTornado.Draw(scStart, scMap, StormType.Squall, 1) >= scProb) scStart++;
            long scDue = scStart + Hour;
            HoldSquall(scMap, scStart, scDue + 4 * Hour);
            while (GenTicks.TicksAbs < scDue - 1) Find.TickManager.DoSingleTick();
            ctx.Assert(Ours(scMap).Count == 0, "Supercell spawned before squall hour");
            Run(20);
            ctx.Assert(Ours(scMap).Count == 1,
                $"Expected 1 auto-spawned supercell at squall hour, got {Ours(scMap).Count} (abs={GenTicks.TicksAbs}, due={scDue}, weather={scMap.weatherManager.curWeather}, eff={ScheduledWeather.TryGetActiveEffect(scMap, out var dbgEff)}, temp={scMap.mapTemperature.OutdoorTemp:F1}, pot={livePot:F3}, prob={scProb:F3}, draw={TyphoonTornado.Draw(scStart, scMap, StormType.Squall, 1):F3}, seg={ScheduledWeather.Current(scMap)})");
            Tornado autoSc = Ours(scMap)[0];
            ctx.Assert(TyphoonTornado.TryGetProfile(autoSc, out TornadoProfile autoProf) && autoProf.Kind == TornadoKind.Supercell,
                $"Auto-spawned tornado was {autoProf.Kind}, expected Supercell");
            // Fades cleanly when the squall ends.
            ScheduledWeather.PlanOverride = (_, _) => null;
            Run(130);
            ctx.Assert(Ours(scMap).Count == 0, "Supercell outlived the squall");

            // Steering sweep: 12 supercells (6 T2, 6 T3) on the SmallHills map with rock.
            HoldSquall(scMap, GenTicks.TicksAbs, GenTicks.TicksAbs + 60 * Hour);
            Run(3);
            ctx.Require(ScheduledWeather.TryGetActiveEffect(scMap, out _), "The staged squall is not running");
            var scOurs = Enumerable.Range(0, 12)
                .Select(i => TyphoonTornado.TrySpawn(scMap, 900 + i, TornadoKind.Supercell, i < 6 ? 2 : 3))
                .Where(t => t != null).Cast<Tornado>().ToList();
            ctx.Require(scOurs.Count == 12, $"Expected 12 supercells spawned, got {scOurs.Count}");
            var scLast = scOurs.ToDictionary(t => t, t => TornadoAt(t));
            int scSteps = 0, scInside = 0, scDiskHits = 0, scHeadingBad = 0;
            Run(9000, () =>
            {
                foreach (var t in scOurs)
                {
                    if (t.Destroyed) continue;
                    float h = TornadoHeading(t);
                    if (!TornadoProfile.TryDecode(h, out TornadoKind k, out _) || k != TornadoKind.Supercell) scHeadingBad++;
                    Vector2 now = TornadoAt(t), was = scLast[t];
                    for (int i = 1; i <= 4; i++)
                    {
                        Vector2 p = Vector2.Lerp(was, now, i / 4f);
                        scSteps++;
                        if (TyphoonTornado.IsMountain(scMap, new Vector3(p.x, 0f, p.y).ToIntVec3())) scInside++;
                    }
                    if (TyphoonTornado.TryGetProfile(t, out TornadoProfile prof))
                    {
                        int rCells = GenRadial.NumCellsInRadius(prof.CloseRadius);
                        IntVec3 pos = t.Position;
                        for (int rk = 0; rk < rCells; rk++)
                        {
                            if (TyphoonTornado.IsMountain(scMap, pos + GenRadial.RadialPattern[rk]))
                            {
                                scDiskHits++;
                                break;
                            }
                        }
                    }
                    scLast[t] = now;
                }
            });
            Log.Message($"[Supercell] tile {scTile} rock {scRock:P1}, potential {livePot:F3}, autoSpawn=1 (T{autoProf.Tier}), " +
                $"spawned {scOurs.Count}/12, swept points {scSteps}, center over mountain {scInside}, own-disk mountain ticks {scDiskHits}, headingBad {scHeadingBad}");
            ctx.Assert(scSteps > 5000 && scInside == 0 && scHeadingBad == 0,
                $"Supercell steering failed: center={scInside}, disk={scDiskHits}, headingBad={scHeadingBad}");
            foreach (var t in scOurs) if (!t.Destroyed) t.Destroy();
        }
        finally
        {
            ScheduledWeather.PlanOverride = (_, _) => null;
            ScheduledWeather.ExtendedTrial = false;
            TyphoonTornado.TrialEnabled = false;
            AbandonSafely(scMap, map);
        }

        // IsPlayerHome guard: non-home map must not auto-spawn a typhoon tornado.
        // Advance normally to nhDue - 1 first, then invoke TyphoonTornado.Tick with IsPlayerHome=false so
        // RimWorld's Settlement.ShouldRemoveMapNow does not dispose the 0-colonist test map during DoSingleTick.
        static ScheduledWeather.ActiveStormEffect Core(long at, float strength, int stageCount = 4) => new(StormType.Typhoon,
            StormWeather.RainyThunderstorm, 1, stageCount, strength, at, at + 18 * Hour, at + 5 * Hour, at + (stageCount == 6 ? 7 : 10) * Hour, false);
        // The weakest core brings exactly one.
        long nhStart = GenTicks.TicksAbs + 10 - 5 * Hour - Hour / 4;
        long nhDue = TyphoonTornado.TyphoonSlot(map, Core(nhStart, .4f), 0, 1);
        HoldCore(map, nhStart, nhDue + Hour, strength: .4f);
        TyphoonTornado.TrialEnabled = true;
        while (GenTicks.TicksAbs < nhDue - 1) Find.TickManager.DoSingleTick();
        ctx.Require(ScheduledWeather.TryGetActiveEffect(map, out _), "Core not active before IsPlayerHome check");
        SetAbs(nhDue);
        var homeGetter = AccessTools.PropertyGetter(typeof(Map), nameof(Map.IsPlayerHome));
        var guardHarmony = new Harmony(HarmonyId + ".tornadoHome");
        fakeNonHomeMapId = map.uniqueID;
        guardHarmony.Patch(homeGetter, postfix: new HarmonyMethod(typeof(StormScheduleSteps), nameof(ForceNonHome)));
        try
        {
            TyphoonTornado.Tick(map, allowSpawn: true);
            ctx.Assert(Ours(map).Count == 0, "A non-home map spawned a typhoon tornado");
        }
        finally
        {
            fakeNonHomeMapId = -1;
            guardHarmony.UnpatchAll(guardHarmony.Id);
            ScheduledWeather.PlanOverride = (_, _) => null;
        }

        // Spawning: the weakest core sends its one tornado on its own tick, verified across save/reload.
        long start = GenTicks.TicksAbs + 10 - 5 * Hour - Hour / 4;
        long due = TyphoonTornado.TyphoonSlot(map, Core(start, .4f), 0, 1);
        HoldCore(map, start, due + 4 * Hour, strength: .4f);
        TyphoonTornado.TrialEnabled = true;
        while (GenTicks.TicksAbs < due - 1) Find.TickManager.DoSingleTick();
        ctx.Assert(Ours(map).Count == 0, "Early tornado");
        Run(20);
        ctx.Assert(Ours(map).Count == 1, $"Expected 1 tornado on its own tick, got {Ours(map).Count} (abs={GenTicks.TicksAbs}, due={due}, weather={map.weatherManager.curWeather}, active={ScheduledWeather.IsActive}, trial={ScheduledWeather.TrialEnabled}, tyTrial={ScheduledWeather.TyphoonTrial}, torTrial={TyphoonTornado.TrialEnabled}, temp={map.mapTemperature.OutdoorTemp:F1}, seg={ScheduledWeather.Current(map)})");
        (tornadoId, tornadoAt) = (Ours(map)[0].thingIDNumber, TornadoAt(Ours(map)[0]));

        // A full eye storm has ten, in order, and none in the eye (7 to 9 h).
        var eyeSlots = Enumerable.Range(0, 10).Select(n => TyphoonTornado.TyphoonSlot(map, Core(0, 1f, 6), n, 10)).ToList();
        ctx.Assert(eyeSlots.SequenceEqual(eyeSlots.Distinct().OrderBy(t => t)) && eyeSlots.All(t => t is > 5 * Hour and < 7 * Hour or > 9 * Hour and < 12 * Hour),
            $"Eye-storm tornadoes at {string.Join(" ", eyeSlots)}");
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

    [Then("I measure what tornadoes cost a small colony", TimeoutSeconds = 1800)]
    public static async Task TornadoCost(PickleContext ctx)
    {
        var surface = Find.WorldGrid.Surface;
        var flatCandidates = Enumerable.Range(0, surface.GetTileNeighborCount(new PlanetTile(Coast)))
            .Select(i => surface.GetTileNeighbor(new PlanetTile(Coast), i).tileId)
            .Where(i => i != Coast && surface.Tiles[i] is { WaterCovered: false, hilliness: Hilliness.Flat or Hilliness.SmallHills })
            .Distinct().ToList();
        int flat = flatCandidates[0];
        int flat75 = flatCandidates.Count > 1
            ? flatCandidates[1]
            : Enumerable.Range(0, surface.TilesCount)
                .First(i => i != Coast && i != flat && surface.Tiles[i] is { WaterCovered: false, hilliness: Hilliness.Flat or Hilliness.SmallHills } && Find.WorldObjects.MapParentAt(new PlanetTile(i)) == null);
        Map oldMountain = MapAt(mountainTile);
        var clock = Stopwatch.StartNew();

        static Thing Own(ThingDef def, ThingDef stuff)
        {
            Thing t = ThingMaker.MakeThing(def, stuff);
            t.SetFaction(Faction.OfPlayer);
            return t;
        }

        // ---- 1. Comparison screenshots on flat midday 250x250 map ----
        // Open the new map before abandoning the old one so planet-view DrawWorldLayers never runs during regeneration.
        Map shotMap = Land(flat, 250);
        AbandonSafely(oldMountain, shotMap);
        long shotOff = GenDate.LocalTicksOffsetFromLongitude(Find.WorldGrid.LongLatOf(shotMap.Tile).x);
        SetAbs(((GenTicks.TicksAbs + shotOff) / Day) * Day + 12 * Hour - shotOff);
        Ordinary(shotMap, "Clear");
        ScheduledWeather.PlanOverride = (_, _) => null;
        string shotDir = Path.GetFullPath(".local/11g-typhoon/shots");
        Directory.CreateDirectory(shotDir);

        foreach (IntVec3 c in CellRect.CenteredOn(shotMap.Center, 40))
        {
            if (!c.InBounds(shotMap)) continue;
            foreach (Thing th in c.GetThingList(shotMap).Where(x => x is not Pawn && x.def.destroyable).ToList()) th.Destroy();
            shotMap.roofGrid.SetRoof(c, null);
        }

        async Task Snap(string name, Vector3 focus, float size)
        {
            Current.Game.CurrentMap = shotMap;
            Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
            Find.CameraDriver.SetRootPosAndSize(focus, size);
            Find.ScreenshotModeHandler.Active = true;
            await ctx.WaitFrames(16);
            ScreenCapture.CaptureScreenshot(Path.Combine(shotDir, name + ".png"));
            await ctx.WaitFrames(4);
            Find.ScreenshotModeHandler.Active = false;
        }

        // Side-by-side 3-up in one frame: Typhoon (left) | Original (center) | Mid-latitude Supercell (right).
        var tTy = TyphoonTornado.TrySpawnAt(shotMap, shotMap.Center + new IntVec3(-24, 0, -4), TornadoKind.Typhoon, 3, 90f, 5000)!;
        var tOrig = (Tornado)GenSpawn.Spawn(DefDatabase<ThingDef>.GetNamed("Tornado"), shotMap.Center + new IntVec3(0, 0, -4), shotMap);
        var tMid = TyphoonTornado.TrySpawnAt(shotMap, shotMap.Center + new IntVec3(24, 0, -4), TornadoKind.Supercell, 3, 90f, 9000)!;
        // Advance past the 120-tick fade-in so all three are rendered at full opacity.
        var spawnTickRef = AccessTools.FieldRefAccess<Tornado, int>("spawnTick");
        int back = Find.TickManager.TicksGame - 200;
        spawnTickRef(tTy) = spawnTickRef(tOrig) = spawnTickRef(tMid) = back;
        shotMap.skyManager.SkyManagerUpdate();

        await Snap("tornado-compare-3up", shotMap.Center.ToVector3Shifted(), 36f);
        await Snap("tornado-typhoon", tTy.Position.ToVector3Shifted(), 22f);
        await Snap("tornado-original", tOrig.Position.ToVector3Shifted(), 22f);
        await Snap("tornado-midlat", tMid.Position.ToVector3Shifted(), 22f);
        tTy.Destroy(); tOrig.Destroy(); tMid.Destroy();
        Log.Message("[Tornado 11g-3] Captured 4 comparison screenshots in .local/11g-typhoon/shots/");

        // ---- 2. Direct-hit Wall / Door / Roof Calibration ----
        var calResults = new List<object>();
        (string Label, TornadoKind Kind, int Tier, float Scale)[] calCases =
        [
            ("typhoon_peak_t3", TornadoKind.Typhoon, 3, 1.35f),
            ("original_vanilla", TornadoKind.None, 0, 1.00f),
            ("supercell_peak_t3", TornadoKind.Supercell, 3, 1.40f),
        ];
        ThingDef woodDoor = ThingDefOf.Door;
        (string Name, ThingDef Def, ThingDef Stuff)[] materials =
        [
            ("WoodDoor", woodDoor, ThingDefOf.WoodLog),
            ("WoodWall", ThingDefOf.Wall, ThingDefOf.WoodLog),
            ("SteelWall", ThingDefOf.Wall, ThingDefOf.Steel),
            ("MarbleWall", ThingDefOf.Wall, ThingDef.Named("BlocksMarble")),
            ("SlateWall", ThingDefOf.Wall, ThingDef.Named("BlocksSlate")),
            ("SandstoneWall", ThingDefOf.Wall, ThingDef.Named("BlocksSandstone")),
            ("LimestoneWall", ThingDefOf.Wall, ThingDef.Named("BlocksLimestone")),
            ("GraniteWall", ThingDefOf.Wall, ThingDef.Named("BlocksGranite")),
        ];
        var realPosRef = AccessTools.FieldRefAccess<Tornado, Vector2>("realPosition");
        var ticksLeftRef = AccessTools.FieldRefAccess<Tornado, int>("ticksLeftToDisappear");
        for (int cIdx = 0; cIdx < calCases.Length; cIdx++)
        {
            var (label, kind, tier, _) = calCases[cIdx];
            IntVec3 basePos = shotMap.Center + new IntVec3(-20 + cIdx * 20, 0, 20);
            var placed = new List<(string Name, Thing Thing, int MaxHp)>();
            foreach (IntVec3 c in CellRect.CenteredOn(basePos, 8))
            {
                shotMap.roofGrid.SetRoof(c, null);
            }
            shotMap.roofCollapseBuffer.Clear();
            foreach (IntVec3 c in CellRect.CenteredOn(basePos, 8))
            {
                foreach (Thing th in c.GetThingList(shotMap).Where(x => x is not Pawn && x.def.destroyable).ToList()) th.Destroy();
                shotMap.terrainGrid.SetTerrain(c, TerrainDefOf.Concrete);
            }
            shotMap.roofCollapseBuffer.Clear();
            foreach (IntVec3 c in CellRect.CenteredOn(basePos, 8))
            {
                shotMap.roofGrid.SetRoof(c, RoofDefOf.RoofConstructed);
            }
            // Place each material directly along z = basePos.z (spacing 1 cell on x = basePos.x? No, tornado travels north along +Z: place at x=basePos.x, spaced along z? Wait: heading 0 = north (+Z)).
            // Place all 6 along the centerline x = basePos.x spaced 1 cell apart starting 10 cells north so the tornado hits every one dead-center!
            for (int m = 0; m < materials.Length; m++)
            {
                IntVec3 cell = basePos + new IntVec3(0, 0, -2 + m);
                Thing th = Own(materials[m].Def, materials[m].Stuff);
                GenSpawn.Spawn(th, cell, shotMap);
                placed.Add((materials[m].Name, th, th.MaxHitPoints));
            }
            int roofs0 = CellRect.CenteredOn(basePos, 6).Count(c => shotMap.roofGrid.RoofAt(c) == RoofDefOf.RoofConstructed);
            IntVec3 startCell = basePos + new IntVec3(0, 0, -12);
            if (kind == TornadoKind.Typhoon)
            {
                ScheduledWeather.TyphoonTrial = true;
                HoldCore(shotMap, GenTicks.TicksAbs - 6 * Hour, GenTicks.TicksAbs + 4 * Hour);
                Run(3);
            }
            else if (kind == TornadoKind.Supercell)
            {
                ScheduledWeather.ExtendedTrial = true;
                Ordinary(shotMap, "Clear");
                RainLock(shotMap.weatherDecider) = 0;
                SetAbs(GenTicks.TicksAbs + 2);
                long sqStart = GenTicks.TicksAbs + 2;
                long sqEnd = sqStart + 4 * Hour;
                ulong sqEp = nextEp++;
                PlanetTile sqTile = shotMap.Tile;
                ScheduledWeather.PlanOverride = (t, now) => t == sqTile && now >= sqStart && now < sqEnd
                    ? new StormSegment(sqEp, 0, StormWeather.RainyThunderstorm, sqStart, sqEnd, false, StormType.Squall, 1f,
                        sqStart, sqEnd, 2, sqStart) : null;
                Run(3);
            }
            else
            {
                ScheduledWeather.PlanOverride = (_, _) => null;
            }
            Tornado tor = kind == TornadoKind.None
                ? (Tornado)GenSpawn.Spawn(DefDatabase<ThingDef>.GetNamed("Tornado"), startCell, shotMap)
                : TyphoonTornado.TrySpawnAt(shotMap, startCell, kind, tier, 0f, 1500)!;
            ticksLeftRef(tor) = 1500;
            // Keep the tornado locked strictly along the centerline (x = basePos.x + 0.5, moving +Z at vanilla 0.02833 cells/tick)
            // so the direct-hit HP measurement is exact and repeatable.
            float cx = startCell.x + 0.5f;
            float z = startCell.z + 0.5f;
            int passTicks = kind == TornadoKind.None ? 1200 : TornadoProfile.For(kind, tier).MaxTicks;
            for (int t = 0; t < Math.Min(passTicks, 1200); t++)
            {
                z += 0.028333334f;
                realPosRef(tor) = new Vector2(cx, z);
                TornadoHeading(tor) = kind == TornadoKind.None ? 0f : TornadoProfile.EncodeHeading(kind, tier, 0f);
                if (!tor.Destroyed) Find.TickManager.DoSingleTick();
            }
            if (!tor.Destroyed) tor.Destroy();
            int roofsLeft = CellRect.CenteredOn(basePos, 6).Count(c => shotMap.roofGrid.RoofAt(c) == RoofDefOf.RoofConstructed);
            var stats = placed.Select(p => new
            {
                material = p.Name,
                maxHp = p.MaxHp,
                destroyed = p.Thing.Destroyed,
                hpLeft = p.Thing.Destroyed ? 0 : p.Thing.HitPoints,
                damageDealt = p.Thing.Destroyed ? p.MaxHp : p.MaxHp - p.Thing.HitPoints,
            }).ToList();
            calResults.Add(new { label, kind = kind.ToString(), tier, roofsTorn = roofs0 - roofsLeft, roofs0, materials = stats });
            Log.Message($"[Tornado cal] {label}: roofs {roofs0 - roofsLeft}/{roofs0} | " +
                string.Join(", ", stats.Select(s => $"{s.material}={(s.destroyed ? "DESTROYED" : $"{s.hpLeft}/{s.maxHp}")}")));
        }
        Directory.CreateDirectory(".local/11g-typhoon");
        File.WriteAllText(".local/11g-typhoon/tornado-wall-calibration.json",
            JsonSerializer.Serialize(calResults, new JsonSerializerOptions { WriteIndented = true }));

        // ---- 3. Map-size damage comparison on a normal map (owner: 250x250, an average colony of six) ----
        // Every trial is paired with a no-tornado control to confirm zero false hits from roof collapse or leftover state.
        var allArms = new List<object>();
        (int Size, TornadoKind Kind, float Strength, bool Granite, int Trials)[] arms =
        [
            // A typical core, then about the strongest a colony sees.
            (250, TornadoKind.Typhoon, .5f, false, 30),
            (250, TornadoKind.Typhoon, .76f, false, 30),
            (250, TornadoKind.Typhoon, .76f, true, 10),
        ];
        ThingDef granite = ThingDef.Named("BlocksGranite");
        Map? currentMap = shotMap;
        int currentSize = 250;
        foreach (var (size, kind, strength, useGranite, trials) in arms)
        {
            int tier = kind == TornadoKind.Typhoon ? TornadoProfile.TyphoonTier(strength) : 3;
            if (currentSize != size)
            {
                Map nextMap = Land(size == 75 ? flat75 : flat, size);
                if (currentMap != null) AbandonSafely(currentMap, nextMap);
                currentMap = nextMap;
                currentSize = size;
            }
            Map map = currentMap!;
            // The owner's average colony of six (docs/DEVELOPMENT.md#standard-colony). Sizes are floor space, walls are shared.
            // 0-6 bedrooms (one spare), 7 dining, recreation and research, 8 workshop, 9 storeroom.
            IntVec3 corner = map.Center - new IntVec3(16, 0, 7);
            var plan = Enumerable.Range(0, 5).Select(n => new CellRect(corner.x + n * 5, corner.z + 9, 6, 6))
                .Concat(Enumerable.Range(0, 2).Select(n => new CellRect(corner.x + 27, corner.z + n * 5, 6, 6)))
                .Concat(Enumerable.Range(0, 3).Select(n => new CellRect(corner.x + n * 9, corner.z, 10, 10))).ToList();
            ThingDef stuff = useGranite ? granite : ThingDefOf.WoodLog;

            List<Building> Build()
            {
                var built = new List<Building>();
                var area = new CellRect(corner.x - 2, corner.z - 2, 37, 19);
                // Clear roofs before removing walls so room-center roof cells are never queued in roofCollapseBuffer.
                foreach (IntVec3 c in area)
                    if (c.InBounds(map)) map.roofGrid.SetRoof(c, null);
                map.roofCollapseBuffer.Clear();
                foreach (IntVec3 c in area)
                {
                    if (!c.InBounds(map)) continue;
                    foreach (Thing t in c.GetThingList(map).Where(t => t is not Pawn && t.def.destroyable).ToList()) t.Destroy();
                    map.terrainGrid.SetTerrain(c, TerrainDefOf.Concrete);
                }
                map.roofCollapseBuffer.Clear();
                foreach (IntVec3 c in plan.SelectMany(room => room.EdgeCells).Distinct())
                    built.Add((Building)GenSpawn.Spawn(Own(ThingDefOf.Wall, stuff), c, map));
                foreach (IntVec3 c in plan.SelectMany(room => room.Cells).Distinct())
                    map.roofGrid.SetRoof(c, RoofDefOf.RoofConstructed);
                return built;
            }

            (double Lost, int Gone, int Torn, int Hurt, int Dead, int Bursts) RunOnce(int trial, bool spawnTornado)
            {
                var built = Build();
                double hp = built.Sum(b => b.MaxHitPoints);
                int roofs0 = map.AllCells.Count(c => map.roofGrid.RoofAt(c) == RoofDefOf.RoofConstructed);
                // One each in three bedrooms and the three large rooms, with no work so nobody repairs walls.
                var crew = new[] { 0, 2, 5, 7, 8, 9 }.Select(room => (Pawn)GenSpawn.Spawn(PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer),
                    plan[room].CenterCell, map)).ToList();
                foreach (Pawn p in crew)
                    foreach (WorkTypeDef work in DefDatabase<WorkTypeDef>.AllDefs)
                        if (!p.WorkTypeIsDisabled(work)) p.workSettings.SetPriority(work, 0);
                var seenIds = new HashSet<int>();
                if (kind == TornadoKind.Typhoon)
                {
                    ScheduledWeather.TyphoonTrial = true;
                    TyphoonTornado.TrialEnabled = spawnTornado;
                    long epStart = GenTicks.TicksAbs - 5 * Hour + 10 + trial * 13;
                    HoldCore(map, epStart, epStart + 10 * Hour, stage: 1, stageCount: 4, strength: strength);
                    Run(5 * Hour + 150, () =>
                    {
                        foreach (var t in Ours(map)) seenIds.Add(t.thingIDNumber);
                    });
                }
                else
                {
                    ScheduledWeather.ExtendedTrial = true;
                    TyphoonTornado.TrialEnabled = false;
                    long sqStart = GenTicks.TicksAbs + 2;
                    HoldSquall(map, sqStart, sqStart + 5 * Hour);
                    Run(3);
                    Tornado? tor = null;
                    if (spawnTornado)
                    {
                        tor = TyphoonTornado.TrySpawn(map, 500 + size * 10 + (int)kind * 100 + trial, kind, tier, null);
                        ctx.Require(tor != null, $"No room to spawn {kind} on {size}x{size}");
                        seenIds.Add(tor!.thingIDNumber);
                    }
                    Run(9000);
                    if (tor != null && !tor.Destroyed) tor.Destroy();
                }
                ScheduledWeather.PlanOverride = (_, _) => null;
                TyphoonTornado.TrialEnabled = false;
                foreach (var t in Ours(map)) t.Destroy();
                double lost = built.Sum(b => b.Destroyed ? b.MaxHitPoints : b.MaxHitPoints - b.HitPoints);
                int gone = built.Count(b => b.Destroyed), torn = roofs0 - map.AllCells.Count(c => map.roofGrid.RoofAt(c) == RoofDefOf.RoofConstructed);
                int hurt = crew.Count(p => p.Dead || p.health.hediffSet.hediffs.Any(h => h is Hediff_Injury && !h.IsPermanent())), dead = crew.Count(p => p.Dead);
                foreach (Pawn p in crew) if (!p.Destroyed) p.Destroy();
                foreach (Thing corpse in map.listerThings.ThingsInGroup(ThingRequestGroup.Corpse).ToList()) corpse.Destroy();
                _ = hp;
                return (lost, gone, torn, hurt, dead, seenIds.Count);
            }

            var rows = new List<object>();
            double worst = 0, total = 0;
            int hit = 0, people = 0, deaths = 0, totalBursts = 0, maxBursts = 0, armControlFailures = 0;
            for (int trial = 0; trial < trials; trial++)
            {
                var ctrl = RunOnce(trial, spawnTornado: false);
                if (ctrl.Lost > 0 || ctrl.Torn > 0 || ctrl.Hurt > 0 || ctrl.Dead > 0)
                {
                    armControlFailures++;
                    Log.Message($"[Tornado 11g-3 CTRL] {size}x{size} {kind} {(useGranite ? "granite" : "wood")} trial {trial}: lost={ctrl.Lost:F1}, gone={ctrl.Gone}, torn={ctrl.Torn}, hurt={ctrl.Hurt}, dead={ctrl.Dead}");
                }
                var res = RunOnce(trial, spawnTornado: true);
                var refBuilt = Build();
                double hp = refBuilt.Sum(b => b.MaxHitPoints);
                double lossPct = hp > 0 ? res.Lost / hp : 0;
                rows.Add(new
                {
                    trial, bursts = res.Bursts, walls = refBuilt.Count, hp,
                    lost = res.Lost, lossPct, gone = res.Gone, torn = res.Torn, hurt = res.Hurt, dead = res.Dead,
                    controlLost = ctrl.Lost, controlGone = ctrl.Gone, controlTorn = ctrl.Torn, controlHurt = ctrl.Hurt, controlDead = ctrl.Dead,
                });
                total += lossPct; worst = Math.Max(worst, lossPct); people += res.Hurt; deaths += res.Dead;
                totalBursts += res.Bursts; maxBursts = Math.Max(maxBursts, res.Bursts);
                if (res.Torn > 0) hit++; // Lightning never tears roofs.
            }
            string matName = useGranite ? "granite" : "wood";
            allArms.Add(new
            {
                size, kind = kind.ToString(), strength, tier, material = matName, trials,
                hit, meanLossPct = total / trials, worstLossPct = worst,
                meanBursts = (double)totalBursts / trials, maxBursts, totalBursts,
                controlFailures = armControlFailures, hurt = people, ofColonists = trials * 6, deaths, rows,
            });
            Log.Message($"[Tornado 11g-3] {size}x{size} {kind} s{strength} T{tier} {matName} ({trials}): {hit}/{trials} hit, meanBursts {(double)totalBursts / trials:F2} (max {maxBursts}), " +
                $"mean {total / trials:P1}, worst {worst:P1}, hurt {people}/{trials * 6}, dead {deaths}, controlFail {armControlFailures}");
        }
        if (currentMap != null) AbandonSafely(currentMap, MapAt(Coast));
        ScheduledWeather.PlanOverride = null;
        TyphoonTornado.TrialEnabled = false;
        File.WriteAllText(".local/11g-typhoon/tornado-11g3.json", JsonSerializer.Serialize(allArms, new JsonSerializerOptions { WriteIndented = true }));
        Log.Message($"[Tornado 11g-3] wrote .local/11g-typhoon/tornado-11g3.json in {clock.Elapsed.TotalSeconds:F0}s");
    }
}
