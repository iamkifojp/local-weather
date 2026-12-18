using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>Task 11f: which storms flood rivers, when rivers flood, and how often that happens over 30 years.</summary>
internal static class StormFloodChecks
{
    private const int Day = StormSchedule.Day, Year = 60 * Day, Years = 30;

    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidDataException(message);
    }

    internal static void Check()
    {
        foreach (StormType type in Enum.GetValues<StormType>())
        {
            float weight = StormFlood.Weight(type);
            Require(weight > 0 == type is StormType.Monsoon or StormType.Marine, $"flood family {type}");
            int hits = 0;
            const int n = 40000;
            for (int i = 0; i < n; i++)
                if (StormFlood.Floods((ulong)i * 0x9E37_79B9_7F4A_7C15UL, type, (i % 100 + .5f) / 100)) hits++;
            Require(Math.Abs(hits / (float)n - weight) < .01f, $"mean flood chance {type}: {hits / (float)n}");
            Require(!StormFlood.Floods(1, type, float.NaN), "invalid strength");
        }

        var monsoon = new StormRegionInputs(22, .1f, 12, 30, 1.5f, .8f, .1f, true, false, true, 28, StormPotential.All);
        FloodSeason At(StormRegionInputs t, float phase, bool cooling) => StormFlood.SeasonAt(t, phase, true, cooling);
        foreach (float sign in new[] { -1f, 1f })
        {
            var t = monsoon with { Belt = sign * 22 };
            Require(At(t, 1, false) == FloodSeason.RainySeason && At(t, -1, false) == FloodSeason.Closed, "monsoon season");
            var cold = new StormRegionInputs(sign * 50, .95f, -20, 20, 1.2f, 0, .1f, false, false, false, -999, StormPotential.All);
            Require(At(cold, 0, false) == FloodSeason.Snowmelt && At(cold, 0, true) != FloodSeason.Snowmelt &&
                At(cold, -1, false) != FloodSeason.Snowmelt, "snowmelt only as the year warms");
            var coast = new StormRegionInputs(sign * 37, .05f, 2, 28, 1.8f, 0, .1f, false, false, true, 26, StormPotential.All);
            Require(At(coast, 0, true) == FloodSeason.Fronts && At(coast, 0, false) == FloodSeason.Closed, "autumn fronts");
        }
        var dry = new StormRegionInputs(25, .9f, 10, 35, .2f, 0, .8f, false, true, false, -999, StormPotential.All) { Desert = true };
        Require(At(dry, 0, false) == FloodSeason.Unexplained && At(monsoon with { Summer = 999 }, 1, false) == FloodSeason.Unexplained &&
            StormFlood.SeasonAt(monsoon, 1, false, false) == FloodSeason.Unexplained &&
            StormFlood.SeasonAt(monsoon, float.NaN, true, false) == FloodSeason.Unexplained, "fall back to the game's season");

        // The flood tick must not move when the calendar is rebuilt partway through, even beside a stronger storm.
        var site = StormSite.At(20, -24);
        var regions = StormSchedule.RegionsNear(site);
        List<StormEpisode> Plan(long from, long to) => StormSchedule.Collect(5122, site, regions, from, to, (_, _) => 1, trial: true);
        var all = Plan(0, 20 * Day);
        int seen = 0;
        for (long t = 0; t < 14 * Day; t += 997)
            if (StormSchedule.At(all, t) is { } a)
            {
                var b = StormSchedule.At(Plan(t - 1, t + 1), t)!.Value;
                var e = all.Single(x => x.Id == a.Episode);
                long start = e.Start + e.Stages.Take(a.Stage).Sum(s => (long)s.Ticks);
                Require(a.Episode == b.Episode && a.Peak == b.Peak && a.Peak == start + e.Stages[a.Stage].Ticks / 2, "moved flood tick");
                seen++;
            }
        Require(seen > 100, "no episodes to compare");
    }

    internal static void Report(string root)
    {
        Check();
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "regions-all-dlcs-fresh.json")));
        Console.WriteLine("site scale | monsoon/y front/y | flood hits/y started/y blocked/y | years with none/1/2/3+ | shortest gap d | % time flooding");
        foreach (var row in json.RootElement.GetProperty("sites").EnumerateArray())
        {
            var episodes = FamilyReplay.Plan(row);
            string code = row.GetProperty("Code").GetString()!;
            foreach (float scale in new[] { .5f, 1f, 2f })
            {
                // The flood comes only if this storm is the one running at its own peak.
                long Peak(StormEpisode e) => e.Start + e.Stages[0].Ticks + e.Stages[StormFlood.PeakStage].Ticks / 2;
                var hits = episodes.Where(e => StormFlood.Floods(e.Id, e.Type, e.Strength, scale) &&
                    StormSchedule.At(episodes, Peak(e))?.Episode == e.Id).Select(Peak).Order().ToList();
                // Mean life of the game's flood: 240,000 ticks rising, then 240,000 to 360,000 standing.
                const int life = 540_000;
                var started = new List<long>();
                foreach (long t in hits)
                    if (started.Count == 0 || t >= started[^1] + life) started.Add(t);
                var perYear = Enumerable.Range(0, Years).Select(y => started.Count(t => t / Year == y)).ToArray();
                double gap = started.Count < 2 ? double.NaN : started.Zip(started.Skip(1), (a, b) => (b - a) / (double)Day).Min();
                Console.WriteLine($"{code,2} {scale} | {episodes.Count(e => e.Type == StormType.Monsoon) / 30.0:F1} " +
                    $"{episodes.Count(e => e.Type == StormType.Marine) / 30.0:F1} | {hits.Count / 30.0:F2} {started.Count / 30.0:F2} " +
                    $"{(hits.Count - started.Count) / 30.0:F2} | {perYear.Count(n => n == 0)}/{perYear.Count(n => n == 1)}/" +
                    $"{perYear.Count(n => n == 2)}/{perYear.Count(n => n > 2)} | {gap:F1} | {100.0 * started.Count * life / (Years * (double)Year):F0}");
            }
        }
    }
}
