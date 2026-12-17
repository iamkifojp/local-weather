using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using HarmonyLib;
using LocalWeatherReleaseChecks;
using PlanetsmithLocalWeather;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;
using Verse.Profile;

namespace LocalWeatherConsumer;

[PickleSteps]
public static class ReleaseBenchmarkSteps
{
    private const string BetaSeed = "local-weather-parity-beta";
    private const int MapSize = 75;
    private static readonly string[] ParitySeeds =
    [
        "local-weather-parity-alpha",
        "local-weather-parity-beta",
        "local-weather-parity-gamma",
    ];

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    private static bool LocalWeatherLoaded =>
        ModLister.GetActiveModWithIdentifier("iamkifojp.planetsmithlocalweather") != null;

    private static bool PlanetsmithLoaded =>
        ModLister.GetActiveModWithIdentifier("aspctt.planetsmith") != null;

    // ---- Reflection bridges for optional Planetsmith & Local Weather ----

    private static object? PushDefaultPlanetsmithPending()
    {
        if (!PlanetsmithLoaded)
            return null;
        Type? paramType = FindType("Planetsmith.PlanetsmithWorldParameters");
        Type? settingsType = FindType("Planetsmith.PlanetsmithWorldSettings");
        PropertyInfo? pendingProp = paramType?.GetProperty("Pending", BindingFlags.Public | BindingFlags.Static);
        if (pendingProp == null || settingsType == null)
            return null;
        object? previous = pendingProp.GetValue(null);
        pendingProp.SetValue(null, Activator.CreateInstance(settingsType));
        return previous;
    }

    private static void PopPlanetsmithPending(object? previous)
    {
        if (!PlanetsmithLoaded)
            return;
        Type? paramType = FindType("Planetsmith.PlanetsmithWorldParameters");
        PropertyInfo? pendingProp = paramType?.GetProperty("Pending", BindingFlags.Public | BindingFlags.Static);
        pendingProp?.SetValue(null, previous);
    }

    private static (float[]? Monsoon, float[]? Coastal, float[]? Continentality, float[]? Aridity) ReadPlanetsmithArrays()
    {
        Type? cache = FindType("Planetsmith.Generation.PlanetsmithClimateCache");
        if (cache == null)
            return default;
        return (
            GetArray(cache, "MonsoonStrength"),
            GetArray(cache, "CoastalAnomaly"),
            GetArray(cache, "Continentality"),
            GetArray(cache, "AridityIndex")
        );

        static float[]? GetArray(Type t, string name) =>
            t.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as float[];
    }

    private static Type? FindType(string fullName)
    {
        foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type? t = asm.GetType(fullName, throwOnError: false);
            if (t != null)
                return t;
        }
        return null;
    }

    private static float SwingFactorFormula(float continentality, float aridity)
    {
        float damp = Mathf.Clamp01(aridity / 0.8f);
        float raw = 0.65f + 0.60f * continentality + 0.20f * (1f - damp);
        return Math.Clamp(raw, 0.85f, 1.15f);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void DisableDiagnosticsForBenchmark()
    {
        Type? modType = FindType("PlanetsmithLocalWeather.LocalWeatherMod");
        PropertyInfo? settingsProp = modType?.GetProperty("Settings", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        object? settings = settingsProp?.GetValue(null);
        if (settings == null)
            return;
        FieldInfo? diagField = settings.GetType().GetField("Diagnostics", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        diagField?.SetValue(settings, false);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string DescribeLocalWeatherState()
    {
        CapabilitySnapshot caps = LocalWeatherAPI.Capabilities;
        return $"v{LocalWeatherAPI.ApiVersion} active={caps.Active}";
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void AssertLocalWeatherOnMaps(PickleContext ctx)
    {
        ctx.Assert(LocalWeatherAPI.ApiVersion == 1, "Expected LocalWeatherAPI v1.");
        const WeatherCapabilities gameplay = WeatherCapabilities.SeasonalRain |
            WeatherCapabilities.CoastalFog | WeatherCapabilities.DailyTemperature;
        ctx.Assert((LocalWeatherAPI.Capabilities.Active & gameplay) == gameplay,
            "Expected all Balanced gameplay capabilities active after adding Local Weather.");
        bool rainApplied = false;
        bool fogApplied = false;
        bool temperatureApplied = false;
        foreach (Map map in Find.Maps)
        {
            ctx.Assert(LocalWeatherAPI.TryGetTileClimate(map.Tile, out TileClimate climate) &&
                       climate.Has(ClimateFields.AnnualRainfall | ClimateFields.AnnualTemperature),
                $"Expected tile climate on map {map.Tile}.");
            ctx.Assert(LocalWeatherAPI.TryGetConditions(map, out Conditions cond) && !string.IsNullOrEmpty(cond.WeatherDefName),
                $"Expected live conditions on map {map.Tile}.");
            bool windExpected = (LocalWeatherAPI.Capabilities.Active & WeatherCapabilities.RegionalWind) != 0;
            ctx.Assert(LocalWeatherAPI.TryGetWind(map, out WindSample wind) && wind.HasRegionalInputs &&
                       float.IsFinite(wind.ObservedWindSpeed) && wind.RegionalWindEnabled == windExpected,
                $"Expected valid wind sample on map {map.Tile}, got {wind} (expectedEnabled={windExpected}).");
            float? optionalFactor = OptionalWind.ReadFactor(map);
            ctx.Assert(OptionalWind.HasWindCapability() && optionalFactor == wind.RegionalFactor,
                $"The optional wind binding read {optionalFactor} on map {map.Tile}, expected {wind.RegionalFactor}.");
            int start = Find.TickManager.TicksGame;
            try
            {
                for (int day = 0; day < 60; day += 5)
                {
                    Find.TickManager.DebugSetTicksGame(start + day * GenDate.TicksPerDay);
                    ctx.Assert(LocalWeatherAPI.TryGetModifiers(map, WeatherDef.Named("Rain"), out Modifiers rain) &&
                               rain.WeatherEnabled && rain.DailySwingEnabled,
                        $"Expected enabled rain and temperature modifiers on map {map.Tile}. Got {rain}.");
                    ctx.Assert(LocalWeatherAPI.TryGetModifiers(map, WeatherDef.Named("Fog"), out Modifiers fog) &&
                               fog.WeatherEnabled,
                        $"Expected an enabled fog modifier on map {map.Tile}. Got {fog}.");
                    rainApplied |= rain.WeatherReason == FactorReason.Applied && rain.WeatherFactor != 1f;
                    fogApplied |= fog.WeatherReason == FactorReason.Applied && fog.WeatherFactor != 1f;
                    temperatureApplied |= rain.DailySwingReason == FactorReason.Applied && rain.DailySwingFactor != 1f;
                }
            }
            finally
            {
                Find.TickManager.DebugSetTicksGame(start);
            }
        }
        ctx.Assert(rainApplied && fogApplied && temperatureApplied,
            $"Expected actual effects across the loaded maps. Rain={rainApplied}, fog={fogApplied}, temperature={temperatureApplied}.");
        bool windActive = (LocalWeatherAPI.Capabilities.Active & WeatherCapabilities.RegionalWind) != 0;
        Log.Message($"[Local Weather compat] added-save effects rain={rainApplied}, fog={fogApplied}, temperature={temperatureApplied}, windActive={windActive}.");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void AssertClimateUnavailableOnMaps(PickleContext ctx)
    {
        foreach (Map map in Find.Maps)
        {
            ctx.Assert(!LocalWeatherAPI.TryGetTileClimate(map.Tile, out _),
                $"Expected climate unavailable without Planetsmith cache on map {map.Tile}.");
            ctx.Assert(LocalWeatherAPI.TryGetModifiers(map, WeatherDef.Named("Rain"), out Modifiers mods) &&
                       mods.WeatherFactor == 1f && mods.DailySwingFactor == 1f,
                $"Expected neutral modifiers without Planetsmith cache on map {map.Tile}, got {mods}.");
            ctx.Assert(LocalWeatherAPI.TryGetWind(map, out WindSample wind) && !wind.HasRegionalInputs &&
                       wind.RegionalFactor == 1f && float.IsFinite(wind.ObservedWindSpeed),
                $"Expected neutral wind sample without Planetsmith cache on map {map.Tile}, got {wind}.");
            ctx.Assert(OptionalWind.ReadFactor(map) == 1f,
                $"The optional wind binding should read a neutral factor on map {map.Tile}.");
            // Tick twice so when regional wind is enabled, the one-time missing-inputs warning fires live once.
            map.windManager.WindManagerTick();
            map.windManager.WindManagerTick();
        }
    }

    [Then("I record Tilt-only hourly offsets from the loaded benchmark save")]
    public static void RecordTiltOnly(PickleContext ctx)
    {
        ctx.Require(!LocalWeatherLoaded && ModsConfig.IsActive("sjaandi.realtiltmod"),
            "Expected Tilt without Local Weather.");
        TiltOffsetSample sample = TiltOffsetSample.Read(Find.CurrentMap);
        ctx.Assert(sample.OffsetBits.Distinct().Count() > 1 &&
                   sample.OffsetBits.All(bits => float.IsFinite(BitConverter.Int32BitsToSingle(bits))),
            "Expected finite and varying Tilt offsets.");
        File.WriteAllText(Path.Combine(GenFilePaths.SaveDataFolderPath, "tilt-only-offsets.json"),
            JsonSerializer.Serialize(sample, JsonOptions));
    }

    // ---- 1. Performance benchmark saves & runs ----

    [Then("I create 1-map and 3-map benchmark saves on {string}", TimeoutSeconds = 170)]
    public static async Task CreateBenchmarkSaves(PickleContext ctx, string seed)
    {
        List<PlanetTile> tiles = await StartWorldAndPickThreeMaps(ctx, seed);
        GameDataSaveLoader.SaveGame("perf-1map");
        await ctx.WaitFrames(2);

        for (int i = 1; i < tiles.Count; i++)
        {
            SettleUtility.AddNewHome(tiles[i], Faction.OfPlayer);
            GetOrGenerateMapUtility.GetOrGenerateMap(tiles[i], new IntVec3(MapSize, 1, MapSize), null);
        }
        ctx.Require(Find.Maps.Count == 3, $"Expected 3 maps, got {Find.Maps.Count}.");
        GameDataSaveLoader.SaveGame("perf-3map");
        await ctx.WaitFrames(2);
        Log.Message($"[Local Weather perf] Created perf-1map (tile {tiles[0].tileId}) and perf-3map (tiles {string.Join(",", tiles.Select(t => t.tileId))}).");
    }

    private static List<double>? pendingWorldGenMs;
    private static PerfColonyResult? pendingOneMap;

    [Then("I measure 30% worldgen timing across three parity seeds", TimeoutSeconds = 180)]
    public static void MeasureWorldGen(PickleContext ctx)
    {
        if (LocalWeatherLoaded)
            DisableDiagnosticsForBenchmark();

        List<double> worldGenMs = [];
        foreach (string seed in ParitySeeds)
        {
            object? prevPending = PushDefaultPlanetsmithPending();
            try
            {
                MemoryUtility.ClearAllMapsAndWorld();
                Current.ProgramState = ProgramState.Entry;
                Current.Game = new Game
                {
                    InitData = new GameInitData(),
                    Scenario = ScenarioDefOf.Crashlanded.scenario,
                };
                Find.Scenario.PreConfigure();
                Current.Game.storyteller = new Storyteller(StorytellerDefOf.Cassandra, DifficultyDefOf.Easy);
                Rand.PushState(5122);
                Stopwatch sw = Stopwatch.StartNew();
                try
                {
                    Current.Game.World = WorldGenerator.GenerateWorld(0.3f, seed, OverallRainfall.Normal,
                        OverallTemperature.Normal, OverallPopulation.Normal, LandmarkDensity.Normal);
                }
                finally
                {
                    sw.Stop();
                    Rand.PopState();
                }
                worldGenMs.Add(sw.Elapsed.TotalMilliseconds);
            }
            finally
            {
                Find.World?.Dispose();
                Current.Game = null;
                Game.ClearCaches();
                PopPlanetsmithPending(prevPending);
            }
        }
        pendingWorldGenMs = worldGenMs;
        Log.Message($"[Local Weather perf] worldgen 30% med={Percentile(worldGenMs, 0.5):F1}ms ({string.Join(", ", worldGenMs.Select(m => $"{m:F1}"))})");
    }

    [Then("I measure warmed colony tick performance for {int} map", TimeoutSeconds = 180)]
    public static void MeasureOneMapPerf(PickleContext ctx, int expectedMaps)
    {
        if (LocalWeatherLoaded)
            DisableDiagnosticsForBenchmark();
        pendingOneMap = BenchmarkLoadedMaps(ctx, expectedMaps);
        Log.Message($"[Local Weather perf] {expectedMaps}-map med={pendingOneMap.MedianTickMs:F4}ms p95={pendingOneMap.P95TickMs:F4}ms alloc/tick={pendingOneMap.BytesPerTick:F1}B");
    }

    [Then("I measure warmed colony tick performance for {int} maps and write the benchmark report", TimeoutSeconds = 180)]
    public static void MeasureThreeMapPerfAndReport(PickleContext ctx, int expectedMaps)
    {
        string modeLabel = "Absent";
        if (LocalWeatherLoaded)
        {
            DisableDiagnosticsForBenchmark();
            modeLabel = DescribeLocalWeatherState();
        }

        PerfColonyResult threeMap = BenchmarkLoadedMaps(ctx, expectedMaps);
        List<double> worldGenMs = pendingWorldGenMs ?? [];
        PerfColonyResult oneMap = pendingOneMap ?? threeMap;

        Map sampleMap = Find.Maps[0];
        MethodInfo oddsMethod = typeof(WeatherDecider).GetMethod("CurrentWeatherCommonality", BindingFlags.Instance | BindingFlags.NonPublic)!;
        WeatherDef rain = WeatherDef.Named("Rain");
        double oddsSink = 0;
        for (int i = 0; i < 2000; i++)
            oddsSink += (float)oddsMethod.Invoke(sampleMap.weatherDecider, [rain])!;
        long oddsAllocBefore = GC.GetAllocatedBytesForCurrentThread();
        Stopwatch oddsSw = Stopwatch.StartNew();
        for (int i = 0; i < 200000; i++)
            oddsSink += (float)oddsMethod.Invoke(sampleMap.weatherDecider, [rain])!;
        oddsSw.Stop();
        long oddsAlloc = GC.GetAllocatedBytesForCurrentThread() - oddsAllocBefore;

        float sunSink = 0f;
        PlanetTile sampleTile = sampleMap.Tile;
        for (int i = 0; i < 2000; i++)
            sunSink += GenTemperature.OffsetFromSunCycle(i, sampleTile);
        long sunAllocBefore = GC.GetAllocatedBytesForCurrentThread();
        Stopwatch sunSw = Stopwatch.StartNew();
        for (int i = 0; i < 200000; i++)
            sunSink += GenTemperature.OffsetFromSunCycle(i, sampleTile);
        sunSw.Stop();
        long sunAlloc = GC.GetAllocatedBytesForCurrentThread() - sunAllocBefore;

        PerfReport report = new(
            Mode: modeLabel,
            LocalWeatherLoaded: LocalWeatherLoaded,
            WorldGen30PctMs: worldGenMs,
            WorldGenMedianMs: worldGenMs.Count > 0 ? Percentile(worldGenMs, 0.5) : 0.0,
            OneMap: oneMap,
            ThreeMap: threeMap,
            WeatherOddsNsPerCall: oddsSw.Elapsed.TotalNanoseconds / 200000.0,
            WeatherOddsAllocBytes: oddsAlloc,
            OffsetFromSunCycleNsPerCall: sunSw.Elapsed.TotalNanoseconds / 200000.0,
            OffsetFromSunCycleAllocBytes: sunAlloc,
            Sink: oddsSink + sunSink);

        string outPath = Path.Combine(GenFilePaths.SaveDataFolderPath, "perf-report.json");
        File.WriteAllText(outPath, JsonSerializer.Serialize(report, JsonOptions));
        Log.Message($"[Local Weather perf] {modeLabel} | worldgen med={report.WorldGenMedianMs:F1}ms | " +
                    $"1-map med={oneMap.MedianTickMs:F4}ms p95={oneMap.P95TickMs:F4}ms p99={oneMap.P99TickMs:F4}ms alloc/tick={oneMap.BytesPerTick:F1}B | " +
                    $"3-map med={threeMap.MedianTickMs:F4}ms p95={threeMap.P95TickMs:F4}ms p99={threeMap.P99TickMs:F4}ms alloc/tick={threeMap.BytesPerTick:F1}B | " +
                    $"sun={report.OffsetFromSunCycleNsPerCall:F0}ns ({sunAlloc}B) odds={report.WeatherOddsNsPerCall:F0}ns");
    }

    private const string RuntimeOwner = "iamkifojp.planetsmithlocalweather";
    private const string CounterOwner = RuntimeOwner + ".consumersmoke.r5";
    private const int WarmTicks = 9000, SampleTicks = 9000;
    private static int solarCalls, oddsCalls;
    private static void CountSolar() => solarCalls++;
    private static void CountOdds() => oddsCalls++;

    private static object Snapshot() => new
    {
        Tick = GenTicks.TicksGame,
        Maps = Find.Maps.Select(m => new
        {
            m.uniqueID,
            Things = m.listerThings.AllThings.Count,
            Pawns = m.mapPawns.AllPawnsSpawned.Count,
            Colonists = m.mapPawns.FreeColonistsSpawned.Count,
            Jobs = m.mapPawns.AllPawnsSpawned.GroupBy(p => p.CurJob?.def.defName ?? "Idle")
                .ToDictionary(g => g.Key, g => g.Count()),
            Weather = m.weatherManager.curWeather.defName
        }).ToArray()
    };

    [Then("I time wind block {int} with map count {int} and Local Weather {string}", TimeoutSeconds = 90)]
    public static void TimeWindTicks(PickleContext ctx, int block, int maps, string profile)
    {
        ctx.Require(UnityData.IsInMainThread && Find.Maps.Count == maps, $"Expected {maps} maps on main thread.");
        ctx.Require(profile == (LocalWeatherLoaded ? "present" : "absent"), $"Wrong mod set for {profile}.");
        int round = int.Parse(Environment.GetEnvironmentVariable("LW_PERF_ROUND") ?? "1");
        // Rotate the first state across processes. Reverse the second pass to balance drift.
        string[] states = ["ApiOnly", "Off", "Balanced", "Maximum"];
        int index = block <= 4 ? block - 1 : 8 - block;
        ctx.Require(round is >= 1 and <= 4 && block >= 0 && block <= (LocalWeatherLoaded ? 8 : 2),
            "Invalid wind timing round or block.");
        string mode = !LocalWeatherLoaded ? "Absent" : block == 0 ? "Off" : states[(index + round - 1) % states.Length];
        float k = mode switch { "Balanced" => 0.10f, "Maximum" or "ApiOnly" => 0.30f, _ => 0f };
        PropertyInfo? settings = null, strength = null;
        object? original = null, oldStrength = null;
        try
        {
            if (LocalWeatherLoaded)
            {
                settings = AccessTools.Property(FindType("PlanetsmithLocalWeather.LocalWeatherMod"), "Settings");
                original = settings.GetValue(null)!;
                var type = original.GetType();
                var temporary = Activator.CreateInstance(type)!;
                var apply = AccessTools.Method(type, "ApplyPreset");
                string preset = mode == "ApiOnly" ? mode : "Balanced";
                apply.Invoke(temporary, [Enum.Parse(apply.GetParameters()[0].ParameterType, preset)]);
                settings.SetValue(null, temporary);
                DisableDiagnosticsForBenchmark();
                ctx.Require(AccessTools.Field(type, "Diagnostics").GetValue(temporary) is false &&
                    AccessTools.Property(type, "Preset").GetValue(temporary)!.ToString() == preset, "Invalid settings.");
                var factor = FindType("PlanetsmithLocalWeather.TileWindFactor");
                strength = AccessTools.Property(factor, "Strength");
                oldStrength = strength.GetValue(null);
                strength.SetValue(null, k);
                float active = (float)AccessTools.Property(factor, "ActiveStrength").GetValue(null)!;
                ctx.Require(active == (mode == "ApiOnly" ? 0f : k), "Unexpected active wind strength.");
            }

            using var rng = Rand.Block(5122);
            var initial = Snapshot();
            int tick = GenTicks.TicksGame;
            var tiles = Find.Maps.Select(m => m.Tile.tileId).ToArray();
            long[] elapsed = new long[SampleTicks];
            for (int i = 0; i < WarmTicks; i++)
                Find.TickManager.DoSingleTick();
            var start = Snapshot();
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < elapsed.Length; i++)
            {
                long t = Stopwatch.GetTimestamp();
                Find.TickManager.DoSingleTick();
                elapsed[i] = Stopwatch.GetTimestamp() - t;
            }
            long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            ctx.Require(GenTicks.TicksGame == tick + WarmTicks + SampleTicks && Find.Maps.Count == maps,
                "Incomplete wind benchmark block.");
            if (LocalWeatherLoaded)
                ctx.Require(AccessTools.Property(FindType("PlanetsmithLocalWeather.WindSpeedPatch"), "IsActive")
                    .GetValue(null) is true, "Wind patch inactive.");
            if (block == 0)
            {
                Log.Message($"[Wind timing] Unscored {mode} warmup completed at tick {GenTicks.TicksGame}.");
                return;
            }
            var report = new { round, block, mode, maps, tiles, initial, start, end = Snapshot(),
                WarmTicks, Stopwatch.Frequency, bytes, elapsed };
            File.WriteAllText(Path.Combine(GenFilePaths.SaveDataFolderPath, $"wind-{maps}-{block}.json"),
                JsonSerializer.Serialize(report, JsonOptions));
        }
        finally
        {
            strength?.SetValue(null, oldStrength);
            settings?.SetValue(null, original);
        }
    }

    [Then("I run R5 block {int} in {string} mode", TimeoutSeconds = 60)]
    public static void DiagnoseTicks(PickleContext ctx, int block, string mode)
    {
        ctx.Require(Find.Maps.Count == 3 && UnityData.IsInMainThread, "Expected three maps on main thread.");
        // Count runs install prefixes in dedicated launches. Timed launches never install them.
        bool count = mode == "Count";
        bool remove = mode == "Removed";
        ctx.Require(LocalWeatherLoaded || mode == "Fresh", "Only Fresh allows an absent mod.");
        var targets = new[]
        {
            AccessTools.DeclaredMethod(typeof(GenTemperature), "OffsetFromSunCycle", [typeof(int), typeof(PlanetTile)]),
            AccessTools.DeclaredMethod(typeof(WeatherDecider), "CurrentWeatherCommonality", [typeof(WeatherDef)])
        };
        static MethodInfo? Hook(MethodInfo target) =>
            Harmony.GetPatchInfo(target)?.Postfixes.SingleOrDefault(p => p.owner == RuntimeOwner)?.PatchMethod;
        static bool HasCounter(MethodInfo target) =>
            Harmony.GetPatchInfo(target)?.Owners.Contains(CounterOwner) == true;

        var hooks = targets.Select(Hook).ToArray();
        ctx.Require(hooks.All(h => (h != null) == LocalWeatherLoaded) && !targets.Any(HasCounter),
            "Unexpected initial hook set.");
        var runtime = new Harmony(RuntimeOwner);
        var counter = new Harmony(CounterOwner);
        var settings = LocalWeatherLoaded
            ? AccessTools.Property(FindType("PlanetsmithLocalWeather.LocalWeatherMod"), "Settings") : null;
        object? original = settings?.GetValue(null);
        try
        {
            if (LocalWeatherLoaded)
            {
                // Swap a temporary settings instance, leaving the saved settings object untouched.
                Type type = original!.GetType();
                string preset = mode switch
                {
                    "Count" or "Fresh" => AccessTools.Property(type, "Preset").GetValue(original)!.ToString()!,
                    "Removed" => "ApiOnly",
                    _ => mode
                };
                ctx.Require(preset is "ApiOnly" or "Balanced", $"Unexpected R5 preset {preset}.");
                var apply = AccessTools.Method(type, "ApplyPreset");
                object temporary = Activator.CreateInstance(type)!;
                apply.Invoke(temporary, [Enum.Parse(apply.GetParameters()[0].ParameterType, preset)]);
                settings!.SetValue(null, temporary);
                DisableDiagnosticsForBenchmark();
                ctx.Require(AccessTools.Field(type, "Diagnostics").GetValue(temporary) is false, "Diagnostics enabled.");
            }
            if (remove)
                foreach (var target in targets)
                    runtime.Unpatch(target, HarmonyPatchType.Postfix, RuntimeOwner);
            if (count)
            {
                counter.Patch(targets[0], prefix: new HarmonyMethod(typeof(ReleaseBenchmarkSteps), nameof(CountSolar)));
                counter.Patch(targets[1], prefix: new HarmonyMethod(typeof(ReleaseBenchmarkSteps), nameof(CountOdds)));
            }
            ctx.Require(targets.All(t => HasCounter(t) == count && (Hook(t) != null) == (LocalWeatherLoaded && !remove)),
                "Unexpected R5 instrumentation.");
            string state = LocalWeatherLoaded ? DescribeLocalWeatherState() : "Absent";
            using var rng = Rand.Block(5122);
            // Pickle advances a variable number of ticks while the loaded map fades in.
            int initialTick = GenTicks.TicksGame;
            var initial = Snapshot();
            int[]? sun = count ? new int[WarmTicks + SampleTicks] : null;
            int[]? odds = count ? new int[WarmTicks + SampleTicks] : null;
            long[]? elapsed = count ? null : new long[WarmTicks + SampleTicks];
            Run(0, WarmTicks);
            var start = Snapshot();
            Run(WarmTicks, WarmTicks + SampleTicks);
            var report = new
            {
                Mode = mode, State = state, WarmTicks, Stopwatch.Frequency,
                Initial = initial, Start = start, End = Snapshot(), Sun = sun, Odds = odds, Elapsed = elapsed
            };
            File.WriteAllText(Path.Combine(GenFilePaths.SaveDataFolderPath, $"r5-{block}.json"),
                JsonSerializer.Serialize(report, JsonOptions));
            ctx.Require(GenTicks.TicksGame == initialTick + WarmTicks + SampleTicks, "Incomplete tick block.");

            void Run(int first, int end)
            {
                for (int i = first; i < end; i++)
                {
                    if (count)
                    {
                        solarCalls = oddsCalls = 0;
                        Find.TickManager.DoSingleTick();
                        sun![i] = solarCalls;
                        odds![i] = oddsCalls;
                    }
                    else
                    {
                        long before = Stopwatch.GetTimestamp();
                        Find.TickManager.DoSingleTick();
                        elapsed![i] = Stopwatch.GetTimestamp() - before;
                    }
                }
            }
        }
        finally
        {
            settings?.SetValue(null, original);
            for (int i = 0; i < targets.Length; i++)
            {
                if (count)
                    counter.Unpatch(targets[i], HarmonyPatchType.Prefix, CounterOwner);
                if (remove && Hook(targets[i]) == null)
                    runtime.Patch(targets[i], postfix: new HarmonyMethod(hooks[i]));
            }
            ctx.Require(!targets.Any(HasCounter) && hooks.SequenceEqual(targets.Select(Hook)) &&
                ReferenceEquals(settings?.GetValue(null), original), "R5 cleanup failed.");
        }
    }

    private static PerfColonyResult BenchmarkLoadedMaps(PickleContext ctx, int expectedMaps)
    {
        ctx.Require(Find.Maps.Count == expectedMaps, $"Expected {expectedMaps} maps, got {Find.Maps.Count}.");

        // Warmup 600 ticks
        for (int i = 0; i < 600; i++)
            Find.TickManager.DoSingleTick();

        const int blocks = 3;
        const int ticksPerBlock = 3000;
        List<double> allTickMs = new(blocks * ticksPerBlock);
        List<double> blockMedians = [];
        List<long> blockAllocs = [];

        for (int b = 0; b < blocks; b++)
        {
            List<double> blockTicks = new(ticksPerBlock);
            long allocBefore = GC.GetTotalAllocatedBytes(precise: true);
            for (int t = 0; t < ticksPerBlock; t++)
            {
                long t0 = Stopwatch.GetTimestamp();
                Find.TickManager.DoSingleTick();
                double ms = Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
                blockTicks.Add(ms);
                allTickMs.Add(ms);
            }
            long allocAfter = GC.GetTotalAllocatedBytes(precise: true);
            blockMedians.Add(Percentile(blockTicks, 0.5));
            blockAllocs.Add(Math.Max(0L, allocAfter - allocBefore));
        }

        double totalAlloc = blockAllocs.Sum();
        return new PerfColonyResult(
            Maps: expectedMaps,
            MeasuredTicks: allTickMs.Count,
            MedianTickMs: Percentile(allTickMs, 0.5),
            MeanTickMs: allTickMs.Average(),
            P95TickMs: Percentile(allTickMs, 0.95),
            P99TickMs: Percentile(allTickMs, 0.99),
            MaxTickMs: allTickMs.Max(),
            BlockMediansMs: blockMedians,
            BlockAllocatedBytes: blockAllocs,
            BytesPerTick: totalAlloc / allTickMs.Count);
    }

    private static double Percentile(List<double> values, double p)
    {
        List<double> sorted = [.. values];
        sorted.Sort();
        int idx = Math.Clamp((int)Math.Round(p * (sorted.Count - 1)), 0, sorted.Count - 1);
        return sorted[idx];
    }

    private sealed record PerfColonyResult(
        int Maps, int MeasuredTicks, double MedianTickMs, double MeanTickMs, double P95TickMs, double P99TickMs, double MaxTickMs,
        List<double> BlockMediansMs, List<long> BlockAllocatedBytes, double BytesPerTick);

    private sealed record PerfReport(
        string Mode, bool LocalWeatherLoaded, List<double> WorldGen30PctMs, double WorldGenMedianMs,
        PerfColonyResult OneMap, PerfColonyResult ThreeMap,
        double WeatherOddsNsPerCall, long WeatherOddsAllocBytes,
        double OffsetFromSunCycleNsPerCall, long OffsetFromSunCycleAllocBytes,
        double Sink);

    [Then("I run the quadrum matrix with Local Weather absent", TimeoutSeconds = 600)]
    public static async Task MeasureAbsentQuadrums(PickleContext ctx)
    {
        ctx.Require(!LocalWeatherLoaded, "The absent weather control must run without Local Weather.");
        try
        {
            await GenerateWorldAndStartColony(ctx, ElapsedWeatherMatrix.WorldSeed, () => ElapsedWeatherMatrix.FirstTile);
            var maps = ElapsedWeatherMatrix.OpenMaps(ctx, quadrumStudy: true);
            ElapsedWeatherMatrix.WriteReport("quadrums.json", ElapsedWeatherMatrix.MeasureQuadrums("Absent", maps));
        }
        finally
        {
            await DiscardTestGame(ctx);
        }
    }

    [Then("I run the paired elapsed weather matrix with Local Weather absent", TimeoutSeconds = 600)]
    public static async Task MeasureAbsentWeather(PickleContext ctx)
    {
        ctx.Require(!LocalWeatherLoaded, "The absent weather control must run without Local Weather.");
        try
        {
            await GenerateWorldAndStartColony(ctx, ElapsedWeatherMatrix.WorldSeed, () => ElapsedWeatherMatrix.FirstTile);
            var maps = ElapsedWeatherMatrix.OpenMaps(ctx);
            ElapsedWeatherMatrix.WriteReport("weather-matrix-absent.json", ElapsedWeatherMatrix.Measure("Absent", maps));
        }
        finally
        {
            await DiscardTestGame(ctx);
        }
    }

    private static async Task DiscardTestGame(PickleContext ctx)
    {
        GenScene.GoToMainMenu();
        await ctx.WaitUntil(() => Current.ProgramState == ProgramState.Entry && Current.Game == null &&
            !LongEventHandler.AnyEventNowOrWaiting, 30f);
    }

    // ---- 2. Paired real-time survival across four climate sites ----

    private static readonly MethodInfo getRandState = AccessTools.PropertyGetter(typeof(Rand), "StateCompressed");
    private static readonly MethodInfo setRandState = AccessTools.PropertySetter(typeof(Rand), "StateCompressed");
    private static readonly Dictionary<Pawn, string> trackedPawns = [];
    private static readonly List<PawnDeath> deaths = [];
    private static readonly SortedDictionary<string, int> blockedIncidents = new(StringComparer.Ordinal);
    private static string survivalWindow = "Setup";

    [Then("I measure paired real-time survival across four climate sites and write the survival report", TimeoutSeconds = 600)]
    public static async Task MeasureSurvival(PickleContext ctx)
    {
        Harmony patches = new("iamkifojp.planetsmithlocalweather.consumersmoke.survival");
        bool storytellerEnabled = DebugSettings.enableStoryteller;
        try
        {
            DebugSettings.enableStoryteller = false;
            patches.Patch(AccessTools.Method(typeof(IncidentWorker), nameof(IncidentWorker.TryExecute)),
                prefix: new HarmonyMethod(typeof(ReleaseBenchmarkSteps), nameof(BlockIncident)));
            // The disposable colonies have no save lifecycle. Do not let manually driven ticks queue disk writes.
            patches.Patch(AccessTools.Method(typeof(Autosaver), nameof(Autosaver.AutosaverTick)),
                prefix: new HarmonyMethod(typeof(ReleaseBenchmarkSteps), nameof(SkipAutosave)));
            patches.Patch(AccessTools.Method(typeof(Pawn), nameof(Pawn.Kill)),
                prefix: new HarmonyMethod(typeof(ReleaseBenchmarkSteps), nameof(SampleDeath)),
                postfix: new HarmonyMethod(typeof(ReleaseBenchmarkSteps), nameof(RecordDeath)));
            SurvivalCropProbe.Install(patches);
            await MeasureSurvivalWindows(ctx);
        }
        finally
        {
            patches.UnpatchAll(patches.Id);
            SurvivalCropProbe.Clear();
            DebugSettings.enableStoryteller = storytellerEnabled;
            trackedPawns.Clear();
            deaths.Clear();
            blockedIncidents.Clear();
            survivalWindow = "Setup";
            await DiscardTestGame(ctx);
        }
    }

    private static bool SkipAutosave() => false;

    private static bool BlockIncident(IncidentWorker __instance, ref bool __result)
    {
        string name = __instance.def.defName;
        blockedIncidents[name] = blockedIncidents.GetValueOrDefault(name) + 1;
        __result = false;
        return false;
    }

    private static void SampleDeath(Pawn __instance, DamageInfo? dinfo, Hediff? exactCulprit, out PawnDeath? __state)
    {
        __state = null;
        if (__instance.Dead || !trackedPawns.TryGetValue(__instance, out string? role))
            return;

        Map? map = __instance.MapHeld;
        Caravan? caravan = __instance.GetCaravan();
        PlanetTile tile = map?.Tile ?? caravan?.Tile ?? PlanetTile.Invalid;
        string? cell = map == null ? null : __instance.PositionHeld.ToString();
        string health = string.Join(", ", __instance.health.hediffSet.hediffs.Select(h =>
            $"{h.def.defName} ({h.Part?.def.defName ?? "whole body"}, severity {h.Severity:F3})"));
        __state = new PawnDeath(survivalWindow, role, __instance.ThingID, GenTicks.TicksGame, GenTicks.TicksAbs,
            tile.tileId, map?.uniqueID, cell, caravan?.ID, dinfo?.Def.defName, dinfo?.Instigator?.ThingID,
            exactCulprit?.def.defName, __instance.AmbientTemperature, health);
    }

    private static void RecordDeath(Pawn __instance, PawnDeath? __state)
    {
        if (__state == null || !__instance.Dead)
            return;
        deaths.Add(__state);
        Log.Message("[Local Weather survival death] " + JsonSerializer.Serialize(__state));
    }

    [Given("I audit the fixed survival tiles using the original climate rankings", TimeoutSeconds = 170)]
    public static async Task AuditSurvivalSites(PickleContext ctx)
    {
        await GenerateWorldAndStartColony(ctx, BetaSeed, () =>
        {
            Dictionary<string, PlanetTile> sites = SelectSurvivalSites(ctx);
            RequireSurvivalSites(ctx, sites);
            return sites["temperate coast"];
        });
        await DiscardTestGame(ctx);
    }

    private static Dictionary<string, PlanetTile> SelectSurvivalSites(PickleContext ctx)
    {
        Dictionary<string, PlanetTile> sites = [];
        var (_, _, continentality, aridity) = ReadPlanetsmithArrays();
        ctx.Require(continentality != null && aridity != null, "Expected Planetsmith climate arrays.");

        PlanetLayer surface = Find.WorldGrid.Surface;
        List<(PlanetTile Tile, Tile Data, float Factor, float Inland, float Arid)> forest = [];
        List<(PlanetTile Tile, Tile Data, float Inland, float Arid)> desert = [];

        for (int i = 0; i < surface.TilesCount; i++)
        {
            PlanetTile tile = new(i);
            Tile data = surface.Tiles[i];
            if (data.WaterCovered || !TileFinder.IsValidTileForNewSettlement(tile))
                continue;
            float c = continentality![i];
            float a = aridity![i];
            if (!float.IsFinite(c) || !float.IsFinite(a))
                continue;
            if (data.PrimaryBiome == BiomeDefOf.TemperateForest)
                forest.Add((tile, data, SwingFactorFormula(c, a), c, a));
            else if (data.PrimaryBiome == BiomeDefOf.Desert)
                desert.Add((tile, data, c, a));
        }

        sites["temperate coast"] = forest.OrderBy(t => t.Factor).ThenBy(t => Math.Abs(t.Data.temperature - 12f)).First().Tile;
        sites["temperate interior"] = forest.OrderByDescending(t => t.Factor).ThenBy(t => Math.Abs(t.Data.temperature - 12f)).First().Tile;
        sites["frost margin"] = forest.OrderBy(t => t.Data.temperature).First().Tile;
        sites["desert interior"] = desert.OrderByDescending(t => t.Inland).ThenBy(t => t.Arid).First().Tile;

        foreach (var (name, tile) in sites)
        {
            int id = tile.tileId;
            Log.Message($"[Local Weather survival fixture] {name}: tile {id}, {Find.WorldGrid.LongLatOf(tile)}, " +
                $"{tile.Tile.PrimaryBiome.defName}, mean {tile.Tile.temperature:F2} °C, " +
                $"inland {continentality![id]:F3}, aridity {aridity![id]:F3}, " +
                $"swing factor {SwingFactorFormula(continentality[id], aridity[id]):F3}.");
        }
        return sites;
    }

    private static void RequireSurvivalSites(PickleContext ctx, Dictionary<string, PlanetTile> sites)
    {
        ctx.Require(sites.Values.Select(tile => tile.tileId).SequenceEqual(new[] { 13527, 43654, 25676, 50893 }),
            "Expected the four locked paired survival tiles. See the fixture rankings in the game log.");
    }

    private static async Task MeasureSurvivalWindows(PickleContext ctx)
    {
        string modeLabel = LocalWeatherLoaded ? DescribeLocalWeatherState() : "Absent";
        Dictionary<string, PlanetTile> sites = [];

        await GenerateWorldAndStartColony(ctx, BetaSeed, () =>
        {
            sites = SelectSurvivalSites(ctx);
            RequireSurvivalSites(ctx, sites);
            return sites["temperate coast"];
        });

        Find.TickManager.Pause();
        List<SurvivalSetup> setups = [];
        Pawn awayCaravanPawn, localCaravanPawn;
        int awayTileId;
        using (Rand.Block(ElapsedWeatherMatrix.WorldgenSeed))
        {
            foreach (var (name, tile) in sites)
            {
                Map map = Current.Game.FindMap(tile);
                if (map == null)
                {
                    SettleUtility.AddNewHome(tile, Faction.OfPlayer);
                    map = GetOrGenerateMapUtility.GetOrGenerateMap(tile, new IntVec3(MapSize, 1, MapSize), null);
                }
                SurvivalSetup setup = BuildSurvivalRig(ctx, name, map);
                trackedPawns.Add(setup.OutdoorPawn, $"{name} outdoor");
                trackedPawns.Add(setup.IndoorPawn, $"{name} indoor");
                setups.Add(setup);
            }

            // Create two caravans: one away on a mapless tile, one on temperate coast's tile.
            PlanetTile awayTile = sites["frost margin"];
            PlanetLayer surf = Find.WorldGrid.Surface;
            for (int i = 0; i < surf.TilesCount; i++)
            {
                PlanetTile t = new(i);
                if (!surf.Tiles[i].WaterCovered && Current.Game.FindMap(t) == null && TileFinder.IsValidTileForNewSettlement(t))
                {
                    awayTile = t;
                    break;
                }
            }
            awayTileId = awayTile.tileId;
            awayCaravanPawn = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
            Caravan awayCaravan = CaravanMaker.MakeCaravan([awayCaravanPawn], Faction.OfPlayer, awayTile, addToWorldPawnsIfNotAlready: true);
            Thing mealsAway = ThingMaker.MakeThing(ThingDefOf.MealSurvivalPack);
            mealsAway.stackCount = 20;
            CaravanInventoryUtility.GiveThing(awayCaravan, mealsAway);

            localCaravanPawn = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
            Caravan localCaravan = CaravanMaker.MakeCaravan([localCaravanPawn], Faction.OfPlayer, sites["temperate coast"], addToWorldPawnsIfNotAlready: true);
            Thing mealsLocal = ThingMaker.MakeThing(ThingDefOf.MealSurvivalPack);
            mealsLocal.stackCount = 20;
            CaravanInventoryUtility.GiveThing(localCaravan, mealsLocal);
            trackedPawns.Add(awayCaravanPawn, "mapless caravan");
            trackedPawns.Add(localCaravanPawn, "caravan on temperate coast");
        }

        // Run two 2-day (120,000-tick) real-tick windows in RimWorld's 60-day year: Midsummer (day 20) and AutumnShoulder (day 40).
        List<SurvivalWindowResult> windows = [];
        List<string> failures = [];
        (float Temperature, int GameTick) coldestFrostSample = (float.PositiveInfinity, 0);
        foreach (var (window, day, weatherSeed) in new[] { ("Midsummer", 20, 5122), ("AutumnShoulder", 40, 5123) })
        {
            survivalWindow = window;
            int startTick = day * GenDate.TicksPerDay;
            Find.TickManager.DebugSetTicksGame(startTick);
            int startAbsTick = GenTicks.TicksAbs;
            Find.World.tileTemperatures.ClearCaches();
            ctx.Require(Find.World.gameConditionManager.ActiveConditions.Count == 0,
                "Unexpected world condition in the incident-free survival test.");
            using (Rand.Block(weatherSeed))
            {
                SurvivalCropProbe.Clear();
                foreach (SurvivalSetup s in setups)
                {
                    ctx.Require(s.Map.gameConditionManager.ActiveConditions.Count == 0 && s.Map.weatherDecider.ClearWeatherAllowed,
                        $"Expected no active conditions and Clear weather available at {s.Name}.");
                    s.Map.weatherDecider = new WeatherDecider(s.Map);
                    s.Map.weatherManager.curWeather = s.Map.weatherManager.lastWeather = WeatherDefOf.Clear;
                    s.Map.weatherManager.curWeatherAge = 0;
                    s.Map.weatherManager.ResetSkyTargetLerpCache();
                    foreach (Fire fire in s.Map.listerThings.ThingsOfDef(ThingDefOf.Fire).OfType<Fire>().ToList())
                        fire.Destroy();
                    foreach (Room r in s.Map.regionGrid.AllRooms)
                        r.TempTracker.EqualizeTemperature();
                    s.Map.skyManager.SkyManagerUpdate();
                    PlantFreshCrops(s);
                    ResetPawnVitals(s.OutdoorPawn);
                    ResetPawnVitals(s.IndoorPawn);
                    s.GeneratorFuel?.Refuel(75f);
                }
                ResetPawnVitals(awayCaravanPawn);
                ResetPawnVitals(localCaravanPawn);
            }

            Dictionary<string, SurvivalSiteAccumulator> acc = setups.ToDictionary(s => s.Name, _ => new SurvivalSiteAccumulator());
            var awayCaravanTemperature = new TemperatureRange();
            var localCaravanTemperature = new TemperatureRange();
            ulong stream;
            using (Rand.Block(weatherSeed))
                stream = (ulong)getRandState.Invoke(null, null)!;
            const int totalWindowTicks = 120000; // 48 game hours
            const int batchTicks = 10000;
            for (int batch = 0; batch < totalWindowTicks; batch += batchTicks)
            {
                Rand.PushState();
                try
                {
                    setRandState.Invoke(null, [stream]);
                    for (int t = batch; t < batch + batchTicks; t++)
                    {
                        Find.TickManager.DoSingleTick();
                        foreach (SurvivalSetup s in setups)
                        {
                            SurvivalSiteAccumulator a = acc[s.Name];
                            if (!s.IndoorPawn.Dead && !InExposureArea(s.IndoorPawn, s.Map, s.IndoorArea))
                                a.IndoorPawnAwayTicks++;
                            if (!s.OutdoorPawn.Dead && !InExposureArea(s.OutdoorPawn, s.Map, s.OutdoorArea))
                                a.OutdoorPawnAwayTicks++;
                        }
                        if (t % 250 == 0)
                        {
                            foreach (SurvivalSetup s in setups)
                            {
                                s.Map.skyManager.SkyManagerUpdate();
                                SurvivalSiteAccumulator a = acc[s.Name];
                                float outC = s.Map.mapTemperature.OutdoorTemp;
                                float inC = s.IndoorCell.GetRoom(s.Map).Temperature;
                                a.OutdoorSamples++;
                                a.OutdoorSum += outC;
                                a.OutdoorMin = Math.Min(a.OutdoorMin, outC);
                                a.OutdoorMax = Math.Max(a.OutdoorMax, outC);
                                if (s.Name == "frost margin" && outC < coldestFrostSample.Temperature)
                                    coldestFrostSample = (outC, GenTicks.TicksGame);
                                a.IndoorSum += inC;
                                a.IndoorMin = Math.Min(a.IndoorMin, inC);
                                a.IndoorMax = Math.Max(a.IndoorMax, inC);
                                if (s.Heater.operatingAtHighPower)
                                    a.HeaterHighPowerSamples++;
                                a.MaxOutdoorHypo = Math.Max(a.MaxOutdoorHypo, HediffSeverity(s.OutdoorPawn, HediffDefOf.Hypothermia));
                                a.MaxOutdoorHeat = Math.Max(a.MaxOutdoorHeat, HediffSeverity(s.OutdoorPawn, HediffDefOf.Heatstroke));
                                a.MaxIndoorHypo = Math.Max(a.MaxIndoorHypo, HediffSeverity(s.IndoorPawn, HediffDefOf.Hypothermia));
                                a.MaxIndoorHeat = Math.Max(a.MaxIndoorHeat, HediffSeverity(s.IndoorPawn, HediffDefOf.Heatstroke));
                                if (!s.IndoorPawn.Dead && !HasExposure(s.IndoorPawn, outdoors: false))
                                    a.IndoorPawnUnroofedSamples++;
                                if (!s.OutdoorPawn.Dead && !HasExposure(s.OutdoorPawn, outdoors: true))
                                    a.OutdoorPawnShelteredSamples++;
                            }
                            awayCaravanTemperature.Observe(awayCaravanPawn);
                            localCaravanTemperature.Observe(localCaravanPawn);
                        }
                        if (t % 5000 == 0)
                        {
                            foreach (SurvivalSetup s in setups)
                            {
                                TopUpNeeds(s.OutdoorPawn);
                                TopUpNeeds(s.IndoorPawn);
                                s.GeneratorFuel?.Refuel(75f);
                            }
                            TopUpNeeds(awayCaravanPawn);
                            TopUpNeeds(localCaravanPawn);
                        }
                    }
                    stream = (ulong)getRandState.Invoke(null, null)!;
                }
                finally
                {
                    Rand.PopState();
                }

                int expectedTick = startTick + batch + batchTicks;
                Find.TickManager.Pause();
                await ctx.WaitFrames(1);
                ctx.Require(GenTicks.TicksGame == expectedTick, $"Expected {window} tick {expectedTick}, got {GenTicks.TicksGame}.");
            }

            List<SurvivalSiteSummary> siteSummaries = [];
            foreach (SurvivalSetup s in setups)
            {
                SurvivalSiteAccumulator a = acc[s.Name];
                int aliveCrops = s.Crops.Count(p => !p.Destroyed && p.Spawned);
                double meanGrowth = aliveCrops > 0 ? s.Crops.Where(p => !p.Destroyed && p.Spawned).Average(p => p.Growth) : 0.0;
                siteSummaries.Add(new SurvivalSiteSummary(
                    Site: s.Name,
                    TileId: s.Map.Tile.tileId,
                    OutdoorMinC: a.OutdoorMin,
                    OutdoorMeanC: a.OutdoorSum / a.OutdoorSamples,
                    OutdoorMaxC: a.OutdoorMax,
                    IndoorMinC: a.IndoorMin,
                    IndoorMeanC: a.IndoorSum / a.OutdoorSamples,
                    IndoorMaxC: a.IndoorMax,
                    HeaterHighPowerPct: 100.0 * a.HeaterHighPowerSamples / a.OutdoorSamples,
                    AliveCrops: aliveCrops,
                    TotalCrops: s.Crops.Count,
                    MeanCropGrowth: meanGrowth,
                    OutdoorPawnDead: s.OutdoorPawn.Dead,
                    IndoorPawnDead: s.IndoorPawn.Dead,
                    MaxOutdoorHypothermia: a.MaxOutdoorHypo,
                    MaxOutdoorHeatstroke: a.MaxOutdoorHeat,
                    MaxIndoorHypothermia: a.MaxIndoorHypo,
                    MaxIndoorHeatstroke: a.MaxIndoorHeat,
                    IndoorPawnAwayTicks: a.IndoorPawnAwayTicks,
                    OutdoorPawnAwayTicks: a.OutdoorPawnAwayTicks,
                    IndoorPawnUnroofedSamples: a.IndoorPawnUnroofedSamples,
                    OutdoorPawnShelteredSamples: a.OutdoorPawnShelteredSamples));
                if (a.IndoorPawnAwayTicks + a.OutdoorPawnAwayTicks +
                    a.IndoorPawnUnroofedSamples + a.OutdoorPawnShelteredSamples > 0)
                    failures.Add($"{window} {s.Name}: a pawn left its assigned exposure.");
            }
            windows.Add(new SurvivalWindowResult(window, startTick, startAbsTick, weatherSeed, siteSummaries,
                awayCaravanTemperature.Min, awayCaravanTemperature.Max, localCaravanTemperature.Min, localCaravanTemperature.Max));
            var crops = SurvivalCropProbe.Write(window);
            foreach (var site in crops.GroupBy(crop => crop.Site))
            {
                if (site.Count() != SurvivalCropCount || site.Any(crop => !SurvivalCropProbe.IsOutdoor(crop.Initial) ||
                    crop.LongTicks.Any(reading => !SurvivalCropProbe.IsOutdoor(reading)) ||
                    (crop.Final != null && !SurvivalCropProbe.IsOutdoor(crop.Final)) || crop.RoofChanges.Count > 0))
                    failures.Add($"{window} {site.Key}: expected {SurvivalCropCount} consistently outdoor crops.");
                if (site.Any(crop => crop.Final != null
                    ? crop.Loss != null || crop.LongTicks.Count != totalWindowTicks / GenTicks.TickLongInterval
                    : crop.Loss == null || crop.Loss.Cause == "Unclassified" || !SurvivalCropProbe.IsOutdoor(crop.Loss.AtLoss)))
                    failures.Add($"{window} {site.Key}: missing long ticks or a crop-loss cause.");
                if (window == "Midsummer" && !site.Any(crop => crop.Final?.Growth > crop.Initial.Growth))
                    failures.Add($"{window} {site.Key}: no crops developed.");
            }
            if (!LocalWeatherLoaded && window == "AutumnShoulder" &&
                crops.Any(crop => crop.Site == "frost margin" && crop.Loss?.Cause != "Cold"))
                failures.Add("Absent frost-margin autumn crops did not all die of cold.");
        }

        if (!LocalWeatherLoaded)
        {
            SurvivalSetup frost = setups.Single(s => s.Name == "frost margin");
            ProveFrostLoss(frost, coldestFrostSample.GameTick, failures);
            ExerciseDeathRecorder(setups[0], failures);
        }

        SurvivalReport report = new(modeLabel, LocalWeatherLoaded, BetaSeed, ElapsedWeatherMatrix.WorldgenSeed,
            awayTileId, sites["temperate coast"].tileId, windows, deaths, blockedIncidents);
        string outPath = Path.Combine(GenFilePaths.SaveDataFolderPath, "survival-report.json");
        File.WriteAllText(outPath, JsonSerializer.Serialize(report, JsonOptions));
        foreach (var w in windows)
        {
            foreach (var s in w.Sites)
            {
                Log.Message($"[Local Weather survival] {modeLabel} {w.Window} {s.Site} ({s.TileId}): " +
                            $"out={s.OutdoorMinC:F1}..{s.OutdoorMaxC:F1}C in={s.IndoorMinC:F1}..{s.IndoorMaxC:F1}C " +
                            $"heater={s.HeaterHighPowerPct:F0}% crops={s.AliveCrops}/{s.TotalCrops} (g={s.MeanCropGrowth:F3}) " +
                            $"hypo={s.MaxOutdoorHypothermia:F3} heat={s.MaxOutdoorHeatstroke:F3} dead={s.OutdoorPawnDead}/{s.IndoorPawnDead}");
            }
        }
        int deadCount = trackedPawns.Keys.Count(pawn => pawn.Dead);
        if (deadCount != deaths.Count)
            failures.Add($"Expected {deadCount} recorded fixture-pawn deaths, got {deaths.Count}.");
        if (deaths.Any(death => death.Tile < 0 || (death.MapId == null && death.CaravanId == null) ||
            (death.Damage == null && death.Hediff == null)))
            failures.Add("A fixture-pawn death lacked a game-reported cause or location.");
        ctx.Assert(failures.Count == 0, string.Join(" ", failures) + " See survival-report.json and survival-crops-*.json.");
    }

    private static bool InExposureArea(Pawn pawn, Map map, CellRect area) =>
        pawn.Spawned && pawn.Map == map && area.Contains(pawn.Position);

    private static bool HasExposure(Pawn pawn, bool outdoors) => pawn.Spawned &&
        pawn.Position.Roofed(pawn.Map) != outdoors && pawn.GetRoom()?.UsesOutdoorTemperature == outdoors;

    private static void ProveFrostLoss(SurvivalSetup frost, int gameTick, List<string> failures)
    {
        const float controlTemperatureC = -21f;
        int savedTick = GenTicks.TicksGame;
        Room room = frost.OutdoorArea.CenterCell.GetRoom(frost.Map);
        float savedTemperature = room.Temperature;
        try
        {
            SurvivalCropProbe.Clear();
            Find.TickManager.DebugSetTicksGame(gameTick);
            Find.World.tileTemperatures.ClearCaches();
            // Replay the coldest sampled tick and set the control cell to exactly −21 °C.
            // SpawnSetup checks cold immediately, before the next outdoor room update.
            room.Temperature = controlTemperatureC;
            var cells = frost.OutdoorArea.Cells.Where(cell => cell.GetFirstPawn(frost.Map) == null).Take(2).ToArray();
            for (int i = 0; i < cells.Length; i++)
            {
                ThingDef def = frost.CropSlots[i].Def;
                SpawnTrackedCrop(frost.Name, frost.Map, cells[i], def, i, def.plant.minGrowthTemperature - 18f);
            }
            var probes = SurvivalCropProbe.Write("FrostControl");
            if (probes.Count != 2 || probes.Any(crop => crop.Final != null || crop.Loss is not
                { Cause: "Cold", AtLoss: { TemperatureC: controlTemperatureC, UsesOutdoorTemperature: true, Roofed: false } }))
                failures.Add("Absent frost control: both open-air probe crops must die of cold at exactly −21 °C.");
        }
        finally
        {
            room.Temperature = savedTemperature;
            Find.TickManager.DebugSetTicksGame(savedTick);
            Find.World.tileTemperatures.ClearCaches();
        }
    }

    private static void ExerciseDeathRecorder(SurvivalSetup setup, List<string> failures)
    {
        survivalWindow = "DeathRecorderControl";
        using var rng = Rand.Block(5122);
        Pawn probe = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
        IntVec3 cell = setup.OutdoorArea.Cells.First(c => c.GetFirstPawn(setup.Map) == null);
        GenSpawn.Spawn(probe, cell, setup.Map);
        trackedPawns.Add(probe, "death recorder probe");
        int count = deaths.Count;
        probe.Kill(new DamageInfo(DamageDefOf.Blunt, 100f));
        if (!probe.Dead || deaths.Count != count + 1 || deaths[^1] is not { Damage: "Blunt", Window: "DeathRecorderControl" } death ||
            death.Pawn != probe.ThingID || death.GameTick != GenTicks.TicksGame || death.AbsTick != GenTicks.TicksAbs ||
            death.Tile != setup.Map.Tile.tileId || death.MapId != setup.Map.uniqueID || death.Cell != cell.ToString())
            failures.Add("Death recorder control did not capture the scripted Blunt death with its exact time and location.");
    }

    private sealed class TemperatureRange
    {
        internal double? Min, Max;

        internal void Observe(Pawn pawn)
        {
            if (pawn.Dead)
                return;
            float temperature = pawn.AmbientTemperature;
            Min = Math.Min(Min ?? temperature, temperature);
            Max = Math.Max(Max ?? temperature, temperature);
        }
    }

    private sealed record PawnDeath(string Window, string Role, string Pawn, int GameTick, int AbsTick,
        int Tile, int? MapId, string? Cell, int? CaravanId, string? Damage, string? Instigator,
        string? Hediff, float AmbientC, string Health);

    private sealed record SurvivalSetup(
        string Name, Map Map, List<(IntVec3 Cell, ThingDef Def)> CropSlots, List<Plant> Crops,
        Pawn OutdoorPawn, Pawn IndoorPawn, IntVec3 IndoorCell, CellRect IndoorArea, CellRect OutdoorArea,
        CompTempControl Heater, CompRefuelable? GeneratorFuel);

    private const int CropPlotSide = 10;
    private const int SurvivalCropCount = CropPlotSide * CropPlotSide;

    private static SurvivalSetup BuildSurvivalRig(PickleContext ctx, string name, Map map)
    {
        IntVec3 center = map.Center;
        const int padWidth = 18, padHeight = 13;
        CellRect pad = CellRect.CenteredOn(center, 27)
            .Select(cell => new CellRect(cell.x, cell.z, padWidth, padHeight))
            .Where(candidate => candidate.Cells.All(cell => cell.InBounds(map) && cell.GetFirstPawn(map) == null &&
                cell.GetThingList(map).All(thing => thing.def.destroyable || thing.def.passability != Traversability.Impassable)))
            .OrderBy(candidate => candidate.Cells.Count(cell => !cell.Standable(map)))
            .ThenBy(candidate => candidate.CenterCell.DistanceToSquared(center))
            .FirstOrDefault();
        ctx.Require(pad.Width == padWidth, $"No usable {padWidth}×{padHeight} survival pad on {name}.");

        foreach (IntVec3 cell in pad)
        {
            foreach (Thing thing in cell.GetThingList(map).ToList())
                if (thing.def.destroyable)
                    thing.Destroy();
            map.roofGrid.SetRoof(cell, null);
            map.terrainGrid.SetTerrain(cell, TerrainDefOf.Soil);
        }

        CellRect plot = new(pad.minX + 1, pad.minZ + 1, CropPlotSide, CropPlotSide);
        CellRect indoorArea = new(pad.minX + 14, pad.minZ + 1, 3, 3);
        CellRect outdoorArea = new(pad.minX + 14, pad.minZ + 9, 3, 3);
        ThingDef granite = ThingDef.Named("BlocksGranite");
        Enclose(plot, roof: false);
        Enclose(outdoorArea, roof: false);
        Enclose(indoorArea, roof: true);

        IntVec3 indoorCell = indoorArea.CenterCell;
        IntVec3 genCell = new(indoorCell.x - 1, 0, pad.minZ + 6);
        Thing generator = ThingMaker.MakeThing(ThingDef.Named("WoodFiredGenerator"));
        generator.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn(generator, genCell, map);
        CompRefuelable? genFuel = generator.TryGetComp<CompRefuelable>();
        genFuel?.Refuel(75f);

        for (int z = indoorCell.z; z <= genCell.z; z++)
        {
            IntVec3 cell = new(indoorCell.x, 0, z);
            if (cell.GetFirstBuilding(map) == null)
                GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.PowerConduit), cell, map);
        }
        Thing heaterThing = ThingMaker.MakeThing(ThingDef.Named("Heater"));
        heaterThing.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn(heaterThing, indoorCell, map);
        CompTempControl heater = heaterThing.TryGetComp<CompTempControl>()!;
        heater.TargetTemperature = 21f;

        map.powerNetManager.UpdatePowerNetsAndConnections_First();
        map.regionAndRoomUpdater.RebuildAllRegionsAndRooms();
        ctx.Require(indoorCell.GetRoom(map)?.UsesOutdoorTemperature == false && indoorCell.Roofed(map),
            $"Expected a fully roofed indoor room at {name}.");
        ctx.Require(plot.Cells.Concat(outdoorArea.Cells).All(cell =>
                !cell.Roofed(map) && cell.GetRoom(map)?.UsesOutdoorTemperature == true),
            $"Expected open sky and outdoor temperature at the {name} crop and pawn cells.");

        Zone_Growing zone = new(map.zoneManager);
        map.zoneManager.RegisterZone(zone);
        List<(IntVec3 Cell, ThingDef Def)> cropSlots = [];
        ThingDef rice = ThingDef.Named("Plant_Rice");
        ThingDef potato = ThingDef.Named("Plant_Potato");
        foreach (IntVec3 cell in plot)
        {
            zone.AddCell(cell);
            cropSlots.Add((cell, cropSlots.Count % 2 == 0 ? rice : potato));
        }

        Pawn outdoorPawn = SpawnExposurePawn(outdoorArea.CenterCell);
        Pawn indoorPawn = SpawnExposurePawn(indoorCell + IntVec3.North);

        return new SurvivalSetup(name, map, cropSlots, [], outdoorPawn, indoorPawn, indoorCell, indoorArea,
            outdoorArea, heater, genFuel);

        void Enclose(CellRect interior, bool roof)
        {
            foreach (IntVec3 cell in interior.ExpandedBy(1))
            {
                if (roof)
                    map.roofGrid.SetRoof(cell, RoofDefOf.RoofConstructed);
                if (!interior.Contains(cell))
                {
                    Thing wall = ThingMaker.MakeThing(ThingDefOf.Wall, granite);
                    wall.SetFaction(Faction.OfPlayer);
                    GenSpawn.Spawn(wall, cell, map);
                }
                else if (!roof)
                {
                    map.areaManager.NoRoof[cell] = true;
                    map.areaManager.BuildRoof[cell] = false;
                }
            }
        }

        Pawn SpawnExposurePawn(IntVec3 cell)
        {
            Pawn pawn = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
            GenSpawn.Spawn(pawn, cell, map);
            pawn.drafter.Drafted = true;
            return pawn;
        }
    }

    private static void PlantFreshCrops(SurvivalSetup setup)
    {
        foreach (Plant old in setup.Crops)
            if (!old.Destroyed)
                old.Destroy();
        setup.Crops.Clear();

        for (int slot = 0; slot < setup.CropSlots.Count; slot++)
        {
            var (cell, def) = setup.CropSlots[slot];
            // The game uses a uniform −18 to −10 °C offset from the species' minimum
            // growth temperature. Use one fixed midpoint per stratum for each species.
            float fraction = (slot / 2 + 0.5f) / (SurvivalCropCount / 2);
            float threshold = def.plant.minGrowthTemperature - 18f + 8f * fraction;
            setup.Crops.Add(SpawnTrackedCrop(setup.Name, setup.Map, cell, def, slot, threshold));
        }
    }

    private static Plant SpawnTrackedCrop(string site, Map map, IntVec3 cell, ThingDef def, int slot, float threshold)
    {
        Plant plant = (Plant)ThingMaker.MakeThing(def);
        plant.sown = true;
        plant.Growth = 0.10f;
        SurvivalCropProbe.Track(plant, site, map, cell, slot, threshold);
        GenSpawn.Spawn(plant, cell, map);
        SurvivalCropProbe.RecordSpawn(plant);
        return plant;
    }

    private static void ResetPawnVitals(Pawn p)
    {
        if (p.Dead)
            return;
        foreach (Hediff h in p.health.hediffSet.hediffs.Where(h =>
            h.def == HediffDefOf.Hypothermia || h.def == HediffDefOf.Heatstroke || h.def == HediffDefOf.Malnutrition).ToList())
            p.health.RemoveHediff(h);
        TopUpNeeds(p);
    }

    private static void TopUpNeeds(Pawn p)
    {
        if (p.Dead)
            return;
        if (p.needs?.food != null)
            p.needs.food.CurLevelPercentage = 1f;
        if (p.needs?.rest != null)
            p.needs.rest.CurLevelPercentage = 1f;
    }

    private static float HediffSeverity(Pawn p, HediffDef def) =>
        p.health.hediffSet.GetFirstHediffOfDef(def)?.Severity ?? 0f;

    private sealed class SurvivalSiteAccumulator
    {
        internal int OutdoorSamples, HeaterHighPowerSamples, IndoorPawnAwayTicks, OutdoorPawnAwayTicks,
            IndoorPawnUnroofedSamples, OutdoorPawnShelteredSamples;
        internal double OutdoorSum, OutdoorMin = double.MaxValue, OutdoorMax = double.MinValue;
        internal double IndoorSum, IndoorMin = double.MaxValue, IndoorMax = double.MinValue;
        internal float MaxOutdoorHypo, MaxOutdoorHeat, MaxIndoorHypo, MaxIndoorHeat;
    }

    private sealed record SurvivalSiteSummary(
        string Site, int TileId, double OutdoorMinC, double OutdoorMeanC, double OutdoorMaxC,
        double IndoorMinC, double IndoorMeanC, double IndoorMaxC, double HeaterHighPowerPct,
        int AliveCrops, int TotalCrops, double MeanCropGrowth,
        bool OutdoorPawnDead, bool IndoorPawnDead,
        float MaxOutdoorHypothermia, float MaxOutdoorHeatstroke, float MaxIndoorHypothermia, float MaxIndoorHeatstroke,
        int IndoorPawnAwayTicks, int OutdoorPawnAwayTicks, int IndoorPawnUnroofedSamples, int OutdoorPawnShelteredSamples);

    private sealed record SurvivalWindowResult(string Window, int StartGameTick, int StartAbsTick, int WeatherSeed,
        List<SurvivalSiteSummary> Sites, double? AwayCaravanMinC, double? AwayCaravanMaxC,
        double? LocalCaravanMinC, double? LocalCaravanMaxC);

    private sealed record SurvivalReport(string Mode, bool LocalWeatherLoaded, string World, int WorldgenSeed,
        int AwayTile, int LocalTile, List<SurvivalWindowResult> Windows, List<PawnDeath> Deaths,
        SortedDictionary<string, int> BlockedIncidents);

    // ---- 3. Save lifecycle helpers ----

    [Then("Local Weather queries and modifiers are active on all maps")]
    public static void CheckLocalWeatherOnAllMaps(PickleContext ctx)
    {
        ctx.Require(LocalWeatherLoaded, "Local Weather must be active.");
        AssertLocalWeatherOnMaps(ctx);
    }

    [Then("I create and save a Core-only colony {string}", TimeoutSeconds = 170)]
    public static async Task CreateCoreOnlySave(PickleContext ctx, string saveName)
    {
        await GenerateWorldAndStartColony(ctx, BetaSeed, () =>
        {
            PlanetLayer surface = Find.WorldGrid.Surface;
            for (int i = 0; i < surface.TilesCount; i++)
            {
                PlanetTile t = new(i);
                if (!surface.Tiles[i].WaterCovered && TileFinder.IsValidTileForNewSettlement(t))
                    return t;
            }
            return new PlanetTile(0);
        });
        GameDataSaveLoader.SaveGame(saveName);
        await ctx.WaitFrames(2);
    }

    [Then("missing Planetsmith climate fields stay safely unavailable")]
    public static void CheckMissingPlanetsmithFields(PickleContext ctx)
    {
        ctx.Require(LocalWeatherLoaded, "Local Weather must be active.");
        AssertClimateUnavailableOnMaps(ctx);
    }

    [Then("I create and save a Location Matters colony {string}", TimeoutSeconds = 170)]
    public static async Task CreateLmColony(PickleContext ctx, string saveName)
    {
        await StartWorldAndPickThreeMaps(ctx, BetaSeed);
        GameDataSaveLoader.SaveGame(saveName);
        await ctx.WaitFrames(2);
    }

    // ---- Shared colony/world helpers ----

    private static async Task<List<PlanetTile>> StartWorldAndPickThreeMaps(PickleContext ctx, string seed)
    {
        List<PlanetTile> picked = [];
        await GenerateWorldAndStartColony(ctx, seed, () =>
        {
            var (monsoon, coastal, _, _) = ReadPlanetsmithArrays();
            PlanetLayer surface = Find.WorldGrid.Surface;
            PlanetTile north = PlanetTile.Invalid, south = PlanetTile.Invalid, coast = PlanetTile.Invalid;
            float bestN = float.MinValue, bestS = float.MinValue, bestC = float.MaxValue;

            for (int i = 0; i < surface.TilesCount; i++)
            {
                PlanetTile t = new(i);
                Tile d = surface.Tiles[i];
                if (d.WaterCovered || !TileFinder.IsValidTileForNewSettlement(t))
                    continue;
                float lat = Find.WorldGrid.LongLatOf(t).y;
                float m = monsoon != null ? monsoon[i] : 0f;
                float c = coastal != null ? coastal[i] : 0f;
                if (d.PrimaryBiome == BiomeDefOf.TropicalRainforest && lat > 0f && m > bestN)
                {
                    bestN = m;
                    north = t;
                }
                if (d.PrimaryBiome == BiomeDefOf.TropicalRainforest && lat < 0f && m > bestS)
                {
                    bestS = m;
                    south = t;
                }
                if (d.PrimaryBiome == BiomeDefOf.TemperateForest && c < bestC)
                {
                    bestC = c;
                    coast = t;
                }
            }

            if (!south.Valid)
            {
                for (int i = 0; i < surface.TilesCount; i++)
                {
                    PlanetTile t = new(i);
                    Tile d = surface.Tiles[i];
                    if (!d.WaterCovered && TileFinder.IsValidTileForNewSettlement(t) && Find.WorldGrid.LongLatOf(t).y < 0f)
                    {
                        south = t;
                        break;
                    }
                }
            }
            ctx.Require(north.Valid && south.Valid && coast.Valid, "Failed to find 3 benchmark tiles.");
            picked.Add(north);
            picked.Add(south);
            picked.Add(coast);
            return north;
        });
        return picked;
    }

    private static async Task GenerateWorldAndStartColony(PickleContext ctx, string seed, Func<PlanetTile> pickTile)
    {
        await ctx.WaitUntil(() => !LongEventHandler.AnyEventNowOrWaiting, 30f);
        Game? previous = Current.Game;
        object? previousPending = PushDefaultPlanetsmithPending();

        LongEventHandler.QueueLongEvent(() =>
        {
            MemoryUtility.ClearAllMapsAndWorld();
            Rand.PushState(5122);
            try
            {
                Current.ProgramState = ProgramState.Entry;
                Current.Game = new Game
                {
                    InitData = new GameInitData(),
                    Scenario = ScenarioDefOf.Crashlanded.scenario,
                };
                Find.Scenario.PreConfigure();
                Current.Game.storyteller = new Storyteller(StorytellerDefOf.Cassandra, DifficultyDefOf.Easy);
                Current.Game.World = WorldGenerator.GenerateWorld(0.3f, seed, OverallRainfall.Normal,
                    OverallTemperature.Normal, OverallPopulation.Normal, LandmarkDensity.Normal);
                Find.GameInitData.startingTile = pickTile();
                Find.GameInitData.mapSize = MapSize;
                Find.Scenario.PostIdeoChosen();
                PageUtility.InitGameStart();
            }
            finally
            {
                Rand.PopState();
                PopPlanetsmithPending(previousPending);
            }
        }, "GeneratingMap", false, GameAndMapInitExceptionHandlers.ErrorWhileGeneratingMap);

        await ctx.WaitUntil(() => Current.Game != null && !ReferenceEquals(Current.Game, previous) &&
            Current.ProgramState == ProgramState.Playing && !LongEventHandler.AnyEventNowOrWaiting &&
            Find.CurrentMap != null, 120f);
        await ctx.WaitTicks(2);
    }
}
