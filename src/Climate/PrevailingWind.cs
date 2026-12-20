// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather;

internal readonly record struct WindNeighbor(int Id, float Alignment, bool Water, float ElevationDelta);

internal readonly record struct PrevailingWind(int FromOctant, WindNeighbor? Upwind, float? RainShadow)
{
    // RimWorld counts clockwise from north. Halfway headings round to the even octant.
    internal static PrevailingWind? Evaluate(float sourceHeading, ReadOnlySpan<WindNeighbor> neighbors, float? shadow)
    {
        if (!float.IsFinite(sourceHeading) || sourceHeading is < 0f or > 360f)
            return null;

        WindNeighbor? best = null;
        foreach (var candidate in neighbors)
        {
            if (!(candidate.Alignment > 0f) || !float.IsFinite(candidate.Alignment))
                continue;
            if (best is not { } current || candidate.Alignment > current.Alignment ||
                (candidate.Alignment == current.Alignment && candidate.Id < current.Id))
                best = candidate;
        }
        return new((int)MathF.Round(sourceHeading / 45f) % 8, best, shadow);
    }
}
