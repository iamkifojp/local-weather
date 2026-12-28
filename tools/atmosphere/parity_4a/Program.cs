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
    var winds = new AtmosphereWinds(grid);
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
    var again = new AtmosphereWinds(grid);
    Compare($"{world}.repeat", winds.SeaC[1], again.SeaC[1], 0);
    Compare($"{world}.repeat wind", winds.Dates[2].SurfaceWind.East, again.Dates[2].SurfaceWind.East, 0);
    Time($"{world} winds", () => new AtmosphereWinds(grid));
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
    var winds = new AtmosphereWinds(Given(Load($"{folder}/{world}.bin")));
    var x = Load($"{folder}/systems-{world}.bin");
    int seed = (int)x["seed"][0];
    var systems = new AtmosphereSystems(winds, seed);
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
        SiteWeather w = AtmosphereWeather.Calculate(systems, place, 0, hours, 0, hours);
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
        SiteWeather[] years = [.. Enumerable.Range(0, 3).Select(y => AtmosphereWeather.Year(systems, place, y))];
        double[] whole = w.UsualC.Zip(w.ChangeC, (a, b) => a + b).ToArray();
        double[] joined = years.SelectMany(y => y.UsualC.Zip(y.ChangeC, (a, b) => a + b)).ToArray();
        for (int y = 0; y < 3; y++)
        {
            double sum = w.RainMm.Skip(year * y).Take(year).Sum();
            Compare($"{name} year {y} total share", [1], [sum > 0 ? years[y].RainMm.Sum() / sum : 1], .01);
            Compare($"{name} year {y} alone C", whole[(year * y)..(year * y + year)], joined[(year * y)..(year * y + year)], .1);
        }
        // Not a mark: the same years inside a five-year window, whose ends are a full year away.
        SiteWeather wide = AtmosphereWeather.Calculate(systems, place, -year, 5 * year, year, hours);
        double[] far = wide.UsualC.Zip(wide.ChangeC, (a, b) => a + b).ToArray();
        for (int y = 0; y < 3; y++)
            Console.WriteLine($"note-wide {name} year {y} {far.Zip(joined, (a, b) => Math.Abs(a - b)).Skip(year * y).Take(year).Max():f4} three-year {far.Zip(whole, (a, b) => Math.Abs(a - b)).Skip(year * y).Take(year).Max():f4}");
        double[] Steps(double[] t) => [t[year] - t[year - 1], t[2 * year] - t[2 * year - 1]];
        Compare($"{name} new year step", Steps(whole), Steps(joined), .1);
        Console.WriteLine($"note {name} hourly rain, one year against three: worst {years.SelectMany(y => y.RainMm).Zip(w.RainMm, (a, b) => Math.Abs(a - b)).Max():f3} mm");
    }

    // The same answer in reverse, from two threads, after clearing and after a rebuild.
    SiteWeather[] forward = [.. Enumerable.Range(0, 3).Select(y => AtmosphereWeather.Year(systems, last, y))];
    var fresh = new AtmosphereSystems(new AtmosphereWinds(Given(Load($"{folder}/{world}.bin"))), seed);
    Shares($"{world} reverse, rebuilt", new[] { 2, 1, 0 }.Count(y => Same(forward[y], AtmosphereWeather.Year(fresh, last, y))), 3, 1);
    for (int y = -1; y < 4; y++)
        systems.Forget(y);
    var both = new SiteWeather[6];
    Parallel.For(0, 6, new ParallelOptions { MaxDegreeOfParallelism = 2 }, i => both[i] = AtmosphereWeather.Year(systems, last, i % 3));
    Shares($"{world} two threads, cleared", both.Where((b, i) => Same(b, forward[i % 3])).Count(), 6, 1);

    long before = GC.GetTotalMemory(true);
    var timed = new AtmosphereSystems(winds, seed);
    long start = Stopwatch.GetTimestamp();
    Parallel.For(0, 40, new ParallelOptions { MaxDegreeOfParallelism = 4 }, y => timed.BornIn(y));
    Console.WriteLine($"time {world} highs and lows for 40 years, 4 threads {Stopwatch.GetElapsedTime(start).TotalMilliseconds:f0} ms, keeps {(GC.GetTotalMemory(true) - before) / 1048576.0:f1} MiB");
    GC.KeepAlive(timed);
    Time($"{world} highs and lows, 1 year", () => new AtmosphereSystems(winds, seed).BornIn(5));
    Time($"{world} one place, one year", () => AtmosphereWeather.Year(systems, last, 1));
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
    var winds = new AtmosphereWinds(grid);
    int seed = (int)x["seed"][0];
    var storms = new AtmosphereStorms(winds, tiles, seed);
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
    AtmosphereStorm[] whole = new AtmosphereStorms(winds, tiles, seed).Through(years - 1);
    var step = new AtmosphereStorms(winds, tiles, seed);
    for (int n = 0; n < years; n++)
        step.Through(n);
    Shares("storms year by year", Alike(whole, step.Through(years - 1)) ? 1 : 0, 1, 1);
    Shares("storms, early year asked late", Alike([.. whole.Where(s => s.Start < 5L * 60 * 60000)], step.Through(4)) ? 1 : 0, 1, 1);
    var shared = new AtmosphereStorms(winds, tiles, seed);
    var both = new AtmosphereStorm[2][];
    Parallel.For(0, 2, n => both[n] = shared.Through(years - 1 - 10 * n));
    Shares("storms from two threads", Alike(whole, both[0]) && Alike([.. whole.Where(s => s.Start < 10L * 60 * 60000)], both[1]) ? 1 : 0, 1, 1);

    Time("storm sea and wind", () => new AtmosphereStormSea(winds));
    Time("storm births", () => new AtmosphereStormBirths(tiles, grid, sea));
    Time("storms, set up and 20 years", () => new AtmosphereStorms(winds, tiles, seed).Through(years - 1));
    Time("typhoon share at Taiwan", () => AtmosphereStormSite.Expected(whole, 121.2, 23.8));
    Time("typhoon year at Taiwan", () => AtmosphereStormSite.Year(whole, 121.2, 23.8, 7));
    long before = GC.GetTotalMemory(true);
    start = Stopwatch.GetTimestamp();
    var forty = new AtmosphereStorms(winds, tiles, seed);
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
    var storms = new AtmosphereStorms(new AtmosphereWinds(AtmosphereGrid.Build(tiles)), tiles, (int)Load($"{folder}/systems-{world}.bin")["seed"][0]);
    AtmosphereStorm[] found = storms.Through(19);
    bool ok = found.SelectMany(s => s.Path).All(f => double.IsFinite(f.Longitude + f.Latitude + f.WindMs + f.SizeDeg + f.Damp + f.East + f.North));
    failed |= !ok;
    Console.WriteLine($"{(ok ? "ok  " : "MISS")} {world} usable storms, {found.Length / 20.0:f1} a year, strongest {found.Select(s => s.Path.Max(f => f.WindMs)).DefaultIfEmpty().Max():f0} m/s");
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
if (args.Contains("everyday"))
{
    foreach (string world in new[] { "11-dev", "11-dev-earth30", "11-dev-earth40", "earth" })
        Everyday(world);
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
Draws();
foreach (string world in new[] { "11-dev", "11-dev-earth30", "11-dev-earth40", "earth" })
    Winds(world);
foreach (bool land in new[] { true, false })
    Plain(land);
Console.WriteLine(failed ? "FAILED" : "all matched");
return failed ? 1 : 0;
