using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using HarmonyLib;
using LocalWeatherReleaseChecks;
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
            CheckForeignPatch(ctx);
            var mapless = ElapsedWeatherMatrix.Sites[1];
            ctx.Require(Current.Game.FindMap(new RimWorld.Planet.PlanetTile(mapless.TileId)) == null &&
                TileRain.ForTile(new(mapless.TileId)) != null, "Expected a mapless estimate");
            var maps = ElapsedWeatherMatrix.OpenMaps(ctx, useOdysseyBiomes: true);
            List<ElapsedWeatherMatrix.QuadrumRow> rows = [];
            List<object> predictions = [];
            foreach (var preset in new[] { WeatherPreset.ApiOnly, WeatherPreset.Gentle, WeatherPreset.Balanced,
                WeatherPreset.Realistic, WeatherPreset.Extreme })
            {
                ApplyStudyPreset(ctx, preset);
                foreach (var (site, map) in maps)
                {
                    ulong rng = SettlementTimingProbe.getRandState();
                    var year = TileRain.ForTile(map.Tile);
                    ctx.Assert(rng == SettlementTimingProbe.getRandState(), "Estimate consumed game randomness");
                    ctx.Require(year != null, $"No estimate for {site} at {map.Tile} in {preset}");
                    long before = GC.GetAllocatedBytesForCurrentThread();
                    for (int i = 0; i < 1000; i++)
                        if (!ReferenceEquals(year, TileRain.ForTile(map.Tile)))
                            throw new InvalidOperationException("Repeated query missed cache");
                    long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
                    ctx.Assert(bytes == 0, $"Cached lookup allocated {bytes} bytes per 1000 queries");
                    predictions.Add(new { Preset = preset.ToString(), Site = site, Tile = map.Tile.tileId, Year = year });
                }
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
