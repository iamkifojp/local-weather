// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather;

[Flags]
public enum ClimateFields
{
    None = 0,
    AnnualRainfall = 1 << 0,
    AnnualTemperature = 1 << 1,
    Continentality = 1 << 2,
    Aridity = 1 << 3,
    RainShadow = 1 << 4,
    CoastalAnomaly = 1 << 5,
    Drainage = 1 << 6,
    MonsoonStrength = 1 << 7,
    MonsoonShare = 1 << 8,
    SeasonalTemperatures = 1 << 9,
    CoastalInfluence = 1 << 10,
    All = (1 << 11) - 1,
}

public readonly record struct TileClimate(
    ClimateFields Available,
    float AnnualRainfallMm,
    float AnnualMeanCelsius,
    float Continentality,
    float AridityRatio,
    float RainShadow,
    float CoastalAnomaly,
    float DrainageIndex,
    float MonsoonStrength,
    float MonsoonShare,
    float WinterMinimumCelsius,
    float SummerMaximumCelsius,
    float CoastalInfluence)
{
    public bool Has(ClimateFields fields) => (Available & fields) == fields;
}
