// SPDX-License-Identifier: GPL-3.0-or-later
// Offline 6C-4 baseline rescore and diagnostic using src/Climate directly.
// Writes all outputs under .local/atmosphere/6c4/. Run from the repository root.
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using PlanetsmithLocalWeather;

string OutDir = args.Length > 0 ? args[0] : ".local/atmosphere/6c4";
const int Seed = -1401110502;
const int YearHours = AtmosphereSystems.YearHours;
const long HourTicks = AtmosphereStorm.Hour;
const long YearTicks = 60L * 24 * HourTicks;
var Inv = CultureInfo.InvariantCulture;

Directory.CreateDirectory(OutDir);
var sw = Stopwatch.StartNew();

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

static (AtmosphereTiles Tiles, List<(int Id, AtmospherePlace Place, int Hill, List<NearbyTile> Near)> Sites) LoadSampleBin(string path)
{
    using var file = new BinaryReader(File.OpenRead(path));
    double[] Read(int n)
    {
        var data = new double[n];
        file.BaseStream.ReadExactly(MemoryMarshal.AsBytes(data.AsSpan()));
        return data;
    }
    int size = file.ReadInt32();
    double[] lon = Read(size), lat = Read(size), height = Read(size), winter = Read(size), summer = Read(size);
    bool[] land = [.. Read(size).Select(v => v > 0)], ocean = [.. Read(size).Select(v => v > 0)];
    var tiles = new AtmosphereTiles(lon, lat, land, ocean, height, winter, summer, Read(360), Read(360));
    var sites = new List<(int, AtmospherePlace, int, List<NearbyTile>)>();
    while (file.BaseStream.Position < file.BaseStream.Length)
    {
        int id = file.ReadInt32(), hill = file.ReadInt32();
        var p = Read(4);
        var near = new List<NearbyTile>();
        int n = file.ReadInt32();
        for (int k = 0; k < n; k++)
        {
            int i = file.ReadInt32(), step = file.ReadInt32(), hills = file.ReadInt32();
            near.Add(new(lon[i], lat[i], height[i], hills, !land[i], winter[i], summer[i], step));
        }
        sites.Add((id, new(lon[id], lat[id], height[id], winter[id], summer[id], p[0], p[1], p[2], p[3]), hill, near));
    }
    return (tiles, sites);
}

static NearbyTile[] NearbyFromFlat(double[] x) =>
    [.. x.Chunk(8).Select(n => new NearbyTile(n[0], n[1], n[2], (int)n[3], n[4] > 0, n[5], n[6], (int)n[7]))];

static double[] Runs(bool[] mask)
{
    var list = new List<double>();
    int cur = 0;
    for (int i = 0; i < mask.Length; i++)
    {
        if (mask[i]) cur++;
        else if (cur > 0) { list.Add(cur); cur = 0; }
    }
    if (cur > 0) list.Add(cur);
    return [.. list];
}

static double Median(double[] values)
{
    if (values.Length == 0) return double.NaN;
    var sorted = (double[])values.Clone();
    Array.Sort(sorted);
    int m = sorted.Length / 2;
    return sorted.Length % 2 == 1 ? sorted[m] : 0.5 * (sorted[m - 1] + sorted[m]);
}

string F(double v, string fmt = "F4") => double.IsFinite(v) ? v.ToString(fmt, Inv) : "";

// Load 3E (4A) Earth and 6C-1 Earth
var tiles3e = TilesFromKv(LoadKv(".local/atmosphere/4a/storms-earth.bin"));
var winds3e = new AtmosphereWinds(AtmosphereGrid.Build(tiles3e));

var (tiles6c1, sampleSites) = LoadSampleBin(".local/atmosphere/6c2/sample.bin");
var winds6c1 = new AtmosphereWinds(AtmosphereGrid.Build(tiles6c1));

// Load 24 4A Earth cities
var cities24 = Directory.GetFiles(".local/atmosphere/4a", "site-earth-*.bin")
    .Order(StringComparer.Ordinal)
    .Select(path =>
    {
        string raw = Path.GetFileNameWithoutExtension(path)["site-earth-".Length..];
        string name = raw[..raw.LastIndexOf('-')];
        double[] p = LoadKv(path)["place"];
        return (Name: name, Place: new AtmospherePlace(p[0], p[1], p[2], p[3], p[4], p[5], p[6], p[7], p[8]));
    })
    .ToArray();

// Load 18 6C-1 city names by tile id
var cityNames6c1 = File.ReadLines(".local/atmosphere/6c1/cities_summary.csv")
    .Skip(1)
    .Where(l => l.Length > 0)
    .Select(l => l.Split(','))
    .ToDictionary(c => int.Parse(c[2], Inv), c => (Name: c[0], Split: c[1]));
var cities18 = sampleSites.Take(18).Select(s => (cityNames6c1[s.Id].Name, cityNames6c1[s.Id].Split, s.Id, s.Place, s.Hill, s.Near)).ToArray();
var terrain320 = sampleSites.Skip(18).ToArray();

// 9 C3 benchmark places
var benchmarks = new (string Name, double Lon, double Lat, double AnnualMm)[]
{
    ("Taiwan", 121.2, 23.8, 2500),
    ("Luzon", 121.5, 17.5, 2000),
    ("Hainan", 109.8, 19.2, 1700),
    ("HongKong", 114.2, 22.3, 2400),
    ("EastKyushu", 131.4, 31.9, 2600),
    ("PuertoRico", -66.4, 18.2, 1700),
    ("PortHedland", 118.6, -20.3, 315),
    ("BajaSur", -110.0, 23.2, 250),
    ("GulfCoast", -90.0, 30.0, 1600),
};

// --- A. Typhoon rescore (4 arms, years 0-59) ---
var arms = new (string Name, AtmosphereWinds Winds, AtmosphereTiles Tiles, WindRules Rules)[]
{
    ("3e_frozen", winds3e, tiles3e, WindRules.Frozen),
    ("3e_current", winds3e, tiles3e, WindRules.Current),
    ("6c1_frozen", winds6c1, tiles6c1, WindRules.Frozen),
    ("6c1_current", winds6c1, tiles6c1, WindRules.Current),
};

AtmosphereStorms? storms6c1Current = null;
var armStorms = new Dictionary<string, AtmosphereStorm[]>();
foreach (var (name, w, t, r) in arms)
{
    if (args.Contains("--warnings"))
    {
        WritePassages(name, t, r);
        continue;
    }
    var storms = new AtmosphereStorms(w, t, Seed, r);
    var all = storms.Through(59);
    armStorms[name] = all;
    if (name == "6c1_current") storms6c1Current = storms;

    foreach (var (tag, y0, y1) in new[] { ("y40_59", 40, 60), ("y0_19", 0, 20) })
    {
        long t0 = y0 * YearTicks, t1 = y1 * YearTicks;
        using var outF = new StreamWriter(Path.Combine(OutDir, $"storms-{name}-{tag}.csv"));
        outF.WriteLine("id,start_tick,end_tick,death_tick,fix_idx,tick,lon,lat,east,north,wind_ms,size_deg,northern,land,damp");
        foreach (var s in all)
        {
            if (s.Start < t0 || s.Start >= t1) continue;
            string death = s.Death.HasValue ? s.Death.Value.ToString(Inv) : "";
            for (int i = 0; i < s.Shown; i++)
            {
                ref readonly StormFix fx = ref s.Path[i];
                outF.WriteLine($"{s.Id},{s.Start},{s.End},{death},{i},{fx.Tick},{F(fx.Longitude)},{F(fx.Latitude)},{F(fx.East)},{F(fx.North)},{F(fx.WindMs)},{F(fx.SizeDeg)},{F(fx.Northern)},{F(fx.Land)},{F(fx.Damp)}");
            }
        }
    }

    var y019 = Array.FindAll(all, s => s.Start >= 0 && s.Start < 20 * YearTicks);
    // Benchmarks
    using (var bf = new StreamWriter(Path.Combine(OutDir, $"benchmarks-{name}.csv")))
    {
        bf.WriteLine("place,lon,lat,annual_mm,expected_mm,set_aside,share_20yr,gale_hours,core_hours,eye_hours,expected_spinups");
        foreach (var bm in benchmarks)
        {
            double expected = AtmosphereStormSite.Expected(y019, bm.Lon, bm.Lat);
            double setAside = AtmosphereStormSite.Share(expected, bm.AnnualMm).SetAside;
            double stormRainTotal = 0;
            int galeH = 0, coreH = 0, eyeH = 0;
            double spinups = 0;
            for (int y = 0; y < 20; y++)
            {
                var (mm, ms) = AtmosphereStormSite.Year(y019, bm.Lon, bm.Lat, y);
                foreach (var v in mm) stormRainTotal += v;
                foreach (var v in ms)
                {
                    if (v >= TyphoonApproach.GaleMs) galeH++;
                    if (v >= 33) coreH++;
                }
            }
            foreach (var s in y019)
            {
                var pass = AtmosphereStormSite.Pass(s, bm.Lon, bm.Lat);
                if (pass.Length == 0) continue;
                var tp = new TyphoonPassage(s, bm.Lon, bm.Lat, pass);
                double pFirstMax = 0.0;
                foreach (var h in pass)
                {
                    long tick = h.At * HourTicks;
                    double own = AtmosphereStormWinds.OwnSize(s);
                    if (s.WindAt(tick) >= 33 && tick >= s.Start && tick < s.End)
                    {
                        long idx = Math.DivRem(tick - s.Start, AtmosphereStorm.Step, out long rem);
                        double tt = rem / (double)AtmosphereStorm.Step;
                        double size = s.Path[idx].SizeDeg + tt * (s.Path[idx + 1].SizeDeg - s.Path[idx].SizeDeg);
                        double north = s.Path[idx].Northern + tt * (s.Path[idx + 1].Northern - s.Path[idx].Northern);
                        double land = s.Path[idx].Land + tt * (s.Path[idx + 1].Land - s.Path[idx].Land);
                        double wind = s.WindAt(tick);
                        double peak = AtmosphereStormWinds.Shape(wind, AtmosphereStormWinds.Width(own, size, bm.Lat)).Peak;
                        if (h.Distance < 0.55 * peak && north < 0.55 && land < 0.5) eyeH++;
                    }
                    double c1 = TornadoThresholds.Chance((float)h.WindMs, false);
                    if (c1 > pFirstMax) pFirstMax = c1;
                }
                if (pFirstMax > 0) spinups += pFirstMax;
            }
            double meanStorm = stormRainTotal / 20.0;
            double shareApprox = setAside > 0 ? Math.Min(0.5, meanStorm / bm.AnnualMm * (setAside * bm.AnnualMm / Math.Max(expected, 1e-9))) : 0;
            bf.WriteLine($"{bm.Name},{F(bm.Lon, "F2")},{F(bm.Lat, "F2")},{F(bm.AnnualMm, "F0")},{F(expected, "F2")},{F(setAside)},{F(shareApprox)},{galeH},{coreH},{eyeH},{F(spinups, "F3")}");
        }
    }

    WritePassages(name, t, r);
    Console.WriteLine($"[A] {name}: {all.Length} storms (60y), elapsed {sw.Elapsed.TotalSeconds:F1} s");
}

if (args.Contains("--warnings")) return;

// --- B. Sea, trades, and birthplace environment dump on 6C-1 Earth ---
{
    var sea = storms6c1Current!.Sea;
    using (var ef = new BinaryWriter(File.Create(Path.Combine(OutDir, "env_6c1.bin"))))
    {
        void WriteArr(double[] a) => ef.Write(MemoryMarshal.AsBytes(a.AsSpan()));
        ef.Write(AtmosphereGrid.Rows);
        ef.Write(AtmosphereGrid.Columns);
        double[] lonCenters = Enumerable.Range(0, AtmosphereGrid.Columns).Select(j => -180.0 + (j + 0.5) * AtmosphereGrid.CellDeg).ToArray();
        WriteArr(AtmosphereGrid.Latitude);
        WriteArr(lonCenters);
        WriteArr(winds6c1.Grid.Ocean);
        WriteArr(winds6c1.Grid.Land);
        for (int n = 0; n < 4; n++) WriteArr(winds6c1.SeaC[n]);
        for (int n = 0; n < 4; n++) WriteArr(winds6c1.SeaChangeC[n]);
        for (int n = 0; n < 4; n++) WriteArr(sea.SeaC[n]);
        for (int n = 0; n < 4; n++)
        {
            WriteArr(winds6c1.Dates[n].SurfaceWind.East);
            WriteArr(winds6c1.Dates[n].SurfaceWind.North);
            WriteArr(winds6c1.Dates[n].LowerWind.East);
            WriteArr(winds6c1.Dates[n].LowerWind.North);
            WriteArr(winds6c1.Dates[n].UpperWind.East);
            WriteArr(winds6c1.Dates[n].UpperWind.North);
        }
        foreach (var f in sea.Fields) WriteArr(f);
        for (int n = 0; n < 4; n++) WriteArr(sea.Spin[n]);
        for (int n = 0; n < 4; n++) WriteArr(sea.Gather[n]);
    }

    var births = storms6c1Current.Births;
    using (var bf = new StreamWriter(Path.Combine(OutDir, "births_6c1.csv")))
    {
        bf.WriteLine("patch,region,lon,lat,tiles,openness,day,chance,sea_c,shear_ms,spin_gather,damp");
        for (int p = 0; p < births.Patches.Length; p++)
        {
            var patch = births.Patches[p];
            double lon = births.Longitude(patch.Centre), lat = births.Latitude(patch.Centre);
            var spot = new AtmosphereStormSea.Spot(lon, lat);
            for (int day = 0; day < 60; day++)
            {
                long tick = day * 60000L + 30000;
                StormAir air = sea.Air(lon, lat, tick, spot, sea.Flow(spot, tick));
                double ch = births.Chance(p, day, 0, 0);
                bf.WriteLine($"{p},{patch.Region},{F(lon, "F2")},{F(lat, "F2")},{patch.Tiles.Length},{F(patch.Openness)},{day},{F(ch, "E4")},{F(air.SeaC, "F2")},{F(air.ShearMs, "F2")},{F(air.Spin + air.Gather, "F4")},{F(air.Damp, "F3")}");
            }
        }
    }
    Console.WriteLine($"[B] env_6c1.bin & births_6c1.csv ({births.Patches.Length} patches), elapsed {sw.Elapsed.TotalSeconds:F1} s");
}

// --- C. Rain & monsoon + sea cooling check ---
double Ceiling(double yearly) => 1.8 + 1.2 * Math.Clamp((600.0 - yearly) / 400.0, 0.0, 1.0);

void WriteRainTable(string fileName, AtmosphereTiles tiles, (string Name, AtmospherePlace Place)[] sites, int years)
{
    using var rf = new StreamWriter(Path.Combine(OutDir, fileName));
    rf.WriteLine("rule,city,lon,lat,annual_in,monsoon,damp,expected_mm,set_aside,mean_mm_yr,ratio_to_normal,max_yr_over_ceil,max_hr_over_cap,wet_day_med_share,wet_day_max_share,wet_days_yr,wet_hours_pct,dry_spell_med_h,warm_half_share");
    foreach (var (ruleName, rules) in new[] { ("frozen", WindRules.Frozen), ("current", WindRules.Current) })
    {
        var world = new AtmosphereWorld(tiles, Seed, rules);
        foreach (var (cname, place) in sites)
        {
            double expected = world.Expected(place);
            double setAside = AtmosphereStormSite.Share(expected, place.AnnualRainMm).SetAside;
            double totalMm = 0, maxYrRatio = 0, maxHrRatio = 0;
            int wetDaysTotal = 0, wetHoursTotal = 0;
            var dayShares = new double[years];
            var warmShares = new double[years];
            var allDry = new List<double>();
            for (int y = 0; y < years; y++)
            {
                var hours = world.Year(place, expected, y);
                double yMm = 0, yWarm = 0, yMaxHr = 0;
                double[] daily = new double[60];
                bool[] dryMask = new bool[YearHours];
                for (int h = 0; h < YearHours; h++)
                {
                    double mm = hours[h].Mm;
                    yMm += mm;
                    if (mm > yMaxHr) yMaxHr = mm;
                    daily[h / 24] += mm;
                    bool isWet = mm >= 0.1;
                    if (isWet) wetHoursTotal++;
                    dryMask[h] = !isWet;
                    bool northWarm = h >= 120 && h < 840;
                    if (northWarm == (place.LatitudeDeg >= 0)) yWarm += mm;
                }
                totalMm += yMm;
                double budget = place.AnnualRainMm * AtmosphereWeather.YearFactor(Seed, place, y);
                double cap = Math.Min(100.0, 0.1 * budget);
                if (cap > 0) maxHrRatio = Math.Max(maxHrRatio, yMaxHr / cap);
                double ceil = Ceiling(place.AnnualRainMm) * place.AnnualRainMm;
                if (ceil > 0) maxYrRatio = Math.Max(maxYrRatio, yMm / ceil);
                double maxDay = daily.Max();
                dayShares[y] = yMm > 0 ? maxDay / yMm : 0;
                wetDaysTotal += daily.Count(d => d > 0);
                warmShares[y] = yMm > 0 ? yWarm / yMm : 0;
                allDry.AddRange(Runs(dryMask));
            }
            double meanYr = totalMm / years;
            double ratio = place.AnnualRainMm > 0 ? meanYr / place.AnnualRainMm : 1;
            rf.WriteLine($"{ruleName},{cname},{F(place.LongitudeDeg, "F2")},{F(place.LatitudeDeg, "F2")},{F(place.AnnualRainMm, "F0")},{F(place.Monsoon, "F2")},{F(place.Dampness, "F2")},{F(expected, "F2")},{F(setAside)},{F(meanYr, "F1")},{F(ratio)},{F(maxYrRatio)},{F(maxHrRatio)},{F(Median(dayShares))},{F(dayShares.Max())},{F((double)wetDaysTotal / years, "F1")},{F(100.0 * wetHoursTotal / (years * YearHours), "F2")},{F(Median([.. allDry]), "F1")},{F(warmShares.Average())}");
        }
    }
}

WriteRainTable("rain_24.csv", tiles3e, cities24, 20);
WriteRainTable("rain_18.csv", tiles6c1, [.. cities18.Select(c => (c.Name, c.Place))], 10);
Console.WriteLine($"[C] rain_24.csv & rain_18.csv, elapsed {sw.Elapsed.TotalSeconds:F1} s");

// --- D. Downstream gameplay effects (report only) ---
// D1. Turbines: 18 6C-1 cities + 2 saved 4B colonies
var (tiles4b, localSites4b) = (null as AtmosphereTiles, new List<(string Name, AtmospherePlace Place, AtmosphereLocalWind LocalF, AtmosphereLocalWind LocalC)>());
{
    var x = LoadKv(".local/atmosphere/4a/profile/LocalWind/world.bin");
    tiles4b = TilesFromKv(x);
    foreach (var path in Directory.GetFiles(".local/atmosphere/4a/profile/LocalWind", "colony-*.tsv").Order(StringComparer.Ordinal))
    {
        string tile = Path.GetFileNameWithoutExtension(path)[7..];
        double[] p = x[$"place.{tile}"];
        var place = new AtmospherePlace(p[0], p[1], p[2], p[3], p[4], p[5], p[6], p[7], p[8]);
        int hills = (int)x[$"hills.{tile}"][0];
        var near = NearbyFromFlat(x[$"near.{tile}"]);
        localSites4b.Add(($"colony_{tile}", place, new(place, hills, near, WindRules.Frozen), new(place, hills, near, WindRules.Current)));
    }
}

using (var tf = new StreamWriter(Path.Combine(OutDir, "turbines.csv")))
{
    tf.WriteLine("set,rule,site,mean_ms,best_from,vanilla_bal_eff,balanced_bal_w,balanced_weak_pct,realistic_bal_w,realistic_weak_pct,balanced_poor,realistic_poor");
    foreach (var (ruleName, rules) in new[] { ("frozen", WindRules.Frozen), ("current", WindRules.Current) })
    {
        var winds6c1Rule = rules.LevelSea ? winds6c1 : new AtmosphereWinds(AtmosphereGrid.Build(tiles6c1), false);
        var sys6c1 = new AtmosphereSystems(winds6c1Rule, 0, rules);
        foreach (var c in cities18)
        {
            var local = new AtmosphereLocalWind(c.Place, c.Hill, c.Near, rules);
            var vb = TurbineEstimate.Calculate(sys6c1, c.Place, local, TurbineMode.Vanilla, TurbineMode.Balanced)!;
            var bb = TurbineEstimate.Calculate(sys6c1, c.Place, local, TurbineMode.Balanced, TurbineMode.Balanced)!;
            var rb = TurbineEstimate.Calculate(sys6c1, c.Place, local, TurbineMode.Realistic, TurbineMode.Balanced)!;
            tf.WriteLine($"6c1,{ruleName},{c.Name},{F(bb.MeanMs, "F2")},{bb.From},{F(vb.Best, "F1")},{F(bb.Best, "F1")},{F(100 * bb.WeakShare, "F1")},{F(rb.Best, "F1")},{F(100 * rb.WeakShare, "F1")},{bb.Poor},{rb.Poor}");
        }
        var sys4b = new AtmosphereSystems(new AtmosphereWinds(AtmosphereGrid.Build(tiles4b!), rules.LevelSea), 0, rules);
        foreach (var s in localSites4b)
        {
            var local = ruleName == "frozen" ? s.LocalF : s.LocalC;
            var vb = TurbineEstimate.Calculate(sys4b, s.Place, local, TurbineMode.Vanilla, TurbineMode.Balanced)!;
            var bb = TurbineEstimate.Calculate(sys4b, s.Place, local, TurbineMode.Balanced, TurbineMode.Balanced)!;
            var rb = TurbineEstimate.Calculate(sys4b, s.Place, local, TurbineMode.Realistic, TurbineMode.Balanced)!;
            tf.WriteLine($"4b,{ruleName},{s.Name},{F(bb.MeanMs, "F2")},{bb.From},{F(vb.Best, "F1")},{F(bb.Best, "F1")},{F(100 * bb.WeakShare, "F1")},{F(rb.Best, "F1")},{F(100 * rb.WeakShare, "F1")},{bb.Poor},{rb.Poor}");
        }
    }
}

// D2. Heavy snow & whiteouts: 6 4F snow cities on corrected.bin + 6 snowy 6C-1 cities
using (var sf = new StreamWriter(Path.Combine(OutDir, "snow.csv")))
{
    sf.WriteLine("set,rule,city,snow_hours_yr,heavy_3mm_yr,whiteout_yr,mean_wind_snow,mean_wind_heavy");
    // 4F corrected.bin cities
    var snow4fNames = new[] { "Sapporo", "Halifax", "Berlin", "Harbin", "Beijing", "New York" };
    using var f4 = new BinaryReader(File.OpenRead(".local/atmosphere/4f/cities/corrected/corrected.bin"));
    double[] R4(int count) { var arr = new double[count]; f4.BaseStream.ReadExactly(MemoryMarshal.AsBytes(arr.AsSpan())); return arr; }
    int n4 = f4.ReadInt32();
    double[] lon4 = R4(n4), lat4 = R4(n4), elev4 = R4(n4), win4 = R4(n4), sum4 = R4(n4);
    bool[] land4 = [.. R4(n4).Select(v => v > 0)], sea4 = [.. R4(n4).Select(v => v > 0)];
    var tiles4f = new AtmosphereTiles(lon4, lat4, land4, sea4, elev4, win4, sum4, R4(360), R4(360));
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

    foreach (var (ruleName, rules) in new[] { ("frozen", WindRules.Frozen), ("current", WindRules.Current) })
    {
        var w4f = new AtmosphereWorld(tiles4f, 0, rules);
        var p4f = w4f.PreviewSystems();
        foreach (var s in snowSites4f)
        {
            var local = new AtmosphereLocalWind(s.Place, s.Hill, s.Near, rules);
            var sp = new StormPlace((float)s.Place.Dampness, (float)s.Place.Inland, (float)s.Place.Monsoon, (float)s.Place.LatitudeDeg);
            double exp = w4f.Expected(s.Place);
            int snowH = 0, heavyH = 0, whiteH = 0;
            double windSnow = 0, windHeavy = 0;
            for (int y = 0; y < 10; y++)
            {
                var sw_ = AtmosphereWeather.Year(p4f, s.Place, y);
                var hrs = w4f.Year(s.Place, exp, y, local);
                for (int h = 0; h < YearHours; h++)
                {
                    if (hrs[h].Falling != FallingKind.Snow) continue;
                    snowH++; windSnow += hrs[h].LocalMs;
                    if (hrs[h].Mm >= WeatherTransitions.HeavySnowMm) { heavyH++; windHeavy += hrs[h].LocalMs; }
                    var look = StormLooks.Of(hrs[h], FallingKind.Snow, sp, (float)(sw_.UsualC[h] + hrs[h].AnomalyC), false, false);
                    if (look.Type == StormType.InlandSnow) whiteH++;
                }
            }
            sf.WriteLine($"4f,{ruleName},{s.Name},{F(snowH / 10.0, "F1")},{F(heavyH / 10.0, "F1")},{F(whiteH / 10.0, "F1")},{F(snowH > 0 ? windSnow / snowH : double.NaN, "F2")},{F(heavyH > 0 ? windHeavy / heavyH : double.NaN, "F2")}");
        }

        var w6c1 = new AtmosphereWorld(tiles6c1, 0, rules);
        var p6c1 = w6c1.PreviewSystems();
        string[] snow6c1 = ["Tromsø", "Ulaanbaatar", "Anchorage", "Beijing", "New York", "Hamburg", "Casey Station"];
        foreach (var c in cities18.Where(x => snow6c1.Contains(x.Name)))
        {
            var local = new AtmosphereLocalWind(c.Place, c.Hill, c.Near, rules);
            var sp = new StormPlace((float)c.Place.Dampness, (float)c.Place.Inland, (float)c.Place.Monsoon, (float)c.Place.LatitudeDeg);
            double exp = w6c1.Expected(c.Place);
            int snowH = 0, heavyH = 0, whiteH = 0;
            double windSnow = 0, windHeavy = 0;
            for (int y = 0; y < 10; y++)
            {
                var sw_ = AtmosphereWeather.Year(p6c1, c.Place, y);
                var hrs = w6c1.Year(c.Place, exp, y, local);
                for (int h = 0; h < YearHours; h++)
                {
                    if (hrs[h].Falling != FallingKind.Snow) continue;
                    snowH++; windSnow += hrs[h].LocalMs;
                    if (hrs[h].Mm >= WeatherTransitions.HeavySnowMm) { heavyH++; windHeavy += hrs[h].LocalMs; }
                    var look = StormLooks.Of(hrs[h], FallingKind.Snow, sp, (float)(sw_.UsualC[h] + hrs[h].AnomalyC), false, false);
                    if (look.Type == StormType.InlandSnow) whiteH++;
                }
            }
            sf.WriteLine($"6c1,{ruleName},{c.Name},{F(snowH / 10.0, "F1")},{F(heavyH / 10.0, "F1")},{F(whiteH / 10.0, "F1")},{F(snowH > 0 ? windSnow / snowH : double.NaN, "F2")},{F(heavyH > 0 ? windHeavy / heavyH : double.NaN, "F2")}");
        }
    }
}

// D3. Tornadoes: supercell opportunities over 18 6C-1 cities + 320 terrain sites (10 years, seed 0)
using (var tf = new StreamWriter(Path.Combine(OutDir, "tornadoes.csv")))
{
    tf.WriteLine("set,rule,site,thunder_runs_yr,squall_runs_yr,thunder_hours_yr,squall_hours_yr,thunder_wind_mean,thunder_wind_ge5_pct");
    foreach (var (ruleName, rules) in new[] { ("frozen", WindRules.Frozen), ("current", WindRules.Current) })
    {
        var world = new AtmosphereWorld(tiles6c1, 0, rules);
        foreach (var c in cities18)
        {
            double exp = world.Expected(c.Place);
            int tRuns = 0, sRuns = 0, tHrs = 0, sHrs = 0, ge5 = 0;
            double wSum = 0;
            for (int y = 0; y < 10; y++)
            {
                var hrs = world.Year(c.Place, exp, y);
                bool prev = false;
                for (int h = 0; h < YearHours; h++)
                {
                    bool isT = TornadoThresholds.Thunderstorm(hrs[h]);
                    if (isT)
                    {
                        tHrs++; wSum += hrs[h].WindMs;
                        if (hrs[h].WindMs >= StormLooks.SquallMs) { sHrs++; ge5++; }
                        if (!prev) { tRuns++; if (hrs[h].WindMs >= StormLooks.SquallMs) sRuns++; }
                    }
                    prev = isT;
                }
            }
            tf.WriteLine($"city,{ruleName},{c.Name},{F(tRuns / 10.0, "F2")},{F(sRuns / 10.0, "F2")},{F(tHrs / 10.0, "F2")},{F(sHrs / 10.0, "F2")},{F(tHrs > 0 ? wSum / tHrs : double.NaN, "F2")},{F(tHrs > 0 ? 100.0 * ge5 / tHrs : double.NaN, "F1")}");
        }
        // Aggregate over 320 terrain sites (3 years each for speed)
        int totRuns = 0, totSRuns = 0, totHrs = 0, totGe5 = 0;
        double totW = 0;
        object gate = new();
        Parallel.ForEach(terrain320, s =>
        {
            double exp = world.Expected(s.Place);
            int lr = 0, ls = 0, lh = 0, l5 = 0;
            double lw = 0;
            for (int y = 0; y < 3; y++)
            {
                var hrs = world.Year(s.Place, exp, y);
                bool prev = false;
                for (int h = 0; h < YearHours; h++)
                {
                    bool isT = TornadoThresholds.Thunderstorm(hrs[h]);
                    if (isT)
                    {
                        lh++; lw += hrs[h].WindMs;
                        if (hrs[h].WindMs >= StormLooks.SquallMs) l5++;
                        if (!prev) { lr++; if (hrs[h].WindMs >= StormLooks.SquallMs) ls++; }
                    }
                    prev = isT;
                }
            }
            lock (gate) { totRuns += lr; totSRuns += ls; totHrs += lh; totGe5 += l5; totW += lw; }
        });
        double siteYears = terrain320.Length * 3.0;
        tf.WriteLine($"terrain320,{ruleName},ALL,{F(totRuns / siteYears, "F3")},{F(totSRuns / siteYears, "F3")},{F(totHrs / siteYears, "F3")},{F(totGe5 / siteYears, "F3")},{F(totHrs > 0 ? totW / totHrs : double.NaN, "F2")},{F(totHrs > 0 ? 100.0 * totGe5 / totHrs : double.NaN, "F1")}");
    }
}
Console.WriteLine($"[D] turbines.csv, snow.csv, tornadoes.csv done in {sw.Elapsed.TotalSeconds:F1} s");

// Match the main audit's birth cohort. Include the following year for late arrivals.
void WritePassages(string name, AtmosphereTiles tiles, WindRules rules)
{
    var world = new AtmosphereWorld(tiles, Seed, rules);
    using var pf = new StreamWriter(Path.Combine(OutDir, $"passages-{name}.csv"));
    using var log = new StreamWriter(Path.Combine(OutDir, $"warnings-{name}.csv"));
    pf.WriteLine("city,lon,lat,storms_hit,direct_hits,gale_hours,core_hours,eye_hits,warn_lead_h_sum,sign_lead_h_sum,gale_passages,avg_gale_dur_h");
    log.WriteLine("city,id,formed,arrival,sign_h,warning_h,outlook_h,alert_h,gale");
    int total = 0, errors = 0, stale = 0, outlookMisses = 0;
    foreach (var (city, place) in cities24)
    {
        double expected = world.Expected(place);
        var hours = Enumerable.Range(0, 21).SelectMany(y => world.Year(place, expected, y)).ToArray();
        var source = new ReplayHours(hours);
        var arrivals = new Dictionary<ulong, TyphoonApproach>();
        for (int h = 0; h < hours.Length; h++)
            if (hours[h].InTyphoon)
            {
                var passage = hours[h].Passage ?? throw new InvalidDataException("Missing passage");
                arrivals.TryAdd(passage.Id, new(passage, h * HourTicks));
            }

        // Independent oracle for the single upcoming storm slot. A nearer arrival
        // can hide another. Keep that delay separate from late formation.
        var due = new Dictionary<long, TyphoonApproach>();
        foreach (var a in arrivals.Values.OrderBy(a => a.Arrival))
            for (long h = Math.Max(0, a.Arrival / HourTicks - TyphoonApproach.SignHours); h * HourTicks < a.Arrival; h++)
                if (a.Passage.Formed <= h * HourTicks) due.TryAdd(h, a);
        for (long h = 0; h < 20 * YearHours + 14 * 24; h++)
        {
            long tick = h * HourTicks;
            var next = TyphoonApproach.Next(source, tick);
            bool found = due.TryGetValue(h, out var want);
            if (found != next.HasValue || (found && (next?.Passage.Id != want.Passage.Id || next?.Arrival != want.Arrival)))
                throw new InvalidDataException($"{name} {city} hour {h}: unexpected approach");
            if (next is not { } n) continue;
            var pass = new TyphoonPass(n.Passage.Id, 0, n.Arrival, n.Strong ? 1f : 0f, false, n.Passage.Formed);
            bool outlook = n.Arrival - 12 * HourTicks <= tick;
            if (outlook != (tick >= pass.Warning) || tick < n.Passage.Formed)
                throw new InvalidDataException($"{name} {city} hour {h}: outlook disagrees with warning");
        }

        int hit = 0, direct = 0, galeH = 0, coreH = 0, eyes = 0, gales = 0;
        double warnSum = 0, signSum = 0;
        foreach (var a in arrivals.Values)
        {
            var s = a.Passage.Storm;
            if (s.Start < 0 || s.Start >= 20 * YearTicks) continue;
            hit++;
            var visit = TyphoonApproach.Visits(source, a.Arrival).Single(v => v.Passage.Id == s.Id);
            long warning = Math.Max(s.Start, a.Arrival - 12 * HourTicks);
            if (visit.Arrival != a.Arrival || visit.Warning != warning ||
                !TyphoonApproach.Within(source, warning, 12).Any(x => x.Passage.Id == s.Id && x.Arrival == a.Arrival))
                throw new InvalidDataException($"{name} {city} storm {s.Id}: map or forecast time mismatch");
            double sign = Math.Min(TyphoonApproach.SignHours, (a.Arrival - s.Start) / (double)HourTicks);
            double warn = (a.Arrival - warning) / (double)HourTicks;
            // Birth ticks need not fall on an hour. Check the exact boundaries
            // separately from the UI caches, assuming reads at each bucket start.
            bool Matches(long tick) => TyphoonApproach.Next(source, tick) is { } next &&
                next.Passage.Id == s.Id && next.Arrival == a.Arrival;
            long start = Math.Max(s.Start, a.Arrival - TyphoonApproach.SignHours * HourTicks);
            // Signs refer to the nearest eligible storm only. Another storm can
            // arrive between this one's sign and warning (Sapporo, frozen rules).
            var nearest = arrivals.Values.Where(x => x.Passage.Formed <= start && x.Arrival > start &&
                x.Arrival <= start + TyphoonApproach.SignHours * HourTicks).MinBy(x => x.Arrival);
            if (Matches(start - 1) || (start < a.Arrival && TyphoonApproach.Next(source, start)?.Passage.Id != nearest.Passage.Id) ||
                (warning < a.Arrival && !Matches(warning))) errors++;
            long forecast = Math.Max(s.Start, a.Arrival - 120 * HourTicks);
            if (!TyphoonApproach.Within(source, forecast, 120).Any(x => x.Passage.Id == s.Id && x.Arrival == a.Arrival) ||
                TyphoonApproach.Within(source, forecast - 1, 120).Any(x => x.Passage.Id == s.Id))
                throw new InvalidDataException($"{name} {city} storm {s.Id}: ship forecast mismatch");
            // Prime each real cache at the last interval before warning. Read it
            // again before and at eligibility, then at arrival to catch stale text.
            bool CachedWarning(int interval)
            {
                var cache = new TyphoonApproach.Cache(interval);
                bool Named(long tick)
                {
                    cache.Refresh(source, tick);
                    return cache.Value is { } n && n.Passage.Id == s.Id && n.Arrival == a.Arrival &&
                        tick >= n.Arrival - 12 * HourTicks;
                }
                if (warning > 0 && (Named((warning - 1) / interval * interval) || Named(warning - 1)))
                    throw new InvalidDataException($"{name} {city} storm {s.Id}: early cached forecast");
                bool visible = Named(warning);
                if (Named(a.Arrival))
                    throw new InvalidDataException($"{name} {city} storm {s.Id}: stale after arrival");
                return visible;
            }
            double alert = CachedWarning((int)HourTicks / 10) ? warn : 0;
            double first = CachedWarning((int)HourTicks) ? warn : 0;
            if (warn > 0 && alert == 0) stale++;
            if (warn > 0 && first == 0) outlookMisses++;
            warnSum += warn;
            signSum += sign;
            log.WriteLine($"{city},{s.Id},{s.Start},{a.Arrival},{F(sign)},{F(warn)},{F(first)},{F(alert)},{a.Strong}");

            var pass = AtmosphereStormSite.Pass(s, place.LongitudeDeg, place.LatitudeDeg);
            int gale = pass.Count(h => h.WindMs >= TyphoonApproach.GaleMs);
            if (gale > 0) gales++;
            galeH += gale;
            coreH += pass.Count(h => h.WindMs >= 33);
            double own = AtmosphereStormWinds.OwnSize(s);
            bool close = false, eye = false;
            foreach (var h in pass)
            {
                long tick = h.At * HourTicks;
                if (tick >= s.End || s.WindAt(tick) < 33) continue;
                long i = Math.DivRem(tick - s.Start, AtmosphereStorm.Step, out long rem);
                double f = rem / (double)AtmosphereStorm.Step;
                var left = s.Path[i];
                var right = s.Path[i + 1];
                double size = left.SizeDeg + f * (right.SizeDeg - left.SizeDeg);
                double peak = AtmosphereStormWinds.Shape(s.WindAt(tick), AtmosphereStormWinds.Width(own, size, place.LatitudeDeg)).Peak;
                close |= h.Distance < peak;
                eye |= h.Distance < .55 * peak && left.Northern + f * (right.Northern - left.Northern) < .55 &&
                    left.Land + f * (right.Land - left.Land) < .5;
            }
            if (close) direct++;
            if (eye) eyes++;
        }
        total += hit;
        pf.WriteLine($"{city},{F(place.LongitudeDeg, "F2")},{F(place.LatitudeDeg, "F2")},{hit},{direct},{galeH},{coreH},{eyes},{F(warnSum)},{F(signSum)},{gales},{F((double)galeH / gales, "F2")}");
    }
    Console.WriteLine($"{name}: {total} arrivals, {errors} timing mismatches, {stale} alert and {outlookMisses} outlook windows missed by caches");
    if (total == 0 || errors > 0 || stale > 0 || outlookMisses > 0) Environment.ExitCode = 1;
}

sealed class ReplayHours(WeatherMoment[] hours) : WeatherSource
{
    protected override bool Has(long hour) => hour >= 0 && hour < hours.Length;
    protected override WeatherMoment Get(long hour) => hours[hour];
}
