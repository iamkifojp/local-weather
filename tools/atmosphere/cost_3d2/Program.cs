// SPDX-License-Identifier: GPL-3.0-or-later
using System.Collections;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using PlanetsmithLocalWeather;

const int Years = 20, Seed = -1401110502;
(double Lon, double Lat)[] places =
[
    (138.86, 35.10), (121.5, 24), (121, 15.5), (110.3, 20), (72.82, 18.9), (80.27, 13.08),
    (-80.19, 25.76), (-79.5, 22), (-109.91, 23.5), (145.77, -16.92), (130.89, -12.42), (49.4, -18.15)
];
static double Ms(long from) => Stopwatch.GetElapsedTime(from).TotalMilliseconds;
static object Spread(List<double> ms, List<double> bytes)
{
    ms.Sort();
    bytes.Sort();
    return new { n = ms.Count, median_ms = ms[ms.Count / 2], p95_ms = ms[(int)Math.Ceiling(.95 * ms.Count) - 1], max_ms = ms[^1], median_alloc_kib = bytes[bytes.Count / 2] / 1024 };
}
static object Repeat(int n, Action act)
{
    for (int i = 0; i < 5; i++) act();
    List<double> ms = [], bytes = [];
    for (int i = 0; i < n; i++)
    {
        long before = GC.GetAllocatedBytesForCurrentThread(), from = Stopwatch.GetTimestamp();
        act();
        ms.Add(Ms(from));
        bytes.Add(GC.GetAllocatedBytesForCurrentThread() - before);
    }
    return Spread(ms, bytes);
}
static void Print(object o) => Console.WriteLine(JsonSerializer.Serialize(o));

// Every storm alive on the twelve-hour marks of its own calendar, which is when its forecast is due.
static List<(Model.Storm Storm, int Fix)> Due(List<Model.Storm> storms, long tick)
{
    List<(Model.Storm, int)> due = [];
    foreach (var s in storms)
    {
        if (s.Start > tick || s.Path[s.Shown - 1].Tick <= tick) continue;
        int fix = (int)((tick - s.Start) / Model.Step) / 2 * 2;
        if (!s.Path[fix].Ended) due.Add((s, fix));
    }
    return due;
}

switch (args[0])
{
    case "dump":
    {
        int years = int.Parse(args[2]);
        var model = new Model(args[1]);
        // One more year than asked, so meetings across its end are settled.
        var storms = model.Run(Math.Min(years + 1, Years) * 60, -999, out _);
        var shown = storms.Where(s => s.Start >= 0 && s.Start < (long)years * Model.Year).ToList();
        void Write<T>(string name, IEnumerable<T> rows) where T : struct =>
            File.WriteAllBytes(Path.Combine(args[1], name + ".out"), MemoryMarshal.AsBytes<T>(rows.ToArray()).ToArray());
        Write("ids", shown.Select(s => s.Id));
        Write("lens", shown.Select(s => (long)s.Shown));
        Write("deaths", shown.Select(s => s.Death));
        Write("rows", shown.SelectMany(s => s.Path.Take(s.Shown)).SelectMany(r => new[] { r.Lon, r.Lat, r.U, r.V, r.Wind, r.Size, r.Front }));
        List<ulong> heads = [];
        List<double> body = [];
        foreach (var s in shown)
            for (int fix = 0; fix < s.Shown; fix += 2)
            {
                if (s.Path[fix].Ended) continue;
                var rows = model.Issue(s, fix, CollectionsMarshal.AsSpan(model.Known(storms, s, s.Path[fix].Tick)));
                heads.AddRange([s.Id, (ulong)s.Path[fix].Tick, (ulong)rows.Length]);
                foreach (var r in rows) body.AddRange([r.Lon, r.Lat, r.Wind, r.Size, r.Gale]);
            }
        Write("issueheads", heads);
        Write("issuerows", body);
        break;
    }
    case "cold":
    {
        long from = Stopwatch.GetTimestamp();
        var model = new Model(args[1]);
        double load = Ms(from);
        from = Stopwatch.GetTimestamp();
        var storms = model.Run(Years * 60, -999, out _);
        double run = Ms(from);
        from = Stopwatch.GetTimestamp();
        int hits = Model.Passes(storms, places[0].Lon, places[0].Lat).Count;
        double query = Ms(from);
        var busy = Due(storms, storms[storms.Count / 2].Start + Model.Hour);
        from = Stopwatch.GetTimestamp();
        foreach (var (s, fix) in busy) model.Issue(s, fix, CollectionsMarshal.AsSpan(model.Known(storms, s, s.Path[fix].Tick)));
        Print(new { load_ms = load, twenty_years_ms = run, first_place_ms = query, refresh_ms = Ms(from), refresh_storms = busy.Count, storms = storms.Count, hits });
        break;
    }
    case "warm":
    {
        int n = int.Parse(args[2]);
        long empty = GC.GetTotalMemory(true);
        var model = new Model(args[1]);
        long fields = GC.GetTotalMemory(true) - empty;
        List<Model.Storm> storms = [];
        var twenty = Repeat(n, () => storms = model.Run(Years * 60, -999, out _));
        long tracks = GC.GetTotalMemory(true) - empty - fields;
        Model.Profile = true;
        Model.MoveTicks = Model.StateTicks = 0;
        long from = Stopwatch.GetTimestamp();
        model.Run(Years * 60, -999, out _);
        double whole = Ms(from), move = Model.MoveTicks * 1000d / Stopwatch.Frequency, state = Model.StateTicks * 1000d / Stopwatch.Frequency;
        Model.Profile = false;

        model.Run(601, 600, out var saved);
        List<Model.Storm> again = [];
        var rebuild = Repeat(n, () => again = model.Run(660, -999, out _, saved));
        string Text(Model.Storm s) => $"{s.Id}:{s.Death}:" + string.Join(";", s.Path.Select(r => (r.Tick, r.Lon, r.Lat, r.Wind, r.Size)));
        long ten = 600L * Model.Day;
        var tenth = storms.Where(s => s.Start >= ten && s.Start < ten + Model.Year).ToList();
        // A meeting settled after the rebuilt year ends is not known to it yet, so compare the paths and earlier deaths.
        long shut = 660L * Model.Day - Model.Day;
        bool same = tenth.Count == again.Count && tenth.Zip(again).All(p => p.First.Met && p.First.Death > shut || Text(p.First) == Text(p.Second));

        var count = Enumerable.Range(0, Years * 120).Select(i => (Tick: i * 12L * Model.Hour, Due(storms, i * 12L * Model.Hour).Count)).OrderBy(p => p.Count).ToArray();
        var usual = count[count.Length / 2];
        var most = count[^1];
        object Refresh(long tick)
        {
            var due = Due(storms, tick);
            return Repeat(n, () =>
            {
                foreach (var (s, fix) in due) model.Issue(s, fix, CollectionsMarshal.AsSpan(model.Known(storms, s, s.Path[fix].Tick)));
            });
        }
        int next = 0;
        var fresh = Repeat(n, () => { var p = places[next++ % places.Length]; Model.Passes(storms, p.Lon, p.Lat); });
        var cache = new PassCache(64);
        cache.At(storms, places[0].Lon, places[0].Lat);
        var hit = Repeat(n, () => cache.At(storms, places[0].Lon, places[0].Lat));
        int largest = 0;
        for (int i = 0; i < 500; i++) { cache.At(storms, i * .5 - 120, 20); largest = Math.Max(largest, cache.Count); }
        var world2 = model.Run(120, -999, out _);
        bool changed = !cache.At(world2, places[0].Lon, places[0].Lat).SequenceEqual(cache.At(storms, places[0].Lon, places[0].Lat)) && cache.Count == 1;
        Print(new
        {
            twenty_years = twenty, storms = storms.Count,
            timed_parts = new { whole_ms = whole, movement_ms = move, structure_and_conditions_ms = state, births_spacing_meetings_ms = whole - move - state },
            retained_fields_mib = fields / 1048576d, retained_tracks_mib = tracks / 1048576d,
            rebuild_one_year_from_checkpoint = rebuild, rebuild_same = same,
            refresh_usual = new { storms = usual.Count, time = Refresh(usual.Tick) }, refresh_most = new { storms = most.Count, time = Refresh(most.Tick) },
            place_uncached = fresh, place_cached = hit, cache_limit = 64, cache_largest = largest, cache_cleared_on_world_change = changed,
        });
        break;
    }
    case "cold11":
    {
        long from = Stopwatch.GetTimestamp();
        var calendar = new Calendar(args[1]);
        double load = Ms(from);
        from = Stopwatch.GetTimestamp();
        int storms = 0;
        for (int y = 0; y < Years; y++) storms += calendar.Tracks(Seed, y).Count;
        double run = Ms(from);
        from = Stopwatch.GetTimestamp();
        int hits = 0;
        for (int y = 0; y < Years; y++)
            foreach (var t in calendar.Tracks(Seed, y)) if (t.Project(places[0].Lon, places[0].Lat, 0) != null) hits++;
        Print(new { read_text_and_build_ms = load, twenty_years_ms = run, first_place_ms = Ms(from), storms, hits });
        break;
    }
    case "warm11":
    {
        int n = int.Parse(args[2]);
        long empty = GC.GetTotalMemory(true);
        var calendar = new Calendar(args[1]);
        long fields = GC.GetTotalMemory(true) - empty;
        var stores = new[] { "years", "spaced" }.Select(f => (IDictionary)typeof(Calendar).GetField(f, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(calendar)!).ToArray();
        List<TyphoonTrack> all = [];
        var twenty = Repeat(n, () =>
        {
            foreach (var s in stores) s.Clear();
            all = [];
            for (int y = 0; y < Years; y++) all.AddRange(calendar.Tracks(Seed, y));
        });
        long tracks = GC.GetTotalMemory(true) - empty - fields;
        int next = 0;
        var fresh = Repeat(n, () => { var p = places[next++ % places.Length]; foreach (var t in all) t.Project(p.Lon, p.Lat, 0); });
        Print(new { twenty_years = twenty, storms = all.Count, place_uncached = fresh, retained_map_mib = fields / 1048576d, retained_tracks_mib = tracks / 1048576d });
        break;
    }
    default: throw new ArgumentException(args[0]);
}
