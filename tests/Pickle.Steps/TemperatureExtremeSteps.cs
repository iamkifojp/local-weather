using System;
using System.Collections.Generic;
using LocalWeatherReleaseChecks;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

[PickleSteps]
public static class TemperatureExtremeSteps
{
    [Then("I sample ordinary temperatures and incident eligibility for the development tiles", TimeoutSeconds = 180)]
    public static void Sample(PickleContext ctx)
    {
        string profile = StormFixtureBaseline.RequireValidatedProfileTag(ctx);
        ctx.Require(Environment.GetEnvironmentVariable("LW_STORM_DISCOVER") != "1" &&
            LocalWeatherMod.Settings.Preset == WeatherPreset.Balanced, "Expected locked Balanced fixtures");
        var human = DefDatabase<ThingDef>.GetNamed("Human");
        var comfort = GenTemperature.ComfortableTemperatureRange(human);
        var safe = GenTemperature.SafeTemperatureRange(human);
        Log.Message($"[Extremes] base Human comfort={comfort} safe={safe}");
        ctx.Require(safe.min == 6 && safe.max == 36, "Unexpected reference range");

        const int years = 20;
        const int hours = GenDate.TicksPerYear / GenDate.TicksPerHour;
        var rows = new List<object>();
        foreach (var site in StormFixtureBaseline.DevSites)
        {
            PlanetTile tile = new(site.TileId);
            ctx.Require(Current.Game.FindMap(tile) != null && tile.Tile.PrimaryBiome.constantOutdoorTemperature == null,
                $"Expected normal surface map at {site.Code}");
            ctx.Require(TileClimateReader.TryGetTileClimate(tile, out var climate) &&
                climate.Has(ClimateFields.Continentality | ClimateFields.Aridity), "Missing geographic inputs");
            var graph = new Climograph(tile, null);
            int start = GenDate.TicksPerYear - (int)GenDate.LocalTicksOffsetFromLongitude(Find.WorldGrid.LongLatOf(tile).x);
            float[] seasonal = new float[hours], outdoor = new float[hours * years];
            double[] means = new double[8];
            for (int i = 0; i < outdoor.Length; i++)
            {
                int tick = start + i * GenDate.TicksPerHour + GenDate.TicksPerHour / 2;
                outdoor[i] = Find.World.tileTemperatures.OutdoorTemperatureAt(tile, tick);
                ctx.Require(float.IsFinite(outdoor[i]), "Non-finite outdoor sample");
                if (i >= hours) continue;
                seasonal[i] = GenTemperature.GetTemperatureFromSeasonAtTile(tick, tile);
                int bin = 2 * (i / (hours / 4)) + (i % 24 is >= 6 and < 18 ? 0 : 1);
                means[bin] += (seasonal[i] + GenTemperature.OffsetFromSunCycle(tick, tile)) / (double)(hours / 8);
            }
            for (int q = 0; q < 4; q++)
            {
                var displayed = graph.Values(q);
                ctx.Assert(Math.Abs(means[2*q] - displayed.Day) < 0.001 &&
                    Math.Abs(means[2*q+1] - displayed.Night) < 0.001, $"Climograph mismatch {site.Code}/{q}");
            }
            rows.Add(new { site.Code, site.TileId, climate.Continentality, climate.AridityRatio,
                seasonal, outdoor, means });
        }
        StormFixtureBaseline.WriteJson($"temperature-{profile}.json", rows);
    }
}
