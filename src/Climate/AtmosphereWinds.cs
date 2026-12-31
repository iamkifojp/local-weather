// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Linq;
using System.Threading.Tasks;
using static PlanetsmithLocalWeather.AtmosphereGrid;

namespace PlanetsmithLocalWeather;

/// <summary>Wind towards the east and the north at one height, in the model's own units.</summary>
internal sealed record WindField(double[] East, double[] North);

/// <summary>Pressure, sea-level temperature and wind at three heights on one date.</summary>
internal sealed record WindDate(int Day, double[] TemperatureC, double[] Surface, double[] Lower, double[] Upper)
{
    internal WindField SurfaceWind { get; init; } = null!;
    internal WindField LowerWind { get; init; } = null!;
    internal WindField UpperWind { get; init; } = null!;
    /// <summary>Season over land, over water and of the pressure belts. +1 is the height of northern summer.</summary>
    internal double LandSeason => Season(Day, 1.5);
    internal double WaterSeason => Season(Day, 7);
    internal double BeltSeason => Season(Day, 3);

    internal static double Season(double day, double lag) => -Math.Cos(2 * Math.PI * (day - lag - 50) / 60);
}

/// <summary>
/// The planet's frozen base winds (SC+M2+I with FZ) and sea temperatures on four dates of the 60-day year. This repeats
/// the accepted offline model step for step, so change nothing here without changing tools/atmosphere as well.
/// Uses only the grid. Safe on any thread.
/// </summary>
internal sealed class AtmosphereWinds
{
    internal static readonly int[] Days = [5, 20, 35, 50];

    private const double WindScale = .85, EquatorDrag = .2, OceanDrag = .13;
    private const double EquatorEnd = 20;
    /// <summary>Metres per second in one unit of wind at each height.</summary>
    internal const double SurfaceMs = 3.79232355335609, LowerMs = 5.871622056138663, UpperMs = 23.193407105866285;

    private readonly AtmosphereGrid grid;
    private readonly double[] surfaceDrag, lowerDrag, upperDrag, highDrag, ice, drainEast, drainNorth;
    private readonly double northOcean, southOcean;

    internal AtmosphereGrid Grid => grid;
    /// <summary>One for each of <see cref="Days"/>.</summary>
    internal WindDate[] Dates { get; }
    /// <summary>Water temperature in °C on each of <see cref="Days"/>. Only meaningful over water.</summary>
    internal double[][] SeaC { get; }
    /// <summary>Whether <see cref="SeaC"/> already had the belt-mean current shift removed.</summary>
    internal bool SeaLevelled { get; }
    /// <summary>The part of <see cref="SeaC"/> that currents and drawn-up cold water add.</summary>
    internal double[][] SeaChangeC { get; }
    /// <summary>How strongly the ground and air slow the wind, the same on every date.</summary>
    internal double[] SurfaceDrag => surfaceDrag;
    /// <summary>
    /// What 5% weaker pressure belts take off the northward surface wind between the equator and 20°S, on each of
    /// <see cref="Days"/>. Only the wind at a place reads it, from June to November. Storms and rain never do.
    /// </summary>
    internal double[][] SouthEase { get; }
    internal double[] LowerDrag => lowerDrag;
    internal double[] UpperDrag => upperDrag;

    internal AtmosphereWinds(AtmosphereGrid grid, bool levelSea = true)
    {
        this.grid = grid;
        SeaLevelled = levelSea;
        northOcean = StormBeltOcean(1);
        southOcean = StormBeltOcean(-1);

        double[] Eased(double[] drag, double equator) =>
            Smooth(drag, 2.5) is var s ? Field((i, k) => Hypot(s[k], equator * NearEquator(i))) : drag;
        double[] tall = Field((_, k) => Math.Clamp(grid.LandElevationM[k] / 3000, 0, 1));
        surfaceDrag = Eased(Field((_, k) => OceanDrag * (1 - grid.Land[k]) + .42 * grid.Land[k] + .22 * tall[k] +
            .16 * grid.Land[k] * Math.Clamp(grid.RoughnessM[k] / 800, 0, 1)), EquatorDrag);
        lowerDrag = Eased(Field((_, k) => .06 + .05 * grid.Land[k] + .04 * tall[k]), .14);
        upperDrag = Field((i, _) => Hypot(.05, .28 * NearEquator(i)));

        // High ground feels less of its own drag. Without the extra drag near the equator, which is added later.
        double[] extra = Smooth(Field((_, k) => .22 * tall[k]), 2.5);
        highDrag = Field((i, k) =>
        {
            double tropics = EquatorDrag * NearEquator(i);
            double drag = Math.Sqrt(Math.Max(surfaceDrag[k] * surfaceDrag[k] - tropics * tropics, 0));
            double high = grid.Land[k] * Math.Clamp((grid.LandElevationM[k] - 1000) / 500, 0, 1);
            return high > 0 ? Math.Max(drag - .5 * high * extra[k], OceanDrag) : drag;
        });
        ice = Field((_, k) => grid.Land[k] * Math.Clamp((5 - (grid.LandSummerC[k] - Lapse(k))) / 5, 0, 1));
        (drainEast, drainNorth) = Slope(Smooth(Field((_, k) => grid.LandElevationM[k] * grid.Land[k]), 2.5));

        double[] annual = AnnualMean(grid);
        WindDate[] first = Each(day => Broad(grid, Pressure(grid, day, annual), annual));
        // Currents carry warm and cold water about, and wind along a coast can draw up cold water.
        double[][] change = SeaChangeC = SeaChange(first);
        double[] average = Field((_, k) => (change[0][k] + change[1][k] + change[2][k] + change[3][k]) / 4);
        double[] adjusted = AnnualMean(Warmed(average));
        double[] exposure = OpenOcean();
        Dates = Each(day =>
        {
            AtmosphereGrid sea = Warmed(change[Array.IndexOf(Days, day)]);
            return Upper(Corrected(Broad(sea, Pressure(sea, day, adjusted), adjusted), adjusted, exposure));
        });
        SouthEase = new double[Days.Length][];
        Parallel.For(0, Days.Length, n => SouthEase[n] = Days[n] is 20 or 35 ? NorthwardEase(Dates[n], adjusted, exposure) : new double[Cells]);
        SeaC = Days.Select((_, n) =>
        {
            double[] raw = Sea(Dates[n], change[n]);
            return levelSea ? Level(raw, change[n]) : raw;
        }).ToArray();
    }

    private static WindDate[] Each(Func<int, WindDate> date)
    {
        var dates = new WindDate[Days.Length];
        Parallel.For(0, Days.Length, n => dates[n] = date(Days[n]));
        return dates;
    }

    private static double Hypot(double x, double y) => Math.Sqrt(x * x + y * y);
    private static double Square(double x) => x * x;
    private static double NearEquator(int i) => Math.Exp(-Square(Latitude[i] / 10));
    private static double[] Add(double[] a, double[] b) => Field((_, k) => a[k] + b[k]);

    private double Lapse(int k) => Math.Min(LapseMostC, Math.Max(0, grid.LandElevationM[k] - LapseBaseM) * LapsePerM);

    private static double[] AnnualMean(AtmosphereGrid g) => Field((_, k) =>
        g.Land[k] * ((g.LandWinterC[k] + g.LandSummerC[k]) * .5) + (1 - g.Land[k]) * ((g.WaterWinterC[k] + g.WaterSummerC[k]) * .5));

    /// <summary>The steady wind where the pressure slope, the planet's turning and drag balance.</summary>
    private static WindField Wind(double[] east, double[] north, double[] drag)
    {
        double[] u = new double[Cells], v = new double[Cells];
        for (int k = 0; k < Cells; k++)
        {
            double f = Sin[k / Columns], r = drag[k], all = f * f + r * r;
            u[k] = WindScale * (-r * east[k] - f * north[k]) / all;
            v[k] = WindScale * (f * east[k] - r * north[k]) / all;
        }
        return new(u, v);
    }

    /// <summary>The same balance at one place.</summary>
    internal static (double East, double North) Wind(double east, double north, double drag, double sinLatitude)
    {
        double all = sinLatitude * sinLatitude + drag * drag;
        return (WindScale * (-drag * east - sinLatitude * north) / all, WindScale * (sinLatitude * east - drag * north) / all);
    }

    private static WindField Wind(double[] pressure, double[] drag)
    {
        var (east, north) = Slope(pressure);
        return Wind(east, north, drag);
    }

    private WindDate Blown(WindDate date) => date with
    {
        SurfaceWind = Wind(date.Surface, surfaceDrag),
        LowerWind = Wind(date.Lower, lowerDrag),
        UpperWind = Wind(date.Upper, upperDrag),
    };

    // ---- Pressure belts and temperature

    private double StormBeltOcean(int side)
    {
        double sum = 0, all = 0;
        for (int i = 0; i < Rows; i++)
        {
            if (side * Latitude[i] is < 50 or > 70)
                continue;
            for (int j = 0; j < Columns; j++)
                sum += Cos[i] * grid.Ocean[i * Columns + j];
            all += Cos[i];
        }
        return Math.Clamp((sum / (all * Columns) - .35) / .45, 0, 1);
    }

    /// <summary>Rises or falls smoothly between fixed latitudes, level at each one.</summary>
    private static double Profile(double x, double p0, double p30, double p62, double p90)
    {
        static double Between(double x, double x0, double x1, double y0, double y1) =>
            y0 + (y1 - y0) * (.5 - .5 * Math.Cos(Math.PI * ((x - x0) / (x1 - x0))));
        return x <= 0 ? p0 : x <= 30 ? Between(x, 0, 30, p0, p30) : x <= 62 ? Between(x, 30, 62, p30, p62) :
            x <= 90 ? Between(x, 62, 90, p62, p90) : p90;
    }

    /// <summary>
    /// The planet's belts of high and low pressure. Ridges break down over hot land and troughs over cold land, and part
    /// of what is lost moves along the same latitude.
    /// </summary>
    private double[] Belts(AtmosphereGrid g, double[] latitude, double season, double[] temperature, double[] annual)
    {
        static double Half(double x, double season, double ocean)
        {
            double land = -3 + 1.5 * season;
            return Profile(Math.Abs(x), -2, 8 - 1.5 * season, land + ocean * (-24 - land), 2 + ocean * (-16 - 2));
        }

        double[] land = Smooth(g.Land, 6);
        double[] warmer = Smooth(Field((_, k) => temperature[k] - annual[k]), 6);
        var result = new double[Cells];
        double[] high = new double[Columns], low = new double[Columns], hot = new double[Columns], cold = new double[Columns];
        for (int i = 0; i < Rows; i++)
        {
            double lostHigh = 0, lostLow = 0, keptHigh = 0, keptLow = 0;
            for (int j = 0; j < Columns; j++)
            {
                int k = i * Columns + j;
                double north = .5 * (1 + Math.Tanh(latitude[k] / 10));
                double raw = north * Half(latitude[k], season, northOcean) + (1 - north) * Half(latitude[k], -season, southOcean);
                high[j] = Math.Max(0, raw);
                low[j] = Math.Min(0, raw);
                hot[j] = .7 * land[k] * Ramp(warmer[k], 0, 6);
                cold[j] = .5 * land[k] * Ramp(-warmer[k], 0, 6);
                lostHigh += high[j] * hot[j] / Columns;
                lostLow += low[j] * cold[j] / Columns;
                keptHigh += (1 - hot[j]) / Columns;
                keptLow += (1 - cold[j]) / Columns;
            }
            for (int j = 0; j < Columns; j++)
                result[i * Columns + j] =
                    high[j] - high[j] * hot[j] + Math.Min(4, .5 * lostHigh * (1 - hot[j]) / Math.Max(keptHigh, 1e-6)) +
                    low[j] - low[j] * cold[j] + Math.Max(-4, .5 * lostLow * (1 - cold[j]) / Math.Max(keptLow, 1e-6));
        }
        return result;
    }

    private WindDate Pressure(AtmosphereGrid g, int day, double[] annual)
    {
        double land = WindDate.Season(day, 1.5), water = WindDate.Season(day, 7), belt = WindDate.Season(day, 3);
        double[] temperature = Field((i, k) =>
        {
            double side = Math.Tanh(Latitude[i] / 10);
            double dry = .5 * (g.LandWinterC[k] + g.LandSummerC[k]) + .5 * (g.LandSummerC[k] - g.LandWinterC[k]) * side * land;
            double wet = .5 * (g.WaterWinterC[k] + g.WaterSummerC[k]) + .5 * (g.WaterSummerC[k] - g.WaterWinterC[k]) * side * water;
            return g.Land[k] * dry + (1 - g.Land[k]) * wet;
        });
        double[] row = Row(i => temperature.AsSpan(i * Columns, Columns).ToArray().Average());
        double[] heat = Smooth(Field((_, k) => temperature[k] - row[k / Columns]), 8);
        double[] belts = Smooth(Belts(g, Field((i, k) => Math.Clamp(g.BeltLatitude[k] - 6 * belt * Cos[i], -90, 90)),
            belt, temperature, annual), 3);
        heat = Smooth(Field((_, k) => -.85 * heat[k]), 3);
        double[] lowHeat = Smooth(Field((_, k) => temperature[k] - 10), 10);
        double[] highHeat = Smooth(Field((_, k) => annual[k] + .4 * (temperature[k] - annual[k]) - 10), 12);
        double[] lower = Smooth(Field((_, k) => .9 * belts[k] + .65 * heat[k]), 5);
        double[] upper = Smooth(Field((_, k) => .1 * belts[k]), 7.5);
        return new(day, temperature, Add(belts, heat), Field((_, k) => lower[k] + .25 * lowHeat[k]),
            Field((_, k) => upper[k] + 1.15 * highHeat[k]));
    }

    // ---- Summer lows over continents and high plateaus

    /// <summary>One value per longitude: how much warm land lies in the band around a latitude.</summary>
    private static double[] Band(double[] field, int side, double centre, double width)
    {
        var sum = new double[Columns];
        double all = 0;
        for (int i = 0; i < Rows; i++)
        {
            double weight = Cos[i] * Math.Exp(-.5 * Square((side * Latitude[i] - centre) / width));
            all += weight;
            for (int j = 0; j < Columns; j++)
                sum[j] += weight * field[i * Columns + j];
        }
        for (int j = 0; j < Columns; j++)
            sum[j] /= all;
        return sum;
    }

    private static (double[] Land, double[] Plateau) Footprint(AtmosphereGrid g, double[] warmer, int side)
    {
        double[] heated = Field((_, k) => g.Land[k] * Ramp(warmer[k], 0, 5));
        double[] high = Field((_, k) => heated[k] * Ramp(g.LandElevationM[k], 500, 3000));
        return (Band(Smooth(heated, 9), side, 23, 7).Select(x => Ramp(x, .04, .55)).ToArray(),
            Band(Smooth(high, 20), side, 31, 8).Select(x => Ramp(x, .045, .155)).ToArray());
    }

    /// <summary>The same at the height of summer, whatever the date.</summary>
    private (double[] Land, double[] Plateau) SummerFootprint(int side)
    {
        double land = WindDate.Season(20, 1.5), water = WindDate.Season(20, 7);
        return Footprint(grid, Field((i, k) => Math.Tanh(Latitude[i] / 10) * side *
            (grid.Land[k] * .5 * (grid.LandSummerC[k] - grid.LandWinterC[k]) * land +
             (1 - grid.Land[k]) * .5 * (grid.WaterSummerC[k] - grid.WaterWinterC[k]) * water)), side);
    }

    private static void AddMonsoon((double[] Land, double[] Plateau) at, int side, double weight, double sign,
        double[] surface, double[] lower, double[] upper)
    {
        for (int i = 0, k = 0; i < Rows; i++)
        {
            double y = side * Latitude[i];
            double equator = .4 * Math.Exp(-.5 * Square((y - 3) / 9)), aloft = Math.Exp(-.5 * Square((y - 28) / 12));
            for (int j = 0; j < Columns; j++, k++)
            {
                double axis = 17 + 5 * weight + 4 * at.Plateau[j];
                double trough = Math.Exp(-.5 * Square((y - axis) / (y > axis ? 14 : 9)));
                double change = sign * weight * (4.5 * at.Land[j] + 7.5 * at.Plateau[j]) * (equator - trough);
                surface[k] += change;
                lower[k] += .88 * change;
                upper[k] += sign * weight * (.8 * at.Land[j] + 3.6 * at.Plateau[j]) * aloft;
            }
        }
    }

    private WindDate Shifted(WindDate date, double[] surface, double[] lower, double[] upper)
    {
        double[] Faded(double[] pressure, double[] change) =>
            Smooth(change, 3) is var s ? Field((i, k) => pressure[k] + (1 - Ramp(Math.Abs(Latitude[i]), 32, 58)) * s[k]) : pressure;
        return Blown(date with
        {
            Surface = Faded(date.Surface, surface), Lower = Faded(date.Lower, lower), Upper = Faded(date.Upper, upper),
        });
    }

    private WindDate Broad(AtmosphereGrid g, WindDate date, double[] annual)
    {
        double[] surface = new double[Cells], lower = new double[Cells], upper = new double[Cells];
        double[] warmer = Field((_, k) => date.TemperatureC[k] - annual[k]);
        foreach (int side in new[] { -1, 1 })
            if (Square(Math.Max(side * date.LandSeason, 0)) is > 0 and var weight)
                AddMonsoon(Footprint(g, warmer, side), side, weight, 1, surface, lower, upper);
        return Shifted(date, surface, lower, upper);
    }

    /// <summary>Lets the summer lows build and fade with the contrast between land and sea. Midsummer stays as it was.</summary>
    private WindDate Timed(WindDate date, double[] annual)
    {
        double[] surface = new double[Cells], lower = new double[Cells], upper = new double[Cells];
        double[] warmer = Field((_, k) => date.TemperatureC[k] - annual[k]);
        bool changed = false;
        foreach (int side in new[] { -1, 1 })
        {
            double before = Square(Math.Max(side * date.LandSeason, 0));
            double after = Square(WindDate.Season(20, 1.5)) * Math.Clamp(.5 * (1 + side * WindDate.Season(date.Day, 0) +
                .25 * (side * date.LandSeason - side * date.WaterSeason)), 0, 1);
            if (Math.Abs(after - before) < 1e-12)
                continue;
            changed = true;
            if (before > 0)
                AddMonsoon(Footprint(grid, warmer, side), side, before, -1, surface, lower, upper);
            if (after > 0)
                AddMonsoon(SummerFootprint(side), side, after, 1, surface, lower, upper);
        }
        return changed ? Shifted(date, surface, lower, upper) : date;
    }

    // ---- Oceans

    private AtmosphereGrid Warmed(double[] change)
    {
        double[] air = Field((_, k) => 1 - grid.Land[k] is > 0 and var water ? .25 * change[k] * (grid.Ocean[k] / water) : 0);
        return new()
        {
            Land = grid.Land, Ocean = grid.Ocean, LandElevationM = grid.LandElevationM, RoughnessM = grid.RoughnessM,
            LandWinterC = grid.LandWinterC, LandSummerC = grid.LandSummerC, BeltLatitude = grid.BeltLatitude,
            WaterWinterC = Add(grid.WaterWinterC, air), WaterSummerC = Add(grid.WaterSummerC, air),
        };
    }

    /// <summary>How far currents and rising deep water move the sea from its usual temperature, on each date.</summary>
    private double[][] SeaChange(WindDate[] winds)
    {
        const double d = CellDeg * Math.PI / 180;
        bool[] sea = grid.Ocean.Select(x => x >= .5).ToArray();
        double[] c = Row(i => Math.Max(Cos[i], .05));
        double[] up = Row(i => i < Rows - 1 ? Math.Cos((Latitude[i] + Latitude[i + 1]) * Math.PI / 360) : 0);
        double[] down = Row(i => i > 0 ? up[i - 1] : 0);

        // The great ocean gyres that the yearly wind drives.
        double[] pushEast = Smooth(Field((_, k) => winds.Average(w => w.SurfaceWind.East[k])), 2.5);
        double[] pushNorth = Smooth(Field((_, k) => winds.Average(w => w.SurfaceWind.North[k])), 2.5);
        double[] zonal = Field((i, k) => pushEast[k] * Cos[i]);
        double[] RowSlope(double[] p) => Field((i, k) => i == 0 ? (p[k + Columns] - p[k]) / d :
            i == Rows - 1 ? (p[k] - p[k - Columns]) / d : (p[k + Columns] - p[k - Columns]) / (2 * d));
        double[] twist = RowSlope(zonal);
        double[] own = new double[Cells], e = new double[Cells], w = new double[Cells], n = new double[Cells], s = new double[Cells];
        double[] force = new double[Cells];
        for (int k = 0; k < Cells; k++)
        {
            int i = k / Columns;
            w[k] = .07 / (c[i] * c[i] * d * d);
            e[k] = w[k] + 1 / d;
            n[k] = .07 * up[i] / (c[i] * d * d);
            s[k] = .07 * down[i] / (c[i] * d * d);
            own[k] = e[k] + w[k] + n[k] + s[k] + .001;
            force[k] = -((pushNorth[East(k)] - pushNorth[West(k)]) / (2 * d) - twist[k]) / c[i];
        }
        double[] stream = Solve(sea, own, e, w, n, s, force);
        double[] slope = RowSlope(stream);
        double[] flowEast = Field((_, k) => sea[k] ? .8 * Math.Tanh(.1 * -slope[k] / .8) : 0);
        double[] flowNorth = Field((i, k) => sea[k]
            ? .35 * Math.Tanh(.1 * ((stream[East(k)] - stream[West(k)]) / (2 * d * c[i])) / .35) : 0);

        double[] usual = UsualSea(sea);
        double[] cooler = Row(i => i == 0 ? (usual[1] - usual[0]) / d : i == Rows - 1 ? (usual[i] - usual[i - 1]) / d :
            (usual[i + 1] - usual[i - 1]) / (2 * d));
        for (int k = 0; k < Cells; k++)
        {
            int i = k / Columns;
            double spread = .08 * .08 / (c[i] * d * d);
            double Open(int other) => sea[k] && sea[other] ? 1 : 0;
            e[k] = (spread / c[i] + Math.Max(-flowEast[k], 0) / (c[i] * d)) * Open(East(k));
            w[k] = (spread / c[i] + Math.Max(flowEast[k], 0) / (c[i] * d)) * Open(West(k));
            n[k] = i < Rows - 1 ? (spread * up[i] + Math.Max(-flowNorth[k], 0) / d) * Open(k + Columns) : 0;
            s[k] = i > 0 ? (spread * down[i] + Math.Max(flowNorth[k], 0) / d) * Open(k - Columns) : 0;
            own[k] = 1 + e[k] + w[k] + n[k] + s[k];
        }
        var (coastEast, coastNorth) = Slope(Smooth(grid.Land, 3));
        var result = new double[winds.Length][];
        Parallel.For(0, winds.Length, date =>
        {
            WindField wind = winds[date].SurfaceWind;
            result[date] = Solve(sea, own, e, w, n, s, Field((i, k) =>
            {
                double steep = Hypot(coastEast[k], coastNorth[k]), turn = Math.Tanh(Latitude[i] / 8);
                double away = Math.Max((turn * wind.North[k] * -coastEast[k] + turn * wind.East[k] * coastNorth[k]) / Math.Max(steep, 1e-9), 0);
                double cold = sea[k] ? 4 * Math.Clamp(steep / .08, 0, 1) * away * Math.Clamp((usual[i] - 4) / 14, 0, 1) : 0;
                return -flowNorth[k] * cooler[i] - cold;
            }));
        });
        return result;
    }

    /// <summary>Average sea temperature by latitude, filled in across rows of land and smoothed.</summary>
    private double[] UsualSea(bool[] sea)
    {
        var known = new System.Collections.Generic.List<(int Row, double C)>();
        for (int i = 0; i < Rows; i++)
        {
            double sum = 0;
            int count = 0;
            for (int k = i * Columns; k < (i + 1) * Columns; k++)
                if (sea[k])
                {
                    sum += .5 * (grid.WaterWinterC[k] + grid.WaterSummerC[k]);
                    count++;
                }
            if (count > 0)
                known.Add((i, sum / count));
        }
        if (known.Count == 0)
            return Row(_ => -1.8);
        double[] rows = Row(i =>
        {
            int next = known.FindIndex(r => r.Row >= i);
            double value = next < 0 ? known[^1].C : next == 0 || known[next].Row == i ? known[next].C :
                known[next - 1].C + (known[next].C - known[next - 1].C) * (i - known[next - 1].Row) / (known[next].Row - known[next - 1].Row);
            return Math.Max(value, -1.8);
        });
        return Row(i =>
        {
            double sum = 0, all = 0;
            for (int j = 0; j < Rows; j++)
            {
                double weight = Math.Exp(-.5 * Square((Latitude[i] - Latitude[j]) / 7.5));
                sum += weight * rows[j];
                all += weight;
            }
            return sum / all;
        });
    }

    /// <summary>
    /// Solves for the value in each sea cell from its four neighbours (BiCGSTAB). Land stays zero. Throws when it does
    /// not settle, so the caller can keep the older weather.
    /// </summary>
    private static double[] Solve(bool[] sea, double[] own, double[] e, double[] w, double[] n, double[] s, double[] force)
    {
        void Apply(double[] x, double[] result)
        {
            for (int k = 0; k < Cells; k++)
            {
                if (!sea[k])
                    continue;
                double sum = own[k] * x[k] - e[k] * x[East(k)] - w[k] * x[West(k)];
                if (k < Cells - Columns)
                    sum -= n[k] * x[k + Columns];
                if (k >= Columns)
                    sum -= s[k] * x[k - Columns];
                result[k] = sum / own[k];
            }
        }
        static double Dot(double[] a, double[] b)
        {
            double sum = 0;
            for (int k = 0; k < Cells; k++)
                sum += a[k] * b[k];
            return sum;
        }

        double[] x = new double[Cells], r = new double[Cells], v = new double[Cells], p = new double[Cells], t = new double[Cells];
        for (int k = 0; k < Cells; k++)
            r[k] = sea[k] ? force[k] / own[k] : 0;
        double size = Math.Sqrt(Dot(r, r)), left = 1;
        // Next to no push, as on some planets with little sea. The answer is far below a millionth of a degree,
        // and the fixed cutoffs below would take it for a failure.
        if (size < 1e-9)
            return x;
        double[] r0 = (double[])r.Clone();
        double rho = 1, alpha = 1, omega = 1;
        void Pass(int limit)
        {
            for (int step = 0; step < limit && left >= 1e-8; step++)
            {
                double next = Dot(r0, r);
                if (Math.Abs(next) < 1e-30 || Math.Abs(omega) < 1e-30)
                    break;
                double beta = next / rho * (alpha / omega);
                for (int k = 0; k < Cells; k++)
                    p[k] = r[k] + beta * (p[k] - omega * v[k]);
                Apply(p, v);
                double bottom = Dot(r0, v);
                if (Math.Abs(bottom) < 1e-30)
                    break;
                alpha = next / bottom;
                for (int k = 0; k < Cells; k++)
                {
                    r[k] -= alpha * v[k];
                    x[k] += alpha * p[k];
                }
                left = Math.Sqrt(Dot(r, r)) / size;
                if (left < 1e-8)
                    break;
                Apply(r, t);
                double tt = Dot(t, t);
                if (tt < 1e-30)
                    break;
                omega = Dot(t, r) / tt;
                for (int k = 0; k < Cells; k++)
                {
                    x[k] += omega * r[k];
                    r[k] -= omega * t[k];
                }
                rho = next;
                left = Math.Sqrt(Dot(r, r)) / size;
            }
        }
        Pass(600);
        // On small-coverage planets with large flat ocean regions, the first pass can stall just above 1e-6.
        // Restart from the current solution with the true residual; planets that already converged are untouched.
        for (int restart = 0; restart < 3 && left >= 1e-8; restart++)
        {
            Apply(x, t);
            for (int k = 0; k < Cells; k++)
                r[k] = sea[k] ? force[k] / own[k] - t[k] : 0;
            left = Math.Sqrt(Dot(r, r)) / size;
            if (left < 1e-8)
                break;
            Array.Copy(r, r0, Cells);
            Array.Clear(p);
            Array.Clear(v);
            rho = 1;
            alpha = 1;
            omega = 1;
            Pass(600);
        }
        return double.IsFinite(left) && left <= 1e-5 ? x : throw new InvalidOperationException($"The ocean currents did not settle ({left:e1}).");
    }

    /// <summary>Water temperature on one date. A cell far from its neighbours is eased towards them.</summary>
    private double[] Sea(WindDate date, double[] change)
    {
        double[] field = Field((i, k) =>
        {
            double summer = (1 + Math.Tanh(Latitude[i] / 10) * date.WaterSeason) / 2;
            return (1 - summer) * grid.WaterWinterC[k] + summer * grid.WaterSummerC[k] + change[k];
        });
        return Field((i, k) =>
        {
            double sum = 0, all = 0;
            for (int row = -1; row <= 1; row++)
            {
                int at = Math.Clamp(i + row, 0, Rows - 1) * Columns + k % Columns;
                foreach (int near in (ReadOnlySpan<int>)[West(at), at, East(at)])
                {
                    sum += field[near] * grid.Ocean[near];
                    all += grid.Ocean[near];
                }
            }
            double average = sum / Math.Max(all, 1e-8);
            return average + Math.Clamp(field[k] - average, -2, 2);
        });
    }

    /// <summary>Currents move heat along a latitude. This takes out the part that cools or warms the whole belt.</summary>
    internal double[] Level(double[] temperature, double[] change)
    {
        double[] belt = Row(i =>
        {
            double sum = 0, water = 0;
            for (int k = i * Columns; k < (i + 1) * Columns; k++)
                (sum, water) = (sum + change[k] * grid.Ocean[k], water + grid.Ocean[k]);
            return sum / Math.Max(water, 1e-9);
        });
        double[] smooth = Row(i =>
        {
            double sum = 0;
            for (int n = -2; n <= 2; n++)
                sum += belt[Math.Clamp(i + n, 0, Rows - 1)] / 5;
            return sum;
        });
        return Field((i, k) => temperature[k] - smooth[i]);
    }

    // ---- Corrections near the equator, on high ground and inland

    /// <summary>One value per longitude: 1 over open ocean, less near mountain-driven monsoons and island chains.</summary>
    private double[] OpenOcean()
    {
        double[] south = SummerFootprint(-1).Plateau, north = SummerFootprint(1).Plateau;
        double[] land = Smooth(grid.Land, 8);
        var islands = new double[Columns];
        double all = 0;
        for (int i = 0; i < Rows; i++)
        {
            double weight = Math.Exp(-.5 * Square(Latitude[i] / 6));
            all += weight;
            for (int j = 0; j < Columns; j++)
                islands[j] += weight * land[i * Columns + j];
        }
        for (int j = 0; j < Columns; j++)
            islands[j] = 1 - Math.Max(Ramp(Math.Max(south[j], north[j]), .15, .85), Ramp(islands[j] / all, .1, .45));
        return SmoothAround(islands, 18);
    }

    /// <summary>1 at the equator, falling smoothly to 0 at the given latitude.</summary>
    private static double Bump(int i, double width) =>
        Math.Abs(Latitude[i]) < width ? Square(Math.Cos(.5 * Math.PI * Math.Abs(Latitude[i]) / width)) : 0;

    private WindDate Corrected(WindDate start, double[] annual, double[] exposure)
    {
        WindDate timed = Timed(start, annual);
        WindDate level = Levelled(timed, annual, exposure);
        WindField tropics = Carried(level, exposure), beyond = Ground(timed), inland = Ground(start);
        double[] land = Smooth(grid.Land, 5);
        double[] Join(Func<WindField, double[]> part)
        {
            double[] a = part(tropics), b = part(beyond), c = part(inland);
            return Field((i, k) =>
            {
                double wind = Math.Abs(Latitude[i]) < EquatorEnd ? a[k] : b[k];
                return wind + Ramp(Math.Abs(Latitude[i]), 20, 31) * Ramp(land[k], .25, .8) * (c[k] - wind);
            });
        }
        return level with { SurfaceWind = new(Join(x => x.East), Join(x => x.North)) };
    }

    /// <summary>The northward part alone of what weaker belts change. The westward trades keep their strength.</summary>
    private double[] NorthwardEase(WindDate date, double[] annual, double[] exposure)
    {
        double[] belts = Smooth(BeltsOf(date, annual), 3);
        double[] north = Carried(date with { Surface = Field((_, k) => date.Surface[k] - .05 * belts[k]) }, exposure).North;
        return Field((i, k) => Ramp(-Latitude[i], 0, 10) * (1 - Ramp(-Latitude[i], 16, EquatorEnd)) * (north[k] - date.SurfaceWind.North[k]));
    }

    /// <summary>How much of <see cref="SouthEase"/> applies in an hour: none from December to May.</summary>
    internal static double SouthSeason(long hour)
    {
        double day = (hour / 24.0 % 60 + 60) % 60;
        return Ramp(day, 12.5, 20) * (1 - Ramp(day, 35, 42.5));
    }

    private double[] BeltsOf(WindDate date, double[] annual)
    {
        double shift = 6 * date.BeltSeason;
        return Belts(grid, Field((i, k) => Math.Clamp(grid.BeltLatitude[k] - shift * Cos[i], -90, 90)),
            date.BeltSeason, date.TemperatureC, annual);
    }

    /// <summary>Evens out the belts beside the equator, where the turning is too weak to hold a sharp slope.</summary>
    private WindDate Levelled(WindDate date, double[] annual, double[] exposure)
    {
        double shift = 6 * date.BeltSeason;
        double[] now = BeltsOf(date, annual);
        double[] flat = Belts(grid, Field((i, k) =>
            Math.Clamp(grid.BeltLatitude[k] - shift * Cos[i] * (1 - .9 * Bump(i, 16)), -90, 90) * (1 - .45 * Bump(i, 16))),
            date.BeltSeason, date.TemperatureC, annual);
        double[] change = Smooth(Field((_, k) => flat[k] - now[k]), 3);
        return date with
        {
            Surface = Field((i, k) => date.Surface[k] + (Math.Abs(Latitude[i]) < EquatorEnd
                ? (1 - Ramp(Math.Abs(Latitude[i]), 16, EquatorEnd)) * change[k] * exposure[k % Columns] : 0)),
        };
    }

    /// <summary>High ground reaches into the wind above it.</summary>
    private (double[] East, double[] North) HighSlope(WindDate date)
    {
        var (surfaceEast, surfaceNorth) = Slope(date.Surface);
        var (lowerEast, lowerNorth) = Slope(date.Lower);
        var (upperEast, upperNorth) = Slope(date.Upper);
        double[] Mix(double[] surface, double[] lower, double[] upper) => Field((_, k) =>
        {
            double z = grid.LandElevationM[k];
            return surface[k] + grid.Land[k] * Math.Clamp((z - 1000) / 1500, 0, 1) * (lower[k] - surface[k]) +
                grid.Land[k] * Math.Clamp((z - 2500) / 7500, 0, 1) * (upper[k] - lower[k]);
        });
        return (Mix(surfaceEast, lowerEast, upperEast), Mix(surfaceNorth, lowerNorth, upperNorth));
    }

    /// <summary>Surface wind with high ground, and cold air draining off ice.</summary>
    private WindField Ground(WindDate date)
    {
        var (east, north) = HighSlope(date);
        WindField high = Wind(east, north, Field((i, k) => Hypot(highDrag[k], EquatorDrag * NearEquator(i))));
        WindField open = Wind(date.Surface, surfaceDrag);
        return Drained(date, new(Field((_, k) => grid.Land[k] > 0 ? high.East[k] : open.East[k]),
            Field((_, k) => grid.Land[k] > 0 ? high.North[k] : open.North[k])));
    }

    private WindField Drained(WindDate date, WindField wind)
    {
        double[] push = Field((_, k) => ice[k] * (9.81 / 270 / 80) * Math.Clamp(-.4 * (date.TemperatureC[k] - Lapse(k)), 0, 25));
        WindField drain = Wind(Field((_, k) => push[k] * drainEast[k]), Field((_, k) => push[k] * drainNorth[k]), surfaceDrag);
        return new(Field((_, k) => ice[k] > 0 ? wind.East[k] + drain.East[k] : wind.East[k]),
            Field((_, k) => ice[k] > 0 ? wind.North[k] + drain.North[k] : wind.North[k]));
    }

    /// <summary>Beside the equator, trade winds keep some of the speed they arrive with.</summary>
    private WindField Carried(WindDate date, double[] exposure)
    {
        var (east, north) = HighSlope(date);
        double[] drag = Field((i, k) => Hypot(highDrag[k], EquatorDrag * NearEquator(i) * (1 - .85 * Bump(i, 12))));
        WindField first = Wind(east, north, drag);
        double[] u = first.East, v = (double[])first.North.Clone();
        double[] from = Field((i, k) => Math.Clamp(Latitude[i] - 5 * Math.Tanh(first.North[k] / .4), -88.75, 88.75));
        for (int pass = 0; pass < 2; pass++)
        {
            double[] before = u;
            u = (double[])before.Clone();
            for (int k = 0; k < Cells; k++)
            {
                int i = k / Columns;
                double keep = .42 * Bump(i, 14) * exposure[k % Columns];
                if (keep == 0)
                    continue;
                double sum = 0, all = 0;
                for (int row = 0; row < Rows; row++)
                {
                    double weight = Cos[row] * Math.Exp(-.5 * Square((Latitude[row] - from[k]) / 7.5));
                    sum += weight * before[row * Columns + k % Columns];
                    all += weight;
                }
                double f = Sin[i], slow = drag[k], both = slow + keep, bottom = both * slow + f * f;
                double pushEast = -WindScale * east[k] + keep * (sum / all), pushNorth = -WindScale * north[k];
                u[k] = (slow * pushEast + f * pushNorth) / bottom;
                v[k] = (-f * pushEast + both * pushNorth) / bottom;
            }
        }
        return Drained(date, new(u, v));
    }

    // ---- Upper wind

    /// <summary>A gentler upper slope in the tropics, and the spin of air that leaves the warmest latitude aloft.</summary>
    private WindDate Upper(WindDate date)
    {
        double[] smooth = Smooth(date.TemperatureC, 12);
        double[] rows = Row(i => smooth.AsSpan(i * Columns, Columns).ToArray().Average());
        double hottest = double.MinValue, sum = 0, all = 0;
        for (int i = 0; i < Rows; i++)
            if (Math.Abs(Latitude[i]) <= 35)
                hottest = Math.Max(hottest, rows[i]);
        for (int i = 0; i < Rows; i++)
        {
            if (Math.Abs(Latitude[i]) > 35)
                continue;
            double weight = Math.Exp((rows[i] - hottest) / 2) * Cos[i];
            sum += weight * Latitude[i];
            all += weight;
        }
        double source = sum / all;
        var (east, north) = Slope(date.Upper);
        double[] share = Row(i => Math.Min(1, Math.Abs(Sin[i]) / Math.Sin(30 * Math.PI / 180)));
        WindField wind = Wind(Field((i, k) => east[k] * share[i]), Field((i, k) => north[k] * share[i]), upperDrag);
        double[] added = Row(i =>
        {
            double spin = 465 * (Square(Math.Cos(source * Math.PI / 180)) - Square(Cos[i])) / Cos[i];
            double cell = .5 * (1 - (Latitude[i] > source ? 1 : -1) * date.BeltSeason);
            return .12 * spin * cell * (1 - Ramp(Math.Abs(Latitude[i]), 30, 50)) / 23.19341;
        });
        return date with { UpperWind = new(Field((i, k) => wind.East[k] + added[i]), wind.North) };
    }
}
