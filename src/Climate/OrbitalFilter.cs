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
    HeavySnow = 1 << 7,
    Blizzard = 1 << 8,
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
    private readonly float[] meanWindMs = new float[AtmosphereGrid.Cells];
    private readonly float[] coldWindMs = new float[AtmosphereGrid.Cells];
    private readonly float[] warmWindMs = new float[AtmosphereGrid.Cells];
    private readonly float[] typhoonsPerYear = new float[AtmosphereGrid.Cells];

    internal OrbitalFilter(AtmosphereWinds winds, AtmosphereStorm[] storms20y)
    {
        double southEase = WindRules.Current.SouthEase ? 1 : 0;
        for (int k = 0; k < AtmosphereGrid.Cells; k++)
        {
            double lat = AtmosphereGrid.Latitude[k / AtmosphereGrid.Columns];
            double absLat = Abs(lat);
            double bg = BgMs(absLat);
            double sum = 0;
            double[] dateMs = new double[winds.Dates.Length];
            for (int d = 0; d < winds.Dates.Length; d++)
            {
                var w = winds.Dates[d].SurfaceWind;
                double v = w.North[k];
                if (southEase > 0 && AtmosphereWinds.Days[d] is 20 or 35)
                    v += winds.SouthEase[d][k];
                double ms = AtmosphereWinds.SurfaceMs * Sqrt(w.East[k] * w.East[k] + v * v);
                // Combine steady seasonal wind with the synoptic/drifting RMS envelope in quadrature.
                dateMs[d] = Sqrt(ms * ms + bg * bg);
                sum += dateMs[d];
            }
            meanWindMs[k] = (float)(sum / winds.Dates.Length);
            // Winds.Days are [5, 20, 35, 50]; NH summer is day 20 (idx 1) and NH winter is day 50 (idx 3).
            int warmIdx = lat >= 0 ? 1 : 3;
            int coldIdx = lat >= 0 ? 3 : 1;
            warmWindMs[k] = (float)dateMs[warmIdx];
            coldWindMs[k] = (float)dateMs[coldIdx];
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

    private static float Shelter(int hilliness) => hilliness switch
    {
        <= 1 => 1.0f,
        2 => 0.90f,
        3 => 0.72f,
        _ => 0.35f,
    };

    /// <summary>Evaluates broad orbital weather traits for one land tile in O(1).</summary>
    internal OrbitalTraits Evaluate(
        double lon, double lat, double winterC, double summerC, double annualRainMm,
        double dampness, double inland, double monsoon, int hilliness,
        bool sandAllowed, bool typhoonsEnabled, bool stormsEnabled)
    {
        if (!double.IsFinite(lon + lat + winterC + summerC + annualRainMm + dampness + inland + monsoon))
            return OrbitalTraits.None;

        OrbitalTraits traits = OrbitalTraits.None;
        int cell = AtmosphereStormSea.CellAt(lon, lat);
        float shelter = Shelter(hilliness);
        float meanMs = meanWindMs[cell] * shelter;
        float coldMs = coldWindMs[cell] * shelter;
        float warmMs = warmWindMs[cell] * shelter;

        // Wind traits
        if (inland <= .15)
            traits |= OrbitalTraits.SeaWind;
        if (meanMs >= 3.3f)
            traits |= OrbitalTraits.Windy;
        else if (meanMs < 1.95f)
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

        // Snow, heavy snow (>= 3 mm/h) and blizzards (>= 3 mm/h and >= 8 m/s).
        if (winterC <= 3.0 && annualRainMm >= 80 && dampness >= .25)
        {
            traits |= OrbitalTraits.Snow;
            if (winterC <= -2.0 && annualRainMm >= 750 && dampness >= .85)
            {
                traits |= OrbitalTraits.HeavySnow;
                // Storm gusts roughly 2.4x the seasonal RMS reach 8 m/s in blizzards.
                if (coldMs * 2.4f >= StormLooks.WhiteoutMs)
                    traits |= OrbitalTraits.Blizzard;
            }
        }

        // Dust storms on dry warm terrain when winds can reach the dust threshold.
        if (sandAllowed && dampness < StormLooks.DryPlace && summerC >= StormLooks.DustC)
        {
            float raises = 6f + 5f * (float)Math.Clamp((dampness - .2) / (StormLooks.DryPlace - .2), 0, 1);
            if (warmMs * 2.8f >= raises)
                traits |= OrbitalTraits.Dust;
        }

        // Typhoons from the stamped 20-year planet tracks.
        if (typhoonsEnabled)
        {
            float rate = typhoonsPerYear[cell];
            if (rate >= .75f)
                traits |= OrbitalTraits.Typhoons;
            else if (rate >= .05f)
                traits |= OrbitalTraits.RareTyphoons;
        }

        return traits;
    }
}
