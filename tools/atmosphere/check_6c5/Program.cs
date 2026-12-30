// SPDX-License-Identifier: GPL-3.0-or-later
// Compare storm-only inputs. No game hooks or changes to everyday weather.
using PlanetsmithLocalWeather;
using System.Runtime.InteropServices;
using static System.Math;
using static PlanetsmithLocalWeather.AtmosphereGrid;

const string root = ".local/atmosphere/6c5";
using var winds = new StreamWriter($"{root}/winds.csv");
using var tracks = new StreamWriter($"{root}/tracks.csv");
winds.WriteLine("world,arm,layer,mean_speed_ms,vector_rmse_ms");
tracks.WriteLine("world,arm,storms,min_year,max_year,crossings,max_travel_ms,max_wind_ms,alive48,west48_pct");
AtmosphereWinds? reference = null;
foreach (string name in new[] { "era5", "real", "11-dev", "parity-beta" })
{
    using var file = new BinaryReader(File.OpenRead($"{root}/{name}.bin"));
    double[] Read(int count)
    {
        var values = new double[count];
        file.BaseStream.ReadExactly(MemoryMarshal.AsBytes(values.AsSpan()));
        return values;
    }
    int n = file.ReadInt32(), seed = file.ReadInt32();
    var raw = new AtmosphereTiles(Read(n), Read(n), Read(n).Select(x => x > 0).ToArray(),
        Read(n).Select(x => x > 0).ToArray(), Read(n), Read(n), Read(n), Read(360), Read(360));
    var adjusted = raw with { WinterC = Read(n), SummerC = Read(n) };
    if (file.BaseStream.Position != file.BaseStream.Length) throw new InvalidDataException(name);
    Compare("raw", raw);
    if (name != "era5") Compare("trial", adjusted);

    void Compare(string arm, AtmosphereTiles tiles)
    {
        var w = new AtmosphereWinds(Build(tiles), WindRules.Current.LevelSea);
        reference ??= w;
        void Layer(string layer, Func<WindDate, WindField> field, double scale)
        {
            double speed = 0, error = 0, weight = 0;
            foreach (var (date, baseline) in w.Dates.Zip(reference.Dates))
            {
                var a = field(date);
                var b = field(baseline);
                for (int k = 0; k < Cells; k++)
                {
                    double lat = (k / Columns + .5) * CellDeg - 90;
                    if (Abs(lat) > 25) continue;
                    double area = Cos(lat * PI / 180);
                    speed += area * double.Hypot(a.East[k], a.North[k]);
                    error += area * (Pow(a.East[k] - b.East[k], 2) + Pow(a.North[k] - b.North[k], 2));
                    weight += area;
                }
            }
            // Longitude-by-longitude error is meaningful only with the same geography.
            string rms = name is "era5" or "real" ? $"{scale * Sqrt(error / weight):F5}" : "";
            winds.WriteLine($"{name},{arm},{layer},{scale * speed / weight:F5},{rms}");
        }
        Layer("surface", d => d.SurfaceWind, AtmosphereWinds.SurfaceMs);
        Layer("lower", d => d.LowerWind, AtmosphereWinds.LowerMs);
        Layer("upper", d => d.UpperWind, AtmosphereWinds.UpperMs);
        var storms = new AtmosphereStorms(w, tiles, seed).Through(19);
        int[] counts = new int[20];
        int crossings = 0, alive = 0, west = 0;
        double travel = 0, peak = 0;
        using var paths = new StreamWriter($"{root}/{name}-{arm}.csv");
        paths.WriteLine("id,tick,lon,lat,wind_ms");
        foreach (var storm in storms)
        {
            counts[storm.Start / (AtmosphereStorm.Hour * 1440L)]++;
            var first = storm.Path[0];
            bool crossed = false;
            foreach (var f in storm.Path.Take(storm.Shown))
            {
                if (!double.IsFinite(f.Longitude + f.Latitude + f.East + f.North + f.WindMs + f.SizeDeg + f.Damp))
                    throw new InvalidDataException($"{name} {arm} storm {storm.Id}");
                crossed |= first.Latitude * f.Latitude < 0;
                peak = Max(peak, f.WindMs);
                travel = Max(travel, double.Hypot(f.East, f.North));
                if (f.Tick - storm.Start == 48L * AtmosphereStorm.Hour)
                {
                    alive++;
                    if (IEEERemainder(f.Longitude - first.Longitude, 360) < 0) west++;
                }
                paths.WriteLine($"{storm.Id},{f.Tick},{f.Longitude:F5},{f.Latitude:F5},{f.WindMs:F4}");
            }
            if (crossed) crossings++;
        }
        string row = $"{name},{arm},{storms.Length},{counts.Min()},{counts.Max()},{crossings},{travel:F3},{peak:F3},{alive},{100.0 * west / Max(1, alive):F2}";
        tracks.WriteLine(row);
        Console.WriteLine(row);
    }
}
