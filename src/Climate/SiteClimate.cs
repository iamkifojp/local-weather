// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;

namespace PlanetsmithLocalWeather;

/// <summary>What a player would call an hour's weather, from mildest to worst. A typhoon's own rain counts as rain.</summary>
internal enum HourKind : byte { Dry, Rain, Snow, Monsoon, HeavySnow, DryLightning, Dust, Thunder, Blizzard }

/// <summary>How many days a year something happens, and when it happens most.</summary>
/// <param name="Peak">The quadrum with the most such days, from Aprimay.</param>
/// <param name="AllYear">No quadrum is clearly free of it.</param>
internal readonly record struct DaysAYear(double Days, int Peak, bool AllYear);

/// <summary>What the game knows about a site and the summary needs. Hours count from the start of the year.</summary>
/// <param name="SeasonC">The game's temperature for the time of year, without day and night, for each hour of the year.</param>
/// <param name="FixedC">The temperature of a biome that never changes.</param>
/// <param name="LocalTicks">How far the site's clock is ahead of the planet's.</param>
internal sealed record SiteInputs(AtmospherePlace Place, AtmosphereLocalWind? Wind, float[] SeasonC, float? FixedC, long LocalTicks,
    bool Sand, float Heat, float Cold, float Volcanic);

/// <summary>
/// A site described from several years of its own new weather: the same hours, temperatures and rules a colony there would
/// live through. Uses no game objects.
/// </summary>
internal sealed class SiteClimate
{
    internal const int Years = 10;
    private const int YearHours = AtmosphereSystems.YearHours, Quarter = YearHours / 4, Month = YearHours / 12, Kinds = (int)HourKind.Blizzard + 1;
    /// <summary>A wet half has to be rainier than the dry one by this much of the time, as in 1.1.</summary>
    private const double Distinct = .05;

    /// <summary>Shares of the time, for each quadrum and each twelfth from Aprimay.</summary>
    internal readonly Precipitation[] Quarters = new Precipitation[4], Months = new Precipitation[12];
    internal RainRange Range { get; private set; }
    internal readonly RainRange[] QuarterRanges = new RainRange[4];
    /// <summary>Average temperature from 6:00 to 18:00 local time, and overnight.</summary>
    internal readonly float[] DayC = new float[4], NightC = new float[4];
    internal TemperatureWhiskers? Temperatures { get; private set; }
    private readonly DaysAYear[] days = new DaysAYear[Kinds];
    /// <summary>Typhoons whose wind or rain reaches the site in a year, and the time of year most do.</summary>
    internal DaysAYear Typhoons { get; private set; }
    /// <summary>Those with gales here, counted over a longer time because they are rare.</summary>
    internal double GalesAYear { get; private set; }
    /// <summary>Winter storms that reach the site in a year, and the time of year most do.</summary>
    internal DaysAYear WinterStorms { get; private set; }
    /// <summary>The longest run of whole days without rain or snow in a middling year.</summary>
    internal int DryDays { get; private set; }
    /// <summary>The first twelfth of the wetter half of the year, or null when the halves are much alike.</summary>
    internal int? WetStart { get; private set; }

    /// <summary>Days with any of this kind. Snow counts every sort of snow.</summary>
    internal DaysAYear this[HourKind kind] => days[(int)kind];

    internal static HourKind Kind(in WeatherMoment m, in StormPlace place, float celsius, bool early, bool sand)
    {
        FallingKind falling = WeatherTransitions.ResolveFalling(m.Falling, celsius);
        StormLook look = StormLooks.Of(m, falling, place, celsius, early, sand);
        return look.Weather switch
        {
            StormWeather.SnowHard => look.Type == StormType.InlandSnow ? HourKind.Blizzard : HourKind.HeavySnow,
            StormWeather.SnowGentle => HourKind.Snow,
            StormWeather.Sandstorm => HourKind.Dust,
            StormWeather.DryThunderstorm => HourKind.DryLightning,
            StormWeather.RainyThunderstorm when !m.InTyphoon => HourKind.Thunder,
            _ when falling == FallingKind.Rain && m.EyeClear <= 0 => look.Type == StormType.Monsoon ? HourKind.Monsoon : HourKind.Rain,
            _ => HourKind.Dry,
        };
    }

    internal static bool IsRain(HourKind kind) => kind is HourKind.Rain or HourKind.Monsoon or HourKind.Thunder;
    internal static bool IsSnow(HourKind kind) => kind is HourKind.Snow or HourKind.HeavySnow or HourKind.Blizzard;

    internal static SiteClimate Of(AtmosphereWorld planet, SiteInputs site)
    {
        double usual = planet.Expected(site.Place);
        var years = new WeatherMoment[Years][];
        for (int y = 0; y < Years; y++)
            years[y] = planet.Year(site.Place, usual, y, site.Wind);
        return new(years, site, planet.Gales(site.Place));
    }

    internal SiteClimate(WeatherMoment[][] years, SiteInputs site, double gales)
    {
        GalesAYear = gales;
        var place = new StormPlace((float)site.Place.Dampness, (float)site.Place.Inland, (float)site.Place.Monsoon, (float)site.Place.LatitudeDeg);
        int n = years.Length, total = n * YearHours;
        var rain = new int[n, 4];
        var monthRain = new int[12];
        var monthSnow = new int[12];
        var warm = new double[4];
        var cool = new double[4];
        var warmHours = new int[4];
        var coolHours = new int[4];
        // By local day, so that one afternoon's storm is one day.
        var seen = new int[total / 24];
        var outdoor = new float[total];
        var season = new float[YearHours];
        Dictionary<ulong, int> storms = [], winter = [];
        for (int i = 0; i < total; i++)
        {
            int hour = i % YearHours;
            WeatherMoment m = years[i / YearHours][hour];
            // The last hours of a year already belong to the next one on the site's own clock. Wrap them round.
            long local = i + (long)Math.Floor((site.LocalTicks + WeatherSource.TicksPerHour / 2) / (double)WeatherSource.TicksPerHour);
            int at = (int)((local % total + total) % total), inYear = at % YearHours, quarter = inYear / Quarter;
            float celsius = site.FixedC ?? site.SeasonC[hour] + m.AnomalyC;
            outdoor[at] = celsius;
            season[inYear] = site.FixedC ?? site.SeasonC[hour];
            if (at % 24 is >= 6 and < 18)
                (warm[quarter], warmHours[quarter]) = (warm[quarter] + celsius, warmHours[quarter] + 1);
            else
                (cool[quarter], coolHours[quarter]) = (cool[quarter] + celsius, coolHours[quarter] + 1);
            HourKind kind = Kind(m, place, celsius, false, site.Sand);
            seen[at / 24] |= 1 << (int)kind | (IsSnow(kind) ? 1 << (int)HourKind.Snow : 0);
            if (IsRain(kind))
            {
                rain[at / YearHours, quarter]++;
                monthRain[inYear / Month]++;
            }
            else if (IsSnow(kind))
                monthSnow[inYear / Month]++;
            if (m is { InTyphoon: true, Passage: { } passage })
                storms.TryAdd(passage.Id, quarter);
            if (m.Winter is { } low)
                winter.TryAdd(low.Id, quarter);
        }

        for (int i = 0; i < 12; i++)
            Months[i] = new(monthRain[i] / (double)(n * Month), monthSnow[i] / (double)(n * Month), true);
        var spread = new double[n];
        for (int q = 0; q < 4; q++)
        {
            Quarters[q] = new((Months[3 * q].Rain + Months[3 * q + 1].Rain + Months[3 * q + 2].Rain) / 3,
                (Months[3 * q].Snow + Months[3 * q + 1].Snow + Months[3 * q + 2].Snow) / 3, true);
            (DayC[q], NightC[q]) = ((float)(warm[q] / warmHours[q]), (float)(cool[q] / coolHours[q]));
            for (int y = 0; y < n; y++)
                spread[y] = rain[y, q] / (double)Quarter;
            QuarterRanges[q] = Middle(spread);
        }
        for (int y = 0; y < n; y++)
            spread[y] = (rain[y, 0] + rain[y, 1] + rain[y, 2] + rain[y, 3]) / (double)YearHours;
        Range = Middle(spread);

        for (int k = 1; k < Kinds; k++)
        {
            var by = new double[4];
            for (int d = 0; d < seen.Length; d++)
                if ((seen[d] & 1 << k) != 0)
                    by[d % 60 / 15]++;
            days[k] = Spread(by, n);
        }
        Typhoons = Visits(storms);
        WinterStorms = Visits(winter);
        DaysAYear Visits(Dictionary<ulong, int> met)
        {
            var visits = new double[4];
            foreach (int q in met.Values)
                visits[q]++;
            return Spread(visits, n);
        }

        DryDays = Longest(seen, n);
        WetStart = Wettest();
        if (site.FixedC is { } same)
            Temperatures = TemperatureRange.TryFixed(same, out var still) ? still : null;
        else
            Temperatures = TemperatureRange.TryCalculate(season, outdoor, site.Heat, site.Cold, site.Volcanic, out var ranges) ? ranges : null;
    }

    /// <summary>Whether any of these fell that day, over whole years.</summary>
    private static int Longest(int[] seen, int years)
    {
        const int wet = 1 << (int)HourKind.Rain | 1 << (int)HourKind.Snow | 1 << (int)HourKind.Monsoon | 1 << (int)HourKind.HeavySnow |
            1 << (int)HourKind.Thunder | 1 << (int)HourKind.Blizzard;
        var longest = new int[years];
        int run = 0;
        for (int d = 0; d < seen.Length; d++)
        {
            run = (seen[d] & wet) != 0 ? 0 : run + 1;
            // A run that crosses New Year belongs to the year it ends in.
            longest[d / 60] = Math.Max(longest[d / 60], Math.Min(run, 60));
        }
        Array.Sort(longest);
        return longest[years / 2];
    }

    private static DaysAYear Spread(double[] by, int years)
    {
        double sum = by[0] + by[1] + by[2] + by[3];
        int peak = Array.IndexOf(by, Math.Max(Math.Max(by[0], by[1]), Math.Max(by[2], by[3])));
        return new(sum / years, peak, sum > 0 && Math.Min(Math.Min(by[0], by[1]), Math.Min(by[2], by[3])) >= .12 * sum);
    }

    // The middle eight of ten years.
    private static RainRange Middle(double[] years)
    {
        double[] sorted = [.. years];
        Array.Sort(sorted);
        int cut = sorted.Length / 10;
        return new(sorted[cut], sorted[^(1 + cut)]);
    }

    internal double Half(int start, bool snow = false)
    {
        double sum = 0;
        for (int i = 0; i < 6; i++)
            sum += Months[(start + i) % 12].Rain + (snow ? Months[(start + i) % 12].Snow : 0);
        return sum / 6;
    }

    // A cold half can have less rain only because it snows. That is not a dry season.
    private int? Wettest()
    {
        int best = 0;
        for (int s = 1; s < 12; s++)
            if (Half(s) > Half(best) + 1e-12)
                best = s;
        return Half(best) - Half(best + 6) + 1e-12 >= Distinct && Half(best, true) - Half(best + 6, true) + 1e-12 >= Distinct ? best : null;
    }
}

/// <summary>What the next hours hold: when the weather now ends, and the next rain, snow or dust after it.</summary>
/// <param name="Ends">When the weather now stops for at least two hours, or null when that is not in sight.</param>
/// <param name="Known">Whether every hour up to the end was known.</param>
internal readonly record struct SiteOutlook(HourKind Now, long? Ends, HourKind Next, long Starts, bool Known)
{
    internal static SiteOutlook Read(WeatherSource source, long now, long until, Func<long, HourKind> kind)
    {
        const int hour = WeatherSource.TicksPerHour;
        long at = Math.DivRem(now, hour).Quotient * hour;
        HourKind current = kind(at), next = HourKind.Dry;
        long? ends = null;
        long starts = 0;
        int dry = 0;
        bool known = true;
        for (long t = at + hour; t < until; t += hour)
        {
            if (!source.Covers(t))
            {
                known = false;
                break;
            }
            HourKind k = kind(t);
            dry = k == HourKind.Dry ? dry + 1 : 0;
            // A break of one hour does not end a spell.
            if (current != HourKind.Dry && ends == null)
            {
                if (dry == 2)
                    ends = t - hour;
            }
            else if (next == HourKind.Dry)
            {
                if (k != HourKind.Dry)
                    (next, starts) = (k, t);
            }
            else if (dry == 2)
                break;
            else if (k > next)
                next = k;
        }
        return new(current, ends, next, starts, known);
    }
}
