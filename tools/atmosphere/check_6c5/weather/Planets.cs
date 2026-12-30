// SPDX-License-Identifier: GPL-3.0-or-later
using PlanetsmithLocalWeather;

// Run saved Planetsmith worlds with the settings chosen on Earth. Offline only.
internal static class Planets
{
    private const int Years = 80, SiteYears = 10, Hours = SiteYears * AtmosphereSystems.YearHours;
    private const string Belt = "beltnorth95";

    internal static void Run(string output, AtmosphereTiles earth, int earthSeed,
        Func<string, (AtmosphereTiles Own, AtmosphereTiles Season, int Seed)> load)
    {
        string dir = output + "/planets";
        string[] variants = ["11-dev-earth30", "11-dev-earth40", "parity-beta-earth30", "parity-beta-earth40", "parity-beta-earth40-warm4"];
        var jobs = new List<Action> { () => One("earth", earth, earthSeed, true) };
        foreach (string name in new[] { "11-dev", "parity-beta" })
        {
            jobs.Add(() => { var w = load(name); One(name, w.Own, w.Seed, true); });
            jobs.Add(() => { var w = load(name); One(name + "-season", w.Season, w.Seed, false); });
        }
        foreach (string name in variants)
            jobs.Add(() => { var w = load(name); One(name, w.Own, w.Seed, false); });
        Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = 4 }, job => job());

        void One(string name, AtmosphereTiles tiles, int seed, bool sites)
        {
            var winds = new AtmosphereWinds(AtmosphereGrid.Build(tiles));
            var catalogue = new AtmosphereStorms(winds, tiles, seed);
            var storms = catalogue.Through(Years - 1);
            using (var f = new StreamWriter($"{dir}/{name}-tracks.csv"))
            {
                f.WriteLine("id,tick,lon,lat,wind_ms,land,travel");
                foreach (var s in storms)
                    foreach (var fix in s.Path.Take(s.Shown))
                    {
                        if (!double.IsFinite(fix.Longitude + fix.Latitude + fix.WindMs + fix.East + fix.North + fix.Damp + fix.SizeDeg + fix.Land))
                            throw new InvalidDataException($"{name} {s.Id}");
                        f.WriteLine($"{s.Id},{fix.Tick},{fix.Longitude:F5},{fix.Latitude:F5},{fix.WindMs:F4},{fix.Land},{double.Hypot(fix.East, fix.North)}");
                    }
            }
            Console.WriteLine($"{name} tracks");
            if (sites) Sites(dir, name, tiles, seed, winds, catalogue, storms);
        }
    }

    private static void Sites(string dir, string name, AtmosphereTiles tiles, int seed, AtmosphereWinds winds,
        AtmosphereStorms catalogue, AtmosphereStorm[] storms)
    {
        Directory.CreateDirectory($"{dir}/{name}");
        var belt = new TropicalTrial($"{dir}/{name}", winds, true);
        var world = new AtmosphereWorld(winds, seed, catalogue);
        // tile,rain,damp,inland,monsoon,hill,steps:tile:hill;... The last fields are empty where a planet has no saved hills.
        var rows = File.ReadLines($"{dir}/{name}-sites.csv").Skip(1).Select(l => l.Split(',')).ToArray();
        var lines = new string[rows.Length];
        Parallel.For(0, rows.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, () => world.PreviewSystems(), (n, _, systems) =>
        {
            string[] a = rows[n];
            int i = int.Parse(a[0]);
            bool full = a[1] != "";
            double Value(int k, double other) => full ? double.Parse(a[k]) : other;
            AtmospherePlace Place(double rain, double damp, double inland, double monsoon) => new(tiles.LongitudeDeg[i],
                tiles.LatitudeDeg[i], tiles.ElevationM[i], tiles.WinterC[i], tiles.SummerC[i], rain, damp, inland, monsoon);
            var place = Place(Value(1, 800), Value(2, .8), Value(3, .5), Value(4, 0));
            AtmosphereLocalWind? local = null;
            if (full)
            {
                var near = a[6].Split(';').Select(x => x.Split(':').Select(int.Parse).ToArray()).Select(x => new NearbyTile(
                    tiles.LongitudeDeg[x[1]], tiles.LatitudeDeg[x[1]], tiles.ElevationM[x[1]], x[2], !tiles.IsLand[x[1]],
                    tiles.WinterC[x[1]], tiles.SummerC[x[1]], x[0])).ToArray();
                local = new(place, int.Parse(a[5]), near);
            }
            double[] plain = new double[Hours], fade = new double[Hours];
            foreach (var (h, km, wind, peak) in WindTrial.Each(storms, place.LongitudeDeg, place.LatitudeDeg, Hours, 0))
                (plain[h], fade[h]) = (Math.Max(plain[h], wind), Math.Max(fade[h], WindTrial.Tapered(km, wind, peak)));
            var vector = belt.At(Belt, place.LongitudeDeg, place.LatitudeDeg);
            double[] before = new double[Hours], after = new double[Hours], ground = new double[Hours];
            for (int y = 0; y < SiteYears; y++)
            {
                var site = AtmosphereWeather.Year(systems, place, y);
                if (n < 5 && y == 0)
                {
                    var other = AtmosphereWeather.Year(systems, Place(2500, 1.5, .1, .9), y);
                    if (!site.WindMs.SequenceEqual(other.WindMs)) throw new InvalidDataException("Regional wind depends on rain fields");
                }
                for (int h = 0; h < site.Count; h++)
                {
                    long t = site.FirstHour + h;
                    var (ms, from) = TropicalTrial.Adjust(t, site.WindMs[h], site.WindFrom[h], vector);
                    before[t] = Math.Max(site.WindMs[h], plain[t]);
                    after[t] = Math.Max(ms, fade[t]);
                    if (local != null)
                        ground[t] = Math.Max(local.At(t, ms, from, site.Sky.Cover[h], site.UsualC[h]).Ms, fade[t]);
                }
            }
            string Score(double[] v)
            {
                var sorted = v.Order().ToArray();
                return $"{v.Average()},{100.0*v.Count(x => x < 3)/Hours},{sorted[(int)(.95*Hours)]},{sorted[^1]}";
            }
            lines[n] = $"{i},{place.LatitudeDeg},{place.LongitudeDeg},{a[5]},{Score(before)},{Score(after)}," +
                $"{fade.Count(x => x >= 17.5)},{fade.Count(x => x > 0)},{(full ? Score(ground) : ",,,")}";
            return systems;
        }, _ => { });
        using var f = new StreamWriter($"{dir}/{name}-winds.csv");
        f.WriteLine("tile,lat,lon,hill," + string.Join(",", new[] { "before", "after" }.Select(k => $"{k}_mean,{k}_calm,{k}_p95,{k}_max")) +
            ",gale_hours,storm_hours,local_mean,local_calm,local_p95,local_max");
        foreach (string line in lines) f.WriteLine(line);
        if (name == "earth")
        {
            // Compare against the validated Python fade at Darwin.
            var fade = new double[Hours];
            foreach (var (h, km, wind, peak) in WindTrial.Each(storms, tiles.LongitudeDeg[572593], tiles.LatitudeDeg[572593], Hours, 0))
                fade[h] = Math.Max(fade[h], WindTrial.Tapered(km, wind, peak));
            File.WriteAllLines($"{dir}/earth-darwin.csv", fade.Select(x => $"{x:R}"));
        }
        Console.WriteLine($"{name} sites");
    }
}
