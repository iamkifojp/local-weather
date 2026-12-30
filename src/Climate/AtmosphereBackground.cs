// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using static System.Math;

namespace PlanetsmithLocalWeather;

/// <summary>The settings of the everyday wind that can be compared offline. The game always uses <see cref="Current"/>.</summary>
/// <param name="Births">How often highs and lows form, against the 6C-2 freeze.</param>
/// <param name="Travel">How fast they are carried, against the freeze.</param>
/// <param name="LowerSlope">Their pressure slope at 850 hPa as a share of the surface.</param>
/// <param name="UpperSlope">The same at 250 hPa.</param>
/// <param name="Background">Strength of <see cref="AtmosphereBackground"/>, against what ERA5 has over open sea.</param>
/// <param name="Winter">The chance that a low in the best place and season deepens into a winter cyclone. 0 for none.</param>
/// <param name="Rugged">How much rough ground around a colony slows its wind.</param>
internal sealed record WindRules(
    double Births = 1, double Travel = 1, double LowerSlope = .75, double UpperSlope = .35, double Background = 0, double Rugged = 0,
    bool LevelSea = false, int StormLate = 2, double StormSeaDecayH = 192, double StormAirDecayH = 60, int StormOldestH = 576,
    double StormApartDeg = 13.5, double StormRise = .7, double StormRate = AtmosphereStormBirths.Rate,
    bool SouthEase = false, double Winter = 0)
{
    /// <summary>The climate as accepted before 6C-3 and 6C-4.</summary>
    internal static readonly WindRules Frozen = new();
    /// <summary>Winds chosen in 6C-3 (docs/atmosphere/6c3-recalibration.md); sea levelling and storm births chosen in 6C-4 (docs/atmosphere/6c4b-births.md); gentler northward wind in the southern tropics chosen in 6C-5 (docs/atmosphere/6c5-checker.md); winter cyclones added in W1 (docs/atmosphere/w1-winter-cyclones.md).</summary>
    internal static readonly WindRules Current = new(
        Births: 2, Travel: 2.0 / 3, LowerSlope: .9, UpperSlope: .6, Background: .65, Rugged: 1.5,
        LevelSea: true, StormLate: 5, StormSeaDecayH: 48, StormAirDecayH: 24, StormOldestH: 144,
        StormApartDeg: 10.0, StormRise: 1.0, StormRate: .0678125, SouthEase: true, Winter: .5);
}

/// <summary>
/// Weak pressure changes that drift over the whole planet between the named highs and lows, so that no place keeps the same
/// wind for days. A sum of plain waves, fixed by the world's seed: any hour can be asked for first. Safe on any thread.
/// </summary>
internal sealed class AtmosphereBackground
{
    // Shape from ERA5 2018, docs/atmosphere/6c3-recalibration.md. Storm belts drift east and the tropics slowly west.
    private const int Waves = 40;
    private const double LeastTurns = 4, MostTurns = 16, EastDegADay = 9, WestDegADay = -2, FadeADay = .6;
    private const double OceanDrag = .13, EquatorDrag = .2;

    private readonly record struct Wave(double X, double Y, double Z, double Rate, double Phase);
    private readonly Wave[] storm, tropical;
    /// <summary>Makes the root mean square slope 1 hPa per degree.</summary>
    private static readonly double Size = MakeSize();

    internal AtmosphereBackground(int seed) => (storm, tropical) = (Make(seed, "storm"), Make(seed, "tropical"));

    private static double Turns(int k) => LeastTurns + (MostTurns - LeastTurns) * ((k * 7 % Waves + .5) / Waves);

    private static double MakeSize()
    {
        double sum = 0;
        for (int k = 0; k < Waves; k++)
            sum += Turns(k) * Turns(k) / 3;
        return 180 / PI / Sqrt(sum);
    }

    private static Wave[] Make(int seed, string name)
    {
        var random = new AtmosphereRandom(AtmosphereRandom.Hash($"{seed}|background|{name}", 8));
        double around = random.Uniform();
        // Every world gets the same spread from slow to quick changes, dealt out at random.
        var order = new int[Waves];
        for (int k = 0; k < Waves; k++)
        {
            int other = (int)(random.Uniform() * (k + 1));
            (order[k], order[other]) = (order[other], k);
        }
        var waves = new Wave[Waves];
        for (int k = 0; k < Waves; k++)
        {
            // Evenly spread directions, so that every place gets nearly the same share.
            double z = 1 - (k + random.Uniform()) / Waves, flat = Sqrt(1 - z * z), turn = 2 * PI * (around + k * .6180339887498949), size = Turns(k);
            double rate = FadeADay * Tan(PI * ((order[k] + .5) / Waves - .5));
            waves[k] = new(size * flat * Cos(turn), size * flat * Sin(turn), size * z, rate / 24, 2 * PI * random.Uniform());
        }
        return waves;
    }

    private static double Ease(double x, double from, double to) => Clamp((x - from) / (to - from), 0, 1) is var t ? t * t * (3 - 2 * t) : 0;

    /// <summary>
    /// Pressure slope, in hPa per degree, that gives over open sea the changing wind ERA5 has at a latitude, less what highs
    /// and lows already bring.
    /// </summary>
    private static double Strength(double latitude)
    {
        double y = Abs(latitude), wind = 1.3 + 5 * Ease(y, 5, 50) - 1.5 * Ease(y, 54, 76);
        double drag = EquatorDrag * Exp(-(y / 10) * (y / 10));
        return wind * Sqrt(Pow(Sin(y * PI / 180), 2) + OceanDrag * OceanDrag + drag * drag) / (.85 * AtmosphereWinds.SurfaceMs);
    }

    private static (double Storm, double Tropical) Shares(double latitude)
    {
        double part = PI / 2 * Ease(Abs(latitude), 14, 34), all = Strength(latitude);
        return (all * Sin(part), all * Cos(part));
    }

    /// <summary>Adds the pressure and its slope to the east and north, in hPa and hPa per degree, for a run of hours at a place.</summary>
    internal void Add(double strength, double lon, double lat, long first, double[] pressure, double[] east, double[] north)
    {
        Direction site = Direction.At(lon, lat);
        var (e, n) = site.Basis();
        var here = Shares(lat);
        var (above, below) = (Shares(lat + .5), Shares(lat - .5));
        Field(storm, EastDegADay, strength * here.Storm, strength * (above.Storm - below.Storm));
        Field(tropical, WestDegADay, strength * here.Tropical, strength * (above.Tropical - below.Tropical));

        void Field(Wave[] waves, double drift, double size, double change)
        {
            if (size == 0 && change == 0)
                return;
            var turned = new (double Sin, double Cos)[pressure.Length];
            for (int i = 0; i < turned.Length; i++)
                turned[i] = SinCos(drift * PI / 180 / 24 * (first + i));
            foreach (Wave w in waves)
            {
                // The pattern turns around the pole. Split into parts that do not depend on the hour.
                double p = w.X * site.X + w.Y * site.Y, q = w.X * site.Y - w.Y * site.X;
                double pn = w.X * n.X + w.Y * n.Y, qn = w.X * n.Y - w.Y * n.X, pe = w.X * e.X + w.Y * e.Y, qe = w.X * e.Y - w.Y * e.X;
                double still = w.Z * site.Z + w.Phase, stillNorth = w.Z * n.Z;
                for (int i = 0; i < pressure.Length; i++)
                {
                    long hour = first + i;
                    var (sin, cos) = turned[i];
                    var (high, wide) = SinCos(p * cos + q * sin + still - w.Rate * hour);
                    pressure[i] += size * Size * wide;
                    double slope = -size * Size * PI / 180 * high;
                    east[i] += slope * (pe * cos + qe * sin);
                    north[i] += slope * (pn * cos + qn * sin + stillNorth) + change * Size * wide;
                }
            }
        }
    }
}
