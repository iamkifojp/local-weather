using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using HarmonyLib;
using LocalWeatherReleaseChecks;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>Task 11c: the regional calendar on loaded maps at sites 1 and 8 of the 11a-3 development world.</summary>
[PickleSteps]
public static partial class StormScheduleSteps
{
    private delegate void Hook(Map map, int rainAllowedAgain, ref int duration);

    private const string HarmonyId = "iamkifojp.planetsmithlocalweather.tests.schedule";
    private const string RuntimeId = "iamkifojp.planetsmithlocalweather";
    private static readonly AccessTools.FieldRef<WeatherDecider, int> Duration =
        AccessTools.FieldRefAccess<WeatherDecider, int>("curWeatherDuration");
    private static readonly AccessTools.FieldRef<WeatherDecider, int> RainLock =
        AccessTools.FieldRefAccess<WeatherDecider, int>("ticksWhenRainAllowedAgain");
    private static readonly AccessTools.FieldRef<FireWatcher, float> FireDanger =
        AccessTools.FieldRefAccess<FireWatcher, float>("fireDanger");
    private static readonly MethodInfo DeciderTick = AccessTools.DeclaredMethod(typeof(WeatherDecider), "WeatherDeciderTick");
    private static readonly MethodInfo HookMethod = AccessTools.DeclaredMethod(typeof(StormStagePatch), "BeforeDecision");

    private static int home, near, across, sheltered, coldCoast;
    private static string? calendar, climates;
    private static StormSegment storm;
    private static long stormEnd;
    private static float coldFactor = 1f;
    private static bool reversed;

    private static int GameOffset => GenTicks.TicksAbs - GenTicks.TicksGame;
    private static Map MapAt(int tile) => Find.Maps.Single(m => m.Tile.tileId == tile);
    private static WeatherDef Def(string name) => DefDatabase<WeatherDef>.GetNamed(name);
    private static bool SkipStoryteller() => false;
    private static void ScaleColdSnap(ref float __result) => __result *= coldFactor;

    [AfterScenario("@storm-schedule")]
    public static void Restore()
    {
        ScheduledWeather.ExtendedTrial = false;
        ScheduledWeather.TrialEnabled = false;
        ScheduledWeather.PlanOverride = null;
        coldFactor = 1f;
        Burning.Clear();
        Plans.Clear();
        new Harmony(HarmonyId).UnpatchAll(HarmonyId);
    }

    [Given("the storm schedule colonies are ready", TimeoutSeconds = 300)]
    public static async Task Prepare(PickleContext ctx)
    {
        StormFixtureBaseline.RequireValidatedProfileTag(ctx);
        ctx.Require(!ScheduledWeather.TrialEnabled && !ScheduledWeather.IsActive && StormStagePatch.IsActive,
            "The hook should be installed and dormant.");
        LocalWeatherMod.Settings.ApplyPreset(WeatherPreset.Balanced);
        LocalWeatherMod.Settings.RegionalWind = true;
        var sites = StormFixtureBaseline.DevSites.ToDictionary(s => s.Code, s => s.TileId);
        (home, sheltered, coldCoast) = (sites["1"], sites["8"], sites["3"]);
        await StormFixtureSteps.GenerateWorldAndStart(ctx, StormFixtureBaseline.DevWorldSeed,
            StormFixtureBaseline.DevWorldCoverage, home);

        if (!UnityData.IsInMainThread) await ctx.WaitFrames(1);
        // The nearest thunderstorm tiles in the home region and in a different one.
        PlanetLayer surface = Find.WorldGrid.Surface;
        ctx.Require(TileStormReader.TryRead(new PlanetTile(home), out _, out StormSite origin), "Home has no storm climate.");
        int region = Region(home);
        near = across = -1;
        double nearest = 0, other = 0;
        for (int i = 0; i < surface.TilesCount; i++)
        {
            PlanetTile tile = new(i);
            var ll = surface.LongLatOf(tile);
            double dot = origin.Dot(StormSite.At(ll.x, ll.y));
            if (i == home || dot < Math.Cos(6 * Math.PI / 180) || dot > Math.Cos(0.5 * Math.PI / 180) ||
                !TileFinder.IsValidTileForNewSettlement(tile) || !TileStormReader.TryRead(tile, out var inputs, out _) ||
                !(StormClimate.Chance(StormType.Thunder, inputs, 0, true) > 0))
                continue;
            if (Region(i) == region) { if (dot > nearest) (near, nearest) = (i, dot); }
            else if (dot > other) (across, other) = (i, dot);
        }
        ctx.Require(near >= 0 && across >= 0, "No neighbouring thunderstorm tiles.");
        Log.Message($"[Storm schedule] home={home} region={region} near={near} {Degrees(nearest):F2}° across={across} " +
            $"{Degrees(other):F2}° region={Region(across)} sheltered={sheltered}");
        // Alternate the order the colonies open, which is also the order the game ticks them.
        int[] order = reversed ? [near, across, coldCoast, sheltered, home] : [home, sheltered, coldCoast, across, near];
        reversed = !reversed;
        StormFixtureBaseline.OpenMaps(ctx, order
            .Select(t => new StormFixtureBaseline.SiteSpec(t.ToString(), t.ToString(), t)).ToArray());
        Log.Message($"[Storm schedule] map order {string.Join(", ", Find.Maps.Select(m => m.Tile.tileId))}");
        NoIncidents();
    }

    private static double Degrees(double dot) => Math.Acos(Math.Clamp(dot, -1, 1)) * 180 / Math.PI;

    private static int Region(int tile)
    {
        var ll = Find.WorldGrid.LongLatOf(new PlanetTile(tile));
        return StormSchedule.RegionAt(ll.x, ll.y);
    }

    // Incidents would add conditions of their own. Everything else on the maps ticks normally.
    private static void NoIncidents()
    {
        var target = AccessTools.DeclaredMethod(typeof(Storyteller), nameof(Storyteller.StorytellerTick));
        if (Harmony.GetPatchInfo(target)?.Owners.Contains(HarmonyId) != true)
            new Harmony(HarmonyId).Patch(target, prefix: new HarmonyMethod(typeof(StormScheduleSteps), nameof(SkipStoryteller)));
    }

    private static void SetAbs(long tick)
    {
        Find.TickManager.DebugSetTicksGame((int)(tick - GameOffset));
        Find.World.tileTemperatures.ClearCaches();
    }

    private static void Ordinary(Map map, string weather, int age = 0)
    {
        map.weatherManager.TransitionTo(Def(weather));
        map.weatherManager.curWeatherAge = age;
        Duration(map.weatherDecider) = 10_000_000;
    }

    // ---- Calendar parity ----

    private static (string Calendar, string Climates) Describe()
    {
        var text = new StringBuilder();
        long from = GameOffset + 10L * GenDate.TicksPerDay;
        foreach (var site in StormFixtureBaseline.DevSites.Reverse())
        {
            ScheduledWeather.TryPlan(new PlanetTile(site.TileId), from, from + 2L * GenDate.TicksPerYear, out var episodes);
            text.AppendLine($"{site.Code}:{episodes.Count}:{string.Join("+", episodes.GroupBy(e => e.Type).Select(g => $"{g.Count()} {g.Key}"))}:" + string.Join(",", episodes.Select(e => $"{e.Id:x}@{e.Start}-{e.End}")));
        }
        // Every land tile, at three points in the year.
        var rules = new StringBuilder();
        PlanetLayer surface = Find.WorldGrid.Surface;
        for (int i = 0; i < surface.TilesCount; i++)
        {
            if (!TileStormReader.TryRead(new PlanetTile(i), out var inputs, out _)) continue;
            rules.Append(i).Append(' ').Append((int)inputs.Supported);
            foreach (float phase in (ReadOnlySpan<float>)[-1, 0, 1])
            {
                StormClimate.TryClassify(inputs, StormClimate.SeasonalTemperature(inputs, phase), phase > 0, out var a, out var b);
                rules.Append(' ').Append((int)a).Append('/').Append((int)b);
            }
            rules.Append('\n');
        }
        return (text.ToString(), rules.ToString());
    }

    [Then("I record the storm calendar", TimeoutSeconds = 120)]
    public static void Record(PickleContext ctx)
    {
        (calendar, climates) = Describe();
        ctx.Assert(calendar.Contains("\n1:") && !calendar.Contains("\n1:0:") && !calendar.Contains("8:0:"), "Sites 1 and 8 need episodes.");
        foreach (string code in new[] { "3", "4a", "4b", "5", "6" })
            ctx.Assert(calendar.Contains($"{code}:0:"), $"Site {code} has episodes outside its climate.");
        Log.Message("[Storm schedule] calendar " + string.Join(" ", calendar.Split('\n').Select(l => l.Length > 40 ? l[..40] : l)));
    }

    [Then("the storm calendar is unchanged after loading", TimeoutSeconds = 120)]
    public static void Compare(PickleContext ctx)
    {
        var (calendarNow, climatesNow) = Describe();
        ctx.Require(calendar != null && climates != null, "Nothing recorded.");
        string[] a = climates!.Split('\n'), b = climatesNow.Split('\n');
        int changed = a.Length == b.Length ? a.Zip(b).Count(p => p.First != p.Second) : -1;
        Log.Message($"[Storm schedule] reload: {a.Length - 1} land tiles, {changed} changed, calendar same={calendar == calendarNow}");
        ctx.Assert(changed == 0, $"{changed} tiles changed climate. First: " +
            string.Join(" -> ", a.Zip(b).Where(p => p.First != p.Second).Take(1).Select(p => $"{p.First} | {p.Second}")));
        ctx.Assert(calendar == calendarNow, "The calendar changed after loading.");
    }

    // ---- Two maps on the real calendar ----

    // The first storm from day 10 that all three colonies share and no other episode interrupts.
    private static void FindStorm(PickleContext ctx)
    {
        long from = GameOffset + 10L * GenDate.TicksPerDay;
        ctx.Require(ScheduledWeather.TryPlan(new PlanetTile(home), from, from + GenDate.TicksPerYear, out var episodes), "No plan.");
        foreach (var e in episodes)
        {
            if (e.Type != StormType.Thunder) continue;
            long clear = e.Start + e.Stages[0].Ticks;
            if (!new[] { home, near, across }.All(t =>
                ScheduledWeather.SegmentAt(new PlanetTile(t), e.Start) is { } s && s.Episode == e.Id && s.Start == e.Start && s.End == clear &&
                ScheduledWeather.SegmentAt(new PlanetTile(t), clear) is { } c && c.Episode == e.Id && c.End == e.End &&
                ScheduledWeather.SegmentAt(new PlanetTile(t), e.Start - 1) == null &&
                ScheduledWeather.SegmentAt(new PlanetTile(t), e.End) == null)) continue;
            storm = ScheduledWeather.SegmentAt(new PlanetTile(home), e.Start)!.Value;
            stormEnd = e.End;
            Log.Message($"[Storm schedule] shared storm {e.Id:x} day {(e.Start - GameOffset) / 60000f:F2} thunder {storm.End - storm.Start} clear {e.End - storm.End}");
            return;
        }
        ctx.Require(false, "No storm is shared by the three colonies.");
    }

    private static void CheckStage(PickleContext ctx, Map map, string weather, long start, long end)
    {
        var manager = map.weatherManager;
        long now = GenTicks.TicksAbs;
        ctx.Assert(manager.curWeather.defName == weather && manager.curWeatherAge == now - start &&
            Duration(map.weatherDecider) - manager.curWeatherAge + 1 == end - now,
            $"Tile {map.Tile.tileId} at {now}: {manager.curWeather.defName} age {manager.curWeatherAge}/{Duration(map.weatherDecider)}, expected {weather} {start}–{end}");
    }

    [When("a regional thunderstorm starts over neighbouring colonies", TimeoutSeconds = 120)]
    public static void StartStorm(PickleContext ctx)
    {
        FindStorm(ctx);
        Map[] maps = [MapAt(across), MapAt(home), MapAt(near)];
        SetAbs(storm.Start - 5);
        Ordinary(maps[0], "Clear");
        Ordinary(maps[1], "FoggyRain", 1000);
        Ordinary(maps[2], "Fog", 9000);
        ScheduledWeather.TrialEnabled = true;
        for (long t = storm.Start - 4; t < storm.Start; t++)
        {
            Find.TickManager.DoSingleTick();
            ctx.Assert(maps.All(m => m.weatherManager.curWeather.defName != "RainyThunderstorm"), "Early start.");
        }
        float before = maps[1].weatherManager.RainRate;
        Find.TickManager.DoSingleTick();
        Log.Message($"[Storm schedule] start {GenTicks.TicksAbs}, slip {GenTicks.TicksAbs - storm.Start}; interrupting a blend at age 1000 moves rain {before:F2} -> {maps[1].weatherManager.RainRate:F2}");
        foreach (Map map in maps) CheckStage(ctx, map, "RainyThunderstorm", storm.Start, storm.End);
        ctx.Assert(MapAt(coldCoast).weatherManager.curWeather.defName != "RainyThunderstorm", "The storm left its region.");
        while (GenTicks.TicksAbs < storm.Start + 2000) Find.TickManager.DoSingleTick();
        foreach (Map map in maps) CheckStage(ctx, map, "RainyThunderstorm", storm.Start, storm.End);

        // A colony that did not exist when the storm began works out the same storm and joins the remainder.
        var centre = Find.WorldGrid.LongLatOf(new PlanetTile(home));
        StormSite origin = StormSite.At(centre.x, centre.y);
        int landing = Enumerable.Range(0, Find.WorldGrid.Surface.TilesCount).First(i =>
        {
            var ll = Find.WorldGrid.LongLatOf(new PlanetTile(i));
            return origin.Dot(StormSite.At(ll.x, ll.y)) > Math.Cos(4 * Math.PI / 180) && Current.Game.FindMap(new PlanetTile(i)) == null &&
                Find.WorldGrid[new PlanetTile(i)].hilliness == Hilliness.Flat && TileFinder.IsValidTileForNewSettlement(new PlanetTile(i)) &&
                ScheduledWeather.SegmentAt(new PlanetTile(i), GenTicks.TicksAbs) is { } s && s.Episode == storm.Episode && s.End == storm.End;
        });
        StormFixtureBaseline.OpenMaps(ctx, [new(landing.ToString(), "landing", landing)]);
        Find.TickManager.DoSingleTick();
        Log.Message($"[Storm schedule] landed on {landing} mid-storm at {GenTicks.TicksAbs}, {storm.End - GenTicks.TicksAbs} ticks left");
        Map landed = MapAt(landing);
        ctx.Assert(landed.weatherManager.curWeather.defName == "RainyThunderstorm" &&
            Duration(landed.weatherDecider) - landed.weatherManager.curWeatherAge + 1 == storm.End - GenTicks.TicksAbs, "The new colony did not join the storm.");
    }

    [Then("the colonies finish the same thunderstorm on time", TimeoutSeconds = 180)]
    public static void FinishStorm(PickleContext ctx)
    {
        NoIncidents();
        Map[] maps = [MapAt(home), MapAt(near), MapAt(across)];
        // Lightning can start a real large fire, and the game then shortens dry weather. Record it, then hold it at
        // zero so this step tests the calendar's timing. The fire rule has its own step.
        var fires = new List<string>();
        var burning = new HashSet<Map>();
        var worst = new Dictionary<Map, float>();
        void Step()
        {
            Find.TickManager.DoSingleTick();
            foreach (Map map in maps)
            {
                float danger = FireDanger(map.fireWatcher);
                worst[map] = Math.Max(worst.GetValueOrDefault(map), danger);
                if (danger > 90 && burning.Add(map)) fires.Add($"{map.Tile.tileId}@{GenTicks.TicksAbs}:{danger:F0}");
                FireDanger(map.fireWatcher) = 0;
            }
        }
        ctx.Require(GenTicks.TicksAbs > storm.Start && GenTicks.TicksAbs < storm.End, "The reload left the storm.");
        foreach (Map map in maps) CheckStage(ctx, map, "RainyThunderstorm", storm.Start, storm.End);
        while (GenTicks.TicksAbs < storm.End - 1) Step();
        foreach (Map map in maps) CheckStage(ctx, map, "RainyThunderstorm", storm.Start, storm.End);
        Step();
        foreach (Map map in maps) CheckStage(ctx, map, "Clear", storm.End, stormEnd);
        while (GenTicks.TicksAbs < stormEnd - 1) Step();
        foreach (Map map in maps) CheckStage(ctx, map, "Clear", storm.End, stormEnd);
        Step();
        ctx.Assert(maps.All(m => m.weatherManager.curWeatherAge == 0 && ScheduledWeather.Current(m) == null),
            "The game did not take over when the episode ended.");
        Log.Message($"[Storm schedule] finished at {GenTicks.TicksAbs}, slip {GenTicks.TicksAbs - stormEnd}, next: " +
            string.Join(", ", maps.Select(m => m.weatherManager.curWeather.defName)) +
            $"; large fires from lightning: {(fires.Count == 0 ? "none" : string.Join(", ", fires))}; worst danger " +
            string.Join(", ", worst.Select(p => $"{p.Key.Tile.tileId}:{p.Value:F0}")));
    }

    [Then("a settled spell holds at the sheltered site", TimeoutSeconds = 120)]
    public static void Settled(PickleContext ctx)
    {
        Map map = MapAt(sheltered);
        long from = GenTicks.TicksAbs + 1000;
        ctx.Require(ScheduledWeather.TryPlan(map.Tile, from, from + GenDate.TicksPerYear, out var episodes), "No plan.");
        var e = episodes.First(x => x.Start > from && ScheduledWeather.SegmentAt(map.Tile, x.Start - 1) == null);
        var s = ScheduledWeather.SegmentAt(map.Tile, e.Start)!.Value;
        SetAbs(e.Start - 2);
        Ordinary(map, "Rain");
        Find.TickManager.DoSingleTick();
        ctx.Assert(map.weatherManager.curWeather.defName == "Rain", "Early start.");
        Find.TickManager.DoSingleTick();
        CheckStage(ctx, map, "Clear", s.Start, s.End);
        Log.Message($"[Storm schedule] settled spell {(s.End - s.Start) / 60000f:F2} days from {s.Start}");
        // Skip most of the spell. The clock jump must not count as a new start.
        long left = s.End - 300;
        map.weatherManager.curWeatherAge += (int)(left - GenTicks.TicksAbs);
        SetAbs(left);
        while (GenTicks.TicksAbs < s.End - 1) Find.TickManager.DoSingleTick();
        CheckStage(ctx, map, "Clear", s.Start, s.End);
        Find.TickManager.DoSingleTick();
        ctx.Assert(map.weatherManager.curWeatherAge == 0 || ScheduledWeather.Current(map) != null, "The spell ran over.");
    }

    // ---- Gray Pall ----

    [When("Gray Pall covers one colony before a regional thunderstorm", TimeoutSeconds = 120)]
    public static void PallBefore(PickleContext ctx)
    {
        FindStorm(ctx);
        Map blocked = MapAt(home), free = MapAt(near);
        SetAbs(storm.Start - 20);
        Ordinary(blocked, "Clear");
        Ordinary(free, "Clear");
        ScheduledWeather.TrialEnabled = true;
        blocked.gameConditionManager.RegisterCondition(GameConditionMaker.MakeConditionPermanent(DefDatabase<GameConditionDef>.GetNamed("GrayPall")));
        while (GenTicks.TicksAbs < storm.Start + 1000) Find.TickManager.DoSingleTick();
        ctx.Assert(blocked.weatherManager.curWeather.defName == "GrayPall", "Gray Pall lost priority.");
        CheckStage(ctx, free, "RainyThunderstorm", storm.Start, storm.End);
    }

    [Then("only the remaining thunderstorm returns when Gray Pall ends", TimeoutSeconds = 120)]
    public static void PallAfter(PickleContext ctx)
    {
        NoIncidents();
        Map blocked = MapAt(home), free = MapAt(near);
        for (int i = 0; i < 500; i++) Find.TickManager.DoSingleTick();
        ctx.Assert(blocked.weatherManager.curWeather.defName == "GrayPall", "The reload released the colony early.");
        blocked.gameConditionManager.ActiveConditions.Single(c => c.def.defName == "GrayPall").End();
        Find.TickManager.DoSingleTick();
        long joined = GenTicks.TicksAbs;
        CheckStage(ctx, blocked, "RainyThunderstorm", joined, storm.End);
        CheckStage(ctx, free, "RainyThunderstorm", storm.Start, storm.End);
        // A third colony loses the storm partway through and stays covered until the episode is over.
        Map late = MapAt(across);
        CheckStage(ctx, late, "RainyThunderstorm", storm.Start, storm.End);
        late.gameConditionManager.RegisterCondition(GameConditionMaker.MakeConditionPermanent(DefDatabase<GameConditionDef>.GetNamed("GrayPall")));
        while (GenTicks.TicksAbs < storm.End) Find.TickManager.DoSingleTick();
        ctx.Assert(late.weatherManager.curWeather.defName == "GrayPall", "Gray Pall did not take over mid-storm.");
        CheckStage(ctx, blocked, "Clear", storm.End, stormEnd);
        CheckStage(ctx, free, "Clear", storm.End, stormEnd);
        while (GenTicks.TicksAbs < stormEnd + 10) Find.TickManager.DoSingleTick();
        ctx.Assert(late.weatherManager.curWeather.defName == "GrayPall", "Gray Pall lost control before it ended.");
        // The game picks new weather the moment Gray Pall ends. The calendar must not add a change of its own.
        late.gameConditionManager.ActiveConditions.Single(c => c.def.defName == "GrayPall").End();
        for (int i = 0; i < 10; i++) Find.TickManager.DoSingleTick();
        ctx.Assert(late.weatherManager.curWeatherAge == 10 && ScheduledWeather.Current(late) == null, "A finished storm was replayed.");
        Log.Message($"[Storm schedule] Gray Pall released at {joined}, {storm.End - joined} ticks joined, both cleared at {storm.End}");
    }

    // ---- Protections, with a staged wet or dry stage. Mechanics only, not evidence of any climate. ----

    private static (Map Map, long Start, long End) Stage(int tile, StormWeather weather, int ticks, string ordinary, int lead = 2)
    {
        Map map = MapAt(tile);
        ScheduledWeather.TrialEnabled = true;
        long start = GenTicks.TicksAbs + lead + 1, end = start + ticks;
        ScheduledWeather.PlanOverride = (t, now) => t.tileId == tile && now >= start && now < end
            ? new StormSegment((ulong)start, 0, weather, start, end) : null;
        FireDanger(map.fireWatcher) = 0;
        RainLock(map.weatherDecider) = 0;
        Ordinary(map, ordinary);
        for (int i = 0; i < lead; i++) Find.TickManager.DoSingleTick();
        return (map, start, end);
    }

    private static void Run(int ticks, Action? each = null)
    {
        for (int i = 0; i < ticks; i++) { each?.Invoke(); Find.TickManager.DoSingleTick(); }
    }

    private static void WarmStart() => SetAbs(GameOffset + 40L * GenDate.TicksPerDay + GenTicks.TicksAbs % 1000);

    [Then("overlapping protections release a stage only when the last one ends", TimeoutSeconds = 120)]
    public static void Overlap(PickleContext ctx)
    {
        WarmStart();
        var (map, start, end) = Stage(sheltered, StormWeather.Rain, 400, "Clear");
        var dry = new GameCondition { def = new GameConditionDef { defName = "LocalWeatherTest_Dry", label = "test", preventRain = true, displayOnUI = false }, Permanent = true };
        map.gameConditionManager.RegisterCondition(dry);
        RainLock(map.weatherDecider) = GenTicks.TicksGame + 60;
        Run(40);
        ctx.Assert(map.weatherManager.curWeather.defName == "Clear", "A protected stage started.");
        Run(40);
        ctx.Assert(map.weatherManager.curWeather.defName == "Clear", "Ending one of two protections released the stage.");
        map.gameConditionManager.OnConditionEnd(dry);
        Run(1);
        CheckStage(ctx, map, "Rain", GenTicks.TicksAbs, end);
        Run((int)(end - GenTicks.TicksAbs) - 1);
        ctx.Assert(map.weatherManager.curWeather.defName == "Rain", "The remainder ended early.");
        Run(1);
        ctx.Assert(map.weatherManager.curWeatherAge == 0, "The remainder ran over.");

        // Forced weather mid-stage, outlasting the stage. Nothing is owed afterwards.
        (map, start, end) = Stage(sheltered, StormWeather.Rain, 6000, "Clear");
        Run(10);
        CheckStage(ctx, map, "Rain", start, end);
        var forced = new GameCondition_ForceWeather { def = new GameConditionDef { defName = "LocalWeatherTest_Forced", label = "test", displayOnUI = false }, weather = Def("Fog"), Permanent = true };
        map.gameConditionManager.RegisterCondition(forced);
        Run(6100);
        ctx.Assert(map.weatherManager.curWeather.defName == "Fog", "Forced weather did not take over.");
        int age = map.weatherManager.curWeatherAge;
        Duration(map.weatherDecider) = 10_000_000;
        map.gameConditionManager.ActiveConditions.Remove(forced);
        Run(5);
        ctx.Assert(map.weatherManager.curWeather.defName == "Fog" && map.weatherManager.curWeatherAge == age + 5, "A finished stage was replayed.");
        Log.Message("[Storm schedule] overlapping and forced protections passed");
    }

    [Then("large fires accept rain once and hold back dry stages", TimeoutSeconds = 120)]
    public static void Fires(PickleContext ctx)
    {
        var (map, start, end) = Stage(sheltered, StormWeather.Rain, 800, "Clear");
        void Burn() => FireDanger(map.fireWatcher) = 200;
        Run(1, Burn);
        CheckStage(ctx, map, "Rain", start, end);
        int cut = 0, returns = 0;
        bool was = true;
        for (int i = 1; i < 500; i++)
        {
            Run(1, Burn);
            // Keep the game's replacement recognisable and long-lived.
            if (cut == 0 && map.weatherManager.curWeatherAge == 0) { cut = i; Ordinary(map, "Fog"); was = false; }
            bool raining = map.weatherManager.curWeather.defName == "Rain";
            if (cut > 0 && raining && !was) returns++;
            was = raining;
        }
        ctx.Assert(cut == 200 && returns == 0, $"Vanilla cut at {cut}, forced back {returns} times.");
        // The fire wavers around the limit. The stage had its turn, so it must not come back.
        for (int i = 0; i < 6; i++)
        {
            FireDanger(map.fireWatcher) = 0;
            Run(10);
            ctx.Assert(map.weatherManager.curWeather.defName == "Fog", "The end of a fire brought a finished stage back.");
            Run(10, Burn);
        }

        (map, start, end) = Stage(sheltered, StormWeather.Rain, 300, "FoggyRain");
        Run(50, Burn);
        ctx.Assert(map.weatherManager.curWeather.defName == "FoggyRain" && Duration(map.weatherDecider) == 10_000_000, "Existing rain was replaced or extended.");

        (map, start, end) = Stage(sheltered, StormWeather.Clear, 300, "Fog");
        Run(50, Burn);
        ctx.Assert(map.weatherManager.curWeather.defName == "Fog", "A dry stage started during a fire.");
        FireDanger(map.fireWatcher) = 0;
        Run(1);
        CheckStage(ctx, map, "Clear", GenTicks.TicksAbs, end);
        Ordinary(map, "Fog");
        for (int i = 0; i < 3; i++) { Run(10, Burn); FireDanger(map.fireWatcher) = 0; Run(10); }
        ctx.Assert(map.weatherManager.curWeather.defName == "Fog", "A dry stage was released twice.");
        Log.Message($"[Storm schedule] fire: rain accepted, cut at {cut} of 800, returns {returns}, dry stage waited");
    }

    /// <summary>Gives rain and clear weather no odds, without using the game's own rain ban.</summary>
    private sealed class NoOdds : GameCondition
    {
        public override float WeatherCommonalityFactor(WeatherDef weather, Map map) => weather.defName is "Rain" or "Clear" ? 0 : 1;
    }

    [Then("weather without odds waits and joins once", TimeoutSeconds = 120)]
    public static void ZeroOdds(PickleContext ctx)
    {
        WarmStart();
        static NoOdds Block(Map map)
        {
            var none = new NoOdds { def = new GameConditionDef { defName = "LocalWeatherTest_NoOdds", label = "test", displayOnUI = false }, Permanent = true };
            map.gameConditionManager.RegisterCondition(none);
            return none;
        }
        const int untouched = 10_000_000;

        // Held from the start, then joined on the first tick it is allowed.
        ScheduledWeather.TrialEnabled = true;
        var (map, start, end) = Stage(sheltered, StormWeather.Rain, 400, "Fog");
        NoOdds block = Block(map);
        Run(100);
        ctx.Assert(map.weatherManager.curWeather.defName == "Fog", "A stage started without odds.");
        map.gameConditionManager.OnConditionEnd(block);
        Run(1);
        CheckStage(ctx, map, "Rain", GenTicks.TicksAbs, end);
        // Losing its odds later neither stops nor repeats it.
        block = Block(map);
        Run((int)(end - GenTicks.TicksAbs) - 1);
        ctx.Assert(map.weatherManager.curWeather.defName == "Rain" && map.weatherManager.curWeatherAge > 0, "A running stage ended early.");
        Run(1);
        ctx.Assert(map.weatherManager.curWeatherAge == 0, "The remainder ran over.");
        map.gameConditionManager.OnConditionEnd(block);

        // The planned weather is already here. Without odds it is not extended. With odds it continues, although the
        // game would not draw the same weather twice.
        (map, start, end) = Stage(sheltered, StormWeather.Rain, 400, "Rain");
        block = Block(map);
        Run(100);
        ctx.Assert(Duration(map.weatherDecider) == untouched, "Rain without odds was made part of the stage.");
        int age = map.weatherManager.curWeatherAge;
        map.gameConditionManager.OnConditionEnd(block);
        Run(1);
        ctx.Assert(map.weatherManager.curWeatherAge == age + 1 && Duration(map.weatherDecider) - age == end - GenTicks.TicksAbs, "Rain did not continue into the stage.");
        (map, start, end) = Stage(sheltered, StormWeather.Rain, 400, "Rain");
        Run(1);
        ctx.Assert(Duration(map.weatherDecider) != untouched, "Matching rain was not continued at the start.");

        // Once a fire has cut the stage short, odds coming and going must not bring it back.
        (map, start, end) = Stage(sheltered, StormWeather.Clear, 800, "Fog");
        Run(1);
        CheckStage(ctx, map, "Clear", start, end);
        Run(250, () => FireDanger(map.fireWatcher) = 200);
        Ordinary(map, "Fog");
        for (int i = 0; i < 4; i++)
        {
            block = Block(map);
            Run(10, () => FireDanger(map.fireWatcher) = i % 2 * 200);
            map.gameConditionManager.OnConditionEnd(block);
            Run(10, () => FireDanger(map.fireWatcher) = 0);
        }
        ctx.Assert(map.weatherManager.curWeather.defName == "Fog", "A stage cut short came back.");

        // Cost while waiting for odds, the only time the live odds are read every tick.
        (map, start, end) = Stage(sheltered, StormWeather.Rain, 4000, "Fog");
        block = Block(map);
        Run(5);
        var hook = HookMethod.CreateDelegate<Hook>();
        int duration = untouched, from = GenTicks.TicksGame;
        long bytes = GC.GetAllocatedBytesForCurrentThread(), began = Stopwatch.GetTimestamp();
        for (int i = 1; i <= 2500; i++) { Find.TickManager.DebugSetTicksGame(from + i); hook(map, 0, ref duration); }
        double ns = Stopwatch.GetElapsedTime(began).TotalNanoseconds / 2500;
        Log.Message($"[Storm schedule] zero odds passed; waiting costs {ns:F0} ns and {(GC.GetAllocatedBytesForCurrentThread() - bytes) / 2500.0:F0} bytes per map tick");
        map.gameConditionManager.OnConditionEnd(block);
        ctx.Assert(duration == untouched, "A waiting stage changed the duration.");
    }

    // ---- Fire histories, each run with and without a save in the middle ----

    private static readonly Dictionary<int, float> Burning = [];
    private static readonly Dictionary<int, StormSegment> Plans = [];
    private static Game? firstGame;

    private static void HoldFire(Map ___map, ref float ___fireDanger)
    {
        if (Burning.TryGetValue(___map.Tile.tileId, out float danger)) ___fireDanger = danger;
    }

    private static void SetFire(int tile, float danger)
    {
        Burning[tile] = danger;
        FireDanger(MapAt(tile).fireWatcher) = danger;
    }

    [When("large fires meet stages with different histories", TimeoutSeconds = 120)]
    public static void FireHistories(PickleContext ctx)
    {
        firstGame = Current.Game;
        // The save does not keep fire danger, so the test supplies it whenever the game measures it again.
        new Harmony(HarmonyId).Patch(AccessTools.DeclaredMethod(typeof(FireWatcher), "UpdateObservations"),
            postfix: new HarmonyMethod(typeof(StormScheduleSteps), nameof(HoldFire)));
        WarmStart();
        Plans.Clear();
        Burning.Clear();
        long start = GenTicks.TicksAbs + 6, end = start + 4000;
        void Plan(int tile, StormWeather weather, string before, float danger)
        {
            Plans[tile] = new((ulong)start, 0, weather, start, end);
            RainLock(MapAt(tile).weatherDecider) = 0;
            Ordinary(MapAt(tile), before);
            SetFire(tile, danger);
        }
        Plan(sheltered, StormWeather.Clear, "Fog", 0);    // dry, cut short by a fire
        Plan(coldCoast, StormWeather.Rain, "Fog", 0);     // wet, cut short by a fire
        Plan(home, StormWeather.Clear, "Fog", 200);       // dry, never began
        Plan(across, StormWeather.Rain, "FoggyRain", 200); // wet, existing rain came first
        Plan(near, StormWeather.Clear, "Fog", 200);       // dry, never began, but the game changed the weather meanwhile
        ScheduledWeather.PlanOverride = (t, now) => Plans.TryGetValue(t.tileId, out var s) && now >= s.Start && now < s.End ? s : null;
        ScheduledWeather.TrialEnabled = true;
        Run(106);
        ctx.Require(MapAt(coldCoast).mapTemperature.OutdoorTemp > 1, "Too cold for the rain history.");
        CheckStage(ctx, MapAt(sheltered), "Clear", start, end);
        CheckStage(ctx, MapAt(coldCoast), "Rain", start, end);
        SetFire(sheltered, 200);
        SetFire(coldCoast, 200);
        var cut = new HashSet<int>();
        while (GenTicks.TicksAbs < start + 1300)
        {
            Find.TickManager.DoSingleTick();
            foreach (int tile in new[] { sheltered, coldCoast })
                if (MapAt(tile).weatherManager.curWeatherAge == 0 && cut.Add(tile)) Ordinary(MapAt(tile), "Fog");
            if (GenTicks.TicksAbs == start + 600) Ordinary(MapAt(near), "FoggyRain");
        }
        ctx.Assert(cut.Count == 2, "The game did not cut both stages short.");
        ctx.Assert(MapAt(home).weatherManager.curWeather.defName == "Fog" && MapAt(across).weatherManager.curWeather.defName == "FoggyRain", "A fire did not hold its stage back.");
    }

    [Then("each stage returns only if it is still owed", TimeoutSeconds = 120)]
    public static void FireHistoriesEnd(PickleContext ctx)
    {
        NoIncidents();
        bool loaded = Current.Game != firstGame;
        Run(20);
        foreach (int tile in Plans.Keys)
            ctx.Assert(MapAt(tile).weatherManager.curWeatherAge > 20, $"{tile} changed while its fire burned.");
        foreach (int tile in Plans.Keys) SetFire(tile, 0);
        Run(1);
        long now = GenTicks.TicksAbs, end = Plans[home].End;
        string Now(int tile) => MapAt(tile).weatherManager.curWeather.defName;
        Log.Message($"[Storm schedule] fire histories, loaded={loaded}: dry cut {Now(sheltered)}, wet cut {Now(coldCoast)}, dry held {Now(home)}, " +
            $"existing rain {Now(across)}, held through a change {Now(near)}");
        CheckStage(ctx, MapAt(home), "Clear", now, end);
        CheckStage(ctx, MapAt(across), "Rain", now, end);
        if (loaded) ctx.Assert(Now(near) == "FoggyRain", "The save cannot prove this stage never began, so it should stay away.");
        else CheckStage(ctx, MapAt(near), "Clear", now, end);
        // Waver around the limit. Nothing that had its turn comes back.
        for (int i = 0; i < 4; i++)
        {
            foreach (int tile in new[] { sheltered, coldCoast }) SetFire(tile, i % 2 == 0 ? 200 : 0);
            Run(20);
            ctx.Assert(Now(sheltered) == "Fog" && Now(coldCoast) == "Fog", "A stage cut short by a fire came back.");
        }
        while (GenTicks.TicksAbs < end - 1) Find.TickManager.DoSingleTick();
        CheckStage(ctx, MapAt(home), "Clear", now, end);
        CheckStage(ctx, MapAt(across), "Rain", now, end);
        Run(1);
        ctx.Assert(MapAt(home).weatherManager.curWeatherAge == 0 && MapAt(across).weatherManager.curWeatherAge == 0, "A remainder ran over.");
    }

    // ---- Agreement between real neighbours ----

    [Then("I measure storm agreement between real neighbouring tiles", TimeoutSeconds = 180)]
    public static void Neighbours(PickleContext ctx)
    {
        PlanetLayer surface = Find.WorldGrid.Surface;
        var types = ScheduledWeather.ExtendedTrial ? Enum.GetValues<StormType>() : [StormType.Thunder, StormType.Settled];
        float Best(StormRegionInputs t)
        {
            float best = 0;
            foreach (var type in types)
                foreach (float phase in (ReadOnlySpan<float>)[-1, 0, 1])
                    best = Math.Max(best, StormClimate.Chance(type, t, phase, true, cooling: phase == 0));
            return best;
        }
        var inside = new List<(int, int)>();
        var edge = new List<(int, int)>();
        var gap = new List<double>();
        var around = new List<PlanetTile>();
        for (int i = 0; i < surface.TilesCount; i++)
        {
            if (!TileStormReader.TryRead(new PlanetTile(i), out var a, out _)) continue;
            float mine = Best(a);
            surface.GetTileNeighbors(new PlanetTile(i), around);
            foreach (PlanetTile n in around)
            {
                if (n.tileId <= i || !TileStormReader.TryRead(n, out var b, out _)) continue;
                float other = Best(b);
                if (mine > 0 && other > 0) { inside.Add((i, n.tileId)); gap.Add(Math.Abs(mine - other) / Math.Max(mine, other)); }
                else if (mine > 0 || other > 0) edge.Add((i, n.tileId));
            }
        }
        ctx.Assert(inside.Count > 0 && edge.Count > 0, "No neighbouring storm tiles.");
        gap.Sort();
        Log.Message($"[Storm schedule] neighbours: {inside.Count} pairs both in a storm climate, {edge.Count} pairs across a cutoff ({edge.Count / (double)(edge.Count + inside.Count):P1}); " +
            $"chance gap inside: median {gap[gap.Count / 2]:P1}, 95th percentile {gap[gap.Count * 95 / 100]:P1}");
        foreach (var (name, pairs) in new[] { ("inside", inside), ("across a cutoff", edge) })
        {
            long same = 0, either = 0, first = 0, shared = 0;
            int step = Math.Max(1, pairs.Count / 300);
            for (int p = 0; p < pairs.Count; p += step)
            {
                var (i, j) = pairs[p];
                // Thirty days from a different date for each pair covers the whole year.
                long from = GameOffset + p / step % 12 * 5L * GenDate.TicksPerDay, to = from + 30L * GenDate.TicksPerDay;
                ScheduledWeather.TryPlan(new PlanetTile(i), from, to, out var a);
                ScheduledWeather.TryPlan(new PlanetTile(j), from, to, out var b);
                for (long t = from; t < to; t += 2500)
                {
                    var x = StormSchedule.At(a, t);
                    var y = StormSchedule.At(b, t);
                    if (x == null && y == null) continue;
                    bool match = x?.Episode == y?.Episode && x?.Stage == y?.Stage;
                    either++;
                    if (match) same++;
                    foreach (var one in new[] { x, y }) if (one != null) { first++; if (match) shared++; }
                }
            }
            Log.Message($"[Storm schedule] neighbours {name}: {(pairs.Count + step - 1) / step} pairs, same stage {same / (double)either:P1} of hours when either has a storm, {shared / (double)first:P1} of one tile's storm hours");
        }
    }

    private sealed class FireRun
    {
        internal readonly List<int> Danger = [];
        internal readonly List<string> Weather = [];
        internal int Relief = -1, Contained = -1, Out = -1, Later;
        internal float Peak;
        internal double Walls, Plants;
    }

    /// <summary>
    /// One matched fire. Rebuilds the same grass and wooden rooms, lights the same cells and runs the whole game with the
    /// same seed. The only difference between arms is the stage that arrives 1,500 ticks in.
    /// </summary>
    private static FireRun Burn(Map map, double cover, int seed, StormWeather? weather)
    {
        const int onset = 1500, stage = 8000, length = 12000;
        const string wood = "WoodLog";
        ThingDef stuff = DefDatabase<ThingDef>.GetNamed(wood), grass = DefDatabase<ThingDef>.GetNamed("Plant_Grass");
        var run = new FireRun();
        ScheduledWeather.TrialEnabled = false;
        ScheduledWeather.PlanOverride = null;
        WarmStart();
        Find.TickManager.DebugSetTicksGame((int)(GenDate.TicksPerDay * 45L));
        Find.World.tileTemperatures.ClearCaches();
        Rand.PushState(seed);
        try
        {
            CellRect centre = CellRect.CenteredOn(map.Center, 24);
            foreach (Thing thing in map.listerThings.AllThings.ToList())
                if (!thing.Destroyed && thing.def.destroyable && (thing is Fire or Plant or Pawn || thing.def.category is ThingCategory.Item or ThingCategory.Filth ||
                    thing.def.useHitPoints && thing.GetStatValue(StatDefOf.Flammability) > 0 ||
                    thing.def.category == ThingCategory.Building && centre.Contains(thing.Position)))
                    thing.Destroy();
            foreach (IntVec3 cell in centre)
            {
                map.roofGrid.SetRoof(cell, null);
                map.terrainGrid.SetTerrain(cell, TerrainDefOf.Soil);
            }
            // Nine closed wooden rooms with thin roofs, three cells apart.
            var walls = new List<Thing>();
            for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                {
                    CellRect room = CellRect.CenteredOn(map.Center + new IntVec3(x * 12, 0, z * 12), 4);
                    foreach (IntVec3 cell in room.EdgeCells)
                        walls.Add(GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.Wall, stuff), cell, map));
                    foreach (IntVec3 cell in room) map.roofGrid.SetRoof(cell, RoofDefOf.RoofConstructed);
                }
            var plants = new List<Thing>();
            foreach (IntVec3 cell in map.AllCells)
                if (Rand.Value < cover && cell.Standable(map) && !cell.Roofed(map) && map.fertilityGrid.FertilityAt(cell) > 0)
                {
                    var plant = (Plant)GenSpawn.Spawn(grass, cell, map);
                    plant.Growth = 1;
                    plants.Add(plant);
                }
            int hitPoints = walls.Sum(w => w.HitPoints);
            foreach (Thing wall in walls.InRandomOrder().Take(80).ToList()) FireUtility.TryStartFireIn(wall.Position, map, 1.2f, null);
            foreach (Thing plant in plants.Where(x => centre.Contains(x.Position)).InRandomOrder().Take(40).ToList())
                FireUtility.TryStartFireIn(plant.Position, map, 1.2f, null);
            AccessTools.Method(typeof(FireWatcher), "UpdateObservations").Invoke(map.fireWatcher, null);

            map.weatherManager.lastWeather = map.weatherManager.curWeather = WeatherDefOf.Clear;
            // The fire starts at a random moment of an ordinary clear spell. Arms with the same seed share the draw.
            int spell = WeatherDefOf.Clear.durationRange.RandomInRange;
            map.weatherManager.curWeatherAge = Rand.Range(0, spell);
            Duration(map.weatherDecider) = spell;
            RainLock(map.weatherDecider) = 0;
            long began = GenTicks.TicksAbs, start = began + onset, end = start + stage;
            if (weather is { } planned)
            {
                int tile = map.Tile.tileId;
                ScheduledWeather.TrialEnabled = true;
                ScheduledWeather.PlanOverride = (t, now) => t.tileId == tile && now >= start && now < end
                    ? new StormSegment((ulong)start, 0, planned, start, end) : null;
            }
            var seen = new HashSet<int>();
            for (int i = 1; i <= length; i++)
            {
                Find.TickManager.DoSingleTick();
                if (run.Relief < 0 && map.weatherManager.RainRate > 0.01f) run.Relief = i;
                if (map.weatherManager.curWeatherAge == 0) run.Weather.Add($"{i}:{map.weatherManager.curWeather.defName}");
                if (i % 10 != 0) continue;
                float danger = 0;
                var fires = map.listerThings.ThingsOfDef(ThingDefOf.Fire);
                foreach (Thing fire in fires)
                {
                    danger += 0.5f + ((Fire)fire).fireSize;
                    if (seen.Add(fire.thingIDNumber) && i > onset) run.Later++;
                }
                if (i % 1500 == 0) run.Danger.Add((int)danger);
                run.Peak = Math.Max(run.Peak, danger);
                if (danger > 90) run.Contained = -1; else if (run.Contained < 0) run.Contained = i;
                if (fires.Count > 0) run.Out = -1; else if (run.Out < 0) run.Out = i;
            }
            run.Walls = 1 - walls.Where(w => !w.Destroyed).Sum(w => w.HitPoints) / (double)hitPoints;
            run.Plants = plants.Count(x => x.Destroyed) / (double)Math.Max(1, plants.Count);
            return run;
        }
        finally
        {
            Rand.PopState();
            ScheduledWeather.PlanOverride = null;
            ScheduledWeather.TrialEnabled = false;
        }
    }

    [Then("I compare large fires with no storm, rain and thunder", TimeoutSeconds = 900)]
    public static void CompareFires(PickleContext ctx)
    {
        var watch = Stopwatch.StartNew();
        int desert = StormFixtureBaseline.DevSites.Select(s => s.TileId)
            .First(t => Find.WorldGrid[new PlanetTile(t)].PrimaryBiome.defName is "Desert" or "AridShrubland" or "ExtremeDesert");
        StormFixtureBaseline.OpenMaps(ctx, [new(desert.ToString(), "desert", desert)]);
        var arms = new StormWeather?[] { null, StormWeather.Rain, StormWeather.RainyThunderstorm };
        foreach (var (tile, cover) in new[] { (near, .8), (desert, .15) })
        {
            Map map = MapAt(tile);
            // Once before measuring, so every arm starts from a map this has already cleared.
            Burn(map, cover, 1, null);
            foreach (var arm in arms)
            {
                var runs = Enumerable.Range(1, 8).Select(seed => Burn(map, cover, seed, arm)).ToList();
                string All(Func<FireRun, object> pick) => string.Join("/", runs.Select(x => pick(x)));
                Log.Message($"[Storm schedule] fire {map.Biome.defName} {tile} {arm?.ToString() ?? "no storm"}: relief {All(x => x.Relief)}, contained {All(x => x.Contained)}, " +
                    $"out {All(x => x.Out)}, peak {All(x => $"{x.Peak:F0}")}, new fires after onset {All(x => x.Later)}, " +
                    $"walls lost {All(x => $"{x.Walls:P0}")}, grass lost {All(x => $"{x.Plants:P0}")}");
                Log.Message($"[Storm schedule] fire series every 1,500 ticks: {string.Join(" | ", runs.Select(x => string.Join(",", x.Danger) + " " + string.Join(" ", x.Weather)))}");
                ctx.Assert(runs.All(x => x.Peak > 90), "The fires were not large.");
                if (arm != null)
                    ctx.Assert(runs.All(x => x.Relief > 0 && x.Relief <= 1500 + 60), "The stage did not bring rain on time.");
            }
        }
        Log.Message($"[Storm schedule] fire comparison took {watch.Elapsed.TotalSeconds:F0} s");
    }

    private static void OtherOwner() { }

    [Then("settings, the tutorial and another weather mod keep control", TimeoutSeconds = 120)]
    public static void Control(PickleContext ctx)
    {
        // Switched on partway through: no interruption until the next stage.
        var (map, start, end) = Stage(sheltered, StormWeather.Rain, 300, "Fog");
        ScheduledWeather.TrialEnabled = false;
        Run(50);
        ScheduledWeather.TrialEnabled = true;
        Run(50);
        ctx.Assert(map.weatherManager.curWeather.defName == "Fog", "Switching on replaced the current weather.");

        // API-only partway through: the current weather keeps its own ending.
        (map, start, end) = Stage(sheltered, StormWeather.Rain, 300, "Fog");
        Run(50);
        LocalWeatherMod.Settings.ApplyPreset(WeatherPreset.ApiOnly);
        Run(50);
        CheckStage(ctx, map, "Rain", start, end);
        LocalWeatherMod.Settings.ApplyPreset(WeatherPreset.Balanced);

        (map, _, _) = Stage(sheltered, StormWeather.Rain, 300, "Fog");
        var def = Find.Storyteller.def;
        def.tutorialMode = true;
        try { Run(50); } finally { def.tutorialMode = false; }
        ctx.Assert(map.weatherManager.curWeather.defName == "Fog", "A stage started in the tutorial.");

        var other = new Harmony(HarmonyId + ".other");
        var next = AccessTools.DeclaredMethod(typeof(WeatherDecider), "StartNextWeather");
        (map, _, _) = Stage(sheltered, StormWeather.Rain, 300, "Fog");
        other.Patch(next, postfix: new HarmonyMethod(typeof(StormScheduleSteps), nameof(OtherOwner)));
        try { Run(50); } finally { other.Unpatch(next, HarmonyPatchType.All, other.Id); }
        ctx.Assert(map.weatherManager.curWeather.defName == "Fog", "A stage started over another mod's hook.");
        Log.Message("[Storm schedule] settings, tutorial and competing hook passed");
    }

    [Then("a cold snap crossing freezing interrupts rain while the clock runs", TimeoutSeconds = 180)]
    public static void ColdCrossing(PickleContext ctx)
    {
        // A heat wave stays inside rain's temperature limits, so the stage runs its full length.
        WarmStart();
        var (warm, warmStart, warmEnd) = Stage(sheltered, StormWeather.Rain, 27000, "Clear");
        warm.gameConditionManager.RegisterCondition(GameConditionMaker.MakeCondition(GameConditionDefOf.HeatWave, 26000));
        float hottest = -99;
        while (GenTicks.TicksAbs < warmEnd - 1)
        {
            Find.TickManager.DoSingleTick();
            hottest = Math.Max(hottest, warm.mapTemperature.OutdoorTemp);
        }
        CheckStage(ctx, warm, "Rain", warmStart, warmEnd);
        Run(1);
        ctx.Assert(warm.weatherManager.curWeatherAge == 0, "Rain outlasted its stage in a heat wave.");
        Log.Message($"[Storm schedule] heat wave: rain held to its end, hottest {hottest:F1} °C");

        const int snap = 26000, stage = 34000;
        Map map = MapAt(coldCoast);
        ctx.Require(TileStormReader.TryRead(map.Tile, out var inputs, out _), "No climate.");
        // The approved Gate A strength, 200/17 × m, on the game's own 12,000-tick ramps.
        float m = (.60f + .40f * inputs.Inland) * (.65f + .95f * Math.Clamp((Math.Abs(inputs.Belt) - 20) / 30, 0, 1));
        coldFactor = 200f / 17 * m / 20f;
        var temperatures = Find.World.tileTemperatures;
        long from = 0;
        for (long t = GenTicks.TicksAbs + 1000; from == 0 && t < GenTicks.TicksAbs + GenDate.TicksPerYear; t += 2500)
        {
            float season = GenTemperature.GetTemperatureFromSeasonAtTile((int)t, map.Tile);
            if (season > 0 && Enumerable.Range(0, stage / 1000 + 2).All(i => temperatures.OutdoorTemperatureAt(map.Tile, (int)t + i * 1000) > 1.5f) &&
                temperatures.OutdoorTemperatureAt(map.Tile, (int)t + snap / 2) < 8) from = t;
        }
        ctx.Require(from > 0, "No suitable day for the crossing.");
        new Harmony(HarmonyId).Patch(AccessTools.DeclaredMethod(typeof(GameCondition_ColdSnap), "TemperatureOffset"),
            postfix: new HarmonyMethod(typeof(StormScheduleSteps), nameof(ScaleColdSnap)));
        SetAbs(from);
        long start, end;
        (map, start, end) = Stage(coldCoast, StormWeather.Rain, stage, "Fog");
        map.gameConditionManager.RegisterCondition(GameConditionMaker.MakeCondition(GameConditionDefOf.ColdSnap, snap));
        Run(1);
        CheckStage(ctx, map, "Rain", start, end);
        var log = new List<string>();
        string last = "Rain";
        int rains = 1;
        float lowest = 99;
        while (GenTicks.TicksAbs < end - 1)
        {
            Find.TickManager.DoSingleTick();
            float temp = map.mapTemperature.OutdoorTemp;
            lowest = Math.Min(lowest, temp);
            string now = map.weatherManager.curWeather.defName;
            if (now != "Rain" && map.weatherManager.curWeatherAge == 0) Duration(map.weatherDecider) = 10_000_000;
            if (now == last) continue;
            log.Add($"{GenTicks.TicksAbs - start}:{now}@{temp:F1}");
            if (now == "Rain") { rains++; ctx.Assert(temp >= 0, $"Rain returned at {temp} °C."); CheckStage(ctx, map, "Rain", GenTicks.TicksAbs, end); }
            else if (last == "Rain") ctx.Assert(temp < 0, $"Rain stopped at {temp} °C.");
            last = now;
        }
        Log.Message($"[Storm schedule] cold crossing factor {coldFactor:F2}, lowest {lowest:F1} °C, {string.Join(" ", log)}");
        ctx.Assert(lowest < 0 && rains == 2 && last == "Rain", $"Expected one interruption and one return, got {rains} rains.");
    }

    // ---- Dormancy, cost and the real hook over years ----

    private static int starts, handovers, missed, wrong;

    internal static void ReplayWindWeather(Map map, int years, int seed, int interval, Action<int> sample) =>
        Years(map, years, seed, ScheduledWeather.TrialEnabled, sampleInterval: interval, sample: sample);

    // Replays only the decision path: the clock, temperature cache, weather age and the patched decider tick.
    private static Dictionary<string, long> Years(Map map, int years, int seed, bool trial, List<string>? sequence = null, Exposure? exposure = null, int skipYears = 0,
        int sampleInterval = 0, Action<int>? sample = null)
    {
        var manager = map.weatherManager;
        var decider = map.weatherDecider;
        var saved = (GenTicks.TicksGame, manager.curWeather, manager.lastWeather, manager.curWeatherAge, Duration(decider), RainLock(decider));
        var totals = new Dictionary<WeatherDef, long>();
        long offset = GenDate.LocalTicksOffsetFromLongitude(Find.WorldGrid.LongLatOf(map.Tile).x);
        int first = (int)((1 + skipYears) * GenDate.TicksPerYear - offset - GameOffset);
        var temperatures = Find.World.tileTemperatures;
        bool before = ScheduledWeather.TrialEnabled;
        StormSegment? before1 = null;
        (starts, handovers, missed, wrong) = (0, 0, 0, 0);
        Rand.PushState(seed);
        try
        {
            ScheduledWeather.PlanOverride = null;
            ScheduledWeather.TrialEnabled = trial;
            Duration(decider) = 0;
            RainLock(decider) = 0;
            manager.curWeather = manager.lastWeather = WeatherDefOf.Clear;
            if (sample != null) manager.curWeatherAge = 0;
            temperatures.ClearCaches();
            const int burn = GenDate.TicksPerQuadrum;
            for (int i = -burn; i < years * GenDate.TicksPerYear; i++)
            {
                Find.TickManager.DebugSetTicksGame(first + i);
                if (i % 60 == 0) temperatures.WorldComponentTick();
                manager.curWeatherAge++;
                decider.WeatherDeciderTick();
                if (sample != null)
                {
                    if (i >= 0 && i % sampleInterval == 0) sample(i / sampleInterval);
                    continue;
                }
                WeatherDef now = manager.curWeather;
                if (trial)
                {
                    StormSegment? live = ScheduledWeather.Current(map);
                    if (live is { } s && s.Start == GenTicks.TicksAbs)
                    {
                        starts++;
                        if (before1 is { } b && b.Episode != s.Episode && b.End == s.Start) handovers++;
                        var expected = ScheduledWeather.LocalWeather(s, map.mapTemperature.OutdoorTemp);
                        if (now != KnownWeather.ForStage(expected))
                        {
                            missed++;
                            if (exposure != null && KnownWeather.ForStage(expected)!.temperatureRange.Includes(map.mapTemperature.OutdoorTemp))
                                throw new InvalidOperationException($"Unexpected missed {s} on {map.Tile}");
                        }
                        else if (exposure != null) exposure.Entries.Add(expected);
                    }
                    if ((exposure == null || seed == 5122) && i % (exposure == null ? 250 : 2500) == 0)
                    {
                        StormSegment? fresh = ScheduledWeather.SegmentAt(map.Tile, GenTicks.TicksAbs);
                        if (live?.Episode != fresh?.Episode || live?.Stage != fresh?.Stage || live?.End != fresh?.End) wrong++;
                    }
                    if (live != null) before1 = live;
                }
                if (i >= 0 && exposure != null) exposure.Observe(map, now, i);
                if (i >= 0) { totals.TryGetValue(now, out long n); totals[now] = n + 1; }
                if (manager.curWeatherAge == 0) sequence?.Add($"{i}:{now.defName}/{Duration(decider)}/{map.mapTemperature.OutdoorTemp:F2}/{SettlementTimingProbe.getRandState():x}");
            }
        }
        finally
        {
            Rand.PopState();
            ScheduledWeather.TrialEnabled = before;
            Find.TickManager.DebugSetTicksGame(saved.TicksGame);
            (manager.curWeather, manager.lastWeather, manager.curWeatherAge) = (saved.curWeather, saved.lastWeather, saved.curWeatherAge);
            Duration(decider) = saved.Item5;
            RainLock(decider) = saved.Item6;
            temperatures.ClearCaches();
        }
        return totals.ToDictionary(p => p.Key.defName, p => p.Value);
    }

    [Then("the dormant hook leaves every weather choice unchanged", TimeoutSeconds = 120)]
    public static void Dormant(PickleContext ctx)
    {
        var harmony = new Harmony(RuntimeId);
        foreach (int tile in new[] { home, sheltered })
        {
            List<string> with = [], control = [], without = [];
            // Warm up first. With Odyssey, the first TorrentialRain of a session makes the game draw one extra number.
            Years(MapAt(tile), 1, 5122, false);
            Years(MapAt(tile), 1, 5122, false, with);
            Years(MapAt(tile), 1, 5122, false, control);
            harmony.Unpatch(DeciderTick, HookMethod);
            try { Years(MapAt(tile), 1, 5122, false, without); }
            finally { harmony.Patch(DeciderTick, prefix: new HarmonyMethod(HookMethod)); }
            static string First(List<string> a, List<string> b)
            {
                int i = 0;
                while (i < a.Count && i < b.Count && a[i] == b[i]) i++;
                return $"{a.Count}/{b.Count} changes, first difference at {i}: {a.ElementAtOrDefault(i)} | {b.ElementAtOrDefault(i)}";
            }
            Log.Message($"[Storm schedule] replay {tile}: control {First(with, control)}; unpatched {First(control, without)}");
            ctx.Assert(with.Count > 0 && with.SequenceEqual(control), $"The replay itself is not repeatable on {tile}. {First(with, control)}");
            ctx.Assert(control.SequenceEqual(without), $"Dormant hook changed weather on {tile}. {First(control, without)}");
            Log.Message($"[Storm schedule] dormant parity on {tile}: {with.Count} changes identical");
        }
    }

    [Then("the storm hook allocates nothing between stages", TimeoutSeconds = 120)]
    public static void Cost(PickleContext ctx)
    {
        Map map = MapAt(home);
        FindStorm(ctx);
        var hook = HookMethod.CreateDelegate<Hook>();
        foreach (var (name, trial, start) in new[] { ("dormant", false, storm.Start + 10), ("in a stage", true, storm.Start + 10), ("between stages", true, storm.Start - 3000) })
        {
            ScheduledWeather.TrialEnabled = trial;
            SetAbs(start);
            Ordinary(map, "Clear");
            int duration = 0;
            const int calls = 2500;
            double best = double.MaxValue;
            for (int round = 0; round < 40; round++)
            {
                Find.TickManager.DebugSetTicksGame((int)(start - GameOffset));
                hook(map, 0, ref duration);
                long bytes = GC.GetAllocatedBytesForCurrentThread(), began = Stopwatch.GetTimestamp();
                for (int i = 1; i <= calls; i++)
                {
                    Find.TickManager.DebugSetTicksGame((int)(start - GameOffset) + i);
                    hook(map, 0, ref duration);
                }
                double ns = Stopwatch.GetElapsedTime(began).TotalNanoseconds / calls;
                bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
                best = Math.Min(best, ns);
                if (round > 0) ctx.Assert(bytes == 0, $"{name}: {bytes} bytes.");
            }
            Log.Message($"[Storm schedule] cost {name}: {best:F1} ns per map tick, 0 bytes");
        }
        long clock = Stopwatch.GetTimestamp();
        for (int i = 0; i < 200; i++) ScheduledWeather.SegmentAt(map.Tile, storm.Start + i * 1000);
        Log.Message($"[Storm schedule] cold tile lookup {Stopwatch.GetElapsedTime(clock).TotalMicroseconds / 200:F0} µs");
        ScheduledWeather.TrialEnabled = false;
    }

    [Then("I measure years of weather through the real hook", TimeoutSeconds = 600)]
    public static void Measure(PickleContext ctx)
    {
        const int years = 10;
        foreach (int tile in new[] { home, sheltered })
        {
            var estimate = TileRain.ForTile(new PlanetTile(tile))!;
            foreach (bool trial in new[] { false, true })
            {
                long began = Stopwatch.GetTimestamp();
                var totals = Years(MapAt(tile), years, 5122, trial);
                double all = totals.Values.Sum();
                double Share(Func<WeatherDef, bool> pick) => totals.Where(p => pick(Def(p.Key))).Sum(p => p.Value) / all * 100;
                double rain = Share(d => d.rainRate > 0 && d.snowRate <= 0);
                Log.Message($"[Storm schedule] {years} years on {tile} storms={trial}: rain {rain:F2}% (tab {estimate.Local.Average(p => p.Rain) * 100:F2}%), " +
                    $"thunder {Share(d => d.defName == "RainyThunderstorm"):F2}%, clear {Share(d => d.defName == "Clear"):F2}%, " +
                    $"{Stopwatch.GetElapsedTime(began).TotalSeconds:F1} s");
                if (trial)
                {
                    Log.Message($"[Storm schedule] live stages on {tile}: {starts} starts, {handovers} straight from another storm, {missed} without the planned weather, {wrong} lookups wrong");
                    ctx.Assert(starts > 100 && missed == 0 && wrong == 0, "The live driver fell behind the calendar.");
                }
                ctx.Assert(StormStagePatch.IsActive && all == (double)years * GenDate.TicksPerYear, "The hook stopped.");
            }
        }
    }
}
