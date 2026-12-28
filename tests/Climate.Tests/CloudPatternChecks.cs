// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Linq;
using PlanetsmithLocalWeather;

namespace PlanetsmithLocalWeather.Tests;

internal static class CloudPatternChecks
{
    internal static void Check()
    {
        static void Assert(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException("CloudPattern check failed: " + message);
        }

        const int n = CloudPattern.Size;
        foreach (bool rolls in new[] { false, true })
        {
            float[] field = CloudPattern.Field(rolls);
            foreach (float cover in new[] { .2f, .35f, .72f })
            {
                float mean = field.Average(f => CloudPattern.Shadow(f, cover, .1f));
                Assert(Math.Abs(mean - cover) < .01f, $"rolls {rolls}: cover {cover} shades {mean}");
            }
            // The step across the seam is no larger than the steps inside.
            float inside = 0, seam = 0;
            for (int y = 0; y < n; y++)
            {
                seam = Math.Max(seam, Math.Abs(field[y * n] - field[y * n + n - 1]));
                for (int x = 1; x < n; x++)
                    inside = Math.Max(inside, Math.Abs(field[y * n + x] - field[y * n + x - 1]));
            }
            Assert(seam <= inside, $"rolls {rolls}: seam {seam} against {inside}");
            Assert(field.SequenceEqual(CloudPattern.Field(rolls)), "The pattern is not repeatable");
        }
        Assert(CloudPattern.Shadow(.99f, 0f, .1f) == 0f, "No cover, no shadow");

        // Blur softens the edges and leaves the average alone.
        CloudShade soft = CloudShade.Of(CloudLook.Patches), sharp = soft with { Blur = 0f };
        float[] heaps = CloudPattern.Field(false), a = CloudPattern.Picture(heaps, sharp), b = CloudPattern.Picture(heaps, soft);
        static float Steepest(float[] p)
        {
            float most = 0f;
            for (int i = 1; i < p.Length; i++)
                most = Math.Max(most, i % n == 0 ? 0f : Math.Abs(p[i] - p[i - 1]));
            return most;
        }
        Assert(Math.Abs(a.Average() - b.Average()) < .001f && Steepest(b) < .5f * Steepest(a), $"Blur: {a.Average()} {b.Average()}, {Steepest(a)} {Steepest(b)}");
        // Every sky joins itself on both sides: no step across a join is larger than the steps inside.
        foreach (CloudLook look in Enum.GetValues<CloudLook>())
        {
            CloudShade sky = CloudShade.Of(look);
            float[] p = CloudPattern.Picture(CloudPattern.Field(sky.Rolls), sky);
            float within = 0f, join = 0f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float right = Math.Abs(p[y * n + (x + 1) % n] - p[y * n + x]), up = Math.Abs(p[(y + 1) % n * n + x] - p[y * n + x]);
                    if (x == n - 1) join = Math.Max(join, right); else within = Math.Max(within, right);
                    if (y == n - 1) join = Math.Max(join, up); else within = Math.Max(within, up);
                }
            Assert(join <= within, $"{look} shows a seam: {join} against {within}");
        }

        var (east, north) = CloudPattern.Drift(3f, 270f);
        Assert(Math.Abs(east - .05f) < 1e-5f && Math.Abs(north) < 1e-5f, "West wind moves shadows east");
        (east, north) = CloudPattern.Drift(100f, 0f);
        Assert(Math.Abs(north + 8f / 60f) < 1e-5f && Math.Abs(east) < 1e-5f, "North wind moves shadows south, up to the limit");
        Assert(CloudPattern.Drift(3f, float.NaN) == (0f, 0f), "No direction, no drift");

        // No patchy sky is darker on average than a dull one with rain, and none is brighter than clear.
        foreach (CloudLook look in Enum.GetValues<CloudLook>())
        {
            CloudShade s = CloudShade.Of(look);
            float mean = s.Even * (1f - s.Cover * s.Dark);
            Assert(s.Even <= 1f && mean > (look switch { CloudLook.Storm => .45f, CloudLook.Typhoon => .55f, CloudLook.Rain => .6f, _ => .7f }), $"{look} averages {mean}");
        }
    }
}
