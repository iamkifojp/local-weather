using System;
using System.Collections.Generic;
using LocalWeatherReleaseChecks;
using System.Linq;
using Planetsmith.Generation;
using Planetsmith.Generation.Passes;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

[PickleSteps]
public static class TemperatureExtremeSteps
{
    // Round 3 tiles above 1.25x ordinary variation with a heat window, locked by volatile_sites.py.
    private static readonly StormFixtureBaseline.SiteSpec[] VolatileSites =
    [
        new("V1", "Inland desert", 277551),
        new("V2", "Inland temperate forest", 108058),
        new("V3", "Inland boreal forest", 87542),
    ];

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
        var surface = Find.WorldGrid.Surface;
        var track = StormFixtureSteps.SavedTrack(PlanetsmithClimateCache.StormTrack);
        var census = new List<object>();
        var volatility = new List<object>();
        var candidates = new List<(int Id, float Belt, float Inland)>();
        for (int id = 0; id < surface.TilesCount; id++)
        {
            PlanetTile tile = new(id);
            if (!TileFinder.IsValidTileForNewSettlement(tile)) continue;
            ctx.Require(TileClimateReader.TryGetTileClimate(tile, out var climate) &&
                climate.Has(ClimateFields.Continentality), $"Missing continentality at {id}");
            float belt = track.BeltLatitude(surface.LongLatOf(tile));
            float inland = climate.Continentality;
            census.Add(new { TileId = id, Biome = tile.Tile.PrimaryBiome.defName,
                BeltLatitude = belt, Continentality = inland });
            bool ordinary = tile.Tile.PrimaryBiome.constantOutdoorTemperature == null &&
                climate.Has(ClimateFields.All) && !tile.Tile.Mutators.Any(m =>
                    m.additionalGameConditions is { Count: > 0 } || m.weathersToAffect is { Count: > 0 });
            if (ordinary && inland is >= .2f and <= .8f)
                candidates.Add((id, Math.Abs(belt), inland));
            if (ordinary && Math.Abs(belt) >= 30 && inland >= .5f)
                volatility.Add(new { TileId = id, Biome = tile.Tile.PrimaryBiome.defName, BeltLatitude = belt,
                    Continentality = inland, WinterMinC = climate.WinterMinimumCelsius, SummerMaxC = climate.SummerMaximumCelsius });
        }

        var extra = new List<StormFixtureBaseline.SiteSpec>();
        foreach (var (label, latitude) in new[] { ("T", 10), ("M", 42), ("H", 62) })
        foreach (var (index, target) in new[] { (1, .3f), (2, .7f) })
        {
            var choice = candidates.Where(c => Math.Abs(c.Belt - latitude) < 8 &&
                    Math.Abs(c.Inland - target) < .1f)
                .OrderBy(c => Math.Abs(c.Inland - target) * 100 + Math.Abs(c.Belt - latitude))
                .ThenBy(c => c.Id).First();
            extra.Add(new(label + index, "Intermediate inland", choice.Id));
        }
        var supplement = new List<object>();
        var volatileRows = new List<object>();
        foreach (var site in StormFixtureBaseline.DevSites.Concat(extra).Concat(VolatileSites))
        {
            PlanetTile tile = new(site.TileId);
            ctx.Require((extra.Contains(site) || VolatileSites.Contains(site) || Current.Game.FindMap(tile) != null) && tile.Tile.PrimaryBiome.constantOutdoorTemperature == null,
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
            (VolatileSites.Contains(site) ? volatileRows : extra.Contains(site) ? supplement : rows).Add(new { site.Code, site.TileId, climate.Continentality, climate.AridityRatio,
                seasonal, outdoor, means });
        }
        StormFixtureBaseline.WriteJson($"contrast-{profile}.json", new {
            Profile = profile, WorldSeed = StormFixtureBaseline.DevWorldSeed,
            Coverage = StormFixtureBaseline.DevWorldCoverage, Census = census,
            Sites = extra.Select(StormFixtureSteps.ReadMetadata).ToArray(), Rows = supplement });
        StormFixtureBaseline.WriteJson($"volatile-{profile}.json", new {
            Profile = profile, WorldSeed = StormFixtureBaseline.DevWorldSeed,
            Coverage = StormFixtureBaseline.DevWorldCoverage, Candidates = volatility,
            Sites = VolatileSites.Select(StormFixtureSteps.ReadMetadata).ToArray(), Rows = volatileRows });
        StormFixtureBaseline.WriteJson($"temperature-{profile}.json", rows);
    }
}
