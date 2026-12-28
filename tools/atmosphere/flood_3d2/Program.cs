// SPDX-License-Identifier: GPL-3.0-or-later
using System.Globalization;
using PlanetsmithLocalWeather;

// Which storms may flood a river, asked of 1.1's own StormFlood source.
const int Seed = -1401110502;
var c = CultureInfo.InvariantCulture;
void Answer(string kind, string city, ulong id, long arrival, float strength, int heavyHours, long peak, float moisture)
{
    float chance = strength >= TyphoonSchedule.Weakest
        ? StormFlood.Chance(StormType.Typhoon, default(StormRegionInputs) with { Moisture = moisture }, float.NaN, false, false, strength) : 0;
    Console.WriteLine(string.Create(c, $"{kind},{city},{id},{arrival},{strength},{heavyHours},{peak},{chance},{(StormFlood.Floods(id, chance) ? 1 : 0)}"));
}

Console.WriteLine("model,city,id,arrival,strength,heavy_hours,peak,chance,flood");
if (args is [var tiles, var cities])
{
    var calendar = new Calendar(tiles);
    var places = File.ReadLines(cities).Select(l => l.Split(',')).ToArray();
    for (int year = -1; year < 20; year++)
        foreach (var track in calendar.Tracks(Seed, year))
            foreach (var p in places)
                if (track.Project(double.Parse(p[1], c), double.Parse(p[2], c), double.Parse(p[3], c)) is { } pass)
                {
                    int hours = pass.Stages[StormFlood.PeakStage].Hours;
                    Answer("1.1", p[0], pass.Id, pass.Arrival, pass.Strength, hours, pass.Arrival + (5 * 2 + hours) * 1250L, float.Parse(p[4], c));
                }
}
else
    while (Console.ReadLine() is { } line)
    {
        var r = line.Split(',');
        Answer("new", r[0], ulong.Parse(r[1]), long.Parse(r[2]), float.Parse(r[3], c), int.Parse(r[4]), long.Parse(r[5]), float.Parse(r[6], c));
    }
