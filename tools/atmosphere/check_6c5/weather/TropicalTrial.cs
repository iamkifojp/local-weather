// SPDX-License-Identifier: GPL-3.0-or-later
using PlanetsmithLocalWeather;
using static PlanetsmithLocalWeather.AtmosphereGrid;
using static System.Math;

internal sealed class TropicalTrial
{
    // Differences only. Never replace the fields used by storms or moving systems.
    private readonly Dictionary<string, WindField[]> offsets = new();

    internal TropicalTrial(string dir, AtmosphereWinds winds, bool northward = false)
    {
        var trace = new PressureTrace(winds);
        var change = winds.SeaChangeC;
        var mean = Field((_, k) => (change[0][k]+change[1][k]+change[2][k]+change[3][k])/4);
        var annual = trace.Step<double[]>("AnnualMean", trace.Step<AtmosphereGrid>("Warmed", mean));
        var exposure = trace.Step<double[]>("OpenOcean");
        using var file = new StreamWriter($"{dir}/fields.csv");
        file.WriteLine("day,lat,lon,land,arm,u,v");
        for (int n = 0; n < winds.Dates.Length; n++)
        {
            var date = winds.Dates[n];
            var grid = trace.Step<AtmosphereGrid>("Warmed", change[n]);
            var initial = trace.Step<WindDate>("Pressure", grid, date.Day, annual);
            var broad = trace.Step<WindDate>("Broad", grid, initial, annual);
            var timed = trace.Step<WindDate>("Timed", broad, annual);
            double[] Belts(double season)
            {
                var lat = Field((i,k) => Clamp(grid.BeltLatitude[k]-6*season*AtmosphereGrid.Cos[i], -90, 90));
                return Smooth(trace.Step<double[]>("Belts", grid, lat, season, date.TemperatureC, annual), 3);
            }
            var original = Belts(date.BeltSeason);
            WindField Solve(double[] surface) =>
                trace.Step<WindField>("Carried", date with { Surface = surface }, exposure);
            double[] Strength(int percent) => Field((_,k) => date.Surface[k]-(1-percent/100.0)*original[k]);
            void Arm(string name, WindField solved)
            {
                double[] Difference(double[] after, double[] before) => Field((i,k) =>
                {
                    if (date.Day is not (20 or 35)) return 0;
                    double south = -Latitude[i];
                    return Ramp(south,0,10)*(1-Ramp(south,16,20))*(after[k]-before[k]);
                });
                var wind = date.SurfaceWind;
                var diff = new WindField(Difference(solved.East, wind.East), Difference(solved.North, wind.North));
                if (!offsets.ContainsKey(name)) offsets.Add(name, new WindField[4]);
                offsets[name][n] = diff;
                for (int k = 0; k < Cells; k++)
                {
                    double lat = Latitude[k / Columns], lon = -180 + (k % Columns + .5) * CellDeg;
                    if (lat < -20 || lat > 0) continue;
                    if (name == "baseline" && (wind.East[k] != solved.East[k] || wind.North[k] != solved.North[k]))
                        throw new InvalidDataException($"Surface parity {date.Day} {k}");
                    double u = (wind.East[k]+diff.East[k])*AtmosphereWinds.SurfaceMs;
                    double v = (wind.North[k]+diff.North[k])*AtmosphereWinds.SurfaceMs;
                    file.WriteLine($"{date.Day},{lat},{lon},{grid.Land[k]},{name},{u},{v}");
                }
            }
            Arm("baseline", Solve(date.Surface));
            if (northward)
            {
                // Reuse the original eastward array so only the northward component can change.
                var wind = date.SurfaceWind;
                void North(string name, double[] north) => Arm(name, new(wind.East, north));
                Arm("belt95", Solve(Strength(95)));
                Arm("belt80", Solve(Strength(80)));
                foreach (int percent in new[] { 95, 90, 80 })
                    North($"beltnorth{percent}", Solve(Strength(percent)).North);
                foreach (int percent in new[] { 90, 80 })
                    North($"north{percent}", Field((_,k) => wind.North[k]-(1-percent/100.0)*Max(wind.North[k],0)));
                foreach (int percent in new[] { 25, 50 })
                    North($"strong{percent}", Field((_,k) =>
                        wind.North[k]-percent/100.0*Max(wind.North[k]-3/AtmosphereWinds.SurfaceMs,0)));
                continue;
            }
            Arm("level50", Solve(Field((_,k) => .5*(date.Surface[k]+timed.Surface[k]))));
            Arm("level0", Solve(timed.Surface));
            foreach (int percent in new[] { 80, 60 })
                Arm($"belt{percent}", Solve(Strength(percent)));
            foreach (int days in new[] { 2, 4 })
            {
                var earlier = Belts(WindDate.Season(date.Day+days, 3));
                Arm($"advance{days}", Solve(Field((_,k) => date.Surface[k]+(earlier[k]-original[k]))));
            }
        }
    }

    /// <summary>One arm's seasonal change in m/s at a place, for the four dates.</summary>
    internal (double U, double V)[] At(string arm, double lon, double lat)
    {
        var spot = new GridSpot(lon, lat);
        return offsets[arm].Select(d => (spot.Of(d.East,true)*AtmosphereWinds.SurfaceMs,
            spot.Of(d.North,true)*AtmosphereWinds.SurfaceMs)).ToArray();
    }

    /// <summary>The regional wind of one hour with a seasonal change. December to May and still air stay as they were.</summary>
    internal static (double Ms, double From) Adjust(long t, double speed, double from, (double U, double V)[] vector)
    {
        var (a,b,f) = AtmosphereSystems.Season(t);
        double day = t/24.0%60;
        double weight = Ramp(day,12.5,20)*(1-Ramp(day,35,42.5));
        double du = weight*((1-f)*vector[a].U+f*vector[b].U);
        double dv = weight*((1-f)*vector[a].V+f*vector[b].V);
        if ((du == 0 && dv == 0) || double.IsNaN(from)) return (speed, from);
        double u = -speed*Sin(from*PI/180)+du, v = -speed*Cos(from*PI/180)+dv;
        double ms = double.Hypot(u,v);
        return (ms, ms < .08*AtmosphereWinds.SurfaceMs ? double.NaN : (Atan2(-u,-v)*180/PI+360)%360);
    }

    internal void Darwin(string dir, AtmosphereWorld world, AtmospherePlace place, AtmosphereLocalWind local,
        WeatherMoment[] hours)
    {
        var vectors = offsets.Keys.Select(arm => At(arm, place.LongitudeDeg, place.LatitudeDeg)).ToArray();
        using var file = new StreamWriter($"{dir}/darwin.csv");
        file.WriteLine("hour,calm,"+string.Join(",", offsets.Keys));
        for (int y = 0; y < hours.Length/AtmosphereSystems.YearHours; y++)
        {
            var site = AtmosphereWeather.Year(world.PreviewSystems(), place, y);
            for (int h = 0; h < site.Count; h++)
            {
                long t = site.FirstHour+h;
                double from = site.WindFrom[h], speed = site.WindMs[h];
                double Local(double ms, double bearing) => local.At(t, ms, bearing, hours[t].Cover, site.UsualC[h]).Ms;
                double baseline = Local(speed, from);
                file.Write($"{t},{(double.IsNaN(from) ? 1 : 0)}");
                foreach (var vector in vectors)
                {
                    var (ms, bearing) = Adjust(t, speed, from, vector);
                    file.Write($",{Local(ms, bearing)}");
                }
                file.WriteLine();
            }
        }
    }
}
