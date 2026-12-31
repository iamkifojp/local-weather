// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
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

/// <summary>Stage H1 checks for Local Weather 1.2 on the saved planet of Real Earth (Worldbuilder).</summary>
[PickleSteps]
public static class RealEarthSteps
{
    private const string RealBinPath = "<project>/.local/atmosphere/6c5/real.bin";
    private const double ExpectedOfflineEarthStormsUsed = 69.70; // From Check6H on real.bin + shipped sea table, seed 725196403 ('Earth')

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

    private static float rainfallBeforeSwitch;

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

    [Then("outdoor temperature with 1.2 off is unchanged", TimeoutSeconds = 240)]
    public static async Task OffBaseline(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        ctx.Assert(!LiveAtmosphere.Active, "1.2 should be off initially.");
        ctx.Assert(!PlanetsmithClimateCache.IsValid, "PlanetsmithClimateCache.IsValid must remain false on Real Earth.");
        ctx.Assert(!TileClimateReader.TryGetTileClimate(map.Tile, out _), "1.1 TileClimateReader must stay false on Real Earth.");
        float swing = TemperatureSwing.TileFactor(map.Tile, out _);
        float variation = TemperatureExtremes.VariationFor(map.Tile);
        float incident = TemperatureExtremes.IncidentFor(map);
        Note($"1.2 off guards: swing={swing:F3}, variation={variation:F3}, incident={incident:F3}");
        ctx.Assert(swing == 1f, $"Expected swing factor 1, got {swing}.");
        ctx.Assert(variation == 1f, $"Expected variation factor 1, got {variation}.");
        ctx.Assert(incident == 1f, $"Expected incident factor 1, got {incident}.");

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
        Note($"1.2 off two days: weather {string.Join(" > ", seen)}, {low:F2} to {high:F2} C");
        ctx.Assert(Mathf.Abs(low - 21.5f) <= 0.1f, $"1.2 off low {low:F2} C drifted from 21.5 C baseline.");
        ctx.Assert(Mathf.Abs(high - 34.7f) <= 0.1f, $"1.2 off high {high:F2} C drifted from 34.7 C baseline.");
    }

    [Then("the Real Earth climate matches real.bin on land and uses the measured sea on ocean", TimeoutSeconds = 120)]
    public static void ClimateAndRealBin(PickleContext ctx)
    {
        ctx.Assert(!PlanetsmithClimateCache.IsValid, "PlanetsmithClimateCache.IsValid must stay false.");
        ctx.Require(File.Exists(RealBinPath), $"Missing {RealBinPath}.");
        PlanetLayer surface = Find.WorldGrid.Surface;
        ctx.Require(RealEarthClimate.TryGet(Find.World, surface, out RealEarthClimate? re, out string reWhy), $"RealEarthClimate.TryGet failed: {reWhy}");
        ctx.Assert(re!.UsesMeasuredSea, $"Expected UsesMeasuredSea == true (spread {re.SeaSpreadC:F4} C).");
        ctx.Assert(re.SeaSpreadC < 0.1, $"Expected SeaSpreadC < 0.1 C, got {re.SeaSpreadC:F4} C.");
        Note($"RealEarthClimate: UsesMeasuredSea={re.UsesMeasuredSea}, SeaSpreadC={re.SeaSpreadC:F4} C");

        bool copied = WorldClimate.TryCopy(out AtmosphereTiles? tiles, out string why);
        ctx.Require(copied && tiles != null, $"WorldClimate.TryCopy failed: {why}");
        Note($"WorldClimate.TryCopy: {copied} ({tiles!.LatitudeDeg.Length} tiles)");

        using var f = new BinaryReader(File.OpenRead(RealBinPath));
        int n = f.ReadInt32();
        int seed = f.ReadInt32();
        ctx.Require(n == tiles.LatitudeDeg.Length, $"real.bin tile count {n} != {tiles.LatitudeDeg.Length}.");

        static double[] ReadD(BinaryReader br, int count)
        {
            var data = new double[count];
            br.BaseStream.ReadExactly(MemoryMarshal.AsBytes(data.AsSpan()));
            return data;
        }

        double[] lon = ReadD(f, n), lat = ReadD(f, n);
        double[] landRaw = ReadD(f, n), seaRaw = ReadD(f, n);
        double[] el = ReadD(f, n), wi = ReadD(f, n), su = ReadD(f, n);
        double[] tn = ReadD(f, 360), ts = ReadD(f, 360);

        EarthSeaTable table = EarthSeaTable.Default;
        int landDiff = 0, seaDiff = 0, elDiff = 0, tnDiff = 0, tsDiff = 0;
        int nonOceanGt1e4 = 0, nonOceanGt1e2 = 0, oceanTiles = 0, rawOceanDrift = 0;
        double maxEl = 0, maxLon = 0, maxLat = 0, maxWiNonOcean = 0, maxSuNonOcean = 0, maxOceanTableDiff = 0;
        int worstWi = -1, worstSu = -1, worstOcean = -1;

        for (int i = 0; i < n; i++)
        {
            bool rLand = landRaw[i] > 0, rSea = seaRaw[i] > 0;
            if (tiles.IsLand[i] != rLand) landDiff++;
            if (tiles.IsOcean[i] != rSea) seaDiff++;
            double de = Math.Abs(tiles.ElevationM[i] - el[i]);
            if (de > 0) elDiff++;
            if (de > maxEl) maxEl = de;

            double dl = Math.Abs(Mathf.DeltaAngle((float)tiles.LongitudeDeg[i], (float)lon[i]));
            double da = Math.Abs(tiles.LatitudeDeg[i] - lat[i]);
            if (dl > maxLon) maxLon = dl;
            if (da > maxLat) maxLat = da;

            if (tiles.IsOcean[i])
            {
                oceanTiles++;
                var (tw, tsVal) = table.Sample(tiles.LongitudeDeg[i], tiles.LatitudeDeg[i]);
                double od = Math.Max(Math.Abs(tiles.WinterC[i] - tw), Math.Abs(tiles.SummerC[i] - tsVal));
                if (od > maxOceanTableDiff) { maxOceanTableDiff = od; worstOcean = i; }
                // Confirm Real Earth's own tile.temperature was never modified.
                double rawExpected = 27.0 * Math.Pow(Math.Cos(tiles.LatitudeDeg[i] * Math.PI / 180.0), 1.6) - 2.0;
                if (Math.Abs(surface.Tiles[i].temperature - rawExpected) > 0.06)
                    rawOceanDrift++;
            }
            else
            {
                double dw = Math.Abs(tiles.WinterC[i] - wi[i]);
                double ds = Math.Abs(tiles.SummerC[i] - su[i]);
                if (dw > 1e-4 || ds > 1e-4) nonOceanGt1e4++;
                if (dw > 1e-2 || ds > 1e-2) nonOceanGt1e2++;
                if (dw > maxWiNonOcean) { maxWiNonOcean = dw; worstWi = i; }
                if (ds > maxSuNonOcean) { maxSuNonOcean = ds; worstSu = i; }
            }
        }
        for (int i = 0; i < 360; i++)
        {
            if (tiles.TrackNorth[i] != tn[i]) tnDiff++;
            if (tiles.TrackSouth[i] != ts[i]) tsDiff++;
        }

        string wiInfo = worstWi >= 0 ? $"tile {worstWi} ({surface.Tiles[worstWi].PrimaryBiome?.defName}, got {tiles.WinterC[worstWi]:F5} vs {wi[worstWi]:F5})" : "none";
        string suInfo = worstSu >= 0 ? $"tile {worstSu} ({surface.Tiles[worstSu].PrimaryBiome?.defName}, got {tiles.SummerC[worstSu]:F5} vs {su[worstSu]:F5})" : "none";
        Note($"real.bin (seed {seed}) diff: land={landDiff}, sea={seaDiff}, el={elDiff} (max {maxEl:F6} m), trackN={tnDiff}, trackS={tsDiff}, maxLon={maxLon:F6} deg, maxLat={maxLat:F6} deg");
        Note($"non-ocean winter/summer diff: >1e-4={nonOceanGt1e4}, >1e-2={nonOceanGt1e2}, maxW={maxWiNonOcean:F6} C at {wiInfo}, maxS={maxSuNonOcean:F6} C at {suInfo}");
        Note($"ocean table check: tiles={oceanTiles}, maxDiff={maxOceanTableDiff:E3} C (worst tile {worstOcean}), rawTileTempDrift={rawOceanDrift}");

        ctx.Assert(landDiff == 0, $"IsLand differed on {landDiff} tiles.");
        ctx.Assert(seaDiff == 0, $"IsOcean differed on {seaDiff} tiles.");
        ctx.Assert(elDiff == 0, $"ElevationM differed on {elDiff} tiles (max {maxEl}).");
        ctx.Assert(tnDiff == 0 && tsDiff == 0, $"Storm tracks differed (N={tnDiff}, S={tsDiff}).");
        ctx.Assert(maxWiNonOcean < 1e-3, $"Non-ocean WinterC max diff {maxWiNonOcean:F6} C >= 1e-3 C at {wiInfo}.");
        ctx.Assert(maxSuNonOcean < 1e-3, $"Non-ocean SummerC max diff {maxSuNonOcean:F6} C >= 1e-3 C at {suInfo}.");
        ctx.Assert(maxOceanTableDiff < 1e-9, $"Ocean tiles did not match EarthSeaTable (max diff {maxOceanTableDiff:E3} C).");
        ctx.Assert(rawOceanDrift == 0, $"{rawOceanDrift} ocean tiles had modified tile.temperature on the world grid.");

        foreach (var (name, cityLon, cityLat) in Cities)
        {
            PlanetTile tile = NearestLand(cityLon, cityLat);
            Tile t = Find.WorldGrid[tile];
            bool ok = WorldClimate.TryPlace(tile, out AtmospherePlace p);
            ctx.Require(ok, $"WorldClimate.TryPlace failed for {name} (tile {tile.tileId}).");
            ctx.Assert(!TileClimateReader.TryGetTileClimate(tile, out _), $"1.1 climate must stay false for {name}.");
            ctx.Assert(TileTyphoons.Between(tile, 0, 10L * TyphoonSchedule.Year).Count == 0, $"1.1 typhoons must stay 0 for {name}.");
            Note($"city {name}: tile={tile.tileId}, biome={t.PrimaryBiome?.defName}, rain={p.AnnualRainMm:F0} mm, winter={p.WinterC:F2} C, summer={p.SummerC:F2} C, inland={p.Inland:F3}, dampness={p.Dampness:F3}, monsoon={p.Monsoon:F3}");
            if (name == "Mumbai")
                ctx.Assert(p.Monsoon >= StormLooks.MonsoonPlace, $"Mumbai should be monsoonal (>= {StormLooks.MonsoonPlace}), got {p.Monsoon:F3}.");
            if (name == "Sahara")
                ctx.Assert(p.Dampness < 0.2 && p.Monsoon < 0.1, $"Sahara should be dry (damp < 0.2, monsoon < 0.1), got damp={p.Dampness:F3}, monsoon={p.Monsoon:F3}.");
        }
    }

    [Then("switching on 1.2 weather starts cleanly and matches the offline typhoon count", TimeoutSeconds = 120)]
    public static async Task Modern(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        rainfallBeforeSwitch = Find.WorldGrid[map.Tile].rainfall;
        ColonyWeather.Switch(true);
        await ctx.WaitUntil(() => !LiveAtmosphere.Working && (LiveAtmosphere.Active || LiveAtmosphere.Trouble != null), 90f);
        await ctx.WaitFrames(30);
        bool controls = AtmosphereColonies.Controls(map, out WeatherSource? src);
        Note($"1.2 running: {LiveAtmosphere.Active}, trouble: {LiveAtmosphere.Trouble ?? "none"}, colony controlled: {controls}, took: copy={LiveAtmosphere.Took.CopyMs:F0} ms, work={LiveAtmosphere.Took.WorkMs:F0} ms");
        ctx.Assert(LiveAtmosphere.Active, "1.2 failed to become active.");
        ctx.Assert(LiveAtmosphere.Trouble == null, $"Unexpected trouble: {LiveAtmosphere.Trouble}");
        ctx.Assert(!PlanetsmithClimateCache.IsValid, "PlanetsmithClimateCache.IsValid must remain false after 1.2 starts.");
        ctx.Assert(controls && src != null, "1.2 does not control the colony.");

        PlanetReport? report = LiveAtmosphere.Planet?.Report;
        ctx.Require(report != null && report.Own.HasValue, "Missing PlanetReport or tropical sea stats.");
        SeaPattern own = report!.Own!.Value;
        Note($"planet report: seed={report.Seed}, tropicalSeaMean={own.MeanC:F3} C, fall={own.FallC:F3} C, range={own.RangeC:F3} C, stormsFound={report.StormsFound:F2}/yr, stormsUsed={report.StormsUsed:F2}/yr, changed={report.Changed}");
        ctx.Assert(Math.Abs(own.MeanC - 26.7) <= 0.2, $"In-game tropical sea mean {own.MeanC:F3} C missed 26.7 +/- 0.2 C.");
        ctx.Assert(report.StormsUsed is >= 68.0 and <= 73.0, $"In-game typhoons/yr {report.StormsUsed:F2} missed 68-73.");
        ctx.Assert(!report.Changed, $"Expected PlanetCheck to change nothing on Real Earth + measured sea, got Changed={report.Changed}.");
        ctx.Assert(Math.Abs(report.StormsUsed - ExpectedOfflineEarthStormsUsed) < 0.05,
            $"In-game typhoons/yr {report.StormsUsed:F2} differed from offline {ExpectedOfflineEarthStormsUsed:F2} (seed {report.Seed}).");
    }

    [Then("two days of 1.2 weather on Real Earth run cleanly", TimeoutSeconds = 240)]
    public static async Task Days(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        List<string> seen = [];
        float low = float.MaxValue, high = float.MinValue, windLow = float.MaxValue, windHigh = float.MinValue;
        for (int hour = 0; hour < 48; hour++)
        {
            for (int i = 0; i < 2500; i++) Find.TickManager.DoSingleTick();
            ctx.Assert(AtmosphereColonies.Controls(map, out WeatherSource? src), $"1.2 lost control at hour {hour}.");
            string now = map.weatherManager.curWeather.defName;
            if (seen.Count == 0 || seen[^1] != now) seen.Add(now);
            low = Mathf.Min(low, map.mapTemperature.OutdoorTemp);
            high = Mathf.Max(high, map.mapTemperature.OutdoorTemp);
            float ms = src!.HourAt(GenTicks.TicksAbs).LocalMs;
            windLow = Mathf.Min(windLow, ms);
            windHigh = Mathf.Max(windHigh, ms);
            await ctx.WaitFrames(1);
        }
        float rainfallAfter = Find.WorldGrid[map.Tile].rainfall;
        Note($"1.2 two days: weather {string.Join(" > ", seen)}, {low:F2} to {high:F2} C, wind {windLow:F2} to {windHigh:F2} m/s, conditions {string.Join(", ", map.gameConditionManager.ActiveConditions.Select(c => c.def.defName))}, rainfall={rainfallBeforeSwitch:F0}->{rainfallAfter:F0}");
        ctx.Assert(rainfallAfter == rainfallBeforeSwitch, $"Colony tile rainfall changed: {rainfallBeforeSwitch} -> {rainfallAfter}.");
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

    private static async Task Shoot(PickleContext ctx, string name)
    {
        string path = Path.GetFullPath(Path.Combine(GenFilePaths.SaveDataFolderPath, name + ".png"));
        if (File.Exists(path)) File.Delete(path);
        ScreenCapture.CaptureScreenshot(path);
        await ctx.WaitUntil(() => File.Exists(path) && new FileInfo(path).Length > 0, 15f);
    }

    private static void Note(string text) => Log.Message("[RealEarth] " + text);
}
