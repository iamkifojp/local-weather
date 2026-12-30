// SPDX-License-Identifier: GPL-3.0-or-later
// W2: winter cyclone local weather (fronts, warm-sector break, squall, poleward wrap-around shield, offshore tracking, SH mirror, typhoon overlap).
// Marks: docs/atmosphere/w2-local-weather.md. Offline only.
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using PlanetsmithLocalWeather;

const string OutDir = ".local/atmosphere/w2";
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

static double At(List<double> v, double q)
{
    if (v.Count == 0) return double.NaN;
    v.Sort();
    return v[Math.Min(v.Count - 1, (int)(q * v.Count))];
}

var (tiles6c1, sampleSites) = LoadSampleBin(".local/atmosphere/6c2/sample.bin");
var cityNames6c1 = File.ReadLines(".local/atmosphere/6c1/cities_summary.csv")
    .Skip(1).Where(l => l.Length > 0).Select(l => l.Split(','))
    .ToDictionary(c => int.Parse(c[2], Inv), c => (Name: c[0], Split: c[1]));
var cities18 = sampleSites.Take(18).Select(s => (cityNames6c1[s.Id].Name, s.Place, s.Hill, s.Near)).ToArray();

var (tiles11, seed11) = LoadPlanetBin(".local/atmosphere/6c5/11-dev.bin");
var sites11 = File.ReadLines(".local/atmosphere/6c5/weather/planets/11-dev-sites.csv").Skip(1).Select(l =>
{
    var a = l.Split(',');
    int id = int.Parse(a[0], Inv), hill = int.Parse(a[5], Inv);
    var parsed = a[6].Length == 0 ? [] : a[6].Split(';').Select(x => x.Split(':').Select(int.Parse).ToArray()).ToArray();
    var near = parsed.Select(x => new NearbyTile(tiles11.LongitudeDeg[x[1]], tiles11.LatitudeDeg[x[1]], tiles11.ElevationM[x[1]], x[2],
            !tiles11.IsLand[x[1]], tiles11.WinterC[x[1]], tiles11.SummerC[x[1]], x[0])).ToArray();
    var place = new AtmospherePlace(tiles11.LongitudeDeg[id], tiles11.LatitudeDeg[id], tiles11.ElevationM[id],
        tiles11.WinterC[id], tiles11.SummerC[id],
        double.Parse(a[1], Inv), double.Parse(a[2], Inv), double.Parse(a[3], Inv), double.Parse(a[4], Inv));
    return (Id: id, Place: place, Hill: hill, Near: near);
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

WindRules with = WindRules.Current, without = with with { Winter = 0 };
var worlds = new AtmosphereWorld[6];
Parallel.For(0, 6, i => worlds[i] = new(i < 2 ? tiles6c1 : i < 4 ? tiles4f : tiles11, i < 2 ? EarthSeed : i < 4 ? 0 : seed11, i % 2 == 0 ? without : with));
var systems = worlds.Select(w => w.PreviewSystems()).ToArray();

// Mark 1: Typhoon tracks & winds (20 yr, 3 planets)
Console.WriteLine("=== Mark 1: Typhoon tracks (20 yr) ===");
int[] expectedCounts = [1388, 1339, 1001];
for (int w = 0; w < 6; w += 2)
{
    AtmosphereStorm[] a = worlds[w].Storms(19), b = worlds[w + 1].Storms(19);
    bool same = a.Length == b.Length && a.Zip(b).All(p => p.First.Id == p.Second.Id && p.First.Death == p.Second.Death && p.First.Path.SequenceEqual(p.Second.Path));
    string label = w == 0 ? "6c1" : w == 2 ? "4f" : "11-dev";
    Console.WriteLine($"{label,-8} count {a.Length} (expected {expectedCounts[w / 2]}), identical {same}");
}

// Helper: analyze one site across `years`
var jobs = snowSites4f.Select(s => (W: 3, Name: "4f " + s.Name, Bare: s.Name, s.Place, s.Hill, s.Near))
    .Concat(cities18.Select(c => (W: 1, Name: "6c1 " + c.Name, Bare: c.Name, c.Place, c.Hill, c.Near))).ToArray();

var cityStats = new CityResult[jobs.Length];
Parallel.For(0, jobs.Length, j =>
{
    var (w, name, bare, place, hill, near) = jobs[j];
    var local = new AtmosphereLocalWind(place, hill, near);
    var stormPlace = new StormPlace((float)place.Dampness, (float)place.Inland, (float)place.Monsoon, (float)place.LatitudeDeg);
    double expected = worlds[w].Expected(place);
    Direction site = Direction.At(place.LongitudeDeg, place.LatitudeDeg);

    double maxOrdYearDiff = 0, combSumWith = 0, combSumWithout = 0;
    bool farWindSame = true;
    int ordWetWith = 0, ordWetWithout = 0;
    int winterHours = 0, whiteoutWith = 0, whiteoutWithout = 0;
    int overlapTyphoonWinter = 0, badInWinterInTyphoon = 0;
    int eqCount = 0, eqWarmBeforeCold = 0, eqSqualls = 0;
    int polCount = 0, polFreezing = 0, polHeavySnow = 0;
    int offCount = 0, off5mm = 0;
    List<double> eqWarmRise = [], eqBreakRatio = [], eqColdDrop = [];
    List<double> polWarmJump = [], polWetHours = [];
    List<double> offEqWet = [], offPolWet = [], offEqMm = [], offPolMm = [];

    var oldOrd = new SiteWeather[Years];
    var newOrd = new SiteWeather[Years];
    var oldComb = new WeatherMoment[Years][];
    var newComb = new WeatherMoment[Years][];
    var touched = new bool[Years * YearHours];

    for (int y = 0; y < Years; y++)
    {
        oldOrd[y] = AtmosphereWeather.Year(systems[w - 1], place, y);
        newOrd[y] = AtmosphereWeather.Year(systems[w], place, y);
        oldComb[y] = worlds[w - 1].Year(place, expected, y, local);
        newComb[y] = worlds[w].Year(place, expected, y, local);

        double oSum = oldOrd[y].RainMm.Sum(), nSum = newOrd[y].RainMm.Sum();
        maxOrdYearDiff = Math.Max(maxOrdYearDiff, Math.Abs(nSum - oSum));
        for (int h = 0; h < YearHours; h++)
        {
            combSumWithout += oldComb[y][h].Mm;
            combSumWith += newComb[y][h].Mm;
            if (oldOrd[y].RainMm[h] > 0) ordWetWithout++;
            if (newOrd[y].RainMm[h] > 0) ordWetWith++;

            double day = h / 24.0;
            double off = Math.Abs(day - (place.LatitudeDeg >= 0 ? 50 : 20));
            bool inWinterSeason = Math.Min(off, 60 - off) <= 15;
            if (inWinterSeason)
            {
                winterHours++;
                float tcOld = (float)(oldOrd[y].UsualC[h] + oldOrd[y].ChangeC[h]);
                float tcNew = (float)(newOrd[y].UsualC[h] + newOrd[y].ChangeC[h]);
                var lkOld = StormLooks.Of(oldComb[y][h], WeatherTransitions.ResolveFalling(oldComb[y][h].Falling, tcOld), stormPlace, tcOld, false, false);
                var lkNew = StormLooks.Of(newComb[y][h], WeatherTransitions.ResolveFalling(newComb[y][h].Falling, tcNew), stormPlace, tcNew, false, false);
                if (lkOld.Weather == StormWeather.SnowHard && oldComb[y][h].LocalMs >= StormLooks.WhiteoutMs) whiteoutWithout++;
                if (lkNew.Weather == StormWeather.SnowHard && newComb[y][h].LocalMs >= StormLooks.WhiteoutMs) whiteoutWith++;
            }
            if (newComb[y][h].InTyphoon && newComb[y][h].InWinter) badInWinterInTyphoon++;
            if (newComb[y][h].InTyphoon && newOrd[y].WinterDropHpa[h] >= 5) overlapTyphoonWinter++;
        }
    }

    var allWinter = systems[w].Between(0, Years * YearHours - 1).Where(s => s.Winter != null).ToList();
    foreach (MovingSystem s in allWinter)
    {
        var winter = s.Winter!;
        for (int k = 0; k < s.Hours.Length; k++)
        {
            long h = s.FirstHour + k;
            if (h < 0 || h >= Years * YearHours) continue;
            var pos = MovingSystem.Locate(s.Hours[k], site);
            if (winter.Hpa[k] < 0 && pos.Distance <= winter.RadiusDeg + 2 * MovingSystem.WarmHalfWidth)
                touched[h] = true;
        }

        // Find closest approach while deepened (extra drop at centre >= 5 hPa).
        int bestK = -1; double bestD = 999, peakExtra = 0;
        for (int k = 0; k < s.Hours.Length; k++)
        {
            long h = s.FirstHour + k;
            if (h < 0 || h >= Years * YearHours) continue;
            if (-winter.Hpa[k] < 5) continue;
            var pos = MovingSystem.Locate(s.Hours[k], site);
            double extra = -winter.Hpa[k] * MovingSystem.Bowl(pos.Distance, winter.RadiusDeg).Share;
            peakExtra = Math.Max(peakExtra, extra);
            if (pos.Distance < bestD) { bestD = pos.Distance; bestK = k; }
        }
        if (bestK < 0 || bestD > 14.0) continue;

        long centerH = s.FirstHour + bestK;
        var bestPos = MovingSystem.Locate(s.Hours[bestK], site);
        bool equatorward = bestPos.Equatorward > 0;
        bool offshore = bestD >= 4.0 && bestD <= 14.0;

        long winStart = Math.Max(0, centerH - 30), winEnd = Math.Min(Years * YearHours - 1, centerH + 30);
        int wetHrs = 0; double totalMm = 0; bool anyHeavySnow = false, anySquall = false, anyFreezing = false;
        double baseTemp = 0; int baseN = 0;
        double maxTemp = -999, maxRain = 0;

        // Track warm-front and cold-front peaks & warm sector hours in the passage window
        double warmPeak = 0, coldPeak = 0;
        List<double> warmSectorMm = [], warmSectorT = [];
        double warmFirstHour = double.MaxValue, coldFirstHour = double.MaxValue;
        double coldPassTemp = double.NaN, postColdMin = 999;

        // Locate warm and cold front crossing hours from Passings if present
        Passing? pass = newOrd[centerH / YearHours].Passings.FirstOrDefault(p => p.System.Id == s.Id);
        if (pass?.WarmFront is { } wf) warmFirstHour = wf;
        if (pass?.ColdFront is { } cf) coldFirstHour = cf;

        for (long h = winStart; h <= winEnd; h++)
        {
            int y = (int)(h / YearHours), ih = (int)(h % YearHours);
            var m = newComb[y][ih];
            if (m.InTyphoon) continue;
            var ord = newOrd[y];
            double tc = ord.UsualC[ih] + ord.ChangeC[ih];
            var pos = h >= s.FirstHour && h < s.FirstHour + s.Hours.Length ? MovingSystem.Locate(s.Hours[h - s.FirstHour], site) : bestPos;
            var ww = h >= s.FirstHour && h < s.FirstHour + s.Hours.Length ? MovingSystem.WinterAt(s.Hours[h - s.FirstHour], pos, winter.RadiusDeg, winter.Hpa[h - s.FirstHour], place.LatitudeDeg) : default;
            double mm = ord.RainMm[ih];
            if (mm > 0.1) wetHrs++;
            totalMm += mm;
            maxRain = Math.Max(maxRain, mm);
            if (tc <= 1.0) anyFreezing = true;
            if (tc <= 1.0 && mm >= 3.0) anyHeavySnow = true;
            var look = StormLooks.Of(m, WeatherTransitions.ResolveFalling(m.Falling, (float)tc), stormPlace, (float)tc, false, false);
            if (ww.Squall > 0.35 && ((tc > 1.0 && look.Type == StormType.Squall) || (tc <= 1.0 && mm >= 3.0)))
                anySquall = true;

            if (h < centerH - 12 && h >= centerH - 30) { baseTemp += tc; baseN++; }
            if (ww.WarmLift > 0.15) warmPeak = Math.Max(warmPeak, mm);
            if (ww.ColdLift > 0.15 || ww.Squall > 0.15) coldPeak = Math.Max(coldPeak, mm);
            if (ww.WarmBreak > 0.35) { warmSectorMm.Add(mm); warmSectorT.Add(tc); maxTemp = Math.Max(maxTemp, tc); }
            if (coldFirstHour < double.MaxValue)
            {
                if (Math.Abs(h - coldFirstHour) <= 1 && double.IsNaN(coldPassTemp)) coldPassTemp = tc;
                if (h >= coldFirstHour && h <= coldFirstHour + 6) postColdMin = Math.Min(postColdMin, tc);
            }
        }

        double bT = baseN > 0 ? baseTemp / baseN : double.NaN;
        if (offshore)
        {
            offCount++;
            if (totalMm >= 5.0) off5mm++;
            if (equatorward) { offEqWet.Add(wetHrs); offEqMm.Add(totalMm); }
            else { offPolWet.Add(wetHrs); offPolMm.Add(totalMm); }
        }

        if (peakExtra < 3.0 && bestD > 10.0) continue;

        if (equatorward)
        {
            eqCount++;
            if (warmFirstHour < coldFirstHour && coldFirstHour < double.MaxValue) eqWarmBeforeCold++;
            if (anySquall) eqSqualls++;
            if (warmSectorT.Count > 0 && !double.IsNaN(bT))
                eqWarmRise.Add(warmSectorT.Max() - bT);
            double frontPeak = Math.Max(warmPeak, coldPeak);
            if (warmSectorMm.Count > 0 && frontPeak > 0.5)
                eqBreakRatio.Add(At(warmSectorMm, .5) / frontPeak);
            if (!double.IsNaN(coldPassTemp) && postColdMin < 900)
                eqColdDrop.Add(coldPassTemp - postColdMin);
            else if (warmSectorT.Count > 0 && postColdMin < 900)
                eqColdDrop.Add(warmSectorT.Max() - postColdMin);
        }
        else
        {
            polCount++;
            polWetHours.Add(wetHrs);
            if (anyFreezing)
            {
                polFreezing++;
                if (anyHeavySnow) polHeavySnow++;
            }
            if (!double.IsNaN(bT))
            {
                double warmJump = 0;
                if (warmFirstHour < double.MaxValue)
                {
                    long wh = (long)Math.Round(warmFirstHour);
                    if (wh >= 0 && wh < Years * YearHours)
                    {
                        var o2 = newOrd[wh / YearHours];
                        warmJump = o2.UsualC[wh % YearHours] + o2.ChangeC[wh % YearHours] - bT;
                    }
                }
                polWarmJump.Add(warmJump);
            }
        }
    }

    for (int y = 0; y < Years; y++)
        for (int h = 0; h < YearHours; h++)
            if (!touched[y * YearHours + h] && oldComb[y][h].WindMs != newComb[y][h].WindMs)
                farWindSame = false;

    double ordWetDiffPct = ordWetWithout > 0 ? 100.0 * (ordWetWith - ordWetWithout) / ordWetWithout : 0;
    double combRainDiffPct = combSumWithout > 0 ? 100.0 * (combSumWith - combSumWithout) / combSumWithout : 0;

    cityStats[j] = new(name, bare, w, maxOrdYearDiff, combRainDiffPct, farWindSame, ordWetDiffPct,
        winterHours, whiteoutWithout, whiteoutWith, overlapTyphoonWinter, badInWinterInTyphoon,
        eqCount, eqWarmBeforeCold, eqSqualls, eqWarmRise, eqBreakRatio, eqColdDrop,
        polCount, polFreezing, polHeavySnow, polWarmJump, polWetHours,
        offCount, off5mm, offEqWet, offPolWet, offEqMm, offPolMm);
});

Console.WriteLine("\n=== Marks 2 & 3: Yearly Rain Budget, Non-Storm Wind & Wet Hours (40 yr) ===");
Console.WriteLine($"max ord yearly diff across all 24: {cityStats.Max(c => c.MaxOrdYearDiff):F6} mm/yr");
Console.WriteLine($"max |comb 40-yr mean diff| across all 24: {cityStats.Max(c => Math.Abs(c.CombRainDiffPct)):F4}%");
Console.WriteLine($"wind identical outside winter reach at all 24: {cityStats.All(c => c.FarWindSame)}");
Console.WriteLine($"max |ord wet-hour diff| across all 24: {cityStats.Max(c => Math.Abs(c.OrdWetDiffPct)):F2}%");
foreach (var c in cityStats)
    if (Math.Abs(c.OrdWetDiffPct) > 10 || Math.Abs(c.CombRainDiffPct) > 0.5 || c.OverlapTyphoonWinter > 0)
        Console.WriteLine($"  {c.Name,-18} ordDiff {c.MaxOrdYearDiff:F5} mm  comb {c.CombRainDiffPct:+0.00;-0.00}%  wetHrs {c.OrdWetDiffPct:+0.0;-0.0}%  typhOverlap {c.OverlapTyphoonWinter}  badFlag {c.BadInWinterInTyphoon}");

void SummarizeSide(string label, IEnumerable<CityResult> pick)
{
    var list = pick.ToList();
    var wRise = list.SelectMany(c => c.EqWarmRise).ToList();
    var bRat = list.SelectMany(c => c.EqBreakRatio).ToList();
    var cDrop = list.SelectMany(c => c.EqColdDrop).ToList();
    var pJump = list.SelectMany(c => c.PolWarmJump).ToList();
    var pWet = list.SelectMany(c => c.PolWetHours).ToList();
    int eq = list.Sum(c => c.EqCount), wbc = list.Sum(c => c.EqWarmBeforeCold), sq = list.Sum(c => c.EqSqualls);
    int pol = list.Sum(c => c.PolCount), pfz = list.Sum(c => c.PolFreezing), phs = list.Sum(c => c.PolHeavySnow);
    int off = list.Sum(c => c.OffCount), off5 = list.Sum(c => c.Off5mm);
    Console.WriteLine($"\n=== {label} ===");
    Console.WriteLine($"  Equatorward: n={eq}, warm<cold={wbc} ({100.0 * wbc / Math.Max(1, eq):F0}%), squalls={sq} ({100.0 * sq / Math.Max(1, eq):F1}%)");
    Console.WriteLine($"    warmRise med={At(wRise, .5):+0.00;-0.00} C (n={wRise.Count}), breakRatio med={At(bRat, .5):F2} (n={bRat.Count}), coldDrop med={At(cDrop, .5):F2} C (n={cDrop.Count})");
    Console.WriteLine($"  Poleward: n={pol}, warmJump med={At(pJump, .5):+0.00;-0.00} C (n={pJump.Count}), wetHrs med={At(pWet, .5):F1} h");
    Console.WriteLine($"    freezing={pfz}, heavySnow={phs} ({100.0 * phs / Math.Max(1, pfz):F1}%)");
    Console.WriteLine($"  Offshore (4-14 deg): n={off}, >=5mm={off5} ({100.0 * off5 / Math.Max(1, off):F1}%)");
    var oew = list.SelectMany(c => c.OffEqWet).ToList();
    var opw = list.SelectMany(c => c.OffPolWet).ToList();
    var oem = list.SelectMany(c => c.OffEqMm).ToList();
    var opm = list.SelectMany(c => c.OffPolMm).ToList();
    if (oew.Count > 0 || opw.Count > 0)
        Console.WriteLine($"    offshore eq: wet med={At(oew, .5):F1} h, mm med={At(oem, .5):F1} (n={oew.Count}); pol: wet med={At(opw, .5):F1} h, mm med={At(opm, .5):F1} (n={opw.Count})");
}

// Mark 4: Equatorward main (NY, Halifax, Numazu, London)
SummarizeSide("Mark 4: NH Main (6c1 NY, 4f Halifax, 6c1 Numazu, 6c1 London)",
    cityStats.Where(c => c.Name is "6c1 New York" or "4f Halifax" or "6c1 Numazu" or "6c1 London"));
SummarizeSide("Mark 4 Squall subset (6c1 NY + 6c1 Numazu)",
    cityStats.Where(c => c.Name is "6c1 New York" or "6c1 Numazu"));
SummarizeSide("Mark 5: Poleward main (6c1 NY, 4f Halifax, 4f Sapporo)",
    cityStats.Where(c => c.Name is "6c1 New York" or "4f Halifax" or "4f Sapporo"));
SummarizeSide("Mark 6: Offshore (6c1 NY, 4f Halifax, 4f Sapporo, 6c1 Numazu)",
    cityStats.Where(c => c.Name is "6c1 New York" or "4f Halifax" or "4f Sapporo" or "6c1 Numazu"));
SummarizeSide("Mark 7: SH Mirror (Sydney, Buenos Aires, Cape Town)",
    cityStats.Where(c => c.Name is "6c1 Sydney" or "6c1 Buenos Aires" or "6c1 Cape Town"));

Console.WriteLine("\n=== Whiteout hours (SnowHard + LocalMs >= 8 m/s) in winter season ===");
foreach (var c in cityStats.Where(c => c.Name is "6c1 New York" or "4f New York" or "4f Halifax" or "4f Sapporo"))
    Console.WriteLine($"  {c.Name,-18} W1: {c.WhiteoutWithout,4} ({100.0 * c.WhiteoutWithout / c.WinterHours:F2}%) -> W2: {c.WhiteoutWith,4} ({100.0 * c.WhiteoutWith / c.WinterHours:F2}%) of {c.WinterHours} winter hrs");

Console.WriteLine("\n=== Mark 8: Typhoon overlap & transitioning check ===");
Console.WriteLine($"  Total InWinter && InTyphoon violations: {cityStats.Sum(c => c.BadInWinterInTyphoon)}");
Console.WriteLine($"  Total overlap hours (InTyphoon && WinterDrop>=5 hPa): {cityStats.Sum(c => c.OverlapTyphoonWinter)}");

// Mark 10: 11-dev (10 yr)
Console.WriteLine("\n=== Mark 10: 11-dev (10 yr) ===");
int devBad = 0, devTropics = 0, devEqN = 0, devPolN = 0;
double devMaxOrdDiff = 0;
List<double> devEqWet = [], devPolWet = [], devEqBreak = [], devPolJump = [];
Parallel.For(0, sites11.Length, i =>
{
    var s = sites11[i];
    double lat = Math.Abs(s.Place.LatitudeDeg);
    bool isEq = lat < 15, isCoast = lat is >= 30 and <= 60 && s.Place.Inland <= .15;
    if (!isEq && !isCoast) return;
    double localMaxDiff = 0; int localBad = 0, localTropics = 0;
    for (int y = 0; y < 10; y++)
    {
        var o = AtmosphereWeather.Year(systems[4], s.Place, y);
        var n = AtmosphereWeather.Year(systems[5], s.Place, y);
        double d = Math.Abs(n.RainMm.Sum() - o.RainMm.Sum());
        localMaxDiff = Math.Max(localMaxDiff, d);
        for (int h = 0; h < YearHours; h++)
        {
            if (!double.IsFinite(n.RainMm[h] + n.WindMs[h] + n.ChangeC[h])) localBad++;
            if (isEq && n.RainMm[h] != o.RainMm[h]) localTropics++;
        }
    }
    lock (clock)
    {
        devBad += localBad; devTropics += localTropics;
        devMaxOrdDiff = Math.Max(devMaxOrdDiff, localMaxDiff);
    }
    if (!isCoast) return;
    Direction site = Direction.At(s.Place.LongitudeDeg, s.Place.LatitudeDeg);
    foreach (MovingSystem sys in systems[5].Between(0, 10 * YearHours - 1).Where(x => x.Winter != null))
    {
        var w = sys.Winter!;
        int bestK = -1; double bestD = 999;
        for (int k = 0; k < sys.Hours.Length; k++)
        {
            long h = sys.FirstHour + k;
            if (h < 0 || h >= 10 * YearHours || -w.Hpa[k] < 5) continue;
            var pos = MovingSystem.Locate(sys.Hours[k], site);
            if (pos.Distance < bestD) { bestD = pos.Distance; bestK = k; }
        }
        if (bestK < 0 || bestD > 12) continue;
        long ch = sys.FirstHour + bestK;
        var bp = MovingSystem.Locate(sys.Hours[bestK], site);
        var ord = AtmosphereWeather.Year(systems[5], s.Place, (int)(ch / YearHours));
        int wet = 0; double baseT = 0; int bn = 0; List<double> brk = []; double maxT = -999;
        for (long h = Math.Max((ch / YearHours) * YearHours, ch - 24); h <= Math.Min((ch / YearHours + 1) * YearHours - 1, ch + 24); h++)
        {
            int ih = (int)(h % YearHours);
            if (ord.RainMm[ih] > 0.1) wet++;
            double tc = ord.UsualC[ih] + ord.ChangeC[ih];
            if (h < ch - 12) { baseT += tc; bn++; }
            if (h >= sys.FirstHour && h < sys.FirstHour + sys.Hours.Length)
            {
                var ww = MovingSystem.WinterAt(sys.Hours[h - sys.FirstHour], MovingSystem.Locate(sys.Hours[h - sys.FirstHour], site), w.RadiusDeg, w.Hpa[h - sys.FirstHour], s.Place.LatitudeDeg);
                if (ww.WarmBreak > 0.35) { brk.Add(ord.RainMm[ih]); maxT = Math.Max(maxT, tc); }
            }
        }
        lock (clock)
        {
            if (bp.Equatorward > 0) { devEqN++; devEqWet.Add(wet); if (bn > 0 && maxT > -900) devEqBreak.Add(maxT - baseT / bn); }
            else { devPolN++; devPolWet.Add(wet); }
        }
    }
});
Console.WriteLine($"  non-finite: {devBad}, tropics winter-precip diffs: {devTropics}, max ord yearly diff: {devMaxOrdDiff:F6} mm/yr");
Console.WriteLine($"  coasts 30-60: eq n={devEqN} wet med={At(devEqWet, .5):F1} h warmRise med={At(devEqBreak, .5):+0.00;-0.00} C; pol n={devPolN} wet med={At(devPolWet, .5):F1} h");

// Sample New York equatorward and poleward passage traces
var ny = jobs.First(j => j.Name == "6c1 New York");
var nyLocal = new AtmosphereLocalWind(ny.Place, ny.Hill, ny.Near);
var nyExp = worlds[1].Expected(ny.Place);
var nySite = Direction.At(ny.Place.LongitudeDeg, ny.Place.LatitudeDeg);
void WriteTrace(string fileName, bool wantEq)
{
    foreach (var sys in systems[1].Between(0, Years * YearHours - 1).Where(s => s.Winter != null))
    {
        var w = sys.Winter!;
        int bestK = -1; double bestD = 999;
        for (int k = 0; k < sys.Hours.Length; k++)
        {
            long h = sys.FirstHour + k;
            if (h < 0 || h >= Years * YearHours || -w.Hpa[k] < 10) continue;
            var pos = MovingSystem.Locate(sys.Hours[k], nySite);
            if (pos.Distance < bestD) { bestD = pos.Distance; bestK = k; }
        }
        if (bestK < 0 || bestD < 2 || bestD > 12) continue;
        var bp = MovingSystem.Locate(sys.Hours[bestK], nySite);
        if ((bp.Equatorward > 0) != wantEq) continue;
        long ch = sys.FirstHour + bestK;
        int y = (int)(ch / YearHours);
        var ord = AtmosphereWeather.Year(systems[1], ny.Place, y);
        var comb = worlds[1].Year(ny.Place, nyExp, y, nyLocal);
        var sb = new StringBuilder();
        sb.AppendLine($"NY {(wantEq ? "equatorward" : "poleward")} passage {sys.Id}, closest {bestD:F1} deg, eq={bp.Equatorward:F1}");
        sb.AppendLine("off  hr   dropHpa  tempC   mm/h  windMs  sign       warmL coldL wrapL squall wBrk dSlot");
        for (long h = Math.Max(y * YearHours, ch - 24); h <= Math.Min((y + 1) * YearHours - 1, ch + 24); h++)
        {
            int ih = (int)(h % YearHours);
            var ww = h >= sys.FirstHour && h < sys.FirstHour + sys.Hours.Length
                ? MovingSystem.WinterAt(sys.Hours[h - sys.FirstHour], MovingSystem.Locate(sys.Hours[h - sys.FirstHour], nySite), w.RadiusDeg, w.Hpa[h - sys.FirstHour], ny.Place.LatitudeDeg)
                : default;
            sb.AppendLine($"{h - ch,4} {ih,4} {ord.WinterDropHpa[ih],7:F1} {ord.UsualC[ih] + ord.ChangeC[ih],6:F1} {ord.RainMm[ih],6:F2} {comb[ih].LocalMs,7:F1} {comb[ih].Sign,-10} {ww.WarmLift,5:F2} {ww.ColdLift,5:F2} {ww.WrapLift,5:F2} {ww.Squall,6:F2} {ww.WarmBreak,4:F2} {ww.DrySlot,5:F2}");
        }
        File.WriteAllText(Path.Combine(OutDir, fileName), sb.ToString());
        return;
    }
}
WriteTrace("ny_equatorward_trace.txt", true);
WriteTrace("ny_poleward_trace.txt", false);

Console.WriteLine($"\nDone in {clock.Elapsed.TotalSeconds:F1} s");

internal sealed record CityResult(
    string Name, string Bare, int W, double MaxOrdYearDiff, double CombRainDiffPct, bool FarWindSame, double OrdWetDiffPct,
    int WinterHours, int WhiteoutWithout, int WhiteoutWith, int OverlapTyphoonWinter, int BadInWinterInTyphoon,
    int EqCount, int EqWarmBeforeCold, int EqSqualls, List<double> EqWarmRise, List<double> EqBreakRatio, List<double> EqColdDrop,
    int PolCount, int PolFreezing, int PolHeavySnow, List<double> PolWarmJump, List<double> PolWetHours,
    int OffCount, int Off5mm, List<double> OffEqWet, List<double> OffPolWet, List<double> OffEqMm, List<double> OffPolMm);
