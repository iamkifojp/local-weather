using System;
using System.Buffers;

namespace PlanetsmithLocalWeather;

internal readonly record struct WeatherChoice(double Weight, int MinTicks, int MaxTicks, bool Repeatable,
    float Minimum, float Maximum, bool Rain, bool Snow, bool ScaleRain = false, bool ScaleFog = false);

internal readonly record struct Precipitation(double Rain, double Snow, bool Reliable)
{
    // Raw shares remain available to the calibration harness even when the UI must use words.
    public double? TypicalRain => Reliable ? Rain : null;
}

internal readonly record struct ClimateSample(float Temperature, float RainFactor, float FogFactor);

internal static class RainEstimate
{
    private const int Bins = 8;

    // Samples run continuously from the start of Aprimay. Use the last quadrum as a
    // lead-in so the first measured interval can include weather from the previous year.
    internal static bool TryYear(WeatherChoice[] choices, ClimateSample[] samples, int interval,
        int stepsPerQuadrum, Precipitation[] result)
    {
        int n = choices.Length;
        if (interval <= 0 || stepsPerQuadrum <= 0 || samples.Length == 0 || n == 0 ||
            samples.Length % (4L * stepsPerQuadrum) != 0 || result.Length != 4)
            return false;
        foreach (var choice in choices)
            if (!double.IsFinite(choice.Weight) || choice.Weight < 0 ||
                choice.MinTicks <= 0 || choice.MaxTicks < choice.MinTicks ||
                !float.IsFinite(choice.Minimum) || !float.IsFinite(choice.Maximum) ||
                choice.Minimum > choice.Maximum || (choice.Rain && choice.Snow))
                return false;
        foreach (var sample in samples)
            if (!float.IsFinite(sample.Temperature) || !float.IsFinite(sample.RainFactor) ||
                !float.IsFinite(sample.FogFactor) || sample.RainFactor <= 0 || sample.FogFactor <= 0)
                return false;

        int length = samples.Length + stepsPerQuadrum;
        // An expiry bucket holds the probability of weather i ending at a given time.
        var due = ArrayPool<double>.Shared.Rent(length * n);
        var invalid = ArrayPool<int>.Shared.Rent(length * n);
        try
        {
            Array.Clear(due, 0, length * n);
            return Advance(choices, samples, interval, stepsPerQuadrum, length, result, due, invalid);
        }
        finally
        {
            ArrayPool<double>.Shared.Return(due);
            ArrayPool<int>.Shared.Return(invalid);
        }
    }

    private static bool Advance(WeatherChoice[] choices, ClimateSample[] samples, int interval, int quarter,
        int length, Precipitation[] result, double[] due, int[] invalid)
    {
        int n = choices.Length;
        var durations = new (int Normal, int Early)[n * Bins];
        for (int i = 0; i < n; i++)
        {
            var c = choices[i];
            // Uniform duration range integrated at equal-probability midpoints.
            for (int b = 0; b < Bins; b++)
            {
                double steps = (c.MinTicks + (c.MaxTicks - c.MinTicks) * ((b + 0.5) / Bins)) / interval;
                durations[i * Bins + b] = (Math.Max(1, (int)Math.Round(steps)), Math.Max(1, (int)Math.Round(steps / 4)));
            }
            // First out-of-range sample at or after t. A brief freeze before the
            // quarter-duration threshold has no effect if the weather warms up again.
            int next = length;
            for (int t = length - 1; t >= 0; t--)
            {
                float temp = samples[(t + samples.Length - quarter) % samples.Length].Temperature;
                if (temp < c.Minimum || temp > c.Maximum) next = t;
                invalid[t * n + i] = next;
            }
        }

        double[] weights = new double[n], excluded = new double[n];
        double[] rain = new double[4], snow = new double[4];
        int[] eligible = new int[4];
        double wet = 0, frozen = 0;
        for (int t = 0; t < length; t++)
        {
            var sample = samples[(t + samples.Length - quarter) % samples.Length];
            int offset = t * n;
            double total = 0;
            bool allowsRain = false;
            for (int i = 0; i < n; i++)
            {
                ref readonly var c = ref choices[i];
                double w = invalid[offset + i] == t ? 0 :
                    c.Weight * (c.ScaleRain ? sample.RainFactor : c.ScaleFog ? sample.FogFactor : 1);
                weights[i] = w;
                total += w;
                if (c.Rain && w > 0) allowsRain = true;
            }
            if (!double.IsFinite(total) || total <= 0) return false;

            // All expiring weather contributes to the next draw. Divide each mass by
            // its allowed weight sum, then exclude its own term if it cannot repeat.
            double draws = t == 0 ? 1 / total : 0;
            for (int i = 0; i < n; i++)
            {
                double ending = due[offset + i];
                double allowed = choices[i].Repeatable ? total : total - weights[i];
                if (ending > 0 && allowed <= 0) return false;
                double contribution = ending > 0 ? ending / allowed : 0;
                draws += contribution;
                excluded[i] = choices[i].Repeatable ? 0 : contribution;
            }
            for (int i = 0; i < n; i++)
            {
                double starts = weights[i] * (draws - excluded[i]);
                double change = starts - due[offset + i];
                if (choices[i].Rain) wet += change;
                if (choices[i].Snow) frozen += change;
                if (starts <= 0) continue;
                for (int b = 0; b < Bins; b++)
                {
                    var (normal, early) = durations[i * Bins + b];
                    if (early >= length - t) continue;
                    int end = Math.Min(t + normal, invalid[(t + early) * n + i]);
                    if (end < length) due[end * n + i] += starts / Bins;
                }
            }
            if (t < quarter) continue;
            int q = (t - quarter) / quarter % 4;
            rain[q] += wet;
            snow[q] += frozen;
            if (allowsRain) eligible[q]++;
        }

        int count = samples.Length / 4;
        for (int q = 0; q < 4; q++)
        {
            double share = Math.Clamp(rain[q] / count, 0, 1);
            if (!double.IsFinite(share) || !double.IsFinite(snow[q])) return false;
            // Sparse thaw windows are sensitive to daily variation and sampling phase.
            // Use words when rain is blocked most of the time or intermittent and rare.
            bool reliable = eligible[q] == count || (eligible[q] * 2 >= count && share >= 0.02);
            result[q] = new(share, Math.Clamp(snow[q] / count, 0, 1), reliable);
        }
        return true;
    }
}
