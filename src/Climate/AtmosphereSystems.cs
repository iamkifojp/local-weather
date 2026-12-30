// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using static PlanetsmithLocalWeather.AtmosphereGrid;

namespace PlanetsmithLocalWeather;

/// <summary>A direction from the planet's centre, or along its surface.</summary>
internal readonly record struct Direction(double X, double Y, double Z)
{
    public static Direction operator +(Direction a, Direction b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Direction operator -(Direction a, Direction b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Direction operator *(double s, Direction a) => new(s * a.X, s * a.Y, s * a.Z);
    internal double Dot(Direction b) => X * b.X + Y * b.Y + Z * b.Z;
    internal double Length => Math.Sqrt(Dot(this));
    internal Direction Cross(Direction b) => new(Y * b.Z - Z * b.Y, Z * b.X - X * b.Z, X * b.Y - Y * b.X);
    internal Direction Unit => Length is > 0 and var size ? 1 / size * this : this;

    internal static Direction At(double lon, double lat)
    {
        double x = lon * Math.PI / 180, y = lat * Math.PI / 180;
        return new(Math.Cos(y) * Math.Cos(x), Math.Cos(y) * Math.Sin(x), Math.Sin(y));
    }

    internal double Longitude => Math.Atan2(Y, X) * 180 / Math.PI;
    internal double Latitude => Math.Asin(Math.Clamp(Z, -1, 1)) * 180 / Math.PI;

    internal (Direction East, Direction North) Basis()
    {
        double size = Math.Sqrt(X * X + Y * Y);
        if (size < 1e-8)
            return (new(1, 0, 0), new(0, Z >= 0 ? 1 : -1, 0));
        Direction east = new(-Y / size, X / size, 0);
        return (east, Cross(east).Unit);
    }

    /// <summary>Moves along the surface by degrees to the east and north.</summary>
    internal Direction Moved(double east, double north)
    {
        double distance = Math.Sqrt(east * east + north * north);
        if (distance < 1e-12)
            return this;
        var (e, n) = Basis();
        double angle = distance * Math.PI / 180;
        return (Math.Cos(angle) * this + Math.Sin(angle) / distance * (east * e + north * n)).Unit;
    }
}

/// <summary>Where a place sits between the centres of its four grid cells.</summary>
internal readonly struct GridSpot
{
    private readonly int southWest, southEast, northWest, northEast, ring;
    private readonly double x, y, polar;

    internal GridSpot(double lon, double lat)
    {
        double across = (lon + 180 - CellDeg / 2) % 360;
        across = (across < 0 ? across + 360 : across) / CellDeg;
        double up = Math.Clamp((Math.Clamp(lat, -90, 90) + 90 - CellDeg / 2) / CellDeg, 0, Rows - 1);
        int j = (int)Math.Floor(across), i = (int)Math.Floor(up), above = Math.Min(i + 1, Rows - 1);
        (x, y) = (across - j, up - i);
        j %= Columns;
        int next = (j + 1) % Columns;
        (southWest, southEast) = (i * Columns + j, i * Columns + next);
        (northWest, northEast) = (above * Columns + j, above * Columns + next);
        polar = Math.Min(1, Math.Max(0, 90 - Math.Abs(lat)) / (CellDeg / 2));
        ring = lat > 0 ? Cells - Columns : 0;
    }

    /// <summary>Winds fade to calm at the pole itself. Everything else becomes the average of the last row.</summary>
    internal double Of(double[] field, bool wind = false)
    {
        double south = field[southWest] * (1 - x) + field[southEast] * x;
        double north = field[northWest] * (1 - x) + field[northEast] * x;
        double value = south * (1 - y) + north * y;
        if (polar >= 1)
            return value;
        double pole = 0;
        if (!wind)
            for (int j = 0; j < Columns; j++)
                pole += field[ring + j] / Columns;
        return pole + (value - pole) * polar;
    }
}

/// <summary>A travelling high or low at one whole hour.</summary>
/// <param name="Ahead">The way it is moving.</param>
/// <param name="Equatorward">At a right angle to that, on the side of the equator.</param>
/// <param name="Strength">From 0 at birth to 1 and back to 0.</param>
/// <param name="Turning">0 at the equator, 1 from 20° latitude. Weak turning cannot hold a front.</param>
/// <param name="ContrastC">Temperature difference across its fronts.</param>
internal readonly record struct SystemHour(
    Direction Centre, Direction Ahead, Direction Equatorward, double East, double North, double Strength, double Turning, double ContrastC)
{
    internal bool HasFronts => Strength >= .15 && Turning >= .15;
}

/// <summary>
/// The extra depth of a low that grows into a winter cyclone. Kept apart from the low itself, whose path and strength typhoons read.
/// </summary>
/// <param name="Hpa">Extra pressure at the centre for each of the low's hours, 0 or below.</param>
/// <param name="RadiusDeg">How far it reaches, farther than the ordinary low.</param>
internal sealed record WinterDepth(double[] Hpa, double RadiusDeg);

/// <summary>One travelling high or low. Lows carry a warm front ahead and a longer cold front behind.</summary>
internal sealed class MovingSystem
{
    internal const double WarmHalfWidth = 3.2, ColdHalfWidth = 2;
    private static readonly double WarmAlongX = CosDeg(30), WarmAlongY = SinDeg(30), WarmAheadX = CosDeg(-60), WarmAheadY = SinDeg(-60);
    private static readonly double ColdAlongX = CosDeg(125), ColdAlongY = SinDeg(125), ColdAheadX = CosDeg(35), ColdAheadY = SinDeg(35);

    internal required int Slot { get; init; }
    internal required int Cell { get; init; }
    internal required bool IsLow { get; init; }
    internal required double BirthHour { get; init; }
    internal required double LifeHours { get; init; }
    internal required double RadiusDeg { get; init; }
    /// <summary>Pressure at the centre at full strength, against its surroundings. Lows are negative.</summary>
    internal required double PeakHpa { get; init; }
    internal required double FrontStrength { get; init; }
    /// <summary>The hour of the first entry in <see cref="Hours"/>.</summary>
    internal required long FirstHour { get; init; }
    internal required SystemHour[] Hours { get; init; }
    /// <summary>Null for all but winter cyclones.</summary>
    internal WinterDepth? Winter { get; init; }
    internal Direction Middle { get; init; }
    /// <summary>Nothing farther than this from <see cref="Middle"/> ever feels it.</summary>
    internal double ReachDeg { get; init; }

    internal string Id => $"S{(Slot < 0 ? "-" : "+")}{Math.Abs(Slot):0000}-C{Cell:00}-0-{(IsLow ? 'L' : 'H')}";
    internal double WarmLength => RadiusDeg;
    internal double ColdLength => 1.35 * RadiusDeg;
    internal double ColdBack => .45 * RadiusDeg;
    internal double ContrastShare => .55 + .45 * FrontStrength;

    private static double CosDeg(double a) => Math.Cos(a * Math.PI / 180);
    private static double SinDeg(double a) => Math.Sin(a * Math.PI / 180);

    /// <summary>Where a place lies against the centre and both fronts at one hour. Distances in degrees.</summary>
    internal readonly record struct Position(
        double Distance, double WarmAlong, double WarmAhead, double ColdAlong, double ColdAhead, Direction Away,
        double Ahead = 0, double Equatorward = 0);

    internal static Position Locate(in SystemHour hour, Direction place)
    {
        double dot = Math.Clamp(hour.Centre.Dot(place), -1, 1);
        double distance = Math.Acos(dot) * 180 / Math.PI;
        Direction away = 1 / Math.Sqrt(Math.Max(1e-24, 1 - dot * dot)) * (place - dot * hour.Centre);
        double x = away.Dot(hour.Ahead) * distance, y = away.Dot(hour.Equatorward) * distance;
        return new(distance, x * WarmAlongX + y * WarmAlongY, x * WarmAheadX + y * WarmAheadY,
            x * ColdAlongX + y * ColdAlongY, x * ColdAheadX + y * ColdAheadY, away, x, y);
    }

    /// <summary>1 at the centre, smoothly 0 at the radius, and how fast it falls per radius.</summary>
    internal (double Share, double Fall) Core(double distance) => Bowl(distance, RadiusDeg);

    internal static (double Share, double Fall) Bowl(double distance, double radius)
    {
        double r = distance / radius;
        if (r >= 1)
            return (0, 0);
        double left = 1 - r;
        return (left * left * left * (1 + 3 * r), -12 * r * left * left);
    }

    /// <summary>The dip in pressure along the cold front, outside the core.</summary>
    internal double Trough(in SystemHour hour, in Position at, double core)
    {
        if (!IsLow)
            return 0;
        double edge = .2 * RadiusDeg;
        double fade = Math.Clamp((at.ColdAlong + ColdBack) / edge, 0, 1) * Math.Clamp((ColdLength - at.ColdAlong) / edge, 0, 1);
        double off = at.ColdAhead / 2.5;
        return -2.2 * hour.Strength * hour.Turning * (1 - core) * (fade * fade * (3 - 2 * fade)) * Math.Exp(-.5 * off * off);
    }

    internal static double TroughSlope(double trough, in Position at) => trough * (-at.ColdAhead / 6.25);
    internal static Direction ColdNormal(in SystemHour hour) => ColdAheadX * hour.Ahead + ColdAheadY * hour.Equatorward;

    internal bool AlongWarm(in Position at) => at.WarmAlong >= 0 && at.WarmAlong <= WarmLength;
    internal bool AlongCold(in Position at) => at.ColdAlong >= -ColdBack && at.ColdAlong <= ColdLength;
    internal bool InWarm(in Position at) => AlongWarm(at) && Math.Abs(at.WarmAhead) <= 2 * WarmHalfWidth;
    internal bool InCold(in Position at) => AlongCold(at) && Math.Abs(at.ColdAhead) <= 2 * ColdHalfWidth;

    internal static bool AlongWinterWarm(in Position at, double winterRadius) => at.WarmAlong >= 0 && at.WarmAlong <= .85 * winterRadius;
    internal static bool AlongWinterCold(in Position at, double winterRadius) => at.ColdAlong >= -.25 * winterRadius && at.ColdAlong <= .95 * winterRadius;

    /// <summary>Winter cyclone frontal, squall, warm-sector break, dry-slot, and poleward wrap-around forcing at one hour.</summary>
    internal readonly record struct WinterWeather(
        double WarmLift, double ColdLift, double WrapLift, double Squall, double WarmBreak, double DrySlot);

    internal static WinterWeather WinterAt(in SystemHour hour, in Position at, double winterRadius, double winterHpa, double siteLatDeg = 45)
    {
        double w = Math.Clamp(-winterHpa / 20.0, 0, 1.25), turn = hour.Turning, r = winterRadius;
        double latBand = Ramp(Math.Abs(siteLatDeg), 15, 22);
        if (w <= 0 || turn < .15 || latBand <= 0)
            return default;
        double warmTaper = Ramp(at.WarmAlong, -.5, 1.5) * (1 - Ramp(at.WarmAlong, .45 * r, .72 * r));
        double warmLift = .72 * Math.Min(1, w) * turn * latBand * warmTaper * Math.Exp(-.5 * Math.Pow((at.WarmAhead - 1.0) / 2.2, 2));
        double warmBreak = latBand * Ramp(at.Equatorward, .06 * r, .16 * r) * Ramp(-at.WarmAhead, .8, 2.2) *
            Ramp(at.ColdAhead, 1.0, 2.4) * (1 - Ramp(at.Distance, .75 * r, .95 * r)) * Ramp(w, .15, .45);
        double coldTaper = Ramp(at.ColdAlong, -.25 * r, 0) * (1 - Ramp(at.ColdAlong, .70 * r, .95 * r));
        double coldLift = .65 * Math.Min(1, w) * turn * latBand * coldTaper * Math.Exp(-.5 * Math.Pow(at.ColdAhead / 1.4, 2));
        double squallTaper = Ramp(at.ColdAlong, .05 * r, .18 * r) * (1 - Ramp(at.ColdAlong, .75 * r, .95 * r));
        double squall = .95 * Ramp(w, .20, .55) * turn * latBand * squallTaper * Math.Exp(-.5 * Math.Pow(at.ColdAhead / .75, 2));
        double drySlot = latBand * Ramp(at.Equatorward, .06 * r, .18 * r) * Ramp(-at.ColdAhead, 1.0, 2.5) *
            (1 - Ramp(-at.ColdAhead, 6.0, 10.0)) * Ramp(w, .20, .50);
        double ax = (at.Ahead + .05 * r) / (.52 * r), ay = (at.Equatorward + .20 * r) / (.40 * r);
        double commaR = Math.Sqrt(ax * ax + ay * ay);
        double wrapLift = .82 * Math.Min(1, w) * turn * latBand * (1 - Ramp(commaR, .35, 1.0)) * (1 - Ramp(at.Equatorward, .02 * r, .16 * r));
        return new(warmLift, coldLift, wrapLift, squall, warmBreak, drySlot);
    }

    /// <summary>How hard each front lifts the air at a place inside it.</summary>
    internal static double WarmLift(in SystemHour hour, in Position at, double front) =>
        .55 * front * (hour.Strength * hour.Turning) * Math.Exp(-.5 * (at.WarmAhead / 1.8) * (at.WarmAhead / 1.8));

    internal double ColdLift(in SystemHour hour, in Position at, double front)
    {
        double along = at.ColdAlong;
        double taper = along < 0 ? 1 - .45 * -along / ColdBack : along <= RadiusDeg ? 1 :
            1 - .35 * (along - RadiusDeg) / (ColdLength - RadiusDeg);
        return .85 * front * taper * (hour.Strength * hour.Turning) * Math.Exp(-.5 * at.ColdAhead * at.ColdAhead);
    }
}

/// <summary>
/// Every travelling high and low of a world, and the base wind that carries them. Each comes from the world's seed, its
/// birth date and its birthplace alone, so any year can be asked for first. Safe on any thread.
/// </summary>
internal sealed class AtmosphereSystems
{
    internal const int YearHours = 1440;
    /// <summary>The longest any of them lives.</summary>
    internal const int LongestLife = 192;
    private const int SlotHours = 12, YearSlots = YearHours / SlotHours;

    private readonly record struct BirthCell(double South, double North, double West, double East);
    private static readonly BirthCell[] BirthCells = MakeCells();

    private readonly ConcurrentDictionary<int, Lazy<MovingSystem[]>> years = new();
    private readonly ConcurrentDictionary<(bool North, int Year), Lazy<Dictionary<(int, int), double[]>>> winters = new();

    internal AtmosphereWinds Winds { get; }
    internal int Seed { get; }

    internal WindRules Rules { get; }
    /// <summary>The weak drifting changes between the highs and lows.</summary>
    internal AtmosphereBackground Background { get; }

    /// <summary>How much milder a planet the timing of rain and snow reads. 0 on all but very cold planets. See <see cref="PlanetCheck"/>.</summary>
    internal double MilderC { get; }

    internal AtmosphereSystems(AtmosphereWinds winds, int seed, WindRules? rules = null, double milderC = 0) =>
        (Winds, Seed, Rules, Background, MilderC) = (winds, seed, rules ?? WindRules.Current, new(seed), milderC);

    private static BirthCell[] MakeCells()
    {
        int[] counts = [5, 7, 10, 11, 12, 12, 11, 10, 7, 5];
        var cells = new List<BirthCell>();
        for (int band = 0; band < counts.Length; band++)
        {
            double width = 360.0 / counts[band];
            for (int j = 0; j < counts[band]; j++)
                cells.Add(new(-75 + 15 * band, -60 + 15 * band, -180 + j * width, -180 + j * width + width));
        }
        return [.. cells];
    }

    /// <summary>The two of <see cref="AtmosphereWinds.Days"/> around a moment, and the share of the second.</summary>
    internal static (int Before, int After, double Share) Season(double hour)
    {
        double day = hour / 24 % 60;
        if (day < 0)
            day += 60;
        int after = day < 5 || day >= 50 ? 0 : day < 20 ? 1 : day < 35 ? 2 : 3;
        double part = (day < 5 ? day + 10 : day - (after == 0 ? 50 : 15 * after - 10)) / 15;
        return ((after + 3) % 4, after, .5 - .5 * Math.Cos(Math.PI * part));
    }

    private double Temperature(double hour, double lon, double lat)
    {
        var (a, b, share) = Season(hour);
        var spot = new GridSpot(lon, lat);
        return spot.Of(Winds.Dates[a].TemperatureC) * (1 - share) + spot.Of(Winds.Dates[b].TemperatureC) * share;
    }

    private double TemperatureSlope(double hour, double lon, double lat)
    {
        double north = Math.Min(89, lat + 2.5), south = Math.Max(-89, lat - 2.5);
        return north <= south ? 0 : (Temperature(hour, lon, north) - Temperature(hour, lon, south)) / (north - south);
    }

    /// <summary>How the base wind carries a system, in degrees per hour. Uses the lower and upper wind equally.</summary>
    private (double East, double North) Steering(double hour, double lon, double lat)
    {
        const double low = .5 * 1.55 * AtmosphereWinds.LowerMs * .11, high = .5 * .36 * AtmosphereWinds.UpperMs * .11;
        var (a, b, share) = Season(hour);
        var spot = new GridSpot(lon, lat);
        WindDate one = Winds.Dates[a], two = Winds.Dates[b];
        double Mix(double[] x, double[] y) => spot.Of(x, true) * (1 - share) + spot.Of(y, true) * share;
        double east = low * Mix(one.LowerWind.East, two.LowerWind.East) + high * Mix(one.UpperWind.East, two.UpperWind.East);
        double north = low * Mix(one.LowerWind.North, two.LowerWind.North) + high * Mix(one.UpperWind.North, two.UpperWind.North);
        (east, north) = (Rules.Travel * east, Rules.Travel * north);
        double speed = Math.Sqrt(east * east + north * north);
        return speed > 1.6 ? (east * 1.6 / speed, north * 1.6 / speed) : (east, north);
    }

    /// <summary>Everything that can be felt at some time between two hours, in order of birth.</summary>
    internal List<MovingSystem> Between(long from, long to)
    {
        long first = FloorDiv(from - LongestLife, SlotHours), last = FloorDiv(to, SlotHours);
        var found = new List<MovingSystem>();
        for (long year = FloorDiv(first, YearSlots); year <= FloorDiv(last, YearSlots); year++)
            foreach (MovingSystem system in BornIn((int)year))
                if (system.Slot >= first && system.Slot <= last)
                    found.Add(system);
        return found;
    }

    private static long FloorDiv(long a, long b) => a >= 0 ? a / b : -((b - 1 - a) / b);

    /// <summary>Kept until <see cref="Forget"/>. Don't change the result.</summary>
    internal MovingSystem[] BornIn(int year) =>
        years.GetOrAdd(year, y => new(() => Make(y), LazyThreadSafetyMode.ExecutionAndPublication)).Value;

    internal bool Forget(int year)
    {
        winters.TryRemove((true, year), out _);
        winters.TryRemove((false, year), out _);
        return years.TryRemove(year, out _);
    }
    internal void ForgetAll()
    {
        years.Clear();
        winters.Clear();
    }

    private MovingSystem[] Make(int year)
    {
        var born = new List<MovingSystem>();
        for (int slot = year * YearSlots; slot < (year + 1) * YearSlots; slot++)
            for (int cell = 0; cell < BirthCells.Length; cell++)
                if (Born(slot, cell) is { } system)
                    born.Add(system);
        born.Sort(static (a, b) => a.BirthHour != b.BirthHour ? a.BirthHour.CompareTo(b.BirthHour) : a.Cell.CompareTo(b.Cell));
        return [.. born];
    }

    /// <summary>The least distance between two winter cyclones: 2,000 km at 111 km a degree (owner decision). Their fronts are long, and at
    /// 1,500 km the lines on the weather map still touched now and then.</summary>
    internal const double WinterApartDeg = 18;
    /// <summary>Extra pressure drop from which one counts as a storm, and how long the weaker of two takes to fade before they meet.</summary>
    internal const double WinterLeastHpa = 5;
    private const int WinterFade = 12;

    /// <summary>
    /// The winter cyclones that lose their extra depth because a deeper one is within 2,000 km, with what is left of it. Settles one
    /// hemisphere's whole cold season at once, from its first birth to its last. None live through a summer, so no season depends on another.
    /// </summary>
    private Dictionary<(int, int), double[]> Settle(bool north, int season)
    {
        // The cold season peaks on day 50 in the north and day 20 in the south. This runs from midsummer to midsummer.
        int first = season * YearSlots + (north ? 40 : -20);
        var all = new List<MovingSystem>();
        for (int slot = first; slot < first + YearSlots; slot++)
            for (int cell = 0; cell < BirthCells.Length; cell++)
                if (BirthCells[cell].South >= 0 == north && Born(slot, cell, winterOnly: true) is { Winter: not null } system)
                    all.Add(system);
        var ends = new Dictionary<(int, int), double[]>();
        if (all.Count < 2)
            return ends;
        double apart = Math.Cos(WinterApartDeg * Math.PI / 180);
        var living = new List<(MovingSystem System, double Hpa, Direction Centre)>();
        for (long hour = all.Min(s => s.FirstHour), last = all.Max(s => s.FirstHour + s.Hours.Length); hour < last; hour++)
        {
            living.Clear();
            foreach (MovingSystem s in all)
                if (hour - s.FirstHour is >= 0 and var k && k < s.Hours.Length && !ends.ContainsKey((s.Slot, s.Cell)) && -s.Winter!.Hpa[k] >= WinterLeastHpa)
                    living.Add((s, -s.Winter.Hpa[k], s.Hours[k].Centre));
            // Deepest first, so a storm that has just lost cannot end another.
            living.Sort(static (a, b) => a.Hpa != b.Hpa ? b.Hpa.CompareTo(a.Hpa) :
                a.System.Slot != b.System.Slot ? a.System.Slot.CompareTo(b.System.Slot) : a.System.Cell.CompareTo(b.System.Cell));
            for (int i = 1; i < living.Count; i++)
            {
                if (living.FindIndex(0, i, s => s.Centre.Dot(living[i].Centre) > apart) < 0)
                    continue;
                MovingSystem loser = living[i].System;
                double[] hpa = [.. loser.Winter!.Hpa];
                for (int k = 0; k < hpa.Length; k++)
                    hpa[k] *= 1 - Ramp(loser.FirstHour + k, hour - WinterFade, hour);
                ends.Add((loser.Slot, loser.Cell), hpa);
                living.RemoveAt(i--);
            }
        }
        return ends;
    }

    private WinterDepth? Spaced(WinterDepth winter, int slot, int cell)
    {
        bool north = BirthCells[cell].South >= 0;
        int season = (int)FloorDiv(slot - (north ? 40 : -20), YearSlots);
        var ends = winters.GetOrAdd((north, season), k => new(() => Settle(k.North, k.Year), LazyThreadSafetyMode.ExecutionAndPublication)).Value;
        return !ends.TryGetValue((slot, cell), out double[]? left) ? winter : left.Min() > -WinterLeastHpa ? null : winter with { Hpa = left };
    }

    /// <param name="winterOnly">Skip lows that cannot become a winter cyclone, and leave out the distance between them.</param>
    private MovingSystem? Born(int slot, int cell, bool winterOnly = false)
    {
        BirthCell at = BirthCells[cell];
        double lon = .5 * (at.West + at.East), lat = .5 * (at.South + at.North);
        double hour = (double)slot * SlotHours;
        if (winterOnly && new AtmosphereRandom(AtmosphereRandom.Hash($"{Seed}|{slot}|{cell}|winter", 8)).Uniform() >= Rules.Winter)
            return null;
        // Most form where the storm track runs and temperature falls quickly towards the pole.
        double off = (Math.Abs(new GridSpot(lon, lat).Of(Winds.Grid.BeltLatitude)) - 47) / 13;
        double slope = Math.Clamp(Math.Abs(TemperatureSlope(hour, lon, lat)) / .45, .6, 1.4);
        double chance = Math.Min(.25, Rules.Births * .023 * (.03 + .97 * Math.Exp(-.5 * off * off)) * slope);
        var random = new AtmosphereRandom(AtmosphereRandom.Hash($"{Seed}|{slot}|{cell}|0", 8));
        if (random.Uniform() >= chance)
            return null;
        double birth = hour + random.Uniform() * SlotHours;
        lon = at.West + random.Uniform() * (at.East - at.West);
        double south = Math.Sin(at.South * Math.PI / 180), north = Math.Sin(at.North * Math.PI / 180);
        lat = Math.Asin(south + random.Uniform() * (north - south)) * 180 / Math.PI;
        bool low = random.Uniform() < .6;
        double life = 72 + random.Uniform() * (LongestLife - 72), radius = 10.5 + random.Uniform() * 3;
        double peak = low ? -(10 + random.Uniform() * 6) : 7 + random.Uniform() * 5;
        double front = low ? .15 + 1.05 * Math.Pow(random.Uniform(), 1.5) : 1;

        SystemHour[] hours = Travel(birth, life, radius, lon, lat);
        Direction middle = default;
        foreach (SystemHour h in hours)
            middle += 1.0 / hours.Length * h.Centre;
        middle = middle.Length > 1e-8 ? middle.Unit : hours[0].Centre;
        double reach = 0;
        foreach (SystemHour h in hours)
            reach = Math.Max(reach, Math.Acos(Math.Clamp(h.Centre.Dot(middle), -1, 1)) * 180 / Math.PI);
        WinterDepth? winter = low && Rules.Winter > 0 ? Deepen(slot, cell, birth, life, radius, hours) : null;
        if (winter != null && !winterOnly)
            winter = Spaced(winter, slot, cell);
        return new()
        {
            Slot = slot, Cell = cell, IsLow = low, BirthHour = birth, LifeHours = life, RadiusDeg = radius, PeakHpa = peak,
            Winter = winter,
            FrontStrength = front, FirstHour = (long)Math.Floor(birth), Hours = hours, Middle = middle,
            ReachDeg = reach + Math.Max(1.35 * radius + 2 * MovingSystem.ColdHalfWidth + .5,
                winter is { } w ? w.RadiusDeg + 2 * MovingSystem.WarmHalfWidth : 0),
        };
    }

    /// <summary>
    /// Whether a low becomes a winter cyclone, and how deep it gets. It needs the cold season and a sharp temperature contrast, and does
    /// best along a coast. Has its own draws, so that every low is born and travels as it would without this.
    /// </summary>
    private WinterDepth? Deepen(int slot, int cell, double birth, double life, double radius, SystemHour[] hours)
    {
        var random = new AtmosphereRandom(AtmosphereRandom.Hash($"{Seed}|{slot}|{cell}|winter", 8));
        double pick = random.Uniform();
        if (pick >= Rules.Winter)
            return null;
        double grow = 18 + 18 * random.Uniform(), hold = 8 + 16 * random.Uniform(), fill = 36 + 36 * random.Uniform();
        double deep = 12 + 20 * Math.Pow(random.Uniform(), 1.5);
        long first = (long)Math.Floor(birth);
        double best = 0, start = 0;
        for (int k = 6; k < hours.Length && first + k - birth < .5 * life; k += 6)
            if (Favour(first + k, hours[k].Centre) is var favour && favour > best)
                (best, start) = (favour, Math.Max(first, first + k - .8 * grow));
        if (pick >= Rules.Winter * best)
            return null;
        var hpa = new double[hours.Length];
        for (int k = 0; k < hpa.Length; k++)
        {
            double hour = first + k;
            // Nearer the equator the same pressure drop would drive a stronger wind, so less of it builds.
            double turning = Math.Min(1, Math.Abs(Math.Sin(hours[k].Centre.Latitude * Math.PI / 180)) / Math.Sin(Math.PI / 4));
            hpa[k] = -deep * turning * Ramp(hour, start, start + grow) * (1 - Ramp(hour, start + grow + hold, start + grow + hold + fill)) *
                Ramp(birth + life - hour, 0, 18);
        }
        return new(hpa, 1.9 * radius);
    }

    /// <summary>How well a place feeds a winter cyclone, from 0 to 1.</summary>
    private double Favour(double hour, Direction centre)
    {
        double lon = centre.Longitude, lat = centre.Latitude, away = Math.Abs(lat);
        double cold = .5 - .5 * Math.Cos(2 * Math.PI * (hour / 24 - 20) / 60) * Math.Sign(lat);
        double season = Ramp(cold, .35, .8), belt = Ramp(away, 26, 36) * (1 - Ramp(away, 65, 78));
        if (season * belt == 0)
            return 0;
        double wide = 5 / Math.Max(.2, Math.Cos(lat * Math.PI / 180));
        double east = (Temperature(hour, lon + wide, lat) - Temperature(hour, lon - wide, lat)) / 10;
        double north = (Temperature(hour, lon, Math.Min(89, lat + 5)) - Temperature(hour, lon, Math.Max(-89, lat - 5))) / 10;
        double contrast = Ramp(Math.Sqrt(east * east + north * north), .4, 1.4);
        // Best where land and sea meet, fair over open sea, poor inland.
        double sea = 0;
        for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
                sea += new GridSpot(lon + x * wide, Math.Clamp(lat + 5 * y, -89, 89)).Of(Winds.Grid.Ocean) / 9;
        double coast = Ramp(4 * sea * (1 - sea), .2, .8);
        return season * belt * contrast * Math.Max(.1, Math.Max(coast, .5 * sea));
    }

    private SystemHour[] Travel(double birth, double life, double radius, double lon, double lat)
    {
        double twenty = Math.Sin(20 * Math.PI / 180);
        long first = (long)Math.Floor(birth);
        var hours = new SystemHour[(long)Math.Ceiling(birth + life) - first + 1];
        Direction at = Direction.At(lon, lat);
        // The first whole hour is before the birth, so nothing moves until then.
        for (int i = 0; i < hours.Length; i++)
        {
            double hour = first + i;
            (lon, lat) = (at.Longitude, at.Latitude);
            var (east, north) = Steering(hour, lon, lat);
            double speed = Math.Sqrt(east * east + north * north);
            var (e, n) = at.Basis();
            Direction ahead = speed >= 1e-4 ? 1 / speed * (east * e + north * n) : e;
            Direction side = at.Cross(ahead);
            side = side.Length > 1e-8 ? side.Unit : side;
            double turning = Math.Min(1, Math.Abs(Math.Sin(lat * Math.PI / 180)) / twenty);
            double contrast = Math.Clamp(Math.Abs(TemperatureSlope(hour, lon, lat)) * 2 * radius * .45, .5, 14) * turning;
            double age = (hour - birth) / life;
            double strength = age is > 0 and < 1 ? Math.Pow(Math.Sin(Math.PI * age), .6) : 0;
            hours[i] = new(at, ahead, (lat >= 0 ? -1 : 1) * side, east, north, strength, turning, contrast);
            Direction half = at.Moved(.5 * east, .5 * north);
            (east, north) = Steering(hour + .5, half.Longitude, half.Latitude);
            at = at.Moved(east, north);
        }
        return hours;
    }
}
