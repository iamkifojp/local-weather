// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using static System.Math;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Weather traits derivable from a planet's broad orbital scan (seasonal wind grid, 20-year typhoon tracks, and
/// each tile's own climate and hills) without running hourly simulations per tile.
/// </summary>
[Flags]
internal enum OrbitalTraits
{
    None = 0,
    WetSummer = 1 << 0,
    DryWinter = 1 << 1,
    SeaWind = 1 << 2,
    Windy = 1 << 3,
    Calm = 1 << 4,
    Monsoon = 1 << 5,
    Snow = 1 << 6,
    Dust = 1 << 9,
    Typhoons = 1 << 10,
    RareTyphoons = 1 << 11,
}

/// <summary>
/// Fast, zero-simulation site-filter lookup built once per planet from the already-computed seasonal wind grid
/// and 20-year typhoon catalogue. Safe on any thread.
/// </summary>
internal sealed class OrbitalFilter
{
    private const double Vary = .395, NearDeg = 12;
    // Straight-line fit on 200 sites against ten years of local wind (docs/atmosphere/6c6-final-values.md).
    private const double FitMs = -.03, FitTimes = 1.11, WindyMs = 3.6, CalmMs = 1.8;
    private const int NorthSummer = 1, SouthSummer = 3;
    private readonly WindField[] steady;
    private readonly float[] typhoonsPerYear = new float[AtmosphereGrid.Cells];

    internal OrbitalFilter(AtmosphereWinds winds, AtmosphereStorm[] storms20y)
    {
        // The usual wind on each of the four dates, with the change the game makes in the southern tropics.
        steady = new WindField[winds.Dates.Length];
        for (int d = 0; d < steady.Length; d++)
        {
            WindField w = winds.Dates[d].SurfaceWind;
            double[] ease = winds.SouthEase[d];
            steady[d] = !WindRules.Current.SouthEase ? w : new(w.East, AtmosphereGrid.Field((_, k) => w.North[k] + ease[k]));
        }

        // Stamp 20 years of actual storm footprints (wind edge or real rain reach) onto the 2.5° grid.
        var counts = new int[AtmosphereGrid.Cells];
        var visited = new HashSet<int>();
        foreach (AtmosphereStorm storm in storms20y)
        {
            visited.Clear();
            double own = AtmosphereStormWinds.OwnSize(storm);
            double rainReach = Min(NearDeg, 4.5 * own / Exp(Vary * Vary));
            for (int i = 0; i < storm.Shown; i++)
            {
                ref readonly StormFix fix = ref storm.Path[i];
                double width = AtmosphereStormWinds.Width(own, fix.SizeDeg, fix.Latitude);
                double windEdge = AtmosphereStormWinds.Shape(fix.WindMs, width).Edge;
                double reach = Min(NearDeg, Max(windEdge, fix.WindMs >= 7.5 ? rainReach : 0));
                if (reach <= 0)
                    continue;
                Direction centre = Direction.At(fix.Longitude, fix.Latitude);
                int r0 = Math.Clamp((int)((fix.Latitude + 90) / AtmosphereGrid.CellDeg), 0, AtmosphereGrid.Rows - 1);
                int rSpan = (int)Ceiling(reach / AtmosphereGrid.CellDeg) + 1;
                for (int dr = -rSpan; dr <= rSpan; dr++)
                {
                    int rr = r0 + dr;
                    if (rr < 0 || rr >= AtmosphereGrid.Rows)
                        continue;
                    double cellLat = AtmosphereGrid.Latitude[rr];
                    int cSpan = Min(AtmosphereGrid.Columns / 2,
                        (int)Ceiling(reach / (AtmosphereGrid.CellDeg * Max(.15, Cos(cellLat * PI / 180)))) + 1);
                    int c0 = Math.Clamp((int)((fix.Longitude + 180) / AtmosphereGrid.CellDeg), 0, AtmosphereGrid.Columns - 1);
                    for (int dc = -cSpan; dc <= cSpan; dc++)
                    {
                        int cc = (c0 + dc + AtmosphereGrid.Columns) % AtmosphereGrid.Columns;
                        double cellLon = -180 + (cc + .5) * AtmosphereGrid.CellDeg;
                        if (AtmosphereStorm.Distance(centre, Direction.At(cellLon, cellLat)) <= reach)
                            visited.Add(rr * AtmosphereGrid.Columns + cc);
                    }
                }
            }
            foreach (int cell in visited)
                counts[cell]++;
        }
        for (int k = 0; k < AtmosphereGrid.Cells; k++)
            typhoonsPerYear[k] = counts[k] / (float)AtmosphereStormSite.ExpectedYears;
    }

    // Approximate RMS speed (m/s) contributed by drifting waves & passing systems over land.
    private static double BgMs(double absLat)
    {
        double e = AtmosphereGrid.Ramp(absLat, 5, 50);
        double p = AtmosphereGrid.Ramp(absLat, 54, 76);
        return .65 * (1.3 + 5.0 * e - 1.5 * p) * .72;
    }

    /// <summary>Whether the usual wind over the year reaches a tile from the sea or a lake right beside it.</summary>
    internal bool OffSea(double lon, double lat, IReadOnlyList<NearbyTile> nearby)
    {
        var spot = new GridSpot(lon, lat);
        double east = 0, north = 0, best = 0;
        foreach (WindField w in steady)
            (east, north) = (east + spot.Of(w.East, true), north + spot.Of(w.North, true));
        var (e, n) = Direction.At(lon, lat).Basis();
        bool water = false;
        foreach (NearbyTile tile in nearby)
        {
            if (tile.Steps != 1)
                continue;
            Direction to = Direction.At(tile.LongitudeDeg, tile.LatitudeDeg);
            double x = to.Dot(e), y = to.Dot(n), against = -(x * east + y * north) / Max(Sqrt(x * x + y * y), 1e-12);
            if (against > best)
                (best, water) = (against, tile.Water);
        }
        return water;
    }

    /// <summary>Evaluates broad orbital weather traits for one land tile. Heavy snow and blizzards need the hours themselves.</summary>
    /// <param name="kept">The share of the region's wind that reaches the ground, from <see cref="AtmosphereLocalWind.Kept"/>.</param>
    internal OrbitalTraits Evaluate(in AtmospherePlace place, double kept, bool offSea, bool sandAllowed, bool typhoonsEnabled, bool stormsEnabled)
    {
        var (lon, lat, winterC, summerC) = (place.LongitudeDeg, place.LatitudeDeg, place.WinterC, place.SummerC);
        var (annualRainMm, dampness, monsoon) = (place.AnnualRainMm, place.Dampness, place.Monsoon);
        if (!double.IsFinite(lon + lat + winterC + summerC + annualRainMm + dampness + monsoon + kept))
            return OrbitalTraits.None;

        OrbitalTraits traits = OrbitalTraits.None;
        // The steady wind of each season, with the passing changes added in quadrature.
        var spot = new GridSpot(lon, lat);
        double passing = BgMs(Abs(lat)), meanMs = 0, warmMs = 0;
        for (int d = 0; d < steady.Length; d++)
        {
            double east = AtmosphereWinds.SurfaceMs * spot.Of(steady[d].East, true), north = AtmosphereWinds.SurfaceMs * spot.Of(steady[d].North, true);
            double ms = kept * Sqrt(east * east + north * north + passing * passing);
            meanMs += ms / steady.Length;
            if (d == (lat >= 0 ? NorthSummer : SouthSummer))
                warmMs = ms;
        }
        meanMs = FitMs + FitTimes * meanMs;

        if (offSea)
            traits |= OrbitalTraits.SeaWind;
        if (meanMs >= WindyMs)
            traits |= OrbitalTraits.Windy;
        else if (meanMs < CalmMs)
            traits |= OrbitalTraits.Calm;

        // Seasonal rain contrast (mirrors 1.2's warm-season monsoon / convective seasonality).
        double span = summerC - winterC;
        bool hasWetSeason = (monsoon >= .25 && annualRainMm >= 250) ||
            (annualRainMm >= 300 && dampness >= .30 && span >= 10 && summerC >= 10 && winterC <= 22);
        if (hasWetSeason)
        {
            traits |= OrbitalTraits.WetSummer;
            if (monsoon >= .35 || span >= 16 || dampness < 1.2)
                traits |= OrbitalTraits.DryWinter;
        }

        if (!stormsEnabled)
            return traits;

        // Monsoon rains
        if (monsoon >= StormLooks.MonsoonPlace && annualRainMm >= 350 && summerC > 1)
            traits |= OrbitalTraits.Monsoon;

        if (winterC <= 3.0 && annualRainMm >= 80 && dampness >= .25)
            traits |= OrbitalTraits.Snow;

        // Dust storms on dry warm terrain when winds can reach the dust threshold.
        if (sandAllowed && dampness < StormLooks.DryPlace && summerC >= StormLooks.DustC)
        {
            float raises = 6f + 5f * (float)Math.Clamp((dampness - .2) / (StormLooks.DryPlace - .2), 0, 1);
            if (warmMs * 2.8 >= raises)
                traits |= OrbitalTraits.Dust;
        }

        // Typhoons from the stamped 20-year planet tracks.
        if (typhoonsEnabled)
        {
            float rate = typhoonsPerYear[AtmosphereStormSea.CellAt(lon, lat)];
            if (rate >= .75f)
                traits |= OrbitalTraits.Typhoons;
            else if (rate >= .05f)
                traits |= OrbitalTraits.RareTyphoons;
        }

        return traits;
    }
}
