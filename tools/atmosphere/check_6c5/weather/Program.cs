// SPDX-License-Identifier: GPL-3.0-or-later
using PlanetsmithLocalWeather;
using System.Runtime.InteropServices;

const string root = ".local/atmosphere/6c5", output = root + "/weather";
double[] Read(BinaryReader reader, int n)
{
    var values = new double[n];
    reader.BaseStream.ReadExactly(MemoryMarshal.AsBytes(values.AsSpan()));
    return values;
}

(AtmosphereTiles Raw, AtmosphereTiles Trial, int Seed) Load(string name)
{
    using var r = new BinaryReader(File.OpenRead($"{root}/{name}.bin"));
    int n = r.ReadInt32(), seed = r.ReadInt32();
    var raw = new AtmosphereTiles(Read(r, n), Read(r, n), Read(r, n).Select(x => x > 0).ToArray(),
        Read(r, n).Select(x => x > 0).ToArray(), Read(r, n), Read(r, n), Read(r, n), Read(r, 360), Read(r, 360));
    return (raw, raw with { WinterC = Read(r, n), SummerC = Read(r, n) }, seed);
}

void Tracks(string label, AtmosphereTiles tiles, int seed, AtmosphereTiles? steering = null, int firstYear = 0)
{
    var storms = new AtmosphereStorms(new(AtmosphereGrid.Build(tiles)), tiles, seed);
    if (steering != null) storms.Steering = new(new AtmosphereWinds(AtmosphereGrid.Build(steering)));
    WriteTracks(label, storms, firstYear);
}

void WriteTracks(string label, AtmosphereStorms storms, int firstYear)
{
    using var f = new StreamWriter($"{output}/{label}.csv");
    f.WriteLine("id,tick,lon,lat,wind_ms,land,travel");
    foreach (var s in storms.Through(firstYear + 19).Where(s => s.Start >= firstYear * 1440L * AtmosphereStorm.Hour))
        foreach (var fix in s.Path.Take(s.Shown))
        {
            if (!double.IsFinite(fix.Longitude + fix.Latitude + fix.WindMs + fix.East + fix.North + fix.Damp + fix.SizeDeg + fix.Land))
                throw new InvalidDataException($"{label} {s.Id}");
            f.WriteLine($"{s.Id},{fix.Tick},{fix.Longitude:F5},{fix.Latitude:F5},{fix.WindMs:F4},{fix.Land},{double.Hypot(fix.East, fix.North)}");
        }
    Console.WriteLine(label);
}

var (earth, _, earthSeed) = Load("real");
using var fields = new BinaryReader(File.OpenRead($"{output}/regional.bin"));
int size = earth.LatitudeDeg.Length;
var regional = earth with { WinterC = Read(fields, size), SummerC = Read(fields, size) };

// Vary only the ocean, retaining the previous regional land and lake fields.
AtmosphereTiles Ocean(string arm, int fade = 35)
{
    var (mean, span, extra) = arm switch
    {
        "original" => (0d, 0d, 0d),
        "mean" => (1d, 0d, 0d),
        "span" => (0d, 1d, 0d),
        "partial" => (1d, .75, 0d),
        "shelf" => (1d, 1d, 1.5),
        "shelf-partial" => (1d, .75, 1.5),
        "regional" => (1d, 1d, 0d),
        _ => throw new ArgumentException(arm)
    };
    if (arm == "regional") return regional;
    double[] winter = [..regional.WinterC], summer = [..regional.SummerC];
    for (int i = 0; i < size; i++)
    {
        if (!earth.IsOcean[i]) continue;
        double lat = Math.Abs(earth.LatitudeDeg[i]);
        double rise = AtmosphereGrid.Ramp(lat, 10, 20) * (1 - AtmosphereGrid.Ramp(lat, fade, fade + 10));
        double mid = .5 * ((1 - mean) * (earth.SummerC[i] + earth.WinterC[i]) + mean * (summer[i] + winter[i])) + extra * rise;
        double half = .5 * ((1 - span) * (earth.SummerC[i] - earth.WinterC[i]) + span * (summer[i] - winter[i]));
        winter[i] = mid - half;
        summer[i] = mid + half;
    }
    return regional with { WinterC = winter, SummerC = summer };
}

if (args is ["planets"] or ["winds"] or ["easing"] or ["sites", "land" or "planet" or "eased" or "cooling"] or ["stress", "sweep" or "edges" or "limits" or "box" or "eased" or "predict"])
{
    (AtmosphereTiles, AtmosphereTiles, int) Planet(string name)
    {
        using var r = new BinaryReader(File.OpenRead($"{output}/planets/{name}.bin"));
        int n = r.ReadInt32(), seed = r.ReadInt32();
        var raw = new AtmosphereTiles(Read(r, n), Read(r, n), Read(r, n).Select(x => x > 0).ToArray(),
            Read(r, n).Select(x => x > 0).ToArray(), Read(r, n), Read(r, n), Read(r, n), Read(r, 360), Read(r, 360));
        return (raw, raw with { WinterC = Read(r, n), SummerC = Read(r, n) }, seed);
    }
    if (args[0] == "sites")
    {
        var (tiles, _, seed) = Planet("11-dev");
        SiteStress.Run(output, tiles, seed, args[1]);
    }
    else if (args is ["winds"])
    {
        // Numbers for the settings page, on Earth and on ordinary and extreme planets.
        using var f = new StreamWriter($"{output}/easing/page.csv");
        f.WriteLine("world,wind_mean,wind_calm,wind_windy,lows,places,seconds");
        void Page(string name, AtmosphereTiles t, int seed)
        {
            var systems = new AtmosphereSystems(new AtmosphereWinds(AtmosphereGrid.Build(t)), seed);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var w = PlanetWinds.Of(systems, t)!.Value;
            f.WriteLine(FormattableString.Invariant($"{name},{w.MeanMs:F2},{w.CalmMs:F2},{w.WindyMs:F2},{w.Lows:F1},{w.Places},{clock.Elapsed.TotalSeconds:F2}"));
        }
        var era = Load("era5");
        foreach (int seed in new[] { era.Seed, 1, 2, 3, 4, 5, 6, 7 }) Page($"era5 seed {seed}", era.Raw, seed);
        Page("real", earth, earthSeed);
        foreach (string name in new[] { "11-dev", "parity-beta", "11-dev-earth30", "parity-beta-earth40" })
        {
            var (t, _, seed) = Planet(name);
            Page(name, t, seed);
            if (name != "11-dev") continue;
            foreach (double by in new[] { -20d, -10, 14 }) Page($"{name} {by:+0;-0}", PlanetCheck.Warmer(t, by), seed);
            Page($"{name} season x3", PlanetCheck.Seasons(t, 3), seed);
            Page($"{name} season x0", PlanetCheck.Seasons(t, 0), seed);
            Page($"{name} flat", PlanetCheck.Fall(t, 0), seed);
        }
    }
    else if (args is ["easing"])
        Checker.Run(output, name =>
        {
            if (name == "real") return (earth, earthSeed);
            var (raw, _, seed) = name == "era5" ? Load(name) : Planet(name);
            return (raw, seed);
        });
    else if (args is [_, "predict"])
    {
        foreach (var (name, t) in new[] { ("era5", Load("era5").Raw), ("real", earth), ("regional", regional), ("earth-calibrated", Ocean("shelf-partial", 27)),
            ("11-dev", Planet("11-dev").Item1), ("parity-beta", Planet("parity-beta").Item1), ("11-dev-earth30", Planet("11-dev-earth30").Item1), ("11-dev-earth40", Planet("11-dev-earth40").Item1) })
            Console.WriteLine($"{name} {Stress.Pattern(t)} tries {Stress.Tries(t):F1}");
        Stress.Predict(output, Planet);
    }
    else if (args[0] == "stress") Stress.Run(output, args[1], Planet);
    else Planets.Run(output, Ocean("shelf-partial", 27), earthSeed, Planet);
    return;
}

const string trial = output + "/ocean";
Directory.CreateDirectory(trial);
var cases = new List<(string Name, AtmosphereTiles Tiles)>();
string cityFile = $"{output}/cities.csv";
const string bands = output + "/bands";
var paired = new Dictionary<string, AtmosphereWorld>();
AtmosphereStorms? exposure = null;
if (args is ["game"])
{
    var shared = Ocean("shelf-partial", 27);
    var wind = new AtmosphereWinds(AtmosphereGrid.Build(shared));
    var catalogue = new AtmosphereStorms(wind, shared, earthSeed);
    Directory.CreateDirectory($"{output}/game");
    WriteTracks("game/fixed", catalogue, 0);
    Game.Check(output, shared, earthSeed, wind, catalogue);
    return;
}
bool northward = args is ["northward"], tropicalRun = northward || args is ["tropics"];
string tropicFolder = northward ? "northward" : "tropics", tropics = $"{output}/{tropicFolder}";
TropicalTrial? tropical = null;
bool radius = args is ["radius"];
bool validation = args is ["validate-taper"];
bool taper = validation || args is ["taper"];
int firstYear = validation ? 60 : 0, yearCount = validation ? 20 : 10;
string experiment = validation ? "validation" : "taper";
if (radius || taper || tropicalRun || args is ["exposure"])
{
    var ocean = Ocean("shelf-partial", 27);
    var wind = new AtmosphereWinds(AtmosphereGrid.Build(ocean));
    exposure = new(wind, ocean, earthSeed);
    cases.Add(("27-shared", ocean));
    paired.Add("27-shared", new(wind, earthSeed, exposure));
    Directory.CreateDirectory($"{output}/exposure");
    cityFile = $"{output}/exposure/replay.csv";
    if (tropicalRun)
    {
        Directory.CreateDirectory(tropics);
        WriteTracks($"{tropicFolder}/fixed", exposure, 0);
        cityFile = $"{tropics}/replay.csv";
        tropical = new(tropics, wind, northward);
    }
    else if (taper)
    {
        Directory.CreateDirectory($"{output}/{experiment}");
        WriteTracks($"{experiment}/fixed", exposure, firstYear);
        cityFile = $"{output}/{experiment}/replay.csv";
        if (validation) new PressureTrace(wind).Write($"{output}/{experiment}/trace.csv");
        else WindTrial.Region($"{output}/taper/north.csv", ocean, wind, Load("era5").Raw);
    }
    else if (radius)
    {
        Directory.CreateDirectory($"{output}/radius");
        WriteTracks("radius/fixed", exposure, 0);
        cityFile = $"{output}/radius/replay.csv";
    }
}
else if (args is ["bands"] or ["holdout", _])
{
    Directory.CreateDirectory(bands);
    cityFile = $"{bands}/cities.csv";
    bool holdout = args.Length == 2;
    int[] fades = holdout ? [35, int.Parse(args[1])] : [35, 27, 24, 21];
    var everyday = new AtmosphereWinds(AtmosphereGrid.Build(regional));
    foreach (int fade in fades)
    {
        var ocean = Ocean("shelf-partial", fade);
        var wind = new AtmosphereWinds(AtmosphereGrid.Build(ocean));
        var catalogue = new AtmosphereStorms(wind, ocean, earthSeed);
        if (holdout)
        {
            WriteTracks($"bands/{fade}-60", catalogue, 60);
            continue;
        }
        if (fade != 35)
        {
            WriteTracks($"bands/{fade}-0", catalogue, 0);
            WriteTracks($"bands/{fade}-40", catalogue, 40);
        }
        // The wide shared result is already saved as secondary.
        if (fade != 35)
        {
            cases.Add(($"{fade}-shared", ocean));
            paired.Add($"{fade}-shared", new(wind, earthSeed, catalogue));
        }
        cases.Add(($"{fade}-split", regional));
        paired.Add($"{fade}-split", new(everyday, earthSeed, catalogue));
    }
    if (holdout) return;
}
else if (args is ["ocean"])
{
    foreach (var arm in new[] { "original", "mean", "span", "partial", "shelf", "shelf-partial" })
        Tracks($"ocean/{arm}", Ocean(arm), earthSeed);
    return;
}
else if (args is ["compare", var chosen, var secondary])
{
    foreach (var arm in new[] { "regional", chosen, secondary }.Distinct())
        Tracks($"ocean/{arm}-40", Ocean(arm), earthSeed, firstYear: 40);
    cases.Add(("coast", regional));
    if (chosen != "regional") cases.Add(("combined", Ocean(chosen)));
    cases.Add(("secondary", Ocean(secondary)));
    cityFile = $"{trial}/cities.csv";
}
else if (args.Length == 0)
{
    foreach (var name in new[] { "real", "11-dev", "parity-beta" })
    {
        var (raw, trialTiles, seed) = Load(name);
        Tracks(name + "-steer", raw, seed, trialTiles);
    }
    Tracks("real-regional", regional, earthSeed);
    cases.AddRange([("raw", earth), ("regional", regional), ("era5", Load("era5").Raw)]);
}
else throw new ArgumentException("Expected no arguments, ocean, compare ARM SECONDARY, bands, exposure, radius, taper, validate-taper, tropics, northward, planets, stress PART, easing, sites PART or holdout FADE.");

using var rows = new StreamWriter(cityFile);
rows.WriteLine("arm,tile,mean_ms,below_3_pct,at_least_5_pct,p95_ms,rain_mm,snow_hours,wet_hours,winter_c,summer_c" +
    (paired.Count == 0 ? "" : ",ordinary_p95,typhoon_hours"));
foreach (var (name, tiles) in cases)
{
    string siteFile = paired.ContainsKey(name) || name is "coast" or "combined" or "secondary" ? $"{trial}/coast-sites.csv" : $"{output}/{name}-sites.csv";
    var world = paired.GetValueOrDefault(name) ?? new AtmosphereWorld(tiles, earthSeed);
    var sites = File.ReadLines(siteFile).Select(l => l.Split(','))
        .ToDictionary(a => int.Parse(a[0]), a => a.Skip(1).Select(double.Parse).ToArray());
    using var r = new BinaryReader(File.OpenRead($"{output}/terrain.bin"));
    while (r.BaseStream.Position < r.BaseStream.Length)
    {
        int i = r.ReadInt32(), hills = r.ReadInt32(), count = r.ReadInt32();
        var near = new NearbyTile[count];
        for (int n = 0; n < count; n++)
        {
            int j = r.ReadInt32(), step = r.ReadInt32(), hill = r.ReadInt32();
            near[n] = new(tiles.LongitudeDeg[j], tiles.LatitudeDeg[j], tiles.ElevationM[j], hill,
                !tiles.IsLand[j], tiles.WinterC[j], tiles.SummerC[j], step);
        }
        if (tropical != null && i != 572593) continue;
        if (!taper && exposure != null && i is not (418944 or 395229 or 572593)) continue;
        var p = sites[i];
        var place = new AtmospherePlace(tiles.LongitudeDeg[i], tiles.LatitudeDeg[i], tiles.ElevationM[i],
            tiles.WinterC[i], tiles.SummerC[i], p[0], p[1], p[2], p[3]);
        var local = new AtmosphereLocalWind(place, hills, near);
        double expected = world.Expected(place);
        var hours = Enumerable.Range(firstYear, yearCount).SelectMany(y => world.Year(place, expected, y, local)).ToArray();
        if (tropical != null)
            tropical.Darwin(tropics, world, place, local, hours);
        else if (taper)
        {
            Exposure.Write($"{output}/{experiment}/{i}.csv", world, exposure!, place, local, hours, firstYear);
            WindTrial.Passes($"{output}/{experiment}/{i}-passes.csv", exposure!, place, hours.Length, firstYear);
        }
        else if (radius)
            WindRadius.Write($"{output}/radius", i, world, exposure!, place, local, hours);
        else if (exposure != null)
            Exposure.Write($"{output}/exposure/{i}.csv", world, exposure, place, local, hours);
        double[] speeds = hours.Select(h => (double)h.LocalMs).Order().ToArray();
        double calm = 100d * speeds.Count(v => v < 3) / speeds.Length;
        double strong = 100d * speeds.Count(v => v >= 5) / speeds.Length;
        double rain = hours.Sum(h => (double)h.Mm) / yearCount;
        double snow = hours.Count(h => h.Falling == FallingKind.Snow) / (double)yearCount;
        double wet = hours.Count(h => h.Mm > 0) / (double)yearCount;
        string diagnostics = "";
        if (paired.Count != 0)
        {
            var ordinary = hours.Where(h => !h.InTyphoon).Select(h => h.LocalMs).Order().ToArray();
            diagnostics = $",{ordinary[(int)(.95 * ordinary.Length)]},{hours.Length - ordinary.Length}";
        }
        rows.WriteLine($"{name},{i},{speeds.Average()},{calm},{strong},{speeds[(int)(.95 * speeds.Length)]},{rain},{snow},{wet},{place.WinterC},{place.SummerC}{diagnostics}");
    }
    Console.WriteLine($"{name} cities");
}
