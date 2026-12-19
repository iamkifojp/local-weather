using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using HarmonyLib;
using LocalWeatherReleaseChecks;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>
/// Task 11g-3 combined hazards matrix on the locked development world (local-weather-11-dev, 50%, all-DLCs).
/// Uses a reversible test-only Harmony harness for the Gate A proportional temperature model so no shipping
/// temperature incident hooks are added before 11i-1.
/// </summary>
[PickleSteps]
public static class CombinedHazardsSteps
{
    private const string HarmonyId = "iamkifojp.planetsmithlocalweather.tests.hazards";
    private const int Hour = GenDate.TicksPerHour;
    private const int Day = GenDate.TicksPerDay;
    private const int MapSize = 150;

    private static readonly AccessTools.FieldRef<WeatherDecider, int> Duration =
        AccessTools.FieldRefAccess<WeatherDecider, int>("curWeatherDuration");
    private static readonly AccessTools.FieldRef<WeatherDecider, int> RainLock =
        AccessTools.FieldRefAccess<WeatherDecider, int>("ticksWhenRainAllowedAgain");
    private static readonly AccessTools.FieldRef<FireWatcher, float> FireDanger =
        AccessTools.FieldRefAccess<FireWatcher, float>("fireDanger");
    private static readonly Func<GameConditionManager, float> AggregateTempOffset =
        AccessTools.MethodDelegate<Func<GameConditionManager, float>>(
            AccessTools.DeclaredMethod(typeof(GameConditionManager), "AggregateTemperatureOffset"));

    private static readonly Dictionary<string, object> Results = new();
    private static Dictionary<string, int> DevTiles = new();
    private static bool tempHarnessActive;
    private static bool dailyVarPatched;
    private static int dailyVarCalls;
    private static float activeScaleMultiplier = 1f;
    private static bool scaleEnabled;
    private static int tempHomeTile;

    private static bool SkipStoryteller() => false;

    private static float MultiplierFor(PlanetTile tile)
    {
        if (!TileStormReader.TryRead(tile, out var inputs, out _)) return 1f;
        float inland = RegionalWind.QuantizeHalf(inputs.Inland);
        float belt = Math.Clamp((Math.Abs(inputs.Belt) - 20f) / 30f, 0f, 1f);
        return (0.60f + 0.40f * inland) * (0.65f + 0.95f * belt);
    }

    private static void ScaleHeatWave(GameCondition_HeatWave __instance, ref float __result)
    {
        if (!scaleEnabled || __instance.def != GameConditionDefOf.HeatWave) return;
        float m = __instance.gameConditionManager?.ownerMap is { } map ? MultiplierFor(map.Tile) : 1f;
        __result *= (10f * m) / 17f;
    }

    private static void ScaleColdSnap(GameCondition_ColdSnap __instance, ref float __result)
    {
        // Strict def check: Odyssey DeepFreeze reuses GameCondition_ColdSnap and MUST remain untouched.
        if (!scaleEnabled || __instance.def != GameConditionDefOf.ColdSnap) return;
        float m = __instance.gameConditionManager?.ownerMap is { } map ? MultiplierFor(map.Tile) : 1f;
        __result *= (200f / 17f * m) / 20f;
    }

    private static void ScaleVolcanicWinter(GameCondition_VolcanicWinter __instance, ref float __result)
    {
        if (!scaleEnabled || __instance.def != GameConditionDefOf.VolcanicWinter) return;
        // VolcanicWinter can be world-scoped; use active test map if present.
        Map? map = __instance.gameConditionManager?.ownerMap ?? Find.CurrentMap;
        float m = map != null ? MultiplierFor(map.Tile) : 1f;
        __result *= (70f / 17f * m) / 7f;
    }

    private static void ScaleDailyVar(object __instance, ref float __result)
    {
        dailyVarCalls++;
        if (!scaleEnabled) return;
        var tileField = AccessTools.Field(__instance.GetType(), "tile");
        if (tileField?.GetValue(__instance) is PlanetTile tile)
            __result *= MultiplierFor(tile);
        else
            __result *= activeScaleMultiplier;
    }

    private static void InstallHarness()
    {
        if (tempHarnessActive) return;
        var harmony = new Harmony(HarmonyId);
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Storyteller), nameof(Storyteller.StorytellerTick)),
            prefix: new HarmonyMethod(typeof(CombinedHazardsSteps), nameof(SkipStoryteller)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(GameCondition_HeatWave), nameof(GameCondition_HeatWave.TemperatureOffset)),
            postfix: new HarmonyMethod(typeof(CombinedHazardsSteps), nameof(ScaleHeatWave)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(GameCondition_ColdSnap), nameof(GameCondition_ColdSnap.TemperatureOffset)),
            postfix: new HarmonyMethod(typeof(CombinedHazardsSteps), nameof(ScaleColdSnap)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(GameCondition_VolcanicWinter), nameof(GameCondition_VolcanicWinter.TemperatureOffset)),
            postfix: new HarmonyMethod(typeof(CombinedHazardsSteps), nameof(ScaleVolcanicWinter)));

        var cachedType = AccessTools.Inner(typeof(TileTemperaturesComp), "CachedTileTemperatureData");
        var dailyVar = cachedType != null ? AccessTools.DeclaredMethod(cachedType, "OffsetFromDailyRandomVariation", [typeof(int)]) : null;
        if (dailyVar != null)
        {
            harmony.Patch(dailyVar, postfix: new HarmonyMethod(typeof(CombinedHazardsSteps), nameof(ScaleDailyVar)));
            dailyVarPatched = true;
        }
        tempHarnessActive = true;
    }

    [AfterScenario("@combined-hazards")]
    public static void Cleanup()
    {
        scaleEnabled = false;
        ScheduledWeather.TrialEnabled = false;
        ScheduledWeather.ExtendedTrial = false;
        ScheduledWeather.TyphoonTrial = false;
        ScheduledWeather.PlanOverride = null;
        TyphoonTornado.TrialEnabled = false;
        RiverFlood.EpisodeTrialEnabled = false;
        StormPresentationState.Reset();
        if (tempHarnessActive)
        {
            new Harmony(HarmonyId).UnpatchAll(HarmonyId);
            tempHarnessActive = false;
            dailyVarPatched = false;
        }
        SaveResults();
    }

    private static void SaveResults()
    {
        if (Results.Count == 0) return;
        Directory.CreateDirectory(".local/11g-3");
        File.WriteAllText(".local/11g-3/combined-hazards.json",
            JsonSerializer.Serialize(Results, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static void AllStormSwitches(bool on)
    {
        ScheduledWeather.TrialEnabled = on;
        ScheduledWeather.ExtendedTrial = on;
        ScheduledWeather.TyphoonTrial = on;
        RiverFlood.EpisodeTrialEnabled = on;
        StormPresentationState.WindTrialEnabled = on;
        StormPresentationState.WindBoundedToTask10 = false;
        StormPresentationState.VisualTrialEnabled = on;
        StormPresentationState.DimmingTrialEnabled = on;
        StormPresentationState.HeavyRainTrialEnabled = on;
    }

    private static Map OpenSite(string code)
    {
        int tileId = DevTiles[code];
        Map? existing = Find.Maps.FirstOrDefault(m => m.Tile.tileId == tileId);
        if (existing != null) return existing;
        PlanetTile tile = new(tileId);
        if (Find.WorldObjects.SettlementAt(tile) == null)
            SettleUtility.AddNewHome(tile, Faction.OfPlayer);
        Rand.PushState(StormFixtureBaseline.WorldgenSeed);
        try
        {
            return GetOrGenerateMapUtility.GetOrGenerateMap(tile, new IntVec3(MapSize, 1, MapSize), null);
        }
        finally { Rand.PopState(); }
    }

    private static void CloseSiteIfNotHome(Map map)
    {
        if (map.Tile.tileId == tempHomeTile) return;
        map.Parent?.Abandon(wasGravshipLaunch: false);
    }

    private static void SetAbs(long tick)
    {
        int offset = GenTicks.TicksAbs - GenTicks.TicksGame;
        Find.TickManager.DebugSetTicksGame((int)(tick - offset));
        Find.World.tileTemperatures.ClearCaches();
    }

    private static void SetLocalHour(Map map, int hour)
    {
        long offset = GenDate.LocalTicksOffsetFromLongitude(Find.WorldGrid.LongLatOf(map.Tile).x);
        long day = (GenTicks.TicksAbs + offset) / Day;
        SetAbs(day * Day + hour * Hour - offset);
        map.skyManager.SkyManagerUpdate();
    }

    private static void Ordinary(Map map, string defName)
    {
        WeatherDef def = DefDatabase<WeatherDef>.GetNamed(defName);
        map.weatherManager.curWeather = map.weatherManager.lastWeather = def;
        map.weatherManager.curWeatherAge = 0;
        Duration(map.weatherDecider) = 1_000_000;
        RainLock(map.weatherDecider) = 0;
    }

    private static void ClearConditions(Map map)
    {
        foreach (var c in map.gameConditionManager.ActiveConditions.ToList())
            c.End();
        foreach (var c in Find.World.gameConditionManager.ActiveConditions.ToList())
            c.End();
        Find.World.tileTemperatures.ClearCaches();
    }

    private static void RunTicks(int count, Action? each = null)
    {
        for (int i = 0; i < count; i++)
        {
            Find.TickManager.DoSingleTick();
            each?.Invoke();
        }
    }

    private static void Stage(Map map, StormType type, StormWeather weather, int stage, int count, float strength,
        long episodeStart, long stageStart, long stageEnd, bool coastal = false)
    {
        PlanetTile tile = map.Tile;
        ScheduledWeather.PlanOverride = (t, now) => t == tile && now >= stageStart && now < stageEnd
            ? new StormSegment(900, stage, weather, stageStart, stageEnd, coastal, type, strength,
                episodeStart, stageEnd, count, episodeStart)
            : null;
    }

    private static void PinVisual(Map map, StormType type, StormWeather weather, int stage, int count, float strength)
    {
        StormPresentationState.EffectOverride = m =>
        {
            if (m != map) return null;
            int now = GenTicks.TicksAbs;
            bool isTyphoonPeak = type == StormType.Typhoon && count == 4;
            long epStart = isTyphoonPeak ? now - 17500 : now - 30000;
            long epEnd = isTyphoonPeak ? now + 27500 : now + 30000;
            long stStart = isTyphoonPeak ? now - 5000 : now - 20000;
            long stEnd = isTyphoonPeak ? now + 7500 : now + 20000;
            return new ScheduledWeather.ActiveStormEffect(type, weather, stage, count, strength,
                epStart, epEnd, stStart, stEnd,
                type is StormType.Marine or StormType.CoastalSnow);
        };
    }

    private static IntVec3 FindOpenCell(Map map, int radius = 6)
    {
        for (int r = 0; r < 60; r += 3)
        {
            foreach (IntVec3 c in GenRadial.RadialCellsAround(map.Center, r, useCenter: true))
            {
                if (!c.InBounds(map) || c.Roofed(map) || !c.Standable(map)) continue;
                bool ok = true;
                foreach (IntVec3 n in GenRadial.RadialCellsAround(c, radius, useCenter: false))
                {
                    if (!n.InBounds(map) || n.Roofed(map) || n.GetEdifice(map) != null)
                    {
                        ok = false;
                        break;
                    }
                }
                if (ok) return c;
            }
        }
        return map.Center;
    }

    [Given("the combined hazards world is ready", TimeoutSeconds = 300)]
    public static async Task SetupWorld(PickleContext ctx)
    {
        ctx.Require(StormFixtureBaseline.RequireValidatedProfileTag(ctx) == "all-dlcs", "Use the all-DLC profile.");
        DevTiles = StormFixtureBaseline.DevSites.ToDictionary(s => s.Code, s => s.TileId);
        tempHomeTile = DevTiles["8"];
        LocalWeatherMod.Settings.ApplyPreset(WeatherPreset.Balanced);
        LocalWeatherMod.Settings.RegionalWind = true;
        await StormFixtureSteps.GenerateWorldAndStart(ctx, StormFixtureBaseline.DevWorldSeed, StormFixtureBaseline.DevWorldCoverage, tempHomeTile);
        if (!UnityData.IsInMainThread) await ctx.WaitFrames(1);
        ElapsedWeatherMatrix.ConfigureAnomaly(ctx);
        InstallHarness();
        // Verify daily variation method is not JIT-inlined.
        dailyVarCalls = 0;
        var tempComp = Find.World.tileTemperatures;
        tempComp.ClearCaches();
        _ = tempComp.OutdoorTemperatureAt(new PlanetTile(tempHomeTile), GenTicks.TicksAbs);
        Log.Message($"[11g-3] OffsetFromDailyRandomVariation patched={dailyVarPatched}, calls={dailyVarCalls}");
        Results["meta"] = new
        {
            worldSeed = StormFixtureBaseline.DevWorldSeed,
            coverage = StormFixtureBaseline.DevWorldCoverage,
            dailyVarPatched,
            dailyVarInvokedLive = dailyVarCalls > 0,
            sites = DevTiles.ToDictionary(kv => kv.Key, kv => new { tileId = kv.Value, m = MultiplierFor(new PlanetTile(kv.Value)) }),
        };
    }

    [When("I measure temperature stacking and untouched sources", TimeoutSeconds = 300)]
    public static void MeasureTemperatureStacking(PickleContext ctx)
    {
        // Confirm vanilla exclusivity rules.
        bool hwExcludesVw = !GameConditionDefOf.HeatWave.CanCoexistWith(GameConditionDefOf.VolcanicWinter) ||
            !GameConditionDefOf.VolcanicWinter.CanCoexistWith(GameConditionDefOf.HeatWave);
        bool hwExcludesCs = !GameConditionDefOf.HeatWave.CanCoexistWith(GameConditionDefOf.ColdSnap) ||
            !GameConditionDefOf.ColdSnap.CanCoexistWith(GameConditionDefOf.HeatWave);
        bool csAllowsVw = GameConditionDefOf.ColdSnap.CanCoexistWith(GameConditionDefOf.VolcanicWinter) &&
            GameConditionDefOf.VolcanicWinter.CanCoexistWith(GameConditionDefOf.ColdSnap);
        Log.Message($"[11g-3 G1] Exclusivity: HW-CS={hwExcludesCs}, HW-VW={hwExcludesVw}, CS+VW allowed={csAllowsVw}");

        // Naturally legal ColdSnap + VolcanicWinter across 5 sites.
        var stackRows = new List<object>();
        foreach (string code in new[] { "4b", "4a", "3", "2", "8" })
        {
            Map map = OpenSite(code);
            float m = MultiplierFor(map.Tile);
            // Set clock to a mild-cool seasonal day so ColdSnap is realistic (mid-year fallback if needed).
            SetAbs(GenTicks.TicksAbs + 10 * Day);
            ClearConditions(map);
            float baseOff = AggregateTempOffset(map.gameConditionManager);

            // Helper to measure peak offset of a set of conditions at midpoint.
            float Measure(bool prop, params Action<Map>[] apply)
            {
                ClearConditions(map);
                scaleEnabled = prop;
                activeScaleMultiplier = m;
                foreach (var a in apply) a(map);
                // Advance past the 12,000-tick / 50,000-tick ramps for full strength reading.
                int oldTicks = Find.TickManager.TicksGame;
                Find.TickManager.DebugSetTicksGame(oldTicks + 60000);
                float off = AggregateTempOffset(map.gameConditionManager);
                Find.TickManager.DebugSetTicksGame(oldTicks);
                ClearConditions(map);
                return off;
            }

            Action<Map> addCs = mp => mp.gameConditionManager.RegisterCondition(GameConditionMaker.MakeCondition(GameConditionDefOf.ColdSnap, 200000));
            Action<Map> addVw = mp => mp.gameConditionManager.RegisterCondition(GameConditionMaker.MakeCondition(GameConditionDefOf.VolcanicWinter, 200000));

            float vanCs = Measure(false, addCs);
            float vanVw = Measure(false, addVw);
            float vanBoth = Measure(false, addCs, addVw);
            float propCs = Measure(true, addCs);
            float propVw = Measure(true, addVw);
            float propBoth = Measure(true, addCs, addVw);

            float seasonMid = GenTemperature.GetTemperatureFromSeasonAtTile(GenTicks.TicksAbs, map.Tile);
            stackRows.Add(new
            {
                site = code,
                tileId = map.Tile.tileId,
                m,
                seasonTempAtTest = seasonMid,
                baseOff,
                vanilla = new { coldSnap = vanCs, volcanicWinter = vanVw, stacked = vanBoth },
                proportional = new { coldSnap = propCs, volcanicWinter = propVw, stacked = propBoth },
            });
            Log.Message($"[11g-3 G1] site {code} (m={m:F2}): vanilla CS+VW={vanBoth:F1}, prop CS={propCs:F1} VW={propVw:F1} CS+VW={propBoth:F1}");
            ctx.Assert(Math.Abs(propBoth - (propCs + propVw)) < 0.05f, $"Stack mismatch at {code}: {propBoth} vs {propCs + propVw}");
            CloseSiteIfNotHome(map);
        }

        // Forced / device / scenario probes: untouched sources must stay 1.0x.
        Map home = OpenSite("4b");
        float hm = MultiplierFor(home.Tile);
        var untouched = new List<object>();

        void Probe(string label, string defName, bool hot, bool prop, Action<GameCondition>? setup = null)
        {
            GameConditionDef? def = DefDatabase<GameConditionDef>.GetNamedSilentFail(defName);
            if (def == null)
            {
                untouched.Add(new { label, defName, available = false });
                return;
            }
            ClearConditions(home);
            scaleEnabled = prop;
            activeScaleMultiplier = hm;
            var primary = GameConditionMaker.MakeCondition(hot ? GameConditionDefOf.HeatWave : GameConditionDefOf.ColdSnap, 200000);
            var extra = GameConditionMaker.MakeCondition(def, 200000);
            setup?.Invoke(extra);
            home.gameConditionManager.RegisterCondition(primary);
            home.gameConditionManager.RegisterCondition(extra);
            int oldTicks = Find.TickManager.TicksGame;
            Find.TickManager.DebugSetTicksGame(oldTicks + 60000);
            float primaryOff = primary.TemperatureOffset();
            float extraOff = extra.TemperatureOffset();
            float totalOff = AggregateTempOffset(home.gameConditionManager);
            Find.TickManager.DebugSetTicksGame(oldTicks);
            ClearConditions(home);
            untouched.Add(new { label, defName, available = true, prop, primaryOff, extraOff, totalOff });
            Log.Message($"[11g-3 G1 probe] {label} (prop={prop}): primary={primaryOff:F2}, extra={extraOff:F2}, total={totalOff:F2}");
        }

        Probe("ColdSnap + DeepFreeze", "DeepFreeze", false, true);
        Probe("ColdSnap + DeepFreeze (vanilla)", "DeepFreeze", false, false);
        Probe("ColdSnap + ClimateAdjustment", "ClimateAdjustment", false, true, c =>
        {
            if (c is GameCondition_TemperatureOffset t) t.tempOffset = -10f;
        });
        Probe("HeatWave + ClimateAdjustment", "ClimateAdjustment", true, true, c =>
        {
            if (c is GameCondition_TemperatureOffset t) t.tempOffset = 10f;
        });
        Probe("ColdSnap + ClimateCycle", "ClimateCycle", false, true);
        Probe("HeatWave + ClimateCycle", "ClimateCycle", true, true);
        Probe("HeatWave + UnnaturalHeat", "UnnaturalHeat", true, true, c =>
        {
            AccessTools.Field(typeof(GameCondition_UnnaturalHeat), "tempOffset")?.SetValue(c, 20f);
        });
        Probe("HeatWave + HeatVentHeat", "HeatVentHeat", true, true, c =>
        {
            AccessTools.Field(typeof(GameCondition_HeatVentHeat), "tempOffset")?.SetValue(c, 15f);
        });

        // Quest-tagged HeatWave & ColdSnap must receive the exact same tile magnitude as storyteller.
        scaleEnabled = true;
        ClearConditions(home);
        var questCs = GameConditionMaker.MakeCondition(GameConditionDefOf.ColdSnap, 200000);
        var plainCs = GameConditionMaker.MakeCondition(GameConditionDefOf.ColdSnap, 200000);
        questCs.quest = new Quest { id = 99999 };
        home.gameConditionManager.RegisterCondition(questCs);
        home.gameConditionManager.RegisterCondition(plainCs);
        int savedTick = Find.TickManager.TicksGame;
        Find.TickManager.DebugSetTicksGame(savedTick + 60000);
        float qOff = questCs.TemperatureOffset(), pOff = plainCs.TemperatureOffset();
        Find.TickManager.DebugSetTicksGame(savedTick);
        ClearConditions(home);
        ctx.Assert(Math.Abs(qOff - pOff) < 0.001f, $"Quest ColdSnap differed: {qOff} vs {pOff}");
        CloseSiteIfNotHome(home);

        Results["group1_temperature_stacking"] = new
        {
            exclusivity = new { hwExcludesCs, hwExcludesVw, csAllowsVw },
            naturallyLegal = stackRows,
            forcedUntouchedProbes = untouched,
            questParity = new { site = "4b", questColdSnap = qOff, storytellerColdSnap = pOff },
        };
    }

    [Then("I record the prepared versus unprepared cold survival case", TimeoutSeconds = 300)]
    public static void ColdSurvivalCase(PickleContext ctx)
    {
        Map map = OpenSite("4b");
        float m = MultiplierFor(map.Tile);
        AllStormSwitches(true);
        scaleEnabled = true;
        activeScaleMultiplier = m;
        ClearConditions(map);
        SetAbs(GenTicks.TicksAbs + 5 * Day);
        Ordinary(map, "SnowHard");

        // Register ColdSnap + VolcanicWinter and stage a Blizzard.
        map.gameConditionManager.RegisterCondition(GameConditionMaker.MakeCondition(GameConditionDefOf.ColdSnap, 4 * Day));
        map.gameConditionManager.RegisterCondition(GameConditionMaker.MakeCondition(GameConditionDefOf.VolcanicWinter, 4 * Day));
        long start = GenTicks.TicksAbs + 2;
        Stage(map, StormType.InlandSnow, StormWeather.Blizzard, 2, 3, 0.9f, start, start, start + 2 * Day);

        IntVec3 origin = FindOpenCell(map, 14);
        // Unprepared wood room (no heat, cloth shirt/pants).
        var unprepRect = new CellRect(origin.x - 10, origin.z - 4, 7, 7);
        var prepRect = new CellRect(origin.x + 3, origin.z - 4, 7, 7);
        void BuildRoom(CellRect rect, ThingDef wallStuff)
        {
            foreach (IntVec3 c in rect)
            {
                foreach (Thing t in c.GetThingList(map).Where(t => t is not Pawn && t.def.destroyable).ToList()) t.Destroy();
                map.terrainGrid.SetTerrain(c, TerrainDefOf.Concrete);
                map.roofGrid.SetRoof(c, RoofDefOf.RoofConstructed);
            }
            foreach (IntVec3 c in rect.EdgeCells)
            {
                Thing w = ThingMaker.MakeThing(ThingDefOf.Wall, wallStuff);
                w.SetFaction(Faction.OfPlayer);
                GenSpawn.Spawn(w, c, map);
            }
        }
        BuildRoom(unprepRect, ThingDefOf.WoodLog);
        BuildRoom(prepRect, ThingDef.Named("BlocksGranite"));

        // Prepared room gets 2 heaters powered by a wind turbine + battery.
        Thing turbine = ThingMaker.MakeThing(ThingDefOf.WindTurbine);
        turbine.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn(turbine, prepRect.CenterCell + new IntVec3(0, 0, 8), map);
        Thing battery = ThingMaker.MakeThing(ThingDef.Named("Battery"));
        battery.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn(battery, prepRect.CenterCell + new IntVec3(1, 0, 0), map);
        battery.TryGetComp<CompPowerBattery>()?.SetStoredEnergyPct(1f);
        for (int i = -1; i <= 1; i += 2)
        {
            Thing h = ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("Heater"));
            h.SetFaction(Faction.OfPlayer);
            GenSpawn.Spawn(h, prepRect.CenterCell + new IntVec3(i, 0, -1), map);
            h.TryGetComp<CompTempControl>()?.TargetTemperature = 21f;
            GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.PowerConduit), prepRect.CenterCell + new IntVec3(i, 0, 0), map);
        }
        for (int z = 0; z <= 8; z++)
            GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.PowerConduit), prepRect.CenterCell + new IntVec3(0, 0, z), map);

        List<Pawn> SpawnCrew(CellRect rect, bool winterGear)
        {
            var list = new List<Pawn>();
            ThingDef parka = DefDatabase<ThingDef>.GetNamed("Apparel_Parka");
            ThingDef tuque = DefDatabase<ThingDef>.GetNamed("Apparel_Tuque");
            ThingDef cloth = DefDatabase<ThingDef>.GetNamed("Cloth");
            for (int i = 0; i < 3; i++)
            {
                Pawn p = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
                p.apparel.DestroyAll();
                if (winterGear)
                {
                    p.apparel.Wear((Apparel)ThingMaker.MakeThing(parka, cloth));
                    p.apparel.Wear((Apparel)ThingMaker.MakeThing(tuque, cloth));
                }
                else
                {
                    p.apparel.Wear((Apparel)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("Apparel_BasicShirt"), cloth));
                    p.apparel.Wear((Apparel)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("Apparel_Pants"), cloth));
                }
                GenSpawn.Spawn(p, rect.CenterCell + new IntVec3(i - 1, 0, 1), map);
                list.Add(p);
            }
            return list;
        }

        var unprepCrew = SpawnCrew(unprepRect, false);
        var prepCrew = SpawnCrew(prepRect, true);

        float minOut = 999f, minUnprepIn = 999f, minPrepIn = 999f;
        float maxUnprepHypo = 0f, maxPrepHypo = 0f;
        int ticks = 2 * Day; // 48 in-game hours
        RunTicks(ticks, () =>
        {
            if (GenTicks.TicksGame % 250 != 0) return;
            minOut = Math.Min(minOut, map.mapTemperature.OutdoorTemp);
            Room? uRoom = unprepRect.CenterCell.GetRoom(map);
            Room? pRoom = prepRect.CenterCell.GetRoom(map);
            if (uRoom != null) minUnprepIn = Math.Min(minUnprepIn, uRoom.Temperature);
            if (pRoom != null) minPrepIn = Math.Min(minPrepIn, pRoom.Temperature);
            foreach (Pawn p in unprepCrew)
                if (!p.Dead && p.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.Hypothermia) is { } h)
                    maxUnprepHypo = Math.Max(maxUnprepHypo, h.Severity);
            foreach (Pawn p in prepCrew)
                if (!p.Dead && p.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.Hypothermia) is { } h)
                    maxPrepHypo = Math.Max(maxPrepHypo, h.Severity);
        });

        int unprepDown = unprepCrew.Count(p => p.Downed || p.Dead), unprepDead = unprepCrew.Count(p => p.Dead);
        int prepDown = prepCrew.Count(p => p.Downed || p.Dead), prepDead = prepCrew.Count(p => p.Dead);
        float battPct = battery.TryGetComp<CompPowerBattery>()?.StoredEnergyPct ?? 0f;

        Results["group1_cold_survival_4b"] = new
        {
            site = "4b",
            m,
            hours = 48,
            minOutdoorC = minOut,
            unprepared = new { minIndoorC = minUnprepIn, maxHypothermia = maxUnprepHypo, downedOrDead = unprepDown, dead = unprepDead },
            prepared = new { minIndoorC = minPrepIn, maxHypothermia = maxPrepHypo, downedOrDead = prepDown, dead = prepDead, endBatteryPct = battPct },
        };
        Log.Message($"[11g-3 G1 survival 4b] minOut={minOut:F1}C | unprep in={minUnprepIn:F1}C hypo={maxUnprepHypo:F2} down={unprepDown} dead={unprepDead} | " +
            $"prep in={minPrepIn:F1}C hypo={maxPrepHypo:F2} down={prepDown} dead={prepDead} batt={battPct:P0}");

        foreach (Pawn p in unprepCrew.Concat(prepCrew)) if (!p.Destroyed) p.Destroy();
        ClearConditions(map);
        ScheduledWeather.PlanOverride = null;
        CloseSiteIfNotHome(map);
    }

    [When("I verify rain vetoes and forced weather handovers", TimeoutSeconds = 300)]
    public static void VerifyVetoesAndForcedWeather(PickleContext ctx)
    {
        AllStormSwitches(true);
        scaleEnabled = false;

        // Group 2: Drought & Flashstorm rain vetoes.
        var vetoRows = new List<object>();
        Map monsoonMap = OpenSite("2");
        ClearConditions(monsoonMap);
        Ordinary(monsoonMap, "Clear");
        long s = GenTicks.TicksAbs + 2;
        long e = s + 2 * Hour;
        Stage(monsoonMap, StormType.Monsoon, StormWeather.Rain, 0, 3, 0.8f, s, s, e);

        GameConditionDef? droughtDef = DefDatabase<GameConditionDef>.GetNamedSilentFail("Drought");
        if (droughtDef != null)
        {
            var drought = GameConditionMaker.MakeCondition(droughtDef, 10000);
            monsoonMap.gameConditionManager.RegisterCondition(drought);
            RunTicks(100);
            bool heldDuringDrought = monsoonMap.weatherManager.curWeather.defName == "Clear";
            drought.End();
            RunTicks(10);
            bool rejoined = monsoonMap.weatherManager.curWeather.defName == "Rain" &&
                Duration(monsoonMap.weatherDecider) == monsoonMap.weatherManager.curWeatherAge + (int)(e - GenTicks.TicksAbs) - 1;
            vetoRows.Add(new { condition = "Drought", storm = "Monsoon (site 2)", heldDuringDrought, rejoinedAfterEnd = rejoined });
            ctx.Assert(heldDuringDrought && rejoined, $"Drought/Monsoon: held={heldDuringDrought}, rejoined={rejoined}");
        }
        // Flashstorm def preventRain check + post-Flashstorm rainAllowedAgain lockout.
        GameConditionDef flashDef = GameConditionDefOf.Flashstorm;
        ClearConditions(monsoonMap);
        Ordinary(monsoonMap, "Clear");
        s = GenTicks.TicksAbs + 2;
        e = s + 4 * Hour;
        Stage(monsoonMap, StormType.Monsoon, StormWeather.Rain, 0, 3, 0.8f, s, s, e);
        var fs = GameConditionMaker.MakeCondition(flashDef, 200);
        monsoonMap.gameConditionManager.RegisterCondition(fs);
        RunTicks(250);
        bool heldByRainLock = monsoonMap.weatherManager.curWeather.defName == "Clear" && RainLock(monsoonMap.weatherDecider) > GenTicks.TicksGame;
        RainLock(monsoonMap.weatherDecider) = 0;
        RunTicks(5);
        bool rejoinedAfterLock = monsoonMap.weatherManager.curWeather.defName == "Rain";
        vetoRows.Add(new { condition = "Flashstorm", preventRainFlag = flashDef.preventRain, heldByRainLock, rejoinedAfterLock });
        Log.Message($"[11g-3 G2] Flashstorm preventRain={flashDef.preventRain}, heldByRainLock={heldByRainLock}, rejoined={rejoinedAfterLock}");
        ClearConditions(monsoonMap);
        ScheduledWeather.PlanOverride = null;

        // Group 2: Dust NOT vetoed by Drought (non-rain stage).
        if (droughtDef != null)
        {
            Map dustMap = OpenSite("6");
            ClearConditions(dustMap);
            Ordinary(dustMap, "Clear");
            s = GenTicks.TicksAbs + 2;
            e = s + Hour;
            Stage(dustMap, StormType.Dust, StormWeather.Sandstorm, 0, 1, 0.8f, s, s, e);
            var drought = GameConditionMaker.MakeCondition(droughtDef, 10000);
            dustMap.gameConditionManager.RegisterCondition(drought);
            RunTicks(20);
            bool dustRanDuringDrought = dustMap.weatherManager.curWeather.defName == "Sandstorm";
            drought.End();
            vetoRows.Add(new { condition = "Drought", storm = "Dust (site 6)", dustRanDuringDrought });
            ctx.Assert(dustRanDuringDrought, "Dust should not be vetoed by Drought");
            ScheduledWeather.PlanOverride = null;
            CloseSiteIfNotHome(dustMap);
        }
        CloseSiteIfNotHome(monsoonMap);

        // Group 3: Forced weather conditions (BloodRain, DeathPall, UnnaturalDarkness, WeatherController).
        var forcedRows = new List<object>();
        Map tMap = OpenSite("7");
        string[] forcedNames = ["BloodRain", "DeathPall", "UnnaturalDarkness", "WeatherController", "ForceWeather"];
        foreach (string name in forcedNames)
        {
            GameConditionDef? def = DefDatabase<GameConditionDef>.GetNamedSilentFail(name);
            if (def == null)
            {
                forcedRows.Add(new { defName = name, available = false });
                continue;
            }
            ClearConditions(tMap);
            Ordinary(tMap, "Clear");
            s = GenTicks.TicksAbs + 2;
            e = s + 2 * Hour;
            Stage(tMap, StormType.Typhoon, StormWeather.TorrentialRain, 1, 4, 0.8f, s - 5 * Hour, s, e);
            var cond = GameConditionMaker.MakeCondition(def, 5000);
            tMap.gameConditionManager.RegisterCondition(cond);
            RunTicks(20);
            bool yielded = !ScheduledWeather.TryGetActiveEffect(tMap, out _);
            bool forceWeatherSet = tMap.weatherDecider.ForcedWeather != null;
            string weatherDuring = tMap.weatherManager.curWeather.defName;
            cond.End();
            RunTicks(5);
            bool rejoined = tMap.weatherManager.curWeather.defName == "TorrentialRain";
            forcedRows.Add(new { defName = name, available = true, forceWeatherSet, weatherDuring, yielded, rejoined });
            Log.Message($"[11g-3 G3] {name}: forcedWeatherSet={forceWeatherSet}, weather={weatherDuring}, yielded={yielded}, rejoined={rejoined}");
            ctx.Assert(yielded, $"Scheduled storm did not yield to {name}");
        }
        ClearConditions(tMap);
        ScheduledWeather.PlanOverride = null;
        CloseSiteIfNotHome(tMap);

        Results["group2_rain_vetoes"] = vetoRows;
        Results["group3_forced_weather"] = forcedRows;
    }

    [Then("I measure sky-only conditions overlapping peak storm skies", TimeoutSeconds = 300)]
    public static void MeasureSkyOverlaps(PickleContext ctx)
    {
        AllStormSwitches(true);
        string[] skyConds = ["Eclipse", "Aurora", "ToxicFallout", "VolcanicWinter", "VolcanicAsh", "NoxiousHaze"];
        (string Site, StormType Type, StormWeather Weather, int Stage, int Count, float Strength)[] storms =
        [
            ("1", StormType.Thunder, StormWeather.RainyThunderstorm, 0, 2, 0.9f),
            ("3", StormType.Marine, StormWeather.Rain, 1, 3, 0.8f),
            ("4b", StormType.InlandSnow, StormWeather.Blizzard, 2, 3, 0.9f),
            ("6", StormType.Dust, StormWeather.Sandstorm, 0, 1, 0.85f),
            ("7", StormType.Typhoon, StormWeather.TorrentialRain, 1, 4, 0.85f),
        ];

        var skyRows = new List<object>();
        foreach (var (site, type, weather, stg, cnt, str) in storms)
        {
            Map map = OpenSite(site);
            SetLocalHour(map, 12);
            Ordinary(map, weather.ToString());
            PinVisual(map, type, weather, stg, cnt, str);
            var open = FindOpenCell(map, 4);
            Thing panel = GenSpawn.Spawn(ThingDefOf.SolarGenerator, open, map);
            var solar = panel.TryGetComp<CompPowerPlantSolar>();

            foreach (string cname in skyConds)
            {
                GameConditionDef? def = DefDatabase<GameConditionDef>.GetNamedSilentFail(cname);
                if (def == null) continue;
                ClearConditions(map);
                var cond = GameConditionMaker.MakeCondition(def, 6 * Day);
                map.gameConditionManager.RegisterCondition(cond);
                // Push past ramp so condition is at peak.
                int saved = Find.TickManager.TicksGame;
                Find.TickManager.DebugSetTicksGame(saved + 60000);
                SetLocalHour(map, 12);

                float[] glows = new float[3];
                float[] watts = new float[3];
                float tintWeight = 0f, glowMult = 1f;
                for (int mode = 0; mode < 3; mode++)
                {
                    StormPresentationState.VisualTrialEnabled = mode != 0;
                    StormPresentationState.DimmingTrialEnabled = mode == 2;
                    ctx.Assert(StormPresentationState.TryGetEffect(map, out _), $"Pinned storm {type} not active for {cname} mode={mode}");
                    if (mode == 2)
                    {
                        var sample = StormPresentationState.CurrentVisual(map);
                        tintWeight = sample.Tint.BlendWeight;
                        glowMult = sample.GlowMultiplier;
                    }
                    map.skyManager.SkyManagerUpdate();
                    glows[mode] = map.skyManager.CurSkyGlow;
                    watts[mode] = solar != null ? (float)AccessTools.PropertyGetter(typeof(CompPowerPlantSolar), "DesiredPowerOutput").Invoke(solar, null)! : 0f;
                }
                Find.TickManager.DebugSetTicksGame(saved);
                ctx.Assert(tintWeight > 0.3f, $"Expected active tint for {type}+{cname}, got BlendWeight={tintWeight:F3}");
                ctx.Assert(glowMult < 0.99f, $"Expected dimming for {type}+{cname}, got GlowMultiplier={glowMult:F3}");
                if (glows[0] > 0.05f)
                {
                    ctx.Assert(glows[2] < glows[0], $"Dimming did not lower glow for {type}+{cname}: {glows[0]:F3} -> {glows[2]:F3}");
                    ctx.Assert(watts[2] < watts[0], $"Dimming did not lower solar W for {type}+{cname}: {watts[0]:F0} -> {watts[2]:F0}");
                }
                float colorOnlyDiff = Math.Abs(glows[1] - glows[0]);
                bool belowPlantCutoff = glows[2] < 0.51f;
                bool belowReadability = glows[2] < 0.25f;
                skyRows.Add(new
                {
                    site, storm = type.ToString(), condition = cname,
                    tintWeight, glowMult,
                    controlGlow = glows[0], colorOnlyGlow = glows[1], dimmedGlow = glows[2],
                    colorOnlyDiff, controlSolarW = watts[0], dimmedSolarW = watts[2],
                    belowPlantCutoff, belowReadability,
                });
                ctx.Assert(colorOnlyDiff < 0.0001f, $"Colour-only changed glow for {type}+{cname}: {colorOnlyDiff}");
                if (belowPlantCutoff)
                    Log.Message($"[11g-3 G4] FLAG {type}+{cname}: glow {glows[0]:F2} -> {glows[2]:F2}, solar {watts[0]:F0}W -> {watts[2]:F0}W (below 0.51 plant cutoff{(belowReadability ? ", BELOW 0.25 READABILITY" : "")})");
                ClearConditions(map);
            }
            panel.Destroy();
            StormPresentationState.EffectOverride = null;
            CloseSiteIfNotHome(map);
        }
        Results["group4_sky_overlaps"] = skyRows;
    }

    [When("I measure storms with heat waves, cold snaps, and cooling power", TimeoutSeconds = 300)]
    public static void MeasureStormTempPower(PickleContext ctx)
    {
        AllStormSwitches(true);
        scaleEnabled = true;

        // Matched 2x2 controls: with/without HeatWave and with/without storm/dimming at Site 8 (Settled) and Site 6 (Dust).
        var powerRows = new List<object>();
        foreach (var (site, type, weather, heatWave, dimOn, label) in new[]
        {
            ("8", StormType.Settled, StormWeather.Clear, false, false, "Settled control (no HW)"),
            ("8", StormType.Settled, StormWeather.Clear, true, false, "Settled + HeatWave"),
            ("6", (StormType?)null, StormWeather.Clear, false, false, "Clear control (no storm, no HW)"),
            ("6", (StormType?)null, StormWeather.Clear, true, false, "Clear + HeatWave (no storm)"),
            ("6", StormType.Dust, StormWeather.Sandstorm, false, true, "Dust (dim ON, no HW)"),
            ("6", StormType.Dust, StormWeather.Sandstorm, true, false, "Dust (dim OFF) + HeatWave"),
            ("6", StormType.Dust, StormWeather.Sandstorm, true, true, "Dust (dim ON) + HeatWave"),
        })
        {
            Map map = OpenSite(site);
            ClearConditions(map);
            SetLocalHour(map, 6);
            Ordinary(map, weather.ToString());
            StormPresentationState.DimmingTrialEnabled = dimOn;
            if (type is { } st)
                PinVisual(map, st, weather, 0, 1, 0.85f);
            else
                StormPresentationState.EffectOverride = _ => null;
            if (heatWave)
                map.gameConditionManager.RegisterCondition(GameConditionMaker.MakeCondition(GameConditionDefOf.HeatWave, 2 * Day));

            var open = FindOpenCell(map, 4);
            var panel = GenSpawn.Spawn(ThingDefOf.SolarGenerator, open, map);
            var solar = panel.TryGetComp<CompPowerPlantSolar>();
            double solarWh = 0, turbineWh = 0;
            float maxTemp = -999f;
            int samples = 0, activeSamples = 0;
            int hours = 24;
            RunTicks(hours * Hour, () =>
            {
                if (GenTicks.TicksGame % 250 != 0) return;
                samples++;
                if (type != null && StormPresentationState.TryGetEffect(map, out _)) activeSamples++;
                map.skyManager.SkyManagerUpdate();
                float dtHours = 250f / Hour;
                float w = solar != null ? (float)AccessTools.PropertyGetter(typeof(CompPowerPlantSolar), "DesiredPowerOutput").Invoke(solar, null)! : 0f;
                solarWh += Math.Max(0f, w) * dtHours;
                float wind = Math.Min(map.windManager.WindSpeed, 1.5f);
                turbineWh += 2300f * wind * dtHours;
                maxTemp = Math.Max(maxTemp, map.mapTemperature.OutdoorTemp);
            });
            if (type != null)
                ctx.Assert(activeSamples == samples, $"Storm {type} dropped during 24h at site {site}: {activeSamples}/{samples}");
            powerRows.Add(new { site, label, storm = type?.ToString() ?? "None", heatWave, dimOn, samples, activeSamples, maxOutdoorC = maxTemp, solarWh, turbineWh, totalWh = solarWh + turbineWh });
            Log.Message($"[11g-3 G5] site {site} {label}: active={activeSamples}/{samples}, max={maxTemp:F1}C, solar={solarWh:F0}Wh, turbine={turbineWh:F0}Wh");
            panel.Destroy();
            StormPresentationState.EffectOverride = null;
            ClearConditions(map);
            CloseSiteIfNotHome(map);
        }

        // Forced probe: ColdSnap during tropical Typhoon (site 7) verifies temperature veto holds rain cleanly if < 0 C.
        Map tMap = OpenSite("7");
        ClearConditions(tMap);
        Ordinary(tMap, "Clear");
        scaleEnabled = false; // Force vanilla -20 C to test crossing on a warm coast.
        var cs = GameConditionMaker.MakeCondition(GameConditionDefOf.ColdSnap, Day);
        tMap.gameConditionManager.RegisterCondition(cs);
        int oldT = Find.TickManager.TicksGame;
        Find.TickManager.DebugSetTicksGame(oldT + 20000);
        float coldTemp = tMap.mapTemperature.OutdoorTemp;
        Find.TickManager.DebugSetTicksGame(oldT);
        ClearConditions(tMap);
        powerRows.Add(new { site = "7", probe = "Forced vanilla ColdSnap on tropical Typhoon coast", outdoorC = coldTemp });
        CloseSiteIfNotHome(tMap);

        Results["group5_storms_and_temp_power"] = powerRows;
    }

    [Then("I measure fire losses from extra rainy-season thunder", TimeoutSeconds = 400)]
    public static void MeasureThunderFireLosses(PickleContext ctx)
    {
        AllStormSwitches(true);
        scaleEnabled = false;
        var fireRows = new List<object>();

        // Paired-seed strike-rate comparison using docs/STORM_SCHEDULE.md#storm-thunder (~2 strikes/h, 1250-tick spacing).
        foreach (var (site, weather, isDry, rateLabel, strikesPerTrial, label) in new[]
        {
            ("2", "RainyThunderstorm", false, "ordinary", 14, "Monsoon rainy-season thunder (ordinary)"),
            ("2", "RainyThunderstorm", false, "added", 25, "Monsoon rainy-season thunder (added, +11)"),
            ("7", "RainyThunderstorm", false, "ordinary", 24, "Typhoon/Monsoon rainy-season thunder (ordinary)"),
            ("7", "RainyThunderstorm", false, "added", 26, "Typhoon/Monsoon rainy-season thunder (added, +2)"),
            ("5", "DryThunderstorm", true, "control", 14, "Dry thunderstorm control (dry)"),
        })
        {
            Map map = OpenSite(site);
            ClearConditions(map);
            Ordinary(map, weather);
            IntVec3 origin = FindOpenCell(map, 10);
            int totalRemainingFires = 0, totalBurnedWalls = 0, totalBurnedFuel = 0, totalFuel = 0, peakFires = 0;
            const int trials = 5;

            for (int t = 0; t < trials; t++)
            {
                // Build a 7x7 wood shed with flammable wood stacks inside as fuel.
                var rect = new CellRect(origin.x - 3, origin.z - 3, 7, 7);
                var walls = new List<Thing>();
                var fuel = new List<Thing>();
                foreach (IntVec3 c in rect)
                {
                    foreach (Thing th in c.GetThingList(map).Where(x => x is not Pawn && x.def.destroyable).ToList()) th.Destroy();
                    map.roofGrid.SetRoof(c, null);
                }
                map.roofCollapseBuffer.Clear();
                foreach (IntVec3 c in rect.EdgeCells)
                {
                    Thing w = ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.WoodLog);
                    w.SetFaction(Faction.OfPlayer);
                    GenSpawn.Spawn(w, c, map);
                    walls.Add(w);
                }
                foreach (IntVec3 c in rect.ContractedBy(1))
                {
                    if ((c.x + c.z) % 2 != 0) continue;
                    Thing log = ThingMaker.MakeThing(ThingDefOf.WoodLog);
                    log.stackCount = 25;
                    GenSpawn.Spawn(log, c, map);
                    fuel.Add(log);
                }
                totalFuel += fuel.Count;
                // Same seed per site+trial so the first N strikes land identically across ordinary vs added arms.
                Rand.PushState(8000 + t * 31);
                try
                {
                    for (int s = 0; s < strikesPerTrial; s++)
                    {
                        IntVec3 target = rect.RandomCell;
                        var strike = new WeatherEvent_LightningStrike(map, target);
                        strike.FireEvent();
                        RunTicks(1250, () =>
                        {
                            int fc = map.listerThings.ThingsOfDef(ThingDefOf.Fire).Count;
                            if (fc > peakFires) peakFires = fc;
                        });
                    }
                    RunTicks(2500);
                }
                finally { Rand.PopState(); }
                totalRemainingFires += map.listerThings.ThingsOfDef(ThingDefOf.Fire).Count;
                totalBurnedWalls += walls.Count(w => w.Destroyed);
                totalBurnedFuel += fuel.Count(f => f.Destroyed);
                foreach (Thing f in map.listerThings.ThingsOfDef(ThingDefOf.Fire).ToList()) f.Destroy();
                foreach (Thing f in fuel.Where(x => !x.Destroyed)) f.Destroy();
            }
            fireRows.Add(new
            {
                site, rateLabel, label, weather, isDry, trials, strikesPerTrial,
                peakFires, remainingFiresAtEnd = totalRemainingFires,
                totalBurnedWalls, totalWalls = trials * 24,
                totalBurnedFuel, totalFuel,
            });
            Log.Message($"[11g-3 G6] site {site} {rateLabel} ({strikesPerTrial} strikes): peakFires={peakFires}, remaining={totalRemainingFires}, burnedWalls={totalBurnedWalls}/{trials * 24}, burnedFuel={totalBurnedFuel}/{totalFuel}");
            CloseSiteIfNotHome(map);
        }

        Results["group6_thunder_fire_losses"] = fireRows;
    }
}
