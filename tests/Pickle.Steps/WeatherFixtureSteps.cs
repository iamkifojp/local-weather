using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using LocalWeatherReleaseChecks;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

[PickleSteps]
public static class WeatherFixtureSteps
{
    [Given("I audit the fixed weather matrix tiles against their original climate criteria", TimeoutSeconds = 170)]
    public static async Task AuditWeatherFixtures(PickleContext ctx)
    {
        await ReleaseMatrixSteps.GenerateWorldAndStartColony(ctx, ElapsedWeatherMatrix.WorldSeed, () =>
        {
            PlanetLayer surface = Find.WorldGrid.Surface;
            Dictionary<string, PlanetTile> archetypes = [];
            List<(PlanetTile Tile, Tile Data, TileClimate Climate)> rainNorth = [];
            List<(PlanetTile Tile, TileClimate Climate)> rainSouth = [];
            List<(PlanetTile Tile, TileClimate Climate)> coldCoast = [];
            List<(PlanetTile Tile, TileClimate Climate)> desertCoast = [];
            List<(PlanetTile Tile, Tile Data, TileClimate Climate)> mixedSnow = [];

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
                float lat = Find.WorldGrid.LongLatOf(tile).y;

                if (settleable && data.PrimaryBiome == BiomeDefOf.TropicalRainforest && allowsRain &&
                    climate.Has(ClimateFields.MonsoonShare | ClimateFields.SeasonalTemperatures | ClimateFields.CoastalAnomaly) &&
                    climate.WinterMinimumCelsius >= 8f && climate.CoastalAnomaly >= 0f)
                {
                    rainNorth.Add((tile, data, climate));
                }

                if (settleable && lat < -8f && allowsRain &&
                    climate.Has(ClimateFields.MonsoonShare | ClimateFields.SeasonalTemperatures) &&
                    climate.MonsoonShare >= 0.45f && climate.WinterMinimumCelsius >= 5f)
                {
                    rainSouth.Add((tile, climate));
                }

                if (settleable && allowsFog && climate.Has(ClimateFields.CoastalAnomaly | ClimateFields.CoastalInfluence) &&
                    climate.CoastalAnomaly <= -0.5f && climate.AnnualMeanCelsius < 18f)
                {
                    coldCoast.Add((tile, climate));
                }

                if (data.PrimaryBiome == BiomeDefOf.Desert && !allowsFog &&
                    climate.Has(ClimateFields.CoastalAnomaly | ClimateFields.CoastalInfluence) &&
                    climate.CoastalAnomaly <= -0.4f)
                {
                    desertCoast.Add((tile, climate));
                }

                if (settleable && allowsRain &&
                    climate.Has(ClimateFields.MonsoonShare | ClimateFields.AnnualTemperature))
                {
                    float amp = Math.Abs(GenTemperature.SeasonalShiftAmplitudeAt(tile));
                    if (amp >= 4f && climate.AnnualMeanCelsius - amp <= -2f && climate.AnnualMeanCelsius + amp >= 12f)
                        mixedSnow.Add((tile, data, climate));
                }
            }

            var high = rainNorth.Where(c => c.Climate.MonsoonShare >= 0.60f).ToList();
            var low = rainNorth.Where(c => c.Climate.MonsoonShare <= 0.05f).ToList();
            var candidates = new Dictionary<string, HashSet<int>>
            {
                ["tropical_monsoon"] = high.Select(c => c.Tile.tileId).ToHashSet(),
                ["non_monsoon_control"] = low.Select(c => c.Tile.tileId).ToHashSet(),
                ["southern_monsoon"] = rainSouth.Select(c => c.Tile.tileId).ToHashSet(),
                ["cold_coast"] = coldCoast.Select(c => c.Tile.tileId).ToHashSet(),
                ["desert_coast"] = desertCoast.Select(c => c.Tile.tileId).ToHashSet(),
                ["mixed_snow_rain"] = mixedSnow.Select(c => c.Tile.tileId).ToHashSet(),
            };
            foreach (var (name, id, biome) in ElapsedWeatherMatrix.Sites)
            {
                PlanetTile original = new(id);
                bool valid = candidates[name].Contains(id);
                ReportFixture(name, original, valid);
            }

            // Keep an eligible member of the warm pair when selecting the other by closest rainfall.
            int fixedHigh = ElapsedWeatherMatrix.Sites[0].TileId;
            int fixedLow = ElapsedWeatherMatrix.Sites[1].TileId;
            if (candidates["tropical_monsoon"].Contains(fixedHigh))
                high.RemoveAll(c => c.Tile.tileId != fixedHigh);
            if (candidates["non_monsoon_control"].Contains(fixedLow))
                low.RemoveAll(c => c.Tile.tileId != fixedLow);

            float bestDiff = float.MaxValue;
            foreach (var h in high)
            {
                foreach (var l in low)
                {
                    float diff = Math.Abs(h.Climate.AnnualRainfallMm - l.Climate.AnnualRainfallMm);
                    if (diff < bestDiff)
                    {
                        bestDiff = diff;
                        archetypes["tropical_monsoon"] = h.Tile;
                        archetypes["non_monsoon_control"] = l.Tile;
                    }
                }
            }

            archetypes["southern_monsoon"] = rainSouth.OrderByDescending(c => c.Climate.MonsoonShare).First().Tile;
            archetypes["cold_coast"] = coldCoast.OrderBy(c => c.Climate.CoastalAnomaly).ThenBy(c => c.Climate.AnnualMeanCelsius).First().Tile;
            archetypes["desert_coast"] = desertCoast.OrderBy(c => c.Climate.CoastalAnomaly).First().Tile;
            archetypes["mixed_snow_rain"] = mixedSnow.OrderByDescending(c => c.Climate.MonsoonShare).First().Tile;

            foreach (var (name, id, _) in ElapsedWeatherMatrix.Sites)
            {
                if (!candidates[name].Contains(id))
                    ReportFixture(name + " replacement", archetypes[name], true);
            }

            return archetypes["tropical_monsoon"];
        });
    }

    private static void ReportFixture(string name, PlanetTile tile, bool eligible)
    {
        TileClimateReader.TryGetTileClimate(tile, out TileClimate climate);
        Log.Message($"[Local Weather fixture] {name}: tile {tile.tileId}, eligible={eligible}, " +
            $"{tile.Tile.PrimaryBiome.defName}, {Find.WorldGrid.LongLatOf(tile)}, {climate}, " +
            $"seasonal amplitude {Math.Abs(GenTemperature.SeasonalShiftAmplitudeAt(tile)):F2}.");
    }
}
