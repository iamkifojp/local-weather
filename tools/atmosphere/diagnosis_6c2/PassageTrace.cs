// SPDX-License-Identifier: GPL-3.0-or-later
using PlanetsmithLocalWeather;
using static System.Math;

internal static class PassageTrace
{
    // Trace every centre without the runtime's distance and pressure cutoffs.
    // Compare the reconstructed regional speed to the saved production replay.
    internal static void Write(AtmosphereSystems world, AtmosphereTiles tiles, string path, IEnumerable<int> ids)
    {
        const int count = 10 * AtmosphereSystems.YearHours;
        var systems = world.Between(0, count);
        var born = systems.Where(s => s.BirthHour >= 0 && s.BirthHour < count).ToArray();
        Console.WriteLine($"{born.Length} births, {born.Count(s => s.IsLow)} lows, mean life {born.Average(s => s.LifeHours):F2} h");
        double active = 0, coverage = 0;
        foreach (var s in systems)
        {
            int duration = s.Hours.Where((h, k) => h.Strength > 0 && s.FirstHour+k >= 0 && s.FirstHour+k < count).Count();
            active += duration;
            coverage += duration * (1 - Cos(s.RadiusDeg * PI / 180)) / 2;
        }
        Console.WriteLine($"Mean active {active/count:F3}, sum of cap areas {100*coverage/count:F3}%");
        using var output = File.CreateText(path);
        output.WriteLine("tile,hour,radius,cores,insideHalf,coreMs,troughMs,sumMs,netMs,steady,regional,pressure");
        foreach (int id in ids)
        {
            double lon = tiles.LongitudeDeg[id], lat = tiles.LatitudeDeg[id];
            var site = Direction.At(lon, lat);
            var (east, north) = site.Basis();
            var spot = new GridSpot(lon, lat);
            double drag = spot.Of(world.Winds.SurfaceDrag), sin = Sin(lat * PI / 180);
            var u = new double[count];
            var v = new double[count];
            var sum = new double[count];
            var pressure = new double[count];
            var core = new double[count];
            var trough = new double[count];
            var nearest = Enumerable.Repeat(double.PositiveInfinity, count).ToArray();
            var hits = new int[count];
            foreach (var s in systems)
                for (int k = 0; k < s.Hours.Length; k++)
                {
                    int t = (int)s.FirstHour + k;
                    ref readonly var h = ref s.Hours[k];
                    if (t < 0 || t >= count || h.Strength == 0) continue;
                    var at = MovingSystem.Locate(h, site);
                    double r = at.Distance / s.RadiusDeg;
                    nearest[t] = Min(nearest[t], r);
                    if (r < 1) hits[t]++;
                    var (share, fall) = s.Core(at.Distance);
                    double dip = s.Trough(h, at, share);
                    pressure[t] += s.PeakHpa * h.Strength * share + dip;
                    var radial = (s.PeakHpa * h.Strength * fall / s.RadiusDeg) * at.Away;
                    var front = MovingSystem.TroughSlope(dip, at) * MovingSystem.ColdNormal(h);
                    (double, double) Response(Direction slope) =>
                        AtmosphereWinds.Wind(slope.Dot(east), slope.Dot(north), drag, sin);
                    var (a, b) = Response(radial);
                    var (c, d) = Response(front);
                    core[t] += Speed(a, b);
                    trough[t] += Speed(c, d);
                    sum[t] += Speed(a+c, b+d);
                    u[t] += a+c;
                    v[t] += b+d;
                }
            var dates = world.Winds.Dates;
            for (int t = 0; t < count; t++)
            {
                var (i, j, f) = AtmosphereSystems.Season(t);
                double Mix(Func<WindField, double[]> field) =>
                    (1-f)*spot.Of(field(dates[i].SurfaceWind), true) + f*spot.Of(field(dates[j].SurfaceWind), true);
                double x = Mix(w => w.East), y = Mix(w => w.North);
                output.WriteLine($"{id},{t},{nearest[t]},{hits[t]},{(nearest[t]<.5 ? 1 : 0)},{core[t]},{trough[t]},{sum[t]},{Speed(u[t],v[t])},{Speed(x,y)},{Speed(x+u[t],y+v[t])},{pressure[t]}");
            }
        }
    }

    private static double Speed(double x, double y) => Sqrt(x*x + y*y) * AtmosphereWinds.SurfaceMs;
}
