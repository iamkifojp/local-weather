// SPDX-License-Identifier: GPL-3.0-or-later
using PlanetsmithLocalWeather;
using static PlanetsmithLocalWeather.AtmosphereGrid;

// Push one world value at a time on private copies to see where the weather stops behaving. Offline only.
internal static class Stress
{
    // Tropical mean, drop and season together: the edges of the drafted ranges, then the furthest easing allows.
    private static readonly (double Mean, double Drop, double Season)[] Corners =
        [(34, 0, 22.5), (34, 9, 22.5), (34, 9, 0), (38, -2, 28.5), (38, 12, 28.5), (22, 9, 22.5), (22, 12, 28.5)];

    internal static void Run(string output, string part, Func<string, (AtmosphereTiles Own, AtmosphereTiles Season, int Seed)> load)
    {
        var worlds = new[] { "11-dev", "parity-beta" }.Select(n => (Name: n, World: load(n))).ToArray();
        var cases = new List<(string Kind, double Value)> { ("none", 0) };
        foreach (double v in new[] { -20d, -12, -8, -4, -2, 2, 4, 6, 8, 12, 20 }) cases.Add(("offset", v));
        foreach (double v in new[] { 0, .5, 1.5, 2, 3, 4 }) cases.Add(("season", v));
        foreach (double v in new[] { 0d, 2.5, 5, 9, 11, 14 }) cases.Add(("drop", v));
        foreach (double v in new[] { 0d, 1.5, 2 }) cases.Add(("track", v));
        foreach (double v in new[] { 2d, 3 }) cases.Add(("height", v));
        cases.Add(("season", 2.5));
        cases.Add(("drop", -2));
        for (int c = 0; c < Corners.Length; c++) cases.Add(("corner", c));
        if (part == "sweep")
            Sweep(worlds.SelectMany(w => cases.Select(c => (w.Name, w.World, c.Kind, c.Value, Corners))).ToArray(), 20, $"{output}/planets/scores/stress.csv");

        if (part == "sweep") return;

        // Candidate edges for the full 80 years, with ocean shares from 35 to 70%.
        var points = new List<(double Mean, double Drop, double Season)>();
        foreach (double mean in new[] { 28d, 30, 32, 34 })
            foreach (var (drop, season) in new[] { (7d, 11d), (0, 22.5), (9, 22.5) })
                points.Add((mean, drop, season));
        points.AddRange([(26, 7, 22.5), (26, 7, 28), (26, 0, 28), (30, 0, 28), (30, 12, 11), (22, 9, 22.5), (30, 7, 0)]);
        // Chosen after seeing the first set: how flat the tropics and how strong or weak the seasons can be.
        if (part == "limits")
            points = [(30, 0, 11), (30, 2.5, 11), (30, 2.5, 17), (30, 2.5, 22.5), (30, 4, 22.5), (34, 2.5, 17), (24, 2.5, 17), (30, 7, 3), (30, 7, 5.5), (30, 9, 17)];
        // The corners of the drafted box, then two steps outside it.
        if (part == "box")
            points = [(30, 2.5, 1.4), (30, 12, 1.4), (30, 2.5, 14), (30, 12, 14), (22, 2.5, 1.4), (22, 2.5, 14), (30, 5, 17), (30, 7, 17)];
        // Where eased worlds can end up, and a planet without tilt.
        if (part == "eased")
            points = [(30, 1.5, 11), (32, 1.5, 21), (26, 7, 1.4)];
        var edges = points.ToArray();
        var wide = worlds.Concat(new[] { "11-dev-earth30", "11-dev-earth40", "parity-beta-earth30", "parity-beta-earth40" }.Select(n => (Name: n, World: load(n))));
        Sweep(wide.SelectMany(w => edges.Select((_, c) => (w.Name, w.World, "corner", (double)c, edges))).ToArray(), 80, $"{output}/planets/scores/{part}80.csv");
    }

    /// <summary>Tries a year from the birth chances alone, beside the counts already saved for each 80-year case.</summary>
    internal static void Predict(string output, Func<string, (AtmosphereTiles Own, AtmosphereTiles Season, int Seed)> load)
    {
        var worlds = new[] { "11-dev", "parity-beta", "11-dev-earth30", "11-dev-earth40", "parity-beta-earth30", "parity-beta-earth40" }.ToDictionary(n => n, n => load(n).Own);
        var cases = new[] { "edges80", "limits80", "box80", "eased80" }.SelectMany(f => File.ReadLines($"{output}/planets/scores/{f}.csv").Skip(1)).Select(l => l.Split(',')).ToArray();
        var lines = new string[cases.Length];
        Parallel.For(0, cases.Length, new ParallelOptions { MaxDegreeOfParallelism = 5 }, n =>
        {
            var a = cases[n];
            var t = Change(worlds[a[0]], "corner", 0, [(double.Parse(a[3]), double.Parse(a[4]), double.Parse(a[5]))]);
            lines[n] = $"{string.Join(",", a[..1].Concat(a[3..7]))},{Tries(t)}";
        });
        File.WriteAllLines($"{output}/planets/scores/predict.csv", lines.Prepend("world,tropical_c,drop_c,season_c,births_yr,tries"));
    }

    internal static double Tries(AtmosphereTiles t)
    {
        var grid = Build(t);
        var births = new AtmosphereStormBirths(t, grid, new AtmosphereStormSea(new AtmosphereWinds(grid)), WindRules.Current.StormLate, WindRules.Current.StormRise);
        return births.Plain.Sum(p => Math.Min(.95, WindRules.Current.StormRate * p));
    }

    private static void Sweep((string Name, (AtmosphereTiles Own, AtmosphereTiles Season, int Seed) World, string Kind, double Value, (double, double, double)[] Points)[] jobs, int Years, string path)
    {
        var lines = new string[jobs.Length];
        Parallel.For(0, jobs.Length, new ParallelOptions { MaxDegreeOfParallelism = 5 }, n =>
        {
            var (name, world, kind, value, points) = jobs[n];
            var tiles = Change(world.Own, kind, value, points);
            var winds = new AtmosphereWinds(Build(tiles));
            var storms = new AtmosphereStorms(winds, tiles, world.Seed).Through(Years - 1);
            int[] counts = new int[Years];
            int crossings = 0, five = 0, over = 0;
            double travel = 0, peak = 0;
            foreach (var s in storms)
            {
                counts[s.Start / (AtmosphereStorm.Hour * 1440L)]++;
                var fixes = s.Path.Take(s.Shown).ToArray();
                if (fixes.Any(f => !double.IsFinite(f.Longitude + f.Latitude + f.WindMs + f.East + f.North + f.SizeDeg)))
                    throw new InvalidDataException($"{name} {kind} {value}");
                if (fixes.Any(f => f.Latitude * fixes[0].Latitude < 0)) crossings++;
                if (fixes.Length >= 21) five++;
                travel = Math.Max(travel, fixes.Max(f => double.Hypot(f.East, f.North)));
                double top = fixes.Max(f => f.WindMs);
                peak = Math.Max(peak, top);
                if (top > 100) over++;
            }
            (double Mean, double Most) Speed(Func<WindDate, WindField> field, double scale)
            {
                double sum = 0, all = 0, most = 0;
                foreach (var date in winds.Dates)
                    for (int k = 0; k < Cells; k++)
                    {
                        double w = Math.Cos(Latitude[k / Columns] * Math.PI / 180), v = scale * double.Hypot(field(date).East[k], field(date).North[k]);
                        (sum, all, most) = (sum + w * v, all + w, Math.Max(most, v));
                    }
                return (sum / all, most);
            }
            var low = Speed(d => d.SurfaceWind, AtmosphereWinds.SurfaceMs);
            var high = Speed(d => d.UpperWind, AtmosphereWinds.UpperMs);
            var (mean, drop, span) = Pattern(tiles);
            lines[n] = FormattableString.Invariant($"{name},{kind},{value},{mean:F2},{drop:F2},{span:F2},{storms.Length/(double)Years},{counts.Max()},{100.0*five/Math.Max(1,storms.Length):F1},{crossings},{travel:F1},{peak:F1},{low.Mean:F2},{low.Most:F1},{high.Mean:F1},{high.Most:F1},{over},{counts.Count(c => c > 110)},{counts.Count(c => c > 120)}");
        });
        using var file = new StreamWriter(path);
        file.WriteLine("world,change,value,tropical_c,drop_c,season_c,births_yr,most_yr,alive120,crossings,travel_ms,peak_ms,surface_mean,surface_max,upper_mean,upper_max,over100,years110,years120");
        foreach (string line in lines) file.WriteLine(line);
    }

    /// <summary>Mean, fall from 0 to 20° and seasonal range of the ocean within 25°, as in inputs.py.</summary>
    internal static (double Mean, double Drop, double Span) Pattern(AtmosphereTiles t)
    {
        double n = 0, x = 0, y = 0, xx = 0, xy = 0, s = 0;
        for (int i = 0; i < t.LatitudeDeg.Length; i++)
        {
            if (!t.IsOcean[i] || Math.Abs(t.LatitudeDeg[i]) > 25) continue;
            double a = Math.Pow(t.LatitudeDeg[i] / 20, 2), b = .5 * (t.WinterC[i] + t.SummerC[i]);
            (n, x, y, xx, xy, s) = (n + 1, x + a, y + b, xx + a * a, xy + a * b, s + t.SummerC[i] - t.WinterC[i]);
        }
        return (y / n, -(xy - x * y / n) / (xx - x * x / n), s / n);
    }

    internal static AtmosphereTiles Change(AtmosphereTiles t, string kind, double value, (double, double, double)[] points)
    {
        if (kind == "none") return t;
        if (kind == "corner")
        {
            var (mean, drop, season) = points[(int)value];
            t = Change(t, "season", season / Pattern(t).Span, points);
            t = Change(t, "drop", drop, points);
            return Change(t, "offset", mean - Pattern(t).Mean, points);
        }
        if (kind == "track")
            return t with { TrackNorth = [.. t.TrackNorth.Select(v => v * value)], TrackSouth = [.. t.TrackSouth.Select(v => v * value)] };
        if (kind == "height")
            return t with { ElevationM = [.. t.ElevationM.Select((z, i) => t.IsLand[i] ? z * value : z)] };
        double old = Pattern(t).Drop, centre = 0, count = 0;
        for (int i = 0; i < t.LatitudeDeg.Length; i++)
            if (t.IsOcean[i] && Math.Abs(t.LatitudeDeg[i]) <= 25)
                (centre, count) = (centre + Math.Pow(t.LatitudeDeg[i] / 20, 2), count + 1);
        centre /= count;
        double[] cold = new double[t.WinterC.Length], warm = new double[t.WinterC.Length];
        for (int i = 0; i < cold.Length; i++)
        {
            double lat = Math.Abs(t.LatitudeDeg[i]), mean = .5 * (t.WinterC[i] + t.SummerC[i]), half = .5 * (t.SummerC[i] - t.WinterC[i]);
            if (kind == "offset") mean += value;
            if (kind == "season") half *= value;
            // The same change of tropical slope as inputs.py, on the ocean and fading from 25 to 40°.
            if (kind == "drop" && t.IsOcean[i]) mean += (old - value) * (Math.Pow(lat / 20, 2) - centre) * (1 - Ramp(lat, 25, 40));
            (cold[i], warm[i]) = (mean - half, mean + half);
        }
        return t with { WinterC = cold, SummerC = warm };
    }
}
