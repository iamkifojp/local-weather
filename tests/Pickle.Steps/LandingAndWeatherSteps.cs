using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using Planetsmith;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;
using Verse.Profile;

namespace PlanetsmithLocalWeather.Tests;

[PickleSteps]
public static partial class LandingAndWeatherSteps
{
    private const string Seed = "local-weather-parity-beta";
    private const int MapSize = 75;
    private const float TropicalRainfallDiffLimit = 150f;
    private const int StepTicks = 250; // 0.1 game hour
    private const double HoursPerStep = StepTicks / (double)GenDate.TicksPerHour;

    private static readonly FieldInfo drawHeightField = AccessTools.DeclaredField(typeof(WITab_Terrain), "lastDrawnHeight");
    private static readonly FieldInfo fireDangerField = AccessTools.DeclaredField(typeof(FireWatcher), "fireDanger");
    private static readonly FieldInfo curWeatherDurationField = AccessTools.DeclaredField(typeof(WeatherDecider), "curWeatherDuration");
    private static readonly FieldInfo rainAllowedAgainField = AccessTools.DeclaredField(typeof(WeatherDecider), "ticksWhenRainAllowedAgain");
    private static readonly MethodInfo chooseNextWeatherMethod = AccessTools.DeclaredMethod(typeof(WeatherDecider), "ChooseNextWeather");

    private static PlanetTile siteMonsoon = PlanetTile.Invalid;
    private static PlanetTile siteControl = PlanetTile.Invalid;
    private static PlanetTile coastalFogTile = PlanetTile.Invalid;
    private static PlanetTile desertCoastTile = PlanetTile.Invalid;
    private static PlanetTile freezingMonsoonTile = PlanetTile.Invalid;
    private static float? savedUiScale;
    private static bool? inspectedMonsoon;

    private static LocalWeatherSettings Settings => LocalWeatherMod.Settings;

    private sealed class SeasonStats
    {
        internal readonly Dictionary<string, int> Starts = new(StringComparer.Ordinal);
        internal readonly Dictionary<string, double> Hours = new(StringComparer.Ordinal);
        internal double TotalHours;
        internal double RainHours;
        internal double RainRateHours;
        internal double SnowRateHours;
        internal double StormHours;
        internal double LongestDryHours;
        internal double TotalDryHours;
        internal int DrySpellCount;
    }

    private sealed class WeatherRunSummary
    {
        internal readonly SeasonStats Summer = new();
        internal readonly SeasonStats Winter = new();

        internal double AnnualHours => Summer.TotalHours + Winter.TotalHours;
        internal double AnnualRainPct => AnnualHours > 0 ? 100.0 * (Summer.RainHours + Winter.RainHours) / AnnualHours : 0.0;
        internal double SummerRainPct => Summer.TotalHours > 0 ? 100.0 * Summer.RainHours / Summer.TotalHours : 0.0;
        internal double WinterRainPct => Winter.TotalHours > 0 ? 100.0 * Winter.RainHours / Winter.TotalHours : 0.0;
        internal double SeparationPoints => SummerRainPct - WinterRainPct;
    }

    [Given("a world and colony with matched tropical sites, a foggy coast, a dry coast and a freezing monsoon site", TimeoutSeconds = 170)]
    public static Task StartWorldAndColony(PickleContext ctx) => StartFixtureWorld(ctx, beforeLanding: false);

    private static async Task StartFixtureWorld(PickleContext ctx, bool beforeLanding, bool ambient = false, float coverage = 0.3f)
    {
        savedUiScale = Prefs.UIScale;
        inspectedMonsoon = null;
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
                Find.GameInitData.ResetWorldRelatedMapInitData();
                Current.Game.storyteller = new Storyteller(StorytellerDefOf.Cassandra, DifficultyDefOf.Easy);
                if (ambient)
                    Find.Storyteller.difficulty.AnomalyPlaystyleDef = AnomalyPlaystyleDefOf.AmbientHorror;
                PlanetsmithWorldParameters.Pending = new PlanetsmithWorldSettings();
                Current.Game.World = WorldGenerator.GenerateWorld(coverage, Seed, OverallRainfall.Normal,
                    OverallTemperature.Normal, OverallPopulation.Normal, LandmarkDensity.Normal);

                SelectFixtureTiles(ctx);
                if (beforeLanding)
                    Find.WindowStack.Add(new Page_SelectStartingSite());
                else
                    StartFixtureColony();
            }
            finally
            {
                Rand.PopState();
                PlanetsmithWorldParameters.Pending = previousSettings;
            }
        }, "GeneratingMap", false, GameAndMapInitExceptionHandlers.ErrorWhileGeneratingMap);

        await ctx.WaitUntil(() => Current.Game != null && !ReferenceEquals(Current.Game, previous) &&
            !LongEventHandler.AnyEventNowOrWaiting, 120f);
        if (beforeLanding)
        {
            await ctx.WaitUntil(() => WorldRendererUtility.WorldSelected && Find.WorldInterface.everReset &&
                Find.WindowStack.IsOpen<Page_SelectStartingSite>(), 30f);
            ctx.Require(Current.ProgramState == ProgramState.Entry && Find.CurrentMap == null,
                "The landing check must run on the starting-site page before a colony exists.");
        }
        else
        {
            await WaitForFixtureColony(ctx);
        }

        foreach (PlanetTile tile in new[] { siteMonsoon, siteControl, coastalFogTile, desertCoastTile, freezingMonsoonTile })
            ctx.Require(tile.Valid, $"Missing required Task 06 fixture tile on {Seed}.");
    }

    private static void StartFixtureColony()
    {
        Find.GameInitData.startingTile = siteControl;
        Find.GameInitData.mapSize = MapSize;
        Find.Scenario.PostIdeoChosen();
        PageUtility.InitGameStart();
    }

    private static async Task WaitForFixtureColony(PickleContext ctx)
    {
        await ctx.WaitUntil(() => Current.ProgramState == ProgramState.Playing &&
            !LongEventHandler.AnyEventNowOrWaiting && Find.CurrentMap != null, 120f);
        await ctx.WaitTicks(2);
    }

    private static void SelectFixtureTiles(PickleContext ctx)
    {
        PlanetLayer surface = Find.WorldGrid.Surface;
        List<(PlanetTile Tile, Tile Data, TileClimate Climate)> rainCandidates = [];
        List<(PlanetTile Tile, TileClimate Climate)> fogCandidates = [];
        List<(PlanetTile Tile, TileClimate Climate)> desertCoastCandidates = [];
        List<(PlanetTile Tile, TileClimate Climate)> freezingCandidates = [];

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

            if (settleable && data.PrimaryBiome == BiomeDefOf.TropicalRainforest && allowsRain &&
                climate.Has(ClimateFields.MonsoonShare | ClimateFields.SeasonalTemperatures | ClimateFields.CoastalAnomaly) &&
                climate.WinterMinimumCelsius >= 8f && climate.CoastalAnomaly >= 0f && !allowsFogWithBoost(climate, allowsFog))
            {
                rainCandidates.Add((tile, data, climate));
            }

            if (settleable && allowsFog && climate.Has(ClimateFields.CoastalAnomaly | ClimateFields.CoastalInfluence) &&
                climate.CoastalAnomaly <= -0.4f)
            {
                fogCandidates.Add((tile, climate));
            }

            if (!allowsFog && climate.Has(ClimateFields.CoastalAnomaly | ClimateFields.CoastalInfluence) &&
                climate.CoastalAnomaly <= -0.4f)
            {
                desertCoastCandidates.Add((tile, climate));
            }

            if (allowsRain && climate.Has(ClimateFields.MonsoonShare | ClimateFields.AnnualTemperature))
            {
                float amp = Math.Abs(GenTemperature.SeasonalShiftAmplitudeAt(tile));
                if (amp >= WeatherTendency.MinimumSeasonalAmplitude &&
                    climate.MonsoonShare >= 0.45f &&
                    climate.AnnualMeanCelsius - amp <= 0f &&
                    climate.AnnualMeanCelsius + amp > 5f)
                {
                    freezingCandidates.Add((tile, climate));
                }
            }
        }

        // Match high-monsoon and near-zero-monsoon TropicalRainforest sites with minimal rainfall difference.
        var highMonsoon = rainCandidates.Where(c => c.Climate.MonsoonShare >= 0.60f).ToList();
        var lowMonsoon = rainCandidates.Where(c => c.Climate.MonsoonShare <= 0.05f).ToList();
        float bestRainDiff = float.MaxValue;
        float bestScore = float.MinValue;
        foreach (var high in highMonsoon)
        {
            foreach (var low in lowMonsoon)
            {
                float diff = Math.Abs(high.Climate.AnnualRainfallMm - low.Climate.AnnualRainfallMm);
                float score = high.Climate.MonsoonShare * 1000f - diff;
                if (diff < bestRainDiff - 1f || (Math.Abs(diff - bestRainDiff) <= 1f && score > bestScore))
                {
                    bestRainDiff = diff;
                    bestScore = score;
                    siteMonsoon = high.Tile;
                    siteControl = low.Tile;
                }
            }
        }

        ctx.Require(siteMonsoon.Valid && siteControl.Valid && bestRainDiff <= TropicalRainfallDiffLimit,
            $"Could not find matched TropicalRainforest sites within {TropicalRainfallDiffLimit} mm (best diff {bestRainDiff:F1}).");

        coastalFogTile = fogCandidates
            .OrderByDescending(c => -c.Climate.CoastalAnomaly)
            .ThenBy(c => c.Climate.MonsoonShare)
            .Select(c => c.Tile)
            .FirstOrDefault();
        desertCoastTile = desertCoastCandidates
            .OrderByDescending(c => -c.Climate.CoastalAnomaly)
            .Select(c => c.Tile)
            .FirstOrDefault();
        freezingMonsoonTile = freezingCandidates
            .OrderByDescending(c => c.Climate.MonsoonShare)
            .Select(c => c.Tile)
            .FirstOrDefault();

        smallerSwingTile = FindSwingFixture(smaller: true);
        neutralTile = FindSwingFixture(smaller: false);
        LogTile("smallerSwing", smallerSwingTile);
        LogTile("neutral", neutralTile);
        LogTile("siteMonsoon", siteMonsoon);
        LogTile("siteControl", siteControl);
        LogTile("coastalFog", coastalFogTile);
        LogTile("desertCoast", desertCoastTile);
        LogTile("freezingMonsoon", freezingMonsoonTile);

        static bool allowsFogWithBoost(TileClimate climate, bool allowsFog) =>
            allowsFog && climate.CoastalAnomaly < -0.1f && climate.CoastalInfluence > 0f;
    }

    private static void LogTile(string label, PlanetTile tile)
    {
        if (!tile.Valid)
            return;
        Tile data = tile.Tile;
        TileClimateReader.TryGetTileClimate(tile, out TileClimate climate);
        var loc = Find.WorldGrid.LongLatOf(tile);
        Log.Message($"[Local Weather test] {label}: tile {tile.tileId} ({loc.x:F2}°, {loc.y:F2}°) " +
                    $"{data.PrimaryBiome?.defName} rain={climate.AnnualRainfallMm:F0}mm mean={climate.AnnualMeanCelsius:F1}°C " +
                    $"share={climate.MonsoonShare:P1} coast={climate.CoastalAnomaly:F2}");
    }

    [Then("the landing traits match each site climate and settings")]
    public static void CheckLandingTraits(PickleContext ctx)
    {
        ResetSettings();
        try
        {
            ctx.Assert(TileWeatherReadout.TryFormat(siteMonsoon, siteMonsoon.Tile, out string monsoonValue, out string monsoonTip),
                "Expected landing traits on the high-monsoon tropical site.");
            ctx.Assert(monsoonValue.StartsWith("LocalWeather_TerrainLine".Translate("LocalWeather_TraitStrongSeasonal".Translate())) &&
                       monsoonTip.StartsWith("LocalWeather_TraitStrongSeasonalTip".Translate()) && monsoonTip.Contains("Typical time raining"),
                $"Unexpected monsoon landing traits: '{monsoonValue}' / '{monsoonTip}'.");

            CheckSwingSummary(siteControl, "LocalWeather_TraitLargerSwing");
            CheckSwingSummary(smallerSwingTile, "LocalWeather_TraitSmallerSwing");
            CheckSwingSummary(neutralTile, "LocalWeather_TraitNeutral");

            Settings.SetTuning(WeatherTuning.Balanced with { SwingIntensity = 0.01f });
            CheckSwingSummary(siteControl, "LocalWeather_TraitNeutral");
            Settings.ApplyPreset(WeatherPreset.Balanced);
            CheckSwingSummary(siteControl, "LocalWeather_TraitLargerSwing");

            void CheckSwingSummary(PlanetTile tile, string key)
            {
                ctx.Require(TileWeatherReadout.TryEvaluate(tile, tile.Tile, out var preview) && !preview.HasAny,
                    $"Expected no rain or fog trait on {tile}.");
                bool hasRow = TileWeatherReadout.TryFormatSwing(tile, tile.Tile, out _, out string rowTip);
                ctx.Assert(hasRow == (key != "LocalWeather_TraitNeutral") &&
                    TileWeatherReadout.TryFormat(tile, tile.Tile, out string line, out string tip) &&
                    line.StartsWith("LocalWeather_TerrainLine".Translate(key.Translate()).ToString().TrimEnd('.')) && tip.StartsWith(rowTip),
                    $"Expected {key} and matching tooltip on {tile}.");
                ctx.Assert(!TileWeatherReadout.TryFormat(tile, tile.Tile, out _, out _, rainFogOnly: true),
                    $"Fallback should omit the weather row on {tile}.");
            }

            ctx.Assert(!TileWeatherReadout.TryFormat(PlanetTile.Invalid, siteControl.Tile, out _, out _),
                "The preview must stay hidden when tile climate is unavailable.");

            ctx.Assert(TileWeatherReadout.TryFormat(coastalFogTile, coastalFogTile.Tile, out string fogValue, out string fogTip),
                "Expected landing traits on the foggy coast.");
            ctx.Assert(fogValue.Contains("LocalWeather_TraitCoastalFog".Translate()),
                $"Expected coastal fog text on foggy coast, got '{fogValue}' ({fogTip}).");

            ctx.Assert(!TileWeatherReadout.TryEvaluate(desertCoastTile, desertCoastTile.Tile, out TileWeatherPreview desertPreview) ||
                       desertPreview.Fog == FogPreviewKind.None,
                $"Fog-ineligible desert coast must not promise coastal fog. {desertPreview}");

            ctx.Assert(TileWeatherReadout.TryFormat(freezingMonsoonTile, freezingMonsoonTile.Tile, out string freezeValue, out string freezeTip),
                "Expected wet-summer trait on freezing monsoon site.");
            ctx.Assert(!freezeValue.Contains("drier winters", StringComparison.OrdinalIgnoreCase) &&
                       !freezeTip.Contains("dry spells", StringComparison.OrdinalIgnoreCase) &&
                       freezeTip.Contains("Winters freeze", StringComparison.OrdinalIgnoreCase),
                $"Freezing-winter monsoon site must omit dry-winter wording: '{freezeValue}' / '{freezeTip}'.");

            // Independent feature toggles must immediately update the landing preview.
            Settings.SeasonalRain = false;
            ctx.Assert(TileWeatherReadout.TryFormat(siteMonsoon, siteMonsoon.Tile, out string rainOff, out _) &&
                rainOff.StartsWith("LocalWeather_TerrainLine".Translate("LocalWeather_TraitSmallerSwing".Translate())),
                "Disabling seasonal rain should reveal the smaller temperature swing at the monsoon site.");
            ctx.Assert(TileWeatherReadout.TryFormat(coastalFogTile, coastalFogTile.Tile, out string fogOnlyValue, out _),
                "Disabling seasonal rain must keep coastal fog traits.");
            ctx.Assert(fogOnlyValue.StartsWith("LocalWeather_TerrainLine".Translate("LocalWeather_TraitCoastalFog".Translate())),
                $"Expected fog-only text when rain is off, got '{fogOnlyValue}'.");

            Settings.SeasonalRain = true;
            Settings.CoastalFog = false;
            ctx.Assert(!TileWeatherReadout.TryEvaluate(coastalFogTile, coastalFogTile.Tile, out TileWeatherPreview coastNoFog) ||
                       coastNoFog.Fog == FogPreviewKind.None,
                "Disabling coastal fog must remove fog traits from the landing preview.");

            ResetSettings();

            // Verify ShowWeatherPreview setting persists through Mod.WriteSettings / ReadModSettings.
            Mod mod = LoadedModManager.ModHandles.Single(m => m is LocalWeatherMod);
            Settings.ShowWeatherPreview = false;
            mod.WriteSettings();
            LocalWeatherSettings read = LoadedModManager.ReadModSettings<LocalWeatherSettings>(mod.Content.FolderName, mod.GetType().Name);
            ctx.Assert(!read.ShowWeatherPreview, "ShowWeatherPreview=false should survive saving.");
            ResetSettings();
            mod.WriteSettings();
            read = LoadedModManager.ReadModSettings<LocalWeatherSettings>(mod.Content.FolderName, mod.GetType().Name);
            ctx.Assert(read.ShowWeatherPreview, "ShowWeatherPreview=true should be restored.");
        }
        finally
        {
            ResetSettings();
        }
    }

    [When("I inspect the matched monsoon site on the world map at {int}% UI scale", TimeoutSeconds = 30)]
    public static Task InspectMonsoonAtScale(PickleContext ctx, int scalePercent)
    {
        inspectedMonsoon = true;
        return OpenWorldTerrainTab(ctx, siteMonsoon, scalePercent / 100f);
    }

    [When("I inspect the matched low-monsoon site on the world map at {int}% UI scale", TimeoutSeconds = 30)]
    public static Task InspectControlAtScale(PickleContext ctx, int scalePercent)
    {
        inspectedMonsoon = false;
        return OpenWorldTerrainTab(ctx, siteControl, scalePercent / 100f);
    }

    private static async Task OpenWorldTerrainTab(PickleContext ctx, PlanetTile tile, float uiScale)
    {
        foreach (Dialog_NodeTree dialog in Find.WindowStack.Windows.OfType<Dialog_NodeTree>().ToList())
            dialog.Close(doCloseSound: false);

        CameraJumper.TryShowWorld();
        await ctx.WaitUntil(() => WorldRendererUtility.WorldSelected && Find.WorldInterface.everReset, 10f);
        if (Current.ProgramState == ProgramState.Playing)
            Find.MainTabsRoot.EscapeCurrentTab(playSound: false);
        Prefs.UIScale = uiScale;
        Find.WorldSelector.ClearSelection();
        Find.WorldSelector.SelectedLayer = tile.Layer;
        Find.WorldSelector.SelectedTile = tile;
        Find.WorldInterface.inspectPane.OpenTabType = typeof(WITab_Terrain);
        Find.WorldCameraDriver.JumpTo(tile);
        await ctx.WaitUntil(() => Find.WindowStack.IsOpen<WorldInspectPane>(), 10f);
        await ctx.WaitFrames(4);
    }

    [Then("the Terrain tab shows the landing traits cleanly", TimeoutSeconds = 30)]
    public static async Task CheckTerrainTabShowsTraits(PickleContext ctx)
    {
        bool originalDevMode = Prefs.DevMode;
        bool originalTemperature = Settings.DailyTemperature;
        Prefs.DevMode = false;
        // The day–night row has its own checks. This one measures the rain and fog row.
        Settings.DailyTemperature = false;
        try
        {
            WorldInspectPane pane = Find.WorldInterface.inspectPane;
            if (pane.OpenTabType != typeof(WITab_Terrain))
                pane.OpenTabType = typeof(WITab_Terrain);

            WITab_Terrain? terrainTab = pane.CurTabs?.OfType<WITab_Terrain>().FirstOrDefault();
            ctx.Require(terrainTab != null,
                $"Expected WITab_Terrain on the world inspect pane. WorldSelected={WorldRendererUtility.WorldSelected}, " +
                $"everReset={Find.WorldInterface.everReset}, NumSelectedObjects={Find.WorldSelector.NumSelectedObjects}, " +
                $"SelectedTile={Find.WorldSelector.SelectedTile}, OpenTabType={pane.OpenTabType}, " +
                $"CurTabs={pane.CurTabs?.Count() ?? -1}.");

            Settings.ShowWeatherPreview = false;
            drawHeightField.SetValue(terrainTab!, 0f);
            await ctx.WaitUntil(() => (float)drawHeightField.GetValue(terrainTab!)! > 0f, 5f);
            float heightOff = (float)drawHeightField.GetValue(terrainTab!)!;

            Settings.ShowWeatherPreview = true;
            drawHeightField.SetValue(terrainTab!, 0f);
            await ctx.WaitUntil(() => (float)drawHeightField.GetValue(terrainTab!)! > 0f, 5f);
            float heightOn = (float)drawHeightField.GetValue(terrainTab!)!;

            ctx.Assert(float.IsFinite(heightOn) && heightOn > 0f, $"Terrain tab height should be positive, got {heightOn}.");
            ctx.Assert(heightOn > heightOff + 10f,
                $"Expected a weather line to extend WITab_Terrain at UIScale {Prefs.UIScale:F2} ({heightOff} -> {heightOn}).");

            if (ModsConfig.IsActive("BlackPhoenix.locationmatters"))
            {
                PlanetTile selected = Find.WorldSelector.SelectedTile;
                List<Gizmo> gizmos = selected.Tile.GetGizmos().ToList();
                ctx.Assert(gizmos.OfType<Command_Action>().Any(g => g.defaultLabel != null &&
                    g.defaultLabel.StartsWith("Desirability ", StringComparison.Ordinal)),
                    $"Expected Location Matters Desirability gizmo on tile {selected.tileId} alongside Local Weather Terrain tab.");
                Log.Message($"[Local Weather test] UIScale={Prefs.UIScale:F2} tile={selected.tileId} (monsoon={inspectedMonsoon}) " +
                            $"heightOff={heightOff:F1} heightOn={heightOn:F1} LocationMattersGizmo=present");
            }
            else
            {
                Log.Message($"[Local Weather test] UIScale={Prefs.UIScale:F2} tile={Find.WorldSelector.SelectedTile.tileId} " +
                            $"(monsoon={inspectedMonsoon}) heightOff={heightOff:F1} heightOn={heightOn:F1}");
            }
        }
        finally
        {
            Prefs.DevMode = originalDevMode;
            Settings.DailyTemperature = originalTemperature;
            Settings.ShowWeatherPreview = true;
        }
    }

    [When("I return from the world map to the colony", TimeoutSeconds = 60)]
    public static async Task ReturnToColonyAndSettleComparisonMaps(PickleContext ctx)
    {
        if (savedUiScale is { } scale)
            Prefs.UIScale = scale;

        SettleUtility.AddNewHome(siteMonsoon, Faction.OfPlayer);
        Map monsoonMap = GetOrGenerateMapUtility.GetOrGenerateMap(siteMonsoon, new IntVec3(MapSize, 1, MapSize), null);
        SettleUtility.AddNewHome(coastalFogTile, Faction.OfPlayer);
        GetOrGenerateMapUtility.GetOrGenerateMap(coastalFogTile, new IntVec3(MapSize, 1, MapSize), null);

        CameraJumper.TryHideWorld();
        Current.Game.CurrentMap = monsoonMap;
        Find.CameraDriver.JumpToCurrentMapLoc(monsoonMap.Center);
        await ctx.WaitFrames(6);
    }

    [Then("the live weather readout reflects season, fog, settings and bypasses", TimeoutSeconds = 30)]
    public static async Task CheckLiveWeatherReadout(PickleContext ctx)
    {
        ctx.Assert(LiveWeatherReadoutPatch.IsActive, "Expected LiveWeatherReadoutPatch to be active.");

        Map monsoonMap = Find.Maps.Single(m => m.Tile == siteMonsoon);
        Map controlMap = Find.Maps.Single(m => m.Tile == siteControl);
        Map coastMap = Find.Maps.Single(m => m.Tile == coastalFogTile);
        int start = Find.TickManager.TicksGame;
        bool originalDevMode = Prefs.DevMode;
        bool originalDiagnostics = Settings.Diagnostics;
        object originalFire = fireDangerField.GetValue(monsoonMap.fireWatcher)!;
        GameCondition? drought = null;

        try
        {
            Prefs.DevMode = false;

            // Warmest month on monsoon site: wet season note.
            GoToMonth(start, Enumerable.Range(0, 12).MaxBy(m => MonthMean(monsoonMap, m)));
            string? wetTip = LiveWeatherReadout.BuildTooltip(monsoonMap);
            ctx.Assert(wetTip != null && wetTip.Contains("LocalWeather_LiveRainWetter".Translate()),
                $"Expected wet-season note on monsoon map, got '{wetTip}'.");

            // Coldest month on monsoon site: dry season note.
            GoToMonth(start, Enumerable.Range(0, 12).MinBy(m => MonthMean(monsoonMap, m)));
            string? dryTip = LiveWeatherReadout.BuildTooltip(monsoonMap);
            ctx.Assert(dryTip != null && dryTip.Contains("LocalWeather_LiveRainDrier".Translate()),
                $"Expected dry-season note on monsoon map, got '{dryTip}'.");

            // Large fire bypasses seasonal rain: non-dev readout goes quiet; dev readout explains LargeFire.
            fireDangerField.SetValue(monsoonMap.fireWatcher, 91f);
            ctx.Assert(LiveWeatherReadout.BuildTooltip(monsoonMap) == null,
                "Player live readout must go quiet when a large fire bypasses seasonal rain.");
            Prefs.DevMode = true;
            ctx.Assert(LiveWeatherReadout.BuildTooltip(monsoonMap) == null,
                "Developer Mode alone should leave Local Weather diagnostics hidden.");
            Settings.Diagnostics = true;
            string? fireDevTip = LiveWeatherReadout.BuildTooltip(monsoonMap);
            ctx.Assert(fireDevTip != null && fireDevTip.Contains("LargeFire", StringComparison.Ordinal),
                $"Expected LargeFire reason in dev live readout, got '{fireDevTip}'.");
            Prefs.DevMode = false;
            fireDangerField.SetValue(monsoonMap.fireWatcher, originalFire);

            // Control map stays quiet in normal mode, shows neutral diagnostics in dev mode.
            ctx.Assert(LiveWeatherReadout.BuildTooltip(controlMap) == null,
                "Low-monsoon control map must not show a player live readout.");
            Prefs.DevMode = true;
            string? controlDevTip = LiveWeatherReadout.BuildTooltip(controlMap);
            ctx.Assert(controlDevTip != null && controlDevTip.Contains("NoLocalEffect", StringComparison.Ordinal),
                $"Expected NoLocalEffect in dev live readout on control map, got '{controlDevTip}'.");
            Prefs.DevMode = false;

            // Coastal fog map shows fog note, and hides it under drought bypass.
            string? coastTip = LiveWeatherReadout.BuildTooltip(coastMap);
            ctx.Assert(coastTip != null && coastTip.Contains("LocalWeather_LiveFog".Translate()),
                $"Expected coastal fog live note on coast map, got '{coastTip}'.");

            GameConditionDef droughtDef = DefDatabase<GameConditionDef>.GetNamedSilentFail("Drought") ??
                new GameConditionDef { defName = "LocalWeatherTest_Drought", label = "test drought", preventRain = true, displayOnUI = false };
            drought = new GameCondition_Drought { def = droughtDef, Permanent = true };
            coastMap.gameConditionManager.RegisterCondition(drought);
            string? coastDroughtTip = LiveWeatherReadout.BuildTooltip(coastMap);
            ctx.Assert(coastDroughtTip == null || !coastDroughtTip.Contains("LocalWeather_LiveFog".Translate()),
                $"Drought bypass must omit coastal fog live note in player mode, got '{coastDroughtTip}'.");
            Prefs.DevMode = true;
            string? coastDroughtDevTip = LiveWeatherReadout.BuildTooltip(coastMap);
            ctx.Assert(coastDroughtDevTip != null && coastDroughtDevTip.Contains("Drought", StringComparison.Ordinal),
                $"Expected Drought reason in dev live readout, got '{coastDroughtDevTip}'.");
            Prefs.DevMode = false;

            // ShowWeatherPreview = false hides player readout cleanly.
            GoToMonth(start, Enumerable.Range(0, 12).MaxBy(m => MonthMean(monsoonMap, m)));
            Settings.ShowWeatherPreview = false;
            ctx.Assert(LiveWeatherReadout.BuildTooltip(monsoonMap) == null,
                "Disabling ShowWeatherPreview must hide the player live readout.");
            Settings.ShowWeatherPreview = true;
            await ctx.WaitFrames(4);
        }
        finally
        {
            Prefs.DevMode = originalDevMode;
            Settings.Diagnostics = originalDiagnostics;
            fireDangerField.SetValue(monsoonMap.fireWatcher, originalFire);
            if (drought != null && coastMap.gameConditionManager.ActiveConditions.Contains(drought))
                coastMap.gameConditionManager.OnConditionEnd(drought);
            ResetSettings();
            SetTicks(start);
        }
    }

    [Then("matched tropical sites show seasonal rain separation and dry-spell contrast over 1-year and 10-year runs", TimeoutSeconds = 60)]
    public static void CheckMatchedTropicalWeather(PickleContext ctx)
    {
        Map monsoonMap = Find.Maps.Single(m => m.Tile == siteMonsoon);
        Map controlMap = Find.Maps.Single(m => m.Tile == siteControl);

        // 1-year (60-day) smoke comparison + 10-year (600-day) balance comparison.
        WeatherRunSummary monsoonControl1Y = SimulateMap(monsoonMap, days: 60, featuresEnabled: false, seed: 5122);
        WeatherRunSummary monsoonBalanced1Y = SimulateMap(monsoonMap, days: 60, featuresEnabled: true, seed: 5122);
        WeatherRunSummary controlControl1Y = SimulateMap(controlMap, days: 60, featuresEnabled: false, seed: 5122);
        WeatherRunSummary controlBalanced1Y = SimulateMap(controlMap, days: 60, featuresEnabled: true, seed: 5122);

        WeatherRunSummary monsoonControl10Y = SimulateMap(monsoonMap, days: 600, featuresEnabled: false, seed: 5122);
        WeatherRunSummary monsoonBalanced10Y = SimulateMap(monsoonMap, days: 600, featuresEnabled: true, seed: 5122);
        WeatherRunSummary controlControl10Y = SimulateMap(controlMap, days: 600, featuresEnabled: false, seed: 5122);
        WeatherRunSummary controlBalanced10Y = SimulateMap(controlMap, days: 600, featuresEnabled: true, seed: 5122);

        LogSummary("Monsoon 1Y Control ", monsoonControl1Y);
        LogSummary("Monsoon 1Y Balanced", monsoonBalanced1Y);
        LogSummary("Control 1Y Control ", controlControl1Y);
        LogSummary("Control 1Y Balanced", controlBalanced1Y);
        LogSummary("Monsoon 10Y Control ", monsoonControl10Y);
        LogSummary("Monsoon 10Y Balanced", monsoonBalanced10Y);
        LogSummary("Control 10Y Control ", controlControl10Y);
        LogSummary("Control 10Y Balanced", controlBalanced10Y);

        ctx.Assert(monsoonBalanced10Y.SeparationPoints >= 5.0,
            $"Expected >= 5.0 pts seasonal rain separation on high-monsoon tropical site over 10Y, got {monsoonBalanced10Y.SeparationPoints:F2}.");
        double annualDrift = Math.Abs(monsoonBalanced10Y.AnnualRainPct - monsoonControl10Y.AnnualRainPct);
        ctx.Assert(annualDrift <= 2.0,
            $"Expected <= 2.0 pts annual rainy % drift on high-monsoon tropical site over 10Y, got {annualDrift:F2}.");

        double dryMeanMonsoon = monsoonBalanced10Y.Winter.DrySpellCount > 0
            ? monsoonBalanced10Y.Winter.TotalDryHours / monsoonBalanced10Y.Winter.DrySpellCount : 0.0;
        double wetMeanMonsoon = monsoonBalanced10Y.Summer.DrySpellCount > 0
            ? monsoonBalanced10Y.Summer.TotalDryHours / monsoonBalanced10Y.Summer.DrySpellCount : 0.0;
        double dryMeanControl = monsoonControl10Y.Winter.DrySpellCount > 0
            ? monsoonControl10Y.Winter.TotalDryHours / monsoonControl10Y.Winter.DrySpellCount : 0.0;

        ctx.Assert(dryMeanMonsoon > wetMeanMonsoon && dryMeanMonsoon > dryMeanControl,
            $"Expected longer mean dry spells in monsoon dry season ({dryMeanMonsoon:F1}h) than wet season ({wetMeanMonsoon:F1}h) and control ({dryMeanControl:F1}h).");

        // Low-monsoon matched control site should show minimal difference between Balanced and Control.
        double controlDiff = Math.Abs(controlBalanced10Y.AnnualRainPct - controlControl10Y.AnnualRainPct);
        double controlSep = Math.Abs(controlBalanced10Y.SeparationPoints - controlControl10Y.SeparationPoints);
        ctx.Assert(controlDiff < 1.5 && controlSep < 2.5,
            $"Expected matched low-monsoon control site to remain near baseline (annual diff {controlDiff:F2}, sep diff {controlSep:F2}).");
    }

    private static WeatherRunSummary SimulateMap(Map map, int days, bool featuresEnabled, int seed)
    {
        WeatherRunSummary summary = new();
        WeatherManager manager = map.weatherManager;
        WeatherDecider decider = map.weatherDecider;

        int savedTicks = Find.TickManager.TicksGame;
        WeatherDef savedCur = manager.curWeather;
        WeatherDef savedLast = manager.lastWeather;
        int savedAge = manager.curWeatherAge;
        int savedDuration = (int)curWeatherDurationField.GetValue(decider)!;
        object savedRainTick = rainAllowedAgainField.GetValue(decider)!;

        Settings.SeasonalRain = featuresEnabled;
        Settings.CoastalFog = featuresEnabled;

        Rand.PushState(seed);
        try
        {
            // Start 10 days in (past vanilla's 8-day early-game storm suppression) and align on a fresh weather roll.
            int simTicks = savedTicks + 10 * GenDate.TicksPerDay;
            SetTicks(simTicks);
            rainAllowedAgainField.SetValue(decider, 0);
            WeatherDef initial = (WeatherDef)chooseNextWeatherMethod.Invoke(decider, null)!;
            manager.lastWeather = initial;
            manager.curWeather = initial;
            manager.curWeatherAge = 0;
            curWeatherDurationField.SetValue(decider, initial.durationRange.RandomInRange);

            int totalSteps = days * (GenDate.TicksPerDay / StepTicks);
            bool prevSummer = IsSummer(map.Tile);
            bool inDrySpell = !IsRainWeather(manager.curWeather);
            double currentDryHours = 0.0;

            SeasonStats startSeason = prevSummer ? summary.Summer : summary.Winter;
            Increment(startSeason.Starts, manager.curWeather.defName, 1);

            for (int step = 0; step < totalSteps; step++)
            {
                simTicks += StepTicks;
                Find.TickManager.DebugSetTicksGame(simTicks);
                Find.World.tileTemperatures.WorldComponentTick();
                manager.curWeatherAge += StepTicks;

                bool summer = IsSummer(map.Tile);
                if (summer != prevSummer)
                {
                    if (inDrySpell && currentDryHours > 0.0)
                    {
                        CloseDrySpell(prevSummer ? summary.Summer : summary.Winter, currentDryHours);
                        currentDryHours = 0.0;
                    }
                    prevSummer = summer;
                }

                SeasonStats season = summer ? summary.Summer : summary.Winter;
                WeatherDef cur = manager.curWeather;
                season.TotalHours += HoursPerStep;
                Increment(season.Hours, cur.defName, HoursPerStep);

                bool isRain = IsRainWeather(cur);
                if (isRain)
                {
                    season.RainHours += HoursPerStep;
                    if (inDrySpell && currentDryHours > 0.0)
                    {
                        CloseDrySpell(season, currentDryHours);
                        currentDryHours = 0.0;
                    }
                    inDrySpell = false;
                }
                else
                {
                    inDrySpell = true;
                    currentDryHours += HoursPerStep;
                }

                season.RainRateHours += manager.RainRate * HoursPerStep;
                season.SnowRateHours += manager.SnowRate * HoursPerStep;
                if (cur.defName is "RainyThunderstorm" or "DryThunderstorm")
                    season.StormHours += HoursPerStep;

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
                    Increment(season.Starts, next.defName, 1);
                }
            }

            if (inDrySpell && currentDryHours > 0.0)
                CloseDrySpell(prevSummer ? summary.Summer : summary.Winter, currentDryHours);

            return summary;
        }
        finally
        {
            Rand.PopState();
            ResetSettings();
            manager.curWeather = savedCur;
            manager.lastWeather = savedLast;
            manager.curWeatherAge = savedAge;
            curWeatherDurationField.SetValue(decider, savedDuration);
            rainAllowedAgainField.SetValue(decider, savedRainTick);
            SetTicks(savedTicks);
        }
    }

    private static bool IsSummer(PlanetTile tile) =>
        WeatherOdds.TryGetSummerPhase(tile, GenTicks.TicksAbs, out float phase) && phase >= 0f;

    private static bool IsRainWeather(WeatherDef weather) =>
        KnownWeather.FeatureFor(weather) == WeatherFeature.SeasonalRain;

    private static void CloseDrySpell(SeasonStats season, double hours)
    {
        season.DrySpellCount++;
        season.TotalDryHours += hours;
        if (hours > season.LongestDryHours)
            season.LongestDryHours = hours;
    }

    private static void Increment<TKey>(Dictionary<TKey, int> map, TKey key, int delta) where TKey : notnull =>
        map[key] = map.TryGetValue(key, out int cur) ? cur + delta : delta;

    private static void Increment<TKey>(Dictionary<TKey, double> map, TKey key, double delta) where TKey : notnull =>
        map[key] = map.TryGetValue(key, out double cur) ? cur + delta : delta;

    private static void LogSummary(string label, WeatherRunSummary s)
    {
        double wetMeanDry = s.Summer.DrySpellCount > 0 ? s.Summer.TotalDryHours / s.Summer.DrySpellCount : 0.0;
        double dryMeanDry = s.Winter.DrySpellCount > 0 ? s.Winter.TotalDryHours / s.Winter.DrySpellCount : 0.0;
        string starts = string.Join(", ", s.Summer.Starts.Keys.Union(s.Winter.Starts.Keys)
            .OrderBy(k => k)
            .Select(k => $"{k}:{s.Summer.Starts.GetValueOrDefault(k)}/{s.Winter.Starts.GetValueOrDefault(k)}"));

        Log.Message($"[Local Weather test] {label}: annualRain={s.AnnualRainPct:F2}% " +
                    $"summerRain={s.SummerRainPct:F2}% winterRain={s.WinterRainPct:F2}% sep={s.SeparationPoints:+0.00;-0.00;0.00}pts | " +
                    $"rainRateH={s.Summer.RainRateHours:F1}/{s.Winter.RainRateHours:F1} snowRateH={s.Summer.SnowRateHours + s.Winter.SnowRateHours:F1} " +
                    $"stormH={s.Summer.StormHours:F1}/{s.Winter.StormHours:F1} | " +
                    $"drySpellMean={wetMeanDry:F1}h/{dryMeanDry:F1}h max={s.Summer.LongestDryHours:F1}h/{s.Winter.LongestDryHours:F1}h | " +
                    $"starts(S/W)=[{starts}]");
    }

    private static float MonthMean(Map map, int month) =>
        GenTemperature.AverageTemperatureAtTileForTwelfth(map.Tile, (Twelfth)month);

    private static void GoToMonth(int start, int month)
    {
        int offset = Find.TickManager.TicksAbs - Find.TickManager.TicksGame;
        int earliest = start + 10 * GenDate.TicksPerDay + offset;
        int target = month * GenDate.TicksPerTwelfth + GenDate.TicksPerTwelfth / 2;
        int wait = ((target - earliest) % GenDate.TicksPerYear + GenDate.TicksPerYear) % GenDate.TicksPerYear;
        SetTicks(earliest + wait - offset);
    }

    private static void SetTicks(int ticks)
    {
        Find.TickManager.DebugSetTicksGame(ticks);
        Find.World.tileTemperatures.ClearCaches();
    }

    private static void ResetSettings() =>
        Settings.SeasonalRain = Settings.CoastalFog = Settings.ProtectLargeFires = Settings.ProtectDroughts = Settings.ShowWeatherPreview = true;
}
