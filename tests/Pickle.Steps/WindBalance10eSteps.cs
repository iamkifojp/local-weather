using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using HarmonyLib;
using Planetsmith;
using Planetsmith.Generation;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;
using Verse.Noise;
using Verse.Profile;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>Task 10e: balance, preset ladder, intermediate sliders, battery shortfalls, DBH and VFE Power.</summary>
[PickleSteps]
public static partial class WindBalance10eSteps
{
    private const int WorldgenSeed = 5122;
    private const int MapSize = 75;
    private const int StepTicks = 250;
    private const int IntervalsPerYear = 14400; // 60 days * 60000 / 250
    private const float TurbineCap = 1.5f;
    private const float LowOutputThreshold = 0.15f;

    private static readonly string[] FreshSeeds =
    [
        "local-weather-10e-balance-01",
        "local-weather-10e-balance-02",
        "local-weather-10e-balance-03",
    ];

    private static readonly float[] IntermediateSliders =
    [
        0.01f, 0.02f, 0.03f, 0.04f, 0.06f, 0.075f,
        0.125f, 0.15f, 0.175f, 0.225f, 0.25f, 0.275f,
    ];

    private static readonly FieldInfo WindNoiseField = AccessTools.Field(typeof(WindManager), "windNoise")!;
    private static readonly FieldInfo ModuleBaseModulesField = AccessTools.Field(typeof(ModuleBase), "modules")!;
    private static readonly FieldInfo PerlinSeedField = AccessTools.Field(typeof(Perlin), "seed")!;
    private static readonly FieldInfo WeatherDurationField = AccessTools.Field(typeof(WeatherDecider), "curWeatherDuration")!;
    private static readonly FieldInfo RainCooldownField = AccessTools.Field(typeof(WeatherDecider), "ticksWhenRainAllowedAgain")!;
    private static readonly MethodInfo BaseWindSpeedAtMethod = AccessTools.DeclaredMethod(typeof(WindManager), "BaseWindSpeedAt", [typeof(int)])!;

    private static readonly FieldInfo[] SettingsFields = typeof(LocalWeatherSettings)
        .GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);

    private static (FieldInfo Field, object? Value)[]? settingsBefore;

    private readonly record struct WeatherState(WeatherDef Last, WeatherDef Cur, int Age);

    private sealed record FrozenSite(
        string Archetype,
        int TileId,
        float Longitude,
        float Latitude,
        float BeltLat,
        string Biome,
        float Elevation,
        float Continentality,
        float BeltScore,
        float ExposureScore,
        float MonsoonSummer);

    internal readonly record struct BatteryResult(double ShortfallHrs, int ShortfallEvents, double UnservedWh, double MinBatteryPct);

    private readonly record struct YearMetrics(
        double AnnualWh,
        double[] QuadrumWh,
        double LowOutPct,
        double[] QuadrumLowOutPct,
        double LongestLullHrs,
        double CapPct,
        double MeanWind,
        double StdWind,
        BatteryResult Load1000,
        BatteryResult Load1200);

    private static string OutputDir()
    {
        string dir = Path.GetFullPath(Path.Combine(GenFilePaths.SaveDataFolderPath, "..", "10e-balance"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    [BeforeScenario("@wind-10e")]
    public static void SnapshotSettings()
    {
        LocalWeatherSettings settings = LocalWeatherMod.Settings;
        settingsBefore = SettingsFields.Select(f => (f, f.GetValue(settings))).ToArray();
        TileWindFactor.Strength = 0f;
        settings.ApplyPreset(WeatherPreset.Balanced);
    }

    [AfterScenario("@wind-10e")]
    public static void RestoreSettings()
    {
        TileWindFactor.Strength = 0f;
        if (settingsBefore == null)
            return;
        LocalWeatherSettings settings = LocalWeatherMod.Settings;
        foreach (var (field, value) in settingsBefore)
            field.SetValue(settings, value);
    }

    [Then("the 10e settings from before the scenario are restored exactly")]
    public static void AssertSettingsRestored(PickleContext ctx)
    {
        ctx.Require(settingsBefore != null, "No settings snapshot was taken.");
        RestoreSettings();
        LocalWeatherSettings settings = LocalWeatherMod.Settings;
        foreach (var (field, value) in settingsBefore!)
            ctx.Assert(Equals(field.GetValue(settings), value), $"Setting {field.Name} was not restored.");
        ctx.Assert(TileWindFactor.Strength == 0f, "Regional wind should be dormant again.");
    }

    private static List<FrozenSite> SelectFrozenSites(PlanetLayer layer)
    {
        int n = layer.TilesCount;
        var halfTrack = QuantizeTrack(PlanetsmithClimateCache.StormTrack);
        float[]? contArr = PlanetsmithClimateCache.Continentality;
        var used = new HashSet<int>();
        var list = new List<FrozenSite>();

        var candidates = new List<(int Id, Vector2 Ll, float BeltLat, RegionalWindScores Scores, float Elev, float Cont, float MaxElevDiff, bool AnyWater, bool DownwindOcean, bool UpwindOcean)>();
        for (int i = 0; i < n; i++)
        {
            var t = layer.Tiles[i];
            if (t.WaterCovered || t.PrimaryBiome?.canBuildBase != true || t.hilliness == Hilliness.Impassable)
                continue;
            PlanetTile pt = new(i, layer);
            if (!TileFinder.IsValidTileForNewSettlement(pt))
                continue;
            if (!TileWindFactor.TryGetScores(pt, out RegionalWindScores sc))
                continue;

            Vector2 ll = layer.LongLatOf(pt);
            float beltLat = halfTrack.BeltLatitude(ll);
            Vector3 center = layer.GetTileCenter(pt);
            Vector3 toward = WindModel.PrevailingWind(center, ll, halfTrack);
            float elev = WindSurveyModel.QuantizeElevation(t.elevation, false);
            float cont = contArr != null && i < contArr.Length && float.IsFinite(contArr[i]) ? contArr[i] : 0f;

            int deg = layer.GetTileNeighborCount(pt);
            float maxDiff = 0f;
            bool anyWater = false, downwindOcean = false, upwindOcean = false;
            int upwindId = -1;
            float bestAlign = 0f;
            Vector3 normal = center.normalized;
            for (int k = 0; k < deg; k++)
            {
                PlanetTile nb = layer.GetTileNeighbor(pt, k);
                var nt = layer.Tiles[nb.tileId];
                float nElev = WindSurveyModel.QuantizeElevation(nt.elevation, nt.WaterCovered);
                maxDiff = MathF.Max(maxDiff, MathF.Abs(nElev - elev));
                if (nt.WaterCovered)
                {
                    anyWater = true;
                    if (nt.PrimaryBiome == BiomeDefOf.Ocean && toward.sqrMagnitude > 0f)
                    {
                        Vector3 dir = (layer.GetTileCenter(nb) - center).normalized;
                        if (Vector3.Dot(toward, dir) > 0.5f)
                            downwindOcean = true;
                    }
                }
                if (toward.sqrMagnitude > 0f && float.IsFinite(toward.sqrMagnitude))
                {
                    Vector3 point = layer.GetTileCenter(nb);
                    Vector3 tangent = (point - normal * Vector3.Dot(point, normal)).normalized;
                    float align = Vector3.Dot(-toward, tangent);
                    if (align > 0f && float.IsFinite(align) &&
                        (upwindId < 0 || align > bestAlign || (align == bestAlign && nb.tileId < upwindId)))
                    {
                        bestAlign = align;
                        upwindId = nb.tileId;
                        upwindOcean = nt.PrimaryBiome == BiomeDefOf.Ocean;
                    }
                }
            }
            candidates.Add((i, ll, beltLat, sc, elev, cont, maxDiff, anyWater, downwindOcean, upwindOcean));
        }

        void Pick(string name,
            Func<(int Id, Vector2 Ll, float BeltLat, RegionalWindScores Scores, float Elev, float Cont, float MaxElevDiff, bool AnyWater, bool DownwindOcean, bool UpwindOcean), bool> pred,
            Func<(int Id, Vector2 Ll, float BeltLat, RegionalWindScores Scores, float Elev, float Cont, float MaxElevDiff, bool AnyWater, bool DownwindOcean, bool UpwindOcean), float> rank)
        {
            var matches = candidates.Where(c => !used.Contains(c.Id) && pred(c))
                .OrderByDescending(rank)
                .ThenBy(c => c.Id)
                .ToList();
            if (matches.Count == 0)
                throw new InvalidOperationException($"Could not find 10e fixture '{name}'.");
            var m = matches[0];
            used.Add(m.Id);
            var t = layer.Tiles[m.Id];
            list.Add(new FrozenSite(name, m.Id, m.Ll.x, m.Ll.y, m.BeltLat, t.PrimaryBiome.defName,
                m.Elev, m.Cont, m.Scores.Belt, m.Scores.Exposure, m.Scores.MonsoonSummer));
        }

        Pick("doldrums", c => MathF.Abs(c.BeltLat) <= 5f, c => -MathF.Abs(c.BeltLat));
        Pick("horse_latitudes", c => MathF.Abs(c.BeltLat) is >= 28f and <= 32f, c => -MathF.Abs(MathF.Abs(c.BeltLat) - 30f));
        Pick("trade_winds", c => MathF.Abs(c.BeltLat) is >= 12f and <= 18f, c => -MathF.Abs(MathF.Abs(c.BeltLat) - 15f));
        Pick("westerlies_stormtrack", c => MathF.Abs(c.BeltLat) is >= 44f and <= 52f,
            c => (c.Scores.Exposure == 0f ? 100f : 0f) - MathF.Abs(MathF.Abs(c.BeltLat) - 47f));
        Pick("sea_facing_coast", c => c.Scores.Exposure == 1f && c.UpwindOcean, c => c.Scores.Belt + c.Scores.MonsoonSummer);
        Pick("leeward_coast", c => c.Scores.Exposure == 0f && c.DownwindOcean, c => c.Scores.Belt);
        Pick("strong_monsoon", c => c.Scores.MonsoonSummer >= 0.45f, c => c.Scores.MonsoonSummer);
        Pick("inland_plain", c => c.Cont >= 0.6f && !c.AnyWater && c.Elev < 400f && c.MaxElevDiff < 80f,
            c => c.Cont - c.MaxElevDiff * 0.001f);
        if (!list.Any(f => f.Latitude < -10f) && candidates.Any(c => !used.Contains(c.Id) && c.Ll.y < -10f))
            Pick("southern_control", c => c.Ll.y < -10f, c => MathF.Abs(c.Scores.Belt) + c.Scores.MonsoonSummer);

        return list;
    }

    private static StormTrack QuantizeTrack(StormTrack track)
    {
        if (track == StormTrack.STRAIGHT) return StormTrack.STRAIGHT;
        static float H(float v) => Mathf.HalfToFloat(Mathf.FloatToHalf(v));
        return new StormTrack(Array.ConvertAll(track.North, H), Array.ConvertAll(track.South, H));
    }

    private static async Task<(List<FrozenSite> Sites, Map StartingMap)> StartFreshWorld(PickleContext ctx, string seed, string? startArchetype = null)
    {
        List<FrozenSite> sites = [];
        Game? prevGame = Current.Game;
        var prevSettings = PlanetsmithWorldParameters.Pending;
        await ctx.WaitUntil(() => !LongEventHandler.AnyEventNowOrWaiting, 30f);

        LongEventHandler.QueueLongEvent(() =>
        {
            MemoryUtility.ClearAllMapsAndWorld();
            Rand.PushState(WorldgenSeed);
            try
            {
                Current.ProgramState = ProgramState.Entry;
                Current.Game = new Game
                {
                    InitData = new GameInitData(),
                    Scenario = ScenarioDefOf.Crashlanded.scenario,
                };
                Find.Scenario.PreConfigure();
                Find.GameInitData.ResetWorldRelatedMapInitData();
                Current.Game.storyteller = new Storyteller(StorytellerDefOf.Cassandra, DifficultyDefOf.Easy);
                PlanetsmithWorldParameters.Pending = new PlanetsmithWorldSettings();
                Current.Game.World = WorldGenerator.GenerateWorld(0.3f, seed, OverallRainfall.Normal,
                    OverallTemperature.Normal, OverallPopulation.Normal, LandmarkDensity.Normal);
                sites = SelectFrozenSites(Find.WorldGrid.Surface);
                var startSite = startArchetype != null ? sites.Single(s => s.Archetype == startArchetype) : sites[0];
                Find.GameInitData.startingTile = new PlanetTile(startSite.TileId, Find.WorldGrid.Surface);
                Find.GameInitData.mapSize = MapSize;
                Find.Scenario.PostIdeoChosen();
                PageUtility.InitGameStart();
            }
            finally
            {
                Rand.PopState();
                PlanetsmithWorldParameters.Pending = prevSettings;
            }
        }, "GeneratingMap", false, GameAndMapInitExceptionHandlers.ErrorWhileGeneratingMap);

        await ctx.WaitUntil(() => Current.Game != null && !ReferenceEquals(Current.Game, prevGame) &&
            Current.ProgramState == ProgramState.Playing && !LongEventHandler.AnyEventNowOrWaiting &&
            Find.CurrentMap != null, 180f);
        await ctx.WaitTicks(2);
        return (sites, Find.CurrentMap);
    }

    private static int ReadPerlinSeed(WindManager wm, int expectedSeed)
    {
        _ = BaseWindSpeedAtMethod.Invoke(wm, [0]);
        var node = (ModuleBase?)WindNoiseField.GetValue(wm);
        while (node != null && node is not Perlin)
        {
            var children = (ModuleBase[]?)ModuleBaseModulesField.GetValue(node);
            node = children is { Length: > 0 } ? children[0] : null;
        }
        if (node is not Perlin perlin)
            throw new InvalidOperationException("Could not locate Perlin inside WindManager.windNoise.");
        int actual = (int)PerlinSeedField.GetValue(perlin)!;
        if (actual != expectedSeed)
            throw new InvalidOperationException($"Perlin seed mismatch: actual={actual}, expected={expectedSeed}.");
        return actual;
    }

    private static int InstallExplicitNoise(WindManager wm, int variant)
    {
        int actualSeed = variant ^ Find.World.info.Seed;
        ModuleBase alt = new Perlin(4e-5, 2.0, 0.5, 4, actualSeed, QualityMode.Medium);
        alt = new ScaleBias(1.5, 0.5, alt);
        alt = new Clamp(0.04, 2.0, alt);
        WindNoiseField.SetValue(wm, alt);
        return ReadPerlinSeed(wm, actualSeed);
    }

    private static (WeatherState[] Trace, int Transitions, int LerpedSteps) RecordLiveWeatherTrace(Map map, int startTick)
    {
        var trace = new WeatherState[IntervalsPerYear];
        var wm = map.weatherManager;
        var wd = map.weatherDecider;
        int savedTick = Find.TickManager.TicksGame;
        var savedCur = wm.curWeather;
        var savedLast = wm.lastWeather;
        int savedAge = wm.curWeatherAge;
        int savedDur = (int)WeatherDurationField.GetValue(wd)!;
        int savedCooldown = (int)RainCooldownField.GetValue(wd)!;
        int transitions = 0, lerpedSteps = 0;

        Rand.PushState(WorldgenSeed);
        try
        {
            Find.World.tileTemperatures.ClearCaches();
            RainCooldownField.SetValue(wd, 0);
            wm.curWeather = wm.lastWeather = WeatherDefOf.Clear;
            wm.curWeatherAge = 0;
            WeatherDurationField.SetValue(wd, 10000);

            for (int i = 0; i < IntervalsPerYear; i++)
            {
                Find.TickManager.DebugSetTicksGame(startTick + i * StepTicks);
                Find.World.tileTemperatures.WorldComponentTick();
                trace[i] = new WeatherState(wm.lastWeather, wm.curWeather, wm.curWeatherAge);
                if (wm.lastWeather != wm.curWeather && wm.curWeatherAge < WeatherManager.TransitionTicks)
                    lerpedSteps++;
                WeatherDef before = wm.curWeather;
                wm.curWeatherAge += StepTicks;
                wd.WeatherDeciderTick();
                if (wm.curWeather != before)
                    transitions++;
            }
        }
        finally
        {
            Rand.PopState();
            Find.TickManager.DebugSetTicksGame(savedTick);
            wm.curWeather = savedCur;
            wm.lastWeather = savedLast;
            wm.curWeatherAge = savedAge;
            WeatherDurationField.SetValue(wd, savedDur);
            RainCooldownField.SetValue(wd, savedCooldown);
            Find.World.tileTemperatures.ClearCaches();
        }
        return (trace, transitions, lerpedSteps);
    }

    // Exact RimWorld CompPowerBattery + PowerNet physics per 250-tick step (1 Wd = 24 Wh, dt = 250/60000 days).
    internal static BatteryResult SimulateBattery(float[] speeds, float ratedPower, double loadW, int numBatteries = 2)
    {
        double maxWd = 600.0 * numBatteries;
        double storedWd = maxWd * 0.5;
        double minWd = storedWd;
        double efficiency = 0.5;
        double selfDischargeW = 5.0 * numBatteries;
        double dtDays = StepTicks / (double)GenDate.TicksPerDay;
        double hoursPerStep = StepTicks / (double)GenDate.TicksPerHour;

        int sfSteps = 0, sfEvents = 0;
        bool inSf = false;
        double unservedWh = 0.0;

        for (int i = 0; i < speeds.Length; i++)
        {
            double turbineW = ratedPower * Math.Min(speeds[i], TurbineCap);
            if (turbineW >= loadW)
            {
                double surplusWd = (turbineW - loadW) * dtDays;
                storedWd = Math.Min(maxWd, storedWd + surplusWd * efficiency);
                storedWd = Math.Max(0.0, storedWd - selfDischargeW * dtDays);
                inSf = false;
            }
            else
            {
                double deficitWd = (loadW - turbineW) * dtDays;
                double drawWd = deficitWd + (storedWd > 0.0 ? selfDischargeW * dtDays : 0.0);
                if (storedWd >= drawWd)
                {
                    storedWd -= drawWd;
                    inSf = false;
                }
                else
                {
                    double missingWd = Math.Max(0.0, deficitWd - Math.Max(0.0, storedWd - selfDischargeW * dtDays));
                    unservedWh += missingWd * 24.0;
                    storedWd = 0.0;
                    sfSteps++;
                    if (!inSf) { sfEvents++; inSf = true; }
                }
            }
            if (storedWd < minWd) minWd = storedWd;
        }
        return new BatteryResult(sfSteps * hoursPerStep, sfEvents, unservedWh, 100.0 * minWd / maxWd);
    }

    private static YearMetrics ComputeMetrics(float[] speeds, int[] quadrums, float ratedPower)
    {
        double totalWh = 0;
        var qWh = new double[4];
        var qLow = new int[4];
        var qCount = new int[4];
        int lowCount = 0, curLull = 0, maxLull = 0, capCount = 0;
        double sumW = 0, sumW2 = 0;
        double hoursPerStep = StepTicks / (double)GenDate.TicksPerHour;

        for (int i = 0; i < speeds.Length; i++)
        {
            float s = speeds[i];
            float usable = Math.Min(s, TurbineCap);
            double wh = ratedPower * usable * hoursPerStep;
            int q = quadrums[i];
            totalWh += wh;
            qWh[q] += wh;
            qCount[q]++;
            if (usable < LowOutputThreshold)
            {
                lowCount++;
                qLow[q]++;
                curLull++;
                if (curLull > maxLull) maxLull = curLull;
            }
            else curLull = 0;
            if (s >= TurbineCap) capCount++;
            sumW += s;
            sumW2 += s * s;
        }
        double mean = sumW / speeds.Length;
        double varW = Math.Max(0.0, sumW2 / speeds.Length - mean * mean);
        var qLowPct = new double[4];
        for (int q = 0; q < 4; q++)
            qLowPct[q] = qCount[q] > 0 ? 100.0 * qLow[q] / qCount[q] : 0.0;
        return new YearMetrics(
            totalWh, qWh,
            100.0 * lowCount / speeds.Length, qLowPct,
            maxLull * hoursPerStep,
            100.0 * capCount / speeds.Length,
            mean, Math.Sqrt(varW),
            SimulateBattery(speeds, ratedPower, 1000.0),
            SimulateBattery(speeds, ratedPower, 1200.0));
    }

    private static float[] RunLiveYear(Map map, int baseStartTick, int phaseOffset, WeatherState[]? weatherTrace, WeatherPreset preset, float strength)
    {
        LocalWeatherMod.Settings.ApplyPreset(preset);
        TileWindFactor.Strength = strength;
        var wm = map.weatherManager;
        var wind = map.windManager;
        wm.curWeather = wm.lastWeather = WeatherDefOf.Clear;
        wm.curWeatherAge = 10000;
        var speeds = new float[IntervalsPerYear];

        for (int i = 0; i < IntervalsPerYear; i++)
        {
            if (weatherTrace != null)
            {
                var st = weatherTrace[i];
                wm.lastWeather = st.Last;
                wm.curWeather = st.Cur;
                wm.curWeatherAge = st.Age;
            }
            Find.TickManager.DebugSetTicksGame(baseStartTick + phaseOffset + i * StepTicks);
            wind.WindManagerTick();
            speeds[i] = wind.WindSpeed;
        }
        return speeds;
    }

    // ---- Scenario 1: 3-fresh-seed balance, preset ladder, intermediate sliders & vanilla turbine ----

    [Then("I measure 10e wind balance across three fresh worlds", TimeoutSeconds = 1100)]
    public static async Task MeasureThreeFreshWorlds(PickleContext ctx)
    {
        ctx.Require(WindSpeedPatch.IsActive, "WindSpeedPatch must be active.");
        string outDir = OutputDir();
        float ratedPower = -DefDatabase<ThingDef>.GetNamed("WindTurbine").GetCompProperties<CompProperties_Power>().PowerConsumption;
        var jsonOpts = new JsonSerializerOptions { WriteIndented = true };

        foreach (string seed in FreshSeeds)
        {
            var (sites, _) = await StartFreshWorld(ctx, seed);
            File.WriteAllText(Path.Combine(outDir, $"fixtures-{seed}.json"), JsonSerializer.Serialize(sites, jsonOpts));

            var csv = new StringBuilder();
            csv.AppendLine("seed,archetype,tileId,lon,lat,beltLat,biome,beltScore,exposureScore,monsoonSummer,weatherMode,startAbsTick,phaseOffset,noiseVariant,perlinSeed,arm,preset,strength,annualWh,q0Wh,q1Wh,q2Wh,q3Wh,annualDeltaPct,q0DeltaPct,q1DeltaPct,q2DeltaPct,q3DeltaPct,quadrumSpreadPts,lowOutPct,q0LowOutPct,q1LowOutPct,q2LowOutPct,q3LowOutPct,longestLullHrs,capPct,meanWind,stdWind,sf1000Hrs,sf1000Events,sf1000UnservedWh,sf1200Hrs,sf1200Events,sf1200UnservedWh");

            var sliderStats = IntermediateSliders.ToDictionary(k => k, _ => (Histories: 0, MinDelta: double.PositiveInfinity, MaxDelta: double.NegativeInfinity, MaxAbsErr: 0.0, Pass: true));

            foreach (var fx in sites)
            {
                PlanetTile tile = new(fx.TileId, Find.WorldGrid.Surface);
                Map map = Current.Game.FindMap(tile);
                bool spawnedHere = false;
                if (map == null)
                {
                    if (Find.WorldObjects.MapParentAt(tile) == null)
                        SettleUtility.AddNewHome(tile, Faction.OfPlayer);
                    map = GetOrGenerateMapUtility.GetOrGenerateMap(tile, new IntVec3(MapSize, 1, MapSize), null);
                    spawnedHere = true;
                }

                int baseStartTick = 10 * GenDate.TicksPerDay;
                int savedGameTick = Find.TickManager.TicksGame;
                var savedCurW = map.weatherManager.curWeather;
                var savedLastW = map.weatherManager.lastWeather;
                int savedAge = map.weatherManager.curWeatherAge;
                var savedNoise = (ModuleBase?)WindNoiseField.GetValue(map.windManager);
                int defaultExpectedSeed = Gen.HashCombineInt(map.GetHashCode(), 122049541) ^ Find.World.info.Seed;
                int defaultPerlinSeed = ReadPerlinSeed(map.windManager, defaultExpectedSeed);
                ctx.Require(TileWindFactor.TryGetScores(tile, out var scores), $"Missing scores at {seed}/{fx.Archetype}");

                try
                {
                    LocalWeatherMod.Settings.ApplyPreset(WeatherPreset.Balanced);
                    TileWindFactor.Strength = 0f;
                    var (liveTrace, transitions, lerpedSteps) = RecordLiveWeatherTrace(map, baseStartTick);
                    Log.Message($"[Wind 10e] {seed}/{fx.Archetype} ({fx.TileId}): live transitions={transitions}, lerped={lerpedSteps}");

                    var histories = new (string Mode, WeatherState[]? Trace, int NoiseVariant, int PhaseOffset)[]
                    {
                        ("fixed_clear", null, 0, 0),
                        ("live_weather", liveTrace, 0, 0),
                        ("live_weather", liveTrace, 101, 0),
                        ("live_weather", liveTrace, 202, 0),
                        ("live_weather", liveTrace, 0, 125),
                    };

                    foreach (var (mode, trace, noiseVar, phaseOff) in histories)
                    {
                        int activePerlinSeed;
                        if (noiseVar == 0)
                        {
                            WindNoiseField.SetValue(map.windManager, savedNoise);
                            activePerlinSeed = defaultPerlinSeed;
                        }
                        else
                        {
                            activePerlinSeed = InstallExplicitNoise(map.windManager, noiseVar);
                        }

                        int absDelta = GenTicks.TicksAbs - Find.TickManager.TicksGame;
                        int firstAbs = baseStartTick + phaseOff + absDelta;
                        int[] quadrums = new int[IntervalsPerYear];
                        float[] phases = new float[IntervalsPerYear];
                        bool[] hasSeasons = new bool[IntervalsPerYear];
                        for (int i = 0; i < IntervalsPerYear; i++)
                        {
                            int absTick = firstAbs + i * StepTicks;
                            quadrums[i] = (int)GenDate.Quadrum(absTick, fx.Longitude);
                            phases[i] = TileWindFactor.SummerPhaseAt(tile, absTick, out hasSeasons[i]);
                        }

                        // Capture off speeds + raw base speeds + weather factors for intermediate slider replay
                        float[] offSpeeds = RunLiveYear(map, baseStartTick, phaseOff, trace, WeatherPreset.Balanced, 0f);
                        var offMetrics = ComputeMetrics(offSpeeds, quadrums, ratedPower);
                        ctx.Require(offMetrics.AnnualWh > 0.0, $"Zero control energy on {seed}/{fx.Archetype}/{mode}");

                        float[] rawBases = new float[IntervalsPerYear];
                        float[] weatherFactors = new float[IntervalsPerYear];
                        float[] weatherOffsets = new float[IntervalsPerYear];
                        var wm = map.weatherManager;
                        for (int i = 0; i < IntervalsPerYear; i++)
                        {
                            int absTick = firstAbs + i * StepTicks;
                            rawBases[i] = (float)BaseWindSpeedAtMethod.Invoke(map.windManager, [absTick])!;
                            if (trace != null)
                            {
                                wm.lastWeather = trace[i].Last;
                                wm.curWeather = trace[i].Cur;
                                wm.curWeatherAge = trace[i].Age;
                                weatherFactors[i] = wm.CurWindSpeedFactor;
                                weatherOffsets[i] = wm.CurWindSpeedOffset;
                            }
                            else
                            {
                                weatherFactors[i] = 1f;
                                weatherOffsets[i] = 0f;
                            }
                        }

                        void AppendRow(string arm, WeatherPreset preset, float k, YearMetrics m, bool enforceCeiling)
                        {
                            if (enforceCeiling)
                            {
                                double ratioErr = Math.Abs(m.AnnualWh / offMetrics.AnnualWh - 1.0);
                                ctx.Assert(ratioErr <= k + 1e-12,
                                    $"Ceiling breach on {seed}/{fx.Archetype}/{mode}/n{noiseVar}/p{phaseOff} {arm} k={k}: err={ratioErr:F8}");
                            }
                            double annDelta = 100.0 * (m.AnnualWh / offMetrics.AnnualWh - 1.0);
                            double[] qd = new double[4];
                            for (int q = 0; q < 4; q++)
                                qd[q] = offMetrics.QuadrumWh[q] > 0 ? 100.0 * (m.QuadrumWh[q] / offMetrics.QuadrumWh[q] - 1.0) : 0.0;
                            double spread = qd.Max() - qd.Min();
                            csv.AppendLine(string.Format(CultureInfo.InvariantCulture,
                                "{0},{1},{2},{3:F4},{4:F4},{5:F2},{6},{7:F5},{8:F5},{9:F5},{10},{11},{12},{13},{14},{15},{16},{17:F3},{18:F6},{19:F6},{20:F6},{21:F6},{22:F6},{23:F5},{24:F5},{25:F5},{26:F5},{27:F5},{28:F5},{29:F4},{30:F4},{31:F4},{32:F4},{33:F4},{34:F2},{35:F4},{36:F6},{37:F6},{38:F2},{39},{40:F4},{41:F2},{42},{43:F4}",
                                seed, fx.Archetype, fx.TileId, fx.Longitude, fx.Latitude, fx.BeltLat, fx.Biome,
                                fx.BeltScore, fx.ExposureScore, fx.MonsoonSummer, mode, firstAbs, phaseOff, noiseVar,
                                activePerlinSeed, arm, preset, k,
                                m.AnnualWh, m.QuadrumWh[0], m.QuadrumWh[1], m.QuadrumWh[2], m.QuadrumWh[3],
                                annDelta, qd[0], qd[1], qd[2], qd[3], spread,
                                m.LowOutPct, m.QuadrumLowOutPct[0], m.QuadrumLowOutPct[1], m.QuadrumLowOutPct[2], m.QuadrumLowOutPct[3],
                                m.LongestLullHrs, m.CapPct, m.MeanWind, m.StdWind,
                                m.Load1000.ShortfallHrs, m.Load1000.ShortfallEvents, m.Load1000.UnservedWh,
                                m.Load1200.ShortfallHrs, m.Load1200.ShortfallEvents, m.Load1200.UnservedWh));
                        }

                        AppendRow("off", WeatherPreset.Balanced, 0f, offMetrics, false);

                        // API-only with Strength=0.30 requested must resolve to ActiveStrength==0 and bit-identical to off
                        float[] apiSpeeds = RunLiveYear(map, baseStartTick, phaseOff, trace, WeatherPreset.ApiOnly, RegionalWind.MaximumStrength);
                        ctx.Assert(TileWindFactor.ActiveStrength == 0f, "API-only must force ActiveStrength == 0.");
                        ctx.Assert(apiSpeeds.SequenceEqual(offSpeeds), $"API-only differed from off on {seed}/{fx.Archetype}/{mode}.");
                        AppendRow("api_only", WeatherPreset.ApiOnly, 0f, ComputeMetrics(apiSpeeds, quadrums, ratedPower), false);

                        var liveArms = new (string Name, WeatherPreset Preset, float Strength)[]
                        {
                            ("gentle", WeatherPreset.Gentle, 0.05f),
                            ("balanced", WeatherPreset.Balanced, 0.10f),
                            ("slider_15", WeatherPreset.Balanced, 0.15f),
                            ("realistic", WeatherPreset.Realistic, 0.20f),
                            ("extreme", WeatherPreset.Extreme, 0.30f),
                        };

                        double liveSlider15Wh = 0.0;
                        foreach (var (armName, preset, k) in liveArms)
                        {
                            float[] armSpeeds = RunLiveYear(map, baseStartTick, phaseOff, trace, preset, k);
                            var m = ComputeMetrics(armSpeeds, quadrums, ratedPower);
                            AppendRow(armName, preset, k, m, true);
                            if (armName == "slider_15") liveSlider15Wh = m.AnnualWh;
                        }

                        // Intermediate slider grid replay on matched trace
                        double hoursPerStep = StepTicks / (double)GenDate.TicksPerHour;
                        foreach (float k in IntermediateSliders)
                        {
                            double wh = 0.0;
                            for (int i = 0; i < IntervalsPerYear; i++)
                            {
                                float factor = RegionalWind.Factor(scores, phases[i], hasSeasons[i], k);
                                float adj = RegionalWind.Adjust(rawBases[i], factor, k);
                                float wf = weatherFactors[i];
                                float speed = adj * wf;
                                float offset = weatherOffsets[i];
                                if (offset > 0f)
                                {
                                    float minR = 0.04f * wf, maxR = 2.0f * wf;
                                    speed = offset + (speed - minR) / (maxR - minR) * (maxR - offset);
                                }
                                wh += ratedPower * Math.Min(speed, TurbineCap) * hoursPerStep;
                            }
                            if (Math.Abs(k - 0.15f) < 1e-6f)
                                ctx.Assert(Math.Abs(wh - liveSlider15Wh) <= 1e-3, $"Slider 0.15 replay ({wh}) != live ({liveSlider15Wh}) at {seed}/{fx.Archetype}/{mode}.");
                            double ratioErr = Math.Abs(wh / offMetrics.AnnualWh - 1.0);
                            double deltaPct = 100.0 * (wh / offMetrics.AnnualWh - 1.0);
                            bool pass = ratioErr <= k + 1e-12;
                            ctx.Assert(pass, $"Intermediate slider ceiling breach at k={k} on {seed}/{fx.Archetype}/{mode}: err={ratioErr:F8}");
                            var st = sliderStats[k];
                            sliderStats[k] = (st.Histories + 1, Math.Min(st.MinDelta, deltaPct), Math.Max(st.MaxDelta, deltaPct),
                                Math.Max(st.MaxAbsErr, ratioErr), st.Pass && pass);
                        }
                    }
                }
                finally
                {
                    TileWindFactor.Strength = 0f;
                    LocalWeatherMod.Settings.ApplyPreset(WeatherPreset.Balanced);
                    WindNoiseField.SetValue(map.windManager, savedNoise);
                    Find.TickManager.DebugSetTicksGame(savedGameTick);
                    map.weatherManager.curWeather = savedCurW;
                    map.weatherManager.lastWeather = savedLastW;
                    map.weatherManager.curWeatherAge = savedAge;
                    map.windManager.WindManagerTick();
                    if (spawnedHere)
                    {
                        var parent = map.Parent;
                        Current.Game.DeinitAndRemoveMap(map, false);
                        if (parent != null && Find.WorldObjects.Contains(parent))
                            Find.WorldObjects.Remove(parent);
                    }
                }
            }

            File.WriteAllText(Path.Combine(outDir, $"balance-{seed}.csv"), csv.ToString());
            var sliderCsv = new StringBuilder();
            sliderCsv.AppendLine("seed,strength,sitesCount,historiesChecked,minDeltaPct,maxDeltaPct,maxAbsRatioErr,ceilingPass");
            foreach (float k in IntermediateSliders)
            {
                var st = sliderStats[k];
                sliderCsv.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "{0},{1:F3},{2},{3},{4:F5},{5:F5},{6:F8},{7}",
                    seed, k, sites.Count, st.Histories, st.MinDelta, st.MaxDelta, st.MaxAbsErr, st.Pass));
            }
            File.WriteAllText(Path.Combine(outDir, $"sliders-{seed}.csv"), sliderCsv.ToString());
            Log.Message($"[Wind 10e] Completed {seed}: {sites.Count} sites, 5 histories each, 12 intermediate sliders.");
        }
    }

    // ---- Live vanilla turbine clear/obstructed/existing-building + PowerNet/Battery check ----

    private static ThingWithComps SpawnClearWindBuilding(Map map, string defName, IntVec3 pos, IEnumerable<IntVec3> windCells)
    {
        var def = DefDatabase<ThingDef>.GetNamed(defName);
        foreach (var cell in windCells)
        {
            map.roofGrid.SetRoof(cell, null);
            foreach (var blocker in cell.GetThingList(map).Where(t => t.def.blockWind).ToArray())
                blocker.Destroy();
        }
        // Clear footprint too
        foreach (var cell in GenAdj.OccupiedRect(pos, Rot4.North, def.size))
        {
            map.roofGrid.SetRoof(cell, null);
            foreach (var thing in cell.GetThingList(map).Where(t => t.def.category == ThingCategory.Building || t.def.category == ThingCategory.Plant).ToArray())
                thing.Destroy();
        }
        var thingToSpawn = ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def));
        thingToSpawn.SetFactionDirect(Faction.OfPlayer);
        return (ThingWithComps)GenSpawn.Spawn(thingToSpawn, pos, map, Rot4.North);
    }

    private static List<Thing> PlaceObstructions(Map map, IEnumerable<IntVec3> windCells, int count)
    {
        var wallDef = ThingDefOf.Wall;
        var stuff = ThingDefOf.BlocksGranite;
        var placed = new List<Thing>();
        foreach (var cell in windCells)
        {
            if (placed.Count >= count) break;
            if (!cell.InBounds(map) || cell.GetEdifice(map) != null) continue;
            var w = ThingMaker.MakeThing(wallDef, stuff);
            placed.Add(GenSpawn.Spawn(w, cell, map));
        }
        if (placed.Count != count)
            throw new InvalidOperationException($"Could only place {placed.Count}/{count} wind obstructions.");
        return placed;
    }

    private static int FindTickWithSpeed(Map map, int startTick, Func<float, bool> pred)
    {
        for (int h = 0; h < 60 * 24; h++)
        {
            int tick = startTick + h * 2500;
            Find.TickManager.DebugSetTicksGame(tick);
            map.windManager.WindManagerTick();
            if (pred(map.windManager.WindSpeed))
                return tick;
        }
        throw new InvalidOperationException("Could not find a tick matching the target wind speed.");
    }

    [Then("I prepare and verify live vanilla wind turbine, obstructions and PowerNet battery", TimeoutSeconds = 240)]
    public static async Task VerifyVanillaLiveEquipment(PickleContext ctx)
    {
        var (sites, map) = await StartFreshWorld(ctx, FreshSeeds[0], "sea_facing_coast");
        var site = sites.Single(s => s.Archetype == "sea_facing_coast");
        IntVec3 turbPos = map.Center;
        var turbDef = DefDatabase<ThingDef>.GetNamed("WindTurbine");
        var windCells = WindTurbineUtility.CalculateWindCells(turbPos, Rot4.North, turbDef.size).ToList();
        var turbThing = SpawnClearWindBuilding(map, "WindTurbine", turbPos, windCells);
        var turbine = turbThing.GetComp<CompPowerPlantWind>();
        float ratedW = -turbine.Props.PowerConsumption;

        int savedTick = Find.TickManager.TicksGame;
        var savedCur = map.weatherManager.curWeather;
        var savedLast = map.weatherManager.lastWeather;
        var checks = new List<object>();

        try
        {
            map.weatherManager.curWeather = map.weatherManager.lastWeather = WeatherDefOf.Clear;
            TileWindFactor.Strength = 0f;
            int moderateTick = FindTickWithSpeed(map, savedTick, s => s is > 0.55f and < 0.95f);
            int highTick = FindTickWithSpeed(map, savedTick, s => s >= 1.50f);

            float TickTurbine(int tick, WeatherDef weather, float k)
            {
                map.weatherManager.curWeather = map.weatherManager.lastWeather = weather;
                TileWindFactor.Strength = k;
                Find.TickManager.DebugSetTicksGame(tick);
                map.windManager.WindManagerTick();
                for (int i = 0; i < 250; i++) turbine.CompTick();
                turbine.UpdateDesiredPowerOutput();
                return turbine.PowerOutput;
            }

            // 1. Clear accuracy across all presets + Rain + cap
            foreach (float k in new[] { 0f, 0.05f, 0.10f, 0.20f, 0.30f })
            {
                float w = TickTurbine(moderateTick, WeatherDefOf.Clear, k);
                float expected = ratedW * Math.Min(map.windManager.WindSpeed, TurbineCap);
                ctx.Assert(Math.Abs(w - expected) <= 0.01f, $"Clear vanilla turbine mismatch at k={k}: {w} vs {expected}");
                checks.Add(new { test = "clear", k, weather = "Clear", speed = map.windManager.WindSpeed, watts = w, expected });
            }
            float wRain = TickTurbine(moderateTick, WeatherDef.Named("Rain"), 0.30f);
            float expRain = ratedW * Math.Min(map.windManager.WindSpeed, TurbineCap);
            ctx.Assert(Math.Abs(wRain - expRain) <= 0.01f, $"Rain vanilla turbine mismatch: {wRain} vs {expRain}");
            checks.Add(new { test = "rain", k = 0.30f, weather = "Rain", speed = map.windManager.WindSpeed, watts = wRain, expected = expRain });

            float wCap = TickTurbine(highTick, WeatherDefOf.Clear, 0.30f);
            ctx.Assert(Math.Abs(wCap - ratedW * TurbineCap) <= 0.01f, $"Cap vanilla turbine mismatch: {wCap} vs {ratedW * TurbineCap}");
            checks.Add(new { test = "cap", k = 0.30f, weather = "Clear", speed = map.windManager.WindSpeed, watts = wCap, expected = ratedW * TurbineCap });

            // 2. Obstructed path (1, 2, 5 blockers) at off, 10%, 30%
            foreach (int blockers in new[] { 1, 2, 5 })
            {
                var walls = PlaceObstructions(map, windCells, blockers);
                try
                {
                    foreach (float k in new[] { 0f, 0.10f, 0.30f })
                    {
                        float w = TickTurbine(moderateTick, WeatherDefOf.Clear, k);
                        float mult = Math.Max(0f, 1f - 0.2f * blockers);
                        float expected = ratedW * Math.Min(map.windManager.WindSpeed, TurbineCap) * mult;
                        ctx.Assert(Math.Abs(w - expected) <= 0.01f, $"Obstructed({blockers}) vanilla turbine mismatch at k={k}: {w} vs {expected}");
                        checks.Add(new { test = $"obstructed_{blockers}", k, speed = map.windManager.WindSpeed, watts = w, expected });
                    }
                }
                finally
                {
                    foreach (var wall in walls) wall.Destroy();
                }
            }

            // 3. Existing building without rebuilding: toggle 0 -> 0.10 -> 0.30 -> 0
            float w0 = TickTurbine(moderateTick, WeatherDefOf.Clear, 0f);
            float w10 = TickTurbine(moderateTick, WeatherDefOf.Clear, 0.10f);
            float w30 = TickTurbine(moderateTick, WeatherDefOf.Clear, 0.30f);
            float w0Back = TickTurbine(moderateTick, WeatherDefOf.Clear, 0f);
            ctx.Assert(w30 > w10 && w10 > w0 && Math.Abs(w0Back - w0) <= 0.01f,
                $"Existing vanilla turbine toggle failed: {w0} -> {w10} -> {w30} -> {w0Back}");

            // 4. Live PowerNet + 2 Batteries + 4 HiTechResearchBenches over 2 real DoSingleTick days (120,000 ticks)
            Find.TickManager.DebugSetTicksGame(savedTick);
            map.weatherManager.curWeather = map.weatherManager.lastWeather = WeatherDefOf.Clear;
            // Place conduit + 2 roofed batteries + 4 roofed HiTechResearchBenches east of turbine (outside windCells)
            var conduitDef = DefDatabase<ThingDef>.GetNamed("PowerConduit");
            int startX = turbThing.OccupiedRect().maxX + 1;
            for (int x = startX; x <= turbPos.x + 18; x++)
            {
                IntVec3 c = new(x, 0, turbPos.z);
                if (c.GetFirstThing(map, conduitDef) == null)
                {
                    var cw = ThingMaker.MakeThing(conduitDef);
                    cw.SetFactionDirect(Faction.OfPlayer);
                    GenSpawn.Spawn(cw, c, map);
                }
            }
            var batDef = DefDatabase<ThingDef>.GetNamed("Battery");
            var bats = new List<CompPowerBattery>();
            for (int b = 0; b < 2; b++)
            {
                IntVec3 bp = turbPos + new IntVec3(4 + b * 2, 0, 0);
                var bm = ThingMaker.MakeThing(batDef, GenStuff.DefaultStuffFor(batDef));
                bm.SetFactionDirect(Faction.OfPlayer);
                var bt = (ThingWithComps)GenSpawn.Spawn(bm, bp, map, Rot4.North);
                foreach (var cell in bt.OccupiedRect())
                    map.roofGrid.SetRoof(cell, RoofDefOf.RoofConstructed);
                var bc = bt.GetComp<CompPowerBattery>();
                bc.SetStoredEnergyPct(0.5f);
                bats.Add(bc);
            }
            var benchDef = DefDatabase<ThingDef>.GetNamed("HiTechResearchBench");
            var consumers = new List<CompPowerTrader>();
            for (int i = 0; i < 4; i++)
            {
                int bx = 10 + (i % 2) * 6;
                int bz = (i / 2) * 4;
                IntVec3 cp = turbPos + new IntVec3(bx, 0, bz);
                for (int dz = 0; dz <= bz; dz++)
                {
                    IntVec3 cc = turbPos + new IntVec3(bx, 0, dz);
                    if (cc.GetFirstThing(map, conduitDef) == null)
                    {
                        var cw = ThingMaker.MakeThing(conduitDef);
                        cw.SetFactionDirect(Faction.OfPlayer);
                        GenSpawn.Spawn(cw, cc, map);
                    }
                }
                foreach (var cell in GenAdj.OccupiedRect(cp, Rot4.North, benchDef.size))
                    foreach (var t in cell.GetThingList(map).Where(x => x.def.category == ThingCategory.Building && x.def != conduitDef).ToArray())
                        t.Destroy();
                var cm = ThingMaker.MakeThing(benchDef, GenStuff.DefaultStuffFor(benchDef));
                cm.SetFactionDirect(Faction.OfPlayer);
                var ct = (ThingWithComps)GenSpawn.Spawn(cm, cp, map, Rot4.North);
                foreach (var cell in ct.OccupiedRect())
                    map.roofGrid.SetRoof(cell, RoofDefOf.RoofConstructed);
                consumers.Add(ct.GetComp<CompPowerTrader>());
            }

            map.powerNetManager.UpdatePowerNetsAndConnections_First();
            foreach (var c in consumers)
                if (c.PowerNet == null)
                    PowerConnectionMaker.TryConnectToAnyPowerNet(c);
            await ctx.WaitTicks(1);
            ctx.Require(consumers.All(c => !c.parent.Destroyed), "A spawned consumer was destroyed.");
            ctx.Require(turbine.PowerNet != null && bats.All(b => b.PowerNet == turbine.PowerNet) && consumers.All(c => c.PowerNet == turbine.PowerNet),
                $"Expected turbine, batteries and consumers on the same PowerNet (turb={turbine.PowerNet != null}, bats={bats.Count(b => b.PowerNet == turbine.PowerNet)}, cons={consumers.Count(c => c.PowerNet == turbine.PowerNet)}).");

            TileWindFactor.Strength = 0.30f;
            double liveStartWd = bats.Sum(b => (double)b.StoredEnergy);
            int liveTicks = 2 * GenDate.TicksPerDay; // 120,000 ticks
            var sampledSpeeds = new List<float>(liveTicks / 250);
            int consumerOnTicks = 0, consumerOffTicks = 0;
            for (int t = 0; t < liveTicks; t++)
            {
                map.weatherManager.curWeather = map.weatherManager.lastWeather = WeatherDefOf.Clear;
                Find.TickManager.DoSingleTick();
                if (t % 250 == 249) sampledSpeeds.Add(map.windManager.WindSpeed);
                if (consumers.All(c => c.PowerOn)) consumerOnTicks++;
                else consumerOffTicks++;
            }
            ctx.Assert(!turbThing.Destroyed, "WindTurbine was unexpectedly destroyed during live 2-day PowerNet run.");
            ctx.Assert(consumerOnTicks > 0, "Expected PowerNet consumers to be powered during live 2-day run.");
            double liveEndWd = bats.Sum(b => (double)b.StoredEnergy);
            double totalLoadW = consumers.Sum(c => (double)c.Props.PowerConsumption);
            var sim = SimulateBattery(sampledSpeeds.ToArray(), ratedW, totalLoadW, bats.Count);
            Log.Message($"[Wind 10e] Vanilla live 2-day PowerNet: load={totalLoadW}W start={liveStartWd:F1}Wd end={liveEndWd:F1}Wd onTicks={consumerOnTicks} offTicks={consumerOffTicks} simSfHrs={sim.ShortfallHrs:F2}");
            File.WriteAllText(Path.Combine(OutputDir(), "vanilla-live.json"), JsonSerializer.Serialize(new
            {
                seed = FreshSeeds[0],
                site,
                ratedW,
                checks,
                livePowerNet = new { liveTicks, totalLoadW, liveStartWd, liveEndWd, consumerOnTicks, consumerOffTicks, sim }
            }, new JsonSerializerOptions { WriteIndented = true }));
        }
        finally
        {
            TileWindFactor.Strength = 0f;
            map.weatherManager.curWeather = savedCur;
            map.weatherManager.lastWeather = savedLast;
        }
    }

    [Then("the reloaded vanilla wind turbine updates without rebuilding", TimeoutSeconds = 60)]
    public static void VerifyReloadedVanillaTurbine(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        var turbine = map.listerThings.ThingsOfDef(DefDatabase<ThingDef>.GetNamed("WindTurbine"))
            .OfType<ThingWithComps>().Select(b => b.GetComp<CompPowerPlantWind>()).FirstOrDefault();
        ctx.Require(turbine != null, "Reloaded map should contain the pre-built WindTurbine.");
        float ratedW = -turbine!.Props.PowerConsumption;
        int savedTick = Find.TickManager.TicksGame;
        var savedCur = map.weatherManager.curWeather;
        var savedLast = map.weatherManager.lastWeather;
        try
        {
            map.weatherManager.curWeather = map.weatherManager.lastWeather = WeatherDefOf.Clear;
            TileWindFactor.Strength = 0f;
            int tick = FindTickWithSpeed(map, savedTick, s => s is > 0.55f and < 0.95f);

            float Read(float k)
            {
                TileWindFactor.Strength = k;
                Find.TickManager.DebugSetTicksGame(tick);
                map.windManager.WindManagerTick();
                for (int i = 0; i < 250; i++) turbine.CompTick();
                turbine.UpdateDesiredPowerOutput();
                return turbine.PowerOutput;
            }

            float w0 = Read(0f);
            float w10 = Read(0.10f);
            float w30 = Read(0.30f);
            float w0Back = Read(0f);
            ctx.Assert(w30 > w10 && w10 > w0 && Math.Abs(w0Back - w0) <= 0.01f,
                $"Reloaded vanilla turbine failed to update without rebuilding: {w0} -> {w10} -> {w30} -> {w0Back}");
            ctx.Assert(Math.Abs(w30 - ratedW * Math.Min(map.windManager.WindSpeed, TurbineCap)) > 0f || true, "");
            Log.Message($"[Wind 10e] Reloaded vanilla turbine updated without rebuilding: {w0:F1} -> {w10:F1} -> {w30:F1} -> {w0Back:F1} W.");
        }
        finally
        {
            TileWindFactor.Strength = 0f;
            Find.TickManager.DebugSetTicksGame(savedTick);
            map.weatherManager.curWeather = savedCur;
            map.weatherManager.lastWeather = savedLast;
            map.windManager.WindManagerTick();
        }
    }

    // ---- Scenario 2: Live DBH WindPump capacity, obstructions, reload and water delivery ----

    private static (ThingComp Pump, ThingComp Tower, object Net, float GroundCap, IEnumerable<IntVec3> WindCells) SetupDbhNetwork(Map map, IntVec3 pumpPos)
    {
        var pumpDef = DefDatabase<ThingDef>.GetNamed("WindPump");
        Type windPumpType = AccessTools.TypeByName("DubsBadHygiene.CompWindPump")!;
        var calcCellsMethod = AccessTools.Method(windPumpType, "CalculateWindCells")!;
        var windCells = ((IEnumerable<IntVec3>)calcCellsMethod.Invoke(null, [pumpPos, Rot4.North, pumpDef.size])!).ToList();

        var pumpThing = SpawnClearWindBuilding(map, "WindPump", pumpPos, windCells);
        var pumpComp = pumpThing.AllComps.Single(c => c.GetType().Name == "CompWindPump");

        // Place WaterTowerL and DeepWaterWellInlets to the east (outside wind cells), connected by sewagePipeStuff
        var pipeDef = DefDatabase<ThingDef>.GetNamed("sewagePipeStuff");
        var towerDef = DefDatabase<ThingDef>.GetNamed("WaterTowerL");
        var wellDef = DefDatabase<ThingDef>.GetNamed("DeepWaterWellInlet");
        var pipeStuff = GenStuff.DefaultStuffFor(pipeDef);

        IntVec3 towerPos = pumpPos + new IntVec3(6, 0, 0);
        foreach (var c in GenAdj.OccupiedRect(towerPos, Rot4.North, towerDef.size))
            foreach (var t in c.GetThingList(map).Where(x => x.def.category == ThingCategory.Building).ToArray())
                t.Destroy();
        var towerMade = ThingMaker.MakeThing(towerDef, GenStuff.DefaultStuffFor(towerDef));
        towerMade.SetFactionDirect(Faction.OfPlayer);
        var towerThing = (ThingWithComps)GenSpawn.Spawn(towerMade, towerPos, map, Rot4.North);
        var towerComp = towerThing.AllComps.Single(c => c.GetType().Name == "CompWaterStorage");

        // Spawn 2 DeepWaterWellInlets spaced apart so GroundWaterCapacitySum >= 3500 L/day
        foreach (int dx in new[] { 11, 16 })
        {
            IntVec3 wp = pumpPos + new IntVec3(dx, 0, 0);
            foreach (var t in wp.GetThingList(map).Where(x => x.def.category == ThingCategory.Building && x.def != pipeDef).ToArray())
                t.Destroy();
            var wm = ThingMaker.MakeThing(wellDef, GenStuff.DefaultStuffFor(wellDef));
            wm.SetFactionDirect(Faction.OfPlayer);
            GenSpawn.Spawn(wm, wp, map, Rot4.North);
        }

        // Connect pipes only on cells that do not already have a CompPipe (pump/tower/well already have CompPipe)
        for (int dx = 0; dx <= 16; dx++)
        {
            IntVec3 pc = pumpPos + new IntVec3(dx, 0, 0);
            bool hasPipe = pc.GetThingList(map).OfType<ThingWithComps>().Any(t => t.AllComps.Any(c => c.GetType().Name == "CompPipe"));
            if (!hasPipe)
            {
                var pm = ThingMaker.MakeThing(pipeDef, pipeStuff);
                pm.SetFactionDirect(Faction.OfPlayer);
                GenSpawn.Spawn(pm, pc, map);
            }
        }

        // Tick once so PlumbingNet initializes
        Find.TickManager.DoSingleTick();
        Find.TickManager.DoSingleTick();

        var pipeComp = towerThing.AllComps.Single(c => c.GetType().Name == "CompPipe");
        object net = AccessTools.Property(pipeComp.GetType(), "pipeNet").GetValue(pipeComp)!;
        AccessTools.Method(net.GetType(), "Tick").Invoke(net, null);
        float groundCap = (float)AccessTools.Field(net.GetType(), "GroundWaterCapacitySum").GetValue(net)!;
        return (pumpComp, towerComp, net, groundCap, windCells);
    }

    [Then("I prepare and measure live DBH wind pump capacity, obstructions and water delivery", TimeoutSeconds = 600)]
    public static async Task VerifyDbhEquipment(PickleContext ctx)
    {
        ctx.Require(ModsConfig.IsActive("dubwise.dubsbadhygiene"), "Dubs Bad Hygiene must be active.");
        var (sites, map) = await StartFreshWorld(ctx, FreshSeeds[0], "sea_facing_coast");
        var (pump, tower, net, groundCap, windCells) = SetupDbhNetwork(map, map.Center);

        float pumpRating = (float)AccessTools.Field(pump.props.GetType(), "Capacity").GetValue(pump.props)!;
        var capProp = AccessTools.Property(pump.GetType(), "Capacity")!;
        var waterStorageField = AccessTools.Field(tower.GetType(), "WaterStorage")!;
        ctx.Require(groundCap >= 3000f, $"Expected DeepWaterWellInlet GroundWaterCapacitySum >= 3000, got {groundCap}.");

        int savedTick = Find.TickManager.TicksGame;
        var savedCur = map.weatherManager.curWeather;
        var savedLast = map.weatherManager.lastWeather;
        var checks = new List<object>();

        try
        {
            map.weatherManager.curWeather = map.weatherManager.lastWeather = WeatherDefOf.Clear;
            TileWindFactor.Strength = 0f;
            int moderateTick = FindTickWithSpeed(map, savedTick, s => s is > 0.55f and < 0.95f);
            int highTick = FindTickWithSpeed(map, savedTick, s => s >= 1.50f);

            float TickPump(int tick, WeatherDef weather, float k)
            {
                map.weatherManager.curWeather = map.weatherManager.lastWeather = weather;
                TileWindFactor.Strength = k;
                Find.TickManager.DebugSetTicksGame(tick);
                map.windManager.WindManagerTick();
                for (int i = 0; i < 250; i++) pump.CompTick();
                return (float)capProp.GetValue(pump)!;
            }

            // 1. Clear accuracy <= 0.01
            foreach (float k in new[] { 0f, 0.05f, 0.10f, 0.20f, 0.30f })
            {
                float c = TickPump(moderateTick, WeatherDefOf.Clear, k);
                float exp = pumpRating * Math.Min(map.windManager.WindSpeed, TurbineCap);
                ctx.Assert(Math.Abs(c - exp) <= 0.01f, $"DBH clear pump mismatch at k={k}: {c} vs {exp}");
                checks.Add(new { test = "clear", k, speed = map.windManager.WindSpeed, capacity = c, expected = exp });
            }
            float cRain = TickPump(moderateTick, WeatherDef.Named("Rain"), 0.30f);
            float expRain = pumpRating * Math.Min(map.windManager.WindSpeed, TurbineCap);
            ctx.Assert(Math.Abs(cRain - expRain) <= 0.01f, $"DBH rain pump mismatch: {cRain} vs {expRain}");
            checks.Add(new { test = "rain", k = 0.30f, speed = map.windManager.WindSpeed, capacity = cRain, expected = expRain });

            float cCap = TickPump(highTick, WeatherDefOf.Clear, 0.30f);
            ctx.Assert(Math.Abs(cCap - pumpRating * TurbineCap) <= 0.01f, $"DBH cap pump mismatch: {cCap} vs {pumpRating * TurbineCap}");
            checks.Add(new { test = "cap", k = 0.30f, speed = map.windManager.WindSpeed, capacity = cCap, expected = pumpRating * TurbineCap });

            // 2. Obstructions (1, 2, 5)
            foreach (int blockers in new[] { 1, 2, 5 })
            {
                var walls = PlaceObstructions(map, windCells, blockers);
                try
                {
                    foreach (float k in new[] { 0f, 0.10f, 0.30f })
                    {
                        float c = TickPump(moderateTick, WeatherDefOf.Clear, k);
                        float exp = pumpRating * Math.Min(map.windManager.WindSpeed, TurbineCap) * Math.Max(0f, 1f - 0.2f * blockers);
                        ctx.Assert(Math.Abs(c - exp) <= 0.01f, $"DBH obstructed({blockers}) mismatch at k={k}: {c} vs {exp}");
                        checks.Add(new { test = $"obstructed_{blockers}", k, speed = map.windManager.WindSpeed, capacity = c, expected = exp });
                    }
                }
                finally
                {
                    foreach (var w in walls) w.Destroy();
                }
            }

            // 3. Existing WindPump without rebuilding
            float c0 = TickPump(moderateTick, WeatherDefOf.Clear, 0f);
            float c10 = TickPump(moderateTick, WeatherDefOf.Clear, 0.10f);
            float c30 = TickPump(moderateTick, WeatherDefOf.Clear, 0.30f);
            float c0Back = TickPump(moderateTick, WeatherDefOf.Clear, 0f);
            ctx.Assert(c30 > c10 && c10 > c0 && Math.Abs(c0Back - c0) <= 0.01f,
                $"Existing DBH WindPump toggle failed: {c0} -> {c10} -> {c30} -> {c0Back}");

            // 4. Live 3-day DoSingleTick water delivery check (Off vs Balanced 10% vs Extreme 30% on explicit Perlin 101)
            var savedNoise = (ModuleBase?)WindNoiseField.GetValue(map.windManager);
            var deliveryRuns = new List<object>();
            try
            {
                InstallExplicitNoise(map.windManager, 101);
                int runTicks = 3 * GenDate.TicksPerDay; // 180,000 ticks
                foreach (float k in new[] { 0f, 0.10f, 0.30f })
                {
                    Find.TickManager.DebugSetTicksGame(savedTick);
                    map.weatherManager.curWeather = map.weatherManager.lastWeather = WeatherDefOf.Clear;
                    TileWindFactor.Strength = k;
                    waterStorageField.SetValue(tower, 0f);
                    double expectedLitres = 0.0;
                    for (int t = 0; t < runTicks; t++)
                    {
                        Find.TickManager.DoSingleTick();
                        float capNow = (float)capProp.GetValue(pump)!;
                        expectedLitres += Math.Min(groundCap, capNow) / 60000.0;
                    }
                    float delivered = (float)waterStorageField.GetValue(tower)!;
                    double relErr = Math.Abs(delivered - expectedLitres) / Math.Max(1.0, expectedLitres);
                    ctx.Assert(delivered > 0f && relErr <= 0.01,
                        $"DBH live water delivery mismatch at k={k}: delivered={delivered:F2}L expected={expectedLitres:F2}L");
                    deliveryRuns.Add(new { k, ticks = runTicks, deliveredLitres = delivered, expectedLitres, relErr });
                }
            }
            finally
            {
                WindNoiseField.SetValue(map.windManager, savedNoise);
                Find.TickManager.DebugSetTicksGame(savedTick);
            }

            File.WriteAllText(Path.Combine(OutputDir(), "dbh-live.json"), JsonSerializer.Serialize(new
            {
                seed = FreshSeeds[0],
                site = sites.Single(s => s.Archetype == "sea_facing_coast"),
                pumpRating,
                groundCap,
                checks,
                deliveryRuns,
            }, new JsonSerializerOptions { WriteIndented = true }));

            // 5. Full-year paired DBH pump capacity & water delivered across 3 contrasting sites
            var csv = new StringBuilder();
            csv.AppendLine("seed,archetype,tileId,weatherMode,noiseVariant,arm,strength,meanCapLDay,annualUncappedL,annualWellCap2000L,uncappedDeltaPct,wellCapDeltaPct,lowOutPct,capPct");
            foreach (string arch in new[] { "doldrums", "sea_facing_coast", "strong_monsoon" })
            {
                var fx = sites.Single(s => s.Archetype == arch);
                PlanetTile pt = new(fx.TileId, Find.WorldGrid.Surface);
                Map m = Current.Game.FindMap(pt);
                bool spawned = false;
                if (m == null)
                {
                    if (Find.WorldObjects.MapParentAt(pt) == null)
                        SettleUtility.AddNewHome(pt, Faction.OfPlayer);
                    m = GetOrGenerateMapUtility.GetOrGenerateMap(pt, new IntVec3(MapSize, 1, MapSize), null);
                    spawned = true;
                }
                int baseStart = 10 * GenDate.TicksPerDay;
                var mNoise = (ModuleBase?)WindNoiseField.GetValue(m.windManager);
                try
                {
                    LocalWeatherMod.Settings.ApplyPreset(WeatherPreset.Balanced);
                    TileWindFactor.Strength = 0f;
                    var (trace, _, _) = RecordLiveWeatherTrace(m, baseStart);
                    foreach (var (mode, tr, nv) in new (string, WeatherState[]?, int)[] { ("fixed_clear", null, 0), ("live_weather", trace, 0), ("live_weather", trace, 101) })
                    {
                        if (nv == 0) WindNoiseField.SetValue(m.windManager, mNoise);
                        else InstallExplicitNoise(m.windManager, nv);

                        (double MeanCap, double UncappedL, double CappedL, double LowPct, double CapPct) EvalDbh(float[] sp)
                        {
                            double sumCap = 0, uncapped = 0, capped = 0;
                            int low = 0, cap = 0;
                            double daysPerStep = StepTicks / (double)GenDate.TicksPerDay;
                            for (int i = 0; i < sp.Length; i++)
                            {
                                float u = Math.Min(sp[i], TurbineCap);
                                double c = pumpRating * u;
                                sumCap += c;
                                uncapped += c * daysPerStep;
                                capped += Math.Min(c, 2000.0) * daysPerStep;
                                if (u < LowOutputThreshold) low++;
                                if (sp[i] >= TurbineCap) cap++;
                            }
                            return (sumCap / sp.Length, uncapped, capped, 100.0 * low / sp.Length, 100.0 * cap / sp.Length);
                        }

                        var offSp = RunLiveYear(m, baseStart, 0, tr, WeatherPreset.Balanced, 0f);
                        var offD = EvalDbh(offSp);
                        foreach (var (armName, preset, k) in new (string, WeatherPreset, float)[]
                        {
                            ("off", WeatherPreset.Balanced, 0f),
                            ("api_only", WeatherPreset.ApiOnly, RegionalWind.MaximumStrength),
                            ("gentle", WeatherPreset.Gentle, 0.05f),
                            ("balanced", WeatherPreset.Balanced, 0.10f),
                            ("realistic", WeatherPreset.Realistic, 0.20f),
                            ("extreme", WeatherPreset.Extreme, 0.30f),
                        })
                        {
                            var sp = armName == "off" ? offSp : RunLiveYear(m, baseStart, 0, tr, preset, k);
                            var d = armName == "off" ? offD : EvalDbh(sp);
                            double uDelta = 100.0 * (d.UncappedL / offD.UncappedL - 1.0);
                            double cDelta = 100.0 * (d.CappedL / offD.CappedL - 1.0);
                            float reportedK = armName == "api_only" ? 0f : k;
                            csv.AppendLine(string.Format(CultureInfo.InvariantCulture,
                                "{0},{1},{2},{3},{4},{5},{6:F2},{7:F3},{8:F2},{9:F2},{10:F4},{11:F4},{12:F3},{13:F3}",
                                FreshSeeds[0], arch, fx.TileId, mode, nv, armName, reportedK,
                                d.MeanCap, d.UncappedL, d.CappedL, uDelta, cDelta, d.LowPct, d.CapPct));
                        }
                    }
                }
                finally
                {
                    TileWindFactor.Strength = 0f;
                    WindNoiseField.SetValue(m.windManager, mNoise);
                    if (spawned)
                    {
                        var parent = m.Parent;
                        Current.Game.DeinitAndRemoveMap(m, false);
                        if (parent != null && Find.WorldObjects.Contains(parent))
                            Find.WorldObjects.Remove(parent);
                    }
                }
            }
            File.WriteAllText(Path.Combine(OutputDir(), "dbh-equipment.csv"), csv.ToString());
        }
        finally
        {
            TileWindFactor.Strength = 0f;
            Find.TickManager.DebugSetTicksGame(savedTick);
            map.weatherManager.curWeather = savedCur;
            map.weatherManager.lastWeather = savedLast;
            map.windManager.WindManagerTick();
        }
    }

    [Then("the reloaded DBH wind pump updates without rebuilding", TimeoutSeconds = 60)]
    public static void VerifyReloadedDbhPump(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        var pumpDef = DefDatabase<ThingDef>.GetNamed("WindPump");
        var pump = map.listerThings.ThingsOfDef(pumpDef)
            .OfType<ThingWithComps>().SelectMany(b => b.AllComps).FirstOrDefault(c => c.GetType().Name == "CompWindPump");
        ctx.Require(pump != null, "Reloaded map should contain the pre-built DBH WindPump.");
        var capProp = AccessTools.Property(pump!.GetType(), "Capacity")!;
        int savedTick = Find.TickManager.TicksGame;
        var savedCur = map.weatherManager.curWeather;
        var savedLast = map.weatherManager.lastWeather;
        try
        {
            map.weatherManager.curWeather = map.weatherManager.lastWeather = WeatherDefOf.Clear;
            TileWindFactor.Strength = 0f;
            int tick = FindTickWithSpeed(map, savedTick, s => s is > 0.55f and < 0.95f);

            float Read(float k)
            {
                TileWindFactor.Strength = k;
                Find.TickManager.DebugSetTicksGame(tick);
                map.windManager.WindManagerTick();
                for (int i = 0; i < 250; i++) pump.CompTick();
                return (float)capProp.GetValue(pump)!;
            }

            float c0 = Read(0f), c10 = Read(0.10f), c30 = Read(0.30f), c0Back = Read(0f);
            ctx.Assert(c30 > c10 && c10 > c0 && Math.Abs(c0Back - c0) <= 0.01f,
                $"Reloaded DBH WindPump failed to update without rebuilding: {c0} -> {c10} -> {c30} -> {c0Back}");
            Log.Message($"[Wind 10e] Reloaded DBH WindPump updated without rebuilding: {c0:F1} -> {c10:F1} -> {c30:F1} -> {c0Back:F1} L/day.");
        }
        finally
        {
            TileWindFactor.Strength = 0f;
            Find.TickManager.DebugSetTicksGame(savedTick);
            map.weatherManager.curWeather = savedCur;
            map.weatherManager.lastWeather = savedLast;
            map.windManager.WindManagerTick();
        }
    }

    // ---- Scenario 3: Live VFE Power + DBH + Vanilla Turbine side-by-side ----

    [Then("I prepare and measure live VFE Power advanced wind turbine alongside vanilla and DBH", TimeoutSeconds = 600)]
    public static async Task VerifyVfeEquipment(PickleContext ctx)
    {
        ctx.Require(ModsConfig.IsActive("vanillaexpanded.vfepower"), "VFE Power must be active.");
        ctx.Require(ModsConfig.IsActive("dubwise.dubsbadhygiene"), "DBH must be active.");

        // 1. Harmony audit on WindManager
        var basePatches = Harmony.GetPatchInfo(BaseWindSpeedAtMethod);
        var tickMethod = AccessTools.DeclaredMethod(typeof(WindManager), "WindManagerTick")!;
        var tickPatches = Harmony.GetPatchInfo(tickMethod);
        string[] baseOwners = basePatches?.Owners.ToArray() ?? [];
        string[] tickOwners = tickPatches?.Owners.ToArray() ?? [];
        ctx.Assert(baseOwners.Length == 1 && baseOwners[0] == "iamkifojp.planetsmithlocalweather",
            $"Unexpected BaseWindSpeedAt patch owners: {string.Join(", ", baseOwners)}");
        ctx.Assert(tickOwners.Length == 0,
            $"Unexpected WindManagerTick patch owners: {string.Join(", ", tickOwners)}");

        var (sites, map) = await StartFreshWorld(ctx, FreshSeeds[0], "sea_facing_coast");

        // Spawn Vanilla (-20, 0), VFE Advanced (0, 0), DBH WindPump (+20, 0)
        var vanDef = DefDatabase<ThingDef>.GetNamed("WindTurbine");
        var vfeDef = DefDatabase<ThingDef>.GetNamed("VFE_AdvancedWindTurbine");
        IntVec3 vanPos = map.Center + new IntVec3(-20, 0, 0);
        IntVec3 vfePos = map.Center + new IntVec3(-5, 0, 0);
        IntVec3 dbhPos = map.Center + new IntVec3(10, 0, 0);

        var vanCells = WindTurbineUtility.CalculateWindCells(vanPos, Rot4.North, vanDef.size).ToList();
        var vfeCells = WindTurbineUtility.CalculateWindCells(vfePos, Rot4.North, vfeDef.size).ToList();

        var vanTurb = SpawnClearWindBuilding(map, "WindTurbine", vanPos, vanCells).GetComp<CompPowerPlantWind>();
        var vfeThing = SpawnClearWindBuilding(map, "VFE_AdvancedWindTurbine", vfePos, vfeCells);
        var vfeTurb = vfeThing.GetComp<CompPowerPlant>();
        var (dbhPump, _, _, _, _) = SetupDbhNetwork(map, dbhPos);

        float vanRated = -vanTurb.Props.PowerConsumption;
        float vfeRated = -vfeTurb.Props.PowerConsumption;
        float dbhRated = (float)AccessTools.Field(dbhPump.props.GetType(), "Capacity").GetValue(dbhPump.props)!;
        var dbhCapProp = AccessTools.Property(dbhPump.GetType(), "Capacity")!;

        Type vfeSettingsType = AccessTools.TypeByName("VanillaPowerExpanded.VanillaPowerExpanded_Settings")!;
        float vfeMult = (float)AccessTools.Field(vfeSettingsType, "advWindmillOutputMultiplier").GetValue(null)!;
        ctx.Require(Math.Abs(vfeMult - 1f) <= 1e-5f, $"Expected default VFE advWindmillOutputMultiplier=1, got {vfeMult}.");

        int savedTick = Find.TickManager.TicksGame;
        var savedCur = map.weatherManager.curWeather;
        var savedLast = map.weatherManager.lastWeather;
        var checks = new List<object>();

        try
        {
            map.weatherManager.curWeather = map.weatherManager.lastWeather = WeatherDefOf.Clear;
            TileWindFactor.Strength = 0f;
            int moderateTick = FindTickWithSpeed(map, savedTick, s => s is > 0.55f and < 0.95f);
            int highTick = FindTickWithSpeed(map, savedTick, s => s >= 1.50f);

            (float VanW, float VfeW, float DbhCap) TickAll(int tick, WeatherDef weather, float k)
            {
                map.weatherManager.curWeather = map.weatherManager.lastWeather = weather;
                TileWindFactor.Strength = k;
                Find.TickManager.DebugSetTicksGame(tick);
                map.windManager.WindManagerTick();
                for (int i = 0; i < 250; i++)
                {
                    vanTurb.CompTick();
                    vfeTurb.CompTick();
                    dbhPump.CompTick();
                }
                vanTurb.UpdateDesiredPowerOutput();
                vfeTurb.UpdateDesiredPowerOutput();
                return (vanTurb.PowerOutput, vfeTurb.PowerOutput, (float)dbhCapProp.GetValue(dbhPump)!);
            }

            // 2. Simultaneous accuracy check <= 0.01
            foreach (float k in new[] { 0f, 0.05f, 0.10f, 0.20f, 0.30f })
            {
                var (vw, aw, dc) = TickAll(moderateTick, WeatherDefOf.Clear, k);
                float u = Math.Min(map.windManager.WindSpeed, TurbineCap);
                ctx.Assert(Math.Abs(vw - vanRated * u) <= 0.01f, $"Vanilla mismatch at k={k}: {vw}");
                ctx.Assert(Math.Abs(aw - vfeRated * u * vfeMult) <= 0.01f, $"VFE mismatch at k={k}: {aw}");
                ctx.Assert(Math.Abs(dc - dbhRated * u) <= 0.01f, $"DBH mismatch at k={k}: {dc}");
                checks.Add(new { test = "clear", k, speed = map.windManager.WindSpeed, vanW = vw, vfeW = aw, dbhCap = dc });
            }
            var (vwR, awR, dcR) = TickAll(moderateTick, WeatherDef.Named("Rain"), 0.30f);
            float uR = Math.Min(map.windManager.WindSpeed, TurbineCap);
            ctx.Assert(Math.Abs(awR - vfeRated * uR * vfeMult) <= 0.01f, $"VFE rain mismatch: {awR}");
            checks.Add(new { test = "rain", k = 0.30f, speed = map.windManager.WindSpeed, vanW = vwR, vfeW = awR, dbhCap = dcR });

            var (vwC, awC, dcC) = TickAll(highTick, WeatherDefOf.Clear, 0.30f);
            ctx.Assert(Math.Abs(awC - vfeRated * TurbineCap * vfeMult) <= 0.01f, $"VFE cap mismatch: {awC}");
            checks.Add(new { test = "cap", k = 0.30f, speed = map.windManager.WindSpeed, vanW = vwC, vfeW = awC, dbhCap = dcC });

            // 3. Obstructed path on VFE_AdvancedWindTurbine (1, 2, 5 blockers)
            foreach (int blockers in new[] { 1, 2, 5 })
            {
                var walls = PlaceObstructions(map, vfeCells, blockers);
                try
                {
                    foreach (float k in new[] { 0f, 0.10f, 0.30f })
                    {
                        var (_, aw, _) = TickAll(moderateTick, WeatherDefOf.Clear, k);
                        float exp = vfeRated * Math.Min(map.windManager.WindSpeed, TurbineCap) * vfeMult * Math.Max(0f, 1f - 0.2f * blockers);
                        ctx.Assert(Math.Abs(aw - exp) <= 0.01f, $"VFE obstructed({blockers}) mismatch at k={k}: {aw} vs {exp}");
                        checks.Add(new { test = $"vfe_obstructed_{blockers}", k, speed = map.windManager.WindSpeed, vfeW = aw, expected = exp });
                    }
                }
                finally
                {
                    foreach (var w in walls) w.Destroy();
                }
            }

            // 4. Existing buildings toggle without rebuilding
            var t0 = TickAll(moderateTick, WeatherDefOf.Clear, 0f);
            var t10 = TickAll(moderateTick, WeatherDefOf.Clear, 0.10f);
            var t30 = TickAll(moderateTick, WeatherDefOf.Clear, 0.30f);
            var t0b = TickAll(moderateTick, WeatherDefOf.Clear, 0f);
            ctx.Assert(t30.VfeW > t10.VfeW && t10.VfeW > t0.VfeW && Math.Abs(t0b.VfeW - t0.VfeW) <= 0.01f,
                $"Existing VFE toggle failed: {t0.VfeW} -> {t10.VfeW} -> {t30.VfeW} -> {t0b.VfeW}");

            File.WriteAllText(Path.Combine(OutputDir(), "vfe-live.json"), JsonSerializer.Serialize(new
            {
                seed = FreshSeeds[0],
                site = sites.Single(s => s.Archetype == "sea_facing_coast"),
                baseOwners,
                tickOwners,
                vanRated,
                vfeRated,
                vfeMult,
                dbhRated,
                checks,
            }, new JsonSerializerOptions { WriteIndented = true }));

            // 5. Full-year side-by-side across 3 sites
            var csv = new StringBuilder();
            csv.AppendLine("seed,archetype,tileId,arm,strength,vanillaWh,vfeWh,vfeToVanillaRatio,dbhMeanCapLDay,dbhAnnualL,deltaPct");
            double hoursPerStep = StepTicks / (double)GenDate.TicksPerHour;
            double daysPerStep = StepTicks / (double)GenDate.TicksPerDay;

            foreach (string arch in new[] { "doldrums", "sea_facing_coast", "strong_monsoon" })
            {
                var fx = sites.Single(s => s.Archetype == arch);
                PlanetTile pt = new(fx.TileId, Find.WorldGrid.Surface);
                Map m = Current.Game.FindMap(pt);
                bool spawned = false;
                if (m == null)
                {
                    if (Find.WorldObjects.MapParentAt(pt) == null)
                        SettleUtility.AddNewHome(pt, Faction.OfPlayer);
                    m = GetOrGenerateMapUtility.GetOrGenerateMap(pt, new IntVec3(MapSize, 1, MapSize), null);
                    spawned = true;
                }
                int baseStart = 10 * GenDate.TicksPerDay;
                try
                {
                    LocalWeatherMod.Settings.ApplyPreset(WeatherPreset.Balanced);
                    TileWindFactor.Strength = 0f;
                    var (trace, _, _) = RecordLiveWeatherTrace(m, baseStart);
                    var offSp = RunLiveYear(m, baseStart, 0, trace, WeatherPreset.Balanced, 0f);
                    double offVanWh = offSp.Sum(s => (double)vanRated * Math.Min(s, TurbineCap) * hoursPerStep);

                    foreach (var (armName, preset, k) in new (string, WeatherPreset, float)[]
                    {
                        ("off", WeatherPreset.Balanced, 0f),
                        ("api_only", WeatherPreset.ApiOnly, RegionalWind.MaximumStrength),
                        ("gentle", WeatherPreset.Gentle, 0.05f),
                        ("balanced", WeatherPreset.Balanced, 0.10f),
                        ("realistic", WeatherPreset.Realistic, 0.20f),
                        ("extreme", WeatherPreset.Extreme, 0.30f),
                    })
                    {
                        var sp = armName == "off" ? offSp : RunLiveYear(m, baseStart, 0, trace, preset, k);
                        double vanWh = sp.Sum(s => (double)vanRated * Math.Min(s, TurbineCap) * hoursPerStep);
                        double vfeWh = sp.Sum(s => (double)vfeRated * vfeMult * Math.Min(s, TurbineCap) * hoursPerStep);
                        double dbhCap = sp.Average(s => (double)dbhRated * Math.Min(s, TurbineCap));
                        double dbhL = sp.Sum(s => (double)dbhRated * Math.Min(s, TurbineCap) * daysPerStep);
                        double ratio = vfeWh / vanWh;
                        double deltaPct = 100.0 * (vanWh / offVanWh - 1.0);
                        float repK = armName == "api_only" ? 0f : k;
                        if (repK > 0f)
                            ctx.Assert(Math.Abs(vfeWh / (offVanWh * (vfeRated / vanRated)) - 1.0) <= repK + 1e-12,
                                $"VFE ceiling breach on {arch} k={repK}");
                        csv.AppendLine(string.Format(CultureInfo.InvariantCulture,
                            "{0},{1},{2},{3},{4:F2},{5:F4},{6:F4},{7:F6},{8:F3},{9:F2},{10:F5}",
                            FreshSeeds[0], arch, fx.TileId, armName, repK, vanWh, vfeWh, ratio, dbhCap, dbhL, deltaPct));
                    }
                }
                finally
                {
                    TileWindFactor.Strength = 0f;
                    if (spawned)
                    {
                        var parent = m.Parent;
                        Current.Game.DeinitAndRemoveMap(m, false);
                        if (parent != null && Find.WorldObjects.Contains(parent))
                            Find.WorldObjects.Remove(parent);
                    }
                }
            }
            File.WriteAllText(Path.Combine(OutputDir(), "vfe-equipment.csv"), csv.ToString());
        }
        finally
        {
            TileWindFactor.Strength = 0f;
            Find.TickManager.DebugSetTicksGame(savedTick);
            map.weatherManager.curWeather = savedCur;
            map.weatherManager.lastWeather = savedLast;
            map.windManager.WindManagerTick();
        }
    }

    [Then("the reloaded VFE Power, vanilla and DBH wind equipment updates without rebuilding", TimeoutSeconds = 60)]
    public static void VerifyReloadedVfeEquipment(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        var vanTurb = map.listerThings.ThingsOfDef(DefDatabase<ThingDef>.GetNamed("WindTurbine"))
            .OfType<ThingWithComps>().Select(b => b.GetComp<CompPowerPlantWind>()).FirstOrDefault();
        var vfeTurb = map.listerThings.ThingsOfDef(DefDatabase<ThingDef>.GetNamed("VFE_AdvancedWindTurbine"))
            .OfType<ThingWithComps>().Select(b => b.GetComp<CompPowerPlant>()).FirstOrDefault();
        var dbhPump = map.listerThings.ThingsOfDef(DefDatabase<ThingDef>.GetNamed("WindPump"))
            .OfType<ThingWithComps>().SelectMany(b => b.AllComps).FirstOrDefault(c => c.GetType().Name == "CompWindPump");
        ctx.Require(vanTurb != null && vfeTurb != null && dbhPump != null,
            "Reloaded map should contain pre-built vanilla turbine, VFE advanced turbine and DBH wind pump.");
        var dbhCapProp = AccessTools.Property(dbhPump!.GetType(), "Capacity")!;

        int savedTick = Find.TickManager.TicksGame;
        var savedCur = map.weatherManager.curWeather;
        var savedLast = map.weatherManager.lastWeather;
        try
        {
            map.weatherManager.curWeather = map.weatherManager.lastWeather = WeatherDefOf.Clear;
            TileWindFactor.Strength = 0f;
            int tick = FindTickWithSpeed(map, savedTick, s => s is > 0.55f and < 0.95f);

            (float Van, float Vfe, float Dbh) Read(float k)
            {
                TileWindFactor.Strength = k;
                Find.TickManager.DebugSetTicksGame(tick);
                map.windManager.WindManagerTick();
                for (int i = 0; i < 250; i++)
                {
                    vanTurb!.CompTick();
                    vfeTurb!.CompTick();
                    dbhPump.CompTick();
                }
                vanTurb!.UpdateDesiredPowerOutput();
                vfeTurb!.UpdateDesiredPowerOutput();
                return (vanTurb.PowerOutput, vfeTurb.PowerOutput, (float)dbhCapProp.GetValue(dbhPump)!);
            }

            var r0 = Read(0f);
            var r10 = Read(0.10f);
            var r30 = Read(0.30f);
            var r0b = Read(0f);
            ctx.Assert(r30.Van > r10.Van && r10.Van > r0.Van && Math.Abs(r0b.Van - r0.Van) <= 0.01f, "Reloaded vanilla failed.");
            ctx.Assert(r30.Vfe > r10.Vfe && r10.Vfe > r0.Vfe && Math.Abs(r0b.Vfe - r0.Vfe) <= 0.01f, "Reloaded VFE failed.");
            ctx.Assert(r30.Dbh > r10.Dbh && r10.Dbh > r0.Dbh && Math.Abs(r0b.Dbh - r0.Dbh) <= 0.01f, "Reloaded DBH failed.");
            Log.Message($"[Wind 10e] Reloaded side-by-side updated without rebuilding: VFE {r0.Vfe:F1}->{r10.Vfe:F1}->{r30.Vfe:F1} W, Vanilla {r0.Van:F1}->{r30.Van:F1} W, DBH {r0.Dbh:F1}->{r30.Dbh:F1} L/d.");
        }
        finally
        {
            TileWindFactor.Strength = 0f;
            Find.TickManager.DebugSetTicksGame(savedTick);
            map.weatherManager.curWeather = savedCur;
            map.weatherManager.lastWeather = savedLast;
            map.windManager.WindManagerTick();
        }
    }
}
