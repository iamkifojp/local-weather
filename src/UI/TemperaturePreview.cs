// SPDX-License-Identifier: GPL-3.0-or-later

using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithLocalWeather;

internal sealed class TemperaturePreview
{
    internal readonly TemperatureWhiskers? Ranges;

    internal TemperaturePreview(PlanetTile tile, int start) => Ranges = Sample(tile, start);

    internal TemperaturePreview(SiteClimate site) => Ranges = site.Temperatures;

    private static TemperatureWhiskers? Sample(PlanetTile tile, int start)
    {
        if (tile.Tile.PrimaryBiome.constantOutdoorTemperature is float fixedTemp)
            return TemperatureRange.TryFixed(fixedTemp, out var fixedYear) ? fixedYear : null;
        if (!TemperatureExtremes.TryMultiplier(tile, out float m)) return null;

        // The same seeded daily offset works on either side of landing. Both
        // the daily variation and the solar swing already include our patches.
        var daily = LandingTemperature.ForTile(tile);
        if (daily == null) return null;
        const int hours = TemperatureRange.HoursPerYear;
        float[] seasonal = new float[hours];
        float[] outdoor = new float[hours * TemperatureRange.SampleYears];
        for (int i = 0; i < hours; i++)
        {
            int tick = start + i * GenDate.TicksPerHour + GenDate.TicksPerHour / 2;
            seasonal[i] = GenTemperature.GetTemperatureFromSeasonAtTile(tick, tile);
            float solar = GenTemperature.OffsetFromSunCycle(tick, tile);
            for (int y = 0; y < TemperatureRange.SampleYears; y++)
                outdoor[i + y * hours] = seasonal[i] + daily(tick + y * GenDate.TicksPerYear) + solar;
        }
        bool local = TemperatureExtremesPatch.IncidentsActive && TemperatureExtremes.IncidentsEnabled;
        return TemperatureRange.TryCalculate(seasonal, outdoor,
            local ? m * TemperatureRange.HeatPerVariation : TemperatureRange.VanillaHeatWave,
            local ? m * TemperatureRange.ColdPerVariation : TemperatureRange.VanillaColdSnap,
            local ? m * TemperatureRange.VolcanicPerVariation : TemperatureRange.VanillaVolcanicWinter,
            out var result) ? result : null;
    }
}
