using System;

namespace PlanetsmithLocalWeather.Tests;

internal readonly record struct WindWeights(
    float Belt,
    float Exposure,
    float Monsoon,
    float TempContrast,
    float MoistureContrast)
{
    internal static readonly WindWeights Default = new(0.65f, 0.35f, 0.35f, 0.30f, 0.25f);
    internal static readonly WindWeights BeltOnly = new(0.65f, 0f, 0f, 0f, 0f);
    internal static readonly WindWeights BeltExposure = new(0.65f, 0.35f, 0f, 0f, 0f);
    internal static readonly WindWeights BeltExposureMonsoon = new(0.65f, 0.35f, 0.35f, 0f, 0f);
    internal static readonly WindWeights BeltExposureTemp = new(0.65f, 0.35f, 0f, 0.30f, 0f);
    internal static readonly WindWeights BeltExposureMoist = new(0.65f, 0.35f, 0f, 0f, 0.25f);
    internal static readonly WindWeights CombinedNoMoist = new(0.65f, 0.35f, 0.35f, 0.30f, 0f);
    internal static readonly WindWeights ProposedBeltOnly = new(0.60f, 0f, 0f, 0f, 0f);
    internal static readonly WindWeights ProposedBeltExposure = new(0.60f, 0.40f, 0f, 0f, 0f);
    internal static readonly WindWeights Proposed3Score = new(0.60f, 0.40f, 0.45f, 0f, 0f);
}

internal readonly record struct WindNeighborSample(
    float WinterSeaTemp,
    float SummerSeaTemp,
    float Aridity,
    int HopDistance,
    bool IsWater);

internal readonly record struct WindTileScores(
    float Belt,
    float Exposure,
    float MonsoonWinter,
    float MonsoonSummer,
    float TempContrastWinter,
    float TempContrastSummer,
    float TempContrastLandWinter,
    float TempContrastLandSummer,
    float MoistureContrast,
    float MoistureContrastLand,
    float CharacterGain);

/// <summary>
/// Pure 10a wind survey scoring and shaping functions. Zero RimWorld, Unity or Planetsmith dependencies.
/// </summary>
internal static class WindSurveyModel
{
    internal const float MinWindSpeed = 0.04f;
    internal const float MaxWindSpeed = 2f;
    internal const float MaxStrength = 0.30f;

    // Empirical clamped mean of RimWorld 1.7 WindManager.BaseWindSpeedAt (Perlin ScaleBias(1.5, 0.5) clamped [0.04, 2]).
    internal const float ReferenceMean = 0.55f;

    private static readonly (float Lat, float Score)[] BeltControlPoints =
    [
        (0f, -0.80f),
        (15f, 0.15f),
        (30f, -0.75f),
        (47f, 1.00f),
        (60f, 0.10f),
        (75f, 0.35f),
        (90f, -0.20f),
    ];

    private static readonly (float Lat, float Gain)[] CharacterControlPoints =
    [
        (0f, 1.00f),
        (15f, 0.80f),
        (30f, 1.00f),
        (47f, 1.20f),
        (60f, 1.00f),
        (90f, 1.00f),
    ];

    // IEEE 754 binary16 round-trip matching PlanetsmithClimateCache.Encode/Decode (Mathf.FloatToHalf/HalfToFloat).
    internal static float QuantizeHalf(float value) => (float)(Half)value;

    // Exact match to RimWorld.SurfaceLayer.TilesToRawData / RawDataToTiles for tileElevation.
    internal static float QuantizeElevation(float elevation, bool waterCovered)
    {
        if (!float.IsFinite(elevation))
            return float.NaN;
        float adjusted = waterCovered ? elevation : MathF.Max(elevation, 1f);
        int encoded = Math.Clamp((int)MathF.Round(adjusted + 8192f, MidpointRounding.ToEven), 0, 65535);
        return encoded - 8192f;
    }

    // Exact match to RimWorld.SurfaceLayer.TilesToRawData / RawDataToTiles for tileTemperature.
    internal static float QuantizeAnnualTemperature(float temperature)
    {
        if (!float.IsFinite(temperature))
            return float.NaN;
        int encoded = Math.Clamp((int)MathF.Round((temperature + 300f) * 10f, MidpointRounding.ToEven), 0, 65535);
        return encoded / 10f - 300f;
    }

    // Removes Planetsmith 2.3.1 ClimatePass elevation cooling to recover sea-level temperature.
    internal static float SeaLevelTemperature(float temperature, float elevation, float elevationCooling,
        bool supportsStandardLapse = true)
    {
        if (!supportsStandardLapse || !float.IsFinite(temperature) || !float.IsFinite(elevation) ||
            !float.IsFinite(elevationCooling) || elevationCooling < 0f)
            return float.NaN;

        float cooling = elevation > 250f
            ? MathF.Min(45f, (elevation - 250f) * 0.006f * elevationCooling)
            : 0f;
        return temperature + cooling;
    }

    internal static float BeltScore(float beltLatitude) =>
        float.IsFinite(beltLatitude)
            ? InterpolateCosine(Math.Clamp(MathF.Abs(beltLatitude), 0f, 90f), BeltControlPoints)
            : 0f;

    internal static float CharacterGain(float beltLatitude) =>
        float.IsFinite(beltLatitude)
            ? InterpolateCosine(Math.Clamp(MathF.Abs(beltLatitude), 0f, 90f), CharacterControlPoints)
            : 1f;

    internal static float ExposureScore(bool hasUpwind, bool upwindIsWater) =>
        hasUpwind && upwindIsWater ? 1f : 0f;

    internal static (float Winter, float Summer) MonsoonPair(float rawMonsoon, float monsoonTuning)
    {
        if (!float.IsFinite(rawMonsoon) || rawMonsoon <= 0f || !float.IsFinite(monsoonTuning) || monsoonTuning <= 0f)
            return (0f, 0f);
        float effective = Math.Clamp(rawMonsoon * monsoonTuning, 0f, 1f);
        return (0f, effective);
    }

    internal static float TempContrastScoreFromGradient(float gradient) =>
        float.IsFinite(gradient) && gradient > 0f
            ? Math.Clamp((gradient - 0.5f) / 4.0f, 0f, 1f)
            : 0f;

    internal static float MoistureContrastScoreFromGradient(float gradient) =>
        float.IsFinite(gradient) && gradient > 0f
            ? Math.Clamp((gradient - 0.10f) / 1.00f, 0f, 1f)
            : 0f;

    internal static (float All, float LandOnly) ComputeTempContrast(
        float tileSeaTemp, ReadOnlySpan<WindNeighborSample> neighbors, bool summer)
    {
        if (!float.IsFinite(tileSeaTemp) || neighbors.Length == 0)
            return (0f, 0f);

        double sumAll = 0, sumLand = 0;
        int countAll = 0, countLand = 0;
        foreach (var n in neighbors)
        {
            if (n.HopDistance <= 0)
                continue;
            float other = summer ? n.SummerSeaTemp : n.WinterSeaTemp;
            if (!float.IsFinite(other))
                continue;
            double g = (other - tileSeaTemp) / n.HopDistance;
            double g2 = g * g;
            sumAll += g2;
            countAll++;
            if (!n.IsWater)
            {
                sumLand += g2;
                countLand++;
            }
        }

        float gradAll = countAll > 0 ? MathF.Sqrt((float)(sumAll / countAll)) : float.NaN;
        float gradLand = countLand > 0 ? MathF.Sqrt((float)(sumLand / countLand)) : float.NaN;
        return (TempContrastScoreFromGradient(gradAll), TempContrastScoreFromGradient(gradLand));
    }

    internal static (float All, float LandOnly) ComputeMoistureContrast(
        float tileAridity, ReadOnlySpan<WindNeighborSample> neighbors)
    {
        if (!float.IsFinite(tileAridity) || tileAridity < 0f || tileAridity > 3f || neighbors.Length == 0)
            return (0f, 0f);

        double sumAll = 0, sumLand = 0;
        int countAll = 0, countLand = 0;
        foreach (var n in neighbors)
        {
            if (n.HopDistance <= 0 || !float.IsFinite(n.Aridity) || n.Aridity < 0f || n.Aridity > 3f)
                continue;
            double g = (n.Aridity - tileAridity) / n.HopDistance;
            double g2 = g * g;
            sumAll += g2;
            countAll++;
            if (!n.IsWater)
            {
                sumLand += g2;
                countLand++;
            }
        }

        float gradAll = countAll > 0 ? MathF.Sqrt((float)(sumAll / countAll)) : float.NaN;
        float gradLand = countLand > 0 ? MathF.Sqrt((float)(sumLand / countLand)) : float.NaN;
        return (MoistureContrastScoreFromGradient(gradAll), MoistureContrastScoreFromGradient(gradLand));
    }

    internal static float CombineSeasonal(float winterValue, float summerValue, float summerPhase, bool hasSeason)
    {
        if (!hasSeason || !float.IsFinite(summerPhase) || !float.IsFinite(winterValue) || !float.IsFinite(summerValue))
            return 0f;
        float p = Math.Clamp(summerPhase, -1f, 1f);
        return 0.5f * (1f - p) * winterValue + 0.5f * (1f + p) * summerValue;
    }

    internal static float CombineFactor(
        WindWeights weights,
        WindTileScores scores,
        float summerPhase,
        bool hasSeason,
        float strength,
        bool useLandOnlyContrast = false)
    {
        if (!float.IsFinite(strength) || strength <= 0f || strength > MaxStrength)
            return 1f;

        float monsoon = CombineSeasonal(scores.MonsoonWinter, scores.MonsoonSummer, summerPhase, hasSeason);
        float tempContrast = useLandOnlyContrast
            ? CombineSeasonal(scores.TempContrastLandWinter, scores.TempContrastLandSummer, summerPhase, hasSeason)
            : CombineSeasonal(scores.TempContrastWinter, scores.TempContrastSummer, summerPhase, hasSeason);
        float moistContrast = useLandOnlyContrast ? scores.MoistureContrastLand : scores.MoistureContrast;

        float raw = weights.Belt * scores.Belt +
                    weights.Exposure * scores.Exposure +
                    weights.Monsoon * monsoon +
                    weights.TempContrast * tempContrast +
                    weights.MoistureContrast * moistContrast;

        if (!float.IsFinite(raw))
            return 1f;

        return 1f + strength * Math.Clamp(raw, -1f, 1f);
    }

    /// <summary>
    /// Order of operations: (1) shape vanilla speed around referenceMean by gain, clamped [0.04, 2];
    /// (2) multiply by factor, clamped [0.04, 2]. Bypasses cleanly when maxStrength == 0 or neutral.
    /// </summary>
    internal static float ShapeAndScale(
        float speed,
        float factor,
        float gain,
        float referenceMean = ReferenceMean,
        float maxStrength = MaxStrength)
    {
        if (speed is < MinWindSpeed or > MaxWindSpeed ||
            maxStrength is < 0f or > MaxStrength ||
            !float.IsFinite(factor) || factor < 1f - maxStrength || factor > 1f + maxStrength ||
            !float.IsFinite(gain) || gain is < 0.8f or > 1.2f ||
            !float.IsFinite(referenceMean) || referenceMean is < MinWindSpeed or > MaxWindSpeed)
            return speed;

        if (maxStrength == 0f || (factor == 1f && gain == 1f))
            return speed;

        float shaped = gain == 1f
            ? speed
            : Math.Clamp(referenceMean + (speed - referenceMean) * gain, MinWindSpeed, MaxWindSpeed);

        return factor == 1f
            ? shaped
            : Math.Clamp(shaped * factor, MinWindSpeed, MaxWindSpeed);
    }

    private static float InterpolateCosine(float x, (float X, float Y)[] points)
    {
        if (x <= points[0].X)
            return points[0].Y;
        for (int i = 1; i < points.Length; i++)
        {
            if (x <= points[i].X)
            {
                float u = (x - points[i - 1].X) / (points[i].X - points[i - 1].X);
                float t = 0.5f - 0.5f * MathF.Cos(MathF.PI * u);
                return points[i - 1].Y + (points[i].Y - points[i - 1].Y) * t;
            }
        }
        return points[^1].Y;
    }
}
