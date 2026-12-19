using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace PlanetsmithLocalWeather.Tests;

internal static class TemperatureRangeChecks
{
    private static readonly string[] DevCodes = ["1", "2", "3", "4a", "4b", "5", "6", "7", "8"];

    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidDataException(message);
    }

    internal static void Check()
    {
        CheckModel();
        CheckFixed();
        CheckValidation();
        CheckBruteForceEquivalence();
    }

    private static void CheckModel()
    {
        Require(TemperatureRange.TryModel(0f, 0f, out var low) &&
            MathF.Abs(low.Variation - 0.39f) < 1e-5f &&
            MathF.Abs(low.HeatWave - 3.9f) < 1e-4f &&
            MathF.Abs(low.ColdSnap + 200f / 17f * 0.39f) < 1e-4f &&
            MathF.Abs(low.VolcanicWinter + 70f / 17f * 0.39f) < 1e-4f, "Model lower bound");

        Require(TemperatureRange.TryModel(50f, 1f, out var highN) &&
            TemperatureRange.TryModel(-50f, 1f, out var highS) &&
            highN == highS &&
            MathF.Abs(highN.Variation - 1.60f) < 1e-5f, "Model upper bound and hemisphere symmetry");

        // Half-float quantization matches saved Planetsmith continentality.
        float rawInland = 0.3333333f;
        float qInland = RegionalWind.QuantizeHalf(rawInland);
        Require(TemperatureRange.TryModel(35f, rawInland, out var mRaw) &&
            TemperatureRange.TryModel(35f, qInland, out var mQ) &&
            mRaw == mQ, "Model half-float quantization");

        foreach (float belt in new[] { -90f, -50f, -35f, -20f, 0f, 20f, 35f, 50f, 90f })
        foreach (float inland in new[] { 0f, 0.05f, 0.5f, 0.9f, 1f })
        {
            Require(TemperatureRange.TryModel(belt, inland, out var m) &&
                m.Variation is >= 0.39f and <= 1.60f &&
                m.HeatWave > 0f && m.HeatWave < TemperatureRange.VanillaHeatWave &&
                m.ColdSnap < 0f && m.ColdSnap > TemperatureRange.VanillaColdSnap &&
                m.VolcanicWinter < 0f && m.VolcanicWinter > TemperatureRange.VanillaVolcanicWinter,
                $"Model domain {belt}/{inland}");
        }

        foreach (var (belt, inland) in new[]
                 {
                     (float.NaN, 0.5f), (float.PositiveInfinity, 0.5f), (90.1f, 0.5f), (-90.1f, 0.5f),
                     (30f, -0.01f), (30f, 1.01f), (30f, float.NaN), (30f, float.NegativeInfinity)
                 })
            Require(!TemperatureRange.TryModel(belt, inland, out _), $"Reject invalid model input {belt}/{inland}");
    }

    private static void CheckFixed()
    {
        Require(TemperatureRange.TryFixed(21.5f, out var f) && f.IsFixed, "Fixed valid");
        for (int q = 0; q < 4; q++)
            Require(f[q] == new QuadrumTemperatureRange(21.5f, 21.5f, null, null, null), $"Fixed Q{q + 1}");

        Require(!TemperatureRange.TryFixed(float.NaN, out _) &&
            !TemperatureRange.TryFixed(float.PositiveInfinity, out _), "Fixed rejects non-finite");
    }

    private static void CheckValidation()
    {
        float[] season = new float[TemperatureRange.HoursPerYear];
        float[] outdoor = new float[TemperatureRange.HoursPerYear];
        float[] baseNoNoise = new float[TemperatureRange.HoursPerYear];
        float[] scaled = new float[TemperatureRange.HoursPerYear];

        Require(!TemperatureRange.TryCalculate(season.AsSpan(0, 10), outdoor, 5f, -5f, -3f, out _), "Bad seasonal length");
        Require(!TemperatureRange.TryCalculate(season, outdoor.AsSpan(0, 100), 5f, -5f, -3f, out _), "Bad outdoor length");
        Require(!TemperatureRange.TryCalculate(season, outdoor, 0f, -5f, -3f, out _), "Zero heat offset");
        Require(!TemperatureRange.TryCalculate(season, outdoor, -2f, -5f, -3f, out _), "Negative heat offset");
        Require(!TemperatureRange.TryCalculate(season, outdoor, 5f, 0f, -3f, out _), "Zero cold offset");
        Require(!TemperatureRange.TryCalculate(season, outdoor, 5f, 2f, -3f, out _), "Positive cold offset");
        Require(!TemperatureRange.TryCalculate(season, outdoor, 5f, -5f, 0f, out _), "Zero volcanic offset");
        Require(!TemperatureRange.TryCalculate(season, outdoor, 5f, -5f, 2f, out _), "Positive volcanic offset");
        Require(!TemperatureRange.TryCalculate(season, outdoor, float.NaN, -5f, -3f, out _), "NaN offset");

        Array.Fill(season, 10f);
        Array.Fill(outdoor, 10f);
        Require(TemperatureRange.TryCalculate(season, outdoor, null, null, null, out var allNull) && !allNull.IsFixed, "Null offsets allowed");
        for (int q = 0; q < 4; q++)
            Require(allNull[q] == new QuadrumTemperatureRange(10f, 10f, null, null, null), $"Null offsets Q{q + 1}");

        outdoor[12] = float.NaN;
        Require(!TemperatureRange.TryCalculate(season, outdoor, 5f, -5f, -3f, out _), "NaN outdoor rejected");
        Require(!TemperatureRange.TryScaleHourlySeries(baseNoNoise, outdoor, 1f, scaled), "NaN scale rejected");
        outdoor[12] = 10f;
        season[12] = float.PositiveInfinity;
        Require(!TemperatureRange.TryCalculate(season, outdoor, 5f, -5f, -3f, out _), "Inf seasonal rejected");
        Require(!TemperatureRange.TryScaleHourlySeries(baseNoNoise, outdoor, -0.1f, scaled), "Negative multiplier rejected");
        Require(!TemperatureRange.TryScaleHourlySeries(baseNoNoise, outdoor, 1f, scaled.AsSpan(0, 10)), "Short destination rejected");
    }

    private static void CheckBruteForceEquivalence()
    {
        const int years = 3;
        int n = years * TemperatureRange.HoursPerYear;
        float[] season = new float[TemperatureRange.HoursPerYear];
        float[] baseNoNoise = new float[TemperatureRange.HoursPerYear];
        float[] vanilla = new float[n];
        float[] scaled = new float[n];

        // Synthetic series covering:
        // - Q4->Q1 wrap across year boundary
        // - incomplete tail at end of year 3 (starts past N - 84 excluded)
        // - inward cold suppression (Q1 drops to -30 while eligible Q1 cold only reaches -20)
        // - outward heat and cold extensions in other quadrums
        // - calm (0.4x), vanilla (1.0x), and volatile (1.6x) multipliers
        for (int h = 0; h < TemperatureRange.HoursPerYear; h++)
        {
            // Warm in Q3/Q4, cold in Q1/Q2 (southern-like phasing).
            float phase = MathF.Cos(2f * MathF.PI * (h / (float)TemperatureRange.HoursPerYear - 0.72f));
            season[h] = 8f + 22f * phase;
            baseNoNoise[h] = season[h] + 6f * MathF.Sin(2f * MathF.PI * (h % 24) / 24f);
        }

        // Force a deep ordinary cold spike in Q1 to exercise a wide range of values.
        for (int i = 0; i < n; i++)
        {
            float noise = 4f * MathF.Sin(i * 0.031f) + 2f * MathF.Cos(i * 0.113f);
            vanilla[i] = baseNoNoise[i % TemperatureRange.HoursPerYear] + noise;
        }
        vanilla[100] = -40f;

        // Place an eligible heat hour right at the end of year 3 (within last 84h) to verify no wrap.
        season[TemperatureRange.HoursPerYear - 10] = 30f;

        foreach (float m in new[] { 0.4f, 1.0f, 1.6f })
        {
            Require(TemperatureRange.TryScaleHourlySeries(baseNoNoise, vanilla, m, scaled), "Scale synthetic");
            float heatOff = m == 1f ? TemperatureRange.VanillaHeatWave : TemperatureRange.HeatPerVariation * m;
            float coldOff = m == 1f ? TemperatureRange.VanillaColdSnap : TemperatureRange.ColdPerVariation * m;
            float volOff = m == 1f ? TemperatureRange.VanillaVolcanicWinter : TemperatureRange.VolcanicPerVariation * m;

            Require(TemperatureRange.TryCalculate(season, scaled, heatOff, coldOff, volOff, out var fast), $"Fast {m}");
            Require(TemperatureRange.TryCalculate(season, scaled, heatOff, coldOff, volOff, out var repeat) && fast == repeat, $"Determinism {m}");
            var expected = BruteForce(season, scaled, heatOff, coldOff, volOff);
            for (int q = 0; q < 4; q++)
            {
                Require(fast[q] == expected[q], $"Mismatch m={m} Q{q + 1}: fast={fast[q]} expected={expected[q]}");
            }
        }

        // Dedicated inward suppression checks: ordinary spike outside any eligible start's 84 h ramp.
        Array.Fill(season, 10f);
        season[400] = 25f; // Heat-eligible only at h=400 (ramp hits h=401..483).
        Array.Fill(scaled, 20f);
        scaled[650] = 40f; // Ordinary Q2 peak well outside h=400's ramp.
        Require(TemperatureRange.TryCalculate(season, scaled, 10f, -10f, -5f, out var inwardHeat) &&
            inwardHeat[1].OrdinaryHigh == 40f && inwardHeat[1].HeatHigh == null,
            "Expected inward Q2 heat suppression");

        Array.Fill(season, -10f);
        season[250] = 5f; // Cold-eligible only at h=250 (ramp hits h=251..333).
        Array.Fill(scaled, -10f);
        scaled[50] = -30f; // Ordinary Q1 low well outside h=250's ramp.
        Require(TemperatureRange.TryCalculate(season, scaled, 10f, -10f, -5f, out var inwardCold) &&
            inwardCold[0].OrdinaryLow == -30f && inwardCold[0].ColdLow == null,
            "Expected inward Q1 cold suppression");

        // Verify incomplete tail exclusion directly: only start hour i = n - 10 is eligible; it must not affect any hour.
        Array.Fill(season, 50f, 0, TemperatureRange.HoursPerYear);
        Array.Fill(season, -10f);
        season[TemperatureRange.HoursPerYear - 10] = 30f;
        Array.Fill(scaled, 10f);
        Require(TemperatureRange.TryCalculate(season, scaled, 10f, -10f, -5f, out var tailCheck), "Tail check");
        // Years 1 and 2 have complete starts at Q4 hour 1430 (crosses into Q1 of next year!), so Q4 and Q1 get extended.
        Require(tailCheck[3].HeatHigh.HasValue && tailCheck[0].HeatHigh.HasValue, "Q4->Q1 rollover tail included");
        // Make only the final year's Q4 hour eligible by shortening to 1 year: start i = 1430 > 1440 - 84, so excluded.
        Require(TemperatureRange.TryCalculate(season, scaled.AsSpan(0, TemperatureRange.HoursPerYear), 10f, -10f, -5f, out var noWrap), "No-wrap check");
        Require(noWrap[3].HeatHigh == null && noWrap[0].HeatHigh == null, "Incomplete end-of-series start excluded");
    }

    private static TemperatureWhiskers BruteForce(
        ReadOnlySpan<float> seasonal, ReadOnlySpan<float> series, float heatOff, float coldOff, float volOff)
    {
        float[] ordLo = [float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity];
        float[] ordHi = [float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity];
        float?[] heat = new float?[4], cold = new float?[4];
        for (int j = 0; j < series.Length; j++)
        {
            int q = (j % TemperatureRange.HoursPerYear) / TemperatureRange.HoursPerQuadrum;
            ordLo[q] = MathF.Min(ordLo[q], series[j]);
            ordHi[q] = MathF.Max(ordHi[q], series[j]);
        }

        float[] weights = new float[TemperatureRange.IncidentHours];
        for (int age = 0; age < weights.Length; age++)
            weights[age] = MathF.Min(1f, MathF.Min(age / TemperatureRange.RampHours, (weights.Length - age) / TemperatureRange.RampHours));

        for (int i = 0; i <= series.Length - TemperatureRange.IncidentHours; i++)
        {
            float s = seasonal[i % TemperatureRange.HoursPerYear];
            bool doHeat = s >= TemperatureRange.HeatMinSeasonal;
            bool doCold = s > TemperatureRange.ColdMinSeasonal && s < TemperatureRange.ColdMaxSeasonal;
            if (!doHeat && !doCold) continue;
            for (int age = 0; age < weights.Length; age++)
            {
                float w = weights[age];
                if (w <= 0f) continue;
                int j = i + age;
                int q = (j % TemperatureRange.HoursPerYear) / TemperatureRange.HoursPerQuadrum;
                if (doHeat)
                {
                    float v = series[j] + heatOff * w;
                    heat[q] = heat[q] is float cur ? MathF.Max(cur, v) : v;
                }
                if (doCold)
                {
                    float v = series[j] + coldOff * w;
                    cold[q] = cold[q] is float cur ? MathF.Min(cur, v) : v;
                }
            }
        }

        var qs = new QuadrumTemperatureRange[4];
        for (int q = 0; q < 4; q++)
        {
            qs[q] = new(
                ordLo[q],
                ordHi[q],
                heat[q] is float h && h > ordHi[q] ? h : null,
                cold[q] is float c && c < ordLo[q] ? c : null,
                ordLo[q] + volOff);
        }
        return new(false, qs[0], qs[1], qs[2], qs[3]);
    }

    internal static void Report(string fixturesRoot)
    {
        Check();

        var core = ComputeProfile(fixturesRoot, "core");
        var allDlcs = ComputeProfile(fixturesRoot, "all-dlcs");
        Require(core.Count == 9 && allDlcs.Count == 9, "Expected 9 development sites");

        foreach (string code in DevCodes)
        {
            Require(core[code] == allDlcs[code], $"Core vs all-DLC whisker mismatch at site {code}");
        }

        var table = ParsePublishedTable(Path.Combine("docs", "STORM_REGION_TABLES.md"));
        Require(table.Count == 36, $"Expected 36 rows in STORM_REGION_TABLES.md, found {table.Count}");

        var suppressed = new List<string>();
        Console.WriteLine("| Site | Q | Ordinary (°C) | Heat high | Cold low | Volcanic low | Note |");
        Console.WriteLine("|---|---:|---|---:|---:|---:|---|");
        foreach (string code in DevCodes)
        {
            var whiskers = core[code];
            for (int q = 0; q < 4; q++)
            {
                var r = whiskers[q];
                var pub = table[(code, q + 1)];

                string ordStr = $"{r.OrdinaryLow:F1} to {r.OrdinaryHigh:F1}";
                string pubOrdStr = $"{pub.OrdLow:F1} to {pub.OrdHigh:F1}";
                Require(ordStr == pubOrdStr, $"Ordinary mismatch at {code} Q{q + 1}: {ordStr} != {pubOrdStr}");

                string volStr = r.VolcanicLow is float v ? $"{v:F1}" : "—";
                Require(volStr == pub.Volcanic, $"Volcanic mismatch at {code} Q{q + 1}: {volStr} != {pub.Volcanic}");

                if (pub.Heat != "—" && float.Parse(pub.Heat, CultureInfo.InvariantCulture) > pub.OrdHigh)
                    Require(r.HeatHigh is float h && $"{h:F1}" == pub.Heat, $"Heat mismatch at {code} Q{q + 1}: {r.HeatHigh:F1} != {pub.Heat}");
                else
                    Require(r.HeatHigh == null, $"Expected suppressed/absent heat at {code} Q{q + 1}, got {r.HeatHigh}");

                string note = "";
                if (pub.Cold != "—" && float.Parse(pub.Cold, CultureInfo.InvariantCulture) < pub.OrdLow)
                    Require(r.ColdLow is float c && $"{c:F1}" == pub.Cold, $"Cold mismatch at {code} Q{q + 1}: {r.ColdLow:F1} != {pub.Cold}");
                else
                {
                    Require(r.ColdLow == null, $"Expected suppressed/absent cold at {code} Q{q + 1}, got {r.ColdLow}");
                    if (pub.Cold != "—")
                    {
                        suppressed.Add($"{code} Q{q + 1}");
                        note = $"suppressed inward cold ({pub.Cold})";
                    }
                }

                string hStr = r.HeatHigh is float hh ? $"{hh:F1}" : "—";
                string cStr = r.ColdLow is float cc ? $"{cc:F1}" : "—";
                Console.WriteLine($"| {code} | {q + 1} | {ordStr} | {hStr} | {cStr} | {volStr} | {note} |");
            }
        }

        string[] expectedSuppressed = ["4a Q1", "4b Q1", "4b Q3"];
        Require(suppressed.SequenceEqual(expectedSuppressed),
            $"Suppressed set mismatch: [{string.Join(", ", suppressed)}]");
        Require(core["4a"][2].ColdLow is float c4a3 && $"{c4a3:F1}" == "-21.1", "4a Q3 cold retained");
        Require(core["4b"][3].ColdLow is float c4b4 && $"{c4b4:F1}" == "-35.0", "4b Q4 cold retained");

        Console.WriteLine($"Suppressed inward extensions: {string.Join(", ", suppressed)}");
        Console.WriteLine("Core vs all-DLC: exact match on all 9 dev sites (36/36 quadrums).");
        Console.WriteLine("Published table parity (docs/STORM_REGION_TABLES.md): 36/36 exact 0.1 °C match.");

        // Measure warmed per-tile latency on site 1 (28,800 hourly midpoints).
        var sample = LoadProfileData(fixturesRoot, "core")["1"];
        long start = 0;
        const int runs = 100;
        for (int i = 0; i < runs + 10; i++)
        {
            if (i == 10) start = Stopwatch.GetTimestamp();
            TemperatureRange.TryCalculate(sample.Seasonal, sample.Scaled,
                sample.Model.HeatWave, sample.Model.ColdSnap, sample.Model.VolcanicWinter, out _);
        }
        double msPerTile = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency / runs;
        Console.WriteLine($"Warmed TryCalculate latency (20-year hourly series): {msPerTile:F3} ms/tile");
    }

    private sealed record SiteData(float[] Seasonal, float[] Scaled, TemperatureExtremesModel Model);

    private static Dictionary<string, TemperatureWhiskers> ComputeProfile(string fixturesRoot, string profile)
    {
        var data = LoadProfileData(fixturesRoot, profile);
        var result = new Dictionary<string, TemperatureWhiskers>();
        foreach (var (code, s) in data)
        {
            Require(TemperatureRange.TryCalculate(s.Seasonal, s.Scaled,
                s.Model.HeatWave, s.Model.ColdSnap, s.Model.VolcanicWinter, out var whiskers),
                $"TryCalculate failed for {profile}/{code}");
            result[code] = whiskers;
        }
        return result;
    }

    private static Dictionary<string, SiteData> LoadProfileData(string fixturesRoot, string profile)
    {
        using var metaDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(fixturesRoot, $"meta-{profile}.json")));
        using var tempDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(fixturesRoot, $"temperature-{profile}.json")));

        var metaByCode = metaDoc.RootElement.GetProperty("Sites").EnumerateArray()
            .ToDictionary(e => e.GetProperty("Code").GetString()!);
        var result = new Dictionary<string, SiteData>();

        foreach (var row in tempDoc.RootElement.EnumerateArray())
        {
            string code = row.GetProperty("Code").GetString()!;
            var site = metaByCode[code];
            float swing = site.GetProperty("DiurnalSwingFactor").GetSingle();
            float belt = site.GetProperty("BeltLatitude").GetSingle();
            float inland = site.GetProperty("Continentality").GetSingle();
            float[] seasonal = row.GetProperty("seasonal").EnumerateArray().Select(e => e.GetSingle()).ToArray();
            float[] outdoor = row.GetProperty("outdoor").EnumerateArray().Select(e => e.GetSingle()).ToArray();
            double[] means = row.GetProperty("means").EnumerateArray().Select(e => e.GetDouble()).ToArray();

            Require(seasonal.Length == TemperatureRange.HoursPerYear, $"Seasonal length {code}");
            Require(outdoor.Length == TemperatureRange.SampleYears * TemperatureRange.HoursPerYear, $"Outdoor length {code}");
            Require(means.Length == 8, $"Means length {code}");

            float[] baseNoNoise = new float[TemperatureRange.HoursPerYear];
            double[] checkMeans = new double[8];
            for (int h = 0; h < TemperatureRange.HoursPerYear; h++)
            {
                float solar = 7f * MathF.Cos(2f * MathF.PI * ((h % 24 + 0.5f) / 24f + 0.32f));
                baseNoNoise[h] = seasonal[h] + swing * solar;
                int bin = 2 * (h / TemperatureRange.HoursPerQuadrum) + (h % 24 is >= 6 and < 18 ? 0 : 1);
                checkMeans[bin] += baseNoNoise[h] / 180.0;
            }
            for (int i = 0; i < 8; i++)
                Require(Math.Abs(checkMeans[i] - means[i]) <= 0.001, $"Solar mean mismatch {profile}/{code}/{i}");

            Require(TemperatureRange.TryModel(belt, inland, out var model), $"TryModel failed {profile}/{code}");
            float[] scaled = new float[outdoor.Length];
            Require(TemperatureRange.TryScaleHourlySeries(baseNoNoise, outdoor, model.Variation, scaled),
                $"TryScaleHourlySeries failed {profile}/{code}");
            result[code] = new(seasonal, scaled, model);
        }
        return result;
    }

    private sealed record PublishedRow(float OrdLow, float OrdHigh, string Heat, string Cold, string Volcanic);

    private static Dictionary<(string Code, int Quadrum), PublishedRow> ParsePublishedTable(string path)
    {
        var rows = new Dictionary<(string, int), PublishedRow>();
        foreach (string line in File.ReadLines(path))
        {
            if (!line.StartsWith("| ")) continue;
            string[] parts = line.Split('|', StringSplitOptions.TrimEntries);
            if (parts.Length < 7) continue;
            string code = parts[1];
            if (!DevCodes.Contains(code) || !int.TryParse(parts[2], out int q)) continue;
            string[] ord = parts[3].Split(" to ");
            if (ord.Length != 2) continue;
            rows[(code, q)] = new(
                float.Parse(ord[0], CultureInfo.InvariantCulture),
                float.Parse(ord[1], CultureInfo.InvariantCulture),
                parts[4], parts[5], parts[6]);
        }
        return rows;
    }
}
