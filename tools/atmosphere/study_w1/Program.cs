// SPDX-License-Identifier: GPL-3.0-or-later
// W1: winter cyclones on Earth cities and a default Planetsmith world, against the same planets without them. Offline.
// Marks: docs/atmosphere/w1-winter-cyclones.md. Optional argument: the chance to try instead of the game's.
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using PlanetsmithLocalWeather;

const string OutDir = ".local/atmosphere/w1";
const int EarthSeed = -1401110502, YearHours = AtmosphereSystems.YearHours, Years = 40;
var Inv = CultureInfo.InvariantCulture;
Directory.CreateDirectory(OutDir);
var clock = Stopwatch.StartNew();

static double[] ReadDoubles(BinaryReader r, int n)
{
    var data = new double[n];
    r.BaseStream.ReadExactly(MemoryMarshal.AsBytes(data.AsSpan()));
    return data;
}

static Dictionary<string, double[]> LoadKv(string path)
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

static (AtmosphereTiles Tiles, int Seed) LoadPlanetBin(string path)
{
    using var r = new BinaryReader(File.OpenRead(path));
    int n = r.ReadInt32(), seed = r.ReadInt32();
    var raw = new AtmosphereTiles(
        ReadDoubles(r, n), ReadDoubles(r, n),
        ReadDoubles(r, n).Select(x => x > 0).ToArray(),
        ReadDoubles(r, n).Select(x => x > 0).ToArray(),
        ReadDoubles(r, n), ReadDoubles(r, n), ReadDoubles(r, n),
        ReadDoubles(r, 360), ReadDoubles(r, 360));
    return (raw, seed);
}

static (AtmosphereTiles Tiles, List<(int Id, AtmospherePlace Place, int Hill, NearbyTile[] Near)> Sites) LoadSampleBin(string path)
{
    using var file = new BinaryReader(File.OpenRead(path));
    int size = file.ReadInt32();
    double[] lon = ReadDoubles(file, size), lat = ReadDoubles(file, size), height = ReadDoubles(file, size),
        winter = ReadDoubles(file, size), summer = ReadDoubles(file, size);
    bool[] land = [.. ReadDoubles(file, size).Select(v => v > 0)], ocean = [.. ReadDoubles(file, size).Select(v => v > 0)];
    var tiles = new AtmosphereTiles(lon, lat, land, ocean, height, winter, summer, ReadDoubles(file, 360), ReadDoubles(file, 360));
    var sites = new List<(int, AtmospherePlace, int, NearbyTile[])>();
    while (file.BaseStream.Position < file.BaseStream.Length)
    {
        int id = file.ReadInt32(), hill = file.ReadInt32();
        var p = ReadDoubles(file, 4);
        int n = file.ReadInt32();
        var near = new NearbyTile[n];
        for (int k = 0; k < n; k++)
        {
            int i = file.ReadInt32(), step = file.ReadInt32(), hills = file.ReadInt32();
            near[k] = new(lon[i], lat[i], height[i], hills, !land[i], winter[i], summer[i], step);
        }
        sites.Add((id, new(lon[id], lat[id], height[id], winter[id], summer[id], p[0], p[1], p[2], p[3]), hill, near));
    }
    return (tiles, sites);
}

static NearbyTile[] NearbyFromFlat(double[] x) =>
    [.. x.Chunk(8).Select(n => new NearbyTile(n[0], n[1], n[2], (int)n[3], n[4] > 0, n[5], n[6], (int)n[7]))];


static double At(List<double> v, double q) { if (v.Count == 0) return double.NaN; v.Sort(); return v[Math.Min(v.Count - 1, (int)(q * v.Count))]; }

var (tiles6c1, sampleSites) = LoadSampleBin(".local/atmosphere/6c2/sample.bin");
var cityNames6c1 = File.ReadLines(".local/atmosphere/6c1/cities_summary.csv")
    .Skip(1).Where(l => l.Length > 0).Select(l => l.Split(','))
    .ToDictionary(c => int.Parse(c[2], Inv), c => (Name: c[0], Split: c[1]));
var cities18 = sampleSites.Take(18).Select(s => (cityNames6c1[s.Id].Name, cityNames6c1[s.Id].Split, s.Id, s.Place, s.Hill, s.Near)).ToArray();
var (tiles11, seed11) = LoadPlanetBin(".local/atmosphere/6c5/11-dev.bin");
var sites11 = File.ReadLines(".local/atmosphere/6c5/weather/planets/11-dev-sites.csv").Skip(1).Select(l =>
{
    var a = l.Split(',');
    int id = int.Parse(a[0], Inv), hill = int.Parse(a[5], Inv);
    var parsed = a[6].Length == 0 ? [] : a[6].Split(';').Select(x => x.Split(':').Select(int.Parse).ToArray()).ToArray();
    var near = parsed.Select(x => new NearbyTile(tiles11.LongitudeDeg[x[1]], tiles11.LatitudeDeg[x[1]], tiles11.ElevationM[x[1]], x[2],
            !tiles11.IsLand[x[1]], tiles11.WinterC[x[1]], tiles11.SummerC[x[1]], x[0])).ToArray();
    bool besideMtn = parsed.Any(x => x[0] == 1 && x[2] >= 4);
    var place = new AtmospherePlace(tiles11.LongitudeDeg[id], tiles11.LatitudeDeg[id], tiles11.ElevationM[id],
        tiles11.WinterC[id], tiles11.SummerC[id],
        double.Parse(a[1], Inv), double.Parse(a[2], Inv), double.Parse(a[3], Inv), double.Parse(a[4], Inv));
    return (Id: id, Place: place, Hill: hill, Near: near, BesideMtn: besideMtn);
}).ToArray();

using var f4 = new BinaryReader(File.OpenRead(".local/atmosphere/4f/cities/corrected/corrected.bin"));
int n4 = f4.ReadInt32();
double[] lon4 = ReadDoubles(f4, n4), lat4 = ReadDoubles(f4, n4), elev4 = ReadDoubles(f4, n4), win4 = ReadDoubles(f4, n4), sum4 = ReadDoubles(f4, n4);
bool[] land4 = [.. ReadDoubles(f4, n4).Select(v => v > 0)], sea4 = [.. ReadDoubles(f4, n4).Select(v => v > 0)];
var tiles4f = new AtmosphereTiles(lon4, lat4, land4, sea4, elev4, win4, sum4, ReadDoubles(f4, 360), ReadDoubles(f4, 360));
string[] snow4fNames = ["Sapporo", "Halifax", "Berlin", "Harbin", "Beijing", "New York"];
var snowSites4f = snow4fNames.Select(name =>
{
    var r = LoadKv(Directory.GetFiles(".local/atmosphere/4a", $"local-earth-{name}-*.bin").Single());
    var p = r["place"];
    double plon = p[0] * Math.PI / 180, plat = p[1] * Math.PI / 180;
    double vx = Math.Cos(plat) * Math.Cos(plon), vy = Math.Cos(plat) * Math.Sin(plon), vz = Math.Sin(plat);
    int best = -1; double bestDot = -2;
    for (int i = 0; i < n4; i++)
    {
        if (!land4[i]) continue;
        double x = lon4[i] * Math.PI / 180, y = lat4[i] * Math.PI / 180;
        double dot = vx * Math.Cos(y) * Math.Cos(x) + vy * Math.Cos(y) * Math.Sin(x) + vz * Math.Sin(y);
        if (dot > bestDot) { bestDot = dot; best = i; }
    }
    return (Name: name, Place: new AtmospherePlace(lon4[best], lat4[best], elev4[best], win4[best], sum4[best], p[5], p[6], p[7], p[8]), Hill: (int)r["hills"][0], Near: NearbyFromFlat(r["near"]));
}).ToArray();


WindRules with = args.Length > 0 ? WindRules.Current with { Winter = double.Parse(args[0], Inv) } : WindRules.Current, without = with with { Winter = 0 };
var worlds = new AtmosphereWorld[6];
Parallel.For(0, 6, i => worlds[i] = new(i < 2 ? tiles6c1 : i < 4 ? tiles4f : tiles11, i < 2 ? EarthSeed : i < 4 ? 0 : seed11, i % 2 == 0 ? without : with));
for (int w = 0; w < 6; w += 2)
{
    AtmosphereStorm[] a = worlds[w].Storms(19), b = worlds[w + 1].Storms(19);
    bool same = a.Length == b.Length && a.Zip(b).All(p => p.First.Id == p.Second.Id && p.First.Death == p.Second.Death && p.First.Path.SequenceEqual(p.Second.Path));
    Console.WriteLine($"{(w == 0 ? "6c1" : w == 2 ? "4f" : "11-dev")} typhoons {a.Length}, identical {same}");
}

var systems = worlds.Select(w => w.PreviewSystems()).ToArray();
foreach (int w in new[] { 1, 5 })
{
    var picked = Enumerable.Range(0, Years).SelectMany(systems[w].BornIn).Where(s => s.Winter != null).ToArray();
    var fast = new List<double>(); var depth = new List<double>(); int sea = 0, tropics = 0;
    foreach (var s in picked)
    {
        double[] p = [.. s.Hours.Select((h, k) => s.PeakHpa * h.Strength + s.Winter!.Hpa[k])];
        fast.Add(Enumerable.Range(0, p.Length).Max(k => p[Math.Max(0, k - 24)] - p[k]));
        depth.Add(-p.Min());
        Direction at = s.Hours[Array.IndexOf(p, p.Min())].Centre;
        if (systems[w].Winds.Grid.Ocean[AtmosphereStormSea.CellAt(at.Longitude, at.Latitude)] >= .5) sea++;
        if (Math.Abs(at.Latitude) < 20) tropics++;
    }
    Console.WriteLine($"{(w == 1 ? "Earth" : "11-dev")}: {picked.Length / (double)Years:F1} a year, north {picked.Count(s => s.Hours[0].Centre.Latitude > 0) / (double)Years:F1}, " +
        $"deepest over sea {100.0 * sea / Math.Max(1, picked.Length):F0}%, within 20° {tropics}; 24 h deepening median {At(fast, .5):F1} P90 {At(fast, .9):F1}; total depth median {At(depth, .5):F1} max {At(depth, 1):F1} hPa");
}

Result Measure(int w, string name, AtmospherePlace place, int hill, NearbyTile[] near, int years, bool compare)
{
    var local = new AtmosphereLocalWind(place, hill, near);
    double expected = worlds[w].Expected(place);
    Direction site = Direction.At(place.LongitudeDeg, place.LatitudeDeg);
    int[] perYear = new int[years];
    List<double> peaks = [], hoursFelt = [], usualPeaks = [];
    double sumWith = 0, sumWithout = 0, top = 0; bool rain = true, far = true; int n = 0;
    var weather = new WeatherMoment[years][];
    var touched = new bool[years * YearHours];
    for (int y = 0; y < years; y++) weather[y] = worlds[w].Year(place, expected, y, local);
    foreach (MovingSystem s in systems[w].Between(0, years * YearHours - 1))
    {
        if (s.Winter is not { } winter) continue;
        int felt = 0; double most = 0, peak = 0; long when = 0;
        for (int k = 0; k < s.Hours.Length; k++)
        {
            long h = s.FirstHour + k;
            if (h < 0 || h >= years * YearHours) continue;
            double d = -winter.Hpa[k] * MovingSystem.Bowl(MovingSystem.Locate(s.Hours[k], site).Distance, winter.RadiusDeg).Share;
            if (d > 0) touched[h] = true;
            if (d > most) (most, when) = (d, h);
            if (d < 5) continue;
            felt++;
            WeatherMoment m = weather[h / YearHours][h % YearHours];
            if (!m.InTyphoon) peak = Math.Max(peak, m.LocalMs);
        }
        if (most < 5) continue;
        perYear[when / YearHours]++;
        peaks.Add(peak); hoursFelt.Add(felt); top = Math.Max(top, peak);
    }
    if (compare)
        for (int y = 0; y < years; y++)
        {
            WeatherMoment[] old = worlds[w - 1].Year(place, expected, y, local);
            double sumRainWith = 0, sumRainWithout = 0;
            for (int h = 0; h < YearHours; h++)
            {
                WeatherMoment a = old[h], b = weather[y][h];
                sumRainWithout += a.Mm;
                sumRainWith += b.Mm;
                far &= touched[y * YearHours + h] || a.WindMs == b.WindMs;
                (sumWith, sumWithout, n) = (sumWith + b.LocalMs, sumWithout + a.LocalMs, n + 1);
            }
            rain &= Math.Abs(sumRainWith - sumRainWithout) < .01;
            foreach (Passing p in AtmosphereWeather.Year(systems[w - 1], place, y).Passings)
            {
                long at = (long)p.Hour - (long)y * YearHours;
                double off = Math.Abs(at / 24.0 - (place.LatitudeDeg >= 0 ? 50 : 20));
                if (!p.System.IsLow || Math.Min(off, 60 - off) > 15 || at < 0 || at >= YearHours) continue;
                double peak = 0;
                for (long h = Math.Max(0, at - 12); h <= Math.Min(YearHours - 1, at + 12); h++)
                    if (!old[h].InTyphoon) peak = Math.Max(peak, old[h].LocalMs);
                usualPeaks.Add(peak);
            }
        }
    return new(name, perYear, peaks, hoursFelt, usualPeaks, top, n == 0 ? 0 : (sumWith - sumWithout) / n, rain, far);
}

var jobs = snowSites4f.Select(s => (W: 3, s.Name, s.Place, s.Hill, s.Near)).Concat(cities18.Select(c => (W: 1, c.Name, c.Place, c.Hill, c.Near))).ToArray();
var results = new Result[jobs.Length];
Parallel.For(0, jobs.Length, i => results[i] = Measure(jobs[i].W, (jobs[i].W == 3 ? "4f " : "6c1 ") + jobs[i].Name, jobs[i].Place, jobs[i].Hill, jobs[i].Near, Years, true));
Console.WriteLine($"yearly rain identical at all {results.Length}: {results.All(r => r.Rain)}; wind beyond reach identical: {results.All(r => r.Far)}");
Console.WriteLine("site               /yr  none 4+yr | hours med | peak med  p90  max | usual low med  ratio | gale%  25+% | mean change");
foreach (var r in results)
    Console.WriteLine($"{r.Name,-18}{r.PerYear.Average(),4:F2} {r.PerYear.Count(x => x == 0),5} {r.PerYear.Count(x => x >= 4),4} | {At(r.Hours, .5),9:F0} | {At(r.Peaks, .5),8:F1} {At(r.Peaks, .9),4:F1} {r.Top,4:F1} | " +
        $"{At(r.Usual, .5),13:F1} {At(r.Peaks, .5) / At(r.Usual, .5),6:F2} | {100.0 * r.Peaks.Count(p => p >= 17.5) / Math.Max(1, r.Peaks.Count),5:F0} {100.0 * r.Peaks.Count(p => p >= 25) / Math.Max(1, r.Peaks.Count),5:F1} | {r.Change,6:F3}");

// Whether the extra depth shows in the pressure at the site, and what happens in hours that also belong to a typhoon.
Parallel.For(0, jobs.Length, i =>
{
    var (w, name, place, hill, near) = jobs[i];
    var local = new AtmosphereLocalWind(place, hill, near);
    double expected = worlds[w].Expected(place), drop = 0, stormWith = 0, stormWithout = 0;
    int both = 0;
    for (int y = 0; y < Years; y++)
    {
        double[] a = AtmosphereWeather.Year(systems[w - 1], place, y).PressureHpa, b = AtmosphereWeather.Year(systems[w], place, y).PressureHpa;
        for (int h = 0; h < YearHours; h++) drop = Math.Max(drop, a[h] - b[h]);
        WeatherMoment[] old = worlds[w - 1].Year(place, expected, y, local), now = worlds[w].Year(place, expected, y, local);
        for (int h = 0; h < YearHours; h++)
            if (now[h].InTyphoon && now[h].WindMs != old[h].WindMs)
                (both, stormWith, stormWithout) = (both + 1, Math.Max(stormWith, now[h].LocalMs), Math.Max(stormWithout, old[h].LocalMs));
    }
    lock (clock)
        Console.WriteLine($"overlap {name,-18} largest pressure drop {drop,5:F1} hPa; typhoon hours changed {both / (double)Years,5:F1}/yr, highest {stormWith:F1} against {stormWithout:F1}");
});

var dev = new Result[sites11.Length];
Parallel.For(0, dev.Length, i => dev[i] = Measure(5, sites11[i].Id.ToString(Inv), sites11[i].Place, sites11[i].Hill, sites11[i].Near, 10, false));
void Group(string name, Func<int, bool> pick)
{
    int[] of = [.. Enumerable.Range(0, dev.Length).Where(pick)];
    List<double> all = [.. of.SelectMany(i => dev[i].Peaks)];
    if (of.Length > 0)
        Console.WriteLine($"11-dev {name,-24} sites {of.Length,3}  events/yr {of.Average(i => dev[i].PerYear.Average()):F2} most {of.Max(i => dev[i].PerYear.Average()):F1}  peak med {At(all, .5):F1} p90 {At(all, .9):F1} max {At(all, 1):F1}");
}
double Lat(int i) => Math.Abs(sites11[i].Place.LatitudeDeg);
Group("coast 30-60", i => Lat(i) is >= 30 and <= 60 && sites11[i].Place.Inland <= .15);
Group("inland 30-60", i => Lat(i) is >= 30 and <= 60 && sites11[i].Place.Inland > .15);
Group("beside mountains 30-60", i => Lat(i) is >= 30 and <= 60 && sites11[i].BesideMtn && sites11[i].Hill <= 2);
Group("within 15", i => Lat(i) < 15);
Group("beyond 60", i => Lat(i) > 60);
Console.WriteLine($"{clock.Elapsed.TotalSeconds:F0} s");

internal sealed record Result(string Name, int[] PerYear, List<double> Peaks, List<double> Hours, List<double> Usual, double Top, double Change, bool Rain, bool Far);
