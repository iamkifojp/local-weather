// SPDX-License-Identifier: GPL-3.0-or-later

using Planetsmith.Generation;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithLocalWeather;

internal static class PlanetsmithWorldInput
{
    private const ClimateFields Required = ClimateFields.AnnualRainfall | ClimateFields.AnnualTemperature |
        ClimateFields.SeasonalTemperatures | ClimateFields.Continentality | ClimateFields.Aridity |
        ClimateFields.RainShadow | ClimateFields.MonsoonStrength | ClimateFields.CoastalAnomaly;

    internal static bool TryRead(PlanetTile tile, out WorldInput input)
    {
        input = default;
        if (!TileClimateReader.TryGetRootSurface(tile, out var world, out var surface) ||
            surface.Tiles[tile.tileId] is not SurfaceTile data || data.PrimaryBiome == null ||
            !TileClimateReader.TryGetTileClimate(tile, out var climate) || !climate.Has(Required))
            return false;

        var position = surface.LongLatOf(tile);
        float belt = PlanetsmithClimateCache.StormTrack.BeltLatitude(position);
        // Respect the active provider even if another mod owns the seasonal swing.
        float amplitude = GenTemperature.SeasonalShiftAmplitudeAt(tile);
        if (!float.IsFinite(data.elevation) || !float.IsFinite(belt) || !float.IsFinite(amplitude) ||
            !float.IsFinite(position.x) || !float.IsFinite(position.y))
            return false;

        input = new(world.info.Seed, tile.tileId, position.x, position.y, belt,
            !data.WaterCovered, data.PrimaryBiome == BiomeDefOf.Ocean, data.elevation,
            (int)data.hilliness, data.PrimaryBiome.defName, climate.AnnualMeanCelsius,
            climate.AnnualRainfallMm, climate.WinterMinimumCelsius, climate.SummerMaximumCelsius,
            amplitude, climate.Continentality, climate.AridityRatio, climate.RainShadow,
            climate.MonsoonStrength, climate.CoastalAnomaly);
        return true;
    }
}
