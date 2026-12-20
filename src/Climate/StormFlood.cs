// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather;

/// <summary>Why rivers flood at this time of year, or why they do not.</summary>
internal enum FloodSeason : byte
{
    /// <summary>Nothing in the climate explains a flood season, so the game's own spring rule stands.</summary>
    Unexplained,
    /// <summary>The climate has a flood season and this is not it.</summary>
    Closed,
    Snowmelt,
    RainySeason,
    Fronts,
}

/// <summary>
/// Task 11f trial. Which scheduled storms can make a river flood, and when a region's rivers flood. No game types,
/// no random draws: an episode's answer is fixed by its ID, so every river colony it reaches agrees.
/// The numbers are trial values for Gate D.
/// </summary>
internal static class StormFlood
{
    private const float SnowWinter = -5f;
    private const float MeltFrom = -1f, MeltTo = 10f;
    private const float MinimumChance = .02f;
    private const int PhaseSteps = 20;

    /// <summary>Off-peak storms keep this share of the peak chance.</summary>
    private const float OffPeak = .2f;

    /// <summary>
    /// The chance that an average episode floods a river at moisture 1, at the height of its season. Only families
    /// with long heavy rain count.
    /// </summary>
    internal static float Weight(StormType type) => type switch
    {
        StormType.Monsoon => .25f,
        StormType.Typhoon => .25f,
        StormType.Marine => .05f,
        _ => 0f,
    };

    /// <summary>The heaviest rain band, after which the river may rise.</summary>
    internal const int PeakStage = 1;

    /// <summary>
    /// The chance that one episode floods a river here. Moisture (rainfall over evaporation, 0 to 3) sets how prone
    /// the place is. The season follows the family's own storm season, and melting snow counts as its height.
    /// Stronger storms flood more often, without changing the mean.
    /// </summary>
    internal static float Chance(StormType type, in StormRegionInputs tile, float phase, bool hasSeason, bool cooling, float strength)
    {
        float weight = Weight(type), moisture = RegionalWind.QuantizeHalf(tile.Moisture);
        if (!(weight > 0f) || !(moisture is >= 0f and <= 3f) || !float.IsFinite(strength))
            return 0f;
        return Math.Clamp(weight * moisture * SeasonFactor(type, tile, phase, hasSeason, cooling) *
            (.5f + Math.Clamp(strength, 0f, 1f)), 0f, 1f);
    }

    /// <summary>From 0.2 far outside the family's season to 1 at its height or during snowmelt.</summary>
    internal static float SeasonFactor(StormType type, in StormRegionInputs tile, float phase, bool hasSeason, bool cooling)
    {
        // The sea has already decided when typhoons come.
        if (type == StormType.Typhoon || !hasSeason || !float.IsFinite(phase) || IsMelting(tile, phase, cooling))
            return 1f;
        float peak = PeakChance(type, tile);
        return peak > 0f ? OffPeak + (1f - OffPeak) * Math.Clamp(StormClimate.Chance(type, tile, phase, true, cooling) / peak, 0f, 1f) : OffPeak;
    }

    /// <summary>Whether this episode floods rivers where the chance is as given. One draw for every colony it reaches.</summary>
    internal static bool Floods(ulong episode, float chance) => Roll(episode) < chance;

    /// <summary>
    /// The region's flood season at a phase from −1 (midwinter) to 1 (midsummer). Snowmelt comes first, as the
    /// year warms. Rain floods belong to the part of the year when the flood-bringing storms are near their peak.
    /// </summary>
    internal static FloodSeason SeasonAt(in StormRegionInputs tile, float phase, bool hasSeason, bool cooling)
    {
        if (!hasSeason || !float.IsFinite(phase) ||
            !StormClimate.TryClassify(tile, StormClimate.SeasonalTemperature(tile, phase), false, out _, out _))
            return FloodSeason.Unexplained;

        bool snow = HasSnow(tile);
        if (IsMelting(tile, phase, cooling))
            return FloodSeason.Snowmelt;

        bool rain = AtPeak(StormType.Monsoon, tile, phase, cooling, out bool monsoon);
        if (rain) return FloodSeason.RainySeason;
        bool front = AtPeak(StormType.Marine, tile, phase, cooling, out bool marine);
        if (front) return FloodSeason.Fronts;
        return snow || monsoon || marine ? FloodSeason.Closed : FloodSeason.Unexplained;
    }

    // A tile too cold to melt has no melt season.
    private static bool HasSnow(in StormRegionInputs tile) => tile.Winter <= SnowWinter && tile.Summer > MeltFrom;

    private static bool IsMelting(in StormRegionInputs tile, float phase, bool cooling) =>
        HasSnow(tile) && !cooling && StormClimate.SeasonalTemperature(tile, phase) is >= MeltFrom and <= MeltTo;

    private static float PeakChance(StormType type, in StormRegionInputs tile)
    {
        float peak = 0f;
        for (int i = 0; i <= PhaseSteps; i++)
        {
            float p = -1f + 2f * i / PhaseSteps;
            peak = Math.Max(peak, Math.Max(StormClimate.Chance(type, tile, p, true), StormClimate.Chance(type, tile, p, true, true)));
        }
        return peak;
    }

    private static bool AtPeak(StormType type, in StormRegionInputs tile, float phase, bool cooling, out bool possible)
    {
        float peak = PeakChance(type, tile);
        possible = peak >= MinimumChance;
        return possible && StormClimate.Chance(type, tile, phase, true, cooling) >= .5f * peak;
    }

    // A separate salt, so this never repeats a number the calendar already used for the same episode.
    private static double Roll(ulong episode)
    {
        ulong z = (episode ^ 0x4C57_464C_4F4F_4431UL) + 0x9E37_79B9_7F4A_7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58_476D_1CE4_E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D0_49BB_1331_11EBUL;
        return ((z ^ (z >> 31)) >> 11) * (1.0 / (1UL << 53));
    }
}
