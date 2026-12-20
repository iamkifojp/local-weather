// SPDX-License-Identifier: GPL-3.0-or-later

using RimWorld.Planet;

namespace PlanetsmithLocalWeather;

/// <summary>Fills the public storm climate sample from the same rules the storm calendar uses. Needs no map.</summary>
internal static class TileStormClimate
{
    internal static bool TryGet(PlanetTile tile, out StormClimateSample sample)
    {
        sample = default;
        return TileStormReader.TryRead(tile, out StormRegionInputs inputs, out _) && TryGet(tile, inputs, out sample);
    }

    /// <summary>The same sample from inputs already read.</summary>
    internal static bool TryGet(PlanetTile tile, in StormRegionInputs inputs, out StormClimateSample sample)
    {
        sample = default;
        if (!TrySeason(inputs, 0f, summer: false, autumn: false, out StormSeason spring) ||
            !TrySeason(inputs, 1f, summer: true, autumn: false, out StormSeason high) ||
            !TrySeason(inputs, 0f, summer: false, autumn: true, out StormSeason autumn) ||
            !TrySeason(inputs, -1f, summer: false, autumn: false, out StormSeason winter))
            return false;

        TemperatureExtremesModel model = default;
        bool hasOffsets = tile.Tile.PrimaryBiome?.constantOutdoorTemperature == null &&
            TemperatureRange.TryModel(inputs.Belt, inputs.Inland, out model);
        sample = new(spring, high, autumn, winter, hasOffsets, hasOffsets ? model.Variation : 1f,
            model.HeatWave, model.ColdSnap, model.VolcanicWinter);
        return true;
    }

    private static bool TrySeason(in StormRegionInputs inputs, float phase, bool summer, bool autumn, out StormSeason season)
    {
        season = default;
        if (!StormClimate.TryClassify(inputs, StormClimate.SeasonalTemperature(inputs, phase), summer,
            out StormPotential climate, out StormPotential known, autumn))
            return false;
        StormPotential supported = inputs.Supported & StormPotential.All;
        // A typhoon's stages are rain, with thunder where the biome has it. The calendar never asks for this flag.
        if (inputs.Supported.HasFlag(StormPotential.Monsoon)) supported |= StormPotential.Cyclone;
        StormPotential on = !ScheduledWeather.IsActive ? StormPotential.None
            : ScheduledWeather.TyphoonTrial ? StormPotential.All : StormPotential.All & ~StormPotential.Cyclone;
        season = new((StormFamilies)known, (StormFamilies)climate, (StormFamilies)supported, (StormFamilies)(climate & supported & on));
        return true;
    }
}
