// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather;

/// <summary>The high streaks ahead of a winter storm. Uses no game objects and none of the game's random numbers.</summary>
internal static class CirrusPattern
{
    internal const int Size = 512;

    /// <summary>Thin streaks along the picture's height, with hooked ends, from 0 to 1. Repeats without a seam.</summary>
    internal static float[] Streaks()
    {
        const int across = 20, along = 3;
        var raw = new float[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float u = x / (float)Size, v = y / (float)Size;
                // Wind shear bends the ends of the streaks into hooks.
                float bend = .035f * Noise(u, v, 5, 4, 3) + .012f * Noise(u, v, 11, 9, 4);
                float fibre = .55f * Noise(u + bend, v, across, along, 1) + .3f * Noise(u + bend, v, 2 * across + 6, 2 * along, 2) +
                    .15f * Noise(u + bend, v, 5 * across, 4 * along, 5);
                // Streaks come in loose bands with open sky between.
                float band = .5f + .5f * Noise(u, v, 3, 2, 6);
                float t = Math.Clamp((fibre * .5f + .5f - .5f) / .32f, 0f, 1f) * Math.Clamp((band - .32f) / .36f, 0f, 1f);
                raw[y * Size + x] = t * t * (3f - 2f * t);
            }
        return raw;
    }

    // Smooth noise from -1 to 1 with its own number of repeats each way.
    private static float Noise(float u, float v, int across, int along, int salt)
    {
        float x = u * across, y = v * along;
        int x0 = (int)MathF.Floor(x), y0 = (int)MathF.Floor(y);
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        float At(int i, int j) => Hash(((x0 + i) % across + across) % across, ((y0 + j) % along + along) % along, salt);
        float low = At(0, 0) + fx * (At(1, 0) - At(0, 0)), high = At(0, 1) + fx * (At(1, 1) - At(0, 1));
        return 2f * (low + fy * (high - low)) - 1f;
    }

    private static float Hash(int x, int y, int salt)
    {
        uint h = (uint)(x * 374761393 + y * 668265263 + salt * 1274126177 + 911);
        h = (h ^ (h >> 13)) * 1274126177u;
        return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777216f;
    }
}
