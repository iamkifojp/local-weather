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
using Verse;
using Verse.AI;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>Task 11f: Odyssey floodwater and the river flood trial at sites 2 and 7, with site 1 as a riverless control.</summary>
public static partial class StormScheduleSteps
{
    private const int RiverMapSize = 250;
    private static int riverSouth, riverNorth, riverless;
    private static float? forcedTemperature;
    private static (int River, int Torrential) wetBefore;
    private static int riverFloodId, wetTick;

    private static void ForceTemperature(ref float __result) { if (forcedTemperature is { } t) __result = t; }
    private static int Wet(Map map) => map.AllCells.Count(c => map.terrainGrid.TempTerrainAt(c)?.HasTag("Flood") == true);
    private static List<Thing> RiverFloods(Map map) => map.listerThings.ThingsOfDef(ThingDefOf.SeasonalFlood);

    [AfterScenario("@river-flood")]
    public static void RestoreFloods()
    {
        RiverFlood.EpisodeTrialEnabled = RiverFlood.SeasonTrialEnabled = false;
        forcedTemperature = null;
    }

    [Given("the river flood colonies are ready", TimeoutSeconds = 300)]
    public static async Task PrepareRivers(PickleContext ctx)
    {
        ctx.Require(StormFixtureBaseline.RequireValidatedProfileTag(ctx) == "all-dlcs", "Use the all-DLC profile.");
        ctx.Require(RiverFloodPatch.IsActive && !RiverFlood.EpisodeTrialEnabled && !RiverFlood.SeasonTrialEnabled,
            "The flood trial should be installed and dormant.");
        LocalWeatherMod.Settings.ApplyPreset(WeatherPreset.Balanced);
        var sites = StormFixtureBaseline.DevSites.ToDictionary(s => s.Code, s => s.TileId);
        (riverless, riverSouth, riverNorth) = (sites["1"], sites["2"], sites["7"]);
        await StormFixtureSteps.GenerateWorldAndStart(ctx, StormFixtureBaseline.DevWorldSeed,
            StormFixtureBaseline.DevWorldCoverage, riverless);
        if (!UnityData.IsInMainThread) await ctx.WaitFrames(1);
        ElapsedWeatherMatrix.ConfigureAnomaly(ctx);
        Rand.PushState(StormFixtureBaseline.WorldgenSeed);
        try
        {
            foreach (int tile in new[] { riverSouth, riverNorth })
            {
                SettleUtility.AddNewHome(new PlanetTile(tile), Faction.OfPlayer);
                Map map = GetOrGenerateMapUtility.GetOrGenerateMap(new PlanetTile(tile),
                    new IntVec3(RiverMapSize, 1, RiverMapSize), null);
                ctx.Require(map.AllCells.Any(c => c.GetTerrain(map).IsRiver), $"No river cells on {tile}");
            }
        }
        finally { Rand.PopState(); }
        NoIncidents();
        WarmStart();
        new Harmony(HarmonyId).Patch(AccessTools.PropertyGetter(typeof(MapTemperature), nameof(MapTemperature.OutdoorTemp)),
            postfix: new HarmonyMethod(typeof(StormScheduleSteps), nameof(ForceTemperature)));
    }

    // The first episode ID, from a fixed start, whose own draw does or does not flood.
    private static ulong Episode(Map map, bool floods, StormType type = StormType.Monsoon)
    {
        ulong id = 1;
        float chance = RiverFlood.ChanceAt(map.Tile, type, .9f, GenTicks.TicksAbs);
        Log.Message($"[River flood] {type} chance {chance:F3} on {map.Tile}");
        if (!(chance is > 0f and < 1f)) throw new InvalidOperationException($"No usable flood chance: {chance}");
        // Stay clear of the threshold, which can move slightly by the peak.
        while (floods ? !StormFlood.Floods(id, chance * .5f) : StormFlood.Floods(id, Math.Min(1f, chance * 1.5f))) id++;
        return id;
    }

    /// <summary>Runs a short staged band through its peak and returns how many river floods it added.</summary>
    private static int Peak(PickleContext ctx, Map map, ulong id, StormType type = StormType.Monsoon,
        StormWeather weather = StormWeather.Rain, int stage = 1, bool expectStorm = true, Action? before = null)
    {
        int had = RiverFloods(map).Count;
        // The game may tick between steps and plan ahead from the real calendar. A gap makes it look again.
        SetAbs(GenTicks.TicksAbs + 2);
        long start = GenTicks.TicksAbs + 3, end = start + 40, peak = start + 20;
        Ordinary(map, "Clear");
        RainLock(map.weatherDecider) = 0;
        FireDanger(map.fireWatcher) = 0;
        ScheduledWeather.PlanOverride = (t, now) => t == map.Tile && now >= start && now < end
            ? new StormSegment(id, stage, weather, start, end, type == StormType.Marine, type, .9f, start - 100, end + 100, 3, peak) : null;
        while (GenTicks.TicksAbs < peak - 1) Find.TickManager.DoSingleTick();
        if (expectStorm)
            ctx.Require(ScheduledWeather.TryGetActiveEffect(map, out _), $"Staged {weather} is not running on {map.Tile}: {map.weatherManager.curWeather}");
        ctx.Assert(RiverFloods(map).Count == had, "Flood before the peak");
        before?.Invoke();
        while (GenTicks.TicksAbs < end + 2) Find.TickManager.DoSingleTick();
        ScheduledWeather.PlanOverride = null;
        return RiverFloods(map).Count - had;
    }

    private static void EndFloods(Map map)
    {
        Ordinary(map, "Clear");
        foreach (Thing flood in RiverFloods(map).ToList()) flood.Destroy();
        foreach (IntVec3 c in map.AllCells)
            if (map.terrainGrid.TempTerrainAt(c)?.HasTag("Flood") == true) map.terrainGrid.RemoveTempTerrain(c);
    }

    [Then("scheduled storms start one river flood and respect every protection", TimeoutSeconds = 300)]
    public static void EpisodeFloods(PickleContext ctx)
    {
        Map map = MapAt(riverSouth), dry = MapAt(riverless);
        ulong yes = Episode(map, true), no = Episode(map, false);
        ScheduledWeather.TrialEnabled = true;
        ctx.Assert(Peak(ctx, map, yes) == 0, "Flood with the trial off");
        RiverFlood.EpisodeTrialEnabled = true;
        ctx.Assert(Peak(ctx, map, no) == 0, "Flood from an episode that drew none");
        ctx.Assert(Peak(ctx, map, yes, stage: 0) == 0 && Peak(ctx, map, yes, stage: 2) == 0, "Flood outside the heaviest band");
        ctx.Assert(Peak(ctx, map, yes, StormType.Thunder) == 0, "Flood from a brief storm");
        ctx.Assert(Peak(ctx, dry, yes) == 0, "Flood without a river");

        var pall = GameConditionMaker.MakeConditionPermanent(DefDatabase<GameConditionDef>.GetNamed("GrayPall"));
        ctx.Assert(Peak(ctx, map, yes, before: () => map.gameConditionManager.RegisterCondition(pall)) == 0, "Flood under Gray Pall");
        pall.End();

        // The direct checks, since a cold map would already refuse the rain.
        foreach (var (degrees, allowed) in new[] { (-7f, true), (-7.01f, false) })
        {
            forcedTemperature = degrees;
            ctx.Assert(RiverFlood.CanStart(map) == allowed, $"Wrong answer at {degrees} °C");
        }
        forcedTemperature = null;
        var part = (ScenPart_DisableIncident)ScenarioMaker.MakeScenPart(DefDatabase<ScenPartDef>.GetNamed("DisableIncident"));
        AccessTools.Field(typeof(ScenPart_IncidentBase), "incident").SetValue(part, DefDatabase<IncidentDef>.GetNamed("SeasonalFlooding"));
        var parts = (List<ScenPart>)AccessTools.Field(typeof(Scenario), "parts").GetValue(Find.Scenario)!;
        parts.Add(part);
        try { ctx.Assert(!RiverFlood.CanStart(map), "Flood against the scenario"); }
        finally { parts.Remove(part); }

        // The start itself must not move the game's random numbers.
        string title = "LetterLabelSeasonalFlooding".Translate();
        var letters = Find.LetterStack.LettersListForReading.ToList();
        ctx.Assert(Peak(ctx, map, yes) == 1, "No flood at the peak");
        var arrived = Find.LetterStack.LettersListForReading.Except(letters).Select(l => l.Label.ToString()).ToList();
        Log.Message($"[River flood] letters: {string.Join(" | ", arrived)}");
        ctx.Assert(arrived.Count(l => l == title) == 1, $"Expected the game's one flood letter, got {string.Join(" | ", arrived)}");
        ctx.Assert(Peak(ctx, map, yes) == 0 && RiverFloods(map).Count == 1, "Second flood while one is active");
        EndFloods(map);
        var rand = SettlementTimingProbe.getRandState();
        AccessTools.Method(typeof(RiverFlood), "Start").Invoke(null, [map, yes]);
        ctx.Assert(rand.Equals(SettlementTimingProbe.getRandState()) && RiverFloods(map).Count == 1, "The flood moved the game's random numbers");
        EndFloods(map);
        // No cooldown: the next storm may flood again at once.
        ctx.Assert(Peak(ctx, map, yes) == 1, "Unexpected cooldown");
        EndFloods(map);
        // A sea storm floods on its own chance, at whichever river can have one today.
        Map? sea = new[] { map, MapAt(riverNorth) }.FirstOrDefault(m => RiverFlood.ChanceAt(m.Tile, StormType.Marine, .9f, GenTicks.TicksAbs) is > 0f and < 1f);
        ctx.Require(sea != null, "No river here can flood from a sea storm today");
        ulong front = Episode(sea!, true, StormType.Marine), calm = Episode(sea!, false, StormType.Marine);
        ctx.Assert(Peak(ctx, sea!, calm, StormType.Marine) == 0 && Peak(ctx, sea!, front, StormType.Marine) == 1, "Wrong sea storm flood");
        EndFloods(sea!);
        Log.Message($"[River flood] protections passed on {map.Tile}");
    }

    [Then("random river floods follow the season of the map they would hit", TimeoutSeconds = 300)]
    public static void RandomSeason(PickleContext ctx)
    {
        Map south = MapAt(riverSouth), north = MapAt(riverNorth);
        var worker = DefDatabase<IncidentDef>.GetNamed("SeasonalFlooding").Worker;
        bool Fire(Map map) => worker.CanFireNow(new IncidentParms { target = map });
        int saved = GenTicks.TicksAbs;
        var selected = Find.WorldSelector.SelectedTile;
        var rows = new List<object>();
        bool differed = false;
        try
        {
            for (int day = 2; day < 60; day += 5)
            {
                SetAbs(GameOffset + (60L + day) * GenDate.TicksPerDay);
                RiverFlood.SeasonTrialEnabled = true;
                var expected = (South: RiverFlood.CanStorytellerStart(south), North: RiverFlood.CanStorytellerStart(north));
                differed |= expected.South != expected.North;
                foreach (int tile in new[] { riverSouth, riverNorth, riverless })
                {
                    Find.WorldSelector.SelectedTile = new PlanetTile(tile);
                    // Same tick, both orders: the first answer must not be reused for the second map.
                    ctx.Assert(Fire(south) == expected.South && Fire(north) == expected.North && Fire(south) == expected.South,
                        $"Answer depends on selection or order on day {day}");
                }
                ctx.Assert(!RiverFlood.CanStorytellerStart(MapAt(riverless)), "Riverless map");
                forcedTemperature = -7.01f;
                ctx.Assert(!RiverFlood.CanStorytellerStart(south), "Frozen river");
                forcedTemperature = null;
                rows.Add(new { day, south = RiverFlood.SeasonAt(south.Tile, GenTicks.TicksAbs).ToString(), southSpring = RiverFlood.IsVanillaSeason(south.Tile, GenTicks.TicksAbs),
                    north = RiverFlood.SeasonAt(north.Tile, GenTicks.TicksAbs).ToString(), northSpring = RiverFlood.IsVanillaSeason(north.Tile, GenTicks.TicksAbs) });
            }
            ctx.Require(differed, "The two rivers never disagreed, so the order check proved nothing.");
            // The game's own 40-day rule still applies to random floods.
            int open = Enumerable.Range(0, 60).First(d => { SetAbs(GameOffset + (60L + d) * GenDate.TicksPerDay); return RiverFlood.CanStorytellerStart(south); });
            south.StoryState.lastFireTicks[worker.def] = GenTicks.TicksGame - 39 * GenDate.TicksPerDay;
            ctx.Assert(!Fire(south), "Lost the 40-day rule");
            south.StoryState.lastFireTicks.Remove(worker.def);
            ctx.Assert(Fire(south), $"Blocked on open day {open}");
            AccessTools.Method(typeof(RiverFlood), "Start").Invoke(null, [south, 1UL]);
            ctx.Assert(!Fire(south), "Random flood on top of an active one");
            EndFloods(south);
            RiverFlood.SeasonTrialEnabled = false;
            Survey(ctx, rows);
        }
        finally
        {
            forcedTemperature = null;
            Find.WorldSelector.SelectedTile = selected;
            SetAbs(saved);
        }
    }

    // Every river tile on the development world, at twelve dates, under the game's spring and the regional season.
    private static void Survey(PickleContext ctx, List<object> sites)
    {
        PlanetLayer surface = Find.WorldGrid.Surface;
        var byBiome = new Dictionary<string, int[]>();
        int[] total = new int[7];
        for (int i = 0; i < surface.TilesCount; i++)
        {
            if (surface.Tiles[i] is not SurfaceTile { WaterCovered: false } data || data.Rivers.NullOrEmpty()) continue;
            PlanetTile tile = new(i);
            int spring = 0, regional = 0, closed = 0;
            for (int k = 0; k < 12; k++)
            {
                int tick = (int)(GameOffset + (60L + 5 * k + 2) * GenDate.TicksPerDay);
                bool vanilla = RiverFlood.IsVanillaSeason(tile, tick);
                FloodSeason season = RiverFlood.SeasonAt(tile, tick);
                if (vanilla) spring++;
                if (season == FloodSeason.Closed) closed++;
                if (season is FloodSeason.Snowmelt or FloodSeason.RainySeason or FloodSeason.Fronts ||
                    season == FloodSeason.Unexplained && vanilla) regional++;
            }
            int[] biome = byBiome.TryGetValue(data.PrimaryBiome.defName, out var found) ? found : byBiome[data.PrimaryBiome.defName] = new int[7];
            foreach (int[] n in new[] { total, biome })
            {
                n[0]++; n[1] += spring; n[2] += regional;
                if (regional == 0) n[3]++;
                if (regional == 0 && spring > 0) n[4]++;
                if (regional == 12) n[5]++;
                if (closed == 0 && regional == spring) n[6]++;
            }
        }
        ctx.Require(total[0] > 100, "Too few river tiles");
        Directory.CreateDirectory(".local/11f");
        File.WriteAllText(".local/11f/season.json", JsonSerializer.Serialize(new { sites,
            columns = "tiles, spring samples, regional samples, never, never but had spring, always, unchanged", total, byBiome },
            new JsonSerializerOptions { WriteIndented = true }));
        Log.Message($"[River flood] survey {string.Join("/", total)}");
    }

    [When("floodwater is rising at both river colonies", TimeoutSeconds = 300)]
    public static void Rising(PickleContext ctx)
    {
        Map south = MapAt(riverSouth), north = MapAt(riverNorth);
        Ordinary(north, "TorrentialRain");
        ctx.Assert(Peak(ctx, south, Episode(south, true)) == 1, "No staged river flood");
        Run(20000);
        wetBefore = (Wet(south), Wet(north));
        wetTick = GenTicks.TicksAbs;
        riverFloodId = RiverFloods(south).Single().thingIDNumber;
        ctx.Require(wetBefore.River > 0 && wetBefore.Torrential > 0, $"No floodwater yet {wetBefore}");
    }

    [Then("both floods carry on without starting again", TimeoutSeconds = 300)]
    public static void Resumed(PickleContext ctx)
    {
        Map south = MapAt(riverSouth), north = MapAt(riverNorth);
        // The game may tick around the save, and a flood wets at most one cell per tick.
        var loaded = (River: Wet(south), Torrential: Wet(north));
        int elapsed = GenTicks.TicksAbs - wetTick;
        Log.Message($"[River flood] {wetBefore} then {loaded} after loading, {elapsed} ticks apart");
        ctx.Assert(loaded.River >= wetBefore.River && loaded.River <= wetBefore.River + elapsed &&
            loaded.Torrential >= wetBefore.Torrential && loaded.Torrential <= wetBefore.Torrential + elapsed,
            $"Loading changed the floodwater: {wetBefore} to {loaded} in {elapsed} ticks");
        var torrential = DefDatabase<ThingDef>.GetNamed("TorrentialRainFlood");
        // The calendar is live here, so a scheduled storm may replace the torrential rain. Record what ends it.
        for (int i = 0; i < 8; i++)
        {
            Run(2500);
            string weather = north.weatherManager.curWeather.defName;
            int floods = north.listerThings.ThingsOfDef(torrential).Count;
            Log.Message($"[River flood] +{(i + 1) * 2500} north {weather} age={north.weatherManager.curWeatherAge}/{Duration(north.weatherDecider)} " +
                $"stage={ScheduledWeather.Current(north)} torrential={floods} wet={Wet(north)} fire={north.fireWatcher.LargeFireDangerPresent} | south {south.weatherManager.curWeather.defName} wet={Wet(south)}");
            ctx.Assert(floods == (weather == "TorrentialRain" ? 1 : 0), $"{floods} torrential floods under {weather}");
        }
        ctx.Assert(RiverFloods(south).Single().thingIDNumber == riverFloodId, "A different river flood after loading");
        var after = (Wet(south), Wet(north));
        ctx.Assert(after.Item1 > wetBefore.River, $"River water stopped rising {wetBefore} to {after}");
        Log.Message($"[River flood] reload {wetBefore} then {after}");
        EndFloods(south);
        Ordinary(north, "Clear");
        Run(2);
    }

    private sealed class Trace
    {
        public string Case { get; set; } = "";
        public int Tile { get; set; }
        public List<int[]> Samples { get; } = [];
        public int Peak { get; set; }
        public double PeakPercentOfLand { get; set; }
        public int PeakHour { get; set; }
        public int? DryHour { get; set; }
        public bool ThingEnded { get; set; }
    }

    [Then("I measure ordinary rain, torrential rain and river floods", TimeoutSeconds = 1100)]
    public static void MeasureFloods(PickleContext ctx)
    {
        RiverFlood.EpisodeTrialEnabled = false;
        ScheduledWeather.TrialEnabled = false;
        Map[] maps = [MapAt(riverSouth), MapAt(riverNorth)];
        var results = new List<Trace>();
        var clock = Stopwatch.StartNew();
        void Clear()
        {
            foreach (Map map in maps) EndFloods(map);
            Run(5000);
            foreach (Map map in maps) { EndFloods(map); ctx.Require(Wet(map) == 0, $"Wet start on {map.Tile}"); }
        }
        void River(Map map) => AccessTools.Method(typeof(RiverFlood), "Start").Invoke(null, [map, 7UL]);
        Trace[] Follow(string name, int hours, Action<int>? each = null)
        {
            var traces = maps.Select(m => new Trace { Case = name, Tile = m.Tile.tileId }).ToArray();
            for (int h = 1; h <= hours; h++)
            {
                each?.Invoke(h);
                Run(GenDate.TicksPerHour);
                if (h % 4 != 0) continue;
                for (int i = 0; i < maps.Length; i++)
                {
                    int wet = Wet(maps[i]);
                    traces[i].Samples.Add([h, wet]);
                    if (wet > traces[i].Peak)
                    {
                        (traces[i].Peak, traces[i].PeakHour, traces[i].DryHour) = (wet, h, null);
                        Map map = maps[i];
                        traces[i].PeakPercentOfLand = 100.0 * wet / map.AllCells.Count(c => !map.terrainGrid.BaseTerrainAt(c).IsWater);
                    }
                    else if (wet == 0 && traces[i].Peak > 0) traces[i].DryHour ??= h;
                }
                if (traces.All(t => t.DryHour != null)) break;
            }
            for (int i = 0; i < maps.Length; i++)
                traces[i].ThingEnded = RiverFloods(maps[i]).Count == 0;
            results.AddRange(traces);
            Log.Message($"[River flood] {name} " + string.Join(" | ", traces.Select(t =>
                $"{t.Tile} peak={t.Peak} ({t.PeakPercentOfLand:F1}%) at {t.PeakHour}h dry={t.DryHour}h")) + $" wall={clock.Elapsed.TotalSeconds:F0}s");
            return traces;
        }

        Clear();
        foreach (Map map in maps) Ordinary(map, "Rain");
        ctx.Assert(Follow("rain", 24).All(t => t.Peak == 0), "Ordinary rain made floodwater");

        Clear();
        foreach (Map map in maps) Ordinary(map, "TorrentialRain");
        object[] steps = [];
        var torrential = Follow("torrential 24h", 120, h =>
        {
            if (h != 25) return;
            steps = maps.Select(m => Walk(ctx, m)).ToArray();
            foreach (Map map in maps) Ordinary(map, "Clear");
        });
        ctx.Assert(torrential.All(t => t.Peak > 0 && t.DryHour != null), "Torrential water did not rise and recede");

        Clear();
        foreach (Map map in maps) River(map);
        var river = Follow("river", 290);
        ctx.Assert(river.All(t => t.Peak > 0), "River flood stayed dry");

        // Torrential water already on the banks when the river rises.
        Clear();
        foreach (Map map in maps) Ordinary(map, "TorrentialRain");
        Follow("torrential then river", 124, h =>
        {
            if (h == 25) foreach (Map map in maps)
            {
                bool open = RiverFlood.CanStart(map);
                if (open) River(map);
                Log.Message($"[River flood] over torrential water on {map.Tile}: open bank={open} started={RiverFloods(map).Count}");
            }
            if (h == 37) foreach (Map map in maps) Ordinary(map, "Clear");
        });

        File.WriteAllText(".local/11f/floods.json", JsonSerializer.Serialize(new { mapSize = RiverMapSize, steps, results },
            new JsonSerializerOptions { WriteIndented = true }));
        foreach (Map map in maps) EndFloods(map);
    }

    // The time one colonist needs to step onto floodwater and onto the same ground dry.
    private static object Walk(PickleContext ctx, Map map)
    {
        var wet = map.AllCells.Where(c => map.terrainGrid.TempTerrainAt(c)?.HasTag("Flood") == true && c.Standable(map)).Take(200).ToList();
        ctx.Require(wet.Count > 0, "No standable floodwater");
        Pawn pawn = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
        GenSpawn.Spawn(pawn, wet[0], map);
        var cost = AccessTools.FirstMethod(typeof(Pawn_PathFollower), m => m.Name == "CostToMoveIntoCell" && m.IsStatic &&
            m.GetParameters() is [{ } a, { } b] && a.ParameterType == typeof(Pawn) && b.ParameterType == typeof(IntVec3));
        ctx.Require(cost != null, "No movement cost method");
        double Mean() => wet.Average(c => Convert.ToDouble(cost!.Invoke(null, [pawn, c])));
        double flooded = Mean();
        var terrains = wet.GroupBy(c => c.GetTerrain(map).defName).ToDictionary(g => g.Key, g => g.Count());
        var kept = wet.Select(c => map.terrainGrid.TempTerrainAt(c)).ToList();
        foreach (IntVec3 c in wet) map.terrainGrid.RemoveTempTerrain(c);
        double ground = Mean();
        for (int i = 0; i < wet.Count; i++) map.terrainGrid.SetTempTerrain(wet[i], kept[i]);
        pawn.Destroy();
        var bodies = map.waterBodyTracker.Bodies.GroupBy(b => b.waterBodyType.ToString()).ToDictionary(g => g.Key, g => g.Sum(b => b.cells.Count()));
        return new { map.Tile.tileId, flooded, ground, terrains, bodies };
    }
}
