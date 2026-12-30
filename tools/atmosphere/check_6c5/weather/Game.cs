// SPDX-License-Identifier: GPL-3.0-or-later
using System.Globalization;
using PlanetsmithLocalWeather;

/// <summary>
/// Compares the game's own belt change and outer wind fade with the saved exports of the trials that were scored. Those
/// exports need the code of commit 07799ab, before the game had either.
/// </summary>
internal static class Game
{
    internal static void Check(string output, AtmosphereTiles tiles, int seed, AtmosphereWinds winds, AtmosphereStorms storms)
    {
        const int yearHours = AtmosphereSystems.YearHours;
        // Field for field against the scored arm.
        double field = 0;
        var arm = new Dictionary<(int, double, double), double>();
        foreach (var a in File.ReadLines($"{output}/northward/fields.csv").Skip(1).Select(l => l.Split(',')))
        {
            var key = (int.Parse(a[0]), Number(a[1]), Number(a[2]));
            if (a[4] == "baseline") arm[key] = Number(a[6]);
            if (a[4] != "beltnorth95") continue;
            int n = Array.IndexOf(AtmosphereWinds.Days, key.Item1);
            int k = AtmosphereStormSea.CellAt(key.Item3, key.Item2);
            field = Math.Max(field, Math.Abs(winds.SouthEase[n][k] * AtmosphereWinds.SurfaceMs - (Number(a[6]) - arm[key])));
        }
        Console.WriteLine($"belt fields: {arm.Count} cells, largest gap {field:e1} m/s");

        storms.Through(79);
        var world = new AtmosphereWorld(winds, seed, storms);
        var plain = new AtmosphereSystems(winds, seed, WindRules.Current with { SouthEase = false });
        var sites = File.ReadLines($"{output}/ocean/coast-sites.csv").Select(l => l.Split(','))
            .ToDictionary(a => int.Parse(a[0]), a => a.Skip(1).Select(Number).ToArray());
        using var report = new StreamWriter($"{output}/game/sites.csv");
        report.WriteLine("tile,lat,first_year,storm12_before,storm12,gale_before,gale,typhoon_hours_before,typhoon_hours,fade_gap,everyday_changed,protected_changed,rain_changed");
        using var visits = new StreamWriter($"{output}/game/visits.csv");
        visits.WriteLine("tile,first_year,storm,first_before,first,last_before,last");
        using var r = new BinaryReader(File.OpenRead($"{output}/terrain.bin"));
        while (r.BaseStream.Position < r.BaseStream.Length)
        {
            int i = r.ReadInt32(), hills = r.ReadInt32(), count = r.ReadInt32();
            var near = new NearbyTile[count];
            for (int n = 0; n < count; n++)
            {
                int j = r.ReadInt32(), step = r.ReadInt32(), hill = r.ReadInt32();
                near[n] = new(tiles.LongitudeDeg[j], tiles.LatitudeDeg[j], tiles.ElevationM[j], hill,
                    !tiles.IsLand[j], tiles.WinterC[j], tiles.SummerC[j], step);
            }
            var p = sites[i];
            var place = new AtmospherePlace(tiles.LongitudeDeg[i], tiles.LatitudeDeg[i], tiles.ElevationM[i],
                tiles.WinterC[i], tiles.SummerC[i], p[0], p[1], p[2], p[3]);
            var local = new AtmosphereLocalWind(place, hills, near);
            double expected = world.Expected(place);
            foreach (var (folder, first, years) in new[] { ("taper", 0, 10), ("validation", 60, 20) })
            {
                // The saved full winds, faded as in the trial, storm by storm.
                var faded = new double[years * yearHours];
                foreach (var a in File.ReadLines($"{output}/{folder}/{i}-passes.csv").Skip(1).Select(l => l.Split(',')))
                    faded[int.Parse(a[0])] = Math.Max(faded[int.Parse(a[0])], WindTrial.Tapered(Number(a[1]), Number(a[2]), Number(a[3])));
                var old = File.ReadLines($"{output}/{folder}/{i}.csv").Skip(1).Select(l => l.Split(',')).ToArray();
                int before12 = 0, now12 = 0, beforeGale = 0, gale = 0, beforeIn = 0, nowIn = 0, everyday = 0, locked = 0, rain = 0;
                double gap = 0;
                var seen = new SortedDictionary<ulong, long[]>();
                for (int y = first; y < first + years; y++)
                {
                    var (_, storm) = AtmosphereStormSite.Year(storms.Through(y), place.LongitudeDeg, place.LatitudeDeg, y);
                    var site = AtmosphereWeather.Year(world.PreviewSystems(), place, y);
                    var bare = AtmosphereWeather.Year(plain, place, y);
                    var hours = world.Year(place, expected, y, local);
                    if (!site.RainMm.SequenceEqual(bare.RainMm) || !site.Sky.Cover.SequenceEqual(bare.Sky.Cover) || !site.PressureHpa.SequenceEqual(bare.PressureHpa)) rain++;
                    for (int h = 0; h < yearHours; h++)
                    {
                        int at = (y - first) * yearHours + h;
                        double was = Number(old[at][6]), day = h / 24d;
                        gap = Math.Max(gap, Math.Abs(storm[h] - faded[at]));
                        if (was >= 12) before12++;
                        if (storm[h] >= 12) now12++;
                        if (was >= 34 * .514444) beforeGale++;
                        if (storm[h] >= 34 * .514444) gale++;
                        beforeIn += int.Parse(old[at][9]);
                        if (hours[h].InTyphoon) nowIn++;
                        void See(ulong id, int side)
                        {
                            if (!seen.TryGetValue(id, out var v)) seen[id] = v = [-1, -1, -1, -1];
                            if (v[side] < 0) v[side] = at;
                            v[side + 2] = at;
                        }
                        if (old[at][10] != "") See(ulong.Parse(old[at][10]), 0);
                        if (hours[h].Passage is { } visit) See(visit.Id, 1);
                        if (Math.Abs(site.WindMs[h] - Number(old[at][3])) <= 1e-9) continue;
                        everyday++;
                        if (place.LatitudeDeg is > 2.5 or < -22.5 || day is <= 12.5 or >= 42.5) locked++;
                    }
                }
                foreach (var (id, v) in seen) visits.WriteLine($"{i},{first},{id},{v[0]},{v[1]},{v[2]},{v[3]}");
                report.WriteLine(FormattableString.Invariant($"{i},{place.LatitudeDeg:F2},{first},{before12},{now12},{beforeGale},{gale},{beforeIn},{nowIn},{gap:e1},{everyday},{locked},{rain}"));
            }
            if (i != 572593) continue;
            // Darwin's hourly wind against the scored arm. The trial left hours without a direction alone.
            double same = 0, calmGap = 0;
            int calm = 0;
            string[] head = File.ReadLines($"{output}/northward/darwin.csv").First().Split(',');
            int column = Array.IndexOf(head, "beltnorth95");
            var saved = File.ReadLines($"{output}/northward/darwin.csv").Skip(1).Select(l => l.Split(',')).ToArray();
            for (int y = 0; y < saved.Length / yearHours; y++)
            {
                var site = AtmosphereWeather.Year(world.PreviewSystems(), place, y);
                var hours = world.Year(place, expected, y, local);
                for (int h = 0; h < yearHours; h++)
                {
                    var a = saved[y * yearHours + h];
                    double apart = Math.Abs(local.At(site.FirstHour + h, site.WindMs[h], site.WindFrom[h], hours[h].Cover, site.UsualC[h]).Ms - Number(a[column]));
                    if (a[1] == "1") (calm, calmGap) = (calm + 1, Math.Max(calmGap, apart));
                    else same = Math.Max(same, apart);
                }
            }
            Console.WriteLine($"Darwin: {saved.Length} hours, largest gap {same:e1} m/s; {calm} hours without direction, largest gap {calmGap:F3} m/s");
        }
    }

    private static double Number(string text) => double.Parse(text, CultureInfo.InvariantCulture);
}
