// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using static System.Math;

namespace PlanetsmithLocalWeather;

/// <summary>
/// How wide a storm's winds reach, how low its pressure falls and how hard it rains. Widths are fitted on recorded storms and
/// rain follows a published formula driven by pressure, size and moisture. Repeats tools/atmosphere/width_c2.py.
/// </summary>
internal static class AtmosphereStormWinds
{
    private const double A = -1.25, B = -.672, C = .216, P = 2.178, Q = .078, Vary = .395, EdgeMs = 12, KmPerDeg = 111.2;
    /// <summary>Ordinary rain fits a real year into 60 days, so storm rain runs on the same clock.</summary>
    private const double Clock = 365.0 / 60;
    /// <summary>Set so that recorded storms give Taiwan and Puerto Rico their measured share of the year's rain.</summary>
    private const double RainScale = .77;
    private const double LuckSpread = .5;

    // Points and weights for adding up a curve from 0 to 1.
    private static readonly (double At, double Weight)[] Points = Legendre(64);
    private static readonly double[] DropByWind = MakeTable();

    private static (double, double)[] Legendre(int n)
    {
        var points = new (double, double)[n];
        for (int i = 0; i < n; i++)
        {
            double x = Cos(PI * (i + .75) / (n + .5)), slope = 0;
            for (int turn = 0; turn < 100; turn++)
            {
                double p = 1, before = 0;
                for (int k = 1; k <= n; k++)
                    (p, before) = (((2 * k - 1) * x * p - (k - 1) * before) / k, p);
                slope = n * (x * p - before) / (x * x - 1);
                double step = p / slope;
                x -= step;
                if (Abs(step) < 1e-15)
                    break;
            }
            points[i] = ((x + 1) / 2, 1 / ((1 - x * x) * slope * slope));
        }
        return points;
    }

    private static double[] MakeTable()
    {
        var table = new double[201];
        for (int i = 0; i < table.Length; i++)
            table[i] = PressureDrop(i / 2.0, 1, 20);
        return table;
    }

    /// <summary>This storm's lasting size against a middle one.</summary>
    internal static double OwnSize(AtmosphereStorm storm) => Exp(Vary * AtmosphereRandom.Bell(storm.Name + "|width"));

    /// <summary>This storm's lasting wetness. Averages 1. Two in three storms fall between about half and one and a half.</summary>
    internal static double Luck(AtmosphereStorm storm) =>
        Exp(LuckSpread * AtmosphereRandom.Bell(storm.Name + "|rain") - LuckSpread * LuckSpread / 2);

    internal static double Width(double ownSize, double sizeDeg, double lat) =>
        ownSize * Exp(C * (Abs(lat) - 20) / 10) * sizeDeg / (4.72 + .018 * Max(0, Abs(lat) - 12));

    private static double Scaled(double wind) => (Clamp(wind, 15, 85) - 40) / 20;

    /// <summary>Distance in degrees at which the wind has fallen to a speed, or 0 where it is never that strong.</summary>
    internal static double Reach(double wind, double width, double speed) =>
        wind < speed ? 0 : Exp(A + B * Scaled(wind) + (P + Q * Scaled(wind)) * Log(Max(wind, 1e-6) / speed)) * width;

    /// <summary>Where the wind is strongest, and where it has faded to nothing.</summary>
    internal static (double Peak, double Edge) Shape(double wind, double width)
    {
        double peak = Max(.10, Exp(A + B * Scaled(wind)) * width);
        return (peak, Max(Reach(wind, width, EdgeMs), 1.5 * Max(peak, width)));
    }

    /// <summary>Wind in metres per second at a distance in degrees from the centre of a storm.</summary>
    internal static double WindAt(double distance, double wind, double width)
    {
        var (peak, edge) = Shape(wind, width);
        return At(distance, wind, 1 / (P + Q * Scaled(wind)), peak, edge);
    }

    /// <summary>
    /// The wind a place feels from a storm. Beyond 250 km, winds below gale force fade away towards 1,000 km. Pressure and rain
    /// keep the full curve.
    /// </summary>
    internal static double FeltAt(double distance, double wind, double width)
    {
        const double gale = 34 * .514444;
        var (peak, edge) = Shape(wind, width);
        double value = At(distance, wind, 1 / (P + Q * Scaled(wind)), peak, edge);
        return value * (1 - AtmosphereGrid.Ramp(distance * KmPerDeg - Max(250, peak * KmPerDeg), 0, 750) * AtmosphereGrid.Ramp(gale - value, 0, gale - EdgeMs));
    }

    private static double At(double d, double wind, double fall, double peak, double edge)
    {
        d = Max(d, 1e-9);
        if (d >= edge)
            return 0;
        double value = d < peak ? wind * d / peak : wind * Pow(peak / d, fall);
        return d <= .75 * edge ? value : value * .5 * (1 + Cos(PI * (d - .75 * edge) / (.25 * edge)));
    }

    /// <summary>How far beyond its edge a storm's high cloud reaches.</summary>
    internal const double CloudDeg = 7;

    /// <summary>
    /// High cloud from 0 to 1 at a distance in degrees beyond the storm's edge. Thin streaks reach far ahead of it, spiral bands of
    /// cirrus thicken 150 to 80 km out, and closer in they join into a sheet. The bands curl out against the storm's own turn.
    /// </summary>
    /// <param name="angle">Where the place lies from the centre, anticlockwise from east, in radians.</param>
    internal static double HighCloudAt(double beyond, double distance, double angle, double lat)
    {
        if (beyond >= CloudDeg)
            return 0;
        double band = .5 + .5 * Cos(2 * (angle + (lat >= 0 ? 1.5 : -1.5) * Log(Max(distance, .1))));
        return Along(beyond, [(0, .6), (.72, .36), (1.35, .2), (6.3, .13), (7, 0)]) +
            band * Along(beyond, [(.72, 0), (1.35, .2), (3, .1), (6.3, .02), (7, 0)]);
    }

    private static double Along(double x, ReadOnlySpan<(double At, double Value)> points)
    {
        if (x <= points[0].At)
            return points[0].Value;
        for (int i = 1; i < points.Length; i++)
            if (x < points[i].At)
                return points[i - 1].Value + (points[i].Value - points[i - 1].Value) * (x - points[i - 1].At) / (points[i].At - points[i - 1].At);
        return points[^1].Value;
    }

    /// <summary>How far the pressure at the centre lies below its surroundings, in hPa, from the balance of wind and pressure.</summary>
    internal static double PressureDrop(double wind, double width, double lat)
    {
        double air = Min(1, Max(.8, .87 + .0035 * (wind - 38))), turning = 2 * 7.2921e-5 * Abs(Sin(lat * PI / 180)), sum = 0;
        double fall = 1 / (P + Q * Scaled(wind));
        var (peak, edge) = Shape(wind, width);
        foreach (var (at, weight) in Points)
        {
            double r = at * edge, v = At(r, wind, fall, peak, edge) / air;
            sum += weight * 1.15 * (v * v / (r * KmPerDeg * 1000) + turning * v);
        }
        return sum * edge * KmPerDeg * 1000 / 100;
    }

    /// <summary>Rain at a distance in degrees, in game millimetres an hour, before the storm's luck.</summary>
    internal static double RainAt(double distance, double wind, double width, double lat, double damp, double ownSize)
    {
        double far = ownSize / Exp(Vary * Vary), edge = 1 - distance / (4.5 * far);
        if (wind < 7.5 || damp < .28 && wind < 15 || edge <= 0)
            return 0;
        // The wind a middle storm would need for the same pressure.
        double drop = PressureDrop(wind, width, lat);
        int k = Array.BinarySearch(DropByWind, drop);
        double felt = k >= 0 ? k / 2.0 : ~k >= DropByWind.Length ? 100 : ~k == 0 ? 0 :
            (~k - 1 + (drop - DropByWind[~k - 1]) / (DropByWind[~k] - DropByWind[~k - 1])) / 2;
        double u = 1 + (felt / .514444 - 35) / 33, middle = Max(0, -1.1 + 3.96 * u), top = Max(0, -1.6 + 4.8 * u);
        double peak = Max(10, 64 - 13 * u), fade = Max(40, 150 - 16 * u), km = distance * KmPerDeg / far;
        double inches = km <= peak ? middle + (top - middle) * km / peak : top * Exp(-(km - peak) / fade);
        return inches * 25.4 / 24 * Min(1, edge / .25) * (.4 + .75 * damp) * Clock * RainScale;
    }
}

/// <summary>What typhoons do at one place, and how the year's rain is shared with ordinary weather.</summary>
internal static class AtmosphereStormSite
{
    /// <summary>The share of rain expected from typhoons always comes from these first years, so it never changes.</summary>
    internal const int ExpectedYears = 20;
    /// <summary>A typhoon's fainter outer rain counts towards the year's total but is not worth a rainy sky.</summary>
    internal const double LeastMm = .5;
    private const double MostShare = .5, AroundDeg = 2, NearDeg = 12;
    private const int YearHours = AtmosphereSystems.YearHours;

    /// <summary>One storm at one place in one whole hour.</summary>
    internal readonly record struct Hour(long At, double Distance, double WindMs, double RainMm, double CentreHpa, double WindFrom, double HighCloud = 0);

    /// <summary>Every whole hour of a storm that ever comes near, or nothing.</summary>
    internal static Hour[] Pass(AtmosphereStorm storm, double lon, double lat, bool withLuck = true, bool withPressure = false, bool withCloud = false)
    {
        Direction place = Direction.At(lon, lat);
        var (east, north) = place.Basis();
        int shown = storm.Shown;
        double near = Cos(NearDeg * PI / 180);
        bool close = false;
        for (int i = 0; i < shown && !close; i++)
            close = Direction.At(storm.Path[i].Longitude, storm.Path[i].Latitude).Dot(place) > near;
        if (!close)
            return [];
        long last = storm.Path[shown - 1].Tick;
        int count = (int)(AtmosphereStorm.HourAfter(last) - storm.FirstHour);
        double own = AtmosphereStormWinds.OwnSize(storm), luck = withLuck ? AtmosphereStormWinds.Luck(storm) : 1;
        var hours = new Hour[Max(0, count)];
        for (int n = 0; n < hours.Length; n++)
        {
            long since = (storm.FirstHour + n) * AtmosphereStorm.Hour - storm.Start;
            ref readonly StormFix a = ref storm.Path[since / AtmosphereStorm.Step];
            ref readonly StormFix b = ref storm.Path[Min(since / AtmosphereStorm.Step + 1, shown - 1)];
            double f = since % AtmosphereStorm.Step / (double)AtmosphereStorm.Step;
            double wind = a.WindMs + f * (b.WindMs - a.WindMs), size = a.SizeDeg + f * (b.SizeDeg - a.SizeDeg), damp = a.Damp + f * (b.Damp - a.Damp);
            double d = AtmosphereStorm.Distance(storm.Hours[n], place), width = AtmosphereStormWinds.Width(own, size, lat);
            hours[n] = new(storm.FirstHour + n, d, AtmosphereStormWinds.FeltAt(d, wind, width),
                d < NearDeg ? AtmosphereStormWinds.RainAt(d, wind, width, lat, damp, own) * luck : 0,
                withPressure ? 1010 - AtmosphereStormWinds.PressureDrop(wind, width, lat) : 0,
                FromCentre(storm.Hours[n].Dot(east), storm.Hours[n].Dot(north), lat),
                withCloud ? Cloud(storm.Hours[n]) : 0);

            double Cloud(Direction centre)
            {
                var (outEast, outNorth) = centre.Basis();
                double edge = AtmosphereStormWinds.Shape(wind, width).Edge;
                if (d - edge >= AtmosphereStormWinds.CloudDeg)
                    return 0;
                double wet = Edge(wind, width, lat, damp, own, luck, Max(edge, d));
                return AtmosphereStormWinds.HighCloudAt(d - wet, d, Atan2(place.Dot(outNorth), place.Dot(outEast)), lat);
            }
        }
        return hours;
    }

    /// <summary>
    /// How far out, in degrees, a storm's wind or its real rain reaches. Rain that would darken the sky can go further than the
    /// wind. Looks no further than the distance given.
    /// </summary>
    private static double Edge(double wind, double width, double lat, double damp, double own, double luck, double most)
    {
        double wet = AtmosphereStormWinds.Shape(wind, width).Edge, dry = Max(wet, most);
        bool Rains(double at) => AtmosphereStormWinds.RainAt(at, wind, width, lat, damp, own) * luck >= LeastMm;
        if (Rains(dry))
            return dry;
        if (Rains(wet))
            for (int i = 0; i < 7; i++)
            {
                double middle = (wet + dry) / 2;
                (wet, dry) = Rains(middle) ? (middle, dry) : (wet, middle);
            }
        return wet;
    }

    /// <summary>
    /// The circle a living storm's wind and rain fill at one moment, for the world map. A storm reaches further on its poleward
    /// side, so the middle of the circle lies a little poleward of the storm's centre.
    /// </summary>
    internal static (Direction Middle, double Radius) Circle(AtmosphereStorm storm, long tick)
    {
        long index = DivRem(tick - storm.Start, AtmosphereStorm.Step, out long left);
        StormFix a = storm.Path[index], b = storm.Path[Min(index + 1, storm.Path.Length - 1)];
        double f = left / (double)AtmosphereStorm.Step, own = AtmosphereStormWinds.OwnSize(storm), luck = AtmosphereStormWinds.Luck(storm);
        double Mix(double x, double y) => x + f * (y - x);
        double wind = Mix(a.WindMs, b.WindMs), size = Mix(a.SizeDeg, b.SizeDeg), damp = Mix(a.Damp, b.Damp);
        Direction centre = storm.CentreAt(tick);
        double lat = centre.Latitude;
        double At(double there) => Edge(wind, AtmosphereStormWinds.Width(own, size, there), there, damp, own, luck, NearDeg);
        double about = At(lat), north = At(Min(lat + about, 90)), south = At(Max(lat - about, -90));
        return (Direction.At(centre.Longitude, Clamp(lat + (north - south) / 2, -90, 90)), (north + south) / 2);
    }

    /// <summary>
    /// A living storm's cloud over a place, seen from above: how many degrees the place lies beyond the thick rain cloud, how far
    /// out it is against that cloud's edge, the high cloud around it, how open the eye is, and the spiral arms from 0 to 1.
    /// </summary>
    /// <param name="leastEyeDeg">The smallest eye a picture can show.</param>
    internal static (double Beyond, double Out, double High, double Eye, double Spiral) CloudAt(AtmosphereStorm storm, long tick, Direction place, double leastEyeDeg = 0)
    {
        Direction centre = storm.CentreAt(tick);
        double d = AtmosphereStorm.Distance(centre, place), lat = place.Latitude;
        if (d >= NearDeg + AtmosphereStormWinds.CloudDeg)
            return (d, 9, 0, 0, 0);
        long index = DivRem(tick - storm.Start, AtmosphereStorm.Step, out long left);
        StormFix a = storm.Path[index], b = storm.Path[Min(index + 1, storm.Path.Length - 1)];
        double f = left / (double)AtmosphereStorm.Step, own = AtmosphereStormWinds.OwnSize(storm), luck = AtmosphereStormWinds.Luck(storm);
        double Mix(double x, double y) => x + f * (y - x);
        double wind = Mix(a.WindMs, b.WindMs), width = AtmosphereStormWinds.Width(own, Mix(a.SizeDeg, b.SizeDeg), lat);
        var shape = AtmosphereStormWinds.Shape(wind, width);
        double edge = Edge(wind, width, lat, Mix(a.Damp, b.Damp), own, luck, NearDeg), beyond = d - edge;
        var (east, north) = centre.Basis();
        double angle = Atan2(place.Dot(north), place.Dot(east));
        // The same eye as a colony sees in TyphoonPassage.
        bool open = wind >= 33 && Mix(a.Northern, b.Northern) < .55 && Mix(a.Land, b.Land) < .5;
        return (beyond, d / edge, AtmosphereStormWinds.HighCloudAt(beyond, d, angle, lat),
            open ? Clamp((.55 - d / Max(shape.Peak, leastEyeDeg / .45)) / .2, 0, 1) : 0,
            .5 + .5 * Cos(2 * (angle + (lat >= 0 ? 1.5 : -1.5) * Log(Max(d, .1)))));
    }

    /// <summary>
    /// Where a storm's wind comes from, for a centre that lies this far east and north. It circles anticlockwise in the north and
    /// clockwise in the south, and leans in towards the centre near the ground.
    /// </summary>
    internal static double FromCentre(double east, double north, double lat)
    {
        const double inward = 20;
        double centre = Atan2(east, north) * 180 / PI, from = centre + (lat >= 0 ? -1 : 1) * (90 + inward);
        return (from % 360 + 360) % 360;
    }

    /// <summary>Where two winds together come from, in degrees. A direction that is not a number is still air.</summary>
    internal static double Together(double ms, double from, double otherMs, double otherFrom)
    {
        if (!(otherMs > 0) || !double.IsFinite(otherFrom))
            return from;
        if (!(ms > 0) || !double.IsFinite(from))
            return otherFrom;
        double a = from * PI / 180, b = otherFrom * PI / 180;
        double turned = Atan2(ms * Sin(a) + otherMs * Sin(b), ms * Cos(a) + otherMs * Cos(b)) * 180 / PI;
        return turned < 0 ? turned + 360 : turned;
    }

    /// <summary>Rain and wind of whichever storm is worst in each hour of one year.</summary>
    /// <param name="from">Filled with where the strongest storm wind comes from, for hours that have one.</param>
    /// <param name="highCloud">Filled with the storms' high cloud, which reaches well ahead of their wind and rain.</param>
    internal static (double[] RainMm, double[] WindMs) Year(AtmosphereStorm[] storms, double lon, double lat, int year, double[]? from = null, TyphoonPassage?[]? passages = null,
        TyphoonPassage?[]? rainPassages = null, double[]? highCloud = null)
    {
        double[] rain = new double[YearHours], wind = new double[YearHours];
        long first = (long)year * YearHours;
        foreach (AtmosphereStorm storm in storms)
        {
            if (storm.FirstHour >= first + YearHours || storm.FirstHour + storm.Hours.Length <= first)
                continue;
            Hour[] hours = Pass(storm, lon, lat, withCloud: highCloud != null);
            TyphoonPassage? passage = null;
            foreach (Hour hour in hours)
                if (hour.At >= first && hour.At < first + YearHours)
                {
                    int i = (int)(hour.At - first);
                    if (passages != null && (hour.WindMs > wind[i] || (wind[i] == 0 && hour.RainMm > rain[i])))
                        passages[i] = passage ??= new(storm, lon, lat, hours);
                    if (rainPassages != null && hour.RainMm > rain[i])
                        rainPassages[i] = passage ??= new(storm, lon, lat, hours);
                    if (from != null && hour.WindMs > wind[i])
                        from[i] = hour.WindFrom;
                    if (highCloud != null)
                        highCloud[i] = Max(highCloud[i], hour.HighCloud);
                    (rain[i], wind[i]) = (Max(rain[i], hour.RainMm), Max(wind[i], hour.WindMs));
                }
        }
        return (rain, wind);
    }

    /// <summary>
    /// Typhoon rain in an average year, in mm. It averages the area around a place and leaves out each storm's luck, so that one
    /// freak storm does not set it. Needs the storms of <see cref="ExpectedYears"/>.
    /// </summary>
    internal static double Expected(AtmosphereStorm[] storms, double lon, double lat)
    {
        var sums = new double[9];
        Parallel.For(0, 9, n =>
        {
            double x = lon + (n / 3 - 1) * AroundDeg / Max(Cos(lat * PI / 180), .15);
            double y = Clamp(lat + (n % 3 - 1) * AroundDeg, -90, 90);
            foreach (AtmosphereStorm storm in storms)
                foreach (Hour hour in Pass(storm, x, y, withLuck: false))
                    if (hour.At is >= 0 and < ExpectedYears * YearHours)
                        sums[n] += hour.RainMm;
        });
        double sum = 0;
        foreach (double s in sums)
            sum += s / 9;
        return sum / ExpectedYears;
    }

    /// <summary>The part of an average year set aside for typhoons, and how far their rain is cut to fit it.</summary>
    internal static (double SetAside, double Fit) Share(double expected, double usualMm)
    {
        double share = usualMm > 0 ? Min(MostShare, expected / usualMm) : 0;
        return (share, expected > 0 ? share * usualMm / expected : 0);
    }

    /// <summary>
    /// One year of rain. Ordinary rain makes room for typhoons every year, and typhoons come on top, so stormy years are wetter.
    /// Where both rain in an hour the heavier counts. Only typhoon rain is cut to keep the year under its ceiling.
    /// </summary>
    internal static double[] Combine(double[] ordinary, double[] storm, double usualMm, double thisYearMm, double expected)
    {
        var (share, fit) = Share(expected, usualMm);
        double hourly = Min(100, .1 * thisYearMm), plain = 0, extra = 0;
        var total = new double[ordinary.Length];
        for (int i = 0; i < total.Length; i++)
        {
            double usual = ordinary[i] * (1 - share);
            total[i] = Max(usual, Min(storm[i] * fit, hourly));
            (plain, extra) = (plain + usual, extra + total[i] - usual);
        }
        // Dry places swing further from year to year.
        double room = (1.8 + 1.2 * Clamp((600 - usualMm) / 400, 0, 1)) * usualMm - plain;
        if (extra > room)
            for (int i = 0; i < total.Length; i++)
                total[i] = ordinary[i] * (1 - share) + (total[i] - ordinary[i] * (1 - share)) * Max(room, 0) / extra;
        return total;
    }
}
