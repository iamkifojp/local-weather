using System;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>Rainy time as a percentage of each half-year.</summary>
internal readonly record struct RainyTime(double Summer, double Winter)
{
    internal double Annual => (Summer + Winter) / 2;
    internal double Separation => Summer - Winter;
}

/// <summary>
/// C# port of weather_sanity.py: warm Core TropicalRainforest after day eight, with the same limits.
/// The year starts at the spring midpoint, so the first half is summer. That matches the script, not
/// the game's calendar. Rain changes go through the runtime's own weight code.
/// </summary>
internal static class WeatherSimulation
{
    internal delegate float RainCurve(float share, float phase);

    private const int Day = 60000;
    private const int Year = 60 * Day;

    internal static RainyTime Run(int rainfall, float strength, RainCurve curve, int years, int seed)
    {
        Random random = new(seed);
        double x = (rainfall - 1300) / 2700.0;
        // Clear, Fog, DryThunderstorm, Rain, RainyThunderstorm, FoggyRain
        double[] eligible = [18, 1, 0.3, 2 * (1 + 2 * x), 1.7 * (1 + x), 1];
        double[] weights = new double[6];
        float share = WeatherTendency.MonsoonShare(1400f * strength, rainfall);
        long[] wet = new long[2];
        long time = 0, total = (long)years * Year;
        int previous = 0;
        while (time < total)
        {
            float phase = (float)Math.Sin(2 * Math.PI * (time % Year) / Year);
            float rain = curve(share, phase);
            double sum = 0;
            for (int i = 0; i < weights.Length; i++)
            {
                double weight = i >= 3 ? WeatherTendency.Apply((float)eligible[i], rain) : eligible[i];
                weights[i] = i == previous && i != 0 ? 0 : weight;
                sum += weights[i];
            }

            double pick = random.NextDouble() * sum;
            int next = 0;
            while (next < weights.Length - 1 && (pick -= weights[next]) >= 0)
                next++;
            previous = next;

            int duration = next is 2 or 4 ? random.Next(15000, 40001) : random.Next(16000, 160001);
            long end = Math.Min(time + duration, total);
            while (time < end)
            {
                long half = time / (Year / 2);
                long stop = Math.Min(end, (half + 1) * (Year / 2));
                if (next >= 3)
                    wet[half % 2] += stop - time;
                time = stop;
            }
        }
        double scale = 200.0 / total;
        return new RainyTime(wet[0] * scale, wet[1] * scale);
    }

    /// <summary>Averages many seeds and counts how often summer was the wetter half.</summary>
    internal static (RainyTime Mean, double WetterSummers) Average(int rainfall, float strength, RainCurve curve, int years, int seeds)
    {
        double summer = 0, winter = 0;
        int wetter = 0;
        for (int seed = 0; seed < seeds; seed++)
        {
            RainyTime run = Run(rainfall, strength, curve, years, seed);
            summer += run.Summer;
            winter += run.Winter;
            if (run.Separation > 0)
                wetter++;
        }
        return (new RainyTime(summer / seeds, winter / seeds), 100.0 * wetter / seeds);
    }
}
