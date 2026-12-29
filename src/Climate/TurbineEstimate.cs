// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather;

/// <summary>One ordinary model year for an unobstructed stock turbine. Vanilla uses direction retention only.</summary>
internal sealed record TurbineEstimate(float MeanMs, int From, float[] SeasonalMs, float NorthSouth, float EastWest,
    float WeakShare, TurbineMode Speed, TurbineMode Direction)
{
    internal float Best => Math.Max(NorthSouth, EastWest);
    internal bool Poor => Speed != TurbineMode.Vanilla && (Best < 345f || WeakShare >= .75f);

    internal static TurbineEstimate? Calculate(AtmosphereSystems systems, AtmospherePlace place, AtmosphereLocalWind local,
        TurbineMode speed, TurbineMode direction)
    {
        // Same hourly inputs as AtmosphereWorld.Year before its separate typhoon overlay.
        SiteWeather site = AtmosphereWeather.Year(systems, place, 0);
        var sample = new (float Ms, float From)[site.Count];
        for (int i = 0; i < site.Count; i++)
        {
            var wind = local.At(site.FirstHour + i, site.WindMs[i], site.WindFrom[i], site.Sky.Cover[i], site.UsualC[i]);
            sample[i] = ((float)wind.Ms, (float)wind.From);
        }
        return Measure(sample, speed, direction);
    }

    internal static TurbineEstimate? Measure(ReadOnlySpan<(float Ms, float From)> sample, TurbineMode speed, TurbineMode direction)
    {
        if (sample.Length != AtmosphereSystems.YearHours)
            return null;
        int[] count = new int[8];
        float[] seasons = new float[4];
        int quarter = sample.Length / 4, weakNS = 0, weakEW = 0;
        double total = 0, ns = 0, ew = 0;
        for (int i = 0; i < sample.Length; i++)
        {
            var (ms, from) = sample[i];
            if (!float.IsFinite(ms) || ms < 0f)
                return null;
            total += ms;
            seasons[i / quarter] += ms / quarter;
            if (ms > 0f && float.IsFinite(from))
                count[(int)MathF.Floor(from / 45f + .5f) & 7]++;
            // At landing there is no native wind noise for this map. Weight directions equally in time.
            float wind = TurbinePower.Speed(speed, 1f, ms, 0f);
            float n = TurbinePower.Output(direction, wind, from, false);
            float e = TurbinePower.Output(direction, wind, from, true);
            ns += n;
            ew += e;
            if (n < .15f) weakNS++;
            if (e < .15f) weakEW++;
        }
        int best = -1;
        for (int i = 0; i < count.Length; i++)
            if (count[i] > 0 && (best < 0 || count[i] > count[best])) best = i;
        double scale = (speed == TurbineMode.Vanilla ? 100d : 2300d) / sample.Length;
        return new((float)(total / sample.Length), best, seasons, (float)(ns * scale), (float)(ew * scale),
            (float)(ew > ns ? weakEW : weakNS) / sample.Length, speed, direction);
    }
}
