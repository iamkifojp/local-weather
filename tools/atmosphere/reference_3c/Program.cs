// SPDX-License-Identifier: GPL-3.0-or-later
using PlanetsmithLocalWeather;
using static PlanetsmithLocalWeather.StormSchedule;

if (args[0] == "earth")
{
    var map = new TyphoonSurface(0.4957625 / 100 * 180 / Math.PI);
    foreach (var line in File.ReadLines(args[1]))
    {
        var r = line.Split(',');
        double x = double.Parse(r[0]), y = double.Parse(r[1]);
        if (r[2] == "L") map.AddLand(x, y);
        else map.AddOcean(x, y, float.Parse(r[3]), float.Parse(r[4]));
    }
    foreach (var line in File.ReadLines(args[2]))
    {
        var r = line.Split(',');
        int source = int.Parse(r[0]);
        long tick = long.Parse(r[1]);
        double x = double.Parse(r[2]), y = double.Parse(r[3]);
        var d = new Draws(-1401110502, source, tick / Day, StormType.Typhoon, 0);
        d.Next();
        d.Ticks(0, Day - 1);
        var t = new TyphoonTrack(d.Id, source, tick, x, y, map.TurnWest(x,y,d.Next()),
            6+4*d.Next(), .65+.35*d.Next(), float.Parse(r[4]), 1.5+d.Next(), map);
        for (long h = tick; h <= t.EndTick; h += 6 * Hour)
        {
            var c = t.CentreAt(h);
            if (c is null) break;
            Console.WriteLine($"{source},{h},{c.Value.Longitude},{c.Value.Belt},{c.Value.Strength}");
        }
    }
    return;
}

using var rolls = File.CreateText(args[0]);
rolls.WriteLine("world,id,source,start,end,tick,lon,lat,belt,strength,residual,flag,spaced,naturalEnd");
Console.WriteLine("world,id,source,start,end,tick,lon,lat,belt,strength,residual,flag");
foreach (string path in args.Skip(1))
{
    string name = Path.GetFileNameWithoutExtension(path).Replace("full-local-weather-", "");
    var forward = new Calendar(path);
    foreach (var row in forward.Comparison(name)) rolls.WriteLine(row);
    var years = Enumerable.Range(-1,21);
    var rows = years.ToDictionary(y => y, y => forward.Rows(name,y).ToArray());
    var reverse = new Calendar(path);
    foreach (int y in years.Reverse())
        if (!rows[y].SequenceEqual(reverse.Rows(name,y))) throw new InvalidDataException("Cold rebuild");
    foreach (int y in years)
        foreach (var row in rows[y]) Console.WriteLine(row);
}
