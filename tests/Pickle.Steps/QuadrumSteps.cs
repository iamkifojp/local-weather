using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using LocalWeatherReleaseChecks;
using RimWorld.Planet;
using RimWorks.Pickle;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

public static partial class ReleaseMatrixSteps
{
    [Then("I compare cached estimates with the quadrum matrix", TimeoutSeconds = 1200)]
    public static async Task MeasureQuadrums(PickleContext ctx)
    {
        var settings = CaptureSettings();
        try
        {
            ApplyStudyPreset(ctx, WeatherPreset.ApiOnly);
            await GenerateWorldAndStartColony(ctx, Seed, () => ElapsedWeatherMatrix.FirstTile);
            if (ModsConfig.AnomalyActive) ElapsedWeatherMatrix.ConfigureAnomaly(ctx);
            CheckForeignPatch(ctx);
            if (ModsConfig.OdysseyActive)
            {
                PlanetTile windy = new(233);
                ctx.Require(windy.Tile.Mutators.Any(m => m.additionalGameConditions?.Any(
                    c => c.defName == "WindyGameCondition") == true), "Windy fixture changed");
                ctx.Assert(TileRain.ForTile(windy) == null, "Permanent Windy condition must suppress numbers");
            }
            Dictionary<string, Map>? maps = null;
            List<ElapsedWeatherMatrix.QuadrumRow> rows = [];
            List<object> predictions = [];
            foreach (var preset in new[] { WeatherPreset.ApiOnly, WeatherPreset.Gentle, WeatherPreset.Balanced,
                WeatherPreset.Realistic, WeatherPreset.Extreme })
            {
                ApplyStudyPreset(ctx, preset);
                foreach (var (site, id, _) in ElapsedWeatherMatrix.QuadrumSites)
                {
                    PlanetTile tile = new(id);
                    if (maps == null && id != ElapsedWeatherMatrix.FirstTile.tileId)
                        ctx.Require(Current.Game.FindMap(tile) == null, "Expected mapless estimate");
                    ulong rng = SettlementTimingProbe.getRandState();
                    long start = Stopwatch.GetTimestamp();
                    var year = TileRain.ForTile(tile);
                    double milliseconds = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                    ctx.Assert(rng == SettlementTimingProbe.getRandState(), "Estimate consumed game randomness");
                    ctx.Require(year != null, $"No estimate for {site} at {tile} in {preset}");
                    long before = GC.GetAllocatedBytesForCurrentThread();
                    for (int i = 0; i < 1000; i++)
                        if (!ReferenceEquals(year, TileRain.ForTile(tile)))
                            throw new InvalidOperationException("Repeated query missed cache");
                    long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
                    ctx.Assert(bytes == 0, $"Cached lookup allocated {bytes} bytes per 1000 queries");
                    predictions.Add(new { Preset = preset.ToString(), Site = site, Tile = id, Year = year, Milliseconds = milliseconds });
                }
                maps ??= ElapsedWeatherMatrix.OpenMaps(ctx, quadrumStudy: true);
                rows.AddRange(ElapsedWeatherMatrix.MeasureQuadrums(preset.ToString(), maps));
            }
            ElapsedWeatherMatrix.WriteReport("estimates.json", predictions);
            ElapsedWeatherMatrix.WriteReport("quadrums.json", rows);
        }
        finally
        {
            await RestoreStudy(ctx, settings);
        }
    }

    private static void CheckForeignPatch(PickleContext ctx)
    {
        Harmony foreign = new("localweather.tests.foreign");
        try
        {
            ApplyStudyPreset(ctx, WeatherPreset.Balanced);
            foreign.Patch(oddsMethod, postfix: new HarmonyMethod(typeof(ReleaseMatrixSteps), nameof(OtherOdds)));
            ctx.Assert(TileRain.ForTile(ElapsedWeatherMatrix.FirstTile) == null, "Foreign odds patch must suppress numbers");
        }
        finally
        {
            foreign.Unpatch(oddsMethod, HarmonyPatchType.All, foreign.Id);
            ApplyStudyPreset(ctx, WeatherPreset.ApiOnly);
        }
    }

    private static void OtherOdds() { }
}
