// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather;

/// <summary>Storm families a climate can support. The bit positions are the ones proposed for the public API.</summary>
[Flags]
internal enum StormPotential
{
    None = 0, Thunder = 1, Monsoon = 2, MarineRain = 4, CoastalSnow = 8,
    InlandSnow = 16, DryLightning = 32, Dust = 64, Cyclone = 128, Settled = 256,
    Squall = 512, Blizzard = 1024, All = 2047,
    /// <summary>A weather the biome has, never a kind of climate, so All leaves it out.</summary>
    Torrential = 2048
}

/// <summary>
/// One tile's inputs at the precision Planetsmith and RimWorld save. Null or non-finite values mean the input is
/// missing. EastOceanSummer is the warmest ocean on the east side, never the upwind ocean of a narrow peninsula.
/// </summary>
internal readonly record struct StormRegionInputs(float Belt, float Inland, float Winter, float Summer,
    float Moisture, float WetShare, float Shadow, bool? SeaWind, bool? DesertWind,
    bool? EastOcean, float EastOceanSummer, StormPotential Supported)
{
    internal bool Desert { get; init; }
}

/// <summary>
/// Decides which storm families fit a tile's climate at a seasonal temperature. No weather is chosen here and
/// nothing is random. Live temperature still decides what a loaded map can have at a given hour.
/// </summary>
internal static class StormClimate
{
    // Gate B: the season is a cue for rain or snow on a windward coast, not a lock. Ordinary weather moves several
    // degrees either side of the seasonal value, so both families stay possible around freezing. This also covers
    // the game's own (−0.5, 0) °C gap, where neither rain nor snow can start.
    internal const float FreezingMargin = 5f;
    private const float RainMinimum = 0f;
    private const float SnowMaximum = -0.5f;

    /// <summary>The seasonal temperature at a phase from −1 (midwinter) to 1 (midsummer).</summary>
    internal static float SeasonalTemperature(in StormRegionInputs tile, float phase)
    {
        float lo = RegionalWind.QuantizeHalf(tile.Winter), hi = RegionalWind.QuantizeHalf(tile.Summer);
        return lo + (hi - lo) * 0.5f * (1f + Math.Clamp(phase, -1f, 1f));
    }

    /// <summary>
    /// The families that fit, and those whose inputs are known. False when the core climate is missing or invalid.
    /// </summary>
    internal static bool TryClassify(in StormRegionInputs tile, float temperature, bool summer,
        out StormPotential climate, out StormPotential known, bool autumn = false)
    {
        climate = known = StormPotential.None;
        float inland = RegionalWind.QuantizeHalf(tile.Inland);
        float lo = RegionalWind.QuantizeHalf(tile.Winter), hi = RegionalWind.QuantizeHalf(tile.Summer);
        float wet = RegionalWind.QuantizeHalf(tile.Moisture);
        float lat = Math.Abs(tile.Belt);
        if (!(lat <= 90f) || !(inland is >= 0f and <= 1f) || !(wet is >= 0f and <= 3f) ||
            !(lo > -999f && hi < 999f && lo <= hi) || !float.IsFinite(temperature))
            return false;

        float shadow = RegionalWind.QuantizeHalf(tile.Shadow);
        float ocean = RegionalWind.QuantizeHalf(tile.EastOceanSummer);
        known = StormPotential.All;
        if (tile.SeaWind == null)
            known &= ~StormPotential.CoastalSnow;
        // A cyclone coast needs both an ocean to the east and wind from the sea. A tile known to lack either is a
        // known no. Otherwise every missing input leaves the answer unknown.
        if (tile.EastOcean != false && tile.SeaWind != false &&
            (tile.EastOcean == null || tile.SeaWind == null || !(Math.Abs(ocean) < 999f)))
            known &= ~StormPotential.Cyclone;
        if (tile.DesertWind == null)
            known &= ~StormPotential.Dust;
        if (!(tile.WetShare is >= 0f and <= 1f))
            known &= ~StormPotential.Monsoon;
        if (!(tile.Shadow is >= 0f and <= 1f))
            known &= ~(StormPotential.DryLightning | StormPotential.Settled);

        StormPotential flags = StormPotential.None;
        if (lat < 30f && wet >= 1f && temperature >= 25f)
            flags |= StormPotential.Thunder;
        if (summer && !tile.Desert && wet > .5f && tile.WetShare >= .35f && temperature >= 15f)
            flags |= StormPotential.Monsoon;
        if (lat is >= 30f and <= 60f && wet >= 1f)
        {
            // Westerly fronts cross land. Local onshore flow still matters for coastal snow.
            if (temperature + FreezingMargin >= RainMinimum && (autumn || RegionalWind.BeltScore(tile.Belt) > 0f))
                flags |= StormPotential.MarineRain;
            if (tile.SeaWind == true && temperature - FreezingMargin <= SnowMaximum)
                flags |= StormPotential.CoastalSnow;
        }
        if (inland >= .7f && wet >= 1f)
        {
            // Scheduled blizzards stay inland by owner decision. Coasts keep the game's own.
            if (temperature <= SnowMaximum)
                flags |= StormPotential.InlandSnow | StormPotential.Blizzard;
            if (summer && temperature >= 10f && hi - lo >= 30f)
                flags |= StormPotential.Squall;
        }
        if (wet < .5f && temperature >= 20f && shadow >= .5f)
            flags |= StormPotential.DryLightning;
        if (wet < .5f && temperature >= 10f && tile.DesertWind == true)
            flags |= StormPotential.Dust;
        if (summer && lat is >= 5f and < 30f && tile.EastOcean == true && tile.SeaWind == true &&
            ocean >= 26f && temperature >= 20f)
            flags |= StormPotential.Cyclone;
        // The calm equatorial and subtropical belts. 11d calibrates the second one.
        if (lat is < 10f or (>= 25f and <= 30f) && inland >= .7f && wet < 1f && shadow >= .5f)
            flags |= StormPotential.Settled;
        climate = flags & known;
        return true;
    }

    /// <summary>
    /// How likely one scheduled opportunity is to become this storm here, from 0 to 1. Zero outside the family's
    /// climate, so a seed can only choose when supported storms happen. Trial values for Gate C to tune.
    /// </summary>
    internal static float Chance(StormType type, in StormRegionInputs tile, float phase, bool hasSeason, bool cooling = false)
    {
        float temperature = SeasonalTemperature(tile, hasSeason ? phase : 0f);
        // Let squalls and monsoons fade through the shoulders. Cyclones use their own season in 11g.
        bool warmWindow = hasSeason && (type is StormType.Monsoon or StormType.Squall ? phase > -.25f : phase >= .5f);
        // At equal seasonal temperatures only the cooling half gets a frontal peak.
        // Build near summer's end and fade as autumn gives way to winter.
        float autumn = type == StormType.Marine && hasSeason && cooling
            ? Ramp(phase, .60f, .40f) * Ramp(phase, -.88f, -.05f) : 0f;
        if (!TryClassify(tile, temperature, warmWindow, out StormPotential climate, out _, autumn > 0))
            return 0f;
        climate &= tile.Supported;
        return type switch
        {
            StormType.Thunder when climate.HasFlag(StormPotential.Thunder) =>
                0.05f + 0.15f * Ramp(temperature, 25f, 32f) * Ramp(tile.Moisture, 1f, 2f),
            StormType.Settled when climate.HasFlag(StormPotential.Settled) =>
                0.02f + 0.04f * Ramp(tile.Shadow, 0.5f, 1f),
            StormType.Monsoon when climate.HasFlag(StormPotential.Monsoon) =>
                .060f * Ramp(tile.WetShare, .35f, .8f) * Ramp(temperature, 15, 19) *
                Ramp(tile.Moisture, .5f, 1.3f) * Ramp(phase, -.25f, .85f),
            StormType.Marine when climate.HasFlag(StormPotential.MarineRain) =>
                FrontChance(tile, temperature, autumn),
            StormType.CoastalSnow when climate.HasFlag(StormPotential.CoastalSnow) =>
                .10f * Ramp(4.5f - temperature, 0, 7),
            StormType.InlandSnow when climate.HasFlag(StormPotential.InlandSnow) =>
                .035f * Ramp(-.5f - temperature, 0, 10),
            StormType.Squall when climate.HasFlag(StormPotential.Squall) =>
                .09f * Ramp(temperature, 10, 14) * Ramp(phase, -.25f, .65f),
            StormType.DryLightning when climate.HasFlag(StormPotential.DryLightning) =>
                .025f * Ramp(tile.Shadow, .5f, .7f) * Ramp(temperature, 20, 25),
            StormType.Dust when climate.HasFlag(StormPotential.Dust) =>
                .04f * Ramp(.5f - tile.Moisture, 0, .25f) * Ramp(temperature, 10, 20),
            _ => 0f,
        };
    }

    /// <summary>
    /// How likely a long rain storm is to thunder in its heavy band. Lightning needs air that rises fast and far:
    /// warmth and moisture feed it, and the storm's strength stands in for the lift. Cool or weak storms only rain.
    /// </summary>
    internal static float ThunderChance(in StormRegionInputs tile, float temperature, float strength)
    {
        float moisture = RegionalWind.QuantizeHalf(tile.Moisture);
        if (!tile.Supported.HasFlag(StormPotential.Thunder) || !(moisture is >= 0f and <= 3f) ||
            !float.IsFinite(temperature) || !float.IsFinite(strength))
            return 0f;
        return Math.Min(1f, Ramp(temperature, 12f, 26f) * Ramp(moisture, .5f, 1.5f) * (.5f + Math.Clamp(strength, 0f, 1f)));
    }

    private static float FrontChance(in StormRegionInputs tile, float temperature, float autumn)
    {
        // Moist coasts at the quiet edge of the westerlies still get autumn fronts.
        float wind = Math.Max(0f, RegionalWind.BeltScore(tile.Belt));
        float usual = .06f * wind;
        float peak = .12f + .05f * Ramp(tile.Moisture, 1, 3) + .04f * wind;
        return (usual + autumn * (peak - usual)) * Ramp(temperature, -FreezingMargin, 2) * (1 - .85f * tile.Inland);
    }

    private static float Ramp(float value, float from, float to) => Math.Clamp((value - from) / (to - from), 0f, 1f);
}
