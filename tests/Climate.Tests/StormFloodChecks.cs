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
        var monsoon = new StormRegionInputs(22, .1f, 12, 30, 1.5f, .8f, .1f, true, false, true, 28, StormPotential.All);
        foreach (StormType type in Enum.GetValues<StormType>())
            Require(StormFlood.Chance(type, monsoon, 1, true, false, .5f) > 0 == type is StormType.Monsoon or StormType.Marine or StormType.Typhoon, $"flood family {type}");
        float Odds(StormRegionInputs t, float phase = 1, float strength = .5f) => StormFlood.Chance(StormType.Monsoon, t, phase, true, false, strength);
        Require(MathF.Abs(Odds(monsoon with { Moisture = 1 }) - .25f) < .01f && MathF.Abs(Odds(monsoon with { Moisture = 2 }) - .5f) < .01f,
            "the chance follows moisture");
        Require(Odds(monsoon, 1) > Odds(monsoon, .3f) && Odds(monsoon, .3f) > Odds(monsoon, 0) && Odds(monsoon, 0) > Odds(monsoon, -1) &&
            Odds(monsoon, -1) > 0, "the chance follows the season");
        Require(Odds(monsoon, 1, 1) > Odds(monsoon, 1, 0) && Odds(monsoon, 1, float.NaN) == 0 &&
            Odds(monsoon with { Moisture = float.NaN }) == 0 && Odds(monsoon with { Moisture = 3 }, 1, 1) <= 1, "strength and invalid input");
        float Typhoon(float phase) => StormFlood.Chance(StormType.Typhoon, monsoon with { Moisture = 1 }, phase, true, false, .5f);
        Require(MathF.Abs(Typhoon(-1) - .25f) < 1e-5f && Typhoon(1) == Typhoon(-1), "typhoon floods follow the storm, not the season");
        int hits = 0;
        for (int i = 0; i < 40000; i++)
            if (StormFlood.Floods((ulong)i * 0x9E37_79B9_7F4A_7C15UL, .3f)) hits++;
        Require(Math.Abs(hits / 40000f - .3f) < .01f, "even draw");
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
        Console.WriteLine("site moisture | storms/y | chance of a mean storm by quadrum from midsummer | floods/y, by quadrum | years with none/1/2/3+ | shortest gap d | % time flooding");
        foreach (var row in json.RootElement.GetProperty("sites").EnumerateArray())
        {
            var episodes = FamilyReplay.Plan(row);
            var inputs = StormChecks.Read(row);
            // The same synthetic year as the family replay: midsummer at day zero, cooling for the first half.
            (float Phase, bool Cooling) When(long t) => (MathF.Cos(2 * MathF.PI * (t % Year) / Year), t % Year is > 0 and < Year / 2);
            float Chance(StormType type, long t, float strength) => StormFlood.Chance(type, inputs, When(t).Phase, true, When(t).Cooling, strength);
            long Peak(StormEpisode e) => e.Start + e.Stages[0].Ticks + e.Stages[StormFlood.PeakStage].Ticks / 2;
            var able = episodes.Where(e => StormFlood.Weight(e.Type) > 0).ToList();
            // The flood comes only if this storm is the one running at its own peak.
            var hits = able.Where(e => StormFlood.Floods(e.Id, Chance(e.Type, Peak(e), e.Strength)) &&
                StormSchedule.At(episodes, Peak(e))?.Episode == e.Id).Select(Peak).Order().ToList();
            // Mean life of the game's flood: 240,000 ticks rising, then 240,000 to 360,000 standing.
            const int life = 540_000;
            var started = new List<long>();
            foreach (long t in hits)
                if (started.Count == 0 || t >= started[^1] + life) started.Add(t);
            // Quadrums centred on midsummer, autumn, midwinter and spring.
            static int Quadrum(long t) => (int)((t + Year / 8) % Year / (Year / 4));
            string odds = string.Join(" ", Enumerable.Range(0, 4).Select(q =>
            {
                var here = able.Where(e => Quadrum(Peak(e)) == q).ToList();
                return here.Count == 0 ? "-" : $"{here.Average(e => Chance(e.Type, Peak(e), .5f)):P0}({here.Count / 30.0:F1}/y)";
            }));
            var perYear = Enumerable.Range(0, Years).Select(y => started.Count(t => t / Year == y)).ToArray();
            double gap = started.Count < 2 ? double.NaN : started.Zip(started.Skip(1), (a, b) => (b - a) / (double)Day).Min();
            Console.WriteLine($"{row.GetProperty("Code").GetString(),2} {inputs.Moisture:F2} | {able.Count / 30.0:F1} | {odds} | {started.Count / 30.0:F2}: " +
                string.Join(" ", Enumerable.Range(0, 4).Select(q => $"{started.Count(t => Quadrum(t) == q) / 30.0:F2}")) +
                $" | {perYear.Count(n => n == 0)}/{perYear.Count(n => n == 1)}/{perYear.Count(n => n == 2)}/{perYear.Count(n => n > 2)} | {gap:F1} | {100.0 * started.Count * life / (Years * (double)Year):F0}");
        }
    }
}
