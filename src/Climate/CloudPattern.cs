// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather;

/// <summary>What the ten cloud types come to on the ground, from light to dark. A typhoon's rain cloud has no gaps.</summary>
internal enum CloudLook : byte { Clear, Hazy, Patches, Patterned, Dull, Rain, Storm, Typhoon }

/// <summary>How one sky lights the map.</summary>
/// <param name="Cover">The share of ground in moving shadow.</param>
/// <param name="Edge">How soft the shadow's edge is. 0 is a hard line.</param>
/// <param name="Dark">The share of light a moving shadow takes away.</param>
/// <param name="Even">Light over the whole map, before moving shadows. 1 is a clear day.</param>
/// <param name="Flat">How far the shadows of walls and trees fade. 1 leaves none.</param>
/// <param name="Rolls">False for separate heaps, true for rolls in loose rows and clumps.</param>
/// <param name="Span">How many cells wide the pattern is before it repeats.</param>
/// <param name="Blur">How far the shadow is blurred, in cells (the standard deviation).</param>
internal readonly record struct CloudShade(float Cover, float Edge, float Dark, float Even, float Flat, bool Rolls, int Span, float Blur)
{
    // Starting points, to be judged by eye. Wide edges let a shadow deepen all the way to its middle. Moving shadows stop at roofs and rock, so most of a storm's gloom is in Even.
    internal static CloudShade Of(CloudLook look) => look switch
    {
        CloudLook.Hazy => new(.50f, .50f, .05f, .925f, .75f, false, 256, 5f),
        CloudLook.Patches => new(.13f, .24f, .36f, 1f, 0f, false, 256, 6f),
        CloudLook.Patterned => new(.38f, .75f, .36f, 1f, .30f, true, 256, 5f),
        CloudLook.Dull => new(0f, 1f, 0f, .82f, .90f, false, 256, 0f),
        CloudLook.Rain => new(0f, 1f, 0f, .745f, .90f, false, 256, 0f),
        CloudLook.Storm => new(.74f, .30f, .25f, .76f, .60f, false, 640, 11f),
        CloudLook.Typhoon => new(0f, 1f, 0f, .60f, .90f, false, 256, 0f),
        _ => new(0f, 1f, 0f, 1f, 0f, false, 256, 0f),
    };
}

/// <summary>Cloud patterns that repeat without a seam. Uses no game objects and none of the game's random numbers.</summary>
internal static class CloudPattern
{
    internal const int Size = 256;

    /// <summary>
    /// A square pattern in which every value from 0 to 1 is equally common, so a chosen cover shades that share of the ground.
    /// </summary>
    internal static float[] Field(bool rolls)
    {
        var raw = new float[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float u = x / (float)Size, v = y / (float)Size;
                float noise = 0, weight = .5f;
                for (int period = rolls ? 8 : 7, octave = 0; octave < 4; octave++, period *= 2, weight *= .5f)
                    noise += weight * Noise(u * period, v * period, period, octave);
                // Bent, or the clouds look like discs.
                float bendX = Noise(u * 6, v * 6, 6, 21) + .5f * Noise(u * 14, v * 14, 14, 22);
                float bendY = Noise(u * 6, v * 6, 6, 23) + .5f * Noise(u * 14, v * 14, 14, 24);
                if (rolls)
                {
                    // Long rolls in loose rows. Some join into clumps and some thin out to scraps, with bright openings between.
                    var (near, next) = Nearest(u * 7 + .6f * bendX, v * 12 + .9f * bendY, 7, 12, .7f);
                    noise = next - near + .8f * noise + .6f * Noise(u * 4, v * 4, 4, 31);
                }
                else
                    noise = .8f * noise - Nearest(u * 4 + .6f * bendX, v * 4 + .6f * bendY, 4, 4, .6f).Near;
                raw[y * Size + x] = noise;
            }
        var order = new int[raw.Length];
        for (int i = 0; i < order.Length; i++)
            order[i] = i;
        Array.Sort((float[])raw.Clone(), order);
        for (int rank = 0; rank < order.Length; rank++)
            raw[order[rank]] = (rank + .5f) / order.Length;
        return raw;
    }

    /// <summary>How deep in shadow a point is, from 0 to 1.</summary>
    internal static float Shadow(float field, float cover, float edge)
    {
        if (cover <= 0f)
            return 0f;
        float t = Math.Clamp((field - (1f - cover)) / Math.Max(edge, .01f) + .5f, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    /// <summary>The whole shadow picture for one sky, blurred across its own seams.</summary>
    internal static float[] Picture(float[] field, in CloudShade shade)
    {
        var from = new float[field.Length];
        for (int i = 0; i < from.Length; i++)
            from[i] = Shadow(field[i], shade.Cover, shade.Edge);
        float sigma = shade.Blur * Size / shade.Span;
        if (sigma < .1f)
            return from;
        int reach = (int)MathF.Ceiling(3f * sigma);
        var weight = new float[2 * reach + 1];
        float sum = 0f;
        for (int i = -reach; i <= reach; i++)
            sum += weight[i + reach] = MathF.Exp(-i * i / (2f * sigma * sigma));
        for (int pass = 0; pass < 2; pass++)
        {
            var to = new float[from.Length];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float total = 0f;
                    for (int i = -reach; i <= reach; i++)
                        total += weight[i + reach] * (pass == 0 ? from[y * Size + ((x + i) & (Size - 1))] : from[((y + i) & (Size - 1)) * Size + x]);
                    to[y * Size + x] = total / sum;
                }
            from = to;
        }
        return from;
    }

    /// <summary>How many cells a shadow moves in one tick, east and north. Slowed so that a player can follow it.</summary>
    internal static (float East, float North) Drift(float windMs, float windFrom)
    {
        if (!(windMs >= 0f) || !float.IsFinite(windFrom))
            return (0f, 0f);
        float cells = Math.Clamp(windMs, .5f, 8f) / 60f, angle = windFrom * MathF.PI / 180f;
        return (-MathF.Sin(angle) * cells, -MathF.Cos(angle) * cells);
    }

    private static float Noise(float x, float y, int period, int salt)
    {
        int x0 = (int)MathF.Floor(x), y0 = (int)MathF.Floor(y);
        float fx = x - x0, fy = y - y0;
        float Corner(int dx, int dy)
        {
            float angle = Hash((x0 + dx) % period, (y0 + dy) % period, salt) * 2f * MathF.PI;
            return MathF.Cos(angle) * (fx - dx) + MathF.Sin(angle) * (fy - dy);
        }
        static float Ease(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
        float a = Ease(fx), b = Ease(fy);
        float low = Corner(0, 0) + a * (Corner(1, 0) - Corner(0, 0)), high = Corner(0, 1) + a * (Corner(1, 1) - Corner(0, 1));
        return low + b * (high - low);
    }

    /// <summary>
    /// Distances to the nearest two of one scattered point in each square. The nearest is low in the middle of a cloud, and
    /// the two are equal halfway between clouds. With an even number of rows, every second
    /// row is shifted by half a square, like bricks.
    /// </summary>
    private static (float Near, float Next) Nearest(float x, float y, int across, int along, float scatter)
    {
        int y0 = (int)MathF.Floor(y);
        float best = 9f, second = 9f;
        for (int j = -2; j <= 2; j++)
        {
            int cy = (y0 + j + 2 * along) % along;
            float shift = along % 2 == 0 && cy % 2 == 1 ? .5f : 0f;
            int x0 = (int)MathF.Floor(x - shift);
            for (int i = -2; i <= 2; i++)
            {
                int cx = (x0 + i + 2 * across) % across;
                float dx = x0 + i + shift + .5f + scatter * (Hash(cx, cy, 11) - .5f) - x;
                float dy = y0 + j + .5f + scatter * (Hash(cx, cy, 12) - .5f) - y;
                float d = dx * dx + dy * dy;
                if (d < best)
                    (best, second) = (d, best);
                else if (d < second)
                    second = d;
            }
        }
        return (MathF.Sqrt(best), MathF.Sqrt(second));
    }

    private static float Hash(int x, int y, int salt)
    {
        uint h = (uint)(x * 374761393 + y * 668265263 + salt * 1274126177 + 5122);
        h = (h ^ (h >> 13)) * 1274126177u;
        return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777216f;
    }
}
