// SPDX-License-Identifier: GPL-3.0-or-later
using PlanetsmithLocalWeather;
using static PlanetsmithLocalWeather.AtmosphereGrid;

// Push land height, land temperature and rain at real 11-dev sites and look at the hourly weather. Offline only.
internal static class SiteStress
{
    private const int Years = 4;

    private static double Lapse(double z) => Math.Min(LapseMostC, Math.Max(0, z - LapseBaseM) * LapsePerM);

    internal static void Run(string output, AtmosphereTiles own, int seed, string part)
    {
        // tile,rain,damp,inland,monsoon,hill,steps:tile:hill;...
        var rows = File.ReadLines($"{output}/planets/11-dev-sites.csv").Skip(1).Where((_, n) => n % 3 == 0).Select(l => l.Split(',')).ToArray();
        AtmosphereTiles Land(Func<int, (double Z, double Cold, double Warm)> f)
        {
            double[] z = [.. own.ElevationM], cold = [.. own.WinterC], warm = [.. own.SummerC];
            for (int i = 0; i < z.Length; i++)
                if (own.IsLand[i]) (z[i], cold[i], warm[i]) = f(i);
            return own with { ElevationM = z, WinterC = cold, SummerC = warm };
        }
        AtmosphereTiles Height(double k, bool cools) => Land(i =>
        {
            double z = own.ElevationM[i], high = z > 0 ? z * k : z, less = cools ? Lapse(high) - Lapse(z) : 0;
            return (high, own.WinterC[i] - less, own.SummerC[i] - less);
        });
        AtmosphereTiles Heat(double add, double swing) => Land(i =>
        {
            double mean = .5 * (own.WinterC[i] + own.SummerC[i]) + add, half = Math.Min(40, .5 * (own.SummerC[i] - own.WinterC[i]) * swing);
            return (own.ElevationM[i], mean - half, mean + half);
        });
        var cases = new List<(string Name, AtmosphereTiles Tiles, double Rain)> { ("own", own, 1) };
        foreach (double k in new[] { 1.25, 1.5, 2, 3 }) cases.Add(($"height x{k}", Height(k, true), 1));
        foreach (double k in new[] { 1.5, 3 }) cases.Add(($"height x{k} not cooled", Height(k, false), 1));
        foreach (double d in new[] { -40, -20, 20, 40 }) cases.Add(($"land {d:+0;-0} C", Heat(d, 1), 1));
        foreach (double k in new[] { 0, 2, 4 }) cases.Add(($"land season x{k}", Heat(0, k), 1));
        foreach (double k in new[] { 0, .25, 1.75, 3.5, 7 }) cases.Add(($"rain x{k}", own, k));
        bool planet = part != "land";
        if (planet)
        {
            // Planetsmith's temperature setting moves the equator 7 °C and the poles 10 °C a step. The slider moves all tiles.
            AtmosphereTiles Whole(double equator, double pole, double scale = 1)
            {
                double Add(int i) => equator + (pole - equator) * Math.Abs(own.LatitudeDeg[i]) / 90;
                double[] Move(double sign) => [.. own.WinterC.Select((w, i) =>
                {
                    double mean = .5 * (w + own.SummerC[i]) + Add(i), half = Math.Min(40, .5 * (own.SummerC[i] - w) * scale);
                    return mean + sign * half;
                })];
                return own with { WinterC = Move(-1), SummerC = Move(1) };
            }
            cases = [("own", own, 1)];
            foreach (double d in new[] { -30, -20, -15, -10, -5, 10, 20, 30 }) cases.Add(($"planet {d:+0;-0} C", Whole(d, d), 1));
            foreach (int n in new[] { -3, -2, -1, 1, 2, 3 }) cases.Add(($"setting {n:+0;-0}", Whole(7 * n, 10 * n), 1));
            cases.Add(("tilt or season x2", Whole(0, 0, 2), 1));
            cases.Add(("tilt or season x4", Whole(0, 0, 4), 1));
            foreach (double k in new[] { 1.5, 2, 2.5 }) cases.Add(($"height x{k}", Height(k, true), 1));
            foreach (double k in new[] { 2, 2.5 }) cases.Add(($"rain x{k}", own, k));
        }
        if (part == "cooling")
        {
            // Planetsmith's elevation cooling slider, from none to double.
            AtmosphereTiles Cooling(double k) => Land(i =>
            {
                double less = Math.Min(LapseMostC, Math.Max(0, own.ElevationM[i] - LapseBaseM) * LapsePerM * k) - Lapse(own.ElevationM[i]);
                return (own.ElevationM[i], own.WinterC[i] - less, own.SummerC[i] - less);
            });
            cases = [("own", own, 1), .. new[] { 0, .5, 1.5, 2 }.Select(k => ($"elevation cooling x{k}", Cooling(k), 1d)),
                ("land -10 C", Heat(-10, 1), 1), ("land +10 C", Heat(10, 1), 1)];
        }
        if (part == "eased")
        {
            // Cold planets whose rain timing reads a milder one, and tall ones with eased heights.
            string[] cold = ["own", "planet -10 C", "planet -15 C", "planet -20 C", "planet -30 C", "setting -1", "setting -2", "setting -3"];
            var kept = cases.Where(c => cold.Contains(c.Name)).ToList();
            foreach (double k in new[] { 1.5, 2, 3 })
            {
                var t = Height(k, true);
                kept.Add(($"height x{k}", t with { ElevationM = [.. t.ElevationM.Select((z, i) => t.IsLand[i] ? Checker.Above(z, 8000, 2000) : z)] }, 1));
            }
            cases = kept;
        }
        var lines = new string[cases.Count];
        Parallel.For(0, cases.Count, new ParallelOptions { MaxDegreeOfParallelism = 8 }, c =>
        {
            var (name, tiles, wetter) = cases[c];
            var winds = new AtmosphereWinds(Build(tiles));
            var catalogue = new AtmosphereStorms(winds, tiles, seed);
            // Typhoons keep the planet's own values. A uniform shift hardly changes the winds, so one shifted copy stands in for the rain rules.
            double sea = Stress.Pattern(tiles).Mean, shift = part == "eased" ? Checker.Below(sea, 18, 2) - sea : 0;
            var world = new AtmosphereWorld(shift == 0 ? winds : new AtmosphereWinds(Build(Stress.Change(tiles, "offset", shift, []))), seed, catalogue);
            double grid = 0;
            foreach (var d in winds.Dates)
                for (int k = 0; k < Cells; k++) grid = Math.Max(grid, AtmosphereWinds.SurfaceMs * double.Hypot(d.SurfaceWind.East[k], d.SurfaceWind.North[k]));
            var speeds = new List<float>();
            List<double> wet = [], heavy = [], share = [];
            double most = 0, low = 999, high = -999, swing = 0, local = 0, wettest = 0;
            int wrong = 0, snow = 0, starved = 0, burst = 0;
            using var detail = part == "planet" && name is ("own" or "planet -15 C" or "planet -30 C" or "setting -3") ? new StreamWriter($"{output}/easing/detail {name}.csv") : null;
            foreach (var a in rows)
            {
                int i = int.Parse(a[0]);
                double rain = double.Parse(a[1]) * wetter, damp = Math.Min(3, double.Parse(a[2]) * wetter);
                var place = new AtmospherePlace(tiles.LongitudeDeg[i], tiles.LatitudeDeg[i], tiles.ElevationM[i], tiles.WinterC[i] + shift, tiles.SummerC[i] + shift,
                    rain, damp, double.Parse(a[3]), double.Parse(a[4]));
                var near = a[6].Split(';').Select(x => x.Split(':').Select(int.Parse).ToArray()).Select(x => new NearbyTile(
                    tiles.LongitudeDeg[x[1]], tiles.LatitudeDeg[x[1]], tiles.ElevationM[x[1]], x[2], !tiles.IsLand[x[1]], tiles.WinterC[x[1]], tiles.SummerC[x[1]], x[0])).ToArray();
                var ground = new AtmosphereLocalWind(place, int.Parse(a[5]), near);
                double expected = world.Expected(place), total = 0, due = 0, top = 0;
                int rains = 0, pours = 0;
                for (int y = 0; y < Years; y++)
                {
                    var hours = world.Year(place, expected, y, ground);
                    due += rain * AtmosphereWeather.YearFactor(seed, place, y);
                    for (int h = 0; h < hours.Length; h++)
                    {
                        var m = hours[h];
                        double warm = .5 + .5 * Math.Cos(2 * Math.PI * (h / 24.0 - 20) / 60) * Math.Sign(place.LatitudeDeg);
                        double t = place.WinterC * (1 - warm) + place.SummerC * warm + m.AnomalyC - shift;
                        if (!double.IsFinite(t + m.Mm + m.LocalMs + m.WindMs)) throw new InvalidDataException(name);
                        (total, most, top) = (total + m.Mm, Math.Max(most, m.Mm), Math.Max(top, m.Mm));
                        (low, high, swing) = (Math.Min(low, t), Math.Max(high, t), Math.Max(swing, Math.Abs(m.AnomalyC)));
                        if (m.Mm > 0) rains++;
                        if (m.Mm >= 8) pours++;
                        if (shift == 0 ? m.Falling == FallingKind.Snow : m.Mm > 0 && t <= 1) { snow++; if (t > 1.01) wrong++; }
                        if (!m.InTyphoon) { speeds.Add(m.LocalMs); local = Math.Max(local, m.LocalMs); }
                    }
                }
                double all = Years * (double)AtmosphereSystems.YearHours;
                wet.Add(100 * rains / all); heavy.Add(100 * pours / all);
                wettest = Math.Max(wettest, rain);
                if (due > 0) share.Add(total / due);
                detail?.WriteLine($"{place.LatitudeDeg:F1},{place.ElevationM:F0},{place.WinterC:F1},{place.SummerC:F1},{rain:F0},{damp:F2},{place.Inland:F2},{place.Monsoon:F2},{total / Math.Max(due, 1):F3},{top:F1},{100 * rains / (Years * (double)AtmosphereSystems.YearHours):F2}");
                if (due > 0 && total < .5 * due) starved++;
                if (top >= 60) burst++;
            }
            speeds.Sort(); wet.Sort(); heavy.Sort(); share.Sort();
            lines[c] = FormattableString.Invariant($"{name},{grid:F1},{speeds.Average():F2},{speeds[(int)(.95*speeds.Count)]:F2},{local:F1},{low:F1},{high:F1},{swing:F1},{100.0*snow/(rows.Length*Years*AtmosphereSystems.YearHours):F2},{wrong},{wettest:F0},{(share.Count > 0 ? share[0] : 0):F3},{(share.Count > 0 ? share[^1] : 0):F3},{wet[wet.Count/2]:F1},{wet[^1]:F1},{heavy[heavy.Count/2]:F2},{heavy[^1]:F1},{most:F1},{starved},{burst},{sea:F2},{shift:F2}");
        });
        Directory.CreateDirectory($"{output}/easing");
        using var f = new StreamWriter($"{output}/easing/sites-{part}.csv");
        f.WriteLine("case,grid_max_ms,local_mean,local_p95,local_max,coldest_c,hottest_c,largest_change_c,snow_pct,snow_when_warm,wettest_mm,least_rain_share,most_rain_share,wet_pct_median,wet_pct_max,heavy_pct_median,heavy_pct_max,most_mm_h,sites_half_rain,sites_60_mm_h,sea_mean_c,timing_shift_c");
        foreach (string line in lines) f.WriteLine(line);
    }
}
