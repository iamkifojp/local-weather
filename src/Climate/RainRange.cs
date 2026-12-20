// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather;

/// <summary>Middle 80% of simulated rainy-time shares for a year or one quadrum.</summary>
internal readonly record struct RainRange(double Low, double High)
{
    // Called only after RainEstimate has validated the choices, trajectories and optional calendar.
    // Sampling complete spells preserves year-to-year variation that independent hourly draws would erase.
    internal static RainRange? Estimate(WeatherChoice[] choices, ClimateSample[] samples,
        int interval, int quarter, int[]? scheduled, RainRange[]? quadrums = null)
    {
        if (quadrums is { Length: not 4 } || choices.Length == 0 || interval <= 0 || quarter <= 0 || samples.Length == 0 ||
            samples.Length % (4L * quarter) != 0 || scheduled != null && scheduled.Length != samples.Length + quarter)
            return null;
        int year = 4 * quarter;
        int years = samples.Length / year;
        const int count = 100;
        Span<int> wet = stackalloc int[count * 5];
        wet.Clear();
        var weights = new double[choices.Length];
        var random = new Random(5122); // Private to this estimate. Never advance the game's RNG.
        for (int run = 0; run < count; run += years)
        {
            int current = -1, expiry = 0, early = 0;
            int end = quarter + Math.Min(years, count - run) * year;
            for (int t = 0; t < end; t++)
            {
                var sample = samples[(t + samples.Length - quarter) % samples.Length];
                int stage = scheduled?[t] ?? -1;
                if (stage < -1 || stage >= choices.Length) return null;
                if (stage >= 0 && choices[stage].Weight > 0 && Eligible(choices[stage], sample))
                {
                    current = stage;
                    expiry = t + 1;
                }
                else if (t >= expiry || (t >= early && !Eligible(choices[current], sample)))
                {
                    double total = 0;
                    for (int i = 0; i < choices.Length; i++)
                    {
                        ref readonly var c = ref choices[i];
                        if ((i != current || c.Repeatable) && Eligible(c, sample))
                            total += c.Weight * (c.ScaleRain ? sample.RainFactor : c.ScaleFog ? sample.FogFactor : 1);
                        weights[i] = total;
                    }
                    if (!(total > 0)) return null;
                    double roll = random.NextDouble() * total;
                    current = 0;
                    while (current < choices.Length - 1 && weights[current] <= roll) current++;
                    ref readonly var choice = ref choices[current];
                    double duration = (choice.MinTicks + (choice.MaxTicks - choice.MinTicks) * random.NextDouble()) / interval;
                    expiry = t + Math.Max(1, (int)Math.Round(duration));
                    early = t + Math.Max(1, (int)Math.Round(duration / 4));
                }
                if (t >= quarter && choices[current].Rain)
                {
                    int index = run + (t - quarter) / year;
                    wet[index]++;
                    int q = (t - quarter) / quarter % 4;
                    wet[(1 + q) * count + index]++;
                }
            }
        }
        if (quadrums != null)
            for (int q = 0; q < 4; q++)
                quadrums[q] = Middle(wet.Slice((q + 1) * count, count), quarter);
        return Middle(wet[..count], year);
    }

    private static RainRange Middle(Span<int> sorted, int length)
    {
        sorted.Sort();
        return new(sorted[10] / (double)length, sorted[89] / (double)length);
    }

    private static bool Eligible(in WeatherChoice choice, in ClimateSample sample) =>
        sample.Temperature >= choice.Minimum && sample.Temperature <= choice.Maximum;
}
