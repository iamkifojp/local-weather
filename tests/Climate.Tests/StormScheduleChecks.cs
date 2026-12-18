using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>Game-free checks of the regional storm calendar, and a report on sites 1 and 8 (argument "storms").</summary>
internal static class StormScheduleChecks
{
    private const int Seed = 12345, Day = StormSchedule.Day, Year = 60 * Day;
    private static readonly Func<StormType, long, float> Always = (_, _) => 1f;

    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidDataException("Storm schedule: " + message);
    }

    private static List<StormEpisode> Get(StormSite site, long from, long to, Func<StormType, long, float> chance, int seed = Seed) =>
        StormSchedule.Collect(seed, site, StormSchedule.RegionsNear(site), from, to, chance);

    private static string Text(IEnumerable<StormEpisode> episodes) => string.Join("|", episodes.OrderBy(e => e.Id)
        .Select(e => $"{e.Id:x}/{e.Type}/{e.Start}/{e.End}/{string.Join(",", e.Stages.Select(s => $"{s.Weather}:{s.Ticks}"))}"));

    internal static void Check()
    {
        Func<StormType, long, float> some = (type, _) => type == StormType.Thunder ? .2f : .05f;
        var home = StormSite.At(71.89, -.5);
        int[] every = Enumerable.Range(0, StormSchedule.RegionCount).ToArray();

        // A frozen sample. If this changes, every existing save's storms change too.
        var frozen = Get(home, 90 * Day, 92 * Day, some);
        Require(Text(frozen) == FrozenSample, "frozen sample changed: " + Text(frozen));

        // The nearby-region shortcut misses nothing, at the date line, the poles and region corners too.
        foreach (var (lon, lat) in new[] { (71.89, -.5), (180.0, 12.0), (-180.0, 12.0), (179.99, -60.0), (0.0, 89.9),
            (120.0, -90.0), (-150.0, 10.0), (-180.0, 0.0), (33.3, 75.0), (-5.1, -80.0) })
        {
            var site = StormSite.At(lon, lat);
            var near = Get(site, 200 * Day, 203 * Day, Always);
            var all = StormSchedule.Collect(Seed, site, every.Reverse().ToArray(), 200 * Day, 203 * Day, Always);
            Require(near.Count > 0 && Text(near) == Text(all), $"regions or their order at {lon}, {lat}");
        }
        Require(Text(Get(StormSite.At(180, 12), 0, Day * 9, Always)) == Text(Get(StormSite.At(-180, 12), 0, Day * 9, Always)), "date line");

        // Any starting point gives the same stage, across a new year and before day 0: nothing depends on history.
        foreach (long start in new[] { Year - 3L * Day, -4L * Day, 595L * Year })
        {
            var wide = Get(home, start - 20 * Day, start + 20 * Day, some);
            for (long t = start; t < start + 6 * Day; t += 1777)
            {
                var narrow = Get(home, t - 1, t + StormSchedule.MaximumSpan + 1, some);
                Require(StormSchedule.At(narrow, t) is var a && a?.End == StormSchedule.At(wide, t)?.End &&
                    a?.Episode == StormSchedule.At(wide, t)?.Episode && a?.Stage == StormSchedule.At(wide, t)?.Stage, $"lookup at {t}");
            }
        }

        // Stages tile time without gaps or overlap, in order, and every end is where the next answer begins.
        var busy = Get(home, 0, 40 * Day, Always);
        long tick = StormSchedule.At(busy, 5 * Day)?.End ?? 5 * Day;
        int segments = 0;
        while (tick < 30 * Day)
        {
            if (StormSchedule.At(busy, tick) is not { } s) { tick = StormSchedule.NextStart(busy, tick, long.MaxValue); continue; }
            Require(s.Start == tick && s.End > tick, $"segment {s} at {tick}");
            foreach (long inside in new[] { tick, (tick + s.End) / 2, s.End - 1 })
                Require(StormSchedule.At(busy, inside) == s, "segment changed midway");
            busy.Reverse();
            Require(StormSchedule.At(busy, tick) == s, "episode order");
            Require(StormSchedule.At(busy, s.End) is not { } next || next.Start == s.End, "next segment start");
            tick = s.End;
            segments++;
        }
        Require(segments > 20, "too few segments");

        // Every episode keeps to its family's timetable, at its region's own local time.
        foreach (var e in Get(home, 0, 400 * Day, Always))
        {
            long local = e.Start + (long)Math.Round(StormSchedule.ReferenceLongitude(e.Region) / 360 * Day);
            double hour = (local % Day + Day) % Day / (double)StormSchedule.Hour;
            Require(e.End - e.Start == e.Stages.Sum(s => (long)s.Ticks) && e.End - e.Start <= StormSchedule.MaximumSpan, "span");
            if (e.Type == StormType.Thunder)
                Require(hour is >= 13 and <= 17 && e.Stages[0].Ticks is >= 6000 and <= 12000, $"thunder at {hour:F2}");
        }

        // A seed chooses when, never whether. No chance means no storm, and a higher chance only adds storms.
        for (int seed = 0; seed < 50; seed++)
        {
            Require(Get(home, 0, 60 * Day, (_, _) => 0f, seed).Count == 0, "seed made a storm without a climate");
            var low = Get(home, 0, 60 * Day, some, seed).Select(e => e.Id).ToHashSet();
            var high = Get(home, 0, 60 * Day, Always, seed).Select(e => e.Id).ToHashSet();
            Require(low.IsSubsetOf(high) && high.Count > low.Count, "chance order");
        }
        Require(Text(Get(home, 0, 60 * Day, some, 1)) != Text(Get(home, 0, 60 * Day, some, 2)), "seeds agree");

        // The slots never limit frequency, and no latitude is favoured by the shape of the grid.
        double[] days = new[] { 0.0, 25, 45, 65, 85 }.Select(lat => ThunderDays(lat, 1f)).ToArray();
        double[] part = new[] { 0.0, 25, 45, 65, 85 }.Select(lat => ThunderDays(lat, .2f)).ToArray();
        Require(days.Min() >= .93 && part.Max() - part.Min() < .05, $"coverage {string.Join(" ", days.Concat(part).Select(d => d.ToString("F3")))}");

        // Climate rules: chances follow climate and are exactly zero outside it.
        Require(StormClimate.Chance(StormType.Thunder, Humid, 1, true) > StormClimate.Chance(StormType.Thunder, Humid with { Winter = 20, Summer = 27 }, 1, true) &&
            StormClimate.Chance(StormType.Thunder, Humid with { Summer = 24, Winter = 20 }, 1, true) == 0 &&
            StormClimate.Chance(StormType.Thunder, Humid with { Supported = StormPotential.Settled }, 1, true) == 0 &&
            StormClimate.Chance(StormType.Settled, Humid, 1, true) == 0 && StormClimate.Chance(StormType.Thunder, Sheltered, 1, true) == 0 &&
            StormClimate.Chance(StormType.Settled, Sheltered, 0, false) > 0, "chances");
    }

    // Sites 1 and 8 as measured in 11a-3.
    private static readonly StormRegionInputs Humid = new(-.5f, .05f, 31.9f, 38.2f, 2.04f, .03f, 0, false, false, true, 35.8f, StormPotential.All);
    private static readonly StormRegionInputs Sheltered = new(-.74f, 1f, 13.3f, 23.4f, .61f, 0, .82f, false, false, false, float.NaN, StormPotential.All);

    private static double ThunderDays(double latitude, float chance)
    {
        int hit = 0, total = 0;
        for (int lon = -180; lon < 180; lon += 24)
        {
            var found = Get(StormSite.At(lon, latitude), 0, 200 * Day, (type, _) => type == StormType.Thunder ? chance : 0);
            hit += found.Select(e => (e.Start + (long)Math.Round(StormSchedule.ReferenceLongitude(e.Region) / 360 * Day)) / Day).Distinct().Count();
            total += 200;
        }
        return hit / (double)total;
    }

    internal static void Report()
    {
        float Phase(long tick) => MathF.Cos(2 * MathF.PI * (tick / (float)Year % 1f));
        foreach (var (name, inputs, lon, lat) in new[] { ("1", Humid, 71.89, -.5), ("8", Sheltered, -21.16, -.74) })
        {
            const int years = 100;
            var site = StormSite.At(lon, lat);
            var found = Get(site, 0, (long)years * Year, (type, start) => StormClimate.Chance(type, inputs, Phase(start), true));
            var ticks = new SortedDictionary<string, long>();
            var runs = new List<double>();
            found.Sort((a, b) => a.Start.CompareTo(b.Start));
            for (long t = 0; t < (long)years * Year;)
            {
                var window = found.Where(e => e.End > t - 1 && e.Start < t + StormSchedule.MaximumSpan + 1).ToList();
                if (StormSchedule.At(window, t) is not { } s) { t = StormSchedule.NextStart(found, t, long.MaxValue); continue; }
                ticks[s.Weather.ToString()] = ticks.GetValueOrDefault(s.Weather.ToString()) + s.End - t;
                runs.Add((s.End - t) / 2500.0);
                t = s.End;
            }
            Console.WriteLine($"site {name}: episodes/year {found.Count / (double)years:F1}, " +
                string.Join(", ", ticks.Select(p => $"{p.Key} {p.Value / (double)((long)years * Year):P1} of time")) +
                $", stages median {runs.Order().ElementAt(runs.Count / 2):F1} h");
        }

        // Two colonies a given distance apart with identical climates, counted over the hours when either has a storm.
        // Distance alone lowers these figures. The game check compares real neighbours with different climates.
        foreach (double apart in new[] { 0.3, 1, 2, 4, 8, 16 })
        {
            long same = 0, either = 0;
            for (int lon = -170; lon < 180; lon += 20)
            {
                Func<StormType, long, float> chance = (type, start) => StormClimate.Chance(type, Humid, Phase(start), true);
                var a = Get(StormSite.At(lon, 2), 0, 60 * Day, chance);
                var b = Get(StormSite.At(lon + apart, 2), 0, 60 * Day, chance);
                for (long t = 0; t < 60 * Day; t += 2500)
                {
                    var x = StormSchedule.At(a, t);
                    var y = StormSchedule.At(b, t);
                    if (x == null && y == null) continue;
                    either++;
                    if (x?.Episode == y?.Episode && x?.Stage == y?.Stage) same++;
                }
            }
            Console.WriteLine($"{apart}° apart: same stage {same / (double)either:P1} of hours when either has a storm");
        }

        var timed = StormSite.At(71.89, -.5);
        int[] regions = StormSchedule.RegionsNear(timed);
        const int plans = 2000;
        long began = Stopwatch.GetTimestamp();
        for (int i = 0; i < plans; i++)
            StormSchedule.Collect(Seed, timed, regions, i * Day, i * Day + 7 * Day, (type, start) => StormClimate.Chance(type, Humid, 0, true));
        Console.WriteLine($"plan for seven days over {regions.Length} regions: {Stopwatch.GetElapsedTime(began).TotalMicroseconds / plans:F1} µs");
    }

    private const string FrozenSample =
        "d10881dbf4eda69/Thunder/5482012/5498988/RainyThunderstorm:6363,Clear:10613|512e9943d139fd9a/Settled/5481114/5637795/Clear:156681|69fd987fd7100656/Thunder/5484629/5498938/RainyThunderstorm:7306,Clear:7003|6b7a57f6e01a1e9d/Thunder/5428276/5451735/RainyThunderstorm:11437,Clear:12022";
}
