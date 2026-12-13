using RimWorld.Planet;
using Verse;

namespace PlanetsmithLocalWeather;

internal readonly record struct SwingModifier(float Factor, FactorReason Reason);

/// <summary>
/// Works out how Local Weather scales the difference between day and night. The live patch, the modifier
/// query, the Terrain tab and the diagnostics all use this. It never draws random numbers.
/// </summary>
internal static class TemperatureSwing
{
    /// <summary>The game's usual difference between the warmest and coolest hour, for display only.</summary>
    internal const float UsualSwingCelsius = 14f;

    /// <summary>The factor in effect on a tile. The game asks by tile, so maps cannot be told apart here.</summary>
    internal static SwingModifier ForTile(PlanetTile tile)
    {
        if (!LocalWeatherMod.Settings.DailyTemperature)
            return new SwingModifier(1f, FactorReason.FeatureOff);
        if (!TemperatureSwingPatch.IsActive)
            return new SwingModifier(1f, FactorReason.HookInactive);

        float factor = TileFactor(tile, out FactorReason reason);
        return new SwingModifier(factor, reason);
    }

    /// <summary>
    /// The factor in effect on a map. Pocket maps and biomes with a fixed outdoor temperature never use the
    /// day–night offset. Returns false off the main thread or without a live map.
    /// </summary>
    internal static bool TryGetModifier(Map? map, out SwingModifier modifier)
    {
        modifier = default;
        if (!UnityData.IsInMainThread || map is not { Disposed: false })
            return false;

        modifier = map.IsPocketMap ? new SwingModifier(1f, FactorReason.PocketMap)
            : map.Biome?.constantOutdoorTemperature != null ? new SwingModifier(1f, FactorReason.NoLocalEffect)
            : ForTile(map.Tile);
        return true;
    }

    /// <summary>The tile's factor from its climate alone, ignoring the player's switch.</summary>
    internal static float TileFactor(PlanetTile tile, out FactorReason reason)
    {
        reason = FactorReason.ClimateUnavailable;
        if (!TileClimateReader.TryGetTileClimate(tile, out TileClimate climate) ||
            !climate.Has(ClimateFields.Continentality | ClimateFields.Aridity))
            return 1f;

        float factor = TemperatureTendency.DailySwingFactor(climate.Continentality, climate.AridityRatio,
            LocalWeatherSettings.SwingIntensity, LocalWeatherSettings.MinimumSwingFactor, LocalWeatherSettings.MaximumSwingFactor);
        reason = factor == 1f ? FactorReason.NoLocalEffect : FactorReason.Applied;
        return factor;
    }
}
