// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Planetsmith.Generation;
using Planetsmith.Generation.Passes;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Read-only climate adapter for Real Earth (Worldbuilder), which stores its terrain without filling
/// <see cref="PlanetsmithClimateCache"/>. No assembly reference to Real Earth or Worldbuilder is needed.
/// Never writes to Planetsmith's cache or to any world tile.
/// </summary>
internal sealed class RealEarthClimate
{
    private const string ComponentTypeName = "RealEarth.WorldComponent_RealEarthClimate";
    private const float MonsoonPeakLatitude = 18f;
    private const float MonsoonLatitudeSpread = 13f;
    private const float MonsoonMinLatitudeFactor = 0.01f;
    private const float MonsoonFullContrastSwing = 7f;
    private const float MonsoonMoistureReach = 18f;
    private const float MonsoonRainfallMm = 1400f;
    private const float EvaporationPerDegree = 58.93f;
    private const float MinimumEvaporation = 60f;
    private const float MaximumAridityIndex = 3f;
    private const float MaximumBiotemperature = 30f;

    private static Type? cachedComponentType;
    private static PropertyInfo? cachedActiveProperty;
    private static RealEarthClimate? cached;

    private readonly System.WeakReference<World> worldRef;
    private readonly System.WeakReference<WorldComponent> componentRef;
    private readonly int tileCount;
    private readonly TileScale tileScale;
    private readonly bool useMeasuredSea;
    private readonly double seaSpreadC;
    private ushort[]? coastDistance;

    internal bool UsesMeasuredSea => useMeasuredSea;
    internal double SeaSpreadC => seaSpreadC;

    private RealEarthClimate(World world, WorldComponent component, PlanetLayer surface, TileScale tileScale)
    {
        worldRef = new(world);
        componentRef = new(component);
        tileCount = surface.TilesCount;
        this.tileScale = tileScale;
        List<Tile> tiles = surface.Tiles;
        useMeasuredSea = EarthSeaTable.IsEvenSea(
            tileCount,
            i => tiles[i] != null && IsOcean(tiles[i]),
            i => surface.LongLatOf(new PlanetTile(i, surface)).y,
            i => tiles[i]?.temperature ?? double.NaN,
            out seaSpreadC);
        if (useMeasuredSea)
            Log.Message($"[Local Weather] Real Earth sea temperatures are even along latitudes (mean spread {seaSpreadC:F2} C); using the measured ERA5 sea table for 1.2 weather.");
        else
            Log.Message($"[Local Weather] Real Earth sea temperatures vary along latitudes (mean spread {seaSpreadC:F2} C); keeping the planet's own sea temperatures.");
    }

    /// <summary>
    /// Finds an active Real Earth climate component on <paramref name="world"/> and returns a stable
    /// per-world instance. Returns false with a plain reason if absent, unreadable, or inactive.
    /// </summary>
    internal static bool TryGet(World? world, PlanetLayer? surface, [NotNullWhen(true)] out RealEarthClimate? climate, out string why)
    {
        climate = null;
        why = "this world has no Planetsmith climate";
        if (world == null || surface is not { IsRootSurface: true } || world.components == null)
            return false;

        WorldComponent? component = null;
        for (int i = 0; i < world.components.Count; i++)
        {
            WorldComponent candidate = world.components[i];
            if (candidate != null && candidate.GetType().FullName == ComponentTypeName)
            {
                component = candidate;
                break;
            }
        }
        if (component == null)
            return false;

        Type type = component.GetType();
        if (!ReferenceEquals(cachedComponentType, type))
        {
            cachedComponentType = type;
            cachedActiveProperty = type.GetProperty("Active", BindingFlags.Instance | BindingFlags.Public);
        }
        if (cachedActiveProperty == null || cachedActiveProperty.PropertyType != typeof(bool))
        {
            why = "Real Earth climate Active property could not be read";
            return false;
        }
        if (cachedActiveProperty.GetValue(component) is not true)
        {
            why = "Real Earth climate is not active yet";
            return false;
        }

        int count = surface.TilesCount;
        if (cached is { } existing &&
            existing.tileCount == count &&
            existing.worldRef.TryGetTarget(out World? prevWorld) && ReferenceEquals(prevWorld, world) &&
            existing.componentRef.TryGetTarget(out WorldComponent? prevComp) && ReferenceEquals(prevComp, component))
        {
            climate = existing;
            why = string.Empty;
            return true;
        }

        cached = climate = new RealEarthClimate(world, component, surface, TileScale.Of(surface));
        why = string.Empty;
        return true;
    }

    internal static bool IsOcean(Tile tile) => tile.PrimaryBiome == BiomeDefOf.Ocean;
    internal static bool IsLake(Tile tile) => tile.PrimaryBiome == BiomeDefOf.Lake;
    internal static bool IsSeaIce(Tile tile) => tile.PrimaryBiome == BiomeDefOf.SeaIce;
    internal static bool IsLand(Tile tile) => !tile.WaterCovered && !IsOcean(tile) && !IsLake(tile) && !IsSeaIce(tile);

    private static double Height(float elevation) => Mathf.RoundToInt(elevation + 8192f) - 8192;

    private bool TrySeasonal(PlanetLayer surface, int id, Vector2 at, out double winter, out double summer)
    {
        winter = summer = 0;
        Tile? tile = surface.Tiles[id];
        if (tile?.PrimaryBiome == null || !float.IsFinite(at.x + at.y + tile.elevation + tile.temperature))
            return false;

        if (useMeasuredSea && IsOcean(tile))
        {
            (winter, summer) = EarthSeaTable.Default.Sample(at.x, at.y);
            return double.IsFinite(winter) && double.IsFinite(summer);
        }

        double amp;
        if (IsOcean(tile) || IsLake(tile))
            amp = 3.0 + 19.0 * Math.Abs((double)at.y) / 90.0;
        else
            amp = Math.Abs((double)GenTemperature.SeasonalShiftAmplitudeAt(new PlanetTile(id, surface)));

        if (!double.IsFinite(amp))
            return false;

        double mean = tile.temperature;
        winter = mean - amp;
        summer = mean + amp;
        return true;
    }

    internal bool CopyBatch(PlanetLayer surface, ref AtmosphereTiles? tiles, ref int start, int limit, out string why)
    {
        why = "Real Earth climate is incomplete";
        int count = surface.TilesCount;
        if (surface.Tiles.Count != count)
            return false;

        tiles ??= new(
            new double[count], new double[count], new bool[count], new bool[count],
            new double[count], new double[count], new double[count],
            new double[360], new double[360]);

        if (tiles.LatitudeDeg.Length != count)
            return false;

        int end = start + Math.Min(limit, count - start);
        for (int i = start; i < end; i++)
        {
            Tile? tile = surface.Tiles[i];
            Vector2 at = surface.LongLatOf(new PlanetTile(i, surface));
            if (tile == null || !TrySeasonal(surface, i, at, out double winter, out double summer))
            {
                why = $"tile {i} has a missing value";
                return false;
            }
            (tiles.LongitudeDeg[i], tiles.LatitudeDeg[i], tiles.ElevationM[i]) = (at.x, at.y, Height(tile.elevation));
            (tiles.WinterC[i], tiles.SummerC[i]) = (winter, summer);
            (tiles.IsLand[i], tiles.IsOcean[i]) = (IsLand(tile), IsOcean(tile));
        }
        start = end;
        why = string.Empty;
        return true;
    }

    private void EnsureCoastDistance(PlanetLayer surface)
    {
        if (coastDistance != null)
            return;

        List<Tile> tiles = surface.Tiles;
        int count = tiles.Count;
        int[] distance = new int[count];
        Queue<int> frontier = new();
        for (int id = 0; id < count; id++)
        {
            distance[id] = -1;
            if (tiles[id].elevation <= 0f)
            {
                distance[id] = 0;
                frontier.Enqueue(id);
            }
        }

        List<PlanetTile> neighbors = [];
        while (frontier.Count > 0)
        {
            int current = frontier.Dequeue();
            surface.GetTileNeighbors(current, neighbors);
            for (int n = 0; n < neighbors.Count; n++)
            {
                int neighborId = neighbors[n].tileId;
                if (neighborId < 0 || neighborId >= count || distance[neighborId] != -1)
                    continue;
                distance[neighborId] = distance[current] + 1;
                frontier.Enqueue(neighborId);
            }
        }

        int unreached = Mathf.CeilToInt(tileScale.TilesAt(ContinentalityPass.FULLY_CONTINENTAL_DISTANCE));
        ushort[] result = new ushort[count];
        for (int id = 0; id < count; id++)
        {
            if (tiles[id].elevation <= 0f)
                continue;
            int d = distance[id] < 0 ? unreached : distance[id];
            result[id] = (ushort)Math.Min(ushort.MaxValue, d);
        }
        coastDistance = result;
    }

    internal float ContinentalityAt(PlanetLayer surface, int id)
    {
        EnsureCoastDistance(surface);
        if (surface.Tiles[id].elevation <= 0f)
            return 0f;
        return Mathf.Clamp01(tileScale.DistanceTo(coastDistance![id]) / ContinentalityPass.FULLY_CONTINENTAL_DISTANCE);
    }

    private static float AridityAt(Tile tile)
    {
        if (tile.elevation <= 0f)
            return MaximumAridityIndex;
        float bio = Mathf.Clamp(tile.temperature, 0f, MaximumBiotemperature);
        float evap = Mathf.Max(MinimumEvaporation, EvaporationPerDegree * bio);
        return Mathf.Clamp(tile.rainfall / evap, 0f, MaximumAridityIndex);
    }

    private float MonsoonAt(PlanetLayer surface, int id, Vector2 at, double winter, double summer)
    {
        Tile tile = surface.Tiles[id];
        if (tile.elevation <= 0f)
            return 0f;
        float latFactor = ClimateMath.Gaussian(Mathf.Abs(at.y), MonsoonPeakLatitude, MonsoonLatitudeSpread);
        if (latFactor <= MonsoonMinLatitudeFactor)
            return 0f;
        EnsureCoastDistance(surface);
        float swing = (float)((summer - winter) * 0.5);
        float contrast = Mathf.Clamp01(swing / MonsoonFullContrastSwing);
        float moistureAccess = Mathf.Clamp01(1f - tileScale.DistanceTo(coastDistance![id]) / MonsoonMoistureReach);
        float strength = latFactor * contrast * moistureAccess;
        // Real Earth's rainfall already includes the monsoon, so apply MonsoonPass's HasOwnRainfall cap.
        strength = Mathf.Min(strength, tile.rainfall / MonsoonRainfallMm);
        return Mathf.Max(0f, strength);
    }

    internal bool TryPlace(PlanetLayer surface, PlanetTile tile, out AtmospherePlace place)
    {
        place = default;
        int id = tile.tileId;
        if (id < 0 || id >= surface.TilesCount || id >= surface.Tiles.Count)
            return false;
        Tile? data = surface.Tiles[id];
        if (data?.PrimaryBiome == null)
            return false;
        Vector2 at = surface.LongLatOf(tile);
        if (!float.IsFinite(at.x + at.y + data.elevation + data.temperature + data.rainfall) ||
            !TrySeasonal(surface, id, at, out double winter, out double summer))
            return false;

        float inland = ContinentalityAt(surface, id);
        float damp = AridityAt(data);
        float monsoon = MonsoonAt(surface, id, at, winter, summer);
        int rain = Math.Clamp(Mathf.RoundToInt(data.rainfall), 0, ushort.MaxValue);
        place = new(at.x, at.y, Height(data.elevation), winter, summer, rain, damp, inland, monsoon);
        return true;
    }

    internal bool TryNearby(PlanetLayer surface, PlanetTile tile, out int hills, out List<NearbyTile> nearby)
    {
        (hills, nearby) = (0, []);
        int id = tile.tileId;
        if (surface.Tiles.Count != surface.TilesCount || id < 0 || id >= surface.TilesCount ||
            surface.Tiles[id] is not { } originTile)
            return false;

        hills = (int)originTile.hilliness;
        HashSet<int> seen = [id];
        List<PlanetTile> edge = [tile], around = [];
        for (int steps = 1; steps <= 3; steps++)
        {
            List<PlanetTile> next = [];
            foreach (PlanetTile from in edge)
            {
                surface.GetTileNeighbors(from, around);
                foreach (PlanetTile near in around)
                {
                    int n = near.tileId;
                    if (!seen.Add(n))
                        continue;
                    if (n < 0 || n >= surface.TilesCount || surface.Tiles[n] is not { } data)
                        return false;
                    Vector2 at = surface.LongLatOf(near);
                    if (!TrySeasonal(surface, n, at, out double winter, out double summer))
                        return false;
                    nearby.Add(new(at.x, at.y, Height(data.elevation), (int)data.hilliness, data.WaterCovered,
                        winter, summer, steps));
                    next.Add(near);
                }
            }
            edge = next;
        }
        return true;
    }

    internal void SurveyBatch(PlanetLayer surface, PlanetCells cells, ref int nextTile, int limit)
    {
        int count = surface.TilesCount;
        int end = Math.Min(count, nextTile + limit);
        for (int i = nextTile; i < end; i++)
        {
            Tile? tile = surface.Tiles[i];
            if (tile == null)
                continue;
            Vector2 at = surface.LongLatOf(new PlanetTile(i, surface));
            if (!TrySeasonal(surface, i, at, out double winter, out double summer))
                continue;
            bool sea = tile.WaterCovered;
            double damp = sea ? 1.2 : AridityAt(tile);
            double inland = sea ? 0 : ContinentalityAt(surface, i);
            double monsoon = sea ? 0 : MonsoonAt(surface, i, at, winter, summer);
            cells.Add(at.x, at.y, sea ? 0 : tile.elevation, winter, summer, damp, inland, monsoon);
        }
        nextTile = end;
    }
}
