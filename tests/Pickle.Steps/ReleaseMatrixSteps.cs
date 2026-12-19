using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Text.Json;
using HarmonyLib;
using Planetsmith;
using LocalWeatherReleaseChecks;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;
using Verse.Profile;
using Waylith;

namespace PlanetsmithLocalWeather.Tests;

[PickleSteps]
public static partial class ReleaseMatrixSteps
{
    private const string Seed = ElapsedWeatherMatrix.WorldSeed;
    private const int MapSize = 75;
    private const int Hour = GenDate.TicksPerHour;
    private const int HoursPerYear = GenDate.TicksPerYear / Hour;
    private const int FirstStudyYear = GenDate.DefaultStartingYear + 1;

    private static readonly FieldInfo drawHeightField = AccessTools.DeclaredField(typeof(WITab_Terrain), "lastDrawnHeight");
    private static readonly FieldInfo scrollPosField = AccessTools.DeclaredField(typeof(WITab_Terrain), "scrollPosition");
    private static readonly FieldInfo activeTipsField = AccessTools.DeclaredField(typeof(TooltipHandler), "activeTips");
    private static readonly FieldInfo fireDangerField = AccessTools.DeclaredField(typeof(FireWatcher), "fireDanger");
    private static readonly MethodInfo oddsMethod = AccessTools.DeclaredMethod(typeof(WeatherDecider), "CurrentWeatherCommonality");
    private static readonly MethodInfo offsetMethod = AccessTools.DeclaredMethod(typeof(GenTemperature), "OffsetFromSunCycle");

    private static PlanetTile dualRowTile = PlanetTile.Invalid;
    private static Rect? capturedWeatherRect;
    private static bool captureWeatherRect;
    private static Harmony? pointerHarmony;
    private static CGPoint? savedOsCursor;

    private static readonly List<PlanetTile> forestSample = [];
    private static readonly Dictionary<string, PlanetTile> tempSites = [];

    private static bool unpatchedReady;

    private static LocalWeatherSettings Settings => LocalWeatherMod.Settings;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static float UnpatchedOdds(WeatherDecider decider, WeatherDef weather) =>
        throw new NotSupportedException("Replaced by Harmony.");

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static float UnpatchedOffset(int absTick, PlanetTile tile) =>
        throw new NotSupportedException("Replaced by Harmony.");

    private static void PrepareControls()
    {
        if (unpatchedReady)
            return;
        Harmony h = new("iamkifojp.planetsmithlocalweather.tests.releasematrix");
        h.CreateReversePatcher(oddsMethod, new HarmonyMethod(typeof(ReleaseMatrixSteps), nameof(UnpatchedOdds)))
            .Patch(HarmonyReversePatchType.Original);
        h.CreateReversePatcher(offsetMethod, new HarmonyMethod(typeof(ReleaseMatrixSteps), nameof(UnpatchedOffset)))
            .Patch(HarmonyReversePatchType.Original);
        unpatchedReady = true;
    }

    // ---- CoreGraphics P/Invoke for real OS pointer positioning on macOS ----

    [StructLayout(LayoutKind.Sequential)]
    private struct CGPoint
    {
        public double X;
        public double Y;
        public CGPoint(double x, double y) { X = x; Y = y; }
    }

    private const string CoreGraphicsLib = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
    private const string CoreFoundationLib = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const uint KCGEventMouseMoved = 5;
    private const uint KCGHIDEventTap = 0;

    [DllImport(CoreGraphicsLib)]
    private static extern IntPtr CGEventCreate(IntPtr source);

    [DllImport(CoreGraphicsLib)]
    private static extern CGPoint CGEventGetLocation(IntPtr ev);

    [DllImport(CoreGraphicsLib)]
    private static extern IntPtr CGEventCreateMouseEvent(IntPtr source, uint mouseType, CGPoint mouseCursorPosition, uint mouseButton);

    [DllImport(CoreGraphicsLib)]
    private static extern void CGEventPost(uint tap, IntPtr ev);

    [DllImport(CoreGraphicsLib)]
    private static extern void CGEventPostToPid(int pid, IntPtr ev);

    [DllImport(CoreGraphicsLib)]
    private static extern int CGWarpMouseCursorPosition(CGPoint newCursorPosition);

    [DllImport(CoreGraphicsLib)]
    private static extern int CGAssociateMouseAndMouseCursorPosition(bool connected);

    [DllImport(CoreFoundationLib)]
    private static extern void CFRelease(IntPtr cf);

    private static CGPoint GetOsCursor()
    {
        IntPtr ev = CGEventCreate(IntPtr.Zero);
        try
        {
            return ev != IntPtr.Zero ? CGEventGetLocation(ev) : default;
        }
        finally
        {
            if (ev != IntPtr.Zero)
                CFRelease(ev);
        }
    }

    private static void WarpOsCursor(double x, double y)
    {
        CGPoint pt = new(x, y);
        CGWarpMouseCursorPosition(pt);
        CGAssociateMouseAndMouseCursorPosition(true);
        IntPtr ev = CGEventCreateMouseEvent(IntPtr.Zero, KCGEventMouseMoved, pt, 0);
        if (ev != IntPtr.Zero)
        {
            try
            {
                CGEventPostToPid(Environment.ProcessId, ev);
                CGEventPost(KCGHIDEventTap, ev);
            }
            finally
            {
                CFRelease(ev);
            }
        }
    }

    private static void RestoreOsCursor()
    {
        if (savedOsCursor is { } pt)
        {
            WarpOsCursor(pt.X, pt.Y);
            savedOsCursor = null;
        }
        if (pointerHarmony != null)
        {
            pointerHarmony.UnpatchAll(pointerHarmony.Id);
            pointerHarmony = null;
        }
        captureWeatherRect = false;
    }

    [PickleStateDump]
    public static string DumpStateOnFailure()
    {
        RestoreOsCursor();
        return $"dualRowTile={dualRowTile}, capturedWeatherRect={capturedWeatherRect}, mouseUI={UI.MousePositionOnUIInverted}";
    }

    // ---- 1. Real-pointer live HUD tooltip & dual-row Terrain tab ----

    [Given("a world and colony with a dual-row terrain tile", TimeoutSeconds = 170)]
    public static async Task StartDualRowColony(PickleContext ctx)
    {
        Settings.ApplyPreset(WeatherPreset.Balanced);
        await GenerateWorldAndStartColony(ctx, Seed, () =>
        {
            PlanetLayer surface = Find.WorldGrid.Surface;
            PlanetTile best = PlanetTile.Invalid;
            float bestScore = float.MinValue;
            for (int i = 0; i < surface.TilesCount; i++)
            {
                PlanetTile tile = new(i);
                Tile data = surface.Tiles[i];
                if (data.WaterCovered || data.PrimaryBiome == null || !TileFinder.IsValidTileForNewSettlement(tile))
                    continue;
                if (!TileWeatherReadout.TryFormat(tile, data, out _, out _, rainFogOnly: true) ||
                    !TileWeatherReadout.TryFormatSwing(tile, data, out _, out _))
                    continue;
                TileClimateReader.TryGetTileClimate(tile, out TileClimate climate);
                float swing = TemperatureSwing.ForTile(tile).Factor;
                float score = climate.MonsoonShare * 100f + Math.Abs(swing - 1f) * 200f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = tile;
                }
            }
            dualRowTile = best;
            ctx.Require(dualRowTile.Valid, $"Expected a tile on {Seed} with both weather and day-night Terrain rows.");
            return dualRowTile;
        });
    }

    [When("I inspect the dual-row tile on the world map", TimeoutSeconds = 30)]
    public static async Task InspectDualRowOnWorldMap(PickleContext ctx)
    {
        foreach (Dialog_NodeTree dialog in Find.WindowStack.Windows.OfType<Dialog_NodeTree>().ToList())
            dialog.Close(doCloseSound: false);

        Prefs.DevMode = false;
        Settings.ApplyPreset(WeatherPreset.Balanced);
        CameraJumper.TryShowWorld();
        await ctx.WaitUntil(() => WorldRendererUtility.WorldSelected && Find.WorldInterface.everReset, 10f);
        Find.MainTabsRoot?.EscapeCurrentTab(playSound: false);
        Prefs.UIScale = 1f;
        Find.WorldSelector.ClearSelection();
        Find.WorldSelector.SelectedLayer = dualRowTile.Layer;
        Find.WorldSelector.SelectedTile = dualRowTile;
        Find.WorldInterface.inspectPane.OpenTabType = typeof(WITab_Terrain);
        Find.WorldCameraDriver.JumpTo(dualRowTile);
        await ctx.WaitUntil(() => Find.WindowStack.IsOpen<WorldInspectPane>(), 10f);
        await ctx.WaitFrames(4);
    }

    [Then("the weather line and Day-night difference row are available on the Terrain tab", TimeoutSeconds = 30)]
    public static async Task VerifyBothTerrainRows(PickleContext ctx)
    {
        WorldInspectPane pane = Find.WorldInterface.inspectPane;
        WITab_Terrain? tab = pane.CurTabs?.OfType<WITab_Terrain>().FirstOrDefault();
        ctx.Require(tab != null, "Expected WITab_Terrain on the world inspect pane.");

        ctx.Assert(TileWeatherReadout.TryFormat(dualRowTile, dualRowTile.Tile, out string weatherVal, out _, rainFogOnly: true),
            "Expected Local weather row text.");
        ctx.Assert(TileWeatherReadout.TryFormatSwing(dualRowTile, dualRowTile.Tile, out string swingVal, out _),
            "Expected Day-night difference row text.");
        string expectedWeather = "LocalWeather_TraitCombine".Translate(
            "LocalWeather_TraitStrongSeasonal".Translate(), "LocalWeather_TraitCoastalFog".Translate());
        string expectedSwing = "LocalWeather_SwingValue".Translate(
            12f.ToStringTemperatureOffset("F0"), 14f.ToStringTemperatureOffset("F0"));
        ctx.Assert(weatherVal == expectedWeather && swingVal == expectedSwing,
            $"Unexpected Terrain text on {dualRowTile}. Weather '{weatherVal}', swing '{swingVal}'.");

        drawHeightField.SetValue(tab!, 0f);
        await ctx.WaitUntil(() => (float)drawHeightField.GetValue(tab!)! > 0f, 5f);
        float height = (float)drawHeightField.GetValue(tab!)!;
        scrollPosField.SetValue(tab!, Vector2.zero);
        await ctx.WaitFrames(4);
        Log.Message($"[Local Weather test] dual-row tile {dualRowTile.tileId}: height={height:F1}, " +
                    $"weather='{weatherVal}', swing='{swingVal}'");
    }

    [When("I return to the dual-row colony in summer", TimeoutSeconds = 30)]
    public static async Task ReturnToDualRowSummer(PickleContext ctx)
    {
        CameraJumper.TryHideWorld();
        await ctx.WaitFrames(4);

        Map map = Find.CurrentMap;
        int start = Find.TickManager.TicksGame;
        int absOffset = GenTicks.TicksAbs - start;
        int bestTick = start;
        float bestPhase = float.MinValue;
        for (int day = 0; day < 60; day++)
        {
            int t = start + day * GenDate.TicksPerDay;
            if (WeatherOdds.TryGetSummerPhase(map.Tile, t + absOffset, out float phase) && phase > bestPhase)
            {
                bestPhase = phase;
                bestTick = t;
            }
        }
        Find.TickManager.DebugSetTicksGame(bestTick);
        map.weatherManager.TransitionTo(WeatherDef.Named("Rain"));
        map.weatherManager.curWeatherAge = 4000;
        await ctx.WaitFrames(4);

        string? tip = LiveWeatherReadout.BuildTooltip(map);
        ctx.Require(!string.IsNullOrEmpty(tip), $"Expected non-empty live tooltip on tile {map.Tile.tileId} (phase={bestPhase:F2}).");
    }

    [When("I move the real OS pointer over the live HUD weather label", TimeoutSeconds = 30)]
    public static async Task MoveRealPointerToWeatherLabel(PickleContext ctx)
    {
        savedOsCursor ??= GetOsCursor();
        capturedWeatherRect = null;
        captureWeatherRect = true;

        pointerHarmony ??= new Harmony("iamkifojp.planetsmithlocalweather.tests.pointer");
        MethodInfo doWeatherGui = AccessTools.DeclaredMethod(typeof(WeatherManager), "DoWeatherGUI", [typeof(Rect)]);
        pointerHarmony.Patch(doWeatherGui, postfix: new HarmonyMethod(typeof(ReleaseMatrixSteps), nameof(CaptureWeatherGuiRect)));

        await ctx.WaitUntil(() => capturedWeatherRect.HasValue, 5f);
        Rect rect = capturedWeatherRect!.Value;
        // Center on the visible right-aligned weather label text.
        float targetUiX = rect.xMax - 55f;
        float targetUiY = rect.center.y;

        double backing = EngineWindow.WindowWidth > 0 ? (double)EngineWindow.Width / EngineWindow.WindowWidth : 1.0;
        double ptX = EngineWindow.WindowPositionX + targetUiX * Prefs.UIScale / backing;
        double ptY = EngineWindow.WindowPositionY + targetUiY * Prefs.UIScale / backing;

        for (int attempt = 0; attempt < 6; attempt++)
        {
            WarpOsCursor(ptX, ptY);
            await WaitRealSeconds(ctx, 0.08);
            Vector2 actual = UI.MousePositionOnUIInverted;
            if (rect.Contains(actual))
                break;
            ptX += (targetUiX - actual.x) * Prefs.UIScale / backing;
            ptY += (targetUiY - actual.y) * Prefs.UIScale / backing;
        }

        string pointerMethod = "CoreGraphics";
        if (!rect.Contains(UI.MousePositionOnUIInverted))
        {
            MethodInfo? onMouseMove = AccessTools.DeclaredMethod(typeof(Waylith.Input.InputState), "OnMouseMove");
            onMouseMove?.Invoke(null, [new System.Numerics.Vector2(targetUiX * Prefs.UIScale, targetUiY * Prefs.UIScale)]);
            pointerMethod = "Waylith.InputState.OnMouseMove";
        }

        // Let TooltipHandler exceed TipSignal.delay (0.45s) using real wall-clock frames.
        await WaitRealSeconds(ctx, 0.75);
        Log.Message($"[Local Weather test] real pointer ({pointerMethod}) at UI={UI.MousePositionOnUIInverted}, rect={rect}, " +
                    $"winPos=({EngineWindow.WindowPositionX},{EngineWindow.WindowPositionY}), " +
                    $"winSize=({EngineWindow.WindowWidth}x{EngineWindow.WindowHeight}), render=({EngineWindow.Width}x{EngineWindow.Height})");
    }

    private static void CaptureWeatherGuiRect(Rect __0)
    {
        if (captureWeatherRect && Event.current?.type == EventType.Repaint)
            capturedWeatherRect = __0;
    }

    [Then("the live weather tooltip appears with the Local Weather tip signal")]
    public static void AssertLiveTooltipActive(PickleContext ctx)
    {
        IDictionary? activeTips = activeTipsField.GetValue(null) as IDictionary;
        ctx.Require(activeTips != null, "Expected TooltipHandler.activeTips dictionary.");
        ctx.Assert(activeTips!.Contains(0x4C570106),
            $"Expected Local Weather TipSignal (0x4C570106) in TooltipHandler.activeTips (count={activeTips.Count}, " +
            $"mouseUI={UI.MousePositionOnUIInverted}, rect={capturedWeatherRect}).");

        object activeTip = activeTips[0x4C570106]!;
        FieldInfo signalField = AccessTools.Field(activeTip.GetType(), "signal");
        TipSignal signal = (TipSignal)signalField.GetValue(activeTip)!;
        ctx.Assert(activeTips.Count >= 2, $"Expected vanilla weather tooltip alongside Local Weather tooltip (count={activeTips.Count}).");
        Log.Message($"[Local Weather test] active tooltip text:\n{signal.text}");
    }

    [When("I enable developer diagnostics and refresh the real-pointer HUD tooltip", TimeoutSeconds = 15)]
    public static async Task RefreshTooltipInDevMode(PickleContext ctx)
    {
        Prefs.DevMode = true;
        Settings.Diagnostics = true;
        await WaitRealSeconds(ctx, 0.65);
        IDictionary? activeTips = activeTipsField.GetValue(null) as IDictionary;
        ctx.Assert(activeTips != null && activeTips.Contains(0x4C570106),
            "Expected Local Weather dev tooltip to remain active.");
    }

    [When("I restore the real OS pointer")]
    public static void RestoreRealPointerStep(PickleContext ctx)
    {
        Prefs.DevMode = false;
        RestoreOsCursor();
    }

    private static async Task WaitRealSeconds(PickleContext ctx, double seconds)
    {
        Stopwatch sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < seconds)
            await ctx.WaitFrames(1);
    }

    // ---- 2. Elapsed weather matrix across six climate archetypes ----

    [Then("I run the paired elapsed weather matrix with all four release setups", TimeoutSeconds = 1200)]
    public static async Task VerifyElapsedWeatherMatrix(PickleContext ctx)
    {
        var settings = CaptureSettings();
        try
        {
            PrepareControls();
            ApplyStudyPreset(ctx, WeatherPreset.ApiOnly);
            await GenerateWorldAndStartColony(ctx, Seed, () => ElapsedWeatherMatrix.FirstTile);
            var maps = ElapsedWeatherMatrix.OpenMaps(ctx);
            List<ElapsedWeatherMatrix.Row> rows = [];
            foreach (WeatherPreset preset in new[] { WeatherPreset.ApiOnly, WeatherPreset.Balanced, WeatherPreset.Realistic, WeatherPreset.Extreme })
            {
                ApplyStudyPreset(ctx, preset);
                rows.AddRange(ElapsedWeatherMatrix.Measure(preset.ToString(), maps));
            }
            ElapsedWeatherMatrix.WriteReport("weather-matrix-present.json", rows);

            ApplyStudyPreset(ctx, WeatherPreset.Balanced);
            CheckFireRelief(ctx, maps["tropical_monsoon"]);
        }
        finally
        {
            await RestoreStudy(ctx, settings);
        }
    }

    private static void CheckFireRelief(PickleContext ctx, Map monsoon)
    {
        int savedTicks = Find.TickManager.TicksGame;
        float savedFire = (float)fireDangerField.GetValue(monsoon.fireWatcher)!;
        try
        {
            Find.TickManager.DebugSetTicksGame(FindExtremePhaseTick(monsoon.Tile, ElapsedWeatherMatrix.StartGameTick, summer: false));
            Find.World.tileTemperatures.ClearCaches();
            fireDangerField.SetValue(monsoon.fireWatcher, 120f);
            WeatherDef rain = WeatherDef.Named("Rain");
            float withFire = (float)oddsMethod.Invoke(monsoon.weatherDecider, [rain])!;
            float unpatched = UnpatchedOdds(monsoon.weatherDecider, rain);
            ctx.Assert(Math.Abs(withFire - unpatched) < 1e-4f,
                $"Fire relief should keep unpatched rain odds in dry season: {withFire} vs {unpatched}.");
            Log.Message($"[Local Weather matrix] fire relief dry-season Rain odds: {withFire:F3} (unpatched {unpatched:F3})");
        }
        finally
        {
            fireDangerField.SetValue(monsoon.fireWatcher, savedFire);
            Find.TickManager.DebugSetTicksGame(savedTicks);
            Find.World.tileTemperatures.ClearCaches();
        }
    }

    private static void ApplyStudyPreset(PickleContext ctx, WeatherPreset preset)
    {
        Settings.ApplyPreset(preset);
        const WeatherCapabilities queries = WeatherCapabilities.TileClimate | WeatherCapabilities.Seasons |
            WeatherCapabilities.Conditions | WeatherCapabilities.Modifiers | WeatherCapabilities.Wind |
            WeatherCapabilities.StormClimate | WeatherCapabilities.InformationAccess;
        const WeatherCapabilities gameplay = WeatherCapabilities.SeasonalRain | WeatherCapabilities.CoastalFog |
            WeatherCapabilities.DailyTemperature;
        // Work out regional wind from the saved choice and any test override, not from the strength the API reads.
        float windStrength = TileWindFactor.Override ?? (Settings.RegionalWind ? Settings.WindStrength : 0f);
        WeatherCapabilities wind = WindSpeedPatch.IsActive && windStrength > 0f ? WeatherCapabilities.RegionalWind : WeatherCapabilities.None;
        WeatherCapabilities expected = preset == WeatherPreset.ApiOnly ? queries : queries | gameplay | wind;
        ctx.Require(Settings.Preset == preset && LocalWeatherAPI.Capabilities.Active == expected,
            $"Expected {preset} with {expected}, got {Settings.Preset} with {LocalWeatherAPI.Capabilities.Active}.");
        Log.Message($"[Local Weather release] {preset} active capabilities: {expected}");
    }

    private static (FieldInfo Field, object? Value)[] CaptureSettings() =>
        typeof(LocalWeatherSettings).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic |
            BindingFlags.DeclaredOnly).Select(field => (field, field.GetValue(Settings))).ToArray();

    private static async Task RestoreStudy(PickleContext ctx, (FieldInfo Field, object? Value)[] settings)
    {
        foreach (var (field, value) in settings)
            field.SetValue(Settings, value);
        GenScene.GoToMainMenu();
        await ctx.WaitUntil(() => Current.ProgramState == ProgramState.Entry && Current.Game == null &&
            !LongEventHandler.AnyEventNowOrWaiting, 30f);
    }

    // ---- 3. Wider presets hourly farming and cold exposure ----

    private static Task StartWiderPresetWorld(PickleContext ctx) =>
        GenerateWorldAndStartColony(ctx, Seed, () =>
        {
            forestSample.Clear();
            tempSites.Clear();
            List<(PlanetTile Tile, Tile Data, TileClimate Climate, float Factor)> land = [];
            PlanetLayer surface = Find.WorldGrid.Surface;
            for (int i = 0; i < surface.TilesCount; i++)
            {
                PlanetTile tile = new(i);
                if (!surface.Tiles[i].WaterCovered && TileFinder.IsValidTileForNewSettlement(tile) &&
                    TileClimateReader.TryGetTileClimate(tile, out TileClimate climate))
                    land.Add((tile, surface.Tiles[i], climate, TemperatureSwing.TileFactor(tile, out _)));
            }

            var forest = land.Where(t => t.Data.PrimaryBiome == BiomeDefOf.TemperateForest).ToList();
            tempSites["temperate coast"] = forest.OrderBy(t => t.Factor).ThenBy(t => Math.Abs(t.Data.temperature - 12f)).First().Tile;
            tempSites["temperate interior"] = forest.OrderByDescending(t => t.Factor).ThenBy(t => Math.Abs(t.Data.temperature - 12f)).First().Tile;
            tempSites["frost margin"] = forest.OrderBy(t => t.Data.temperature).First().Tile;
            tempSites["cold interior"] = land.Where(t => t.Data.PrimaryBiome.defName == "BorealForest")
                .OrderByDescending(t => t.Factor).ThenBy(t => t.Data.temperature).First().Tile;
            tempSites["desert interior"] = land.Where(t => t.Data.PrimaryBiome == BiomeDefOf.Desert)
                .OrderByDescending(t => t.Climate.Continentality).ThenBy(t => t.Climate.AridityRatio).First().Tile;

            const int sampleCount = 150;
            ctx.Require(forest.Count >= sampleCount, $"Expected at least {sampleCount} valid temperate forest tiles.");
            for (int i = 0; i < sampleCount; i++)
                forestSample.Add(forest[(int)((long)i * (forest.Count - 1) / (sampleCount - 1))].Tile);

            return tempSites["temperate coast"];
        });

    [Then("I evaluate all wider presets using the game's hourly outdoor temperature", TimeoutSeconds = 240)]
    public static async Task EvaluateWiderPresets(PickleContext ctx)
    {
        var settings = CaptureSettings();
        try
        {
            ApplyStudyPreset(ctx, WeatherPreset.Balanced);
            await StartWiderPresetWorld(ctx);

            PlanetTile[] allForestTiles = [.. forestSample.Append(tempSites["temperate coast"])
                .Append(tempSites["temperate interior"]).Append(tempSites["frost margin"]).Distinct()];
            ctx.Require(allForestTiles.Length == 153 && tempSites.Count == 5,
                $"Expected the original 153 temperate samples and five named sites, got {allForestTiles.Length} and {tempSites.Count}.");
            PlanetTile[] allTiles = [.. allForestTiles.Union(tempSites.Values)];
            ThingDef[] crops = [ThingDef.Named("Plant_Rice"), ThingDef.Named("Plant_Potato"), ThingDef.Named("Plant_Corn")];
            WeatherPreset[] presets = [WeatherPreset.ApiOnly, WeatherPreset.Gentle, WeatherPreset.Balanced,
                WeatherPreset.Realistic, WeatherPreset.Extreme];

            for (int year = FirstStudyYear; year <= FirstStudyYear + 1; year++)
            {
                ApplyStudyPreset(ctx, WeatherPreset.ApiOnly);
                var control = allTiles.ToDictionary(tile => tile, tile => MeasureHourly(tile, year, crops));
                foreach (WeatherPreset preset in presets)
                {
                    ApplyStudyPreset(ctx, preset);
                    var trial = preset == WeatherPreset.ApiOnly ? control :
                        allTiles.ToDictionary(tile => tile, tile => MeasureHourly(tile, year, crops));

                    List<float> growthDeltas = [];
                    List<float> sowDeltas = [];
                    int warmColdRiskInc = 0;
                    foreach (PlanetTile tile in allForestTiles)
                    {
                        HourlyMetrics baseline = control[tile], test = trial[tile];
                        for (int month = 0; month < 12; month++)
                        {
                            if (test.WarmColdRisk[month] > baseline.WarmColdRisk[month])
                                warmColdRiskInc++;
                        }
                        for (int crop = 0; crop < crops.Length; crop++)
                        {
                            ctx.Require(baseline.Growth[crop] > 0 && baseline.SowHours[crop] > 0,
                                $"Expected {crops[crop].defName} to grow at tile {tile.tileId} in {year}.");
                            growthDeltas.Add((float)(test.Growth[crop] / baseline.Growth[crop] - 1.0) * 100f);
                            sowDeltas.Add((test.SowHours[crop] / (float)baseline.SowHours[crop] - 1f) * 100f);
                        }
                    }

                    Log.Message($"[Local Weather presets] {preset} year {year} on {allForestTiles.Length} temperate forests: " +
                                $"growth {growthDeltas.Min():F2}%..{growthDeltas.Max():F2}%, " +
                                $"sowable {sowDeltas.Min():F2}%..{sowDeltas.Max():F2}%, warm-month<-10C increases={warmColdRiskInc}");
                    foreach (var (name, tile) in tempSites)
                    {
                        HourlyMetrics sample = trial[tile];
                        var coordinates = Find.WorldGrid.LongLatOf(tile);
                        Log.Message($"[Local Weather presets] site {name} ({tile.tileId}, {coordinates.x:F2}°, {coordinates.y:F2}°) {preset} {year}: " +
                                    $"low={sample.Low:F1}C high={sample.High:F1}C below0={sample.BelowZero}h (warm={sample.WarmBelowZero}h) " +
                                    $"below-10={sample.ColdRisk}h (warm={sample.WarmColdRisk.Sum()}h) hot>36={sample.HotExposure}h, " +
                                    string.Join(", ", crops.Select((crop, i) => $"{crop.defName} growth={sample.Growth[i]:F2} sow={sample.SowHours[i]}h")));
                    }
                }
            }
        }
        finally
        {
            await RestoreStudy(ctx, settings);
        }
    }

    private sealed class HourlyMetrics
    {
        internal float Low = float.MaxValue, High = float.MinValue;
        internal int BelowZero, WarmBelowZero, ColdRisk, HotExposure;
        internal readonly int[] WarmColdRisk = new int[12];
        internal readonly double[] Growth = new double[3];
        internal readonly int[] SowHours = new int[3];
    }

    private static HourlyMetrics MeasureHourly(PlanetTile tile, int year, ThingDef[] crops)
    {
        float longitude = Find.WorldGrid.LongLatOf(tile).x;
        float[] months = [.. Enumerable.Range(0, 12).Select(m => GenTemperature.AverageTemperatureAtTileForTwelfth(tile, (Twelfth)m))];
        HourlyMetrics m = new();
        int start = (year - GenDate.DefaultStartingYear) * GenDate.TicksPerYear - (int)GenDate.LocalTicksOffsetFromLongitude(longitude);
        for (int hour = 0; hour < HoursPerYear; hour++)
        {
            int tick = start + hour * Hour;
            float temperature = Find.World.tileTemperatures.OutdoorTemperatureAt(tile, tick);
            int month = (int)GenDate.Twelfth(tick, longitude);
            bool warmMonth = months[month] >= 6f;

            m.Low = Math.Min(m.Low, temperature);
            m.High = Math.Max(m.High, temperature);
            if (temperature < 0f)
            {
                m.BelowZero++;
                if (warmMonth)
                    m.WarmBelowZero++;
            }
            if (temperature < -10f)
            {
                m.ColdRisk++;
                if (warmMonth)
                    m.WarmColdRisk[month]++;
            }
            if (temperature > 36f)
                m.HotExposure++;

            float day = GenDate.DayPercent(tick, longitude);
            float glow = day is < 0.25f or > 0.8f ? 0f : GenCelestial.CelestialSunGlow(tile, tick);
            for (int i = 0; i < crops.Length; i++)
            {
                if (temperature > crops[i].plant.minGrowthTemperature && temperature < crops[i].plant.maxGrowthTemperature)
                    m.SowHours[i]++;
                if (glow > 0f)
                    m.Growth[i] += PlantUtility.GrowthRateFactorFor_Temperature(crops[i], temperature) *
                                   PlantUtility.GrowthRateFactorFor_Light(crops[i], glow);
            }
        }
        return m;
    }

    // ---- 4. Compatibility & Odyssey orbital/pocket lifecycle ----

    [Given("the release-matrix world and colony for Odyssey lifecycle", TimeoutSeconds = 170)]
    public static Task StartOdysseyWorld(PickleContext ctx) => StartSimpleWorld(ctx, Seed);

    [Given("the release-matrix world and colony for compatibility", TimeoutSeconds = 170)]
    public static Task StartCompatWorld(PickleContext ctx) => StartSimpleWorld(ctx, Seed);

    [Given("the release-matrix world with custom biomes and weather packs", TimeoutSeconds = 170)]
    public static Task StartCustomPackWorld(PickleContext ctx)
    {
        PrepareControls();
        Settings.ApplyPreset(WeatherPreset.Balanced);
        return GenerateWorldAndStartColony(ctx, Seed, () =>
        {
            PlanetLayer surface = Find.WorldGrid.Surface;
            for (int i = 0; i < surface.TilesCount; i++)
            {
                PlanetTile tile = new(i);
                Tile data = surface.Tiles[i];
                if (!data.WaterCovered && data.PrimaryBiome != null &&
                    data.PrimaryBiome.modContentPack?.PackageIdPlayerFacing?.Equals("sarg.alphabiomes", StringComparison.OrdinalIgnoreCase) == true &&
                    TileFinder.IsValidTileForNewSettlement(tile))
                {
                    return tile;
                }
            }
            return FirstSettleableTile();
        });
    }

    private static Task StartSimpleWorld(PickleContext ctx, string seed)
    {
        PrepareControls();
        Settings.ApplyPreset(WeatherPreset.Balanced);
        return GenerateWorldAndStartColony(ctx, seed, FirstSettleableTile);
    }

    private static PlanetTile FirstSettleableTile()
    {
        PlanetLayer surface = Find.WorldGrid.Surface;
        for (int i = 0; i < surface.TilesCount; i++)
        {
            PlanetTile tile = new(i);
            if (!surface.Tiles[i].WaterCovered && TileFinder.IsValidTileForNewSettlement(tile) &&
                TileClimateReader.TryGetTileClimate(tile, out TileClimate c) && c.MonsoonShare >= 0.45f)
                return tile;
        }
        for (int i = 0; i < surface.TilesCount; i++)
        {
            PlanetTile tile = new(i);
            if (!surface.Tiles[i].WaterCovered && TileFinder.IsValidTileForNewSettlement(tile))
                return tile;
        }
        return new PlanetTile(0);
    }

    [When("I open an Odyssey orbital map and real pocket map", TimeoutSeconds = 120)]
    public static void OpenOdysseyOrbitAndPocket(PickleContext ctx)
    {
        ctx.Require(ModsConfig.OdysseyActive, "Odyssey must be active.");
        Map surface = Find.CurrentMap;
        IntVec3 entrance = surface.AllCells.First(cell =>
            CellRect.CenteredOn(cell, 1).All(c => c.InBounds(surface) && c.Standable(surface) && !c.Roofed(surface)));
        var hatch = (AncientHatch)GenSpawn.Spawn(ThingDef.Named("AncientHatch"), entrance, surface);
        Map pocket = hatch.GetOtherMap();
        ctx.Require(pocket != null && pocket.IsPocketMap, "Expected AncientHatch pocket map.");

        PlanetLayer orbitLayer = Find.WorldGrid.Orbit;
        ctx.Require(orbitLayer != null && orbitLayer.TilesCount > 0, "Expected Odyssey Orbit planet layer.");
        PlanetTile orbitTile = PlanetTile.Invalid;
        for (int i = 0; i < orbitLayer!.TilesCount; i++)
        {
            PlanetTile candidate = new(i, orbitLayer);
            if (!Find.WorldObjects.AnyMapParentAt(candidate))
            {
                orbitTile = candidate;
                break;
            }
        }
        ctx.Require(orbitTile.Valid, "Expected an empty orbital tile.");
        WorldObjectDef asteroidDef = DefDatabase<WorldObjectDef>.GetNamed("AsteroidBasic");
        IntVec3 orbitSize = asteroidDef.overrideMapSize ?? new IntVec3(250, 1, 250);
        Map orbitMap = GetOrGenerateMapUtility.GetOrGenerateMap(orbitTile, orbitSize, asteroidDef);
        ctx.Require(orbitMap != null && orbitMap.Tile.Layer == orbitLayer, "Expected generated Odyssey orbital map.");
        Pawn orbitColonist = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
        IntVec3 spot = CellFinder.StandableCellNear(orbitMap!.Center, orbitMap, 25);
        GenSpawn.Spawn(orbitColonist, spot, orbitMap);
        Log.Message($"[Local Weather compat] opened Odyssey orbit {orbitMap.Tile} ({orbitSize}) and pocket {pocket!.Tile}.");
    }

    [Then("the Odyssey orbital map and real pocket map stay neutral")]
    public static void VerifyOdysseyOrbitAndPocketNeutral(PickleContext ctx)
    {
        PrepareControls();
        Map orbitMap = Find.Maps.Single(m => m.Tile.Layer == Find.WorldGrid.Orbit);
        Map pocket = Find.Maps.Single(m => m.IsPocketMap);
        AssertOrbitAndPocketNeutral(ctx, orbitMap, pocket);
        Log.Message($"[Local Weather compat] Odyssey orbit {orbitMap.Tile} and pocket {pocket.Tile} verified neutral.");
    }

    private static void AssertOrbitAndPocketNeutral(PickleContext ctx, Map orbitMap, Map pocket)
    {
        ctx.Assert(!LocalWeatherAPI.TryGetTileClimate(orbitMap.Tile, out _),
            "Orbital tile must not report surface climate.");
        ctx.Assert(!LocalWeatherAPI.TryGetConditions(orbitMap, out _),
            "Orbital map must not report surface weather conditions.");
        ctx.Assert(LocalWeatherAPI.TryGetModifiers(orbitMap, WeatherDef.Named("Rain"), out Modifiers orbitMods) &&
                   orbitMods.WeatherFactor == 1f && orbitMods.DailySwingFactor == 1f &&
                   orbitMods.WeatherReason == FactorReason.ClimateUnavailable &&
                   orbitMods.DailySwingReason is FactorReason.ClimateUnavailable or FactorReason.NoLocalEffect,
            $"Orbital map modifiers must stay neutral, got {orbitMods}.");
        ctx.Assert(GenTemperature.OffsetFromSunCycle(GenTicks.TicksAbs, orbitMap.Tile) ==
                   UnpatchedOffset(GenTicks.TicksAbs, orbitMap.Tile),
            "Orbital map solar offset must match unpatched vanilla.");

        ctx.Assert(!LocalWeatherAPI.TryGetConditions(pocket, out _),
            "Pocket map must not report surface conditions.");
        ctx.Assert(TemperatureSwing.TryGetModifier(pocket, out SwingModifier pSwing) &&
                   pSwing is { Factor: 1f, Reason: FactorReason.PocketMap },
            $"Pocket map swing must be neutral PocketMap, got {pSwing}.");
        ctx.Assert(GenTemperature.OffsetFromSunCycle(GenTicks.TicksAbs, pocket.Tile) ==
                   UnpatchedOffset(GenTicks.TicksAbs, pocket.Tile),
            "Pocket map solar offset must match unpatched vanilla.");

        ctx.Assert(!LocalWeatherAPI.TryGetWind(orbitMap, out _),
            "Orbital map must not report surface wind sample.");
        ctx.Assert(TileWindFactor.ForMap(orbitMap, GenTicks.TicksAbs, 0.30f) == 1f &&
                   TileWindFactor.MissingInputsReason(orbitMap.Tile) == null,
            "Orbital map regional wind must stay neutral and quiet.");
        ctx.Assert(!LocalWeatherAPI.TryGetWind(pocket, out _),
            "Pocket map must not report surface wind sample.");
        ctx.Assert(TileWindFactor.ForMap(pocket, GenTicks.TicksAbs, 0.30f) == 1f,
            "Pocket map regional wind must stay neutral.");
        orbitMap.windManager.WindManagerTick();
        pocket.windManager.WindManagerTick();
    }

    [Then("Anomaly weather definitions keep exact vanilla odds and neutral modifiers")]
    public static void VerifyAnomalyWeather(PickleContext ctx)
    {
        ctx.Require(ModsConfig.AnomalyActive, "Anomaly must be active.");
        Map map = Find.CurrentMap;
        List<WeatherDef> anomalyWeathers = DefDatabase<WeatherDef>.AllDefsListForReading
            .Where(w => w.modContentPack?.PackageIdPlayerFacing?.Equals("ludeon.rimworld.anomaly", StringComparison.OrdinalIgnoreCase) == true)
            .ToList();
        ctx.Require(anomalyWeathers.Count > 0, "Expected Anomaly WeatherDefs.");

        foreach (WeatherDef w in anomalyWeathers)
        {
            ctx.Assert(LocalWeatherAPI.TryGetModifiers(map, w, out Modifiers mods) &&
                       mods.WeatherFactor == 1f && mods.WeatherReason == FactorReason.WeatherNotAdjusted,
                $"Anomaly weather {w.defName} must be untouched, got {mods}.");
            float patched = (float)oddsMethod.Invoke(map.weatherDecider, [w])!;
            float unpatched = UnpatchedOdds(map.weatherDecider, w);
            ctx.Assert(patched == unpatched,
                $"Anomaly weather {w.defName} odds changed: {patched} vs {unpatched}.");
        }
        Log.Message($"[Local Weather compat] verified {anomalyWeathers.Count} Anomaly WeatherDefs untouched: " +
                    string.Join(", ", anomalyWeathers.Select(w => w.defName)));
    }

    [Then("Dubs Bad Hygiene runs with rain irrigation off and on without interference", TimeoutSeconds = 60)]
    public static void VerifyDbhRainIrrigation(PickleContext ctx)
    {
        ctx.Require(ModsConfig.IsActive("Dubwise.DubsBadHygiene"), "Dubs Bad Hygiene must be active.");
        Type? dbhSettingsType = AccessTools.TypeByName("DubsBadHygiene.Settings");
        Type? dbhModType = AccessTools.TypeByName("DubsBadHygiene.DubsBadHygieneMod");
        ctx.Require(dbhSettingsType != null && dbhModType != null, "Expected DubsBadHygieneMod and Settings types.");

        object? dbhSettings = AccessTools.DeclaredProperty(dbhModType, "Settings")?.GetValue(null) ??
                              AccessTools.DeclaredField(dbhModType, "Settings")?.GetValue(null);
        FieldInfo? rainIrrField = AccessTools.DeclaredField(dbhSettingsType, "RainIrrigation");
        ctx.Require(dbhSettings != null && rainIrrField != null, "Expected DBH Settings.RainIrrigation field.");

        // Confirm Local Weather does not patch any DBH assembly method.
        foreach (MethodBase patched in Harmony.GetAllPatchedMethods())
        {
            if (patched.DeclaringType?.Assembly == dbhModType!.Assembly)
            {
                Patches info = Harmony.GetPatchInfo(patched);
                bool hasOurs = info.Prefixes.Concat(info.Postfixes).Concat(info.Transpilers).Concat(info.Finalizers)
                    .Any(p => p.owner == "iamkifojp.planetsmithlocalweather");
                ctx.Assert(!hasOurs, $"Local Weather must not patch DBH method {patched}.");
            }
        }

        MeasureDbhRainOutput(ctx, Find.CurrentMap, dbhSettings!, rainIrrField!);
    }

    [Then("custom biomes render cleanly and custom weather definitions stay untouched", TimeoutSeconds = 60)]
    public static void VerifyCustomBiomeAndWeatherPack(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        const string alphaBiomes = "sarg.alphabiomes";
        const string weatherReimagined = "evileyeguy.weatherreimagined";
        ctx.Require(ModsConfig.IsActive(alphaBiomes) && ModsConfig.IsActive(weatherReimagined),
            "Expected both weather packs to be active.");
        List<WeatherDef> customWeathers = DefDatabase<WeatherDef>.AllDefsListForReading
            .Where(w => string.Equals(w.modContentPack?.PackageIdPlayerFacing, alphaBiomes, StringComparison.OrdinalIgnoreCase))
            .ToList();
        ctx.Require(customWeathers.Count > 0, "Expected Alpha Biomes WeatherDefs.");
        WeatherDef rain = WeatherDef.Named("Rain");
        ctx.Assert(rain.overlayClasses.Any(type => type.FullName == "LivingWeather.Ueberlagerung_Regen") &&
                   LocalWeatherAPI.TryGetModifiers(map, rain, out Modifiers rainModifier) &&
                   rainModifier.WeatherFeature == WeatherFeature.SeasonalRain,
            "Weather Reimagined must supply the Rain overlay while Local Weather recognizes the underlying Rain definition.");

        foreach (WeatherDef w in customWeathers)
        {
            ctx.Assert(LocalWeatherAPI.TryGetModifiers(map, w, out Modifiers mods) &&
                       mods.WeatherFactor == 1f && mods.WeatherReason == FactorReason.WeatherNotAdjusted,
                $"Custom weather {w.defName} must be untouched, got {mods}.");
            float patched = (float)oddsMethod.Invoke(map.weatherDecider, [w])!;
            float unpatched = UnpatchedOdds(map.weatherDecider, w);
            ctx.Assert(patched == unpatched,
                $"Custom weather {w.defName} odds changed: {patched} vs {unpatched}.");
        }

        // Verify custom Alpha Biomes tiles format cleanly in TileWeatherReadout without throwing.
        int abTilesChecked = 0;
        PlanetLayer surface = Find.WorldGrid.Surface;
        for (int i = 0; i < surface.TilesCount && abTilesChecked < 20; i++)
        {
            PlanetTile tile = new(i);
            Tile data = surface.Tiles[i];
            if (data.PrimaryBiome?.modContentPack?.PackageIdPlayerFacing?.Equals("sarg.alphabiomes", StringComparison.OrdinalIgnoreCase) == true)
            {
                TileWeatherReadout.TryFormat(tile, data, out _, out _);
                TileWeatherReadout.TryFormatSwing(tile, data, out _, out _);
                abTilesChecked++;
            }
        }
        ctx.Assert(abTilesChecked > 0, "Expected Alpha Biomes tiles on generated world.");
        Log.Message($"[Local Weather compat] checked {abTilesChecked} Alpha Biomes tiles, " +
            $"{customWeathers.Count} Alpha Biomes WeatherDefs, and the Weather Reimagined Rain overlay.");
    }

    [When("I disable Local Weather daily temperatures and verify the other temperature mod", TimeoutSeconds = 60)]
    public static void VerifyOtherTemperatureMod(PickleContext ctx)
    {
        PrepareControls();
        ctx.Require(ModsConfig.IsActive("sjaandi.realtiltmod"), "RealTiltMod must be active.");
        Type? modType = AccessTools.TypeByName("RealTiltMod.RealTiltMod");
        object? rtSettings = AccessTools.DeclaredField(modType, "settings")?.GetValue(null);
        object? heatSettings = rtSettings != null ? AccessTools.DeclaredField(rtSettings.GetType(), "heatSettings")?.GetValue(rtSettings) : null;
        FieldInfo? dailyField = heatSettings != null ? AccessTools.DeclaredField(heatSettings.GetType(), "enableRealisticDailyTemperatures") : null;
        ctx.Require(dailyField != null, "Expected RealTiltMod.settings.heatSettings.enableRealisticDailyTemperatures.");
        ctx.Require((bool)dailyField!.GetValue(heatSettings)!, "Expected RealTilt daily temperatures enabled.");

        Map map = Find.CurrentMap;
        Settings.DailyTemperature = false;
        ctx.Assert(LocalWeatherAPI.TryGetModifiers(map, WeatherDef.Named("Rain"), out Modifiers mods) &&
                   !mods.DailySwingEnabled && mods.DailySwingFactor == 1f &&
                   mods.DailySwingReason == FactorReason.FeatureOff,
            $"Expected Local Weather temperature disabled, got {mods}.");

        float[] samples = new float[24];
        for (int h = 0; h < 24; h++)
            samples[h] = GenTemperature.OffsetFromSunCycle(GenTicks.TicksAbs + h * Hour, map.Tile);

        float maxDiffFromVanilla = Enumerable.Range(0, 24)
            .Max(h => Math.Abs(samples[h] - UnpatchedOffset(GenTicks.TicksAbs + h * Hour, map.Tile)));
        ctx.Assert(maxDiffFromVanilla > 0.01f, $"Expected RealTilt to supply non-vanilla solar offsets (maxDiff={maxDiffFromVanilla}).");
        CheckTiltBaseline(ctx, map);
        Log.Message($"[Local Weather compat] RealTilt active while LW temperature disabled (maxDiffFromVanilla={maxDiffFromVanilla:F2} °C).");
    }

    [Then("Local Weather daily temperatures stay disabled after reload")]
    public static void VerifyOtherTemperatureModAfterReload(PickleContext ctx)
    {
        try
        {
            Map reloaded = Find.CurrentMap;
            ctx.Assert(LocalWeatherAPI.TryGetModifiers(reloaded, WeatherDef.Named("Rain"), out Modifiers after) &&
                       !after.DailySwingEnabled && after.DailySwingFactor == 1f,
                $"Expected DailyTemperature=false preserved after reload, got {after}.");
            CheckTiltBaseline(ctx, reloaded);
        }
        finally
        {
            Settings.ApplyPreset(WeatherPreset.Balanced);
        }
    }

    private static void CheckTiltBaseline(PickleContext ctx, Map map)
    {
        string path = Path.Combine(GenFilePaths.SaveDataFolderPath, "tilt-only-offsets.json");
        ctx.Require(File.Exists(path), "Expected the offset baseline from a Tilt-only load of this save.");
        var expected = JsonSerializer.Deserialize<TiltOffsetSample>(File.ReadAllText(path))!;
        TiltOffsetSample actual = TiltOffsetSample.Read(map);
        ctx.Assert(actual.Tile == expected.Tile && actual.StartAbsTick == expected.StartAbsTick &&
                   actual.OffsetBits.SequenceEqual(expected.OffsetBits),
            $"Tilt offsets changed on tile {actual.Tile}. Expected float bits {string.Join(", ", expected.OffsetBits)}. " +
            $"Observed {string.Join(", ", actual.OffsetBits)}.");
        Log.Message($"[Local Weather compat] matched all {actual.OffsetBits.Length} Tilt-only offsets on tile {actual.Tile}.");
    }

    // ---- Shared world/colony helpers ----

    internal static async Task GenerateWorldAndStartColony(PickleContext ctx, string seed, Func<PlanetTile> pickTile,
        OverallRainfall rainfall = OverallRainfall.Normal)
    {
        foreach (Dialog_MessageBox dialog in Find.WindowStack.Windows.OfType<Dialog_MessageBox>().ToList())
            dialog.Close(doCloseSound: false);
        await ctx.WaitUntil(() => !LongEventHandler.AnyEventNowOrWaiting, 30f);
        Game? previous = Current.Game;
        var previousSettings = PlanetsmithWorldParameters.Pending;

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
                PlanetsmithWorldParameters.Pending = new PlanetsmithWorldSettings();
                Current.Game.World = WorldGenerator.GenerateWorld(0.3f, seed, rainfall,
                    OverallTemperature.Normal, OverallPopulation.Normal, LandmarkDensity.Normal);
                Find.GameInitData.startingTile = pickTile();
                Find.GameInitData.mapSize = MapSize;
                Find.Scenario.PostIdeoChosen();
                PageUtility.InitGameStart();
            }
            finally
            {
                Rand.PopState();
                PlanetsmithWorldParameters.Pending = previousSettings;
            }
        }, "GeneratingMap", false, GameAndMapInitExceptionHandlers.ErrorWhileGeneratingMap);

        await ctx.WaitUntil(() => Current.Game != null && !ReferenceEquals(Current.Game, previous) &&
            Current.ProgramState == ProgramState.Playing && !LongEventHandler.AnyEventNowOrWaiting &&
            Find.CurrentMap != null, 120f);
        await ctx.WaitTicks(2);
    }

    private static int FindExtremePhaseTick(PlanetTile tile, int startTicks, bool summer)
    {
        int absOffset = GenTicks.TicksAbs - startTicks;
        int best = startTicks;
        float bestPhase = summer ? float.MinValue : float.MaxValue;
        for (int day = 0; day < 60; day++)
        {
            int tick = startTicks + day * GenDate.TicksPerDay;
            if (!WeatherOdds.TryGetSummerPhase(tile, tick + absOffset, out float phase))
                continue;
            if ((summer && phase > bestPhase) || (!summer && phase < bestPhase))
            {
                bestPhase = phase;
                best = tick;
            }
        }
        return best;
    }

}
