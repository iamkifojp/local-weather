// SPDX-License-Identifier: GPL-3.0-or-later
// Replay the saved 4F-1 climate through the same local wind rules as LiveAtmosphere.
using PlanetsmithLocalWeather;

using var file = new BinaryReader(File.OpenRead(args[0]));
double[] Read(int size)
{
    var data = new double[size];
    file.BaseStream.ReadExactly(System.Runtime.InteropServices.MemoryMarshal.AsBytes(data.AsSpan()));
    return data;
}
int size = file.ReadInt32(), seed = file.ReadInt32(), id = file.ReadInt32();
var lon = Read(size);
var lat = Read(size);
var height = Read(size);
var winter = Read(size);
var summer = Read(size);
var land = Read(size).Select(v => v > 0).ToArray();
var sea = Read(size).Select(v => v > 0).ToArray();
var tiles = new AtmosphereTiles(lon, lat, land, sea, height, winter, summer, Read(360), Read(360));
var p = Read(5);
var place = new AtmospherePlace(lon[id], lat[id], height[id], winter[id], summer[id], p[0], p[1], p[2], p[3]);
List<NearbyTile> near = [];
while (file.BaseStream.Position < file.BaseStream.Length)
{
    int i = file.ReadInt32(), step = file.ReadInt32(), hills = file.ReadInt32();
    near.Add(new(lon[i], lat[i], height[i], hills, !land[i], winter[i], summer[i], step));
}
var local = new AtmosphereLocalWind(place, (int)p[4], near);
var world = new AtmosphereWorld(tiles, seed);
var usual = world.Expected(place);
var source = new Replay([..world.Year(place, usual, 0, local), ..world.Year(place, usual, 1, local)]);
using var output = File.CreateText(args[2]);
output.WriteLine("tick,ms,from");
foreach (var line in File.ReadLines(args[1]).Skip(1))
{
    int tick = int.Parse(line.Split(',')[0]);
    var sample = source.At(tick - 1);
    output.WriteLine($"{tick},{sample.LocalMs:R},{sample.LocalFrom:R}");
}

sealed class Replay(WeatherMoment[] hours) : WeatherSource
{
    protected override bool Has(long h) => h >= 0 && h < hours.Length;
    protected override WeatherMoment Get(long h) => hours[h];
}
