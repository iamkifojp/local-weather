using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithLocalWeather;

internal sealed class TemperaturePreview
{
    internal readonly TemperatureWhiskers? Ranges;
    internal readonly string Summary;
    internal readonly string? Tip;

    internal TemperaturePreview(PlanetTile tile, int start)
    {
        Ranges = Sample(tile, start);
        if (Ranges is not { } year)
        {
            Summary = "LocalWeather_NoRanges".Translate();
            return;
        }
        if (year.IsFixed)
        {
            Summary = "LocalWeather_FixedTemperature".Translate(Format(year[0].OrdinaryLow));
            return;
        }

        Summary = "LocalWeather_Ranges".Translate();
        Tip = "LocalWeather_RangeExplanation".Translate();
        for (int q = 0; q < 4; q++)
        {
            string label = QuadrumUtility.QuadrumsInChronologicalOrder[q].LabelShort();
            var r = year[q];
            Summary += $"\n{label}  " + "LocalWeather_Ordinary".Translate(Format(r.OrdinaryLow), Format(r.OrdinaryHigh));
            if (r.ColdLow is float low && Format(low) != Format(r.OrdinaryLow))
                Summary += " · " + "LocalWeather_ColdLow".Translate(Format(low));
            if (r.HeatHigh is float high && Format(high) != Format(r.OrdinaryHigh))
                Summary += " · " + "LocalWeather_HeatHigh".Translate(Format(high));
            if (r.VolcanicLow is float volcanic)
                Tip += $"\n{label}  " + "LocalWeather_VolcanicLow".Translate(Format(volcanic));
        }

        static string Format(float t) => t.ToStringTemperature("F1");
    }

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
