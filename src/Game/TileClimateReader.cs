// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Planetsmith;
using Planetsmith.Generation;
using Planetsmith.Generation.Passes;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithLocalWeather;

internal static class TileClimateReader
{
    private sealed class Source(World world, float[] continentality, PlanetsmithWorldComponent parameters)
    {
        internal readonly System.WeakReference<World> World = new(world);
        internal readonly System.WeakReference<float[]> Continentality = new(continentality);
        internal readonly System.WeakReference<PlanetsmithWorldComponent> Parameters = new(parameters);
    }

    // Weak references let the game release the previous world and arrays even if nobody queries again.
    private static Source? source;

    /// <summary>Reads the active world's root surface on the main thread. Inspect Available before using fields.</summary>
    internal static bool TryGetTileClimate(PlanetTile tile, out TileClimate climate)
    {
        climate = default;
        if (!TryGetRootSurface(tile, out World? world, out PlanetLayer? surface) ||
            !PlanetsmithClimateCache.IsValid)
            return false;

        int tileId = tile.tileId;
        int tileCount = surface.TilesCount;

        float[]? continentality = PlanetsmithClimateCache.Continentality;
        Source? binding = continentality == null ? null : GetSource(world, continentality);
        if (binding == null || !binding.Parameters.TryGetTarget(out var parameters) ||
            surface.Tiles[tileId] is not { } data)
            return false;

        ClimateTuning? tuning = parameters.Settings?.tuning;
        ClimateFields available = ClimateFields.None;

        float rain = ReadValue(data.rainfall, 0f, float.MaxValue, ClimateFields.AnnualRainfall, ref available);
        float temperature = ReadValue(data.temperature, float.MinValue, float.MaxValue, ClimateFields.AnnualTemperature, ref available);
        float inland = ReadField(continentality, ClimateFields.Continentality);
        float aridity = ReadField(PlanetsmithClimateCache.AridityIndex, ClimateFields.Aridity, maximum: 3f);
        float shadow = ReadField(PlanetsmithClimateCache.RainShadow, ClimateFields.RainShadow);
        float coast = ReadField(PlanetsmithClimateCache.CoastalAnomaly, ClimateFields.CoastalAnomaly, minimum: -1f);
        float drainage = ReadField(PlanetsmithClimateCache.FlowAccumulation, ClimateFields.Drainage);
        float rawMonsoon = ReadField(PlanetsmithClimateCache.MonsoonStrength, ClimateFields.MonsoonStrength,
            maximum: float.MaxValue);

        float share = 0f;
        const ClimateFields shareInputs = ClimateFields.AnnualRainfall | ClimateFields.MonsoonStrength;
        if ((available & shareInputs) == shareInputs)
        {
            if (rain == 0f)
                available |= ClimateFields.MonsoonShare;
            else if (tuning != null && float.IsFinite(tuning.monsoonStrength) && tuning.monsoonStrength >= 0f)
            {
                float monsoonRain = MonsoonPass.RainfallAt(rawMonsoon, tuning);
                if (float.IsFinite(monsoonRain) && monsoonRain >= 0f)
                {
                    share = WeatherTendency.MonsoonShare(monsoonRain, rain);
                    available |= ClimateFields.MonsoonShare;
                }
            }
        }

        float winter = AtTile(PlanetsmithClimateCache.WinterMinimumTemperature);
        float summer = AtTile(PlanetsmithClimateCache.SummerMaximumTemperature);
        if (float.IsFinite(winter) && float.IsFinite(summer) && winter <= summer &&
            summer < GenerationContext.UNSET_SEASONAL_TEMPERATURE)
            available |= ClimateFields.SeasonalTemperatures;

        // The world's dial for coastal currents. Planetsmith stores the anomaly without it.
        float influence = ReadValue(tuning?.coastalInfluence ?? float.NaN, 0f, float.MaxValue,
            ClimateFields.CoastalInfluence, ref available);

        // Planetsmith replaces the arrays during generation and load. Verify the generation
        // again after taking the local references so a read cannot mix their values.
        if (available == ClimateFields.None || !IsCurrentCache(world, continentality))
            return false;

        source = binding;
        climate = new TileClimate(available, rain, temperature, inland, aridity, shadow, coast,
            drainage, rawMonsoon, share, winter, summer, influence);
        return true;

        float AtTile(float[]? values) => ReadArrayValue(values, tileCount, tileId);

        float ReadField(float[]? values, ClimateFields field, float minimum = 0f, float maximum = 1f) =>
            ReadValue(AtTile(values), minimum, maximum, field, ref available);
    }

    /// <summary>Reads just the two Planetsmith inputs needed by the outdoor temperature hook.</summary>
    internal static bool TryGetSwingInputs(PlanetTile tile, out float inland, out float aridity)
    {
        inland = aridity = 0f;
        if (!TryGetRootSurface(tile, out World? world, out PlanetLayer? surface) ||
            !PlanetsmithClimateCache.IsValid || surface.Tiles[tile.tileId] == null)
            return false;

        float[]? continentality = PlanetsmithClimateCache.Continentality;
        float[]? aridityIndex = PlanetsmithClimateCache.AridityIndex;
        if (continentality == null || aridityIndex == null)
            return false;

        int tileCount = surface.TilesCount;
        float inlandValue = ReadArrayValue(continentality, tileCount, tile.tileId);
        float aridityValue = ReadArrayValue(aridityIndex, tileCount, tile.tileId);
        if (!InRange(inlandValue, 0f, 1f) || !InRange(aridityValue, 0f, 3f))
            return false;

        Source? binding = GetSource(world, continentality);
        if (binding == null || !IsCurrentCache(world, continentality) ||
            !ReferenceEquals(aridityIndex, PlanetsmithClimateCache.AridityIndex))
            return false;

        source = binding;
        inland = inlandValue;
        aridity = aridityValue;
        return true;
    }

    /// <summary>Validates a tile against the active root surface without requiring a Planetsmith cache.</summary>
    internal static bool TryGetRootSurface(PlanetTile tile,
        [NotNullWhen(true)] out World? world, [NotNullWhen(true)] out PlanetLayer? surface)
    {
        world = null;
        surface = null;
        if (!UnityData.IsInMainThread || !tile.Valid)
            return false;

        world = Find.World;
        surface = world?.grid?.Surface;
        return world != null && surface is { IsRootSurface: true } && IsCurrentWorld(world) &&
            tile.tileId < surface.TilesCount && tile.tileId < surface.Tiles.Count && IsOnSurface(tile, surface);
    }

    private static bool IsCurrentWorld(World world) => ReferenceEquals(world, Find.World) &&
        (Current.CreatingWorld is not { } creating || ReferenceEquals(world, creating));

    private static bool IsCurrentCache(World world, float[]? continentality) =>
        PlanetsmithClimateCache.IsValid && ReferenceEquals(continentality, PlanetsmithClimateCache.Continentality) &&
        IsCurrentWorld(world);

    private static bool IsOnSurface(PlanetTile tile, PlanetLayer surface)
    {
        try
        {
            return ReferenceEquals(tile.Layer, surface);
        }
        catch (KeyNotFoundException)
        {
            // PlanetTile.Valid only checks the tile index. Layer can refer to a missing layer ID.
            return false;
        }
    }

    private static Source? GetSource(World world, float[] continentality)
    {
        if (source is { } previous && previous.Continentality.TryGetTarget(out var previousArray) &&
            ReferenceEquals(continentality, previousArray))
        {
            return previous.World.TryGetTarget(out var previousWorld) && ReferenceEquals(world, previousWorld)
                ? previous
                : null;
        }

        var parameters = world.GetComponent<PlanetsmithWorldComponent>();
        return parameters == null ? null : new Source(world, continentality, parameters);
    }

    private static float ReadValue(float value, float minimum, float maximum, ClimateFields field, ref ClimateFields available)
    {
        if (!InRange(value, minimum, maximum))
            return 0f;

        available |= field;
        return value;
    }

    private static bool InRange(float value, float minimum, float maximum) =>
        float.IsFinite(value) && value >= minimum && value <= maximum;

    private static float ReadArrayValue(float[]? values, int tileCount, int tileId) =>
        values?.Length == tileCount ? values[tileId] : float.NaN;
}
