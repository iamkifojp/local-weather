// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Diagnostics;
using System.Linq;

namespace PlanetsmithLocalWeather;

/// <summary>The sea within 25° of the equator: its yearly mean, how much cooler it is at 20° than at the equator, and winter to summer.</summary>
internal readonly record struct SeaPattern(double MeanC, double FallC, double RangeC)
{
    internal const double Tropics = 25;
    // Below this share of the tropics the pattern says more about a few bays than about the planet.
    private const double LeastShare = .02;

    /// <summary>Null when the planet has too little tropical sea to measure.</summary>
    internal static SeaPattern? Of(AtmosphereTiles t)
    {
        double n = 0, x = 0, y = 0, xx = 0, xy = 0, s = 0, all = 0;
        for (int i = 0; i < t.LatitudeDeg.Length; i++)
        {
            if (Math.Abs(t.LatitudeDeg[i]) > Tropics) continue;
            all++;
            if (!t.IsOcean[i]) continue;
            double a = Math.Pow(t.LatitudeDeg[i] / 20, 2), b = .5 * (t.WinterC[i] + t.SummerC[i]);
            (n, x, y, xx, xy, s) = (n + 1, x + a, y + b, xx + a * a, xy + a * b, s + t.SummerC[i] - t.WinterC[i]);
        }
        double spread = xx - x * x / n;
        // All the sea at one latitude shows no fall. Real tropics have a spread of about .2 a tile.
        if (!(n > LeastShare * all) || !(spread > .01 * n)) return null;
        return new(y / n, -(xy - x * y / n) / spread, s / n);
    }
}

/// <summary>What the check found and changed, for the settings page and support. Temperatures in °C, storms in an average year.</summary>
/// <param name="Winds">Everyday wind and lows, which are never adjusted. Null without land.</param>
/// <param name="Own">The planet's own tropical sea, or null when there is too little to measure.</param>
/// <param name="Used">The tropical sea that typhoons feel. The same as <paramref name="Own"/> on most planets.</param>
/// <param name="MilderC">How much milder a planet the timing of rain and snow reads.</param>
/// <param name="Rate">What every chance of a typhoon was multiplied by.</param>
internal sealed record PlanetReport(int Seed, int Tiles, ulong Print, double Land, double Ocean, double ColdestC, double HottestC,
    double HighestM, PlanetWinds? Winds, SeaPattern? Own, SeaPattern? Used, double MilderC, double StormsFound, double StormsGoal, double StormsUsed, double Rate, double Seconds)
{
    internal bool SeaChanged => Own != Used;
    internal bool StormsChanged => Rate != 1;
    internal bool Changed => SeaChanged || StormsChanged || MilderC != 0;
}

/// <summary>
/// Keeps typhoons and rain believable on planets far from anything the rules were fitted on. It reads the planet's supplied
/// values and leaves ordinary planets exactly as they are. Everyday wind, temperature and yearly rain are never changed.
/// Ranges and evidence are in docs/atmosphere/6c5-checker.md. Uses no game objects. Safe on any thread.
/// </summary>
internal sealed class PlanetCheck
{
    /// <summary>Years counted for the average, which a world works out on loading anyway.</summary>
    internal const int Years = AtmosphereStormSite.ExpectedYears;
    internal const int MostStorms = 120;
    private const double Many = 90, ManyRoom = 15, ColdSea = 18, ColdRoom = 2;

    /// <summary>The planet's own winds, for everything but typhoons.</summary>
    internal required AtmosphereWinds Winds { get; init; }
    internal required AtmosphereStorms Storms { get; init; }
    /// <summary>What typhoons read. The very same object as the planet's own when nothing was eased.</summary>
    internal required AtmosphereTiles StormTiles { get; init; }
    internal required PlanetReport Report { get; init; }

    /// <summary>Leaves x alone up to the edge, then lets it rise ever more slowly, never past edge + room.</summary>
    internal static double Above(double x, double edge, double room) => x <= edge ? x : edge + (x - edge) / (1 + (x - edge) / room);
    internal static double Below(double x, double edge, double room) => -Above(-x, -edge, room);

    internal static SeaPattern Target(SeaPattern p) => new(Above(p.MeanC, 30, 2), Below(p.FallC, 2.5, 1), Above(p.RangeC, 17, 4));

    internal static PlanetCheck Run(AtmosphereTiles tiles, int seed)
    {
        long start = Stopwatch.GetTimestamp();
        WindRules rules = WindRules.Current;
        SeaPattern? own = SeaPattern.Of(tiles);
        AtmosphereTiles eased = own is { } sea ? Ease(tiles, sea) : tiles;
        var ordinary = new AtmosphereWinds(AtmosphereGrid.Build(tiles), rules.LevelSea);
        var winds = ReferenceEquals(eased, tiles) ? ordinary : new AtmosphereWinds(AtmosphereGrid.Build(eased), rules.LevelSea);

        AtmosphereStorms Try(double rate, bool guard) => new(winds, eased, seed, rate == 1 ? rules : rules with { StormRate = rules.StormRate * rate }, ordinary, guard) { Eased = rate };
        static double Average(AtmosphereStorms storms) => storms.Through(Years - 1).Length / (double)Years;

        AtmosphereStorms final = Try(1, true);
        double found = Average(final), rate = 1;
        // The guards must not hide how many storms there would be. Without any of them the count is already right.
        if (final.Guards != default)
            found = Average(Try(1, false));
        double goal = Above(found, Many, ManyRoom);
        if (goal < found)
        {
            // Fewer storms hold each other back less, so the count falls slower than the chances. Try once, then correct from what happened.
            rate = Math.Pow(goal / found, 2);
            double got = Average(Try(rate, false)), slope = Math.Clamp(Math.Log(got / found) / Math.Log(rate), .25, 1.5);
            rate = Math.Min(1, rate * Math.Pow(goal / got, 1 / slope));
            final = Try(rate, true);
        }
        double used = Average(final);

        int count = tiles.LatitudeDeg.Length;
        return new()
        {
            Winds = ordinary, Storms = final, StormTiles = eased,
            Report = new(seed, count, tiles.Fingerprint(), tiles.IsLand.Count(v => v) / (double)count, tiles.IsOcean.Count(v => v) / (double)count,
                Math.Min(tiles.WinterC.Min(), tiles.SummerC.Min()), Math.Max(tiles.WinterC.Max(), tiles.SummerC.Max()), tiles.ElevationM.Max(),
                PlanetWinds.Of(new(ordinary, seed), tiles),
                own, own is { } before && SeaPattern.Of(eased) is { } after ? Kept(before, after) : null, own is { } warmth ? Milder(warmth.MeanC) : 0,
                found, goal, used, rate, Stopwatch.GetElapsedTime(start).TotalSeconds),
        };
    }

    /// <summary>Measuring again moves the last digits of a value that was left alone. The report must not call that a change.</summary>
    private static SeaPattern Kept(SeaPattern own, SeaPattern used)
    {
        SeaPattern goal = Target(own);
        return new(goal.MeanC == own.MeanC ? own.MeanC : used.MeanC, goal.FallC == own.FallC ? own.FallC : used.FallC,
            goal.RangeC == own.RangeC ? own.RangeC : used.RangeC);
    }

    /// <summary>
    /// Away from the poles mostly the day's heat decides when it rains, so a very cold planet would lose its rain and snow.
    /// </summary>
    internal static double Milder(double seaC) => Below(seaC, ColdSea, ColdRoom) - seaC;

    /// <summary>The same object when the sea is inside every range.</summary>
    internal static AtmosphereTiles Ease(AtmosphereTiles t, SeaPattern old)
    {
        SeaPattern goal = Target(old);
        if (goal.RangeC != old.RangeC) t = Seasons(t, goal.RangeC / old.RangeC);
        if (goal.FallC != old.FallC) t = Fall(t, goal.FallC);
        if (goal.MeanC != old.MeanC) t = Warmer(t, goal.MeanC - old.MeanC);
        return t;
    }

    internal static AtmosphereTiles Seasons(AtmosphereTiles t, double times) => Change(t, (_, mean, half) => (mean, half * times));
    internal static AtmosphereTiles Warmer(AtmosphereTiles t, double by) => Change(t, (_, mean, half) => (mean + by, half));

    /// <summary>Tilts the tropical sea around its own mean. The change fades out between 25 and 40°, so it leaves no edge.</summary>
    internal static AtmosphereTiles Fall(AtmosphereTiles t, double goal)
    {
        double old = SeaPattern.Of(t)!.Value.FallC, centre = 0, count = 0;
        for (int i = 0; i < t.LatitudeDeg.Length; i++)
            if (t.IsOcean[i] && Math.Abs(t.LatitudeDeg[i]) <= SeaPattern.Tropics)
                (centre, count) = (centre + Math.Pow(t.LatitudeDeg[i] / 20, 2), count + 1);
        centre /= count;
        return Change(t, (i, mean, half) =>
        {
            double lat = Math.Abs(t.LatitudeDeg[i]);
            return (t.IsOcean[i] ? mean + (old - goal) * (Math.Pow(lat / 20, 2) - centre) * (1 - AtmosphereGrid.Ramp(lat, 25, 40)) : mean, half);
        });
    }

    private static AtmosphereTiles Change(AtmosphereTiles t, Func<int, double, double, (double Mean, double Half)> rule)
    {
        double[] cold = new double[t.WinterC.Length], warm = new double[t.WinterC.Length];
        for (int i = 0; i < cold.Length; i++)
        {
            var (mean, half) = rule(i, .5 * (t.WinterC[i] + t.SummerC[i]), .5 * (t.SummerC[i] - t.WinterC[i]));
            (cold[i], warm[i]) = (mean - half, mean + half);
        }
        return t with { WinterC = cold, SummerC = warm };
    }
}
