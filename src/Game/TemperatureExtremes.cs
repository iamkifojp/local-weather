// SPDX-License-Identifier: GPL-3.0-or-later

using System.Collections.Generic;
using Planetsmith.Generation;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// How much wider or narrower a place's random day-to-day temperature changes are than the game's, and how strong
/// its heat waves, cold snaps and volcanic winters get. Both follow the one Gate A multiplier for the tile, worked
/// out at the precision the save keeps. Nothing is saved and no random numbers are drawn.
/// </summary>
internal static class TemperatureExtremes
{
    private static bool variationTrial, incidentTrial;

    /// <summary>Day-to-day variation follows the place. Setting it has an effect only while tests decide.</summary>
    internal static bool VariationEnabled { get => StormSwitches.Variation(variationTrial); set => variationTrial = value; }

    /// <summary>The game's three temperature incidents follow the place.</summary>
    internal static bool IncidentsEnabled { get => StormSwitches.Incidents(incidentTrial); set => incidentTrial = value; }

    // Weak references let the game release a world and its arrays even if nobody asks again.
    private static System.WeakReference<World>? world;
    private static System.WeakReference<object>? source;
    private static System.WeakReference<float[]>? inland;
    private static System.WeakReference<StormTrack>? track;
    private static readonly Dictionary<int, float> known = [];

    /// <summary>The variation multiplier in effect on a tile. 1 when off or when the climate cannot be read.</summary>
    internal static float VariationFor(PlanetTile tile) =>
        TemperatureExtremesPatch.VariationActive && VariationEnabled && TryMultiplier(tile, out float m) ? m : 1f;

    /// <summary>
    /// The share of the game's own full-strength offset a temperature incident has on a map. The three incidents
    /// keep the game's proportions to each other, so one number covers them. 1 leaves the incident alone.
    /// </summary>
    internal static float IncidentFor(Map? map) =>
        map is { Disposed: false, IsPocketMap: false } && TryMultiplier(map.Tile, out float m)
            ? m * (TemperatureRange.HeatPerVariation / TemperatureRange.VanillaHeatWave) : 1f;

    /// <summary>
    /// The tile's multiplier, ignoring the settings. Land on the planet's surface only. A failure is never
    /// remembered, because the climate may still be loading.
    /// </summary>
    internal static bool TryMultiplier(PlanetTile tile, out float multiplier)
    {
        multiplier = 1f;
        if (!TileClimateReader.TryGetRootSurface(tile, out World? current, out PlanetLayer? surface))
            return false;
        float[]? values = PlanetsmithClimateCache.Continentality;
        StormTrack bend = PlanetsmithClimateCache.StormTrack;
        if (PlanetsmithClimateCache.IsValid && values != null && bend != null)
        {
            if (!Same(world, current) || !Same(inland, values) || !Same(track, bend))
            {
                known.Clear();
                world = new(current);
                source = null;
                inland = new(values);
                track = new(bend);
            }
            int id = tile.tileId;
            if (known.TryGetValue(id, out multiplier))
                return true;

            multiplier = 1f;
            if (values.Length != surface.TilesCount || surface.Tiles[id] is not { WaterCovered: false })
                return false;
            float belt = TileWindFactor.SavedTrack(bend).BeltLatitude(surface.LongLatOf(tile));
            if (!TemperatureRange.TryModel(belt, values[id], out TemperatureExtremesModel model))
                return false;
            multiplier = known[id] = model.Variation;
            return true;
        }
        if (LiveTyphoonMap.Applies &&
            WorldClimate.TryRealEarthExtremes(tile, out World? reWorld, out object? reId, out float reBelt, out float reInland))
        {
            if (!Same(world, reWorld) || !Same(source, reId))
            {
                known.Clear();
                world = new(reWorld);
                source = new(reId);
                inland = null;
                track = null;
            }
            int id = tile.tileId;
            if (known.TryGetValue(id, out multiplier))
                return true;
            multiplier = 1f;
            if (!TemperatureRange.TryModel(reBelt, reInland, out TemperatureExtremesModel model))
                return false;
            multiplier = known[id] = model.Variation;
            return true;
        }
        return false;
    }

    private static bool Same<T>(System.WeakReference<T>? held, T value) where T : class =>
        held != null && held.TryGetTarget(out T? target) && ReferenceEquals(target, value);

    /// <summary>
    /// By def, not by class. Odyssey's deep freeze and other mods reuse the cold snap's class for events of their own.
    /// </summary>
    internal static bool IsIncident(GameConditionDef? def) =>
        def != null && (def == GameConditionDefOf.HeatWave || def == GameConditionDefOf.ColdSnap || def == GameConditionDefOf.VolcanicWinter);
}
