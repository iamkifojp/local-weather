// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace PlanetsmithLocalWeather;

/// <summary>
/// The random draws the offline weather was accepted with: a BLAKE2b hash of a short text seeds NumPy's default
/// generator (PCG64). The same text gives the same draws on every computer, and the game's own generator is never used.
/// </summary>
internal sealed partial class AtmosphereRandom
{
    private static readonly UInt128 Multiplier = new(0x2360ED051FC65DA4, 0x4385DF649FCCF645);
    private UInt128 state;
    private readonly UInt128 step;

    /// <param name="seed">At most 16 bytes, lowest byte first.</param>
    internal AtmosphereRandom(ReadOnlySpan<byte> seed)
    {
        if (seed.Length > 16)
            throw new ArgumentException("A seed has at most 16 bytes.", nameof(seed));
        Span<byte> bytes = stackalloc byte[16];
        bytes.Clear();
        seed.CopyTo(bytes);
        Span<uint> pool = stackalloc uint[4];
        uint hash = 0x43b0d7e5;
        uint Stir(uint value)
        {
            value ^= hash;
            hash *= 0x931e8875;
            value *= hash;
            return value ^ value >> 16;
        }
        for (int i = 0; i < 4; i++)
            pool[i] = Stir(BinaryPrimitives.ReadUInt32LittleEndian(bytes[(4 * i)..]));
        for (int from = 0; from < 4; from++)
            for (int to = 0; to < 4; to++)
                if (from != to)
                {
                    uint mixed = 0xca01f9dd * pool[to] - 0x4973f715 * Stir(pool[from]);
                    pool[to] = mixed ^ mixed >> 16;
                }
        Span<ulong> words = stackalloc ulong[4];
        hash = 0x8b51f9dd;
        for (int i = 0; i < 8; i++)
        {
            uint value = pool[i % 4] ^ hash;
            hash *= 0x58f38ded;
            value *= hash;
            value ^= value >> 16;
            words[i / 2] = i % 2 == 0 ? value : words[i / 2] | (ulong)value << 32;
        }
        step = new UInt128(words[2], words[3]) << 1 | 1;
        state = (step + new UInt128(words[0], words[1])) * Multiplier + step;
    }

    private ulong Next()
    {
        state = state * Multiplier + step;
        ulong high = (ulong)(state >> 64);
        return BitOperations.RotateRight(high ^ (ulong)state, (int)(high >> 58));
    }

    /// <summary>From 0 up to but not including 1.</summary>
    internal double Uniform() => (Next() >> 11) * (1.0 / 9007199254740992.0);

    /// <summary>A draw from the bell curve with mean 0 and spread 1.</summary>
    internal double Normal()
    {
        const double edge = 3.6541528853610088, inverse = 0.27366123732975828;
        while (true)
        {
            ulong bits = Next();
            int i = (int)(bits & 0xff);
            bits >>= 8;
            bool negative = (bits & 1) != 0;
            ulong size = bits >> 1 & 0x000fffffffffffff;
            double x = size * BitConverter.UInt64BitsToDouble(W[i]);
            if (negative)
                x = -x;
            if (size < K[i])
                return x;
            if (i == 0)
            {
                while (true)
                {
                    double over = -inverse * LogOnePlus(-Uniform()), y = -LogOnePlus(-Uniform());
                    if (y + y > over * over)
                        return (size >> 8 & 1) != 0 ? -(edge + over) : edge + over;
                }
            }
            double low = BitConverter.UInt64BitsToDouble(F[i]), high = BitConverter.UInt64BitsToDouble(F[i - 1]);
            if ((high - low) * Uniform() + low < Math.Exp(-0.5 * x * x))
                return x;
        }
    }

    private static double LogOnePlus(double x)
    {
        double sum = 1 + x;
        return sum == 1 ? x : Math.Log(sum) * x / (sum - 1);
    }

    private static readonly ulong[] Start =
    [
        0x6a09e667f3bcc908, 0xbb67ae8584caa73b, 0x3c6ef372fe94f82b, 0xa54ff53a5f1d36f1,
        0x510e527fade682d1, 0x9b05688c2b3e6c1f, 0x1f83d9abfb41bd6b, 0x5be0cd19137e2179,
    ];

    private static readonly byte[] Order =
    [
        0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15,
        14, 10, 4, 8, 9, 15, 13, 6, 1, 12, 0, 2, 11, 7, 5, 3,
        11, 8, 12, 0, 5, 2, 15, 13, 10, 14, 3, 6, 7, 1, 9, 4,
        7, 9, 3, 1, 13, 12, 11, 14, 2, 6, 5, 10, 4, 0, 15, 8,
        9, 0, 5, 7, 2, 4, 10, 15, 14, 1, 11, 12, 6, 8, 3, 13,
        2, 12, 6, 10, 0, 11, 8, 3, 4, 13, 7, 5, 15, 14, 1, 9,
        12, 5, 1, 15, 14, 13, 4, 10, 0, 7, 6, 3, 9, 2, 8, 11,
        13, 11, 7, 14, 12, 1, 3, 9, 5, 0, 15, 4, 8, 6, 2, 10,
        6, 15, 14, 9, 11, 3, 0, 8, 12, 2, 13, 7, 1, 4, 10, 5,
        10, 2, 8, 4, 7, 6, 1, 5, 15, 11, 9, 14, 3, 12, 13, 0,
    ];

    /// <summary>A whole number from the text, spread evenly over all 64 bits.</summary>
    internal static ulong Number(string text) => BinaryPrimitives.ReadUInt64BigEndian(Hash(text, 8));

    /// <summary>A number from 0 to 1 from the text.</summary>
    internal static double Share(string text) => Number(text) / 18446744073709551616.0;

    /// <summary>A draw from the bell curve with average 0 and spread 1.</summary>
    internal static double Bell(string text) => InverseNormal((Number(text) + .5) / 18446744073709551616.0);

    private static double Series(ReadOnlySpan<double> terms, double r)
    {
        double sum = 0;
        foreach (double term in terms)
            sum = sum * r + term;
        return sum;
    }

    /// <summary>Wichura's method AS 241 (1988), as Python's NormalDist uses.</summary>
    internal static double InverseNormal(double p)
    {
        double q = p - .5;
        if (Math.Abs(q) <= .425)
        {
            double r = .180625 - q * q;
            return q * Series([2509.0809287301226727, 33430.575583588128105, 67265.770927008700853, 45921.953931549871457,
                13731.693765509461125, 1971.5909503065514427, 133.14166789178437745, 3.387132872796366608], r) /
                Series([5226.495278852854561, 28729.085735721942674, 39307.89580009271061, 21213.794301586595867,
                    5394.1960214247511077, 687.1870074920579083, 42.313330701600911252, 1], r);
        }
        double tail = Math.Sqrt(-Math.Log(q <= 0 ? p : 1 - p)), size;
        if (tail <= 5)
            size = Series([7.7454501427834140764e-4, .0227238449892691845833, .24178072517745061177, 1.27045825245236838258,
                3.64784832476320460504, 5.7694972214606914055, 4.6303378461565452959, 1.42343711074968357734], tail - 1.6) /
                Series([1.05075007164441684324e-9, 5.475938084995344946e-4, .0151986665636164571966, .14810397642748007459,
                    .68976733498510000455, 1.6763848301838038494, 2.05319162663775882187, 1], tail - 1.6);
        else
            size = Series([2.01033439929228813265e-7, 2.71155556874348757815e-5, .0012426609473880784386, .026532189526576123093,
                .29656057182850489123, 1.7848265399172913358, 5.4637849111641143699, 6.6579046435011037772], tail - 5) /
                Series([2.04426310338993978564e-15, 1.4215117583164458887e-7, 1.8463183175100546818e-5, 7.868691311456132591e-4,
                    .0148753612908506148525, .13692988092273580531, .59983220655588793769, 1], tail - 5);
        return q < 0 ? -size : size;
    }

    /// <summary>BLAKE2b of the text, cut to the given number of bytes (1 to 64).</summary>
    internal static byte[] Hash(string text, int size)
    {
        byte[] data = Encoding.UTF8.GetBytes(text);
        Span<ulong> h = stackalloc ulong[8], v = stackalloc ulong[16], m = stackalloc ulong[16];
        Span<byte> block = stackalloc byte[128];
        Start.CopyTo(h);
        h[0] ^= 0x01010000 ^ (ulong)size;
        int at = 0;
        do
        {
            int length = Math.Min(128, data.Length - at);
            block.Clear();
            data.AsSpan(at, length).CopyTo(block);
            at += length;
            for (int i = 0; i < 16; i++)
                m[i] = BinaryPrimitives.ReadUInt64LittleEndian(block[(8 * i)..]);
            h.CopyTo(v);
            Start.CopyTo(v[8..]);
            v[12] ^= (ulong)at;
            if (at == data.Length)
                v[14] = ~v[14];
            for (int round = 0; round < 12; round++)
            {
                ReadOnlySpan<byte> s = Order.AsSpan(round % 10 * 16, 16);
                for (int i = 0; i < 4; i++)
                    Mix(v, i, 4 + i, 8 + i, 12 + i, m[s[2 * i]], m[s[2 * i + 1]]);
                for (int i = 0; i < 4; i++)
                    Mix(v, i, 4 + (i + 1) % 4, 8 + (i + 2) % 4, 12 + (i + 3) % 4, m[s[8 + 2 * i]], m[s[9 + 2 * i]]);
            }
            for (int i = 0; i < 8; i++)
                h[i] ^= v[i] ^ v[i + 8];
        }
        while (at < data.Length);
        byte[] all = new byte[64];
        for (int i = 0; i < 8; i++)
            BinaryPrimitives.WriteUInt64LittleEndian(all.AsSpan(8 * i), h[i]);
        return all[..size];
    }

    private static void Mix(Span<ulong> v, int a, int b, int c, int d, ulong x, ulong y)
    {
        v[a] += v[b] + x;
        v[d] = BitOperations.RotateRight(v[d] ^ v[a], 32);
        v[c] += v[d];
        v[b] = BitOperations.RotateRight(v[b] ^ v[c], 24);
        v[a] += v[b] + y;
        v[d] = BitOperations.RotateRight(v[d] ^ v[a], 16);
        v[c] += v[d];
        v[b] = BitOperations.RotateRight(v[b] ^ v[c], 63);
    }
}
