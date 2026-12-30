// SPDX-License-Identifier: GPL-3.0-or-later
// Offline 6C-6 measurements on post-6C-5 WindRules.Current code (zero src/ or Mod/ edits).
// Writes CSVs under .local/atmosphere/6c6/ and prints summary tables.
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using PlanetsmithLocalWeather;

// "w4" runs only snow and filter measurements, preserving the 6C-6 baseline.
bool winter = args is ["w4"];
string OutDir = winter ? ".local/atmosphere/w4" : ".local/atmosphere/6c6";
const int EarthSeed = -1401110502;
const int YearHours = AtmosphereSystems.YearHours;
var Inv = CultureInfo.InvariantCulture;

Directory.CreateDirectory(OutDir);
var totalClock = Stopwatch.StartNew();

string F(double v, string fmt = "F2") => double.IsFinite(v) ? v.ToString(fmt, Inv) : "";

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

static AtmosphereTiles TilesFromKv(Dictionary<string, double[]> x) => new(
    x["tile.lon_deg"], x["tile.lat_deg"],
    x["tile.is_land"].Select(v => v > 0).ToArray(),
    x["tile.is_ocean"].Select(v => v > 0).ToArray(),
    x["tile.elevation_m"], x["tile.winter_temp_c"], x["tile.summer_temp_c"],
    x["track.north"], x["track.south"]);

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

static double Median(IEnumerable<double> values)
{
    double[] sorted = [.. values.Where(double.IsFinite).Order()];
    if (sorted.Length == 0) return double.NaN;
    int m = sorted.Length / 2;
    return sorted.Length % 2 == 1 ? sorted[m] : 0.5 * (sorted[m - 1] + sorted[m]);
}

static (double BestW, double WeakShare, bool Poor) EvalBalanced(
    ReadOnlySpan<(float Ms, float From)> sample, float divisor, float poorW, float poorWeak)
{
    double ns = 0, ew = 0;
    int weakNS = 0, weakEW = 0;
    for (int i = 0; i < sample.Length; i++)
    {
        var (ms, from) = sample[i];
        float w = float.IsFinite(ms) ? ms / divisor : 0f;
        float n = TurbinePower.Output(TurbineMode.Balanced, w, from, false);
        float e = TurbinePower.Output(TurbineMode.Balanced, w, from, true);
        ns += n; ew += e;
        if (n < .15f) weakNS++;
        if (e < .15f) weakEW++;
    }
    double best = Math.Max(ns, ew) * 2300.0 / sample.Length;
    double weak = (ew > ns ? weakEW : weakNS) / (double)sample.Length;
    return (best, weak, best < poorW || weak >= poorWeak);
}

static float[] BuildSeasonC(in AtmospherePlace place)
{
    var arr = new float[YearHours];
    int side = Math.Sign(place.LatitudeDeg);
    for (int h = 0; h < YearHours; h++)
    {
        double season = Math.Cos(2 * Math.PI * (h / 24.0 - 20) / 60) * side;
        double warm = Math.Clamp(.5 + .5 * season, 0, 1);
        arr[h] = (float)(place.WinterC * (1 - warm) + place.SummerC * warm);
    }
    return arr;
}

// "filters" repeats only the site filter comparison.
bool filtersOnly = args is ["filters"];
Console.WriteLine("Loading worlds...");
var (tiles6c1, sampleSites) = LoadSampleBin(".local/atmosphere/6c2/sample.bin");
var cityNames6c1 = File.ReadLines(".local/atmosphere/6c1/cities_summary.csv")
    .Skip(1).Where(l => l.Length > 0).Select(l => l.Split(','))
    .ToDictionary(c => int.Parse(c[2], Inv), c => (Name: c[0], Split: c[1]));
var cities18 = sampleSites.Take(18).Select(s => (cityNames6c1[s.Id].Name, cityNames6c1[s.Id].Split, s.Id, s.Place, s.Hill, s.Near)).ToArray();
var terrain320 = sampleSites.Skip(18).ToArray();

var (tiles11, seed11) = LoadPlanetBin(".local/atmosphere/6c5/11-dev.bin");
var grid11 = AtmosphereGrid.Build(tiles11);
var sites11 = File.ReadLines(".local/atmosphere/6c5/weather/planets/11-dev-sites.csv").Skip(1).Select(l =>
{
    var a = l.Split(',');
    int id = int.Parse(a[0], Inv), hill = int.Parse(a[5], Inv);
    var parsed = a[6].Length == 0 ? [] : a[6].Split(';').Select(x => x.Split(':').Select(int.Parse).ToArray()).ToArray();
    var near = parsed.Select(x => new NearbyTile(tiles11.LongitudeDeg[x[1]], tiles11.LatitudeDeg[x[1]], tiles11.ElevationM[x[1]], x[2],
            !tiles11.IsLand[x[1]], tiles11.WinterC[x[1]], tiles11.SummerC[x[1]], x[0])).ToArray();
    bool besideMtn = parsed.Any(x => x[0] == 1 && x[2] >= 4);
    var place = new AtmospherePlace(tiles11.LongitudeDeg[id], tiles11.LatitudeDeg[id], tiles11.ElevationM[id],
        tiles11.WinterC[id], tiles11.SummerC[id],
        double.Parse(a[1], Inv), double.Parse(a[2], Inv), double.Parse(a[3], Inv), double.Parse(a[4], Inv));
    return (Id: id, Place: place, Hill: hill, Near: near, BesideMtn: besideMtn);
}).ToArray();

var world6c1Cur = AtmosphereWorld.Checked(tiles6c1, EarthSeed);
var world6c1Frz = new AtmosphereWorld(tiles6c1, EarthSeed, WindRules.Frozen);
var world11 = AtmosphereWorld.Checked(tiles11, seed11);
var sys6c1Cur = world6c1Cur.PreviewSystems();
var sys6c1Frz = world6c1Frz.PreviewSystems();
var sys11 = world11.PreviewSystems();
Console.WriteLine($"Worlds ready in {totalClock.Elapsed.TotalSeconds:F1}s. 11-dev report: changed={world11.Report!.Changed}, storms={world11.Report.StormsUsed:F1}/yr");

if (!filtersOnly && !winter)
{
// =========================================================================
// PART A: TURBINES
// =========================================================================
Console.WriteLine("\n=== PART A: TURBINES ===");
var kv4b = LoadKv(".local/atmosphere/4a/profile/LocalWind/world.bin");
var tiles4b = TilesFromKv(kv4b);
var world4bCur = AtmosphereWorld.Checked(tiles4b, 0);
var world4bFrz = new AtmosphereWorld(tiles4b, 0, WindRules.Frozen);
var localSites4b = Directory.GetFiles(".local/atmosphere/4a/profile/LocalWind", "colony-*.tsv")
    .Order(StringComparer.Ordinal).Select(path =>
    {
        string tile = Path.GetFileNameWithoutExtension(path)[7..];
        double[] p = kv4b[$"place.{tile}"];
        return (Name: $"colony_{tile}", Place: new AtmospherePlace(p[0], p[1], p[2], p[3], p[4], p[5], p[6], p[7], p[8]),
            Hill: (int)kv4b[$"hills.{tile}"][0], Near: NearbyFromFlat(kv4b[$"near.{tile}"]));
    }).ToArray();

using (var tf = new StreamWriter(Path.Combine(OutDir, "turbines_cities.csv")))
{
    tf.WriteLine("set,rule,site,preview_ms,live10_ms,van_bal_eff,bal_prev_w,bal_live_w,bal_weak_pct,real_prev_w,real_live_w,real_weak_pct,bal_poor,real_poor");
    void Row(string set, AtmosphereWorld world, string rule, WindRules wr, string name, AtmospherePlace place, int hill, NearbyTile[] near)
    {
        var sys = world.PreviewSystems();
        var local = new AtmosphereLocalWind(place, hill, near, wr);
        var vb = TurbineEstimate.Calculate(sys, place, local, TurbineMode.Vanilla, TurbineMode.Balanced)!;
        var bb = TurbineEstimate.Calculate(sys, place, local, TurbineMode.Balanced, TurbineMode.Balanced)!;
        var rb = TurbineEstimate.Calculate(sys, place, local, TurbineMode.Realistic, TurbineMode.Balanced)!;

        // 10-year live trace WITH typhoons
        double exp = world.Expected(place);
        var samples = new (float Ms, float From)[YearHours * 10];
        double msSum = 0;
        for (int y = 0; y < 10; y++)
        {
            var hrs = world.Year(place, exp, y, local);
            for (int h = 0; h < YearHours; h++)
            {
                samples[y * YearHours + h] = (hrs[h].LocalMs, hrs[h].LocalFrom);
                msSum += hrs[h].LocalMs;
            }
        }
        double liveMs = msSum / samples.Length;
        double liveBal = EvalBalanced(samples, 4.0f, 345f, 0.75f).BestW;
        double liveNs = 0, liveEw = 0;
        for (int i = 0; i < samples.Length; i++)
        {
            float w = TurbinePower.Speed(TurbineMode.Realistic, 1f, samples[i].Ms, 0f);
            liveNs += TurbinePower.Output(TurbineMode.Balanced, w, samples[i].From, false);
            liveEw += TurbinePower.Output(TurbineMode.Balanced, w, samples[i].From, true);
        }
        double liveReal = Math.Max(liveNs, liveEw) * 2300.0 / samples.Length;
        tf.WriteLine($"{set},{rule},{name},{F(bb.MeanMs)},{F(liveMs)},{F(vb.Best,"F1")},{F(bb.Best,"F1")},{F(liveBal,"F1")},{F(100*bb.WeakShare,"F1")},{F(rb.Best,"F1")},{F(liveReal,"F1")},{F(100*rb.WeakShare,"F1")},{bb.Poor},{rb.Poor}");
    }
    foreach (var (rn, wr, w6, w4) in new[] { ("frozen", WindRules.Frozen, world6c1Frz, world4bFrz), ("current", WindRules.Current, world6c1Cur, world4bCur) })
    {
        foreach (var c in cities18) Row("6c1", w6, rn, wr, c.Name, c.Place, c.Hill, c.Near);
        foreach (var s in localSites4b) Row("4b", w4, rn, wr, s.Name, s.Place, s.Hill, s.Near);
    }
}

// 11-dev 600 sites
var devTurbineRows = new (string Group, int Hill, bool Beside, double MeanMs, double BalW, double BalWeak, bool BalPoor,
    double RealW, double RealWeak, bool RealPoor,
    double Bal35W, bool Bal35Poor, double Bal30W, bool Bal30Poor, bool BalPoor230)[sites11.Length];
Parallel.For(0, sites11.Length, i =>
{
    var s = sites11[i];
    var local = new AtmosphereLocalWind(s.Place, s.Hill, s.Near);
    SiteWeather site = AtmosphereWeather.Year(sys11, s.Place, 0);
    var sample = new (float Ms, float From)[site.Count];
    for (int h = 0; h < site.Count; h++)
    {
        var w = local.At(site.FirstHour + h, site.WindMs[h], site.WindFrom[h], site.Sky.Cover[h], site.UsualC[h]);
        sample[h] = ((float)w.Ms, (float)w.From);
    }
    var bb = TurbineEstimate.Measure(sample, TurbineMode.Balanced, TurbineMode.Balanced)!;
    var rb = TurbineEstimate.Measure(sample, TurbineMode.Realistic, TurbineMode.Balanced)!;
    var b35 = EvalBalanced(sample, 3.5f, 345f, 0.75f);
    var b30 = EvalBalanced(sample, 3.0f, 345f, 0.75f);
    var b230 = EvalBalanced(sample, 4.0f, 230f, 0.80f);
    string grp = s.Hill >= 4 ? "Mountains"
        : s.Hill == 3 ? "LargeHills"
        : s.BesideMtn ? "Flat/Small beside mtn"
        : "Flat/Small open";
    devTurbineRows[i] = (grp, s.Hill, s.BesideMtn, bb.MeanMs, bb.Best, bb.WeakShare, bb.Poor,
        rb.Best, rb.WeakShare, rb.Poor, b35.BestW, b35.Poor, b30.BestW, b30.Poor, b230.Poor);
});
using (var df = new StreamWriter(Path.Combine(OutDir, "turbines_11dev.csv")))
{
    df.WriteLine("tile,group,hill,beside_mtn,mean_ms,bal4_w,bal4_weak_pct,bal4_poor,real_w,real_weak_pct,real_poor,bal35_w,bal35_poor,bal30_w,bal30_poor,bal4_poor_230");
    for (int i = 0; i < sites11.Length; i++)
    {
        var r = devTurbineRows[i];
        df.WriteLine($"{sites11[i].Id},{r.Group},{r.Hill},{r.Beside},{F(r.MeanMs)},{F(r.BalW,"F1")},{F(100*r.BalWeak,"F1")},{r.BalPoor},{F(r.RealW,"F1")},{F(100*r.RealWeak,"F1")},{r.RealPoor},{F(r.Bal35W,"F1")},{r.Bal35Poor},{F(r.Bal30W,"F1")},{r.Bal30Poor},{r.BalPoor230}");
    }
}
Console.WriteLine("11-dev 600 sites (ordinary year 0, local sheltered wind):");
foreach (string grp in new[] { "All 600", "Flat/Small open", "Flat/Small beside mtn", "LargeHills", "Mountains" })
{
    var sub = grp == "All 600" ? devTurbineRows : devTurbineRows.Where(r => r.Group == grp).ToArray();
    Console.WriteLine($"  {grp,-22} n={sub.Length,3}  med={Median(sub.Select(x => x.MeanMs)):F2} m/s  Bal/4={sub.Average(x => x.BalW),6:F0}W (poor {100*sub.Count(x=>x.BalPoor)/sub.Length,2}%, 230W:{100*sub.Count(x=>x.BalPoor230)/sub.Length,2}%)  Bal/3.5={sub.Average(x => x.Bal35W),6:F0}W (poor {100*sub.Count(x=>x.Bal35Poor)/sub.Length,2}%)  Bal/3.0={sub.Average(x => x.Bal30W),6:F0}W (poor {100*sub.Count(x=>x.Bal30Poor)/sub.Length,2}%)  Real={sub.Average(x => x.RealW),5:F0}W (poor {100*sub.Count(x=>x.RealPoor)/sub.Length,2}%)");
}

// =========================================================================
}
if (!filtersOnly)
{
// PART B: HEAVY SNOW & WHITEOUTS
// =========================================================================
Console.WriteLine("\n=== PART B: HEAVY SNOW & WHITEOUTS ===");
using var f4 = new BinaryReader(File.OpenRead(".local/atmosphere/4f/cities/corrected/corrected.bin"));
int n4 = f4.ReadInt32();
double[] lon4 = ReadDoubles(f4, n4), lat4 = ReadDoubles(f4, n4), elev4 = ReadDoubles(f4, n4), win4 = ReadDoubles(f4, n4), sum4 = ReadDoubles(f4, n4);
bool[] land4 = [.. ReadDoubles(f4, n4).Select(v => v > 0)], sea4 = [.. ReadDoubles(f4, n4).Select(v => v > 0)];
var tiles4f = new AtmosphereTiles(lon4, lat4, land4, sea4, elev4, win4, sum4, ReadDoubles(f4, 360), ReadDoubles(f4, 360));
var world4fCur = AtmosphereWorld.Checked(tiles4f, 0);
var sys4fCur = world4fCur.PreviewSystems();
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

using var extremes = winter ? new StreamWriter(Path.Combine(OutDir, "extremes.csv")) : null;
extremes?.WriteLine("set,city,year,hour,mm,ms,winter,anomaly_c");
using (var sf = new StreamWriter(Path.Combine(OutDir, "snow.csv")))
{
    sf.WriteLine("set,city,snow_h_yr,mean_ms_snow,mean_ms_h3,h3_0_yr,h3_5_yr,h4_0_yr,wo_3_6_yr,wo_3_7_yr,wo_3_8_yr,wo_3_9_yr,wo_35_6_yr,wo_4_6_yr,wo_3_6_pct,wo_3_8_pct");
    void SnowSite(string set, AtmosphereWorld world, AtmosphereSystems sys, string name, AtmospherePlace place, int hill, NearbyTile[] near, int years)
    {
        var local = new AtmosphereLocalWind(place, hill, near);
        double exp = world.Expected(place);
        int snowH = 0, h30 = 0, h35 = 0, h40 = 0;
        int w36 = 0, w37 = 0, w38 = 0, w39 = 0, w35_6 = 0, w4_6 = 0;
        double msAll = 0, msH3 = 0;
        for (int y = 0; y < years; y++)
        {
            var hrs = world.Year(place, exp, y, local);
            for (int h = 0; h < YearHours; h++)
            {
                if (hrs[h].Falling != FallingKind.Snow) continue;
                float mm = hrs[h].Mm, ms = hrs[h].LocalMs;
                if (mm >= 20)
                    extremes?.WriteLine($"{set},{name},{y},{h},{mm},{ms},{hrs[h].InWinter},{hrs[h].AnomalyC}");
                snowH++; msAll += ms;
                if (mm >= 3.0f) { h30++; msH3 += ms; if (ms >= 6f) w36++; if (ms >= 7f) w37++; if (ms >= 8f) w38++; if (ms >= 9f) w39++; }
                if (mm >= 3.5f) { h35++; if (ms >= 6f) w35_6++; }
                if (mm >= 4.0f) { h40++; if (ms >= 6f) w4_6++; }
            }
        }
        double yr = years;
        sf.WriteLine($"{set},{name},{F(snowH/yr,"F1")},{F(snowH>0?msAll/snowH:double.NaN)},{F(h30>0?msH3/h30:double.NaN)},{F(h30/yr,"F1")},{F(h35/yr,"F1")},{F(h40/yr,"F1")},{F(w36/yr,"F1")},{F(w37/yr,"F1")},{F(w38/yr,"F1")},{F(w39/yr,"F1")},{F(w35_6/yr,"F1")},{F(w4_6/yr,"F1")},{F(snowH>0?100.0*w36/snowH:double.NaN,"F1")},{F(snowH>0?100.0*w38/snowH:double.NaN,"F1")}");
        if (set == "4f")
            Console.WriteLine($"  4f {name,-10} snow={snowH/yr,5:F1}  h3={h30/yr,4:F1} ({(snowH>0?100.0*h30/snowH:0),4:F1}%)  ms_h3={((h30>0?msH3/h30:0)),4:F2}  wo(3,6)={w36/yr,4:F1} ({(snowH>0?100.0*w36/snowH:0),4:F1}%)  wo(3,7)={w37/yr,4:F1}  wo(3,8)={w38/yr,4:F1}  wo(3.5,6)={w35_6/yr,4:F1}");
    }
    foreach (var s in snowSites4f) SnowSite("4f", world4fCur, sys4fCur, s.Name, s.Place, s.Hill, s.Near, 10);
    string[] snow6c1 = ["Tromsø", "Ulaanbaatar", "Anchorage", "Beijing", "New York", "Hamburg", "Casey Station"];
    foreach (var c in cities18.Where(x => snow6c1.Contains(x.Name)))
        SnowSite("6c1", world6c1Cur, sys6c1Cur, c.Name, c.Place, c.Hill, c.Near, 10);

    // Cold-eased 11-dev planet (-15 C, MilderC active) across 200 stratified sites (4 years)
    var tilesCold = PlanetCheck.Warmer(tiles11, -15);
    var worldCold = AtmosphereWorld.Checked(tilesCold, seed11);
    Console.WriteLine($"Cold 11-dev (-15 C): MilderC={worldCold.Report!.MilderC:F2} C, storms={worldCold.Report.StormsUsed:F2}/yr");
    int cSnow = 0, cH3 = 0, cW36 = 0, cW38 = 0; double cMs = 0, cMsH3 = 0;
    object gate = new();
    var sites200 = sites11.Where((_, idx) => idx % 3 == 0).ToArray();
    Parallel.ForEach(sites200, s =>
    {
        var p = s.Place with { WinterC = s.Place.WinterC - 15, SummerC = s.Place.SummerC - 15 };
        var local = new AtmosphereLocalWind(p, s.Hill, s.Near);
        double exp = worldCold.Expected(p);
        int ls = 0, lh3 = 0, lw36 = 0, lw38 = 0; double lm = 0, lm3 = 0;
        for (int y = 0; y < 4; y++)
        {
            var hrs = worldCold.Year(p, exp, y, local);
            for (int h = 0; h < YearHours; h++)
            {
                if (hrs[h].Falling != FallingKind.Snow) continue;
                ls++; lm += hrs[h].LocalMs;
                if (hrs[h].Mm >= 3f) { lh3++; lm3 += hrs[h].LocalMs; if (hrs[h].LocalMs >= 6f) lw36++; if (hrs[h].LocalMs >= 8f) lw38++; }
            }
        }
        lock (gate) { cSnow += ls; cH3 += lh3; cW36 += lw36; cW38 += lw38; cMs += lm; cMsH3 += lm3; }
    });
    double denom = sites200.Length * 4.0;
    Console.WriteLine($"  cold_11dev_200 avg/site/yr: snow={cSnow/denom:F1}  h3={cH3/denom:F1} ({100.0*cH3/Math.Max(1,cSnow):F1}%)  wo(3,6)={cW36/denom:F1} ({100.0*cW36/Math.Max(1,cSnow):F1}%)  wo(3,8)={cW38/denom:F1} ({100.0*cW38/Math.Max(1,cSnow):F1}%)");
    sf.WriteLine($"cold11dev,200sites,{F(cSnow/denom,"F1")},{F(cMs/Math.Max(1,cSnow))},{F(cMsH3/Math.Max(1,cH3))},{F(cH3/denom,"F1")},,,{F(cW36/denom,"F1")},,{F(cW38/denom,"F1")},,,,{F(100.0*cW36/Math.Max(1,cSnow),"F1")},{F(100.0*cW38/Math.Max(1,cSnow),"F1")}");
}

// =========================================================================
}
if (!filtersOnly && !winter)
{
// PART C: TORNADOES (SUPERCELLS + TYPHOON SPIN-UPS)
// =========================================================================
Console.WriteLine("\n=== PART C: TORNADOES ===");
var suitable11 = sites11.Select(s =>
{
    int cell = AtmosphereStormSea.CellAt(s.Place.LongitudeDeg, s.Place.LatitudeDeg);
    float belt = (float)grid11.BeltLatitude[cell];
    float terrain = s.Hill == 1 ? 1.0f : s.Hill == 2 ? 0.75f : 0f;
    var inp = new StormRegionInputs(belt, (float)s.Place.Inland, (float)s.Place.WinterC, (float)s.Place.SummerC,
        (float)s.Place.Dampness, 0.5f, 0f, false, false, false, 0f, StormPotential.All);
    float pot = TornadoProfile.SupercellPotential(inp, terrain);
    return (Site: s, Potential: pot);
}).Where(x => x.Potential > 0.1f).ToArray();

Console.WriteLine($"11-dev suitable supercell sites (pot > 0.1): {suitable11.Length} / {sites11.Length}");
var scResults = new (int Id, float Pot, double RunsYr, double SumPS, double[] Tiers)[suitable11.Length];
Parallel.For(0, suitable11.Length, i =>
{
    var (s, pot) = suitable11[i];
    var local = new AtmosphereLocalWind(s.Place, s.Hill, s.Near);
    double exp = world11.Expected(s.Place);
    var sp = new StormPlace((float)s.Place.Dampness, (float)s.Place.Inland, (float)s.Place.Monsoon, (float)s.Place.LatitudeDeg);
    int runs = 0; double sumPS = 0; double[] tiers = new double[4];
    for (int y = 0; y < 10; y++)
    {
        var hrs = world11.Year(s.Place, exp, y, local);
        bool prev = false;
        for (int h = 0; h < YearHours; h++)
        {
            bool isT = TornadoThresholds.Thunderstorm(hrs[h]);
            if (isT && !prev)
            {
                runs++;
                var look = StormLooks.Of(hrs[h], hrs[h].Falling, sp, 20f, false, false);
                double ps = pot * look.Strength;
                sumPS += ps;
                int tier = TornadoProfile.SupercellTier(0.55f * pot + 0.45f * look.Strength);
                tiers[tier] += ps;
            }
            prev = isT;
        }
    }
    scResults[i] = (s.Id, pot, runs / 10.0, sumPS / 10.0, [.. tiers.Select(t => t / 10.0)]);
});
using (var scf = new StreamWriter(Path.Combine(OutDir, "tornadoes_supercell.csv")))
{
    scf.WriteLine("tile,pot,runs_yr,rate_at_0_5,rate_at_0_6,rate_at_0_7,rate_at_0_8,t0_yr,t1_yr,t2_yr,t3_yr");
    foreach (var r in scResults)
        scf.WriteLine($"{r.Id},{F(r.Pot,"F3")},{F(r.RunsYr)},{F(0.5*r.SumPS,"F4")},{F(0.6*r.SumPS,"F4")},{F(0.7*r.SumPS,"F4")},{F(0.8*r.SumPS,"F4")},{F(r.Tiers[0]*0.7,"F4")},{F(r.Tiers[1]*0.7,"F4")},{F(r.Tiers[2]*0.7,"F4")},{F(r.Tiers[3]*0.7,"F4")}");
}
if (scResults.Length > 0)
{
    double totPS = scResults.Sum(r => r.SumPS);
    double[] totT = [0, 1, 2, 3];
    for (int t = 0; t < 4; t++) totT[t] = scResults.Sum(r => r.Tiers[t]);
    double maxPS = scResults.Max(r => r.SumPS);
    Console.WriteLine($"  11-dev supercell thunderstorm runs/yr: mean={scResults.Average(r=>r.RunsYr):F2}");
    foreach (double c in new[] { 0.5, 0.6, 0.7, 0.8 })
        Console.WriteLine($"    chance={c:F1}: mean={c*totPS/scResults.Length:F3}/yr (1 in {1/(c*totPS/scResults.Length):F1} y), worst={c*maxPS:F3}/yr");
    Console.WriteLine($"  Tiers: T0={100*totT[0]/totPS:F1}%  T1={100*totT[1]/totPS:F1}%  T2={100*totT[2]/totPS:F1}%  T3={100*totT[3]/totPS:F1}%");
}

// Typhoon spin-ups: expected spin-ups over 20 years on 6c1 18 cities + 11-dev 600 sites
using (var tyf = new StreamWriter(Path.Combine(OutDir, "tornadoes_typhoon.csv")))
{
    tyf.WriteLine("set,site,gales_20y,exp_first,exp_second,exp_total_yr,t0,t1,t2,t3");
    void TyCheck(string set, AtmosphereWorld world, string name, AtmospherePlace place, int hill, NearbyTile[] near)
    {
        var storms = world.Storms(19);
        int gales = 0; double firstSum = 0, secondSum = 0; double[] tiers = new double[4];
        foreach (var s in storms)
        {
            var hrs = AtmosphereStormSite.Pass(s, place.LongitudeDeg, place.LatitudeDeg);
            if (hrs.Length == 0) continue;
            float peakMs = (float)hrs.Max(h => h.WindMs);
            if (peakMs < TyphoonApproach.GaleMs) continue;
            gales++;
            double p1 = 1, p2 = 1;
            // Across hours of storm passage (2500/25 = 100 checks/h -> use max-rate probability approx per storm via hourly peak)
            double maxC1 = 0, maxC2 = 0;
            foreach (var h in hrs)
            {
                maxC1 = Math.Max(maxC1, TornadoThresholds.Chance((float)h.WindMs, false));
                maxC2 = Math.Max(maxC2, TornadoThresholds.Chance((float)h.WindMs, true));
            }
            p1 = maxC1; p2 = p1 * maxC2;
            firstSum += p1; secondSum += p2;
            if (p1 > 0)
            {
                int tier = TornadoProfile.TyphoonTier(peakMs / 80f);
                tiers[tier] += p1 + p2;
            }
        }
        if (gales == 0) return;
        tyf.WriteLine($"{set},{name},{gales},{F(firstSum,"F3")},{F(secondSum,"F3")},{F((firstSum+secondSum)/20.0,"F4")},{F(tiers[0],"F3")},{F(tiers[1],"F3")},{F(tiers[2],"F3")},{F(tiers[3],"F3")}");
    }
    foreach (var c in cities18) TyCheck("6c1", world6c1Cur, c.Name, c.Place, c.Hill, c.Near);
    foreach (var s in sites11) TyCheck("11dev", world11, s.Id.ToString(Inv), s.Place, s.Hill, s.Near);
}
var tyLines = File.ReadLines(Path.Combine(OutDir, "tornadoes_typhoon.csv")).Skip(1).Select(l => l.Split(',')).ToArray();
foreach (string set in new[] { "6c1", "11dev" })
{
    var sub = tyLines.Where(a => a[0] == set).ToArray();
    if (sub.Length == 0) continue;
    double tot = sub.Sum(a => double.Parse(a[3], Inv) + double.Parse(a[4], Inv));
    double[] t = [0, 1, 2, 3];
    for (int k = 0; k < 4; k++) t[k] = sub.Sum(a => double.Parse(a[6 + k], Inv));
    Console.WriteLine($"  Typhoon spin-ups ({set}): {sub.Length} gale-hit sites, {tot:F2} exp/20y total ({tot/sub.Length/20:F4}/site/yr), tiers T0={100*t[0]/Math.Max(1e-9,tot):F1}% T1={100*t[1]/Math.Max(1e-9,tot):F1}% T2={100*t[2]/Math.Max(1e-9,tot):F1}% T3={100*t[3]/Math.Max(1e-9,tot):F1}%");
}

} // !filtersOnly

// =========================================================================
// PART D: FAST 1.2 ORBITAL SITE-FILTER BENCHMARK
// =========================================================================
Console.WriteLine("\n=== PART D: FAST 1.2 ORBITAL SITE-FILTER ===");
var filterSites = sites11; // Every third site fitted the wind line. The other 400 are held out.

// Ground truth: 10-year SiteClimate (sand=true, WhiteoutMs=8)
var severe = new (bool Heavy, bool Blizzard)[filterSites.Length];
var gtClock = Stopwatch.StartNew();
var gtTraits = new OrbitalTraits[filterSites.Length];
var gtMeanMs = new double[filterSites.Length];
Parallel.For(0, filterSites.Length, i =>
{
    var s = filterSites[i];
    var local = new AtmosphereLocalWind(s.Place, s.Hill, s.Near);
    double exp = world11.Expected(s.Place);
    double msSum = 0;
    int offWater = 0;
    for (int y = 0; y < 10; y++)
    {
        var hrs = world11.Year(s.Place, exp, y, local);
        for (int h = 0; h < YearHours; h++)
        {
            msSum += hrs[h].LocalMs;
            if (OverWater(s.Place, s.Near, hrs[h].WindFrom)) offWater++;
        }
    }
    gtMeanMs[i] = msSum / (10.0 * YearHours);
    var inputs = new SiteInputs(s.Place, local, BuildSeasonC(s.Place), null, (long)(s.Place.LongitudeDeg / 15 * 2500), true, 0, 0, 0);
    var sc = SiteClimate.Of(world11, inputs);
    OrbitalTraits t = OrbitalTraits.None;
    if (sc.WetStart != null) t |= OrbitalTraits.WetSummer | OrbitalTraits.DryWinter;
    if (offWater >= 5 * YearHours) t |= OrbitalTraits.SeaWind; // at least half the hours
    if (gtMeanMs[i] >= 3.6) t |= OrbitalTraits.Windy;
    else if (gtMeanMs[i] < 1.8) t |= OrbitalTraits.Calm;
    if (sc[HourKind.Monsoon].Days >= 1) t |= OrbitalTraits.Monsoon;
    if (sc[HourKind.Snow].Days >= 1) t |= OrbitalTraits.Snow;
    if (sc[HourKind.Dust].Days >= 1) t |= OrbitalTraits.Dust;
    if (sc.Typhoons.Days >= 0.75) t |= OrbitalTraits.Typhoons;
    else if (sc.Typhoons.Days >= 0.05) t |= OrbitalTraits.RareTyphoons;
    severe[i] = (sc[HourKind.HeavySnow].Days >= 1, sc[HourKind.Blizzard].Days >= 1);
    gtTraits[i] = t;
});
double gtMsPerTile = gtClock.Elapsed.TotalMilliseconds / filterSites.Length;
double landTiles11 = tiles11.IsLand.Count(v => v);
Console.WriteLine($"Ground truth (10-yr SiteClimate, {filterSites.Length} sites): {gtClock.Elapsed.TotalSeconds:F2}s ({gtMsPerTile:F1} ms/tile; naive 1-thread ~{gtMsPerTile*Environment.ProcessorCount*landTiles11/60000:F0} min on {landTiles11:N0} land tiles)");

// Stage 1: OrbitalFilter build (reuses already-computed winds & 20-year storms)
var est1Clock = Stopwatch.StartNew();
OrbitalFilter orbital = world11.Orbital();
double stage1Ms = est1Clock.Elapsed.TotalMilliseconds;

// Stage 2: O(1) per-tile lookup
var est2Clock = Stopwatch.StartNew();
var estTraits = new OrbitalTraits[filterSites.Length];
for (int i = 0; i < filterSites.Length; i++)
{
    var s = filterSites[i];
    estTraits[i] = orbital.Evaluate(s.Place, new AtmosphereLocalWind(s.Place, s.Hill, s.Near).Kept,
        orbital.OffSea(s.Place.LongitudeDeg, s.Place.LatitudeDeg, s.Near), sandAllowed: true, typhoonsEnabled: true, stormsEnabled: true);
}
double stage2UsPerTile = est2Clock.Elapsed.TotalMilliseconds * 1000.0 / filterSites.Length;
double projTotalMs = stage1Ms + stage2UsPerTile * landTiles11 / 1000.0;
Console.WriteLine($"OrbitalFilter: Stage 1 (wind grid + 20y typhoon stamp) = {stage1Ms:F1} ms; Stage 2 = {stage2UsPerTile:F3} us/tile; projected 1-thread total on {landTiles11:N0} land tiles = {projTotalMs:F0} ms");

OrbitalTraits[] checkTraits = [OrbitalTraits.WetSummer, OrbitalTraits.DryWinter, OrbitalTraits.SeaWind,
    OrbitalTraits.Windy, OrbitalTraits.Calm, OrbitalTraits.Monsoon, OrbitalTraits.Snow,
    OrbitalTraits.Dust,
    OrbitalTraits.Typhoons, OrbitalTraits.RareTyphoons];
using (var ff = new StreamWriter(Path.Combine(OutDir, "filters_sample.csv")))
{
    ff.WriteLine("sites,trait,gt_pos,est_pos,tp,accuracy_pct,always_no_pct,precision_pct,recall_pct");
    foreach (var (group, pick) in new (string, Func<int, bool>)[] { ("fitted", i => i % 3 == 0), ("held out", i => i % 3 != 0),
        ("beside mountains", i => filterSites[i].Hill <= 2 && filterSites[i].BesideMtn) })
    {
        int[] of = [.. Enumerable.Range(0, filterSites.Length).Where(pick)];
        foreach (var tr in checkTraits)
        {
            int g = of.Count(i => (gtTraits[i] & tr) != 0), e = of.Count(i => (estTraits[i] & tr) != 0), tp = of.Count(i => (gtTraits[i] & estTraits[i] & tr) != 0);
            string line = $"{group},{tr},{g},{e},{tp},{F(100.0 * (of.Length - g - e + 2 * tp) / of.Length, "F1")},{F(100.0 * (of.Length - g) / of.Length, "F1")}," +
                $"{F(e > 0 ? 100.0 * tp / e : double.NaN, "F0")},{F(g > 0 ? 100.0 * tp / g : double.NaN, "F0")}";
            ff.WriteLine(line);
            Console.WriteLine("  " + line);
        }
    }
}

if (winter)
{
    // Recreate the two retired filters from c8cdd47^ for comparison only.
    using var output = new StreamWriter(Path.Combine(OutDir, "severe.csv"));
    output.WriteLine("tile,held_out,heavy,heavy_guess,blizzard,blizzard_guess");
    var winds = sys11.Winds;
    for (int i = 0; i < filterSites.Length; i++)
    {
        var s = filterSites[i];
        var p = s.Place;
        bool heavy = p.WinterC <= -2 && p.AnnualRainMm >= 750 && p.Dampness >= .85;
        int k = AtmosphereStormSea.CellAt(p.LongitudeDeg, p.LatitudeDeg);
        double lat = AtmosphereGrid.Latitude[k / AtmosphereGrid.Columns];
        double bg = .65 * (1.3 + 5 * AtmosphereGrid.Ramp(Math.Abs(lat), 5, 50) - 1.5 * AtmosphereGrid.Ramp(Math.Abs(lat), 54, 76)) * .72;
        int d = lat >= 0 ? 3 : 1;
        var w = winds.Dates[d].SurfaceWind;
        double v = w.North[k] + (WindRules.Current.SouthEase && d == 1 ? winds.SouthEase[d][k] : 0);
        double ms = AtmosphereWinds.SurfaceMs * Math.Sqrt(w.East[k] * w.East[k] + v * v);
        float shelter = s.Hill switch { <= 1 => 1f, 2 => .9f, 3 => .72f, _ => .35f };
        bool blizzard = heavy && (float)Math.Sqrt(ms * ms + bg * bg) * shelter * 2.4f >= StormLooks.WhiteoutMs;
        output.WriteLine($"{s.Id},{i % 3 != 0},{severe[i].Heavy},{heavy},{severe[i].Blizzard},{blizzard}");
    }
}

// Whether the neighbour a wind comes over is water.
static bool OverWater(in AtmospherePlace p, NearbyTile[] near, double from)
{
    if (!double.IsFinite(from)) return false;
    Direction centre = Direction.At(p.LongitudeDeg, p.LatitudeDeg);
    var (e, n) = centre.Basis();
    double best = 0; bool water = false;
    foreach (NearbyTile t in near)
    {
        if (t.Steps != 1) continue;
        Direction to = Direction.At(t.LongitudeDeg, t.LatitudeDeg);
        double x = to.Dot(e), y = to.Dot(n), along = (x * Math.Sin(from * Math.PI / 180) + y * Math.Cos(from * Math.PI / 180)) / Math.Sqrt(x * x + y * y);
        if (along > best) (best, water) = (along, t.Water);
    }
    return water;
}

Console.WriteLine($"\nDone in {totalClock.Elapsed.TotalSeconds:F1}s. Outputs in {OutDir}/");
