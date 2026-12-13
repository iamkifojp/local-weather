using System;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using Planetsmith;
using Planetsmith.Generation;
using Planetsmith.Generation.Passes;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

public static partial class WeatherOddsSteps
{
    [Given("a colony on a VeryHigh rainfall world tile with raw monsoon strength above one", TimeoutSeconds = 170)]
    public static async Task StartWetWorldColony(PickleContext ctx)
    {
        Settings.ApplyPreset(WeatherPreset.Balanced);
        PrepareControl();
        await ReleaseMatrixSteps.GenerateWorldAndStartColony(ctx, Seed, () =>
        {
            PlanetLayer surface = Find.WorldGrid.Surface;
            float[] strengths = PlanetsmithClimateCache.MonsoonStrength!;
            // Select against Planetsmith's cache so the fixture still works with the broken reader.
            foreach (int id in Enumerable.Range(0, surface.TilesCount)
                         .Where(id => float.IsFinite(strengths[id]) && strengths[id] > 1f)
                         .OrderByDescending(id => strengths[id]))
            {
                PlanetTile tile = new(id, surface);
                Tile data = surface.Tiles[id];
                if (!data.WaterCovered && PlanetsmithClimateCache.WinterMinimumTemperature![id] >= 8f &&
                    KnownWeather.BiomeAllowsRain(data.PrimaryBiome, data.rainfall) &&
                    TileFinder.IsValidTileForNewSettlement(tile))
                    return tile;
            }

            ctx.Require(false, $"No eligible wet-world tile above 1, maximum raw strength {strengths.Max():F4}.");
            return PlanetTile.Invalid;
        }, OverallRainfall.VeryHigh);
    }

    [Then("that tile exposes its monsoon through the API, Terrain preview and live odds")]
    public static void CheckWetWorldMonsoon(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        Tile tile = map.TileInfo;
        float raw = PlanetsmithClimateCache.MonsoonStrength![map.Tile.tileId];
        var tuning = Find.World.GetComponent<PlanetsmithWorldComponent>().Settings.tuning;
        float expectedShare = Math.Clamp(MonsoonPass.RainfallAt(raw, tuning) / tile.rainfall, 0f, 1f);
        ctx.Require(raw > 1f && expectedShare > 0f, $"Invalid fixture on {map.Tile}: raw {raw}, share {expectedShare}.");
        ctx.Assert(LocalWeatherAPI.TryGetTileClimate(map.Tile, out TileClimate climate) &&
            climate.Has(ClimateFields.MonsoonStrength | ClimateFields.MonsoonShare) &&
            climate.MonsoonStrength == raw && Math.Abs(climate.MonsoonShare - expectedShare) < 0.00001f,
            $"Tile {map.Tile}: expected raw strength {raw} and share {expectedShare}. API returned {climate}.");
        ctx.Assert(TileWeatherReadout.TryEvaluate(map.Tile, tile, out TileWeatherPreview preview) &&
            preview.Rain != RainPreviewKind.None &&
            TileWeatherReadout.TryFormat(map.Tile, tile, out _, out _),
            $"Tile {map.Tile}: expected seasonal rain in the Terrain preview. Got {preview}.");

        int start = Find.TickManager.TicksGame;
        WeatherDef rain = WeatherDef.Named("Rain");
        try
        {
            GoToWarmestMonth(map, start);
            float control = Unpatched(map.weatherDecider, rain);
            float live = Odds(map, rain);
            ctx.Assert(LocalWeatherAPI.TryGetSeason(map.Tile, GenTicks.TicksAbs, out SeasonSample season) &&
                season is { HasPotentialRainFactor: true, PotentialRainFactor: > 1f },
                $"Tile {map.Tile}: expected positive midsummer rain bias. Got {season}.");
            ctx.Assert(LocalWeatherAPI.TryGetModifiers(map, rain, out Modifiers modifiers) &&
                modifiers is { WeatherReason: FactorReason.Applied, WeatherFactor: > 1f } &&
                control > 0f && live == control * modifiers.WeatherFactor,
                $"Tile {map.Tile}: unpatched rain odds {control}, live {live}, modifiers {modifiers}.");
            Log.Message($"[Local Weather test] VeryHigh rainfall tile {map.Tile}, {Find.WorldGrid.LongLatOf(map.Tile)} " +
                $"{map.Biome.defName}: raw {raw:F4}, share {expectedShare:P2}, Terrain {preview.Rain}, rain odds {control:F4} → {live:F4}.");
        }
        finally
        {
            SetTicks(start);
        }
    }

    [When("I open the wet-world tile Terrain tab", TimeoutSeconds = 30)]
    public static async Task OpenWetWorldTerrain(PickleContext ctx)
    {
        PlanetTile tile = Find.CurrentMap.Tile;
        Prefs.DevMode = false;
        Settings.ShowWeatherPreview = true;
        CameraJumper.TryShowWorld();
        await ctx.WaitUntil(() => WorldRendererUtility.WorldSelected && Find.WorldInterface.everReset, 10f);
        Find.MainTabsRoot?.EscapeCurrentTab(playSound: false);
        Find.WorldSelector.ClearSelection();
        Find.WorldSelector.SelectedLayer = tile.Layer;
        Find.WorldSelector.SelectedTile = tile;
        Find.WorldInterface.inspectPane.OpenTabType = typeof(WITab_Terrain);
        Find.WorldCameraDriver.JumpTo(tile);
        await ctx.WaitUntil(() => Find.WindowStack.IsOpen<WorldInspectPane>(), 10f);
        await ctx.WaitFrames(4);
        var tab = Find.WorldInterface.inspectPane.CurTabs.OfType<WITab_Terrain>().Single();
        var drawHeight = AccessTools.DeclaredField(typeof(WITab_Terrain), "lastDrawnHeight");
        float height = (float)drawHeight.GetValue(tab)!;
        ctx.Assert(height > 0f, "Expected the selected tile’s Terrain tab to draw.");
        AccessTools.DeclaredField(typeof(WITab_Terrain), "scrollPosition")
            .SetValue(tab, new Vector2(0f, Mathf.Max(0f, height - 470f)));
        await ctx.WaitFrames(4);
    }

}
