using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using Planetsmith.Generation;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

public static partial class WeatherOddsSteps
{
    private const string AuditId = TestHarmonyId + ".audit";
    private const string RuntimeId = "iamkifojp.planetsmithlocalweather";
    private static readonly List<string> openings = new();
    private static int stageEnd;
    private static int landingTick;

    private static void ObserveStormOpening(Map ___map, int ___curWeatherDuration)
    {
        if (Find.GameInitData == null && UnityData.IsInMainThread && landingTick < 0)
            landingTick = Find.TickManager.TicksGame;
        lock (openings)
            openings.Add($"{___map.Tile} main={UnityData.IsInMainThread} init={Find.GameInitData != null} " +
                $"{___map.weatherManager.curWeather.defName} age={___map.weatherManager.curWeatherAge}/{___curWeatherDuration}");
    }

    [Given("test colonies with recorded initial weather calls", TimeoutSeconds = 180)]
    public static async Task AuditOpening(PickleContext ctx)
    {
        Settings.ApplyPreset(WeatherPreset.Balanced);
        openings.Clear();
        landingTick = -1;
        var harmony = new Harmony(AuditId);
        var method = AccessTools.Method(typeof(WeatherDecider), nameof(WeatherDecider.StartInitialWeather));
        try
        {
            harmony.Patch(method, postfix: new HarmonyMethod(typeof(WeatherOddsSteps), nameof(ObserveStormOpening)));
            await StartWeatherWorld(ctx, true);
        }
        finally { harmony.Unpatch(method, HarmonyPatchType.Postfix, AuditId); }
        Log.Message("[Storm audit] openings " + string.Join(" | ", openings));
        ctx.Require(openings.Count >= 3, "Missing initial weather calls");
        ctx.Require(landingTick >= 0, "No subsequent map opening observed");
        // Simulate a 2,000-tick window already 200 ticks old on arrival.
        stageEnd = landingTick + 1800;
    }

    [Then("the loaded weather choices and ocean inputs are recorded")]
    public static void AuditDefs(PickleContext ctx)
    {
        ctx.Require(ModsConfig.IsActive("aspctt.planetsmithaddonsettlements"), "Missing settlements addon");
        foreach (var w in DefDatabase<WeatherDef>.AllDefs)
        {
            var biomes = DefDatabase<BiomeDef>.AllDefs.Where(b => b.baseWeatherCommonalities?.Any(
                r => r.weather == w && r.commonality > 0) == true).Select(b => b.defName);
            var mutators = DefDatabase<TileMutatorDef>.AllDefs.Where(m => m.weathersToAffect?.Contains(w) == true)
                .Select(m => $"{m.defName}:{m.weatherFrequencyOffset}x{m.weatherFrequencyFactor}");
            Log.Message($"[Storm def] {w.defName} {w.modContentPack.PackageId} {w.temperatureRange} " +
                $"repeat={w.repeatable} early={(int)w.favorability >= 2} rate={w.rainRate} tier={w.minMonolithLevel} " +
                $"block={w.preventsShuttleLaunch} wind={w.windSpeedFactor} curve={w.commonalityRainfallFactor} " +
                $"mut={string.Join(",", mutators)} biomes={string.Join(",", biomes)}");
        }
        foreach (var group in Find.WorldGrid.Surface.Tiles.Where(t => t.WaterCovered).GroupBy(t => t.PrimaryBiome.defName))
        {
            var ids = group.Select(t => t.tile.tileId).ToArray();
            string Range(float[] values) => $"{ids.Min(i => values[i])}..{ids.Max(i => values[i])}";
            Log.Message($"[Storm audit] {group.Key} n={ids.Length} width={PlanetsmithClimateCache.TileScale.Width} " +
                $"temp={group.Min(t => t.temperature)}..{group.Max(t => t.temperature)} " +
                $"winter={Range(PlanetsmithClimateCache.WinterMinimumTemperature!)} summer={Range(PlanetsmithClimateCache.SummerMaximumTemperature!)} " +
                $"coast={Range(PlanetsmithClimateCache.CoastalAnomaly!)} monsoon={Range(PlanetsmithClimateCache.MonsoonStrength!)}");
        }
    }

    // Emulate an already-running regional window. No state on the map, no new random draw.
    private static bool TryWindow(Map map, string planned = "Rain")
    {
        if (!UnityData.IsInMainThread) return false;
        int left = stageEnd - Find.TickManager.TicksGame;
        if (left <= 0 || TutorSystem.TutorialMode || map.gameConditionManager.BrightnessChanging ||
            Settings.Preset == WeatherPreset.ApiOnly || map.weatherDecider.ForcedWeather != null ||
            map.fireWatcher.LargeFireDangerPresent || map.gameConditionManager.ActiveConditions.Any(c => c.def.preventRain) ||
            Find.TickManager.TicksGame < (int)rainAllowedAgain.GetValue(map.weatherDecider)!) return false;
        var target = AccessTools.Method(typeof(WeatherDecider), nameof(WeatherDecider.WeatherDeciderTick));
        if (Harmony.GetPatchInfo(target)?.Owners.Any(o => o != AuditId && o != RuntimeId) == true) return false;
        var wetStage = DefDatabase<WeatherDef>.GetNamed(planned);
        if (!wetStage.temperatureRange.Includes(map.mapTemperature.OutdoorTemp)) return false;
        if (map.weatherManager.curWeather != wetStage)
        {
            wetChecks.Add(wetStage.defName);
            float weight = Unpatched(map.weatherDecider, wetStage);
            if (!float.IsFinite(weight) || weight <= 0) return false;
            map.weatherManager.TransitionTo(wetStage);
        }
        StageDuration(map.weatherDecider) = map.weatherManager.curWeatherAge + left - 1;
        return true;
    }

    private static void OtherTickOwner() { }

    [Then("the storm probe respects settings and a competing hook")]
    public static void CheckVetoes(PickleContext ctx)
    {
        var map = Find.Maps[1];
        ctx.Require(map != Find.CurrentMap, "Expected a background landing");
        ctx.Assert(TryWindow(map) && StageDuration(map.weatherDecider) - map.weatherManager.curWeatherAge + 1 ==
            stageEnd - Find.TickManager.TicksGame, "Landing failed to join the remaining stage");
        map.weatherManager.TransitionTo(WeatherDefOf.Clear);
        var tick = AccessTools.Method(typeof(WeatherDecider), nameof(WeatherDecider.WeatherDeciderTick));
        var other = new Harmony(AuditId + ".foreign");
        Settings.ApplyPreset(WeatherPreset.ApiOnly);
        try
        {
            ctx.Assert(!TryWindow(map), "API-only entered a storm");
            Settings.ApplyPreset(WeatherPreset.Balanced);
            other.Patch(tick, postfix: new HarmonyMethod(typeof(WeatherOddsSteps), nameof(OtherTickOwner)));
            ctx.Assert(!TryWindow(map), "A competing hook did not veto the probe");
        }
        finally
        {
            other.Unpatch(tick, HarmonyPatchType.Postfix, other.Id);
            Settings.ApplyPreset(WeatherPreset.Balanced);
        }
        int now = Find.TickManager.TicksGame;
        map.weatherDecider.DisableRainFor(1);
        ctx.Assert(!TryWindow(map) && map.weatherManager.curWeather == WeatherDefOf.Clear, "Rain lockout bypassed");
        Find.TickManager.DoSingleTick();
        ctx.Assert(TryWindow(map) && StageDuration(map.weatherDecider) == stageEnd - now - 2, "Late entry extended event");
        for (int i = 0; i < 5; i++) Find.TickManager.DoSingleTick();
        ctx.Assert(TryWindow(map) && map.weatherManager.curWeatherAge == 5, "Same stage restarted");
    }

    private static void Pall(Map map) => Register(map,
        GameConditionMaker.MakeConditionPermanent(DefDatabase<GameConditionDef>.GetNamed("GrayPall")));

    private static void CheckPair(PickleContext ctx, bool join = false)
    {
        var blocked = Find.Maps[0];
        var other = Find.Maps[1];
        ctx.Require(blocked.weatherDecider.ForcedWeather?.defName == "GrayPall", "Lost Gray Pall");
        ctx.Assert(!TryWindow(blocked), "Map-local priority failed");
        if (join) ctx.Assert(TryWindow(other), "Second map failed to enter the stage");
        ctx.Assert(other.weatherManager.curWeather.defName == "Rain" &&
            StageDuration(other.weatherDecider) - other.weatherManager.curWeatherAge + 1 ==
            stageEnd - Find.TickManager.TicksGame, "Unaffected map left schedule");
    }

    [When("Gray Pall precedes a regional stage")]
    public static void BeforePall(PickleContext ctx)
    {
        EnterPall(ctx, true);
    }

    private static void EnterPall(PickleContext ctx, bool before)
    {
        var map = Find.Maps[0];
        if (!before) ctx.Require(map.weatherManager.curWeather.defName == "Rain", "Expected active rain");
        Pall(map);
        CheckPair(ctx, before);
        int start = Find.TickManager.TicksGame;
        for (int i = 0; i < 601 && map.weatherManager.curWeather.defName != "GrayPall"; i++)
            Find.TickManager.DoSingleTick();
        ctx.Assert(map.weatherManager.curWeather.defName == "GrayPall", "Forced weather missed transition");
        CheckPair(ctx);
        Log.Message($"[Storm audit] Gray Pall before={before} transition={Find.TickManager.TicksGame - start} ticks");
    }

    private static void ClearPall(Map map) =>
        map.gameConditionManager.ActiveConditions.Single(c => c.def.defName == "GrayPall").End();

    [Then("only the remainder resumes after Gray Pall")]
    public static void AfterPall(PickleContext ctx)
    {
        CheckPair(ctx);
        var map = Find.Maps[0];
        ClearPall(map);
        Find.TickManager.DoSingleTick();
        ctx.Assert(TryWindow(map) && StageDuration(map.weatherDecider) - map.weatherManager.curWeatherAge + 1 ==
            stageEnd - Find.TickManager.TicksGame, "Clearing failed to join remaining stage");
    }

    [When("Gray Pall interrupts the remaining stage")]
    public static void MidPall(PickleContext ctx)
    {
        EnterPall(ctx, false);
    }

    [Then("an outlasted stage never replays")]
    public static void OutlastPall(PickleContext ctx)
    {
        CheckPair(ctx);
        for (int i = 0; i < 1800 && Find.TickManager.TicksGame < stageEnd; i++) Find.TickManager.DoSingleTick();
        ctx.Require(Find.TickManager.TicksGame == stageEnd, "Regional clock stalled");
        ctx.Assert(Find.Maps[0].weatherManager.curWeather.defName == "GrayPall" &&
            Find.Maps[1].weatherManager.curWeatherAge == 0, "Expected independent expiry");
        ClearPall(Find.Maps[0]);
        ctx.Assert(!TryWindow(Find.Maps[0]) && !TryWindow(Find.Maps[1]), "Expired storm replayed");
    }

    private static float floodTemperature;
    private static void OverrideTemperature(ref float __result) => __result = floodTemperature;

    [Then("the selected world tile changes the river incident season", TimeoutSeconds = 90)]
    public static void CheckRiverSeason(PickleContext ctx)
    {
        var tiles = Find.WorldGrid.Surface.Tiles.OfType<SurfaceTile>();
        var river = tiles.First(t => !t.WaterCovered && !t.Rivers.NullOrEmpty() &&
            t.temperature > 18 && TileFinder.IsValidTileForNewSettlement(t.tile)).tile;
        SettleUtility.AddNewHome(river, Faction.OfPlayer);
        var map = GetOrGenerateMapUtility.GetOrGenerateMap(river, new IntVec3(MapSize, 1, MapSize), null);
        var worker = DefDatabase<IncidentDef>.GetNamed("SeasonalFlooding").Worker;
        var canFire = AccessTools.Method(worker.GetType(), "CanFireNowSub");
        bool Check(Map target) => (bool)canFire.Invoke(worker, [new IncidentParms { target = target }])!;
        bool InSeason(PlanetTile tile) => GenDate.Season(Find.TickManager.TicksGame,
            Find.WorldGrid.LongLatOf(tile)) is Season.Spring or Season.PermanentSummer;
        var selected = Find.WorldSelector.SelectedTile;
        var temp = AccessTools.PropertyGetter(typeof(MapTemperature), nameof(MapTemperature.OutdoorTemp));
        var harmony = new Harmony(AuditId);
        try
        {
            var opposite = tiles.First(t => !t.WaterCovered && InSeason(t.tile) != InSeason(river)).tile;
            Find.WorldSelector.SelectedTile = river;
            float actual = map.mapTemperature.OutdoorTemp;
            ctx.Require(actual >= -7, $"Cold river {actual}");
            ctx.Assert(Check(map) == InSeason(river), "Wrong home season");
            Find.WorldSelector.SelectedTile = opposite;
            ctx.Assert(Check(map) != InSeason(river), "Selection did not reverse season");
            Find.WorldSelector.SelectedTile = InSeason(river) ? river : opposite;
            floodTemperature = -7f;
            harmony.Patch(temp, postfix: new HarmonyMethod(typeof(WeatherOddsSteps), nameof(OverrideTemperature)));
            ctx.Assert(Check(map), "Exactly -7 rejected");
            floodTemperature = -7.01f;
            ctx.Assert(!Check(map), "Cold river accepted");
            floodTemperature = 20f;
            var noRiver = Find.Maps.FirstOrDefault(m => m.TileInfo is SurfaceTile st && st.Rivers.NullOrEmpty());
            ctx.Require(noRiver != null, "Need a riverless control");
            ctx.Assert(!Check(noRiver!), "Riverless target accepted");
            Log.Message($"[Storm audit] river {river} {Find.WorldGrid.LongLatOf(river)} {actual} C home={InSeason(river)} other={opposite} {Find.WorldGrid.LongLatOf(opposite)} " +
                $"season={InSeason(opposite)} noRiver={noRiver!.Tile} -7 accepted -7.01 rejected");
        }
        finally
        {
            harmony.Unpatch(temp, HarmonyPatchType.Postfix, AuditId);
            Find.WorldSelector.SelectedTile = selected;
        }
    }

    [Then("torrential water spreads from river and lake but skips sea")]
    public static void CheckSources(PickleContext ctx)
    {
        var map = Find.Maps[0];
        var rain = DefDatabase<WeatherDef>.GetNamed("TorrentialRain");
        var spread = AccessTools.Method(typeof(Flood), "SpreadFlood", Type.EmptyTypes);
        // Isolate one shoreline at a time on a disposable fixture. Exercise game classification and spread.
        var center = map.AllCells.First(c => c.x > 8 && c.z > 8 && c.x < MapSize - 8 && c.z < MapSize - 8 &&
            !c.Roofed(map) && GenAdj.CardinalDirections.All(d => (c + d).GetEdifice(map) == null));
        foreach (string source in new[] { "WaterOceanShallow", "WaterMovingShallow", "WaterShallow" })
        {
            foreach (var d in GenAdj.CardinalDirections)
            {
                map.terrainGrid.SetTerrain(center + d, TerrainDefOf.Soil);
                map.terrainGrid.RemoveTempTerrain(center + d);
            }
            map.terrainGrid.SetTerrain(center, DefDatabase<TerrainDef>.GetNamed(source));
            map.waterBodyTracker = new WaterBodyTracker(map);
            map.waterBodyTracker.ConstructBodies();
            map.waterBodyTracker.Bodies.RemoveAll(b => !b.cells.Contains(center));
            var body = map.waterBodyTracker.Bodies.Single();
            body.cells.Clear();
            body.cells.Add(center);
            map.weatherManager.TransitionTo(rain);
            var flood = map.listerThings.ThingsOfDef(ThingDefOf.TorrentialRainFlood).SingleOrDefault();
            if (flood != null) spread.Invoke(flood, null);
            int wet = GenAdj.CardinalDirections.Count(d => map.terrainGrid.TempTerrainAt(center + d) == TerrainDefOf.ShallowFloodwater);
            Log.Message($"[Storm audit] {source} {body.waterBodyType} flood={flood != null} wet={wet}");
            ctx.Assert(source == "WaterOceanShallow" ? flood == null && wet == 0 : flood != null && wet > 0,
                $"Unexpected spread from {source}");
            map.weatherManager.TransitionTo(WeatherDefOf.Clear);
        }
    }
}
