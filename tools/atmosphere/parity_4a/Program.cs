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
Draws();
foreach (string world in new[] { "11-dev", "11-dev-earth30", "11-dev-earth40", "earth" })
    Winds(world);
foreach (bool land in new[] { true, false })
    Plain(land);
Console.WriteLine(failed ? "FAILED" : "all matched");
return failed ? 1 : 0;
