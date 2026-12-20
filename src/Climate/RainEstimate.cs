// SPDX-License-Identifier: GPL-3.0-or-later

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
        int stepsPerQuadrum, Precipitation[] result, Precipitation[]? twelfths = null, int startTick = 0,
        int[]? scheduled = null)
    {
        int n = choices.Length;
        if (interval <= 0 || stepsPerQuadrum <= 0 || samples.Length == 0 || n == 0 ||
            samples.Length % (4L * stepsPerQuadrum) != 0 || result.Length != 4 ||
            (twelfths != null && (twelfths.Length != 12 || stepsPerQuadrum % 3 != 0 || startTick < 0)))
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
        // One choice index per midpoint, including the lead-in. -1 leaves the ordinary draw in charge.
        if (scheduled != null && (scheduled.Length != length || Array.Exists(scheduled, i => i < -1 || i >= n)))
            return false;
        // An expiry bucket holds the probability of weather i ending at a given time.
        var due = ArrayPool<double>.Shared.Rent(length * n);
        var invalid = ArrayPool<int>.Shared.Rent(length * n);
        try
        {
            Array.Clear(due, 0, length * n);
            return Advance(choices, samples, interval, stepsPerQuadrum, length, result, due, invalid, twelfths, startTick, scheduled);
        }
        finally
        {
            ArrayPool<double>.Shared.Return(due);
            ArrayPool<int>.Shared.Return(invalid);
        }
    }

    private static bool Advance(WeatherChoice[] choices, ClimateSample[] samples, int interval, int quarter,
        int length, Precipitation[] result, double[] due, int[] invalid, Precipitation[]? twelfths, int startTick, int[]? scheduled)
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
        var quadrums = new Totals[4];
        var months = new Totals[12];
        long monthTicks = (long)quarter * interval / 3;
        double wet = 0, frozen = 0;
        int lastDue = -1;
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

            int planned = scheduled?[t] ?? -1;
            if (planned >= 0 && weights[planned] > 0)
            {
                // Interrupt the entire ordinary distribution. Expire the selected weather at
                // the next sample so a return to normal respects its repeat restriction.
                if (lastDue >= t) Array.Clear(due, offset, (lastDue - t + 1) * n);
                wet = choices[planned].Rain ? 1 : 0;
                frozen = choices[planned].Snow ? 1 : 0;
                lastDue = t + 1;
                if (lastDue < length) due[lastDue * n + planned] = 1;
            }
            else
            {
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
                        if (end < length)
                        {
                            due[end * n + i] += starts / Bins;
                            lastDue = Math.Max(lastDue, end);
                        }
                    }
                }
            }
            if (t < quarter) continue;
            int q = (t - quarter) / quarter % 4;
            quadrums[q].Add(wet, frozen, allowsRain, 1);
            if (twelfths == null) continue;

            // Quadrums follow local midnight. The seasonal cycle uses absolute ticks.
            // An odd longitude offset can split a two-hour sample across two twelfths.
            long tick = startTick + (long)(t - quarter) * interval;
            int month = (int)(tick / monthTicks % 12);
            long first = Math.Min(interval, monthTicks - tick % monthTicks);
            months[month].Add(wet, frozen, allowsRain, first);
            if (first < interval)
                months[(month + 1) % 12].Add(wet, frozen, allowsRain, interval - first);
        }

        for (int q = 0; q < 4; q++)
            if (!quadrums[q].Read(out result[q])) return false;
        if (twelfths != null)
            for (int m = 0; m < 12; m++)
                if (!months[m].Read(out twelfths[m])) return false;
        return true;
    }

    private struct Totals
    {
        private double rain, snow;
        private long eligible, count;

        internal void Add(double wet, double frozen, bool allowsRain, long duration)
        {
            count += duration;
            rain += wet * duration;
            snow += frozen * duration;
            if (allowsRain) eligible += duration;
        }

        internal readonly bool Read(out Precipitation result)
        {
            double share = Math.Clamp(rain / count, 0, 1);
            // Sparse thaw windows are sensitive to daily variation and sampling phase.
            bool reliable = eligible == count || (eligible * 2 >= count && share >= 0.02);
            result = new(share, Math.Clamp(snow / count, 0, 1), reliable);
            return double.IsFinite(share) && double.IsFinite(snow);
        }
    }
}
