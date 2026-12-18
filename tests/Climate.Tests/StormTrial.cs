using System;

namespace PlanetsmithLocalWeather.Tests;

internal enum LocalSeason { Spring, Summer, Autumn, Winter }
internal readonly record struct Offsets(float Variation, float Heat, float Cold, float Volcanic);
internal readonly record struct Outlook(StormPotential Available, StormPotential Climate, StormPotential Supported,
    StormPotential Active, LocalSeason Season, Offsets Temperature);

/// <summary>The shape of the query proposed in 11b, over the runtime's one set of climate rules.</summary>
internal static class StormTrial
{
    internal static bool TryOffsets(float belt, float inland, out Offsets value)
    {
        value = default;
        if (!(Math.Abs(belt) <= 90 && inland >= 0 && inland <= 1)) return false;
        inland = RegionalWind.QuantizeHalf(inland);
        float m = (.60f + .40f * inland) * (.65f + .95f * Math.Clamp((Math.Abs(belt) - 20) / 30, 0, 1));
        value = new(m, 10 * m, -200f / 17 * m, -70f / 17 * m);
        return true;
    }

    // The caller supplies a local season, not a northern-calendar quadrum.
    internal static bool TryGetStormClimate(in StormRegionInputs tile, LocalSeason season, out Outlook result)
    {
        result = default;
        if ((uint)season > 3 || !TryOffsets(tile.Belt, tile.Inland, out var offsets)) return false;
        bool summer = season == LocalSeason.Summer;
        float phase = summer ? 1 : season == LocalSeason.Winter ? -1 : 0;
        if (!StormClimate.TryClassify(tile, StormClimate.SeasonalTemperature(tile, phase), summer,
            out var climate, out var known, autumn: season == LocalSeason.Autumn)) return false;
        result = new(known, climate, tile.Supported & StormPotential.All, StormPotential.None, season, offsets);
        return true;
    }
}
