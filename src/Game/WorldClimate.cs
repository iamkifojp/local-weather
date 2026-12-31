// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Planetsmith.Generation;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Neutral climate facade for 1.2 weather. Passes Planetsmith's cache through unchanged when valid,
/// and falls back to <see cref="RealEarthClimate"/> for Real Earth (Worldbuilder) worlds.
/// Never touches Planetsmith's cache or 1.1 readers.
/// </summary>
internal static class WorldClimate
{
    /// <summary>Stable per-world identity token for change detection in caches and world layers.</summary>
    internal static object? Identity(World? world)
    {
        if (world == null)
            return null;
        if (PlanetsmithClimateCache.IsValid)
            return (object?)PlanetsmithClimateCache.Continentality ?? PlanetsmithClimateCache.StormTrack;
        if (world.grid?.Surface is { IsRootSurface: true } surface &&
            RealEarthClimate.TryGet(world, surface, out RealEarthClimate? earth, out _))
            return earth;
        return null;
    }

    /// <summary>The whole surface. Main thread only. On failure, <paramref name="why"/> says what is missing.</summary>
    internal static bool TryCopy([NotNullWhen(true)] out AtmosphereTiles? tiles, out string why)
    {
        tiles = null;
        int start = 0;
        if (CopyBatch(ref tiles, ref start, int.MaxValue, out why) && tiles != null)
            return true;
        tiles = null;
        return false;
    }

    internal static bool CopyBatch(ref AtmosphereTiles? tiles, ref int start, int limit, out string why)
    {
        why = "this world has no Planetsmith climate";
        if (!TileClimateReader.TryGetRootSurface(new PlanetTile(0), out World? world, out PlanetLayer? surface))
            return false;
        if (PlanetsmithClimateCache.IsValid)
            return PlanetsmithWorldTiles.CopyBatch(ref tiles, ref start, limit, out why);
        if (RealEarthClimate.TryGet(world, surface, out RealEarthClimate? earth, out why))
            return earth.CopyBatch(surface, ref tiles, ref start, limit, out why);
        return false;
    }

    /// <summary>One colony's site. Main thread only.</summary>
    internal static bool TryPlace(PlanetTile tile, out AtmospherePlace place)
    {
        place = default;
        if (!TileClimateReader.TryGetRootSurface(tile, out World? world, out PlanetLayer? surface))
            return false;
        if (PlanetsmithClimateCache.IsValid)
            return PlanetsmithWorldTiles.TryPlace(tile, out place);
        return RealEarthClimate.TryGet(world, surface, out RealEarthClimate? earth, out _) &&
            earth.TryPlace(surface, tile, out place);
    }

    /// <summary>The colony's own hills and every tile within three steps, nearest first. Main thread only.</summary>
    internal static bool TryNearby(PlanetTile tile, out int hills, out List<NearbyTile> nearby)
    {
        (hills, nearby) = (0, []);
        if (!TileClimateReader.TryGetRootSurface(tile, out World? world, out PlanetLayer? surface))
            return false;
        if (PlanetsmithClimateCache.IsValid)
            return PlanetsmithWorldTiles.TryNearby(tile, out hills, out nearby);
        return RealEarthClimate.TryGet(world, surface, out RealEarthClimate? earth, out _) &&
            earth.TryNearby(surface, tile, out hills, out nearby);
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

    /// <summary>Reads a batch of tiles for the world-map cloud grid. Returns true once finished.</summary>
    internal static bool SurveyBatch(PlanetLayer surface, PlanetCells cells, ref int nextTile, int limit)
    {
        int count = surface.TilesCount;
        if (nextTile >= count)
            return true;

        if (PlanetsmithClimateCache.IsValid)
        {
            float[]? winter = PlanetsmithClimateCache.WinterMinimumTemperature, summer = PlanetsmithClimateCache.SummerMaximumTemperature;
            float[]? damp = PlanetsmithClimateCache.AridityIndex, inland = PlanetsmithClimateCache.Continentality, monsoon = PlanetsmithClimateCache.MonsoonStrength;
            if (winter?.Length != count || summer?.Length != count || damp?.Length != count || inland?.Length != count || monsoon?.Length != count)
                throw new InvalidOperationException("The planet's climate is incomplete.");
            int end = Math.Min(count, nextTile + limit);
            for (int i = nextTile; i < end; i++)
            {
                Tile tile = surface.Tiles[i];
                if (!float.IsFinite(tile.elevation + winter[i] + summer[i]))
                    continue;
                Vector2 at = surface.LongLatOf(new PlanetTile(i));
                bool sea = tile.WaterCovered;
                float Land(float value, float seaValue) => tile.WaterCovered || !float.IsFinite(value) ? seaValue : Mathf.Max(0f, value);
                cells.Add(at.x, at.y, sea ? 0 : tile.elevation, winter[i], summer[i], Land(damp[i], 1.2f), Land(inland[i], 0f), Land(monsoon[i], 0f));
            }
            nextTile = end;
        }
        else if (RealEarthClimate.TryGet(Find.World, surface, out RealEarthClimate? earth, out _))
        {
            earth.SurveyBatch(surface, cells, ref nextTile, limit);
        }
        else
        {
            throw new InvalidOperationException("The planet's climate is incomplete.");
        }

        if (nextTile < count)
            return false;
        cells.Finish();
        return true;
    }

    /// <summary>Inputs for <see cref="TemperatureExtremes"/> on a Real Earth world when 1.2 is active.</summary>
    internal static bool TryRealEarthExtremes(PlanetTile tile, [NotNullWhen(true)] out World? world,
        [NotNullWhen(true)] out object? identity, out float beltLatitude, out float continentality)
    {
        world = null;
        identity = null;
        beltLatitude = 0f;
        continentality = 0f;
        if (PlanetsmithClimateCache.IsValid ||
            !TileClimateReader.TryGetRootSurface(tile, out world, out PlanetLayer? surface) ||
            surface.Tiles[tile.tileId] is not { WaterCovered: false } ||
            !RealEarthClimate.TryGet(world, surface, out RealEarthClimate? earth, out _))
            return false;

        identity = earth;
        beltLatitude = surface.LongLatOf(tile).y;
        continentality = earth.ContinentalityAt(surface, tile.tileId);
        return true;
    }
}
