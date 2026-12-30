// SPDX-License-Identifier: GPL-3.0-or-later
// Offline observations only. Six-hourly winds at three heights from the unchanged climate code, without terrain.
// Arguments: input binary, points file (lon lat per line), output binary, years.
using PlanetsmithLocalWeather;

using var file = new BinaryReader(File.OpenRead(args[0]));
double[] Read(int n)
{
    var d = new double[n];
    file.BaseStream.ReadExactly(System.Runtime.InteropServices.MemoryMarshal.AsBytes(d.AsSpan()));
    return d;
}
int size = file.ReadInt32();
double[] lon = Read(size), lat = Read(size), height = Read(size), winter = Read(size), summer = Read(size);
bool[] land = [.. Read(size).Select(v => v > 0)], sea = [.. Read(size).Select(v => v > 0)];
var tiles = new AtmosphereTiles(lon, lat, land, sea, height, winter, summer, Read(360), Read(360));
var systems = new AtmosphereSystems(new AtmosphereWinds(AtmosphereGrid.Build(tiles)), 0, WindRules.Frozen);
int hours = int.Parse(args[3]) * AtmosphereSystems.YearHours;
var all = systems.Between(0, hours);
using var output = new BinaryWriter(File.Create(args[2]));
foreach (string line in File.ReadLines(args[1]))
{
    var at = line.Split(' ').Select(double.Parse).ToArray();
    var place = new AtmospherePlace(at[0], at[1], 0, 0, 0, 1000, 1, 0, 0);
    foreach (var list in new[] { all, new List<MovingSystem>() })
    {
        var air = SiteAir.Read(systems, list, place, 0, hours);
        for (int h = 0; h < hours; h += 6)
        {
            double from = air.WindFrom[h] * Math.PI / 180;
            bool calm = double.IsNaN(from);
            output.Write(calm ? 0 : -Math.Sin(from) * air.WindMs[h]);
            output.Write(calm ? 0 : -Math.Cos(from) * air.WindMs[h]);
            output.Write(air.LowEast[h] * AtmosphereWinds.LowerMs);
            output.Write(air.LowNorth[h] * AtmosphereWinds.LowerMs);
            output.Write(air.HighEast[h] * AtmosphereWinds.UpperMs);
            output.Write(air.HighNorth[h] * AtmosphereWinds.UpperMs);
        }
    }
}
