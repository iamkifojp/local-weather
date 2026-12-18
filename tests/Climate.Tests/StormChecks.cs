using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using static PlanetsmithLocalWeather.Tests.Potential;

namespace PlanetsmithLocalWeather.Tests;

internal static class StormChecks
{
    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidDataException(message);
    }

    internal static void Check()
    {
        var t = new Region(45, .05f, -12, 21, 2, .6f, .1f, true, false, false, -999, All);
        Require(StormTrial.TryGetStormClimate(t, LocalSeason.Winter, out var r) &&
            r.Climate == CoastalSnow && r.Active == None, "Winter");
        Require(StormTrial.TryGetStormClimate(t with { Belt = -45, Supported = None }, LocalSeason.Winter,
            out var south) && south == (r with { Supported = None }), "Southern winter");
        Require(StormTrial.TryGetStormClimate(t with { SeaWind = null }, LocalSeason.Winter, out var missing)
            && !missing.Available.HasFlag(CoastalSnow) && missing.Climate == None, "Missing wind");
        Require(!StormTrial.TryGetStormClimate(t with { Summer = 999 }, LocalSeason.Spring, out _)
            && !StormTrial.TryOffsets(float.NaN, 1, out _) && !StormTrial.TryOffsets(0, -1, out _), "Invalid");
        Require(StormTrial.TryGetStormClimate(t with { WetShare = float.NaN, Shadow = float.NaN },
            LocalSeason.Summer, out var partial) && partial.Climate == MarineRain &&
            (partial.Available & (DryLightning | Settled | Monsoon)) == None, "Partial data");
        var inlandSummer = t with { Inland = .9f, SeaWind = false, WetShare = 0 };
        Require(StormTrial.TryGetStormClimate(inlandSummer, LocalSeason.Summer, out var line) &&
            line.Climate == Squall, "Continental summer");
        Require(StormTrial.TryGetStormClimate(inlandSummer with { Winter = 21 }, LocalSeason.Summer,
            out var flat) && flat.Climate == None, "Remove seasonal contrast");
        Require(StormTrial.TryGetStormClimate(t with { Belt = 15, EastOcean = true, OceanSummer = -999 },
            LocalSeason.Summer, out var noSource) && (noSource.Available & Cyclone) == None, "Unknown source");
        foreach (var (belt, inland, m) in new[] { (0, 0f, .39f), (0, .05f, .403f), (-50, 1f, 1.6f) })
        {
            Require(StormTrial.TryOffsets(belt, inland, out var a) && Math.Abs(a.Variation - m) < .0001 &&
                Math.Abs(a.Heat - 10*m) < .001 && Math.Abs(a.Cold + 200*m/17) < .001 &&
                Math.Abs(a.Volcanic + 70*m/17) < .001, "Signed offsets");
        }
        Require(StormTrial.TryGetStormClimate(t with { Belt = 0 }, LocalSeason.Summer, out _) &&
            StormTrial.TryGetStormClimate(t, LocalSeason.Winter, out var repeat) && r == repeat, "World switch");
    }

    private static Region Read(JsonElement s)
    {
        float F(string name) => s.GetProperty(name).GetSingle();
        bool Has(string name) => s.GetProperty("WeatherWeights").GetProperty(name).GetDouble() > 0;
        string? up = s.GetProperty("UpwindBiome").GetString();
        var supported = Settled;
        if (Has("RainyThunderstorm")) supported |= Thunder | Squall;
        if (Has("Rain")) supported |= MarineRain | Monsoon | Cyclone;
        if (Has("SnowGentle") && Has("SnowHard")) supported |= CoastalSnow | InlandSnow;
        if (Has("Blizzard")) supported |= Blizzard;
        if (Has("DryThunderstorm")) supported |= DryLightning;
        if (Has("Sandstorm")) supported |= Dust;
        bool known = up is not (null or "None");
        return new(F("BeltLatitude"), F("Continentality"), F("WinterMinC"), F("SummerMaxC"),
            F("AridityRatio"), F("MonsoonShare"), F("RainShadow"), known ? up == "Ocean" : null,
            known ? up is "Desert" or "ExtremeDesert" : null, s.GetProperty("HasAdjacentEastOcean").GetBoolean(),
            F("OceanSummerMaxC"), supported);
    }

    internal static void Report(string root)
    {
        Check();
        Region[] regions = [];
        foreach (string profile in new[] { "core", "all-dlcs" })
        {
            using var first = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, $"regions-{profile}-fresh.json")));
            using var second = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, $"regions-{profile}-reload.json")));
            var saved = second.RootElement.GetProperty("sites").EnumerateArray().ToDictionary(s => s.GetProperty("Code").GetString()!);
            Require(saved.Count == 9, "Nine sites");
            regions = saved.Values.Select(Read).ToArray();
            foreach (var s in first.RootElement.GetProperty("sites").EnumerateArray().Reverse())
            {
                string code = s.GetProperty("Code").GetString()!;
                var other = saved[code];
                Require(s.GetProperty("TileId").GetInt32() == other.GetProperty("TileId").GetInt32(), "Changed tile");
                foreach (var season in Enum.GetValues<LocalSeason>())
                {
                    Require(StormTrial.TryGetStormClimate(Read(s), season, out var a), code);
                    Require(StormTrial.TryGetStormClimate(Read(other), season, out var b) && a == b, $"Reload {code} {season}");
                    Console.WriteLine(JsonSerializer.Serialize(new { profile, code, a }));
                }
            }
        }
        // Keep the same source climates but force a contiguous bulk scan larger than L1.
        var batch = Enumerable.Range(0, 100000).Select(i => regions[i % regions.Length]).ToArray();
        foreach (int width in new[] { 1, batch.Length })
        {
            long sum = 0, start = 0, bytes = 0;
            for (int i = 0; i < 1010000; i++)
            {
                if (i == 10000) { start = Stopwatch.GetTimestamp(); bytes = GC.GetAllocatedBytesForCurrentThread(); }
                StormTrial.TryGetStormClimate(batch[i % width], (LocalSeason)(i & 3), out var a);
                sum += (int)a.Climate;
            }
            long allocated = GC.GetAllocatedBytesForCurrentThread() - bytes;
            double ns = Stopwatch.GetElapsedTime(start).TotalNanoseconds / 1000000;
            Console.Error.WriteLine($"{width} tiles {ns:F1} ns/query {allocated} bytes checksum {sum}");
            Require(allocated == 0, "Query allocation");
        }
    }
}
