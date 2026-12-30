// SPDX-License-Identifier: GPL-3.0-or-later
// Compares the C# weather with the Python reference from tools/atmosphere/export_4a.py. Run from the repository root.

using System.Diagnostics;
using System.Text;
using PlanetsmithLocalWeather;

const string folder = ".local/atmosphere/4a";
bool failed = false;

static Dictionary<string, double[]> Load(string path)
{
    var result = new Dictionary<string, double[]>();
    using var file = new BinaryReader(File.OpenRead(path));
    while (file.BaseStream.Position < file.BaseStream.Length)
    {
        string name = Encoding.ASCII.GetString(file.ReadBytes(file.ReadInt32()));
        var values = new double[file.ReadInt32()];
        Buffer.BlockCopy(file.ReadBytes(8 * values.Length), 0, values, 0, 8 * values.Length);
        result[name] = values;
    }
    return result;
}

void Compare(string where, double[] expected, double[] actual, double limit)
{
    if (expected.Length != actual.Length)
        throw new InvalidDataException($"{where}: {expected.Length} values against {actual.Length}.");
    double worst = 0;
    int at = 0;
    for (int i = 0; i < expected.Length; i++)
    {
        double gap = Math.Abs(expected[i] - actual[i]);
        if (!(gap <= worst))
            (worst, at) = (gap, i);
    }
    bool ok = worst <= limit;
    failed |= !ok;
    Console.WriteLine($"{(ok ? "ok  " : "MISS")} {where,-34} worst {worst:e2} limit {limit:e0}" +
        (ok ? "" : $" at {at}: {expected[at]} against {actual[at]}"));
}

void Draws()
{
    var expected = Load($"{folder}/random.bin");
    int[] sizes = [8, 8, 16];
    for (int i = 0; i < sizes.Length; i++)
    {
        byte[] seed = AtmosphereRandom.Hash($"-1401110502|{i}|parity", sizes[i]);
        if (i > 0)
            Array.Reverse(seed);
        var random = new AtmosphereRandom(seed);
        Compare($"random.uniform.{i}", expected[$"uniform.{i}"], expected[$"uniform.{i}"].Select(_ => random.Uniform()).ToArray(), 0);
        Compare($"random.normal.{i}", expected[$"normal.{i}"], expected[$"normal.{i}"].Select(_ => random.Normal()).ToArray(), 1e-14);
        Compare($"random.after.{i}", expected[$"after.{i}"], expected[$"after.{i}"].Select(_ => random.Uniform()).ToArray(), 0);
    }
}

static AtmosphereGrid Given(Dictionary<string, double[]> x) => new()
{
    Land = x["grid.land_frac"], Ocean = x["grid.ocean_frac"], LandElevationM = x["grid.land_elev_m"],
    RoughnessM = x["grid.elev_std_m"], LandWinterC = x["grid.t_sl_land_winter"], LandSummerC = x["grid.t_sl_land_summer"],
    WaterWinterC = x["grid.t_sl_water_winter"], WaterSummerC = x["grid.t_sl_water_summer"], BeltLatitude = x["grid.belt_lat_grid"],
};

void Winds(string world)
{
    var x = Load($"{folder}/{world}.bin");
    AtmosphereGrid given = Given(x), grid = given;
    if (x.TryGetValue("tile.lon_deg", out double[]? lon))
    {
        var tiles = new AtmosphereTiles(lon, x["tile.lat_deg"], x["tile.is_land"].Select(v => v > 0).ToArray(),
            x["tile.is_ocean"].Select(v => v > 0).ToArray(), x["tile.elevation_m"], x["tile.winter_temp_c"],
            x["tile.summer_temp_c"], x["track.north"], x["track.south"]);
        grid = AtmosphereGrid.Build(tiles);
        foreach (var (name, a, b) in new[]
        {
            ("land", given.Land, grid.Land), ("ocean", given.Ocean, grid.Ocean), ("height", given.LandElevationM, grid.LandElevationM),
            ("rough", given.RoughnessM, grid.RoughnessM), ("land winter", given.LandWinterC, grid.LandWinterC),
            ("land summer", given.LandSummerC, grid.LandSummerC), ("water winter", given.WaterWinterC, grid.WaterWinterC),
            ("water summer", given.WaterSummerC, grid.WaterSummerC), ("belt", given.BeltLatitude, grid.BeltLatitude),
        })
            Compare($"{world}.grid.{name}", a, b, 1e-6);
        Time($"{world} grid from {lon.Length} tiles", () => AtmosphereGrid.Build(tiles));
    }
    var winds = new AtmosphereWinds(grid, WindRules.Frozen.LevelSea);
    double[] All(Func<WindDate, double[]> part) => winds.Dates.SelectMany(part).ToArray();
    double[] Four(double[] part) => Enumerable.Repeat(part, 4).SelectMany(p => p).ToArray();
    foreach (var (name, actual, limit) in new[]
    {
        ("p_sfc", All(d => d.Surface), 1e-6), ("p_low", All(d => d.Lower), 1e-6), ("p_upp", All(d => d.Upper), 1e-6),
        ("t_sl", All(d => d.TemperatureC), 1e-3), ("u_sfc", All(d => d.SurfaceWind.East), 1e-6),
        ("v_sfc", All(d => d.SurfaceWind.North), 1e-6), ("u_low", All(d => d.LowerWind.East), 1e-6),
        ("v_low", All(d => d.LowerWind.North), 1e-6), ("u_upp", All(d => d.UpperWind.East), 1e-6),
        ("v_upp", All(d => d.UpperWind.North), 1e-6), ("r_sfc", Four(winds.SurfaceDrag), 1e-6),
        ("r_low", Four(winds.LowerDrag), 1e-6), ("r_upp", Four(winds.UpperDrag), 1e-6),
        ("seas", winds.SeaC.SelectMany(s => s).ToArray(), 1e-3),
    })
        Compare($"{world}.{name}", x[$"out.{name}"], actual, limit);
    var again = new AtmosphereWinds(grid, WindRules.Frozen.LevelSea);
    Compare($"{world}.repeat", winds.SeaC[1], again.SeaC[1], 0);
    Compare($"{world}.repeat wind", winds.Dates[2].SurfaceWind.East, again.Dates[2].SurfaceWind.East, 0);
    Time($"{world} winds", () => new AtmosphereWinds(grid, WindRules.Frozen.LevelSea));
}

// No reference exists for a world without sea or without land. It must still give usable numbers.
void Plain(bool land)
{
    double[] All(Func<int, int, double> value) => AtmosphereGrid.Field(value);
    double Warm(int i) => 30 * AtmosphereGrid.Cos[i] - 5;
    var winds = new AtmosphereWinds(new()
    {
        Land = All((_, _) => land ? 1 : 0), Ocean = All((_, _) => land ? 0 : 1), LandElevationM = All((_, _) => land ? 1500 : 0),
        RoughnessM = new double[AtmosphereGrid.Cells], LandWinterC = All((i, _) => Warm(i) - 10), LandSummerC = All((i, _) => Warm(i) + 10),
        WaterWinterC = All((i, _) => Warm(i) - 3), WaterSummerC = All((i, _) => Warm(i) + 3),
        BeltLatitude = All((i, _) => AtmosphereGrid.Latitude[i]),
    });
    bool ok = winds.SeaC.SelectMany(s => s).Concat(winds.Dates.SelectMany(d => d.SurfaceWind.East.Concat(d.UpperWind.East))).All(double.IsFinite);
    failed |= !ok;
    Console.WriteLine($"{(ok ? "ok  " : "MISS")} {(land ? "all land" : "all sea")}");
}

void Shares(string where, int same, int all, double needed)
{
    bool ok = same >= needed * all;
    failed |= !ok;
    Console.WriteLine($"{(ok ? "ok  " : "MISS")} {where,-34} same {same} of {all}");
}

static double[] Filled(IEnumerable<double> values) => values.Select(v => double.IsNaN(v) ? -999 : v).ToArray();
static double Around(double a, double b) => double.IsNaN(a) || double.IsNaN(b) ? (double.IsNaN(a) == double.IsNaN(b) ? 0 : 999) : Math.Abs(Math.IEEERemainder(a - b, 360));

bool Same(SiteWeather a, SiteWeather b) => a.RainMm.SequenceEqual(b.RainMm) && a.ChangeC.SequenceEqual(b.ChangeC) &&
    a.WindMs.SequenceEqual(b.WindMs) && a.Falling.SequenceEqual(b.Falling) && a.Sky.Sign.SequenceEqual(b.Sky.Sign) && a.Sky.Shade.SequenceEqual(b.Sky.Shade);

void Everyday(string world)
{
    const int hours = 4320, year = 1440;
    var winds = new AtmosphereWinds(Given(Load($"{folder}/{world}.bin")), WindRules.Frozen.LevelSea);
    var x = Load($"{folder}/systems-{world}.bin");
    int seed = (int)x["seed"][0];
    var systems = new AtmosphereSystems(winds, seed, WindRules.Frozen);
    List<MovingSystem> all = systems.Between(0, hours);
    Compare($"{world}.systems", x["system.index"], all.SelectMany(s => new double[] { s.Slot, s.Cell, s.IsLow ? 1 : 0 }).ToArray(), 0);
    Compare($"{world}.births", x["system.birth"], all.SelectMany(s => new[] { s.BirthHour, s.LifeHours, s.RadiusDeg, s.PeakHpa, s.FrontStrength }).ToArray(), 1e-6);
    double[][] track = [.. all.SelectMany(s => new[] { 0, s.Hours.Length / 2, s.Hours.Length - 1 }.Select(k => s.Hours[k]))
        .Select(h => new[] { h.Centre.Longitude, h.Centre.Latitude, h.East, h.North, h.Strength, h.ContrastC })];
    double[][] expected = [.. x["system.track"].Chunk(6)];
    Compare($"{world}.track longitude", new double[track.Length], track.Zip(expected, (a, b) => Around(a[0], b[0])).ToArray(), 1e-3);
    foreach (var (name, k, limit) in new[] { ("latitude", 1, 1e-3), ("east", 2, 1e-6), ("north", 3, 1e-6), ("strength", 4, 1e-6), ("contrast", 5, 1e-3) })
        Compare($"{world}.track {name}", expected.Select(t => t[k]).ToArray(), track.Select(t => t[k]).ToArray(), limit);

    AtmospherePlace last = default;
    foreach (string path in Directory.GetFiles(folder, $"site-{world}-*.bin").Order(StringComparer.Ordinal))
    {
        string name = Path.GetFileNameWithoutExtension(path)[5..];
        if (world == "11-dev" && name.StartsWith("11-dev-earth"))
            continue;
        var r = Load(path);
        double[] p = r["place"];
        var place = last = new(p[0], p[1], p[2], p[3], p[4], p[5], p[6], p[7], p[8]);
        SiteWeather w = AtmosphereWeather.Calculate(systems, place, 0, hours, 0, hours, WeatherCorrections.None);
        List<Passing> passings = AtmosphereWeather.Passings(all, place, -192, hours + 192);
        Compare($"{name} fronts", Filled(r["front"]), Filled(passings.SelectMany(f => new[] { f.Hour, f.WarmFront ?? double.NaN,
            f.ColdFront ?? double.NaN, f.AirChangeC, f.ApproachHour, f.ClearingHour })), 1e-2);
        Compare($"{name} rain", r["hour.mm"], w.RainMm, 1e-2);
        Compare($"{name} usual", r["hour.baseline_c"], w.UsualC, 1e-2);
        Compare($"{name} temperature", r["hour.temperature_c"], w.UsualC.Zip(w.ChangeC, (a, b) => a + b).ToArray(), 1e-2);
        Compare($"{name} wind", r["hour.wind_ms"], w.WindMs, 1e-6);
        Compare($"{name} wind from", new double[hours], r["hour.wind_from"].Zip(w.WindFrom, Around).ToArray(), 1e-3);
        Compare($"{name} pressure", r["hour.pressure"], w.PressureHpa, 1e-6);
        Compare($"{name} moisture", r["hour.moisture"], w.Moisture, 1e-6);
        Compare($"{name} lift", r["hour.combined_lift"], w.Lift, 1e-6);
        SiteSky s = w.Sky;
        foreach (var (key, values) in new[] { ("low", s.Low), ("mid", s.Middle), ("high", s.High), ("seen_mid", s.SeenMiddle),
            ("seen_high", s.SeenHigh), ("cover", s.Cover), ("dark", s.Dark), ("heaped", s.Heaped), ("depth", s.Depth), ("mist", s.Mist),
            ("sun", s.Sun), ("shade", s.Shade) })
            Compare($"{name} {key}", r[$"hour.{key}"], values, 1e-6);
        Shares($"{name} rain or snow", r["hour.phase"].Where((v, i) => (int)v == (int)w.Falling[i]).Count(), hours, .999);
        Shares($"{name} sky sign", r["hour.sign"].Where((v, i) => (int)v == (int)s.Sign[i]).Count(), hours, .999);

        // One year at a time, as the game asks, against the three-year answer.
        SiteWeather[] years = [.. Enumerable.Range(0, 3).Select(y => AtmosphereWeather.Year(systems, place, y, WeatherCorrections.None))];
        double[] whole = w.UsualC.Zip(w.ChangeC, (a, b) => a + b).ToArray();
        double[] joined = years.SelectMany(y => y.UsualC.Zip(y.ChangeC, (a, b) => a + b)).ToArray();
        for (int y = 0; y < 3; y++)
        {
            double sum = w.RainMm.Skip(year * y).Take(year).Sum();
            Compare($"{name} year {y} total share", [1], [sum > 0 ? years[y].RainMm.Sum() / sum : 1], .01);
            Compare($"{name} year {y} alone C", whole[(year * y)..(year * y + year)], joined[(year * y)..(year * y + year)], .1);
        }
        // Not a mark: the same years inside a five-year window, whose ends are a full year away.
        SiteWeather wide = AtmosphereWeather.Calculate(systems, place, -year, 5 * year, year, hours, WeatherCorrections.None);
        double[] far = wide.UsualC.Zip(wide.ChangeC, (a, b) => a + b).ToArray();
        for (int y = 0; y < 3; y++)
            Console.WriteLine($"note-wide {name} year {y} {far.Zip(joined, (a, b) => Math.Abs(a - b)).Skip(year * y).Take(year).Max():f4} three-year {far.Zip(whole, (a, b) => Math.Abs(a - b)).Skip(year * y).Take(year).Max():f4}");
        double[] Steps(double[] t) => [t[year] - t[year - 1], t[2 * year] - t[2 * year - 1]];
        Compare($"{name} new year step", Steps(whole), Steps(joined), .1);
        Console.WriteLine($"note {name} hourly rain, one year against three: worst {years.SelectMany(y => y.RainMm).Zip(w.RainMm, (a, b) => Math.Abs(a - b)).Max():f3} mm");
    }

    // The same answer in reverse, from two threads, after clearing and after a rebuild.
    SiteWeather[] forward = [.. Enumerable.Range(0, 3).Select(y => AtmosphereWeather.Year(systems, last, y))];
    var fresh = new AtmosphereSystems(new AtmosphereWinds(Given(Load($"{folder}/{world}.bin")), WindRules.Frozen.LevelSea), seed, WindRules.Frozen);
    Shares($"{world} reverse, rebuilt", new[] { 2, 1, 0 }.Count(y => Same(forward[y], AtmosphereWeather.Year(fresh, last, y))), 3, 1);
    for (int y = -1; y < 4; y++)
        systems.Forget(y);
    var both = new SiteWeather[6];
    Parallel.For(0, 6, new ParallelOptions { MaxDegreeOfParallelism = 2 }, i => both[i] = AtmosphereWeather.Year(systems, last, i % 3));
    Shares($"{world} two threads, cleared", both.Where((b, i) => Same(b, forward[i % 3])).Count(), 6, 1);

    long before = GC.GetTotalMemory(true);
    var timed = new AtmosphereSystems(winds, seed, WindRules.Frozen);
    long start = Stopwatch.GetTimestamp();
    Parallel.For(0, 40, new ParallelOptions { MaxDegreeOfParallelism = 4 }, y => timed.BornIn(y));
    Console.WriteLine($"time {world} highs and lows for 40 years, 4 threads {Stopwatch.GetElapsedTime(start).TotalMilliseconds:f0} ms, keeps {(GC.GetTotalMemory(true) - before) / 1048576.0:f1} MiB");
    GC.KeepAlive(timed);
    Time($"{world} highs and lows, 1 year", () => new AtmosphereSystems(winds, seed, WindRules.Frozen).BornIn(5));
    Time($"{world} one place, one year", () => AtmosphereWeather.Year(systems, last, 1));
}

// The small corrections of 4A-4, one at a time and together, against the exact version. Three years at 52 places.
void Corrected(WeatherCorrections[] arms)
{
    const int hours = 4320, year = 1440;
    string[] deserts = ["Phoenix", "Alice Springs", "Riyadh", "Karachi"];
    var places = new List<(string World, string Name, bool Slope, AtmospherePlace Place)>();
    var worlds = new Dictionary<string, AtmosphereSystems>();
    foreach (string world in new[] { "earth", "11-dev", "11-dev-earth30", "11-dev-earth40" })
    {
        worlds[world] = new(new AtmosphereWinds(Given(Load($"{folder}/{world}.bin")), WindRules.Frozen.LevelSea), (int)Load($"{folder}/systems-{world}.bin")["seed"][0], WindRules.Frozen);
        foreach (string path in Directory.GetFiles(folder, $"site-{world}-*.bin").Order(StringComparer.Ordinal))
        {
            string name = Path.GetFileNameWithoutExtension(path)[(6 + world.Length)..];
            if (world == "11-dev" && name.StartsWith("earth"))
                continue;
            double[] p = Load(path)["place"];
            places.Add((world, name, name.Contains("coast") || name.Contains("interior") || name.Contains("slope"), new(p[0], p[1], p[2], p[3], p[4], p[5], p[6], p[7], p[8])));
        }
    }
    void Mark(string what, bool ok, string detail)
    {
        failed |= !ok;
        Console.WriteLine($"{(ok ? "ok  " : "MISS")} {what,-44} {detail}");
    }
    var results = new Dictionary<WeatherCorrections, SiteWeather[]>();
    foreach (WeatherCorrections arm in arms.Append(WeatherCorrections.None).Distinct())
    {
        var made = new SiteWeather[places.Count];
        Parallel.For(0, places.Count, n => made[n] = AtmosphereWeather.Calculate(worlds[places[n].World], places[n].Place, 0, hours, 0, hours, arm));
        results[arm] = made;
    }
    foreach (WeatherCorrections arm in arms)
    {
        Console.WriteLine($"== {arm}");
        SiteWeather[] made = results[arm], exact = results[WeatherCorrections.None];
        double worstYear = 0, worstWarmth = 0;
        int snow = 0, warmSnow = 0, starts = 0, clock = 0, pairs = 0, alike = 0, rainyBad = 0, rainChanged = 0, windChanged = 0, airChanged = 0, flakes = 0;
        var at = new int[24];
        var lead = new int[5];
        var signs = new Dictionary<SkySign, (int All, int Wet)>();
        var wetDays = new Dictionary<string, int[]>();
        double topCloud = 0;
        for (int n = 0; n < made.Length; n++)
        {
            SiteWeather w = made[n], old = exact[n];
            var (world, name, main, place) = places[n];
            double[] warmth = [.. w.UsualC.Zip(w.ChangeC, (a, b) => a + b)];
            rainChanged += w.RainMm.SequenceEqual(old.RainMm) ? 0 : 1;
            windChanged += w.WindMs.SequenceEqual(old.WindMs) && w.PressureHpa.SequenceEqual(old.PressureHpa) ? 0 : 1;
            airChanged += w.ChangeC.SequenceEqual(old.ChangeC) ? 0 : 1;
            flakes += w.Falling.Zip(old.Falling).Count(p => p.First != p.Second);
            for (int y = 0; y < 3; y++)
            {
                double now = w.RainMm.Skip(y * year).Take(year).Sum(), then = old.RainMm.Skip(y * year).Take(year).Sum();
                worstYear = Math.Max(worstYear, then > 0 ? Math.Abs(now / then - 1) : now);
                rainyBad += w.RainMm.Skip(y * year).Take(year).Max() > Math.Min(100, .1 * now) + 1e-6 ? 1 : 0;
            }
            for (int b = 0; b < hours; b += 360)
                worstWarmth = Math.Max(worstWarmth, Math.Abs(w.ChangeC.Skip(b).Take(360).Average() - old.ChangeC.Skip(b).Take(360).Average()));
            int before = -1;
            for (int i = 0; i < hours; i++)
            {
                snow += w.Falling[i] == FallingKind.Snow ? 1 : 0;
                warmSnow += w.Falling[i] == FallingKind.Snow && warmth[i] > 1 ? 1 : 0;
                topCloud = Math.Max(topCloud, Math.Max(w.Sky.Low[i], w.Sky.High[i]));
                if (main && i > 0 && w.Sky.Sign[i] != w.Sky.Sign[i - 1] && i < hours - 12)
                {
                    var (all, wet) = signs.GetValueOrDefault(w.Sky.Sign[i]);
                    signs[w.Sky.Sign[i]] = (all + 1, wet + (w.RainMm.Skip(i + 1).Take(12).Any(v => v > 0) ? 1 : 0));
                }
                if (i < 4 || !(w.RainMm[i] > 0) || w.RainMm[i - 1] > 0 || w.Sky.Heaped[i] < .5)
                    continue;
                starts++;
                int local = (int)AtmosphereWeather.SolarHour(i, place.LongitudeDeg);
                at[local]++;
                clock += local is >= 10 and < 14 ? 1 : 0;
                if (before >= 0 && i - before is > 16 and < 32)
                    (pairs, alike) = (pairs + 1, alike + (Math.Abs(i - before - 24) <= 1 ? 1 : 0));
                before = i;
                // Dry hours just before it with cloud that keeps growing.
                int grown = 0;
                while (grown < 4 && w.RainMm[i - 1 - grown] == 0 && w.Sky.Low[i - 1 - grown] >= .06 && w.Sky.Low[i - 1 - grown] <= w.Sky.Low[i - grown] + 1e-9)
                    grown++;
                lead[grown]++;
            }
            if (world != "earth")
                continue;
            string city = name[..name.LastIndexOf('-')];
            int first = (int)((24 - AtmosphereWeather.SolarHour(0, place.LongitudeDeg)) % 24);
            double[] days = [.. Enumerable.Range(0, 180).Select(d => w.RainMm.Skip(d * 24).Take(24).Sum())];
            double[] share = [.. Enumerable.Range(0, 3).Select(y => days.Skip(60 * y).Take(60).Max() / days.Skip(60 * y).Take(60).Sum()).Order()];
            bool desert = deserts.Contains(city);
            if (city != "Yakutsk")
                Mark($"{city} wettest day", share[1] <= (desert ? .60 : .35) && share[2] <= (desert ? .92 : .55), $"{share[1]:f3} {share[2]:f3}");
            else
                Console.WriteLine($"note Yakutsk wettest day {share[1]:f3} {share[2]:f3}, skipped by the owner");
            wetDays[city] = [.. Enumerable.Range(0, 3).Select(y => days.Skip(60 * y).Take(60).Count(v => v > 0))];
            if (city is "Mumbai" or "Darwin")
                for (int y = 0; y < 3; y++)
                {
                    double warm = Enumerable.Range(0, year).Where(h => (h is >= 120 and < 840) == (place.LatitudeDeg > 0)).Sum(h => w.RainMm[y * year + h]);
                    Mark($"{city} warm half, year {y}", warm > .5 * w.RainMm.Skip(y * year).Take(year).Sum(), $"{warm / w.RainMm.Skip(y * year).Take(year).Sum():f3}");
                }
        }
        foreach (string city in deserts)
            Mark($"{city} fewer wet days than Singapore", wetDays[city].Zip(wetDays["Singapore"]).All(p => p.First < p.Second), string.Join(" ", wetDays[city]) + " against " + string.Join(" ", wetDays["Singapore"]));
        Mark("yearly rain unchanged", worstYear < 1e-6, $"worst {worstYear:e1}");
        Mark("hourly limit kept", rainyBad == 0, $"{rainyBad} years over");
        bool snowOn = arm.HasFlag(WeatherCorrections.Snow), timingOn = arm.HasFlag(WeatherCorrections.Timing), cloudOn = arm.HasFlag(WeatherCorrections.Buildup);
        double clockwork = clock / (double)starts, repeated = alike / (double)Math.Max(1, pairs), warned = lead.Skip(2).Sum() / (double)starts;
        Mark("wind and pressure identical", windChanged == 0, $"{windChanged} places");
        if (snowOn)
            Mark("no snow above 1 C", warmSnow == 0, $"{warmSnow} hours");
        if (!timingOn)
            Mark("rain and temperature identical", rainChanged + airChanged == 0, $"{rainChanged} {airChanged} places");
        if (arm == WeatherCorrections.Snow)
            Mark("only snow becomes rain", made.Zip(exact).All(p => p.First.Falling.Zip(p.Second.Falling).All(q => q.First == q.Second ||
                q is { First: FallingKind.Rain, Second: FallingKind.Snow })), $"{flakes} hours");
        if (timingOn)
        {
            Mark("starts from 10 to 14", clockwork <= .60, $"{clockwork:f3}");
            Mark("starts within an hour of the day before", repeated <= .45, $"{repeated:f3}");
            Mark("15-day temperature", worstWarmth < .1, $"{worstWarmth:f4}");
        }
        if (cloudOn)
            Mark("two hours of growing cloud", warned >= .80, $"{warned:f3}");
        if (arm == WeatherCorrections.All)
            foreach (SkySign sign in new[] { SkySign.DarkBank, SkySign.Towers, SkySign.Veil, SkySign.Streaks, SkySign.WindTurn, SkySign.Puffs })
                Mark($"{sign} is no promise", signs[sign].Wet / (double)signs[sign].All is >= .10 and <= .90, $"{signs[sign].Wet / (double)signs[sign].All:f3}");
        Mark("cloud between 0 and 1", topCloud <= 1, $"{topCloud:f3}");
        Console.WriteLine($"stat places changed: rain {rainChanged}, wind or pressure {windChanged}, temperature {airChanged}; hours with another kind of rain or snow {flakes}");
        Console.WriteLine($"stat 15-day temperature moved at most {worstWarmth:f4} C");
        Console.WriteLine($"stat snow hours {snow}, above 1 C {warmSnow}");
        Console.WriteLine($"stat daytime shower starts {starts}, from 10 to 14 {clock / (double)starts:f3}, next day within an hour {alike / (double)Math.Max(1, pairs):f3} of {pairs}");
        Console.WriteLine($"stat starts by local hour {string.Join(" ", at)}, busiest {at.Max() / (double)starts:f3}");
        Console.WriteLine($"stat hours of growing cloud before them 0-4: {string.Join(" ", lead.Select(v => (v / (double)starts).ToString("f3")))}");
        foreach (var (sign, (all, wet)) in signs.OrderBy(s => s.Key))
            Console.WriteLine($"stat sign {sign,-9} {all} times, rain within 12 h {wet / (double)all:f3}");
    }
    foreach (WeatherCorrections arm in arms)
        Time($"one place, one year, {arm}", () => AtmosphereWeather.Year(worlds["earth"], places[0].Place, 1, arm));
}

static AtmosphereTiles Tiles(Dictionary<string, double[]> x) => new(x["tile.lon_deg"], x["tile.lat_deg"],
    x["tile.is_land"].Select(v => v > 0).ToArray(), x["tile.is_ocean"].Select(v => v > 0).ToArray(), x["tile.elevation_m"],
    x["tile.winter_temp_c"], x["tile.summer_temp_c"], x["track.north"], x["track.south"]);

static double[] FixRow(StormFix f) => [f.Tick, f.Longitude, f.Latitude, f.East, f.North, f.WindMs, f.SizeDeg, f.Damp, f.Northern];
static bool Alike(AtmosphereStorm[] a, AtmosphereStorm[] b) =>
    a.Length == b.Length && a.Zip(b).All(p => p.First.Id == p.Second.Id && p.First.Death == p.Second.Death && p.First.Path.SequenceEqual(p.Second.Path));

void Typhoons()
{
    const int years = 20;
    var x = Load($"{folder}/storms-earth.bin");
    AtmosphereTiles tiles = Tiles(x);
    AtmosphereGrid grid = AtmosphereGrid.Build(tiles);
    foreach (var (name, a, b) in new[] { ("land", x["grid.land_frac"], grid.Land), ("ocean", x["grid.ocean_frac"], grid.Ocean),
        ("water winter", x["grid.t_sl_water_winter"], grid.WaterWinterC), ("land summer", x["grid.t_sl_land_summer"], grid.LandSummerC) })
        Compare($"storm grid.{name}", a, b, 1e-6);
    var winds = new AtmosphereWinds(grid, WindRules.Frozen.LevelSea);
    int seed = (int)x["seed"][0];
    var storms = new AtmosphereStorms(winds, tiles, seed, WindRules.Frozen);
    AtmosphereStormSea sea = storms.Sea;
    AtmosphereStormBirths births = storms.Births;
    Compare("storm sea", x["seas"], sea.SeaC.SelectMany(f => f).ToArray(), 1e-3);
    Compare("storm wind", x["flow"], sea.Fields.SelectMany(f => f).ToArray(), 1e-3);
    Compare("storm spin", x["vort"], sea.Spin.SelectMany(f => f).ToArray(), 1e-5);
    Compare("storm gather", x["conv"], sea.Gather.SelectMany(f => f).ToArray(), 1e-5);
    Compare("storm ring", x["pring"], sea.Ring.SelectMany(f => f).ToArray(), 1e-5);
    Compare("storm near land", x["land5"], sea.NearLand, 1e-6);
    Compare("birth regions", x["cell.region"], births.Patches.Select(p => (double)p.Region).ToArray(), 0);
    Compare("birth centres", x["cell.rep"], births.Patches.Select(p => (double)p.Centre).ToArray(), 0);
    Compare("birth tiles", x["cell.count"], births.Patches.Select(p => (double)p.Tiles.Length).ToArray(), 0);
    Compare("birth openness", x["cell.openness"], births.Patches.Select(p => p.Openness).ToArray(), 1e-12);
    Compare("birth chances", x["mass"], births.Plain, 1e-6);
    Compare("birth rate", x["rate"], [AtmosphereStormBirths.Rate], 1e-15);

    long start = Stopwatch.GetTimestamp();
    AtmosphereStorm[] ours = storms.Until(years * 60);
    Console.WriteLine($"time storms, 20 years, first {Stopwatch.GetElapsedTime(start).TotalMilliseconds:f0} ms, {ours.Length} storms");
    var y = Load($"{folder}/storms-paths.bin");
    ulong[] ids = [.. y["id"].Chunk(2).Select(p => ((ulong)p[0] << 32) | (ulong)p[1])];
    Shares("storms", ours.Zip(ids).Count(p => p.First.Id == p.Second), Math.Max(ids.Length, ours.Length), 1);
    Compare("storm lengths", y["length"], ours.Select(s => (double)s.Shown).ToArray(), 0);
    Compare("storm meetings", y["merged"], ours.Select(s => s.Death != null ? 1.0 : 0).ToArray(), 0);
    Compare("storm ends", y["death"], ours.Select(s => (double)(s.Death ?? s.End)).ToArray(), 0);
    Compare("storm own size", y["own"], ours.Select(AtmosphereStormWinds.OwnSize).ToArray(), 1e-9);
    Compare("storm luck", y["luck"], ours.Select(AtmosphereStormWinds.Luck).ToArray(), 1e-9);
    double[][] mine = [.. ours.SelectMany(s => s.Path.Take(s.Shown)).Select(FixRow)], theirs = [.. y["row"].Chunk(9)];
    if (mine.Length == theirs.Length)
    {
        Compare("storm longitude", new double[mine.Length], mine.Zip(theirs, (a, b) => Around(a[1], b[1])).ToArray(), 1e-3);
        foreach (var (name, k, limit) in new[] { ("tick", 0, 0.0), ("latitude", 2, 1e-3), ("east", 3, 1e-2), ("north", 4, 1e-2), ("wind", 5, 1e-2), ("size", 6, 1e-3), ("moisture", 7, 1e-3), ("northern", 8, 1e-3) })
            Compare($"storm {name}", theirs.Select(t => t[k]).ToArray(), mine.Select(t => t[k]).ToArray(), limit);
    }

    foreach (string path in Directory.GetFiles(folder, "storm-*.bin").Order(StringComparer.Ordinal))
    {
        string name = Path.GetFileNameWithoutExtension(path)[6..];
        var r = Load(path);
        double lon = r["place"][0], lat = r["place"][1], expected = AtmosphereStormSite.Expected(ours, lon, lat);
        Compare($"{name} expected", r["expected"], [expected], 1e-2);
        var each = Enumerable.Range(0, years).Select(n => AtmosphereStormSite.Year(ours, lon, lat, n)).ToArray();
        Compare($"{name} storm rain", r["storm.mm"], each.SelectMany(e => e.RainMm).ToArray(), 1e-2);
        Compare($"{name} storm wind", r["storm.wind"], each.SelectMany(e => e.WindMs).ToArray(), 1e-2);
        if (!r.TryGetValue("base", out double[]? ordinary))
            continue;
        double usual = r["budgets"].Average();
        Compare($"{name} set aside", r["share"], [AtmosphereStormSite.Share(expected, usual).SetAside], 1e-6);
        Compare($"{name} year's rain", r["split.mm"], Enumerable.Range(0, years).SelectMany(n =>
            AtmosphereStormSite.Combine(ordinary[(n * 1440)..(n * 1440 + 1440)], each[n].RainMm, usual, r["budgets"][n], expected)).ToArray(), 1e-2);
    }

    // The same storms whether years are asked for one at a time, all at once, backwards or from two threads.
    AtmosphereStorm[] whole = new AtmosphereStorms(winds, tiles, seed, WindRules.Frozen).Through(years - 1);
    var step = new AtmosphereStorms(winds, tiles, seed, WindRules.Frozen);
    for (int n = 0; n < years; n++)
        step.Through(n);
    Shares("storms year by year", Alike(whole, step.Through(years - 1)) ? 1 : 0, 1, 1);
    Shares("storms, early year asked late", Alike([.. whole.Where(s => s.Start < 5L * 60 * 60000)], step.Through(4)) ? 1 : 0, 1, 1);
    var shared = new AtmosphereStorms(winds, tiles, seed, WindRules.Frozen);
    var both = new AtmosphereStorm[2][];
    Parallel.For(0, 2, n => both[n] = shared.Through(years - 1 - 10 * n));
    Shares("storms from two threads", Alike(whole, both[0]) && Alike([.. whole.Where(s => s.Start < 10L * 60 * 60000)], both[1]) ? 1 : 0, 1, 1);

    Time("storm sea and wind", () => new AtmosphereStormSea(winds));
    Time("storm births", () => new AtmosphereStormBirths(tiles, grid, sea));
    Time("storms, set up and 20 years", () => new AtmosphereStorms(winds, tiles, seed, WindRules.Frozen).Through(years - 1));
    Time("typhoon share at Taiwan", () => AtmosphereStormSite.Expected(whole, 121.2, 23.8));
    Time("typhoon year at Taiwan", () => AtmosphereStormSite.Year(whole, 121.2, 23.8, 7));
    long before = GC.GetTotalMemory(true);
    start = Stopwatch.GetTimestamp();
    var forty = new AtmosphereStorms(winds, tiles, seed, WindRules.Frozen);
    int born = forty.Through(39).Length;
    double took = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    Console.WriteLine($"time storms, 40 years {took:f0} ms, {born} storms, keeps {(GC.GetTotalMemory(true) - before) / 1048576.0:f1} MiB");
    GC.KeepAlive(forty);
}

// Not tuned yet. Generated worlds must only give usable storms.
void Generated(string world)
{
    var x = Load($"{folder}/{world}.bin");
    AtmosphereTiles tiles = Tiles(x);
    var storms = new AtmosphereStorms(new AtmosphereWinds(AtmosphereGrid.Build(tiles), WindRules.Frozen.LevelSea), tiles, (int)Load($"{folder}/systems-{world}.bin")["seed"][0], WindRules.Frozen);
    AtmosphereStorm[] found = storms.Through(19);
    bool ok = found.SelectMany(s => s.Path).All(f => double.IsFinite(f.Longitude + f.Latitude + f.WindMs + f.SizeDeg + f.Damp + f.East + f.North));
    failed |= !ok;
    Console.WriteLine($"{(ok ? "ok  " : "MISS")} {world} usable storms, {found.Length / 20.0:f1} a year, strongest {found.Select(s => s.Path.Max(f => f.WindMs)).DefaultIfEmpty().Max():f0} m/s");
}

// What a live colony should see in the game. `reference` writes the hours the windowed test compares with. `sensitivity`
// measures how far the world file's rounding alone moves them.
static AtmospherePlace Rounded(double[] p) => new(p[0], p[1], Math.Round(p[2]), Half(p[3]), Half(p[4]), Math.Round(p[5]), Half(p[6]), Half(p[7]), Half(p[8]));
static double Half(double v) => (double)(Half)(float)v;
static AtmosphereTiles Saved(AtmosphereTiles t, Random? noise)
{
    double[] Near(double[] a) => a.Select(v => Half(v + (noise == null ? 0 : (noise.NextDouble() - .5) * .01))).ToArray();
    return t with { WinterC = Near(t.WinterC), SummerC = Near(t.SummerC) };
}
static string Line(int hour, WeatherMoment m) => string.Join('\t', new object[] { hour, m.Falling, m.Mm, m.AnomalyC, m.WindMs, m.Shade }
    .Select(v => v is float f ? f.ToString("R", System.Globalization.CultureInfo.InvariantCulture) : v.ToString()));

void Colony(string mode)
{
    const string world = "11-dev-earth30";
    var x = Load($"{folder}/{world}.bin");
    AtmosphereTiles tiles = Tiles(x);
    int seed = (int)Load($"{folder}/systems-{world}.bin")["seed"][0];
    var sites = Directory.GetFiles(folder, $"site-{world}-*.bin").Order(StringComparer.Ordinal)
        .Select(f => (Name: Path.GetFileNameWithoutExtension(f)[(6 + world.Length)..], Place: Rounded(Load(f)["place"]))).ToArray();
    WeatherMoment[][] All(AtmosphereWorld w) => [.. sites.Select(s => w.Year(s.Place, w.Expected(s.Place), 0))];
    WeatherMoment[][] plain = All(new AtmosphereWorld(Saved(tiles, null), seed, WindRules.Frozen));
    for (int i = 0; i < sites.Length; i++)
    {
        int tile = Enumerable.Range(0, tiles.LongitudeDeg.Length).First(t => Math.Abs(tiles.LongitudeDeg[t] - sites[i].Place.LongitudeDeg) + Math.Abs(tiles.LatitudeDeg[t] - sites[i].Place.LatitudeDeg) < 1e-3);
        Console.WriteLine($"{sites[i].Name,-24} tile {tile} rain {plain[i].Sum(m => m.Mm):f0} mm, wet {plain[i].Count(m => m.Falling != FallingKind.None)} h, strongest wind {plain[i].Max(m => m.WindMs):f0} m/s, lon {sites[i].Place.LongitudeDeg:f1} lat {sites[i].Place.LatitudeDeg:f1}");
        if (mode == "reference" && args[2..].Contains(sites[i].Name))
        {
            Directory.CreateDirectory("Mod/Pickle/Live");
            File.WriteAllLines($"Mod/Pickle/Live/{tile}.tsv", plain[i].Select((m, h) => Line(h, m)));
        }
    }
    // The file also rounds each site: place to 0.001 degrees, height to 1 m, temperature 0.01, dampness and inland 0.001.
    for (int i = 0; mode == "places" && i < sites.Length; i++)
    {
        var w = new AtmosphereWorld(Saved(tiles, null), seed, WindRules.Frozen);
        AtmospherePlace p = sites[i].Place;
        string Worst(string what, Func<double, AtmospherePlace> change)
        {
            var found = new double[4];
            int same = 1440;
            foreach (double side in new[] { -1.0, -.5, .5, 1 })
            {
                AtmospherePlace q = change(side);
                WeatherMoment[] other = w.Year(q, w.Expected(q), 0);
                same = Math.Min(same, plain[i].Zip(other).Count(z => z.First.Falling == z.Second.Falling));
                foreach (var (a, b) in plain[i].Zip(other))
                    (found[0], found[1], found[2], found[3]) = (Math.Max(found[0], Math.Abs(a.AnomalyC - b.AnomalyC)), Math.Max(found[1], Math.Abs(a.Mm - b.Mm)),
                        Math.Max(found[2], Math.Abs(a.WindMs - b.WindMs)), Math.Max(found[3], Math.Abs(a.Shade - b.Shade)));
            }
            return $"  {what,-10} same {same}, temperature {found[0]:f4} C, rain {found[1]:f4} mm, wind {found[2]:f4} m/s, shade {found[3]:f4}";
        }
        Console.WriteLine($"{sites[i].Name} {p}");
        Console.WriteLine(Worst("place", s => p with { LongitudeDeg = p.LongitudeDeg + .0005 * s, LatitudeDeg = p.LatitudeDeg + .0005 * s }));
        Console.WriteLine(Worst("height", s => p with { ElevationM = p.ElevationM + s }));
        Console.WriteLine(Worst("dampness", s => p with { Dampness = p.Dampness + .0005 * s }));
        Console.WriteLine(Worst("inland", s => p with { Inland = p.Inland + .0005 * s }));
        Console.WriteLine(Worst("seasons", s => p with { WinterC = p.WinterC + .013 * s, SummerC = p.SummerC - .013 * s }));
        Console.WriteLine(Worst("all", s => new(p.LongitudeDeg + .0005 * s, p.LatitudeDeg + .0005 * s, p.ElevationM, p.WinterC + .013 * s, p.SummerC - .013 * s, p.AnnualRainMm, p.Dampness + .0005 * s, p.Inland + .0005 * s, p.Monsoon)));
    }
    // Every mix of rounding up and down at the stormy coast.
    if (mode == "corners")
    {
        var w = new AtmosphereWorld(Saved(tiles, null), seed, WindRules.Frozen);
        int at = Array.FindIndex(sites, q => q.Name == "coast-primary");
        AtmospherePlace p = sites[at].Place;
        double[] most = new double[4];
        for (int c = 0; c < 64; c++)
        {
            double S(int bit) => (c >> bit & 1) * 2 - 1;
            AtmospherePlace q = p with { LongitudeDeg = p.LongitudeDeg + .0005 * S(0), LatitudeDeg = p.LatitudeDeg + .0005 * S(1), WinterC = p.WinterC + .007 * S(2),
                SummerC = p.SummerC + .013 * S(3), Inland = p.Inland + .0005 * S(4), ElevationM = p.ElevationM + .5 + .5 * S(5) };
            foreach (var (a, b) in plain[at].Zip(w.Year(q, w.Expected(q), 0)))
                (most[0], most[1], most[2], most[3]) = (Math.Max(most[0], Math.Abs(a.AnomalyC - b.AnomalyC)), Math.Max(most[1], Math.Abs(a.Mm - b.Mm)),
                    Math.Max(most[2], Math.Abs(a.WindMs - b.WindMs)), Math.Max(most[3], Math.Abs(a.Shade - b.Shade)));
        }
        Console.WriteLine($"corners: temperature {most[0]:f4} C, rain {most[1]:f4} mm, wind {most[2]:f4} m/s, shade {most[3]:f4}");
    }
    for (int n = 1; mode == "sensitivity" && n <= 6; n++)
    {
        WeatherMoment[][] other = All(new AtmosphereWorld(Saved(tiles, new Random(n)), seed, WindRules.Frozen));
        for (int i = 0; i < sites.Length; i++)
        {
            var pairs = plain[i].Zip(other[i]).ToArray();
            Console.WriteLine($"  {n} {sites[i].Name,-24} same falling {pairs.Count(p => p.First.Falling == p.Second.Falling)}/1440, worst temperature {pairs.Max(p => Math.Abs(p.First.AnomalyC - p.Second.AnomalyC)):f3} C, rain {pairs.Max(p => Math.Abs(p.First.Mm - p.Second.Mm)):f3} mm, wind {pairs.Max(p => Math.Abs(p.First.WindMs - p.Second.WindMs)):f3} m/s, shade {pairs.Max(p => Math.Abs(p.First.Shade - p.Second.Shade)):f3}");
        }
    }
}

// What one planet keeps after loading, part by part.
void Memory(string world)
{
    var x = Load($"{folder}/{world}.bin");
    AtmosphereTiles? tiles = Saved(Tiles(x), null);
    int seed = (int)Load($"{folder}/systems-{world}.bin")["seed"][0];
    x = null;
    double from = GC.GetTotalMemory(true) / 1048576.0, last = from;
    void Kept(string what)
    {
        double now = GC.GetTotalMemory(true) / 1048576.0;
        Console.WriteLine($"{world} {what,-34} {now - last,6:f1} MiB, {now - from:f1} in all");
        last = now;
    }
    var winds = new AtmosphereWinds(AtmosphereGrid.Build(tiles), WindRules.Frozen.LevelSea); Kept("winds");
    var storms = new AtmosphereStorms(winds, tiles, seed, WindRules.Frozen); Kept("storm set up");
    storms.Through(19); Kept("20 years of storms");
    var systems = new AtmosphereSystems(winds, seed, WindRules.Frozen);
    systems.BornIn(-1); systems.BornIn(0); systems.BornIn(1); Kept("three years of highs and lows");
    storms.Rest(); Kept("after resting");
    storms.Through(39); storms.Rest(); Kept("20 more years of storms");
    GC.KeepAlive((winds, storms, systems));
    tiles = null; Kept("after dropping the tiles");
    GC.KeepAlive((winds, storms, systems));
}

// The same planet as the game makes it, on another thread. Says whether the copied tiles are let go.
[System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
static (AtmosphereWorld World, WeatherMoment[] Hours, WeakReference Tiles) Planet(string world)
{
    var x = Load($"{folder}/{world}.bin");
    AtmosphereTiles tiles = Saved(Tiles(x), null) with { LongitudeDeg = [.. x["tile.lon_deg"]] };
    int seed = (int)Load($"{folder}/systems-{world}.bin")["seed"][0];
    AtmospherePlace place = Rounded(Load($"{folder}/site-{world}-coast-primary.bin")["place"]);
    var made = Task.Run(() =>
    {
        var w = new AtmosphereWorld(tiles, seed, WindRules.Frozen);
        WeatherMoment[] hours = w.Year(place, w.Expected(place), 0);
        w.Rest();
        return (w, hours);
    }).Result;
    return (made.w, made.hours, new(tiles.LongitudeDeg));
}

void Whole(string world)
{
    double from = GC.GetTotalMemory(true) / 1048576.0;
    var made = Planet(world);
    for (int i = 0; i < 3; i++)
    {
        Thread.Sleep(300);
        Console.WriteLine($"{world} whole planet keeps {GC.GetTotalMemory(true) / 1048576.0 - from:f1} MiB, tiles held {made.Tiles.IsAlive}, committed {GC.GetGCMemoryInfo().TotalCommittedBytes / 1048576.0:f0}, fragmented {GC.GetGCMemoryInfo().FragmentedBytes / 1048576.0:f1}");
    }
    GC.KeepAlive(made);
}

static NearbyTile[] Nearby(double[] x) => [.. x.Chunk(8).Select(n => new NearbyTile(n[0], n[1], n[2], (int)n[3], n[4] > 0, n[5], n[6], (int)n[7]))];

// Repeats the weather from the exact values the windowed test saved. Every hour must be identical.
void Game(string from)
{
    var x = Load($"{from}/world.bin");
    var w = new AtmosphereWorld(Tiles(x), (int)x["seed"][0], WindRules.Frozen);
    foreach (string path in Directory.GetFiles(from, "colony-*.tsv").Order(StringComparer.Ordinal))
    {
        string tile = Path.GetFileNameWithoutExtension(path)[7..];
        double[] p = x[$"place.{tile}"];
        AtmospherePlace place = new(p[0], p[1], p[2], p[3], p[4], p[5], p[6], p[7], p[8]);
        // Runs from before 4B-3 saved no surroundings and no local wind.
        AtmosphereLocalWind? local = x.TryGetValue($"near.{tile}", out double[]? near) ? new(place, (int)x[$"hills.{tile}"][0], Nearby(near), WindRules.Frozen) : null;
        WeatherMoment[] hours = w.Year(place, w.Expected(place), 0, local);
        string R(float v) => v.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
        string[] ours = [.. hours.Select((m, h) => Line(h, m) + (local == null ? "" : $"\t{R(m.LocalMs)}\t{R(m.LocalFrom)}"))], theirs = File.ReadAllLines(path);
        if (local != null)
            Shares($"colony {tile} all else as without", hours.Zip(w.Year(place, w.Expected(place), 0)).Count(z =>
                z.Second.Equals(z.First with { LocalMs = z.Second.LocalMs, LocalFrom = z.Second.LocalFrom })), hours.Length, 1);
        Shares($"colony {tile}", ours.Zip(theirs).Count(z => z.First == z.Second), Math.Max(ours.Length, theirs.Length), 1);
    }
}

// Every headline the Sky HUD can put beside a cloud icon in the saved colony years, with its hours. For 5B.
// The season is a plain curve between the place's winter and summer, which only decides dust, dry lightning and snow.
void Words(string from)
{
    var x = Load($"{from}/world.bin");
    var w = new AtmosphereWorld(Tiles(x), (int)x["seed"][0], WindRules.Frozen);
    var text = System.Xml.Linq.XDocument.Load("Mod/Languages/English/Keyed/SkyHud.xml").Root!.Elements().ToDictionary(e => e.Name.LocalName, e => e.Value);
    Console.WriteLine("tile\thours\tnight\ticon\tfalls\theadline\tlow\tcover");
    foreach (string path in Directory.GetFiles(from, "colony-*.tsv").Order(StringComparer.Ordinal))
    {
        string tile = Path.GetFileNameWithoutExtension(path)[7..];
        double[] p = x[$"place.{tile}"];
        AtmospherePlace place = new(p[0], p[1], p[2], p[3], p[4], p[5], p[6], p[7], p[8]);
        AtmosphereLocalWind? local = x.TryGetValue($"near.{tile}", out double[]? near) ? new(place, (int)x[$"hills.{tile}"][0], Nearby(near), WindRules.Frozen) : null;
        StormPlace storm = new((float)p[6], (float)p[7], (float)p[8], (float)p[1]);
        var rows = w.Year(place, w.Expected(place), 0, local).Select((m, h) =>
        {
            float celsius = (float)((p[3] + p[4]) / 2 + (p[4] - p[3]) / 2 * Math.Cos(2 * Math.PI * (h - 540) / 1440)) + m.AnomalyC;
            StormLook look = StormLooks.Of(m, WeatherTransitions.ResolveFalling(m.Falling, celsius), storm, celsius, false, true);
            SkyReadout sky = SkyReadout.Evaluate(m, look, SkyControl.Controlled, SkyControlReason.None, SkyCloudStyle.Official);
            string? cloud = SkyIcons.Cloud(sky.LeadingCloud, sky.IsNight, sky.Precip != SkyPrecipVisual.None && !sky.Sunshower);
            return (Night: sky.IsNight, Icon: cloud ?? (sky.IsNight ? "clear_night" : "clear"), Falls: SkyIcons.Fall(sky.Precip) ?? "-", Head: text[sky.HeadlineKey], m.Low, m.Cover);
        });
        foreach (var g in rows.GroupBy(r => (r.Night, r.Icon, r.Falls, r.Head)).OrderByDescending(g => g.Count()))
            Console.WriteLine($"{tile}\t{g.Count()}\t{g.Key.Night}\t{g.Key.Icon}\t{g.Key.Falls}\t{g.Key.Head}\t{g.Min(r => r.Low):f2}-{g.Max(r => r.Low):f2}\t{g.Min(r => r.Cover):f2}-{g.Max(r => r.Cover):f2}");
    }
}

// The local wind of 4B at 52 places, from tools/atmosphere/export_4b.py. It must change nothing else.
void Local(string world)
{
    var x = Load($"{folder}/{(world == "earth" ? "storms-earth" : world)}.bin");
    int seed = (int)Load($"{folder}/systems-{world}.bin")["seed"][0];
    var planet = new AtmosphereWorld(Tiles(x), seed, WindRules.Frozen);
    int places = 0, others = 0, off = 0, storms = 0;
    var times = new List<double>();
    foreach (string path in Directory.GetFiles(folder, $"local-{world}-*.bin").Order(StringComparer.Ordinal))
    {
        string name = Path.GetFileNameWithoutExtension(path)[6..];
        if (world == "11-dev" && name.StartsWith("11-dev-earth"))
            continue;
        var r = Load(path);
        var site = Load($"{folder}/site-{name}.bin");
        AtmospherePlace Place(double[] p) => new(p[0], p[1], p[2], p[3], p[4], p[5], p[6], p[7], p[8]);
        var local = new AtmosphereLocalWind(Place(r["place"]), (int)r["hills"][0], Nearby(r["near"]), WindRules.Frozen);
        var wind = site["hour.wind_ms"].Select((ms, h) => local.At(h, ms, site["hour.wind_from"][h], site["hour.cover"][h], site["hour.baseline_c"][h])).ToArray();
        Compare($"{name} local wind", r["local.ms"], wind.Select(w => w.Ms).ToArray(), 1e-2);
        Compare($"{name} local from", new double[wind.Length], r["local.from"].Zip(wind.Select(w => w.From), Around).ToArray(), .1);

        AtmospherePlace place = Place(site["place"]);
        double expected = planet.Expected(place);
        WeatherMoment[] plain = planet.Year(place, expected, 0), changed = planet.Year(place, expected, 0, local);
        places++;
        off += plain.All(m => m.LocalMs == m.WindMs && m.LocalFrom.Equals(m.WindFrom)) ? 1 : 0;
        others += plain.Zip(changed).All(z => z.First.Equals(z.Second with { LocalMs = z.First.LocalMs, LocalFrom = z.First.LocalFrom })) ? 1 : 0;
        var (_, blown) = AtmosphereStormSite.Year(planet.Storms(0), place.LongitudeDeg, place.LatitudeDeg, 0);
        storms += changed.Select((m, h) => m.LocalMs >= (float)blown[h]).All(v => v) ? 1 : 0;
        for (int round = 0; round < 5; round++)
        {
            long start = Stopwatch.GetTimestamp();
            for (int h = 0; h < 1440; h++)
                local.At(h, wind[h].Ms, 200, .3, 15);
            times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }
    }
    Shares($"{world} everything else the same", others, places, 1);
    Shares($"{world} switched off", off, places, 1);
    Shares($"{world} typhoon wind kept", storms, places, 1);
    Console.WriteLine($"time {world} colony years in order: {string.Join(' ', times.Take(12).Select(t => t.ToString("f1")))}, median {times.Order().ElementAt(times.Count / 2):f2} ms");
    Compare($"{world} slowest colony year, ms", [0], [times.Max()], 5);
}

static void Time(string what, Action work)
{
    var times = new List<double>();
    for (int i = 0; i < 12; i++)
    {
        long start = Stopwatch.GetTimestamp();
        work();
        times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }
    double first = times[0];
    times.Sort();
    Console.WriteLine($"time {what,-34} median {times[6]:f1} ms, slowest {times[^1]:f1}, first {first:f1}");
}

long cold = Stopwatch.GetTimestamp();
if (args.Contains("cold"))
{
    var x = Load($"{folder}/{args[^1]}.bin");
    cold = Stopwatch.GetTimestamp();
    _ = new AtmosphereWinds(Given(x));
    Console.WriteLine($"time {args[^1]} winds in a new process {Stopwatch.GetElapsedTime(cold).TotalMilliseconds:f0} ms");
    return 0;
}
if (args.Contains("memory"))
{
    foreach (string world in new[] { "11-dev", "11-dev-earth30" })
        Whole(world);
    foreach (string world in new[] { "11-dev", "11-dev-earth30" })
        Memory(world);
    return 0;
}
if (args.Contains("lookup"))
{
    // What the game's hooks ask of a colony, without the game around them.
    var x = Load($"{args[1]}/world.bin");
    double[] p = x["place.72375"];
    var w = new AtmosphereWorld(Tiles(x), (int)x["seed"][0], WindRules.Frozen);
    AtmospherePlace place = new(p[0], p[1], p[2], p[3], p[4], p[5], p[6], p[7], p[8]);
    var source = new YearSource(w.Year(place, w.Expected(place), 0));
    float sum = 0;
    for (int round = 0; round < 4; round++)
    {
        const int asks = 3_400_000;
        long start = Stopwatch.GetTimestamp();
        for (int i = 0; i < asks; i++)
            if (source.Covers(i))
                sum += source.At(i).AnomalyC;
        Console.WriteLine($"time one lookup {Stopwatch.GetElapsedTime(start).TotalNanoseconds / asks:f0} ns ({sum:f0})");
    }
    return 0;
}
if (args is ["wind-preview", var archive])
{
    var x = Load($"{archive}/world.bin");
    var systems = new AtmosphereSystems(new AtmosphereWinds(AtmosphereGrid.Build(Tiles(x)), WindRules.Frozen.LevelSea), (int)x["seed"][0], WindRules.Frozen);
    var paths = Directory.GetFiles(archive, "colony-*.tsv");
    if (paths.Length == 0) throw new InvalidDataException("Missing colony traces.");
    foreach (string path in paths)
    {
        string tile = Path.GetFileNameWithoutExtension(path)[7..];
        double[] p = x[$"place.{tile}"];
        var place = new AtmospherePlace(p[0], p[1], p[2], p[3], p[4], p[5], p[6], p[7], p[8]);
        var local = new AtmosphereLocalWind(place, (int)x[$"hills.{tile}"][0], Nearby(x[$"near.{tile}"]), WindRules.Frozen);
        var trace = File.ReadLines(path).Select(line => line.Split('\t'))
            .Select(r => (float.Parse(r[6]), float.Parse(r[7]))).ToArray();
        foreach (var speed in Enum.GetValues<TurbineMode>())
        foreach (var direction in Enum.GetValues<TurbineMode>())
        {
            var preview = TurbineEstimate.Calculate(systems, place, local, speed, direction) ?? throw new InvalidDataException();
            var saved = TurbineEstimate.Measure(trace, speed, direction) ?? throw new InvalidDataException();
            Console.WriteLine($"{tile} {speed}/{direction} preview {preview.MeanMs:F2} m/s {preview.Best:F1}, saved {saved.MeanMs:F2} m/s {saved.Best:F1}");
            // The preview excludes typhoons. Compare the decision and report the difference in output.
            if (preview.Poor != saved.Poor || preview.From != saved.From || !float.IsFinite(preview.Best))
                failed = true;
        }
    }
    var east = Enumerable.Repeat((4f, 90f), AtmosphereSystems.YearHours).ToArray();
    var aligned = TurbineEstimate.Measure(east, TurbineMode.Balanced, TurbineMode.Balanced);
    var stock = TurbineEstimate.Measure(east, TurbineMode.Vanilla, TurbineMode.Realistic);
    var calm = TurbineEstimate.Measure(new (float, float)[east.Length], TurbineMode.Realistic, TurbineMode.Realistic);
    if (aligned is not { From: 2, EastWest: 2300, NorthSouth: 1150, Poor: false } ||
        stock is not { EastWest: 100, NorthSouth: 0 } || calm is not { From: -1, Poor: true, WeakShare: 1 } ||
        TurbineEstimate.Measure([], TurbineMode.Balanced, TurbineMode.Vanilla) != null)
        failed = true;
    Console.WriteLine(failed ? "FAILED" : "wind preview checks passed");
    return failed ? 1 : 0;
}
if (args.Contains("game"))
{
    Game(args[1]);
    Console.WriteLine(failed ? "FAILED" : "all matched");
    return failed ? 1 : 0;
}
if (args.Contains("words"))
{
    Words(args[1]);
    return 0;
}
if (args.Contains("colony"))
{
    Colony(args[1]);
    return 0;
}
if (args.Contains("everyday"))
{
    foreach (string world in new[] { "11-dev", "11-dev-earth30", "11-dev-earth40", "earth" })
        Everyday(world);
    Console.WriteLine(failed ? "FAILED" : "all matched");
    return failed ? 1 : 0;
}
if (args.Contains("local"))
{
    foreach (string world in new[] { "11-dev", "11-dev-earth30", "11-dev-earth40", "earth" })
        Local(world);
    Console.WriteLine(failed ? "FAILED" : "all matched");
    return failed ? 1 : 0;
}
if (args.Contains("storms"))
{
    Typhoons();
    foreach (string world in new[] { "11-dev", "11-dev-earth30", "11-dev-earth40" })
        Generated(world);
    Console.WriteLine(failed ? "FAILED" : "all matched");
    return failed ? 1 : 0;
}
if (args.Contains("corrections"))
{
    WeatherCorrections[] arms = args.Contains("baseline") ? [WeatherCorrections.None] :
        [WeatherCorrections.None, WeatherCorrections.Snow, WeatherCorrections.Timing, WeatherCorrections.Buildup, WeatherCorrections.All];
    Corrected(arms);
    Console.WriteLine(failed ? "FAILED" : "all passed");
    return failed ? 1 : 0;
}
Draws();
foreach (string world in new[] { "11-dev", "11-dev-earth30", "11-dev-earth40", "earth" })
    Winds(world);
foreach (bool land in new[] { true, false })
    Plain(land);
Console.WriteLine(failed ? "FAILED" : "all matched");
return failed ? 1 : 0;

sealed class YearSource(WeatherMoment[] hours) : WeatherSource
{
    protected override bool Has(long hour) => hour >= 0 && hour < hours.Length;
    protected override WeatherMoment Get(long hour) => hours[hour];
}
