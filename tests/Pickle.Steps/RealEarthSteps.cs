// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using HarmonyLib;
using Planetsmith.Generation;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;
using Verse.Profile;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>Stage H3 checks for Real Earth (landing, UI, clouds, storms, filters, save/reload, timing) and the 11-dev control.</summary>
[PickleSteps]
public static partial class RealEarthSteps
{
    private const string SaveName = "LW-H3-RealEarth";
    private const ulong Main11DevPrint = 0x5dc8fb4dd88e9fb5UL;
    private const double Main11DevStorms = 28.95;

    private static readonly (string Name, float Lon, float Lat)[] Cities =
    [
        ("Numazu", 138.9f, 35.1f),
        ("Naha", 127.7f, 26.2f),
        ("Miami", -80.4f, 25.7f),
        ("London", -0.4f, 51.5f),
        ("Singapore", 103.8f, 1.5f),
        ("Mumbai", 72.88f, 19.08f),
        ("Sahara", 15.0f, 23.0f),
    ];

    private static readonly HashSet<string> AllowedLocalWeatherTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "localWeatherModel",
        "localWeatherTyphoons",
        "localWeatherRain",
    };

    private static bool touchedSettings;
    private static bool savedNewWeather;
    private static bool savedDevMode;
    private static PlanetTile numazuTile = PlanetTile.Invalid;

    private readonly record struct HourSample(
        int Tick, string Weather, float OutdoorTemp, float WindSpeed,
        float AnomalyC, float LocalMs, float Mm, float Cover);

    [AfterScenario]
    public static void Cleanup()
    {
        StopTiming();
        if (!touchedSettings)
            return;
        touchedSettings = false;
        LocalWeatherMod.Settings.NewWeather = savedNewWeather;
        Prefs.DevMode = savedDevMode;
    }

    private static void Prepare()
    {
        if (!touchedSettings)
        {
            savedNewWeather = LocalWeatherMod.Settings.NewWeather;
            savedDevMode = Prefs.DevMode;
            touchedSettings = true;
        }
        StormSwitches.TestsDecide = false;
        Prefs.DevMode = true;
    }

    // Observe all landing callers, including work done before the test first polls Ready.
    // Count nested calls once for the frame total, retaining each operation's own peak.
    private static readonly Harmony TimerPatches = new("localweather.pickle.h3.timing");
    private static readonly MethodBase[] Timed =
    [
        AccessTools.Method(typeof(LandingPlanet), nameof(LandingPlanet.Ready)),
        AccessTools.GetDeclaredConstructors(typeof(RealEarthClimate)).Single(c => !c.IsStatic),
        AccessTools.Method(typeof(RealEarthClimate), "EnsureCoastDistance"),
        AccessTools.Method(typeof(WorldClimate), nameof(WorldClimate.SurveyBatch)),
    ];
    private static readonly Dictionary<MethodBase, double> peaks = new();
    private static int depth, frame;
    private static double frameMs, peakFrameMs;
    private static bool timing;

    private static void StartTiming()
    {
        peaks.Clear();
        depth = 0;
        frame = -1;
        peakFrameMs = frameMs = 0;
        timing = true;
        foreach (MethodBase method in Timed)
            TimerPatches.Patch(method, new HarmonyMethod(typeof(RealEarthSteps), nameof(BeginRead)),
                new HarmonyMethod(typeof(RealEarthSteps), nameof(EndRead)));
    }

    private static void BeginRead(out long __state)
    {
        depth++;
        __state = Stopwatch.GetTimestamp();
    }

    private static void EndRead(MethodBase __originalMethod, long __state)
    {
        double ms = Stopwatch.GetElapsedTime(__state).TotalMilliseconds;
        peaks[__originalMethod] = Math.Max(peaks.GetValueOrDefault(__originalMethod), ms);
        if (--depth != 0)
            return;
        if (frame != Time.frameCount)
            (frame, frameMs) = (Time.frameCount, 0);
        frameMs += ms;
        peakFrameMs = Math.Max(peakFrameMs, frameMs);
    }

    private static void ReportTiming(PickleContext ctx)
    {
        Note($"landing peak instrumented main-thread work per frame={peakFrameMs:F2} ms");
        foreach (MethodBase method in Timed)
        {
            ctx.Assert(peaks.TryGetValue(method, out double ms), $"Missing landing timing for {method.Name}");
            Note($"landing {method.DeclaringType!.Name}.{method.Name} peak call={ms:F2} ms");
        }
    }

    private static void StopTiming()
    {
        if (!timing)
            return;
        foreach (MethodBase method in Timed)
            TimerPatches.Unpatch(method, HarmonyPatchType.All, TimerPatches.Id);
        timing = false;
    }

    private static void PauseLoadedGame() => Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;

    [Given("the Real Earth planet is open on the landing screen with 1.2 enabled", TimeoutSeconds = 400)]
    public static async Task OpenLanding(PickleContext ctx)
    {
        ctx.Require(ModsConfig.IsActive("primor.realearth") && ModsConfig.IsActive("ferny.worldbuilder"), "Needs Real Earth and Worldbuilder.");
        Prepare();
        StartTiming();
        await ctx.WaitUntil(() => !LongEventHandler.AnyEventNowOrWaiting, 60f);
        Game? previous = Current.Game;

        LongEventHandler.QueueLongEvent(() =>
        {
            MemoryUtility.ClearAllMapsAndWorld(); // Worldbuilder forgets the chosen preset here, so choose it after.
            Choose();
            Current.ProgramState = ProgramState.Entry;
            Current.Game = new Game { InitData = new GameInitData(), Scenario = ScenarioDefOf.Crashlanded.scenario };
            Find.Scenario.PreConfigure();
            Current.Game.storyteller = new Storyteller(StorytellerDefOf.Cassandra, DifficultyDefOf.Easy);
            Current.Game.World = WorldGenerator.GenerateWorld(1f, "Earth", OverallRainfall.Normal,
                OverallTemperature.Normal, OverallPopulation.Normal, LandmarkDensity.Normal);
        }, "GeneratingWorld", false, GameAndMapInitExceptionHandlers.ErrorWhileGeneratingMap);
        await ctx.WaitUntil(() => Current.Game != null && !ReferenceEquals(Current.Game, previous) &&
            Find.World != null && !LongEventHandler.AnyEventNowOrWaiting, 340f);
        ctx.Require(Preset()?.ToString() != null && Find.World.info.name == "Real Earth", $"The planet is {Find.World.info.name}, not Real Earth.");
        ctx.Assert(!PlanetsmithClimateCache.IsValid, "PlanetsmithClimateCache.IsValid must stay false on Real Earth.");

        LocalWeatherMod.Settings.NewWeather = true;
        Find.GameInitData.startingSeason = Season.Summer;
        numazuTile = Near(Cities[0].Lon, Cities[0].Lat);
        Find.GameInitData.startingTile = numazuTile;
        Find.WindowStack.Add(new Page_SelectStartingSite());
        await ctx.WaitUntil(() => WorldRendererUtility.WorldSelected && Find.WorldInterface.everReset, 30f);

        long wallStart = Stopwatch.GetTimestamp();
        await ctx.WaitUntil(() => LandingPlanet.Ready() != null || LandingPlanet.Trouble != null, 60f);
        Note($"landing wait after world selection: {Stopwatch.GetElapsedTime(wallStart).TotalMilliseconds:F0} ms");
        ctx.Assert(LandingPlanet.Ready() != null && LandingPlanet.Trouble == null, $"LandingPlanet failed: {LandingPlanet.Trouble ?? "timeout"}");
        ctx.Require(RealEarthClimate.TryGet(Find.World, Find.WorldGrid.Surface, out RealEarthClimate? re, out string why), $"RealEarthClimate.TryGet failed: {why}");
        ctx.Assert(re!.UsesMeasuredSea, $"Expected UsesMeasuredSea == true (spread {re.SeaSpreadC:F4} C).");
    }

    [Then("the landing screen shows planet clouds, storm icons, Weather tab, site filters and planet page", TimeoutSeconds = 180)]
    public static async Task LandingUI(PickleContext ctx)
    {
        // 1. Planet clouds
        long cloudStart = Stopwatch.GetTimestamp();
        await ctx.WaitUntil(() => WorldCloudLayer.ShowsAll, 60f);
        double cloudWallMs = Stopwatch.GetElapsedTime(cloudStart).TotalMilliseconds;
        Note($"clouds: ShowsAll={WorldCloudLayer.ShowsAll}, workMs={WorldCloudLayer.Took.WorkMs:F0}, showMs={WorldCloudLayer.Took.ShowMs:F1}, wallMs={cloudWallMs:F0}");
        ctx.Assert(WorldCloudLayer.ShowsAll, "WorldCloudLayer.ShowsAll should be true on the Real Earth landing screen.");

        // 2. Storm icons (check across seasons until at least one active storm is found)
        Season originalSeason = Find.GameInitData.startingSeason;
        int typhoonCount = 0, winterCount = 0, validAt = 0;
        Season foundSeason = originalSeason;
        foreach (Season season in new[] { Season.Summer, Season.Fall, Season.Winter, Season.Spring })
        {
            Find.GameInitData.startingSeason = season;
            var storms = LiveTyphoonMap.BeforeLanding(GenTicks.TicksAbs);
            if (storms is { Count: > 0 })
            {
                foundSeason = season;
                typhoonCount = storms.Count(s => s.Winter == null);
                winterCount = storms.Count(s => s.Winter != null);
                validAt = storms.Count(s => s.At(GenTicks.TicksAbs, out _, out _, out _, out _));
                await ctx.WaitFrames(5);
                break;
            }
        }
        Find.GameInitData.startingSeason = originalSeason;
        Note($"storm icons: season={foundSeason}, typhoons={typhoonCount}, winter={winterCount}, drawable={validAt}");
        ctx.Assert(typhoonCount + winterCount > 0 && validAt > 0, "Expected at least one active drawable storm on the landing screen.");

        // 3. Weather tab (SiteForecast, TileWeatherReadout, TileWindPreview)
        Find.WorldSelector.ClearSelection();
        Find.WorldSelector.SelectedTile = numazuTile;
        Find.WorldCameraDriver.JumpTo(numazuTile);
        Find.WorldInterface.inspectPane.OpenTabType = typeof(WeatherTab);
        await ctx.WaitFrames(5);

        RainYear? forecast = null;
        string? forecastReason = null;
        await ctx.WaitUntil(() =>
        {
            forecast = SiteForecast.Read(numazuTile, out forecastReason);
            return forecast?.Live != null || (forecastReason != null && forecastReason != SiteForecast.Waiting);
        }, 30f);
        ctx.Assert(forecast?.Live != null && forecastReason == null, $"Numazu SiteForecast failed: {forecastReason ?? "null"}");

        bool readoutOk = TileWeatherReadout.TryFormat(numazuTile, numazuTile.Tile, out string terrainVal, out _);
        ctx.Assert(readoutOk && !string.IsNullOrWhiteSpace(terrainVal), "TileWeatherReadout failed on Numazu.");

        var windPreview = new TileWindPreview();
        TileWindPreview.Result windResult = TileWindPreview.Pending;
        await ctx.WaitUntil(() => (windResult = windPreview.Read(numazuTile)) != TileWindPreview.Pending, 30f);
        ctx.Assert(windResult.Estimate != null, "TileWindPreview returned null estimate for Numazu.");
        Note($"weather tab Numazu ({numazuTile.tileId}): terrain='{terrainVal}', forecastRain={RainText.Percent(RainText.Annual(forecast!) ?? 0)}%, turbineBestW={windResult.Estimate!.Best:F0}, meanMs={windResult.Estimate.MeanMs:F2}");

        // 4. Site filters (TileTraits)
        ctx.Assert(TileTraits.Available, "TileTraits.Available must be true on Real Earth with 1.2.");
        long filterStart = Stopwatch.GetTimestamp();
        WeatherTraits onPlanet = TileTraits.OnPlanet();
        double filterMs = Stopwatch.GetElapsedTime(filterStart).TotalMilliseconds;
        Note($"site filters: onPlanet={onPlanet} ({filterMs:F0} ms)");

        WeatherTraits required = WeatherTraits.Monsoon | WeatherTraits.Typhoons | WeatherTraits.SnowShowers |
            WeatherTraits.WindyBelt | WeatherTraits.CalmBelt | WeatherTraits.SeaWind |
            WeatherTraits.WetSummer | WeatherTraits.DryWinter;
        ctx.Assert((onPlanet & required) == required, $"Site filters missing expected traits: expected {required}, got {onPlanet}.");

        PlanetTile mumbai = NearestLand(72.88f, 19.08f);
        PlanetTile sahara = NearestLand(15.0f, 23.0f);
        WeatherTraits mumbaiTraits = TileTraits.Read(mumbai);
        WeatherTraits saharaTraits = TileTraits.Read(sahara);
        Note($"site filter checks: Mumbai ({mumbai.tileId})={mumbaiTraits}, Sahara ({sahara.tileId})={saharaTraits}");
        ctx.Assert((mumbaiTraits & WeatherTraits.Monsoon) != 0, $"Mumbai should have Monsoon trait, got {mumbaiTraits}.");
        ctx.Assert((saharaTraits & WeatherTraits.Monsoon) == 0, $"Sahara should not have Monsoon trait, got {saharaTraits}.");
        ctx.Assert(!TileClimateReader.TryGetTileClimate(numazuTile, out _), "1.1 TileClimateReader must stay false on Real Earth.");

        ReportTiming(ctx);
        StopTiming();

        // 5. Planet page
        ctx.Require(PlanetPage.World?.Report != null, "PlanetPage.World.Report is null.");
        string reportText = PlanetPage.Report();
        PlanetReport r = PlanetPage.World!.Report!;
        ctx.Assert(reportText.StartsWith("Local Weather planet report"), "PlanetPage.Report header mismatch.");
        ctx.Assert(reportText.Contains("State: Ready"), "PlanetPage.Report state is not Ready.");
        ctx.Assert(!reportText.Contains("Problem:"), $"PlanetPage.Report contains problem: {reportText}");
        Note($"planet report fields: seed={r.Seed}, tiles={r.Tiles}, print={r.Print:x16}, own={r.Own}, used={r.Used}, stormsFound={r.StormsFound:F2}, stormsUsed={r.StormsUsed:F2}, changed={r.Changed}, winds={r.Winds}, seconds={r.Seconds:F2}");
        Note("planet report text:\n" + reportText.TrimEnd());
    }

    [When("a colony settles near Numazu on Real Earth", TimeoutSeconds = 240)]
    public static async Task Settle(PickleContext ctx)
    {
        Game? previous = Current.Game;
        LongEventHandler.QueueLongEvent(() =>
        {
            Find.WindowStack.TryRemove(typeof(Page_SelectStartingSite), doCloseSound: false);
            Find.GameInitData.startingTile = numazuTile;
            Find.GameInitData.startingSeason = Season.Summer;
            Find.GameInitData.mapSize = 200;
            Find.Scenario.PostIdeoChosen();
            PageUtility.InitGameStart();
        }, "GeneratingMap", false, GameAndMapInitExceptionHandlers.ErrorWhileGeneratingMap);

        await ctx.WaitUntil(() => Current.Game != null && Current.ProgramState == ProgramState.Playing &&
            !LongEventHandler.AnyEventNowOrWaiting && Find.CurrentMap != null && !LiveAtmosphere.Working && LiveAtmosphere.Active, 180f);
        await ctx.WaitUntil(() => AtmosphereColonies.Controls(Find.CurrentMap, out _), 30f);
        Note($"settled tile {Find.CurrentMap.Tile.tileId}: active={LiveAtmosphere.Active}, trouble={LiveAtmosphere.Trouble ?? "none"}, copyMs={LiveAtmosphere.Took.CopyMs:F0}, workMs={LiveAtmosphere.Took.WorkMs:F0}");
        ctx.Assert(!PlanetsmithClimateCache.IsValid, "PlanetsmithClimateCache.IsValid must stay false after settling.");
        ctx.Assert(LiveAtmosphere.Trouble == null, $"Unexpected trouble: {LiveAtmosphere.Trouble}");

        // Briefly open world map to verify colony cloud circle renders on Real Earth.
        CameraJumper.TryShowWorld();
        await ctx.WaitUntil(() => WorldRendererUtility.WorldSelected, 10f);
        await ctx.WaitUntil(() => WorldCloudLayer.ShowsCircle(Find.CurrentMap.Tile), 30f);
        Note($"colony cloud circle ready: ShowsCircle={WorldCloudLayer.ShowsCircle(Find.CurrentMap.Tile)}");
        CameraJumper.TryHideWorld();
        await ctx.WaitUntil(() => !WorldRendererUtility.WorldSelected, 10f);
    }

    [Then("saving and reloading keeps the next 24 hours identical with nothing new in the save", TimeoutSeconds = 360)]
    public static async Task SaveAndReload(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        for (int i = 0; i < 600; i++)
            Find.TickManager.DoSingleTick();
        int savedTick = GenTicks.TicksAbs;

        GameDataSaveLoader.SaveGame(SaveName);
        string savePath = Path.Combine(GenFilePaths.SavedGamesFolderPath, SaveName + ".rws");
        ctx.Require(File.Exists(savePath), $"Save file missing at {savePath}.");
        string xml = File.ReadAllText(savePath);
        ctx.Assert(!xml.Contains("<climateFields>"), "Save file must not contain Planetsmith <climateFields>.");
        ctx.Assert(xml.Contains("<localWeatherModel>12</localWeatherModel>"), "Save file must contain <localWeatherModel>12</localWeatherModel>.");
        ctx.Assert(xml.Contains("realEarthSeasonal"), "Expected Real Earth save data (realEarthSeasonal) in save.");

        var tags = Regex.Matches(xml, @"<(localWeather[A-Za-z0-9_]*)\b", RegexOptions.IgnoreCase)
            .Select(m => m.Groups[1].Value)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(t => t, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        string[] unexpected = tags.Where(t => !AllowedLocalWeatherTags.Contains(t)).ToArray();
        Note($"save audit: tick={savedTick}, localWeatherTags=[{string.Join(", ", tags)}], unexpected=[{string.Join(", ", unexpected)}], hasClimateFields={xml.Contains("<climateFields>")}");
        ctx.Assert(unexpected.Length == 0, $"Unexpected Local Weather save tags: {string.Join(", ", unexpected)}");

        List<HourSample> before = await Record24Hours(ctx, map);

        // Reload paused at the exact saved tick.
        Game old = Current.Game;
        var harmony = new Harmony("localweather.pickle.h3.pause");
        var loadMethod = AccessTools.Method(typeof(Game), nameof(Game.LoadGame));
        harmony.Patch(loadMethod, postfix: new HarmonyMethod(typeof(RealEarthSteps), nameof(PauseLoadedGame)));
        try
        {
            LongEventHandler.QueueLongEvent(() => GameDataSaveLoader.LoadGame(SaveName), "LoadingGame", false, null);
            await ctx.WaitUntil(() => Current.Game != null && !ReferenceEquals(Current.Game, old) &&
                Current.ProgramState == ProgramState.Playing && !LongEventHandler.AnyEventNowOrWaiting &&
                Find.CurrentMap != null && !LiveAtmosphere.Working && LiveAtmosphere.Active, 180f);
        }
        finally
        {
            harmony.Unpatch(loadMethod, HarmonyPatchType.Postfix, harmony.Id);
        }
        map = Find.CurrentMap;
        await ctx.WaitUntil(() => AtmosphereColonies.Controls(map, out _), 30f);
        ctx.Assert(GenTicks.TicksAbs == savedTick, $"Reloaded tick {GenTicks.TicksAbs} != saved {savedTick}.");
        ctx.Assert(!PlanetsmithClimateCache.IsValid, "PlanetsmithClimateCache.IsValid must stay false after reload.");
        Note($"cold reload: copyMs={LiveAtmosphere.Took.CopyMs:F0}, workMs={LiveAtmosphere.Took.WorkMs:F0}, tick={GenTicks.TicksAbs}");

        List<HourSample> after = await Record24Hours(ctx, map);

        float maxTempDelta = 0f, maxWindDelta = 0f;
        for (int h = 0; h < 24; h++)
        {
            HourSample b = before[h];
            HourSample a = after[h];
            ctx.Assert(a.Tick == b.Tick, $"Hour {h}: tick {a.Tick} != {b.Tick}.");
            ctx.Assert(a.Weather == b.Weather, $"Hour {h}: weather {a.Weather} != {b.Weather}.");
            ctx.Assert(a.AnomalyC == b.AnomalyC, $"Hour {h}: AnomalyC {a.AnomalyC} != {b.AnomalyC}.");
            ctx.Assert(a.LocalMs == b.LocalMs, $"Hour {h}: LocalMs {a.LocalMs} != {b.LocalMs}.");
            ctx.Assert(a.Mm == b.Mm, $"Hour {h}: Mm {a.Mm} != {b.Mm}.");
            ctx.Assert(a.Cover == b.Cover, $"Hour {h}: Cover {a.Cover} != {b.Cover}.");
            float dt = Math.Abs(a.OutdoorTemp - b.OutdoorTemp);
            float dw = Math.Abs(a.WindSpeed - b.WindSpeed);
            if (dt > maxTempDelta) maxTempDelta = dt;
            if (dw > maxWindDelta) maxWindDelta = dw;
            ctx.Assert(dt < 1e-4f, $"Hour {h}: OutdoorTemp {a.OutdoorTemp} != {b.OutdoorTemp} (dt={dt}).");
        }
        var seq = before.Select(s => s.Weather).Aggregate(new List<string>(), (acc, w) => { if (acc.Count == 0 || acc[^1] != w) acc.Add(w); return acc; });
        Note($"reload 24h parity: ALL 24 hours identical! weather={string.Join(" > ", seq)}, temp={before.Min(s => s.OutdoorTemp):F2}..{before.Max(s => s.OutdoorTemp):F2} C, wind={before.Min(s => s.LocalMs):F2}..{before.Max(s => s.LocalMs):F2} m/s, maxTempDelta={maxTempDelta:E2}, maxGameGustDelta={maxWindDelta:F3} (RimWorld unsaved gust noise)");
    }

    private static async Task<List<HourSample>> Record24Hours(PickleContext ctx, Map map)
    {
        List<HourSample> samples = new(24);
        for (int h = 0; h < 24; h++)
        {
            for (int i = 0; i < 2500; i++)
                Find.TickManager.DoSingleTick();
            ctx.Assert(AtmosphereColonies.Controls(map, out WeatherSource? src), $"1.2 lost control at hour {h}.");
            WeatherMoment m = src!.HourAt(GenTicks.TicksAbs);
            samples.Add(new(
                GenTicks.TicksAbs,
                map.weatherManager.curWeather.defName,
                map.mapTemperature.OutdoorTemp,
                map.windManager.WindSpeed,
                m.AnomalyC, m.LocalMs, m.Mm, m.Cover));
            await ctx.WaitFrames(1);
        }
        return samples;
    }

    [Then("loading 11-dev in 1.2 matches main's planet fingerprint and three colonies", TimeoutSeconds = 240)]
    public static async Task Control11Dev(PickleContext ctx)
    {
        LongEventHandler.QueueLongEvent(() => GameDataSaveLoader.LoadGame("legacy"), "LoadingGame", false, null);
        await ctx.WaitUntil(() => Current.ProgramState == ProgramState.Playing && !LongEventHandler.AnyEventNowOrWaiting && Find.CurrentMap != null, 120f);
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        ColonyWeather.Switch(true);
        await ctx.WaitUntil(() => LiveAtmosphere.Active && !LiveAtmosphere.Working && !LongEventHandler.AnyEventNowOrWaiting, 90f);
        await ctx.WaitFrames(5);

        ctx.Assert(PlanetsmithClimateCache.IsValid, "11-dev must have valid PlanetsmithClimateCache.");
        ctx.Assert(LiveAtmosphere.Trouble == null, $"Unexpected trouble on 11-dev: {LiveAtmosphere.Trouble}");
        PlanetReport? report = LiveAtmosphere.Planet?.Report;
        ctx.Require(report != null, "Missing PlanetReport on 11-dev.");
        Note($"11-dev report: print={report!.Print:x16}, stormsUsed={report.StormsUsed:F2}, changed={report.Changed}, copyMs={LiveAtmosphere.Took.CopyMs:F0}, workMs={LiveAtmosphere.Took.WorkMs:F0}");
        Note("11-dev full report:\n" + PlanetPage.Report().TrimEnd());

        ctx.Assert(report.Print == Main11DevPrint, $"11-dev fingerprint {report.Print:x16} != main {Main11DevPrint:x16}.");
        ctx.Assert(!report.Changed, $"Expected 11-dev Changed == false, got {report.Changed}.");
        ctx.Assert(Math.Abs(report.StormsUsed - Main11DevStorms) < 1e-6, $"11-dev stormsUsed {report.StormsUsed:F4} != main {Main11DevStorms:F4}.");

        // Exact binary16 values decoded from legacy.rws climateFields. Main rounds rainfall to whole mm.
        (int Tile, double Winter, double Summer, double Rain, double Damp, double Inland, double Monsoon)[] expected =
        [
            (284348, 20.046875, 34.375, 2376, 1.4814453125, 0.04998779296875, 0.94140625),
            (277296, -14.3671875, 26.390625, 694, 1.958984375, 1, 0),
            (232, 26.796875, 36.4375, 2924, 1.6533203125, 0.04998779296875, 0.35595703125),
        ];
        foreach (var exp in expected)
        {
            ctx.Require(WorldClimate.TryPlace(new PlanetTile(exp.Tile), out AtmospherePlace p), $"WorldClimate.TryPlace failed on 11-dev tile {exp.Tile}.");
            var actual = (exp.Tile, p.WinterC, p.SummerC, p.AnnualRainMm, p.Dampness, p.Inland, p.Monsoon);
            Note($"11-dev site {actual}");
            ctx.Assert(actual == exp, $"11-dev site differed from main: got {actual}, expected {exp}.");
        }
    }

    private static object? Preset() =>
        AccessTools.Property(AccessTools.TypeByName("Worldbuilder.WorldPresetManager"), "CurrentlyLoadedPreset").GetValue(null);

    /// <summary>What Worldbuilder's own page does when the preset is picked.</summary>
    private static void Choose()
    {
        Type data = AccessTools.TypeByName("Worldbuilder.World_ExposeData_Patch");
        AccessTools.Property(data, "WorldPresetName").SetValue(null, "Real Earth");
        object preset = Preset() ?? throw new InvalidOperationException("Worldbuilder does not list the Real Earth preset.");
        var field = AccessTools.Field(data, "worldGenerationData");
        object? own = AccessTools.Field(preset.GetType(), "generationData").GetValue(preset);
        object setup = own != null ? AccessTools.Method(own.GetType(), "MakeCopy").Invoke(own, null)! : Activator.CreateInstance(field.FieldType)!;
        if (own == null) AccessTools.Method(field.FieldType, "Init").Invoke(setup, null);
        field.SetValue(null, setup);
        PlanetLayerSettingsDefOf.Surface.settings.subdivisions = (int)AccessTools.Field(preset.GetType(), "myLittlePlanetSubcount").GetValue(preset)!;
    }

    private static PlanetTile Near(float lon, float lat)
    {
        int best = -1;
        float least = float.MaxValue;
        for (int i = 0; i < Find.WorldGrid.TilesCount; i++)
        {
            Vector2 at = Find.WorldGrid.LongLatOf(i);
            float x = Mathf.DeltaAngle(at.x, lon) * Mathf.Cos(lat * Mathf.Deg2Rad), y = at.y - lat, d = x * x + y * y;
            if (d < least && !Find.WorldGrid[i].WaterCovered && TileFinder.IsValidTileForNewSettlement(i))
                (best, least) = (i, d);
        }
        return new PlanetTile(best);
    }

    private static PlanetTile NearestLand(float lon, float lat)
    {
        int best = -1;
        float least = float.MaxValue;
        for (int i = 0; i < Find.WorldGrid.TilesCount; i++)
        {
            Tile t = Find.WorldGrid[i];
            if (t.WaterCovered || t.PrimaryBiome == BiomeDefOf.Lake)
                continue;
            Vector2 at = Find.WorldGrid.LongLatOf(i);
            float x = Mathf.DeltaAngle(at.x, lon) * Mathf.Cos(lat * Mathf.Deg2Rad), y = at.y - lat, d = x * x + y * y;
            if (d < least)
                (best, least) = (i, d);
        }
        return new PlanetTile(best);
    }

    private static void Note(string text) => Log.Message("[RealEarth] " + text);
}
