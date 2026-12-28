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
            Assert(s.Even <= 1f && mean > (look == CloudLook.Storm ? .45f : .7f), $"{look} averages {mean}");
        }
    }
}
