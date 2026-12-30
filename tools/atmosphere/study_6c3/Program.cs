// SPDX-License-Identifier: GPL-3.0-or-later
// Offline comparison of wind rules with the game's own climate files. Run from the repository root.
// Arguments: output folder, calibration or check, then one or more name:births,travel,lower,upper,background,rugged
using System.Globalization;
using System.Runtime.InteropServices;
using PlanetsmithLocalWeather;

const int hours = AtmosphereSystems.YearHours, seeds = 3, years = 10;
using var file = new BinaryReader(File.OpenRead(".local/atmosphere/6c2/sample.bin"));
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
string split = args[1];
var wanted = File.ReadLines(".local/atmosphere/6c1/cities_summary.csv").Select(l => l.Split(',')).Where(c => c[1] == split)
    .Select(c => int.Parse(c[2])).ToHashSet();
var sites = new List<(int Id, AtmospherePlace Place, int Hill, List<NearbyTile> Near, bool City)>();
for (int index = 0; file.BaseStream.Position < file.BaseStream.Length; index++)
{
    int id = file.ReadInt32(), hill = file.ReadInt32();
    var p = Read(4);
    List<NearbyTile> near = [];
    int n = file.ReadInt32();
    for (int k = 0; k < n; k++)
    {
        int i = file.ReadInt32(), step = file.ReadInt32(), hills = file.ReadInt32();
        near.Add(new(lon[i], lat[i], height[i], hills, !land[i], winter[i], summer[i], step));
    }
    // The other cities are dropped here, before any wind is worked out.
    bool city = index < 18;
    if (city ? wanted.Contains(id) : split == "calibration")
        sites.Add((id, new(lon[id], lat[id], height[id], winter[id], summer[id], p[0], p[1], p[2], p[3]), hill, near, city));
}
var cities = sites.Where(s => s.City).ToArray();
var places = sites.Where(s => !s.City).ToArray();
var watch = System.Diagnostics.Stopwatch.StartNew();
if (args[2] == "check")
{
    // Any hour asked for alone, or by another thread, must equal the same hour of a whole year. Then the time for one year.
    var fresh = new AtmosphereWinds(AtmosphereGrid.Build(tiles));
    double worst = 0;
    Parallel.ForEach(cities, s =>
    {
        var one = new AtmosphereSystems(fresh, 7);
        var year = SiteAir.Read(one, one.Between(40 * hours, 41 * hours), s.Place, 40 * hours, hours);
        var two = new AtmosphereSystems(fresh, 7);
        for (int h = hours - 1; h >= 0; h -= 97)
        {
            var hour = SiteAir.Read(two, two.Between(40 * hours + h, 40 * hours + h + 1), s.Place, 40 * hours + h, 1);
            double gap = new[] { year.WindMs[h] - hour.WindMs[0], year.Pressure[h] - hour.Pressure[0], year.LowEast[h] - hour.LowEast[0], year.RainEast[h] - hour.RainEast[0] }.Max(Math.Abs);
            lock (fresh)
                worst = Math.Max(worst, gap);
        }
    });
    Console.WriteLine($"Year 40 read backwards, hour by hour. Largest difference {worst:e1}");
    // How far the background keeps its pattern: slopes at places east of each other, five seeds, 400 days, 12 starting longitudes.
    foreach (double y in new[] { 10.0, 47 })
    {
        double[] apart = [0, 5.625, 11.25, 16.875, 28.125], sums = new double[5];
        for (int seed = 0; seed < 5; seed++)
        {
            var field = new AtmosphereBackground(seed);
            Parallel.For(0, 12, start =>
            {
                var slopes = apart.Select(x =>
                {
                    double[] east = new double[9600], north = new double[9600];
                    field.Add(1, -180 + 30 * start + x, y, 0, new double[9600], east, north);
                    return (east, north);
                }).ToArray();
                for (int k = 0; k < apart.Length; k++)
                {
                    double sum = 0;
                    for (int h = 0; h < 9600; h++)
                        sum += slopes[0].east[h] * slopes[k].east[h] + slopes[0].north[h] * slopes[k].north[h];
                    lock (sums)
                        sums[k] += sum;
                }
            });
        }
        Console.WriteLine($"Background at {y}°, correlation {string.Join(", ", apart.Select((x, k) => $"{x}°: {sums[k] / sums[0]:f2}"))}");
    }
    foreach (var (label, rules) in new[] { ("freeze", WindRules.Frozen), ("current", WindRules.Current), ("freeze", WindRules.Frozen), ("current", WindRules.Current) })
    {
        var world = new AtmosphereSystems(fresh, 0, rules);
        world.Between(-hours, 12 * hours);
        AtmosphereWeather.Year(world, cities[0].Place, 0);
        watch.Restart();
        for (int y = 0; y < 10; y++)
            AtmosphereWeather.Year(world, cities[y % cities.Length].Place, y);
        double yearMs = watch.Elapsed.TotalMilliseconds / 10;
        watch.Restart();
        var near = world.Between(500, 520);
        for (int k = 0; k < 2000; k++)
            SiteSky.Wide(world, near, cities[k % cities.Length].Place, 510);
        Console.WriteLine($"{label}: one colony year {yearMs:f1} ms, one planet cloud point {watch.Elapsed.TotalMilliseconds / 2000:f4} ms");
    }
    return;
}
var winds = new AtmosphereWinds(AtmosphereGrid.Build(tiles));

// Typhoons read the base winds plus passing lows (which depend on Births and Travel), so cache by (Births, Travel).
var typhoonCache = new Dictionary<(double Births, double Travel), ((double[] Ms, double[] From, double[] Mm, double Usual)[,] Cities, (double[] Ms, double[] From, double[] Mm, double Usual)[] Places)>();
((double[] Ms, double[] From, double[] Mm, double Usual)[,] Cities, (double[] Ms, double[] From, double[] Mm, double Usual)[] Places) GetTyphoons(WindRules rules)
{
    var key = (rules.Births, rules.Travel);
    if (typhoonCache.TryGetValue(key, out var cached))
        return cached;
    var typhoons = new (double[] Ms, double[] From, double[] Mm, double Usual)[seeds, cities.Length];
    var placeStorms = new (double[] Ms, double[] From, double[] Mm, double Usual)[places.Length];
    string b = rules.Births.ToString("G", CultureInfo.InvariantCulture), t = rules.Travel.ToString("G", CultureInfo.InvariantCulture);
    string kept = Path.Combine(args[0], $"typhoons-{split}-{b}-{t}.bin");
    bool ready = File.Exists(kept);
    void Keep(Stream stream, bool reading)
    {
        void Block(ref (double[] Ms, double[] From, double[] Mm, double Usual) x, int count)
        {
            double[] usual = [x.Usual];
            if (reading)
                x = (new double[count], new double[count], new double[count], 0);
            foreach (double[] part in new[] { x.Ms, x.From, x.Mm, usual })
                if (reading)
                    stream.ReadExactly(MemoryMarshal.AsBytes(part.AsSpan()));
                else
                    stream.Write(MemoryMarshal.AsBytes(part.AsSpan()));
            x.Usual = usual[0];
        }
        for (int seed = 0; seed < seeds; seed++)
            for (int c = 0; c < cities.Length; c++)
                Block(ref typhoons[seed, c], years * hours);
        for (int c = 0; c < places.Length; c++)
            Block(ref placeStorms[c], 3 * hours);
    }
    if (ready)
        using (var stream = File.OpenRead(kept))
            Keep(stream, true);
    for (int seed = 0; seed < seeds && !ready; seed++)
    {
        var storms = new AtmosphereStorms(winds, tiles, seed, rules);
        storms.Through(AtmosphereStormSite.ExpectedYears - 1);
        (double[], double[], double[], double) Storm(AtmospherePlace p, int count)
        {
            double[] ms = new double[count * hours], from = new double[count * hours], mm = new double[count * hours];
            for (int y = 0; y < count; y++)
            {
                var way = new double[hours];
                var (rain, wind) = AtmosphereStormSite.Year(storms.Through(y), p.LongitudeDeg, p.LatitudeDeg, y, way);
                wind.CopyTo(ms, y * hours);
                rain.CopyTo(mm, y * hours);
                way.CopyTo(from, y * hours);
            }
            return (ms, from, mm, AtmosphereStormSite.Expected(storms.Through(AtmosphereStormSite.ExpectedYears - 1), p.LongitudeDeg, p.LatitudeDeg));
        }
        for (int c = 0; c < cities.Length; c++)
            typhoons[seed, c] = Storm(cities[c].Place, years);
        if (seed == 0)
            for (int c = 0; c < places.Length; c++)
                placeStorms[c] = Storm(places[c].Place, 3);
    }
    if (!ready)
        using (var stream = File.Create(kept))
            Keep(stream, false);
    Console.WriteLine($"Typhoons ({b}, {t}) ready {watch.Elapsed.TotalSeconds:f1} s");
    return typhoonCache[key] = (typhoons, placeStorms);
}

// The thick cloud of a typhoon's rain hides the breeze, as in AtmosphereWorld.Year.
static double[] Cover(SiteWeather weather, in AtmospherePlace place, int seed, int year, double[] storm, double usual)
{
    var rain = storm.AsSpan(year * hours, hours).ToArray();
    double[] all = AtmosphereStormSite.Combine(weather.RainMm, rain, place.AnnualRainMm,
        place.AnnualRainMm * AtmosphereWeather.YearFactor(seed, place, year), usual);
    return [.. weather.Sky.Cover.Select((c, h) => rain[h] > 0 && all[h] >= AtmosphereStormSite.LeastMm ? 1 : c)];
}

bool wantLayers = args.Contains("layers");
foreach (string arm in args.Skip(2).Where(a => a != "layers"))
{
    string name = arm.Split(':')[0];
    double[] v = [.. arm.Split(':')[1].Split(',').Select(x => double.Parse(x, CultureInfo.InvariantCulture))];
    var rules = new WindRules(v[0], v[1], v[2], v[3], v[4], v[5]);
    var (typhoons, placeStorms) = GetTyphoons(rules);
    var data = new double[seeds * cities.Length][];
    var passages = new int[seeds * cities.Length][];
    var worlds = Enumerable.Range(0, seeds).Select(s => new AtmosphereSystems(winds, s, rules)).ToArray();
    var still = new AtmosphereSystems(winds, 0, WindRules.Frozen);
    const int columns = 8;
    Parallel.For(0, data.Length, job =>
    {
        int seed = job / cities.Length, c = job % cities.Length;
        var (id, place, hill, near, _) = cities[c];
        var local = new AtmosphereLocalWind(place, hill, near, rules);
        var x = data[job] = new double[years * hours * columns];
        var steady = SiteAir.Read(still, [], place, 0, years * hours);
        passages[job] = new int[years];
        foreach (var p in AtmosphereWeather.Passings(worlds[seed].Between(0, years * hours), place, 0, years * hours))
            passages[job][(int)(p.Hour / hours)]++;
        for (int y = 0; y < years; y++)
        {
            var weather = AtmosphereWeather.Year(worlds[seed], place, y);
            var cover = Cover(weather, place, seed, y, typhoons[seed, c].Mm, typhoons[seed, c].Usual);
            for (int h = 0; h < hours; h++)
            {
                int t = y * hours + h, k = t * columns;
                var (ms, from) = local.At(t, weather.WindMs[h], weather.WindFrom[h], cover[h], weather.UsualC[h]);
                var (stormMs, stormFrom) = (typhoons[seed, c].Ms[t], typhoons[seed, c].From[t]);
                (x[k], x[k + 1], x[k + 2]) = (steady.WindMs[t], weather.WindMs[h], ms);
                (x[k + 3], x[k + 4]) = (Math.Max(ms, stormMs), AtmosphereStormSite.Together(ms, from, stormMs, stormFrom));
                (x[k + 5], x[k + 6], x[k + 7]) = (weather.RainMm[h], weather.PressureHpa[h], weather.Sky.Cover[h]);
            }
        }
    });
    using (var output = new BinaryWriter(File.Create(Path.Combine(args[0], $"{name}-{split}.bin"))))
        foreach (var x in data)
            output.Write(MemoryMarshal.AsBytes(x.AsSpan()));
    File.WriteAllLines(Path.Combine(args[0], $"{name}-{split}.txt"),
        data.Select((_, j) => $"{j / cities.Length},{cities[j % cities.Length].Id},{string.Join(' ', passages[j])}"));
    if (places.Length > 0)
    {
        var rows = new string[places.Length];
        Parallel.For(0, places.Length, c =>
        {
            var (id, place, hill, near, _) = places[c];
            var local = new AtmosphereLocalWind(place, hill, near, rules);
            double regional = 0, ordinary = 0, final = 0;
            for (int y = 0; y < 3; y++)
            {
                var weather = AtmosphereWeather.Year(worlds[0], place, y);
                var cover = Cover(weather, place, 0, y, placeStorms[c].Mm, placeStorms[c].Usual);
                for (int h = 0; h < hours; h++)
                {
                    double ms = local.At(y * hours + h, weather.WindMs[h], weather.WindFrom[h], cover[h], weather.UsualC[h]).Ms;
                    (regional, ordinary, final) = (regional + weather.WindMs[h], ordinary + ms, final + Math.Max(ms, placeStorms[c].Ms[y * hours + h]));
                }
            }
            rows[c] = $"{id},{regional / (3 * hours)},{ordinary / (3 * hours)},{final / (3 * hours)}";
        });
        File.WriteAllLines(Path.Combine(args[0], $"{name}-terrain.csv"), rows);
        if (!wantLayers)
        {
            Console.WriteLine($"{name} done {watch.Elapsed.TotalSeconds:f1} s");
            continue;
        }
        // Six-hourly wind at the 6C-2 layer points, seed 0, without terrain.
        string[] points = File.ReadAllLines(".local/atmosphere/6c2/layers/points.txt");
        var layers = new double[points.Length][];
        var all = worlds[0].Between(0, years * hours);
        Parallel.For(0, points.Length, c =>
        {
            var at = points[c].Split(' ').Select(s => double.Parse(s, CultureInfo.InvariantCulture)).ToArray();
            var place = new AtmospherePlace(at[0], at[1], 0, 0, 0, 1000, 1, 0, 0);
            var x = layers[c] = new double[years * hours / 6 * 6];
            var air = SiteAir.Read(worlds[0], all, place, 0, years * hours);
            for (int h = 0, k = 0; h < years * hours; h += 6)
            {
                double from = air.WindFrom[h] * Math.PI / 180;
                bool calm = double.IsNaN(from);
                x[k++] = calm ? 0 : -Math.Sin(from) * air.WindMs[h];
                x[k++] = calm ? 0 : -Math.Cos(from) * air.WindMs[h];
                (x[k++], x[k++]) = (air.LowEast[h] * AtmosphereWinds.LowerMs, air.LowNorth[h] * AtmosphereWinds.LowerMs);
                (x[k++], x[k++]) = (air.HighEast[h] * AtmosphereWinds.UpperMs, air.HighNorth[h] * AtmosphereWinds.UpperMs);
            }
        });
        using var file2 = new BinaryWriter(File.Create(Path.Combine(args[0], $"{name}-layers.bin")));
        foreach (var x in layers)
            file2.Write(MemoryMarshal.AsBytes(x.AsSpan()));
    }
    Console.WriteLine($"{name} done {watch.Elapsed.TotalSeconds:f1} s, {worlds.Sum(w => w.Between(0, years * hours).Count)} systems");
}
