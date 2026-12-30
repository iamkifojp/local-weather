// SPDX-License-Identifier: GPL-3.0-or-later
// Offline observations only. Compile the production climate files directly.
using PlanetsmithLocalWeather;
using static System.Math;

string PathInRun(string name) => Path.Combine(args[0], name);
using var file = new BinaryReader(File.OpenRead(PathInRun("sample.bin")));
double[] Read(int count)
{
    var data = new double[count];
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
var sea = Read(size).Select(v => v > 0).ToArray();
var tiles = new AtmosphereTiles(lon, lat, land, sea, height, winter, summer, Read(360), Read(360));
if (args.Length > 1 && args[1] == "passages")
{
    var ordinary = new AtmosphereSystems(new AtmosphereWinds(AtmosphereGrid.Build(tiles)), 0, WindRules.Frozen);
    PassageTrace.Write(ordinary, tiles, PathInRun("passages.csv"), args.Skip(2).Select(int.Parse));
    return;
}
var world = new AtmosphereWorld(tiles, 0, WindRules.Frozen);
var systems = world.PreviewSystems();
var winds = systems.Winds;
using (var grid = new BinaryWriter(File.Create(PathInRun("grid.bin"))))
    for (int d = 0; d < 4; d++)
    {
        var surface = winds.Dates[d].SurfaceWind;
        foreach (var field in new[] { surface.East, surface.North, winds.SeaChangeC[d] })
            foreach (double x in field)
                grid.Write(field == winds.SeaChangeC[d] ? x : x * AtmosphereWinds.SurfaceMs);
    }

using var output = File.CreateText(PathInRun("cities.csv"));
output.WriteLine("tile,hour,drag,steady,lows,regional,terrain,breeze,final,bearing,dip");
using var samples = File.CreateText(PathInRun("terrain.csv"));
samples.WriteLine("tile,regional,terrain,final");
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
    var local = new AtmosphereLocalWind(place, hill, near, WindRules.Frozen);
    var terrain = typeof(AtmosphereLocalWind).GetMethod("Terrain",
        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
        .CreateDelegate<Func<double, double, double, (double, double)>>(local);
    var usual = world.Expected(place);
    double drag = new GridSpot(lon[id], lat[id]).Of(winds.SurfaceDrag);
    bool city = index++ < 18;
    const int hours = AtmosphereSystems.YearHours;
    int years = city ? 10 : 3;
    double regional = 0, sheltered = 0, final = 0;
    for (int y = 0; y < years; y++)
    {
        int first = y * hours;
        var full = world.Year(place, usual, y, local);
        var air = SiteAir.Read(systems, systems.Between(first, first + hours), place, first, hours);
        var steady = city ? SiteAir.Read(systems, [], place, first, hours) : null;
        var lows = city ? SiteAir.Read(systems, systems.Between(first, first + hours).FindAll(s => s.IsLow), place, first, hours) : null;
        var weather = city ? AtmosphereWeather.Year(systems, place, y) : null;
        for (int h = 0; h < hours; h++)
        {
            double speed = air.WindMs[h], angle = air.WindFrom[h] * PI / 180;
            var (u, v) = double.IsNaN(angle) ? (0d, 0d) : terrain(-Sin(angle), -Cos(angle), speed);
            double t = Sqrt(u * u + v * v);
            var w = full[h];
            regional += speed;
            sheltered += t;
            final += w.LocalMs;
            if (!city) continue;
            double b = local.At(first + h, speed, air.WindFrom[h], w.Cover, weather!.UsualC[h]).Ms;
            output.WriteLine($"{id},{first+h},{drag},{steady!.WindMs[h]},{lows!.WindMs[h]},{speed},{t},{b},{w.LocalMs},{w.LocalFrom},{lows.Passing[h]}");
        }
    }
    int count = years * hours;
    if (!city) samples.WriteLine($"{id},{regional/count},{sheltered/count},{final/count}");
}
