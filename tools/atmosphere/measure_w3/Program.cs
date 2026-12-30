// SPDX-License-Identifier: GPL-3.0-or-later
// W3: how often a winter storm, its warning and each early sign reach a colony. Prints numbers only. Offline.
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using PlanetsmithLocalWeather;

const int EarthSeed = -1401110502, Years = 20;
var Inv = CultureInfo.InvariantCulture;
static double[] ReadDoubles(BinaryReader r, int n)
{
    var data = new double[n];
    r.BaseStream.ReadExactly(MemoryMarshal.AsBytes(data.AsSpan()));
    return data;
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
var (tiles6c1, sampleSites) = LoadSampleBin(".local/atmosphere/6c2/sample.bin");
var cityNames6c1 = File.ReadLines(".local/atmosphere/6c1/cities_summary.csv")
    .Skip(1).Where(l => l.Length > 0).Select(l => l.Split(','))
    .ToDictionary(c => int.Parse(c[2], Inv), c => (Name: c[0], Split: c[1]));
var cities18 = sampleSites.Take(18).Select(s => (cityNames6c1[s.Id].Name, s.Place, s.Hill, s.Near)).ToArray();
var world = new AtmosphereWorld(tiles6c1, EarthSeed);
Console.WriteLine($"{"site",-16} /yr  12h+  hours  gap  | streaks halo sunrise  any | blizz heavy snow rain dry | peak m/s");
var rows = new string[cities18.Length];
Parallel.For(0, cities18.Length, j =>
{
    var (name, place, hill, near) = cities18[j];
    var planet = world.Preview();
    var local = new AtmosphereLocalWind(place, hill, near);
    var storm = new StormPlace((float)place.Dampness, (float)place.Inland, (float)place.Monsoon, (float)place.LatitudeDeg);
    double usual = planet.Expected(place);
    WeatherMoment[] all = [.. Enumerable.Range(0, Years).SelectMany(y => planet.Year(place, usual, y, local))];
    var visits = new List<(WinterPassage P, int From, int To)>();
    for (int h = 0; h < all.Length; h++)
        if (all[h].Winter is { } p)
        {
            int k = visits.FindIndex(v => v.P.Id == p.Id);
            if (k < 0) visits.Add((p, h, h));
            else visits[k] = visits[k] with { To = h };
        }
    int warned = 0, streaks = 0, halo = 0, sunrise = 0, any = 0, blizzard = 0, heavy = 0, snow = 0, rain = 0, dry = 0;
    var gusts = new List<float>();
    var cover = new List<int>();
    var gaps = new List<int>();
    for (int n = 0; n < visits.Count; n++)
    {
        var (p, from, to) = visits[n];
        cover.Add(to - from + 1);
        if (n > 0) gaps.Add(from - visits[n - 1].To);
        if (from - p.Track.System.BirthHour >= 12) warned++;
        bool Day(int h) => h >= 0 && all[h].Sun > .02;
        bool Open(int h) => h >= 0 && h >= p.Track.System.BirthHour && all[h].Falling == FallingKind.None && all[h].Low < .6f && !all[h].InTyphoon;
        bool s = false, r = false, d = false;
        for (int lead = 36; lead > 12; lead--)
        {
            int h = from - lead;
            if (!Open(h)) continue;
            CloudType high = CloudTypes.High(all[h]);
            if (lead > 24 && Day(h) && high is CloudType.Cirrus or CloudType.Cirrocumulus or CloudType.Cirrostratus) s = true;
            if (lead <= 24 && high == CloudType.Cirrostratus) r = true;
            if (lead <= 24 && !Day(h) && Day(h + 1) && CloudTypes.Middle(all[h]) != CloudType.Altostratus) d = true;
        }
        if (s) streaks++;
        if (r) halo++;
        if (d) sunrise++;
        if (s || r || d) any++;
        HourKind worst = HourKind.Dry;
        float peak = 0;
        for (int h = from; h <= to; h++)
        {
            if (all[h].Winter?.Id != p.Id) continue;
            HourKind kind = SiteClimate.Kind(all[h], storm, all[h].Falling == FallingKind.Snow ? 0 : 5, false, false);
            if (kind > worst) worst = kind;
            peak = Math.Max(peak, all[h].LocalMs);
        }
        gusts.Add(peak);
        if (worst == HourKind.Blizzard) blizzard++;
        else if (worst == HourKind.HeavySnow) heavy++;
        else if (worst == HourKind.Snow) snow++;
        else if (worst == HourKind.Dry) dry++;
        else rain++;
    }
    gusts.Sort(); cover.Sort(); gaps.Sort();
    double each = Math.Max(1, visits.Count);
    string Pc(int x) => (100 * x / each).ToString("F0", Inv) + "%";
    rows[j] = $"{name,-16} {visits.Count / (double)Years,4:F1} {Pc(warned),4} {(cover.Count > 0 ? cover[cover.Count / 2] : 0),5} {(gaps.Count > 0 ? gaps[gaps.Count / 2] : 0),5} | {Pc(streaks),6} {Pc(halo),5} {Pc(sunrise),6} {Pc(any),5} | {Pc(blizzard),5} {Pc(heavy),5} {Pc(snow),4} {Pc(rain),4} {Pc(dry),4} | {(gusts.Count > 0 ? gusts[gusts.Count / 2] : 0):F0} median, {(gusts.Count > 0 ? gusts[^1] : 0):F0} most";
});
foreach (string row in rows) Console.WriteLine(row);
