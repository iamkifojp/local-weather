// SPDX-License-Identifier: GPL-3.0-or-later
using PlanetsmithLocalWeather;
using static PlanetsmithLocalWeather.StormSchedule;

if (args.FirstOrDefault() == "--calendar")
{
    Console.WriteLine("world,id,source,start,end,tick,lon,lat,belt,strength,residual,flag,spaced,naturalEnd");
    foreach (string path in args.Skip(1))
    {
        string name = Path.GetFileNameWithoutExtension(path).Replace("full-local-weather-", "");
        var calendar = new Calendar(path);
        foreach (var row in calendar.Comparison(name)) Console.WriteLine(row);
    }
    return;
}

Console.WriteLine("world,id,source,start,end,tick,lon,lat,belt,strength,residual,flag");
foreach (string path in args)
{
    string name = Path.GetFileNameWithoutExtension(path).Replace("full-local-weather-", "");
    var years = Enumerable.Range(-1, 4);
    var forward = new Calendar(path);
    var rows = years.ToDictionary(y => y, y => forward.Rows(name, y).ToArray());
    var reverse = new Calendar(path);
    foreach (int year in years.Reverse())
        if (!rows[year].SequenceEqual(reverse.Rows(name, year))) throw new InvalidDataException("Cold rebuild");
    foreach (int year in years)
        foreach (string row in rows[year]) Console.WriteLine(row);
}

// Offline adapter for TileTyphoons.Calendar. Only formation and motion are needed here.
sealed class Calendar
{
    private sealed record Source(int Tile, double Longitude, double Belt, float Winter, float Summer,
        double Distance, double Latitude);
    private readonly int seed;
    private readonly float[][] shifts;
    private readonly Source?[] sources = new Source[144];
    private readonly float[,] phases = new float[144, 60];
    private readonly double formationScale;
    private readonly Dictionary<long, List<TyphoonTrack>> years = [], spaced = [];
    private readonly TyphoonSurface map;

    internal Calendar(string path)
    {
        using var file = File.OpenText(path);
        string[] Header() => file.ReadLine()!.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var meta = Header();
        seed = int.Parse(meta[2]);
        map = new(double.Parse(meta[4]) / 100 * 180 / Math.PI);
        shifts = [Header().Skip(1).Select(float.Parse).ToArray(), Header().Skip(1).Select(float.Parse).ToArray()];
        if (shifts.Any(s => s.Length != 360)) throw new InvalidDataException();
        map.SetBelts(false, shifts[0]);
        map.SetBelts(true, shifts[1]);
        file.ReadLine();
        List<(int Region, Source Place)> places = [];
        int count = 0;
        while (file.ReadLine() is { } line)
        {
            var r = line.Split('\t');
            int id = int.Parse(r[0]);
            if (id != count++) throw new InvalidDataException("Incomplete grid");
            double lon = double.Parse(r[1]), latitude = double.Parse(r[2]), belt = double.Parse(r[3]);
            if (r[4] == "W") continue;
            if (r[4] == "L")
            {
                map.AddLand(lon, belt);
                map.AddShore(lon, latitude);
                continue;
            }
            if (r[4] != "O") throw new InvalidDataException();
            float lo = RegionalWind.QuantizeHalf(float.Parse(r[5])), hi = RegionalWind.QuantizeHalf(float.Parse(r[6]));
            map.AddOcean(lon, belt, lo, hi);
            double lat = Math.Abs(belt);
            if (!(hi is >= (float)TyphoonSchedule.WarmSea and < 999 && lo > -999 && lo <= hi) ||
                !(lat is >= 8 and < 20) || latitude * belt <= 0 ||
                MathF.Round(float.Parse(r[11]) + 8192f) - 8192 > -TyphoonSchedule.DeepSea) continue;
            double x = (lon + 540) % 360;
            int column = (int)(x / 10), row = lat < 14 ? 0 : 1;
            double dx = x - column * 10 - 5, dy = lat - row * 6 - 11;
            places.Add(((belt < 0 ? 72 : 0) + row * 36 + column,
                new(id, lon, belt, lo, hi, dx * dx + dy * dy, latitude)));
        }
        if (count != int.Parse(meta[6]) || count != 590492) throw new InvalidDataException("Full exports only");
        foreach (var (region, s) in places.OrderBy(p => p.Place.Distance).ThenBy(p => p.Place.Tile))
            if (sources[region] == null && map.OpenSea(s.Longitude, s.Latitude)) sources[region] = s;
        map.ForgetShores();

        double expected = 0;
        for (int region = 0; region < sources.Length; region++)
        {
            if (sources[region] is not { } s) continue;
            double openness = map.Openness(s.Longitude, s.Belt);
            int offset = (int)Math.Round(s.Longitude / 15) * Hour;
            for (int d = 0; d < 60; d++)
            {
                int tick = (d - TyphoonSchedule.SeaLagDays) * Day + Day / 2;
                int noon = (int)Math.Floor((tick + offset) / (double)Day) * Day + Day / 2 - offset;
                float cycle = (float)noon / Day % 60f / 60f;
                float phase = phases[region, d] = RegionalWind.QuantizeHalf(
                    -Math.Sign(s.Latitude) * MathF.Cos(2f * MathF.PI * (cycle - 10f / 12f)));
                expected += TyphoonSchedule.FormationChance(TyphoonSchedule.SeaAt(s.Winter, s.Summer, phase), openness);
            }
        }
        formationScale = TyphoonSchedule.FormationScale(expected, 1);
        Console.Error.WriteLine($"{path} sources={sources.Count(s => s != null)} expected={expected} scale={formationScale}");
        foreach (float lat in new[] { -25f, 25f })
            if (Math.Abs(Belt(-180, lat) - Belt(180, lat)) > 1e-6) throw new InvalidDataException("Seam");
    }

    private float Belt(float longitude, float latitude)
    {
        var a = shifts[latitude < 0 ? 1 : 0];
        float pos = ((longitude + 180) % 360 + 360) % 360;
        int i = (int)pos;
        float shift = a[i] + (a[(i + 1) % 360] - a[i]) * (pos - i);
        return latitude - shift * MathF.Sin(2 * latitude * (MathF.PI / 180));
    }

    internal IEnumerable<string> Comparison(string world)
    {
        for (int year = -2; year <= 3; year++)
        {
            var ends = Tracks(seed, year).ToDictionary(t => t.Id, t => t.EndTick);
            foreach (var t in Rolled(seed, year, 0))
            {
                float lon = (float)t.Longitude, lat = (float)t.Belt;
                for (int i = 0; i < 8; i++) lat += (float)t.Belt - Belt(lon, lat);
                if (Math.Abs(Belt(lon, lat) - t.Belt) > map.TileDegrees)
                    throw new InvalidDataException("Source inversion");
                bool spaced = ends.TryGetValue(t.Id, out long end);
                yield return $"{world},{t.Id},{t.Source},{t.Start},{end},{t.Start},{t.Longitude},{lat},{t.Belt},,,,{spaced},{t.EndTick}";
            }
        }
        var sample = Enumerable.Range(20, 40).SelectMany(y => Tracks(seed, y))
            .GroupBy(t => t.Source).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First()
            .OrderBy(t => t.Start).ThenBy(t => t.Id).Take(20).ToArray();
        if (sample.Length != 20) throw new InvalidDataException("Insufficient births");
        foreach (var row in Positions(world, sample)) yield return row + ",True,";
    }

    internal IEnumerable<string> Rows(string world, int year) => Positions(world, Tracks(seed, year));

    private IEnumerable<string> Positions(string world, IEnumerable<TyphoonTrack> tracks)
    {
        foreach (var t in tracks)
        {
            if (t.EndTick <= 0) continue;
            for (long tick = t.Start; tick < t.EndTick; tick += 6 * Hour)
            {
                var c = t.CentreAt(tick)!.Value;
                float lon = (float)c.Longitude, lat = (float)c.Belt;
                for (int i = 0; i < 8; i++) lat += (float)c.Belt - Belt(lon, lat);
                double error = Math.Abs(Belt(lon, lat) - c.Belt);
                yield return $"{world},{t.Id},{t.Source},{t.Start},{t.EndTick},{tick},{c.Longitude},{lat},{c.Belt},{c.Strength},{error},{error > map.TileDegrees}";
            }
        }
    }

    internal List<TyphoonTrack> Tracks(int seed, long year)
    {
        if (years.TryGetValue(year, out var tracks)) return tracks;
        // A storm can meet one from the year before or after, so all three years are settled together.
        var own = Spaced(seed, year);
        var all = TyphoonSchedule.Met([.. own, .. Spaced(seed, year - 1), .. Spaced(seed, year + 1)]);
        tracks = all.GetRange(0, own.Count);
        if (years.Count >= 32) years.Clear();
        years.Add(year, tracks);
        return tracks;
    }

    private List<TyphoonTrack> Spaced(int seed, long year)
    {
        if (spaced.TryGetValue(year, out var tracks)) return tracks;
        tracks = TyphoonSchedule.Spaced(Rolled(seed, year, 0), Rolled(seed, year - 1, 59 - (int)TyphoonTrack.Days));
        if (spaced.Count >= 40) spaced.Clear();
        spaced.Add(year, tracks);
        return tracks;
    }

    private List<TyphoonTrack> Rolled(int seed, long year, int firstDay)
    {
        List<TyphoonTrack> tracks = [];
        for (int region = 0; region < sources.Length; region++)
        {
            if (sources[region] is not { } s) continue;
            for (int d = firstDay; d < 60; d++)
            {
                float phase = phases[region, d];
                if (TyphoonSchedule.Roll(seed, region, s.Tile, s.Longitude, s.Belt, year * 60 + d, phase,
                    TyphoonSchedule.SeaAt(s.Winter, s.Summer, phase), map, formationScale) is { } storm) tracks.Add(storm);
            }
        }
        return tracks;
    }
}
