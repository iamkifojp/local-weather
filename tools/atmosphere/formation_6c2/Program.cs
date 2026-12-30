// SPDX-License-Identifier: GPL-3.0-or-later
// Compiled only in .local by prepare.py. Each arm starts with empty system caches.
using PlanetsmithLocalWeather;

using var file = new BinaryReader(File.OpenRead("../sample.bin"));
double[] Read(int n)
{
    var data = new double[n];
    file.BaseStream.ReadExactly(System.Runtime.InteropServices.MemoryMarshal.AsBytes(data.AsSpan()));
    return data;
}
int size = file.ReadInt32();
var lon = Read(size);
var lat = Read(size);
var height = Read(size);
var winter = Read(size);
var summer = Read(size);
var land = Read(size).Select(v => v > 0).ToArray();
var ocean = Read(size).Select(v => v > 0).ToArray();
var tiles = new AtmosphereTiles(lon, lat, land, ocean, height, winter, summer, Read(360), Read(360));
var ids = File.ReadLines("ids.txt").Select(int.Parse).ToHashSet();
var sites = new List<(int id, AtmospherePlace place, AtmosphereLocalWind local, bool city)>();
int index = 0;
while (file.BaseStream.Position < file.BaseStream.Length)
{
    int id = file.ReadInt32(), hill = file.ReadInt32();
    var p = Read(4);
    var place = new AtmospherePlace(lon[id], lat[id], height[id], winter[id], summer[id], p[0], p[1], p[2], p[3]);
    List<NearbyTile> near = [];
    int n = file.ReadInt32();
    for (int k = 0; k < n; k++)
    {
        int i = file.ReadInt32(), step = file.ReadInt32(), hills = file.ReadInt32();
        near.Add(new(lon[i], lat[i], height[i], hills, !land[i], winter[i], summer[i], step));
    }
    bool city = index++ < 18;
    if (!city || ids.Contains(id))
        sites.Add((id, place, new AtmosphereLocalWind(place, hill, near, WindRules.Frozen), city));
}
var winds = new AtmosphereWinds(AtmosphereGrid.Build(tiles));
const int hours = AtmosphereSystems.YearHours;
bool combined = args.Contains("combined");
string prefix = combined ? "combined-" : "";
using var crossings = File.CreateText(prefix + "crossings.csv");
crossings.WriteLine("arm,seed,tile,city,lat,at,begin,end,low,front");
using var series = new BinaryWriter(File.Create(prefix + "hourly.bin"));
using var keys = File.CreateText(prefix + "keys.csv");
keys.WriteLine("arm,seed,tile");
foreach (var arm in combined ? new[] {"twiceSlow", "twiceDepth"} : new[] {"base", "twice", "four", "depth", "life", "slow"})
{
    Trial.Birth = arm.StartsWith("twice", StringComparison.Ordinal) ? 2 : arm == "four" ? 4 : 1;
    Trial.Depth = arm is "depth" or "twiceDepth" ? 1.5 : 1;
    Trial.Life = arm == "life" ? 1.5 : 1;
    Trial.Motion = arm is "slow" or "twiceSlow" ? 2.0 / 3 : 1;
    for (int seed = 0; seed < 3; seed++)
    {
        var sys = new AtmosphereSystems(winds, seed, WindRules.Frozen);
        var all = sys.Between(0, 10 * hours);
        Console.WriteLine($"{arm} {seed} births {all.Count(s => s.BirthHour >= 0 && s.BirthHour < 10 * hours)}");
        foreach (var (id, place, local, city) in sites)
        {
            if (!city && (seed != 0 || arm is not ("base" or "twice" or "four"))) continue;
            foreach (var p in AtmosphereWeather.Passings(all, place, 0, 10 * hours))
                crossings.WriteLine($"{arm},{seed},{id},{(city?1:0)},{lat[id]},{p.Hour},{p.ApproachHour},{p.ClearingHour},{(p.System.IsLow?1:0)},{(p.ColdFront.HasValue || p.WarmFront.HasValue ? 1:0)}");
            if (!city) continue;
            keys.WriteLine($"{arm},{seed},{id}");
            for (int year = 0; year < 10; year++)
            {
                var weather = AtmosphereWeather.Year(sys, place, year);
                var steady = SiteAir.Read(sys, [], place, year * hours, hours);
                for (int h = 0; h < hours; h++)
                {
                    var wind = local.At(year * hours + h, weather.WindMs[h], weather.WindFrom[h], weather.Sky.Cover[h], weather.UsualC[h]);
                    series.Write(weather.WindMs[h]);
                    series.Write(steady.WindMs[h]);
                    series.Write(wind.Ms);
                    series.Write(weather.RainMm[h]);
                    series.Write(weather.PressureHpa[h]);
                }
            }
        }
    }
}
static class Trial
{
    public static double Birth, Depth, Life, Motion;
}
