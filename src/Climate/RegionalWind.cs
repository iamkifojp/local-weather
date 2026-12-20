// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather;

/// <summary>Scores for one tile. Each lies in [−1, 1] and traces to a Planetsmith overlay.</summary>
internal readonly record struct RegionalWindScores(float Belt, float Exposure, float MonsoonWinter, float MonsoonSummer);

/// <summary>
/// The regional wind factor frozen by Task 10a: belt position, open water upwind and monsoon season. Pure, so
/// the landing forecast, live maps and tests agree. No game types, random draws or allocation.
/// </summary>
internal static class RegionalWind
{
    internal const float MinimumSpeed = 0.04f;
    internal const float MaximumSpeed = 2f;
    internal const float MaximumStrength = 0.30f;

    internal const float BeltWeight = 0.60f;
    internal const float ExposureWeight = 0.40f;
    // Gate B, 17 December 2026: the owner kept Monsoon at 0.60, up from 10a's 0.45, for a more distinct wet season.
    internal const float MonsoonWeight = 0.60f;

    // Absolute belt latitude in degrees and score, joined by raised cosines. Calm at the equator and the 30°
    // boundary, steady trades, strongest westerlies near the storm track, moderate polar easterlies.
    private static readonly (float Latitude, float Score)[] BeltProfile =
    [
        (0f, -0.80f),
        (15f, 0.15f),
        (30f, -0.75f),
        (47f, 1.00f),
        (60f, 0.10f),
        (75f, 0.35f),
        (90f, -0.20f),
    ];

    /// <summary>Planetsmith saves the storm track and climate arrays at half precision.</summary>
    internal static float QuantizeHalf(float value) => (float)(Half)value;

    internal static float BeltScore(float beltLatitude) =>
        float.IsFinite(beltLatitude) ? Interpolate(Math.Clamp(MathF.Abs(beltLatitude), 0f, 90f)) : 0f;

    internal static float ExposureScore(bool hasUpwind, bool upwindIsWater) => hasUpwind && upwindIsWater ? 1f : 0f;

    /// <summary>Monsoon strengthens the wet-season wind only. The saved strength is scaled by the world's tuning.</summary>
    internal static (float Winter, float Summer) MonsoonPair(float rawMonsoon, float monsoonTuning)
    {
        if (!float.IsFinite(rawMonsoon) || rawMonsoon <= 0f || !float.IsFinite(monsoonTuning) || monsoonTuning <= 0f)
            return (0f, 0f);
        return (0f, Math.Clamp(rawMonsoon * monsoonTuning, 0f, 1f));
    }

    /// <summary>Blends a winter and summer value by the local season, from −1 midwinter to 1 midsummer.</summary>
    internal static float CombineSeasonal(float winterValue, float summerValue, float summerPhase, bool hasSeason)
    {
        if (!hasSeason || !float.IsFinite(summerPhase) || !float.IsFinite(winterValue) || !float.IsFinite(summerValue))
            return 0f;
        float p = Math.Clamp(summerPhase, -1f, 1f);
        return 0.5f * (1f - p) * winterValue + 0.5f * (1f + p) * summerValue;
    }

    /// <summary>F = 1 + k · clamp(Σ wᵢ · Sᵢ, −1, 1). Exactly 1 when strength is 0 or out of range.</summary>
    internal static float Factor(RegionalWindScores scores, float summerPhase, bool hasSeason, float strength) =>
        Factor(scores, summerPhase, hasSeason, strength, MonsoonWeight);

    internal static float Factor(RegionalWindScores scores, float summerPhase, bool hasSeason, float strength, float monsoonWeight)
    {
        if (!float.IsFinite(strength) || strength <= 0f || strength > MaximumStrength)
            return 1f;

        float monsoon = CombineSeasonal(scores.MonsoonWinter, scores.MonsoonSummer, summerPhase, hasSeason);
        float raw = BeltWeight * scores.Belt + ExposureWeight * scores.Exposure + monsoonWeight * monsoon;
        if (!float.IsFinite(raw))
            return 1f;
        return 1f + strength * Math.Clamp(raw, -1f, 1f);
    }

    /// <summary>
    /// Applies the factor to the game's base speed. Leaves the value untouched when the factor is neutral or
    /// outside [1 − k, 1 + k], or the speed is outside the game's own range.
    /// </summary>
    internal static float Adjust(float speed, float factor, float strength) =>
        speed is >= MinimumSpeed and <= MaximumSpeed && strength is >= 0f and <= MaximumStrength &&
        float.IsFinite(factor) && factor >= 1f - strength && factor <= 1f + strength
            ? (strength == 0f || factor == 1f ? speed : Math.Clamp(speed * factor, MinimumSpeed, MaximumSpeed))
            : speed;

    private static float Interpolate(float x)
    {
        if (x <= BeltProfile[0].Latitude)
            return BeltProfile[0].Score;
        for (int i = 1; i < BeltProfile.Length; i++)
        {
            if (x <= BeltProfile[i].Latitude)
            {
                float u = (x - BeltProfile[i - 1].Latitude) / (BeltProfile[i].Latitude - BeltProfile[i - 1].Latitude);
                float t = 0.5f - 0.5f * MathF.Cos(MathF.PI * u);
                return BeltProfile[i - 1].Score + (BeltProfile[i].Score - BeltProfile[i - 1].Score) * t;
            }
        }
        return BeltProfile[^1].Score;
    }
}
