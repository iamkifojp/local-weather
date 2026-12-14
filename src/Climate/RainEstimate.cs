using System;

namespace PlanetsmithLocalWeather;

internal readonly record struct WeatherChoice(double Weight, double MeanTicks, bool Repeatable,
    float Minimum, float Maximum, bool Rain, bool Snow, bool ScaleRain = false, bool ScaleFog = false);

internal readonly record struct Precipitation(double Rain, double Snow);
internal readonly record struct ClimateSample(float Temperature, float RainFactor, float FogFactor);

internal static class RainEstimate
{
    // Equal-time samples within one quadrum. Shares are fractions of elapsed time.
    internal static bool TryAverage(ReadOnlySpan<WeatherChoice> choices, ReadOnlySpan<ClimateSample> samples,
        out Precipitation result)
    {
        result = default;
        if (samples.IsEmpty)
            return false;
        foreach (var choice in choices)
            if (!double.IsFinite(choice.Weight) || choice.Weight < 0 ||
                !double.IsFinite(choice.MeanTicks) || choice.MeanTicks <= 0 ||
                !float.IsFinite(choice.Minimum) || !float.IsFinite(choice.Maximum) ||
                choice.Minimum > choice.Maximum || (choice.Rain && choice.Snow))
                return false;

        double rain = 0, snow = 0;
        foreach (var sample in samples)
        {
            if (!float.IsFinite(sample.Temperature) || !float.IsFinite(sample.RainFactor) ||
                !float.IsFinite(sample.FogFactor) || sample.RainFactor <= 0 || sample.FogFactor <= 0)
                return false;
            double total = 0;
            foreach (var choice in choices)
                total += Weight(choice, sample);

            // Stationary start frequency is proportional to w times the sum of allowed
            // successor weights. Multiply by mean duration to get time occupancy.
            double time = 0, wet = 0, frozen = 0;
            foreach (var choice in choices)
            {
                double w = Weight(choice, sample);
                double duration = w * (choice.Repeatable ? total : total - w) * choice.MeanTicks;
                time += duration;
                if (choice.Rain) wet += duration;
                if (choice.Snow) frozen += duration;
            }
            if (!double.IsFinite(time) || time <= 0)
                return false;
            rain += wet / time;
            snow += frozen / time;
        }
        result = new(rain / samples.Length, snow / samples.Length);
        return true;
    }

    private static double Weight(WeatherChoice choice, ClimateSample sample) =>
        sample.Temperature < choice.Minimum || sample.Temperature > choice.Maximum ? 0 :
        choice.Weight * (choice.ScaleRain ? sample.RainFactor : choice.ScaleFog ? sample.FogFactor : 1);
}
