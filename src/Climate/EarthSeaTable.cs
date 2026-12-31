// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Buffers.Binary;
using System.IO;
using System.Text;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Compact 2.5-degree winter and summer sea temperature table derived from ERA5 (1990-2019 climatology),
/// used by the Real Earth loader when the planet's own ocean temperature depends only on latitude.
/// Pure C# with no game references so offline checks and the runtime mod share the exact same logic.
/// </summary>
internal sealed class EarthSeaTable
{
    internal const int Rows = 72;
    internal const int Cols = 144;
    internal const int Cells = Rows * Cols;
    internal const double CellDeg = 2.5;
    internal const double EvenSeaLimitC = 0.35;
    internal const string ResourceName = "PlanetsmithLocalWeather.real-earth-sea.bin";

    private const int HeaderBytes = 12;
    private const int ExpectedBytes = HeaderBytes + Cells * 4;
    private const double BandHalfWidthDeg = 0.5;
    private const int MinBandTiles = 20;
    private const int MinBands = 3;
    private static readonly double[] CheckLatitudes = [0.0, 10.0, 20.0, 30.0];
    private static readonly byte[] Magic = Encoding.ASCII.GetBytes("LWSEA001");

    private static readonly Lazy<EarthSeaTable> defaultTable = new(LoadEmbedded);

    private readonly double[] winter;
    private readonly double[] summer;

    internal static EarthSeaTable Default => defaultTable.Value;

    internal double[] WinterGrid => winter;
    internal double[] SummerGrid => summer;

    private EarthSeaTable(double[] winter, double[] summer)
    {
        this.winter = winter;
        this.summer = summer;
    }

    private static EarthSeaTable LoadEmbedded()
    {
        using Stream stream = typeof(EarthSeaTable).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidDataException($"Embedded resource '{ResourceName}' was not found.");
        using MemoryStream buffer = new(ExpectedBytes);
        stream.CopyTo(buffer);
        byte[] bytes = buffer.ToArray();
        if (bytes.Length != ExpectedBytes)
            throw new InvalidDataException($"Expected {ExpectedBytes} bytes in '{ResourceName}', got {bytes.Length}.");
        for (int i = 0; i < Magic.Length; i++)
            if (bytes[i] != Magic[i])
                throw new InvalidDataException($"Invalid header magic in '{ResourceName}'.");

        ushort rows = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(8, 2));
        ushort cols = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(10, 2));
        if (rows != Rows || cols != Cols)
            throw new InvalidDataException($"Unexpected grid size {rows}x{cols} in '{ResourceName}'.");

        double[] wi = new double[Cells];
        double[] su = new double[Cells];
        int wiOffset = HeaderBytes;
        int suOffset = HeaderBytes + Cells * 2;
        for (int i = 0; i < Cells; i++)
        {
            wi[i] = BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(wiOffset + i * 2, 2)) / 100.0;
            su[i] = BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(suOffset + i * 2, 2)) / 100.0;
        }
        return new EarthSeaTable(wi, su);
    }

    /// <summary>Bilinearly samples the 2.5-degree table at the given longitude and latitude in degrees.</summary>
    internal (double WinterC, double SummerC) Sample(double lonDeg, double latDeg)
    {
        double y = Math.Clamp((latDeg + 90.0) / CellDeg - 0.5, 0.0, Rows - 1.0);
        int i0 = Math.Min((int)Math.Floor(y), Rows - 2);
        int i1 = i0 + 1;
        double fy = y - i0;

        double wrapped = lonDeg + 180.0 - 360.0 * Math.Floor((lonDeg + 180.0) / 360.0);
        double x = wrapped / CellDeg - 0.5;
        double floorX = Math.Floor(x);
        int j0 = (((int)floorX) % Cols + Cols) % Cols;
        int j1 = (j0 + 1) % Cols;
        double fx = x - floorX;

        double w00 = winter[i0 * Cols + j0], w01 = winter[i0 * Cols + j1];
        double w10 = winter[i1 * Cols + j0], w11 = winter[i1 * Cols + j1];
        double s00 = summer[i0 * Cols + j0], s01 = summer[i0 * Cols + j1];
        double s10 = summer[i1 * Cols + j0], s11 = summer[i1 * Cols + j1];

        double wi = (1.0 - fy) * ((1.0 - fx) * w00 + fx * w01) + fy * ((1.0 - fx) * w10 + fx * w11);
        double su = (1.0 - fy) * ((1.0 - fx) * s00 + fx * s01) + fy * ((1.0 - fx) * s10 + fx * s11);
        return (wi, su);
    }

    /// <summary>
    /// True when ocean mean temperatures vary by less than <see cref="EvenSeaLimitC"/> along latitude bands
    /// at 0, 10, 20, and 30°N. Used to avoid overwriting a planet that already carries east-west sea data.
    /// </summary>
    internal static bool IsEvenSea(int count, Func<int, bool> isOcean, Func<int, double> latDeg, Func<int, double> meanC, out double spreadC)
    {
        int bands = CheckLatitudes.Length;
        int[] n = new int[bands];
        double[] mean = new double[bands];
        double[] m2 = new double[bands];

        for (int i = 0; i < count; i++)
        {
            if (!isOcean(i))
                continue;
            double lat = latDeg(i);
            double t = meanC(i);
            if (!double.IsFinite(lat) || !double.IsFinite(t))
                continue;
            for (int b = 0; b < bands; b++)
            {
                if (Math.Abs(lat - CheckLatitudes[b]) > BandHalfWidthDeg)
                    continue;
                int c = ++n[b];
                double delta = t - mean[b];
                mean[b] += delta / c;
                double delta2 = t - mean[b];
                m2[b] += delta * delta2;
            }
        }

        double sumStd = 0.0;
        int validBands = 0;
        for (int b = 0; b < bands; b++)
        {
            if (n[b] < MinBandTiles)
                continue;
            sumStd += Math.Sqrt(m2[b] / n[b]);
            validBands++;
        }
        if (validBands < MinBands)
        {
            spreadC = double.NaN;
            return false;
        }
        spreadC = sumStd / validBands;
        return spreadC < EvenSeaLimitC;
    }

    internal static bool IsEvenSea(AtmosphereTiles tiles, out double spreadC) =>
        IsEvenSea(
            tiles.LatitudeDeg.Length,
            i => tiles.IsOcean[i],
            i => tiles.LatitudeDeg[i],
            i => 0.5 * (tiles.WinterC[i] + tiles.SummerC[i]),
            out spreadC);

    /// <summary>
    /// Returns a copy of <paramref name="tiles"/> with only ocean winter/summer replaced from this table when the sea is even;
    /// otherwise returns <paramref name="tiles"/> itself unchanged.
    /// </summary>
    internal AtmosphereTiles ApplyIfEven(AtmosphereTiles tiles, out bool swapped, out double spreadC)
    {
        if (!IsEvenSea(tiles, out spreadC))
        {
            swapped = false;
            return tiles;
        }

        int count = tiles.LatitudeDeg.Length;
        double[] wi = (double[])tiles.WinterC.Clone();
        double[] su = (double[])tiles.SummerC.Clone();
        for (int i = 0; i < count; i++)
        {
            if (!tiles.IsOcean[i])
                continue;
            (wi[i], su[i]) = Sample(tiles.LongitudeDeg[i], tiles.LatitudeDeg[i]);
        }
        swapped = true;
        return tiles with { WinterC = wi, SummerC = su };
    }
}
