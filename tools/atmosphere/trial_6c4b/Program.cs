// SPDX-License-Identifier: GPL-3.0-or-later
// Isolated 6C-4b offline typhoon-birth and autumn trial. Leaves src/Climate untouched.
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using PlanetsmithLocalWeather;

const string OutDir = ".local/atmosphere/6c4b";
const int Seed = -1401110502;
const long HourTicks = AtmosphereStorm.Hour;
const long YearTicks = 60L * 24 * HourTicks;
var Inv = CultureInfo.InvariantCulture;

Directory.CreateDirectory(OutDir);
var sw = Stopwatch.StartNew();

static AtmosphereTiles LoadSampleTiles(string path)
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
    return new AtmosphereTiles(lon, lat, land, ocean, height, winter, summer, Read(360), Read(360));
}

string F(double v, string fmt = "F4") => double.IsFinite(v) ? v.ToString(fmt, Inv) : "";

var tiles = LoadSampleTiles(".local/atmosphere/6c2/sample.bin");
var winds = new AtmosphereWinds(AtmosphereGrid.Build(tiles));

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

double CalibrateRate(string name, BirthTrialConfig cfg)
{
    double lo = 0.02, hi = 0.20, bestRate = cfg.Rate, bestErr = double.MaxValue;
    for (int step = 0; step < 6; step++)
    {
        double mid = 0.5 * (lo + hi);
        var s = new AtmosphereStorms(winds, tiles, Seed, WindRules.Current, cfg with { Rate = mid });
        var all = s.Through(19);
        int count = all.Count(x => x.Start >= 10 * YearTicks && x.Start < 20 * YearTicks);
        double rateYr = count / 10.0;
        double err = Math.Abs(rateYr - 70.0);
        if (err < bestErr) { bestErr = err; bestRate = mid; }
        Console.WriteLine($"  [{name}] bisect {step + 1}: rate={mid:F6} -> {rateYr:F1} births/yr (y10-19)");
        if (rateYr < 70.0) lo = mid; else hi = mid;
        if (err <= 1.0) break;
    }
    return bestRate;
}

var baseCfg = BirthTrialConfig.Default;
var arms = new (string Name, BirthTrialConfig Cfg, bool Calibrate)[]
{
    ("B0_control", baseCfg, false),
    ("B1_late4", baseCfg with { Late = 4 }, false),
    ("B2_late5", baseCfg with { Late = 5 }, false),
    ("B3_wake", baseCfg with { Late = 5, SeaDecayH = 48, AirDecayH = 24, OldestH = 144 }, true),
    ("B4_wake_space", baseCfg with { Late = 5, SeaDecayH = 48, AirDecayH = 24, OldestH = 144, ApartDeg = 10.0 }, true),
    ("B5_wake_spin", baseCfg with { Late = 5, SeaDecayH = 48, AirDecayH = 24, OldestH = 144, ApartDeg = 10.0, Rise = 1.0 }, true),
};

using var ratesFile = new StreamWriter(Path.Combine(OutDir, "rates.csv"));
ratesFile.WriteLine("arm,late,sea_decay_h,air_decay_h,oldest_h,apart_deg,rise,rate,births_y40_59_yr");

foreach (var (name, rawCfg, calibrate) in arms)
{
    var cfg = calibrate ? rawCfg with { Rate = CalibrateRate(name, rawCfg) } : rawCfg;
    var storms = new AtmosphereStorms(winds, tiles, Seed, WindRules.Current, cfg);
    var all = storms.Through(59);

    long t40 = 40 * YearTicks, t60 = 60 * YearTicks;
    int count40 = 0;
    using (var outF = new StreamWriter(Path.Combine(OutDir, $"storms-{name}-y40_59.csv")))
    {
        outF.WriteLine("id,start_tick,end_tick,death_tick,fix_idx,tick,lon,lat,east,north,wind_ms,size_deg,northern,land,damp");
        foreach (var s in all)
        {
            if (s.Start < t40 || s.Start >= t60) continue;
            count40++;
            string death = s.Death.HasValue ? s.Death.Value.ToString(Inv) : "";
            for (int i = 0; i < s.Shown; i++)
            {
                ref readonly StormFix fx = ref s.Path[i];
                outF.WriteLine($"{s.Id},{s.Start},{s.End},{death},{i},{fx.Tick},{F(fx.Longitude)},{F(fx.Latitude)},{F(fx.East)},{F(fx.North)},{F(fx.WindMs)},{F(fx.SizeDeg)},{F(fx.Northern)},{F(fx.Land)},{F(fx.Damp)}");
            }
        }
    }

    var y019 = Array.FindAll(all, s => s.Start >= 0 && s.Start < 20 * YearTicks);
    using (var bf = new StreamWriter(Path.Combine(OutDir, $"benchmarks-{name}.csv")))
    {
        bf.WriteLine("place,annual_mm,expected_mm,set_aside");
        foreach (var bm in benchmarks)
        {
            double expected = AtmosphereStormSite.Expected(y019, bm.Lon, bm.Lat);
            double setAside = AtmosphereStormSite.Share(expected, bm.AnnualMm).SetAside;
            bf.WriteLine($"{bm.Name},{F(bm.AnnualMm, "F0")},{F(expected, "F2")},{F(setAside)}");
        }
    }

    ratesFile.WriteLine($"{name},{cfg.Late},{F(cfg.SeaDecayH, "F0")},{F(cfg.AirDecayH, "F0")},{cfg.OldestH},{F(cfg.ApartDeg, "F1")},{F(cfg.Rise, "F2")},{F(cfg.Rate, "F12")},{F(count40 / 20.0, "F2")}");
    Console.WriteLine($"[{name}] rate={cfg.Rate:F6} y40-59={count40} ({count40 / 20.0:F2}/yr) elapsed={sw.Elapsed.TotalSeconds:F1} s");
}

// Verify B0_control matches 6c1_current exactly (same line count & identical bytes)
var refBytes = File.ReadAllText(".local/atmosphere/6c4/storms-6c1_current-y40_59.csv");
var b0Bytes = File.ReadAllText(Path.Combine(OutDir, "storms-B0_control-y40_59.csv"));
if (refBytes != b0Bytes)
    throw new InvalidOperationException("B0_control did not match 6c1_current identically!");
Console.WriteLine("B0_control matches .local/atmosphere/6c4/storms-6c1_current-y40_59.csv byte-for-byte.");
