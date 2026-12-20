// SPDX-License-Identifier: GPL-3.0-or-later

using Planetsmith;
using Planetsmith.Generation;
using Planetsmith.Generation.Passes;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Reads the storm inputs for one tile from its own fields and immediate neighbours. Every value is rounded to the
/// precision the save keeps, so a new world and its reload classify alike. Works without a map.
/// </summary>
internal static class TileStormReader
{
    internal static bool TryRead(PlanetTile tile, out StormRegionInputs inputs, out StormSite site)
    {
        inputs = default;
        site = default;
        const ClimateFields needed = ClimateFields.AnnualRainfall | ClimateFields.Continentality |
            ClimateFields.Aridity | ClimateFields.SeasonalTemperatures;
        if (!TileClimateReader.TryGetTileClimate(tile, out TileClimate climate) || !climate.Has(needed) ||
            !TileClimateReader.TryGetRootSurface(tile, out World? world, out PlanetLayer? surface) ||
            surface.Tiles[tile.tileId] is not { WaterCovered: false, PrimaryBiome: not null } data)
            return false;

        StormTrack track = TileWindFactor.SavedTrack(PlanetsmithClimateCache.StormTrack);
        Vector2 longLat = surface.LongLatOf(tile);
        Vector3 center = surface.GetTileCenter(tile);
        Vector3 toward = WindModel.PrevailingWind(center, longLat, track);
        bool windy = toward.sqrMagnitude > 0f && float.IsFinite(toward.sqrMagnitude);
        Vector3 normal = center.normalized;

        // Best-aligned upwind neighbour, ties to the lower ID, as for regional wind. The east ocean is judged
        // separately, so a west ocean upwind of a narrow peninsula never supplies a cyclone's sea temperature.
        BiomeDef? upwindBiome = null;
        int upwind = -1;
        float best = 0f, eastSummer = float.NaN;
        bool east = false;
        for (int i = 0; i < surface.GetTileNeighborCount(tile); i++)
        {
            PlanetTile other = surface.GetTileNeighbor(tile, i);
            BiomeDef? biome = surface.Tiles[other.tileId].PrimaryBiome;
            Vector3 point = surface.GetTileCenter(other);
            if (biome == BiomeDefOf.Ocean && surface.GetHeadingFromTo(center, point) is >= 30f and <= 150f)
            {
                east = true;
                float summer = OceanSummer(other.tileId);
                if (!(eastSummer >= summer) && float.IsFinite(summer)) eastSummer = summer;
            }
            if (!windy) continue;
            float alignment = Vector3.Dot(-toward, (point - normal * Vector3.Dot(point, normal)).normalized);
            if (alignment > 0f && (upwind < 0 || alignment > best || (alignment == best && other.tileId < upwind)))
            {
                best = alignment;
                upwind = other.tileId;
                upwindBiome = biome;
            }
        }

        // The save keeps rainfall as a whole number. Round it the way the game does before using it.
        float rain = Mathf.Clamp(Mathf.RoundToInt(climate.AnnualRainfallMm), 0, ushort.MaxValue);
        float share = float.NaN;
        if (climate.Has(ClimateFields.MonsoonShare) &&
            world.GetComponent<PlanetsmithWorldComponent>()?.Settings?.tuning is { } tuning)
            share = WeatherTendency.MonsoonShare(
                MonsoonPass.RainfallAt(RegionalWind.QuantizeHalf(climate.MonsoonStrength), tuning), rain);

        inputs = new(track.BeltLatitude(longLat), RegionalWind.QuantizeHalf(climate.Continentality),
            RegionalWind.QuantizeHalf(climate.WinterMinimumCelsius), RegionalWind.QuantizeHalf(climate.SummerMaximumCelsius),
            RegionalWind.QuantizeHalf(climate.AridityRatio), share,
            climate.Has(ClimateFields.RainShadow) ? RegionalWind.QuantizeHalf(climate.RainShadow) : float.NaN,
            upwind < 0 ? null : upwindBiome == BiomeDefOf.Ocean,
            upwind < 0 ? null : upwindBiome?.defName is "Desert" or "ExtremeDesert",
            east, eastSummer, Supported(tile, data, rain))
            { Desert = data.PrimaryBiome.defName is "Desert" or "ExtremeDesert" };
        site = StormSite.At(longLat.x, longLat.y);
        return true;
    }

    private static float OceanSummer(int id) =>
        PlanetsmithClimateCache.SummerMaximumTemperature is { } summer && id < summer.Length &&
        summer[id] < GenerationContext.UNSET_SEASONAL_TEMPERATURE ? RegionalWind.QuantizeHalf(summer[id]) : float.NaN;

    /// <summary>Families this biome can show with the installed weathers. Live conditions are checked again on entry.</summary>
    private static StormPotential Supported(PlanetTile tile, Tile data, float rainfall)
    {
        StormPotential supported = StormPotential.None;
        if (Weight(StormWeather.RainyThunderstorm) > 0) supported |= StormPotential.Thunder;
        if (Weight(StormWeather.Rain) > 0)
        {
            supported |= StormPotential.Monsoon | StormPotential.MarineRain;
            if ((supported & StormPotential.Thunder) != 0) supported |= StormPotential.Squall;
        }
        if (Allows(StormWeather.SnowGentle) && Allows(StormWeather.SnowHard))
            supported |= StormPotential.CoastalSnow | StormPotential.InlandSnow;
        if (Allows(StormWeather.Blizzard)) supported |= StormPotential.Blizzard;
        // A tile feature can rule it out. The rainy thunderstorm then takes its place.
        if (KnownWeather.HasTorrentialRain(data.PrimaryBiome) && Weight(StormWeather.TorrentialRain) > 0) supported |= StormPotential.Torrential;
        if (Allows(StormWeather.Sandstorm)) supported |= StormPotential.Dust;
        if (Allows(StormWeather.DryThunderstorm)) supported |= StormPotential.DryLightning;
        if (Allows(StormWeather.Clear)) supported |= StormPotential.Settled;
        return supported;

        bool Allows(StormWeather weather) => Weight(weather) > 0;
        float Weight(StormWeather weather) => KnownWeather.ForStage(weather) is { } def &&
            data.PrimaryBiome.baseWeatherCommonalities is { } records ?
            TileRain.BaseWeight(tile, data, records, KnownWeather.AskFor(def, data.PrimaryBiome), rainfall) : 0f;
    }
}
