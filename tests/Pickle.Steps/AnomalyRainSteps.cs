using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorks.Pickle;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

public static partial class LandingAndWeatherSteps
{
    [Given("I choose Ambient Horror before opening the starting-site page", TimeoutSeconds = 170)]
    public static Task StartAmbientWorld(PickleContext ctx)
    {
        Settings.ResetAll();
        return StartFixtureWorld(ctx, beforeLanding: true, ambient: true);
    }

    [Then("the starting site respects the chosen Anomaly mode and monolith level")]
    public static void CheckAnomalyRain(PickleContext ctx)
    {
        ctx.Require(ModsConfig.RoyaltyActive && ModsConfig.IdeologyActive && ModsConfig.BiotechActive &&
            ModsConfig.AnomalyActive && ModsConfig.OdysseyActive, "Load all five expansions");
        var anomaly = Find.Anomaly;
        var difficulty = Find.Storyteller.difficulty;
        ctx.Require(anomaly != null && anomaly.HighestLevelReached == 0 && anomaly.AmbientHorrorMode,
            "Expected level zero and Ambient Horror on the starting-site page");
        var level = AccessTools.Field(typeof(GameComponent_Anomaly), "highestLevelReached");
        var original = difficulty.AnomalyPlaystyleDef;
        var ambient = TileRain.ForTile(siteMonsoon);
        ctx.Require(ambient != null, "Missing Ambient Horror estimate");
        try
        {
            difficulty.AnomalyPlaystyleDef = AnomalyPlaystyleDefOf.Standard;
            var standard = TileRain.ForTile(siteMonsoon);
            ctx.Require(!anomaly!.AmbientHorrorMode && standard != null && !ambient!.Local.SequenceEqual(standard.Local),
                "Ambient Horror must change rain at level zero");
            level.SetValue(anomaly, 1);
            ctx.Assert(TileRain.ForTile(siteMonsoon)!.Local.SequenceEqual(ambient!.Local), "Stale level-zero estimate");
        }
        finally
        {
            difficulty.AnomalyPlaystyleDef = original;
            level.SetValue(anomaly, 0);
        }
    }

    [Then("I check every land tile for missing rain estimates", TimeoutSeconds = 900)]
    public static void CheckRainCoverage(PickleContext ctx)
    {
        var pall = DefDatabase<WeatherDef>.GetNamedSilentFail("GrayPall");
        using var report = File.CreateText(Path.Combine(GenFilePaths.SaveDataFolderPath, "rain-coverage.csv"));
        report.WriteLine("tile,biome,pall,weatherMutators,quarters");
        var biomes = new HashSet<string>();
        int tables = 0, windy = 0, numeric = 0;
        foreach (var data in Find.WorldGrid.Surface.Tiles)
        {
            if (data.WaterCovered) continue;
            bool weighted = pall != null && data.PrimaryBiome.baseWeatherCommonalities.Any(
                r => r.weather == pall && r.commonality > 0);
            var modifiers = data.Mutators.Where(m => m.Worker is TileMutatorWorker_IncreaseWeatherFrequency)
                .Select(m => m.defName).OrderBy(name => name);
            report.Write($"{data.tile.tileId},{data.PrimaryBiome.defName},{weighted},{string.Join("+", modifiers)},");
            biomes.Add(data.PrimaryBiome.defName);
            var year = TileRain.ForTile(data.tile, out _, out var reason);
            if (data.Mutators.Any(m => m.additionalGameConditions?.Any(c => c.defName == "WindyGameCondition") == true))
            {
                ctx.Require(year == null && reason == "LocalWeather_RainWindy", $"Missing Windy reason at {data.tile}");
                report.WriteLine("Windy");
                windy++;
                continue;
            }
            ctx.Require(year != null, $"Missing table at {data.tile} ({data.PrimaryBiome}): {reason}");
            tables++;
            int quarters = year!.Local.Count(q => q.TypicalRain.HasValue);
            report.WriteLine(quarters);
            if (quarters > 0) numeric++;
        }
        ctx.Assert(tables > 0 && windy > 0, "Expected both ordinary and Windy land");
        Log.Message($"[Anomaly scan] {tables} tables, {numeric} with numbers, {windy} Windy, {string.Join(", ", biomes)}");
    }
}
