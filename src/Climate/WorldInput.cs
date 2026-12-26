// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather;

/// <summary>One surface sample for the colony trial. No game objects or mutable world arrays.</summary>
internal readonly record struct WorldInput(
    int Seed, int TileId, float LongitudeDeg, float LatitudeDeg, float BeltLatitudeDeg,
    bool IsLand, bool IsOcean, float ElevationM, int Hilliness, string Biome,
    float AnnualMeanC, float AnnualRainfallMm, float WinterMinimumC, float SummerMaximumC,
    float SignedSeasonalAmplitudeC, float Continentality, float AridityMoisture,
    float RainShadow, float MonsoonStrength, float CoastalAnomaly)
{
    // GenTemperature.OffsetFromSeasonCycle uses absolute time, independent of local solar time.
    internal float SeasonalMeanC(int absoluteTick)
    {
        float year = (float)absoluteTick / 60000f % 60f / 60f;
        return AnnualMeanC - SignedSeasonalAmplitudeC * MathF.Cos(2f * MathF.PI * (year - 10f / 12f));
    }
}
