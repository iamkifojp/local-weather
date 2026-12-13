using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using HarmonyLib;
using Planetsmith;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;
using Verse.Profile;
using Waylith;

namespace PlanetsmithLocalWeather.Tests;

[PickleSteps]
public static class ReleaseMatrixSteps
{
    private const string Seed = "local-weather-parity-beta";
    private const int MapSize = 75;
    private const int StepTicks = 250; // 0.1 game hour
    private const double HoursPerStep = StepTicks / (double)GenDate.TicksPerHour;
    private const int Hour = GenDate.TicksPerHour;
    private const int HoursPerYear = GenDate.TicksPerYear / Hour;
    private const int FirstStudyYear = GenDate.DefaultStartingYear + 1;

    private static readonly FieldInfo drawHeightField = AccessTools.DeclaredField(typeof(WITab_Terrain), "lastDrawnHeight");
    private static readonly FieldInfo scrollPosField = AccessTools.DeclaredField(typeof(WITab_Terrain), "scrollPosition");
    private static readonly FieldInfo activeTipsField = AccessTools.DeclaredField(typeof(TooltipHandler), "activeTips");
    private static readonly FieldInfo fireDangerField = AccessTools.DeclaredField(typeof(FireWatcher), "fireDanger");
    private static readonly FieldInfo curWeatherDurationField = AccessTools.DeclaredField(typeof(WeatherDecider), "curWeatherDuration");
    private static readonly FieldInfo rainAllowedAgainField = AccessTools.DeclaredField(typeof(WeatherDecider), "ticksWhenRainAllowedAgain");
    private static readonly MethodInfo chooseNextWeatherMethod = AccessTools.DeclaredMethod(typeof(WeatherDecider), "ChooseNextWeather");
    private static readonly MethodInfo oddsMethod = AccessTools.DeclaredMethod(typeof(WeatherDecider), "CurrentWeatherCommonality");
    private static readonly MethodInfo offsetMethod = AccessTools.DeclaredMethod(typeof(GenTemperature), "OffsetFromSunCycle");

    private static PlanetTile dualRowTile = PlanetTile.Invalid;
    private static Rect? capturedWeatherRect;
    private static bool captureWeatherRect;
    private static Harmony? pointerHarmony;
    private static CGPoint? savedOsCursor;

    private static readonly Dictionary<string, PlanetTile> archetypes = [];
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
                if (!TileWeatherReadout.TryFormat(tile, data, out _, out _) ||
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

    [When("I inspect the dual-row tile on the world map with both rows scrolled into view", TimeoutSeconds = 30)]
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

    [Then("both Local weather and Day-night difference rows are visible on the Terrain tab", TimeoutSeconds = 30)]
    public static async Task VerifyBothTerrainRows(PickleContext ctx)
    {
        WorldInspectPane pane = Find.WorldInterface.inspectPane;
        WITab_Terrain? tab = pane.CurTabs?.OfType<WITab_Terrain>().FirstOrDefault();
        ctx.Require(tab != null, "Expected WITab_Terrain on the world inspect pane.");

        ctx.Assert(TileWeatherReadout.TryFormat(dualRowTile, dualRowTile.Tile, out string weatherVal, out _),
            "Expected Local weather row text.");
        ctx.Assert(TileWeatherReadout.TryFormatSwing(dualRowTile, dualRowTile.Tile, out string swingVal, out _),
            "Expected Day-night difference row text.");

        drawHeightField.SetValue(tab!, 0f);
        await ctx.WaitUntil(() => (float)drawHeightField.GetValue(tab!)! > 0f, 5f);
        float height = (float)drawHeightField.GetValue(tab!)!;
        scrollPosField.SetValue(tab!, new Vector2(0f, Mathf.Max(0f, height - 470f)));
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

    [Given("the release-matrix world and six climate archetypes", TimeoutSeconds = 170)]
    public static async Task StartWeatherMatrixWorld(PickleContext ctx)
    {
        PrepareControls();
        Settings.ApplyPreset(WeatherPreset.Balanced);
        await GenerateWorldAndStartColony(ctx, Seed, () =>
        {
            archetypes.Clear();
            PlanetLayer surface = Find.WorldGrid.Surface;
            List<(PlanetTile Tile, Tile Data, TileClimate Climate)> rainNorth = [];
            List<(PlanetTile Tile, TileClimate Climate)> rainSouth = [];
            List<(PlanetTile Tile, TileClimate Climate)> coldCoast = [];
            List<(PlanetTile Tile, TileClimate Climate)> desertCoast = [];
            List<(PlanetTile Tile, Tile Data, TileClimate Climate)> mixedSnow = [];

            for (int i = 0; i < surface.TilesCount; i++)
            {
                PlanetTile tile = new(i);
                Tile data = surface.Tiles[i];
                if (data.WaterCovered || data.PrimaryBiome == null ||
                    !TileClimateReader.TryGetTileClimate(tile, out TileClimate climate))
                    continue;

                bool settleable = TileFinder.IsValidTileForNewSettlement(tile);
                bool allowsRain = KnownWeather.BiomeAllowsRain(data.PrimaryBiome, climate.AnnualRainfallMm);
                bool allowsFog = KnownWeather.BiomeAllowsFog(data.PrimaryBiome, climate.AnnualRainfallMm);
                float lat = Find.WorldGrid.LongLatOf(tile).y;

                if (settleable && data.PrimaryBiome == BiomeDefOf.TropicalRainforest && allowsRain &&
                    climate.Has(ClimateFields.MonsoonShare | ClimateFields.SeasonalTemperatures | ClimateFields.CoastalAnomaly) &&
                    climate.WinterMinimumCelsius >= 8f && climate.CoastalAnomaly >= 0f)
                {
                    rainNorth.Add((tile, data, climate));
                }

                if (settleable && lat < -8f && allowsRain &&
                    climate.Has(ClimateFields.MonsoonShare | ClimateFields.SeasonalTemperatures) &&
                    climate.MonsoonShare >= 0.45f && climate.WinterMinimumCelsius >= 5f)
                {
                    rainSouth.Add((tile, climate));
                }

                if (settleable && allowsFog && climate.Has(ClimateFields.CoastalAnomaly | ClimateFields.CoastalInfluence) &&
                    climate.CoastalAnomaly <= -0.5f && climate.AnnualMeanCelsius < 18f)
                {
                    coldCoast.Add((tile, climate));
                }

                if (data.PrimaryBiome == BiomeDefOf.Desert && !allowsFog &&
                    climate.Has(ClimateFields.CoastalAnomaly | ClimateFields.CoastalInfluence) &&
                    climate.CoastalAnomaly <= -0.4f)
                {
                    desertCoast.Add((tile, climate));
                }

                if (settleable && allowsRain &&
                    climate.Has(ClimateFields.MonsoonShare | ClimateFields.AnnualTemperature))
                {
                    float amp = Math.Abs(GenTemperature.SeasonalShiftAmplitudeAt(tile));
                    if (amp >= 4f && climate.AnnualMeanCelsius - amp <= -2f && climate.AnnualMeanCelsius + amp >= 12f)
                        mixedSnow.Add((tile, data, climate));
                }
            }

            var high = rainNorth.Where(c => c.Climate.MonsoonShare >= 0.60f).ToList();
            var low = rainNorth.Where(c => c.Climate.MonsoonShare <= 0.05f).ToList();
            float bestDiff = float.MaxValue;
            foreach (var h in high)
            {
                foreach (var l in low)
                {
                    float diff = Math.Abs(h.Climate.AnnualRainfallMm - l.Climate.AnnualRainfallMm);
                    if (diff < bestDiff)
                    {
                        bestDiff = diff;
                        archetypes["tropical_monsoon"] = h.Tile;
                        archetypes["non_monsoon_control"] = l.Tile;
                    }
                }
            }

            archetypes["southern_monsoon"] = rainSouth.OrderByDescending(c => c.Climate.MonsoonShare).First().Tile;
            archetypes["cold_coast"] = coldCoast.OrderBy(c => c.Climate.CoastalAnomaly).ThenBy(c => c.Climate.AnnualMeanCelsius).First().Tile;
            archetypes["desert_coast"] = desertCoast.OrderBy(c => c.Climate.CoastalAnomaly).First().Tile;
            archetypes["mixed_snow_rain"] = mixedSnow.OrderByDescending(c => c.Climate.MonsoonShare).First().Tile;

            foreach (var (name, tile) in archetypes)
            {
                ctx.Require(tile.Valid, $"Missing archetype {name}.");
                TileClimateReader.TryGetTileClimate(tile, out TileClimate c);
                Vector2 ll = Find.WorldGrid.LongLatOf(tile);
                Log.Message($"[Local Weather matrix] site {name}: tile {tile.tileId} ({ll.x:F2}°, {ll.y:F2}°) {tile.Tile.PrimaryBiome.defName} " +
                            $"rain={c.AnnualRainfallMm:F0}mm mean={c.AnnualMeanCelsius:F1}°C share={c.MonsoonShare:P1} coast={c.CoastalAnomaly:F2}");
            }
            return archetypes["tropical_monsoon"];
        });
    }

    [Then("a 60-day smoke and 5-year elapsed weather matrix matches the expected seasonal, coastal, desert, snow, storm and fire-relief behavior", TimeoutSeconds = 180)]
    public static void VerifyElapsedWeatherMatrix(PickleContext ctx)
    {
        List<Map> extraMaps = [];
        try
        {
            Dictionary<string, Map> maps = new() { ["tropical_monsoon"] = Find.CurrentMap };
            foreach (var (name, tile) in archetypes)
            {
                if (maps.ContainsKey(name))
                    continue;
                if (Find.WorldObjects.MapParentAt(tile) == null)
                    SettleUtility.AddNewHome(tile, Faction.OfPlayer);
                Map m = GetOrGenerateMapUtility.GetOrGenerateMap(tile, new IntVec3(MapSize, 1, MapSize), null);
                extraMaps.Add(m);
                maps[name] = m;
            }

            foreach (var (name, map) in maps)
            {
                MatrixRun smokeCtrl = RunWeatherMatrix(map, 60, enabled: false, seed: 5122);
                MatrixRun smokeBal = RunWeatherMatrix(map, 60, enabled: true, seed: 5122);
                MatrixRun ctrl5y = RunWeatherMatrix(map, 300, enabled: false, seed: 5122);
                MatrixRun bal5y = RunWeatherMatrix(map, 300, enabled: true, seed: 5122);

                LogMatrixRow(name, "60d", smokeCtrl, smokeBal);
                LogMatrixRow(name, "5y", ctrl5y, bal5y);

                switch (name)
                {
                    case "tropical_monsoon":
                    case "southern_monsoon":
                        ctx.Assert(bal5y.SeparationPoints >= 5.0 && Math.Abs(bal5y.AnnualRainPct - ctrl5y.AnnualRainPct) <= 2.5,
                            $"{name} 5y failed: sep={bal5y.SeparationPoints:F2}, drift={bal5y.AnnualRainPct - ctrl5y.AnnualRainPct:F2}");
                        break;
                    case "non_monsoon_control":
                        ctx.Assert(Math.Abs(bal5y.AnnualRainPct - ctrl5y.AnnualRainPct) < 0.01 &&
                                   Math.Abs(bal5y.SeparationPoints - ctrl5y.SeparationPoints) < 0.01,
                            $"{name} should match API-only control: {bal5y.AnnualRainPct:F2} vs {ctrl5y.AnnualRainPct:F2}");
                        break;
                    case "cold_coast":
                        ctx.Assert(bal5y.FogHours > ctrl5y.FogHours,
                            $"cold_coast Fog should rise under Balanced: {bal5y.FogHours:F1}h vs {ctrl5y.FogHours:F1}h");
                        break;
                    case "desert_coast":
                        ctx.Assert(bal5y.FogHours == 0 && ctrl5y.FogHours == 0,
                            $"desert_coast Fog must stay 0h: bal={bal5y.FogHours:F1}, ctrl={ctrl5y.FogHours:F1}");
                        break;
                    case "mixed_snow_rain":
                        ctx.Assert(bal5y.SnowHours > 0 && Math.Abs(bal5y.SnowHours - ctrl5y.SnowHours) < ctrl5y.SnowHours * 0.25 + 20,
                            $"mixed_snow_rain snow hours: bal={bal5y.SnowHours:F1}, ctrl={ctrl5y.SnowHours:F1}");
                        break;
                }
            }

            // Fire-relief bypass check on tropical_monsoon in dry season.
            Map monsoon = maps["tropical_monsoon"];
            int savedTicks = Find.TickManager.TicksGame;
            float savedFire = (float)fireDangerField.GetValue(monsoon.fireWatcher)!;
            try
            {
                Settings.ApplyPreset(WeatherPreset.Balanced);
                int dryTick = FindExtremePhaseTick(monsoon.Tile, savedTicks, summer: false);
                Find.TickManager.DebugSetTicksGame(dryTick);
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
            }
        }
        finally
        {
            Settings.ApplyPreset(WeatherPreset.Balanced);
            foreach (Map m in extraMaps)
            {
                MapParent parent = m.Parent;
                Current.Game.DeinitAndRemoveMap(m, notifyPlayer: false);
                if (parent != null && Find.WorldObjects.Contains(parent))
                    Find.WorldObjects.Remove(parent);
            }
        }
    }

    private sealed class MatrixSeason
    {
        internal double TotalHours, RainHours, FogHours, SnowHours, StormHours, RainRateH, SnowRateH, DaylightH, DarkH;
        internal double TotalDryH, LongestDryH;
        internal int DrySpells;
        internal readonly Dictionary<string, int> Starts = new(StringComparer.Ordinal);
        internal readonly Dictionary<string, double> Hours = new(StringComparer.Ordinal);
    }

    private sealed class MatrixRun
    {
        internal readonly MatrixSeason Summer = new();
        internal readonly MatrixSeason Winter = new();
        internal double AnnualHours => Summer.TotalHours + Winter.TotalHours;
        internal double AnnualRainPct => AnnualHours > 0 ? 100.0 * (Summer.RainHours + Winter.RainHours) / AnnualHours : 0.0;
        internal double SummerRainPct => Summer.TotalHours > 0 ? 100.0 * Summer.RainHours / Summer.TotalHours : 0.0;
        internal double WinterRainPct => Winter.TotalHours > 0 ? 100.0 * Winter.RainHours / Winter.TotalHours : 0.0;
        internal double SeparationPoints => SummerRainPct - WinterRainPct;
        internal double FogHours => Summer.FogHours + Winter.FogHours;
        internal double SnowHours => Summer.SnowHours + Winter.SnowHours;
    }

    private static MatrixRun RunWeatherMatrix(Map map, int days, bool enabled, int seed)
    {
        MatrixRun run = new();
        WeatherManager manager = map.weatherManager;
        WeatherDecider decider = map.weatherDecider;

        int savedTicks = Find.TickManager.TicksGame;
        WeatherDef savedCur = manager.curWeather;
        WeatherDef savedLast = manager.lastWeather;
        int savedAge = manager.curWeatherAge;
        int savedDuration = (int)curWeatherDurationField.GetValue(decider)!;
        object savedRainTick = rainAllowedAgainField.GetValue(decider)!;

        Settings.SeasonalRain = enabled;
        Settings.CoastalFog = enabled;
        Rand.PushState(seed);
        try
        {
            int simTicks = savedTicks + 10 * GenDate.TicksPerDay;
            Find.TickManager.DebugSetTicksGame(simTicks);
            Find.World.tileTemperatures.ClearCaches();
            rainAllowedAgainField.SetValue(decider, 0);
            WeatherDef initial = (WeatherDef)chooseNextWeatherMethod.Invoke(decider, null)!;
            manager.lastWeather = initial;
            manager.curWeather = initial;
            manager.curWeatherAge = 0;
            curWeatherDurationField.SetValue(decider, initial.durationRange.RandomInRange);

            int totalSteps = days * (GenDate.TicksPerDay / StepTicks);
            bool prevSummer = IsSummer(map.Tile);
            bool inDry = KnownWeather.FeatureFor(manager.curWeather) != WeatherFeature.SeasonalRain;
            double curDryH = 0.0;
            Increment(prevSummer ? run.Summer.Starts : run.Winter.Starts, manager.curWeather.defName, 1);

            for (int step = 0; step < totalSteps; step++)
            {
                simTicks += StepTicks;
                Find.TickManager.DebugSetTicksGame(simTicks);
                Find.World.tileTemperatures.WorldComponentTick();
                manager.curWeatherAge += StepTicks;

                bool summer = IsSummer(map.Tile);
                if (summer != prevSummer)
                {
                    if (inDry && curDryH > 0.0)
                    {
                        CloseDry(prevSummer ? run.Summer : run.Winter, curDryH);
                        curDryH = 0.0;
                    }
                    prevSummer = summer;
                }

                MatrixSeason s = summer ? run.Summer : run.Winter;
                WeatherDef cur = manager.curWeather;
                s.TotalHours += HoursPerStep;
                Increment(s.Hours, cur.defName, HoursPerStep);

                bool isRain = KnownWeather.FeatureFor(cur) == WeatherFeature.SeasonalRain;
                if (isRain)
                {
                    s.RainHours += HoursPerStep;
                    if (inDry && curDryH > 0.0)
                    {
                        CloseDry(s, curDryH);
                        curDryH = 0.0;
                    }
                    inDry = false;
                }
                else
                {
                    inDry = true;
                    curDryH += HoursPerStep;
                }

                if (cur == KnownWeather.FogDef)
                    s.FogHours += HoursPerStep;
                if (cur.snowRate > 0f)
                    s.SnowHours += HoursPerStep;
                if (cur.defName is "RainyThunderstorm" or "DryThunderstorm")
                    s.StormHours += HoursPerStep;

                s.RainRateH += manager.RainRate * HoursPerStep;
                s.SnowRateH += manager.SnowRate * HoursPerStep;
                if (GenCelestial.CelestialSunGlow(map.Tile, GenTicks.TicksAbs) > 0.5f)
                    s.DaylightH += HoursPerStep;
                else
                    s.DarkH += HoursPerStep;

                int duration = (int)curWeatherDurationField.GetValue(decider)!;
                if (map.fireWatcher.LargeFireDangerPresent ||
                    !cur.temperatureRange.Includes(map.mapTemperature.OutdoorTemp) ||
                    (ModsConfig.AnomalyActive && map.gameConditionManager.BrightnessChanging))
                {
                    duration = (int)(duration * 0.25f);
                }

                if (manager.curWeatherAge > duration)
                {
                    WeatherDef next = (WeatherDef)chooseNextWeatherMethod.Invoke(decider, null)!;
                    manager.lastWeather = cur;
                    manager.curWeather = next;
                    manager.curWeatherAge = 0;
                    curWeatherDurationField.SetValue(decider, next.durationRange.RandomInRange);
                    Increment(s.Starts, next.defName, 1);
                }
            }

            if (inDry && curDryH > 0.0)
                CloseDry(prevSummer ? run.Summer : run.Winter, curDryH);

            return run;
        }
        finally
        {
            Rand.PopState();
            Settings.ApplyPreset(WeatherPreset.Balanced);
            manager.curWeather = savedCur;
            manager.lastWeather = savedLast;
            manager.curWeatherAge = savedAge;
            curWeatherDurationField.SetValue(decider, savedDuration);
            rainAllowedAgainField.SetValue(decider, savedRainTick);
            Find.TickManager.DebugSetTicksGame(savedTicks);
            Find.World.tileTemperatures.ClearCaches();
        }
    }

    private static void LogMatrixRow(string site, string span, MatrixRun ctrl, MatrixRun bal)
    {
        double meanDryCtrlW = ctrl.Winter.DrySpells > 0 ? ctrl.Winter.TotalDryH / ctrl.Winter.DrySpells : 0;
        double meanDryBalW = bal.Winter.DrySpells > 0 ? bal.Winter.TotalDryH / bal.Winter.DrySpells : 0;
        Log.Message(
            $"[Local Weather matrix] {site} {span} | " +
            $"API-only: ann={ctrl.AnnualRainPct:F2}% S/W={ctrl.SummerRainPct:F2}/{ctrl.WinterRainPct:F2}% (sep={ctrl.SeparationPoints:+0.00;-0.00}) " +
            $"fog={ctrl.FogHours:F1}h snow={ctrl.SnowHours:F1}h storm={ctrl.Summer.StormHours + ctrl.Winter.StormHours:F1}h " +
            $"rainRateH={ctrl.Summer.RainRateH + ctrl.Winter.RainRateH:F1} snowRateH={ctrl.Summer.SnowRateH + ctrl.Winter.SnowRateH:F1} " +
            $"dryW={meanDryCtrlW:F1}h(max {ctrl.Winter.LongestDryH:F1}h) day/dark={ctrl.Summer.DaylightH + ctrl.Winter.DaylightH:F0}/{ctrl.Summer.DarkH + ctrl.Winter.DarkH:F0}h starts={FormatStarts(ctrl)} | " +
            $"Balanced: ann={bal.AnnualRainPct:F2}% S/W={bal.SummerRainPct:F2}/{bal.WinterRainPct:F2}% (sep={bal.SeparationPoints:+0.00;-0.00}) " +
            $"fog={bal.FogHours:F1}h snow={bal.SnowHours:F1}h storm={bal.Summer.StormHours + bal.Winter.StormHours:F1}h " +
            $"rainRateH={bal.Summer.RainRateH + bal.Winter.RainRateH:F1} snowRateH={bal.Summer.SnowRateH + bal.Winter.SnowRateH:F1} " +
            $"dryW={meanDryBalW:F1}h(max {bal.Winter.LongestDryH:F1}h) day/dark={bal.Summer.DaylightH + bal.Winter.DaylightH:F0}/{bal.Summer.DarkH + bal.Winter.DarkH:F0}h starts={FormatStarts(bal)}");

        static string FormatStarts(MatrixRun r)
        {
            var keys = r.Summer.Starts.Keys.Union(r.Winter.Starts.Keys).OrderBy(k => k);
            return string.Join(",", keys.Select(k =>
                $"{k}:{r.Summer.Starts.GetValueOrDefault(k)}/{r.Winter.Starts.GetValueOrDefault(k)}"));
        }
    }

    // ---- 3. Wider presets hourly farming and cold exposure ----

    [Given("the release-matrix world for wider-preset evaluation", TimeoutSeconds = 170)]
    public static async Task StartWiderPresetWorld(PickleContext ctx)
    {
        PrepareControls();
        await GenerateWorldAndStartColony(ctx, Seed, () =>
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
            foreach (int i in Enumerable.Range(0, Math.Min(sampleCount, forest.Count)))
                forestSample.Add(forest[(int)((long)i * (forest.Count - 1) / (Math.Min(sampleCount, forest.Count) - 1))].Tile);

            return tempSites["temperate coast"];
        });
    }

    [Then("I evaluate Gentle, Balanced, Realistic and Extreme hourly crop growth and cold exposure across temperate forests and named sites", TimeoutSeconds = 180)]
    public static void EvaluateWiderPresets(PickleContext ctx)
    {
        var trialPresets = new (string Name, float Intensity, float Min, float Max)[]
        {
            ("Gentle", WeatherTuning.Gentle.SwingIntensity, WeatherTuning.Gentle.MinimumSwingFactor, WeatherTuning.Gentle.MaximumSwingFactor),
            ("Balanced", WeatherTuning.Balanced.SwingIntensity, WeatherTuning.Balanced.MinimumSwingFactor, WeatherTuning.Balanced.MaximumSwingFactor),
            ("Realistic", WeatherTuning.Realistic.SwingIntensity, WeatherTuning.Realistic.MinimumSwingFactor, WeatherTuning.Realistic.MaximumSwingFactor),
            ("Extreme", WeatherTuning.Extreme.SwingIntensity, WeatherTuning.Extreme.MinimumSwingFactor, WeatherTuning.Extreme.MaximumSwingFactor),
        };

        PlanetTile[] allForestTiles = [.. forestSample.Append(tempSites["temperate coast"]).Append(tempSites["temperate interior"]).Append(tempSites["frost margin"]).Distinct()];
        ThingDef[] crops = [ThingDef.Named("Plant_Rice"), ThingDef.Named("Plant_Potato"), ThingDef.Named("Plant_Corn")];

        foreach (var preset in trialPresets)
        {
            for (int year = FirstStudyYear; year <= FirstStudyYear + 1; year++)
            {
                List<float> growthDeltas = [];
                List<float> sowDeltas = [];
                int warmColdRiskInc = 0;

                foreach (PlanetTile tile in allForestTiles)
                {
                    HourlyMetrics ctrl = MeasureHourly(tile, year, 1.0f, 1.0f, 1.0f, crops);
                    HourlyMetrics test = MeasureHourly(tile, year, preset.Intensity, preset.Min, preset.Max, crops);
                    for (int m = 0; m < 12; m++)
                    {
                        if (test.WarmColdRisk[m] > ctrl.WarmColdRisk[m])
                            warmColdRiskInc++;
                    }
                    for (int c = 0; c < crops.Length; c++)
                    {
                        growthDeltas.Add((float)(test.Growth[c] / ctrl.Growth[c] - 1.0) * 100f);
                        sowDeltas.Add((test.SowHours[c] / (float)ctrl.SowHours[c] - 1f) * 100f);
                    }
                }

                Log.Message($"[Local Weather presets] {preset.Name} (intensity={preset.Intensity:F2}, bounds={preset.Min:F2}-{preset.Max:F2}) " +
                            $"year {year} on {allForestTiles.Length} temperate forests: " +
                            $"growth {growthDeltas.Min():F2}%..{growthDeltas.Max():F2}%, " +
                            $"sowable {sowDeltas.Min():F2}%..{sowDeltas.Max():F2}%, " +
                            $"warm-month<-10C increases={warmColdRiskInc}");
            }

            foreach (var (name, tile) in tempSites)
            {
                HourlyMetrics s = MeasureHourly(tile, FirstStudyYear, preset.Intensity, preset.Min, preset.Max, crops);
                TileClimateReader.TryGetTileClimate(tile, out TileClimate climate);
                float factor = TemperatureTendency.DailySwingFactor(climate.Continentality, climate.AridityRatio,
                    preset.Intensity, preset.Min, preset.Max);
                Log.Message($"[Local Weather presets] site {name} ({tile.tileId}) {preset.Name} factor={factor:F3}: " +
                            $"low={s.Low:F1}C high={s.High:F1}C below0={s.BelowZero}h (warm={s.WarmBelowZero}h) " +
                            $"below-10={s.ColdRisk}h (warm={s.WarmColdRisk.Sum()}h) hot>36={s.HotExposure}h");
            }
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

    private static HourlyMetrics MeasureHourly(PlanetTile tile, int year, float intensity, float minFactor, float maxFactor, ThingDef[] crops)
    {
        TileClimateReader.TryGetTileClimate(tile, out TileClimate climate);
        float factor = TemperatureTendency.DailySwingFactor(climate.Continentality, climate.AridityRatio, intensity, minFactor, maxFactor);
        float longitude = Find.WorldGrid.LongLatOf(tile).x;
        float[] months = [.. Enumerable.Range(0, 12).Select(m => GenTemperature.AverageTemperatureAtTileForTwelfth(tile, (Twelfth)m))];
        HourlyMetrics m = new();
        int start = (year - GenDate.DefaultStartingYear) * GenDate.TicksPerYear - (int)GenDate.LocalTicksOffsetFromLongitude(longitude);
        for (int hour = 0; hour < HoursPerYear; hour++)
        {
            int tick = start + hour * Hour;
            float seasonal = GenTemperature.GetTemperatureFromSeasonAtTile(tick, tile);
            float sun = UnpatchedOffset(tick, tile);
            float temperature = seasonal + sun * factor;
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

        Map map = Find.CurrentMap;
        map.weatherManager.TransitionTo(WeatherDef.Named("Rain"));
        map.weatherManager.curWeatherAge = 4000;
        bool origIrr = (bool)rainIrrField!.GetValue(dbhSettings)!;
        try
        {
            foreach (bool irr in new[] { false, true })
            {
                rainIrrField.SetValue(dbhSettings, irr);
                for (int i = 0; i < 1200; i++)
                    Find.TickManager.DoSingleTick();
                ctx.Assert(LocalWeatherAPI.TryGetConditions(map, out Conditions cond) && cond.RainRate > 0f,
                    $"Expected positive RainRate during Rain with DBH RainIrrigation={irr}.");
            }
            Log.Message("[Local Weather compat] DBH RainIrrigation off/on passed cleanly.");
        }
        finally
        {
            rainIrrField.SetValue(dbhSettings, origIrr);
        }
    }

    [Then("custom biomes render cleanly and custom weather definitions stay untouched", TimeoutSeconds = 60)]
    public static void VerifyCustomBiomeAndWeatherPack(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        List<WeatherDef> customWeathers = DefDatabase<WeatherDef>.AllDefsListForReading
            .Where(w =>
            {
                string? pkg = w.modContentPack?.PackageIdPlayerFacing;
                return !string.IsNullOrEmpty(pkg) &&
                       !pkg.Equals("ludeon.rimworld", StringComparison.OrdinalIgnoreCase) &&
                       !pkg.StartsWith("ludeon.rimworld.", StringComparison.OrdinalIgnoreCase);
            })
            .ToList();
        ctx.Require(customWeathers.Count > 0, "Expected at least one custom WeatherDef from Alpha Biomes / Weather Reimagined.");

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
        Log.Message($"[Local Weather compat] checked {abTilesChecked} Alpha Biomes tiles and {customWeathers.Count} custom WeatherDefs.");
    }

    [When("I disable Local Weather daily temperatures and verify the other temperature mod", TimeoutSeconds = 60)]
    public static void VerifyOtherTemperatureMod(PickleContext ctx)
    {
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
        }
        finally
        {
            Settings.ApplyPreset(WeatherPreset.Balanced);
        }
    }

    // ---- Shared world/colony helpers ----

    private static async Task GenerateWorldAndStartColony(PickleContext ctx, string seed, Func<PlanetTile> pickTile)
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

    private static bool IsSummer(PlanetTile tile) =>
        WeatherOdds.TryGetSummerPhase(tile, GenTicks.TicksAbs, out float phase) && phase >= 0f;

    private static void CloseDry(MatrixSeason s, double hours)
    {
        s.DrySpells++;
        s.TotalDryH += hours;
        if (hours > s.LongestDryH)
            s.LongestDryH = hours;
    }

    private static void Increment<TKey>(Dictionary<TKey, int> map, TKey key, int delta) where TKey : notnull =>
        map[key] = map.TryGetValue(key, out int cur) ? cur + delta : delta;

    private static void Increment<TKey>(Dictionary<TKey, double> map, TKey key, double delta) where TKey : notnull =>
        map[key] = map.TryGetValue(key, out double cur) ? cur + delta : delta;
}
