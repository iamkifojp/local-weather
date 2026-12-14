using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Planetsmith;
using Planetsmith.Generation;
using Planetsmith.Generation.Passes;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

[PickleSteps]
public static class TileClimateSteps
{
    [Then("tile climate follows the world through generation, save and reload", TimeoutSeconds = 90)]
    public static async Task CheckWorldLifecycle(PickleContext ctx)
    {
        ctx.Require(UnityData.IsInMainThread, "World fixtures must run on the game thread.");
        string path = Path.Combine(GenFilePaths.SaveDataFolderPath, $"LocalWeather-TileClimate-{Guid.NewGuid():N}.xml");
        var previousSettings = PlanetsmithWorldParameters.Pending;
        World? first = null;
        World? loaded = null;
        World? second = null;
        try
        {
            CheckUnavailable(ctx, new PlanetTile(0), "before generation");

            first = Generate("local-weather-monsoon", monsoonTuning: 1f);
            float[] strength = PlanetsmithClimateCache.MonsoonStrength!;
            int tileId = Array.IndexOf(strength, strength.Max());
            ctx.Require(strength[tileId] > 0f, "Expected the first fixture to contain a monsoon tile.");
            PlanetTile tile = new(tileId);
            TileClimate generated = CheckValues(ctx, tile);
            CheckValues(ctx, new PlanetTile(Array.IndexOf(PlanetsmithClimateCache.CoastalAnomaly!,
                PlanetsmithClimateCache.CoastalAnomaly!.Min())));
            CheckUnavailable(ctx, PlanetTile.Invalid, "for an invalid tile");
            CheckUnavailable(ctx, new PlanetTile(first.grid.Surface.TilesCount), "past the last surface tile");
            CheckUnavailable(ctx, new PlanetTile(tileId, int.MaxValue), "for an unknown layer");
            CheckPartialValues(ctx, tile);
            await CheckTerrainTab(ctx, tile);

            Scribe.saver.InitSaving(path, "world");
            ScribeMetaHeaderUtility.WriteMetaHeader();
            first.ExposeData();
            Scribe.saver.FinalizeSaving();

            float[]? previousContinentality = PlanetsmithClimateCache.Continentality;
            StartBlankGame();
            Current.ProgramState = ProgramState.MapInitializing;
            Scribe.loader.InitLoading(path);
            ScribeMetaHeaderUtility.LoadGameDataHeader(ScribeMetaHeaderUtility.ScribeHeaderMode.Map, false);
            loaded = new World();
            Current.Game.World = loaded;
            CheckUnavailable(ctx, tile, "before reading the saved world");
            loaded.ExposeData();
            // Planetsmith 2.2.1 publishes during LoadingVars. Older versions can wait until PostLoadInit.
            if (PlanetsmithClimateCache.IsValid && !ReferenceEquals(previousContinentality, PlanetsmithClimateCache.Continentality))
                CheckValues(ctx, tile);
            else
                CheckUnavailable(ctx, tile, "while the saved fields await publication");
            Scribe.loader.crossRefs.RegisterForCrossRefResolve(loaded);
            loaded.FinalizeInit(true);
            Scribe.loader.FinalizeLoading();
            Current.ProgramState = ProgramState.Entry;

            TileClimate reloaded = CheckValues(ctx, tile);
            ctx.Assert(Math.Abs(reloaded.AnnualRainfallMm - generated.AnnualRainfallMm) < 0.501f &&
                Math.Abs(reloaded.AnnualMeanCelsius - generated.AnnualMeanCelsius) < 0.051f &&
                Math.Abs(reloaded.MonsoonShare - generated.MonsoonShare) < 0.002f,
                $"Reloaded tile {tileId} changed beyond save precision. {generated} → {reloaded}");

            second = Generate("local-weather-second-world", monsoonTuning: 0f);
            ctx.Assert(second.grid.Surface.TilesCount == first.grid.Surface.TilesCount,
                "The fixture must exercise a world switch between equally sized grids.");
            TileClimate switched = CheckValues(ctx, tile);
            ctx.Assert(switched.MonsoonShare == 0f && generated.MonsoonShare > 0f,
                $"Expected tile {tileId} to use the second world's tuning. {switched}");
        }
        finally
        {
            if (Scribe.mode != LoadSaveMode.Inactive)
                Scribe.ForceStop();
            Current.ProgramState = ProgramState.Entry;
            Current.Game = null;
            Game.ClearCaches();
            first?.Dispose();
            loaded?.Dispose();
            second?.Dispose();
            PlanetsmithWorldParameters.Pending = previousSettings;
            File.Delete(path);
        }
    }

    private static void StartBlankGame()
    {
        Game.ClearCaches();
        Current.Game = new Game
        {
            InitData = new GameInitData(),
            Scenario = ScenarioDefOf.Crashlanded.scenario,
            storyteller = new Storyteller(StorytellerDefOf.Cassandra, DifficultyDefOf.Rough),
        };
        Find.Scenario.PreConfigure();
        Find.GameInitData.ResetWorldRelatedMapInitData();
    }

    private static World Generate(string seed, float monsoonTuning)
    {
        PlanetsmithWorldSettings settings = new();
        settings.tuning.monsoonStrength = monsoonTuning;
        PlanetsmithWorldParameters.Pending = settings;
        StartBlankGame();
        return Current.Game.World = WorldGenerator.GenerateWorld(0.1f, seed, OverallRainfall.Normal,
            OverallTemperature.Normal, OverallPopulation.Normal, LandmarkDensity.Normal);
    }

    private static TileClimate CheckValues(PickleContext ctx, PlanetTile tile)
    {
        bool available = TileClimateReader.TryGetTileClimate(tile, out TileClimate actual);
        ctx.Assert(Find.CurrentMap == null && available,
            $"Expected map-free climate for {tile} in {Find.World.info.seedString}.");
        int id = tile.tileId;
        Tile vanilla = tile.Tile;
        float monsoonRain = MonsoonPass.RainfallAt(PlanetsmithClimateCache.MonsoonStrength![id],
            PlanetsmithWorldParameters.Active.tuning);
        TileClimate expected = new(ClimateFields.All, vanilla.rainfall, vanilla.temperature,
            PlanetsmithClimateCache.Continentality![id], PlanetsmithClimateCache.AridityIndex![id],
            PlanetsmithClimateCache.RainShadow![id], PlanetsmithClimateCache.CoastalAnomaly![id],
            PlanetsmithClimateCache.FlowAccumulation![id], PlanetsmithClimateCache.MonsoonStrength[id],
            vanilla.rainfall > 0f ? Math.Clamp(monsoonRain / vanilla.rainfall, 0f, 1f) : 0f,
            PlanetsmithClimateCache.WinterMinimumTemperature![id], PlanetsmithClimateCache.SummerMaximumTemperature![id],
            PlanetsmithWorldParameters.Active.tuning.coastalInfluence);
        var location = tile.Layer.LongLatOf(tile);
        string sample = $"{Find.World.info.seedString} tile {id} ({location.x:F3}°, {location.y:F3}°) {actual}";
        ctx.Assert(actual == expected, $"{sample}. Expected {expected}.");
        Log.Message($"[Local Weather test] {sample}");
        return actual;
    }

    private static void CheckPartialValues(PickleContext ctx, PlanetTile tile)
    {
        int id = tile.tileId;
        float[] winters = PlanetsmithClimateCache.WinterMinimumTemperature!;
        float[] aridity = PlanetsmithClimateCache.AridityIndex!;
        float originalWinter = winters[id];
        float originalAridity = aridity[id];
        ClimateTuning tuning = PlanetsmithWorldParameters.Active.tuning;
        float originalTuning = tuning.monsoonStrength;
        try
        {
            winters[id] = GenerationContext.UNSET_SEASONAL_TEMPERATURE;
            aridity[id] = float.NaN;
            tuning.monsoonStrength = 0f;
            ctx.Assert(TileClimateReader.TryGetTileClimate(tile, out TileClimate partial) &&
                partial.Has(ClimateFields.AnnualRainfall | ClimateFields.MonsoonShare | ClimateFields.MonsoonStrength) &&
                partial.MonsoonShare == 0f && partial.MonsoonStrength > 0f &&
                !partial.Has(ClimateFields.SeasonalTemperatures) && !partial.Has(ClimateFields.Aridity),
                $"Expected independent availability for sentinel and nonfinite fields. {partial}");
        }
        finally
        {
            winters[id] = originalWinter;
            aridity[id] = originalAridity;
            tuning.monsoonStrength = originalTuning;
        }
    }

    private static async Task CheckTerrainTab(PickleContext ctx, PlanetTile tile)
    {
        Find.World.UI.SelectedTile = tile;
        bool originalDevMode = Prefs.DevMode;
        bool originalDiagnostics = LocalWeatherMod.Settings.Diagnostics;
        TerrainDrawWindow window = new();
        Find.WindowStack.Add(window);
        try
        {
            Prefs.DevMode = false;
            ctx.Assert(!LocalWeatherMod.Settings.Diagnostics, "A fresh profile should start with diagnostics off.");
            await ctx.WaitUntil(() => window.DrawnHeight > 0f);
            float regularHeight = window.DrawnHeight;
            Prefs.DevMode = true;
            window.DrawnHeight = 0f;
            await ctx.WaitUntil(() => window.DrawnHeight > 0f);
            float developerHeight = window.DrawnHeight;
            // Vanilla adds the debug tile ID when Developer Mode is on.
            ctx.Assert(developerHeight - regularHeight is > 0f and < 40f,
                $"Only the vanilla developer row should be added by default ({regularHeight} to {developerHeight}).");
            LocalWeatherMod.Settings.Diagnostics = true;
            window.DrawnHeight = 0f;
            await ctx.WaitUntil(() => window.DrawnHeight > 0f);
            ctx.Assert(window.DrawnHeight > developerHeight + 100f, "Opting in should add the Local Weather developer rows.");
            Prefs.DevMode = false;
            window.DrawnHeight = 0f;
            await ctx.WaitUntil(() => window.DrawnHeight > 0f);
            ctx.Assert(window.DrawnHeight == regularHeight, "Disabling Developer Mode should hide the opted-in rows again.");
        }
        finally
        {
            Prefs.DevMode = originalDevMode;
            LocalWeatherMod.Settings.Diagnostics = originalDiagnostics;
            window.Close(doCloseSound: false);
        }
    }

    private sealed class TerrainDrawWindow : Window
    {
        private sealed class TerrainTab : WITab_Terrain
        {
            internal void Draw() => FillTab();
        }

        private static readonly FieldInfo drawHeight = typeof(WITab_Terrain)
            .GetField("lastDrawnHeight", BindingFlags.Instance | BindingFlags.NonPublic)!;
        private readonly TerrainTab tab = new();

        public override Vector2 InitialSize => new(470f, 570f);
        internal float DrawnHeight { get; set; }

        public override void DoWindowContents(Rect inRect)
        {
            tab.Draw();
            DrawnHeight = (float)drawHeight.GetValue(tab)!;
        }
    }

    private static void CheckUnavailable(PickleContext ctx, PlanetTile tile, string stage) =>
        ctx.Assert(!TileClimateReader.TryGetTileClimate(tile, out var climate) && climate == default,
            $"Expected no climate {stage}. Got {climate}.");
}
