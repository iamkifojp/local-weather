// SPDX-License-Identifier: GPL-3.0-or-later
using System.Diagnostics;
using PlanetsmithLocalWeather;
using static PlanetsmithLocalWeather.AtmosphereGrid;

// Runs the game's own planet check on saved and extreme worlds.
internal static class Checker
{
    private const int Years = 80;

    internal static void Run(string output, Func<string, (AtmosphereTiles Own, int Seed)> load)
    {
        string dir = $"{output}/easing";
        Directory.CreateDirectory(dir);
        string[] planets = ["11-dev", "parity-beta", "11-dev-earth30", "11-dev-earth40", "parity-beta-earth30", "parity-beta-earth40"];
        var worlds = planets.Concat(["era5", "real"]).ToDictionary(n => n, load);
        // The game rounds temperatures the way a save does. No saved world may slip outside a range because of that.
        using (var r = new StreamWriter($"{dir}/rounded.csv"))
        {
            r.WriteLine("world,mean,fall,season,rounded_mean,rounded_fall,rounded_season,untouched");
            foreach (var (name, (t, _)) in worlds)
            {
                static double Half(double v) => RegionalWind.QuantizeHalf((float)v);
                var q = t with { WinterC = [.. t.WinterC.Select(Half)], SummerC = [.. t.SummerC.Select(Half)] };
                var (x, y) = (SeaPattern.Of(t)!.Value, SeaPattern.Of(q)!.Value);
                r.WriteLine(FormattableString.Invariant($"{name},{x.MeanC:F4},{x.FallC:F4},{x.RangeC:F4},{y.MeanC:F4},{y.FallC:F4},{y.RangeC:F4},{ReferenceEquals(PlanetCheck.Ease(q, y), q) && PlanetCheck.Milder(y.MeanC) == 0}"));
            }
        }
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
            var clock = Stopwatch.StartNew();
            var check = PlanetCheck.Run(raw, seed);
            double seconds = clock.Elapsed.TotalSeconds;
            var (own, eased, final, report) = (check.Winds, check.StormTiles, check.Storms, check.Report);
            bool same = ReferenceEquals(eased, raw);
            double average = report.StormsFound, goal = report.StormsGoal, factor = report.Rate;
            var open = factor == 1 ? final : new AtmosphereStorms(new AtmosphereWinds(Build(eased)), eased, seed, null, own);
            var storms = final.Through(Years - 1);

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
            var a = SeaPattern.Of(raw)!.Value;
            var b = SeaPattern.Of(eased)!.Value;
            var goals = PlanetCheck.Target(a);
            double miss = new[] { b.MeanC - goals.MeanC, b.FallC - goals.FallC, b.RangeC - goals.RangeC }.Max(Math.Abs);
            var (jump, turns) = Smoothness(raw, eased);
            lines[n] = FormattableString.Invariant($"{name},{label},{untouched},{a.MeanC:F2},{a.FallC:F2},{a.RangeC:F2},{b.MeanC:F2},{b.FallC:F2},{b.RangeC:F2},{miss:E1},{before.Length/(double)Years:F1},{before.Count(s => s.Path.Take(s.Shown).Any(f => f.Latitude * s.Path[0].Latitude < 0))},{average:F2},{goal:F2},{factor:F4},{storms.Length/(double)Years:F2},{counts.Max()},{over},{crossed},{travel:F1},{peak:F1},{final.Guards.Turned},{final.Guards.Eased},{final.Guards.Refused},{shift:F2},{jump:F3},{turns},{seconds:F1}");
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
            var e = SeaPattern.Of(PlanetCheck.Ease(t, SeaPattern.Of(t)!.Value))!.Value;
            g.WriteLine($"{Stress.Pattern(t).Mean},{e.MeanC},{e.FallC},{e.RangeC}");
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
