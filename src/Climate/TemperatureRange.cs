// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather;

/// <summary>Tile-specific Gate A ordinary variation multiplier and signed full-strength incident offsets (°C).</summary>
internal readonly record struct TemperatureExtremesModel(
    float Variation,
    float HeatWave,
    float ColdSnap,
    float VolcanicWinter);

/// <summary>
/// One quadrum's sampled hourly temperature range (°C). Outward conditional extensions are null when ineligible
/// or when they do not extend beyond the ordinary range. VolcanicLow is kept separate for the tooltip.
/// </summary>
internal readonly record struct QuadrumTemperatureRange(
    float OrdinaryLow,
    float OrdinaryHigh,
    float? HeatHigh,
    float? ColdLow,
    float? VolcanicLow);

/// <summary>Four quadrums (Aprimay through Decembary) of temperature whiskers for a tile.</summary>
internal readonly record struct TemperatureWhiskers(
    bool IsFixed,
    QuadrumTemperatureRange Q1,
    QuadrumTemperatureRange Q2,
    QuadrumTemperatureRange Q3,
    QuadrumTemperatureRange Q4)
{
    internal QuadrumTemperatureRange this[int quadrum] => quadrum switch
    {
        0 => Q1,
        1 => Q2,
        2 => Q3,
        3 => Q4,
        _ => throw new ArgumentOutOfRangeException(nameof(quadrum)),
    };
}

/// <summary>
/// Pure Gate A temperature-whisker calculation shared by tests and the planned 11i-2 Weather tab display.
/// Zero RimWorld, Unity, or Planetsmith types and zero random draws.
/// </summary>
internal static class TemperatureRange
{
    internal const int SampleYears = 20;
    internal const int HoursPerQuadrum = 360;
    internal const int HoursPerYear = 4 * HoursPerQuadrum; // 1,440 hourly midpoints per 60-day RimWorld year.

    internal const int IncidentHours = 84;
    internal const float RampHours = 4.8f;

    internal const float HeatMinSeasonal = 20f;
    internal const float ColdMinSeasonal = 0f;
    internal const float ColdMaxSeasonal = 15f;

    internal const float VanillaHeatWave = 17f;
    internal const float VanillaColdSnap = -20f;
    internal const float VanillaVolcanicWinter = -7f;

    internal const float HeatPerVariation = 10f;
    internal const float ColdPerVariation = -200f / 17f;
    internal const float VolcanicPerVariation = -70f / 17f;

    /// <summary>
    /// Computes the Gate A distribution-A variation multiplier and proportional full-strength incident offsets
    /// from belt latitude and saved-precision continentality. Returns false on invalid inputs.
    /// </summary>
    internal static bool TryModel(float beltLatitude, float continentality, out TemperatureExtremesModel model)
    {
        model = default;
        float absBelt = Math.Abs(beltLatitude);
        if (!(absBelt <= 90f) || !(continentality is >= 0f and <= 1f))
            return false;

        float inland = RegionalWind.QuantizeHalf(continentality);
        float beltTerm = Math.Clamp((absBelt - 20f) / 30f, 0f, 1f);
        float m = (0.60f + 0.40f * inland) * (0.65f + 0.95f * beltTerm);
        model = new(m, HeatPerVariation * m, ColdPerVariation * m, VolcanicPerVariation * m);
        return true;
    }

    /// <summary>
    /// Builds whiskers for a biome with a fixed outdoor temperature (ignores variation and game conditions).
    /// Distinguished from unavailable data, which returns false from TryCalculate / TryFixed.
    /// </summary>
    internal static bool TryFixed(float constantTemperature, out TemperatureWhiskers whiskers)
    {
        whiskers = default;
        if (!float.IsFinite(constantTemperature))
            return false;

        var range = new QuadrumTemperatureRange(constantTemperature, constantTemperature, null, null, null);
        whiskers = new(true, range, range, range, range);
        return true;
    }

    /// <summary>
    /// Reapplies the tile's variation multiplier once to the random residual around the seasonal + solar baseline.
    /// </summary>
    internal static bool TryScaleHourlySeries(
        ReadOnlySpan<float> baseNoNoise,
        ReadOnlySpan<float> vanillaOutdoor,
        float variationMultiplier,
        Span<float> destination)
    {
        if (baseNoNoise.Length != HoursPerYear ||
            vanillaOutdoor.Length < HoursPerYear ||
            vanillaOutdoor.Length % HoursPerYear != 0 ||
            destination.Length != vanillaOutdoor.Length ||
            !float.IsFinite(variationMultiplier) ||
            variationMultiplier < 0f)
            return false;

        for (int i = 0; i < HoursPerYear; i++)
            if (!float.IsFinite(baseNoNoise[i]))
                return false;

        for (int i = 0; i < vanillaOutdoor.Length; i++)
        {
            float v = vanillaOutdoor[i];
            if (!float.IsFinite(v))
                return false;
            float b = baseNoNoise[i % HoursPerYear];
            float scaled = b + variationMultiplier * (v - b);
            if (!float.IsFinite(scaled))
                return false;
            destination[i] = scaled;
        }
        return true;
    }

    /// <summary>
    /// Computes per-quadrum ordinary lows/highs and outward conditional incident extensions from hourly midpoints.
    /// Uses complete 84-hour events with 4.8-hour ramps (never wraps past the last hour) and assigns each affected
    /// hour to its own quadrum. Inward extensions (HeatHigh &lt;= OrdinaryHigh, ColdLow &gt;= OrdinaryLow) are suppressed.
    /// </summary>
    internal static bool TryCalculate(
        ReadOnlySpan<float> seasonal,
        ReadOnlySpan<float> hourlyOutdoor,
        float? heatOffset,
        float? coldOffset,
        float? volcanicOffset,
        out TemperatureWhiskers result)
    {
        result = default;
        if (seasonal.Length != HoursPerYear ||
            hourlyOutdoor.Length < HoursPerYear ||
            hourlyOutdoor.Length % HoursPerYear != 0)
            return false;

        if (heatOffset is float hOff && !(float.IsFinite(hOff) && hOff > 0f))
            return false;
        if (coldOffset is float cOff && !(float.IsFinite(cOff) && cOff < 0f))
            return false;
        if (volcanicOffset is float vOff && !(float.IsFinite(vOff) && vOff < 0f))
            return false;

        for (int i = 0; i < HoursPerYear; i++)
            if (!float.IsFinite(seasonal[i]))
                return false;

        int n = hourlyOutdoor.Length;
        Span<float> ordLow = stackalloc float[4];
        Span<float> ordHigh = stackalloc float[4];
        for (int q = 0; q < 4; q++)
        {
            ordLow[q] = float.PositiveInfinity;
            ordHigh[q] = float.NegativeInfinity;
        }

        for (int j = 0; j < n; j++)
        {
            float v = hourlyOutdoor[j];
            if (!float.IsFinite(v))
                return false;
            int q = (j % HoursPerYear) / HoursPerQuadrum;
            if (v < ordLow[q]) ordLow[q] = v;
            if (v > ordHigh[q]) ordHigh[q] = v;
        }

        Span<float> rawHeat = stackalloc float[4];
        Span<bool> hasHeat = stackalloc bool[4];
        Span<float> rawCold = stackalloc float[4];
        Span<bool> hasCold = stackalloc bool[4];
        rawHeat.Clear();
        hasHeat.Clear();
        rawCold.Clear();
        hasCold.Clear();

        if (heatOffset is float heat)
            ScanIncident(seasonal, hourlyOutdoor, hot: true, heat, rawHeat, hasHeat);
        if (coldOffset is float cold)
            ScanIncident(seasonal, hourlyOutdoor, hot: false, cold, rawCold, hasCold);

        Span<QuadrumTemperatureRange> qs = stackalloc QuadrumTemperatureRange[4];
        for (int q = 0; q < 4; q++)
        {
            float? finalHeat = hasHeat[q] && rawHeat[q] > ordHigh[q] ? rawHeat[q] : null;
            float? finalCold = hasCold[q] && rawCold[q] < ordLow[q] ? rawCold[q] : null;
            float? finalVolcanic = volcanicOffset is float vol ? ordLow[q] + vol : null;
            qs[q] = new(ordLow[q], ordHigh[q], finalHeat, finalCold, finalVolcanic);
        }

        result = new(false, qs[0], qs[1], qs[2], qs[3]);
        return true;
    }

    private static void ScanIncident(
        ReadOnlySpan<float> seasonal,
        ReadOnlySpan<float> hourlyOutdoor,
        bool hot,
        float offset,
        Span<float> extreme,
        Span<bool> hasValue)
    {
        int n = hourlyOutdoor.Length;
        int lastStart = n - IncidentHours;
        if (lastStart < 0)
            return;

        int startCount = lastStart + 1;
        // Prefix sums over eligible start hours let each hour find its max ramp weight in O(1).
        int[] prefix = new int[startCount + 1];
        byte[] eligible = new byte[startCount];
        for (int i = 0; i < startCount; i++)
        {
            float s = seasonal[i % HoursPerYear];
            byte e = (hot ? s >= HeatMinSeasonal : s > ColdMinSeasonal && s < ColdMaxSeasonal) ? (byte)1 : (byte)0;
            eligible[i] = e;
            prefix[i + 1] = prefix[i] + e;
        }

        for (int j = 0; j < n; j++)
        {
            // For IncidentHours=84 and RampHours=4.8, ages 5..79 have plateau weight 1; ages 1..4 and 80..83 ramp.
            int a = Math.Max(0, j - 79);
            int b = Math.Min(j - 5, lastStart);
            float w = 0f;
            if (a <= b && prefix[b + 1] > prefix[a])
            {
                w = 1f;
            }
            else
            {
                for (int k = 4; k >= 1; k--)
                {
                    int i1 = j - k;
                    int i2 = j - (IncidentHours - k);
                    if ((i1 >= 0 && i1 <= lastStart && eligible[i1] != 0) ||
                        (i2 >= 0 && i2 <= lastStart && eligible[i2] != 0))
                    {
                        w = k / RampHours;
                        break;
                    }
                }
            }

            if (w <= 0f)
                continue;

            int q = (j % HoursPerYear) / HoursPerQuadrum;
            float value = hourlyOutdoor[j] + offset * w;
            if (!hasValue[q])
            {
                extreme[q] = value;
                hasValue[q] = true;
            }
            else if (hot ? value > extreme[q] : value < extreme[q])
            {
                extreme[q] = value;
            }
        }
    }
}
