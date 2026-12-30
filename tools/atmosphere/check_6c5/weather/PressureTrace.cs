// SPDX-License-Identifier: GPL-3.0-or-later
using System.Reflection;
using PlanetsmithLocalWeather;
using static PlanetsmithLocalWeather.AtmosphereGrid;

// Invoke the original intermediate functions only in the offline checker.
// Do not add trace hooks to the game or duplicate the tropical wind solver.
internal static class PressureTrace
{
    internal static void Write(string path, AtmosphereWinds winds)
    {
        T Step<T>(string name, params object[] args)
        {
            var method = typeof(AtmosphereWinds).GetMethod(name,
                BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static)
                ?? throw new MissingMethodException(name);
            return (T)method.Invoke(winds, args)!;
        }
        WindField Ground(WindDate date) => Step<WindField>("Ground", date);
        var change = winds.SeaChangeC;
        var mean = Field((_, k) => (change[0][k]+change[1][k]+change[2][k]+change[3][k])/4);
        var annual = Step<double[]>("AnnualMean", Step<AtmosphereGrid>("Warmed", mean));
        var exposure = Step<double[]>("OpenOcean");
        using var file = new StreamWriter(path);
        file.WriteLine("day,lat,lon,land,stage,dx,dy,u,v");
        for (int n = 0; n < winds.Dates.Length; n++)
        {
            var final = winds.Dates[n];
            var grid = Step<AtmosphereGrid>("Warmed", change[n]);
            var initial = Step<WindDate>("Pressure", grid, final.Day, annual);
            var shifted = Field((i,k) => Math.Clamp(grid.BeltLatitude[k] - 6*initial.BeltSeason*Cos[i], -90, 90));
            var belts = Smooth(Step<double[]>("Belts", grid, shifted, initial.BeltSeason,
                initial.TemperatureC, annual), 3);
            var broad = Step<WindDate>("Broad", grid, initial, annual);
            var timed = Step<WindDate>("Timed", broad, annual);
            var level = Step<WindDate>("Levelled", timed, annual, exposure);
            var drag = Step<WindField>("Carried", level, new double[Columns]);
            var carried = Step<WindField>("Carried", level, exposure);
            void Record(string stage, WindDate date, WindField wind)
            {
                var (dx, dy) = Slope(date.Surface);
                for (int k = 0; k < Cells; k++)
                {
                    double lat = Latitude[k / Columns], lon = -180 + (k % Columns + .5) * CellDeg;
                    if (lat < -20 || lat > -10 || lon < 120 || lon > 150) continue;
                    if (stage == "transport" && (date.Surface[k] != final.Surface[k] ||
                        wind.East[k] != final.SurfaceWind.East[k] || wind.North[k] != final.SurfaceWind.North[k]))
                        throw new InvalidDataException($"Seasonal trace mismatch {date.Day} {k}");
                    file.WriteLine($"{date.Day},{lat},{lon},{grid.Land[k]},{stage},{dx[k]},{dy[k]}," +
                        $"{wind.East[k]*AtmosphereWinds.SurfaceMs},{wind.North[k]*AtmosphereWinds.SurfaceMs}");
                }
            }
            var beltOnly = initial with { Surface = belts };
            Record("belts", beltOnly, Ground(beltOnly));
            Record("thermal", initial, Ground(initial));
            Record("monsoon", broad, Ground(broad));
            Record("timing", timed, Ground(timed));
            Record("level", level, Ground(level));
            Record("drag", level, drag);
            Record("transport", level, carried);
        }
    }
}
