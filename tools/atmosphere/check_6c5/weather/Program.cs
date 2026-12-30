// SPDX-License-Identifier: GPL-3.0-or-later
using PlanetsmithLocalWeather;
using System.Runtime.InteropServices;

const string root = ".local/atmosphere/6c5", output = root + "/weather";
double[] Read(BinaryReader reader, int n)
{
    var values = new double[n];
    reader.BaseStream.ReadExactly(MemoryMarshal.AsBytes(values.AsSpan()));
    return values;
}

(AtmosphereTiles Raw, AtmosphereTiles Trial, int Seed) Load(string name)
{
    using var r = new BinaryReader(File.OpenRead($"{root}/{name}.bin"));
    int n = r.ReadInt32(), seed = r.ReadInt32();
    var raw = new AtmosphereTiles(Read(r, n), Read(r, n), Read(r, n).Select(x => x > 0).ToArray(),
        Read(r, n).Select(x => x > 0).ToArray(), Read(r, n), Read(r, n), Read(r, n), Read(r, 360), Read(r, 360));
    return (raw, raw with { WinterC = Read(r, n), SummerC = Read(r, n) }, seed);
}

void Tracks(string label, AtmosphereTiles tiles, int seed, AtmosphereTiles? steering = null)
{
    var storms = new AtmosphereStorms(new(AtmosphereGrid.Build(tiles)), tiles, seed);
    if (steering != null) storms.Steering = new(new AtmosphereWinds(AtmosphereGrid.Build(steering)));
    using var f = new StreamWriter($"{output}/{label}.csv");
    f.WriteLine("id,tick,lon,lat,wind_ms,land,travel");
    foreach (var s in storms.Through(19))
        foreach (var fix in s.Path.Take(s.Shown))
        {
            if (!double.IsFinite(fix.Longitude + fix.Latitude + fix.WindMs + fix.East + fix.North + fix.Damp + fix.SizeDeg + fix.Land))
                throw new InvalidDataException($"{label} {s.Id}");
            f.WriteLine($"{s.Id},{fix.Tick},{fix.Longitude:F5},{fix.Latitude:F5},{fix.WindMs:F4},{fix.Land},{double.Hypot(fix.East, fix.North)}");
        }
    Console.WriteLine(label);
}

foreach (var name in new[] { "real", "11-dev", "parity-beta" })
{
    var (raw, trial, seed) = Load(name);
    Tracks(name + "-steer", raw, seed, trial);
}

var (earth, _, earthSeed) = Load("real");
using var fields = new BinaryReader(File.OpenRead($"{output}/regional.bin"));
int size = earth.LatitudeDeg.Length;
var regional = earth with { WinterC = Read(fields, size), SummerC = Read(fields, size) };
Tracks("real-regional", regional, earthSeed);

using var rows = new StreamWriter($"{output}/cities.csv");
rows.WriteLine("arm,tile,mean_ms,below_3_pct,at_least_5_pct,p95_ms,rain_mm,snow_hours,wet_hours,winter_c,summer_c");
foreach (var (name, tiles) in new[] { ("raw", earth), ("regional", regional), ("era5", Load("era5").Raw) })
{
    var world = new AtmosphereWorld(tiles, earthSeed);
    var sites = File.ReadLines($"{output}/{name}-sites.csv").Select(l => l.Split(','))
        .ToDictionary(a => int.Parse(a[0]), a => a.Skip(1).Select(double.Parse).ToArray());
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
        var hours = Enumerable.Range(0, 10).SelectMany(y => world.Year(place, expected, y, local)).ToArray();
        double[] speeds = hours.Select(h => (double)h.LocalMs).Order().ToArray();
        double calm = 100d * speeds.Count(v => v < 3) / speeds.Length;
        double strong = 100d * speeds.Count(v => v >= 5) / speeds.Length;
        double rain = hours.Sum(h => (double)h.Mm) / 10;
        double snow = hours.Count(h => h.Falling == FallingKind.Snow) / 10d;
        double wet = hours.Count(h => h.Mm > 0) / 10d;
        rows.WriteLine($"{name},{i},{speeds.Average()},{calm},{strong},{speeds[(int)(.95 * speeds.Length)]},{rain},{snow},{wet},{place.WinterC},{place.SummerC}");
    }
    Console.WriteLine($"{name} cities");
}
