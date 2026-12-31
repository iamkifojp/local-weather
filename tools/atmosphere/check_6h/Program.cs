// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using PlanetsmithLocalWeather;

// Set LW_REAL_EARTH_DATA when running from another worktree without ignored .local data.
string DataDir = Environment.GetEnvironmentVariable("LW_REAL_EARTH_DATA") is string envDir && !string.IsNullOrWhiteSpace(envDir)
    ? envDir
    : ".local/atmosphere/6c5";
const int EarthPresetSeed = 725196403; // GenText.StableStringHash("Earth")
const int Years = 20;
const int YearHours = AtmosphereSystems.YearHours;
const double CloseDeg = 3.0;

static double[] ReadDoubles(BinaryReader f, int n)
{
    var d = new double[n];
    f.BaseStream.ReadExactly(MemoryMarshal.AsBytes(d.AsSpan()));
    return d;
}

static (AtmosphereTiles Tiles, int Seed) Load(string path)
{
    using var f = new BinaryReader(File.OpenRead(path));
    int n = f.ReadInt32();
    int seed = f.ReadInt32();
    double[] lon = ReadDoubles(f, n);
    double[] lat = ReadDoubles(f, n);
    bool[] land = ReadDoubles(f, n).Select(v => v > 0).ToArray();
    bool[] sea = ReadDoubles(f, n).Select(v => v > 0).ToArray();
    double[] el = ReadDoubles(f, n);
    double[] wi = ReadDoubles(f, n);
    double[] su = ReadDoubles(f, n);
    double[] tn = ReadDoubles(f, 360);
    double[] ts = ReadDoubles(f, 360);
    return (new AtmosphereTiles(lon, lat, land, sea, el, wi, su, tn, ts), seed);
}

static double Percentile(double[] sorted, double p)
{
    if (sorted.Length == 0)
        return 0;
    double pos = Math.Clamp(p, 0, 1) * (sorted.Length - 1);
    int lo = (int)Math.Floor(pos);
    int hi = Math.Min(sorted.Length - 1, lo + 1);
    double frac = pos - lo;
    return sorted[lo] * (1 - frac) + sorted[hi] * frac;
}

static double Median(List<double> values)
{
    if (values.Count == 0)
        return 0;
    double[] arr = values.OrderBy(v => v).ToArray();
    return Percentile(arr, 0.5);
}

var (real, realSeed) = Load(Path.Combine(DataDir, "real.bin"));
var (era5, _) = Load(Path.Combine(DataDir, "era5.bin"));
var (dev11, _) = Load(Path.Combine(DataDir, "11-dev.bin"));

EarthSeaTable table = EarthSeaTable.Default;

Console.WriteLine("=== CHECK 1: Shipped 2.5 deg sea table on real.bin ===");
AtmosphereTiles swappedReal = table.ApplyIfEven(real, out bool realSwapped, out double realSpread);
Console.WriteLine($"real.bin: swapped={realSwapped}, mean zonal spread={realSpread:F4} C");
if (!realSwapped || realSpread >= 0.1)
    throw new Exception($"Expected real.bin sea to be even and swapped (swapped={realSwapped}, spread={realSpread:F4}).");

PlanetCheck realCheck = PlanetCheck.Run(swappedReal, realSeed);
PlanetReport rr = realCheck.Report;
Console.WriteLine($"real.bin + shipped table (seed {realSeed}): tropical sea mean={rr.Own?.MeanC:F3} C, fall={rr.Own?.FallC:F3} C, range={rr.Own?.RangeC:F3} C, storms={rr.StormsUsed:F2}/yr (found {rr.StormsFound:F2}), changed={rr.Changed}, {rr.Seconds:F1} s");
if (rr.Own is not { } ownSea || Math.Abs(ownSea.MeanC - 26.7) > 0.2)
    throw new Exception($"Tropical sea mean {rr.Own?.MeanC:F3} C missed 26.7 +/- 0.2 C.");
if (rr.StormsUsed is < 68.0 or > 73.0)
    throw new Exception($"Typhoons/yr {rr.StormsUsed:F2} missed 68-73.");
if (rr.Changed)
    throw new Exception($"Expected PlanetCheck to change nothing on real.bin + shipped table, but Changed={rr.Changed}.");

PlanetCheck earthPresetCheck = PlanetCheck.Run(swappedReal, EarthPresetSeed);
PlanetReport er = earthPresetCheck.Report;
Console.WriteLine($"real.bin + shipped table (seed {EarthPresetSeed} 'Earth'): tropical sea mean={er.Own?.MeanC:F3} C, fall={er.Own?.FallC:F3} C, range={er.Own?.RangeC:F3} C, storms={er.StormsUsed:F2}/yr (found {er.StormsFound:F2}), changed={er.Changed}, {er.Seconds:F1} s");

Console.WriteLine("\n=== CHECK 2: Uneven sea & ordinary planet safety ===");
double[] unevenW = (double[])real.WinterC.Clone();
double[] unevenS = (double[])real.SummerC.Clone();
for (int i = 0; i < real.LatitudeDeg.Length; i++)
{
    if (!real.IsOcean[i])
        continue;
    double d = 1.5 * Math.Sin(real.LongitudeDeg[i] * Math.PI / 180.0);
    unevenW[i] += d;
    unevenS[i] += d;
}
AtmosphereTiles unevenReal = real with { WinterC = unevenW, SummerC = unevenS };
AtmosphereTiles unevenOut = table.ApplyIfEven(unevenReal, out bool unevenSwapped, out double unevenSpread);
AtmosphereTiles dev11Out = table.ApplyIfEven(dev11, out bool dev11Swapped, out double dev11Spread);
AtmosphereTiles era5Out = table.ApplyIfEven(era5, out bool era5Swapped, out double era5Spread);
Console.WriteLine($"uneven real.bin (+1.5*sin(lon)): swapped={unevenSwapped}, sameRef={ReferenceEquals(unevenOut, unevenReal)}, spread={unevenSpread:F4} C");
Console.WriteLine($"11-dev.bin: swapped={dev11Swapped}, sameRef={ReferenceEquals(dev11Out, dev11)}, spread={dev11Spread:F4} C");
Console.WriteLine($"era5.bin:   swapped={era5Swapped}, sameRef={ReferenceEquals(era5Out, era5)}, spread={era5Spread:F4} C");
if (unevenSwapped || dev11Swapped || era5Swapped)
    throw new Exception("Uneven sea or ordinary planet was unexpectedly swapped!");

Console.WriteLine($"\n=== CHECK 3: Four cities over {Years} years (seed {realSeed}, report only) ===");
(string Name, double Lon, double Lat, int Tile)[] cities =
[
    ("Numazu", 138.782, 35.030, 418944),
    ("Naha", 127.787, 26.309, 18777),
    ("Miami", -80.460, 25.759, 395229),
    ("Darwin", 130.900, -12.480, 572593),
];

(string Label, AtmosphereTiles Tiles)[] planets =
[
    ("Real Earth as it is", real),
    ("Real Earth + shipped sea", swappedReal),
    ("ERA5 Earth", era5),
];

foreach (var (label, planetTiles) in planets)
{
    AtmosphereWorld world = AtmosphereWorld.Checked(planetTiles, realSeed);
    var stormsByYear = new AtmosphereStorm[Years][];
    var allStorms = new Dictionary<ulong, AtmosphereStorm>();
    for (int y = 0; y < Years; y++)
    {
        stormsByYear[y] = world.Storms(y);
        foreach (var s in stormsByYear[y])
            allStorms.TryAdd(s.Id, s);
    }
    AtmosphereStorm[] distinctStorms = allStorms.Values.ToArray();
    AtmosphereSystems systems = world.PreviewSystems();

    Console.WriteLine($"\n-- {label} (tropical sea {world.Report?.Own?.MeanC:F2} C, {world.Report?.StormsUsed:F1} typhoons/yr) --");
    Console.WriteLine($"{"City",-8} {"Felt",5} {"Gale",5} {"Close",6} {"MedPk",7} {"MaxPk",7} {"MaxCtr",7} {"OrdMn",7} {"OrdP95",7} {"AllMn",7} {"AllP95",7}");

    foreach (var (name, lon, lat, tile) in cities)
    {
        int felt = 0, gales = 0, close = 0;
        List<double> peakLocal = [];
        double maxLocal = 0, maxCentre = 0;

        foreach (AtmosphereStorm storm in distinctStorms)
        {
            var hours = AtmosphereStormSite.Pass(storm, lon, lat);
            if (hours.Length == 0)
                continue;
            double bestWind = 0, minDist = double.MaxValue, bestCentre = 0;
            bool touched = false;
            foreach (var h in hours)
            {
                if (h.At < 0 || h.At >= Years * YearHours)
                    continue;
                if (h.WindMs > 0 || h.RainMm >= AtmosphereStormSite.LeastMm)
                    touched = true;
                if (h.WindMs > bestWind)
                    bestWind = h.WindMs;
                if (h.Distance < minDist)
                    minDist = h.Distance;
                long tick = h.At * AtmosphereStorm.Hour;
                if (tick >= storm.Start && tick <= storm.ShownEnd)
                {
                    double cw = storm.WindAt(tick);
                    if (cw > bestCentre)
                        bestCentre = cw;
                }
            }
            if (!touched)
                continue;
            felt++;
            peakLocal.Add(bestWind);
            if (bestWind >= TyphoonApproach.GaleMs)
                gales++;
            if (minDist <= CloseDeg)
                close++;
            if (bestWind > maxLocal)
                maxLocal = bestWind;
            if (bestCentre > maxCentre)
                maxCentre = bestCentre;
        }

        double[] ordSpeeds = new double[Years * YearHours];
        double[] allSpeeds = new double[Years * YearHours];
        AtmospherePlace place = new(lon, lat, planetTiles.ElevationM[tile], planetTiles.WinterC[tile], planetTiles.SummerC[tile], 1000, 1, 0, 0);
        for (int y = 0; y < Years; y++)
        {
            long first = (long)y * YearHours;
            var near = systems.Between(first - 24, first + YearHours + 24);
            var air = SiteAir.Read(systems, near, place, first, YearHours);
            var (_, stormMs) = AtmosphereStormSite.Year(stormsByYear[y], lon, lat, y);
            for (int h = 0; h < YearHours; h++)
            {
                double o = air.WindMs[h];
                ordSpeeds[first + h] = o;
                allSpeeds[first + h] = Math.Max(o, stormMs[h]);
            }
        }
        double ordMean = ordSpeeds.Average();
        double allMean = allSpeeds.Average();
        Array.Sort(ordSpeeds);
        Array.Sort(allSpeeds);
        double ordP95 = Percentile(ordSpeeds, 0.95);
        double allP95 = Percentile(allSpeeds, 0.95);

        Console.WriteLine($"{name,-8} {felt,5} {gales,5} {close,6} {Median(peakLocal),7:F1} {maxLocal,7:F1} {maxCentre,7:F1} {ordMean,7:F2} {ordP95,7:F2} {allMean,7:F2} {allP95,7:F2}");
    }
}
