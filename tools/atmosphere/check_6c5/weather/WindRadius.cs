// SPDX-License-Identifier: GPL-3.0-or-later
using PlanetsmithLocalWeather;
using static PlanetsmithLocalWeather.AtmosphereStormWinds;
using static System.Math;

internal static class WindRadius
{
    // Solve on the declining branch. The analytical Reach omits the edge taper.
    private static double Radius(double v, double width, double threshold)
    {
        var (lo, hi) = Shape(v, width);
        if (WindAt(lo, v, width) < threshold) return 0;
        for (int i = 0; i < 32; i++)
        {
            double mid = (lo + hi) / 2;
            if (WindAt(mid, v, width) >= threshold) lo = mid;
            else hi = mid;
        }
        return 111.2 * lo;
    }

    internal static void Write(string dir, int tile, AtmosphereWorld world, AtmosphereStorms catalogue,
        AtmospherePlace place, AtmosphereLocalWind local, WeatherMoment[] hours)
    {
        var storms = catalogue.Through(9);
        if (tile == 572593)
        {
            Darwin(dir, world, storms, place, local, hours);
            return;
        }
        double lon = place.LongitudeDeg, lat = place.LatitudeDeg;
        var site = Direction.At(lon, lat);
        using var fixes = new StreamWriter($"{dir}/{tile}-fixes.csv");
        using var hourly = new StreamWriter($"{dir}/{tile}-hours.csv");
        fixes.WriteLine("id,tick,km,wind,land,r34,r50");
        hourly.WriteLine("id,hour,km,wind,peak,core,r5,r12,r34,r50");
        foreach (var s in storms)
        {
            double own = OwnSize(s);
            foreach (var f in s.Path.Take(s.Shown))
            {
                double km = 111.2 * AtmosphereStorm.Distance(site, Direction.At(f.Longitude, f.Latitude));
                if (km > 1000 || f.Tick >= hours.Length * (long)AtmosphereStorm.Hour) continue;
                double w = Width(own, f.SizeDeg, lat);
                fixes.WriteLine($"{s.Id},{f.Tick},{km},{f.WindMs},{f.Land},{Radius(f.WindMs,w,34*.514444)},{Radius(f.WindMs,w,50*.514444)}");
            }
            foreach (var h in AtmosphereStormSite.Pass(s, lon, lat))
            {
                if (h.At < 0 || h.At >= hours.Length) continue;
                long tick = h.At * AtmosphereStorm.Hour;
                long i = DivRem(tick - s.Start, AtmosphereStorm.Step, out long rem);
                var a = s.Path[i];
                var b = s.Path[Min(i + 1, s.Shown - 1)];
                double mix = rem / (double)AtmosphereStorm.Step;
                double v = a.WindMs + mix * (b.WindMs - a.WindMs);
                double w = Width(own, a.SizeDeg + mix * (b.SizeDeg - a.SizeDeg), lat);
                double core = Shape(v,w).Peak;
                if (h.Distance > 12 && h.WindMs == 0) continue;
                hourly.WriteLine($"{s.Id},{h.At},{111.2*h.Distance},{h.WindMs},{v},{111.2*core},{Radius(v,w,5)},{Radius(v,w,12)},{Radius(v,w,34*.514444)},{Radius(v,w,50*.514444)}");
            }
        }
    }

    private static void Darwin(string dir, AtmosphereWorld world, AtmosphereStorm[] storms,
        AtmospherePlace place, AtmosphereLocalWind local, WeatherMoment[] hours)
    {
        var systems = world.PreviewSystems();
        var spot = new GridSpot(place.LongitudeDeg, place.LatitudeDeg);
        var date = systems.Winds.Dates.Single(d => d.Day == 20);
        double east = spot.Of(date.SurfaceWind.East, true) * AtmosphereWinds.SurfaceMs;
        double north = spot.Of(date.SurfaceWind.North, true) * AtmosphereWinds.SurfaceMs;
        using var file = new StreamWriter($"{dir}/darwin.csv");
        file.WriteLine("hour,east20,north20,share,calm,base,reduce25,reduce50,reduce75");
        for (int y = 0; y < 10; y++)
        {
            var site = AtmosphereWeather.Year(systems, place, y);
            var (_, storm) = AtmosphereStormSite.Year(storms, place.LongitudeDeg, place.LatitudeDeg, y);
            for (int h = 0; h < site.Count; h++)
            {
                long t = site.FirstHour + h;
                var (a,b,f) = AtmosphereSystems.Season(t);
                double share = a == 1 ? 1-f : b == 1 ? f : 0;
                double bearing = site.WindFrom[h] * PI / 180;
                double Trial(double cut)
                {
                    if (share == 0 || double.IsNaN(bearing)) return hours[t].LocalMs;
                    double u = -site.WindMs[h] * Sin(bearing) - cut * share * east;
                    double v = -site.WindMs[h] * Cos(bearing) - cut * share * north;
                    double speed = double.Hypot(u,v);
                    double from = speed < .08 * AtmosphereWinds.SurfaceMs ? double.NaN : Atan2(-u,-v) * 180 / PI;
                    return Max(storm[h], local.At(t, speed, from, hours[t].Cover, site.UsualC[h]).Ms);
                }
                if (Abs(Trial(0) - hours[t].LocalMs) > .0001) throw new InvalidDataException($"Darwin hour {t}");
                file.WriteLine($"{t},{east},{north},{share},{(double.IsNaN(bearing) ? 1 : 0)},{hours[t].LocalMs},{Trial(.25)},{Trial(.5)},{Trial(.75)}");
            }
        }
    }
}
