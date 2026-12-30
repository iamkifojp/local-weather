// SPDX-License-Identifier: GPL-3.0-or-later
using PlanetsmithLocalWeather;
using static PlanetsmithLocalWeather.AtmosphereStormWinds;

internal static class WindTrial
{
    internal static void Passes(string file, AtmosphereStorms catalogue, AtmospherePlace place, int length, int firstYear)
    {
        using var rows = new StreamWriter(file);
        rows.WriteLine("hour,km,wind,peak_km");
        long offset = firstYear * AtmosphereSystems.YearHours;
        foreach (var storm in catalogue.Through(firstYear + length / AtmosphereSystems.YearHours - 1))
        {
            if (storm.FirstHour + storm.Hours.Length <= offset) continue;
            double own = OwnSize(storm);
            foreach (var h in AtmosphereStormSite.Pass(storm, place.LongitudeDeg, place.LatitudeDeg))
            {
                if (h.At < offset || h.At >= offset + length || h.WindMs <= 0) continue;
                long since = h.At * AtmosphereStorm.Hour - storm.Start;
                long i = Math.DivRem(since, AtmosphereStorm.Step, out long rem);
                var a = storm.Path[i];
                var b = storm.Path[Math.Min(i + 1, storm.Shown - 1)];
                double f = rem / (double)AtmosphereStorm.Step;
                double width = Width(own, a.SizeDeg + f * (b.SizeDeg - a.SizeDeg), place.LatitudeDeg);
                double peak = Shape(a.WindMs + f * (b.WindMs - a.WindMs), width).Peak;
                rows.WriteLine($"{h.At - offset},{111.2*h.Distance},{h.WindMs},{111.2*peak}");
            }
        }
    }

    internal static void Region(string file, AtmosphereTiles baseline, AtmosphereWinds winds, AtmosphereTiles era)
    {
        if (!baseline.LongitudeDeg.SequenceEqual(era.LongitudeDeg) ||
            !baseline.LatitudeDeg.SequenceEqual(era.LatitudeDeg))
            throw new InvalidDataException("Unaligned ERA5 tiles");
        double[] Land(double[] original, double[] reference) =>
            original.Select((x, i) => baseline.IsLand[i] ? reference[i] : x).ToArray();
        var grid = AtmosphereGrid.Build(baseline with
        {
            WinterC = Land(baseline.WinterC, era.WinterC),
            SummerC = Land(baseline.SummerC, era.SummerC)
        });
        using var rows = new StreamWriter(file);
        rows.WriteLine("day,lat,lon,land,u,v,land_u,land_v");
        var alt = new AtmosphereWinds(grid);
        foreach (var date in winds.Dates)
        {
            var other = alt.Dates.Single(x => x.Day == date.Day);
            for (int k = 0; k < AtmosphereGrid.Cells; k++)
            {
                double lat = AtmosphereGrid.Latitude[k / AtmosphereGrid.Columns];
                double lon = -180 + (k % AtmosphereGrid.Columns + .5) * AtmosphereGrid.CellDeg;
                if (lat < -20 || lat > -10 || lon < 120 || lon > 150) continue;
                string Vector(WindDate d) =>
                    $"{d.SurfaceWind.East[k]*AtmosphereWinds.SurfaceMs},{d.SurfaceWind.North[k]*AtmosphereWinds.SurfaceMs}";
                rows.WriteLine($"{date.Day},{lat},{lon},{grid.Land[k]},{Vector(date)},{Vector(other)}");
            }
        }
    }
}
