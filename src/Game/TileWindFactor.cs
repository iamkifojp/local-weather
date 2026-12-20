// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Runtime.CompilerServices;
using Planetsmith;
using Planetsmith.Generation;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Works out the regional wind factor for a map's tile at a tick. Inputs are rounded to the precision Planetsmith
/// saves, so the factor is the same before landing, after landing and after reload. Nothing is saved and no random
/// numbers are drawn. The strength comes from the player's settings (Task 10f-1), or from a test override.
/// </summary>
internal static class TileWindFactor
{
    private sealed class MapState
    {
        internal World? World;
        internal StormTrack? Track;
        internal float[]? Monsoon;
        internal bool CacheValid;
        internal int TileId = -1;
        internal bool Available;
        internal RegionalWindScores Scores;
        internal long LocalTicksOffset;
        internal long CachedDay = long.MinValue;
        internal float CachedStrength = float.NaN;
        internal float CachedFactor = 1f;
    }

    private static readonly ConditionalWeakTable<Map, MapState> States = new();
    private static StormTrack? rawTrack;
    private static StormTrack? savedTrack;
    private static float? overrideStrength;
    private static bool warnedMissingInputs;

    /// <summary>
    /// The requested strength: a test override when one is set, otherwise the player's settings. Setting it creates
    /// an unsaved override for this session; <see cref="ClearOverride"/> returns control to the settings.
    /// </summary>
    internal static float Strength
    {
        get => overrideStrength ?? LocalWeatherMod.Settings?.EffectiveWindStrength ?? 0f;
        set => overrideStrength = float.IsFinite(value) ? Math.Clamp(value, 0f, RegionalWind.MaximumStrength) : 0f;
    }

    internal static void ClearOverride() => overrideStrength = null;

    /// <summary>The test override itself, null when the settings decide. For saving and restoring around a test.</summary>
    internal static float? Override
    {
        get => overrideStrength;
        set => overrideStrength = value is { } k ? (float.IsFinite(k) ? Math.Clamp(k, 0f, RegionalWind.MaximumStrength) : 0f) : null;
    }

    /// <summary>The strength in effect. API-only always gives 0.</summary>
    internal static float ActiveStrength
    {
        get
        {
            LocalWeatherSettings? settings = LocalWeatherMod.Settings;
            float k = overrideStrength ?? (settings is { RegionalWind: true } ? settings.WindStrength : 0f);
            return k > 0f && settings != null && settings.Preset != WeatherPreset.ApiOnly ? k : 0f;
        }
    }

    /// <summary>The factor for a map at a tick and strength. 1 for pocket maps, orbit, missing climate or off-thread calls.</summary>
    internal static float ForMap(Map? map, int ticksAbs, float k)
    {
        if (k <= 0f || map is not { Disposed: false } || map.IsPocketMap || !UnityData.IsInMainThread)
            return 1f;

        MapState state = States.GetValue(map, _ => new MapState());
        if (!IsCurrent(state, map.Tile))
            Refresh(state, map.Tile);
        if (!state.Available)
            return 1f;

        // Seasonal terms are keyed to the supplied tick's local day, so call order never changes a result.
        long day = FloorDiv(ticksAbs + state.LocalTicksOffset, GenDate.TicksPerDay);
        if (day != state.CachedDay || k != state.CachedStrength)
        {
            float phase = SummerPhase(map.Tile, day, state.LocalTicksOffset, out bool hasSeason);
            state.CachedFactor = RegionalWind.Factor(state.Scores, phase, hasSeason, k);
            state.CachedDay = day;
            state.CachedStrength = k;
        }
        return state.CachedFactor;
    }

    /// <summary>The tile's scores from saved-precision inputs. False without valid Planetsmith climate.</summary>
    internal static bool TryGetScores(PlanetTile tile, out RegionalWindScores scores)
    {
        scores = default;
        if (!TileClimateReader.TryGetRootSurface(tile, out World? world, out PlanetLayer? surface) ||
            !PlanetsmithClimateCache.IsValid)
            return false;

        int id = tile.tileId;
        StormTrack track = SavedTrack(PlanetsmithClimateCache.StormTrack);
        Vector2 longLat = surface.LongLatOf(tile);
        float belt = RegionalWind.BeltScore(track.BeltLatitude(longLat));

        // Immediate upwind neighbour along the saved track, ties to the lower tile ID, as in TileWindReader.
        Vector3 center = surface.GetTileCenter(tile);
        Vector3 toward = WindModel.PrevailingWind(center, longLat, track);
        int upwind = -1;
        bool upwindWater = false;
        if (toward.sqrMagnitude > 0f && float.IsFinite(toward.sqrMagnitude))
        {
            Vector3 normal = center.normalized;
            int count = surface.GetTileNeighborCount(tile);
            float best = 0f;
            for (int i = 0; i < count; i++)
            {
                PlanetTile other = surface.GetTileNeighbor(tile, i);
                Vector3 point = surface.GetTileCenter(other);
                Vector3 tangent = (point - normal * Vector3.Dot(point, normal)).normalized;
                float alignment = Vector3.Dot(-toward, tangent);
                if (alignment > 0f && float.IsFinite(alignment) &&
                    (upwind < 0 || alignment > best || (alignment == best && other.tileId < upwind)))
                {
                    best = alignment;
                    upwind = other.tileId;
                    upwindWater = other.Tile.WaterCovered;
                }
            }
        }

        float[]? monsoon = PlanetsmithClimateCache.MonsoonStrength;
        float rawMonsoon = monsoon != null && id < monsoon.Length ? Saved(monsoon[id]) : float.NaN;
        var tuning = world.GetComponent<PlanetsmithWorldComponent>()?.Settings?.tuning;
        float monsoonTuning = tuning != null && float.IsFinite(tuning.monsoonStrength) ? tuning.monsoonStrength : 1f;
        var (winter, summer) = RegionalWind.MonsoonPair(rawMonsoon, monsoonTuning);

        scores = new RegionalWindScores(belt, RegionalWind.ExposureScore(upwind >= 0, upwindWater), winter, summer);
        return true;
    }

    /// <summary>Season phase at the local day's midday, rounded through half precision as in Task 10a.</summary>
    internal static float SummerPhaseAt(PlanetTile tile, int ticksAbs, out bool hasSeason)
    {
        hasSeason = false;
        if (!TileClimateReader.TryGetRootSurface(tile, out _, out PlanetLayer? surface))
            return 0f;
        long offset = GenDate.LocalTicksOffsetFromLongitude(surface.LongLatOf(tile).x);
        return SummerPhase(tile, FloorDiv(ticksAbs + offset, GenDate.TicksPerDay), offset, out hasSeason);
    }

    private static float SummerPhase(PlanetTile tile, long day, long offset, out bool hasSeason)
    {
        int midday = (int)(day * GenDate.TicksPerDay + GenDate.TicksPerDay / 2 - offset);
        hasSeason = WeatherTendency.TryGetSummerPhase(
            GenTemperature.OffsetFromSeasonCycle(midday, tile),
            GenTemperature.SeasonalShiftAmplitudeAt(tile),
            out float phase);
        return hasSeason ? RegionalWind.QuantizeHalf(phase) : 0f;
    }

    private static bool IsCurrent(MapState state, PlanetTile tile) =>
        state.TileId == tile.tileId && ReferenceEquals(state.World, Find.World) &&
        ReferenceEquals(state.Track, PlanetsmithClimateCache.StormTrack) &&
        ReferenceEquals(state.Monsoon, PlanetsmithClimateCache.MonsoonStrength) &&
        state.CacheValid == PlanetsmithClimateCache.IsValid;

    private static void Refresh(MapState state, PlanetTile tile)
    {
        state.World = Find.World;
        state.Track = PlanetsmithClimateCache.StormTrack;
        state.Monsoon = PlanetsmithClimateCache.MonsoonStrength;
        state.CacheValid = PlanetsmithClimateCache.IsValid;
        state.TileId = tile.tileId;
        state.CachedDay = long.MinValue;
        state.CachedStrength = float.NaN;
        state.Available = false;
        state.LocalTicksOffset = 0;
        if (TryGetScores(tile, out state.Scores) &&
            TileClimateReader.TryGetRootSurface(tile, out _, out PlanetLayer? surface))
        {
            state.LocalTicksOffset = GenDate.LocalTicksOffsetFromLongitude(surface.LongLatOf(tile).x);
            state.Available = true;
        }
        else if (!warnedMissingInputs && MissingInputsReason(tile) is { } reason)
        {
            // Gate C deferral: the cause of one "Expected regional wind inputs" test failure is unknown. Say once
            // per session which check failed, so a recurrence in play shows up in player logs.
            warnedMissingInputs = true;
            Log.Warning($"[Local Weather] Regional wind has no inputs for surface tile {tile.tileId}: " +
                $"{reason}. The game's normal wind applies there until they are available.");
        }
    }

    /// <summary>
    /// Why a map tile on the planet's root surface has no regional wind inputs, or null if it has them or is not on
    /// the root surface. Orbit and other layers are neutral by design and are judged by the tile's own layer.
    /// </summary>
    internal static string? MissingInputsReason(PlanetTile tile)
    {
        bool rootLayer;
        try
        {
            rootLayer = tile.Valid && tile.Layer is { IsRootSurface: true };
        }
        catch (Exception)
        {
            rootLayer = false;
        }
        bool surface = TileClimateReader.TryGetRootSurface(tile, out _, out _);
        bool cache = PlanetsmithClimateCache.IsValid;
        return MissingInputsReason(rootLayer, surface, cache);
    }

    internal static string? MissingInputsReason(bool rootLayer, bool rootSurfaceFound, bool climateCacheValid) =>
        !rootLayer || (rootSurfaceFound && climateCacheValid) ? null
        : !rootSurfaceFound && !climateCacheValid ? "root surface not found and Planetsmith climate cache not valid"
        : !rootSurfaceFound ? "root surface not found"
        : "Planetsmith climate cache not valid";

    /// <summary>Rounds the track once per track instance. Older straight tracks stay as they are.</summary>
    internal static StormTrack SavedTrack(StormTrack track)
    {
        if (track == StormTrack.STRAIGHT)
            return track;
        if (!ReferenceEquals(track, rawTrack) || savedTrack == null)
        {
            savedTrack = new StormTrack(Array.ConvertAll(track.North, Saved), Array.ConvertAll(track.South, Saved));
            rawTrack = track;
        }
        return savedTrack;
    }

    private static float Saved(float value) => Mathf.HalfToFloat(Mathf.FloatToHalf(value));

    private static long FloorDiv(long value, long divisor) =>
        value >= 0 ? value / divisor : -((-value + divisor - 1) / divisor);
}
