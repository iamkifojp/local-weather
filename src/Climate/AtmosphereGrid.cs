// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Concurrent;
using System.Numerics;

namespace PlanetsmithLocalWeather;

/// <summary>What the winds need from every surface tile, copied from the world. Temperatures are at ground level.</summary>
internal sealed record AtmosphereTiles(
    double[] LongitudeDeg, double[] LatitudeDeg, bool[] IsLand, bool[] IsOcean, double[] ElevationM,
    double[] WinterC, double[] SummerC, double[] TrackNorth, double[] TrackSouth)
{
    /// <summary>A number that changes when any value does, so that weather is never reused for a planet that was edited.</summary>
    internal ulong Fingerprint()
    {
        ulong sum = 14695981039346656037;
        void Mix(ulong value) => sum = System.Numerics.BitOperations.RotateLeft((sum ^ value) * 1099511628211, 29);
        foreach (double[] values in new[] { LongitudeDeg, LatitudeDeg, ElevationM, WinterC, SummerC, TrackNorth, TrackSouth })
            foreach (double value in values)
                Mix((ulong)System.BitConverter.DoubleToInt64Bits(value));
        for (int i = 0; i < IsLand.Length; i++)
            Mix((IsLand[i] ? 1ul : 0) | (IsOcean[i] ? 2ul : 0));
        return sum;
    }
}

/// <summary>
/// The world averaged onto cells of 2.5°, south to north and then west to east from 180°. Temperatures are at sea level.
/// Holds the shared arithmetic on the sphere. Fields are plain arrays of <see cref="Cells"/> values.
/// </summary>
internal sealed class AtmosphereGrid
{
    internal const int Rows = 72, Columns = 144, Cells = Rows * Columns;
    internal const double CellDeg = 2.5;
    internal const double LapseBaseM = 250, LapsePerM = .006, LapseMostC = 45;

    internal static readonly double[] Latitude = Row(i => -90 + CellDeg * (i + .5));
    internal static readonly double[] Cos = Row(i => Math.Cos(Latitude[i] * Math.PI / 180));
    internal static readonly double[] Sin = Row(i => Math.Sin(Latitude[i] * Math.PI / 180));

    internal required double[] Land { get; init; }
    internal required double[] Ocean { get; init; }
    internal required double[] LandElevationM { get; init; }
    internal required double[] RoughnessM { get; init; }
    internal required double[] LandWinterC { get; init; }
    internal required double[] LandSummerC { get; init; }
    internal required double[] WaterWinterC { get; init; }
    internal required double[] WaterSummerC { get; init; }
    /// <summary>Latitude measured from the planet's bent storm track.</summary>
    internal required double[] BeltLatitude { get; init; }

    internal static double[] Row(Func<int, double> value)
    {
        var row = new double[Rows];
        for (int i = 0; i < Rows; i++)
            row[i] = value(i);
        return row;
    }

    internal static double[] Field(Func<int, int, double> value)
    {
        var field = new double[Cells];
        for (int i = 0, k = 0; i < Rows; i++)
            for (int j = 0; j < Columns; j++, k++)
                field[k] = value(i, k);
        return field;
    }

    internal static double Ramp(double x, double low, double high)
    {
        double z = Math.Clamp((x - low) / (high - low), 0, 1);
        return z * z * (3 - 2 * z);
    }

    internal static AtmosphereGrid Build(AtmosphereTiles tiles)
    {
        var count = new int[Cells];
        double[] land = new double[Cells], ocean = new double[Cells], height = new double[Cells], square = new double[Cells],
            landHeight = new double[Cells], winter = new double[Cells], summer = new double[Cells],
            landWinter = new double[Cells], landSummer = new double[Cells];
        for (int n = 0; n < tiles.LatitudeDeg.Length; n++)
        {
            double lon = tiles.LongitudeDeg[n], lat = tiles.LatitudeDeg[n], z = tiles.ElevationM[n];
            if (!double.IsFinite(lon + lat + z + tiles.WinterC[n] + tiles.SummerC[n]))
                throw new ArgumentException($"Tile {n} has a missing value.");
            int k = Math.Clamp((int)Math.Floor((lat + 90) / CellDeg), 0, Rows - 1) * Columns +
                Math.Clamp((int)Math.Floor(Wrap(lon + 180) / CellDeg), 0, Columns - 1);
            double warmer = Math.Min(LapseMostC, Math.Max(0, z - LapseBaseM) * LapsePerM);
            double cold = tiles.WinterC[n] + warmer, warm = tiles.SummerC[n] + warmer;
            count[k]++;
            height[k] += z;
            square[k] += z * z;
            winter[k] += cold;
            summer[k] += warm;
            if (tiles.IsOcean[n])
                ocean[k]++;
            if (!tiles.IsLand[n])
                continue;
            land[k]++;
            landHeight[k] += Math.Max(z, 0);
            landWinter[k] += cold;
            landSummer[k] += warm;
        }

        double[] rough = new double[Cells], waterWinter = new double[Cells], waterSummer = new double[Cells];
        for (int k = 0; k < Cells; k++)
        {
            if (count[k] == 0)
                continue;
            double all = count[k], dry = land[k], wet = all - dry;
            waterWinter[k] = wet > 0 ? (winter[k] - landWinter[k]) / wet : winter[k] / all;
            waterSummer[k] = wet > 0 ? (summer[k] - landSummer[k]) / wet : summer[k] / all;
            landWinter[k] = dry > 0 ? landWinter[k] / dry : winter[k] / all;
            landSummer[k] = dry > 0 ? landSummer[k] / dry : summer[k] / all;
            landHeight[k] = dry > 0 ? landHeight[k] / dry : 0;
            double mean = height[k] / all;
            rough[k] = Math.Sqrt(Math.Max(0, square[k] / all - mean * mean));
            land[k] = dry / all;
            ocean[k] /= all;
        }
        // Cells without a tile, normally only beside the poles, copy the nearest one that has some.
        for (int k = 0; k < Cells; k++)
        {
            if (count[k] != 0)
                continue;
            int nearest = Nearest(k, count);
            foreach (double[] field in new[] { land, ocean, landHeight, rough, landWinter, landSummer, waterWinter, waterSummer })
                field[k] = field[nearest];
        }
        return new()
        {
            Land = land, Ocean = ocean, LandElevationM = landHeight, RoughnessM = rough, LandWinterC = landWinter,
            LandSummerC = landSummer, WaterWinterC = waterWinter, WaterSummerC = waterSummer,
            BeltLatitude = Field((i, k) => Belt(-180 + CellDeg * (k % Columns + .5), Latitude[i], tiles.TrackNorth, tiles.TrackSouth)),
        };
    }

    private static double Wrap(double degrees) => degrees - 360 * Math.Floor(degrees / 360);

    private static int Nearest(int cell, int[] count)
    {
        double lat = Latitude[cell / Columns] * Math.PI / 180;
        int best = -1;
        double closest = -2;
        for (int k = 0; k < Cells; k++)
        {
            if (count[k] == 0)
                continue;
            double other = Latitude[k / Columns] * Math.PI / 180;
            double turn = (k % Columns - cell % Columns) * CellDeg * Math.PI / 180;
            double dot = Math.Cos(lat) * Math.Cos(other) * Math.Cos(turn) + Math.Sin(lat) * Math.Sin(other);
            // Equal distances differ only by rounding. Keep the first.
            if (dot > closest + 1e-12)
                (closest, best) = (dot, k);
        }
        return best >= 0 ? best : throw new ArgumentException("The world has no tiles.");
    }

    /// <summary>Latitude measured from the bent storm track. Tracks hold one value per degree of longitude.</summary>
    internal static double Belt(double lon, double lat, double[] north, double[] south)
    {
        double[] track = lat < 0 ? south : north;
        double at = Wrap(lon + 180), west = Math.Floor(at), part = at - west;
        double shift = track[(int)west % 360] * (1 - part) + track[((int)west + 1) % 360] * part;
        double size = Math.Abs(lat);
        return (lat < 0 ? -1 : 1) * (size - shift * Math.Sin(2 * size * Math.PI / 180));
    }

    // One kernel per latitude. Columns shrink towards the poles, so the same distance covers more of them.
    private static readonly ConcurrentDictionary<double, double[][]> Kernels = new();

    private static double[] Kernel(double sigmaRadians)
    {
        const int half = Columns / 2;
        var pass = new double[half + 1];
        for (int m = 0; m <= half; m++)
            pass[m] = Math.Exp(-.5 * Math.Min(m * sigmaRadians * (m * sigmaRadians), 80));
        var kernel = new double[Columns];
        for (int j = 0; j < Columns; j++)
        {
            double sum = pass[0] + (j % 2 == 0 ? pass[half] : -pass[half]);
            for (int m = 1; m < half; m++)
                sum += 2 * pass[m] * Math.Cos(2 * Math.PI * (m * j % Columns) / Columns);
            kernel[j] = sum / Columns;
        }
        return kernel;
    }

    /// <summary>Spreads one row of values around its circle of latitude. The kernel is the same in both directions.</summary>
    private static void Spread(ReadOnlySpan<double> row, double[] kernel, Span<double> result)
    {
        Span<double> twice = stackalloc double[2 * Columns];
        row.CopyTo(twice);
        row.CopyTo(twice[Columns..]);
        int width = Vector<double>.Count;
        for (int j = 0; j < Columns; j++)
        {
            ReadOnlySpan<double> from = twice.Slice(j, Columns);
            var sum = Vector<double>.Zero;
            int n = 0;
            for (; n <= Columns - width; n += width)
                sum += new Vector<double>(from[n..]) * new Vector<double>(kernel, n);
            double total = Vector.Sum(sum);
            for (; n < Columns; n++)
                total += from[n] * kernel[n];
            result[j] = total;
        }
    }

    /// <summary>Smooths by a distance in degrees, across the poles and around the date line.</summary>
    internal static double[] Smooth(double[] field, double sigma)
    {
        double cells = sigma / CellDeg;
        int radius = Math.Max(1, (int)Math.Ceiling(3 * cells));
        var weights = new double[2 * radius + 1];
        double total = 0;
        for (int n = -radius; n <= radius; n++)
            total += weights[n + radius] = Math.Exp(-.5 * (n / cells) * (n / cells));

        var kernels = Kernels.GetOrAdd(sigma, static s =>
        {
            var rows = new double[Rows][];
            for (int i = 0; i < Rows; i++)
                rows[i] = Kernel(s * Math.PI / 180 / Math.Max(Cos[i], 1e-4));
            return rows;
        });
        var result = new double[Cells];
        Span<double> row = stackalloc double[Columns];
        for (int i = 0; i < Rows; i++)
        {
            row.Clear();
            for (int n = -radius; n <= radius; n++)
            {
                double weight = weights[n + radius] / total;
                int from = i + n;
                bool over = from < 0 || from >= Rows;
                if (from < 0)
                    from = Math.Min(-from - 1, Rows - 1);
                else if (from >= Rows)
                    from = Math.Max(2 * Rows - 1 - from, 0);
                ReadOnlySpan<double> source = field.AsSpan(from * Columns, Columns);
                int turn = over ? Columns / 2 : 0;
                for (int j = 0; j < Columns; j++)
                    row[j] += weight * source[j < turn ? j + turn : j - turn];
            }
            Spread(row, kernels[i], result.AsSpan(i * Columns, Columns));
        }
        return result;
    }

    /// <summary>Smooths one value per longitude, as if on the equator.</summary>
    internal static double[] SmoothAround(double[] row, double sigma)
    {
        var result = new double[Columns];
        Spread(row, Kernel(sigma * Math.PI / 180), result);
        return result;
    }

    /// <summary>Change per degree towards the east and the north.</summary>
    internal static (double[] East, double[] North) Slope(double[] p)
    {
        double[] east = new double[Cells], north = new double[Cells];
        for (int i = 0, k = 0; i < Rows; i++)
        {
            double cos = Math.Max(Cos[i], 1e-4);
            for (int j = 0; j < Columns; j++, k++)
            {
                int across = (j + Columns / 2) % Columns;
                double above = i < Rows - 1 ? p[k + Columns] : p[i * Columns + across];
                double below = i > 0 ? p[k - Columns] : p[across];
                north[k] = (above - below) / (2 * CellDeg);
                east[k] = (p[East(k)] - p[West(k)]) / (2 * CellDeg) / cos;
            }
        }
        return (east, north);
    }

    internal static int East(int k) => k % Columns == Columns - 1 ? k - Columns + 1 : k + 1;
    internal static int West(int k) => k % Columns == 0 ? k + Columns - 1 : k - 1;
}
