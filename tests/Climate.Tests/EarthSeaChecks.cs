// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather.Tests;

internal static class EarthSeaChecks
{
    private static void Require(bool ok, string message)
    {
        if (!ok)
            throw new Exception(message);
    }

    internal static void Check()
    {
        EarthSeaTable table = EarthSeaTable.Default;
        Require(table.WinterGrid.Length == EarthSeaTable.Cells, "Unexpected winter grid length.");
        Require(table.SummerGrid.Length == EarthSeaTable.Cells, "Unexpected summer grid length.");
        for (int i = 0; i < EarthSeaTable.Cells; i++)
        {
            double wi = table.WinterGrid[i];
            double su = table.SummerGrid[i];
            Require(double.IsFinite(wi) && wi is >= -40.0 and <= 40.0, $"Winter cell {i} out of range: {wi}");
            Require(double.IsFinite(su) && su is >= -40.0 and <= 40.0, $"Summer cell {i} out of range: {su}");
        }

        var (wWest, sWest) = table.Sample(-179.9, 5.0);
        var (wEast, sEast) = table.Sample(179.9, 5.0);
        Require(Math.Abs(wWest - wEast) < 0.2 && Math.Abs(sWest - sEast) < 0.2,
            $"Longitude wrap discontinuity: ({wWest:F3}, {sWest:F3}) vs ({wEast:F3}, {sEast:F3})");

        var (wWarmPool, sWarmPool) = table.Sample(140.0, 5.0);
        var (wColdTongue, sColdTongue) = table.Sample(-100.0, 0.0);
        double warmPoolMean = 0.5 * (wWarmPool + sWarmPool);
        double coldTongueMean = 0.5 * (wColdTongue + sColdTongue);
        Require(warmPoolMean > coldTongueMean + 2.0,
            $"Expected West Pacific warm pool ({warmPoolMean:F2} C) > East Pacific cold tongue ({coldTongueMean:F2} C) + 2 C.");

        // Synthetic latitude-only ocean + 1 land tile + 1 lake tile.
        const int perBand = 36;
        double[] bands = [0.0, 10.0, 20.0, 30.0];
        int total = bands.Length * perBand + 2;
        double[] lon = new double[total], lat = new double[total], el = new double[total];
        bool[] isLand = new bool[total], isOcean = new bool[total];
        double[] wiArr = new double[total], suArr = new double[total];
        int idx = 0;
        foreach (double b in bands)
        {
            for (int j = 0; j < perBand; j++, idx++)
            {
                lon[idx] = -180.0 + 360.0 * j / perBand;
                lat[idx] = b;
                el[idx] = -1000.0;
                isOcean[idx] = true;
                double mean = 27.0 * Math.Pow(Math.Cos(b * Math.PI / 180.0), 1.6) - 2.0;
                double amp = 3.0 + 19.0 * b / 90.0;
                wiArr[idx] = mean - amp;
                suArr[idx] = mean + amp;
            }
        }
        // Land tile and lake tile must never be modified.
        int landIdx = idx++;
        (lon[landIdx], lat[landIdx], el[landIdx], isLand[landIdx], wiArr[landIdx], suArr[landIdx]) = (138.9, 35.1, 200.0, true, 0.5, 30.0);
        int lakeIdx = idx++;
        (lon[lakeIdx], lat[lakeIdx], el[lakeIdx], wiArr[lakeIdx], suArr[lakeIdx]) = (136.0, 35.2, 85.0, 5.0, 25.0);

        AtmosphereTiles evenTiles = new(lon, lat, isLand, isOcean, el, wiArr, suArr, new double[360], new double[360]);
        AtmosphereTiles swapped = table.ApplyIfEven(evenTiles, out bool didSwap, out double evenSpread);
        Require(didSwap, $"Expected even sea to be swapped (spread {evenSpread:F4} C).");
        Require(evenSpread < 0.01, $"Expected near-zero spread on synthetic even sea, got {evenSpread:F4} C.");
        Require(swapped.WinterC[landIdx] == 0.5 && swapped.SummerC[landIdx] == 30.0, "Land tile was modified by sea swap.");
        Require(swapped.WinterC[lakeIdx] == 5.0 && swapped.SummerC[lakeIdx] == 25.0, "Lake tile was modified by sea swap.");
        var (expectedW0, expectedS0) = table.Sample(lon[0], lat[0]);
        Require(Math.Abs(swapped.WinterC[0] - expectedW0) < 1e-12 && Math.Abs(swapped.SummerC[0] - expectedS0) < 1e-12,
            "Ocean tile 0 did not match table sample.");

        // Uneven sea (east-west variation) must be left untouched.
        double[] unevenW = (double[])wiArr.Clone();
        double[] unevenS = (double[])suArr.Clone();
        for (int i = 0; i < total; i++)
        {
            if (!isOcean[i])
                continue;
            double delta = 2.0 * Math.Sin(lon[i] * Math.PI / 180.0);
            unevenW[i] += delta;
            unevenS[i] += delta;
        }
        AtmosphereTiles unevenTiles = evenTiles with { WinterC = unevenW, SummerC = unevenS };
        AtmosphereTiles kept = table.ApplyIfEven(unevenTiles, out bool unevenSwapped, out double unevenSpread);
        Require(!unevenSwapped, $"Expected uneven sea to be kept (spread {unevenSpread:F4} C).");
        Require(ReferenceEquals(kept, unevenTiles), "Expected uneven sea to return the exact same AtmosphereTiles instance.");

        Console.WriteLine($"EarthSeaChecks passed. WarmPool={warmPoolMean:F2} C, ColdTongue={coldTongueMean:F2} C, evenSpread={evenSpread:F4} C, unevenSpread={unevenSpread:F4} C.");
    }
}
