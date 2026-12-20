// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather;

/// <summary>Kinds of storm a place's climate can bring. The values never change within v1.</summary>
[Flags]
public enum StormFamilies
{
    None = 0,
    /// <summary>Afternoon thunderstorms in the wet tropics.</summary>
    Thunder = 1 << 0,
    /// <summary>Long rains in a monsoon's wet season.</summary>
    Monsoon = 1 << 1,
    /// <summary>Rain fronts in the westerlies.</summary>
    MarineRain = 1 << 2,
    CoastalSnow = 1 << 3,
    InlandSnow = 1 << 4,
    DryLightning = 1 << 5,
    Dust = 1 << 6,
    /// <summary>
    /// A warm coast facing an ocean where typhoons form. Typhoons also cross other coasts and reach inland, so a
    /// missing flag does not mean a tile is safe from them.
    /// </summary>
    Cyclone = 1 << 7,
    /// <summary>Long calm spells, not a storm.</summary>
    Settled = 1 << 8,
    Squall = 1 << 9,
    Blizzard = 1 << 10,
}

/// <summary>One local season. Read a family only where Available has its flag: without it the answer is unknown.</summary>
/// <param name="Available">Families whose climate inputs are known here.</param>
/// <param name="Climate">Families the climate fits.</param>
/// <param name="Supported">Families the tile's biome has weather for.</param>
/// <param name="Active">Families that can really happen now: they fit, are supported and are switched on.</param>
public readonly record struct StormSeason(
    StormFamilies Available, StormFamilies Climate, StormFamilies Supported, StormFamilies Active);

/// <summary>
/// The storms a tile's climate suits in each of its own seasons, and how strong its temperature extremes are. This
/// describes the climate. It gives no dates or odds and promises no storm. The offsets are Local Weather's
/// full-strength values whatever the settings. Check the TemperatureVariation and TemperatureIncidents capabilities
/// for whether they are in use. They are unavailable where the biome fixes the outdoor temperature.
/// </summary>
/// <param name="VariationFactor">Multiplier on the game's random day-to-day temperature change.</param>
/// <param name="HeatWaveCelsius">Full-strength heat wave, positive.</param>
/// <param name="ColdSnapCelsius">Full-strength cold snap, negative.</param>
/// <param name="VolcanicWinterCelsius">Full-strength volcanic winter, negative.</param>
public readonly record struct StormClimateSample(
    StormSeason Spring, StormSeason Summer, StormSeason Autumn, StormSeason Winter,
    bool HasTemperatureOffsets, float VariationFactor, float HeatWaveCelsius, float ColdSnapCelsius, float VolcanicWinterCelsius);
