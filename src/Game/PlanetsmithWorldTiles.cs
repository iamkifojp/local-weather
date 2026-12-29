// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Planetsmith.Generation;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Copies what the new weather needs from a Planetsmith world. Every value is rounded the way a save rounds it, so a
/// loaded game has the same weather as before.
/// </summary>
internal static class PlanetsmithWorldTiles
{
    private const float Unset = 999f;
    private const ClimateFields Required = ClimateFields.AnnualRainfall | ClimateFields.SeasonalTemperatures |
        ClimateFields.Continentality | ClimateFields.Aridity | ClimateFields.MonsoonStrength;

    /// <summary>The whole surface. Main thread only. On failure, why says what is missing.</summary>
    internal static bool TryCopy([NotNullWhen(true)] out AtmosphereTiles? tiles, out string why)
    {
        tiles = null;
        int start = 0;
        if (CopyBatch(ref tiles, ref start, int.MaxValue, out why) && tiles != null)
            return true;
        tiles = null;
        return false;
    }

    // The landing screen spreads its read over frames. Game loading still copies in one pass.
    internal static bool CopyBatch(ref AtmosphereTiles? tiles, ref int start, int limit, out string why)
    {
        why = "this world has no Planetsmith climate";
        if (!TileClimateReader.TryGetRootSurface(new PlanetTile(0), out _, out var surface) || !PlanetsmithClimateCache.IsValid)
            return false;
        int count = surface.TilesCount;
        float[]? winter = PlanetsmithClimateCache.WinterMinimumTemperature, summer = PlanetsmithClimateCache.SummerMaximumTemperature;
        if (winter?.Length != count || summer?.Length != count || surface.Tiles.Count != count)
            return false;

        if (tiles == null)
        {
            if (PlanetsmithClimateCache.StormTrack is not { North.Length: 360, South.Length: 360 } rawTrack)
            {
                why = "the storm track is missing";
                return false;
            }
            StormTrack track = TileWindFactor.SavedTrack(rawTrack);
            tiles = new(new double[count], new double[count], new bool[count], new bool[count], new double[count],
                new double[count], new double[count], Array.ConvertAll(track.North, v => (double)v),
                Array.ConvertAll(track.South, v => (double)v));
        }
        if (tiles.LatitudeDeg.Length != count)
            return false;
        int end = start + Math.Min(limit, count - start);
        for (int i = start; i < end; i++)
        {
            var tile = surface.Tiles[i];
            Vector2 at = surface.LongLatOf(new PlanetTile(i));
            if (tile?.PrimaryBiome == null || !float.IsFinite(at.x + at.y + tile.elevation + winter[i] + summer[i]) ||
                Math.Abs(winter[i]) >= Unset || Math.Abs(summer[i]) >= Unset)
            {
                why = $"tile {i} has a missing value";
                return false;
            }
            (tiles.LongitudeDeg[i], tiles.LatitudeDeg[i], tiles.ElevationM[i]) = (at.x, at.y, Height(tile.elevation));
            (tiles.WinterC[i], tiles.SummerC[i]) = (RegionalWind.QuantizeHalf(winter[i]), RegionalWind.QuantizeHalf(summer[i]));
            (tiles.IsLand[i], tiles.IsOcean[i]) = (!tile.WaterCovered, tile.PrimaryBiome == BiomeDefOf.Ocean);
        }
        start = end;
        return true;
    }

    /// <summary>One colony's site. Main thread only.</summary>
    internal static bool TryPlace(PlanetTile tile, out AtmospherePlace place)
    {
        place = default;
        if (!TileClimateReader.TryGetRootSurface(tile, out _, out var surface) ||
            !TileClimateReader.TryGetTileClimate(tile, out var climate) || !climate.Has(Required) ||
            !float.IsFinite(surface.Tiles[tile.tileId].elevation))
            return false;
        Vector2 at = surface.LongLatOf(tile);
        place = new(at.x, at.y, Height(surface.Tiles[tile.tileId].elevation), RegionalWind.QuantizeHalf(climate.WinterMinimumCelsius),
            RegionalWind.QuantizeHalf(climate.SummerMaximumCelsius), Math.Clamp(Mathf.RoundToInt(climate.AnnualRainfallMm), 0, ushort.MaxValue),
            RegionalWind.QuantizeHalf(climate.AridityRatio), RegionalWind.QuantizeHalf(climate.Continentality),
            RegionalWind.QuantizeHalf(climate.MonsoonStrength));
        return true;
    }

    /// <summary>One colony's site and what its surroundings do to the wind. Main thread only.</summary>
    internal static bool TrySite(PlanetTile tile, out AtmospherePlace place, [NotNullWhen(true)] out AtmosphereLocalWind? local)
    {
        local = null;
        if (!TryPlace(tile, out place) || !TryNearby(tile, out int hills, out var nearby))
            return false;
        local = new(place, hills, nearby);
        return true;
    }

    /// <summary>The colony's own hills and every tile within three steps, nearest first. Main thread only.</summary>
    internal static bool TryNearby(PlanetTile tile, out int hills, out List<NearbyTile> nearby)
    {
        (hills, nearby) = (0, []);
        float[]? winter = PlanetsmithClimateCache.WinterMinimumTemperature, summer = PlanetsmithClimateCache.SummerMaximumTemperature;
        if (!TileClimateReader.TryGetRootSurface(tile, out _, out var surface) || !PlanetsmithClimateCache.IsValid ||
            surface.Tiles.Count != surface.TilesCount || tile.tileId < 0 || tile.tileId >= surface.TilesCount ||
            surface.Tiles[tile.tileId] is not { } originTile ||
            winter?.Length != surface.TilesCount || summer?.Length != surface.TilesCount)
            return false;
        hills = (int)originTile.hilliness;
        HashSet<int> seen = [tile.tileId];
        List<PlanetTile> edge = [tile], around = [];
        for (int steps = 1; steps <= 3; steps++)
        {
            List<PlanetTile> next = [];
            foreach (PlanetTile from in edge)
            {
                surface.GetTileNeighbors(from, around);
                foreach (PlanetTile near in around)
                {
                    int i = near.tileId;
                    if (!seen.Add(i))
                        continue;
                    if (i < 0 || i >= surface.TilesCount || surface.Tiles[i] is not { } data)
                        return false;
                    Vector2 at = surface.LongLatOf(near);
                    if (!float.IsFinite(at.x + at.y + data.elevation + winter[i] + summer[i]) ||
                        Math.Abs(winter[i]) >= Unset || Math.Abs(summer[i]) >= Unset)
                        return false;
                    nearby.Add(new(at.x, at.y, Height(data.elevation), (int)data.hilliness, data.WaterCovered,
                        RegionalWind.QuantizeHalf(winter[i]), RegionalWind.QuantizeHalf(summer[i]), steps));
                    next.Add(near);
                }
            }
            edge = next;
        }
        return true;
    }

    private static double Height(float elevation) => Mathf.RoundToInt(elevation + 8192f) - 8192;
}
