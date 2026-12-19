using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using static PlanetsmithLocalWeather.StormWeather;

namespace PlanetsmithLocalWeather.Tests;

// Scheduled time only. The fixture weights describe the biome before the game's live vetoes.
internal static class FamilyReplay
{
    private const int Day = StormSchedule.Day, Year = 60 * Day, Years = 30, Until = Years * Year;

    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidDataException(message);
    }

    internal static void Check()
    {
        var coast = new StormRegionInputs(47, .05f, 2, 34, 1.5f, .8f, .1f, false, false, true, 26, StormPotential.All);
        var inland = coast with { Inland = .9f };
        float Odds(StormType type, StormRegionInputs inputs, float phase) => StormClimate.Chance(type, inputs, phase, true);
        Require(Odds(StormType.Marine, coast, 0) > Odds(StormType.Marine, inland, 0) &&
            Odds(StormType.Marine, inland, 0) > 0, "Autumn fronts reach east-facing coasts and fade inland");
        float Front(StormRegionInputs t, float phase, bool cooling = true) =>
            StormClimate.Chance(StormType.Marine, t, phase, true, cooling);
        foreach (float sign in new[] { -1f, 1f })
        {
            var edge = coast with { Belt = sign * 36.6f };
            Require(Front(edge, 0) > 0 && Front(edge, 0, false) == 0 &&
                Front(edge, 0) < Front(coast, 0) && Front(coast, 0) > Front(inland, 0) &&
                Front(coast, 0) > Front(coast, 0, false), "Autumn front gradient");
            Require(Front(edge with { Moisture = .99f }, 0) == 0 &&
                Front(edge with { Supported = StormPotential.None }, 0) == 0 &&
                Front(edge with { Winter = -20, Summer = 4 }, 0) == 0 &&
                StormClimate.Chance(StormType.Marine, edge, 0, false, true) == 0, "Autumn exclusions");
        }
        Require(Front(coast, 1) == Front(coast, 1, false) && Front(coast, -1) == Front(coast, -1, false) &&
            Front(coast, .5f) > Front(coast, .6f) && Front(coast, -.7f) < Front(coast, 0), "Autumn taper");
        foreach (var type in new[] { StormType.Squall, StormType.Monsoon })
            Require(Odds(type, inland, -.25f) == 0 && Odds(type, inland, 0) > 0 &&
                Odds(type, inland, .49f) < Odds(type, inland, .51f), "Gradual warm season " + type);
        Require(Odds(StormType.Monsoon, coast with { Desert = true }, 1) == 0 &&
            Odds(StormType.Monsoon, coast with { Moisture = .5f }, 1) == 0 &&
            Odds(StormType.Monsoon, coast with { Moisture = .8f }, 1) < Odds(StormType.Monsoon, coast, 1),
            "Monsoon needs moisture");
        float Thunder(StormRegionInputs t, float temperature, float strength = .5f) => StormClimate.ThunderChance(t, temperature, strength);
        Require(Thunder(coast, 12) == 0 && Thunder(coast, 15) < Thunder(coast, 21) && Thunder(coast, 21) < Thunder(coast, 26) &&
            Thunder(coast, 26) == 1 && Thunder(coast, 35, 1) == 1, "thunder follows warmth");
        Require(Thunder(coast, 21, 0) < Thunder(coast, 21, 1) && Thunder(coast with { Moisture = .5f }, 30) == 0 &&
            Thunder(coast with { Moisture = 1 }, 21) < Thunder(coast, 21), "thunder follows strength and moisture");
        Require(Thunder(coast with { Supported = StormPotential.Monsoon }, 30, 1) == 0 && Thunder(coast, float.NaN) == 0 &&
            Thunder(coast, 30, float.NaN) == 0 && Thunder(coast with { Moisture = float.NaN }, 30) == 0, "no thunder without support or data");
        var wet = coast with { Supported = StormPotential.All | StormPotential.Torrential };
        StormWeather Heavy(StormRegionInputs t, float strength, float temperature = 26, StormType type = StormType.Monsoon, int index = 1)
        {
            var e = new StormEpisode(7, type, 0, 0, 3 * Day, 0, 0, 1, 0, 0, strength, [new(StormWeather.Rain, Day), new(StormWeather.Rain, Day), new(StormWeather.Rain, Day)]);
            return StormSchedule.PlannedWeather(e, index, t, temperature);
        }
        Require(Heavy(wet, .75f) == StormWeather.TorrentialRain && Heavy(wet, .74f) != StormWeather.TorrentialRain &&
            Heavy(coast, 1) != StormWeather.TorrentialRain && Heavy(wet, 1, -1) != StormWeather.TorrentialRain &&
            Heavy(wet, 1, index: 0) == StormWeather.Rain && Heavy(wet, 1, type: StormType.Marine) == StormWeather.Rain, "torrential rain only in the strongest rainy-season storms");
        var site = StormSite.At(179.9, -50);
        var regions = StormSchedule.RegionsNear(site);
        List<StormEpisode> Plan(long start, long end) =>
            StormSchedule.Collect(12345, site, regions, start, end, (_, _) => 1, trial: true);
        var all = Plan(-6 * Day, 12 * Day);
        Require(all.Select(e => e.Type).Distinct().Count() == Enum.GetValues<StormType>().Count(t => t != StormType.Typhoon) && all.All(e => e.Type != StormType.Typhoon), "missing family");
        foreach (var e in all)
        {
            Require(e.Stages.All(s => s.Ticks > 0) && e.End - e.Start == e.Stages.Sum(s => s.Ticks)
                && e.End - e.Start <= StormSchedule.MaximumSpan, "invalid stage lengths");
            if (e.Type == StormType.Monsoon)
                Require(e.End - e.Start is >= 33000 and <= 2 * Day && e.Stages[1].Ticks is >= 5000 and <= 30000 &&
                    (e.Strength < .9f || e.Stages[1].Ticks >= 18500) && (e.Strength > .1f || e.Stages[1].Ticks <= 12000),
                    "monsoon length follows strength");
            if (e.Type == StormType.Thunder)
                Require(e.Stages[0].Ticks is >= 6000 and <= 12000, "afternoon thunder stays short");
            if (e.Type == StormType.Squall)
            {
                long local = e.Start + (long)Math.Round(StormSchedule.ReferenceLongitude(e.Region) / 360 * Day);
                Require((local % Day + Day) % Day is >= 42500 and <= 52500, "evening squall");
            }
        }
        for (long t = -Day; t < 6 * Day; t += 2731)
        {
            var narrow = Plan(t, t + 1);
            Require(all.Where(e => e.Start <= t && t < e.End).Select(e => e.Id).SequenceEqual(narrow.Select(e => e.Id)),
                "missed active family");
            var a = StormSchedule.At(all, t);
            var b = StormSchedule.At(narrow, t);
            Require(a?.Episode == b?.Episode && a?.Stage == b?.Stage && a?.Weather == b?.Weather, "reconstruction");
        }
    }

    internal static List<StormEpisode> Plan(JsonElement row)
    {
        var inputs = StormChecks.Read(row);
        var site = StormSite.At(row.GetProperty("Longitude").GetDouble(), row.GetProperty("Latitude").GetDouble());
        // Synthetic local summer at day zero, to compare climates over whole years.
        return StormSchedule.Collect(12345, site, StormSchedule.RegionsNear(site), 0, Until,
            (type, t) => StormClimate.Chance(type, inputs, MathF.Cos(2 * MathF.PI * (t % Year) / Year), true,
                cooling: t % Year is > 0 and < Year / 2), trial: true);
    }

    private static StormWeather Resolve(StormEpisode e, int index, in StormRegionInputs tile) =>
        StormSchedule.PlannedWeather(e, index, tile,
            StormClimate.SeasonalTemperature(tile, MathF.Cos(2 * MathF.PI * (e.Start % Year) / Year)));

    private static Dictionary<StormWeather, long> Count(List<StormEpisode> episodes, JsonElement row)
    {
        var totals = new Dictionary<StormWeather, long>();
        var weights = row.GetProperty("WeatherWeights");
        var tile = StormChecks.Read(row);
        var byId = episodes.ToDictionary(e => e.Id);
        for (long t = 0; t < Until;)
        {
            if (StormSchedule.At(episodes, t) is not { } s)
            {
                t = StormSchedule.NextStart(episodes, t, Until);
                continue;
            }
            var weather = Resolve(byId[s.Episode], s.Stage, tile);
            Require(weights.GetProperty(weather.ToString()).GetDouble() > 0, $"unsupported {weather}");
            long end = Math.Min(s.End, Until);
            totals[weather] = totals.GetValueOrDefault(weather) + end - t;
            t = end;
        }
        return totals;
    }

    // Replace only the first hour of the clearing. Keep every overlap boundary and episode ID.
    private static StormEpisode RainTail(StormEpisode e)
    {
        if (e.Type != StormType.Thunder) return e;
        var clear = e.Stages[1];
        return e with { Stages = [e.Stages[0], new(StormWeather.Rain, StormSchedule.Hour),
            clear with { Ticks = clear.Ticks - StormSchedule.Hour }] };
    }

    private static StormType[] Expected(string code, bool dlc) => code switch
    {
        "1" => [StormType.Thunder],
        "2" => [StormType.Monsoon, StormType.Marine],
        "3" or "4a" => [StormType.Marine, StormType.CoastalSnow],
        "4b" => [StormType.Marine, StormType.InlandSnow, StormType.Squall],
        "5" => dlc ? [StormType.DryLightning, StormType.Dust] : [StormType.DryLightning],
        "6" => dlc ? [StormType.Dust] : [],
        "7" => [StormType.Thunder, StormType.Monsoon],
        "8" => [StormType.Settled],
        _ => throw new InvalidDataException(code)
    };

    internal static void Report(string root)
    {
        Check();
        foreach (string profile in new[] { "core", "all-dlcs" })
        {
            using var fresh = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, $"regions-{profile}-fresh.json")));
            using var reload = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, $"regions-{profile}-reload.json")));
            var saved = reload.RootElement.GetProperty("sites").EnumerateArray().ToDictionary(s => s.GetProperty("Code").GetString()!);
            Require(saved.Count == 9, "missing development sites");
            foreach (var row in fresh.RootElement.GetProperty("sites").EnumerateArray())
            {
                string code = row.GetProperty("Code").GetString()!;
                var episodes = Plan(row);
                var after = Plan(saved[code]);
                Require(episodes.Select(e => e.Id).SequenceEqual(after.Select(e => e.Id)), $"reload {code}");
                var tile = StormChecks.Read(row);
                Require(episodes.Select(e => e.Type).ToHashSet().SetEquals(Expected(code, profile != "core")), $"families {code}");
                long separate = episodes.GroupBy(e => e.Type).Sum(group => Count(group.ToList(), row).Values.Sum());
                var baseline = Count(episodes, row);
                Require(baseline.ContainsKey(Blizzard) == (profile != "core" && code == "4b"), "inland blizzard");
                var tail = Count(episodes.Select(RainTail).ToList(), row);
                long relief = tail.GetValueOrDefault(StormWeather.Rain) - baseline.GetValueOrDefault(StormWeather.Rain);
                Require(relief >= 0 && relief == baseline.GetValueOrDefault(Clear) - tail.GetValueOrDefault(Clear), "rain tail");
                long overlap = separate - baseline.Values.Sum();
                Require(overlap >= 0, "combined time exceeds isolated time");
                Require(Count(after, saved[code]).OrderBy(p => p.Key).SequenceEqual(baseline.OrderBy(p => p.Key)), $"reload hours {code}");
                var monsoons = episodes.Where(e => e.Type == StormType.Monsoon).ToList();
                if (monsoons.Count > 0)
                    Console.WriteLine($"{profile} {code} monsoon by strength: " + string.Join(" | ", Enumerable.Range(0, 3).Select(i =>
                    {
                        var g = monsoons.Where(e => Math.Min(2, (int)(e.Strength * 3)) == i).ToList();
                        return g.Count == 0 ? "none" : $"{g.Count}: total {g.Average(e => (e.End - e.Start) / 2500.0):F1} h (max {g.Max(e => (e.End - e.Start) / 2500.0):F1}), " +
                            $"heavy {g.Average(e => e.Stages[1].Ticks / 2500.0):F1} h (max {g.Max(e => e.Stages[1].Ticks / 2500.0):F1}), " +
                            $"thunder in {g.Count(e => Resolve(e, 1, tile) == RainyThunderstorm)}";
                    })));
                Require(profile != "core" || !(baseline.ContainsKey(Blizzard) || baseline.ContainsKey(Sandstorm)), "DLC leak");
                Console.WriteLine($"{profile} {code} " + string.Join(" ", episodes.GroupBy(e => e.Type).Select(g => $"{g.Key}={g.Count()}")) +
                    " h/y " + string.Join(" ", baseline.Select(p => $"{p.Key}={p.Value / (2500.0 * Years):F2}")) +
                    $" overlap={overlap / (2500.0 * Years):F2} rain tail={relief / (2500.0 * Years):F2}");
            }
        }
    }
}
