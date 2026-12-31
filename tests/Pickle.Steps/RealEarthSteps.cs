// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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

/// <summary>What Local Weather does on the saved planet of Real Earth (Worldbuilder). It records and judges little.</summary>
[PickleSteps]
public static class RealEarthSteps
{
    private static readonly (string Name, float Lon, float Lat)[] Cities =
        [("Numazu", 138.9f, 35.1f), ("Naha", 127.7f, 26.2f), ("Miami", -80.4f, 25.7f), ("London", -.4f, 51.5f), ("Singapore", 103.8f, 1.5f)];

    [Given("a colony near Numazu on the Real Earth planet", TimeoutSeconds = 400)]
    public static async Task Land(PickleContext ctx)
    {
        ctx.Require(ModsConfig.IsActive("primor.realearth") && ModsConfig.IsActive("ferny.worldbuilder"), "Needs Real Earth and Worldbuilder.");
        StormSwitches.TestsDecide = false;
        Prefs.DevMode = true;
        await ctx.WaitUntil(() => !LongEventHandler.AnyEventNowOrWaiting, 60f);
        Game? previous = Current.Game;

        LongEventHandler.QueueLongEvent(() =>
        {
            MemoryUtility.ClearAllMapsAndWorld();     // Worldbuilder forgets the chosen preset here, so choose it after.
            Choose();
            Current.ProgramState = ProgramState.Entry;
            Current.Game = new Game { InitData = new GameInitData(), Scenario = ScenarioDefOf.Crashlanded.scenario };
            Find.Scenario.PreConfigure();
            Current.Game.storyteller = new Storyteller(StorytellerDefOf.Cassandra, DifficultyDefOf.Easy);
            Current.Game.World = WorldGenerator.GenerateWorld(1f, "Earth", OverallRainfall.Normal,
                OverallTemperature.Normal, OverallPopulation.Normal, LandmarkDensity.Normal);
            Find.GameInitData.startingTile = Near(Cities[0].Lon, Cities[0].Lat);
            Find.GameInitData.startingSeason = Season.Summer;
            Find.GameInitData.mapSize = 200;
            Find.Scenario.PostIdeoChosen();
            PageUtility.InitGameStart();
        }, "GeneratingMap", false, GameAndMapInitExceptionHandlers.ErrorWhileGeneratingMap);
        await ctx.WaitUntil(() => Current.Game != null && !ReferenceEquals(Current.Game, previous) &&
            Current.ProgramState == ProgramState.Playing && !LongEventHandler.AnyEventNowOrWaiting && Find.CurrentMap != null, 340f);
        await ctx.WaitTicks(2);
        ctx.Require(Preset()?.ToString() != null && Find.World.info.name == "Real Earth", $"The planet is {Find.World.info.name}, not Real Earth.");
        Note($"landed on tile {Find.CurrentMap.Tile} at {Find.WorldGrid.LongLatOf(Find.CurrentMap.Tile)}, {Find.CurrentMap.Biome}, {Find.WorldGrid.TilesCount} tiles");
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

    [Then("the Real Earth climate that Local Weather can read is recorded", TimeoutSeconds = 60)]
    public static async Task Climate(PickleContext ctx)
    {
        Note($"Planetsmith climate valid: {PlanetsmithClimateCache.IsValid}");
        bool copied = PlanetsmithWorldTiles.TryCopy(out _, out string why);
        Note($"1.2 can read the planet: {copied} ({why})");
        foreach (var (name, lon, lat) in Cities)
        {
            PlanetTile tile = Near(lon, lat);
            Tile t = Find.WorldGrid[tile];
            bool climate = TileClimateReader.TryGetTileClimate(tile, out var c);
            int typhoons = TileTyphoons.Between(tile, 0, 10L * TyphoonSchedule.Year).Count;
            Note($"{name}: {t.PrimaryBiome}, {t.temperature:F1} C, {((SurfaceTile)t).rainfall:F0} mm, 1.1 climate {climate}, 1.1 typhoons in 10 years {typhoons}");
        }
        await Shoot(ctx, typeof(WeatherTab), "weather-tab");
    }

    [Then("switching on the 1.2 weather there is recorded", TimeoutSeconds = 90)]
    public static async Task Modern(PickleContext ctx)
    {
        ColonyWeather.Switch(true);
        float until = Time.realtimeSinceStartup + 25f;
        await ctx.WaitUntil(() => LiveAtmosphere.Active || LiveAtmosphere.Trouble != null || Time.realtimeSinceStartup > until, 40f);
        await ctx.WaitFrames(20);
        Note($"1.2 running: {LiveAtmosphere.Active}, trouble: {LiveAtmosphere.Trouble ?? "none"}, colony controlled by 1.2: {AtmosphereColonies.Controls(Find.CurrentMap, out _)}");
        await Shoot(ctx, null, "colony-after-switch");
    }

    [Then("two days of weather on Real Earth are recorded", TimeoutSeconds = 240)]
    public static async Task Days(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        List<string> seen = [];
        float low = float.MaxValue, high = float.MinValue;
        for (int hour = 0; hour < 48; hour++)
        {
            for (int i = 0; i < 2500; i++) Find.TickManager.DoSingleTick();
            string now = map.weatherManager.curWeather.defName;
            if (seen.Count == 0 || seen[^1] != now) seen.Add(now);
            low = Mathf.Min(low, map.mapTemperature.OutdoorTemp);
            high = Mathf.Max(high, map.mapTemperature.OutdoorTemp);
            await ctx.WaitFrames(1);
        }
        Note($"two days: weather {string.Join(" > ", seen)}, {low:F1} to {high:F1} C, conditions {string.Join(", ", map.gameConditionManager.ActiveConditions.Select(c => c.def.defName))}");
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

    private static async Task Shoot(PickleContext ctx, Type? tab, string name)
    {
        string path = Path.GetFullPath(Path.Combine(GenFilePaths.SaveDataFolderPath, name + ".png"));
        if (tab != null)
        {
            CameraJumper.TryShowWorld();
            await ctx.WaitFrames(5);
            Find.WorldSelector.ClearSelection();
            Find.WorldSelector.SelectedTile = Find.CurrentMap.Tile;
            Find.WorldCameraDriver.JumpTo(Find.CurrentMap.Tile);
            Find.WorldInterface.inspectPane.OpenTabType = tab;
            await ctx.WaitFrames(40);
        }
        if (File.Exists(path)) File.Delete(path);
        ScreenCapture.CaptureScreenshot(path);
        await ctx.WaitUntil(() => File.Exists(path) && new FileInfo(path).Length > 0, 10f);
        if (tab != null) CameraJumper.TryHideWorld();
    }

    private static void Note(string text) => Log.Message("[RealEarth] " + text);
}
