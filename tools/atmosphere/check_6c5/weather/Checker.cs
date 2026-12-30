// SPDX-License-Identifier: GPL-3.0-or-later
using System.Diagnostics;
using PlanetsmithLocalWeather;
using static PlanetsmithLocalWeather.AtmosphereGrid;

// The approved easing, tried offline. The world's own values never change: typhoons read a private copy.
internal static class Checker
{
    private const int Years = 80, Measured = 20;

    internal static double Above(double x, double edge, double room) => x <= edge ? x : edge + (x - edge) / (1 + (x - edge) / room);
    internal static double Below(double x, double edge, double room) => -Above(-x, -edge, room);

    internal static (double Mean, double Drop, double Span) Target((double Mean, double Drop, double Span) p) =>
        (Above(p.Mean, 30, 2), Below(p.Drop, 2.5, 1), Above(p.Span, 17, 4));

    /// <summary>The same object when the world is inside every range.</summary>
    internal static AtmosphereTiles Ease(AtmosphereTiles t)
    {
        var old = Stress.Pattern(t);
        var goal = Target(old);
        if (goal.Span != old.Span) t = Stress.Change(t, "season", goal.Span / old.Span, []);
        if (goal.Drop != old.Drop) t = Stress.Change(t, "drop", goal.Drop, []);
        if (goal.Mean != old.Mean) t = Stress.Change(t, "offset", goal.Mean - old.Mean, []);
        return t;
    }

    internal static void Run(string output, Func<string, (AtmosphereTiles Own, int Seed)> load)
    {
        string dir = $"{output}/easing";
        Directory.CreateDirectory(dir);
        string[] planets = ["11-dev", "parity-beta", "11-dev-earth30", "11-dev-earth40", "parity-beta-earth30", "parity-beta-earth40"];
        var worlds = planets.Concat(["era5", "real"]).ToDictionary(n => n, load);
        (string Name, (string Kind, double Value)[] Steps)[] extremes =
        [
            ("warm7", [("offset", 7)]), ("warm14", [("offset", 14)]), ("warm20", [("offset", 20)]),
            ("season3", [("season", 3)]), ("season4", [("season", 4)]), ("flat", [("drop", 0)]),
            ("all", [("season", 3), ("drop", 0), ("offset", 14)]),
        ];
        var jobs = worlds.Keys.Select(w => (World: w, Case: "own", Steps: Array.Empty<(string, double)>()))
            .Concat(planets.SelectMany(w => extremes.Select(e => (w, e.Name, e.Steps)))).ToArray();
        var lines = new string[jobs.Length];
        Parallel.For(0, jobs.Length, new ParallelOptions { MaxDegreeOfParallelism = 8 }, n =>
        {
            var (name, label, steps) = jobs[n];
            var (raw, seed) = worlds[name];
            foreach (var (kind, value) in steps) raw = Stress.Change(raw, kind, value, []);
            var own = new AtmosphereWinds(Build(raw));

            var clock = Stopwatch.StartNew();
            var eased = Ease(raw);
            bool same = ReferenceEquals(eased, raw);
            var winds = same ? own : new AtmosphereWinds(Build(eased));
            var first = new AtmosphereStorms(winds, eased, seed, null, own) { Guard = true };
            // Measured before the backstop, so that the thinning sees the true count.
            var open = new AtmosphereStorms(winds, eased, seed, null, own);
            double average = open.Through(Measured - 1).Length / (double)Measured, goal = Above(average, 90, 15), factor = 1;
            AtmosphereStorms At(double f, bool guard) => new(winds, eased, seed, WindRules.Current with { StormRate = WindRules.Current.StormRate * f }, own) { Guard = guard };
            if (goal < average)
            {
                // Fewer storms hold each other back less, so the count falls slower than the chances. Try once, then correct from what happened.
                factor = Math.Pow(goal / average, 2);
                double got = At(factor, false).Through(Measured - 1).Length / (double)Measured;
                double slope = Math.Clamp(Math.Log(got / average) / Math.Log(factor), .25, 1.5);
                factor = Math.Min(1, factor * Math.Pow(goal / got, 1 / slope));
            }
            var final = factor == 1 ? first : At(factor, true);
            var storms = final.Through(Measured - 1);
            double seconds = clock.Elapsed.TotalSeconds;
            storms = final.Through(Years - 1);

            string untouched = "";
            if (label == "own")
            {
                var plain = new AtmosphereStorms(own, raw, seed).Through(Years - 1);
                bool equal = plain.Length == storms.Length && plain.Zip(storms).All(p => p.First.Id == p.Second.Id && p.First.Shown == p.Second.Shown && p.First.Path.SequenceEqual(p.Second.Path));
                untouched = $"{same && factor == 1 && equal}";
                Write($"{dir}/{name}-tracks.csv", storms);
            }
            // What the planet would do with no easing or guards, and with easing but no thinning.
            var before = label == "own" ? storms : new AtmosphereStorms(own, raw, seed).Through(Years - 1);
            int[] Blocks(AtmosphereStorm[] list)
            {
                var b = new int[6];
                foreach (var s in list) b[s.Start / AtmosphereStorms.Day % 60 / 10]++;
                return b;
            }
            var full = factor == 1 ? storms : open.Through(Years - 1);
            double shift = Blocks(full).Zip(Blocks(storms)).Max(p => Math.Abs(100.0 * p.First / Math.Max(1, full.Length) - 100.0 * p.Second / Math.Max(1, storms.Length)));

            var counts = new int[Years];
            int crossed = 0, over = 0;
            double travel = 0, peak = 0;
            foreach (var s in storms)
            {
                counts[s.Start / (AtmosphereStorms.Day * 60L)]++;
                foreach (var f in s.Path.Take(s.Shown))
                {
                    if (!double.IsFinite(f.Longitude + f.Latitude + f.WindMs + f.East + f.North + f.SizeDeg)) throw new InvalidDataException(name + label);
                    (travel, peak) = (Math.Max(travel, double.Hypot(f.East, f.North)), Math.Max(peak, f.WindMs));
                }
                if (s.Path.Take(s.Shown).Any(f => f.Latitude * s.Path[0].Latitude < 0)) crossed++;
            }
            foreach (int c in counts) if (c > 120) over++;
            var a = Stress.Pattern(raw);
            var b = Stress.Pattern(eased);
            var goals = Target(a);
            double miss = new[] { b.Mean - goals.Mean, b.Drop - goals.Drop, b.Span - goals.Span }.Max(Math.Abs);
            var (jump, turns) = Smoothness(raw, eased);
            lines[n] = FormattableString.Invariant($"{name},{label},{untouched},{a.Mean:F2},{a.Drop:F2},{a.Span:F2},{b.Mean:F2},{b.Drop:F2},{b.Span:F2},{miss:E1},{before.Length/(double)Years:F1},{before.Count(s => s.Path.Take(s.Shown).Any(f => f.Latitude * s.Path[0].Latitude < 0))},{average:F2},{goal:F2},{factor:F4},{storms.Length/(double)Years:F2},{counts.Max()},{over},{crossed},{travel:F1},{peak:F1},{final.Turned},{final.Eased},{final.Refused},{shift:F2},{jump:F3},{turns},{seconds:F1}");
            if (name == "parity-beta-earth40" && label is ("all" or "warm14")) Map($"{dir}/{name}-{label}", raw, eased, before, storms);
        });
        using var f = new StreamWriter($"{dir}/results.csv");
        f.WriteLine("world,case,untouched,mean,fall,season,eased_mean,eased_fall,eased_season,miss,before_yr,before_crossings,measured,goal,factor,after_yr,most_yr,years120,crossings,travel,peak,turned,peaks_eased,refused,block_shift,jump_c,sea_turns,seconds");
        foreach (string line in lines) f.WriteLine(line);

        // Move the warmth in small steps. The eased value must always rise, with no sudden change of slope.
        using var g = new StreamWriter($"{dir}/steps.csv");
        g.WriteLine("raw_mean,eased_mean,eased_fall,eased_season");
        for (double v = 0; v <= 20; v += .5)
        {
            var t = Stress.Change(worlds["11-dev"].Own, "offset", v, []);
            var e = Stress.Pattern(Ease(t));
            g.WriteLine($"{Stress.Pattern(t).Mean},{e.Mean},{e.Drop},{e.Span}");
        }
    }

    private static void Write(string path, AtmosphereStorm[] storms)
    {
        using var f = new StreamWriter(path);
        f.WriteLine("id,tick,lon,lat,wind_ms,land,travel");
        foreach (var s in storms)
            foreach (var fix in s.Path.Take(s.Shown))
                f.WriteLine($"{s.Id},{fix.Tick},{fix.Longitude:F5},{fix.Latitude:F5},{fix.WindMs:F4},{fix.Land},{double.Hypot(fix.East, fix.North)}");
    }

    private static double[] Annual(AtmosphereGrid g) => Field((_, k) => .5 * (g.WaterWinterC[k] + g.WaterSummerC[k]));

    /// <summary>Largest step in the adjustment between neighbouring sea cells, and new places where the zonal sea warms poleward.</summary>
    private static (double Jump, int Turns) Smoothness(AtmosphereTiles raw, AtmosphereTiles eased)
    {
        AtmosphereGrid one = Build(raw), two = Build(eased);
        double[] a = Annual(one), b = Annual(two);
        double jump = 0;
        for (int k = 0; k < Cells; k++)
        {
            int east = k / Columns * Columns + (k + 1) % Columns;
            foreach (int other in k + Columns < Cells ? new[] { east, k + Columns } : [east])
                if (one.Ocean[k] >= .5 && one.Ocean[other] >= .5)
                    jump = Math.Max(jump, Math.Abs(b[k] - a[k] - (b[other] - a[other])));
        }
        double[] Zone(double[] v) => Row(i =>
        {
            double sum = 0, all = 0;
            for (int k = i * Columns; k < (i + 1) * Columns; k++) (sum, all) = (sum + one.Ocean[k] * v[k], all + one.Ocean[k]);
            return all < 5 ? double.NaN : sum / all;
        });
        double[] u = Zone(a), w = Zone(b);
        int turns = 0;
        for (int i = 0; i + 1 < Rows; i++)
        {
            int side = Latitude[i] < 0 ? -1 : 1;
            if (Latitude[i] * Latitude[i + 1] < 0) continue;
            if (side * (w[i + 1] - w[i]) > 0 && side * (u[i + 1] - u[i]) <= 0) turns++;
        }
        return (jump, turns);
    }

    /// <summary>Grids for a picture: land, sea before and after, and storm fixes in 2.5° cells before and after.</summary>
    private static void Map(string path, AtmosphereTiles raw, AtmosphereTiles eased, AtmosphereStorm[] before, AtmosphereStorm[] after)
    {
        AtmosphereGrid one = Build(raw), two = Build(eased);
        double[] Tracks(AtmosphereStorm[] storms)
        {
            var d = new double[Cells];
            foreach (var s in storms)
                foreach (var f in s.Path.Take(s.Shown)) d[AtmosphereStormSea.CellAt(f.Longitude, f.Latitude)]++;
            return d;
        }
        using var w = new BinaryWriter(File.Create(path + ".grid"));
        foreach (double[] field in new[] { one.Land, Annual(one), Annual(two), Tracks(before), Tracks(after) })
            foreach (double v in field) w.Write(v);
    }
}
