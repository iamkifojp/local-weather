// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using static System.Math;

namespace PlanetsmithLocalWeather;

/// <summary>A tile near a colony.</summary>
/// <param name="Hills">RimWorld's hilliness: 1 flat, 2 small hills, 3 large hills, 4 mountainous, 5 impassable.</param>
/// <param name="Steps">How many tiles away, 1 to 3.</param>
internal readonly record struct NearbyTile(
    double LongitudeDeg, double LatitudeDeg, double ElevationM, int Hills, bool Water, double WinterC, double SummerC, int Steps);

/// <summary>
/// How the ground within three tiles of a colony changes the region's wind: shelter, gaps, slope winds and sea breezes.
/// With <see cref="WindRules.Frozen"/> the same rule as tools/atmosphere/local_4b.py. 6C-3 added shelter among hills. Uses no game objects. Safe on any thread.
/// </summary>
internal sealed class AtmosphereLocalWind
{
    // The accepted 4B-1 rule. Shelter is a design choice, because Earth's data is too smooth to settle its strength.
    private const double Shelter = .62, Ahead = .8, Turning = .6, BreezeMs = 2.5;
    private const double HalfBarrierM = 400, HalfSlopeM = 120, GapOne = .4, GapBoth = .8, FadeMs = 8;
    // The cosine of the angle, about 37°, beyond which ground is not in the wind's way.
    private const double Cone = .8;
    private const double LeastMs = .05;

    private static readonly double[] ReliefM = [0, 0, 100, 250, 600, 1000], Weight = [1, .7, .4];

    // One entry for each nearby tile: its direction, its weight and how far it rises above the colony.
    private readonly double[] east, north, weight, wall;
    private readonly double rugged, exposed, slope, coast, upEast, upNorth, inEast, inNorth, seaWinterC, seaSummerC, latitude, longitude;

    internal AtmosphereLocalWind(in AtmospherePlace place, int hills, IReadOnlyList<NearbyTile> nearby, WindRules? rules = null)
    {
        int count = nearby.Count;
        (east, north, weight, wall) = (new double[count], new double[count], new double[count], new double[count]);
        (longitude, latitude) = (place.LongitudeDeg, place.LatitudeDeg);
        // A colony stands on its tile's ground, part of the way up its hills.
        double own = Max(place.ElevationM, 0) + .5 * Relief(hills), all = 0, rises = 0, wet = 0, rough = Relief(hills);
        double slopeEast = 0, slopeNorth = 0, seaEast = 0, seaNorth = 0;
        for (int i = 0; i < count; i++)
        {
            NearbyTile tile = nearby[i];
            (east[i], north[i]) = Toward(tile.LongitudeDeg, tile.LatitudeDeg);
            double w = weight[i] = Weight[Clamp(tile.Steps, 1, 3) - 1];
            double rise = (tile.Water ? 0 : Max(tile.ElevationM, 0) + Relief(tile.Hills)) - own;
            wall[i] = Max(rise, 0) * w;
            all += w;
            rough += w * (tile.Water ? 0 : Relief(tile.Hills));
            rises += rise * w;
            (slopeEast, slopeNorth) = (slopeEast + rise * w * east[i], slopeNorth + rise * w * north[i]);
            if (!tile.Water)
                continue;
            wet += w;
            (seaEast, seaNorth) = (seaEast - w * east[i], seaNorth - w * north[i]);
            (seaWinterC, seaSummerC) = (seaWinterC + w * tile.WinterC, seaSummerC + w * tile.SummerC);
        }
        // Hills all around slow the wind whichever way it blows.
        rugged = 1 / (1 + (rules ?? WindRules.Current).Rugged * Pow(rough / (1 + all) / 500, 2));
        if (all == 0)
            return;
        double above = Max(-rises / all, 0);
        exposed = above / (above + HalfBarrierM);
        (upEast, upNorth, slope) = Unit(slopeEast / all, slopeNorth / all);
        // Land that stays frozen already has its own downhill wind in the regional wind.
        slope = place.SummerC < 0 ? 0 : slope / (slope + HalfSlopeM);
        (inEast, inNorth, coast) = Unit(seaEast / all, seaNorth / all);
        coast = Min(1, coast / .25);
        if (wet > 0)
            (seaWinterC, seaSummerC) = (seaWinterC / wet, seaSummerC / wet);
    }

    /// <summary>The wind at the colony. Directions are where it comes from, clockwise from north, or not a number in still air.</summary>
    /// <param name="landC">The season's average temperature at the colony.</param>
    internal (double Ms, double From) At(long hour, double regionMs, double regionFrom, double cover, double landC)
    {
        double e = 0, n = 0;
        if (!double.IsNaN(regionFrom))
            (e, n) = Terrain(-Sin(regionFrom * PI / 180), -Cos(regionFrom * PI / 180), regionMs);
        var (breezeEast, breezeNorth) = Breeze(hour, regionMs, cover, landC);
        (e, n) = (e + breezeEast, n + breezeNorth);
        double size = Sqrt(e * e + n * n), from = Atan2(-e, -n) * 180 / PI;
        return (size, size < LeastMs ? double.NaN : from < 0 ? from + 360 : from);
    }

    /// <summary>The share of the region's wind that the ground lets through, averaged over eight directions. Breezes left out.</summary>
    internal double Kept
    {
        get
        {
            double all = 0;
            for (int d = 0; d < 8; d++)
            {
                var (e, n) = Terrain(Sin(d * PI / 4), Cos(d * PI / 4), 1);
                all += Sqrt(e * e + n * n) / 8;
            }
            return all;
        }
    }

    private (double East, double North) Terrain(double e, double n, double speed)
    {
        double behind = Barrier(-e, -n), ahead = Barrier(e, n), left = Barrier(-n, e), right = Barrier(n, -e);
        double gap = Max(1 - 1.6 * behind, 0) * (1 - ahead) * (GapOne * Max(left, right) + GapBoth * Min(left, right));
        double factor = Max(1 - Shelter * behind - Ahead * Shelter * ahead + gap + .5 * exposed, .1);

        // The part of the wind that blows into the wall ahead is bent along it.
        double wallEast = 0, wallNorth = 0;
        for (int i = 0; i < wall.Length; i++)
        {
            double push = wall[i] * Max(east[i] * e + north[i] * n, 0);
            (wallEast, wallNorth) = (wallEast + push * east[i], wallNorth + push * north[i]);
        }
        (wallEast, wallNorth, _) = Unit(wallEast, wallNorth);
        double into = Turning * ahead * Max(e * wallEast + n * wallNorth, 0);
        (e, n, _) = Unit(e - into * wallEast, n - into * wallNorth);
        speed *= rugged;
        return (speed * factor * e, speed * factor * n);
    }

    /// <summary>Uphill and onshore on sunny days, downhill and offshore at night. Cloud and a strong regional wind hide both.</summary>
    private (double East, double North) Breeze(long hour, double speed, double cover, double landC)
    {
        double beat = Cos(2 * PI * (AtmosphereWeather.SolarHour(hour, longitude) - 15) / 24);
        double season = Cos(2 * PI * (hour / 24.0 - 20) / 60), warm = .5 + .5 * season * Sign(latitude);
        double noon = Max(Cos((latitude - 23.4 * season) * PI / 180), 0);
        double day = Max(beat, 0) * Clamp(noon / .8, 0, 1), night = Max(-beat, 0);
        double size = BreezeMs * (1 - .8 * cover) * Clamp(1 - speed / FadeMs, 0, 1);
        double hill = size * slope * (day - .7 * night);
        // In the afternoon the land is about 5 °C warmer than its average.
        double warmer = landC + 5 - (seaWinterC * (1 - warm) + seaSummerC * warm);
        double sea = .9 * size * coast * (day * Clamp(warmer / 6, 0, 1) - .4 * night);
        return (hill * upEast + sea * inEast, hill * upNorth + sea * inNorth);
    }

    /// <summary>How far the skyline blocks one direction, 0 for open. A broken skyline lets most of the wind through.</summary>
    private double Barrier(double e, double n)
    {
        double high = 0, all = 0;
        for (int i = 0; i < wall.Length; i++)
        {
            double facing = Clamp((east[i] * e + north[i] * n - Cone) / (1 - Cone), 0, 1);
            (high, all) = (high + wall[i] * facing, all + weight[i] * facing);
        }
        double b = high / Max(all, 1e-12);
        b /= b + HalfBarrierM;
        return b * Sqrt(b / .6);
    }

    private static double Relief(int hills) => ReliefM[Clamp(hills, 0, 5)];

    private static (double East, double North, double Size) Unit(double e, double n)
    {
        double size = Sqrt(e * e + n * n);
        return size < 1e-12 ? (0, 0, size) : (e / size, n / size, size);
    }

    /// <summary>The direction of another place, on the flat ground at the colony.</summary>
    private (double East, double North) Toward(double lon, double lat)
    {
        double y = latitude * PI / 180, x = longitude * PI / 180, v = lat * PI / 180, u = lon * PI / 180;
        double e = Cos(v) * Sin(u - x), n = Sin(v) * Cos(y) - Cos(v) * Sin(y) * Cos(u - x);
        (e, n, _) = Unit(e, n);
        return (e, n);
    }
}
