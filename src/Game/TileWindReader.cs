// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using Planetsmith.Generation;
using RimWorld.Planet;
using UnityEngine;

namespace PlanetsmithLocalWeather;

internal static class TileWindReader
{
    // On demand only. No wind state survives a selection, cache replacement or world change.
    internal static PrevailingWind? Read(PlanetTile tile)
    {
        if (!PlanetsmithClimateCache.IsValid || !TileClimateReader.TryGetTileClimate(tile, out var climate))
            return null;

        var layer = tile.Layer;
        Vector3 center = layer.GetTileCenter(tile);
        Vector3 toward = WindModel.PrevailingWind(center, layer.LongLatOf(tile), PlanetsmithClimateCache.StormTrack);
        if (!TrySourceHeading(layer, center, toward, out float heading))
            return null;

        // Project each adjacent center onto the tangent plane before comparing bearings.
        Vector3 normal = center.normalized;
        int count = layer.GetTileNeighborCount(tile);
        Span<WindNeighbor> neighbors = stackalloc WindNeighbor[6];
        if (count is < 0 or > 6)
            count = 0;
        for (int i = 0; i < count; i++)
        {
            PlanetTile other = layer.GetTileNeighbor(tile, i);
            Vector3 point = layer.GetTileCenter(other);
            Vector3 tangent = (point - normal * Vector3.Dot(point, normal)).normalized;
            neighbors[i] = new(other.tileId, Vector3.Dot(-toward, tangent), other.Tile.WaterCovered,
                other.Tile.elevation - tile.Tile.elevation);
        }
        return PrevailingWind.Evaluate(heading, neighbors[..count],
            climate.Has(ClimateFields.RainShadow) ? climate.RainShadow : null);
    }

    /// <summary>Bearing the prevailing wind blows from, in degrees clockwise from north. False at the poles.</summary>
    internal static bool TryGetFromHeading(PlanetTile tile, out float heading)
    {
        heading = float.NaN;
        if (!PlanetsmithClimateCache.IsValid || !TileClimateReader.TryGetRootSurface(tile, out _, out PlanetLayer? layer))
            return false;
        Vector3 center = layer.GetTileCenter(tile);
        Vector3 toward = WindModel.PrevailingWind(center, layer.LongLatOf(tile), PlanetsmithClimateCache.StormTrack);
        return TrySourceHeading(layer, center, toward, out heading);
    }

    internal static bool TrySourceHeading(PlanetLayer layer, Vector3 center, Vector3 toward, out float heading)
    {
        heading = float.NaN;
        if (!(toward.sqrMagnitude > 0f) || !float.IsFinite(toward.sqrMagnitude))
            return false;
        // Preserve Terrain's floating-point order close to a 22.5° boundary.
        heading = layer.GetHeadingFromTo(center, center - toward * layer.Radius * 0.01f);
        return float.IsFinite(heading);
    }
}
